// <copyright file="DaprIngestionWorkflowSchedulerTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Ingestion;

using System.Reflection;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Common.Serialization;
using Dapr.Workflow;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Tests.Admission;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public sealed class DaprIngestionWorkflowSchedulerTests
{
    [Fact]
    public async Task OrdinaryScheduleRefusesCallerSelectedFailedRetryIdentity()
    {
        var workflow = NSubstitute.Substitute.For<Dapr.Workflow.IDaprWorkflowClient>();
        var payloads = NSubstitute.Substitute.For<IWorkflowPayloadStore>();
        var scheduler = new DaprIngestionWorkflowScheduler(workflow, payloads,
            new IngestionWorkflowConfigurationCapture(Microsoft.Extensions.Options.Options.Create(new IngestionSettings()),
                Microsoft.Extensions.Options.Options.Create(new Hexalith.Memories.Server.NaturalLanguage.NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), NSubstitute.Substitute.For<IIngestionWorkflowInFlightRegistry>(), TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DaprIngestionWorkflowScheduler>.Instance);
        var input = new IngestionInput { TenantId = "tenant", CaseId = "case", SourceUri = "file:///source", ContentType = "text/plain",
            SourceType = SourceType.File, IngestedBy = "user", ContentBytes = [1], FailedRetry = new("foreign", "foreign-output") };
        IngestionInput ordinary = input with { FailedRetry = null };
        var valid = new ProjectionRevision(9, 1, 1);
        await Should.ThrowAsync<ArgumentException>(() => scheduler.ScheduleAcceptedAsync("ordinary", input, valid, default, null));
        await Should.ThrowAsync<ArgumentException>(() => scheduler.ScheduleAcceptedAsync("ordinary", ordinary, new(0, 1, 1), default, null));
        await Should.ThrowAsync<ArgumentException>(() => scheduler.ScheduleAcceptedAsync("ordinary", ordinary with { Revision = valid }, valid, default, null));
        await Should.ThrowAsync<ArgumentException>(() => scheduler.ScheduleAsync("ordinary", ordinary with { Revision = valid }));
        await Should.ThrowAsync<ArgumentException>(() => scheduler.ScheduleAsync("ordinary", input));
        await Should.ThrowAsync<ArgumentException>(() => scheduler.ScheduleAsync("ordinary", ordinary with { AdmissionFence = "caller" }));
        workflow.ReceivedCalls().ShouldBeEmpty();
        payloads.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ScheduleAsync_WhenWorkflowSchedulesSuccessfully_TracksInstance()
    {
        IDaprWorkflowClient workflowClient = Substitute.For<IDaprWorkflowClient>();
        workflowClient.ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow),
            "instance-1",
            Arg.Any<IngestionInput>(),
            null,
            Arg.Any<CancellationToken>())
            .Returns("instance-1");
        IIngestionWorkflowInFlightRegistry registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        DaprIngestionWorkflowScheduler scheduler = CreateScheduler(workflowClient, registry);
        IngestionInput input = CreateInput();

        string instanceId = await scheduler.ScheduleAsync("instance-1", input, CancellationToken.None);

        instanceId.ShouldBe("instance-1");
        await registry.Received(1).TrackAsync(
            Arg.Is<IngestionWorkflowInFlightEntry>(entry =>
                entry!.TenantId == "tenant-a" && entry.InstanceId == "instance-1"),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScheduleAsync_InlineBytes_SendsCapturedClaimCheckedInputToDapr(bool confirmedAcceptance)
    {
        IDaprWorkflowClient workflowClient = Substitute.For<IDaprWorkflowClient>();
        workflowClient.ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow),
            "instance-claim-check",
            Arg.Any<IngestionInput>(),
            null,
            Arg.Any<CancellationToken>())
            .Returns("instance-claim-check");
        IWorkflowPayloadStore payloadStore = Substitute.For<IWorkflowPayloadStore>();
        byte[] contentBytes = [4, 8, 15, 16, 23, 42];
        WorkflowPayloadReference payloadReference = new(
            "instance-claim-check:sourcebytes:hash:source",
            "hash",
            contentBytes.Length,
            WorkflowPayloadKind.SourceBytes,
            "tenant-a",
            "instance-claim-check");
        payloadStore.SaveAsync(
            "tenant-a",
            "instance-claim-check",
            WorkflowPayloadKind.SourceBytes,
            Arg.Any<ReadOnlyMemory<byte>>(),
            "source",
            Arg.Any<CancellationToken>())
            .Returns(payloadReference);
        IngestionWorkflowConfigurationCapture configurationCapture = new(
            Options.Create(new IngestionSettings
            {
                RetryPolicies = new Dictionary<string, ActivityRetryPolicy>(StringComparer.Ordinal)
                {
                    ["ExtractContentActivity"] = new ActivityRetryPolicy
                    {
                        MaxAttempts = 7,
                        FirstRetryIntervalSeconds = 11,
                        BackoffCoefficient = 1.25,
                        MaxRetryIntervalSeconds = 71,
                    },
                },
            }),
            Options.Create(new NaturalLanguageDescriptionOptions { PersistInMetadata = true }));
        IIngestionWorkflowInFlightRegistry registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        DaprIngestionWorkflowScheduler scheduler = CreateScheduler(
            workflowClient,
            registry,
            payloadStore,
            configurationCapture);
        WorkflowTraceContext traceContext = new()
        {
            TraceParent = "00-11111111111111111111111111111111-2222222222222222-01",
            TraceState = "vendor=scheduler-proof",
        };
        IngestionInput input = CreateInput() with
        {
            SourceUri = "file:///evidence.txt",
            SourceType = SourceType.File,
            ContentBytes = contentBytes,
            ContentType = "application/x-scheduler-proof",
            IngestedBy = "scheduler-proof@test.local",
            CausationId = "causation-scheduler-proof",
            CorrelationId = "correlation-scheduler-proof",
            TraceContext = traceContext,
            Metadata = new Dictionary<string, MetadataField>(StringComparer.Ordinal)
            {
                ["evidence.kind"] = new("schedule-proof", MetadataOrigin.Human, 1.0f),
            },
        };
        using CancellationTokenSource cancellationSource = new();
        CancellationToken cancellationToken = cancellationSource.Token;

        ProjectionRevision? revision = confirmedAcceptance ? new(9_007_199_254_740_993L, 1, 1) : null;
        string result = revision is null
            ? await scheduler.ScheduleAsync("instance-claim-check", input, cancellationToken)
            : (await scheduler.ScheduleAcceptedAsync("instance-claim-check", input, revision, cancellationToken, null)).InstanceId;

        result.ShouldBe("instance-claim-check");
        await workflowClient.Received(1).ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow),
            "instance-claim-check",
            Arg.Is<IngestionInput>(scheduled =>
                scheduled!.TenantId == input.TenantId
                && scheduled.CaseId == input.CaseId
                && scheduled.SourceUri == input.SourceUri
                && scheduled.SourceType == input.SourceType
                && scheduled.ContentType == input.ContentType
                && scheduled.IngestedBy == input.IngestedBy
                && scheduled.CausationId == input.CausationId
                && scheduled.CorrelationId == input.CorrelationId
                && ReferenceEquals(scheduled.TraceContext, traceContext)
                && scheduled.ContentBytes == null
                && scheduled.PayloadReference == payloadReference
                && scheduled.Revision == revision
                && scheduled.Metadata == input.Metadata
                && scheduled.WorkflowConfiguration != null
                && scheduled.WorkflowConfiguration.NaturalLanguage.PersistInMetadata
                && scheduled.WorkflowConfiguration.Retry.ActivityOverrides["ExtractContentActivity"].MaxAttempts == 7
                && scheduled.WorkflowConfiguration.Retry.ActivityOverrides["ExtractContentActivity"].FirstRetryIntervalSeconds == 11
                && scheduled.WorkflowConfiguration.Retry.ActivityOverrides["ExtractContentActivity"].BackoffCoefficient == 1.25
                && scheduled.WorkflowConfiguration.Retry.ActivityOverrides["ExtractContentActivity"].MaxRetryIntervalSeconds == 71),
            null,
            cancellationToken);
        await payloadStore.Received(1).SaveAsync(
            "tenant-a",
            "instance-claim-check",
            WorkflowPayloadKind.SourceBytes,
            Arg.Is<ReadOnlyMemory<byte>>(payload => payload!.ToArray().SequenceEqual(contentBytes)),
            "source",
            cancellationToken);
    }

    [Fact]
    public async Task ScheduleAsync_WhenWorkflowScheduleFails_RemovesTrackedInstance()
    {
        IDaprWorkflowClient workflowClient = Substitute.For<IDaprWorkflowClient>();
        workflowClient.ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow),
            "instance-1",
            Arg.Any<IngestionInput>(),
            null,
            Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new InvalidOperationException("scheduler unavailable")));
        IIngestionWorkflowInFlightRegistry registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        DaprIngestionWorkflowScheduler scheduler = CreateScheduler(workflowClient, registry);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => scheduler.ScheduleAsync("instance-1", CreateInput(), CancellationToken.None));

        await registry.Received(1).TrackAsync(
            Arg.Is<IngestionWorkflowInFlightEntry>(entry =>
                entry!.TenantId == "tenant-a" && entry.InstanceId == "instance-1"),
            Arg.Any<CancellationToken>());
        await registry.Received(1).RemoveAsync("instance-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ScheduleAsync_WhenTrackingFails_DoesNotScheduleWorkflow()
    {
        IDaprWorkflowClient workflowClient = Substitute.For<IDaprWorkflowClient>();
        IIngestionWorkflowInFlightRegistry registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        registry.TrackAsync(Arg.Any<IngestionWorkflowInFlightEntry>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("redis unavailable")));
        DaprIngestionWorkflowScheduler scheduler = CreateScheduler(workflowClient, registry);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => scheduler.ScheduleAsync("instance-1", CreateInput(), CancellationToken.None));

        await workflowClient.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepeatedCompletedSourceMatchesSavedCopyBeforeScheduling(bool refresh)
    {
        const string unit = "instance-1";
        var revision = new ProjectionRevision(3, 1, 1);
        var original = CreateInput() with
        {
            SourceUri = "file:///accepted", SourceType = SourceType.File, ContentBytes = [5, 6],
            RefreshExistingSource = refresh, IdempotencyToken = "same", SourceRevisionNumber = refresh ? 3 : 0,
        };
        var payloads = Substitute.For<IWorkflowPayloadStore>();
        var previous = IngestionPayloadClaimCheck.GetSourceReference("previous", original)!;
        var request = refresh ? original : original with { PayloadReference = previous, ContentBytes = null };
        payloads.ReadAsync(previous, original.TenantId, "previous", WorkflowPayloadKind.SourceBytes, Arg.Any<CancellationToken>())
            .Returns(original.ContentBytes!);
        string? digest = refresh ? SourceRefreshProtocol.CreateIdentityDigest(original.SourceUri, original.ContentType,
            original.SourceRevisionNumber, original.Metadata, original.ContentBytes!) : null;
        var saved = original with
        {
            Revision = revision, SourceInventoryTracked = true, ContentBytes = null, RefreshIdentityDigest = digest,
            PayloadReference = IngestionPayloadClaimCheck.GetSourceReference(unit, original),
        };
        var entry = new SourceInventoryEntry(original.CaseId, unit, SourceInventoryStore.TokenHash(original.IdempotencyToken),
            unit, "Completed", SchedulingState: "Scheduled", SourcePayloadReference: saved.PayloadReference,
            SourceRevisionNumber: refresh ? 3 : null, RefreshIdentityDigest: digest);
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase().Returns(db);
        var inventory = new SourceInventoryStore(redis, Substitute.For<IQueryCursorCodec>());
        db.StringGetAsync(SourceInventoryStore.BuildKey(original.TenantId, original.SourceUri))
            .Returns((RedisValue)JsonSerializer.Serialize(new SourceInventorySnapshot(original.TenantId, original.SourceUri,
                "version", Entries: [entry]), JsonSerializerOptions.Web));
        var client = Substitute.For<IDaprWorkflowClient>();
        var completed = Workflow(unit, saved, WorkflowRuntimeStatus.Completed);
        client.GetWorkflowStateAsync(unit, true, Arg.Any<CancellationToken>()).Returns(completed);
        var registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        var proxies = Substitute.For<IActorProxyFactory>();
        WorkAdmissionActorSubstitute.Install(proxies);
        var admission = new WorkAdmission(proxies);
        var owner = admission.Tenant(WorkAdmission.Partition(original.TenantId));
        var scheduler = CreateScheduler(client, registry, payloads, inventory: inventory, admission: admission,
            refresh: new RefreshPublicationStore(redis, inventory, redis));
        var pending = new WorkReservation(unit, "deployment", WorkKind.Ingestion, unit, DateTimeOffset.UtcNow) { PendingClaim = "mine" };
        var token = TestContext.Current.CancellationToken;
        (await scheduler.ScheduleAcceptedAdmittedAsync(unit, request, revision, pending, token, null)).ShouldBe((unit, false));
        (await scheduler.ScheduleAcceptedAsync(unit, request, revision, token, null)).ShouldBe((unit, false));
        await owner.Received(1).ReleaseUndispatchedAsync(unit, "mine");
        await owner.DidNotReceive().FindAsync(unit);
        await owner.DidNotReceiveWithAnyArgs().ReleaseAsync(default!, default!);
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
        registry.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SchedulingConflictSettlesOnlyTheAdmittedClaim(bool completed)
    {
        const string unit = "instance-1";
        var proxies = Substitute.For<IActorProxyFactory>();
        WorkAdmissionActorSubstitute.Install(proxies);
        var admission = new WorkAdmission(proxies);
        var input = CreateInput();
        var owner = admission.Tenant(WorkAdmission.Partition(input.TenantId));
        owner.PrepareProducerClaimAsync(unit).Returns("mine");
        owner.ReserveProducerAsync(unit, "mine")
            .Returns(new WorkReservation(unit, "deployment", WorkKind.Ingestion, unit, DateTimeOffset.UtcNow) { PendingClaim = "mine" });
        var revision = new ProjectionRevision(3, 1, 1);
        var client = Substitute.For<IDaprWorkflowClient>();
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase().Returns(db);
        var inventory = new SourceInventoryStore(redis, Substitute.For<IQueryCursorCodec>());
        var entry = new SourceInventoryEntry(input.CaseId, unit, SchedulingState: "Scheduled");
        RedisValue Snapshot(SourceInventoryEntry item) => JsonSerializer.Serialize(
            new SourceInventorySnapshot(input.TenantId, input.SourceUri, "version", Entries: [item]), JsonSerializerOptions.Web);
        db.StringGetAsync(SourceInventoryStore.BuildKey(input.TenantId, input.SourceUri)).Returns(
            Snapshot(entry), Snapshot(completed ? entry with { State = "Completed", MemoryUnitId = unit } : entry));
        db.StringGetAsync(UnitOwnershipAuthority.ProducerScopeKey(input.TenantId, unit))
            .Returns(UnitOwnershipAuthority.ProducerScope(input.TenantId, unit, input.CaseId, string.Empty));
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create((RedisValue)1));
        var active = Workflow(unit, input with { SourceInventoryTracked = true, Revision = revision }, WorkflowRuntimeStatus.Running);
        client.GetWorkflowStateAsync(unit, true, Arg.Any<CancellationToken>()).Returns(Task.FromResult<WorkflowState>(null!), Task.FromResult(active));
        var scheduler = CreateScheduler(client, Substitute.For<IIngestionWorkflowInFlightRegistry>(), inventory: inventory, admission: admission);
        (await scheduler.ScheduleAcceptedAsync(unit, input, revision, TestContext.Current.CancellationToken, null)).ShouldBe((unit, false));
        await owner.Received(completed ? 1 : 0).ReleaseUndispatchedAsync(unit, "mine");
        await owner.Received(completed ? 0 : 1).ConfirmIngestionDispatchAsync(unit, "deployment");
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
    }

    /// <summary>A reloaded scheduler can repair a stopped producer using only the captured live execution.</summary>
    [Theory]
    [InlineData("matching")]
    [InlineData("intent")]
    [InlineData("foreign")]
    [InlineData("replaced")]
    [InlineData("missing")]
    public async Task ConvergenceRequiresTheExactInterruptedReservation(string scenario)
    {
        const string unit = "instance-1";
        var token = TestContext.Current.CancellationToken;
        var (owner, control, _) = WorkAdmissionQuotaTests.CreateOwners();
        var original = (await owner.ReserveAsync(unit, WorkKind.Ingestion, unit)).ShouldNotBeNull();
        var unrelated = (await control.ReserveAsync(unit, WorkKind.Ingestion, unit)).ShouldNotBeNull();
        if (scenario == "replaced")
        {
            (await owner.ReleaseUndispatchedAsync(unit, original.PendingClaim!)).ShouldBeTrue();
            (await owner.ReserveAsync(unit, WorkKind.Ingestion, unit)).ShouldNotBeNull().Fence.ShouldNotBe(original.Fence);
        }

        var live = (await owner.FindAsync(unit)).ShouldNotBeNull();
        var input = CreateInput() with { Revision = new(7, 1, 1), SourceInventoryTracked = true };
        var client = Substitute.For<IDaprWorkflowClient>();
        var durable = input with
        {
            IngestedBy = scenario == "intent" ? "another-operator" : input.IngestedBy,
            AdmissionFence = scenario switch { "foreign" => unrelated.Fence, "missing" => null, _ => original.Fence },
        };
        client.GetWorkflowStateAsync(unit, true, token).Returns(Workflow(unit, durable, WorkflowRuntimeStatus.Running));
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(new ActorId(WorkAdmission.Partition(input.TenantId)), nameof(TenantWorkQuotaActor),
            Arg.Any<ActorProxyOptions?>()).Returns(owner);
        var registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        var scheduler = CreateScheduler(client, registry, admission: new WorkAdmission(proxies));
        if (scenario == "matching")
        {
            (await scheduler.TryConvergeExistingWorkflowAsync(unit, input, token)).ShouldBeTrue();
            (await owner.FindAsync(unit)).ShouldNotBeNull().PendingClaim.ShouldBeNull();
            (await owner.ReserveExecutingIngestionAsync(unit)).ShouldNotBeNull().Fence.ShouldBe(original.Fence);
        }
        else
        {
            await Should.ThrowAsync<InvalidOperationException>(() => scheduler.TryConvergeExistingWorkflowAsync(unit, input, token));
            (await owner.FindAsync(unit)).ShouldBe(live);
            registry.ReceivedCalls().ShouldBeEmpty();
        }
        (await control.FindAsync(unit)).ShouldBe(unrelated);
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task UnversionedQuotaRefusalPrecedesClaimCheckAndInventoryWrites()
    {
        var (admission, _) = WorkAdmissionActorSubstitute.Refusing(WorkKind.Ingestion);
        var redis = Substitute.For<IConnectionMultiplexer>();
        var payloads = Substitute.For<IWorkflowPayloadStore>();
        var inventory = new SourceInventoryStore(redis, Substitute.For<IQueryCursorCodec>());
        var scheduler = CreateScheduler(Substitute.For<IDaprWorkflowClient>(), Substitute.For<IIngestionWorkflowInFlightRegistry>(),
            payloads, inventory: inventory, admission: admission);
        var request = CreateInput() with { SourceUri = "file:///input", SourceType = SourceType.File, ContentBytes = [1] };
        await Should.ThrowAsync<WorkAdmissionRefusedException>(() =>
            scheduler.ScheduleAsync("instance-1", request, TestContext.Current.CancellationToken));
        redis.ReceivedCalls().ShouldBeEmpty();
        payloads.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("tracking", true)]
    [InlineData("absent", true)]
    [InlineData("unknown", false)]
    [InlineData("cancelled", false)]
    [InlineData("terminal", true)]
    public async Task ResumeReleasesOwnClaimOnlyBeforeDispatchOrOnProvenAbsence(string outcome, bool release)
    {
        const string unit = "instance-1";
        var proxies = Substitute.For<IActorProxyFactory>();
        WorkAdmissionActorSubstitute.Install(proxies);
        var admission = new WorkAdmission(proxies);
        var owner = admission.Tenant(WorkAdmission.Partition("tenant-a"));
        owner.PrepareProducerClaimAsync(unit).Returns("mine");
        owner.ReserveProducerAsync(unit, "mine")
            .Returns(new WorkReservation(unit, "deployment", WorkKind.Ingestion, unit, DateTimeOffset.UtcNow) { PendingClaim = "mine" });
        var registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        if (outcome == "tracking")
        {
            registry.TrackAsync(Arg.Any<IngestionWorkflowInFlightEntry>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new IOException("tracking")));
        }

        var client = Substitute.For<IDaprWorkflowClient>();
        client.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), unit, Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(outcome == "cancelled" ? new OperationCanceledException() : new IOException("lost")));
        if (outcome == "unknown")
        {
            client.GetWorkflowStateAsync(unit, true, Arg.Any<CancellationToken>()).Returns(Task.FromException<WorkflowState>(new IOException("unknown")));
        }

        if (outcome == "terminal")
        {
            client.GetWorkflowStateAsync(unit, true, Arg.Any<CancellationToken>())
                .Returns(Workflow(unit, CreateInput() with { Revision = new(3, 1, 1) }, WorkflowRuntimeStatus.Canceled));
        }

        var scheduler = CreateScheduler(client, registry, admission: admission);
        Exception? failure = null;
        try
        {
            await scheduler.ScheduleAcceptedAsync(unit, CreateInput(), new(3, 1, 1), TestContext.Current.CancellationToken, null);
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        DaprIngestionWorkflowScheduler.IsHandoffAmbiguous(failure.ShouldNotBeNull()).ShouldBe(!release);
        await owner.Received(release ? 1 : 0).ReleaseUndispatchedAsync(unit, "mine");
        if (outcome == "terminal")
        {
            await owner.DidNotReceiveWithAnyArgs().ConfirmIngestionDispatchAsync(default!, default!);
        }

        await owner.DidNotReceiveWithAnyArgs().ReleaseAsync(default!, default!);
        await client.Received(outcome == "tracking" ? 0 : 1).ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow), unit, Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(WorkflowRuntimeStatus.Canceled)]
    [InlineData(WorkflowRuntimeStatus.Failed)]
    [InlineData(WorkflowRuntimeStatus.Suspended)]
    [InlineData(WorkflowRuntimeStatus.Terminated)]
    [InlineData(WorkflowRuntimeStatus.Completed)]
    [InlineData(null)]
    public async Task SchedulingConflictRequiresObservedWorkflowProofEvenWithCompletedInventory(WorkflowRuntimeStatus? status)
    {
        const string unit = "instance-1";
        var token = TestContext.Current.CancellationToken;
        var input = CreateInput() with { SourceInventoryTracked = true, Revision = new(3, 1, 1) };
        var client = Substitute.For<IDaprWorkflowClient>();
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase().Returns(db);
        var inventory = new SourceInventoryStore(redis, Substitute.For<IQueryCursorCodec>());
        var entry = new SourceInventoryEntry(input.CaseId, unit, MemoryUnitId: unit, State: "Completed", SchedulingState: "Scheduled");
        db.StringGetAsync(SourceInventoryStore.BuildKey(input.TenantId, input.SourceUri))
            .Returns((RedisValue)JsonSerializer.Serialize(new SourceInventorySnapshot(input.TenantId, input.SourceUri,
                "version", Entries: [entry]), JsonSerializerOptions.Web));
        var scheduler = CreateScheduler(client, Substitute.For<IIngestionWorkflowInFlightRegistry>(), inventory: inventory);
        if (status.HasValue)
        {
            client.GetWorkflowStateAsync(unit, true, token).Returns(Workflow(unit, input, status.Value));
        }
        (await scheduler.TryConvergeExistingWorkflowAsync(unit, input, token)).ShouldBe(status is null or WorkflowRuntimeStatus.Completed);
        foreach (var other in new[] { input with { CaseId = "foreign" }, input with { Revision = new(4, 1, 1) } })
        {
            client.GetWorkflowStateAsync(unit, true, token).Returns(Workflow(unit, other, WorkflowRuntimeStatus.Completed));
            await Should.ThrowAsync<InvalidOperationException>(() => scheduler.TryConvergeExistingWorkflowAsync(unit, input, token));
        }
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MatchingCanceledWorkflowNeverConfirmsAProducerOrSchedulesAgain(bool existsInitially)
    {
        const string unit = "instance-1";
        var proxies = Substitute.For<IActorProxyFactory>();
        WorkAdmissionActorSubstitute.Install(proxies);
        var admission = new WorkAdmission(proxies);
        var owner = admission.Tenant(WorkAdmission.Partition("tenant-a"));
        var work = new WorkReservation(unit, "deployment", WorkKind.Ingestion, unit, DateTimeOffset.UtcNow) { PendingClaim = "mine" };
        owner.PrepareProducerClaimAsync(unit).Returns("mine");
        owner.ReserveProducerAsync(unit, "mine").Returns(work);
        var client = Substitute.For<IDaprWorkflowClient>();
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase().Returns(db);
        var inventory = new SourceInventoryStore(redis, Substitute.For<IQueryCursorCodec>());
        var request = CreateInput();
        var revision = new ProjectionRevision(3, 1, 1);
        var input = request with { SourceInventoryTracked = true, Revision = revision };
        var canceled = Workflow(unit, input, WorkflowRuntimeStatus.Canceled);
        var entry = new SourceInventoryEntry(input.CaseId, unit, SchedulingState: "Scheduled");
        db.StringGetAsync(SourceInventoryStore.BuildKey(input.TenantId, input.SourceUri))
            .Returns((RedisValue)JsonSerializer.Serialize(new SourceInventorySnapshot(input.TenantId, input.SourceUri,
                "version", Entries: [entry]), JsonSerializerOptions.Web));
        client.GetWorkflowStateAsync(unit, true, Arg.Any<CancellationToken>()).Returns(canceled);
        var registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        var scheduler = CreateScheduler(client, registry, inventory: inventory, admission: admission);
        var token = TestContext.Current.CancellationToken;
        if (existsInitially)
        {
            await Should.ThrowAsync<InvalidOperationException>(() => scheduler.ScheduleAcceptedAdmittedAsync(unit, request, revision, work, token, null));
        }
        else
        {
            (await scheduler.TryConvergeExistingWorkflowAsync(unit, input, token, work)).ShouldBeFalse();
            (await scheduler.TryInspectOrConvergeAfterScheduleFailureAsync(unit, input, token, work)).ShouldBe((false, false));
        }

        await owner.DidNotReceiveWithAnyArgs().ConfirmIngestionDispatchAsync(default!, default!);
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
        registry.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task RepeatedAmbiguousHandoffsRetainOneSlotAndAllowHealthyDispatch()
    {
        const string unit = "instance-1";
        var (owner, _, _) = WorkAdmissionQuotaTests.CreateOwners();
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(owner);
        var admission = new WorkAdmission(proxies);
        var client = Substitute.For<IDaprWorkflowClient>();
        int attempts = 0;
        client.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), unit, Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(_ => ++attempts <= 64 ? Task.FromException<string>(new OperationCanceledException()) : Task.FromResult(unit));
        var scheduler = CreateScheduler(client, Substitute.For<IIngestionWorkflowInFlightRegistry>(), admission: admission);
        Task<(string, bool)> ScheduleAsync() => scheduler.ScheduleAcceptedAsync(unit, CreateInput(), new(3, 1, 1), TestContext.Current.CancellationToken, null);
        string? fence = null;
        for (int i = 0; i < 64; i++)
        {
            OperationCanceledException? failure = null;
            try
            {
                await ScheduleAsync();
            }
            catch (OperationCanceledException ex)
            {
                failure = ex;
            }

            DaprIngestionWorkflowScheduler.IsHandoffAmbiguous(failure.ShouldNotBeNull()).ShouldBeTrue();
            WorkReservation saved = (await owner.GetOutstandingAsync()).Single();
            fence ??= saved.Fence;
            saved.Fence.ShouldBe(fence);
            saved.PendingClaim.ShouldBeNull();
            saved.AdditionalClaims.ShouldBeNull();
            (await owner.ReserveAsync("other", WorkKind.Ingestion, "other")).ShouldBeNull();
        }

        (await ScheduleAsync()).ShouldBe((unit, true));
        attempts.ShouldBe(65);
        (await owner.TryStartAsync(unit, fence!)).ShouldBeTrue();
    }

    private static WorkflowState Workflow(string unit, IngestionInput input, WorkflowRuntimeStatus status)
    {
        var serializer = new JsonDaprSerializer(MemoriesJsonContext.Options);
        Type type = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", true)!;
        object metadata = Activator.CreateInstance(type, unit, nameof(IngestionWorkflow), status,
            DateTime.UtcNow, DateTime.UtcNow, serializer)!;
        type.GetProperty("SerializedInput")!.SetValue(metadata, serializer.Serialize(input));
        return (WorkflowState)Activator.CreateInstance(typeof(WorkflowState), BindingFlags.Instance | BindingFlags.NonPublic, null, [metadata], null)!;
    }

    private static DaprIngestionWorkflowScheduler CreateScheduler(
        IDaprWorkflowClient workflowClient,
        IIngestionWorkflowInFlightRegistry registry,
        IWorkflowPayloadStore? payloadStore = null,
        IngestionWorkflowConfigurationCapture? workflowConfigurationCapture = null,
        SourceInventoryStore? inventory = null, WorkAdmission? admission = null, RefreshPublicationStore? refresh = null)
        => new(
            workflowClient,
            payloadStore ?? Substitute.For<IWorkflowPayloadStore>(),
            workflowConfigurationCapture ?? new IngestionWorkflowConfigurationCapture(
                Options.Create(new IngestionSettings()),
                Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(),
            registry,
            TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance, inventory, refresh, admission);

    private static IngestionInput CreateInput()
        => new()
        {
            TenantId = "tenant-a",
            CaseId = "case-a",
            SourceUri = "https://example.test/source",
            ContentType = "text/plain",
            SourceType = SourceType.Url,
            IngestedBy = "tester",
        };
}
