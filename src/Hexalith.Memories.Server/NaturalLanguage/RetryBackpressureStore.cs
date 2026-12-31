// <copyright file="RetryBackpressureStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.NaturalLanguage;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using StackExchange.Redis;

/// <summary>Shares the due tick, starvation budget and short-lived batch authority across retry workers.</summary>
internal sealed class RetryBackpressureStore(IDatabase database)
{
    /// <summary>The consecutive live-pressure skips before a one-record override is eligible.</summary>
    internal const int MaximumSkips = 10;

    private const string ReadTime = """
        local clock=redis.call('TIME')
        local now=tonumber(clock[1])*1000+math.floor(tonumber(clock[2])/1000)
        """;

    private const string CurrentGrant = ReadTime + "\n" + """
        if redis.call('EXISTS',KEYS[2])~=0 or redis.call('HGET',KEYS[1],'grant')~=ARGV[1]
            or tonumber(redis.call('HGET',KEYS[1],'expires') or '0')<=now then return 0 end
        """;

    /// <summary>Gets the single tenant-owned admission hash key.</summary>
    internal static string Key(string tenant) => "nl-retry-admission:" + TenantIngestionOwnership.Key(tenant);

    /// <summary>Decides the due tick on the Redis clock and issues at most one active grant.</summary>
    internal async Task<RetryBackpressureGrant?> TryAcquireAsync(
        string tenant, EmbeddingRetryPressure pressure, TimeSpan interval, int batchSize, TimeSpan grantLifetime, CancellationToken token)
    {
        TenantIdGuard.Validate(tenant);
        ArgumentNullException.ThrowIfNull(pressure);
        if (!pressure.IsAccountingComplete)
        {
            return null;
        }

        if (pressure.LivePermits < 0 || pressure.CeilingPerMinute <= 0)
        {
            throw new InvalidOperationException("The embedding actor returned invalid retry pressure.");
        }

        string grantToken = Guid.NewGuid().ToString("N");
        int limit = Math.Clamp(batchSize, 1, 100);
        const string precondition = ReadTime + "\n" + """
            if redis.call('EXISTS',KEYS[3])~=0 then return 0 end
            local backlog=redis.call('ZCARD',KEYS[4])
            local nextDue=tonumber(redis.call('HGET',KEYS[1],'nextDue') or '0')
            local lastStart=redis.call('HGET',KEYS[1],'lastStart')
            local baseline=redis.call('HGET',KEYS[1],'baseline')
            if backlog<=1000 and lastStart and baseline then nextDue=math.min(nextDue,tonumber(lastStart)+tonumber(baseline)) end
            if backlog==0 or nextDue>now
                or tonumber(redis.call('HGET',KEYS[1],'expires') or '0')>now then return 0 end
            """;
        const string decide = """
            local skips=tonumber(redis.call('HGET',KEYS[1],'skips') or '0')
            local interval=tonumber(ARGV[4])
            if backlog>1000 then interval=5*interval end
            redis.call('HSET',KEYS[1],'lastStart',now,'baseline',ARGV[4],'nextDue',now+interval)
            redis.call('HDEL',KEYS[1],'grant','expires','approved','limit','remaining','lifetime')
            if ARGV[1]=='1' then return 0 end
            local maxSkips=tonumber(ARGV[7])
            if ARGV[2]=='1' and skips<maxSkips then
                redis.call('HINCRBY',KEYS[1],'skips',1)
                return 0
            end
            local override=ARGV[2]=='1'
            redis.call('HSET',KEYS[1],'grant',ARGV[3],'expires',now+tonumber(ARGV[5]),'limit',ARGV[6],
                'remaining',override and 1 or ARGV[6],'lifetime',ARGV[5])
            return override and 2 or 1
            """;
        bool liveBusy = IsLiveBusy(pressure);
        token.ThrowIfCancellationRequested();
        var result = (long)await TenantIngestionOwnership.WriteAsync(database, tenant, decide, [(RedisKey)Key(tenant)],
            [pressure.ProviderCooldownActive ? "1" : "0", liveBusy ? "1" : "0", grantToken, (long)interval.TotalMilliseconds,
                (long)grantLifetime.TotalMilliseconds, limit, MaximumSkips],
            token, precondition, FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant)).ConfigureAwait(false);
        return result switch
        {
            1 => new(tenant, grantToken, limit, false),
            2 => new(tenant, grantToken, limit, true),
            _ => null,
        };
    }

    /// <summary>Determines live pressure without floating-point rounding at the 80% boundary.</summary>
    internal static bool IsLiveBusy(EmbeddingRetryPressure pressure) => 5L * pressure.LivePermits > 4L * pressure.CeilingPerMinute;

    /// <summary>Accepts the still-current scoped subset once, without spending skip debt.</summary>
    internal async Task<bool> AcknowledgeAsync(
        string tenant, RetryBackpressureGrant grant, IReadOnlyList<FailedNaturalLanguageEmbeddingRecord> records, CancellationToken token)
    {
        if (grant.TenantId != tenant || records.Count == 0 || records.Count > grant.BatchSize)
        {
            return false;
        }

        List<RedisKey> keys =
        [
            Key(tenant), TenantIngestionOwnership.Fence(tenant), FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant),
            FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant),
        ];
        List<RedisValue> args = [grant.Token, 0];
        HashSet<string> units = new(StringComparer.Ordinal);
        foreach (var record in records)
        {
            token.ThrowIfCancellationRequested();
            if (record.TenantId != tenant || !units.Add(record.MemoryUnitId))
            {
                continue;
            }

            string? currentPayload = await ReadExactPayloadAsync(tenant, record, token).ConfigureAwait(false);
            if (currentPayload is null)
            {
                continue;
            }

            keys.Add(SourcePublicationVisibility.Tombstone(tenant, record.MemoryUnitId));
            keys.Add(IndexSchemaDefinitions.BuildSyntacticKey(tenant, record.MemoryUnitId));
            args.AddRange([record.MemoryUnitId, currentPayload, FailedNaturalLanguageEmbeddingRegistry.PayloadVersion(record)]);
        }

        args[1] = (args.Count - 2) / 3;
        const string acknowledge = CurrentGrant + "\n" + """
            local count=tonumber(ARGV[2])
            if redis.call('HEXISTS',KEYS[1],'approved')==1 or count<1
                or count>tonumber(redis.call('HGET',KEYS[1],'limit') or '0') then return 0 end
            local approved={}
            for i=0,count-1 do
                local unit=ARGV[3+i*3]
                if redis.call('EXISTS',KEYS[5+i*2])==0 and redis.call('EXISTS',KEYS[6+i*2])==1
                    and redis.call('ZSCORE',KEYS[3],unit) and redis.call('HGET',KEYS[4],unit)==ARGV[4+i*3] then
                    approved[unit]=ARGV[5+i*3]
                end
            end
            if not next(approved) then return 0 end
            redis.call('HSET',KEYS[1],'approved',cjson.encode(approved))
            return 1
            """;
        token.ThrowIfCancellationRequested();
        return (long)await database.ScriptEvaluateAsync(acknowledge, [.. keys], [.. args]).WaitAsync(token).ConfigureAwait(false) == 1;
    }

    /// <summary>Checks that a candidate was acknowledged under the current grant before attempting to take its unit lease.</summary>
    internal async Task<bool> IsApprovedAsync(
        RetryBackpressureGrant grant, FailedNaturalLanguageEmbeddingRecord record, CancellationToken token)
    {
        if (record.TenantId != grant.TenantId)
        {
            return false;
        }

        const string inspect = CurrentGrant + "\n" + """
            local approved=redis.call('HGET',KEYS[1],'approved')
            if approved and tonumber(redis.call('HGET',KEYS[1],'remaining') or '0')>0
                and cjson.decode(approved)[ARGV[2]]==ARGV[3] then return 1 end
            return 0
            """;
        token.ThrowIfCancellationRequested();
        return (long)await database.ScriptEvaluateAsync(inspect, [Key(grant.TenantId), TenantIngestionOwnership.Fence(grant.TenantId)],
            [grant.Token, record.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.PayloadVersion(record)])
            .WaitAsync(token).ConfigureAwait(false) == 1;
    }

    /// <summary>Commits one acknowledged unit while the grant and durable lease are current, renewing only on successful progress.</summary>
    internal async Task<bool> TryAuthorizeDispatchAsync(
        RetryBackpressureGrant grant, FailedNaturalLanguageEmbeddingRecord record, string authority, CancellationToken token)
    {
        string tenant = grant.TenantId;
        if (record.TenantId != tenant)
        {
            return false;
        }

        string? currentPayload = await ReadExactPayloadAsync(tenant, record, token).ConfigureAwait(false);
        if (currentPayload is null)
        {
            return false;
        }

        const string authorize = CurrentGrant + "\n" + """
            local payload=redis.call('HGET',KEYS[1],'approved')
            local remaining=tonumber(redis.call('HGET',KEYS[1],'remaining') or '0')
            if not payload or remaining<1 or redis.call('EXISTS',KEYS[5])~=0 or redis.call('EXISTS',KEYS[6])~=1
                or redis.call('GET',KEYS[7])~=ARGV[5] or redis.call('HGET',KEYS[8],ARGV[5])~=ARGV[2] or not redis.call('ZSCORE',KEYS[3],ARGV[2])
                or redis.call('HGET',KEYS[4],ARGV[2])~=ARGV[3]
                or (ARGV[6]~='' and tonumber(redis.call('ZSCORE',KEYS[3],ARGV[2]))~=tonumber(ARGV[6])) then return 0 end
            local approved=cjson.decode(payload)
            if approved[ARGV[2]]~=ARGV[4] then return 0 end
            approved[ARGV[2]]=nil
            local lifetime=tonumber(redis.call('HGET',KEYS[1],'lifetime'))
            redis.call('HSET',KEYS[1],'approved',cjson.encode(approved),'remaining',remaining-1,'skips',0,'expires',now+lifetime)
            return 1
            """;
        string unit = record.MemoryUnitId;
        token.ThrowIfCancellationRequested();
        return (long)await database.ScriptEvaluateAsync(authorize,
            [Key(tenant), TenantIngestionOwnership.Fence(tenant), FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant),
                FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), SourcePublicationVisibility.Tombstone(tenant, unit),
                IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit), RetryWorkflowHistory.Lease(tenant, unit), RetryWorkflowHistory.Scheduling(tenant)],
            [grant.Token, unit, currentPayload, FailedNaturalLanguageEmbeddingRegistry.PayloadVersion(record), authority,
                record.Revision is null ? RedisValue.EmptyString : record.QueuedAtTicks])
            .WaitAsync(token).ConfigureAwait(false) == 1;
    }

    private async Task<string?> ReadExactPayloadAsync(string tenant, FailedNaturalLanguageEmbeddingRecord record, CancellationToken token)
    {
        try
        {
            IngestionIdentityGuard.Handle(record.MemoryUnitId);
            var current = await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentPayloadAsync(database, tenant, record.MemoryUnitId, token)
                .WaitAsync(token).ConfigureAwait(false);
            return current.Record == record ? current.Payload : null;
        }
        catch (Exception error) when (error is ArgumentException
            || error is InvalidOperationException && error.Message.StartsWith("nl-retry-", StringComparison.Ordinal))
        {
            // A malformed or misaddressed row is not a candidate and cannot poison the valid subset.
            return null;
        }
    }

    /// <summary>Relinquishes authority without changing cadence or clearing an unspent skip budget.</summary>
    internal Task ReleaseAsync(RetryBackpressureGrant grant)
    {
        const string release = """
            if redis.call('HGET',KEYS[1],'grant')~=ARGV[1] then return 0 end
            return redis.call('HDEL',KEYS[1],'grant','expires','approved','limit','remaining','lifetime')
            """;
        return database.ScriptEvaluateAsync(release, [(RedisKey)Key(grant.TenantId)], [(RedisValue)grant.Token]);
    }
}
