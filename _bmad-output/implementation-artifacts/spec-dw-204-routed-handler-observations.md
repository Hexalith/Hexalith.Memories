---
title: 'Attribute handler observations to the matched configured source for DW-204'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Count accepted events under the exact configured prefix selected by the longest-prefix router. Handler registrations and mismatches must distinguish routes owned by the same tenant, without saving incoming CloudEvent sources, crediting old unattributed observations to a route, or inferring staleness when available observations cannot establish it. Keep tenant-wide observation totals, keys, expiry, and deletion behavior compatible with existing state and consumers.

</frozen-after-approval>

## Implementation Notes

- The router attaches the exact winning configuration key to each accepted route, including cached-case, curated-event and persisted-case paths. Telemetry uses that result instead of reading routing options again. The old telemetry overload and the old observation-store interface still work without route attribution.
- The existing Dapr aggregate counter gains an optional, case-insensitive route breakdown. Index, membership, TTL, compare-and-set, and tenant purge keys are unchanged. Only the configured prefix is persisted. Each event's prefix breakdown retains up to 256 entries and prunes entries outside the existing 48-hour retention on write. Overflow and old optional-field-free values are unattributed, not guessed from an aggregate name. Older writers in a rolling rollout can overwrite optional attribution with old-format values without affecting tenant totals. This change does not convert the existing last-seen counts to exact rolling occurrence counts.
- Handler registrations count only their own matched prefix. A tenant-wide observation still establishes subscription traffic during startup. Missing attribution suppresses a per-prefix stale inference, while version and projection-binding diagnostics keep their tenant-wide inputs. For observations with known prefixes, the detector checks whether the exact route still belongs to the tenant instead of comparing the route text to the aggregate name. Older unattached observations retain the documented aggregate-name heuristic.
- Remediation runtime checklist: no workflow dispatch, migration, or key-set change. Subcount retention is scoped to the same tenant aggregate and ETag compare-and-set; see the independent purge-boundary test below.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-scoped event observation values and handler routing/diagnostics. Attribution cannot move an observation to another tenant, and no new observation key namespace is introduced.

**Tests:** `TenantEventRouterTests.ResolveAsync_LongestPrefixWins`, `TenantEventRouterTests.ResolveAsync_CachedCaseDoesNotReuseAnotherMatchedPrefix`, `HandlerMismatchDetectorTests.RoutedObservation_UsesConfiguredPrefixAndOnlyProvesStalenessWhenAttributionIsComplete`, and `DaprStateStoreLiveSidecarTests.RoutedObservations_ArePersistedPerPrefixAndPurgedOnlyForTheirTenant`.

**Command:** `env -u DAPR_API_TOKEN -u APP_API_TOKEN dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -method "*.DaprStateStoreLiveSidecarTests.RoutedObservations_ArePersistedPerPrefixAndPurgedOnlyForTheirTenant"`

**Result:** The live Dapr and Redis test passed. The same event type persisted distinct counters for two prefixes under the selected tenant, and the same prefix under an independent control tenant remained unchanged after the selected tenant's state key and routed rows were purged.

## Verification

An isolated `run-with-temp` checkout with only the DW-193 prerequisite and DW-204 files overlaid passed `dotnet build Hexalith.Memories.slnx -c Debug -m:1 -v:minimal --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true` with zero warnings and errors. The direct EventStore xUnit runner selected `TenantEventRouterTests`, `EventIngestionServiceTests`, `DaprRoutedObservationTests`, and `DaprObservedEventTypeStoreTests` and passed 73 tests. The direct Server runner selected `EventIngestionTelemetryAdapterTests`, `HandlerRegistryServiceTests`, `HandlerMismatchDetectorTests`, and `HandlerObservationWindowEndpointTests` and passed 58 tests. The live sidecar method above passed one test. No selected tests failed or skipped.

After the review patches, the same commands ran against a fresh isolated checkout of `bcdc155840a93e61714aa14b060d17f3611c17d6` with only the final DW-204 source and test paths overlaid. The Debug source-reference solution build passed with zero warnings and errors. The EventStore runner passed 77 tests, the Server runner passed 59, and the live Dapr/Redis method passed one. None failed or skipped.

## Review Triage Log

- Medium, patched. The routed snapshot checks the written index against discovered membership before inferring route staleness. A capped or missing discovery index leaves coverage incomplete without reading excluded observation keys or hiding attributed traffic that was found.
- Medium, patched. Only unattributed pre-format and compatibility-store rows can use the historical name heuristic. Explicitly unscoped or prefix-cap-overflow rows contribute to tenant totals without a speculative unhandled warning.
- Medium, patched. Prune expired prefix fields on any write to the shared aggregate value, including for quiet event types that otherwise inherit the renewed key TTL. Keep the existing tenant counter and preserve the modern format after pruning the final optional route.
- Low, patched. The curated path now verifies the longest configured match, an independent broad-prefix control, and telemetry attribution with the intentionally empty case. The legacy resolver still emits telemetry when no matched prefix is available.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-204-routed-handler-observations.md`
- `docs/dev/eventstore-integration.md`
- `src/Hexalith.Memories.EventStore/DaprObservedEventTypeStore.cs`
- `src/Hexalith.Memories.EventStore/EventIngestionService.cs`
- `src/Hexalith.Memories.EventStore/IEventIngestionTelemetry.cs`
- `src/Hexalith.Memories.EventStore/IRoutedObservedEventTypeStore.cs`
- `src/Hexalith.Memories.EventStore/RoutedObservationSnapshot.cs`
- `src/Hexalith.Memories.EventStore/RoutedObservedEventType.cs`
- `src/Hexalith.Memories.EventStore/SourcePrefixObservationCounter.cs`
- `src/Hexalith.Memories.EventStore/TenantEventRoute.cs`
- `src/Hexalith.Memories.EventStore/TenantEventRouter.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventIngestionTelemetryAdapter.cs`
- `src/Hexalith.Memories.Server/Handlers/HandlerMismatchDetector.cs`
- `src/Hexalith.Memories.Server/Handlers/HandlerObservationReader.cs`
- `src/Hexalith.Memories.Server/Handlers/HandlerRegistryService.cs`
- `tests/Hexalith.Memories.EventStore.Tests/DaprRoutedObservationTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/EventIngestionServiceTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/TenantEventRouterTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprStateStoreLiveSidecarTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventIngestionTelemetryAdapterTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Handlers/HandlerMismatchDetectorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Handlers/HandlerObservationWindowEndpointTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Handlers/HandlerRegistryServiceTests.cs`
