// <copyright file="RedisSyntacticEnrichmentAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.Redis;

using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Search;

using Microsoft.Extensions.DependencyInjection;

using StackExchange.Redis;

/// <summary>Redis-backed implementation of <see cref="ISyntacticEnrichmentAdapter"/> using pipelined <c>HMGET</c> batches.</summary>
internal sealed class RedisSyntacticEnrichmentAdapter(
    [FromKeyedServices("redis")] IConnectionMultiplexer redis) : ISyntacticEnrichmentAdapter
{
    private static readonly RedisValue[] _enrichmentFields = ["content", "sourceUri", "sourceType", "caseId"];
    private static readonly RedisValue[] _enrichmentFieldsWithMetadata = ["content", "sourceUri", "sourceType", "caseId", "metadataText"];

    /// <inheritdoc />
    public async Task<IReadOnlyList<SyntacticEnrichmentRecord?>> GetEnrichmentRecordsAsync(
        string tenantId,
        IReadOnlyList<string> memoryUnitIds,
        bool includeMetadataText,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(memoryUnitIds);
        cancellationToken.ThrowIfCancellationRequested();

        if (memoryUnitIds.Count == 0)
        {
            return [];
        }

        IDatabase db = redis.GetDatabase();
        RedisValue[] requestedFields = includeMetadataText
            ? _enrichmentFieldsWithMetadata
            : _enrichmentFields;

        IBatch batch = db.CreateBatch();
        Task<RedisValue[]>[] tasks = new Task<RedisValue[]>[memoryUnitIds.Count];
        for (int i = 0; i < memoryUnitIds.Count; i++)
        {
            tasks[i] = batch.HashGetAsync(
                IndexSchemaDefinitions.BuildSyntacticKey(tenantId, memoryUnitIds[i]),
                requestedFields);
        }

        batch.Execute();
        RedisValue[][] hashResults = await Task.WhenAll(tasks).ConfigureAwait(false);

        SyntacticEnrichmentRecord?[] records = new SyntacticEnrichmentRecord?[memoryUnitIds.Count];
        for (int i = 0; i < memoryUnitIds.Count; i++)
        {
            RedisValue[] fields = hashResults[i];
            if (!HasRequiredEnrichmentFields(fields))
            {
                records[i] = null;
                continue;
            }

            string content = (string)fields[0]!;
            string sourceUri = (string)fields[1]!;
            string sourceType = (string)fields[2]!;
            string? caseId = fields.Length > 3 && fields[3].HasValue ? (string)fields[3]! : null;
            string? metadataText = fields.Length > 4 && fields[4].HasValue ? (string)fields[4]! : null;
            records[i] = new SyntacticEnrichmentRecord(content, sourceUri, sourceType, caseId, metadataText);
        }

        return records;
    }

    /// <summary>Checks whether the raw Redis hash result contains all required enrichment fields.</summary>
    /// <param name="fields">The Redis hash values returned for content, sourceUri, and sourceType.</param>
    /// <returns><see langword="true"/> when all required fields are present and non-empty; otherwise <see langword="false"/>.</returns>
    internal static bool HasRequiredEnrichmentFields(IReadOnlyList<RedisValue> fields)
        => fields.Count >= 3
        && !fields[0].IsNullOrEmpty
        && !fields[1].IsNullOrEmpty
        && !fields[2].IsNullOrEmpty;
}
