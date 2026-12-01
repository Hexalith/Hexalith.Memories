---
title: 'Verify simultaneous ingestion counters for DW-561'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Verify that the authenticated public case-status route and the persisted case-ingestion counter actor report one queued, two extracting, and three embedding workflows for the same case. Hold six real ingestion workflows with fixture-controlled release signals at those stages, then release them and verify that each produces an indexed memory unit and that both counter surfaces return to zero.

</frozen-after-approval>

## Implementation Notes

- The isolated workflow worker reuses the server's production workflow and activity registrations. A fixture-only queued gate replaces the qualification pause, a loopback source holds two real fetches, and a fixture-local wrapper gates the three production embedding activity calls. Every stage transition runs the production counter activity against the Aspire-hosted actor.
- The test observes the workflow state, authenticated HTTP response, persisted actor state and per-workflow transition sequence while the barriers are closed. After release it checks terminal outcomes and the indexed projection.
- The production status reader prunes all six terminal in-flight records. The owned sidecar is reaped after the host stops, and the barriers release on both success and failure.
- Debug source-reference builds of the EventStore gateway and Memories IntegrationTests passed with zero warnings and errors. The isolated `dotnet exec` runner using `-class '*RetryFailureIntegrationTests' -showLiveOutput` passed both tests with zero errors, failures, or skips in 30.053 seconds. Its first live run also passed both tests in 27.624 seconds.

## Review Triage Log

- Medium, patched. Failure handling releases all gates and drains submitted workflow IDs while the worker and HTTP source remain available. It verifies the tenant and case on existing workflow inputs, waits for completion under a separate deadline, and terminates any owned workflow still active after the grace period. Diagnostics preserve the original assertion or timeout.
- Medium, patched. The embedding barrier counts distinct, expected Dapr instance IDs. Redelivery of an activity for the same workflow cannot open the barrier early.
- Medium, patched. Each held fetch supplies its first request's cancellation token. Both requests must still be active after the observations. The fixture's fetch budget covers the test and cleanup deadlines and controls the loopback HTTP client.
- Medium, patched. Shared Redis must contain each owned workflow's exact lookup and sorted-set membership during the hold. A terminal read through the production status reader must then remove both entries.
- Medium, patched. Each durable actor sequence reaches 5 for the six indexed units, and the final public case status reports six indexed units.
- Low, disposition recorded. Story 26.3 describes the historical skip. The deferred-work entry links the current validation.
- Post-review verification passed both Debug builds with zero warnings and errors and both live class cases with zero skips, failures, or errors in 31.058 seconds. The disposable-checkout attempt hit EventStore gateway source-reference errors. The same builds and test passed from the shared checkout with private build outputs under `run-with-temp`.
