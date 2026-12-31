// <copyright file="CheckIdempotencyActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Ingestion;

using Hexalith.Memories.Server.Activities;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Ingestion;

using StackExchange.Redis;

/// <summary>DAPR Workflow activity that checks whether a source has already been ingested (dedup).</summary>
public sealed class CheckIdempotencyActivity : WorkflowTraceLinkedActivity<IdempotencyInput, IdempotencyResult>
{
    private readonly IConnectionMultiplexer _redis;

    public CheckIdempotencyActivity([FromKeyedServices("redis")] IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    /// <inheritdoc/>
    protected override async Task<IdempotencyResult> RunActivityAsync(
        WorkflowActivityContext context,
        IdempotencyInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.SourceUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.CaseId);

        IDatabase db = _redis.GetDatabase();

        // Story 18.4 — token precedence: when an explicit idempotency token is supplied, the token-keyed
        // record is the authoritative dedup identity. Fall back to the sourceUri natural key (the historical
        // behavior, and the permanent record Stories 18.5/18.6 rely on) when the token is absent or its
        // record does not yet exist.
        if (!string.IsNullOrWhiteSpace(input.IdempotencyToken))
        {
            string defaultScope = input.RefreshExistingSource
                ? Hexalith.Memories.Server.Ingestion.IngestionAcceptanceIdentity.OperationIngestRefresh
                : Hexalith.Memories.Server.Ingestion.IngestionAcceptanceIdentity.OperationIngestFile;
            (string operationScope, string rawToken) = DedupKeyBuilder.DecodeScopedToken(input.IdempotencyToken, defaultScope);
            string tokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, operationScope, rawToken);
            IdempotencyResult tokenResult = await CheckKeyAsync(db, tokenKey, input).ConfigureAwait(false);
            if (!tokenResult.IsDuplicate && input.RefreshExistingSource)
            {
                string legacyTokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, rawToken);
                if (!string.Equals(legacyTokenKey, tokenKey, StringComparison.Ordinal)
                    && await db.KeyExistsAsync("refresh-token-binding:" + legacyTokenKey).ConfigureAwait(false))
                {
                    tokenResult = await CheckKeyAsync(db, legacyTokenKey, input).ConfigureAwait(false);
                }
            }

            if (tokenResult.IsDuplicate)
            {
                if (input.RefreshExistingSource)
                {
                    ActivityAuthority.Checkpoint();
                    RedisValue current = await db.StringGetAsync(DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri)).ConfigureAwait(false);
                    ActivityAuthority.Checkpoint();
                    bool erased = await db.KeyExistsAsync(Hexalith.Memories.Server.Ingestion.SourcePublicationVisibility.Tombstone(
                        input.TenantId, tokenResult.ExistingMemoryUnitId!)).ConfigureAwait(false);
                    return tokenResult with { IsSuperseded = erased || current.ToString() != tokenResult.ExistingMemoryUnitId };
                }
                return tokenResult with { MatchedToken = true };
            }
        }

        if (input.RefreshExistingSource) { return new IdempotencyResult(false, null); }
        string sourceKey = DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri);
        return await CheckKeyAsync(db, sourceKey, input).ConfigureAwait(false);
    }

    private static async Task<IdempotencyResult> CheckKeyAsync(IDatabase db, string dedupKey, IdempotencyInput input)
    {
        ActivityAuthority.Checkpoint();
        RedisValue existing = await db.StringGetAsync(dedupKey).ConfigureAwait(false);

        if (PreflightDedupReservation.IsTransientReservation(existing.ToString()))
        {
            return new IdempotencyResult(false, null);
        }

        // Refresh tokens retain the explicit superseded result above. Ordinary
        // duplicates need a live winner at the exact pointer observed here.
        if (existing.IsNullOrEmpty) { return new(false, null); }
        if (!input.RefreshExistingSource)
        {
            const string check = """
                if redis.call('GET',KEYS[1])~=ARGV[1] then return 0 end
                return redis.call('EXISTS',KEYS[2],KEYS[3],KEYS[4])==0 and 1 or 0
                """;
            ActivityAuthority.Checkpoint();
            RedisResult live = await db.ScriptEvaluateAsync(check,
                [dedupKey, TenantIngestionOwnership.Fence(input.TenantId), PersistFailedUnitActivity.BuildCaseFenceKey(input.TenantId, input.CaseId),
                    SourcePublicationVisibility.Tombstone(input.TenantId, existing.ToString())], [existing]).ConfigureAwait(false);
            if ((long)live != 1) { return new(false, null); }
        }

        return new(true, existing.ToString());
    }
}
