// <copyright file="StoredTenantRegistryEntry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Serialization;

using System.Text.Json.Serialization;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Tenants;

/// <summary>Durable tenant registry entry including workflow ownership.</summary>
internal sealed record StoredTenantRegistryEntry(
    StoredTenantInfo Tenant,
    string? WorkflowInstanceId,
    DateTimeOffset LastUpdated = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InitiatingPrincipal = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? OperatorArtifactRevision = null)
{
    /// <summary>Gets the original tenant and operator binding for deletion, independent of provisioning.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TenantDeletionEvidence? DeletionEvidence { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProvisioningAttemptId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InitiatingIdentityFingerprint { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeletionWorkflowInstanceId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowProvisioningRetry { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? GrantAppIds { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? MaterializedGrantAppIds { get; init; }

    /// <summary>Gets the last verified amendment, independent of the provisioning evidence.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TenantGrantAmendedEvent? LatestGrantAmendment { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProvisioningMutationToken { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ProvisioningCompensationStarted { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TenantStatus? ProvisioningTerminalSeal { get; init; }

    /// <summary>Gets the caller token that created an unsubmitted legacy deletion reservation; cleared once any submitter takes over.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyDeletionReservationOwner { get; init; }

    /// <summary>Gets the caller token holding exclusive submission ownership for a legacy deletion reservation.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyDeletionSubmissionOwner { get; init; }

    public static implicit operator StoredTenantRegistryEntry(TenantRegistryEntry value)
        => PersistenceModelMapper.ToStored(value);

    public static implicit operator TenantRegistryEntry(StoredTenantRegistryEntry value)
        => PersistenceModelMapper.ToContract(value);
}
