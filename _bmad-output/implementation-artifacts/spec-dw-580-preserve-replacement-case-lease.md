---
title: 'Preserve replacement case-creation leases for DW-580'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Prevent a late release of the Dapr-backed case-creation lease from deleting a replacement holder's active lease. Preserve the existing key, TTL, and case-map fast path. Keep the public release callback available for custom stores.

</frozen-after-approval>

## Implementation Notes

- The Redis Dapr state backend can reuse an ETag when an expired key is recreated, so a separate owner read and ETag delete is not an authoritative release. The built-in release does not mutate state and the physical TTL remains the only lease expiry. A published case mapping remains usable without acquiring this lease.
- The remediation runtime checklist applies to owner-checked cleanup. Exercise the original expiry, second holder's acquisition, first holder's late release, second holder and independent tenant still active, and acquisition after natural expiry.

## Verification

Final verification used a `run-with-temp` checkout at `c94ae6db77b0241eb14612850f69cfed53be02e3`, the recorded root gitlinks, and only the in-scope code, tests and docs. Both Debug source-reference builds passed with zero warnings and errors.

- `dotnet build tests/Hexalith.Memories.EventStore.Tests/Hexalith.Memories.EventStore.Tests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/dw580" -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0 -v:minimal`
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/dw580" -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0 -v:minimal`
- `DiffEngine_Disabled=true dotnet exec "$TMPDIR/dw580/bin/Hexalith.Memories.EventStore.Tests/debug/Hexalith.Memories.EventStore.Tests.dll" -class "*.DaprAggregateCaseMappingStoreTests" -class "*.TenantEventRouterTests"` passed all 49 selected unit cases with no failures or skips.
- `DiffEngine_Disabled=true dotnet exec "$TMPDIR/dw580/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -method "*.DaprCaseCreationLeaseTests.*" -method "*.DaprStateStoreLiveSidecarTests.AggregateCaseMapping_CreationLock_FirstWriteIsExclusiveAgainstLiveStatestore"` passed all 3 selected cases with no failures or skips against the fixture-owned Dapr sidecar and Redis.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-and-aggregate scoped case-creation leases in the built-in Dapr store.

**Tests:** `DaprAggregateCaseMappingStoreTests.CreationLock_LateReleaseDoesNotDeleteReplacementOrAnotherTenantsLease`, `DaprCaseCreationLeaseTests.LateRelease_PreservesReplacementAndForeignLeasesUntilExpiry`, and `DaprCaseCreationLeaseTests.FreshRouter_UsesDurableMappingAndWaitsForNaturalExpiryAfterDeletion`.

**Command:** The exact live-sidecar runner command above selects both integration cases.

**Result:** After the first lease naturally expired and a different store acquired the same key,
a late release from the first instance did not delete the replacement lease or the independently
held tenant lease. The live test read both persisted lock values, and a competitor could acquire
the replacement's key only after natural expiry while the independent tenant remained locked.
The routing case also proved a fresh router used the first persisted mapping with the lease still
held. After mapping deletion it waited for natural expiry, persisted the replacement through the
real Dapr state store, and left the foreign tenant mapping intact.

## Review Triage Log

- Medium, documented. Old handlers continue using the same key and can still release a replacement holder's lock in a mixed rollout or rollback. The runbook says to drain old in-flight attempts before relying on this protection.
- Medium, patched in documentation and verified in a routing regression. A fresh router with a published mapping bypasses a held lease. After the mapping is deleted, the same lease remains active until its bounded expiry. After expiry a replacement router can create and persist a new mapping. The retryable response while the key is held is unchanged.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-580-preserve-replacement-case-lease.md`
- `docs/operations/handler-case-creation-leases.md`
- `src/Hexalith.Memories.EventStore/DaprAggregateCaseMappingStore.cs`
- `src/Hexalith.Memories.EventStore/IAggregateCaseMappingStore.cs`
- `tests/Hexalith.Memories.EventStore.Tests/DaprAggregateCaseMappingStoreTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprCaseCreationLeaseTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprStateStoreLiveSidecarTests.cs`
