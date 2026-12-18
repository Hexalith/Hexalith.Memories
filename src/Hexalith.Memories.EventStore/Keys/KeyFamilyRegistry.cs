// <copyright file="KeyFamilyRegistry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using System.Collections.Immutable;
using System.Text.RegularExpressions;

/// <summary>Append-only family registry. Each snapshot includes the original CloudEvent definition.</summary>
internal sealed partial class KeyFamilyRegistry
{
    private readonly ImmutableDictionary<string, KeyFamily> _families;

    private KeyFamilyRegistry(ImmutableDictionary<string, KeyFamily> families) => _families = families;

    /// <summary>Gets the checked production registry.</summary>
    internal static KeyFamilyRegistry Default { get; } =
        new KeyFamilyRegistry(ImmutableDictionary.Create<string, KeyFamily>(StringComparer.Ordinal))
            .Register(KeyFamily.CloudEvent)
            .Register(KeyFamily.DigestReservation)
            .Register(KeyFamily.Syntactic)
            .Register(KeyFamily.RawVector)
            .Register(KeyFamily.NaturalLanguageVector)
            .Register(KeyFamily.SourceArtifact)
            .Register(KeyFamily.Graph);

    /// <summary>Returns a new snapshot only for a fresh tag with a complete supported schema.</summary>
    internal KeyFamilyRegistry Register(KeyFamily family)
    {
        if (family is null || string.IsNullOrEmpty(family.Tag) || !VersionedTag().IsMatch(family.Tag)
            || _families.ContainsKey(family.Tag) || string.IsNullOrWhiteSpace(family.Destination)
            || !HasSupportedSchema(family) || !family.Components.All(part => part.MatchesVector())
            || (family.Destination is KeyFamily.RedisProjectionDestination or KeyFamily.GraphProjectionDestination
                && family.MaxBytes < ProjectionDocumentKey.MaximumBytes(family))
            // Every component and the tag are ASCII. Even the golden output must fit the destination.
            || family.MaxBytes < family.Tag.Length + family.Components.Sum(part => 1 + part.Output.Length))
        {
            throw new ArgumentException("Invalid or duplicate key family. Check schema and vectors and allocate a fresh tag.");
        }

        return new(_families.Add(family.Tag, family));
    }

    /// <summary>Looks up an exact registered tag without a fallback.</summary>
    internal KeyFamily? Find(string? tag) => tag is null ? null : _families.GetValueOrDefault(tag);

    /// <summary>Gets the checked two-position state key used by the owner adapter.</summary>
    internal KeyFamily Reservation => _families[KeyFamily.DigestReservation.Tag];

    private static bool HasSupportedSchema(KeyFamily family)
    {
        if (family.Components.IsDefaultOrEmpty)
        {
            return false;
        }

        return family.Destination switch
        {
            KeyFamily.ReservationDestination => family.Components is
            [
                { Class: "tenant", Codec: KeyCodec.IssuedAscii },
                { Class: "source", Codec: KeyCodec.ReservedSha256Ascii },
            ],
            KeyFamily.CommandDestination => family.Components is
            [
                { Class: "tenant", Codec: KeyCodec.IssuedAscii },
                { Class: "case", Codec: KeyCodec.IssuedAscii },
                { Class: "source", Codec: KeyCodec.ReservedSha256Ascii },
                { Class: "id", Codec: KeyCodec.ReversibleAscii },
            ],
            KeyFamily.RedisProjectionDestination or KeyFamily.GraphProjectionDestination => family.Components is
            [
                { Class: "tenant", Codec: KeyCodec.IssuedAscii },
                { Class: "case", Codec: KeyCodec.IssuedAscii },
                { Class: "unit", Codec: KeyCodec.IssuedAscii },
                { Class: "schema", Codec: KeyCodec.IssuedAscii },
                { Class: "epoch", Codec: KeyCodec.IssuedAscii },
            ],
            _ => false,
        };
    }

    [GeneratedRegex(@"\A[a-tv-z][a-tv-z0-9]*v[1-9][0-9]*\z")]
    private static partial Regex VersionedTag();
}
