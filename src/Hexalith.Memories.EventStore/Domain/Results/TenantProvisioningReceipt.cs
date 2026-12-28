// <copyright file="TenantProvisioningReceipt.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Results;

using Hexalith.Memories.Contracts.V1;

/// <summary>Confirms a tenant lifecycle decision made by the authoritative aggregate.</summary>
/// <param name="TenantId">The tenant bound to the committed provisioning.</param>
/// <param name="InitiatingPrincipal">The original authorized operator.</param>
/// <param name="OperatorArtifactRevision">The original authorization revision.</param>
/// <param name="ProvisioningAttemptId">The current provisioning owner.</param>
/// <param name="Status">The committed lifecycle status.</param>
/// <param name="DisplayName">The original registered display name.</param>
/// <param name="RegisteredAt">The original registration timestamp.</param>
/// <param name="AllowProvisioningRetry">Whether the latest provisioning failure may be replaced.</param>
public sealed record TenantProvisioningReceipt(
    string TenantId,
    string InitiatingPrincipal,
    long OperatorArtifactRevision,
    string ProvisioningAttemptId,
    TenantStatus Status,
    string DisplayName,
    DateTimeOffset RegisteredAt,
    bool AllowProvisioningRetry)
{
    /// <summary>Gets the original tenant and operator binding for deletion, independent of provisioning.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TenantDeletionEvidence? DeletionEvidence { get; init; }

    /// <summary>Gets the exact initiating identity bound to the committed registration.</summary>
    public string? InitiatingIdentityFingerprint { get; init; }

    /// <summary>Gets the latest authoritative deletion workflow owner after the decision.</summary>
    public string? DeletionWorkflowInstanceId { get; init; }

    /// <summary>Gets the original app-ID grant evidence, if it was recorded.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? GrantAppIds { get; init; }

    /// <summary>Tests the immutable owner and current status against the expected decision.</summary>
    public bool Matches(string tenantId, string? principal, long? revision, string? attemptId, TenantStatus status)
        => TenantId == tenantId
            && InitiatingPrincipal == principal
            && OperatorArtifactRevision == revision
            && ProvisioningAttemptId == attemptId
            && Status == status
            && !string.IsNullOrWhiteSpace(DisplayName)
            && RegisteredAt != default;
}
