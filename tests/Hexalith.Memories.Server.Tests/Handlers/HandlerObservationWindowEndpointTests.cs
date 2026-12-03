// <copyright file="HandlerObservationWindowEndpointTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Handlers;

using System.Net;
using System.Net.Http.Json;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Endpoints;
using Hexalith.Memories.Server.Handlers;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

[Collection(TelemetryTestCollection.Name)]
public sealed class HandlerObservationWindowEndpointTests
{
    [Fact]
    public async Task HandlerEndpoints_UseExactTenantWindowsAndRefuseUnregisteredTenantBeforeReading()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        IRoutedObservedEventTypeStore store = Substitute.For<IRoutedObservedEventTypeStore>();
        store.GetRoutedObservationSnapshotAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string tenantId = call.ArgAt<string>(0);
                TimeSpan window = call.ArgAt<TimeSpan>(1);
                IReadOnlyList<ObservedEventType> observations = window >= TimeSpan.FromHours(8)
                    ? [new ObservedEventType("Claims", "ClaimSubmittedV2", tenantId == "short" ? 9 : 2, now.AddHours(-8))]
                    : [];
                return Task.FromResult(new RoutedObservationSnapshot(observations,
                    [.. observations.Select(observation => new RoutedObservedEventType(observation, $"{tenantId}/claims"))]));
            });

        using DaprClient daprClient = Substitute.For<DaprClient>();
        foreach (string tenantId in new[] { "short", "ordinary" })
        {
            StoredTenantRegistryEntry entry = PersistenceModelMapper.ToStored(new TenantRegistryEntry(
                new TenantInfo(tenantId, tenantId, TenantStatus.Active, now), WorkflowInstanceId: null));
            daprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                    Arg.Any<string>(), $"tenant-registry-{tenantId}", Arg.Any<ConsistencyMode?>(),
                    Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<StoredTenantRegistryEntry?>(entry));
        }

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EventStoreIntegration:Routing:Topic"] = "events",
            ["EventStoreIntegration:Routing:SourceToTenantMap:short/claims"] = "short",
            ["EventStoreIntegration:Routing:SourceToTenantMap:ordinary/claims"] = "ordinary",
            ["EventStoreIntegration:Routing:ObservationWindowHoursByTenant:short"] = "4",
            ["EventStoreIntegration:Routing:ObservationWindowHoursByTenant:unregistered"] = "2",
        });
        builder.Services.AddOptions<TenantEventRoutingOptions>()
            .Bind(builder.Configuration.GetSection("EventStoreIntegration:Routing"));
        builder.Services.AddSingleton<TimeProvider>(new FakeTimeProvider(now));
        builder.Services.AddSingleton(daprClient);
        builder.Services.AddSingleton<IObservedEventTypeStore>(store);
        builder.Services.AddSingleton<IProjectionBindingProvider, DefaultProjectionBindingProvider>();
        builder.Services.AddSingleton<ProcessLifetimeClock>();
        builder.Services.AddSingleton<TenantRegistryService>();
        builder.Services.AddSingleton<TenantStatusGuard>();
        builder.Services.AddSingleton<HandlerRegistryService>();
        builder.Services.AddSingleton<HandlerMismatchDetector>();
        // These diagnostics share the route registration but are not exercised by this test.
        builder.Services.AddSingleton<TelemetrySummaryService>(_ => throw new InvalidOperationException());
        builder.Services.AddSingleton<TenantIsolationVerifier>(_ => throw new InvalidOperationException());

        await using WebApplication app = builder.Build();
        app.MapTenantDiagnosticsEndpoints();
        await app.StartAsync(token);
        using HttpClient client = app.GetTestClient();

        HandlerRegistrationSnapshot? snapshot = await client.GetFromJsonAsync<HandlerRegistrationSnapshot>(
            MemoriesRoutes.Handlers, MemoriesJsonContext.Options, token);
        snapshot.ShouldNotBeNull();
        snapshot.Handlers.Single(handler => handler.TenantId == "short").EventsProcessedCount.ShouldBe(0L);
        snapshot.Handlers.Single(handler => handler.TenantId == "ordinary").EventsProcessedCount.ShouldBe(2L);

        HandlerMismatchReport? shortTenant = await client.GetFromJsonAsync<HandlerMismatchReport>(
            MemoriesRoutes.TenantHandlerMismatchesPath("short"), MemoriesJsonContext.Options, token);
        shortTenant.ShouldNotBeNull();
        shortTenant.WindowHours.ShouldBe(4);
        shortTenant.Mismatches.Single().Category.ShouldBe(HandlerMismatchCategory.StaleHandler);

        HandlerMismatchReport? defaultTenant = await client.GetFromJsonAsync<HandlerMismatchReport>(
            MemoriesRoutes.TenantHandlerMismatchesPath("ordinary"), MemoriesJsonContext.Options, token);
        defaultTenant.ShouldNotBeNull();
        defaultTenant.WindowHours.ShouldBe(24);
        defaultTenant.Summary.ObservationsChecked.ShouldBe(1);
        defaultTenant.Mismatches.ShouldNotContain(item => item.Category == HandlerMismatchCategory.StaleHandler);

        using HttpResponseMessage denied = await client.GetAsync(
            MemoriesRoutes.TenantHandlerMismatchesPath("unregistered"), token);
        denied.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _ = await store.DidNotReceive().GetRoutedObservationSnapshotAsync("unregistered", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        _ = await store.Received(2).GetRoutedObservationSnapshotAsync("short", TimeSpan.FromHours(4), Arg.Any<CancellationToken>());
        _ = await store.Received(2).GetRoutedObservationSnapshotAsync("ordinary", TimeSpan.FromHours(24), Arg.Any<CancellationToken>());
    }
}
