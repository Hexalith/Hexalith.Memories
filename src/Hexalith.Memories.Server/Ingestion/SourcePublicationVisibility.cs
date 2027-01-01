namespace Hexalith.Memories.Server.Ingestion;

using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Migration;
using StackExchange.Redis;

/// <summary>Atomic staged Redis writes, permanent unit tombstones and native search visibility.</summary>
internal static partial class SourcePublicationVisibility
{
    internal const string Field = "publicationVisible";
    internal const int KeyCapacity = 4096;

    /// <summary>Validates initial-pair ownership and exact decimal versions at the target, including retry writes.</summary>
    internal const string RetrySyntax = """
        local function readable(syntax,tenant,caseId,unit,version)
            if redis.call('TYPE',syntax).ok~='hash' then return false end
            local live=redis.call('HMGET',syntax,'tenantId','caseId','id','projectionSourceVersion',
                'schemaGeneration','embeddingConfigurationEpoch','memoryUnitId')
            if live[1]~=tenant or live[2]~=caseId or caseId=='' or live[3]~=unit or (live[7] and live[7]~=unit) then return false end
            if version=='' then return not live[4] and not live[5] and not live[6] and redis.call('HEXISTS',syntax,'projectionKey')==0 end
            return live[4]==version and live[5]=='1' and live[6]=='1'
        end
        """;

    private const string RecoveryGuard = """
        local expectedExists=tonumber(table.remove(ARGV))
        local expectedVersion=table.remove(ARGV)
        local expectedPhase=table.remove(ARGV)
        local observed=redis.call('HMGET',KEYS[#KEYS],'status','migrationVersion')
        local phase=observed[1] or ''
        local version=observed[2] or ''
        if phase=='recovering' or phase~=expectedPhase or version~=expectedVersion
            or redis.call('EXISTS',KEYS[#KEYS])~=expectedExists then
            return redis.error_reply('embedding-migration-phase-changed')
        end
        """;
    private const string Stage = """
        -- source-publication-write-v1
        if redis.call('EXISTS',KEYS[3]) == 1 then return 0 end
        if ARGV[1] == '0' and ARGV[3] == '1' then
            local inventory = redis.call('GET',KEYS[4])
            if inventory and cjson.decode(inventory).admissionClosed then return 0 end
        end
        local managed = ARGV[1] == '1' or redis.call('EXISTS',KEYS[7]) == 1
        if managed then
            if redis.call('SCARD',KEYS[2]) >= 4096 and redis.call('SISMEMBER',KEYS[2],KEYS[1]) == 0 then return 0 end
            local initial = '0'
            if ARGV[1] == '0' then initial = '1' end
            redis.call('HSETNX',KEYS[1],'publicationVisible',initial)
            redis.call('SADD',KEYS[2],KEYS[1])
        end
        redis.call('HSET',KEYS[1],unpack(ARGV,4))
        if KEYS[11]~='__unused-raw-projection-documents' then
            redis.call('SADD',KEYS[11],KEYS[1])
        end
        if ARGV[3] == '1' and redis.call('EXISTS',KEYS[5]) == 1 then
            local visible = '0'
            if redis.call('GET',KEYS[6]) == ARGV[2] then visible = '1' end
            redis.call('HSET',KEYS[1],'publicationVisible',visible)
        end
        -- Writers retain keys but cannot certify unknown prior coverage. Only the
        -- fresh admission/candidate CAS or explicit owner reconciliation grants it.
        return 1
        """;

    internal static string Keys(string tenant, string unit) => "publication-keys:" + tenant + ":" + unit;
    internal static string KeyProvenance(string tenant, string unit) => "publication-key-provenance:" + tenant + ":" + unit;
    internal static string Tombstone(string tenant, string unit) => "publication-tombstone:" + tenant + ":" + unit;

    internal static async Task<bool> WriteAsync(IDatabase db, string tenant, string unit, string key, HashEntry[] entries, bool tracked,
        string? caseId = null, string? sourceUri = null, string? expectedRetryPayload = null, EmbeddingMigrationWriteAuthority? migrationAuthority = null,
        KeyFamily? family = null, bool curated = false, CancellationToken token = default)
    {
        CancellationToken effectiveToken = token.CanBeCanceled ? token : ActivityAuthority.Token;
        IngestionIdentityGuard.Handle(unit);
        if (expectedRetryPayload is not null
            && (NaturalLanguage.FailedNaturalLanguageEmbeddingRegistry.TryDeserialize(expectedRetryPayload) is not { Revision: null } retry
                || !NaturalLanguage.FailedNaturalLanguageEmbeddingRegistry.HasQualifiedShape(expectedRetryPayload)
                || retry.TenantId != tenant || retry.MemoryUnitId != unit || retry.CaseId != caseId || string.IsNullOrWhiteSpace(caseId)
                || key != IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit)))
        {
            throw new NaturalLanguage.RetryPublicationRejectedException();
        }
        caseId ??= entries.FirstOrDefault(entry => entry.Name == "caseId").Value;
        if (!tracked && (string.IsNullOrWhiteSpace(sourceUri) || string.IsNullOrWhiteSpace(caseId)))
        {
            ActivityAuthority.Checkpoint();
            effectiveToken.ThrowIfCancellationRequested();
            RedisValue[] scope;
            try
            {
                scope = await db.HashGetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit), ["caseId", "sourceUri"])
                    .WaitAsync(effectiveToken).ConfigureAwait(false);
            }
            catch (RedisServerException error) when (expectedRetryPayload is not null && error.Message.StartsWith("WRONGTYPE", StringComparison.Ordinal))
            {
                throw new NaturalLanguage.RetryPublicationRejectedException();
            }
            if (scope is { Length: 2 })
            {
                caseId ??= scope[0];
                sourceUri = scope[1];
            }
        }
        bool scoped = !string.IsNullOrWhiteSpace(caseId) && !string.IsNullOrWhiteSpace(sourceUri);
        if (scoped) { IngestionIdentityGuard.Scope(tenant, sourceUri!); IngestionIdentityGuard.Handle(caseId!); }
        bool semantic = migrationAuthority is not null;
        const string noRevision = "__unused-projection-revision";
        string guard = family is null ? noRevision : RedisProjectionFence.GuardKey(tenant, string.Empty, unit, null, family);
        RedisValue[] arguments = [(RedisValue)(tracked ? "1" : "0"), (RedisValue)unit, (RedisValue)(scoped ? "1" : "0"),
            .. entries.Where(entry => entry.Name != Field).SelectMany(entry => new[] { entry.Name, entry.Value }),
            .. expectedRetryPayload is null ? Array.Empty<RedisValue>() : [(RedisValue)expectedRetryPayload, tenant, caseId!],
            .. migrationAuthority is null ? Array.Empty<RedisValue>() :
                [(RedisValue)(migrationAuthority.Status ?? string.Empty), (RedisValue)(migrationAuthority.Version ?? string.Empty),
                    (RedisValue)(migrationAuthority.Exists ? 1 : 0)]];
        const string retryGuard = RetrySyntax + "\n" + """
            local caseId=table.remove(ARGV)
            local tenant=table.remove(ARGV)
            local expected=table.remove(ARGV)
            if redis.call('HGET',KEYS[8],ARGV[2])~=expected or not readable(KEYS[9],tenant,caseId,ARGV[2],'')
                or redis.call('EXISTS',KEYS[12])==1 then return 0 end
            if redis.call('EXISTS',KEYS[1])==1 then
                if redis.call('TYPE',KEYS[1]).ok~='hash' then return 0 end
                local owner=redis.call('HMGET',KEYS[1],'tenantId','caseId','memoryUnitId','id')
                if owner[1]~=tenant or owner[2]~=caseId or owner[3]~=ARGV[2] or (owner[4] and owner[4]~=ARGV[2]) then return 0 end
            end
            """;
        const string compatibilityGuard = """
            if redis.call('EXISTS',KEYS[3])==1 then return 0 end
            if redis.call('HEXISTS',KEYS[1],'projectionSourceVersion')==1
                or redis.call('EXISTS',KEYS[10])==1 then return 2 end
            """;
        RedisResult result;
        try
        {
            ActivityAuthority.Checkpoint();
            effectiveToken.ThrowIfCancellationRequested();
            result = await TenantIngestionOwnership.WriteAsync(db, tenant, Stage,
            [(RedisKey)key, (RedisKey)Keys(tenant, unit), (RedisKey)Tombstone(tenant, unit),
                (RedisKey)(scoped ? SourceInventoryStore.BuildKey(tenant, sourceUri!) : "__unused-source-inventory"),
                (RedisKey)(scoped ? RefreshPublicationStore.ManagedSourceKey(tenant, sourceUri!) : "__unused-managed-source"),
                (RedisKey)(scoped ? Hexalith.Memories.Server.Activities.Ingestion.DedupKeyBuilder.BuildKey(tenant, caseId!, sourceUri!) : "__unused-source-pointer"), (RedisKey)KeyProvenance(tenant, unit),
                (RedisKey)(expectedRetryPayload is null ? "__unused-retry-payload" : Hexalith.Memories.Server.NaturalLanguage.FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant)),
                (RedisKey)(expectedRetryPayload is null ? "__unused-retry-unit" : IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit)),
                (RedisKey)guard, (RedisKey)(family == KeyFamily.RawVector ? guard + ":documents" : "__unused-raw-projection-documents"),
                expectedRetryPayload is null ? noRevision : RedisProjectionFence.GuardKey(tenant, string.Empty, unit, null, KeyFamily.Syntactic)],
                arguments, token: effectiveToken, precondition: (semantic ? RecoveryGuard + "\n" : string.Empty)
                    + (expectedRetryPayload is null ? string.Empty : retryGuard + "\n") + compatibilityGuard,
                readOnlyKey: semantic ? (RedisKey?)EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant) : null,
                ownedKeyPositions: curated ? [1] : [1, 2, 11], projectionCase: caseId).ConfigureAwait(false);
        }
        catch (RedisServerException exception) when (exception.Message.EndsWith("embedding-migration-phase-changed", StringComparison.Ordinal))
        {
            throw new EmbeddingMigrationWriteBlockedException(tenant);
        }

        if ((long)result is not (1 or 2) || (expectedRetryPayload is not null && (long)result != 1))
        {
            if (expectedRetryPayload is not null) throw new Hexalith.Memories.Server.NaturalLanguage.RetryPublicationRejectedException();
            throw new InvalidOperationException("source-publication-write-fenced-or-full");
        }

        return (long)result == 1;
    }

    /// <summary>Adds the optional capability field only to existing indexes, preserving the legacy base schema and rows.</summary>
    internal static async Task EnsureSchemaAsync(IDatabase db, IEnumerable<string> names)
    {
        foreach (string name in names.Distinct(StringComparer.Ordinal))
        {
            RedisResult info;
            try { info = await db.ExecuteAsync("FT.INFO", name).ConfigureAwait(false); }
            catch (RedisServerException ex) when (IsMissingIndex(ex)) { continue; }
            if (!IndexSchemaDefinitions.GetAttributeIdentifiers(info).Contains(Field))
            {
                try { await db.ExecuteAsync("FT.ALTER", name, "SCHEMA", "ADD", Field, "NUMERIC").ConfigureAwait(false); }
                catch (RedisServerException ex) when (ex.Message.Contains("Duplicate field", StringComparison.OrdinalIgnoreCase)) { }
                info = await db.ExecuteAsync("FT.INFO", name).ConfigureAwait(false);
            }
            if (!IndexSchemaDefinitions.IsNumericAttribute(info, Field)) { throw new InvalidOperationException("source-publication-index-field-incompatible"); }
        }
    }

    internal static async Task<bool> ManagedAsync(IDatabase db, string tenant)
        => (await db.StringGetAsync("refresh-managed-tenant:" + tenant).ConfigureAwait(false)).HasValue;

    internal static async Task<string> FilterQueryAsync(IDatabase db, string tenant, string query, params string[] indexes)
    {
        if (!await ManagedAsync(db, tenant).ConfigureAwait(false)) { return query; }
        await EnsureSchemaAsync(db, indexes).ConfigureAwait(false);
        int knn = query.IndexOf("=>", StringComparison.Ordinal);
        string predicate = (knn < 0 ? query : query[..knn]).Trim();
        string grouped = predicate == "*" ? string.Empty : "(" + predicate + ") ";
        return knn < 0 ? grouped + "-@" + Field + ":[0 0]"
            : "(" + grouped + "-@" + Field + ":[0 0])" + query[knn..];
    }

    private static bool IsMissingIndex(RedisServerException error)
        => error.Message.Contains("Unknown Index", StringComparison.OrdinalIgnoreCase)
            || error.Message.Contains("no such index", StringComparison.OrdinalIgnoreCase);
}
