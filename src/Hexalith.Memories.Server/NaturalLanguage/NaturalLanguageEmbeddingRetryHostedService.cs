// <copyright file="NaturalLanguageEmbeddingRetryHostedService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.NaturalLanguage;

using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Workflow;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>Story 9.2 Task 8.5 — background service that drains
/// <c>nl-embedding-retry:{tenantId}</c> by scheduling <see cref="NaturalLanguageEmbeddingRetryWorkflow"/>
/// per record. The instance id is tenant-scoped so DAPR Workflow's instance-level dedup prevents
/// double-scheduling under restart without colliding across tenants (Task 8.6 idempotency guard).</summary>
public sealed partial class NaturalLanguageEmbeddingRetryHostedService : BackgroundService
{
    internal static readonly TimeSpan WorkflowCompletionWaitTimeout = TimeSpan.FromSeconds(30);

    private readonly IFailedNaturalLanguageEmbeddingRegistry _registry;
    private readonly StackExchange.Redis.IDatabase? _history;
    private readonly RetryBackpressureStore? _backpressure;
    private readonly IActorProxyFactory? _actorProxyFactory;
    private readonly IDaprWorkflowClient _workflowClient;
    private readonly IOptionsMonitor<NaturalLanguageDescriptionOptions> _options;
    private readonly ILogger<NaturalLanguageEmbeddingRetryHostedService> _logger;

    private readonly IBackgroundTenantAuthority _authority;

    /// <summary>Initializes the worker with durable discovery for registered adapters.</summary>
    /// <param name="registry">The retry registry.</param>
    /// <param name="workflowClient">The Dapr workflow client.</param>
    /// <param name="options">The retry configuration.</param>
    /// <param name="logger">The worker logger.</param>
    /// <param name="authority">Admits each tenant and retry record.</param>
    /// <param name="redis">The registered retry store.</param>
    /// <param name="actorProxyFactory">The factory for tenant embedding rate-limiter proxies.</param>
    [ActivatorUtilitiesConstructor]
    public NaturalLanguageEmbeddingRetryHostedService(IFailedNaturalLanguageEmbeddingRegistry registry,
        IDaprWorkflowClient workflowClient, IOptionsMonitor<NaturalLanguageDescriptionOptions> options,
        ILogger<NaturalLanguageEmbeddingRetryHostedService> logger,
        IBackgroundTenantAuthority authority,
        [FromKeyedServices("redis")] StackExchange.Redis.IConnectionMultiplexer? redis = null,
        IActorProxyFactory? actorProxyFactory = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(workflowClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _authority = authority;
        _registry = registry;
        _history = redis?.GetDatabase() ?? (registry as FailedNaturalLanguageEmbeddingRegistry)?.Database;
        _backpressure = _history is null ? null : new(_history);
        _actorProxyFactory = actorProxyFactory;
        _workflowClient = workflowClient;
        _options = options;
        _logger = logger;
    }

    private Task<IReadOnlyList<FailedNaturalLanguageEmbeddingRecord>> SelectBatchAsync(
        string tenant, int batchSize, bool guarded, CancellationToken token)
        => _registry is FailedNaturalLanguageEmbeddingRegistry store
            ? store.SelectHostedBatchAsync(tenant, batchSize, guarded, token)
            : guarded ? _registry.SelectGuardedBatchAsync(tenant, batchSize, token) : _registry.DequeueBatchAsync(tenant, batchSize, token);

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(_logger);
        while (!stoppingToken.IsCancellationRequested)
        {
            NaturalLanguageDescriptionOptions opts = _options.CurrentValue;
            // Poll at baseline so another tenant's high-water delay does not affect a healthy tenant.
            // Redis coordinates each tenant's actual retry cadence, including the five-times delay.
            TimeSpan interval = BaselineInterval(opts);

            try
            {
                await TickAsync(opts, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogTickFailed(_logger, ex);
            }

            try
            {
                await Task.Delay(interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    internal async Task TickAsync(NaturalLanguageDescriptionOptions opts, CancellationToken cancellationToken)
    {
        if (!_options.CurrentValue.RetryWorkerEnabled)
        {
            return;
        }

        if (opts.RetryBackpressureEnabled)
        {
            await Parallel.ForEachAsync(
                _registry.ListTenantsWithBacklogAsync(cancellationToken),
                new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
                (tenant, token) => RunGuardedTenantAsync(tenant, opts, token)).ConfigureAwait(false);
            return;
        }

        await foreach (string tenantId in _registry.ListTenantsWithBacklogAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                if (!CanRunTick(opts))
                {
                    return;
                }

                using var lease = await _authority.AcquireAsync(tenantId, cancellationToken).ConfigureAwait(false);
                if (lease is null)
                {
                    continue;
                }

                long backlog = await _registry.GetBacklogCountAsync(tenantId, lease.Token).WaitAsync(lease.Token).ConfigureAwait(false);
                if (!CanRunTick(opts))
                {
                    return;
                }
                if (backlog == 0)
                {
                    continue;
                }

                LogBacklog(tenantId, backlog);

                IReadOnlyList<FailedNaturalLanguageEmbeddingRecord> batch = await SelectBatchAsync(tenantId, opts.BatchSize, false, lease.Token)
                    .ConfigureAwait(false);

                foreach (FailedNaturalLanguageEmbeddingRecord record in batch)
                {
                    if (!CanRunTick(opts))
                    {
                        return;
                    }

                    if (record.TenantId != tenantId)
                    {
                        LogRefused(_logger);
                        continue;
                    }

                    using var unit = await _authority.AcquireAsync(tenantId, cancellationToken).ConfigureAwait(false);
                    if (unit is null || unit.Binding != lease.Binding)
                    {
                        break;
                    }

                    await ScheduleRetryAsync(record, opts, unit).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (OperationCanceledException) { LogRefused(_logger); }
            catch (Exception error) when (error is InvalidOperationException or StackExchange.Redis.RedisServerException
                && error.Message.Contains("nl-retry-", StringComparison.Ordinal))
            {
                // The queue/lease remains intact; retain a content-free reconciliation obligation for this tenant.
                using var lease = await _authority.AcquireAsync(tenantId, cancellationToken).ConfigureAwait(false);
                if (_history is not null && lease is not null)
                {
                    CancellationToken token = lease.Token;
                    await _history.StringSetAsync(RetryWorkflowHistory.Unresolved(tenantId), "1").WaitAsync(token).ConfigureAwait(false);
                }
                LogTenantReconciliationFailed(_logger, error, tenantId);
            }

        }
    }

    private static TimeSpan BaselineInterval(NaturalLanguageDescriptionOptions opts)
        => TimeSpan.FromSeconds(Math.Max(1, opts.RetryIntervalSeconds));

    private bool CanRunTick(NaturalLanguageDescriptionOptions opts)
    {
        NaturalLanguageDescriptionOptions current = _options.CurrentValue;
        return current.RetryWorkerEnabled && current.RetryBackpressureEnabled == opts.RetryBackpressureEnabled;
    }

    private void LogBacklog(string tenantId, long backlog)
    {
        if (backlog > 1000)
        {
            LogBacklogError(_logger, tenantId, backlog);
        }
        else if (backlog > 100)
        {
            LogBacklogWarning(_logger, tenantId, backlog);
        }
    }

    private async ValueTask RunGuardedTenantAsync(string tenantId, NaturalLanguageDescriptionOptions opts, CancellationToken stoppingToken)
    {
        using var tenantBudget = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        tenantBudget.CancelAfter(WorkflowCompletionWaitTimeout);
        try
        {
            if (!CanRunTick(opts))
            {
                return;
            }

            using var lease = await _authority.AcquireAsync(tenantId, tenantBudget.Token).ConfigureAwait(false);
            if (lease is null)
            {
                return;
            }

            long backlog = await _registry.GetBacklogCountAsync(tenantId, lease.Token)
                .WaitAsync(lease.Token).ConfigureAwait(false);
            if (backlog > 0 && CanRunTick(opts))
            {
                LogBacklog(tenantId, backlog);
                await ProcessGuardedBatchAsync(tenantId, opts, lease).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            LogRefused(_logger);
        }
        catch (Exception error)
        {
            LogAdmissionFailed(_logger, error, tenantId);
        }
    }

    private async Task ProcessGuardedBatchAsync(string tenantId, NaturalLanguageDescriptionOptions opts, BackgroundTenantLease lease)
    {
        CancellationToken token = lease.Token;
        if (_backpressure is null || _actorProxyFactory is null || _history is null)
        {
            throw new InvalidOperationException("The enabled retry policy requires the tenant retry store and rate-limiter actor.");
        }

        TenantIdGuard.Validate(tenantId);
        var limiter = _actorProxyFactory.CreateActorProxy<IEmbeddingRateLimiterActor>(
            new ActorId(tenantId), nameof(EmbeddingRateLimiterActor));
        EmbeddingRetryPressure pressure = await limiter.GetRetryPressureAsync().WaitAsync(token).ConfigureAwait(false);
        if (!CanRunTick(opts))
        {
            return;
        }

        RetryBackpressureGrant? grant = await _backpressure
            .TryAcquireAsync(tenantId, pressure, BaselineInterval(opts), opts.BatchSize, TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
        if (grant is null)
        {
            return;
        }

        try
        {
            if (!CanRunTick(opts))
            {
                return;
            }

            var batch = await SelectBatchAsync(tenantId, grant.BatchSize, true, token)
                .WaitAsync(token).ConfigureAwait(false);
            if (!CanRunTick(opts) || !await _backpressure.AcknowledgeAsync(tenantId, grant, batch, token).ConfigureAwait(false))
            {
                return;
            }

            foreach (FailedNaturalLanguageEmbeddingRecord record in batch)
            {
                token.ThrowIfCancellationRequested();
                if (!CanRunTick(opts))
                {
                    return;
                }

                if (record.TenantId != tenantId)
                {
                    LogRefused(_logger);
                    continue;
                }

                using var unit = await _authority.AcquireAsync(tenantId, token).ConfigureAwait(false);
                if (unit is null || unit.Binding != lease.Binding)
                {
                    return;
                }

                if (await TryCommitRetryAsync(record, opts, grant, limiter, _history, _backpressure, unit).ConfigureAwait(false)
                    && grant.IsOverride)
                {
                    return;
                }
            }
        }
        finally
        {
            await _backpressure.ReleaseAsync(grant).ConfigureAwait(false);
        }
    }

    private async Task<bool> TryCommitRetryAsync(
        FailedNaturalLanguageEmbeddingRecord record, NaturalLanguageDescriptionOptions opts, RetryBackpressureGrant grant,
        IEmbeddingRateLimiterActor limiter, StackExchange.Redis.IDatabase history, RetryBackpressureStore backpressure,
        BackgroundTenantLease unit)
    {
        CancellationToken token = unit.Token;
        // Do not touch history for a record rejected by the selection, including a foreign or malformed head.
        if (!await backpressure.IsApprovedAsync(grant, record, token).ConfigureAwait(false))
        {
            return false;
        }

        string? authority = await RetryWorkflowHistory.BeginAsync(history, record.TenantId, record.MemoryUnitId, token).ConfigureAwait(false);
        if (authority is null)
        {
            return false;
        }

        // If a remote history mutation was submitted but not confirmed, retain the durable unit lease.
        bool unresolved = false;
        try
        {
            string instanceId = GetRetryWorkflowInstanceId(record.TenantId, record.MemoryUnitId);
            NaturalLanguageEmbeddingRetryInput input = CreateRetryInput(record, unit, instanceId);
            WorkflowState? prior = await _workflowClient.GetWorkflowStateAsync(instanceId, true, token).WaitAsync(token).ConfigureAwait(false);
            bool samePayload = false;
            if (prior is { Exists: true })
            {
                try
                {
                    var scope = RetryWorkflowErasure.ReadScope(prior);
                    if (scope.Tenant != record.TenantId || scope.Unit != record.MemoryUnitId || !IsTerminalStatus(prior.RuntimeStatus))
                    {
                        return false;
                    }

                    samePayload = prior.ReadInputAs<NaturalLanguageEmbeddingRetryInput>()?.PayloadVersion == input.PayloadVersion
                        && !Rejected(record, prior);
                }
                catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
                {
                    LogAdmissionFailed(_logger, error, record.TenantId);
                    return false;
                }
            }

            token.ThrowIfCancellationRequested();
            EmbeddingRetryPressure pressure = await limiter.GetRetryPressureAsync().WaitAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!CanRunTick(opts) || pressure is not { IsAccountingComplete: true, ProviderCooldownActive: false, LivePermits: >= 0, CeilingPerMinute: > 0 }
                || (!grant.IsOverride && RetryBackpressureStore.IsLiveBusy(pressure))
                || !await backpressure.TryAuthorizeDispatchAsync(grant, record, authority, token).ConfigureAwait(false))
            {
                return false;
            }

            // Redis committed this exact record under the current grant and unit lease. Dapr has no
            // conditional RPC here, so the unit lease remains the fence for an unresolved remote mutation.
            token.ThrowIfCancellationRequested();
            if (!CanRunTick(opts))
            {
                return true;
            }

            if (grant.IsOverride)
            {
                LogBackpressureOverride(_logger, record.TenantId, RetryBackpressureStore.MaximumSkips);
            }

            token.ThrowIfCancellationRequested();
            if (prior is { Exists: true })
            {
                if (samePayload)
                {
                    _ = await TryFinalizeRetryAsync(record, opts, prior, token).ConfigureAwait(false);
                    return true;
                }

                unresolved = true;
                await RetryWorkflowErasure.PurgeScopedAsync(_workflowClient, record.TenantId, record.MemoryUnitId, prior, token)
                    .WaitAsync(token).ConfigureAwait(false);
                unresolved = false;
            }

            token.ThrowIfCancellationRequested();
            if (!CanRunTick(opts))
            {
                return true;
            }

            token = unit.Token;
            unresolved = true;
            string scheduledId = await _workflowClient.ScheduleNewWorkflowAsync(
                nameof(NaturalLanguageEmbeddingRetryWorkflow), instanceId, input, null, token).ConfigureAwait(false);
            if (scheduledId != instanceId) throw new InvalidOperationException("nl-retry-workflow-address-mismatch");
            unresolved = false;
            token.ThrowIfCancellationRequested();
            WorkflowState? state = await _workflowClient.WaitForWorkflowCompletionAsync(scheduledId, true, token).WaitAsync(token).ConfigureAwait(false);
            _ = await TryFinalizeRetryAsync(record, opts, state, token).ConfigureAwait(false);
            return true;
        }
        catch (RetryDispatchRefusedException)
        {
            unresolved = false;
            LogRefused(_logger);
            token.ThrowIfCancellationRequested();
            return false;
        }
        finally
        {
            if (!unresolved)
            {
                await RetryWorkflowHistory.AcknowledgeAsync(history, record.TenantId, record.MemoryUnitId, authority, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private static NaturalLanguageEmbeddingRetryInput CreateRetryInput(FailedNaturalLanguageEmbeddingRecord record, BackgroundTenantLease unit, string instanceId)
        => new(record.TenantId, record.MemoryUnitId, string.Empty, record.EventType, record.AggregateType, record.CaseId,
            record.EmbeddingProvider, record.EmbeddingModel, record.EmbeddingDimensions)
        {
            WorkflowAuthority = unit.SealRetry(instanceId),
            PayloadVersion = FailedNaturalLanguageEmbeddingRegistry.PayloadVersion(record),
        };

    private async Task ScheduleRetryAsync(
        FailedNaturalLanguageEmbeddingRecord record,
        NaturalLanguageDescriptionOptions opts,
        BackgroundTenantLease unit)
    {
        CancellationToken cancellationToken = unit.Token;
        string instanceId = GetRetryWorkflowInstanceId(record.TenantId, record.MemoryUnitId);
        NaturalLanguageEmbeddingRetryInput input = CreateRetryInput(record, unit, instanceId);

        StackExchange.Redis.IDatabase? history = _history;
        string? authority = history is null ? null : await RetryWorkflowHistory.BeginAsync(history, record.TenantId, record.MemoryUnitId, cancellationToken).ConfigureAwait(false);
        if (history is not null && authority is null) return;
        bool unresolved = false;
        try
        {
            if (history is not null && await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(history, record.TenantId, record.MemoryUnitId, cancellationToken).ConfigureAwait(false) != record)
            {
                return;
            }
            WorkflowState? prior = await TryGetWorkflowStateAsync(instanceId, cancellationToken).ConfigureAwait(false);
            if (prior is { Exists: true })
            {
                var scope = RetryWorkflowErasure.ReadScope(prior);
                if (scope.Tenant != record.TenantId || scope.Unit != record.MemoryUnitId) throw new InvalidOperationException("nl-retry-workflow-scope-mismatch");
                var priorInput = prior.ReadInputAs<NaturalLanguageEmbeddingRetryInput>();
                if (priorInput?.PayloadVersion != input.PayloadVersion || (IsTerminalStatus(prior.RuntimeStatus) && Rejected(record, prior)))
                {
                    if (!IsTerminalStatus(prior.RuntimeStatus))
                    {
                        return;
                    }
                    // Registered schedulers serialize this address with a non-expiring per-attempt lease.
                    if (history is null) return;
                    if (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(history, record.TenantId, record.MemoryUnitId, cancellationToken).ConfigureAwait(false) != record)
                    {
                        return;
                    }
                    cancellationToken.ThrowIfCancellationRequested();
                    unresolved = true;
                    await RetryWorkflowErasure.PurgeScopedAsync(_workflowClient, record.TenantId, record.MemoryUnitId, prior, cancellationToken).ConfigureAwait(false);
                    unresolved = false;
                }
                else
                {
                    await SettleAsync().ConfigureAwait(false);
                    _ = await TryFinalizeRetryAsync(record, opts, prior, cancellationToken).ConfigureAwait(false);
                    return;
                }
            }
            if (_options.CurrentValue.RetryBackpressureEnabled)
            {
                return;
            }

            cancellationToken = unit.Token;
            unresolved = true;
            string scheduledId = await _workflowClient.ScheduleNewWorkflowAsync(
                nameof(NaturalLanguageEmbeddingRetryWorkflow),
                instanceId,
                input, null, cancellationToken).ConfigureAwait(false);
            if (scheduledId != instanceId) throw new InvalidOperationException("nl-retry-workflow-address-mismatch");

            unresolved = false;
            await SettleAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            WorkflowState? state;
            try
            {
                using CancellationTokenSource waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                waitCts.CancelAfter(WorkflowCompletionWaitTimeout);
                state = await _workflowClient
                    .WaitForWorkflowCompletionAsync(scheduledId, true, waitCts.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                state = await TryGetWorkflowStateAsync(instanceId, cancellationToken).ConfigureAwait(false);
            }

            _ = await TryFinalizeRetryAsync(record, opts, state, cancellationToken).ConfigureAwait(false);
        }
        catch (RetryDispatchRefusedException)
        {
            unresolved = false;
            LogRefused(_logger);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (InvalidOperationException)
        {
            WorkflowState? existingState = await TryGetWorkflowStateAsync(instanceId, cancellationToken).ConfigureAwait(false);
            if (existingState is { Exists: true })
            {
                var scope = RetryWorkflowErasure.ReadScope(existingState);
                if (scope.Tenant != record.TenantId || scope.Unit != record.MemoryUnitId) throw new InvalidOperationException("nl-retry-workflow-scope-mismatch");
                unresolved = false;
                await SettleAsync().ConfigureAwait(false);
            }
            _ = await TryFinalizeRetryAsync(record, opts, existingState, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogScheduleFailed(_logger, ex, record.TenantId, record.MemoryUnitId);
        }
        finally
        {
            if (!unresolved) await SettleAsync().ConfigureAwait(false);
        }

        async Task SettleAsync()
        {
            if (history is not null && authority is not null)
            {
                await RetryWorkflowHistory.AcknowledgeAsync(history, record.TenantId, record.MemoryUnitId, authority, CancellationToken.None).ConfigureAwait(false);
                authority = null;
            }
        }
    }

    internal static string GetRetryWorkflowInstanceId(string tenantId, string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        // A JSON tuple preserves the tenant/unit boundary; the prefix is disjoint from legacy IDs.
        byte[] scope = JsonSerializer.SerializeToUtf8Bytes(new[] { tenantId, memoryUnitId });
        return "retry-nlv2-" + Convert.ToHexStringLower(SHA256.HashData(scope));
    }

    internal static string GetLegacyRetryWorkflowInstanceId(string tenantId, string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        return $"retry-nl-{tenantId}-{memoryUnitId}";
    }

    internal static bool IsTerminalStatus(WorkflowRuntimeStatus status)
        => status == WorkflowRuntimeStatus.Completed
            || status == WorkflowRuntimeStatus.Failed
            || status == WorkflowRuntimeStatus.Canceled
            || status == WorkflowRuntimeStatus.Terminated;

    private async Task<WorkflowState?> TryGetWorkflowStateAsync(string instanceId, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await _workflowClient.GetWorkflowStateAsync(instanceId, true, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogStateReadFailed(_logger, ex, instanceId);
            return null;
        }
    }

    private async Task<bool> TryFinalizeRetryAsync(
        FailedNaturalLanguageEmbeddingRecord record,
        NaturalLanguageDescriptionOptions opts,
        WorkflowState? state,
        CancellationToken cancellationToken)
    {
        if (state is null || !state.Exists || !IsTerminalStatus(state.RuntimeStatus))
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var scope = RetryWorkflowErasure.ReadScope(state);
        if (scope.Tenant != record.TenantId || scope.Unit != record.MemoryUnitId)
            throw new InvalidOperationException("nl-retry-workflow-scope-mismatch");
        NaturalLanguageEmbeddingRetryInput? scheduled = state.ReadInputAs<NaturalLanguageEmbeddingRetryInput>();
        if (scheduled?.PayloadVersion != FailedNaturalLanguageEmbeddingRegistry.PayloadVersion(record)) return false;
        if (Rejected(record, state)) { return false; }
        NaturalLanguageEmbeddingRetryResult? result = TryReadRetryResult(state);
        if (result is { Indexed: true })
        {
            await _registry.CompleteAsync(record, cancellationToken).ConfigureAwait(false);
            NaturalLanguageIntegrationLog.NaturalLanguageEmbeddingRetrySucceeded(
                _logger,
                record.TenantId,
                record.MemoryUnitId,
                record.Attempts + 1);
            return true;
        }

        bool dead = await _registry
            .IncrementAttemptsAsync(record, opts.MaxRetryAttempts, cancellationToken)
            .ConfigureAwait(false);

        if (dead)
        {
            LogPermanentlyFailed(_logger, record.TenantId, record.MemoryUnitId, record.Attempts + 1);
        }

        return true;
    }

    // A refused publication is still owed. Once readable again it needs a fresh
    // execution, even though its retained payload version has not changed.
    private static bool Rejected(FailedNaturalLanguageEmbeddingRecord record, WorkflowState state)
        => record.Revision is not null && TryReadRetryResult(state) is
            { Indexed: false, Reason: "retry-payload-retired" or "memory-unit-deleted-during-retry" };

    private static NaturalLanguageEmbeddingRetryResult? TryReadRetryResult(WorkflowState state)
    {
        try
        {
            return state.ReadOutputAs<NaturalLanguageEmbeddingRetryResult>();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "NL retry refused because the tenant scope or authority could not be verified.")]
    private static partial void LogRefused(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NL retry tenant {TenantId} requires reconciliation; other tenants remain eligible.")]
    private static partial void LogTenantReconciliationFailed(ILogger logger, Exception exception, string tenantId);

    [LoggerMessage(Level = LogLevel.Information, Message = "NaturalLanguageEmbeddingRetryHostedService started.")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retry tick failed.")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "NL retry admission failed closed for tenant {TenantId}.")]
    private static partial void LogAdmissionFailed(ILogger logger, Exception exception, string tenantId);

    [LoggerMessage(EventId = 9174, Level = LogLevel.Debug, Message = "NL retry backpressure override for tenant {TenantId} after {SkippedTicks} skipped ticks.")]
    private static partial void LogBackpressureOverride(ILogger logger, string tenantId, int skippedTicks);

    [LoggerMessage(EventId = 9170, Level = LogLevel.Warning, Message = "NL retry queue backlog for tenant {TenantId} is {Backlog} (event 9170).")]
    private static partial void LogBacklogWarning(ILogger logger, string tenantId, long backlog);

    [LoggerMessage(EventId = 9179, Level = LogLevel.Error, Message = "NL retry queue backlog for tenant {TenantId} is {Backlog} (event 9179, Error threshold).")]
    private static partial void LogBacklogError(ILogger logger, string tenantId, long backlog);

    [LoggerMessage(EventId = 9180, Level = LogLevel.Error, Message = "NL retry reached dead-letter for {MemoryUnitId} (tenant {TenantId}, attempts={Attempts}) (event 9180).")]
    private static partial void LogPermanentlyFailed(ILogger logger, string tenantId, string memoryUnitId, int attempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to schedule NL retry workflow for {MemoryUnitId} (tenant {TenantId}).")]
    private static partial void LogScheduleFailed(ILogger logger, Exception exception, string tenantId, string memoryUnitId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Failed to read NL retry workflow state for instance {InstanceId}.")]
    private static partial void LogStateReadFailed(ILogger logger, Exception exception, string instanceId);
}
