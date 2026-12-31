// <copyright file="AuthorizedWorkflowClient.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using Dapr.Workflow.Client;
using Dapr.Workflow.Payloads;
using Dapr.Workflow;

using Hexalith.Memories.Server.Workflows.Contracts;

/// <summary>Seals every Server schedule. The dependency injection container owns the underlying Dapr client.</summary>
internal sealed class AuthorizedWorkflowClient(IDaprWorkflowClient inner, WorkflowAuthorityCapture capture) : IDaprWorkflowClient
{
    /// <inheritdoc/>
    public Task<string> ScheduleNewWorkflowAsync(string name, string? instanceId = null, object? input = null)
        => ScheduleNewWorkflowAsync(name, instanceId, input, null, ActivityAuthority.Token);

    /// <inheritdoc/>
    public async Task<string> ScheduleNewWorkflowAsync(string name, string? instanceId, object? input, DateTime? startTime)
        => await inner.ScheduleNewWorkflowAsync(name, instanceId,
            await capture.CaptureAsync(name, instanceId, input, default).ConfigureAwait(false), startTime).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<string> ScheduleNewWorkflowAsync(string name, string? instanceId, object? input, DateTimeOffset? startTime, CancellationToken cancellation = default)
    {
        object authorized;
        try
        {
            authorized = await capture.CaptureAsync(name, instanceId, input, cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
        }
        catch (Exception error) when (input is NaturalLanguageEmbeddingRetryInput && error is not OutOfMemoryException and not StackOverflowException)
        {
            // The retry scheduler can safely release its durable lease only before submission.
            throw new RetryDispatchRefusedException();
        }

        Task<string> submitted = inner.ScheduleNewWorkflowAsync(name, instanceId, authorized, startTime, cancellation);
        return await (input is NaturalLanguageEmbeddingRetryInput ? submitted.WaitAsync(cancellation) : submitted).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<WorkflowState> GetWorkflowStateAsync(string instanceId, bool getInputsAndOutputs = true, CancellationToken cancellation = default)
        => inner.GetWorkflowStateAsync(instanceId, getInputsAndOutputs, cancellation);

    /// <inheritdoc/>
    public Task<PayloadReference> GetWorkflowOutputReferenceAsync(string instanceId, CancellationToken cancellationToken = default)
        => inner.GetWorkflowOutputReferenceAsync(instanceId, cancellationToken);

    /// <inheritdoc/>
    public IAsyncEnumerable<ReadOnlyMemory<byte>> ReadWorkflowOutputChunksAsync(string instanceId, CancellationToken cancellationToken = default)
        => inner.ReadWorkflowOutputChunksAsync(instanceId, cancellationToken);

    /// <inheritdoc/>
    public IAsyncEnumerable<ReadOnlyMemory<byte>> ReadWorkflowOutputChunksAsync(string instanceId, int chunkSize, CancellationToken cancellationToken = default)
        => inner.ReadWorkflowOutputChunksAsync(instanceId, chunkSize, cancellationToken);

    /// <inheritdoc/>
    public Task<WorkflowState> WaitForWorkflowStartAsync(string instanceId, bool getInputsAndOutputs = true, CancellationToken cancellation = default)
        => inner.WaitForWorkflowStartAsync(instanceId, getInputsAndOutputs, cancellation);

    /// <inheritdoc/>
    public Task<WorkflowState> WaitForWorkflowCompletionAsync(string instanceId, bool getInputsAndOutputs = true, CancellationToken cancellation = default)
        => inner.WaitForWorkflowCompletionAsync(instanceId, getInputsAndOutputs, cancellation);

    /// <inheritdoc/>
    public Task RaiseEventAsync(string instanceId, string eventName, object? eventPayload = null, CancellationToken cancellation = default)
        => inner.RaiseEventAsync(instanceId, eventName, eventPayload, cancellation);

    /// <inheritdoc/>
    public Task TerminateWorkflowAsync(string instanceId, object? output = null, CancellationToken cancellation = default)
        => inner.TerminateWorkflowAsync(instanceId, output, cancellation);

    /// <inheritdoc/>
    public Task SuspendWorkflowAsync(string instanceId, string? reason = null, CancellationToken cancellation = default)
        => inner.SuspendWorkflowAsync(instanceId, reason, cancellation);

    /// <inheritdoc/>
    public Task ResumeWorkflowAsync(string instanceId, string? reason = null, CancellationToken cancellation = default)
        => inner.ResumeWorkflowAsync(instanceId, reason, cancellation);

    /// <inheritdoc/>
    public Task<bool> PurgeInstanceAsync(string instanceId, CancellationToken cancellation = default)
        => inner.PurgeInstanceAsync(instanceId, cancellation);

    /// <inheritdoc/>
    public Task<WorkflowInstancePage> ListInstanceIdsAsync(string? continuationToken = null, int? pageSize = null, CancellationToken cancellation = default)
        => inner.ListInstanceIdsAsync(continuationToken, pageSize, cancellation);

    /// <inheritdoc/>
    public Task<IReadOnlyList<WorkflowHistoryEvent>> GetInstanceHistoryAsync(string instanceId, CancellationToken cancellation = default)
        => inner.GetInstanceHistoryAsync(instanceId, cancellation);

    /// <inheritdoc/>
    public Task<string> RerunWorkflowFromEventAsync(string sourceInstanceId, uint eventId, RerunWorkflowFromEventOptions? options = null, CancellationToken cancellation = default)
        => inner.RerunWorkflowFromEventAsync(sourceInstanceId, eventId, options, cancellation);

    /// <inheritdoc/>
    public void Dispose() { }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
