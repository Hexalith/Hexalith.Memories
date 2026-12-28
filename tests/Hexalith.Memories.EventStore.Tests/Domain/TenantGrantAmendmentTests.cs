// <copyright file="TenantGrantAmendmentTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests.Domain;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.States;

using Shouldly;

/// <summary>Exercises the serialized lifecycle decision and exact replay rules.</summary>
public sealed class TenantGrantAmendmentTests
{
    private static AmendTenantGrantCommand First => new("tenant-a", new("id-1", 0, ["App"], []), null,
        "system:operator", new string('A', 64), 42);

    [Fact]
    public void MissingEvidenceIsDistinctFromEmptyAndOnlyAnExactRetryCanRecoverTheReceipt()
    {
        var state = Active(null);
        AmendTenantGrantCommand command = First;
        MemoriesTenantAggregate.Handle(command with { PreviousAppIds = [] }, state).GrantReceipt.ShouldBeNull();
        Should.Throw<InvalidOperationException>(() => state.Apply(
            new TenantGrantAmendedEvent(command with { TenantId = "tenant-b" }, 1, ["App"])));
        state.GrantRevision.ShouldBe(0);
        TenantGrantAmendedEvent receipt = Commit(state, command);
        receipt.AppIds.ShouldBe(["App"]);
        receipt.Revision.ShouldBe(1);
        state.GrantAppIdsFingerprint.ShouldBeNull();
        var retry = MemoriesTenantAggregate.Handle(command with { OperatorArtifactRevision = 43 }, state);
        retry.Events.ShouldBeEmpty();
        retry.GrantReceipt.ShouldBeSameAs(receipt);
        retry.GrantReceipt!.Amendment.OperatorArtifactRevision.ShouldBe(42);
        AmendTenantGrantCommand[] substitutions =
        [
            command with { InitiatingPrincipal = "system:other" },
            command with { InitiatingIdentityFingerprint = new string('B', 64) },
            command with { OperatorArtifactRevision = 41 },
            command with { TenantId = "tenant-b" },
            command with { Change = command.Change with { Add = ["app"] } },
            command with { Change = command.Change with { AmendmentId = "racer" } },
        ];
        foreach (var substitution in substitutions)
        {
            MemoriesTenantAggregate.Handle(substitution, state).GrantReceipt.ShouldBeNull();
        }
    }

    [Fact]
    public void ReturningToPriorMembershipRejectsDelayedWriterAndUsedAmendmentId()
    {
        var state = Active([]);
        AmendTenantGrantCommand first = First with { PreviousAppIds = [] };
        Commit(state, first);
        Commit(state, first with { PreviousAppIds = ["App"], Change = new("id-2", 1, [], ["App"]) })
            .AppIds.ShouldBeEmpty();
        state.GrantAppIdsFingerprint.ShouldBe(TenantProvisioningGrant.Fingerprint([]));
        state.GrantRevision.ShouldBe(2);
        MemoriesTenantAggregate.Handle(first with { Change = first.Change with { AmendmentId = "delayed" } }, state)
            .GrantReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(first with { Change = first.Change with { ExpectedRevision = 2 } }, state)
            .GrantReceipt.ShouldBeNull();
        MemoriesTenantAggregate.Handle(first, state).GrantReceipt.ShouldBeNull();
        state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-a", TenantStatus.Deleting, DateTimeOffset.UtcNow));
        MemoriesTenantAggregate.Handle(first with { Change = new("fresh", 2, ["App"], []) }, state).GrantReceipt.ShouldBeNull();
    }

    [Fact]
    public void SameRevisionRequiresExactPreviousSetAndPreservesRegistrationForDeletion()
    {
        var state = Active(["App"]);
        var swap = First with { PreviousAppIds = ["App"], Change = new("swap", 0, ["app"], ["App"]) };
        MemoriesTenantAggregate.Handle(swap with { PreviousAppIds = ["App", "other"] }, state).GrantReceipt.ShouldBeNull();
        Commit(state, swap).AppIds.ShouldBe(["app"]);
        state.GrantAppIdsFingerprint.ShouldBe(TenantProvisioningGrant.Fingerprint(["App"]));
        var deletion = new UpdateTenantLifecycleStatusCommand("tenant-a", TenantStatus.Deleting, DateTimeOffset.UtcNow)
        {
            DeletionEvidence = new("tenant-a", "system:deleter", new string('B', 64), 1),
            ExpectedDeletionSourceStatus = TenantStatus.Active,
            DeletionWorkflowInstanceId = "delete-tenant-a-1",
            ProvisioningAttemptId = "original",
            GrantAppIds = ["App"],
            OperatorArtifactRevision = 1,
            InitiatingIdentityFingerprint = new string('C', 64),
        };
        var accepted = MemoriesTenantAggregate.Handle(deletion, state);
        state.Apply(accepted.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>());
        MemoriesTenantAggregate.Handle(swap, state).GrantReceipt.ShouldBeNull();
    }

    private static TenantGrantAmendedEvent Commit(MemoriesTenantAggregateState state, AmendTenantGrantCommand command)
    {
        var result = MemoriesTenantAggregate.Handle(command, state);
        TenantGrantAmendedEvent receipt = result.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantGrantAmendedEvent>();
        result.GrantReceipt.ShouldBeSameAs(receipt);
        state.Apply(receipt);
        return receipt;
    }

    private static MemoriesTenantAggregateState Active(IReadOnlyList<string>? grant)
    {
        var state = new MemoriesTenantAggregateState();
        state.Apply(new TenantRegisteredEvent("tenant-a", "Tenant", DateTimeOffset.UtcNow)
        {
            GrantAppIds = grant,
            InitiatingPrincipal = "system:creator",
            InitiatingIdentityFingerprint = new string('C', 64),
            OperatorArtifactRevision = 1,
            ProvisioningAttemptId = "original",
        });
        state.Apply(new TenantLifecycleStatusUpdatedEvent("tenant-a", TenantStatus.Active, DateTimeOffset.UtcNow));
        return state;
    }
}
