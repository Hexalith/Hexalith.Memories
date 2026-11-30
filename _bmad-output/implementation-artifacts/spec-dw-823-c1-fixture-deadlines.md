---
title: 'Isolate scheduler-sensitive C1 fixture deadlines for DW-823'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Make the PG2 Git deadline, late Git query and command timeout fixtures reliable under host scheduling contention. Separate the fixture watchdog from the collector deadline and retain assertions for bounded refusal, no target access during Git refusal, and the final recheck outcomes. Preserve the collector's production deadlines and refusal rules.

</frozen-after-approval>

## Implementation Notes

- This is a test-only change with no applicable remediation runtime category or inherited epic acceptance claims.

- The PG2 fixture applies a 120-second watchdog to the entire capture. It reuses the C1.16 subprocess helper, which releases the fixture stall marker and reaps the isolated process group before returning. The synthetic stall has its own 180-second fail-safe.
- The Git checks pin a single five-second collector budget across stream and process waits. The timeout cases exercise live-parent and inherited-pipe stalls and verify the fault was armed, the collector refused it, and no target or evidence was touched.
- The metadata timeout test uses a five-second command timeout and checks the failed receipt against the fake kubectl invocation. The late Git query test confirms the fixture mutation ran and checks the existing final recheck dispositions.
- Five focused PG2 and C1.16 tests passed. These included descendant cleanup after watchdog expiry and interruption, and normal sequential command completion.

## Review Triage Log

- Medium, patched. The Git test verifies the shared five-second deadline policy and both wait sites independently of the fixture watchdog. Real stalled subprocesses still have to produce the collector timeout receipt.
- Medium, patched. Ordinary completion releases the stall sentinel and reaps adopted children. Only an unreaped leader's group may receive a termination signal.
- Low, patched. A separate stall failsafe ends the synthetic process after abrupt external interruption.
- Refuted. The existing mock kubectl launcher already requires POSIX shell execution.
- Five focused cases passed, including the C1.16 cleanup and sequential-deadline checks. A separate normal-completion check confirmed the fixture reaped its adopted child before returning.
