// <copyright file="TenantProvisioningWorkflowInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

/// <summary>Server-constructed input for the tenant provisioning workflow.</summary>
/// <param name="TenantId">The identifier of the tenant to provision.</param>
/// <param name="DisplayName">The tenant display name.</param>
/// <param name="VectorDimensions">The dimensions of the tenant vector index.</param>
/// <param name="InitiationEvidence">The operator authority bound to this provisioning start.</param>
public sealed record TenantProvisioningWorkflowInput(
    string TenantId,
    string DisplayName,
    int VectorDimensions,
    ProvisioningInitiationEvidence? InitiationEvidence)
{
    /// <summary>Gets the canonical grant evidence, absent from historical workflow inputs.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? GrantAppIds { get; init; }

    /// <summary>Gets the Server-issued proof for read-only grant verification by the enrolled worker.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? GrantVerificationProof { get; init; }

    /// <summary>Gets the Dapr workflow instance created for this authorization.</summary>
    public string? WorkflowInstanceId { get; init; }

    /// <summary>Gets the failed predecessor observed at authorization, if this is a retry.</summary>
    public string? ExpectedPreviousProvisioningAttemptId { get; init; }

    /// <summary>Gets the original registration evidence's artifact revision for a retry.</summary>
    public long? RegistrationArtifactRevision { get; init; }

    /// <summary>Gets the server-protected tenant and principal binding for this workflow instance.</summary>
    public string? WorkflowAuthority { get; init; }
}
