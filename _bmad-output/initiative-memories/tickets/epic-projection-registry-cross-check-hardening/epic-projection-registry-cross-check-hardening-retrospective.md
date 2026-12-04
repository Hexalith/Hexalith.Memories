---
type: "retrospective"
epic: "epic-projection-registry-cross-check-hardening"
title: "Projection Registry Cross-Check Hardening retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-16-retro-2026-05-20.md"]
---

# Projection Registry Cross-Check Hardening retrospective

## epic-16-retro-2026-05-20

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-16-retro-2026-05-20.md`

# Epic 16 Retrospective: Projection Registry Cross-Check Hardening

Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Recorded: 2026-05-20
Status: Complete
Source evidence: `sprint-status.yaml`, Story 16.1, Epic 15 retrospective, `epics.md`, `deferred-work.md`, architecture and PRD excerpts for EventStore integration, tenant isolation, HXL002 contracts, and CLI/operator diagnostics.

## Epic Review

Epic 16 converted the carried-forward `Story-9.3-ProjectionRegistryCrossCheck` risk into a repository-owned projection binding contract, authoritative-only mismatch diagnostics, focused server/CLI/EventStore tests, and operator documentation. The epic stayed narrow: it strengthened handler mismatch detection without mutating the EventStore submodule, adding write-side handler management, or claiming projection liveness.

Completed stories:

- 16.1 Projection Registry Cross-Check Design

Amelia (Developer): "Epic 16 is complete from a story perspective: the single planned story is marked done, and the deferred projection-registry gap is now resolved with code, tests, and documentation."

John (Product Manager): "The product result is operational trust. Operators can now distinguish a configured route from a runtime-bound projection path instead of assuming routing config proves consumption."

Winston (System Architect): "The architecture result is a clean boundary. Memories owns the projection binding contract, EventStore remains a reference source, and absent registry data stays quiet by default."

Murat (Test Architect): "The quality result is strong. The test matrix covers authoritative, non-authoritative, unavailable, cross-tenant, normalization, contract, CLI, and regression cases. The remaining items are targeted matcher and assertion-depth follow-ups."

Paige (Technical Writer): "The documentation result is useful: operator guidance now names configured-and-bound, configured-but-unbound, registry-absent, and tenant-mismatched states."

## Delivery Summary

- Stories completed: 1 of 1
- Retrospective status before this document: `optional`
- Retrospective status after this document: `done`
- Primary outcome: handler mismatch detection now checks projection binding coverage when an authoritative tenant-scoped registry is present
- Contract outcome: additive `ProjectionBindingMissing` behavior preserves existing HXL002 JSON shape and CLI severity filtering
- Safety outcome: registry absence, non-authoritative registry data, provider failure, and partial discovery avoid false configured-but-unbound warnings
- Tenant outcome: binding lookup and diagnostics remain scoped to the selected tenant boundary and avoid exposing unrelated tenant inventories
- Documentation outcome: `docs/dev/eventstore-integration.md` and `docs/dev/telemetry.md` explain the new diagnostic and its limits
- Deferred-work outcome: `Story-9.3-ProjectionRegistryCrossCheck` is resolved; eight small code-review follow-ups remain recorded as `16.1-CR1` through `16.1-CR8`
- Tracking outcome: `sprint-status.yaml` had Story 16.1 done while `epic-16` still read `in-progress`; this retrospective closes that status mismatch

## What Went Well

1. The epic solved the original operational blind spot.

   Story 9.3 could report handler state from `SourceToTenantMap`, but that did not prove a projection consumer was actually bound. Story 16.1 added the missing route-to-projection-binding check while preserving existing stale, unhandled, and version-mismatch diagnostics.

2. Runtime authority was treated carefully.

   The new provider contract distinguishes `Unknown`, `NonAuthoritative`, `Authoritative`, and `Unavailable` postures. That kept deployments without registry data from receiving noisy warnings.

3. Tenant isolation remained central.

   The matcher and provider path operate within the selected tenant/application boundary. Cross-tenant binding evidence is not exposed as a broad inventory, and the story explicitly treated tenant scope as a trust boundary.

4. Contract changes stayed additive.

   The new mismatch category was added without required top-level JSON fields, without breaking existing property names, and without changing CLI severity filtering semantics.

5. Review pressure improved the implementation before closure.

   The code review resolved provider-failure logging, null snapshot binding handling, tenant mismatch logging, cancellation behavior, dot-vs-slash normalization, CLI output assertions, deterministic ordering, and default-provider tests.

## Challenges

1. Matching semantics needed more design than the original gap suggested.

   Route prefixes, aggregate tokens, event names, wildcard behavior, event-version suffixes, dot/slash differences, duplicate bindings, and deterministic ordering all had to be centralized. This was necessary but easy to underestimate.

2. EventStore discovery reuse was not automatic.

   `DiscoveryResult.Projections` existed as a useful concept, but the story could not safely treat it as runtime-bound projection authority without a narrow adapter and proof. The final design kept the contract repository-owned.

3. The diagnostic boundary required restraint.

   A matching projection binding proves declared binding coverage only. It does not prove liveness, lag, replay progress, subscription health, or successful consumption. The story had to prevent that overclaim in code, tests, and docs.

4. Review found several small normalization edges.

   `16.1-CR1` through `16.1-CR8` record whitespace-only patterns, trailing separators, backslash event names, Unicode casing, cosmetic empty event keys, structured tenant-leakage assertion depth, multi-slash test depth, and wildcard suffix test depth.

5. Sprint status needed manual cleanup.

   The story was done, but the epic row still read `in-progress`. This is a small tracking issue, not a delivery issue, and it is corrected as part of retro close-out.

## Previous Retrospective Follow-Through

Epic 15 asked the team to choose the next work deliberately, convert selected Story 15.5 proposals into bounded scope, keep deferred work structured, and avoid casual submodule or planning drift. Epic 16 mostly followed that guidance.

| Epic 15 commitment | Epic 16 outcome | Status |
|---|---|---|
| Decide whether to convert Story 15.5 proposals into backlog | Projection Registry Cross-Check Design was selected as Epic 16 | Completed |
| Keep future submodule pointer bumps in dedicated commits | Story 16.1 referenced EventStore discovery concepts but did not mutate submodule files | Completed |
| Keep deferred-work entries structured | `Story-9.3-ProjectionRegistryCrossCheck` was resolved with structured evidence; `16.1-CR1` through `16.1-CR8` were recorded for remaining review follow-ups | Completed |
| Treat Scope-Override blocks as exception evidence | Story 16.1 kept scope focused on projection binding detection, contracts, docs, and tests | Completed |
| Review accepted risks before relevant planning decisions | The projection-registry carry-forward was promoted and closed; unrelated accepted risks remained out of scope | Completed |

Amelia (Developer): "Epic 16 did exactly what Epic 15 asked for: pick one proposal, keep it bounded, and close it with evidence."

Winston (System Architect): "The important part is that we did not turn projection binding diagnostics into a broader EventStore redesign."

Murat (Test Architect): "And the deferred residue is specific enough to test later instead of becoming fog."

## Significant Discoveries

1. A routing declaration is not a runtime binding.

   `SourceToTenantMap` remains useful, but it cannot prove tenant application projection code is bound. The new diagnostic closes that semantic gap only when registry authority is explicit.

2. Unknown posture is a feature, not a weakness.

   Defaulting to quiet `Unknown` or `Unavailable` behavior prevents the detector from generating false confidence or false warnings in deployments that have not opted into authoritative registry evidence.

3. Tenant scope must shape diagnostics, not just data queries.

   Warning payloads, logs, snapshots, and CLI output all need tenant-aware sanitization discipline. The story reinforced that tenant isolation includes observability and operator-facing evidence.

4. Operator diagnostics need liveness boundaries.

   The feature can say "declared binding coverage exists" or "configured route lacks an authoritative binding." It must not imply projection health until a separate health/lag signal exists.

5. Normalization should remain centralized.

   The matcher became a project asset. Future work should extend that matcher rather than duplicating route/event comparison rules across docs, tests, CLI, or detector logic.

## Next Epic Preview

Epic 17 is defined as Future Web UX Composition & Accessibility and is explicitly marked as future web UI work, outside MVP readiness unless pulled forward by an approved sprint change. Its stories are currently `ready-for-dev` and focus on evidence cockpit/trust components, recovery grammar, contract-aware interaction patterns, role-specific inspection lenses, and responsive/accessibility validation.

Alice (Product Owner): "Epic 17 is not a natural continuation of Epic 16 unless we intentionally move from operational readiness into web UX composition."

Sally (UX Designer): "If Epic 17 starts next, the key dependency is not projection binding code itself. It is the evidence grammar: the web UI must present trust, scope, recovery, and diagnostic states without oversimplifying them."

Winston (System Architect): "The safer planning posture is to treat Epic 17 as a deliberate track switch. It needs FrontComposer and Fluent UI readiness, not just backend confidence."

## Change Detection For Epic 17

No Epic 16 discovery invalidates the Epic 17 direction. It does, however, sharpen how future web surfaces should display diagnostic evidence:

- Projection binding diagnostics should be shown as binding-coverage evidence, not projection-health evidence.
- Unknown, non-authoritative, unavailable, tenant-mismatched, and configured-but-unbound states need distinct UI language.
- Evidence surfaces must avoid leaking cross-tenant implementation details or raw operational secrets.
- Contract-aware UI controls should preserve HXL002 category, severity, subject, context, and suggestion fields without inventing unsupported certainty.

Amelia (Developer): "Epic update required for Epic 17: no. Planning caution required: yes. The next epic is a UX track, so the handoff should carry the diagnostic-state grammar forward."

## Readiness Assessment

Testing and quality: Accepted for retrospective closure. Story 16.1 records focused server, CLI, EventStore, deferred-work parser, `git diff --check`, and non-container solution validation. Full solution validation was blocked by local Docker runtime health for integration and benchmark fixtures, which is an environment limitation already captured in the story.

Deployment and release state: No separate production deployment evidence was found. Treat Epic 16 as implementation and readiness closure unless release evidence is recorded elsewhere.

Stakeholder acceptance: Jerome requested the retrospective and did not provide objections. No conflicting stakeholder signal was found in the artifacts.

Technical health: Improved. The detector now has a clearer runtime-binding model, default-safe registry posture, stronger contract/CLI coverage, and better operator docs. Remaining debt is narrow matcher/test-depth follow-up, not a blocker.

Unresolved blockers: None blocking retrospective closure. The active residuals are review follow-ups `16.1-CR1` through `16.1-CR8` and the broader planning decision about whether Epic 17 should start next.

Dana (QA Engineer): "From a quality perspective, this closes. The focused evidence is strong, and the Docker-dependent limitation is outside this epic's core proof."

Winston (System Architect): "From an architecture perspective, the story stayed inside the right ownership boundary. That matters."

## Action Items

| Action | Owner | Success criteria |
|---|---|---|
| Carry `16.1-CR1` through `16.1-CR8` as explicit deferred follow-ups | Amelia and Murat | The entries remain structured in `deferred-work.md` and are reconsidered when matcher semantics or projection diagnostics are touched |
| Keep projection diagnostics distinct from projection liveness | Amelia and Winston | Future docs, CLI, web UI, and contract changes do not claim health, lag, replay, or consumption unless a separate signal is implemented and tested |
| Preserve authoritative-only warning semantics | Amelia | `ProjectionBindingMissing` remains gated by authoritative tenant-scoped registry evidence |
| Use `ProjectionBindingMatcher` as the single comparison path | Amelia | Future route/event/projection matching changes extend the central matcher and add focused tests |
| Decide whether Epic 17 is the next active track | Jerome, John, Sally, Winston | Sprint status and planning notes clearly say whether Future Web UX Composition & Accessibility is intentionally active or deferred |
| Keep sprint-status epic rows aligned with story completion | Amelia | When all stories in an epic are done and retro is complete, the epic row reflects `done` |

## Preparation For The Next Work

Recommended preparation before starting Epic 17:

- Confirm Epic 17 is intentionally sprint-selected, since it is marked future web UI work and outside MVP readiness by default.
- Re-read the UX design specification and FrontComposer/Fluent UI project context before creating web implementation stories.
- Treat Epic 16's diagnostic states as input to evidence-state grammar: configured-and-bound, configured-but-unbound, registry absent/unknown, non-authoritative, unavailable, tenant-mismatched, and liveness-not-proven.
- Decide whether any of `16.1-CR1` through `16.1-CR8` should be swept before web UX work consumes projection diagnostics.
- Verify the local Docker/Aspire environment only if next work depends on container-backed integration or benchmark fixtures.

John (Product Manager): "The next decision is not technical by default. It is whether to start a future web UX track now."

Sally (UX Designer): "If we do, the web surface should inherit the honesty of Epic 16: show what the system knows, what it does not know, and what the operator can do next."

Murat (Test Architect): "And if the UI renders these states, it needs accessibility and contract tests from the first story."

## Team Agreements

- Runtime binding evidence must remain explicit and tenant-scoped.
- Unknown or unavailable registry posture must not produce noisy projection-binding warnings.
- Projection binding coverage is not projection liveness.
- HXL002 changes must remain additive unless a breaking version is deliberately introduced.
- Matcher behavior belongs in one centralized implementation with focused tests.
- Deferred review findings should stay structured and tied to reopen triggers.
- Future web UX planning should intentionally carry diagnostic-state grammar forward.

## Closure

Amelia (Developer): "Epic 16 is reviewed and closed from a retrospective perspective. The projection-registry gap is resolved, the remaining follow-ups are named, and sprint status is updated."

John (Product Manager): "The operator story is stronger: fewer silent false assumptions."

Winston (System Architect): "The boundary is cleaner than when we started."

Murat (Test Architect): "The risk profile is visible and testable."

Paige (Technical Writer): "The artifacts now tell the next agent exactly what changed and what not to overclaim."

Jerome (Project Lead): "No comment."

