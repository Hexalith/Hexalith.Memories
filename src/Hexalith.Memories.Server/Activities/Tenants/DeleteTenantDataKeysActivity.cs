// <copyright file="DeleteTenantDataKeysActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Microsoft.Extensions.Options;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>Tenant deletion activity that cleans up Redis data keys not covered by FT.DROPINDEX DD
/// and purges Dapr-state EventStore mappings/observations (review D3 / ADR-IDA-001).</summary>
public sealed partial class DeleteTenantDataKeysActivity : WorkflowActivity<TenantDeletionInput, bool>
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IWorkflowPayloadStore? _payloadStore;
    private readonly IDaprWorkflowClient? _workflowClient;
    private readonly bool _legacySchedulersDrained;
    private readonly IAggregateCaseMappingStore _aggregateCaseMappingStore;
    private readonly IObservedEventTypeStore _observedEventTypeStore;
    private readonly IHostApplicationLifetime _hostApplicationLifetime;
    private readonly ILogger<DeleteTenantDataKeysActivity> _logger;

    /// <summary>Initializes the compatible tenant cleanup API.</summary>
    /// <param name="redis">The Redis connection.</param>
    /// <param name="aggregateCaseMappingStore">The mapping store.</param>
    /// <param name="observedEventTypeStore">The observed event store.</param>
    /// <param name="hostApplicationLifetime">The host cancellation source.</param>
    /// <param name="logger">The activity logger.</param>
    public DeleteTenantDataKeysActivity([FromKeyedServices("redis")] IConnectionMultiplexer redis,
        IAggregateCaseMappingStore aggregateCaseMappingStore, IObservedEventTypeStore observedEventTypeStore,
        IHostApplicationLifetime hostApplicationLifetime, ILogger<DeleteTenantDataKeysActivity> logger)
        : this(redis, aggregateCaseMappingStore, observedEventTypeStore, hostApplicationLifetime, logger, null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DeleteTenantDataKeysActivity"/> class.</summary>
    /// <param name="redis">The Redis connection multiplexer.</param>
    /// <param name="aggregateCaseMappingStore">Dapr-state aggregate→case mapping store.</param>
    /// <param name="observedEventTypeStore">Dapr-state observed-event-type store.</param>
    /// <param name="hostApplicationLifetime">Host shutdown is linked with worker and authority cancellation.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="payloadStore">The claim-check adapter used to reconcile retained producer payloads.</param>
    public DeleteTenantDataKeysActivity(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        IAggregateCaseMappingStore aggregateCaseMappingStore,
        IObservedEventTypeStore observedEventTypeStore,
        IHostApplicationLifetime hostApplicationLifetime,
        ILogger<DeleteTenantDataKeysActivity> logger,
        IWorkflowPayloadStore? payloadStore)
        : this(redis, aggregateCaseMappingStore, observedEventTypeStore, hostApplicationLifetime, logger, payloadStore, null, null)
    {
    }

    /// <summary>Initializes tenant cleanup with scoped workflow history reconciliation.</summary>
    /// <param name="redis">The Redis connection.</param>
    /// <param name="aggregateCaseMappingStore">The mapping store.</param>
    /// <param name="observedEventTypeStore">The observation store.</param>
    /// <param name="hostApplicationLifetime">The host cancellation source.</param>
    /// <param name="logger">The activity logger.</param>
    /// <param name="payloadStore">The claim-check adapter.</param>
    /// <param name="workflowClient">The authoritative Dapr workflow client.</param>
    /// <param name="retryOptions">Legacy scheduler drain evidence.</param>
    [ActivatorUtilitiesConstructor]
    public DeleteTenantDataKeysActivity([FromKeyedServices("redis")] IConnectionMultiplexer redis,
        IAggregateCaseMappingStore aggregateCaseMappingStore, IObservedEventTypeStore observedEventTypeStore,
        IHostApplicationLifetime hostApplicationLifetime, ILogger<DeleteTenantDataKeysActivity> logger,
        IWorkflowPayloadStore? payloadStore, IDaprWorkflowClient? workflowClient, IOptions<NaturalLanguageDescriptionOptions>? retryOptions)
    {
        _workflowClient = workflowClient;
        _legacySchedulersDrained = retryOptions?.Value.LegacyRetrySchedulersDrainedForErasure == true;
        _redis = redis;
        _payloadStore = payloadStore;
        _aggregateCaseMappingStore = aggregateCaseMappingStore;
        _observedEventTypeStore = observedEventTypeStore;
        _hostApplicationLifetime = hostApplicationLifetime;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override async Task<bool> RunAsync(WorkflowActivityContext context, TenantDeletionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Indexing.TenantIdGuard.Validate(input.TenantId);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_hostApplicationLifetime.ApplicationStopping, ActivityAuthority.Token);
        CancellationToken cancellationToken = linked.Token;
        await RetryWorkflowHistory.PurgeTenantAsync(_redis.GetDatabase(), _workflowClient, input.TenantId, _legacySchedulersDrained, cancellationToken).ConfigureAwait(false);
        await TenantIngestionOwnership.PurgeAsync(_redis, input.TenantId, _payloadStore, cancellationToken).ConfigureAwait(false);
        IDatabase db = _redis.GetDatabase();
        IServer server = _redis.GetServers().FirstOrDefault(static s => s.IsConnected)
            ?? throw new InvalidOperationException("No Redis server is available for tenant data cleanup.");

        long totalDeleted = 0;
        totalDeleted += await ScanAndDeleteAsync(server, db, $"{input.TenantId}:case:*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, $"dedup:{input.TenantId}:*").ConfigureAwait(false);
        // Raw Redis eventstore:* keys remain for the direct-Redis dedup store and any pre-cutover orphans
        // (ADR-IDA-001 greenfield cutover). Dapr-state keys carry the app-id prefix and are purged below.
        totalDeleted += await ScanAndDeleteAsync(server, db, $"{input.TenantId}:eventstore:*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, $"{input.TenantId}:embedding-migration:*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, IndexSchemaDefinitions.GetSyntacticKeyPrefix(input.TenantId) + "*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, IndexSchemaDefinitions.GetSemanticKeyPrefix(input.TenantId) + "*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(input.TenantId) + "*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, IndexSchemaDefinitions.GetLegacyNaturalLanguageSemanticKeyPrefix(input.TenantId) + "*").ConfigureAwait(false);

        // Retry failure metadata can outlive the public list and the tenant inventory.
        totalDeleted += await ScanAndDeleteAsync(server, db, PersistFailedUnitActivity.BuildHashKey(input.TenantId, "*")).ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, PersistFailedUnitActivity.BuildDeliveryKey(input.TenantId, "*")).ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, FailedUnitsRegistry.ClaimKey(input.TenantId, "*")).ConfigureAwait(false);

        // A missing tenant inventory must not strand guards, chunk membership or sibling pairs.
        totalDeleted += await ScanAndDeleteAsync(server, db, IndexSchemaDefinitions.ProjectionRevisionPrefix(input.TenantId) + "*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, IndexSchemaDefinitions.ProjectionInventoryPrefix(input.TenantId) + "*").ConfigureAwait(false);
        totalDeleted += await ScanAndDeleteAsync(server, db, IndexSchemaDefinitions.PairProjectionPrefix(input.TenantId) + "*").ConfigureAwait(false);

        await _aggregateCaseMappingStore
            .DeleteAllTenantDataAsync(input.TenantId, cancellationToken)
            .ConfigureAwait(false);
        await _observedEventTypeStore
            .DeleteAllTenantDataAsync(input.TenantId, cancellationToken)
            .ConfigureAwait(false);

        LogKeysDeleted(_logger, input.TenantId, totalDeleted);
        return true;
    }

    private static async Task<long> ScanAndDeleteAsync(IServer server, IDatabase db, string pattern)
    {
        long deleted = 0;
        List<RedisKey> batch = new(1000);

        await foreach (RedisKey key in server.KeysAsync(database: db.Database, pattern: pattern, pageSize: 1000).WithCancellation(ActivityAuthority.Token).ConfigureAwait(false))
        {
            batch.Add(key);

            if (batch.Count >= 1000)
            {
                ActivityAuthority.Checkpoint();
                deleted += await db.KeyDeleteAsync([.. batch]).ConfigureAwait(false);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            ActivityAuthority.Checkpoint();
            deleted += await db.KeyDeleteAsync([.. batch]).ConfigureAwait(false);
        }

        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} data keys for tenant '{TenantId}'")]
    private static partial void LogKeysDeleted(ILogger logger, string tenantId, long count);
}
