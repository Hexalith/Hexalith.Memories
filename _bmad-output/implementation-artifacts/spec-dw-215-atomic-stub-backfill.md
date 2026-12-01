---
title: 'Make the graph stub backfill atomic for DW-215'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Commit the graph stub backfill and its completion marker in a single FalkorDB write. Preserve the existing migration ID, existing markers, and the eligibility rules for pre-9.2 memory units.

Given an unmarked graph, when the migration runs successfully, then eligible nodes and the marker commit together. Given a failure before commit, when the migration is retried, then it can finish without a partial prior update. Given a marked graph or a concurrent runner, when the migration runs, then completed work is retained and a second run reports no changes. Given two tenant graphs, when one migrates, then the other retains its state.

</frozen-after-approval>

## Implementation Notes

- `IsStubBackfillMigration.RunAsync` executes one write query on the selected tenant graph. A temporary unlabeled node acquires the writer lock before the marker read and is deleted within the query. Existing markers keep their original timestamps, and an empty graph receives its completion marker.
- The remediation runtime checklist applies to the graph migration marker and tenant-scoped state. The failure test makes a node update violate a live uniqueness constraint after the marker is claimed. It observes the original unit flags and absence of a marker, then drops the test constraint and verifies that retry persists both changes.
- Cross-tenant negative evidence covers the FalkorDB graph selector and its migration writes. `IsStubBackfillMigrationIntegrationTests.RunAsync_BackfillsEligibleNodesAndLeavesOtherTenantUntouched` seeds a legacy unit with the same ID in two graphs. The selected tenant receives its flag and marker. The foreign tenant retains an unset flag and no marker.
- Independent review reproduced a race on the production-pinned FalkorDB 4.12.0 image. Both queries could read the missing marker before the first write, reporting two completed runs. A marker-first `MERGE` also reproduced two completion events through competing clients. The updated regression starts two independent connections against 300,000 eligible nodes and verifies one completed run and one skip, with a single durable marker and no surviving temporary node.
- Ran `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --artifacts-path "$TMPDIR/dotnet" -m:1 -p:UseHexalithProjectReferences=true` under `run-with-temp`. The build completed with zero warnings and errors. Ran `dotnet "$TMPDIR/dotnet/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class Hexalith.Memories.IntegrationTests.Graph.IsStubBackfillMigrationIntegrationTests` first with `MEMORIES_TEST_OWNED_NATIVE=1` and `MEMORIES_TEST_FALKORDB_CONNECTION` set to the private loopback container of production digest `sha256:7927eb194df0fadf70e2deb6c20c8178743ec92aacd739c790f8a35ce5dee613`, then with the fixture's default digest `sha256:4b7c79901ad409a39655f049b772adbc499b92ee2e01db80c3502572444df84d`. Each run passed all five tests with zero skipped.

## Review Triage Log

- Patched the marker check to run under a graph writer lock after review reproduced two concurrent executions on the unmarked path.
- Patched the contention test to observe one completion, one already-ran event, and one retained marker.
- Verified all five cases on both the Production and development fixture digests.
- Patched the eligibility fixture to verify multiple legacy nodes and separately assert each persisted flag.
