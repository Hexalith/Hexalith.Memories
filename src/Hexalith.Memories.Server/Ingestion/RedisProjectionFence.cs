// <copyright file="RedisProjectionFence.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Globalization;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Infrastructure;
using StackExchange.Redis;

/// <summary>Shared Redis revision checks and the exact inventory needed for pair-independent unit erasure.</summary>
internal static class RedisProjectionFence
{
    internal const string SourceVersionField = "projectionSourceVersion";

    // Committed sequences are canonical positive Int64 decimals. Redis Lua numbers would round
    // adjacent sequences above 2^53. Compare decimal lengths and then equal-length bytes.
    internal const string Guard = """
        local incoming=ARGV[1]
        local caseId=ARGV[2]
        local recorded=redis.call('HMGET',KEYS[1],'sourceVersion','caseId','compensated')
        local current=recorded[1]
        if recorded[2] and recorded[2]~=caseId then return -2 end
        if current then
            if not string.match(current,'^[1-9][0-9]*$') or #current>19
                or (#current==19 and current>'9223372036854775807') then return -2 end
            if incoming=='' or #incoming<#current or (#incoming==#current and incoming<current)
                or (incoming==current and recorded[3]~='1') then return 2 end
        end
        """;

    internal static string GuardKey(string tenant, string caseId, string unit, ProjectionRevision? revision, KeyFamily family)
        => revision is null or { IsInitialPair: true }
            ? tenant + ":memories:projection-revision:" + family.Tag + ":" + unit
            : IndexSchemaDefinitions.BuildPairProjectionKey(tenant, caseId, unit, revision, family) + ":revision";

    internal static string UnitInventory(string tenant, string unit) => tenant + ":memories:projection-keys:" + unit;

    internal static string Version(ProjectionRevision revision)
    {
        if (!revision.IsValid)
        {
            throw new ArgumentException("projection-revision-invalid", nameof(revision));
        }

        return revision.SourceVersion.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Removes precisely the documents written by the compensated revision, retaining its high-water mark.</summary>
    internal static async Task<bool> CompensateAsync(
        IDatabase db, string tenant, string caseId, string unit, ProjectionRevision revision,
        KeyFamily family, string publicationKeys)
    {
        const string script = """
            local observed=redis.call('HMGET',KEYS[1],'sourceVersion','caseId')
            if observed[1]~=ARGV[1] or observed[2]~=ARGV[2] then return 0 end
            local count=0
            for _,doc in ipairs(redis.call('SMEMBERS',KEYS[2])) do
                count=count+redis.call('DEL',doc)
                redis.call('SREM',KEYS[3],doc)
                redis.call('SREM',KEYS[4],doc)
                redis.call('SREM',KEYS[5],doc)
            end
            redis.call('DEL',KEYS[2])
            redis.call('HSET',KEYS[1],'compensated','1')
            return count
            """;
        string guard = GuardKey(tenant, caseId, unit, revision, family);
        return (long)await db.ScriptEvaluateAsync(script,
            [guard, guard + ":documents", publicationKeys, UnitInventory(tenant, unit), TenantIngestionOwnership.Key(tenant)],
            [Version(revision), caseId]).ConfigureAwait(false) > 0;
    }

    /// <summary>Checks exact case ownership from a unit's tenant-owned projection inventory.</summary>
    internal static async Task<bool> HasOwnedCaseAsync(IDatabase db, string tenant, string caseId, string unit)
    {
        string inventory = UnitInventory(tenant, unit);
        if (await db.SetLengthAsync(inventory).ConfigureAwait(false) == 0)
        {
            return false;
        }

        const string script = """
            local found=false
            for _,key in ipairs(redis.call('SMEMBERS',KEYS[1])) do
                if redis.call('TYPE',key).ok=='hash' then
                    local scope=redis.call('HMGET',key,'caseId','sourceVersion','projectionSourceVersion')
                    if scope[2] or scope[3] then
                        if scope[1]~=ARGV[1] then return 0 end
                        found=true
                    end
                end
            end
            if found then return 1 end
            return 0
            """;
        return (long)await db.ScriptEvaluateAsync(script, [inventory], [caseId]).ConfigureAwait(false) == 1;
    }

    /// <summary>After the unit tombstone is installed, deletes all tracked pair documents and guards.</summary>
    internal static Task<RedisResult> DeleteAllPairsAsync(IDatabase db, string tenant, string unit)
    {
        const string script = """
            if redis.call('EXISTS',KEYS[1])==0 then return redis.error_reply('projection-erasure-tombstone-required') end
            for _,key in ipairs(redis.call('SMEMBERS',KEYS[2])) do
                redis.call('DEL',key)
                redis.call('SREM',KEYS[3],key)
            end
            redis.call('SREM',KEYS[3],KEYS[2],KEYS[4])
            return redis.call('DEL',KEYS[2],KEYS[4])
            """;
        return db.ScriptEvaluateAsync(script,
            [SourcePublicationVisibility.Tombstone(tenant, unit), UnitInventory(tenant, unit), TenantIngestionOwnership.Key(tenant),
                GuardKey(tenant, string.Empty, unit, null, KeyFamily.RawVector) + ":documents"], []);
    }

    /// <summary>Removes legacy hashes only while their projection remains unversioned.</summary>
    internal static async Task<long> DeleteCompatibilityHashesAsync(IDatabase db, RedisKey[] keys)
    {
        if (keys.Length == 0)
        {
            return 0;
        }

        const string script = """
            local count=0
            for _,key in ipairs(KEYS) do
                if redis.call('HEXISTS',key,'projectionSourceVersion')==0 then
                    count=count+redis.call('DEL',key)
                end
            end
            return count
            """;
        return (long)await db.ScriptEvaluateAsync(script, keys, []).ConfigureAwait(false);
    }
}
