// <copyright file="CloudEventKeyBuilderTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests.Keys;

using System.Runtime.CompilerServices;
using System.Text;

using Dapr.Client;

using Hexalith.Memories.EventStore.Keys;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

/// <summary>Byte-exact AD-4 composition and rejection before any coordination state is touched.</summary>
public sealed class CloudEventKeyBuilderTests
{
    private const string Tenant = "a0123456789abcdefghj";
    private const string Case = "01ARZ3NDEKTSV4RRFFQ69G5FAV";

    /// <summary>Checks the entire command key and Dapr owner against separately computed bytes.</summary>
    [Fact]
    public async Task KeyAndOwnerMatchIndependentAsciiVectors()
    {
        FakeDaprStateStore fake = new();
        var builder = new CloudEventKeyBuilder(Reservation(fake.CreateClient()));
        var result = await builder.BuildAsync(Tenant, Case, "/", "Event:u#42", CancellationToken.None);
        result.Refusal.ShouldBe(KeyRefusal.None);
        Encoding.ASCII.GetBytes(result.Key.ShouldNotBeNull()).ShouldBe(
            "cev1ua0123456789abcdefghju01ARZ3NDEKTSV4RRFFQ69G5FAVu1a9411r1c6vnts9kbddkfw6knq2xwj98zsnvadk469szamt2xm7ru000a8nv6avkm79tj6d1j"u8.ToArray());
        fake.TryGet("cdrv1ua0123456789abcdefghju1a9411r1c6vnts9kbddkfw6knq2xwj98zsnvadk469szamt2xm7r", out string? owner).ShouldBeTrue();
        Encoding.ASCII.GetBytes(owner.ShouldNotBeNull()).ShouldBe("source\0/"u8.ToArray());

        (await builder.BuildAsync(Tenant, Case, "//host/A", "!", CancellationToken.None)).Key
            .ShouldBe($"cev1u{Tenant}u{Case}u04k43xyh3yywf9gd7fb2wa5pvymnyb6x3bnw48p1w9r3sj67bdzju000144");
    }

    /// <summary>Checks complete rendering including the tag, delimiters and reversible length.</summary>
    [Fact]
    public async Task MaximumInputFitsExactlyAndSmallerDestinationRefusesBeforeReservation()
    {
        string source = "/" + new string('A', 2047);
        string id = new('~', 256);
        DaprClient client = new FakeDaprStateStore().CreateClient();
        KeyFamilyRegistry registry = KeyFamilyRegistry.Default
            .Register(KeyFamily.CloudEvent with { Tag = "abv1", MaxBytes = 519 })
            .Register(KeyFamily.CloudEvent with { Tag = "cdv1", MaxBytes = 520 });
        var builder = CreateBuilder(Reservation(client), registry, null);
        (await builder.BuildAsync(Tenant, Case, source, id, default, "abv1"))
            .ShouldBe(((string?)null, KeyRefusal.DestinationOverflow));
        client.ReceivedCalls().ShouldBeEmpty();
        string key = (await builder.BuildAsync(Tenant, Case, source, id, default)).Key.ShouldNotBeNull();
        Encoding.UTF8.GetByteCount(key).ShouldBe(520);
        (await builder.BuildAsync(Tenant, Case, source, id, default, "cdv1")).Key.ShouldBe("cdv1" + key[4..]);
        string[] fields = key.Split('u');
        fields.Length.ShouldBe(5);
        fields[3].Length.ShouldBe(52);
        fields[4].ShouldStartWith("0100");
        Crockford.Decode(fields[4]).ShouldBe(Encoding.ASCII.GetBytes(id));
    }

    /// <summary>Rejects invalid issued IDs, visible ASCII violations and unregistered families before I/O.</summary>
    [Fact]
    public async Task BadIdentifiersAndUnknownTagsCannotReachStateOrDiagnostics()
    {
        DaprClient client = new FakeDaprStateStore().CreateClient();
        var builder = new CloudEventKeyBuilder(Reservation(client));
        foreach (string? tenant in new[] { null, "memories-platform", "legacy-secret", Tenant.ToUpperInvariant(), Tenant + "x" })
        {
            (await builder.BuildAsync(tenant, Case, "/", "!", default)).ShouldBe(((string?)null, KeyRefusal.InvalidTenant));
        }

        foreach (string? caseId in new[] { null, Case.ToLowerInvariant(), "8" + Case[1..], Case + "x" })
        {
            (await builder.BuildAsync(Tenant, caseId, "/", "!", default)).ShouldBe(((string?)null, KeyRefusal.InvalidCase));
        }

        foreach (string? id in new[] { null, "", "secret id", "é", "x\n", "\u007f", new string('a', 257) })
        {
            (await builder.BuildAsync(Tenant, Case, "/", id, default)).ShouldBe(((string?)null, KeyRefusal.InvalidId));
        }

        (await builder.BuildAsync(Tenant, Case, "/" + new string('a', 2048), "!", default))
            .ShouldBe(((string?)null, KeyRefusal.InvalidSource));
        foreach (string tag in new[] { "spv1", "rvv1", "nlvv1", "sav1", "gpv1" })
        {
            (await builder.BuildAsync(Tenant, Case, "/", "!", default, tag)).ShouldBe(((string?)null, KeyRefusal.UnknownFamily));
        }

        (await builder.BuildAsync(Tenant, Case, "/", "!", default, "cdrv1"))
            .ShouldBe(((string?)null, KeyRefusal.UnknownFamily));
        (await builder.BuildAsync(Tenant, Case, "/", "!", default, "secretv1"))
            .ShouldBe(((string?)null, KeyRefusal.UnknownFamily));
        client.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Exercises malformed references, escapes and scheme or host case.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/secret value")]
    [InlineData("https://example.com/é")]
    [InlineData("HTTP://host")]
    [InlineData("//Example.com:443/a")]
    [InlineData("https://User@Example.com/")]
    [InlineData("http://[2001:DB8::1]")]
    [InlineData("http://[:::1]")]
    [InlineData("http://[abcd]")]
    [InlineData("http://[::1%25eth0]")]
    [InlineData("//foo@@bar")]
    [InlineData("//host:abc")]
    [InlineData("//host\\path")]
    [InlineData("//%2x/")]
    [InlineData("a#frag#frag")]
    [InlineData("1:relative")]
    [InlineData(":")]
    [InlineData("/[bad]")]
    [InlineData("/%")]
    [InlineData("/%A")]
    [InlineData("/?x=%g0")]
    [InlineData("/#a\n")]
    public async Task BadSourceCannotReachState(string? source)
    {
        DaprClient client = new FakeDaprStateStore().CreateClient();
        var builder = new CloudEventKeyBuilder(Reservation(client));
        (await builder.BuildAsync(Tenant, Case, source, "!", default)).ShouldBe(((string?)null, KeyRefusal.InvalidSource));
        client.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Checks that each admitted spelling has its own key and exact persisted owner.</summary>
    [Fact]
    public async Task CanonicalReferencesAndVisibleIdsAreNeverRewritten()
    {
        FakeDaprStateStore fake = new();
        var builder = new CloudEventKeyBuilder(Reservation(fake.CreateClient()));
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string source in new[]
        {
            "https://host/A%2f", "https://host/A%2F", "https://host/a%2f", "https://host/A/",
            "https://host:443/A/", "https://host/./A/", "https://UsEr:P@host:99999/A/?Q?#F",
            "//[2001:db8::1]:80", "//[v1.a:b]/", "../A:b", "urn:Example:Value", "#A", "?B", "file:///X",
        })
        {
            foreach (string id in new[] { "id", "Id", "!\"#u~" })
            {
                string key = (await builder.BuildAsync(Tenant, Case, source, id, default)).Key.ShouldNotBeNull();
                keys.Add(key).ShouldBeTrue();
                fake.TryGet($"cdrv1u{Tenant}u{key.Split('u')[3]}", out string? owner).ShouldBeTrue();
                owner.ShouldBe("source\0" + source);
            }
        }
    }

    /// <summary>Restricts the private collision and test destination seam to the test assembly.</summary>
    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    internal static extern CloudEventKeyBuilder CreateBuilder(
        DaprDigestReservation reservation, KeyFamilyRegistry registry, string? testDigest);

    private static DaprDigestReservation Reservation(DaprClient client)
        => new(client, Options.Create(new EventStoreStateStoreOptions()));
}
