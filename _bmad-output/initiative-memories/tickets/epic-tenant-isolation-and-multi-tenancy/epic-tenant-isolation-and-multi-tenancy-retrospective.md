---
type: "retrospective"
epic: "epic-tenant-isolation-and-multi-tenancy"
title: "Tenant Isolation & Multi-Tenancy retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-5-retro-2026-04-29.md"]
---

# Tenant Isolation & Multi-Tenancy retrospective

## epic-5-retro-2026-04-29

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-5-retro-2026-04-29.md`

# Epic 5 Retrospective: Tenant Isolation & Multi-Tenancy

Date: 2026-04-29
Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Status: Complete
Source evidence: `sprint-status.yaml`, Epic 5 story files, `epics.md`, `architecture.md`, `prd.md`, Epic 4 retrospective, Epic 6 retrospective

## Epic Review

Epic 5 delivered the Gate 2 tenant-isolation layer. It moved the project from tenant-aware data paths to explicit tenant lifecycle management, tenant health visibility, context enforcement, isolation verification, and degraded read behavior.

Sprint status marks Epic 5 and all six stories as done:

- 5.1 Tenant Provisioning Workflow
- 5.2 Tenant Deletion Workflow
- 5.3 Tenant Isolation Verification
- 5.4 Tenant Context Enforcement
- 5.5 Tenant Configuration and Listing
- 5.6 Graceful Degradation on Backend Failure

Amelia (Developer): "Jerome selected Epic 5 directly. Sprint status confirms all Epic 5 stories are done, while `epic-5-retrospective` was still optional before this session."

Alice (Product Owner): "This was the hard gate epic. The product cannot claim enterprise memory without tenant isolation that can be created, verified, operated, and diagnosed."

Winston (Architect): "The main architectural result is defense-in-depth: physical indexes, tenant registry validation, tenant-scoped actor state, tenant graph databases, and data-layer mismatch detection."

Murat (Test Architect): "The quality result is mixed but useful: strong unit and focused validation, plus clearly named integration-harness debt that must not disappear before Gate 2 sign-off."

Jerome (Project Lead): "[Requested retrospective for Epic 5.]"

## What Went Well

1. Tenant lifecycle became workflow-backed.
   Story 5.1 added `TenantProvisioningWorkflow`, tenant registry state, per-backend provisioning activities, verification, compensation, and tenant endpoints. Story 5.2 added destructive deletion as a resumable workflow with idempotent backend cleanup and batched FalkorDB deletion.

2. The isolation model stayed physical.
   RediSearch and Redis Vector use tenant-namespaced indexes. FalkorDB uses a dedicated graph database per tenant. The implementation stayed aligned with the architecture's hard rule that graph isolation is database-level, not label-level.

3. Tenant state became enforceable at the API boundary.
   `TenantStatusGuard` grew from deletion protection into shared validation for active-only and existence-only paths. Story 5.4 corrected the `TENANT_NOT_FOUND` status mapping and applied registry validation to partially protected endpoints.

4. Isolation verification became an operator-facing diagnostic.
   Story 5.3 added `TenantIsolationVerifier` and structured result contracts. It checks index existence, syntactic and semantic leakage, graph structural isolation, input validation, and orphaned databases while reporting backend unavailability as check failures rather than crashes.

5. Corruption detection was added below the endpoint layer.
   Story 5.4 added `TenantMismatchMonitor` and `CaseService` mismatch checks. The user-facing behavior remains 404, while operators get a Critical `TENANT_MISMATCH` signal if stored data claims a different tenant than the request path.

6. Tenant operations became visible.
   Story 5.5 changed `GET /api/tenants` to return enriched summaries, added configuration views, exposed index health, memory-unit counts, `lastActivityAt`, `reindexRequired`, and display-name updates with structured operational logging.

7. Embedding provenance reached the memory unit.
   Story 5.5 carried `embeddingModel` through ingestion, indexing, graph indexing, and memory-unit reads. That gives future audit and reindex flows the provider/model evidence they need.

8. Degraded read behavior was tightened.
   Story 5.6 added typed 503 responses for single-axis backend failures, graph unavailability, and total hybrid failure. Hybrid partial failure remains a 200 degraded response when at least one enabled axis succeeds.

## Challenges

1. Gate 2 evidence relied too heavily on skipped Aspire fixtures.
   Stories 5.1, 5.3, 5.4, 5.5, and 5.6 all contain deferred integration coverage. Story 5.2 carried stronger integration coverage, but the epic as a whole still needs executable cross-component proof before the isolation gate should be treated as fully accepted.

2. Physical isolation and authorization were easy to conflate.
   Epic 5 validated tenant IDs and guarded registry state, but full identity-to-tenant authorization remains deferred. `deferred-work.md` tracks `Story-9.3-MemoriesServerAuthN` because Memories Server still needs a cross-cutting authN/authZ retrofit.

3. Some product language outpaced MVP infrastructure.
   The PRD described audit-trail behavior. Story 5.5 correctly narrowed that to structured operational logs for MVP and pinned field names for a future durable audit store.

4. Tenant listing introduced an intentional pattern shift.
   Earlier tenant lifecycle work used workflows for state changes. Story 5.5 added direct registry update from an endpoint for display-name changes. The implementation used CAS and logging, but this pattern should stay rare and deliberate.

5. DAPR and Aspire boundaries shaped the test strategy.
   DAPR API token behavior is runtime-owned, and several integration paths need the AppHost fixture. Unit tests can pin logic, but they cannot prove the full sidecar, token, and backend behavior.

6. Degradation semantics needed careful distinction.
   Story 5.6 had to separate partial hybrid degradation from total backend unavailability, graph backend unavailability from graph query timeout, and missing indexes from transient backend failure.

7. Tenant lifecycle and case lifecycle remain coupled risks.
   Epic 4 and prior retros identified case deletion and dedup lifecycle concerns. Epic 5 improved tenant-level deletion and guard behavior, but lower-level lifecycle carry-forwards still affect the trust story around deletion and re-ingestion.

## Previous Retro Follow-Through

Epic 4 produced seven action items aimed at making Epic 5 tenant-safe around graph traversal, confidence promotion, gap markers, deleting-state behavior, and auth scope clarity.

| Previous action | Status | Evidence |
|---|---|---|
| A1: Assert traversal edge metadata contains no cross-tenant node IDs | Partially addressed | Story 5.3 added graph isolation verification and skipped integration scenarios for identical graph structures. Edge metadata and gap-marker checks still need executable Gate 2 coverage. |
| A2: Add tenant-scoped confidence promotion negative coverage | Not fully addressed | Story 5.4 audited graph query scoping, but no explicit confidence-promotion tenant-negative proof was found in Epic 5 story records. |
| A3: Treat gap markers as tenant-sensitive data | Partially addressed | Story 5.3 validates graph isolation structurally; explicit gap-marker leakage checks remain a carry-forward. |
| A4: Decide Memories Server authN/authZ scope | Deferred explicitly | Story 5.4 kept DAPR API token configuration and did not implement tenant authorization middleware. `Story-9.3-MemoriesServerAuthN` tracks the cross-cutting retrofit. |
| A5: Add `TENANT_DELETING` validation for graph-facing requests | Mostly addressed | Story 5.2 introduced `TenantStatusGuard`; Story 5.4 routed active-tenant validation through tenant-aware status mapping. |
| A6: Keep structural edges excluded from default causal traversal | Maintained | Epic 5 did not weaken the Epic 4 traversal taxonomy. |
| A7: Track stub fallback retirement | Still carry-forward | `deferred-work.md` still tracks content-absent fallback retirement after stub backfill evidence. |

Winston (Architect): "The team applied the most important Epic 4 lesson: graph tenant boundaries must be structural. The unresolved part is proof depth, not direction."

Murat (Test Architect): "The skipped fixtures are now the primary Gate 2 risk. They are named, but named debt is still debt until the gate can execute."

## Key Lessons

1. Tenant isolation is not a single feature.
   It spans provisioning, deletion, search, ingestion, graph traversal, configuration, tenant registry state, actor state, endpoint validation, and backend failure semantics.

2. Physical separation is necessary but not sufficient.
   Separate indexes and graph databases reduce leakage risk, but registry validation, mismatch monitoring, and verification endpoints are what make failures observable.

3. Operator diagnostics must degrade instead of crashing.
   Isolation verification, tenant summaries, and search degradation all need to report unavailable infrastructure explicitly. A diagnostic surface that fails closed without context is not useful to operators.

4. Runtime-owned security needs runtime proof.
   DAPR API tokens and sidecar behavior cannot be fully proven by unit tests. The project needs stable fixture coverage for sidecar-level checks.

5. Integration deferrals should have a single owner and a gate.
   Epic 5 created many skipped scenarios. The next quality move is not adding more placeholders; it is converting the existing ones into a reliable Gate 2 execution set.

6. Deletion is an isolation feature.
   Tenant deletion is not cleanup only. It prevents stale data, cross-tenant confusion, and lifecycle drift across Redis keys, indexes, graph databases, registry entries, and future actor state.

7. Configuration changes are data-integrity events.
   Embedding provider/model/dimension updates can invalidate existing vectors. Story 5.5 correctly treats breaking changes as explicit operator acknowledgments rather than casual settings updates.

## Next Epic Preparation

The nominal next epic after Epic 5 is Epic 6: Ingestion Pipeline Resilience and Operations. Sprint status now marks Epic 6 as done and its retrospective is already recorded, so this section captures continuity rather than kickoff preparation.

Epic 6 depended on Epic 5 in concrete ways:

- URL, directory, and failed-unit ingestion paths needed tenant status guards to reject unavailable tenant states.
- Per-tenant load management depended on tenant configuration and rate-limit propagation from Story 5.5.
- Recovery and re-ingestion needed the tenant lifecycle model from Stories 5.1 and 5.2.
- Pipeline durability and retry behavior needed to preserve tenant identity across workflow state, backend writes, and diagnostic surfaces.

The post-Epic-5 preparation concern is now Gate 2 closure, not Epic 6 readiness. The project should not treat the tenant-isolation gate as fully accepted until the deferred integration scenarios have either executed or been replaced by stronger evidence.

## Readiness Assessment

Testing and quality: strong at unit and focused-component levels. Story records report broad passing server and contract suites, plus targeted tests for tenant registry, tenant status guards, mismatch detection, tenant metrics, hybrid degradation, and retry policy pins. Residual risk remains around skipped Aspire fixture coverage and pre-existing integration/AppHost constraints noted in story records.

Deployment and release state: Epic 5 is complete in story tracking. Runtime security is not complete for externally exposed server access because identity-based authorization remains deferred.

Stakeholder acceptance: sprint status marks Epic 5 and all six stories as done. The epic maps to FR38 through FR45, FR66, FR69, and FR70.

Technical health: good, with two caveats. First, tenant logic now spans workflows, endpoints, services, actors, Redis, FalkorDB, and DAPR sidecar configuration, so future changes need explicit tenant-boundary review. Second, skipped fixture coverage is the main quality gap.

Unresolved blockers: none blocking retrospective completion. Gate 2 acceptance remains conditional on executable isolation evidence and the server authN/authZ decision.

## Significant Discovery Check

Epic update required: yes for Gate 2 exit criteria, not because Epic 5's direction was wrong.

The planning assumption that physical isolation plus endpoint enforcement would satisfy Gate 2 is directionally sound, but Epic 5 revealed that the acceptance evidence must be stricter than story status. The project needs an explicit Gate 2 sign-off checklist that treats deferred integration fixtures, tenant auth posture, graph metadata, gap markers, and deletion/re-ingestion edges as acceptance items.

Significant changes to carry forward:

1. Gate 2 requires executable isolation proof, not only unit coverage and skipped integration scaffolds.
   Impact: Stories with skipped Aspire scenarios cannot be used alone to claim hard-gate completion.

2. Memories Server authN/authZ is a separate cross-cutting security story.
   Impact: Epic 5 proves tenant ID isolation and DAPR token setup, but not full caller-to-tenant authorization on the Server surface.

3. Graph metadata and gap markers remain tenant-sensitive.
   Impact: traversal checks should inspect returned nodes, connected IDs, edge metadata, and gap identifiers.

4. Operational logs are not a durable audit trail.
   Impact: product language and future compliance work should distinguish MVP operational logging from Phase 2 audit storage.

## Action Items

| ID | Action | Owner | Success criteria |
|---|---|---|---|
| A1 | Convert Epic 5 skipped Aspire scenarios into a Gate 2 isolation suite | Murat (Test Architect) with Amelia (Developer) | Provisioning, deletion, isolation verification, context enforcement, degradation, and DAPR token scenarios execute in the fixture or have stronger replacement evidence. |
| A2 | Create a Gate 2 sign-off checklist | John (Product Manager) with Murat (Test Architect) | Checklist covers search, ingestion, traversal nodes, edge metadata, gap markers, confidence promotion, malformed tenant IDs, swapped tenant IDs, deletion state, and backend degradation. |
| A3 | Scope Memories Server authN/authZ retrofit | Winston (Architect) with Alice (Product Owner) | Decision records whether the auth retrofit is required before external exposure, and `Story-9.3-MemoriesServerAuthN` is either scheduled or explicitly risk-accepted. |
| A4 | Add tenant-negative confidence promotion proof | Amelia (Developer) | Updating an edge in tenant A cannot discover or mutate an edge that exists only in tenant B. |
| A5 | Treat `TENANT_MISMATCH` as an operational incident signal | Winston (Architect) | Operator guidance explains the meaning of Critical mismatch events and the investigation path. |
| A6 | Separate operational logging from durable audit commitments | Paige (Technical Writer) | Docs use operational-log language for MVP behavior and reserve audit-trail language for a durable store. |
| A7 | Preserve tenant-boundary review on future graph and search changes | Amelia (Developer) | Future graph/search stories explicitly state how tenant ID, registry state, backend selection, and returned metadata remain tenant-safe. |

## Team Agreements

- Tenant isolation changes require evidence across all three backends, not only one happy-path endpoint.
- Graph responses are security-sensitive because metadata and gap markers can leak relationships even when node payloads are absent.
- DAPR token configuration is channel security; it is not tenant authorization.
- `TENANT_MISMATCH` must stay internal-facing and operator-visible, with user responses staying non-leaky.
- Skipped integration tests are acceptable only when they are tracked as gate debt with an owner.
- Configuration updates that affect indexed data require explicit integrity handling.

## Closure

Amelia (Developer): "Epic 5 is complete from story tracking and retrospective tracking. The core tenant-isolation architecture held."

Alice (Product Owner): "The product promise is stronger now, but the hard gate still needs executable acceptance evidence."

Winston (Architect): "The architecture is coherent: physical separation, explicit registry state, guarded endpoints, and diagnostics. The remaining security question is identity-bound authorization on the Server surface."

Murat (Test Architect): "My sign-off condition is clear: turn the deferred fixture scenarios into a Gate 2 suite and include graph metadata and gap markers."

Paige (Technical Writer): "I will keep the wording honest: operational logs now, durable audit trail later."

Amelia (Developer): "Retrospective complete. Epic 5 delivered the tenant-isolation system; the carry-forward is proving it at the gate and closing the auth posture before external exposure."

