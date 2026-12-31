// <copyright file="CleanupSemanticActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Indexing;

using Hexalith.Memories.Server.Activities;

using System.Net;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>Compensation activity that removes a memory unit from Redis Vector.</summary>
/// <remarks>Story 9.2 Task 4.7 extended this to delete the natural-language hash alongside the raw one.
/// <para><b>Return-value contract (note the semantic shift from pre-9.2):</b> returns <see langword="true"/>
/// when <b>either</b> the raw hash or the NL hash was deleted. Returns <see langword="false"/> only when
/// <b>neither</b> hash existed (a no-op cleanup, e.g., compensation for an event that failed before any
/// indexing took place). Callers that branched on the pre-9.2 "raw hash deleted" semantic must be audited
/// — consider reading the per-hash flags from the accompanying log instead.</para></remarks>
public sealed class CleanupSemanticActivity : WorkflowTraceLinkedActivity<CleanupInput, bool>
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<CleanupSemanticActivity> _logger;

    public CleanupSemanticActivity(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<CleanupSemanticActivity> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task<bool> RunActivityAsync(
        WorkflowActivityContext context,
        CleanupInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        IDatabase db = _redis.GetDatabase();
        if (input.Revision is { } revision)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(input.TenantId);
            ArgumentException.ThrowIfNullOrWhiteSpace(input.MemoryUnitId);
            ArgumentException.ThrowIfNullOrWhiteSpace(input.CaseId);
            string keys = SourcePublicationVisibility.Keys(input.TenantId, input.CaseId, input.MemoryUnitId, revision);
            bool raw = await RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId,
                revision, KeyFamily.RawVector, keys).ConfigureAwait(false);
            ActivityAuthority.Checkpoint();
            bool naturalLanguage = await RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId,
                revision, KeyFamily.NaturalLanguageVector, keys).ConfigureAwait(false);
            _logger.LogWarning("Compensation for {MemoryUnitId} removed raw vector {Raw} and natural language vector {NaturalLanguage}",
                input.MemoryUnitId, raw, naturalLanguage);
            return raw || naturalLanguage;
        }

        string hashKey = IndexSchemaDefinitions.BuildSemanticKey(input.TenantId, input.MemoryUnitId);
        IReadOnlyList<RedisKey> chunkKeys = await FindSemanticChunkKeysAsync(input.TenantId, input.MemoryUnitId).ConfigureAwait(false);

        // Story 9.2 Task 4.7: extend compensation to delete the NL semantic hash alongside the raw one.
        // Semantic cleanup is transactionally coupled for dual-embedding events — forking a second
        // activity would add dispatch complexity without isolating a failure mode. Idempotent: DEL is a
        // no-op on missing keys (the NL hash does not exist for SourceType != Event).
        string nlHashKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(input.TenantId, input.MemoryUnitId);

        ActivityAuthority.Checkpoint();
        long deleted = await RedisProjectionFence.DeleteCompatibilityHashesAsync(db, [hashKey, nlHashKey, .. chunkKeys]).ConfigureAwait(false);

        _logger.LogWarning(
            "Compensation: cleaned up {Deleted} Redis Vector documents for {MemoryUnitId}",
            deleted,
            input.MemoryUnitId);

        return deleted > 0;
    }

    private async Task<IReadOnlyList<RedisKey>> FindSemanticChunkKeysAsync(string tenantId, string memoryUnitId)
    {
        IServer? server = GetAnyServer(_redis);
        if (server is null)
        {
            return [];
        }

        List<RedisKey> keys = [];
        await foreach (RedisKey key in server.KeysAsync(pattern: IndexSchemaDefinitions.BuildSemanticChunkKeyPattern(tenantId, memoryUnitId)).WithCancellation(ActivityAuthority.Token))
        {
            if (IndexSchemaDefinitions.TryParseSemanticChunkKey(tenantId, key, out string parsedId, out _)
                && string.Equals(parsedId, memoryUnitId, StringComparison.Ordinal))
            {
                keys.Add(key);
            }
        }

        return keys;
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
}
