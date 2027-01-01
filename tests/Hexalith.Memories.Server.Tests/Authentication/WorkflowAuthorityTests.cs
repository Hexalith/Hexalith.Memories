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
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Adapters.FalkorDb;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Activities.Indexing;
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
        (await gate.RequireAsync(Workflow, Run, owner, default))
            .TryGetRemaining(_clock, default, out _, out _, out TimeSpan remaining).ShouldBeTrue();
        remaining.ShouldBe(TimeSpan.FromSeconds(60));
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
        (await gate.RequireAsync(name, id, captured, default))
            .TryGetRemaining(_clock, default, out _, out _, out TimeSpan remaining).ShouldBeTrue();
        remaining.ShouldBe(TimeSpan.FromSeconds(60));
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
            if (++calls == 1) { return AuthorityWindow.FromRemaining(_clock, TimeSpan.FromSeconds(8)); }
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
        Task<object?> result = lease.ExecuteAsync(_ => Task.FromResult(AuthorityWindow.FromRemaining(_clock, TimeSpan.FromSeconds(60))),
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
        var refreshed = new TaskCompletionSource<AuthorityWindow>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<object?> result = lease.ExecuteAsync(ct => gate.RequireAsync(name, Instance, input, ct),
            async ct => { await finish.Task.WaitAsync(ct); return true; }, default,
            renew: async ct =>
            {
                AuthorityWindow window = await gate.RequireAsync(name, Instance, input, ct, renew: true);
                refreshed.TrySetResult(window);
                return window;
            });
        _clock.Advance(TimeSpan.FromSeconds(30));
        AuthorityWindow renewedWindow = await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        renewedWindow.TryGetRemaining(_clock, default, out _, out _, out TimeSpan renewedRemaining).ShouldBeTrue();
        renewedRemaining.ShouldBe(TimeSpan.FromSeconds(60));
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
            _ => Task.FromResult(AuthorityWindow.FromRemaining(_clock, TimeSpan.FromMilliseconds(250))),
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
                    : Task.FromResult(AuthorityWindow.FromRemaining(_clock, TimeSpan.FromMilliseconds(renewedMilliseconds)));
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
            _ => Task.FromResult(AuthorityWindow.FromRemaining(_clock, TimeSpan.FromMilliseconds(100))),
            _ => throw new InvalidOperationException(), default));
        DateTimeOffset now = _clock.GetUtcNow();
        long start = _clock.GetTimestamp();
        await Should.ThrowAsync<UnauthorizedAccessException>(() => lease.ExecuteAsync(
            _ => Task.FromResult(new AuthorityWindow(now, now.AddSeconds(61), start, TimeSpan.FromSeconds(61))),
            _ => throw new InvalidOperationException(), default));
    }

    [Theory]
    [InlineData("both")]
    [InlineData("wall")]
    [InlineData("monotonic")]
    public async Task PauseAfterInitialAuthorityDecisionRefusesExpiredEvidenceBeforeAnyWork(string advanceClock)
    {
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        DateTimeOffset observed = clock.GetUtcNow();
        long observedTimestamp = clock.GetTimestamp();
        // Evidence observed 59.4s ago has 600ms left at decision time.
        clock.AdvanceBoth(TimeSpan.FromMilliseconds(59400));
        var state = new CommittedTenantAdmissionState(
            TenantStatus.Active, [], null, null, null, observed, observed, 60, observedTimestamp, TimeSpan.FromSeconds(60));
        var tenants = new CommittedTenantAdmissionReader(() => _source, clock);
        var gate = new WorkflowAuthority(_keys, tenants, new(_lookup, tenants, clock), _artifacts, clock,
            developmentCommits: _ => state);
        var owner = Input() with { WorkflowAuthority = new WorkflowBinding(Tenant, "alice").Seal(_keys, Workflow, Run) };
        var lease = new ActivityAuthority(clock);
        bool dispatched = false;

        await Should.ThrowAsync<UnauthorizedAccessException>(() => lease.ExecuteAsync(
            async ct =>
            {
                AuthorityWindow decision = await gate.RequireAsync(Workflow, Run, owner, ct);
                clock.AdvanceSelected(advanceClock, TimeSpan.FromSeconds(1));
                return decision;
            },
            _ =>
            {
                dispatched = true;
                return Task.FromResult<object?>(true);
            },
            default));

        dispatched.ShouldBeFalse();
        ActivityAuthority.IsExecuting.ShouldBeFalse();
    }

    [Theory]
    [InlineData("both")]
    [InlineData("wall")]
    [InlineData("monotonic")]
    public async Task PauseAfterRenewalDecisionStopsInFlightWorkWhenEvidenceExpires(string advanceClock)
    {
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var lease = new ActivityAuthority(clock);
        var renewalInstalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool postRenewalWorkRan = false;
        Task<object?> task = lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(60))),
            async ct =>
            {
                await renewalInstalled.Task.WaitAsync(ct);
                ActivityAuthority.Checkpoint();
                postRenewalWorkRan = true;
                return true;
            },
            default,
            renew: _ =>
            {
                AuthorityWindow decision = AuthorityWindow.FromRemaining(clock, TimeSpan.FromMilliseconds(600));
                clock.AdvanceSelected(advanceClock, TimeSpan.FromSeconds(1));
                return Task.FromResult(decision);
            });

        clock.AdvanceBoth(TimeSpan.FromSeconds(30));
        await Should.ThrowAsync<OperationCanceledException>(() => task.WaitAsync(TimeSpan.FromSeconds(3)));
        postRenewalWorkRan.ShouldBeFalse();
        ActivityAuthority.IsExecuting.ShouldBeFalse();
    }

    [Fact]
    public async Task DelayedPayloadLedgerReservationSettlesOnCancelPreservesPeerAndRetainsAmbiguousSave()
    {
        const string unit = "unit-ledger-a";
        byte[] payload = "chunk-bytes"u8.ToArray();
        var retainEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retainRelease = new TaskCompletionSource<RedisResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool delayNextRetain = true;

        var ledgerSet = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Dictionary<string, string>(StringComparer.Ordinal);
        var fences = new HashSet<string>(StringComparer.Ordinal);
        var dapr = Substitute.For<DaprClient>();
        dapr.GetStateAsync<WorkflowPayloadStoreEntry?>(Arg.Any<string>(), Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns((WorkflowPayloadStoreEntry?)null);

        var db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(async call =>
            {
                string script = call.ArgAt<string>(0);
                RedisValue[] args = call.ArgAt<RedisValue[]>(2);
                if (script.Contains("HSET", StringComparison.Ordinal))
                {
                    string json = args[0].ToString();
                    string writeId = args[1].ToString();
                    ledgerSet.Add(json);
                    pending[writeId] = json;
                    if (delayNextRetain)
                    {
                        delayNextRetain = false;
                        retainEntered.TrySetResult();
                        return await retainRelease.Task.ConfigureAwait(false);
                    }

                    return RedisResult.Create(1);
                }

                if (script.Contains("HDEL", StringComparison.Ordinal))
                {
                    string writeId = args[0].ToString();
                    string expected = args[1].ToString();
                    if (pending.TryGetValue(writeId, out string? current) && current == expected)
                    {
                        pending.Remove(writeId);
                        return RedisResult.Create(1);
                    }

                    return RedisResult.Create(0);
                }

                if (script.Contains("SREM", StringComparison.Ordinal))
                {
                    if (pending.Count != 0)
                    {
                        return RedisResult.Create(0);
                    }

                    return RedisResult.Create(ledgerSet.Remove(args[0].ToString()) ? 1 : 0);
                }

                return RedisResult.Create(0);
            });
        db.StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<bool>(), Arg.Any<When>(), Arg.Any<CommandFlags>())
            .Returns(call => { fences.Add(call.ArgAt<RedisKey>(0).ToString()); return Task.FromResult(true); });
        db.HashLengthAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(_ => Task.FromResult((long)pending.Count));
        db.SetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(_ => Task.FromResult((long)ledgerSet.Count));
        db.SetMembersAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(_ => Task.FromResult(ledgerSet.Select(value => (RedisValue)value).ToArray()));

        var redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        var store = new DaprWorkflowPayloadStore(dapr, Options.Create(new WorkflowPayloadStoreOptions()), _clock, redis);
        var ledger = new WorkflowPayloadLedger(redis);

        // 1. Delay Redis reply and cancel -> settles exact writeId without calling Dapr, purge succeeds.
        using (var stop = new CancellationTokenSource())
        {
            Task<WorkflowPayloadReference> save = store.SaveAsync(Tenant, unit, WorkflowPayloadKind.ChunkText, payload, "0", stop.Token);
            await retainEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            pending.Count.ShouldBe(1);
            stop.Cancel();
            retainRelease.SetResult(RedisResult.Create(1));
            await Should.ThrowAsync<OperationCanceledException>(() => save);
        }

        dapr.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(DaprClient.SaveStateAsync));
        pending.ShouldBeEmpty();
        await ledger.PurgeAsync(Tenant, unit, store, default);
        ledgerSet.ShouldBeEmpty();

        // 2. Peer isolation: cancelling our delayed reservation leaves an active peer's pending write intact.
        var peerRef = new WorkflowPayloadReference("peer-id", "peer-hash", payload.Length, WorkflowPayloadKind.ChunkText, Tenant, unit);
        string peerWriteId = await ledger.BeginAsync(peerRef, default);
        pending.Count.ShouldBe(1);
        retainEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        retainRelease = new TaskCompletionSource<RedisResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        delayNextRetain = true;
        using (var stop = new CancellationTokenSource())
        {
            Task<WorkflowPayloadReference> save = store.SaveAsync(Tenant, unit, WorkflowPayloadKind.ChunkText, payload, "1", stop.Token);
            await retainEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            pending.Count.ShouldBe(2);
            stop.Cancel();
            retainRelease.SetResult(RedisResult.Create(1));
            await Should.ThrowAsync<OperationCanceledException>(() => save);
        }

        pending.Keys.ShouldBe([peerWriteId]);
        (await Should.ThrowAsync<InvalidOperationException>(() => ledger.PurgeAsync(Tenant, unit, store, default)))
            .Message.ShouldBe("workflow-payload-write-completion-unresolved");
        await ledger.CompleteWriteAsync(peerRef, peerWriteId, default);
        await ledger.PurgeAsync(Tenant, unit, store, default);
        ledgerSet.ShouldBeEmpty();

        // 3. Ambiguous Dapr save retains pending writeId and blocks purge.
        var daprStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dapr.SaveStateAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<WorkflowPayloadStoreEntry>(),
                Arg.Any<StateOptions?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                daprStarted.TrySetResult();
                await Task.Delay(Timeout.Infinite, call.ArgAt<CancellationToken>(5)).ConfigureAwait(false);
            });
        using (var stop = new CancellationTokenSource())
        {
            Task<WorkflowPayloadReference> ambiguous = store.SaveAsync(Tenant, unit, WorkflowPayloadKind.ChunkText, payload, "2", stop.Token);
            await daprStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
            stop.Cancel();
            await Should.ThrowAsync<OperationCanceledException>(() => ambiguous);
        }

        pending.Count.ShouldBe(1);
        (await Should.ThrowAsync<InvalidOperationException>(() => ledger.PurgeAsync(Tenant, unit, store, default)))
            .Message.ShouldBe("workflow-payload-write-completion-unresolved");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProjectionWriteRechecksAuthorityAfterScopeReadBeforeIssuingLua(bool revisioned)
    {
        const string tenantId = "a0123456789abcdefghj";
        const string caseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        const string unitId = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var db = Substitute.For<IDatabase>();
        var scopeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scopeRead = new TaskCompletionSource<RedisValue[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        db.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(_ =>
            {
                scopeStarted.TrySetResult();
                return scopeRead.Task;
            });
        var lease = new ActivityAuthority(clock);
        HashEntry[] entries = [new("tenantId", tenantId), new("memoryUnitId", unitId), new("caseId", caseId)];

        Task<object?> execution = lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(5))),
            async ct =>
            {
                if (revisioned)
                {
                    await SourcePublicationVisibility.WriteRevisionAsync(
                        db, tenantId, caseId, unitId, new ProjectionRevision(1, 1, 1), KeyFamily.NaturalLanguageVector,
                        [(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, unitId), entries)],
                        tracked: false, sourceUri: null, token: ct).ConfigureAwait(false);
                }
                else
                {
                    await SourcePublicationVisibility.WriteAsync(
                        db, tenantId, unitId, IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, unitId), entries,
                        tracked: false, caseId: caseId, sourceUri: null, family: KeyFamily.NaturalLanguageVector, token: ct).ConfigureAwait(false);
                }

                return true;
            },
            default);

        await scopeStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        // Expire wall clock during the scope read so the read returns before any timer fires,
        // proving the post-read checkpoint blocks Lua dispatch.
        clock.AdvanceSelected("wall", TimeSpan.FromSeconds(6));
        scopeRead.SetResult([caseId, "file:///doc"]);
        await Should.ThrowAsync<OperationCanceledException>(() => execution);
        db.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
    }

    [Fact]
    public async Task IndexSyntacticActivityRevocationBeforeMetadataWritePreventsSecondMutation()
    {
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var db = Substitute.For<IDatabase>();
        var firstWrite = new TaskCompletionSource<RedisResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(firstWrite.Task);
        var redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        var readiness = Substitute.For<ITenantIndexReadinessVerifier>();
        var activity = new IndexSyntacticActivity(redis, NullLogger<IndexSyntacticActivity>.Instance, readinessVerifier: readiness);
        var lease = new ActivityAuthority(clock);
        var input = new IndexInput
        {
            MemoryUnitId = Run,
            TenantId = Tenant,
            CaseId = "case-a",
            Content = "content",
            ContentHash = "hash",
            SourceUri = "file:///doc",
            SourceType = SourceType.File,
            IngestedBy = "audit",
            IngestedAt = clock.GetUtcNow(),
            EmbeddingVector = [],
            EmbeddingProvider = "ollama",
            EmbeddingModel = "nomic",
            EmbeddingDimensions = 768,
            Metadata = new Dictionary<string, MetadataField>(StringComparer.Ordinal),
        };

        Task<object?> execution = lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(5))),
            async _ => await activity.RunAsync(Substitute.For<WorkflowActivityContext>(), input).ConfigureAwait(false),
            default);

        clock.AdvanceSelected("wall", TimeSpan.FromSeconds(6));
        firstWrite.SetResult(RedisResult.Create(1));
        await Should.ThrowAsync<OperationCanceledException>(() => execution);
        db.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync)).ShouldBe(1);
        db.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(IDatabase.HashSetAsync));
    }

    [Fact]
    public async Task DeleteAllPairsRechecksAuthorityAfterObserveErasureBeforeDeleteScript()
    {
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var db = Substitute.For<IDatabase>();
        var observeRead = new TaskCompletionSource<RedisValue>(TaskCreationOptions.RunContinuationsAsynchronously);
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(observeRead.Task);
        var lease = new ActivityAuthority(clock);

        Task<object?> execution = lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(5))),
            async ct =>
            {
                await RedisProjectionFence.DeleteAllPairsAsync(db, Tenant, "case-a", Run, [], token: ct).ConfigureAwait(false);
                return true;
            },
            default);

        clock.AdvanceSelected("wall", TimeSpan.FromSeconds(6));
        observeRead.SetResult(RedisValue.Null);
        await Should.ThrowAsync<OperationCanceledException>(() => execution);
        db.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ConsistencyGraphReMergeTracksEveryQueryUnderTenantOperationsAndBlocksPrematurePurge(int delayQuery)
    {
        const string caseId = "case-repair";
        const string unitId = "unit-repair";
        (IConnectionMultiplexer redis, HashSet<string> operations) = CreateTenantOperationsHarness();
        int dispatched = 0;
        var delayedStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var neverFinish = new TaskCompletionSource<RedisResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        RedisResult applied = VerifyConsistencyActivityTestsFactory.BuildScalarResponse(1, "applied");
        IDatabase falkorDb = Substitute.For<IDatabase>();
        falkorDb.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(_ =>
            {
                int current = Interlocked.Increment(ref dispatched);
                if (current == delayQuery)
                {
                    delayedStarted.TrySetResult();
                    return neverFinish.Task;
                }

                return Task.FromResult(applied);
            });
        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        falkor.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(falkorDb);

        var adapter = new FalkorDbConsistencyGraphStoreAdapter(falkor, new GraphQueryBuilder(), redis);
        var request = new ConsistencyGraphNodeMergeRequest(
            unitId, caseId, "body", "hash", "file:///doc", SourceType.File,
            "ollama", "nomic", 768, "audit", DateTimeOffset.UtcNow, "{}");

        using var stop = new CancellationTokenSource();
        Task<bool> merge = adapter.ReMergeMemoryUnitAsync(Tenant, request, stop.Token);
        await delayedStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        stop.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => merge);

        dispatched.ShouldBe(delayQuery);
        string expectedPrefix = TenantIngestionOwnership.ProjectionPrefix(caseId, unitId);
        operations.ShouldHaveSingleItem().ShouldStartWith(expectedPrefix);
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            TenantIngestionOwnership.PurgeAsync(redis, Tenant, null, default)))
            .Message.ShouldBe("tenant-ingestion-write-completion-unresolved");
    }

    [Theory]
    [InlineData("case", 1)]
    [InlineData("annotation", 1)]
    [InlineData("annotation", 2)]
    public async Task CaseAndAnnotationGraphActivitiesTrackEveryMutationAndBlockPrematurePurge(string kind, int delayQuery)
    {
        const string caseId = "case-proj";
        const string annotationUnit = "ann-unit-1";
        (IConnectionMultiplexer redis, HashSet<string> operations) = CreateTenantOperationsHarness();
        int dispatched = 0;
        var delayedStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var neverFinish = new TaskCompletionSource<RedisResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        RedisResult applied = VerifyConsistencyActivityTestsFactory.BuildScalarResponse(1, "applied");
        IDatabase falkorDb = Substitute.For<IDatabase>();
        falkorDb.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(_ =>
            {
                int current = Interlocked.Increment(ref dispatched);
                if (current == delayQuery)
                {
                    delayedStarted.TrySetResult();
                    return neverFinish.Task;
                }

                return Task.FromResult(applied);
            });
        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        falkor.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(falkorDb);

        var lease = new ActivityAuthority(_clock);
        using var stop = new CancellationTokenSource();
        Task<object?> execution = lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(_clock, TimeSpan.FromSeconds(60))),
            async _ =>
            {
                if (kind == "case")
                {
                    var activity = new ProjectCaseGraphActivity(falkor, new GraphQueryBuilder(), redis);
                    return await activity.RunAsync(
                        Substitute.For<WorkflowActivityContext>(),
                        new ProjectCaseCreatedInput(Tenant, caseId, "Case Name", null, DateTimeOffset.UtcNow)).ConfigureAwait(false);
                }

                var annotationActivity = new ProjectAnnotationGraphActivity(falkor, new GraphQueryBuilder(), redis);
                return await annotationActivity.RunAsync(
                    Substitute.For<WorkflowActivityContext>(),
                    new AnnotationProjectionInput(
                        Tenant, caseId, annotationUnit, "target-unit", "urn:ann", "note", "note", "audit",
                        new Dictionary<string, MetadataField>(StringComparer.Ordinal))).ConfigureAwait(false);
            },
            stop.Token);

        await delayedStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        stop.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => execution);

        dispatched.ShouldBe(delayQuery);
        string expectedPrefix = kind == "case"
            ? TenantIngestionOwnership.ProjectionPrefix(caseId)
            : TenantIngestionOwnership.ProjectionPrefix(caseId, annotationUnit);
        operations.ShouldHaveSingleItem().ShouldStartWith(expectedPrefix);
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            TenantIngestionOwnership.PurgeAsync(redis, Tenant, null, default)))
            .Message.ShouldBe("tenant-ingestion-write-completion-unresolved");
    }

    [Fact]
    public async Task LateRenewalAfterPriorWindowWallExpiryCannotResurrectExpiredAuthority()
    {
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var lease = new ActivityAuthority(clock);
        var waitForever = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool ranAfterLateRenewal = false;

        Task<object?> task = lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(10))),
            async ct =>
            {
                await waitForever.Task.WaitAsync(ct);
                ActivityAuthority.Checkpoint();
                ranAfterLateRenewal = true;
                return true;
            },
            default,
            renew: _ =>
            {
                // Advance only wall clock past the prior 10s deadline (without firing timers)
                // and return a brand-new 60s window anchored to the later clock.
                clock.AdvanceSelected("wall", TimeSpan.FromSeconds(6));
                return Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(60)));
            });

        clock.AdvanceBoth(TimeSpan.FromSeconds(5));
        await Should.ThrowAsync<OperationCanceledException>(() => task.WaitAsync(TimeSpan.FromSeconds(3)));
        ranAfterLateRenewal.ShouldBeFalse();
        ActivityAuthority.IsExecuting.ShouldBeFalse();
    }

    [Fact]
    public async Task PayloadSaveStopsAfterAcknowledgedWriteWhenWallClockExpiresBeforeFencedCleanup()
    {
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var dapr = Substitute.For<DaprClient>();
        dapr.SaveStateAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<WorkflowPayloadStoreEntry>(),
                Arg.Any<StateOptions?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                clock.AdvanceSelected("wall", TimeSpan.FromSeconds(6));
                return Task.CompletedTask;
            });
        var db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create(1));
        var redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        var store = new DaprWorkflowPayloadStore(dapr, Options.Create(new WorkflowPayloadStoreOptions()), clock, redis);
        var lease = new ActivityAuthority(clock);

        await Should.ThrowAsync<OperationCanceledException>(() => lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(5))),
            async ct => await store.SaveAsync(Tenant, Run, WorkflowPayloadKind.ChunkText, "bytes"u8.ToArray(), "0", ct).ConfigureAwait(false),
            default));

        dapr.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(DaprClient.DeleteStateAsync));
    }

    [Fact]
    public async Task DeleteCompatibilityHashesStopsBeforeRedisLuaWhenAuthorityExpiredOrCanceled()
    {
        var clock = new IndependentClock(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var db = Substitute.For<IDatabase>();
        var lease = new ActivityAuthority(clock);

        await Should.ThrowAsync<OperationCanceledException>(() => lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(clock, TimeSpan.FromSeconds(5))),
            async ct =>
            {
                clock.AdvanceSelected("wall", TimeSpan.FromSeconds(6));
                return await RedisProjectionFence.DeleteCompatibilityHashesAsync(db, [(RedisKey)$"{Tenant}:vec:{Run}"], ct).ConfigureAwait(false);
            },
            default));

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() =>
            RedisProjectionFence.DeleteCompatibilityHashesAsync(db, [(RedisKey)$"{Tenant}:vec:{Run}"], canceled.Token));

        db.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
    }

    [Fact]
    public async Task DeleteMemoryUnitGraphTombstoneWriteBlocksTenantPurgeUntilSettled()
    {
        const string caseId = "case-erasure";
        const string unitId = "unit-erasure";
        var operations = new HashSet<string>(StringComparer.Ordinal);
        IDatabase db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call =>
            {
                string script = call.ArgAt<string>(0);
                RedisValue[] args = call.ArgAt<RedisValue[]>(2);
                if (script.Contains("return redis.call('SADD',KEYS[1],ARGV[1])", StringComparison.Ordinal))
                {
                    operations.Add(args[0].ToString());
                    return Task.FromResult(RedisResult.Create(1L));
                }

                if (args.Length > 16 && args[16] == "observe")
                {
                    return Task.FromResult(RedisResult.Create(RedisValue.EmptyString));
                }

                if (script.EndsWith("return observeRetries(ARGV[1])", StringComparison.Ordinal))
                {
                    return Task.FromResult(RedisResult.Create(Array.Empty<RedisResult>()));
                }

                return Task.FromResult(RedisResult.Create(1L));
            });
        db.SetRemoveAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
            .Returns(call => Task.FromResult(operations.Remove(call.ArgAt<RedisValue>(1).ToString())));
        db.SetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(_ => Task.FromResult((long)operations.Count));
        db.SetMembersAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(Array.Empty<RedisValue>()));
        db.StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<bool>(), Arg.Any<When>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(true));
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(RedisValue.Null));
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);

        var tombstoneStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var neverFinish = new TaskCompletionSource<RedisResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        RedisResult unitScope = RedisResult.Create(
        [
            RedisResult.Create([RedisResult.Create([RedisResult.Create((RedisValue)1), RedisResult.Create((RedisValue)"scope")])]),
            RedisResult.Create([RedisResult.Create([RedisResult.Create([RedisResult.Create((RedisValue)2), RedisResult.Create((RedisValue)"unit")])])]),
            RedisResult.Create([RedisResult.Create(new RedisValue("Query internal execution time: 0.1 milliseconds"))]),
        ]);
        int queryCount = 0;
        IDatabase falkorDb = Substitute.For<IDatabase>();
        falkorDb.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(_ =>
            {
                if (Interlocked.Increment(ref queryCount) == 2)
                {
                    tombstoneStarted.TrySetResult();
                    return neverFinish.Task;
                }

                return Task.FromResult(unitScope);
            });
        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        falkor.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(falkorDb);

        var activity = new DeleteMemoryUnitProjectionActivity(redis, falkor, new GraphQueryBuilder(), workflowClient: Substitute.For<IDaprWorkflowClient>());
        var lease = new ActivityAuthority(_clock);
        using var stop = new CancellationTokenSource();
        Task<object?> run = lease.ExecuteAsync(
            _ => Task.FromResult(AuthorityWindow.FromRemaining(_clock, TimeSpan.FromSeconds(60))),
            async _ => await activity.RunAsync(
                Substitute.For<WorkflowActivityContext>(),
                new MemoryUnitDeletionProjectionInput(Tenant, caseId, unitId, [])).ConfigureAwait(false),
            stop.Token);

        await tombstoneStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        stop.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => run);

        queryCount.ShouldBe(2);
        operations.Count.ShouldBe(1);
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            TenantIngestionOwnership.PurgeAsync(redis, Tenant, null, default)))
            .Message.ShouldBe("tenant-ingestion-write-completion-unresolved");
    }

    private static (IConnectionMultiplexer Redis, HashSet<string> Operations) CreateTenantOperationsHarness()
    {
        var operations = new HashSet<string>(StringComparer.Ordinal);
        IDatabase db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call =>
            {
                RedisValue[] args = call.ArgAt<RedisValue[]>(2);
                operations.Add(args[0].ToString());
                return Task.FromResult(RedisResult.Create(1));
            });
        db.SetRemoveAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
            .Returns(call => Task.FromResult(operations.Remove(call.ArgAt<RedisValue>(1).ToString())));
        db.SetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(_ => Task.FromResult((long)operations.Count));
        db.StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<bool>(), Arg.Any<When>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(true));
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        return (redis, operations);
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
        Task<AuthorityWindow> resume = Gate(catalog).RequireAsync(Workflow, Run, owner, cancellation.Token);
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
            (await resume).TryGetRemaining(_clock, default, out _, out _, out TimeSpan remaining).ShouldBeTrue();
            remaining.ShouldBeGreaterThan(TimeSpan.Zero);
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

    private sealed class IndependentClock(DateTimeOffset start) : TimeProvider
    {
        private readonly FakeTimeProvider _timers = new(start);
        private DateTimeOffset _wall = start;
        private long _monotonicTicks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow() => _wall;

        public override long GetTimestamp() => _monotonicTicks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            => _timers.CreateTimer(callback, state, dueTime, period);

        public void AdvanceBoth(TimeSpan delta)
        {
            _wall += delta;
            _monotonicTicks += delta.Ticks;
            _timers.Advance(delta);
        }

        public void AdvanceSelected(string mode, TimeSpan delta)
        {
            switch (mode)
            {
                case "both":
                    AdvanceBoth(delta);
                    break;
                case "wall":
                    _wall += delta;
                    break;
                case "monotonic":
                    _monotonicTicks += delta.Ticks;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
    }
}
