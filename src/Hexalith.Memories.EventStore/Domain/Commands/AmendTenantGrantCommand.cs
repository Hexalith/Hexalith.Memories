// <copyright file="AmendTenantGrantCommand.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Commands;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;

/// <summary>Amends the live grant on the tenant lifecycle stream.</summary>
/// <param name="TenantId">The canonical tenant.</param>
/// <param name="Change">The canonical delta and predecessor revision.</param>
/// <param name="PreviousAppIds">Exact observed membership, null only for missing legacy evidence.</param>
/// <param name="InitiatingPrincipal">The authorized principal.</param>
/// <param name="InitiatingIdentityFingerprint">The exact initiating issuer and subject fingerprint.</param>
/// <param name="OperatorArtifactRevision">The operator authority revision at initiation.</param>
public sealed record AmendTenantGrantCommand(
    string TenantId,
    TenantGrantAmendmentInput Change,
    IReadOnlyList<string>? PreviousAppIds,
    string InitiatingPrincipal,
    string InitiatingIdentityFingerprint,
    long OperatorArtifactRevision) : IMemoriesCommandContract, Hexalith.EventStore.Contracts.Commands.ICommandContract
{
    /// <inheritdoc/>
    public static string Domain => MemoriesDomain.Tenants;

    /// <inheritdoc/>
    public static string CommandType => "amend-tenant-grant";

    /// <inheritdoc/>
    public string AggregateId => TenantId;

    /// <summary>Validates the canonical delta shared by admission and the lifecycle aggregate.</summary>
    public static bool IsValidChange(TenantGrantAmendmentInput? change)
        => change is { AmendmentId.Length: > 0 and <= 64, ExpectedRevision: >= 0 and < long.MaxValue, Add: not null, Remove: not null }
            && change.AmendmentId.All(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            && (change.Add.Count != 0 || change.Remove.Count != 0)
            && TenantProvisioningGrant.IsCanonical(change.Add)
            && TenantProvisioningGrant.IsCanonical(change.Remove)
            && !change.Add.Intersect(change.Remove, StringComparer.Ordinal).Any();

    /// <summary>Checks authority evidence and requires a real change to the observed grant.</summary>
    public bool IsValid()
        => IsValidChange(Change)
            && MemoriesTenantAggregate.IsCanonicalProvisioningTenant(TenantId)
            && MemoriesTenantAggregate.IsIdentityFingerprint(InitiatingIdentityFingerprint)
            && MemoriesTenantAggregate.HasProvisioningAuthority(InitiatingPrincipal, OperatorArtifactRevision, Change.AmendmentId)
            && (PreviousAppIds is not null || Change.ExpectedRevision == 0)
            && TenantProvisioningGrant.IsCanonical(PreviousAppIds)
            && !Change.Add.Intersect(PreviousAppIds ?? [], StringComparer.Ordinal).Any()
            && !Change.Remove.Except(PreviousAppIds ?? [], StringComparer.Ordinal).Any();

    /// <summary>Computes canonical membership without interpreting the allowlist as a grant.</summary>
    public string[] ResultingAppIds()
        => (PreviousAppIds ?? []).Except(Change.Remove, StringComparer.Ordinal)
            .Concat(Change.Add).Order(StringComparer.Ordinal).ToArray();

    /// <summary>Compares every part of the decision across serialization boundaries.</summary>
    public bool Matches(AmendTenantGrantCommand? other)
        => other?.Change is not null && TenantId == other.TenantId
            && InitiatingPrincipal == other.InitiatingPrincipal
            && InitiatingIdentityFingerprint == other.InitiatingIdentityFingerprint
            && OperatorArtifactRevision == other.OperatorArtifactRevision
            && Change.AmendmentId == other.Change.AmendmentId
            && Change.ExpectedRevision == other.Change.ExpectedRevision
            && TenantProvisioningGrant.Matches(Change.Add, other.Change.Add)
            && TenantProvisioningGrant.Matches(Change.Remove, other.Change.Remove)
            && TenantProvisioningGrant.Matches(PreviousAppIds, other.PreviousAppIds);
}
