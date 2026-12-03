// <copyright file="DaprObservedEventTypeStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Dapr;
using Dapr.Client;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>Story 9.3 — Dapr-state-store implementation of <see cref="IObservedEventTypeStore"/>
/// (spec-infrastructure-dependency-abstraction — F6, Decision D30, ADR-IDA-001; review D1 redesign).
/// Per-aggregate observation dictionaries have membership markers for discovery recovery.
/// An uncapped written-aggregates index preserves deletion coverage for cap-rejected types.
/// Window filtering is in-memory; written-index CAS exhaustion fails loudly to protect purge enumerability.</summary>
internal sealed class DaprObservedEventTypeStore : IRoutedObservedEventTypeStore
{
    /// <summary>TTL applied on every write — 2x the widest supported observation window (48h = 2×24h).</summary>
    internal static readonly TimeSpan KeyTtl = TimeSpan.FromHours(48);

    /// <summary>Cap on the per-tenant discovery-index cardinality (Delta #10).</summary>
    internal const long AggregatesIndexCardinalityCap = 1024;

    /// <summary>Maximum distinct active prefixes retained within one event-type observation.</summary>
    internal const int SourcePrefixCardinalityCap = 256;

    /// <summary>Bounded retry budget for ETag optimistic-concurrency conflicts.</summary>
    private const int MaxConcurrencyRetries = 8;

    private const int MembershipReadBatchSize = 128;

    private const string MembershipValue = "1";

    /// <summary>Synthetic tenant id mirrored from <c>MemoriesMeter.RejectedTenantTag</c>.</summary>
    private const string RejectedTenantTag = "__rejected__";

    private static readonly StateOptions FirstWriteOptions = new() { Concurrency = ConcurrencyMode.FirstWrite };

    private readonly DaprClient _daprClient;
    private readonly string _stateStoreName;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DaprObservedEventTypeStore> _logger;

    public DaprObservedEventTypeStore(
        DaprClient daprClient,
        IOptions<EventStoreStateStoreOptions> options,
        TimeProvider timeProvider,
        ILogger<DaprObservedEventTypeStore> logger)
    {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        _daprClient = daprClient;
        _stateStoreName = options.Value.StateStoreName;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task RecordObservationAsync(
        string tenantId,
        string aggregateType,
        string eventType,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
        => RecordObservationCoreAsync(tenantId, aggregateType, eventType, observedAt, null, cancellationToken);

    /// <inheritdoc/>
    public Task RecordRoutedObservationAsync(
        string tenantId,
        string aggregateType,
        string eventType,
        DateTimeOffset observedAt,
        string matchedSourcePrefix,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(matchedSourcePrefix);
        return RecordObservationCoreAsync(tenantId, aggregateType, eventType, observedAt, matchedSourcePrefix, cancellationToken);
    }

    private async Task RecordObservationCoreAsync(
        string tenantId,
        string aggregateType,
        string eventType,
        DateTimeOffset observedAt,
        string? matchedSourcePrefix,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateType);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        if (string.Equals(tenantId, RejectedTenantTag, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Tenant id '{RejectedTenantTag}' is reserved and cannot be used as an observation-store key prefix.",
                nameof(tenantId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (!ObservationMinuteBuckets.IsRecordable(observedAt, now))
        {
            EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, "ObservationOutsideTimeRange");
            return;
        }

        try
        {
            bool? observationsSaved = await UpdateObservationsAsync(
                    tenantId, aggregateType, eventType, observedAt, matchedSourcePrefix, cancellationToken)
                .ConfigureAwait(false);
            if (observationsSaved != true)
            {
                EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId,
                    observationsSaved is null ? "ObservationOutsideTimeRange" : "CasExhausted");
                return;
            }

            // Uncapped written index always records the aggregate so tenant deletion can find
            // cap-rejected observation keys the discovery index does not list (review D3).
            await EnsureWrittenIndexedAsync(tenantId, aggregateType, cancellationToken).ConfigureAwait(false);

            (bool rejectedAtCap, long preCardinality, bool discoveryRecorded) =
                await UpdateDiscoveryIndexAsync(tenantId, aggregateType, cancellationToken).ConfigureAwait(false);

            if (!discoveryRecorded)
            {
                // Discovery CAS exhausted — do not claim the observation was fully recorded (patch #5).
                return;
            }

            if (rejectedAtCap)
            {
                EventStoreIntegrationLog.ObservationAggregatesSetCardinalityWarning(_logger, tenantId, preCardinality);
            }

            EventStoreIntegrationLog.ObservedEventTypeRecorded(_logger, tenantId, aggregateType, eventType);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Sidecar-shutdown race: treat as fail-open on the ingestion hot path (review P2).
            EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, nameof(OperationCanceledException));
        }
        catch (Dapr.DaprException ex)
        {
            EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, ex.GetType().Name);
        }
        catch (TimeoutException ex)
        {
            EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, ex.GetType().Name);
        }
        catch (System.Text.Json.JsonException ex)
        {
            EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, ex.GetType().Name);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            // Corrupt/out-of-range unix-ms conversion must stay on the fail-open surface (review patch #17).
            EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, ex.GetType().Name);
        }
        catch (InvalidOperationException ex) when (ex.Data["WrittenIndexCasExhausted"] is not true)
        {
            // Schema-drift / unexpected serialized shape from GetStateAndETagAsync (not written-index fail-loud).
            EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, ex.GetType().Name);
        }
    }

    public async Task<IReadOnlyList<ObservedEventType>> GetObservedTypesAsync(
        string tenantId,
        string aggregateType,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateType);
        cancellationToken.ThrowIfCancellationRequested();

        Dictionary<string, ObservationCounter>? observations = await ReadObservationsAsync(tenantId, aggregateType, cancellationToken)
            .ConfigureAwait(false);
        return ToTenantObservations(aggregateType, observations, window, _timeProvider.GetUtcNow());
    }

    private static IReadOnlyList<ObservedEventType> ToTenantObservations(
        string aggregateType,
        Dictionary<string, ObservationCounter>? observations,
        TimeSpan window,
        DateTimeOffset now)
    {
        if (observations is null || observations.Count == 0)
        {
            return Array.Empty<ObservedEventType>();
        }

        long minUnixMs = (now - window).ToUnixTimeMilliseconds();
        long nowUnixMs = now.ToUnixTimeMilliseconds();
        List<ObservedEventType> results = [];
        foreach (KeyValuePair<string, ObservationCounter> kvp in observations
            .Where(kvp => kvp.Value.LastSeenAtUnixMs >= minUnixMs && kvp.Value.LastSeenAtUnixMs <= nowUnixMs)
            .OrderByDescending(kvp => kvp.Value.LastSeenAtUnixMs))
        {
            try
            {
                results.Add(new ObservedEventType(
                    aggregateType,
                    kvp.Key,
                    CountTenantWindow(kvp.Value, window, now, nowUnixMs),
                    DateTimeOffset.FromUnixTimeMilliseconds(kvp.Value.LastSeenAtUnixMs)));
            }
            catch (ArgumentOutOfRangeException)
            {
                // Skip corrupt LastSeenAtUnixMs rather than failing the read path.
            }
        }

        return results;
    }

    private static long CountTenantWindow(ObservationCounter counter, TimeSpan window, DateTimeOffset now, long nowUnixMs)
    {
        long count = CountPart(counter.Unattributed);
        if (counter.SourcePrefixes is not null)
        {
            foreach (SourcePrefixObservationCounter prefixCounter in counter.SourcePrefixes.Values)
            {
                count = ObservationMinuteBuckets.AddSaturating(
                    count, CountPart(prefixCounter));
            }
        }

        return count;

        long CountPart(SourcePrefixObservationCounter? part)
            => part is not null && part.LastSeenAtUnixMs <= nowUnixMs
                ? ObservationMinuteBuckets.CountInWindow(part.MinuteBuckets, window, now)
                : 0;
    }

    /// <inheritdoc/>
    public async Task<RoutedObservationSnapshot> GetRoutedObservationSnapshotAsync(
        string tenantId,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        cancellationToken.ThrowIfCancellationRequested();

        List<string>? aggregateTypes = await _daprClient
            .GetStateAsync<List<string>?>(_stateStoreName, GetDiscoveryIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        List<string>? writtenAggregates = await _daprClient
            .GetStateAsync<List<string>?>(_stateStoreName, GetWrittenIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        HashSet<string> discovered = new(aggregateTypes ?? [], StringComparer.Ordinal);
        bool isDiscoveryComplete = writtenAggregates is null
            ? discovered.Count == 0
            : writtenAggregates.All(discovered.Contains);
        List<ObservedEventType> tenantObservations = [];
        List<RoutedObservedEventType> routedObservations = [];
        foreach (string aggregateType in aggregateTypes ?? [])
        {
            Dictionary<string, ObservationCounter>? observations = await ReadObservationsAsync(tenantId, aggregateType, cancellationToken)
                .ConfigureAwait(false);
            // Sample after the awaited read so a write completed during that read is not treated as future.
            DateTimeOffset now = _timeProvider.GetUtcNow();
            long minUnixMs = (now - window).ToUnixTimeMilliseconds();
            long nowUnixMs = now.ToUnixTimeMilliseconds();
            IReadOnlyList<ObservedEventType> tenantRows = ToTenantObservations(aggregateType, observations, window, now);
            tenantObservations.AddRange(tenantRows);
            foreach (ObservedEventType tenantRow in tenantRows)
            {
                ObservationCounter counter = observations![tenantRow.EventType];
                if (counter.SourcePrefixes is null && counter.Unattributed is null && counter.LegacyUnattributed is null)
                {
                    // Legacy or mixed-version writers never proved attribution for this counter.
                    routedObservations.Add(new(tenantRow, MatchedSourcePrefix: null) { IsLegacyUnattributed = true });
                    continue;
                }

                if (counter.SourcePrefixes is not null)
                {
                    foreach ((string prefix, SourcePrefixObservationCounter prefixCounter) in counter.SourcePrefixes)
                    {
                        AddRoutedObservation(prefixCounter, prefix);
                    }
                }

                if (counter.Unattributed is { } unattributed)
                {
                    AddRoutedObservation(unattributed, prefix: null);
                }

                if (counter.LegacyUnattributed is { } legacy)
                {
                    AddRoutedObservation(legacy, prefix: null, legacy: true);
                }

                void AddRoutedObservation(SourcePrefixObservationCounter part, string? prefix, bool legacy = false)
                {
                    if (part.LastSeenAtUnixMs < minUnixMs || part.LastSeenAtUnixMs > nowUnixMs)
                    {
                        return;
                    }

                    try
                    {
                        long count = legacy ? 0 : ObservationMinuteBuckets.CountInWindow(part.MinuteBuckets, window, now);
                        routedObservations.Add(new(new(aggregateType, tenantRow.EventType, count,
                            DateTimeOffset.FromUnixTimeMilliseconds(part.LastSeenAtUnixMs)), prefix) { IsLegacyUnattributed = legacy });
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        // Apply the same corrupt-timestamp tolerance as the tenant-wide reader.
                    }
                }
            }
        }

        return new(tenantObservations, routedObservations) { IsDiscoveryComplete = isDiscoveryComplete };
    }

    private Task<Dictionary<string, ObservationCounter>?> ReadObservationsAsync(
        string tenantId,
        string aggregateType,
        CancellationToken cancellationToken)
        => _daprClient.GetStateAsync<Dictionary<string, ObservationCounter>?>(
            _stateStoreName, GetObservationsKey(tenantId, aggregateType), cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<ObservedEventType>> GetAllObservedTypesAsync(
        string tenantId,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        cancellationToken.ThrowIfCancellationRequested();

        List<string>? aggregateTypes = await _daprClient
            .GetStateAsync<List<string>?>(_stateStoreName, GetDiscoveryIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (aggregateTypes is null || aggregateTypes.Count == 0)
        {
            return Array.Empty<ObservedEventType>();
        }

        List<ObservedEventType> aggregated = [];
        foreach (string aggregateType in aggregateTypes)
        {
            Dictionary<string, ObservationCounter>? observations = await ReadObservationsAsync(tenantId, aggregateType, cancellationToken)
                .ConfigureAwait(false);
            aggregated.AddRange(ToTenantObservations(aggregateType, observations, window, _timeProvider.GetUtcNow()));
        }

        return aggregated;
    }

    public async Task DeleteAllTenantDataAsync(string tenantId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        cancellationToken.ThrowIfCancellationRequested();

        HashSet<string> aggregateTypes = new(StringComparer.Ordinal);

        List<string>? written = await _daprClient
            .GetStateAsync<List<string>?>(_stateStoreName, GetWrittenIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (written is not null)
        {
            foreach (string aggregateType in written)
            {
                _ = aggregateTypes.Add(aggregateType);
            }
        }

        List<string>? discovery = await _daprClient
            .GetStateAsync<List<string>?>(_stateStoreName, GetDiscoveryIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (discovery is not null)
        {
            foreach (string aggregateType in discovery)
            {
                _ = aggregateTypes.Add(aggregateType);
            }
        }

        foreach (string aggregateType in aggregateTypes)
        {
            await _daprClient
                .DeleteStateAsync(_stateStoreName, GetObservationsKey(tenantId, aggregateType), cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            await _daprClient
                .DeleteStateAsync(_stateStoreName, GetMembershipKey(tenantId, aggregateType), cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        await _daprClient.DeleteStateAsync(_stateStoreName, GetDiscoveryIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await _daprClient.DeleteStateAsync(_stateStoreName, GetWrittenIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private static string GetDiscoveryIndexKey(string tenantId) =>
        $"{tenantId}:eventstore:observed-aggregates";

    private static string GetWrittenIndexKey(string tenantId) =>
        $"{tenantId}:eventstore:observed-written-aggregates";

    private static string GetMembershipKey(string tenantId, string aggregateType) =>
        $"{tenantId}:eventstore:observed-agg-member:{aggregateType}";

    private static string GetObservationsKey(string tenantId, string aggregateType) =>
        $"{tenantId}:eventstore:observed:{aggregateType}";

    private static IReadOnlyDictionary<string, string> TtlMetadata()
        => new Dictionary<string, string>
        {
            ["ttlInSeconds"] = ((long)KeyTtl.TotalSeconds).ToString(CultureInfo.InvariantCulture),
        };

    private static async Task DelayBackoffAsync(int attempt, CancellationToken cancellationToken)
    {
        int delayMs = Random.Shared.Next(1, 1 << Math.Min(attempt + 1, 4));
        await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool?> UpdateObservationsAsync(
        string tenantId,
        string aggregateType,
        string eventType,
        DateTimeOffset observedAt,
        string? matchedSourcePrefix,
        CancellationToken cancellationToken)
    {
        string key = GetObservationsKey(tenantId, aggregateType);

        for (int attempt = 0; attempt < MaxConcurrencyRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (Dictionary<string, ObservationCounter>? observations, string etag) = await _daprClient
                .GetStateAndETagAsync<Dictionary<string, ObservationCounter>?>(_stateStoreName, key, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            // A newer writer may have committed between attempts. Anchor the merge to the state actually read.
            DateTimeOffset now = _timeProvider.GetUtcNow();
            if (!ObservationMinuteBuckets.IsRecordable(observedAt, now))
            {
                return null;
            }

            observations ??= new(StringComparer.Ordinal);

            TrimPrefixHistory(observations, (now - KeyTtl).ToUnixTimeMilliseconds());
            observations[eventType] = UpdateCounter(observations.GetValueOrDefault(eventType), matchedSourcePrefix, observedAt, now);

            StateOptions? concurrency = string.IsNullOrEmpty(etag) ? FirstWriteOptions : null;
            try
            {
                if (await _daprClient
                    .TrySaveStateAsync(_stateStoreName, key, observations, etag, concurrency, TtlMetadata(), cancellationToken)
                    .ConfigureAwait(false))
                {
                    return true;
                }
            }
            catch (DaprException) when (concurrency is not null)
            {
                // FirstWrite conflict surfaced as an exception by the Redis state component.
            }

            await DelayBackoffAsync(attempt, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private static void TrimPrefixHistory(Dictionary<string, ObservationCounter> observations, long trimBeforeMs)
    {
        foreach (string eventType in observations.Where(entry => entry.Value.SourcePrefixes?.Values
            .Any(part => part.LastSeenAtUnixMs < trimBeforeMs) == true).Select(entry => entry.Key).ToArray())
        {
            ObservationCounter counter = observations[eventType];
            // A hot type renews the whole key's TTL. Keep an empty breakdown on quiet, modern types
            // so that removing the last aged route cannot reclassify their totals as legacy data.
            observations[eventType] = counter with
            {
                SourcePrefixes = counter.SourcePrefixes!
                    .Where(part => part.Value.LastSeenAtUnixMs >= trimBeforeMs)
                    .ToDictionary(part => part.Key, part => part.Value, StringComparer.Ordinal),
            };
        }
    }

    private static ObservationCounter UpdateCounter(
        ObservationCounter? existing,
        string? matchedSourcePrefix,
        DateTimeOffset observedAt,
        DateTimeOffset now)
    {
        Dictionary<string, SourcePrefixObservationCounter>? prefixes = null;
        if (existing?.SourcePrefixes is { } storedPrefixes)
        {
            prefixes = new Dictionary<string, SourcePrefixObservationCounter>(StringComparer.OrdinalIgnoreCase);
            foreach ((string prefix, SourcePrefixObservationCounter part) in storedPrefixes)
            {
                prefixes[prefix] = part;
            }
        }

        SourcePrefixObservationCounter? unattributed = existing?.Unattributed;
        SourcePrefixObservationCounter? legacyUnattributed = existing?.LegacyUnattributed;
        if (existing is { SourcePrefixes: null, Unattributed: null, LegacyUnattributed: null })
        {
            legacyUnattributed = new(existing.Count, existing.LastSeenAtUnixMs);
        }

        if (matchedSourcePrefix is not null)
        {
            prefixes ??= new Dictionary<string, SourcePrefixObservationCounter>(StringComparer.OrdinalIgnoreCase);
            SourcePrefixObservationCounter? previous = prefixes.GetValueOrDefault(matchedSourcePrefix);
            if (previous is not null || prefixes.Count < SourcePrefixCardinalityCap)
            {
                prefixes[matchedSourcePrefix] = SourcePrefixObservationCounter.Increment(previous, observedAt, now);
            }
            else
            {
                // Preserve both the tenant total and the fact attribution is incomplete at capacity.
                unattributed = SourcePrefixObservationCounter.Increment(unattributed, observedAt, now);
            }
        }
        else
        {
            unattributed = SourcePrefixObservationCounter.Increment(unattributed, observedAt, now);
        }

        return new ObservationCounter(
            ObservationMinuteBuckets.AddSaturating(Math.Max(0, existing?.Count ?? 0), 1),
            ObservationMinuteBuckets.GetLastSeen(existing?.LastSeenAtUnixMs, observedAt, now))
        {
            SourcePrefixes = prefixes,
            Unattributed = unattributed,
            LegacyUnattributed = legacyUnattributed,
        };
    }

    private async Task EnsureWrittenIndexedAsync(
        string tenantId,
        string aggregateType,
        CancellationToken cancellationToken)
    {
        string indexKey = GetWrittenIndexKey(tenantId);
        for (int attempt = 0; attempt < MaxConcurrencyRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (List<string>? index, string etag) = await _daprClient
                .GetStateAndETagAsync<List<string>?>(_stateStoreName, indexKey, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            index ??= [];

            if (!index.Contains(aggregateType, StringComparer.Ordinal))
            {
                index.Add(aggregateType);
            }

            if (await TrySaveWithTtlAsync(indexKey, index, etag, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            await DelayBackoffAsync(attempt, cancellationToken).ConfigureAwait(false);
        }

        EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, "WrittenIndexCasExhausted");
        List<string>? currentIndex = await _daprClient
            .GetStateAsync<List<string>?>(_stateStoreName, indexKey, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (currentIndex?.Contains(aggregateType, StringComparer.Ordinal) != true)
        {
            // Compensate writes that have no purge index entry. Keep already indexed observations.
            await _daprClient
                .DeleteStateAsync(_stateStoreName, GetObservationsKey(tenantId, aggregateType), cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            await _daprClient
                .DeleteStateAsync(_stateStoreName, GetMembershipKey(tenantId, aggregateType), cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var ex = new InvalidOperationException(
            $"Failed to refresh the written-aggregates index for tenant '{tenantId}' aggregate '{aggregateType}' after {MaxConcurrencyRetries} concurrency retries.");
        ex.Data["WrittenIndexCasExhausted"] = true;
        throw ex;
    }

    private async Task<(bool RejectedAtCap, long PreCardinality, bool Recorded)> UpdateDiscoveryIndexAsync(
        string tenantId,
        string aggregateType,
        CancellationToken cancellationToken)
    {
        string indexKey = GetDiscoveryIndexKey(tenantId);
        for (int attempt = 0; attempt < MaxConcurrencyRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (List<string>? index, string etag) = await _daprClient
                .GetStateAndETagAsync<List<string>?>(_stateStoreName, indexKey, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            bool rebuilding = index is null;
            index ??= await RecoverDiscoveryIndexAsync(tenantId, cancellationToken)
                .ConfigureAwait(false);

            long preCardinality = index.Count;
            bool alreadyRegistered = index.Contains(aggregateType, StringComparer.Ordinal);
            bool rejectedAtCap = !alreadyRegistered && preCardinality >= AggregatesIndexCardinalityCap;
            if (rejectedAtCap && !rebuilding)
            {
                // The written index still allows purge to find this observation.
                return (true, preCardinality, true);
            }

            if (!alreadyRegistered && !rejectedAtCap)
            {
                index.Add(aggregateType);
            }

            if (!await TrySaveWithTtlAsync(indexKey, index, etag, cancellationToken).ConfigureAwait(false))
            {
                await DelayBackoffAsync(attempt, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (!rejectedAtCap && !await RefreshMembershipAsync(tenantId, aggregateType, cancellationToken).ConfigureAwait(false))
            {
                return (false, preCardinality, false);
            }

            return (rejectedAtCap, preCardinality, true);
        }

        EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, "DiscoveryIndexCasExhausted");
        return (false, AggregatesIndexCardinalityCap, false);
    }

    private async Task<List<string>> RecoverDiscoveryIndexAsync(
        string tenantId,
        CancellationToken cancellationToken)
    {
        // Read the current written index after observing the discovery miss.
        List<string>? writtenAggregates = await _daprClient
            .GetStateAsync<List<string>?>(_stateStoreName, GetWrittenIndexKey(tenantId), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        List<string> index = [];
        if (writtenAggregates is null)
        {
            return index;
        }

        foreach (string[] batch in writtenAggregates.Chunk(MembershipReadBatchSize))
        {
            string[] keys = [.. batch.Select(aggregateType => GetMembershipKey(tenantId, aggregateType))];
            IReadOnlyList<BulkStateItem<string>> members = await _daprClient
                .GetBulkStateAsync<string>(_stateStoreName, keys, parallelism: 16, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            HashSet<string> activeKeys = new(members.Where(static member => member.Value == MembershipValue)
                .Select(static member => member.Key), StringComparer.Ordinal);
            for (int i = 0; i < keys.Length; i++)
            {
                if (activeKeys.Contains(keys[i]))
                {
                    index.Add(batch[i]);
                    if (index.Count == AggregatesIndexCardinalityCap)
                    {
                        return index;
                    }
                }
            }
        }

        return index;
    }

    private async Task<bool> RefreshMembershipAsync(
        string tenantId,
        string aggregateType,
        CancellationToken cancellationToken)
    {
        string membershipKey = GetMembershipKey(tenantId, aggregateType);
        for (int attempt = 0; attempt < MaxConcurrencyRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (_, string etag) = await _daprClient
                .GetStateAndETagAsync<string?>(_stateStoreName, membershipKey, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (await TrySaveWithTtlAsync(membershipKey, MembershipValue, etag, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            await DelayBackoffAsync(attempt, cancellationToken).ConfigureAwait(false);
        }

        EventStoreIntegrationLog.ObservedEventTypeStoreWriteFailed(_logger, tenantId, "MembershipCasExhausted");
        return false;
    }

    private async Task<bool> TrySaveWithTtlAsync<T>(
        string key,
        T value,
        string etag,
        CancellationToken cancellationToken)
        where T : class
    {
        StateOptions? concurrency = string.IsNullOrEmpty(etag) ? FirstWriteOptions : null;
        try
        {
            return await _daprClient
                .TrySaveStateAsync(_stateStoreName, key, value, etag, concurrency, TtlMetadata(), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DaprException) when (concurrency is not null)
        {
            // The Redis state component can report a concurrent FirstWrite as an exception.
            T? current = await _daprClient
                .GetStateAsync<T?>(_stateStoreName, key, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (current is null)
            {
                throw;
            }

            return false;
        }
    }

    /// <summary>Serialized per-event-type observation counter (occurrence count + last-seen timestamp).</summary>
    internal sealed record ObservationCounter(long Count, long LastSeenAtUnixMs)
    {
        /// <summary>Older values omit this property and are read without attribution.</summary>
        public Dictionary<string, SourcePrefixObservationCounter>? SourcePrefixes { get; init; }

        /// <summary>Observations whose prefix is unavailable or could not be retained.</summary>
        public SourcePrefixObservationCounter? Unattributed { get; init; }

        /// <summary>Observations inherited from a writer that did not persist route attribution.</summary>
        public SourcePrefixObservationCounter? LegacyUnattributed { get; init; }
    }
}
