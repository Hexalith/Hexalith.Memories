// <copyright file="SourcePublicationVisibility.Revision.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Globalization;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Migration;
using StackExchange.Redis;

internal static partial class SourcePublicationVisibility
{
    private const string CheckRevisionWrite = RetrySyntax + "\n"
        + RedisProjectionFence.ValidateRawInventory + "\n" + """
        if not typeMatches(KEYS[2],'set') or not typeMatches(KEYS[4],'set') or not typeMatches(KEYS[5],'set')
            or not typeMatches(KEYS[8],'string') then return -2 end
        if ARGV[7]~='' then
            if ARGV[8]~='1' or ARGV[9]~='1' or redis.call('HGET',KEYS[10],ARGV[3])~=ARGV[7]
                or tonumber(redis.call('ZSCORE',ARGV[16],ARGV[3]))~=tonumber(ARGV[17])
                or not readable(KEYS[11],ARGV[11],caseId,ARGV[3],incoming) then return 0 end
        end
        local function matches(doc)
            return owned(doc,ARGV[14],ARGV[12],ARGV[11],ARGV[3],caseId,current,ARGV[15]=='1',false)
        end
        if ARGV[4]=='0' and ARGV[5]=='1' then
            local inventory=redis.call('GET',KEYS[6])
            if inventory and cjson.decode(inventory).admissionClosed then return -3 end
        end
        local managed=ARGV[4]=='1' or ARGV[6]=='1' or redis.call('EXISTS',KEYS[9])==1
        local nextDocs={}
        local nextCount=tonumber(ARGV[10])
        local count=redis.call('SCARD',KEYS[5])
        for i=12,11+nextCount do
            local doc=KEYS[i]
            if not matches(doc) then return -2 end
            nextDocs[doc]=true
            if managed and redis.call('SISMEMBER',KEYS[5],doc)==0 then count=count+1 end
        end
        if redis.call('SCARD',KEYS[2])>4096 then return -2 end
        local previous=redis.call('SMEMBERS',KEYS[2])
        if ARGV[15]=='1' and not completeRaw(guard,KEYS[2],KEYS[4],KEYS[5],ARGV[14]) then return -2 end
        for _,doc in ipairs(previous) do
            if not matches(doc) then return -2 end
            if current and (redis.call('EXISTS',doc)==0 or redis.call('SISMEMBER',KEYS[4],doc)==0
                or (managed and redis.call('SISMEMBER',KEYS[5],doc)==0)) then return -2 end
            if not nextDocs[doc] and redis.call('SISMEMBER',KEYS[5],doc)==1 then count=count-1 end
        end
        if duplicate then return 2 end
        if count>4096 then return -3 end
        """;

    private const string ReplaceRevision = """
        local registry=KEYS[13+nextCount]
        for _,doc in ipairs(previous) do
            if not nextDocs[doc] then
                redis.call('DEL',doc)
                redis.call('SREM',KEYS[2],doc)
                redis.call('SREM',KEYS[4],doc)
                redis.call('SREM',KEYS[5],doc)
                redis.call('SREM',registry,doc)
            end
        end
        local cursor=18
        for i=12,11+nextCount do
            local doc=KEYS[i]
            local visible=redis.call('HGET',doc,'publicationVisible')
            redis.call('DEL',doc)
            local fieldCount=tonumber(ARGV[cursor])
            redis.call('HSET',doc,unpack(ARGV,cursor+1,cursor+fieldCount))
            cursor=cursor+fieldCount+1
            local projectionKey=ARGV[12]
            local chunk=redis.call('HGET',doc,'chunkSequence')
            if chunk then projectionKey=projectionKey..':'..chunk end
            redis.call('HSET',doc,'projectionSourceVersion',incoming,'schemaGeneration',ARGV[8],
                'embeddingConfigurationEpoch',ARGV[9],'projectionKey',projectionKey)
            if ARGV[6]=='1' then
                visible='0'
            elseif ARGV[5]=='1' and redis.call('EXISTS',KEYS[7])==1 then
                if redis.call('GET',KEYS[8])==ARGV[3] then visible='1' else visible='0' end
            elseif managed and not visible then
                if ARGV[4]=='1' then visible='0' else visible='1' end
            end
            if visible then redis.call('HSET',doc,'publicationVisible',visible) end
            if managed then redis.call('SADD',KEYS[5],doc) end
            redis.call('SADD',KEYS[2],doc)
            redis.call('SADD',KEYS[4],doc)
        end
        redis.call('SADD',KEYS[4],KEYS[1],KEYS[2],KEYS[5])
        redis.call('HSET',KEYS[1],'sourceVersion',incoming,'caseId',caseId,'compensated','0',
            'tenantId',ARGV[11],'memoryUnitId',ARGV[3],'projectionKey',ARGV[12],'base',ARGV[14],'publication',KEYS[5],
            'publicationTracked',managed and '1' or '0','documentCount',nextCount)
        local activityAt=ARGV[13]
        if activityAt~='' then
            local metadata=KEYS[12+nextCount]
            local observed=redis.pcall('HGET',metadata,'lastActivityAt')
            if not observed or (type(observed)=='string' and
                (not string.match(observed,'^[0-9]+$') or #observed<#activityAt or (#observed==#activityAt and observed<activityAt))) then
                redis.pcall('HSET',metadata,'lastActivityAt',activityAt)
            end
        end
        return 1
        """;

    /// <summary>Gets the publication inventory for the requested pair.</summary>
    internal static string Keys(string tenant, string caseId, string unit, ProjectionRevision revision)
        => revision.IsInitialPair ? Keys(tenant, unit)
            : IndexSchemaDefinitions.BuildPairProjectionKey(tenant, caseId, unit, revision, KeyFamily.Syntactic) + ":publication-keys";

    /// <summary>Replaces all documents belonging to one revision, including the complete raw chunk set.</summary>
    internal static async Task WriteRevisionAsync(
        IDatabase db, string tenant, string caseId, string unit, ProjectionRevision revision, KeyFamily family,
        IReadOnlyList<(string Key, HashEntry[] Entries)> documents, bool tracked, string? sourceUri = null,
        EmbeddingMigrationWriteAuthority? migrationAuthority = null, string? expectedRetryPayload = null,
        DateTimeOffset? activityAt = null, CancellationToken token = default)
    {
        CancellationToken effectiveToken = token.CanBeCanceled ? token : ActivityAuthority.Token;
        string version = RedisProjectionFence.Version(revision);
        string projectionKey = ProjectionDocumentKey.Build(family.Tag, tenant, caseId, unit, revision.SchemaGeneration, revision.EmbeddingConfigurationEpoch)
            ?? throw new ArgumentException("projection-document-identity-invalid", nameof(revision));
        if (documents.Count is 0 or > KeyCapacity || documents.Select(document => document.Key).Distinct(StringComparer.Ordinal).Count() != documents.Count)
        {
            throw new InvalidOperationException("projection-document-set-invalid");
        }

        string syntacticKey = IndexSchemaDefinitions.BuildSyntacticKey(tenant, caseId, unit, revision);
        if (revision.IsInitialPair && string.IsNullOrWhiteSpace(sourceUri))
        {
            ActivityAuthority.Checkpoint();
            effectiveToken.ThrowIfCancellationRequested();
            RedisValue[] scope = await db.HashGetAsync(syntacticKey, ["caseId", "sourceUri"])
                .WaitAsync(effectiveToken).ConfigureAwait(false);
            if (scope is { Length: 2 } && scope[0] == caseId)
            {
                sourceUri = scope[1];
            }
        }

        bool scoped = revision.IsInitialPair && !string.IsNullOrWhiteSpace(sourceUri);
        if (scoped)
        {
            IngestionIdentityGuard.Scope(tenant, sourceUri!);
        }

        string guard = RedisProjectionFence.GuardKey(tenant, caseId, unit, revision, family);
        string? activityTicks = revision.IsInitialPair ? activityAt?.UtcDateTime.Ticks.ToString(CultureInfo.InvariantCulture) : null;
        RedisKey[] keys =
        [
            guard, guard + ":documents", Tombstone(tenant, unit), RedisProjectionFence.UnitInventory(tenant, unit), Keys(tenant, caseId, unit, revision),
            scoped ? SourceInventoryStore.BuildKey(tenant, sourceUri!) : "__unused-source-inventory",
            scoped ? RefreshPublicationStore.ManagedSourceKey(tenant, sourceUri!) : "__unused-managed-source",
            scoped ? Activities.Ingestion.DedupKeyBuilder.BuildKey(tenant, caseId, sourceUri!) : "__unused-source-pointer",
            revision.IsInitialPair ? KeyProvenance(tenant, unit) : "__unused-publication-provenance",
            expectedRetryPayload is null ? "__unused-retry-payload" : NaturalLanguage.FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant),
            expectedRetryPayload is null ? "__unused-retry-unit" : syntacticKey,
            .. documents.Select(document => (RedisKey)document.Key),
            activityTicks is null ? "__unused-tenant-activity" : tenant + ":metadata",
        ];
        List<RedisValue> args =
        [
            version, caseId, unit, tracked ? "1" : "0", scoped ? "1" : "0",
            revision.IsInitialPair ? "0" : "1", expectedRetryPayload ?? string.Empty,
            revision.SchemaGeneration.ToString(CultureInfo.InvariantCulture),
            revision.EmbeddingConfigurationEpoch.ToString(CultureInfo.InvariantCulture), documents.Count, tenant, projectionKey,
            activityTicks ?? string.Empty, RedisProjectionFence.DocumentRoot(tenant, caseId, unit, revision, family),
            family == KeyFamily.RawVector ? "1" : "0",
            NaturalLanguage.FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant),
            expectedRetryPayload is null ? RedisValue.EmptyString
                : NaturalLanguage.FailedNaturalLanguageEmbeddingRegistry.TryDeserialize(expectedRetryPayload)?.QueuedAtTicks
                    ?? throw new NaturalLanguage.RetryPublicationRejectedException(),
        ];
        foreach (var (_, entries) in documents)
        {
            HashEntry[] fields = entries.Where(entry => entry.Name != Field).ToArray();
            args.Add(fields.Length * 2);
            foreach (HashEntry field in fields)
            {
                args.Add(field.Name);
                args.Add(field.Value);
            }
        }

        if (migrationAuthority is not null)
        {
            args.Add(migrationAuthority.Status ?? string.Empty);
            args.Add(migrationAuthority.Version ?? string.Empty);
            args.Add(migrationAuthority.Exists ? 1 : 0);
        }

        RedisResult result;
        const string tombstoneCheck = "if redis.call('EXISTS',KEYS[3])==1 then return 0 end";
        try
        {
            ActivityAuthority.Checkpoint();
            effectiveToken.ThrowIfCancellationRequested();
            result = await TenantIngestionOwnership.WriteAsync(db, tenant, ReplaceRevision, keys, [.. args],
                token: effectiveToken,
                precondition: (migrationAuthority is null ? string.Empty : RecoveryGuard + "\n")
                    + tombstoneCheck + "\nlocal guard=KEYS[1]\n" + RedisProjectionFence.ValidateDocument + "\n" + RedisProjectionFence.Guard + "\n" + CheckRevisionWrite,
                projectionCase: caseId,
                readOnlyKey: migrationAuthority is null ? (RedisKey?)null : (RedisKey)EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant)).ConfigureAwait(false);
        }
        catch (RedisServerException exception) when (exception.Message.EndsWith("embedding-migration-phase-changed", StringComparison.Ordinal))
        {
            throw new EmbeddingMigrationWriteBlockedException(tenant);
        }

        if ((long)result is not (1 or 2))
        {
            if (expectedRetryPayload is not null && (long)result == 0)
            {
                throw new NaturalLanguage.RetryPublicationRejectedException();
            }

            throw new InvalidOperationException("source-publication-write-fenced-or-full");
        }
    }
}
