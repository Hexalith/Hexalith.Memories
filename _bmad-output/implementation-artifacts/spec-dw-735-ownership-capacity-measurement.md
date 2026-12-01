---
title: 'Measure per-tenant ingestion ownership for DW-735'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Measure the retained ingestion ownership boundary for initial and completed file sources using actual admission and cleanup code against disposable Redis. Document how many physical keys and ownership members exist, where admission refuses, and the difference between this measurement and the workload capacity claim.

Given repeatable file-source workloads, when ownership reaches the real capacity boundary, then the next admission is refused and does not add state. Given removal of the tested tenant, when its owned state is purged, then the relevant owned keys are removed, the existing fence remains and an independent tenant stays intact.

</frozen-after-approval>

## Implementation Notes


- The real source-admission path refused the 8,193rd source after 65,536 retained members
  and 8,192 physical keys. The admission-and-completion path refused the 7,282nd input
  after 65,529 retained members and 14,562 physical keys. The capacity runbook records
  the two measured shapes and their scope.
- Release IntegrationTests built with zero warnings and errors. The class passed both cases
  in 34.2 seconds using the standard Docker-backed RedisStack fixture pinned at
  `sha256:880df9c228597cb0d15b585f39a4327d6ee2d8b0d0f155e3f75dba9a761d4ec3`.
- Remediation runtime checklist is inapplicable because this change adds verification and
  documents the observed boundary.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant ownership admission, Redis key inventory and tenant purge.
**Tests:** `TenantIngestionOwnershipCapacityTests.CapacityRefusalAndPurge_PreserveMatchingOtherTenant`.
**Command:** `MEMORIES_TEST_OWNED_NATIVE=0 dotnet "$TMPDIR/dw735/bin/Hexalith.Memories.IntegrationTests/release/Hexalith.Memories.IntegrationTests.dll" -class Hexalith.Memories.IntegrationTests.Ingestion.TenantIngestionOwnershipCapacityTests`, after the Release build with private `--artifacts-path "$TMPDIR/dw735"` under `run-with-temp`.
**Result:** Two passed, zero failed or skipped. Overflow left no new source record or retained key. Purge removed every measured tenant key and retained the admission fence. The second tenant retained the identical source record, ownership set and physical keys for its matching source, case and unit.
