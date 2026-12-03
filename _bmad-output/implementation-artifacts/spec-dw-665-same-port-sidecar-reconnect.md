---
title: 'Reconnect the integration fixture after a same-port Dapr restart for DW-665'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The OpenBao restart fixture can rebind the primary Dapr clients to the old listener after the new credential is issued and before the sidecar restarts. Track fresh listener occurrences from the exact primary sidecar so a restarted process triggers a reconnect even when its endpoint is unchanged. Preserve startup, already-recovered and changed-endpoint behavior, and avoid treating unrelated or malformed log messages as a restart.

Given a pre-restart primary listener on a retained port and a credential rotation, recovery must wait for the new primary listener and reconnect to it. If another primary listener starts on the same port before recovery is confirmed, recovery must use the latest listener. Verify both log-generation selection and the live same-port recovery with a persisted actor readback.

</frozen-after-approval>

## Implementation Notes

- OpenBao writes its credential-generation files before it restarts the dependent sidecars. The fixture now also requires a fresh, valid listen line for the exact primary sidecar from the restart log window. The captured occurrence index distinguishes repeated same-port restarts. Recovery checks the latest occurrence again after its readiness probes and does not accept a superseded generation.
- Startup and the full topology restart still use the existing endpoint resolver. The synthetic fixture regression covers old, malformed, auxiliary, repeated same-port, and changed-port evidence. The live restart test checks that the active endpoint appears in the restart window and reads the recovered tenant's persisted actor configuration.
- `run-with-temp dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -c Debug --no-restore -m:1` succeeded with zero warnings and errors. The built Debug assembly passed all 70 cases in `Hexalith.Memories.IntegrationTests.Fixtures.AspireIngestionPipelineFixtureTests` (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Fixtures.AspireIngestionPipelineFixtureTests`).
- Review hardening recognizes only the exact bare listener message or the exact message field in Dapr's structured log line. The final primary secret probe runs after auxiliary readiness and is bracketed by the bound listener's occurrence check, so a replacement on the same port invalidates the probe result and must be rebound and reprobed. The live test now requires the unchanged allocated URI, the exact new bound log occurrence and readback of nondefault fusion weights set on a separate tenant actor before the restart.
- Repeated the Debug integration-project build and focused fixture-class command above after review changes. The build again succeeded with zero warnings and errors, and all 77 fixture cases passed with no skips. The isolated live restart method remains a separate validation lane.
- An initial live attempt timed out during fixture startup before reaching the restart because Aspire adds a numbered timestamp prefix to the native Dapr log line. The listener matcher now accepts that exact wrapper as well as native logfmt and timestamp-only forms. A read-only pattern check matched all 79 real listener lines in retained diagnostics without emitting log contents.
- The combined Debug integration-project build passed with zero warnings and errors after the log-format correction. Re-running the fixture-class command passed all 80 cases with no skips. The isolated live restart rerun is tracked separately.
- The corrected live Debug selection with `DAPR_API_TOKEN_MODE=enabled` passed all seven tests with no skips. `InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars` proved a new primary listener on the original port, the exact bound log occurrence, and readback of nondefault actor weights after restart. The sanitized run log is `TestResults/dw-249/enabled-integration-recheck.log`.

## Review Triage Log

- Patched. A matching URI and a positive generation counter did not prove same-port restart. The live regression now requires reuse of the original port and verifies the exact post-restart listener bound by the client.
- Patched. Default actor configuration was not persisted-state evidence. The test stores distinct fusion weights before restart and requires exact readback.
- Patched. The fixture verifies the listener occurrence before and after the final primary readiness check. The regression inserts a replacement during that check and requires a fresh probe.
- Patched. Match the exact Dapr message, with optional native and numbered Aspire log envelopes. The first dynamic run exposed the numbered envelope, the fixture regression covers it, and the live rerun passed.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-665-same-port-sidecar-reconnect.md`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixtureTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.Fast.cs`
