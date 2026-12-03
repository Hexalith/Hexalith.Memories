// <copyright file="IRoutedObservedEventTypeStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>Optional source attribution for an observation store, without changing its tenant-wide view.</summary>
public interface IRoutedObservedEventTypeStore : IObservedEventTypeStore
{
    /// <summary>Records an observation for the selected route and in the tenant-wide totals.</summary>
    /// <param name="tenantId">The resolved tenant id.</param>
    /// <param name="aggregateType">The derived aggregate type.</param>
    /// <param name="eventType">The CloudEvents <c>type</c> header.</param>
    /// <param name="observedAt">The observation timestamp.</param>
    /// <param name="matchedSourcePrefix">The exact configured prefix that matched, not the incoming source.</param>
    /// <param name="cancellationToken">The write cancellation token.</param>
    /// <returns>A task that completes after the observation is recorded or the write fails open.</returns>
    Task RecordRoutedObservationAsync(
        string tenantId,
        string aggregateType,
        string eventType,
        DateTimeOffset observedAt,
        string matchedSourcePrefix,
        CancellationToken cancellationToken);

    /// <summary>Reads in-window routed and unattributed observations across the tenant's discovered aggregate types.</summary>
    /// <param name="tenantId">The tenant id.</param>
    /// <param name="window">The observation window relative to the store clock.</param>
    /// <param name="cancellationToken">The read cancellation token.</param>
    /// <returns>The tenant-wide totals and their in-window route breakdown from the same observation reads.</returns>
    Task<RoutedObservationSnapshot> GetRoutedObservationSnapshotAsync(
        string tenantId,
        TimeSpan window,
        CancellationToken cancellationToken);
}
