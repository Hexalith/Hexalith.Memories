// <copyright file="FalkorDbConsistencyGraphStoreAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.FalkorDb;

using System.Globalization;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.DependencyInjection;

using NFalkorDB;

using StackExchange.Redis;

/// <summary>FalkorDB-backed implementation of <see cref="IConsistencyGraphStoreAdapter"/>.</summary>
internal sealed class FalkorDbConsistencyGraphStoreAdapter(
    [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
    IGraphQueryBuilder graphQueryBuilder,
    [FromKeyedServices("redis")] IConnectionMultiplexer redis) : IConsistencyGraphStoreAdapter
{
    private static readonly TimeSpan GraphOperationTimeout = TimeSpan.FromSeconds(10);

    /// <inheritdoc />
    public async Task<ConsistencyGraphProbeResult> ProbeMemoryUnitAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default)
    {
        TenantIdGuard.Validate(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        cancellationToken.ThrowIfCancellationRequested();

        FalkorDB falkor = new(falkorDb.GetDatabase());
        (string existsQuery, IDictionary<string, object> existsParams) =
            graphQueryBuilder.BuildCheckMemoryUnitExists(memoryUnitId);

        ResultSet existsResult = await falkor
            .SelectGraph(tenantId).QueryAsync(existsQuery, existsParams)
            .WaitAsync(GraphOperationTimeout, cancellationToken)
            .ConfigureAwait(false);

        if (existsResult.Count == 0)
        {
            return new ConsistencyGraphProbeResult(Exists: false, Detail: null);
        }

        (string countQuery, IDictionary<string, object> countParams) =
            graphQueryBuilder.BuildCountMemoryUnitEdges(memoryUnitId);

        ResultSet countResult = await falkor
            .SelectGraph(tenantId).QueryAsync(countQuery, countParams)
            .WaitAsync(GraphOperationTimeout, cancellationToken)
            .ConfigureAwait(false);

        Record? record = countResult.FirstOrDefault();
        if (record is null || record.Values.Count < 3)
        {
            return new ConsistencyGraphProbeResult(Exists: true, new ConsistencyGraphDetail(0, 0, 0));
        }

        int outgoing = ParseEdgeCount(record.Values[0]);
        int incoming = ParseEdgeCount(record.Values[1]);
        int caseEdges = ParseEdgeCount(record.Values[2]);

        return new ConsistencyGraphProbeResult(Exists: true, new ConsistencyGraphDetail(outgoing, incoming, caseEdges));
    }

    /// <inheritdoc />
    public async Task<bool> ReMergeMemoryUnitAsync(
        string tenantId,
        ConsistencyGraphNodeMergeRequest request,
        CancellationToken cancellationToken = default)
    {
        TenantIdGuard.Validate(tenantId);
        ArgumentNullException.ThrowIfNull(request);
        CancellationToken effectiveToken = cancellationToken.CanBeCanceled ? cancellationToken : ActivityAuthority.Token;
        ActivityAuthority.Checkpoint();
        effectiveToken.ThrowIfCancellationRequested();

        FalkorDB falkor = new(falkorDb.GetDatabase());
        IDatabase ownershipStore = redis.GetDatabase();

        (string query, IDictionary<string, object> parameters) = graphQueryBuilder.BuildMergeMemoryUnitNode(
            request.MemoryUnitId,
            request.CaseId,
            request.Content,
            request.ContentHash,
            request.SourceUri,
            request.SourceType,
            request.EmbeddingProvider,
            request.EmbeddingModel,
            request.EmbeddingDimensions,
            request.IngestedBy,
            request.IngestedAt,
            request.MetadataJson);
        ResultSet? merged = null;
        await TenantIngestionOwnership.GraphWriteAsync(
            ownershipStore,
            tenantId,
            async () =>
            {
                merged = await falkor.SelectGraph(tenantId).QueryAsync(query, parameters)
                    .WaitAsync(GraphOperationTimeout).ConfigureAwait(false);
            },
            effectiveToken,
            projectionCase: request.CaseId,
            projectionUnit: request.MemoryUnitId).ConfigureAwait(false);
        if (merged is null || !GraphQueryBuilder.WasMergeApplied(merged))
        {
            return false;
        }

        (query, parameters) = graphQueryBuilder.BuildMergeCaseNode(request.CaseId);
        await TenantIngestionOwnership.GraphWriteAsync(
            ownershipStore,
            tenantId,
            () => falkor.SelectGraph(tenantId).QueryAsync(query, parameters).WaitAsync(GraphOperationTimeout),
            effectiveToken,
            projectionCase: request.CaseId,
            projectionUnit: request.MemoryUnitId).ConfigureAwait(false);

        (query, parameters) = graphQueryBuilder.BuildMergeEdge(
            request.CaseId,
            request.MemoryUnitId,
            EdgeType.Contains,
            EdgeTypeDefaults.Contains,
            EdgeOrigin.Explicit);
        ResultSet? edge = null;
        await TenantIngestionOwnership.GraphWriteAsync(
            ownershipStore,
            tenantId,
            async () =>
            {
                edge = await falkor.SelectGraph(tenantId).QueryAsync(query, parameters)
                    .WaitAsync(GraphOperationTimeout).ConfigureAwait(false);
            },
            effectiveToken,
            projectionCase: request.CaseId,
            projectionUnit: request.MemoryUnitId).ConfigureAwait(false);
        return edge is not null && GraphQueryBuilder.WasMergeApplied(edge);
    }

    private static int ParseEdgeCount(object? value)
    {
        if (value is null)
        {
            return 0;
        }

        string? text = value.ToString();
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
    }
}
