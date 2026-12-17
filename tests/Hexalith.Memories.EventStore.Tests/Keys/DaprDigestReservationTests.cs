// <copyright file="DaprDigestReservationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests.Keys;

using Dapr;
using Dapr.Client;

using Hexalith.Memories.EventStore.Keys;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;
using NSubstitute.Extensions;

using Shouldly;

/// <summary>First-write races, replay and fail-closed readback through the key builder.</summary>
public sealed class DaprDigestReservationTests
{
    private const string Store = FakeDaprStateStore.StoreName;
    private const string Tenant = "a0123456789abcdefghj";
    private const string Other = "b0123456789abcdefghj";
    private const string Case = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string OtherCase = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
    private const string Owner = "source\0/A";
    private static readonly string _key = $"cdrv1u{Tenant}u{new string('0', 52)}";

    /// <summary>Checks strong reads, create-only writes and tenant scope after a long delay.</summary>
    [Fact]
    public async Task PermanentOwnerSpansCasesButNeverTenants()
    {
        FakeTimeProvider clock = new();
        FakeDaprStateStore fake = new(clock);
        DaprClient client = fake.CreateClient();
        var result = await Builder(client).BuildAsync(Tenant, Case, "/A", "id", default);
        result.Key.ShouldNotBeNull();
        _ = client.Received(1).TrySaveStateAsync(Store, _key, Owner, string.Empty,
            Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite && o.Consistency == ConsistencyMode.Strong),
            null, default);
        _ = client.Received(2).GetStateAndETagAsync<string?>(Store, _key, ConsistencyMode.Strong, null, default);

        clock.Advance(TimeSpan.FromDays(3650));
        CloudEventKeyBuilder reopened = Builder(fake.CreateClient());
        (await reopened.BuildAsync(Tenant, Case, "/A", "id", default)).ShouldBe(result);
        (await reopened.BuildAsync(Tenant, OtherCase, "/A", "id", default)).Key.ShouldNotBeNull().ShouldNotBe(result.Key);
        (await reopened.BuildAsync(Tenant, OtherCase, "/a", "other", default))
            .ShouldBe(((string?)null, KeyRefusal.DigestCollision));
        (await reopened.BuildAsync(Other, Case, "/a", "id", default)).Key.ShouldNotBeNull().ShouldNotBe(result.Key);
        fake.TryGet(_key, out string? persisted).ShouldBeTrue();
        persisted.ShouldBe(Owner);
        fake.TryGet($"cdrv1u{Other}u{new string('0', 52)}", out string? otherOwner).ShouldBeTrue();
        otherOwner.ShouldBe("source\0/a");
    }

    /// <summary>Pauses the first writer until the other has durably claimed the digest.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConcurrentReadersOfAbsentRowCanOnlyAdmitWinningOwner(bool sameSource)
    {
        FakeDaprStateStore fake = new();
        DaprClient delayed = fake.CreateClient();
        DaprClient writer = fake.CreateClient();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = delayed.Configure().TrySaveStateAsync(Store, _key, Arg.Any<string>(), string.Empty,
            Arg.Any<StateOptions>(), null, deadline.Token).Returns(async call =>
            {
                arrived.SetResult();
                await resume.Task.WaitAsync(deadline.Token);
                return await writer.TrySaveStateAsync(Store, _key, call.ArgAt<string>(2), string.Empty,
                    call.ArgAt<StateOptions>(4), cancellationToken: deadline.Token);
            });

        var pending = Builder(delayed).BuildAsync(Tenant, Case, sameSource ? "/A" : "/B", "id", deadline.Token);
        await arrived.Task.WaitAsync(deadline.Token);
        var winner = await Builder(writer).BuildAsync(Tenant, Case, "/A", "id", deadline.Token);
        resume.SetResult();
        var late = await pending;
        winner.Key.ShouldNotBeNull();
        late.ShouldBe(sameSource ? winner : (null, KeyRefusal.DigestCollision));
        fake.TryGet(_key, out string? persisted).ShouldBeTrue();
        persisted.ShouldBe(Owner);
    }

    /// <summary>Models an exception with or without a committed value.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("source\0/A")]
    [InlineData("source\0/a")]
    [InlineData("id\0/A")]
    public async Task AmbiguousWriteRequiresExactClassAndCanonicalValue(string? stored)
    {
        FakeDaprStateStore fake = new();
        DaprClient client = fake.CreateClient();
        _ = client.Configure().TrySaveStateAsync(Store, _key, Owner, string.Empty, Arg.Any<StateOptions>(), null, default)
            .Returns(_ =>
            {
                if (stored is not null)
                {
                    fake.Seed(_key, stored);
                }

                return Task.FromException<bool>(new DaprException("sensitive provider detail " + _key + Owner));
            });

        var result = await Builder(client).BuildAsync(Tenant, Case, "/A", "id", default);
        if (stored == Owner)
        {
            result.Key.ShouldNotBeNull();
            result.Refusal.ShouldBe(KeyRefusal.None);
        }
        else
        {
            result.ShouldBe(((string?)null, stored is null ? KeyRefusal.OwnershipUnconfirmed : KeyRefusal.DigestCollision));
        }

        fake.TryGet(_key, out string? persisted).ShouldBe(stored is not null);
        persisted.ShouldBe(stored);
    }

    /// <summary>Requires a successful retry after an uncommitted write.</summary>
    [Fact]
    public async Task FailedSaveWithoutProofWithholdsKeyUntilRetry()
    {
        FakeDaprStateStore fake = new();
        fake.FailNextSaves(_key, 1);
        CloudEventKeyBuilder builder = Builder(fake.CreateClient());
        (await builder.BuildAsync(Tenant, Case, "/A", "id", default)).ShouldBe(((string?)null, KeyRefusal.OwnershipUnconfirmed));
        fake.ContainsKey(_key).ShouldBeFalse();
        (await builder.BuildAsync(Tenant, Case, "/A", "id", default)).Key.ShouldNotBeNull();
        fake.TryGet(_key, out string? persisted).ShouldBeTrue();
        persisted.ShouldBe(Owner);
    }

    /// <summary>Refuses a key on a failed initial read or failed readback.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProviderReadFailuresNeverExposeStateOrKey(bool failOnReadback)
    {
        FakeDaprStateStore fake = new();
        DaprClient client = fake.CreateClient();
        int reads = 0;
        _ = client.Configure().GetStateAndETagAsync<string?>(Store, _key, ConsistencyMode.Strong, null, default)
            .Returns(_ => failOnReadback && reads++ == 0
                ? (null, string.Empty)
                : throw new DaprException("secret " + _key + Owner));

        (await Builder(client).BuildAsync(Tenant, Case, "/A", "id", default))
            .ShouldBe(((string?)null, KeyRefusal.OwnershipUnconfirmed));
        fake.ContainsKey(_key).ShouldBe(failOnReadback);
    }

    /// <summary>Preserves malformed rows and requires proof of a persisted owner.</summary>
    [Fact]
    public async Task EmptyOrUnverifiableRowsAreNeverOverwritten()
    {
        DaprClient client = new FakeDaprStateStore().CreateClient();
        foreach (var row in new (string?, string)[] { (null, "1"), ("", "1"), (Owner, "") })
        {
            _ = client.Configure().GetStateAndETagAsync<string?>(Store, _key, ConsistencyMode.Strong, null, default)
                .Returns(row);
            (await Builder(client).BuildAsync(Tenant, Case, "/A", "id", default))
                .ShouldBe(((string?)null, KeyRefusal.OwnershipUnconfirmed));
        }

        _ = client.DidNotReceiveWithAnyArgs().TrySaveStateAsync<string>(default!, default!, default!, default!);
    }

    /// <summary>Checks the adapter boundary independently of builder validation.</summary>
    [Fact]
    public async Task InvalidTenantCannotAccessReservationEvenDirectly()
    {
        DaprClient client = new FakeDaprStateStore().CreateClient();
        var reservation = new DaprDigestReservation(client, Options.Create(new EventStoreStateStoreOptions()));
        foreach (string malformed in new[] { new string('0', 51), new string('2', 52), new string('u', 52) })
        {
            (await reservation.ReserveAsync(Tenant, malformed, Owner, default)).ShouldBe(KeyRefusal.InvalidSource);
        }

        (await reservation.ReserveAsync("legacy", new string('0', 52), Owner, default)).ShouldBe(KeyRefusal.InvalidTenant);
        client.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Preserves the reservation through cancellation and permits exact replay.</summary>
    [Fact]
    public async Task CancellationDoesNotReleaseAKeyOrDiscloseProviderDetails()
    {
        FakeDaprStateStore fake = new();
        DaprClient client = fake.CreateClient();
        using var cancellation = new CancellationTokenSource();
        _ = client.Configure().TrySaveStateAsync(Store, _key, Owner, string.Empty, Arg.Any<StateOptions>(), null, cancellation.Token)
            .Returns(_ =>
            {
                fake.Seed(_key, Owner);
                cancellation.Cancel();
                return Task.FromException<bool>(new DaprException("secret " + _key));
            });

        var failure = await Should.ThrowAsync<OperationCanceledException>(
            () => Builder(client).BuildAsync(Tenant, Case, "/A", "id", cancellation.Token));
        failure.ToString().ShouldNotContain(_key);
        (await Builder(fake.CreateClient()).BuildAsync(Tenant, Case, "/A", "id", default)).Key.ShouldNotBeNull();
    }

    private static CloudEventKeyBuilder Builder(DaprClient client)
        => CloudEventKeyBuilderTests.CreateBuilder(
            new DaprDigestReservation(client, Options.Create(new EventStoreStateStoreOptions())),
            KeyFamilyRegistry.Default, new string('0', 52));
}
