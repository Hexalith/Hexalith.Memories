---
title: 'Preserve diagnostics for C1.15 command chronology refusals for DW-799'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

The C1.15 tooling fixture has intermittently refused a packet with overlapping command timestamps, then discarded the temporary packet. Preserve the failing command intervals and safe host clock measurements on any recurrence. Verify the diagnostic with a controlled refusal and keep strict chronology validation.

</frozen-after-approval>

## Implementation Notes

- `tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py` produces and inspects disposable PG2 packets. `tools/access_telemetry_c1_interchange.py` enforces interval ordering.
- A monitored replay of both affected fixtures passed. During the replay, host realtime stepped backward by 739,425 ns while monotonic time advanced by 1,099,108 ns. This supports collecting both clocks when a fixture refuses a packet. The historical failing intervals were unavailable.
- The remediation checklist has no applicable dispatch, cleanup, or rollback category. The change concerns test-only diagnostics.

## Review Triage Log

- Medium, patched. The clock sampler preserves bounded pairs for backward steps and substantial realtime lag relative to monotonic time. The source-receipt fixture uses the diagnostic alongside the two earlier failures.
- Medium, patched. The controlled overlap crosses the source and target command ledgers and asserts both appear in the diagnostic. Both readers retained their strict refusal. All four focused tests passed.
