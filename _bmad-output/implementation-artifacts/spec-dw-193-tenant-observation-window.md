---
title: 'Configure per-tenant handler observation windows for DW-193'
type: 'feature'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Let operators override the 24-hour handler observation window by tenant. Apply the same effective window to registry summaries and mismatch reports while keeping tenant observations discoverable and erasable throughout physical retention. Retain the current behavior when no override is supplied.

</frozen-after-approval>

## Implementation Notes

- `EventStoreIntegration:Routing:ObservationWindowHoursByTenant` accepts exact tenant ids and whole-hour values between 1 and 24, including an explicit 24. A tenant without an override still uses 24 hours. The validator checks malformed values rather than treating them as missing. Both handler diagnostics use this single resolver.
- The original 9.3 story records a 2× retention margin and the store already uses 48 hours for observations, memberships and indexes. Keep identical writes and cap the selectable read window at 24 hours. Varying shared index TTL with a decreasing override could expire purge enumeration before eligible aggregate data from a previous longer write. No migration or backfill is needed.
- Remediation runtime checklist is not applicable. Neither workflow dispatch nor cleanup, deduplication, or migration behavior changed.

## Verification

The EventStore and Server xUnit assemblies were built individually from an isolated DW-193-only snapshot under `run-with-temp` with `MinVerVersionOverride=1.0.0`.

```bash
dotnet build tests/Hexalith.Memories.EventStore.Tests/Hexalith.Memories.EventStore.Tests.csproj -c Debug -m:1 -v:q -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/dw193"
dotnet exec "$TMPDIR/dw193/bin/Hexalith.Memories.EventStore.Tests/debug/Hexalith.Memories.EventStore.Tests.dll" -class "*.TenantEventRoutingOptionsValidatorTests" -class "*.DaprObservedEventTypeStoreTests"
dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 -v:q -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/dw193"
dotnet exec "$TMPDIR/dw193/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.HandlerObservationWindowEndpointTests" -class "*.HandlerRegistryServiceTests" -class "*.HandlerMismatchDetectorTests"
```

The EventStore build passed with zero warnings and errors. All 53 selected cases passed with no skips after review. The fake-clock storage-boundary case checks that a 4h read window hides an observation at 8h, while the observation and all three index/membership records still exist at 47h and expire at 48h. Options-registration tests exercise malformed JSON shapes, ASCII-only parsing, reload validation and legal numeric tenant IDs.

The Server build passed with zero warnings and errors. All 44 selected cases passed, with no skips.

## Cross-Tenant Negative Evidence

**Surfaces:** Handler listings and tenant-scoped mismatch diagnostics, including request-to-observation-store tenant selection.

**Tests:** `HandlerObservationWindowEndpointTests.HandlerEndpoints_UseExactTenantWindowsAndRefuseUnregisteredTenantBeforeReading`.

**Command:** `dotnet exec "$TMPDIR/dw193/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.HandlerObservationWindowEndpointTests" -class "*.HandlerRegistryServiceTests" -class "*.HandlerMismatchDetectorTests"`.

**Result:** An unregistered tenant with a configured override received 404 before any observation-store call for that tenant. The 4h tenant's 8h-old event was absent from its report and registry row, while an independent tenant's corresponding event remained visible with the 24h default. Both endpoint requests reached the store only with the expected tenant and effective window.

## Review Triage Log

- Medium, patched. Registration now validates the effective configuration hierarchy on startup and reload. Root scalars, nested children and non-scalar tenant values no longer disappear silently during binding. Flattened arrays of scalars and numeric tenant maps are equivalent to the provider, so valid numeric ids remain supported and that provider limitation is documented.
- Low, patched. A NUL suffix or non-ASCII digit cannot pass the scalar parser, even if the underlying integer parser would accept that representation.
- Low, patched. The publisher troubleshooting guidance now refers to the tenant's configured window.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-193-tenant-observation-window.md`
- `docs/dev/eventstore-integration.md`
- `src/Hexalith.Memories.EventStore/EventStoreIntegrationServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.EventStore/IObservedEventTypeStore.cs`
- `src/Hexalith.Memories.EventStore/TenantEventRoutingOptions.cs`
- `src/Hexalith.Memories.EventStore/TenantEventRoutingOptionsValidator.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs`
- `src/Hexalith.Memories.Server/Handlers/HandlerMismatchDetector.cs`
- `src/Hexalith.Memories.Server/Handlers/HandlerRegistryService.cs`
- `tests/Hexalith.Memories.EventStore.Tests/DaprObservedEventTypeStoreTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/TenantEventRoutingOptionsValidatorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Handlers/HandlerObservationWindowEndpointTests.cs`
