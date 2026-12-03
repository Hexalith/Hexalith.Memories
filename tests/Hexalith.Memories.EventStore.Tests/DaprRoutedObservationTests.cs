// <copyright file="DaprRoutedObservationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests;

using Dapr.Client;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

/// <summary>Verifies the route breakdown of the existing Dapr aggregate observation state.</summary>
public sealed class DaprRoutedObservationTests
{
    private const string Tenant = "acme";
    private const string Aggregate = "Claims";
    private const string EventType = "ClaimSubmitted";
    private const string ObservationsKey = "acme:eventstore:observed:Claims";
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000);

    [Fact]
    public async Task LegacyAndRoutedCountersAreSeparateAndUseTheirOwnWindow()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        FakeTimeProvider clock = new(Now);
        FakeDaprStateStore state = new(clock);
        using DaprClient client = state.CreateClient();
        DaprObservedEventTypeStore store = CreateStore(client, clock);
        state.Seed(ObservationsKey, new Dictionary<string, DaprObservedEventTypeStore.ObservationCounter>
        {
            [EventType] = new(7, Now.AddHours(-8).ToUnixTimeMilliseconds()),
        });

        await store.RecordRoutedObservationAsync(Tenant, Aggregate, EventType, Now.AddHours(-7), "/corporate", token);
        await store.RecordRoutedObservationAsync(Tenant, Aggregate, EventType, Now, "/Corporate/HR", token);
        await store.RecordRoutedObservationAsync(Tenant, Aggregate, EventType, Now.AddMinutes(-5), "/corporate/hr", token);

        RoutedObservationSnapshot recent = await store.GetRoutedObservationSnapshotAsync(Tenant, TimeSpan.FromHours(4), token);
        recent.TenantObservations.Single().Count.ShouldBe(10);
        recent.RoutedObservations.ShouldBe([new(new(Aggregate, EventType, 2, Now), "/Corporate/HR")]);

        RoutedObservationSnapshot larger = await store.GetRoutedObservationSnapshotAsync(Tenant, TimeSpan.FromHours(24), token);
        larger.RoutedObservations.ShouldBe(
        [
            new(new(Aggregate, EventType, 1, Now.AddHours(-7)), "/corporate"),
            new(new(Aggregate, EventType, 2, Now), "/Corporate/HR"),
            new RoutedObservedEventType(new(Aggregate, EventType, 7, Now.AddHours(-8)), null) { IsLegacyUnattributed = true },
        ], ignoreOrder: true);
    }

    [Fact]
    public async Task PrefixCapacityRetainsTenantTotalAndReportsFreshUnknownUntilExpiredSlotsOpen()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        FakeTimeProvider clock = new(Now);
        FakeDaprStateStore state = new(clock);
        using DaprClient client = state.CreateClient();
        DaprObservedEventTypeStore store = CreateStore(client, clock);
        long old = Now.AddHours(-30).ToUnixTimeMilliseconds();
        int cap = DaprObservedEventTypeStore.SourcePrefixCardinalityCap;
        state.Seed(ObservationsKey, new Dictionary<string, DaprObservedEventTypeStore.ObservationCounter>
        {
            [EventType] = new(cap, old)
            {
                SourcePrefixes = Enumerable.Range(0, cap).ToDictionary(i => "/old/" + i, _ => new SourcePrefixObservationCounter(1, old)),
            },
        });

        await store.RecordRoutedObservationAsync(Tenant, Aggregate, EventType, Now, "/fresh", token);
        RoutedObservationSnapshot full = await store.GetRoutedObservationSnapshotAsync(Tenant, TimeSpan.FromHours(24), token);
        full.TenantObservations.Single().Count.ShouldBe(cap + 1);
        full.RoutedObservations.ShouldBe([new(new(Aggregate, EventType, 1, Now), null)]);
        state.TryGet(ObservationsKey, out Dictionary<string, DaprObservedEventTypeStore.ObservationCounter>? saved).ShouldBeTrue();
        saved![EventType].SourcePrefixes!.Count.ShouldBe(cap);

        clock.Advance(TimeSpan.FromHours(20));
        await store.RecordRoutedObservationAsync(Tenant, Aggregate, EventType, clock.GetUtcNow(), "/fresh", token);
        RoutedObservationSnapshot pruned = await store.GetRoutedObservationSnapshotAsync(Tenant, TimeSpan.FromHours(24), token);
        pruned.TenantObservations.Single().Count.ShouldBe(cap + 2);
        pruned.RoutedObservations.ShouldBe(
        [
            new(new(Aggregate, EventType, 1, clock.GetUtcNow()), "/fresh"),
            new(new(Aggregate, EventType, 1, Now), null),
        ], ignoreOrder: true);
        state.TryGet(ObservationsKey, out saved).ShouldBeTrue();
        saved![EventType].SourcePrefixes!.Keys.ShouldBe(["/fresh"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiscoveryCoverageIsIncompleteWhenARecordedAggregateIsExcluded(bool loseDiscoveryIndex)
    {
        const string discoveryKey = "acme:eventstore:observed-aggregates";
        CancellationToken token = TestContext.Current.CancellationToken;
        FakeTimeProvider clock = new(Now);
        FakeDaprStateStore state = new(clock);
        using DaprClient client = state.CreateClient();
        DaprObservedEventTypeStore store = CreateStore(client, clock);
        state.Seed<List<string>>(discoveryKey,
        [
            Aggregate,
            .. Enumerable.Range(1, (int)DaprObservedEventTypeStore.AggregatesIndexCardinalityCap - 1).Select(i => "Known" + i),
        ]);
        await store.RecordRoutedObservationAsync(Tenant, Aggregate, EventType, Now, "/busy", token);
        await store.RecordRoutedObservationAsync(Tenant, "Overflow", EventType, Now, "/otherwise-stale", token);
        state.ContainsKey("acme:eventstore:observed:Overflow").ShouldBeTrue();
        if (loseDiscoveryIndex)
        {
            await client.DeleteStateAsync(FakeDaprStateStore.StoreName, discoveryKey, cancellationToken: token);
        }

        RoutedObservationSnapshot snapshot = await store.GetRoutedObservationSnapshotAsync(Tenant, TimeSpan.FromHours(24), token);

        snapshot.IsDiscoveryComplete.ShouldBeFalse();
        if (loseDiscoveryIndex)
        {
            snapshot.RoutedObservations.ShouldBeEmpty();
        }
        else
        {
            snapshot.RoutedObservations.ShouldBe([new(new(Aggregate, EventType, 1, Now), "/busy")]);
        }
    }

    [Fact]
    public async Task HotEventTypeDoesNotRetainExpiredPrefixMetadataForQuietType()
    {
        const string hot = "ClaimApproved";
        CancellationToken token = TestContext.Current.CancellationToken;
        FakeTimeProvider clock = new(Now);
        FakeDaprStateStore state = new(clock);
        using DaprClient client = state.CreateClient();
        DaprObservedEventTypeStore store = CreateStore(client, clock);
        await store.RecordRoutedObservationAsync(Tenant, Aggregate, EventType, Now, "/quiet", token);
        clock.Advance(TimeSpan.FromHours(25));
        await store.RecordRoutedObservationAsync(Tenant, Aggregate, hot, clock.GetUtcNow(), "/busy", token);
        state.TryGet(ObservationsKey, out Dictionary<string, DaprObservedEventTypeStore.ObservationCounter>? saved).ShouldBeTrue();
        saved![EventType].SourcePrefixes.ShouldNotBeNull().Keys.ShouldBe(["/quiet"]);
        clock.Advance(TimeSpan.FromHours(24));

        await store.RecordRoutedObservationAsync(Tenant, Aggregate, hot, clock.GetUtcNow(), "/busy", token);

        state.TryGet(ObservationsKey, out saved).ShouldBeTrue();
        saved![EventType].SourcePrefixes.ShouldNotBeNull().ShouldBeEmpty();
        saved[EventType].Count.ShouldBe(1);
        saved[EventType].LastSeenAtUnixMs.ShouldBe(Now.ToUnixTimeMilliseconds());
        saved[hot].SourcePrefixes.ShouldNotBeNull().Keys.ShouldBe(["/busy"]);
    }

    private static DaprObservedEventTypeStore CreateStore(DaprClient client, TimeProvider clock)
        => new(client, Options.Create(new EventStoreStateStoreOptions { StateStoreName = FakeDaprStateStore.StoreName }),
            clock, NullLogger<DaprObservedEventTypeStore>.Instance);
}
