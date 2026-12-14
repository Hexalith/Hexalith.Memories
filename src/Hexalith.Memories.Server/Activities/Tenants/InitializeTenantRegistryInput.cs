// <copyright file="InitializeTenantRegistryInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

/// <summary>Input for initializing tenant registry state with workflow ownership information.</summary>
/// <param name="TenantId">The tenant bound to this provisioning operation.</param>
/// <param name="DisplayName">The tenant display name.</param>
/// <param name="WorkflowInstanceId">The workflow requesting registry ownership.</param>
/// <param name="InitiatingPrincipal">The canonical operator initiating provisioning.</param>
/// <param name="OperatorArtifactRevision">The verified operator artifact revision.</param>
public sealed record InitializeTenantRegistryInput(
    string TenantId,
    string DisplayName,
    string WorkflowInstanceId,
    string? InitiatingPrincipal = null,
    long? OperatorArtifactRevision = null)
{
    /// <summary>Gets the canonical grant evidence, absent from historical workflow inputs.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? GrantAppIds { get; init; }

    /// <summary>Gets the stable fingerprint of the exact operator identity authorized at initiation.</summary>
    public string? InitiatingIdentityFingerprint { get; init; }

    /// <summary>Gets the independently recorded tenant identifier authorized at initiation.</summary>
    public string? BoundTenantId { get; init; }

    /// <summary>Gets the failed predecessor the operation was authorized to replace.</summary>
    public string? ExpectedPreviousProvisioningAttemptId { get; init; }
}
