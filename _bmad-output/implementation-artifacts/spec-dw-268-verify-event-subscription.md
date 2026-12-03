---
title: 'DW-268 — Verify EventStore event subscription and restore replay'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'dispatch'
baseline_commit: '2373c18a95b0216d0e0adf929b25398fa9b0aa3d'
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Silent subscription-registration drift can leave an explicitly configured Memories event intake receiving nothing. The original deferred Tier-3 evidence also lacks a direct replay-after-restore and single-event freshness proof.

**Approach:** Fail early if configured programmatic intake does not expose the expected Dapr subscription. Extend the existing disposable Memories Aspire/Dapr integration lane to verify discovery, event freshness, and retained-history replay after a supported tenant data-plane restore.

## Boundaries & Constraints

- Keep intentionally disabled intake and declarative subscription mode supported. Preserve both env-based and configuration-only programmatic topic resolution. Do not introduce a new route, runtime fallback, cross-module publisher service, or new qualification claim for the excluded EventStore gateway.
- Use retained workflow and dedup state for the restore case, as specified by the original restore replay semantics. Do not claim dedup after losing either of those stores. No production cluster, credential, or data may be touched.
- Measure from real Dapr publication to tenant-scoped syntactic visibility on the same monotonic clock. Enforce P50 below 3 seconds and report the P95 observation against 5 seconds. Do not weaken the existing separate 5-second round-trip and 7-second dual-vector checks.

</frozen-after-approval>

## Code Map

- `AddMemoriesEventStoreIntegration.ResolveConfiguredTopic` normalizes configuration and mirrors it to the env consumed by the controller's Dapr `ITopicMetadata` before MVC expands it. Do not change that established precedence. `src/Hexalith.Memories.Server/Program.cs` owns the explicit map and declarative branch.
- Inspect real mapped endpoint metadata after controllers are mapped. Confirm one canonical GET discovery route, one intended POST event action, and exact unconditional Dapr pubsub/topic binding when opted in. Existing EventStore web factory/middleware-order tests can exercise real startup with a feature-provider fault fixture. Keep environment-coordinated tests serialized as applicable.
- Existing `EventIngestionPipelineIntegrationTests` has the live broker and monotonic fixture seam. `BackupRestoreFidelityIntegrationTests` demonstrates supported same-tenant export, exact projection wipe, and import. Use a disposable event tenant/fixture so the wipe cannot invalidate other tests.

## Tasks & Acceptance

- Given explicitly configured programmatic intake, when startup maps exact subscription metadata, then real `GET /dapr/subscribe` exposes the configured component, topic and route. When metadata is missing, wrong or ambiguous, startup fails with a clear error. Disabled and declarative cases still start without that programmatic binding.
- Given a real Dapr broker and provisioned tenant, when single events are published and searched, then the documented freshness measurements and end-to-end search hit are verified. Preserve distinct existing SLOs.
- Given a published event and a same-tenant backup, when the supported restore rebuilds the exact data-plane projection while keeping dedup and Dapr history, then publishing the exact same event again is identified as a duplicate and produces no additional canonical rows or workflow. A distinct event must still appear. Assert the original persisted identity and independent tenant isolation instead of counting mock calls.

## Implementation Notes

- Story 9.1 is historical-reference-only. The empty-discovery guard applied to unintended empty programmatic intake, not the current documented off/declarative modes. DW-733 supports a retained-dedup restore and does not prove a stronger lost-history guarantee.
- The runtime checklist applies to dispatch and scoped restore verification, not to any new persistence protocol. Run focused unit and live proofs before claiming completion. The previous transient AppHost startup failure passed on a focused rerun.
- The working ledger and archive contain unrelated user changes. Do not edit them, stage, or commit in the implementation agent. Parent owns commits. Coordinate full build jobs with the DW-206 worker, which is editing disjoint Actor/NaturalLanguage sources. Use `run-with-temp` for disposable jobs.

## Implementation evidence

- Startup verifies the actual Dapr SDK discovery endpoint and MVC `OnEvent` method, exact advertised literals, anonymous access, unconditional host/method matching, and the single-event metadata contract. An earlier route that matches the real request template and its inbound parameter constraints is rejected. Unrelated paths, incompatible constraints and methods, and ordinary later fallbacks remain valid.
- Both new broker proofs run in `Hexalith.Memories.Integration.NightlyTests` with `Category=IntegrationSlow`. The fast and nightly restore classes share data-plane helpers only. The existing two fast backup fidelity theory rows are not linked to or repeated in the nightly assembly.
- The freshness proof verified the exact live discovery payload first, then measured 20 sequential publications to tenant- and subject-filtered syntactic visibility on `Stopwatch` at a fixed 50 ms poll cadence. P50 was **340.5 ms** (required <3 s), P95 was **413.6 ms** (observed below 5 s), and max was **477.2 ms**. Unfiltered diagnostics are read only if a sample times out. The preexisting five-second round-trip and seven-second raw/NL dual-vector checks are unchanged and passed their focused pre-review runs.
- Restore compared the original canonical fields (not the operational `publicationVisible` flag) and exact graph node/relationship rows, retaining parallel relationships in the sorted comparison. Replay then proved full restored-row equality, unchanged dedup identity and Dapr workflow history/instance IDs, a successful distinct event, and unchanged independent tenant state. Exact Redis stream ID and CloudEvent ID correlate the duplicate response in the pinned Dapr 1.19.1 sidecar. This verifies classification, not broker acknowledgement. Memories’ existing application-specific status continues to be retried by that sidecar. No ACK protocol, logging, lost-state guarantee, or EventStore gateway qualification was added.

### Reproduce the focused verification

Run these repository-relative commands from a disposable checkout under `run-with-temp`. The isolated proof used baseline `2373c18a95b0216d0e0adf929b25398fa9b0aa3d` plus only DW-268 changes, the workspace's Builds `Props` catalog and direct EventStore reference for AppHost model discovery, and `MinVerVersionOverride=1.0.0` for the archived checkout. The three Debug builds passed with zero warnings and errors.

```bash
server=tests/Hexalith.Memories.Server.Tests
nightly=tests/Hexalith.Memories.Integration.NightlyTests
fast=tests/Hexalith.Memories.IntegrationTests

dotnet build "$server/Hexalith.Memories.Server.Tests.csproj" -m:1
dotnet "$server/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll" \
  -class '*EventStoreSubscriptionStartupTests' -class '*MiddlewareOrderTests'

dotnet build "$nightly/Hexalith.Memories.Integration.NightlyTests.csproj" -m:1
dotnet "$nightly/bin/Debug/net11.0/Hexalith.Memories.Integration.NightlyTests.dll" \
  -list full -trait Category=IntegrationSlow \
  -method '*BrokerReplayAfterRestorePreservesTheOriginalUnitAndWorkflow' \
  -method '*SingleDaprEventsMeetSyntacticFreshnessMedian'
dotnet "$nightly/bin/Debug/net11.0/Hexalith.Memories.Integration.NightlyTests.dll" \
  -trait Category=IntegrationSlow -showLiveOutput \
  -method '*BrokerReplayAfterRestorePreservesTheOriginalUnitAndWorkflow' \
  -method '*SingleDaprEventsMeetSyntacticFreshnessMedian'

dotnet build "$fast/Hexalith.Memories.IntegrationTests.csproj" -m:1
dotnet "$fast/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll" \
  -class '*BackupRestoreFidelityIntegrationTests' -method '*ExportThenImport_RestoresEveryHashAndEdge'
```

Results were **35/35** Server startup and middleware cases, **2/2** discovered and executed nightly broker cases, and **2/2** existing fast backup fidelity theory cases. No case was skipped in these focused runs. Local logs are under `~/.local/state/hexalith/dw268/`.

## Review Triage Log

- High, fixed: Validate endpoint identity, exact casing, method and anonymous metadata. Sole wrong-route controls cover discovery and delivery separately.
- High, fixed: Reject matching-topic bulk mode for the single-event handler.
- Medium, fixed: Reject host-restricted routes and earlier matching inbound templates and constraints. Preserve ordinary fallback routing.
- Medium, fixed: Both new broker proofs run in the nightly slow lane and remain excluded from PR-fast. Existing fast backup cases are not duplicated by the nightly project.
- Medium, fixed: Use a short filtered-search poll for freshness. Fetch extra diagnostics only after the deadline, not at every miss.
- Medium, fixed: Check exact graph identity and edge multiplicity, not just distinct signatures, and keep the independent tenant control.
- Low, fixed: Pin the programmatic mode and expected component in startup tests and document the reproducible repository-relative commands.
- Medium, existing protocol seam: The pinned sidecar's evidence correlates the exact broker stream record and event ID to the application duplicate outcome. This test does not assert transport acknowledgement; a future acknowledgement redesign must preserve a corresponding causal observer.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-scoped event replay and exact restore projection and workflow ownership.

**Tests:** `BackupRestoreFidelityIntegrationTests.BrokerReplayAfterRestorePreservesTheOriginalUnitAndWorkflow`.

**Command:** `dotnet tests/Hexalith.Memories.Integration.NightlyTests/bin/Debug/net11.0/Hexalith.Memories.Integration.NightlyTests.dll -trait Category=IntegrationSlow -method '*BrokerReplayAfterRestorePreservesTheOriginalUnitAndWorkflow'`.

**Result:** The nightly broker replay and freshness selection passed both tests. Byte-identical redelivery did not add observations to the original tenant's restore projections or workflow history and did not mutate the independent control tenant's persisted hashes, indexed state, vectors or graph.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-268-verify-event-subscription.md`
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreSubscriptionStartup.cs`
- `src/Hexalith.Memories.Server/Program.cs`
- `tests/Hexalith.Memories.Integration.NightlyTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.Nightly.cs`
- `tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj`
- `tests/Hexalith.Memories.Integration.NightlyTests/Restore/BackupRestoreFidelityIntegrationTests.Nightly.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.Shared.cs`
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreSubscriptionFaultConvention.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreSubscriptionStartupTests.cs`
