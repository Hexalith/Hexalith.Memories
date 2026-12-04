---
type: "feature"
ticket: 2
title: "Minimal Case Bootstrap"
status: "done"
v6_key: "0-2-minimal-case-bootstrap"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/0-2-minimal-case-bootstrap.md"]
---

# Minimal Case Bootstrap

# Story 0.2: Minimal Case Bootstrap

Status: done

## Story

As a developer,
I want to create and list a minimal case inside an active tenant before ingestion begins,
So that every memory unit has a valid single-case owner from its first write.

## Acceptance Criteria

1. Given an active tenant, when I create a minimal case with an ID and display name, then the case is persisted in the tenant scope and can be listed.
2. Given that case, when it is created, then the tenant's graph database contains the case node required for later `contains` edges.
3. Given a missing, inactive, or cross-tenant case, when ingestion or search requests use that case, then validation fails with a structured error and recovery suggestion before backend mutation.

## Ownership Boundary

Story 0.2 is the minimum executable prerequisite proving an active case exists before Epic 1 data-writing work. It delivers only minimal case creation, listing, and the case-node-in-graph requirement.

Case status, activity history, member management, single-case ownership enforcement, case-scoped graph edges, cross-case search, deletion, and annotation work remain owned by Epic 3 and Story 5.4.

## Completion Evidence

- Planning source: `_bmad-output/initiative-memories/archive-v6/epics.md`, Epic 0, Story 0.2.
- Deep implementation artifact: `_bmad-output/initiative-memories/archive-v6/build-records/3-1-create-and-list-cases.md`.
- Readiness validation: `_bmad-output/initiative-memories/implementation-readiness-report-2026-05-19.md` records Story 0.2 as covered and recently strengthened with an ownership boundary.
- Current sprint status marks this story `done`.

## Change Log

- 2026-05-20: Added reconciliation artifact for the completed Epic 0 prerequisite story.

## Original planning acceptance criteria

**Given** an active tenant
**When** I create a case with the minimum required fields
**Then** the case is stored under that tenant
**And** the case can be listed and selected by ingestion workflows
**And** the tenant's graph database contains the case node required for later `contains` edges

**Given** a missing, inactive, or cross-tenant case
**When** ingestion or search requests use that case
**Then** validation fails with a structured error and recovery suggestion before backend mutation.

**Ownership Boundary:** Story 0.2 is the minimum executable prerequisite proving an active case exists before Epic 1 data-writing work. It delivers only minimal case creation, listing, and the case-node-in-graph requirement. It must not absorb case status, activity history, member management, single-case ownership enforcement, case-scoped graph edges, cross-case search, deletion, or annotation work — those belong in Epic 3 (Stories 3.1-3.6) and Story 5.4.

**Traceability:** FR26, FR32, FR44. Story 3.1 deepens case management after the MVP foundation is executable.
