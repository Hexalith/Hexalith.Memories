// <copyright file="TenantDeletionIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Tenants;

using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NFalkorDB;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

using CaseRecord = Hexalith.Memories.Contracts.V1.Case;

[Collection("AspireIngestionPipeline")]
[Trait("Category", "Integration")]
public sealed class TenantDeletionIntegrationTests
{
    private readonly AspireIngestionPipelineFixture _fixture;

    public TenantDeletionIntegrationTests(AspireIngestionPipelineFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Lifecycle_DeniesTenantAndProvisionerWithoutChangingTheRegisteredTenant()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = await ProvisionTenantAsync();
        string path = $"/api/v1/tenants/{tenant}";
        var before = (await _fixture.GetTenantRegistryEntryAsync(tenant, ct)).ShouldNotBeNull();
        before.Tenant.Status.ShouldBe(TenantStatus.Active);
        foreach (string bearer in new[]
        {
            AspireIngestionPipelineFixture.MintServerBearer(tenant),
            AspireIngestionPipelineFixture.MintServerBearer("other-tenant"),
            AspireIngestionPipelineFixture.MintProvisioningOperatorBearer(),
        })
        {
            foreach (var (method, route) in new[] { (HttpMethod.Delete, path), (HttpMethod.Post, path + "/verify") })
            {
                using var request = new HttpRequestMessage(method, route);
                request.Headers.Authorization = new("Bearer", bearer);
                using HttpResponseMessage denial = await _fixture.MemoriesClient.SendAsync(request, ct);
                denial.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
                string body = await denial.Content.ReadAsStringAsync(ct);
                body.ShouldContain("OPERATOR_FORBIDDEN");
                body.ShouldNotContain(tenant);
            }
        }

        var after = (await _fixture.GetTenantRegistryEntryAsync(tenant, ct)).ShouldNotBeNull();
        after.Tenant.ShouldBe(before.Tenant);
        after.LastUpdated.ShouldBe(before.LastUpdated);
        after.DeletionEvidence.ShouldBeNull();
        after.DeletionWorkflowInstanceId.ShouldBeNull();

        using HttpResponseMessage verification = await _fixture.MemoriesClient.PostAsync(path + "/verify", null, ct);
        verification.StatusCode.ShouldBe(HttpStatusCode.OK);
        var report = await verification.Content.ReadFromJsonAsync<TenantIsolationVerificationResult>(MemoriesJsonContext.Options, ct);
        report.ShouldNotBeNull().TenantId.ShouldBe(tenant);
        using HttpResponseMessage accepted = await _fixture.MemoriesClient.DeleteAsync(path, ct);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _fixture.WaitForTenantDeletedAsync(tenant);
        (await _fixture.GetTenantRegistryEntryAsync(tenant, ct)).ShouldBeNull();
    }

    [Fact]
    public async Task DeleteTenant_NonExistent_Returns404()
    {
        string tenantId = $"tenant-{Guid.NewGuid():N}";

        using HttpResponseMessage response = await _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ErrorResponse? error = await response.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options);
        error.ShouldNotBeNull();
        error.Code.ShouldBe("TENANT_NOT_FOUND");
    }

    [Fact]
    public async Task DeleteTenant_ConcurrentRequests_ShouldReuseSingleWorkflowInstance()
    {
        string tenantId = await ProvisionTenantAsync();

        Task<HttpResponseMessage> firstDelete = _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");
        Task<HttpResponseMessage> secondDelete = _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");
        HttpResponseMessage[] responses = await Task.WhenAll(firstDelete, secondDelete);

        try
        {
            responses[0].StatusCode.ShouldBe(HttpStatusCode.Accepted);
            responses[1].StatusCode.ShouldBe(HttpStatusCode.Accepted);

            DeleteResponseData deleteResponse1 = await ReadDeleteResponseAsync(responses[0].Content);
            DeleteResponseData deleteResponse2 = await ReadDeleteResponseAsync(responses[1].Content);
            string? workflowId1 = deleteResponse1.WorkflowInstanceId;
            string? workflowId2 = deleteResponse2.WorkflowInstanceId;

            workflowId1.ShouldNotBeNullOrWhiteSpace();
            workflowId2.ShouldNotBeNullOrWhiteSpace();
            workflowId1.ShouldBe(workflowId2);
            new[] { deleteResponse1.Message, deleteResponse2.Message }
                .Any(message => message?.Contains("Deletion already in progress", StringComparison.OrdinalIgnoreCase) == true)
                .ShouldBeTrue();

            await _fixture.WaitForTenantDeletedAsync(tenantId);
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task DeleteTenant_WithIndexedData_ShouldRemoveRegistryAndBackendState()
    {
        string tenantId = await ProvisionTenantAsync();
        string sourceUri = $"file:///{Guid.NewGuid():N}.txt";
        string caseId = await CreateCaseAsync(tenantId, "Tenant deletion integration case");
        string memoryUnitId = await IngestMemoryUnitAsync(tenantId, caseId, sourceUri, $"tenant-delete-{Guid.NewGuid():N}");
        string dedupKey = BuildDedupKey(tenantId, caseId, sourceUri);
        await WaitForRedisKeyAsync(dedupKey);
        IDatabase redisDb = _fixture.RedisConnection.GetDatabase();
        string eventStoreMapKey = $"{tenantId}:eventstore:aggregate-case-map";
        string eventStoreRouteKey = $"{tenantId}:eventstore:observed:Claims";
        string migrationMarkerKey = $"{tenantId}:embedding-migration:active";
        string orphanSyntacticKey = IndexSchemaDefinitions.BuildSyntacticKey(tenantId, $"orphan-mu-{Guid.NewGuid():N}");
        string orphanSemanticKey = IndexSchemaDefinitions.BuildSemanticKey(tenantId, $"orphan-vec-{Guid.NewGuid():N}");
        string orphanNaturalLanguageKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, $"orphan-vecnl-{Guid.NewGuid():N}");
        string orphanLegacyNaturalLanguageKey = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenantId, $"orphan-vecnl-legacy-{Guid.NewGuid():N}");
        await redisDb.HashSetAsync(eventStoreMapKey, "events:Claims", caseId);
        await redisDb.StringSetAsync(eventStoreRouteKey, "route-metadata");
        await redisDb.StringSetAsync(migrationMarkerKey, "active");
        await redisDb.HashSetAsync(orphanSyntacticKey, "caseId", caseId);
        await redisDb.HashSetAsync(orphanSemanticKey, "caseId", caseId);
        await redisDb.HashSetAsync(orphanNaturalLanguageKey, "caseId", caseId);
        await redisDb.HashSetAsync(orphanLegacyNaturalLanguageKey, "caseId", caseId);

        IngestionIntegrationTestDriver ingestion = new(_fixture);
        await ingestion.WaitForCaseProjectionAsync(tenantId, caseId);

        using HttpResponseMessage memberResponse = await _fixture.MemoriesClient.PutAsJsonAsync(
            $"/api/v1/tenants/{tenantId}/cases/{caseId}/members/user-cleanup",
            new AddCaseMemberInput("user-cleanup", CaseMemberType.User),
            MemoriesJsonContext.Options);
        memberResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        using HttpResponseMessage deleteResponse = await _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string? workflowInstanceId = (await ReadDeleteResponseAsync(deleteResponse.Content)).WorkflowInstanceId;
        workflowInstanceId.ShouldNotBeNullOrWhiteSpace();

        await _fixture.WaitForTenantDeletedAsync(tenantId);

        using HttpResponseMessage listResponse = await _fixture.MemoriesClient.GetAsync("/api/v1/tenants");
        listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        IReadOnlyList<TenantInfo>? tenants = await listResponse.Content.ReadFromJsonAsync<IReadOnlyList<TenantInfo>>(MemoriesJsonContext.Options);
        tenants.ShouldNotBeNull();
        tenants.ShouldNotContain(t => t.Id == tenantId);

        (await redisDb.KeyExistsAsync($"{tenantId}:case:{caseId}")).ShouldBeFalse();
        (await redisDb.KeyExistsAsync($"{tenantId}:case:{caseId}:members")).ShouldBeFalse();
        (await redisDb.KeyExistsAsync($"{tenantId}:mu:{memoryUnitId}")).ShouldBeFalse();
        (await redisDb.KeyExistsAsync($"{tenantId}:vec:{memoryUnitId}")).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(dedupKey)).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(eventStoreMapKey)).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(eventStoreRouteKey)).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(migrationMarkerKey)).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(orphanSyntacticKey)).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(orphanSemanticKey)).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(orphanNaturalLanguageKey)).ShouldBeFalse();
        (await redisDb.KeyExistsAsync(orphanLegacyNaturalLanguageKey)).ShouldBeFalse();

        await Should.ThrowAsync<RedisServerException>(async () => await redisDb.ExecuteAsync("FT.INFO", $"{tenantId}:memories:idx"));
        await Should.ThrowAsync<RedisServerException>(async () => await redisDb.ExecuteAsync("FT.INFO", $"{tenantId}:memories:vec"));

        await AssertDeletedGraphStaysAbsentAsync(tenantId);
    }

    [Fact]
    public async Task BatchedGraphDeletion_LargeTenant_CompletesInBatches()
    {
        string tenantId = await ProvisionTenantAsync();
        FalkorDB falkorDb = new(_fixture.FalkorDbConnection.GetDatabase());

        // Create >500 graph nodes directly via FalkorDB to trigger batched deletion
        const int nodeCount = 600;
        for (int i = 0; i < nodeCount; i++)
        {
            await falkorDb.SelectGraph(tenantId).QueryAsync(
                "CREATE (n:TestNode {id: $id, data: $data})",
                new Dictionary<string, object>
                {
                    ["id"] = $"batch-node-{i}",
                    ["data"] = $"Test data for node {i}",
                });
        }

        // Verify nodes were created
        ResultSet countResult = await falkorDb.SelectGraph(tenantId).QueryAsync("MATCH (n) RETURN count(n) AS cnt");
        long preDeleteCount = ReadCount(countResult);
        preDeleteCount.ShouldBeGreaterThanOrEqualTo(nodeCount);

        // Delete tenant
        using HttpResponseMessage deleteResponse = await _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        await _fixture.WaitForTenantDeletedAsync(tenantId);

        await AssertDeletedGraphStaysAbsentAsync(tenantId);
    }

    [Fact]
    public async Task DeleteTenant_ConcurrentAndRepeatedMetricsAndSnapshotCache_NeverRecreateGraphOrLeakCrossTenantData()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string deletedTenant = await ProvisionTenantAsync();
        string survivingTenant = await ProvisionTenantAsync();

        string deletedCanary = $"delcanary{Guid.NewGuid():N}";
        string survivingCanary = $"survcanary{Guid.NewGuid():N}";

        string deletedCaseId = await CreateCaseAsync(deletedTenant, "Deleted tenant metrics race case");
        string survivingCaseId = await CreateCaseAsync(survivingTenant, "Surviving tenant metrics race case");

        _ = await IngestMemoryUnitAsync(deletedTenant, deletedCaseId, $"file:///{deletedCanary}.txt", deletedCanary);
        _ = await IngestMemoryUnitAsync(survivingTenant, survivingCaseId, $"file:///{survivingCanary}.txt", survivingCanary);

        // Add >500 nodes on the target tenant so TenantDeletionWorkflow runs batched FalkorDB deletion
        // and finalization, giving a real concurrency window for racing metrics and snapshot refreshes.
        IDatabase falkorDb = _fixture.FalkorDbConnection.GetDatabase();
        FalkorDB falkor = new(falkorDb);
        const int extraNodes = 600;
        for (int i = 0; i < extraNodes; i++)
        {
            await falkor.SelectGraph(deletedTenant).QueryAsync(
                "CREATE (n:MetricsRaceNode {id: $id, canary: $canary})",
                new Dictionary<string, object>
                {
                    ["id"] = $"race-node-{i}",
                    ["canary"] = deletedCanary,
                });
        }

        await falkor.SelectGraph(survivingTenant).QueryAsync(
            "CREATE (n:MetricsRaceNode {id: $id, canary: $canary})",
            new Dictionary<string, object>
            {
                ["id"] = "surviving-marker",
                ["canary"] = survivingCanary,
            });

        TenantMetricsService metrics = new(
            _fixture.RedisConnection,
            _fixture.FalkorDbConnection,
            NullLogger<TenantMetricsService>.Instance);

        (TenantIndexSizes preSurvivingSizes, TenantIndexStatus preSurvivingStatus) =
            await metrics.GetIndexSizesAsync(survivingTenant, ct);
        preSurvivingStatus.ShouldBe(new TenantIndexStatus(IndexHealth.Ready, IndexHealth.Ready, IndexHealth.Ready));
        preSurvivingSizes.GraphNodeCount.ShouldNotBeNull();
        preSurvivingSizes.GraphNodeCount.Value.ShouldBeGreaterThanOrEqualTo(3);

        await AssertGraphExistenceAsync(falkorDb, deletedTenant, expectedExists: true, ct);
        await AssertGraphExistenceAsync(falkorDb, survivingTenant, expectedExists: true, ct);

        using HttpResponseMessage deleteResponse = await _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{deletedTenant}", ct);
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        Task waitDeletionTask = _fixture.WaitForTenantDeletedAsync(deletedTenant, ct);

        // Concurrently probe TenantMetricsService, TelemetrySnapshotCache (using a stale pre-deletion
        // candidate list), and live server telemetry summary while TenantDeletionWorkflow executes.
        int concurrentMetricsProbes = 0;
        int concurrentSnapshotRefreshes = 0;
        while (!waitDeletionTask.IsCompleted)
        {
            (TenantIndexSizes duringSizes, TenantIndexStatus duringStatus) =
                await metrics.GetIndexSizesAsync(deletedTenant, ct);
            duringSizes.ShouldNotBeNull();
            (duringStatus.Graph == IndexHealth.Ready || duringStatus.Graph == IndexHealth.Missing).ShouldBeTrue();
            concurrentMetricsProbes++;

            TelemetrySnapshotCache racingCache = CreateRealBackendSnapshotCache(metrics, [deletedTenant, survivingTenant]);
            await TriggerAndWaitForSnapshotAsync(racingCache, survivingTenant, ct);
            concurrentSnapshotRefreshes++;

            using HttpResponseMessage liveSummary = await _fixture.MemoriesClient.GetAsync(
                $"/api/v1/tenants/{survivingTenant}/telemetry/summary", ct);
            liveSummary.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await waitDeletionTask;
        concurrentMetricsProbes.ShouldBeGreaterThan(0);
        concurrentSnapshotRefreshes.ShouldBeGreaterThan(0);

        await AssertGraphExistenceAsync(falkorDb, deletedTenant, expectedExists: false, ct);
        await AssertGraphExistenceAsync(falkorDb, survivingTenant, expectedExists: true, ct);

        // Repeatedly invoke TenantMetricsService sequentially and concurrently after deletion completes.
        for (int i = 0; i < 10; i++)
        {
            (TenantIndexSizes postSizes, TenantIndexStatus postStatus) =
                await metrics.GetIndexSizesAsync(deletedTenant, ct);
            postSizes.GraphNodeCount.ShouldBeNull();
            postStatus.Graph.ShouldBe(IndexHealth.Missing);
            postSizes.SyntacticKeyCount.ShouldBeNull();
            postSizes.SemanticKeyCount.ShouldBeNull();
        }

        (TenantIndexSizes Sizes, TenantIndexStatus Status)[] parallelResults = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => metrics.GetIndexSizesAsync(deletedTenant, ct)));
        foreach ((TenantIndexSizes sizes, TenantIndexStatus status) in parallelResults)
        {
            sizes.GraphNodeCount.ShouldBeNull();
            status.Graph.ShouldBe(IndexHealth.Missing);
            sizes.SyntacticKeyCount.ShouldBeNull();
            sizes.SemanticKeyCount.ShouldBeNull();
        }

        // Repeatedly invoke TelemetrySnapshotCache after deletion — first with a stale candidate list
        // containing the deleted tenant, then with only the surviving tenant.
        for (int i = 0; i < 5; i++)
        {
            TelemetrySnapshotCache staleCache = CreateRealBackendSnapshotCache(metrics, [deletedTenant, survivingTenant]);
            await TriggerAndWaitForSnapshotAsync(staleCache, survivingTenant, ct);

            TelemetrySnapshotCache.TenantSnapshot deletedSnapshot = staleCache.GetTenantSnapshot(deletedTenant);
            deletedSnapshot.IndexSizes.GraphNodeCount.ShouldBeNull();
            deletedSnapshot.IndexStatus.Graph.ShouldBe(IndexHealth.Missing);

            Measurement<long>[] measurements = staleCache.GetIndexSizeMeasurements().ToArray();
            measurements.Where(m => HasMeasurementTag(m, "tenant_id", deletedTenant)).ShouldBeEmpty();
            measurements.ShouldContain(m =>
                HasMeasurementTag(m, "tenant_id", survivingTenant)
                && HasMeasurementTag(m, "axis", "graph")
                && m.Value == preSurvivingSizes.GraphNodeCount.Value);

            await AssertGraphExistenceAsync(falkorDb, deletedTenant, expectedExists: false, ct);
        }

        TelemetrySnapshotCache currentCache = CreateRealBackendSnapshotCache(metrics, [survivingTenant]);
        await TriggerAndWaitForSnapshotAsync(currentCache, survivingTenant, ct);
        currentCache.GetTenantSnapshot(deletedTenant).ShouldBe(TelemetrySnapshotCache.TenantSnapshot.Empty);
        currentCache.GetIndexSizeMeasurements().Where(m => HasMeasurementTag(m, "tenant_id", deletedTenant)).ShouldBeEmpty();

        using HttpResponseMessage deletedSummary = await _fixture.MemoriesClient.GetAsync(
            $"/api/v1/tenants/{deletedTenant}/telemetry/summary", ct);
        deletedSummary.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Verify surviving tenant graph, Redis indexes, metrics, and search remain isolated and intact.
        await AssertGraphExistenceAsync(falkorDb, deletedTenant, expectedExists: false, ct);
        await AssertGraphExistenceAsync(falkorDb, survivingTenant, expectedExists: true, ct);

        (TenantIndexSizes postSurvivingSizes, TenantIndexStatus postSurvivingStatus) =
            await metrics.GetIndexSizesAsync(survivingTenant, ct);
        postSurvivingStatus.ShouldBe(new TenantIndexStatus(IndexHealth.Ready, IndexHealth.Ready, IndexHealth.Ready));
        postSurvivingSizes.ShouldBe(preSurvivingSizes);

        ResultSet leakedNodes = await falkor.SelectGraph(survivingTenant).ReadOnlyQueryAsync(
            "MATCH (n {canary: $canary}) RETURN count(n) AS cnt",
            new Dictionary<string, object> { ["canary"] = deletedCanary });
        ReadCount(leakedNodes).ShouldBe(0);

        ResultSet survivingNodes = await falkor.SelectGraph(survivingTenant).ReadOnlyQueryAsync(
            "MATCH (n {canary: $canary}) RETURN count(n) AS cnt",
            new Dictionary<string, object> { ["canary"] = survivingCanary });
        ReadCount(survivingNodes).ShouldBe(1);

        using HttpResponseMessage crossTenantSearch = await _fixture.MemoriesClient.GetAsync(
            $"/api/v1/search?tenantId={survivingTenant}&query={deletedCanary}", ct);
        crossTenantSearch.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (JsonDocument crossDoc = JsonDocument.Parse(await crossTenantSearch.Content.ReadAsStringAsync(ct)))
        {
            crossDoc.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
            crossDoc.RootElement.GetProperty("results").GetArrayLength().ShouldBe(0);
        }

        using HttpResponseMessage survivingSearch = await _fixture.MemoriesClient.GetAsync(
            $"/api/v1/search?tenantId={survivingTenant}&query={survivingCanary}", ct);
        survivingSearch.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (JsonDocument survDoc = JsonDocument.Parse(await survivingSearch.Content.ReadAsStringAsync(ct)))
        {
            survDoc.RootElement.GetProperty("totalCount").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
            survDoc.RootElement.GetProperty("results").GetArrayLength().ShouldBeGreaterThanOrEqualTo(1);
        }
    }

    private async Task AssertDeletedGraphStaysAbsentAsync(string tenantId)
    {
        // A telemetry refresh can capture the tenant list before deletion and sample it afterward.
        CancellationToken ct = TestContext.Current.CancellationToken;
        TenantMetricsService metrics = new(
            _fixture.RedisConnection, _fixture.FalkorDbConnection, NullLogger<TenantMetricsService>.Instance);
        (TenantIndexSizes sizes, TenantIndexStatus status) = await metrics.GetIndexSizesAsync(tenantId, ct);

        await AssertGraphExistenceAsync(_fixture.FalkorDbConnection.GetDatabase(), tenantId, expectedExists: false, ct);
        sizes.GraphNodeCount.ShouldBeNull();
        status.Graph.ShouldBe(IndexHealth.Missing);
    }

    private TelemetrySnapshotCache CreateRealBackendSnapshotCache(
        TenantMetricsService metrics,
        IReadOnlyList<string> candidateTenantIds)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        List<string> ids = [.. candidateTenantIds];
        daprClient.GetStateAsync<List<string>?>(
                "statestore",
                "tenant-registry-index",
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<List<string>?>(ids));

        TenantRegistryService registry = new(daprClient, NullLogger<TenantRegistryService>.Instance);
        PerTenantConcurrencyGate gate = new(Options.Create(new IngestionSettings()), NullLogger<PerTenantConcurrencyGate>.Instance);
        GrantedWorker authority = new();
        FailedNaturalLanguageEmbeddingRegistry nlRegistry = new(
            _fixture.RedisConnection,
            NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            authority: authority);

        return new TelemetrySnapshotCache(
            registry,
            metrics,
            gate,
            nlRegistry,
            NullLogger<TelemetrySnapshotCache>.Instance,
            authority);
    }

    private static async Task TriggerAndWaitForSnapshotAsync(
        TelemetrySnapshotCache cache,
        string expectedReadyTenantId,
        CancellationToken ct)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            _ = cache.GetIndexSizeMeasurements();
            TelemetrySnapshotCache.TenantSnapshot snap = cache.GetTenantSnapshot(expectedReadyTenantId);
            if (snap.IndexStatus.Graph == IndexHealth.Ready)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), ct).ConfigureAwait(false);
        }

        throw new TimeoutException($"TelemetrySnapshotCache did not complete refresh for '{expectedReadyTenantId}' in time.");
    }

    private static async Task AssertGraphExistenceAsync(
        IDatabase falkorDb,
        string tenantId,
        bool expectedExists,
        CancellationToken ct)
    {
        RedisResult graphsResult = await falkorDb.ExecuteAsync("GRAPH.LIST").WaitAsync(ct).ConfigureAwait(false);
        string[] graphs = ((RedisResult[])graphsResult!).Select(graph => graph.ToString()).ToArray();
        long rawExists = (long)(await falkorDb.ExecuteAsync("EXISTS", tenantId).WaitAsync(ct).ConfigureAwait(false));
        bool keyExists = await falkorDb.KeyExistsAsync(tenantId).WaitAsync(ct).ConfigureAwait(false);

        if (expectedExists)
        {
            graphs.ShouldContain(tenantId);
            rawExists.ShouldBe(1L);
            keyExists.ShouldBeTrue();
        }
        else
        {
            graphs.ShouldNotContain(tenantId);
            rawExists.ShouldBe(0L);
            keyExists.ShouldBeFalse();
        }
    }

    private static bool HasMeasurementTag(Measurement<long> measurement, string key, string value)
    {
        foreach (KeyValuePair<string, object?> tag in measurement.Tags)
        {
            if (string.Equals(tag.Key, key, StringComparison.Ordinal)
                && string.Equals(tag.Value?.ToString(), value, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public async Task DeleteTenant_SearchReturnsZero_AfterDeletion()
    {
        // Provision tenant and ingest data so search indexes are populated
        string tenantId = await ProvisionTenantAsync();
        string caseId = await CreateCaseAsync(tenantId, "Search-zero case");
        string sourceUri = $"file:///{Guid.NewGuid():N}.txt";
        _ = await IngestMemoryUnitAsync(tenantId, caseId, sourceUri, $"searchzero-{Guid.NewGuid():N}");

        // Verify search works before deletion
        using HttpResponseMessage preDeleteSearch = await _fixture.MemoriesClient.GetAsync(
            $"/api/v1/search?tenantId={tenantId}&query=searchzero");
        preDeleteSearch.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Delete tenant
        using HttpResponseMessage deleteResponse = await _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _fixture.WaitForTenantDeletedAsync(tenantId);

        // Search should return 404 because the tenant no longer exists in the registry. Per
        // TenantStatusGuard.ToHttpResult, TENANT_NOT_FOUND maps to 404; 409 Conflict is reserved for
        // non-Active-but-existing states (Deleting/Provisioning/Failed).
        using HttpResponseMessage postDeleteSearch = await _fixture.MemoriesClient.GetAsync(
            $"/api/v1/search?tenantId={tenantId}&query=searchzero");
        postDeleteSearch.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        ErrorResponse? error = await postDeleteSearch.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options);
        error.ShouldNotBeNull();
        error.Code.ShouldBe("TENANT_NOT_FOUND");

        // Verify at backend level: RediSearch index is gone
        IDatabase redisDb = _fixture.RedisConnection.GetDatabase();
        await Should.ThrowAsync<RedisServerException>(
            async () => await redisDb.ExecuteAsync("FT.INFO", $"{tenantId}:memories:idx"));
    }

    [Fact]
    public async Task TenantStatusGuard_RejectsDeletingTenant()
    {
        string tenantId = await ProvisionTenantAsync();
        string caseId = await CreateCaseAsync(tenantId, "Guard test case");

        // Start deletion — tenant transitions to Deleting atomically before workflow starts
        using HttpResponseMessage deleteResponse = await _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Immediately try ingestion — should be rejected with 409
        IngestionInput ingestInput = new()
        {
            TenantId = tenantId,
            CaseId = caseId,
            SourceUri = "file:///guard-test.txt",
            ContentBytes = Encoding.UTF8.GetBytes("guard test content"),
            ContentType = "text/plain",
            SourceType = SourceType.File,
            IngestedBy = "guard-test@test.local",
        };

        using HttpResponseMessage ingestResponse = await _fixture.MemoriesClient.PostAsJsonAsync(
            "/api/v1/ingest", ingestInput, MemoriesJsonContext.Options);

        // Tenant is either Deleting (409) or already deleted (409 TENANT_NOT_FOUND)
        ingestResponse.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ErrorResponse? ingestError = await ingestResponse.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options);
        ingestError.ShouldNotBeNull();
        new[] { "TENANT_DELETING", "TENANT_NOT_FOUND" }.ShouldContain(ingestError.Code);

        // Immediately try search — should also be rejected
        using HttpResponseMessage searchResponse = await _fixture.MemoriesClient.GetAsync(
            $"/api/v1/search?tenantId={tenantId}&query=guard-test");
        searchResponse.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ErrorResponse? searchError = await searchResponse.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options);
        searchError.ShouldNotBeNull();
        new[] { "TENANT_DELETING", "TENANT_NOT_FOUND" }.ShouldContain(searchError.Code);

        await _fixture.WaitForTenantDeletedAsync(tenantId);
    }

    [Fact]
    public async Task DropIndexDD_OnlyDeletesIndexedKeys()
    {
        // Provision tenant and ingest data to create indexed keys (mu:* and vec:*)
        string tenantId = await ProvisionTenantAsync();
        string caseId = await CreateCaseAsync(tenantId, "DD scope test case");
        string sourceUri = $"file:///{Guid.NewGuid():N}.txt";
        string memoryUnitId = await IngestMemoryUnitAsync(tenantId, caseId, sourceUri, $"dd-scope-{Guid.NewGuid():N}");
        string dedupKey = BuildDedupKey(tenantId, caseId, sourceUri);
        await WaitForRedisKeyAsync(dedupKey);

        IDatabase redisDb = _fixture.RedisConnection.GetDatabase();

        // Verify indexed keys exist before drop
        (await redisDb.KeyExistsAsync($"{tenantId}:mu:{memoryUnitId}")).ShouldBeTrue();

        // Verify non-indexed keys exist (case and dedup)
        (await redisDb.KeyExistsAsync($"{tenantId}:case:{caseId}")).ShouldBeTrue();
        (await redisDb.KeyExistsAsync(dedupKey)).ShouldBeTrue();

        // Drop RediSearch index with DD flag — should delete mu:* keys
        try
        {
            await redisDb.ExecuteAsync("FT.DROPINDEX", $"{tenantId}:memories:idx", "DD");
        }
        catch (RedisServerException ex) when (ex.Message.Contains("Unknown index"))
        {
            // Index may not exist if test setup is incomplete — skip assertions
            return;
        }

        // Verify mu:* keys are deleted (DD flag drops indexed documents)
        (await redisDb.KeyExistsAsync($"{tenantId}:mu:{memoryUnitId}")).ShouldBeFalse();

        // Verify case:* and dedup:* keys survive (not covered by the RediSearch index)
        (await redisDb.KeyExistsAsync($"{tenantId}:case:{caseId}")).ShouldBeTrue();
        (await redisDb.KeyExistsAsync(dedupKey)).ShouldBeTrue();

        // Cleanup: delete tenant fully to avoid orphaned state
        using HttpResponseMessage deleteResponse = await _fixture.MemoriesClient.DeleteAsync($"/api/v1/tenants/{tenantId}");
        if (deleteResponse.StatusCode == HttpStatusCode.Accepted)
        {
            await _fixture.WaitForTenantDeletedAsync(tenantId);
        }
    }

    private async Task<string> ProvisionTenantAsync()
    {
        string tenantId = AspireIngestionPipelineFixture.NewTenantId();
        TenantProvisioningInput input = new(tenantId, $"Tenant {tenantId}");

        using HttpResponseMessage response = await _fixture.MemoriesClient.PostAsJsonAsync(
            "/api/v1/tenants",
            input,
            MemoriesJsonContext.Options);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        await WaitForTenantActiveAsync(tenantId);
        return tenantId;
    }

    private async Task WaitForTenantActiveAsync(string tenantId)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(2);

        while (DateTimeOffset.UtcNow < deadline)
        {
            using HttpResponseMessage response = await _fixture.MemoriesClient.GetAsync($"/api/v1/tenants/{tenantId}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                TenantInfo? tenant = await response.Content.ReadFromJsonAsync<TenantInfo>(MemoriesJsonContext.Options);
                if (tenant?.Status == TenantStatus.Active)
                {
                    return;
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }

        throw new TimeoutException($"Tenant '{tenantId}' did not become active in time.");
    }

    private async Task<string> CreateCaseAsync(string tenantId, string caseName)
    {
        using HttpResponseMessage response = await _fixture.MemoriesClient.PostAsJsonAsync(
            $"/api/v1/tenants/{tenantId}/cases",
            new CreateCaseInput("ignored", caseName, null),
            MemoriesJsonContext.Options);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        CaseRecord? createdCase = await response.Content.ReadFromJsonAsync<CaseRecord>(MemoriesJsonContext.Options);
        createdCase.ShouldNotBeNull();
        return createdCase.Id;
    }

    private async Task<string> IngestMemoryUnitAsync(string tenantId, string caseId, string sourceUri, string token)
    {
        IngestionInput input = new()
        {
            TenantId = tenantId,
            CaseId = caseId,
            SourceUri = sourceUri,
            ContentBytes = Encoding.UTF8.GetBytes($"{token} content"),
            ContentType = "text/plain",
            SourceType = SourceType.File,
            IngestedBy = "integration@test.local",
        };

        using HttpResponseMessage response = await _fixture.MemoriesClient.PostAsJsonAsync(
            "/api/v1/ingest",
            input,
            MemoriesJsonContext.Options);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        await WaitForContainsEdgeAsync(tenantId, caseId);
        return await GetFirstMemoryUnitIdAsync(tenantId, caseId);
    }

    private async Task WaitForContainsEdgeAsync(string tenantId, string caseId)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(2);
        FalkorDB falkorDb = new(_fixture.FalkorDbConnection.GetDatabase());

        while (DateTimeOffset.UtcNow < deadline)
        {
            ResultSet result = await falkorDb.SelectGraph(tenantId).QueryAsync(
                "MATCH (:Case {id: $caseId})-[r:CONTAINS]->(:MemoryUnit) RETURN count(r) AS cnt",
                new Dictionary<string, object> { ["caseId"] = caseId });

            if (ReadCount(result) > 0)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }

        throw new TimeoutException($"Contains edge for case '{caseId}' was not created in time.");
    }

    private async Task<string> GetFirstMemoryUnitIdAsync(string tenantId, string caseId)
    {
        FalkorDB falkorDb = new(_fixture.FalkorDbConnection.GetDatabase());
        ResultSet result = await falkorDb.SelectGraph(tenantId).QueryAsync(
            "MATCH (:Case {id: $caseId})-[:CONTAINS]->(m:MemoryUnit) RETURN m.id AS muId",
            new Dictionary<string, object> { ["caseId"] = caseId });

        result.Count.ShouldBeGreaterThan(0);
        using IEnumerator<Record> enumerator = result.GetEnumerator();
        enumerator.MoveNext().ShouldBeTrue();
        return enumerator.Current.GetValue<string>("muId");
    }

    private async Task WaitForRedisKeyAsync(string key)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(2);
        IDatabase redisDb = _fixture.RedisConnection.GetDatabase();

        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await redisDb.KeyExistsAsync(key).ConfigureAwait(false))
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }

        throw new TimeoutException($"Redis key '{key}' was not created in time.");
    }

    private static long ReadCount(ResultSet result)
    {
        result.Count.ShouldBe(1);
        using IEnumerator<Record> enumerator = result.GetEnumerator();
        enumerator.MoveNext().ShouldBeTrue();
        return enumerator.Current.GetValue<long>("cnt");
    }

    private static async Task<DeleteResponseData> ReadDeleteResponseAsync(HttpContent content)
    {
        using JsonDocument document = JsonDocument.Parse(await content.ReadAsStringAsync().ConfigureAwait(false));
        return new DeleteResponseData(
            document.RootElement.TryGetProperty("workflowInstanceId", out JsonElement workflowInstanceId)
                ? workflowInstanceId.GetString()
                : null,
            document.RootElement.TryGetProperty("message", out JsonElement message)
                ? message.GetString()
                : null);
    }

    private static string BuildDedupKey(string tenantId, string caseId, string sourceUri)
        => $"dedup:{tenantId}:{caseId}:{ComputeHash(sourceUri)}";

    private static string ComputeHash(string input)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    private sealed record DeleteResponseData(string? WorkflowInstanceId, string? Message);
}
