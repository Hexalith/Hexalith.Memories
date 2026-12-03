// <copyright file="DaprCaseCreationLeaseTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.EventStore;

using System.Diagnostics;
using System.Text.Json;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.IntegrationTests.Fixtures;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

/// <summary>Proves late release cannot delete a recreated lock in the real Dapr Redis store.</summary>
[Collection("DaprStateSidecar")]
[Trait("Category", "Integration")]
[Trait("Category", "LiveSidecar")]
[Trait("Tier", "2")]
public sealed class DaprCaseCreationLeaseTests(DaprStateSidecarFixture fixture)
{
    [Fact]
    public async Task LateRelease_PreservesReplacementAndForeignLeasesUntilExpiry()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        const string aggregate = "Claims";
        string tenant = $"lease-a-{Guid.NewGuid():N}"[..28];
        string independent = $"lease-b-{Guid.NewGuid():N}"[..28];
        TimeSpan lease = TimeSpan.FromSeconds(3);
        TimeSpan foreignLease = TimeSpan.FromSeconds(30);
        DaprAggregateCaseMappingStore original = CreateStore();
        DaprAggregateCaseMappingStore replacement = CreateStore();
        DaprAggregateCaseMappingStore competitor = CreateStore();

        (await original.TryAcquireCreationLockAsync(tenant, aggregate, lease, token)).ShouldBeTrue();
        (await competitor.TryAcquireCreationLockAsync(independent, aggregate, foreignLease, token)).ShouldBeTrue();
        await original.ReleaseCreationLockAsync(tenant, aggregate, token);
        (await replacement.TryAcquireCreationLockAsync(tenant, aggregate, lease, token)).ShouldBeFalse();

        await AcquireAfterExpiryAsync(replacement);
        await original.ReleaseCreationLockAsync(tenant, aggregate, token);
        await original.ReleaseCreationLockAsync(independent, aggregate, token);

        (await ReadLockAsync(tenant)).ShouldBe("locked");
        (await ReadLockAsync(independent)).ShouldBe("locked");
        (await competitor.TryAcquireCreationLockAsync(tenant, aggregate, lease, token)).ShouldBeFalse();
        (await replacement.TryAcquireCreationLockAsync(independent, aggregate, foreignLease, token)).ShouldBeFalse();

        await AcquireAfterExpiryAsync(competitor);
        (await ReadLockAsync(tenant)).ShouldBe("locked");
        (await ReadLockAsync(independent)).ShouldBe("locked");

        async Task AcquireAfterExpiryAsync(DaprAggregateCaseMappingStore store)
        {
            long start = Stopwatch.GetTimestamp();
            while (!await store.TryAcquireCreationLockAsync(tenant, aggregate, lease, token))
            {
                Stopwatch.GetElapsedTime(start).ShouldBeLessThan(TimeSpan.FromSeconds(10));
                await Task.Delay(TimeSpan.FromMilliseconds(50), token);
            }
        }

        Task<string?> ReadLockAsync(string tenantId) => fixture.DaprClient.GetStateAsync<string?>(
            fixture.StateStoreName, $"{tenantId}:eventstore:aggregate-case-lock:{aggregate}", cancellationToken: token);
    }

    [Fact]
    public async Task FreshRouter_UsesDurableMappingAndWaitsForNaturalExpiryAfterDeletion()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        const string aggregate = "Claims";
        string tenant = $"route-a-{Guid.NewGuid():N}"[..28];
        string independent = $"route-b-{Guid.NewGuid():N}"[..28];
        TimeSpan lease = TimeSpan.FromSeconds(4);
        DaprAggregateCaseMappingStore publisher = CreateStore();
        DaprAggregateCaseMappingStore routing = CreateStore();
        IOptionsMonitor<TenantEventRoutingOptions> options = Substitute.For<IOptionsMonitor<TenantEventRoutingOptions>>();
        options.CurrentValue.Returns(new TenantEventRoutingOptions
        {
            Topic = "events",
            SourceToTenantMap = { { "/claims", tenant } },
        });
        ITenantStatusAccessor status = Substitute.For<ITenantStatusAccessor>();
        status.GetStatusAsync(tenant, Arg.Any<CancellationToken>()).Returns(EventStoreTenantStatus.Active);
        ICaseCreationService cases = Substitute.For<ICaseCreationService>();
        cases.CreateCaseAsync(tenant, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("case-second");
        CloudEventEnvelope envelope = new("event", "/claims", "Company.Claims.ClaimSubmitted",
            Subject: "claim", Time: null, DataContentType: null, Data: JsonSerializer.SerializeToElement(new { }));
        TenantEventRouter router = new(options, status, cases, routing);

        (await publisher.TryStoreCaseIdAsync(independent, aggregate, "foreign-case", token)).ShouldBeTrue();
        (await publisher.TryAcquireCreationLockAsync(tenant, aggregate, lease, token)).ShouldBeTrue();
        (await publisher.TryStoreCaseIdAsync(tenant, aggregate, "case-first", token)).ShouldBeTrue();
        await publisher.ReleaseCreationLockAsync(tenant, aggregate, token);

        (await router.ResolveAsync(envelope, token)).Route!.CaseId.ShouldBe("case-first");
        _ = await cases.DidNotReceive().CreateCaseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        (await publisher.DeleteCaseMappingsAsync(tenant, "case-first", token)).ShouldBe(1);
        (await routing.GetCaseIdAsync(tenant, aggregate, token)).ShouldBeNull();
        (await routing.TryAcquireCreationLockAsync(tenant, aggregate, lease, token)).ShouldBeFalse();

        (await router.ResolveAsync(envelope, token)).Route!.CaseId.ShouldBe("case-second");
        _ = await cases.Received(1).CreateCaseAsync(tenant, Arg.Any<string>(), Arg.Any<CancellationToken>());
        (await publisher.GetCaseIdAsync(tenant, aggregate, token)).ShouldBe("case-second");
        (await routing.GetCaseIdAsync(independent, aggregate, token)).ShouldBe("foreign-case");
    }

    private DaprAggregateCaseMappingStore CreateStore()
        => new(fixture.DaprClient, Options.Create(new EventStoreStateStoreOptions { StateStoreName = fixture.StateStoreName }));
}
