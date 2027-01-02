// <copyright file="EventIngestionPipelineIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.EventStoreIntegration;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Workflow;
using Dapr.Workflow.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.IntegrationTests.Fixtures;

using Shouldly;

using StackExchange.Redis;

/// <summary>Qualifies broker intake through a scoped publisher, authenticated callback and committed tenant proof.</summary>
[Collection(nameof(TrustedInternalAdmissionIntegrationCollection))]
[Trait("Category", "Integration")]
public sealed partial class EventIngestionPipelineIntegrationTests : IClassFixture<PubSubAspireIngestionPipelineFixture>
{
    internal const string BrokerTopic = AspireIngestionPipelineFixture.PubSubTopic;

    private static readonly TimeSpan FreshnessTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WorkflowTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan SearchTimeout = TimeSpan.FromSeconds(30);

    private readonly AspireIngestionPipelineFixture _fixture;

    /// <summary>Initializes a new instance of the <see cref="EventIngestionPipelineIntegrationTests"/> class.</summary>
    /// <param name="fixture">Shared pub/sub-enrolled Aspire topology fixture.</param>
    public EventIngestionPipelineIntegrationTests(PubSubAspireIngestionPipelineFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _fixture = fixture.Pipeline;
    }

    [Fact]
    public async Task BrokerRefusesForeignDeclarationBeforeAnyTenantEffectAndOnlyAdmitsTheChannelTenant()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string admitted = await _fixture.ProvisionActiveTenantAsync(_fixture.EventStoreMappedTenantId, cancellationToken: token);
        string other = await _fixture.ProvisionActiveTenantAsync(_fixture.EventStoreRestoreTenantId, cancellationToken: token);
        using HttpClient broker = _fixture.CreateScopedPublisherClient();
        using HttpClient unknown = _fixture.CreateTrustedInvocationClient(allowlisted: false);
        using var untrustedHttp = new HttpClient { BaseAddress = _fixture.MemoriesClient.BaseAddress };
        IDatabase redis = _fixture.RedisConnection.GetDatabase();
        await using DaprWorkflowClient workflows = _fixture.CreateWorkflowClient();
        RedisServerException rejectedWrite = await Should.ThrowAsync<RedisServerException>(
            () => _fixture.PubSubBrokerObserver.StreamAddAsync(BrokerTopic, "probe", "denied"));
        rejectedWrite.Message.ShouldContain("NOPERM");

        string deniedEventId = $"evt-isolated-denied-{Guid.NewGuid():N}";
        string eventId = $"evt-isolated-{Guid.NewGuid():N}";
        string marker = $"isolated{Guid.NewGuid():N}";
        const string Subject = "isolated-claim";
        string envelope = BuildCloudEvent(_fixture.EventStoreRestoreSourcePrefix, eventId, Subject, marker);
        string deniedOrdinary = BuildCloudEvent(_fixture.EventStoreRestoreSourcePrefix, deniedEventId, Subject, $"denied{Guid.NewGuid():N}");
        string foreign = deniedOrdinary.Insert(1, $$""" "tenantid":"{{other}}", """);
        string curatedId = $"curated-{Guid.NewGuid():N}";
        string curated = CuratedEnvelope(admitted);
        string foreignCurated = CuratedEnvelope(other);

        string CuratedEnvelope(string tenant) => $$"""
            {"specversion":"1.0","id":"{{curatedId}}","source":"foreign-module","type":"SearchIndexEntryChanged",
             "data":{"tenantId":"{{tenant}}","aggregateId":"{{curatedId}}","text":"curated control"} }
            """;

        string[] admittedBefore = Snapshot(admitted);
        string[] otherBefore = Snapshot(other);
        string[] workflowsBefore = await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, token);

        using (var body = new StringContent(envelope, Encoding.UTF8, "application/cloudevents+json"))
        using (HttpResponseMessage denied = await unknown.PostAsync(
            $"/v1.0/publish/{AspireIngestionPipelineFixture.PubSubComponent}/{BrokerTopic}", body, token))
        {
            denied.IsSuccessStatusCode.ShouldBeFalse();
        }

        using (var body = new StringContent(envelope, Encoding.UTF8, "application/cloudevents+json"))
        using (HttpResponseMessage denied = await broker.PostAsync(_fixture.TrustedInvocationPath("/events/ingest"), body, token))
        {
            denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using (var body = new StringContent(envelope, Encoding.UTF8, "application/cloudevents+json"))
        using (HttpResponseMessage denied = await untrustedHttp.PostAsync("/events/ingest", body, token))
        {
            denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        int logStart = _fixture.GetLogEntriesSince(0).Count;
        await PublishCloudEventAsync(broker, foreign, token);
        await PublishCloudEventAsync(broker, foreignCurated, token);
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            deadline.CancelAfter(SearchTimeout);
            while (_fixture.GetLogEntriesSince(logStart).Count(entry =>
                entry.Message.Contains("tenant-declaration-mismatch", StringComparison.Ordinal)) < 2)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), deadline.Token);
            }
        }

        Snapshot(admitted).ShouldBe(admittedBefore);
        Snapshot(other).ShouldBe(otherBefore);
        (await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, token)).ShouldBe(workflowsBefore);
        (await redis.KeyExistsAsync($"{admitted}:mu:{curatedId}")).ShouldBeFalse();
        (await redis.KeyExistsAsync($"{other}:mu:{curatedId}")).ShouldBeFalse();

        await PublishCloudEventAsync(broker, envelope, token);
        SearchResult search = await WaitForSearchAsync(_fixture.MemoriesClient, admitted, marker, Subject, eventId, cancellationToken: token);
        ScoredResult hit = search.Results.ShouldHaveSingleItem();
        string instanceId = hit.MemoryUnitId;
        CaseAndMemoryUnitIdentifierValidator.IsValid(instanceId).ShouldBeTrue();
        await WaitForWorkflowCompletionAsync(admitted, instanceId);
        string[] workflowsAfter = await AspireIngestionPipelineFixture.SnapshotWorkflowIdsAsync(workflows, token);
        workflowsBefore.ShouldNotContain(instanceId);
        workflowsAfter.ShouldContain(instanceId);
        WorkflowState completed = await workflows.GetWorkflowStateAsync(instanceId, getInputsAndOutputs: true, token);
        completed.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Completed);
        completed.ReadOutputAs<IngestionResult>().ShouldNotBeNull().MemoryUnitId.ShouldBe(hit.MemoryUnitId);
        (await redis.KeyExistsAsync($"{admitted}:mu:{hit.MemoryUnitId}")).ShouldBeTrue();
        Snapshot(admitted).ShouldNotBe(admittedBefore);
        Snapshot(other).ShouldBe(otherBefore);

        await PublishCloudEventAsync(broker, curated, token);
        string curatedKey = $"{admitted}:mu:{curatedId}";
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            deadline.CancelAfter(SearchTimeout);
            while (!await redis.KeyExistsAsync(curatedKey).WaitAsync(deadline.Token))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), deadline.Token);
            }
        }

        (await redis.HashGetAsync(curatedKey, "tenantId")).ToString().ShouldBe(admitted);
        Snapshot(other).ShouldBe(otherBefore);

        string[] Snapshot(string tenant)
            => [.. _fixture.RedisConnection.GetServer(_fixture.RedisConnection.GetEndPoints()[0])
                .Keys(pattern: $"*{tenant}*")
                .Where(key => key.ToString().Contains(":case:", StringComparison.Ordinal)
                    || key.ToString().Contains(":mu:", StringComparison.Ordinal)
                    || key.ToString().Contains(":eventstore:", StringComparison.Ordinal)
                    || key.ToString().Contains("dedup:", StringComparison.Ordinal))
                .OrderBy(key => key.ToString(), StringComparer.Ordinal)
                .Select(key => $"{key}={Convert.ToHexString(SHA256.HashData((byte[]?)redis.Execute("DUMP", key) ?? []))}")];
    }

    private async Task WaitForWorkflowCompletionAsync(string tenantId, string instanceId)
    {
        Stopwatch timeout = Stopwatch.StartNew();
        string lastPayload = string.Empty;
        while (timeout.Elapsed < WorkflowTimeout)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/ingest/{instanceId}");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                AspireIngestionPipelineFixture.MintServerBearer(tenantId));
            using HttpResponseMessage statusResponse = await _fixture.MemoriesClient.SendAsync(request);
            if (statusResponse.StatusCode == HttpStatusCode.OK)
            {
                lastPayload = await statusResponse.Content.ReadAsStringAsync();
                if (ReachedCompletedRuntimeStatus(lastPayload))
                {
                    return;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        false.ShouldBeTrue(
            $"Ingestion instance '{instanceId}' did not complete within {WorkflowTimeout}. Last payload: {lastPayload}");
    }

    private static bool ReachedCompletedRuntimeStatus(string payload)
    {
        using JsonDocument document = JsonDocument.Parse(payload);
        JsonElement root = document.RootElement;

        if (root.TryGetProperty("runtimeStatus", out JsonElement runtimeStatus))
        {
            if (runtimeStatus.ValueKind == JsonValueKind.String
                && string.Equals(runtimeStatus.GetString(), "Completed", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (runtimeStatus.ValueKind == JsonValueKind.Number
                && runtimeStatus.TryGetInt32(out int ordinal)
                && ordinal == 3)
            {
                return true;
            }
        }

        return root.TryGetProperty("isWorkflowCompleted", out JsonElement completed)
            && completed.ValueKind == JsonValueKind.True;
    }

    private static string ExtractCaseId(string instanceId)
    {
        string[] parts = instanceId.Split(':', 4, StringSplitOptions.None);
        parts.Length.ShouldBe(4, $"Workflow instance id '{instanceId}' should use dedup:<tenant>:<case>:<hash> format.");
        parts[0].ShouldBe("dedup");
        parts[2].ShouldNotBeNullOrWhiteSpace();
        return parts[2];
    }

    private async Task<string> WaitForDedupResolutionAsync(string dedupKey)
    {
        Stopwatch timeout = Stopwatch.StartNew();
        IDatabase db = _fixture.RedisConnection.GetDatabase();
        string lastValue = string.Empty;

        while (timeout.Elapsed < SearchTimeout)
        {
            RedisValue value = await db.StringGetAsync(dedupKey);
            if (!value.IsNullOrEmpty)
            {
                lastValue = value.ToString();
                if (!string.IsNullOrWhiteSpace(lastValue)
                    && !PreflightDedupReservation.IsTransientReservation(lastValue))
                {
                    return lastValue;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        false.ShouldBeTrue($"Dedup key '{dedupKey}' did not resolve to a memory unit id within {SearchTimeout}. Last value: {lastValue}");
        return null!;
    }

    private async Task<MemoryUnit> WaitForMemoryUnitAsync(string tenantId, string caseId, string memoryUnitId)
    {
        Stopwatch timeout = Stopwatch.StartNew();
        string? lastBody = null;
        HttpStatusCode? lastStatusCode = null;

        while (timeout.Elapsed < SearchTimeout)
        {
            using HttpResponseMessage response = await _fixture.MemoriesClient.GetAsync(
                $"/api/v1/tenants/{Uri.EscapeDataString(tenantId)}/cases/{Uri.EscapeDataString(caseId)}/memory-units/{Uri.EscapeDataString(memoryUnitId)}");
            lastStatusCode = response.StatusCode;
            lastBody = await response.Content.ReadAsStringAsync();

            if (response.StatusCode == HttpStatusCode.OK)
            {
                MemoryUnit? memoryUnit = JsonSerializer.Deserialize<MemoryUnit>(lastBody, MemoriesJsonContext.Options);
                if (memoryUnit is not null && memoryUnit.Status == MemoryUnitStatus.Indexed)
                {
                    return memoryUnit;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        false.ShouldBeTrue(
            $"Memory unit '{memoryUnitId}' in '{tenantId}/{caseId}' was not visible as indexed within {SearchTimeout}. "
            + $"Last status={lastStatusCode}, last body={lastBody}");
        return null!;
    }

    private Task PublishEventViaDaprAsync(
        HttpClient daprClient, string eventId, string subject, string queryToken, CancellationToken cancellationToken = default)
        => PublishCloudEventAsync(daprClient, BuildCloudEvent(_fixture.EventStoreMappedSourcePrefix, eventId, subject, queryToken), cancellationToken);

    /// <summary>Builds a synthetic CloudEvent that can be published again byte-for-byte.</summary>
    internal static string BuildCloudEvent(string sourcePrefix, string eventId, string subject, string queryToken)
        => $$"""
            {
              "specversion": "1.0",
              "id": "{{eventId}}",
              "source": "{{sourcePrefix}}/submitted",
              "type": "MyApp.Claims.ClaimSubmittedV2",
              "subject": "{{subject}}",
              "time": "{{DateTimeOffset.UtcNow:o}}",
              "data": {
                "summary": "{{queryToken}}",
                "amount": 100
              }
            }
            """;

    /// <summary>Publishes a prebuilt CloudEvent through the fixture's real Dapr sidecar and Redis broker.</summary>
    internal static async Task PublishCloudEventAsync(
        HttpClient daprClient, string envelope, CancellationToken cancellationToken)
    {
        using var content = new StringContent(envelope, Encoding.UTF8, "application/cloudevents+json");
        using HttpResponseMessage response = await daprClient.PostAsync(
            $"/v1.0/publish/{AspireIngestionPipelineFixture.PubSubComponent}/{BrokerTopic}", content, cancellationToken).ConfigureAwait(false);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private Task<SearchResult> WaitForSearchAsync(
        string tenantId,
        string query,
        string subject,
        string expectedSourceUri,
        string? memoryUnitId = null,
        CancellationToken cancellationToken = default)
        => WaitForSearchAsync(_fixture.MemoriesClient, tenantId, query, subject, expectedSourceUri, memoryUnitId, cancellationToken);

    /// <summary>Waits for the exact CloudEvent to appear in the tenant- and subject-scoped search.</summary>
    internal static async Task<SearchResult> WaitForSearchAsync(
        HttpClient client,
        string tenantId,
        string query,
        string subject,
        string expectedSourceUri,
        string? memoryUnitId = null,
        CancellationToken cancellationToken = default)
    {
        Stopwatch timeout = Stopwatch.StartNew();
        HttpStatusCode? lastStatusCode = null;
        string? lastBody = null;
        string? lastUnfilteredBody = null;
        while (timeout.Elapsed < SearchTimeout)
        {
            using HttpResponseMessage response = await client.GetAsync(
                $"/api/v1/search?tenantId={Uri.EscapeDataString(tenantId)}&axis=syntactic&query={Uri.EscapeDataString(query)}&subject={Uri.EscapeDataString(subject)}",
                cancellationToken);
            lastStatusCode = response.StatusCode;
            lastBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                SearchResult? result = JsonSerializer.Deserialize<SearchResult>(lastBody, MemoriesJsonContext.Options);
                if (result is not null
                    && result.Results.Any(candidate =>
                        (memoryUnitId is null || candidate.MemoryUnitId == memoryUnitId)
                        && string.Equals(candidate.SourceUri, expectedSourceUri, StringComparison.Ordinal)))
                {
                    return result;
                }
            }

            using HttpResponseMessage unfiltered = await client.GetAsync(
                $"/api/v1/search?tenantId={Uri.EscapeDataString(tenantId)}&axis=syntactic&query={Uri.EscapeDataString(query)}",
                cancellationToken);
            lastUnfilteredBody = await unfiltered.Content.ReadAsStringAsync(cancellationToken);

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        false.ShouldBeTrue(
            $"Search did not return a result for subject '{subject}' within {SearchTimeout}. "
            + $"Last status={lastStatusCode}, last body={lastBody}, last unfiltered body={lastUnfilteredBody}");
        return null!;
    }

    private async Task AssertNoSearchMatchWithinAsync(string tenantId, string query, string subject, TimeSpan duration)
    {
        Stopwatch timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < duration)
        {
            using HttpResponseMessage response = await _fixture.MemoriesClient.GetAsync(
                $"/api/v1/search?tenantId={Uri.EscapeDataString(tenantId)}&axis=syntactic&query={Uri.EscapeDataString(query)}&subject={Uri.EscapeDataString(subject)}");
            response.StatusCode.ShouldBe(HttpStatusCode.OK);

            SearchResult? result = await response.Content.ReadFromJsonAsync<SearchResult>(MemoriesJsonContext.Options);
            result.ShouldNotBeNull();
            result!.TotalCount.ShouldBe(0);
            result.Results.ShouldBeEmpty();

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }
}
