// <copyright file="MemoryUnitDeletionProjectionInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Cases;

using System.Text.Json.Serialization;
using Hexalith.Memories.Contracts.V1;

/// <summary>Input for a workflow-owned memory-unit cleanup projection.</summary>
internal sealed record MemoryUnitDeletionProjectionInput(
    string TenantId,
    string CaseId,
    string MemoryUnitId,
    IReadOnlyList<string> AnnotationMemoryUnitIds)
{
    /// <summary>Gets the accepted failure digests. Null preserves earlier workflow histories.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? FailureDigests { get; init; }

    /// <summary>Gets the exact revision to compensate for a superseded refresh candidate.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProjectionRevision? Revision { get; init; }

    /// <summary>Gets the server-protected tenant and principal binding for this workflow instance.</summary>
    public string? WorkflowAuthority { get; init; }
}
