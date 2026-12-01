---
title: 'Verify Story 9.1 ingestion replay under Story 9.2'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

DW-279 needs durable execution evidence for the documented replay failure when an in-flight Story 9.1 event-ingestion workflow reaches a worker running the Story 9.2 orchestration. Build both committed orchestration sources in focused workers, let the old worker write the history to an isolated Dapr runtime, and test replacement with the same and changed orchestration. Verify that only the changed orchestration fails with the activity mismatch described in the deployment runbook.

</frozen-after-approval>

## Implementation Notes

- The harness reconstructs the exact committed Story 9.1 workflow and contracts from `1a7ddf8909970b2e656224d28962cbb07196052a` and the completed Story 9.2 workflow and contracts from `f86eef1fcba5d51eda1c6ab33c2191adac3efaec`. Both isolated workers use Dapr Workflow SDK 1.17.6. Their synthetic activities keep only benign inputs and outputs, and NuGet audit stays enabled.
- Dapr 1.19.1 persisted 29 events in Redis before each worker replacement. The fresh 9.2 control completed both natural-language activities and reported `Indexed`. The 9.1 control resumed the original history and completed.
- The raw Dapr gRPC history identified `IndexSyntacticActivity`, `IndexSemanticActivity`, and `IndexGraphActivity` as operations 8, 9, and 10. The sidecar repeatedly refused the 9.2 replacement's turn at operation 9 after the worker swap. The instance remained `Running`, and the ordered scheduled events and SHA-256 of every serialized protobuf event in the original prefix matched. No new natural-language activity ran. Restoring the 9.1 worker completed the same instance and preserved the original prefix.
- Updated `docs/dev/eventstore-integration.md` with the durable status, reproduction prerequisites, and verification of operator drain. The run exercises the two historical orchestrations on the current repository-pinned local sidecar. Production topology qualification and verification of other historical replay boundaries remain separate.
- `run-with-temp python3 tests/tooling/workflow-replay-9-2/verify.py` passed all three live replay cases. Both focused builds reported zero warnings and errors. A local cleanup smoke check verified that SIGTERM reaped an owned child and removed the owned Redis container, and that Docker startup timeout selected the unique owned container name for cleanup.

## Review Triage Log

- Medium, patched. The public workflow client dropped activity names and payloads. The same pinned SDK's generated gRPC client returns the complete protobuf events, allowing the fixture to bind operation 9 to `IndexSemanticActivity` and compare the full serialized event contents.
- Medium, patched. The replacement worker now demonstrates a successful fresh Story 9.2 run with the same activity registrations as the incompatible replay.
- Medium, patched. The runbook gives fixture prerequisites, requires a verified drain, and records the startup gate's five-minute fail-open outcome.
- Low, patched. Refusal matching reads sidecar log bytes written after the held worker stopped and before recovery.
- Medium, patched. SIGTERM unwinds both resource scopes, and a timed-out Docker startup still cleans up by the unique requested container name.
- Docker Desktop twice failed to forward a host-selected port before Dapr startup. Docker now assigns the Redis and Placement loopback ports. The final live run passed all three scenarios.
