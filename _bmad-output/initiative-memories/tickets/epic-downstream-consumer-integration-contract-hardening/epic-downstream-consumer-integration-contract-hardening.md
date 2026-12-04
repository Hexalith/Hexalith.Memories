---
type: "epic"
title: "Downstream Consumer Integration Contract Hardening"
parent: "initiative-memories"
status: "done"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Downstream Consumer Integration Contract Hardening

## Description

**Lifecycle label:** Operational Readiness / Downstream Consumer Integration Hardening.

## Outcome

**Lifecycle label:** Operational Readiness / Downstream Consumer Integration Hardening.

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

**Lifecycle label:** Operational Readiness / Downstream Consumer Integration Hardening.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 18)

## Original scope and routing notes

**Lifecycle label:** Operational Readiness / Downstream Consumer Integration Hardening.

Maintainers can give the first external consumer of Hexalith.Memories (the `Hexalith.Parties` project) a stable, documented, and race-safe integration contract, closing seven cross-repository asks (MEM-1 … MEM-7) raised during the Parties `bmad-correct-course` intake on 2026-05-27.

**Origin:** Parties consumer correct-course intake, 2026-05-27 (origins tagged 7-7, 9-3, 9-6 chunk A / passes 2/3/5). Each story carries its `(MEM-n)` origin and a **Parties-side follow-up** so the cross-repo linkage stays auditable. Three asks (MEM-1, MEM-4, MEM-7) were partly satisfied by the current `main`; the stories below close only the verified residual gap.

**Preflight required:** Before implementation starts, re-verify the state each story cites (the codebase moves): `Projects.Hexalith_Memories_Server` / `Projects.Hexalith_Memories_Mcp` resolution in `src/Hexalith.Memories.AppHost/Program.cs`; the `AddServerEventStoreIntegration` → `AddMemoriesEventStoreIntegration` wiring signature; the `[Experimental("HXL001")]` marker on `MemoriesClient.IngestAsync`; the `DedupKeyBuilder` / `CheckIdempotencyActivity` dedup path; the absence of a source-URI lookup endpoint; the `ResolveMemoryUnitId` logic in `IngestionWorkflow.cs`; and Architecture Decision D9. Update the story if any cited anchor has moved. Per the Engineering/Operational Readiness Track preamble, individual stories may be implemented, accepted, or carried forward with rationale recorded in `deferred-work.md`.

**FRs reinforced:** FR6, FR24, FR59, FR60, FR61, FR62.
**NFRs reinforced:** tenant isolation (NFR8), idempotent at-least-once event handling, deployment/observability configurability.

**Release-timing note:** Story 18.4 is the only story with semantic-release sensitivity — it changes the public `Hexalith.Memories.Client.Rest` contract and must land as an additive `feat` (new optional idempotency token / new overload; experimental-marker removal is non-breaking) and be cut before the Parties project pins the stabilised SDK. The other six stories are documentation, drift-guard tests, or additive endpoints with no breaking-change risk.

**Sequencing correction:** Stories 18.5 and 18.6 must not be treated as mutually dependent. Story 18.6 is the independent `MemoryUnitId` and source-URI dedup-record stability contract and is listed before Story 18.5 for execution order. Story 18.5 is the lookup endpoint that consumes that contract. Preserve the existing numeric keys and completed story history for traceability.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-downstream-consumer-integration-contract-hardening/epic-downstream-consumer-integration-contract-hardening-retrospective.md`
