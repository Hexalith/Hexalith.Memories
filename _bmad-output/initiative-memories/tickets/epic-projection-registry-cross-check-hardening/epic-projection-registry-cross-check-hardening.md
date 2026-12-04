---
type: "epic"
title: "Projection Registry Cross-Check Hardening"
parent: "initiative-memories"
status: "done"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Projection Registry Cross-Check Hardening

## Description

**Lifecycle label:** Operational Readiness / EventStore Integration Hardening.

## Outcome

**Lifecycle label:** Operational Readiness / EventStore Integration Hardening.

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

**Lifecycle label:** Operational Readiness / EventStore Integration Hardening.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 16)

## Original scope and routing notes

**Lifecycle label:** Operational Readiness / EventStore Integration Hardening.

Maintainers and operators can close the Story 9.3 projection-registry gap by comparing EventStore routing declarations with the projection bindings that tenant application code actually exposes at runtime.

**Preflight required:** Before implementation starts, verify `Story-9.3-ProjectionRegistryCrossCheck` still exists in `_bmad-output/initiative-memories/deferred-work.md`, confirm Story 15.5 still carries it forward, and inspect the current `HandlerMismatchDetector`, `HandlerRegistryService`, handler CLI/REST clients, and EventStore projection discovery APIs before designing the patch.

**FRs reinforced:** FR62
**NFRs reinforced:** NFR8, NFR17, NFR19, NFR27, NFR31

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-projection-registry-cross-check-hardening/epic-projection-registry-cross-check-hardening-retrospective.md`
