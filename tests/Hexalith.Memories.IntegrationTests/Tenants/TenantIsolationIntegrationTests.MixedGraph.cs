// <copyright file="TenantIsolationIntegrationTests.MixedGraph.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Tenants;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;

using NFalkorDB;

using Shouldly;

public sealed partial class TenantIsolationIntegrationTests
{
    private const string DeepCollisionNodeId = "shared-deep-target";
    private const string MixedCollisionEdgeTypes = "causedBy,references";
    private const int MixedCollisionDepth = 2;
    private const float MixedReferenceConfidence = 0.75f;

    [Fact]
    public Task VerifyTenant_MixedGraphPaths_TwoHopPayloadsStayTenantLocal()
        => VerifyWithCollisionTenantsAsync(VerifyMixedGraphPathIsolationAsync);

    private async Task VerifyMixedGraphPathIsolationAsync(string tenantA, string tenantB)
    {
        const string markerA = "GRAPH-DEEP-TENANT-A";
        const string markerB = "GRAPH-DEEP-TENANT-B";
        DateTimeOffset timestamp = DateTimeOffset.UtcNow;

        await SeedMixedCollisionGraphAsync(tenantA, markerA, timestamp);
        await SeedMixedCollisionGraphAsync(tenantB, markerB, timestamp);
        long[] tenantAEdgeIds = await ReadMixedCollisionEdgeIdsAsync(tenantA);
        long[] tenantBEdgeIds = await ReadMixedCollisionEdgeIdsAsync(tenantB);
        tenantAEdgeIds.ShouldBe(tenantBEdgeIds, "Both relationship types must have colliding physical IDs across the tenant graphs.");

        TraversalResult tenantATraversal = await TraverseAuthenticatedAsync(tenantA, MixedCollisionDepth, MixedCollisionEdgeTypes);
        TraversalResult tenantBTraversal = await TraverseAuthenticatedAsync(tenantB, MixedCollisionDepth, MixedCollisionEdgeTypes);
        AssertMixedTraversalIsLocal(tenantATraversal, markerA);
        AssertMixedTraversalIsLocal(tenantBTraversal, markerB);

        Should.Throw<ShouldAssertException>(() => AssertMixedTraversalIsLocal(tenantBTraversal, markerA));
        TraversalNode foreignTail = tenantBTraversal.Nodes.Single(node => node.MemoryUnitId == DeepCollisionNodeId);
        TraversalResult mixedPayload = tenantATraversal with
        {
            Nodes = [.. tenantATraversal.Nodes.Select(node => node.MemoryUnitId == DeepCollisionNodeId ? foreignTail : node)],
        };
        Should.Throw<ShouldAssertException>(() => AssertMixedTraversalIsLocal(mixedPayload, markerA))
            .Message.ShouldContain(nameof(TraversalNode.ContentSnippet));

        await AssertMixedTraversalDeniedAsync(tenantA, tenantB, markerB);
        await AssertMixedTraversalDeniedAsync(tenantB, tenantA, markerA);
    }

    private async Task SeedMixedCollisionGraphAsync(string tenantId, string marker, DateTimeOffset timestamp)
    {
        await SeedCollisionGraphAsync(tenantId, marker, marker + "-CAUSED-BY", timestamp);
        FalkorDB falkor = new(_fixture.FalkorDbConnection.GetDatabase());
        NFalkorDB.Graph tenantGraph = falkor.SelectGraph(tenantId);
        CancellationToken token = TestContext.Current.CancellationToken;

        (string nodeQuery, IDictionary<string, object> nodeParameters) = _graphQueryBuilder.BuildMergeMemoryUnitNode(
            DeepCollisionNodeId,
            "shared-case",
            $"{marker} content for {DeepCollisionNodeId}",
            $"hash-{marker}-{DeepCollisionNodeId}",
            $"https://example.invalid/{marker}/{DeepCollisionNodeId}",
            SourceType.Url,
            "integration-provider",
            3,
            "graph-isolation@integration.test",
            timestamp,
            "{}");
        _ = await ExecuteGraphMutationAsync(tenantGraph, nodeQuery, nodeParameters, token);

        (string edgeQuery, IDictionary<string, object> edgeParameters) = _graphQueryBuilder.BuildRestoreEdge(
            CollisionTargetNodeId,
            DeepCollisionNodeId,
            EdgeType.References,
            MixedReferenceConfidence,
            EdgeOrigin.Inferred,
            timestamp,
            marker + "-REFERENCES",
            previousConfidence: EdgeTypeDefaults.References);
        _ = await ExecuteGraphMutationAsync(tenantGraph, edgeQuery, edgeParameters, token);
    }

    private async Task<long[]> ReadMixedCollisionEdgeIdsAsync(string tenantId)
    {
        FalkorDB falkor = new(_fixture.FalkorDbConnection.GetDatabase());
        (string query, IDictionary<string, object> parameters) = _graphQueryBuilder.BuildListEdgesForMemoryUnits(
            [CollisionSourceNodeId, CollisionTargetNodeId, DeepCollisionNodeId]);
        ResultSet result = await ExecuteGraphQueryAsync(falkor.SelectGraph(tenantId), query, parameters);
        IGrouping<string, Record>[] edgeTypes = result.GroupBy(record => record.GetValue<string>("edgeType"), StringComparer.Ordinal)
            .OrderBy(edges => edges.Key, StringComparer.Ordinal)
            .ToArray();
        edgeTypes.Select(edges => edges.Key).ShouldBe(["CAUSED_BY", "REFERENCES"]);
        return [.. edgeTypes.Select(edges => edges.Select(record => record.GetValue<long>("edgeId")).Distinct().ShouldHaveSingleItem())];
    }

    private static void AssertMixedTraversalIsLocal(TraversalResult traversal, string marker)
    {
        traversal.StartNodeId.ShouldBe(CollisionSourceNodeId);
        traversal.Depth.ShouldBe(MixedCollisionDepth);
        traversal.TotalNodeCount.ShouldBe(3);
        traversal.GapMarkers.ShouldBeEmpty();
        traversal.Nodes.Select(node => node.MemoryUnitId).Order(StringComparer.Ordinal)
            .ShouldBe([DeepCollisionNodeId, CollisionSourceNodeId, CollisionTargetNodeId]);

        TraversalNode start = traversal.Nodes.Single(node => node.MemoryUnitId == CollisionSourceNodeId);
        TraversalNode middle = traversal.Nodes.Single(node => node.MemoryUnitId == CollisionTargetNodeId);
        TraversalNode tail = traversal.Nodes.Single(node => node.MemoryUnitId == DeepCollisionNodeId);
        AssertMixedNode(start, marker, SourceType.File, 0, $"file:///{marker}/{CollisionSourceNodeId}.txt");
        AssertMixedNode(middle, marker, SourceType.File, 1, $"file:///{marker}/{CollisionTargetNodeId}.txt");
        AssertMixedNode(tail, marker, SourceType.Url, 2, $"https://example.invalid/{marker}/{DeepCollisionNodeId}");

        TraversalEdgeInfo causedBy = new(EdgeType.CausedBy, EdgeTypeDefaults.CausedBy, EdgeOrigin.Explicit, CollisionTargetNodeId, "outgoing")
        {
            VerifiedBy = marker + "-CAUSED-BY",
        };
        TraversalEdgeInfo reference = new(EdgeType.References, MixedReferenceConfidence, EdgeOrigin.Inferred, DeepCollisionNodeId, "outgoing")
        {
            VerifiedBy = marker + "-REFERENCES",
            PreviousConfidence = EdgeTypeDefaults.References,
        };
        start.Edges.ShouldBe([causedBy]);
        middle.Edges.OrderBy(edge => edge.EdgeType).ShouldBe(
            [causedBy with { ConnectedNodeId = CollisionSourceNodeId, Direction = "incoming" }, reference]);
        tail.Edges.ShouldBe([reference with { ConnectedNodeId = CollisionTargetNodeId, Direction = "incoming" }]);
    }

    private static void AssertMixedNode(TraversalNode node, string marker, SourceType sourceType, int hopDistance, string sourceUri)
    {
        node.ContentSnippet.ShouldBe($"{marker} content for {node.MemoryUnitId}");
        node.SourceUri.ShouldBe(sourceUri);
        node.SourceType.ShouldBe(sourceType);
        node.HopDistance.ShouldBe(hopDistance);
    }

    private async Task AssertMixedTraversalDeniedAsync(string tokenTenant, string routeTenant, string routeMarker)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            BuildCollisionTraversalPath(routeTenant, MixedCollisionDepth, MixedCollisionEdgeTypes));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AspireIngestionPipelineFixture.MintServerBearer(tokenTenant));
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(HttpOperationTimeout);
        using HttpResponseMessage denial = await _fixture.MemoriesClient.SendAsync(request, timeout.Token);
        denial.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        string denialBody = await denial.Content.ReadAsStringAsync(timeout.Token);
        using JsonDocument document = JsonDocument.Parse(denialBody);
        document.RootElement.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)
            .ShouldBe(["code", "message", "suggestion"]);
        document.RootElement.GetProperty("code").GetString().ShouldBe("TENANT_FORBIDDEN");
        foreach (JsonProperty property in document.RootElement.EnumerateObject())
        {
            property.Value.GetString().ShouldNotBeNull().ShouldNotContain(routeMarker);
        }
    }
}
