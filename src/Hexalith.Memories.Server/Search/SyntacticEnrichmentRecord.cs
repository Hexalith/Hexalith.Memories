// <copyright file="SyntacticEnrichmentRecord.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

/// <summary>Provider-neutral syntactic hash fields fetched to enrich vector or graph search hits.</summary>
/// <param name="Content">The stored text content.</param>
/// <param name="SourceUri">The stored source URI.</param>
/// <param name="SourceType">The raw source-type token.</param>
/// <param name="CaseId">The optional case identifier.</param>
/// <param name="MetadataText">The optional searchable metadata text.</param>
public sealed record SyntacticEnrichmentRecord(
    string? Content,
    string? SourceUri,
    string? SourceType,
    string? CaseId,
    string? MetadataText)
{
    /// <summary>Checks whether an enrichment record contains all required syntactic fields.</summary>
    /// <param name="record">The enrichment record returned by <see cref="ISyntacticEnrichmentAdapter"/>.</param>
    /// <returns><see langword="true"/> when content, sourceUri, and sourceType are all non-empty; otherwise <see langword="false"/>.</returns>
    internal static bool HasRequiredEnrichmentFields(SyntacticEnrichmentRecord? record)
        => record is not null
        && !string.IsNullOrEmpty(record.Content)
        && !string.IsNullOrEmpty(record.SourceUri)
        && !string.IsNullOrEmpty(record.SourceType);
}
