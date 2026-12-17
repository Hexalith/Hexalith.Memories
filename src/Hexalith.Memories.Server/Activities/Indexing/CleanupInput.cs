// <copyright file="CleanupInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Indexing;

using Hexalith.Memories.Contracts.V1;

/// <summary>Input for cleanup/compensation activities.</summary>
/// <param name="MemoryUnitId">The memory unit to clean up.</param>
/// <param name="TenantId">The tenant identifier for namespacing.</param>
public sealed record CleanupInput(
    string MemoryUnitId,
    string TenantId,
    WorkflowTraceContext? TraceContext = null) : IWorkflowTraceContextCarrier
{
    /// <summary>Gets the server-captured projection revision for this operation.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ProjectionRevision? Revision { get; init; }

    /// <summary>Gets the case whose projection is being compensated.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? CaseId { get; init; }
}
