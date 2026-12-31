// <copyright file="BackgroundTenantAuthorityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;
using Dapr.Client;
using Dapr.Workflow;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Migrations;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.Server.Workflows.Contracts;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

using static Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests;

/// <summary>Exercises the worker admission boundary with actual lifecycle folds and dispatch.</summary>
public sealed class BackgroundTenantAuthorityTests
{
    private readonly DaprClient _dapr = Substitute.For<DaprClient>();
    private readonly IAuthoritativeEventStreamReader _reader = Substitute.For<IAuthoritativeEventStreamReader>();
    private readonly IOperatorIdentityArtifactLookup _lookup = Substitute.For<IOperatorIdentityArtifactLookup>();
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UnixEpoch);
    private readonly EphemeralDataProtectionProvider _keys = new();
    private readonly ILogger<BackgroundTenantAuthority> _log = Substitute.For<ILogger<BackgroundTenantAuthority>>();
    private readonly TrustedInternalAdmission _admission;
    private readonly TrustedInternalTransport _transport;
    private readonly BackgroundTenantAuthority _authority;

    /// <summary>Enrolls one worker with one committed grant.</summary>
    public BackgroundTenantAuthorityTests()
    {
        string receiver = new('r', 40);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TrustedInternalAdmission:Enabled"] = "true",
            ["TrustedInternalAdmission:WorkerAppId"] = Worker,
            ["TrustedInternalAdmission:Namespace"] = "default",
            ["TrustedInternalAdmission:ReceiverChannelToken"] = receiver,
            ["APP_API_TOKEN"] = receiver,
            ["DAPR_API_TOKEN"] = "distinct-test-sidecar",
        }).Build();
        SetIdentity(Worker);
        SetPrincipal("system:worker");
        SetStream(Stream(Registration([Worker]), Status(TenantStatus.Active)));
        _log.IsEnabled(LogLevel.Warning).Returns(true);
        _transport = new(config, _dapr);
        _admission = new(_lookup, new(() => _reader, _clock), _clock);
        _authority = new(_transport, _admission, _clock, _keys, _log);
    }

    [Theory]
    [InlineData("principal")]
    [InlineData("grant")]
    [InlineData("inactive")]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("stale")]
    public async Task DeniedTickStopsTimerDespiteCachedStatistics(string reason)
    {
        var timers = Substitute.For<ActorTimerManager>();
        var (actor, state, db) = Actors.CorpusStatisticsActorTests.CreateActorWithMockStateAndRedis(_authority, timers);
        state.TryGetStateAsync<CorpusStatistics>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<CorpusStatistics>(true, new(100, 5242.88, _clock.GetUtcNow())));
        db.ExecuteAsync("FT.INFO", Arg.Any<object[]>()).Returns(RedisResult.Create(Array.Empty<RedisResult>()));
        var active = Stream(Registration([Worker]), Status(TenantStatus.Active));
        AuthoritativeEventStream? denied = reason switch
        {
            "principal" => active,
            "grant" => Stream(Registration([]), Status(TenantStatus.Active)),
            "inactive" => Stream(Registration([])),
            "foreign" => active with { Identity = new("tenant-b", active.Identity.Domain, "tenant-b") },
            "stale" => StreamAt(_clock.GetUtcNow().AddMinutes(-2), Registration([Worker]), Status(TenantStatus.Active)),
            _ => null,
        };
        _reader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>()).Returns(
            new AuthoritativeStreamReadResult(active, null), new AuthoritativeStreamReadResult(denied, denied is null ? "missing" : null),
            new AuthoritativeStreamReadResult(active, null));
        await actor.RefreshStatsCallbackAsync([]);
        await db.Received(1).ExecuteAsync("FT.INFO", IndexSchemaDefinitions.GetSyntacticIndexName(Tenant));
        db.ClearReceivedCalls();
        state.ClearReceivedCalls();
        if (reason == "principal") SetPrincipal("system:changed");

        await actor.RefreshStatsCallbackAsync([]);
        await timers.Received(1).UnregisterTimerAsync(Arg.Any<ActorTimerToken>());
        await actor.RefreshStatsCallbackAsync([]);
        db.ReceivedCalls().ShouldBeEmpty();
        state.ReceivedCalls().ShouldBeEmpty();
        await _reader.Received(2).ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExpiryDuringTimerReadCannotPersistStatistics()
    {
        var timers = Substitute.For<ActorTimerManager>();
        var (actor, state, db) = Actors.CorpusStatisticsActorTests.CreateActorWithMockStateAndRedis(_authority, timers);
        db.ExecuteAsync("FT.INFO", Arg.Any<object[]>()).Returns(_ =>
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            return Task.FromResult(RedisResult.Create(Array.Empty<RedisResult>()));
        });

        await actor.RefreshStatsCallbackAsync([]);

        await timers.Received(1).UnregisterTimerAsync(Arg.Any<ActorTimerToken>());
        state.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("worker")]
    [InlineData("allowlist")]
    [InlineData("grant")]
    [InlineData("inactive")]
    [InlineData("expired")]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("unavailable")]
    public async Task IndexHintNeverOverridesDeniedAuthorityAndDiagnosticsAreSanitized(string reason)
    {
        string candidate = Tenant;
        switch (reason)
        {
            case "worker": SetIdentity("other-app"); break;
            case "allowlist":
                _lookup.ResolveWorkloadAsync(Worker, Arg.Any<CancellationToken>()).Returns(
                    OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(OperatorArtifactDiagnosticCode.UnknownIdentity, "private"));
                break;
            case "grant": SetStream(Stream(Registration([]), Status(TenantStatus.Active))); break;
            case "inactive": SetStream(Stream(Registration([Worker]))); break;
            case "expired": _clock.Advance(TimeSpan.FromSeconds(60)); break;
            case "missing": SetStream(null); break;
            case "foreign": candidate = "tenant-b"; break;
            case "unavailable":
                _reader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromException<AuthoritativeStreamReadResult>(new IOException("private")));
                break;
        }

        string index = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(candidate);
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase().Returns(db);
        db.ExecuteAsync("FT._LIST").Returns(RedisResult.Create([RedisResult.Create((RedisValue)index)]));
        using var service = new OrphanSemanticIndexReconciler(redis, NullLogger<OrphanSemanticIndexReconciler>.Instance, _authority);
        await service.ReconcileAsync(TestContext.Current.CancellationToken);

        await db.DidNotReceiveWithAnyArgs().ScriptEvaluateAsync((string)default!, default, default, default);
        object?[] args = _log.ReceivedCalls().Single(c => c.GetMethodInfo().Name == "Log").GetArguments();
        args[2]!.ToString()!.ShouldNotContain(candidate);
        args[2]!.ToString()!.ShouldNotContain("private");
        args[3].ShouldBeNull();
    }

    [Fact]
    public async Task WorkloadLeaseExpiresAndDispatchCannotSwitchPrincipal()
    {
        using var lease = await _authority.AcquireAsync(Tenant, TestContext.Current.CancellationToken);
        lease.ShouldNotBeNull();
        CancellationToken token = lease.Token;
        var capture = new WorkflowAuthorityCapture(new HttpContextAccessor(), _keys, _transport, _admission);
        const string name = nameof(NaturalLanguageEmbeddingRetryWorkflow);
        var input = new NaturalLanguageEmbeddingRetryInput(Tenant, "unit", "", "event", null, "case", "provider", "model", 1)
        {
            WorkflowAuthority = lease.SealRetry("instance"),
        };
        var scheduled = await capture.CaptureAsync(name, "instance", input, token);
        WorkflowBinding.Open(_keys, name, "instance", scheduled).ShouldBe(new WorkflowBinding(Tenant, "system:worker", Worker));

        SetPrincipal("system:changed");
        await Should.ThrowAsync<UnauthorizedAccessException>(() => capture.CaptureAsync(name, "instance", input, token));
        await Should.ThrowAsync<UnauthorizedAccessException>(() => capture.CaptureAsync(name, "other", input, token));
        _clock.Advance(TimeSpan.FromSeconds(60));
        token.IsCancellationRequested.ShouldBeTrue();
        Should.Throw<OperationCanceledException>(() => lease.Token);
    }

    [Fact]
    public async Task ActiveGrantIsReadAgainForEveryRetryAndForeignRecordsNeverSchedule()
    {
        var registry = Substitute.For<IFailedNaturalLanguageEmbeddingRegistry>();
        registry.ListTenantsWithBacklogAsync(Arg.Any<CancellationToken>()).Returns(new[] { Tenant }.ToAsyncEnumerable());
        registry.GetBacklogCountAsync(Tenant, Arg.Any<CancellationToken>()).Returns(3L);
        var first = new FailedNaturalLanguageEmbeddingRecord(Tenant, "first", "{}", "event", null, "case", "provider", "model", 3, 1, 0);
        registry.DequeueBatchAsync(Tenant, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(
            new[] { first with { TenantId = "tenant-b" }, first, first with { MemoryUnitId = "second" } });
        var options = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        options.CurrentValue.Returns(new NaturalLanguageDescriptionOptions { RetryWorkerEnabled = true });
        var dapr = Substitute.For<IDaprWorkflowClient>();
        var client = new AuthorizedWorkflowClient(dapr, new(new HttpContextAccessor(), _keys, _transport, _admission));
        dapr.ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<NaturalLanguageEmbeddingRetryInput>(),
            null, Arg.Any<CancellationToken>()).Returns(call =>
        {
            SetStream(Stream(Registration([]), Status(TenantStatus.Active)));
            return call.ArgAt<string>(1);
        });
        using var service = new NaturalLanguageEmbeddingRetryHostedService(registry, client, options,
            NullLogger<NaturalLanguageEmbeddingRetryHostedService>.Instance, _authority);

        await service.TickAsync(options.CurrentValue, TestContext.Current.CancellationToken);

        var schedule = dapr.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(IDaprWorkflowClient.ScheduleNewWorkflowAsync))
            .ShouldHaveSingleItem().GetArguments();
        var input = schedule[2].ShouldBeOfType<NaturalLanguageEmbeddingRetryInput>();
        input.MemoryUnitId.ShouldBe("first");
        WorkflowBinding.Open(_keys, (string)schedule[0]!, (string)schedule[1]!, input).ShouldBe(new WorkflowBinding(Tenant, "system:worker", Worker));
        await _reader.Received(4).ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeniedTenantDoesNotReadBacklogOrDispatch(bool backpressure)
    {
        var registry = Substitute.For<IFailedNaturalLanguageEmbeddingRegistry>();
        registry.ListTenantsWithBacklogAsync(Arg.Any<CancellationToken>()).Returns(new[] { "tenant-b" }.ToAsyncEnumerable());
        var options = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        options.CurrentValue.Returns(new NaturalLanguageDescriptionOptions { RetryWorkerEnabled = true, RetryBackpressureEnabled = backpressure });
        var client = Substitute.For<IDaprWorkflowClient>();
        using var service = new NaturalLanguageEmbeddingRetryHostedService(registry, client, options,
            NullLogger<NaturalLanguageEmbeddingRetryHostedService>.Instance, _authority);

        await service.TickAsync(options.CurrentValue, TestContext.Current.CancellationToken);

        await _reader.Received(1).ReadAsync(Arg.Is<AggregateIdentity>(x => x.TenantId == "tenant-b"), Arg.Any<CancellationToken>());
        registry.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(registry.ListTenantsWithBacklogAsync));
        client.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task RegistryAndPartitionHintsCannotAuthorizeBackfillQuotaOrMarkerReads()
    {
        var ct = TestContext.Current.CancellationToken;
        _dapr.GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(["tenant-b"]);
        var registry = new TenantRegistryService(_dapr, NullLogger<TenantRegistryService>.Instance);
        var storage = Substitute.For<IConnectionMultiplexer>();
        var migration = new IsStubBackfillMigration(storage, NullLogger<IsStubBackfillMigration>.Instance);
        await using var container = new ServiceCollection().AddSingleton(registry).AddSingleton(migration)
            .AddSingleton<IBackgroundTenantAuthority>(_authority).BuildServiceProvider();
        using var backfill = new IsStubBackfillMigrationHostedService(container, NullLogger<IsStubBackfillMigrationHostedService>.Instance);
        await backfill.StartAsync(ct);
        await backfill.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5), ct);

        var actors = Substitute.For<IActorProxyFactory>();
        using var quotas = new WorkAdmissionReconciler(new WorkAdmission(actors, _clock), Substitute.For<IDaprWorkflowClient>(),
            _clock, NullLogger<WorkAdmissionReconciler>.Instance, registry, _authority);
        await quotas.ReconcileAsync([WorkAdmission.Partition("tenant-b"), WorkAdmission.Partition("missing")], ct);
        using var monitor = new EmbeddingMigrationMarkerMonitor(registry, Options.Create(new TenantReadCacheOptions()), storage,
            NullLogger<EmbeddingMigrationMarkerMonitor>.Instance, _clock, _authority);
        await monitor.ObserveAsync(["tenant-b"], ct);

        actors.ReceivedCalls().ShouldBeEmpty();
        storage.ReceivedCalls().ShouldBeEmpty();
        await _reader.Received(3).ReadAsync(Arg.Is<AggregateIdentity>(x => x.TenantId == "tenant-b"), Arg.Any<CancellationToken>());
    }

    private void SetIdentity(string appId)
        => _dapr.GetMetadataAsync(Arg.Any<CancellationToken>()).Returns(
            new DaprMetadata(appId, [], new Dictionary<string, string> { ["daprRuntimeVersion"] = "1.19.3" }, []));

    private void SetPrincipal(string name)
        => _lookup.ResolveWorkloadAsync(Worker, Arg.Any<CancellationToken>()).Returns(
            OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(
                new(Worker, name, false, new HashSet<OperatorLifecycleOperation>(), 1,
                    DateTimeOffset.UnixEpoch, DateTimeOffset.MaxValue, 60, DateTimeOffset.UnixEpoch)));

    private void SetStream(AuthoritativeEventStream? stream)
        => _reader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, stream is null ? "missing" : null));
}
