namespace Hexalith.Memories.Server.Ingestion;

using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Infrastructure;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using System.Text.Json;
using Hexalith.Memories.Server.Search;
using StackExchange.Redis;

/// <summary>Revision publication and search visibility share one canonical compare/exchange authority.</summary>
internal sealed class RefreshPublicationStore([FromKeyedServices("redis")] IConnectionMultiplexer redis, SourceInventoryStore inventory,
    [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb)
{
    private const string ResolvePublicationAddress = RedisProjectionFence.ValidateDocument + "\n" + """
        -- Each first-pair address is supplied by the server as (root, projection key, guard).
        local function address(key,offset)
            local raw=ARGV[offset+3]
            if key==ARGV[offset] then return offset end
            if key==raw or (string.sub(key,1,#raw)==raw and string.match(string.sub(key,#raw+1),'^:[0-9]+$')) then return offset+3 end
            if key==ARGV[offset+6] then return offset+6 end
            if key==ARGV[offset+9] then return offset+9 end
            return nil
        end
        -- The publication set alone cannot prove completeness. Each tracked guard
        -- supplies the independent count and the exact set for its own family.
        local function complete(set,offset,tenant,caseId,unit,version,counts)
            for i=offset,offset+6,3 do
                local guard=ARGV[i+2]
                if redis.call('EXISTS',guard)==1 then
                    if redis.call('TYPE',guard).ok~='hash' or not typeMatches(guard..':documents','set') then return false end
                    local g=redis.call('HMGET',guard,'sourceVersion','compensated','tenantId','caseId','memoryUnitId',
                        'projectionKey','documentCount','base','publication','publicationTracked')
                    if g[3]~=tenant or g[4]~=caseId or g[5]~=unit or g[6]~=ARGV[i+1] or g[8]~=ARGV[i] or g[9]~=set then return false end
                    local count=redis.call('SCARD',guard..':documents')
                    if g[2]=='1' then
                        if counts[guard] or count~=0 then return false end
                    elseif g[2]~='0' or g[1]~=version or g[10]~='1' or not counts[guard]
                        or g[7]~=tostring(counts[guard]) or count~=counts[guard] then return false end
                elseif counts[guard] then return false end
            end
            return true
        end
        """;

    private const string CheckPublish = ResolvePublicationAddress + "\n" + """
        if redis.call('EXISTS',KEYS[7],KEYS[#KEYS]) ~= 0 then return 0 end
        local current = redis.call('GET', KEYS[1])
        local token = redis.call('GET', KEYS[2])
        local revision = redis.call('GET',KEYS[3])
        local bound = redis.call('GET',KEYS[4]) == ARGV[4]
        -- An ambiguous acknowledgement must never ask the workflow to compensate
        -- the current unit. Only the exact retained token can confirm a replay.
        if current == ARGV[2] then
            if token == current and bound and revision == ARGV[3] then return 1 end
            return -1
        end
        if not current and token == ARGV[2] then return -1 end
        if token or not bound then return 0 end
        if redis.call('HEXISTS',KEYS[9],KEYS[1]) == 0 and redis.call('HLEN',KEYS[9]) >= 1024 then return 0 end
        if revision and (not string.match(revision,'^[0-9]+$') or #ARGV[3] < #revision or (#ARGV[3] == #revision and (ARGV[3] < revision or (ARGV[3] == revision and (ARGV[1] == '' or redis.call('EXISTS',KEYS[8]) == 0))))) then return 0 end
        if (ARGV[1] == '' and current) or (ARGV[1] ~= '' and current ~= ARGV[1]) then return 0 end
        -- Lua errors do not roll back earlier writes. Validate the entire window, including
        -- the journal epoch, before retaining ownership or touching a visibility field.
        if not typeMatches(KEYS[10],'string') then return 0 end
        local epoch=redis.call('GET',KEYS[10]) or '0'
        if (epoch~='0' and not string.match(epoch,'^[1-9][0-9]*$')) or #epoch>19
            or (#epoch==19 and epoch>='9223372036854775807') then return 0 end
        local function verified(set,unit,offset,candidate)
            if not typeMatches(set,'set') or redis.call('SCARD',set)>4096 then return nil end
            local syntax=ARGV[offset]
            local erased=not candidate and redis.call('EXISTS',KEYS[8])==1
            if not erased and (redis.call('SISMEMBER',set,syntax)==0 or redis.call('TYPE',syntax).ok~='hash'
                or redis.call('HGET',syntax,'sourceUri')~=ARGV[9]) then return nil end
            local version=redis.call('HGET',syntax,'projectionSourceVersion')
            if candidate and (version or '')~=ARGV[6] then return nil end
            if version and (not string.match(version,'^[1-9][0-9]*$') or #version>19
                or (#version==19 and version>'9223372036854775807')) then return nil end
            local raw=ARGV[offset+3]
            local result={}
            local counts={}
            for _,key in ipairs(redis.call('SMEMBERS',set)) do
                local family=address(key,offset)
                if not family then return nil end
                local root=ARGV[family]
                local kind=redis.call('TYPE',key).ok
                if erased and kind~='none' then return nil end
                if kind=='hash' then
                    local token=ARGV[family+1]
                    if not owned(key,root,token,ARGV[7],unit,ARGV[8],version,root==raw,false) then return nil end
                    local guard=ARGV[family+2]
                    if version then
                        if token=='' or redis.call('HGET',key,'schemaGeneration')~='1'
                            or redis.call('HGET',key,'embeddingConfigurationEpoch')~='1'
                            or redis.call('TYPE',guard..':documents').ok~='set'
                            or redis.call('SISMEMBER',guard..':documents',key)==0 then return nil end
                        counts[guard]=(counts[guard] or 0)+1
                    elseif guard~='' and redis.call('EXISTS',guard)==1 then return nil end
                    result[#result+1]=key
                elseif candidate or kind~='none' then return nil end
                -- Reconciled predecessor inventories can retain absent legacy addresses.
            end
            if version and not complete(set,offset,ARGV[7],ARGV[8],unit,version,counts) then return nil end
            return result
        end
        local candidateKeys=verified(KEYS[5],ARGV[2],10,true)
        local priorKeys={}
        if ARGV[1]~='' then
            priorKeys=verified(KEYS[6],ARGV[1],22,false)
        end
        if not candidateKeys or not priorKeys then return 0 end
        """;

    private const string Publish = """
        for _, key in ipairs(priorKeys) do redis.call('HSET',key,'publicationVisible','0') end
        for _, key in ipairs(candidateKeys) do redis.call('HSET',key,'publicationVisible','1') end
        redis.call('SET', KEYS[1], ARGV[2])
        redis.call('SET', KEYS[2], ARGV[2])
        redis.call('SET', KEYS[3], ARGV[3])
        redis.call('SET', KEYS[4], ARGV[4])
        redis.call('HSET',KEYS[9],KEYS[1],ARGV[5])
        redis.call('INCR',KEYS[10])
        return 1
        """;

    /// <summary>
    /// Performs strictly read-only admission, reopen-eligibility, revision, retry-binding, predecessor, and
    /// syntactic-scope checks before EventStore acceptance, performing zero Redis or FalkorDB mutations.
    /// </summary>
    internal async Task ValidateBeforeAcceptanceAsync(IngestionInput input, CancellationToken cancellationToken)
    {
        IngestionInputValidator.Validate(input, requireInlineRefreshContent: true);
        ArgumentNullException.ThrowIfNull(input.ContentBytes);
        if (input.ReopenSourceVersion is not null)
        {
            await inventory.EnsureCanReopenAsync(input.TenantId, input.SourceUri, input.ReopenSourceVersion, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await inventory.EnsureAdmissionOpenAsync(input.TenantId, input.SourceUri, cancellationToken).ConfigureAwait(false);
        }

        string source = DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri);
        string tokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, IngestionAcceptanceIdentity.OperationIngestRefresh, input.IdempotencyToken!);
        string legacyTokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, input.IdempotencyToken!);
        IDatabase db = redis.GetDatabase();
        string digest = SourceRefreshProtocol.CreateIdentityDigest(input.SourceUri, input.ContentType, input.SourceRevisionNumber,
            input.Metadata, input.ContentBytes!);
        RedisValue[] values = await db.StringGetAsync([
            (RedisKey)source,
            (RedisKey)tokenKey,
            (RedisKey)RevisionKey(source),
            (RedisKey)TokenBindingKey(tokenKey),
            (RedisKey)legacyTokenKey,
            (RedisKey)TokenBindingKey(legacyTokenKey),
        ]).WaitAsync(cancellationToken).ConfigureAwait(false);
        string? current = values[0].HasValue ? values[0].ToString() : null;
        bool scopedDuplicateCurrent = values[1].HasValue && values[1] == values[0] && values[3].HasValue && values[3].ToString() == digest;
        bool legacyDuplicateCurrent = values[4].HasValue && values[4] == values[0] && values[5].HasValue && values[5].ToString() == digest;
        bool duplicateCurrent = scopedDuplicateCurrent || legacyDuplicateCurrent;
        bool erasedPredecessor = current is not null && await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(input.TenantId, current))
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        if (!duplicateCurrent && values[2].HasValue && (!long.TryParse(values[2].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out long revision)
            || input.SourceRevisionNumber < revision || (input.SourceRevisionNumber == revision && !erasedPredecessor)))
        {
            throw new InvalidOperationException("source-refresh-revision-stale");
        }

        if ((values[3].HasValue && values[3].ToString() != digest)
            || (!values[3].HasValue && values[5].HasValue && values[5].ToString() != digest))
        {
            throw new InvalidOperationException("source-refresh-identity-mismatch");
        }

        if (!duplicateCurrent && current != input.ExpectedMemoryUnitId)
        {
            throw new InvalidOperationException("source-refresh-predecessor-mismatch");
        }

        if (current is not null)
        {
            RedisValue[] scope = await db.HashGetAsync(IndexSchemaDefinitions.BuildSyntacticKey(input.TenantId, current),
                [(RedisValue)"caseId", (RedisValue)"sourceUri"]).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (scope.Any(value => value.HasValue) && (scope[0].ToString() != input.CaseId || scope[1].ToString() != input.SourceUri))
            {
                throw new InvalidOperationException("source-refresh-predecessor-mismatch");
            }
        }
    }

    /// <summary>Establishes the publication visibility barrier before a candidate can reach any derived store.</summary>
    internal async Task<string> PrepareAsync(IngestionInput input, CancellationToken cancellationToken)
    {
        IngestionInputValidator.Validate(input, requireInlineRefreshContent: true);
        ArgumentNullException.ThrowIfNull(input.ContentBytes);
        if (input.ReopenSourceVersion is not null)
        {
            await inventory.ReopenAsync(input.TenantId, input.SourceUri, input.ReopenSourceVersion, cancellationToken).ConfigureAwait(false);
        }
        await inventory.EnsureAdmissionOpenAsync(input.TenantId, input.SourceUri, cancellationToken).ConfigureAwait(false);
        string source = DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri);
        string tokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, IngestionAcceptanceIdentity.OperationIngestRefresh, input.IdempotencyToken!);
        string legacyTokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, input.IdempotencyToken!);
        IDatabase db = redis.GetDatabase();
        string digest = SourceRefreshProtocol.CreateIdentityDigest(input.SourceUri, input.ContentType, input.SourceRevisionNumber,
            input.Metadata, input.ContentBytes!);
        RedisValue[] values = await db.StringGetAsync([
            (RedisKey)source,
            (RedisKey)tokenKey,
            (RedisKey)RevisionKey(source),
            (RedisKey)TokenBindingKey(tokenKey),
            (RedisKey)legacyTokenKey,
            (RedisKey)TokenBindingKey(legacyTokenKey),
        ]).WaitAsync(cancellationToken).ConfigureAwait(false);
        string? current = values[0].HasValue ? values[0].ToString() : null;
        bool scopedDuplicateCurrent = values[1].HasValue && values[1] == values[0] && values[3].HasValue && values[3].ToString() == digest;
        bool legacyDuplicateCurrent = values[4].HasValue && values[4] == values[0] && values[5].HasValue && values[5].ToString() == digest;
        bool duplicateCurrent = scopedDuplicateCurrent || legacyDuplicateCurrent;
        bool erasedPredecessor = current is not null && await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(input.TenantId, current))
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        if (!duplicateCurrent && values[2].HasValue && (!long.TryParse(values[2].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out long revision)
            || input.SourceRevisionNumber < revision || (input.SourceRevisionNumber == revision && !erasedPredecessor)))
        {
            throw new InvalidOperationException("source-refresh-revision-stale");
        }
        if ((values[3].HasValue && values[3].ToString() != digest)
            || (!values[3].HasValue && values[5].HasValue && values[5].ToString() != digest))
        {
            throw new InvalidOperationException("source-refresh-identity-mismatch");
        }
        if (!duplicateCurrent && current != input.ExpectedMemoryUnitId)
        {
            throw new InvalidOperationException("source-refresh-predecessor-mismatch");
        }
        const string bindRetry = "local prior=redis.call('GET',KEYS[1]); if prior and prior~=ARGV[1] then return 0 end if not prior then redis.call('SET',KEYS[1],ARGV[1]) end return 1";
        if ((long)await TenantIngestionOwnership.WriteAsync(db, input.TenantId, bindRetry, [(RedisKey)TokenBindingKey(tokenKey)], [(RedisValue)digest])
            .WaitAsync(cancellationToken).ConfigureAwait(false) != 1)
        {
            throw new InvalidOperationException("source-refresh-identity-mismatch");
        }
        if (current is not null)
        {
            RedisValue[] scope = await db.HashGetAsync(IndexSchemaDefinitions.BuildSyntacticKey(input.TenantId, current),
                [(RedisValue)"caseId", (RedisValue)"sourceUri"]).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (scope.Any(value => value.HasValue) && (scope[0].ToString() != input.CaseId || scope[1].ToString() != input.SourceUri))
            {
                throw new InvalidOperationException("source-refresh-predecessor-mismatch");
            }
            await inventory.RetainCanonicalAsync(input.TenantId, input.SourceUri, input.CaseId, current, cancellationToken).ConfigureAwait(false);
        }
        await SourcePublicationVisibility.EnsureSchemaAsync(db,
            [IndexSchemaDefinitions.GetSyntacticIndexName(input.TenantId), IndexSchemaDefinitions.GetSemanticActiveAliasName(input.TenantId),
                IndexSchemaDefinitions.GetSemanticIndexName(input.TenantId), IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(input.TenantId),
                IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(input.TenantId)]).ConfigureAwait(false);
        if (current is not null) { await SemanticKeyDiscovery.RegisterLegacyKeysAsync(db, input.TenantId, current, cancellationToken).ConfigureAwait(false); }
        long currentRevision = values[2].HasValue ? long.Parse(values[2].ToString(), CultureInfo.InvariantCulture) : -1;
        await TenantIngestionOwnership.GraphWriteAsync(db, input.TenantId,
            () => GraphSourcePublication.SetCurrentAsync(falkorDb, input.TenantId, input.CaseId, input.SourceUri, current ?? string.Empty, currentRevision), cancellationToken).ConfigureAwait(false);
        await TenantIngestionOwnership.WriteAsync(db, input.TenantId,
            "redis.call('SET',KEYS[1],'1'); return redis.call('SET',KEYS[2],'1')",
            [(RedisKey)ManagedSourceKey(input.TenantId, input.SourceUri), (RedisKey)TenantManagedKey(input.TenantId)], [], cancellationToken).ConfigureAwait(false);
        return digest;
    }

    /// <summary>Atomically publishes the exact predecessor and retry identity after all content stores have completed.</summary>
    internal async Task<bool> PublishAsync(IngestionInput input, string candidateId, CancellationToken cancellationToken)
    {
        if (input.Revision is { IsInitialPair: false })
        {
            return false;
        }

        string source = DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri);
        string tokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, IngestionAcceptanceIdentity.OperationIngestRefresh, input.IdempotencyToken!);
        RedisResult result = await TenantIngestionOwnership.WriteAsync(redis.GetDatabase(), input.TenantId, Publish,
            [(RedisKey)source, (RedisKey)tokenKey, (RedisKey)RevisionKey(source), (RedisKey)TokenBindingKey(tokenKey),
                (RedisKey)SourcePublicationVisibility.Keys(input.TenantId, candidateId),
                (RedisKey)(input.ExpectedMemoryUnitId is { } predecessor ? SourcePublicationVisibility.Keys(input.TenantId, predecessor) : "__unused-prior-keys"),
                (RedisKey)SourcePublicationVisibility.Tombstone(input.TenantId, candidateId),
                (RedisKey)(input.ExpectedMemoryUnitId is { } prior ? SourcePublicationVisibility.Tombstone(input.TenantId, prior) : "__unused-prior-tombstone"),
                (RedisKey)GraphPublicationReadGate.JournalKey(input.TenantId), (RedisKey)GraphPublicationReadGate.EpochKey(input.TenantId)],
            [(RedisValue)(input.ExpectedMemoryUnitId ?? string.Empty), (RedisValue)candidateId,
                (RedisValue)input.SourceRevisionNumber.ToString(CultureInfo.InvariantCulture), (RedisValue)input.RefreshIdentityDigest!,
                (RedisValue)JsonSerializer.Serialize(new GraphPublicationRepair(input.TenantId, input.CaseId, input.SourceUri, candidateId, input.SourceRevisionNumber)),
                (RedisValue)(input.Revision is { } revision ? RedisProjectionFence.Version(revision) : string.Empty),
                input.TenantId, input.CaseId, input.SourceUri, .. PublicationAddresses(input.TenantId, input.CaseId, candidateId),
                .. input.ExpectedMemoryUnitId is { } previous ? PublicationAddresses(input.TenantId, input.CaseId, previous) : []],
            precondition: CheckPublish, readOnlyKey: PersistFailedUnitActivity.BuildCaseFenceKey(input.TenantId, input.CaseId))
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        if ((long)result == -1) { throw new InvalidOperationException("source-refresh-confirmation-unavailable"); }
        bool published = (long)result == 1;
        if (published)
        {
            await GraphPublicationReadGate.ReconcileAsync(redis, falkorDb, input.TenantId, cancellationToken).ConfigureAwait(false);
        }
        return published;
    }

    internal static IEnumerable<RedisValue> PublicationAddresses(string tenantId, string caseId, string unit)
    {
        foreach (KeyFamily family in new[] { KeyFamily.Syntactic, KeyFamily.RawVector, KeyFamily.NaturalLanguageVector })
        {
            yield return RedisProjectionFence.DocumentRoot(tenantId, caseId, unit, new(1, 1, 1), family);
            yield return ProjectionDocumentKey.Build(family.Tag, tenantId, caseId, unit, 1, 1) ?? string.Empty;
            yield return RedisProjectionFence.GuardKey(tenantId, caseId, unit, null, family);
        }

        yield return IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenantId, unit);
        yield return string.Empty;
        yield return string.Empty;
    }

    /// <summary>Filters every search axis against the same current pointer, hiding staged and superseded candidates.</summary>
    internal async Task<IReadOnlyList<ScoredResult>> FilterAsync(string tenantId, IReadOnlyList<ScoredResult> results, CancellationToken cancellationToken)
    {
        if (results.Count == 0 || !await HasManagedSourcesAsync(tenantId, cancellationToken).ConfigureAwait(false)) { return results; }
        if (results.Count > 1000) { throw new InvalidOperationException("source-refresh-search-bound"); }
        RedisKey[] keys = [.. results.SelectMany(result => new RedisKey[]
        {
            ManagedSourceKey(tenantId, result.SourceUri),
            DedupKeyBuilder.BuildKey(tenantId, result.CaseId ?? "__unresolved-case", result.SourceUri),
        })];
        RedisValue[] values = await redis.GetDatabase().StringGetAsync(keys).WaitAsync(cancellationToken).ConfigureAwait(false);
        return results.Where((result, index) => !values[index * 2].HasValue || values[index * 2 + 1].ToString() == result.MemoryUnitId).ToArray();
    }

    /// <summary>Filters the fused result type while retaining its original scores and contribution metadata.</summary>
    internal async Task<IReadOnlyList<FusedScoredResult>> FilterAsync(string tenantId, IReadOnlyList<FusedScoredResult> results, CancellationToken cancellationToken)
    {
        IReadOnlyList<ScoredResult> visible = await FilterAsync(tenantId, results.Select(result => new ScoredResult
        {
            MemoryUnitId = result.MemoryUnitId, SourceUri = result.SourceUri, CaseId = result.CaseId,
            SourceType = result.SourceType, Score = 0, ContentSnippet = string.Empty,
        }).ToArray(), cancellationToken).ConfigureAwait(false);
        HashSet<string> ids = visible.Select(result => result.MemoryUnitId).ToHashSet(StringComparer.Ordinal);
        return results.Where(result => ids.Contains(result.MemoryUnitId)).ToArray();
    }

    /// <summary>Determines whether the endpoint needs publication-aware candidate retrieval.</summary>
    internal async Task<bool> HasManagedSourcesAsync(string tenantId, CancellationToken cancellationToken)
        => (await redis.GetDatabase().StringGetAsync(TenantManagedKey(tenantId)).WaitAsync(cancellationToken).ConfigureAwait(false)).HasValue;

    /// <summary>Checks native-filtered pages against the canonical pointer without changing ordinary paging/counts.</summary>
    internal async Task<SearchResult> FilterResultAsync(string tenantId, SearchResult result, int size, int offset, int? budget, CancellationToken cancellationToken)
    {
        IReadOnlyList<ScoredResult> visible = await FilterAsync(tenantId, result.Results, cancellationToken).ConfigureAwait(false);
        if (visible.Count != result.Results.Count) { throw new InvalidOperationException("source-refresh-search-window-incomplete"); }
        return result;
    }

    internal async Task<HybridSearchResult> FilterResultAsync(string tenantId, HybridSearchResult result, int size, int offset, int? budget, CancellationToken cancellationToken)
    {
        IReadOnlyList<FusedScoredResult> visible = await FilterAsync(tenantId, result.Results, cancellationToken).ConfigureAwait(false);
        if (visible.Count != result.Results.Count) { throw new InvalidOperationException("source-refresh-search-window-incomplete"); }
        return result;
    }

    private static string TenantManagedKey(string tenantId) => "refresh-managed-tenant:" + tenantId;

    /// <summary>Validates the entire winning publication again in the final inventory CAS.</summary>
    internal const string CheckOrdinary = """
        local function checkOrdinary(KEYS,ARGV)
        """ + "\n" + ResolvePublicationAddress + "\n" + """
            if redis.call('EXISTS',KEYS[3],KEYS[4])~=0 or redis.call('GET',KEYS[1])~=ARGV[1]
                or (ARGV[19]~='' and redis.call('GET',ARGV[19])~=ARGV[1]) then return 0 end
            if redis.call('TYPE',KEYS[2]).ok~='set' or redis.call('SCARD',KEYS[2])>4096 then return 0 end
            local syntax=ARGV[5]
            if redis.call('TYPE',syntax).ok~='hash' or redis.call('SISMEMBER',KEYS[2],syntax)==0
                or redis.call('HGET',syntax,'sourceUri')~=ARGV[17] or redis.call('HGET',syntax,'id')~=ARGV[1] then return 0 end
            local version=redis.call('HGET',syntax,'projectionSourceVersion')
            -- Only a duplicate can acknowledge another producer's version.
            if (ARGV[18]~='duplicate' or ARGV[2]~='') and (version or '')~=ARGV[2] then return 0 end
            local confirm=ARGV[18]~='publish'
            local keys=redis.call('SMEMBERS',KEYS[2])
            local counts={}
            for _,key in ipairs(keys) do
                local family=address(key,5)
                if not family or redis.call('TYPE',key).ok~='hash'
                    or not owned(key,ARGV[family],ARGV[family+1],ARGV[3],ARGV[1],ARGV[4],version,family==8,false) then return 0 end
                if version then
                    local guard=ARGV[family+2]
                    if guard=='' or redis.call('HGET',key,'schemaGeneration')~='1'
                        or redis.call('HGET',key,'embeddingConfigurationEpoch')~='1'
                        or redis.call('TYPE',guard..':documents').ok~='set'
                        or redis.call('SISMEMBER',guard..':documents',key)==0 then return 0 end
                    counts[guard]=(counts[guard] or 0)+1
                end
                if confirm and redis.call('HGET',key,'publicationVisible')~='1' then return 0 end
            end
            if not complete(KEYS[2],5,ARGV[3],ARGV[4],ARGV[1],version,counts) then return 0 end
            if confirm then return 1 end
            return keys
        end
        """;

    /// <summary>Shares the exact publication scope and optional token between publication and final inventory checks.</summary>
    internal static RedisValue[] PublicationArguments(string tenant, string caseId, string source, string unit, ProjectionRevision? revision,
        SourcePublicationOutcome outcome, string? tokenKey, bool publish = false)
        => [unit, revision is null ? string.Empty : RedisProjectionFence.Version(revision), tenant, caseId,
            .. PublicationAddresses(tenant, caseId, unit), source,
            outcome == SourcePublicationOutcome.Duplicate ? "duplicate" : publish ? "publish" : "confirm", tokenKey ?? string.Empty];

    /// <summary>Publishes the producer's staged output or verifies its already visible duplicate.</summary>
    internal async Task<bool> CommitOrdinaryAsync(string tenantId, string caseId, string sourceUri, string candidate, CancellationToken cancellationToken,
        ProjectionRevision? revision = null, SourcePublicationOutcome outcome = SourcePublicationOutcome.Own, string? winnerTokenKey = null)
    {
        if (revision is { IsInitialPair: false } || outcome is not (SourcePublicationOutcome.Own or SourcePublicationOutcome.Duplicate))
        {
            return false;
        }

        const string check = CheckOrdinary + "\n" + """
            if redis.call('EXISTS',KEYS[#KEYS-1])==1 then return 0 end
            local keys=checkOrdinary({KEYS[1],KEYS[2],KEYS[3],KEYS[#KEYS]},ARGV)
            if type(keys)~='table' then return keys end
            """;
        const string commit = """
            for _,key in ipairs(keys) do redis.call('HSET',key,'publicationVisible','1') end
            return 1
            """;
        RedisResult result = await TenantIngestionOwnership.WriteAsync(redis.GetDatabase(), tenantId, commit,
            [(RedisKey)DedupKeyBuilder.BuildKey(tenantId, caseId, sourceUri),
                (RedisKey)SourcePublicationVisibility.Keys(tenantId, candidate), (RedisKey)SourcePublicationVisibility.Tombstone(tenantId, candidate)],
            PublicationArguments(tenantId, caseId, sourceUri, candidate, revision, outcome, winnerTokenKey, publish: true),
            cancellationToken, precondition: check, readOnlyKey: PersistFailedUnitActivity.BuildCaseFenceKey(tenantId, caseId))
            .ConfigureAwait(false);
        return (long)result == 1;
    }

    private static string RevisionKey(string sourceKey) => "refresh-version:" + sourceKey;
    private static string TokenBindingKey(string tokenKey) => "refresh-token-binding:" + tokenKey;

    internal static string ManagedSourceKey(string tenantId, string sourceUri)
        => "refresh-managed:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            System.Text.Json.JsonSerializer.Serialize(new[] { tenantId, sourceUri }))));
}
