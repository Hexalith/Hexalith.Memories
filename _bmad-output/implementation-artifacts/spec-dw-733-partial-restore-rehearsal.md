---
title: 'Rehearse recovery of a partially written restore for DW-733'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Rehearse an existing restore workflow recovering from an interruption after at least one durable write while its staging lease is held. Use a disposable live tenant and the existing same-operation retry path. Record the observed scope and safe operator action in the recovery runbook.

Given a matching clean live target and distinct control tenant, when the initial activity writes part of the target and is interrupted, then prove a partial end state before retry. Given the same workflow can retry under its original lease, when the injected condition is removed, then the expected target payload, indexes and graph recover and the control tenant is unaffected. Preserve the stop conditions for a distinct new restore and an erased origin.

</frozen-after-approval>

## Implementation Notes

- The existing restore fidelity test runs the normal path and an interruption path in the Docker-backed Aspire fixture. The interruption uses a tenant-local mandatory FalkorDB constraint for the exported `REFERENCES` edge. The pinned graph backend rejected that edge while allowing the preceding Redis and graph writes.
- After Dapr recorded `TaskFailed`, the fixture checked the original workflow input, the matching Redis staging lease, the staging start marker, and committed case and memory-unit hashes. The target had no `REFERENCES` edge or semantic vectors at the observation point. The test removes the constraint only after those checks.
- The original workflow completed. Exact case and member hashes, syntactic hashes, graph edges, vector bytes, and keys returned from both Redis search indexes matched the source snapshot. The fixture also observed `RESTORE_TARGET_NOT_CLEAN` on a subsequent distinct upload to the populated target.
- An unresolved tenant graph-write ownership entry remained after completion and lease cleanup. That record can block tenant erasure, so the runbook requires ownership settlement and recovery-owner approval before Production intake. The rehearsal covers data-plane convergence on a live disposable tenant. It retains the existing clean-target and erasure stop conditions.
- The Debug source-reference build passed with zero warnings and errors using `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/isolated/artifacts" -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0` under `run-with-temp`. The extra directory depth and links to the solution, deploy, and source paths preserve the Aspire test runner's repository-relative project discovery.
- On the isolated Debug `Hexalith.Memories.Server.Tests.dll`, `dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -method '*OperationalRunbookSetTests.BackupRecoveryRunbooks_EnforceExecutableRecoveryContracts'` passed one runbook check. A separate invocation of the same assembly with `-class '*RestoreImportRetryTests'` passed all nine REST restore retry cases. Both runs had zero failures and skips.
- Remediation runtime checklist applicability is N/A for a test and runbook change.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant restore staging and lease, Redis syntactic and semantic index reads, FalkorDB edge persistence, and adjacent control tenant contents.
**Tests:** `BackupRestoreFidelityIntegrationTests.ExportThenImport_RestoresEveryHashAndEdge`.
**Command:** `ArtifactsPath="$TMPDIR/isolated/artifacts" UseHexalithProjectReferences=true DiffEngine_Disabled=true dotnet exec "$TMPDIR/isolated/artifacts/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class '*BackupRestoreFidelityIntegrationTests'`.
**Result:** Both live cases passed with zero failures or skips. The normal and interrupted restores recovered the target indexes and expected data. The interrupted run left the independent tenant's case hash, memory hash, graph edges, vector bytes and both Redis index key sets unchanged. The retained operation record belonged to the target.

