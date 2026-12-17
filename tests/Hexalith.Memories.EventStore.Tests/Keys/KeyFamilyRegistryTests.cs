// <copyright file="KeyFamilyRegistryTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests.Keys;

using Hexalith.Memories.EventStore.Keys;

using Shouldly;

/// <summary>Registration must fail before any key can be requested.</summary>
public sealed class KeyFamilyRegistryTests
{
    private static readonly KeyFamily _original = KeyFamily.CloudEvent;

    /// <summary>Preserves every position and the original budget across attempted tag reuse.</summary>
    [Fact]
    public void ReuseCannotReplaceAnyPartOfTheRegisteredContract()
    {
        var parts = _original.Components;
        KeyFamily[] attempts =
        [
            _original,
            _original with { Components = parts.RemoveAt(3) },
            _original with { Components = [parts[1], parts[0], parts[2], parts[3]] },
            _original with { Components = parts.SetItem(3, parts[3] with { Codec = KeyCodec.IssuedAscii }) },
            _original with { Components = parts.SetItem(2, parts[2] with { BytesHex = "00" }) },
            _original with { Destination = "another" },
            _original with { MaxBytes = 519 },
        ];

        foreach (KeyFamily attempt in attempts)
        {
            Reject(attempt);
        }

        KeyFamilyRegistry.Default.Find("cev1").ShouldBeSameAs(_original);
        Reject(_original with { Tag = "cdrv1" });
        KeyFamily state = KeyFamilyRegistry.Default.Find("cdrv1").ShouldNotBeNull();
        state.Destination.ShouldBe("Dapr.State.Key");
        state.MaxBytes.ShouldBe(79);
        state.Components.ToArray().ShouldBe([parts[0], parts[2]]);
        KeyFamily freshState = state with { Tag = "cdrv2" };
        KeyFamilyRegistry.Default.Register(freshState).Find("cdrv2").ShouldBeSameAs(freshState);
        Reject(freshState with { Components = parts, MaxBytes = 4096 });
        Reject(freshState with { MaxBytes = 78 });
        Reject(freshState with { Components = [parts[0], parts[2] with { Output = new string('0', 52) }] });
        _original.MaxBytes.ShouldBe(4096);
        _original.Destination.ShouldBe("EventStore.Command.IdempotencyKey");
    }

    /// <summary>Exercises malformed schemas and every missing or incorrect vector on a fresh tag.</summary>
    [Fact]
    public void FreshTagRequiresEachPositionToMatchItsCanonicalBytesAndOutput()
    {
        KeyFamily fresh = _original with { Tag = "freshv1" };
        var parts = fresh.Components;
        for (int i = 0; i < parts.Length; i++)
        {
            KeyComponent part = parts[i];
            Reject(fresh with { Components = parts.SetItem(i, part with { Example = "" }) });
            Reject(fresh with { Components = parts.SetItem(i, part with { BytesHex = "" }) });
            Reject(fresh with { Components = parts.SetItem(i, part with { BytesHex = "00" + part.BytesHex }) });
            Reject(fresh with { Components = parts.SetItem(i, part with { Output = "" }) });
            Reject(fresh with { Components = parts.SetItem(i, part with { Output = "0" + part.Output }) });
            Reject(fresh with { Components = parts.SetItem(i, part with { Codec = (KeyCodec)99 }) });
        }

        Reject(fresh with { Components = default });
        Reject(fresh with { Components = parts.RemoveAt(2) });
        Reject(fresh with { Components = [parts[1], parts[0], parts[2], parts[3]] });
        Reject(fresh with { Components = parts.SetItem(3, parts[3] with { Codec = KeyCodec.IssuedAscii }) });
        Reject(fresh with { Destination = " " });
        Reject(fresh with { MaxBytes = 0 });
        Reject(fresh with { MaxBytes = 100 });
        KeyFamilyRegistry registry = KeyFamilyRegistry.Default.Register(fresh);
        registry.Find(fresh.Tag).ShouldBeSameAs(fresh);
        KeyFamilyRegistry.Default.Find(fresh.Tag).ShouldBeNull();
        Should.Throw<ArgumentException>(() => registry.Register(fresh));
    }

    /// <summary>Rejects invalid tag syntax without echoing the supplied name.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("secret-tag")]
    [InlineData("badutagv1")]
    [InlineData("unversioned")]
    [InlineData("cev0")]
    [InlineData("cev1\n")]
    public void MalformedTagsAreRefused(string tag) => Reject(_original with { Tag = tag });

    private static void Reject(KeyFamily family)
    {
        ArgumentException error = Should.Throw<ArgumentException>(() => KeyFamilyRegistry.Default.Register(family));
        error.Message.ShouldBe("Invalid or duplicate key family. Check schema and vectors and allocate a fresh tag.");
    }
}
