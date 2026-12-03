---
title: 'Build the DW-787 overlay requalification candidate'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
baseline_commit: '8ad4d436235369db1f4bb2c6b3d4a82fdf911a38'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Base and Qualification still lack the sidecar pin and built-in store deny scopes proved in Production. Build a reviewable Kustomize source patch for PG-ONPREM-2 requalification. Keep it outside active manifests until a separately approved qualification and adoption. Do not edit the canonical PG2 hashes, evidence, or manifests and do not contact a cluster.

Given the current deployment tree copied to scratch, when the candidate patch is applied and rendered, then Base and Qualification have the exact Dapr 1.19.2 pin and deny-only scopes for all four workloads, the previously identified residue grants are removed with fail-closed name checks, and telemetry bootstrap grants, scopes, replicas, and every other resource field are preserved. Production must render byte-identically. Given changes to grant ordering, rendering the candidate must fail rather than removing an unrelated grant.

</frozen-after-approval>

## Implementation Notes

- Candidate and tests are a standalone offline slice, not a sprint story. The exact-byte adoption record is historical-reference-only. The Production patch is a current narrow pattern verified on the existing render. PG2 field evidence and the live apply gate remain separate. The remediation runtime checklist does not apply to offline Kustomize rendering.

- Delivered `dw-787-overlay-candidate.patch` and `dw-787-verify-overlay-candidate.py`. The patch moves the common hardening into prospective Base, removes duplication from prospective Production, and reindexes only the Production-specific telemetry bootstrap removal. No live manifest changed.
- `run-with-temp python3 _bmad-output/implementation-artifacts/dw-787-verify-overlay-candidate.py -v` passed four tests on kubectl v1.36.1 / Kustomize v5.8.1. The candidate changed exactly ten objects in Base and Qualification, refused displaced grant entries, and preserved the actual Production render byte for byte. Render SHA-256 values were Base `04839f363542c3f8f410a4f6b64966116dbb6632c9a0ded0faf4b9f04d28a86d`, Qualification `b89cfc77d29b14f459f04bf9894a7fa78fab7f258f0cb9cd4b2d9666f9efd2e9` and Production `6a8cede0f438b79de863057f585171cec51e1ed8f003a82b4dd92ac3543b2c65`.
- The existing PG2 guard, `run-with-temp env PYTHONDONTWRITEBYTECODE=1 PYTHONPATH=tools python3 -c 'from verify_access_telemetry_lifecycle import validate_current_profile_inputs; validate_current_profile_inputs()'`, exited 1 on the unchanged tree with `approved PG-ONPREM-2 input drifted: deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml`. The owner must resolve existing drift and approve successor inputs. The separate physical evidence reporter still pins 1.18.1 and the functional-target helper overrides workloads back to it. Do not use either unchanged to qualify 1.19.2 or infer control-plane equivalence. No live qualification is claimed.

## Review Triage Log

- **Medium, patched in evidence.** The Production Kustomization is a hash-bound input even when its render is unchanged. Record source-identity limits and successor approval above, without weakening PG2.
- **Medium, patched in evidence.** Reporter and functional-target runtime do not follow the candidate pin. Identify both as prerequisites, not as 1.19.2 evidence.
- **Medium, patched.** Displace each guarded grant independently, including the Production-only bootstrap guard.
- **Medium, patched.** Materialize the exact spec baseline for both renders and record tool versions and render digests.
- **Medium, patched.** Check actual Kubernetes references to residue names while allowing Dapr keys routed through OpenBao. Prove the direct Kubernetes reference is detected. Live consumers and bootstrap still require review.
- **Medium, patched.** A synthetic CRLF checkout made Git reject the patch against LF manifests. Pin this executable patch to LF.
