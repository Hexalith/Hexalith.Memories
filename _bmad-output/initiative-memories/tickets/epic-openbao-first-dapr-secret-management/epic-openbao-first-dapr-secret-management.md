---
type: "epic"
title: "OpenBao-First Dapr Secret Management"
parent: "initiative-memories"
status: "in-progress"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# OpenBao-First Dapr Secret Management

## Description

Aspire-hosted services resolve application secrets exclusively through Dapr secret-store components backed by OpenBao. Kubernetes Secrets remain permitted only for unavoidable bootstrap credentials or direct pod inputs that Dapr cannot inject.

## Outcome

Aspire-hosted services resolve application secrets exclusively through Dapr secret-store components backed by OpenBao. Kubernetes Secrets remain permitted only for unavoidable bootstrap credentials or direct pod inputs that Dapr cannot inject.

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Aspire-hosted services resolve application secrets exclusively through Dapr secret-store components backed by OpenBao. Kubernetes Secrets remain permitted only for unavoidable bootstrap credentials or direct pod inputs that Dapr cannot inject.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 29)

## Original scope and routing notes

Aspire-hosted services resolve application secrets exclusively through Dapr secret-store components
backed by OpenBao. Kubernetes Secrets remain permitted only for unavoidable bootstrap credentials or
direct pod inputs that Dapr cannot inject.

**Lifecycle label:** Operational Readiness / Secret Management Hardening.

**Driven by:** Sprint Change Proposal 2026-07-19 — OpenBao-First Aspire Secret Management.

**Sequencing gate:** Story 29.1 establishes the AppHost OpenBao topology. Story 29.2 consumes that topology
and must not claim provider-neutral composition or Dapr access verification before Story 29.1's resource,
bootstrap, isolation, and readiness contract is executable.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-openbao-first-dapr-secret-management/epic-openbao-first-dapr-secret-management-retrospective.md`
