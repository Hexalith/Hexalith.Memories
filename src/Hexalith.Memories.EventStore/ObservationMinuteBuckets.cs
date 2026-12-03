// <copyright file="ObservationMinuteBuckets.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>Bounded sparse history of observations, indexed by UTC minute.</summary>
internal static class ObservationMinuteBuckets
{
    /// <summary>The maximum supported observation window.</summary>
    internal static readonly TimeSpan MaximumWindow = TimeSpan.FromHours(TenantEventRoutingOptions.DefaultObservationWindowHours);

    /// <summary>Whether an observation is neither in the future nor older than the maximum window.</summary>
    internal static bool IsRecordable(DateTimeOffset observedAt, DateTimeOffset now)
        => observedAt <= now && now - observedAt <= MaximumWindow;

    /// <summary>
    /// Retains only positive buckets within the maximum window and increments the observation's UTC minute.
    /// Invalid observations cannot enter or refresh history.
    /// </summary>
    internal static Dictionary<long, long> Record(
        IReadOnlyDictionary<long, long>? current,
        DateTimeOffset observedAt,
        DateTimeOffset now)
    {
        if (!IsRecordable(observedAt, now))
        {
            throw new ArgumentOutOfRangeException(nameof(observedAt), "Observation is outside the retained time range.");
        }

        (long first, long last) = GetWindowMinutes(now, MaximumWindow);
        Dictionary<long, long> updated = [];
        if (current is not null)
        {
            foreach ((long minute, long count) in current)
            {
                if (minute >= first && minute <= last && count > 0)
                {
                    updated.Add(minute, count);
                }
            }
        }

        long observedMinute = ToUtcMinute(observedAt);
        if (observedMinute >= first)
        {
            updated[observedMinute] = AddSaturating(updated.GetValueOrDefault(observedMinute), 1);
        }

        return updated;
    }

    /// <summary>
    /// Counts known observations in the requested number of UTC minutes, including the current partial minute.
    /// The oldest partial minute is outside the count; it may still be visible as an exact last-seen timestamp.
    /// Legacy counters without history have no known count.
    /// </summary>
    internal static long CountInWindow(
        IReadOnlyDictionary<long, long>? buckets,
        TimeSpan window,
        DateTimeOffset now)
    {
        if (buckets is null || window <= TimeSpan.Zero)
        {
            return 0;
        }

        (long first, long last) = GetWindowMinutes(now, window > MaximumWindow ? MaximumWindow : window);
        long total = 0;
        foreach ((long minute, long count) in buckets)
        {
            if (minute >= first && minute <= last && count > 0)
            {
                total = AddSaturating(total, count);
            }
        }

        return total;
    }

    /// <summary>Adds two nonnegative counts, saturating at the contract's maximum integer value.</summary>
    internal static long AddSaturating(long existing, long increment)
        => existing > long.MaxValue - increment ? long.MaxValue : existing + increment;

    /// <summary>Preserves the latest authoritative timestamp unless a legacy value is in the future.</summary>
    internal static long GetLastSeen(long? previous, DateTimeOffset observedAt, DateTimeOffset now)
    {
        long observedMs = observedAt.ToUnixTimeMilliseconds();
        return previous is long lastSeen && lastSeen <= now.ToUnixTimeMilliseconds()
            ? Math.Max(lastSeen, observedMs)
            : observedMs;
    }

    private static (long First, long Last) GetWindowMinutes(DateTimeOffset now, TimeSpan window)
    {
        long minuteCount = window.Ticks / TimeSpan.TicksPerMinute;
        if (window.Ticks % TimeSpan.TicksPerMinute != 0)
        {
            minuteCount++;
        }

        long cutoffTicks = Math.Max(0, now.UtcTicks - window.Ticks);
        long roundedUpCutoffMinute = ToUtcMinute(cutoffTicks)
            + (cutoffTicks % TimeSpan.TicksPerMinute == 0 ? 0 : 1);
        long last = ToUtcMinute(now);
        return (Math.Max(roundedUpCutoffMinute, last - minuteCount + 1), last);
    }

    private static long ToUtcMinute(DateTimeOffset timestamp) => ToUtcMinute(timestamp.UtcTicks);

    private static long ToUtcMinute(long utcTicks)
        => (utcTicks / TimeSpan.TicksPerMinute) - (DateTimeOffset.UnixEpoch.UtcTicks / TimeSpan.TicksPerMinute);
}
