namespace Hexalith.Memories.Server.Activities.Ingestion;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Ingestion;

/// <summary>Acknowledges the retained refresh candidate only after its exact revision becomes visible.</summary>
internal sealed class PublishRefreshActivity(RefreshPublicationStore publication, SourceInventoryStore inventory)
    : WorkflowActivity<RefreshPublicationInput, bool>
{
    /// <inheritdoc />
    public override async Task<bool> RunAsync(WorkflowActivityContext context, RefreshPublicationInput input)
    {
        var producer = input.Input;
        await inventory.EnsureRefreshCandidateAsync(producer, input.MemoryUnitId, ActivityAuthority.Token).ConfigureAwait(false);
        if (!await publication.PublishAsync(producer, input.MemoryUnitId, ActivityAuthority.Token).ConfigureAwait(false))
        {
            return false;
        }

        // A lost confirmation can be retried against the same published token.
        // Never translate ambiguous completion into a request to delete this candidate.
        string tokenKey = DedupKeyBuilder.BuildTokenKey(producer.TenantId, producer.CaseId,
            IngestionAcceptanceIdentity.OperationIngestRefresh, producer.IdempotencyToken!);
        await inventory.CompleteAsync(producer.TenantId, producer.SourceUri, input.MemoryUnitId, producer.CaseId,
            input.MemoryUnitId, ActivityAuthority.Token, SourcePublicationOutcome.Own, producer.Revision, tokenKey).ConfigureAwait(false);
        return true;
    }
}
