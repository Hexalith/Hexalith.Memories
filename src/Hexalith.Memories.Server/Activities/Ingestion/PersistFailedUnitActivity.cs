// <copyright file="PersistFailedUnitActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Ingestion;

using Hexalith.Memories.Server.Activities;

using System.Globalization;
using System.Text.Json;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Serialization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>DAPR Workflow activity that durably persists a failed memory unit to Redis (Story 6.3 NFR19/FR11).
/// Hash <c>{tenantId}:failed-unit:{memoryUnitId}</c> + sorted-set <c>{tenantId}:case:{caseId}:failed-units</c>
/// scored by <c>FailedAt</c> unix-ms — written atomically via Lua.</summary>
internal sealed class PersistFailedUnitActivity : WorkflowTraceLinkedActivity<FailedUnitInput, bool>
{
    /// <summary>Redis hash field names. Centralized to keep the registry reader and writer in lockstep.</summary>
    internal const string FieldTenantId = "tenantId";
    internal const string FieldCaseId = "caseId";
    internal const string FieldSourceUri = "sourceUri";
    internal const string FieldSourceType = "sourceType";
    internal const string FieldIngestedBy = "ingestedBy";
    internal const string FieldContentType = "contentType";
    internal const string FieldStage = "stage";
    internal const string FieldErrorCode = "errorCode";
    internal const string FieldErrorMessage = "errorMessage";
    internal const string FieldRetryCount = "retryCount";
    internal const string FieldLastRetryAt = "lastRetryAt";
    internal const string FieldFailedAt = "failedAt";
    internal const string FieldFailureDetailsJson = "failureDetailsJson";
    internal const string FieldSourcePayloadReferenceJson = "sourcePayloadReferenceJson";
    internal const string FieldMetadataJson = "metadataJson";
    internal const string FieldCausationId = "causationId";
    internal const string FieldCorrelationId = "correlationId";

    /// <summary>Rejects late writers before retaining any new tenant keys.</summary>
    internal const string CheckFences = "if redis.call('EXISTS',KEYS[4],KEYS[5]) ~= 0 then return 0 end";

    // The marker survives removal. A scheduler-proved successor advances the
    // lineage even when clocks go backwards. Keep tick order for legacy pairs only.
    internal const string CheckDelivery = CheckFences + "\n" + """
        local incoming=table.remove(ARGV,1)
        local previous=table.remove(ARGV,1)
        local retained=redis.call('GET',KEYS[3])
        if retained then
            if retained==incoming then return 1 end
            if string.sub(retained,1,2)=='w:' then
                if previous~=retained then return 1 end
            elseif previous=='' and (string.sub(incoming,1,2)=='w:' or retained>=incoming) then return 1 end
        end
        if redis.call('EXISTS',KEYS[1])==1 then
            local prior=redis.call('HMGET',KEYS[1],'tenantId','caseId','failedAt')
            if prior[1]~=ARGV[2] or prior[2]~=ARGV[4] then return 0 end
            if not retained and previous=='' and prior[3] and prior[3]>=ARGV[24] then return 1 end
        end
        redis.call('ZSCORE',KEYS[2],ARGV[#ARGV])
        """;

    /// <summary>Lua: HSET hash + ZADD sorted-set as one atomic round-trip.
    /// KEYS[1]=hash, KEYS[2]=sorted-set, KEYS[3]=delivery, KEYS[4..5]=unit and case fences; ARGV[1..N-2]=field/value pairs; ARGV[N-1]=score; ARGV[N]=member.</summary>
    internal const string PersistScript = """
        redis.call('SET',KEYS[3],incoming)
        -- Only a later failure supersedes a restored claim.
        redis.call('HDEL', KEYS[1], 'restorationId')
        redis.call('HSET', KEYS[1], unpack(ARGV, 1, #ARGV - 2))
        redis.call('ZADD', KEYS[2], ARGV[#ARGV - 1], ARGV[#ARGV])
        return 1
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<PersistFailedUnitActivity> _logger;

    public PersistFailedUnitActivity(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<PersistFailedUnitActivity> logger)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(logger);
        _redis = redis;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task<bool> RunActivityAsync(WorkflowActivityContext context, FailedUnitInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if ((input.WorkflowInstanceId is not null && (string.IsNullOrWhiteSpace(input.WorkflowInstanceId)
                || input.WorkflowInstanceId != context?.InstanceId))
            || (input.PreviousWorkflowInstanceId is { } predecessor && (string.IsNullOrWhiteSpace(predecessor)
                || input.WorkflowInstanceId is null || predecessor == input.WorkflowInstanceId)))
        {
            return false;
        }

        string Delivery(string workflow) => "w:" + JsonSerializer.Serialize(new[] { input.CaseId, workflow });
        string delivery = input.WorkflowInstanceId is { } instance
            ? Delivery(instance) : input.FailedAt.UtcTicks.ToString("D19", CultureInfo.InvariantCulture);
        IDatabase db = _redis.GetDatabase();
        string hashKey = BuildHashKey(input.TenantId, input.MemoryUnitId);
        string zKey = BuildSortedSetKey(input.TenantId, input.CaseId);
        long failedAtMs = input.FailedAt.ToUnixTimeMilliseconds();

        FailureDetails details = new(
            input.Stage,
            input.ErrorCode,
            input.RetryCount,
            input.ErrorMessage,
            input.LastRetryAt);
        string detailsJson = JsonSerializer.Serialize(
            PersistenceModelMapper.ToStored(details),
            MemoriesPersistenceJsonContext.Options);

        RedisValue[] argv =
        [
            delivery, input.PreviousWorkflowInstanceId is { } prior ? Delivery(prior) : string.Empty,
            FieldTenantId, input.TenantId,
            FieldCaseId, input.CaseId,
            FieldSourceUri, input.SourceUri,
            FieldSourceType, input.SourceType.ToString(),
            FieldIngestedBy, input.IngestedBy,
            FieldContentType, input.ContentType ?? string.Empty,
            FieldStage, input.Stage,
            FieldErrorCode, input.ErrorCode,
            FieldErrorMessage, input.ErrorMessage ?? string.Empty,
            FieldRetryCount, input.RetryCount.ToString(CultureInfo.InvariantCulture),
            FieldLastRetryAt, input.LastRetryAt?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
            FieldFailedAt, input.FailedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            FieldFailureDetailsJson, detailsJson,
            FieldSourcePayloadReferenceJson, input.SourcePayloadReference is null
                ? string.Empty
                : JsonSerializer.Serialize(
                    PersistenceModelMapper.ToStored(input.SourcePayloadReference),
                    MemoriesPersistenceJsonContext.Options),
            FieldMetadataJson, input.Metadata is { Count: > 0 }
                ? JsonSerializer.Serialize(
                    PersistenceModelMapper.ToStored(input.Metadata),
                    MemoriesPersistenceJsonContext.Options)
                : string.Empty,
            FieldCausationId, input.CausationId ?? string.Empty,
            FieldCorrelationId, input.CorrelationId ?? string.Empty,
            "delivery", delivery,
            failedAtMs.ToString(CultureInfo.InvariantCulture),
            input.MemoryUnitId,
        ];

        ActivityAuthority.Checkpoint();
        RedisResult persisted = await TenantIngestionOwnership.WriteAsync(db, input.TenantId,
            PersistScript,
            [hashKey, zKey, BuildDeliveryKey(input.TenantId, input.MemoryUnitId),
                SourcePublicationVisibility.Tombstone(input.TenantId, input.MemoryUnitId), BuildCaseFenceKey(input.TenantId, input.CaseId)],
            argv, ownedKeyCount: 3, ownershipCheck: CheckDelivery).ConfigureAwait(false);
        if ((long)persisted != 1) { return false; }

        RetryFailureLog.LogFailedUnitPersisted(
            _logger, input.TenantId, input.MemoryUnitId, input.Stage, input.ErrorCode);
        return true;
    }

    /// <summary>Builds the Redis hash key for a failed unit.</summary>
    public static string BuildHashKey(string tenantId, string memoryUnitId)
        => $"{tenantId}:failed-unit:{memoryUnitId}";

    /// <summary>Remembers consumed deliveries across claim removal and restoration.</summary>
    internal static string BuildDeliveryKey(string tenantId, string memoryUnitId)
        => $"{tenantId}:failed-unit-delivery:{memoryUnitId}";

    /// <summary>Retains the terminal case decision even for units never seen during deletion.</summary>
    internal static string BuildCaseFenceKey(string tenantId, string caseId)
        => $"{tenantId}:case:{caseId}:failed-units-closed";

    /// <summary>Builds the Redis sorted-set key for a case's failed units.</summary>
    public static string BuildSortedSetKey(string tenantId, string caseId)
        => $"{tenantId}:case:{caseId}:failed-units";
}
