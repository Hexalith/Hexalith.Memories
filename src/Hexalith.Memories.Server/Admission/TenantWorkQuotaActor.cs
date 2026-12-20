// <copyright file="TenantWorkQuotaActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;

using Microsoft.Extensions.Options;

/// <summary>Persists tenant-side intent before crossing the independent deployment quota boundary.</summary>
internal sealed class TenantWorkQuotaActor(
    ActorHost host,
    IActorProxyFactory proxies,
    IOptions<WorkAdmissionOptions> options,
    TimeProvider timeProvider,
    WorkAdmissionReferenceTrace? referenceTrace = null)
    : Actor(host), ITenantWorkQuotaActor
{
    private const int MaxPendingClaims = 32;
    private const string PreparedKey = "ingestion-prepared-claims";
    private const string StateKey = "units";
    private const string SchedulingLeasesKey = "ingestion-scheduling-leases";
    private IDeploymentWorkQuotaActor? _deployment;
    private Dictionary<string, WorkReservation>? _cachedEntries;

    private IDeploymentWorkQuotaActor Deployment
        => _deployment ??= proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(new ActorId(DeploymentWorkQuotaActor.Owner), nameof(DeploymentWorkQuotaActor));

    /// <inheritdoc/>
    protected override Task OnDeactivateAsync()
    {
        _cachedEntries = null;
        return base.OnDeactivateAsync();
    }

    /// <inheritdoc/>
    public async Task<bool> TryClaimIngestionScheduleAsync(string workflowId, string owner)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowId);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        Dictionary<string, IngestionSchedulingLease> leases = await ReadSchedulingLeasesAsync().ConfigureAwait(false);
        DateTimeOffset now = timeProvider.GetUtcNow();
        if (leases.TryGetValue(workflowId, out IngestionSchedulingLease? lease) && lease.ExpiresAt > now)
        {
            if (lease.Owner == owner)
            {
                return true;
            }

            Logger.LogDebug("The ingestion scheduling lease is held by another caller.");
            return false;
        }

        foreach (string expired in leases.Where(entry => entry.Value.ExpiresAt <= now).Select(entry => entry.Key).ToArray())
        {
            leases.Remove(expired);
        }

        if (leases.Count >= options.Value.TenantPending)
        {
            Logger.LogWarning("The tenant ingestion scheduling lease limit was reached.");
            return false;
        }

        leases.Add(workflowId, new(owner, now.AddSeconds(30)));
        await PersistSchedulingLeasesAsync(leases).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> ReleaseIngestionScheduleAsync(string workflowId, string owner)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowId);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        Dictionary<string, IngestionSchedulingLease> leases = await ReadSchedulingLeasesAsync().ConfigureAwait(false);
        if (!leases.TryGetValue(workflowId, out IngestionSchedulingLease? lease) || lease.Owner != owner)
        {
            return false;
        }

        leases.Remove(workflowId);
        await PersistSchedulingLeasesAsync(leases).ConfigureAwait(false);
        return true;
    }

    private async Task<Dictionary<string, IngestionSchedulingLease>> ReadSchedulingLeasesAsync()
        => new((await StateManager.TryGetStateAsync<Dictionary<string, IngestionSchedulingLease>>(SchedulingLeasesKey)
            .ConfigureAwait(false)).Value ?? [], StringComparer.Ordinal);

    private async Task PersistSchedulingLeasesAsync(Dictionary<string, IngestionSchedulingLease> leases)
    {
        await StateManager.SetStateAsync(SchedulingLeasesKey, leases).ConfigureAwait(false);
        await StateManager.SaveStateAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<string> PrepareProducerClaimAsync(string workId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workId);
        var prepared = await ReadPreparedAsync().ConfigureAwait(false);
        // An unanswered prepare occupies no quota. Discarding an unused ticket
        // can only refuse a delayed reservation, never revoke a granted claim.
        if (prepared.Count >= 1024) { prepared.Remove(prepared.Keys.First()); }
        string claim = Guid.NewGuid().ToString("N");
        prepared.Add(claim, workId);
        await SavePreparedAsync(prepared).ConfigureAwait(false);
        return claim;
    }

    /// <inheritdoc/>
    public async Task<WorkReservation?> ReserveProducerAsync(string workId, string claim)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claim);
        if (!await ConsumePreparedAsync(workId, claim).ConfigureAwait(false))
        {
            // A duplicated call may observe only its own still-pending grant.
            var entries = await ReadSnapshotAsync().ConfigureAwait(false);
            return entries.TryGetValue(workId, out var work) && !work.Running && !work.Releasing
                && (work.PendingClaim == claim || work.AdditionalClaims?.Contains(claim, StringComparer.Ordinal) == true)
                ? work with { PendingClaim = claim, AdditionalClaims = null } : null;
        }
        return await ReserveCoreAsync(workId, WorkKind.Ingestion, workId, claim).ConfigureAwait(false);
    }

    private async Task<Dictionary<string, string>> ReadPreparedAsync()
        => new(await StateManager.GetOrAddStateAsync(PreparedKey, new Dictionary<string, string>(StringComparer.Ordinal))
            .ConfigureAwait(false), StringComparer.Ordinal);

    private async Task SavePreparedAsync(Dictionary<string, string> prepared)
    {
        await StateManager.SetStateAsync(PreparedKey, prepared).ConfigureAwait(false);
        await StateManager.SaveStateAsync().ConfigureAwait(false);
    }

    private async Task<bool> ConsumePreparedAsync(string workId, string claim)
    {
        var prepared = await ReadPreparedAsync().ConfigureAwait(false);
        if (!prepared.TryGetValue(claim, out string? expected) || expected != workId) { return false; }
        prepared.Remove(claim);
        await SavePreparedAsync(prepared).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public Task<WorkReservation?> ReserveAsync(string workId, WorkKind kind, string? workflowId)
        => ReserveCoreAsync(workId, kind, workflowId, null);

    /// <inheritdoc/>
    public Task<WorkReservation?> ReserveExecutingIngestionAsync(string workId)
        => ReserveCoreAsync(workId, WorkKind.Ingestion, workId, null, executing: true);

    private async Task<WorkReservation?> ReserveCoreAsync(string workId, WorkKind kind, string? workflowId, string? producerClaim, bool executing = false)
    {
        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        await ReconcileReleasesAsync(entries).ConfigureAwait(false);

        bool existing = entries.TryGetValue(workId, out WorkReservation? work);
        if (work is not null)
        {
            bool ingress = kind is WorkKind.Ingestion or WorkKind.Batch && work.Kind is WorkKind.Ingestion or WorkKind.Batch;
            if (work.Releasing || work.WorkflowId != workflowId || (work.Kind != kind && !ingress))
            {
                return null;
            }

            // An activity without an existing fence may be a delayed retry from a
            // prior execution. Only the producer can settle its outstanding claim.
            if (executing && (work.DeploymentPending || work.ExclusivePending || work.PendingClaim is not null || work.AdditionalClaims is not null))
            {
                return null;
            }

            if (!work.Running && work.AdditionalClaims?.Length >= MaxPendingClaims - 1)
            {
                return null;
            }
        }
        else
        {
            // A different producer can arrive after a lost deployment response. The
            // serialized actor has never issued these intents, so settle their exact
            // deployment fences before counting pending slots. Same-ID retries above
            // retain the original fence, including across actor reactivation.
            if (kind != WorkKind.Interactive)
            {
                foreach (WorkReservation intent in entries.Values.Where(IsUnissued).ToArray())
                {
                    if (!await ReleaseOwnedAsync(entries, intent).ConfigureAwait(false))
                    {
                        return null;
                    }
                }
            }

            if (kind == WorkKind.Interactive
                ? entries.Values.Count(static entry => entry.Kind == WorkKind.Interactive) >= options.Value.TenantRunning
                : entries.Values.Count(static entry => entry.Kind != WorkKind.Interactive && !entry.Running && !entry.Releasing) >= options.Value.TenantPending)
            {
                return null;
            }

            work = new(workId, Guid.NewGuid().ToString("N"), kind, workflowId, timeProvider.GetUtcNow())
            {
                DeploymentPending = !executing && kind == WorkKind.Ingestion && workflowId == workId,
            };
            entries.Add(workId, work);
            await SaveAsync(entries).ConfigureAwait(false);
        }

        referenceTrace?.Classify(work.Fence, work.Kind);
        bool available = work.Kind == WorkKind.Interactive
            ? await Deployment.TryAcquireInteractiveAsync(Id.GetId(), work.Fence).ConfigureAwait(false)
            : await Deployment.ReserveAsync(Id.GetId(), work.Fence, false, work.Kind == WorkKind.Ingestion).ConfigureAwait(false);
        if (available)
        {
            if (work.Kind == WorkKind.Interactive && !work.Running)
            {
                work = work with { Running = true, StartedAt = timeProvider.GetUtcNow() };
                entries[workId] = work;
                await SaveAsync(entries).ConfigureAwait(false);
                referenceTrace?.Started(work.Fence);
            }

            // The deployment call can fault after accepting the fence. Persist only the
            // original intent before the call, then issue a claim to the successful caller.
            string? claim = null;
            if (!work.Running && (work.DeploymentPending || work.PendingClaim is not null || work.ExclusivePending))
            {
                claim = producerClaim ?? Guid.NewGuid().ToString("N");
                work = work.DeploymentPending
                    ? work with { DeploymentPending = false, ExclusivePending = true, PendingClaim = claim }
                    : work with
                    {
                        ExclusivePending = false,
                        // Older snapshots used the fence for their sole pending producer.
                        PendingClaim = work.PendingClaim ?? work.Fence,
                        AdditionalClaims = [.. work.AdditionalClaims ?? [], claim],
                    };
                entries[workId] = work;
                await SaveAsync(entries).ConfigureAwait(false);
            }

            return work with { PendingClaim = claim, AdditionalClaims = null };
        }

        referenceTrace?.Refused(work.Fence);
        if (!existing || work.DeploymentPending)
        {
            _ = entries.Remove(workId);
            await SaveAsync(entries).ConfigureAwait(false);
        }
        return null;
    }

    /// <inheritdoc/>
    public async Task<WorkReservation?[]> ReserveInteractiveAsync(InteractiveWorkReserve[] requests)
    {
        return (await ExchangeInteractiveAsync([], requests).ConfigureAwait(false)).Reserved;
    }

    /// <inheritdoc/>
    public async Task<InteractiveWorkDecisions> ExchangeInteractiveAsync(InteractiveWorkRelease[] releases, InteractiveWorkReserve[] requests)
    {
        ArgumentNullException.ThrowIfNull(releases);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(releases.Length, InteractiveWorkRelease.MaxBatchSize);
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(requests.Length, InteractiveWorkReserve.MaxBatchSize);

        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        if (requests.Length > 0)
        {
            // Leave this turn's exact release intents for its own acknowledgements.
            await ReconcileReleasesAsync(entries, releases).ConfigureAwait(false);
        }

        HashSet<InteractiveWorkRelease> owned = MarkInteractiveReleases(entries, releases, out bool newReleaseIntents);
        Dictionary<string, DateTimeOffset> deadlines = StageInteractiveOffers(entries, requests, owned.Count, out HashSet<string> newIntents, out bool newOfferIntents);
        if (newReleaseIntents || newOfferIntents)
        {
            await SaveAsync(entries).ConfigureAwait(false);
            // Keep the durable intent snapshot separate from the results being assembled.
            entries = new(entries, StringComparer.Ordinal);
        }

        bool changed = false;
        Dictionary<string, WorkReservation> replies = new(StringComparer.Ordinal);
        List<DeploymentInteractiveOffer> offers = [];
        foreach ((string workId, DateTimeOffset deadline) in deadlines)
        {
            WorkReservation work = entries[workId];
            DateTimeOffset deploymentDeadline = work.InteractiveDeadline is { } original && original < deadline ? original : deadline;
            if (deploymentDeadline > timeProvider.GetUtcNow())
            {
                offers.Add(new(work.Fence, deploymentDeadline));
            }
            else if (newIntents.Contains(workId))
            {
                entries.Remove(workId);
                changed = true;
            }
            else
            {
                // Replay after expiry must reveal the original fence for exact cleanup.
                replies.Add(workId, work);
            }
        }

        DeploymentInteractiveOffer[] releaseOffers = [.. owned.Select(release =>
            new DeploymentInteractiveOffer(release.Fence, entries[release.WorkId].InteractiveDeadline.GetValueOrDefault()))];
        DeploymentInteractiveDecisions decisions = await ExchangeDeploymentAsync(releaseOffers, offers).ConfigureAwait(false);
        HashSet<InteractiveWorkRelease> confirmed = [.. owned.Where(release => decisions.Released?.GetValueOrDefault(release.Fence) == true)];
        foreach (InteractiveWorkRelease release in confirmed)
        {
            entries.Remove(release.WorkId);
            changed = true;
        }

        if (offers.Count > 0)
        {
            int free = options.Value.TenantRunning - entries.Values.Count(static work => work.Running);
            foreach (string workId in deadlines.Keys)
            {
                if (replies.ContainsKey(workId) || !entries.TryGetValue(workId, out WorkReservation? work))
                {
                    continue;
                }

                WorkReservation decision;
                if (decisions.Acquired is null || !decisions.Acquired.TryGetValue(work.Fence, out bool granted))
                {
                    decision = work with { Releasing = true };
                }
                else if (!granted)
                {
                    entries.Remove(workId);
                    changed = true;
                    continue;
                }
                else if (work.Running)
                {
                    decision = work;
                }
                else if (free > 0)
                {
                    free--;
                    decision = work with { Running = true, StartedAt = timeProvider.GetUtcNow() };
                }
                else
                {
                    // A contested release still occupies its tenant slot.
                    decision = work with { Releasing = true };
                }

                entries[workId] = decision;
                replies.Add(workId, decision);
                changed |= decision != work;
            }
        }

        if (changed)
        {
            await SaveAsync(entries).ConfigureAwait(false);
            foreach (WorkReservation granted in replies.Values.Where(static work => work.Running && !work.Releasing))
            {
                referenceTrace?.Started(granted.Fence);
            }
        }

        return new(Array.ConvertAll(releases, confirmed.Contains), Array.ConvertAll(requests, request =>
            request is not null && request.WorkId is not null && replies.TryGetValue(request.WorkId, out WorkReservation? reply)
            && reply.Fence == request.Fence ? reply : null));
    }

    /// <inheritdoc/>
    public async Task<bool> TryStartAsync(string workId, string fence)
        => (await StartOwnedAsync(workId, fence).ConfigureAwait(false))?.Running == true;

    /// <inheritdoc/>
    public async Task<WorkReservation?> StartOwnedAsync(string workId, string fence)
    {
        IReadOnlyDictionary<string, WorkReservation> snapshot = await ReadSnapshotAsync().ConfigureAwait(false);
        if (!snapshot.TryGetValue(workId, out WorkReservation? work) || work.Fence != fence || work.Releasing)
        {
            return null;
        }

        if (work.Running)
        {
            return work;
        }

        int running = 0, durable = 0, background = 0;
        foreach (WorkReservation entry in snapshot.Values)
        {
            if (!entry.Running)
            {
                continue;
            }

            running++;
            if (entry.Kind != WorkKind.Interactive)
            {
                durable++;
                if (entry.Kind != WorkKind.Ingestion)
                {
                    background++;
                }
            }
        }

        int maxDurable = options.Value.TenantRunning - options.Value.TenantInteractiveHeadroom;
        if (running >= options.Value.TenantRunning
            || (work.Kind != WorkKind.Interactive && durable >= maxDurable)
            || (work.Kind is not WorkKind.Interactive and not WorkKind.Ingestion && background >= maxDurable - options.Value.TenantIngestionHeadroom)
            || !await Deployment.TryStartAsync(Id.GetId(), fence).ConfigureAwait(false))
        {
            return work;
        }

        Dictionary<string, WorkReservation> entries = new(snapshot, StringComparer.Ordinal);
        work = work with { Running = true, StartedAt = timeProvider.GetUtcNow() };
        entries[workId] = work;
        await SaveAsync(entries).ConfigureAwait(false);
        referenceTrace?.Started(work.Fence);
        return work;
    }

    /// <inheritdoc/>
    public async Task<WorkReservation?[]> StartWorkflowBatchAsync(string workflowId, string[] workIds, WorkKind[] kinds, WorkReservation?[] existing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowId);
        ArgumentNullException.ThrowIfNull(workIds);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(existing);
        if (workIds.Length != kinds.Length || workIds.Length != existing.Length)
        {
            throw new ArgumentException("Workflow batch input arrays must have identical lengths.");
        }

        WorkReservation?[] results = new WorkReservation?[workIds.Length];
        if (workIds.Length == 0)
        {
            return results;
        }

        for (int i = 0; i < workIds.Length; i++)
        {
            if (existing[i] is { } provided && (provided.WorkId != workIds[i] || provided.WorkflowId != workflowId))
            {
                throw new InvalidOperationException("work-admission-handoff-mismatch");
            }
        }

        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        await ReconcileReleasesAsync(entries).ConfigureAwait(false);

        int running = 0, durable = 0, background = 0, pending = 0;
        foreach (WorkReservation entry in entries.Values)
        {
            if (entry.Running)
            {
                running++;
                if (entry.Kind != WorkKind.Interactive)
                {
                    durable++;
                    if (entry.Kind != WorkKind.Ingestion)
                    {
                        background++;
                    }
                }
            }
            else if (entry.Kind != WorkKind.Interactive && !entry.Releasing)
            {
                pending++;
            }
        }

        int maxDurable = options.Value.TenantRunning - options.Value.TenantInteractiveHeadroom;
        int maxBackground = maxDurable - options.Value.TenantIngestionHeadroom;

        HashSet<string> newlyStagedWorkIds = new(StringComparer.Ordinal);
        List<(int Index, WorkReservation Work, bool TryStart)> candidates = new(workIds.Length);
        Dictionary<string, int> firstIndexByWorkId = new(StringComparer.Ordinal);
        List<(int DuplicateIndex, int FirstIndex)> duplicateIndices = [];
        int simRunning = running, simDurable = durable, simBackground = background;
        int stagedQueuedOnly = 0;

        for (int i = 0; i < workIds.Length; i++)
        {
            string itemWorkId = workIds[i];
            WorkKind itemKind = kinds[i];
            if (itemKind == WorkKind.Interactive)
            {
                throw new InvalidOperationException("work-admission-handoff-mismatch");
            }

            if (!firstIndexByWorkId.TryAdd(itemWorkId, i))
            {
                int firstIndex = firstIndexByWorkId[itemWorkId];
                if (existing[i] is { } dupPrior && existing[firstIndex] is { } firstPrior && dupPrior.Fence != firstPrior.Fence)
                {
                    throw new InvalidOperationException("work-admission-ownership-lost");
                }

                duplicateIndices.Add((i, firstIndex));
                continue;
            }

            WorkReservation? work;
            if (existing[i] is { } prior)
            {
                if (!entries.TryGetValue(itemWorkId, out work) || work.Fence != prior.Fence || work.Releasing)
                {
                    throw new InvalidOperationException("work-admission-ownership-lost");
                }

                if (work.WorkId != itemWorkId || work.WorkflowId != workflowId)
                {
                    throw new InvalidOperationException("work-admission-handoff-mismatch");
                }
            }
            else if (entries.TryGetValue(itemWorkId, out work))
            {
                bool ingress = itemKind is WorkKind.Ingestion or WorkKind.Batch && work.Kind is WorkKind.Ingestion or WorkKind.Batch;
                if (work.Releasing || work.WorkflowId != workflowId || (work.Kind != itemKind && !ingress))
                {
                    results[i] = null;
                    continue;
                }
            }
            else
            {
                if (pending + stagedQueuedOnly >= options.Value.TenantPending)
                {
                    results[i] = null;
                    continue;
                }

                work = new(itemWorkId, Guid.NewGuid().ToString("N"), itemKind, workflowId, timeProvider.GetUtcNow());
                entries.Add(itemWorkId, work);
                _ = newlyStagedWorkIds.Add(itemWorkId);
            }

            if (work.Running)
            {
                results[i] = work;
                continue;
            }

            bool canStartLocally = simRunning < options.Value.TenantRunning
                && simDurable < maxDurable
                && (work.Kind == WorkKind.Ingestion || simBackground < maxBackground);
            if (canStartLocally)
            {
                simRunning++;
                simDurable++;
                if (work.Kind != WorkKind.Ingestion)
                {
                    simBackground++;
                }
            }
            else if (newlyStagedWorkIds.Contains(work.WorkId))
            {
                stagedQueuedOnly++;
            }

            candidates.Add((i, work, canStartLocally));
        }

        if (newlyStagedWorkIds.Count > 0)
        {
            await SaveAsync(entries).ConfigureAwait(false);
            entries = new(entries, StringComparer.Ordinal);
        }

        if (candidates.Count == 0)
        {
            foreach ((int duplicateIndex, int firstIndex) in duplicateIndices)
            {
                results[duplicateIndex] = results[firstIndex];
            }

            return results;
        }

        foreach ((_, WorkReservation work, _) in candidates)
        {
            referenceTrace?.Classify(work.Fence, work.Kind);
        }

        DeploymentDurableOffer[] deploymentOffers = [.. candidates.Select(static c =>
            new DeploymentDurableOffer(c.Work.Fence, c.Work.Kind == WorkKind.Ingestion, c.TryStart))];
        DeploymentDurableDecisions decisions = await Deployment.ReserveAndStartDurableBatchAsync(Id.GetId(), deploymentOffers)
            .ConfigureAwait(false);

        bool changed = false;
        List<string> startedFences = [];
        List<string> overflowRevocations = [];
        int liveRunning = running, liveDurable = durable, liveBackground = background, livePending = pending;

        foreach ((int index, WorkReservation candidate, _) in candidates)
        {
            bool isNew = newlyStagedWorkIds.Contains(candidate.WorkId);
            bool isReserved = decisions.Reserved is not null && decisions.Reserved.GetValueOrDefault(candidate.Fence);
            if (!isReserved)
            {
                if (isNew)
                {
                    referenceTrace?.Refused(candidate.Fence);
                    _ = entries.Remove(candidate.WorkId);
                    changed = true;
                }

                results[index] = null;
                continue;
            }

            bool deploymentGranted = decisions.Running is not null && decisions.Running.GetValueOrDefault(candidate.Fence);
            bool fitsLocalRunning = liveRunning < options.Value.TenantRunning
                && liveDurable < maxDurable
                && (candidate.Kind == WorkKind.Ingestion || liveBackground < maxBackground);
            if (deploymentGranted && fitsLocalRunning)
            {
                if (!isNew)
                {
                    livePending = Math.Max(0, livePending - 1);
                }

                liveRunning++;
                liveDurable++;
                if (candidate.Kind != WorkKind.Ingestion)
                {
                    liveBackground++;
                }

                WorkReservation startedWork = candidate with { Running = true, StartedAt = timeProvider.GetUtcNow() };
                entries[candidate.WorkId] = startedWork;
                results[index] = startedWork;
                startedFences.Add(startedWork.Fence);
                changed = true;
            }
            else if (isNew && livePending >= options.Value.TenantPending)
            {
                // Deployment did not start an earlier staged unit, so the tenant pending cap is full.
                overflowRevocations.Add(candidate.Fence);
                referenceTrace?.Refused(candidate.Fence);
                _ = entries.Remove(candidate.WorkId);
                results[index] = null;
                changed = true;
            }
            else
            {
                if (isNew)
                {
                    livePending++;
                }

                results[index] = candidate;
            }
        }

        if (overflowRevocations.Count > 0)
        {
            _ = await Deployment.ReleaseDurableBatchAsync(Id.GetId(), [.. overflowRevocations]).ConfigureAwait(false);
        }

        if (changed)
        {
            await SaveAsync(entries).ConfigureAwait(false);
            foreach (string fence in startedFences)
            {
                referenceTrace?.Started(fence);
            }
        }

        foreach ((int duplicateIndex, int firstIndex) in duplicateIndices)
        {
            results[duplicateIndex] = results[firstIndex];
        }

        return results;
    }

    /// <inheritdoc/>
    public async Task<bool> ConfirmIngestionDispatchAsync(string workId, string fence)
    {
        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        if (!entries.TryGetValue(workId, out WorkReservation? work) || work.Fence != fence || work.Releasing
            || work.DeploymentPending || work.Kind != WorkKind.Ingestion || work.WorkflowId != workId)
        {
            return false;
        }

        if (work.PendingClaim is not null || work.ExclusivePending)
        {
            entries[workId] = work with { PendingClaim = null, AdditionalClaims = null, ExclusivePending = false };
            await SaveAsync(entries).ConfigureAwait(false);
        }

        return true;
    }

    private static bool IsUnissued(WorkReservation item)
        => item.DeploymentPending && item.Kind == WorkKind.Ingestion && item.WorkflowId == item.WorkId
            && !item.Running && !item.Releasing && !item.ExclusivePending
            && item.PendingClaim is null && item.AdditionalClaims is null;

    /// <inheritdoc/>
    public async Task<bool> ReleaseUnissuedAsync(string workId, string fence)
    {
        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        return entries.TryGetValue(workId, out WorkReservation? work) && work.Fence == fence && IsUnissued(work)
            && await ReleaseOwnedAsync(entries, work).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> ReleaseUndispatchedAsync(string workId, string fence)
    {
        // Cancellation can reach the owner before the original RPC does.
        if (!string.IsNullOrEmpty(fence) && await ConsumePreparedAsync(workId, fence).ConfigureAwait(false)) { return false; }
        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        if (!entries.TryGetValue(workId, out WorkReservation? work) || work.Running || work.Releasing
            || string.IsNullOrEmpty(fence))
        {
            return false;
        }

        string? first = work.PendingClaim ?? (work.ExclusivePending ? work.Fence : null);
        if (first != fence && work.AdditionalClaims?.Contains(fence, StringComparer.Ordinal) != true)
        {
            return false;
        }

        if (work.AdditionalClaims is { Length: > 0 } claims)
        {
            string[] remaining = first == fence ? claims[1..] : [.. claims.Where(item => item != fence)];
            entries[workId] = work with
            {
                PendingClaim = first == fence ? claims[0] : first,
                AdditionalClaims = remaining.Length == 0 ? null : remaining,
            };
            await SaveAsync(entries).ConfigureAwait(false);
            return false;
        }

        return await ReleaseOwnedAsync(entries, work).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> ReleaseAsync(string workId, string fence)
    {
        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        if (!entries.TryGetValue(workId, out WorkReservation? work) || work.Fence != fence)
        {
            return false;
        }

        return await ReleaseOwnedAsync(entries, work).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool[]> ReleaseDurableBatchAsync(InteractiveWorkRelease[] releases)
    {
        ArgumentNullException.ThrowIfNull(releases);
        bool[] confirmations = new bool[releases.Length];
        if (releases.Length == 0)
        {
            return confirmations;
        }

        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        List<(int Index, WorkReservation Work)> owned = new(releases.Length);
        bool markedReleasing = false;

        for (int i = 0; i < releases.Length; i++)
        {
            InteractiveWorkRelease release = releases[i];
            if (release is null || string.IsNullOrEmpty(release.WorkId) || string.IsNullOrEmpty(release.Fence)
                || !entries.TryGetValue(release.WorkId, out WorkReservation? work)
                || work.Fence != release.Fence || work.Kind == WorkKind.Interactive)
            {
                continue;
            }

            if (!work.Releasing)
            {
                work = work with { Releasing = true };
                entries[work.WorkId] = work;
                markedReleasing = true;
            }

            owned.Add((i, work));
        }

        if (owned.Count == 0)
        {
            return confirmations;
        }

        if (markedReleasing)
        {
            await SaveAsync(entries).ConfigureAwait(false);
            entries = new(entries, StringComparer.Ordinal);
        }

        string[] distinctFences = [.. owned.Select(static item => item.Work.Fence).Distinct(StringComparer.Ordinal)];
        Dictionary<string, bool> deploymentReleased = await Deployment.ReleaseDurableBatchAsync(Id.GetId(), distinctFences)
            .ConfigureAwait(false);

        bool removedAny = false;
        foreach ((int index, WorkReservation work) in owned)
        {
            if (deploymentReleased is not null && deploymentReleased.GetValueOrDefault(work.Fence))
            {
                confirmations[index] = true;
                removedAny |= entries.Remove(work.WorkId);
            }
        }

        if (removedAny)
        {
            await SaveAsync(entries).ConfigureAwait(false);
        }

        return confirmations;
    }

    /// <inheritdoc/>
    public async Task<bool> AbandonInteractiveAsync(string workId, string fence)
    {
        Dictionary<string, WorkReservation> entries = await ReadAsync().ConfigureAwait(false);
        return entries.TryGetValue(workId, out WorkReservation? work) && work.WorkId == workId && work.Fence == fence
            && work.Kind == WorkKind.Interactive && work.WorkflowId is null && await ReleaseOwnedAsync(entries, work).ConfigureAwait(false);
    }

    private async Task<bool> ReleaseOwnedAsync(Dictionary<string, WorkReservation> entries, WorkReservation work)
    {
        if (!work.Releasing)
        {
            entries[work.WorkId] = work with { Releasing = true };
            await SaveAsync(entries).ConfigureAwait(false);
        }

        if (!await ReleaseDeploymentAsync(work).ConfigureAwait(false))
        {
            return false;
        }

        _ = entries.Remove(work.WorkId);
        await SaveAsync(entries).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool[]> ReleaseInteractiveAsync(InteractiveWorkRelease[] releases)
    {
        return (await ExchangeInteractiveAsync(releases, []).ConfigureAwait(false)).Released;
    }

    /// <inheritdoc/>
    public async Task<WorkReservation?> FindAsync(string workId)
        => (await ReadSnapshotAsync().ConfigureAwait(false)).GetValueOrDefault(workId);

    /// <inheritdoc/>
    public async Task<WorkReservation[]> GetOutstandingAsync() => [.. (await ReadSnapshotAsync().ConfigureAwait(false)).Values];

    private static HashSet<InteractiveWorkRelease> MarkInteractiveReleases(Dictionary<string, WorkReservation> entries,
        InteractiveWorkRelease[] releases, out bool changed)
    {
        HashSet<InteractiveWorkRelease> owned = [];
        changed = false;
        foreach (InteractiveWorkRelease release in releases)
        {
            if (release is null || string.IsNullOrEmpty(release.WorkId) || string.IsNullOrEmpty(release.Fence)
                || !entries.TryGetValue(release.WorkId, out WorkReservation? work)
                || work.WorkId != release.WorkId || work.Fence != release.Fence || work.Kind != WorkKind.Interactive || !work.Running || work.WorkflowId is not null)
            {
                continue;
            }

            _ = owned.Add(release);
            if (!work.Releasing)
            {
                entries[work.WorkId] = work with { Releasing = true };
                changed = true;
            }
        }

        return owned;
    }

    private Dictionary<string, DateTimeOffset> StageInteractiveOffers(Dictionary<string, WorkReservation> entries,
        InteractiveWorkReserve[] requests, int releasing, out HashSet<string> newIntents, out bool changed)
    {
        int remaining = options.Value.TenantRunning - entries.Values.Count(static work => work.Kind == WorkKind.Interactive || work.Running) + releasing;

        // Select one deployment decision per identity. An exact duplicate shares that
        // decision, but cannot extend another caller's local deadline.
        Dictionary<string, DateTimeOffset> deadlines = new(StringComparer.Ordinal);
        newIntents = new(StringComparer.Ordinal);
        foreach (InteractiveWorkReserve request in requests)
        {
            if (request is null || string.IsNullOrEmpty(request.WorkId) || string.IsNullOrEmpty(request.Fence))
            {
                continue;
            }

            if (entries.TryGetValue(request.WorkId, out WorkReservation? work))
            {
                if (work.WorkId != request.WorkId || work.Fence != request.Fence || work.Kind != WorkKind.Interactive
                    || work.WorkflowId is not null || work.Releasing)
                {
                    continue;
                }
            }
            else
            {
                if (request.Deadline <= timeProvider.GetUtcNow() || remaining <= 0
                    || entries.Values.Any(existing => existing.Fence == request.Fence))
                {
                    continue;
                }

                remaining--;
                entries.Add(request.WorkId, new(request.WorkId, request.Fence, WorkKind.Interactive, null, timeProvider.GetUtcNow()));
                newIntents.Add(request.WorkId);
            }

            if (request.Deadline > deadlines.GetValueOrDefault(request.WorkId))
            {
                deadlines[request.WorkId] = request.Deadline;
            }
        }

        // An abandon can reach the deployment before a delayed offer. Persist the
        // latest instant that offer can acquire a slot before crossing the boundary.
        changed = newIntents.Count > 0;
        foreach ((string workId, DateTimeOffset deadline) in deadlines)
        {
            WorkReservation work = entries[workId];
            if (work.InteractiveDeadline is null && deadline > timeProvider.GetUtcNow())
            {
                entries[workId] = work with { InteractiveDeadline = deadline };
                changed = true;
            }
        }

        return deadlines;
    }

    private async Task<DeploymentInteractiveDecisions> ExchangeDeploymentAsync(DeploymentInteractiveOffer[] releaseOffers,
        List<DeploymentInteractiveOffer> offers)
    {
        if (releaseOffers.Length > 0 && offers.Count > 0)
        {
            // Both intent sets are durable. An interrupted exchange leaves the exact
            // releases retryable and the caller abandons only the submitted reserve fences.
            return await Deployment.ExchangeInteractiveAsync(Id.GetId(), releaseOffers, [.. offers]).ConfigureAwait(false);
        }

        if (releaseOffers.Length > 0)
        {
            return new(await Deployment.ReleaseInteractiveBatchAsync(Id.GetId(), releaseOffers).ConfigureAwait(false), new(StringComparer.Ordinal));
        }

        if (offers.Count > 0)
        {
            try
            {
                return new(new(StringComparer.Ordinal), await Deployment.AcquireInteractiveBatchAsync(Id.GetId(), [.. offers]).ConfigureAwait(false));
            }
            catch (Exception)
            {
                // A lost batch reply can follow a committed grant for any submitted fence.
            }
        }

        return new(new(StringComparer.Ordinal), new(StringComparer.Ordinal));
    }

    private async Task<bool> ReleaseDeploymentAsync(WorkReservation work)
    {
        if (work.Kind != WorkKind.Interactive)
        {
            return await Deployment.ReleaseAsync(Id.GetId(), work.Fence).ConfigureAwait(false);
        }

        Dictionary<string, bool> confirmations = await Deployment.ReleaseInteractiveBatchAsync(Id.GetId(),
            [new(work.Fence, work.InteractiveDeadline.GetValueOrDefault())]).ConfigureAwait(false);
        return confirmations?.GetValueOrDefault(work.Fence) == true;
    }

    private async Task ReconcileReleasesAsync(Dictionary<string, WorkReservation> entries, InteractiveWorkRelease[]? submitted = null)
    {
        // A crash after the deployment release can make this partition disappear from the
        // deployment scan. Complete the tenant-owned half before it can consume local slots.
        foreach (WorkReservation releasing in entries.Values.Where(static item => item.Releasing).ToArray())
        {
            if (submitted?.Contains(new(releasing.WorkId, releasing.Fence)) == true)
            {
                continue;
            }

            if (await ReleaseDeploymentAsync(releasing).ConfigureAwait(false))
            {
                _ = entries.Remove(releasing.WorkId);
                await SaveAsync(entries).ConfigureAwait(false);
            }
        }
    }

    private async Task<IReadOnlyDictionary<string, WorkReservation>> ReadSnapshotAsync()
        => _cachedEntries ??= new(
            await StateManager.GetOrAddStateAsync(StateKey, new Dictionary<string, WorkReservation>(StringComparer.Ordinal)).ConfigureAwait(false),
            StringComparer.Ordinal);

    private async Task<Dictionary<string, WorkReservation>> ReadAsync()
        => new(await ReadSnapshotAsync().ConfigureAwait(false), StringComparer.Ordinal);

    private async Task SaveAsync(Dictionary<string, WorkReservation> entries)
    {
        Dictionary<string, WorkReservation> snapshot = new(entries, StringComparer.Ordinal);
        try
        {
            await StateManager.SetStateAsync(StateKey, snapshot).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            _cachedEntries = snapshot;
        }
        catch
        {
            _cachedEntries = null;
            throw;
        }
    }
}
