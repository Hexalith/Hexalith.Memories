// <copyright file="ITenantConfigurationActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using Dapr.Actors;

using Hexalith.Memories.Contracts.V1;

/// <summary>DAPR Actor interface for per-tenant embedding configuration storage.</summary>
public interface ITenantConfigurationActor : IActor
{
    /// <summary>Gets the tenant's embedding configuration, returning Google defaults if not configured.</summary>
    /// <param name="cancellationToken">Cancels the actor read.</param>
    /// <returns>The <see cref="TenantEmbeddingConfig"/> for this tenant.</returns>
    Task<TenantEmbeddingConfig> GetEmbeddingConfigAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads the active pair committed in the tenant lifecycle stream.</summary>
    /// <param name="cancellationToken">Cancels the actor read.</param>
    /// <returns>The pair, or null when the tenant is inactive or its pair cannot be verified.</returns>
    Task<TenantProjectionPair?> GetProjectionPairAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets the tenant's hybrid fusion weights, returning defaults when not configured.</summary>
    /// <returns>The <see cref="FusionWeights"/> for this tenant.</returns>
    Task<FusionWeights> GetFusionWeightsAsync();

    /// <summary>Sets the tenant's embedding configuration with reindex change detection.</summary>
    /// <param name="config">The new embedding configuration.</param>
    /// <param name="forceReindex">If true, allows breaking changes and sets the ReindexRequired flag.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task SetEmbeddingConfigAsync(TenantEmbeddingConfig config, bool forceReindex);

    /// <summary>Sets the tenant's hybrid fusion weights.</summary>
    /// <param name="weights">The new fusion weights.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task SetFusionWeightsAsync(FusionWeights weights);
}
