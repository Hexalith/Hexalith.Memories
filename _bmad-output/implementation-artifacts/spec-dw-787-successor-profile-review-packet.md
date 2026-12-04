---
title: 'Prepare a review packet for DW-787 requalification'
type: 'chore'
created: '2026-12-04'
status: 'done'
baseline_commit: 'df7ba4825a74577587345db577bf92b3fef8b475'
route: 'dispatch'
review_loop_iteration: 0
context:
  - "{project-root}/AGENTS.md"
  - "{project-root}/docs/operations/openbao.md"
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The verified DW-787 overlay patch is not a qualification profile. The current PG-ONPREM-2 guard refuses a drifted Production input on the unpatched tree, and the qualification reporter and functional target helper still pin Dapr 1.18.1.

**Approach:** Prepare one offline, reproducible handoff for Platform Operations to review the 1.19.2 candidate. Separate exact source and render identity from the decision to adopt a profile or run on a target.

## Boundaries & Constraints

**Always:** Bind the proposed inputs to a full Git revision and exact-byte hashes. Distinguish changed source from changed render, proposed inputs from approved inputs, and verified values from values the owner must still supply.

**Never:** Change active manifests, current profile selectors or hashes, historical evidence, or target state. Do not select or contact a cluster, authorize an apply, or claim qualification. DW-787 remains open.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Byte drift without a render change | Production Kustomization changes in the candidate but Production renders identically | Report the source digest change separately from the identical render digest | Do not accept render equality as profile input equality |
| Target runtime mismatch | Reporter and target helper still use 1.18.1 | Mark both paths incompatible with a 1.19.2 run as written | Do not count results from those paths as candidate evidence |
| Missing owner binding | No approved successor, isolated target and window | Record the specific owner inputs needed and leave the packet inactive | Do not infer identity or approval from a digest or allow existing evidence to advance the gate |

**Decision (2026-12-04):** Prepare the inactive offline review packet now. This authorizes neither a profile adoption nor a qualification run.

</frozen-after-approval>

## Code Map

- `docs/operations/openbao.md`, Base and Qualification pre-apply decision -- governs the owner handoff and keeps active overlays parked.
- `dw-787-overlay-candidate.patch` and `dw-787-verify-overlay-candidate.py` in this directory -- verified patch, baseline and expected render constraints. `git diff --exit-code 8ad4d436235369db1f4bb2c6b3d4a82fdf911a38 HEAD -- deploy/kubernetes` found no deployment source changes as of `df7ba4825a74577587345db577bf92b3fef8b475`.
- `tools/verify_access_telemetry_lifecycle.py`, `validate_current_profile_inputs` -- exact-byte guard for the current profile. `tools/access_telemetry_campaign_profile.py` requires separate outside approval and capacity bindings for campaign selection, not an informal override.
- `deploy/kubernetes/overlays/qualification/physical-evidence-reporter-job.yaml` and `tools/access_telemetry_functional_target.py` -- 1.18.1 runtime pin and override to account for. Do not change these paths in this slice.

## Tasks & Acceptance

**Execution**

- [x] `_bmad-output/implementation-artifacts/dw-787-successor-profile-review-packet.md` -- capture the original and proposed digests of affected approved inputs, the three render receipts, unresolved pre-existing source drift, and the exact runtime identities and owner decisions still needed. Include the reporter and target helper incompatibilities and how their successor configurations must be evidenced before use.
- [x] `_bmad-output/implementation-artifacts/dw-787-successor-profile-review-packet.md` -- record the replay command and an explicit verification of the mismatch and missing-approval cases against the relevant repository inputs.

**Acceptance Criteria**

- Given the current candidate and the immutable prior profile, when a reviewer replays the packet's offline checks, then they can reproduce the changed source hashes and verify the hardened Base and Qualification renders, untouched telemetry bootstrap, and byte-identical Production render without weakening current admission.
- Given an unapproved target or a path still emitting a 1.18.1 runtime identity, when an operator reviews the handoff, then the packet names the blocking input and owner decision without presenting an apply as authorized.

## Implementation Notes

- Delivered the [inactive review packet](dw-787-successor-profile-review-packet.md). Independently ran its complete Offline replay block from the repository root. It passed all four candidate tests and all three matrix cases: render/source divergence, reporter and helper version mismatch, and missing campaign authority. The unchanged admission guard still refuses both drifted Production inputs. The packet and this spec are the only DW-787 changes.

- Post-review, independently replayed the final fenced block. It exited 0 with all six render receipts, source and approval identities, four overlay tests, actual helper outputs, and both early missing-binding refusals verified. The standalone current guard again exited 1 on `deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml`, as expected. No deployment, profile, or deferred-register changes were made.

## Spec Change Log

## Review Triage Log

| Lens | Finding | Verdict and route |
| --- | --- | --- |
| Blind | Platform finite-campaign path cannot bind 1.19.2 | Medium, patch. The pinned Platform capacity and values validators both require 1.18.7. State that owner bindings alone cannot admit this candidate. |
| Blind | G4 active runner also pins 1.18.1 | Medium, patch. Manifest and dispatch consumer both require 1.18.1, and its profile expressly has no qualification credit. |
| Blind | Reporter retries violate campaign contract | Medium, patch. Checked-in `backoffLimit: 2` differs from the campaign's zero-retry constraint. Name the conditional blocker and link the existing contract. |
| Blind | Source and render receipts and tool versions are printed only | Medium, patch. Exact identity is a handoff requirement and the replay can pass with different output. Compare the published values. |
| Blind | Replay tests the immutable approval against itself | Medium, patch. The guard constant and constructed profile do not check the separately linked approval JSON. Compare its pinned canonical identity and hash. |
| Blind | Historical helper is only checked by substring | Medium, patch. The unchanged assignment string would pass even with a later override. Run the exact offline render and distinguish static catalog inspection. |
| Blind | Missing authority tests only early refusal paths | Low, patch. Early missing digest and descriptor cases are valid negatives, but do not validate an owner plan or window. State the exact evidence and limit. |
| Blind | Trial criteria omit the concrete deny signal | Medium, patch. A word like denied does not distinguish an ordinary missing Secret or auth failure. Require the retained HTTP 403 Dapr policy error from the authenticated app. |
| Edge | Render bytes can change independently of YAML | Medium, patch. The semantic checks and relative Production equality pass when every render has a trailing newline added. Compare all six receipts. |
| Edge | Scratch Git discovers the parent checkout | Medium, patch. The wrapper honors the caller's temp parent. Bound Git discovery for an archived tree even when scratch is under the checkout. |
| Edge | Checkout root can shadow archived Python modules | Medium, patch. The replay's Python stdin mode adds CWD ahead of archived tools. Use Python safe path for pinned imports. |
| Edge | Active entry point still rejects 1.19.2 | Medium, patch. G4 selected-entry and selected-backend guards use 1.18.1. This is separate from the historical helper. |
| Edge | Finite campaign prerequisites omit lifecycle and observation bindings | Medium, patch. The environment guard checks the lifecycle-plan digest and the approved descriptor/readback or pair. Make them explicit only for a separately supported campaign route. |
| Verification gap | Altered render hashes still pass replay | Medium, patch. A newline wrapper changed all six digests while the replay exited zero. Assert the exact receipts. |
| Verification gap | Helper replay never observes output | Medium, patch. A test mutation restored 1.19.2 after the static assignment while the replay still passed. Assert the emitted Deployments and pins. |
| Verification gap | Active Platform-selected runtime restriction omitted | Medium, patch. The selected runner dispatch and consumer pin disprove that replacing the retired helper is enough. Document the independent blocker. |

## Design Notes

- One offline review packet is the deliverable. The prior PG-ONPREM-2 byte proposal is historical-reference-only. The existing overlay verification is a rechecked current narrow pattern. Live requalification and adoption are separate decisions.
- This is a standalone deferred-work spec, not Story 31.2 or a sprint transition. It does not derive acceptance criteria from epic, PRD, architecture, or audit claims. The remediation runtime checklist does not apply to a documentation-only packet and offline renders.

## Verification

- `run-with-temp python3 _bmad-output/implementation-artifacts/dw-787-verify-overlay-candidate.py -v` passed 4/4 at planning. It checks intended object changes, reference discrimination, Production equality and fail-closed grant ordering.
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 PYTHONPATH=tools python3 -c 'from verify_access_telemetry_lifecycle import validate_current_profile_inputs; validate_current_profile_inputs()'` exited 1 at planning. First refusal was `approved PG-ONPREM-2 input drifted: deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml`. Record that baseline refusal, do not rewrite the expected hash to turn it green.
