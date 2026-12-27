// <copyright file="IConsistencyDocumentStoreAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

/// <summary>Provider-neutral port for probing syntactic and vector hashes during consistency inspection and repair.</summary>
public interface IConsistencyDocumentStoreAdapter
{
    /// <summary>Reads the syntactic hash fields for a tenant's memory unit, or <see langword="null"/> when absent.</summary>
    /// <param name="tenantId">The validated tenant identifier.</param>
    /// <param name="memoryUnitId">The memory unit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The syntactic hash snapshot when present; otherwise <see langword="null"/>.</returns>
    Task<ConsistencyHashSnapshot?> GetSyntacticHashAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the semantic vector hash (preferring chunk keys when present) for a tenant's memory unit.</summary>
    /// <param name="tenantId">The validated tenant identifier.</param>
    /// <param name="memoryUnitId">The memory unit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The semantic vector snapshot when present; otherwise <see langword="null"/>.</returns>
    Task<ConsistencyVectorHashSnapshot?> GetSemanticVectorHashAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the natural-language semantic vector hash for a tenant's memory unit.</summary>
    /// <param name="tenantId">The validated tenant identifier.</param>
    /// <param name="memoryUnitId">The memory unit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The natural-language vector snapshot when present; otherwise <see langword="null"/>.</returns>
    Task<ConsistencyVectorHashSnapshot?> GetNaturalLanguageVectorHashAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken cancellationToken = default);
}
