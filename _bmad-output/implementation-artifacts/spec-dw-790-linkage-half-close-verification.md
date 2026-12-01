---
title: 'Verify the C1.16 linkage probe half-close for DW-790'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Determine whether the canonical C1.16 linkage probe cancels a real Dapr state read when BusyBox closes its write side at the end of the request. Replay the collector's generated strong GET against a disposable Dapr and PostgreSQL state store, using the same request over a connection held open as the control.

Given a synthetic absent key and a database lock delaying its read, when the two clients send the same authenticated request, then the fixture demonstrates the current transport's result and the response received by the connection-preserving client.

</frozen-after-approval>

## Implementation Notes

- Run `bash tests/tooling/access_telemetry_c1/check-linkage-transport.sh` with PowerShell, Python, the local Docker daemon and `run-with-temp`. The check extracts `Get-LinkageHttpProbe` from the current collector without invoking the collector. Only the socket handling changes between requests. The sidecar and PostgreSQL use the qualification deployment's immutable Dapr 1.18.1 and PostgreSQL 18.6 images. The client uses BusyBox 1.37.0 from the pinned Alpine runtime image.
- The original command returned HTTP 500 `ERR_STATE_GET` with `context canceled`. Cancellation can occur before PostgreSQL sees a SELECT. The `nc -e` control received an empty HTTP 204 after PostgreSQL reported its waiting read lock. The state table stayed empty.
- The fixture uses synthetic input and a private Docker network. Future canonical collector correction or retirement remains under the separately scoped Story 27.4 follow-up. Live C1.16 evidence still requires the approved target and capture window.

## Review Triage Log

- Patched fixture cleanup. PostgreSQL uses a temporary filesystem for its data directory, so the run creates no anonymous database volume. The fixture removes its containers and network.
- Patched lock synchronization. The fixture holds the database lock until PostgreSQL reports the control's waiting query, then commits through the open `psql` session. The session has an idle transaction timeout as a backstop.
- The normal replay and a replay with control dispatch delayed by 2.2 seconds both passed. An injected control failure produced a bounded timeout. Docker inspection confirmed a temporary database mount and no attached volume. Both scenarios removed their containers and networks. Bash syntax and whitespace checks passed.
- Clarified the two results. PostgreSQL lock-wait evidence applies to the control. The original command's response establishes cancellation at the Dapr request boundary.
- Record DW-790 as verified in the deferred-work ledger. The separate permanent transport follow-up retains its own review and live capture requirements.
