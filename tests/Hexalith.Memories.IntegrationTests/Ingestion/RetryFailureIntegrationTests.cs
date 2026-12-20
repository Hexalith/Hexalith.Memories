// <copyright file="RetryFailureIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Dapr.Workflow;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.AspNetCore.DataProtection;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Story 6.3 integration coverage for bulk re-ingestion and counter-stage concurrency.
/// </summary>
[Collection(nameof(TrustedInternalAdmissionIntegrationCollection))]
[Trait("Category", "Integration")]
public sealed class RetryFailureIntegrationTests
{
    [Fact]
    public async Task ReIngestBulk_MixedOutcomes_EnumeratedInResponse()
    {
        const string firstPath = "/first.txt";
        const string secondPath = "/second.txt";
        const string failedKeyValue = "DW-560 incompatible Redis value";
        const string missingId = "missing-unit";
        const string erroredId = "wrong-type-unit";
        CancellationToken token = TestContext.Current.CancellationToken;
        await using var fixture = new AspireIngestionPipelineFixture(
            EmbeddingProviderTestMode.GoogleFake, embeddingProviderSecret: null, trustedAdmission: true);
        fixture.EnableNativeResume();
        await fixture.InitializeAsync(token);
        IngestionIntegrationTestDriver driver = new(fixture);
        string tenantId = fixture.TrustedTenant;
        string caseId = await driver.CreateTenantAndCaseAsync(tenantId, cancellationToken: token);
        string otherCase = await driver.CreateCaseAsync(tenantId, cancellationToken: token);
        await driver.WaitForCaseProjectionAsync(tenantId, caseId, token);
        int sourcesRecovered = 0;
        await using ScriptedHttpServer source = await ScriptedHttpServer.StartAsync((request, _) =>
            ValueTask.FromResult(Volatile.Read(ref sourcesRecovered) == 1 && request.Path.Value is firstPath or secondPath
                ? ScriptedHttpResponse.Text($"Recovered content for {request.Path}.")
                : ScriptedHttpResponse.Text("not found", HttpStatusCode.NotFound)));
        string firstUri = source.GetUri(firstPath).AbsoluteUri;
        string secondUri = source.GetUri(secondPath).AbsoluteUri;
        string conflictedUri = source.GetUri("/conflicted.txt").AbsoluteUri;
        string[] sourceUris = [firstUri, secondUri, conflictedUri];
        List<string> originalWorkflows = [];
        foreach (string sourceUri in sourceUris)
        {
            UrlIngestionResponse accepted = await driver.PostUrlIngestionAsync(tenantId, caseId, sourceUri, token);
            originalWorkflows.Add(accepted.InstanceId);
        }

        await Task.WhenAll(originalWorkflows.Select(workflow =>
            driver.WaitForWorkflowRuntimeStatusAsync(tenantId, workflow, "Failed", cancellationToken: token)));
        FailedUnitsPage originalFailures = await driver.WaitForFailedUnitsPageAsync(
            tenantId, caseId, page => page.TotalCount == sourceUris.Length, cancellationToken: token);
        string firstId = originalFailures.Units.Single(unit => unit.SourceUri == firstUri).MemoryUnitId;
        string secondId = originalFailures.Units.Single(unit => unit.SourceUri == secondUri).MemoryUnitId;
        string conflictedId = originalFailures.Units.Single(unit => unit.SourceUri == conflictedUri).MemoryUnitId;
        string[] failedIds = [firstId, secondId, conflictedId];
        string[] targets = [firstId, missingId, conflictedId, erroredId, secondId];
        string route = $"/api/v1/tenants/{tenantId}/cases/{caseId}/failed-units/re-ingest";
        ReIngestRequest bulkRequest = new(targets);

        IDatabase redis = fixture.RedisConnection.GetDatabase();
        RedisKey[] inventoryKeys = sourceUris.Select(uri => (RedisKey)SourceInventoryStore.BuildKey(tenantId, uri)).ToArray();
        RedisValue[] originalInventory = await redis.StringGetAsync(inventoryKeys);
        string conflictedKey = PersistFailedUnitActivity.BuildHashKey(tenantId, conflictedId);
        HashEntry[] conflictedFields = await redis.HashGetAllAsync(conflictedKey);
        string failedIndex = PersistFailedUnitActivity.BuildSortedSetKey(tenantId, caseId);
        double? conflictedScore = await redis.SortedSetScoreAsync(failedIndex, conflictedId);
        conflictedScore.ShouldNotBeNull();

        using (HttpRequestMessage denied = new(HttpMethod.Post, route))
        {
            denied.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", AspireIngestionPipelineFixture.MintServerBearer("tenant-other-bulk-retry"));
            denied.Content = JsonContent.Create(bulkRequest, options: MemoriesJsonContext.Options);
            using HttpResponseMessage denial = await fixture.MemoriesClient.SendAsync(denied, token);
            denial.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await denial.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, token))
                .ShouldNotBeNull().Code.ShouldBe("TENANT_FORBIDDEN");
        }

        using (HttpResponseMessage wrongCase = await fixture.MemoriesClient.PostAsJsonAsync(
            $"/api/v1/tenants/{tenantId}/cases/{otherCase}/failed-units/re-ingest",
            new ReIngestRequest(failedIds), MemoriesJsonContext.Options, token))
        {
            wrongCase.StatusCode.ShouldBe(HttpStatusCode.OK);
            BulkReIngestionResponse result = (await wrongCase.Content.ReadFromJsonAsync<BulkReIngestionResponse>(
                MemoriesJsonContext.Options, token)).ShouldNotBeNull();
            (result.Scheduled, result.NotFound, result.Conflicted, result.Errored, result.Unsupported)
                .ShouldBe((0, failedIds.Length, 0, 0, 0));
            result.Units.ShouldBe(failedIds.Select(id => new ReIngestedUnitInfo(id, null, "not-found", "case mismatch")));
        }

        (await redis.StringGetAsync(inventoryKeys)).ShouldBe(originalInventory);
        (await redis.SortedSetLengthAsync(PersistFailedUnitActivity.BuildSortedSetKey(tenantId, otherCase))).ShouldBe(0);
        FailedUnitsPage untouched = await driver.WaitForFailedUnitsPageAsync(
            tenantId, caseId, page => page.TotalCount == failedIds.Length, cancellationToken: token);
        untouched.Units.ShouldBe(originalFailures.Units);

        // The AppHost uses a source admission fence for a real ownership conflict. The in-process
        // route test controls the competing claim at the registry's atomic remove boundary.
        SourceInventoryStore inventory = new(fixture.RedisConnection,
            new QueryCursorCodec(new EphemeralDataProtectionProvider(), nameof(RetryFailureIntegrationTests)));
        await inventory.FenceAsync(tenantId, conflictedUri, permanent: false, token);
        SourceInventoryPage fenced = await inventory.ReadAsync(tenantId, conflictedUri, cursor: null, pageSize: 10, token);
        fenced.AdmissionClosed.ShouldBeTrue();
        SourceInventoryEntry owner = fenced.Entries.ShouldHaveSingleItem();
        owner.CaseId.ShouldBe(caseId);
        owner.WorkflowInstanceId.ShouldBe(originalWorkflows[2]);
        owner.CandidateMemoryUnitId.ShouldBe(conflictedId);

        string erroredKey = PersistFailedUnitActivity.BuildHashKey(tenantId, erroredId);
        (await redis.StringSetAsync(erroredKey, failedKeyValue, when: When.NotExists)).ShouldBeTrue();
        try
        {
            Volatile.Write(ref sourcesRecovered, 1);
            using HttpResponseMessage response = await fixture.MemoriesClient.PostAsJsonAsync(
                route, bulkRequest, MemoriesJsonContext.Options, token);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            BulkReIngestionResponse bulk = (await response.Content.ReadFromJsonAsync<BulkReIngestionResponse>(
                MemoriesJsonContext.Options, token)).ShouldNotBeNull();
            (bulk.Scheduled, bulk.NotFound, bulk.Conflicted, bulk.Errored, bulk.Unsupported).ShouldBe((2, 1, 1, 1, 0));
            bulk.Units.Select(unit => unit.MemoryUnitId).ShouldBe(targets);
            bulk.Units.Select(unit => unit.Outcome).ShouldBe(["scheduled", "not-found", "conflict", "error", "scheduled"]);
            bulk.Units[1].ShouldBe(new ReIngestedUnitInfo(missingId, null, "not-found", null));
            bulk.Units[2].ShouldBe(new ReIngestedUnitInfo(conflictedId, null, "conflict", null));
            bulk.Units[3].NewWorkflowInstanceId.ShouldBeNull();
            bulk.Units[3].ErrorMessage.ShouldNotBeNull().ShouldContain("WRONGTYPE");

            string firstRetry = bulk.Units[0].NewWorkflowInstanceId.ShouldNotBeNull();
            string secondRetry = bulk.Units[4].NewWorkflowInstanceId.ShouldNotBeNull();
            originalWorkflows.ShouldNotContain(firstRetry);
            originalWorkflows.ShouldNotContain(secondRetry);
            firstRetry.ShouldNotBe(secondRetry);
            await Task.WhenAll(
                AssertIndexedRetryAsync(firstId, firstUri, firstRetry),
                AssertIndexedRetryAsync(secondId, secondUri, secondRetry));

            string[] indexedIds = [firstId, secondId];
            (await driver.ListRedisKeysAsync($"{IndexSchemaDefinitions.GetSyntacticKeyPrefix(tenantId)}*")).ShouldBe(
                indexedIds.Select(id => IndexSchemaDefinitions.BuildSyntacticKey(tenantId, id)).Order());
            (await driver.ListRedisKeysAsync($"{IndexSchemaDefinitions.GetSemanticKeyPrefix(tenantId)}*")).ShouldBe(
                indexedIds.Select(id => IndexSchemaDefinitions.BuildSemanticChunkKey(tenantId, id, sequence: 0)).Order());
            (await redis.SortedSetRangeByRankAsync(failedIndex)).ShouldBe([(RedisValue)conflictedId]);
            (await driver.ListRedisKeysAsync($"{tenantId}:failed-unit:*")).ShouldBe(new[] { conflictedKey, erroredKey }.Order());
            (await redis.HashGetAllAsync(conflictedKey)).OrderBy(field => field.Name.ToString(), StringComparer.Ordinal)
                .ShouldBe(conflictedFields.OrderBy(field => field.Name.ToString(), StringComparer.Ordinal));
            (await redis.SortedSetScoreAsync(failedIndex, conflictedId)).ShouldBe(conflictedScore);
            (await redis.StringGetAsync(erroredKey)).ShouldBe((RedisValue)failedKeyValue);
            SourceInventoryPage after = await inventory.ReadAsync(tenantId, conflictedUri, cursor: null, pageSize: 10, token);
            after.AdmissionClosed.ShouldBeTrue();
            after.Version.ShouldBe(fenced.Version);
            after.Entries.ShouldHaveSingleItem().ShouldBe(owner);

            using HttpClient dapr = fixture.CreateDaprSidecarClient(fixture.DaprSidecarHttpEndpoint);
            string actorId = Uri.EscapeDataString($"{tenantId}:{caseId}");
            CaseIngestionCounterState counter = (await dapr.GetFromJsonAsync<CaseIngestionCounterState>(
                $"/v1.0/actors/{nameof(CaseIngestionCounterActor)}/{actorId}/state/counterState", token)).ShouldNotBeNull();
            counter.AppliedTransitionSequences.ShouldNotBeNull().Keys.Order(StringComparer.Ordinal)
                .ShouldBe(originalWorkflows.Concat([firstRetry, secondRetry]).Order(StringComparer.Ordinal));
            (counter.Queued, counter.Extracting, counter.Embedding, counter.Indexing).ShouldBe((0, 0, 0, 0));
        }
        finally
        {
            await redis.KeyDeleteAsync(erroredKey);
        }

        async Task AssertIndexedRetryAsync(string unitId, string sourceUri, string workflowId)
        {
            string payload = await driver.WaitForWorkflowRuntimeStatusAsync(tenantId, workflowId, "Completed", cancellationToken: token);
            IngestionWorkflowStatus status = JsonSerializer.Deserialize<IngestionWorkflowStatus>(payload, MemoriesJsonContext.Options).ShouldNotBeNull();
            status.MemoryUnitId.ShouldBe(unitId);
            MemoryUnit indexed = await driver.WaitForMemoryUnitAsync(
                tenantId, caseId, unitId, unit => unit.Status == MemoryUnitStatus.Indexed, cancellationToken: token);
            indexed.SourceUri.ShouldBe(sourceUri);
            indexed.Content.ShouldContain("Recovered content");
        }
    }

    [Fact]
    public async Task CounterActor_TracksConcurrentInflightWorkflows()
    {
        await using var fixture = new AspireIngestionPipelineFixture();
        await fixture.InitializeAsync(TestContext.Current.CancellationToken);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(CounterStageBarrierWorker.ObservationSeconds));
        CancellationToken token = deadline.Token;
        var driver = new IngestionIntegrationTestDriver(fixture);
        string tenant = $"tenant-stage-{Guid.NewGuid():N}";
        string caseId = await driver.CreateTenantAndCaseAsync(tenant, cancellationToken: token);
        await driver.WaitForCaseProjectionAsync(tenant, caseId, token);
        string queued = $"queued-{Guid.NewGuid():N}";
        string[] embeddings = [$"embed-{Guid.NewGuid():N}", $"embed-{Guid.NewGuid():N}", $"embed-{Guid.NewGuid():N}"];
        string[] extractions = [$"extract-{Guid.NewGuid():N}", $"extract-{Guid.NewGuid():N}"];
        var worker = await CounterStageBarrierWorker.StartAsync(fixture, queued, embeddings, token);
        TaskCompletionSource releaseExtraction = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<CancellationToken> firstExtraction = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<CancellationToken> secondExtraction = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ScriptedHttpServer? source = null;
        bool failed = false;
        IDatabase redis = fixture.RedisConnection.GetDatabase();
        var submitted = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
        Dictionary<string, string> expectedStages = new(StringComparer.Ordinal)
        {
            [queued] = "queued",
            [extractions[0]] = "extracting",
            [extractions[1]] = "extracting",
            [embeddings[0]] = "embedding",
            [embeddings[1]] = "embedding",
            [embeddings[2]] = "embedding",
        };
        try
        {
            source = await ScriptedHttpServer.StartAsync(async (request, requestToken) =>
            {
                TaskCompletionSource<CancellationToken>? arrival = request.Path.Value switch
                {
                    "/extract-first.txt" => firstExtraction,
                    "/extract-second.txt" => secondExtraction,
                    _ => null,
                };
                if (arrival is not null)
                {
                    arrival.TrySetResult(requestToken);
                    await releaseExtraction.Task.WaitAsync(requestToken);
                }

                return ScriptedHttpResponse.Text($"Source content for {request.Path}.");
            });

            await Task.WhenAll(embeddings.Select((id, index) => ScheduleAsync(id, $"/embed-{index}.txt")));
            await worker.EmbeddingsEntered.WaitAsync(token);
            await Task.WhenAll(
                ScheduleAsync(extractions[0], "/extract-first.txt"),
                ScheduleAsync(extractions[1], "/extract-second.txt"));
            CancellationToken[] heldRequests = await Task.WhenAll(firstExtraction.Task, secondExtraction.Task).WaitAsync(token);
            await ScheduleAsync(queued, "/queued.txt");
            await worker.QueuedEntered.WaitAsync(token);

            // The six activities stay blocked until both observation surfaces have been sampled.
            await Task.WhenAll(expectedStages.Select(async entry =>
            {
                WorkflowState state = await worker.Workflows.GetWorkflowStateAsync(entry.Key, true, token);
                state.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Running);
                state.ReadCustomStatusAs<string>().ShouldBe(entry.Value);
            }));

            string statusRoute = $"/api/v1/tenants/{tenant}/cases/{caseId}/status";
            CaseStatusDetail api = (await fixture.MemoriesClient.GetFromJsonAsync<CaseStatusDetail>(
                statusRoute, MemoriesJsonContext.Options, token)).ShouldNotBeNull();
            (api.TenantId, api.Id).ShouldBe((tenant, caseId));
            (api.QueuedCount, api.ExtractingCount, api.EmbeddingCount, api.IndexingCount).ShouldBe((1, 2, 3, 0));

            using HttpClient dapr = fixture.CreateDaprSidecarClient(fixture.DaprSidecarHttpEndpoint);
            string actorId = Uri.EscapeDataString($"{tenant}:{caseId}");
            string actorStateRoute = $"/v1.0/actors/{nameof(CaseIngestionCounterActor)}/{actorId}/state/counterState";
            CaseIngestionCounterState stored = (await dapr.GetFromJsonAsync<CaseIngestionCounterState>(
                actorStateRoute, token)).ShouldNotBeNull();
            (stored.Queued, stored.Extracting, stored.Embedding, stored.Indexing).ShouldBe((1, 2, 3, 0));
            stored.AppliedTransitionSequences.ShouldNotBeNull().OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .ShouldBe(expectedStages.Select(entry => new KeyValuePair<string, int>(entry.Key, entry.Value switch
                {
                    "queued" => 1,
                    "extracting" => 2,
                    _ => 3,
                })).OrderBy(entry => entry.Key, StringComparer.Ordinal));
            await AssertTrackedAsync(present: true, expectedStages.Keys, token);
            heldRequests.ShouldAllBe(request => !request.IsCancellationRequested);

            ReleaseAll();
            await Task.WhenAll(expectedStages.Keys.Select(async id =>
            {
                WorkflowState completed = await worker.Workflows.WaitForWorkflowCompletionAsync(id, true, token);
                completed.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Completed);
                WorkflowState state = (await worker.WorkflowStates.GetWorkflowStateAsync(id, true, token)).ShouldNotBeNull();
                state.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Completed);
                IngestionResult output = state.ReadOutputAs<IngestionResult>().ShouldNotBeNull();
                output.MemoryUnitId.ShouldBe(id);
                output.Status.ShouldBe(MemoryUnitStatus.Indexed);
                _ = await driver.WaitForMemoryUnitAsync(
                    tenant, caseId, id, unit => unit.Status == MemoryUnitStatus.Indexed, cancellationToken: token);
            }));

            CaseIngestionCounterState drained = (await dapr.GetFromJsonAsync<CaseIngestionCounterState>(
                actorStateRoute, token)).ShouldNotBeNull();
            (drained.Queued, drained.Extracting, drained.Embedding, drained.Indexing).ShouldBe((0, 0, 0, 0));
            drained.AppliedTransitionSequences.ShouldNotBeNull().OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .ShouldBe(expectedStages.Keys.Order(StringComparer.Ordinal).Select(id => new KeyValuePair<string, int>(id, 5)));
            await AssertTrackedAsync(present: false, expectedStages.Keys, token);
            CaseStatusDetail final = (await fixture.MemoriesClient.GetFromJsonAsync<CaseStatusDetail>(
                statusRoute, MemoriesJsonContext.Options, token)).ShouldNotBeNull();
            (final.QueuedCount, final.ExtractingCount, final.EmbeddingCount, final.IndexingCount).ShouldBe((0, 0, 0, 0));
            final.IndexedCount.ShouldBe(expectedStages.Count);
        }
        catch
        {
            failed = true;
            ReleaseAll();
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(CounterStageBarrierWorker.CleanupSeconds));
            try
            {
                await worker.DrainOwnedWorkflowsAsync(tenant, caseId, submitted.Keys, cleanup.Token);
                await AssertTrackedAsync(present: false, submitted.Keys, cleanup.Token);
            }
            catch (Exception exception)
            {
                TestContext.Current.SendDiagnosticMessage($"Counter-stage cleanup failed: {exception.Message}");
            }

            throw;
        }
        finally
        {
            ReleaseAll();
            try
            {
                if (source is not null)
                {
                    await DisposeOwnedAsync(source);
                }
            }
            finally
            {
                await DisposeOwnedAsync(worker);
            }
        }

        Task AssertTrackedAsync(bool present, IEnumerable<string> ids, CancellationToken cancellationToken) => Task.WhenAll(ids.Select(async id =>
        {
            RedisValue member = RedisIngestionWorkflowInFlightRegistry.CreateMember(tenant, id);
            RedisValue lookup = await redis.HashGetAsync(RedisIngestionWorkflowInFlightRegistry.InstanceMemberLookupKey, id).WaitAsync(cancellationToken);
            double? score = await redis.SortedSetScoreAsync(RedisIngestionWorkflowInFlightRegistry.RegistryKey, member).WaitAsync(cancellationToken);
            lookup.ShouldBe(present ? member : RedisValue.Null);
            score.HasValue.ShouldBe(present);
        }));

        Task<string> ScheduleAsync(string id, string path)
        {
            submitted.TryAdd(id, 0);
            return worker.Scheduler.ScheduleAsync(id, new IngestionInput
            {
                TenantId = tenant,
                CaseId = caseId,
                SourceUri = (source ?? throw new InvalidOperationException("The scripted source has not started.")).GetUri(path).AbsoluteUri,
                SourceType = SourceType.Url,
                ContentType = "text/plain",
                IngestedBy = "integration@test.local",
            }, token);
        }

        async Task DisposeOwnedAsync(IAsyncDisposable resource)
        {
            try
            {
                await resource.DisposeAsync();
            }
            catch (Exception exception) when (failed)
            {
                TestContext.Current.SendDiagnosticMessage($"Counter-stage teardown failed: {exception.Message}");
            }
        }

        void ReleaseAll()
        {
            releaseExtraction.TrySetResult();
            worker.Release();
        }
    }
}
