// <copyright file="TenantDeletionWorkflow.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging;

/// <summary>
/// Orchestrates tenant deletion: validate -> confirm deletion claim ->
/// drop RediSearch -> drop RedisVector -> batched FalkorDB delete -> graph finalize ->
/// clean data keys -> remove from registry. Non-reversible; partial failures resume on re-trigger.
/// </summary>
public sealed partial class TenantDeletionWorkflow : Workflow<TenantDeletionInput, TenantDeletionResult>
{
    /// <inheritdoc/>
    public override async Task<TenantDeletionResult> RunAsync(
        WorkflowContext context,
        TenantDeletionInput input)
    {
        var logger = context.CreateReplaySafeLogger<TenantDeletionWorkflow>();
        string workflowInstanceId = context.InstanceId;
        if (input.InitiationEvidence is not { } evidence
            || !MemoriesTenantAggregate.IsDeletionEvidenceValid(input.TenantId, evidence)
            || string.IsNullOrWhiteSpace(workflowInstanceId) || input.WorkflowInstanceId != workflowInstanceId
            || !TenantRegistryService.IsDeletionWorkflowForTenant(input.TenantId, workflowInstanceId))
        {
            return new TenantDeletionResult(input.TenantId, TenantStatus.Failed, "Deletion authority mismatch.");
        }

        DateTime deletionStarted = context.CurrentUtcDateTime;

        // 1. Validate input
        try
        {
            TenantIdGuard.Validate(input.TenantId);
        }
        catch (ArgumentException ex)
        {
            return new TenantDeletionResult(input.TenantId, TenantStatus.Failed, ex.Message);
        }

        var retryOptions = new WorkflowTaskOptions(
            new WorkflowRetryPolicy(
                maxNumberOfAttempts: 5,
                firstRetryInterval: TimeSpan.FromSeconds(2),
                backoffCoefficient: 2.0,
                maxRetryInterval: TimeSpan.FromMinutes(5)));

        // 2. Check tenant registry
        TenantInfo? tenant = await context.CallActivityAsync<TenantInfo?>(
            nameof(GetTenantRegistryActivity),
            input,
            retryOptions);

        if (tenant?.Id != input.TenantId || tenant.Status != TenantStatus.Deleting)
        {
            return new TenantDeletionResult(input.TenantId, TenantStatus.Failed, "Deletion claim unavailable.");
        }

        LogDeletionResumed(logger, input.TenantId, context.CurrentUtcDateTime);

        // 3. Sequential backend cleanup
        List<string> deletedBackends = [];

        try
        {
            // Fence and drain every newly managed writer before any backend teardown.
            // A pending claim-check/graph save must never race a successful tenant deletion.
            await context.CallActivityAsync<bool>(nameof(DeleteTenantDataKeysActivity), input, retryOptions);

            // Drop RediSearch index (with DD — deletes mu:* hashes)
            await context.CallActivityAsync<bool>(
                nameof(DeleteRediSearchActivity),
                input,
                retryOptions);
            deletedBackends.Add("syntactic");
            LogBackendDeleted(logger, input.TenantId, "syntactic");

            // Drop Redis Vector index (with DD — deletes vec:* hashes)
            await context.CallActivityAsync<bool>(
                nameof(DeleteRedisVectorActivity),
                input,
                retryOptions);
            deletedBackends.Add("semantic");
            LogBackendDeleted(logger, input.TenantId, "semantic");

            // Batched FalkorDB deletion
            int batchNumber = 0;
            int batchSize = 500;

            // Get initial count for maxBatches safety valve
            BatchedGraphDeletionResult firstBatch = await context.CallActivityAsync<BatchedGraphDeletionResult>(
                nameof(DeleteFalkorDbBatchActivity),
                new BatchedGraphDeletionInput(input.TenantId, batchSize, batchNumber++),
                retryOptions);

            LogGraphBatchCompleted(logger, input.TenantId, 0, firstBatch.RemainingNodes);

            if (!firstBatch.IsComplete)
            {
                long initialCount = firstBatch.RemainingNodes + firstBatch.DeletedInBatch;
                int maxBatches = (int)((initialCount / batchSize * 2) + 10);

                while (batchNumber < maxBatches)
                {
                    BatchedGraphDeletionResult batch = await context.CallActivityAsync<BatchedGraphDeletionResult>(
                        nameof(DeleteFalkorDbBatchActivity),
                        new BatchedGraphDeletionInput(input.TenantId, batchSize, batchNumber++),
                        retryOptions);

                    LogGraphBatchCompleted(logger, input.TenantId, batchNumber - 1, batch.RemainingNodes);

                    if (batch.IsComplete)
                    {
                        break;
                    }

                    if (batchNumber >= maxBatches)
                    {
                        // Safety valve — prevent infinite loop
                        string failureMessage =
                            $"Batch loop exceeded maximum iterations ({maxBatches}). {batch.RemainingNodes} nodes remain. Re-trigger deletion to retry.";

                        await context.CallActivityAsync<bool>(
                            nameof(UpdateTenantStatusActivity),
                            new TenantStatusUpdateInput(input.TenantId, TenantStatus.Failed, workflowInstanceId),
                            retryOptions);

                        LogDeletionFailed(
                            logger,
                            input.TenantId,
                            failureMessage,
                            (context.CurrentUtcDateTime - deletionStarted).TotalMilliseconds,
                            context.CurrentUtcDateTime);

                        return new TenantDeletionResult(input.TenantId, TenantStatus.Failed, failureMessage)
                        {
                            DeletedAxes = deletedBackends,
                        };
                    }
                }
            }

            // Delete the empty graph
            await context.CallActivityAsync<bool>(
                nameof(DeleteFalkorDbGraphFinalizerActivity),
                input,
                retryOptions);
            deletedBackends.Add("graph");
            LogBackendDeleted(logger, input.TenantId, "graph");

            // The state cleanup and permanent admission fence completed before backend deletion.
            deletedBackends.Add("state");
            LogBackendDeleted(logger, input.TenantId, "state");

            // 4. Remove from registry
            await context.CallActivityAsync<bool>(
                nameof(RemoveTenantRegistryActivity),
                input.TenantId,
                retryOptions);

            // 5. Success
            LogDeletionCompleted(
                logger,
                input.TenantId,
                (context.CurrentUtcDateTime - deletionStarted).TotalMilliseconds,
                context.CurrentUtcDateTime);

            return new TenantDeletionResult(input.TenantId, TenantStatus.Active, "Tenant deleted successfully.")
            {
                DeletedAxes = deletedBackends,
            };
        }
        catch (WorkflowTaskFailedException ex)
        {
            string failureMessage = GetFailureMessage(ex);

            LogDeletionFailed(
                logger,
                input.TenantId,
                failureMessage,
                (context.CurrentUtcDateTime - deletionStarted).TotalMilliseconds,
                context.CurrentUtcDateTime);

            // Mark as Failed — operator can re-trigger to resume
            try
            {
                await context.CallActivityAsync<bool>(
                    nameof(UpdateTenantStatusActivity),
                    new TenantStatusUpdateInput(input.TenantId, TenantStatus.Failed, workflowInstanceId),
                    retryOptions);
            }
            catch (WorkflowTaskFailedException statusUpdateException)
            {
                string statusUpdateFailureMessage = GetFailureMessage(statusUpdateException);
                return new TenantDeletionResult(
                    input.TenantId,
                    TenantStatus.CompensationFailed,
                    $"Deletion failed: {failureMessage}. Cleanup status update also failed: {statusUpdateFailureMessage}. Cleaned backends: [{string.Join(", ", deletedBackends)}]. Re-trigger DELETE to resume.")
                {
                    DeletedAxes = deletedBackends,
                };
            }

            return new TenantDeletionResult(input.TenantId, TenantStatus.Failed,
                $"Deletion failed: {failureMessage}. Cleaned backends: [{string.Join(", ", deletedBackends)}]. Re-trigger DELETE to resume.")
            {
                DeletedAxes = deletedBackends,
            };
        }
    }

    private static string GetFailureMessage(WorkflowTaskFailedException ex)
        => string.IsNullOrWhiteSpace(ex.FailureDetails?.ErrorMessage)
            ? ex.Message
            : ex.FailureDetails.ErrorMessage;

    [LoggerMessage(Level = LogLevel.Information, Message = "DeletionResumed tenant '{TenantId}' (idempotent re-entry) at {Timestamp:O}")]
    private static partial void LogDeletionResumed(ILogger logger, string tenantId, DateTime timestamp);

    [LoggerMessage(Level = LogLevel.Information, Message = "BackendDeleted tenant '{TenantId}' backend {BackendName}")]
    private static partial void LogBackendDeleted(ILogger logger, string tenantId, string backendName);

    [LoggerMessage(Level = LogLevel.Information, Message = "GraphBatchCompleted tenant '{TenantId}' batch {BatchNumber}, {RemainingNodes} nodes remaining")]
    private static partial void LogGraphBatchCompleted(ILogger logger, string tenantId, int batchNumber, long remainingNodes);

    [LoggerMessage(Level = LogLevel.Information, Message = "DeletionCompleted tenant '{TenantId}' in {DurationMs} ms at {Timestamp:O}")]
    private static partial void LogDeletionCompleted(ILogger logger, string tenantId, double durationMs, DateTime timestamp);

    [LoggerMessage(Level = LogLevel.Error, Message = "DeletionFailed tenant '{TenantId}' after {DurationMs} ms at {Timestamp:O}: {Error}")]
    private static partial void LogDeletionFailed(ILogger logger, string tenantId, string error, double durationMs, DateTime timestamp);
}
