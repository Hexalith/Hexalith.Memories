// <copyright file="NaturalLanguageSemanticSearchService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging;

/// <summary>Story 9.2 Task 4.9 — library-only KNN search against the natural-language (LLM-authored)
/// semantic index <c>{tenant}:memories:vec:nl</c>. Hits carry the
/// <c>naturalLanguageDescription</c>, <c>descriptionConfidence</c>, and
/// <c>descriptionConfidenceSource</c> fields for operator inspection.
///
/// Exposes both the original vector-only API and the shared search-contract adapter used by
/// <c>axis=nl</c> standalone and hybrid search.</summary>
public sealed partial class NaturalLanguageSemanticSearchService
{
    private readonly INaturalLanguageSemanticSearchAdapter _adapter;
    private readonly ISyntacticEnrichmentAdapter _enrichmentAdapter;
    private readonly EmbeddingClient _embeddingClient;
    private readonly ILogger<NaturalLanguageSemanticSearchService> _logger;

    /// <summary>Initializes a new instance of the <see cref="NaturalLanguageSemanticSearchService"/> class.</summary>
    /// <param name="adapter">The provider-neutral natural-language semantic search adapter.</param>
    /// <param name="enrichmentAdapter">The provider-neutral syntactic enrichment adapter.</param>
    /// <param name="embeddingClient">The embedding client for generating query vectors.</param>
    /// <param name="logger">The logger instance.</param>
    public NaturalLanguageSemanticSearchService(
        INaturalLanguageSemanticSearchAdapter adapter,
        ISyntacticEnrichmentAdapter enrichmentAdapter,
        EmbeddingClient embeddingClient,
        ILogger<NaturalLanguageSemanticSearchService> logger)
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

    /// <summary>Executes natural-language semantic search using the tenant's configured embedding provider.</summary>
    /// <param name="query">The search query parameters.</param>
    /// <param name="embeddingConfig">The tenant's embedding configuration.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Ranked search results adapted to the shared search contract.</returns>
    public Task<SearchResult> SearchAsync(
        SearchQuery query,
        TenantEmbeddingConfig embeddingConfig,
        CancellationToken cancellationToken)
        => SearchAsync(query, embeddingConfig, cancellationToken, allowLowerResultLimit: false);

    /// <summary>Fetches ranked natural-language candidates for hybrid fusion.</summary>
    /// <param name="query">The search filters and internal candidate window.</param>
    /// <param name="embeddingConfig">The tenant's embedding configuration.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Ranked natural-language candidates.</returns>
    internal Task<SearchResult> SearchCandidatesAsync(
        SearchQuery query,
        TenantEmbeddingConfig embeddingConfig,
        CancellationToken cancellationToken)
        => SearchAsync(query, embeddingConfig, cancellationToken, allowLowerResultLimit: true);

    /// <summary>Executes a KNN search against the tenant's natural-language semantic index using a
    /// precomputed query vector. Unlike <see cref="SemanticSearchService"/>, this service does NOT embed
    /// the query text itself — callers supply a vector produced by the same embedding provider + model
    /// that populated the NL index (typically via <c>EmbeddingClient.GenerateAsync</c>).</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="queryVector">The precomputed query vector. Must match the tenant's configured embedding dimensions.</param>
    /// <param name="topK">The number of nearest neighbors to return (clamped to [1, 100]).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Ranked hits carrying the NL-specific description + confidence metadata.</returns>
    public async Task<IReadOnlyList<NaturalLanguageSemanticSearchHit>> SearchAsync(
        string tenantId,
        ReadOnlyMemory<float> queryVector,
        int topK,
        CancellationToken cancellationToken)
        => (await SearchCoreAsync(tenantId, queryVector, topK, cancellationToken).ConfigureAwait(false)).Hits;

    /// <summary>Checks whether an enrichment record contains all required syntactic fields.</summary>
    /// <param name="record">The enrichment record returned by <see cref="ISyntacticEnrichmentAdapter"/>.</param>
    /// <returns><see langword="true"/> when content, sourceUri, and sourceType are all non-empty; otherwise <see langword="false"/>.</returns>
    internal static bool HasRequiredEnrichmentFields(SyntacticEnrichmentRecord? record)
        => record is not null
        && !string.IsNullOrEmpty(record.Content)
        && !string.IsNullOrEmpty(record.SourceUri)
        && !string.IsNullOrEmpty(record.SourceType);

    /// <summary>Adapts a natural-language semantic hit and its syntactic enrichment fields into a <see cref="ScoredResult"/>.</summary>
    /// <param name="hit">The raw natural-language search hit.</param>
    /// <param name="content">The stored document content.</param>
    /// <param name="sourceUri">The stored source URI.</param>
    /// <param name="sourceTypeValue">The raw source-type token.</param>
    /// <param name="caseIdValue">Optional case identifier.</param>
    /// <param name="result">The adapted scored result when parsing succeeds.</param>
    /// <returns><see langword="true"/> when the source type is valid; otherwise <see langword="false"/>.</returns>
    internal static bool TryBuildScoredResult(
        NaturalLanguageSemanticSearchHit hit,
        string content,
        string sourceUri,
        string sourceTypeValue,
        string? caseIdValue,
        [NotNullWhen(true)] out ScoredResult? result)
    {
        ArgumentNullException.ThrowIfNull(hit);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(sourceUri);
        ArgumentNullException.ThrowIfNull(sourceTypeValue);

        if (!Enum.TryParse(sourceTypeValue, ignoreCase: true, out SourceType sourceType))
        {
            result = null;
            return false;
        }

        result = new ScoredResult
        {
            MemoryUnitId = hit.MemoryUnitId,
            Score = hit.Similarity,
            ContentSnippet = SearchSnippetBuilder.FromStoredContent(content),
            SourceUri = sourceUri,
            SourceType = sourceType,
            Axis = "nl",
            CaseId = string.IsNullOrWhiteSpace(caseIdValue) ? null : caseIdValue,
        };
        return true;
    }

    private async Task<SearchResult> SearchAsync(
        SearchQuery query,
        TenantEmbeddingConfig embeddingConfig,
        CancellationToken cancellationToken,
        bool allowLowerResultLimit)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(embeddingConfig);
        TenantIdGuard.Validate(query.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.Query);

        int maxResults = SearchPaginationOptions.NormalizeCandidateSize(query.MaxResults);
        int offset = SearchPaginationOptions.NormalizeOffset(query.Offset);
        int candidateCount = SemanticSearchService.CalculateKnnCandidateCount(
            offset,
            maxResults,
            SemanticSearchService.RequiresServiceSidePostFilter(query));

        float[] queryVector = await _embeddingClient.GenerateAsync(
            query.Query,
            query.TenantId,
            embeddingConfig,
            cancellationToken).ConfigureAwait(false);

        if (queryVector.Length != embeddingConfig.Dimensions)
        {
            throw new SemanticSearchDimensionMismatchException(queryVector.Length, embeddingConfig.Dimensions);
        }

        (IReadOnlyList<NaturalLanguageSemanticSearchHit> hits, bool hasNlIndex) = await SearchCoreAsync(
            query.TenantId,
            queryVector,
            candidateCount,
            cancellationToken,
            allowLowerResultLimit && offset == 0).ConfigureAwait(false);

        if (hits.Count == 0)
        {
            return new SearchResult
            {
                Results = [],
                TotalCount = 0,
                HasIndexedMemoryUnits = hasNlIndex,
                Query = query.Query,
            };
        }

        List<ScoredResult> candidates = await EnrichResultsAsync(
            query.TenantId,
            hits,
            query.SourceTypeFilter,
            query.MetadataQuery,
            cancellationToken).ConfigureAwait(false);

        return new SearchResult
        {
            Results = [.. candidates.Skip(offset).Take(maxResults)],
            TotalCount = candidates.Count,
            HasIndexedMemoryUnits = true,
            Query = query.Query,
        };
    }

    private async Task<(IReadOnlyList<NaturalLanguageSemanticSearchHit> Hits, bool HasIndex)> SearchCoreAsync(
        string tenantId,
        ReadOnlyMemory<float> queryVector,
        int topK,
        CancellationToken cancellationToken,
        bool allowLowerResultLimit = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        if (queryVector.IsEmpty)
        {
            throw new ArgumentException("Query vector must not be empty.", nameof(queryVector));
        }

        int clamped = Math.Clamp(topK, 1, 100);
        byte[] queryVectorBytes = MemoryMarshal.AsBytes(queryVector.Span).ToArray();

        cancellationToken.ThrowIfCancellationRequested();
        NaturalLanguageSearchAdapterResult adapterResult = await _adapter.SearchAsync(
            new NaturalLanguageSearchAdapterRequest(tenantId, queryVectorBytes, clamped, allowLowerResultLimit),
            cancellationToken).ConfigureAwait(false);

        if (!adapterResult.HasIndex)
        {
            LogMissingNlIndex(
                _logger,
                adapterResult.MissingIndexName ?? IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenantId),
                tenantId);
            return ([], false);
        }

        if (adapterResult.Hits.Count == 0)
        {
            return ([], true);
        }

        LogSearchComplete(_logger, adapterResult.Hits.Count, tenantId);
        return (adapterResult.Hits, true);
    }

    private async Task<List<ScoredResult>> EnrichResultsAsync(
        string tenantId,
        IReadOnlyList<NaturalLanguageSemanticSearchHit> hits,
        string? sourceTypeFilter,
        string? metadataQuery,
        CancellationToken cancellationToken)
    {
        string[] memoryUnitIds = new string[hits.Count];
        for (int i = 0; i < hits.Count; i++)
        {
            memoryUnitIds[i] = hits[i].MemoryUnitId;
        }

        IReadOnlyList<SyntacticEnrichmentRecord?> records = await _enrichmentAdapter.GetEnrichmentRecordsAsync(
            tenantId,
            memoryUnitIds,
            includeMetadataText: !string.IsNullOrWhiteSpace(metadataQuery),
            cancellationToken).ConfigureAwait(false);

        var results = new List<ScoredResult>(hits.Count);
        for (int i = 0; i < hits.Count; i++)
        {
            NaturalLanguageSemanticSearchHit hit = hits[i];
            SyntacticEnrichmentRecord? record = i < records.Count ? records[i] : null;

            if (!HasRequiredEnrichmentFields(record))
            {
                LogEnrichmentSkipped(_logger, hit.MemoryUnitId, "syntactic hash missing required fields");
                continue;
            }

            string content = record!.Content!;
            string sourceUri = record.SourceUri!;
            string sourceTypeValue = record.SourceType!;
            string? caseIdValue = record.CaseId;
            string? metadataText = record.MetadataText;

            if (!string.IsNullOrWhiteSpace(sourceTypeFilter)
                && !string.Equals(sourceTypeValue, sourceTypeFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(metadataQuery)
                && (string.IsNullOrEmpty(metadataText) || !metadataText.Contains(metadataQuery, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (TryBuildScoredResult(
                hit,
                content,
                sourceUri,
                sourceTypeValue,
                caseIdValue,
                out ScoredResult? scored))
            {
                results.Add(scored);
            }
            else
            {
                LogEnrichmentSkipped(_logger, hit.MemoryUnitId, $"invalid sourceType '{sourceTypeValue}'");
            }
        }

        return [.. results
            .OrderByDescending(static r => r.Score)
            .ThenBy(static r => r.MemoryUnitId, StringComparer.Ordinal)];
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Natural-language semantic search for tenant {TenantId} returned {HitCount} hits")]
    private static partial void LogSearchComplete(ILogger logger, int hitCount, string tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Natural-language semantic index {IndexName} not found for tenant {TenantId} — returning empty results")]
    private static partial void LogMissingNlIndex(ILogger logger, string indexName, string tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Natural-language enrichment skipped for memory unit {MemoryUnitId}: {Reason}")]
    private static partial void LogEnrichmentSkipped(ILogger logger, string memoryUnitId, string reason);
}
