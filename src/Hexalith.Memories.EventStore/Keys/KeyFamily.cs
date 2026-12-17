// <copyright file="KeyFamily.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using System.Collections.Immutable;

/// <summary>A versioned destination and ordered, fixed-arity component contract.</summary>
/// <param name="Tag">The allocated versioned tag.</param>
/// <param name="Destination">The destination naming scheme.</param>
/// <param name="MaxBytes">Its complete UTF-8 byte budget.</param>
/// <param name="Components">The positions and their golden vectors.</param>
internal sealed record KeyFamily(string Tag, string Destination, int MaxBytes, ImmutableArray<KeyComponent> Components)
{
    /// <summary>The original AD-4 CloudEvent identity for EventStore command idempotency.</summary>
    internal static KeyFamily CloudEvent { get; } = new(
        "cev1", "EventStore.Command.IdempotencyKey", 4096,
        [
            new("tenant", KeyCodec.IssuedAscii, "a0123456789abcdefghj",
                "613031323334353637383961626364656667686a", "a0123456789abcdefghj"),
            new("case", KeyCodec.IssuedAscii, "01ARZ3NDEKTSV4RRFFQ69G5FAV",
                "303141525a334e44454b54535634525246465136394735464156", "01ARZ3NDEKTSV4RRFFQ69G5FAV"),
            new("source", KeyCodec.ReservedSha256Ascii, "https://example.org/A%2f",
                "736f757263650068747470733a2f2f6578616d706c652e6f72672f41253266",
                "1xqywe9k5afts4r4g4caesrb1c3xqn2e4yr39x55k95020bm6pd4"),
            new("id", KeyCodec.ReversibleAscii, "u:Z!", "753a5a21", "0004emx5m88"),
        ]);

    /// <summary>Permanent Dapr owner key. Reuses the exact tenant and source digest vectors from cev1.</summary>
    internal static KeyFamily DigestReservation { get; } = new(
        "cdrv1", "Dapr.State.Key", 79, [CloudEvent.Components[0], CloudEvent.Components[2]]);
}
