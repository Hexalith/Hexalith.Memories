// <copyright file="SyntacticSearchAdapterResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using Hexalith.Memories.Contracts.V1;

/// <summary>Provider-neutral response returned by <see cref="ISyntacticSearchAdapter"/>.</summary>
/// <param name="Results">The ranked, hydrated syntactic results.</param>
/// <param name="TotalCount">The total match count reported by the backend.</param>
/// <param name="HasIndexedMemoryUnits">Whether the tenant's syntactic index contains any indexed memory units.</param>
/// <param name="Status">The backend query outcome classification.</param>
/// <param name="IndexName">Optional backend index name for diagnostic logging.</param>
public sealed record SyntacticSearchAdapterResult(
    IReadOnlyList<ScoredResult> Results,
    long TotalCount,
    bool HasIndexedMemoryUnits,
    SyntacticSearchBackendStatus Status,
    string? IndexName = null);
