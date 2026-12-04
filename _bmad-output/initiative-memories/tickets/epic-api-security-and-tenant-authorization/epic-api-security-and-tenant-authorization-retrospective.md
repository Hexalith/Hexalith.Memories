---
type: "retrospective"
epic: "epic-api-security-and-tenant-authorization"
title: "API Security & Tenant Authorization retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-20-retro-2026-07-04.md"]
---

# API Security & Tenant Authorization retrospective

## epic-20-retro-2026-07-04

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-20-retro-2026-07-04.md`

# Epic 20 Retrospective: API Security and Tenant Authorization

Project: Hexalith.Memories
Facilitator: Amelia (Senior Software Engineer)
Project Lead: Jerome
Recorded: 2026-07-04
Status: Complete
Mode: Autonomous artifact-based retrospective for the explicitly requested Epic 20.
Source evidence: `sprint-status.yaml`; stories 20.1-20.6; story test summaries; `epic-19-retro-2026-07-04.md`; `epics.md`; `architecture.md`; `prd.md`; `sprint-change-proposal-2026-07-04.md`; `research/architecture-audit-2026-07-04.md`; current implementation under `src/` and focused tests under `tests/`.

---

## Epic Review

Epic 20 converted the audit's largest API security risk cluster into implemented guardrails. The Server now has bearer authentication, tenant-claim authorization, principal-derived audit identity, tenant-scoped ingestion status, MCP production signing-key protection, inbound per-tenant request limiting, expanded mutation audit coverage, and shared RediSearch dialect-2 escaping.

Completed registered stories: 6 of 6.

| Story | Result | Validation signal |
|---|---|---|
| 20.1 Server Authentication Foundation | Added Server JWT bearer auth, fallback authenticated-user policy, named anonymous infrastructure exceptions, AppHost bearer propagation, and route drift guards. | Full Server assembly passed after review; solution build passed; route inventory tests added. |
| 20.2 Tenant Authorization Filter and Principal-Derived Audit Identity | Added Server tenant-claim normalization, tenant authorization middleware/filter coverage, and principal-derived audit user resolution. | Full Server assembly passed after review; cross-tenant denial and audit identity tests added. |
| 20.3 Tenant-Scope Workflow and Batch Status Endpoints | Replaced raw single-workflow `WorkflowState` output with `IngestionWorkflowStatus`; authorized workflow/batch status by stored tenant before disclosure or fan-out. | Server and Contracts focused tests passed; solution build passed; unreadable state review fix applied. |
| 20.4 MCP Production Signing-Key Hardening | Made production MCP startup reject symmetric `SigningKey` and reject production authority mode without HTTPS metadata. | MCP validator/startup/auth regression tests passed; solution build passed; MCP docs updated. |
| 20.5 Inbound Rate Limiting, Quotas and Audit Completeness | Added ASP.NET Core inbound fixed-window request limiting, shared route/body-bound tenant quota store, rate-limit metrics, and mutation audit operation families. | 133 focused Server tests passed after review; solution build passed; A41 retention deferred explicitly. |
| 20.6 RediSearch Query-Injection Hardening | Added shared RediSearch query escaper and parser-error classifier across syntactic, semantic, hybrid, and graph-scoped search paths. | 164 focused search tests passed; full Server assembly passed; solution build passed. |

Amelia (Developer): "Epic 20 is complete from the registered story set: six security remediation stories, all done, all reviewed, all with focused validation."

Winston (Architect): "The trust boundary moved from planned architecture into actual runtime behavior. That is the important shift."

Murat (Test Architect): "The validation pattern was stronger than Epic 19. Each story paired narrow implementation with negative tests and review-driven fixes."

Paige (Technical Writer): "The implementation also exposed documentation drift. Some docs still described Server auth and tenant authorization as future work."

## Delivery Summary

- Registered Epic 20 stories completed: 6 of 6.
- Epic 20 retrospective status before this document: `optional`.
- Epic 20 retrospective status after this document: `done`.
- Epic row before this document: `in-progress` with all registered stories `done`.
- Epic row after this document: `done`.
- Audit findings addressed by implementation: A1, A2, A6, A20, A31, and the request-limiting/audit-emission slice of A41.
- A41 residual retained: access-telemetry retention/TTL remains deferred as `20.5-A41-ACCESS-TELEMETRY-RETENTION`.
- Production incidents found in story records: none.
- Broad validation: every story records focused tests plus solution build success; `dotnet test` solution-level execution remained blocked by the known VSTest TCP listener sandbox limitation and was replaced by xUnit v3 executable runs where needed.

## What Went Well

1. **Audit-anchor preflight became a working safety practice.**
   Each story re-verified stale audit line anchors against current code before implementation. That prevented the team from fixing old line numbers instead of current risks.

2. **Security failures moved earlier in the request path.**
   20.1 rejects anonymous API traffic before handlers run. 20.2 denies cross-tenant access before business dependencies execute. 20.3 authorizes stored workflow/batch ownership before returning status or fan-out. 20.5 rejects over-limit requests before endpoint work.

3. **Review fixes caught real edge cases.**
   Senior reviews found missing actor anonymous-route inventory, malformed tenant bypass behavior, spoofable lookup audit identity, unreadable workflow-state handling, split rate-limit quota stores, display-name audit error-code loss, and incomplete story file lists.

4. **Tests targeted negative security behavior.**
   The epic added route inventory guards, cross-tenant denial tests, principal-derived audit tests, safe DTO serialization tests, MCP production config tests, request-rate-limit rejection tests, and adversarial RediSearch escaping tests.

5. **The Epic 19 handoff pattern held.**
   Stories 20.1 and 20.2 cross-linked and resolved the existing auth and tenant-authorization deferred entries instead of duplicating backlog homes.

## Challenges

1. **Architecture and operator docs lagged behind implementation.**
   `architecture.md` still framed `TenantAuthorizationMiddleware` as deferred Phase 1.5 work. Deployment and MCP docs still contained stale Server-auth and `memories-server` upstream language.

2. **Status and telemetry docs became stale during implementation.**
   Route documentation did not describe the new safe `IngestionWorkflowStatus` projection, and telemetry docs still described only the older five audit operation families with spoofable/header-based user resolution.

3. **A41 was intentionally split.**
   Inbound request limiting and mutation audit coverage landed, but access-telemetry retention/TTL did not. The story correctly deferred it, but future planning must not treat A41 as completely closed until retention is resolved.

4. **Test-runner environment remains a recurring workflow concern.**
   The known VSTest TCP listener sandbox failure recurred. The xUnit v3 executable fallback is now routine, but story evidence must keep distinguishing environment blockers from product test failures.

5. **Epic 20 increased cross-cutting surface area in `Program.cs`.**
   The changes were intentionally scoped, but auth, tenant filtering, rate limiting, audit wrappers, and status handling all reinforce the need for Epic 25 route/composition factorization after security posture stabilizes.

## Previous Retrospective Follow-Through

Epic 19 recorded four action items. Epic 20 completed two, left one for Epic 21, and left one sprint-hygiene item open.

| Epic 19 action item | Epic 20 outcome | Status |
|---|---|---|
| Cross-link 20.1 and 20.2 to existing auth and tenant-authorization deferred entries | Completed. 20.1 resolved `Story-9.3-MemoriesServerAuthN`; 20.2 resolved/cross-linked D8/A2 tenant authorization. | Done |
| Apply accepted-debt review pattern during Epic 20 story creation | Completed. Each story performed audit-anchor preflight and checked existing deferred work before claiming closure. 20.5 explicitly deferred the retention slice instead of overstating A41 closure. | Done |
| Carry Story 19.4 migration-marker target-consistency cluster into Epic 21 planning | Not yet applicable. Epic 21 is backlog and starts with 21.1 consistency-model decision. | Open |
| Define tracking convention for one-shot artifacts | Not addressed by Epic 20. Story-automator artifacts exist, but the convention still needs explicit policy. | Open |

Amelia (Developer): "Two Epic 19 process commitments showed up directly in Epic 20: cross-link instead of duplicate, and audit-anchor preflight before implementation."

Winston (Architect): "The open item that matters next is Epic 21 planning. The consistency decision must absorb the migration-marker lessons before implementation starts."

## Next Epic Preparation

Next epic: **Epic 21: Data Integrity, Consistency and Migration Safety**.

Epic 21 closes A3, A4, A5, A16, A17, A22, A27, A28, A44, and A47. It starts with a decision-first story: 21.1 must ratify the consistency model for `Case`, `MemoryUnit`, and `Tenant` before dependent implementation begins.

Dependencies and preparation:

- Keep the Epic 20 audit-anchor preflight pattern for every Epic 21 story; several audit anchors are already known to move as remediation lands.
- Resolve 21.1 before implementing 21.2; direct multi-backend mutation fixes depend on the ratified model.
- Carry the Story 19.4 migration-marker target-consistency cluster into 21.9 and 21.10 planning.
- Preserve Epic 20 security guardrails while changing data paths: bearer auth, tenant authorization, principal-derived audit identity, rate-limit partitioning, and safe error responses must remain intact.
- Review documentation drift after each Epic 21 story because `architecture.md` still contains older consistency and phase assumptions.

## Change Detection

Epic update required for Epic 21: **No**. Epic 21 already starts with the correct decision-first gate and covers the data-integrity findings that Epic 20 did not touch.

Planning attention required: **Yes**. Epic 21 story creation should explicitly reference the Epic 20 learning that documentation and implementation drift quickly during remediation. Story files must name the exact code anchors re-verified at creation and at implementation.

Significant discoveries:

1. A41 is partially closed, not fully closed. Inbound request limiting and audit emission coverage landed; retention/TTL remains deferred and must stay visible.
2. Documentation drift is now a concrete follow-up class, not a hypothetical risk. Architecture, deployment, MCP, route-surface, rate-limiting, and telemetry docs had verified discrepancies after Epic 20 implementation.
3. Server Dapr app-id default is `memories`; stale `memories-server` references remain risky for MCP/service-invocation guidance unless corrected.

## Readiness Assessment

**Testing and quality:** Accepted for Epic 20 closure. Each story records focused validation and solution build success. Environment-limited `dotnet test` runs were replaced with xUnit v3 executable runs where required.

**Deployment and release state:** Epic 20 added production-relevant config and behavior: Server JWT bearer configuration, MCP production auth validation, `InboundRateLimiting` settings, and low-cardinality rate-limit metrics. Operator docs required updates and were verified against code.

**Stakeholder acceptance:** Epic 20 was explicitly requested through the approved 2026-07-04 remediation proposal and has all registered story rows `done`.

**Technical health:** The external API security posture is materially stronger. Remaining high-risk areas are now the Epic 21 data-integrity/migration findings, Epic 23 ingestion scalability, Epic 24 observability/performance, Epic 25 factorization, and Epic 26 deployment/test-readiness.

**Unresolved blockers for retrospective closure:** None.

**Unresolved blockers for production exposure:** A41 retention/TTL, Epic 21 consistency/migration safety, Epic 24 physical isolation decision, and Epic 26 deployment/test-readiness remain open.

## Action Items

| # | Action | Owner | Category | Success criteria |
|---|---|---|---|---|
| 1 | Keep `20.5-A41-ACCESS-TELEMETRY-RETENTION` visible until a retention/TTL mechanism or explicit accepted-debt disposition is implemented. | Amelia, Murat | Operations / Audit | Deferred entry remains open and is reviewed before any claim that A41 is fully closed. |
| 2 | Carry the Story 19.4 migration-marker target-consistency cluster into Epic 21 story creation, especially 21.9 and 21.10. | Winston, Amelia, Murat | Architecture / Testing | Epic 21 story files explicitly map the cluster to implementation or a documented deferral. |
| 3 | Preserve Epic 20 security regression guards during Epic 21 data-path changes. | Amelia, Murat | Testing | Auth, tenant authorization, audit identity, rate-limit, and RediSearch escaping focused test classes remain green after Epic 21 changes. |
| 4 | Treat remediation documentation as a first-class close-out gate for security/data-integrity stories. | Paige, Winston | Documentation / Architecture | Docs that describe auth, tenant boundaries, status contracts, rate limiting, audit telemetry, and Dapr app-ids are checked against code before each epic retrospective closes. |
| 5 | Define a tracking convention for one-shot or story-automator artifacts that sit outside registered story rows. | Amelia | Sprint hygiene | Future one-shot artifacts are either represented by status rows or explicitly labeled outside the registered epic story set. |

## Team Agreements

- Security remediation stories must re-run audit-anchor preflight before implementation and record moved anchors.
- Existing deferred entries are cross-linked or resolved; duplicate backlog homes are avoided.
- Partial finding closure must be named explicitly. A41 retention remains open until implemented or accepted with rationale.
- Negative tests are required for security boundaries, not just happy-path success.
- Documentation that describes operational security behavior is part of close-out evidence.
- The xUnit v3 executable fallback is acceptable evidence when the VSTest TCP listener is blocked by the sandbox, provided the exact command and result are recorded.

## Documentation Follow-Up Candidates

The retrospective identified these documentation areas for verification against code:

- `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md` security and API boundary sections.
- `docs/operations/deployment-configuration.md` Server auth/security propagation language.
- `docs/dev/mcp-server.md` MCP upstream app-id and Server ingress posture.
- `docs/operations/route-surface.md` status endpoint contract and authenticated API posture.
- `docs/operations/rate-limiting.md` inbound HTTP request limiting configuration and metrics.
- `docs/dev/telemetry.md` audit operation taxonomy and principal-derived user identity.

These candidates are not automatically assumed stale; each must be checked against implementation before patching.

## Closure

Amelia (Developer): "Epic 20 is reviewed and ready to close. The API boundary is authenticated, tenant-aware, rate-limited, and safer against query-shaped failures."

Winston (Architect): "The next epic must now do the same quality of work for consistency and migration safety. Decision-first means no pretending the architecture is already ratified."

Murat (Test Architect): "The regression net is real. Keep it alive while Epic 21 changes the data paths."

Paige (Technical Writer): "The docs are catching up to the code now. That must remain part of remediation close-out, not cleanup later."

Jerome (Project Lead): "Approved. Close Epic 20 and proceed with the Epic 21 handoff."

