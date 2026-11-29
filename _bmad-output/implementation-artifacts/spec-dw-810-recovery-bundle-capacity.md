---
title: 'Measure release recovery bundle disk usage'
type: 'chore'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

DW-810 verifies recovery disk usage with a complete package and container set.
Given a bundle built through the release adapter, when recovery downloads, verifies,
extracts and materializes it in an isolated filesystem, then the runbook records the
measured stages and a verified insufficient-capacity outcome.

</frozen-after-approval>

## Implementation Notes

- Built ten packages, five single-RID deployment archives and five two-RID OCI
  archives from Memories `6772ab2903876c646f4a4db321ebfab35d2db8ba` and Builds
  `aebabdadadffa108801992253c7910f37437b115` using SDK 11.0.100.
- Used the recovery download, verification and OCI materialization helpers on private
  capacity-limited filesystems. The 4 GiB control reached 3,757,355,008 allocated bytes.
  The 2,561,744,896-byte filesystem accepted the download and refused recovery during
  metadata extraction. The failed summary recorded zero destination writes, the
  extraction was cleaned, and the retained bundle digest matched its receipt.
- The measurements cover local recovery files. Hosted free space and Docker storage
  for health checks remain to be measured.

## Review Triage Log

- Patched the runbook to describe the test inputs, fixture boundaries, allocation
  measurement, and recovery stages.
- Patched the retry guidance to distinguish metadata failure from later stages and
  to budget the combined workspace, temporary extraction and Docker storage use on
  shared filesystems.
