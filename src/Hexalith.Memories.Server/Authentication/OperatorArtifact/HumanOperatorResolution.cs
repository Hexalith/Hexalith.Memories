// <copyright file="HumanOperatorResolution.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Resolved human operator identity and finite lifecycle privileges derived exclusively from a
/// validated AD-5 operator identity artifact revision.
/// </summary>
/// <param name="Identity">The exact ordinal OIDC <c>(Issuer, Subject)</c> principal identity.</param>
/// <param name="CanonicalPrincipal">The canonical <c>system:*</c> principal mapped to this operator.</param>
/// <param name="OperatorScoped">Whether the human operator is marked operator-scoped in the artifact.</param>
/// <param name="AllowedLifecycleOperations">The finite set of lifecycle operations granted to this human operator.</param>
/// <param name="ArtifactRevision">The revision number of the validated operator artifact.</param>
/// <param name="PublishedAtUtc">The UTC publication timestamp of the validated operator artifact.</param>
/// <param name="ExpiresAtUtc">The UTC expiration timestamp of the validated operator artifact.</param>
/// <param name="RevocationMaxAgeSeconds">The authoritative AD-5 revocation freshness bound in seconds (60).</param>
/// <param name="LoadedAtUtc">The UTC timestamp when the artifact load began (used to bound revocation freshness).</param>
public sealed record HumanOperatorResolution(
    OperatorPrincipalIdentity Identity,
    string CanonicalPrincipal,
    bool OperatorScoped,
    IReadOnlySet<OperatorLifecycleOperation> AllowedLifecycleOperations,
    long ArtifactRevision,
    DateTimeOffset PublishedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    int RevocationMaxAgeSeconds,
    DateTimeOffset LoadedAtUtc)
{
    /// <summary>Gets the compiled ordinal workload index from the same authorized snapshot.</summary>
    internal IReadOnlyDictionary<string, WorkloadIdentityResolution>? WorkloadsByAppId { get; init; }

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

    /// <summary>Determines whether this human operator is operator-scoped and explicitly allowed to invoke <paramref name="operation"/>.</summary>
    /// <param name="operation">The lifecycle operation to check.</param>
    /// <returns><see langword="true"/> when operator-scoped and explicitly granted; otherwise <see langword="false"/>.</returns>
    public bool AllowsLifecycleOperation(OperatorLifecycleOperation operation)
        => OperatorScoped && AllowedLifecycleOperations.Contains(operation);
}
