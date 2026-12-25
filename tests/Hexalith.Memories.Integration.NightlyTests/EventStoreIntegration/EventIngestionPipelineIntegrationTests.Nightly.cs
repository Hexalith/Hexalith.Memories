// <copyright file="EventIngestionPipelineIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.EventStoreIntegration;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using NFalkorDB;

using NRedisStack.RedisStackCommands;

using Shouldly;

using StackExchange.Redis;

using RedisQuery = NRedisStack.Search.Query;

/// <summary>Contains the nightly integration cases for EventIngestionPipelineIntegrationTests.</summary>
public sealed partial class EventIngestionPipelineIntegrationTests
{
    private static readonly TimeSpan VectorProbeInterval = TimeSpan.FromMilliseconds(20);

    [Fact]
    [Trait("Category", "IntegrationSlow")]
    public async Task PublishViaDaprPubSub_IndexesRawAndNaturalLanguageEmbeddingsWithinSevenSeconds()
    {
        string tenantId = _fixture.EventStoreMappedTenantId;
        _ = await _fixture.ProvisionActiveTenantAsync(tenantId, cancellationToken: TestContext.Current.CancellationToken);
        using HttpClient daprClient = _fixture.CreateScopedPublisherClient();
        await VerifyDualEmbeddingAsync(daprClient, tenantId, TimeSpan.FromSeconds(7));
    }

    /// <summary>Measures raw and natural-language vector visibility in the disposable Dapr conversation topology.</summary>
    [Fact]
    [Trait("Category", "IntegrationSlow")]
    public async Task PublishViaDaprPubSub_MeetsDualEmbeddingFreshnessPercentiles()
    {
        const int SampleCount = 50;
        string tenantId = _fixture.EventStoreMappedTenantId;
        _ = await _fixture.ProvisionActiveTenantAsync(tenantId, cancellationToken: TestContext.Current.CancellationToken);
        using HttpClient daprClient = _fixture.CreateScopedPublisherClient();
        TimeSpan sampleTimeout = TimeSpan.FromSeconds(15);
        double[] elapsedMilliseconds = new double[SampleCount];
        for (int i = 0; i < elapsedMilliseconds.Length; i++)
        {
            elapsedMilliseconds[i] = await VerifyDualEmbeddingAsync(daprClient, tenantId, sampleTimeout);
        }

        Array.Sort(elapsedMilliseconds);
        double median = elapsedMilliseconds[(int)Math.Ceiling(SampleCount * 0.50) - 1];
        double p95 = elapsedMilliseconds[(int)Math.Ceiling(SampleCount * 0.95) - 1];
        string summary = FormattableString.Invariant(
            $"Redis vector visibility with Dapr Conversation echo, samples={SampleCount}, p50={median:F1} ms, p95={p95:F1} ms, max={elapsedMilliseconds[^1]:F1} ms");
        int underOneSecond = elapsedMilliseconds.Count(static value => value < 1000);
        int underFourSeconds = elapsedMilliseconds.Count(static value => value < 4000);
        int underSevenSeconds = elapsedMilliseconds.Count(static value => value < 7000);
        string histogram = $"Histogram: <1 s={underOneSecond}, 1–<4 s={underFourSeconds - underOneSecond}, "
            + $"4–<7 s={underSevenSeconds - underFourSeconds}, >=7 s={SampleCount - underSevenSeconds}";
        TestContext.Current.TestOutputHelper?.WriteLine(summary);
        TestContext.Current.TestOutputHelper?.WriteLine(histogram);
        median.ShouldBeLessThan(4000, summary);
        p95.ShouldBeLessThan(7000, summary);
    }

    /// <summary>Measures one CloudEvent at a time from Dapr publication to tenant-scoped syntactic visibility.</summary>
    [Fact]
    [Trait("Category", "IntegrationSlow")]
    public async Task SingleDaprEventsMeetSyntacticFreshnessMedian()
    {
        const int SampleCount = 20;
        const string Subject = "claim-freshness";
        string tenantId = await _fixture.ProvisionActiveTenantAsync(_fixture.EventStoreMappedTenantId);
        using HttpClient daprClient = _fixture.CreateScopedPublisherClient();
        CancellationToken token = TestContext.Current.CancellationToken;
        JsonElement[]? subscriptions = await _fixture.MemoriesClient.GetFromJsonAsync<JsonElement[]>("/dapr/subscribe", token);
        JsonElement subscription = subscriptions.ShouldNotBeNull().ShouldHaveSingleItem();
        subscription.GetProperty("pubsubName").GetString().ShouldBe(AspireIngestionPipelineFixture.PubSubComponent);
        subscription.GetProperty("topic").GetString().ShouldBe(BrokerTopic);
        subscription.GetProperty("route").GetString().ShouldBe("events/ingest");

        double[] samples = new double[SampleCount];

        for (int i = 0; i < samples.Length; i++)
        {
            string eventId = $"evt-freshness-{Guid.NewGuid():N}";
            string marker = $"freshness{Guid.NewGuid():N}";
            string envelope = BuildCloudEvent(_fixture.EventStoreMappedSourcePrefix, eventId, Subject, marker);
            long publishStarted = Stopwatch.GetTimestamp();
            await PublishCloudEventAsync(daprClient, envelope, token);
            ScoredResult hit = await WaitForFreshnessHitAsync(tenantId, marker, Subject, eventId, token);
            samples[i] = Stopwatch.GetElapsedTime(publishStarted).TotalMilliseconds;

            // End the sample at search visibility, but finish this workflow before publishing the next event.
            await WaitForWorkflowCompletionAsync(tenantId, hit.MemoryUnitId);
            string dedupKey = DedupKeyBuilder.BuildKey(tenantId, hit.CaseId.ShouldNotBeNull(), eventId);
            (await WaitForDedupResolutionAsync(dedupKey)).ShouldBe(hit.MemoryUnitId);
        }

        Array.Sort(samples);
        double p50 = samples[(int)Math.Ceiling(SampleCount * 0.50) - 1];
        double p95 = samples[(int)Math.Ceiling(SampleCount * 0.95) - 1];
        string summary = FormattableString.Invariant(
            $"Dapr publication to tenant syntactic search, samples={SampleCount}, p50={p50:F1} ms (required <3000 ms), p95={p95:F1} ms (observed {(p95 < 5000 ? "below" : "at or above")} 5000 ms), max={samples[^1]:F1} ms");
        TestContext.Current.TestOutputHelper?.WriteLine(summary);
        p50.ShouldBeLessThan(3_000, summary);
    }

    private async Task<ScoredResult> WaitForFreshnessHitAsync(
        string tenantId, string marker, string subject, string eventId, CancellationToken token)
    {
        string query = $"/api/v1/search?tenantId={Uri.EscapeDataString(tenantId)}&axis=syntactic&query={Uri.EscapeDataString(marker)}";
        string filtered = $"{query}&subject={Uri.EscapeDataString(subject)}";
        HttpStatusCode? lastStatus = null;
        string? lastBody = null;
        long start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start) < SearchTimeout)
        {
            using HttpResponseMessage response = await _fixture.MemoriesClient.GetAsync(filtered, token);
            lastStatus = response.StatusCode;
            lastBody = await response.Content.ReadAsStringAsync(token);
            if (response.IsSuccessStatusCode
                && JsonSerializer.Deserialize<SearchResult>(lastBody, MemoriesJsonContext.Options) is { } result
                && result.Results.Any(hit => hit.SourceUri == eventId))
            {
                return result.Results.ShouldHaveSingleItem();
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), token);
        }

        using HttpResponseMessage diagnostic = await _fixture.MemoriesClient.GetAsync(query, token);
        string unfiltered = await diagnostic.Content.ReadAsStringAsync(token);
        throw new TimeoutException($"No filtered search hit for event '{eventId}' after {SearchTimeout}. "
            + $"Last filtered status={lastStatus}, body={lastBody}. Unfiltered status={diagnostic.StatusCode}, body={unfiltered}");
    }

    private async Task<double> VerifyDualEmbeddingAsync(HttpClient daprClient, string tenantId, TimeSpan timeout)
    {
        string eventId = $"evt-dual-{Guid.NewGuid():N}";
        string marker = $"dual{Guid.NewGuid():N}";
        const string Subject = "claim-dual-embedding";
        using var indexBudget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        indexBudget.CancelAfter(timeout);
        CancellationToken token = indexBudget.Token;
        IDatabase redis = _fixture.RedisConnection.GetDatabase();
        long publishStarted = Stopwatch.GetTimestamp();
        await PublishEventViaDaprAsync(daprClient, eventId, Subject, marker, token);
        (string caseId, string memoryUnitId) = await WaitForVectorCandidateAsync(redis, tenantId, eventId, token);
        string rawKey = IndexSchemaDefinitions.BuildSemanticChunkKey(tenantId, memoryUnitId, 0);
        string descriptionKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, memoryUnitId);
        string rawIndex = IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId);
        string descriptionIndex = IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId);
        var searchCommands = redis.FT();
        RedisValue[] names = ["tenantId", "memoryUnitId", "caseId", "embedding", "embeddingDimensions", "naturalLanguageDescription", "descriptionOrigin"];
        RedisValue[] raw;
        RedisValue[] description;
        double visibilityMilliseconds;
        while (true)
        {
            Task<RedisValue[]> rawRead = redis.HashGetAsync(rawKey, names);
            Task<RedisValue[]> descriptionRead = redis.HashGetAsync(descriptionKey, names);
            RedisValue[][] hashes = await Task.WhenAll(rawRead, descriptionRead).WaitAsync(token);
            raw = hashes[0];
            description = hashes[1];
            if ((byte[]?)raw[3] is { Length: > 0 } rawVector && (byte[]?)description[3] is { Length: > 0 } descriptionVector)
            {
                var rawSearch = searchCommands.SearchAsync(rawIndex, BuildVectorProbe(rawKey, rawVector));
                var descriptionSearch = searchCommands.SearchAsync(descriptionIndex, BuildVectorProbe(descriptionKey, descriptionVector));
                var indexed = await Task.WhenAll(rawSearch, descriptionSearch).WaitAsync(token);
                if (indexed[0].TotalResults > 0 && indexed[1].TotalResults > 0)
                {
                    visibilityMilliseconds = Stopwatch.GetElapsedTime(publishStarted).TotalMilliseconds;
                    indexed[0].Documents.ShouldHaveSingleItem().Id.ShouldBe(rawKey);
                    indexed[1].Documents.ShouldHaveSingleItem().Id.ShouldBe(descriptionKey);
                    break;
                }
            }

            await Task.Delay(VectorProbeInterval, token);
        }

        foreach (RedisValue[] hash in new[] { raw, description })
        {
            hash[0].ToString().ShouldBe(tenantId);
            hash[1].ToString().ShouldBe(memoryUnitId);
            hash[2].ToString().ShouldBe(caseId);
            int dimensions = (int)hash[4];
            dimensions.ShouldBeGreaterThan(0);
            ((byte[]?)hash[3]).ShouldNotBeNull().Length.ShouldBe(dimensions * sizeof(float));
        }

        raw[5].IsNull.ShouldBeTrue();
        description[5].ToString().ShouldNotBeNullOrWhiteSpace();
        description[6].ToString().ShouldBe("ai");

        SearchResult search = await WaitForSearchAsync(tenantId, marker, Subject, eventId, memoryUnitId, token);
        ScoredResult unit = search.Results.Where(hit => hit.SourceUri == eventId).ShouldHaveSingleItem();
        unit.MemoryUnitId.ShouldBe(memoryUnitId);
        unit.CaseId.ShouldBe(caseId);

        string workflow = Uri.EscapeDataString(memoryUnitId);
        (await WaitForDedupResolutionAsync(DedupKeyBuilder.BuildKey(tenantId, caseId, eventId))).ShouldBe(memoryUnitId);
        using HttpClient receiver = _fixture.CreateDaprSidecarClient(_fixture.DaprSidecarHttpEndpoint);
        while (true)
        {
            JsonElement state = await receiver.GetFromJsonAsync<JsonElement>(
                $"/v1.0/workflows/dapr/{workflow}", token);
            if (string.Equals(state.GetProperty("runtimeStatus").GetString(), "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                string output = state.GetProperty("properties").GetProperty("dapr.workflow.output").GetString().ShouldNotBeNull();
                IngestionResult result = JsonSerializer.Deserialize<IngestionResult>(output, MemoriesJsonContext.Options).ShouldNotBeNull();
                result.MemoryUnitId.ShouldBe(memoryUnitId);
                result.NaturalLanguageEmbeddingStatus.ShouldBe(NaturalLanguageEmbeddingStatus.Indexed);
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), token);
        }

        // Graph and semantic activities complete independently before the workflow completes.
        var graph = new FalkorDB(_fixture.FalkorDbConnection.GetDatabase()).SelectGraph(tenantId);
        ResultSet graphResult = await graph.QueryAsync(
            "MATCH (unit:MemoryUnit {id: $id}) RETURN unit.isStub AS isStub",
            new Dictionary<string, object> { ["id"] = memoryUnitId }).WaitAsync(token);
        graphResult.ShouldHaveSingleItem().GetValue<bool>("isStub").ShouldBeFalse();
        return visibilityMilliseconds;
    }

    private static async Task<(string CaseId, string MemoryUnitId)> WaitForVectorCandidateAsync(
        IDatabase redis,
        string tenantId,
        string eventId,
        CancellationToken token)
    {
        // The workflow records its generated identity before embedding and index fan-out.
        string inventoryKey = SourceInventoryStore.BuildKey(tenantId, eventId);
        while (true)
        {
            RedisValue data = await redis.StringGetAsync(inventoryKey).WaitAsync(token);
            if (data.HasValue)
            {
                SourceInventorySnapshot snapshot = JsonSerializer
                    .Deserialize<SourceInventorySnapshot>(data.ToString(), JsonSerializerOptions.Web).ShouldNotBeNull();
                snapshot.TenantId.ShouldBe(tenantId);
                snapshot.SourceUri.ShouldBe(eventId);
                SourceInventoryEntry entry = snapshot.Entries.ShouldNotBeNull().ShouldHaveSingleItem();
                if (entry.CandidateMemoryUnitId is { } unitId)
                {
                    entry.WorkflowInstanceId.ShouldBe(unitId);
                    return (entry.CaseId, unitId);
                }
            }

            await Task.Delay(VectorProbeInterval, token);
        }
    }

    private static RedisQuery BuildVectorProbe(string key, byte[] vector)
        => new RedisQuery("*=>[KNN 1 @embedding $vector AS score]")
            .LimitKeys([key]).ReturnFields("score").AddParam("vector", vector).Limit(0, 1).Dialect(2);

    [Fact]
    [Trait("Category", "IntegrationSlow")]
    public async Task ScopedPublish_ShouldIndexMemoryUnitAndRespectExactSubjectFilter()
    {
        string tenantId = _fixture.EventStoreMappedTenantId;
        _ = await _fixture.ProvisionActiveTenantAsync(tenantId, cancellationToken: TestContext.Current.CancellationToken);

        string eventId = $"evt-{Guid.NewGuid():N}";
        string marker = $"eventmark{Guid.NewGuid().ToString("N")[..8]}";
        string indexedText = $"claim event content {marker}";
        const string searchQuery = "claim event";
        const string subject = "claim-42";
        string envelope = $$"""
            {
              "specversion": "1.0",
              "id": "{{eventId}}",
              "source": "{{_fixture.EventStoreMappedSourcePrefix}}/submitted",
              "type": "MyApp.Claims.ClaimSubmittedV2",
              "subject": "{{subject}}",
              "time": "{{DateTimeOffset.UtcNow:o}}",
              "data": {
                "summary": "{{indexedText}}",
                "amount": 100
              }
            }
            """;

        using HttpClient broker = _fixture.CreateScopedPublisherClient();
        CancellationToken token = TestContext.Current.CancellationToken;
        await PublishCloudEventAsync(broker, envelope, token);
        SearchResult initial = await WaitForSearchAsync(tenantId, searchQuery, subject, eventId);
        string caseId = initial.Results.ShouldHaveSingleItem().CaseId.ShouldNotBeNull();
        string memoryUnitId = initial.Results.ShouldHaveSingleItem().MemoryUnitId;
        await WaitForWorkflowCompletionAsync(tenantId, memoryUnitId);
        (await WaitForDedupResolutionAsync(EventStoreDedupKey.Build(tenantId, caseId, eventId))).ShouldBe(memoryUnitId);
        MemoryUnit indexed = await WaitForMemoryUnitAsync(tenantId, caseId, memoryUnitId);
        indexed.Status.ShouldBe(MemoryUnitStatus.Indexed);
        indexed.Content.ShouldContain(indexedText, Shouldly.Case.Sensitive);
        indexed.Metadata.ShouldContainKey("cloudevent.subject");
        indexed.Metadata["cloudevent.subject"].Value.ShouldBe(subject);
        RedisValue indexedSubject = await _fixture.RedisConnection
            .GetDatabase()
            .HashGetAsync($"{tenantId}:mu:{memoryUnitId}", "cloudeventSubject");
        indexedSubject.ToString().ShouldBe(subject);

        SearchResult matching = await WaitForSearchAsync(tenantId, searchQuery, subject, eventId, memoryUnitId);
        matching.Results.ShouldNotBeEmpty();
        matching.Results.ShouldContain(r => string.Equals(r.SourceUri, eventId, StringComparison.Ordinal));

        using HttpResponseMessage wrongSubjectResponse = await _fixture.MemoriesClient.GetAsync(
            $"/api/v1/search?tenantId={Uri.EscapeDataString(tenantId)}&axis=syntactic&query={Uri.EscapeDataString(searchQuery)}&subject=claim-999");
        wrongSubjectResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        SearchResult? wrongSubject = await wrongSubjectResponse.Content.ReadFromJsonAsync<SearchResult>(MemoriesJsonContext.Options);
        wrongSubject.ShouldNotBeNull();
        wrongSubject!.Results.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "IntegrationSlow")]
    public async Task PublishViaDaprPubSub_ShouldBecomeSearchableWithinFiveSeconds_AndIgnoreDuplicateReplay()
    {
        string tenantId = _fixture.EventStoreMappedTenantId;
        _ = await _fixture.ProvisionActiveTenantAsync(tenantId, cancellationToken: TestContext.Current.CancellationToken);

        string eventId = $"evt-dapr-{Guid.NewGuid():N}";
        string marker = $"daprmark{Guid.NewGuid().ToString("N")[..8]}";
        string firstText = $"dapr claim content {marker}";
        const string firstQuery = "dapr claim";
        string duplicateText = $"duplicate claim content {marker}";
        string duplicateQuery = $"duplicate claim {marker}";
        const string subject = "claim-42";

        using HttpClient daprClient = _fixture.CreateScopedPublisherClient();

        Stopwatch freshness = Stopwatch.StartNew();
        await PublishEventViaDaprAsync(daprClient, eventId, subject, firstText);

        SearchResult firstMatch = await WaitForSearchAsync(tenantId, firstQuery, subject, eventId);
        freshness.Stop();

        freshness.Elapsed.ShouldBeLessThanOrEqualTo(
            FreshnessTimeout,
            $"Dapr pub/sub publish path should surface searchable results within {FreshnessTimeout}.");
        firstMatch.TotalCount.ShouldBeGreaterThan(0);
        firstMatch.Results.ShouldContain(result => string.Equals(result.SourceUri, eventId, StringComparison.Ordinal));

        await PublishEventViaDaprAsync(daprClient, eventId, subject, duplicateText);
        await AssertNoSearchMatchWithinAsync(tenantId, duplicateQuery, subject, FreshnessTimeout);
    }
}
