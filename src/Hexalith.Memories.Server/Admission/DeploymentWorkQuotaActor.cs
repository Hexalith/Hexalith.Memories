// <copyright file="DeploymentWorkQuotaActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Security.Cryptography;
using System.Text;

using Dapr.Actors.Runtime;

using Microsoft.Extensions.Options;

/// <summary>Owns the deployment limits independently of all tenant work records.</summary>
internal sealed class DeploymentWorkQuotaActor(
    ActorHost host,
    IOptions<WorkAdmissionOptions> options,
    TimeProvider timeProvider,
    WorkAdmissionReferenceTrace? referenceTrace = null)
    : Actor(host), IDeploymentWorkQuotaActor
{
    /// <summary>The single deployment quota actor identity under the Server application.</summary>
    internal const string Owner = "deployment";
    private const string StateKey = "capacity";
    private const string RotationKey = "rotation";
    private const string SequenceKey = "turn";
    private const string ReleasedInteractiveKey = "released-interactive";
    private Dictionary<string, DeploymentReservation>? _cachedEntries;
    private Dictionary<string, long>? _cachedTurns;
    private Dictionary<string, DateTimeOffset>? _cachedReleased;
    private long? _cachedSequence;

    /// <inheritdoc/>
    protected override Task OnDeactivateAsync()
    {
        InvalidateCache();
        return base.OnDeactivateAsync();
    }

    /// <inheritdoc/>
    public async Task<bool> ReserveAsync(string partition, string fence, bool interactive, bool priorityIngestion)
    {
        Dictionary<string, DeploymentReservation> entries = await ReadAsync().ConfigureAwait(false);
        if (entries.TryGetValue(fence, out DeploymentReservation? existing))
        {
            return existing.Partition == partition && existing.Interactive == interactive
                && existing.PriorityIngestion == priorityIngestion;
        }

        if (interactive
            ? entries.Values.Count(static entry => entry.Interactive) >= options.Value.DeploymentRunning
            : entries.Values.Count(static entry => !entry.Interactive && !entry.Running) >= options.Value.DeploymentPending)
        {
            return false;
        }

        entries.Add(fence, new(partition, interactive, priorityIngestion, EnqueuedAt: timeProvider.GetUtcNow()));
        Dictionary<string, long> turns = await ReadTurnsAsync().ConfigureAwait(false);
        Dictionary<string, long>? updatedTurns = null;
        long? updatedSequence = null;
        if (!turns.ContainsKey(partition))
        {
            long next = (await ReadSequenceAsync().ConfigureAwait(false)) + 1;
            turns[partition] = next;
            updatedTurns = turns;
            updatedSequence = next;
        }

        await CommitAsync(entries, updatedTurns, updatedSequence).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> TryAcquireInteractiveAsync(string partition, string fence)
    {
        Dictionary<string, bool> decisions = await AcquireInteractiveBatchAsync(partition,
            [new(fence, DateTimeOffset.MaxValue)]).ConfigureAwait(false);
        return decisions.GetValueOrDefault(fence);
    }

    /// <inheritdoc/>
    public async Task<Dictionary<string, bool>> AcquireInteractiveBatchAsync(string partition, DeploymentInteractiveOffer[] offers)
    {
        return (await ExchangeInteractiveAsync(partition, [], offers).ConfigureAwait(false)).Acquired;
    }

    /// <inheritdoc/>
    public async Task<bool> TryStartAsync(string partition, string fence)
    {
        Dictionary<string, DeploymentReservation> entries = await ReadAsync().ConfigureAwait(false);
        if (!entries.TryGetValue(fence, out DeploymentReservation? current) || current.Partition != partition)
        {
            return false;
        }

        if (current.Running)
        {
            return true;
        }

        bool wasReady = current.Ready;
        entries[fence] = current with { Ready = true };
        Dictionary<string, long> turns = await ReadTurnsAsync().ConfigureAwait(false);
        Dictionary<string, long>? updatedTurns = null;
        long? updatedSequence = null;
        string? selected = SelectEligible(entries, turns, options.Value);
        if (selected is not null)
        {
            long next = (await ReadSequenceAsync().ConfigureAwait(false)) + 1;
            Grant(entries, turns, selected, next);
            updatedTurns = turns;
            updatedSequence = next;
        }
        else if (wasReady)
        {
            return false;
        }

        if (current.Interactive && selected != fence)
        {
            // Synchronous work cannot remain a dispatch candidate after a refusal.
            entries[fence] = current;
            if (wasReady)
            {
                return false;
            }
        }

        await CommitAsync(entries, updatedTurns, updatedSequence).ConfigureAwait(false);
        return entries[fence].Running;
    }

    /// <inheritdoc/>
    public async Task<DeploymentDurableDecisions> ReserveAndStartDurableBatchAsync(string partition, DeploymentDurableOffer[] offers)
    {
        ArgumentNullException.ThrowIfNull(offers);
        Dictionary<string, DeploymentReservation> entries = await ReadAsync().ConfigureAwait(false);
        Dictionary<string, long> turns = await ReadTurnsAsync().ConfigureAwait(false);
        Dictionary<string, bool> reserved = new(StringComparer.Ordinal);
        Dictionary<string, bool> running = new(StringComparer.Ordinal);
        bool changed = false;
        bool turnsChanged = false;
        long? updatedSequence = null;
        int durablePending = entries.Values.Count(static entry => !entry.Interactive && !entry.Running);

        foreach (DeploymentDurableOffer offer in offers)
        {
            if (string.IsNullOrEmpty(offer?.Fence))
            {
                continue;
            }

            if (entries.TryGetValue(offer.Fence, out DeploymentReservation? existing))
            {
                if (existing.Partition != partition || existing.Interactive || existing.PriorityIngestion != offer.PriorityIngestion)
                {
                    reserved[offer.Fence] = false;
                    running[offer.Fence] = false;
                    continue;
                }

                reserved[offer.Fence] = true;
                if (!existing.Running && offer.TryStart && !existing.Ready)
                {
                    entries[offer.Fence] = existing with { Ready = true };
                    changed = true;
                }
            }
            else
            {
                if (durablePending >= options.Value.DeploymentPending)
                {
                    reserved[offer.Fence] = false;
                    running[offer.Fence] = false;
                    continue;
                }

                durablePending++;
                entries.Add(offer.Fence, new(
                    partition,
                    Interactive: false,
                    PriorityIngestion: offer.PriorityIngestion,
                    Ready: offer.TryStart,
                    Running: false,
                    EnqueuedAt: timeProvider.GetUtcNow()));
                reserved[offer.Fence] = true;
                changed = true;
                if (!turns.ContainsKey(partition))
                {
                    long next = (updatedSequence ?? await ReadSequenceAsync().ConfigureAwait(false)) + 1;
                    turns[partition] = next;
                    turnsChanged = true;
                    updatedSequence = next;
                }
            }
        }

        while (SelectEligible(entries, turns, options.Value) is { } selected)
        {
            long next = (updatedSequence ?? await ReadSequenceAsync().ConfigureAwait(false)) + 1;
            Grant(entries, turns, selected, next);
            turnsChanged = true;
            updatedSequence = next;
            changed = true;
        }

        if (changed)
        {
            await CommitAsync(entries, turnsChanged ? turns : null, updatedSequence).ConfigureAwait(false);
        }

        foreach ((string fence, bool isReserved) in reserved)
        {
            running[fence] = isReserved
                && entries.TryGetValue(fence, out DeploymentReservation? current)
                && current.Partition == partition
                && current.Running;
        }

        return new(reserved, running);
    }

    /// <inheritdoc/>
    public async Task<bool> ReleaseAsync(string partition, string fence)
    {
        Dictionary<string, DeploymentReservation> entries = await ReadAsync().ConfigureAwait(false);
        if (!entries.TryGetValue(fence, out DeploymentReservation? current))
        {
            return true;
        }

        if (current.Partition != partition)
        {
            return false;
        }

        Dictionary<string, long> turns = await ReadTurnsAsync().ConfigureAwait(false);
        (bool turnsChanged, long? updatedSequence) = await ReleaseAndPromoteAsync(entries, turns, fence, current, null).ConfigureAwait(false);
        await CommitAsync(entries, turnsChanged ? turns : null, updatedSequence).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<Dictionary<string, bool>> ReleaseDurableBatchAsync(string partition, string[] fences)
    {
        ArgumentNullException.ThrowIfNull(fences);
        Dictionary<string, DeploymentReservation> entries = await ReadAsync().ConfigureAwait(false);
        Dictionary<string, bool> confirmations = new(StringComparer.Ordinal);
        Dictionary<string, long>? turns = null;
        bool turnsChanged = false;
        bool changed = false;
        long? updatedSequence = null;

        foreach (string fence in fences)
        {
            if (string.IsNullOrEmpty(fence))
            {
                continue;
            }

            if (!entries.TryGetValue(fence, out DeploymentReservation? current))
            {
                confirmations[fence] = true;
                continue;
            }

            if (current.Partition != partition || current.Interactive)
            {
                confirmations[fence] = false;
                continue;
            }

            turns ??= await ReadTurnsAsync().ConfigureAwait(false);
            (bool turnModified, updatedSequence) = await ReleaseAndPromoteAsync(entries, turns, fence, current, updatedSequence).ConfigureAwait(false);
            turnsChanged |= turnModified;
            changed = true;
            confirmations[fence] = true;
        }

        if (changed)
        {
            await CommitAsync(entries, turnsChanged ? turns : null, updatedSequence).ConfigureAwait(false);
        }

        return confirmations;
    }

    /// <inheritdoc/>
    public async Task<Dictionary<string, bool>> ReleaseInteractiveBatchAsync(string partition, DeploymentInteractiveOffer[] releases)
    {
        return (await ExchangeInteractiveAsync(partition, releases, []).ConfigureAwait(false)).Released;
    }

    /// <inheritdoc/>
    public async Task<DeploymentInteractiveDecisions> ExchangeInteractiveAsync(
        string partition, DeploymentInteractiveOffer[] releases, DeploymentInteractiveOffer[] offers)
    {
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offers.Length, InteractiveWorkReserve.MaxBatchSize);
        ArgumentNullException.ThrowIfNull(releases);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(releases.Length, InteractiveWorkRelease.MaxBatchSize);

        Dictionary<string, DeploymentReservation> entries = await ReadAsync().ConfigureAwait(false);
        Dictionary<string, long>? turns = null;
        bool turnsChanged = false;
        long? updatedSequence = null;
        Dictionary<string, DateTimeOffset>? mutableReleased = releases.Length > 0
            ? await ReadReleasedInteractiveAsync().ConfigureAwait(false)
            : null;
        IReadOnlyDictionary<string, DateTimeOffset> releasedLookup = mutableReleased is not null
            ? mutableReleased
            : await ReadReleasedInteractiveSnapshotAsync().ConfigureAwait(false);
        Dictionary<string, bool> confirmations = new(StringComparer.Ordinal);
        bool changed = false;
        foreach (DeploymentInteractiveOffer release in releases)
        {
            if (string.IsNullOrEmpty(release?.Fence))
            {
                continue;
            }

            string fence = release.Fence;
            if (entries.TryGetValue(fence, out DeploymentReservation? current))
            {
                if (current.Partition != partition || !current.Interactive)
                {
                    confirmations[fence] = false;
                    continue;
                }

                turns ??= await ReadTurnsAsync().ConfigureAwait(false);
                (bool turnModified, updatedSequence) = await ReleaseAndPromoteAsync(entries, turns, fence, current, updatedSequence).ConfigureAwait(false);
                turnsChanged |= turnModified;
                changed = true;
            }

            // A release can overtake an acquire or a duplicate delivery. Until the
            // original offer expires, remember its revocation even if no slot was held.
            string key = ReleaseKey(partition, fence);
            if (mutableReleased is not null
                && release.Deadline > timeProvider.GetUtcNow()
                && release.Deadline > mutableReleased.GetValueOrDefault(key))
            {
                mutableReleased[key] = release.Deadline;
                changed = true;
            }

            confirmations[fence] = true;
        }

        Dictionary<string, bool> decisions = DecideInteractiveOffers(partition, offers, entries, releasedLookup, out bool grantedAny);
        if (changed || grantedAny)
        {
            await CommitAsync(entries, turnsChanged ? turns : null, updatedSequence, changed ? mutableReleased : null).ConfigureAwait(false);
        }

        return new(confirmations, decisions);
    }

    private Dictionary<string, bool> DecideInteractiveOffers(string partition, DeploymentInteractiveOffer[] offers,
        Dictionary<string, DeploymentReservation> entries, IReadOnlyDictionary<string, DateTimeOffset> released, out bool grantedAny)
    {
        Dictionary<string, bool> decisions = new(StringComparer.Ordinal);
        int deploymentRunning = 0;
        int partitionRunning = 0;
        foreach (DeploymentReservation work in entries.Values)
        {
            if (!work.Running)
            {
                continue;
            }

            deploymentRunning++;
            if (work.Partition == partition)
            {
                partitionRunning++;
            }
        }

        int slots = Math.Min(options.Value.DeploymentRunning - deploymentRunning,
            options.Value.TenantRunning - partitionRunning);
        grantedAny = false;
        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (DeploymentInteractiveOffer offer in offers)
        {
            if (string.IsNullOrEmpty(offer?.Fence))
            {
                continue;
            }

            if (entries.TryGetValue(offer.Fence, out DeploymentReservation? existing))
            {
                decisions[offer.Fence] = existing.Partition == partition && existing.Interactive && existing.Running;
                continue;
            }

            bool isRevoked = released.TryGetValue(ReleaseKey(partition, offer.Fence), out DateTimeOffset revokedUntil) && revokedUntil > now;
            bool grant = slots > 0 && offer.Deadline > now && !isRevoked;
            decisions[offer.Fence] = grant;
            if (grant)
            {
                slots--;
                entries.Add(offer.Fence, new(partition, Interactive: true, Running: true, EnqueuedAt: now));
                referenceTrace?.InteractiveGranted(offer.Fence);
                grantedAny = true;
            }
        }

        return decisions;
    }

    private static string ReleaseKey(string partition, string fence)
    {
        Span<byte> digest = stackalloc byte[32];
        byte[] material = Encoding.UTF8.GetBytes(string.Concat(partition.Length, ":", partition, fence));
        _ = SHA256.HashData(material, digest);
        return Convert.ToBase64String(digest[..16]);
    }

    private async Task<IReadOnlyDictionary<string, DateTimeOffset>> ReadReleasedInteractiveSnapshotAsync()
        => _cachedReleased ??= new(
            await StateManager.GetOrAddStateAsync(ReleasedInteractiveKey, new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal))
                .ConfigureAwait(false),
            StringComparer.Ordinal);

    private async Task<Dictionary<string, DateTimeOffset>> ReadReleasedInteractiveAsync()
    {
        IReadOnlyDictionary<string, DateTimeOffset> cached = await ReadReleasedInteractiveSnapshotAsync().ConfigureAwait(false);
        DateTimeOffset now = timeProvider.GetUtcNow();
        Dictionary<string, DateTimeOffset> active = new(cached.Count, StringComparer.Ordinal);
        foreach ((string key, DateTimeOffset expiry) in cached)
        {
            if (expiry > now)
            {
                active.Add(key, expiry);
            }
        }

        return active;
    }

    private async Task<(bool TurnsChanged, long? Sequence)> ReleaseAndPromoteAsync(
        Dictionary<string, DeploymentReservation> entries,
        Dictionary<string, long> turns,
        string fence,
        DeploymentReservation current,
        long? sequence)
    {
        entries.Remove(fence);
        bool turnsChanged = !HasPartitionEntries(entries, current.Partition) && turns.Remove(current.Partition);
        if (current.Running && SelectEligible(entries, turns, options.Value) is { } next)
        {
            long nextTurn = (sequence ?? await ReadSequenceAsync().ConfigureAwait(false)) + 1;
            Grant(entries, turns, next, nextTurn);
            turnsChanged = true;
            sequence = nextTurn;
        }

        return (turnsChanged, sequence);
    }

    private static bool HasPartitionEntries(Dictionary<string, DeploymentReservation> entries, string partition)
    {
        foreach (DeploymentReservation entry in entries.Values)
        {
            if (entry.Partition == partition)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public async Task<string[]> GetPartitionsAsync()
        => [.. (await ReadSnapshotAsync().ConfigureAwait(false)).Values.Select(static entry => entry.Partition).Distinct(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public async Task<string[]> GetReconcilablePartitionsAsync()
    {
        DateTimeOffset staleInteractiveCutoff = timeProvider.GetUtcNow() - TimeSpan.FromSeconds(5);
        return [.. (await ReadSnapshotAsync().ConfigureAwait(false)).Values
            .Where(entry => !entry.Interactive || entry.EnqueuedAt <= staleInteractiveCutoff)
            .Select(static entry => entry.Partition)
            .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Chooses the earliest eligible offer from the least recently served partition.</summary>
    internal static string? SelectEligible(
        Dictionary<string, DeploymentReservation> entries,
        Dictionary<string, long> turns,
        WorkAdmissionOptions limits)
    {
        int running = 0, durable = 0, background = 0, readyPending = 0;
        foreach (DeploymentReservation entry in entries.Values)
        {
            if (!entry.Running)
            {
                if (entry.Ready)
                {
                    readyPending++;
                }

                continue;
            }

            running++;
            if (!entry.Interactive)
            {
                durable++;
                if (!entry.PriorityIngestion)
                {
                    background++;
                }
            }
        }

        if (readyPending == 0 || running >= limits.DeploymentRunning)
        {
            return null;
        }

        Dictionary<string, (int All, int Durable, int Background)> byPartition = new(StringComparer.Ordinal);
        foreach (DeploymentReservation entry in entries.Values)
        {
            if (!entry.Running)
            {
                continue;
            }

            (int all, int durableCount, int backgroundCount) = byPartition.GetValueOrDefault(entry.Partition);
            bool isDurable = !entry.Interactive;
            bool isBackground = isDurable && !entry.PriorityIngestion;
            byPartition[entry.Partition] = (all + 1, durableCount + (isDurable ? 1 : 0), backgroundCount + (isBackground ? 1 : 0));
        }

        int maxDurable = limits.DeploymentRunning - limits.DeploymentInteractiveHeadroom;
        int maxTenantDurable = limits.TenantRunning - limits.TenantInteractiveHeadroom;
        int maxBackground = maxDurable - limits.DeploymentIngestionHeadroom;
        int maxTenantBackground = maxTenantDurable - limits.TenantIngestionHeadroom;

        string? bestKey = null;
        DeploymentReservation? bestValue = null;
        long bestTurn = 0;
        foreach ((string key, DeploymentReservation value) in entries)
        {
            if (value.Running || !value.Ready)
            {
                continue;
            }

            (int tenantAll, int tenantDurable, int tenantBackground) = byPartition.GetValueOrDefault(value.Partition);
            bool eligible = tenantAll < limits.TenantRunning
                && (value.Interactive || (durable < maxDurable && tenantDurable < maxTenantDurable
                    && (value.PriorityIngestion || (background < maxBackground && tenantBackground < maxTenantBackground))));
            if (!eligible)
            {
                continue;
            }

            long candidateTurn = turns.GetValueOrDefault(value.Partition);
            if (bestKey is null || IsHigherPriority(key, value, candidateTurn, bestKey, bestValue!, bestTurn))
            {
                bestKey = key;
                bestValue = value;
                bestTurn = candidateTurn;
            }
        }

        return bestKey;
    }

    private static bool IsHigherPriority(
        string candidateKey,
        DeploymentReservation candidate,
        long candidateTurn,
        string bestKey,
        DeploymentReservation best,
        long bestTurn)
    {
        if (candidate.Interactive != best.Interactive)
        {
            return candidate.Interactive;
        }

        if (candidateTurn != bestTurn)
        {
            return candidateTurn < bestTurn;
        }

        if (candidate.EnqueuedAt != best.EnqueuedAt)
        {
            return candidate.EnqueuedAt < best.EnqueuedAt;
        }

        return StringComparer.Ordinal.Compare(candidateKey, bestKey) < 0;
    }

    /// <inheritdoc/>
    public async Task BeginReferenceTraceAsync()
    {
        if (referenceTrace is null)
        {
            throw new InvalidOperationException("The disposable reference trace is unavailable.");
        }

        referenceTrace.Begin(await ReadAsync().ConfigureAwait(false));
    }

    /// <inheritdoc/>
    public Task<WorkAdmissionReferenceMeasurement[]> FinishReferenceTraceAsync()
        => Task.FromResult(referenceTrace?.Finish() ?? throw new InvalidOperationException("The disposable reference trace is unavailable."));

    /// <summary>Finds pending work with current capacity, independent of dispatch readiness and rotation.</summary>
    internal static IEnumerable<KeyValuePair<string, DeploymentReservation>> FindWithinCapacity(
        Dictionary<string, DeploymentReservation> entries,
        WorkAdmissionOptions limits)
    {
        int running = 0, durable = 0, background = 0, pending = 0;
        foreach (DeploymentReservation entry in entries.Values)
        {
            if (!entry.Running)
            {
                pending++;
                continue;
            }

            bool isDurable = !entry.Interactive;
            bool isBackground = isDurable && !entry.PriorityIngestion;
            running++;
            durable += isDurable ? 1 : 0;
            background += isBackground ? 1 : 0;
        }

        if (pending == 0 || running >= limits.DeploymentRunning)
        {
            return [];
        }

        Dictionary<string, (int All, int Durable, int Background)> byPartition = new(StringComparer.Ordinal);
        foreach (DeploymentReservation entry in entries.Values)
        {
            if (!entry.Running)
            {
                continue;
            }

            (int all, int durableCount, int backgroundCount) = byPartition.GetValueOrDefault(entry.Partition);
            bool isDurable = !entry.Interactive;
            bool isBackground = isDurable && !entry.PriorityIngestion;
            byPartition[entry.Partition] = (all + 1, durableCount + (isDurable ? 1 : 0), backgroundCount + (isBackground ? 1 : 0));
        }

        return entries.Where(entry =>
            {
                DeploymentReservation value = entry.Value;
                (int tenantAll, int tenantDurable, int tenantBackground) = byPartition.GetValueOrDefault(value.Partition);
                int maxDurable = limits.DeploymentRunning - limits.DeploymentInteractiveHeadroom;
                int maxTenantDurable = limits.TenantRunning - limits.TenantInteractiveHeadroom;
                return !value.Running && tenantAll < limits.TenantRunning
                    && (value.Interactive || (durable < maxDurable && tenantDurable < maxTenantDurable
                        && (value.PriorityIngestion || (background < maxDurable - limits.DeploymentIngestionHeadroom
                            && tenantBackground < maxTenantDurable - limits.TenantIngestionHeadroom))));
            });
    }

    private void InvalidateCache()
    {
        _cachedEntries = null;
        _cachedTurns = null;
        _cachedReleased = null;
        _cachedSequence = null;
    }

    private async Task CommitAsync(
        Dictionary<string, DeploymentReservation> entries,
        Dictionary<string, long>? turns = null,
        long? sequence = null,
        Dictionary<string, DateTimeOffset>? released = null)
    {
        Dictionary<string, DeploymentReservation> entriesSnapshot = new(entries, StringComparer.Ordinal);
        Dictionary<string, long>? turnsSnapshot = turns is null ? null : new(turns, StringComparer.Ordinal);
        Dictionary<string, DateTimeOffset>? releasedSnapshot = released is null ? null : new(released, StringComparer.Ordinal);
        try
        {
            if (sequence.HasValue)
            {
                await StateManager.SetStateAsync(SequenceKey, sequence.Value).ConfigureAwait(false);
            }

            if (turnsSnapshot is not null)
            {
                await StateManager.SetStateAsync(RotationKey, turnsSnapshot).ConfigureAwait(false);
            }

            if (releasedSnapshot is not null)
            {
                await StateManager.SetStateAsync(ReleasedInteractiveKey, releasedSnapshot).ConfigureAwait(false);
            }

            await StateManager.SetStateAsync(StateKey, entriesSnapshot).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);

            _cachedEntries = entriesSnapshot;
            if (turnsSnapshot is not null)
            {
                _cachedTurns = turnsSnapshot;
            }

            if (sequence.HasValue)
            {
                _cachedSequence = sequence.Value;
            }

            if (releasedSnapshot is not null)
            {
                _cachedReleased = releasedSnapshot;
            }
        }
        catch
        {
            InvalidateCache();
            throw;
        }

        referenceTrace?.Observe(entriesSnapshot, options.Value);
    }

    private static void Grant(Dictionary<string, DeploymentReservation> entries, Dictionary<string, long> turns, string fence, long nextTurn)
    {
        DeploymentReservation selected = entries[fence];
        entries[fence] = selected with { Running = true };
        turns[selected.Partition] = nextTurn;
    }

    private async Task<long> ReadSequenceAsync()
        => _cachedSequence ??= await StateManager.GetOrAddStateAsync(SequenceKey, 0L).ConfigureAwait(false);

    private async Task<Dictionary<string, long>> ReadTurnsAsync()
    {
        _cachedTurns ??= new(
            await StateManager.GetOrAddStateAsync(RotationKey, new Dictionary<string, long>(StringComparer.Ordinal)).ConfigureAwait(false),
            StringComparer.Ordinal);
        return new(_cachedTurns, StringComparer.Ordinal);
    }

    private async Task<IReadOnlyDictionary<string, DeploymentReservation>> ReadSnapshotAsync()
        => _cachedEntries ??= new(
            await StateManager.GetOrAddStateAsync(StateKey, new Dictionary<string, DeploymentReservation>(StringComparer.Ordinal)).ConfigureAwait(false),
            StringComparer.Ordinal);

    private async Task<Dictionary<string, DeploymentReservation>> ReadAsync()
        => new(await ReadSnapshotAsync().ConfigureAwait(false), StringComparer.Ordinal);
}
