---
title: 'Scope local AppHost Dapr tokens to their consumers for DW-249'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Keep the standalone Memories AppHost's documented Dapr token inputs and explicit mode semantics. Prevent the AppHost from putting these credentials into the ambient environment of DCP or unrelated resources. Bind only the intended Dapr-enabled application processes and their sidecars. Keep the token values out of logs and user-visible diagnostics. Do not change deployed manifests or production token policy.

Given legacy standalone environment input, enabled mode must continue delivering both tokens to the intended resources while the AppHost's child launches do not inherit them as defaults. Disabled and invalid input retain their existing behavior without forwarding unused credentials. In-process integration fixtures must own their test tokens, pass them explicitly to intended consumers, and verify missing, wrong, and valid authentication without modifying their process-wide token environment.

</frozen-after-approval>

## Implementation Notes

- The dedicated AppHost captures the existing environment pair and removes both credentials and their internal configuration aliases before creating the Aspire builder. Hosted tests reject ambient credential names and accept the scoped pair only from their in-memory configuration. Neither path writes credential values back to the process environment.
- Aspire Hosting 17.0.0 copies the AppHost's ambient variables into DCP before resource callbacks run. The pinned Toolkit's `DaprDistributedApplicationLifecycleHook` copies `EnvironmentCallbackAnnotation` from the Dapr model to the generated CLI executable. Dapr CLI 1.19.1 passes that scoped environment to `daprd`. Secret parameter references now cover the five existing Dapr application resources and their associated sidecars without changing deployment manifests. See the [tagged Dapr CLI start path](https://github.com/dapr/cli/blob/v1.19.1/cmd/run.go).
- The fixture owns a disposable pair and supplies tokens explicitly to HTTP, workflow and actor clients, including the linked Nightly event and CLI helpers. Direct credential-bearing HTTP clients do not follow redirects, and fixture diagnostics redact both Dapr environment variable names. Tests that invoke the public CLI end-to-end retain their existing token-free lane because the CLI bearer interface has no separate application-token credential.
- `run-with-temp dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --no-restore -m:1` passed with zero warnings and zero errors. The affected configuration, exact-value model and fixture classes passed 108/108 using the Debug xUnit assembly's `-class` selector.
- The first scheduled seven-method enabled run started authenticated Dapr HTTP listeners but had zero test-body executions. The shared DW-665 listener reader rejected Aspire's native numeric line index and timestamp wrapper, so fixture startup timed out before the selected tests. The DW-665 patch added the observed framing as an anchored parser case before the rerun.
- After rebuilding Debug, the same enabled `dotnet exec` run passed **7/7**, with zero errors or skips, in 105.875 seconds. The command used `DAPR_API_TOKEN_MODE=enabled` with both credential variables removed, then selected these tests with xUnit `-method` (using the `Hexalith.Memories.IntegrationTests.` namespace prefix and `TenantContextEnforcementIntegrationTests.Dapr*` for the first two):

  - `Tenants.TenantContextEnforcementIntegrationTests.DaprSidecar_RequestWithoutApiToken_IsRejected`
  - `Tenants.TenantContextEnforcementIntegrationTests.DaprApplication_ProtectedRequest_EnforcesConfiguredAppToken`
  - `Ingestion.RetryFailureIntegrationTests.CounterActor_TracksConcurrentInflightWorkflows`
  - `Mcp.McpServerIntegrationTests.CallSearchMemory_EndToEnd_ExecutesAcrossDaprHop`
  - `Fixtures.OpenBaoTopologyIntegrationTests.InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars`
  - `Cli.CliTenantListIntegrationTests.ListTenantsAsync_AfterProvisioning_ReturnsCreatedTenant`
  - `Telemetry.AuditLogStreamIntegrationTests.CaseAccessOperation_EmitsOneAuditEvent_WithAC4Schema`

  Both Dapr trust boundaries refused absent and wrong credentials and accepted the matching credential. The application regression also checked the resulting tenant's persisted Redis value. The other cases covered the real same-port sidecar restart, real MCP service invocation, the separate actor worker and direct test clients. The redacted run log is `TestResults/dw-249/enabled-integration-recheck.log`.
- A disposable .NET 11 executable linked the actual `DaprApiTokenConfiguration.cs` and invoked its standalone capture using the real process environment. In enabled and disabled runs, the selection exactly matched the expected active pair or nulls, and an actual child process reported only the resulting booleans. Both legacy keys and the double-underscore and literal-colon aliases were absent, while an unrelated value remained present. This independently exercises the same environment source copied by the pinned DCP launcher. See `TestResults/dw-249/standalone-process-control.log`.
- The exact-path `aspire start --isolated --no-build --non-interactive` probe returned exit 0 and a distinct AppHost PID. The ordinary startup output and that instance's AppHost log contained none of the synthetic input values. The probe did not observe a DCP descendant and does not qualify standalone topology health or assert live DCP isolation from that run. It stopped only its newly launched PID with `aspire stop --pid <owned-pid> --apphost <exact-project> --non-interactive`, leaving the preexisting AppHost untouched. The production-linked child control and the separately routed dynamic-port proof are the executed isolation and authentication checks. See `TestResults/dw-249/standalone-scope.log`.
- Secret parameters follow Aspire's normal masking. An authenticated local dashboard operator's explicit reveal of a resource's environment remains the existing Aspire trust boundary. No claim is made that an authorized operator cannot inspect the process environment.
- Final Release solution build (`dotnet build Hexalith.Memories.slnx --configuration Release --no-restore -m:1`) passed with zero warnings and errors. The three final Release model/fixture classes passed 111 cases and the affected CLI search and EventStore Nightly Release validation passed three live cases, without skips.

## Review Triage Log

- Blocked fallback and alias issues patched. The fixture accepts its in-memory settings only and rejects ambient raw and normalized aliases. Its token-mode tests no longer fall back silently to disabled behavior and the model checks exact parameter values.
- Missing credential clients patched. The actor barrier worker and direct application clients use fixture-owned tokens. Two compile errors found by the solution build identified stale nightly static calls. All nightly consumers were migrated and three focused Nightly checks passed in Release.
- Generated executable routing verified with real sidecar requests and a real MCP-to-Dapr invocation. Scratch process controls verify inheritance after capture. The isolated standalone CLI startup emitted no synthetic values but did not prove standalone topology health.
- Credential relay mitigation verified at the relevant callers. Redirects are off for authenticated fixture HTTP clients, and each actual call uses its loopback resource origin. The review did not identify a cross-origin caller.
- Aspire dashboard access is unchanged. Ordinary diagnostics are redacted and the existing explicit authenticated reveal remains outside the process inheritance guarantee.

## File Scope

Allowed files for this story:

- `CONTRIBUTING.md`
- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-249-scope-local-dapr-tokens.md`
- `src/Hexalith.Memories.AppHost/DaprApiTokenConfiguration.cs`
- `src/Hexalith.Memories.AppHost/Program.cs`
- `tests/Hexalith.Memories.Integration.NightlyTests/Cli/CliSearchIntegrationTests.Nightly.cs`
- `tests/Hexalith.Memories.Integration.NightlyTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.Nightly.cs`
- `tests/Hexalith.Memories.IntegrationTests/Cli/CliTenantListIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AppHostDaprComponentReferenceTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixtureTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/CounterStageBarrierWorker.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/DaprApiTokenConfigurationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryFailureIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Telemetry/AuditLogStreamIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs`
