// <copyright file="FalkorDbGraphSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.FalkorDb;

using System.Diagnostics;

using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Search;

using Microsoft.Extensions.DependencyInjection;

using NFalkorDB;

using StackExchange.Redis;

/// <summary>FalkorDB-backed implementation of <see cref="IGraphSearchAdapter"/>.</summary>
internal sealed class FalkorDbGraphSearchAdapter(
    [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    IGraphQueryBuilder graphQueryBuilder) : IGraphSearchAdapter
{
    private static readonly TimeSpan GraphOperationTimeout = TimeSpan.FromSeconds(10);
    private static readonly long GraphOperationTimeoutMilliseconds =
        GraphQueryExecutionOptions.ToServerTimeoutMilliseconds(GraphOperationTimeout);

    /// <inheritdoc />
    public async Task<TResult> ExecuteWithinReadGateAsync<TResult>(
        string tenantId,
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(operation);

        RedisValue epoch = await GraphPublicationReadGate.BeginAsync(redis, falkorDb, tenantId, cancellationToken).ConfigureAwait(false);
        TResult result = await operation(cancellationToken).ConfigureAwait(false);
        await GraphPublicationReadGate.EndAsync(redis, tenantId, epoch, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc />
    public async Task<GraphTraversalResult> TraverseFromNodeAsync(
        string tenantId,
        string startNodeId,
        int depth,
        string? caseId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(startNodeId);

        FalkorDB falkor = new(falkorDb.GetDatabase());
        (string cypherQuery, IDictionary<string, object> parameters) =
            graphQueryBuilder.BuildTraverseFromNode(startNodeId, depth, caseId);

        try
        {
            long traversalStart = Stopwatch.GetTimestamp();
            ResultSet resultSet = await falkor.SelectGraph(tenantId)
                .QueryAsync(cypherQuery, parameters, timeout: GraphOperationTimeoutMilliseconds)
                .WaitAsync(GraphOperationTimeout, cancellationToken)
                .ConfigureAwait(false);
            long traversalElapsedMs = (long)Stopwatch.GetElapsedTime(traversalStart).TotalMilliseconds;

            List<GraphTraversedNode> traversedNodes = [];
            foreach (Record record in resultSet)
            {
                string nodeId = record.GetValue<string>("nodeId");
                long hopDistance = record.GetValue<long>("hopDistance");
                traversedNodes.Add(new GraphTraversedNode(nodeId, (int)hopDistance));
            }

            return new GraphTraversalResult(traversedNodes, GraphFound: true, traversalElapsedMs);
        }
        catch (RedisServerException ex) when (IsGraphNotFoundError(ex))
        {
            return new GraphTraversalResult([], GraphFound: false, ElapsedMilliseconds: 0);
        }
    }

    /// <inheritdoc />
    public async Task<bool> HasIndexedMemoryUnitsAsync(
        string tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        FalkorDB falkor = new(falkorDb.GetDatabase());
        (string countQuery, IDictionary<string, object> countParameters) = graphQueryBuilder.BuildCountMemoryUnits();
        ResultSet resultSet = await falkor.SelectGraph(tenantId)
            .QueryAsync(countQuery, countParameters, timeout: GraphOperationTimeoutMilliseconds)
            .WaitAsync(GraphOperationTimeout, cancellationToken)
            .ConfigureAwait(false);

        foreach (Record record in resultSet)
        {
            return record.GetValue<long>("count") > 0;
        }

        return false;
    }

    private static bool IsGraphNotFoundError(RedisServerException ex)
        => ex.Message.Contains("Graph not found", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("ERR Invalid graph operation", StringComparison.OrdinalIgnoreCase);
}
