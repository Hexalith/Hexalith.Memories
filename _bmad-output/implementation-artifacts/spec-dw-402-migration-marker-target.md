---
title: 'Keep embedding migration markers aligned with their target for DW-402'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

The Redis active embedding migration marker can retain a previous migration's target when an operator resumes a retained per-target run. The server then protects the wrong target and the completed marker records misleading diagnostics. Write the selected target with the resume and completion status while retaining the existing marker fields for compatibility.

Given two completed migrations for different targets on one tenant, when the operator resumes the first target, then the active guard admits that target and rejects the second. Given completion under the resumed lease, then both marker hashes record the resumed target and the active guard is released. Given a rival owner or a different tenant, completing the selected migration preserves its existing data and authority.

</frozen-after-approval>

## Implementation Notes

- `RedisEmbeddingMigrationStore` refreshes the active target provider, model and dimensions in the same Redis transaction as the resume or completion status. The per-target write keeps its historical target and rollback metadata. The existing active-marker shape stays readable by older tools and readers.
- The remediation runtime checklist applies to migration marker preservation and owner-checked writes. Resume and completion watch the lock owner and the retained target and version. Completion also verifies the active lease and deletes the lock in the same transaction. Both paths observe the result of each queued command.
- The Redis Stack regressions compare the full active and per-target hashes after refused completions with the wrong owner, version, provider/model or dimensions. A successor's lock and a separate tenant's marker and lease survive. The tests verify legacy stale-target completion, safe refusal of a non-hash active key and guard reconstruction from a retained target when the active key is absent.
- The target regression failed on the original code because the active guard still expected Google after the operator resumed the prior Ollama target. With the reviewed fix, the integration class passed all seven tests against the fixture's digest-pinned Redis Stack. The focused Server store class passed all ten tests. Both source-reference builds completed with zero warnings and errors. The test runs had zero skips.

```bash
run-with-temp bash -c '
  set -e
  dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --artifacts-path "$TMPDIR/dotnet" -m:1 -p:UseHexalithProjectReferences=true
  dotnet "$TMPDIR/dotnet/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class Hexalith.Memories.IntegrationTests.Migration.EmbeddingVectorMigrationRedisIntegrationTests
  dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --artifacts-path "$TMPDIR/dotnet" -m:1 -p:UseHexalithProjectReferences=true
  dotnet "$TMPDIR/dotnet/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.RedisEmbeddingMigrationStoreTests"
'
```

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-scoped Redis embedding migration markers and locks.
**Tests:** `ResumeEarlierTarget_RepublishesItsGuardAndCompletionWithoutChangingOtherMarkers`.
**Command:** The Redis integration command above.
**Result:** The other tenant's marker and lease stayed intact. Rejected completions preserved both selected marker hashes and the successor's lock.

## Review Triage Log

- Patched the target and generation checks. A completion with mismatched dimensions, target, or version now fails before either marker changes.
- Patched ownership checks and lock release. Resume and completion condition their transaction on the lock owner. Completion releases that lock in the transaction.
- Patched the two changed write paths to validate their destinations and observe transaction command results. Existing general marker writes remain a separate corruption-handling issue.
- Rated the separate staging-name observation low. The active guard reads the target tuple and rollback reads the selected per-target history. Correcting historical staging diagnostics would expand the fields this item republishes.
- Patched the regression to compare both full hashes and the lease immediately after refusals.
- Synchronized the ledger and spec after final verification.
