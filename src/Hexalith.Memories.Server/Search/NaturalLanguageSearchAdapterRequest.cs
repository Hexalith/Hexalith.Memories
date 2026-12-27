// <copyright file="NaturalLanguageSearchAdapterRequest.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral natural-language semantic vector search request.</summary>
/// <param name="TenantId">The validated tenant identifier.</param>
/// <param name="CaseId">Optional case scope applied before ranking.</param>
/// <param name="QueryVectorBytes">The little-endian float32 query vector bytes.</param>
/// <param name="TopK">The clamped nearest-neighbor count.</param>
/// <param name="AllowLowerResultLimit">Whether the adapter may retry with a smaller backend-imposed candidate limit.</param>
public sealed record NaturalLanguageSearchAdapterRequest(
    string TenantId,
    string? CaseId,
    byte[] QueryVectorBytes,
    int TopK,
    bool AllowLowerResultLimit);
