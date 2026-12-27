// <copyright file="SemanticSearchAdapterResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral KNN vector response returned by <see cref="ISemanticSearchAdapter"/>.</summary>
/// <param name="Hits">The raw vector hits with cosine distances.</param>
/// <param name="HasIndexedMemoryUnits">Whether the tenant's semantic index exists.</param>
/// <param name="Status">The backend query outcome classification.</param>
/// <param name="IndexName">Optional backend index name for diagnostic logging.</param>
/// <param name="DimensionMismatchCause">Optional underlying exception when <see cref="Status"/> is <see cref="SemanticSearchBackendStatus.VectorDimensionMismatch"/>.</param>
public sealed record SemanticSearchAdapterResult(
    IReadOnlyList<SemanticSearchHit> Hits,
    bool HasIndexedMemoryUnits,
    SemanticSearchBackendStatus Status,
    string? IndexName = null,
    Exception? DimensionMismatchCause = null);
