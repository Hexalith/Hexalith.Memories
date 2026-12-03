---
title: 'Reconcile orphan natural-language semantic indexes periodically for DW-214'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Find natural-language semantic indexes orphaned between server restarts. Keep the existing startup sweep and recheck each exact canonical tenant index under Redis atomicity before dropping it. Preserve raw siblings, active aliases, active migration and recovery state, staging indexes and source documents. Retain the hosted-service enable switch and make failed passes retry without crashing the host.

</frozen-after-approval>

## Implementation Notes

- Remediation runtime checklist categories 3 and 4 apply. Verify that a stale listing cannot remove a candidate after live raw provisioning or migration admission, and that maintenance preserves every staging index, guarded marker and control tenant record.
- The hosted service starts with a sweep, then waits 15 minutes after each completed or failed attempt. The injected clock controls that delay and cancellation stops maintenance. An abandoned client wait does not grant deletion authority: every admitted Redis script enforces the same checks.
- Provisioning creates the raw index and its active alias before the canonical natural-language index. The script rechecks the raw physical name, both active aliases, the tenant migration lock, and the active-marker key on the Redis primary. It treats only the exact Redis Stack unknown-index reply as absence. Any retained marker blocks cleanup regardless of shape or phase. An unrelated Redis error does not authorize removal. Only unbound, unmarked definitions qualify.
- The candidate must still be a physical hash index under the exact canonical tenant name, with the expected single key prefix. The operation removes the definition only. The canonical natural-language prefix also covers staging keys, so a DD drop would risk deleting staged or source documents. Explicit tenant deletion and compensation remain responsible for data deletion.
- Tenant isolation scope: physical index identity, the key-prefix boundary and migration/lease keys. `Sweep_RemovesOnlyTheOrphanIndexAndPreservesLiveAndForeignData` uses real Redis Stack. A second writer creates a raw index and separately acquires a migration lease and marker after discovery. It also substitutes a discovered physical name with an alias to another tenant. The test checks retained index definitions, both kinds of active alias, source and staging documents, malformed and terminal markers, and the control tenant after repeated sweeps. `Sweep_RefusesToDropWhenRedisRejectsFtInfo` checks fail-closed Redis permission handling.
- Live Redis Stack returned metadata text as RESP2 simple-string replies, represented by Redis Lua status tables. The guard accepts only known strings and status wrappers. The independent pinned-image probe executed the exact script, removed the canonical orphan definition and retained its staging hash.

## Verification

The checks used `run-with-temp` with a disposable checkout of `17e5f5ba080a28ee03aff90895b782a60fc896c9`, the exact root gitlinks and this item’s five code/test files. Both builds passed with zero warnings and errors.

- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true -v:minimal`
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true -v:minimal`
- `DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*OrphanSemanticIndexReconcilerTests" -class "*StartupWorkerDisableRegistrationTests"` passed 11 tests with no failures or skips.
- `DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class "*OrphanSemanticIndexReconcilerIntegrationTests"` passed both tests with no failures or skips. The fixture started and removed its own Redis Stack container. No deployed infrastructure was contacted.

## Review Triage Log

- High, patched. The raw prerequisites alone did not protect an index still serving the active natural-language alias during an asymmetric failure. The atomic recheck now preserves an index when either active alias resolves, even when no raw index exists.
- High, patched. A terminal-looking marker is not evidence that ownership or recovery is finished. Presence of any active-marker key or migration lock preserves the index without reading or interpreting its payload. The live test covers incomplete, wrong-type and terminal markers plus new migration admission after discovery.
- After both patches, the same exact isolated Debug build and runner commands passed again. Both builds had zero warnings/errors. All 11 unit/registration cases and both Redis Stack cases passed with no failures or skips. An independent exact-script run on the pinned disposable image likewise removed an unbound unmarked orphan and preserved both an NL-alias-only definition and a definition carrying a terminal marker.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-214-periodic-orphan-index-reconciliation.md`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Hosting/OrphanSemanticIndexReconciler.cs`
- `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs`
- `tests/Hexalith.Memories.IntegrationTests/Indexing/OrphanSemanticIndexReconcilerIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Hosting/OrphanSemanticIndexReconcilerTests.cs`
