---
title: 'Restore the remaining Epic 30 release constraints'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

DW-811 restores the remaining release constraints omitted from the Epic 30 context.
Given the current epics, release runbook and coverage inventory, when a maintainer reads
the context, then it states the Zot authentication recheck and blocker disposition,
points to the owned runbook sections and names the current nine-project coverage lane.

</frozen-after-approval>

## Implementation Notes

- Compared the existing context with the dated Story 30.6 correction in the epics,
  the current runbook section headings and the nine paths in the coverage inventory.
  Verified all seven constraints named by the deferred item and all three runbook links.
- Release dispatch passed 12 tests and release cutover passed 34 tests.

## Review Triage Log

- Preserved the separately owned registry immutability and race-policy verification.
- Reconciled the adjacent DW-731 closure against the archived CI evidence.
