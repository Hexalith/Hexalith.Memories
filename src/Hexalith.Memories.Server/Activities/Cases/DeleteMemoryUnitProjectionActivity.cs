// <copyright file="DeleteMemoryUnitProjectionActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Cases;

using Hexalith.Memories.Server.NaturalLanguage;

using Dapr.Workflow;

using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.EventStore.Keys;

using Microsoft.Extensions.Options;
using StackExchange.Redis;

/// <summary>Deletes memory-unit read-model projections idempotently.</summary>
internal sealed class DeleteMemoryUnitProjectionActivity(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
    IGraphQueryBuilder graphQueryBuilder,
    SourceInventoryStore? inventory = null, IConfiguration? configuration = null, IHostEnvironment? environment = null,
    IWorkflowPayloadStore? payloadStore = null, IDaprWorkflowClient? workflowClient = null,
    IOptions<NaturalLanguageDescriptionOptions>? retryOptions = null) : WorkflowActivity<MemoryUnitDeletionProjectionInput, bool>
{
    /// <inheritdoc/>
    public override async Task<bool> RunAsync(WorkflowActivityContext context, MemoryUnitDeletionProjectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        IDatabase db = redis.GetDatabase();
        NFalkorDB.FalkorDB falkor = new(falkorDb.GetDatabase());

        if (input.Revision is { } revision)
        {
            if (input.AnnotationMemoryUnitIds.Count != 0)
            {
                throw new ArgumentException("Revision compensation cannot erase annotations.", nameof(input));
            }

            await FailedNaturalLanguageEmbeddingRegistry.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision)
                .ConfigureAwait(false);
            string keys = SourcePublicationVisibility.Keys(input.TenantId, input.CaseId, input.MemoryUnitId, revision);
            (string query, IDictionary<string, object> parameters) = graphQueryBuilder.BuildCompensateProjection(
                input.TenantId, input.CaseId, input.MemoryUnitId, revision);
            await Task.WhenAll(
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.Syntactic, keys),
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.RawVector, keys),
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.NaturalLanguageVector, keys),
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.SourceArtifact, keys),
                falkor.SelectGraph(input.TenantId).QueryAsync(query, parameters).WaitAsync(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            return true;
        }

        foreach (string annotationId in input.AnnotationMemoryUnitIds)
        {
            await DeleteOneAsync(db, falkor, input.TenantId, annotationId).ConfigureAwait(false);
        }

        await DeleteOneAsync(db, falkor, input.TenantId, input.MemoryUnitId).ConfigureAwait(false);
        return true;
    }

    internal async Task DeleteOneAsync(IDatabase db, NFalkorDB.FalkorDB falkor, string tenantId, string memoryUnitId)
    {
        // Tombstones precede all deletion and survive it. Retried/delayed staged writes
        // cannot recreate personal content after a terminal absence observation.
        await db.StringSetAsync(SourcePublicationVisibility.Tombstone(tenantId, memoryUnitId), "1").ConfigureAwait(false);
        await falkor.SelectGraph(tenantId).QueryAsync("MERGE (t:MemoryUnitTombstone {id:$id})",
            new Dictionary<string, object> { ["id"] = memoryUnitId }).WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        await RedisProjectionFence.VerifyInventoryAsync(db, tenantId, memoryUnitId).ConfigureAwait(false);
        if (payloadStore is not null)
        {
            await new WorkflowPayloadLedger(redis).PurgeAsync(tenantId, memoryUnitId, payloadStore, CancellationToken.None).ConfigureAwait(false);
        }
        await FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenantId, memoryUnitId, CancellationToken.None).ConfigureAwait(false);
        await RetryWorkflowErasure.PurgeAsync(workflowClient, tenantId, memoryUnitId, CancellationToken.None,
            retryOptions?.Value.LegacyRetrySchedulersDrainedForErasure == true).ConfigureAwait(false);
        string muKey = IndexSchemaDefinitions.BuildSyntacticKey(tenantId, memoryUnitId);
        RedisKey[] semanticKeys = await SemanticKeyDiscovery.FindAsync(db, tenantId, memoryUnitId, CancellationToken.None).ConfigureAwait(false);
        string nlVecKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, memoryUnitId);
        string sourceArtifactKey = RedisDerivedStoreService.BuildSourceArtifactKey(tenantId, memoryUnitId);
        (string graphQuery, IDictionary<string, object> graphParams) = graphQueryBuilder.BuildDeleteMemoryUnitNode(memoryUnitId);

        if (environment?.IsProduction() == false && configuration?.GetValue("Memories:Testing:EnableSourceInventoryQualification", false) == true
            && configuration.GetValue("Memories:Testing:UseFakeEmbedding", false))
        {
            int delay = Math.Clamp(configuration.GetValue("Memories:Testing:SourceInventoryDeletionDelayMilliseconds", 0), 0, 5000);
            if (delay > 0)
            {
                await Task.Delay(delay).ConfigureAwait(false);
            }
        }
        await Task.WhenAll(
            DeleteScopedHashesAsync(db, tenantId, memoryUnitId, semanticKeys),
            DeleteScopedHashesAsync(db, tenantId, memoryUnitId, [(RedisKey)nlVecKey, (RedisKey)IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenantId, memoryUnitId)]),
            db.KeyDeleteAsync(sourceArtifactKey),
            falkor.SelectGraph(tenantId).QueryAsync(graphQuery, graphParams).WaitAsync(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
        await RedisProjectionFence.DeleteAllPairsAsync(db, tenantId, memoryUnitId).ConfigureAwait(false);
        await db.KeyDeleteAsync(muKey).ConfigureAwait(false);
        if (inventory is not null)
        {
            await inventory.MarkDeletedAsync(tenantId, memoryUnitId, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static async Task DeleteScopedHashesAsync(IDatabase db, string tenant, string unit, RedisKey[] keys)
    {
        // Legacy NL names and raw-semantic names overlap in both ownership directions.
        // Preflight every hash before deleting any; known foreign owners survive unchanged.
        const string delete = """
            -- scoped-semantic-hash-delete-v1
            local owned={}
            for _,key in ipairs(KEYS) do
                local kind=redis.call('TYPE',key).ok
                if kind~='none' then
                    if kind~='hash' then return -1 end
                    local owner=redis.call('HGET',key,'memoryUnitId')
                    local tenant=redis.call('HGET',key,'tenantId')
                    if not owner or owner=='' or (tenant and tenant~=ARGV[2]) then return -1 end
                    if owner==ARGV[1] then table.insert(owned,key) end
                end
            end
            for _,key in ipairs(owned) do redis.call('DEL',key) end
            return 1
            """;
        long result = (long)await db.ScriptEvaluateAsync(delete, keys, [(RedisValue)unit, (RedisValue)tenant]).ConfigureAwait(false);
        if (result != 1) throw new InvalidOperationException("semantic-namespace-owner-reconciliation-required");
    }

}
