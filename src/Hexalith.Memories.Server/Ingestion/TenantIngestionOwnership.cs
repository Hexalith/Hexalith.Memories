namespace Hexalith.Memories.Server.Ingestion;

using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using Hexalith.Memories.Server.Authentication.Durable;
using StackExchange.Redis;

/// <summary>Exact bounded tenant ownership and a permanent content-free fence for technical ingestion artifacts.</summary>
internal static class TenantIngestionOwnership
{
    internal const int Capacity = 65536;

    internal static string Key(string tenant) => "ingestion-tenant-keys:" + Digest(tenant);
    internal static string Fence(string tenant) => "ingestion-tenant-erased:" + Digest(tenant);
    internal static string PayloadUnits(string tenant) => "ingestion-tenant-payload-units:" + Digest(tenant);
    /// <summary>One bounded, tenant-local index of ordinary producers, erased with the registry itself.</summary>
    internal static string FileCandidates(string tenant) => "ingestion-tenant-file-candidates:" + Digest(tenant);

    /// <summary>Exclusive upper bound for the case prefix, replacing the trailing colon with its successor.</summary>
    internal static string FileCandidateLimit(string caseId) => Digest(caseId) + ";";

    /// <summary>Exact historical source fences share one bounded set independent of the key registry.</summary>
    internal static string SourceFences(string tenant) => "ingestion-tenant-source-fences:" + Digest(tenant);

    internal static string Operations(string tenant) => "ingestion-tenant-writes:" + Digest(tenant);

    /// <summary>Retains exact key ownership and checks the deletion fence in the same atomic operation as each write.</summary>
    internal static async Task<RedisResult> WriteAsync(IDatabase db, string tenant, string script, RedisKey[] keys,
        RedisValue[] arguments, CancellationToken token = default, string? precondition = null, RedisKey? readOnlyKey = null, int? ownedKeyCount = null,
        string? ownershipCheck = null, int[]? ownedKeyPositions = null, string? projectionCase = null)
    {
        IngestionIdentityGuard.Handle(tenant, 128);
        int registry = keys.Length + 1, fence = keys.Length + 2;
        string tenantFence = $"if redis.call('EXISTS',KEYS[{fence}])==1 then return redis.error_reply('tenant-ingestion-erased') end";
        string positions = ownedKeyPositions is null
            ? $"i=1,{ownedKeyCount ?? keys.Length}"
            : "_,i in ipairs({" + string.Join(",", ownedKeyPositions) + "})";
        string retain = $$"""
            local missing=0
            for {{positions}} do
                if KEYS[i]~=KEYS[{{fence}}] and string.sub(KEYS[i],1,9)~='__unused-' and string.sub(KEYS[i],1,25)~='ingestion-unit-authority:' and string.sub(KEYS[i],1,31)~='ingestion-ownership-generation:' and redis.call('SISMEMBER',KEYS[{{registry}}],KEYS[i])==0 then missing=missing+1 end
            end
            if redis.call('SCARD',KEYS[{{registry}}])+missing>{{Capacity}} then return redis.error_reply('tenant-ingestion-ownership-capacity') end
            for {{positions}} do
                if KEYS[i]~=KEYS[{{fence}}] and string.sub(KEYS[i],1,9)~='__unused-' and string.sub(KEYS[i],1,25)~='ingestion-unit-authority:' and string.sub(KEYS[i],1,31)~='ingestion-ownership-generation:' then redis.call('SADD',KEYS[{{registry}}],KEYS[i]) end
            end
            """;
        try
        {
            RedisKey[] scriptKeys = [.. keys, (RedisKey)Key(tenant), (RedisKey)Fence(tenant)];
            if (projectionCase is not null)
            {
                scriptKeys = [.. scriptKeys, Activities.Ingestion.PersistFailedUnitActivity.BuildCaseFenceKey(tenant, projectionCase)];
                precondition = $"if redis.call('EXISTS',KEYS[{scriptKeys.Length}])==1 then return 0 end\n" + precondition;
            }
            if (readOnlyKey is RedisKey extra)
            {
                scriptKeys = [.. scriptKeys, extra];
            }

            // Preserve callers that return a scoped refusal on tenant erasure. Issuance
            // examines producer evidence only for live tenants, before retaining any keys.
            token.ThrowIfCancellationRequested();
            return await db.ScriptEvaluateAsync(precondition + "\n" + tenantFence + "\n" + ownershipCheck + "\n" + retain + "\n" + script,
                scriptKeys, arguments).WaitAsync(token).ConfigureAwait(false);
        }
        catch (RedisServerException error) when (error.Message.Contains("tenant-ingestion-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    /// <summary>Scopes pending graph writes to their exact case and optionally one unit.</summary>
    internal static string ProjectionPrefix(string caseId, string? unit = null)
        => Digest(caseId) + ":" + (unit is null ? string.Empty : Digest(unit) + ":");

    /// <summary>Rejects deletion while a matching graph command can still take effect.</summary>
    internal const string CheckPendingGraphWrites = """
        local prefix=table.remove(ARGV)
        local operations=table.remove(ARGV)
        for _,id in ipairs(redis.call('SMEMBERS',operations)) do
            if string.sub(id,1,#prefix)==prefix then return redis.error_reply('projection-graph-write-unresolved') end
        end
        """;

    /// <summary>Retains non-expiring write authority before an asynchronous graph materialization.</summary>
    internal static async Task<string> BeginOperationAsync(IDatabase db, string tenant, CancellationToken token,
        Workflows.Contracts.IndexInput? projection = null, string? projectionCase = null, string? projectionUnit = null)
        => await TryBeginOperationAsync(db, tenant, token, projection, projectionCase, projectionUnit).ConfigureAwait(false)
            ?? throw new InvalidOperationException("graph-projection-write-refused");

    /// <summary>Returns no write authority for a tombstoned unit. A closed case always refuses admission.</summary>
    internal static async Task<string?> TryBeginOperationAsync(IDatabase db, string tenant, CancellationToken token,
        Workflows.Contracts.IndexInput? projection, string? projectionCase = null, string? projectionUnit = null)
    {
        ActivityAuthority.Checkpoint();
        token.ThrowIfCancellationRequested();
        string writeId = Guid.NewGuid().ToString("N");
        RedisKey[] keys = [Operations(tenant)];
        string? caseId = projection?.CaseId ?? projectionCase;
        string? unitId = projection?.MemoryUnitId ?? projectionUnit;
        if (projection is not null && projection.TenantId != tenant)
        {
            throw new InvalidOperationException("graph-projection-write-refused");
        }

        if (caseId is not null)
        {
            writeId = ProjectionPrefix(caseId, unitId) + writeId;
            keys = unitId is null
                ? [.. keys, Activities.Ingestion.PersistFailedUnitActivity.BuildCaseFenceKey(tenant, caseId)]
                : [.. keys, Activities.Ingestion.PersistFailedUnitActivity.BuildCaseFenceKey(tenant, caseId),
                    SourcePublicationVisibility.Tombstone(tenant, unitId)];
        }

        const string verify = """
            if #KEYS>=4 and redis.call('EXISTS',KEYS[2])==1 then return -1 end
            if #KEYS==5 and redis.call('EXISTS',KEYS[3])==1 then return -2 end
            if redis.call('SCARD',KEYS[1])>=4096 then return redis.error_reply('tenant-ingestion-operation-capacity') end
            """;
        RedisResult admission = await WriteAsync(db, tenant, "return redis.call('SADD',KEYS[1],ARGV[1])", keys, [writeId], CancellationToken.None,
            ownedKeyCount: 1, ownershipCheck: verify).ConfigureAwait(false);
        if (admission is null) { throw new InvalidOperationException("graph-projection-write-refused"); }
        if ((long)admission == -2) { return null; }
        if ((long)admission != 1) { throw new InvalidOperationException("graph-projection-write-refused"); }
        return writeId;
    }

    /// <summary>Settles one acknowledged or definitively rejected write, including after deletion admission closes.</summary>
    internal static Task<bool> CompleteOperationAsync(IDatabase db, string tenant, string writeId, CancellationToken token = default)
        => db.SetRemoveAsync(Operations(tenant), writeId).WaitAsync(TimeSpan.FromSeconds(10), token);

    /// <summary>Runs one graph command with durable authority and settles only a known outcome.</summary>
    /// <param name="db">The Redis database that persists write authority.</param>
    /// <param name="tenant">The owner of the graph and operation record.</param>
    /// <param name="write">The command issued to the graph backend.</param>
    /// <param name="token">The operation cancellation token.</param>
    /// <param name="restoreRelationship">The relationship of a single FalkorDB restore-edge command, when applicable.</param>
    /// <param name="projection">The graph projection whose case and unit must remain live.</param>
    /// <param name="projectionCase">Optional case scope when no full <see cref="Workflows.Contracts.IndexInput"/> is available.</param>
    /// <param name="projectionUnit">Optional unit scope when <paramref name="projectionCase"/> is specified.</param>
    internal static async Task GraphWriteAsync(
        IDatabase db,
        string tenant,
        Func<Task> write,
        CancellationToken token,
        string? restoreRelationship = null,
        Workflows.Contracts.IndexInput? projection = null,
        string? projectionCase = null,
        string? projectionUnit = null)
    {
        CancellationToken effectiveToken = token.CanBeCanceled ? token : ActivityAuthority.Token;
        string writeId = await BeginOperationAsync(db, tenant, effectiveToken, projection, projectionCase, projectionUnit).ConfigureAwait(false);
        // Resolve an already-issued command even when admission closes. Only the exact
        // bookkeeping record may be settled after cancellation. Unknown outcomes stay pending.
        Exception? stopped = TryGetAuthorityStop(effectiveToken);
        if (stopped is not null)
        {
            await CompleteOperationAsync(db, tenant, writeId).ConfigureAwait(false);
            ExceptionDispatchInfo.Capture(stopped).Throw();
        }

        try
        {
            Task command = write();
            // Cancellation stops dispatch, but a reply already in flight can still prove the
            // outcome. Bound that drain to the activity's 250 ms safety margin. Once the wait
            // ends, no late continuation may release the tenant's erasure fence.
            using var drain = new CancellationTokenSource();
            using CancellationTokenRegistration registration = effectiveToken.Register(
                () => drain.CancelAfter(TimeSpan.FromMilliseconds(250)));
            await command.WaitAsync(TimeSpan.FromSeconds(30), drain.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (effectiveToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(effectiveToken);
        }
        catch (RedisServerException error) when (IsDefiniteGraphRejection(error))
        {
            await CompleteOperationAsync(db, tenant, writeId).ConfigureAwait(false);
            throw;
        }
        catch (RedisServerException error) when (restoreRelationship is not null && IsMandatoryRelationshipRollback(error, restoreRelationship))
        {
            try
            {
                await CompleteOperationAsync(db, tenant, writeId).ConfigureAwait(false);
            }
            catch (Exception settlementError)
            {
                throw new AggregateException("FalkorDB rejected the restore edge and ownership settlement could not be confirmed.",
                    error, settlementError);
            }

            throw;
        }

        await CompleteOperationAsync(db, tenant, writeId).ConfigureAwait(false);
        ActivityAuthority.Checkpoint();
        effectiveToken.ThrowIfCancellationRequested();
    }

    private static Exception? TryGetAuthorityStop(CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return new OperationCanceledException(token);
        }

        if (ActivityAuthority.IsExecuting)
        {
            try
            {
                ActivityAuthority.Checkpoint();
            }
            catch (Exception error) when (ActivityAuthority.IsCheckpointFailure(error))
            {
                return error;
            }
        }

        return null;
    }

    /// <summary>Recognizes the server's explicit command ACL denial, which proves that command could not execute.</summary>
    internal static bool IsDefiniteGraphRejection(RedisServerException error)
        => error.Message.StartsWith("NOPERM ", StringComparison.Ordinal)
            && error.Message.Contains("graph.query", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fences all future writes, reconciles payload bytes, then removes every owned key; unresolved writers block success.</summary>
    internal static async Task PurgeAsync(IConnectionMultiplexer redis, string tenant, IWorkflowPayloadStore? payloads, CancellationToken token)
    {
        IDatabase db = redis.GetDatabase();
        token.ThrowIfCancellationRequested();
        await db.StringSetAsync(Fence(tenant), "1").WaitAsync(token).ConfigureAwait(false);
        if (await db.SetLengthAsync(Operations(tenant)).WaitAsync(token).ConfigureAwait(false) != 0)
        { throw new InvalidOperationException("tenant-ingestion-write-completion-unresolved"); }
        if (await db.SetLengthAsync(PayloadUnits(tenant)).WaitAsync(token).ConfigureAwait(false) > Capacity)
        { throw new InvalidOperationException("tenant-ingestion-ownership-capacity"); }
        RedisValue[] units = await db.SetMembersAsync(PayloadUnits(tenant)).WaitAsync(token).ConfigureAwait(false);
        if (units.Length != 0 && payloads is null) { throw new InvalidOperationException("tenant-ingestion-payload-store-required"); }
        foreach (RedisValue unit in units)
        {
            IngestionIdentityGuard.Handle(unit.ToString());
            await new WorkflowPayloadLedger(redis).PurgeAsync(tenant, unit.ToString(), payloads!, token).ConfigureAwait(false);
        }
        if (await db.SetLengthAsync(Key(tenant)).WaitAsync(token).ConfigureAwait(false) > Capacity)
        { throw new InvalidOperationException("tenant-ingestion-ownership-capacity"); }
        RedisValue[] owned = await db.SetMembersAsync(Key(tenant)).WaitAsync(token).ConfigureAwait(false);
        // Older namespace migrations mistakenly registered the permanent fence as disposable.
        foreach (RedisValue[] batch in owned.Where(key => !key.ToString().StartsWith("ingestion-tenant-erased:", StringComparison.Ordinal)).Chunk(256))
        {
            token.ThrowIfCancellationRequested();
            await db.KeyDeleteAsync(batch.Select(key => (RedisKey)key.ToString()).ToArray()).WaitAsync(token).ConfigureAwait(false);
        }
        token.ThrowIfCancellationRequested();
        await db.KeyDeleteAsync([FileCandidates(tenant), SourceFences(tenant)]).WaitAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        await db.KeyDeleteAsync(Key(tenant)).WaitAsync(token).ConfigureAwait(false);
    }

    private static bool IsMandatoryRelationshipRollback(RedisServerException error, string relationship)
    {
        // FalkorDB rolls back the single GRAPH.QUERY before replying with this constraint error.
        string prefix = $"mandatory constraint violation: edge with relationship-type {relationship} missing property ";
        if (!error.Message.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> property = error.Message.AsSpan(prefix.Length);
        return !property.IsWhiteSpace() && property.IndexOfAny('\r', '\n') < 0;
    }

    private static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
