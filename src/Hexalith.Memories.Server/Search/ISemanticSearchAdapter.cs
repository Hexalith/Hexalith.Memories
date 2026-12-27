// <copyright file="ISemanticSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral port for executing KNN semantic vector queries.</summary>
public interface ISemanticSearchAdapter
{
    /// <summary>Executes a semantic KNN search against the backing vector index.</summary>
    /// <param name="request">The validated semantic search request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The raw KNN hits and outcome classification.</returns>
    Task<SemanticSearchAdapterResult> SearchAsync(
        SemanticSearchAdapterRequest request,
        CancellationToken cancellationToken = default);
}
