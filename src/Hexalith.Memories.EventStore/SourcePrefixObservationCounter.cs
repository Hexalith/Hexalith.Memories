// <copyright file="SourcePrefixObservationCounter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>Serialized count and last-seen timestamp for a routed or unattributed portion of an observation.</summary>
/// <param name="Count">Total observations in this portion.</param>
/// <param name="LastSeenAtUnixMs">The most recent observation timestamp in Unix milliseconds.</param>
internal sealed record SourcePrefixObservationCounter(long Count, long LastSeenAtUnixMs)
{
    /// <summary>Returns the updated counter after one observation.</summary>
    internal static SourcePrefixObservationCounter Increment(SourcePrefixObservationCounter? previous, long observedMs)
        => previous is null
            ? new(1, observedMs)
            : new(previous.Count + 1, Math.Max(previous.LastSeenAtUnixMs, observedMs));
}
