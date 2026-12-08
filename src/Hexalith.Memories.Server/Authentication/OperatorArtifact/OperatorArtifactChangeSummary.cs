// <copyright file="OperatorArtifactChangeSummary.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Collections.Immutable;

/// <summary>
/// Redacted, deterministically sorted diff of workload, human operator, and pub/sub channel-route
/// mappings between two revisions of the AD-5 operator identity artifact. Contains zero secret values.
/// </summary>
/// <param name="AddedWorkloads">Ordinal-sorted workload app IDs added in the new revision.</param>
/// <param name="RemovedWorkloads">Ordinal-sorted workload app IDs removed in the new revision.</param>
/// <param name="ModifiedWorkloads">Ordinal-sorted workload app IDs whose mapping or lifecycle operations changed.</param>
/// <param name="AddedHumanOperators">Ordinal-sorted human operator <c>{Issuer}|{Subject}</c> keys added in the new revision.</param>
/// <param name="RemovedHumanOperators">Ordinal-sorted human operator <c>{Issuer}|{Subject}</c> keys removed in the new revision.</param>
/// <param name="ModifiedHumanOperators">Ordinal-sorted human operator <c>{Issuer}|{Subject}</c> keys whose mapping or lifecycle operations changed.</param>
/// <param name="AddedChannelRoutes">Ordinal-sorted pub/sub route keys added in the new revision.</param>
/// <param name="RemovedChannelRoutes">Ordinal-sorted pub/sub route keys removed in the new revision.</param>
/// <param name="ModifiedChannelRoutes">Ordinal-sorted pub/sub route keys whose candidate tenant changed.</param>
public sealed record OperatorArtifactChangeSummary(
    IReadOnlyList<string> AddedWorkloads,
    IReadOnlyList<string> RemovedWorkloads,
    IReadOnlyList<string> ModifiedWorkloads,
    IReadOnlyList<string> AddedHumanOperators,
    IReadOnlyList<string> RemovedHumanOperators,
    IReadOnlyList<string> ModifiedHumanOperators,
    IReadOnlyList<string> AddedChannelRoutes,
    IReadOnlyList<string> RemovedChannelRoutes,
    IReadOnlyList<string> ModifiedChannelRoutes)
{
    /// <summary>Computes a deterministic, redacted diff between <paramref name="previous"/> and <paramref name="next"/>.</summary>
    /// <param name="previous">The prior artifact revision, or <see langword="null"/> for an initial revision.</param>
    /// <param name="next">The newly published validated artifact revision.</param>
    /// <returns>The ordinal-sorted <see cref="OperatorArtifactChangeSummary"/>.</returns>
    public static OperatorArtifactChangeSummary Compute(
        OperatorIdentityArtifact? previous,
        OperatorIdentityArtifact next)
    {
        ArgumentNullException.ThrowIfNull(next);

        (ImmutableArray<string> addedWorkloads, ImmutableArray<string> removedWorkloads, ImmutableArray<string> modifiedWorkloads) =
            DiffWorkloads(previous?.Workloads ?? [], next.Workloads ?? []);

        (ImmutableArray<string> addedHumans, ImmutableArray<string> removedHumans, ImmutableArray<string> modifiedHumans) =
            DiffHumanOperators(previous?.HumanOperators ?? [], next.HumanOperators ?? []);

        (ImmutableArray<string> addedRoutes, ImmutableArray<string> removedRoutes, ImmutableArray<string> modifiedRoutes) =
            DiffChannelRoutes(previous?.ChannelRoutes ?? [], next.ChannelRoutes ?? []);

        return new OperatorArtifactChangeSummary(
            addedWorkloads,
            removedWorkloads,
            modifiedWorkloads,
            addedHumans,
            removedHumans,
            modifiedHumans,
            addedRoutes,
            removedRoutes,
            modifiedRoutes);
    }

    private static (ImmutableArray<string> Added, ImmutableArray<string> Removed, ImmutableArray<string> Modified) DiffWorkloads(
        IReadOnlyList<OperatorWorkloadEntry> previous,
        IReadOnlyList<OperatorWorkloadEntry> next)
    {
        var prevMap = previous.ToDictionary(static e => e.AppId, StringComparer.Ordinal);
        var nextMap = next.ToDictionary(static e => e.AppId, StringComparer.Ordinal);

        var added = new List<string>();
        var removed = new List<string>();
        var modified = new List<string>();

        foreach (KeyValuePair<string, OperatorWorkloadEntry> kv in nextMap)
        {
            if (!prevMap.TryGetValue(kv.Key, out OperatorWorkloadEntry? prevEntry))
            {
                added.Add(kv.Key);
            }
            else if (!WorkloadEquals(prevEntry, kv.Value))
            {
                modified.Add(kv.Key);
            }
        }

        foreach (string prevKey in prevMap.Keys)
        {
            if (!nextMap.ContainsKey(prevKey))
            {
                removed.Add(prevKey);
            }
        }

        added.Sort(StringComparer.Ordinal);
        removed.Sort(StringComparer.Ordinal);
        modified.Sort(StringComparer.Ordinal);
        return ([.. added], [.. removed], [.. modified]);
    }

    private static (ImmutableArray<string> Added, ImmutableArray<string> Removed, ImmutableArray<string> Modified) DiffHumanOperators(
        IReadOnlyList<OperatorHumanPrincipalEntry> previous,
        IReadOnlyList<OperatorHumanPrincipalEntry> next)
    {
        var prevMap = previous.ToDictionary(static e => e.ToIdentity());
        var nextMap = next.ToDictionary(static e => e.ToIdentity());

        var added = new List<string>();
        var removed = new List<string>();
        var modified = new List<string>();

        foreach (KeyValuePair<OperatorPrincipalIdentity, OperatorHumanPrincipalEntry> kv in nextMap)
        {
            if (!prevMap.TryGetValue(kv.Key, out OperatorHumanPrincipalEntry? prevEntry))
            {
                added.Add(kv.Key.ToDisplayKey());
            }
            else if (!HumanOperatorEquals(prevEntry, kv.Value))
            {
                modified.Add(kv.Key.ToDisplayKey());
            }
        }

        foreach (OperatorPrincipalIdentity prevKey in prevMap.Keys)
        {
            if (!nextMap.ContainsKey(prevKey))
            {
                removed.Add(prevKey.ToDisplayKey());
            }
        }

        added.Sort(StringComparer.Ordinal);
        removed.Sort(StringComparer.Ordinal);
        modified.Sort(StringComparer.Ordinal);
        return ([.. added], [.. removed], [.. modified]);
    }

    private static (ImmutableArray<string> Added, ImmutableArray<string> Removed, ImmutableArray<string> Modified) DiffChannelRoutes(
        IReadOnlyList<PubSubChannelRouteEntry> previous,
        IReadOnlyList<PubSubChannelRouteEntry> next)
    {
        var prevMap = previous.ToDictionary(static e => e.ToKey());
        var nextMap = next.ToDictionary(static e => e.ToKey());

        var added = new List<string>();
        var removed = new List<string>();
        var modified = new List<string>();

        foreach (KeyValuePair<PubSubChannelRouteKey, PubSubChannelRouteEntry> kv in nextMap)
        {
            if (!prevMap.TryGetValue(kv.Key, out PubSubChannelRouteEntry? prevEntry))
            {
                added.Add(kv.Key.ToDisplayKey());
            }
            else if (!string.Equals(prevEntry.CandidateTenantId, kv.Value.CandidateTenantId, StringComparison.Ordinal))
            {
                modified.Add(kv.Key.ToDisplayKey());
            }
        }

        foreach (PubSubChannelRouteKey prevKey in prevMap.Keys)
        {
            if (!nextMap.ContainsKey(prevKey))
            {
                removed.Add(prevKey.ToDisplayKey());
            }
        }

        added.Sort(StringComparer.Ordinal);
        removed.Sort(StringComparer.Ordinal);
        modified.Sort(StringComparer.Ordinal);
        return ([.. added], [.. removed], [.. modified]);
    }

    private static bool WorkloadEquals(OperatorWorkloadEntry left, OperatorWorkloadEntry right)
        => string.Equals(left.CanonicalPrincipal, right.CanonicalPrincipal, StringComparison.Ordinal)
            && left.OperatorScoped == right.OperatorScoped
            && OperationsEqual(left.AllowedLifecycleOperations, right.AllowedLifecycleOperations);

    private static bool HumanOperatorEquals(OperatorHumanPrincipalEntry left, OperatorHumanPrincipalEntry right)
        => string.Equals(left.CanonicalPrincipal, right.CanonicalPrincipal, StringComparison.Ordinal)
            && left.OperatorScoped == right.OperatorScoped
            && OperationsEqual(left.AllowedLifecycleOperations, right.AllowedLifecycleOperations);

    private static bool OperationsEqual(
        IReadOnlyList<OperatorLifecycleOperation>? left,
        IReadOnlyList<OperatorLifecycleOperation>? right)
    {
        IReadOnlyList<OperatorLifecycleOperation> normalizedLeft = left ?? [];
        IReadOnlyList<OperatorLifecycleOperation> normalizedRight = right ?? [];
        if (normalizedLeft.Count != normalizedRight.Count)
        {
            return false;
        }

        var leftSet = new HashSet<OperatorLifecycleOperation>(normalizedLeft);
        return leftSet.SetEquals(normalizedRight);
    }
}
