---
title: 'Verify Data Protection on the deployed read-only filesystem for DW-553'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Verify that the existing Data Protection consumer can issue and decode scoped inventory cursors with the Kubernetes Server's non-root, read-only filesystem configuration. Keep the fixture on the real Linux runtime and current cursor registration. Report backend and cross-replica behavior relevant to operators, including any warning or fail-closed result.

Given a read-only non-root container with only the deployment's writable temporary directory, when the Server's cursor provider protects and reads its first continuation, then the fixture demonstrates the result and fails if disk assumptions prevent it. Given a cursor presented outside its tenant or scope, then the fixture must show refusal.

</frozen-after-approval>

## Implementation Notes

- The verifier loads the current Server composition root and resolves its ASP.NET Core Data Protection provider and EventStore cursor codec. It exercises the same query type and tenant, source, and version scope as `SourceInventoryStore`. HTTP startup and backend connectivity are outside this fixture.
- `bash tests/tooling/read-only-data-protection/verify.sh` passed. It published the probe in Release with the pinned packages and ran two isolated containers on `mcr.microsoft.com/dotnet/aspnet:11.0-alpine@sha256:d39b72ad1534fa0faf52b488bffb0762df7ba269d120f0338713d4dda2a41bf5`. The process was UID/GID 1654 with read-only root and writable `/tmp`. Each process reported an ephemeral in-memory repository and no XML encryptor, issued a continuation, and read it back in the original scope. Neither process wrote key XML. The three foreign scopes each returned `wrong-scope` with no position.
- A fresh process rejected the earlier process's cursor with `tamper-or-key-rotation`. The deployment runbook records the Server inventory route's `409 INVENTORY_INCOMPLETE` handling and the remaining cross-process key custody decision.
- The source-reference Debug build and all 20 tests across `DeploymentConfigurationContractTests`, `AccessTelemetryOperationsContractTests`, and `OperationalRunbookSetTests` passed in the temporary workspace.
- The review follow-up documented and checked the `run-with-temp` prerequisite, and made both containers' lack of an XML encryptor an asserted warning. The `409 INVENTORY_INCOMPLETE` mapping was confirmed in `SourceInventoryEndpoints`. The two-container probe, Bash syntax check, and `git diff --check` passed after these changes.

## Review Triage Log

- Patched the probe launcher and runbook to verify and document the run-with-temp prerequisite.
- Patched the two-container verification to assert the observed no-XML-encryptor warning.
- The live probe covers the actual registration and codec; the runbook identifies the source evidence for the HTTP error mapping.
