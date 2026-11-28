// <copyright file="ExtractionInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows.Contracts;

using System.Text.Json.Serialization;

/// <summary>Input for content extraction via Kreuzberg.</summary>
/// <remarks>
/// Record equality compares byte snapshots by reference. An unmodified <c>with</c>
/// copy shares it. Assigning nonempty bytes creates a separately owned snapshot.
/// </remarks>
/// <param name="SourceUri">The URI identifying the content source.</param>
/// <param name="ContentBytes">The raw file bytes to extract text from.</param>
/// <param name="ContentType">The MIME type of the content (e.g. application/pdf).</param>
/// <param name="SourceType">The origin type of the ingested content.</param>
/// <param name="TenantId">
/// Tenant identifier used by the per-tenant extraction concurrency gate (Story 6.2). Defaults to the empty
/// string so legacy workflow history that predates the field deserializes without throwing; the activity
/// treats empty/whitespace values as a contract-violation and fails fast.
/// </param>
/// <param name="MemoryUnitId">Optional memory-unit identifier used to scope claim-checked extracted text.</param>
/// <param name="PayloadReference">Optional claim-check reference for <paramref name="ContentBytes"/>.</param>
public sealed record ExtractionInput(
    [property: JsonPropertyOrder(-2)] string SourceUri,
    byte[] ContentBytes,
    string ContentType,
    SourceType SourceType,
    string TenantId = "",
    string MemoryUnitId = "",
    WorkflowPayloadReference? PayloadReference = null,
    WorkflowTraceContext? TraceContext = null) : IWorkflowTraceContextCarrier
{
    private readonly byte[]? _contentBytes = Snapshot(ContentBytes);

    /// <summary>Gets a copy of the raw file bytes or snapshots their initial value.</summary>
    [JsonPropertyOrder(-1)]
    public byte[] ContentBytes
    {
        get => Snapshot(_contentBytes)!;
        init => _contentBytes = Snapshot(value);
    }

    /// <summary>Reads the owned bytes without copying and reports whether content is present.</summary>
    internal bool TryGetContentSpan(out ReadOnlySpan<byte> content)
    {
        content = _contentBytes;
        return _contentBytes is not null;
    }

    // Retained invalid payloads can contain null. Preserve it so existing validation can reject it.
    private static byte[]? Snapshot(byte[]? bytes)
        => bytes is null ? null : bytes.AsSpan().ToArray();
}
