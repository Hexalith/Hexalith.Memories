// <copyright file="UpdateTenantLifecycleStatusCommand.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Commands;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;

/// <summary>Records a tenant lifecycle status change before read-model projection.</summary>
public sealed record UpdateTenantLifecycleStatusCommand(
    string TenantId,
    TenantStatus Status,
    DateTimeOffset UpdatedAt) : IMemoriesCommandContract, Hexalith.EventStore.Contracts.Commands.ICommandContract
{
    /// <summary>Gets the original tenant and operator binding for deletion, independent of provisioning.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TenantDeletionEvidence? DeletionEvidence { get; init; }

    /// <summary>Gets the initiating operator principal for a provisioning transition.</summary>
    public string? InitiatingPrincipal { get; init; }

    /// <summary>Gets the initiating identity fingerprint recorded by the owning provisioning attempt.</summary>
    public string? InitiatingIdentityFingerprint { get; init; }

    /// <summary>Gets the original provisioning artifact revision.</summary>
    public long? OperatorArtifactRevision { get; init; }

    /// <summary>Gets the provisioning attempt expected to own the current lifecycle state.</summary>
    public string? ProvisioningAttemptId { get; init; }

    /// <summary>Gets the lifecycle status observed before a deletion transition.</summary>
    public TenantStatus? ExpectedDeletionSourceStatus { get; init; }

    /// <summary>Gets the deletion workflow requesting the transition.</summary>
    public string? DeletionWorkflowInstanceId { get; init; }

    /// <summary>Gets the latest deletion workflow observed by the requesting workflow.</summary>
    public string? ExpectedDeletionWorkflowInstanceId { get; init; }

    /// <summary>Gets whether a failed workflow schedule should restore the pre-deletion status.</summary>
    public bool IsDeletionSchedulingRollback { get; init; }

    /// <summary>Gets the original app-ID grant evidence, if it was recorded.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? GrantAppIds { get; init; }

    /// <inheritdoc/>
    public static string Domain => MemoriesDomain.Tenants;

    /// <inheritdoc/>
    public static string CommandType => "update-tenant-lifecycle-status";

    /// <inheritdoc/>
    public string AggregateId => TenantId;
}
