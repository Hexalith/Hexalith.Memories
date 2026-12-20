// <copyright file="CaseActivityService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Cases;

using System.Globalization;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using StackExchange.Redis;

/// <summary>Records and retrieves case activity events using Redis Streams.</summary>
internal sealed class CaseActivityService
{
    private const string FailedCountField = "failedCount";
    private const string FailedCountReconciledField = "failedCountReconciled";
    private const string LastActivityUnixMillisecondsField = "lastActivityUnixMilliseconds";

    private const string AppendAndSummarizeScript = """
        if redis.call('EXISTS',KEYS[3],KEYS[4])~=0 then return 0 end
        local summaryType = redis.call('TYPE', KEYS[2]).ok
        if summaryType ~= 'none' and summaryType ~= 'hash' then
            return redis.error_reply('WRONGTYPE case activity summary must be a hash')
        end

        local update = {KEYS[2], ARGV[5], '0'}
        if ARGV[2] == '1' then
            local summary = redis.call('HMGET', KEYS[2], ARGV[3], ARGV[4])
            local count = tonumber(summary[1])
            if not count or count < 0 or count >= 2147483647
                or tostring(count) ~= summary[1] or summary[2] ~= '1' then
                return redis.error_reply('ERR case activity failure count cannot be incremented')
            end
            update[4] = ARGV[3]
            update[5] = tostring(count + 1)
        end

        -- Redis does not roll back commands on script errors. Check the summary write first.
        if not redis.acl_check_cmd('HSET', unpack(update)) then
            return redis.error_reply('NOPERM cannot update the case activity summary')
        end

        local id = redis.call('XADD', KEYS[1], 'MAXLEN', '~', ARGV[1], '*', unpack(ARGV, 6))
        update[3] = string.match(id, '^%d+')
        return redis.call('HSET', unpack(update))
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<CaseActivityService> _logger;
    private readonly int _streamMaxLength;

    public CaseActivityService(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<CaseActivityService> logger,
        IOptions<CaseActivityOptions>? options = null)
    {
        _redis = redis;
        _logger = logger;
        _streamMaxLength = CaseActivityOptions.ClampStreamMaxLength(
            (options ?? Options.Create(new CaseActivityOptions())).Value.StreamMaxLength);
    }

    public async Task<bool> RecordEventAsync(
        string tenantId,
        string caseId,
        CaseActivityEventType eventType,
        string actor,
        string description,
        string? memoryUnitId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            IDatabase db = _redis.GetDatabase();
            string key = ActivityKey(tenantId, caseId);
            RedisKey summaryKey = SummaryKey(tenantId, caseId);
            if (eventType == CaseActivityEventType.IngestionFailed)
            {
                // Establish the legacy baseline before appending the failure we will increment below.
                _ = await GetSummaryAsync(db, key, summaryKey, PersistFailedUnitActivity.BuildCaseFenceKey(tenantId, caseId),
                    TenantIngestionOwnership.Fence(tenantId), backfillTimestamp: false, cancellationToken)
                    .ConfigureAwait(false);
            }

            List<RedisValue> arguments =
            [
                _streamMaxLength,
                eventType == CaseActivityEventType.IngestionFailed ? "1" : "0",
                FailedCountField,
                FailedCountReconciledField,
                LastActivityUnixMillisecondsField,
                "type", JsonNamingPolicy.CamelCase.ConvertName(eventType.ToString()),
                "actor", actor,
                "description", ProtectIngestionDescription(eventType, memoryUnitId, description),
            ];

            if (memoryUnitId is not null)
            {
                arguments.Add("memoryUnitId");
                arguments.Add(memoryUnitId);
            }

            _ = await db.ScriptEvaluateAsync(AppendAndSummarizeScript,
                [key, summaryKey, PersistFailedUnitActivity.BuildCaseFenceKey(tenantId, caseId), TenantIngestionOwnership.Fence(tenantId)],
                [.. arguments])
                .ConfigureAwait(false);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record activity event for case {CaseId} in tenant {TenantId}", caseId, tenantId);
            return false;
        }
    }

    public async Task<List<CaseActivityEvent>> GetRecentActivityAsync(
        string tenantId,
        string caseId,
        int maxEvents = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            maxEvents = Math.Clamp(maxEvents, 1, 500);

            IDatabase db = _redis.GetDatabase();
            string key = ActivityKey(tenantId, caseId);

            StreamEntry[] entries = await db.StreamRangeAsync(
                key,
                minId: null,
                maxId: null,
                count: maxEvents,
                messageOrder: Order.Descending).ConfigureAwait(false) ?? [];

            List<CaseActivityEvent> events = new(entries.Length);
            foreach (StreamEntry entry in entries)
            {
                CaseActivityEvent? parsed = ParseStreamEntry(entry);
                if (parsed is not null)
                {
                    events.Add(parsed);
                }
            }

            return events;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get recent activity for case {CaseId} in tenant {TenantId}", caseId, tenantId);
            return [];
        }
    }

    public async Task<int> GetFailedCountAsync(
        string tenantId,
        string caseId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            IDatabase db = _redis.GetDatabase();
            (int failedCount, _) = await GetSummaryAsync(
                db, ActivityKey(tenantId, caseId), SummaryKey(tenantId, caseId), PersistFailedUnitActivity.BuildCaseFenceKey(tenantId, caseId),
                TenantIngestionOwnership.Fence(tenantId), backfillTimestamp: false, cancellationToken)
                .ConfigureAwait(false);
            return failedCount;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get failed count for case {CaseId} in tenant {TenantId}", caseId, tenantId);
            return 0;
        }
    }

    public async Task<DateTimeOffset?> GetLastActivityTimestampAsync(
        string tenantId,
        string caseId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            IDatabase db = _redis.GetDatabase();
            RedisValue value = await db
                .HashGetAsync(SummaryKey(tenantId, caseId), LastActivityUnixMillisecondsField)
                .ConfigureAwait(false);

            if (value.HasValue)
            {
                return long.TryParse(value.ToString(), out long unixMilliseconds) && unixMilliseconds >= 0
                    ? DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds)
                    : null;
            }

            (_, DateTimeOffset? lastActivity) = await GetSummaryAsync(
                db, ActivityKey(tenantId, caseId), SummaryKey(tenantId, caseId), PersistFailedUnitActivity.BuildCaseFenceKey(tenantId, caseId),
                TenantIngestionOwnership.Fence(tenantId), backfillTimestamp: true, cancellationToken)
                .ConfigureAwait(false);
            return lastActivity;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get last activity timestamp for case {CaseId} in tenant {TenantId}", caseId, tenantId);
            return null;
        }
    }

    private static async Task<(int FailedCount, DateTimeOffset? LastActivity)> GetSummaryAsync(
        IDatabase db,
        RedisKey activityKey,
        RedisKey summaryKey,
        RedisKey closure,
        RedisKey tenantFence,
        bool backfillTimestamp,
        CancellationToken cancellationToken)
    {
        while (await db.KeyExistsAsync([closure, tenantFence]).ConfigureAwait(false) == 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RedisValue[] observed = await db.HashGetAsync(summaryKey, [FailedCountField, FailedCountReconciledField])
                .ConfigureAwait(false);
            string storedCount = observed[0].ToString();
            _ = int.TryParse(storedCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out int existingCount);
            bool reconciled = observed[1] == "1" && existingCount >= 0
                && storedCount == existingCount.ToString(CultureInfo.InvariantCulture);
            if (reconciled && !backfillTimestamp)
            {
                return (existingCount, null);
            }

            (int retainedFailures, DateTimeOffset? lastActivity) = await ReadRetainedSummaryAsync(db, activityKey)
                .ConfigureAwait(false);
            int failedCount = existingCount;
            ITransaction transaction = db.CreateTransaction();
            _ = transaction.AddCondition(Condition.KeyNotExists(closure));
            _ = transaction.AddCondition(Condition.KeyNotExists(tenantFence));
            if (!reconciled)
            {
                // An older writer may have undercounted retained failures. Never discard an existing
                // lifetime count that also includes failures trimmed from the stream.
                failedCount = Math.Max(existingCount, retainedFailures);

                _ = transaction.AddCondition(ObservedField(summaryKey, FailedCountField, observed[0]));
                _ = transaction.AddCondition(ObservedField(summaryKey, FailedCountReconciledField, observed[1]));
                _ = transaction.HashSetAsync(summaryKey,
                    [new(FailedCountField, failedCount), new(FailedCountReconciledField, "1")]);
            }

            Task<bool> timestampStored = transaction.HashSetAsync(
                summaryKey, LastActivityUnixMillisecondsField, lastActivity?.ToUnixTimeMilliseconds() ?? -1, When.NotExists);
            if (!await transaction.ExecuteAsync().ConfigureAwait(false))
            {
                continue;
            }

            if (!await timestampStored.ConfigureAwait(false) && backfillTimestamp)
            {
                RedisValue current = await db.HashGetAsync(summaryKey, LastActivityUnixMillisecondsField).ConfigureAwait(false);
                if (long.TryParse(current.ToString(), out long milliseconds))
                {
                    lastActivity = milliseconds >= 0 ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds) : null;
                }
            }

            return (failedCount, lastActivity);
        }

        return (0, null);
    }

    private static Condition ObservedField(RedisKey key, RedisValue field, RedisValue observed) => observed.IsNull
        ? Condition.HashNotExists(key, field)
        : Condition.HashEqual(key, field, observed);

    private static async Task<(int FailedCount, DateTimeOffset? LastActivity)> ReadRetainedSummaryAsync(
        IDatabase db,
        RedisKey activityKey)
    {
        StreamEntry[] entries = await db
            .StreamRangeAsync(activityKey, minId: null, maxId: null, count: null, messageOrder: Order.Ascending)
            .ConfigureAwait(false) ?? [];

        int failedCount = 0;
        DateTimeOffset? lastActivity = null;
        foreach (StreamEntry entry in entries)
        {
            CaseActivityEvent? parsed = ParseStreamEntry(entry);
            if (parsed is null)
            {
                continue;
            }

            if (parsed.EventType == CaseActivityEventType.IngestionFailed)
            {
                failedCount++;
            }

            if (lastActivity is null || parsed.Timestamp > lastActivity.Value)
            {
                lastActivity = parsed.Timestamp;
            }
        }

        return (failedCount, lastActivity);
    }

    private static DateTimeOffset? ParseTimestampFromStreamId(string streamId)
    {
        int dashIndex = streamId.IndexOf('-');
        if (dashIndex <= 0)
        {
            return null;
        }

        if (long.TryParse(streamId.AsSpan(0, dashIndex), out long millis))
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(millis);
        }

        return null;
    }

    private static string ActivityKey(string tenantId, string caseId) => $"{tenantId}:case:{caseId}:activity";

    private static string SummaryKey(string tenantId, string caseId) => $"{ActivityKey(tenantId, caseId)}:summary";

    // Earlier workflow histories and retained stream entries can contain the original source.
    private static string ProtectIngestionDescription(CaseActivityEventType type, string? unitId, string description)
    {
        if (type == CaseActivityEventType.MemoryUnitIngested
            && description.StartsWith($"Memory unit {unitId} indexed from ", StringComparison.Ordinal))
        {
            return $"Memory unit {unitId} indexed";
        }

        if (type == CaseActivityEventType.IngestionFailed
            && description.StartsWith("Ingestion failed for ", StringComparison.Ordinal))
        {
            return $"Memory unit {unitId} failed";
        }

        return description;
    }

    private static CaseActivityEvent? ParseStreamEntry(StreamEntry entry)
    {
        string? type = entry.Values.FirstOrDefault(v => v.Name == "type").Value;
        string? actor = entry.Values.FirstOrDefault(v => v.Name == "actor").Value;
        string? description = entry.Values.FirstOrDefault(v => v.Name == "description").Value;
        string? memoryUnitId = entry.Values.FirstOrDefault(v => v.Name == "memoryUnitId").Value;

        if (type is null || actor is null || description is null)
        {
            return null;
        }

        if (!Enum.TryParse(type, ignoreCase: true, out CaseActivityEventType eventType))
        {
            return null;
        }

        string streamId = entry.Id.ToString();
        DateTimeOffset timestamp = ParseTimestampFromStreamId(streamId) ?? DateTimeOffset.MinValue;

        return new CaseActivityEvent(
            streamId,
            timestamp,
            eventType,
            actor,
            ProtectIngestionDescription(eventType, memoryUnitId, description),
            string.IsNullOrEmpty(memoryUnitId) ? null : memoryUnitId);
    }
}
