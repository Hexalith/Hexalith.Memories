---
type: "retrospective"
epic: "epic-case-management-and-memory-organization"
title: "Case Management & Memory Organization retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-3-retro-2026-04-28.md"]
---

# Case Management & Memory Organization retrospective

## epic-3-retro-2026-04-28

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-3-retro-2026-04-28.md`

# Epic 3 Retrospective: Case Management & Memory Organization

Date: 2026-04-28
Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome

## Epic Summary

Epic 3 delivered the case organization layer for Hexalith.Memories. It turned the raw retrieval engine from Epic 2 into structured, case-scoped memory with case creation, status and activity, member management, case-aware search, deletion, and annotations/corrections.

Sprint status marks Epic 3 and all six stories as done:

- 3.1 Create and List Cases
- 3.2 Case Status and Activity
- 3.3 Case Member Management
- 3.4 Case-Scoped and Cross-Case Search
- 3.5 Memory Unit Deletion and Case Deletion
- 3.6 Annotations and Corrections

Amelia (Developer): "Jerome requested the Epic 3 retrospective directly, and sprint-status confirms every Epic 3 story is done. The retrospective was still optional before this session."

Alice (Product Owner): "This epic is where the product stopped being just search infrastructure and became organized team memory."

Winston (Architect): "The central architectural move was making cases visible in Redis, FalkorDB, search contracts, activity streams, deletion paths, and annotations without breaking the existing ingestion and search spine."

Murat (Test Architect): "The review findings matter here. Several review patches caught behavior that would have looked fine in a happy path but failed under concurrency, retry, partial cleanup, or contract drift."

Jerome (Project Lead): "[Requested retrospective for Epic 3.]"

## What Went Well

1. Case identity became a real domain concept.
   Story 3.1 added the `Case` contract, creation/list/get endpoints, FalkorDB case nodes, and strict single-case ownership semantics. The team kept tenant ID trust at the route boundary and added AOT-safe JSON coverage early.

2. Case activity was added without blocking core workflows.
   Story 3.2 used Redis Streams for case activity and treated activity recording as best-effort. That avoided making observational logging a hard dependency for ingestion or search success.

3. Member operations used the right idempotency primitive.
   Story 3.3 used Redis `HSETNX` for idempotent member add, capped member growth, recorded member activity, and added concurrency coverage. Review patches hardened corrupt JSON, cap behavior, missing `memberType`, and duplicate activity risks.

4. Case-aware search aligned product behavior with the case model.
   Story 3.4 added case attribution, case grouping, source type filtering, metadata query support, and case existence validation before search. It also fixed the graph axis case filtering gap, which was the biggest search correctness risk in the story.

5. Deletion became visible and retriable.
   Story 3.5 set `CaseStatus.Deleting` before cleanup, deleted memory units across all three backends, deleted case member/activity keys, and used graph-driven memory-unit discovery. Review patches improved retry safety and coverage for wrong-case deletion, non-empty cleanup, and `CASE_DELETING` behavior.

6. Annotations reused the ingestion pipeline instead of creating a parallel path.
   Story 3.6 modeled annotations as memory units with server-generated `_system.` metadata, an `ANNOTATES` edge, search `annotationsCount`, listing endpoints, and cascade deletion. Review patches corrected annotation identity, status assumptions, listing behavior, dedup collisions, and missing validation.

7. The test surface grew with the risk.
   Each story added contract serialization tests, validator tests, service tests, and integration coverage where backend behavior mattered. The most important coverage areas were idempotency, case search scoping, deletion cleanup, graph query parameterization, and annotation cascade behavior.

## Challenges

1. Case behavior spread across many layers.
   Epic 3 touched contracts, Redis hashes, Redis Streams, FalkorDB graph nodes, search results, ingestion workflow activity recording, deletion paths, and Minimal API endpoints. That breadth made review essential because a local fix could miss another layer.

2. Atomicity stayed intentionally imperfect.
   Case creation still writes Redis and FalkorDB as separate operations. Deletion is status-guarded and retryable, but not fully orchestrated. The system is transparent about partial state, but it still relies on follow-up hardening for production-grade lifecycle guarantees.

3. CaseId validation improved but remains uneven.
   Story 3.3 added case ID validation for member paths, and Story 3.4 added case existence validation for search. `deferred-work.md` still records a broader CaseId validation gap, including endpoint paths that construct keys or graph queries without one canonical guard.

4. Deletion exposed dedup lifecycle debt.
   Memory-unit deletion removes RediSearch, vector, and graph state, but dedup keys can persist. Re-ingestion of identical content can return a stale memory-unit ID if the dedup record points to data that has been deleted.

5. Ingestion does not yet honor `CaseStatus.Deleting`.
   Story 3.5 exposes the `Deleting` status and blocks memory-unit deletion against a deleting case, but ingestion validation does not yet reject ingestion into a deleting case. This can create orphaned memory units during a concurrent delete.

6. Some activity and annotation behavior is best-effort by design.
   Activity streams can miss events under backend failure, and annotation creation has accepted MVP race limits. These are defensible tradeoffs, but they should remain visible instead of becoming assumed guarantees.

## Previous Retro Follow-Through

Epic 2 produced six action items. Epic 3 followed through strongly on the case-related items, while search-policy and schema-ownership items remained outside the epic's direct scope.

| Previous action | Status | Evidence |
|---|---|---|
| A1: Write natural-language BM25 retrieval policy | Not addressed in Epic 3 | Epic 3 consumed search behavior and added filters, but did not document BM25 policy or close Story 2.7 P4/P5. |
| A2: Add pagination slice metadata to search response envelopes | Not addressed in Epic 3 | Story 3.4 added `CaseGroups` and attribution, but `deferred-work.md` still records missing `offset` and `maxResults` response metadata. |
| A3: Define and enforce canonical CaseId validation | In progress | Story 3.3 added member-path CaseId validation; Story 3.4 added case existence validation for search. A global canonical guard is still not complete. |
| A4: Record schema lifecycle ownership for search indexes | Not addressed in Epic 3 | Case work did not move RediSearch/vector schema ownership into tenant provisioning. |
| A5: Close or track workflow resume evidence from Epic 1 | Not addressed in Epic 3 | No Epic 3 story closed this reliability evidence item. |
| A6: Preserve benchmark result and BQ-07 explanation in planning notes | Maintained | Epic 3 did not alter the Gate 1 result; case search work built on Epic 2 contracts without invalidating the benchmark result. |

Winston (Architect): "The team applied the CaseId lesson partially. The remaining issue is consistency: one guard, one rule, all boundaries."

Murat (Test Architect): "Pagination and workflow-resume evidence did not belong naturally to Epic 3, but they should not disappear. They remain carry-forward obligations."

## Key Lessons

1. Case scoping is a correctness feature, not a convenience filter.
   If one search axis ignores case scope, cross-case search and case-scoped search both become untrustworthy. Story 3.4's graph-axis fix was therefore a product correctness fix, not a minor backend patch.

2. Best-effort side effects need explicit contracts.
   Activity recording is useful, but it must never determine ingestion or search success. The story files documented this clearly, and the workflow resilience tests protected the contract.

3. Retry safety depends on preserving the discovery handle.
   Story 3.5 review showed that deleting graph nodes too early can remove the only reliable way to discover remaining memory units during retry. Deletion order matters.

4. Annotation identity must be deterministic across graph and workflow state.
   Story 3.6 initially risked creating a stub/edge ID that differed from the workflow-generated memory-unit ID. The patch reinforced a larger rule: graph identity and workflow identity must be the same object, not parallel guesses.

5. Review findings were high-value design feedback.
   Epic 3 reviews caught real system failures: wrong Redis key scans, corrupt member records, under-filled filtered pages, retry-unsafe deletion, annotation dedup collision, and missing annotation ownership checks.

## Carry-Forward Items

| Item | Source | Risk | Recommended handling |
|---|---|---|---|
| Canonical CaseId validation | Epic 2 retro A3, Story 3.3/3.4, `deferred-work.md` | Inconsistent key/query safety and divergent error behavior | Create one reusable CaseId guard and apply it at endpoints, services, and query builders. |
| Search pagination metadata | Epic 2 retro A2, `deferred-work.md` | Clients receive total count without request slice metadata | Update `SearchResult` and `HybridSearchResult` together with serialization coverage. |
| Ingestion check for `CaseStatus.Deleting` | Story 3.5 known limitation, `deferred-work.md` | Concurrent ingestion during case deletion can create orphaned memory units | Add case-state validation to ingestion validation before `CONTAINS` edges are created. |
| Dedup cleanup after deletion | Story 3.5 known limitation, `deferred-work.md` | Re-ingestion can return stale IDs for deleted content | Add dedup key expiry, explicit deletion, or existence check before duplicate fast-return. |
| Case creation atomicity | Stories 3.1/3.2 review defer, `deferred-work.md` | Redis-visible phantom cases can exist if graph creation fails | Either add compensation/retry repair or document an operator repair path. |
| metadataQuery validation | Story 3.4 review defer, `deferred-work.md` | Unbounded query input can hurt search behavior or backend load | Add length/content validation and regression coverage. |
| Activity stream growth | Story 3.2 known limitation | Activity streams grow without a cap | Add stream trimming or separate counters when operational evidence warrants it. |

## Epic 4 Preparation And Continuity

Epic 4, "Causal Intelligence & Graph Traversal," builds directly on Epic 3's graph work. It relies on case-scoped graph relationships, annotation edges, deletion cleanup, and the distinction between structural and semantic edges.

Epic 4 dependencies from Epic 3:

- Case nodes and `CONTAINS` edges from Story 3.1
- Annotation memory units and `ANNOTATES` edges from Story 3.6
- Deletion cleanup from Story 3.5 so traversal does not expose removed memory units
- Case scoping fixes from Story 3.4 so traversal can avoid cross-case leakage
- Edge confidence and origin defaults already present in the graph model

Epic 4 preparation status:

| Preparation need | Status | Evidence |
|---|---|---|
| Keep traversal case-scoped | Applied in Epic 4 | Story 4.1 review tightened case scoping so paths and returned edge metadata cannot reference out-of-case nodes. |
| Separate semantic and structural edges | Applied in Epic 4 | Story 4.2 introduced `EdgeTypeTaxonomy`; default traversal follows semantic edges and excludes `CONTAINS`/`ANNOTATES` unless requested. |
| Handle annotation noise | Applied in Epic 4 | Story 4.2 made structural edge traversal explicit, reducing default traversal noise from case and annotation structure. |
| Handle stub or partial nodes | Applied in Epic 4 | Story 4.1 patched traversal node parsing for stub or partially indexed nodes; Story 4.3 added gap markers. |
| Preserve confidence auditability | Applied in Epic 4 | Story 4.3 added confidence promotion with `previousConfidence` and `verifiedBy`. |

Alice (Product Owner): "Epic 4 was the right next step. Epic 3 created organized graph structure; Epic 4 made that graph explain causal relationships."

Winston (Architect): "The key continuity win is semantic versus structural edge separation. Without that, traversal would be polluted by case membership and annotation bookkeeping."

## Significant Discovery

Epic update required: yes, narrowly, for follow-up planning rather than for Epic 4 itself.

Epic 3 did not invalidate Epic 4's direction. The opposite happened: Epic 4 already applied several Epic 3 learnings. The significant discovery is that case lifecycle and graph lifecycle are now tightly coupled enough to deserve explicit follow-up work.

Planning updates recommended:

1. Treat CaseId validation as a shared boundary rule, not a per-endpoint detail.
2. Add ingestion rejection for cases in `Deleting` status before any further lifecycle work assumes deletion is isolated.
3. Resolve dedup key behavior for deleted memory units before deletion is presented as complete lifecycle cleanup.
4. Record that structural edges (`CONTAINS`, `ANNOTATES`) are graph infrastructure and should stay out of default causal traversal unless explicitly requested.
5. Keep deletion retry-safety tests close to any future graph or lifecycle refactor.

## Readiness Assessment

Testing and quality: Strong. Epic 3 added focused unit, contract, and integration coverage across case CRUD, activity, members, search filtering, deletion, and annotations. Review patches materially improved behavior.

Deployment and operations: Story status is complete. Operational gaps remain visible and tracked: non-atomic case creation, best-effort activity, dedup cleanup, deleting-state ingestion guard, and activity stream growth.

Stakeholder acceptance: Sprint status marks Epic 3 done and all six stories done. The delivered behavior matches the Memory Organization requirements FR20, FR21, FR26-FR37.

Technical health: Good enough to build causal traversal on top of it, as Epic 4 already did. The main technical health concern is that `CaseService` accumulated many responsibilities and should be watched if more case sub-resources are added.

Unresolved blockers: No blocker prevents retrospective completion. The carry-forward items should be resolved before claiming full production-grade lifecycle guarantees.

## Action Items

| ID | Action | Owner | Success criteria |
|---|---|---|---|
| A1 | Create a reusable canonical CaseId validation guard and replace local regex/partial validation paths | Winston (Architect) with Amelia (Developer) | One documented CaseId rule is applied to case, search, member, deletion, annotation, and graph paths. |
| A2 | Add ingestion validation that rejects writes to cases in `Deleting` status | Amelia (Developer) | Ingestion returns a clear error before indexing or graph edge creation when the target case is deleting. |
| A3 | Resolve dedup key lifecycle after memory-unit deletion | Murat (Test Architect) with Amelia (Developer) | Re-ingesting deleted content no longer returns a stale deleted memory-unit ID. |
| A4 | Add search response pagination slice metadata | Amelia (Developer) | `SearchResult` and `HybridSearchResult` expose request slice metadata with serialization coverage. |
| A5 | Document the natural-language BM25 policy carry-forward from Epic 2 | John (Product Manager) with Amelia (Developer) | Threshold and stopword behavior are documented or covered by regression tests. |
| A6 | Define the repair story for phantom cases caused by Redis/FalkorDB split creation | Winston (Architect) | Either compensation, repair tooling, or an explicit operator runbook exists. |
| A7 | Watch `CaseService` responsibility growth before adding another case sub-resource | Amelia (Developer) | If another sub-resource is added, extract repository/helper boundaries rather than adding unchecked methods. |

## Team Agreements

- Treat case lifecycle as cross-backend behavior, not simple CRUD.
- Keep activity logging best-effort and never let it break ingestion, search, or deletion.
- Require retry-safety review for any code that deletes graph nodes used as discovery handles.
- Keep structural graph edges out of default causal traversal unless the caller explicitly requests them.
- Do not add new case-related endpoints without applying the canonical CaseId guard once it exists.

## Closing

Amelia (Developer): "Epic 3 is complete from the story-tracking perspective. The team delivered the case organization layer and surfaced the right lifecycle risks instead of hiding them."

Alice (Product Owner): "The product now has containers that people can understand: cases, activity, members, deletion, and annotations."

Winston (Architect): "The next architectural responsibility is lifecycle integrity. The model is useful; now it needs consistent boundaries."

Murat (Test Architect): "The action items are practical. Keep the tests around retry, deletion, and graph scoping close to future changes."

Amelia (Developer): "Retrospective complete. The major lesson is that case management is not an isolated feature. It is a consistency contract across search, graph, ingestion, and lifecycle."

