// <copyright file="TokenBudgetTruncator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using Hexalith.Memories.Contracts.V1;
using PathScore = (int Causal, int Correlated, double Confidence);

/// <summary>Applies conservative token-budget truncation to ranked and traversal responses.</summary>
internal static class TokenBudgetTruncator
{
    /// <summary>
    /// Truncates ranked results by retaining the original rank order until the next item would exceed the budget.
    /// Negative estimator values are treated as zero to keep the helper robust against caller bugs.
    /// </summary>
    /// <typeparam name="T">The ranked item type.</typeparam>
    /// <param name="ranked">The ranked items, already sorted descending by relevance.</param>
    /// <param name="tokenBudget">The optional token budget. Null means no truncation.</param>
    /// <param name="tokenEstimator">Returns an estimated token cost for an item.</param>
    /// <returns>The kept items, omission count, pre-truncation estimate, and omission reason.</returns>
    public static (IReadOnlyList<T> Kept, int Omitted, long EstimatedTokensTotal, OmittedReason OmittedReason) TruncateByRank<T>(
        IReadOnlyList<T> ranked,
        int? tokenBudget,
        Func<T, int> tokenEstimator)
    {
        ArgumentNullException.ThrowIfNull(ranked);
        ArgumentNullException.ThrowIfNull(tokenEstimator);

        int[] estimates = ranked.Select(item => Math.Max(0, tokenEstimator(item))).ToArray();
        long estimatedTokensTotal = estimates.Sum(static estimate => (long)estimate);

        if (tokenBudget is null)
        {
            return (ranked, 0, estimatedTokensTotal, OmittedReason.None);
        }

        long budget = Math.Max(0, tokenBudget.Value);
        long runningTotal = 0;
        List<T> kept = [];

        for (int i = 0; i < ranked.Count; i++)
        {
            long nextTotal = runningTotal + estimates[i];
            if (nextTotal > budget)
            {
                break;
            }

            kept.Add(ranked[i]);
            runningTotal = nextTotal;
        }

        int omitted = ranked.Count - kept.Count;
        return (kept, omitted, estimatedTokensTotal, omitted > 0 ? OmittedReason.TokenBudget : OmittedReason.None);
    }

    /// <summary>
    /// Truncates traversal nodes by pruning leaf branches before the primary shortest path.
    /// When shortest paths tie in hop count, prefers causal edges, then correlation, then confidence.
    /// Negative estimator values are treated as zero to keep the helper robust against caller bugs.
    /// </summary>
    /// <param name="nodes">The traversal nodes.</param>
    /// <param name="tokenBudget">The optional token budget. Null means no truncation.</param>
    /// <param name="tokenEstimator">Returns an estimated token cost for a node.</param>
    /// <returns>The kept nodes, omission count, pre-truncation estimate, omission reason, and primary-path signal.</returns>
    public static (IReadOnlyList<TraversalNode> Kept, int Omitted, long EstimatedTokensTotal, OmittedReason OmittedReason, bool PrimaryPathIntact) TruncateTraversal(
        IReadOnlyList<TraversalNode> nodes,
        int? tokenBudget,
        Func<TraversalNode, int> tokenEstimator)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(tokenEstimator);

        int[] estimates = nodes.Select(node => Math.Max(0, tokenEstimator(node))).ToArray();
        long estimatedTokensTotal = estimates.Sum(static estimate => (long)estimate);

        long budget = Math.Max(0, tokenBudget.GetValueOrDefault());
        if (tokenBudget is null || estimatedTokensTotal <= budget)
        {
            return (nodes, 0, estimatedTokensTotal, OmittedReason.None, true);
        }

        HashSet<string> primaryPath = FindPrimaryPath(nodes);
        HashSet<string> retainedIds = nodes
            .Select(static node => node.MemoryUnitId)
            .ToHashSet(StringComparer.Ordinal);
        Dictionary<string, int> estimateByNodeId = nodes
            .Select((node, index) => new KeyValuePair<string, int>(node.MemoryUnitId, estimates[index]))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        long runningTotal = estimatedTokensTotal;
        bool primaryPathIntact = true;

        foreach (TraversalNode candidate in GetPruneOrder(nodes, primaryPath, prunePrimaryPath: false))
        {
            if (runningTotal <= budget)
            {
                break;
            }

            if (retainedIds.Remove(candidate.MemoryUnitId))
            {
                runningTotal -= estimateByNodeId[candidate.MemoryUnitId];
            }
        }

        foreach (TraversalNode candidate in GetPruneOrder(nodes, primaryPath, prunePrimaryPath: true))
        {
            if (runningTotal <= budget)
            {
                break;
            }

            if (retainedIds.Remove(candidate.MemoryUnitId))
            {
                runningTotal -= estimateByNodeId[candidate.MemoryUnitId];
                primaryPathIntact = false;
            }
        }

        List<TraversalNode> kept = nodes
            .Where(node => retainedIds.Contains(node.MemoryUnitId))
            .ToList();
        int omitted = nodes.Count - kept.Count;

        return (kept, omitted, estimatedTokensTotal, omitted > 0 ? OmittedReason.TokenBudget : OmittedReason.None, primaryPathIntact);
    }

    /// <summary>Estimates token count as <c>ceil(chars / 4) + overhead</c>.</summary>
    /// <param name="snippet">The content snippet to estimate.</param>
    /// <param name="overhead">The metadata overhead added per item.</param>
    /// <returns>The conservative token estimate.</returns>
    public static int EstimateTokensForSnippet(string? snippet, int overhead = 24)
        => checked((int)Math.Ceiling((snippet?.Length ?? 0) / 4d) + Math.Max(0, overhead));

    private static IEnumerable<TraversalNode> GetPruneOrder(
        IReadOnlyList<TraversalNode> nodes,
        HashSet<string> primaryPath,
        bool prunePrimaryPath)
        => nodes
            .Where(node => prunePrimaryPath == primaryPath.Contains(node.MemoryUnitId))
            .OrderByDescending(static node => node.HopDistance);

    private static HashSet<string> FindPrimaryPath(IReadOnlyList<TraversalNode> nodes)
    {
        if (nodes.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        TraversalNode root = nodes.MinBy(static node => node.HopDistance)!;
        TraversalNode deepest = nodes.MaxBy(static node => node.HopDistance)!;

        Dictionary<string, TraversalNode> byId = nodes.ToDictionary(static node => node.MemoryUnitId, StringComparer.Ordinal);
        Dictionary<string, int> depths = new(StringComparer.Ordinal) { [root.MemoryUnitId] = 0 };
        List<TraversalNode> discoveryOrder = [root];

        // Discover the shortest hop counts first. Edges remain incident adjacencies, regardless
        // of their direction label, just as in the original breadth-first traversal.
        for (int i = 0; i < discoveryOrder.Count; i++)
        {
            TraversalNode current = discoveryOrder[i];
            int depth = depths[current.MemoryUnitId];
            if (depths.TryGetValue(deepest.MemoryUnitId, out int endDepth) && depth == endDepth)
            {
                break;
            }

            foreach (TraversalEdgeInfo edge in current.Edges)
            {
                if (byId.TryGetValue(edge.ConnectedNodeId, out TraversalNode? next) && depths.TryAdd(next.MemoryUnitId, depth + 1))
                {
                    discoveryOrder.Add(next);
                }
            }
        }

        if (!depths.TryGetValue(deepest.MemoryUnitId, out int targetDepth))
        {
            return new HashSet<string>(StringComparer.Ordinal) { root.MemoryUnitId };
        }

        // Walk those layers backward to choose the best suffix per node instead of enumerating
        // paths. Resolve equal scores by first neighbor discovery, even when a later parallel
        // edge gives that neighbor its best score or independently discovered branches converge.
        Dictionary<string, (string? NextId, PathScore Score)> bestSuffixes = new(StringComparer.Ordinal)
        {
            [deepest.MemoryUnitId] = (null, default),
        };
        for (int i = discoveryOrder.Count - 1; i >= 0; i--)
        {
            TraversalNode current = discoveryOrder[i];
            int depth = depths[current.MemoryUnitId];
            if (depth >= targetDepth)
            {
                continue;
            }

            (string? NextId, PathScore Score) best = default;
            int bestNeighborIndex = int.MaxValue;
            Dictionary<string, int> firstNeighborIndices = new(StringComparer.Ordinal);
            foreach (TraversalEdgeInfo edge in current.Edges)
            {
                if (!bestSuffixes.TryGetValue(edge.ConnectedNodeId, out var suffix) || depths[edge.ConnectedNodeId] != depth + 1)
                {
                    continue;
                }

                if (!firstNeighborIndices.TryGetValue(edge.ConnectedNodeId, out int neighborIndex))
                {
                    neighborIndex = firstNeighborIndices.Count;
                    firstNeighborIndices.Add(edge.ConnectedNodeId, neighborIndex);
                }

                PathScore candidate = (
                    suffix.Score.Causal + (edge.EdgeType == EdgeType.CausedBy ? 1 : 0),
                    suffix.Score.Correlated + (edge.EdgeType == EdgeType.CorrelatedWith ? 1 : 0),
                    suffix.Score.Confidence + (edge.Confidence is >= 0 and <= 1 ? edge.Confidence : 0));
                int comparison = candidate.CompareTo(best.Score);
                if (best.NextId is null || comparison > 0 || (comparison == 0 && neighborIndex < bestNeighborIndex))
                {
                    best = (edge.ConnectedNodeId, candidate);
                    bestNeighborIndex = neighborIndex;
                }
            }

            if (best.NextId is not null)
            {
                bestSuffixes.Add(current.MemoryUnitId, best);
            }
        }

        HashSet<string> path = new(StringComparer.Ordinal);
        string? cursor = root.MemoryUnitId;
        while (cursor is not null)
        {
            _ = path.Add(cursor);
            cursor = bestSuffixes[cursor].NextId;
        }

        return path;
    }
}
