// <copyright file="DeleteCaseProjectionActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Cases;

using Hexalith.Memories.Server.Ingestion;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Options;
using Hexalith.Memories.Server.NaturalLanguage;
using StackExchange.Redis;

/// <summary>Deletes case and memory-unit projections idempotently.</summary>
internal sealed class DeleteCaseProjectionActivity(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
    IGraphQueryBuilder graphQueryBuilder, SourceInventoryStore? inventory = null, IWorkflowPayloadStore? payloadStore = null, IDaprWorkflowClient? workflowClient = null,
    IOptions<NaturalLanguageDescriptionOptions>? retryOptions = null,
    IAcceptedProjectionRevisionReader? revisionReader = null) : WorkflowActivity<CaseDeletionProjectionInput, bool>
{
    /// <inheritdoc/>
    public override async Task<bool> RunAsync(WorkflowActivityContext context, CaseDeletionProjectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        IDatabase db = redis.GetDatabase();
        NFalkorDB.FalkorDB falkor = new(falkorDb.GetDatabase());

        await new DeleteMemoryUnitProjectionActivity(redis, falkorDb, graphQueryBuilder, inventory,
            payloadStore: payloadStore, workflowClient: workflowClient, retryOptions: retryOptions, revisionReader: revisionReader)
            .DeleteUnitsAsync(db, falkor, input.TenantId, input.CaseId, input.MemoryUnitIds, token: ActivityAuthority.Token, caseDeletion: true, failureDigests: input.FailureDigests).ConfigureAwait(false);

        // A newly authorized candidate outside this request must first be discovered
        // and erased with its own proof. Close admission before removing the graph.
        // Leave the Redis case discoverable until both graph commands acknowledge.
        const string close = TenantIngestionOwnership.CheckPendingGraphWrites + "\n" + """
            if redis.call('ZCARD',KEYS[2])~=0 or redis.call('SCARD',KEYS[3])~=0
                or redis.call('ZLEXCOUNT',KEYS[4],'['..prefix,'('..ARGV[1])~=0 then return 0 end
            """;
        if ((long)await TenantIngestionOwnership.WriteAsync(db, input.TenantId, "redis.call('SET',KEYS[1],'1') return 1",
            [PersistFailedUnitActivity.BuildCaseFenceKey(input.TenantId, input.CaseId),
                PersistFailedUnitActivity.BuildSortedSetKey(input.TenantId, input.CaseId),
                SourceInventoryStore.RetryCandidates(input.TenantId, input.CaseId), TenantIngestionOwnership.FileCandidates(input.TenantId)],
            [TenantIngestionOwnership.FileCandidateLimit(input.CaseId),
                TenantIngestionOwnership.Operations(input.TenantId), TenantIngestionOwnership.ProjectionPrefix(input.CaseId)],
            token: ActivityAuthority.Token, precondition: close, ownedKeyCount: 1).ConfigureAwait(false) != 1)
        {
            throw new InvalidOperationException("failed-unit-case-index-changed-during-erasure");
        }

        (string caseDelQuery, IDictionary<string, object> caseDelParams) = graphQueryBuilder.BuildDeleteCaseNode(input.CaseId);
        ActivityAuthority.Checkpoint();
        await falkor.SelectGraph(input.TenantId).QueryAsync(caseDelQuery, caseDelParams).ConfigureAwait(false);
        (string siblingQuery, IDictionary<string, object> siblingParameters) = graphQueryBuilder.BuildDeleteSiblingCaseProjections(input.CaseId);
        ActivityAuthority.Checkpoint();
        await falkor.SelectGraph(input.TenantId).QueryAsync(siblingQuery, siblingParameters).ConfigureAwait(false);
        string caseKey = $"{input.TenantId}:case:{input.CaseId}";
        ActivityAuthority.Checkpoint();
        await db.KeyDeleteAsync([caseKey + ":members", caseKey + ":activity", caseKey + ":activity:summary", caseKey]).ConfigureAwait(false);
        return true;
    }

}
