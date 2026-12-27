// <copyright file="RedisConsistencyDocumentStoreAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.Redis;

using System.Net;

using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using StackExchange.Redis;

/// <summary>Redis-backed implementation of <see cref="IConsistencyDocumentStoreAdapter"/>.</summary>
internal sealed class RedisConsistencyDocumentStoreAdapter(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis) : IConsistencyDocumentStoreAdapter
{
    /// <inheritdoc />
    public async Task<ConsistencyHashSnapshot?> GetSyntacticHashAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase redisDb = redis.GetDatabase();
        string syntacticKey = IndexSchemaDefinitions.BuildSyntacticKey(tenantId, memoryUnitId);
        HashEntry[] entries = await redisDb.HashGetAllAsync(syntacticKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        return entries.Length == 0
            ? null
            : new ConsistencyHashSnapshot(syntacticKey, HashEntriesToMap(entries));
    }

    /// <inheritdoc />
    public async Task<ConsistencyVectorHashSnapshot?> GetSemanticVectorHashAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase redisDb = redis.GetDatabase();
        string vectorKey = IndexSchemaDefinitions.BuildSemanticKey(tenantId, memoryUnitId);
        string? chunkVectorKey = await FindFirstSemanticChunkKeyAsync(redisDb, tenantId, memoryUnitId, cancellationToken).ConfigureAwait(false);
        string effectiveKey = chunkVectorKey ?? vectorKey;
        HashEntry[] entries = await redisDb.HashGetAllAsync(effectiveKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        return entries.Length == 0
            ? null
            : new ConsistencyVectorHashSnapshot(effectiveKey, HashEntriesToMap(entries), ReadEmbeddingByteLength(entries));
    }

    /// <inheritdoc />
    public async Task<ConsistencyVectorHashSnapshot?> GetNaturalLanguageVectorHashAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase redisDb = redis.GetDatabase();
        string naturalLanguageVectorKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, memoryUnitId);
        HashEntry[] entries = await redisDb.HashGetAllAsync(naturalLanguageVectorKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        return entries.Length == 0
            ? null
            : new ConsistencyVectorHashSnapshot(naturalLanguageVectorKey, HashEntriesToMap(entries), ReadEmbeddingByteLength(entries));
    }

    private async Task<string?> FindFirstSemanticChunkKeyAsync(IDatabase redisDb, string tenantId, string memoryUnitId, CancellationToken ct)
    {
        string chunkZeroKey = IndexSchemaDefinitions.BuildSemanticChunkKey(tenantId, memoryUnitId, 0);
        if (await redisDb.KeyExistsAsync(chunkZeroKey).WaitAsync(ct).ConfigureAwait(false))
        {
            return chunkZeroKey;
        }

        IServer? server = GetAnyServer(redis);
        if (server is null)
        {
            return null;
        }

        await foreach (RedisKey key in server.KeysAsync(pattern: IndexSchemaDefinitions.BuildSemanticChunkKeyPattern(tenantId, memoryUnitId), pageSize: 1000).WithCancellation(ct))
        {
            if (IndexSchemaDefinitions.TryParseSemanticChunkKey(tenantId, key, out string parsedId, out _)
                && string.Equals(parsedId, memoryUnitId, StringComparison.Ordinal))
            {
                return key.ToString();
            }
        }

        return null;
    }

    private static IServer? GetAnyServer(IConnectionMultiplexer redis)
    {
        foreach (EndPoint endpoint in redis.GetEndPoints())
        {
            IServer server = redis.GetServer(endpoint);
            if (server.IsConnected)
            {
                return server;
            }
        }

        return null;
    }

    private static Dictionary<string, string> HashEntriesToMap(HashEntry[] entries)
    {
        Dictionary<string, string> map = new(StringComparer.OrdinalIgnoreCase);
        foreach (HashEntry entry in entries)
        {
            string? name = entry.Name.ToString();
            if (!string.IsNullOrEmpty(name))
            {
                map[name] = entry.Value.ToString() ?? string.Empty;
            }
        }

        return map;
    }

    private static int? ReadEmbeddingByteLength(HashEntry[] entries)
    {
        foreach (HashEntry entry in entries)
        {
            if (entry.Name == "embedding")
            {
                byte[]? raw = (byte[]?)entry.Value;
                return raw?.Length;
            }
        }

        return null;
    }
}
