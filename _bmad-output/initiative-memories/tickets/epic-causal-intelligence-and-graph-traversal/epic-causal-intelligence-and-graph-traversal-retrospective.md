---
type: "retrospective"
epic: "epic-causal-intelligence-and-graph-traversal"
title: "Causal Intelligence & Graph Traversal retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-4-retro-2026-04-28.md"]
---

# Causal Intelligence & Graph Traversal retrospective

## epic-4-retro-2026-04-28

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-4-retro-2026-04-28.md`

# Epic 4 Retrospective: Causal Intelligence & Graph Traversal

Date: 2026-04-28
Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome

## Epic Summary

Epic 4 delivered the causal intelligence interface over the graph layer. It turned the graph edges created during ingestion into a queryable traversal surface with full node context, edge metadata, semantic edge filtering, gap markers for missing intermediate nodes, and explicit confidence promotion.

Sprint status marks Epic 4 and all three stories as done:

- 4.1 Causal Chain Traversal
- 4.2 Edge Type Filtering and Taxonomy
- 4.3 Gap Detection and Confidence Promotion

Amelia (Developer): "Jerome requested the Epic 4 retrospective directly. Sprint status confirms every Epic 4 story is done, while `epic-4-retrospective` was still optional before this session."

Alice (Product Owner): "This epic is the product's answer to the question: why did this happen?"

Winston (Architect): "The important move was keeping graph traversal structurally safe through `IGraphQueryBuilder`, tenant-scoped FalkorDB access, and typed edge semantics rather than loose query strings."

Murat (Test Architect): "The review findings were useful because they caught graph behavior that only breaks when data is partial, cross-case, structural, or driver-shaped differently than expected."

Jerome (Project Lead): "[Requested retrospective for Epic 4.]"

## What Went Well

1. Traversal became a first-class graph feature.
   Story 4.1 added `TraversalNode`, `TraversalEdgeInfo`, `TraversalResult`, `GraphTraversalService`, `BuildTraverseWithEdges`, and `GET /api/tenants/{tenantId}/traverse`. The response now carries node context and edge metadata in one call instead of forcing consumers to stitch IDs through another search round-trip.

2. Query construction stayed inside the safety boundary.
   Traversal and confidence queries were added through `IGraphQueryBuilder`. User-controlled values remain parameters, while edge labels are derived from the closed `EdgeType` enum. That kept the Cypher injection boundary consistent with the architecture.

3. Review closed real correctness gaps.
   Story 4.1 review hardened NFalkorDB edge collection parsing, stub or partial node parsing, case scoping, telemetry elapsed values, and annotation-count best-effort behavior. These were not cosmetic fixes; they protected behavior under realistic graph data.

4. Edge taxonomy made traversal usable.
   Story 4.2 introduced `EdgeTypeCategory` and `EdgeTypeTaxonomy`, defaulting traversal to semantic edges (`causedBy`, `correlatedWith`, `references`) and excluding structural edges (`contains`, `annotates`) unless explicitly requested. This reduced noisy traversal paths and preserved the distinction between causal and organizational relationships.

5. Structural edge behavior was made explicit.
   Story 4.2 clarified that `contains` traversal can use the Case hub to reach sibling memory units while still returning only memory units. Review patches made that behavior consistent for case-scoped paths and metadata collection.

6. Missing data became visible.
   Story 4.3 added `TraversalGapMarker` and classified stub nodes as explicit gaps instead of silently skipping them. This directly supports the product promise that incomplete causal chains must be traceable.

7. Confidence promotion shipped with audit fields.
   Story 4.3 added `ConfidencePromotionRequest`, `ConfidencePromotionResult`, `verifiedBy`, and `previousConfidence`, plus `PATCH /api/tenants/{tenantId}/edges/confidence`. Human verification can now improve edge confidence without changing the original edge origin.

8. Test coverage followed the risk.
   Epic 4 added contract serialization, query-builder, service, endpoint, and FalkorDB integration tests across traversal shape, default semantic filtering, structural edge traversal, invalid edge types, gap detection, retroactive gap resolution, and confidence promotion.

## Challenges

1. Graph driver result shapes were more fragile than the happy path implied.
   Story 4.1 had to make edge parsing defensive because FalkorDB `collect()` results can vary by driver shape and numeric representation. This is a recurring risk when Cypher maps cross a .NET driver boundary.

2. Case scoping was easy to get subtly wrong.
   Traversal needed to ensure paths and returned edge metadata did not leak out-of-case nodes. Story 4.2 then had to allow intermediate Case nodes for explicit `contains` traversal without returning Case nodes as memory units.

3. Structural and semantic relationships needed product-level rules.
   `CONTAINS` and `ANNOTATES` are useful graph infrastructure, but including them in default causal traversal would pollute answers. The taxonomy decision was necessary product behavior, not just a backend optimization.

4. Stub detection depends on a compatibility bridge.
   Story 4.3 uses content absence and newer stub metadata behavior to classify gaps. `deferred-work.md` still says the content-absent fallback must remain until the stub backfill migration has run against production databases.

5. Confidence is still a single-register audit model.
   `previousConfidence` records the immediately prior value, not a full history of promotions. That is acceptable for the current product surface, but it should not be mistaken for a complete audit log.

6. Some causal-chain evidence remains deferred to broader integration topology.
   `deferred-work.md` still tracks out-of-order EventStore integration coverage, correlation-root edge tests, explicit stub marker tests, and traversal primary-path improvements. Epic 4 has strong local coverage, but not every end-to-end causal ingestion scenario is closed.

## Previous Retro Follow-Through

Epic 3 produced seven action items. Epic 4 applied the graph-facing lessons strongly, while several case lifecycle and search-policy items remain carry-forward work.

| Previous action | Status | Evidence |
|---|---|---|
| A1: Create canonical CaseId validation guard | In progress | Epic 4 tightened traversal case scoping, but a single reusable guard across all case paths remains unresolved. |
| A2: Reject ingestion into cases in `Deleting` status | Not addressed in Epic 4 | Still present in `deferred-work.md`; most relevant to Epic 5 tenant deletion behavior. |
| A3: Resolve dedup key lifecycle after memory-unit deletion | Not addressed in Epic 4 | Still present in `deferred-work.md`; can affect lifecycle guarantees around deletion. |
| A4: Add search response pagination slice metadata | Not addressed in Epic 4 | Search envelope work was outside causal traversal scope. |
| A5: Document natural-language BM25 policy | Not addressed in Epic 4 | Search-policy item remains outside this epic. |
| A6: Define phantom-case repair story | Not addressed in Epic 4 | Case Redis/FalkorDB split creation remains a lifecycle follow-up. |
| A7: Watch `CaseService` responsibility growth | Maintained | Epic 4 avoided adding more case sub-resource behavior to `CaseService`; traversal stayed in `Server/Graph`. |

Winston (Architect): "The team applied the most important Epic 3 graph lesson: structural graph edges must not be treated as causal evidence by default."

Murat (Test Architect): "The missed lifecycle actions matter because Epic 5 is about tenant and deletion boundaries. They move from background debt to readiness concerns."

## Key Lessons

1. Traversal needs full context, not just reachable IDs.
   The product experience depends on returning content snippets, timestamps, edge type, edge confidence, edge origin, and direction in one response. Otherwise every consumer has to reconstruct the story manually.

2. Semantic defaults are a product safety feature.
   Default traversal across all edges makes causal explanations noisy and potentially misleading. Excluding structural edges by default keeps the graph answer aligned with the user's "why" question.

3. Gap markers are part of correctness.
   Missing intermediate nodes are not absence of information; they are information. Making them explicit gives operators and developers a way to distinguish complete chains from partial chains.

4. Case scoping must be tested at the path and metadata levels.
   It is not enough for returned nodes to be case-scoped if the edge metadata can still reference out-of-case nodes. Both surfaces are part of the contract.

5. Human verification should preserve provenance.
   Confidence promotion updates confidence, but it should not rewrite inferred versus explicit origin. `verifiedBy` and `previousConfidence` maintain that distinction.

6. Integration topology remains the hardest causal proof.
   Unit and FalkorDB tests can prove graph behavior, but the full causal promise also depends on DAPR pub/sub ordering, EventStore metadata, ingestion idempotency, and late-arrival backfill.

## Carry-Forward Items

| Item | Source | Risk | Recommended handling |
|---|---|---|---|
| Canonical CaseId validation | Epic 3 retro, deferred work | Inconsistent key and query safety around case-scoped graph operations | Create one reusable guard and apply it across endpoints, services, and graph query inputs. |
| Ingestion rejection for deleting cases | Epic 3 retro, deferred work | Concurrent ingestion can create orphaned memory units or graph edges during deletion | Add validation before indexing or graph edge creation. |
| Dedup cleanup after memory-unit deletion | Epic 3 retro, deferred work | Re-ingestion can return stale deleted memory-unit IDs | Add dedup key expiry, explicit deletion, or existence verification before duplicate fast-return. |
| Stub backfill and fallback retirement | Story 4.3, deferred work | Legacy stubs require compatibility logic that can mask future modeling mistakes | Run the stub backfill path, then replace content-absent fallback with explicit stub-state assertions. |
| Out-of-order EventStore causal integration tests | deferred work from Epic 9.2 | Late-arriving event behavior is central to gap resolution but not fully proven end-to-end | Add topology-level coverage for stub creation, late fill, and traversal resolution. |
| Correlation-root fan-out coverage | deferred work from Epic 9.2 | Correlation edges can be mistaken for causal fan-out | Add tests proving correlation root edges do not imply every correlated event caused every other event. |
| Confidence calibration and logprobs extraction | deferred work from Epic 9.2 | Inferred confidence remains default-tier based, not provider-calibrated | Revisit when the LLM SDK exposes the needed scoring surface or a direct provider path is justified. |
| Traversal primary-path policy under truncation | deferred work from Epic 10.x | Token-budget traversal currently preserves shortest path, not necessarily most meaningful path | Reopen when edge weights or semantic traversal priorities are available. |

## Epic 5 Preparation And Continuity

Epic 5, "Tenant Isolation & Multi-Tenancy," builds directly on Epic 4's graph traversal surface. It must prove that tenant scoping is enforced across RediSearch, Redis Vector, FalkorDB, ingestion, search, and traversal.

Epic 5 dependencies from Epic 4:

- `GraphTraversalService` must always execute against the tenant's dedicated FalkorDB database.
- `IGraphQueryBuilder` must remain the only graph query construction path.
- Traversal case scoping must not allow returned nodes or edge metadata to reference another case or tenant.
- `edgeTypes` filtering must remain deterministic so tenant isolation checks can reason about graph paths.
- Gap markers must not reveal data from another tenant when edge IDs collide or malformed tenant IDs are used.
- Confidence promotion must be tenant-scoped and should not update edges outside the requested tenant graph.

Epic 5 preparation status:

| Preparation need | Status | Evidence |
|---|---|---|
| Tenant-scoped graph access | Ready for validation | Epic 4 uses tenant graph IDs through FalkorDB access patterns; Epic 5 must prove no cross-tenant traversal. |
| Parameterized graph queries | Ready for validation | Epic 4 kept graph queries behind `IGraphQueryBuilder`; Epic 5 should preserve this boundary. |
| Traversal isolation checks | Must be added in Epic 5 | Story 5.3 explicitly requires graph traversal from tenant A to return zero nodes from tenant B. |
| Deleting tenant behavior | Needs prerequisite cleanup | Epic 3 carry-forward item for rejecting ingestion into deleting cases has the same shape as Epic 5's `TENANT_DELETING` requirement. |
| Authenticated tenant mismatch handling | Not complete on Memories Server | `deferred-work.md` records that Memories Server endpoints are globally open and need a cross-cutting authN/authZ story before external tenant claims can be trusted. |
| Degraded graph behavior | Relevant to Story 5.6 | Epic 10.2 later added degraded traversal response metadata for MCP ingress; Epic 5 should keep partial-result behavior explicit. |

Alice (Product Owner): "Epic 5 is a gate, not just a feature set. Zero cross-tenant leakage has to be demonstrated, especially on traversal."

Winston (Architect): "The Epic 4 graph work gives us the right seams for Epic 5: tenant graph selection, query-builder enforcement, and deterministic traversal contracts."

Murat (Test Architect): "Tenant verification must include graph traversal and confidence promotion. Reads and writes both need isolation proof."

## Significant Discovery

Epic update required: yes, for Epic 5 readiness and follow-up planning.

Epic 4 did not invalidate Epic 5's direction. It sharpened what Epic 5 must verify. Tenant isolation is not just index naming; it includes graph traversal paths, edge metadata, gap marker visibility, confidence promotion writes, and deleting-state behavior.

Significant changes to carry into Epic 5:

1. Graph isolation tests must verify both returned traversal nodes and edge metadata.
   Impact: a traversal could appear isolated at the node list while still leaking connected IDs through metadata.

2. Confidence promotion is a graph write path and must be included in tenant enforcement analysis.
   Impact: Epic 5 should not only test search and traversal reads; it should also prove tenant-scoped edge updates.

3. Stub and gap marker behavior must be tenant-safe.
   Impact: missing-node identifiers are still information. A gap marker from the wrong tenant would be a leakage bug even if the full node is not returned.

4. Memories Server authN/authZ remains unresolved.
   Impact: Epic 5 can prove direct tenant-ID isolation, but external tenant-claim enforcement depends on the cross-cutting auth retrofit tracked in deferred work.

Recommended planning updates:

1. Add Epic 5 acceptance coverage for traversal edge metadata isolation.
2. Add a tenant-scoped confidence promotion negative test.
3. Add malformed or swapped tenant ID tests for traversal and confidence promotion.
4. Carry `TENANT_DELETING` validation into both ingestion and graph write paths.
5. Decide whether Memories Server authN/authZ is part of Epic 5 scope or an explicit prerequisite follow-up.

Amelia (Developer): "Epic 4 is done, but it raises the bar for Epic 5. Tenant isolation has to cover every graph surface we just added."

## Readiness Assessment

Testing and quality: Strong for the local graph surface. Epic 4 added serialization, unit, service, endpoint, and FalkorDB integration coverage. Review patches closed meaningful behavior gaps around driver parsing, case scoping, structural edges, and malformed endpoint input.

Deployment and operations: Story tracking is complete. Operational carry-forward remains around legacy stub fallback, full causal ingestion topology tests, and server-wide authentication.

Stakeholder acceptance: Sprint status marks Epic 4 done and all three stories done. The delivered behavior maps to FR47 through FR52.

Technical health: Good. The graph behavior stayed in `Server/Graph`, contracts were additive where needed, and taxonomy rules made default traversal safer. The main caution is keeping graph lifecycle and tenant lifecycle work coordinated.

Unresolved blockers: No blocker prevents retrospective completion. The Epic 5 planning updates above should be addressed before declaring tenant isolation fully proven.

## Action Items

| ID | Action | Owner | Success criteria |
|---|---|---|---|
| A1 | Extend Epic 5 isolation tests to assert traversal edge metadata contains no cross-tenant node IDs | Murat (Test Architect) with Amelia (Developer) | Tenant A traversal returns no tenant B nodes, no tenant B connected IDs, and no tenant B gap markers. |
| A2 | Add tenant-scoped confidence promotion negative coverage | Amelia (Developer) | Promoting an edge in tenant A cannot update or discover an edge that exists only in tenant B. |
| A3 | Treat gap markers as tenant-sensitive data in test design | Murat (Test Architect) | Verification checks include `gapMarkers[].missingNodeId` and associated edge metadata, not only `nodes`. |
| A4 | Decide Memories Server authN/authZ scope for Epic 5 | Winston (Architect) with Alice (Product Owner) | Planning states whether auth retrofit is included, prerequisite, or explicitly deferred with risk accepted. |
| A5 | Add `TENANT_DELETING` validation coverage for graph-facing requests | Amelia (Developer) | Search, ingestion, traversal, and confidence promotion behavior is defined and tested for deleting tenants where applicable. |
| A6 | Keep structural edges excluded from default causal traversal | Amelia (Developer) | Future traversal changes preserve semantic-only default behavior unless product explicitly changes the rule. |
| A7 | Track stub backfill fallback retirement as a graph health item | Winston (Architect) | A follow-up exists to remove legacy fallback after backfill evidence is available. |

## Team Agreements

- Treat traversal responses as security-sensitive because edge metadata and gap markers can reveal relationships.
- Keep graph query construction behind `IGraphQueryBuilder`; no raw Cypher construction in endpoint or service code.
- Preserve the semantic-versus-structural edge distinction in default traversal behavior.
- Do not treat confidence promotion as a read-only feature; it is a graph write path and needs tenant-scope validation.
- Keep gap markers explicit, but validate that they never leak another tenant's identifiers.

## Closing

Amelia (Developer): "Epic 4 is complete from the story-tracking perspective. The graph can now answer causal traversal questions with edge metadata, filtering, gap visibility, and human confidence promotion."

Alice (Product Owner): "This is the product promise becoming tangible: not just search results, but an explainable causal path."

Winston (Architect): "The next architectural burden is proving isolation around this new graph power. Epic 5 is where we make that guarantee concrete."

Murat (Test Architect): "The test plan for Epic 5 must include traversal metadata, gap markers, and confidence promotion writes. That is where leakage can hide."

Amelia (Developer): "Retrospective complete. The major lesson is that causal intelligence is only trustworthy when graph semantics, missing data, confidence, and tenant boundaries are all treated as first-class contracts."

