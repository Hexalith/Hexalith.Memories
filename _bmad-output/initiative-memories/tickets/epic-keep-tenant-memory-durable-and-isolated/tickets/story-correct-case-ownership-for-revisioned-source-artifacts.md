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
after: [3, 9, 46]
refined: true
hitl: false
risk: high
---

# Correct case ownership for revisioned source artifacts

## Description

For each authorized entry, verify same-tenant ownership, fence confirmed EventStore deletion and accept one fresh destination ingestion under its recorded ID. Revalidate on every resume and activity under 34.9 and 34.46. Retain the verified tenant-scoped payload outside the deletion set until 34.63 commits the destination binding. Persist per-entry progress across partial failure. Stop on conflicting ownership and resume unfinished entries without repeating confirmed commits. The Memories domain owner leads the correction, the architecture owner reviews the commit and fencing contract, and the story reviewer verifies persisted state and tenant isolation.

## Requirements

- **R9 — Correction authority.** WHEN a correction is requested, Memories shall verify explicit tenant-scoped correction authority before reading source content.
- **R9 — Scope.** WHEN verifying a correction, Memories shall resolve the binding, each unit's current EventStore owner, and an eligible destination case in the same active tenant.
- **R9 — Revalidation.** WHEN correction work resumes or enters an activity, Memories shall revalidate the captured tenant authority and grant within AD-5’s revocation bound under Stories 34.9 and 34.46.
- **R9 — Conflicts.** IF authority, ownership, or the expected binding or committed revision cannot be verified, THEN Memories shall refuse the conflicting operation before mutation.
- **R3 — Source reference.** BEFORE deleting any bound unit, Memories shall retain a verified tenant-scoped source reference for every admitted entry.
- **R3 — Single-case ownership (FR32).** WHEN reassigning an artifact, Memories shall confirm and fence the EventStore deletion before accepting ingestion of a fresh destination unit.
- **R3 — Stable correction identity.** WHEN retrying a correction, Memories shall reuse each entry's recorded replacement unit ID.
- **R3 — Commit recognition.** WHEN a correction resumes, Memories shall recognize the same correction's confirmed commits before checking eligibility for its next step.
- **R3 — Pending recovery.** IF correction is interrupted after a durable commit, THEN Memories shall expose actionable status for resuming the same correction.
- **R3 — Payload durability.** Keep every verified payload readable through deletion, restart and partial failure until Story 34.63 confirms the destination commit.
- **R3 — Partial progress.** Persist each entry’s completed steps and unresolved failure. Expose a resumable status and reuse the issued replacement ID on retry.

## Invariants & Boundaries

- FR32 and AD-7 govern single-case ownership. Case membership supplies attribution metadata.
- EventStore owns the deletion and replacement-ingestion commits. Correction state coordinates retries. The request's correction/binding version and the EventStore revision represent distinct facts.
- Use Story 34.3's verified tuple contract for the replacement's committed tenant, case, unit, sequence, schema generation, and embedding epoch for projection work. Story 34.4 owns the attempt coordinator and the public `indexed` transition.

## Verification

Interrupt after each commit and between entries. Verify stable IDs, retained readable payloads, authoritative deletion before replacement, no duplicate commits, and no mutations or content access on revoked or foreign authority. Use hosted native readback for both streams and compare an unaffected tenant.


## Historical Context Classification

Story 34.3 is a current-narrow-pattern for committed tuple identity and exact fencing. Legacy in-place correction is historical-reference-only. The multi-outcome structure of Stories 1.5 and 1.6 is an anti-template.

## Slice Proof

One confirmed deletion followed by one confirmed replacement acceptance per entry is the observable handoff. Story 34.63 owns projection verification, cleanup and binding commit.

## References

- parent — _bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md, Requirements and Notes
- product — _bmad-output/initiative-memories/prd-memories/prd-memories.md#functional-requirements, FR32
- architecture — _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#invariants--rules, AD-2, AD-3, AD-5, and AD-7
- operations — docs/operations/route-surface.md, native stream enrollment and derived-store correction

## Notes

- Decision: 2026-12-17 — Use the approved deletion and re-ingestion path for revisioned artifacts.
- High risk because a partial correction can strand source content. Verify payload access after each source deletion and after restarting the worker.
