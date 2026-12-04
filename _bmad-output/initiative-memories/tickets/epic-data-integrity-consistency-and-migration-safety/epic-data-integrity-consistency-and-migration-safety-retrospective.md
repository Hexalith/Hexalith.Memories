---
type: "retrospective"
epic: "epic-data-integrity-consistency-and-migration-safety"
title: "Data Integrity, Consistency & Migration Safety retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-21-retro-2026-07-05.md"]
---

# Data Integrity, Consistency & Migration Safety retrospective

## epic-21-retro-2026-07-05

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-21-retro-2026-07-05.md`

# Epic 21 Retrospective: Data Integrity, Consistency and Migration Safety

Project: Hexalith.Memories
Facilitator: Amelia (Senior Software Engineer)
Project Lead: Jerome
Recorded: 2026-07-05
Status: Complete
Mode: Autonomous artifact-based retrospective for the explicitly requested Epic 21.
Source evidence: `sprint-status.yaml`; stories 21.1-21.10; `epic-20-retro-2026-07-04.md`; `epics.md`; `architecture.md`; `prd.md`; `research/architecture-audit-2026-07-04.md`; current implementation under `src/`; focused tests under `tests/`.

---

## Epic Review

Epic 21 closed the data-integrity and migration-safety remediation cluster from the architecture audit. The epic moved the write model toward Hexalith.EventStore command acceptance with rebuildable projections, separated natural-language vector keys from raw vector keys, centralized memory/vector key construction, completed deletion cleanup, made event routing retry-capable for unavailable tenants, hardened dedup races, made tenant registry updates CAS/transactional, implemented blue/green embedding migration, and expanded migration subsystem coverage.

Completed registered stories: 10 of 10.

| Story | Result | Validation signal |
|---|---|---|
| 21.1 Consistency Model Decision | Ratified EventStore aggregate source of truth with Redis/FalkorDB/Dapr state as rebuildable projections/read models. | Architecture and consistency docs updated; documentation guard tests added and reviewed. |
| 21.2 Transactional Multi-Backend Mutation | Routed case, annotation, memory-unit deletion, case deletion, and tenant lifecycle mutation boundaries through `IMemoriesCommandStore` before projection fan-out. | EventStore aggregate tests, projection workflow tests, tenant registry tests, Server/EventStore focused builds, solution build. |
| 21.3 Natural-Language Vector Namespace Separation | Moved NL hashes to `{tenant}:vecnl:*`, preserved legacy migration input, and fixed raw/NL migration inventory. | A4 focused Server tests, migration store tests, full Server test assembly, solution build. |
| 21.4 Key-Schema Single Source of Truth | Centralized memory/vector key and index helpers in `IndexSchemaDefinitions`; added literal guard coverage. | 279 focused key-schema tests, full Server test assembly, solution build. |
| 21.5 Deletion Completeness | Added aggregate-case-map cleanup, route-cache invalidation/revalidation, tenant key sweeps, and activity registration. | EventStore and Server focused tests, solution build; Docker-backed tenant deletion execution blocked by environment. |
| 21.6 Event Routing for Unknown/Unavailable Tenants | Changed tenant-not-found/deleting/unavailable event intake to HTTP 500 retry posture while preserving intentional permanent drops. | EventStore and Server event-intake focused tests, docs guard tests, solution build. |
| 21.7 Dedup Race and Duplicate-Instance Handling | Made permanent dedup first-writer-wins, compensated duplicate losers, and mapped duplicate workflow instances safely. | EventStore, CLI, and full Server in-process suites; review fixed owner-checked cleanup and duplicate detector false positives. |
| 21.8 Tenant Registry CAS and Rollback Integrity | Added ETag CAS status updates, owner-aware rollback protection, and transactional entry+index updates. | Tenant registry, workflow, endpoint, Contracts, and full Server/Contracts suites; solution build. |
| 21.9 Blue/Green Embedding Migration | Replaced destructive rebuild with staging keys/indexes, alias cutover, rollback, owner lock, heartbeat, and abort. | Full Server test assembly and solution build; review fixed rollback marker preservation and staging-index cleanup. |
| 21.10 Migration Subsystem Test Coverage | Added dimension mismatch guards, migration/store/tool tests, RedisStack integration coverage, and rollback end-state fixes. | Migration unit suite, Server full suite, integration assembly build, solution build; RedisStack execution blocked by Docker socket permission. |

Amelia (Developer): "Epic 21 is complete from the registered story set: ten stories, ten done rows, all reviewed, and all tied to the audit findings they were created to close."

Winston (Architect): "The largest change is architectural: Redis and FalkorDB are no longer treated as durable truth for domain mutations. They are projections with recovery paths."

Murat (Test Architect): "The reviews mattered. They found runtime dispatch, rollback marker, owner-check, and duplicate-detection problems that normal happy-path tests would not have exposed."

Paige (Technical Writer): "The docs improved during the epic, but the close-out pass still found real drift. That needs to remain part of remediation closure."

## Delivery Summary

- Registered Epic 21 stories completed: 10 of 10.
- Epic 21 retrospective status before this document: `optional`.
- Epic 21 retrospective status after this document: `done`.
- Epic row before this document: `in-progress` with all registered stories `done`.
- Epic row after this document: `done`.
- Audit findings addressed: A3, A4, A5, A16, A17, A22, A27, A28, A44, A47.
- Production incidents found in story records: none.
- Broad validation pattern: focused builds, in-process xUnit v3 runs, and solution builds passed across the epic. Normal VSTest execution and Docker/Testcontainers execution remained blocked in this sandbox by local socket permissions.

## What Went Well

1. **Decision-first sequencing worked.**
   Story 21.1 forced the consistency model decision before A3 implementation. That prevented the epic from hardening direct Redis/FalkorDB writes as if they were the final architecture.

2. **Review fixes caught operationally significant defects.**
   Reviews found unobserved child workflows, missing Dapr workflow activity registration, migration inventory miscounting, missing tenant index repair, owner-check race gaps, duplicate detector false positives, rollback marker overwrite, and staging index cleanup gaps.

3. **Key-schema centralization reduced future migration risk.**
   Story 21.4 moved production key and index construction behind helpers and added a guard against raw production memory/vector literals. That directly supports Epic 22 retrieval work.

4. **Migration safety moved from destructive to recoverable.**
   Story 21.9 introduced staging keys/indexes, alias cutover, rollback, owner locks, heartbeat, abort, and deleted-tenant cleanup. Story 21.10 then added coverage for wrong dimensions and rollback end states.

5. **Previous Epic 20 practices carried forward.**
   Stories kept audit-anchor preflight, preserved auth/tenant/security regression guards, and used docs as part of close-out evidence.

## Challenges

1. **Implementation touched many shared paths.**
   Consistency, case mutations, tenant lifecycle, ingestion, EventStore intake, vector migration, search key construction, tenant deletion, and operator docs all moved in one epic. The blast radius was high.

2. **Several defects only appeared during review.**
   The recurring pattern was not lack of effort; it was missing adversarial coverage for workflow dispatch, rollback semantics, and race cleanup. Review became a necessary quality gate, not ceremony.

3. **Environment limitations constrained integration proof.**
   VSTest was blocked by sandbox TCP listener permissions. Docker/Testcontainers RedisStack lanes compiled but could not execute where Docker socket access was denied. Story records generally handled this well by using xUnit v3 in-process fallbacks and documenting blocked lanes.

4. **Documentation still drifted around cross-epic contracts.**
   The post-retro verification found stale phrasing in architecture and consistency docs after the code had moved to EventStore command boundaries and opaque memory-unit IDs.

5. **File List and evidence hygiene required repeated correction.**
   Multiple reviews fixed story File List drift. The process improved, but the pattern is still visible enough to keep as an action item.

## Previous Retrospective Follow-Through

Epic 20 recorded five action items. Epic 21 completed three, kept one open by scope, and left one sprint-hygiene item open.

| Epic 20 action item | Epic 21 outcome | Status |
|---|---|---|
| Keep `20.5-A41-ACCESS-TELEMETRY-RETENTION` visible | Not addressed by Epic 21; retention/TTL remains outside this data-integrity epic. | Open |
| Carry the Story 19.4 migration-marker target-consistency cluster into Epic 21, especially 21.9 and 21.10 | Completed. Stories 21.9 and 21.10 explicitly carried the marker ownership, rollback, abort, and target-consistency cluster. | Done |
| Preserve Epic 20 security regression guards during Epic 21 data-path changes | Completed. Story evidence repeatedly records auth/tenant/security guard preservation and focused validation. | Done |
| Treat remediation documentation as a first-class close-out gate | Completed for Epic 21 by this retrospective's documentation verification and patch pass. | Done |
| Define a tracking convention for one-shot/story-automator artifacts outside registered rows | Not addressed by Epic 21. | Open |

Amelia (Developer): "The migration-marker handoff from Epic 20 worked. It showed up directly in 21.9 and 21.10."

Winston (Architect): "The open A41 retention item is still real, but it was correctly not pulled into Epic 21."

## Next Epic Preparation

Next epic: **Epic 22: RAG Retrieval Quality and Correctness**.

Epic 22 closes A8, A9, A29, A30, A48, A49, and A50. It will build on Epic 21's key-schema helpers, tenant isolation posture, case ownership semantics, and projection consistency assumptions.

Preparation needed:

- Re-verify Epic 22 anchors against current retrieval code before story creation. Several Epic 21 changes moved search, key, case, graph, and vector paths.
- Preserve `IndexSchemaDefinitions` as the key/index authority. Epic 22 retrieval fixes must not reintroduce raw production `:mu:`, `:vec:`, or `:vecnl:` literals.
- Keep case attribution and tenant authorization visible in retrieval tests. Epic 22 includes case-scoped traversal and hybrid pagination; these must not weaken Epic 20 or Epic 21 boundaries.
- Decide the retrieval scoring approach before implementing Story 22.4. The epic allows RRF or calibrated per-axis scoring; the story should select one explicitly and test deterministic behavior.
- Keep migration and retrieval compatibility in view. Blue/green active aliases and staging indexes must not be bypassed by semantic or NL search paths.

Epic update required for Epic 22: **No**. The plan still matches the audit findings. The main requirement is anchor refresh and guard preservation before implementation begins.

## Readiness Assessment

**Testing and quality:** Accepted for retrospective closure. Story evidence records focused passing suites and solution builds. Docker-backed migration lanes were added and compile, but execution remains blocked by local Docker socket permissions in this environment.

**Deployment and release state:** The epic changed production-relevant behavior: command acceptance through EventStore gateway, projection workflows, vector key namespace, tenant deletion sweeps, EventStore intake retry posture, dedup semantics, tenant registry CAS/transactions, and blue/green migration commands.

**Stakeholder acceptance:** Epic 21 was explicitly requested through the approved 2026-07-04 audit remediation proposal and all registered story rows are `done`.

**Technical health:** Data integrity and migration safety are materially stronger. Remaining high-risk clusters now sit mostly in Epic 22 retrieval correctness, Epic 23 ingestion scalability, Epic 24 observability/performance/isolation, Epic 25 factorization, Epic 26 CI/deployment readiness, and the carried A41 retention/TTL item.

**Unresolved blockers for retrospective closure:** None.

**Unresolved blockers for production exposure:** Docker-backed RedisStack migration tests need an executable environment lane; A41 retention/TTL remains open; Epic 22 retrieval correctness remains pending.

## Action Items

| # | Action | Owner | Category | Success criteria |
|---|---|---|---|---|
| 1 | Reconcile the consistency inspect opaque-ID contract across docs and API messaging. | Paige, Amelia | API documentation / Contract hygiene | `docs/dev/consistency.md` and the HTTP error guidance agree with the live opaque-memory-id behavior or a documented validation change is deliberately made. |
| 2 | Preserve EventStore command-boundary and projection workflow guards while Epic 22 changes retrieval/case attribution code. | Amelia, Winston, Murat | Architecture / Testing | Epic 22 stories keep 21.2 architecture guards green and do not reintroduce direct authoritative Redis/FalkorDB domain writes. |
| 3 | Keep key-schema literal guards in the Epic 22 close-out checklist. | Amelia, Murat | Testing / Migration safety | Retrieval changes use `IndexSchemaDefinitions`; the literal guard remains green after semantic, NL, graph, and hybrid search changes. |
| 4 | Provide a runnable or explicitly accepted infrastructure lane for RedisStack migration integration tests. | Murat, Amelia | Test infrastructure | The RedisStack migration class either executes in an approved CI/local lane or has a tracked accepted-debt entry naming the blocker and re-open trigger. |
| 5 | Add review-found workflow/runtime defects to future remediation story checklists. | Amelia | Process | Story checklists explicitly cover Dapr workflow activity registration, observed child workflows, owner-checked cleanup, rollback marker preservation, and File List reconciliation. |

## Team Agreements

- Decision-first stories must gate dependent implementation when an architecture choice changes the source-of-truth model.
- Cross-store mutation work must prove command acceptance happens before projection fan-out and that projection failures are retryable or compensatable.
- Review findings that expose runtime dispatch or rollback defects become future checklist items.
- Docker/Testcontainers blockers must be labeled as environment blockers, not product test failures, and paired with the strongest runnable fallback evidence.
- Documentation that describes architecture decisions, operator contracts, key shapes, migration semantics, or API predicates is part of epic close-out.

## Documentation Follow-Up Candidates

The retrospective identified these documentation areas for verification against code:

- `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md` multi-backend consistency and FR6 driver text.
- `docs/dev/consistency.md` consistency inspect predicate and opaque memory-unit ID examples.
- `docs/dev/memory-unit-id-stability.md` current architecture cross-reference.
- `docs/dev/eventstore-integration.md` EventStore retry/dedup/NL namespace contract.
- `docs/operations/embedding-providers.md` blue/green migration, rollback, abort, and staging cleanup runbook.
- `docs/dev/ingest-contract.md` permanent dedup first-writer-wins contract.
- `README.md` public documentation links.

Verification results and applied updates are recorded in `_bmad-output/implementation-artifacts/epic-21-doc-update-verification-2026-07-05.md`.

## Closure

Amelia (Developer): "Epic 21 is reviewed and ready to close. The system now has stronger source-of-truth, projection, key-schema, deletion, routing, dedup, registry, and migration guarantees."

Winston (Architect): "The next risk is retrieval correctness. The consistency foundation is no longer the excuse; Epic 22 has to preserve it while fixing scoring, pagination, and case scope."

Murat (Test Architect): "The test story is clear: runnable focused suites are strong, but RedisStack execution still needs a real lane."

Paige (Technical Writer): "The docs are mostly aligned, and the remaining drift is now explicit."

Jerome (Project Lead): "Approved. Close Epic 21 and proceed with the Epic 22 handoff."

