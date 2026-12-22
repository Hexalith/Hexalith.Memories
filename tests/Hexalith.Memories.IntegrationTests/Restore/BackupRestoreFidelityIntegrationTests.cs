// <copyright file="BackupRestoreFidelityIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Restore;

using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Dapr.Workflow;
using Dapr.Workflow.Client;

using Hexalith.Memories.AppHost;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using NFalkorDB;

using Path = System.IO.Path;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Story 26.2 (AC7) — proves export → import fidelity end to end against the Aspire-hosted Redis Stack +
/// FalkorDB + Dapr sidecar: snapshot the backing stores, export the tenant, wipe the data plane (keeping the
/// provisioned indexes), restore the export, then assert every syntactic memory-unit hash field, every case +
/// members hash, and every graph edge round-trips, and that a re-derived semantic vector exists (byte-equal
/// under the fixture's deterministic embedding provider) for every restored unit.
/// Exercises the Docker-backed topology, including the same-workflow retry after a partial restore write.
/// </summary>
[Collection("AspireIngestionPipeline")]
public sealed partial class BackupRestoreFidelityIntegrationTests
{
    /// <summary>
    /// Ingest ≥3 units across ≥2 cases with a non-CONTAINS edge, snapshot, export, wipe, restore, and assert
    /// every hash and every edge round-trips with re-derived vectors present.
    /// </summary>
    /// <param name="interruptDataPlane">Whether to force a live graph write to fail during the first activity attempt.</param>
    /// <summary>Initializes the restore assertions with the shared fast topology.</summary>
    public BackupRestoreFidelityIntegrationTests(AspireIngestionPipelineFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportThenImport_RestoresEveryHashAndEdge(bool interruptDataPlane)
    {
        string tenantId = await _fixture.ProvisionActiveTenantAsync();
        string firstCaseId = await CreateCaseAsync(tenantId, "Restore fidelity case one");
        string secondCaseId = await CreateCaseAsync(tenantId, "Restore fidelity case two");

        IngestionIntegrationTestDriver ingestion = new(_fixture);
        await ingestion.WaitForCaseProjectionAsync(tenantId, firstCaseId);
        await ingestion.WaitForCaseProjectionAsync(tenantId, secondCaseId);

        await AddCaseMemberAsync(tenantId, firstCaseId, "restore-user-one");
        await AddCaseMemberAsync(tenantId, secondCaseId, "restore-user-two");

        // A compatibility restore has no authority to replace V1 projections. Use the directory
        // producer for the full unversioned round trip, and exercise retained V1 guards separately.
        await IngestDirectoryAsync(tenantId, firstCaseId, "restore fidelity first memory", "restore fidelity second memory");
        await IngestDirectoryAsync(tenantId, secondCaseId, "restore fidelity third memory");

        // Tenant export excludes records newer than its 500 ms cross-pod clock-skew window. All workflows are
        // terminal now; wait past that boundary so the source snapshot and export describe the same committed state.
        await Task.Delay(TimeSpan.FromMilliseconds(600));
        await WaitForContainsEdgeAsync(tenantId, firstCaseId, expectedCount: 2);
        await WaitForContainsEdgeAsync(tenantId, secondCaseId, expectedCount: 1);

        IReadOnlyList<string> firstCaseUnits = await GetCaseMemoryUnitIdsAsync(tenantId, firstCaseId);
        firstCaseUnits.Count.ShouldBeGreaterThanOrEqualTo(2);

        // Seed a non-CONTAINS (REFERENCES) edge with a promotion audit trail so the fidelity assertion covers
        // an edge that is present in edges[] (CONTAINS edges are rebuilt from caseId, not exported).
        await SeedReferencesEdgeAsync(tenantId, firstCaseUnits[0], firstCaseUnits[1]);

        // --- Snapshot the backing stores ---
        Dictionary<string, Dictionary<string, string>> muSnapshot = await SnapshotHashesAsync($"{tenantId}:mu:*");
        Dictionary<string, Dictionary<string, string>> caseSnapshot = await SnapshotHashesAsync($"{tenantId}:case:*");
        Dictionary<string, (byte[] Embedding, Dictionary<string, string> Fields)> vecSnapshot =
            await SnapshotVectorsAsync($"{tenantId}:vec:*");
        HashSet<string> edgeSnapshot = await SnapshotEdgesAsync(tenantId);
        muSnapshot.Count.ShouldBe(3);
        vecSnapshot.Count.ShouldBe(muSnapshot.Count);
        foreach (string memoryUnitId in muSnapshot.Keys.Select(static key => key.Split(':').Last()))
        {
            vecSnapshot.Keys.Count(key => key.StartsWith($"{tenantId}:vec:{memoryUnitId}:", StringComparison.Ordinal))
                .ShouldBeGreaterThan(0, $"source memory unit '{memoryUnitId}' had no committed semantic chunk");
        }

        HashSet<string> expectedCaseKeys =
        [
            $"{tenantId}:case:{firstCaseId}",
            $"{tenantId}:case:{firstCaseId}:members",
            $"{tenantId}:case:{secondCaseId}",
            $"{tenantId}:case:{secondCaseId}:members",
        ];
        caseSnapshot.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expectedCaseKeys).ShouldBeTrue(
            "the source snapshot must contain both case hashes and both non-empty members hashes");
        edgeSnapshot.ShouldContain(e => e.Contains("REFERENCES", StringComparison.Ordinal));

        // --- Export the tenant ---
        string exportJson = await ExportTenantAsync(tenantId);

        // --- Wipe the data plane but keep the provisioned indexes (simulates same-tenant-id DR into a clean store) ---
        await WipeDataPlaneAsync(tenantId);
        (await SnapshotHashesAsync($"{tenantId}:mu:*")).ShouldBeEmpty();
        (await SnapshotHashesAsync($"{tenantId}:case:*")).ShouldBeEmpty();
        (await SnapshotVectorsAsync($"{tenantId}:vec:*")).ShouldBeEmpty();
        (await SnapshotEdgesAsync(tenantId)).ShouldBeEmpty();

        // --- Restore ---
        RestoreStatusResponse completed = interruptDataPlane
            ? await RestoreTenantAfterPartialWriteAsync(tenantId, exportJson, firstCaseId, firstCaseUnits[0])
            : await RestoreTenantAsync(tenantId, exportJson);
        completed.RestoredMemoryUnits.ShouldBe(muSnapshot.Count);
        completed.RestoredCases.ShouldBe(2);
        completed.RestoredEdges.ShouldBe(edgeSnapshot.Count(static edge => !edge.StartsWith("CONTAINS|", StringComparison.Ordinal)));
        completed.SkippedRecords.ShouldBe(0);

        // --- Assert every syntactic memory-unit hash field round-trips ---
        Dictionary<string, Dictionary<string, string>> muRestored = await SnapshotHashesAsync($"{tenantId}:mu:*");
        AssertHashSnapshotsEqual(muSnapshot, muRestored, "memory unit");

        // --- Assert every case + members hash round-trips ---
        Dictionary<string, Dictionary<string, string>> caseRestored = await SnapshotHashesAsync($"{tenantId}:case:*");
        AssertHashSnapshotsEqual(caseSnapshot, caseRestored, "case/member");

        // --- Assert every graph edge round-trips (source, target, type, confidence, origin, createdAt, audit) ---
        HashSet<string> edgeRestored = await SnapshotEdgesAsync(tenantId);
        edgeRestored.SetEquals(edgeSnapshot).ShouldBeTrue(
            $"restored graph edges differed. Expected: [{string.Join(", ", edgeSnapshot)}]; actual: [{string.Join(", ", edgeRestored)}]");

        // --- Assert exact re-derived vector keys, metadata, chunk layout, and deterministic bytes ---
        Dictionary<string, (byte[] Embedding, Dictionary<string, string> Fields)> vecRestored =
            await SnapshotVectorsAsync($"{tenantId}:vec:*");
        AssertVectorSnapshotsEqual(vecSnapshot, vecRestored);
        await AssertIndexKeysAsync(IndexSchemaDefinitions.GetSyntacticIndexName(tenantId), muSnapshot.Keys);
        await AssertIndexKeysAsync(IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId), vecSnapshot.Keys);
    }

    /// <summary>A lost V1 projection must never be recreated by an import without a verified revision.</summary>
    [Fact]
    public async Task ExportThenImport_RetainedV1GuardsRefuseUnversionedRestore()
    {
        string tenantId = await _fixture.ProvisionActiveTenantAsync();
        string caseId = await CreateCaseAsync(tenantId, "Guarded restore");
        IngestionIntegrationTestDriver ingestion = new(_fixture);
        await ingestion.WaitForCaseProjectionAsync(tenantId, caseId);
        string unitId = await ingestion.PostInlineIngestionAsync(
            tenantId, caseId, $"file:///{Guid.NewGuid():N}.txt", "Guarded V1 content");
        _ = await ingestion.WaitForWorkflowRuntimeStatusAsync(tenantId, unitId, "Completed");
        await WaitForContainsEdgeAsync(tenantId, caseId, expectedCount: 1);
        (await GetCaseMemoryUnitIdsAsync(tenantId, caseId)).ShouldBe([unitId]);
        await Task.Delay(TimeSpan.FromMilliseconds(600)); // Export clock-skew window.
        string exportJson = await ExportTenantAsync(tenantId);
        IDatabase db = _fixture.RedisConnection.GetDatabase();
        string guardPattern = IndexSchemaDefinitions.ProjectionRevisionPrefix(tenantId) + "*:" + unitId;
        var guards = await SnapshotHashesAsync(guardPattern);
        guards.Count.ShouldBeGreaterThanOrEqualTo(2);
        foreach (var guard in guards.Values)
        {
            guard["memoryUnitId"].ShouldBe(unitId);
            guard["sourceVersion"].ShouldBe("1");
        }

        string authorityKey = UnitOwnershipAuthority.Key(tenantId, unitId);
        RedisValue owner = await db.StringGetAsync(authorityKey);
        UnitOwnershipAuthority.IsComplete(
            await db.StringGetAsync(SourcePublicationVisibility.KeyProvenance(tenantId, unitId)), owner, tenantId, unitId).ShouldBeTrue();

        await WipeDataPlaneAsync(tenantId);
        int start = _fixture.LogEntryCount;
        RestoreAcceptedResponse accepted = await SubmitRestoreAsync(tenantId, exportJson, start);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        await using DaprWorkflowClient workflow = CreateWorkflowClient();
        WorkflowState result = await workflow.WaitForWorkflowCompletionAsync(accepted.InstanceId, getInputsAndOutputs: true, timeout.Token);
        result.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Failed);
        _fixture.GetLogEntriesSince(start).ShouldContain(entry =>
            entry.Message.Contains(accepted.InstanceId, StringComparison.Ordinal)
            && entry.Message.Contains("restore-syntactic-projection-revision-fenced", StringComparison.Ordinal));

        AssertHashSnapshotsEqual(guards, await SnapshotHashesAsync(guardPattern), "revision guard");
        (await db.StringGetAsync(authorityKey)).ShouldBe(owner);
        (await db.StringGetAsync(SourcePublicationVisibility.KeyProvenance(tenantId, unitId))).ShouldBe(owner);
        (await SnapshotHashesAsync($"{tenantId}:mu:*")).ShouldBeEmpty();
        (await SnapshotVectorsAsync($"{tenantId}:vec:*")).ShouldBeEmpty();
        (await GetCaseMemoryUnitIdsAsync(tenantId, caseId)).ShouldBeEmpty();
    }

    private async Task IngestDirectoryAsync(string tenantId, string caseId, params string[] documents)
    {
        string directory = Path.Combine(RepositoryRootLocator.Resolve(), "test-data", $"restore-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            for (int i = 0; i < documents.Length; i++)
            {
                await File.WriteAllTextAsync(Path.Combine(directory, $"{i}.txt"), documents[i]);
            }

            using HttpResponseMessage response = await _fixture.MemoriesClient.PostAsJsonAsync(
                "/api/v1/ingest/directory",
                new DirectoryIngestionRequest
                {
                    TenantId = tenantId,
                    CaseId = caseId,
                    DirectoryPath = directory,
                    IngestedBy = "integration@test.local",
                },
                MemoriesJsonContext.Options);
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            var outcome = (await response.Content.ReadFromJsonAsync<DirectoryIngestionOutcome>(MemoriesJsonContext.Options)).ShouldNotBeNull();
            outcome.Skipped.ShouldBeEmpty();
            outcome.Enqueued.ShouldBe(documents.Length);
            outcome.InstanceIds.Distinct().Count().ShouldBe(documents.Length);
            IngestionIntegrationTestDriver ingestion = new(_fixture);
            foreach (string instanceId in outcome.InstanceIds)
            {
                _ = await ingestion.WaitForWorkflowRuntimeStatusAsync(tenantId, instanceId, "Completed");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private async Task<RestoreStatusResponse> RestoreTenantAfterPartialWriteAsync(
        string tenantId,
        string exportJson,
        string restoredCaseId,
        string restoredUnitId)
    {
        string controlTenant = await _fixture.ProvisionActiveTenantAsync();
        string controlCase = await CreateCaseAsync(controlTenant, "Independent restore control");
        var ingestion = new IngestionIntegrationTestDriver(_fixture);
        await ingestion.WaitForCaseProjectionAsync(controlTenant, controlCase);
        string controlIngestion = await ingestion.PostInlineIngestionAsync(
            controlTenant, controlCase, $"file:///{Guid.NewGuid():N}.txt", "Independent control content");
        _ = await ingestion.WaitForWorkflowRuntimeStatusAsync(controlTenant, controlIngestion, "Completed");
        await WaitForContainsEdgeAsync(controlTenant, controlCase, expectedCount: 1);
        var controlHashes = await SnapshotHashesAsync($"{controlTenant}:mu:*");
        var controlCases = await SnapshotHashesAsync($"{controlTenant}:case:*");
        var controlVectors = await SnapshotVectorsAsync($"{controlTenant}:vec:*");
        HashSet<string> controlEdges = await SnapshotEdgesAsync(controlTenant);
        controlHashes.Count.ShouldBe(1);
        controlCases.Count.ShouldBe(1);
        controlVectors.ShouldNotBeEmpty();
        controlEdges.ShouldHaveSingleItem();

        int logStartIndex = _fixture.LogEntryCount;
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        CancellationToken token = deadline.Token;
        await using DaprWorkflowClient workflow = CreateWorkflowClient();
        IDatabase db = _fixture.RedisConnection.GetDatabase();
        string targetOperations = TenantIngestionOwnership.Operations(tenantId);
        (await db.SetMembersAsync(targetOperations)).ShouldBeEmpty();
        RedisValue unrelatedWrite = await TenantIngestionOwnership.BeginOperationAsync(db, tenantId, token);
        IDatabase graphDb = _fixture.FalkorDbConnection.GetDatabase();
        var graph = new FalkorDB(graphDb).SelectGraph(tenantId);
        const string requiredProperty = "restoreRehearsalRequired";
        RedisResult creation = await graphDb.ExecuteAsync(
            "GRAPH.CONSTRAINT", "CREATE", tenantId, "MANDATORY", "RELATIONSHIP", "REFERENCES", "PROPERTIES", 1, requiredProperty);
        RestoreAcceptedResponse accepted;
        try
        {
            creation.ToString().ShouldBe("PENDING");
            while (!(await graph.QueryAsync("CALL db.constraints()", new Dictionary<string, object>())
                .WaitAsync(token)).Any(record => record.GetValue<string>("label") == "REFERENCES"
                    && record.GetValue<string>("status") == "OPERATIONAL"))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), token);
            }

            accepted = await SubmitRestoreAsync(tenantId, exportJson, logStartIndex);
            string rejection = $"mandatory constraint violation: edge with relationship-type REFERENCES missing property {requiredProperty}";
            while (!(await workflow.GetInstanceHistoryAsync(accepted.InstanceId, token))
                .Any(item => item.EventType == WorkflowHistoryEventType.TaskFailed)
                || !_fixture.GetLogEntriesSince(logStartIndex).Any(entry => IsRestoreConstraintFailure(entry, accepted.InstanceId, rejection)))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), token);
            }

            // A retry can briefly hold a new operation. The original authority is settled when only the
            // independently seeded member remains. A leaked attempt cannot reach that state.
            long observationStart = Stopwatch.GetTimestamp();
            RedisValue[] operations = await db.SetMembersAsync(targetOperations).WaitAsync(token);
            while (operations.Length > 1 && Stopwatch.GetElapsedTime(observationStart) < TimeSpan.FromSeconds(5))
            {
                operations.ShouldContain(unrelatedWrite);
                await Task.Delay(TimeSpan.FromMilliseconds(25), token);
                operations = await db.SetMembersAsync(targetOperations).WaitAsync(token);
            }

            operations.ShouldBe([unrelatedWrite]);
            WorkflowState original = await workflow.GetWorkflowStateAsync(accepted.InstanceId, getInputsAndOutputs: true, token);
            original.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Running);
            RestoreWorkflowInput? input = original.ReadInputAs<RestoreWorkflowInput>();
            input.ShouldNotBeNull();
            input.TenantId.ShouldBe(tenantId);
            RedisValue originalLease = await db.StringGetAsync($"{tenantId}:restore:lease");
            originalLease.ToString().ShouldStartWith(accepted.InstanceId + "|");
            (await db.HashGetAsync(input.StagingKey, "started")).ShouldBe((RedisValue)"1");
            (await db.HashGetAsync(input.StagingKey, "leaseValue")).ShouldBe(originalLease);
            (await db.HashGetAsync($"{tenantId}:case:{restoredCaseId}", "id")).ShouldBe((RedisValue)restoredCaseId);
            (await db.HashGetAsync($"{tenantId}:mu:{restoredUnitId}", "id")).ShouldBe((RedisValue)restoredUnitId);
            ResultSet partialEdges = await graph.QueryAsync(
                "MATCH ()-[r:REFERENCES]->() RETURN count(r) AS cnt", new Dictionary<string, object>());
            ReadCount(partialEdges).ShouldBe(0);
            (await SnapshotVectorsAsync($"{tenantId}:vec:*")).ShouldBeEmpty();
        }
        finally
        {
            RedisResult removed = await graphDb.ExecuteAsync(
                "GRAPH.CONSTRAINT", "DROP", tenantId, "MANDATORY", "RELATIONSHIP", "REFERENCES", "PROPERTIES", 1, requiredProperty);
            removed.ToString().ShouldBe("OK");
        }

        RestoreStatusResponse completed = await WaitForRestoreAsync(tenantId, accepted.InstanceId, logStartIndex);
        completed.InstanceId.ShouldBe(accepted.InstanceId);
        (await db.KeyExistsAsync($"{tenantId}:restore:lease")).ShouldBeFalse();
        (await db.SetMembersAsync(targetOperations)).ShouldBe([unrelatedWrite]);
        (await TenantIngestionOwnership.CompleteOperationAsync(db, tenantId, unrelatedWrite.ToString(), token)).ShouldBeTrue();
        using var repeat = new StringContent(exportJson + "\n", Encoding.UTF8, "application/json");
        using HttpResponseMessage refused = await _fixture.MemoriesClient.PostAsync($"/api/v1/tenants/{tenantId}/import", repeat, TestContext.Current.CancellationToken);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ErrorResponse? problem = await refused.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options);
        problem.ShouldNotBeNull();
        problem.Code.ShouldBe("RESTORE_TARGET_NOT_CLEAN");

        AssertHashSnapshotsEqual(controlHashes, await SnapshotHashesAsync($"{controlTenant}:mu:*"), "control memory unit");
        AssertHashSnapshotsEqual(controlCases, await SnapshotHashesAsync($"{controlTenant}:case:*"), "control case");
        AssertVectorSnapshotsEqual(controlVectors, await SnapshotVectorsAsync($"{controlTenant}:vec:*"));
        (await SnapshotEdgesAsync(controlTenant)).SetEquals(controlEdges).ShouldBeTrue();
        await AssertIndexKeysAsync(IndexSchemaDefinitions.GetSyntacticIndexName(controlTenant), controlHashes.Keys);
        await AssertIndexKeysAsync(IndexSchemaDefinitions.GetSemanticActiveAliasName(controlTenant), controlVectors.Keys);
        return completed;
    }

    private static bool IsRestoreConstraintFailure(
        AspireIngestionPipelineFixture.CapturedLogEntry entry,
        string instanceId,
        string rejection)
    {
        if (!entry.Message.Contains(rejection, StringComparison.Ordinal)
            || !entry.Message.Contains("Dapr.Workflow.Worker.WorkflowWorker", StringComparison.Ordinal))
        {
            return false;
        }

        int jsonStart = entry.Message.IndexOf('{', StringComparison.Ordinal);
        if (jsonStart < 0)
        {
            return false;
        }

        using JsonDocument log = JsonDocument.Parse(entry.Message.AsMemory(jsonStart));
        JsonElement record = log.RootElement;
        return record.TryGetProperty("Category", out JsonElement category)
            && category.GetString() == "Dapr.Workflow.Worker.WorkflowWorker"
            && record.TryGetProperty("State", out JsonElement state)
            && state.GetProperty("ActivityName").GetString() == nameof(RestoreDataPlaneActivity)
            && state.GetProperty("InstanceId").GetString() == instanceId
            && record.GetProperty("Exception").GetString() is string failure
            && failure.Split('\n', 2)[0].TrimEnd('\r') == $"StackExchange.Redis.RedisServerException: {rejection}";
    }

    private async Task AddCaseMemberAsync(string tenantId, string caseId, string memberId)
    {
        using HttpResponseMessage response = await _fixture.MemoriesClient.PutAsJsonAsync(
            $"/api/v1/tenants/{tenantId}/cases/{caseId}/members/{memberId}",
            new AddCaseMemberInput(memberId, CaseMemberType.User),
            MemoriesJsonContext.Options);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task WaitForContainsEdgeAsync(string tenantId, string caseId, int expectedCount)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(2);
        FalkorDB falkor = new(_fixture.FalkorDbConnection.GetDatabase());

        while (DateTimeOffset.UtcNow < deadline)
        {
            ResultSet result = await falkor.SelectGraph(tenantId).QueryAsync(
                "MATCH (:Case {id: $caseId})-[r:CONTAINS]->(:MemoryUnit) RETURN count(r) AS cnt",
                new Dictionary<string, object> { ["caseId"] = caseId });

            if (ReadCount(result) >= expectedCount)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        throw new TimeoutException($"Case '{caseId}' did not reach {expectedCount} CONTAINS edges in time.");
    }

    private async Task<IReadOnlyList<string>> GetCaseMemoryUnitIdsAsync(string tenantId, string caseId)
    {
        FalkorDB falkor = new(_fixture.FalkorDbConnection.GetDatabase());
        ResultSet result = await falkor.SelectGraph(tenantId).QueryAsync(
            "MATCH (:Case {id: $caseId})-[:CONTAINS]->(m:MemoryUnit) RETURN m.id AS muId",
            new Dictionary<string, object> { ["caseId"] = caseId });

        List<string> ids = [];
        foreach (Record record in result)
        {
            ids.Add(record.GetValue<string>("muId"));
        }

        return ids;
    }

    private async Task SeedReferencesEdgeAsync(string tenantId, string sourceId, string targetId)
    {
        FalkorDB falkor = new(_fixture.FalkorDbConnection.GetDatabase());
        _ = await falkor.SelectGraph(tenantId).QueryAsync(
            "MATCH (s:MemoryUnit {id: $sourceId}), (t:MemoryUnit {id: $targetId}) " +
            "MERGE (s)-[r:REFERENCES]->(t) SET r.createdAt = $createdAt, r.confidence = $confidence, " +
            "r.origin = $origin, r.verifiedBy = $verifiedBy, r.previousConfidence = $previousConfidence",
            new Dictionary<string, object>
            {
                ["sourceId"] = sourceId,
                ["targetId"] = targetId,
                // Tenant export intentionally excludes the newest 500 ms to absorb cross-pod clock drift.
                // Stamp this already-committed fixture edge outside that advisory snapshot window.
                ["createdAt"] = DateTimeOffset.UtcNow.AddSeconds(-1).ToString("o"),
                ["confidence"] = 0.75f,
                ["origin"] = "inferred",
                ["verifiedBy"] = "integration-reviewer",
                ["previousConfidence"] = 0.4f,
            });
    }

    private static long ReadCount(ResultSet result)
    {
        result.Count.ShouldBe(1);
        using IEnumerator<Record> enumerator = result.GetEnumerator();
        enumerator.MoveNext().ShouldBeTrue();
        return enumerator.Current.GetValue<long>("cnt");
    }
}
