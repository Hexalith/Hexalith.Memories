// <copyright file="SyntacticSearchService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Logging;

/// <summary>Executes syntactic (BM25) searches through <see cref="ISyntacticSearchAdapter"/>.</summary>
public sealed partial class SyntacticSearchService
{
    private readonly ISyntacticSearchAdapter _adapter;
    private readonly ILogger<SyntacticSearchService> _logger;

    /// <summary>Initializes a new instance of the <see cref="SyntacticSearchService"/> class.</summary>
    /// <param name="adapter">The provider-neutral syntactic search adapter.</param>
    /// <param name="logger">The logger instance.</param>
    public SyntacticSearchService(
        ISyntacticSearchAdapter adapter,
        ILogger<SyntacticSearchService> logger)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(logger);
        _adapter = adapter;
        _logger = logger;
    }

    /// <summary>Executes a syntactic search using BM25 ranking against the tenant's syntactic index.</summary>
    /// <param name="query">The search query parameters.</param>
    /// <returns>Ranked search results with BM25 scores.</returns>
    public Task<SearchResult> SearchAsync(SearchQuery query)
        => SearchAsync(query, graphScopeKeys: null);

    /// <summary>Executes a syntactic search with an optional graph-scope key pre-filter.</summary>
    /// <param name="query">The search query parameters.</param>
    /// <param name="graphScopeKeys">Optional tenant-scoped syntactic keys restricting the candidate set.</param>
    /// <returns>Ranked search results with BM25 scores.</returns>
    internal Task<SearchResult> SearchAsync(SearchQuery query, IReadOnlyCollection<string>? graphScopeKeys)
        => SearchAsync(query, graphScopeKeys, allowBoundedPrefix: false);

    /// <summary>Fetches an ordered syntactic prefix for hybrid fusion, subject to the server's aggregate result limit.</summary>
    /// <param name="query">The search filters and internal candidate window.</param>
    /// <returns>A ranked syntactic candidate prefix.</returns>
    internal Task<SearchResult> SearchCandidatesAsync(SearchQuery query)
        => SearchAsync(query, graphScopeKeys: null, allowBoundedPrefix: true);

    /// <summary>Builds a normalized attribute tag entry.</summary>
    /// <param name="key">The attribute key.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>The trimmed <c>key=value</c> tag token.</returns>
    internal static string BuildAttributeTag(string key, string value)
        => $"{key.Trim()}={value.Trim()}";

    /// <summary>Validates that every graph-scope key belongs to <paramref name="tenantId"/>'s syntactic keyspace.</summary>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="graphScopeKeys">Candidate syntactic keys produced by graph traversal.</param>
    /// <returns>Deduplicated tenant-scoped syntactic keys.</returns>
    internal static string[] ValidateGraphScopeKeys(string tenantId, IReadOnlyCollection<string> graphScopeKeys)
    {
        ArgumentNullException.ThrowIfNull(graphScopeKeys);

        string[] keys = [.. graphScopeKeys.Distinct(StringComparer.Ordinal)];
        foreach (string key in keys)
        {
            if (string.IsNullOrEmpty(key) || !IndexSchemaDefinitions.TryParseSyntacticMemoryUnitId(tenantId, key, out _))
            {
                throw new ArgumentException(
                    "Graph scope contains a key that is not a tenant-scoped syntactic memory-unit key.",
                    nameof(graphScopeKeys));
            }
        }

        return keys;
    }

    private async Task<SearchResult> SearchAsync(
        SearchQuery query,
        IReadOnlyCollection<string>? graphScopeKeys,
        bool allowBoundedPrefix)
    {
        ArgumentNullException.ThrowIfNull(query);
        TenantIdGuard.Validate(query.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.Query);

        int maxResults = SearchPaginationOptions.NormalizeCandidateSize(query.MaxResults);
        int offset = SearchPaginationOptions.NormalizeOffset(query.Offset);

        string[]? scopedKeys = graphScopeKeys is null
            ? null
            : ValidateGraphScopeKeys(query.TenantId, graphScopeKeys);

        SyntacticSearchAdapterResult adapterResult = await _adapter.SearchAsync(
            new SyntacticSearchAdapterRequest(
                query with { Offset = offset, MaxResults = maxResults },
                scopedKeys,
                allowBoundedPrefix)).ConfigureAwait(false);

        switch (adapterResult.Status)
        {
            case SyntacticSearchBackendStatus.MissingIndex:
                LogMissingIndex(
                    _logger,
                    adapterResult.IndexName ?? IndexSchemaDefinitions.GetSyntacticIndexName(query.TenantId),
                    query.TenantId);
                return new SearchResult
                {
                    Results = [],
                    TotalCount = 0,
                    HasIndexedMemoryUnits = false,
                    Query = query.Query,
                };

            case SyntacticSearchBackendStatus.QuerySyntaxError:
                LogQuerySyntaxRejected(_logger, query.TenantId, "syntactic");
                return new SearchResult
                {
                    Results = [],
                    TotalCount = 0,
                    HasIndexedMemoryUnits = true,
                    Query = query.Query,
                };

            default:
                return new SearchResult
                {
                    Results = adapterResult.Results,
                    TotalCount = adapterResult.TotalCount,
                    HasIndexedMemoryUnits = adapterResult.HasIndexedMemoryUnits,
                    Query = query.Query,
                };
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "RediSearch index {IndexName} not found for tenant {TenantId} — returning empty results")]
    private static partial void LogMissingIndex(ILogger logger, string indexName, string tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RediSearch rejected sanitized {Axis} query syntax for tenant {TenantId} — returning empty results")]
    private static partial void LogQuerySyntaxRejected(ILogger logger, string tenantId, string axis);
}
