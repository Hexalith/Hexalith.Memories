---
title: 'Require typed C1.15 legacy Pod identity fields for DW-819'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Legacy C1.15 can coerce malformed Pod fields such as singleton-array labels and image IDs into matching strings. Read the raw fields and require their expected scalar types before comparing identity on both reads. Keep valid legacy string values and packet fields compatible.

</frozen-after-approval>

## Implementation Notes

- `tools/verify-access-telemetry-c1.ps1` owns legacy running Pod comparisons and the PG2 path already checks raw label, readiness, container name, and image types. DW-817 owns common phase, name, and UID validation.
- The evidence collector is read-only. The remediation checklist has no applicable dispatch, cleanup, or rollback category.
- The legacy fixture accepted all 14 scalar substitutions before the change. Both reads now refuse them. Healthy PG1 and independently inspected PG2 fixtures passed.

## Review Triage Log

- Medium, patched. PowerShell can read scalar members through a singleton array. Both reads now require an object label map and an array of condition objects before accessing members. The expanded fixture passed all 18 malformed cases.
