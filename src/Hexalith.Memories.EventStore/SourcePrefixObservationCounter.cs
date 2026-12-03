// <copyright file="SourcePrefixObservationCounter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>Serialized count and last-seen timestamp for a routed or unattributed portion of an observation.</summary>
/// <param name="Count">Cumulative count retained for compatibility with older readers.</param>
/// <param name="LastSeenAtUnixMs">The most recent observation timestamp in Unix milliseconds.</param>
internal sealed record SourcePrefixObservationCounter(long Count, long LastSeenAtUnixMs)
{
    /// <summary>Known UTC-minute observations. Older records omit this field and contribute no rolling count.</summary>
    public Dictionary<long, long>? MinuteBuckets { get; init; }

    /// <summary>Returns the updated counter after one observation.</summary>
    internal static SourcePrefixObservationCounter Increment(
        SourcePrefixObservationCounter? previous,
        DateTimeOffset observedAt,
        DateTimeOffset now)
        => new(
            ObservationMinuteBuckets.AddSaturating(Math.Max(0, previous?.Count ?? 0), 1),
            ObservationMinuteBuckets.GetLastSeen(previous?.LastSeenAtUnixMs, observedAt, now))
        {
            MinuteBuckets = ObservationMinuteBuckets.Record(previous?.MinuteBuckets, observedAt, now),
        };
}
