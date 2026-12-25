// <copyright file="BackupRestoreFidelityIntegrationTests.Nightly.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Restore;

using System.Diagnostics;

using Dapr.Workflow;
using Dapr.Workflow.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.EventStoreIntegration;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using NFalkorDB;

using Shouldly;

using StackExchange.Redis;

/// <summary>Retained-history event replay in the nightly Aspire lane.</summary>
[Collection(nameof(TrustedInternalAdmissionIntegrationCollection))]
public sealed partial class BackupRestoreFidelityIntegrationTests : IAsyncLifetime
{
    public BackupRestoreFidelityIntegrationTests()
        => _fixture = new(EmbeddingProviderTestMode.GoogleFake, embeddingProviderSecret: null, enrollPubSub: true, pubSubRestoreTenant: true);

    public ValueTask InitializeAsync() => _fixture.InitializeAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    /// <summary>Proves an exact broker replay remains a duplicate after a same-tenant data-plane restore.</summary>
    [Fact]
    [Trait("Category", "IntegrationSlow")]
    public async Task BrokerReplayAfterRestorePreservesTheOriginalUnitAndWorkflow()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenantId = await _fixture.ProvisionActiveTenantAsync(_fixture.EventStoreRestoreTenantId);
        string controlTenant = await _fixture.ProvisionActiveTenantAsync(AspireIngestionPipelineFixture.NewTenantId());
        string controlCase = await CreateCaseAsync(controlTenant, "Independent replay control");
        var ingestion = new IngestionIntegrationTestDriver(_fixture);
        await ingestion.WaitForCaseProjectionAsync(controlTenant, controlCase);
        string controlWorkflow = await ingestion.PostInlineIngestionAsync(
            controlTenant, controlCase, $"file:///{Guid.NewGuid():N}.txt", "Independent replay control content");
        _ = await ingestion.WaitForWorkflowRuntimeStatusAsync(controlTenant, controlWorkflow, "Completed", cancellationToken: token);
        var controlHashes = await SnapshotHashesAsync($"{controlTenant}:mu:*");
        var controlCases = await SnapshotHashesAsync($"{controlTenant}:case:*");
        var controlVectors = await SnapshotVectorsAsync($"{controlTenant}:vec:*");
        string[] controlEdges = await SnapshotOrderedEdgesAsync(controlTenant);
        string[] controlNodes = await SnapshotNodesAsync(controlTenant);
        controlHashes.ShouldHaveSingleItem();
        controlEdges.ShouldHaveSingleItem();

        using HttpClient broker = _fixture.CreateScopedPublisherClient();
        await using DaprWorkflowClient workflows = CreateWorkflowClient();
        const string Subject = "claim-retained-replay";
        string eventId = $"evt-restore-{Guid.NewGuid():N}";
        string marker = $"restoreevent{Guid.NewGuid():N}";
        string envelope = EventIngestionPipelineIntegrationTests.BuildCloudEvent(_fixture.EventStoreRestoreSourcePrefix, eventId, Subject, marker);
        await EventIngestionPipelineIntegrationTests.PublishCloudEventAsync(broker, envelope, token);
        var firstSearch = await EventIngestionPipelineIntegrationTests.WaitForSearchAsync(
            _fixture.MemoriesClient, tenantId, marker, Subject, eventId, cancellationToken: token);
        ScoredResult first = firstSearch.Results.ShouldHaveSingleItem();
        string caseId = first.CaseId.ShouldNotBeNull();
        string workflowId = first.MemoryUnitId;
        string dedupKey = DedupKeyBuilder.BuildKey(tenantId, caseId, eventId);
        _ = await ingestion.WaitForWorkflowRuntimeStatusAsync(tenantId, workflowId, "Completed", cancellationToken: token);
        WorkflowState original = await workflows.GetWorkflowStateAsync(workflowId, getInputsAndOutputs: true, token);
        original.ReadOutputAs<IngestionResult>().ShouldNotBeNull().MemoryUnitId.ShouldBe(first.MemoryUnitId);
        var history = (await workflows.GetInstanceHistoryAsync(workflowId, token))
            .Select(static item => (item.EventId, item.EventType, item.Timestamp)).ToArray();
        history.ShouldNotBeEmpty();
        IDatabase redis = _fixture.RedisConnection.GetDatabase();
        (await redis.StringGetAsync(dedupKey)).ShouldBe((RedisValue)first.MemoryUnitId);

        // Export excludes the newest 500 ms. Leave dedup and Dapr workflow history intact throughout the wipe.
        await Task.Delay(TimeSpan.FromMilliseconds(600), token);
        var originalHashes = await SnapshotHashesAsync($"{tenantId}:mu:*");
        var originalCases = await SnapshotHashesAsync($"{tenantId}:case:*");
        var originalVectors = await SnapshotVectorsAsync($"{tenantId}:vec:*");
        string[] originalEdges = await SnapshotOrderedEdgesAsync(tenantId);
        string[] originalNodes = await SnapshotNodesAsync(tenantId);
        KeyValuePair<string, Dictionary<string, string>> originalHash = originalHashes.ShouldHaveSingleItem();
        originalHash.Key.ShouldBe($"{tenantId}:mu:{first.MemoryUnitId}");
        originalHash.Value["sourceUri"].ShouldBe(eventId);
        originalCases.ShouldHaveSingleItem();
        originalVectors.ShouldNotBeEmpty();
        originalEdges.ShouldHaveSingleItem();
        string exportJson = await ExportTenantAsync(tenantId);
        await WipeDataPlaneAsync(tenantId);
        (await SnapshotHashesAsync($"{tenantId}:mu:*")).ShouldBeEmpty();
        (await SnapshotHashesAsync($"{tenantId}:case:*")).ShouldBeEmpty();
        (await SnapshotVectorsAsync($"{tenantId}:vec:*")).ShouldBeEmpty();
        (await SnapshotOrderedEdgesAsync(tenantId)).ShouldBeEmpty();
        (await SnapshotNodesAsync(tenantId)).ShouldBeEmpty();
        (await redis.StringGetAsync(dedupKey)).ShouldBe((RedisValue)first.MemoryUnitId);

        RestoreStatusResponse restored = await RestoreTenantAsync(tenantId, exportJson);
        restored.RestoredMemoryUnits.ShouldBe(1);
        restored.RestoredCases.ShouldBe(1);
        restored.SkippedRecords.ShouldBe(0);
        var restoredSearch = await EventIngestionPipelineIntegrationTests.WaitForSearchAsync(
            _fixture.MemoriesClient, tenantId, marker, Subject, eventId, first.MemoryUnitId, token);
        restoredSearch.Results.ShouldHaveSingleItem().CaseId.ShouldBe(caseId);
        var restoredHashes = await SnapshotHashesAsync($"{tenantId}:mu:*");
        var restoredCases = await SnapshotHashesAsync($"{tenantId}:case:*");
        var restoredVectors = await SnapshotVectorsAsync($"{tenantId}:vec:*");
        string[] restoredEdges = await SnapshotOrderedEdgesAsync(tenantId);
        string[] restoredNodes = await SnapshotNodesAsync(tenantId);

        // The workflow's publication visibility flag is operational metadata, not part of the backup.
        // Compare every projection field apart from that flag across restore, then compare the full
        // restored rows including operational fields across the replay. Search above proves visibility.
        var restoredHash = restoredHashes.ShouldHaveSingleItem();
        restoredHash.Key.ShouldBe(originalHash.Key);
        AssertProjectionFieldsEqual(originalHash.Value, restoredHash.Value);
        AssertHashSnapshotsEqual(originalCases, restoredCases, "restored case");
        restoredVectors.Keys.Order(StringComparer.Ordinal).ShouldBe(originalVectors.Keys.Order(StringComparer.Ordinal));
        foreach ((string key, (byte[] embedding, Dictionary<string, string> fields)) in originalVectors)
        {
            restoredVectors[key].Embedding.ShouldBe(embedding);
            AssertProjectionFieldsEqual(fields, restoredVectors[key].Fields);
        }

        restoredEdges.ShouldBe(originalEdges);
        restoredNodes.ShouldBe(originalNodes);

        // The publish API only confirms insertion into the broker. Correlate the delivery outcome by
        // Redis stream entry ID so an automatic redelivery of the original cannot satisfy the replay proof.
        string[] workflowIdsBeforeReplay = await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, token);
        workflowIdsBeforeReplay.ShouldContain(workflowId);
        IDatabase brokerRedis = _fixture.PubSubBrokerObserver;
        StreamEntry originalDelivery = await ReadLatestBrokerEntryAsync(brokerRedis, token);
        int replayLogStart = _fixture.LogEntryCount;
        await EventIngestionPipelineIntegrationTests.PublishCloudEventAsync(broker, envelope, token);
        StreamEntry replayDelivery = await ReadLatestBrokerEntryAsync(brokerRedis, token);
        replayDelivery.Id.ShouldNotBe(originalDelivery.Id);
        await WaitForBrokerDuplicateAsync(replayLogStart, replayDelivery.Id, eventId, token);

        AssertHashSnapshotsEqual(restoredHashes, await SnapshotHashesAsync($"{tenantId}:mu:*"), "replayed memory unit");
        AssertHashSnapshotsEqual(restoredCases, await SnapshotHashesAsync($"{tenantId}:case:*"), "replayed case");
        AssertVectorSnapshotsEqual(restoredVectors, await SnapshotVectorsAsync($"{tenantId}:vec:*"));
        (await SnapshotOrderedEdgesAsync(tenantId)).ShouldBe(restoredEdges);
        (await SnapshotNodesAsync(tenantId)).ShouldBe(restoredNodes);
        await AssertIndexKeysAsync(IndexSchemaDefinitions.GetSyntacticIndexName(tenantId), originalHashes.Keys);
        (await redis.StringGetAsync(dedupKey)).ShouldBe((RedisValue)first.MemoryUnitId);
        WorkflowState afterReplay = await workflows.GetWorkflowStateAsync(workflowId, getInputsAndOutputs: true, token);
        afterReplay.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Completed);
        afterReplay.CreatedAt.ShouldBe(original.CreatedAt);
        afterReplay.LastUpdatedAt.ShouldBe(original.LastUpdatedAt);
        afterReplay.ReadOutputAs<IngestionResult>().ShouldNotBeNull().MemoryUnitId.ShouldBe(first.MemoryUnitId);
        (await workflows.GetInstanceHistoryAsync(workflowId, token))
            .Select(static item => (item.EventId, item.EventType, item.Timestamp)).ShouldBe(history);
        (await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, token)).ShouldBe(workflowIdsBeforeReplay);

        string nextId = $"evt-after-restore-{Guid.NewGuid():N}";
        string nextMarker = $"nextevent{Guid.NewGuid():N}";
        string nextEnvelope = EventIngestionPipelineIntegrationTests.BuildCloudEvent(_fixture.EventStoreRestoreSourcePrefix, nextId, Subject, nextMarker);
        await EventIngestionPipelineIntegrationTests.PublishCloudEventAsync(broker, nextEnvelope, token);
        var nextSearch = await EventIngestionPipelineIntegrationTests.WaitForSearchAsync(
            _fixture.MemoriesClient, tenantId, nextMarker, Subject, nextId, cancellationToken: token);
        ScoredResult next = nextSearch.Results.ShouldHaveSingleItem();
        next.SourceUri.ShouldBe(nextId);
        next.MemoryUnitId.ShouldNotBe(first.MemoryUnitId);
        string nextWorkflowId = next.MemoryUnitId;
        _ = await ingestion.WaitForWorkflowRuntimeStatusAsync(tenantId, nextWorkflowId, "Completed", cancellationToken: token);
        string nextKey = DedupKeyBuilder.BuildKey(tenantId, next.CaseId.ShouldNotBeNull(), nextId);
        (await redis.StringGetAsync(nextKey)).ShouldBe((RedisValue)next.MemoryUnitId);
        await AssertIndexKeysAsync(IndexSchemaDefinitions.GetSyntacticIndexName(tenantId), [originalHash.Key, $"{tenantId}:mu:{next.MemoryUnitId}"]);

        AssertHashSnapshotsEqual(controlHashes, await SnapshotHashesAsync($"{controlTenant}:mu:*"), "control memory unit");
        AssertHashSnapshotsEqual(controlCases, await SnapshotHashesAsync($"{controlTenant}:case:*"), "control case");
        AssertVectorSnapshotsEqual(controlVectors, await SnapshotVectorsAsync($"{controlTenant}:vec:*"));
        (await SnapshotOrderedEdgesAsync(controlTenant)).ShouldBe(controlEdges);
        (await SnapshotNodesAsync(controlTenant)).ShouldBe(controlNodes);
        await AssertIndexKeysAsync(IndexSchemaDefinitions.GetSyntacticIndexName(controlTenant), controlHashes.Keys);
    }

    private async Task<string[]> SnapshotNodesAsync(string tenantId)
    {
        var graph = new FalkorDB(_fixture.FalkorDbConnection.GetDatabase()).SelectGraph(tenantId);
        ResultSet nodes = await graph.QueryAsync("MATCH (node) RETURN node.id AS id, labels(node)[0] AS label, size(labels(node)) AS labelCount");
        return nodes.Select(node => $"{node.GetValue<string>("id")}|{node.GetValue<string>("label")}|{node.GetValue<long>("labelCount")}")
            .Order(StringComparer.Ordinal).ToArray();
    }

    private static async Task<StreamEntry> ReadLatestBrokerEntryAsync(IDatabase redis, CancellationToken token)
        => (await redis.StreamRangeAsync(EventIngestionPipelineIntegrationTests.BrokerTopic, count: 1, messageOrder: Order.Descending)
            .WaitAsync(token)).ShouldHaveSingleItem();

    private static void AssertProjectionFieldsEqual(Dictionary<string, string> before, Dictionary<string, string> after)
    {
        static IEnumerable<KeyValuePair<string, string>> CanonicalFields(Dictionary<string, string> fields)
            => fields.Where(static field => field.Key != SourcePublicationVisibility.Field)
                .OrderBy(static field => field.Key, StringComparer.Ordinal);

        CanonicalFields(after).ShouldBe(CanonicalFields(before));
    }

    private async Task WaitForBrokerDuplicateAsync(int logStart, RedisValue deliveryId, string eventId, CancellationToken token)
    {
        // Dapr 1.19 logs the actual subscriber response (the current Memories application-specific
        // `duplicate` status) when it is not a Dapr ACK token. This proves classification, not broker ACK.
        string deliveryMarker = $"Redis message {deliveryId}:";
        string duplicateMarker = $"pub/sub event {eventId}, status: duplicate,";
        long start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(15))
        {
            if (_fixture.GetLogEntriesSince(logStart).Any(entry =>
                AspireIngestionPipelineFixture.IsExactDaprSidecarLogCategory(entry.Category, "memories-dapr-cli")
                && entry.Message.Contains(deliveryMarker, StringComparison.Ordinal)
                && entry.Message.Contains(duplicateMarker, StringComparison.Ordinal)))
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), token);
        }

        throw new TimeoutException($"Dapr did not report a duplicate subscriber response for event '{eventId}' on replay delivery '{deliveryId}'.");
    }
}
