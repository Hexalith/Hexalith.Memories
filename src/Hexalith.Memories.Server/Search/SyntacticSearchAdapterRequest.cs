// <copyright file="SyntacticSearchAdapterRequest.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using Hexalith.Memories.Contracts.V1;

/// <summary>Validated search inputs for a syntactic search adapter.</summary>
/// <param name="Query">The tenant, search terms, filters and normalized page window.</param>
/// <param name="GraphScopeKeys">Optional validated tenant-scoped keys restricting the search.</param>
/// <param name="AllowBoundedPrefix">Whether the adapter may retry with a smaller backend-imposed prefix limit.</param>
public sealed record SyntacticSearchAdapterRequest(
    SearchQuery Query,
    IReadOnlyCollection<string>? GraphScopeKeys,
    bool AllowBoundedPrefix);
