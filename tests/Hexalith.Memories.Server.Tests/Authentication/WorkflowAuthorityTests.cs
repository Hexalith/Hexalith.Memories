// <copyright file="WorkflowAuthorityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using System.Reflection;
using System.Security.Claims;
using System.Text.Json;

using Dapr.Client;
using Dapr.Common.Serialization;
using Dapr.Workflow.Abstractions;
using Dapr.Workflow.Worker;
using Dapr.Workflow;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

using static Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests;

/// <summary>Exercises the worker's actual registered dispatch path.</summary>
public sealed class WorkflowAuthorityTests
{
    private const string Run = "unit-a";
    private const string Workflow = nameof(IngestionWorkflow);
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UnixEpoch);
    private readonly EphemeralDataProtectionProvider _keys = new();
    private readonly IAuthoritativeEventStreamReader _source = Substitute.For<IAuthoritativeEventStreamReader>();
    private readonly IOperatorIdentityArtifactLookup _lookup = Substitute.For<IOperatorIdentityArtifactLookup>();
    private readonly IOperatorIdentityArtifactReader _artifacts = Substitute.For<IOperatorIdentityArtifactReader>();
    private readonly IDaprWorkflowClient _client = Substitute.For<IDaprWorkflowClient>();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingAuthorityRefusesFirstTurnAndReplayBeforeAnyActivity(bool replay)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddMemoriesWorkflows();
        using ServiceProvider provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IWorkflowsFactory>();
        factory.TryCreateWorkflow(new TaskIdentifier(nameof(ConsistencyVerificationWorkflow)), provider,
            out var workflow, out var error).ShouldBeTrue(error?.ToString());
        var context = Substitute.For<WorkflowContext>();
        context.InstanceId.Returns("audit");
        context.CreateReplaySafeLogger<ConsistencyVerificationWorkflow>().Returns(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        context.CurrentUtcDateTime.Returns(DateTime.UnixEpoch);
        context.CallActivityAsync<EnumerateMemoryUnitIdsResult>(
            Arg.Any<string>(), Arg.Any<object>(), Arg.Any<WorkflowTaskOptions>()).Returns(new EnumerateMemoryUnitIdsResult([], 0, false));
        context.IsReplaying.Returns(replay);
        await Should.ThrowAsync<UnauthorizedAccessException>(() =>
            workflow!.RunAsync(context, new ConsistencyVerificationInput("tenant-a")));
        context.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == "CallActivityAsync");
    }

    [Fact]
    public void EveryDaprRegistrationUsesTheGuardUnderItsOriginalName()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddMemoriesWorkflows();
        using var provider = services.BuildServiceProvider();
        var inventory = Substitute.For<IWorkflowsFactory>();
        provider.GetRequiredService<WorkflowRuntimeOptions>().ApplyRegistrations(inventory);
        var registered = new HashSet<Type>();
        foreach (var call in inventory.ReceivedCalls())
        {
            MethodInfo method = call.GetMethodInfo();
            Type wrapper = method.GetGenericArguments().ShouldHaveSingleItem();
            wrapper.IsConstructedGenericType.ShouldBeTrue(method.Name);
            wrapper.GetGenericTypeDefinition().ShouldBe(method.Name == nameof(IWorkflowsFactory.RegisterActivity)
                ? typeof(AuthorizedActivity<>) : typeof(AuthorizedWorkflow<>));
            Type type = wrapper.GetGenericArguments().Single();
            call.GetArguments().Single().ShouldBe(type.Name);
            registered.Add(type).ShouldBeTrue(type.Name);
        }

        Type[] actual = typeof(IngestionWorkflow).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.ContainsGenericParameters
                && (typeof(IWorkflow).IsAssignableFrom(t) || typeof(IWorkflowActivity).IsAssignableFrom(t))).ToArray();
        registered.ShouldNotBeEmpty();
        registered.SetEquals(actual).ShouldBeTrue(string.Join(",", actual.Except(registered).Select(t => t.Name)));
    }

    [Fact]
    public async Task ScheduleOverwritesForgedProofAndBindsOnlyAuthenticatedSubjectAndTenant()
    {
        var http = new DefaultHttpContext();
        http.Items[AuthorizedTenantAccessor.HttpContextItemKey] = Tenant;
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "alice")], "Bearer"));
        http.User.AddIdentity(new ClaimsIdentity([new Claim(ServerTenantClaimsTransformation.TenantClaimType, Tenant)]));
        var capture = Capture(http);
        var client = new AuthorizedWorkflowClient(_client, capture);
        IngestionInput input = Input() with { WorkflowAuthority = "forged" };
        await client.ScheduleNewWorkflowAsync(Workflow, Run, input);
        var scheduled = _client.ReceivedCalls().Single().GetArguments()[2].ShouldBeOfType<IngestionInput>();
        scheduled.IngestedBy.ShouldBe("audit-only");
        var durable = JsonSerializer.Deserialize<IngestionInput>(
            JsonSerializer.Serialize(scheduled, MemoriesJsonContext.Options), MemoriesJsonContext.Options)!;
        WorkflowBinding.Open(_keys, Workflow, Run, durable).ShouldBe(new WorkflowBinding(Tenant, "alice"));
        Should.Throw<UnauthorizedAccessException>(() => WorkflowBinding.Open(_keys, Workflow, "other", durable));
        Should.Throw<UnauthorizedAccessException>(() => WorkflowBinding.Open(_keys, Workflow, Run, durable with { TenantId = "tenant-b" }));
        await Should.ThrowAsync<UnauthorizedAccessException>(() => client.ScheduleNewWorkflowAsync(
            Workflow, Run, input with { TenantId = "tenant-b" }));
        http.User = new ClaimsPrincipal();
        await Should.ThrowAsync<UnauthorizedAccessException>(() => client.ScheduleNewWorkflowAsync(Workflow, Run, durable));
        _client.ReceivedCalls().Count().ShouldBe(1);
    }

    [Fact]
    public async Task AnnotationChildHasIndependentInstanceProof()
    {
        var http = new DefaultHttpContext();
        http.Items[AuthorizedTenantAccessor.HttpContextItemKey] = Tenant;
        http.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "alice"), new Claim(ServerTenantClaimsTransformation.TenantClaimType, Tenant)], "Bearer"));
        var annotation = new AnnotationProjectionInput(Tenant, "case", Run, "target", "uri", "text", null, "audit", new Dictionary<string, MetadataField>(StringComparer.Ordinal));
        var scheduled = (AnnotationProjectionInput)await Capture(http).CaptureAsync(
            nameof(AnnotationProjectionWorkflow), "parent", annotation, default);
        WorkflowBinding.Open(_keys, Workflow, Run, Input() with { WorkflowAuthority = scheduled.ChildAuthority })
            .ShouldBe(new WorkflowBinding(Tenant, "alice"));
        Should.Throw<UnauthorizedAccessException>(() => WorkflowBinding.Open(_keys, Workflow, Run,
            Input() with { WorkflowAuthority = scheduled.WorkflowAuthority }));
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("grant-removed")]
    [InlineData("unlisted")]
    [InlineData("remapped")]
    [InlineData("stale")]
    [InlineData("absent")]
    public async Task WorkloadMustRemainGrantedAndActiveOnEachDelivery(string reason)
    {
        var owner = Input() with { WorkflowAuthority = new WorkflowBinding(Tenant, Owner, Worker).Seal(_keys, Workflow, Run) };
        var active = Stream(Registration([Worker]), Status(TenantStatus.Active));
        SetTenant(active);
        SetWorker(Owner);
        WorkflowAuthority gate = Gate();
        (await gate.RequireAsync(Workflow, Run, owner, default)).ShouldBe(TimeSpan.FromSeconds(60));
        switch (reason)
        {
            case "inactive": SetTenant(Stream(Registration([Worker]))); break;
            case "grant-removed": SetTenant(Stream(Registration([]), Status(TenantStatus.Active))); break;
            case "remapped": SetWorker("system:other"); break;
            case "absent": SetTenant(null); break;
            case "unlisted":
                _lookup.ResolveWorkloadAsync(Worker, Arg.Any<CancellationToken>()).Returns(
                    OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(OperatorArtifactDiagnosticCode.ArtifactUnavailable, "denied"));
                break;
            case "stale": _clock.Advance(TimeSpan.FromSeconds(60)); break;
        }

        await Should.ThrowAsync<UnauthorizedAccessException>(() => gate.RequireAsync(Workflow, Run, owner, default));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DirectAndTraceLinkedDeliveriesReadTheOwnerAndRejectRevokedAuthority(bool linked)
    {
        var owner = Input() with { WorkflowAuthority = new WorkflowBinding(Tenant, "alice").Seal(_keys, Workflow, Run) };
        SetTenant(Stream(Registration([]), Status(TenantStatus.Active)));
        _client.GetWorkflowStateAsync(Run, true, Arg.Any<CancellationToken>()).Returns(State(owner));
        var services = new ServiceCollection().AddLogging();
        services.AddMemoriesWorkflows();
        services.AddSingleton(_client);
        services.AddSingleton(Gate());
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton(Substitute.For<IHostEnvironment>());
        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IWorkflowsFactory>();
        string name = linked ? nameof(ValidateContentActivity) : nameof(PauseSourceInventoryProducerActivity);
        factory.TryCreateActivity(new TaskIdentifier(name), provider, out var activity, out var error).ShouldBeTrue(error?.ToString());
        var context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(Run);
        object payload = linked ? owner : Run;
        (await activity!.RunAsync(context, payload)).ShouldNotBeNull();
        _source.ClearReceivedCalls();
        object foreign = linked ? owner with { TenantId = "tenant-b" } : "another-instance";
        await Should.ThrowAsync<UnauthorizedAccessException>(() => activity.RunAsync(context, foreign));
        _source.ReceivedCalls().ShouldBeEmpty();
        SetTenant(Stream(Registration([])));
        await Should.ThrowAsync<UnauthorizedAccessException>(() => activity.RunAsync(context, payload));
        await _source.Received(1).ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(WorkflowRuntimeStatus.Running, false, false, false)]
    [InlineData(WorkflowRuntimeStatus.Running, true, false, false)]
    [InlineData(WorkflowRuntimeStatus.Pending, true, false, false)]
    [InlineData(WorkflowRuntimeStatus.Failed, true, false, false)]
    [InlineData(WorkflowRuntimeStatus.Running, false, true, false)]
    [InlineData(WorkflowRuntimeStatus.Running, true, false, true)]
    public async Task PendingFirstDeliveryRequiresTheSameRunningOwner(
        WorkflowRuntimeStatus next, bool placeholder, bool replaced, bool foreign)
    {
        var owner = Input() with { WorkflowAuthority = new WorkflowBinding(Tenant, "alice").Seal(_keys, Workflow, Run) };
        SetTenant(Stream(Registration([]), Status(TenantStatus.Active)));
        DateTime created = DateTime.UtcNow;
        _client.GetWorkflowStateAsync(Run, true, Arg.Any<CancellationToken>()).Returns(
            State(owner, WorkflowRuntimeStatus.Pending, placeholder ? DateTime.MinValue : created, placeholder ? string.Empty : Workflow),
            State(foreign ? owner with { TenantId = "tenant-b" } : owner, next, replaced ? created.AddSeconds(1) : created));
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(_client);
        services.AddSingleton(Gate());
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton(Substitute.For<IHostEnvironment>());
        using var provider = services.BuildServiceProvider();
        var activity = new AuthorizedActivity<PauseSourceInventoryProducerActivity>(provider);
        var context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(Run);
        if (next == WorkflowRuntimeStatus.Running && !replaced && !foreign)
        {
            (await activity.RunAsync(context, Run)).ShouldBe(true);
            await _source.Received(1).ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>());
        }
        else
        {
            await Should.ThrowAsync<UnauthorizedAccessException>(() => activity.RunAsync(context, Run));
            _source.ReceivedCalls().ShouldBeEmpty();
        }

        await _client.Received(2).GetWorkflowStateAsync(Run, true, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LifecycleRequiresExactOperationAndOriginalOperatorWithoutActiveTenant(bool deletion)
    {
        var identity = new OperatorPrincipalIdentity("https://idp.example", "alice");
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", identity.Issuer), new Claim("sub", identity.Subject)], "Bearer"));
        string name = deletion ? nameof(TenantDeletionWorkflow) : nameof(TenantProvisioningWorkflow);
        string id = deletion ? "delete-tenant-a-0001" : Instance;
        var provision = OperatorLifecycleOperation.TenantProvisioning;
        var remove = OperatorLifecycleOperation.TenantDeletion;
        object input = deletion
            ? new TenantDeletionInput(Tenant)
            {
                WorkflowInstanceId = id,
                InitiationEvidence = new(Tenant, Owner, ProvisioningInitiationEvidence.FingerprintIdentity(identity), 1),
            }
            : new TenantProvisioningWorkflowInput(Tenant, "name", 64, new(Owner, 1, provision, Tenant) { Identity = identity })
            { WorkflowInstanceId = id };
        object captured = await Capture(http).CaptureAsync(name, id, input, default);
        WorkflowAuthority gate = Gate();
        SetOperator(identity, deletion ? remove : provision);
        (await gate.RequireAsync(name, id, captured, default)).ShouldBe(TimeSpan.FromSeconds(60));
        await Should.ThrowAsync<UnauthorizedAccessException>(() => gate.RequireAsync(name, "another-instance", captured, default));
        SetOperator(identity, deletion ? provision : remove);
        await Should.ThrowAsync<UnauthorizedAccessException>(() => gate.RequireAsync(name, id, captured, default));
        SetOperator(identity with { Issuer = "https://other.example" }, deletion ? remove : provision);
        await Should.ThrowAsync<UnauthorizedAccessException>(() => gate.RequireAsync(name, id, captured, default));
        _source.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void LifecycleAuthorityCannotAuthorizeOtherTenantsOrOrdinaryActivities()
    {
        var owner = new TenantDeletionInput(Tenant);
        Should.Throw<UnauthorizedAccessException>(() => ActivityScope.Require(
            typeof(RemoveTenantRegistryActivity), "tenant-b", owner, Run, nameof(TenantDeletionWorkflow)));
        Should.Throw<UnauthorizedAccessException>(() => ActivityScope.Require(
            typeof(ValidateContentActivity), Input(), owner, Run, nameof(TenantDeletionWorkflow)));
        Should.Throw<UnauthorizedAccessException>(() => ActivityScope.Require(
            typeof(StartAdmittedWorkBatchActivity), new WorkAdmissionInput[]
            {
                new(Tenant, "one", WorkKind.Repair), new("tenant-b", "two", WorkKind.Repair),
            }, Input(), Run, Workflow));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InFlightWorkStopsOnFailedRefreshOrBeforeAnUnresponsiveRefreshExpires(bool stalled)
    {
        int calls = 0;
        var lease = new ActivityAuthority(_clock);
        var refreshing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<object?> task = lease.ExecuteAsync(async ct =>
        {
            if (++calls == 1) { return TimeSpan.FromSeconds(8); }
            refreshing.SetResult();
            if (stalled) { await Task.Delay(Timeout.Infinite, ct); }
            throw new UnauthorizedAccessException();
        }, async ct =>
        {
            await Task.Delay(Timeout.Infinite, ActivityAuthority.Token);
            return true;
        }, default);
        _clock.Advance(TimeSpan.FromSeconds(4));
        await refreshing.Task.WaitAsync(TimeSpan.FromSeconds(3));
        if (stalled) { _clock.Advance(TimeSpan.FromMilliseconds(3800)); }
        await Should.ThrowAsync<OperationCanceledException>(() => task.WaitAsync(TimeSpan.FromSeconds(3)));
        calls.ShouldBe(2);
        ActivityAuthority.IsExecuting.ShouldBeFalse();
    }

    [Fact]
    public async Task RevocationDuringFirstDropPreventsEverySubsequentCommand()
    {
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase().Returns(db);
        var first = new TaskCompletionSource<RedisResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        db.ExecuteAsync("FT.DROPINDEX", IndexSchemaDefinitions.GetSemanticIndexName(Tenant), "DD").Returns(first.Task);
        var activity = new DeleteRedisVectorActivity(redis, NullLogger<DeleteRedisVectorActivity>.Instance);
        using var stop = new CancellationTokenSource();
        var lease = new ActivityAuthority(_clock);
        Task<object?> result = lease.ExecuteAsync(_ => Task.FromResult(TimeSpan.FromSeconds(60)),
            async _ => await activity.RunAsync(Substitute.For<WorkflowActivityContext>(), new(Tenant)), stop.Token);
        stop.Cancel();
        first.SetResult(RedisResult.Create(1));
        await Should.ThrowAsync<OperationCanceledException>(() => result);
        db.ReceivedCalls().Count(call => call.GetMethodInfo().Name == "ExecuteAsync").ShouldBe(1);
    }

    [Fact]
    public async Task CancellationDuringGraphWriteSettlesOnlyAnAcknowledgedCommand()
    {
        var db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>())
            .Returns(RedisResult.Create(1));
        using var stop = new CancellationTokenSource();
        var write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task result = TenantIngestionOwnership.GraphWriteAsync(db, Tenant, () => write.Task, stop.Token);
        stop.Cancel();
        write.SetResult();
        await Should.ThrowAsync<OperationCanceledException>(() => result);
        await db.Received(1).SetRemoveAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>());
        await Should.ThrowAsync<TimeoutException>(() => TenantIngestionOwnership.GraphWriteAsync(
            db, Tenant, () => throw new TimeoutException(), default));
        await db.Received(1).SetRemoveAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>());
    }

    [Fact]
    public void IndependentWorkersCanUseRetainedKeysOnlyWithinTheSameApplication()
    {
        DirectoryInfo ring = Directory.CreateTempSubdirectory();
        try
        {
            static ServiceProvider WorkerKeys(DirectoryInfo path, string name)
            {
                var services = new ServiceCollection();
                services.AddDataProtection().SetApplicationName(name).PersistKeysToFileSystem(path);
                return services.BuildServiceProvider();
            }

            var binding = new WorkflowBinding(Tenant, Owner, Worker);
            using var issuer = WorkerKeys(ring, "memories");
            var owner = Input() with { WorkflowAuthority = binding.Seal(issuer.GetRequiredService<IDataProtectionProvider>(), Workflow, Run) };
            using var delivery = WorkerKeys(ring, "memories");
            using var other = WorkerKeys(ring, "unrelated");
            WorkflowBinding.Open(delivery.GetRequiredService<IDataProtectionProvider>(), Workflow, Run, owner).ShouldBe(binding);
            Should.Throw<UnauthorizedAccessException>(() =>
                WorkflowBinding.Open(other.GetRequiredService<IDataProtectionProvider>(), Workflow, Run, owner));
        }
        finally
        {
            ring.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DenyMissingAndConflictingSubjectsBeforeAcceptingACommand(bool conflict)
    {
        var http = new DefaultHttpContext();
        var identity = new ClaimsIdentity([new Claim(ServerTenantClaimsTransformation.TenantClaimType, Tenant)], "Bearer");
        if (conflict)
        {
            identity.AddClaim(new Claim("sub", "alice"));
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, "bob"));
        }

        http.User = new ClaimsPrincipal(identity);
        var invocation = new DefaultEndpointFilterInvocationContext(http);
        object? denied = await WorkflowAuthorityCapture.RequireSubjectAsync(invocation, _ => throw new InvalidOperationException());
        denied.ShouldNotBeNull().ShouldBeAssignableTo<IStatusCodeHttpResult>()!.StatusCode.ShouldBe(403);
    }

    [Fact]
    public async Task RemovalRedeliveryAcceptsAbsenceButRefusesReplacementEvenForTheSameTenant()
    {
        var dapr = Substitute.For<DaprClient>();
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance);
        var input = new TenantDeletionInput(Tenant)
        {
            WorkflowInstanceId = "delete-tenant-a-0001",
            InitiationEvidence = new(Tenant, Owner, new string('A', 64), 1),
        };
        var replacement = new TenantRegistryEntry(new(Tenant, "new", TenantStatus.Deleting, _clock.GetUtcNow()),
            "delete-tenant-a-0002") { DeletionEvidence = input.InitiationEvidence };
        dapr.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-" + Tenant,
            ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>()).Returns(
                _ => ((StoredTenantRegistryEntry?)null, string.Empty),
                _ => ((StoredTenantRegistryEntry?)PersistenceModelMapper.ToStored(replacement), "etag"));
        var activity = new RemoveTenantRegistryActivity(registry);
        var context = new AuthorizedActivityContext(Substitute.For<WorkflowActivityContext>(), default, input);
        (await activity.RunAsync(context, Tenant)).ShouldBeTrue();
        await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, Tenant));
        dapr.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == "ExecuteStateTransactionAsync");
    }

    [Fact]
    public async Task RenewableOperatorEvidenceSurvivesItsOriginalCacheExpiry()
    {
        var identity = new OperatorPrincipalIdentity("https://idp.example", "alice");
        const OperatorLifecycleOperation operation = OperatorLifecycleOperation.TenantProvisioning;
        string name = nameof(TenantProvisioningWorkflow);
        var binding = new WorkflowBinding(Tenant, Owner, Operator: identity, Revision: 1);
        var input = new TenantProvisioningWorkflowInput(Tenant, "name", 64, new(Owner, 1, operation, Tenant) { Identity = identity })
        {
            WorkflowInstanceId = Instance,
            WorkflowAuthority = binding.Seal(_keys, name, Instance),
        };
        var now = _clock.GetUtcNow();
        var artifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            publishedAtUtc: now.AddMinutes(-1), expiresAtUtc: now.AddHours(1),
            humanOperators: [new(identity.Issuer, identity.Subject, Owner, true, [operation])]);
        var dapr = Substitute.For<DaprClient>();
        dapr.GetSecretAsync(OperatorIdentityArtifactOptions.DefaultSecretStoreName, OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(_ => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(artifact),
            });
        using var reader = new DaprOperatorIdentityArtifactReader(dapr,
            Microsoft.Extensions.Options.Options.Create(new OperatorIdentityArtifactOptions()), _clock,
            NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        var tenants = new CommittedTenantAdmissionReader(() => _source, _clock);
        var gate = new WorkflowAuthority(_keys, tenants, new(_lookup, tenants, _clock), reader, _clock);
        var lease = new ActivityAuthority(_clock);
        var refreshed = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<object?> result = lease.ExecuteAsync(ct => gate.RequireAsync(name, Instance, input, ct),
            async ct => { await finish.Task.WaitAsync(ct); return true; }, default,
            renew: async ct =>
            {
                TimeSpan remaining = await gate.RequireAsync(name, Instance, input, ct, renew: true);
                refreshed.TrySetResult(remaining);
                return remaining;
            });
        _clock.Advance(TimeSpan.FromSeconds(30));
        (await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(3))).ShouldBe(TimeSpan.FromSeconds(60));
        _clock.Advance(TimeSpan.FromSeconds(31));
        finish.SetResult();
        (await result).ShouldBe(true);
        _source.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ReplayedTurnRechecksActiveStateBeforeSchedulingAgain()
    {
        const string name = nameof(ConsistencyVerificationWorkflow);
        var owner = new ConsistencyVerificationInput(Tenant)
        {
            WorkflowAuthority = new WorkflowBinding(Tenant, "alice").Seal(_keys, name, Run),
        };
        var services = new ServiceCollection().AddLogging();
        services.AddMemoriesWorkflows();
        services.AddSingleton(Gate());
        services.AddSingleton(Capture(new DefaultHttpContext()));
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDaprWorkflowClient>().ShouldBeOfType<AuthorizedWorkflowClient>();
        var factory = provider.GetRequiredService<IWorkflowsFactory>();
        factory.TryCreateWorkflow(new TaskIdentifier(name), provider, out var workflow, out var error).ShouldBeTrue(error?.ToString());
        var context = Substitute.For<WorkflowContext>();
        context.InstanceId.Returns(Run);
        context.CurrentUtcDateTime.Returns(DateTime.UnixEpoch);
        context.CreateReplaySafeLogger<ConsistencyVerificationWorkflow>().Returns(NullLogger.Instance);
        context.CallActivityAsync<EnumerateMemoryUnitIdsResult>(
            Arg.Any<string>(), Arg.Any<object>(), Arg.Any<WorkflowTaskOptions>()).Returns(new EnumerateMemoryUnitIdsResult([], 0, false));
        SetTenant(Stream(Registration([]), Status(TenantStatus.Active)));
        (await workflow!.RunAsync(context, owner)).ShouldNotBeNull();
        context.ReceivedCalls().Count(call => call.GetMethodInfo().Name == "CallActivityAsync").ShouldBe(1);
        context.ClearReceivedCalls();
        context.IsReplaying.Returns(true);
        SetTenant(null);
        await Should.ThrowAsync<UnauthorizedAccessException>(() => workflow.RunAsync(context, owner));
        context.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == "CallActivityAsync");
        await _source.Received(2).ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(60000)]
    [InlineData(499)]
    [InlineData(0)]
    public async Task ShortCachedAuthorityRequiresFreshProofBeforeDispatch(int renewedMilliseconds)
    {
        var lease = new ActivityAuthority(_clock);
        int refreshes = 0;
        bool dispatched = false;
        Task<object?> result = lease.ExecuteAsync(
            _ => Task.FromResult(TimeSpan.FromMilliseconds(250)),
            _ =>
            {
                refreshes.ShouldBe(1);
                dispatched = true;
                return Task.FromResult<object?>(true);
            }, default,
            renew: _ =>
            {
                refreshes++;
                return renewedMilliseconds == 0
                    ? throw WorkflowBinding.Denied()
                    : Task.FromResult(TimeSpan.FromMilliseconds(renewedMilliseconds));
            });

        if (renewedMilliseconds == 60000)
        {
            (await result).ShouldBe(true);
        }
        else
        {
            await Should.ThrowAsync<UnauthorizedAccessException>(() => result);
        }

        refreshes.ShouldBe(1);
        dispatched.ShouldBe(renewedMilliseconds == 60000);
    }

    [Fact]
    public async Task UnprovableRemainingTimeRefusesWorkBeforeDispatch()
    {
        var lease = new ActivityAuthority(_clock);
        await Should.ThrowAsync<UnauthorizedAccessException>(() => lease.ExecuteAsync(
            _ => Task.FromResult(TimeSpan.FromMilliseconds(100)),
            _ => throw new InvalidOperationException(), default));
        await Should.ThrowAsync<UnauthorizedAccessException>(() => lease.ExecuteAsync(
            _ => Task.FromResult(TimeSpan.FromSeconds(61)),
            _ => throw new InvalidOperationException(), default));
    }

    private WorkflowAuthorityCapture Capture(HttpContext http)
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(http);
        return new(accessor, _keys, new TrustedInternalTransport(new ConfigurationBuilder().Build(), Substitute.For<DaprClient>()),
            new TrustedInternalAdmission(_lookup, new(() => _source, _clock), _clock));
    }

    [Theory]
    [InlineData("active")]
    [InlineData("revoked")]
    [InlineData("timeout")]
    [InlineData("canceled")]
    public async Task ResumedWorkflowWaitsForDevelopmentCatalogBeforeReadingCurrentAuthority(string scenario)
    {
        var catalog = new RouteCatalogHostOptions { DevelopmentFixture = true, Profile = "Development" };
        var owner = Input() with { WorkflowAuthority = new WorkflowBinding(Tenant, "alice").Seal(_keys, Workflow, Run) };
        SetTenant(Stream(Registration([]), Status(TenantStatus.Active)));
        using var cancellation = new CancellationTokenSource();
        Task<TimeSpan> resume = Gate(catalog).RequireAsync(Workflow, Run, owner, cancellation.Token);
        resume.IsCompleted.ShouldBeFalse();
        _source.ReceivedCalls().ShouldBeEmpty();
        if (scenario == "canceled")
        {
            cancellation.Cancel();
            await Should.ThrowAsync<OperationCanceledException>(() => resume);
            _source.ReceivedCalls().ShouldBeEmpty();
            return;
        }

        if (scenario == "timeout")
        {
            _clock.Advance(TimeSpan.FromSeconds(5));
            await Should.ThrowAsync<UnauthorizedAccessException>(() => resume);
            _source.ReceivedCalls().ShouldBeEmpty();
            return;
        }

        if (scenario == "revoked")
        {
            SetTenant(Stream(Registration([])));
        }

        catalog.Identity = new("host", "app", "inventory", "topology", "authentication");
        _clock.Advance(TimeSpan.FromMilliseconds(100));
        if (scenario == "active")
        {
            (await resume).ShouldBeGreaterThan(TimeSpan.Zero);
        }
        else
        {
            await Should.ThrowAsync<UnauthorizedAccessException>(() => resume);
        }

        await _source.Received(1).ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>());
    }

    private WorkflowAuthority Gate(RouteCatalogHostOptions? catalog = null)
    {
        var tenants = new CommittedTenantAdmissionReader(() => _source, _clock);
        return new(_keys, tenants, new(_lookup, tenants, _clock), _artifacts, _clock,
            catalog: catalog is null ? null : Options.Create(catalog));
    }

    private void SetTenant(AuthoritativeEventStream? stream)
        => _source.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, stream is null ? "missing" : null));

    private void SetWorker(string principal)
        => _lookup.ResolveWorkloadAsync(Worker, Arg.Any<CancellationToken>()).Returns(
            OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(
                new(Worker, principal, false, new HashSet<OperatorLifecycleOperation>(), 1,
                    DateTimeOffset.UnixEpoch, DateTimeOffset.MaxValue, 60, DateTimeOffset.UnixEpoch)));

    private void SetOperator(OperatorPrincipalIdentity identity, OperatorLifecycleOperation operation)
    {
        var now = _clock.GetUtcNow();
        var artifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            publishedAtUtc: now.AddMinutes(-1), expiresAtUtc: now.AddHours(1),
            humanOperators: [new(identity.Issuer, identity.Subject, Owner, true, [operation])]);
        var result = OperatorIdentityArtifactValidator.Validate(artifact, now);
        result.Succeeded.ShouldBeTrue(result.SanitizedMessage);
        _artifacts.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(result);
    }

    private static IngestionInput Input() => new()
    {
        TenantId = Tenant, CaseId = "case-a", SourceUri = "file:///test", SourceType = SourceType.File,
        ContentType = "text/plain", ContentBytes = [42], IngestedBy = "audit-only",
    };

    private static WorkflowState State(IngestionInput input, WorkflowRuntimeStatus status = WorkflowRuntimeStatus.Running,
        DateTime? created = null, string name = Workflow)
    {
        var serializer = new JsonDaprSerializer(MemoriesJsonContext.Options);
        Type type = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", true)!;
        object metadata = Activator.CreateInstance(type, Run, name, status,
            created ?? DateTime.UtcNow, DateTime.UtcNow, serializer)!;
        if (name.Length > 0)
        {
            type.GetProperty("SerializedInput")!.SetValue(metadata, serializer.Serialize(input));
        }
        return (WorkflowState)Activator.CreateInstance(typeof(WorkflowState), BindingFlags.Instance | BindingFlags.NonPublic, null, [metadata], null)!;
    }
}
