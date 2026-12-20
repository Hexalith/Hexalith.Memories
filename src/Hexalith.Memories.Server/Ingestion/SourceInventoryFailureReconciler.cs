namespace Hexalith.Memories.Server.Ingestion;

using Dapr.Workflow;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.EventStoreIntegration;
using Microsoft.Extensions.Options;
using Hexalith.Memories.Server.NaturalLanguage;
using StackExchange.Redis;

/// <summary>Physically reconciles retained producer artifacts only after independently proven terminal or unscheduled work.</summary>
internal sealed class SourceInventoryFailureReconciler(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    [FromKeyedServices("falkordb")] IConnectionMultiplexer graph,
    IGraphQueryBuilder queries, IWorkflowPayloadStore payloads, SourceInventoryStore inventory, IDaprWorkflowClient? workflowClient = null,
    IOptions<NaturalLanguageDescriptionOptions>? retryOptions = null,
    IAcceptedProjectionRevisionReader? revisionReader = null)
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

        RedisValue proof = RedisValue.Null;
        if (entry.SchedulingState == "Unscheduled")
        {
            proof = await inventory.ReadNeverScheduledProofAsync(tenant, source, entry, token).ConfigureAwait(false);
            if (!proof.HasValue) { return; }
        }

        if (entry.MemoryUnitId is { } canonical && entry.CandidateMemoryUnitId is { } candidate && canonical != candidate)
        {
            // Output persistence can succeed while its activity acknowledgements are lost.
            // Failed producer proof settles the writer, while retaining its canonical winner.
            await ReconcileDiscardedAsync(tenant, source, entry, token).ConfigureAwait(false);
            await inventory.RecordTerminalEvidenceAsync(tenant, source, entry, token).ConfigureAwait(false);
            return;
        }
        await DeleteArtifactsAsync(tenant, source, entry, token, proof).ConfigureAwait(false);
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

    private async Task DeleteArtifactsAsync(string tenant, string source, SourceInventoryEntry entry, CancellationToken token, RedisValue snapshot = default)
    {
        string candidate = entry.CandidateMemoryUnitId ?? entry.FailedRetryMemoryUnitId ?? entry.WorkflowInstanceId
            ?? throw new InvalidOperationException("source-inventory-failed-candidate-missing");
        // An event workflow ID can identify a shared dedup address. Never
        // authorize a whole-ledger purge from a missing or mismatched unit.
        string alias = DedupKeyBuilder.BuildKey(tenant, entry.CaseId, source);
        if (candidate.StartsWith("dedup:", StringComparison.Ordinal)
            || (entry.WorkflowInstanceId is { } id && id.StartsWith("dedup:", StringComparison.Ordinal) && id != alias)
            || (entry.SourcePayloadReference is { } retained
                && (retained.TenantId != tenant || retained.ContentKind != WorkflowPayloadKind.SourceBytes
                    || (retained.MemoryUnitId != candidate && retained.MemoryUnitId != entry.WorkflowInstanceId && retained.MemoryUnitId != alias))))
        {
            throw new InvalidOperationException("source-inventory-failed-payload-scope");
        }

        var deletion = new DeleteMemoryUnitProjectionActivity(redis, graph, queries, inventory, payloadStore: payloads,
            workflowClient: workflowClient, retryOptions: retryOptions, revisionReader: revisionReader);
        if (entry.SchedulingState == "Unscheduled")
        {
            IDatabase database = redis.GetDatabase();
            RedisValue authority = await database.StringGetAsync(UnitOwnershipAuthority.Key(tenant, candidate)).WaitAsync(token).ConfigureAwait(false);
            if (!snapshot.HasValue || !UnitOwnershipAuthority.IsComplete(authority, authority, tenant, candidate)
                || !UnitOwnershipAuthority.IsProducer(authority, entry.WorkflowInstanceId!, source, entry.CaseId))
                throw new InvalidOperationException("source-inventory-unscheduled-output-reconciliation-required");

            await deletion.DeleteUnitsAsync(database, new NFalkorDB.FalkorDB(graph.GetDatabase()), tenant, entry.CaseId, [candidate],
                (SourceInventoryStore.BuildKey(tenant, source), snapshot, authority), token).ConfigureAwait(false);
        }
        else
        {
            await deletion.RunAsync(null!, new(tenant, entry.CaseId, candidate, [])).WaitAsync(token).ConfigureAwait(false);
        }
        if (entry.WorkflowInstanceId is { } workflow && workflow != candidate && workflow != alias)
        {
            await new WorkflowPayloadLedger(redis).PurgeAsync(tenant, workflow, payloads, token).ConfigureAwait(false);
        }
        if (entry.SourcePayloadReference is { } payload)
        {
            if (payload.MemoryUnitId == alias)
            {
                await new WorkflowPayloadLedger(redis).PurgeRetainedSourceAsync(payload, payloads, token).ConfigureAwait(false);
                return;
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
    }
}
