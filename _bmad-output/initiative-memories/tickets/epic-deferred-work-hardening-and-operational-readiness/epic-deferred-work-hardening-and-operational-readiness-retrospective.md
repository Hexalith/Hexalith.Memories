---
type: "retrospective"
epic: "epic-deferred-work-hardening-and-operational-readiness"
title: "Deferred Work Hardening and Operational Readiness retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-14-retro-2026-05-12.md"]
---

# Deferred Work Hardening and Operational Readiness retrospective

## epic-14-retro-2026-05-12

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-14-retro-2026-05-12.md`

# Epic 14 Retrospective: Deferred Work Hardening and Operational Readiness

Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Recorded: 2026-05-12
Status: Complete
Source evidence: `sprint-status.yaml`, Epic 14 story records 14.1 through 14.5, Epic 13 retrospective, `epics.md`, `prd.md`, `architecture.md`, `deferred-work.md`, and contributor/release/governance documentation touched by the epic.

## Epic Review

Epic 14 converted the highest-value deferred review findings from earlier epics into tracked hardening work. The epic improved CI story-scope enforcement, release integrity, OIDC and embedding security, migration and integration-test reliability, and deferred-work governance without reopening completed feature epics.

Completed stories:

- 14.1 CI Story-Scope Enforcement Hardening
- 14.2 Release Pipeline Audit Hardening
- 14.3 OIDC and Embedding Security Hardening
- 14.4 Migration and Integration Test Hardening
- 14.5 Deferred Register Governance and Sprint-Status Hygiene

Amelia (Developer): "Epic 14 is complete from a story perspective: all five planned stories are marked done, and this retrospective records the closure evidence."

John (Product Manager): "The product result is operational confidence. This epic did not add a flashy capability; it made existing release, security, migration, and governance paths harder to bypass or misunderstand."

Winston (System Architect): "The architecture result is sharper boundaries. Deferred work now moves through named IDs, explicit scope, and evidence instead of drifting as comments or review folklore."

Murat (Test Architect): "The quality result is unusually strong. Every story closed with focused validation, review patches, and evidence-bearing deferred-work updates."

Paige (Technical Writer): "The documentation result matters too: sprint-status is now a breadcrumb, not the evidence store. The detail lives in story artifacts, deferred-work entries, and runbooks."

## Delivery Summary

- Stories completed: 5 of 5
- Retrospective status before this document: `optional`
- Retrospective status after this document: `done`
- Primary outcome: deferred review debt converted into implemented guardrails, structured decisions, or consciously carried-forward risks
- CI/story-scope outcome: fetch failures, direct-push empty diffs, multi-key story metadata, parser boundaries, and missing trailer tooling now fail loudly
- Release outcome: release actions are SHA-pinned, package inventory is schema-backed, release evidence guidance is stronger, and partial-publish alerting is confirmed
- Security outcome: OIDC token acquisition, HttpClient lifetime, credential-bearing URL rejection, forced-refresh collapse, stale-secret retry, typed exception wrapping, and redaction were hardened
- Migration/integration outcome: migration result surfaces, redaction, Ollama fake-server rejection branches, DAPR temp cleanup, Redis wait behavior, and required Ollama E2E proof were strengthened
- Governance outcome: deferred-work active entries have a structured field schema, parser tests read fields instead of prose, and sprint-status history guidance is now explicit

## What Went Well

1. The epic stayed aligned to deferred-work IDs.

   Each story had a clear set of targeted IDs. Story records identify what was resolved, accepted, or carried forward, with evidence. That made the epic auditable rather than a loose cleanup pass.

2. Review patches found real defects before closure.

   Examples include invalid bash PID expansion in CI, absolute-path handling in package validation, forced-refresh OIDC races, Redis wait behavior still using broad key enumeration, and missing required-field enforcement in the deferred-work parser.

3. The team preserved scope discipline.

   Stories were narrow even when adjacent tempting work existed. The untracked solution file in Story 14.5 was removed rather than normalized into scope, and submodule discipline remained explicit.

4. Validation evidence was specific.

   Story records name focused test counts and commands: story-scope tests, release-package fixtures, `CiTestInventoryTests`, Server.Tests, migration tests, fake-server tests, and the Ollama end-to-end lane after the AppHost endpoint fix.

5. Governance improved without rewriting history.

   Story 14.5 avoided a broad historical register migration. It added a forward-looking schema and migrated the target set only, which gave tooling a stronger contract without churn.

## Challenges

1. Deferred work had become unevenly structured.

   Before Story 14.5, tooling had to infer meaning from prose tokens like `baseline`, `release lane`, or heading formats. That worked until it became fragile. The new field schema fixes the pattern for future active entries.

2. Several risks were cross-cutting rather than local.

   Security, release, and migration issues touched tests, docs, workflows, helper scripts, and production code. The stories handled this, but the scope needed repeated clarification to avoid silent expansion.

3. Some hardening required infrastructure proof.

   Story 14.4 could not close cleanly until the Ollama end-to-end lane actually passed. The AppHost endpoint launch-profile fix was outside the original file scope, but it was the minimal change needed to prove the required integration path.

4. The codebase still carries consciously open risks.

   Not every deferred ID was closed. Examples include stale-tag preflight (`S11-FC`), TLS policy for non-loopback token endpoints (`13.2-RV4`), provider/model/dimension registry hardening (`13.1-RV6` and related provider work), migration-vs-ingestion coordination (`13.6-RV1`), and shared repository-root helper cleanup (`13.7-RV4`).

5. Broad validation can be environment-sensitive.

   Story 14.4 needed temporary SDK setup and Aspire topology diagnosis before the E2E lane passed. Story records handled this honestly by separating compile/focused evidence from runtime integration evidence until the latter was actually green.

## Previous Retrospective Follow-Through

Epic 13 produced a clear hardening list: provider/model/dimension registry, OIDC runtime hardening, live migration coordination, shared redaction patterns, fixture cleanup, submodule pointer discipline, and sprint-status history hygiene.

| Epic 13 commitment | Epic 14 outcome | Status |
|---|---|---|
| Triage OIDC runtime hardening as one package | Story 14.3 closed the key OIDC and embedding-client runtime risks with focused tests and review patches | Completed |
| Extract stronger secret/bearer redaction patterns | Stories 14.3 and 14.4 hardened redaction in embedding and migration paths with realistic sensitive-value tests | Completed for targeted surfaces |
| Clean up test fixture hardening debt from 13.7 | Story 14.4 closed Redis wait, DAPR temp cleanup, malformed token branch coverage, and embedding-call threshold issues | Mostly completed |
| Preserve submodule pointer discipline | Epic 14 story artifacts repeatedly state submodule boundaries; no nested submodule update was performed | Completed |
| Shorten sprint-status history comments through a documented convention | Story 14.5 added sprint-status history conventions and Epic 14 close-out rules in `CONTRIBUTING.md` | Completed |
| Define live migration coordination rules | Story 14.4 carried `13.6-RV1` forward with a sharper trigger; production coordination remains open | Carried forward |
| Create a provider/model/dimension registry proposal before another provider expansion | Not part of Epic 14 implementation scope; still relevant before future provider/model expansion | Carried forward |

Amelia (Developer): "Epic 14 did what Epic 13 asked for in the highest-risk runtime and governance areas. The main item it deliberately did not solve is production migration coordination."

Murat (Test Architect): "And that distinction is useful. We closed what we could prove locally and in integration, and we carried forward the risks that need a separate architecture decision."

## Significant Discoveries

1. Governance is executable architecture.

   Story-scope checks, release inventory validation, deferred-work schema, and sprint-status conventions are not paperwork. They directly shape whether future work remains auditable and safe.

2. Deferred IDs need lifecycle semantics.

   `resolved`, `accepted`, and `carried-forward` are different outcomes. Story 14.5 made that distinction machine-checkable for structured entries and human-readable for planning.

3. Security hardening benefits from realistic examples.

   Redaction tests became stronger when they asserted against actual bearer tokens, JSON token fields, Google keys, AWS-shaped keys, HTTP Basic credentials, and secret-name references.

4. Release correctness depends on inventory, not trust.

   Schema-backed package inventory and explicit packable/non-packable accounting make release behavior reviewable before semantic-release and NuGet publishing are involved.

5. Integration fixtures are product infrastructure.

   The Ollama E2E path exposed an AppHost endpoint assumption. Fixing it improved the credibility of the provider migration evidence, not just a test.

## Readiness Assessment

Testing and quality: Strong for retrospective closure. The story records include focused and broad validation evidence: story-scope 42/42, release-package fixtures 18/18, `CiTestInventoryTests` up to 44/44, OIDC and embedding focused suites, full Server.Tests up to 1746/1746, migration tests 29/29, fake-server tests 19/19, CLI tests 363/363, and Ollama E2E 1/1 after topology close-out.

Deployment and release state: Epic 14 changed guardrails and hardening surfaces rather than shipping a runtime feature release by itself. Release pipeline safety improved, but actual publication remains governed by the existing semantic-release workflow and release runbook.

Stakeholder acceptance: Sprint status marks all five Epic 14 stories as `done`; no conflicting acceptance signal was found in the artifacts.

Technical health: Improved. CI, release, OIDC, embedding-client, migration, integration fixture, deferred-register, and sprint-status conventions are all more explicit and more testable.

Unresolved blockers: None blocking retrospective closure. The meaningful carry-forward risks are stale-tag preflight, production TLS policy for token endpoints, provider/model/dimension registry work, live migration coordination, and repository-root helper cleanup.

Dana (QA Engineer): "From a quality perspective, Epic 14 closes cleanly. The strongest signal is that review findings did not stay theoretical; they were patched and revalidated."

Winston (System Architect): "From an architecture perspective, I want the next planning pass to keep the remaining carry-forward items explicit. Registry and migration coordination should not hide inside feature stories."

## Action Items

| Action | Owner | Success criteria |
|---|---|---|
| Keep `deferred-work.md` active entries on the Story 14.5 structured schema | Amelia and Paige | New active entries include `ID`, `Status`, `Source story`, `Target artifact`, `Re-open trigger`, and the required evidence or rationale field |
| Reassess stale-tag preflight before the next release-pipeline hardening pass or first collision incident | Amelia | `S11-FC` is either resolved with a concrete preflight or accepted with updated rationale |
| Define the provider/model/dimension registry before adding another embedding provider or model | Winston and Amelia | Provider/model/dimension validation is centralized and covered by cross-provider negative tests |
| Decide production migration coordination policy before live tenant migration with active ingestion | Winston and Murat | `13.6-RV1` is resolved, accepted, or promoted into a dedicated implementation story with testable behavior |
| Keep redaction tests value-based across new security surfaces | Murat and Amelia | Tests assert actual sensitive literals are absent and benign secret-name references remain visible where policy allows |
| Preserve concise sprint-status updates | Amelia and Paige | `sprint-status.yaml` carries short dated breadcrumbs; detailed evidence lives in story artifacts, deferred-work entries, run logs, or retrospectives |

## Preparation For The Next Work

At the May 2026 retrospective, no Epic 15 definition was found in `epics.md` or `sprint-status.yaml`. Preparation therefore applies to the next planning item that touches release, provider, migration, or governance work:

- Start from the open and carried-forward deferred IDs, not from memory.
- Treat provider/model/dimension changes as migration events.
- Require integration proof for fixture or provider changes that claim operational readiness.
- Keep release and sprint-status evidence linked, not embedded as long inline status narratives.
- Preserve root-level submodule discipline and do not initialize nested submodules unless explicitly requested.

John (Product Manager): "The next planning decision is not 'what code can we touch next?' It is which remaining operational risk gives the most value if converted into a story."

Winston (System Architect): "My recommendation is to separate provider-registry work from live-migration coordination. They are related, but they deserve different acceptance criteria."

**2026-11-24 follow-up.** [Epic 15](../../archive-v6/epics.md#epic-15-carry-forward-operational-risk-closure) subsequently assigned owners for the release, provider, token transport, and live migration findings. [Story 15.5](../../archive-v6/build-records/15-5-deferred-register-triage-sweep.md#completion-notes-list) records those assignments and the reconciliation of the remaining Epic 14 risks.

## Team Agreements

- Every deferred item closed by future work needs evidence, not just discussion.
- `accepted` means an intentional risk decision; `carried-forward` means a named future trigger or artifact owns it.
- Story-scope and release guardrails are product infrastructure and should receive tests when behavior changes.
- Security tests should use realistic sensitive values and prove those values do not leak.
- Integration-test fixture fixes should preserve default paths and keep opt-in provider modes explicit.
- Sprint-status history should remain a navigation layer, not a full transcript.

## Closure

Amelia (Developer): "Epic 14 is reviewed and closed from a retrospective perspective. The document is saved, and the sprint status retrospective key is marked done."

John (Product Manager): "The project is more maintainable because the hardening work is visible and accountable."

Winston (System Architect): "The remaining risks are named clearly enough to plan from."

Murat (Test Architect): "The tests now guard the process as much as the product, which is exactly what this epic needed."

Paige (Technical Writer): "The artifacts now tell the story without requiring manual archaeology."

Jerome (Project Lead): "Epic 14 retrospective recorded."

