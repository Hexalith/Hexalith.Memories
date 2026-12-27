// <copyright file="ConsistencyGraphNodeMergeRequest.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

using Hexalith.Memories.Contracts.V1;

/// <summary>Provider-neutral parameters for re-merging a repaired memory-unit node and case containment edge.</summary>
/// <param name="MemoryUnitId">The memory unit identifier.</param>
/// <param name="CaseId">The owning case identifier.</param>
/// <param name="Content">The stored text content.</param>
/// <param name="ContentHash">The stored content hash.</param>
/// <param name="SourceUri">The stored source URI.</param>
/// <param name="SourceType">The parsed source type.</param>
/// <param name="EmbeddingProvider">The embedding provider name.</param>
/// <param name="EmbeddingModel">The embedding model name.</param>
/// <param name="EmbeddingDimensions">Informational embedding dimension count.</param>
/// <param name="IngestedBy">The ingesting actor identifier.</param>
/// <param name="IngestedAt">The ingestion timestamp.</param>
/// <param name="MetadataJson">Serialized metadata JSON payload.</param>
public sealed record ConsistencyGraphNodeMergeRequest(
    string MemoryUnitId,
    string CaseId,
    string Content,
    string ContentHash,
    string SourceUri,
    SourceType SourceType,
    string EmbeddingProvider,
    string EmbeddingModel,
    int EmbeddingDimensions,
    string IngestedBy,
    DateTimeOffset IngestedAt,
    string MetadataJson);
