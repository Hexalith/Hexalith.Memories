// <copyright file="SemanticSearchService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using System.Runtime.InteropServices;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging;

/// <summary>Executes semantic (KNN vector) searches through <see cref="ISemanticSearchAdapter"/> and <see cref="ISyntacticEnrichmentAdapter"/>.</summary>
public sealed partial class SemanticSearchService
{
    private readonly ISemanticSearchAdapter _adapter;
    private readonly ISyntacticEnrichmentAdapter _enrichmentAdapter;
    private readonly EmbeddingClient _embeddingClient;
    private readonly ILogger<SemanticSearchService> _logger;

    /// <summary>Initializes a new instance of the <see cref="SemanticSearchService"/> class.</summary>
    /// <param name="adapter">The provider-neutral semantic vector search adapter.</param>
    /// <param name="enrichmentAdapter">The provider-neutral syntactic enrichment adapter.</param>
    /// <param name="embeddingClient">The embedding client for generating query vectors.</param>
    /// <param name="logger">The logger instance.</param>
    public SemanticSearchService(
        ISemanticSearchAdapter adapter,
        ISyntacticEnrichmentAdapter enrichmentAdapter,
        EmbeddingClient embeddingClient,
        ILogger<SemanticSearchService> logger)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(enrichmentAdapter);
        ArgumentNullException.ThrowIfNull(embeddingClient);
        ArgumentNullException.ThrowIfNull(logger);
        _adapter = adapter;
        _enrichmentAdapter = enrichmentAdapter;
        _embeddingClient = embeddingClient;
        _logger = logger;
    }

    /// <summary>Executes a semantic search using KNN vector similarity against the tenant's semantic vector index.</summary>
    /// <param name="query">The search query parameters.</param>
    /// <param name="embeddingConfig">The tenant's embedding configuration.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Ranked search results with cosine similarity scores.</returns>
    public async Task<SearchResult> SearchAsync(
        SearchQuery query,
        TenantEmbeddingConfig embeddingConfig,
        CancellationToken cancellationToken)
        => await SearchAsync(query, embeddingConfig, graphScopeKeys: null, cancellationToken).ConfigureAwait(false);

    /// <summary>Executes a semantic search using KNN vector similarity with an optional graph-scope key pre-filter.</summary>
    /// <param name="query">The search query parameters.</param>
    /// <param name="embeddingConfig">The tenant's embedding configuration.</param>
    /// <param name="graphScopeKeys">Optional tenant-scoped semantic keys restricting the candidate set.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Ranked search results with cosine similarity scores.</returns>
    internal Task<SearchResult> SearchAsync(
        SearchQuery query,
        TenantEmbeddingConfig embeddingConfig,
        IReadOnlyCollection<string>? graphScopeKeys,
        CancellationToken cancellationToken)
        => SearchAsync(query, embeddingConfig, graphScopeKeys, SearchPaginationOptions.MaxPageSize, cancellationToken);

    /// <summary>Fetches ranked semantic candidates for hybrid fusion.</summary>
    /// <param name="query">The search filters and internal candidate window.</param>
    /// <param name="embeddingConfig">The tenant's embedding configuration.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Ranked semantic candidates.</returns>
    internal Task<SearchResult> SearchCandidatesAsync(
        SearchQuery query,
        TenantEmbeddingConfig embeddingConfig,
        CancellationToken cancellationToken)
        => SearchAsync(query, embeddingConfig, graphScopeKeys: null, SearchPaginationOptions.MaxCandidateWindow, cancellationToken);

    /// <summary>Converts vector COSINE distance to similarity score, clamped to [0.0, 1.0].</summary>
    /// <param name="distance">The COSINE distance from the vector backend (0.0 = identical, 2.0 = opposite).</param>
    /// <returns>Cosine similarity in [0.0, 1.0].</returns>
    internal static double ConvertDistanceToSimilarity(double distance)
        => Math.Clamp(1.0 - distance, 0.0, 1.0);

    /// <summary>Validates that every graph-scope key belongs to <paramref name="tenantId"/>'s semantic keyspace.</summary>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="graphScopeKeys">Candidate semantic keys produced by graph traversal.</param>
    /// <returns>Deduplicated tenant-scoped semantic keys.</returns>
    internal static string[] ValidateGraphScopeKeys(string tenantId, IReadOnlyCollection<string> graphScopeKeys)
    {
        ArgumentNullException.ThrowIfNull(graphScopeKeys);

        string[] keys = [.. graphScopeKeys.Distinct(StringComparer.Ordinal)];
        foreach (string key in keys)
        {
            if (string.IsNullOrEmpty(key) || !IndexSchemaDefinitions.TryParseSemanticMemoryUnitId(tenantId, key, out _))
            {
                throw new ArgumentException(
                    "Graph scope contains a key that is not a tenant-scoped semantic memory-unit key.",
                    nameof(graphScopeKeys));
            }
        }

        return keys;
    }

    /// <summary>Deduplicates chunked KNN results by retaining the highest similarity hit per memory unit.</summary>
    /// <param name="knnResults">The raw memory-unit similarity tuples.</param>
    /// <returns>Deduplicated results ordered by descending similarity, then ascending memory-unit identifier.</returns>
    internal static List<(string MemoryUnitId, double Similarity)> DeduplicateKnnResults(
        IReadOnlyList<(string MemoryUnitId, double Similarity)> knnResults)
        => [.. knnResults
            .GroupBy(static r => r.MemoryUnitId, StringComparer.Ordinal)
            .Select(static g => g
                .OrderByDescending(static r => r.Similarity)
                .ThenBy(static r => r.MemoryUnitId, StringComparer.Ordinal)
                .First())
            .OrderByDescending(static r => r.Similarity)
            .ThenBy(static r => r.MemoryUnitId, StringComparer.Ordinal)];

    /// <summary>Calculates how many nearest-neighbor candidates the vector backend must return to satisfy an offset page.</summary>
    /// <param name="offset">The requested result offset. Negative values are normalized to zero.</param>
    /// <param name="maxResults">The requested page size, already normalized to the public result bounds.</param>
    /// <returns>The number of KNN candidates to request from the vector backend.</returns>
    /// <exception cref="SearchPaginationLimitExceededException">Thrown when the resulting candidate window is too large.</exception>
    internal static int CalculateKnnCandidateCount(int offset, int maxResults)
        => CalculateKnnCandidateCount(offset, maxResults, hasServiceSidePostFilter: false);

    /// <summary>Calculates how many nearest-neighbor candidates the vector backend must return to satisfy an offset page,
    /// expanding the window to the bounded cap when a service-side post-filter (metadata or source-type) is present.</summary>
    /// <param name="offset">The requested result offset. Negative values are normalized to zero.</param>
    /// <param name="maxResults">The requested page size, already normalized to the public result bounds.</param>
    /// <param name="hasServiceSidePostFilter">When <see langword="true"/>, expand the candidate window so filtered recall is preserved (Story 22.6 / A49).</param>
    /// <param name="maxPageSize">The applicable public page or internal candidate size limit.</param>
    /// <returns>The number of KNN candidates to request from the vector backend.</returns>
    /// <exception cref="SearchPaginationLimitExceededException">Thrown when the requested offset page cannot be served within the bounded candidate window.</exception>
    internal static int CalculateKnnCandidateCount(
        int offset,
        int maxResults,
        bool hasServiceSidePostFilter,
        int maxPageSize = SearchPaginationOptions.MaxPageSize)
    {
        // Always validate the base offset page against the bounded cap first: this preserves Story 22.1
        // pagination semantics and the Story 22.3 PAGINATION_LIMIT_EXCEEDED behaviour even when expanding.
        int baseWindow = SearchPaginationOptions.CalculateCandidateWindow("semantic", offset, maxResults, maxPageSize);
        return hasServiceSidePostFilter
            ? Math.Max(baseWindow, SearchPaginationOptions.MaxCandidateWindow)
            : baseWindow;
    }

    /// <summary>Determines whether the query carries a filter that must be applied service-side after KNN enrichment
    /// (metadata text or source type), and therefore requires an expanded candidate window for filtered recall.</summary>
    /// <param name="query">The search query.</param>
    /// <returns><see langword="true"/> when a metadata or source-type post-filter is present.</returns>
    internal static bool RequiresServiceSidePostFilter(SearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return !string.IsNullOrWhiteSpace(query.MetadataQuery)
            || !string.IsNullOrWhiteSpace(query.SourceTypeFilter);
    }

    /// <summary>Builds the escaped KNN pre-filter expression for indexed TAG fields (<c>caseId</c> and <c>cloudeventSubject</c>).</summary>
    /// <param name="caseId">An optional case identifier for TAG filtering.</param>
    /// <param name="cloudEventSubject">An optional CloudEvent subject for TAG filtering.</param>
    /// <returns>The pre-filter expression, or <c>*</c> when no indexed pre-filters are specified.</returns>
    internal static string BuildKnnPreFilterExpression(
        string? caseId,
        string? cloudEventSubject = null)
    {
        List<string> filterParts = [];

        if (!string.IsNullOrWhiteSpace(caseId))
        {
            filterParts.Add($"@caseId:{{{RediSearchQueryEscaper.EscapeTag(caseId)}}}");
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
    /// <returns>The KNN query string.</returns>
    /// <remarks>Story 22.6 (A49): <c>caseId</c> and <c>cloudeventSubject</c> are real indexed TAG fields on the raw
    /// semantic vector hash, so they remain KNN primary filters. <c>sourceType</c> is deliberately NOT emitted here —
    /// it is not indexed on the semantic vector hash, so a <c>@sourceType</c> pre-filter would silently return false
    /// negatives. Source-type recall is instead applied as a bounded service-side post-filter in
    /// <see cref="EnrichResultsAsync"/> over the syntactic hash's <c>sourceType</c> value.</remarks>
    internal static string BuildKnnCandidateQueryString(
        int candidateCount,
        string? caseId,
        string? cloudEventSubject = null)
        => $"{BuildKnnPreFilterExpression(caseId, cloudEventSubject)}=>[KNN {candidateCount} @embedding $query_vec AS __vector_score]";

    /// <summary>Checks whether an enrichment record contains all required syntactic fields.</summary>
    /// <param name="record">The enrichment record returned by <see cref="ISyntacticEnrichmentAdapter"/>.</param>
    /// <returns><see langword="true"/> when content, sourceUri, and sourceType are all non-empty; otherwise <see langword="false"/>.</returns>
    internal static bool HasRequiredEnrichmentFields(SyntacticEnrichmentRecord? record)
        => record is not null
        && !string.IsNullOrEmpty(record.Content)
        && !string.IsNullOrEmpty(record.SourceUri)
        && !string.IsNullOrEmpty(record.SourceType);

    private async Task<SearchResult> SearchAsync(
        SearchQuery query,
        TenantEmbeddingConfig embeddingConfig,
        IReadOnlyCollection<string>? graphScopeKeys,
        int maxPageSize,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(embeddingConfig);
        TenantIdGuard.Validate(query.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.Query);

        string[]? scopedKeys = graphScopeKeys is null
            ? null
            : ValidateGraphScopeKeys(query.TenantId, graphScopeKeys);

        int maxResults = SearchPaginationOptions.NormalizeCandidateSize(query.MaxResults);
        int offset = SearchPaginationOptions.NormalizeOffset(query.Offset);

        // Story 22.6 (A49): metadata and source-type filters are applied service-side after KNN
        // enrichment, so a fixed offset+max candidate window can drop matches that live beyond the
        // nearest neighbours. When such a post-filter is present, expand the KNN candidate window to
        // the bounded cap so filtered recall is preserved without unbounded backend scans.
        int candidateCount = CalculateKnnCandidateCount(offset, maxResults, RequiresServiceSidePostFilter(query), maxPageSize);

        // Step 1: Embed the query text
        long embeddingStart = Environment.TickCount64;
        float[] queryVector = await _embeddingClient.GenerateAsync(
            query.Query, query.TenantId, embeddingConfig, cancellationToken).ConfigureAwait(false);
        long embeddingElapsed = Environment.TickCount64 - embeddingStart;
        LogEmbeddingGenerated(_logger, query.TenantId, queryVector.Length, embeddingElapsed);

        // Step 2: Validate dimensions match config
        if (queryVector.Length != embeddingConfig.Dimensions)
        {
            throw new SemanticSearchDimensionMismatchException(queryVector.Length, embeddingConfig.Dimensions);
        }

        if (scopedKeys is { Length: 0 })
        {
            return new SearchResult
            {
                Results = [],
                TotalCount = 0,
                HasIndexedMemoryUnits = true,
                Query = query.Query,
            };
        }

        // Step 3: Execute KNN search via adapter
        byte[] queryVectorBytes = MemoryMarshal.AsBytes(queryVector.AsSpan()).ToArray();
        string preFilterExpression = BuildKnnPreFilterExpression(query.CaseId, query.CloudEventSubject);
        bool allowLowerResultLimit = maxPageSize == SearchPaginationOptions.MaxCandidateWindow && offset == 0;

        long searchStart = Environment.TickCount64;
        SemanticSearchAdapterResult adapterResult = await _adapter.SearchAsync(
            new SemanticSearchAdapterRequest(
                query.TenantId,
                preFilterExpression,
                queryVectorBytes,
                embeddingConfig.Dimensions,
                candidateCount,
                scopedKeys,
                allowLowerResultLimit),
            cancellationToken).ConfigureAwait(false);

        switch (adapterResult.Status)
        {
            case SemanticSearchBackendStatus.MissingIndex:
                LogMissingVectorIndex(
                    _logger,
                    adapterResult.IndexName ?? IndexSchemaDefinitions.GetSemanticIndexName(query.TenantId),
                    query.TenantId);
                return new SearchResult
                {
                    Results = [],
                    TotalCount = 0,
                    HasIndexedMemoryUnits = false,
                    Query = query.Query,
                };

            case SemanticSearchBackendStatus.QuerySyntaxError:
                LogQuerySyntaxRejected(_logger, query.TenantId, "semantic");
                return new SearchResult
                {
                    Results = [],
                    TotalCount = 0,
                    HasIndexedMemoryUnits = true,
                    Query = query.Query,
                };

            case SemanticSearchBackendStatus.VectorDimensionMismatch:
                LogDimensionMismatch(
                    _logger,
                    adapterResult.IndexName ?? IndexSchemaDefinitions.GetSemanticActiveAliasName(query.TenantId),
                    queryVector.Length,
                    embeddingConfig.Dimensions);
                throw adapterResult.DimensionMismatchCause is not null
                    ? new SemanticSearchDimensionMismatchException(queryVector.Length, embeddingConfig.Dimensions, adapterResult.DimensionMismatchCause)
                    : new SemanticSearchDimensionMismatchException(queryVector.Length, embeddingConfig.Dimensions);
        }

        if (adapterResult.Hits.Count == 0)
        {
            return new SearchResult
            {
                Results = [],
                TotalCount = 0,
                HasIndexedMemoryUnits = adapterResult.HasIndexedMemoryUnits,
                Query = query.Query,
            };
        }

        // Step 4: Convert cosine distances to similarity scores and deduplicate chunks
        List<(string MemoryUnitId, double Similarity)> knnResults = new(adapterResult.Hits.Count);
        foreach (SemanticSearchHit hit in adapterResult.Hits)
        {
            knnResults.Add((hit.MemoryUnitId, ConvertDistanceToSimilarity(hit.Distance)));
        }

        knnResults = DeduplicateKnnResults(knnResults);

        // Step 5: Enrich from syntactic records (source-type and metadataQuery post-filtered here)
        List<ScoredResult> candidateResults = await EnrichResultsAsync(
            query.TenantId,
            knnResults,
            query.SourceTypeFilter,
            query.MetadataQuery,
            cancellationToken).ConfigureAwait(false);
        List<ScoredResult> results = [.. candidateResults.Skip(offset).Take(maxResults)];

        long searchElapsed = Environment.TickCount64 - searchStart;
        LogSemanticSearchComplete(_logger, results.Count, searchElapsed);

        return new SearchResult
        {
            Results = results,
            TotalCount = candidateResults.Count,
            HasIndexedMemoryUnits = true,
            Query = query.Query,
        };
    }

    private async Task<List<ScoredResult>> EnrichResultsAsync(
        string tenantId,
        List<(string MemoryUnitId, double Similarity)> knnResults,
        string? sourceTypeFilter,
        string? metadataQuery,
        CancellationToken cancellationToken)
    {
        string[] memoryUnitIds = new string[knnResults.Count];
        for (int i = 0; i < knnResults.Count; i++)
        {
            memoryUnitIds[i] = knnResults[i].MemoryUnitId;
        }

        IReadOnlyList<SyntacticEnrichmentRecord?> records = await _enrichmentAdapter.GetEnrichmentRecordsAsync(
            tenantId,
            memoryUnitIds,
            includeMetadataText: !string.IsNullOrWhiteSpace(metadataQuery),
            cancellationToken).ConfigureAwait(false);

        var results = new List<ScoredResult>(knnResults.Count);
        for (int i = 0; i < knnResults.Count; i++)
        {
            (string memoryUnitId, double similarity) = knnResults[i];
            SyntacticEnrichmentRecord? record = i < records.Count ? records[i] : null;

            // Skip if syntactic hash is missing or any required enrichment field is empty
            if (!HasRequiredEnrichmentFields(record))
            {
                LogEnrichmentSkipped(_logger, memoryUnitId, "syntactic hash missing required fields");
                continue;
            }

            string content = record!.Content!;
            string sourceUri = record.SourceUri!;
            string sourceTypeValue = record.SourceType!;
            string? caseIdValue = record.CaseId;
            string? metadataText = record.MetadataText;

            // Story 22.6 (A49): source-type is not indexed on the raw semantic vector hash, so it is
            // applied here as a bounded post-filter over the syntactic hash's sourceType value rather
            // than as a fake KNN @sourceType pre-filter that would silently drop matches.
            if (!string.IsNullOrWhiteSpace(sourceTypeFilter)
                && !string.Equals(sourceTypeValue, sourceTypeFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Post-filter: metadataQuery cannot be a KNN pre-filter (TEXT fields unsupported)
            if (!string.IsNullOrWhiteSpace(metadataQuery)
                && (string.IsNullOrEmpty(metadataText) || !metadataText.Contains(metadataQuery, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (!Enum.TryParse(sourceTypeValue, ignoreCase: true, out SourceType sourceType))
            {
                LogEnrichmentSkipped(_logger, memoryUnitId, $"invalid sourceType '{sourceTypeValue}'");
                continue;
            }

            results.Add(new ScoredResult
            {
                MemoryUnitId = memoryUnitId,
                Score = similarity,
                ContentSnippet = SearchSnippetBuilder.FromStoredContent(content),
                SourceUri = sourceUri,
                SourceType = sourceType,
                Axis = "semantic",
                CaseId = string.IsNullOrWhiteSpace(caseIdValue) ? null : caseIdValue,
            });
        }

        return [.. results
            .OrderByDescending(static r => r.Score)
            .ThenBy(static r => r.MemoryUnitId, StringComparer.Ordinal)];
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Semantic search complete: {ResultCount} results in {LatencyMs}ms")]
    private static partial void LogSemanticSearchComplete(ILogger logger, int resultCount, long latencyMs);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Embedding generated for tenant {TenantId}: {Dimensions} dimensions in {ElapsedMs}ms")]
    private static partial void LogEmbeddingGenerated(ILogger logger, string tenantId, int dimensions, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Enrichment skipped for memory unit {MemoryUnitId}: {Reason}")]
    private static partial void LogEnrichmentSkipped(ILogger logger, string memoryUnitId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Redis Vector index {IndexName} not found for tenant {TenantId} — returning empty results")]
    private static partial void LogMissingVectorIndex(ILogger logger, string indexName, string tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RediSearch rejected sanitized {Axis} query syntax for tenant {TenantId} — returning empty results")]
    private static partial void LogQuerySyntaxRejected(ILogger logger, string tenantId, string axis);

    [LoggerMessage(Level = LogLevel.Error, Message = "Dimension mismatch on index {IndexName}: query has {QueryDimensions} dims, config expects {ConfigDimensions} dims")]
    private static partial void LogDimensionMismatch(ILogger logger, string indexName, int queryDimensions, int configDimensions);
}
