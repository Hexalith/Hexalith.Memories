// <copyright file="WorkflowReplaySafetyHostedService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

using Dapr.Workflow;
using Dapr.Workflow.Client;

using Grpc.Core;

using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>Story 9.2 Task 5.9 — startup gate that delays workflow-host startup until any
/// version-mismatched in-flight <see cref="IngestionWorkflow"/> instances drain (or a 5-min timeout
/// expires). Implements <see cref="IHostedLifecycleService"/> so <see cref="StartingAsync"/> runs
/// before any other hosted service (per Spike 0.4 — ordering is DI-registration-order-independent).
///
/// Story 24.5 replaced recurring broad workflow enumeration with an app-owned in-flight registry. The
/// gate reads tracked ingestion and annotation parent IDs, prunes settled entries, and delays startup
/// while tracked ingestion work remains active. Once tracked work drains, public SDK
/// enumeration checks for older untracked workflows until the gate records a confirmed legacy drain.
/// Spike 0.4 chose <see cref="IHostedLifecycleService"/> over
/// <c>IStartupFilter</c> so the gate does NOT depend on DAPR's own hosted-service registration
/// order.</summary>
internal sealed partial class WorkflowReplaySafetyHostedService : IHostedLifecycleService
{
    private const int EnumerationFallbackPageSize = 100;

    internal static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    internal static readonly TimeSpan TotalTimeout = TimeSpan.FromMinutes(5);
    internal static readonly TimeSpan PerQueryTimeout = TimeSpan.FromSeconds(10);

    private readonly IDaprWorkflowClient _workflowClient;
    private readonly IIngestionWorkflowInFlightRegistry _inFlightRegistry;
    private readonly ILogger<WorkflowReplaySafetyHostedService> _logger;
    private readonly TimeProvider _timeProvider;

    public WorkflowReplaySafetyHostedService(
        IDaprWorkflowClient workflowClient,
        IIngestionWorkflowInFlightRegistry inFlightRegistry,
        ILogger<WorkflowReplaySafetyHostedService> logger,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(workflowClient);
        ArgumentNullException.ThrowIfNull(inFlightRegistry);
        ArgumentNullException.ThrowIfNull(logger);
        _workflowClient = workflowClient;
        _inFlightRegistry = inFlightRegistry;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(TotalTimeout, _timeProvider);
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, cancellationToken);
        int? lastCount = null;
        try
        {
            while (!startup.IsCancellationRequested)
            {
                (int? inFlight, string? failureReason, Exception? failure) =
                    await TryCountInFlightAsync(startup.Token).ConfigureAwait(false);
                if (inFlight is null)
                {
                    // Fail open when the sidecar or registry is unavailable. Operators still quiesce intake.
                    LogGateFailedOpen(_logger, failureReason ?? "count-unavailable", failure);
                    return;
                }

                startup.Token.ThrowIfCancellationRequested();
                if (inFlight.Value == 0)
                {
                    LogDrained(_logger);
                    return;
                }

                lastCount = inFlight.Value;
                LogDraining(_logger, inFlight.Value);
                await Task.Delay(PollInterval, _timeProvider, startup.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (startup.IsCancellationRequested)
        {
            // Classify the end of startup using the original cancellation sources.
        }

        if (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            LogDrainTimeout(_logger, lastCount);
        }
    }

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Counts active workflows or returns the reason the gate could not obtain a count.</summary>
    internal async Task<(int? Count, string? FailureReason, Exception? Failure)> TryCountInFlightAsync(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            int count = 0;
            IReadOnlyList<IngestionWorkflowInFlightEntry> entries = await _inFlightRegistry
                .ListAsync(cancellationToken)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            foreach (IngestionWorkflowInFlightEntry entry in entries)
            {
                WorkflowState? state = await QuerySidecarAsync(
                    token => _workflowClient.GetWorkflowStateAsync(entry.InstanceId, false, token),
                    cancellationToken).ConfigureAwait(false);

                if (state is { Exists: true } && IsActive(state.RuntimeStatus))
                {
                    count++;
                    continue;
                }

                // A retry can be tracked before the start is visible or lose its
                // acknowledgement. Keep the reservation until a terminal observation.
                if (state is not { Exists: true } && entry.InstanceId.StartsWith("retry-", StringComparison.Ordinal)
                    && entry.InstanceId.Length == 38 && entry.InstanceId.AsSpan(6).IndexOfAnyExcept("0123456789abcdef") < 0)
                {
                    if (IsWithinVisibilityWindow(entry.TrackedAt)) { count++; }
                    continue;
                }

                if (AnnotationProjectionWorkflow.GetIngestionInstanceId(entry.InstanceId) is string childId)
                {
                    (bool active, bool retain) = await CheckAnnotationChildAsync(
                        entry.InstanceId, entry.TrackedAt, state, childId, cancellationToken)
                        .ConfigureAwait(false);
                    if (active)
                    {
                        count++;
                    }

                    if (retain)
                    {
                        continue;
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                await _inFlightRegistry.RemoveAsync(entry.InstanceId, cancellationToken)
                    .WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            if (count == 0
                && !await _inFlightRegistry.IsInitializedAsync(cancellationToken)
                    .WaitAsync(cancellationToken).ConfigureAwait(false))
            {
                (int fallbackCount, bool canConfirm) = await CountInFlightByEnumerationFallbackAsync(cancellationToken).ConfigureAwait(false);
                if (fallbackCount == 0 && canConfirm)
                {
                    // Upgrades must keep intake quiesced until legacy writers are retired.
                    cancellationToken.ThrowIfCancellationRequested();
                    await _inFlightRegistry.MarkInitializedAsync(cancellationToken)
                        .WaitAsync(cancellationToken).ConfigureAwait(false);
                }

                return (fallbackCount, null, null);
            }

            return (count, null, null);
        }
        catch (ReplaySafetyQueryTimeoutException)
        {
            return (null, "sidecar-query-timeout", null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (null, "sidecar-query-exception", ex);
        }
    }

    internal static bool IsActive(WorkflowRuntimeStatus status)
        => status != WorkflowRuntimeStatus.Completed
            && status != WorkflowRuntimeStatus.Failed
            && status != WorkflowRuntimeStatus.Canceled
            && status != WorkflowRuntimeStatus.Terminated;

    internal static bool ShouldCountWorkflow(string? workflowName, bool exists, WorkflowRuntimeStatus status)
        => exists
            && (workflowName == nameof(IngestionWorkflow) || workflowName == nameof(AnnotationProjectionWorkflow))
            && IsActive(status);

    internal static bool ShouldBlockForUnreadableWorkflowName(bool exists, WorkflowRuntimeStatus status)
        => exists && IsActive(status);

    private async Task<(bool Active, bool Retain)> CheckAnnotationChildAsync(
        string parentId,
        DateTimeOffset? trackedAt,
        WorkflowState? parentState,
        string childId,
        CancellationToken cancellationToken)
    {
        WorkflowState? childState = await QuerySidecarAsync(
            token => _workflowClient.GetWorkflowStateAsync(childId, false, token), cancellationToken).ConfigureAwait(false);
        if (parentState is { Exists: true } && IsActive(parentState.RuntimeStatus))
        {
            return (true, true);
        }

        if (childState is { Exists: true })
        {
            bool active = IsActive(childState.RuntimeStatus);
            return (active, active);
        }

        if (parentState is not { Exists: true })
        {
            // The scheduler persists the row before Dapr receives the parent. Retain an ambiguous
            // submission for later checks even after it stops delaying startup.
            return (trackedAt is DateTimeOffset reservedAt && IsWithinVisibilityWindow(reservedAt), true);
        }

        if (parentState.RuntimeStatus == WorkflowRuntimeStatus.Completed)
        {
            return (false, false);
        }

        IReadOnlyList<WorkflowHistoryEvent> history;
        try
        {
            history = await QuerySidecarAsync(
                token => _workflowClient.GetInstanceHistoryAsync(parentId, token), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is RpcException or ReplaySafetyQueryTimeoutException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A failed history lookup leaves this child unresolved and preserves the count of
            // other active work already observed in this pass.
            return (IsWithinVisibilityWindow(parentState.LastUpdatedAt), true);
        }

        bool childDispatched = history.Any(e => e.EventType == WorkflowHistoryEventType.SubOrchestrationInstanceCreated);
        bool childSettled = history.Any(e => e.EventType is WorkflowHistoryEventType.SubOrchestrationInstanceCompleted
            or WorkflowHistoryEventType.SubOrchestrationInstanceFailed);
        bool hasTerminalHistory = history.Any(e => e.EventType is WorkflowHistoryEventType.ExecutionCompleted
            or WorkflowHistoryEventType.ExecutionTerminated);
        if (childDispatched && !childSettled)
        {
            return (true, true);
        }

        return (!hasTerminalHistory && IsWithinVisibilityWindow(parentState.LastUpdatedAt), !hasTerminalHistory);
    }

    private bool IsWithinVisibilityWindow(DateTimeOffset lastActivity) => _timeProvider.GetUtcNow() - lastActivity < TotalTimeout;

    private async Task<(int Count, bool CanConfirm)> CountInFlightByEnumerationFallbackAsync(CancellationToken cancellationToken)
    {
        string? continuationToken = null;
        HashSet<string> activeInstances = new(StringComparer.Ordinal);
        bool canConfirm = true;

        do
        {
            WorkflowInstancePage page = await QuerySidecarAsync(
                token => _workflowClient.ListInstanceIdsAsync(continuationToken, EnumerationFallbackPageSize, token),
                cancellationToken).ConfigureAwait(false);

            foreach (string instanceId in page.InstanceIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WorkflowState? state = await QuerySidecarAsync(
                    token => _workflowClient.GetWorkflowStateAsync(instanceId, false, token),
                    cancellationToken).ConfigureAwait(false);

                bool nameUnreadable = state is not { Exists: true } || string.IsNullOrWhiteSpace(state.WorkflowName);
                string? childId = nameUnreadable || state?.WorkflowName == nameof(AnnotationProjectionWorkflow)
                    ? AnnotationProjectionWorkflow.GetIngestionInstanceId(instanceId)
                    : null;
                if (childId is not null && (nameUnreadable || state is { Exists: true } && !IsActive(state.RuntimeStatus)))
                {
                    (bool active, bool retain) = await CheckAnnotationChildAsync(
                        instanceId, trackedAt: null, state, childId, cancellationToken).ConfigureAwait(false);
                    if (active)
                    {
                        _ = activeInstances.Add(childId);
                    }

                    // Legacy parents have no registry row. Retest unresolved evidence on the next
                    // startup even after the bounded visibility window stops delaying this startup.
                    canConfirm &= !retain;
                }
                else if (state is not null
                    && (ShouldCountWorkflow(state.WorkflowName, state.Exists, state.RuntimeStatus)
                        || (nameUnreadable && ShouldBlockForUnreadableWorkflowName(state.Exists, state.RuntimeStatus))))
                {
                    _ = activeInstances.Add(childId ?? instanceId);
                }
            }

            continuationToken = page.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return (activeInstances.Count, canConfirm);
    }

    private async Task<T> QuerySidecarAsync<T>(Func<CancellationToken, Task<T>> query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var queryTimeout = new CancellationTokenSource(PerQueryTimeout, _timeProvider);
        using var queryCancellation = new CancellationTokenSource();
        var firstCancellation = new TaskCompletionSource<bool>();
        using var startupRegistration = cancellationToken.Register(() => CancelQuery(timedOut: false));
        using var timeoutRegistration = queryTimeout.Token.Register(() => CancelQuery(timedOut: true));
        try
        {
            queryCancellation.Token.ThrowIfCancellationRequested();
            return await query(queryCancellation.Token).WaitAsync(queryCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (firstCancellation.Task.IsCompletedSuccessfully
            && firstCancellation.Task.Result)
        {
            throw new ReplaySafetyQueryTimeoutException(exception);
        }

        void CancelQuery(bool timedOut)
        {
            if (firstCancellation.TrySetResult(timedOut))
            {
                queryCancellation.Cancel();
            }
        }
    }

    [LoggerMessage(EventId = 9171, Level = LogLevel.Warning, Message = "Replay-safety gate: {InFlightCount} in-flight IngestionWorkflow instance(s) detected — delaying startup (event 9171).")]
    private static partial void LogDraining(ILogger logger, int inFlightCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Replay-safety gate: no active ingestion workflows detected — proceeding.")]
    private static partial void LogDrained(ILogger logger);

    [LoggerMessage(EventId = 9172, Level = LogLevel.Critical, Message = "Replay-safety gate: timed out — proceeding anyway (event 9172). Last completed active count: {RemainingCount}.")]
    private static partial void LogDrainTimeout(ILogger logger, int? remainingCount);

    [LoggerMessage(EventId = 9173, Level = LogLevel.Critical, Message = "Replay-safety gate failing open (event 9173): reason={Reason}. Operator action: verify Redis registry connectivity, DAPR sidecar health, and Dapr workflow state reads.")]
    private static partial void LogGateFailedOpen(ILogger logger, string reason, Exception? exception);

}
