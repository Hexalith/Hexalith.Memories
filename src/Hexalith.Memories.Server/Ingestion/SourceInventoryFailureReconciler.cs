namespace Hexalith.Memories.Server.Ingestion;

using Dapr.Workflow;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Graph;
using Microsoft.Extensions.Options;
using Hexalith.Memories.Server.NaturalLanguage;
using StackExchange.Redis;

/// <summary>Physically reconciles retained producer artifacts only after independently proven terminal or unscheduled work.</summary>
internal sealed class SourceInventoryFailureReconciler(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    [FromKeyedServices("falkordb")] IConnectionMultiplexer graph,
    IGraphQueryBuilder queries, IWorkflowPayloadStore payloads, SourceInventoryStore inventory, IDaprWorkflowClient? workflowClient = null,
    IOptions<NaturalLanguageDescriptionOptions>? retryOptions = null)
{
    /// <summary>Deletes exact scoped artifacts, preserving the obligation on every partial failure.</summary>
    internal async Task ReconcileAsync(string tenant, string source, SourceInventoryEntry entry, CancellationToken token)
    {
        if (entry.SchedulingState == "Unscheduled" && entry.FailedRetryMemoryUnitId is not null)
        {
            // A retry that never reached scheduling cannot own its predecessor's output.
            await inventory.RecordUnscheduledRetryDeletionAsync(tenant, source, entry, token).ConfigureAwait(false);
            return;
        }

        if (entry.MemoryUnitId is { } canonical && entry.CandidateMemoryUnitId is { } candidate && canonical != candidate)
        {
            // Output persistence can succeed while its activity acknowledgements are lost.
            // Failed producer proof settles the writer, while retaining its canonical winner.
            await ReconcileDiscardedAsync(tenant, source, entry, token).ConfigureAwait(false);
            await inventory.RecordTerminalEvidenceAsync(tenant, source, entry, token).ConfigureAwait(false);
            return;
        }
        await DeleteArtifactsAsync(tenant, source, entry, token).ConfigureAwait(false);
        await inventory.RecordFailedDeletionAsync(tenant, source, entry, entry.CandidateMemoryUnitId ?? entry.FailedRetryMemoryUnitId ?? entry.WorkflowInstanceId!, token).ConfigureAwait(false);
    }

    /// <summary>Reconciles the retained loser only after independently scoped successful workflow completion.</summary>
    internal async Task ReconcileDiscardedAsync(string tenant, string source, SourceInventoryEntry entry, CancellationToken token)
    {
        if (entry.CandidateMemoryUnitId is null || entry.MemoryUnitId is null || entry.CandidateMemoryUnitId == entry.MemoryUnitId)
        {
            throw new InvalidOperationException("source-inventory-discarded-output-mismatch");
        }
        await DeleteArtifactsAsync(tenant, source, entry, token).ConfigureAwait(false);
        await inventory.RecordDiscardedDeletionAsync(tenant, source, entry, token).ConfigureAwait(false);
    }

    private async Task DeleteArtifactsAsync(string tenant, string source, SourceInventoryEntry entry, CancellationToken token)
    {
        string candidate = entry.CandidateMemoryUnitId ?? entry.FailedRetryMemoryUnitId ?? entry.WorkflowInstanceId
            ?? throw new InvalidOperationException("source-inventory-failed-candidate-missing");
        bool neverScheduled = await inventory.IsNeverScheduledAsync(tenant, source, entry, token).ConfigureAwait(false);
        if (neverScheduled)
        {
            // This admission crossed no remote scheduling boundary. Preserve unknown/historical
            // output obligations if any producer evidence contradicts that persisted proof.
            IDatabase database = redis.GetDatabase();
            RedisValue authority = await database.StringGetAsync(UnitOwnershipAuthority.Key(tenant, candidate)).WaitAsync(token).ConfigureAwait(false);
            if (!UnitOwnershipAuthority.IsComplete(authority, authority, tenant, candidate)
                || !UnitOwnershipAuthority.IsProducer(authority, entry.WorkflowInstanceId!, source, entry.CaseId))
                throw new InvalidOperationException("source-inventory-unscheduled-output-reconciliation-required");
            RedisKey[] outputs = [Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenant, candidate),
                Infrastructure.IndexSchemaDefinitions.BuildSemanticKey(tenant, candidate),
                Infrastructure.IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, candidate),
                RedisProjectionFence.UnitInventory(tenant, candidate),
                SourcePublicationVisibility.Keys(tenant, candidate), SourcePublicationVisibility.KeyProvenance(tenant, candidate)];
            const string verifyOutputs = """
                for i=1,#KEYS-2 do
                    if redis.call('EXISTS',KEYS[i])==1 then return 0 end
                end
                local ambiguous=KEYS[#KEYS-1]
                if redis.call('EXISTS',ambiguous)==1 then
                    if redis.call('TYPE',ambiguous).ok~='hash' then return 0 end
                    local owner=redis.call('HGET',ambiguous,'memoryUnitId')
                    local tenant=redis.call('HGET',ambiguous,'tenantId')
                    if not owner or owner=='' or owner==ARGV[2] or tenant and tenant~=ARGV[1] then return 0 end
                end
                redis.call('SET',KEYS[#KEYS],'1')
                return 1
                """;
            // The legacy NL address overlaps the raw-semantic address of a colon-containing
            // foreign unit. Only stored foreign ownership in this tenant discharges that alias.
            RedisResult verified = await database.ScriptEvaluateAsync(verifyOutputs,
                [.. outputs, Infrastructure.IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, candidate), SourcePublicationVisibility.Tombstone(tenant, candidate)],
                [tenant, candidate]).WaitAsync(token).ConfigureAwait(false);
            if ((int)verified != 1)
                throw new InvalidOperationException("source-inventory-unscheduled-output-reconciliation-required");
            await FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(database, tenant, candidate, token).ConfigureAwait(false);
            await RetryWorkflowErasure.PurgeAsync(workflowClient, tenant, candidate, token,
                retryOptions?.Value.LegacyRetrySchedulersDrainedForErasure == true).ConfigureAwait(false);
            var falkor = new NFalkorDB.FalkorDB(graph.GetDatabase());
            await falkor.SelectGraph(tenant).QueryAsync("MERGE (t:MemoryUnitTombstone {id:$id})",
                new Dictionary<string, object> { ["id"] = candidate }).WaitAsync(token).ConfigureAwait(false);
            var (query, parameters) = queries.BuildDeleteMemoryUnitNode(candidate);
            await falkor.SelectGraph(tenant).QueryAsync(query, parameters).WaitAsync(token).ConfigureAwait(false);
            await new WorkflowPayloadLedger(redis).PurgeAsync(tenant, candidate, payloads, token).ConfigureAwait(false);
        }
        else
        {
            await new DeleteMemoryUnitProjectionActivity(redis, graph, queries, inventory, payloadStore: payloads, workflowClient: workflowClient, retryOptions: retryOptions).RunAsync(null!,
                new(tenant, entry.CaseId, candidate, [])).WaitAsync(token).ConfigureAwait(false);
        }
        if (entry.WorkflowInstanceId is { } workflow && workflow != candidate)
        {
            await new WorkflowPayloadLedger(redis).PurgeAsync(tenant, workflow, payloads, token).ConfigureAwait(false);
        }
        if (entry.SourcePayloadReference is { } payload)
        {
            if (payload.TenantId != tenant || (payload.MemoryUnitId != candidate && payload.MemoryUnitId != entry.WorkflowInstanceId && payload.MemoryUnitId != DedupKeyBuilder.BuildKey(tenant, entry.CaseId, source)))
            {
                throw new InvalidOperationException("source-inventory-failed-payload-scope");
            }
            if (payload.MemoryUnitId != candidate && payload.MemoryUnitId != entry.WorkflowInstanceId)
            {
                await new WorkflowPayloadLedger(redis).PurgeAsync(tenant, payload.MemoryUnitId, payloads, token).ConfigureAwait(false);
            }
            await payloads.DeleteAsync(payload, token).ConfigureAwait(false);
            try
            {
                _ = await payloads.ReadAsync(payload, tenant, payload.MemoryUnitId, payload.ContentKind, token).ConfigureAwait(false);
                throw new InvalidOperationException("source-inventory-failed-payload-retained");
            }
            catch (WorkflowPayloadException error) when (error.ErrorCode == "PAYLOAD_NOT_FOUND")
            {
            }
        }
        IDatabase db = redis.GetDatabase();
        await db.KeyDeleteAsync(PersistFailedUnitActivity.BuildHashKey(tenant, candidate)).WaitAsync(token).ConfigureAwait(false);
        await db.SortedSetRemoveAsync(PersistFailedUnitActivity.BuildSortedSetKey(tenant, entry.CaseId), candidate).WaitAsync(token).ConfigureAwait(false);
    }
}
