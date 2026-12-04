---
type: "retrospective"
epic: "epic-rag-retrieval-quality-and-correctness"
title: "RAG Retrieval Quality & Correctness retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-22-retro-2026-07-05.md"]
---

# RAG Retrieval Quality & Correctness retrospective

## epic-22-retro-2026-07-05

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-22-retro-2026-07-05.md`

# Epic 22 Retrospective: RAG Retrieval Quality and Correctness

Project: Hexalith.Memories
Facilitator: Amelia (Senior Software Engineer)
Project Lead: Jerome
Recorded: 2026-07-05
Status: Complete
Mode: Autonomous artifact-based retrospective for the explicitly requested Epic 22.
Source evidence: `sprint-status.yaml`; stories 22.1-22.7; `epic-21-retro-2026-07-05.md`; `epics.md`; `architecture.md`; `prd.md`; `research/architecture-audit-2026-07-04.md`; current implementation under `src/`; focused tests under `tests/`.

---

## Epic Review

Epic 22 closed the retrieval-quality remediation cluster from the architecture audit. The epic fixed semantic pagination, bounded graph traversal, pushed graph scope into RediSearch query execution, made hybrid pagination honest, preserved case attribution through fusion, selected weighted reciprocal-rank fusion with an explicit BM25STD syntactic scorer, hardened case-scoped graph paths, preserved post-filter semantic recall, and completed the stranded natural-language axis, highlight, weight, and post-fusion reranker surfaces.

Completed registered stories: 7 of 7.

| Story | Result | Validation signal |
|---|---|---|
| 22.1 Semantic-Axis Pagination | `axis=semantic` now honors offset by fetching the required candidate window and slicing after enrichment. | Server search tests, contract/client/MCP focused tests, RedisStack regression source added. |
| 22.2 Bounded, Cancellable Graph Traversal | FalkorDB queries receive server-side timeout values, traversal results are limited, and default traversal uses semantic edge labels. | Graph builder, traversal, and graph-scoped search tests passed through xUnit v3 in-process runner. |
| 22.3 Graph-Scoped and Hybrid Pagination Correctness | Scoped RediSearch key pushdown, honest graph totals, hybrid candidate-window validation, and `PAGINATION_LIMIT_EXCEEDED` error mapping landed. | Search namespace tests, endpoint contract tests, and full server in-process regression passed. |
| 22.4 Fusion Case Attribution, Score Calibration and Pinned Scorer | Hybrid fusion carries case attribution, syntactic search pins `BM25STD`, and weighted RRF replaced weighted-average raw score fusion. | Fusion, syntactic, explain, hybrid, evidence packet, and endpoint tests passed. |
| 22.5 Case-Scoped Traversal Path Integrity | `BuildTraverseFromNode` now uses the all-path-node case predicate so a same-tenant cross-case bridge cannot satisfy case-scoped traversal. | Graph query builder tests passed; integration regression source added. |
| 22.6 Post-Filter Recall | Semantic and graph-scoped semantic search preserve metadata/source-type recall beyond the first KNN window without unbounded scans. | Server tests passed; integration source builds and direct Redis/FalkorDB proof was recorded during implementation. |
| 22.7 Retrieval Feature Completion | REST, CLI, and MCP accept `axis=nl`; hybrid can include NL explicitly; query/tenant fusion weights, highlighting, and `IResultFuser` landed. | Server, Contracts, CLI, MCP focused builds/tests passed; senior review added NL adapter coverage. |

Amelia (Developer): "Epic 22 is complete from the registered story set: seven stories, seven done rows, all reviewed, and each story tied to its audit finding."

Winston (Architect): "The major architecture change is in scoring semantics. Hybrid is now rank-based RRF instead of weighted averaging of incompatible raw magnitudes."

Murat (Test Architect): "The best quality signal is that each retrieval defect got a narrow regression harness, and review pushed the risky internals harder than the original happy paths."

Paige (Technical Writer): "The docs needed a close-out pass because the scoring model and NL-axis availability changed meaningfully during implementation."

## Delivery Summary

- Registered Epic 22 stories completed: 7 of 7.
- Epic 22 retrospective status before this document: `optional`.
- Epic 22 retrospective status after this document: `done`.
- Epic row before this document: `in-progress` with all registered stories `done`.
- Epic row after this document: `done`.
- Audit findings addressed: A8, A9, A29, A30, A48, A49, A50.
- Production incidents found in story records: none.
- Broad validation pattern: focused builds, xUnit v3 in-process test execution, integration source coverage, and story review validation. Normal VSTest remained blocked in this sandbox by local TCP-listener permissions in multiple stories. Docker/Testcontainers proof varied by environment; story records distinguish executed proof from compile-only proof.

## What Went Well

1. **The epic stayed narrow per audit finding.**
   Each story preserved the preceding retrieval guardrails instead of reopening adjacent concerns. This kept pagination, traversal, fusion, case scope, recall, and NL completion understandable as separate changes.

2. **RRF removed a fragile scoring assumption.**
   Story 22.4 stopped treating BM25, vector similarity, and graph proximity as directly comparable magnitudes. Rank-based fusion is deterministic, bounded, testable, and no longer depends on corpus statistics for hybrid ordering.

3. **Case and tenant boundaries remained visible.**
   Stories 22.3 and 22.5 added key validation and path-wide case predicates. Story 22.4 preserved case attribution through fusion. These changes carried forward the security/data-integrity work from Epics 20 and 21.

4. **Review caught real defects and evidence gaps.**
   Reviews fixed missing scoped-key validation, empty graph response query drift, missing timeout propagation, latency logging semantics, stale evidence tables, File List omissions, stale comments, and insufficient NL adapter coverage.

5. **Story 22.7 completed stranded capability without changing defaults recklessly.**
   `axis=nl` is usable through REST, CLI, and MCP, and hybrid can explicitly include NL. Default hybrid behavior remains stable unless callers opt into NL.

## Challenges

1. **File List and evidence hygiene recurred across the epic.**
   Multiple reviews corrected omitted files, stale evidence statuses, or changed automation artifacts. The pattern is process debt, not an isolated miss.

2. **Validation environment behavior was inconsistent.**
   Some integration proof executed in one implementation context, while review contexts hit Docker socket or NuGet-signature blockers. The story notes handled this transparently, but the project still needs a crisp validation-lane convention for retrieval and ingestion work.

3. **Raw Redis response parsing was a hidden edge.**
   Story 22.6 uncovered RESP2/RESP3 differences in scoped KNN parsing. Story 22.7 evidence indicates the syntactic raw path now handles RESP3 too, but this class of issue should stay on future raw-command checklists.

4. **Planning docs lagged implementation semantics.**
   PRD, architecture, CLI, MCP, EventStore, and README text still described older three-axis or weighted-average assumptions after implementation moved to RRF and exposed NL.

5. **Full solution validation still has an unrelated AppHost/EventStore dependency conflict.**
   Story records repeatedly show the non-retrieval AppHost duplicate assembly issue blocking full solution proof. That cannot be treated as a retrieval regression, but it does constrain confidence for upcoming ingestion work.

## Previous Retrospective Follow-Through

Epic 21 recorded five action items. Epic 22 completed two, left two open, and made one partially applicable but not closed.

| Epic 21 action item | Epic 22 outcome | Status |
|---|---|---|
| Reconcile the consistency inspect opaque-ID contract across docs and API messaging. | Not addressed by Epic 22; retrieval work did not touch the consistency inspect surface. | Open |
| Preserve EventStore command-boundary and projection workflow guards while Epic 22 changes retrieval and case attribution code. | Completed. Story scopes repeatedly excluded EventStore mutation changes and preserved read-model/projection framing. | Done |
| Keep key-schema literal guards in the Epic 22 close-out checklist. | Completed. Stories preserved `IndexSchemaDefinitions`, added scoped key validation, and did not reintroduce production key literals. | Done |
| Provide a runnable or explicitly accepted infrastructure lane for RedisStack migration integration tests. | Not addressed by Epic 22; retrieval integration proof improved, but migration-lane ownership remains open. | Open |
| Add review-found workflow/runtime defects to future remediation story checklists. | Partially applied through story notes, but no durable checklist update was verified. | Open |

Amelia (Developer): "The two Epic 21 items that mattered directly to retrieval were followed: EventStore boundaries were preserved, and key-schema centralization stayed intact."

Winston (Architect): "The consistency inspect item should remain open. It was not a retrieval concern and should not be declared complete by proximity."

## Next Epic Preparation

Next epic: **Epic 23: Ingestion Pipeline Scalability and Resilience**.

Epic 23 closes A11, A12, A13, A14, A15, A33, A34, A35, and A51. It depends on retrieval behavior indirectly because chunking, batch embedding, provider strategy, and re-ingestion all feed the indexes that Epic 22 made more exacting.

Preparation needed:

- Respect sprint-status execution order: Story 23.9 must execute before Story 23.1 because chunking consumes the provider batch API.
- Preserve Epic 22 retrieval contracts while changing ingestion output: semantic, NL, syntactic, and graph indexes must still satisfy pagination, RRF, case attribution, source-type recall, and case-scoped traversal assumptions.
- Treat workflow-history reduction and claim-check design as architecture-sensitive work because Story 23.2 changes payload movement across durable orchestration.
- Keep provider strategy and rate-limit work aligned so batch APIs do not bypass per-tenant admission control.
- Resolve or explicitly disposition the AppHost/EventStore duplicate assembly validation blocker before relying on full-solution proof for ingestion changes.

Epic update required for Epic 23: **No**. The plan already identifies the provider-strategy dependency and sprint-status already records the authoritative execution order. The preparation risk is validation and guard preservation, not a fundamental plan change.

## Readiness Assessment

**Testing and quality:** Accepted for retrospective closure. Focused server, contract, CLI, and MCP suites passed where story scope required them. Integration execution was present for some paths and source/build-verified for others, with sandbox blockers recorded explicitly.

**Deployment and release state:** Epic 22 changed production-relevant retrieval behavior: pagination windows, graph traversal bounds, scoped RediSearch key execution, hybrid scoring, case attribution, source-type recall behavior, NL-axis dispatch, query/tenant fusion weights, highlighting, and post-fusion reranking seam.

**Stakeholder acceptance:** Epic 22 was explicitly requested through the approved 2026-07-04 audit remediation proposal and all registered story rows are `done`.

**Technical health:** Retrieval correctness is materially stronger. Remaining high-risk clusters now sit mostly in Epic 23 ingestion scalability, Epic 24 observability/performance/isolation, Epic 25 factorization, Epic 26 CI/deployment readiness, and carried operational validation blockers.

**Unresolved blockers for retrospective closure:** None.

**Unresolved blockers for production exposure:** Full solution validation remains constrained by the AppHost/EventStore duplicate assembly issue; Docker/Testcontainers access must be available in the chosen validation lane for Redis/FalkorDB integration proof.

## Action Items

| # | Action | Owner | Category | Success criteria |
|---|---|---|---|---|
| 1 | Add an explicit File List and evidence-table pre-review check to future remediation story close-out. | Amelia, Murat | Process / Review | Future story reviews stop finding omitted changed files, stale evidence statuses, or unlisted automation artifacts. |
| 2 | Carry Epic 22 retrieval invariants into Epic 23 ingestion stories. | Amelia, Winston, Murat | Architecture / Testing | Epic 23 changes preserve RRF semantics, `axis=nl`, scoped key validation, source-type recall, case attribution, and path-wide case scope. |
| 3 | Resolve or explicitly accept the AppHost/EventStore duplicate assembly validation blocker before using full-solution build as ingestion close-out evidence. | Amelia, Winston | Build / Validation | Story records either show a clean full-solution build or name an accepted blocker with owner and reopen trigger. |
| 4 | Keep raw Redis command response parsing on review checklists for search and ingestion indexing changes. | Amelia, Murat | Testing / Compatibility | Raw `FT.SEARCH` paths are covered for RESP2 and RESP3 reply shapes when changed. |
| 5 | Keep Story 23.9 before Story 23.1 in story creation and implementation. | Amelia | Planning / Sequencing | Provider batch API exists before content chunking consumes it. |

## Team Agreements

- Retrieval changes must preserve tenant and case boundaries in both query construction and fused output attribution.
- Hybrid scores are rank-contribution scores; docs and explain output must not describe them as raw BM25, cosine, or graph magnitudes.
- Integration blockers are recorded as environment or dependency blockers only when focused unit/build evidence still proves the story-owned code path.
- File List, evidence table, and sprint-status synchronization are part of done, not review cleanup.
- Epic 23 ingestion changes must treat retrieval contracts as downstream consumers of ingestion output.

## Documentation Follow-Up Candidates

The retrospective identified these documentation areas for verification against code:

- `_bmad-output/initiative-memories/prd-memories/prd-memories.md` retrieval scoring and NFR24 semantics.
- `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md` fusion algorithm and testability semantics.
- `docs/dev/cli-output-formats.md` hybrid explain output and per-axis score meanings.
- `docs/dev/mcp-server.md` MCP `search_memory` axis list.
- `docs/dev/eventstore-integration.md` natural-language axis availability.
- `README.md` CLI search capability summary.
- `docs/dev/evidence-packet.md` packet mapping.
- `docs/operations/embedding-providers.md` NL index and migration text.
- `docs/operations/deployment-configuration.md` configuration contract.
- `docs/dev/consistency.md` consistency inspect contract.

Verification results and applied updates are recorded in `_bmad-output/implementation-artifacts/epic-22-doc-update-verification-2026-07-05.md`.

## Closure

Amelia (Developer): "Epic 22 is reviewed and ready to close. Retrieval now paginates, scopes, fuses, attributes, filters, and exposes NL capability with much stronger guarantees."

Winston (Architect): "The next risk is ingestion output quality. Epic 23 has to feed the retrieval contracts we just hardened."

Murat (Test Architect): "The validation story is clear: focused proof is strong, but full-stack lanes need clean ownership."

Paige (Technical Writer): "The docs are now aligned with RRF and NL-axis behavior, and discarded candidates are recorded."

Jerome (Project Lead): "Approved. Close Epic 22 and proceed with the Epic 23 handoff."

