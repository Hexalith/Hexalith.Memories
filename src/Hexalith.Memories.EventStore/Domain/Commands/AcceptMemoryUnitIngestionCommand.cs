// <copyright file="AcceptMemoryUnitIngestionCommand.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Commands;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;

/// <summary>Accepts a V1 memory-unit ingestion intent at EventStore before projection workflow scheduling.</summary>
/// <param name="TenantId">The authoritative tenant identifier.</param>
/// <param name="CaseId">The owning case identifier within the tenant.</param>
/// <param name="MemoryUnitId">The authoritative memory-unit aggregate identifier.</param>
/// <param name="OperationScope">The V1 ingestion operation scope (<c>ingest-file</c>, <c>ingest-refresh</c>, or <c>ingest-url</c>).</param>
/// <param name="IdempotencyToken">Optional caller-supplied ordinal retry token.</param>
/// <param name="SourceUri">The logical source URI or URL.</param>
/// <param name="SourceType">The source type of the ingestion request.</param>
/// <param name="ContentType">The declared content type.</param>
/// <param name="IngestedBy">The ingesting principal identity recorded for provenance.</param>
/// <param name="PayloadSha256">The SHA-256 digest of inline or claim-checked source bytes, or <see langword="null"/> for URL fetches.</param>
/// <param name="PayloadByteLength">The byte length of source content, or <c>0</c> for URL fetches.</param>
/// <param name="CausationId">Optional causation identifier.</param>
/// <param name="CorrelationId">Optional correlation identifier.</param>
/// <param name="MetadataSha256">Optional canonical ordinal SHA-256 digest of ingestion metadata, or <see langword="null"/> when empty.</param>
/// <param name="SourceRevisionNumber">Optional monotonic source revision number for refresh requests, or <see langword="null"/> for non-refresh requests.</param>
/// <param name="ExpectedMemoryUnitId">Optional canonical predecessor memory-unit identifier for refresh requests.</param>
/// <param name="ReopenSourceVersion">Optional transient cleanup snapshot version to reopen for refresh requests.</param>
public sealed record AcceptMemoryUnitIngestionCommand(
    string TenantId,
    string CaseId,
    string MemoryUnitId,
    string OperationScope,
    string? IdempotencyToken,
    string SourceUri,
    SourceType SourceType,
    string ContentType,
    string IngestedBy,
    string? PayloadSha256,
    long PayloadByteLength,
    string? CausationId,
    string? CorrelationId,
    string? MetadataSha256 = null,
    long? SourceRevisionNumber = null,
    string? ExpectedMemoryUnitId = null,
    string? ReopenSourceVersion = null) : IMemoriesCommandContract, Hexalith.EventStore.Contracts.Commands.ICommandContract
{
    /// <inheritdoc/>
    public static string Domain => MemoriesDomain.MemoryUnits;

    /// <inheritdoc/>
    public static string CommandType => "accept-memory-unit-ingestion";

    /// <inheritdoc/>
    public string AggregateId => MemoryUnitId;
}
