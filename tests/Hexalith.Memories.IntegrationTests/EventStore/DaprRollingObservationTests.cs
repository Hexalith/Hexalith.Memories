// <copyright file="DaprRollingObservationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.EventStore;

using System.Text.Json;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.IntegrationTests.Fixtures;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

/// <summary>Reads rolling counters from a reopened observation store backed by real Dapr and Redis.</summary>
[Collection("DaprStateSidecar")]
[Trait("Category", "Integration")]
[Trait("Category", "LiveSidecar")]
[Trait("Tier", "2")]
public sealed class DaprRollingObservationTests(DaprStateSidecarFixture fixture)
{
    [Fact]
    public async Task RollingCounts_PersistIndependentlyAndDoNotInventLegacyOrFutureOccurrences()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        const string aggregate = "Claims";
        const string eventType = "ClaimSubmitted";
        const string attributedPrefix = "acme/claims";
        const string quietPrefix = "acme/archived";
        string tenant = $"roll-a-{Guid.NewGuid():N}"[..28];
        string foreignTenant = $"roll-b-{Guid.NewGuid():N}"[..28];
        string tenantKey = $"{tenant}:eventstore:observed:{aggregate}";
        string foreignKey = $"{foreignTenant}:eventstore:observed:{aggregate}";
        DateTimeOffset now = DateTimeOffset.UnixEpoch.AddDays(20_000).AddSeconds(30);
        FakeTimeProvider clock = new(now);
        DaprObservedEventTypeStore writer = CreateStore(clock);

        await fixture.DaprClient.SaveStateAsync(fixture.StateStoreName, tenantKey,
            new Dictionary<string, object>
            {
                [eventType] = new { Count = 32, LastSeenAtUnixMs = now.AddMinutes(-5).ToUnixTimeMilliseconds() },
            }, cancellationToken: token);

        await writer.RecordRoutedObservationAsync(tenant, aggregate, eventType, now.AddMinutes(-90), quietPrefix, token);
        await writer.RecordRoutedObservationAsync(tenant, aggregate, eventType, now.AddSeconds(-10), attributedPrefix, token);
        await writer.RecordRoutedObservationAsync(tenant, aggregate, eventType, now, attributedPrefix, token);
        await writer.RecordRoutedObservationAsync(foreignTenant, aggregate, eventType, now, attributedPrefix, token);
        await writer.RecordRoutedObservationAsync(tenant, aggregate, eventType, now.AddSeconds(1), attributedPrefix, token);
        await writer.RecordRoutedObservationAsync(tenant, aggregate, eventType, now.AddHours(-25), attributedPrefix, token);

        Dictionary<string, DaprObservedEventTypeStore.ObservationCounter> persisted = await ReadStateAsync(tenantKey);
        persisted[eventType].Count.ShouldBe(35L);
        persisted[eventType].LastSeenAtUnixMs.ShouldBe(now.ToUnixTimeMilliseconds());
        persisted[eventType].SourcePrefixes![attributedPrefix].MinuteBuckets!.Values.ShouldBe([2L]);
        persisted[eventType].SourcePrefixes![quietPrefix].MinuteBuckets!.Values.ShouldBe([1L]);
        persisted[eventType].LegacyUnattributed!.MinuteBuckets.ShouldBeNull();

        DaprObservedEventTypeStore reopened = CreateStore(clock);
        RoutedObservationSnapshot recent = await reopened.GetRoutedObservationSnapshotAsync(tenant, TimeSpan.FromHours(1), token);
        recent.TenantObservations.Single().Count.ShouldBe(2L);
        recent.RoutedObservations.Single(row => row.MatchedSourcePrefix == attributedPrefix).Observation.Count.ShouldBe(2L);
        recent.RoutedObservations.Single(row => row.IsLegacyUnattributed).Observation.Count.ShouldBe(0L);
        recent.RoutedObservations.ShouldNotContain(row => row.MatchedSourcePrefix == quietPrefix);

        RoutedObservationSnapshot full = await reopened.GetRoutedObservationSnapshotAsync(tenant, TimeSpan.FromHours(24), token);
        full.TenantObservations.Single().Count.ShouldBe(3L);
        full.RoutedObservations.Single(row => row.MatchedSourcePrefix == quietPrefix).Observation.Count.ShouldBe(1L);
        IReadOnlyList<ObservedEventType> foreign = await reopened.GetAllObservedTypesAsync(foreignTenant, TimeSpan.FromHours(24), token);
        foreign.Single().Count.ShouldBe(1L);

        clock.Advance(TimeSpan.FromHours(24));
        ObservedEventType boundary = (await reopened.GetAllObservedTypesAsync(tenant, TimeSpan.FromHours(24), token)).Single();
        boundary.Count.ShouldBe(0L);
        boundary.LastSeenAt.ShouldBe(now);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        (await reopened.GetAllObservedTypesAsync(tenant, TimeSpan.FromHours(24), token)).ShouldBeEmpty();

        string foreignBefore = JsonSerializer.Serialize(await ReadStateAsync(foreignKey));
        await reopened.DeleteAllTenantDataAsync(tenant, token);
        (await ReadStateAsync(tenantKey)).ShouldBeNull();
        JsonSerializer.Serialize(await ReadStateAsync(foreignKey)).ShouldBe(foreignBefore);

        Task<Dictionary<string, DaprObservedEventTypeStore.ObservationCounter>> ReadStateAsync(string key)
            => fixture.DaprClient.GetStateAsync<Dictionary<string, DaprObservedEventTypeStore.ObservationCounter>>(
                fixture.StateStoreName, key, cancellationToken: token);
    }

    private DaprObservedEventTypeStore CreateStore(TimeProvider clock)
        => new(fixture.DaprClient, Options.Create(new EventStoreStateStoreOptions { StateStoreName = fixture.StateStoreName }),
            clock, NullLogger<DaprObservedEventTypeStore>.Instance);
}
