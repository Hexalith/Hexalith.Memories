// <copyright file="FailedUnitsRegistry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Globalization;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Serialization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>Stateless service over the Redis-backed failed-units registry (Story 6.3 FR11/FR12).
/// State lives in the hash <c>{tenantId}:failed-unit:{memoryUnitId}</c> + sorted-set
/// <c>{tenantId}:case:{caseId}:failed-units</c>; this class only orchestrates Redis I/O.</summary>
public sealed class FailedUnitsRegistry : IFailedUnitsRegistry
{
    // Keep an ordered collection of exact failure proofs across handoffs.
    // The single-proof encoding remains unchanged for existing deletion digests.
    internal const string CombineClaims = """
        local function combineClaims(retained,current)
            if not retained then return current end
            if current=='' then return retained end
            local prior={retained}
            if string.sub(retained,1,7)=='claims:' then prior=cjson.decode(string.sub(retained,8)) end
            -- Retain one proof per distinct payload obligation. A restored
            -- claim can acquire a different delivery marker without new bytes.
            local function obligation(snapshot)
                local values=cjson.decode(snapshot)
                local fields={}
                for i=2,#values,2 do fields[values[i]]=values[i+1] end
                return cjson.encode({fields.tenantId,fields.caseId,fields.sourceUri,
                    fields.sourceType,fields.sourcePayloadReferenceJson or ''})
            end
            local latest=obligation(current)
            for i=#prior,1,-1 do
                if obligation(prior[i])==latest then table.remove(prior,i) end
            end
            if #prior==0 then return current end
            prior[#prior+1]=current
            return 'claims:'..cjson.encode(prior)
        end
        """;

    /// <summary>Atomic claim-and-cleanup Lua. KEYS[1]=hash, KEYS[2]=sorted-set, KEYS[3]=dedup key,
    /// KEYS[4..8]=delivery, registry and terminal fences. KEYS[9..15] retain payload ownership.
    /// ARGV carries the observed fields, delivery, registry capacity and optional producer evidence.</summary>
    internal const string RemoveScript = CombineClaims + "\n" + """
        local scope,owner,provenance,priorScope
        if #KEYS>8 then
            scope=table.remove(ARGV)
            priorScope=table.remove(ARGV)
            provenance=table.remove(ARGV)
            owner=table.remove(ARGV)
        end
        local capacity=tonumber(table.remove(ARGV))
        local delivery=table.remove(ARGV)
        if redis.call('EXISTS', KEYS[1]) == 0 or redis.call('HLEN',KEYS[1])*2~=#ARGV-1 then return 0 end
        for i=2,#ARGV,2 do
            if redis.call('HGET',KEYS[1],ARGV[i])~=ARGV[i+1] then return 0 end
        end
        local current = redis.call('GET', KEYS[3])
        -- The original claim already removed its pointer. A same-ID pointer that
        -- reappeared belongs to another attempt and cannot be released by a restore.
        if current == ARGV[1] and redis.call('HEXISTS',KEYS[1],'restorationId')==1 then return 0 end
        if redis.call('EXISTS',KEYS[6],KEYS[7],KEYS[8])~=0 then return 0 end
        local score=redis.call('ZSCORE',KEYS[2],ARGV[1])
        if not score then return 0 end
        local retain={KEYS[4]}
        if scope then
            if (redis.call('GET',KEYS[9]) or '')~=owner or (redis.call('GET',KEYS[10]) or '')~=provenance
                or (redis.call('GET',KEYS[11]) or '')~=priorScope then return 0 end
            local correction=redis.call('GET',KEYS[14])
            if correction then
                local target=redis.call('HMGET',KEYS[15],'tenantId','caseId','id','memoryUnitId')
                if not string.match(correction,'^%d+$') or target[1]~=redis.call('HGET',KEYS[1],'tenantId')
                    or target[2]~=redis.call('HGET',KEYS[1],'caseId') or (target[3] or target[4])~=ARGV[1]
                    or (target[4] and target[4]~=ARGV[1]) then return 0 end
            end
            if redis.call('SCARD',KEYS[12])>=4096 and redis.call('SISMEMBER',KEYS[12],ARGV[1])==0 then return 0 end
            retain={KEYS[4],KEYS[11],KEYS[12],KEYS[13]}
        end
        local count=redis.call('SCARD',KEYS[5])
        for _,key in ipairs(retain) do count=count+1-redis.call('SISMEMBER',KEYS[5],key) end
        if count>capacity then return 0 end
        if scope then
            -- Transfer the exact deletion proof, including the score, before
            -- removing the public failure. A deletion already accepted remains valid.
            local fields=redis.call('HKEYS',KEYS[1])
            table.sort(fields)
            local values={score}
            for _,field in ipairs(fields) do
                values[#values+1]=field
                values[#values+1]=redis.call('HGET',KEYS[1],field)
            end
            local retained=redis.call('GET',KEYS[13])
            if retained and redis.call('SISMEMBER',KEYS[5],KEYS[13])==0 then return 0 end
            local combined=combineClaims(retained,cjson.encode(values))
            -- Refuse the claim before mutation, but always leave capacity to
            -- erase the public successor together with the retained snapshots.
            if string.sub(combined,1,7)=='claims:' and #cjson.decode(string.sub(combined,8))>1024 then return 0 end
            redis.call('SET',KEYS[13],combined)
            redis.call('SET',KEYS[11],scope)
            redis.call('SADD',KEYS[12],ARGV[1])
        end
        redis.call('SADD',KEYS[5],unpack(retain))
        redis.call('SET',KEYS[4],delivery,'NX')
        redis.call('ZREM', KEYS[2], ARGV[1])
        redis.call('DEL', KEYS[1])
        if current == ARGV[1] then redis.call('DEL', KEYS[3]) end
        return 1
        """;

    /// <summary>Restores only an absent claim; a failure published by an accepted replacement keeps its hash and case index unchanged.</summary>
    internal const string CheckRestore = PersistFailedUnitActivity.CheckFences + "\n" + """
        local incoming=table.remove(ARGV,1)
        if redis.call('EXISTS',KEYS[1]) == 1 then return 1 end
        local retained=redis.call('GET',KEYS[3])
        if retained and retained~=incoming then return 1 end
        redis.call('ZSCORE',KEYS[2],ARGV[#ARGV])
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<FailedUnitsRegistry> _logger;
    private readonly IIngestionWorkflowScheduler? _scheduler;

    /// <summary>Enables successful retry readback when querying the public failure views.</summary>
    internal FailedUnitsRegistry(IConnectionMultiplexer redis, ILogger<FailedUnitsRegistry> logger, IIngestionWorkflowScheduler scheduler)
        : this(redis, logger) => _scheduler = scheduler;

    public FailedUnitsRegistry(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<FailedUnitsRegistry> logger)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(logger);
        _redis = redis;
        _logger = logger;
    }

    /// <summary>Lists failed units for a case (most-recent first), paged.</summary>
    public async Task<FailedUnitsPage> ListAsync(
        string tenantId, string caseId, int limit, int offset, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int boundedLimit = Math.Clamp(limit, 1, 500);
        int boundedOffset = Math.Clamp(offset, 0, 100_000);
        IDatabase db = _redis.GetDatabase();
        string zKey = PersistFailedUnitActivity.BuildSortedSetKey(tenantId, caseId);

        long total = await db.SortedSetLengthAsync(zKey).ConfigureAwait(false);
        RedisValue[] ids = await db.SortedSetRangeByRankAsync(
            zKey, boundedOffset, boundedOffset + boundedLimit - 1, Order.Descending).ConfigureAwait(false);

        List<FailedUnitSummary> units = new(ids.Length);
        foreach (RedisValue id in ids)
        {
            FailedUnitSummary? summary = await GetSummaryAsync(tenantId, id.ToString(), cancellationToken).ConfigureAwait(false);
            if (summary?.CaseId == caseId)
            {
                units.Add(summary);
            }
        }

        if (units.Count != ids.Length)
        {
            total = await db.SortedSetLengthAsync(zKey).ConfigureAwait(false);
        }

        RetryFailureLog.LogFailedUnitsListQueried(
            _logger, tenantId, caseId, boundedLimit, boundedOffset, units.Count, (int)total);
        return new FailedUnitsPage(units, (int)total, boundedLimit, boundedOffset);
    }

    /// <summary>Reads the full failed-unit record (internal — used to rebuild <see cref="IngestionInput"/>).</summary>
    internal async Task<FailedUnitRecord?> GetAsync(string tenantId, string memoryUnitId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase db = _redis.GetDatabase();
        string hashKey = PersistFailedUnitActivity.BuildHashKey(tenantId, memoryUnitId);
        HashEntry[] entries = await db.HashGetAllAsync(hashKey).ConfigureAwait(false);
        return entries.Length == 0 ? null : ParseRecord(entries, tenantId, memoryUnitId) with { ObservedFields = entries };
    }

    /// <summary>Public projection for the GET /memory-units/{id} fallback path.</summary>
    public async Task<FailedUnitSummary?> GetSummaryAsync(string tenantId, string memoryUnitId, CancellationToken cancellationToken)
    {
        FailedUnitRecord? record = await GetAsync(tenantId, memoryUnitId, cancellationToken).ConfigureAwait(false);
        if (record is not null && _scheduler is not null
            && await TrySettleRestoredAsync(record, _scheduler, cancellationToken).ConfigureAwait(false))
        {
            record = await GetAsync(tenantId, memoryUnitId, cancellationToken).ConfigureAwait(false);
        }

        return record is null
            ? null
            : new FailedUnitSummary(
                record.MemoryUnitId,
                record.CaseId,
                record.SourceUri,
                record.SourceType,
                record.Stage,
                record.ErrorCode,
                record.ErrorMessage,
                record.RetryCount,
                record.LastRetryAt,
                record.FailedAt);
    }

    /// <summary>Claims only the failure whose exact persisted fields were observed before source validation.</summary>
    internal async Task<bool> RemoveAsync(FailedUnitRecord observed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(observed);
        cancellationToken.ThrowIfCancellationRequested();
        if (observed.ObservedFields is not { Length: > 0 } fields
            || !fields.Any(field => field.Name == PersistFailedUnitActivity.FieldTenantId && field.Value == observed.TenantId)
            || !fields.Any(field => field.Name == PersistFailedUnitActivity.FieldCaseId && field.Value == observed.CaseId)
            || !fields.Any(field => field.Name == PersistFailedUnitActivity.FieldSourceUri && field.Value == observed.SourceUri))
        {
            return false;
        }

        string hashKey = PersistFailedUnitActivity.BuildHashKey(observed.TenantId, observed.MemoryUnitId);
        string zKey = PersistFailedUnitActivity.BuildSortedSetKey(observed.TenantId, observed.CaseId);
        string dedupKey = DedupKeyBuilder.BuildKey(observed.TenantId, observed.CaseId, observed.SourceUri);
        IDatabase db = _redis.GetDatabase();
        string tenant = observed.TenantId, unit = observed.MemoryUnitId, caseId = observed.CaseId;
        RedisKey[] payloadKeys = [];
        RedisValue[] evidence = [];
        if (observed.SourcePayloadReference is { } reference)
        {
            if (reference.TenantId != tenant || reference.ContentKind != WorkflowPayloadKind.SourceBytes
                || (reference.MemoryUnitId != unit && (observed.SourceType != SourceType.Event || reference.MemoryUnitId != dedupKey)))
            {
                return false;
            }
            RedisValue[] owner;
            try
            {
                owner = await UnitOwnershipAuthority.ObserveErasureAsync(db, tenant, caseId, unit).WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (InvalidOperationException) { return false; }
            payloadKeys = [UnitOwnershipAuthority.Key(tenant, unit), SourcePublicationVisibility.KeyProvenance(tenant, unit),
                UnitOwnershipAuthority.ProducerScopeKey(tenant, unit), SourceInventoryStore.RetryCandidates(tenant, caseId),
                ClaimKey(tenant, unit), DerivedStores.RedisDerivedStoreService.BuildUnitFenceKey(tenant, unit),
                Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit)];
            evidence = [.. owner, owner[2].IsNullOrEmpty ? UnitOwnershipAuthority.ProducerScope(tenant, unit, caseId, string.Empty) : owner[2]];
        }
        RedisResult result = await db.ScriptEvaluateAsync(
            RemoveScript,
            [hashKey, zKey, dedupKey, PersistFailedUnitActivity.BuildDeliveryKey(observed.TenantId, observed.MemoryUnitId),
                TenantIngestionOwnership.Key(observed.TenantId), TenantIngestionOwnership.Fence(observed.TenantId),
                SourcePublicationVisibility.Tombstone(observed.TenantId, observed.MemoryUnitId),
                PersistFailedUnitActivity.BuildCaseFenceKey(observed.TenantId, observed.CaseId), .. payloadKeys],
            [observed.MemoryUnitId, .. fields.SelectMany(field => new[] { field.Name, field.Value }),
                Delivery(observed), TenantIngestionOwnership.Capacity, .. evidence]).ConfigureAwait(false);

        return (long)result == 1;
    }

    internal async Task RestoreAsync(FailedUnitRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase db = _redis.GetDatabase();
        string hashKey = PersistFailedUnitActivity.BuildHashKey(record.TenantId, record.MemoryUnitId);
        string zKey = PersistFailedUnitActivity.BuildSortedSetKey(record.TenantId, record.CaseId);
        long failedAtMs = record.FailedAt.ToUnixTimeMilliseconds();

        FailureDetails details = new(
            record.Stage,
            record.ErrorCode,
            record.RetryCount,
            record.ErrorMessage,
            record.LastRetryAt);
        string detailsJson = JsonSerializer.Serialize(
            PersistenceModelMapper.ToStored(details),
            MemoriesPersistenceJsonContext.Options);

        RedisValue[] argv =
        [
            Delivery(record),
            PersistFailedUnitActivity.FieldTenantId, record.TenantId,
            PersistFailedUnitActivity.FieldCaseId, record.CaseId,
            PersistFailedUnitActivity.FieldSourceUri, record.SourceUri,
            PersistFailedUnitActivity.FieldSourceType, record.SourceType.ToString(),
            PersistFailedUnitActivity.FieldIngestedBy, record.IngestedBy,
            PersistFailedUnitActivity.FieldContentType, record.ContentType ?? string.Empty,
            PersistFailedUnitActivity.FieldStage, record.Stage,
            PersistFailedUnitActivity.FieldErrorCode, record.ErrorCode,
            PersistFailedUnitActivity.FieldErrorMessage, record.ErrorMessage ?? string.Empty,
            PersistFailedUnitActivity.FieldRetryCount, record.RetryCount.ToString(CultureInfo.InvariantCulture),
            PersistFailedUnitActivity.FieldLastRetryAt, record.LastRetryAt?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
            PersistFailedUnitActivity.FieldFailedAt, record.FailedAt.ToString("O", CultureInfo.InvariantCulture),
            PersistFailedUnitActivity.FieldFailureDetailsJson, detailsJson,
            PersistFailedUnitActivity.FieldSourcePayloadReferenceJson, record.SourcePayloadReference is null
                ? string.Empty
                : JsonSerializer.Serialize(
                    PersistenceModelMapper.ToStored(record.SourcePayloadReference),
                    MemoriesPersistenceJsonContext.Options),
            PersistFailedUnitActivity.FieldMetadataJson, record.Metadata is { Count: > 0 }
                ? JsonSerializer.Serialize(
                    PersistenceModelMapper.ToStored(record.Metadata),
                    MemoriesPersistenceJsonContext.Options)
                : string.Empty,
            PersistFailedUnitActivity.FieldCausationId, record.CausationId ?? string.Empty,
            PersistFailedUnitActivity.FieldCorrelationId, record.CorrelationId ?? string.Empty,
            // A delayed claimant that proved eligibility before an ambiguous dispatch must
            // never match a restored copy, even when every failure detail stayed identical.
            "delivery", Delivery(record),
            "restorationId", record.RetryAttemptId ?? Guid.NewGuid().ToString("N"),
            failedAtMs.ToString(CultureInfo.InvariantCulture),
            record.MemoryUnitId,
        ];

        RedisResult restored = await TenantIngestionOwnership.WriteAsync(db, record.TenantId,
            PersistFailedUnitActivity.PersistScript,
            [hashKey, zKey, PersistFailedUnitActivity.BuildDeliveryKey(record.TenantId, record.MemoryUnitId),
                SourcePublicationVisibility.Tombstone(record.TenantId, record.MemoryUnitId),
                PersistFailedUnitActivity.BuildCaseFenceKey(record.TenantId, record.CaseId)],
            argv, cancellationToken, ownedKeyCount: 3, ownershipCheck: CheckRestore).ConfigureAwait(false);
        if ((long)restored != 1)
        {
            throw new InvalidOperationException("failed-unit-restore-fenced");
        }
    }

    Task<FailedUnitRecord?> IFailedUnitsRegistry.GetAsync(string tenantId, string memoryUnitId, CancellationToken cancellationToken)
        => GetAsync(tenantId, memoryUnitId, cancellationToken);

    Task<bool> IFailedUnitsRegistry.RemoveAsync(FailedUnitRecord observed, CancellationToken cancellationToken)
        => RemoveAsync(observed, cancellationToken);

    Task IFailedUnitsRegistry.RestoreAsync(FailedUnitRecord record, CancellationToken cancellationToken)
        => RestoreAsync(record, cancellationToken);

    Task<bool> IFailedUnitsRegistry.TrySettleRestoredAsync(
        FailedUnitRecord record, IIngestionWorkflowScheduler scheduler, CancellationToken token)
        => TrySettleRestoredAsync(record, scheduler, token);

    private async Task<bool> TrySettleRestoredAsync(
        FailedUnitRecord record, IIngestionWorkflowScheduler scheduler, CancellationToken token)
    {
        if (record.ObservedFields is not { Length: > 0 } fields
            || fields.FirstOrDefault(field => field.Name == "restorationId").Value.ToString() is not { Length: 38 } attempt
            || !attempt.StartsWith("retry-", StringComparison.Ordinal)
            || !fields.Any(field => field.Name == PersistFailedUnitActivity.FieldTenantId && field.Value == record.TenantId)
            || await scheduler.ProveCompletedRetryAsync(record, attempt, token).ConfigureAwait(false) is not { } snapshot)
        {
            return false;
        }

        // Only the public views retire. Delivery history, claim evidence, source
        // payloads and any pointer now owned by the successor are independent.
        const string settle = """
            if redis.call('GET',KEYS[3])~=ARGV[2] or redis.call('GET',KEYS[4])~=ARGV[3]
                or redis.call('HLEN',KEYS[1])*2~=#ARGV-3 or not redis.call('ZSCORE',KEYS[2],ARGV[1])
                or redis.call('EXISTS',KEYS[5],KEYS[6],KEYS[7])~=0 then return 0 end
            for i=4,#ARGV,2 do
                if redis.call('HGET',KEYS[1],ARGV[i])~=ARGV[i+1] then return 0 end
            end
            redis.call('ZREM',KEYS[2],ARGV[1])
            redis.call('DEL',KEYS[1])
            return 1
            """;
        string tenant = record.TenantId, unit = record.MemoryUnitId;
        RedisResult result = await _redis.GetDatabase().ScriptEvaluateAsync(settle,
            [PersistFailedUnitActivity.BuildHashKey(tenant, unit), PersistFailedUnitActivity.BuildSortedSetKey(tenant, record.CaseId),
                SourceInventoryStore.BuildKey(tenant, record.SourceUri), PersistFailedUnitActivity.BuildDeliveryKey(tenant, unit),
                TenantIngestionOwnership.Fence(tenant), SourcePublicationVisibility.Tombstone(tenant, unit),
                PersistFailedUnitActivity.BuildCaseFenceKey(tenant, record.CaseId)],
            [unit, snapshot, Delivery(record), .. fields.SelectMany(field => new[] { field.Name, field.Value })])
            .WaitAsync(token).ConfigureAwait(false);
        return (long)result == 1;
    }

    private static FailedUnitRecord ParseRecord(HashEntry[] entries, string tenantId, string memoryUnitId)
    {
        Dictionary<string, string> fields = new(StringComparer.Ordinal);
        foreach (HashEntry e in entries)
        {
            fields[e.Name.ToString()] = e.Value.ToString();
        }

        string sourceTypeStr = fields.GetValueOrDefault(PersistFailedUnitActivity.FieldSourceType, nameof(SourceType.File));
        SourceType sourceType = Enum.TryParse(sourceTypeStr, out SourceType st) ? st : SourceType.File;
        string contentType = fields.GetValueOrDefault(PersistFailedUnitActivity.FieldContentType, string.Empty);
        string errorMessage = fields.GetValueOrDefault(PersistFailedUnitActivity.FieldErrorMessage, string.Empty);
        string lastRetryAt = fields.GetValueOrDefault(PersistFailedUnitActivity.FieldLastRetryAt, string.Empty);
        int retryCount = int.TryParse(
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldRetryCount, "0"),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out int rc) ? rc : 0;
        DateTimeOffset failedAt = DateTimeOffset.TryParse(
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldFailedAt, string.Empty),
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset fa)
            ? fa : DateTimeOffset.MinValue;
        DateTimeOffset? lastRetryAtParsed = string.IsNullOrEmpty(lastRetryAt)
            ? null
            : DateTimeOffset.TryParse(lastRetryAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset lr)
                ? lr : null;

        WorkflowPayloadReference? sourcePayloadReference = ParseSourcePayloadReference(
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldSourcePayloadReferenceJson, string.Empty));
        IReadOnlyDictionary<string, MetadataField>? metadata = ParseMetadata(
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldMetadataJson, string.Empty));

        return new FailedUnitRecord(
            tenantId,
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldCaseId, string.Empty),
            memoryUnitId,
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldSourceUri, string.Empty),
            sourceType,
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldIngestedBy, string.Empty),
            string.IsNullOrEmpty(contentType) ? null : contentType,
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldStage, string.Empty),
            fields.GetValueOrDefault(PersistFailedUnitActivity.FieldErrorCode, string.Empty),
            string.IsNullOrEmpty(errorMessage) ? null : errorMessage,
            retryCount,
            lastRetryAtParsed,
            failedAt,
            sourcePayloadReference,
            metadata,
            EmptyToNull(fields.GetValueOrDefault(PersistFailedUnitActivity.FieldCausationId, string.Empty)),
            EmptyToNull(fields.GetValueOrDefault(PersistFailedUnitActivity.FieldCorrelationId, string.Empty)));
    }

    /// <summary>Names the private deletion proof independently of any unit ID suffix.</summary>
    internal static string ClaimKey(string tenant, string unit) => $"{tenant}:failed-unit-claim:{unit}";

    /// <summary>Validates every claimed source and the public successor before erasing any of them.</summary>
    internal static IReadOnlyCollection<WorkflowPayloadReference> RetainedSources(string proof, string tenant, string caseId, string unit)
    {
        if (proof.Length == 0) { return []; }
        const string prefix = "claims:";
        string[] snapshots;
        try
        {
            snapshots = proof.StartsWith(prefix, StringComparison.Ordinal)
                ? JsonSerializer.Deserialize<string[]>(proof[prefix.Length..]) ?? []
                : [proof];
        }
        catch (JsonException error)
        {
            throw new InvalidOperationException("failure-evidence-invalid", error);
        }
        if (snapshots.Length is 0 or > 1025 || snapshots.Any(string.IsNullOrEmpty))
        {
            throw new InvalidOperationException("failure-evidence-invalid");
        }
        return snapshots.Select(snapshot => RetainedSource(snapshot, tenant, caseId, unit))
            .OfType<WorkflowPayloadReference>().Distinct().ToArray();
    }

    private static WorkflowPayloadReference? RetainedSource(string snapshot, string tenant, string caseId, string unit)
    {
        if (snapshot.Length == 0) { return null; }
        try
        {
            var values = JsonSerializer.Deserialize<string[]>(snapshot);
            if (values is not { Length: >= 3 } || values.Length % 2 == 0) { throw new InvalidOperationException("failure-evidence-invalid"); }
            Dictionary<string, string> fields = new(StringComparer.Ordinal);
            for (int i = 1; i < values.Length; i += 2) { fields.Add(values[i], values[i + 1]); }
            if (fields.GetValueOrDefault("tenantId") != tenant || fields.GetValueOrDefault("caseId") != caseId
                || (fields.TryGetValue("memoryUnitId", out string? memoryUnitId) && memoryUnitId != unit)
                || (fields.TryGetValue("id", out string? id) && id != unit))
            {
                throw new InvalidOperationException("failure-evidence-scope");
            }
            if (fields.GetValueOrDefault(PersistFailedUnitActivity.FieldSourcePayloadReferenceJson) is not { Length: > 0 } json)
            {
                return null;
            }

            var reference = ParseSourcePayloadReference(json);
            if (reference is null || reference.TenantId != tenant || reference.ContentKind != WorkflowPayloadKind.SourceBytes
                || (reference.MemoryUnitId != unit && (fields.GetValueOrDefault("sourceType") != nameof(SourceType.Event)
                    || fields.GetValueOrDefault("sourceUri") is not { Length: > 0 } source
                    || reference.MemoryUnitId != DedupKeyBuilder.BuildKey(tenant, caseId, source))))
            {
                throw new InvalidOperationException("failed-payload-owner-invalid");
            }
            return reference;
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            throw new InvalidOperationException("failure-evidence-invalid", error);
        }
    }

    private static string Delivery(FailedUnitRecord record)
        => record.ObservedFields?.FirstOrDefault(field => field.Name == "delivery").Value is { HasValue: true } marker
            ? marker.ToString() : record.FailedAt.UtcTicks.ToString("D19", CultureInfo.InvariantCulture);

    private static string? EmptyToNull(string value)
        => string.IsNullOrWhiteSpace(value) ? null : value;

    private static IReadOnlyDictionary<string, MetadataField>? ParseMetadata(string metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return null;
        }

        try
        {
            Dictionary<string, StoredMetadataField>? metadata = JsonSerializer.Deserialize<Dictionary<string, StoredMetadataField>>(
                metadataJson,
                MemoriesPersistenceJsonContext.Options);
            return metadata is null || metadata.Count == 0
                ? null
                : PersistenceModelMapper.ToContract(metadata);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static WorkflowPayloadReference? ParseSourcePayloadReference(string referenceJson)
    {
        if (string.IsNullOrWhiteSpace(referenceJson))
        {
            return null;
        }

        try
        {
            StoredWorkflowPayloadReference? stored = JsonSerializer.Deserialize<StoredWorkflowPayloadReference>(
                referenceJson,
                MemoriesPersistenceJsonContext.Options);
            return stored is null ? null : PersistenceModelMapper.ToContract(stored);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
