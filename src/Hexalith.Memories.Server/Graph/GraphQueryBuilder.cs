namespace Hexalith.Memories.Server.Graph;

using Hexalith.Memories.Contracts.V1;

/// <summary>
/// Generates parameterized Cypher queries for all FalkorDB operations.
/// Stateless and thread-safe — registered as singleton.
/// </summary>
/// <remarks>
/// This is a safety interface implementation (Decision D9) that structurally prevents
/// Cypher injection. All values are passed via $parameter placeholders — no raw values
/// appear in query strings.
/// <para>
/// Known FalkorDB limitation: relationship types cannot be parameterized in Cypher.
/// Edge type labels are derived from the <see cref="EdgeType"/> enum via a closed switch
/// expression and validated before interpolation.
/// </para>
/// </remarks>
public sealed partial class GraphQueryBuilder : IGraphQueryBuilder
{
    /// <summary>Recognizes both a changed MERGE and a confirmed identical retry under the same guard.</summary>
    internal static bool WasMergeApplied(NFalkorDB.ResultSet? result)
        // FalkorDB can report zero changed properties on retry. Only the guarded command
        // itself can confirm that it reached the write, without racing a later projection.
        => result is { Count: 1 } && result.Single().GetValue<long>("applied") == 1;

    /// <summary>
    /// Test-only overload used by integration tests that do not distinguish between provider and model.
    /// Passes <paramref name="embeddingIdentifier"/> as both <c>embeddingProvider</c> and <c>embeddingModel</c>.
    /// Production call sites MUST use the 12-argument overload with distinct provider/model values.
    /// </summary>
    public (string Query, IDictionary<string, object> Parameters) BuildMergeMemoryUnitNode(
        string memoryUnitId,
        string caseId,
        string content,
        string contentHash,
        string sourceUri,
        SourceType sourceType,
        string embeddingIdentifier,
        int embeddingDimensions,
        string ingestedBy,
        DateTimeOffset ingestedAt,
        string metadataJson)
        => BuildMergeMemoryUnitNode(
            memoryUnitId,
            caseId,
            content,
            contentHash,
            sourceUri,
            sourceType,
            embeddingIdentifier,
            embeddingIdentifier,
            embeddingDimensions,
            ingestedBy,
            ingestedAt,
            metadataJson);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildMergeMemoryUnitNode(
        string memoryUnitId,
        string caseId,
        string content,
        string contentHash,
        string sourceUri,
        SourceType sourceType,
        string embeddingProvider,
        string embeddingModel,
        int embeddingDimensions,
        string ingestedBy,
        DateTimeOffset ingestedAt,
        string metadataJson)
        => BuildRestoreMemoryUnitNode(
            memoryUnitId,
            caseId,
            content,
            contentHash,
            sourceUri,
            sourceType,
            embeddingProvider,
            embeddingModel,
            embeddingDimensions,
            ingestedBy,
            ingestedAt,
            ingestedAt,
            metadataJson);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildRestoreMemoryUnitNode(
        string memoryUnitId,
        string caseId,
        string content,
        string contentHash,
        string sourceUri,
        SourceType sourceType,
        string embeddingProvider,
        string embeddingModel,
        int embeddingDimensions,
        string ingestedBy,
        DateTimeOffset ingestedAt,
        DateTimeOffset lastUpdated,
        string metadataJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(embeddingProvider);
        ArgumentException.ThrowIfNullOrWhiteSpace(embeddingModel);
        ArgumentException.ThrowIfNullOrWhiteSpace(ingestedBy);
        ArgumentException.ThrowIfNullOrWhiteSpace(metadataJson);

        // Story 9.2 Task 7.2 — promote any stub to a fully-resolved node. The MERGE captures
        // previousIsStub so IndexGraphActivity can emit 9154 when a stub transitions to real, and
        // isStub is cleared. stubCreatedAt is NOT reset (post-mortem-friendly; operators compute
        // retroactive resolution latency = resolvedAt - stubCreatedAt).
        const string query = """
            OPTIONAL MATCH (t:MemoryUnitTombstone {id:$id})
            OPTIONAL MATCH (prior:MemoryUnit {id:$id})
            OPTIONAL MATCH (f:MemoryUnitProjectionFence {id:$id})
            WHERE f.initialPair=true OR f.caseId IS NULL OR f.caseId<>$caseId
            OPTIONAL MATCH (sib:MemoryUnitProjection {id:$id})
            WHERE coalesce(sib.caseId,'')<>$caseId
            OPTIONAL MATCH (sibOwner:CaseProjection)-[:CONTAINS]->(:MemoryUnitProjection {id:$id})
            WHERE coalesce(sibOwner.id,'')<>$caseId
            OPTIONAL MATCH (owner:Case)-[:CONTAINS]->(prior)
            WHERE coalesce(owner.id,'')<>$caseId
            OPTIONAL MATCH (prior)-[r]-(peer:MemoryUnit)
            WHERE type(r) IN ['CAUSED_BY','CORRELATED_WITH','ANNOTATES','REFERENCES'] AND coalesce(peer.caseId,'')<>$caseId
            WITH t, prior, count(f) AS fences, count(owner)+count(r)+count(sib)+count(sibOwner) AS conflicts, coalesce(prior.isStub, false) AS previousIsStub, prior.stubCreatedAt AS stubCreatedAt
            WITH previousIsStub, stubCreatedAt, CASE WHEN t IS NULL AND fences=0 AND conflicts=0 AND prior.sourceVersion IS NULL
                    AND prior.projectionKey IS NULL AND (prior.caseId IS NULL OR prior.caseId=$caseId) THEN [1] ELSE [] END AS writes
            FOREACH (_ IN writes |
                MERGE (m:MemoryUnit {id: $id})
                SET m.caseId = $caseId, m.content = $content, m.contentHash = $contentHash, m.sourceUri = $sourceUri,
                    m.sourceType = $sourceType, m.embeddingProvider = $provider, m.embeddingModel = $model,
                    m.embeddingDimensions = $dims, m.indexedAt = $indexedAt, m.ingestedBy = $ingestedBy,
                    m.ingestedAt = $ingestedAt, m.lastUpdated = $lastUpdated, m.metadataJson = $metadataJson,
                    m.isStub = false, m.projectionStub = false, m.annotationStub = false)
            RETURN previousIsStub, stubCreatedAt, size(writes) AS applied
            """;

        Dictionary<string, object> parameters = new()
        {
            ["id"] = memoryUnitId,
            ["caseId"] = caseId,
            ["content"] = content,
            ["contentHash"] = contentHash,
            ["sourceUri"] = sourceUri,
            ["sourceType"] = ToCamelCase(sourceType),
            ["provider"] = embeddingProvider,
            ["model"] = embeddingModel,
            ["dims"] = embeddingDimensions,
            ["indexedAt"] = ingestedAt.ToString("o"),
            ["ingestedBy"] = ingestedBy,
            ["ingestedAt"] = ingestedAt.ToString("o"),
            ["lastUpdated"] = lastUpdated.ToString("o"),
            ["metadataJson"] = metadataJson,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildMergeCaseNode(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        const string query = "MERGE (c:Case {id: $caseId})";

        Dictionary<string, object> parameters = new()
        {
            ["caseId"] = caseId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildMergeCaseNode(
        string caseId, string name, string tenantId, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        const string query = "MERGE (c:Case {id: $caseId}) SET c.name = $name, c.tenantId = $tenantId, c.createdAt = $createdAt";

        Dictionary<string, object> parameters = new()
        {
            ["caseId"] = caseId,
            ["name"] = name,
            ["tenantId"] = tenantId,
            ["createdAt"] = createdAt.ToString("o"),
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCountCaseMemoryUnits(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        const string query = "MATCH (c:Case {id: $caseId})-[:CONTAINS]->(m) RETURN count(m) AS count";

        Dictionary<string, object> parameters = new()
        {
            ["caseId"] = caseId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCountCaseRestoreArtifacts(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        const string query = "OPTIONAL MATCH (c:Case {id: $caseId}) OPTIONAL MATCH (c)-[:CONTAINS]->(m:MemoryUnit) RETURN count(DISTINCT c) + count(DISTINCT m) AS count";
        return (query, new Dictionary<string, object> { ["caseId"] = caseId });
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildListCaseMemoryUnitIds(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        const string query = "MATCH (c:Case {id: $caseId})-[:CONTAINS]->(m:MemoryUnit) RETURN m.id AS memoryUnitId";

        Dictionary<string, object> parameters = new()
        {
            ["caseId"] = caseId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildListCaseProjectionIdsForDeletion(string caseId, int offset = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        const string query = """
            MATCH (c {id:$caseId})-[:CONTAINS]->(m)
            WHERE (c:Case AND m:MemoryUnit) OR (c:CaseProjection AND m:MemoryUnitProjection)
            RETURN DISTINCT m.id AS memoryUnitId ORDER BY memoryUnitId SKIP $offset LIMIT 256
            UNION
            MATCH (f:MemoryUnitProjectionFence {caseId:$caseId})
            RETURN DISTINCT f.id AS memoryUnitId ORDER BY memoryUnitId SKIP $offset LIMIT 256
            UNION
            MATCH (p:MemoryUnitProjection {caseId:$caseId})
            RETURN DISTINCT p.id AS memoryUnitId ORDER BY memoryUnitId SKIP $offset LIMIT 256
            UNION
            MATCH (u:MemoryUnit {caseId:$caseId})
            RETURN DISTINCT u.id AS memoryUnitId ORDER BY memoryUnitId SKIP $offset LIMIT 256
            """;
        return (query, new Dictionary<string, object> { ["caseId"] = caseId, ["offset"] = offset });
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildListProjectedUnitCasesForDeletion(string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        const string query = """
            MATCH (m {id:$id})
            WHERE m:MemoryUnit OR m:MemoryUnitProjection OR m:MemoryUnitProjectionFence
            OPTIONAL MATCH (c)-[:CONTAINS]->(m)
            WHERE (c:Case AND m:MemoryUnit) OR (c:CaseProjection AND m:MemoryUnitProjection)
            WITH m, count(c) AS containers
            WHERE m.caseId IS NOT NULL OR containers=0
            RETURN DISTINCT coalesce(m.caseId, '') AS caseId LIMIT 2
            UNION
            MATCH (c)-[:CONTAINS]->(m {id:$id})
            WHERE (c:Case AND m:MemoryUnit) OR (c:CaseProjection AND m:MemoryUnitProjection)
            RETURN DISTINCT coalesce(c.id, '') AS caseId LIMIT 2
            UNION
            MATCH (t:MemoryUnitTombstone {id:$id})
            WHERE t.caseId IS NOT NULL
            RETURN DISTINCT t.caseId AS caseId LIMIT 2
            """;
        return (query, new Dictionary<string, object> { ["id"] = memoryUnitId });
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildDeleteSiblingCaseProjections(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        return ("MATCH (c:CaseProjection {id:$caseId}) DETACH DELETE c",
            new Dictionary<string, object> { ["caseId"] = caseId });
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildDeleteCaseNode(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        const string query = "MATCH (c:Case {id: $caseId}) DETACH DELETE c";

        Dictionary<string, object> parameters = new()
        {
            ["caseId"] = caseId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildMergeEdge(
        string sourceNodeId,
        string targetNodeId,
        EdgeType edgeType,
        float confidence,
        EdgeOrigin origin)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceNodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetNodeId);

        string edgeLabel = ToUpperSnakeCase(edgeType);
        (string sourceLabel, string targetLabel) = GetNodeLabels(edgeType);

        string versionFilter = CompatibilityProjectionEdgeGuard(edgeType);
        string query = $"MATCH (s:{sourceLabel} {{id: $sourceId}}), (t:{targetLabel} {{id: $targetId}}){versionFilter} MERGE (s)-[r:{edgeLabel}]->(t) SET r.createdAt = coalesce(r.createdAt, $createdAt), r.confidence = $confidence, r.origin = $origin RETURN 1 AS applied";

        Dictionary<string, object> parameters = new()
        {
            ["sourceId"] = sourceNodeId,
            ["targetId"] = targetNodeId,
            ["createdAt"] = DateTimeOffset.UtcNow.ToString("o"),
            ["confidence"] = confidence,
            ["origin"] = ToCamelCase(origin),
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildMergeStubNode(
        string memoryUnitId,
        DateTimeOffset stubCreatedAt)
        => BuildMergeStubNode(memoryUnitId, stubCreatedAt, null, false, null);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildMergeStubNode(
        string memoryUnitId, DateTimeOffset stubCreatedAt, string? caseId, bool annotation = false, string? peerId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        // Story 9.2 Task 7.1 — ON CREATE SET is atomic and only fires on node creation. Existing
        // stub nodes preserve their original stubCreatedAt (post-mortem-friendly), and already-
        // resolved real nodes are not regressed to isStub=true (Risk #12).
        Dictionary<string, object> parameters = new()
        {
            ["id"] = memoryUnitId,
            ["stubCreatedAt"] = stubCreatedAt.ToString("o"),
        };
        string scope = string.Empty;
        string properties = string.Empty;
        if (caseId is not null || peerId is not null)
        {
            if (peerId is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(peerId);
                parameters["peerId"] = peerId;
                scope = "MATCH (peer:MemoryUnit {id:$peerId}) WHERE peer.caseId<>'' WITH peer.caseId AS owner ";
            }
            else
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
                parameters["caseId"] = caseId;
                scope = "WITH $caseId AS owner ";
            }
            properties = annotation
                ? ", m.caseId=owner, m.annotationStub=true"
                : ", m.caseId=owner, m.projectionStub=true";
        }
        string fenceFilter = caseId is not null || peerId is not null
            ? " WHERE f.initialPair=true OR f.caseId IS NULL OR f.caseId<>owner "
            : " ";
        string siblingGuard = caseId is not null || peerId is not null
            ? "OPTIONAL MATCH (sib:MemoryUnitProjection {id:$id}) WHERE coalesce(sib.caseId,'')<>owner OPTIONAL MATCH (sibOwner:CaseProjection)-[:CONTAINS]->(:MemoryUnitProjection {id:$id}) WHERE coalesce(sibOwner.id,'')<>owner "
            : "OPTIONAL MATCH (sib:MemoryUnitProjection {id:$id}) ";
        string withOwner = caseId is not null || peerId is not null
            ? "WITH owner, t, count(f)+count(sib)+count(sibOwner) AS fences "
            : "WITH t, count(f)+count(sib) AS fences ";
        string query = scope + """
            OPTIONAL MATCH (t:MemoryUnitTombstone {id:$id})
            OPTIONAL MATCH (f:MemoryUnitProjectionFence {id:$id})
            """ + fenceFilter + siblingGuard + withOwner + """
            FOREACH (_ IN CASE WHEN t IS NULL AND fences=0 THEN [1] ELSE [] END |
                MERGE (m:MemoryUnit {id: $id})
                ON CREATE SET m.isStub = true, m.stubCreatedAt = $stubCreatedAt
            """ + properties + ")";

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCheckMemoryUnitExists(string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        const string query = "MATCH (m:MemoryUnit {id: $id}) RETURN m.id";

        Dictionary<string, object> parameters = new()
        {
            ["id"] = memoryUnitId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildDeleteMemoryUnitNode(string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        const string query = """
            OPTIONAL MATCH (t:MemoryUnitTombstone {id:$id})
            WITH t WHERE t.caseId IS NULL
            OPTIONAL MATCH (f:MemoryUnitProjectionFence {id:$id})
            WITH t, count(f) AS fences
            MATCH (m {id:$id})
            WHERE (t IS NULL AND fences=0 AND m:MemoryUnit AND m.sourceVersion IS NULL AND m.projectionKey IS NULL)
               OR (t IS NOT NULL AND (m:MemoryUnit OR m:MemoryUnitProjection OR m:MemoryUnitProjectionFence))
            OPTIONAL MATCH (m)-[obsolete]-()
            WHERE t IS NOT NULL OR obsolete.projectionKey IS NULL
            DELETE obsolete
            WITH DISTINCT m
            OPTIONAL MATCH (m)-[retained]-()
            WITH m, count(retained) AS degree
            FOREACH (_ IN CASE WHEN degree=0 THEN [1] ELSE [] END | DELETE m)
            FOREACH (_ IN CASE WHEN degree>0 THEN [1] ELSE [] END |
                SET m={id:m.id, caseId:m.caseId, stubCreatedAt:m.stubCreatedAt, isStub:true,
                    projectionStub:CASE WHEN m.projectionStub=true AND m.isStub=true AND m.content IS NULL
                        AND m.projectionKey IS NULL THEN true ELSE false END,
                    annotationStub:CASE WHEN m.annotationStub=true AND m.isStub=true AND m.content IS NULL
                        AND m.projectionKey IS NULL THEN true ELSE false END})
            """;

        Dictionary<string, object> parameters = new()
        {
            ["id"] = memoryUnitId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCountMemoryUnits()
    {
        const string query = "MATCH (m:MemoryUnit) RETURN COUNT(m) AS count";

        Dictionary<string, object> parameters = [];

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildEnumerateMemoryUnitIds()
    {
        const string query = "MATCH (m:MemoryUnit) RETURN m.id AS memoryUnitId";

        Dictionary<string, object> parameters = [];

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCountMemoryUnitEdges(string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        // Single query returning three counts for the probed memory unit. Using OPTIONAL MATCH
        // so the result set always has one row even when the unit has no edges.
        const string query = """
            MATCH (m:MemoryUnit {id: $id})
            OPTIONAL MATCH (m)-[out]->()
            WITH m, count(out) AS outgoing
            OPTIONAL MATCH ()-[inc]->(m)
            WITH m, outgoing, count(inc) AS incoming
            OPTIONAL MATCH (c:Case)-[:CONTAINS]->(m)
            RETURN outgoing AS outgoingEdges, incoming AS incomingEdges, count(c) AS caseEdges
            """;

        Dictionary<string, object> parameters = new()
        {
            ["id"] = memoryUnitId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildTraverseFromNode(
        string startNodeId, int depth)
        => BuildTraverseFromNode(startNodeId, depth, caseId: null);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildTraverseFromNode(
        string startNodeId, int depth, string? caseId)
        => BuildTraverseFromNode(startNodeId, depth, caseId, GraphQueryExecutionOptions.DefaultTraversalResultLimit);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildTraverseFromNode(
        string startNodeId, int depth, string? caseId, int limit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startNodeId);
        ArgumentOutOfRangeException.ThrowIfNegative(depth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, 10);
        ValidateTraversalLimit(limit);

        string edgeLabels = string.Join("|", EdgeTypeTaxonomy.SemanticTypes.Select(ToUpperSnakeCase));
        // Depth is interpolated as literal — Cypher does not support parameterized path length.
        // Edge labels are also interpolated as literals from the closed EdgeType enum.
        // LIMIT cannot be parameterized reliably in FalkorDB Cypher, so only a validated
        // positive integer is interpolated.
        string whereClause = string.IsNullOrWhiteSpace(caseId)
            ? string.Empty
            : " WHERE (n.caseId = $caseId OR n.content IS NULL) AND start.caseId = $caseId AND ALL(node IN nodes(p) WHERE (node:MemoryUnit AND (node.caseId = $caseId OR node.content IS NULL)) OR (node:Case AND node.id = $caseId))";
        string query = $"MATCH p = (start:MemoryUnit {{id: $startId}})-[:{edgeLabels}*0..{depth}]-(n:MemoryUnit){whereClause}{Hexalith.Memories.Server.Ingestion.GraphSourcePublication.NativeFilter} WITH n, min(length(p)) AS hopDistance RETURN n.id AS nodeId, hopDistance ORDER BY hopDistance ASC, nodeId ASC LIMIT {limit}";

        Dictionary<string, object> parameters = new()
        {
            ["startId"] = startNodeId,
        };

        if (!string.IsNullOrWhiteSpace(caseId))
        {
            parameters["caseId"] = caseId;
        }

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildTraverseWithEdges(
        string startNodeId, int depth)
        => BuildTraverseWithEdges(startNodeId, depth, caseId: null);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildTraverseWithEdges(
        string startNodeId, int depth, string? caseId)
        => BuildTraverseWithEdges(startNodeId, depth, caseId, edgeTypes: null);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildTraverseWithEdges(
        string startNodeId, int depth, string? caseId, IReadOnlyList<EdgeType>? edgeTypes)
        => BuildTraverseWithEdges(startNodeId, depth, caseId, edgeTypes, GraphQueryExecutionOptions.DefaultTraversalResultLimit);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildTraverseWithEdges(
        string startNodeId, int depth, string? caseId, IReadOnlyList<EdgeType>? edgeTypes, int limit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startNodeId);
        ArgumentOutOfRangeException.ThrowIfNegative(depth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, 10);
        ValidateTraversalLimit(limit);

        // Default to semantic types when no filter specified (AC #4).
        IReadOnlyList<EdgeType> effectiveTypes = (edgeTypes is null || edgeTypes.Count == 0)
            ? EdgeTypeTaxonomy.SemanticTypes
            : edgeTypes.Distinct().ToList();

        // Edge type labels are interpolated as literals — Cypher does not support parameterized
        // relationship types. This is safe because labels are derived from the closed EdgeType enum
        // via the validated ToUpperSnakeCase switch. Same safety pattern as BuildMergeEdge.
        string edgeLabels = string.Join("|", effectiveTypes.Select(ToUpperSnakeCase));

        // Depth is interpolated as literal — Cypher does not support parameterized path length.
        // LIMIT is interpolated only after positive integer validation above.
        string whereClause = string.IsNullOrWhiteSpace(caseId)
            ? string.Empty
            : " WHERE (n.caseId = $caseId OR n.content IS NULL) AND start.caseId = $caseId AND ALL(node IN nodes(p) WHERE (node:MemoryUnit AND (node.caseId = $caseId OR node.content IS NULL)) OR (node:Case AND node.id = $caseId))";
        string edgeWhereClause = string.IsNullOrWhiteSpace(caseId)
            ? " WHERE m.id <> n.id"
            : " WHERE m.id <> n.id AND ((m:MemoryUnit AND (m.caseId = $caseId OR m.content IS NULL)) OR (m:Case AND m.id = $caseId))";
        // Story 9.2 Task 7.4 — include n.isStub so the traversal service can upgrade gap-marker
        // detection from the "content absent" heuristic to an explicit flag check (Risk #4).
        string query = $"MATCH p = (start:MemoryUnit {{id: $startId}})-[:{edgeLabels}*0..{depth}]-(n:MemoryUnit){whereClause}{Hexalith.Memories.Server.Ingestion.GraphSourcePublication.NativeFilter} WITH DISTINCT n, min(length(p)) AS hopDistance OPTIONAL MATCH (n)-[r:{edgeLabels}]-(m){edgeWhereClause} OPTIONAL MATCH (neighborPublication:SourcePublication) WHERE neighborPublication.caseId = m.caseId AND neighborPublication.sourceUri = m.sourceUri RETURN n.id AS nodeId, n.ingestedAt AS ingestedAt, n.content AS content, n.sourceUri AS sourceUri, n.sourceType AS sourceType, n.isStub AS isStub, hopDistance, collect(DISTINCT CASE WHEN neighborPublication IS NULL OR coalesce(neighborPublication.managed,false)=false OR neighborPublication.currentId=m.id THEN {{edgeType: type(r), confidence: r.confidence, origin: r.origin, connectedId: m.id, direction: CASE WHEN startNode(r) = n THEN 'outgoing' ELSE 'incoming' END, verifiedBy: r.verifiedBy, previousConfidence: r.previousConfidence}} ELSE null END) AS edges ORDER BY coalesce(n.ingestedAt, ''), nodeId ASC LIMIT {limit}";

        Dictionary<string, object> parameters = new()
        {
            ["startId"] = startNodeId,
        };

        if (!string.IsNullOrWhiteSpace(caseId))
        {
            parameters["caseId"] = caseId;
        }

        return (query, parameters);
    }

    private static void ValidateTraversalLimit(int limit)
        => ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limit, 0);

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildUpdateEdgeConfidence(
        string sourceNodeId,
        string targetNodeId,
        EdgeType edgeType,
        float newConfidence,
        string verifiedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceNodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetNodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(verifiedBy);
        if (!float.IsFinite(newConfidence))
        {
            throw new ArgumentOutOfRangeException(nameof(newConfidence), newConfidence, "Confidence must be a finite value.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(newConfidence, 0f);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(newConfidence, 1f);

        // Edge label is interpolated — safe because derived from the closed EdgeType enum
        // via the validated ToUpperSnakeCase switch. Same safety pattern as BuildMergeEdge.
        string edgeLabel = ToUpperSnakeCase(edgeType);
        (string sourceLabel, string targetLabel) = GetNodeLabels(edgeType);

        string query = $"MATCH (s:{sourceLabel} {{id: $sourceId}})-[r:{edgeLabel}]->(t:{targetLabel} {{id: $targetId}}) SET r.previousConfidence = r.confidence, r.confidence = $newConfidence, r.verifiedBy = $verifiedBy RETURN r.confidence AS newConfidence, r.previousConfidence AS previousConfidence";

        Dictionary<string, object> parameters = new()
        {
            ["sourceId"] = sourceNodeId,
            ["targetId"] = targetNodeId,
            ["newConfidence"] = newConfidence,
            ["verifiedBy"] = verifiedBy,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildRestoreEdge(
        string sourceNodeId,
        string targetNodeId,
        EdgeType edgeType,
        float confidence,
        EdgeOrigin origin,
        DateTimeOffset createdAt,
        string? verifiedBy,
        float? previousConfidence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceNodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetNodeId);
        if (!float.IsFinite(confidence))
        {
            throw new ArgumentOutOfRangeException(nameof(confidence), confidence, "Confidence must be a finite value.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(confidence, 0f);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(confidence, 1f);

        if (previousConfidence is { } previous)
        {
            if (!float.IsFinite(previous))
            {
                throw new ArgumentOutOfRangeException(nameof(previousConfidence), previous, "Previous confidence must be a finite value.");
            }

            ArgumentOutOfRangeException.ThrowIfLessThan(previous, 0f);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(previous, 1f);
        }

        // Edge label + node labels are interpolated from the closed EdgeType enum via the validated
        // ToUpperSnakeCase / GetNodeLabels switches — same injection-safe pattern as BuildMergeEdge. Every
        // value is parameterized. Restore sets createdAt to the exported value (authoritative, not coalesced)
        // so a re-run converges to the exported state byte-for-byte.
        string edgeLabel = ToUpperSnakeCase(edgeType);
        (string sourceLabel, string targetLabel) = GetNodeLabels(edgeType);

        Dictionary<string, object> parameters = new()
        {
            ["sourceId"] = sourceNodeId,
            ["targetId"] = targetNodeId,
            ["createdAt"] = createdAt.ToString("o"),
            ["confidence"] = confidence,
            ["origin"] = ToCamelCase(origin),
        };

        string setClause = "SET r.createdAt = $createdAt, r.confidence = $confidence, r.origin = $origin";
        if (!string.IsNullOrWhiteSpace(verifiedBy))
        {
            parameters["verifiedBy"] = verifiedBy;
            setClause += ", r.verifiedBy = $verifiedBy";
        }

        if (previousConfidence is { } previousValue)
        {
            parameters["previousConfidence"] = previousValue;
            setClause += ", r.previousConfidence = $previousConfidence";
        }

        string versionFilter = CompatibilityProjectionEdgeGuard(edgeType);
        string query = $"MATCH (s:{sourceLabel} {{id: $sourceId}}), (t:{targetLabel} {{id: $targetId}}){versionFilter} MERGE (s)-[r:{edgeLabel}]->(t) {setClause} RETURN 1 AS applied";

        return (query, parameters);
    }

    private static string CompatibilityProjectionEdgeGuard(EdgeType edgeType)
    {
        if (edgeType == EdgeType.Contains)
        {
            return " OPTIONAL MATCH (f:MemoryUnitProjectionFence {id:$targetId}) WHERE f.initialPair=true OR f.caseId IS NULL OR f.caseId<>s.id OPTIONAL MATCH (sib:MemoryUnitProjection {id:$targetId}) WHERE coalesce(sib.caseId,'')<>s.id OPTIONAL MATCH (sibOwner:CaseProjection)-[:CONTAINS]->(:MemoryUnitProjection {id:$targetId}) WHERE coalesce(sibOwner.id,'')<>s.id OPTIONAL MATCH (d:MemoryUnitTombstone {id:$targetId}) WITH s, t, d, count(f)+count(sib)+count(sibOwner) AS fences WHERE t.sourceVersion IS NULL AND t.projectionKey IS NULL AND fences=0 AND d IS NULL AND t.caseId=s.id";
        }

        // Stub creation and edge creation are separate commands. Resolve both endpoints
        // again under the write lock, including the case, all fences and both terminal markers.
        const string endpoints = """
             OPTIONAL MATCH (sd:MemoryUnitTombstone {id:$sourceId})
             OPTIONAL MATCH (td:MemoryUnitTombstone {id:$targetId})
             OPTIONAL MATCH (sfInitial:MemoryUnitProjectionFence {id:$sourceId, initialPair:true})
             OPTIONAL MATCH (tfInitial:MemoryUnitProjectionFence {id:$targetId, initialPair:true})
             OPTIONAL MATCH (sfConflict:MemoryUnitProjectionFence {id:$sourceId})
             WHERE sfConflict.caseId IS NULL OR sfConflict.caseId<>s.caseId
             OPTIONAL MATCH (tfConflict:MemoryUnitProjectionFence {id:$targetId})
             WHERE tfConflict.caseId IS NULL OR tfConflict.caseId<>t.caseId
             OPTIONAL MATCH (ssib:MemoryUnitProjection {id:$sourceId})
             WHERE coalesce(ssib.caseId,'')<>s.caseId
             OPTIONAL MATCH (tsib:MemoryUnitProjection {id:$targetId})
             WHERE coalesce(tsib.caseId,'')<>t.caseId
             OPTIONAL MATCH (ssibOwner:CaseProjection)-[:CONTAINS]->(:MemoryUnitProjection {id:$sourceId})
             WHERE coalesce(ssibOwner.id,'')<>s.caseId
             OPTIONAL MATCH (tsibOwner:CaseProjection)-[:CONTAINS]->(:MemoryUnitProjection {id:$targetId})
             WHERE coalesce(tsibOwner.id,'')<>t.caseId
             WITH s, t, sd, td, count(sfInitial) AS sfInitials, count(tfInitial) AS tfInitials,
                  count(sfConflict)+count(ssib)+count(ssibOwner) AS sfConflicts,
                  count(tfConflict)+count(tsib)+count(tsibOwner) AS tfConflicts
             WHERE sd IS NULL AND td IS NULL AND s.caseId=t.caseId AND s.caseId<>''
               AND sfConflicts=0 AND tfConflicts=0
            """;
        return endpoints + (edgeType == EdgeType.Annotates
            ? " AND sfInitials=0 AND s.sourceVersion IS NULL AND s.projectionKey IS NULL"
            : " AND tfInitials=0 AND t.sourceVersion IS NULL AND t.projectionKey IS NULL");
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCountAnnotations(string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        const string query = "MATCH (a:MemoryUnit)-[:ANNOTATES]->(m:MemoryUnit {id: $memoryUnitId}) RETURN count(a) AS count";

        Dictionary<string, object> parameters = new()
        {
            ["memoryUnitId"] = memoryUnitId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildListAnnotationIds(string memoryUnitId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);

        const string query = "MATCH (a:MemoryUnit)-[:ANNOTATES]->(m:MemoryUnit {id: $memoryUnitId}) RETURN a.id AS annotationId";

        Dictionary<string, object> parameters = new()
        {
            ["memoryUnitId"] = memoryUnitId,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildCountAllNodes()
    {
        const string query = "MATCH (n) RETURN count(n) AS count";

        Dictionary<string, object> parameters = [];

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildBatchDeleteNodes(int batchSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        const string query = "MATCH (n) WITH n LIMIT $batchSize DETACH DELETE n RETURN count(n) AS deleted";

        Dictionary<string, object> parameters = new()
        {
            ["batchSize"] = batchSize,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildBatchCountAnnotations(IReadOnlyList<string> memoryUnitIds)
    {
        ArgumentNullException.ThrowIfNull(memoryUnitIds);

        const string query = "UNWIND $ids AS muId OPTIONAL MATCH (a:MemoryUnit)-[:ANNOTATES]->(m:MemoryUnit {id: muId}) RETURN muId, count(a) AS count";

        Dictionary<string, object> parameters = new()
        {
            ["ids"] = memoryUnitIds,
        };

        return (query, parameters);
    }

    /// <inheritdoc/>
    public (string Query, IDictionary<string, object> Parameters) BuildListEdgesForMemoryUnits(IReadOnlyList<string> memoryUnitIds)
    {
        ArgumentNullException.ThrowIfNull(memoryUnitIds);

        // MATCH (not OPTIONAL) filters out memory units with no edges — the caller only needs
        // edges, not "memory unit had no edges" markers. The undirected pattern includes both
        // incoming and outgoing edges for each anchor memory unit; the caller de-duplicates within
        // the current batch and suppresses cross-batch repeats using the exported memory-unit ids.
        // startNode/endNode preserve the original edge direction even though the match is undirected.
        const string query = "UNWIND $ids AS muId MATCH (m:MemoryUnit {id: muId})-[r]-(n:MemoryUnit) RETURN id(r) AS edgeId, startNode(r).id AS sourceId, endNode(r).id AS targetId, type(r) AS edgeType, r.confidence AS confidence, r.origin AS origin, r.createdAt AS createdAt, r.verifiedBy AS verifiedBy, r.previousConfidence AS previousConfidence";

        Dictionary<string, object> parameters = new()
        {
            ["ids"] = memoryUnitIds,
        };

        return (query, parameters);
    }

    /// <summary>
    /// Converts an <see cref="EdgeType"/> enum value to UPPER_SNAKE_CASE Cypher relationship label.
    /// Uses an explicit switch expression on the closed set — no regex, no ToString interpolation.
    /// </summary>
    internal static string ToUpperSnakeCase(EdgeType edgeType) => edgeType switch
    {
        EdgeType.CausedBy => "CAUSED_BY",
        EdgeType.CorrelatedWith => "CORRELATED_WITH",
        EdgeType.Contains => "CONTAINS",
        EdgeType.References => "REFERENCES",
        EdgeType.Annotates => "ANNOTATES",
        _ => throw new ArgumentOutOfRangeException(nameof(edgeType), edgeType, $"Unknown edge type: {edgeType}"),
    };

    private static (string SourceLabel, string TargetLabel) GetNodeLabels(EdgeType edgeType) => edgeType switch
    {
        EdgeType.Contains => ("Case", "MemoryUnit"),
        EdgeType.CausedBy or EdgeType.CorrelatedWith or EdgeType.References or EdgeType.Annotates => ("MemoryUnit", "MemoryUnit"),
        _ => throw new ArgumentOutOfRangeException(nameof(edgeType), edgeType, $"Unknown edge type: {edgeType}"),
    };

    private static string ToCamelCase<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        string name = value.ToString();
        return string.IsNullOrEmpty(name)
            ? string.Empty
            : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
