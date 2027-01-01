// <copyright file="ProjectAnnotationGraphActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Cases;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;

using StackExchange.Redis;

/// <summary>Projects an annotation stub node and ANNOTATES edge into FalkorDB.</summary>
internal sealed class ProjectAnnotationGraphActivity(
    [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
    IGraphQueryBuilder graphQueryBuilder,
    [FromKeyedServices("redis")] IConnectionMultiplexer redis) : WorkflowActivity<AnnotationProjectionInput, bool>
{
    private static readonly TimeSpan GraphOperationTimeout = TimeSpan.FromSeconds(10);

    /// <inheritdoc/>
    public override async Task<bool> RunAsync(WorkflowActivityContext context, AnnotationProjectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        NFalkorDB.FalkorDB falkor = new(falkorDb.GetDatabase());
        IDatabase ownershipStore = redis.GetDatabase();
        (string stubQuery, IDictionary<string, object> stubParams) = graphQueryBuilder.BuildMergeStubNode(
            input.AnnotationMemoryUnitId,
            DateTimeOffset.UtcNow, input.CaseId, annotation: true);
        await TenantIngestionOwnership.GraphWriteAsync(
            ownershipStore,
            input.TenantId,
            () => falkor.SelectGraph(input.TenantId).QueryAsync(stubQuery, stubParams).WaitAsync(GraphOperationTimeout),
            ActivityAuthority.Token,
            projectionCase: input.CaseId,
            projectionUnit: input.AnnotationMemoryUnitId).ConfigureAwait(false);

        (string edgeQuery, IDictionary<string, object> edgeParams) = graphQueryBuilder.BuildMergeEdge(
            input.AnnotationMemoryUnitId,
            input.TargetMemoryUnitId,
            EdgeType.Annotates,
            EdgeTypeDefaults.Annotates,
            EdgeOrigin.Explicit);
        NFalkorDB.ResultSet? edge = null;
        await TenantIngestionOwnership.GraphWriteAsync(
            ownershipStore,
            input.TenantId,
            async () =>
            {
                edge = await falkor.SelectGraph(input.TenantId).QueryAsync(edgeQuery, edgeParams)
                    .WaitAsync(GraphOperationTimeout).ConfigureAwait(false);
            },
            ActivityAuthority.Token,
            projectionCase: input.CaseId,
            projectionUnit: input.AnnotationMemoryUnitId).ConfigureAwait(false);
        if (edge is null || !GraphQueryBuilder.WasMergeApplied(edge))
        {
            throw new InvalidOperationException("annotation-graph-projection-refused");
        }
        return true;
    }
}
