// <copyright file="RegisterTenantCommand.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Commands;

using Hexalith.Memories.EventStore.Domain;

/// <summary>Records the authoritative tenant registration event before read-model projection.</summary>
/// <param name="TenantId">The tenant bound to this registration.</param>
/// <param name="DisplayName">The tenant display name.</param>
/// <param name="RegisteredAt">The registration timestamp.</param>
public sealed record RegisterTenantCommand(
    string TenantId,
    string DisplayName,
    DateTimeOffset RegisteredAt) : IMemoriesCommandContract, Hexalith.EventStore.Contracts.Commands.ICommandContract
{
    /// <summary>Gets the canonical operator that authorized provisioning.</summary>
    public string? InitiatingPrincipal { get; init; }

    /// <summary>Gets the stable fingerprint of the verified initiating issuer and subject.</summary>
    public string? InitiatingIdentityFingerprint { get; init; }

    /// <summary>Gets the original operator artifact revision.</summary>
    public long? OperatorArtifactRevision { get; init; }

    /// <summary>Gets the owning provisioning workflow instance.</summary>
    public string? ProvisioningAttemptId { get; init; }

    /// <summary>Gets the failed provisioning attempt this workflow expects to replace.</summary>
    public string? ExpectedPreviousProvisioningAttemptId { get; init; }

    /// <summary>Gets the original app-ID grant evidence, if it was recorded.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? GrantAppIds { get; init; }

    /// <inheritdoc/>
    public static string Domain => MemoriesDomain.Tenants;

    /// <inheritdoc/>
    public static string CommandType => "register-tenant";

    /// <inheritdoc/>
    public string AggregateId => TenantId;
}
