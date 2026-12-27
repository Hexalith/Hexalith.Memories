// <copyright file="IGraphSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral port for bounded tenant graph traversal and read-gate coordination.</summary>
public interface IGraphSearchAdapter
{
    /// <summary>Executes a graph-scoped search operation inside the tenant's graph publication read gate.</summary>
    /// <typeparam name="TResult">The operation result type.</typeparam>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="operation">The search operation to execute under the read gate.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The value produced by <paramref name="operation"/>.</returns>
    Task<TResult> ExecuteWithinReadGateAsync<TResult>(
        string tenantId,
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default);

    /// <summary>Traverses the tenant's graph from <paramref name="startNodeId"/> up to <paramref name="depth"/> hops.</summary>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="startNodeId">The starting memory unit identifier.</param>
    /// <param name="depth">The maximum hop depth.</param>
    /// <param name="caseId">Optional case scope filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The traversed nodes and graph-existence status.</returns>
    Task<GraphTraversalResult> TraverseFromNodeAsync(
        string tenantId,
        string startNodeId,
        int depth,
        string? caseId,
        CancellationToken cancellationToken = default);

    /// <summary>Checks whether the tenant's graph currently holds at least one indexed memory unit.</summary>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true"/> when at least one memory unit exists in the tenant graph.</returns>
    Task<bool> HasIndexedMemoryUnitsAsync(
        string tenantId,
        CancellationToken cancellationToken = default);
}
