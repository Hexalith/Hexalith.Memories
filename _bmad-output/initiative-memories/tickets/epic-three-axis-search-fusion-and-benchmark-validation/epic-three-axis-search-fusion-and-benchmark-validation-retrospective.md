---
type: "retrospective"
epic: "epic-three-axis-search-fusion-and-benchmark-validation"
title: "Three-Axis Search, Fusion & Benchmark Validation retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-2-retro-2026-04-27.md"]
---

# Three-Axis Search, Fusion & Benchmark Validation retrospective

## epic-2-retro-2026-04-27

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-2-retro-2026-04-27.md`

# Epic 2 Retrospective: Three-Axis Search, Fusion & Benchmark Validation

Date: 2026-04-27
Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome

## Epic Summary

Epic 2 delivered the Gate 1 search thesis: syntactic BM25 search, semantic vector search, graph-scoped search, score normalization, hybrid fusion, explain mode, and benchmark validation.

Sprint status marks Epic 2 and all seven stories as done:

- 2.1 Syntactic Search (BM25 via RediSearch)
- 2.2 Semantic Search (Vector via Redis Vector)
- 2.3 Graph-Scoped Search
- 2.4 Score Normalization
- 2.5 Fusion Algorithm & Hybrid Search
- 2.6 Explain Mode & Confidence Scores
- 2.7 Benchmark Suite & Thesis Validation

The core product gate passed. Story 2.7 reports 13 benchmark tests passing and a hybrid win rate of 87.5% (7 of 8 benchmark queries), above the 80% Gate 1 threshold.

## Team Participants

- Jerome (Project Lead)
- Amelia (Developer, facilitator)
- John (Product Manager)
- Winston (Architect)
- Murat (Test Architect)

## Team Discussion

Amelia (Developer): "Jerome, sprint-status confirms Epic 2 is complete. All seven search and benchmark stories are done, and the retrospective was still optional before this session."

John (Product Manager): "This epic was the product thesis in executable form. The question was whether hybrid retrieval earns its place. The benchmark says yes."

Winston (Architect): "The important architectural win is that the three axes stayed separately understandable. Fusion composes them; it did not erase their individual contracts."

Murat (Test Architect): "The review trail matters here. Several issues were not cosmetic: answer-key leakage in benchmarks, graph case-hub inflation, pagination behavior, stale axis handling, and fusion scoring bias all changed the truth of the result."

Amelia (Developer): "Agreed. This is a no-blame retro. The system learned through implementation and review. The benchmark did exactly what it was supposed to do: challenge the implementation."

Jerome (Project Lead): "Epic 2 is accepted for retrospective based on sprint-status and story records."

## What Went Well

1. The axes were implemented incrementally.
   Story 2.1 established the common search contracts and BM25 endpoint. Story 2.2 added semantic KNN behind the same endpoint. Story 2.3 added graph traversal and graph-scoped inner search without forcing a premature generic abstraction.

2. Tenant and case isolation were treated as first-class search concerns.
   Syntactic, semantic, and graph stories added tenant isolation coverage. Story 2.1 also hardened RediSearch query and CaseId injection scenarios.

3. Score normalization became a small, testable core.
   Story 2.4 created pure normalization functions for BM25, cosine similarity, and graph proximity, then put corpus statistics behind a DAPR actor. This gave fusion a defensible contract instead of mixing raw axis scores.

4. Hybrid search degraded explicitly.
   Story 2.5 captured unavailable axes, treated prerequisite lookup failures as degraded axis failures, preserved cancellation, and avoided pre-fusion axis pagination. That made partial results visible instead of silently wrong.

5. Explain mode made the search result inspectable.
   Story 2.6 added `SearchExplanation` and `AxisExplanation`, wired `explain=true` through all endpoint branches, and fixed hybrid explanations so they describe axes that actually executed.

6. The benchmark suite found real product issues.
   Story 2.7 exposed the fusion re-normalization bias and the weak BM25 behavior for natural-language prompts. The fixes improved production search semantics, not only test fixtures.

7. Review findings were usually resolved into stronger invariants.
   The story records show patches for endpoint error payloads, enrichment completeness, graph pagination semantics, corpus-stat handling, degradation metadata, benchmark leakage, deterministic traversal, and stale-only axis behavior.

## Challenges

1. Benchmark correctness required multiple hardening passes.
   The first benchmark implementation needed fixes to avoid answer-key-derived semantic vectors, graph traversal through the case hub, non-production corpus stats, and weak smoke validation. The final result is stronger because review challenged the measurement itself.

2. Fusion semantics were more subtle than expected.
   The benchmark revealed that treating missing active-axis scores as absent rather than zero diluted multi-axis wins and over-rewarded single-axis documents. Zero-imputation inside fusion fixed the thesis gate while preserving public null semantics for axes that did not return a unit.

3. Natural-language BM25 behavior remains a policy area.
   Story 2.7 accepted OR-based token matching for sentence-style queries, but two review patches remain unresolved in the story file: the natural-language detection threshold cliff and stopword dilution. These are design decisions, not simple patches.

4. Pagination metadata is still incomplete.
   Story 2.6 deferred returning `offset` and `maxResults` in search response envelopes. This is now tracked in `deferred-work.md` and affects both `SearchResult` and `HybridSearchResult`.

5. CaseId validation is still not fully canonical.
   Epic 2 improved query escaping and injection prevention, but the broader CaseId format rule from the Epic 1 retro remains only partially addressed. Later case and metadata search stories also record related validation concerns.

6. Some tests validate MVP-scale behavior rather than full target conditions.
   Story 2.2 records that the semantic latency smoke test used a smaller seeded corpus than the formal acceptance target. This is acceptable as a smoke check, but it should not be mistaken for full performance evidence.

## Previous Retro Follow-Through

Epic 1 produced five action items. Epic 2 followed through unevenly:

| Previous action | Status | Evidence |
|---|---|---|
| A1: Add explicit evidence for DAPR sidecar-restart workflow resume behavior | In progress | Epic 2 did not add direct Story 1.6 resume evidence. Later reliability work discusses replay and sidecar gates, but this retro found no Epic 2 closure evidence. |
| A2: Update Epic 2 planning references to implemented index names and backend contracts | Completed | Story 2.1 and 2.2 explicitly read `{tenantId}:memories:idx`, `{tenantId}:memories:vec`, and syntactic hash fields written by Epic 1 indexing activities. Story 2.3 follows the current `GraphQueryBuilder` pattern. |
| A3: Create schema ownership note for moving index creation out of indexing activities | Not addressed in Epic 2 | Epic 2 consumed the existing indexes and did not move schema creation ownership. This remains an architectural follow-up. |
| A4: Decide canonical CaseId validation before deeper case features | In progress | Epic 2 added injection prevention around CaseId usage, but no single canonical CaseId format was established. |
| A5: Add Epic 1 deferred items to the active follow-up tracker | Partially completed | `deferred-work.md` now includes dedup lifecycle and CaseId validation items, but the workflow resume evidence item still needs a clear closure path. |

Murat (Test Architect): "The A2 follow-through is the strongest. Search did not build on stale index names."

Winston (Architect): "The remaining risk is ownership. Search can use the indexes safely, but tenant provisioning still needs to own schema lifecycle eventually."

Amelia (Developer): "The system learned the right lesson: follow-through is not just status movement. It needs evidence."

## Key Lessons

1. A benchmark is production code if it drives product direction.
   The benchmark suite needed the same review rigor as runtime code because it decided whether the three-axis thesis passed.

2. Explainability is not just a UI feature.
   Per-axis metadata helped make degraded, skipped, and fused results understandable. That is essential for trust in hybrid retrieval.

3. Missing-axis semantics must be explicit.
   There is a meaningful difference between "axis not requested," "axis unavailable," "axis returned no hits," and "axis returned stale-only hits." Epic 2 improved this distinction.

4. Query policy belongs in named rules, not heuristics hidden in code.
   Natural-language BM25 behavior should have a documented retrieval policy so future changes do not accidentally retune the product.

5. Case filtering spans product, security, and storage concerns.
   CaseId handling affects RediSearch TAG filters, Redis keys, graph edges, and later case ownership. It needs one canonical rule.

## Deferred And Carry-Forward Items

| Item | Source | Risk | Recommended handling |
|---|---|---|---|
| Natural-language BM25 detection threshold cliff | Story 2.7 review P4 | Query behavior changes sharply around the heuristic boundary | Define an explicit retrieval policy and cover boundary cases |
| Stopword dilution in OR-token BM25 semantics | Story 2.7 review P5 | Common words can dilute BM25 relevance for natural-language prompts | Decide stopword handling and add regression coverage |
| Pagination metadata missing from search envelopes | Story 2.6 review defer and `deferred-work.md` | Clients receive `TotalCount` but not the request slice metadata | Update `SearchResult` and `HybridSearchResult` together |
| CaseId format not canonical | Epic 1 retro, Epic 2 query hardening, later deferred-work entries | Case and metadata search can accumulate inconsistent validation rules | Document one CaseId rule and reuse it at all boundaries |
| Fusion non-finite handling differs by axis | `deferred-work.md` | Safe but uneven behavior can surprise future maintainers | Either document as intentional or normalize all axes through a common path |
| Schema ownership remains split | Epic 1 retro carry-forward | Search relies on index schemas created outside tenant provisioning ownership | Move schema lifecycle into tenant provisioning or document the interim ownership |
| Workflow resume evidence still not closed from Epic 1 | Epic 1 retro A1 | Reliability claims lack direct evidence in the story chain | Add a concrete evidence link or tracked exception |

## Epic 3 Preview

Epic 3 is "Case Management & Memory Organization." It builds directly on Epic 2 search results by adding case creation, case status, membership, case-scoped and cross-case search, deletion, and annotations.

Dependencies from Epic 2:

- The `/api/search` route already accepts case-aware search inputs.
- Syntactic and semantic services already understand CaseId filters.
- Graph search already relies on `Case -[CONTAINS]-> MemoryUnit` relationships.
- Hybrid search and explain mode need to preserve case attribution once Epic 3 adds richer case metadata.
- Metadata filters in Story 3.4 will extend the same endpoint surface that Epic 2 hardened.

Preparation needs for Epic 3:

- Define the canonical CaseId format before adding more case operations.
- Ensure case existence checks happen before search returns ambiguous empty results.
- Keep all axes aligned on case filtering semantics.
- Decide how case attribution appears in both single-axis and hybrid response contracts.
- Ensure deletion stories remove all Redis, vector, graph, activity, membership, and dedup-related state consistently.

John (Product Manager): "Epic 3 is where search becomes organized knowledge instead of a raw retrieval surface."

Winston (Architect): "That means the CaseId rule is no longer optional. It becomes part of the storage boundary."

Murat (Test Architect): "And every search axis needs the same case behavior, or cross-case search will become impossible to trust."

## Significant Discovery

Epic update recommended: yes, narrowly.

Reason: Epic 2 validated the three-axis thesis, but it also exposed search behavior decisions that should be explicit before future search and case work depends on them.

Recommended planning updates:

1. Document the natural-language BM25 retrieval policy, including threshold and stopword behavior.
2. Update search response contracts to include pagination slice metadata.
3. Establish a single CaseId validation rule before expanding case operations.
4. Add a note that benchmark-driven changes to production search semantics are allowed only when the benchmark measurement itself is reviewed.
5. Keep the Gate 1 result as passed at 87.5% hybrid win rate, while recording BQ-07 as the remaining graph-favored adversarial calibration query.

## Readiness Assessment

Testing and quality: Strong story-level coverage. Epic 2 added contract, unit, integration, and benchmark tests. The strongest quality signal is that review hardening changed both the benchmark and production search semantics before the gate was accepted.

Deployment and operations: No release blocker was surfaced by Epic 2 itself. The work remained server and test focused, with later CLI and MCP surfaces building on it.

Stakeholder acceptance: Sprint status marks all Epic 2 stories done and the epic itself done. The thesis gate passed above the required threshold.

Technical health: The codebase is ready to build case organization on top of search, provided the CaseId and pagination-contract items are handled deliberately.

Unresolved blockers: No blocker prevents retrospective completion. Carry-forward items should be tracked before future search API contract changes spread further.

## Action Items

| ID | Action | Owner | Success criteria |
|---|---|---|---|
| A1 | Write the natural-language BM25 retrieval policy, covering threshold and stopword behavior | Amelia (Developer) with John (Product Manager) | Story 2.7 P4 and P5 have either implemented coverage or documented rationale |
| A2 | Add pagination slice metadata to search response envelopes | Amelia (Developer) | `SearchResult` and `HybridSearchResult` expose request slice metadata with serialization coverage |
| A3 | Define and enforce canonical CaseId validation | Winston (Architect) with Amelia (Developer) | One CaseId rule is documented and reused by case, search, metadata filter, and graph paths |
| A4 | Record schema lifecycle ownership for search indexes | Winston (Architect) | Tenant provisioning or an explicit follow-up owns RediSearch and vector schema creation |
| A5 | Close or explicitly track the workflow resume evidence item from Epic 1 | Murat (Test Architect) | The carry-forward item has a concrete evidence link or a named deferred-work entry |
| A6 | Preserve the benchmark result and BQ-07 explanation in planning notes | John (Product Manager) | Gate 1 is recorded as passed with the remaining adversarial query documented |

## Preparation For Follow-On Work

Critical preparation:

- Finalize CaseId validation and case existence behavior.
- Decide search response pagination metadata shape.
- Document natural-language BM25 policy before retuning search.
- Keep benchmark execution available as a guard when changing fusion, BM25, semantic scoring, or graph traversal.

Parallel preparation:

- Review case deletion against dedup lifecycle and membership/activity keys.
- Add response-contract notes for case attribution in single-axis and hybrid search.
- Keep explain-mode expectations aligned with any new case or metadata filtering.

Nice-to-have preparation:

- Add a compact "search semantics" note covering axis states: requested, skipped, unavailable, stale-only, zero-hit.
- Add benchmark notes explaining why BQ-07 remains graph-favored.

## Closing

Amelia (Developer): "Epic 2 is complete from the story-tracking perspective, and the core Gate 1 question passed."

John (Product Manager): "The product direction is stronger now because the benchmark challenged it instead of rubber-stamping it."

Winston (Architect): "The next risk is contract drift. Search semantics need to stay explicit as cases, metadata, CLI, and MCP build on them."

Murat (Test Architect): "The test suite is doing real work here. Keep it close whenever search behavior changes."

Amelia (Developer): "Retrospective complete. The lesson is clear: Epic 2 validated the three-axis thesis, but the validation only counts because the team was willing to fix the measurement and the implementation when review found gaps."

