---
title: 'Use UTC minute buckets for rolling handler observation counts in DW-205'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Replace lifetime occurrence totals in handler diagnostics with rolling counts for the selected observation window. Count only known time-bucketed observations, preserve the exact last-seen cutoff and tenant and route boundaries, and keep the existing persistence and purge keys.

</frozen-after-approval>

## Implementation Notes

- Read exactly the configured number of UTC minute buckets, including the current partial minute. A 24-hour query reads 1,440 buckets. An occurrence in the oldest partial minute stops contributing to the count up to a minute ahead of its exact last-seen expiry. The last-seen cutoff remains inclusive and uses the reported Unix millisecond timestamp.
- The writer rejects future timestamps and records within the existing maximum window. The sparse history prunes expired buckets when its counter is written. Reads filter buckets without refreshing physical retention. The time bound does not change observation, membership or index keys.
- Old counter payloads retain the serialized cumulative count and exact last-seen fields for older readers. New readers ignore legacy time-unattributed totals, and legacy rows may have a zero rolling count while retaining recent last-seen evidence. Old writers can remove the additional history on update. Allow one complete selected window after all writers have upgraded before treating the new rolling count as a full-window measurement.
- Bucket histories are stored on attributed and unattributed portions of the existing dictionary entry. The tenant-wide rolling total sums those disjoint entries and does not store a second copy of the bucket history. The handler subscription health still recognizes an exact last-seen row with zero known occurrences.
- Remediation runtime checklist is not applicable to a cleanup or migration change. The new histories remain embedded in the same keys covered by the existing purge. The live test proves all selected-tenant data is removed without altering the control tenant.

## Review Triage Log

- Medium, patched. Aggregate reads can await a newer valid commit. Reads now sample the clock after each aggregate's state arrives instead of keeping a reference taken before those reads. The tenant-wide and route views of one aggregate share a clock reference without buffering every aggregate's raw history. Interleaved-clock tests cover both read paths.
- Medium, patched. Each conditional-save attempt now samples the merge clock after reading its current state. A newer legitimate bucket cannot be dropped as a future observation merely because it was committed during a retry. If the original observation has left the supported time range while waiting, the retry does not mutate or refresh stored state.
- Low, patched. Fractional-minute windows exposed through the store interface cannot include the earlier part of a cutoff minute. A 90-second regression test exercises this without changing the configured whole-hour behavior.

## Verification

The EventStore, Server and Integration projects were built individually in Debug with source
references under `run-with-temp`, `MinVerVersionOverride=1.0.0` and `--artifacts-path "$TMPDIR/dw205"`.
All three builds had zero warnings/errors. The final focused run passed 45 EventStore cases,
49 Server cases and one live Dapr/Redis case without failures or skips.

```bash
dotnet exec "$TMPDIR/dw205/bin/Hexalith.Memories.EventStore.Tests/debug/Hexalith.Memories.EventStore.Tests.dll" -class "*.ObservationMinuteBucketsTests" -class "*.DaprObservedEventTypeStoreTests" -class "*.DaprRoutedObservationTests"
dotnet exec "$TMPDIR/dw205/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.HandlerRegistryServiceTests" -class "*.HandlerMismatchDetectorTests" -class "*.HandlerObservationWindowEndpointTests"
dotnet exec "$TMPDIR/dw205/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class "*.DaprRollingObservationTests"
```

The broad Release run exposed an inconsistent clock in the purge fixture. The observation store used a
frozen clock, but both seeds used the wall clock and were correctly refused as future observations.
The fixture now uses one clock, asserts that each tenant's observation is discoverable before purge,
and verifies the exact control row survives. The production guard is unchanged.

```bash
run-with-temp bash -c '
set -eu
MinVerVersionOverride=1.0.0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 -v:q -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/dw205"
dotnet exec "$TMPDIR/dw205/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.DeleteTenantDataKeysActivityTests"
'
```

The focused follow-up build had zero warnings/errors and all seven selected tests passed without skips.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-scoped event observation dictionaries and independent route buckets.

**Tests:** `DaprRollingObservationTests.RollingCounts_PersistIndependentlyAndDoNotInventLegacyOrFutureOccurrences`.

**Command:** `dotnet exec "$TMPDIR/dw205/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class "*.DaprRollingObservationTests"`.

**Result:** The real Dapr Redis store persisted scoped minute counts, and a fresh reader selected only
its own tenant's counts for the same prefix. Purging that tenant removed its observation state
while leaving the other tenant's persisted value unchanged. An expired counting bucket did not
hide a real last-seen timestamp still inside the exact cutoff.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-205-rolling-observation-counts.md`
- `docs/dev/eventstore-integration.md`
- `src/Hexalith.Memories.EventStore/DaprObservedEventTypeStore.cs`
- `src/Hexalith.Memories.EventStore/IObservedEventTypeStore.cs`
- `src/Hexalith.Memories.EventStore/ObservationMinuteBuckets.cs`
- `src/Hexalith.Memories.EventStore/RoutedObservationSnapshot.cs`
- `src/Hexalith.Memories.EventStore/SourcePrefixObservationCounter.cs`
- `src/Hexalith.Memories.Server/Handlers/HandlerMismatchDetector.cs`
- `src/Hexalith.Memories.Server/Handlers/HandlerRegistryService.cs`
- `tests/Hexalith.Memories.EventStore.Tests/DaprObservedEventTypeStoreTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/DaprRoutedObservationTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/ObservationMinuteBucketsTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprRollingObservationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/DeleteTenantDataKeysActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Handlers/HandlerRegistryServiceTests.cs`
