// <copyright file="ValidatedOperatorIdentityArtifact.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Collections.Frozen;

/// <summary>
/// Immutable, pre-validated snapshot of an AD-5 operator identity artifact with compiled
/// <see cref="StringComparer.Ordinal"/> lookup indexes.
/// </summary>
public sealed class ValidatedOperatorIdentityArtifact
{
    private readonly FrozenDictionary<string, WorkloadIdentityResolution> _workloadsByAppId;
    private readonly FrozenDictionary<OperatorPrincipalIdentity, HumanOperatorResolution> _humanOperatorsByIdentity;
    private readonly FrozenDictionary<PubSubChannelRouteKey, PubSubCandidateRouteResolution> _routesByChannel;

    /// <summary>Initializes a new instance of the <see cref="ValidatedOperatorIdentityArtifact"/> class.</summary>
    /// <param name="source">The validated source artifact.</param>
    /// <param name="loadedAtUtc">The UTC timestamp when the artifact load began.</param>
    /// <param name="workloadsByAppId">Compiled ordinal workload lookup index.</param>
    /// <param name="humanOperatorsByIdentity">Compiled ordinal human operator lookup index.</param>
    /// <param name="routesByChannel">Compiled ordinal pub/sub channel route lookup index.</param>
    /// <param name="loadedTimestamp">Optional monotonic <see cref="TimeProvider.GetTimestamp"/> captured when fetch started.</param>
    internal ValidatedOperatorIdentityArtifact(
        OperatorIdentityArtifact source,
        DateTimeOffset loadedAtUtc,
        FrozenDictionary<string, WorkloadIdentityResolution> workloadsByAppId,
        FrozenDictionary<OperatorPrincipalIdentity, HumanOperatorResolution> humanOperatorsByIdentity,
        FrozenDictionary<PubSubChannelRouteKey, PubSubCandidateRouteResolution> routesByChannel,
        long? loadedTimestamp = null)
    {
        Source = source;
        LoadedAtUtc = loadedAtUtc;
        LoadedTimestamp = loadedTimestamp;
        _workloadsByAppId = workloadsByAppId;
        _humanOperatorsByIdentity = humanOperatorsByIdentity;
        _routesByChannel = routesByChannel;
    }

    /// <summary>Gets the validated source artifact model.</summary>
    public OperatorIdentityArtifact Source { get; }

    /// <summary>Gets the schema version (always 1).</summary>
    public int SchemaVersion => Source.SchemaVersion;

    /// <summary>Gets the monotonic revision number.</summary>
    public long Revision => Source.Revision;

    /// <summary>Gets the authoritative revocation bound in seconds (always 60).</summary>
    public int RevocationMaxAgeSeconds => Source.RevocationMaxAgeSeconds;

    /// <summary>Gets the UTC publication timestamp.</summary>
    public DateTimeOffset PublishedAtUtc => Source.PublishedAtUtc;

    /// <summary>Gets the UTC expiration timestamp.</summary>
    public DateTimeOffset ExpiresAtUtc => Source.ExpiresAtUtc;

    /// <summary>Gets the UTC timestamp when the artifact load began.</summary>
    public DateTimeOffset LoadedAtUtc { get; }

    /// <summary>Gets the optional monotonic <see cref="TimeProvider.GetTimestamp"/> captured when the artifact load began.</summary>
    internal long? LoadedTimestamp { get; }

    /// <summary>Gets the earliest UTC instant at which this snapshot expires: <c>min(LoadedAtUtc + RevocationMaxAgeSeconds, ExpiresAtUtc)</c>.</summary>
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

    /// <summary>Gets the operator writer identity that published this revision.</summary>
    public OperatorPrincipalIdentity PublishedBy => Source.PublishedBy;

    /// <summary>Gets the review record governing this revision.</summary>
    public OperatorArtifactReviewRecord Review => Source.Review;

    /// <summary>Gets the ordinal workload lookup dictionary.</summary>
    public IReadOnlyDictionary<string, WorkloadIdentityResolution> WorkloadsByAppId => _workloadsByAppId;

    /// <summary>Gets the ordinal human operator lookup dictionary.</summary>
    public IReadOnlyDictionary<OperatorPrincipalIdentity, HumanOperatorResolution> HumanOperatorsByIdentity => _humanOperatorsByIdentity;

    /// <summary>Gets the ordinal pub/sub channel route lookup dictionary.</summary>
    public IReadOnlyDictionary<PubSubChannelRouteKey, PubSubCandidateRouteResolution> RoutesByChannel => _routesByChannel;

    /// <summary>Attempts to resolve an allowlisted workload by exact ordinal app ID.</summary>
    /// <param name="appId">The authenticated workload app ID.</param>
    /// <param name="resolution">The resolved workload mapping when found.</param>
    /// <returns><see langword="true"/> when found; otherwise <see langword="false"/>.</returns>
    public bool TryGetWorkload(string? appId, out WorkloadIdentityResolution? resolution)
    {
        if (appId is null)
        {
            resolution = null;
            return false;
        }

        return _workloadsByAppId.TryGetValue(appId, out resolution);
    }

    /// <summary>Attempts to resolve an operator-scoped human principal by exact ordinal <c>(Issuer, Subject)</c>.</summary>
    /// <param name="identity">The authenticated OIDC principal identity.</param>
    /// <param name="resolution">The resolved human operator mapping when found.</param>
    /// <returns><see langword="true"/> when found; otherwise <see langword="false"/>.</returns>
    public bool TryGetHumanOperator(OperatorPrincipalIdentity? identity, out HumanOperatorResolution? resolution)
    {
        if (identity is null)
        {
            resolution = null;
            return false;
        }

        return _humanOperatorsByIdentity.TryGetValue(identity, out resolution);
    }

    /// <summary>Attempts to resolve a candidate tenant route by exact ordinal channel tuple.</summary>
    /// <param name="key">The authenticated pub/sub delivery channel tuple.</param>
    /// <param name="resolution">The resolved candidate tenant route when found.</param>
    /// <returns><see langword="true"/> when found; otherwise <see langword="false"/>.</returns>
    public bool TryGetChannelRoute(PubSubChannelRouteKey? key, out PubSubCandidateRouteResolution? resolution)
    {
        if (key is null)
        {
            resolution = null;
            return false;
        }

        return _routesByChannel.TryGetValue(key, out resolution);
    }
}
