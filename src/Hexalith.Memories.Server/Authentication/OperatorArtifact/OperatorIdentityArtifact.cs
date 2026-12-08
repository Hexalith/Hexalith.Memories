// <copyright file="OperatorIdentityArtifact.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents the protected, versioned AD-5 operator artifact holding the workload allowlist,
/// human operator principal mappings, finite lifecycle operation sets, exact authenticated pub/sub
/// candidate-tenant routes, and the authoritative 60-second revocation bound.
/// </summary>
/// <param name="SchemaVersion">The artifact schema version; must equal <see cref="SupportedSchemaVersion"/> (1).</param>
/// <param name="Revision">The strictly positive, monotonically increasing artifact revision.</param>
/// <param name="RevocationMaxAgeSeconds">The authoritative revocation propagation bound in seconds; must equal <see cref="RequiredRevocationMaxAgeSeconds"/> (60).</param>
/// <param name="PublishedAtUtc">The UTC timestamp when this revision was published; must not be in the future.</param>
/// <param name="ExpiresAtUtc">The UTC expiration timestamp for this artifact revision; must be strictly later than <paramref name="PublishedAtUtc"/> and current UTC time.</param>
/// <param name="PublishedBy">The authenticated single operator writer identity that published this revision.</param>
/// <param name="Review">The review and approval metadata governing this revision.</param>
/// <param name="Workloads">The allowlisted workload app ID mappings.</param>
/// <param name="HumanOperators">The operator-scoped human OIDC principal mappings (carrying no tenant claim).</param>
/// <param name="ChannelRoutes">The exact authenticated pub/sub channel-to-candidate-tenant routes.</param>
public sealed record OperatorIdentityArtifact(
    int SchemaVersion,
    long Revision,
    int RevocationMaxAgeSeconds,
    DateTimeOffset PublishedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    OperatorPrincipalIdentity PublishedBy,
    OperatorArtifactReviewRecord Review,
    IReadOnlyList<OperatorWorkloadEntry> Workloads,
    IReadOnlyList<OperatorHumanPrincipalEntry> HumanOperators,
    IReadOnlyList<PubSubChannelRouteEntry> ChannelRoutes)
{
    /// <summary>The sole supported AD-5 operator artifact schema version.</summary>
    public const int SupportedSchemaVersion = 1;

    /// <summary>The authoritative AD-5 revocation freshness bound in seconds.</summary>
    public const int RequiredRevocationMaxAgeSeconds = 60;

    /// <summary>The mandatory prefix for canonical system principals.</summary>
    public const string CanonicalSystemPrincipalPrefix = "system:";
}
