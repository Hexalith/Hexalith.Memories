// <copyright file="RedisSyntacticSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.Redis;

using System.Globalization;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Search;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NRedisStack.Search;

using StackExchange.Redis;

/// <summary>RediSearch-backed implementation of <see cref="ISyntacticSearchAdapter"/>.</summary>
internal sealed partial class RedisSyntacticSearchAdapter(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    ILogger<RedisSyntacticSearchAdapter> logger) : ISyntacticSearchAdapter
{
    /// <summary>Explicit RediSearch BM25-family scorer used by all syntactic search paths.</summary>
    internal const string RedisSearchScorerName = "BM25STD";

    /// <inheritdoc />
    public async Task<SyntacticSearchAdapterResult> SearchAsync(
        SyntacticSearchAdapterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase db = redis.GetDatabase();
        string indexName = IndexSchemaDefinitions.GetSyntacticIndexName(request.TenantId);
        string queryString = await SourcePublicationVisibility.FilterQueryAsync(
            db,
            request.TenantId,
            request.QueryString,
            indexName).ConfigureAwait(false);

        RedisKey[]? scopedKeys = null;
        if (request.GraphScopeKeys is not null)
        {
            scopedKeys = [.. request.GraphScopeKeys.Select(static key => (RedisKey)key)];
            if (scopedKeys.Length == 0)
            {
                return new SyntacticSearchAdapterResult(
                    [],
                    0,
                    await HasIndexedMemoryUnitsAsync(db, indexName).ConfigureAwait(false),
                    SyntacticSearchBackendStatus.Ok,
                    indexName);
            }
        }

        int maxResults = request.MaxResults;
        int offset = request.Offset;

        try
        {
            // Score-only FT.SEARCH heaps have no unique order across separate LIMIT windows.
            // Order raw positions before hydration so stale hashes still consume their positions.
            RedisResult window;
            try
            {
                window = await ExecuteCompleteQueryAsync(
                    db,
                    "AGGREGATE",
                    BuildOrderedWindowArguments(indexName, queryString, scopedKeys, offset, maxResults)).ConfigureAwait(false);
            }
            catch (RedisServerException ex) when (request.AllowBoundedPrefix && offset == 0
                && RediSearchErrorClassifier.TryGetLowerResultLimit(ex, maxResults, out int resultLimit))
            {
                // RediSearch refuses LIMIT counts beyond MAXAGGREGATERESULTS. Retry the
                // explicit smaller prefix and require the same completed profile and full hydration.
                maxResults = resultLimit;
                window = await ExecuteCompleteQueryAsync(
                    db,
                    "AGGREGATE",
                    BuildOrderedWindowArguments(indexName, queryString, scopedKeys, offset, maxResults)).ConfigureAwait(false);
            }

            (long totalResults, RedisKey[] orderedKeys) = ParseOrderedWindow(window);
            long expectedRows = Math.Min(maxResults, Math.Max(0L, totalResults - offset));
            if (orderedKeys.LongLength != expectedRows)
            {
                // MAXAGGREGATERESULTS can cap the sorter's retained prefix below MAXSEARCHRESULTS.
                // In that deployment a valid deep SEARCH offset must fail rather than look exhausted.
                throw new RedisConnectionException(
                    ConnectionFailureType.ProtocolFailure,
                    CommandFlags.None,
                    "Incomplete RediSearch ordered window; the configured aggregate result limit cannot serve the requested raw offset.");
            }

            List<ScoredResult> results = [];
            if (orderedKeys.Length > 0)
            {
                RedisResult hydrated;
                try
                {
                    hydrated = await ExecuteCompleteQueryAsync(
                        db,
                        "SEARCH",
                        BuildGraphScopedSearchArguments(indexName, queryString, orderedKeys, 0, orderedKeys.Length)).ConfigureAwait(false);
                }
                catch (RedisServerException ex) when (request.AllowBoundedPrefix && offset == 0
                    && RediSearchErrorClassifier.TryGetLowerResultLimit(ex, orderedKeys.Length, out int resultLimit))
                {
                    // MAXSEARCHRESULTS can be smaller than the aggregate limit. Hydrate only
                    // the bounded prefix selected by the same canonical score and key order.
                    orderedKeys = orderedKeys[..resultLimit];
                    hydrated = await ExecuteCompleteQueryAsync(
                        db,
                        "SEARCH",
                        BuildGraphScopedSearchArguments(indexName, queryString, orderedKeys, 0, orderedKeys.Length)).ConfigureAwait(false);
                }

                ValidateHydratedKeys(hydrated, orderedKeys);
                (long hydratedCount, List<ScoredResult> hydratedResults) = ParseRawSearchResult(hydrated, request.TenantId);
                if (hydratedCount != orderedKeys.Length)
                {
                    throw new RedisConnectionException(
                        ConnectionFailureType.ProtocolFailure,
                        CommandFlags.None,
                        "Incomplete RediSearch ordered window hydration; retry against an unchanged index.");
                }

                Dictionary<string, ScoredResult> byId = new(hydratedResults.Count, StringComparer.Ordinal);
                foreach (ScoredResult item in hydratedResults)
                {
                    byId[item.MemoryUnitId] = item;
                }

                results = new List<ScoredResult>(orderedKeys.Length);
                foreach (RedisKey key in orderedKeys)
                {
                    string memoryUnitId = IndexSchemaDefinitions.TryParseSyntacticMemoryUnitId(request.TenantId, key, out string parsedId)
                        ? parsedId
                        : key.ToString();
                    if (byId.TryGetValue(memoryUnitId, out ScoredResult? result))
                    {
                        results.Add(result);
                    }
                }
            }

            bool hasIndexed = totalResults > 0 || await HasIndexedMemoryUnitsAsync(db, indexName).ConfigureAwait(false);
            return new SyntacticSearchAdapterResult(results, totalResults, hasIndexed, SyntacticSearchBackendStatus.Ok, indexName);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsMissingIndexError(ex))
        {
            return new SyntacticSearchAdapterResult([], 0, false, SyntacticSearchBackendStatus.MissingIndex, indexName);
        }
        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsQuerySyntaxError(ex))
        {
            return new SyntacticSearchAdapterResult([], 0, true, SyntacticSearchBackendStatus.QuerySyntaxError, indexName);
        }
    }

    /// <summary>Maps a RediSearch document to a scored result record.</summary>
    /// <param name="doc">The RediSearch document.</param>
    /// <param name="tenantId">The tenant identifier for ID prefix stripping.</param>
    /// <returns>A scored result with extracted fields.</returns>
    internal static ScoredResult MapDocumentToScoredResult(Document doc, string tenantId)
    {
        string memoryUnitId = IndexSchemaDefinitions.TryParseSyntacticMemoryUnitId(tenantId, (RedisKey)doc.Id, out string parsedMemoryUnitId)
            ? parsedMemoryUnitId
            : doc.Id;

        string content = (string)doc["content"]!;
        string sourceUri = (string)doc["sourceUri"]!;
        string sourceTypeValue = (string)doc["sourceType"]!;
        RedisValue caseIdField = doc["caseId"];
        string? caseIdValue = caseIdField.IsNullOrEmpty ? null : caseIdField.ToString();

        _ = Enum.TryParse(sourceTypeValue, ignoreCase: true, out SourceType sourceType);

        return new ScoredResult
        {
            MemoryUnitId = memoryUnitId,
            Score = doc.Score,
            ContentSnippet = SearchSnippetBuilder.FromHighlightedContent(content, content),
            SourceUri = sourceUri,
            SourceType = sourceType,
            Axis = "syntactic",
            CaseId = string.IsNullOrWhiteSpace(caseIdValue) ? null : caseIdValue,
        };
    }

    /// <summary>Builds a BM25-ordered raw window with the unique Redis key breaking score ties.</summary>
    /// <param name="indexName">The tenant-scoped index.</param>
    /// <param name="queryString">The escaped query including visibility and attribute filters.</param>
    /// <param name="graphScopeKeys">Optional validated graph keys applied before selection.</param>
    /// <param name="offset">The raw offset.</param>
    /// <param name="maxResults">The normalized window size.</param>
    /// <returns>The aggregation arguments.</returns>
    internal static List<object> BuildOrderedWindowArguments(
        string indexName,
        string queryString,
        IReadOnlyList<RedisKey>? graphScopeKeys,
        int offset,
        int maxResults)
    {
        List<object> args = [indexName, queryString];
        if (graphScopeKeys is not null)
        {
            args.Add("INKEYS");
            args.Add(graphScopeKeys.Count);
            args.AddRange(graphScopeKeys.Select(static key => (object)key));
        }

        args.AddRange([
            "ADDSCORES", "SCORER", RedisSearchScorerName,
            "LOAD", 1, "__key",
            "SORTBY", 4, "@__score", "DESC", "@__key", "ASC",
            "MAX", (long)offset + maxResults,
            "LIMIT", offset, maxResults,
            "DIALECT", 2,
        ]);
        return args;
    }

    /// <summary>Builds a RediSearch <see cref="Query"/> with highlight and summary directives.</summary>
    /// <param name="queryString">The escaped query expression.</param>
    /// <param name="offset">The pagination offset.</param>
    /// <param name="maxResults">The page size.</param>
    /// <returns>The configured RediSearch query.</returns>
    internal static Query BuildRedisQuery(string queryString, int offset, int maxResults)
        => new Query(queryString)
            .SetWithScores(true)
            .SetScorer(RedisSearchScorerName)
            .HighlightFields("content")
            .SummarizeFields(SearchSnippetBuilder.MaxSnippetLength, 1, " ... ", "content")
            .Limit(offset, maxResults)
            .Dialect(2)
            .ReturnFields("content", "sourceUri", "sourceType", "caseId", "metadataJson", "ingestedBy", "ingestedAt");

    /// <summary>Builds raw <c>FT.SEARCH</c> arguments scoped to <paramref name="graphScopeKeys"/> via <c>INKEYS</c>.</summary>
    /// <param name="indexName">The tenant-scoped index name.</param>
    /// <param name="queryString">The escaped query string.</param>
    /// <param name="graphScopeKeys">The validated Redis keys.</param>
    /// <param name="offset">The pagination offset.</param>
    /// <param name="maxResults">The maximum number of results.</param>
    /// <returns>The argument list for <c>FT.SEARCH</c>.</returns>
    internal static List<object> BuildGraphScopedSearchArguments(
        string indexName,
        string queryString,
        IReadOnlyList<RedisKey> graphScopeKeys,
        int offset,
        int maxResults)
    {
        List<object> args = new(graphScopeKeys.Count + 28)
        {
            indexName,
            queryString,
            "INKEYS",
            graphScopeKeys.Count,
        };

        foreach (RedisKey key in graphScopeKeys)
        {
            args.Add(key);
        }

        args.Add("WITHSCORES");
        args.Add("SCORER");
        args.Add(RedisSearchScorerName);
        args.Add("HIGHLIGHT");
        args.Add("FIELDS");
        args.Add(1);
        args.Add("content");
        args.Add("SUMMARIZE");
        args.Add("FIELDS");
        args.Add(1);
        args.Add("content");
        args.Add("FRAGS");
        args.Add(1);
        args.Add("LEN");
        args.Add(SearchSnippetBuilder.MaxSnippetLength);
        args.Add("SEPARATOR");
        args.Add(" ... ");
        args.Add("RETURN");
        args.Add(4);
        args.Add("content");
        args.Add("sourceUri");
        args.Add("sourceType");
        args.Add("caseId");
        args.Add("LIMIT");
        args.Add(offset);
        args.Add(maxResults);
        args.Add("DIALECT");
        args.Add(2);

        return args;
    }

    private static async Task<RedisResult> ExecuteCompleteQueryAsync(IDatabase db, string queryType, List<object> arguments)
    {
        List<object> profileArguments = [arguments[0], queryType, "LIMITED", "QUERY", .. arguments.Skip(1)];
        RedisResult raw = await db.ExecuteAsync("FT.PROFILE", profileArguments, CommandFlags.None).ConfigureAwait(false);
        RedisResult[] values = (RedisResult[]?)raw ?? [];
        RedisResult result;
        RedisResult profile;
        if (values.Length == 2 && values[0].Resp2Type == ResultType.Array)
        {
            result = values[0];
            profile = values[1];
        }
        else
        {
            Dictionary<string, RedisResult> map = BuildResultMap(values);
            if (!map.TryGetValue("profile", out RedisResult? profileValue))
            {
                throw new RedisConnectionException(ConnectionFailureType.ProtocolFailure, CommandFlags.None, "Incomplete RediSearch execution; completion profile is missing.");
            }

            result = raw!;
            profile = profileValue!;
        }

        if (!ValidateProfileWarnings(profile))
        {
            throw new RedisConnectionException(ConnectionFailureType.ProtocolFailure, CommandFlags.None, "Incomplete RediSearch execution; completion warning is missing.");
        }

        return result;
    }

    private static bool ValidateProfileWarnings(RedisResult profile)
    {
        if (profile.Resp2Type != ResultType.Array)
        {
            return false;
        }

        RedisResult[] entries = (RedisResult[]?)profile ?? [];
        bool foundWarning = false;
        for (int i = 0; i < entries.Length;)
        {
            if (entries[i].Resp2Type == ResultType.Array)
            {
                foundWarning |= ValidateProfileWarnings(entries[i++]);
                continue;
            }

            if (string.Equals(entries[i].ToString(), "Warning", StringComparison.OrdinalIgnoreCase))
            {
                foundWarning = true;
                if (i + 1 < entries.Length && !string.Equals(entries[i + 1].ToString(), "None", StringComparison.OrdinalIgnoreCase))
                {
                    string warning = entries[i + 1].ToString();
                    if (warning.Contains("timeout", StringComparison.OrdinalIgnoreCase)
                        || warning.Contains("timed out", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new RedisTimeoutException(CommandFlags.None, "Incomplete RediSearch execution; query profile reported a timeout.", CommandStatus.Unknown);
                    }

                    throw new RedisConnectionException(ConnectionFailureType.ProtocolFailure, CommandFlags.None, "Incomplete RediSearch execution; query profile reported a warning.");
                }
            }
            else if (i + 1 < entries.Length && entries[i + 1].Resp2Type == ResultType.Array)
            {
                foundWarning |= ValidateProfileWarnings(entries[i + 1]);
            }

            i += 2;
        }

        return foundWarning;
    }

    private static (long TotalResults, RedisKey[] Keys) ParseOrderedWindow(RedisResult rawResult)
    {
        RedisResult[] values = (RedisResult[]?)rawResult ?? [];
        if (values.Length == 0)
        {
            throw new RedisConnectionException(ConnectionFailureType.ProtocolFailure, CommandFlags.None, "Incomplete RediSearch ordered window response.");
        }

        if (long.TryParse(values[0].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long total))
        {
            RedisKey[] keys = new RedisKey[values.Length - 1];
            for (int i = 1; i < values.Length; i++)
            {
                keys[i - 1] = (RedisKey)ReadRequiredField(values[i], "__key");
            }

            return (total, keys);
        }

        Dictionary<string, RedisResult> map = BuildResultMap(values);
        total = long.Parse(map["total_results"].ToString(), CultureInfo.InvariantCulture);
        RedisResult[] rows = (RedisResult[]?)map["results"] ?? [];
        RedisKey[] resp3Keys = new RedisKey[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            Dictionary<string, RedisResult> fields = BuildResultMap((RedisResult[]?)rows[i] ?? []);
            resp3Keys[i] = (RedisKey)ReadRequiredField(fields["extra_attributes"], "__key");
        }

        return (total, resp3Keys);
    }

    private static async Task<bool> HasIndexedMemoryUnitsAsync(IDatabase db, string indexName)
    {
        RedisResult countResult = await ExecuteCompleteQueryAsync(db, "SEARCH", [indexName, "*", "LIMIT", 0, 0, "DIALECT", 2]).ConfigureAwait(false);
        RedisResult[] values = (RedisResult[]?)countResult ?? [];
        return values.Length > 0 && (long.TryParse(values[0].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long total)
            ? total > 0
            : long.Parse(BuildResultMap(values)["total_results"].ToString(), CultureInfo.InvariantCulture) > 0);
    }

    private static bool TryMapHydratedDocument(
        RedisKey documentId,
        double score,
        RedisResult? fieldResult,
        string tenantId,
        out ScoredResult? result)
    {
        RedisResult[] rawFields = (RedisResult[]?)fieldResult ?? [];
        string? content = null;
        string? sourceUri = null;
        string? sourceTypeValue = null;
        string? caseIdValue = null;
        for (int i = 0; i < rawFields.Length - 1; i += 2)
        {
            switch (rawFields[i].ToString())
            {
                case "content":
                    content = rawFields[i + 1].ToString();
                    break;
                case "sourceUri":
                    sourceUri = rawFields[i + 1].ToString();
                    break;
                case "sourceType":
                    sourceTypeValue = rawFields[i + 1].ToString();
                    break;
                case "caseId":
                    caseIdValue = rawFields[i + 1].ToString();
                    break;
            }
        }

        if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(sourceUri) || string.IsNullOrEmpty(sourceTypeValue))
        {
            result = null;
            return false;
        }

        string memoryUnitId = IndexSchemaDefinitions.TryParseSyntacticMemoryUnitId(tenantId, documentId, out string parsedMemoryUnitId)
            ? parsedMemoryUnitId
            : documentId.ToString();

        _ = Enum.TryParse(sourceTypeValue, ignoreCase: true, out SourceType sourceType);

        result = new ScoredResult
        {
            MemoryUnitId = memoryUnitId,
            Score = score,
            ContentSnippet = SearchSnippetBuilder.FromHighlightedContent(content, content),
            SourceUri = sourceUri,
            SourceType = sourceType,
            Axis = "syntactic",
            CaseId = string.IsNullOrWhiteSpace(caseIdValue) ? null : caseIdValue,
        };
        return true;
    }

    private static void ValidateHydratedKeys(RedisResult rawResult, IReadOnlyCollection<RedisKey> selectedKeys)
    {
        RedisResult[] values = (RedisResult[]?)rawResult ?? [];
        int returnedCount = 0;
        HashSet<RedisKey> returnedSet = new(selectedKeys.Count);
        if (values.Length > 0 && long.TryParse(values[0].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            if ((values.Length - 1) % 3 == 0)
            {
                returnedCount = (values.Length - 1) / 3;
                for (int i = 0; i < returnedCount; i++)
                {
                    _ = returnedSet.Add((RedisKey)values[1 + (i * 3)].ToString());
                }
            }
        }
        else
        {
            Dictionary<string, RedisResult> map = BuildResultMap(values);
            RedisResult[] documents = map.TryGetValue("results", out RedisResult? rows) ? (RedisResult[]?)rows ?? [] : [];
            returnedCount = documents.Length;
            for (int i = 0; i < documents.Length; i++)
            {
                Dictionary<string, RedisResult> fields = BuildResultMap((RedisResult[]?)documents[i] ?? []);
                _ = returnedSet.Add(fields.TryGetValue("id", out RedisResult? id) ? (RedisKey)id.ToString() : (RedisKey)string.Empty);
            }
        }

        if (returnedCount != selectedKeys.Count || returnedSet.Count != selectedKeys.Count || !returnedSet.IsSubsetOf(selectedKeys))
        {
            throw new RedisConnectionException(
                ConnectionFailureType.ProtocolFailure,
                CommandFlags.None,
                "Incomplete RediSearch ordered window hydration; returned identities do not match the selected raw positions.");
        }
    }

    private (long TotalResults, List<ScoredResult> Results) ParseRawSearchResult(RedisResult rawResult, string tenantId)
    {
        RedisResult[] values = (RedisResult[]?)rawResult ?? [];
        if (values.Length == 0)
        {
            return (0, []);
        }

        return long.TryParse(values[0].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long legacyTotal)
            ? ParseLegacyArraySearchResult(values, legacyTotal, tenantId)
            : ParseRespMapSearchResult(values, tenantId);
    }

    private (long TotalResults, List<ScoredResult> Results) ParseLegacyArraySearchResult(
        RedisResult[] values,
        long totalResults,
        string tenantId)
    {
        List<ScoredResult> results = new(Math.Max(0, (values.Length - 1) / 3));

        for (int i = 1; i < values.Length;)
        {
            RedisKey documentId = values[i++].ToString();
            if (i >= values.Length)
            {
                break;
            }

            double score = double.Parse(values[i++].ToString(), CultureInfo.InvariantCulture);
            if (i >= values.Length)
            {
                break;
            }

            if (!TryMapHydratedDocument(documentId, score, values[i++], tenantId, out ScoredResult? mapped))
            {
                LogStaleEntry(logger, documentId.ToString(), tenantId);
                continue;
            }

            results.Add(mapped!);
        }

        return (totalResults, results);
    }

    private (long TotalResults, List<ScoredResult> Results) ParseRespMapSearchResult(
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

        if (!map.TryGetValue("results", out RedisResult? resultsValue))
        {
            return (totalResults, []);
        }

        RedisResult[] docs = (RedisResult[]?)resultsValue ?? [];
        List<ScoredResult> results = new(docs.Length);
        foreach (RedisResult docResult in docs)
        {
            RedisResult[]? docEntries = (RedisResult[]?)docResult;
            if (docEntries is null)
            {
                continue;
            }

            Dictionary<string, RedisResult> doc = BuildResultMap(docEntries);
            RedisKey documentId = doc.TryGetValue("id", out RedisResult? idValue) ? idValue.ToString() : (RedisKey)string.Empty;
            double score = doc.TryGetValue("score", out RedisResult? scoreValue)
                && double.TryParse(scoreValue.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedScore)
                    ? parsedScore
                    : 0.0;
            doc.TryGetValue("extra_attributes", out RedisResult? attributes);
            if (!TryMapHydratedDocument(documentId, score, attributes, tenantId, out ScoredResult? mapped))
            {
                LogStaleEntry(logger, documentId.ToString(), tenantId);
                continue;
            }

            results.Add(mapped!);
        }

        return (totalResults, results);
    }

    private static Dictionary<string, RedisResult> BuildResultMap(RedisResult[] entries)
    {
        Dictionary<string, RedisResult> map = new(entries.Length / 2, StringComparer.Ordinal);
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

    private static string ReadRequiredField(RedisResult fieldResult, string targetName)
    {
        RedisResult[] rawFields = (RedisResult[]?)fieldResult ?? [];
        for (int i = 0; i < rawFields.Length - 1; i += 2)
        {
            if (string.Equals(rawFields[i].ToString(), targetName, StringComparison.Ordinal))
            {
                return rawFields[i + 1].ToString();
            }
        }

        throw new KeyNotFoundException($"Field '{targetName}' was not present in RediSearch response.");
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping stale index entry {DocumentId} for tenant {TenantId} — missing required fields")]
    private static partial void LogStaleEntry(ILogger logger, string documentId, string tenantId);
}
