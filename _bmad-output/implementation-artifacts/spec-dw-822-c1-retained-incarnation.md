---
title: 'Verify retained C1.15 container incarnation for DW-822'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Independently validate lifecycle and daprd container identity and restart counts from retained C1.15 Pod streams and compare both reads. Retain compatibility with historical captures that lack those markers, and refuse missing, malformed or inconsistent current markers with constant diagnostics.

</frozen-after-approval>

## Implementation Notes

- This is a read-only evidence-verification change with no applicable remediation runtime category or inherited epic acceptance claims.
- Both fixed-loopback command generations require typed `containerID` and `restartCount` for the lifecycle and daprd containers in each Running Pod. The independent reader compares both markers across the initial and final reads alongside the existing stable identity fields.
- Original and bounded wget declarations allow a marker pair to be absent from both reads. Valid pairs, when present, are checked on each read and must agree. Packet fields and receipt hashing follow the existing contract.
- The focused retained-stream suite passed 42 tests, including a PowerShell producer round trip and both historical declaration generations. The pre-change regression accepted a changed marker in a rehashed fixture.
- Verification ran with `run-with-temp env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p test_capture_streams.py`.

## Review Triage Log

- Medium, patched. The contract records the bounded wget history and explains that absent markers supply no incarnation continuity proof. Matching exact command declarations cannot distinguish revisions that emitted identical commands.
- Medium, patched. First and later Pods exercise both current and historical marker drift, including changes between two complete historical pairs.
- All 42 focused retained-stream tests passed after the review changes.
