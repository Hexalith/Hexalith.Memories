---
type: "epic"
title: "First Tenant-Scoped Memory Ingestion and Search"
parent: "initiative-memories"
status: "done"
covers: ["R1", "R4", "R5", "R6", "R7", "R13", "R46", "R65", "R68"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# First Tenant-Scoped Memory Ingestion and Search

## Description

Developer can boot the stack, provision or select an active tenant and case, ingest local content, and see it persisted and searchable across text, vector, and graph axes with tenant-safe provenance and typed graph edges. Implementation foundation delivered by this epic includes Aspire AppHost, DAPR Workflows (`TenantProvisioningWorkflow` as tenant infrastructure owner, `IngestionWorkflow` with saga/compensation), Contracts V1, Redis (RediSearch + Vector), FalkorDB, Kreuzberg (NuGet, in-process), `references/` submodule validation, and graph indexing activities.

## Outcome

Developer can boot the stack, provision or select an active tenant and case, ingest local content, and see it persisted and searchable across text, vector, and graph axes with tenant-safe provenance and typed graph edges. Implementation foundation delivered by this epic includes Aspire AppHost, DAPR Workflows (`TenantProvisioningWorkflow` as tenant infrastructure owner, `IngestionWorkflow` with saga/compensation), Contracts V1, Redis (RediSearch + Vector), FalkorDB, Kreuzberg (NuGet, in-process), `references/` submodule validation, and graph indexing activities.

## Requirements

- R1 (parent R1): Developer can ingest content from local files into a specified case
- R2 (parent R4): System can extract text from ingested content (plain text, PDF, markdown)
- R3 (parent R5): System can generate embeddings for ingested content via a configurable embedding provider
- R4 (parent R6): System marks a memory unit `indexed` (searchable as complete on all three axes) only after search, vector, and graph projections each acknowledge the current authoritative EventStore revision under the active schema generation and embedding configuration; stale or incompatible acknowledgements cannot complete a newer revision
- R5 (parent R7): Developer can attach metadata to ingested content, with each field tracking its origin (human-declared vs AI-inferred) and metadata confidence score
- R6 (parent R13): Partial projection failure never yields a silently complete two-of-three unit. EventStore acknowledgement is the durable commit; retry, repair, and replay converge through the same current-revision completion contract until `indexed` or actionable `failed`. Query-time degradation cannot promote an incomplete revision. No distributed transaction is claimed, and rollback of the EventStore commit is not the recovery model.
- R7 (parent R46): System can index CausationId and CorrelationId carried by ingested content metadata as typed, directional graph edges
- R8 (parent R65): Every memory unit records `ingested_by`. External attribution binds to the authenticated issuer and subject, normalized once at ingress and compared ordinally thereafter. The same subject at different issuers yields distinct actors. Trusted internal attribution uses the canonical `system:*` principal for the authenticated allowlisted workload after its active-tenant grant check. Caller-supplied provenance cannot override either identity.
- R9 (parent R68): Operator can configure embedding provider and model per tenant

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Developer can boot the stack, provision or select an active tenant and case, ingest local content, and see it persisted and searchable across text, vector, and graph axes with tenant-safe provenance and typed graph edges. Implementation foundation delivered by this epic includes Aspire AppHost, DAPR Workflows (`TenantProvisioningWorkflow` as tenant infrastructure owner, `IngestionWorkflow` with saga/compensation), Contracts V1, Redis (RediSearch + Vector), FalkorDB, Kreuzberg (NuGet, in-process), `references/` submodule validation, and graph indexing activities.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 1)

## Original scope and routing notes

Developer can boot the stack, provision or select an active tenant and case, ingest local content, and see it persisted and searchable across text, vector, and graph axes with tenant-safe provenance and typed graph edges. Implementation foundation delivered by this epic includes Aspire AppHost, DAPR Workflows (`TenantProvisioningWorkflow` as tenant infrastructure owner, `IngestionWorkflow` with saga/compensation), Contracts V1, Redis (RediSearch + Vector), FalkorDB, Kreuzberg (NuGet, in-process), `references/` submodule validation, and graph indexing activities.

**Implementation Readiness Amendment (2026-05-18; reaffirmed 2026-06-27):** Stories 1.2, 1.5, and 1.6 are accepted as historical broad technical or bundled infrastructure slices, but they are not valid patterns for future story creation. Any reopened, reimplemented, or analogous work must be split into independently demonstrable vertical stories with CLI/API/contract/trace/integration evidence. Internal classes, mocks, or green unit tests alone are not sufficient completion evidence.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-first-tenant-scoped-memory-ingestion-and-search/epic-first-tenant-scoped-memory-ingestion-and-search-retrospective.md`
