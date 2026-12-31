// <copyright file="AggregateCommandHandlerTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests.Domain;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.EventStore.Domain.States;

using Shouldly;

public sealed class AggregateCommandHandlerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 7, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateCase_WhenStateIsEmpty_EmitsCaseCreatedEvent()
    {
        MemoriesDomainResult result = CaseAggregate.Handle(
            new CreateCaseCommand("tenant-1", "case-1", "Case 1", "Description", FixedNow),
            state: null);

        result.IsSuccess.ShouldBeTrue();
        CaseCreatedEvent @event = result.Events.ShouldHaveSingleItem().ShouldBeOfType<CaseCreatedEvent>();
        @event.TenantId.ShouldBe("tenant-1");
        @event.CaseId.ShouldBe("case-1");
        @event.Name.ShouldBe("Case 1");
    }

    [Fact]
    public void CreateCase_WhenStateAlreadyExists_IsNoOp()
    {
        CaseAggregateState state = new();
        state.Apply(new CaseCreatedEvent("tenant-1", "case-1", "Case 1", null, FixedNow));

        MemoriesDomainResult result = CaseAggregate.Handle(
            new CreateCaseCommand("tenant-1", "case-1", "Case 1", null, FixedNow),
            state);

        result.IsNoOp.ShouldBeTrue();
        result.Events.ShouldBeEmpty();
    }

    [Fact]
    public void CreateCase_WhenRequiredInputIsMissing_RejectsCommand()
    {
        Should.Throw<ArgumentException>(() =>
            CaseAggregate.Handle(new CreateCaseCommand("tenant-1", "case-1", string.Empty, null, FixedNow), null));
    }

    [Fact]
    public void RequestAnnotation_WhenStateIsEmpty_EmitsAnnotationRequestedEvent()
    {
        MemoriesDomainResult result = MemoryUnitAggregate.Handle(
            new RequestAnnotationCommand(
                "tenant-1",
                "case-1",
                "annotation-1",
                "target-1",
                "annotation://target-1/annotation-1",
                "Looks relevant",
                "note",
                "user-1",
                FixedNow),
            state: null);

        result.IsSuccess.ShouldBeTrue();
        AnnotationRequestedEvent @event = result.Events.ShouldHaveSingleItem().ShouldBeOfType<AnnotationRequestedEvent>();
        @event.AnnotationMemoryUnitId.ShouldBe("annotation-1");
        @event.TargetMemoryUnitId.ShouldBe("target-1");
        @event.CaseId.ShouldBe("case-1");
    }

    [Fact]
    public void RequestAnnotation_WhenDuplicateAnnotationStateExists_IsNoOp()
    {
        MemoryUnitAggregateState state = new();
        state.Apply(new AnnotationRequestedEvent(
            "tenant-1",
            "case-1",
            "annotation-1",
            "target-1",
            "annotation://target-1/annotation-1",
            "Looks relevant",
            "note",
            "user-1",
            FixedNow));

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(
            new RequestAnnotationCommand(
                "tenant-1",
                "case-1",
                "annotation-1",
                "target-1",
                "annotation://target-1/annotation-1",
                "Looks relevant",
                "note",
                "user-1",
                FixedNow),
            state);

        result.IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public void DeleteMemoryUnit_WhenStateIsNotDeleted_EmitsDeletionRequestedEvent()
    {
        MemoriesDomainResult result = MemoryUnitAggregate.Handle(
            new DeleteMemoryUnitCommand("tenant-1", "case-1", "mu-1", ["annotation-1"], FixedNow),
            state: null);

        MemoryUnitDeletionRequestedEvent @event =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitDeletionRequestedEvent>();
        @event.TenantId.ShouldBe("tenant-1");
        @event.CaseId.ShouldBe("case-1");
        @event.MemoryUnitId.ShouldBe("mu-1");
        @event.AnnotationMemoryUnitIds.ShouldBe(["annotation-1"]);
    }

    [Fact]
    public void ForeignDeletionCannotRewriteCommittedOwnershipOrBlockAnExactRetry()
    {
        AcceptMemoryUnitIngestionCommand command = CreateAcceptCommand();
        MemoryUnitAggregateState state = new();
        state.Apply(MemoryUnitAggregate.Handle(command, null).Events.Single().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>());
        var delete = new DeleteMemoryUnitCommand(command.TenantId, command.CaseId, command.MemoryUnitId, [], FixedNow);
        foreach (var conflict in new[] { delete with { CaseId = "foreign" }, delete with { TenantId = "other" }, delete with { MemoryUnitId = "other" } })
        {
            var result = MemoryUnitAggregate.Handle(conflict, state);
            result.IsRejection.ShouldBeTrue();
            state.Apply(result.Events.Single().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>());
            state.DeletionRequested.ShouldBeFalse();
            MemoryUnitAggregate.Handle(command, state).IsNoOp.ShouldBeTrue();
        }

        state.Apply(MemoryUnitAggregate.Handle(delete, state).Events.Single().ShouldBeOfType<MemoryUnitDeletionRequestedEvent>());
        MemoryUnitAggregate.Handle(delete, state).IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public void DeleteCase_WhenAlreadyDeletionRequested_IsNoOp()
    {
        CaseAggregateState state = new();
        state.Apply(new CaseCreatedEvent("tenant-1", "case-1", "Case 1", null, FixedNow));
        state.Apply(new CaseDeletionRequestedEvent("tenant-1", "case-1", ["mu-1"], FixedNow));

        MemoriesDomainResult result = CaseAggregate.Handle(
            new DeleteCaseCommand("tenant-1", "case-1", ["mu-1"], FixedNow),
            state);

        result.IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public void RegisterTenant_PropagatesOperatorEvidenceToTheEventAndFold()
    {
        RegisterTenantCommand command = new("tenant-1", "Tenant 1", FixedNow)
        {
            InitiatingPrincipal = "system:operator",
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "attempt-1",
            GrantAppIds = ["App-a", "app-b"],
        };
        TenantRegisteredEvent registered = MemoriesTenantAggregate.Handle(command, null)
            .Events.ShouldHaveSingleItem().ShouldBeOfType<TenantRegisteredEvent>();
        var state = new MemoriesTenantAggregateState();
        state.Apply(registered);

        registered.TenantId.ShouldBe(command.TenantId);
        registered.InitiatingPrincipal.ShouldBe(command.InitiatingPrincipal);
        registered.OperatorArtifactRevision.ShouldBe(command.OperatorArtifactRevision);
        registered.InitiatingIdentityFingerprint.ShouldBe(command.InitiatingIdentityFingerprint);
        state.InitiatingIdentityFingerprint.ShouldBe(command.InitiatingIdentityFingerprint);
        state.TenantId.ShouldBe(command.TenantId);
        state.InitiatingPrincipal.ShouldBe(command.InitiatingPrincipal);
        state.OperatorArtifactRevision.ShouldBe(command.OperatorArtifactRevision);
        registered.GrantAppIds.ShouldBe(command.GrantAppIds);
        registered.SchemaGeneration.ShouldBe(1);
        registered.EmbeddingConfigurationEpoch.ShouldBe(1);
        state.SchemaGeneration.ShouldBe(registered.SchemaGeneration);
        state.EmbeddingConfigurationEpoch.ShouldBe(registered.EmbeddingConfigurationEpoch);
        state.GrantAppIdsFingerprint.ShouldBe(TenantProvisioningGrant.Fingerprint(command.GrantAppIds));
    }

    [Fact]
    public void RegisterTenant_ExistingStateRetainsItsFirstRegistrationEvidence()
    {
        var state = new MemoriesTenantAggregateState();
        state.Apply(new TenantRegisteredEvent("tenant-1", "Tenant 1", FixedNow) { InitiatingPrincipal = "system:operator", OperatorArtifactRevision = 42, ProvisioningAttemptId = "attempt-1" });
        state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Active, FixedNow));

        MemoriesTenantAggregate.Handle(
            new RegisterTenantCommand("tenant-1", "Tenant 1", FixedNow) { InitiatingPrincipal = "system:other-operator", OperatorArtifactRevision = 43, ProvisioningAttemptId = "attempt-1" }, state).IsNoOp.ShouldBeTrue();
        state.Apply(new TenantRegisteredEvent("tenant-2", "Tenant 2", FixedNow) { InitiatingPrincipal = "system:other-operator", OperatorArtifactRevision = 43, ProvisioningAttemptId = "attempt-1" });

        state.TenantId.ShouldBe("tenant-1");
        state.InitiatingPrincipal.ShouldBe("system:operator");
        state.OperatorArtifactRevision.ShouldBe(42);
        state.Status.ShouldBe(TenantStatus.Active);
    }

    [Fact]
    public void RegisterTenant_LegacyRegistrationKeepsItsUnrecordedEvidence()
    {
        var state = new MemoriesTenantAggregateState();
        state.Apply(new TenantRegisteredEvent("tenant-1", "Tenant 1", FixedNow));
        state.Apply(new TenantRegisteredEvent("tenant-1", "Tenant 1", FixedNow) { InitiatingPrincipal = "system:operator", OperatorArtifactRevision = 42, ProvisioningAttemptId = "attempt-1" });

        state.TenantId.ShouldBe("tenant-1");
        state.InitiatingPrincipal.ShouldBeNull();
        state.OperatorArtifactRevision.ShouldBeNull();
        state.GrantAppIdsFingerprint.ShouldBeNull();
        state.SchemaGeneration.ShouldBeNull();
        state.EmbeddingConfigurationEpoch.ShouldBeNull();
    }

    [Fact]
    public void GrantEvidenceFingerprintSeparatesOrdinalMembersAndAbsentEvidence()
    {
        TenantProvisioningGrant.Fingerprint(null).ShouldBeNull();
        TenantProvisioningGrant.Fingerprint([]).ShouldNotBeNullOrEmpty();
        TenantProvisioningGrant.Fingerprint(["ab", "c"]).ShouldNotBe(TenantProvisioningGrant.Fingerprint(["a", "bc"]));
        TenantProvisioningGrant.Fingerprint(["App"]).ShouldNotBe(TenantProvisioningGrant.Fingerprint(["app"]));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TenantProvisioning_ExactFailedPredecessorOwnsRetryAndFencesOtherDecisions(bool recordedSet, bool hasMembers)
    {
        const string tenant = "tenant-1";
        const string principal = "system:operator";
        var first = new RegisterTenantCommand(tenant, "Initial name", FixedNow)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "first",
            GrantAppIds = recordedSet ? hasMembers ? ["App-a", "app-b"] : [] : null,
        };
        MemoriesDomainResult registration = MemoriesTenantAggregate.Handle(first, null);
        var state = new MemoriesTenantAggregateState();
        state.Apply(registration.Events.Single().ShouldBeOfType<TenantRegisteredEvent>());
        MemoriesTenantAggregate.Handle(first with { ProvisioningAttemptId = "competing" }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(first with { InitiatingPrincipal = "system:other" }, state).ProvisioningReceipt.ShouldBeNull();

        IReadOnlyList<string>? conflictingSet = recordedSet ? hasMembers ? ["app-a", "app-b"] : null : [];
        MemoriesTenantAggregate.Handle(first with { GrantAppIds = conflictingSet }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(first, state).ProvisioningReceipt.ShouldNotBeNull().GrantAppIds.ShouldBe(first.GrantAppIds);

        var terminal = new UpdateTenantLifecycleStatusCommand(tenant, TenantStatus.Failed, FixedNow)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "first",
            GrantAppIds = first.GrantAppIds,
        };
        MemoriesTenantAggregate.Handle(terminal with { GrantAppIds = conflictingSet }, state).ProvisioningReceipt.ShouldBeNull();
        state.Apply(MemoriesTenantAggregate.Handle(terminal, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        MemoriesTenantAggregate.Handle(terminal with { GrantAppIds = conflictingSet }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(terminal, state).ProvisioningReceipt.ShouldNotBeNull().GrantAppIds.ShouldBe(first.GrantAppIds);
        var retry = first with { ExpectedPreviousProvisioningAttemptId = "first", ProvisioningAttemptId = "second" };
        MemoriesTenantAggregate.Handle(retry with { ExpectedPreviousProvisioningAttemptId = "older" }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(retry with { OperatorArtifactRevision = 43 }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(retry with { InitiatingIdentityFingerprint = new string('B', 64) }, state)
            .ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(retry with { GrantAppIds = conflictingSet }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesDomainResult replacement = MemoriesTenantAggregate.Handle(retry, state);
        replacement.ProvisioningReceipt.ShouldNotBeNull().GrantAppIds.ShouldBe(first.GrantAppIds);
        replacement.ProvisioningReceipt.ShouldNotBeNull().Matches(tenant, principal, 42, "second", TenantStatus.Provisioning).ShouldBeTrue();
        state.Apply(replacement.Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        state.SchemaGeneration.ShouldBe(1);
        state.EmbeddingConfigurationEpoch.ShouldBe(1);

        MemoriesTenantAggregate.Handle(retry with { ProvisioningAttemptId = "competing" }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(first, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(terminal, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(terminal with
        {
            Status = TenantStatus.Deleting,
            InitiatingPrincipal = null,
            ExpectedDeletionSourceStatus = TenantStatus.Failed,
        }, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(retry, state).ProvisioningReceipt.ShouldBe(replacement.ProvisioningReceipt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TenantProvisioning_DeletionFailureDiffersFromSchedulingRollback(bool schedulingRollback)
    {
        const string tenant = "tenant-1";
        const string principal = "system:operator";
        var register = new RegisterTenantCommand(tenant, "Initial name", FixedNow)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "first",
        };
        var state = new MemoriesTenantAggregateState();
        state.Apply(MemoriesTenantAggregate.Handle(register, null).Events.Single().ShouldBeOfType<TenantRegisteredEvent>());
        var failed = new UpdateTenantLifecycleStatusCommand(tenant, TenantStatus.Failed, FixedNow)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "first",
        };
        state.Apply(MemoriesTenantAggregate.Handle(failed, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        state.Apply(MemoriesTenantAggregate.Handle(failed with
        {
            Status = TenantStatus.Deleting,
            InitiatingPrincipal = null,
            ExpectedDeletionSourceStatus = TenantStatus.Failed,
            DeletionEvidence = new(tenant, "system:deleter", new string('B', 64), 1),
            DeletionWorkflowInstanceId = "delete-1",
        }, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        state.Apply(MemoriesTenantAggregate.Handle(failed with
        {
            InitiatingPrincipal = null,
            ExpectedDeletionSourceStatus = TenantStatus.Deleting,
            DeletionEvidence = new(tenant, "system:deleter", new string('B', 64), 1),
            DeletionWorkflowInstanceId = "delete-1",
            ExpectedDeletionWorkflowInstanceId = "delete-1",
            IsDeletionSchedulingRollback = schedulingRollback,
        }, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());

        MemoriesDomainResult retry = MemoriesTenantAggregate.Handle(register with
        {
            ProvisioningAttemptId = "second",
            ExpectedPreviousProvisioningAttemptId = "first",
        }, state);
        (retry.ProvisioningReceipt is not null).ShouldBe(schedulingRollback);
    }

    [Theory]
    [InlineData("Tenant-1")]
    [InlineData("system")]
    [InlineData("index")]
    [InlineData("tenant-")]
    [InlineData("-tenant")]
    [InlineData("tenant_a")]
    public void RegisterTenant_RefusesInvalidProvisioningTenant(string tenantId)
    {
        RegisterTenantCommand command = new(tenantId, "Tenant 1", FixedNow)
        {
            InitiatingPrincipal = "system:operator",
            InitiatingIdentityFingerprint = new string('A', 64),
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "attempt-1",
        };

        MemoriesDomainResult result = MemoriesTenantAggregate.Handle(command, null);
        result.Events.ShouldBeEmpty();
        result.ProvisioningReceipt.ShouldBeNull();
    }

    [Fact]
    public void DeletionClaimAndReclaim_FenceStaleClaimantsAndTerminalUpdates()
    {
        const string tenant = "tenant-1";
        const string principal = "system:operator";
        string identityFingerprint = new('A', 64);
        RegisterTenantCommand registration = new(tenant, "Initial name", FixedNow)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = identityFingerprint,
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "provision-1",
        };
        var state = new MemoriesTenantAggregateState();
        state.Apply(MemoriesTenantAggregate.Handle(registration, null).Events.Single().ShouldBeOfType<TenantRegisteredEvent>());
        UpdateTenantLifecycleStatusCommand active = new(tenant, TenantStatus.Active, FixedNow)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = identityFingerprint,
            OperatorArtifactRevision = 42,
            ProvisioningAttemptId = "provision-1",
        };
        state.Apply(MemoriesTenantAggregate.Handle(active, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        UpdateTenantLifecycleStatusCommand firstClaim = active with
        {
            Status = TenantStatus.Deleting,
            InitiatingPrincipal = null,
            ExpectedDeletionSourceStatus = TenantStatus.Active,
            DeletionEvidence = new(tenant, "system:deleter", new string('B', 64), 1),
            DeletionWorkflowInstanceId = "delete-1",
        };
        state.Apply(MemoriesTenantAggregate.Handle(firstClaim, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        MemoriesTenantAggregate.Handle(firstClaim, state).ProvisioningReceipt.ShouldNotBeNull().DeletionWorkflowInstanceId.ShouldBe("delete-1");
        MemoriesDomainResult replayedClaim = MemoriesTenantAggregate.Handle(
            firstClaim with { DeletionWorkflowInstanceId = "competing-claim" }, state);
        replayedClaim.IsNoOp.ShouldBeTrue();
        replayedClaim.ProvisioningReceipt.ShouldNotBeNull().DeletionWorkflowInstanceId.ShouldBe("delete-1");

        UpdateTenantLifecycleStatusCommand reclaim = firstClaim with
        {
            ExpectedDeletionSourceStatus = TenantStatus.Deleting,
            DeletionWorkflowInstanceId = "delete-2",
            ExpectedDeletionWorkflowInstanceId = "delete-1",
        };
        TenantDeletionEvidence original = firstClaim.DeletionEvidence.ShouldNotBeNull();
        state.DeletionEvidence.ShouldBe(original);
        foreach (TenantDeletionEvidence? other in new TenantDeletionEvidence?[]
        {
            null,
            original with { BoundTenantId = "tenant-2" },
            original with { InitiatingPrincipal = "system:other" },
            original with { IdentityFingerprint = new string('C', 64) },
        })
        {
            foreach (var claim in new[] { firstClaim, reclaim })
            {
                var denied = MemoriesTenantAggregate.Handle(claim with { DeletionEvidence = other }, state);
                denied.Events.ShouldBeEmpty();
                denied.ProvisioningReceipt.ShouldBeNull();
            }
        }

        reclaim = reclaim with { DeletionEvidence = original with { OperatorArtifactRevision = 2 } };
        state.Apply(MemoriesTenantAggregate.Handle(reclaim, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        state.DeletionEvidence.ShouldBe(original);
        reclaim = reclaim with { DeletionEvidence = original };
        MemoriesTenantAggregate.Handle(reclaim, state).ProvisioningReceipt.ShouldNotBeNull().DeletionWorkflowInstanceId.ShouldBe("delete-2");
        MemoriesDomainResult replayedReclaim = MemoriesTenantAggregate.Handle(
            reclaim with { DeletionWorkflowInstanceId = "competing-reclaim" }, state);
        replayedReclaim.IsNoOp.ShouldBeTrue();
        replayedReclaim.ProvisioningReceipt.ShouldNotBeNull().DeletionWorkflowInstanceId.ShouldBe("delete-2");
        MemoriesTenantAggregate.Handle(firstClaim with { DeletionWorkflowInstanceId = "stale-first-claim" }, state)
            .ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(reclaim with
        {
            DeletionWorkflowInstanceId = "stale-reclaim",
            ExpectedDeletionWorkflowInstanceId = "unrelated",
        }, state).ProvisioningReceipt.ShouldBeNull();

        UpdateTenantLifecycleStatusCommand staleFailure = reclaim with
        {
            Status = TenantStatus.Failed,
            DeletionEvidence = new(tenant, "system:deleter", new string('B', 64), 1),
            DeletionWorkflowInstanceId = "delete-1",
        };
        MemoriesTenantAggregate.Handle(staleFailure, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(staleFailure with { Status = TenantStatus.Active, IsDeletionSchedulingRollback = true }, state)
            .ProvisioningReceipt.ShouldBeNull();
        UpdateTenantLifecycleStatusCommand currentFailure = staleFailure with
        {
            DeletionWorkflowInstanceId = "delete-2",
            ExpectedDeletionWorkflowInstanceId = "delete-2",
        };
        state.Apply(MemoriesTenantAggregate.Handle(currentFailure, state).Events.Single().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        MemoriesTenantAggregate.Handle(staleFailure, state).ProvisioningReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(currentFailure, state).ProvisioningReceipt.ShouldNotBeNull().DeletionWorkflowInstanceId.ShouldBe("delete-2");
    }

    [Fact]
    public void TenantLifecycleStatus_WhenStatusIsChanged_EmitsStatusEvent()
    {
        TenantDeletionEvidence evidence = new("tenant-1", "system:deleter", new string('B', 64), 1);
        MemoriesTenantAggregateState state = new();
        state.Apply(new TenantRegisteredEvent("tenant-1", "Tenant 1", FixedNow));
        state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Active, FixedNow));

        MemoriesDomainResult result = MemoriesTenantAggregate.Handle(
            new UpdateTenantLifecycleStatusCommand("tenant-1", TenantStatus.Deleting, FixedNow)
            {
                DeletionEvidence = evidence,
            },
            state);

        TenantLifecycleStatusUpdatedEvent @event =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>();
        @event.Status.ShouldBe(TenantStatus.Deleting);
        @event.DeletionEvidence.ShouldBe(evidence);

        state.Apply(@event);
        TenantDeletionEvidence laterRevision = evidence with { OperatorArtifactRevision = 2 };
        MemoriesTenantAggregate.Handle(
            new UpdateTenantLifecycleStatusCommand("tenant-1", TenantStatus.Failed, FixedNow)
            {
                DeletionEvidence = laterRevision,
            },
            state).IsNoOp.ShouldBeTrue();
    }

    [Theory]
    [InlineData("missing-evidence")]
    [InlineData("invalid-evidence")]
    [InlineData("pre-upgrade-deleting")]
    [InlineData("pre-upgrade-workflow-id")]
    [InlineData("different-operator")]
    public void TenantLifecycleStatus_LegacyStream_RejectsUnauthorizedDeletion(string scenario)
    {
        TenantDeletionEvidence original = new("tenant-1", "system:deleter", new string('B', 64), 1);
        MemoriesTenantAggregateState state = new();
        state.Apply(new TenantRegisteredEvent("tenant-1", "Tenant 1", FixedNow));
        state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Active, FixedNow));
        TenantDeletionEvidence? candidate = original;
        switch (scenario)
        {
            case "missing-evidence":
                candidate = null;
                break;
            case "invalid-evidence":
                candidate = original with { IdentityFingerprint = "short" };
                break;
            case "pre-upgrade-deleting":
                state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Deleting, FixedNow));
                break;
            case "pre-upgrade-workflow-id":
                state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Deleting, FixedNow)
                {
                    NewDeletionWorkflowInstanceId = "delete-tenant-1-legacy",
                });
                state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Failed, FixedNow));
                break;
            case "different-operator":
                state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Deleting, FixedNow)
                {
                    DeletionEvidence = original,
                });
                state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-1", TenantStatus.Failed, FixedNow));
                candidate = original with { InitiatingPrincipal = "system:other" };
                break;
        }

        MemoriesTenantAggregate.Handle(
            new UpdateTenantLifecycleStatusCommand("tenant-1", TenantStatus.Deleting, FixedNow)
            {
                DeletionEvidence = candidate,
            },
            state).IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenStateIsEmpty_EmitsAcceptedEvent()
    {
        AcceptMemoryUnitIngestionCommand command = CreateAcceptCommand();

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(command, state: null);

        result.IsSuccess.ShouldBeTrue();
        result.IsRejection.ShouldBeFalse();
        MemoryUnitIngestionAcceptedEvent @event =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>();
        @event.TenantId.ShouldBe("tenant-1");
        @event.CaseId.ShouldBe("case-1");
        @event.MemoryUnitId.ShouldBe("mu-1");
        @event.OperationScope.ShouldBe("ingest-file");
        @event.IdempotencyToken.ShouldBe("tok-1");
        @event.SourceUri.ShouldBe("file:///doc.txt");
        @event.SourceType.ShouldBe(SourceType.File);
        @event.ContentType.ShouldBe("text/plain");
        @event.IngestedBy.ShouldBe("user-1");
        @event.PayloadSha256.ShouldBe(new string('a', 64));
        @event.PayloadByteLength.ShouldBe(42);
        @event.CausationId.ShouldBe("cause-1");
        @event.CorrelationId.ShouldBe("corr-1");
        @event.MetadataSha256.ShouldBe(new string('e', 64));
        @event.SourceRevisionNumber.ShouldBeNull();
        @event.ExpectedMemoryUnitId.ShouldBeNull();
        @event.ReopenSourceVersion.ShouldBeNull();
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenExactRepeat_IsNoOp()
    {
        AcceptMemoryUnitIngestionCommand command = CreateAcceptCommand();
        MemoriesDomainResult first = MemoryUnitAggregate.Handle(command, state: null);
        MemoryUnitAggregateState state = new();
        state.Apply(first.Events.Single().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>());

        MemoriesDomainResult replay = MemoryUnitAggregate.Handle(command, state);

        replay.IsNoOp.ShouldBeTrue();
        replay.IsRejection.ShouldBeFalse();
        replay.Events.ShouldBeEmpty();
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenConflictingFieldReusesIdentity_EmitsRejectionEventForEveryIntentField()
    {
        AcceptMemoryUnitIngestionCommand firstCommand = CreateAcceptCommand() with
        {
            OperationScope = "ingest-refresh",
            SourceRevisionNumber = 2,
            ExpectedMemoryUnitId = "mu-prev",
            ReopenSourceVersion = "ver-1",
        };
        MemoriesDomainResult first = MemoryUnitAggregate.Handle(firstCommand, state: null);
        MemoryUnitAggregateState state = new();
        state.Apply(first.Events.Single().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>());

        AcceptMemoryUnitIngestionCommand[] conflictingVariants =
        [
            firstCommand with { PayloadSha256 = new string('b', 64) },
            firstCommand with { PayloadByteLength = 99 },
            firstCommand with { SourceUri = "file:///other.txt" },
            firstCommand with { ContentType = "application/pdf" },
            firstCommand with { SourceType = SourceType.Event },
            firstCommand with { OperationScope = "ingest-file" },
            firstCommand with { IdempotencyToken = "tok-2" },
            firstCommand with { IngestedBy = "user-2" },
            firstCommand with { CausationId = "cause-2" },
            firstCommand with { CorrelationId = "corr-2" },
            firstCommand with { MetadataSha256 = new string('f', 64) },
            firstCommand with { SourceRevisionNumber = 3 },
            firstCommand with { ExpectedMemoryUnitId = "mu-other" },
            firstCommand with { ReopenSourceVersion = "ver-2" },
        ];

        foreach (AcceptMemoryUnitIngestionCommand conflicting in conflictingVariants)
        {
            MemoriesDomainResult result = MemoryUnitAggregate.Handle(conflicting, state);
            result.IsRejection.ShouldBeTrue();
            result.IsSuccess.ShouldBeFalse();
            MemoryUnitIngestionConflictRejectionEvent rejection =
                result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
            rejection.Reason.ShouldBe("ingestion-identity-conflict");

            // Applying a persisted rejection event must be a safe no-op during replay.
            state.Apply(rejection);
        }

        // URL shape (PayloadSha256: null, PayloadByteLength: 0) accepts, repeats as no-op, and rejects changed SourceUri.
        AcceptMemoryUnitIngestionCommand urlCommand = new(
            "tenant-1",
            "case-1",
            "mu-url-1",
            "ingest-url",
            "url-tok-1",
            "https://example.com/a",
            SourceType.Url,
            "application/octet-stream",
            "user-1",
            null,
            0,
            null,
            null,
            null);
        MemoriesDomainResult urlFirst = MemoryUnitAggregate.Handle(urlCommand, state: null);
        urlFirst.IsSuccess.ShouldBeTrue();
        MemoryUnitAggregateState urlState = new();
        urlState.Apply(urlFirst.Events.Single().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>());
        MemoryUnitAggregate.Handle(urlCommand, urlState).IsNoOp.ShouldBeTrue();
        MemoryUnitAggregate.Handle(urlCommand with { SourceUri = "https://example.com/b" }, urlState)
            .Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>()
            .Reason.ShouldBe("ingestion-identity-conflict");
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenUnitDeletedAfterAcceptance_DeletionTakesPrecedence()
    {
        AcceptMemoryUnitIngestionCommand command = CreateAcceptCommand();
        MemoryUnitAggregateState state = new();
        MemoriesDomainResult accepted = MemoryUnitAggregate.Handle(command, state: null);
        state.Apply(accepted.Events.Single().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>());
        state.Apply(new MemoryUnitDeletionRequestedEvent("tenant-1", "case-1", "mu-1", [], FixedNow));

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(command, state);

        result.IsRejection.ShouldBeTrue();
        MemoryUnitIngestionConflictRejectionEvent rejection =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
        rejection.Reason.ShouldBe("memory-unit-deleted");
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenUnitDeleted_EmitsRejectionEvent()
    {
        MemoryUnitAggregateState state = new();
        state.Apply(new MemoryUnitDeletionRequestedEvent("tenant-1", "case-1", "mu-1", [], FixedNow));

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(CreateAcceptCommand(), state);

        result.IsRejection.ShouldBeTrue();
        MemoryUnitIngestionConflictRejectionEvent rejection =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
        rejection.Reason.ShouldBe("memory-unit-deleted");
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenUnitAlreadyAnnotated_EmitsRejectionEvent()
    {
        MemoryUnitAggregateState state = new();
        state.Apply(new AnnotationRequestedEvent(
            "tenant-1", "case-1", "mu-1", "target-1", "annotation://target-1/mu-1", "note", "note", "user-1", FixedNow));

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(CreateAcceptCommand(), state);

        result.IsRejection.ShouldBeTrue();
        MemoryUnitIngestionConflictRejectionEvent rejection =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
        rejection.Reason.ShouldBe("memory-unit-already-annotated");
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_ValidatesDomainBoundaryInvariants()
    {
        AcceptMemoryUnitIngestionCommand valid = CreateAcceptCommand();

        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(valid with { OperationScope = "unknown-scope" }, null));
        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(valid with { IdempotencyToken = "   " }, null));
        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(valid with { IdempotencyToken = new string('x', 201) }, null));
        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(valid with { IdempotencyToken = "tok\n1" }, null));
        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(valid with { PayloadSha256 = null, PayloadByteLength = 10 }, null));
        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(valid with { PayloadSha256 = "not-a-sha256" }, null));
        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(valid with { MetadataSha256 = "not-a-sha256" }, null));
        Should.Throw<ArgumentOutOfRangeException>(() => MemoryUnitAggregate.Handle(valid with { PayloadByteLength = -1 }, null));
        Should.Throw<ArgumentOutOfRangeException>(() => MemoryUnitAggregate.Handle(valid with { SourceRevisionNumber = -1 }, null));
        Should.Throw<ArgumentException>(() => MemoryUnitAggregate.Handle(
            valid with { SourceType = SourceType.Url, OperationScope = "ingest-url", PayloadSha256 = new string('a', 64), PayloadByteLength = 10 }, null));
    }

    [Fact]
    public void MemoriesDomainResult_RejectsNullElementsAndMixedRejectionLists()
    {
        IMemoriesEventPayload accepted = new MemoryUnitIngestionAcceptedEvent(
            "tenant-1", "case-1", "mu-1", "ingest-file", "tok-1", "file:///a", SourceType.File, "text/plain", "u", new string('a', 64), 1, null, null);
        IMemoriesEventPayload rejected = new MemoryUnitIngestionConflictRejectionEvent("tenant-1", "case-1", "mu-1", "conflict");

        Should.Throw<ArgumentException>(() => MemoriesDomainResult.Success([null!]));
        Should.Throw<ArgumentException>(() => MemoriesDomainResult.Success([accepted, rejected]));
        Should.Throw<ArgumentException>(() => MemoriesDomainResult.Rejection([null!]));
        Should.Throw<ArgumentException>(() => MemoriesDomainResult.Rejection([accepted, rejected]));

        new MemoriesDomainResult([null!]).IsSuccess.ShouldBeFalse();
        new MemoriesDomainResult([accepted, rejected]).IsSuccess.ShouldBeFalse();
        new MemoriesDomainResult([accepted, rejected]).IsRejection.ShouldBeFalse();
    }

    private static AcceptMemoryUnitIngestionCommand CreateAcceptCommand() => new(
        "tenant-1",
        "case-1",
        "mu-1",
        "ingest-file",
        "tok-1",
        "file:///doc.txt",
        SourceType.File,
        "text/plain",
        "user-1",
        new string('a', 64),
        42,
        "cause-1",
        "corr-1",
        new string('e', 64));
}
