// <copyright file="HandlerObservationReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Handlers;

using Hexalith.Memories.EventStore;

/// <summary>Reads route attribution when supported without treating legacy totals as attributed.</summary>
internal static class HandlerObservationReader
{
    /// <summary>Returns the current tenant totals and their known or unattributed portions.</summary>
    internal static async Task<RoutedObservationSnapshot> ReadAsync(
        IObservedEventTypeStore store,
        string tenantId,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        if (store is IRoutedObservedEventTypeStore routedStore)
        {
            return await routedStore.GetRoutedObservationSnapshotAsync(tenantId, window, cancellationToken)
                .ConfigureAwait(false);
        }

        IReadOnlyList<ObservedEventType> observations = await store.GetAllObservedTypesAsync(tenantId, window, cancellationToken)
            .ConfigureAwait(false);
        return new(observations, [.. observations.Select(observation => new RoutedObservedEventType(observation, null)
        {
            IsLegacyUnattributed = true,
        })]);
    }
}
