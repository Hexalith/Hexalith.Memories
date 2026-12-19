// <copyright file="MemoryUnitAggregate.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Aggregates;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.States;

/// <summary>Pure command handler for memory-unit mutations.</summary>
public static class MemoryUnitAggregate
{
    private const int MaxIdempotencyTokenLength = 200;

    /// <summary>Handles V1 ingestion acceptance intent.</summary>
    /// <param name="command">The ingestion acceptance command.</param>
    /// <param name="state">The current folded aggregate state, or <see langword="null"/> for a new unit.</param>
    /// <returns>Success on first acceptance, no-op on exact repeat, or rejection on conflicting reuse.</returns>
    public static MemoriesDomainResult Handle(AcceptMemoryUnitIngestionCommand command, MemoryUnitAggregateState? state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateRequired(command.TenantId, command.CaseId, command.MemoryUnitId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.OperationScope);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.SourceUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.ContentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.IngestedBy);
        if (command.OperationScope is not ("ingest-file" or "ingest-refresh" or "ingest-url"))
        {
            throw new ArgumentException(
                "OperationScope must be 'ingest-file', 'ingest-refresh', or 'ingest-url'.",
                nameof(command));
        }

        if (command.IdempotencyToken is not null)
        {
            if (string.IsNullOrWhiteSpace(command.IdempotencyToken))
            {
                throw new ArgumentException("IdempotencyToken must be null or non-whitespace.", nameof(command));
            }

            if (command.IdempotencyToken.Length > MaxIdempotencyTokenLength)
            {
                throw new ArgumentException(
                    $"IdempotencyToken must not exceed {MaxIdempotencyTokenLength} characters.",
                    nameof(command));
            }

            if (command.IdempotencyToken.Any(char.IsControl))
            {
                throw new ArgumentException("IdempotencyToken must not contain control characters.", nameof(command));
            }
        }

        if (!Enum.IsDefined(command.SourceType))
        {
            throw new ArgumentOutOfRangeException(nameof(command), command.SourceType, "SourceType must be defined.");
        }

        if (command.PayloadByteLength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(command), command.PayloadByteLength, "PayloadByteLength must be non-negative.");
        }

        if (command.SourceType == SourceType.Url)
        {
            if (command.PayloadSha256 is not null || command.PayloadByteLength != 0)
            {
                throw new ArgumentException(
                    "URL ingestion commands must have a null PayloadSha256 and zero PayloadByteLength.",
                    nameof(command));
            }
        }
        else
        {
            if (command.PayloadByteLength > 0 && string.IsNullOrWhiteSpace(command.PayloadSha256))
            {
                throw new ArgumentException(
                    "PayloadSha256 is required when PayloadByteLength is positive.",
                    nameof(command));
            }

            if (command.PayloadSha256 is not null && !IsValidSha256Hex(command.PayloadSha256))
            {
                throw new ArgumentException(
                    "PayloadSha256 must be a 64-character lowercase hexadecimal SHA-256 digest.",
                    nameof(command));
            }
        }

        if (command.MetadataSha256 is not null && !IsValidSha256Hex(command.MetadataSha256))
        {
            throw new ArgumentException(
                "MetadataSha256 must be a 64-character lowercase hexadecimal SHA-256 digest.",
                nameof(command));
        }

        if (command.SourceRevisionNumber is < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(command),
                command.SourceRevisionNumber,
                "SourceRevisionNumber must be non-negative when specified.");
        }

        if (state is null)
        {
            return MemoriesDomainResult.Success([
                new MemoryUnitIngestionAcceptedEvent(
                    command.TenantId,
                    command.CaseId,
                    command.MemoryUnitId,
                    command.OperationScope,
                    command.IdempotencyToken,
                    command.SourceUri,
                    command.SourceType,
                    command.ContentType,
                    command.IngestedBy,
                    command.PayloadSha256,
                    command.PayloadByteLength,
                    command.CausationId,
                    command.CorrelationId,
                    command.MetadataSha256,
                    command.SourceRevisionNumber,
                    command.ExpectedMemoryUnitId,
                    command.ReopenSourceVersion),
            ]);
        }

        if (state.DeletionRequested)
        {
            return MemoriesDomainResult.Rejection([
                new MemoryUnitIngestionConflictRejectionEvent(
                    command.TenantId,
                    command.CaseId,
                    command.MemoryUnitId,
                    "memory-unit-deleted"),
            ]);
        }

        if (state.AnnotationRequested || !state.IngestionAccepted)
        {
            return MemoriesDomainResult.Rejection([
                new MemoryUnitIngestionConflictRejectionEvent(
                    command.TenantId,
                    command.CaseId,
                    command.MemoryUnitId,
                    "memory-unit-already-annotated"),
            ]);
        }

        bool matchesAccepted =
            string.Equals(state.TenantId, command.TenantId, StringComparison.Ordinal)
            && string.Equals(state.CaseId, command.CaseId, StringComparison.Ordinal)
            && string.Equals(state.MemoryUnitId, command.MemoryUnitId, StringComparison.Ordinal)
            && string.Equals(state.OperationScope, command.OperationScope, StringComparison.Ordinal)
            && string.Equals(state.IdempotencyToken, command.IdempotencyToken, StringComparison.Ordinal)
            && string.Equals(state.SourceUri, command.SourceUri, StringComparison.Ordinal)
            && state.SourceType == command.SourceType
            && string.Equals(state.ContentType, command.ContentType, StringComparison.Ordinal)
            && string.Equals(state.IngestedBy, command.IngestedBy, StringComparison.Ordinal)
            && string.Equals(state.PayloadSha256, command.PayloadSha256, StringComparison.Ordinal)
            && state.PayloadByteLength == command.PayloadByteLength
            && string.Equals(state.CausationId, command.CausationId, StringComparison.Ordinal)
            && string.Equals(state.CorrelationId, command.CorrelationId, StringComparison.Ordinal)
            && string.Equals(state.MetadataSha256, command.MetadataSha256, StringComparison.Ordinal)
            && state.SourceRevisionNumber == command.SourceRevisionNumber
            && string.Equals(state.ExpectedMemoryUnitId, command.ExpectedMemoryUnitId, StringComparison.Ordinal)
            && string.Equals(state.ReopenSourceVersion, command.ReopenSourceVersion, StringComparison.Ordinal);

        return matchesAccepted
            ? MemoriesDomainResult.NoOp()
            : MemoriesDomainResult.Rejection([
                new MemoryUnitIngestionConflictRejectionEvent(
                    command.TenantId,
                    command.CaseId,
                    command.MemoryUnitId,
                    "ingestion-identity-conflict"),
            ]);
    }

    /// <summary>Handles annotation intent.</summary>
    public static MemoriesDomainResult Handle(RequestAnnotationCommand command, MemoryUnitAggregateState? state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateRequired(command.TenantId, command.CaseId, command.AnnotationMemoryUnitId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.TargetMemoryUnitId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Content);
        return state is not null
            ? MemoriesDomainResult.NoOp()
            : MemoriesDomainResult.Success([
                new AnnotationRequestedEvent(
                    command.TenantId,
                    command.CaseId,
                    command.AnnotationMemoryUnitId,
                    command.TargetMemoryUnitId,
                    command.SourceUri,
                    command.Content,
                    command.AnnotationType,
                    command.IngestedBy,
                    command.RequestedAt),
            ]);
    }

    /// <summary>Handles memory-unit deletion intent.</summary>
    public static MemoriesDomainResult Handle(DeleteMemoryUnitCommand command, MemoryUnitAggregateState? state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateRequired(command.TenantId, command.CaseId, command.MemoryUnitId);
        if (state is not null && (state.IngestionAccepted || state.AnnotationRequested || state.DeletionRequested)
            && (state.TenantId != command.TenantId || state.CaseId != command.CaseId || state.MemoryUnitId != command.MemoryUnitId))
        {
            return MemoriesDomainResult.Rejection([
                new MemoryUnitIngestionConflictRejectionEvent(
                    command.TenantId, command.CaseId, command.MemoryUnitId, "ingestion-identity-conflict"),
            ]);
        }

        return state is { DeletionRequested: true }
            ? MemoriesDomainResult.NoOp()
            : MemoriesDomainResult.Success([
                new MemoryUnitDeletionRequestedEvent(
                    command.TenantId,
                    command.CaseId,
                    command.MemoryUnitId,
                    command.AnnotationMemoryUnitIds,
                    command.DeletedAt),
            ]);
    }

    private static void ValidateRequired(string tenantId, string caseId, string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
    }

    private static bool IsValidSha256Hex(string value)
    {
        if (value.Length != 64)
        {
            return false;
        }

        foreach (char c in value)
        {
            if (c is not ((>= '0' and <= '9') or (>= 'a' and <= 'f')))
            {
                return false;
            }
        }

        return true;
    }
}
