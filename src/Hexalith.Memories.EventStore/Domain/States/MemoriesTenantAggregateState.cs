// <copyright file="MemoriesTenantAggregateState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.States;

using System.Collections.Immutable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;

/// <summary>Folded Memories tenant lifecycle aggregate state.</summary>
public sealed class MemoriesTenantAggregateState
{
    /// <summary>Gets the original tenant and operator binding for deletion, independent of provisioning.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TenantDeletionEvidence? DeletionEvidence { get; private set; }

    /// <summary>Gets consumed IDs, including decisions preceding the latest snapshot.</summary>
    public ImmutableHashSet<string> AmendmentIds { get; private set; } = ImmutableHashSet.Create<string>(StringComparer.Ordinal);

    /// <summary>Gets the most recent committed live grant, separate from the registration.</summary>
    public TenantGrantAmendedEvent? LatestGrantAmendment { get; private set; }

    /// <summary>Gets the current live grant revision.</summary>
    public long GrantRevision => LatestGrantAmendment?.Revision ?? 0;

    /// <summary>Checks tenant ownership, revision and exact predecessor for a new decision or event fold.</summary>
    internal bool CanAmend(AmendTenantGrantCommand command)
        => Status == TenantStatus.Active && TenantId == command.TenantId
            && command.Change.ExpectedRevision == GrantRevision
            && !AmendmentIds.Contains(command.Change.AmendmentId)
            && TenantProvisioningGrant.Fingerprint(command.PreviousAppIds) == (LatestGrantAmendment is { } latest
                ? TenantProvisioningGrant.Fingerprint(latest.AppIds)
                : GrantAppIdsFingerprint);

    /// <summary>Applies an authorized amendment without changing registration evidence.</summary>
    public void Apply(TenantGrantAmendedEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        if (@event.Amendment is not { } command || !@event.Confirms(command) || !CanAmend(command))
        {
            throw new InvalidOperationException("The amendment does not match the tenant grant history.");
        }

        LatestGrantAmendment = @event;
        AmendmentIds = AmendmentIds.Add(command.Change.AmendmentId);
    }

    /// <summary>Gets the tenant identifier.</summary>
    public string TenantId { get; private set; } = string.Empty;

    /// <summary>Gets the tenant display name.</summary>
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>Gets the committed schema generation, if present in the registration.</summary>
    public int? SchemaGeneration { get; private set; }

    /// <summary>Gets the committed embedding configuration epoch, if present in the registration.</summary>
    public int? EmbeddingConfigurationEpoch { get; private set; }

    /// <summary>Gets the current tenant status.</summary>
    public TenantStatus Status { get; private set; }

    /// <summary>Gets the first recorded provisioning principal, if available.</summary>
    public string? InitiatingPrincipal { get; private set; }

    /// <summary>Gets the fingerprint of the first verified initiating issuer and subject.</summary>
    public string? InitiatingIdentityFingerprint { get; private set; }

    /// <summary>Gets the first recorded provisioning artifact revision, if available.</summary>
    public long? OperatorArtifactRevision { get; private set; }

    /// <summary>Gets the fingerprint of the original grant evidence, if it was recorded.</summary>
    public string? GrantAppIdsFingerprint { get; private set; }

    /// <summary>Gets the latest provisioning workflow, including after a terminal transition.</summary>
    public string? ProvisioningAttemptId { get; private set; }

    /// <summary>Gets the time the authoritative registration was first committed.</summary>
    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>Gets the most recent deletion owner, including after a terminal transition.</summary>
    public string? DeletionWorkflowInstanceId { get; private set; }

    /// <summary>Gets the predecessor expected by the most recent deletion claim.</summary>
    public string? PreviousDeletionWorkflowInstanceId { get; private set; }

    /// <summary>Gets the lifecycle state the latest deletion claim replaced.</summary>
    public TenantStatus? DeletionClaimSourceStatus { get; private set; }

    /// <summary>Gets whether the latest terminal deletion transition was a scheduling rollback.</summary>
    public bool? DeletionSchedulingRollback { get; private set; }

    /// <summary>Gets the status a failed deletion schedule may restore.</summary>
    public TenantStatus? StatusBeforeDeletion { get; private set; }

    /// <summary>Gets whether the latest attempt ended in a retryable provisioning failure.</summary>
    public bool AllowProvisioningRetry { get; private set; }

    /// <summary>Applies tenant registration.</summary>
    public void Apply(TenantRegisteredEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        if (TenantId.Length != 0)
        {
            return;
        }

        TenantId = @event.TenantId;
        DisplayName = @event.DisplayName;
        InitiatingPrincipal = @event.InitiatingPrincipal;
        InitiatingIdentityFingerprint = @event.InitiatingIdentityFingerprint;
        OperatorArtifactRevision = @event.OperatorArtifactRevision;
        GrantAppIdsFingerprint = TenantProvisioningGrant.Fingerprint(@event.GrantAppIds);
        ProvisioningAttemptId = @event.ProvisioningAttemptId;
        RegisteredAt = @event.RegisteredAt;
        SchemaGeneration = @event.SchemaGeneration;
        EmbeddingConfigurationEpoch = @event.EmbeddingConfigurationEpoch;
        Status = TenantStatus.Provisioning;
    }

    /// <summary>Applies tenant lifecycle status update.</summary>
    public void Apply(TenantLifecycleStatusUpdatedEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        if (@event.Status == TenantStatus.Deleting && Status != TenantStatus.Deleting)
        {
            StatusBeforeDeletion = Status;
        }

        DeletionEvidence ??= @event.DeletionEvidence;
        if (@event.NewDeletionWorkflowInstanceId is { } deletionWorkflowInstanceId)
        {
            PreviousDeletionWorkflowInstanceId = DeletionWorkflowInstanceId;
            DeletionWorkflowInstanceId = deletionWorkflowInstanceId;
            DeletionClaimSourceStatus = Status;
            DeletionSchedulingRollback = null;
        }
        else if (@event.DeletionSchedulingRollback is { } rollback)
        {
            DeletionSchedulingRollback = rollback;
        }

        ProvisioningAttemptId = @event.NewProvisioningAttemptId ?? ProvisioningAttemptId;
        AllowProvisioningRetry = @event.AllowProvisioningRetry ?? AllowProvisioningRetry;
        Status = @event.Status;
    }
}
