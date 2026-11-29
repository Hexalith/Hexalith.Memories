---
title: 'Enforce the external release version floor (DW-801)'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

At the ordinary release destination check, existing exact-version absence is insufficient when a newer stable version is already present. Call the approved Builds helper’s version-observation and floor validation for the same full ten-package/five-image set, preserve the exact-absence gate, and show with isolated fixtures that a higher external stable version or unreadable inventory refuses publication while an eligible version passes. Keep external checks read-only.

</frozen-after-approval>

## Implementation Notes

- The existing preflight and terminal prepare call sites now prove the external version floor before probing exact destination absence. The approved Builds helper at `aebabdadadffa108801992253c7910f37437b115` enumerates GitHub releases and tags, all ten NuGet package indexes and all five registry tag inventories. The wrapper accepts stable candidates, as required by the same helper already used before publication.
- The focused regression uses the real pinned version helpers with offline observations. The baseline incorrectly accepted a candidate with a newer stable NuGet version, a newer stable registry tag and an unreadable registry inventory. After the change these conditions refuse, while a candidate newer than all observed stable versions still runs all 15 exact absence probes.
- `run-with-temp python3 -B -m unittest discover -s tests/tooling/release_dispatch -p '*_test.py' -v` passed all 12 tests. The same discovery command with `-k requires_readable_version` reproduced all three expected baseline failures before applying the fix.

## Review Triage Log

- Medium, patched. The PowerShell failure now names both the external version floor and exact absence. All four focused destination-preflight tests passed.
- Low, patched. The floor fixture passes an absolute package manifest path and adds higher GitHub release and tag versions plus unavailable GitHub inventory. The reviewed fixture passed from a disposable working directory.
