---
title: 'Verify C1.15 container incarnation for DW-815'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

C1.15 can observe a restarted lifecycle container or sidecar as stable when the Pod UID and image digest stay the same. Require typed incarnation markers to agree between selection and recheck in both supported profiles. A changed or malformed marker refuses the observation with a constant diagnostic.

</frozen-after-approval>

## Implementation Notes

- `tools/verify-access-telemetry-c1.ps1` owns C1.15 selection and recheck. Its PG2 identity projection and PG1 checks both have synthetic coverage under `tests/tooling/access_telemetry_c1/`.
- The evidence collector is read-only. The remediation checklist has no applicable dispatch, cleanup, or rollback category.
- Container IDs and restart counts are validated for every Running Pod before any exec. The recheck compares both markers for each required container. The packet still uses its existing public observation fields.
- The baseline accepted all 16 changed or malformed marker combinations. Four focused test methods passed after the change, including refusal before exec for a malformed second Pod in both profiles and strict reading of a retained PG2 packet.

## Review Triage Log

- Medium, patched. The collector now requires canonical JSON property spelling as well as typed marker values. The focused case-spelling regression passed.
- Medium, deferred. Independent retained-stream inspection follows its existing narrower comparison contract. It does not yet compare container incarnation using the retained raw streams.
