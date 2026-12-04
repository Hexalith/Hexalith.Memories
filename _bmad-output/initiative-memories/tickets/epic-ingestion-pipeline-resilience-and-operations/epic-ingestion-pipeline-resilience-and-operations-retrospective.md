---
type: "retrospective"
epic: "epic-ingestion-pipeline-resilience-and-operations"
title: "Ingestion Pipeline Resilience & Operations retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-6-retro-2026-04-29.md"]
---

# Ingestion Pipeline Resilience & Operations retrospective

## epic-6-retro-2026-04-29

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-6-retro-2026-04-29.md`

# Epic 6 Retrospective: Ingestion Pipeline Resilience & Operations

Project: Hexalith.Memories  
Facilitator: Amelia (Developer)  
Project Lead: Jerome  
Status: Complete  
Source evidence: `sprint-status.yaml`, Epic 6 story files, `epics.md`, `architecture.md`, `prd.md`

## Epic Review

Epic 6 delivered the production-grade ingestion layer over the earlier basic pipeline. The completed stories were:

- 6.1 URL and Directory Ingestion
- 6.2 Per-Tenant Load Management and Rate Limiting
- 6.3 Retry, Failure Visibility and Re-Ingestion
- 6.4 Pipeline State Persistence and Zero Data Loss

All four stories are marked `done` in sprint status. The epic itself is also marked `done`; this retrospective closes the remaining `epic-6-retrospective` entry.

## Facilitation Snapshot

Amelia (Developer): "Jerome selected Epic 6 directly, so we are reviewing the ingestion resilience work rather than re-running epic discovery."

Alice (Product Owner): "From the product side, this epic turned ingestion from a feature into an operable capability: URL input, directory batches, status visibility, failed-unit recovery, and restart confidence."

Winston (Architect): "The strongest architectural decision was restraint. The team relied on Dapr Workflow, actors, Redis AOF, and idempotent backend writes instead of adding a parallel persistence or queue mechanism."

Murat (Test Architect): "The quality story improved across the epic. The early stories leaned on skipped integration scaffolds, then Story 6.4 produced concrete restart and durability validation."

Paige (Technical Writer): "The operations docs became part of the feature, not an afterthought: rate limiting, failure recovery, and pipeline persistence each have dedicated guidance."

## What Went Well

- The team extended the existing `IngestionWorkflow` rather than creating new workflow variants. URL fetch, directory batching, rate limiting, failed-unit persistence, and restart durability all built on the same core pipeline.
- Security boundaries were treated as first-class requirements. Story 6.1 included SSRF protection, path canonicalization, empty production directory allow-list defaults, and redacted logging.
- Per-tenant concerns were kept explicit. Story 6.2 separated tenant rate ceilings and tenant extraction gates, avoiding shared hot paths where one tenant could dominate another.
- Recovery became operator-visible. Story 6.3 added failed-unit persistence, failed-unit listing, memory-unit failure details, and re-ingestion endpoints.
- Durability claims were backed by validation. Story 6.4 configured Redis persistence explicitly and added restart-focused integration coverage.
- Documentation tracked the operational model: `docs/operations/rate-limiting.md`, `docs/operations/failure-recovery.md`, and `docs/operations/pipeline-persistence.md`.

## Challenges

- Several early Epic 6 integration tests were intentionally skipped because the AppHost and integration fixture were not ready enough to support deterministic end-to-end validation.
- Story 6.1 accepted a Dapr retry limitation where some non-retryable URL fetch errors still consumed the standard retry path. That was documented, but it is still operationally inefficient.
- Story 6.2 introduced application-level jitter because the Dapr Workflow retry policy surface did not expose the needed jitter control. The implementation avoided a custom retry loop, but the compromise should stay visible.
- Story 6.3 added a large amount of recovery surface in one story: retry policies, failed-unit registry, counter actor, memory-unit endpoint, and re-ingestion endpoints. The scope was justified, but it created review density.
- Story 6.4 exposed that durable Redis changes alter test isolation assumptions. Unique tenant and case IDs became important, and some cleanup gaps remain deferred.
- AppHost and integration project baseline issues appeared in multiple story notes. The team handled them as known constraints, but they created friction for confidence gathering until Story 6.4.

## Key Insights

1. The ingestion pipeline is strongest when every new capability is expressed as a workflow activity, actor state, or backend idempotency rule, not as a separate orchestration model.
2. "Done" for resilience work means behavioral proof. Story 6.4 changed the quality bar by validating restart behavior instead of relying on architectural intent.
3. Operator visibility is part of reliability. Failed-unit persistence, clear failure details, and re-ingestion endpoints made failures actionable.
4. Documentation should land with operational capabilities. Epic 6 docs now explain the actual runtime contract instead of leaving operators to infer it from code.
5. Integration-test infrastructure is a dependency, not a side concern. Earlier skipped tests were acceptable only because later work closed the most important evidence gaps.

## Previous Retrospective Follow-Through

No Epic 5 retrospective document was found under `_bmad-output/implementation-artifacts`. Because of that, this retro has no direct Epic 5 action-item follow-through to assess.

Epic 4 retrospective had already flagged that Epic 5 needed stronger tenant-safety verification and auth-related scope clarity. Epic 6 indirectly benefited from that mindset: tenant isolation and per-tenant load behavior were repeatedly called out in the story acceptance criteria and tests.

## Next Epic Preparation

The nominal next epic after Epic 6 is Epic 7: CLI & Developer Experience. At the current sprint-status state, Epic 7 is already marked `done`, so this section is a readiness and continuity assessment rather than a future kickoff plan.

Epic 7 depended on Epic 6 in concrete ways:

- CLI ingestion commands needed the URL and directory endpoints from Story 6.1.
- CLI status and recovery flows needed failed-unit visibility and re-ingestion from Story 6.3.
- Developer trust in CLI operations depended on the durability and persistence evidence from Story 6.4.
- Error and guidance text in Epic 7 had to reflect the real operational behavior documented during Epic 6.

The carried-forward lesson for the current post-MVP path is simple: operational stories should include enforcement and validation, not only docs and conventions.

## Readiness Assessment

Testing and Quality: strong for non-integration and focused integration coverage. Story records show passing fast suites and dedicated persistence validation. Some integration scaffolds remain intentionally skipped or deferred.

Deployment and Release State: Epic 6 shipped project-local capability and validation, but the broader release path is governed by later epics and the post-MVP operations plan.

Stakeholder Acceptance: sprint status marks the epic and all stories as `done`; no conflicting stakeholder feedback was found in the reviewed artifacts.

Technical Health: solid overall. The key residual risks are deferred harness cleanup, workflow-history retention, non-retryable retry waste, and test isolation around persistent Redis volumes.

Unresolved Blockers: none blocking Epic 6 retrospective closure.

## Action Items

1. Keep retry-classification debt visible.
   Owner: Amelia (Developer)
   Category: Technical debt
   Success criteria: deferred-work or follow-up story explicitly tracks the non-retryable URL error retry behavior and its re-open trigger.

2. Preserve integration evidence as the standard for resilience work.
   Owner: Murat (Test Architect)
   Category: Quality
   Success criteria: future resilience stories include at least one behavioral validation path for restart, replay, degradation, or recovery claims when applicable.

3. Tighten persistent-test cleanup guidance.
   Owner: Winston (Architect)
   Category: Test architecture
   Success criteria: test-harness guidance documents how persistent Redis volumes, unique tenant/case IDs, and cleanup gaps should be handled.

4. Keep operations docs linked from developer-facing entry points.
   Owner: Paige (Technical Writer)
   Category: Documentation
   Success criteria: README and operations docs continue to point to rate limiting, failure recovery, and pipeline persistence as canonical references.

5. Carry the Epic 6 discipline into operations work.
   Owner: John (Product Manager)
   Category: Process
   Success criteria: post-MVP operations stories distinguish enforceable checks from advisory guidance in their acceptance criteria.

## Significant Discovery Check

No discovery from Epic 6 requires changing the Epic 7 direction. Epic 7 was the correct follow-on because the ingestion capabilities needed a polished developer surface.

For the current project state, the more relevant discovery is post-MVP: reliability claims should stay tied to executable validation. That aligns with the already-scaffolded Epic 12 focus on release and operations foundation.

## Commitments

- Treat Dapr Workflow and actors as the canonical orchestration and state model for ingestion resilience.
- Keep failed ingestion recoverable and visible rather than relying on logs alone.
- Avoid introducing custom persistence mechanisms unless the existing architecture is proven insufficient.
- Maintain operations documentation alongside runtime behavior.
- Prefer concrete validation artifacts for reliability claims.

## Closure

Amelia (Developer): "Epic 6 is complete from a story perspective and ready to close retrospectively."

Alice (Product Owner): "The outcome is stronger than the individual feature list. Operators can now see, recover, and trust ingestion behavior."

Winston (Architect): "The architectural direction held. We validated the existing model instead of replacing it."

Murat (Test Architect): "Residual risk exists, but it is named and bounded. That is a healthy close."

Jerome (Project Lead): "Epic 6 retrospective requested and recorded."

