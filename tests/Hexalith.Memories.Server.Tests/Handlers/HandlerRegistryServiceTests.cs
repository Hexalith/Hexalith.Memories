// <copyright file="HandlerRegistryServiceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Handlers;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Handlers;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

public sealed class HandlerRegistryServiceTests
{
    [Fact]
    public async Task EmptyTopic_ShouldReturnDisabledStatus_WithNoHandlers()
    {
        TenantEventRoutingOptions routing = new()
        {
            PubSubName = "pubsub",
            Topic = string.Empty,
        };

        IObservedEventTypeStore store = Substitute.For<IObservedEventTypeStore>();
        HandlerRegistryService service = BuildService(routing, store, daprClient: null);

        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(CancellationToken.None);

        snapshot.SubscriptionStatus.ShouldBe(HandlerSubscriptionStatus.Disabled);
        snapshot.Handlers.ShouldBeEmpty();
    }

    [Fact]
    public async Task EmptySourceToTenantMap_WithTopic_ShouldReturnUnknownStatus()
    {
        TenantEventRoutingOptions routing = new()
        {
            PubSubName = "pubsub",
            Topic = "events",
        };

        IObservedEventTypeStore store = Substitute.For<IObservedEventTypeStore>();
        HandlerRegistryService service = BuildService(routing, store, daprClient: null);

        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(CancellationToken.None);

        snapshot.SubscriptionStatus.ShouldBe(HandlerSubscriptionStatus.Unknown);
        snapshot.Handlers.ShouldBeEmpty();
    }

    [Fact]
    public async Task ActiveTenantWithEvents_ShouldAggregateEventsProcessedCount()
    {
        TenantEventRoutingOptions routing = new()
        {
            PubSubName = "pubsub",
            Topic = "events",
            SourceToTenantMap = { { "acme.events", "acme" } },
        };

        DateTimeOffset now = DateTimeOffset.UtcNow;
        IRoutedObservedEventTypeStore store = Substitute.For<IRoutedObservedEventTypeStore>();
        ObservedEventType[] observations =
        [
            new("Claims", "ClaimSubmittedV2", Count: 3, now.AddMinutes(-5)),
            new("Claims", "ClaimApprovedV2", Count: 2, now.AddMinutes(-10)),
        ];
        store.GetRoutedObservationSnapshotAsync("acme", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new RoutedObservationSnapshot(observations, [.. observations.Select(o => new RoutedObservedEventType(o, "acme.events"))]));

        DaprClient daprClient = BuildDaprClientReturningTenant(
            "acme",
            new TenantRegistryEntry(new TenantInfo("acme", "Acme", TenantStatus.Active, now), WorkflowInstanceId: null));

        HandlerRegistryService service = BuildService(routing, store, daprClient);

        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(CancellationToken.None);

        snapshot.SubscriptionStatus.ShouldBe(HandlerSubscriptionStatus.Active);
        snapshot.Handlers.Count.ShouldBe(1);
        snapshot.Handlers[0].EventsProcessedCount.ShouldBe(5L);
        snapshot.Handlers[0].ObservedEventTypes.Count.ShouldBe(2);
        snapshot.Handlers[0].Error.ShouldBeNull();
        snapshot.Handlers[0].EventTypePatterns.ShouldContain("Claims");
    }

    [Fact]
    public async Task RecentObservationWithoutCount_StillSignalsSubscriptionTraffic()
    {
        DateTimeOffset now = DateTimeOffset.UnixEpoch.AddDays(20_000);
        TenantEventRoutingOptions routing = new()
        {
            Topic = "events",
            SourceToTenantMap = { { "acme.events", "acme" } },
        };
        IRoutedObservedEventTypeStore store = Substitute.For<IRoutedObservedEventTypeStore>();
        ObservedEventType observation = new("Claims", "ClaimSubmitted", Count: 0, now);
        store.GetRoutedObservationSnapshotAsync("acme", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new RoutedObservationSnapshot([observation], [new(observation, "acme.events")]));
        using DaprClient daprClient = BuildDaprClientReturningTenant("acme",
            new TenantRegistryEntry(new TenantInfo("acme", "Acme", TenantStatus.Active, now), WorkflowInstanceId: null));
        HandlerRegistryService service = BuildService(routing, store, daprClient, new FakeTimeProvider(now));

        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(TestContext.Current.CancellationToken);

        snapshot.SubscriptionStatus.ShouldBe(HandlerSubscriptionStatus.Active);
        snapshot.Handlers.Single().EventsProcessedCount.ShouldBe(0L);
        snapshot.Handlers.Single().LastEventAt.ShouldBe(now.ToString("O"));
    }

    [Fact]
    public async Task ObservationStoreThrows_ShouldReturnPartialSnapshotWithErrorRow_NotFiveHundred()
    {
        TenantEventRoutingOptions routing = new()
        {
            PubSubName = "pubsub",
            Topic = "events",
            SourceToTenantMap = { { "acme.events", "acme" } },
        };

        IObservedEventTypeStore store = Substitute.For<IObservedEventTypeStore>();
        store.GetAllObservedTypesAsync("acme", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Throws(new StackExchange.Redis.RedisConnectionException(
                StackExchange.Redis.ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "boom"));

        DaprClient daprClient = BuildDaprClientReturningTenant(
            "acme",
            new TenantRegistryEntry(new TenantInfo("acme", "Acme", TenantStatus.Active, DateTimeOffset.UtcNow), null));

        HandlerRegistryService service = BuildService(routing, store, daprClient);

        // Contract: Redis failure for ONE tenant must NOT throw; returns a sentinel error row.
        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(CancellationToken.None);

        snapshot.Handlers.Count.ShouldBe(1);
        snapshot.Handlers[0].Error.ShouldBe("OBSERVATION_READ_FAILED");
        snapshot.Handlers[0].EventsProcessedCount.ShouldBe(0L);
        snapshot.Handlers[0].ObservedEventTypes.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeletingTenant_ShouldNotAppearInHandlers()
    {
        TenantEventRoutingOptions routing = new()
        {
            PubSubName = "pubsub",
            Topic = "events",
            SourceToTenantMap = { { "acme.events", "acme" } },
        };

        IObservedEventTypeStore store = Substitute.For<IObservedEventTypeStore>();
        DaprClient daprClient = BuildDaprClientReturningTenant(
            "acme",
            new TenantRegistryEntry(new TenantInfo("acme", "Acme", TenantStatus.Deleting, DateTimeOffset.UtcNow), null));

        HandlerRegistryService service = BuildService(routing, store, daprClient);
        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(CancellationToken.None);

        snapshot.Handlers.ShouldBeEmpty();
    }

    [Fact]
    public async Task MultiplePrefixesSameTenant_ShouldReadOnceAndSeparateCountsByMatchedPrefix()
    {
        TenantEventRoutingOptions routing = new()
        {
            PubSubName = "pubsub",
            Topic = "events",
            SourceToTenantMap =
            {
                { "acme.claims", "acme" },
                { "acme.policies", "acme" },
            },
        };

        DateTimeOffset now = DateTimeOffset.UtcNow;
        IRoutedObservedEventTypeStore store = Substitute.For<IRoutedObservedEventTypeStore>();
        store.GetRoutedObservationSnapshotAsync("acme", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new RoutedObservationSnapshot(
                [new("Claims", "ClaimSubmittedV2", 12, now)],
                [
                    new(new("Claims", "ClaimSubmittedV2", 3, now.AddMinutes(-2)), "ACME.CLAIMS"),
                    new(new("Claims", "ClaimSubmittedV2", 2, now.AddMinutes(-1)), "acme.policies"),
                    new(new("Claims", "ClaimSubmittedV2", 7, now), null),
                ]));

        DaprClient daprClient = BuildDaprClientReturningTenant(
            "acme",
            new TenantRegistryEntry(new TenantInfo("acme", "Acme", TenantStatus.Active, now), null));

        HandlerRegistryService service = BuildService(routing, store, daprClient);
        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(CancellationToken.None);

        snapshot.Handlers.Count.ShouldBe(2);
        snapshot.Handlers.All(h => h.TenantId == "acme").ShouldBeTrue();
        HandlerRegistration claims = snapshot.Handlers.Single(handler => handler.SourcePrefix == "acme.claims");
        claims.EventsProcessedCount.ShouldBe(3);
        claims.LastEventAt.ShouldBe(now.AddMinutes(-2).ToString("O"));
        HandlerRegistration policies = snapshot.Handlers.Single(handler => handler.SourcePrefix == "acme.policies");
        policies.EventsProcessedCount.ShouldBe(2);
        policies.LastEventAt.ShouldBe(now.AddMinutes(-1).ToString("O"));
        _ = await store.Received(1).GetRoutedObservationSnapshotAsync("acme", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LegacyStoreSignalsSubscriptionTrafficWithoutCreditingAHandler()
    {
        TenantEventRoutingOptions routing = new()
        {
            Topic = "events",
            SourceToTenantMap = { { "acme.claims", "acme" } },
        };
        DateTimeOffset now = DateTimeOffset.UtcNow;
        IObservedEventTypeStore store = Substitute.For<IObservedEventTypeStore>();
        store.GetAllObservedTypesAsync("acme", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ObservedEventType>>([new("Claims", "ClaimSubmittedV2", 3, now)]));
        using DaprClient daprClient = BuildDaprClientReturningTenant(
            "acme", new TenantRegistryEntry(new TenantInfo("acme", "Acme", TenantStatus.Active, now), null));
        FakeTimeProvider clock = new(now);
        HandlerRegistryService service = BuildService(routing, store, daprClient, clock);

        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(TestContext.Current.CancellationToken);

        snapshot.SubscriptionStatus.ShouldBe(HandlerSubscriptionStatus.Active);
        HandlerRegistration handler = snapshot.Handlers.Single();
        handler.EventsProcessedCount.ShouldBe(0);
        handler.LastEventAt.ShouldBeNull();
        handler.ObservedEventTypes.ShouldBeEmpty();
    }

    [Fact]
    public async Task AfterStartupGrace_NewScopedInstance_ShouldNotResetSubscriptionStatusToUnknown()
    {
        TenantEventRoutingOptions routing = new()
        {
            PubSubName = "pubsub",
            Topic = "events",
            SourceToTenantMap = { { "acme.events", "acme" } },
        };

        FakeTimeProvider timeProvider = new(DateTimeOffset.Parse("2026-04-25T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        ProcessLifetimeClock processLifetimeClock = new(timeProvider);

        IObservedEventTypeStore store = Substitute.For<IObservedEventTypeStore>();
        store.GetAllObservedTypesAsync("acme", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ObservedEventType>>(Array.Empty<ObservedEventType>()));

        DaprClient daprClient = BuildDaprClientReturningTenant(
            "acme",
            new TenantRegistryEntry(new TenantInfo("acme", "Acme", TenantStatus.Active, timeProvider.GetUtcNow()), null));

        timeProvider.Advance(HandlerRegistryService.StartupGraceWindow + TimeSpan.FromSeconds(1));

        HandlerRegistryService service = BuildService(routing, store, daprClient, timeProvider, processLifetimeClock);
        HandlerRegistrationSnapshot snapshot = await service.GetSnapshotAsync(CancellationToken.None);

        snapshot.SubscriptionStatus.ShouldBe(HandlerSubscriptionStatus.Active);
    }

    private static HandlerRegistryService BuildService(
        TenantEventRoutingOptions routing,
        IObservedEventTypeStore store,
        DaprClient? daprClient,
        TimeProvider? timeProvider = null,
        ProcessLifetimeClock? processLifetimeClock = null)
    {
        IOptionsMonitor<TenantEventRoutingOptions> monitor = Substitute.For<IOptionsMonitor<TenantEventRoutingOptions>>();
        monitor.CurrentValue.Returns(routing);

        DaprClient clientForTenant = daprClient ?? Substitute.For<DaprClient>();
        TenantRegistryService tenantRegistry = new(clientForTenant, NullLogger<TenantRegistryService>.Instance);
        TimeProvider effectiveTimeProvider = timeProvider ?? TimeProvider.System;
        ProcessLifetimeClock effectiveProcessLifetimeClock = processLifetimeClock ?? new ProcessLifetimeClock(effectiveTimeProvider);

        return new HandlerRegistryService(
            monitor,
            store,
            tenantRegistry,
            effectiveTimeProvider,
            effectiveProcessLifetimeClock,
            NullLogger<HandlerRegistryService>.Instance);
    }

    private static DaprClient BuildDaprClientReturningTenant(string tenantId, TenantRegistryEntry? entry)
    {
        DaprClient client = Substitute.For<DaprClient>();
        StoredTenantRegistryEntry? storedEntry = entry is null ? null : PersistenceModelMapper.ToStored(entry);
        client
            .GetStateAsync<StoredTenantRegistryEntry?>(
                Arg.Any<string>(),
                Arg.Is<string>(s => s!.Contains(tenantId, StringComparison.Ordinal)),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(storedEntry));
        return client;
    }
}
