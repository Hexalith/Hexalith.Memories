---
type: "retrospective"
epic: "epic-eventstore-integration-and-zero-code-memory"
title: "EventStore Integration & Zero-Code Memory retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-9-retro-2026-04-30.md"]
---

# EventStore Integration & Zero-Code Memory retrospective

## epic-9-retro-2026-04-30

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-9-retro-2026-04-30.md`

# Epic 9 Retrospective: EventStore Integration & Zero-Code Memory

Project: Hexalith.Memories  
Facilitator: Amelia (Developer)  
Project Lead: Jerome  
Status: Complete  
Source evidence: `sprint-status.yaml`, Epic 9 story files, `epics.md`, `architecture.md`, `prd.md`, Epic 8 retrospective, `deferred-work.md`

## Epic Review

Epic 9 delivered the EventStore integration layer for Hexalith.Memories. The completed stories were:

- 9.1 Event Auto-Discovery and DAPR Pub/Sub Subscription
- 9.2 Dual Embedding and Causal Chain Indexing
- 9.3 Handler Registration and Mismatch Detection

All three stories are marked `done` in sprint status. The epic itself is also marked `done`; this retrospective closes the remaining `epic-9-retrospective` entry.

## Facilitation Snapshot

Amelia (Developer): "Jerome selected Epic 9 directly, so we are reviewing EventStore Integration and Zero-Code Memory without re-running epic discovery."

Alice (Product Owner): "Epic 9 is where the product promise became concrete: event streams can become searchable, explainable memory without application teams writing mapping code."

Winston (System Architect): "The architectural center held: DAPR pub/sub, workflows, Conversation API, Redis-backed indexes, FalkorDB graph edges, and CLI diagnostics were added without replacing the core memory engine."

Murat (Test Architect): "The quality story is mixed in a useful way. Unit and focused regression evidence is strong; several integration and topology proofs are named deferrals rather than hidden assumptions."

Paige (Technical Writer): "The EventStore guide became a real operator document. It covers subscription setup, CloudEvents contracts, routing, idempotency, retry behavior, handler diagnostics, and known limits."

## What Went Well

- Story 9.1 established the zero-code ingestion path through a publishable `Hexalith.Memories.EventStore` package, canonical DAPR subscription discovery, CloudEvents parsing, tenant/case routing, preflight deduplication, and Server-owned adapters.
- The package boundary was kept clean. EventStore integration owns the public adapter contracts while the Server supplies workflow scheduling, tenant status, case creation, telemetry, and Redis-backed dedup implementations.
- CloudEvents metadata became first-class memory metadata. `id`, `source`, `type`, `subject`, `time`, and derived aggregate type now survive ingestion and are available for filtering and diagnostics.
- Story 9.1 closed real end-to-end mismatches discovered during validation: event workflow IDs no longer leak into persisted memory IDs, inline event payloads are accepted correctly, and DAPR subscription discovery follows the canonical `MapSubscribeHandler()` route.
- Story 9.2 delivered the hard part of the EventStore promise: raw-payload embeddings, natural-language event descriptions, NL vector indexing, degraded retry behavior, causal edge correction, and explicit stub/gap-marker semantics.
- The team treated DAPR Workflow replay safety as a serious compatibility issue. Startup gating, SDK-surface probes, and follow-up guard tests were added instead of assuming replay behavior would remain stable.
- Story 9.2 improved consistency semantics by separating action-required discrepancies from informational notes. That makes the consistency surface more accurate as natural-language indexing introduces eventual-completion states.
- Story 9.3 completed FR62 with handler snapshots, mismatch categories, REST client methods, CLI commands, metrics, and observation-store plumbing.
- Handler mismatch detection was scoped pragmatically. The story surfaced `UnhandledEventType`, `StaleHandler`, and `VersionMismatch` without adding hot-path behavior or pretending to solve projection-registry ownership.
- Review close-outs were substantive. Several rounds found real issues in Redis observation cap enforcement, startup logging, formatter wiring, workflow-name reflection, note/discrepancy counts, and atomic observation writes.

## Challenges

- Epic 9 touched many load-bearing surfaces at once: DAPR pub/sub, DAPR Workflow, DAPR Conversation, Redis Vector, RediSearch, FalkorDB, source-generated JSON contracts, Server composition, REST client, CLI, docs, telemetry, and consistency verification.
- Zero-code integration is not only an ingestion feature. It forces decisions about idempotency, tenant routing, case creation, event naming conventions, subscription discovery, replay, dead-letter behavior, and operator diagnostics.
- DAPR and SDK surface gaps shaped the implementation. The team had to work around missing Conversation logprobs, limited Workflow metadata, alpha Conversation API warnings, and testability limits around workflow state.
- Natural-language embedding adds an eventually-complete axis. The system remains functional when LLM work is unavailable, but retry backpressure, dead-letter operator surfaces, and deeper integration proof remain follow-up work.
- Handler observation fidelity is intentionally incomplete. The current observation model records tenant, aggregate type, and event type, but not source-prefix fidelity or true rolling-window counts.
- Memories Server authN/authZ was discovered as a cross-cutting gap during Story 9.3. The story correctly descoped endpoint-specific auth because the server lacks a coherent auth posture today.
- Tier-2 and Tier-3 coverage is uneven. Unit and focused regressions are strong, but several topology-sensitive tests for dual embedding, handler endpoints, observation write behavior, and replay safety remain deferred.
- Review effort surfaced a pattern: later review rounds were useful, but some findings corrected over-build from earlier rounds. Future complex stories should deliberately stop when new findings become mostly corrective churn.

## Key Insights

1. The zero-code promise is an operations contract, not just a developer-experience claim.
2. Event ingestion must stay idempotent at every boundary because DAPR delivery is at-least-once and ordering is not guaranteed.
3. Dual embedding needs a degraded path by design. LLM unavailability must reduce semantic richness, not drop events.
4. Causal graph semantics need conservative modeling. Correlation roots, self-edge guards, and gap markers are compatibility-sensitive behavior.
5. Diagnostic surfaces become public APIs as soon as operators depend on them. Handler CLI output, mismatch categories, metrics, and observation fields need versioning discipline.
6. Deferrals are acceptable when they are explicit, named, and tied to re-open triggers; Epic 9 has many of these, and they need active triage before release hardening.

## Previous Retrospective Follow-Through

Epic 8 produced six follow-through commitments. Epic 9 applied them as follows:

- Triage export hardening gaps before expanding export/import scope: Not touched by Epic 9. The commitment remains active for future portability work.
- Update consistency operator guidance for note/discrepancy separation: Partially advanced by Story 9.2 implementation, but not fully closed. Epic 9 added the `Notes` split and related telemetry, which makes the documentation update more urgent.
- Preserve telemetry instrumentation inventory parity: Applied in several places. Story 9.3 added handler metrics and extended metric tag-key policy coverage.
- Keep prerelease Redis OTEL package risk visible: Not directly touched by Epic 9. The existing deferred-work review trigger remains active.
- Treat health endpoint semantics as an operations contract: Preserved. Epic 9 did not weaken readiness/liveness semantics.
- Carry deployed-topology trace proof into DAPR surfaces: Partially advanced. EventStore integration added focused pub/sub and workflow validation, while broader DAPR service-invocation trace assertions remain deferred in later MCP work.

Amelia (Developer): "The Epic 8 commitments did influence Epic 9, especially around telemetry and consistency. The export and Redis OTEL items are still open because Epic 9 had a different scope."

Murat (Test Architect): "The main continuity miss is consistency documentation. The code became more precise, but the operator runbook still needs to catch up."

## Next Epic Preview

The nominal next epic after Epic 9 is Epic 10: MCP Server and LLM Agent Interface. At the current sprint-status state, Epic 10 is already marked `done`, so this is a continuity assessment rather than a kickoff plan.

Epic 10 depended on Epic 9 indirectly:

- The MCP server relies on the same DAPR-native architecture principle that Epic 9 exercised through pub/sub and workflows.
- Token-budget and degraded-response behavior in Epic 10 became more important because Epic 9 added another eventually-complete search axis through natural-language event embeddings.
- MCP trace-hop work inherited the same deployed-topology evidence concern that Epic 9 raised for event ingestion and handler diagnostics.
- Epic 9's discovery that Memories Server lacks coherent authN/authZ remained relevant. Epic 10 added MCP ingress auth, but the Server-wide authorization gap is still tracked separately.

Alice (Product Owner): "Epic 9 made the system more valuable to event-sourced teams. Epic 10 made that value accessible to LLM agents."

Winston (System Architect): "The architectural warning is clear: MCP auth is not a substitute for Server auth. Those are different boundaries."

## Readiness Assessment

Testing and Quality: Strong at unit and focused-regression level. Story records show EventStore package tests, Server tests, CLI tests, contract tests, focused integration validation, and repeated review close-outs. Residual risk is concentrated in named deferred Tier-2 and Tier-3 suites.

Deployment and Release State: Epic 9 capability is complete in the repository. First real package release and maintainer-side release settings are governed by the post-MVP operations track.

Stakeholder Acceptance: Sprint status marks Epic 9 and all three stories as `done`; no conflicting stakeholder feedback was found in reviewed artifacts.

Technical Health: Healthy enough to close retrospectively, with explicit residual debt around Server auth, handler observation fidelity, NL retry/backpressure, workflow replay-safety hardening, and topology-sensitive tests.

Unresolved Blockers: None blocking Epic 9 retrospective closure. Several follow-up items should be prioritized before external production exposure of the EventStore and handler surfaces.

## Action Items

1. Triage Memories Server authN/authZ before exposing handler or tenant operations outside trusted infrastructure.
   Owner: Winston (System Architect)
   Category: Security architecture
   Success criteria: A cross-cutting story defines Server authN/authZ consistently across endpoints, including explicit anonymous exceptions for health and DAPR internals.

2. Close or consciously accept the Story 9.3 Tier-2 handler integration suite.
   Owner: Murat (Test Architect)
   Category: Quality
   Success criteria: Handler list, mismatch, observation kill-switch, bounded observation write, routing, and CLI formatting behavior are either covered in the integration lane or explicitly accepted with release-facing rationale.

3. Update consistency operator documentation for Epic 9 note semantics.
   Owner: Paige (Technical Writer)
   Category: Documentation
   Success criteria: `docs/dev/consistency.md` explains `Discrepancies` versus `Notes`, natural-language embedding note states, note truncation, overloaded workflow-gate reasons, and the operator triage path.

4. Decide whether handler observation fidelity is sufficient for first release.
   Owner: Alice (Product Owner)
   Category: Product/operations
   Success criteria: Source-prefix fidelity and rolling-count accuracy are either promoted into release-hardening scope or documented as known limitations in the EventStore integration guide.

5. Keep NL retry and backpressure debt visible before larger event workloads.
   Owner: Amelia (Developer)
   Category: Technical debt
   Success criteria: Deferred items for retry backpressure, dead-letter CLI surface, rate-limiter sizing, orphaned retry workflows, and NL integration tests are reviewed before positioning EventStore ingestion for higher-volume usage.

6. Preserve the EventStore package boundary.
   Owner: Winston (System Architect)
   Category: Architecture
   Success criteria: Future EventStore work keeps Server-specific workflow, tenant, case, and telemetry implementation details behind adapter interfaces instead of adding reverse project dependencies.

## Significant Discovery Check

No Epic 9 discovery invalidates the direction of Epic 10, which is already complete.

Significant discoveries that affect release hardening:

- Memories Server has no coherent authN/authZ posture. Endpoint-specific auth would be inconsistent until the Server boundary is addressed as a whole.
- Handler observation fidelity is good enough for diagnostics, but not yet precise enough for per-source-prefix operational guarantees.
- Natural-language event embedding is intentionally degraded-tolerant, but operator controls around retry backpressure and dead-letter visibility remain incomplete.
- DAPR Workflow replay safety depends on SDK internals more than ideal. The current implementation has probes and deferrals, but future SDK upgrades need careful review.

Amelia (Developer): "Epic update required for Epic 10: no."

Winston (System Architect): "Release-hardening required before broad exposure: yes."

## Commitments

- Treat EventStore ingestion, handler diagnostics, and consistency-note behavior as public operational contracts.
- Keep EventStore integration package boundaries clean and adapter-based.
- Do not expose Server operational endpoints broadly until authN/authZ is addressed coherently.
- Keep DAPR topology claims backed by executable evidence or explicit deferrals.
- Keep natural-language embedding failures degraded, observable, and recoverable.
- Make known limitations visible in docs instead of burying them in story notes.

## Closure

Amelia (Developer): "Epic 9 is complete from a story perspective and ready to close retrospectively."

Alice (Product Owner): "The zero-code event-memory promise is now real enough to inspect, use, and debug."

Winston (System Architect): "The architecture absorbed EventStore integration without a rewrite. The next work is hardening the boundaries."

Murat (Test Architect): "Residual risk is named. The integration-test backlog should not be allowed to become invisible."

Paige (Technical Writer): "The docs need to keep matching the operational truth, especially around degraded NL indexing and handler diagnostics."

Jerome (Project Lead): "Epic 9 retrospective requested and recorded."

