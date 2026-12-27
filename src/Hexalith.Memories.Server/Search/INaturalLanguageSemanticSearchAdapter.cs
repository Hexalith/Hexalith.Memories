// <copyright file="INaturalLanguageSemanticSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral port for querying the natural-language semantic vector index.</summary>
public interface INaturalLanguageSemanticSearchAdapter
{
    /// <summary>Executes a KNN search against the tenant's natural-language vector index.</summary>
    /// <param name="request">The validated search request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The ranked natural-language hits and index existence status.</returns>
    Task<NaturalLanguageSearchAdapterResult> SearchAsync(
        NaturalLanguageSearchAdapterRequest request,
        CancellationToken cancellationToken = default);
}
