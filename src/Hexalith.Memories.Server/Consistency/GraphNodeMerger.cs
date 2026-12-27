// <copyright file="GraphNodeMerger.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

using System.Globalization;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Logging;

/// <summary>
/// Story 8.2: graph re-merge helper. Reads the authoritative syntactic record via
/// <see cref="IConsistencyDocumentStoreAdapter"/> and re-creates the <c>MemoryUnit</c> node +
/// <c>CONTAINS</c> edge via <see cref="IConsistencyGraphStoreAdapter"/>. Used by
/// <c>RepairUnitActivity</c> when a unit's graph node has to be re-created.
/// </summary>
/// <remarks>
/// Graph re-merge is fully supported in Phase B because the syntactic hash carries every
/// field needed to reconstruct the node (content, contentHash, sourceUri, sourceType,
/// caseId, embeddingProvider, embeddingModel, ingestedBy, ingestedAt, metadataJson).
/// No embedding regeneration required — <c>embeddingDimensions</c> comes from the semantic hash.
/// </remarks>
public partial class GraphNodeMerger : IGraphNodeMerger
{
    private readonly IConsistencyDocumentStoreAdapter _documentStore;
    private readonly IConsistencyGraphStoreAdapter _graphStore;
    private readonly ILogger<GraphNodeMerger> _logger;

    /// <summary>Initializes a new instance of the <see cref="GraphNodeMerger"/> class.</summary>
    /// <param name="documentStore">The provider-neutral consistency document-store adapter.</param>
    /// <param name="graphStore">The provider-neutral consistency graph-store adapter.</param>
    /// <param name="logger">The logger instance.</param>
    public GraphNodeMerger(
        IConsistencyDocumentStoreAdapter documentStore,
        IConsistencyGraphStoreAdapter graphStore,
        ILogger<GraphNodeMerger> logger)
    {
        ArgumentNullException.ThrowIfNull(documentStore);
        ArgumentNullException.ThrowIfNull(graphStore);
        ArgumentNullException.ThrowIfNull(logger);
        _documentStore = documentStore;
        _graphStore = graphStore;
        _logger = logger;
    }

    /// <summary>
    /// Re-merges the graph node for a memory unit, reading all required fields from the
    /// authoritative syntactic hash.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="memoryUnitId">The memory unit identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task representing the operation.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when the syntactic hash is absent.</exception>
    public virtual async Task ReMergeFromSyntacticAsync(string tenantId, string memoryUnitId, CancellationToken ct)
    {
        TenantIdGuard.Validate(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        ct.ThrowIfCancellationRequested();

        ConsistencyHashSnapshot? syntacticSnapshot = await _documentStore
            .GetSyntacticHashAsync(tenantId, memoryUnitId, ct)
            .ConfigureAwait(false);
        if (syntacticSnapshot is null || syntacticSnapshot.Fields.Count == 0)
        {
            string syntacticKey = syntacticSnapshot?.Key ?? IndexSchemaDefinitions.BuildSyntacticKey(tenantId, memoryUnitId);
            throw new KeyNotFoundException(
                $"Cannot re-merge graph: syntactic hash '{syntacticKey}' is absent. "
                + "Unit is classified Unrepairable by the repair workflow.");
        }

        IReadOnlyDictionary<string, string> map = syntacticSnapshot.Fields;

        if (ContainsField(map, Ingestion.RedisProjectionFence.SourceVersionField))
        {
            throw new InvalidOperationException("repair-graph-projection-write-refused");
        }

        string content = GetRequired(map, "content");
        string contentHash = GetRequired(map, "contentHash");
        string sourceUri = GetRequired(map, "sourceUri");
        string sourceTypeRaw = GetRequired(map, "sourceType");
        string caseId = GetRequired(map, "caseId");
        string embeddingProvider = GetRequired(map, "embeddingProvider");
        string embeddingModel = GetRequired(map, "embeddingModel");
        string ingestedBy = GetRequired(map, "ingestedBy");
        string metadataJson = TryGetField(map, "metadataJson", out string? metadata) && metadata is not null ? metadata : "{}";

        DateTimeOffset ingestedAt = DateTimeOffset.TryParse(
            GetRequired(map, "ingestedAt"),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTimeOffset parsed)
            ? parsed
            : DateTimeOffset.UtcNow;

        SourceType sourceType = Enum.TryParse(sourceTypeRaw, ignoreCase: true, out SourceType st)
            ? st
            : SourceType.File;

        // Confirm the guarded node mutation before creating case or relationship records.
        // embeddingDimensions is not stored on the syntactic hash; use 0 as a placeholder so the
        // repaired node matches the non-dimensions schema. The authoritative dims live on the
        // semantic hash; dims on the graph node are informational only.
        bool applied = await _graphStore.ReMergeMemoryUnitAsync(
            tenantId,
            new ConsistencyGraphNodeMergeRequest(
                memoryUnitId,
                caseId,
                content,
                contentHash,
                sourceUri,
                sourceType,
                embeddingProvider,
                embeddingModel,
                EmbeddingDimensions: 0,
                ingestedBy,
                ingestedAt,
                metadataJson),
            ct).ConfigureAwait(false);

        if (!applied)
        {
            throw new InvalidOperationException("repair-graph-projection-write-refused");
        }

        LogReMergeCompleted(_logger, tenantId, memoryUnitId);
    }

    private static bool ContainsField(IReadOnlyDictionary<string, string> map, string key)
        => TryGetField(map, key, out _);

    private static bool TryGetField(IReadOnlyDictionary<string, string> map, string key, out string? value)
    {
        if (map.TryGetValue(key, out value))
        {
            return true;
        }

        foreach (KeyValuePair<string, string> pair in map)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = pair.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static string GetRequired(IReadOnlyDictionary<string, string> map, string key)
    {
        if (!TryGetField(map, key, out string? value) || string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException(
                $"Syntactic hash is missing required field '{key}'; cannot re-merge graph node.");
        }

        return value;
    }

    [LoggerMessage(
        EventId = 8211,
        Level = LogLevel.Information,
        Message = "GraphReMergeCompleted tenant '{TenantId}' unit '{MemoryUnitId}'")]
    private static partial void LogReMergeCompleted(ILogger logger, string tenantId, string memoryUnitId);
}
