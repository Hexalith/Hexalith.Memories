---
type: "retrospective"
epic: "epic-embedding-provider-pluggability-vector-migration"
title: "Embedding Provider Pluggability + Vector Migration retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-13-retro-2026-05-03.md"]
---

# Embedding Provider Pluggability + Vector Migration retrospective

## epic-13-retro-2026-05-03

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-13-retro-2026-05-03.md`

# Epic 13 Retrospective: Embedding Provider Pluggability + Vector Migration

Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Recorded: 2026-05-03
Status: Complete
Source evidence: `sprint-status.yaml`, Epic 13 story records 13.1 through 13.7, Epic 12 retrospective, `epics.md`, `prd.md`, `architecture.md`, `deferred-work.md`, and embedding provider docs.

## Epic Review

Epic 13 extended the embedding subsystem from Google-only operation to a provider-aware design that supports a self-hosted Ollama gateway protected by OIDC client credentials, additive tenant configuration, Path A vector migration tooling, provider-aware integration coverage, and operator documentation.

Completed stories:

- 13.1 Extend EmbeddingProviderDefaults to Accept Ollama
- 13.2 Implement OidcTokenProvider
- 13.3 Extend EmbeddingClient to Support Ollama
- 13.4 Extend TenantEmbeddingConfig with Additive OIDC Fields
- 13.5 Surface New Fields via TenantConfigurationActor
- 13.6 Vector Migration Tool
- 13.7 Integration Tests, Aspire Fixtures & Operator Deployment Guide

Amelia (Developer): "Epic 13 is complete from a story perspective: all seven planned stories are marked done, and the retrospective is now recorded."

Alice (Product Owner): "The business result is clear: the project can operate a self-hosted embedding path while retaining Google as an opt-in provider."

Winston (System Architect): "The important architecture result is that provider pluggability is real, but it is not just a provider string. Config, secrets, dimensions, migration, and integration proof all move together."

Murat (Test Architect): "The quality result is strong because every story went through adversarial review and the final integration story proves both the default Google fake path and the Ollama OIDC fake path."

Paige (Technical Writer): "The operator journey now has a guide instead of tribal knowledge: provider choices, gateway contract, Keycloak setup, DAPR secrets, migration commands, and troubleshooting are in one place."

## Delivery Summary

- Stories completed: 7 of 7
- Retrospective status before this document: `optional`
- Retrospective status after this document: `done`
- Provider capability added: `ollama` with `qwen3-embedding:4b` and 2560-dimension vectors
- Existing provider preserved: Google default path and fake-provider regression remain covered
- New security surface: OIDC client credentials, bearer-token consumption, DAPR secret lookup, and redaction checks
- Migration approach delivered: Path A drop-and-reindex tooling with dry-run, live tenant migration, resume markers, failure recording, and operator output
- Final proof: provider-aware Aspire fixture mode, deterministic Ollama/OIDC fakes, Ollama end-to-end path, docs link/redaction checks, focused integration tests, and full solution build
- Deferred-work status: Epic 13 review debt is tracked as `13.1-RV*` through `13.7-RV*` with re-open triggers

## What Went Well

1. The epic respected the phased dependency chain.

   Story 13.6 waited for 13.2, 13.3, 13.4, and 13.5. Story 13.7 waited for 13.6. That prevented integration and migration work from inventing contracts before the lower layers existed.

2. Google behavior stayed protected while Ollama was added.

   Story 13.1 preserved Google defaults and validation. Story 13.3 preserved Google dispatch. Story 13.7 kept the default Google/fake ingestion regression green while adding the Ollama OIDC path.

3. Secret discipline improved across multiple layers.

   OIDC secrets remain in DAPR secret storage. Bearer tokens and client secrets are not persisted or exposed through tenant APIs. Reviews repeatedly converted weak substring checks into assertions against actual secret/token values.

4. The review process caught real behavioral risks.

   Examples include OIDC cache races, redaction-before-truncation, refreshed-token redaction, BaseUrl validation branches, actor serialization shape, migration confirmation gates, live-migration ordering, YAML injection in test secret names, fake-server races, and timeout payload scrubbing.

5. The migration story became operationally explicit.

   Story 13.6 turned a risky provider/dimension change into an operator surface with dry-run inventory, explicit live mode, per-tenant handling, progress/failure summaries, and resume metadata.

6. Documentation landed with the final proof story.

   `docs/operations/embedding-providers.md` and `docs/dev/embedding-providers.md` describe the provider matrix, gateway contract, OIDC/Keycloak setup, secret-store layout, migration path, and test surfaces.

## Challenges

1. "Provider pluggability" hid cross-cutting complexity.

   The provider switch touched defaults, validation, HTTP request shape, token acquisition, actor state, endpoint serialization, Redis Vector dimensions, migration safety, integration fixtures, and operator docs. Future provider work should assume this full surface from the start.

2. Security findings repeated across stories.

   Secret and bearer redaction appeared in 13.2, 13.3, 13.5, 13.6, and 13.7. The system handled the findings, but the repetition suggests a shared redaction policy and test helper would reduce risk.

3. Migration safety required design correction during review.

   Story 13.6 changed confirmation gates, mutation ordering, rollback wording, index recreation cleanup, field preservation, progress accounting, and failure taxonomy during review. This was valuable, but it shows migration stories need sharper pre-dev acceptance boundaries.

4. Deferred hardening grew materially.

   The accepted deferred set includes OIDC cancellation and HttpClient lifecycle, transport exception wrapping, circuit-breaker behavior, provider/model registry hardening, migration-vs-ingestion race handling, redactor shape expansion, test fixture cleanup, and sprint-status line length.

5. Submodule discipline was stressed.

   Story 13.5 accepted an innocuous `Hexalith.EventStore` pointer drift in place, but documented that future feature commits should not bundle submodule pointer movement without explicit scope.

6. Local aggregate validation remained noisy.

   Focused and relevant lanes were strong. Some broad aggregate runs did not complete locally, so story records correctly separated proven lanes from unproven aggregate attempts.

## Previous Retrospective Follow-Through

Epic 12 set guardrails for Epic 13. Follow-through was strong:

| Epic 12 commitment | Epic 13 outcome | Status |
|---|---|---|
| Review highest-risk Epic 12 deferred items before migration tooling | Story 13.6 explicitly reused the no-hidden-tolerance posture and recorded migration-specific deferred risks | Completed |
| Carry structured failure-summary patterns into migration tooling | Story 13.6 added dry-run/live/resume/failure summaries and per-tenant error categorization | Completed |
| Preserve story-file-scope enforcement | Story records repeatedly called out file scope, prerequisite gates, and out-of-scope work; one submodule drift was documented rather than hidden | Mostly completed |
| Keep release-lane baseline filters visible | No Epic 13 evidence introduced new accepted release-lane baseline filters | Completed |
| Re-check telemetry-style isolation before new embedding tests | Story 13.7 used unique canary data and deterministic fakes for the Ollama path | Completed |

Amelia (Developer): "Epic 12's lessons were not just written down; Epic 13 used them. The strongest carry-over was explicit scope and operator-visible failure behavior."

Murat (Test Architect): "The weak point is not follow-through. It is that repeated security and fixture hardening findings show we need shared helpers, not just story-local fixes."

## Significant Discoveries

1. Embedding providers are operational domains, not simple adapters.

   Adding Ollama required tenant state migration, Redis Vector schema changes, OIDC token management, gateway contracts, DAPR secrets, fake infrastructure, and operator runbooks. Future provider additions need an explicit story chain or sprint change proposal.

2. Provider/model/dimension validation should move toward a registry.

   Story 13.1 exposed cross-pollination risk. Story 13.4 tightened the regex and non-Ollama OIDC behavior, but a full provider-to-model-to-dimensions allowlist remains deferred for the next provider/model expansion.

3. Path A migration is acceptable for current data assumptions, but live coordination remains a known risk.

   Story 13.6 intentionally did not solve concurrent ingestion racing migration. That is the most important operational caveat before any live tenant migration with meaningful traffic.

4. OIDC runtime hardening has clear re-open triggers.

   Leader cancellation, handler rotation, concurrent forced refresh, stale secret rotation, and persistent 401 behavior are not story blockers, but they are the correct hardening list for production stress.

5. The current roadmap has no Epic 14 definition in `epics.md`.

   No concrete next-epic plan update is required. The Epic 13 lessons should be treated as entry criteria for the next provider, migration, or operations epic.

Amelia (Developer): "Epic update required for Epic 14: no defined Epic 14 exists."

Winston (System Architect): "Planning update required for future provider work: yes. Treat provider additions as migration-and-operations work unless proven otherwise."

## Readiness Assessment

Testing and quality: Strong for story closure. Focused tests, relevant Server.Tests slices, integration tests, docs link/redaction checks, and full solution builds are recorded across the stories. Broad local aggregate attempts were not always conclusive, and the story records do not overclaim them.

Deployment and release state: Story complete, not equivalent to a certified live operator migration. The operator guide and migration tool are ready for controlled use, with concurrent ingestion risk and OIDC hardening explicitly tracked.

Stakeholder acceptance: Sprint status marks all seven Epic 13 stories as `done`; no conflicting acceptance signal was found in the artifacts.

Technical health: Improved in provider abstraction, tenant configuration, migration tooling, and integration harnesses. Deferred hardening is visible and bounded by re-open triggers.

Unresolved blockers: None blocking retrospective closure. The biggest carry-forward risks are migration-vs-ingestion coordination, provider registry hardening, OIDC lifecycle hardening, and shared redaction/test-fixture cleanup.

Dana (QA Engineer): "From a quality perspective, Epic 13 closes cleanly as implementation work. For production migration, I would still require a controlled operator verification pass using the runbook."

Charlie (Senior Dev): "The codebase is stronger, but the provider surface is now broad enough that ad hoc provider additions would be risky."

## Action Items

| Action | Owner | Success criteria |
|---|---|---|
| Create a provider/model/dimension registry proposal before adding another embedding model or provider | Winston and Amelia | Validation no longer relies on scattered provider/model checks; cross-provider combinations have explicit tests or an explicit deferral |
| Triage OIDC runtime hardening as one package | Amelia and Murat | 13.2-RV1 through 13.2-RV8 plus 13.3-RV9, 13.3-RV14, and 13.3-RV15 are either promoted, explicitly deferred again, or closed with evidence |
| Define live migration coordination rules | Winston and Amelia | Concurrent ingestion during migration has a documented policy, either by blocking ingestion, detecting mixed-provider output, or proving why the risk is accepted |
| Extract shared secret/bearer redaction test helpers | Murat and Amelia | OIDC provider, embedding client, migration tool, and integration fixture tests assert against actual sensitive values through a shared pattern |
| Clean up test fixture hardening debt from 13.7 | Murat | Redis polling, temp DAPR config cleanup, repository-root helper duplication, and embed-request count rationale are triaged with re-open triggers honored |
| Preserve submodule pointer discipline | Amelia | Future feature commits do not bundle submodule pointer changes unless the story explicitly owns that scope; otherwise use a separate chore commit |
| Shorten sprint-status history comments through a documented convention | Paige and Amelia | Future status updates remain readable and tools do not have to parse extremely long logical lines |

## Preparation For The Next Work

No Epic 14 definition was found. Preparation therefore applies to the next provider, migration, or operations epic:

- Review Epic 13 deferred-work entries before selecting new provider work.
- Treat production migration as an operator-controlled change, not a normal configuration edit.
- Keep Google regression coverage in place when expanding Ollama coverage.
- Require fake-first deterministic integration coverage before any external provider certification.
- Keep local/no-auth Ollama documented as config-schema only unless the runtime dispatch contract changes.
- Keep DAPR secret-name exposure separate from secret-value handling in every API and test.

Alice (Product Owner): "The product direction remains sound. The next planning step is choosing whether we harden this path for live migration or move to another roadmap area."

Winston (System Architect): "If we harden, we start with migration coordination and OIDC lifecycle. If we expand providers, we start with the registry."

## Team Agreements

- Provider additions require a full cross-layer checklist: defaults, config, validation, client dispatch, secrets, migration, integration fixtures, operator docs, and deferred-work triage.
- Do not treat vector dimensions as a benign setting; provider/model/dimension changes are migration events.
- Redaction tests must assert against actual sensitive values, not incidental substrings.
- Story prerequisites must be enforced in both sprint status and story artifacts before dependent implementation starts.
- Migration tools must be explicit about dry-run, live mode, resume behavior, failure recording, and operator verification.
- Defer consciously with re-open triggers; do not hide hardening debt inside vague "future work" notes.

## Closure

Amelia (Developer): "Epic 13 is reviewed and closed from a retrospective perspective. The document is saved, and the sprint status retrospective key is marked done."

Alice (Product Owner): "The self-hosted embedding path is now a real product capability."

Winston (System Architect): "The architecture holds, with known hardening points clearly named."

Murat (Test Architect): "The test strategy is strong enough for story closure and honest about the remaining operational risks."

Paige (Technical Writer): "The operator documentation now explains the actual journey instead of assuming the operator can infer it."

Jerome (Project Lead): "Epic 13 retrospective recorded."

