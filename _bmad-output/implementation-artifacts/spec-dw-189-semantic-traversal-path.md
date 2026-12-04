---
title: 'Prefer semantic edges in the budgeted traversal path for DW-189'
type: 'feature'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

DW-189 was deferred until traversal edge weights were available. The current Server maps the persisted edge type and confidence to `TraversalEdgeInfo`, but its token-budget truncator keeps the first shortest route to the deepest node, even when an equally short causal route is available.

Keep the existing root and deepest-node selection and the shortest-hop guarantee. Among equal-hop routes to that target, prefer more `CausedBy` edges, then more `CorrelatedWith` edges, then higher summed normalized in-range confidence. Keep the existing discovery order for exact score ties. Ignore missing neighbors and unusable confidence without breaking the existing disconnected fallback, budget behavior, or output order. Leave wire contracts, unbudgeted results, and the compatibility transports unchanged. Prove the preference with a tight-budget diamond and regressions for shortest paths, confidence, exact ties and a cyclic or disconnected graph. Record the focused verification in the DW-189 ledger entry.

</frozen-after-approval>

## Implementation Notes

- The Server calculates shortest distances to reachable nodes, then scores the best suffix per node in reverse breadth-first order. Among equal-hop paths to the existing deepest target, the score compares counts of causal and correlation edges, then sums confidence in the closed interval [0, 1]. Exact score ties retain the first full path in the original adjacency discovery order, including when a later parallel edge supplies a neighbor's best score. Missing neighbors and a disconnected target retain their previous behavior, and incident edges remain traversable regardless of their direction label. The path search is linear in its node and edge counts and is bypassed entirely when no nodes need pruning.
- The new focused cases cover a causal diamond, correlation priority, a stronger full path behind a weaker first edge, shorter paths despite higher-scoring detours, summed and invalid confidence, converging and parallel-edge ties, a disconnected first deepest node with a reachable equally deep node, and unchanged exact-fit and unbudgeted results.
- Remediation runtime checklist is not applicable. The change only chooses the protected path during in-memory response truncation.

Verification ran from the repository root in an isolated `run-with-temp bash -c` session.

```bash
dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/artifacts"
dotnet "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class Hexalith.Memories.Server.Tests.Search.TokenBudgetTruncatorTests -class Hexalith.Memories.Server.Tests.Graph.TraverseEndpointTokenBudgetTests
git diff --check
```

The original implementation failed 8 of 17 then-present truncator cases, including semantic ranking, invalid-confidence handling, and converging ties. The initial review version failed the parallel-edge and exact-fit regressions, with 2 failures among 21 truncator cases. The final focused Debug build had zero warnings or errors, and all 25 selected tests passed with no skips. The whitespace check passed.

## Review Triage Log

- Low, rejected. The confidence sum is a double-based score over float input. The reviewer demonstrated a rounding difference with quantities below normal confidence resolution. The implementation preserves discovery order for exact computed score ties, and arbitrary-precision arithmetic would add cost to every scored edge.
- Medium, patched. Parallel edges now use the original neighbor discovery position for a score tie, even when a later edge gives that neighbor its best score. The regression failed before the patch and passed afterward.
- Low, patched. The DW-189 ledger row records its disposition and links this verification.
- Low, patched. The deepest-node regression now makes the second equally deep candidate reachable so choosing it would fail the root-only assertion.
- Low, patched. A confidence regression now distinguishes summing both edges from picking the path with the higher minimum confidence.
- Low, patched. An exact or larger budget no longer requires path ranking or pruning. The exact-fit regression failed before the patch and passed afterward.
- Maybe-false, rejected as out of scope. An upstream non-finite value could still be unrepresentable in JSON if a supported writer persisted one and that edge reached the response. Review did not establish that path. The truncator ignores such confidence for scoring and does not change retained edge payloads, wire contracts or serialization.

The independent Release run of `TokenBudgetTruncatorTests`, `TraverseEndpointTokenBudgetTests` and `SearchEndpointTokenBudgetTests` passed all 32 cases with no failures or skips.

`dotnet build Hexalith.Memories.slnx --configuration Release -m:2 -v:minimal` passed with no warnings or errors. `bash tools/test.sh --configuration Release --no-build --filter "Category!=Integration"` passed 6,114 cases across nine unit and contract projects with no skips. A separate Release solution build with the repository-pinned Builds catalog `fa2ee2f2b4cb4eefa64f240882b6bdec83689c7c` imported from a disposable workspace also passed without warnings or errors, and its 32 focused tests passed. The original Builds checkout was not changed.

