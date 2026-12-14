// <copyright file="MemoriesTenantAggregateState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.States;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Events;

/// <summary>Folded Memories tenant lifecycle aggregate state.</summary>
public sealed class MemoriesTenantAggregateState
{
    /// <summary>Gets the tenant identifier.</summary>
    public string TenantId { get; private set; } = string.Empty;

    /// <summary>Gets the tenant display name.</summary>
    public string DisplayName { get; private set; } = string.Empty;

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
