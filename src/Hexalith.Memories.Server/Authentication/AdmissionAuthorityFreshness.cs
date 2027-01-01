// <copyright file="AdmissionAuthorityFreshness.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using System.Diagnostics.CodeAnalysis;

using Hexalith.Memories.Server.Authentication.Durable;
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

    /// <summary>Captures a monotonic clock timestamp safely, failing closed when unavailable or non-positive frequency.</summary>
    /// <param name="clock">The injected <see cref="TimeProvider"/>.</param>
    /// <param name="timestamp">The monotonic timestamp on success.</param>
    /// <returns><see langword="true"/> when monotonic clock evidence is available; otherwise <see langword="false"/>.</returns>
    internal static bool TryGetMonotonicTimestamp(TimeProvider? clock, out long timestamp)
    {
        timestamp = 0;
        if (clock is null)
        {
            return false;
        }

        try
        {
            if (clock.TimestampFrequency <= 0)
            {
                return false;
            }

            timestamp = clock.GetTimestamp();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Computes monotonic elapsed time safely, failing closed when unavailable or non-positive frequency.</summary>
    /// <param name="clock">The injected <see cref="TimeProvider"/>.</param>
    /// <param name="startingTimestamp">The monotonic timestamp captured at load or observation start.</param>
    /// <param name="elapsed">The monotonic elapsed duration on success.</param>
    /// <returns><see langword="true"/> when monotonic elapsed time could be computed; otherwise <see langword="false"/>.</returns>
    internal static bool TryGetMonotonicElapsed(TimeProvider? clock, long startingTimestamp, out TimeSpan elapsed)
    {
        elapsed = TimeSpan.Zero;
        if (clock is null)
        {
            return false;
        }

        try
        {
            if (clock.TimestampFrequency <= 0)
            {
                return false;
            }

            elapsed = clock.GetElapsedTime(startingTimestamp);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Creates a freshness-bounded <see cref="CancellationTokenSource"/> safely, failing closed if timer creation faults.</summary>
    /// <param name="delay">The positive remaining freshness bound (at most 60 seconds).</param>
    /// <param name="clock">The injected <see cref="TimeProvider"/>.</param>
    /// <param name="deadlineCts">The created deadline token source on success.</param>
    /// <returns><see langword="true"/> when the timer-backed deadline was created; otherwise <see langword="false"/>.</returns>
    internal static bool TryCreateDeadline(
        TimeSpan delay,
        TimeProvider? clock,
        [NotNullWhen(true)] out CancellationTokenSource? deadlineCts)
    {
        deadlineCts = null;
        if (clock is null || delay <= TimeSpan.Zero || delay > RequiredMaxAge)
        {
            return false;
        }

        try
        {
            deadlineCts = new CancellationTokenSource(delay, clock);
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
            artifact.LoadedTimestamp,
            clock,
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
            resolution.LoadedTimestamp,
            clock,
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
            resolution.LoadedTimestamp,
            clock,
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
            resolution.LoadedTimestamp,
            clock,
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
            || tenant.LastCommittedChangeAtUtc - nowUtc > MaxEventClockSkew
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

        TimeSpan tenantMonotonicBudget = tenant.ObservedMonotonicWindow ?? RequiredMaxAge;
        if (tenantMonotonicBudget <= TimeSpan.Zero
            || tenantMonotonicBudget > RequiredMaxAge
            || !TryValidateMonotonicRemaining(clock, tenant.ObservedTimestamp, tenantMonotonicBudget, out TimeSpan monotonicRemaining))
        {
            nowUtc = default;
            return false;
        }

        TimeSpan wallRemaining = tenant.FreshUntilUtc - nowUtc;
        remaining = wallRemaining < monotonicRemaining ? wallRemaining : monotonicRemaining;
        return remaining > TimeSpan.Zero && remaining <= RequiredMaxAge;
    }

    /// <summary>Checks whether an admitted workload principal remains within its combined 60-second freshness window.</summary>
    /// <param name="principal">The admitted workload principal.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <returns><see langword="true"/> when the principal is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(TrustedInternalPrincipal? principal, TimeProvider? clock)
        => IsFresh(principal, clock, out _, out _);

    /// <summary>Checks whether an admitted workload principal remains within its combined 60-second freshness window.</summary>
    /// <param name="principal">The admitted workload principal.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <returns><see langword="true"/> when the principal is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        TrustedInternalPrincipal? principal,
        TimeProvider? clock,
        out DateTimeOffset nowUtc)
        => IsFresh(principal, clock, out nowUtc, out _);

    /// <summary>Checks whether an admitted workload principal remains within its combined 60-second freshness window.</summary>
    /// <param name="principal">The admitted workload principal.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="nowUtc">The observed current UTC time when fresh.</param>
    /// <param name="remaining">The remaining positive freshness window capped by wall and monotonic bounds.</param>
    /// <returns><see langword="true"/> when the principal is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool IsFresh(
        TrustedInternalPrincipal? principal,
        TimeProvider? clock,
        out DateTimeOffset nowUtc,
        out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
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

        TimeSpan artifactMonotonicBudget = principal.ArtifactMonotonicWindow ?? (principal.FreshUntilUtc - principal.ArtifactLoadedAtUtc);
        TimeSpan tenantMonotonicBudget = principal.TenantMonotonicWindow ?? (principal.FreshUntilUtc - principal.TenantObservedAtUtc);
        if (artifactMonotonicBudget <= TimeSpan.Zero
            || artifactMonotonicBudget > RequiredMaxAge
            || tenantMonotonicBudget <= TimeSpan.Zero
            || tenantMonotonicBudget > RequiredMaxAge
            || !TryValidateMonotonicRemaining(clock, principal.ArtifactLoadedTimestamp, artifactMonotonicBudget, out TimeSpan artifactMonotonicRemaining)
            || !TryValidateMonotonicRemaining(clock, principal.TenantObservedTimestamp, tenantMonotonicBudget, out TimeSpan tenantMonotonicRemaining))
        {
            nowUtc = default;
            return false;
        }

        TimeSpan wallRemaining = principal.FreshUntilUtc - nowUtc;
        TimeSpan monotonicMin = artifactMonotonicRemaining < tenantMonotonicRemaining
            ? artifactMonotonicRemaining
            : tenantMonotonicRemaining;
        remaining = wallRemaining < monotonicMin ? wallRemaining : monotonicMin;
        if (remaining <= TimeSpan.Zero || remaining > RequiredMaxAge)
        {
            nowUtc = default;
            remaining = TimeSpan.Zero;
            return false;
        }

        return true;
    }

    /// <summary>Checks structural and clock-bounded freshness of a validated operator artifact snapshot and returns its anchored window.</summary>
    /// <param name="artifact">The validated operator artifact.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="window">The observation-anchored validity window when fresh.</param>
    /// <returns><see langword="true"/> when the artifact is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool TryGetWindow(
        ValidatedOperatorIdentityArtifact? artifact,
        TimeProvider? clock,
        out AuthorityWindow window)
    {
        window = default;
        if (artifact is null
            || !TryGetUtcNow(clock, out DateTimeOffset nowUtc)
            || !TryValidateArtifactWindow(
                artifact.PublishedAtUtc,
                artifact.LoadedAtUtc,
                artifact.ExpiresAtUtc,
                artifact.RevocationMaxAgeSeconds,
                artifact.LoadedTimestamp,
                clock,
                nowUtc,
                out TimeSpan remaining,
                out DateTimeOffset freshUntilUtc))
        {
            return false;
        }

        if (artifact.LoadedTimestamp is { } loadedTimestamp)
        {
            window = new AuthorityWindow(nowUtc, freshUntilUtc, loadedTimestamp, freshUntilUtc - artifact.LoadedAtUtc);
            return true;
        }

        if (!TryGetMonotonicTimestamp(clock, out long nowTimestamp))
        {
            return false;
        }

        window = new AuthorityWindow(nowUtc, freshUntilUtc, nowTimestamp, remaining);
        return true;
    }

    /// <summary>Checks freshness and change-time proof of committed tenant admission state and returns its anchored window.</summary>
    /// <param name="tenant">The folded committed tenant admission state.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="window">The observation-anchored validity window when fresh.</param>
    /// <returns><see langword="true"/> when the committed tenant state is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool TryGetWindow(
        CommittedTenantAdmissionState? tenant,
        TimeProvider? clock,
        out AuthorityWindow window)
    {
        window = default;
        if (tenant is null || !IsFresh(tenant, clock, out DateTimeOffset nowUtc, out TimeSpan remaining))
        {
            return false;
        }

        if (tenant.ObservedTimestamp is { } observedTimestamp)
        {
            TimeSpan monotonicBudget = tenant.ObservedMonotonicWindow ?? RequiredMaxAge;
            window = new AuthorityWindow(nowUtc, tenant.FreshUntilUtc, observedTimestamp, monotonicBudget);
            return true;
        }

        if (!TryGetMonotonicTimestamp(clock, out long nowTimestamp))
        {
            return false;
        }

        window = new AuthorityWindow(nowUtc, tenant.FreshUntilUtc, nowTimestamp, remaining);
        return true;
    }

    /// <summary>Checks whether an admitted workload principal remains fresh and returns its anchored validity window.</summary>
    /// <param name="principal">The admitted workload principal.</param>
    /// <param name="clock">The clock proving current UTC time.</param>
    /// <param name="window">The observation-anchored validity window when fresh.</param>
    /// <returns><see langword="true"/> when the principal is provably fresh; otherwise <see langword="false"/>.</returns>
    internal static bool TryGetWindow(
        TrustedInternalPrincipal? principal,
        TimeProvider? clock,
        out AuthorityWindow window)
    {
        window = default;
        if (principal is null
            || !TryGetUtcNow(clock, out DateTimeOffset nowUtc)
            || !IsValidTimestamp(principal.ArtifactLoadedAtUtc)
            || !IsValidTimestamp(principal.TenantObservedAtUtc)
            || !IsValidTimestamp(principal.FreshUntilUtc)
            || nowUtc < principal.ArtifactLoadedAtUtc
            || nowUtc < principal.TenantObservedAtUtc
            || !TryComputeFreshUntil(principal.ArtifactLoadedAtUtc, DateTimeOffset.MaxValue, RequiredMaxAgeSeconds, out DateTimeOffset artifactLimit)
            || !TryComputeFreshUntil(principal.TenantObservedAtUtc, DateTimeOffset.MaxValue, RequiredMaxAgeSeconds, out DateTimeOffset tenantLimit))
        {
            return false;
        }

        DateTimeOffset hardCeiling = artifactLimit < tenantLimit ? artifactLimit : tenantLimit;
        if (principal.FreshUntilUtc > hardCeiling || nowUtc >= principal.FreshUntilUtc)
        {
            return false;
        }

        TimeSpan artifactMonotonicBudget = principal.ArtifactMonotonicWindow ?? (principal.FreshUntilUtc - principal.ArtifactLoadedAtUtc);
        TimeSpan tenantMonotonicBudget = principal.TenantMonotonicWindow ?? (principal.FreshUntilUtc - principal.TenantObservedAtUtc);
        if (artifactMonotonicBudget <= TimeSpan.Zero
            || artifactMonotonicBudget > RequiredMaxAge
            || tenantMonotonicBudget <= TimeSpan.Zero
            || tenantMonotonicBudget > RequiredMaxAge
            || !TryValidateMonotonicRemaining(clock, principal.ArtifactLoadedTimestamp, artifactMonotonicBudget, out TimeSpan artifactMonotonicRemaining)
            || !TryValidateMonotonicRemaining(clock, principal.TenantObservedTimestamp, tenantMonotonicBudget, out TimeSpan tenantMonotonicRemaining))
        {
            return false;
        }

        TimeSpan wallRemaining = principal.FreshUntilUtc - nowUtc;
        TimeSpan monotonicMin = artifactMonotonicRemaining < tenantMonotonicRemaining
            ? artifactMonotonicRemaining
            : tenantMonotonicRemaining;
        TimeSpan remaining = wallRemaining < monotonicMin ? wallRemaining : monotonicMin;
        if (remaining <= TimeSpan.Zero || remaining > RequiredMaxAge)
        {
            return false;
        }

        bool artifactTighter = artifactMonotonicRemaining <= tenantMonotonicRemaining;
        long? tighterTimestamp = artifactTighter ? principal.ArtifactLoadedTimestamp : principal.TenantObservedTimestamp;
        TimeSpan tighterBudget = artifactTighter ? artifactMonotonicBudget : tenantMonotonicBudget;
        if (tighterTimestamp is { } startTimestamp)
        {
            window = new AuthorityWindow(nowUtc, principal.FreshUntilUtc, startTimestamp, tighterBudget);
            return true;
        }

        if (!TryGetMonotonicTimestamp(clock, out long nowTimestamp))
        {
            return false;
        }

        window = new AuthorityWindow(nowUtc, principal.FreshUntilUtc, nowTimestamp, remaining);
        return true;
    }

    private static bool TryValidateArtifactWindow(
        DateTimeOffset publishedAtUtc,
        DateTimeOffset loadedAtUtc,
        DateTimeOffset expiresAtUtc,
        int revocationMaxAgeSeconds,
        long? loadedTimestamp,
        TimeProvider? clock,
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

        TimeSpan monotonicBudget = freshUntilUtc - loadedAtUtc;
        if (monotonicBudget <= TimeSpan.Zero
            || monotonicBudget > RequiredMaxAge
            || !TryValidateMonotonicRemaining(clock, loadedTimestamp, monotonicBudget, out TimeSpan monotonicRemaining))
        {
            return false;
        }

        TimeSpan wallRemaining = freshUntilUtc - nowUtc;
        remaining = wallRemaining < monotonicRemaining ? wallRemaining : monotonicRemaining;
        return remaining > TimeSpan.Zero && remaining <= RequiredMaxAge;
    }

    private static bool TryValidateMonotonicRemaining(
        TimeProvider? clock,
        long? startedTimestamp,
        TimeSpan maxWindow,
        out TimeSpan remaining)
    {
        if (startedTimestamp is not { } timestamp)
        {
            remaining = maxWindow;
            return true;
        }

        if (!TryGetMonotonicElapsed(clock, timestamp, out TimeSpan elapsed)
            || elapsed < TimeSpan.Zero
            || elapsed >= maxWindow)
        {
            remaining = TimeSpan.Zero;
            return false;
        }

        remaining = maxWindow - elapsed;
        return remaining > TimeSpan.Zero && remaining <= maxWindow;
    }
}
