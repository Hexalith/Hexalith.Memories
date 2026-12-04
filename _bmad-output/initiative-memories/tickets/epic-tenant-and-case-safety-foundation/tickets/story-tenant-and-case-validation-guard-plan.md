---
type: "feature"
ticket: 3
title: "Tenant and Case Validation Guard"
status: "done"
v6_key: "0-3-tenant-and-case-validation-guard"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/0-3-tenant-and-case-validation-guard.md"]
---

# Tenant and Case Validation Guard

# Story 0.3: Tenant and Case Validation Guard

Status: done

## Story

As a developer,
I want one shared validation guard for tenant and case scope,
So that ingestion, indexing, search, graph traversal, CLI, and later MCP behavior enforce the same isolation rule.

## Acceptance Criteria

1. Given a request with tenant and case scope, when validation runs, then it checks tenant existence, tenant active state, case existence, case active state, and tenant-case ownership before backend mutation.
2. Given invalid scope, when validation fails, then the caller receives a structured error with a recovery suggestion and no Redis, vector, or graph write occurs.
3. Given future ingestion, indexing, search, CLI, MCP, or graph paths need scope validation, when they call the shared guard, then behavior and error codes remain consistent.

## Ownership Boundary

Story 0.3 establishes the shared minimum validation contract before Epic 1 data-writing work. Story 5.4 remains responsible for deeper tenant context enforcement and broader tenant isolation verification.

## Completion Evidence

- Planning source: `_bmad-output/initiative-memories/archive-v6/epics.md`, Epic 0, Story 0.3.
- Readiness validation: `_bmad-output/initiative-memories/implementation-readiness-report-2026-05-19.md` records Story 0.3 as covered and scope-bounded.
- Current sprint status marks this story `done`.

## Change Log

- 2026-05-20: Added reconciliation artifact for the completed Epic 0 prerequisite story.

## Original planning acceptance criteria

**Given** any operation that reads or writes memory data
**When** tenant or case context is absent, inactive, mismatched, or malformed
**Then** the shared guard rejects the request before backend access
**And** the error includes a stable code, human-readable message, and recovery suggestion

**Given** tests exercise two tenants with similarly named cases or memory units
**When** the guard validates scope
**Then** no cross-tenant read or write succeeds
**And** tenant/case identifiers remain explicit in logs and telemetry without leaking secrets.

**Traceability:** FR44, NFR8. Story 5.4 deepens this guard across all access layers after the minimum prerequisite is in place.
