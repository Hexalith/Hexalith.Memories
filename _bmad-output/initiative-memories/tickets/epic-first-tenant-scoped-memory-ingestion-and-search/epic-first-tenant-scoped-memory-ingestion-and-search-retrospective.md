---
type: "retrospective"
epic: "epic-first-tenant-scoped-memory-ingestion-and-search"
title: "First Tenant-Scoped Memory Ingestion and Search retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-1-retro-2026-04-27.md"]
---

# First Tenant-Scoped Memory Ingestion and Search retrospective

## epic-1-retro-2026-04-27

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-1-retro-2026-04-27.md`

# Epic 1 Retrospective: Foundation, Ingestion & Graph Edge Indexing

Date: 2026-04-27
Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome

## Epic Summary

Epic 1 established the Hexalith.Memories foundation: Aspire orchestration, DAPR Workflow and Actors, Contracts.V1, Kreuzberg extraction, Google embedding integration, three-backend indexing, full ingestion workflow orchestration, and per-tenant embedding provider configuration.

Sprint status marks Epic 1 and all seven stories as done:

- 1.1 Project Scaffolding and Single-Command Boot
- 1.2 Memory Unit Domain Model and Contracts
- 1.3 Content Extraction via Kreuzberg
- 1.4 Embedding Generation
- 1.5 Three-Backend Indexing
- 1.6 Ingestion Workflow Orchestration
- 1.7 Embedding Provider Configuration

No previous epic retrospective exists because this is Epic 1.

## Team Discussion

Amelia (Developer): "Jerome, the status file confirms Epic 1 is complete. All seven stories are done, and the retrospective was still optional before this session."

Winston (Architect): "The important result is that the system spine exists now. We have Contracts.V1, DAPR workflow orchestration, tenant-aware backends, and a graph safety boundary."

Murat (Test Architect): "The story records show a pattern I like: review findings were not hand-waved. Most were fixed, and the remaining risks were explicitly deferred."

John (Product Manager): "Epic 2 depends directly on this work. Search, fusion, explain mode, and benchmarks only make sense if Epic 1's indexing contracts are stable."

Amelia (Developer): "There is one open validation gap from Story 1.6: sidecar-restart resume behavior is required by AC5, but the current integration coverage does not evidence it. That is not blame. It is a system-level validation item we need to carry forward."

Jerome (Project Lead): "Epic 1 is accepted for retrospective based on sprint-status and story records."

## What Went Well

1. The architecture spine landed incrementally.
   Story 1.1 created the solution, Aspire AppHost, DAPR sidecar wiring, Redis Stack, FalkorDB, ServiceDefaults, and submodule detection. That gave every later story a concrete execution base.

2. Contracts became a stable shared language.
   Story 1.2 established MemoryUnit, GraphEdge, metadata, error response, enum serialization, and JSON round-trip tests. Later stories extended Contracts.V1 instead of bypassing it.

3. Risky integrations were wrapped behind focused activities.
   Kreuzberg extraction, embedding generation, and indexing each shipped as DAPR workflow activities with direct tests and clear exception propagation.

4. The graph safety boundary was introduced early.
   `IGraphQueryBuilder` and `GraphQueryBuilder` prevented raw Cypher construction from leaking into activities. Review findings tightened edge labeling, duplicate relationship handling, tenant graph checks, and injection resistance.

5. Story reviews improved the implementation materially.
   Review findings caught real issues: metadata not persisted into indexes, inconsistent tenant validation, index dimension drift, compensation failure context loss, raw graph query construction, request size enforcement, and API-key caching scope.

6. Provider configuration adapted to current platform reality.
   Story 1.7 moved from the deprecated Google model reference to configurable `gemini-embedding-001` defaults, while preserving 768-dimension compatibility and reindex warnings.

## Challenges

1. Validation responsibilities drifted until review forced consolidation.
   Story 1.6 had duplicated and inconsistent validation across the API endpoint and workflow activity. The fix introduced centralized ingestion validation and JSON option alignment.

2. Cross-backend consistency required more care than initial tasks implied.
   The workflow needed tracked compensation, post-index failure rollback, failure details, consistency checks, and dedup persistence ordering. These were not optional details; they are the core of FR6 and FR13.

3. Some requirements were accepted by story status before evidence was complete.
   Story 1.6 still has an unchecked review patch for sidecar-restart resume evidence. The implementation may be correct, but the evidence is not captured in the current integration coverage.

4. Index creation inside indexing activities is known technical debt.
   Story 1.5 documents that `FT.CREATE` inside each indexing activity is acceptable for MVP but should move to tenant provisioning. This affects Epic 2 because search stories must rely on stable schema assumptions.

5. Documentation and planning artifacts have naming drift.
   The implemented canonical index names are `{tenantId}:memories:idx` and `{tenantId}:memories:vec`. Some planning text still references older `{tenantId}:syntactic` and `{tenantId}:semantic` names. Epic 2 search work should use the implemented names.

6. Byte payloads in workflow state remain an accepted MVP constraint.
   Stories 1.3 and 1.6 both document inline byte payloads in DAPR workflow state. This is acceptable for the current scope but should not be forgotten as ingestion volume grows.

## Key Lessons

1. Put system invariants in one place.
   Tenant ID shape, metadata confidence, payload size, and JSON options should be enforced by shared validators or composition-level configuration, not repeated ad hoc.

2. "Done" needs evidence for operational behavior.
   Durable workflow resume, compensation, and consistency behavior need explicit tests or recorded verification. A design assumption is not enough for reliability requirements.

3. Safety interfaces are valuable when they enforce a real boundary.
   `IGraphQueryBuilder` was justified because it prevents unsafe Cypher patterns. This is a good example of an interface that exists for correctness, not speculative extensibility.

4. Review findings should feed planning, not just patches.
   Epic 1 reviews exposed patterns that Epic 2 must account for: schema naming, backend availability, score provenance, and graph query safety.

5. Config changes need operational state.
   Story 1.7's `ReindexRequired` flag is the right shape: provider and dimension changes cannot be treated as simple mutable settings.

## Deferred And Carry-Forward Items

| Item | Source | Risk | Recommended handling |
|---|---|---|---|
| Sidecar-restart resume evidence missing | Story 1.6 review | Workflow durability requirement lacks explicit evidence | Add or record targeted validation before relying on workflow durability claims |
| Dedup keys have no lifecycle cleanup | Story 1.6 defer | Re-ingestion after deletion can be blocked by stale dedup state | Carry into consistency/deletion work |
| Duplicate dedup result does not verify target exists | Story 1.6 defer | Dedup can return a missing memory unit if state and backends diverge | Carry into consistency/deletion work |
| Index creation inside indexing activities | Story 1.5 tech debt | Search and tenant provisioning rely on schema stability that is not centrally owned | Move schema creation into tenant provisioning path |
| Contract serialization attributes missing systematically | Story 1.3 defer | Hexalith ecosystem consistency gap | Address as a contracts-hardening pass if required by package standards |
| Inline byte payloads in workflow state | Stories 1.3 and 1.6 defer | Larger payloads amplify workflow state size | Keep MVP ceiling enforced; revisit with reference-based payload storage |
| CaseId special-character validation weaker than TenantId | Story 1.6 defer | Potential inconsistency in key and query handling | Decide canonical CaseId format before deeper case features |
| Shared API key caveat for tenant rate limiters | Story 1.7 note | Per-tenant local budgets can still collide at provider quota | Document operational guidance; revisit when provider credential policy is formalized |

## Epic 2 Preview

Epic 2 is "Three-Axis Search, Fusion & Benchmark Validation." It depends directly on Epic 1 outputs:

- RediSearch and Redis Vector indexes created by Story 1.5
- FalkorDB graph nodes and typed edges created by Story 1.5
- `IndexInput`, `MemoryUnit`, metadata, source, embedding, and provider fields from Contracts.V1
- Full ingestion workflow from Story 1.6
- Tenant embedding config and dimensions from Story 1.7
- Graph query safety boundary from Story 1.5 and Story 1.6

Epic 2 must implement syntactic search, semantic search, graph-scoped search, score normalization, fusion, explain mode, and benchmark validation.

## Significant Discovery

Epic update recommended: yes, narrowly.

Reason: Epic 2 should be aligned to the implementation reality from Epic 1 before search work starts.

Required planning updates:

1. Treat `{tenantId}:memories:idx` and `{tenantId}:memories:vec` as canonical index names.
2. Confirm search stories use the actual GraphQueryBuilder/FalkorDB query patterns from Epic 1.
3. Reflect that vector dimensions are tenant-configured and can require reindex if changed.
4. Carry the sidecar-resume evidence gap as a validation prerequisite for reliability claims.
5. Decide how search handles consistency notes and backend presence when one axis is missing.

## Readiness Assessment

Testing and quality: Story-level tests are strong, with unit, contract, server, and targeted integration coverage. The explicit gap is sidecar-restart resume evidence in Story 1.6.

Deployment and operations: Aspire and DAPR local orchestration are established. Secret handling uses DAPR secret store patterns. External operational release concerns are outside Epic 1.

Stakeholder acceptance: Sprint status marks all Epic 1 stories done and the epic itself done.

Technical health: The codebase is usable for Epic 2, but the search stories should not assume index schemas or graph query shapes from stale planning text.

Unresolved blockers: No blocker prevents retrospective completion. The sidecar-resume evidence gap and index-schema ownership issue should be handled before Epic 2 depends on them as guarantees.

## Action Items

| ID | Action | Owner | Success criteria |
|---|---|---|---|
| A1 | Add explicit evidence for DAPR sidecar-restart workflow resume behavior, or document the verified scenario if an automated test remains impractical | Murat (Test Architect) | Story 1.6 AC5 has a concrete evidence link or tracked exception |
| A2 | Update Epic 2 planning references to use implemented index names and backend contracts | John (Product Manager) with Winston (Architect) | Epic 2 search stories reference `{tenantId}:memories:idx`, `{tenantId}:memories:vec`, and current graph query patterns |
| A3 | Create a schema ownership note for moving RediSearch and Redis Vector index creation out of indexing activities | Winston (Architect) | Tenant provisioning or follow-up work owns index creation and schema drift handling |
| A4 | Decide the canonical CaseId validation rule before case-scoped search and case management deepen | Amelia (Developer) with John (Product Manager) | A single CaseId rule is documented and reused by validators |
| A5 | Add the deferred Epic 1 items above to the active follow-up tracker if they are not already represented | Amelia (Developer) | No deferred item exists only inside a story file |

## Preparation For Epic 2

Critical preparation:

- Align Epic 2 story text with implemented index names and tenant-configured vector dimensions.
- Confirm the search services read the same Redis HASH fields written by `IndexSyntacticActivity` and `IndexSemanticActivity`.
- Define graph-scoped search behavior against current `MemoryUnit`, `Case`, and edge labels.
- Decide how explain mode represents missing, degraded, or inconsistent axes.
- Prepare benchmark ground truth that exercises syntactic, semantic, and graph relevance independently.

Parallel preparation:

- Review existing integration fixtures for deterministic Redis Stack and FalkorDB behavior.
- Make benchmark data setup reuse the ingestion workflow instead of bypassing it where practical.
- Capture a short developer note explaining how `ReindexRequired` affects semantic search validity.

Nice-to-have preparation:

- Add a planning artifact note that distinguishes MVP indexing shortcuts from intended tenant provisioning ownership.
- Add a compact table mapping Epic 1 output contracts to Epic 2 search inputs.

## Closing

Amelia (Developer): "Epic 1 is complete from the story-tracking perspective. The team shipped the core ingestion foundation and surfaced the right risks."

Winston (Architect): "The system is ready for Epic 2 if we align the search plan to the actual indexing contract."

Murat (Test Architect): "The main quality ask is evidence for workflow durability. Everything else is a tracked follow-up or planning alignment issue."

John (Product Manager): "The next epic should not start from stale assumptions. We update the story text, then search work has a solid base."

Amelia (Developer): "Retrospective complete. The lesson is clear: the foundation is usable, and the next success condition is disciplined alignment before building on it."

