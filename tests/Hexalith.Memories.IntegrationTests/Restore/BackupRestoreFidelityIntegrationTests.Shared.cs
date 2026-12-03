// <copyright file="BackupRestoreFidelityIntegrationTests.Shared.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Restore;

using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using Dapr.Workflow;
using Dapr.Workflow.Registration;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Infrastructure;

using NFalkorDB;
using NRedisStack.RedisStackCommands;
using NRedisStack.Search;

using Shouldly;

using StackExchange.Redis;

using CaseRecord = Hexalith.Memories.Contracts.V1.Case;

/// <summary>Shared data-plane rehearsal helpers compiled into the fast and nightly test lanes.</summary>
[Collection("AspireIngestionPipeline")]
[Trait("Category", "Integration")]
public sealed partial class BackupRestoreFidelityIntegrationTests
{
    private readonly AspireIngestionPipelineFixture _fixture;

    /// <summary>Initializes a new instance of the <see cref="BackupRestoreFidelityIntegrationTests"/> class.</summary>
    /// <param name="fixture">The Aspire integration fixture.</param>
    public BackupRestoreFidelityIntegrationTests(AspireIngestionPipelineFixture fixture) => _fixture = fixture;

    private async Task AssertIndexKeysAsync(string indexName, IEnumerable<string> expectedKeys)
    {
        string[] expected = expectedKeys.Order(StringComparer.Ordinal).ToArray();
        NRedisStack.Search.SearchResult result = await _fixture.RedisConnection.GetDatabase().FT()
            .SearchAsync(indexName, new Query("*").Limit(0, expected.Length));
        result.TotalResults.ShouldBe(expected.Length);
        result.Documents.Select(static document => document.Id).Order(StringComparer.Ordinal).ShouldBe(expected);
    }

    private DaprWorkflowClient CreateWorkflowClient()
    {
        Match? listener = _fixture.GetLogEntriesSince(0)
            .Where(entry => AspireIngestionPipelineFixture.IsExactDaprSidecarLogCategory(entry.Category, "memories-dapr-cli"))
            .Select(entry => Regex.Match(entry.Message, @"API gRPC server is running on port (?<port>\d+)"))
            .LastOrDefault(match => match.Success);
        listener.ShouldNotBeNull("The fixture's Memories sidecar must report its direct gRPC API port.");
        int port = int.Parse(listener.Groups["port"].Value, CultureInfo.InvariantCulture);
        port.ShouldBeInRange(1, ushort.MaxValue);
        var builder = new DaprWorkflowClientBuilder();
        builder.UseGrpcEndpoint($"http://127.0.0.1:{port}");
        if (_fixture.DaprApiToken is { } apiToken)
        {
            builder.UseDaprApiToken(apiToken);
        }

        return builder.Build();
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

    private async Task<Dictionary<string, Dictionary<string, string>>> SnapshotHashesAsync(string pattern)
    {
        IServer server = _fixture.RedisConnection.GetServer(_fixture.RedisConnection.GetEndPoints().Single());
        IDatabase db = _fixture.RedisConnection.GetDatabase();
        Dictionary<string, Dictionary<string, string>> snapshot = [];

        foreach (RedisKey key in server.Keys(pattern: pattern))
        {
            // Story 26.2 review (decision D1): the case-activity feed ({id}:activity, a Redis STREAM) and its
            // {id}:activity:summary hash are operational read-models, NOT part of the backup fidelity contract,
            // so they are excluded from the snapshot (mirrors CaseService.ListCasesAsync). Skipping the stream
            // key also avoids a WRONGTYPE error from HGETALL against a non-hash key.
            if (key.ToString().Contains(":activity", StringComparison.Ordinal))
            {
                continue;
            }

            HashEntry[] entries = await db.HashGetAllAsync(key);
            Dictionary<string, string> fields = new(StringComparer.Ordinal);
            foreach (HashEntry entry in entries)
            {
                fields[entry.Name.ToString()] = entry.Value.ToString();
            }

            snapshot[key.ToString()] = fields;
        }

        return snapshot;
    }

    private async Task<Dictionary<string, (byte[] Embedding, Dictionary<string, string> Fields)>> SnapshotVectorsAsync(
        string pattern)
    {
        IServer server = _fixture.RedisConnection.GetServer(_fixture.RedisConnection.GetEndPoints().Single());
        IDatabase db = _fixture.RedisConnection.GetDatabase();
        Dictionary<string, (byte[] Embedding, Dictionary<string, string> Fields)> snapshot = [];

        foreach (RedisKey key in server.Keys(pattern: pattern))
        {
            HashEntry[] entries = await db.HashGetAllAsync(key);
            byte[]? embedding = null;
            Dictionary<string, string> fields = new(StringComparer.Ordinal);
            foreach (HashEntry entry in entries)
            {
                string field = entry.Name.ToString();
                if (string.Equals(field, "embedding", StringComparison.Ordinal))
                {
                    embedding = (byte[])entry.Value!;
                }
                else
                {
                    fields[field] = entry.Value.ToString();
                }
            }

            embedding.ShouldNotBeNull($"semantic hash '{key}' had no embedding field");
            snapshot[key.ToString()] = (embedding, fields);
        }

        return snapshot;
    }

    private async Task<HashSet<string>> SnapshotEdgesAsync(string tenantId)
        => (await SnapshotOrderedEdgesAsync(tenantId)).ToHashSet(StringComparer.Ordinal);

    private async Task<string[]> SnapshotOrderedEdgesAsync(string tenantId)
    {
        FalkorDB falkor = new(_fixture.FalkorDbConnection.GetDatabase());
        ResultSet result = await falkor.SelectGraph(tenantId).QueryAsync(
            "MATCH (a)-[r]->(b) RETURN a.id AS sourceId, b.id AS targetId, type(r) AS edgeType, " +
            "r.createdAt AS createdAt, r.confidence AS confidence, r.origin AS origin, r.verifiedBy AS verifiedBy, " +
            "r.previousConfidence AS previousConfidence");

        List<string> edges = [];
        foreach (Record record in result)
        {
            string edgeType = Convert.ToString(
                record.GetValue<object?>("edgeType"),
                CultureInfo.InvariantCulture) ?? string.Empty;
            string createdAt = string.Equals(edgeType, "CONTAINS", StringComparison.Ordinal)
                ? string.Empty
                : Convert.ToString(record.GetValue<object?>("createdAt"), CultureInfo.InvariantCulture) ?? string.Empty;
            edges.Add(string.Join(
                '|',
                edgeType,
                Convert.ToString(record.GetValue<object?>("sourceId"), CultureInfo.InvariantCulture),
                Convert.ToString(record.GetValue<object?>("targetId"), CultureInfo.InvariantCulture),
                createdAt,
                Convert.ToString(record.GetValue<object?>("confidence"), CultureInfo.InvariantCulture),
                Convert.ToString(record.GetValue<object?>("origin"), CultureInfo.InvariantCulture),
                Convert.ToString(record.GetValue<object?>("verifiedBy"), CultureInfo.InvariantCulture),
                Convert.ToString(record.GetValue<object?>("previousConfidence"), CultureInfo.InvariantCulture)));
        }

        return edges.Order(StringComparer.Ordinal).ToArray();
    }

    private async Task<string> ExportTenantAsync(string tenantId)
    {
        using HttpResponseMessage response = await _fixture.MemoriesClient.GetAsync($"/api/v1/tenants/{tenantId}/export");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string json = await response.Content.ReadAsStringAsync();
        json.ShouldNotBeNullOrWhiteSpace();
        return json;
    }

    private async Task WipeDataPlaneAsync(string tenantId)
    {
        IServer server = _fixture.RedisConnection.GetServer(_fixture.RedisConnection.GetEndPoints().Single());
        IDatabase db = _fixture.RedisConnection.GetDatabase();

        foreach (string pattern in new[] { $"{tenantId}:mu:*", $"{tenantId}:vec:*", $"{tenantId}:case:*" })
        {
            foreach (RedisKey key in server.Keys(pattern: pattern))
            {
                await db.KeyDeleteAsync(key);
            }
        }

        // Detach-delete every graph node but keep the (now-empty) tenant graph and its indexes intact.
        FalkorDB falkor = new(_fixture.FalkorDbConnection.GetDatabase());
        _ = await falkor.SelectGraph(tenantId).QueryAsync("MATCH (n) DETACH DELETE n");
    }

    private async Task<RestoreStatusResponse> RestoreTenantAsync(string tenantId, string exportJson)
    {
        int logStartIndex = _fixture.LogEntryCount;
        RestoreAcceptedResponse accepted = await SubmitRestoreAsync(tenantId, exportJson, logStartIndex);
        return await WaitForRestoreAsync(tenantId, accepted.InstanceId, logStartIndex);
    }

    private async Task<RestoreAcceptedResponse> SubmitRestoreAsync(string tenantId, string exportJson, int logStartIndex)
    {
        using StringContent content = new(exportJson, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _fixture.MemoriesClient.PostAsync($"/api/v1/tenants/{tenantId}/import", content);
        string responseBody = await response.Content.ReadAsStringAsync();
        if (response.StatusCode != HttpStatusCode.Accepted)
        {
            // Aspire forwards child-process stdout/stderr asynchronously; allow the exception log to reach
            // the fixture before composing a failure diagnostic.
            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        string recentLogs = string.Join(
            Environment.NewLine,
            _fixture.GetLogEntriesSince(logStartIndex)
                .Select(entry => $"[{entry.Level}] {entry.Category}: {entry.Message}"));
        response.StatusCode.ShouldBe(
            HttpStatusCode.Accepted,
            $"{responseBody}{Environment.NewLine}{recentLogs}");

        RestoreAcceptedResponse? accepted = System.Text.Json.JsonSerializer.Deserialize<RestoreAcceptedResponse>(
            responseBody,
            MemoriesJsonContext.Options);
        accepted.ShouldNotBeNull();
        return accepted;
    }

    private async Task<RestoreStatusResponse> WaitForRestoreAsync(string tenantId, string instanceId, int logStartIndex)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(3);
        string lastStatusResponse = "No restore status response was received.";
        while (DateTimeOffset.UtcNow < deadline)
        {
            using HttpResponseMessage statusResponse = await _fixture.MemoriesClient.GetAsync(
                $"/api/v1/tenants/{tenantId}/restore/{instanceId}");
            string statusBody = await statusResponse.Content.ReadAsStringAsync();
            lastStatusResponse = $"HTTP {(int)statusResponse.StatusCode}: {statusBody}";
            if (statusResponse.StatusCode == HttpStatusCode.OK)
            {
                RestoreStatusResponse? status = System.Text.Json.JsonSerializer.Deserialize<RestoreStatusResponse>(
                    statusBody,
                    MemoriesJsonContext.Options);
                if (status is not null)
                {
                    if (string.Equals(status.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                    {
                        return status;
                    }

                    if (string.Equals(status.Status, "Failed", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(status.Status, "Canceled", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(status.Status, "Terminated", StringComparison.OrdinalIgnoreCase))
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1));
                        string failureLogs = string.Join(
                            Environment.NewLine,
                            _fixture.GetLogEntriesSince(logStartIndex)
                                .TakeLast(80)
                                .Select(entry => $"[{entry.Level}] {entry.Category}: {entry.Message}"));
                        throw new InvalidOperationException(
                            $"Restore workflow ended with {status.Status} ({status.FailureCode}): {status.FailureMessage} " +
                            $"{status.FailureSuggestion}. {lastStatusResponse}{Environment.NewLine}{failureLogs}");
                    }
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        await Task.Delay(TimeSpan.FromSeconds(1));
        string timeoutLogs = string.Join(
            Environment.NewLine,
            _fixture.GetLogEntriesSince(logStartIndex)
                .TakeLast(80)
                .Select(entry => $"[{entry.Level}] {entry.Category}: {entry.Message}"));
        throw new TimeoutException(
            $"Restore workflow did not complete in time. Last status: {lastStatusResponse}{Environment.NewLine}{timeoutLogs}");
    }

    private static void AssertHashSnapshotsEqual(
        Dictionary<string, Dictionary<string, string>> expected,
        Dictionary<string, Dictionary<string, string>> actual,
        string artifactName)
    {
        actual.Count.ShouldBe(expected.Count, $"restored {artifactName} hash count differed");
        actual.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expected.Keys).ShouldBeTrue(
            $"restored {artifactName} hash keys differed");
        foreach ((string key, Dictionary<string, string> expectedFields) in expected)
        {
            Dictionary<string, string> actualFields = actual[key];
            actualFields.Count.ShouldBe(expectedFields.Count, $"{artifactName} hash '{key}' field count differed");
            actualFields.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expectedFields.Keys).ShouldBeTrue(
                $"{artifactName} hash '{key}' field names differed");
            foreach ((string field, string value) in expectedFields)
            {
                actualFields[field].ShouldBe(value, $"{artifactName} hash '{key}' field '{field}' did not round-trip");
            }
        }
    }

    private static void AssertVectorSnapshotsEqual(
        Dictionary<string, (byte[] Embedding, Dictionary<string, string> Fields)> expected,
        Dictionary<string, (byte[] Embedding, Dictionary<string, string> Fields)> actual)
    {
        actual.Count.ShouldBe(expected.Count, "restored semantic chunk count differed");
        actual.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expected.Keys).ShouldBeTrue(
            "restored semantic chunk keys differed");
        foreach ((string key, (byte[] expectedEmbedding, Dictionary<string, string> expectedFields)) in expected)
        {
            (byte[] actualEmbedding, Dictionary<string, string> actualFields) = actual[key];
            actualEmbedding.ShouldBe(expectedEmbedding, $"semantic vector '{key}' was not byte-identical after restore");
            actualFields.Count.ShouldBe(expectedFields.Count, $"semantic hash '{key}' field count differed");
            actualFields.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expectedFields.Keys).ShouldBeTrue(
                $"semantic hash '{key}' field names differed");
            foreach ((string field, string value) in expectedFields)
            {
                actualFields[field].ShouldBe(value, $"semantic hash '{key}' field '{field}' did not round-trip");
            }
        }
    }

}
