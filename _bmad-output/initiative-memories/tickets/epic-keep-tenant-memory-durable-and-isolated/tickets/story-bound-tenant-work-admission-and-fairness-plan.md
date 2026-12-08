---
title: 'Bound tenant work admission and fairness'
type: feature
ticket: '28'
created: '2026-12-08'
status: in-progress
baseline_revision: '526b54ff354b7f06c961f32464a84759c1fc0220'
route: full
route_source: auto
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
context:
  - AGENTS.md
  - _bmad/custom/story-scope-guard.md
  - _bmad/custom/story-phase-ledger.md
  - _bmad/custom/epic-ac-verification.md
  - _bmad/custom/remediation-runtime-checklist.md
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
  - docs/dev/ingestion-workflow-determinism.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R2, R13 (FR8, FR69; NFR5, NFR13, NFR22; AD-18).

**Problem:** Request, extraction, and provider limits do not provide a common, durable admission budget or a mixed-load fairness measure.

**Approach:** Bound pending and running work at tenant and deployment level, protect interactive capacity, and demonstrate the policy on the product paths in a reproducible three-tenant run.

## Boundaries & Constraints

**Always:** Authorize before admission; use trusted tenant identity, separate tenant/global quota owners, reference-only durable scheduling records, and tenant-scoped provider ceilings. Keep EventStore authoritative and Dapr Workflow responsible for orchestration and retry. Publish safe timing without tenant data, credentials, or query text.

**Never:** Narrow admitted search or persist request-bound queries for deferred execution. Do not change lifecycle permits (34.13), authoritative repair (34.30) or replay (34.31), tenant storage capacity (34.58), or Epic 35 qualification. Do not change the V1 response schema.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- | --- |
| R2 | Pending saturation | 1,000 pending units for a tenant or 10,000 deployment-wide by default | First excess unit refused within 1 s with retry guidance; admitted identities retained | A repeat of an accepted identity does not take another slot |
| R2 | Capacity opens | Non-empty eligible queue under mixed priority | Admission within 5 s; tenant and global running ceilings hold | Busy synchronous query refused before fan-out with retry guidance |
| R2 | Interrupted handoff | Accepted unit plus ambiguous dispatch, restart, or duplicate delivery | Recover the same unit or retain an actionable, visible failure; reconcile owned capacity only | No silent loss, duplicate accepted operation, or foreign release |
| R13 | Provider 429 | Valid seconds or HTTP-date, including restart and another tenant under load | Persist the effective not-before, wait on a workflow timer, never call the provider early, resume within 5 s when eligible | A shorter later response cannot shorten a live cooldown |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` registers Server options, actors, and workflow activities. `Ingestion/PerTenantConcurrencyGate.cs` is subordinate extraction/fetch protection, not durable work admission.
- `src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs` has the authorized pre-fan-out seam. `Ingestion/V1IngestionAcceptanceCoordinator.cs` and `Ingestion/DaprIngestionWorkflowScheduler.cs` own EventStore acceptance and captured Dapr dispatch respectively.
- `src/Hexalith.Memories.Server/Ingestion/DirectoryIngestionService.cs`, `Workflows/ConsistencyRepairWorkflow.cs`, `Workflows/RestoreWorkflow.cs`, and `Migration/EmbeddingVectorMigrationService.cs` own existing batch/repair/recovery/migration fan-out; workflow-relative paths are under the same Server root.
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` already waits durably for provider 429s. `Ingestion/EmbeddingProviderTransport.cs`, `Ingestion/EmbeddingRateLimitRetryAfter.cs`, and `Actors/RateLimiterLogic.cs` currently clip waits or overwrite cooldowns. Both embedding activities report 429 feedback.

## Tasks & Acceptance

**Execution:**

- [ ] `src/Hexalith.Memories.Server/Admission/` and `src/Hexalith.Memories.Server/appsettings.json` — add validated admission options, tenant queue/slot and separate deployment quota ownership, and replay-safe dispatch/reconciliation. First prove one single-ingest unit from reserve through EventStore acceptance and Dapr completion. Cover interruption at reserve/accept/schedule/release and duplicate or foreign ownership; do not repurpose the existing preflight store as authority.
- [ ] Connect `SearchEndpoints.cs` before backend fan-out, `V1IngestionAcceptanceCoordinator.cs` before irreversible acceptance, and the batch/repair/recovery/migration boundaries in the Code Map before per-unit dispatch. Preserve scheduling, status, dry-run, and retry semantics. Audit scheduler bypasses and demonstrate separate cap-plus-one cases for interactive, batch, repair, recovery, and migration.
- [ ] `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` and the embedding seams above — preserve provider deadlines (no early rounding or clipping), hold durable waits, and emit retry/deadline state through authorized operational evidence. Keep workflow replay compatibility and prove real runtime registration/dispatch and observed child outcomes where changed.
- [ ] `tests/Hexalith.Memories.Server.Tests/Admission/`, `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantWorkAdmissionIntegrationTests.cs`, and `docs/operations/rate-limiting.md` — prove the matrix in deterministic tests and real Dapr. Reuse the live ingestion fixture, scripted 429 test, and repair/directory drivers. Document one rerunnable command and packet, the effective settings, and safe refusal/reconciliation guidance. Update `docs/operations/route-surface.md` for any HTTP behavior changes.

**Acceptance Criteria:**

- R2: WHEN ten A query clients run a fixed syntactic/semantic/hybrid sequence, B offers 120 ingests/min of at most 10 KB, and C starts with 300 repair units plus separately counted batch pressure over ten measured minutes, the packet shall show tenant/class outcomes, queue waits and peak occupancy, more than 1,000 B completions, and at least 250 distinct C repairs.
- R2: WHEN A runs the matched solo profile, the packet shall report p95 and mixed/solo ratios for syntactic, semantic, and hybrid search separately. Pin the 10,000-unit query corpus, hardware and query sequence, report refusals separately, and show the applicable PRD targets without claiming Epic 35 qualification.
- R13: WHEN each supported provider is simulated under concurrent work and saturation with a restart during its wait, the packet shall reconcile accepted identities to terminal or explicitly outstanding outcomes and include the durable timer, not-before, and observed retry time.

## Implementation Notes

## Plan Change Log

- 2026-12-08 — no plan → draft. Ticket 34.28 resolved to v7 entry 28; source and discovery evidence below. The v6 tracker remains read-only.
- 2026-12-08 — draft → ready-for-dev. Maintainer approved and requested implementation in the active session; scope is frozen above, with the create-story baseline below.
- 2026-12-08 — ready-for-dev → in-progress. Starting approved implementation against the same source revision and Release discovery baseline; the joined plan is the only pre-existing delta.

## Review Triage Log

## Design Notes

Count pending units, not HTTP batch requests. Keep live queries request-bound and use the same policy for quota inspection without storing query material. Keep background headroom bounded so interactive work can progress and rotate capacity among eligible tenants. Declare running ceilings in validated settings and pin the effective ceilings, API quotas, and C batch pressure in the fixture. The global owner counts opaque reservations, not tenant payloads. Treat an uncertain handoff as pending reconciliation, not as permission to release and retry as new work.

## Verification

- Rebuild and discover both lanes with the exact command below. Run focused classes with native xUnit via `dotnet exec <assembly> -class <full-class-name> -parallel none -noLogo`. Include existing workflow determinism, provider 429, endpoint authorization, and route contract suites. Run the new live fixture explicitly and retain its packet with source revision and settings.
- Prove cross-tenant denial before dependency access and concurrent progress by an unaffected tenant. For changed workflow/queue boundaries, prove real dispatch, awaited child results if applicable, and idempotent owner-fenced cleanup and recovery. No new migration marker/staging behavior is in scope.
- Review gate preflight: `python3 tools/check-story-review-readiness.py --story-key 34-28-bound-tenant-work-admission-and-fairness` exited 2 (`[Errno 2] No such file or directory`). `3ab602bb51eb637c601dd1467bcb13a004fd89fd` removed it. Story 34.8 used manual ledger review after removal, but the current build customization still names this command. Resolve the governing review gate before advancing to review; no checker pass claimed.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| --- | --- | --- |
| September 2026 Epic 34 reservations | `anti-template` | Problem inventory only |
| Earlier 34.28 definition and Story 34.8 gate notes | `historical-reference-only` | Preserve slice identity; document checker removal, not approval to bypass it |

### Slice Proof

One policy with one mixed-load evidence packet. Cap refusal, recovery, and timer behavior are proofs of that same policy, not independently shippable outcomes. Storage capacity, recovery semantics, and independent performance qualification stay separately owned.

### Epic AC Verification

Verified 2026-12-08 at `526b54ff354b7f06c961f32464a84759c1fc0220`. Quoted runtime claims below were rechecked. The ticket's old line numbers are historical.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “PerTenantConcurrencyGate currently exists” | Existence/location | `rg -n 'PerTenantConcurrencyGate' src/Hexalith.Memories.Server/{Ingestion,Activities/Ingestion}` | Local extraction and fetch gate, not a durable queue. | confirmed |
| “Provider Retry-After already reaches durable workflow timers” | Behavior | `rg -n 'NormalizeSeconds\|ReportRateLimitedAsync\|CreateTimer' src/Hexalith.Memories.Server/{Activities/Ingestion,Workflows/IngestionWorkflow.cs}` | 429 feedback and `CallEmbeddingActivityWithDurableRateLimitAsync` exist; timing correctness remains a gap. | confirmed |
| “The PRD declares no per-tenant storage budget” | Absence | `rg -ni -e 'storage quota' -e 'content.store.{0,30}quota' _bmad-output/initiative-memories/prd-memories/prd-memories.md` | No match, exit 1. Pending units are not storage capacity. | confirmed |
| “Give tenant and global quotas separate owners”; “its capacity is an AD-18 tenant quota” | Location/design | `rg -n -F -e 'Give tenant and global quotas separate owners' -e 'its capacity is an AD-18 tenant quota' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | Adopted AD-18 and AD-4 design on lines 264 and 139, not implementation claims. | confirmed |
| “measurable bounded per-tenant admission and concurrency contract in NFR13”; “per-tenant rate limit ceilings for embedding API calls” | Requirement and current gap | `rg -n 'NFR13\|NFR22\|FR69' _bmad-output/initiative-memories/prd-memories/prd-memories.md`; `rg -n 'TryConsumeWithCeilingAsync\|ConsumePermitAsync' src/Hexalith.Memories.Server/{Actors,Activities/Ingestion}` | PRD fixes timing and pending bounds; current embedding activities use tenant ceilings but do not supply common work admission. | confirmed |

### Remediation Runtime Checklist

Applies to activity registration and dispatch, observed children if changed, and owner-checked quota cleanup/dedup. Their negative and restart evidence is required above. Rollback/staging is not applicable unless the actual implementation changes it. Reconcile all changed files in the phase ledger.

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-bound-tenant-work-admission-and-fairness-plan.md` — added plan.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-08 | create-story | Established v7 plan and comparison baseline for ticket 34.28. | Fresh Release xUnit `Test method:` discovery records: Server.Tests 2,751 → 2,751, IntegrationTests 558 → 558. Phase +0 and cumulative +0 in each lane. See command below. | matched 1/1 against `526b54ff354b7f06c961f32464a84759c1fc0220` via `git diff --name-status --no-renames HEAD` and `git ls-files --others --exclude-standard`; joined plan only. |

```bash
run-with-temp bash -o pipefail -c 'for lane in Hexalith.Memories.Server.Tests Hexalith.Memories.IntegrationTests; do dotnet build "tests/$lane/$lane.csproj" --configuration Release --artifacts-path "$TMPDIR/story-3428-baseline" -m:1 --nologo -v minimal || exit; DiffEngine_Disabled=true dotnet exec "$TMPDIR/story-3428-baseline/bin/$lane/release/$lane.dll" -list full -noLogo | rg -c "^    Test method:" || exit; done'
```
