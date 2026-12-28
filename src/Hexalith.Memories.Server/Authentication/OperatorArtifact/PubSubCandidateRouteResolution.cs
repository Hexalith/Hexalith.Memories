// <copyright file="PubSubCandidateRouteResolution.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Resolved exact authenticated pub/sub delivery channel mapping to a single candidate tenant
/// identifier from a validated AD-5 operator identity artifact revision.
/// </summary>
/// <param name="Channel">The exact ordinal <c>(SubscribingComponent, Topic, AuthenticatedPublisher)</c> tuple.</param>
/// <param name="CandidateTenantId">The candidate tenant identifier selected for the channel; does not itself grant tenant authority.</param>
/// <param name="ArtifactRevision">The revision number of the validated operator artifact.</param>
/// <param name="PublishedAtUtc">The UTC publication timestamp of the validated operator artifact.</param>
/// <param name="ExpiresAtUtc">The UTC expiration timestamp of the validated operator artifact.</param>
/// <param name="RevocationMaxAgeSeconds">The authoritative AD-5 revocation freshness bound in seconds (60).</param>
/// <param name="LoadedAtUtc">The UTC timestamp when the artifact load began (used to bound revocation freshness).</param>
public sealed record PubSubCandidateRouteResolution(
    PubSubChannelRouteKey Channel,
    string CandidateTenantId,
    long ArtifactRevision,
    DateTimeOffset PublishedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    int RevocationMaxAgeSeconds,
    DateTimeOffset LoadedAtUtc)
{
    /// <summary>Gets the optional monotonic <see cref="TimeProvider.GetTimestamp"/> captured when the artifact load began.</summary>
    internal long? LoadedTimestamp { get; init; }

    /// <summary>Gets the earliest UTC instant at which this resolution expires: <c>min(LoadedAtUtc + RevocationMaxAgeSeconds, ExpiresAtUtc)</c>.</summary>
    public DateTimeOffset FreshUntilUtc
    {
        get
        {
            TimeSpan window = TimeSpan.FromSeconds(RevocationMaxAgeSeconds);
            DateTimeOffset windowEnd = LoadedAtUtc <= DateTimeOffset.MaxValue - window
                ? LoadedAtUtc + window
                : DateTimeOffset.MaxValue;
            return windowEnd < ExpiresAtUtc ? windowEnd : ExpiresAtUtc;
        }
    }
}
