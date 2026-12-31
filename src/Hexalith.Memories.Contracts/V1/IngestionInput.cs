// <copyright file="IngestionInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1;

/// <summary>Input for the ingestion workflow — a single file to be processed through the full pipeline.</summary>
public sealed record IngestionInput : IWorkflowTraceContextCarrier
{
    /// <summary>The maximum raw byte length of inline or claim-checked ingestion content.</summary>
    public const int MaxContentBytes = 1024 * 1024;

    /// <summary>Gets the server-captured projection revision. Historical and compatibility inputs may omit it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ProjectionRevision? Revision { get; init; }

    /// <summary>Gets scheduler-owned failed-attempt lineage. Null preserves every ordinary and historical workflow's identity rules.</summary>
    public FailedIngestionRetry? FailedRetry { get; init; }

    public required string TenantId { get; init; }

    public required string CaseId { get; init; }

    public required string SourceUri { get; init; }

    /// <summary>Gets the payload bytes. Required (non-null, non-empty) when <see cref="SourceType"/> is <see cref="SourceType.File"/>; MUST be null (or empty) when <see cref="SourceType"/> is <see cref="SourceType.Url"/> — the workflow fetches the body via FetchUrlActivity.</summary>
    public byte[]? ContentBytes { get; init; }

    /// <summary>Gets the optional claim-check reference for non-URL payload bytes. New server schedules use this instead of serializing <see cref="ContentBytes"/> into workflow history.</summary>
    public WorkflowPayloadReference? PayloadReference { get; init; }

    public required string ContentType { get; init; }

    public required SourceType SourceType { get; init; }

    public required string IngestedBy { get; init; }

    // Pinned to StringComparer.Ordinal (decision D6 — committed-branch review 2026-04-24) so the
    // CloudEvent metadata keys the workflow reads back (e.g., "cloudevent.type",
    // "event.aggregateType") match exactly what the producers wrote. Default
    // EqualityComparer<string>.Default is also ordinal today, but pinning makes the contract
    // explicit and guards against future ambiguity.
    // S6-P12 (re-review 2026-04-25): fast-path skips reallocation when the assigned dictionary
    // already uses StringComparer.Ordinal — preserves reference identity for `with`-expressions
    // that round-trip the same Metadata instance.
    public Dictionary<string, MetadataField> Metadata
    {
        get => field ??= new Dictionary<string, MetadataField>(StringComparer.Ordinal);
        init => field = value switch
        {
            null => new Dictionary<string, MetadataField>(StringComparer.Ordinal),
            Dictionary<string, MetadataField> existing when ReferenceEquals(existing.Comparer, StringComparer.Ordinal) => existing,
            _ => new Dictionary<string, MetadataField>(value, StringComparer.Ordinal),
        };
    }

    public string? CausationId { get; init; }

    public string? CorrelationId { get; init; }

    /// <summary>Gets the durable workflow configuration captured at scheduling time.</summary>
    public IngestionWorkflowConfiguration? WorkflowConfiguration { get; init; }

    /// <summary>Gets the serialized request trace context captured before scheduling the workflow.</summary>
    public WorkflowTraceContext? TraceContext { get; init; }

    /// <summary>
    /// Gets the optional explicit idempotency token. When supplied it takes precedence over
    /// <see cref="SourceUri"/> as the dedup identity, so two near-simultaneous ingests carrying the same
    /// token resolve to a single memory unit. When absent (the default), dedup falls back to the
    /// <see cref="SourceUri"/> natural key exactly as before. A supplied token <em>augments</em> the
    /// permanent <c>sourceUri → MemoryUnitId</c> mapping; it never replaces it. Story 18.4.
    /// </summary>
    public string? IdempotencyToken { get; init; }

    /// <summary>Gets whether the scheduler durably admitted this workflow to the source inventory. Absent on legacy histories.</summary>
    public bool SourceInventoryTracked { get; init; }

    /// <summary>Gets whether to conditionally refresh successful content. Ordinary ingestion retains its deduplication defaults.</summary>
    public bool RefreshExistingSource { get; init; }

    /// <summary>Gets the nonnegative monotonic source revision supplied by the authoritative producer.</summary>
    public long SourceRevisionNumber { get; init; }

    /// <summary>Gets the scheduler-captured binding of revision identity, source, content type, metadata and exact bytes.</summary>
    public string? RefreshIdentityDigest { get; init; }

    /// <summary>Gets the canonical predecessor required for refresh publication, or null when the source has never been published.</summary>
    public string? ExpectedMemoryUnitId { get; init; }

    /// <summary>Gets a verified transient cleanup snapshot to reopen; permanent source fences can never be reopened.</summary>
    public string? ReopenSourceVersion { get; init; }

    /// <summary>Gets the scheduler-owned reservation fence for this execution. Absent for direct children and historical inputs.</summary>
    public string? AdmissionFence { get; init; }

    /// <summary>Gets the server-protected tenant and principal binding for this workflow instance.</summary>
    public string? WorkflowAuthority { get; init; }
}
