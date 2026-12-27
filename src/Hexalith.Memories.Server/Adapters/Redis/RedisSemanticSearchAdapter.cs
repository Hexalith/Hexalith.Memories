// <copyright file="RedisSemanticSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.Redis;

using System.Globalization;
using System.Net;

using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Search;

using Microsoft.Extensions.DependencyInjection;

using NRedisStack.RedisStackCommands;
using NRedisStack.Search;

using StackExchange.Redis;

using RedisSearchResult = NRedisStack.Search.SearchResult;

/// <summary>Redis Vector / RediSearch-backed implementation of <see cref="ISemanticSearchAdapter"/>.</summary>
internal sealed class RedisSemanticSearchAdapter(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis) : ISemanticSearchAdapter
{
    /// <inheritdoc />
    public async Task<SemanticSearchAdapterResult> SearchAsync(
        SemanticSearchAdapterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase db = redis.GetDatabase();
        var ft = db.FT();
        string activeIndexName = IndexSchemaDefinitions.GetSemanticActiveAliasName(request.TenantId);
        string indexName = activeIndexName;
        string fallbackIndexName = IndexSchemaDefinitions.GetSemanticIndexName(request.TenantId);

        Task<string> BuildVisibleQueryAsync(int count)
            => SourcePublicationVisibility.FilterQueryAsync(
                db,
                request.TenantId,
                BuildKnnCandidateQueryString(count, request.CaseId, request.CloudEventSubject),
                activeIndexName,
                fallbackIndexName);

        string queryString = await BuildVisibleQueryAsync(request.CandidateCount).ConfigureAwait(false);

        if (request.GraphScopeKeys is not null)
        {
            if (request.GraphScopeKeys.Count == 0)
            {
                return new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.Ok, indexName);
            }

            RedisKey[] scopedKeys = [.. request.GraphScopeKeys.Select(static k => (RedisKey)k)];
            RedisKey[] expandedScopedKeys = await ExpandGraphScopeKeysAsync(db, request.TenantId, scopedKeys).ConfigureAwait(false);
            if (expandedScopedKeys.Length == 0)
            {
                return new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.Ok, indexName);
            }

            return await SearchWithGraphScopeKeysAsync(
                db,
                request,
                queryString,
                indexName,
                fallbackIndexName,
                expandedScopedKeys).ConfigureAwait(false);
        }

        Query redisQuery = CreateKnnQuery(queryString, request.QueryVectorBytes, request.CandidateCount);
        async Task<RedisSearchResult> ExecuteKnnAsync(string selectedIndex)
        {
            try
            {
                return await ft.SearchAsync(selectedIndex, redisQuery).ConfigureAwait(false);
            }
            catch (RedisServerException ex) when (request.AllowLowerResultLimit
                && RediSearchErrorClassifier.TryGetLowerResultLimit(ex, request.CandidateCount, out int resultLimit))
            {
                string boundedQuery = await BuildVisibleQueryAsync(resultLimit).ConfigureAwait(false);
                return await ft.SearchAsync(selectedIndex, CreateKnnQuery(boundedQuery, request.QueryVectorBytes, resultLimit)).ConfigureAwait(false);
            }
        }

        RedisSearchResult result;
        try
        {
            result = await ExecuteKnnAsync(indexName).ConfigureAwait(false);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsMissingIndexError(ex))
        {
            if (!string.Equals(indexName, fallbackIndexName, StringComparison.Ordinal))
            {
                indexName = fallbackIndexName;
                try
                {
                    result = await ExecuteKnnAsync(indexName).ConfigureAwait(false);
                    goto SearchSucceeded;
                }
                catch (RedisServerException fallbackEx) when (RediSearchErrorClassifier.IsMissingIndexError(fallbackEx))
                {
                }
            }

            return new SemanticSearchAdapterResult([], false, SemanticSearchBackendStatus.MissingIndex, indexName);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsQuerySyntaxError(ex))
        {
            return new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.QuerySyntaxError, indexName);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsVectorDimensionMismatchError(ex))
        {
            return new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.VectorDimensionMismatch, indexName, ex);
        }

SearchSucceeded:
        if (result.TotalResults == 0)
        {
            return new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.Ok, indexName);
        }

        List<SemanticSearchHit> hits = new(result.Documents.Count);
        foreach (Document doc in result.Documents)
        {
            string memoryUnitId = (string)doc["memoryUnitId"]!;
            double distance = double.Parse((string)doc["__vector_score"]!, CultureInfo.InvariantCulture);
            hits.Add(new SemanticSearchHit(memoryUnitId, distance));
        }

        return new SemanticSearchAdapterResult(hits, true, SemanticSearchBackendStatus.Ok, indexName);
    }

    /// <summary>Builds the escaped KNN pre-filter expression for indexed TAG fields (<c>caseId</c> and <c>cloudeventSubject</c>).</summary>
    /// <param name="caseId">An optional case identifier for TAG filtering.</param>
    /// <param name="cloudEventSubject">An optional CloudEvent subject for TAG filtering.</param>
    /// <param name="caseField">The indexed case TAG selected from the schema.</param>
    /// <returns>The pre-filter expression, or <c>*</c> when no indexed pre-filters are specified.</returns>
    private static string BuildKnnPreFilterExpression(
        string? caseId,
        string? cloudEventSubject = null,
        string caseField = "caseId")
    {
        List<string> filterParts = [];

        if (!string.IsNullOrWhiteSpace(caseId))
        {
            filterParts.Add($"@{caseField}:{{{RediSearchQueryEscaper.EscapeTag(caseId)}}}");
        }

        if (!string.IsNullOrWhiteSpace(cloudEventSubject))
        {
            filterParts.Add($"@cloudeventSubject:{{{RediSearchQueryEscaper.EscapeTag(cloudEventSubject)}}}");
        }

        return filterParts.Count > 0 ? string.Join(" ", filterParts) : "*";
    }

    /// <summary>Builds a KNN candidate query string with the indexed case and CloudEvent-subject TAG pre-filters.</summary>
    /// <param name="candidateCount">The number of nearest-neighbor candidates to return before service-side pagination.</param>
    /// <param name="caseId">An optional case identifier for TAG filtering.</param>
    /// <param name="cloudEventSubject">An optional CloudEvent subject for TAG filtering.</param>
    /// <param name="caseField">The indexed case TAG selected from the schema.</param>
    /// <returns>The KNN query string.</returns>
    /// <remarks>Story 22.6 (A49): <c>caseId</c> and <c>cloudeventSubject</c> are real indexed TAG fields on the raw
    /// semantic vector hash, so they remain KNN primary filters. <c>sourceType</c> is deliberately NOT emitted here —
    /// it is not indexed on the semantic vector hash, so a <c>@sourceType</c> pre-filter would silently return false
    /// negatives. Source-type recall is instead applied as a bounded service-side post-filter in
    /// the search service over the syntactic hash's <c>sourceType</c> value.</remarks>
    internal static string BuildKnnCandidateQueryString(
        int candidateCount,
        string? caseId,
        string? cloudEventSubject = null,
        string caseField = "caseId")
        => $"{BuildKnnPreFilterExpression(caseId, cloudEventSubject, caseField)}=>[KNN {candidateCount} @embedding $query_vec AS __vector_score]";

    private static Query CreateKnnQuery(string query, byte[] queryVectorBytes, int candidateCount)
        => new Query(query)
            .AddParam("query_vec", queryVectorBytes)
            .ReturnFields("memoryUnitId", "__vector_score")
            .SetSortBy("__vector_score", true)
            .Limit(0, candidateCount)
            .Dialect(2);

    private static async Task<SemanticSearchAdapterResult> SearchWithGraphScopeKeysAsync(
        IDatabase db,
        SemanticSearchAdapterRequest request,
        string queryString,
        string indexName,
        string fallbackIndexName,
        IReadOnlyList<RedisKey> graphScopeKeys)
    {
        RedisResult rawResult;
        try
        {
            rawResult = await ExecuteScopedKnnSearchAsync(
                db,
                indexName,
                queryString,
                request.QueryVectorBytes,
                graphScopeKeys,
                request.CandidateCount).ConfigureAwait(false);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsMissingIndexError(ex))
        {
            if (!string.Equals(indexName, fallbackIndexName, StringComparison.Ordinal))
            {
                indexName = fallbackIndexName;
                try
                {
                    rawResult = await ExecuteScopedKnnSearchAsync(
                        db,
                        indexName,
                        queryString,
                        request.QueryVectorBytes,
                        graphScopeKeys,
                        request.CandidateCount).ConfigureAwait(false);
                    goto SearchSucceeded;
                }
                catch (RedisServerException fallbackEx) when (RediSearchErrorClassifier.IsMissingIndexError(fallbackEx))
                {
                }
            }

            return new SemanticSearchAdapterResult([], false, SemanticSearchBackendStatus.MissingIndex, indexName);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsQuerySyntaxError(ex))
        {
            return new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.QuerySyntaxError, indexName);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsVectorDimensionMismatchError(ex))
        {
            return new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.VectorDimensionMismatch, indexName, ex);
        }

SearchSucceeded:
        (long totalResults, List<SemanticSearchHit> hits) = ParseRawKnnSearchResult(rawResult, request.TenantId);
        return new SemanticSearchAdapterResult(
            totalResults == 0 ? [] : hits,
            true,
            SemanticSearchBackendStatus.Ok,
            indexName);
    }

    private static async Task<RedisResult> ExecuteScopedKnnSearchAsync(
        IDatabase db,
        string indexName,
        string queryString,
        byte[] queryVectorBytes,
        IReadOnlyList<RedisKey> graphScopeKeys,
        int candidateCount)
    {
        List<object> args =
        [
            indexName,
            queryString,
            "INKEYS",
            graphScopeKeys.Count,
        ];

        foreach (RedisKey key in graphScopeKeys)
        {
            args.Add(key);
        }

        args.Add("PARAMS");
        args.Add(2);
        args.Add("query_vec");
        args.Add(queryVectorBytes);
        args.Add("RETURN");
        args.Add(2);
        args.Add("memoryUnitId");
        args.Add("__vector_score");
        args.Add("SORTBY");
        args.Add("__vector_score");
        args.Add("ASC");
        args.Add("LIMIT");
        args.Add(0);
        args.Add(candidateCount);
        args.Add("DIALECT");
        args.Add(2);

        return await db.ExecuteAsync("FT.SEARCH", args, CommandFlags.None).ConfigureAwait(false);
    }

    private async Task<RedisKey[]> ExpandGraphScopeKeysAsync(IDatabase db, string tenantId, IReadOnlyList<RedisKey> graphScopeKeys)
    {
        IServer? server = GetAnyServer(redis);
        List<RedisKey> expanded = [];
        foreach (RedisKey key in graphScopeKeys)
        {
            if (!IndexSchemaDefinitions.TryParseSemanticMemoryUnitId(tenantId, key, out string memoryUnitId))
            {
                continue;
            }

            bool foundChunk = false;
            if (server is not null)
            {
                await foreach (RedisKey chunkKey in server.KeysAsync(pattern: IndexSchemaDefinitions.BuildSemanticChunkKeyPattern(tenantId, memoryUnitId), pageSize: 100))
                {
                    if (IndexSchemaDefinitions.TryParseSemanticChunkKey(tenantId, chunkKey, out string parsedId, out _)
                        && string.Equals(parsedId, memoryUnitId, StringComparison.Ordinal))
                    {
                        expanded.Add(chunkKey);
                        foundChunk = true;
                    }
                }
            }

            if (!foundChunk && await db.KeyExistsAsync(key).ConfigureAwait(false))
            {
                expanded.Add(key);
            }
        }

        return [.. expanded.Distinct().OrderBy(static k => k.ToString(), StringComparer.Ordinal)];
    }

    private static IServer? GetAnyServer(IConnectionMultiplexer redis)
    {
        foreach (EndPoint endpoint in redis.GetEndPoints())
        {
            IServer server = redis.GetServer(endpoint);
            if (server.IsConnected)
            {
                return server;
            }
        }

        return null;
    }

    private static (long TotalResults, List<SemanticSearchHit> Results) ParseRawKnnSearchResult(
        RedisResult rawResult,
        string tenantId)
    {
        RedisResult[] values = (RedisResult[]?)rawResult ?? [];
        if (values.Length == 0)
        {
            return (0, []);
        }

        return long.TryParse(values[0].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long legacyTotal)
            ? ParseLegacyArrayKnnSearchResult(values, legacyTotal, tenantId)
            : ParseRespMapKnnSearchResult(values, tenantId);
    }

    private static (long TotalResults, List<SemanticSearchHit> Results) ParseLegacyArrayKnnSearchResult(
        RedisResult[] values,
        long totalResults,
        string tenantId)
    {
        List<SemanticSearchHit> results = [];

        for (int i = 1; i < values.Length;)
        {
            RedisKey documentId = values[i++].ToString();
            if (i >= values.Length)
            {
                break;
            }

            Dictionary<string, RedisValue> fields = ParseFieldMap(values[i++]);
            if (TryBuildHit(documentId, fields, tenantId, out SemanticSearchHit? hit))
            {
                results.Add(hit!);
            }
        }

        return (totalResults, results);
    }

    private static (long TotalResults, List<SemanticSearchHit> Results) ParseRespMapKnnSearchResult(
        RedisResult[] mapEntries,
        string tenantId)
    {
        Dictionary<string, RedisResult> map = BuildResultMap(mapEntries);

        long totalResults = 0;
        if (map.TryGetValue("total_results", out RedisResult? totalValue)
            && long.TryParse(totalValue.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedTotal))
        {
            totalResults = parsedTotal;
        }

        List<SemanticSearchHit> results = [];
        if (!map.TryGetValue("results", out RedisResult? resultsValue))
        {
            return (totalResults, results);
        }

        RedisResult[] docs = (RedisResult[]?)resultsValue ?? [];
        foreach (RedisResult docResult in docs)
        {
            RedisResult[]? docEntries = (RedisResult[]?)docResult;
            if (docEntries is null)
            {
                continue;
            }

            Dictionary<string, RedisResult> doc = BuildResultMap(docEntries);
            RedisKey documentId = doc.TryGetValue("id", out RedisResult? idValue) ? idValue.ToString() : (RedisKey)string.Empty;
            Dictionary<string, RedisValue> fields = doc.TryGetValue("extra_attributes", out RedisResult? attributes)
                ? ParseFieldMap(attributes)
                : [];

            if (TryBuildHit(documentId, fields, tenantId, out SemanticSearchHit? hit))
            {
                results.Add(hit!);
            }
        }

        return (totalResults, results);
    }

    private static bool TryBuildHit(
        RedisKey documentId,
        Dictionary<string, RedisValue> fields,
        string tenantId,
        out SemanticSearchHit? hit)
    {
        string memoryUnitId = fields.TryGetValue("memoryUnitId", out RedisValue memoryUnitIdField) && !memoryUnitIdField.IsNullOrEmpty
            ? memoryUnitIdField.ToString()
            : IndexSchemaDefinitions.TryParseSemanticMemoryUnitId(tenantId, documentId, out string parsedMemoryUnitId)
                ? parsedMemoryUnitId
                : documentId.ToString();

        if (!fields.TryGetValue("__vector_score", out RedisValue scoreField) || scoreField.IsNullOrEmpty)
        {
            hit = null;
            return false;
        }

        double distance = double.Parse(scoreField.ToString(), CultureInfo.InvariantCulture);
        hit = new SemanticSearchHit(memoryUnitId, distance);
        return true;
    }

    private static Dictionary<string, RedisResult> BuildResultMap(RedisResult[] entries)
    {
        Dictionary<string, RedisResult> map = new(StringComparer.Ordinal);
        for (int i = 0; i + 1 < entries.Length; i += 2)
        {
            string? key = entries[i].ToString();
            if (!string.IsNullOrEmpty(key))
            {
                map[key] = entries[i + 1];
            }
        }

        return map;
    }

    private static Dictionary<string, RedisValue> ParseFieldMap(RedisResult fieldResult)
    {
        RedisResult[] rawFields = (RedisResult[]?)fieldResult ?? [];
        Dictionary<string, RedisValue> fields = new(StringComparer.Ordinal);
        for (int i = 0; i < rawFields.Length - 1; i += 2)
        {
            string? fieldName = rawFields[i].ToString();
            if (string.IsNullOrEmpty(fieldName))
            {
                continue;
            }

            fields[fieldName] = rawFields[i + 1].ToString();
        }

        return fields;
    }
}
