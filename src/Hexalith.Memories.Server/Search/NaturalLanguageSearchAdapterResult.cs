// <copyright file="NaturalLanguageSearchAdapterResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral response returned by <see cref="INaturalLanguageSemanticSearchAdapter"/>.</summary>
/// <param name="Hits">The ranked natural-language vector hits.</param>
/// <param name="HasIndex">Whether the tenant's natural-language vector index exists.</param>
/// <param name="MissingIndexName">Optional missing index name when <paramref name="HasIndex"/> is <see langword="false"/>.</param>
public sealed record NaturalLanguageSearchAdapterResult(
    IReadOnlyList<NaturalLanguageSemanticSearchHit> Hits,
    bool HasIndex,
    string? MissingIndexName = null);
