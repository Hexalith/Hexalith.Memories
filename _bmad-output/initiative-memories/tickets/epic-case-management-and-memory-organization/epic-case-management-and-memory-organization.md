---
type: "epic"
title: "Case Management & Memory Organization"
parent: "initiative-memories"
status: "done"
covers: ["R20", "R21", "R26", "R27", "R28", "R29", "R30", "R31", "R32", "R33", "R34", "R35", "R36", "R37"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Case Management & Memory Organization

## Description

Developer can create cases, organize memory units into cases with strict single-case ownership, manage case members, view case status and activity, search within and across cases, delete individual memory units, and annotate/correct memory units — the collaborative memory structure that teams use to organize knowledge.

## Outcome

Developer can create cases, organize memory units into cases with strict single-case ownership, manage case members, view case status and activity, search within and across cases, delete individual memory units, and annotate/correct memory units — the collaborative memory structure that teams use to organize knowledge.

## Requirements

- R1 (parent R20): Developer can filter search results by case
- R2 (parent R21): Developer can filter search results by metadata field values
- R3 (parent R26): Developer can create a case within a tenant
- R4 (parent R27): Developer can delete a case and all its memory units
- R5 (parent R28): Developer can add members to a case. Membership is attribution metadata (listings, activity feed); it does not authorize access in the current phase
- R6 (parent R29): Developer can remove members from a case
- R7 (parent R30): Developer can list cases within a tenant
- R8 (parent R31): Developer can view case status including memory unit count, last activity timestamp, and the ingestion state of the most recent unit (one of the Glossary ingestion states)
- R9 (parent R32): System enforces strict single-case ownership per memory unit — reassignment requires deletion and re-ingestion
- R10 (parent R33): System maintains case-scoped graph edges and paths between memory units within a case; cross-case edges and traversal remain forbidden through Phase 1.5
- R11 (parent R34): Developer can search across all cases within a tenant, returning independently ranked results with mandatory case attribution while every graph contribution remains case-local
- R12 (parent R35): Developer can delete an individual memory unit from a case
- R13 (parent R36): Developers can view recent ingestion, search and membership activity within a case. Both stored activity and its API representation must protect sensitive URL values under FR2.
- R14 (parent R37): Developer can annotate or correct a memory unit, with annotations tracked as linked memory units

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Developer can create cases, organize memory units into cases with strict single-case ownership, manage case members, view case status and activity, search within and across cases, delete individual memory units, and annotate/correct memory units — the collaborative memory structure that teams use to organize knowledge.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 3)

## Original scope and routing notes

Developer can create cases, organize memory units into cases with strict single-case ownership, manage case members, view case status and activity, search within and across cases, delete individual memory units, and annotate/correct memory units — the collaborative memory structure that teams use to organize knowledge.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-case-management-and-memory-organization/epic-case-management-and-memory-organization-retrospective.md`
