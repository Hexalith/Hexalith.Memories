---
type: "epic"
title: "Observability & System Health"
parent: "initiative-memories"
status: "done"
covers: ["R71", "R72", "R73", "R74"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Observability & System Health

## Description

Operator can verify consistency across all three backends, detect and repair index/graph divergence, and observe the system via readiness/liveness health checks. This epic delivers the operational confidence layer. FR71 portable data export is Phase 2 and is excluded from MVP readiness unless a later sprint change explicitly pulls it forward.

## Outcome

Operator can verify consistency across all three backends, detect and repair index/graph divergence, and observe the system via readiness/liveness health checks. This epic delivers the operational confidence layer. FR71 portable data export is Phase 2 and is excluded from MVP readiness unless a later sprint change explicitly pulls it forward.

## Requirements

- R1 (parent R71): A developer can export all memory units, metadata and graph edges for a case or tenant in a portable format. Story 8.3 delivered basic streamed JSON ahead of Phase 2. The application capability belongs to Phase 2. Its deployed paths require verifiable origin and payload integrity, controlled custody transfer, cleanup of source-held copies and refusal of same-population imports from an erased origin. These safeguards also protect the active FR39/NFR16 erasure boundary under AD-16/AD-21. Epic 26 owns operational backup and recovery.
- R2 (parent R72): System exposes liveness for process viability and readiness for authentication configuration, the DAPR control boundary, and EventStore command availability. Search-backend outages report capability degradation while safe selected axes remain usable rather than making the entire server unready
- R3 (parent R73): Operator can detect index/graph divergence via consistency check
- R4 (parent R74): Operator can repair detected index/graph inconsistencies via a dry-run-then-apply consistency repair that cannot cross tenants, cannot silently delete units without provenance in access telemetry, and cannot invent edges the current authoritative EventStore revision does not support

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Operator can verify consistency across all three backends, detect and repair index/graph divergence, and observe the system via readiness/liveness health checks. This epic delivers the operational confidence layer. FR71 portable data export is Phase 2 and is excluded from MVP readiness unless a later sprint change explicitly pulls it forward.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 8)

## Original scope and routing notes

Operator can verify consistency across all three backends, detect and repair index/graph divergence, and observe the system via readiness/liveness health checks. This epic delivers the operational confidence layer. FR71 portable data export is Phase 2 and is excluded from MVP readiness unless a later sprint change explicitly pulls it forward.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-observability-and-system-health/epic-observability-and-system-health-retrospective.md`
