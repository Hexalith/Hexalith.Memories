// <copyright file="ISyntacticEnrichmentAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral adapter for batch-loading syntactic enrichment fields for a tenant's memory units.</summary>
public interface ISyntacticEnrichmentAdapter
{
    /// <summary>Loads enrichment fields for the ordered list of memory unit identifiers within a tenant.</summary>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="memoryUnitIds">The ordered memory unit identifiers to enrich.</param>
    /// <param name="includeMetadataText">Whether to fetch the optional <c>metadataText</c> field.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A positional list aligned 1:1 with <paramref name="memoryUnitIds"/> where missing records are <see langword="null"/>.
    /// </returns>
    Task<IReadOnlyList<SyntacticEnrichmentRecord?>> GetEnrichmentRecordsAsync(
        string tenantId,
        IReadOnlyList<string> memoryUnitIds,
        bool includeMetadataText,
        CancellationToken cancellationToken = default);
}
