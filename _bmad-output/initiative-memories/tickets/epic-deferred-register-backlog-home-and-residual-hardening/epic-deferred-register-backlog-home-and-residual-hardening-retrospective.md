---
type: "retrospective"
epic: "epic-deferred-register-backlog-home-and-residual-hardening"
title: "Deferred Register Backlog Home and Residual Hardening retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-19-retro-2026-07-04.md"]
---

# Deferred Register Backlog Home and Residual Hardening retrospective

## epic-19-retro-2026-07-04

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-19-retro-2026-07-04.md`

# Epic 19 Retrospective: Deferred Register Backlog Home and Residual Hardening

Project: Hexalith.Memories
Facilitator: Amelia (Senior Software Engineer)
Project Lead: Jerome
Recorded: 2026-07-04
Status: Complete
Mode: Autonomous artifact-based retrospective for the explicitly requested Epic 19.
Source evidence: `sprint-status.yaml`; stories 19.1-19.4; one-shot artifact `19-5-ci-submodule-metadata-cleanup.md`; `deferred-work.md`; `epic-18-retro-2026-06-25.md`; `epics.md`; `architecture.md`; `prd.md`; `sprint-change-proposal-2026-06-30.md`; `sprint-change-proposal-2026-07-04.md`; `research/architecture-audit-2026-07-04.md`; `project-context.md`.

---

## Epic Review

Epic 19 created a clean backlog home for deferred-register residue that outlived completed epics. The epic did not reopen Epic 15 or Epic 18. Instead, it moved active `open` and `carried-forward` entries into explicit dispositions: scheduled story, accepted until trigger, or still carried-forward with clearer ownership and trigger language.

Completed registered stories: 4 of 4.

| Story | Result | Validation signal |
|---|---|---|
| 19.1 Deferred Register Active-Entry Classification Sweep | Classified 30 active structured entries, routed 28 to Stories 19.2-19.4, refreshed `1.1-RR3` and `MEM-1`, and created accepted-debt homes for `18.4-REDIS-RACE`, `18.8-DAPR-SMOKE`, and `18.4-TOKEN-EDGE`. | `CiTestInventoryTests` passed, 48 total / 0 failed. |
| 19.2 Downstream Contract Artifact Generation Decisions | Accepted `MEM-2-ASPIRATE` and `MEM-3-OPENAPI` as not needed for current consumers, using maintained docs plus drift-guard tests as the current contract. | `CiTestInventoryTests` passed, 48 total / 0 failed. |
| 19.3 Release Preflight and Baseline Evidence Residual Sweep | Accepted `12.4-RV20` and `15.1-RV1` through `15.1-RV16` until trigger, with zero implement-now selections. | `CiTestInventoryTests` passed, 48 total / 0 failed. |
| 19.4 Provider Registry and Migration Residual Sweep | Accepted `15.2-RV1` through `15.2-RV9` until trigger and classified Story 15.3 migration-marker residuals, including a target-consistency cluster required for any future provider-migration investment. | `CiTestInventoryTests` passed, 48 total / 0 failed. |

Supporting one-shot artifact:

- `19-5-ci-submodule-metadata-cleanup.md` records the CI/release fix for a stale root-level `Hexalith.PolymorphicSerializations` gitlink that was not mapped in `.gitmodules`. This was not part of the registered Epic 19 story set, but it is relevant close-out evidence because it restored root-declared `references/` submodule metadata hygiene.

Amelia (Developer): "Epic 19 closed the ambiguity problem. We did not pretend every residual needed implementation, but every active residual now has a visible decision path."

John (Product Manager): "The product value is risk clarity. The backlog now distinguishes real work from accepted trigger-bound debt."

Winston (Architect): "The important architectural result is restraint. Stories 19.2 through 19.4 avoided creating platform work without a pulling trigger."

Murat (Test Architect): "The quality pattern was consistent: update the deferred register, then prove the parser still accepts the live file."

Paige (Technical Writer): "The register became more readable because the rollups explain why entries are accepted, not just where they came from."

## Delivery Summary

- Registered Epic 19 stories completed: 4 of 4.
- Epic 19 retrospective status before this document: `optional`.
- Epic 19 retrospective status after this document: `done`.
- Epic row before this document: `in-progress` with all registered stories `done`.
- Epic row after this document: `done`.
- Runtime production code changed by registered stories 19.1-19.4: none.
- Primary artifacts changed by registered stories: `deferred-work.md`, story files, and `sprint-status.yaml` status rows.
- Additional cleanup artifact: 19.5, a one-shot CI submodule metadata fix.
- Parser validation pattern: `CiTestInventoryTests` passed for each registered story.
- Review outcome: stories approved after bookkeeping fixes where needed.
- Production incidents found in story records: none.

## What Went Well

1. **Completed epic history stayed intact.**
   Epic 19 referenced Epic 15 and Epic 18 as sources of residuals but did not rewrite their completion history. That preserved traceability and avoided mixing "done" delivery evidence with later planning decisions.

2. **The anti-over-promotion guardrail held.**
   Stories 19.2, 19.3, and 19.4 selected zero implement-now work. Each accepted decision was tied to a trigger, a rationale, and a natural future home. This was the right outcome for a governance epic whose core risk was accidentally turning low-value residuals into mandatory implementation.

3. **The deferred register became a usable planning artifact.**
   The new Story 19.1 through 19.4 rollup sections make it possible to tell which entries are accepted, which entries route to future work, and which residuals require re-evaluation when their trigger fires.

4. **Parser-backed governance worked.**
   `deferred-work.md` has a structured schema, and every story treated `CiTestInventoryTests` as the load-bearing proof. That kept Markdown governance from becoming unvalidated prose.

5. **The CI metadata cleanup caught a real release blocker.**
   The 19.5 artifact shows the stale root-level gitlink would break CI and release submodule initialization. Fixing metadata while preserving the root-declared `references/` rule directly supports the repository's submodule policy.

## Challenges

1. **Accepted-until-trigger entries still need active review.**
   Epic 19 reduced ambiguity, but it did not remove the underlying risks. If future story creation does not re-check accepted entries against current triggers, the register can become passive documentation instead of planning signal.

2. **One-shot work can drift from sprint tracking.**
   `19-5-ci-submodule-metadata-cleanup.md` is useful and complete, but it is not represented in the Epic 19 development status rows. That is acceptable if treated as a one-shot artifact, but the convention should be explicit so retrospectives and status tracking do not diverge.

3. **Line-ending debt remained noisy.**
   The story records repeatedly mention CRLF/LF handling and `git diff --check` caveats. This is the same line-ending action carried from Epic 17 and Epic 18. It did not block Epic 19, but it still consumes attention.

4. **Architecture drift was not fixed here.**
   Epic 18 identified stale architecture anchors. Epic 19 classified residuals but did not reconcile `architecture.md`. The 2026-07-04 audit now makes architecture reconciliation a harder requirement across Epics 20, 21, 24, and 25.

5. **Validation was intentionally narrow.**
   The governance stories validated the deferred-register parser. They did not run broad runtime, Docker, Aspire, migration, or production-readiness lanes. That is appropriate for the story scope, but it means Epic 19 did not reduce the runtime risks now captured in Epics 20-26.

## Previous Retrospective Follow-Through

Epic 18 recorded eight action items. Epic 19 directly closed one, benefited from one that was closed afterward, and left several larger items open.

| Epic 18 action item | Epic 19 outcome | Status |
|---|---|---|
| Add root `.gitattributes` or accepted-debt entry for LF/CRLF | Not addressed. Epic 19 stories still carried line-ending caveats. | Open |
| Reconcile stale `architecture.md` anchors | Not addressed by Epic 19. The 2026-07-04 audit escalates architecture reconciliation into Epics 20, 21, 24, and 25. | Open |
| Generalize drift-guard hardening lessons | Partially reinforced by process: Epic 19 used parser guards consistently, but it did not add the broader contract-doc convention. | Open |
| Give parked carry-forwards real backlog homes | Completed by Story 19.1. `MEM-2-ASPIRATE` and `MEM-3-OPENAPI` routed to Story 19.2; the Redis race, Dapr smoke, and token edge gained accepted-debt entries. | Done |
| Centralize sandbox test workaround | Completed after Epic 18. Epic 19 stories cite and use the xUnit executable path. | Done |
| Remove stale `HXL001` suppression in MCP test stub | Not addressed. | Open |

Amelia (Developer): "The follow-through is mixed. We did close the parked-carry-forward problem, but line endings and architecture drift are still open system issues."

Murat (Test Architect): "The parser guard was strong, but it is not a substitute for the broad runtime evidence the audit now demands."

## Next Epic Preparation

Next epic: **Epic 20: API Security & Tenant Authorization**.

Epic 20 is no longer abstract future hardening. The approved 2026-07-04 audit remediation proposal makes it the next risk-ranked track. It closes A1, A2, A6, A20, A31, and A41, reinforcing FR44, FR67, NFR8, and NFR11.

Epic 20 planned stories:

- 20.1 Server Authentication Foundation
- 20.2 Tenant Authorization Filter and Principal-Derived Audit Identity
- 20.3 Tenant-Scope Workflow and Batch Status Endpoints
- 20.4 MCP Production Signing-Key Hardening
- 20.5 Inbound Rate Limiting, Quotas and Audit Completeness
- 20.6 RediSearch Query-Injection Hardening

Dependencies and preparation:

- Epic 20 should cross-link existing deferred entries rather than duplicate them, especially `Story-9.3-MemoriesServerAuthN` and the prior `TenantAuthorizationMiddleware` deferral.
- The 19.5 submodule cleanup reduces CI setup risk for Epic 20 work by preserving only root-declared `references/` gitlinks.
- The Epic 19 no-over-promotion pattern remains useful, but Epic 20 is different: the audit findings are active security and tenant-isolation risks, not low-value trigger-bound cleanup.
- Story creation for 20.1 and 20.2 should bring the audit evidence, route inventory, negative cross-tenant tests, and architecture-update acceptance criteria into the story file.

Winston (Architect): "Epic 20 is not a continuation of register cleanup. It is the start of enforcing the trust boundary the PRD already requires."

John (Product Manager): "The backlog is ready. The priority is not to debate whether auth and tenant authorization matter; the audit answered that."

## Change Detection

Epic update required for Epic 20: **No**. Epic 20 already reflects the significant audit findings from 2026-07-04.

Planning attention required: **Yes**. Epic 20 story files should explicitly reference the deferred entries and audit findings they close, so previous accepted or carried-forward risks do not become duplicate work or disappear under new story names.

The largest change since Epic 19 was chartered is that Epics 20-26 were approved after a read-only audit found 51 evidence-grounded findings. That does not invalidate Epic 19. It changes the handoff: the team moves from deferred-register governance into security and data-integrity remediation.

## Readiness Assessment

**Testing and quality:** Accepted for Epic 19 closure. The appropriate story-scope parser guard passed for each registered story. Broader runtime validation was outside Epic 19 scope and remains owned by Epics 20-26.

**Deployment and release state:** The registered governance stories did not change runtime deployment. The 19.5 one-shot artifact documents a CI/release metadata fix for submodule initialization. No release validation was performed by this retrospective.

**Stakeholder acceptance:** The Epic 19 change proposal was approved by Jerome on 2026-06-30. The 2026-07-04 remediation proposal was also approved and added Epics 20-26.

**Technical health:** The deferred register is healthier and less ambiguous. The codebase still carries major security, consistency, retrieval, migration, deployment, and test-readiness risks now tracked under Epics 20-26.

**Unresolved blockers for retrospective closure:** None.

**Unresolved blockers for production exposure:** Epic 20 security findings, Epic 21 consistency findings, and Epic 26 deployment/test-readiness findings remain open.

## Action Items

| # | Action | Owner | Category | Success criteria |
|---|---|---|---|---|
| 1 | Cross-link Epic 20 stories 20.1 and 20.2 to the existing auth and tenant-authorization deferred entries instead of creating duplicate backlog homes. | Amelia, Winston | Planning / Architecture | Story files name the matching deferred entries and define whether each is resolved, superseded, or still open. |
| 2 | Apply the Epic 19 accepted-debt review pattern during Epic 20 story creation: check whether any accepted-until-trigger entry is actually triggered before pulling it into implementation. | Amelia | Process | New story files explicitly state which prior accepted entries are triggered or not triggered. |
| 3 | Carry the Story 19.4 migration-marker target-consistency cluster into Epic 21 planning when stories 21.9 and 21.10 are created. | Winston, Amelia, Murat | Architecture / Testing | The `15.3-RV15`, `15.3-RV16`, and `15.3-RV27` cluster is mapped to Epic 21 work or explicitly deferred with rationale. |
| 4 | Define the tracking convention for one-shot artifacts like `19-5-ci-submodule-metadata-cleanup.md`. | Amelia | Sprint hygiene | Future one-shot work is either represented by a status row or explicitly labeled outside the registered epic story set. |

## Team Agreements

- A completed epic is not reopened to house residuals; a new story or accepted-debt decision owns forward movement.
- Accepted-until-trigger means "review when the trigger fires", not "forget".
- Deferred-register changes require parser validation.
- Governance stories should not silently become runtime implementation stories.
- Security and tenant-authorization audit findings are not low-value accepted debt; they are Epic 20 implementation scope.
- Root-declared submodules under `references/` remain the only default submodule initialization target.

## Closure

Amelia (Developer): "Epic 19 is reviewed and ready to close. It turned an ambiguous deferred register into explicit planning signal, kept completed history intact, and left the team with a clear handoff into Epic 20."

Winston (Architect): "The next move is security boundary implementation, with architecture updates where the audit says current claims are stale."

Murat (Test Architect): "The quality bar shifts now. Parser validation was enough for Epic 19; Epic 20 needs negative auth, authorization, and tenant-boundary tests."

John (Product Manager): "The backlog is no longer vague. We can move from classification to remediation."

Jerome (Project Lead): "Approved. Close Epic 19 and proceed with the Epic 20 handoff."

