namespace Hexalith.Memories.Server.Activities.Indexing;

using Hexalith.Memories.Server.Activities;

using System.Text.Json;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Serialization;

using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>DAPR Workflow activity that indexes a memory unit in FalkorDB (graph database).</summary>
public sealed partial class IndexGraphActivity : WorkflowTraceLinkedActivity<IndexInput, IndexResult>
{
    private static readonly TimeSpan GraphOperationTimeout = TimeSpan.FromSeconds(10);

    private readonly IConnectionMultiplexer _falkorDb;
    private readonly IConnectionMultiplexer _redis;
    private readonly IGraphQueryBuilder _graphQueryBuilder;
    private readonly ILogger<IndexGraphActivity> _logger;
    private readonly IWorkflowPayloadStore? _payloadStore;

    /// <summary>Initializes production graph writes with independent tenant write authority.</summary>
    /// <param name="falkorDb">The graph connection.</param>
    /// <param name="graphQueryBuilder">The parameterized query builder.</param>
    /// <param name="logger">The activity logger.</param>
    /// <param name="payloadStore">The claim-check reader.</param>
    /// <param name="redis">The tenant ownership connection.</param>
    public IndexGraphActivity(
        [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
        IGraphQueryBuilder graphQueryBuilder,
        ILogger<IndexGraphActivity> logger,
        IWorkflowPayloadStore? payloadStore,
        [FromKeyedServices("redis")] IConnectionMultiplexer redis)
    {
        ArgumentNullException.ThrowIfNull(redis);
        _falkorDb = falkorDb;
        _redis = redis;
        _graphQueryBuilder = graphQueryBuilder;
        _logger = logger;
        _payloadStore = payloadStore;
    }

    /// <inheritdoc/>
    protected override async Task<IndexResult> RunActivityAsync(
        WorkflowActivityContext context,
        IndexInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        IngestionIdentityGuard.Scope(input.TenantId, input.SourceUri);
        IngestionIdentityGuard.Handle(input.CaseId);
        IngestionIdentityGuard.Handle(input.MemoryUnitId);
        string content = await ResolveContentAsync(input).ConfigureAwait(false);

        NFalkorDB.FalkorDB falkor = new(_falkorDb.GetDatabase());
        string graphId = input.TenantId;

        IDatabase ownershipStore = _redis.GetDatabase();
        if (input.Revision is not null)
        {
            DateTimeOffset projectedAt = DateTimeOffset.UtcNow;
            (string projectionQuery, IDictionary<string, object> projectionParameters) = _graphQueryBuilder.BuildWriteProjection(
                input,
                content,
                JsonSerializer.Serialize(
                    PersistenceModelMapper.ToStored(input.Metadata),
                    MemoriesPersistenceJsonContext.Options),
                projectedAt);
            NFalkorDB.ResultSet? acknowledged = null;
            await TenantIngestionOwnership.GraphWriteAsync(
                ownershipStore,
                input.TenantId,
                async () =>
                {
                    acknowledged = await falkor.SelectGraph(graphId)
                        .QueryAsync(projectionQuery, projectionParameters)
                        .WaitAsync(GraphOperationTimeout)
                        .ConfigureAwait(false);
                },
                ActivityAuthority.Token, projection: input).ConfigureAwait(false);
            if (acknowledged is null || !acknowledged.Any())
            {
                ActivityAuthority.Checkpoint();
                var check = _graphQueryBuilder.BuildCheckSupersededProjection(input);
                if (!(await falkor.SelectGraph(graphId).QueryAsync(check.Query, check.Parameters)
                    .WaitAsync(GraphOperationTimeout).ConfigureAwait(false)).Any())
                {
                    throw new InvalidOperationException("graph-projection-write-refused");
                }
            }
            else
            {
                TryEmitStubResolvedTelemetry(acknowledged, input, projectedAt);
                if (input.CausationId == input.MemoryUnitId) { LogCausationIdSelfEdgeSkipped(_logger, input.MemoryUnitId); }
                if (input.CorrelationId == input.MemoryUnitId) { LogCorrelationIdSelfEdgeSkipped(_logger, input.MemoryUnitId); }
                _logger.LogInformation("Indexed memory unit {MemoryUnitId} in FalkorDB graph for tenant {TenantId}",
                    input.MemoryUnitId, input.TenantId);
            }

            return new IndexResult("graph", input.MemoryUnitId, input.TenantId);
        }

        // Build every command before acquiring durable authority. Local validation
        // cannot leave an operation waiting for an acknowledgement that will never arrive.
        var graph = falkor.SelectGraph(graphId);
        var caseCommand = _graphQueryBuilder.BuildMergeCaseNode(input.CaseId);
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        var unitCommand = _graphQueryBuilder.BuildMergeMemoryUnitNode(
            input.MemoryUnitId,
            input.CaseId,
            content,
            input.ContentHash,
            input.SourceUri,
            input.SourceType,
            input.EmbeddingProvider,
            input.EmbeddingModel,
            input.EmbeddingDimensions,
            input.IngestedBy,
            input.IngestedAt,
            JsonSerializer.Serialize(
                PersistenceModelMapper.ToStored(input.Metadata),
                MemoriesPersistenceJsonContext.Options));
        List<(string Query, IDictionary<string, object> Parameters)> edges =
        [
            _graphQueryBuilder.BuildMergeEdge(input.CaseId, input.MemoryUnitId, EdgeType.Contains, EdgeTypeDefaults.Contains, EdgeOrigin.Explicit),
        ];
        if (input.CausationId == input.MemoryUnitId) { LogCausationIdSelfEdgeSkipped(_logger, input.MemoryUnitId); }
        else if (!string.IsNullOrWhiteSpace(input.CausationId))
        {
            edges.Add(_graphQueryBuilder.BuildMergeStubNode(input.CausationId, nowUtc, input.CaseId));
            edges.Add(_graphQueryBuilder.BuildMergeEdge(input.CausationId, input.MemoryUnitId, EdgeType.CausedBy, EdgeTypeDefaults.CausedBy, EdgeOrigin.Explicit));
        }
        if (input.CorrelationId == input.MemoryUnitId) { LogCorrelationIdSelfEdgeSkipped(_logger, input.MemoryUnitId); }
        else if (!string.IsNullOrWhiteSpace(input.CorrelationId))
        {
            edges.Add(_graphQueryBuilder.BuildMergeStubNode(input.CorrelationId, nowUtc, input.CaseId));
            edges.Add(_graphQueryBuilder.BuildMergeEdge(input.CorrelationId, input.MemoryUnitId, EdgeType.CorrelatedWith, EdgeTypeDefaults.CorrelatedWith, EdgeOrigin.Explicit));
        }

        string? writeIdentity = await TenantIngestionOwnership.TryBeginOperationAsync(ownershipStore, input.TenantId, ActivityAuthority.Token, input).ConfigureAwait(false);
        if (writeIdentity is null)
        {
            return new IndexResult("graph", input.MemoryUnitId, input.TenantId);
        }

        bool pending = false;
        async Task<NFalkorDB.ResultSet> ExecuteAsync((string Query, IDictionary<string, object> Parameters) command)
        {
            ActivityAuthority.Checkpoint();
            pending = true;
            try
            {
                var result = await graph.QueryAsync(command.Query, command.Parameters).WaitAsync(GraphOperationTimeout).ConfigureAwait(false);
                pending = false;
                return result;
            }
            catch (RedisServerException error) when (TenantIngestionOwnership.IsDefiniteGraphRejection(error))
            {
                pending = false;
                throw;
            }
        }

        try
        {
            await ExecuteAsync(caseCommand).ConfigureAwait(false);
            NFalkorDB.ResultSet mergeResult = await ExecuteAsync(unitCommand).ConfigureAwait(false);
            if (GraphQueryBuilder.WasMergeApplied(mergeResult))
            {
                TryEmitStubResolvedTelemetry(mergeResult, input, nowUtc);
                foreach (var edge in edges) { await ExecuteAsync(edge).ConfigureAwait(false); }
            }
        }
        finally
        {
            if (!pending)
            {
                await TenantIngestionOwnership.CompleteOperationAsync(ownershipStore, input.TenantId, writeIdentity).ConfigureAwait(false);
            }
        }

        _logger.LogInformation("Indexed memory unit {MemoryUnitId} in FalkorDB graph for tenant {TenantId}", input.MemoryUnitId, input.TenantId);
        return new IndexResult("graph", input.MemoryUnitId, input.TenantId);
    }

    [LoggerMessage(EventId = 9155, Level = LogLevel.Debug, Message = "CorrelationId self-edge skipped for memory unit {MemoryUnitId} (CorrelationId == MemoryUnitId).")]
    private static partial void LogCorrelationIdSelfEdgeSkipped(ILogger logger, string memoryUnitId);

    [LoggerMessage(EventId = 9156, Level = LogLevel.Debug, Message = "CausationId self-edge skipped for memory unit {MemoryUnitId} (CausationId == MemoryUnitId).")]
    private static partial void LogCausationIdSelfEdgeSkipped(ILogger logger, string memoryUnitId);

    [LoggerMessage(EventId = 9154, Level = LogLevel.Information, Message = "Stub node resolved: tenant={TenantId}, memoryUnitId={MemoryUnitId}, causingEventId={CausingEventId}, stubCreatedAt={StubCreatedAt}, resolvedAt={ResolvedAt}.")]
    private static partial void LogStubResolved(
        ILogger logger,
        string tenantId,
        string memoryUnitId,
        string causingEventId,
        string stubCreatedAt,
        string resolvedAt);

    private void TryEmitStubResolvedTelemetry(NFalkorDB.ResultSet mergeResult, IndexInput input, DateTimeOffset resolvedAt)
    {
        // The merge returns previousIsStub, stubCreatedAt and applied. When previousIsStub is
        // true, the MERGE transitioned a pre-existing stub to a full node (out-of-order resolution).
        if (mergeResult is null || mergeResult.Count == 0)
        {
            return;
        }

        try
        {
            foreach (NFalkorDB.Record record in mergeResult)
            {
                bool previousIsStub = TryReadBool(record, "previousIsStub");
                if (!previousIsStub)
                {
                    continue;
                }

                string stubCreatedAt = TryReadString(record, "stubCreatedAt") ?? "unknown";
                LogStubResolved(
                    _logger,
                    input.TenantId,
                    input.MemoryUnitId,
                    input.CausationId ?? string.Empty,
                    stubCreatedAt,
                    resolvedAt.ToString("o"));
                return;
            }
        }
        catch (Exception ex)
        {
            // Telemetry must never mask a successful index operation — swallow and log at Debug.
            _logger.LogDebug(ex, "Failed to extract previousIsStub from MERGE result for {MemoryUnitId}.", input.MemoryUnitId);
        }
    }

    private static bool TryReadBool(NFalkorDB.Record record, string column)
    {
        try
        {
            return record.GetValue<bool>(column);
        }
        catch
        {
            return false;
        }
    }

    private static string? TryReadString(NFalkorDB.Record record, string column)
    {
        try
        {
            return record.GetValue<string>(column);
        }
        catch
        {
            return null;
        }
    }

    private async Task<string> ResolveContentAsync(IndexInput input)
    {
        if (input.ContentReference is null)
        {
            return input.Content;
        }

        byte[] contentBytes = await RequirePayloadStore()
            .ReadAsync(
                input.ContentReference,
                input.TenantId,
                input.MemoryUnitId,
                WorkflowPayloadKind.ExtractedText,
                ActivityAuthority.Token)
            .ConfigureAwait(false);
        return System.Text.Encoding.UTF8.GetString(contentBytes);
    }

    private IWorkflowPayloadStore RequirePayloadStore()
        => _payloadStore ?? throw new WorkflowPayloadException("PAYLOAD_STORE_UNAVAILABLE", "graph-content");
}
