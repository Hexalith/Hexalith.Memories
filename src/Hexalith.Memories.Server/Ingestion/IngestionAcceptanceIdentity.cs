// <copyright file="IngestionAcceptanceIdentity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using BaUlid = ByteAether.Ulid.Ulid;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Identifiers;

/// <summary>
/// Derives deterministic, ordinal-scoped EventStore and workflow identities for V1 ingestion acceptance
/// without case folding, Unicode normalization, or an auxiliary mutable store.
/// </summary>
internal static partial class IngestionAcceptanceIdentity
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
    /// <returns>The derived memory unit id, EventStore operation/message id, and optional idempotency key.</returns>
    internal static (string MemoryUnitId, string OperationId, string? IdempotencyKey) Derive(
        string tenantId,
        string caseId,
        string operationScope,
        string? idempotencyToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationScope);

        if (string.IsNullOrWhiteSpace(idempotencyToken))
        {
            string freshUnitId = CaseAndMemoryUnitIdIssuer.Issue();
            string freshOperationId = BaUlid.New(UlidOptions).ToString();
            return (freshUnitId, freshOperationId, null);
        }

        string encodedScope = EncodeLengthPrefixed(tenantId, caseId, operationScope, idempotencyToken);
        string memoryUnitId = CaseAndMemoryUnitIdIssuer.Derive("memories:v1:unit|" + encodedScope);
        byte[] opDigest = SHA256.HashData(Encoding.UTF8.GetBytes("memories:v1:op|" + encodedScope));
        byte[] keyDigest = SHA256.HashData(Encoding.UTF8.GetBytes("memories:v1:key|" + encodedScope));

        string operationId = "ing-" + Convert.ToHexStringLower(opDigest.AsSpan(0, 16));
        string idempotencyKey = "v1ing-" + Convert.ToHexStringLower(keyDigest.AsSpan(0, 16));
        return (memoryUnitId, operationId, idempotencyKey);
    }

    /// <summary>Maximum allowed length for EventStore <c>BoundWorkloadCommandProof.Scope</c> principal identifiers.</summary>
    private const int MaxActorIdLength = 200;
    private const string UnresolvedActorId = "authenticated-principal";

    private static readonly char[] DangerousActorChars = ['<', '>', '&', '\'', '"'];

    /// <summary>Derives the EventStore command <c>actorId</c> exclusively from the authenticated principal.</summary>
    /// <param name="principal">The authenticated request principal.</param>
    /// <returns>A non-empty actor identifier bound to the authenticated principal and safe for EventStore command validation.</returns>
    internal static string ResolveActorId(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return UnresolvedActorId;
        }

        string? actor = FindFirstNonWhitespaceClaim(principal, ClaimTypes.NameIdentifier)
            ?? FindFirstNonWhitespaceClaim(principal, "sub")
            ?? FindFirstNonWhitespaceClaim(principal, "preferred_username")
            ?? FindFirstNonWhitespaceClaim(principal, ClaimTypes.Name)
            ?? FindFirstNonWhitespaceClaim(principal, "name")
            ?? FindFirstNonWhitespaceClaim(principal, "azp")
            ?? FindFirstNonWhitespaceClaim(principal, "client_id")
            ?? (!string.IsNullOrWhiteSpace(principal.Identity.Name) ? principal.Identity.Name : null);

        if (string.IsNullOrWhiteSpace(actor))
        {
            return UnresolvedActorId;
        }

        if (actor.Length > MaxActorIdLength
            || actor.AsSpan().IndexOfAny(DangerousActorChars) >= 0
            || actor.Any(char.IsControl)
            || ActorInjectionPattern().IsMatch(actor))
        {
            return "principal-sha256-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(actor)));
        }

        return actor;
    }

    /// <summary>Resolves an authenticated subject eligible to resume an exact EventStore acceptance.</summary>
    internal static string? ResolveResumeActorId(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true
            || FindFirstNonWhitespaceClaim(principal, "sub") is not { } subject)
        {
            return null;
        }

        string? mappedSubject = FindFirstNonWhitespaceClaim(principal, ClaimTypes.NameIdentifier);
        if (mappedSubject is not null && mappedSubject != subject)
        {
            return null;
        }

        string actorId = ResolveActorId(principal);
        return actorId == UnresolvedActorId ? null : actorId;
    }

    /// <summary>
    /// Computes a deterministic, content-free canonical ordinal SHA-256 hex digest of ingestion metadata,
    /// or <see langword="null"/> when <paramref name="metadata"/> is null or empty.
    /// </summary>
    /// <param name="metadata">Optional ingestion metadata dictionary.</param>
    /// <returns>The 64-character lowercase SHA-256 hex digest, or <see langword="null"/> when empty.</returns>
    internal static string? ComputeMetadataSha256(IReadOnlyDictionary<string, MetadataField>? metadata)
    {
        if (metadata is null || metadata.Count == 0)
        {
            return null;
        }

        StringBuilder canonical = new("memories:v1:meta|");
        bool first = true;
        foreach (KeyValuePair<string, MetadataField> entry in metadata.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            if (!first)
            {
                _ = canonical.Append(';');
            }

            first = false;
            MetadataField? field = entry.Value;
            string fieldValue = field?.Value ?? string.Empty;
            string confidence = (field?.Confidence ?? 0f).ToString("R", CultureInfo.InvariantCulture);
            string origin = ((int)(field?.Origin ?? default)).ToString(CultureInfo.InvariantCulture);
            _ = canonical.Append(EncodeLengthPrefixed(entry.Key, fieldValue, confidence, origin));
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }

    /// <summary>Encodes ordered segments with explicit UTF-8 byte-length prefixes to prevent boundary collisions.</summary>
    /// <param name="segments">The ordered segments to encode.</param>
    /// <returns>The unambiguous length-prefixed encoding.</returns>
    internal static string EncodeLengthPrefixed(params ReadOnlySpan<string> segments)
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

    private static string? FindFirstNonWhitespaceClaim(ClaimsPrincipal principal, string claimType)
    {
        foreach (Claim claim in principal.Claims)
        {
            if (string.Equals(claim.Type, claimType, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(claim.Value))
            {
                return claim.Value;
            }
        }

        return null;
    }

    [GeneratedRegex(@"(?i)(javascript\s*:|on\w+\s*=|<\s*script)", RegexOptions.CultureInvariant)]
    private static partial Regex ActorInjectionPattern();
}
