---
type: "epic"
title: "Architecture Factorization & Code Health"
parent: "initiative-memories"
status: "done"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Architecture Factorization & Code Health

## Description

Maintainers get a thin composition root, centralized error/telemetry handling, a shared route table, a separated contract/persistence boundary, a consolidated CLI/MCP, a UX-conformant evidence cockpit, and a clean project topology — without changing product behavior. **Lifecycle label:** Operational Readiness / Code Health **Driven by:** Sprint Change Proposal 2026-07-04 — closes A7, A21, A32, A37, A38, A39, A40, A43, A45 **NFRs reinforced:** NFR15

## Outcome

Maintainers get a thin composition root, centralized error/telemetry handling, a shared route table, a separated contract/persistence boundary, a consolidated CLI/MCP, a UX-conformant evidence cockpit, and a clean project topology — without changing product behavior. **Lifecycle label:** Operational Readiness / Code Health **Driven by:** Sprint Change Proposal 2026-07-04 — closes A7, A21, A32, A37, A38, A39, A40, A43, A45 **NFRs reinforced:** NFR15

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Maintainers get a thin composition root, centralized error/telemetry handling, a shared route table, a separated contract/persistence boundary, a consolidated CLI/MCP, a UX-conformant evidence cockpit, and a clean project topology — without changing product behavior. **Lifecycle label:** Operational Readiness / Code Health **Driven by:** Sprint Change Proposal 2026-07-04 — closes A7, A21, A32, A37, A38, A39, A40, A43, A45 **NFRs reinforced:** NFR15

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 25)

## Original scope and routing notes

Maintainers get a thin composition root, centralized error/telemetry handling, a shared route table, a separated contract/persistence boundary, a consolidated CLI/MCP, a UX-conformant evidence cockpit, and a clean project topology — without changing product behavior.
**Lifecycle label:** Operational Readiness / Code Health
**Driven by:** Sprint Change Proposal 2026-07-04 — closes A7, A21, A32, A37, A38, A39, A40, A43, A45
**NFRs reinforced:** NFR15

**Epic 23 ingestion invariant review gate (corrected 2026-08-02):** Every story review that touches ingestion, workflow scheduling/orchestration, payload persistence, semantic indexing, tenant lifecycle/readiness, Story 23.5 ingestion embedding provider calls, or factorization of those surfaces must record a command-backed verdict for each applicable invariant below. Aggregate epic closeout must contain one explicit verdict per row. `N/A` is permitted only when diff inspection proves the reviewed change cannot affect the invariant; a blocker must name its owner, consequence, proof boundary, and reopen trigger.

1. Non-URL source bytes and large intermediate text/vectors remain claim-checked; raw payloads do not leak into workflow history.
2. Retry and natural-language workflow configuration is captured at scheduling time; orchestrator logic does not read mutable host configuration.
3. Raw semantic vectors remain chunk-addressed under `{tenant}:vec:{memoryUnitId}:{sequence}` while the base memory-unit identifier remains the product identity.
4. Failed non-URL ingestion retains a valid source-payload reference for re-ingestion or returns the actionable `NON_URL_REINGESTION_UNAVAILABLE` outcome without scheduling a doomed retry.
5. Ingestion/indexing verifies memoized tenant/index/schema readiness and never creates indexes on demand; `TenantProvisioningWorkflow` remains the sole creation owner, while Story 23.7's approved in-place upgrades for known additive TAG fields remain allowed before readiness is cached.
6. Story 23.5 ingestion embedding generation performs exactly one rate-limiter admission for the single operation in `GenerateEmbeddingActivity` and one admission per bounded batch in `GenerateChunkEmbeddingsActivity`.

Each verdict records the evidence command or artifact, reviewer, date, and pass/fail/blocked result. The corrective 2026-08-02 verdicts for this completed epic are recorded in its retrospective addendum.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-architecture-factorization-and-code-health/epic-architecture-factorization-and-code-health-retrospective.md`
