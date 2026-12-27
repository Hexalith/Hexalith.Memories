// <copyright file="SemanticSearchAdapterRequest.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral KNN vector query request passed from <see cref="SemanticSearchService"/> to <see cref="ISemanticSearchAdapter"/>.</summary>
/// <param name="TenantId">The validated tenant identifier.</param>
/// <param name="CaseId">Optional case scope for candidate selection.</param>
/// <param name="CloudEventSubject">Optional exact subject filter.</param>
/// <param name="QueryVectorBytes">The little-endian float32 query vector bytes.</param>
/// <param name="EmbeddingDimensions">The expected vector dimension count.</param>
/// <param name="CandidateCount">The requested nearest-neighbor candidate count.</param>
/// <param name="GraphScopeKeys">Optional validated tenant-scoped semantic keys restricting the KNN search.</param>
/// <param name="AllowLowerResultLimit">Whether the adapter may retry with a smaller backend-imposed candidate limit.</param>
public sealed record SemanticSearchAdapterRequest(
    string TenantId,
    string? CaseId,
    string? CloudEventSubject,
    byte[] QueryVectorBytes,
    int EmbeddingDimensions,
    int CandidateCount,
    IReadOnlyCollection<string>? GraphScopeKeys,
    bool AllowLowerResultLimit);
