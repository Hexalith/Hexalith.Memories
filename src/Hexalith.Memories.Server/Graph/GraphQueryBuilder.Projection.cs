// <copyright file="GraphQueryBuilder.Projection.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Graph;

using Hexalith.Memories.EventStore.Keys;

public sealed partial class GraphQueryBuilder
{
    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildWriteProjection(
        IndexInput input, string content, string metadataJson, DateTimeOffset projectedAt)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.ContentHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.SourceUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.EmbeddingProvider);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.EmbeddingModel);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.IngestedBy);
        ArgumentException.ThrowIfNullOrWhiteSpace(metadataJson);
        ProjectionRevision revision = input.Revision
            ?? throw new ArgumentException("A committed projection revision is required.", nameof(input));
        string projectionKey = GetProjectionKey(input.TenantId, input.CaseId, input.MemoryUnitId, revision);
        string memoryLabel = revision.IsInitialPair ? "MemoryUnit" : "MemoryUnitProjection";
        string caseLabel = revision.IsInitialPair ? "Case" : "CaseProjection";
        string pairProperties = revision.IsInitialPair
            ? string.Empty
            : ", schemaGeneration:$schemaGeneration, embeddingConfigurationEpoch:$embeddingConfigurationEpoch";

        // The native write command serializes the fence and the mutation, including
        // relationship changes. A separate fence preserves ordering after compensation.
        string query = $$"""
            OPTIONAL MATCH (t:MemoryUnitTombstone {id:$id})
            OPTIONAL MATCH (prior:{{memoryLabel}} {id:$id{{pairProperties}}})
            OPTIONAL MATCH (f:MemoryUnitProjectionFence {documentKey:$projectionKey})
            WITH t, prior, f
            WHERE t IS NULL
                AND (prior.projectionKey IS NULL OR prior.projectionKey=$projectionKey)
                AND (prior.caseId IS NULL OR prior.caseId=$caseId)
                AND (f.caseId IS NULL OR f.caseId=$caseId)
                AND (prior.sourceVersion IS NULL OR prior.sourceVersion < $sourceVersion)
                AND (f.sourceVersion IS NULL OR f.sourceVersion <= $sourceVersion)
            WITH coalesce(prior.isStub,false) AS previousIsStub, prior.stubCreatedAt AS stubCreatedAt
            MERGE (fence:MemoryUnitProjectionFence {documentKey:$projectionKey})
            SET fence.id=$id, fence.caseId=$caseId, fence.initialPair=$initialPair, fence.sourceVersion=$sourceVersion
            MERGE (m:{{memoryLabel}} {id:$id{{pairProperties}}})
            SET m.projectionKey=$projectionKey, m.sourceVersion=$sourceVersion,
                m.schemaGeneration=$schemaGeneration, m.embeddingConfigurationEpoch=$embeddingConfigurationEpoch,
                m.caseId=$caseId, m.content=$content, m.contentHash=$contentHash, m.sourceUri=$sourceUri,
                m.sourceType=$sourceType, m.embeddingProvider=$provider, m.embeddingModel=$model,
                m.embeddingDimensions=$dims, m.indexedAt=$indexedAt, m.ingestedBy=$ingestedBy,
                m.ingestedAt=$indexedAt, m.lastUpdated=$indexedAt, m.metadataJson=$metadataJson, m.isStub=false
            WITH m, previousIsStub, stubCreatedAt
            OPTIONAL MATCH (old)-[r]->(m)
            WHERE ((r.projectionKey=$projectionKey OR
                    ($initialPair AND r.projectionKey IS NULL AND (r.origin IS NULL OR r.origin=$origin))) AND
                ((type(r)='CONTAINS' AND old.id<>$caseId) OR
                 (type(r)='CAUSED_BY' AND old.id<>$causationId) OR
                 (type(r)='CORRELATED_WITH' AND old.id<>$correlationId)))
                OR (type(r) IN ['CAUSED_BY','CORRELATED_WITH'] AND old.caseId IS NOT NULL AND old.caseId<>$caseId)
            DELETE r
            WITH DISTINCT m, previousIsStub, stubCreatedAt
            OPTIONAL MATCH (m)-[crossCase]->(neighbor)
            WHERE type(crossCase) IN ['CAUSED_BY','CORRELATED_WITH'] AND neighbor.caseId IS NOT NULL AND neighbor.caseId<>$caseId
            DELETE crossCase
            WITH DISTINCT m, previousIsStub, stubCreatedAt
            MERGE (c:{{caseLabel}} {id:$caseId{{pairProperties}}})
            MERGE (c)-[contains:CONTAINS]->(m)
            SET contains.projectionKey=$projectionKey, contains.sourceVersion=$sourceVersion, contains.confidence=$containsConfidence,
                contains.origin=$origin, contains.createdAt=coalesce(contains.createdAt,$projectedAt)
            WITH m, previousIsStub, stubCreatedAt
            OPTIONAL MATCH (erasedCause:MemoryUnitTombstone {id:$causationId})
            OPTIONAL MATCH (erasedCorrelation:MemoryUnitTombstone {id:$correlationId})
            OPTIONAL MATCH (priorCause:{{memoryLabel}} {id:$causationId{{pairProperties}}})
            OPTIONAL MATCH (priorRoot:{{memoryLabel}} {id:$correlationId{{pairProperties}}})
            FOREACH (_ IN CASE WHEN $causationId<>'' AND erasedCause IS NULL
                    AND (priorCause.caseId IS NULL OR priorCause.caseId=$caseId) THEN [1] ELSE [] END |
                MERGE (cause:{{memoryLabel}} {id:$causationId{{pairProperties}}})
                ON CREATE SET cause.isStub=true, cause.stubCreatedAt=$projectedAt, cause.caseId=$caseId
                MERGE (cause)-[causedBy:CAUSED_BY]->(m)
                SET causedBy.projectionKey=$projectionKey, causedBy.sourceVersion=$sourceVersion, causedBy.confidence=$causedByConfidence,
                    causedBy.origin=$origin, causedBy.createdAt=coalesce(causedBy.createdAt,$projectedAt))
            FOREACH (_ IN CASE WHEN $correlationId<>'' AND erasedCorrelation IS NULL
                    AND (priorRoot.caseId IS NULL OR priorRoot.caseId=$caseId) THEN [1] ELSE [] END |
                MERGE (root:{{memoryLabel}} {id:$correlationId{{pairProperties}}})
                ON CREATE SET root.isStub=true, root.stubCreatedAt=$projectedAt, root.caseId=$caseId
                MERGE (root)-[correlatedWith:CORRELATED_WITH]->(m)
                SET correlatedWith.projectionKey=$projectionKey, correlatedWith.sourceVersion=$sourceVersion, correlatedWith.confidence=$correlatedWithConfidence,
                    correlatedWith.origin=$origin, correlatedWith.createdAt=coalesce(correlatedWith.createdAt,$projectedAt))
            RETURN previousIsStub, stubCreatedAt
            """;

        return (query, new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = input.MemoryUnitId,
            ["caseId"] = input.CaseId,
            ["projectionKey"] = projectionKey,
            ["sourceVersion"] = revision.SourceVersion,
            ["schemaGeneration"] = revision.SchemaGeneration,
            ["embeddingConfigurationEpoch"] = revision.EmbeddingConfigurationEpoch,
            ["initialPair"] = revision.IsInitialPair,
            ["content"] = content,
            ["contentHash"] = input.ContentHash,
            ["sourceUri"] = input.SourceUri,
            ["sourceType"] = ToCamelCase(input.SourceType),
            ["provider"] = input.EmbeddingProvider,
            ["model"] = input.EmbeddingModel,
            ["dims"] = input.EmbeddingDimensions,
            ["indexedAt"] = input.IngestedAt.ToString("o"),
            ["ingestedBy"] = input.IngestedBy,
            ["metadataJson"] = metadataJson,
            ["causationId"] = RelatedId(input.CausationId, input.MemoryUnitId),
            ["correlationId"] = RelatedId(input.CorrelationId, input.MemoryUnitId),
            ["origin"] = ToCamelCase(EdgeOrigin.Explicit),
            ["projectedAt"] = projectedAt.ToString("o"),
            ["containsConfidence"] = EdgeTypeDefaults.Contains,
            ["causedByConfidence"] = EdgeTypeDefaults.CausedBy,
            ["correlatedWithConfidence"] = EdgeTypeDefaults.CorrelatedWith,
        });
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCheckSupersededProjection(IndexInput input)
    {
        ProjectionRevision revision = input.Revision ?? throw new ArgumentException("Missing revision.", nameof(input));
        string label = revision.IsInitialPair ? "MemoryUnit" : "MemoryUnitProjection";
        string pair = revision.IsInitialPair ? string.Empty : ", schemaGeneration:$schema, embeddingConfigurationEpoch:$epoch";
        string query = $$"""
            OPTIONAL MATCH (t:MemoryUnitTombstone {id:$id})
            OPTIONAL MATCH (m:{{label}} {id:$id{{pair}}})
            WITH t, m
            MATCH (f:MemoryUnitProjectionFence {documentKey:$key,caseId:$caseId})
            WHERE t IS NULL AND (m.caseId IS NULL OR m.caseId=$caseId)
                AND (m.projectionKey IS NULL OR m.projectionKey=$key)
                AND (f.sourceVersion>$version OR m.sourceVersion>=$version)
            RETURN f.id
            """;
        return (query, new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["key"] = GetProjectionKey(input.TenantId, input.CaseId, input.MemoryUnitId, revision),
            ["id"] = input.MemoryUnitId, ["caseId"] = input.CaseId, ["version"] = revision.SourceVersion,
            ["schema"] = revision.SchemaGeneration, ["epoch"] = revision.EmbeddingConfigurationEpoch,
        });
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCompensateProjection(
        string tenantId, string caseId, string memoryUnitId, ProjectionRevision revision)
    {
        string projectionKey = GetProjectionKey(tenantId, caseId, memoryUnitId, revision);
        string memoryLabel = revision.IsInitialPair ? "MemoryUnit" : "MemoryUnitProjection";
        string query = $$"""
            MATCH (m:{{memoryLabel}} {projectionKey:$projectionKey})
            WHERE m.sourceVersion=$sourceVersion
            OPTIONAL MATCH (m)-[owned {projectionKey:$projectionKey}]-()
            DELETE owned
            WITH DISTINCT m
            OPTIONAL MATCH (m)-[remaining]-()
            WITH m, count(remaining) AS degree
            FOREACH (_ IN CASE WHEN degree=0 THEN [1] ELSE [] END | DELETE m)
            FOREACH (_ IN CASE WHEN degree>0 THEN [1] ELSE [] END |
                SET m={id:m.id, caseId:m.caseId, schemaGeneration:m.schemaGeneration,
                    embeddingConfigurationEpoch:m.embeddingConfigurationEpoch, stubCreatedAt:m.stubCreatedAt, isStub:true})
            """;
        return (query, new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["projectionKey"] = projectionKey,
            ["sourceVersion"] = revision.SourceVersion,
        });
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildMoveUnversionedMemoryUnitCase(
        string memoryUnitId, string priorCaseId, string correctedCaseId)
    {
        const string query = """
            MATCH (m:MemoryUnit {id:$memoryUnitId}), (next:Case {id:$correctedCaseId})
            WHERE m.sourceVersion IS NULL AND m.caseId IN [$priorCaseId,$correctedCaseId]
            OPTIONAL MATCH (f:MemoryUnitProjectionFence {id:$memoryUnitId, initialPair:true})
            WITH m, next, f WHERE f IS NULL
            MATCH (owner:Case)-[link:CONTAINS]->(m)
            WITH m, next, collect(owner.id) AS owners, count(link.projectionKey) AS protectedLinks
            WHERE size(owners)=1 AND owners[0]=m.caseId AND protectedLinks=0
            OPTIONAL MATCH (:Case {id:$priorCaseId})-[old:CONTAINS]->(m)
            DELETE old
            SET m.caseId=$correctedCaseId
            MERGE (next)-[:CONTAINS]->(m)
            RETURN m.id
            """;
        return (query, new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["memoryUnitId"] = memoryUnitId,
            ["priorCaseId"] = priorCaseId,
            ["correctedCaseId"] = correctedCaseId,
        });
    }

    private static string GetProjectionKey(string tenantId, string caseId, string memoryUnitId, ProjectionRevision revision)
    {
        ArgumentNullException.ThrowIfNull(revision);
        if (!revision.IsValid)
        {
            throw new ArgumentException("The graph projection revision is invalid.", nameof(revision));
        }

        return ProjectionDocumentKey.ForGraph(tenantId, caseId, memoryUnitId, revision.SchemaGeneration, revision.EmbeddingConfigurationEpoch)
            ?? throw new ArgumentException("The graph projection identity is invalid.", nameof(memoryUnitId));
    }

    private static string RelatedId(string? relatedId, string memoryUnitId)
        => string.IsNullOrWhiteSpace(relatedId) || string.Equals(relatedId, memoryUnitId, StringComparison.Ordinal)
            ? string.Empty
            : relatedId;
}
