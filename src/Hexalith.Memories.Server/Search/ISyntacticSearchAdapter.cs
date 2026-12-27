// <copyright file="ISyntacticSearchAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral port for executing syntactic (BM25) search queries.</summary>
public interface ISyntacticSearchAdapter
{
    /// <summary>Executes a syntactic search request against the backing store.</summary>
    /// <param name="request">The validated syntactic search request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The backend search result and status classification.</returns>
    Task<SyntacticSearchAdapterResult> SearchAsync(
        SyntacticSearchAdapterRequest request,
        CancellationToken cancellationToken = default);
}
