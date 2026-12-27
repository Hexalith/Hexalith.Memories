// <copyright file="GraphScopedSearch.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Logging;

/// <summary>
/// Graph-scoped search: traverses the tenant graph via <see cref="IGraphSearchAdapter"/> to find
/// structurally connected memory units, then either enriches via <see cref="ISyntacticEnrichmentAdapter"/>
/// (Mode 1: pure graph traversal) or runs an inner search and scopes results to the graph neighborhood
/// (Mode 2: graph-scoped syntactic/semantic).
/// </summary>
public sealed partial class GraphScopedSearch
{
    private readonly IGraphSearchAdapter _graphAdapter;
    private readonly ISyntacticEnrichmentAdapter _enrichmentAdapter;
    private readonly ILogger<GraphScopedSearch> _logger;

    /// <summary>Initializes a new instance of the <see cref="GraphScopedSearch"/> class.</summary>
    /// <param name="graphAdapter">The provider-neutral graph search adapter.</param>
    /// <param name="enrichmentAdapter">The provider-neutral syntactic enrichment adapter.</param>
    /// <param name="logger">The logger instance.</param>
    public GraphScopedSearch(
        IGraphSearchAdapter graphAdapter,
        ISyntacticEnrichmentAdapter enrichmentAdapter,
        ILogger<GraphScopedSearch> logger)
    {
        ArgumentNullException.ThrowIfNull(graphAdapter);
        ArgumentNullException.ThrowIfNull(enrichmentAdapter);
        ArgumentNullException.ThrowIfNull(logger);
        _graphAdapter = graphAdapter;
        _enrichmentAdapter = enrichmentAdapter;
        _logger = logger;
    }

    /// <summary>
    /// Graph-scoped search: traverses the tenant graph, then either enriches from syntactic records (Mode 1)
    /// or runs an inner search scoped to the graph neighborhood (Mode 2).
    /// </summary>
    /// <param name="query">The search query parameters.</param>
    /// <param name="startNodeId">The memory unit ID to start graph traversal from.</param>
    /// <param name="depth">Maximum traversal depth (0-10).</param>
    /// <param name="innerSearch">Optional delegate for inner axis search (Mode 2). If null, performs pure graph traversal (Mode 1).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <param name="scopedInnerSearch">Optional delegate for key-scoped inner axis search (Mode 2).</param>
    /// <param name="graphScopeKeyBuilder">Key builder translating <c>(tenantId, nodeId)</c> into a storage key for <paramref name="scopedInnerSearch"/>.</param>
    /// <returns>Search results constrained to the graph scope.</returns>
    public Task<SearchResult> SearchAsync(
        SearchQuery query,
        string startNodeId,
        int depth,
        Func<SearchQuery, Task<SearchResult>>? innerSearch = null,
        CancellationToken cancellationToken = default,
        Func<SearchQuery, IReadOnlyCollection<string>, Task<SearchResult>>? scopedInnerSearch = null,
        Func<string, string, string>? graphScopeKeyBuilder = null)
        => SearchAsync(query, startNodeId, depth, innerSearch, cancellationToken, scopedInnerSearch, graphScopeKeyBuilder, SearchPaginationOptions.MaxPageSize);

    /// <summary>Fetches ranked graph candidates for hybrid fusion.</summary>
    /// <param name="query">The search filters and internal candidate window.</param>
    /// <param name="startNodeId">The memory unit ID to start graph traversal from.</param>
    /// <param name="depth">Maximum traversal depth (0-10).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Ranked graph candidates.</returns>
    internal Task<SearchResult> SearchCandidatesAsync(SearchQuery query, string startNodeId, int depth, CancellationToken cancellationToken)
        => SearchAsync(query, startNodeId, depth, innerSearch: null, cancellationToken, scopedInnerSearch: null, graphScopeKeyBuilder: null, SearchPaginationOptions.MaxCandidateWindow);

    /// <summary>Computes the normalized proximity score for a graph hop distance.</summary>
    /// <param name="hopDistance">The non-negative hop distance.</param>
    /// <returns>A normalized proximity score in (0, 1].</returns>
    internal static double ComputeProximityScore(int hopDistance)
        => ScoreNormalizer.NormalizeGraphProximity(hopDistance);

    /// <summary>Filters inner search results to those whose memory unit identifier appears in <paramref name="nodeIds"/>.</summary>
    /// <param name="results">The inner search results.</param>
    /// <param name="nodeIds">The allowed graph node identifiers.</param>
    /// <returns>The filtered results preserving input order.</returns>
    internal static List<ScoredResult> FilterToGraphScope(
        IReadOnlyList<ScoredResult> results,
        HashSet<string> nodeIds)
    {
        List<ScoredResult> filtered = [];
        foreach (ScoredResult result in results)
        {
            if (nodeIds.Contains(result.MemoryUnitId))
            {
                filtered.Add(result);
            }
        }

        return filtered;
    }

    private Task<SearchResult> SearchAsync(
        SearchQuery query,
        string startNodeId,
        int depth,
        Func<SearchQuery, Task<SearchResult>>? innerSearch,
        CancellationToken cancellationToken,
        Func<SearchQuery, IReadOnlyCollection<string>, Task<SearchResult>>? scopedInnerSearch,
        Func<string, string, string>? graphScopeKeyBuilder,
        int maxPageSize)
    {
        ArgumentNullException.ThrowIfNull(query);
        TenantIdGuard.Validate(query.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(startNodeId);

        return _graphAdapter.ExecuteWithinReadGateAsync(
            query.TenantId,
            ct => SearchCoreAsync(query, startNodeId, depth, innerSearch, ct, scopedInnerSearch, graphScopeKeyBuilder, maxPageSize),
            cancellationToken);
    }

    private async Task<SearchResult> SearchCoreAsync(
        SearchQuery query,
        string startNodeId,
        int depth,
        Func<SearchQuery, Task<SearchResult>>? innerSearch,
        CancellationToken cancellationToken,
        Func<SearchQuery, IReadOnlyCollection<string>, Task<SearchResult>>? scopedInnerSearch,
        Func<string, string, string>? graphScopeKeyBuilder,
        int maxPageSize)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(startNodeId);

        SearchQuery normalizedQuery = query with
        {
            MaxResults = Math.Clamp(query.MaxResults, 1, maxPageSize),
            Offset = SearchPaginationOptions.NormalizeOffset(query.Offset),
        };
        int candidateWindow = SearchPaginationOptions.CalculateCandidateWindow(
            "graph-scoped",
            normalizedQuery.Offset,
            normalizedQuery.MaxResults,
            maxPageSize);

        // Stage 1: Traverse tenant graph via adapter
        GraphTraversalResult traversal = await _graphAdapter.TraverseFromNodeAsync(
            normalizedQuery.TenantId,
            startNodeId,
            depth,
            normalizedQuery.CaseId,
            cancellationToken).ConfigureAwait(false);

        if (!traversal.GraphFound)
        {
            LogGraphNotFound(_logger, normalizedQuery.TenantId);
            return new SearchResult
            {
                Results = [],
                TotalCount = 0,
                HasIndexedMemoryUnits = false,
                Query = startNodeId,
            };
        }

        LogGraphTraversalComplete(
            _logger,
            normalizedQuery.TenantId,
            startNodeId,
            depth,
            traversal.Nodes.Count,
            traversal.ElapsedMilliseconds);

        if (traversal.Nodes.Count == 0)
        {
            return new SearchResult
            {
                Results = [],
                TotalCount = 0,
                HasIndexedMemoryUnits = await _graphAdapter.HasIndexedMemoryUnitsAsync(normalizedQuery.TenantId, cancellationToken).ConfigureAwait(false),
                Query = innerSearch is not null || scopedInnerSearch is not null ? normalizedQuery.Query : startNodeId,
            };
        }

        // Mode 2: Graph-scoped inner search.
        if (innerSearch is not null)
        {
            HashSet<string> graphSet = new(traversal.Nodes.Select(static n => n.NodeId), StringComparer.Ordinal);
            return await SearchWithinGraphScopeAsync(
                normalizedQuery,
                graphSet,
                innerSearch,
                candidateWindow,
                cancellationToken).ConfigureAwait(false);
        }

        if (scopedInnerSearch is not null)
        {
            ArgumentNullException.ThrowIfNull(graphScopeKeyBuilder);

            string[] graphScopeKeys = [.. traversal.Nodes
                .Select(n => graphScopeKeyBuilder(normalizedQuery.TenantId, n.NodeId))
                .Distinct(StringComparer.Ordinal)];

            return await SearchWithinGraphScopeAsync(
                normalizedQuery,
                graphScopeKeys,
                scopedInnerSearch,
                candidateWindow,
                cancellationToken).ConfigureAwait(false);
        }

        // Mode 1: Pure graph traversal — sort by hop distance, enrich/filter, then paginate.
        List<GraphTraversedNode> sorted = [.. traversal.Nodes
            .OrderBy(static n => n.HopDistance)
            .ThenBy(static n => n.NodeId, StringComparer.Ordinal)];

        List<ScoredResult> enrichableResults = await EnrichResultsAsync(
            normalizedQuery.TenantId,
            sorted,
            normalizedQuery.SourceTypeFilter,
            normalizedQuery.MetadataQuery,
            cancellationToken).ConfigureAwait(false);

        return new SearchResult
        {
            Results = [.. enrichableResults
                .Skip(normalizedQuery.Offset)
                .Take(normalizedQuery.MaxResults)],
            TotalCount = enrichableResults.Count,
            HasIndexedMemoryUnits = true,
            Query = startNodeId,
        };
    }

    private async Task<SearchResult> SearchWithinGraphScopeAsync(
        SearchQuery query,
        HashSet<string> graphSet,
        Func<SearchQuery, Task<SearchResult>> innerSearch,
        int candidateWindow,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(graphSet);
        ArgumentNullException.ThrowIfNull(innerSearch);

        cancellationToken.ThrowIfCancellationRequested();

        SearchResult innerResult = await innerSearch(query with
        {
            Offset = 0,
            MaxResults = candidateWindow,
        }).ConfigureAwait(false);

        List<ScoredResult> filteredResults = FilterToGraphScope(innerResult.Results, graphSet);

        return new SearchResult
        {
            Results = filteredResults
                .Skip(query.Offset)
                .Take(query.MaxResults)
                .ToList(),
            TotalCount = filteredResults.Count,
            HasIndexedMemoryUnits = innerResult.HasIndexedMemoryUnits,
            Query = query.Query,
        };
    }

    private static async Task<SearchResult> SearchWithinGraphScopeAsync(
        SearchQuery query,
        IReadOnlyCollection<string> graphScopeKeys,
        Func<SearchQuery, IReadOnlyCollection<string>, Task<SearchResult>> scopedInnerSearch,
        int candidateWindow,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(graphScopeKeys);
        ArgumentNullException.ThrowIfNull(scopedInnerSearch);

        cancellationToken.ThrowIfCancellationRequested();

        SearchResult innerResult = await scopedInnerSearch(query with
        {
            Offset = 0,
            MaxResults = candidateWindow,
        }, graphScopeKeys).ConfigureAwait(false);

        return new SearchResult
        {
            Results = innerResult.Results
                .Skip(query.Offset)
                .Take(query.MaxResults)
                .ToList(),
            TotalCount = innerResult.TotalCount,
            HasIndexedMemoryUnits = innerResult.HasIndexedMemoryUnits,
            Query = query.Query,
        };
    }

    private static bool HasRequiredEnrichmentFields(SyntacticEnrichmentRecord? record)
        => record is not null
        && !string.IsNullOrEmpty(record.Content)
        && !string.IsNullOrEmpty(record.SourceUri)
        && !string.IsNullOrEmpty(record.SourceType);

    private async Task<List<ScoredResult>> EnrichResultsAsync(
        string tenantId,
        List<GraphTraversedNode> nodes,
        string? sourceTypeFilter,
        string? metadataQuery,
        CancellationToken cancellationToken)
    {
        string[] nodeIds = new string[nodes.Count];
        for (int i = 0; i < nodes.Count; i++)
        {
            nodeIds[i] = nodes[i].NodeId;
        }

        IReadOnlyList<SyntacticEnrichmentRecord?> records = await _enrichmentAdapter.GetEnrichmentRecordsAsync(
            tenantId,
            nodeIds,
            includeMetadataText: !string.IsNullOrWhiteSpace(metadataQuery),
            cancellationToken).ConfigureAwait(false);

        var results = new List<ScoredResult>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++)
        {
            GraphTraversedNode node = nodes[i];
            SyntacticEnrichmentRecord? record = i < records.Count ? records[i] : null;

            if (!HasRequiredEnrichmentFields(record))
            {
                LogEnrichmentSkipped(_logger, node.NodeId, "syntactic hash missing required fields");
                continue;
            }

            string content = record!.Content!;
            string sourceUri = record.SourceUri!;
            string sourceTypeValue = record.SourceType!;
            string? caseIdValue = record.CaseId;
            string? metadataText = record.MetadataText;

            if (!Enum.TryParse(sourceTypeValue, ignoreCase: true, out SourceType sourceType))
            {
                LogEnrichmentSkipped(_logger, node.NodeId, $"invalid sourceType '{sourceTypeValue}'");
                continue;
            }

            // Post-filter: sourceTypeFilter on already-enriched SourceType field
            if (!string.IsNullOrWhiteSpace(sourceTypeFilter)
                && !string.Equals(sourceTypeValue, sourceTypeFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Post-filter: metadataQuery on already-enriched metadataText field
            if (!string.IsNullOrWhiteSpace(metadataQuery)
                && (string.IsNullOrEmpty(metadataText) || !metadataText.Contains(metadataQuery, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            results.Add(new ScoredResult
            {
                MemoryUnitId = node.NodeId,
                Score = ComputeProximityScore(node.HopDistance),
                ContentSnippet = SearchSnippetBuilder.FromStoredContent(content),
                SourceUri = sourceUri,
                SourceType = sourceType,
                Axis = "graph",
                CaseId = string.IsNullOrWhiteSpace(caseIdValue) ? null : caseIdValue,
            });
        }

        return results;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Graph traversal complete: tenant={TenantId}, startNode={StartNode}, depth={Depth}, nodeCount={NodeCount}, latencyMs={LatencyMs}")]
    private static partial void LogGraphTraversalComplete(ILogger logger, string tenantId, string startNode, int depth, int nodeCount, long latencyMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FalkorDB graph not found for tenant {TenantId} — returning empty results")]
    private static partial void LogGraphNotFound(ILogger logger, string tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Enrichment skipped for memory unit {MemoryUnitId}: {Reason}")]
    private static partial void LogEnrichmentSkipped(ILogger logger, string memoryUnitId, string reason);
}
