---
title: 'Capture AppHost container removal evidence for DW-813'
type: 'chore'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Diagnose the unexpected removal of the integration fixture’s OpenBao, Redis and FalkorDB containers. Use retained evidence to verify any historical attribution. If attribution requires recurrence, provide fixture-scoped evidence that correlates Docker removal events with the owning Aspire topology and distinguishes a running fixture from teardown. Verify the correlation against a controlled removal in a disposable topology. Preserve test results and keep credentials out of the evidence.

</frozen-after-approval>

## Implementation Notes

- `AspireIngestionPipelineFixture.cs` starts and stops the topology, captures resource logs, and has a fixture-owned container cleanup path. Compare the existing ownership labels and DCP lifetime before changing the fixture.
- The November 29 unfiltered Release run first failed in `InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars`. The archived event log shows a Redis kill at 17:28:39.760665 UTC and destruction of OpenBao, FalkorDB, and Redis by 17:28:40.824648 UTC. All three Docker records carry creator PID 3380304. The event projection contains no request initiator or creator start label. A query of the current daemon for 17:27:30–17:30:00 UTC returned no retained container events. The following focused and full suite runs passed.
- Historical evidence remains in `artifacts/deferred-release-followups-20261129/openbao-docker-events.log` and `artifacts/deferred-release-followups-20261129/full-dotnet.log`. The recorded creator PID identifies the affected topology. The process that requested the removals remains undetermined.
- `AspireContainerRemovalTrace` uses the fixture’s FalkorDB volume and the DCP creator PID and start label to scope Docker events. Failure output combines bounded live events and recent daemon history. It reports controller identity at capture and liveness at report time, the AppHost stopping timestamp, and only allowlisted container fields. A diagnostic collection error preserves the original test failure.
- The change is confined to read-only integration test diagnostics. The remediation runtime checklist has no applicable dispatch, cleanup, or rollback category.

## Review Triage Log

- Low, outside the incident window. The trace covers every recovery assertion and read in the failing in-place restart test. Whole-suite capture would require a fixture-lifetime output path and evidence for additional failure sites.
- Medium, patched. A failure can race its removal event in the streaming process. Supplement the bounded stream with a bounded read of the daemon’s recent events when reporting a failure.
- Low, outside the incident evidence. The controller’s original identity is sampled at report time and the AppHost stopping event has its own timestamp. Exact controller exit chronology would need a direct process-exit observation and is only relevant when the controller has already exited at report time.
- Low, verified in separate observations. A controlled Docker removal tests creator identity filters and the AppHost state boundary. Live Aspire checks independently confirm that concurrent controllers have distinct creator PID and start labels. The live OpenBao recovery checks the runtime wiring.
- Medium, patched. Report the outcomes of owner lookup and event collection with constant diagnostic messages so unavailable evidence is distinguishable from an empty event history.
- Low, patched. The implementation notes identify the archived run, incident times, and attribution limit.

## Verification

- The focused Release integration project build in a disposable checkout finished with zero warnings and errors. The xUnit fixture and diagnostics classes passed all 70 tests, including a controlled Docker removal and a foreign container with a matching creator PID and different start label.
