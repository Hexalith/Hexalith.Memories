// <copyright file="TenantRegisteredEvent.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Events;


/// <summary>Tenant registration event.</summary>
/// <param name="TenantId">The tenant bound to this registration.</param>
/// <param name="DisplayName">The tenant display name.</param>
/// <param name="RegisteredAt">The registration timestamp.</param>
public sealed record TenantRegisteredEvent(
    string TenantId,
    string DisplayName,
    DateTimeOffset RegisteredAt) : IMemoriesEventPayload
{
    /// <summary>Gets the canonical operator that authorized provisioning.</summary>
    public string? InitiatingPrincipal { get; init; }

    /// <summary>Gets the stable fingerprint of the verified initiating issuer and subject.</summary>
    public string? InitiatingIdentityFingerprint { get; init; }

    /// <summary>Gets the original operator artifact revision.</summary>
    public long? OperatorArtifactRevision { get; init; }

    /// <summary>Gets the owning provisioning workflow instance.</summary>
    public string? ProvisioningAttemptId { get; init; }

    /// <summary>Gets the original app-ID grant evidence, if it was recorded.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? GrantAppIds { get; init; }

    /// <summary>Gets the initial schema generation committed when this tenant was registered.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SchemaGeneration { get; init; }

    /// <summary>Gets the initial embedding configuration epoch committed when this tenant was registered.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EmbeddingConfigurationEpoch { get; init; }
}
