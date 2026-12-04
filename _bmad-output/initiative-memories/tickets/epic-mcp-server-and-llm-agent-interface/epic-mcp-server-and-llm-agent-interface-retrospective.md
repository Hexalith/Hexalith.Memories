---
type: "retrospective"
epic: "epic-mcp-server-and-llm-agent-interface"
title: "MCP Server & LLM Agent Interface retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-10-retro-2026-04-30.md"]
---

# MCP Server & LLM Agent Interface retrospective

## epic-10-retro-2026-04-30

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-10-retro-2026-04-30.md`

# Epic 10 Retrospective: MCP Server & LLM Agent Interface

Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Status: Complete
Source evidence: `sprint-status.yaml`, Epic 10 story files, `epics.md`, `architecture.md`, `prd.md`, Epic 9 retrospective, `deferred-work.md`

## Epic Review

Epic 10 delivered the MCP interface for LLM agents. The completed stories were:

- 10.1 MCP Server & Tool Registration
- 10.2 Token-Budget Responses & Authentication

Both stories are marked `done` in sprint status. The epic itself is also marked `done`; this retrospective closes the remaining `epic-10-retrospective` entry.

## Facilitation Snapshot

Amelia (Developer): "Jerome selected Epic 10 directly, so we are reviewing the MCP Server and LLM Agent Interface without re-running epic discovery."

Alice (Product Owner): "This epic turned the memory engine into something LLM agents can actually use: search, ingest, traverse, and case lookup through a bounded tool surface."

Winston (System Architect): "The important architectural result is that MCP stayed additive. It runs as a separate DAPR service, owns the tool layer, and reaches Memories Server through service invocation instead of bypassing the domain boundary."

Murat (Test Architect): "The quality picture is strong at contract, unit, and focused integration levels. The remaining risk is not hidden: trace-hop proof and extended auth scenarios are named follow-ups."

Paige (Technical Writer): "The operator docs and ADRs now explain the MCP auth model, token-budget placement, JWT decision, and why MCP authorization is tenant-level rather than per-tool."

## What Went Well

- Story 10.1 created a separate `Hexalith.Memories.Mcp` project with the four FR54 tools: `search_memory`, `ingest_content`, `traverse_relations`, and `get_case_info`.
- The service boundary held. MCP runs as its own Aspire/DAPR resource with app-id `memories-mcp` and delegates through `MemoriesClient` over DAPR service invocation instead of reaching Redis, FalkorDB, or secret stores directly.
- The tool schemas became explicit LLM contracts. Parameters have descriptions, required fields are covered by tests, graph traversal stays on `traverse_relations`, and `search_memory` exposes only syntactic, semantic, and hybrid axes.
- Error handling improved during review. Tool methods now return protocol-level `CallToolResult` objects for success and error paths, and generic error mapping avoids stack traces and input echo.
- Health-check design improved during close-out. `MemoriesServerUpstreamHealthCheck` keeps rolling-window state while resolving scoped `MemoriesClient` instances per probe.
- Story 10.2 replaced the 10.1 client-side budget clamp with server-side response shaping. Search and traversal responses now expose omitted counts, estimated token totals, omitted reasons, axes used, degradation metadata, and traversal primary-path integrity.
- MCP ingress authentication landed with JWT bearer validation, endpoint authorization, SDK authorization filters, and per-tool tenant-claim checks before any DAPR call.
- The 10.1 unauthenticated-startup guard was removed once 10.2 made authentication mandatory, avoiding a stale safety mechanism after its purpose expired.
- The team captured architectural rationale in ADRs instead of leaving security choices implicit: auth-shape copy, token-budget placement, JWT selection, and MVP auth granularity.
- Validation evidence is concrete: `Hexalith.Memories.Mcp.Tests` passed after auth work, focused Server token-budget tests passed, integration project build passed, and the final solution build passed with zero warnings and zero errors in the recorded story evidence.

## Challenges

- MCP combined protocol design, transport wiring, tool schema generation, DAPR topology, contract evolution, token-budget behavior, and security hardening in a compact surface.
- ModelContextProtocol SDK behavior shaped implementation details. The team had to adapt to schema-generation enum casing, `MapMcp()` routing defaults, and the available authorization-filter surface.
- The 10.1 forward-reference guard was useful but came with lifecycle cost. It prevented unauthenticated shipping in the intermediate story, then had to be deleted deliberately in 10.2.
- Token-budget compliance remains heuristic, even after moving truncation to the server. The current estimator is practical, but non-ASCII content can be over-pruned until tokenizer-accurate accounting is justified.
- Tier-3 trace proof did not fully close. The prerequisite auth fixture exists, but MCP-to-Server parent/child span verification still needs an exporter path through the MCP process.
- MCP auth solved the LLM ingress boundary, not the broader Memories Server auth gap discovered in Epic 9. Server endpoint authorization remains a cross-cutting security story.
- AppHost token propagation still depends on process-level environment side effects from the DAPR hosting toolkit, which is acceptable as a known limitation but not ideal.
- Review discovered several "almost right" behaviors: hybrid `AxesUsed`, expired bearer minting, and credential-key audit guards all needed patching before close-out.

## Key Insights

1. MCP is a product surface, not just a protocol adapter. Tool names, descriptions, error text, omitted-result signals, and degradation fields are now user-facing contracts for LLM clients.
2. Additive service boundaries worked. The memory engine did not need rearchitecture; MCP fit beside Server in Aspire and used DAPR service invocation as designed.
3. Security must be layered by boundary. MCP bearer auth protects external LLM ingress; DAPR API tokens protect internal service calls; Server auth remains a separate unresolved boundary.
4. Budget-aware retrieval needs explanation fields, not just truncation. `omitted_count`, `omitted_reason`, `axes_used`, and `primary_path_intact` let agents caveat answers honestly.
5. Forward-reference guards are useful when a follow-up story closes a known risk, but they should be designed with explicit removal criteria.
6. Topology-sensitive claims need executable proof. Unit and WebApplicationFactory coverage are strong, but distributed traces across real DAPR hops need their own lane.

## Previous Retrospective Follow-Through

Epic 9 produced six follow-through commitments. Epic 10 applied them as follows:

- Triage Memories Server authN/authZ before broad exposure: Partially advanced. MCP ingress auth is complete, but Server-wide auth remains open as `Story-9.3-MemoriesServerAuthN`.
- Close or consciously accept the Story 9.3 handler integration suite: Not in Epic 10 scope. The handler suite remains a release-hardening concern.
- Update consistency operator documentation for Epic 9 note semantics: Not in Epic 10 scope.
- Decide whether handler observation fidelity is sufficient for first release: Not in Epic 10 scope.
- Keep NL retry and backpressure debt visible before larger event workloads: Preserved through deferred-work visibility, but not materially reduced in Epic 10.
- Preserve the EventStore package boundary: Applied by analogy. Epic 10 also preserved boundaries by keeping MCP isolated from Server internals and backend stores.

Amelia (Developer): "The strongest follow-through from Epic 9 was architectural discipline. The biggest open continuity item is still Server auth."

Winston (System Architect): "MCP auth is real, but it must not be mistaken for full platform auth."

Murat (Test Architect): "And trace-hop proof stayed visible instead of being quietly treated as done."

## Forward Preparation

The nominal next epic after Epic 10 was Epic 11, but Epic 11 is already complete and has its own retrospective. The active forward-looking target in sprint status is Epic 12: First Release & Operations Foundation.

Epic 12 depends on Epic 10 in these ways:

- The release package set includes `Hexalith.Memories.Mcp`; release validation must confirm MCP package metadata, README, dependencies, and version alignment.
- The first-release runbook should include the MCP auth configuration requirements and development bearer helper.
- Baseline failure sweeps should keep MCP tests and known deferred Tier-3 scenarios visible rather than filtering them silently.
- Operations hardening should preserve the distinction between MCP ingress auth and Server-wide auth.
- Any production-readiness checklist should include the open MCP trace-hop assertion and DAPR token propagation limitation.

Alice (Product Owner): "Epic 12 is not feature expansion. It is where we prove the package and operating model are ready to leave the repository."

Winston (System Architect): "That makes MCP release metadata, auth configuration, and trace claims part of the release contract."

## Readiness Assessment

Testing and Quality: Strong at contract, unit, focused Server, MCP, client, and integration-build levels. Remaining risk is concentrated in named Tier-3 follow-ups: MCP trace-hop proof and extended auth scenarios.

Deployment and Release State: Epic 10 capability is complete in the repository. External release remains governed by Epic 12.

Stakeholder Acceptance: Sprint status marks Epic 10 and both stories as `done`; no conflicting acceptance signal was found in reviewed artifacts.

Technical Health: Healthy enough to close retrospectively. Key residual debt is explicit: Server authN/authZ, MCP trace-hop proof, tokenizer-accurate budgets, auth drift detection, AOT compatibility, and DAPR token propagation side effects.

Unresolved Blockers: None blocking Epic 10 retrospective closure. Several follow-ups should stay visible before first release or before wider MCP exposure.

## Action Items

1. Keep MCP trace-hop proof on the release-hardening radar.
   Owner: Murat (Test Architect)
   Category: Quality
   Success criteria: `Story-10.x-McpTraceHopAspire` remains visible in release readiness notes until there is executable evidence for MCP-to-Server trace continuity or an explicit acceptance decision.

2. Preserve the boundary distinction between MCP auth and Server auth.
   Owner: Winston (System Architect)
   Category: Security architecture
   Success criteria: Epic 12 release notes or runbook state that MCP ingress auth is complete, while Server-wide authN/authZ remains a separate deferred story.

3. Include MCP package and auth configuration in first-release validation.
   Owner: Alice (Product Owner)
   Category: Release readiness
   Success criteria: Epic 12 release validation checks the MCP package metadata, README, dependency versions, JWT configuration documentation, and DAPR API token assumptions.

4. Track token-budget estimator limitations as an LLM quality risk.
   Owner: Amelia (Developer)
   Category: Technical debt
   Success criteria: `Story-10.x-McpTokenizerAccurateBudget` remains tied to non-ASCII onboarding or measured under-utilization triggers, and the current heuristic stays documented.

5. Keep MCP auth drift risk visible.
   Owner: Winston (System Architect)
   Category: Security maintenance
   Success criteria: ADR-10.2-001 remains the source of truth for allowed divergence from the EventStore auth pattern, and drift detection is revisited if an auth incident or review finding appears.

6. Carry MCP tests into the baseline failure sweep without silent filtering.
   Owner: Murat (Test Architect)
   Category: Quality operations
   Success criteria: Epic 12 baseline sweep accounts for MCP unit, contract, endpoint, and integration-build coverage explicitly, with any accepted failures linked to deferred-work entries.

## Significant Discovery Check

No Epic 10 discovery invalidates Epic 12. Epic 12 remains the correct next operational focus.

Significant discoveries that affect release hardening:

- MCP ingress is authenticated, but Memories Server endpoint auth remains open outside the MCP boundary.
- Trace propagation across the real MCP-to-Server DAPR hop still needs executable topology evidence.
- Token-budget behavior is structurally correct but estimator-based.
- Authentication was copied by shape from EventStore rather than shared by reference, which keeps product boundaries clean but creates drift risk.
- The MCP SDK still has reflection-heavy schema generation, so AOT publishing remains a future compatibility concern.

Amelia (Developer): "Epic update required for Epic 12: no."

Winston (System Architect): "Release-readiness notes required: yes."

## Commitments

- Treat MCP tool schemas, tool names, descriptions, and error shapes as public contracts.
- Keep MCP isolated from backend stores and Server internals.
- Do not equate MCP bearer authentication with full Server authorization.
- Keep token-budget caveat fields visible to LLM clients.
- Keep DAPR topology claims backed by executable evidence or explicit deferrals.
- Make release documentation state the MCP operational assumptions plainly.

## Closure

Amelia (Developer): "Epic 10 is complete from a story perspective and ready to close retrospectively."

Alice (Product Owner): "The LLM agent interface now exists as a real, bounded product surface."

Winston (System Architect): "The service boundary held. That matters as much as the tools themselves."

Murat (Test Architect): "Residual risk is named and scoped. The next discipline is keeping it visible through release hardening."

Paige (Technical Writer): "The docs and ADRs give future contributors enough context to avoid re-litigating the core decisions."

Jerome (Project Lead): "Epic 10 retrospective requested and recorded."

