// <copyright file="TenantRegistryEntry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tenants;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Events;

/// <summary>Internal tenant registry state persisted in DAPR, including workflow ownership for in-flight provisioning.</summary>
/// <param name="Tenant">The tenant and its lifecycle status.</param>
/// <param name="WorkflowInstanceId">The workflow currently owning a lifecycle operation.</param>
/// <param name="LastUpdated">The timestamp of the last lifecycle change.</param>
/// <param name="InitiatingPrincipal">The original provisioning principal, if recorded.</param>
/// <param name="OperatorArtifactRevision">The original provisioning authority revision, if recorded.</param>
public sealed record TenantRegistryEntry(
    TenantInfo Tenant,
    string? WorkflowInstanceId,
    DateTimeOffset LastUpdated = default,
    string? InitiatingPrincipal = null,
    long? OperatorArtifactRevision = null)
{
    /// <summary>Gets the original tenant and operator binding for deletion, independent of provisioning.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TenantDeletionEvidence? DeletionEvidence { get; init; }

    /// <summary>Gets the original fingerprint of the initiating issuer and subject.</summary>
    public string? InitiatingIdentityFingerprint { get; init; }

    /// <summary>Gets the most recent committed deletion owner, including after a terminal transition.</summary>
    public string? DeletionWorkflowInstanceId { get; init; }

    /// <summary>Gets the latest provisioning workflow, including after status updates and deletion claims.</summary>
    public string? ProvisioningAttemptId { get; init; }

    /// <summary>Gets whether the latest attempt ended in a retryable provisioning failure.</summary>
    public bool? AllowProvisioningRetry { get; init; }

    /// <summary>Gets the immutable grant evidence from the original registration receipt.</summary>
    internal IReadOnlyList<string>? GrantAppIds { get; init; }

    /// <summary>Gets the materialized grant, including an explicit empty grant.</summary>
    internal IReadOnlyList<string>? MaterializedGrantAppIds { get; init; }

    /// <summary>Gets the last verified amendment, independent of the provisioning evidence.</summary>
    internal TenantGrantAmendedEvent? LatestGrantAmendment { get; init; }

    /// <summary>Gets the invocation currently admitted to mutate provisioning resources.</summary>
    internal string? ProvisioningMutationToken { get; init; }

    /// <summary>Gets whether compensation has begun for this provisioning attempt.</summary>
    internal bool? ProvisioningCompensationStarted { get; init; }

    /// <summary>Gets the pending terminal transition, sealed once its mutation slot is empty.</summary>
    internal TenantStatus? ProvisioningTerminalSeal { get; init; }

    /// <summary>Gets the caller token that created an unsubmitted legacy deletion reservation; cleared once any submitter takes over.</summary>
    internal string? LegacyDeletionReservationOwner { get; init; }

    /// <summary>Gets the caller token holding exclusive submission ownership for a legacy deletion reservation.</summary>
    internal string? LegacyDeletionSubmissionOwner { get; init; }
}
