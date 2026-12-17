// <copyright file="Crockford.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using System.Globalization;

/// <summary>AD-23 lowercase base32 encodings. Neither spelling accepts aliases or case folding.</summary>
internal static class Crockford
{
    private const string Alphabet = "0123456789abcdefghjkmnpqrstvwxyz";

    /// <summary>Encodes a big-endian SHA-256 value with four leading zero bits.</summary>
    internal static string Digest(ReadOnlySpan<byte> digest)
    {
        if (digest.Length != 32)
        {
            throw new ArgumentException("Expected a complete SHA-256 digest.");
        }

        return Encode(digest, 4);
    }

    /// <summary>Checks an already encoded digest, including its four leading zero bits.</summary>
    internal static bool IsDigest(ReadOnlySpan<char> value)
        => value.Length == 52 && value[0] is '0' or '1' && !value.ContainsAnyExcept(Alphabet);

    /// <summary>Prefixes the exact byte count and pads the last digit on the right.</summary>
    internal static string Reversible(ReadOnlySpan<byte> bytes)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytes.Length, ushort.MaxValue);
        return bytes.Length.ToString("x4", CultureInfo.InvariantCulture) + Encode(bytes, 0);
    }

    /// <summary>Returns the original bytes only for a canonical length, alphabet and padding.</summary>
    internal static byte[]? Decode(ReadOnlySpan<char> encoded)
    {
        if (encoded.Length < 4 || encoded[..4].ContainsAnyExcept("0123456789abcdef"))
        {
            return null;
        }

        int length = int.Parse(encoded[..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (encoded.Length != 4 + ((length * 8 + 4) / 5))
        {
            return null;
        }

        byte[] bytes = new byte[length];
        int bits = 0, pending = 0, index = 0;
        foreach (char symbol in encoded[4..])
        {
            int value = Alphabet.IndexOf(symbol);
            if (value < 0)
            {
                return null;
            }

            pending = (pending << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes[index++] = (byte)(pending >> bits);
                pending &= (1 << bits) - 1;
            }
        }

        return pending == 0 ? bytes : null;
    }

    private static string Encode(ReadOnlySpan<byte> bytes, int bits)
    {
        char[] result = new char[(bytes.Length * 8 + bits + 4) / 5];
        int pending = 0, index = 0;
        foreach (byte value in bytes)
        {
            pending = (pending << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                result[index++] = Alphabet[(pending >> bits) & 31];
            }
        }

        if (bits != 0)
        {
            result[index] = Alphabet[(pending << (5 - bits)) & 31];
        }

        return new string(result);
    }
}
