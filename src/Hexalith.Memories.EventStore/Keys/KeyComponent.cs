// <copyright file="KeyComponent.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Hexalith.Memories.Contracts.V1.Identifiers;

/// <summary>One position in a registered family, including its independent conformance vector.</summary>
/// <param name="Class">The AD-23 component class.</param>
/// <param name="Codec">The only permitted encoding for this position.</param>
/// <param name="Example">An admitted input.</param>
/// <param name="BytesHex">Expected codec input bytes including any domain separator.</param>
/// <param name="Output">Expected key component.</param>
internal sealed record KeyComponent(string Class, KeyCodec Codec, string Example, string BytesHex, string Output)
{
    /// <summary>Validates before ASCII encoding so no replacement characters can enter an identity.</summary>
    internal bool Accepts([NotNullWhen(true)] string? value) => Class switch
    {
        "tenant" => TenantIdentifierValidator.IsValid(value),
        "case" or "unit" => CaseAndMemoryUnitIdentifierValidator.IsValid(value),
        "schema" or "epoch" => value is { Length: > 0 } && value[0] is >= '1' and <= '9'
            && !value.AsSpan().ContainsAnyExceptInRange('0', '9')
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _),
        "source" => CloudEventSource.IsValid(value),
        "id" => value is { Length: >= 1 and <= 256 } && !value.AsSpan().ContainsAnyExceptInRange('!', '~'),
        _ => false,
    };

    /// <summary>Forms the exact ASCII text used both for encoding and for digest owner comparison.</summary>
    internal string Canonical(string validated)
        => Codec == KeyCodec.ReservedSha256Ascii ? Class + "\0" + validated : validated;

    /// <summary>Encodes validated canonical text with the registered codec.</summary>
    internal string Encode(string canonical) => Codec switch
    {
        KeyCodec.IssuedAscii => canonical,
        KeyCodec.ReservedSha256Ascii => Crockford.Digest(SHA256.HashData(Encoding.ASCII.GetBytes(canonical))),
        KeyCodec.ReversibleAscii => Crockford.Reversible(Encoding.ASCII.GetBytes(canonical)),
        _ => throw new InvalidOperationException("Unknown key codec."),
    };

    /// <summary>Checks the example against both the declared bytes and the complete output.</summary>
    internal bool MatchesVector()
        => Accepts(Example)
            && Convert.ToHexStringLower(Encoding.ASCII.GetBytes(Canonical(Example))) == BytesHex
            && Encode(Canonical(Example)) == Output;
}
