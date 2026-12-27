// <copyright file="GraphTraversalResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral result of traversing a tenant's memory graph from a start node.</summary>
/// <param name="Nodes">The traversed memory-unit nodes and their hop distances.</param>
/// <param name="GraphFound">Whether the tenant's graph exists.</param>
/// <param name="ElapsedMilliseconds">Observed backend traversal duration in milliseconds.</param>
public sealed record GraphTraversalResult(
    IReadOnlyList<GraphTraversedNode> Nodes,
    bool GraphFound,
    long ElapsedMilliseconds);
