namespace Hexalith.Memories.Platform.CandidateTests;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Hexalith.Memories.AccessTelemetry.Contracts;
using Hexalith.Memories.Contracts.V1;

/// <summary>Runs the same HTTP assertions in the owner fixture and the measured package entry.</summary>
internal static class CandidateOperations
{
    internal static async Task<string> FindAsync(HttpClient client, string tenant, string caseName, CancellationToken token)
    {
        Case[] cases = await ReadAsync<Case[]>(client, $"tenants/{tenant}/cases?name={Uri.EscapeDataString(caseName)}", token);
        Require(cases is [{ Status: CaseStatus.Active } active] && active.Name == caseName
            && active.TenantId == tenant && active.Id is { Length: 26 } && active.Id[0] is >= '0' and <= '7'
            && active.Id.All("0123456789ABCDEFGHJKMNPQRSTVWXYZ".Contains));
        string id = new MonotonicRecordIdGenerator().NewId();
        string marker = "candidate" + id;
        var input = new IngestionInput
        {
            TenantId = tenant,
            CaseId = cases[0].Id,
            SourceType = SourceType.File,
            SourceUri = $"file:///{id}.txt",
            ContentType = "text/plain",
            ContentBytes = Encoding.UTF8.GetBytes(marker),
            IngestedBy = "g4-native-tests",
            IdempotencyToken = id,
        };
        using HttpResponseMessage response = await client.PostAsJsonAsync("ingest", input, token);
        RequireStatus(response, HttpStatusCode.Accepted, "ingest");
        IngestionAcceptedResponse accepted = await response.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(token)
            ?? throw new InvalidDataException();
        Require(!string.IsNullOrWhiteSpace(accepted.InstanceId) && !string.IsNullOrWhiteSpace(accepted.MemoryUnitId)
            && !string.IsNullOrWhiteSpace(accepted.OperationId));

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(120));
        string search = $"search?tenantId={tenant}&caseId={input.CaseId}&axis=syntactic&query={marker}";
        while (true)
        {
            SearchResult result = await ReadAsync<SearchResult>(client, search, limit.Token);
            Require(!result.Degraded && result.UnavailableAxes is null or [] && result.Query == marker
                && result.OmittedCount == 0 && result.TotalCount == result.Results.Count);
            if (result.Results.Count != 0)
            {
                Require(result.HasIndexedMemoryUnits && result.Results is [var hit] &&
                    hit.MemoryUnitId == accepted.MemoryUnitId && hit.SourceUri == input.SourceUri
                    && hit.CaseId == input.CaseId && hit.ContentSnippet.Contains(marker, StringComparison.Ordinal));
                limit.Token.ThrowIfCancellationRequested();
                return marker;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), limit.Token);
        }
    }

    internal static async Task RejectAnonymousAsync(HttpClient client, string tenant, CancellationToken token)
    {
        string marker = "candidate" + new MonotonicRecordIdGenerator().NewId();
        using HttpResponseMessage response = await client.GetAsync($"search?tenantId={tenant}&axis=syntactic&query={marker}", token);
        Require(response.StatusCode == HttpStatusCode.Unauthorized
            && response.Headers.WwwAuthenticate.ToArray() is [{ Scheme: "Bearer", Parameter: "realm=\"hexalith-memories-server\"" }]
            && response.Content.Headers.ContentType?.MediaType == "application/problem+json");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        JsonElement body = problem.RootElement;
        Require(body.EnumerateObject().Count() == 5
            && body.GetProperty("type").GetString() == "https://hexalith.dev/problems/authentication-required"
            && body.GetProperty("title").GetString() == "Unauthorized"
            && body.GetProperty("status").GetInt32() == 401
            && body.GetProperty("instance").GetString() == "/api/v1/search"
            && body.GetProperty("detail").GetString() == "Bearer authentication is required to access the Memories Server API.");
    }

    private static async Task<T> ReadAsync<T>(HttpClient client, string path, CancellationToken token)
    {
        using HttpResponseMessage response = await client.GetAsync(path, token);
        RequireStatus(response, HttpStatusCode.OK, typeof(T) == typeof(SearchResult) ? "search" : "case");
        return await response.Content.ReadFromJsonAsync<T>(token) ?? throw new InvalidDataException();
    }

    private static void RequireStatus(HttpResponseMessage response, HttpStatusCode expected, string operation)
    {
        if (response.StatusCode != expected)
        {
            throw new InvalidDataException($"Candidate {operation} refused with HTTP {(int)response.StatusCode}.");
        }
    }

    private static void Require(bool matches)
    {
        if (!matches)
        {
            throw new InvalidDataException("Candidate response refused.");
        }
    }
}
