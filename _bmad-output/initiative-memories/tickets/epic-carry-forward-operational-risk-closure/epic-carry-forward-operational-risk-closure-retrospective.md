---
type: "retrospective"
epic: "epic-carry-forward-operational-risk-closure"
title: "Carry-Forward Operational Risk Closure retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-15-retro-2026-05-19.md"]
---

# Carry-Forward Operational Risk Closure retrospective

## epic-15-retro-2026-05-19

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-15-retro-2026-05-19.md`

# Epic 15 Retrospective: Carry-Forward Operational Risk Closure

Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Recorded: 2026-05-19
Status: Complete
Source evidence: `sprint-status.yaml`, Epic 15 story records 15.1 through 15.6, Epic 14 retrospective, `epics.md`, `deferred-work.md`, and the operation/release/scaffolding documentation touched by the epic.

## Epic Review

Epic 15 converted the highest-value carry-forward operational risks from Epic 14 into implemented guardrails, accepted decisions, or refreshed planning signals. The epic strengthened release preflight behavior, provider/model/dimension validation, live migration coordination, token endpoint transport policy, deferred-register triage, and AppHost/ServiceDefaults scaffolding.

Completed stories:

- 15.1 Release Edge-Case Preflight Hardening
- 15.2 Provider Model Dimension Registry
- 15.3 Live Migration Coordination Policy
- 15.4 Token Endpoint Transport Policy
- 15.5 Deferred Register Triage Sweep
- 15.6 Scaffolding Hardening Sweep

Amelia (Developer): "Epic 15 is complete from a story perspective: all six planned stories are marked done, and this retrospective records the closure evidence."

John (Product Manager): "The product result is operational confidence. This epic did not chase new surface area; it made risky release, migration, provider, security, and boot paths explicit."

Winston (System Architect): "The architecture result is stronger gates. Provider validation, migration markers, token endpoint transport, and readiness checks now fail earlier and with clearer ownership."

Murat (Test Architect): "The quality result is strong, with one process caveat: the validation evidence is substantial, but several stories needed scope overrides after bundled submodule or planning-artifact changes."

Paige (Technical Writer): "The documentation result is a cleaner planning trail. The deferred register now distinguishes resolved work, accepted risk, and follow-up proposals."

## Delivery Summary

- Stories completed: 6 of 6
- Retrospective status before this document: `optional`
- Retrospective status after this document: `done`
- Primary outcome: carry-forward operational risk moved into concrete controls, explicit acceptance, or bounded future proposals
- Release outcome: stale-tag preflight and package-lock proof are stronger; the remaining skip-CI edge is accepted with rationale
- Provider outcome: provider/model/dimension validation now uses a closed registry with fast failure for invalid combinations
- Migration outcome: active migration markers protect semantic write boundaries from stale-provider vector writes after cutover
- Security outcome: production OIDC token endpoints require HTTPS; only literal loopback HTTP remains accepted for local development and fake-server cases
- Governance outcome: deferred-register triage produced three bounded follow-up proposals without silently importing historical noise into backlog
- Scaffolding outcome: AppHost component generation, submodule checks, `/ready`, production DAPR templates, Markdown extraction, and FalkorDB compatibility are hardened

## What Went Well

1. Carry-forward risks became executable controls.

   Story 15.1 added release preflight behavior. Story 15.2 centralized provider/model/dimension rules. Story 15.3 added durable migration marker enforcement. Story 15.4 enforced token endpoint transport policy. These are not just notes; they are code, tests, and operator guidance.

2. Reviews found real issues and the team followed through.

   The story records show adversarial review patches across release tooling, registry behavior, migration marker consistency, transport sanitization, and AppHost boot orchestration. Most critical findings were patched before story closure.

3. Deferred-work semantics improved.

   Story 15.5 separated resolved entries, accepted risks, and carried-forward candidates. It proposed three bounded follow-up stories instead of turning the entire historical register into backlog.

4. Runtime validation became more credible.

   Story 15.6 did real AppHost and `/ready` validation, including Docker/Aspire resource checks and Redis failure behavior. This improved confidence in local orchestration rather than relying only on source-text checks.

5. Operator guidance kept pace with hardening.

   `docs/operations/embedding-providers.md`, release runbook guidance, DAPR component template comments, and story artifacts now explain the operational contracts created by the epic.

## Challenges

1. Scope discipline repeatedly needed repair.

   Stories 15.2, 15.3, 15.4, and 15.5 record submodule pointer bumps or planning-artifact changes as accepted scope deviations. Story 15.6 records additional file-scope overrides. The repo improved, but the implementation history became harder to review cleanly.

2. Some accepted risks remain intentional.

   Examples include `12.1-RV3` skip-CI semantics, `13.1-RV10` and `13.3-RV8` casing/persistence semantics, and `13.6-RV3` migration result-surface shape. These are documented decisions, not forgotten work.

3. Hardening work exposed old foundational assumptions.

   Story 15.6 had to reach back into Story 1.1 scaffolding behavior, dynamic ports, DAPR component generation, submodule detection, and health checks. The lesson is that foundational review findings can stay relevant long after the original story is marked done.

4. Follow-up risk volume remains non-zero.

   Epic 15 closed high-value risks, but new review carry-forwards were recorded, especially around release preflight edge cases, migration marker operator safety, deferred schema cleanliness, and AppHost lifecycle hardening.

5. No Epic 16 plan exists yet.

   `epics.md` does not define Epic 16. The next step needs a directional planning decision rather than automatic continuation.

## Previous Retrospective Follow-Through

Epic 14 asked the team to keep remaining carry-forward items explicit and to avoid hiding registry or migration coordination inside unrelated feature stories. Epic 15 mostly followed that guidance.

| Epic 14 commitment | Epic 15 outcome | Status |
|---|---|---|
| Reassess stale-tag preflight before the next release-pipeline hardening pass | Story 15.1 implemented release preflight and resolved `S11-FC` | Completed |
| Define provider/model/dimension registry before another provider expansion | Story 15.2 introduced the closed registry and resolved `13.1-RV6` / `13.1-RV11` | Completed |
| Decide production migration coordination policy before live tenant migration with active ingestion | Story 15.3 implemented durable tenant-scoped migration marker enforcement | Completed |
| Resolve production token endpoint transport policy | Story 15.4 rejects non-loopback HTTP OIDC token endpoints and documents HTTPS expectations | Completed |
| Keep deferred-register active entries structured | Story 15.5 added a bounded triage rollup and proposed three follow-up stories | Completed |
| Preserve concise sprint-status updates | Sprint status stayed concise, but epic-level status needed this retrospective close-out | Mostly completed |

Amelia (Developer): "Epic 15 did apply the lessons from Epic 14. The place we still need discipline is separating operational story changes from unrelated submodule pointer movement."

Murat (Test Architect): "The good news is that the review trail caught those deviations instead of letting them disappear."

## Significant Discoveries

1. Operational hardening is product work.

   Release preflight, provider validation, migration coordination, token transport policy, and readiness checks directly affect whether operators can trust the system.

2. Scope overrides are useful, but should be rare.

   Scope-Override blocks preserved honesty, but the recurrence shows a process smell. Future stories should isolate submodule pointer bumps and unrelated planning edits into dedicated commits.

3. Write-boundary protection matters more than early checks alone.

   Story 15.3 showed that generation-time checks are insufficient for stale workflows. The final semantic write boundary must enforce the migration marker target.

4. Local-development exceptions must be literal and test-pinned.

   Story 15.4 kept loopback HTTP usable for local and fake-server cases while rejecting production-risky non-loopback HTTP endpoints.

5. The next epic should be chosen, not inferred.

   Story 15.5 proposes three follow-up stories, but `epics.md` has no Epic 16. The next planning step should decide whether to continue operational hardening, convert the proposals into backlog, or pivot to a Phase 2 feature track.

## Readiness Assessment

Testing and quality: Accepted for retrospective closure. The story records include focused test runs, full server test evidence for several stories, build evidence, AppHost runtime validation, `/ready` behavior validation, and code-review patch closure. The project lead provided no additional concerns.

Deployment and release state: No separate production release confirmation was provided during the retrospective. Treat Epic 15 as implementation and readiness closure unless release evidence is recorded elsewhere.

Stakeholder acceptance: Jerome provided no additional comments or objections. No conflicting stakeholder acceptance signal was found in the artifacts.

Technical health: Improved overall. The main technical/process concern is repeated scope override usage and bundled submodule pointer movement, which should be corrected in future story execution habits.

Unresolved blockers: None blocking retrospective closure. The meaningful next-planning candidates are the Story 15.5 proposals plus the carried-forward review items already recorded in `deferred-work.md`.

Dana (QA Engineer): "From a quality perspective, this closes. I want future stories to avoid bundling unrelated submodule movement, but I do not see a blocker to retro closure."

Winston (System Architect): "From an architecture perspective, the project should not invent Epic 16 casually. Pick a direction, then convert the selected deferred items into story scope."

## Action Items

| Action | Owner | Success criteria |
|---|---|---|
| Keep future submodule pointer bumps in dedicated commits | Amelia and maintainers | Feature/story commits no longer require Scope-Override blocks for unrelated submodule movement |
| Decide whether to convert Story 15.5 proposals into backlog | Jerome, John, Winston | Strict Release Baseline Replay Evidence, Telemetry Test Isolation Hardening, and Projection Registry Cross-Check Design are either promoted, accepted, or deferred with explicit rationale |
| Keep deferred-work entries on the Story 14.5 schema | Amelia and Paige | New active entries include `ID`, `Status`, `Source story`, `Target artifact`, `Re-open trigger`, and `Evidence` or `Rationale` |
| Treat Scope-Override blocks as exception evidence, not normal workflow | Amelia | Future story records show fewer scope exceptions and clearer file-scope adherence |
| Review accepted risks before a relevant release, provider, migration, or planning decision | Jerome and Amelia | Accepted entries with re-open triggers are reassessed when their trigger condition appears |

## Preparation For The Next Work

No Epic 16 definition exists in `epics.md`. Preparation should start with a planning decision rather than automatic implementation.

Recommended next planning inputs:

- Story 15.5 follow-up proposal: Strict Release Baseline Replay Evidence
- Story 15.5 follow-up proposal: Telemetry Test Isolation Hardening
- Story 15.5 follow-up proposal: Projection Registry Cross-Check Design
- Current `deferred-work.md` carried-forward entries from Stories 15.1 through 15.6
- The project direction note in `epics.md` warning not to assume deferred-work backlog equals Phase 2 backlog

John (Product Manager): "The next planning question is what value we want next: more release confidence, cleaner telemetry tests, projection registry design, or a Phase 2 feature decision."

Winston (System Architect): "My recommendation is to keep follow-up stories grouped by ownership boundary. Do not bundle release proof, telemetry test cleanup, and projection registry design into one epic unless the epic exists only as a small hardening queue."

## Team Agreements

- Operational hardening stories need the same story-scope discipline as feature stories.
- Submodule pointer movements should be isolated unless the story explicitly owns them.
- Accepted risks need re-open triggers that future planning will actually read.
- Runtime safety gates belong at the boundary where stale or unsafe state can be persisted.
- Local-development exceptions should be literal, narrow, and covered by tests.
- Sprint status should reflect both story completion and retrospective closure.

## Closure

Amelia (Developer): "Epic 15 is reviewed and closed from a retrospective perspective. The document is saved, and sprint status is updated to mark the epic and retrospective complete."

John (Product Manager): "The project is in a clearer operational state than it was before Epic 15."

Winston (System Architect): "The remaining work is named clearly enough to plan from."

Murat (Test Architect): "The quality posture is stronger, and the process lessons are visible."

Paige (Technical Writer): "The artifacts now tell future agents where the risks went."

Jerome (Project Lead): "No comment."

