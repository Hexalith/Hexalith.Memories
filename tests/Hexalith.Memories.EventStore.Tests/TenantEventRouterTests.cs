// <copyright file="TenantEventRouterTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests;

using System.Collections.Concurrent;
using System.Linq;
using System.Text.Json;

using Hexalith.Memories.EventStore;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

public sealed class TenantEventRouterTests
{
    private static readonly JsonElement EmptyData = JsonDocument.Parse("{}").RootElement;

    private static TenantEventRouter BuildRouter(
        TenantEventRoutingOptions options,
        ITenantStatusAccessor statusAccessor,
        ICaseCreationService caseCreationService,
        IAggregateCaseMappingStore? caseMapStore = null)
    {
        IOptionsMonitor<TenantEventRoutingOptions> optionsMonitor = Substitute.For<IOptionsMonitor<TenantEventRoutingOptions>>();
        optionsMonitor.CurrentValue.Returns(options);
        return new TenantEventRouter(
            optionsMonitor,
            statusAccessor,
            caseCreationService,
            caseMapStore ?? new InMemoryAggregateCaseMappingStore());
    }

    private static CloudEventEnvelope Envelope(string source, string type)
        => new("evt-1", source, type, Subject: "agg-1", Time: null, DataContentType: null, Data: EmptyData);

    [Fact]
    public async Task ResolveAsync_UnknownSource_ReturnsUnknownSource()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        ICaseCreationService cases = Substitute.For<ICaseCreationService>();

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/nowhere", "a.b.c"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.UnknownSource);
        resolution.TenantId.ShouldBeNull();
    }

    [Fact]
    public async Task ResolveAsync_SourcePrefixMatch_IsCaseInsensitive()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/enterprise/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync("hr-tenant", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("case-1");

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/ENTERPRISE/HR/payroll", "a.b.c"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        resolution.Route!.TenantId.ShouldBe("hr-tenant");
        resolution.Route.MatchedSourcePrefix.ShouldBe("/enterprise/hr");
    }

    [Fact]
    public async Task ResolveAsync_CuratedSearchIndexEvent_AcceptsWithoutCaseCreation()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["hexalith"] = "control-index";
        options.SourceToTenantMap["hexalith-tenants"] = "tenants-index";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("tenants-index", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);
        statusAccessor.GetStatusAsync("control-index", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        ICaseCreationService cases = Substitute.For<ICaseCreationService>();

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("HEXALITH-TENANTS/instance", "SearchIndexEntryChanged"), CancellationToken.None);
        TenantEventRouteResolution control = await router
            .ResolveAsync(Envelope("hexalith-projects/instance", "SearchIndexEntryChanged"), CancellationToken.None);

        // Curated events resolve to the index tenant with no case, and must NOT auto-create a case.
        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        resolution.Route!.TenantId.ShouldBe("tenants-index");
        resolution.Route!.CaseId.ShouldBe(string.Empty);
        resolution.Route.MatchedSourcePrefix.ShouldBe("hexalith-tenants");
        control.Route.ShouldNotBeNull().TenantId.ShouldBe("control-index");
        control.Route.CaseId.ShouldBe(string.Empty);
        control.Route.MatchedSourcePrefix.ShouldBe("hexalith");
        await cases.DidNotReceive().CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveAsync_CuratedSearchIndexEvent_DoesNotConsultCaseMapCache()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["hexalith-tenants"] = "tenants-index";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("tenants-index", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        IAggregateCaseMappingStore caseMapStore = Substitute.For<IAggregateCaseMappingStore>();

        TenantEventRouter router = BuildRouter(options, statusAccessor, Substitute.For<ICaseCreationService>(), caseMapStore);
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("hexalith-tenants", "SearchIndexEntryRemoved"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        resolution.Route!.CaseId.ShouldBe(string.Empty);
        await caseMapStore.DidNotReceive().GetCaseIdAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveAsync_TwoHexalithModulePrefixes_RouteToConfiguredTenants()
    {
        TenantEventRoutingOptions options = new() { Topic = "memories-events" };
        options.SourceToTenantMap["hexalith/tenants"] = "tenant-events";
        options.SourceToTenantMap["hexalith/parties"] = "party-events";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("tenant-events", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);
        statusAccessor.GetStatusAsync("party-events", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => $"{callInfo.ArgAt<string>(0)}:{callInfo.ArgAt<string>(1)}");

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);

        TenantEventRouteResolution tenants = await router
            .ResolveAsync(Envelope("hexalith/tenants/events", "Hexalith.Tenants.TenantCreatedV1"), CancellationToken.None);
        TenantEventRouteResolution parties = await router
            .ResolveAsync(Envelope("hexalith/parties/events", "Hexalith.Parties.PartyRegisteredV1"), CancellationToken.None);

        tenants.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        tenants.Route!.TenantId.ShouldBe("tenant-events");
        tenants.Route.AggregateType.ShouldBe("Tenants");
        tenants.Route.CaseId.ShouldBe("tenant-events:events:Tenants");

        parties.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        parties.Route!.TenantId.ShouldBe("party-events");
        parties.Route.AggregateType.ShouldBe("Parties");
        parties.Route.CaseId.ShouldBe("party-events:events:Parties");
    }

    [Fact]
    public async Task ResolveAsync_LongestPrefixWins()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/enterprise"] = "enterprise-tenant";
        options.SourceToTenantMap["/enterprise/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync("hr-tenant", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("case-1");

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/enterprise/hr/payroll", "a.b.c"), CancellationToken.None);

        resolution.Route!.TenantId.ShouldBe("hr-tenant");
        resolution.Route.MatchedSourcePrefix.ShouldBe("/enterprise/hr");
    }

    [Fact]
    public async Task ResolveAsync_CachedCaseDoesNotReuseAnotherMatchedPrefix()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/enterprise"] = "shared-tenant";
        options.SourceToTenantMap["/enterprise/hr"] = "shared-tenant";
        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("shared-tenant", Arg.Any<CancellationToken>()).Returns(EventStoreTenantStatus.Active);
        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync("shared-tenant", Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("case-1");
        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);

        TenantEventRouteResolution first = await router.ResolveAsync(Envelope("/enterprise/finance", "a.Claims.Updated"), CancellationToken.None);
        TenantEventRouteResolution second = await router.ResolveAsync(Envelope("/ENTERPRISE/HR/payroll", "a.Claims.Updated"), CancellationToken.None);

        first.Route.ShouldNotBeNull().MatchedSourcePrefix.ShouldBe("/enterprise");
        second.Route.ShouldNotBeNull().MatchedSourcePrefix.ShouldBe("/enterprise/hr");
        second.Route.CaseId.ShouldBe(first.Route.CaseId);
        await cases.Received(1).CreateCaseAsync("shared-tenant", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveAsync_TenantNotFound_ReturnsTenantNotFound()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/ghost"] = "ghost-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("ghost-tenant", Arg.Any<CancellationToken>())
            .Returns((EventStoreTenantStatus?)null);

        TenantEventRouter router = BuildRouter(options, statusAccessor, Substitute.For<ICaseCreationService>());
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/ghost", "a.b.c"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.TenantNotFound);
        resolution.TenantId.ShouldBe("ghost-tenant");
    }

    [Fact]
    public async Task ResolveAsync_ProvisioningTenant_ReturnsRetryableOutcome()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Provisioning);

        TenantEventRouter router = BuildRouter(options, statusAccessor, Substitute.For<ICaseCreationService>());
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/hr", "a.b.c"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.TenantProvisioning);
    }

    [Fact]
    public async Task ResolveAsync_DeletingTenant_ReturnsTenantDeleting()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Deleting);

        TenantEventRouter router = BuildRouter(options, statusAccessor, Substitute.For<ICaseCreationService>());
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/hr", "a.b.c"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.TenantDeleting);
    }

    [Fact]
    public async Task ResolveAsync_UnavailableTenant_ReturnsTenantDeletingForRetryAtControllerBoundary()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Unavailable);

        TenantEventRouter router = BuildRouter(options, statusAccessor, Substitute.For<ICaseCreationService>());
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/hr", "a.b.c"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.TenantDeleting);
        resolution.TenantId.ShouldBe("hr-tenant");
    }

    [Fact]
    public async Task ResolveAsync_AutoCreateDisabled_MissingCase_ReturnsAutoCreateDisabled()
    {
        TenantEventRoutingOptions options = new() { Topic = "t", AutoCreateCases = false };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        ICaseCreationService cases = Substitute.For<ICaseCreationService>();

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);
        TenantEventRouteResolution resolution = await router
            .ResolveAsync(Envelope("/hr", "a.b.c"), CancellationToken.None);

        resolution.Status.ShouldBe(TenantEventRouteResolutionStatus.AutoCreateDisabled);
        await cases.DidNotReceive().CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveAsync_CaseCapExceeded_ReturnsInvariantFailure()
    {
        TenantEventRoutingOptions options = new()
        {
            Topic = "t",
            AutoCreateCases = true,
            MaxAutoCreatedCasesPerTenant = 1,
        };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync("hr-tenant", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => "case-" + callInfo.ArgAt<string>(1));

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);

        TenantEventRouteResolution first = await router
            .ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);
        first.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);

        TenantEventRouteResolution second = await router
            .ResolveAsync(Envelope("/hr", "a.Orders.X"), CancellationToken.None);
        second.Status.ShouldBe(TenantEventRouteResolutionStatus.CaseCapExceeded);
    }

    [Fact]
    public async Task ResolveAsync_ConcurrentFirstEvents_ResolveSameCase()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        int createCount = 0;
        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref createCount);
                return Task.FromResult("case-alpha");
            });

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);

        Task<TenantEventRouteResolution>[] tasks = Enumerable.Range(0, 16)
            .Select(_ => router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None))
            .ToArray();

        TenantEventRouteResolution[] results = await Task.WhenAll(tasks);

        results.ShouldAllBe(r => r.Status == TenantEventRouteResolutionStatus.Accepted);
        results.Select(r => r.Route!.CaseId).Distinct().Count().ShouldBe(1);
        createCount.ShouldBe(1);
    }

    [Fact]
    public async Task ResolveAsync_PersistedCaseMap_ReusesExistingCaseAcrossRouterInstances()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        int createCount = 0;
        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref createCount);
                return Task.FromResult("case-shared");
            });

        InMemoryAggregateCaseMappingStore sharedStore = new();
        TenantEventRouter firstRouter = BuildRouter(options, statusAccessor, cases, sharedStore);
        TenantEventRouter secondRouter = BuildRouter(options, statusAccessor, cases, sharedStore);

        TenantEventRouteResolution first = await firstRouter.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);
        TenantEventRouteResolution second = await secondRouter.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);

        first.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        second.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        second.Route!.CaseId.ShouldBe(first.Route!.CaseId);
        createCount.ShouldBe(1);
    }

    [Fact]
    public async Task ResolveAsync_CachedCaseRouteRemovedFromStore_ShouldNotReturnDeletedCase()
    {
        TenantEventRoutingOptions options = new() { Topic = "t", AutoCreateCases = false };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        InMemoryAggregateCaseMappingStore sharedStore = new();
        _ = await sharedStore.TryStoreCaseIdAsync("hr-tenant", "Claims", "case-deleted", CancellationToken.None);
        TenantEventRouter router = BuildRouter(options, statusAccessor, Substitute.For<ICaseCreationService>(), sharedStore);

        TenantEventRouteResolution first = await router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);
        long deleted = await sharedStore.DeleteCaseMappingsAsync("hr-tenant", "case-deleted", CancellationToken.None);
        TenantEventRouteResolution second = await router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);

        first.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        first.Route!.CaseId.ShouldBe("case-deleted");
        deleted.ShouldBe(1);
        second.Status.ShouldBe(TenantEventRouteResolutionStatus.AutoCreateDisabled);
    }

    [Fact]
    public async Task InvalidateCaseRoutes_ShouldRemoveOnlyRoutesForDeletedCase()
    {
        TenantEventRoutingOptions options = new() { Topic = "t", AutoCreateCases = false };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        InMemoryAggregateCaseMappingStore sharedStore = new();
        _ = await sharedStore.TryStoreCaseIdAsync("hr-tenant", "Claims", "case-deleted", CancellationToken.None);
        _ = await sharedStore.TryStoreCaseIdAsync("hr-tenant", "Orders", "case-kept", CancellationToken.None);
        TenantEventRouter router = BuildRouter(options, statusAccessor, Substitute.For<ICaseCreationService>(), sharedStore);

        _ = await router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);
        _ = await router.ResolveAsync(Envelope("/hr", "a.Orders.X"), CancellationToken.None);
        router.InvalidateCaseRoutes("hr-tenant", "case-deleted");
        _ = await sharedStore.DeleteCaseMappingsAsync("hr-tenant", "case-deleted", CancellationToken.None);

        TenantEventRouteResolution deleted = await router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);
        TenantEventRouteResolution kept = await router.ResolveAsync(Envelope("/hr", "a.Orders.X"), CancellationToken.None);

        deleted.Status.ShouldBe(TenantEventRouteResolutionStatus.AutoCreateDisabled);
        kept.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        kept.Route!.CaseId.ShouldBe("case-kept");
    }

    [Fact]
    public async Task ResolveAsync_CaseCreationFailure_EvictsReservation_SoRetrySucceeds()
    {
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        int attempt = 0;
        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                attempt++;
                return attempt == 1
                    ? Task.FromException<string>(new InvalidOperationException("transient"))
                    : Task.FromResult("case-1");
            });

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases);

        await Should.ThrowAsync<InvalidOperationException>(
            () => router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None));

        TenantEventRouteResolution retry = await router
            .ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None);

        retry.Status.ShouldBe(TenantEventRouteResolutionStatus.Accepted);
        retry.Route!.CaseId.ShouldBe("case-1");
    }

    [Fact]
    public async Task ResolveAsync_WhenTryStoreFailsWithoutPersistedWinner_ThrowsAndDoesNotCache()
    {
        // review patch #8: lost write / CAS exhaustion must not cache an unpersisted case id.
        TenantEventRoutingOptions options = new() { Topic = "t" };
        options.SourceToTenantMap["/hr"] = "hr-tenant";

        ITenantStatusAccessor statusAccessor = Substitute.For<ITenantStatusAccessor>();
        statusAccessor.GetStatusAsync("hr-tenant", Arg.Any<CancellationToken>())
            .Returns(EventStoreTenantStatus.Active);

        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("case-orphan");

        IAggregateCaseMappingStore store = Substitute.For<IAggregateCaseMappingStore>();
        store.TryAcquireCreationLockAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(true);
        store.GetCaseIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);
        store.GetAggregateCountAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(0L);
        store.TryStoreCaseIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        TenantEventRouter router = BuildRouter(options, statusAccessor, cases, store);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None));
        ex.Message.ShouldContain("Failed to persist");

        // Second resolve must attempt creation again (no stale cache of case-orphan).
        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => router.ResolveAsync(Envelope("/hr", "a.Claims.X"), CancellationToken.None));
        await cases.Received(2).CreateCaseAsync("hr-tenant", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private sealed class InMemoryAggregateCaseMappingStore : IAggregateCaseMappingStore
    {
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> _maps = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, byte> _locks = new(StringComparer.Ordinal);

        public Task<string?> GetCaseIdAsync(string tenantId, string aggregateType, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            return Task.FromResult(
                _maps.TryGetValue(tenantId, out ConcurrentDictionary<string, string>? map)
                    && map.TryGetValue(aggregateType, out string? caseId)
                    ? caseId
                    : null);
        }

        public Task<long> GetAggregateCountAsync(string tenantId, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            long count = _maps.TryGetValue(tenantId, out ConcurrentDictionary<string, string>? map) ? map.Count : 0;
            return Task.FromResult(count);
        }

        public Task<bool> TryAcquireCreationLockAsync(string tenantId, string aggregateType, TimeSpan leaseTtl, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            _ = leaseTtl;
            return Task.FromResult(_locks.TryAdd($"{tenantId}:{aggregateType}", 0));
        }

        public Task ReleaseCreationLockAsync(string tenantId, string aggregateType, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            _ = _locks.TryRemove($"{tenantId}:{aggregateType}", out _);
            return Task.CompletedTask;
        }

        public Task<bool> TryStoreCaseIdAsync(string tenantId, string aggregateType, string caseId, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            ConcurrentDictionary<string, string> map = _maps.GetOrAdd(
                tenantId,
                static _ => new ConcurrentDictionary<string, string>(StringComparer.Ordinal));
            return Task.FromResult(map.TryAdd(aggregateType, caseId));
        }

        public Task<long> DeleteCaseMappingsAsync(string tenantId, string caseId, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            if (!_maps.TryGetValue(tenantId, out ConcurrentDictionary<string, string>? map))
            {
                return Task.FromResult(0L);
            }

            long deleted = 0;
            foreach (KeyValuePair<string, string> route in map)
            {
                if (string.Equals(route.Value, caseId, StringComparison.Ordinal)
                    && map.TryRemove(route.Key, out _))
                {
                    deleted++;
                }
            }

            return Task.FromResult(deleted);
        }

        public Task DeleteAllTenantDataAsync(string tenantId, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            _ = _maps.TryRemove(tenantId, out _);
            foreach (string key in _locks.Keys.Where(k => k.StartsWith(tenantId + ":", StringComparison.Ordinal)).ToArray())
            {
                _ = _locks.TryRemove(key, out _);
            }

            return Task.CompletedTask;
        }
    }
}
