// <copyright file="AdmissionAuthorityFreshness.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;

/// <summary>
/// Central fail-closed freshness evaluator enforcing the AD-5 60-second revocation bound across
/// cached operator artifacts, committed tenant admission reads, and admitted workload principals.
/// </summary>
internal static class AdmissionAuthorityFreshness
{
    /// <summary>The authoritative AD-5 revocation propagation bound in seconds (60).</summary>
    internal const int RequiredMaxAgeSeconds = OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds;

    /// <summary>The authoritative AD-5 revocation propagation window (60 seconds).</summary>
    internal static readonly TimeSpan RequiredMaxAge = TimeSpan.FromSeconds(RequiredMaxAgeSeconds);

    /// <summary>Maximum tolerated clock skew between EventStore event commit timestamps and Server observation time.</summary>
    internal static readonly TimeSpan MaxEventClockSkew = TimeSpan.FromSeconds(1);

    /// <summary>Determines whether <paramref name="timestamp"/> carries concrete, non-sentinel clock evidence.</summary>
    /// <param name="timestamp">The timestamp to check.</param>
    /// <returns><see langword="true"/> when non-default and bounded; otherwise <see langword="false"/>.</returns>
    internal static bool IsValidTimestamp(DateTimeOffset timestamp)
        => timestamp != default
            && timestamp != DateTimeOffset.MinValue
            && timestamp != DateTimeOffset.MaxValue;

    /// <summary>Reads current UTC clock evidence safely, failing closed when the clock is absent, sentinel, or faults.</summary>
    /// <param name="clock">The injected <see cref="TimeProvider"/>.</param>
    /// <param name="nowUtc">The validated current UTC instant on success.</param>
    /// <returns><see langword="true"/> when valid clock evidence is available; otherwise <see langword="false"/>.</returns>
    internal static bool TryGetUtcNow(TimeProvider? clock, out DateTimeOffset nowUtc)
    {
        nowUtc = default;
        if (clock is null)
        {
            return false;
        }

        try
        {
            DateTimeOffset candidate = clock.GetUtcNow();
            if (!IsValidTimestamp(candidate))
            {
                return false;
            }

            nowUtc = candidate;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Computes the earliest UTC expiration instant capped by the mandatory 60-second revocation bound.</summary>
    /// <param name="observedOrLoadedAtUtc">The fetch-start or observation UTC instant.</param>
    /// <param name="expiresAtUtc">The artifact expiration UTC instant (or <see cref="DateTimeOffset.MaxValue"/> when unbounded).</param>
    /// <param name="revocationMaxAgeSeconds">The declared revocation bound in seconds; must equal 60.</param>
    /// <param name="freshUntilUtc">The resulting expiration UTC instant on success.</param>
    /// <returns><see langword="true"/> when the bound and timestamps are valid; otherwise <see langword="false"/>.</returns>
    internal static bool TryComputeFreshUntil(
        DateTimeOffset observedOrLoadedAtUtc,
        DateTimeOffset expiresAtUtc,
        int revocationMaxAgeSeconds,
        out DateTimeOffset freshUntilUtc)
    {
        freshUntilUtc = default;
        if (revocationMaxAgeSeconds != RequiredMaxAgeSeconds
            || !IsValidTimestamp(observedOrLoadedAtUtc)
            || expiresAtUtc == default)
        {
            return false;
        }

        DateTimeOffset windowEnd = observedOrLoadedAtUtc <= DateTimeOffset.MaxValue - RequiredMaxAge
            ? observedOrLoadedAtUtc + RequiredMaxAge
            : DateTimeOffset.MaxValue;
        DateTimeOffset candidate = windowEnd < expiresAtUtc ? windowEnd : expiresAtUtc;
        if (!IsValidTimestamp(candidate) || candidate <= observedOrLoadedAtUtc)
        {
            return false;
        }

        freshUntilUtc = candidate;
        return true;
    }

    /// <summary>Checks structural and clock-bounded freshness of a validated operator artifact snapshot.</summary>
    /// <param name="artifact">The validated operator artifact.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <param name="remaining">The remaining positive freshness window when fresh.</param>
    /// <returns><see langword="true"/> when the artifact is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        ValidatedOperatorIdentityArtifact? artifact,
        TimeProvider? clock,
        out DateTimeOffset nowUtc,
        out TimeSpan remaining)
    {
        if (artifact is null || !TryGetUtcNow(clock, out nowUtc))
        {
            nowUtc = default;
            remaining = TimeSpan.Zero;
            return false;
        }

        return TryValidateArtifactWindow(
            artifact.PublishedAtUtc,
            artifact.LoadedAtUtc,
            artifact.ExpiresAtUtc,
            artifact.RevocationMaxAgeSeconds,
            nowUtc,
            out remaining,
            out _);
    }

    /// <summary>Checks freshness of a resolved workload identity mapping.</summary>
    /// <param name="resolution">The resolved workload mapping.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <param name="remaining">The remaining positive freshness window when fresh.</param>
    /// <returns><see langword="true"/> when the workload mapping is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        WorkloadIdentityResolution? resolution,
        TimeProvider? clock,
        out DateTimeOffset nowUtc,
        out TimeSpan remaining)
    {
        if (resolution is null || !TryGetUtcNow(clock, out nowUtc))
        {
            nowUtc = default;
            remaining = TimeSpan.Zero;
            return false;
        }

        return TryValidateArtifactWindow(
            resolution.PublishedAtUtc,
            resolution.LoadedAtUtc,
            resolution.ExpiresAtUtc,
            resolution.RevocationMaxAgeSeconds,
            nowUtc,
            out remaining,
            out _);
    }

    /// <summary>Checks freshness of a resolved human operator identity mapping.</summary>
    /// <param name="resolution">The resolved human operator mapping.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <param name="remaining">The remaining positive freshness window when fresh.</param>
    /// <returns><see langword="true"/> when the operator mapping is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        HumanOperatorResolution? resolution,
        TimeProvider? clock,
        out DateTimeOffset nowUtc,
        out TimeSpan remaining)
    {
        if (resolution is null || !TryGetUtcNow(clock, out nowUtc))
        {
            nowUtc = default;
            remaining = TimeSpan.Zero;
            return false;
        }

        return TryValidateArtifactWindow(
            resolution.PublishedAtUtc,
            resolution.LoadedAtUtc,
            resolution.ExpiresAtUtc,
            resolution.RevocationMaxAgeSeconds,
            nowUtc,
            out remaining,
            out _);
    }

    /// <summary>Checks freshness of a resolved pub/sub channel candidate route.</summary>
    /// <param name="resolution">The resolved channel route.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <param name="remaining">The remaining positive freshness window when fresh.</param>
    /// <returns><see langword="true"/> when the channel route is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        PubSubCandidateRouteResolution? resolution,
        TimeProvider? clock,
        out DateTimeOffset nowUtc,
        out TimeSpan remaining)
    {
        if (resolution is null || !TryGetUtcNow(clock, out nowUtc))
        {
            nowUtc = default;
            remaining = TimeSpan.Zero;
            return false;
        }

        return TryValidateArtifactWindow(
            resolution.PublishedAtUtc,
            resolution.LoadedAtUtc,
            resolution.ExpiresAtUtc,
            resolution.RevocationMaxAgeSeconds,
            nowUtc,
            out remaining,
            out _);
    }

    /// <summary>Checks freshness and change-time proof of committed tenant admission state.</summary>
    /// <param name="tenant">The folded committed tenant admission state.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <param name="remaining">The remaining positive freshness window when fresh.</param>
    /// <returns><see langword="true"/> when the committed tenant state is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        CommittedTenantAdmissionState? tenant,
        TimeProvider? clock,
        out DateTimeOffset nowUtc,
        out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (tenant is null
            || !TryGetUtcNow(clock, out nowUtc)
            || tenant.RevocationMaxAgeSeconds != RequiredMaxAgeSeconds
            || !IsValidTimestamp(tenant.ObservedAtUtc)
            || !IsValidTimestamp(tenant.LastCommittedChangeAtUtc)
            || tenant.LastCommittedChangeAtUtc > nowUtc + MaxEventClockSkew
            || nowUtc < tenant.ObservedAtUtc
            || !TryComputeFreshUntil(tenant.ObservedAtUtc, DateTimeOffset.MaxValue, tenant.RevocationMaxAgeSeconds, out DateTimeOffset expectedFreshUntil)
            || !IsValidTimestamp(tenant.FreshUntilUtc)
            || tenant.FreshUntilUtc > expectedFreshUntil
            || tenant.LastCommittedChangeAtUtc > tenant.FreshUntilUtc
            || nowUtc >= tenant.FreshUntilUtc)
        {
            nowUtc = default;
            return false;
        }

        remaining = tenant.FreshUntilUtc - nowUtc;
        return remaining > TimeSpan.Zero && remaining <= RequiredMaxAge;
    }

    /// <summary>Checks whether an admitted workload principal remains within its combined 60-second freshness window.</summary>
    /// <param name="principal">The admitted workload principal.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <returns><see langword="true"/> when the principal is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(TrustedInternalPrincipal? principal, TimeProvider? clock)
        => IsFresh(principal, clock, out _);

    /// <summary>Checks whether an admitted workload principal remains within its combined 60-second freshness window.</summary>
    /// <param name="principal">The admitted workload principal.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <returns><see langword="true"/> when the principal is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        TrustedInternalPrincipal? principal,
        TimeProvider? clock,
        out DateTimeOffset nowUtc)
    {
        if (principal is null
            || !TryGetUtcNow(clock, out nowUtc)
            || !IsValidTimestamp(principal.ArtifactLoadedAtUtc)
            || !IsValidTimestamp(principal.TenantObservedAtUtc)
            || !IsValidTimestamp(principal.FreshUntilUtc)
            || nowUtc < principal.ArtifactLoadedAtUtc
            || nowUtc < principal.TenantObservedAtUtc
            || !TryComputeFreshUntil(principal.ArtifactLoadedAtUtc, DateTimeOffset.MaxValue, RequiredMaxAgeSeconds, out DateTimeOffset artifactLimit)
            || !TryComputeFreshUntil(principal.TenantObservedAtUtc, DateTimeOffset.MaxValue, RequiredMaxAgeSeconds, out DateTimeOffset tenantLimit))
        {
            nowUtc = default;
            return false;
        }

        DateTimeOffset hardCeiling = artifactLimit < tenantLimit ? artifactLimit : tenantLimit;
        if (principal.FreshUntilUtc > hardCeiling || nowUtc >= principal.FreshUntilUtc)
        {
            nowUtc = default;
            return false;
        }

        return true;
    }

    private static bool TryValidateArtifactWindow(
        DateTimeOffset publishedAtUtc,
        DateTimeOffset loadedAtUtc,
        DateTimeOffset expiresAtUtc,
        int revocationMaxAgeSeconds,
        DateTimeOffset nowUtc,
        out TimeSpan remaining,
        out DateTimeOffset freshUntilUtc)
    {
        remaining = TimeSpan.Zero;
        freshUntilUtc = default;
        if (!IsValidTimestamp(nowUtc)
            || !IsValidTimestamp(publishedAtUtc)
            || !IsValidTimestamp(loadedAtUtc)
            || expiresAtUtc == default
            || expiresAtUtc <= publishedAtUtc
            || nowUtc < loadedAtUtc
            || nowUtc < publishedAtUtc
            || !TryComputeFreshUntil(loadedAtUtc, expiresAtUtc, revocationMaxAgeSeconds, out freshUntilUtc)
            || nowUtc >= freshUntilUtc)
        {
            return false;
        }

        remaining = freshUntilUtc - nowUtc;
        return remaining > TimeSpan.Zero && remaining <= RequiredMaxAge;
    }
}
