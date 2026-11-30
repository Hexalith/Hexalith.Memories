---
title: 'Validate the C1.16 selected Pod schema for DW-818'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

The C1.16 component and backend collector accepts arbitrary alphabetic phases and checks name and UID after filtering Running Pods. Validate the phase and typed name and UID of every selected Pod before filtering on both reads. Accept well-formed Pending siblings without treating them as running evidence.

</frozen-after-approval>

## Implementation Notes

- `tools/access-telemetry-c1-component-backend.ps1` owns lifecycle and PostgreSQL Pod selection and recheck in C1.16. `tests/tooling/access_telemetry_c1/gate_c1_16_test.py` exercises this collector.
- The evidence collector is read-only. The remediation checklist has no applicable dispatch, cleanup, or rollback category.
- Four focused fixture methods passed, including 32 malformed sibling cases across both profiles and both reads. Two compatibility methods passed with the incarnation patch applied.

## Review Triage Log

- Medium, patched. Ordinal property checks reject incorrect phase, name, UID, and incarnation marker spelling. The wrong-key fixture passed.
- Medium, patched. The positive fixture compares both allowlisted hashes with a matching capture containing only Running Pods. The hashes agreed for each profile.
