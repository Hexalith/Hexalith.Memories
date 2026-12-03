// <copyright file="RoutedObservedEventType.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>An event observation attributable to a configured route when that information is known.</summary>
/// <param name="Observation">The observation summary for the route, or for the unattributed remainder.</param>
/// <param name="MatchedSourcePrefix">The matched configured prefix, or <see langword="null"/> when attribution is unknown.</param>
public sealed record RoutedObservedEventType(ObservedEventType Observation, string? MatchedSourcePrefix)
{
    /// <summary>Gets whether an unattributed row predates the attribution-capable store format.</summary>
    public bool IsLegacyUnattributed { get; init; }
}
