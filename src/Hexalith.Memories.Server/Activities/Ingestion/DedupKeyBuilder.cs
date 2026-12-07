// <copyright file="DedupKeyBuilder.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Ingestion;

using System.Security.Cryptography;
using System.Text;

using Hexalith.Memories.Server.Ingestion;

/// <summary>Builds deterministic dedup keys for ingestion idempotency.</summary>
internal static class DedupKeyBuilder
{
    private const char ScopedTokenDelimiter = '\u0001';

    /// <summary>Builds a dedup key from tenant, case, and source URI (the natural-key identity).</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="sourceUri">The source URI.</param>
    /// <returns>The source-URI dedup key.</returns>
    internal static string BuildKey(string tenantId, string caseId, string sourceUri)
        => $"dedup:{tenantId}:{caseId}:{ComputeHash(sourceUri)}";

    /// <summary>
    /// Builds the token-keyed dedup key from tenant, case, and an explicit idempotency token for the default
    /// <c>ingest-file</c> operation scope (Story 18.4).
    /// Distinct namespace (<c>:tok:</c>) so the token record <em>augments</em> rather than replaces the
    /// <see cref="BuildKey"/> <c>sourceUri → MemoryUnitId</c> mapping that Stories 18.5/18.6 depend on.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="idempotencyToken">The explicit idempotency token.</param>
    /// <returns>The token-keyed dedup key.</returns>
    internal static string BuildTokenKey(string tenantId, string caseId, string idempotencyToken)
        => BuildTokenKey(tenantId, caseId, IngestionAcceptanceIdentity.OperationIngestFile, idempotencyToken);

    /// <summary>
    /// Builds an operation-scoped token dedup key. Preserves <c>dedup:{tenant}:{case}:tok:{hash}</c> for
    /// <c>ingest-file</c> and isolates non-default operations (<c>ingest-url</c>, <c>ingest-refresh</c>) under
    /// <c>dedup:{tenant}:{case}:tok:{operationScope}:{hash}</c>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="operationScope">The ingestion operation scope.</param>
    /// <param name="idempotencyToken">The explicit idempotency token.</param>
    /// <returns>The operation-scoped token dedup key.</returns>
    internal static string BuildTokenKey(string tenantId, string caseId, string operationScope, string idempotencyToken)
        => string.IsNullOrWhiteSpace(operationScope)
            || string.Equals(operationScope, IngestionAcceptanceIdentity.OperationIngestFile, StringComparison.Ordinal)
            ? $"dedup:{tenantId}:{caseId}:tok:{ComputeHash(idempotencyToken)}"
            : $"dedup:{tenantId}:{caseId}:tok:{operationScope}:{ComputeHash(idempotencyToken)}";

    /// <summary>
    /// Builds the dedup-identity key honoring token precedence for the default <c>ingest-file</c> scope:
    /// the token key when a non-blank <paramref name="idempotencyToken"/> is supplied, otherwise the
    /// <paramref name="sourceUri"/> natural key.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="sourceUri">The source URI.</param>
    /// <param name="idempotencyToken">The optional explicit idempotency token.</param>
    /// <returns>The dedup identity key.</returns>
    internal static string BuildIdentityKey(string tenantId, string caseId, string sourceUri, string? idempotencyToken)
        => BuildIdentityKey(tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, idempotencyToken);

    /// <summary>
    /// Builds the operation-scoped dedup-identity key honoring token precedence.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="sourceUri">The source URI.</param>
    /// <param name="operationScope">The ingestion operation scope.</param>
    /// <param name="idempotencyToken">The optional explicit idempotency token.</param>
    /// <returns>The operation-scoped dedup identity key.</returns>
    internal static string BuildIdentityKey(
        string tenantId,
        string caseId,
        string sourceUri,
        string operationScope,
        string? idempotencyToken)
    {
        if (!string.IsNullOrWhiteSpace(idempotencyToken))
        {
            return BuildTokenKey(tenantId, caseId, operationScope, idempotencyToken);
        }

        return string.IsNullOrWhiteSpace(operationScope)
            || string.Equals(operationScope, IngestionAcceptanceIdentity.OperationIngestFile, StringComparison.Ordinal)
            ? BuildKey(tenantId, caseId, sourceUri)
            : $"dedup:{tenantId}:{caseId}:{operationScope}:{ComputeHash(sourceUri)}";
    }

    /// <summary>
    /// Encodes an operation scope into a workflow-internal <see cref="IdempotencyInput.IdempotencyToken"/> value
    /// without altering the serialized <see cref="IdempotencyInput"/> record shape or breaking replay compatibility.
    /// </summary>
    /// <param name="operationScope">The ingestion operation scope.</param>
    /// <param name="idempotencyToken">The raw caller-supplied token (free of control characters).</param>
    /// <returns>The unchanged token for <c>ingest-file</c> and <c>ingest-refresh</c>, or a control-delimited scoped token.</returns>
    internal static string EncodeScopedToken(string operationScope, string idempotencyToken)
    {
        ArgumentNullException.ThrowIfNull(idempotencyToken);
        if (idempotencyToken.Contains(ScopedTokenDelimiter, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "IdempotencyToken must not contain the internal scoped-token delimiter.",
                nameof(idempotencyToken));
        }

        if (operationScope?.Contains(ScopedTokenDelimiter, StringComparison.Ordinal) == true)
        {
            throw new ArgumentException(
                "OperationScope must not contain the internal scoped-token delimiter.",
                nameof(operationScope));
        }

        if (string.IsNullOrWhiteSpace(operationScope)
            || string.Equals(operationScope, IngestionAcceptanceIdentity.OperationIngestFile, StringComparison.Ordinal)
            || string.Equals(operationScope, IngestionAcceptanceIdentity.OperationIngestRefresh, StringComparison.Ordinal))
        {
            return idempotencyToken;
        }

        return $"{ScopedTokenDelimiter}{operationScope}{ScopedTokenDelimiter}{idempotencyToken}";
    }

    /// <summary>
    /// Decodes a workflow-internal token into its operation scope and raw caller token.
    /// </summary>
    /// <param name="workflowToken">The token passed on <see cref="IdempotencyInput"/>.</param>
    /// <param name="defaultOperationScope">The default scope when no explicit scope envelope is present.</param>
    /// <returns>The resolved operation scope and raw caller token.</returns>
    internal static (string OperationScope, string Token) DecodeScopedToken(string workflowToken, string defaultOperationScope)
    {
        if (workflowToken.Length > 2 && workflowToken[0] == ScopedTokenDelimiter)
        {
            int separatorIndex = workflowToken.IndexOf(ScopedTokenDelimiter, 1);
            if (separatorIndex > 1 && separatorIndex + 1 < workflowToken.Length)
            {
                return (workflowToken[1..separatorIndex], workflowToken[(separatorIndex + 1)..]);
            }
        }

        return (defaultOperationScope, workflowToken);
    }

    /// <summary>Computes the lowercase hexadecimal SHA-256 digest of a UTF-8 string.</summary>
    /// <param name="input">The input string.</param>
    /// <returns>The 64-character lowercase hex SHA-256 hash.</returns>
    internal static string ComputeHash(string input)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
}
