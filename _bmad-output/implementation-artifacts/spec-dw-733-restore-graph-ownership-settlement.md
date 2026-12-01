---
title: 'Settle the rolled-back restore graph write from the DW-733 follow-up'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
---

<frozen-after-approval reason="human-owned intent">

## Intent

The DW-733 restore rehearsal observed a FalkorDB mandatory relationship constraint rejection. The failed command left a write-authority record that survived a successful retry and could block tenant erasure. Settle the record for the single restore-edge command when the backend explicitly reports this atomic rollback. Keep the error visible to the workflow so its existing retry can run.

Given a restore with the live constraint in place, when FalkorDB rejects the edge and Dapr records the activity failure, then that invocation's ownership is settled and the edge is absent. Given the same restore retries after removal of the constraint, when it completes under the original workflow, then the expected data and indexes recover. Unrelated ownership records and tenant contents remain intact, and timeouts, lost replies, and other ambiguous outcomes retain their erasure protection.

</frozen-after-approval>

## File Scope

### Allowed files for this story

- `_bmad-output/implementation-artifacts/deferred-work.md` — record the follow-up resolution.
- `_bmad-output/implementation-artifacts/spec-dw-733-restore-graph-ownership-settlement.md` — record intent, verification, and review.
- `docs/operations/backup-restore.md` — document the read-only settlement check.
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs` — scope rollback settlement to the restore-edge write.
- `src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs` — reuse the graph relationship label mapping.
- `src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs` — settle the exact confirmed operation.
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantIngestionLifecycleIntegrationTests.cs` — verify retention and erasure fencing for unconfirmed operations.
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.cs` — verify same-workflow recovery and isolation against live backends.

## Implementation Notes

- The original DW-733 rehearsal observed an operation that survived verified data recovery. The updated live test checks that the rejected attempt settles its own record, preserves an independent record, and still converges through the original workflow. Control-tenant snapshots provide the isolation checks.
- The runtime checklist applies to owner-checked cleanup. Narrow the new settlement to one restore-edge write and require proof of both its own operation removal and unrelated ownership preservation. Exercise refusal for an unresolved operation after the erasure fence closes.
- Only the exported-edge `GRAPH.QUERY` opts into classifying the mandatory relationship property rejection. The Redis server error must name the same case-sensitive FalkorDB relationship and a nonempty single-line property. The activity removes its exact operation ID and propagates the graph error to Dapr. If Redis reports a settlement failure, the activity preserves both errors. Older opaque records, non-opt-in graph commands, and unconfirmed outcomes retain the existing erasure protection. Explicit graph ACL denial still uses the existing settlement path.
- Disposable probes on the AppHost FalkorDB 4.16.7 digest `4b7c79901ad409a39655f049b772adbc499b92ee2e01db80c3502572444df84d` and Production FalkorDB 4.12.0 digest `7927eb194df0fadf70e2deb6c20c8178743ec92aacd739c790f8a35ce5dee613` reported the same mandatory relationship error. A query that set an existing node property before attempting the invalid edge left the original property and zero edges on both pins. A compliant retry updated the property and created exactly one edge. The upstream query executor rolls back before replying with the error. [FalkorDB 4.16.7](https://github.com/FalkorDB/FalkorDB/blob/v4.16.7/src/commands/cmd_query.c#L229-L267) [FalkorDB 4.12.0](https://github.com/FalkorDB/FalkorDB/blob/v4.12.0/src/commands/cmd_query.c#L228-L264)
- Both Debug source-reference builds passed with zero warnings and errors under `run-with-temp`. The builds used `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -c Debug -m:1 --artifacts-path "$ArtifactsPath" -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0 -v:m` and the same command with `tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj`. In the disposable wrapper the repository paths needed by the test runners were linked under `$TMPDIR` and `$TMPDIR/isolated`. `ArtifactsPath=$TMPDIR/isolated/artifacts`, `UseHexalithProjectReferences=true`, `MinVerVersionOverride=1.0.0`, and `DiffEngine_Disabled=true` were exported for execution.
- On the integration assembly, `dotnet exec "$ArtifactsPath/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -method '*GraphFailureRetainsDurableRepairAndAllGraphCallersFailClosedUntilRestartRepair'` passed 1 test and verified the existing ACL behavior. On the Server assembly, `dotnet exec "$ArtifactsPath/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class '*RestoreDataPlaneActivityTests'` passed 11 tests. The same assembly with `-class '*OperationalRunbookSetTests'` passed 10 tests. All reported zero failures and skips.
- The runbook's read-only Redis command passed `bash -n` after extraction. On disposable Production-pinned Redis Stack 7.4.0-v8, `redis-cli -e --no-auth-warning --raw SCARD "$1"` returned 0 for an absent set and 1 for a populated set without removing its member. A wrong-type key returned a nonzero exit. The command was verified in disposable infrastructure.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-scoped restore graph writes and ownership settlement, unrelated write authority, persisted case and memory-unit hashes, graph edges, vector bytes, both Redis indexes, and the tenant erasure fence.
**Tests:** `BackupRestoreFidelityIntegrationTests.ExportThenImport_RestoresEveryHashAndEdge`, `TenantIngestionLifecycleIntegrationTests.UnconfirmedGraphWriteKeepsOwnershipAndBlocksErasure`, `TenantIngestionLifecycleIntegrationTests.CallerCancellationRetainsOwnershipAfterTheDispatchedWriteCompletesLate`, and `TenantIngestionLifecycleIntegrationTests.RestoreRollbackSettlementFailurePreservesBothErrorsAndUnresolvedOwnership`.
**Command:** `dotnet exec "$ArtifactsPath/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class '*BackupRestoreFidelityIntegrationTests'`. The same assembly ran separately with `-method '*UnconfirmedGraphWriteKeepsOwnershipAndBlocksErasure'`, `-method '*CallerCancellationRetainsOwnershipAfterTheDispatchedWriteCompletesLate'`, and `-method '*RestoreRollbackSettlementFailurePreservesBothErrorsAndUnresolvedOwnership'`.
**Result:** Both live restore cases passed. In the interrupted run, Dapr history recorded `TaskFailed`, and the worker log identified the exact mandatory relationship rejection for that workflow instance and activity. The rejected edge was absent, and the bounded observation and final read both found only the independent operation. The original workflow completed and restored the expected data and indexes, while the separate control tenant's persisted data and indexes matched its pre-restore snapshots. The other three commands passed 6, 1, and 1 tests. They verified that timeouts, lost replies, mismatched and malformed errors, a non-opt-in matching error, a reply arriving after caller cancellation, and a failed settlement retain authority. Purge refused while unresolved, and the fence blocked another graph dispatch. All reported zero failures and skips.

## Review Triage Log

- Medium. A Redis settlement failure could hide the confirmed graph rejection. The narrowed restore path preserves both errors. An injected Redis failure retained the exact authority record and blocked erasure.
- Medium. A generic failed task could satisfy the previous assertion. The live test now requires the worker's typed rejection for the same workflow instance and restore activity in addition to the durable failure event.
- Medium. An automatic retry can temporarily register another invocation. The test allows a bounded observation window and requires the independently seeded record to be the only remaining operation before removing the constraint.
- Medium. The initial cancellation check supplied a pre-faulted task. The live Redis test cancels after dispatch and proves that a later acknowledgement still leaves ownership unresolved.
- Medium. A matching error from an ordinary graph command could be treated as a confirmed restore outcome if the opt-in guard regressed. The new non-opt-in test verifies that the exact error leaves the fence in force.
- Low. The runbook now includes a read-only count of the exact tenant's ownership set and names the escalation conditions.
- Low. The implementation note now distinguishes the original rehearsal's retained record from the updated test's settlement assertion.
