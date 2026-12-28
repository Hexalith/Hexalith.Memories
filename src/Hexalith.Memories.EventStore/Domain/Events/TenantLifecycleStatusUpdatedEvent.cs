// <copyright file="TenantLifecycleStatusUpdatedEvent.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Events;

using Hexalith.Memories.Contracts.V1;

/// <summary>Tenant lifecycle status update event.</summary>
public sealed record TenantLifecycleStatusUpdatedEvent(
    string TenantId,
    TenantStatus Status,
    DateTimeOffset UpdatedAt) : IMemoriesEventPayload
{
    /// <summary>Gets the original tenant and operator binding for deletion, independent of provisioning.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TenantDeletionEvidence? DeletionEvidence { get; init; }

    /// <summary>Gets the new owner when a failed provisioning attempt is replaced.</summary>
    public string? NewProvisioningAttemptId { get; init; }

    /// <summary>Gets the workflow taking a deletion claim or reclaiming a previous claim.</summary>
    public string? NewDeletionWorkflowInstanceId { get; init; }

    /// <summary>Gets whether a deletion terminal update was a scheduling rollback.</summary>
    public bool? DeletionSchedulingRollback { get; init; }

    /// <summary>Gets the new provisioning retry eligibility, when the transition affects it.</summary>
    public bool? AllowProvisioningRetry { get; init; }
}
