// <copyright file="AuthorityWindow.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

/// <summary>An authority validity window anchored to the evidence's wall-clock deadline and monotonic observation.</summary>
/// <param name="ObservedAtUtc">The UTC instant when the evidence was validated.</param>
/// <param name="FreshUntilUtc">The absolute UTC expiry instant of the validated evidence.</param>
/// <param name="MonotonicStart">The monotonic clock origin anchored to the evidence observation.</param>
/// <param name="MonotonicWindow">The monotonic lifetime from <paramref name="MonotonicStart"/> until expiry.</param>
internal readonly record struct AuthorityWindow(
    DateTimeOffset ObservedAtUtc,
    DateTimeOffset FreshUntilUtc,
    long MonotonicStart,
    TimeSpan MonotonicWindow)
{
    /// <summary>Computes the remaining provable lifetime against both clocks without shifting the original deadline.</summary>
    /// <param name="clock">The clock proving current wall and monotonic time.</param>
    /// <param name="lastObservedUtc">The last observed UTC instant for monotonic wall-clock regression checks.</param>
    /// <param name="nowUtc">The observed current UTC time when valid.</param>
    /// <param name="elapsed">The monotonic elapsed duration since <see cref="MonotonicStart"/>.</param>
    /// <param name="remaining">The remaining positive lifetime capped by both clocks.</param>
    /// <returns><see langword="true"/> when the anchored window remains provably unexpired; otherwise <see langword="false"/>.</returns>
    internal bool TryGetRemaining(
        TimeProvider clock,
        DateTimeOffset lastObservedUtc,
        out DateTimeOffset nowUtc,
        out TimeSpan elapsed,
        out TimeSpan remaining)
    {
        nowUtc = default;
        elapsed = TimeSpan.Zero;
        remaining = TimeSpan.Zero;
        if (!AdmissionAuthorityFreshness.IsValidTimestamp(ObservedAtUtc)
            || !AdmissionAuthorityFreshness.IsValidTimestamp(FreshUntilUtc)
            || FreshUntilUtc <= ObservedAtUtc
            || MonotonicWindow <= TimeSpan.Zero
            || MonotonicWindow > AdmissionAuthorityFreshness.RequiredMaxAge
            || !AdmissionAuthorityFreshness.TryGetUtcNow(clock, out nowUtc)
            || nowUtc < ObservedAtUtc
            || (lastObservedUtc != default && nowUtc < lastObservedUtc)
            || nowUtc >= FreshUntilUtc
            || !AdmissionAuthorityFreshness.TryGetMonotonicElapsed(clock, MonotonicStart, out elapsed)
            || elapsed < TimeSpan.Zero
            || elapsed >= MonotonicWindow)
        {
            return false;
        }

        TimeSpan wallRemaining = FreshUntilUtc - nowUtc;
        TimeSpan monotonicRemaining = MonotonicWindow - elapsed;
        remaining = wallRemaining < monotonicRemaining ? wallRemaining : monotonicRemaining;
        return remaining > TimeSpan.Zero && remaining <= AdmissionAuthorityFreshness.RequiredMaxAge;
    }

    /// <summary>Builds a window anchored at the current clock reading for a bounded remaining lifetime.</summary>
    /// <param name="clock">The clock proving current wall and monotonic time.</param>
    /// <param name="remaining">The remaining lifetime to anchor.</param>
    /// <returns>An <see cref="AuthorityWindow"/> anchored to the current instant on both clocks.</returns>
    internal static AuthorityWindow FromRemaining(TimeProvider clock, TimeSpan remaining)
    {
        if (remaining <= TimeSpan.Zero
            || remaining > AdmissionAuthorityFreshness.RequiredMaxAge
            || !AdmissionAuthorityFreshness.TryGetUtcNow(clock, out DateTimeOffset now)
            || !AdmissionAuthorityFreshness.TryGetMonotonicTimestamp(clock, out long start))
        {
            throw WorkflowBinding.Denied();
        }

        return new AuthorityWindow(now, now + remaining, start, remaining);
    }
}
