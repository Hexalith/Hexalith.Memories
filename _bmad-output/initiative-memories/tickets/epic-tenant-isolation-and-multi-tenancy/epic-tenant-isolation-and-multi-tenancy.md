---
type: "epic"
title: "Tenant Isolation & Multi-Tenancy"
parent: "initiative-memories"
status: "done"
covers: ["R38", "R39", "R40", "R41", "R42", "R43", "R44", "R45", "R66", "R69", "R70"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Tenant Isolation & Multi-Tenancy

## Description

Operator can provision tenants with physically separate indexes across all three backends, delete tenants with full cleanup, verify zero cross-tenant leakage via automated checks, manage tenant configuration (rate limits, embedding providers), and enforce tenant context at all access layers. System returns partial results when backends are unavailable rather than failing completely. Tenant provisioning is also consumed by Epic 0 before ingestion/indexing/search begin; the remaining Epic 5 stories deepen the full tenant lifecycle. Zero cross-tenant data leakage is a hard gate.

## Outcome

Operator can provision tenants with physically separate indexes across all three backends, delete tenants with full cleanup, verify zero cross-tenant leakage via automated checks, manage tenant configuration (rate limits, embedding providers), and enforce tenant context at all access layers. System returns partial results when backends are unavailable rather than failing completely. Tenant provisioning is also consumed by Epic 0 before ingestion/indexing/search begin; the remaining Epic 5 stories deepen the full tenant lifecycle. Zero cross-tenant data leakage is a hard gate.

## Requirements

- R1 (parent R38): Operator can create a tenant with tenant-scoped backend principals and tenant-scoped indexes (isolation *outcome* is NFR8; mechanism is architecture-owned)
- R2 (parent R39): Operator can complete verified tenant erasure: purge every product projection, make EventStore-held tenant content irreversibly inaccessible, and record the access-telemetry erasure handoff. Replay, restart, and restore cannot resurrect erased content; unreadable restored payloads are quarantined, and the deleted tenant ID cannot be reused
- R3 (parent R40): Operator can verify tenant isolation via automated checks
- R4 (parent R41): Operator can list tenants
- R5 (parent R42): Operator can update tenant configuration after creation (rate limits, display name, settings)
- R6 (parent R43): Before accepting an embedding-provider or index-schema change that requires reindexing, the Phase 1 native API must tell the operator that existing vectors require rebuilding and require explicit acknowledgement. The acknowledged rebuild may degrade service for that tenant. It must catch up to authoritative changes, verify parity and activate the new configuration atomically for the tenant. Any later CLI exposure must relay the warning and acknowledgement.
- R7 (parent R44): System derives or verifies tenant and case authority server-side on every external and internal path. An explicit tenant conflict is rejected before retrieval or mutation with a clear error and zero restricted output. Request fields, app identity, case membership and channel credentials alone confer no authority.
- R8 (parent R45): Operator can view current configuration of a tenant (embedding provider, rate limits, index status)
- R9 (parent R66): When selected search axes degrade, the system returns a safe partial result if at least one selected axis can respond and fails only when none can. The Evidence Packet distinguishes unavailable, excluded, and available-with-no-hits axes and reports freshness impact plus recovery guidance; empty results distinguish true absence, empty/wrong scope, incomplete or delayed ingestion, filters, stale evidence, authorization refusal, and backend degradation. Unauthorized responses contain no restricted evidence, and no surface promotes an incomplete ingestion revision
- R10 (parent R69): System enforces per-tenant rate limit ceilings for embedding API calls
- R11 (parent R70): System tracks the embedding provider and model used for each memory unit's vectors

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Operator can provision tenants with physically separate indexes across all three backends, delete tenants with full cleanup, verify zero cross-tenant leakage via automated checks, manage tenant configuration (rate limits, embedding providers), and enforce tenant context at all access layers. System returns partial results when backends are unavailable rather than failing completely. Tenant provisioning is also consumed by Epic 0 before ingestion/indexing/search begin; the remaining Epic 5 stories deepen the full tenant lifecycle. Zero cross-tenant data leakage is a hard gate.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 5)

## Original scope and routing notes

Operator can provision tenants with physically separate indexes across all three backends, delete tenants with full cleanup, verify zero cross-tenant leakage via automated checks, manage tenant configuration (rate limits, embedding providers), and enforce tenant context at all access layers. System returns partial results when backends are unavailable rather than failing completely. Tenant provisioning is also consumed by Epic 0 before ingestion/indexing/search begin; the remaining Epic 5 stories deepen the full tenant lifecycle. Zero cross-tenant data leakage is a hard gate.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-tenant-isolation-and-multi-tenancy/epic-tenant-isolation-and-multi-tenancy-retrospective.md`
