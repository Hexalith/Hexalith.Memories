// <copyright file="CrockfordTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests.Keys;

using Hexalith.Memories.EventStore.Keys;

using Shouldly;

/// <summary>Independent MSB-first vectors and canonical decoding checks.</summary>
public sealed class CrockfordTests
{
    /// <summary>Checks both extreme digest values and a known SHA-256 vector.</summary>
    [Fact]
    public void DigestPreservesAll256BitsAndPadsOnTheLeft()
    {
        Crockford.Digest(new byte[32]).ShouldBe(new string('0', 52));
        Crockford.Digest(Enumerable.Repeat((byte)255, 32).ToArray()).ShouldBe("1" + new string('z', 51));
        Crockford.Digest(Convert.FromHexString("a9240870161b75d65335b5b37f0d3adc5de4928fe6bb536643273f55342ed0f8"))
            .ShouldBe("1a9411r1c6vnts9kbddkfw6knq2xwj98zsnvadk469szamt2xm7r");
        Should.Throw<ArgumentException>(() => Crockford.Digest(new byte[31]));
        Should.Throw<ArgumentException>(() => Crockford.Digest(new byte[33]));
    }

    /// <summary>Verifies canonical encoding and decoding against fixed byte strings.</summary>
    [Theory]
    [InlineData("", "0000")]
    [InlineData("21", "000144")]
    [InlineData("7e", "0001fr")]
    [InlineData("4964", "000295j0")]
    [InlineData("753a5a21", "0004emx5m88")]
    [InlineData("4576656e743a75233432", "000a8nv6avkm79tj6d1j")]
    public void ReversibleMatchesByteVectors(string hex, string encoded)
    {
        byte[] bytes = Convert.FromHexString(hex);
        Crockford.Reversible(bytes).ShouldBe(encoded);
        Crockford.Decode(encoded).ShouldBe(bytes);
    }

    /// <summary>Exercises the largest representable length and the first overflow.</summary>
    [Fact]
    public void ReversibleLengthIsExactlyUnsigned16Bits()
    {
        byte[] maximum = Enumerable.Repeat((byte)255, ushort.MaxValue).ToArray();
        string encoded = Crockford.Reversible(maximum);
        encoded.ShouldStartWith("ffff");
        Crockford.Decode(encoded).ShouldBe(maximum);
        Should.Throw<ArgumentOutOfRangeException>(() => Crockford.Reversible(new byte[65536]));
    }

    /// <summary>Refuses alternative spellings that would decode to the same bytes.</summary>
    [Theory]
    [InlineData("000")]
    [InlineData("0000a")]
    [InlineData("0001440")]
    [InlineData("000244")]
    [InlineData("000A8nv6avkm79tj6d1j")]
    [InlineData(" 00144")]
    [InlineData("0001Fr")]
    [InlineData("0001fu")]
    [InlineData("0001il")]
    [InlineData("0001o0")]
    [InlineData("000145")]
    [InlineData("000295j1")]
    [InlineData("0004emx5m89")]
    public void DecodeRejectsIncorrectLengthsAlphabetAndNonzeroPadding(string malformed)
        => Crockford.Decode(malformed).ShouldBeNull();
}
