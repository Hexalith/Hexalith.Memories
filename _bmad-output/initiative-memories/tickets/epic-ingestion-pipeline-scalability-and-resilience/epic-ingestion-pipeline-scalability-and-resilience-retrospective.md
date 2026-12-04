---
type: "retrospective"
epic: "epic-ingestion-pipeline-scalability-and-resilience"
title: "Ingestion Pipeline Scalability & Resilience retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-23-retro-2026-07-06.md"]
---

# Ingestion Pipeline Scalability & Resilience retrospective

## epic-23-retro-2026-07-06

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-23-retro-2026-07-06.md`

# Epic 23 Retrospective: Ingestion Pipeline Scalability and Resilience

Project: Hexalith.Memories
Facilitator: Amelia (Senior Software Engineer)
Project Lead: Jerome
Recorded: 2026-07-06
Status: Complete
Mode: Autonomous artifact-based retrospective for the explicitly requested Epic 23.
Source evidence: `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`; stories 23.9 and 23.1-23.8; `epic-22-retro-2026-07-05.md`; `_bmad-output/initiative-memories/archive-v6/epics.md`; `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md`; `_bmad-output/initiative-memories/prd-memories/prd-memories.md`; `_bmad-output/initiative-memories/architecture-audit-2026-07-04/architecture-audit-2026-07-04.md`; focused story validation records.

Note: No live stakeholder responses were provided during this run. Dialogue below is facilitation framing based on project artifacts, not quoted human feedback.

---

## Epic Review

Amelia (Developer): "Epic 23 is complete from the registered story set: nine story rows are done, and every story ties back to the ingestion scalability and resilience audit cluster."

Winston (Architect): "The epic changed the ingestion backbone without changing the domain identity model: base memory-unit identity stayed stable while payload movement, vectors, admission, and readiness got safer."

Murat (Test Architect): "The strongest signal is that every risky workflow or storage change came with focused regression coverage and senior review. The recurring weakness is still validation-lane availability outside the focused server suite."

Epic 23 closed audit findings A11, A12, A13, A14, A15, A33, A34, A35, and A51. It reinforced FR6, FR12, NFR5, and NFR22.

Completed registered stories: 9 of 9.

| Story | Result | Validation signal |
|---|---|---|
| 23.9 EmbeddingClient Provider Strategy | Split provider-specific request/auth/parse behavior behind `IEmbeddingProvider` and added ordered batch embedding. | Server builds and focused/full xUnit fallback passed; review fixed validation, retry-after, redaction, and Ollama count handling. |
| 23.1 Content Chunking and Batch Embedding | Added deterministic content chunks, batch raw embeddings, chunk-suffixed raw semantic vectors, semantic dedupe, graph-scope expansion, and chunk-aware cleanup/consistency/migration. | Focused and full server fallback passed; review fixed text-loss, bounded batch, and graph-scoped dedupe issues. |
| 23.2 Claim-Check Workflow Payloads | Moved large source, extracted text, chunk text, and vector payloads behind tenant-scoped references so workflow history stays slim. | Server, contract, serialization, and workflow payload tests passed; review fixed duplicate-path payload cleanup and File List hygiene. |
| 23.3 Retry-After-Aware 429 Orchestration | Provider rate-limit responses now use workflow-owned durable waits, and local rate-limiter reopen math was corrected. | Workflow, activity, actor, and integration-source checks passed; `git diff --check` passed. |
| 23.4 Non-URL Re-Ingestion | Failed file/event records retain source payload references when available and reject legacy or unavailable payloads clearly before claim. | Coordinator, registry, activity, workflow, endpoint, and full server fallback passed; review fixed event dedup-scoped payload handling. |
| 23.5 Rate-Limiter Admission Simplification | Replaced the production two-step ceiling/consume admission path with one actor admission operation and bounded tenant config caching. | Activity, actor, logic, cache, and full server fallback passed; review fixed first-use actor persistence count and stale comments. |
| 23.6 Directory-Batch Scalability | Added effective extension allowlist, bounded-parallel scheduling, bounded state checkpointing, deterministic final accounting, and unscheduled payload cleanup. | Directory, endpoint, scheduler, claim-check, and full server fallback passed; review fixed cancellation cleanup and token propagation. |
| 23.7 Index-Provisioning Ownership | Removed per-document `FT.CREATE`, warning noise, and blocking sleeps from indexing paths; added memoized per-tenant/schema readiness verification. | Server and Server.Tests builds passed; focused readiness/indexing/adapter/guard tests passed; integration tests remain blocked by existing AppHost/Docker constraints. |
| 23.8 Workflow Config Determinism | Captured retry and natural-language workflow options into durable inputs and removed mutable static config reads from `IngestionWorkflow`. | Scheduler, endpoint, annotation child workflow, replay-determinism, and source-guard coverage passed. |

## What Went Well

1. **The execution order protected the architecture.**
   Story 23.9 ran before Story 23.1, so chunking consumed a real batch API instead of creating provider-specific shortcuts.

2. **Workflow boundaries got cleaner.**
   Claim-check payloads, durable provider retry handling, non-URL source retention, and captured workflow config all moved side effects and mutable data out of orchestration.

3. **Tenant and memory-unit identity stayed stable.**
   Chunking changed raw semantic vector cardinality, but did not create new memory units, graph nodes, dedup identities, source lookup identities, or case activity identities.

4. **Review found important edge cases before closeout.**
   Review fixes covered whitespace-only chunk windows, graph-scoped semantic dedupe, duplicate-path payload cleanup, event dedup-scoped source payloads, actor first-use persistence, directory cancellation cleanup, and missing chunk readiness tests.

5. **Epic 22 retrieval invariants were carried forward.**
   Semantic pagination, graph scope, case attribution, NL axis behavior, scoped key validation, and post-filter recall were explicitly preserved while ingestion output changed.

## Challenges

1. **File List and evidence hygiene still needed review correction.**
   Several Epic 23 reviews fixed omitted files, stale test-summary artifacts, or incomplete File Lists. The review loop caught the issue, but the pre-review process did not reliably prevent it.

2. **Validation lanes remain split.**
   Focused server and contract validation were strong, but Story 23.7 still records the AppHost/EventStore.Aspire build blocker and unavailable RedisStack/Docker proof for integration tests.

3. **The workflow payload model became more nuanced.**
   Story 23.4 discovered that event source payloads may be scoped to the deterministic EventStore dedup workflow id while the failure record uses the generated memory-unit id. That was fixed, but it is now a critical invariant for future ingestion work.

4. **Hot-path optimizations introduced cache and readiness semantics that must stay visible.**
   Tenant embedding config caching and tenant index readiness caching have different safety rules. Future work must not blur those cache boundaries.

5. **Some story automation paths were unstable.**
   Story 23.8 needed direct fallback after child story/review sessions failed to produce source artifacts. The result is valid, but orchestration reliability remains a process concern.

## Previous Retrospective Follow-Through

| Epic 22 action item | Epic 23 outcome | Status |
|---|---|---|
| Add an explicit File List and evidence-table pre-review check to future remediation story close-out. | Applied through reviews, but not strong enough to prevent repeated File List corrections. | In progress |
| Carry Epic 22 retrieval invariants into Epic 23 ingestion stories. | Completed. Stories 23.1, 23.2, and 23.7 explicitly preserved retrieval, key-shape, and chunk/search invariants. | Done |
| Resolve or explicitly accept the AppHost/EventStore duplicate assembly validation blocker before using full-solution build as ingestion close-out evidence. | Not completed. Story 23.7 still records this as a blocker for integration validation. | Open |
| Keep raw Redis command response parsing on review checklists for search and ingestion indexing changes. | Completed for Epic 23 indexing and readiness work; raw Redis and schema behavior stayed on review evidence. | Done |
| Keep Story 23.9 before Story 23.1 in story creation and implementation. | Completed. `story_execution_order.epic-23` was followed. | Done |

Amelia (Developer): "We followed the sequencing and retrieval carry-forward commitments. The process gap is artifact hygiene before review, and the infrastructure gap is still full-stack validation."

## Next Epic Preparation

Next epic: **Epic 24: Observability and Performance Hardening**.

Epic 24 closes A19, A26, A36, and A46 and reinforces NFR28, NFR12, and NFR8. In current status tracking, the registered Epic 24 story rows are already marked `done`, while the epic row remains `in-progress` and retrospective remains `optional`.

Epic 24 depends on Epic 23 in these ways:

- Trace propagation must preserve the captured workflow config and claim-check payload references introduced in Epic 23.
- Read-path caching must not hide tenant isolation, payload retention, failed-unit, or rate-limit state changes.
- Physical isolation and verifier scaling must respect the tenant-scoped key/index ownership clarified by Story 23.7.
- Hot-path write amplification cleanup must preserve chunked raw semantic vector writes and source-payload cleanup semantics.

Preparation and closeout checks:

- Verify Epic 24 stories against Epic 23 workflow invariants: no mutable workflow config reads, no raw payload leakage into workflow history, and no bypass of `IIngestionWorkflowScheduler` without explicit captured config.
- Keep source-payload retention and unsupported non-URL re-ingestion behavior visible in any observability, status, or failure-recovery output.
- Treat the AppHost/EventStore.Aspire integration blocker as a validation-lane issue, not as an Epic 23 defect, but do not use full-stack proof language until that lane is available.
- Carry tenant index readiness and directory scheduling behavior into Epic 24 performance evidence.

Epic update required for Epic 24: **No**. Epic 23 did not reveal a planning assumption that invalidates Epic 24. It did reveal validation and invariant checks that Epic 24 closeout must honor.

## Readiness Assessment

**Testing and quality:** Accepted for retrospective closure. Every Epic 23 story has focused validation evidence and review closure. The known VSTest TCP-listener issue repeatedly required xUnit v3 in-process fallback. Story 23.7 explicitly could not run Redis-backed integration validation in this environment because of existing AppHost/EventStore.Aspire and Docker/RedisStack blockers.

**Deployment and release state:** Not verified by this retrospective. The artifacts prove implementation and focused validation, not production deployment.

**Stakeholder acceptance:** Not independently verified in this retrospective. The work was driven by the approved audit remediation scope, and all registered story rows are `done`.

**Technical health:** Materially stronger. The ingestion path now has provider strategies, batch embedding, chunked semantic storage, slim workflow payloads, durable provider retry handling, valid non-URL re-ingestion behavior, cheaper admission, scalable directory scheduling, tenant-owned index readiness, and deterministic workflow config.

**Unresolved blockers for retrospective closure:** None.

**Unresolved blockers for broader validation confidence:** The full-stack integration lane still needs a clean AppHost/EventStore.Aspire build path and available RedisStack/Docker execution.

## Action Items

| # | Action | Owner | Category | Success criteria |
|---|---|---|---|---|
| 1 | Turn File List and evidence-table checking into a pre-review source guard or checklist that runs before remediation story review. | Amelia, Murat | Process / Review | Reviews stop finding omitted changed files, stale evidence rows, or unlisted automation artifacts. |
| 2 | Keep Epic 23 ingestion invariants on Epic 24 and Epic 25 review checklists. | Amelia, Winston, Murat | Architecture / Testing | New observability, performance, and factorization work preserves claim-check payloads, captured config, chunked semantic vectors, source retention, index readiness, and single-operation admission. |
| 3 | Resolve or formally accept the AppHost/EventStore.Aspire integration validation blocker before treating full-stack Redis/FalkorDB proof as available. | Amelia, Winston | Build / Validation | Story records either show clean full-stack validation or name an accepted blocker with owner and reopen trigger. |
| 4 | Add an Epic 23 documentation verification pass for rate limiting, failure recovery, directory ingestion, index readiness, and workflow determinism. | Paige, Amelia | Documentation | Operator and developer docs match the implemented Epic 23 behavior. |
| 5 | Preserve deterministic workflow scheduling through `IIngestionWorkflowScheduler` or explicit captured config for every new ingestion entry point. | Amelia | Workflow / Architecture | No new ingestion path schedules `IngestionWorkflow` without durable captured retry/NL config and claim-check-safe input handling. |

## Team Agreements

- Provider behavior belongs behind provider strategies; workflows and activities should not regain provider-specific request or parse logic.
- Workflows orchestrate only; payload I/O, provider calls, state reads, and index readiness checks stay in activities or services.
- Base `MemoryUnitId` remains the domain identity. Chunk sequence belongs to raw semantic vector storage only.
- Tenant index creation belongs to tenant provisioning. Ingestion may verify readiness but must not create missing indexes on demand.
- Focused validation is acceptable when full-stack validation is blocked, but the blocker must be named precisely and not disguised as proof.

## Documentation Follow-Up Candidates

- `docs/operations/rate-limiting.md`
- `docs/operations/failure-recovery.md`
- Directory ingestion configuration and operational behavior.
- Index readiness/provisioning ownership notes.
- Workflow determinism guidance for future ingestion scheduling paths.

## Closure

Amelia (Developer): "Epic 23 is reviewed and ready to close. The ingestion pipeline is now safer under larger payloads, provider pressure, directory batches, and workflow replay."

Winston (Architect): "The next watchpoint is preserving those invariants while Epic 24 improves observability, physical isolation, and performance."

Murat (Test Architect): "The focused proof is solid. The remaining risk is the full-stack validation lane, and it is now explicit."

Paige (Technical Writer): "Documentation should follow the implemented behavior closely because rate limiting, failed-unit recovery, and payload retention changed in operator-visible ways."

Jerome (Project Lead): "Approved for artifact-based closeout."

