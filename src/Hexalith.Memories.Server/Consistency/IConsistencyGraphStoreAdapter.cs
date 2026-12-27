// <copyright file="IConsistencyGraphStoreAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

/// <summary>Provider-neutral port for probing and repairing memory-unit nodes in the tenant graph.</summary>
public interface IConsistencyGraphStoreAdapter
{
    /// <summary>Probes whether a memory-unit node exists in the tenant's graph and counts its edges.</summary>
    /// <param name="tenantId">The validated tenant identifier.</param>
    /// <param name="memoryUnitId">The memory unit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The existence flag and edge-count summary.</returns>
    Task<ConsistencyGraphProbeResult> ProbeMemoryUnitAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default);

    /// <summary>Re-merges a repaired memory-unit node, owning case node, and containment edge under graph guards.</summary>
    /// <param name="tenantId">The validated tenant identifier.</param>
    /// <param name="request">The memory-unit node payload to merge.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when both guarded node and edge merges were applied; <see langword="false"/> when
    /// refused by a projection guard.
    /// </returns>
    Task<bool> ReMergeMemoryUnitAsync(
        string tenantId,
        ConsistencyGraphNodeMergeRequest request,
        CancellationToken cancellationToken = default);
}
