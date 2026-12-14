// <copyright file="MemoriesDomainResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Results;

using Hexalith.EventStore.Contracts.Events;
using Hexalith.Memories.EventStore.Domain.Events;

/// <summary>Represents the events emitted by a pure Memories aggregate command handler.</summary>
public sealed record MemoriesDomainResult(IReadOnlyList<IMemoriesEventPayload> Events)
{
    /// <summary>Gets the committed amendment on either a new decision or its exact replay.</summary>
    public TenantGrantAmendedEvent? GrantReceipt { get; init; }

    /// <summary>Gets the exact provisioning state accepted by the owning aggregate, when applicable.</summary>
    public TenantProvisioningReceipt? ProvisioningReceipt { get; init; }

    /// <summary>Gets a value indicating whether the command emitted only non-null, non-rejection events.</summary>
    public bool IsSuccess => Events.Count > 0 && Events.All(static item => item is not null and not IRejectionEvent);

    /// <summary>Gets a value indicating whether the command emitted domain rejection events.</summary>
    public bool IsRejection => Events.Count > 0 && Events.All(static item => item is IRejectionEvent);

    /// <summary>Gets a value indicating whether the command was idempotently ignored.</summary>
    public bool IsNoOp => Events.Count == 0;

    /// <summary>Creates a successful domain result.</summary>
    /// <param name="events">The emitted event payloads.</param>
    /// <returns>A successful result.</returns>
    public static MemoriesDomainResult Success(IReadOnlyList<IMemoriesEventPayload> events)
    {
        ArgumentNullException.ThrowIfNull(events);

        return events.Count == 0
            ? throw new ArgumentException("Success result requires at least one event.", nameof(events))
            : events.Any(static item => item is null)
                ? throw new ArgumentException("Success result cannot contain null events.", nameof(events))
                : events.Any(static item => item is IRejectionEvent)
                    ? throw new ArgumentException("Success result cannot contain rejection events.", nameof(events))
                    : new MemoriesDomainResult(events);
    }

    /// <summary>Creates a domain rejection result.</summary>
    /// <param name="rejectionEvents">The emitted rejection event payloads.</param>
    /// <returns>A rejection result.</returns>
    public static MemoriesDomainResult Rejection(IReadOnlyList<IMemoriesEventPayload> rejectionEvents)
    {
        ArgumentNullException.ThrowIfNull(rejectionEvents);

        return rejectionEvents.Count == 0
            ? throw new ArgumentException("Rejection result requires at least one rejection event.", nameof(rejectionEvents))
            : !rejectionEvents.All(static item => item is IRejectionEvent)
                ? throw new ArgumentException("Rejection result may contain only IRejectionEvent payloads.", nameof(rejectionEvents))
                : new MemoriesDomainResult(rejectionEvents);
    }

    /// <summary>Creates a no-op domain result.</summary>
    /// <returns>An empty result.</returns>
    public static MemoriesDomainResult NoOp() => new([]);
}
