---
title: 'Prepare the inactive DW-787 successor reporter'
type: 'chore'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
baseline_commit: 'cf20b75ee0348597499a353509cd7945c6298b1b'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Prepare an offline-only patch for the Qualification physical-evidence reporter. Applied after the existing DW-787 candidate in scratch, it must replace the 1.18.1 sidecar pin with the candidate's exact Dapr 1.19.2 image index and set zero retries. A focused render check must prove that exactly those two Job fields change, the Job stays suspended with the same identity and privileges, and Production renders byte-identically.

Keep the reporter image and evidence placeholders, active manifests, current profile and historical inputs unchanged. This is not a successor profile, permission to run on a target, or qualification evidence. Do not contact a cluster or close DW-787.

</frozen-after-approval>

## Implementation Notes

- [Inactive reporter patch](dw-787-successor-reporter.patch) (LF-normalized SHA-256 `4cd53d31989338c0ce59550063b82c8db96d07d5b7d74245416a6dbe9894ee4c`) is an add-on to the archived [base overlay candidate](dw-787-overlay-candidate.patch), not a change to the checked-in reporter manifest. The prior [review packet](dw-787-successor-profile-review-packet.md) is historical reference only. The verifier follows the existing scratch render pattern, taking both the manifests and base overlay patch from the pinned Git revision.
- Run `run-with-temp python3 -B _bmad-output/implementation-artifacts/dw-787-verify-successor-reporter.py -v` from the repository root with Git, tar, Python and PyYAML, and kubectl. One check passed with kubectl v1.36.1 and Kustomize v5.8.1. It compares all rendered Qualification objects with the two intended Job field changes, thereby preserving the suspended state, app identity, configuration, ServiceAccount, workload security context and evidence placeholders. It also checks unchanged hardened Base bytes and byte-identical Production. Qualification SHA-256 changes from `b89cfc77d29b14f459f04bf9894a7fa78fab7f258f0cb9cd4b2d9666f9efd2e9` to `5d2375ac49dc8185bec208e0703239b17b19625471bd3fd270a47d3d573b2f4e`. Production remains `6a8cede0f438b79de863057f585171cec51e1ed8f003a82b4dd92ac3543b2c65`.
- For manual scratch inspection, after applying the archived base overlay patch to a throwaway copy of the baseline, run `sed 's/\r$//' "$repo/_bmad-output/implementation-artifacts/dw-787-successor-reporter.patch" | git -C "$scratch" apply -`. Here `$repo` is the repository root and `$scratch` is the throwaway copy. The verifier performs this normalization automatically.
- Platform `c5a38d0fe6621bf114c6d423b72660745161c40c` now supports the locked 1.19.2 runtime. Its [finite-campaign capacity validator](../../references/Hexalith.Platform/eng/helm-qualification/campaign_capacity.py) still requires seven workloads and its [current chart graph](../../references/Hexalith.Platform/eng/helm-qualification/chart/reference-graph.json) has eight (`application-graph-drifted`). The historical target helper and the current G4 functional-retention path still pin Dapr 1.18.1. The owner must resolve capacity or select a supported route, bind the actual reporter image and evidence payload, approve an exact successor profile, and separately authorize a target and window. The unchanged historical profile ID and evidence hash are not successor inputs. No cluster was contacted and no qualification is claimed.

## Review Triage Log

- Medium, patched. The verifier formerly passed without applying the base overlay. It now reads that patch from the pinned revision and matches the exact Dapr 1.19.2 digest on all four rendered Qualification Deployments before analyzing the Job. Omitting the overlay fails the pin check.
- Medium, patched. Dictionary equality admitted boolean `false` as integer `0`. The rendered object comparison now preserves scalar types. Disposable mutations with `1` and `false` both fail the render assertion even when their scratch patch digests are rebound.
- Medium, patched. A source change with no render effect could pass. The verifier now checks the LF-normalized reporter patch digest. Appending an unreferenced file to the patch fails that check.
- Low, patched. A CRLF checkout could defeat direct `git apply`. The verifier normalizes it and the handoff documents the equivalent manual scratch command. The CRLF replay passed.
