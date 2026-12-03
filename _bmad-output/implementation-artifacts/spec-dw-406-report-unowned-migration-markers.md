---
title: 'DW-406 — Alert on unowned active embedding migration markers'
type: 'feature'
created: '2026-12-03'
status: 'done'
route: 'dispatch'
baseline_commit: '505bcc79a610209d8ff12e0aa071477d8f4dcae0'
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** A failed embedding migration can leave a protective marker active after its owner lease disappears. Waiting for an ingest failure gives operators no reliable indication that the existing recovery path is needed.

**Approach:** Observe the current marker and lease together during existing routine tenant telemetry and emit a machine-readable warning when an active marker has no matching lease. Document the alert and the existing owner-checked recovery options. Keep the marker non-expiring and do not clear it automatically.

## Boundaries & Constraints

- Read only the intended tenant's existing active marker and owner lease from the authoritative Redis primary in one observation. A missing marker, a verified terminal marker, and a matching lease are not the orphan alert. Unreadable/corrupt state is not healthy or safe to clear, and diagnostics must never include raw owner IDs, credentials or arbitrary persisted values.
- Do not add a CLI, default expiry, migration workflow, production monitoring deployment or manual mutating Redis instructions. Use the existing owner-checked resume, abort and rollback commands for the same tenant and target. Deliver the automated emitted signal and an operator-readable alert rule or exact selector; do not claim remote delivery to an undeployed operator paging system.
- Keep tenant enumeration, telemetry failures and warning repetition bounded. A per-tenant observation failure must not suppress existing metrics or another tenant's signal.

</frozen-after-approval>

## Code Map

- Server migration `EmbeddingMigrationMarkerReader.GetActiveMarkerKey`, its active/verified-terminal predicate, and `RedisEmbeddingMigrationStore.GetLockKey` are the authoritative keys and dispositions. Reuse rather than duplicate their naming.
- Server `Telemetry/EmbeddingMigrationMarkerMonitor.cs` runs from the production server's hosted service registrations, independent of gauge refresh and scraping. It enrolls at most 16 tenants per existing registry page at startup and on 30-second ticks, advances past a failed page after a two-second deadline, and only probes active tenants. Server Program and the gauge cache are unchanged.
- `docs/operations/embedding-providers.md` and `docs/operations/monitoring-alerting-thresholds.md` own operator guidance. Existing Redis migration integration fixtures can verify persisted end state.

## Tasks & Acceptance

- Given a matching lease or verified terminal marker, when an active tenant is inspected, then no orphan event fires. Given valid active state and missing, expired or foreign owner lease, then a recognizable tenant-scoped signal fires without mutating either key.
- Given two tenants and a corrupt/failed check for one, when telemetry refreshes, then there is no misleading healthy result, the other tenant remains independently observable, and existing metrics keep working. Given handoff or recovery, warning cadence is bounded and matching-state observation does not report an orphan.
- Document which status warrants investigation and the existing verified recovery commands. Provide runnable scoped tests for expiry, owner mismatch, terminal and cross-tenant noninterference.

## Implementation Notes

- Historical marker no-TTL choice is preserved. DW-402's verified abort/rollback commands are the current narrow reuse pattern. This is authorized proactive hardening and does not claim a production escalation was observed.
- Remediation-runtime behavior is read-only. No registration of a workflow/activity or migration, deletion, compensation, or rollback mutation is introduced; still attach exact scoped marker noninterference evidence.
- The working deferred ledger and archive contain unrelated user edits. Don't edit them, stage, or commit in the implementation agent. Sibling agents own disjoint retry and event code; use isolated builds and `run-with-temp` for disposable work. If an authoritative observation or usable signal cannot be completed, report that exact limit.
- The monitor emits `7610` for an unowned active marker, `7611` for unverified state, and `7612` for a failed tenant enrollment page. Tenant warnings are limited to once per event and tenant per server process in five minutes. Oversized state, an unknown marker phase, invalid owner encoding, and a persistent lock are unverified rather than permission to recover. The observation checks only the bounded canonical marker fields, verifies a positive Redis lease TTL before comparing owners, and compares owner bytes within the primary read script.
- The two existing keys must support one primary-side observation (standalone Redis or co-located Cluster keys). A Cluster `CROSSSLOT` rejection is unverified and is never retried as independent reads. The focused fixture is standalone Redis Stack. No production cluster, remote alert delivery, or paging was exercised or deployed.

## Focused Verification

On 2026-12-03, an isolated `run-with-temp` checkout built the focused integration project with zero warnings or errors and ran 16 cases with zero failures or skips:

```bash
dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -m:1
dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -class '*EmbeddingMigrationMarkerMonitorIntegrationTests' -showLiveOutput
```

The cases cover the production hosted registration with no scrapes, the startup page deadline and continuation at the 30-second tick, corrupt-marker and other-tenant isolation, real lease expiry and two-owner handoff, missing and terminal markers, both owners on persistent locks, unknown status, malformed UTF-8 owner bytes, distinct valid Unicode owners, oversized marker fields and leases, and the five-minute warning boundary. The Redis fixture asserts persisted marker contents, lock values and expiry, and noninterference with inactive or unenrolled tenants.

## Review Disposition

- Replaced the scrape-triggered check with an independent hosted worker so a stale gauge snapshot or idle server cannot suppress a migration event. The production registration and failed page continuation are covered without a meter reader.
- Bounded the primary-side lookup before materializing values. Unknown phases, invalid bytes and non-expiring leases report unverified state rather than a healthy or recoverable marker. Exact owner matching is server-side, within one script.
- The handoff test asserts the observed result across a real Redis transaction. Its scheduling does not force overlap inside an individual Redis command. The primary's atomic script provides that read boundary.
- The broad Server run found that the new worker could populate the Dapr call history used by request-only endpoint assertions. Those test hosts now remove the exact observer registration through their existing isolation helper. Request assertions, production registration, and the worker's dedicated integration tests remain unchanged. The four targeted endpoint class filters passed 139 cases after the fix, including all 31 previous failures.

## Cross-Tenant Negative Evidence

**Surfaces:** Enrolled tenant registry paging, tenant-scoped Redis migration marker and lease observations, and their structured warning payloads.

**Tests:** `EmbeddingMigrationMarkerMonitorIntegrationTests.HostedProbeUsesProductionRegistrationWithoutScrapesAndSkipsTimedOutPage` and `EmbeddingMigrationMarkerMonitorIntegrationTests.ExpiryAndHandoffsWarnOnlyWithoutCurrentOwnerAndNeverChangeRedis`.

**Command:** `dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -class '*EmbeddingMigrationMarkerMonitorIntegrationTests' -showLiveOutput`.

**Result:** All 16 cases passed. A corrupt tenant produced a distinct unverified event without suppressing a second active tenant's unowned event. Inactive and unenrolled tenants produced neither event and their markers were unchanged. The production observer did not modify any observed marker, lease value or expiry.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-406-report-unowned-migration-markers.md`
- `docs/operations/embedding-providers.md`
- `docs/operations/monitoring-alerting-thresholds.md`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationLeaseObservation.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs`
- `src/Hexalith.Memories.Server/Telemetry/EmbeddingMigrationMarkerMonitor.cs`
- `tests/Hexalith.Memories.IntegrationTests/Migration/EmbeddingMigrationMarkerMonitorIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Migration/EmbeddingMigrationWarningCapture.cs`
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/HostedServiceTestIsolation.cs`
