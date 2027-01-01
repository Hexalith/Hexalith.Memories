// <copyright file="TenantMetricsRealBackendIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Tenants;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging.Abstractions;

using NFalkorDB;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Real-backend regression coverage verifying <see cref="TenantMetricsService"/> against live
/// FalkorDB and Redis Stack containers (never mocked <see cref="IDatabase"/> calls).
/// </summary>
[Collection("GraphSearch")]
[Trait("Category", "Integration")]
public sealed class TenantMetricsRealBackendIntegrationTests
{
    private readonly CompositeSearchFixture _fixture;

    /// <summary>Initializes a new instance of the <see cref="TenantMetricsRealBackendIntegrationTests"/> class.</summary>
    /// <param name="fixture">Composite real FalkorDB and Redis Stack container fixture.</param>
    public TenantMetricsRealBackendIntegrationTests(CompositeSearchFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task GetIndexSizesAsync_OnRealFalkorDb_DeletedAndMissingGraphsReportMissingWithoutRecreatingKey()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string deletedTenant = $"metrics-del-{Guid.NewGuid():N}";
        string survivingTenant = $"metrics-surv-{Guid.NewGuid():N}";
        string neverCreatedTenant = $"metrics-never-{Guid.NewGuid():N}";

        IDatabase falkorDb = _fixture.FalkorDbConnection.GetDatabase();
        FalkorDB falkor = new(falkorDb);

        try
        {
            await falkor.SelectGraph(deletedTenant).QueryAsync("CREATE (:Item {owner: 'deleted'}), (:Item {owner: 'deleted'})");
            await falkor.SelectGraph(survivingTenant).QueryAsync("CREATE (:Item {owner: 'surviving'}), (:Item {owner: 'surviving'}), (:Item {owner: 'surviving'})");

            TenantMetricsService metrics = new(
                _fixture.RedisConnection,
                _fixture.FalkorDbConnection,
                NullLogger<TenantMetricsService>.Instance);

            (TenantIndexSizes beforeSizes, TenantIndexStatus beforeStatus) = await metrics.GetIndexSizesAsync(deletedTenant, ct);
            beforeStatus.Graph.ShouldBe(IndexHealth.Ready);
            beforeSizes.GraphNodeCount.ShouldBe(2L);

            await falkorDb.ExecuteAsync("GRAPH.DELETE", deletedTenant).WaitAsync(ct);

            for (int i = 0; i < 5; i++)
            {
                (TenantIndexSizes delSizes, TenantIndexStatus delStatus) = await metrics.GetIndexSizesAsync(deletedTenant, ct);
                delSizes.GraphNodeCount.ShouldBeNull();
                delStatus.Graph.ShouldBe(IndexHealth.Missing);

                (TenantIndexSizes neverSizes, TenantIndexStatus neverStatus) = await metrics.GetIndexSizesAsync(neverCreatedTenant, ct);
                neverSizes.GraphNodeCount.ShouldBeNull();
                neverStatus.Graph.ShouldBe(IndexHealth.Missing);
            }

            (TenantIndexSizes Sizes, TenantIndexStatus Status)[] parallelResults = await Task.WhenAll(
                Enumerable.Range(0, 5).Select(_ => metrics.GetIndexSizesAsync(deletedTenant, ct)));
            foreach ((TenantIndexSizes sizes, TenantIndexStatus status) in parallelResults)
            {
                sizes.GraphNodeCount.ShouldBeNull();
                status.Graph.ShouldBe(IndexHealth.Missing);
            }

            RedisResult graphsResult = await falkorDb.ExecuteAsync("GRAPH.LIST").WaitAsync(ct);
            string[] graphs = ((RedisResult[])graphsResult!).Select(graph => graph.ToString()).ToArray();
            graphs.ShouldNotContain(deletedTenant);
            graphs.ShouldNotContain(neverCreatedTenant);
            graphs.ShouldContain(survivingTenant);

            ((long)await falkorDb.ExecuteAsync("EXISTS", deletedTenant).WaitAsync(ct)).ShouldBe(0L);
            (await falkorDb.KeyExistsAsync(deletedTenant).WaitAsync(ct)).ShouldBeFalse();
            ((long)await falkorDb.ExecuteAsync("EXISTS", neverCreatedTenant).WaitAsync(ct)).ShouldBe(0L);
            ((long)await falkorDb.ExecuteAsync("EXISTS", survivingTenant).WaitAsync(ct)).ShouldBe(1L);

            (TenantIndexSizes survSizes, TenantIndexStatus survStatus) = await metrics.GetIndexSizesAsync(survivingTenant, ct);
            survStatus.Graph.ShouldBe(IndexHealth.Ready);
            survSizes.GraphNodeCount.ShouldBe(3L);
        }
        finally
        {
            await DeleteGraphIfExistsAsync(falkorDb, deletedTenant, ct);
            await DeleteGraphIfExistsAsync(falkorDb, survivingTenant, ct);
            await DeleteGraphIfExistsAsync(falkorDb, neverCreatedTenant, ct);
        }
    }

    private static async Task DeleteGraphIfExistsAsync(IDatabase falkorDb, string graphName, CancellationToken ct)
    {
        if (await falkorDb.KeyExistsAsync(graphName).WaitAsync(ct).ConfigureAwait(false))
        {
            await falkorDb.ExecuteAsync("GRAPH.DELETE", graphName).WaitAsync(ct).ConfigureAwait(false);
        }
    }
}
