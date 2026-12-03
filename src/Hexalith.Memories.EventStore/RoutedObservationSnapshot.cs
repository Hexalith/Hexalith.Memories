// <copyright file="RoutedObservationSnapshot.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>Tenant-wide observation totals and route-attributed rows from the same reads.</summary>
/// <param name="TenantObservations">The tenant-wide observation view with rolling counts.</param>
/// <param name="RoutedObservations">Rows for each matching prefix and the eligible unattributed remainder.</param>
public sealed record RoutedObservationSnapshot(
    IReadOnlyList<ObservedEventType> TenantObservations,
    IReadOnlyList<RoutedObservedEventType> RoutedObservations)
{
    /// <summary>Gets whether discovery includes every aggregate named by the written index.</summary>
    public bool IsDiscoveryComplete { get; init; } = true;
}
