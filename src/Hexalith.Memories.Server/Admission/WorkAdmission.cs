// <copyright file="WorkAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Security.Cryptography;
using System.Text;

using Dapr.Actors;
using Dapr.Actors.Client;


/// <summary>Routes trusted work identities to opaque tenant and deployment quota owners.</summary>
public sealed class WorkAdmission
{
    private static readonly TimeSpan _requestBudget = TimeSpan.FromMilliseconds(850);
    private readonly InteractiveWorkBatcher _interactive;
    private readonly IActorProxyFactory _proxies;
    private readonly TimeProvider _clock;

    /// <summary>Initializes an admission client for the authenticated Dapr application.</summary>
    public WorkAdmission(IActorProxyFactory proxies, TimeProvider? clock = null)
    {
        _proxies = proxies;
        _clock = clock ?? TimeProvider.System;
        _interactive = new(_clock);
    }

    /// <summary>Reserves from a running workflow activity, which already proves dispatch.</summary>
    internal Task<WorkReservation?> ReserveExecutingAsync(string tenantId, string workId, WorkKind kind, string workflowId)
        => kind == WorkKind.Ingestion && workflowId == workId
            ? Tenant(Partition(tenantId)).ReserveExecutingIngestionAsync(workId).WaitAsync(_requestBudget, _clock)
            : ReserveAsync(tenantId, workId, kind, workflowId, CancellationToken.None);

    /// <summary>Reserves one unit after authorization and before an irreversible handoff.</summary>
    internal async Task<WorkReservation?> ReserveAsync(string tenantId, string workId, WorkKind kind, string? workflowId, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ITenantWorkQuotaActor owner = Tenant(Partition(tenantId));
        if (kind != WorkKind.Ingestion || workflowId != workId)
        {
            return await owner.ReserveAsync(workId, kind, workflowId).WaitAsync(_requestBudget, _clock, token).ConfigureAwait(false);
        }

        long started = _clock.GetTimestamp();
        string claim = await owner.PrepareProducerClaimAsync(workId).WaitAsync(_requestBudget, _clock, token).ConfigureAwait(false);
        TimeSpan remaining = _requestBudget - _clock.GetElapsedTime(started);
        if (remaining <= TimeSpan.Zero) { throw new TimeoutException("Work admission deadline expired."); }
        Task<WorkReservation?>? reserve = null;
        try
        {
            reserve = owner.ReserveProducerAsync(workId, claim);
            return await reserve.WaitAsync(remaining, _clock, token).ConfigureAwait(false);
        }
        catch
        {
            // The producer has not reached dispatch. The actor can cancel an
            // unused ticket or release the issued claim even with no RPC reply.
            _ = SettleProducerAsync(owner, workId, claim, reserve);
            throw;
        }
    }

    private static async Task SettleProducerAsync(ITenantWorkQuotaActor owner, string workId, string claim,
        Task<WorkReservation?>? reserve)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                await owner.ReleaseUndispatchedAsync(workId, claim).WaitAsync(_requestBudget).ConfigureAwait(false);
                break;
            }
            catch (Exception)
            {
                // A lost settlement reply is safe to retry with this one-use identity.
            }
        }

        if (reserve is not null)
        {
            try { await reserve.ConfigureAwait(false); }
            catch (Exception) { /* Observed after the caller timed out. */ }
        }
    }

    /// <summary>Retires producer claims once the workflow may own its existing slot.</summary>
    internal Task<bool> ConfirmIngestionDispatchAsync(string tenantId, WorkReservation work)
        => ConfirmIngestionDispatchAsync(tenantId, work.WorkId, work.Fence);

    /// <summary>Revalidates the original reservation captured in an acknowledged workflow execution.</summary>
    internal Task<bool> ConfirmIngestionDispatchAsync(string tenantId, string workId, string fence)
        => Tenant(Partition(tenantId)).ConfirmIngestionDispatchAsync(workId, fence).WaitAsync(_requestBudget, _clock);

    /// <summary>Surrenders exactly this pending producer claim, including legacy exclusive reservations.</summary>
    internal Task<bool> ReleaseUndispatchedAsync(string tenantId, WorkReservation work)
    {
        string? claim = PendingClaim(work);
        return claim is null
            ? Task.FromResult(false)
            : Tenant(Partition(tenantId)).ReleaseUndispatchedAsync(work.WorkId, claim).WaitAsync(_requestBudget, _clock);
    }

    /// <summary>Acquires running capacity for an exact, previously reserved identity and returns its current state.</summary>
    internal Task<WorkReservation?> StartOwnedAsync(string tenantId, WorkReservation work, CancellationToken token)
        => StartOwnedAsync(tenantId, work.WorkId, work.Fence, token);

    /// <summary>Offers running capacity only to the same execution that confirmed its handoff.</summary>
    internal Task<WorkReservation?> StartOwnedAsync(string tenantId, string workId, string fence, CancellationToken token)
        => Tenant(Partition(tenantId)).StartOwnedAsync(workId, fence).WaitAsync(_requestBudget, _clock, token);

    /// <summary>Reserves and offers a bounded workflow batch for one trusted tenant in a single actor turn.</summary>
    internal Task<WorkReservation?[]> StartWorkflowBatchAsync(string tenantId, string workflowId, WorkAdmissionInput[] inputs, CancellationToken token)
        => Tenant(Partition(tenantId)).StartWorkflowBatchAsync(
            workflowId,
            Array.ConvertAll(inputs, static item => item.WorkId),
            Array.ConvertAll(inputs, static item => item.Kind),
            Array.ConvertAll(inputs, static item => item.Existing)).WaitAsync(_requestBudget, _clock, token);

    /// <summary>Acquires synchronous running capacity or refuses without retaining a deferred job.</summary>
    internal async Task<WorkAdmissionLease?> TryAcquireAsync(string tenantId, WorkKind kind, CancellationToken token)
    {
        DateTimeOffset deadline = _clock.GetUtcNow() + _requestBudget;
        using var admissionTimeout = new CancellationTokenSource(_requestBudget, _clock);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token, admissionTimeout.Token);
        string partition = Partition(tenantId);
        string workId = Guid.NewGuid().ToString("N");
        ITenantWorkQuotaActor owner = Tenant(partition);
        if (kind == WorkKind.Interactive)
        {
            InteractiveWorkReserve request = new(workId, Guid.NewGuid().ToString("N"), deadline);
            try
            {
                bool acquired = await _interactive.ReserveAsync(partition, owner, request, budget.Token).ConfigureAwait(false);
                return acquired
                    ? new WorkAdmissionLease(() => _interactive.ReleaseAsync(partition, owner, new(workId, request.Fence)))
                    : null;
            }
            catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
            {
                throw new TimeoutException("Work admission deadline expired.", ex);
            }
        }

        Task<WorkReservation?> reserve = owner.ReserveAsync(workId, kind, null);
        WorkReservation? work;
        try
        {
            work = await reserve.WaitAsync(budget.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            // The actor turn can still finish after a local wait was cancelled. Observe it and
            // settle that exact reservation, never a later operation or another tenant's work.
            _ = SettleLateReservationAsync(owner, reserve);
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("Work admission deadline expired.", ex);
        }

        if (work is null)
        {
            return null;
        }

        bool began = false;
        try
        {
            began = work.Running || await owner.TryStartAsync(work.WorkId, work.Fence).WaitAsync(budget.Token).ConfigureAwait(false);
            if (!began)
            {
                return null;
            }

            return new WorkAdmissionLease(() => owner.ReleaseAsync(work.WorkId, work.Fence));
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Work admission deadline expired.", ex);
        }
        finally
        {
            if (!began)
            {
                // Refusal must not wait on a third actor round trip. The exact fence allows
                // independent, retryable cleanup even if the running decision was ambiguous.
                _ = SettleLateReservationAsync(owner, reserve);
            }
        }
    }

    /// <summary>Reads an exact tenant-owned reference after the status caller is authorized.</summary>
    internal Task<WorkReservation?> FindAsync(string tenantId, string workId, CancellationToken token)
        => Tenant(Partition(tenantId)).FindAsync(workId).WaitAsync(_requestBudget, _clock, token);

    /// <summary>Creates a tenant owner proxy from an opaque partition, never from untrusted input.</summary>
    internal ITenantWorkQuotaActor Tenant(string partition)
        => _proxies.CreateActorProxy<ITenantWorkQuotaActor>(new ActorId(partition), nameof(TenantWorkQuotaActor));

    /// <summary>Gets the independent deployment owner.</summary>
    internal IDeploymentWorkQuotaActor Deployment()
        => _proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(new ActorId(DeploymentWorkQuotaActor.Owner), nameof(DeploymentWorkQuotaActor));

    /// <summary>Computes a fixed-length tenant routing handle.</summary>
    internal static string Partition(string tenantId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"memories-admission:{tenantId}")));
    }

    private static string? PendingClaim(WorkReservation work)
        => work.Running || work.Releasing ? null : work.PendingClaim ?? (work.ExclusivePending ? work.Fence : null);

    private static async Task SettleLateReservationAsync(ITenantWorkQuotaActor owner, Task<WorkReservation?> reserve)
    {
        try
        {
            if (await reserve.ConfigureAwait(false) is { } work)
            {
                await owner.ReleaseAsync(work.WorkId, work.Fence).ConfigureAwait(false);
            }
        }
        catch
        {
            // The tenant owner retains any ambiguous reservation for reconciliation.
        }
    }
}
