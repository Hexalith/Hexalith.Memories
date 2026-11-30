---
title: 'Verify C1.16 backend collector container incarnation for DW-816'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

The C1.16 component and backend collector compares Pod UID and container image digest before and after capture. It can accept a restarted lifecycle container, sidecar or PostgreSQL container with the same image. Require typed incarnation markers to match, preserve the public evidence shape, and exercise refusal through the collector fixture.

</frozen-after-approval>

## Implementation Notes

- `Get-C1StablePods` and the recheck in `tools/access-telemetry-c1-component-backend.ps1` own this collector. The separate linkage collector already checks incarnation for its own observation.
- The evidence collector is read-only. The remediation checklist has no applicable dispatch, cleanup, or rollback category.
- C1.16 compares typed container IDs and restart counts for the lifecycle process, sidecar, and PostgreSQL. The observations still expose their existing fields.
- The baseline accepted all 12 change cases across both profiles. The patched collector refused those cases and passed 16 malformed-marker checks alongside repeated successful capture.

## Review Triage Log

- Medium, patched. The collector requires canonical JSON property spelling and a nonnegative Kubernetes int32 restart count. The focused fixture refused both alternate spellings and an out-of-range count.
