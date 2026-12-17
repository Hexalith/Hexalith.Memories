---
id: 62
type: story
title: Correct case ownership for revisioned source artifacts
parent: epic-keep-tenant-memory-durable-and-isolated
covers: ["R3", "R9"]
context:
  - _bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
  - _bmad-output/initiative-memories/prd-memories/prd-memories.md
  - docs/operations/route-surface.md
after: [3]
refined: true
hitl: false
risk: high
---

# Correct case ownership for revisioned source artifacts

## Description

An authorized correction places a replacement memory unit in the intended case after closing ownership in the source case. The Memories domain owner leads the correction, the architecture owner reviews the commit and fencing contract, and the story reviewer verifies persisted state and tenant isolation.

## Requirements

- **R9 — Correction authority.** WHEN a correction is requested, Memories shall verify explicit tenant-scoped correction authority before reading source content.
- **R9 — Scope.** WHEN verifying a correction, Memories shall resolve the binding, each unit's current EventStore owner, and an eligible destination case in the same active tenant.
- **R9 — Revalidation.** WHEN correction work resumes or enters an activity, Memories shall revalidate captured authority within AD-5’s revocation bound.
- **R9 — Conflicts.** IF authority, ownership, or the expected binding or committed revision cannot be verified, THEN Memories shall refuse the conflicting operation before mutation.
- **R3 — Source reference.** BEFORE deleting any bound unit, Memories shall retain a verified tenant-scoped source reference for every admitted entry.
- **R3 — Single-case ownership (FR32).** WHEN reassigning an artifact, Memories shall confirm and fence the EventStore deletion before accepting ingestion of a fresh destination unit.
- **R3 — Stable correction identity.** WHEN retrying a correction, Memories shall reuse each entry's recorded replacement unit ID.
- **R3 — Commit recognition.** WHEN a correction resumes, Memories shall recognize the same correction's confirmed commits before checking eligibility for its next step.
- **R3 — Pending recovery.** IF correction is interrupted after a durable commit, THEN Memories shall expose actionable status for resuming the same correction.
- **R3 — Scoped rebuild.** WHEN rebuilding the replacement, Memories shall derive graph edges within the destination case from supported evidence.
- **R3 — Binding completion.** WHEN old-scope cleanup and destination projections are verified, Memories shall conditionally commit the updated binding.
- **R3 — Late work.** IF work targets a deleted source unit, THEN the projection adapters shall refuse to republish that unit.

## Invariants & Boundaries

- FR32 and AD-7 govern single-case ownership. Case membership supplies attribution metadata.
- EventStore owns the deletion and replacement-ingestion commits. Correction state coordinates retries. The request's correction/binding version and the EventStore revision represent distinct facts.
- Use Story 34.3's verified tuple contract for the replacement's committed tenant, case, unit, sequence, schema generation, and embedding epoch for projection work. Story 34.4 owns the attempt coordinator and the public `indexed` transition.

## Verification

| Case | Expected persisted outcome |
| --- | --- |
| Authorized same-tenant correction | One confirmed deletion and one confirmed replacement ingestion per binding entry. Old ownership is fenced before destination acceptance. The binding points to replacement IDs only after old artifact, alias, search, vector, and graph cleanup and verified destination projections. |
| Retry, concurrent submissions, or interruption after either commit | The same correction converges with stable replacement IDs. Competing stale or conflicting requests are refused. Partial progress stays actionable and resumable. |
| Unauthorized caller, revoked authority, inactive or erased tenant, wrong source ownership, or cross-tenant destination | Requests are refused before protected content access or mutation. Verify persisted state and the actual query window of an unaffected control tenant. |
| Old-case writes, replay, or late compensation | The source unit and old edges remain unavailable. Destination data and case-local edges remain intact. Record the replacement tuple for Story 34.4. |

Verify on a hosted route with authoritative EventStore readback and live projection backends. Inspect the old and new streams, the binding, and both cases' persisted and query-visible evidence. Read each destination axis under Story 34.3's exact tuple for this handoff. Story 34.4 will qualify the coordinator and public completion status.

## References

- parent — _bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md, Requirements and Notes
- product — _bmad-output/initiative-memories/prd-memories/prd-memories.md#functional-requirements, FR32
- architecture — _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#invariants--rules, AD-2, AD-3, AD-5, and AD-7
- operations — docs/operations/route-surface.md, native stream enrollment and derived-store correction

## Notes

- Decision: 2026-12-17 — Use the approved deletion and re-ingestion path for revisioned artifacts.
- High risk because a partial correction can expose stale case ownership. As an additional check, inject a correction binding change between projection verification and the final binding write, and verify that the CAS preserves the later binding.
