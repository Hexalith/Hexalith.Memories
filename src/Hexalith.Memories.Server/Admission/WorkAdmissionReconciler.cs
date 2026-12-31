// <copyright file="WorkAdmissionReconciler.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Collections.Concurrent;

using Dapr.Workflow;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

/// <summary>Releases a fenced reservation after independently proving its workflow and tenant have terminated.</summary>
internal sealed partial class WorkAdmissionReconciler(
    WorkAdmission admission,
    IDaprWorkflowClient workflows,
    TimeProvider timeProvider,
    ILogger<WorkAdmissionReconciler> logger,
    TenantRegistryService registry,
    IBackgroundTenantAuthority authority) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(2), timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                string[] partitions = await admission.Deployment().GetReconcilablePartitionsAsync().WaitAsync(stoppingToken).ConfigureAwait(false);
                await ReconcileAsync(partitions, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                // Transport exception messages can contain routing identifiers.
                LogReconciliationUnavailable(logger);
            }
        }
    }

    /// <summary>Matches opaque partitions to registry candidates without opening a quota actor.</summary>
    internal async Task ReconcileAsync(string[] partitions, CancellationToken token)
    {
        if (partitions.Length == 0)
        {
            return;
        }

        var pending = partitions.ToHashSet(StringComparer.Ordinal);
        var candidates = await registry.ListCandidateIdsAsync(token).ConfigureAwait(false);
        var matching = candidates.Where(id => !string.IsNullOrWhiteSpace(id) && pending.Remove(WorkAdmission.Partition(id))).ToArray();
        if (pending.Count != 0)
        {
            LogReconciliationUnavailable(logger);
        }

        await Parallel.ForEachAsync(matching, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 8 },
            ReconcilePartitionAsync).ConfigureAwait(false);
    }

    /// <summary>Reconciles one tenant's releasing and terminal workflow reservations.</summary>
    internal async ValueTask ReconcilePartitionAsync(string tenantId, CancellationToken stoppingToken)
    {
        using var lease = await authority.AcquireAsync(tenantId, stoppingToken).ConfigureAwait(false);
        if (lease is null)
        {
            return;
        }

        string partition = WorkAdmission.Partition(tenantId);
        CancellationToken token = lease.Token;
        ITenantWorkQuotaActor owner = admission.Tenant(partition);
        WorkReservation[] reservations = await owner.GetOutstandingAsync().WaitAsync(token).ConfigureAwait(false);
        ConcurrentBag<InteractiveWorkRelease> durableReleases = [];

        foreach (WorkReservation releasing in reservations.Where(static work => work.Releasing))
        {
            token.ThrowIfCancellationRequested();
            if (releasing.Kind == WorkKind.Interactive)
            {
                _ = await owner.ReleaseAsync(releasing.WorkId, releasing.Fence).WaitAsync(token).ConfigureAwait(false);
            }
            else
            {
                durableReleases.Add(new(releasing.WorkId, releasing.Fence));
            }
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        var due = reservations.Where(work => !work.Releasing && work.WorkflowId is not null
            && (work.Running || now - work.QueuedAt >= TimeSpan.FromSeconds(15)))
            .GroupBy(static work => work.WorkflowId!, StringComparer.Ordinal);
        await Parallel.ForEachAsync(due, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 8 },
            async (units, cancellationToken) =>
            {
                WorkflowState? summary = await workflows.GetWorkflowStateAsync(units.Key, false, cancellationToken).ConfigureAwait(false);
                if (summary?.Exists == true && summary.RuntimeStatus is WorkflowRuntimeStatus.Completed or WorkflowRuntimeStatus.Failed
                    or WorkflowRuntimeStatus.Canceled or WorkflowRuntimeStatus.Terminated)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    WorkflowState? state = await workflows.GetWorkflowStateAsync(units.Key, true, cancellationToken).ConfigureAwait(false);
                    // The ID alone can be reused. Both reads must describe the same terminal execution.
                    if (state?.Exists != true || state.RuntimeStatus != summary.RuntimeStatus
                        || state.WorkflowName != summary.WorkflowName || state.CreatedAt != summary.CreatedAt
                        || state.LastUpdatedAt != summary.LastUpdatedAt)
                    {
                        return;
                    }

                    foreach (WorkReservation work in units)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        // A prior execution can outlive preflight expiry. Its identity does
                        // not prove anything about a new, never-issued deployment intent.
                        if (work.DeploymentPending)
                        {
                            _ = await owner.ReleaseUnissuedAsync(work.WorkId, work.Fence).WaitAsync(cancellationToken).ConfigureAwait(false);
                        }
                        else if (state.LastUpdatedAt >= work.QueuedAt && IsOwned(partition, work, state))
                        {
                            durableReleases.Add(new(work.WorkId, work.Fence));
                        }
                    }
                }
                else if (summary?.Exists != true)
                {
                    foreach (WorkReservation work in units)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (work.DeploymentPending && await owner.ReleaseUnissuedAsync(work.WorkId, work.Fence)
                            .WaitAsync(cancellationToken).ConfigureAwait(false))
                        {
                            continue;
                        }

                        if (now - work.QueuedAt >= TimeSpan.FromMinutes(1))
                        {
                            LogWorkUnconfirmed(logger, work.Kind, (long)(now - work.QueuedAt).TotalSeconds);
                        }
                    }
                }
            }).ConfigureAwait(false);

        if (!durableReleases.IsEmpty)
        {
            foreach (InteractiveWorkRelease[] chunk in durableReleases.Chunk(InteractiveWorkRelease.MaxBatchSize))
            {
                token.ThrowIfCancellationRequested();
                _ = await owner.ReleaseDurableBatchAsync(chunk).WaitAsync(token).ConfigureAwait(false);
            }
        }
    }

    private static bool IsOwned(string partition, WorkReservation work, WorkflowState state)
    {
        string? tenantId = work.Kind switch
        {
            WorkKind.Ingestion or WorkKind.Batch when state.WorkflowName == nameof(IngestionWorkflow)
                && work.WorkflowId == work.WorkId && !work.DeploymentPending
                && state.ReadInputAs<IngestionInput>() is { } input
                && (input.AdmissionFence is { } fence
                    ? work.Kind == WorkKind.Ingestion && fence == work.Fence
                    : work.Running || (!work.ExclusivePending && work.PendingClaim is null && work.AdditionalClaims is null))
                => input.TenantId,
            WorkKind.Repair when state.WorkflowName == nameof(ConsistencyRepairWorkflow)
                => state.ReadInputAs<ConsistencyRepairInput>()?.TenantId,
            WorkKind.Recovery when state.WorkflowName == nameof(RestoreWorkflow)
                => state.ReadInputAs<RestoreWorkflowInput>()?.TenantId,
            _ => null,
        };
        return !string.IsNullOrEmpty(tenantId) && WorkAdmission.Partition(tenantId) == partition;
    }

    [LoggerMessage(EventId = 8234, Level = LogLevel.Debug, Message = "WorkAdmissionHandoffUnconfirmed class={Kind} ageSeconds={AgeSeconds}.")]
    private static partial void LogWorkUnconfirmed(ILogger logger, WorkKind kind, long ageSeconds);

    [LoggerMessage(EventId = 8233, Level = LogLevel.Warning, Message = "Work admission terminal reconciliation unavailable; reservations retained.")]
    private static partial void LogReconciliationUnavailable(ILogger logger);
}
