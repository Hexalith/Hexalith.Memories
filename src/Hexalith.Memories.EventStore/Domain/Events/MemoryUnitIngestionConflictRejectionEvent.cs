// <copyright file="MemoryUnitIngestionConflictRejectionEvent.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Events;

using Hexalith.EventStore.Contracts.Events;

/// <summary>Domain rejection event emitted when an ingestion acceptance command conflicts with existing aggregate state.</summary>
/// <param name="TenantId">The authoritative tenant identifier.</param>
/// <param name="CaseId">The owning case identifier.</param>
/// <param name="MemoryUnitId">The target memory-unit aggregate identifier.</param>
/// <param name="Reason">A bounded machine-readable conflict reason.</param>
public sealed record MemoryUnitIngestionConflictRejectionEvent(
    string TenantId,
    string CaseId,
    string MemoryUnitId,
    string Reason) : IMemoriesEventPayload, IRejectionEvent;
