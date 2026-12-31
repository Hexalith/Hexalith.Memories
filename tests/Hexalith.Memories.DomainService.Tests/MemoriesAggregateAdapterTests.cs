namespace Hexalith.Memories.DomainService.Tests;

using System.Text.Json;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.EventStore.Domain.States;
using Shouldly;

/// <summary>Uses the canonical SDK dispatcher/replay with existing pure commands, events, state and private setters.</summary>
public sealed class MemoriesAggregateAdapterTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Now = new(2026, 10, 24, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(MemoriesDomain.Tenants)]
    [InlineData(MemoriesDomain.Cases)]
    [InlineData(MemoriesDomain.MemoryUnits)]
    public void ReplayRouterOwnsOnlyItsExactPersistedDomainFallbackAndSdkType(string domain)
    {
        object adapter = domain switch
        {
            MemoriesDomain.Tenants => new MemoriesTenantAggregateAdapter(),
            MemoriesDomain.Cases => new MemoriesCaseAggregateAdapter(),
            _ => new MemoriesMemoryUnitAggregateAdapter(),
        };
        var synchronous = (IAggregateReplay)adapter;
        var asynchronous = (IAsyncAggregateReplay)adapter;
        foreach (string candidate in new[] { MemoriesDomain.Tenants, MemoriesDomain.Cases, MemoriesDomain.MemoryUnits, "foreign",
            nameof(MemoriesTenantAggregateAdapter), nameof(MemoriesCaseAggregateAdapter), nameof(MemoriesMemoryUnitAggregateAdapter) })
        {
            synchronous.CanReplayAggregateType(candidate).ShouldBe(candidate == domain || candidate == adapter.GetType().Name);
            asynchronous.CanReplayAggregateType(candidate).ShouldBe(candidate == domain || candidate == adapter.GetType().Name);
        }
        synchronous.CanReplayAggregateType(adapter.GetType().Name).ShouldBeTrue();
        asynchronous.CanReplayAggregateType(adapter.GetType().Name).ShouldBeTrue();
    }

    [Fact]
    public async Task TenantDecisionsPreserveOriginalEventsAndRehydrateSnapshotTailAndAdminReplay()
    {
        var aggregate = new MemoriesTenantAggregateAdapter();
        RegisterTenantCommand register = ProvisioningRegistration() with { GrantAppIds = ["app-a", "app-b"] };
        DomainResult first = await Process(aggregate, OperatorEnvelope(register), null);
        TenantProvisioningReceipt? receipt = JsonSerializer.Deserialize<TenantProvisioningReceipt>(first.ResultPayload!, Json);
        receipt.ShouldNotBeNull().Matches("tenant-a", "system:operator", 42, "attempt-1", TenantStatus.Provisioning).ShouldBeTrue();
        receipt.InitiatingIdentityFingerprint.ShouldBe(register.InitiatingIdentityFingerprint);
        receipt.GrantAppIds.ShouldBe(register.GrantAppIds);
        TenantRegisteredEvent registration = first.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantRegisteredEvent>();
        registration.GrantAppIds.ShouldBe(register.GrantAppIds);
        var snapshot = new MemoriesTenantAggregateState();
        snapshot.Apply(registration);
        JsonElement snapshotJson = JsonSerializer.SerializeToElement(snapshot, Json);
        snapshotJson.TryGetProperty("grantAppIds", out _).ShouldBeFalse();
        snapshotJson.GetRawText().ShouldNotContain("app-a");
        snapshotJson.GetProperty("grantAppIdsFingerprint").GetString().ShouldBe(TenantProvisioningGrant.Fingerprint(register.GrantAppIds));
        object provisioningState = new DomainServiceCurrentState(snapshotJson, [], 1, 1);
        DomainResult exactReplay = await Process(aggregate, OperatorEnvelope(register), provisioningState);
        exactReplay.IsNoOp.ShouldBeTrue();
        exactReplay.ResultPayload.ShouldBe(first.ResultPayload);
        DomainResult conflictingReplay = await Process(
            aggregate, OperatorEnvelope(register with { GrantAppIds = ["app-a"] }), provisioningState);
        conflictingReplay.Events.ShouldBeEmpty();
        conflictingReplay.ResultPayload.ShouldBe("false");
        var activate = new UpdateTenantLifecycleStatusCommand("tenant-a", TenantStatus.Active, Now)
        {
            InitiatingPrincipal = "system:operator",
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "attempt-1",
            GrantAppIds = register.GrantAppIds,
        };
        DomainResult conflictingActivation = await Process(
            aggregate, OperatorEnvelope(activate with { GrantAppIds = ["app-b"] }), provisioningState);
        conflictingActivation.Events.ShouldBeEmpty();
        conflictingActivation.ResultPayload.ShouldBe("false");
        DomainResult active = await Process(aggregate, OperatorEnvelope(activate),
            JsonSerializer.SerializeToElement(provisioningState, Json));
        JsonSerializer.Deserialize<TenantProvisioningReceipt>(active.ResultPayload!, Json)
            .ShouldNotBeNull().GrantAppIds.ShouldBe(register.GrantAppIds);
        active.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>().Status.ShouldBe(TenantStatus.Active);
        EventEnvelope tail = Stored(active.Events[0], MemoriesDomain.Tenants, "tenant-a", 2);
        DomainResult duplicate = await Process(aggregate, OperatorEnvelope(register), new DomainServiceCurrentState(JsonSerializer.SerializeToElement(snapshot, Json), [tail], 1, 2));
        duplicate.IsNoOp.ShouldBeTrue();
        DomainServiceWireResult refusal = DomainServiceWireResult.FromDomainResult(duplicate);
        refusal.Events.ShouldBeEmpty();
        refusal.ResultPayload.ShouldBe("false");
        using JsonDocument refusalJson = JsonDocument.Parse(refusal.ResultPayload!);
        refusalJson.RootElement.ValueKind.ShouldBe(JsonValueKind.False);
        AggregateReconstructionResult replay = aggregate.Replay(new("tenant-a", MemoriesDomain.Tenants, nameof(MemoriesTenantAggregateAdapter), "tenant-a", 2,
            [Replay(first.Events[0], 1), Replay(active.Events[0], 2)], true, "replay"));
        replay.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        using JsonDocument state = JsonDocument.Parse(replay.StateJson!);
        state.RootElement.GetProperty("tenantId").GetString().ShouldBe("tenant-a");
        state.RootElement.TryGetProperty("grantAppIds", out _).ShouldBeFalse();
        state.RootElement.GetRawText().ShouldNotContain("app-a");
        state.RootElement.GetProperty("grantAppIdsFingerprint").GetString().ShouldBe(snapshot.GrantAppIdsFingerprint);
        Enum.Parse<TenantStatus>(state.RootElement.GetProperty("status").GetString()!, ignoreCase: true).ShouldBe(TenantStatus.Active);
    }

    [Theory]
    [InlineData("missing-actor")]
    [InlineData("spoofed-actor")]
    [InlineData("missing-gateway-stamp")]
    [InlineData("different-gateway-actor")]
    [InlineData("wrong-tenant")]
    public async Task RegisterTenant_RequiresMatchingAuthenticatedGatewayActor(string scenario)
    {
        var aggregate = new MemoriesTenantAggregateAdapter();
        RegisterTenantCommand register = ProvisioningRegistration() with { GrantAppIds = ["app-a"] };
        CommandEnvelope envelope = OperatorEnvelope(register);
        envelope = scenario switch
        {
            "missing-actor" => OperatorEnvelope(register with { InitiatingPrincipal = null }),
            "spoofed-actor" => envelope with { UserId = "system:other" },
            "missing-gateway-stamp" => envelope with { Extensions = null },
            "different-gateway-actor" => envelope with
            {
                Extensions = new Dictionary<string, string>(envelope.Extensions!, StringComparer.Ordinal)
                {
                    [EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "system:other",
                },
            },
            _ => envelope with { TenantId = "foreign-tenant" },
        };
        await AssertScopeRefusal(
            () => Process(aggregate, envelope, null),
            scenario == "wrong-tenant"
                ? "The Memories command or replayed state does not match its authenticated aggregate scope."
                : "The tenant command does not match the authenticated operator.");
    }

    [Fact]
    public async Task BoundLifecycleRefusalIsExplicitAndLegacyNoOpOmitsPayload()
    {
        var aggregate = new MemoriesTenantAggregateAdapter();
        var legacy = new MemoriesTenantAggregateState();
        legacy.Apply(new TenantRegisteredEvent("tenant-a", "Synthetic", Now));
        legacy.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-a", TenantStatus.Active, Now));
        object legacyState = new DomainServiceCurrentState(JsonSerializer.SerializeToElement(legacy, Json), [], 2, 2);
        UpdateTenantLifecycleStatusCommand verify = new("tenant-a", TenantStatus.Active, Now);

        DomainResult unbound = await Process(aggregate, Envelope(verify), legacyState);
        DomainResult bound = await Process(aggregate, OperatorEnvelope(verify with { ProvisioningAttemptId = "wrong" }), legacyState);

        DomainServiceWireResult.FromDomainResult(unbound).ResultPayload.ShouldBeNull();
        DomainServiceWireResult refusal = DomainServiceWireResult.FromDomainResult(bound);
        refusal.Events.ShouldBeEmpty();
        refusal.ResultPayload.ShouldBe("false");
    }

    [Fact]
    public async Task DeletionTransitionRequiresItsGatewayAuthenticatedWorkflow()
    {
        var aggregate = new MemoriesTenantAggregateAdapter();
        UpdateTenantLifecycleStatusCommand command = new("tenant-a", TenantStatus.Deleting, Now)
        {
            ExpectedDeletionSourceStatus = TenantStatus.Active,
            DeletionWorkflowInstanceId = "delete-tenant-a-1",
        };

        await AssertScopeRefusal(() => Process(aggregate, OperatorEnvelope(command), null),
            "The tenant command does not match the authenticated operator.");
    }

    [Fact]
    public async Task CaseDecisionsUseTheSamePureSnapshotAndDeletionFold()
    {
        var aggregate = new MemoriesCaseAggregateAdapter();
        var create = new CreateCaseCommand("tenant-a", "case-a", "Synthetic", null, Now);
        DomainResult first = await Process(aggregate, Envelope(create), null);
        var snapshot = new CaseAggregateState(); snapshot.Apply(first.Events.Single().ShouldBeOfType<CaseCreatedEvent>());
        DomainResult deletion = await Process(aggregate, Envelope(new DeleteCaseCommand("tenant-a", "case-a", [], Now)),
            new DomainServiceCurrentState(JsonSerializer.SerializeToElement(snapshot, Json), [], 1, 1));
        deletion.Events.ShouldHaveSingleItem().ShouldBeOfType<CaseDeletionRequestedEvent>();
        (await Process(aggregate, Envelope(create), new DomainServiceCurrentState(null,
            [Stored(first.Events[0], MemoriesDomain.Cases, "case-a", 1), Stored(deletion.Events[0], MemoriesDomain.Cases, "case-a", 2)], 0, 2))).IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public async Task MemoryUnitDecisionsPreserveAnnotationAndDeleteIntentAndRejectAnotherCase()
    {
        var aggregate = new MemoriesMemoryUnitAggregateAdapter();
        var annotate = new RequestAnnotationCommand("tenant-a", "case-a", "unit-a", "target", "urn:synthetic", "Synthetic annotation", "note", "actor", Now);
        DomainResult first = await Process(aggregate, Envelope(annotate), null);
        var snapshot = new MemoryUnitAggregateState(); snapshot.Apply(first.Events.Single().ShouldBeOfType<AnnotationRequestedEvent>());
        object state = new DomainServiceCurrentState(JsonSerializer.SerializeToElement(snapshot, Json), [], 1, 1);
        DomainResult deletion = await Process(aggregate, Envelope(new DeleteMemoryUnitCommand("tenant-a", "case-a", "unit-a", [], Now)), state);
        deletion.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitDeletionRequestedEvent>();
        await AssertScopeRefusal(() => Process(aggregate, Envelope(new DeleteMemoryUnitCommand("tenant-a", "other-case", "unit-a", [], Now)), state));
        (await Process(aggregate, Envelope(annotate), state)).IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public async Task MemoryUnitIngestionAcceptanceDispatchesReplaysRejectsConflictAndRefusesForeignCase()
    {
        var aggregate = new MemoriesMemoryUnitAggregateAdapter();
        AcceptMemoryUnitIngestionCommand command = new(
            "tenant-a",
            "case-a",
            "unit-ing-1",
            "ingest-file",
            "tok-1",
            "file:///doc.txt",
            SourceType.File,
            "text/plain",
            "actor",
            new string('c', 64),
            12,
            "cause-1",
            "corr-1");

        DomainResult first = await Process(aggregate, Envelope(command), null);
        first.IsSuccess.ShouldBeTrue();
        MemoryUnitIngestionAcceptedEvent accepted = first.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>();

        MemoryUnitAggregateState snapshot = new();
        snapshot.Apply(accepted);
        object state = new DomainServiceCurrentState(JsonSerializer.SerializeToElement(snapshot, Json), [], 1, 1);

        DomainResult replay = await Process(aggregate, Envelope(command), state);
        replay.IsNoOp.ShouldBeTrue();

        DomainResult conflict = await Process(aggregate, Envelope(command with { PayloadSha256 = new string('d', 64) }), state);
        conflict.IsRejection.ShouldBeTrue();
        MemoryUnitIngestionConflictRejectionEvent rejection = conflict.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
        rejection.Reason.ShouldBe("ingestion-identity-conflict");

        await AssertScopeRefusal(() => Process(aggregate, Envelope(command with { CaseId = "other-case" }), state));

        // Event-tail reconstruction (SnapshotState: null) including a persisted rejection event must fold cleanly.
        object tailState = new DomainServiceCurrentState(
            null,
            [
                Stored(accepted, MemoriesDomain.MemoryUnits, "unit-ing-1", 1),
                Stored(rejection, MemoriesDomain.MemoryUnits, "unit-ing-1", 2),
            ],
            0,
            2);
        (await Process(aggregate, Envelope(command), tailState)).IsNoOp.ShouldBeTrue();
        (await Process(aggregate, Envelope(command with { MetadataSha256 = new string('e', 64) }), tailState))
            .Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>()
            .Reason.ShouldBe("ingestion-identity-conflict");

        // Admin IAggregateReplay.Replay with accepted + persisted rejection events must succeed without MissingApplyMethodException.
        AggregateReconstructionResult adminReplay = aggregate.Replay(new(
            "tenant-a",
            MemoriesDomain.MemoryUnits,
            nameof(MemoriesMemoryUnitAggregateAdapter),
            "unit-ing-1",
            2,
            [Replay(accepted, 1), Replay(rejection, 2)],
            true,
            "replay"));
        adminReplay.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        using JsonDocument replayedDoc = JsonDocument.Parse(adminReplay.StateJson!);
        replayedDoc.RootElement.GetProperty("ingestionAccepted").GetBoolean().ShouldBeTrue();
        replayedDoc.RootElement.GetProperty("operationScope").GetString().ShouldBe("ingest-file");
        replayedDoc.RootElement.GetProperty("ingestedBy").GetString().ShouldBe("actor");
    }

    [Theory]
    [InlineData("tenant")]
    [InlineData("domain")]
    [InlineData("aggregate")]
    [InlineData("snapshot")]
    [InlineData("tail")]
    [InlineData("window")]
    public async Task ForeignEnvelopeSnapshotOrTailFailsBeforeAnyDecision(string changed)
    {
        var aggregate = new MemoriesCaseAggregateAdapter();
        CommandEnvelope command = Envelope(new CreateCaseCommand("tenant-a", "case-a", "Synthetic", null, Now));
        object? state = null;
        if (changed == "tenant") { command = command with { TenantId = "other-tenant" }; }
        if (changed == "domain") { command = command with { Domain = MemoriesDomain.Tenants }; }
        if (changed == "aggregate") { command = command with { AggregateId = "other-case" }; }
        if (changed == "snapshot") { state = JsonSerializer.SerializeToElement(new { tenantId = "other-tenant", caseId = "case-a", name = "Synthetic" }, Json); }
        if (changed == "tail")
        {
            EventEnvelope own = Stored(new CaseCreatedEvent("tenant-a", "case-a", "Synthetic", null, Now), MemoriesDomain.Cases, "case-a", 1);
            state = new DomainServiceCurrentState(null, [new(own.Metadata with { TenantId = "other-tenant" }, own.Payload, own.Extensions)], 0, 1);
        }
        if (changed == "window") { state = new DomainServiceCurrentState(null, [], 0, 1); }
        await AssertScopeRefusal(() => Process(aggregate, command, state), changed == "tail"
            ? "The Memories event state crosses its authenticated stream scope."
            : changed == "window" ? "The Memories command state is not a complete snapshot/tail window."
            : "The Memories command or replayed state does not match its authenticated aggregate scope.");
    }

    [Fact]
    public async Task AmendmentRequiresGatewayPrincipalAndTenantAndReplaysOriginalReceipt()
    {
        var adapter = new MemoriesTenantAggregateAdapter();
        var legacy = new MemoriesTenantAggregateState();
        legacy.Apply(new TenantRegisteredEvent("tenant-a", "Synthetic", Now));
        legacy.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-a", TenantStatus.Active, Now));
        JsonElement snapshot = JsonSerializer.SerializeToElement(legacy, Json);
        string[] members = Enumerable.Range(0, 5000).Select(i => $"worker-{i:D5}").ToArray();
        var command = new AmendTenantGrantCommand("tenant-a", new("id-1", 0, members, []), null,
            "system:operator", new string('A', 64), 7);
        CommandEnvelope envelope = OperatorEnvelope(command);
        object source = new DomainServiceCurrentState(snapshot, [], 2, 2);
        await AssertScopeRefusal(() => Process(adapter, envelope with { TenantId = "tenant-b" }, source));
        await AssertScopeRefusal(() => Process(adapter, envelope with { UserId = "system:other" }, source),
            "The tenant command does not match the authenticated operator.");
        await AssertScopeRefusal(() => Process(adapter, envelope with { Extensions = null }, source),
            "The tenant command does not match the authenticated operator.");
        DomainResult committed = await Process(adapter, envelope, source);
        TenantGrantAmendedEvent receipt = committed.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantGrantAmendedEvent>();
        receipt.Confirms(command).ShouldBeTrue();
        EventEnvelope tail = Stored(receipt, MemoriesDomain.Tenants, "tenant-a", 3);
        DomainResult replay = await Process(adapter, envelope, new DomainServiceCurrentState(snapshot, [tail], 2, 3));
        replay.Events.ShouldBeEmpty();
        replay.ResultPayload.ShouldBe(committed.ResultPayload);
        JsonSerializer.Serialize(receipt, Json).Length.ShouldBeGreaterThan(65_536);
        replay.ResultPayload!.Length.ShouldBeLessThan(256);
        TenantGrantReceipt compact = JsonSerializer.Deserialize<TenantGrantReceipt>(replay.ResultPayload!, Json).ShouldNotBeNull();
        compact.Verify(command with { OperatorArtifactRevision = 8 }).ShouldNotBeNull().Amendment.OperatorArtifactRevision.ShouldBe(7);
        (compact with { OperatorArtifactRevision = 6 }).Verify(command).ShouldBeNull();
        legacy.Apply(receipt);
        object folded = new DomainServiceCurrentState(JsonSerializer.SerializeToElement(legacy, Json), [], 3, 3);
        (await Process(adapter, envelope, folded)).ResultPayload.ShouldBe(committed.ResultPayload);
    }

    [Fact]
    public async Task DeletionCommands_PinCurrentServerEnforcedGatewayBoundary()
    {
        var aggregate = new MemoriesTenantAggregateAdapter();
        TenantDeletionEvidence evidence = new("tenant-a", "system:deleter", new string('B', 64), 7);

        // Legacy Deleting commands do not verify a gateway actor and return no explicit refusal payload on no-op.
        var legacyState = new MemoriesTenantAggregateState();
        legacyState.Apply(new TenantRegisteredEvent("tenant-a", "Legacy", Now));
        legacyState.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-a", TenantStatus.Active, Now));
        var legacyDelete = new UpdateTenantLifecycleStatusCommand("tenant-a", TenantStatus.Deleting, Now)
        {
            DeletionEvidence = evidence,
        };
        DomainResult legacyAccepted = await Process(
            aggregate, Envelope(legacyDelete), JsonSerializer.SerializeToElement(legacyState, Json));
        legacyAccepted.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>()
            .DeletionEvidence.ShouldBe(evidence);
        legacyState.Apply(legacyAccepted.Events[0].ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        DomainResult legacyNoOp = await Process(
            aggregate, Envelope(legacyDelete with { DeletionEvidence = evidence with { InitiatingPrincipal = "system:other" } }),
            JsonSerializer.SerializeToElement(legacyState, Json));
        legacyNoOp.Events.ShouldBeEmpty();
        legacyNoOp.ResultPayload.ShouldBeNull();

        // Bound Deleting commands verify the deletion workflow instance ID as gateway actor, not DeletionEvidence.InitiatingPrincipal.
        var boundState = new MemoriesTenantAggregateState();
        RegisterTenantCommand register = ProvisioningRegistration();
        boundState.Apply(MemoriesTenantAggregate.Handle(register, null).Events.Single().ShouldBeOfType<TenantRegisteredEvent>());
        boundState.Apply(MemoriesTenantAggregate.Handle(new UpdateTenantLifecycleStatusCommand("tenant-a", TenantStatus.Active, Now)
        {
            InitiatingPrincipal = "system:operator",
            InitiatingIdentityFingerprint = register.InitiatingIdentityFingerprint,
            OperatorArtifactRevision = register.OperatorArtifactRevision,
            ProvisioningAttemptId = register.ProvisioningAttemptId,
        }, boundState).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        var boundDelete = new UpdateTenantLifecycleStatusCommand("tenant-a", TenantStatus.Deleting, Now)
        {
            InitiatingIdentityFingerprint = register.InitiatingIdentityFingerprint,
            OperatorArtifactRevision = register.OperatorArtifactRevision,
            ProvisioningAttemptId = register.ProvisioningAttemptId,
            ExpectedDeletionSourceStatus = TenantStatus.Active,
            DeletionWorkflowInstanceId = "delete-tenant-a-1",
            DeletionEvidence = evidence,
        };
        CommandEnvelope workflowEnvelope = Envelope(boundDelete) with
        {
            UserId = "delete-tenant-a-1",
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [EventStoreGatewayVerifiedOrigin.ExtensionKey] = "memories",
                [EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "delete-tenant-a-1",
            },
        };
        DomainResult boundAccepted = await Process(
            aggregate, workflowEnvelope, JsonSerializer.SerializeToElement(boundState, Json));
        JsonSerializer.Deserialize<TenantProvisioningReceipt>(boundAccepted.ResultPayload!, Json)
            .ShouldNotBeNull().DeletionEvidence.ShouldBe(evidence);
        await AssertScopeRefusal(
            () => Process(aggregate, OperatorEnvelope(boundDelete), JsonSerializer.SerializeToElement(boundState, Json)),
            "The tenant command does not match the authenticated operator.");
    }

    private static async Task AssertScopeRefusal(Func<Task<DomainResult>> action, string reason = "The Memories command or replayed state does not match its authenticated aggregate scope.")
    {
        Exception failure = await Should.ThrowAsync<Exception>(action);
        Exception refusal = failure is System.Reflection.TargetInvocationException invocation ? invocation.InnerException! : failure;
        refusal.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe(reason);
    }

    private static Task<DomainResult> Process(IDomainProcessor processor, CommandEnvelope command, object? state) => processor.ProcessAsync(command, state);
    private static RegisterTenantCommand ProvisioningRegistration()
        => new("tenant-a", "Synthetic", Now)
        {
            InitiatingPrincipal = "system:operator",
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "attempt-1",
        };

    private static CommandEnvelope OperatorEnvelope<T>(T command) where T : IMemoriesCommandContract
        => Envelope(command) with
        {
            UserId = "system:operator",
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [EventStoreGatewayVerifiedOrigin.ExtensionKey] = "memories",
                [EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "system:operator",
            },
        };

    private static CommandEnvelope Envelope<T>(T command) where T : IMemoriesCommandContract
        => new("message", "tenant-a", T.Domain, command.AggregateId, T.CommandType, JsonSerializer.SerializeToUtf8Bytes(command, Json), "correlation", null, "actor", null);
    private static EventEnvelope Stored(IEventPayload payload, string domain, string aggregate, long sequence)
        => new(new("message-" + sequence, aggregate, domain, "tenant-a", domain, sequence, sequence, Now, "correlation", "cause", "actor", "v1", payload.GetType().FullName!, 1, "json"), JsonSerializer.SerializeToUtf8Bytes(payload, payload.GetType(), Json), null);
    private static ReplayEventEnvelope Replay(IEventPayload payload, long sequence)
        => new(sequence, payload.GetType().FullName!, JsonSerializer.SerializeToUtf8Bytes(payload, payload.GetType(), Json), "json", 1, "message-" + sequence, null, null);
}
