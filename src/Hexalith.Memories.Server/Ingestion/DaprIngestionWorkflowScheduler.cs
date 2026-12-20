// <copyright file="DaprIngestionWorkflowScheduler.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using Dapr.Workflow;

using Hexalith.Memories.Server.Admission;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging;

/// <summary>DAPR-backed implementation of <see cref="IIngestionWorkflowScheduler"/>.</summary>
internal sealed partial class DaprIngestionWorkflowScheduler : IIngestionWorkflowScheduler
{
    private readonly SourceInventoryStore? _sourceInventory;
    private readonly WorkAdmission? _admission;
    private readonly RefreshPublicationStore? _refreshPublication;
    private readonly IDaprWorkflowClient _workflowClient;
    private readonly IWorkflowPayloadStore _payloadStore;
    private readonly IngestionWorkflowConfigurationCapture _workflowConfigurationCapture;
    private readonly WorkflowTraceContextCapture _workflowTraceContextCapture;
    private readonly IIngestionWorkflowInFlightRegistry _inFlightRegistry;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DaprIngestionWorkflowScheduler> _logger;

    public DaprIngestionWorkflowScheduler(
        IDaprWorkflowClient workflowClient,
        IWorkflowPayloadStore payloadStore,
        IngestionWorkflowConfigurationCapture workflowConfigurationCapture,
        WorkflowTraceContextCapture workflowTraceContextCapture,
        IIngestionWorkflowInFlightRegistry inFlightRegistry,
        TimeProvider timeProvider,
        ILogger<DaprIngestionWorkflowScheduler> logger,
        SourceInventoryStore? sourceInventory = null,
        RefreshPublicationStore? refreshPublication = null,
        WorkAdmission? admission = null)
    {
        ArgumentNullException.ThrowIfNull(workflowClient);
        ArgumentNullException.ThrowIfNull(payloadStore);
        ArgumentNullException.ThrowIfNull(workflowConfigurationCapture);
        ArgumentNullException.ThrowIfNull(workflowTraceContextCapture);
        ArgumentNullException.ThrowIfNull(inFlightRegistry);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        _sourceInventory = sourceInventory;
        _admission = admission;
        _refreshPublication = refreshPublication;
        _workflowClient = workflowClient;
        _payloadStore = payloadStore;
        _workflowConfigurationCapture = workflowConfigurationCapture;
        _workflowTraceContextCapture = workflowTraceContextCapture;
        _inFlightRegistry = inFlightRegistry;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<string> ScheduleAsync(string instanceId, IngestionInput input, CancellationToken cancellationToken = default,
        string? ownershipGeneration = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.FailedRetry is not null) { throw new ArgumentException("failed-retry-context-is-scheduler-owned", nameof(input)); }
        RejectCallerRevision(input);
        return (await ScheduleCoreAsync(instanceId, input, null, cancellationToken, ownershipGeneration: ownershipGeneration).ConfigureAwait(false)).InstanceId;
    }

    public Task<(string InstanceId, bool Dispatched)> ScheduleAcceptedAsync(string instanceId, IngestionInput input, ProjectionRevision revision,
        CancellationToken cancellationToken, string? capturedOwnershipGeneration)
        => ScheduleAcceptedCoreAsync(instanceId, BindAcceptedRevision(input, revision), work: null, cancellationToken,
            capturedOwnershipGeneration);

    public Task<(string InstanceId, bool Dispatched)> ScheduleAcceptedAdmittedAsync(string instanceId, IngestionInput input, ProjectionRevision revision,
        WorkReservation work, CancellationToken cancellationToken, string? capturedOwnershipGeneration)
        => ScheduleAcceptedCoreAsync(instanceId, BindAcceptedRevision(input, revision), work, cancellationToken, capturedOwnershipGeneration);

    private async Task<(string InstanceId, bool Dispatched)> ScheduleAcceptedCoreAsync(string instanceId, IngestionInput input, WorkReservation? work,
        CancellationToken cancellationToken, string? ownershipGeneration)
    {
        if (_sourceInventory is null || _admission is null)
        {
            return await ScheduleAsync(cancellationToken).ConfigureAwait(false);
        }

        // Dapr can reuse a terminal instance ID. Serialize the state check and start across
        // replicas, with a shorter local dispatch deadline than the recoverable lease.
        IngestionIdentityGuard.Input(input, instanceId);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15), _timeProvider);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        if (await _sourceInventory.IsUnitTombstonedAsync(input.TenantId, instanceId).WaitAsync(budget.Token).ConfigureAwait(false))
        {
            throw new InvalidOperationException("source-inventory-producer-identity-terminal");
        }

        ITenantWorkQuotaActor schedulingOwner = _admission.Tenant(WorkAdmission.Partition(input.TenantId));
        string owner = Guid.NewGuid().ToString("N");
        if (!await schedulingOwner.TryClaimIngestionScheduleAsync(instanceId, owner)
            .WaitAsync(budget.Token).ConfigureAwait(false))
        {
            throw new InvalidOperationException("accepted-ingestion-schedule-in-progress");
        }

        bool release = true;
        try
        {
            return await ScheduleAsync(budget.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsHandoffAmbiguous(ex))
        {
            release = false;
            throw;
        }
        finally
        {
            if (release)
            {
                try
                {
                    await schedulingOwner.ReleaseIngestionScheduleAsync(instanceId, owner)
                        .WaitAsync(budget.Token).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    LogAcceptedScheduleLeaseReleaseFailed(_logger, ex, input.TenantId, instanceId);
                }
            }
        }

        Task<(string InstanceId, bool Dispatched)> ScheduleAsync(CancellationToken token) => work is null
            ? ScheduleCoreAsync(instanceId, input, null, token, ownershipGeneration: ownershipGeneration)
            : ScheduleAdmittedCoreAsync(instanceId, input, work, token, ownershipGeneration);
    }

    private static IngestionInput BindAcceptedRevision(IngestionInput input, ProjectionRevision revision)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(revision);
        RejectCallerRevision(input);
        if (!revision.IsValid || input.FailedRetry is not null)
        {
            throw new ArgumentException("accepted-projection-revision-invalid", nameof(revision));
        }

        return input with { Revision = revision };
    }

    private static void RejectCallerRevision(IngestionInput input)
    {
        if (input.AdmissionFence is not null)
        {
            throw new ArgumentException("work-admission-fence-is-scheduler-owned", nameof(input));
        }
        if (input.Revision is not null)
        {
            throw new ArgumentException("projection-revision-is-scheduler-owned", nameof(input));
        }
    }

    /// <inheritdoc/>
    public async Task<string?> ProveCompletedRetryAsync(FailedUnitRecord record, string attempt, CancellationToken token)
    {
        if (_sourceInventory is null
            || await _sourceInventory.ReadCompletedRetryAsync(record, attempt, token).ConfigureAwait(false) is not { } proof)
        {
            return null;
        }

        WorkflowState? state = await _workflowClient.GetWorkflowStateAsync(attempt, true, token).ConfigureAwait(false);
        if (state is not { Exists: true, RuntimeStatus: WorkflowRuntimeStatus.Completed, WorkflowName: nameof(IngestionWorkflow) }
            || state.ReadInputAs<IngestionInput>() is not { SourceInventoryTracked: true, RefreshExistingSource: false } input
            || input.FailedRetry != new FailedIngestionRetry(proof.Previous, record.MemoryUnitId)
            || input.TenantId != record.TenantId || input.CaseId != record.CaseId || input.SourceUri != record.SourceUri
            || input.SourceType != record.SourceType || input.PayloadReference != proof.Payload
            || input.PayloadReference?.Sha256Hash != record.SourcePayloadReference?.Sha256Hash
            || input.PayloadReference?.ByteLength != record.SourcePayloadReference?.ByteLength
            || state.ReadOutputAs<IngestionResult>() is not { Status: MemoryUnitStatus.Indexed } result
            || result.MemoryUnitId != record.MemoryUnitId)
        {
            return null;
        }

        return proof.Snapshot;
    }

    /// <inheritdoc/>
    public async Task ValidateFailedRetryAsync(FailedUnitRecord record, IngestionInput input, CancellationToken cancellationToken)
        => _ = await ProveFailedRetryAsync(record, input, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<string> ScheduleFailedRetryAsync(FailedUnitRecord record, IngestionInput input, CancellationToken cancellationToken = default)
    {
        // Recheck after the atomic claim. Admission compares this exact predecessor again.
        var (previous, retryInput) = await ProveFailedRetryAsync(record, input, cancellationToken).ConfigureAwait(false);
        string attemptId = record.RetryAttemptId ?? "retry-" + Guid.NewGuid().ToString("N");
        return (await ScheduleCoreAsync(attemptId, retryInput, previous, cancellationToken).ConfigureAwait(false)).InstanceId;
    }

    private async Task<(SourceInventoryEntry? Previous, IngestionInput Input)> ProveFailedRetryAsync(
        FailedUnitRecord record, IngestionInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(input);
        RejectCallerRevision(input);
        if (_sourceInventory is null || input.FailedRetry is not null || input.RefreshExistingSource
            || input.TenantId != record.TenantId || input.CaseId != record.CaseId || input.SourceUri != record.SourceUri
            || input.SourceType != record.SourceType || input.PayloadReference != record.SourcePayloadReference)
        { throw new FailedRetryEligibilityException("failed-retry-source-mismatch"); }
        SourceInventoryEntry? previous = await _sourceInventory.FindFailedRetryAsync(record, cancellationToken).ConfigureAwait(false);
        string dedup = DedupKeyBuilder.BuildKey(record.TenantId, record.CaseId, record.SourceUri);
        bool legacyDedup = previous is null && record.SourceType == SourceType.Event && record.MemoryUnitId != dedup
            && record.SourcePayloadReference is { ContentKind: WorkflowPayloadKind.SourceBytes } reference
            && reference.TenantId == record.TenantId && reference.MemoryUnitId == dedup;
        string previousWorkflow = previous?.WorkflowInstanceId ?? (legacyDedup ? dedup : record.MemoryUnitId);
        WorkflowState? state = await _workflowClient.GetWorkflowStateAsync(previousWorkflow, true, cancellationToken).ConfigureAwait(false);
        IngestionInput? stored = state?.Exists == true ? state.ReadInputAs<IngestionInput>() : null;
        bool payloadMatches = stored is not null && (stored.PayloadReference == record.SourcePayloadReference
            || (legacyDedup && stored.PayloadReference is null && stored.ContentBytes is { Length: > 0 }
                && IngestionPayloadClaimCheck.GetSourceReference(previousWorkflow, stored) == record.SourcePayloadReference));
        if (state?.RuntimeStatus != WorkflowRuntimeStatus.Failed || state.WorkflowName != nameof(IngestionWorkflow) || stored is null
            || stored.TenantId != record.TenantId || stored.CaseId != record.CaseId || stored.SourceUri != record.SourceUri
            || stored.RefreshExistingSource || stored.SourceType != record.SourceType || !payloadMatches
            || (stored.FailedRetry is { } retry && retry.MemoryUnitId != record.MemoryUnitId)
            || (previous?.FailedRetryMemoryUnitId is { } intended && stored.FailedRetry?.MemoryUnitId != intended)
            || (previous is null && (stored.SourceInventoryTracked || stored.FailedRetry is not null
                || (!legacyDedup && stored.SourceType == SourceType.Event && previousWorkflow.StartsWith("dedup:", StringComparison.Ordinal)))))
        { throw new FailedRetryEligibilityException("failed-retry-workflow-proof-mismatch"); }
        return (previous, input with { FailedRetry = new(previousWorkflow, record.MemoryUnitId), Revision = stored.Revision });
    }

    /// <summary>Exception data key marking workflow dispatch failures where absence in Dapr could not be proven.</summary>
    internal const string AmbiguousHandoffKey = "WorkAdmissionHandoffAmbiguous";

    /// <summary>Determines whether a workflow scheduling failure left Dapr workflow existence ambiguous.</summary>
    internal static bool IsHandoffAmbiguous(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.Data.Contains(AmbiguousHandoffKey);
    }

    /// <summary>Schedules a unit whose original caller already completed the quota handshake.</summary>
    internal async Task<string> ScheduleAdmittedAsync(string instanceId, IngestionInput input, WorkReservation work, CancellationToken cancellationToken,
        string? ownershipGeneration = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        RejectCallerRevision(input);
        return (await ScheduleAdmittedCoreAsync(instanceId, input, work, cancellationToken, ownershipGeneration).ConfigureAwait(false)).InstanceId;
    }

    private Task<(string InstanceId, bool Dispatched)> ScheduleAdmittedCoreAsync(string instanceId, IngestionInput input, WorkReservation work,
        CancellationToken cancellationToken, string? ownershipGeneration)
    {
        if (work.WorkId != instanceId || work.WorkflowId != instanceId || work.Kind is not (WorkKind.Ingestion or WorkKind.Batch)
            || work.Releasing || input.FailedRetry is not null)
        {
            throw new InvalidOperationException("work-admission-handoff-mismatch");
        }

        return ScheduleCoreAsync(instanceId, input, null, cancellationToken, work, ownershipGeneration);
    }

    private async Task<(string InstanceId, bool Dispatched)> ScheduleCoreAsync(string instanceId, IngestionInput input, SourceInventoryEntry? previous,
        CancellationToken cancellationToken, WorkReservation? work = null, string? ownershipGeneration = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentNullException.ThrowIfNull(input);

        IngestionIdentityGuard.Input(input, instanceId);
        if (ownershipGeneration is not null && _sourceInventory is null)
        { throw new InvalidOperationException("unit-ownership-inventory-required"); }
        input = await IngestionPayloadClaimCheck.NormalizeSourceAsync(_payloadStore, input, cancellationToken).ConfigureAwait(false);
        if (input.RefreshExistingSource)
        {
            ArgumentNullException.ThrowIfNull(input.ContentBytes);
            input = input with
            {
                RefreshIdentityDigest = SourceRefreshProtocol.CreateIdentityDigest(
                    input.SourceUri, input.ContentType, input.SourceRevisionNumber, input.Metadata, input.ContentBytes),
            };
        }

        bool requireExistingAdmission = false;
        bool existingWorkflowTerminal = false;
        if (_sourceInventory is not null && input.FailedRetry is null)
        {
            WorkflowState? existing = await _workflowClient.GetWorkflowStateAsync(instanceId, true, cancellationToken).ConfigureAwait(false);
            if (existing?.Exists == true)
            {
                if (!MatchesScheduledIdentity(instanceId, existing, input))
                { throw new InvalidOperationException("source-inventory-existing-workflow-identity"); }
                if ((input.Revision is not null || existing.ReadInputAs<IngestionInput>()?.AdmissionFence is not null)
                    && (!await _sourceInventory.CanConvergeWorkflowAsync(instanceId, input, cancellationToken).ConfigureAwait(false)
                        || !await IsObservedWorkflowConvergeableAsync(instanceId, input, existing, cancellationToken).ConfigureAwait(false)))
                {
                    throw new InvalidOperationException("accepted-ingestion-workflow-not-convergeable");
                }

                requireExistingAdmission = true;
                existingWorkflowTerminal = existing.RuntimeStatus is WorkflowRuntimeStatus.Completed or WorkflowRuntimeStatus.Failed;
            }
        }
        bool needsReservation = !requireExistingAdmission && work is null && _admission is not null;
        // The coordinator owns pre-admitted work on failure. A reservation opened here belongs
        // to this call only until dispatch, or after a definitive absence has been observed.
        bool releaseOwned = needsReservation;
        await using WorkAdmissionLease pending = new(() => releaseOwned
            ? SettlePendingAsync(input.TenantId, work)
            : Task.CompletedTask);
        // Failed retries allocate a fresh attempt ID. A quota refusal must not
        // append an unscheduled obligation for each of those disposable IDs.
        if (needsReservation && (input.Revision is null || input.FailedRetry is not null))
        {
            work = await ReserveWorkAsync().ConfigureAwait(false);
        }

        if (input.RefreshExistingSource)
        {
            if (_refreshPublication is null) { throw new InvalidOperationException("source-refresh-unavailable"); }
            if (_sourceInventory is not null && input.FailedRetry is null
                && await _sourceInventory.IsCompletedAdmissionAsync(instanceId, input, cancellationToken).ConfigureAwait(false))
            {
                return await ConvergedAsync(dispatched: false).ConfigureAwait(false);
            }

            input = input with { RefreshIdentityDigest = await _refreshPublication.PrepareAsync(input, cancellationToken).ConfigureAwait(false) };
        }
        bool ownsAdmission = false;
        IngestionInput slimInput;
        try
        {
            if (_sourceInventory is not null)
            {
                if (input.FailedRetry is null)
                {
                    SourceInventoryAdmissionResult admission = await _sourceInventory.AdmitWithOwnershipAsync(instanceId, input, cancellationToken, requireExistingAdmission, ownershipGeneration).ConfigureAwait(false);
                    if (admission.AlreadyCompleted)
                    {
                        return await ConvergedAsync(dispatched: false).ConfigureAwait(false);
                    }

                    ownsAdmission = admission.OwnsAdmission;
                }
                else
                {
                    // Redis may commit Preparing even when the first reply is lost.
                    // Only this call can own the unique retry attempt.
                    ownsAdmission = true;
                    await _sourceInventory.AdmitFailedRetryAsync(instanceId, input, previous, cancellationToken).ConfigureAwait(false);
                }
                input = input with { SourceInventoryTracked = true };
                if (requireExistingAdmission)
                {
                    // The original durable workflow owns this accepted schedule. Repair its
                    // acknowledgement without scheduling a second execution or fresh candidate.
                    await _inFlightRegistry.TrackAsync(new(input.TenantId, instanceId, _timeProvider.GetUtcNow()), cancellationToken).ConfigureAwait(false);
                    await _sourceInventory.SetSchedulingAsync(input.TenantId, input.SourceUri, instanceId, "Scheduled", cancellationToken).ConfigureAwait(false);
                    return await ConvergedAsync(dispatched: !existingWorkflowTerminal).ConfigureAwait(false);
                }
            }

            slimInput = await PrepareInputAsync(
                    _payloadStore,
                    input.FailedRetry?.MemoryUnitId ?? instanceId,
                    input,
                    _workflowConfigurationCapture,
                    _workflowTraceContextCapture,
                    cancellationToken)
                .ConfigureAwait(false);

            // A refused reservation must remain provably undispatched (Preparing).
            if (needsReservation && work is null)
            {
                work = await ReserveWorkAsync().ConfigureAwait(false);
            }

            // Capture only the shared reservation identity. Producer claims are private
            // to the caller, and the batch and direct child protocols stay independent.
            if (work is { Kind: WorkKind.Ingestion })
            {
                slimInput = slimInput with { AdmissionFence = work.Fence };
            }

            IngestionWorkflowInFlightEntry trackedEntry = new(input.TenantId, instanceId, _timeProvider.GetUtcNow());
            await _inFlightRegistry
                .TrackAsync(trackedEntry, cancellationToken)
                .ConfigureAwait(false);
            if (_sourceInventory is not null)
            {
                await _sourceInventory.SetSchedulingAsync(input.TenantId, input.SourceUri, instanceId, "Scheduling", cancellationToken,
                    requireLiveUnit: input.Revision is not null && input.FailedRetry is null).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (InvalidOperationException ex) when (ex.Message == "source-inventory-scheduling-conflict" && _sourceInventory is not null && input.FailedRetry is null)
        {
            if (await TryConvergeExistingWorkflowAsync(instanceId, input, cancellationToken, work).ConfigureAwait(false))
            {
                releaseOwned = false;
                return (instanceId, false);
            }

            throw;
        }
        catch
        {
            if (_sourceInventory is not null && ownsAdmission)
            {
                using var proofBudget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                try
                {
                    if (input.FailedRetry is null)
                    {
                        await _sourceInventory.SetUnscheduledIfPreparingAsync(instanceId, input, proofBudget.Token).ConfigureAwait(false);
                    }
                    else if (await _sourceInventory.SettleUndispatchedRetryAsync(instanceId, input, proofBudget.Token).ConfigureAwait(false))
                    {
                        await _inFlightRegistry.RemoveAsync(instanceId, proofBudget.Token).ConfigureAwait(false);
                    }
                }
                catch (Exception proofFailure)
                {
                    LogUnscheduledProofFailed(_logger, proofFailure, input.TenantId, instanceId);
                }
            }
            throw;
        }

        releaseOwned = false;
        bool acknowledged = false;
        try
        {
            string accepted = await _workflowClient.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), instanceId, slimInput, null, cancellationToken).ConfigureAwait(false);
            if (accepted != instanceId)
            {
                InvalidOperationException mismatch = new("source-inventory-scheduler-identity-mismatch");
                mismatch.Data[AmbiguousHandoffKey] = true;
                throw mismatch;
            }
            acknowledged = true;
            if (_sourceInventory is not null)
            {
                await _sourceInventory.SetSchedulingAsync(input.TenantId, input.SourceUri, instanceId, "Scheduled", cancellationToken).ConfigureAwait(false);
            }
            await SettlePendingAsync(input.TenantId, work, dispatched: true).ConfigureAwait(false);
            return (instanceId, true);
        }
        catch (OperationCanceledException ex)
        {
            ex.Data[AmbiguousHandoffKey] = true;
            await SettlePendingAsync(input.TenantId, work, dispatched: true).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (input.FailedRetry is null)
            {
                bool verifiedAbsent;
                bool converged;
                bool canceled;
                try
                {
                    (verifiedAbsent, converged, canceled) = await InspectScheduleFailureAsync(
                        instanceId, input, cancellationToken, work).ConfigureAwait(false);
                }
                catch (Exception inspectionFailure)
                {
                    inspectionFailure.Data[AmbiguousHandoffKey] = true;
                    await SettlePendingAsync(input.TenantId, work, dispatched: true).ConfigureAwait(false);
                    throw;
                }

                if (converged)
                {
                    return (instanceId, acknowledged);
                }

                if (canceled)
                {
                    // A matching canceled instance cannot own a live handoff.
                    releaseOwned = needsReservation;
                    throw new InvalidOperationException("accepted-ingestion-workflow-not-convergeable", ex);
                }

                if (!verifiedAbsent || acknowledged || IsHandoffAmbiguous(ex))
                {
                    // Cannot prove workflow is absent; never delete a potentially live concurrent winner's tracking entry.
                    ex.Data[AmbiguousHandoffKey] = true;
                    await SettlePendingAsync(input.TenantId, work, dispatched: true).ConfigureAwait(false);
                    LogWorkflowSchedulingFailed(_logger, ex, input.TenantId, instanceId);
                    throw;
                }
            }
            else
            {
                // A failed retry has no negative workflow proof here, even when
                // the inventory acknowledgement failed after a successful start.
                ex.Data[AmbiguousHandoffKey] = true;
                await SettlePendingAsync(input.TenantId, work, dispatched: true).ConfigureAwait(false);
                LogWorkflowSchedulingFailed(_logger, ex, input.TenantId, instanceId);
                throw;
            }

            releaseOwned = needsReservation && !IsHandoffAmbiguous(ex);

            try
            {
                await _inFlightRegistry.RemoveAsync(instanceId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception removeEx) when (removeEx is not OperationCanceledException)
            {
                LogInFlightTrackingCleanupFailed(_logger, removeEx, input.TenantId, instanceId);
            }

            LogWorkflowSchedulingFailed(_logger, ex, input.TenantId, instanceId);
            throw;
        }

        async Task<WorkReservation> ReserveWorkAsync()
            => await _admission!.ReserveAsync(input.TenantId, instanceId, WorkKind.Ingestion, instanceId, cancellationToken)
                .ConfigureAwait(false) ?? throw new WorkAdmissionRefusedException();

        async Task<(string InstanceId, bool Dispatched)> ConvergedAsync(bool dispatched)
        {
            releaseOwned = false;
            await SettlePendingAsync(input.TenantId, work, dispatched).ConfigureAwait(false);
            return (instanceId, false);
        }
    }

    /// <summary>Attempts to converge a scheduling conflict onto an already-live or completed eligible workflow.</summary>
    internal async Task<bool> TryConvergeExistingWorkflowAsync(string instanceId, IngestionInput input, CancellationToken cancellationToken, WorkReservation? work = null)
    {
        if (_sourceInventory is not null
            && !await _sourceInventory.CanConvergeWorkflowAsync(instanceId, input, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        WorkflowState? observed;
        try
        {
            observed = await _workflowClient.GetWorkflowStateAsync(instanceId, true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            return false;
        }

        // Completed inventory can outlive a workflow, but cannot override a conflicting
        // live identity or a terminal failure after the inventory update.
        if (observed?.Exists == true)
        {
            if (!MatchesScheduledIdentity(instanceId, observed, input))
            {
                throw new InvalidOperationException("source-inventory-existing-workflow-identity");
            }

            if (!await IsObservedWorkflowConvergeableAsync(instanceId, input, observed, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }
        }

        if (observed?.RuntimeStatus == WorkflowRuntimeStatus.Completed && observed.Exists
            || _sourceInventory is not null
                && await _sourceInventory.IsCompletedAdmissionAsync(instanceId, input, cancellationToken).ConfigureAwait(false))
        {
            await SettlePendingAsync(input.TenantId, work).ConfigureAwait(false);
            return true;
        }

        if (observed?.Exists != true)
        {
            return false;
        }

        await SettlePendingAsync(input.TenantId, work, dispatched: true).ConfigureAwait(false);
        await _inFlightRegistry.TrackAsync(new(input.TenantId, instanceId, _timeProvider.GetUtcNow()), cancellationToken).ConfigureAwait(false);
        if (_sourceInventory is not null)
        {
            await _sourceInventory.SetSchedulingAsync(input.TenantId, input.SourceUri, instanceId, "Scheduled", cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Inspects workflow state after a scheduling failure, converging only when inventory and runtime status prove an eligible workflow.</summary>
    internal async Task<(bool VerifiedAbsent, bool Converged)> TryInspectOrConvergeAfterScheduleFailureAsync(
        string instanceId,
        IngestionInput input,
        CancellationToken cancellationToken, WorkReservation? work = null)
    {
        var result = await InspectScheduleFailureAsync(instanceId, input, cancellationToken, work).ConfigureAwait(false);
        return (result.VerifiedAbsent, result.Converged);
    }

    private async Task<(bool VerifiedAbsent, bool Converged, bool Canceled)> InspectScheduleFailureAsync(
        string instanceId, IngestionInput input, CancellationToken cancellationToken, WorkReservation? work)
    {
        WorkflowState? observed;
        try
        {
            observed = await _workflowClient.GetWorkflowStateAsync(instanceId, true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            return (VerifiedAbsent: false, Converged: false, Canceled: false);
        }

        if (observed?.Exists != true)
        {
            return (VerifiedAbsent: true, Converged: false, Canceled: false);
        }

        if (!MatchesScheduledIdentity(instanceId, observed, input))
        {
            throw new InvalidOperationException("source-inventory-existing-workflow-identity");
        }

        if (observed.RuntimeStatus == WorkflowRuntimeStatus.Canceled)
        {
            return (VerifiedAbsent: false, Converged: false, Canceled: true);
        }

        if (_sourceInventory is not null
            && !await _sourceInventory.CanConvergeWorkflowAsync(instanceId, input, cancellationToken).ConfigureAwait(false))
        {
            return (VerifiedAbsent: false, Converged: false, Canceled: false);
        }

        if (!await IsObservedWorkflowConvergeableAsync(instanceId, input, observed, cancellationToken).ConfigureAwait(false))
        {
            return (VerifiedAbsent: false, Converged: false, Canceled: false);
        }

        if (observed.RuntimeStatus == WorkflowRuntimeStatus.Completed)
        {
            await SettlePendingAsync(input.TenantId, work).ConfigureAwait(false);
            return (VerifiedAbsent: false, Converged: true, Canceled: false);
        }

        await SettlePendingAsync(input.TenantId, work, dispatched: true).ConfigureAwait(false);
        await _inFlightRegistry.TrackAsync(new(input.TenantId, instanceId, _timeProvider.GetUtcNow()), cancellationToken).ConfigureAwait(false);
        if (_sourceInventory is not null)
        {
            await _sourceInventory.SetSchedulingAsync(input.TenantId, input.SourceUri, instanceId, "Scheduled", cancellationToken).ConfigureAwait(false);
        }

        return (VerifiedAbsent: false, Converged: true, Canceled: false);
    }

    private async Task<bool> IsObservedWorkflowConvergeableAsync(
        string instanceId,
        IngestionInput input,
        WorkflowState observed,
        CancellationToken cancellationToken)
    {
        if (observed.RuntimeStatus is WorkflowRuntimeStatus.Failed
            or WorkflowRuntimeStatus.Canceled
            or WorkflowRuntimeStatus.Terminated
            or WorkflowRuntimeStatus.Suspended)
        {
            return false;
        }

        if (observed.RuntimeStatus == WorkflowRuntimeStatus.Completed)
        {
            return _sourceInventory is not null
                && await _sourceInventory.IsCompletedAdmissionAsync(instanceId, input, cancellationToken).ConfigureAwait(false);
        }

        if (_admission is not null && observed.ReadInputAs<IngestionInput>() is { } prior)
        {
            if (prior.AdmissionFence is { } fence)
            {
                // A live Dapr execution can recover an interrupted producer acknowledgement.
                // Never use a fresh reservation (or a reused instance ID) to confirm it.
                if (!await _admission.ConfirmIngestionDispatchAsync(input.TenantId, instanceId, fence).ConfigureAwait(false))
                {
                    throw new InvalidOperationException("work-admission-ownership-lost");
                }
            }
            else if (input.Revision is not null)
            {
                WorkReservation? owner = await _admission.FindAsync(input.TenantId, instanceId, cancellationToken).ConfigureAwait(false);
                if (owner is { PendingClaim: not null } or { DeploymentPending: true } or { ExclusivePending: true })
                {
                    throw new InvalidOperationException("work-admission-handoff-unproven");
                }
            }
        }

        return true;
    }

    private bool MatchesScheduledIdentity(string instanceId, WorkflowState observed, IngestionInput input)
    {
        IngestionInput? prior = observed.ReadInputAs<IngestionInput>();
        if (input.Revision is not null && prior is null)
        {
            throw new InvalidOperationException("accepted-ingestion-workflow-input-pending");
        }

        return observed.WorkflowName == nameof(IngestionWorkflow)
            && prior is not null
            && (_sourceInventory is null || prior.SourceInventoryTracked)
            && string.Equals(prior.TenantId, input.TenantId, StringComparison.Ordinal)
            && string.Equals(prior.CaseId, input.CaseId, StringComparison.Ordinal)
            && string.Equals(prior.SourceUri, input.SourceUri, StringComparison.Ordinal)
            && prior.Revision == input.Revision
            && (input.Revision is null || (prior.FailedRetry is null
                && prior.SourceType == input.SourceType && prior.ContentType == input.ContentType
                && prior.IngestedBy == input.IngestedBy && prior.CausationId == input.CausationId
                && prior.CorrelationId == input.CorrelationId && prior.IdempotencyToken == input.IdempotencyToken
                && prior.RefreshExistingSource == input.RefreshExistingSource && prior.SourceRevisionNumber == input.SourceRevisionNumber
                && prior.ExpectedMemoryUnitId == input.ExpectedMemoryUnitId && prior.ReopenSourceVersion == input.ReopenSourceVersion
                && IngestionAcceptanceIdentity.ComputeMetadataSha256(prior.Metadata) == IngestionAcceptanceIdentity.ComputeMetadataSha256(input.Metadata)
                && IngestionPayloadClaimCheck.GetSourceReference(instanceId, prior) == IngestionPayloadClaimCheck.GetSourceReference(instanceId, input)));
    }

    private async Task SettlePendingAsync(string tenantId, WorkReservation? work, bool dispatched = false)
    {
        if (work is null || _admission is null) { return; }
        try
        {
            // After a confirmed or ambiguous handoff, protect the shared slot once. No
            // producer can release it, and further attempts need no additional claims.
            if (dispatched)
            {
                if (work.PendingClaim is not null)
                {
                    await _admission.ConfirmIngestionDispatchAsync(tenantId, work).ConfigureAwait(false);
                }
            }
            else
            {
                await _admission.ReleaseUndispatchedAsync(tenantId, work).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            LogPendingReleaseFailure(_logger, ex, tenantId, work.WorkId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not settle pending ingestion quota for tenant {TenantId} and workflow {InstanceId}.")]
    private static partial void LogPendingReleaseFailure(ILogger logger, Exception exception, string tenantId, string instanceId);

    internal static Task<IngestionInput> PrepareInputAsync(
        IWorkflowPayloadStore payloadStore,
        string instanceId,
        IngestionInput input,
        IngestionWorkflowConfigurationCapture workflowConfigurationCapture,
        WorkflowTraceContextCapture workflowTraceContextCapture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workflowConfigurationCapture);
        ArgumentNullException.ThrowIfNull(workflowTraceContextCapture);
        IngestionInput configuredInput = workflowTraceContextCapture.Apply(workflowConfigurationCapture.Apply(input));
        return IngestionPayloadClaimCheck.PrepareAsync(payloadStore, instanceId, configuredInput, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not release the bounded scheduling lease for workflow {InstanceId} in tenant {TenantId}.")]
    private static partial void LogAcceptedScheduleLeaseReleaseFailed(ILogger logger, Exception exception, string tenantId, string instanceId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to settle unscheduled ingestion workflow {InstanceId} for tenant {TenantId}; its durable obligation remains retained.")]
    private static partial void LogUnscheduledProofFailed(ILogger logger, Exception exception, string tenantId, string instanceId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to remove unscheduled ingestion workflow {InstanceId} for tenant {TenantId} from the in-flight registry after schedule failure.")]
    private static partial void LogInFlightTrackingCleanupFailed(ILogger logger, Exception exception, string tenantId, string instanceId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to schedule tracked ingestion workflow {InstanceId} for tenant {TenantId}.")]
    private static partial void LogWorkflowSchedulingFailed(ILogger logger, Exception exception, string tenantId, string instanceId);
}
