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
            OPTIONAL MATCH (owner)-[:CONTAINS]->(prior)
            OPTIONAL MATCH (prior)-[annotation:ANNOTATES]->()
            OPTIONAL MATCH (other:MemoryUnitProjectionFence {id:$id})
            WHERE other.caseId IS NULL OR other.caseId<>$caseId
            OPTIONAL MATCH (otherNode {id:$id})
            WHERE (otherNode:MemoryUnit OR otherNode:MemoryUnitProjection)
                AND (prior IS NULL OR id(otherNode)<>id(prior))
                AND (otherNode.caseId IS NULL OR otherNode.caseId<>$caseId)
            OPTIONAL MATCH (otherOwner)-[:CONTAINS]->(otherOwned {id:$id})
            WHERE ((otherOwner:Case AND otherOwned:MemoryUnit) OR (otherOwner:CaseProjection AND otherOwned:MemoryUnitProjection))
                AND (prior IS NULL OR id(otherOwned)<>id(prior))
                AND coalesce(otherOwner.id,'')<>$caseId
            WITH t, prior, f, count(owner)+count(annotation) AS ownershipLinks,
                count(other)+count(otherNode)+count(otherOwner) AS conflicts
            WHERE t IS NULL AND conflicts=0
                AND (prior.projectionKey IS NULL OR prior.projectionKey=$projectionKey)
                AND (prior IS NULL OR prior.caseId=$caseId OR
                    (prior.projectionStub=true AND prior.isStub=true AND prior.caseId IS NOT NULL AND coalesce(prior.annotationStub,false)=false AND prior.stubCreatedAt IS NOT NULL
                     AND prior.sourceVersion IS NULL AND prior.content IS NULL AND prior.projectionKey IS NULL
                     AND ownershipLinks=0))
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
                m.ingestedAt=$indexedAt, m.lastUpdated=$indexedAt, m.metadataJson=$metadataJson, m.isStub=false, m.projectionStub=false, m.annotationStub=false
            WITH m, previousIsStub, stubCreatedAt
            OPTIONAL MATCH (old)-[r]->(m)
            WHERE ((r.projectionKey=$projectionKey OR
                    ($initialPair AND r.projectionKey IS NULL AND (r.origin IS NULL OR r.origin=$origin))) AND
                ((type(r)='CAUSED_BY' AND old.id<>$causationId) OR
                 (type(r)='CORRELATED_WITH' AND old.id<>$correlationId)))
                OR (type(r)='CONTAINS' AND (NOT old:{{caseLabel}} OR coalesce(old.id,'')<>$caseId
                    OR (NOT $initialPair AND (coalesce(old.schemaGeneration,0)<>$schemaGeneration
                        OR coalesce(old.embeddingConfigurationEpoch,0)<>$embeddingConfigurationEpoch))))
                OR (type(r) IN ['CAUSED_BY','CORRELATED_WITH','REFERENCES','ANNOTATES'] AND coalesce(old.caseId,'')<>$caseId)
            DELETE r
            WITH DISTINCT m, previousIsStub, stubCreatedAt
            OPTIONAL MATCH (m)-[crossCase]->(neighbor)
            WHERE type(crossCase) IN ['CAUSED_BY','CORRELATED_WITH','REFERENCES','ANNOTATES'] AND coalesce(neighbor.caseId,'')<>$caseId
            DELETE crossCase
            WITH DISTINCT m, previousIsStub, stubCreatedAt
            MERGE (c:{{caseLabel}} {id:$caseId{{pairProperties}}})
            MERGE (c)-[contains:CONTAINS]->(m)
            SET contains.projectionKey=$projectionKey, contains.sourceVersion=$sourceVersion, contains.confidence=$containsConfidence,
                contains.origin=$origin, contains.createdAt=coalesce(contains.createdAt,$projectedAt)
            WITH m, previousIsStub, stubCreatedAt, min(id(contains)) AS retained
            OPTIONAL MATCH ()-[duplicate:CONTAINS]->(m)
            WHERE id(duplicate)<>retained
            DELETE duplicate
            WITH DISTINCT m, previousIsStub, stubCreatedAt
            OPTIONAL MATCH (erasedCause:MemoryUnitTombstone {id:$causationId})
            OPTIONAL MATCH (causeConflict {id:$causationId})
            WHERE (causeConflict:MemoryUnit OR causeConflict:MemoryUnitProjection OR causeConflict:MemoryUnitProjectionFence)
                AND (causeConflict.caseId IS NULL OR causeConflict.caseId<>$caseId)
            OPTIONAL MATCH (causeOwner)-[:CONTAINS]->(causeNode {id:$causationId})
            WHERE ((causeOwner:Case AND causeNode:MemoryUnit) OR (causeOwner:CaseProjection AND causeNode:MemoryUnitProjection))
                AND coalesce(causeOwner.id,'')<>$caseId
            WITH m, previousIsStub, stubCreatedAt, erasedCause, count(causeConflict)+count(causeOwner) AS causeConflicts
            FOREACH (_ IN CASE WHEN $causationId<>'' AND erasedCause IS NULL AND causeConflicts=0 THEN [1] ELSE [] END |
                MERGE (cause:{{memoryLabel}} {id:$causationId{{pairProperties}}})
                ON CREATE SET cause.isStub=true, cause.stubCreatedAt=$projectedAt, cause.caseId=$caseId, cause.projectionStub=true
                MERGE (cause)-[causedBy:CAUSED_BY]->(m)
                SET causedBy.projectionKey=$projectionKey, causedBy.sourceVersion=$sourceVersion, causedBy.confidence=$causedByConfidence,
                    causedBy.origin=$origin, causedBy.createdAt=coalesce(causedBy.createdAt,$projectedAt))
            WITH m, previousIsStub, stubCreatedAt
            OPTIONAL MATCH (erasedCorrelation:MemoryUnitTombstone {id:$correlationId})
            OPTIONAL MATCH (rootConflict {id:$correlationId})
            WHERE (rootConflict:MemoryUnit OR rootConflict:MemoryUnitProjection OR rootConflict:MemoryUnitProjectionFence)
                AND (rootConflict.caseId IS NULL OR rootConflict.caseId<>$caseId)
            OPTIONAL MATCH (rootOwner)-[:CONTAINS]->(rootNode {id:$correlationId})
            WHERE ((rootOwner:Case AND rootNode:MemoryUnit) OR (rootOwner:CaseProjection AND rootNode:MemoryUnitProjection))
                AND coalesce(rootOwner.id,'')<>$caseId
            WITH m, previousIsStub, stubCreatedAt, erasedCorrelation, count(rootConflict)+count(rootOwner) AS rootConflicts
            FOREACH (_ IN CASE WHEN $correlationId<>'' AND erasedCorrelation IS NULL AND rootConflicts=0 THEN [1] ELSE [] END |
                MERGE (root:{{memoryLabel}} {id:$correlationId{{pairProperties}}})
                ON CREATE SET root.isStub=true, root.stubCreatedAt=$projectedAt, root.caseId=$caseId, root.projectionStub=true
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
            OPTIONAL MATCH (owner)-[:CONTAINS]->(m)
            WITH t, m, count(owner) AS owners,
                sum(CASE WHEN owner:{{(revision.IsInitialPair ? "Case" : "CaseProjection")}} AND owner.id=$caseId
                    AND ($initial OR (owner.schemaGeneration=$schema AND owner.embeddingConfigurationEpoch=$epoch))
                    THEN 1 ELSE 0 END) AS scoped
            MATCH (f:MemoryUnitProjectionFence {documentKey:$key,caseId:$caseId})
            WHERE t IS NULL AND (m.caseId IS NULL OR m.caseId=$caseId)
                AND (m.projectionKey IS NULL OR m.projectionKey=$key)
                AND (f.sourceVersion>$version OR m.sourceVersion>$version
                    OR (m.sourceVersion=$version AND m.caseId=$caseId AND m.projectionKey=$key AND owners=1 AND scoped=1))
            RETURN f.id
            """;
        return (query, new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["key"] = GetProjectionKey(input.TenantId, input.CaseId, input.MemoryUnitId, revision),
            ["initial"] = revision.IsInitialPair,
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
            WHERE m.sourceVersion IS NULL AND m.projectionKey IS NULL AND m.caseId IN [$priorCaseId,$correctedCaseId]
            OPTIONAL MATCH (f:MemoryUnitProjectionFence {id:$memoryUnitId})
            OPTIONAL MATCH (sib:MemoryUnitProjection {id:$memoryUnitId})
            WHERE coalesce(sib.caseId,'')<>$correctedCaseId
            OPTIONAL MATCH (sibOwner:CaseProjection)-[:CONTAINS]->(:MemoryUnitProjection {id:$memoryUnitId})
            WHERE coalesce(sibOwner.id,'')<>$correctedCaseId
            OPTIONAL MATCH (t:MemoryUnitTombstone {id:$memoryUnitId})
            WITH m, next, count(f)+count(sib)+count(sibOwner) AS fences, t WHERE fences=0 AND t IS NULL
            MATCH (owner:Case)-[link:CONTAINS]->(m)
            WITH m, next, collect(owner.id) AS owners, count(link.projectionKey) AS protectedLinks
            WHERE size(owners)=1 AND owners[0]=m.caseId AND protectedLinks=0
            OPTIONAL MATCH (m)-[reference]-(peer:MemoryUnit)
            WHERE type(reference) IN ['CAUSED_BY','CORRELATED_WITH','ANNOTATES','REFERENCES'] AND coalesce(peer.caseId,'')<>$correctedCaseId
            WITH m, next, count(reference) AS conflicts WHERE conflicts=0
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

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCheckUnitErasure(string caseId, string memoryUnitId, bool installFence, bool unscheduled = false, bool requireStub = false)
        => UnitErasure(caseId, memoryUnitId, unscheduled, requireStub, installFence
            ? """
              MERGE (tombstone:MemoryUnitTombstone {id:$id})
              SET tombstone.caseId=$caseId, tombstone.stubOnly=stubOnly
              """
            : string.Empty);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildEraseUnitProjections(string caseId, string memoryUnitId, bool unscheduled = false, bool requireStub = false)
        => UnitErasure(caseId, memoryUnitId, unscheduled, requireStub, """
            WITH nodes, stubOnly, t WHERE t.caseId=$caseId AND t.stubOnly=stubOnly
            FOREACH (node IN nodes | DETACH DELETE node)
            """);

    private static (string Query, IDictionary<string, object> Parameters) UnitErasure(string caseId, string unit, bool unscheduled, bool requireStub, string mutation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        // Repeat the complete owner test in the native write command. Only stubs
        // created as projection endpoints can attest to graph-only provenance.
        // Keep that fact on the tombstone so a lost delete reply can be retried.
        const string check = """
            OPTIONAL MATCH (t:MemoryUnitTombstone {id:$id})
            OPTIONAL MATCH (m {id:$id})
            WHERE m:MemoryUnit OR m:MemoryUnitProjection OR m:MemoryUnitProjectionFence
            OPTIONAL MATCH (c)-[:CONTAINS]->(m)
            WITH t, collect(DISTINCT m) AS nodes,
                sum(CASE WHEN (m.caseId IS NOT NULL AND m.caseId<>$caseId)
                    OR (c IS NOT NULL AND coalesce(c.id,'')<>$caseId)
                    OR (m IS NOT NULL AND m.caseId IS NULL AND c IS NULL)
                    THEN 1 ELSE 0 END) AS conflicts,
                sum(CASE WHEN m IS NULL OR ((m.projectionStub=true OR m.annotationStub=true) AND m.isStub=true AND m.caseId=$caseId
                    AND m.sourceVersion IS NULL AND m.content IS NULL AND m.projectionKey IS NULL
                    AND m.contentHash IS NULL AND m.sourceUri IS NULL AND m.indexedAt IS NULL AND m.metadataJson IS NULL
                    AND m.stubCreatedAt IS NOT NULL AND c IS NULL AND NOT m:MemoryUnitProjectionFence)
                    THEN 0 ELSE 1 END) AS materialized
            WITH t, nodes, conflicts, materialized, materialized=0 AND (size(nodes)>0 OR coalesce(t.stubOnly,false)) AS stubOnly
            WHERE conflicts=0 AND (t.caseId IS NULL OR t.caseId=$caseId)
                AND (NOT $unscheduled OR materialized=0)
                AND (NOT $requireStub OR (stubOnly AND (t IS NULL OR (t.caseId=$caseId AND t.stubOnly=true))))
            """;
        return (check + "\n" + mutation + "\nRETURN CASE WHEN stubOnly THEN 'stub' ELSE 'unit' END AS scope",
            new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = unit, ["caseId"] = caseId, ["unscheduled"] = unscheduled, ["requireStub"] = requireStub });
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
