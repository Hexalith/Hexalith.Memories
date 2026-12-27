// <copyright file="GraphTraversedNode.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Single memory-unit node returned by a bounded graph traversal.</summary>
/// <param name="NodeId">The traversed memory unit identifier.</param>
/// <param name="HopDistance">The non-negative hop distance from the start node.</param>
public sealed record GraphTraversedNode(string NodeId, int HopDistance);
