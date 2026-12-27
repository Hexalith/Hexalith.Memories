// <copyright file="SyntacticSearchAdapterRequest.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral request passed from <see cref="SyntacticSearchService"/> to <see cref="ISyntacticSearchAdapter"/>.</summary>
/// <param name="TenantId">The validated tenant identifier.</param>
/// <param name="QueryString">The escaped syntactic query expression including filters.</param>
/// <param name="GraphScopeKeys">Optional validated tenant-scoped syntactic keys restricting the search.</param>
/// <param name="Offset">The normalized zero-based offset.</param>
/// <param name="MaxResults">The normalized candidate window size.</param>
/// <param name="AllowBoundedPrefix">Whether the adapter may retry with a smaller backend-imposed prefix limit.</param>
public sealed record SyntacticSearchAdapterRequest(
    string TenantId,
    string QueryString,
    IReadOnlyCollection<string>? GraphScopeKeys,
    int Offset,
    int MaxResults,
    bool AllowBoundedPrefix);
