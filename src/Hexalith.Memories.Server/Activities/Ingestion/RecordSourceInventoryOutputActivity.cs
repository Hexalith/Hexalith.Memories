namespace Hexalith.Memories.Server.Activities.Ingestion;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Ingestion;

/// <summary>Retains canonical producer output durably before acknowledging completion.</summary>
internal sealed class RecordSourceInventoryOutputActivity(SourceInventoryStore inventory, RefreshPublicationStore publication, IConfiguration? configuration = null, IHostEnvironment? environment = null)
    : WorkflowActivity<SourceInventoryOutputInput, bool>
{
    /// <inheritdoc />
    public override async Task<bool> RunAsync(WorkflowActivityContext context, SourceInventoryOutputInput input)
    {
        if (input.Revision is { IsInitialPair: false })
        {
            throw new InvalidOperationException("source-inventory-non-initial-pair-unsupported");
        }

        // Older activity payloads have no outcome. Only the durable candidate can
        // distinguish an ordinary duplicate from a retry writing its own unit.
        SourcePublicationOutcome outcome = input.Outcome ?? (input.RequirePublishedWinner
            || (input.Revision is null && input.WorkflowInstanceId != input.MemoryUnitId
                && await inventory.IsOrdinaryDuplicateAsync(input, ActivityAuthority.Token).ConfigureAwait(false))
            ? SourcePublicationOutcome.Duplicate : SourcePublicationOutcome.Own);
        if (!Enum.IsDefined(outcome) || (input.RequirePublishedWinner && outcome != SourcePublicationOutcome.Duplicate)
            || (input.WinnerTokenKey is { } tokenKey && !tokenKey.StartsWith($"dedup:{input.TenantId}:{input.CaseId}:tok:", StringComparison.Ordinal)))
        {
            return false;
        }

        bool published = outcome is SourcePublicationOutcome.Own or SourcePublicationOutcome.Duplicate;
        if (published && !await publication.CommitOrdinaryAsync(input.TenantId, input.CaseId, input.SourceUri, input.MemoryUnitId,
            ActivityAuthority.Token, input.Revision, outcome, input.WinnerTokenKey).ConfigureAwait(false))
        {
            // A historical compensated candidate can still reconcile a physical
            // deletion receipt. Pointer absence alone never proves compensation.
            if (input.Outcome is not null || outcome != SourcePublicationOutcome.Own
                || !await inventory.HasDeletionReceiptAsync(input.TenantId, input.MemoryUnitId).ConfigureAwait(false))
            {
                return false;
            }
            outcome = SourcePublicationOutcome.CompensatedLoser;
            published = false;
        }

        await inventory.CompleteAsync(input.TenantId, input.SourceUri, input.WorkflowInstanceId, input.CaseId, input.MemoryUnitId,
            ActivityAuthority.Token, outcome, input.Revision, input.WinnerTokenKey).ConfigureAwait(false);
        if (!published) { return false; }
        if (environment?.IsProduction() == false && configuration?.GetValue("Memories:Testing:EnableSourceInventoryQualification", false) == true
            && configuration.GetValue("Memories:Testing:UseFakeEmbedding", false))
        {
            int delay = Math.Clamp(configuration.GetValue("Memories:Testing:SourceInventoryOutputDelayMilliseconds", 0), 0, 5000);
            if (delay > 0) { await Task.Delay(delay, ActivityAuthority.Token).ConfigureAwait(false); }
        }
        return true;
    }
}
