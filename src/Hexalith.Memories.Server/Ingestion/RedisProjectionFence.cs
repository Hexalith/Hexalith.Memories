// <copyright file="RedisProjectionFence.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Globalization;
using System.Text.RegularExpressions;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.NaturalLanguage;
using StackExchange.Redis;

/// <summary>Shared Redis revision checks and the exact inventory needed for pair-independent unit erasure.</summary>
internal static class RedisProjectionFence
{
    /// <summary>Maximum number of independent units checked or erased concurrently for a case.</summary>
    internal const int ErasureBatchSize = 16;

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
                local ok,value=pcall(cjson.decode,json)
                return ok and type(value)=='table' and value.tenantId==tenant and value.memoryUnitId==unit and value.caseId==caseId
                    and value.projectionKey==token and string.match(json,'"sourceVersion":([0-9]+)')==version
            end
            if not typeMatches(doc,'hash') then return false end
            local fields=redis.call('HMGET',doc,'tenantId','memoryUnitId','id','caseId','projectionSourceVersion','projectionKey','chunkSequence')
            if fields[1]~=tenant or (fields[2] or fields[3])~=unit or (fields[3] and fields[3]~=unit)
                or fields[4]~=caseId then return false end
            if suffix~='' and ':'..(fields[7] or '')~=suffix then return false end
            if not fields[5] then return not version and not fields[6] end
            return fields[5]==version and fields[6]==token..suffix
        end
        """;

    // A raw revision owns one complete set, including when a compensated guard has no remaining documents.
    internal const string ValidateRawInventory = """
        local function completeRaw(guard,documents,inventory,publication,base)
            local state=redis.call('HMGET',guard,'sourceVersion','compensated','documentCount','publicationTracked')
            local size=redis.call('SCARD',documents)
            if state[1] then
                if state[2]=='1' then
                    if size~=0 then return false end
                elseif state[2]~='0' or size==0 or state[3]~=tostring(size) then return false end
            end
            for _,index in ipairs({inventory,publication}) do
                for _,key in ipairs(redis.call('SMEMBERS',index)) do
                    if (key==base or (string.sub(key,1,#base)==base and string.match(string.sub(key,#base+1),'^:[0-9]+$')))
                        and redis.call('EXISTS',key)==1 and redis.call('SISMEMBER',documents,key)==0 then return false end
                end
            end
            if state[1] then
                for _,key in ipairs(redis.call('SMEMBERS',documents)) do
                    if redis.call('EXISTS',key)==0 or redis.call('SISMEMBER',inventory,key)==0
                        or (state[4]=='1' and redis.call('SISMEMBER',publication,key)==0) then return false end
                end
            end
            return true
        end
        """;

    internal static string GuardKey(string tenant, string caseId, string unit, ProjectionRevision? revision, KeyFamily family)
        => revision is null or { IsInitialPair: true }
            ? IndexSchemaDefinitions.ProjectionRevisionPrefix(tenant) + family.Tag + ":" + unit
            : IndexSchemaDefinitions.BuildPairProjectionKey(tenant, caseId, unit, revision, family) + ":revision";

    internal static string UnitInventory(string tenant, string unit) => IndexSchemaDefinitions.ProjectionInventoryPrefix(tenant) + unit;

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
        const string script = ValidateDocument + "\n" + ValidateRawInventory + "\n" + """
            local observed=redis.call('HMGET',KEYS[1],'sourceVersion','caseId','tenantId','memoryUnitId','base',
                'projectionKey','compensated','publication','publicationTracked','documentCount')
            if observed[1]~=ARGV[1] or observed[2]~=ARGV[2] then return 0 end
            if observed[3]~=ARGV[3] or observed[4]~=ARGV[4] or observed[5]~=ARGV[5] or observed[6]~=ARGV[6]
                or (ARGV[8]=='0' and (observed[8]~=KEYS[3] or (observed[9]~='0' and observed[9]~='1'))) then
                return redis.error_reply('projection-guard-owner-invalid')
            end
            for i=2,5 do
                if not typeMatches(KEYS[i],'set') then return redis.error_reply('projection-inventory-invalid') end
            end
            if ARGV[7]=='1' and not completeRaw(KEYS[1],KEYS[2],KEYS[4],KEYS[3],ARGV[5]) then
                return redis.error_reply('projection-raw-inventory-incomplete')
            end
            local documents=redis.call('SMEMBERS',KEYS[2])
            if ARGV[7]=='0' then
                local root=ARGV[5]
                if observed[7]=='1' and #documents==0 and redis.call('EXISTS',root)==0 then return 0 end
                if observed[7]~='0' or #documents~=1 or documents[1]~=root or redis.call('EXISTS',root)==0
                    or redis.call('SISMEMBER',KEYS[4],root)==0 or redis.call('SISMEMBER',KEYS[5],root)==0
                    or redis.call('SISMEMBER',KEYS[4],KEYS[1])==0 or redis.call('SISMEMBER',KEYS[4],KEYS[2])==0
                    or (ARGV[8]=='0' and observed[10]~='1')
                    or (observed[9]=='1' and redis.call('SISMEMBER',KEYS[3],root)==0) then
                    return redis.error_reply('projection-single-inventory-incomplete')
                end
            end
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
            return await db.SetContainsAsync(TenantIngestionOwnership.Key(tenant), inventory).WaitAsync(token).ConfigureAwait(false)
                ? false : null;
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

    /// <summary>Identifies the exact failure claim without persisting its payload in deletion workflow history.</summary>
    internal static string FailureDigest(string snapshot)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(snapshot)));

    /// <summary>
    /// Reads the independent sibling and legacy chunk witnesses once per case operation.
    /// Writers atomically retain new documents in the unit inventory, which is always
    /// checked again at the fence and erase turns. A disappearing witness is rechecked too.
    /// </summary>
    internal static async Task<ILookup<string, RedisValue>?> ReadCaseRegistryAsync(IDatabase db, string tenant, int units, CancellationToken token)
    {
        if (units < 2) { return null; }
        string registry = TenantIngestionOwnership.Key(tenant);
        long count = await db.SetLengthAsync(registry).WaitAsync(token).ConfigureAwait(false);
        if (count > TenantIngestionOwnership.Capacity) { throw new InvalidOperationException("tenant-ingestion-ownership-capacity"); }
        string pair = IndexSchemaDefinitions.PairProjectionPrefix(tenant);
        string raw = IndexSchemaDefinitions.GetSemanticKeyPrefix(tenant);
        HashSet<(string Unit, RedisValue Key)> witnesses = [];
        if (count > 0)
        {
            await foreach (RedisValue key in db.SetScanAsync(registry, pageSize: 256).WithCancellation(token).ConfigureAwait(false))
            {
                string address = key.ToString();
                if (address.StartsWith(pair, StringComparison.Ordinal))
                {
                    Match match = Regex.Match(address[pair.Length..], "u[A-Z0-9]+u([A-Z0-9]+)u[1-9][0-9]*u[1-9][0-9]*");
                    if (match.Success) { witnesses.Add((match.Groups[1].Value, key)); }
                }
                else if (address.StartsWith(raw, StringComparison.Ordinal))
                {
                    int delimiter = address.LastIndexOf(':');
                    if (delimiter > raw.Length && delimiter < address.Length - 1 && address[(delimiter + 1)..].All(char.IsAsciiDigit))
                    {
                        witnesses.Add((address[raw.Length..delimiter], key));
                    }
                }
                if (witnesses.Count > TenantIngestionOwnership.Capacity) { throw new InvalidOperationException("tenant-ingestion-ownership-capacity"); }
            }
        }
        return witnesses.ToLookup(item => item.Unit, item => item.Key, StringComparer.Ordinal);
    }

    /// <summary>Deletes the complete, case-verified pair inventory and any remaining compatibility addresses.</summary>
    internal static Task<RedisResult> DeleteAllPairsAsync(IDatabase db, string tenant, string caseId, string unit, RedisKey[] semanticKeys, string? failureProof = null,
        ILookup<string, RedisValue>? registry = null, CancellationToken token = default)
        => VerifyInventoryAsync(db, tenant, caseId, unit, eraseKeys: semanticKeys, failureProof: failureProof, registry: registry, token: token);

    /// <summary>Checks ownership at preflight, atomic fence installation and final atomic erasure.</summary>
    internal static async Task<RedisResult> VerifyInventoryAsync(IDatabase db, string tenant, string caseId, string unit,
        bool installFence = false, RedisKey[]? eraseKeys = null, RedisValue[]? retryProof = null,
        (RedisKey Inventory, RedisValue Snapshot, RedisValue Authority)? unscheduled = null, RedisValue[]? producerProof = null,
        bool requireStub = false, string? failureProof = null, bool observeFailure = false,
        ILookup<string, RedisValue>? registry = null, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        const string script = ValidateDocument + "\n" + FailedUnitsRegistry.CombineClaims + "\n" + FailedNaturalLanguageEmbeddingRegistry.RetryErasureProof + "\n" + """
            local fileMember=table.remove(ARGV)
            local fileIndex=table.remove(ARGV)
            if redis.call('ZSCORE',fileIndex,fileMember) and ARGV[21]=='' then
                return redis.error_reply('unit-ownership-producer-conflict')
            end
            local caseId=ARGV[18]
            local function matchesEvidence(key,expected)
                local value=redis.call('GET',key)
                return (not value and expected=='') or (expected~='' and value==expected)
            end
            if not matchesEvidence(KEYS[6],ARGV[19]) or not matchesEvidence(KEYS[5],ARGV[20])
                or not matchesEvidence(KEYS[8],ARGV[21]) then return redis.error_reply('unit-ownership-producer-conflict') end
            local fence=redis.call('GET',KEYS[1])
            if fence and fence~='1' and fence~='case:'..caseId then return redis.error_reply('projection-erasure-owner-invalid') end
            if ARGV[17]=='erase' and fence~='case:'..caseId then return redis.error_reply('projection-erasure-tombstone-required') end
            if not typeMatches(KEYS[3],'set') then return redis.error_reply('projection-registry-invalid') end
            local members=redis.call('SMEMBERS',KEYS[2])
            local function registered(key)
                return redis.call('SISMEMBER',KEYS[3],key)==1
            end
            if registered(KEYS[2])~=(#members>0) then return redis.error_reply('projection-unit-inventory-incomplete') end
            local function retained(key)
                return registered(key) and redis.call('SISMEMBER',KEYS[2],key)==1
            end
            local allowed={}
            local function validate(key)
                local g=redis.call('HMGET',key,'tenantId','caseId','memoryUnitId','sourceVersion','projectionKey','base','publication',
                    'compensated','documentCount','publicationTracked')
                if not g[4] then return true end
                if g[1]~=ARGV[1] or g[3]~=ARGV[2] or g[2]~=caseId or not g[5] then return false end
                local tag=string.match(g[5],'^([^u]+)u')
                local schema,epoch=string.match(g[5],'u([1-9][0-9]*)u([1-9][0-9]*)$')
                if not tag or not schema then return false end
                local suffix='u'..g[1]..'u'..g[2]..'u'..g[3]..'u'..schema..'u'..epoch
                if g[5]~=tag..suffix then return false end
                local initial=schema=='1' and epoch=='1'
                for i=5,14,3 do
                    if tag==ARGV[i] then
                        local base=initial and ARGV[i+1] or ARGV[3]..g[5]
                        if key~=(initial and ARGV[i+2] or base..':revision') or g[6]~=base then return false end
                        local documents=key..':documents'
                        if not retained(key) or not retained(documents) or not typeMatches(documents,'set') then return false end
                        local count=redis.call('SCARD',documents)
                        if g[8]=='1' then
                            if count~=0 or redis.call('EXISTS',base)==1 then return false end
                        elseif g[8]~='0' or count==0 or g[9]~=tostring(count) or (tag~=ARGV[8] and count~=1) then
                            return false
                        end
                        allowed[key]=true
                        allowed[documents]=true
                        if tag~=ARGV[14] then
                            local pub=initial and ARGV[4] or ARGV[3]..ARGV[5]..suffix..':publication-keys'
                            if g[7]~=pub or not retained(pub) or not typeMatches(pub,'set')
                                or (g[10]~='1' and g[10]~='0') then return false end
                            allowed[pub]=true
                        end
                        for _,doc in ipairs(redis.call('SMEMBERS',documents)) do
                            if not retained(doc) or redis.call('EXISTS',doc)==0
                                or (g[10]=='1' and redis.call('SISMEMBER',g[7],doc)==0)
                                or not owned(doc,base,g[5],g[1],g[3],g[2],g[4],tag==ARGV[8],tag==ARGV[14]) then return false end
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
            -- A whole sibling family may have disappeared from the unit index. The
            -- bounded tenant registry independently retains its physical addresses.
            local history=#members>0 or redis.call('EXISTS',KEYS[4],KEYS[5],KEYS[6],KEYS[7],ARGV[4],ARGV[6],ARGV[9],ARGV[12],ARGV[15])>0
            local chunks={}
            local function collectChunk(key)
                if string.sub(key,1,#ARGV[9])==ARGV[9] and string.match(string.sub(key,#ARGV[9]+1),'^:[0-9]+$') then
                    chunks[key]=true
                    history=true
                end
            end
            history=history or registered(ARGV[4]) or registered(KEYS[5])
            local size=tonumber(table.remove(ARGV))
            local witnesses={}
            if size<0 then
                witnesses=redis.call('SMEMBERS',KEYS[3])
            else
                for i=1,size do
                    local key=table.remove(ARGV)
                    if registered(key) then witnesses[#witnesses+1]=key end
                end
            end
            for _,key in ipairs(witnesses) do
                collectChunk(key)
                if string.sub(key,1,#ARGV[3])==ARGV[3] and string.match(key,'u[A-Z0-9]+u([A-Z0-9]+)u[1-9][0-9]*u[1-9][0-9]*')==ARGV[2]
                    and not allowed[key] then return redis.error_reply('projection-sibling-inventory-incomplete') end
            end
            for i=7,16,3 do
                if redis.call('EXISTS',ARGV[i])==1 and not allowed[ARGV[i]] then
                    return redis.error_reply('projection-guard-inventory-incomplete')
                end
            end
            local syntactic=redis.call('HMGET',ARGV[6],'tenantId','id','caseId','memoryUnitId')
            if (syntactic[1] and syntactic[1]~=ARGV[1]) or (syntactic[2] and syntactic[2]~=ARGV[2])
                or (redis.call('EXISTS',ARGV[6])==1 and syntactic[3]~=caseId) or (syntactic[4] and syntactic[4]~=ARGV[2]) then
                return redis.error_reply('projection-syntactic-owner-invalid')
            end
            local source=redis.call('GET',ARGV[15])
            if source then
                local stored=cjson.decode(source)
                if stored.tenantId~=ARGV[1] or stored.memoryUnitId~=ARGV[2] or stored.caseId~=caseId then
                    return redis.error_reply('projection-artifact-owner-invalid')
                end
            end
            -- Exact legacy NL and raw names overlap. Never remove a foreign unit.
            local semantic={}
            local function checkVector(key)
                if redis.call('EXISTS',key)==0 then return true end
                local owner=redis.call('HMGET',key,'tenantId','memoryUnitId','caseId')
                if not owner[2] or owner[2]=='' or (owner[1] and owner[1]~=ARGV[1]) then return false end
                if owner[2]==ARGV[2] then
                    if owner[3]~=caseId then return false end
                    semantic[key]=true
                    return true
                end
                -- Permit only an actual raw/legacy namespace overlap. A
                -- mismatched unit field on an exact address is not proof.
                return (key==KEYS[7] and owner[2]=='nl:'..ARGV[2])
                    or (key==ARGV[9] and ARGV[2]=='nl:'..owner[2])
            end
            for _,key in ipairs({ARGV[9],ARGV[12],KEYS[7]}) do
                if not checkVector(key) then return redis.error_reply('projection-vector-owner-invalid') end
            end
            -- Untracked compatibility writes retain the raw set even when
            -- they have no publication inventory or syntactic row.
            for _,key in ipairs(redis.call('SMEMBERS',KEYS[4])) do collectChunk(key) end
            for _,key in ipairs(redis.call('SMEMBERS',ARGV[4])) do collectChunk(key) end
            for key,_ in pairs(chunks) do
                if not checkVector(key) then return redis.error_reply('projection-vector-owner-invalid') end
            end
            -- The hash and case index form a single claim. Compare every field,
            -- including the restoration ID, and the original sorted-set score.
            local failure,index=ARGV[25],ARGV[26]
            local claimed=ARGV[1]..':failed-unit-claim:'..ARGV[2]
            local score=redis.call('ZSCORE',index,ARGV[2])
            local fields=redis.call('HKEYS',failure)
            local snapshot=''
            if #fields>0 or score then
                local owner=redis.call('HMGET',failure,'tenantId','caseId','memoryUnitId','id')
                if not score or owner[1]~=ARGV[1] or owner[2]~=caseId or (owner[3] and owner[3]~=ARGV[2])
                    or (owner[4] and owner[4]~=ARGV[2]) then
                    return redis.error_reply('failed-unit-erasure-owner-invalid')
                end
                table.sort(fields)
                local values={score}
                for _,field in ipairs(fields) do
                    values[#values+1]=field
                    values[#values+1]=redis.call('HGET',failure,field)
                end
                snapshot=cjson.encode(values)
            end
            if redis.call('EXISTS',claimed)==1 then
                if ARGV[21]=='' then return redis.error_reply('unit-ownership-producer-conflict') end
                if not registered(claimed) then
                    return redis.error_reply('failed-unit-erasure-owner-invalid')
                end
                snapshot=combineClaims(redis.call('GET',claimed),snapshot)
            end
            if ARGV[27]=='stub' and (history or ARGV[21]~='' or snapshot~='' or #observeRetries(ARGV[2])>0
                or redis.call('EXISTS',KEYS[9],KEYS[10])>0 or redis.call('SISMEMBER',KEYS[11],ARGV[2])==1) then
                return redis.error_reply('projection-graph-reference-history')
            end
            -- A freshly issued file reserves its unit before candidate registration.
            -- Only that exact, independently bound issuer may seal an empty
            -- projection inventory when case erasure wins the race.
            local sealEmpty=false
            if ARGV[22]=='terminal' and ARGV[19]~='' and ARGV[20]=='' and ARGV[21]~=''
                and redis.call('ZSCORE',fileIndex,fileMember) then
                local issuer=cjson.decode(ARGV[19])
                if issuer.Kind=='issued-canonical-v3' or issuer.Kind=='issued-v2' then
                    if not registered(KEYS[5]) or #members~=0 or next(chunks)~=nil
                        or redis.call('EXISTS',KEYS[4],KEYS[7],ARGV[4],ARGV[6],ARGV[9],ARGV[12],ARGV[15])~=0 then
                        return redis.error_reply('source-publication-existing-candidate')
                    end
                    sealEmpty=true
                end
            end
            if ARGV[17]=='observe' then return snapshot end
            if ARGV[17]=='fence' then
                -- The source was closed before dispatch. Retain the producer proof and
                -- refuse any independent evidence of materialized output, including
                -- the ambiguous legacy NL address unless owned by a different unit.
                if ARGV[22]=='unscheduled' then
                    if redis.call('GET',KEYS[9])~=ARGV[23] or redis.call('GET',KEYS[6])~=ARGV[24]
                        or redis.call('EXISTS',ARGV[6],ARGV[15],KEYS[2],ARGV[4],KEYS[4],KEYS[5])~=0
                        or next(semantic)~=nil then
                        return redis.error_reply('source-inventory-unscheduled-output-reconciliation-required')
                    end
                end
                if not retriesMatch(ARGV[2],29) then return redis.error_reply('nl-retry-payload-changed-during-erasure') end
                if snapshot~=ARGV[28] then return redis.error_reply('failed-unit-changed-during-erasure') end
                if sealEmpty then redis.call('SET',KEYS[5],ARGV[19]) end
                redis.call('SET',KEYS[1],'case:'..caseId)
                -- Keep the exact payload proof until Dapr confirms physical
                -- absence. The tombstone now prevents claim and replacement.
            end
            if ARGV[17]~='erase' then return history and 1 or 0 end
            -- An empty compatibility list is reserved for a graph-only endpoint.
            if #KEYS==8 and history then return redis.error_reply('projection-erasure-history-changed') end
            for i=9,#KEYS do
                if not checkVector(KEYS[i]) then return redis.error_reply('projection-vector-owner-invalid') end
            end
            -- Terminal erasure consumes the discovery evidence, never compensation.
            if snapshot~=ARGV[28] then return redis.error_reply('failed-unit-changed-during-erasure') end
            if snapshot~='' then
                redis.call('ZREM',index,ARGV[2])
                redis.call('DEL',failure,claimed)
                redis.call('SREM',KEYS[3],failure,claimed)
                if redis.call('EXISTS',index)==0 then redis.call('SREM',KEYS[3],index) end
            end
            local candidates,delivery=ARGV[29],ARGV[30]
            redis.call('ZREM',fileIndex,fileMember)
            redis.call('SREM',candidates,ARGV[2])
            if redis.call('EXISTS',candidates)==0 then redis.call('SREM',KEYS[3],candidates) end
            redis.call('DEL',delivery)
            redis.call('SREM',KEYS[3],delivery)
            for key,_ in pairs(semantic) do redis.call('DEL',key) end
            for key,_ in pairs(allowed) do
                redis.call('DEL',key)
                redis.call('SREM',KEYS[3],key)
            end
            redis.call('SREM',KEYS[3],KEYS[2],KEYS[4])
            local deleted=redis.call('DEL',KEYS[2],KEYS[4],ARGV[15],ARGV[6])
            -- Retire spent document reservations only after exact physical absence.
            -- Leave producer authority, provenance and terminal markers intact.
            for _,key in ipairs({ARGV[6],ARGV[9],ARGV[12]}) do
                if redis.call('EXISTS',key)==0 then redis.call('SREM',KEYS[3],key) end
            end
            return deleted
            """;
        List<RedisValue> args = [tenant, unit, IndexSchemaDefinitions.PairProjectionPrefix(tenant), SourcePublicationVisibility.Keys(tenant, unit)];
        // Supply the trusted initial addresses and family tags independently of the stored inventory.
        foreach (KeyFamily family in new[] { KeyFamily.Syntactic, KeyFamily.RawVector, KeyFamily.NaturalLanguageVector, KeyFamily.SourceArtifact })
        {
            args.Add(family.Tag);
            args.Add(DocumentRoot(tenant, string.Empty, unit, new(1, 1, 1), family));
            args.Add(GuardKey(tenant, string.Empty, unit, null, family));
        }

        CancellationToken effectiveToken = token.CanBeCanceled ? token : ActivityAuthority.Token;
        args.Add(eraseKeys is not null ? "erase" : installFence ? "fence" : observeFailure ? "observe" : "inspect");
        args.Add(caseId);
        if (producerProof is not null)
        {
            args.AddRange(producerProof);
        }
        else
        {
            ActivityAuthority.Checkpoint();
            effectiveToken.ThrowIfCancellationRequested();
            args.AddRange(await UnitOwnershipAuthority.ObserveErasureAsync(db, tenant, caseId, unit, unscheduled?.Authority ?? default)
                .WaitAsync(effectiveToken).ConfigureAwait(false));
        }
        List<RedisKey> extra = [];
        if (unscheduled is { } source)
        {
            extra.Add(source.Inventory);
            args.AddRange(["unscheduled", source.Snapshot, source.Authority]);
        }
        else
        {
            args.AddRange(["terminal", "", ""]);
        }

        args.AddRange([PersistFailedUnitActivity.BuildHashKey(tenant, unit), PersistFailedUnitActivity.BuildSortedSetKey(tenant, caseId),
            requireStub ? "stub" : "unit", failureProof ?? string.Empty]);
        if (requireStub)
        {
            // The retry proof addresses its keys from the end of KEYS. Keep these before it.
            extra.AddRange([WorkflowPayloadLedger.Key(tenant, unit), WorkflowPayloadLedger.PendingKey(tenant, unit),
                TenantIngestionOwnership.PayloadUnits(tenant)]);
        }
        if (installFence || requireStub)
        {
            extra.AddRange(FailedNaturalLanguageEmbeddingRegistry.RetryKeys(tenant));
            args.AddRange(retryProof ?? []);
        }

        if (eraseKeys is not null)
        {
            args.AddRange([SourceInventoryStore.RetryCandidates(tenant, caseId), PersistFailedUnitActivity.BuildDeliveryKey(tenant, unit)]);
        }
        RedisValue[]? witnesses = registry is null ? null : [.. registry[unit]];
        args.AddRange(witnesses ?? []);
        args.Add(witnesses?.Length ?? -1);
        args.AddRange([TenantIngestionOwnership.FileCandidates(tenant), TenantIngestionOwnership.ProjectionPrefix(caseId) + unit]);
        const string verifyWriters = TenantIngestionOwnership.CheckPendingGraphWrites + "\n" + """
            local candidates=table.remove(ARGV)
            if ARGV[21]=='' and redis.call('SISMEMBER',candidates,ARGV[2])==1 then
                return redis.error_reply('unit-ownership-producer-conflict')
            end
            """;
        if (installFence)
        {
            args.AddRange([SourceInventoryStore.RetryCandidates(tenant, caseId),
                TenantIngestionOwnership.Operations(tenant), TenantIngestionOwnership.ProjectionPrefix(caseId, unit)]);
        }
        ActivityAuthority.Checkpoint();
        effectiveToken.ThrowIfCancellationRequested();
        return await db.ScriptEvaluateAsync(installFence ? verifyWriters + "\n" + script : script,
            [SourcePublicationVisibility.Tombstone(tenant, unit), UnitInventory(tenant, unit), TenantIngestionOwnership.Key(tenant),
                GuardKey(tenant, string.Empty, unit, null, KeyFamily.RawVector) + ":documents",
                SourcePublicationVisibility.KeyProvenance(tenant, unit), UnitOwnershipAuthority.Key(tenant, unit),
                IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, unit), UnitOwnershipAuthority.ProducerScopeKey(tenant, unit),
                .. extra, .. eraseKeys ?? []], [.. args]).WaitAsync(effectiveToken).ConfigureAwait(false);
    }

    /// <summary>Removes legacy hashes only while their projection remains unversioned.</summary>
    internal static async Task<long> DeleteCompatibilityHashesAsync(IDatabase db, RedisKey[] keys, CancellationToken token = default)
    {
        if (keys.Length == 0)
        {
            return 0;
        }

        CancellationToken effectiveToken = token.CanBeCanceled ? token : ActivityAuthority.Token;
        ActivityAuthority.Checkpoint();
        effectiveToken.ThrowIfCancellationRequested();
        const string script = """
            local count=0
            for _,key in ipairs(KEYS) do
                if redis.call('HEXISTS',key,'projectionSourceVersion')==0 then
                    count=count+redis.call('DEL',key)
                end
            end
            return count
            """;
        return (long)await db.ScriptEvaluateAsync(script, keys, []).WaitAsync(effectiveToken).ConfigureAwait(false);
    }
}
