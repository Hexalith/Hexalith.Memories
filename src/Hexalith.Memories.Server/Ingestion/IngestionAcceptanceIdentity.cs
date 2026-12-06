// <copyright file="IngestionAcceptanceIdentity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

using BaUlid = ByteAether.Ulid.Ulid;

using Hexalith.Memories.Contracts.V1;

/// <summary>
/// Derives deterministic, ordinal-scoped EventStore and workflow identities for V1 ingestion acceptance
/// without case folding, Unicode normalization, or an auxiliary mutable store.
/// </summary>
internal static class IngestionAcceptanceIdentity
{
    /// <summary>Operation scope for ordinary file/content ingestion on <c>POST /api/v1/ingest</c>.</summary>
    internal const string OperationIngestFile = "ingest-file";

    /// <summary>Operation scope for explicit refresh ingestion on <c>POST /api/v1/ingest</c>.</summary>
    internal const string OperationIngestRefresh = "ingest-refresh";

    /// <summary>Operation scope for URL ingestion on <c>POST /api/v1/ingest/url</c>.</summary>
    internal const string OperationIngestUrl = "ingest-url";

    /// <summary>Maximum allowed character length for caller-supplied V1 idempotency tokens.</summary>
    internal const int MaxIdempotencyTokenLength = 200;

    private static readonly BaUlid.GenerationOptions UlidOptions = new()
    {
        Monotonicity = BaUlid.GenerationOptions.MonotonicityOptions.MonotonicIncrement,
    };

    /// <summary>Resolves the V1 operation scope for an <see cref="IngestionInput"/>.</summary>
    /// <param name="input">The ingestion input.</param>
    /// <returns>One of <see cref="OperationIngestFile"/>, <see cref="OperationIngestRefresh"/>, or <see cref="OperationIngestUrl"/>.</returns>
    internal static string ResolveOperationScope(IngestionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input.RefreshExistingSource
            ? OperationIngestRefresh
            : input.SourceType == SourceType.Url
                ? OperationIngestUrl
                : OperationIngestFile;
    }

    /// <summary>Validates an optional caller-supplied idempotency token.</summary>
    /// <param name="idempotencyToken">The optional token value.</param>
    /// <returns>An error message when invalid; otherwise <see langword="null"/>.</returns>
    internal static string? ValidateIdempotencyToken(string? idempotencyToken)
    {
        if (idempotencyToken is null)
        {
            return null;
        }

        if (idempotencyToken.Length > MaxIdempotencyTokenLength)
        {
            return $"IdempotencyToken must not exceed {MaxIdempotencyTokenLength} characters.";
        }

        if (idempotencyToken.Any(char.IsControl))
        {
            return "IdempotencyToken must not contain control characters.";
        }

        return null;
    }

    /// <summary>
    /// Derives the authoritative <c>(MemoryUnitId, OperationId, IdempotencyKey)</c> tuple for V1 ingestion.
    /// When <paramref name="idempotencyToken"/> is non-blank, all three values are derived deterministically
    /// using UTF-8 byte-length-prefixed ordinal encoding over <c>(tenantId, caseId, operationScope, idempotencyToken)</c>.
    /// When absent or blank, fresh identities are issued with a <see langword="null"/> EventStore idempotency key.
    /// </summary>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="caseId">The owning case identifier.</param>
    /// <param name="operationScope">The ingestion operation scope.</param>
    /// <param name="idempotencyToken">The optional caller-supplied retry token.</param>
    /// <param name="ownershipConfiguration">The ownership configuration used to qualify unit identifiers.</param>
    /// <returns>The derived memory unit id, EventStore operation/message id, and optional idempotency key.</returns>
    internal static (string MemoryUnitId, string OperationId, string? IdempotencyKey) Derive(
        string tenantId,
        string caseId,
        string operationScope,
        string? idempotencyToken,
        IngestionWorkflowConfigurationCapture ownershipConfiguration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationScope);
        ArgumentNullException.ThrowIfNull(ownershipConfiguration);

        if (string.IsNullOrWhiteSpace(idempotencyToken))
        {
            string freshUnitId = ownershipConfiguration.NewUnitId();
            string freshOperationId = BaUlid.New(UlidOptions).ToString();
            return (freshUnitId, freshOperationId, null);
        }

        string encodedScope = EncodeLengthPrefixed(tenantId, caseId, operationScope, idempotencyToken);
        byte[] unitDigest = SHA256.HashData(Encoding.UTF8.GetBytes("memories:v1:unit|" + encodedScope));
        byte[] opDigest = SHA256.HashData(Encoding.UTF8.GetBytes("memories:v1:op|" + encodedScope));
        byte[] keyDigest = SHA256.HashData(Encoding.UTF8.GetBytes("memories:v1:key|" + encodedScope));

        string memoryUnitId = ownershipConfiguration.QualifyUnitId(new Guid(unitDigest.AsSpan(0, 16)).ToString());
        string operationId = "ing-" + Convert.ToHexStringLower(opDigest.AsSpan(0, 16));
        string idempotencyKey = "v1ing-" + Convert.ToHexStringLower(keyDigest.AsSpan(0, 16));
        return (memoryUnitId, operationId, idempotencyKey);
    }

    /// <summary>Derives the EventStore command <c>actorId</c> exclusively from the authenticated principal.</summary>
    /// <param name="principal">The authenticated request principal.</param>
    /// <returns>A non-empty actor identifier bound to the authenticated principal.</returns>
    internal static string ResolveActorId(ClaimsPrincipal? principal)
    {
        string? actor = principal?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal?.FindFirstValue("sub")
            ?? principal?.FindFirstValue(ClaimTypes.Name)
            ?? principal?.FindFirstValue("name")
            ?? principal?.FindFirstValue("azp")
            ?? principal?.FindFirstValue("client_id")
            ?? principal?.Identity?.Name;
        return string.IsNullOrWhiteSpace(actor) ? "authenticated-principal" : actor;
    }

    private static string EncodeLengthPrefixed(params ReadOnlySpan<string> segments)
    {
        StringBuilder builder = new();
        for (int i = 0; i < segments.Length; i++)
        {
            if (i > 0)
            {
                _ = builder.Append('|');
            }

            string value = segments[i];
            int utf8ByteCount = Encoding.UTF8.GetByteCount(value);
            _ = builder.Append(utf8ByteCount.ToString(CultureInfo.InvariantCulture));
            _ = builder.Append(':');
            _ = builder.Append(value);
        }

        return builder.ToString();
    }
}
