// <copyright file="TenantProvisioningWorkflow.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

using System.Text.Json;

using Dapr;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging;

/// <summary>
/// Orchestrates tenant provisioning: validate → register → provision RediSearch → provision Redis Vector
/// → provision FalkorDB → verify → mark active. Uses saga/compensation for rollback on failure.
/// </summary>
public sealed partial class TenantProvisioningWorkflow : Workflow<TenantProvisioningWorkflowInput, TenantProvisioningResult>
{
    private const string RetryProjectionEvent = "RetryTenantProvisioningProjection";
    private const string ReconcileMutationEvent = "ReconcileTenantProvisioningMutation";

    /// <inheritdoc/>
    public override async Task<TenantProvisioningResult> RunAsync(
        WorkflowContext context,
        TenantProvisioningWorkflowInput input)
    {
        if (input?.InitiationEvidence is not { } evidence
            || !evidence.IsBoundTo(input.TenantId)
            || string.IsNullOrWhiteSpace(input.WorkflowInstanceId)
            || input.WorkflowInstanceId != context.InstanceId
            || (input.ExpectedPreviousProvisioningAttemptId is null && input.RegistrationArtifactRevision is not null)
            || (input.ExpectedPreviousProvisioningAttemptId is not null && input.RegistrationArtifactRevision is not >= 1))
        {
            return new TenantProvisioningResult(input?.TenantId ?? string.Empty, TenantStatus.Failed,
                "Tenant provisioning requires verified operator authority.")
            {
                ErrorCode = "OPERATOR_FORBIDDEN",
            };
        }

        var logger = context.CreateReplaySafeLogger<TenantProvisioningWorkflow>();
        string workflowInstanceId = input.WorkflowInstanceId;
        DateTime provisioningStartedAt = context.CurrentUtcDateTime;

        // Validate input
        try
        {
            TenantIdGuard.Validate(input.TenantId);
        }
        catch (ArgumentException ex)
        {
            return new TenantProvisioningResult(input.TenantId, TenantStatus.Failed, ex.Message)
            {
                ErrorCode = "INVALID_TENANT_ID",
            };
        }

        if (!MemoriesTenantAggregate.IsCanonicalProvisioningTenant(input.TenantId))
        {
            return new TenantProvisioningResult(input.TenantId, TenantStatus.Failed, "Tenant ID must be canonical.")
            {
                ErrorCode = "INVALID_TENANT_ID",
            };
        }

        if (string.IsNullOrWhiteSpace(input.DisplayName))
        {
            return new TenantProvisioningResult(input.TenantId, TenantStatus.Failed, "DisplayName is required.")
            {
                ErrorCode = "INVALID_INPUT",
            };
        }

        var provisionRetryPolicy = new WorkflowRetryPolicy(
            maxNumberOfAttempts: 5,
            firstRetryInterval: TimeSpan.FromSeconds(2),
            backoffCoefficient: 2.0,
            maxRetryInterval: TimeSpan.FromMinutes(5));
        var provisionRetryOptions = new WorkflowTaskOptions(provisionRetryPolicy);

        var compensationRetryPolicy = new WorkflowRetryPolicy(
            maxNumberOfAttempts: 3,
            firstRetryInterval: TimeSpan.FromSeconds(1),
            maxRetryInterval: TimeSpan.FromSeconds(30));
        var compensationRetryOptions = new WorkflowTaskOptions(compensationRetryPolicy);

        if (input.GrantAppIds is not null
            && !await context.CallActivityAsync<bool>(nameof(ValidateTenantProvisioningGrantActivity), input))
        {
            return new TenantProvisioningResult(input.TenantId, TenantStatus.Failed,
                "Tenant provisioning grant authority could not be verified.")
            {
                ErrorCode = "OPERATOR_FORBIDDEN",
            };
        }

        // Initialize tenant registry (atomic check-and-register)
        try
        {
            _ = await ProjectWithRecoveryAsync<TenantInfo>(
                context,
                nameof(InitializeTenantRegistryActivity),
                new InitializeTenantRegistryInput(
                    input.TenantId,
                    input.DisplayName,
                    workflowInstanceId,
                    evidence.InitiatingPrincipal,
                    input.RegistrationArtifactRevision ?? evidence.OperatorArtifactRevision)
                {
                    BoundTenantId = evidence.BoundTenantId,
                    ExpectedPreviousProvisioningAttemptId = input.ExpectedPreviousProvisioningAttemptId,
                    InitiatingIdentityFingerprint = evidence.IdentityFingerprint,
                    GrantAppIds = input.GrantAppIds,
                },
                phase: "Initialize",
                provisionRetryPolicy);
        }
        catch (WorkflowTaskFailedException ex) when (ex.FailureDetails?.ErrorMessage == "TENANT_ALREADY_EXISTS")
        {
            return new TenantProvisioningResult(input.TenantId, TenantStatus.Failed,
                $"Tenant '{input.TenantId}' already exists.")
            {
                ErrorCode = "TENANT_ALREADY_EXISTS",
            };
        }

        catch (WorkflowTaskFailedException ex) when (ex.FailureDetails?.ErrorMessage is
            "PROVISIONING_IDENTITY_MISMATCH" or "OPERATOR_FORBIDDEN")
        {
            return new TenantProvisioningResult(input.TenantId, TenantStatus.Failed,
                "Tenant provisioning authority does not match the recorded operation.")
            {
                ErrorCode = ex.FailureDetails.ErrorMessage,
            };
        }

        TenantProvisioningInput resourceInput = new(input.TenantId, input.DisplayName)
        {
            VectorDimensions = input.VectorDimensions,
        };
        LogProvisioningStarted(logger, input.TenantId, input.DisplayName, context.CurrentUtcDateTime);

        // A missing set identifies historical durable inputs and preserves their activity sequence.
        TenantProvisioningGrantInput? grantInput = input.GrantAppIds is null
            ? null
            : new(input.TenantId, workflowInstanceId, evidence.InitiatingPrincipal);
        List<string> completedBackends = [];
        try
        {
            await context.CallActivityAsync<bool>(
                nameof(ProvisionRediSearchActivity), resourceInput, provisionRetryOptions);
            completedBackends.Add("syntactic");

            if (grantInput is not null)
            {
                await context.CallActivityAsync<bool>(
                    nameof(MaterializeTenantProvisioningGrantActivity), grantInput, provisionRetryOptions);
            }

            await context.CallActivityAsync<bool>(
                nameof(ProvisionRedisVectorActivity), resourceInput, provisionRetryOptions);
            completedBackends.Add("semantic");

            await context.CallActivityAsync<bool>(
                nameof(ProvisionFalkorDbActivity), resourceInput, provisionRetryOptions);
            completedBackends.Add("graph");

            // Verify all backends (no retry — verification is deterministic)
            await context.CallActivityAsync<bool>(nameof(VerifyTenantActivity), resourceInput);
            if (grantInput is not null)
            {
                await context.CallActivityAsync<bool>(
                    nameof(VerifyTenantProvisioningGrantActivity),
                    grantInput with { VerificationProof = input.GrantVerificationProof });
            }
        }
        catch (WorkflowTaskFailedException ex)
        {
            LogProvisioningFailed(
                logger,
                input.TenantId,
                ex.FailureDetails?.ErrorMessage ?? ex.Message,
                (context.CurrentUtcDateTime - provisioningStartedAt).TotalMilliseconds,
                context.CurrentUtcDateTime);

            // Compensate: delete created backends
            DateTime compensationStartedAt = context.CurrentUtcDateTime;
            try
            {
                LogCompensationStarted(logger, input.TenantId, string.Join(", ", completedBackends), context.CurrentUtcDateTime);

                if (grantInput is not null)
                {
                    // Materialization may have committed even when its activity returned no acknowledgment.
                    await ProjectWithRecoveryAsync<bool>(
                        context, nameof(RemoveTenantProvisioningGrantActivity), grantInput,
                        phase: "RemoveGrant", compensationRetryPolicy);
                }

                if (completedBackends.Contains("syntactic"))
                {
                    await CompensateWithRecoveryAsync(context, nameof(DeleteRediSearchIndexActivity), resourceInput,
                        evidence.InitiatingPrincipal, compensationRetryOptions, compensationRetryPolicy);
                }

                if (completedBackends.Contains("semantic"))
                {
                    await CompensateWithRecoveryAsync(context, nameof(DeleteRedisVectorIndexActivity), resourceInput,
                        evidence.InitiatingPrincipal, compensationRetryOptions, compensationRetryPolicy);
                }

                if (completedBackends.Contains("graph"))
                {
                    await CompensateWithRecoveryAsync(context, nameof(DeleteFalkorDbGraphActivity), resourceInput,
                        evidence.InitiatingPrincipal, compensationRetryOptions, compensationRetryPolicy);
                }
            }
            catch (WorkflowTaskFailedException compensationEx)
            {
                // Compensation itself failed — orphaned resources exist
                LogCompensationFailed(
                    logger,
                    input.TenantId,
                    string.Join(", ", completedBackends),
                    compensationEx.Message,
                    context.CurrentUtcDateTime);

                await ProjectTerminalStatusAsync(
                    context, input.TenantId, TenantStatus.CompensationFailed,
                    workflowInstanceId, evidence.InitiatingPrincipal, compensationRetryPolicy);

                return new TenantProvisioningResult(input.TenantId, TenantStatus.CompensationFailed,
                    $"Provisioning failed AND cleanup failed. Orphaned resources in: [{string.Join(", ", completedBackends)}]. Manual cleanup required.")
                {
                    CompensatedAxes = [],
                };
            }

            // Project the terminal status after successful cleanup. A projection fault cannot undo cleanup.
            await ProjectTerminalStatusAsync(
                context, input.TenantId, TenantStatus.Failed,
                workflowInstanceId, evidence.InitiatingPrincipal, compensationRetryPolicy);
            LogCompensationCompleted(
                logger,
                input.TenantId,
                (context.CurrentUtcDateTime - compensationStartedAt).TotalMilliseconds,
                context.CurrentUtcDateTime);

            return new TenantProvisioningResult(input.TenantId, TenantStatus.Failed,
                $"Provisioning failed: {ex.FailureDetails?.ErrorMessage}. Cleanup completed.")
            {
                CompensatedAxes = completedBackends,
            };
        }

        // The EventStore Active transition may already be committed if registry projection fails.
        // Leave the verified resources available for retry of the status activity.
        await ProjectTerminalStatusAsync(
            context, input.TenantId, TenantStatus.Active,
            workflowInstanceId, evidence.InitiatingPrincipal, compensationRetryPolicy);

        LogProvisioningCompleted(
            logger,
            input.TenantId,
            (context.CurrentUtcDateTime - provisioningStartedAt).TotalMilliseconds,
            context.CurrentUtcDateTime);
        return new TenantProvisioningResult(input.TenantId, TenantStatus.Active,
            "Tenant provisioned successfully.");
    }

    private static Task<bool> ProjectTerminalStatusAsync(
        WorkflowContext context,
        string tenantId,
        TenantStatus status,
        string workflowInstanceId,
        string initiatingPrincipal,
        WorkflowRetryPolicy retryPolicy)
        => ProjectWithRecoveryAsync<bool>(
            context,
            nameof(UpdateTenantStatusActivity),
            new TenantStatusUpdateInput(tenantId, status, workflowInstanceId) { ActorId = initiatingPrincipal },
            status.ToString(),
            retryPolicy);

    private static async Task<T> ProjectWithRecoveryAsync<T>(
        WorkflowContext context,
        string activityName,
        object input,
        string phase,
        WorkflowRetryPolicy retryPolicy)
    {
        int attempt = 0;
        int recoveryRound = 0;
        while (true)
        {
            try
            {
                return await context.CallActivityAsync<T>(activityName, input);
            }
            catch (WorkflowTaskFailedException ex) when (IsProjectionFailure(ex.FailureDetails?.ErrorType))
            {
                if (++attempt < retryPolicy.MaxNumberOfAttempts)
                {
                    double delaySeconds = retryPolicy.FirstRetryInterval.TotalSeconds
                        * Math.Pow(retryPolicy.BackoffCoefficient, attempt - 1);
                    double maxDelaySeconds = (retryPolicy.MaxRetryInterval ?? TimeSpan.MaxValue).TotalSeconds;
                    await context.CreateTimer(TimeSpan.FromSeconds(Math.Min(delaySeconds, maxDelaySeconds)), CancellationToken.None);
                    continue;
                }

                recoveryRound++;
                if (input is TenantStatusUpdateInput terminal && IsMutationBusy(ex))
                {
                    await RecoverMutationAsync(context,
                        new ReconcileTenantProvisioningMutationInput(terminal.TenantId, context.InstanceId, terminal.ActorId!, terminal.Status),
                        phase, recoveryRound, retryPolicy);
                }
                else
                {
                    await WaitForProjectionSignalAsync(context, RetryProjectionEvent,
                        FormattableString.Invariant($"AwaitingProjectionRetry:{phase}:{recoveryRound}"));
                }

                attempt = 0;
            }
        }
    }

    private static async Task CompensateWithRecoveryAsync(
        WorkflowContext context, string activityName, TenantProvisioningInput input, string initiatingPrincipal,
        WorkflowTaskOptions retryOptions, WorkflowRetryPolicy retryPolicy)
    {
        int recoveryRound = 0;
        while (true)
        {
            try
            {
                await context.CallActivityAsync<bool>(activityName, input, retryOptions);
                return;
            }
            catch (WorkflowTaskFailedException ex) when (IsMutationBusy(ex))
            {
                await RecoverMutationAsync(context,
                    new ReconcileTenantProvisioningMutationInput(input.TenantId, context.InstanceId, initiatingPrincipal, TerminalStatus: null),
                    activityName, ++recoveryRound, retryPolicy);
            }
        }
    }

    private static async Task RecoverMutationAsync(
        WorkflowContext context, ReconcileTenantProvisioningMutationInput recovery, string phase, int round, WorkflowRetryPolicy retryPolicy)
    {
        const string activityName = nameof(ReconcileTenantProvisioningMutationActivity);
        string? token = await ProjectWithRecoveryAsync<string?>(context, activityName, recovery,
            FormattableString.Invariant($"ReadMutation-{phase}-{round}"), retryPolicy);
        if (token is null)
        {
            // The delivery resolved before the workflow began waiting for reconciliation.
            return;
        }

        await WaitForProjectionSignalAsync(context, ReconcileMutationEvent,
            FormattableString.Invariant($"AwaitingMutationReconciliation:{phase}:{round}:{token}"));
        _ = await ProjectWithRecoveryAsync<string?>(context, activityName, recovery with { MutationToken = token },
            FormattableString.Invariant($"ReconcileMutation-{phase}-{round}"), retryPolicy);
    }

    private static async Task WaitForProjectionSignalAsync(WorkflowContext context, string eventName, string status)
    {
        context.SetCustomStatus(status);

        // Dapr can buffer external events. Each wait accepts only its exact marker.
        JsonElement signal;
        do
        {
            signal = await context.WaitForExternalEventAsync<JsonElement>(eventName, CancellationToken.None);
        }
        while (signal.ValueKind != JsonValueKind.String || signal.GetString() != status);

        context.SetCustomStatus(null);
    }

    private static bool IsProjectionFailure(string? errorType)
        => errorType == typeof(TenantProvisioningProjectionException).FullName
            || errorType == typeof(DaprException).FullName;

    private static bool IsMutationBusy(WorkflowTaskFailedException exception)
        => exception.FailureDetails is { } failure
            && failure.ErrorType == typeof(TenantProvisioningProjectionException).FullName
            && failure.ErrorMessage == TenantRegistryService.ProvisioningMutationBusy;

    [LoggerMessage(Level = LogLevel.Information, Message = "ProvisioningStarted tenant '{TenantId}' ('{DisplayName}') at {Timestamp:O}")]
    private static partial void LogProvisioningStarted(ILogger logger, string tenantId, string displayName, DateTimeOffset timestamp);

    [LoggerMessage(Level = LogLevel.Information, Message = "ProvisioningCompleted tenant '{TenantId}' in {DurationMs} ms at {Timestamp:O}")]
    private static partial void LogProvisioningCompleted(ILogger logger, string tenantId, double durationMs, DateTimeOffset timestamp);

    [LoggerMessage(Level = LogLevel.Error, Message = "ProvisioningFailed tenant '{TenantId}' after {DurationMs} ms at {Timestamp:O}: {Error}")]
    private static partial void LogProvisioningFailed(ILogger logger, string tenantId, string error, double durationMs, DateTimeOffset timestamp);

    [LoggerMessage(Level = LogLevel.Warning, Message = "CompensationStarted tenant '{TenantId}' for backends [{Backends}] at {Timestamp:O}")]
    private static partial void LogCompensationStarted(ILogger logger, string tenantId, string backends, DateTimeOffset timestamp);

    [LoggerMessage(Level = LogLevel.Information, Message = "CompensationCompleted tenant '{TenantId}' in {DurationMs} ms at {Timestamp:O}")]
    private static partial void LogCompensationCompleted(ILogger logger, string tenantId, double durationMs, DateTimeOffset timestamp);

    [LoggerMessage(Level = LogLevel.Critical, Message = "CompensationFailed tenant '{TenantId}' for backends [{Backends}] at {Timestamp:O}: {Error}")]
    private static partial void LogCompensationFailed(ILogger logger, string tenantId, string backends, string error, DateTimeOffset timestamp);
}
