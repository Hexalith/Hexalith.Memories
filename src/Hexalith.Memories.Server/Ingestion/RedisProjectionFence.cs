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
        local recorded=redis.call('HMGET',guard,'sourceVersion','caseId','compensated')
        local current=recorded[1]
        if recorded[2] and recorded[2]~=caseId then return -2 end
        if current then
            if not string.match(current,'^[1-9][0-9]*$') or #current>19
                or (#current==19 and current>'9223372036854775807') then return -2 end
        end
        local duplicate=current and (incoming=='' or #incoming<#current or (#incoming==#current and incoming<current)
            or (incoming==current and recorded[3]~='1'))
        """;

    // Validate the actual owner, physical address and exact decimal sequence before
    // touching a set member. A set is an index, never deletion authority.
    internal const string ValidateDocument = """
        local function typeMatches(key,expected)
            local kind=redis.call('TYPE',key).ok
            return kind=='none' or kind==expected
        end
        local function owned(doc,base,token,tenant,unit,caseId,version,raw,artifact)
            local suffix=string.sub(doc,#base+1)
            if string.sub(doc,1,#base)~=base or (suffix~='' and (not raw or not string.match(suffix,'^:[0-9]+$'))) then return false end
            if redis.call('EXISTS',doc)==0 then return true end
            if artifact then
                if not typeMatches(doc,'string') then return false end
                local json=redis.call('GET',doc)
                local value=cjson.decode(json)
                return value.tenantId==tenant and value.memoryUnitId==unit and value.caseId==caseId
                    and value.projectionKey==token and string.match(json,'"sourceVersion":([0-9]+)')==version
            end
            if not typeMatches(doc,'hash') then return false end
            local fields=redis.call('HMGET',doc,'tenantId','memoryUnitId','id','caseId','projectionSourceVersion','projectionKey','chunkSequence')
            if fields[1]~=tenant or (fields[2] or fields[3])~=unit or fields[4]~=caseId then return false end
            if suffix~='' and ':'..(fields[7] or '')~=suffix then return false end
            if not fields[5] then return not version and not fields[6] end
            return fields[5]==version and fields[6]==token..suffix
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

    /// <summary>Resolves the exact document root before any raw chunk suffix.</summary>
    internal static string DocumentRoot(string tenant, string caseId, string unit, ProjectionRevision revision, KeyFamily family)
        => family == KeyFamily.Syntactic ? IndexSchemaDefinitions.BuildSyntacticKey(tenant, caseId, unit, revision)
            : family == KeyFamily.RawVector ? IndexSchemaDefinitions.BuildSemanticKey(tenant, caseId, unit, revision)
            : family == KeyFamily.NaturalLanguageVector ? IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, caseId, unit, revision)
            : family == KeyFamily.SourceArtifact ? DerivedStores.RedisDerivedStoreService.BuildSourceArtifactKey(tenant, caseId, unit, revision)
            : throw new ArgumentException("projection-document-family-invalid", nameof(family));

    /// <summary>Removes precisely the documents written by the compensated revision, retaining its high-water mark.</summary>
    internal static async Task<bool> CompensateAsync(
        IDatabase db, string tenant, string caseId, string unit, ProjectionRevision revision,
        KeyFamily family, string publicationKeys)
    {
        const string script = ValidateDocument + "\n" + """
            local observed=redis.call('HMGET',KEYS[1],'sourceVersion','caseId')
            if observed[1]~=ARGV[1] or observed[2]~=ARGV[2] then return 0 end
            for i=2,5 do
                if not typeMatches(KEYS[i],'set') then return redis.error_reply('projection-inventory-invalid') end
            end
            local documents=redis.call('SMEMBERS',KEYS[2])
            for _,doc in ipairs(documents) do
                if not owned(doc,ARGV[5],ARGV[6],ARGV[3],ARGV[4],ARGV[2],ARGV[1],ARGV[7]=='1',ARGV[8]=='1') then
                    return redis.error_reply('projection-document-owner-invalid')
                end
            end
            local count=0
            for _,doc in ipairs(documents) do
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
            [Version(revision), caseId, tenant, unit, DocumentRoot(tenant, caseId, unit, revision, family),
                ProjectionDocumentKey.Build(family.Tag, tenant, caseId, unit, revision.SchemaGeneration, revision.EmbeddingConfigurationEpoch)
                    ?? throw new ArgumentException("projection-document-identity-invalid", nameof(revision)),
                family == KeyFamily.RawVector ? "1" : "0", family == KeyFamily.SourceArtifact ? "1" : "0"]).ConfigureAwait(false) > 0;
    }

    /// <summary>Checks exact case ownership from a unit's tenant-owned projection inventory.</summary>
    internal static async Task<bool?> HasOwnedCaseAsync(IDatabase db, string tenant, string caseId, string unit, CancellationToken token = default)
    {
        string inventory = UnitInventory(tenant, unit);
        if (await db.SetLengthAsync(inventory).WaitAsync(token).ConfigureAwait(false) == 0)
        {
            return null;
        }

        const string script = """
            local found=false
            for _,key in ipairs(redis.call('SMEMBERS',KEYS[1])) do
                if redis.call('TYPE',key).ok=='hash' then
                    local scope=redis.call('HMGET',key,'caseId','sourceVersion','projectionSourceVersion','tenantId','memoryUnitId','id')
                    if scope[2] or scope[3] then
                        if scope[1]~=ARGV[1] or scope[4]~=ARGV[2] or (scope[5] or scope[6])~=ARGV[3] then return 0 end
                        found=true
                    end
                end
            end
            if found then return 1 end
            return -1
            """;
        long owner = (long)await db.ScriptEvaluateAsync(script, [inventory], [caseId, tenant, unit]).WaitAsync(token).ConfigureAwait(false);
        return owner switch { 1 => true, 0 => false, _ => null };
    }

    /// <summary>After the unit tombstone is installed, deletes all tracked pair documents and guards.</summary>
    internal static Task<RedisResult> DeleteAllPairsAsync(IDatabase db, string tenant, string unit)
        => VerifyInventoryAsync(db, tenant, unit, erase: true);

    /// <summary>Revalidates the physical ownership of each member before erasure and again at the final delete.</summary>
    internal static Task<RedisResult> VerifyInventoryAsync(IDatabase db, string tenant, string unit, bool erase = false)
    {
        const string script = ValidateDocument + "\n" + """
            if redis.call('EXISTS',KEYS[1])==0 then return redis.error_reply('projection-erasure-tombstone-required') end
            if not typeMatches(KEYS[3],'set') then return redis.error_reply('projection-registry-invalid') end
            local members=redis.call('SMEMBERS',KEYS[2])
            local allowed={}
            local function validate(key)
                local g=redis.call('HMGET',key,'tenantId','caseId','memoryUnitId','sourceVersion','projectionKey','base','publication')
                if not g[4] then return true end
                if g[1]~=ARGV[1] or g[3]~=ARGV[2] or not g[2] or not g[5] then return false end
                local tag=string.match(g[5],'^([^u]+)u')
                local schema,epoch=string.match(g[5],'u([1-9][0-9]*)u([1-9][0-9]*)$')
                if not tag or not schema then return false end
                local suffix='u'..g[1]..'u'..g[2]..'u'..g[3]..'u'..schema..'u'..epoch
                if g[5]~=tag..suffix then return false end
                local initial=schema=='1' and epoch=='1'
                for i=5,#ARGV-1,3 do
                    if tag==ARGV[i] then
                        local base=initial and ARGV[i+1] or ARGV[3]..g[5]
                        if key~=(initial and ARGV[i+2] or base..':revision') or g[6]~=base then return false end
                        local documents=key..':documents'
                        allowed[key]=true
                        allowed[documents]=true
                        if tag~=ARGV[14] then
                            local pub=initial and ARGV[4] or ARGV[3]..ARGV[5]..suffix..':publication-keys'
                            if g[7]~=pub or not typeMatches(pub,'set') then return false end
                            allowed[pub]=true
                        end
                        for _,doc in ipairs(redis.call('SMEMBERS',documents)) do
                            if not owned(doc,base,g[5],g[1],g[3],g[2],g[4],tag==ARGV[8],tag==ARGV[14]) then return false end
                            allowed[doc]=true
                        end
                        return true
                    end
                end
                return false
            end
            for _,key in ipairs(members) do
                if redis.call('TYPE',key).ok=='hash' and not validate(key) then
                    return redis.error_reply('projection-inventory-owner-invalid')
                end
            end
            for _,key in ipairs(members) do
                if not allowed[key] then return redis.error_reply('projection-inventory-member-invalid') end
            end
            local syntactic=redis.call('HMGET',ARGV[6],'tenantId','id')
            if (syntactic[1] and syntactic[1]~=ARGV[1]) or (syntactic[2] and syntactic[2]~=ARGV[2]) then
                return redis.error_reply('projection-syntactic-owner-invalid')
            end
            local source=redis.call('GET',ARGV[15])
            if source then
                local stored=cjson.decode(source)
                if stored.tenantId~=ARGV[1] or stored.memoryUnitId~=ARGV[2] then
                    return redis.error_reply('projection-artifact-owner-invalid')
                end
            end
            if ARGV[17]~='1' then return 1 end
            for key,_ in pairs(allowed) do
                redis.call('DEL',key)
                redis.call('SREM',KEYS[3],key)
            end
            redis.call('SREM',KEYS[3],KEYS[2],KEYS[4])
            return redis.call('DEL',KEYS[2],KEYS[4])
            """;
        List<RedisValue> args = [tenant, unit, IndexSchemaDefinitions.PairProjectionPrefix(tenant), SourcePublicationVisibility.Keys(tenant, unit)];
        // Supply the trusted initial addresses and family tags independently of the stored inventory.
        foreach (KeyFamily family in new[] { KeyFamily.Syntactic, KeyFamily.RawVector, KeyFamily.NaturalLanguageVector, KeyFamily.SourceArtifact })
        {
            args.Add(family.Tag);
            args.Add(DocumentRoot(tenant, string.Empty, unit, new(1, 1, 1), family));
            args.Add(GuardKey(tenant, string.Empty, unit, null, family));
        }

        args.Add(erase ? "1" : "0");
        return db.ScriptEvaluateAsync(script,
            [SourcePublicationVisibility.Tombstone(tenant, unit), UnitInventory(tenant, unit), TenantIngestionOwnership.Key(tenant),
                GuardKey(tenant, string.Empty, unit, null, KeyFamily.RawVector) + ":documents"], [.. args]);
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
