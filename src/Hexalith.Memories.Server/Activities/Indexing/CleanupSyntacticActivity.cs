// <copyright file="CleanupSyntacticActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Indexing;

using Hexalith.Memories.Server.Activities;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>Compensation activity that removes a memory unit from RediSearch.</summary>
public sealed class CleanupSyntacticActivity : WorkflowTraceLinkedActivity<CleanupInput, bool>
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<CleanupSyntacticActivity> _logger;

    public CleanupSyntacticActivity(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<CleanupSyntacticActivity> logger)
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

        string hashKey = IndexSchemaDefinitions.BuildSyntacticKey(input.TenantId, input.MemoryUnitId);
        IDatabase db = _redis.GetDatabase();
        bool deleted;
        if (input.Revision is { } revision)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(input.CaseId);
            hashKey = IndexSchemaDefinitions.BuildSyntacticKey(input.TenantId, input.CaseId, input.MemoryUnitId, revision);
            string keys = SourcePublicationVisibility.Keys(input.TenantId, input.CaseId, input.MemoryUnitId, revision);
            deleted = await RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId,
                revision, KeyFamily.Syntactic, keys).ConfigureAwait(false);
            ActivityAuthority.Checkpoint();
            deleted |= await RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId,
                revision, KeyFamily.SourceArtifact, keys).ConfigureAwait(false);
        }
        else
        {
            deleted = await RedisProjectionFence.DeleteCompatibilityHashesAsync(db, [hashKey]).ConfigureAwait(false) > 0;
        }

        _logger.LogWarning(
            "Compensation: cleaned up RediSearch key {Key} for {MemoryUnitId} (deleted={Deleted})",
            hashKey,
            input.MemoryUnitId,
            deleted);

        return deleted;
    }
}
