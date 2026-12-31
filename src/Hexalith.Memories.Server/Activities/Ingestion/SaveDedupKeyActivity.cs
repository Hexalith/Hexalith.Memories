// <copyright file="SaveDedupKeyActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Ingestion;

using Hexalith.Memories.Server.Activities;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Ingestion;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using StackExchange.Redis;

/// <summary>DAPR Workflow activity that persists a dedup key to Redis after successful ingestion.</summary>
public sealed class SaveDedupKeyActivity : WorkflowTraceLinkedActivity<DedupKeyInput, DedupKeySaveResult>
{
    // Reading the pointer, testing both units and promoting a preflight
    // reservation must share one Redis turn with no unguarded fallback.
    private const string CheckSave = """
        if redis.call('EXISTS',unpack(KEYS,2,#KEYS-2))~=0 then return 'closed' end
        local current=redis.call('GET',KEYS[1])
        if current and current~=ARGV[1] and redis.call('EXISTS',ARGV[3]..current)==0 then
            return 'winner:'..current
        end
        """;

    private const string SaveScript = """
        redis.call('SET',KEYS[1],ARGV[2])
        return 'saved'
        """;

    private readonly IConnectionMultiplexer _redis;

    public SaveDedupKeyActivity([FromKeyedServices("redis")] IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    /// <inheritdoc/>
    protected override async Task<DedupKeySaveResult> RunActivityAsync(
        WorkflowActivityContext context,
        DedupKeyInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.DedupKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.MemoryUnitId);

        // A historical source key can be indistinguishable from a token key
        // for a shorter case ending before ":tok". Require every possible case
        // to be open. New inputs carry and verify their exact owner.
        string[] parts = input.DedupKey.Split(':');
        if (parts.Length < 4 || parts[0] != "dedup" || string.IsNullOrWhiteSpace(parts[1]) || string.IsNullOrWhiteSpace(parts[^1]))
        {
            throw new InvalidOperationException("dedup-scope-invalid");
        }

        string tenant = parts[1];
        List<string> cases = [string.Join(':', parts[2..^1])];
        if (parts.Length >= 5 && parts[^2] == "tok") { cases.Add(string.Join(':', parts[2..^2])); }
        if (parts.Length >= 6 && parts[^3] == "tok") { cases.Add(string.Join(':', parts[2..^3])); }
        if (input.TenantId is not null || input.CaseId is not null)
        {
            if (input.TenantId != tenant || input.CaseId is null || !cases.Contains(input.CaseId, StringComparer.Ordinal))
            {
                throw new InvalidOperationException("dedup-scope-invalid");
            }
            cases = [input.CaseId];
        }

        foreach (string caseId in cases) { IngestionIdentityGuard.Handle(caseId); }
        ActivityAuthority.Checkpoint();
        RedisResult result = await TenantIngestionOwnership.WriteAsync(_redis.GetDatabase(), tenant, SaveScript,
            [input.DedupKey, SourcePublicationVisibility.Tombstone(tenant, input.MemoryUnitId),
                .. cases.Select(caseId => (RedisKey)PersistFailedUnitActivity.BuildCaseFenceKey(tenant, caseId))],
            [PreflightDedupReservation.ReservedValue, input.MemoryUnitId, SourcePublicationVisibility.Tombstone(tenant, string.Empty)],
            ownedKeyCount: 1, ownershipCheck: CheckSave)
            .ConfigureAwait(false);
        string outcome = result.ToString();
        if (outcome == "saved") { return DedupKeySaveResult.Saved(input.MemoryUnitId); }
        if (outcome.StartsWith("winner:", StringComparison.Ordinal) && outcome.Length > 7)
        {
            return DedupKeySaveResult.DuplicateExisting(outcome[7..]);
        }

        throw new InvalidOperationException("dedup-publication-refused");
    }
}
