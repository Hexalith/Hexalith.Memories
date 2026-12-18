namespace Hexalith.Memories.Server.Ingestion;

using System.Security.Cryptography;
using System.Text;
using StackExchange.Redis;

/// <summary>Exact bounded tenant ownership and a permanent content-free fence for technical ingestion artifacts.</summary>
internal static class TenantIngestionOwnership
{
    internal const int Capacity = 65536;

    internal static string Key(string tenant) => "ingestion-tenant-keys:" + Digest(tenant);
    internal static string Fence(string tenant) => "ingestion-tenant-erased:" + Digest(tenant);
    internal static string PayloadUnits(string tenant) => "ingestion-tenant-payload-units:" + Digest(tenant);
    internal static string Operations(string tenant) => "ingestion-tenant-writes:" + Digest(tenant);

    /// <summary>Retains exact key ownership and checks the deletion fence in the same atomic operation as each write.</summary>
    internal static async Task<RedisResult> WriteAsync(IDatabase db, string tenant, string script, RedisKey[] keys,
        RedisValue[] arguments, CancellationToken token = default, string? precondition = null, RedisKey? readOnlyKey = null, int? ownedKeyCount = null)
    {
        IngestionIdentityGuard.Handle(tenant, 128);
        int registry = keys.Length + 1, fence = keys.Length + 2;
        string tenantFence = $"if redis.call('EXISTS',KEYS[{fence}])==1 then return redis.error_reply('tenant-ingestion-erased') end";
        string retain = $$"""
            local missing=0
            for i=1,{{ownedKeyCount ?? keys.Length}} do
                if string.sub(KEYS[i],1,9)~='__unused-' and string.sub(KEYS[i],1,25)~='ingestion-unit-authority:' and string.sub(KEYS[i],1,31)~='ingestion-ownership-generation:' and redis.call('SISMEMBER',KEYS[{{registry}}],KEYS[i])==0 then missing=missing+1 end
            end
            if redis.call('SCARD',KEYS[{{registry}}])+missing>{{Capacity}} then return redis.error_reply('tenant-ingestion-ownership-capacity') end
            for i=1,{{ownedKeyCount ?? keys.Length}} do
                if string.sub(KEYS[i],1,9)~='__unused-' and string.sub(KEYS[i],1,25)~='ingestion-unit-authority:' and string.sub(KEYS[i],1,31)~='ingestion-ownership-generation:' then redis.call('SADD',KEYS[{{registry}}],KEYS[i]) end
            end
            """;
        try
        {
            RedisKey[] scriptKeys = [.. keys, (RedisKey)Key(tenant), (RedisKey)Fence(tenant)];
            if (readOnlyKey is RedisKey extra)
            {
                scriptKeys = [.. scriptKeys, extra];
            }

            // A rejected precondition leaves both the target and its ownership inventory unchanged.
            return await db.ScriptEvaluateAsync(precondition + "\n" + tenantFence + "\n" + retain + "\n" + script,
                scriptKeys, arguments).WaitAsync(token).ConfigureAwait(false);
        }
        catch (RedisServerException error) when (error.Message.Contains("tenant-ingestion-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    /// <summary>Retains non-expiring write authority before an asynchronous graph materialization.</summary>
    internal static async Task<string> BeginOperationAsync(IDatabase db, string tenant, CancellationToken token)
    {
        string writeId = Guid.NewGuid().ToString("N");
        await WriteAsync(db, tenant, "if redis.call('SCARD',KEYS[1])>=4096 then return redis.error_reply('tenant-ingestion-operation-capacity') end return redis.call('SADD',KEYS[1],ARGV[1])",
            [(RedisKey)Operations(tenant)], [(RedisValue)writeId], token).ConfigureAwait(false);
        return writeId;
    }

    /// <summary>Settles one acknowledged or definitively rejected write, including after deletion admission closes.</summary>
    internal static Task<bool> CompleteOperationAsync(IDatabase db, string tenant, string writeId, CancellationToken token)
        => db.SetRemoveAsync(Operations(tenant), writeId).WaitAsync(token);

    /// <summary>Runs one graph command with durable authority and settles only a known outcome.</summary>
    /// <param name="db">The Redis database that persists write authority.</param>
    /// <param name="tenant">The owner of the graph and operation record.</param>
    /// <param name="write">The command issued to the graph backend.</param>
    /// <param name="token">The operation cancellation token.</param>
    /// <param name="restoreRelationship">The relationship of a single FalkorDB restore-edge command, when applicable.</param>
    internal static async Task GraphWriteAsync(
        IDatabase db,
        string tenant,
        Func<Task> write,
        CancellationToken token,
        string? restoreRelationship = null)
    {
        string writeId = await BeginOperationAsync(db, tenant, token).ConfigureAwait(false);
        try { await write().WaitAsync(token).ConfigureAwait(false); }
        catch (RedisServerException error) when (IsDefiniteGraphRejection(error))
        {
            await CompleteOperationAsync(db, tenant, writeId, token).ConfigureAwait(false);
            throw;
        }
        catch (RedisServerException error) when (restoreRelationship is not null && IsMandatoryRelationshipRollback(error, restoreRelationship))
        {
            try
            {
                await CompleteOperationAsync(db, tenant, writeId, token).ConfigureAwait(false);
            }
            catch (Exception settlementError)
            {
                throw new AggregateException("FalkorDB rejected the restore edge and ownership settlement could not be confirmed.",
                    error, settlementError);
            }

            throw;
        }

        await CompleteOperationAsync(db, tenant, writeId, token).ConfigureAwait(false);
    }

    /// <summary>Recognizes the server's explicit command ACL denial, which proves that command could not execute.</summary>
    internal static bool IsDefiniteGraphRejection(RedisServerException error)
        => error.Message.StartsWith("NOPERM ", StringComparison.Ordinal)
            && error.Message.Contains("graph.query", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fences all future writes, reconciles payload bytes, then removes every owned key; unresolved writers block success.</summary>
    internal static async Task PurgeAsync(IConnectionMultiplexer redis, string tenant, IWorkflowPayloadStore? payloads, CancellationToken token)
    {
        IDatabase db = redis.GetDatabase();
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
        foreach (RedisValue[] batch in owned.Chunk(256))
        {
            token.ThrowIfCancellationRequested();
            await db.KeyDeleteAsync(batch.Select(key => (RedisKey)key.ToString()).ToArray()).WaitAsync(token).ConfigureAwait(false);
        }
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
