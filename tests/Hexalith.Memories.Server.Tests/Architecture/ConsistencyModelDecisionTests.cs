// <copyright file="ConsistencyModelDecisionTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

using System.IO;
using System.Text.RegularExpressions;

using Shouldly;

/// <summary>
/// Preserves the EventStore mutation boundary and the operator guide for rebuildable projections.
/// </summary>
public sealed partial class ConsistencyModelDecisionTests
{
    [Fact]
    public void ConsistencyGuide_DistinguishesCurrentRepairInputFromTargetSourceOfTruth()
    {
        string consistency = NormalizeWhitespace(ReadRepoFile("docs", "dev", "consistency.md"));

        consistency.ShouldContain(
            "Story 21.2 routes case, annotation, memory-unit deletion, and case deletion mutations through a durable EventStore command boundary before projection fan-out",
            Case.Sensitive,
            "The operator guide must describe the post-21.2 durable write boundary.");
        consistency.ShouldContain(
            "The EventStore command/event stream is the authoritative write record for these domain mutations",
            Case.Sensitive,
            "The operator guide must state the EventStore source-of-truth rule.");
        consistency.ShouldContain(
            "Redis case hashes, RediSearch syntactic memory-unit hashes, Redis Vector entries, FalkorDB nodes/edges, case activity streams, and tenant registry/read records are projections/read models",
            Case.Sensitive,
            "The operator guide must identify every backend/read surface as rebuildable.");
        consistency.ShouldContain(
            "The syntactic hash `{tenantId}:mu:{memoryUnitId}` remains the operational input for the existing consistency repair workflow",
            Case.Sensitive,
            "The operator guide must keep current repair workflow behavior separate from source-of-truth semantics.");
        consistency.ShouldNotContain(
            "authoritative syntactic record",
            Case.Sensitive,
            "The operator guide must not keep stale wording that treats syntactic hashes as the target authoritative source.");
        consistency.ShouldNotContain(
            "Until Story 21.2 changes the mutation path",
            Case.Sensitive,
            "The operator guide must not retain pre-implementation transitional wording after Story 21.2.");
    }

    /// <summary>
    /// Story 21.2 code guard: `CaseService` mutations must stay routed through the EventStore
    /// command boundary plus workflow-owned projection fan-out. Reintroducing the pre-21.2 direct
    /// multi-backend write helpers would silently revert audit finding A3.
    /// </summary>
    [Fact]
    public void CaseServiceMutations_RouteThroughEventStoreCommandBoundary()
    {
        string source = ReadRepoFile("src", "Hexalith.Memories.Server", "Cases", "CaseService.cs");

        Regex.Matches(source, @"_commandStore\.AcceptAsync\(").Count.ShouldBeGreaterThanOrEqualTo(
            4,
            "Case create, annotation, memory-unit deletion, and case deletion must each accept an EventStore command before projection fan-out.");
        Regex.Matches(source, @"_projectionWorkflowScheduler\.ScheduleAsync\(").Count.ShouldBeGreaterThanOrEqualTo(
            4,
            "Each accepted mutation command must schedule its workflow-owned projection fan-out.");
        source.ShouldNotContain(
            "DeleteMemoryUnitKeepingHashForRetryAsync",
            Case.Sensitive,
            "The pre-21.2 direct multi-backend delete helper must not be reintroduced as authoritative persistence.");
        source.ShouldNotContain(
            "DeleteMemoryUnitKeepingGraphForRetryAsync",
            Case.Sensitive,
            "The pre-21.2 direct multi-backend delete helper must not be reintroduced as authoritative persistence.");
    }

    private static string ReadRepoFile(params string[] segments)
    {
        string path = Path.Combine([ResolveRepoRoot(), .. segments]);
        File.Exists(path).ShouldBeTrue($"Required repository file not found at {path}");
        return File.ReadAllText(path);
    }

    private static string ResolveRepoRoot()
    {
        string candidate = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            if (File.Exists(Path.Combine(candidate, "Hexalith.Memories.slnx")))
            {
                return candidate;
            }

            candidate = Path.GetFullPath(Path.Combine(candidate, ".."));
        }

        return AppContext.BaseDirectory;
    }

    private static string NormalizeWhitespace(string value)
        => WhitespaceRegex().Replace(value, " ");

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}
