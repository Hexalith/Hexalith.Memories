---
title: 'Validate the C1.15 selected Pod schema for DW-817'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

C1.15 can filter out a malformed selected Pod before checking its phase and identity. Validate the Kubernetes phase and typed name and UID for each selected Pod on both reads, including non-Running siblings. Keep accepting valid Pending siblings and keep the capture tied to the Running Pods.

</frozen-after-approval>

## Implementation Notes

- The defect is in Pod selection in `tools/verify-access-telemetry-c1.ps1`. Evidence comes from the legacy and PG2 C1.15 fixtures under `tests/tooling/access_telemetry_c1/`.
- The evidence collector is read-only. The remediation checklist has no applicable dispatch, cleanup, or rollback category.
- Both profiles refused malformed selected phase, name, and UID values on discovery and recheck. A well-formed Pending sibling with no container or condition arrays did not enter the observed results.

## Review Triage Log

- Medium, patched. Anchored phase validation and ordinal property lookup reject culturally equivalent phases and alternate JSON key spellings. Both focused regressions passed.
- Medium, patched. The retained inspector accepts minimal Pending frames in current captures. Historical exact-command receipts retain their original rules. The producer-to-inspector regression and all 39 retained-reader tests passed.
- Low, deliberate. Malformed initial Running identities no longer receive a positive source projection. Their validated command receipts remain available in the blocked capture.
