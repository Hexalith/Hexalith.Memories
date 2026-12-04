// <copyright file="TokenBudgetTruncatorTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Search;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Search;

using Shouldly;

public class TokenBudgetTruncatorTests
{
    [Fact]
    public void EstimateTokensForSnippet_ShouldUseCeilingCharQuarterPlusOverhead()
    {
        TokenBudgetTruncator.EstimateTokensForSnippet("12345", overhead: 3).ShouldBe(5);
    }

    [Fact]
    public void TruncateByRank_WhenBudgetIsNull_ShouldKeepAllResults()
    {
        string[] ranked = ["a", "b", "c"];

        var result = TokenBudgetTruncator.TruncateByRank(ranked, null, _ => 10);

        result.Kept.ShouldBe(ranked);
        result.Omitted.ShouldBe(0);
        result.EstimatedTokensTotal.ShouldBe(30);
        result.OmittedReason.ShouldBe(OmittedReason.None);
    }

    [Fact]
    public void TruncateByRank_WhenBudgetIsTight_ShouldKeepRankedPrefixAndReportOmissions()
    {
        string[] ranked = ["first", "second", "third"];

        var result = TokenBudgetTruncator.TruncateByRank(ranked, 25, _ => 10);

        result.Kept.ShouldBe(["first", "second"]);
        result.Omitted.ShouldBe(1);
        result.EstimatedTokensTotal.ShouldBe(30);
        result.OmittedReason.ShouldBe(OmittedReason.TokenBudget);
    }

    [Fact]
    public void TruncateByRank_WhenEstimatorReturnsNegative_ShouldTreatEstimateAsZero()
    {
        string[] ranked = ["first", "second"];

        var result = TokenBudgetTruncator.TruncateByRank(ranked, 1, _ => -10);

        result.Kept.ShouldBe(ranked);
        result.Omitted.ShouldBe(0);
        result.EstimatedTokensTotal.ShouldBe(0);
    }

    [Fact]
    public void TruncateTraversal_WhenBudgetIsTight_ShouldPruneLeafBranchBeforePrimaryPath()
    {
        TraversalNode root = Node("root", 0, "child", "branch");
        TraversalNode child = Node("child", 1, "root", "deep");
        TraversalNode deep = Node("deep", 2, "child");
        TraversalNode branch = Node("branch", 1, "root");

        var result = TokenBudgetTruncator.TruncateTraversal(
            [root, child, deep, branch],
            30,
            _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", "child", "deep"]);
        result.Omitted.ShouldBe(1);
        result.PrimaryPathIntact.ShouldBeTrue();
        result.OmittedReason.ShouldBe(OmittedReason.TokenBudget);
    }

    [Fact]
    public void TruncateTraversal_WhenBudgetIsBelowPrimaryPath_ShouldReportPrimaryPathBroken()
    {
        TraversalNode root = Node("root", 0, "child");
        TraversalNode child = Node("child", 1, "root", "deep");
        TraversalNode deep = Node("deep", 2, "child");

        var result = TokenBudgetTruncator.TruncateTraversal(
            [root, child, deep],
            15,
            _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root"]);
        result.Omitted.ShouldBe(2);
        result.PrimaryPathIntact.ShouldBeFalse();
    }

    [Fact]
    public void TruncateTraversal_WhenEqualHopPathsDifferSemantically_ShouldKeepTheMoreCausalPath()
    {
        TraversalNode root = WithEdges("root", 0, Edge("correlated", EdgeType.CorrelatedWith), Edge("causal", EdgeType.CausedBy, 0.1f));
        TraversalNode correlated = WithEdges("correlated", 1, Edge("deep", EdgeType.CausedBy));
        TraversalNode causal = WithEdges("causal", 1, Edge("deep", EdgeType.CausedBy, 0.1f, "incoming"));
        TraversalNode deep = Node("deep", 2);

        var result = TokenBudgetTruncator.TruncateTraversal([root, correlated, deep, causal], 30, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", "deep", "causal"]);
        result.Omitted.ShouldBe(1);
        result.EstimatedTokensTotal.ShouldBe(40);
        result.OmittedReason.ShouldBe(OmittedReason.TokenBudget);
        result.PrimaryPathIntact.ShouldBeTrue();
    }

    [Fact]
    public void TruncateTraversal_WhenCausalCountsTie_ShouldPreferMoreCorrelationBeforeConfidence()
    {
        TraversalNode root = WithEdges("root", 0, Edge("reference", EdgeType.References), Edge("correlation", EdgeType.CausedBy, 0.1f));
        TraversalNode reference = WithEdges("reference", 1, Edge("deep", EdgeType.CausedBy));
        TraversalNode correlation = WithEdges("correlation", 1, Edge("deep", EdgeType.CorrelatedWith, 0.1f));
        TraversalNode deep = Node("deep", 2);

        var result = TokenBudgetTruncator.TruncateTraversal([root, reference, correlation, deep], 30, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", "correlation", "deep"]);
    }

    [Fact]
    public void TruncateTraversal_WhenFirstEdgeIsWeaker_ShouldStillChooseTheStrongerFullPath()
    {
        TraversalNode root = WithEdges("root", 0, Edge("early-cause", EdgeType.CausedBy), Edge("late-causes", EdgeType.CorrelatedWith));
        TraversalNode earlyCause = WithEdges("early-cause", 1, Edge("reference", EdgeType.References));
        TraversalNode lateCauses = Node("late-causes", 1, "cause");
        TraversalNode reference = WithEdges("reference", 2, Edge("deep", EdgeType.References));
        TraversalNode cause = Node("cause", 2, "deep");
        TraversalNode deep = Node("deep", 3);

        var result = TokenBudgetTruncator.TruncateTraversal([root, earlyCause, lateCauses, reference, cause, deep], 40, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", "late-causes", "cause", "deep"]);
    }

    [Fact]
    public void TruncateTraversal_WhenLongerRouteHasMoreCausalEdges_ShouldKeepTheShortestPath()
    {
        TraversalNode root = WithEdges("root", 0, Edge("long-first", EdgeType.CausedBy), Edge("short", EdgeType.References));
        TraversalNode longFirst = WithEdges("long-first", 1, Edge("root", EdgeType.CausedBy), Edge("long-second", EdgeType.CausedBy));
        TraversalNode longSecond = WithEdges("long-second", 2, Edge("deep", EdgeType.CausedBy));
        TraversalNode shortNode = WithEdges("short", 1, Edge("deep", EdgeType.References));
        TraversalNode deep = Node("deep", 3);

        var result = TokenBudgetTruncator.TruncateTraversal([root, longFirst, longSecond, shortNode, deep], 30, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", "short", "deep"]);
        result.PrimaryPathIntact.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0.375f, "first")]
    [InlineData(0.125f, "second")]
    [InlineData(float.NaN, "second")]
    [InlineData(float.PositiveInfinity, "second")]
    [InlineData(-0.25f, "second")]
    [InlineData(1.25f, "second")]
    public void TruncateTraversal_WhenSemanticCountsTie_ShouldCompareSummedValidConfidence(float firstPathConfidence, string expectedBranch)
    {
        TraversalNode root = WithEdges("root", 0, Edge("first", EdgeType.CausedBy, 0.75f), Edge("second", EdgeType.CausedBy, 0.5f));
        TraversalNode first = WithEdges("first", 1, Edge("deep", EdgeType.CorrelatedWith, firstPathConfidence));
        TraversalNode second = WithEdges("second", 1, Edge("deep", EdgeType.CorrelatedWith, 0.5f));
        TraversalNode deep = Node("deep", 2);

        var result = TokenBudgetTruncator.TruncateTraversal([root, first, second, deep], 30, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", expectedBranch, "deep"]);
    }

    [Fact]
    public void TruncateTraversal_WhenBestPathsTie_ShouldKeepTheFirstFullPathInDiscoveryOrder()
    {
        TraversalNode root = WithEdges("root", 0, Edge("first", EdgeType.CausedBy), Edge("second", EdgeType.CausedBy));
        TraversalNode first = WithEdges("first", 1, Edge("earliest-join", EdgeType.References), Edge("preferred-join", EdgeType.CausedBy));
        TraversalNode second = WithEdges("second", 1, Edge("earliest-join", EdgeType.CausedBy));
        TraversalNode earliestJoin = Node("earliest-join", 2, "deep");
        TraversalNode preferredJoin = Node("preferred-join", 2, "deep");
        TraversalNode deep = Node("deep", 3);

        var result = TokenBudgetTruncator.TruncateTraversal([root, first, second, earliestJoin, preferredJoin, deep], 40, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", "first", "preferred-join", "deep"]);
    }

    [Fact]
    public void TruncateTraversal_WhenParallelEdgesTie_ShouldKeepTheFirstDiscoveredNeighbor()
    {
        TraversalNode root = WithEdges(
            "root",
            0,
            Edge("first", EdgeType.References),
            Edge("second", EdgeType.CausedBy),
            Edge("first", EdgeType.CausedBy));
        TraversalNode first = Node("first", 1, "deep");
        TraversalNode second = Node("second", 1, "deep");
        TraversalNode deep = Node("deep", 2);

        var result = TokenBudgetTruncator.TruncateTraversal([root, first, second, deep], 30, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root", "first", "deep"]);
    }

    [Fact]
    public void TruncateTraversal_WhenDeepestIsDisconnected_ShouldKeepTheRootBeforeAnyBranch()
    {
        TraversalNode root = Node("root", 0, "missing", "connected");
        TraversalNode connected = Node("connected", 1, "root", "second-deepest");
        TraversalNode firstDeepest = Node("first-deepest", 2);
        TraversalNode equallyDeep = Node("second-deepest", 2, "root");

        var result = TokenBudgetTruncator.TruncateTraversal([root, connected, firstDeepest, equallyDeep], 10, _ => 10);

        result.Kept.Select(static node => node.MemoryUnitId).ShouldBe(["root"]);
        result.Omitted.ShouldBe(3);
        result.PrimaryPathIntact.ShouldBeTrue();
    }

    [Fact]
    public void TruncateTraversal_WhenBudgetIsNull_ShouldKeepTheOriginalNodesAndEdgeOrder()
    {
        TraversalNode[] nodes = [Node("root", 0, "second", "first"), Node("first", 1), Node("second", 1)];

        var result = TokenBudgetTruncator.TruncateTraversal(nodes, null, _ => 10);

        result.Kept.ShouldBeSameAs(nodes);
        result.Omitted.ShouldBe(0);
        result.EstimatedTokensTotal.ShouldBe(30);
        result.OmittedReason.ShouldBe(OmittedReason.None);
        result.PrimaryPathIntact.ShouldBeTrue();
    }

    [Fact]
    public void TruncateTraversal_WhenBudgetExactlyFits_ShouldReturnTheOriginalNodesWithoutOmissions()
    {
        TraversalNode[] nodes = [Node("root", 0, "second", "first"), Node("first", 1), Node("second", 1)];

        var result = TokenBudgetTruncator.TruncateTraversal(nodes, 30, _ => 10);

        result.Kept.ShouldBeSameAs(nodes);
        result.Omitted.ShouldBe(0);
        result.EstimatedTokensTotal.ShouldBe(30);
        result.OmittedReason.ShouldBe(OmittedReason.None);
        result.PrimaryPathIntact.ShouldBeTrue();
    }

    private static TraversalNode Node(string id, int hopDistance, params string[] connectedIds)
        => WithEdges(id, hopDistance, connectedIds.Select(connectedId => Edge(connectedId, EdgeType.CausedBy)).ToArray());

    private static TraversalEdgeInfo Edge(string connectedId, EdgeType edgeType, float confidence = 1, string direction = "outgoing")
        => new(edgeType, confidence, EdgeOrigin.Explicit, connectedId, direction);

    private static TraversalNode WithEdges(string id, int hopDistance, params TraversalEdgeInfo[] edges)
        => new(
            id,
            $"content for {id}",
            $"file:///{id}.txt",
            SourceType.File,
            DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            hopDistance,
            edges);
}
