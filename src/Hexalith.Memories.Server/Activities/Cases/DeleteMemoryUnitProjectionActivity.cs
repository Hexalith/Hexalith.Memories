// <copyright file="DeleteMemoryUnitProjectionActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Cases;

using Hexalith.Memories.Server.NaturalLanguage;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.EventStore.Keys;

using Microsoft.Extensions.Options;
using StackExchange.Redis;

/// <summary>Deletes memory-unit read-model projections idempotently.</summary>
internal sealed class DeleteMemoryUnitProjectionActivity(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
    IGraphQueryBuilder graphQueryBuilder,
    SourceInventoryStore? inventory = null, IConfiguration? configuration = null, IHostEnvironment? environment = null,
    IWorkflowPayloadStore? payloadStore = null, IDaprWorkflowClient? workflowClient = null,
    IOptions<NaturalLanguageDescriptionOptions>? retryOptions = null,
    IAcceptedProjectionRevisionReader? revisionReader = null) : WorkflowActivity<MemoryUnitDeletionProjectionInput, bool>
{
    /// <inheritdoc/>
    public override async Task<bool> RunAsync(WorkflowActivityContext context, MemoryUnitDeletionProjectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        IDatabase db = redis.GetDatabase();
        NFalkorDB.FalkorDB falkor = new(falkorDb.GetDatabase());

        if (input.Revision is { } revision)
        {
            if (input.AnnotationMemoryUnitIds.Count != 0)
            {
                throw new ArgumentException("Revision compensation cannot erase annotations.", nameof(input));
            }

            await FailedNaturalLanguageEmbeddingRegistry.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision)
                .ConfigureAwait(false);
            string keys = SourcePublicationVisibility.Keys(input.TenantId, input.CaseId, input.MemoryUnitId, revision);
            (string query, IDictionary<string, object> parameters) = graphQueryBuilder.BuildCompensateProjection(
                input.TenantId, input.CaseId, input.MemoryUnitId, revision);
            ActivityAuthority.Checkpoint();
            await Task.WhenAll(
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.Syntactic, keys),
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.RawVector, keys),
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.NaturalLanguageVector, keys),
                RedisProjectionFence.CompensateAsync(db, input.TenantId, input.CaseId, input.MemoryUnitId, revision, KeyFamily.SourceArtifact, keys),
                falkor.SelectGraph(input.TenantId).QueryAsync(query, parameters).WaitAsync(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            return true;
        }

        await DeleteUnitsAsync(db, falkor, input.TenantId, input.CaseId, [.. input.AnnotationMemoryUnitIds, input.MemoryUnitId],
            token: ActivityAuthority.Token, failureDigests: input.FailureDigests)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>Refuses known conflicts across the entire request before installing any terminal fences.</summary>
    internal async Task DeleteUnitsAsync(IDatabase db, NFalkorDB.FalkorDB falkor, string tenantId, string caseId,
        IReadOnlyList<string> units, (RedisKey Inventory, RedisValue Snapshot, RedisValue Authority)? unscheduled = null,
        CancellationToken token = default, bool caseDeletion = false, IReadOnlyDictionary<string, string>? failureDigests = null)
    {
        Dictionary<string, (RedisValue[] Retries, RedisValue[] Producer, string Failure, bool Reference)> observations = new(StringComparer.Ordinal);
        var registry = await RedisProjectionFence.ReadCaseRegistryAsync(db, tenantId, units.Count, token).ConfigureAwait(false);
        async Task<(RedisValue[] Retries, RedisValue[] Producer, string Failure, bool Reference)> ObserveAsync(string unit)
        {
            RedisValue[] producer = await UnitOwnershipAuthority.ObserveErasureAsync(db, tenantId, caseId, unit, unscheduled?.Authority ?? default)
                .WaitAsync(token).ConfigureAwait(false);
            // Without native reads, independently reconciled compatibility units
            // (including legacy nl: addresses) retain their ordinary ownership path.
            bool reference = caseDeletion && (revisionReader is not null || producer[0].IsNullOrEmpty)
                && CommittedMemoryUnitProjectionReader.IsGraphReference(tenantId, unit);
            if (!reference && revisionReader is not null && !await revisionReader.AllowsErasureAsync(tenantId, caseId, unit, token).ConfigureAwait(false))
            {
                throw new InvalidOperationException("projection-committed-owner-unverified");
            }
            RedisValue[] retries = await FailedNaturalLanguageEmbeddingRegistry.ObserveErasureAsync(db, tenantId, caseId, unit, token)
                .ConfigureAwait(false);
            var failure = await RedisProjectionFence.VerifyInventoryAsync(db, tenantId, caseId, unit, unscheduled: unscheduled,
                producerProof: producer, requireStub: reference, observeFailure: true, registry: registry, token: token).WaitAsync(token).ConfigureAwait(false);
            string snapshot = failure.ToString();
            if (FailedUnitsRegistry.RetainedSources(snapshot, tenantId, caseId, unit).Count != 0 && payloadStore is null)
            {
                throw new InvalidOperationException("workflow-payload-store-required");
            }
            if (failureDigests is not null)
            {
                string? expected = failureDigests.GetValueOrDefault(unit);
                // Only a prior terminal turn for this case can explain an already
                // consumed failure. The fence below compares the exact fields again.
                if (snapshot.Length > 0 ? RedisProjectionFence.FailureDigest(snapshot) != expected
                    : expected is not null && await db.StringGetAsync(SourcePublicationVisibility.Tombstone(tenantId, unit))
                        .WaitAsync(token).ConfigureAwait(false) != "case:" + caseId)
                {
                    throw new InvalidOperationException("failed-unit-changed-during-erasure");
                }
            }
            await CheckGraphAsync(falkor, tenantId, graphQueryBuilder.BuildCheckUnitErasure(caseId, unit, false, unscheduled is not null, reference), token)
                .ConfigureAwait(false);
            return (retries, producer, snapshot, reference);
        }

        // Keep individual annotation cascades ordered. Case deletion validates every
        // unit before the first destructive batch, then rechecks each owner at mutation.
        int batchSize = caseDeletion ? RedisProjectionFence.ErasureBatchSize : 1;
        foreach (var batch in units.Chunk(batchSize))
        {
            ActivityAuthority.Checkpoint();
            var proofs = await Task.WhenAll(batch.Select(ObserveAsync)).ConfigureAwait(false);
            for (int i = 0; i < batch.Length; i++) { observations[batch[i]] = proofs[i]; }
        }
        // An opaque graph endpoint can overlap another unit's payload address.
        // Settle its exact stub proof first, before any regular unit is fenced.
        foreach (var (unit, proof) in observations.Where(entry => entry.Value.Reference))
        {
            ActivityAuthority.Checkpoint();
            await DeleteOneAsync(db, falkor, tenantId, caseId, unit, proof, unscheduled, token, registry).ConfigureAwait(false);
        }
        foreach (var batch in observations.Where(entry => !entry.Value.Reference).Chunk(batchSize))
        {
            ActivityAuthority.Checkpoint();
            await Task.WhenAll(batch.Select(entry => DeleteOneAsync(db, falkor, tenantId, caseId, entry.Key,
                entry.Value, unscheduled, token, registry))).ConfigureAwait(false);
        }
    }

    private static async Task<bool> CheckGraphAsync(NFalkorDB.FalkorDB falkor, string tenant,
        (string Query, IDictionary<string, object> Parameters) command, CancellationToken token)
    {
        ActivityAuthority.Checkpoint();
        token.ThrowIfCancellationRequested();
        var result = await falkor.SelectGraph(tenant).QueryAsync(command.Query, command.Parameters)
            .WaitAsync(TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        return ReadErasureScope(result);
    }

    private static async Task<bool> WriteGraphTombstoneAsync(IDatabase db, NFalkorDB.FalkorDB falkor, string tenant,
        (string Query, IDictionary<string, object> Parameters) command, CancellationToken token)
    {
        NFalkorDB.ResultSet? result = null;
        await TenantIngestionOwnership.GraphWriteAsync(
            db,
            tenant,
            async () =>
            {
                result = await falkor.SelectGraph(tenant).QueryAsync(command.Query, command.Parameters)
                    .WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            },
            token).ConfigureAwait(false);
        return ReadErasureScope(result);
    }

    private static bool ReadErasureScope(NFalkorDB.ResultSet? result)
    {
        string? scope = result is { Count: 1 } ? result.Single().GetValue<string>("scope") : null;
        return scope switch
        {
            "stub" => true,
            "unit" => false,
            _ => throw new InvalidOperationException("projection-graph-erasure-owner-invalid"),
        };
    }

    private async Task DeleteOneAsync(IDatabase db, NFalkorDB.FalkorDB falkor, string tenantId, string caseId, string memoryUnitId,
        (RedisValue[] Retries, RedisValue[] Producer, string Failure, bool Reference) proof, (RedisKey Inventory, RedisValue Snapshot, RedisValue Authority)? unscheduled, CancellationToken token,
        ILookup<string, RedisValue>? registry)
    {
        // Fence both writers with fresh ownership checks before any destructive operation.
        ActivityAuthority.Checkpoint();
        bool history = (long)await RedisProjectionFence.VerifyInventoryAsync(db, tenantId, caseId, memoryUnitId,
            installFence: true, retryProof: proof.Retries, unscheduled: unscheduled, producerProof: proof.Producer,
            requireStub: proof.Reference, failureProof: proof.Failure, registry: registry, token: token).WaitAsync(token).ConfigureAwait(false) != 0;
        bool stub = await WriteGraphTombstoneAsync(db, falkor, tenantId, graphQueryBuilder.BuildCheckUnitErasure(caseId, memoryUnitId, true,
            unscheduled is not null, proof.Reference), token).ConfigureAwait(false);
        if (proof.Reference)
        {
            // Opaque endpoint IDs can overlap compatibility chunk and workflow
            // addresses. Only the positively identified graph endpoint is erasable.
            ActivityAuthority.Checkpoint();
            await CheckGraphAsync(falkor, tenantId, graphQueryBuilder.BuildEraseUnitProjections(caseId, memoryUnitId, requireStub: true), token)
                .ConfigureAwait(false);
            return;
        }

        RedisKey[] semanticKeys = unscheduled is not null || (stub && !history)
            ? []
            : await SemanticKeyDiscovery.FindAsync(db, tenantId, memoryUnitId, token).ConfigureAwait(false);
        await FailedNaturalLanguageEmbeddingRegistry.PurgeObservedUnitAsync(db, tenantId, caseId, memoryUnitId, proof.Retries, token)
            .ConfigureAwait(false);
        if (payloadStore is not null)
        {
            var ledger = new WorkflowPayloadLedger(redis);
            await ledger.PurgeAsync(tenantId, memoryUnitId, payloadStore, token).ConfigureAwait(false);
            foreach (var source in FailedUnitsRegistry.RetainedSources(proof.Failure, tenantId, caseId, memoryUnitId))
            {
                await ledger.PurgeRetainedSourceAsync(source, payloadStore, token).ConfigureAwait(false);
            }
        }
        else if (await db.KeyExistsAsync(WorkflowPayloadLedger.Key(tenantId, memoryUnitId)).WaitAsync(token).ConfigureAwait(false))
        {
            throw new InvalidOperationException("workflow-payload-store-required");
        }
        await RetryWorkflowErasure.PurgeAsync(workflowClient, tenantId, memoryUnitId, token,
            retryOptions?.Value.LegacyRetrySchedulersDrainedForErasure == true).ConfigureAwait(false);
        if (environment?.IsProduction() == false && configuration?.GetValue("Memories:Testing:EnableSourceInventoryQualification", false) == true
            && configuration.GetValue("Memories:Testing:UseFakeEmbedding", false))
        {
            int delay = Math.Clamp(configuration.GetValue("Memories:Testing:SourceInventoryDeletionDelayMilliseconds", 0), 0, 5000);
            if (delay > 0)
            {
                await Task.Delay(delay, ActivityAuthority.Token).ConfigureAwait(false);
            }
        }
        // The atomic pair erasure needs all physical documents intact for its final
        // membership check. Only then remove any remaining compatibility addresses.
        ActivityAuthority.Checkpoint();
        await CheckGraphAsync(falkor, tenantId, graphQueryBuilder.BuildEraseUnitProjections(caseId, memoryUnitId, unscheduled is not null), token).ConfigureAwait(false);
        // An unscheduled producer has no Redis output. The reconciler settles its exact retained admission.
        if (unscheduled is not null)
        {
            // The installed unit tombstone prevents this producer ever rejoining.
            await db.SortedSetRemoveAsync(TenantIngestionOwnership.FileCandidates(tenantId),
                TenantIngestionOwnership.ProjectionPrefix(caseId) + memoryUnitId).WaitAsync(token).ConfigureAwait(false);
            return;
        }
        ActivityAuthority.Checkpoint();
        await RedisProjectionFence.DeleteAllPairsAsync(db, tenantId, caseId, memoryUnitId, semanticKeys, proof.Failure, registry, token).ConfigureAwait(false);
        if (inventory is not null)
        {
            await inventory.MarkDeletedAsync(tenantId, memoryUnitId, token).ConfigureAwait(false);
        }
    }
}
