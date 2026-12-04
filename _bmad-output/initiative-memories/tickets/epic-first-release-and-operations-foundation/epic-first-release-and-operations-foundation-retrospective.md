---
type: "retrospective"
epic: "epic-first-release-and-operations-foundation"
title: "First Release & Operations Foundation retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-12-retro-2026-05-02.md"]
---

# First Release & Operations Foundation retrospective

## epic-12-retro-2026-05-02

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-12-retro-2026-05-02.md`

# Epic 12 Retrospective: First Release & Operations Foundation

Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Retrospective date: 2026-05-02
Status: Complete
Source evidence: `sprint-status.yaml`, Epic 12 story records 12.1 through 12.6, Epic 11 retrospective refresh, `epics.md`, `prd.md`, `architecture.md`, and `deferred-work.md`

## Epic Review

Epic 12 delivered the operations-and-first-release foundation selected after Epic 11. Its purpose was to prove the release path, enforce the process lessons from CI/CD delivery, and close the known release-lane baseline debt before further feature expansion.

Completed stories:

- 12.1 First Release Path Validation
- 12.2 Forbidden Default Tolerances Checklist
- 12.3 Story-File-Scope Enforcement
- 12.4 Baseline Failures Sweep
- 12.5 Partial-Publish Alerting
- 12.6 EmbeddingInputContentKind Baseline Resolution

Amelia (Developer): "Epic 12 is complete from a story perspective: all six planned stories are marked done, and the retrospective is now recorded."

Alice (Product Owner): "The business result is clean: the project now has a proven release path, contributor-facing review guidance, and less hidden release risk."

Winston (System Architect): "The important boundary held. Epic 12 hardened operations without absorbing Phase 2 feature work."

Murat (Test Architect): "The strongest quality outcome is zero accepted release-lane baseline filters after S11-FA was closed."

Paige (Technical Writer): "The runbook and contributor guidance now describe actual operating behavior instead of relying on memory."

## Delivery Summary

- Stories completed: 6 of 6
- Retrospective status before this document: `optional`
- Retrospective status after this document: `done`
- Release path evidence: `v1.2.0` published with seven approved NuGet packages and GitHub Release assets
- Branch protection: `main` protected with required checks `build`, `test-unit-contract`, and `integration-fast`
- Release baseline filters: returned to zero after Story 12.6
- Follow-up review debt: tracked in `deferred-work.md` as `12.1-RV*`, `12.3-RV*`, `12.4-RV*`, `12.5-RV*`, and `12.6-RV*`

## What Went Well

1. First-release evidence replaced assumptions.

   Story 12.1 reconciled the real `v1.2.0` release, verified NuGet and GitHub assets, applied branch protection, and created `docs/dev/release-runbook.md` from observed behavior.

2. The Epic 11 action list was actually executed.

   A1 branch protection, A2 `NUGET_API_KEY`, A3 tolerance checklist, A4 story file-scope enforcement, A5 baseline sweep, S11-FD partial-publish alerting, and S11-FA baseline resolution all landed through Epic 12 stories.

3. Silent-tolerance patterns became reviewable.

   `CONTRIBUTING.md` now names the failure-hiding idioms reviewers must challenge: suppressed command failures, missing-artifact tolerance, partial publish ambiguity, empty catches, zero-count passes, and default-empty inventories.

4. File scope moved from a principle to an executable check.

   Story 12.3 added a shared Python validator, local hooks, CI enforcement, and tests so story-scope leaks can fail before review rather than being discovered afterward.

5. Baseline accounting improved materially.

   Story 12.4 linked accepted release filters to deferred-work entries and strengthened `CiTestInventoryTests`. Story 12.6 removed the stale S11-FA filter and closed the deferred item after focused and release-lane validation passed.

6. Partial publish now has an operator-visible signal.

   Story 12.5 preserved the rerun self-healing behavior of `--skip-duplicate` while adding structured publish summaries, GitHub Actions annotations, step summaries, and GitHub Issue alerting.

## Challenges

1. Scope drift remained the recurring process risk.

   Several stories had to document or resolve submodule pointer drift or bundled cross-story work. The team handled the cases explicitly, but the pattern confirms why Story 12.3 was necessary.

2. Some review findings were process-hardening debt, not story blockers.

   Epic 12 correctly deferred CI edge cases, parser hardening, issue-alert race conditions, and release-runbook audit improvements instead of widening active stories until they lost their shape.

3. Validation was broad but still lane-specific.

   The curated release lane and focused suites were strong. Full-solution aggregate runs sometimes hit local runtime limits, so story notes had to distinguish validated lanes from broader local attempts.

4. The S11-FA root flake mode is dormant, not fully eliminated.

   Story 12.6 closed the stale filter correctly, but `12.6-RV5` still tracks the underlying fixed-tenant-id and capture-list hardening if the telemetry test flakes again.

5. Epic 13 began in parallel.

   Epic 13 was explicitly marked independent of Epic 12, but overlapping work made status reading noisier. The project needs to keep cross-epic dependency statements explicit.

## Previous Retrospective Follow-Through

Epic 11 commitments were followed through as follows:

| Commitment | Epic 12 outcome | Status |
|---|---|---|
| A1 Apply `main` branch protection | Story 12.1 applied and documented required checks and branch-protection evidence | Completed |
| A2 Add scoped `NUGET_API_KEY` | Story 12.1 verified release workflow secret usage through the successful release path | Completed |
| A3 Add forbidden default tolerances checklist | Story 12.2 added contributor-guide review guidance | Completed |
| A4 Implement file-scope enforcement | Story 12.3 added validator, hooks, CI job, and docs | Completed |
| A5 Run baseline-failures sweep | Story 12.4 replayed authoritative lanes and added filter/deferred-work guardrails | Completed |
| S11-FA Resolve release-lane baseline filter | Story 12.6 removed the stale filter and closed S11-FA | Completed |
| S11-FD Add partial-publish alerting | Story 12.5 added structured summaries and GitHub Issue alerting | Completed |
| S11-FB Compile-time surface verification | Still deferred until trigger fires | Deferred |
| S11-FC Stale-tag preflight | Still deferred until trigger fires | Deferred |

Amelia (Developer): "This is the strongest follow-through we have had from one retrospective into the next. Epic 11 surfaced the issues; Epic 12 turned the high-value ones into working repository behavior."

Murat (Test Architect): "The remaining S11 items are deliberately trigger-gated. That is a better state than pretending every theoretical improvement belongs in the active epic."

## Next Epic Preparation

Epic 13 is already defined and in progress: Embedding Provider Pluggability + Vector Migration. It extends the existing embedding abstraction to support a self-hosted Ollama gateway protected by Keycloak OIDC, retains Google as an opt-in provider, and migrates Redis Vector Search indexes from 768 dimensions to 2560 dimensions.

Dependencies and readiness observations:

- Epic 13 is documented as independent of Epic 12 and parallel-safe.
- Epic 12 release hardening benefits Epic 13 by keeping story scope, branch protection, release-lane baselines, and partial-publish alerting visible while provider-migration work proceeds.
- Story 13.6 remains blocked until hard prerequisites are done, especially 13.5.
- Epic 13's migration path should reuse Epic 12 lessons: no hidden tolerant defaults, clear operator-visible failure summaries, no secret leakage, and explicit deferred decisions for migration markers, checkpoints, retries, and tenant-config recovery.

Winston (System Architect): "Epic 12 does not force an Epic 13 plan rewrite. It gives Epic 13 better guardrails."

Alice (Product Owner): "The product direction remains sound. The next risk is execution discipline in the migration stories, not Epic 12 incompleteness."

## Action Items

| Action | Owner | Success criteria |
|---|---|---|
| Review the highest-risk Epic 12 deferred items before starting migration tooling work | Amelia and Murat | `12.3-RV*`, `12.4-RV*`, `12.5-RV*`, and `12.6-RV*` are triaged as either still deferred, promoted to a story, or explicitly irrelevant to Epic 13 |
| Carry Story 12.5's structured failure-summary pattern into Story 13.6 | Amelia | Vector migration tooling has operator-readable dry-run, live-run, failure, and resume summaries rather than ad hoc console text |
| Preserve story-file-scope enforcement during Epic 13 implementation | Amelia | Any cross-story or submodule change has explicit `Scope-Override:` rationale or a dedicated story |
| Keep accepted release-lane baseline filters at zero unless a deferred-work entry exists first | Murat | `CiTestInventoryTests` remains the gate for filter/deferred-work consistency |
| Add a release-runbook discoverability pass when release docs are next touched | Paige | `CONTRIBUTING.md`, `docs/dev/release-runbook.md`, and deferred-work references point maintainers to the same release recovery source |
| Re-check the dormant S11-FA telemetry test isolation concern before adding new `EmbeddingApiCalls` tests | Murat | Any new concurrent metric test uses unique tenant IDs and single-observation assertions |

## Significant Discovery Check

No Epic 12 finding requires changing the Epic 13 definition. The major discoveries were process and operations lessons, and Epic 13 can proceed under those guardrails.

Important carry-forward risks:

- CI story-scope enforcement still has known edge cases around branch history, automation branches, and parser UX.
- Partial-publish alerting works for the intended path but has deferred robustness items around issue search, malformed summaries, and transient `gh` failures.
- Baseline/deferred-work parsing is useful but still partly prose-driven; schema strengthening remains a good follow-up.
- The S11-FA stale filter is closed, but the original telemetry-test isolation shape should not be copied.

Amelia (Developer): "Epic update required for Epic 13: no."

Winston (System Architect): "Process hardening debt exists, but it does not invalidate the provider migration architecture."

## Readiness Assessment

Testing and quality: Strong. The release lane is validated without accepted Server.Tests baseline filters, and the inventory guardrails now fail loudly on unaccounted filters.

Deployment and release state: Stronger than before Epic 12. The first release path is documented from real evidence, branch protection is applied, and partial-publish failure states have a visible alert path.

Stakeholder acceptance: Sprint status marks all six Epic 12 stories as `done`; no conflicting acceptance signal was found.

Technical health: Improved at the process and release layers. Remaining debt is tracked and mostly concerns hardening edges rather than completion gaps.

Unresolved blockers: None blocking Epic 12 closure. Epic 13 has its own active blockers, primarily around 13.5 and 13.6 prerequisites.

## Team Agreements

- Keep story file scope as an executable contract, not a retrospective afterthought.
- Treat tolerance as suspect unless the story includes an idempotency proof, recovery path, or operator-visible signal.
- Do not keep release-lane filters without matching deferred-work entries and re-open triggers.
- Use observed release behavior as the documentation source of truth.
- Keep Epic 13 migration tooling operationally explicit: dry-run, live-run, resume, rollback, and failure states must be reviewable.

## Closure

Amelia (Developer): "Epic 12 is reviewed and closed from a retrospective perspective. The document is saved, and the sprint status retrospective key is marked done."

Alice (Product Owner): "We can move forward without carrying the Epic 11 release-readiness uncertainty."

Winston (System Architect): "The architecture remains aligned: DAPR, tenant isolation, release automation, and provider migration each keep their boundary."

Murat (Test Architect): "The quality headline is simple: no hidden release-lane baseline remains."

Paige (Technical Writer): "The documentation trail is now good enough for future maintainers to reconstruct why each guardrail exists."

Jerome (Project Lead): "Epic 12 retrospective recorded."

