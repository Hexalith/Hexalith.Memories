// <copyright file="EventStoreMemoriesCommandStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Globalization;
using System.Text.Json;

using BaUlid = ByteAether.Ulid.Ulid;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.DependencyInjection;

/// <summary>EventStore gateway implementation of <see cref="IMemoriesCommandStore"/>. Story 21.2:
/// command submission goes through the Hexalith.EventStore.Client SDK gateway contract so the
/// authoritative write path uses the platform API instead of hand-rolled service invocation.</summary>
internal sealed class EventStoreMemoriesCommandStore(
    IEventStoreGatewayClient gatewayClient,
#if HEXALITH_EVENTSTORE_MULTI_DOMAIN_WORKLOAD
    IEventStoreGatewayBoundCommandProofSource? commandProofs = null,
#endif
    [FromKeyedServices(EventStoreMemoriesCommandStore.MemoryUnitsStatusClientKey)] IEventStoreGatewayClient? memoryUnitsStatusClient = null) : IMemoriesCommandStore
{
    /// <summary>Keyed DI service key for the single-domain <c>memories-memory-units</c> status client.</summary>
    internal const string MemoryUnitsStatusClientKey = "memories-memory-units-status";

    private static readonly JsonSerializerOptions SerializerOptions = JsonSerializerOptions.Web;
    private static readonly JsonSerializerOptions ReceiptOptions = new(JsonSerializerOptions.Web)
    {
        RespectRequiredConstructorParameters = true,
    };

    private static readonly BaUlid.GenerationOptions UlidOptions = new()
    {
        Monotonicity = BaUlid.GenerationOptions.MonotonicityOptions.MonotonicIncrement,
    };

    /// <inheritdoc/>
    public async Task<string> AcceptAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);

        string messageId = BaUlid.New(UlidOptions).ToString();
        SubmitCommandResponse response = await SubmitRawAsync(
            tenantId,
            command,
            actorId,
            messageId,
            idempotencyKey: null,
            cancellationToken).ConfigureAwait(false);
        return response.CorrelationId;
    }

    /// <inheritdoc/>
    public async Task<TenantProvisioningReceipt?> CommitTenantLifecycleAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        JsonElement? payload = await CommitLifecycleAsync(tenantId, command, actorId, cancellationToken).ConfigureAwait(false);
        if (payload is not { ValueKind: JsonValueKind.Object } result)
        {
            return null;
        }

        try
        {
            TenantProvisioningReceipt? receipt = result.Deserialize<TenantProvisioningReceipt>(ReceiptOptions);
            return (command, receipt) switch
            {
                (RegisterTenantCommand register, { } committed) when committed.Matches(
                    tenantId, actorId, register.OperatorArtifactRevision, register.ProvisioningAttemptId, TenantStatus.Provisioning)
                    && committed.InitiatingIdentityFingerprint == register.InitiatingIdentityFingerprint
                    && TenantProvisioningGrant.Matches(register.GrantAppIds, committed.GrantAppIds)
                    => committed,
                (UpdateTenantLifecycleStatusCommand update, { } committed) when committed.Matches(
                    tenantId, update.InitiatingPrincipal ?? committed.InitiatingPrincipal,
                    update.OperatorArtifactRevision, update.ProvisioningAttemptId, update.Status)
                    && committed.InitiatingIdentityFingerprint == update.InitiatingIdentityFingerprint
                    && TenantProvisioningGrant.Matches(update.GrantAppIds, committed.GrantAppIds)
                    => committed,
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task<TenantGrantAmendedEvent?> CommitGrantAmendmentAsync(
        AmendTenantGrantCommand command, CancellationToken cancellationToken)
    {
        JsonElement? payload = await CommitLifecycleAsync(
            command.TenantId, command, command.InitiatingPrincipal, cancellationToken).ConfigureAwait(false);
        if (payload is { ValueKind: JsonValueKind.False })
        {
            return null;
        }

        try
        {
            if (payload?.Deserialize<TenantGrantReceipt>(ReceiptOptions)?.Verify(command) is { } receipt)
            {
                return receipt;
            }
        }
        catch (JsonException)
        {
            // A malformed result cannot establish an aggregate refusal.
        }

        throw new TenantProvisioningProjectionException("The grant decision could not be verified.");
    }

    private async Task<JsonElement?> CommitLifecycleAsync<TCommand>(
        string tenantId, TCommand command, string actorId, CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        string messageId = BaUlid.New(UlidOptions).ToString();
        SubmitCommandResponse response;
        try
        {
            response = await SubmitRawAsync(
                tenantId, command, actorId, messageId, idempotencyKey: null, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            || (ex is EventStoreGatewayException gatewayError && IsUncertainLifecycleCommit(gatewayError)))
        {
            throw new TenantProvisioningProjectionException("The EventStore tenant lifecycle commit could not be confirmed.");
        }

        // The gateway exposes a result payload only after it has verified the matched command's durable
        // Completed status. Accepted correlations and status-only reconciliation cannot prove ownership.
        if (response.MessageId != messageId || response.CorrelationId != messageId)
        {
            return null;
        }

        // The gateway can also omit the reason when the status read fails after dispatch.
        if (response.ResultPayloadOmissionReason is not null || response.ResultPayload is null)
        {
            throw new TenantProvisioningProjectionException("EventStore did not confirm the tenant lifecycle result.");
        }

        return response.ResultPayload;
    }

    /// <inheritdoc/>
    public async Task<CommandAcceptanceResult> AcceptIdempotentAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        string messageId,
        string? idempotencyKey,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        try
        {
            SubmitCommandResponse response = await SubmitRawAsync(
                tenantId,
                command,
                actorId,
                messageId,
                idempotencyKey,
                cancellationToken).ConfigureAwait(false);

            string resolvedOperationId = !string.IsNullOrWhiteSpace(response.MessageId)
                ? response.MessageId
                : messageId;

            if (response.ResultPayloadOmissionReason == ResultPayloadOmissionReason.InFlight)
            {
                CommandAcceptanceResult? reconciled = await TryReconcileStatusAsync(
                    tenantId,
                    TCommand.Domain,
                    command.AggregateId,
                    resolvedOperationId,
                    cancellationToken).ConfigureAwait(false);
                return reconciled ?? CommandAcceptanceResult.Uncertain(
                    resolvedOperationId,
                    reasonCode: "command-in-flight",
                    detail: "EventStore command acceptance is still in flight; retry with the same idempotency token.");
            }

            if (response.ResultPayloadOmissionReason == ResultPayloadOmissionReason.PublishFailed)
            {
                CommandAcceptanceResult? reconciled = await TryReconcileStatusAsync(
                    tenantId,
                    TCommand.Domain,
                    command.AggregateId,
                    resolvedOperationId,
                    cancellationToken).ConfigureAwait(false);
                return reconciled is { Outcome: CommandAcceptanceOutcome.Rejected }
                    ? reconciled
                    : CommandAcceptanceResult.Uncertain(
                        resolvedOperationId,
                        reasonCode: "command-publish-failed",
                        detail: "EventStore event publication failed and acceptance cannot be confirmed.");
            }

            if (response.ResultPayloadOmissionReason is not null)
            {
                return CommandAcceptanceResult.Uncertain(
                    resolvedOperationId,
                    reasonCode: "command-outcome-omitted",
                    detail: "EventStore omitted the command result payload; acceptance cannot be confirmed.");
            }

            return CommandAcceptanceResult.Accepted(resolvedOperationId);
        }
        catch (EventStoreGatewayException ex)
        {
            int? retryAfterSeconds = TryParseRetryAfterSeconds(ex.RetryAfter);
            bool hasIdempotencyKey = !string.IsNullOrWhiteSpace(idempotencyKey);

            if (ex.StatusCode is 400 or 401 or 403 or 404 or 422)
            {
                return CommandAcceptanceResult.Rejected(
                    messageId,
                    isConflict: false,
                    reasonCode: ex.ReasonCode ?? ex.Code ?? $"http-{ex.StatusCode}",
                    detail: ex.Detail ?? ex.Title);
            }

            if (ex.StatusCode == 409)
            {
                if (IsUncertainOrRetryableConflict(ex))
                {
                    // Never reconcile tokenized commands via payload-independent messageId status lookup
                    // on failed submission: a conflicting payload reuses the deterministic messageId.
                    CommandAcceptanceResult? reconciled = !hasIdempotencyKey
                        ? await TryReconcileStatusAsync(
                            tenantId,
                            TCommand.Domain,
                            command.AggregateId,
                            messageId,
                            cancellationToken).ConfigureAwait(false)
                        : null;
                    return reconciled ?? CommandAcceptanceResult.Uncertain(
                        messageId,
                        reasonCode: ex.ReasonCode ?? ex.Code ?? "idempotency_outcome_unknown",
                        detail: ex.Detail ?? ex.Title,
                        retryAfterSeconds: retryAfterSeconds);
                }

                return CommandAcceptanceResult.Rejected(
                    messageId,
                    isConflict: true,
                    reasonCode: ex.ReasonCode ?? ex.Code ?? "idempotency-conflict",
                    detail: ex.Detail ?? ex.Title);
            }

            if (ex.StatusCode >= 500 && ex.Retryable is false)
            {
                return CommandAcceptanceResult.Rejected(
                    messageId,
                    isConflict: false,
                    reasonCode: ex.ReasonCode ?? ex.Code ?? $"http-{ex.StatusCode}",
                    detail: ex.Detail ?? ex.Title);
            }

            CommandAcceptanceResult? statusResult = !hasIdempotencyKey
                ? await TryReconcileStatusAsync(
                    tenantId,
                    TCommand.Domain,
                    command.AggregateId,
                    messageId,
                    cancellationToken).ConfigureAwait(false)
                : null;
            return statusResult ?? CommandAcceptanceResult.Uncertain(
                messageId,
                reasonCode: ex.ReasonCode ?? ex.Code ?? $"http-{ex.StatusCode}",
                detail: ex.Detail ?? ex.Title,
                retryAfterSeconds: retryAfterSeconds);
        }
        catch (HttpRequestException ex)
        {
            return CommandAcceptanceResult.Uncertain(
                messageId,
                reasonCode: "gateway-unreachable",
                detail: ex.Message);
        }
        catch (TimeoutException ex)
        {
            return CommandAcceptanceResult.Uncertain(
                messageId,
                reasonCode: "gateway-timeout",
                detail: ex.Message);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return CommandAcceptanceResult.Uncertain(
                messageId,
                reasonCode: "gateway-timeout",
                detail: "EventStore gateway request timed out before acceptance could be confirmed.");
        }
    }

    private async Task<SubmitCommandResponse> SubmitRawAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        string messageId,
        string? idempotencyKey,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        JsonElement payload = JsonSerializer.SerializeToElement(command, SerializerOptions);
        var request = new SubmitCommandRequest(
            messageId,
            tenantId,
            TCommand.Domain,
            command.AggregateId,
            TCommand.CommandType,
            payload,
            CorrelationId: messageId,
            Extensions: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["actorId"] = actorId,
                ["source"] = "Hexalith.Memories.Server",
            },
            IdempotencyKey: idempotencyKey);
#if HEXALITH_EVENTSTORE_MULTI_DOMAIN_WORKLOAD
        var bound = new BoundWorkloadCommandRequest(request, actorId);
        string? proof = commandProofs is null ? null : await commandProofs.IssueAsync(bound, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(proof))
        {
            throw new InvalidOperationException("The exact Memories command/principal proof is unavailable.");
        }

        return await gatewayClient.SubmitBoundWorkloadCommandAsync(bound, proof, cancellationToken).ConfigureAwait(false);
#else
        return await gatewayClient.SubmitCommandAsync(request, cancellationToken).ConfigureAwait(false);
#endif
    }

    private async Task<CommandAcceptanceResult?> TryReconcileStatusAsync(
        string tenantId,
        string expectedDomain,
        string expectedAggregateId,
        string messageId,
        CancellationToken cancellationToken)
    {
        IEventStoreGatewayClient statusClient =
            string.Equals(expectedDomain, MemoriesDomain.MemoryUnits, StringComparison.Ordinal)
            && memoryUnitsStatusClient is not null
                ? memoryUnitsStatusClient
                : gatewayClient;
        try
        {
            CommandStatusQueryResponse? status = await statusClient
                .GetWorkloadCommandStatusAsync(tenantId, messageId, cancellationToken)
                .ConfigureAwait(false);
            if (status is null)
            {
                return null;
            }

            if ((!string.IsNullOrWhiteSpace(status.TenantId) && !string.Equals(status.TenantId, tenantId, StringComparison.Ordinal))
                || (!string.IsNullOrWhiteSpace(status.Domain) && !string.Equals(status.Domain, expectedDomain, StringComparison.Ordinal))
                || (!string.IsNullOrWhiteSpace(status.AggregateId) && !string.Equals(status.AggregateId, expectedAggregateId, StringComparison.Ordinal)))
            {
                return null;
            }

            string resolvedOperationId = !string.IsNullOrWhiteSpace(status.MessageId)
                ? status.MessageId
                : messageId;

            if (status.StatusCode is (int)CommandStatus.EventsStored
                or (int)CommandStatus.EventsPublished
                or (int)CommandStatus.Completed)
            {
                return CommandAcceptanceResult.Accepted(resolvedOperationId);
            }

            if (status.IsRejected)
            {
                return CommandAcceptanceResult.Rejected(
                    resolvedOperationId,
                    isConflict: false,
                    reasonCode: status.RejectionEventType ?? "domain-rejected",
                    detail: status.RejectionEventType);
            }

            if (status.StatusCode == (int)CommandStatus.Rejected && status.Retryable is not true)
            {
                return CommandAcceptanceResult.Rejected(
                    resolvedOperationId,
                    isConflict: false,
                    reasonCode: status.RejectionEventType ?? status.FailureReason ?? "command-rejected",
                    detail: status.FailureReason ?? status.RejectionEventType);
            }

            if (status.StatusCode == (int)CommandStatus.PublishFailed
                && !string.IsNullOrWhiteSpace(status.RejectionEventType))
            {
                return CommandAcceptanceResult.Rejected(
                    resolvedOperationId,
                    isConflict: false,
                    reasonCode: status.RejectionEventType,
                    detail: status.FailureReason ?? status.RejectionEventType);
            }

            return null;
        }
        catch (Exception ex) when (ex is EventStoreGatewayException
            or HttpRequestException
            or TimeoutException
            or InvalidOperationException
            or ArgumentException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    private static bool IsUncertainLifecycleCommit(EventStoreGatewayException ex)
        => ex.StatusCode switch
        {
            408 or 429 => true,
            409 => IsUncertainOrRetryableConflict(ex),
            >= 500 => ex.Retryable is not false,
            _ => false,
        };

    private static bool IsUncertainOrRetryableConflict(EventStoreGatewayException ex)
        => ex.Retryable is true
            || !string.IsNullOrWhiteSpace(ex.RetryAfter)
            || ex.Type?.EndsWith("/concurrency-conflict", StringComparison.OrdinalIgnoreCase) == true
            || string.Equals(ex.ReasonCode, "idempotency_outcome_unknown", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ex.Reason, "idempotency_outcome_unknown", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ex.Code, "idempotency_outcome_unknown", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ex.ReasonCode, "concurrency-conflict", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ex.ReasonCode, "concurrency_conflict", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ex.Category, "concurrency", StringComparison.OrdinalIgnoreCase);

    private static int? TryParseRetryAfterSeconds(string? retryAfter)
    {
        if (string.IsNullOrWhiteSpace(retryAfter))
        {
            return null;
        }

        string trimmed = retryAfter.Trim();
        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds))
        {
            return seconds > 0 ? seconds : null;
        }

        if (DateTimeOffset.TryParse(
            trimmed,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset retryAt))
        {
            double remainingSeconds = Math.Ceiling((retryAt - DateTimeOffset.UtcNow).TotalSeconds);
            return remainingSeconds >= 1
                ? (int)Math.Min(remainingSeconds, int.MaxValue)
                : 1;
        }

        return null;
    }
}
