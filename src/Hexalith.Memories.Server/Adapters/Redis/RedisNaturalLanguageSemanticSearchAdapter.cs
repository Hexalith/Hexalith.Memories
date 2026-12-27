// <copyright file="RedisNaturalLanguageSemanticSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.Redis;

using System.Globalization;

using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Search;

using Microsoft.Extensions.DependencyInjection;

using NRedisStack.RedisStackCommands;
using NRedisStack.Search;

using StackExchange.Redis;

using RedisSearchResult = NRedisStack.Search.SearchResult;

/// <summary>Redis Vector / RediSearch-backed implementation of <see cref="INaturalLanguageSemanticSearchAdapter"/>.</summary>
internal sealed class RedisNaturalLanguageSemanticSearchAdapter(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis) : INaturalLanguageSemanticSearchAdapter
{
    /// <inheritdoc />
    public async Task<NaturalLanguageSearchAdapterResult> SearchAsync(
        NaturalLanguageSearchAdapterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        string activeIndexName = IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(request.TenantId);
        string indexName = activeIndexName;
        string fallbackIndexName = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(request.TenantId);
        IDatabase db = redis.GetDatabase();
        var ft = db.FT();

        async Task<Query> BuildQueryAsync(int count)
        {
            string queryString = $"*=>[KNN {count} @embedding $query_vec AS __vector_score]";
            queryString = await SourcePublicationVisibility.FilterQueryAsync(
                db, request.TenantId, queryString, activeIndexName, fallbackIndexName).ConfigureAwait(false);
            return new Query(queryString)
                .AddParam("query_vec", request.QueryVectorBytes)
                .SetSortBy("__vector_score", true)
                .Limit(0, count)
                .Dialect(2);
        }

        Query redisQuery = await BuildQueryAsync(request.TopK).ConfigureAwait(false);

        async Task<RedisSearchResult> ExecuteKnnAsync(string selectedIndex)
        {
            try
            {
                return await ft.SearchAsync(selectedIndex, redisQuery).ConfigureAwait(false);
            }
            catch (RedisServerException ex) when (request.AllowLowerResultLimit
                && RediSearchErrorClassifier.TryGetLowerResultLimit(ex, request.TopK, out int resultLimit))
            {
                Query boundedQuery = await BuildQueryAsync(resultLimit).ConfigureAwait(false);
                return await ft.SearchAsync(selectedIndex, boundedQuery).ConfigureAwait(false);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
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

            return new NaturalLanguageSearchAdapterResult([], false, indexName);
        }

SearchSucceeded:
        if (result.TotalResults == 0)
        {
            return new NaturalLanguageSearchAdapterResult([], true);
        }

        var hits = new List<NaturalLanguageSemanticSearchHit>(result.Documents.Count);
        foreach (Document doc in result.Documents)
        {
            string memoryUnitId = (string)doc["memoryUnitId"]!;
            double distance = double.Parse((string)doc["__vector_score"]!, CultureInfo.InvariantCulture);
            double similarity = Math.Clamp(1.0 - distance, 0.0, 1.0);
            string? description = TryRead(doc, "naturalLanguageDescription");
            string? confidenceRaw = TryRead(doc, "descriptionConfidence");
            float? confidence = TryParseConfidence(confidenceRaw);
            string? confidenceSource = TryRead(doc, "descriptionConfidenceSource");

            hits.Add(new NaturalLanguageSemanticSearchHit(
                memoryUnitId,
                similarity,
                description ?? string.Empty,
                confidence,
                confidenceSource ?? "unknown"));
        }

        return new NaturalLanguageSearchAdapterResult(hits, true);
    }

    private static string? TryRead(Document doc, string fieldName)
    {
        foreach (KeyValuePair<string, RedisValue> pair in doc.GetProperties())
        {
            if (string.Equals(pair.Key, fieldName, StringComparison.Ordinal))
            {
                return pair.Value.IsNullOrEmpty ? null : (string)pair.Value!;
            }
        }

        return null;
    }

    private static float? TryParseConfidence(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            ? parsed
            : null;
    }
}
