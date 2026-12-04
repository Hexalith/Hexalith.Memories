---
type: "retrospective"
epic: "epic-tenant-and-case-safety-foundation"
title: "Tenant and Case Safety Foundation retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-0-retro-2026-07-06.md"]
---

# Tenant and Case Safety Foundation retrospective

## epic-0-retro-2026-07-06

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-0-retro-2026-07-06.md`

# Epic 0 Retrospective: Tenant and Case Safety Foundation

Date: 2026-07-06
Project: memories
Facilitator: Amelia (Developer)
Project Lead: Jerome

## Summary

Epic 0 is complete from the sprint-status and story-record perspective. It established the minimum safety gate before any ingestion, indexing, search, or graph work writes data:

- The stack has a buildable scaffold and single-command boot path.
- Tenant infrastructure is explicitly owned by `TenantProvisioningWorkflow`.
- Minimal case bootstrap exists before case-owned memory writes.
- Tenant and case validation is required before backend reads or writes.
- The minimum build/test CI preflight is tracked as done using imported Story 11.1 evidence.

Story completion is recorded as 5 of 5 story rows done:

- `0-0-project-scaffolding-and-single-command-boot`
- `0-1-tenant-provisioning-minimum-viable-workflow`
- `0-2-minimal-case-bootstrap`
- `0-3-tenant-and-case-validation-guard`
- `0-4-minimum-build-test-ci-preflight`

The retrospective was run from repository evidence. No live stakeholder, deployment, or production acceptance input was collected during this run.

## Participants

- Amelia (Developer): facilitation and story-record synthesis
- Alice (Product Owner): product-readiness lens
- Winston (Architect): foundation and sequencing lens
- Murat (Test Architect): quality and evidence lens
- Paige (Technical Writer): documentation and evidence-map lens
- Jerome (Project Lead): selected Epic 0 for review

## Epic Review

### What Went Well

- The planning correction made Epic 0 a readable foundation path: scaffold, tenant provisioning, case bootstrap, validation guard, then data-writing Epic 1 work.
- The epic definition of done is crisp and safety-oriented. It requires active tenant infrastructure, an active case, and pre-backend validation for invalid tenant/case scope.
- Ownership boundaries are explicit. Story 0.1 does not duplicate the full tenant lifecycle owned by Story 5.1, and Story 0.2 does not absorb broader case management owned by Epic 3.
- The project preserved historical traceability instead of pretending the work was implemented under the new numbering from the start.
- The readiness reports confirm Epic 1 can function using Epic 0 output, and later implementation-readiness cleanup kept Story 0.4 as imported historical evidence rather than a future dependency.

### What Was Difficult

- The evidence is fragmented. Story 0.0 points to historical Story 1.1, Story 0.2 points to Story 3.1, and Story 0.4 points to Story 11.1.
- Story 0.1 and Story 0.3 are recorded as completed prerequisite slices, but their reconciliation artifacts are thinner than the deep implementation stories they depend on.
- Several early broad technical stories are explicitly marked as historical patterns that should not be repeated. That is the right governance call, but it means future agents must avoid using Epic 1 historical story shape as a template.
- Build/test confidence for Story 0.4 is imported from Story 11.1. That is valid per the planning amendment, but it requires careful wording so it is not misread as a hidden dependency on later operational work.

### Key Insights

1. Retrospective traceability matters most when stories are renumbered or reclassified after implementation.
2. Foundation gates need both status rows and evidence maps. A `done` row is not enough when the proof lives in historical story files.
3. Tenant and case safety are architectural invariants, not local implementation details. Every ingestion, search, graph, CLI, and MCP path must keep validating those invariants.
4. Historical broad slices should remain evidence, not templates. New work should use smaller vertical stories with observable proof.

## Previous Retrospective Follow-Through

There is no previous epic retrospective for Epic 0. This retrospective establishes the baseline action items for future follow-through.

## Next Epic Preparation

Next epic: Epic 1, First Tenant-Scoped Memory Ingestion and Search.

Epic 1 depends directly on Epic 0:

- The stack must boot before ingestion/search stories can run.
- `TenantProvisioningWorkflow` must own RediSearch, Redis Vector, and FalkorDB tenant infrastructure.
- A case must exist before memory units can be attached to a case and indexed with `contains` graph edges.
- The shared tenant/case guard must reject invalid scope before backend mutation.
- The minimum build/test feedback gate must stay available before broad data-writing work proceeds.

Preparation stance:

- Proceed only through the Epic 0 safety gate.
- Treat historical Epic 1 stories as completed evidence with explicit scope guards, not as patterns for future story creation.
- Preserve observable proof requirements for ingestion, extraction, embedding, indexing, workflow orchestration, and provider configuration.

## Significant Discovery Check

No discovery from Epic 0 invalidates the Epic 1 direction. The plan remains sound, provided the team keeps the following guardrails:

- Do not allow ingestion, indexing, search, graph traversal, CLI, or MCP code to create tenant infrastructure implicitly.
- Do not merge tenant/case validation into ad hoc caller-specific checks.
- Do not reopen historical broad stories as broad replacement stories.
- Do not treat imported historical evidence as a reason to skip current validation when related code changes.

Epic update required: No.

## Readiness Assessment

Testing and quality:

- Story 0.4 is tracked as done through imported Story 11.1 evidence.
- Story 11.1 records restore, release build, Docker-free unit/contract coverage, and integration-fast coverage evidence.
- No new tests were run as part of this retrospective.

Deployment and release:

- No Epic 0-specific deployment acceptance evidence was found in the retrospective inputs.
- The AppHost/scaffold evidence supports local operational readiness for the foundation gate.

Stakeholder acceptance:

- No separate stakeholder acceptance record was found for Epic 0.
- Product readiness is represented by sprint-status completion and implementation-readiness validation.

Technical health:

- The foundation is coherent, but evidence indirection is the main maintenance risk.
- Later review history for the scaffold found and resolved several AppHost, Dapr component, readiness, and CI hardening issues.
- Some accepted deferred findings remain in historical records; none block the Epic 0 foundation gate, but related future work should check deferred-work entries before changing the same surfaces.

Unresolved blockers:

- No pending Epic 0 story rows.
- No blocker that requires changing the Epic 1 plan.

## Action Items

1. Maintain a compact Epic 0 evidence map that links each Epic 0 story row to its canonical proof artifact.
   Owner: Paige, Amelia
   Success criteria: Future readiness checks can locate Story 0.0, 0.2, and 0.4 evidence without chasing historical aliases manually.
   Disposition 2026-07-06: Done. Map added at `_bmad-output/implementation-artifacts/epic-0-evidence-map.md`.

2. Preserve `TenantProvisioningWorkflow` as the sole owner of tenant infrastructure creation during Epic 1 and Epic 5 rework.
   Owner: Winston, Amelia
   Success criteria: Any related story review verifies there is no implicit RediSearch, Redis Vector, or FalkorDB lifecycle creation inside ingestion/search/graph paths.

3. Strengthen story creation and review checks so historical broad slices are not reused as templates.
   Owner: Amelia, Murat
   Success criteria: Reopened or analogous work for Stories 1.2, 1.5, and 1.6 is split into vertical stories with observable proof gates.

4. Keep cross-tenant negative validation evidence attached to future scope-sensitive changes.
   Owner: Murat, Amelia
   Success criteria: Changes touching ingestion, indexing, search, graph, CLI, MCP, or tenant/case scope include tests or explicit accepted-debt entries for invalid tenant/case behavior.

## Team Dialogue Snapshot

Amelia (Developer): "Epic 0 did its job: it made unsafe data writes impossible to justify before tenant and case safety existed."

Alice (Product Owner): "The strongest product outcome is sequencing clarity. Epic 1 now starts after a real foundation gate instead of hiding scaffold and safety work inside data-ingestion stories."

Winston (Architect): "The key invariant is ownership. `TenantProvisioningWorkflow` owns tenant infrastructure lifecycle; feature paths consume that state, they do not create it."

Murat (Test Architect): "The risk is evidence drift. Imported proof is acceptable, but only if future agents can find it and know what it proves."

Paige (Technical Writer): "The retrospective should leave a map. Historical aliases are useful only when they are explicit."

## Commitments

- Record the retrospective in sprint status.
- Carry the Epic 0 evidence-map action item forward.
- Keep Epic 1 preparation tied to safety gates and observable proof rather than broad historical story shape.

