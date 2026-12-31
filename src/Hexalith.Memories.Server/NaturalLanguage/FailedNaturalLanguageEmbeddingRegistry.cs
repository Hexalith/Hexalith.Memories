// <copyright file="FailedNaturalLanguageEmbeddingRegistry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.NaturalLanguage;

using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using StackExchange.Redis;

/// <summary>Redis-backed natural-language embedding retry queue.</summary>
public sealed partial class FailedNaturalLanguageEmbeddingRegistry : IFailedNaturalLanguageEmbeddingRegistry
{
    internal const string LiveKeyPrefix = "nl-embedding-retry:";
    internal const string DeadKeyPrefix = "nl-embedding-retry-dead:";
    internal const string LivePayloadKeyPrefix = "nl-embedding-retry-payload:";
    internal const string DeadPayloadKeyPrefix = "nl-embedding-retry-dead-payload:";
    internal const string TenantBacklogKey = "nl-embedding-retry-tenants";

    private readonly IBackgroundTenantAuthority? _authority;
    private readonly IConnectionMultiplexer _redis;
    // Rank is only a fairness hint for the singleton worker. Every selected row is
    // still independently qualified against its atomic payload and score snapshot.
    private readonly ConcurrentDictionary<string, int> _selectionOffsets = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _legacyDiscoveryGate = new(1, 1);
    private readonly HashSet<string> _pendingLegacyTenants = new(StringComparer.Ordinal);
    private bool _legacyDiscoveryComplete;

    /// <summary>Gets the registered retry database used for durable scheduling authority.</summary>
    internal IDatabase Database => _redis.GetDatabase();
    private readonly ILogger<FailedNaturalLanguageEmbeddingRegistry> _logger;
    private readonly int _liveMaxEntries;
    private readonly int _deadMaxEntries;

    public FailedNaturalLanguageEmbeddingRegistry(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<FailedNaturalLanguageEmbeddingRegistry> logger,
        IOptions<NaturalLanguageDescriptionOptions>? options = null,
        IBackgroundTenantAuthority? authority = null)
    {
        _authority = authority;
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(logger);
        _redis = redis;
        _logger = logger;
        NaturalLanguageDescriptionOptions value = (options ?? Options.Create(new NaturalLanguageDescriptionOptions())).Value;
        _liveMaxEntries = ClampQueueMaxEntries(value.LiveRetryQueueMaxEntries);
        _deadMaxEntries = ClampQueueMaxEntries(value.DeadRetryQueueMaxEntries);
    }

    /// <inheritdoc/>
    public async Task EnqueueAsync(FailedNaturalLanguageEmbeddingRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        cancellationToken.ThrowIfCancellationRequested();

        ValidateRetryRevision(record.Revision);
        IDatabase db = _redis.GetDatabase();
        if (!await MutateAsync(db, record, "enqueue", SerializeRecord(record), token: cancellationToken).ConfigureAwait(false)) return;
        await TrimLiveQueueAsync(db, record.TenantId, _liveMaxEntries, _deadMaxEntries, cancellationToken).ConfigureAwait(false);
        LogEnqueued(_logger, record.TenantId, record.MemoryUnitId, record.Attempts);
    }

    /// <summary>The live retry queue and the syntactic lookup are both initial-pair only.</summary>
    internal static void ValidateRetryRevision(ProjectionRevision? revision)
    {
        if (revision is { IsInitialPair: false })
        {
            throw new InvalidOperationException("nl-retry-non-initial-pair-unsupported");
        }

        if (revision is { IsValid: false })
        {
            throw new InvalidOperationException("nl-retry-revision-invalid");
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<FailedNaturalLanguageEmbeddingRecord>> DequeueBatchAsync(
        string tenantId, int batchSize, CancellationToken cancellationToken)
        => SelectBatchAsync(tenantId, batchSize, skipUnqualified: false, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<FailedNaturalLanguageEmbeddingRecord>> SelectGuardedBatchAsync(
        string tenantId, int batchSize, CancellationToken cancellationToken)
        => SelectBatchAsync(tenantId, batchSize, skipUnqualified: true, cancellationToken);

    /// <summary>Skips not-yet-readable candidates only for the worker. Inspection can precede syntax publication.</summary>
    internal Task<IReadOnlyList<FailedNaturalLanguageEmbeddingRecord>> SelectHostedBatchAsync(
        string tenantId, int batchSize, bool guarded, CancellationToken token)
        => SelectBatchAsync(tenantId, batchSize, guarded, token, requireSyntax: true);

    private async Task<IReadOnlyList<FailedNaturalLanguageEmbeddingRecord>> SelectBatchAsync(
        string tenantId,
        int batchSize,
        bool skipUnqualified,
        CancellationToken cancellationToken,
        bool requireSyntax = false, bool refill = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        cancellationToken.ThrowIfCancellationRequested();

        int clamped = Math.Clamp(batchSize, 1, 100);
        IDatabase db = _redis.GetDatabase();
        int offset = _selectionOffsets.GetValueOrDefault(tenantId);
        var selected = await SelectAsync(db, LiveKey(tenantId), LivePayloadKey(tenantId), clamped, cancellationToken, offset).ConfigureAwait(false);
        RedisValue[] memoryUnitIds = selected.Select(entry => entry.Member).ToArray();
        RedisValue[] payloads = selected.Select(entry => entry.Payload).ToArray();
        List<FailedNaturalLanguageEmbeddingRecord> records = new(memoryUnitIds.Length);
        bool retired = false;

        for (int i = 0; i < memoryUnitIds.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            double? score = selected[i].Score;
            FailedNaturalLanguageEmbeddingRecord? parsed = payloads[i].HasValue
                ? TryDeserialize(payloads[i].ToString())
                : TryDeserialize(memoryUnitIds[i].ToString());
            if ((skipUnqualified || requireSyntax) && parsed is not null
                && (!HasQualifiedShape(payloads[i].HasValue ? payloads[i].ToString() : memoryUnitIds[i].ToString())
                    || parsed.TenantId != tenantId
                    || (payloads[i].HasValue && parsed.MemoryUnitId != memoryUnitIds[i])
                    || parsed.MemoryUnitId.Length > 512 || parsed.MemoryUnitId.Any(char.IsControl)))
            {
                continue;
            }

            if (parsed is not null && payloads[i].HasValue && !HasQualifiedShape(payloads[i].ToString()))
                throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
            if (parsed is not null && (parsed.TenantId != tenantId || (payloads[i].HasValue && parsed.MemoryUnitId != memoryUnitIds[i])))
                throw new InvalidOperationException("nl-retry-payload-scope");
            if (parsed is not null && parsed.TenantId == tenantId
                && !await ExistsAsync(db, SourcePublicationVisibility.Tombstone(tenantId, parsed.MemoryUnitId), cancellationToken).ConfigureAwait(false)
                && !await ExistsAsync(db, TenantIngestionOwnership.Fence(tenantId), cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (parsed.Revision is not null && score != (double)parsed.QueuedAtTicks) { continue; }
                if (parsed.Revision is { IsInitialPair: false }
                    || (parsed.Revision is not null && string.IsNullOrWhiteSpace(parsed.CaseId))) { continue; }
                RedisValue dead = default;
                (RedisValue[] Tail, int Count, bool Superseded) legacy = ([], 0, false);
                if (!string.IsNullOrWhiteSpace(parsed.CaseId)
                    && HasQualifiedShape(payloads[i].HasValue ? payloads[i].ToString() : memoryUnitIds[i].ToString()))
                {
                    dead = await db.HashGetAsync(DeadPayloadKey(tenantId), parsed.MemoryUnitId).WaitAsync(cancellationToken).ConfigureAwait(false);
                    bool superseded;
                    try
                    {
                        superseded = Supersedes(dead, parsed);
                        cancellationToken.ThrowIfCancellationRequested();
                        if (await db.SortedSetLengthAsync(DeadKey(tenantId)).WaitAsync(cancellationToken).ConfigureAwait(false) > 0)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            legacy = await ObserveSameUnitLegacyMembersAsync(db, parsed, dead: true).WaitAsync(cancellationToken).ConfigureAwait(false);
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // An unprovable dead letter must neither retire this observation
                        // nor keep the bounded selection cursor from advancing.
                        continue;
                    }
                    if (superseded || legacy.Superseded || parsed.Revision is not null
                        || await HasRevisionEvidenceAsync(db, tenantId, parsed.MemoryUnitId, cancellationToken).ConfigureAwait(false))
                    {
                        long disposition = await PruneObservedAsync(db, tenantId, LiveKey(tenantId), LivePayloadKey(tenantId),
                            memoryUnitIds[i], payloads[i], score, cancellationToken, parsed, superseded ? dead : default,
                            legacyDead: legacy.Tail, legacySuperseded: legacy.Superseded).ConfigureAwait(false);
                        // Only return a still-current snapshot. Refill after a removal or a concurrent replacement.
                        if (disposition != 2)
                        {
                            retired |= disposition is 0 or 1;
                            continue;
                        }
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (requireSyntax && (string.IsNullOrWhiteSpace(parsed.CaseId)
                    || (long)await db.ScriptEvaluateAsync(SourcePublicationVisibility.RetrySyntax + "\nreturn readable(KEYS[1],ARGV[1],ARGV[2],ARGV[3],ARGV[4]) and 1 or 0",
                        [Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenantId, parsed.MemoryUnitId)],
                        [tenantId, parsed.CaseId, parsed.MemoryUnitId, SourceVersion(parsed)]).WaitAsync(cancellationToken).ConfigureAwait(false) != 1))
                {
                    continue;
                }

                bool promoted = payloads[i].HasValue;
                if (!promoted && HasQualifiedShape(memoryUnitIds[i].ToString()))
                {
                    try
                    {
                        promoted = await PromoteLegacyAsync(db, parsed, memoryUnitIds[i], score, legacy.Tail, dead, cancellationToken).ConfigureAwait(false);
                    }
                    catch (RedisServerException error) when (requireSyntax && parsed.Revision is null
                        && error.Message.Contains("nl-retry-legacy-lineage-reconciliation-required", StringComparison.Ordinal))
                    {
                        // A digest-only receipt cannot settle this member. Leave it for inspection
                        // and let the bounded hosted cursor reach unrelated units.
                        continue;
                    }
                }
                if (!promoted)
                {
                    // A concurrent modern row must pass its own queue and lineage
                    // checks. A rejected revision cannot borrow the new row's proof.
                    if (parsed.Revision is not null) { continue; }
                    cancellationToken.ThrowIfCancellationRequested();
                    RedisValue modern = await db.HashGetAsync(LivePayloadKey(tenantId), parsed.MemoryUnitId).WaitAsync(cancellationToken).ConfigureAwait(false);
                    var current = modern.HasValue ? TryDeserialize(modern.ToString()) : null;
                    if (current is null)
                    {
                        if (!HasQualifiedShape(memoryUnitIds[i].ToString())) throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
                        continue;
                    }
                    if (current.TenantId != tenantId || current.MemoryUnitId != parsed.MemoryUnitId)
                    {
                        if (!skipUnqualified) throw new InvalidOperationException("nl-retry-payload-scope");
                        continue;
                    }
                    if (current.CaseId != parsed.CaseId || current.Revision is not null) { continue; }
                    parsed = current;
                }
                if (!records.Any(record => record.MemoryUnitId == parsed.MemoryUnitId)) records.Add(parsed);
                continue;
            }

            if (skipUnqualified || (requireSyntax && parsed is null))
            {
                continue;
            }

            if (parsed is not null && !HasQualifiedShape(payloads[i].HasValue ? payloads[i].ToString() : memoryUnitIds[i].ToString()))
                throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
            await RemoveObservedAsync(db, tenantId, LiveKey(tenantId), LivePayloadKey(tenantId), memoryUnitIds[i], payloads[i], score, cancellationToken).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
        await RemoveTenantBacklogIfEmptyAsync(db, tenantId).ConfigureAwait(false);

        // Never mutate unproved rows to advance the queue. After a removal, the
        // next row slides into this window. Otherwise advance past a retained
        // window and wrap at the end. At most two windows are read per call.
        bool advance = !retired && records.Count == 0 && selected.Length == clamped;
        if (advance || (retired && offset > 0))
        {
            _selectionOffsets[tenantId] = advance ? offset + clamped : offset;
        }
        else
        {
            _selectionOffsets.TryRemove(tenantId, out _);
        }

        return refill && (retired || advance || (offset > 0 && selected.Length == 0))
            ? await SelectBatchAsync(tenantId, batchSize, skipUnqualified, cancellationToken, requireSyntax, refill: false).ConfigureAwait(false)
            : records;
    }

    private static Task<bool> ExistsAsync(IDatabase db, RedisKey key, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return db.KeyExistsAsync(key).WaitAsync(token);
    }

    private static async Task<bool> HasRevisionEvidenceAsync(IDatabase db, string tenant, string unit, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            if (await db.HashExistsAsync(Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                    RedisProjectionFence.SourceVersionField).WaitAsync(token).ConfigureAwait(false)
                || await ExistsAsync(db, RedisProjectionFence.GuardKey(tenant, string.Empty, unit, null, EventStore.Keys.KeyFamily.Syntactic), token)
                    .ConfigureAwait(false))
            {
                return true;
            }

            token.ThrowIfCancellationRequested();
            return (await db.StringGetAsync(LineageKey(tenant, unit)).WaitAsync(token).ConfigureAwait(false)).ToString().Contains(':');
        }
        catch (RedisServerException error) when (error.Message.StartsWith("WRONGTYPE", StringComparison.Ordinal))
        {
            // Corrupt syntax is not evidence that a retained row is obsolete.
            // Hosted selection separately requires a positively matched hash.
            return false;
        }
    }

    private const string RetryOrder = SourcePublicationVisibility.RetrySyntax + "\n" + """
        local function completedVersion(marker,scope)
            if not marker then return nil end
            local version,digest=string.match(marker,'^'..scope..':([1-9][0-9]*):([0-9a-f]+)$')
            if version and #digest==64 and (#version<19 or (#version==19 and version<='9223372036854775807')) then
                return version
            end
        end
        local function obsolete(syntax,guard,lineage,tenant,caseId,unit,incoming,scope)
            local function newer(version,equal)
                return version and string.match(version,'^[1-9][0-9]*$')
                    and (#version<19 or (#version==19 and version<='9223372036854775807'))
                    and (#version>#incoming or (#version==#incoming and version>incoming) or (equal and version==incoming))
            end
            local function proves(key,field,versionField)
                if redis.call('TYPE',key).ok~='hash' then return false end
                local owner=redis.call('HMGET',key,'tenantId','caseId',field,versionField,'id','memoryUnitId',
                    'schemaGeneration','embeddingConfigurationEpoch')
                return owner[1]==tenant and owner[2]==caseId and owner[3]==unit
                    and (not owner[5] or owner[5]==unit) and (not owner[6] or owner[6]==unit)
                    and (not owner[7] or owner[7]=='1') and (not owner[8] or owner[8]=='1') and newer(owner[4],false)
            end
            local completed=redis.call('GET',lineage)
            local version=completedVersion(completed,scope)
            return newer(version,true) or proves(syntax,'id','projectionSourceVersion') or proves(guard,'memoryUnitId','sourceVersion')
        end
        """;

    private static string ScopeDigest(FailedNaturalLanguageEmbeddingRecord record)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new[] { record.TenantId, record.CaseId, record.MemoryUnitId })));

    private static string SourceVersion(FailedNaturalLanguageEmbeddingRecord record)
        => record.Revision is null ? string.Empty : RedisProjectionFence.Version(record.Revision);

    // Deserialize in .NET so JSON source versions above 2^53 never round. The script
    // compares the complete observed payload again before relying on that comparison.
    private static bool Supersedes(RedisValue payload, FailedNaturalLanguageEmbeddingRecord record)
    {
        if (!payload.HasValue) { return false; }
        string json = payload.ToString();
        var previous = TryDeserialize(json);
        if (previous is null || !HasQualifiedShape(json) || previous.TenantId != record.TenantId
            || previous.MemoryUnitId != record.MemoryUnitId || previous.CaseId != record.CaseId)
        {
            throw new InvalidOperationException("nl-retry-payload-scope");
        }

        ValidateRetryRevision(previous.Revision);
        return previous.Revision is { } current && (record.Revision is null || current.SourceVersion >= record.Revision.SourceVersion);
    }

    /// <inheritdoc/>
    public async Task CompleteAsync(FailedNaturalLanguageEmbeddingRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase db = _redis.GetDatabase();
        RedisKey payloadKey = LivePayloadKey(record.TenantId);
        string expectedPayload = SerializeRecord(record);
        RedisValue currentPayload = await db.HashGetAsync(payloadKey, record.MemoryUnitId).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (currentPayload.HasValue && TryDeserialize(currentPayload.ToString()) != record)
        {
            LogStaleRecordIgnored(_logger, record.TenantId, record.MemoryUnitId, "complete");
            return;
        }

        if (currentPayload.HasValue)
        {
            if (!HasQualifiedShape(currentPayload.ToString())) throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
            expectedPayload = currentPayload.ToString();
        }
        List<RedisValue> aliases = [];
        cancellationToken.ThrowIfCancellationRequested();
        if (await db.SortedSetLengthAsync(LiveKey(record.TenantId)).WaitAsync(cancellationToken).ConfigureAwait(false) > 100_000)
            throw new InvalidOperationException("nl-retry-legacy-owner-reconciliation-required");
        cancellationToken.ThrowIfCancellationRequested();
        await foreach (SortedSetEntry entry in db.SortedSetScanAsync(LiveKey(record.TenantId), pageSize: 100).WithCancellation(cancellationToken))
        {
            FailedNaturalLanguageEmbeddingRecord? alias = TryDeserialize(entry.Element.ToString());
            if (alias is not null && HasQualifiedShape(entry.Element.ToString()) && SameLineage(record, alias)
                && (alias.Revision is null || entry.Score == (double)alias.QueuedAtTicks))
            {
                cancellationToken.ThrowIfCancellationRequested();
                RedisValue payload = await db.HashGetAsync(payloadKey, entry.Element).WaitAsync(cancellationToken).ConfigureAwait(false);
                if (payload.HasValue) throw new InvalidOperationException("nl-retry-payload-scope");
                aliases.AddRange([entry.Element, (RedisValue)entry.Score, payload.HasValue ? "1" : "0", payload.HasValue ? payload : RedisValue.EmptyString]);
            }
        }
        if (!await MutateAsync(db, record, "complete", expectedPayload, observedPayload: currentPayload,
            aliases: [.. aliases], expectedPayload: expectedPayload, token: cancellationToken).ConfigureAwait(false))
        {
            LogStaleRecordIgnored(_logger, record.TenantId, record.MemoryUnitId, "complete");
            return;
        }
        cancellationToken.ThrowIfCancellationRequested();
        await RemoveTenantBacklogIfEmptyAsync(db, record.TenantId).ConfigureAwait(false);
        LogCompleted(_logger, record.TenantId, record.MemoryUnitId, record.Attempts);
    }

    /// <inheritdoc/>
    public async Task<bool> IncrementAttemptsAsync(
        FailedNaturalLanguageEmbeddingRecord record,
        int maxAttempts,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        cancellationToken.ThrowIfCancellationRequested();

        FailedNaturalLanguageEmbeddingRecord next = record with { Attempts = record.Attempts + 1 };
        IDatabase db = _redis.GetDatabase();
        bool dead = next.Attempts >= maxAttempts;
        RedisValue current = await db.HashGetAsync(LivePayloadKey(record.TenantId), record.MemoryUnitId).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (current.HasValue && (TryDeserialize(current.ToString()) != record || !HasQualifiedShape(current.ToString()))) return false;
        if (!await MutateAsync(db, record, dead ? "dead" : "requeue", SerializeRecord(next), observedPayload: current,
            expectedPayload: current.HasValue ? current.ToString() : null, token: cancellationToken).ConfigureAwait(false))
        {
            LogStaleRecordIgnored(_logger, record.TenantId, record.MemoryUnitId, "attempt-increment");
            return false;
        }
        if (dead)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LogDeadLettered(_logger, record.TenantId, record.MemoryUnitId, next.Attempts);
            await RemoveTenantBacklogIfEmptyAsync(db, record.TenantId).ConfigureAwait(false);
            await TrimQueueAsync(db, record.TenantId, DeadKey(record.TenantId), DeadPayloadKey(record.TenantId), _deadMaxEntries, cancellationToken).ConfigureAwait(false);
            return true;
        }
        LogAttemptIncremented(_logger, record.TenantId, record.MemoryUnitId, next.Attempts);
        await TrimLiveQueueAsync(db, record.TenantId, _liveMaxEntries, _deadMaxEntries, cancellationToken).ConfigureAwait(false);
        return false;
    }

    /// <inheritdoc/>
    public async Task<long> GetBacklogCountAsync(string tenantId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase db = _redis.GetDatabase();
        return await db.SortedSetLengthAsync(LiveKey(tenantId)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<long> GetBacklogBytesAsync(string tenantId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase db = _redis.GetDatabase();
        try
        {
            RedisResult result = await db.ExecuteAsync("MEMORY", "USAGE", LiveKey(tenantId)).ConfigureAwait(false);
            long liveBytes = result.IsNull ? 0 : (long)result;
            cancellationToken.ThrowIfCancellationRequested();
            RedisResult payloadResult = await db.ExecuteAsync("MEMORY", "USAGE", LivePayloadKey(tenantId)).ConfigureAwait(false);
            long payloadBytes = payloadResult.IsNull ? 0 : (long)payloadResult;
            return liveBytes + payloadBytes;
        }
        catch (RedisException ex)
        {
            LogMemoryUsageUnavailable(_logger, ex, tenantId);
            return 0;
        }
        catch (TimeoutException ex)
        {
            LogMemoryUsageUnavailable(_logger, ex, tenantId);
            return 0;
        }
        catch (InvalidCastException ex)
        {
            // Review P13: a future Redis Stack release could change the MEMORY USAGE return shape
            // from an integer to a different RedisResult type. Cast throws InvalidCastException —
            // without this guard the telemetry pipeline propagates the exception and stops emitting
            // the gauge for ALL tenants until the next 30s tick.
            LogMemoryUsageUnavailable(_logger, ex, tenantId);
            return 0;
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<string> ListTenantsWithBacklogAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase db = _redis.GetDatabase();
        if (_authority is null)
        {
            LogLegacyDiscoveryDeferred(_logger);
            yield break;
        }

        await ReconcileLegacyTenantBacklogAsync(db, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        RedisValue[] tenantIds = await db.SetMembersAsync(TenantBacklogKey).WaitAsync(cancellationToken).ConfigureAwait(false);

        foreach (RedisValue tenantId in tenantIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!tenantId.HasValue)
            {
                continue;
            }

            string value = tenantId.ToString();
            using (var lease = await _authority.AcquireAsync(value, cancellationToken).ConfigureAwait(false))
            {
                if (lease is null)
                {
                    continue;
                }

                CancellationToken token = lease.Token;
                if (await db.SortedSetLengthAsync(LiveKey(value)).WaitAsync(token).ConfigureAwait(false) <= 0)
                {
                    token.ThrowIfCancellationRequested();
                    await RemoveTenantBacklogIfEmptyAsync(db, value).ConfigureAwait(false);
                    continue;
                }
            }

            yield return value;
        }
    }

    internal static string LiveKey(string tenantId) => LiveKeyPrefix + tenantId;

    internal static string DeadKey(string tenantId) => DeadKeyPrefix + tenantId;

    internal static string LivePayloadKey(string tenantId) => LivePayloadKeyPrefix + tenantId;

    internal static string DeadPayloadKey(string tenantId) => DeadPayloadKeyPrefix + tenantId;

    internal static string SerializeRecord(FailedNaturalLanguageEmbeddingRecord record)
        => JsonSerializer.Serialize(record, MemoriesPersistenceJsonContext.Options);

    internal static FailedNaturalLanguageEmbeddingRecord? TryDeserialize(string payload)
    {
        try
        {
            FailedNaturalLanguageEmbeddingRecord? record = JsonSerializer.Deserialize<FailedNaturalLanguageEmbeddingRecord>(
                payload,
                MemoriesPersistenceJsonContext.Options);

            // Review P12: a corrupted or partially-persisted record (null/empty TenantId or
            // MemoryUnitId) must not flow into the retry pipeline — downstream activities would
            // fail with NullReferenceException or enqueue work against a non-existent tenant.
            if (record is null
                || string.IsNullOrWhiteSpace(record.TenantId)
                || string.IsNullOrWhiteSpace(record.MemoryUnitId))
            {
                return null;
            }

            return record;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Rejects unknown, duplicate and omitted admission properties before historical lineage authorizes mutation.</summary>
    internal static bool HasQualifiedShape(string payload)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return false;
            HashSet<string> expected = new(StringComparer.OrdinalIgnoreCase)
            {
                "tenantId", "memoryUnitId", "truncatedRawJsonPayload", "eventType", "aggregateType", "caseId",
                "embeddingProvider", "embeddingModel", "embeddingDimensions", "queuedAtTicks", "attempts",
            };
            bool hasRevision = false;
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (!property.Name.Equals("revision", StringComparison.OrdinalIgnoreCase))
                {
                    if (!expected.Remove(property.Name)) return false;
                    continue;
                }

                if (hasRevision || property.Value.ValueKind != JsonValueKind.Object) return false;
                hasRevision = true;
                HashSet<string> fields = new(StringComparer.OrdinalIgnoreCase)
                {
                    "sourceVersion", "schemaGeneration", "embeddingConfigurationEpoch",
                };
                foreach (JsonProperty part in property.Value.EnumerateObject())
                {
                    if (!fields.Remove(part.Name) || part.Value.ValueKind != JsonValueKind.Number) return false;
                }

                if (fields.Count != 0 || TryDeserialize(payload)?.Revision is not { IsValid: true }) return false;
            }
            return expected.Count == 0;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>Captures rank selection, exact payload bytes and scores in one Redis observation.</summary>
    internal static async Task<(RedisValue Member, RedisValue Payload, double Score)[]> SelectAsync(
        IDatabase db, RedisKey queue, RedisKey payloads, int count, CancellationToken token, int offset = 0)
    {
        const string select = """
            -- nl-retry-observed-selection-v1
            local start=tonumber(ARGV[2])
            local members=redis.call('ZRANGE',KEYS[1],start,start+tonumber(ARGV[1])-1,'WITHSCORES')
            local observed={}
            for i=1,#members,2 do
                observed[#observed+1]=members[i]
                observed[#observed+1]=members[i+1]
                observed[#observed+1]=redis.call('HGET',KEYS[2],members[i]) or false
            end
            return observed
            """;
        token.ThrowIfCancellationRequested();
        RedisResult raw = await db.ScriptEvaluateAsync(select, [queue, payloads], [(RedisValue)Math.Clamp(count, 1, 100_000), offset]).WaitAsync(token).ConfigureAwait(false);
        RedisResult[] values = (RedisResult[])raw!;
        var result = new (RedisValue Member, RedisValue Payload, double Score)[values.Length / 3];
        for (int i = 0; i < result.Length; i++)
            result[i] = (values[3 * i].ToString(), values[3 * i + 2].IsNull ? RedisValue.Null : (RedisValue)values[3 * i + 2].ToString(),
                double.Parse(values[3 * i + 1].ToString(), CultureInfo.InvariantCulture));
        return result;
    }

    internal static int ClampQueueMaxEntries(int value) => Math.Clamp(value, 1, 100_000);

    /// <summary>Matches all immutable admission fields, allowing only attempt counters to differ.</summary>
    internal static bool SameLineage(FailedNaturalLanguageEmbeddingRecord left, FailedNaturalLanguageEmbeddingRecord right)
        => left with { Attempts = 0 } == right with { Attempts = 0 };

    /// <summary>Computes the content-free version of the complete retry record.</summary>
    internal static string PayloadVersion(FailedNaturalLanguageEmbeddingRecord record)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(SerializeRecord(record))));

    /// <summary>Gets the exact-unit completed-lineage marker key.</summary>
    internal static string LineageKey(string tenant, string unit) => "nl-retry-completed-lineage:" + tenant + ":" + unit;

    /// <summary>Computes immutable admission lineage independently of retry attempts.</summary>
    internal static string Lineage(FailedNaturalLanguageEmbeddingRecord record)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(SerializeRecord(record with { Attempts = 0 }))));

    /// <summary>Deletes only the selected member, payload bytes and score observed by the caller.</summary>
    internal static async Task<bool> RemoveObservedAsync(IDatabase db, string tenant, RedisKey queue, RedisKey payloads,
        RedisValue member, RedisValue payload, double? score, CancellationToken token)
        => await PruneObservedAsync(db, tenant, queue, payloads, member, payload, score, token, null, default).ConfigureAwait(false) == 1;

    private static async Task<long> PruneObservedAsync(IDatabase db, string tenant, RedisKey queue, RedisKey payloads,
        RedisValue member, RedisValue payload, double? score, CancellationToken token, FailedNaturalLanguageEmbeddingRecord? candidate, RedisValue obsoleteDead,
        int trimLimit = 0, RedisValue[]? legacyDead = null, bool legacySuperseded = false)
    {
        const string prune = RetryOrder + "\n" + SameUnitLegacyScan + "\n" + """
            -- nl-retry-observed-prune-v1
            local score=redis.call('ZSCORE',KEYS[1],ARGV[1])
            if (ARGV[2]=='' and score) or (ARGV[2]~='' and (not score or tonumber(score)~=tonumber(ARGV[2]))) then return 0 end
            local payload=redis.call('HGET',KEYS[2],ARGV[1])
            if (ARGV[3]=='1' and payload~=ARGV[4]) or (ARGV[3]=='0' and payload) then return 0 end
            if #KEYS==9 and ARGV[11]=='0' and not deadMatches(KEYS[9],KEYS[8],ARGV[5],15) then return -1 end
            if tonumber(ARGV[11])>0 then
                if redis.call('ZCARD',KEYS[1])<tonumber(ARGV[11]) then return 0 end
                if ARGV[8]~='' and (tonumber(score)~=tonumber(ARGV[12])
                    or not readable(KEYS[5],ARGV[6],ARGV[7],ARGV[5],ARGV[8])) then return -1 end
            elseif #KEYS==9 and ARGV[14]~='1' and not obsolete(KEYS[5],KEYS[6],KEYS[7],ARGV[6],ARGV[7],ARGV[5],ARGV[8],ARGV[9]) then
                if ARGV[10]~='' then
                    local deadScore=redis.call('ZSCORE',KEYS[9],ARGV[5])
                    if redis.call('HGET',KEYS[8],ARGV[5])~=ARGV[10]
                        or not deadScore or ARGV[13]=='' or tonumber(deadScore)~=tonumber(ARGV[13]) then return -1 end
                elseif ARGV[8]=='' or (redis.call('EXISTS',KEYS[5])==0 and redis.call('EXISTS',KEYS[6])==1)
                    or (redis.call('EXISTS',KEYS[5])==1 and not readable(KEYS[5],ARGV[6],ARGV[7],ARGV[5],ARGV[8])) then
                    return -1
                else return 2 end
            end
            if ARGV[5]~='' then
                if redis.call('SCARD',KEYS[3])>=65536 and redis.call('SISMEMBER',KEYS[3],ARGV[5])==0 then return redis.error_reply('nl-retry-history-capacity') end
                redis.call('SADD',KEYS[3],ARGV[5])
            end
            if ARGV[5]=='' then redis.call('SET',KEYS[4],'1') end
            redis.call('ZREM',KEYS[1],ARGV[1]); redis.call('HDEL',KEYS[2],ARGV[1]); return 1
            """;
        string obligation = TryDeserialize(payload.HasValue ? payload.ToString() : member.ToString())?.MemoryUnitId ?? string.Empty;
        RedisKey[] proof = candidate is null ? [] :
        [
            Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenant, obligation),
            RedisProjectionFence.GuardKey(tenant, candidate.CaseId, obligation, null, EventStore.Keys.KeyFamily.Syntactic),
            LineageKey(tenant, obligation), DeadPayloadKey(tenant), DeadKey(tenant),
        ];
        token.ThrowIfCancellationRequested();
        RedisResult result = await db.ScriptEvaluateAsync(prune, [queue, payloads, (RedisKey)RetryWorkflowHistory.Units(tenant),
                (RedisKey)RetryWorkflowHistory.Unresolved(tenant), .. proof],
            [member, score.HasValue ? score.Value.ToString("R", CultureInfo.InvariantCulture) : "", payload.HasValue ? "1" : "0",
                payload.HasValue ? payload : RedisValue.EmptyString, (RedisValue)obligation, tenant, candidate?.CaseId ?? string.Empty,
                candidate is null ? string.Empty : SourceVersion(candidate), candidate is null ? string.Empty : ScopeDigest(candidate),
                obsoleteDead.HasValue ? obsoleteDead : RedisValue.EmptyString, trimLimit, candidate?.QueuedAtTicks ?? 0, RevisionScore(obsoleteDead),
                legacySuperseded ? "1" : "0", .. legacyDead ?? []]).WaitAsync(token).ConfigureAwait(false);
        return (long)result;
    }

    private static async Task RemoveTenantBacklogIfEmptyAsync(IDatabase db, string tenantId)
    {
        await db.ScriptEvaluateAsync("if redis.call('ZCARD',KEYS[1])==0 then return redis.call('SREM',KEYS[2],ARGV[1]) end return 0",
            [(RedisKey)LiveKey(tenantId), (RedisKey)TenantBacklogKey], [(RedisValue)tenantId]).ConfigureAwait(false);
    }

    private async Task ReconcileLegacyTenantBacklogAsync(IDatabase db, CancellationToken cancellationToken)
    {
        await _legacyDiscoveryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Remember only canonical hints. A denied grant must neither discard the hint nor
            // force another database-wide SCAN on every poll.
            if (!_legacyDiscoveryComplete && GetConnectedPrimary() is { } server)
            {
                await foreach (RedisKey key in server
                    .KeysAsync(database: db.Database, pattern: LiveKeyPrefix + "*", pageSize: 100)
                    .WithCancellation(cancellationToken).ConfigureAwait(false))
                {
                    string value = key.ToString();
                    if (!value.StartsWith(LiveKeyPrefix, StringComparison.Ordinal)
                        || !MemoriesTenantAggregate.IsCanonicalProvisioningTenant(value[LiveKeyPrefix.Length..])
                        || key != (RedisKey)value)
                    {
                        LogLegacyDiscoveryDeferred(_logger);
                        continue;
                    }

                    _pendingLegacyTenants.Add(value[LiveKeyPrefix.Length..]);
                }

                cancellationToken.ThrowIfCancellationRequested();
                _legacyDiscoveryComplete = true;
            }

            // Check the queue, the purge fence and its index membership in one Redis operation.
            const string register = """
                if redis.call('TYPE', KEYS[1]).ok == 'zset'
                    and redis.call('ZCARD', KEYS[1]) > 0
                    and redis.call('EXISTS', KEYS[3]) == 0 then
                    return redis.call('SADD', KEYS[2], ARGV[1])
                end
                return 0
                """;
            foreach (string tenantId in _pendingLegacyTenants.ToArray())
            {
                using var lease = await _authority!.AcquireAsync(tenantId, cancellationToken).ConfigureAwait(false);
                if (lease is null)
                {
                    continue;
                }

                CancellationToken token = lease.Token;
                _ = await db.ScriptEvaluateAsync(
                    register,
                    [LiveKey(tenantId), (RedisKey)TenantBacklogKey, (RedisKey)TenantIngestionOwnership.Fence(tenantId)],
                    [(RedisValue)tenantId]).WaitAsync(token).ConfigureAwait(false);
                _pendingLegacyTenants.Remove(tenantId);
            }
        }
        catch (RedisException)
        {
            // Continue polling already indexed queues and retry reconciliation on the next poll.
            LogLegacyDiscoveryDeferred(_logger);
        }
        finally
        {
            _legacyDiscoveryGate.Release();
        }
    }

    private IServer? GetConnectedPrimary()
    {
        foreach (EndPoint endpoint in _redis.GetEndPoints())
        {
            IServer server = _redis.GetServer(endpoint);
            if (server.IsConnected && !server.IsReplica)
            {
                return server;
            }
        }

        return null;
    }

    private async Task<string?> TrimLiveQueueAsync(IDatabase db, string tenantId, int liveMaxEntries, int deadMaxEntries,
        CancellationToken token = default, bool makeRoom = false)
    {
        token.ThrowIfCancellationRequested();
        long length = await db.SortedSetLengthAsync(LiveKey(tenantId)).ConfigureAwait(false);
        long excess = length - liveMaxEntries + (makeRoom ? 1 : 0);
        if (excess <= 0)
        {
            return null;
        }

        // Walk past protected and unprovable rows without changing their rank or payload.
        // Never reselect an intervening replacement as the original victim.
        int offset = 0;
        string? skippedError = null;
        string? deadOverflowError = null;
        bool triedCandidate = false;
        while (excess > 0 && offset < Math.Min(length, 100_000))
        {
            int count = makeRoom || offset > 0 ? 100 : (int)Math.Min(excess, 100);
            var selected = await SelectAsync(db, LiveKey(tenantId), LivePayloadKey(tenantId), count, token, offset).ConfigureAwait(false);
            if (selected.Length == 0) { break; }
            foreach (var (member, payload, score) in selected)
            {
                token.ThrowIfCancellationRequested();
                string json = (payload.HasValue ? payload : member).ToString();
                var record = TryDeserialize(json);
                bool moved;
                if (record is null)
                {
                    triedCandidate = true;
                    moved = await RemoveObservedAsync(db, tenantId, LiveKey(tenantId), LivePayloadKey(tenantId), member, payload, score, token)
                        .ConfigureAwait(false);
                }
                else if (!HasQualifiedShape(json))
                {
                    skippedError ??= "nl-retry-legacy-lineage-reconciliation-required";
                    moved = false;
                }
                else if (record.TenantId != tenantId || (payload.HasValue && record.MemoryUnitId != member))
                {
                    skippedError ??= "nl-retry-payload-scope";
                    moved = false;
                }
                else if (record.Revision is { IsInitialPair: false })
                {
                    skippedError ??= "nl-retry-non-initial-pair-unsupported";
                    moved = false;
                }
                else
                {
                    try
                    {
                        moved = await MutateAsync(db, record, "overflow", payload.HasValue ? json : SerializeRecord(record),
                            member, score, payload, makeRoom: makeRoom, token: token).ConfigureAwait(false);
                        triedCandidate = true;
                    }
                    catch (InvalidOperationException error) when (error.Message is
                        "nl-retry-payload-scope"
                        or "nl-retry-non-initial-pair-unsupported"
                        or "nl-retry-revision-invalid"
                        or "nl-retry-legacy-lineage-reconciliation-required"
                        or "nl-retry-dead-capacity-protected"
                        or "nl-retry-live-capacity-protected")
                    {
                        if (error.Message == "nl-retry-dead-capacity-protected")
                        {
                            deadOverflowError ??= error.Message;
                        }
                        else if (error.Message == "nl-retry-live-capacity-protected")
                        {
                            triedCandidate = true;
                        }
                        else
                        {
                            token.ThrowIfCancellationRequested();
                            skippedError ??= error.Message;
                            if (error.Message is "nl-retry-legacy-lineage-reconciliation-required" or "nl-retry-payload-scope"
                                && await db.SortedSetLengthAsync(DeadKey(tenantId)).ConfigureAwait(false) >= deadMaxEntries)
                            {
                                deadOverflowError ??= error.Message;
                            }
                        }

                        moved = false;
                    }
                }

                if (!moved) { offset++; }
                else if (--excess == 0) { break; }
            }
            if (selected.Length < count) { break; }
        }

        string? refusal = excess > 0
            ? deadOverflowError ?? (!triedCandidate && skippedError is not null ? skippedError : "nl-retry-live-capacity-protected")
            : null;
        token.ThrowIfCancellationRequested();
        if (makeRoom && refusal is not null && await db.SortedSetLengthAsync(LiveKey(tenantId)).ConfigureAwait(false) >= liveMaxEntries)
        {
            throw new InvalidOperationException(refusal);
        }

        token.ThrowIfCancellationRequested();
        await RemoveTenantBacklogIfEmptyAsync(db, tenantId).ConfigureAwait(false);
        await TrimQueueAsync(db, tenantId, DeadKey(tenantId), DeadPayloadKey(tenantId), deadMaxEntries, token).ConfigureAwait(false);
        return refusal;
    }

    private static async Task TrimQueueAsync(IDatabase db, string tenant, RedisKey queueKey, RedisKey payloadKey, int maxEntries, CancellationToken token, bool makeRoom = false)
    {
        token.ThrowIfCancellationRequested();
        long length = await db.SortedSetLengthAsync(queueKey).WaitAsync(token).ConfigureAwait(false);
        long excess = length - maxEntries + (makeRoom ? 1 : 0);
        int offset = 0;
        string? skippedError = null;
        bool triedCandidate = false;
        while (excess > 0 && offset < Math.Min(length, 100_000))
        {
            int count = makeRoom || offset > 0 ? 100 : (int)Math.Min(excess, 100);
            var selected = await SelectAsync(db, queueKey, payloadKey, count, token, offset).ConfigureAwait(false);
            if (selected.Length == 0) { break; }
            foreach (var (member, payload, score) in selected)
            {
                token.ThrowIfCancellationRequested();
                string json = (payload.HasValue ? payload : member).ToString();
                var record = TryDeserialize(json);
                bool removed;
                if (record is not null && !HasQualifiedShape(json))
                {
                    skippedError ??= "nl-retry-legacy-lineage-reconciliation-required";
                    removed = false;
                }
                else if (record is not null && (record.TenantId != tenant || (payload.HasValue && record.MemoryUnitId != member)))
                {
                    skippedError ??= "nl-retry-payload-scope";
                    removed = false;
                }
                else
                {
                    triedCandidate = true;
                    removed = record?.Revision is not { IsInitialPair: false }
                        && await PruneObservedAsync(db, tenant, queueKey, payloadKey, member, payload, score, token,
                            record, default, makeRoom ? maxEntries : maxEntries + 1).ConfigureAwait(false) == 1;
                }

                if (!removed) { offset++; }
                else if (--excess == 0) { break; }
            }
            if (selected.Length < count) { break; }
        }
        token.ThrowIfCancellationRequested();
        if (makeRoom && excess > 0 && await db.SortedSetLengthAsync(queueKey).ConfigureAwait(false) >= maxEntries)
        {
            throw new InvalidOperationException(!triedCandidate && skippedError is not null ? skippedError : "nl-retry-dead-capacity-protected");
        }
    }

    private Task<bool> PromoteLegacyAsync(IDatabase db, FailedNaturalLanguageEmbeddingRecord record, RedisValue member,
        double? score, RedisValue[] deadProof, RedisValue dead, CancellationToken token)
        => MutateAsync(db, record, "promote", SerializeRecord(record), member, score, aliases: deadProof, observedDead: dead, token: token);

    private const string SameUnitLegacyScan = """
        local function matchesLegacyUnit(member, targetUnit)
            if not string.find(member, '^%s*{') then return false end
            local ok, parsed = pcall(cjson.decode, member)
            if not ok or type(parsed) ~= 'table' then return false end
            for k, v in pairs(parsed) do
                if type(k) == 'string' and string.lower(k) == 'memoryunitid' and v == targetUnit then
                    return true
                end
            end
            return false
        end
        local function scanSameUnitLegacy(queue, targetUnit)
            local card = redis.call('ZCARD', queue)
            if card == 0 then return {}, {} end
            if card > 100000 then
                return nil, 'nl-retry-legacy-owner-reconciliation-required'
            end
            local cursor = '0'
            local found, list = {}, {}
            repeat
                local page = redis.call('ZSCAN', queue, cursor, 'MATCH', '*{*', 'COUNT', 256)
                cursor = page[1]
                for i = 1, #page[2], 2 do
                    local member = page[2][i]
                    if member ~= targetUnit and not found[member] and matchesLegacyUnit(member, targetUnit) then
                        list[#list + 1] = member
                        found[member] = page[2][i + 1]
                    end
                end
            until cursor == '0'
            table.sort(list)
            return list, found
        end
        -- Dead observations are exact member/score pairs after the live tuples.
        -- Never decode the Int64 source version as a Lua number.
        local function deadMatches(queue,hash,unit,start)
            local list,scores=scanSameUnitLegacy(queue,unit)
            if not list then error(scores) end
            if #list*2~=math.max(0,#ARGV-start+1) then return false end
            for _,member in ipairs(list) do
                if member~=ARGV[start] or scores[member]~=ARGV[start+1] or redis.call('HEXISTS',hash,member)==1 then return false end
                start=start+2
            end
            return true
        end
        """;

    private static async Task<(RedisValue[] Tail, int Count, bool Superseded)> ObserveSameUnitLegacyMembersAsync(
        IDatabase db, FailedNaturalLanguageEmbeddingRecord record, bool dead)
    {
        const string observe = SameUnitLegacyScan + "\n" + """
            -- nl-retry-observe-same-unit-legacy-v1
            local list, scores = scanSameUnitLegacy(KEYS[1], ARGV[1])
            if not list then return redis.error_reply(scores) end
            local out = {}
            for _, member in ipairs(list) do
                out[#out + 1] = member
                out[#out + 1] = scores[member]
                out[#out + 1] = redis.call('HEXISTS', KEYS[2], member) == 1 and '1' or '0'
            end
            return out
            """;
        RedisResult raw = await db.ScriptEvaluateAsync(
            observe,
            dead ? [DeadKey(record.TenantId), DeadPayloadKey(record.TenantId)] : [LiveKey(record.TenantId), LivePayloadKey(record.TenantId)],
            [(RedisValue)record.MemoryUnitId]).ConfigureAwait(false);
        RedisResult[] rows = (RedisResult[])raw!;
        if (rows.Length == 0)
        {
            return ([], 0, false);
        }

        int count = rows.Length / 3;
        bool superseded = false;
        bool allUnversioned = true;
        List<RedisValue> tuples = new(count * 4);
        for (int i = 0; i < count; i++)
        {
            string member = rows[3 * i].ToString();
            double score = double.Parse(rows[3 * i + 1].ToString(), CultureInfo.InvariantCulture);
            bool hasPayloadHash = rows[3 * i + 2].ToString() == "1";
            if (hasPayloadHash)
            {
                throw new InvalidOperationException("nl-retry-payload-scope");
            }

            if (!HasQualifiedShape(member))
            {
                throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
            }

            FailedNaturalLanguageEmbeddingRecord? item = TryDeserialize(member);
            if (item is null || item.TenantId != record.TenantId || item.MemoryUnitId != record.MemoryUnitId || item.CaseId != record.CaseId)
            {
                throw new InvalidOperationException("nl-retry-payload-scope");
            }

            ValidateRetryRevision(item.Revision);
            if (item.Revision is not null && score != (double)item.QueuedAtTicks)
            {
                throw new InvalidOperationException(dead ? "nl-retry-dead-score-conflict" : "nl-retry-live-score-conflict");
            }

            superseded |= Supersedes(member, record);
            allUnversioned &= item.Revision is null;
            tuples.Add(member);
            tuples.Add(rows[3 * i + 1].ToString());
            if (dead) { continue; }
            tuples.Add(Lineage(item));
            tuples.Add(SameLineage(item, record) ? "1" : "0");
        }

        RedisValue[] tail = dead ? [.. tuples] : [count, allUnversioned ? "1" : "0", .. tuples];
        return (tail, count, superseded);
    }

    // One awaited Redis command owns preflight and mutation. EXEC itself does not roll back
    // successful sibling commands after WRONGTYPE; no source removal is queued separately.
    private async Task<bool> MutateAsync(IDatabase db, FailedNaturalLanguageEmbeddingRecord record,
        string mode, string nextPayload, RedisValue legacyMember = default, double? observedScore = null, RedisValue observedPayload = default, RedisValue[]? aliases = null, string? expectedPayload = null, bool makeRoom = false,
        RedisValue observedDead = default, CancellationToken token = default)
    {
        IngestionIdentityGuard.Scope(record.TenantId, record.MemoryUnitId);
        IngestionIdentityGuard.Handle(record.MemoryUnitId);
        const string mutate = RetryOrder + "\n" + SameUnitLegacyScan + "\n" + """
            -- nl-retry-atomic-move-v3
            for i,expected in ipairs({'zset','hash','zset','hash','set'}) do
                local kind=redis.call('TYPE',KEYS[i]).ok
                if kind~='none' and kind~=expected then return redis.error_reply('WRONGTYPE nl-retry-state') end
            end
            for i,expected in pairs({[8]='string',[9]='set'}) do
                local kind=redis.call('TYPE',KEYS[i]).ok
                if kind~='none' and kind~=expected then return redis.error_reply('WRONGTYPE nl-retry-state') end
            end
            if redis.call('EXISTS',KEYS[6],KEYS[7])~=0 then return 0 end
            local unit,tenant,mode=ARGV[1],ARGV[2],ARGV[3]
            -- After correction a delayed enqueue must prove the current case.
            -- During regeneration the snapshot at commit protects replacements.
            if mode=='enqueue' then
                local correction=redis.call('GET',KEYS[12])
                if correction and not string.match(correction,'^%d+$') then return -7 end
                if correction and not readable(KEYS[10],tenant,ARGV[12],unit,ARGV[13]) then return 0 end
            end
            local current=redis.call('HGET',KEYS[2],unit)
            local legacy=ARGV[7]
            if mode=='overflow' and redis.call('ZCARD',KEYS[1])<tonumber(ARGV[16]) then return 0 end
            if ARGV[13]~='' and mode~='enqueue' then
                local member=(mode=='overflow' or mode=='promote') and legacy or unit
                if not readable(KEYS[10],tenant,ARGV[12],unit,ARGV[13])
                    or tonumber(redis.call('ZSCORE',KEYS[1],member))~=tonumber(ARGV[6]) then return 0 end
            end
            local function observed(queue,hash,id,bytes,ticks)
                local payload=redis.call('HGET',hash,id)
                if (payload or '')~=bytes then return false end
                local score=redis.call('ZSCORE',queue,id)
                if payload then return score and ticks~='' and tonumber(score)==tonumber(ticks) end
                return not score
            end
            if mode=='overflow' or mode=='promote' then
                local score=redis.call('ZSCORE',KEYS[1],legacy)
                local selected=redis.call('HGET',KEYS[2],legacy)
                if not score or ARGV[8]=='' or tonumber(score)~=tonumber(ARGV[8]) then return 0 end
                if (ARGV[9]=='1' and selected~=ARGV[10]) or (ARGV[9]=='0' and selected) then return 0 end
            end
            local function hasOtherLegacy(queue,targetUnit,exceptMember)
                local list=scanSameUnitLegacy(queue,targetUnit)
                if not list then return true end
                for _,m in ipairs(list) do
                    if m~=exceptMember then return true end
                end
                return false
            end
            if mode=='overflow' and legacy~=unit and (current or redis.call('ZSCORE',KEYS[1],unit)) then return 0 end
            if mode=='overflow' and hasOtherLegacy(KEYS[1],unit,legacy) then return 0 end
            local legacyMembers=nil
            if mode=='enqueue' then
                if (ARGV[9]=='1' and current~=ARGV[10]) or (ARGV[9]=='0' and current) then return -1 end
                if not observed(KEYS[1],KEYS[2],unit,ARGV[10],ARGV[18]) then return -4 end
                if (redis.call('HGET',KEYS[4],unit) or '')~=ARGV[15] then return -1 end
                if not observed(KEYS[3],KEYS[4],unit,ARGV[15],ARGV[19]) then return -5 end
                local foundList,foundScores=scanSameUnitLegacy(KEYS[1],unit)
                if not foundList then return redis.error_reply(foundScores) end
                local expectedCount=tonumber(ARGV[41]) or 0
                if expectedCount~=#foundList or not deadMatches(KEYS[3],KEYS[4],unit,43+4*expectedCount) then return -6 end
                if #foundList>0 then
                    for idx=1,#foundList do
                        local baseIdx=42+(idx-1)*4
                        local m=foundList[idx]
                        if m~=ARGV[baseIdx+1]
                            or tonumber(foundScores[m])~=tonumber(ARGV[baseIdx+2])
                            or redis.call('HGET',KEYS[2],m) then
                            return -6
                        end
                    end
                    legacyMembers=foundList
                end
                if ARGV[20]=='1' then return 0 end
                if obsolete(KEYS[10],KEYS[11],KEYS[8],tenant,ARGV[12],unit,ARGV[13],ARGV[14]) then return 0 end
                if legacyMembers and ARGV[13]=='' and ARGV[42]=='1' and redis.call('EXISTS',KEYS[8])==1 then
                    local completed=redis.call('GET',KEYS[8])
                    for idx=1,#legacyMembers do
                        local baseIdx=42+(idx-1)*4
                        if completed~=ARGV[baseIdx+3] and ARGV[baseIdx+4]~='1' then
                            return redis.error_reply('nl-retry-legacy-lineage-reconciliation-required')
                        end
                    end
                end
            elseif mode=='promote' then
                if not deadMatches(KEYS[3],KEYS[4],unit,21) then return 0 end
                if not redis.call('ZSCORE',KEYS[1],legacy) then return 0 end
                if ARGV[13]~='' and (current or redis.call('ZSCORE',KEYS[1],unit)) then return 0 end
                if not current and redis.call('ZSCORE',KEYS[1],unit) then return redis.error_reply('nl-retry-legacy-lineage-reconciliation-required') end
                if current then
                    local ok,parsed=pcall(cjson.decode,current)
                    if not ok or parsed.tenantId~=tenant or parsed.memoryUnitId~=unit then return redis.error_reply('nl-retry-payload-scope') end
                    -- Completion alone may retire aliases after independent lineage verification.
                    return 0
                end
                local completed=redis.call('GET',KEYS[8])
                if ARGV[13]=='' then
                    if completed then return redis.error_reply('nl-retry-legacy-lineage-reconciliation-required') end
                else
                    -- Selection already proved the exact dead payload older in .NET.
                    -- Verify it, its score, the guard and the scoped completion again
                    -- before replacing the JSON member with its modern identity.
                    if not observed(KEYS[3],KEYS[4],unit,ARGV[15],ARGV[19])
                        or hasOtherLegacy(KEYS[1],unit,legacy)
                        or (completed and not completedVersion(completed,ARGV[14]))
                        or obsolete(KEYS[10],KEYS[11],KEYS[8],tenant,ARGV[12],unit,ARGV[13],ARGV[14]) then return 0 end
                end
            else
                if mode=='overflow' then
                    if current and current~=ARGV[4] then return 0 end
                elseif (ARGV[9]=='1' and current~=ARGV[10]) or (ARGV[9]=='0' and current) then
                    -- The hash must still be absent even if a new enqueue would have identical bytes.
                    return 0
                end
                if not current and not redis.call('ZSCORE',KEYS[1],ARGV[4]) and not redis.call('ZSCORE',KEYS[1],legacy) then return 0 end
            end
            if mode=='dead' or mode=='overflow' then
                local target=redis.call('HGET',KEYS[4],unit)
                if (target or '')~=ARGV[15] then return -1 end
                if not observed(KEYS[3],KEYS[4],unit,ARGV[15],ARGV[19]) then return mode=='dead' and -5 or 0 end
                if ARGV[20]=='1' then return 0 end
                if target and target~=ARGV[4] and target~=ARGV[5]
                    and (ARGV[13]=='' or target~=ARGV[15]) then return 0 end
            end
            -- Preflight both destinations before changing either. An observed victim
            -- only grants a slot in this command, after bytes, score and owner checks.
            local function victim(queue,hash,start,syntax)
                local member,bytes,score,id,caseId,version,ticks=unpack(ARGV,start,start+6)
                if not member or member=='' then return false end
                local payload=redis.call('HGET',hash,member)
                if (payload or '')~=bytes or tonumber(redis.call('ZSCORE',queue,member))~=tonumber(score) then return false end
                if version~='' and (tonumber(score)~=tonumber(ticks) or not readable(syntax,tenant,caseId,id,version)) then return false end
                return true
            end
            local liveCard=redis.call('ZCARD',KEYS[1])
            local replacedLegacy=legacyMembers and #legacyMembers or 0
            local resultingLiveCard=liveCard-replacedLegacy+(current and 0 or 1)
            local moveLive=mode=='enqueue' and not current and resultingLiveCard>tonumber(ARGV[16])
            local destination=nil
            if moveLive then
                if resultingLiveCard>tonumber(ARGV[16])+1 then return -2 end
                local id=ARGV[24]
                if id==unit then return -2 end
                if not victim(KEYS[1],KEYS[2],21,KEYS[13]) then return -2 end
                if id~='' then
                    if redis.call('EXISTS',KEYS[14])==1 then return -2 end
                    if id~=ARGV[21] and (redis.call('ZSCORE',KEYS[1],id) or redis.call('HGET',KEYS[2],id)) then return -2 end
                    if hasOtherLegacy(KEYS[1],id,ARGV[21]) then return -2 end
                    if not observed(KEYS[3],KEYS[4],id,ARGV[28],ARGV[29]) then return -2 end
                    destination=id
                end
            elseif mode=='dead' or mode=='overflow' then
                destination=unit
            end
            local deadCard=redis.call('ZCARD',KEYS[3])
            local trimDead=destination and not redis.call('ZSCORE',KEYS[3],destination) and deadCard>=tonumber(ARGV[17])
            if trimDead and (deadCard>tonumber(ARGV[17]) or not victim(KEYS[3],KEYS[4],31,KEYS[15])) then return -3 end
            local owners={[unit]=true}
            if moveLive then owners[ARGV[24]]=true end
            if trimDead then owners[ARGV[34]]=true end
            local size=redis.call('SCARD',KEYS[9])
            for id,_ in pairs(owners) do
                if id~='' and redis.call('SISMEMBER',KEYS[9],id)==0 then size=size+1 end
            end
            if size>65536 then return redis.error_reply('nl-retry-history-capacity') end
            for id,_ in pairs(owners) do
                if id=='' then redis.call('SET',KEYS[16],'1') else redis.call('SADD',KEYS[9],id) end
            end
            if trimDead then
                redis.call('ZREM',KEYS[3],ARGV[31]); redis.call('HDEL',KEYS[4],ARGV[31])
            end
            if moveLive then
                if destination then
                    redis.call('HSET',KEYS[4],destination,ARGV[30]); redis.call('ZADD',KEYS[3],ARGV[27],destination)
                end
                redis.call('ZREM',KEYS[1],ARGV[21]); redis.call('HDEL',KEYS[2],ARGV[21])
            end
            if mode=='complete' then
                local marker=ARGV[11]
                if ARGV[13]~='' then marker=ARGV[14]..':'..ARGV[13]..':'..marker end
                redis.call('SET',KEYS[8],marker)
                redis.call('ZREM',KEYS[1],unit); redis.call('HDEL',KEYS[2],unit)
                for i=21,#ARGV,4 do
                    local score=redis.call('ZSCORE',KEYS[1],ARGV[i])
                    local payload=redis.call('HGET',KEYS[2],ARGV[i])
                    if score and tonumber(score)==tonumber(ARGV[i+1]) and ((ARGV[i+2]=='0' and not payload) or (ARGV[i+2]=='1' and payload==ARGV[i+3])) then
                        redis.call('ZREM',KEYS[1],ARGV[i]); redis.call('HDEL',KEYS[2],ARGV[i])
                    end
                end
            elseif mode=='dead' or mode=='overflow' then
                redis.call('HSET',KEYS[4],unit,ARGV[5]); redis.call('ZADD',KEYS[3],ARGV[6],unit)
                redis.call('ZREM',KEYS[1],unit,legacy); redis.call('HDEL',KEYS[2],unit,legacy)
                if ARGV[13]=='' then redis.call('ZREM',KEYS[1],ARGV[4]) end
            else
                if legacyMembers then
                    for _,m in ipairs(legacyMembers) do
                        redis.call('ZREM',KEYS[1],m)
                    end
                end
                redis.call('HSET',KEYS[2],unit,ARGV[5]); redis.call('ZADD',KEYS[1],ARGV[6],unit)
                if mode~='enqueue' then
                    redis.call('ZREM',KEYS[1],legacy)
                    if ARGV[13]=='' then redis.call('ZREM',KEYS[1],ARGV[4]) end
                end
                redis.call('SADD',KEYS[5],tenant)
            end
            return 1
            """;
        RedisValue[] legacyTail = [];
        int legacyCount = 0;
        bool legacySuperseded = false;
        RedisValue[] empty20 = Enumerable.Repeat(RedisValue.EmptyString, 20).ToArray();
        for (int attempt = 0; attempt < 12; attempt++)
        {
            token.ThrowIfCancellationRequested();
            RedisValue dead = observedDead;
            bool superseded = legacySuperseded;
            if (mode is "enqueue" or "dead" or "overflow")
            {
                dead = await db.HashGetAsync(DeadPayloadKey(record.TenantId), record.MemoryUnitId).ConfigureAwait(false);
                superseded |= Supersedes(dead, record);
            }

            if (mode == "enqueue")
            {
                token.ThrowIfCancellationRequested();
                observedPayload = await db.HashGetAsync(LivePayloadKey(record.TenantId), record.MemoryUnitId).ConfigureAwait(false);
                superseded |= Supersedes(observedPayload, record);
            }

            RedisKey[] keys =
                [(RedisKey)LiveKey(record.TenantId), (RedisKey)LivePayloadKey(record.TenantId),
                    (RedisKey)DeadKey(record.TenantId), (RedisKey)DeadPayloadKey(record.TenantId),
                    (RedisKey)TenantBacklogKey, (RedisKey)SourcePublicationVisibility.Tombstone(record.TenantId, record.MemoryUnitId),
                    (RedisKey)TenantIngestionOwnership.Fence(record.TenantId), (RedisKey)LineageKey(record.TenantId, record.MemoryUnitId),
                    (RedisKey)RetryWorkflowHistory.Units(record.TenantId),
                    Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(record.TenantId, record.MemoryUnitId),
                    RedisProjectionFence.GuardKey(record.TenantId, record.CaseId, record.MemoryUnitId, null, EventStore.Keys.KeyFamily.Syntactic),
                    DerivedStores.RedisDerivedStoreService.BuildUnitFenceKey(record.TenantId, record.MemoryUnitId)];
            RedisValue[] args =
                [(RedisValue)record.MemoryUnitId, (RedisValue)record.TenantId, (RedisValue)mode,
                    (RedisValue)(expectedPayload ?? (mode == "overflow" ? nextPayload : SerializeRecord(record))), (RedisValue)nextPayload, (RedisValue)record.QueuedAtTicks,
                    legacyMember.HasValue ? legacyMember : RedisValue.EmptyString,
                    observedScore.HasValue ? observedScore.Value.ToString("R", CultureInfo.InvariantCulture) : "",
                    observedPayload.HasValue ? "1" : "0", observedPayload.HasValue ? observedPayload : RedisValue.EmptyString,
                    (RedisValue)Lineage(record), record.CaseId, SourceVersion(record), ScopeDigest(record),
                    dead.HasValue ? dead : RedisValue.EmptyString, _liveMaxEntries + (mode == "overflow" && !makeRoom ? 1 : 0), _deadMaxEntries,
                    RevisionScore(observedPayload), RevisionScore(dead), superseded ? "1" : "0", .. aliases ?? []];
            RedisValue[] callArgs = legacyTail.Length > 0 ? [.. args, .. empty20, .. legacyTail] : args;
            token.ThrowIfCancellationRequested();
            long result = (long)await db.ScriptEvaluateAsync(mutate, keys, callArgs).ConfigureAwait(false);
            if (result is -2 or -3)
            {
                result = await AdmitWithRoomAsync(db, record.TenantId, mutate, keys, args, result, mode == "enqueue" ? record : null, legacyTail, legacyCount, token).ConfigureAwait(false);
            }
            switch (result)
            {
                case -7: throw new InvalidOperationException("nl-retry-correction-in-progress");
                case -6:
                    token.ThrowIfCancellationRequested();
                    var liveRows = await ObserveSameUnitLegacyMembersAsync(db, record, dead: false).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    var deadRows = await ObserveSameUnitLegacyMembersAsync(db, record, dead: true).ConfigureAwait(false);
                    legacyCount = liveRows.Count;
                    legacySuperseded = liveRows.Superseded || deadRows.Superseded;
                    legacyTail = liveRows.Count > 0 ? [.. liveRows.Tail, .. deadRows.Tail] : [0, "0", .. deadRows.Tail];
                    break;
                case -5: throw new InvalidOperationException("nl-retry-dead-score-conflict");
                case -4: throw new InvalidOperationException("nl-retry-live-score-conflict");
                case -1: break;
                default: return (long)result == 1;
            }
        }

        throw new InvalidOperationException("nl-retry-enqueue-contention");
    }

    // A capacity miss supplies no mutation authority. Walk each queue at most once,
    // retrying the original command with at most one observed victim per destination.
    private async Task<long> AdmitWithRoomAsync(IDatabase db, string tenant, string script, RedisKey[] keys, RedisValue[] args, long result,
        FailedNaturalLanguageEmbeddingRecord? incoming = null, RedisValue[]? legacyTail = null, int legacyCount = 0, CancellationToken token = default)
    {
        bool sawDeadProtected = result == -3;
        string? liveTrimError = null;
        token.ThrowIfCancellationRequested();
        if (await db.SortedSetLengthAsync(keys[2]).ConfigureAwait(false) > _deadMaxEntries)
        {
            // Recover pre-existing excess independently of the single slot needed here.
            await TrimQueueAsync(db, tenant, keys[2], keys[3], _deadMaxEntries, token).ConfigureAwait(false);
        }

        token.ThrowIfCancellationRequested();
        if (result == -2 && await db.SortedSetLengthAsync(keys[0]).ConfigureAwait(false) > _liveMaxEntries)
        {
            liveTrimError = await TrimLiveQueueAsync(db, tenant, _liveMaxEntries, _deadMaxEntries, token).ConfigureAwait(false);
            if (liveTrimError == "nl-retry-dead-capacity-protected")
            {
                sawDeadProtected = true;
            }
        }

        RedisValue[] tail = legacyTail ?? [];
        RedisValue[] empty = Enumerable.Repeat(RedisValue.EmptyString, 10).ToArray();
        RedisValue[] bareArgs = tail.Length > 0 ? [.. args, .. empty, .. empty, .. tail] : args;
        if (result == -2)
        {
            token.ThrowIfCancellationRequested();
            long currentLive = await db.SortedSetLengthAsync(keys[0]).ConfigureAwait(false);
            if (currentLive - legacyCount <= _liveMaxEntries)
            {
                token.ThrowIfCancellationRequested();
                long afterTrim = (long)await db.ScriptEvaluateAsync(script, keys, bareArgs).ConfigureAwait(false);
                if (afterTrim is not (-2 or -3))
                {
                    return afterTrim;
                }
                result = afterTrim;
                sawDeadProtected |= result == -3;
            }
            else if (liveTrimError is not null)
            {
                token.ThrowIfCancellationRequested();
                long recheckExcess = (long)await db.ScriptEvaluateAsync(script, keys, bareArgs).ConfigureAwait(false);
                if (recheckExcess is not (-2 or -3))
                {
                    return recheckExcess;
                }
                throw new InvalidOperationException(liveTrimError);
            }
        }

        string? liveSkippedError = null;
        string? deadSkippedError = null;
        bool triedLive = false;
        bool triedDead = false;
        await using var live = CandidatesAsync(true).GetAsyncEnumerator();
        await using var dead = CandidatesAsync(false).GetAsyncEnumerator();
        RedisValue[] moved = empty, dropped = empty;
        RedisKey syntax = keys[9], tombstone = keys[5], deadSyntax = keys[9];
        bool deadExhausted = false;
        while (result is -2 or -3)
        {
            sawDeadProtected |= result == -3;
            if (result == -2 || (deadExhausted && moved != empty))
            {
                if (!await live.MoveNextAsync().ConfigureAwait(false)) { break; }
                (moved, syntax, tombstone) = live.Current;
                triedLive = true;
            }
            else if (!deadExhausted && await dead.MoveNextAsync().ConfigureAwait(false))
            {
                (dropped, deadSyntax, _) = dead.Current;
                triedDead = true;
            }
            else
            {
                deadExhausted = true;
                dropped = empty;
                if (moved == empty) { break; }
                continue;
            }

            token.ThrowIfCancellationRequested();
            result = (long)await db.ScriptEvaluateAsync(script,
                [.. keys, syntax, tombstone, deadSyntax, RetryWorkflowHistory.Unresolved(tenant)],
                [.. args, .. moved, .. dropped, .. tail]).ConfigureAwait(false);
            sawDeadProtected |= result == -3;
        }

        if (result is -2 or -3)
        {
            // A concurrent removal may already have freed the slot.
            token.ThrowIfCancellationRequested();
            long recheck = (long)await db.ScriptEvaluateAsync(script, keys, bareArgs).ConfigureAwait(false);
            if (recheck is not (-2 or -3))
            {
                result = recheck;
            }
            else if (sawDeadProtected)
            {
                result = -3;
            }
        }
        return result switch
        {
            -2 => throw new InvalidOperationException(!triedLive && liveSkippedError is not null ? liveSkippedError : "nl-retry-live-capacity-protected"),
            -3 => throw new InvalidOperationException(!triedDead && deadSkippedError is not null ? deadSkippedError : "nl-retry-dead-capacity-protected"),
            _ => result,
        };

        async IAsyncEnumerable<(RedisValue[] Values, RedisKey Syntax, RedisKey Tombstone)> CandidatesAsync(bool fromLive)
        {
            int index = fromLive ? 0 : 2;
            for (int offset = 0; offset < 100_000; offset += 100)
            {
                var page = await SelectAsync(db, keys[index], keys[index + 1], 100, token, offset).ConfigureAwait(false);
                foreach (var (member, payload, score) in page)
                {
                    string json = (payload.HasValue ? payload : member).ToString();
                    var item = TryDeserialize(json);
                    if (fromLive && incoming is not null && !payload.HasValue && item?.MemoryUnitId == incoming.MemoryUnitId) { continue; }
                    if (item is not null && !HasQualifiedShape(json))
                    {
                        if (fromLive) { liveSkippedError ??= "nl-retry-legacy-lineage-reconciliation-required"; }
                        else { deadSkippedError ??= "nl-retry-legacy-lineage-reconciliation-required"; }
                        continue;
                    }
                    if (item is not null && (item.TenantId != tenant || (payload.HasValue && item.MemoryUnitId != member)))
                    {
                        if (fromLive) { liveSkippedError ??= "nl-retry-payload-scope"; }
                        else { deadSkippedError ??= "nl-retry-payload-scope"; }
                        continue;
                    }
                    if (item?.Revision is { IsInitialPair: false }) { continue; }
                    RedisValue target = default;
                    if (fromLive && item is not null)
                    {
                        token.ThrowIfCancellationRequested();
                        target = await db.HashGetAsync(keys[3], item.MemoryUnitId).ConfigureAwait(false);
                        bool targetSuperseded;
                        try
                        {
                            targetSuperseded = Supersedes(target, item);
                        }
                        catch (InvalidOperationException error)
                        {
                            liveSkippedError ??= error.Message;
                            continue;
                        }
                        if (targetSuperseded || (item.Revision is null && target.HasValue && target != json)) { continue; }
                    }

                    RedisValue[] values = [member, payload.HasValue ? payload : RedisValue.EmptyString,
                        score.ToString("R", CultureInfo.InvariantCulture), item?.MemoryUnitId ?? "", item?.CaseId ?? "",
                        item is null ? "" : SourceVersion(item), item?.QueuedAtTicks ?? 0,
                        target.HasValue ? target : RedisValue.EmptyString, RevisionScore(target),
                        item is null ? "" : payload.HasValue ? json : SerializeRecord(item)];
                    yield return (values,
                        item is null ? keys[9] : Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenant, item.MemoryUnitId),
                        item is null ? keys[5] : SourcePublicationVisibility.Tombstone(tenant, item.MemoryUnitId));
                }
                if (page.Length < 100) { yield break; }
            }
        }
    }

    private static RedisValue RevisionScore(RedisValue payload)
        => payload.HasValue && TryDeserialize(payload.ToString()) is { } previous
            ? previous.QueuedAtTicks : RedisValue.EmptyString;

    /// <summary>Removes only the observed retry for this failed revision, without a terminal tombstone.</summary>
    internal static async Task CompensateAsync(IDatabase db, string tenant, string caseId, string unit, ProjectionRevision revision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenant);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        ArgumentNullException.ThrowIfNull(revision);
        if (!revision.IsValid)
        {
            throw new ArgumentException("nl-retry-revision-invalid", nameof(revision));
        }

        if (!revision.IsInitialPair)
        {
            return;
        }

        bool removedLive = false;
        foreach ((string queue, string payloads, bool live) in new[]
        {
            (LiveKey(tenant), LivePayloadKey(tenant), true),
            (DeadKey(tenant), DeadPayloadKey(tenant), false),
        })
        {
            RedisValue payload = await db.HashGetAsync(payloads, unit).ConfigureAwait(false);
            if (!payload.HasValue) { continue; }
            string json = payload.ToString();
            var record = TryDeserialize(json);
            if (record?.TenantId == tenant && record.CaseId == caseId && record.MemoryUnitId == unit
                && record.Revision == revision && HasQualifiedShape(json))
            {
                // Compensation can follow syntax cleanup. The failed record itself supplies
                // the expected score, never an independently changed or absent membership.
                bool removed = await RemoveObservedAsync(db, tenant, queue, payloads, unit, payload, record.QueuedAtTicks, CancellationToken.None).ConfigureAwait(false);
                removedLive |= live && removed;
            }
        }

        if (removedLive)
        {
            await RemoveTenantBacklogIfEmptyAsync(db, tenant).ConfigureAwait(false);
        }
    }

    /// <summary>Observes exact target payloads and scores at preflight, fence and removal.</summary>
    internal const string RetryErasureProof = """
        -- Legacy members are JSON. Use only a string identifier to narrow discovery.
        -- .NET verifies the full original bytes including shape and exact Int64 revision.
        local function legacyUnit(member)
            local ok,record=pcall(cjson.decode,member)
            if not ok or type(record)~='table' then error('nl-retry-payload-scope') end
            local owner=nil
            for key,value in pairs(record) do
                if type(key)=='string' and string.lower(key)=='memoryunitid' then
                    if owner or type(value)~='string' or value=='' then error('nl-retry-payload-scope') end
                    owner=value
                end
            end
            if not owner then error('nl-retry-payload-scope') end
            return owner
        end
        local function observeRetries(unit)
            local rows={}
            local function append(index,member,payload,score)
                rows[#rows+1]=tostring(index)
                rows[#rows+1]=member
                rows[#rows+1]=payload
                rows[#rows+1]=score
            end
            for index=1,3,2 do
                local queue=KEYS[#KEYS-4+index]
                local payloads=KEYS[#KEYS-3+index]
                if redis.call('ZCARD',queue)>100000 then error('nl-retry-legacy-owner-reconciliation-required') end
                local current=redis.call('HGET',payloads,unit)
                local score=redis.call('ZSCORE',queue,unit)
                if current or score then append(index,unit,current or '',score or '') end
                local cursor='0'
                local found,aliases={},{}
                repeat
                    local page=redis.call('ZSCAN',queue,cursor,'MATCH','*{*','COUNT',128)
                    cursor=page[1]
                    for i=1,#page[2],2 do
                        local member=page[2][i]
                        if member~=unit and not found[member] and string.find(member,'^%s*{') and legacyUnit(member)==unit then
                            if redis.call('HEXISTS',payloads,member)==1 then error('nl-retry-payload-scope') end
                            aliases[#aliases+1]=member
                            found[member]=page[2][i+1]
                        end
                    end
                until cursor=='0'
                table.sort(aliases)
                for _,member in ipairs(aliases) do append(index,member,'',found[member]) end
            end
            return rows
        end
        local function retriesMatch(unit,start)
            local rows=observeRetries(unit)
            if #ARGV-start+1~=#rows then return false end
            for i,value in ipairs(rows) do
                if value~=ARGV[start+i-1] then return false end
            end
            return true
        end
        """;

    /// <summary>Gets the ordered live and dead queue keys used by the terminal ownership check.</summary>
    internal static RedisKey[] RetryKeys(string tenant)
        => [LiveKey(tenant), LivePayloadKey(tenant), DeadKey(tenant), DeadPayloadKey(tenant)];

    /// <summary>Verifies modern and legacy ownership before allowing any unit in a deletion to be fenced.</summary>
    internal static async Task<RedisValue[]> ObserveErasureAsync(IDatabase db, string tenant, string caseId, string unit, CancellationToken token,
        string? correctionDestination = null)
    {
        const string observe = RetryErasureProof + "\nreturn observeRetries(ARGV[1])";
        RedisResult result = await db.ScriptEvaluateAsync(observe, RetryKeys(tenant), [unit]).WaitAsync(token).ConfigureAwait(false);
        var rows = (RedisResult[])result!;
        List<RedisValue> proof = [];
        for (int i = 0; i < rows.Length; i += 4)
        {
            string member = rows[i + 1].ToString();
            bool modern = member == unit;
            string payload = modern ? rows[i + 2].ToString() : member;
            var record = TryDeserialize(payload);
            if (record is null || record.TenantId != tenant || record.MemoryUnitId != unit
                || (record.CaseId != caseId && (correctionDestination is null || record.CaseId != correctionDestination))
                || !HasQualifiedShape(payload)
                || (correctionDestination is not null && (record.Revision is not null
                    || !double.TryParse(rows[i + 3].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double score)
                    || score != (double)record.QueuedAtTicks)))
                throw new InvalidOperationException("nl-retry-payload-scope");

            ValidateRetryRevision(record.Revision);
            proof.AddRange([rows[i].ToString(), member, rows[i + 2].ToString(), rows[i + 3].ToString()]);
        }
        return [.. proof];
    }

    /// <summary>Removes the complete, previously verified observation only under the authorized case fence.</summary>
    internal static async Task PurgeObservedUnitAsync(IDatabase db, string tenant, string caseId, string unit, RedisValue[] proof, CancellationToken token)
    {
        await FenceUnitAsync(db, tenant, unit, token).ConfigureAwait(false);
        const string purge = RetryErasureProof + "\n" + """
            -- nl-retry-scoped-erasure
            if redis.call('GET',KEYS[1])~='case:'..ARGV[2] or not retriesMatch(ARGV[1],3) then
                return redis.error_reply('nl-retry-payload-changed-during-erasure')
            end
            for i=3,#ARGV,4 do
                local index=tonumber(ARGV[i])
                redis.call('ZREM',KEYS[index+1],ARGV[i+1])
                redis.call('HDEL',KEYS[index+2],ARGV[i+1])
            end
            return 1
            """;
        await db.ScriptEvaluateAsync(purge, [SourcePublicationVisibility.Tombstone(tenant, unit), .. RetryKeys(tenant)],
            [unit, caseId, .. proof]).WaitAsync(token).ConfigureAwait(false);
        await RemoveTenantBacklogIfEmptyAsync(db, tenant).ConfigureAwait(false);
    }

    /// <summary>Fences and physically removes exact-unit modern and legacy live/dead payloads.</summary>
    internal static async Task PurgeUnitAsync(IDatabase db, string tenant, string unit, CancellationToken token)
    {
        await FenceUnitAsync(db, tenant, unit, token).ConfigureAwait(false);
        foreach ((string queue, string payloads) in new[] { (LiveKey(tenant), LivePayloadKey(tenant)), (DeadKey(tenant), DeadPayloadKey(tenant)) })
        {
            if (await db.SortedSetLengthAsync(queue).WaitAsync(token).ConfigureAwait(false) > 100_000)
            {
                throw new InvalidOperationException("nl-retry-legacy-owner-reconciliation-required");
            }
            RedisValue modern = await db.HashGetAsync(payloads, unit).WaitAsync(token).ConfigureAwait(false);
            if (modern.HasValue)
            {
                var scoped = TryDeserialize(modern.ToString());
                if (!HasQualifiedShape(modern.ToString())) throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
                if (scoped is null || scoped.TenantId != tenant || scoped.MemoryUnitId != unit)
                    throw new InvalidOperationException("nl-retry-payload-scope");
            }
            double? modernScore = await db.SortedSetScoreAsync(queue, unit).WaitAsync(token).ConfigureAwait(false);
            if ((modern.HasValue || modernScore.HasValue) && !await RemoveObservedAsync(db, tenant, queue, payloads, unit, modern, modernScore, token).ConfigureAwait(false))
                throw new InvalidOperationException("nl-retry-payload-changed-during-erasure");
            await foreach (SortedSetEntry entry in db.SortedSetScanAsync(queue, pageSize: 100).WithCancellation(token))
            {
                FailedNaturalLanguageEmbeddingRecord? legacy = TryDeserialize(entry.Element.ToString());
                if (legacy is not null && legacy.TenantId == tenant && legacy.MemoryUnitId == unit)
                {
                    if (!HasQualifiedShape(entry.Element.ToString())) throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
                    RedisValue payload = await db.HashGetAsync(payloads, entry.Element).WaitAsync(token).ConfigureAwait(false);
                    if (payload.HasValue) throw new InvalidOperationException("nl-retry-payload-scope");
                    if (!await RemoveObservedAsync(db, tenant, queue, payloads, entry.Element, payload, entry.Score, token).ConfigureAwait(false))
                        throw new InvalidOperationException("nl-retry-payload-changed-during-erasure");
                }
            }
        }
        await RemoveTenantBacklogIfEmptyAsync(db, tenant).ConfigureAwait(false);
    }

    /// <summary>Installs permanent deletion evidence and retains bounded history authority without queue rediscovery.</summary>
    internal static async Task FenceUnitAsync(IDatabase db, string tenant, string unit, CancellationToken token)
    {
        await db.StringSetAsync(SourcePublicationVisibility.Tombstone(tenant, unit), "1", when: When.NotExists).WaitAsync(token).ConfigureAwait(false);
        if (await db.KeyExistsAsync(RetryWorkflowHistory.Lease(tenant, unit)).WaitAsync(token).ConfigureAwait(false))
            throw new InvalidOperationException("nl-retry-scheduling-unresolved");
        await RetryWorkflowHistory.RetainUnitAsync(db, tenant, unit, token).ConfigureAwait(false);
    }

    /// <summary>Reads current retry payload only while the exact unit remains admitted.</summary>
    internal static async Task<FailedNaturalLanguageEmbeddingRecord?> ReadCurrentAsync(IDatabase db, string tenant, string unit, CancellationToken token = default)
        => (await ReadCurrentPayloadAsync(db, tenant, unit, token).ConfigureAwait(false)).Record;

    /// <summary>Reads the admitted record together with its exact persisted bytes.</summary>
    internal static async Task<(FailedNaturalLanguageEmbeddingRecord? Record, string? Payload)> ReadCurrentPayloadAsync(IDatabase db, string tenant, string unit, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        RedisValue observed = await db.HashGetAsync(LivePayloadKey(tenant), unit).ConfigureAwait(false);
        if (!observed.HasValue) { return (null, null); }
        string payload = observed.ToString();
        FailedNaturalLanguageEmbeddingRecord? record = TryDeserialize(payload);
        if (record is not null && (record.TenantId != tenant || record.MemoryUnitId != unit))
            throw new InvalidOperationException("nl-retry-payload-scope");
        if (record is not null && !HasQualifiedShape(payload!))
            throw new InvalidOperationException("nl-retry-legacy-lineage-reconciliation-required");
        if (record is null || record.Revision is { IsInitialPair: false }
            || string.IsNullOrWhiteSpace(record.CaseId)) { return (null, null); }

        const string read = SourcePublicationVisibility.RetrySyntax + "\n" + """
            if redis.call('EXISTS',KEYS[1],KEYS[2])~=0 or redis.call('HGET',KEYS[3],ARGV[1])~=ARGV[2] then return 0 end
            if ARGV[5]~='' then return readable(KEYS[4],ARGV[3],ARGV[4],ARGV[1],ARGV[5])
                and tonumber(redis.call('ZSCORE',KEYS[6],ARGV[1]))==tonumber(ARGV[6]) and 1 or 0 end
            return redis.call('EXISTS',KEYS[5])==0 and readable(KEYS[4],ARGV[3],ARGV[4],ARGV[1],'') and 1 or 0
            """;
        token.ThrowIfCancellationRequested();
        RedisResult current = await db.ScriptEvaluateAsync(read,
            [SourcePublicationVisibility.Tombstone(tenant, unit), TenantIngestionOwnership.Fence(tenant), LivePayloadKey(tenant),
                Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                RedisProjectionFence.GuardKey(tenant, string.Empty, unit, null, EventStore.Keys.KeyFamily.Syntactic), LiveKey(tenant)],
            [unit, observed, tenant, record.CaseId, SourceVersion(record), record.QueuedAtTicks]).ConfigureAwait(false);
        return (long)current == 1 ? (record, payload) : (null, null);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "NL retry queue: enqueued {MemoryUnitId} for tenant {TenantId} (attempts={Attempts}).")]
    private static partial void LogEnqueued(ILogger logger, string tenantId, string memoryUnitId, int attempts);

    [LoggerMessage(Level = LogLevel.Information, Message = "NL retry queue: completed {MemoryUnitId} for tenant {TenantId} (attempts={Attempts}).")]
    private static partial void LogCompleted(ILogger logger, string tenantId, string memoryUnitId, int attempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NL retry queue: incremented {MemoryUnitId} attempts to {Attempts} for tenant {TenantId}.")]
    private static partial void LogAttemptIncremented(ILogger logger, string tenantId, string memoryUnitId, int attempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "NL retry queue: {MemoryUnitId} reached dead-letter after {Attempts} attempts for tenant {TenantId} (event 9180).")]
    private static partial void LogDeadLettered(ILogger logger, string tenantId, string memoryUnitId, int attempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NL retry queue: legacy backlog discovery will retry. Indexed queues remain available.")]
    private static partial void LogLegacyDiscoveryDeferred(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "NL retry queue: MEMORY USAGE unavailable for tenant {TenantId} — returning 0.")]
    private static partial void LogMemoryUsageUnavailable(ILogger logger, Exception exception, string tenantId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "NL retry queue: ignored stale {Operation} for {MemoryUnitId} on tenant {TenantId}; a newer retry payload exists.")]
    private static partial void LogStaleRecordIgnored(ILogger logger, string tenantId, string memoryUnitId, string operation);
}
