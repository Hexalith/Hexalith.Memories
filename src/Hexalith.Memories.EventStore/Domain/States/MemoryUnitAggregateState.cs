// <copyright file="MemoryUnitAggregateState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.States;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Events;

/// <summary>Folded memory-unit aggregate state for A3-owned mutations.</summary>
public sealed class MemoryUnitAggregateState
{
    /// <summary>Gets the tenant identifier.</summary>
    public string TenantId { get; private set; } = string.Empty;

    /// <summary>Gets the case identifier.</summary>
    public string CaseId { get; private set; } = string.Empty;

    /// <summary>Gets the memory-unit identifier.</summary>
    public string MemoryUnitId { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether ingestion acceptance has been recorded.</summary>
    public bool IngestionAccepted { get; private set; }

    /// <summary>Gets a value indicating whether an annotation request has been recorded.</summary>
    public bool AnnotationRequested { get; private set; }

    /// <summary>Gets the accepted ingestion operation scope.</summary>
    public string? OperationScope { get; private set; }

    /// <summary>Gets the accepted optional idempotency token.</summary>
    public string? IdempotencyToken { get; private set; }

    /// <summary>Gets the accepted source URI.</summary>
    public string? SourceUri { get; private set; }

    /// <summary>Gets the accepted source type.</summary>
    public SourceType? SourceType { get; private set; }

    /// <summary>Gets the accepted content type.</summary>
    public string? ContentType { get; private set; }

    /// <summary>Gets the accepted ingesting principal identity.</summary>
    public string? IngestedBy { get; private set; }

    /// <summary>Gets the accepted payload SHA-256 digest.</summary>
    public string? PayloadSha256 { get; private set; }

    /// <summary>Gets the accepted payload byte length.</summary>
    public long PayloadByteLength { get; private set; }

    /// <summary>Gets the accepted optional causation identifier.</summary>
    public string? CausationId { get; private set; }

    /// <summary>Gets the accepted optional correlation identifier.</summary>
    public string? CorrelationId { get; private set; }

    /// <summary>Gets the accepted canonical metadata SHA-256 digest, or <see langword="null"/> when empty.</summary>
    public string? MetadataSha256 { get; private set; }

    /// <summary>Gets the accepted optional refresh source revision number.</summary>
    public long? SourceRevisionNumber { get; private set; }

    /// <summary>Gets the accepted optional refresh predecessor memory-unit identifier.</summary>
    public string? ExpectedMemoryUnitId { get; private set; }

    /// <summary>Gets the accepted optional refresh reopen source version.</summary>
    public string? ReopenSourceVersion { get; private set; }

    /// <summary>Gets a value indicating whether deletion was requested.</summary>
    public bool DeletionRequested { get; private set; }

    /// <summary>Applies authoritative ingestion acceptance.</summary>
    /// <param name="event">The ingestion acceptance event.</param>
    public void Apply(MemoryUnitIngestionAcceptedEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        TenantId = @event.TenantId;
        CaseId = @event.CaseId;
        MemoryUnitId = @event.MemoryUnitId;
        IngestionAccepted = true;
        OperationScope = @event.OperationScope;
        IdempotencyToken = @event.IdempotencyToken;
        SourceUri = @event.SourceUri;
        SourceType = @event.SourceType;
        ContentType = @event.ContentType;
        IngestedBy = @event.IngestedBy;
        PayloadSha256 = @event.PayloadSha256;
        PayloadByteLength = @event.PayloadByteLength;
        CausationId = @event.CausationId;
        CorrelationId = @event.CorrelationId;
        MetadataSha256 = @event.MetadataSha256;
        SourceRevisionNumber = @event.SourceRevisionNumber;
        ExpectedMemoryUnitId = @event.ExpectedMemoryUnitId;
        ReopenSourceVersion = @event.ReopenSourceVersion;
    }

    /// <summary>Applies a persisted ingestion conflict rejection event as a no-op during replay.</summary>
    /// <param name="event">The ingestion conflict rejection event.</param>
    public void Apply(MemoryUnitIngestionConflictRejectionEvent @event)
        => ArgumentNullException.ThrowIfNull(@event);

    /// <summary>Applies annotation intent.</summary>
    /// <param name="event">The annotation requested event.</param>
    public void Apply(AnnotationRequestedEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        TenantId = @event.TenantId;
        CaseId = @event.CaseId;
        MemoryUnitId = @event.AnnotationMemoryUnitId;
        AnnotationRequested = true;
    }

    /// <summary>Applies memory-unit deletion intent.</summary>
    /// <param name="event">The memory-unit deletion requested event.</param>
    public void Apply(MemoryUnitDeletionRequestedEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        TenantId = @event.TenantId;
        CaseId = @event.CaseId;
        MemoryUnitId = @event.MemoryUnitId;
        DeletionRequested = true;
    }
}
