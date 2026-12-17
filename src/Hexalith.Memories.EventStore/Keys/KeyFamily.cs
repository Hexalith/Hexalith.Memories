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
        "cev1", CommandDestination, 4096,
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

    internal const string CommandDestination = "EventStore.Command.IdempotencyKey";
    internal const string ReservationDestination = "Dapr.State.Key";
    internal const string RedisProjectionDestination = "Redis.Projection.Key";
    internal const string GraphProjectionDestination = "FalkorDB.Projection.Id";

    // Tenant prefix (41), raw-vector token (101) and colon plus a ten-digit chunk ordinal (11).
    internal const int RedisProjectionMaxBytes = 153;

    private static readonly KeyComponent[] _projectionComponents =
    [
        CloudEvent.Components[0],
        CloudEvent.Components[1],
        new("unit", KeyCodec.IssuedAscii, "01ARZ3NDEKTSV4RRFFQ69G5FAW",
            "303141525a334e44454b54535634525246465136394735464157", "01ARZ3NDEKTSV4RRFFQ69G5FAW"),
        new("schema", KeyCodec.IssuedAscii, "1", "31", "1"),
        new("epoch", KeyCodec.IssuedAscii, "23", "3233", "23"),
    ];

    /// <summary>The syntactic projection document family.</summary>
    internal static KeyFamily Syntactic { get; } = new("spv1", RedisProjectionDestination, RedisProjectionMaxBytes, [.. _projectionComponents]);

    /// <summary>The raw embedding document family. Chunk keys extend its document key with the exact ordinal.</summary>
    internal static KeyFamily RawVector { get; } = new("rvv1", RedisProjectionDestination, RedisProjectionMaxBytes, [.. _projectionComponents]);

    /// <summary>The natural-language embedding document family.</summary>
    internal static KeyFamily NaturalLanguageVector { get; } = new("nlvv1", RedisProjectionDestination, RedisProjectionMaxBytes, [.. _projectionComponents]);

    /// <summary>The durable source artifact family.</summary>
    internal static KeyFamily SourceArtifact { get; } = new("sav1", RedisProjectionDestination, RedisProjectionMaxBytes, [.. _projectionComponents]);

    /// <summary>The graph node identity family.</summary>
    internal static KeyFamily Graph { get; } = new("gpv1", GraphProjectionDestination, 128, [.. _projectionComponents]);

    /// <summary>Permanent Dapr owner key. Reuses the exact tenant and source digest vectors from cev1.</summary>
    internal static KeyFamily DigestReservation { get; } = new(
        "cdrv1", ReservationDestination, 79, [CloudEvent.Components[0], CloudEvent.Components[2]]);
}
