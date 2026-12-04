---
type: "epic"
title: "Tenant and Case Safety Foundation"
parent: "initiative-memories"
status: "done"
covers: ["R26", "R38", "R44"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Tenant and Case Safety Foundation

## Description

Before any ingestion, indexing, search, or graph story writes data, the system must have a buildable scaffold, an active tenant with physically isolated backend infrastructure, and an active case within that tenant. `TenantProvisioningWorkflow` is the sole owner of tenant index/database creation. Ingestion and indexing require an active tenant and case and fail clearly before backend writes when either is missing.

## Outcome

Before any ingestion, indexing, search, or graph story writes data, the system must have a buildable scaffold, an active tenant with physically isolated backend infrastructure, and an active case within that tenant. `TenantProvisioningWorkflow` is the sole owner of tenant index/database creation. Ingestion and indexing require an active tenant and case and fail clearly before backend writes when either is missing.

## Requirements

- R1 (parent R26): Developer can create a case within a tenant
- R2 (parent R38): Operator can create a tenant with tenant-scoped backend principals and tenant-scoped indexes (isolation *outcome* is NFR8; mechanism is architecture-owned)
- R3 (parent R44): System derives or verifies tenant and case authority server-side on every external and internal path. An explicit tenant conflict is rejected before retrieval or mutation with a clear error and zero restricted output. Request fields, app identity, case membership and channel credentials alone confer no authority.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Before any ingestion, indexing, search, or graph story writes data, the system must have a buildable scaffold, an active tenant with physically isolated backend infrastructure, and an active case within that tenant. `TenantProvisioningWorkflow` is the sole owner of tenant index/database creation. Ingestion and indexing require an active tenant and case and fail clearly before backend writes when either is missing.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 0)

## Original scope and routing notes

Before any ingestion, indexing, search, or graph story writes data, the system must have a buildable scaffold, an active tenant with physically isolated backend infrastructure, and an active case within that tenant. `TenantProvisioningWorkflow` is the sole owner of tenant index/database creation. Ingestion and indexing require an active tenant and case and fail clearly before backend writes when either is missing.

Implementation sequence note: Epic 0 is the clean foundation path. Execute Story 0.0 first, then Story 0.1, Story 0.2, and Story 0.3 before any Epic 1 data-writing ingestion/search story.

**Epic 0 Definition of Done / Readiness Gate:**

**Given** a new tenant ID and display name
**When** `TenantProvisioningWorkflow` completes
**Then** RediSearch, Redis Vector, and FalkorDB tenant infrastructure exists before any ingestion or search activity writes tenant data
**And** the tenant is marked active in the tenant registry

**Given** an active tenant
**When** a minimal case is created
**Then** the case is associated with that tenant and can be selected by ingestion workflows
**And** a case node exists in the tenant's dedicated FalkorDB database before ingestion creates `contains` edges

**Given** a missing, inactive, or mismatched tenant/case context
**When** ingestion, indexing, search, or graph traversal is requested
**Then** the operation fails before backend writes or reads that could cross tenant boundaries
**And** the response includes a structured error with a recovery suggestion

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-tenant-and-case-safety-foundation/epic-tenant-and-case-safety-foundation-retrospective.md`
