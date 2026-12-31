// <copyright file="CaseDeletionProjectionInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Cases;

/// <summary>Input for case deletion projection cleanup.</summary>
internal sealed record CaseDeletionProjectionInput(string TenantId, string CaseId, IReadOnlyList<string> MemoryUnitIds)
{
    /// <summary>Gets the accepted failure digests. Null preserves earlier workflow histories.</summary>
    public Dictionary<string, string>? FailureDigests { get; init; }

    /// <summary>Gets the server-protected tenant and principal binding for this workflow instance.</summary>
    public string? WorkflowAuthority { get; init; }
}
