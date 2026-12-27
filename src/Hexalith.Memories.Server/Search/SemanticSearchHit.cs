// <copyright file="SemanticSearchHit.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Single raw vector KNN hit returned by <see cref="ISemanticSearchAdapter"/>.</summary>
/// <param name="MemoryUnitId">The matched memory unit identifier.</param>
/// <param name="Distance">The raw vector cosine distance returned by the backend (0.0 = identical, 2.0 = opposite).</param>
public sealed record SemanticSearchHit(string MemoryUnitId, double Distance);
