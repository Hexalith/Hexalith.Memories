// <copyright file="InMemoryMemoriesCommandStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Collections.Concurrent;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.EventStore.Domain.States;

/// <summary>Test fallback command store used when the EventStore gateway is not composed.</summary>
internal sealed class InMemoryMemoriesCommandStore : IMemoriesCommandStore, IAcceptedProjectionRevisionReader
{
    private static readonly JsonSerializerOptions SerializerOptions = JsonSerializerOptions.Web;

    private readonly ConcurrentDictionary<string, (string OperationId, string Payload)> _entries = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string TenantId, string UnitId), (string OperationId, string Payload, long Sequence, string ActorId)> _ingestions = new();
    private readonly Dictionary<string, MemoriesTenantAggregateState> _tenants = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _statusChanges = new(StringComparer.Ordinal);

    /// <summary>Reads committed lifecycle state under the same lock as the development command handler.
    /// This read cannot grant workload membership.</summary>
    internal CommittedTenantAdmissionState? ReadWorkflowTenant(string tenant)
    {
        TimeProvider clock = TimeProvider.System;
        long timestamp = clock.GetTimestamp();
        DateTimeOffset observed = clock.GetUtcNow();
        lock (_tenants)
        {
            return _tenants.TryGetValue(tenant, out var state) && state.TenantId == tenant
                && _statusChanges.TryGetValue(tenant, out var changed)
                    ? new(state.Status, [], null, null, ObservedAtUtc: observed,
                        LastCommittedChangeAtUtc: changed, ObservedTimestamp: timestamp)
                    : null;
        }
    }
    private int _mutationCount;

    /// <summary>Gets the number of distinct authoritative mutations accepted by this store.</summary>
    internal int MutationCount => Volatile.Read(ref _mutationCount);

    /// <inheritdoc/>
    public Task<string> AcceptAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult($"{TCommand.CommandType}:{command.AggregateId}");
    }

    /// <inheritdoc/>
    public Task<TenantGrantAmendedEvent?> CommitGrantAmendmentAsync(
        AmendTenantGrantCommand command, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_tenants)
        {
            _tenants.TryGetValue(command.TenantId, out MemoriesTenantAggregateState? state);
            MemoriesDomainResult decision = MemoriesTenantAggregate.Handle(command, state);
            if (decision.Events.SingleOrDefault() is TenantGrantAmendedEvent committed)
            {
                state!.Apply(committed);
            }

            return Task.FromResult(decision.GrantReceipt);
        }
    }

    /// <inheritdoc/>
    public Task<TenantProvisioningReceipt?> CommitTenantLifecycleAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_tenants)
        {
            _tenants.TryGetValue(tenantId, out MemoriesTenantAggregateState? state);
            MemoriesDomainResult result = command switch
            {
                RegisterTenantCommand register when register.TenantId == tenantId && register.InitiatingPrincipal == actorId
                    => MemoriesTenantAggregate.Handle(register, state),
                UpdateTenantLifecycleStatusCommand update when update.TenantId == tenantId
                    && (update.InitiatingPrincipal == actorId
                        || (update.ExpectedDeletionSourceStatus is not null && update.DeletionWorkflowInstanceId == actorId))
                    => MemoriesTenantAggregate.Handle(update, state),
                _ => MemoriesDomainResult.NoOp(),
            };
            foreach (IMemoriesEventPayload @event in result.Events)
            {
                switch (@event)
                {
                    case TenantRegisteredEvent registered:
                        state = new MemoriesTenantAggregateState();
                        state.Apply(registered);
                        _tenants.Add(tenantId, state);
                        _statusChanges[tenantId] = registered.RegisteredAt;
                        break;
                    case TenantLifecycleStatusUpdatedEvent updated:
                        state!.Apply(updated);
                        _statusChanges[tenantId] = updated.UpdatedAt;
                        break;
                }
            }

            return Task.FromResult(result.ProvisioningReceipt);
        }
    }

    /// <inheritdoc/>
    public Task<CommandAcceptanceResult> AcceptIdempotentAsync<TCommand>(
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
        cancellationToken.ThrowIfCancellationRequested();

        if (command is AcceptMemoryUnitIngestionCommand ingestion)
        {
            return Task.FromResult(CommitIngestion(tenantId, ingestion, messageId, actorId));
        }

        string key = string.IsNullOrWhiteSpace(idempotencyKey)
            ? $"{tenantId}|{TCommand.Domain}|{command.AggregateId}|msg:{messageId}"
            : $"{tenantId}|{TCommand.Domain}|{command.AggregateId}|key:{idempotencyKey}";
        string payload = JsonSerializer.Serialize(command, SerializerOptions);
        (string OperationId, string Payload) candidate = (messageId, payload);

        if (_entries.TryAdd(key, candidate))
        {
            _ = Interlocked.Increment(ref _mutationCount);
            return Task.FromResult(CommandAcceptanceResult.Accepted(messageId));
        }

        if (_entries.TryGetValue(key, out (string OperationId, string Payload) existing))
        {
            return string.Equals(existing.Payload, payload, StringComparison.Ordinal)
                ? Task.FromResult(CommandAcceptanceResult.Accepted(existing.OperationId))
                : Task.FromResult(CommandAcceptanceResult.Rejected(
                    existing.OperationId,
                    isConflict: true,
                    reasonCode: "idempotency-conflict",
                    detail: "The idempotency key was already accepted with a different command payload."));
        }

        // Unreachable in practice because entries are never removed, but fail safely as uncertain.
        return Task.FromResult(CommandAcceptanceResult.Uncertain(
            messageId,
            reasonCode: "idempotency_outcome_unknown",
            detail: "Concurrent idempotency state could not be confirmed."));
    }

    /// <inheritdoc/>
    public Task<bool> AllowsErasureAsync(string tenant, string caseId, string unit, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(!_ingestions.TryGetValue((tenant, unit), out var accepted)
            || JsonSerializer.Deserialize<AcceptMemoryUnitIngestionCommand>(accepted.Payload, SerializerOptions)?.CaseId == caseId);
    }

    /// <inheritdoc/>
    public Task<(ProjectionRevision? Revision, bool Refused)> ReadAsync(
        AcceptMemoryUnitIngestionCommand command, string operationId, string actorId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_tenants)
        {
            if (_ingestions.TryGetValue((command.TenantId, command.MemoryUnitId), out var committed)
                && _tenants.TryGetValue(command.TenantId, out MemoriesTenantAggregateState? tenant)
                && tenant is { Status: TenantStatus.Active, SchemaGeneration: > 0, EmbeddingConfigurationEpoch: > 0 })
            {
                if (committed.OperationId != operationId || committed.Payload != JsonSerializer.Serialize(command, SerializerOptions)
                    || committed.ActorId != actorId)
                {
                    return Task.FromResult<(ProjectionRevision?, bool)>((null, true));
                }

                return Task.FromResult<(ProjectionRevision?, bool)>((new(committed.Sequence,
                    tenant.SchemaGeneration.Value, tenant.EmbeddingConfigurationEpoch.Value), false));
            }
        }

        return Task.FromResult<(ProjectionRevision?, bool)>((null, false));
    }

    private CommandAcceptanceResult CommitIngestion(string tenantId, AcceptMemoryUnitIngestionCommand command, string messageId, string actorId)
    {
        if (command.TenantId != tenantId)
        {
            return CommandAcceptanceResult.Rejected(messageId, isConflict: false);
        }

        string payload = JsonSerializer.Serialize(command, SerializerOptions);
        var key = (tenantId, command.MemoryUnitId);
        if (!_ingestions.TryGetValue(key, out var existing))
        {
            // This test store supports the first ingestion mutation only. Preserve its sequence from
            // the actual aggregate decision and record acceptance and readback evidence together.
            int sequence = MemoryUnitAggregate.Handle(command, state: null).Events.Count;
            if (_ingestions.TryAdd(key, (messageId, payload, sequence, actorId)))
            {
                _ = Interlocked.Increment(ref _mutationCount);
                return CommandAcceptanceResult.Accepted(messageId);
            }

            existing = _ingestions[key];
        }

        return existing.Payload == payload
            ? CommandAcceptanceResult.Accepted(existing.OperationId)
            : CommandAcceptanceResult.Rejected(existing.OperationId, isConflict: true, reasonCode: "idempotency-conflict");
    }
}
