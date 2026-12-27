// <copyright file="ConsistencyInspectionService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

using System.Globalization;
using System.Text.RegularExpressions;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Logging;

/// <summary>
/// Synchronous per-memory-unit consistency probe. Shared by the inspection endpoint
/// (<c>GET /api/v1/tenants/{tenantId}/consistency/inspect/{id}</c>) AND by
/// <c>RepairUnitActivity</c> (for the fresh re-verify before repair — Risk #1).
/// </summary>
/// <remarks>
/// <para>
/// Activities cannot be invoked directly from a minimal-API handler (they require DAPR
/// runtime plumbing). Factoring the probe into a service lets both paths use identical
/// backend-presence logic and the <c>RepairPlanCalculator</c> mapping.
/// </para>
/// <para>
/// The service throws <see cref="ArgumentException"/> for blank memory-unit IDs (400
/// at the HTTP boundary) and <see cref="KeyNotFoundException"/> when all three backends
/// report absent (404 at the HTTP boundary). Both exceptions are documented intentional
/// control flow — not bugs.
/// </para>
/// </remarks>
public partial class ConsistencyInspectionService : IConsistencyInspectionService
{
    private readonly IConsistencyDocumentStoreAdapter _documentStore;
    private readonly IConsistencyGraphStoreAdapter _graphStore;
    private readonly ILogger<ConsistencyInspectionService> _logger;

    /// <summary>Initializes a new instance of the <see cref="ConsistencyInspectionService"/> class.</summary>
    /// <param name="documentStore">The provider-neutral consistency document-store adapter.</param>
    /// <param name="graphStore">The provider-neutral consistency graph-store adapter.</param>
    /// <param name="logger">The logger instance.</param>
    public ConsistencyInspectionService(
        IConsistencyDocumentStoreAdapter documentStore,
        IConsistencyGraphStoreAdapter graphStore,
        ILogger<ConsistencyInspectionService> logger)
    {
        ArgumentNullException.ThrowIfNull(documentStore);
        ArgumentNullException.ThrowIfNull(graphStore);
        ArgumentNullException.ThrowIfNull(logger);
        _documentStore = documentStore;
        _graphStore = graphStore;
        _logger = logger;
    }

    /// <summary>
    /// Probes the three backends for a single memory unit and returns a full inspection result.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="memoryUnitId">The opaque memory unit identifier, passed exactly as returned by Memories.</param>
    /// <param name="ct">Cancellation token. Observed by all three probes.</param>
    /// <returns>The inspection result when at least one backend reports the unit.</returns>
    /// <exception cref="ArgumentException">Thrown when either identifier is blank or the tenant identifier is malformed.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when all three backends report absent.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="ct"/> is cancelled.</exception>
    public virtual async Task<ConsistencyInspectionResult> InspectAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken ct)
    {
        TenantIdGuard.Validate(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        ct.ThrowIfCancellationRequested();

        ConsistencyInspectionResult? result = await ProbeCandidateAsync(tenantId, memoryUnitId, ct).ConfigureAwait(false);
        if (result is not null)
        {
            return result;
        }

        if (TryGetGuidDAlias(memoryUnitId, out string guidDAlias))
        {
            result = await ProbeCandidateAsync(tenantId, guidDAlias, ct).ConfigureAwait(false);
            if (result is not null)
            {
                return result;
            }
        }

        throw new KeyNotFoundException(
            $"Memory unit '{memoryUnitId}' not found in any backend for tenant '{tenantId}'.");
    }

    /// <summary>
    /// Preserves the legacy repair-seam validation for Crockford-base32 ULID and GUID identifiers.
    /// </summary>
    /// <param name="memoryUnitId">Candidate identifier.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when the identifier matches neither the ULID nor a GUID pattern.
    /// </exception>
    /// <remarks>
    /// <c>InspectAsync</c> accepts opaque non-blank identifiers and does not call this method.
    /// <c>RepairUnitActivity</c> retains the existing normalization behavior through
    /// <see cref="NormalizeMemoryUnitId"/>.
    /// </remarks>
    public static void ValidateMemoryUnitIdFormat(string memoryUnitId)
        => _ = NormalizeMemoryUnitId(memoryUnitId);

    /// <summary>
    /// Validates and canonicalizes a memory-unit identifier so backend lookups use the stored key shape.
    /// ULIDs are returned unchanged; accepted GUIDs normalize to lowercase hyphenated <c>D</c> format.
    /// </summary>
    /// <param name="memoryUnitId">Candidate identifier.</param>
    /// <returns>The canonical lookup key to use against the document and graph stores.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when the identifier matches neither the ULID nor a GUID pattern.
    /// </exception>
    public static string NormalizeMemoryUnitId(string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        if (UlidRegex().IsMatch(memoryUnitId))
        {
            return memoryUnitId;
        }

        if (LegacyGuidRegex().IsMatch(memoryUnitId))
        {
            string format = memoryUnitId.Contains('-', StringComparison.Ordinal) ? "D" : "N";
            return Guid.ParseExact(memoryUnitId, format).ToString("D");
        }

        throw new ArgumentException(
            $"Memory unit ID '{memoryUnitId}' must be a 26-character Crockford-base32 ULID or a GUID (D or N format).",
            nameof(memoryUnitId));
    }

    private async Task<ConsistencyInspectionResult?> ProbeCandidateAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        Task<ConsistencyHashSnapshot?> syntacticTask = _documentStore.GetSyntacticHashAsync(tenantId, memoryUnitId, ct);
        Task<ConsistencyVectorHashSnapshot?> semanticTask = _documentStore.GetSemanticVectorHashAsync(tenantId, memoryUnitId, ct);
        Task<ConsistencyVectorHashSnapshot?> naturalLanguageSemanticTask = _documentStore.GetNaturalLanguageVectorHashAsync(tenantId, memoryUnitId, ct);
        Task<ConsistencyGraphProbeResult> graphTask = _graphStore.ProbeMemoryUnitAsync(tenantId, memoryUnitId, ct);

        ConsistencyHashSnapshot? syntacticSnapshot = await syntacticTask.ConfigureAwait(false);
        ConsistencyVectorHashSnapshot? semanticSnapshot = await semanticTask.ConfigureAwait(false);
        ConsistencyVectorHashSnapshot? naturalLanguageSemanticSnapshot = await naturalLanguageSemanticTask.ConfigureAwait(false);
        ConsistencyGraphProbeResult graphProbe = await graphTask.ConfigureAwait(false);

        bool syntacticPresent = syntacticSnapshot is { Fields.Count: > 0 };
        bool semanticPresent = SnapshotBelongsToMemoryUnit(semanticSnapshot, memoryUnitId);
        bool naturalLanguageSemanticPresent = naturalLanguageSemanticSnapshot is { Fields.Count: > 0 };
        bool graphExists = graphProbe.Exists;
        ConsistencyGraphDetail? graphDetail = graphProbe.Detail;

        if (!syntacticPresent && !semanticPresent && !graphExists && !naturalLanguageSemanticPresent)
        {
            return null;
        }

        ConsistencySyntacticDetail? syntacticDetail = syntacticPresent
            ? ExtractSyntacticDetail(syntacticSnapshot!.Fields)
            : null;

        ConsistencySemanticDetail? semanticDetail = semanticPresent
            ? ExtractSemanticDetail(semanticSnapshot!)
            : null;

        ConsistencySemanticDetail? naturalLanguageSemanticDetail = naturalLanguageSemanticPresent
            ? ExtractSemanticDetail(naturalLanguageSemanticSnapshot!)
            : null;

        NaturalLanguageEmbeddingStatus naturalLanguageEmbeddingStatus = syntacticPresent
            ? ReadNaturalLanguageEmbeddingStatus(syntacticSnapshot!.Fields)
            : NaturalLanguageEmbeddingStatus.NotApplicable;

        string? consistencyNote = NaturalLanguageConsistencyState.BuildConsistencyNote(
            naturalLanguageEmbeddingStatus,
            naturalLanguageSemanticPresent);
        ConsistencyNoteKind consistencyNoteKind = NaturalLanguageConsistencyState.BuildConsistencyNoteKind(
            naturalLanguageEmbeddingStatus,
            naturalLanguageSemanticPresent);

        ConsistencyRepairRecommendation recommendation =
            RepairPlanCalculator.Calculate(syntacticPresent, semanticPresent, graphExists);

        LogInspection(
            _logger,
            tenantId,
            memoryUnitId,
            syntacticPresent,
            semanticPresent,
            graphExists,
            recommendation.ToString());

        return new ConsistencyInspectionResult(
            tenantId,
            memoryUnitId,
            syntacticPresent,
            semanticPresent,
            graphExists,
            syntacticDetail,
            semanticDetail,
            graphExists ? graphDetail : null,
            recommendation,
            DateTimeOffset.UtcNow)
        {
            NaturalLanguageSemanticPresent = naturalLanguageSemanticPresent,
            NaturalLanguageSemanticDetail = naturalLanguageSemanticDetail,
            NaturalLanguageEmbeddingStatus = naturalLanguageEmbeddingStatus,
            ConsistencyNote = consistencyNote,
            ConsistencyNoteKind = consistencyNoteKind,
        };
    }

    private static bool TryGetGuidDAlias(string memoryUnitId, out string guidDAlias)
    {
        if (memoryUnitId.Length == 32 && LegacyGuidRegex().IsMatch(memoryUnitId))
        {
            guidDAlias = Guid.ParseExact(memoryUnitId, "N").ToString("D");
            return true;
        }

        guidDAlias = string.Empty;
        return false;
    }

    [GeneratedRegex(@"^[0-9A-HJKMNP-TV-Z]{26}$")]
    private static partial Regex UlidRegex();

    [GeneratedRegex(@"^(?:[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}|[0-9a-fA-F]{32})$")]
    private static partial Regex LegacyGuidRegex();

    private static ConsistencySyntacticDetail ExtractSyntacticDetail(IReadOnlyDictionary<string, string> map)
    {
        DateTimeOffset ingestedAt = DateTimeOffset.TryParse(
            GetValue(map, "ingestedAt"),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTimeOffset parsed)
            ? parsed
            : DateTimeOffset.MinValue;

        return new ConsistencySyntacticDetail(
            ContentHash: GetValue(map, "contentHash"),
            IngestedAt: ingestedAt,
            SourceUri: GetValue(map, "sourceUri"),
            SourceType: GetValue(map, "sourceType"),
            CaseId: GetValue(map, "caseId"),
            EmbeddingProvider: GetValue(map, "embeddingProvider"),
            EmbeddingModel: GetValue(map, "embeddingModel"));
    }

    private static ConsistencySemanticDetail ExtractSemanticDetail(ConsistencyVectorHashSnapshot snapshot)
    {
        int dims = snapshot.EmbeddingByteLength.HasValue
            ? snapshot.EmbeddingByteLength.Value / sizeof(float)
            : 0;

        // If the hash carries a dims field directly, prefer it.
        if (TryGetField(snapshot.Fields, "embeddingDimensions", out string? dimsValue) &&
            int.TryParse(dimsValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedDims))
        {
            dims = parsedDims;
        }

        return new ConsistencySemanticDetail(dims, snapshot.Key);
    }

    private static NaturalLanguageEmbeddingStatus ReadNaturalLanguageEmbeddingStatus(IReadOnlyDictionary<string, string> syntacticFields)
        => TryGetField(syntacticFields, "metadataJson", out string? metadataJson)
            ? NaturalLanguageConsistencyState.ReadStatus(metadataJson)
            : NaturalLanguageEmbeddingStatus.NotApplicable;

    private static bool SnapshotBelongsToMemoryUnit(ConsistencyVectorHashSnapshot? snapshot, string memoryUnitId)
        => snapshot is { Fields.Count: > 0 }
            && string.Equals(
                GetValue(snapshot.Fields, "memoryUnitId"),
                memoryUnitId,
                StringComparison.Ordinal);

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

    private static string GetValue(IReadOnlyDictionary<string, string> map, string key)
        => TryGetField(map, key, out string? value) && value is not null ? value : string.Empty;

    [LoggerMessage(
        EventId = 8200,
        Level = LogLevel.Information,
        Message = "ConsistencyInspection tenant '{TenantId}' unit '{MemoryUnitId}': syntactic={Syntactic}, semantic={Semantic}, graph={Graph}, recommendation={Recommendation}")]
    private static partial void LogInspection(
        ILogger logger,
        string tenantId,
        string memoryUnitId,
        bool syntactic,
        bool semantic,
        bool graph,
        string recommendation);
}
