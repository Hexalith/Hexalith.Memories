---
title: 'Enforce Dapr application tokens in Qualification'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

The Epic 27 retrospective item 62 follow-up records that Qualification workloads receive both Dapr token secrets but can start with empty token values and honor the in-memory application-token override. Apply the existing Production token requirements to Qualification, keeping the override available for local test hosts.

Given either Dapr token is missing or blank, when a Qualification host starts with the shared Service Defaults, then startup reports the missing input. Given both tokens are present and an application-token override holds a value, when the host starts, then startup identifies the configuration key without printing the value. Given Qualification middleware runs without the startup validator, when a request supplies an override value instead of the process token, then the request receives 401.

</frozen-after-approval>

## Implementation Notes

- The shared middleware and startup validator use one environment predicate for Production and Qualification. The validator reports missing or blank inputs and refuses either an empty or a non-empty override. Middleware instances use the process application token in both deployment environments. Local test hosts retain the configuration override.
- Server, AccessTelemetry, and Clock render as Qualification and inherit required Secret references for both Dapr tokens. MCP renders as Production. All four programs register the shared validator through `AddServiceDefaults` and install the token middleware. The existing manifests already meet the new Qualification startup rule.
- The isolated AppHost reached a healthy `memories` resource in 36.4 seconds at baseline and stopped successfully.
- Built the Server, AccessTelemetry, and MCP test projects with `dotnet build <project> -c Debug -m:1 --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true` under `run-with-temp`. All three builds passed with zero warnings and errors. The test runner locates repository-relative fixtures through links in the disposable directory. The AccessTelemetry build used `"$TMPDIR/build/artifacts"` to match its fixture's relative path.
- Direct xUnit execution with `DiffEngine_Disabled=true dotnet <test-assembly> -class <pattern>` passed 93 Server, 31 AccessTelemetry, and 13 MCP cases with zero failures or skips. The selected classes were `DaprTokenStartupValidatorTests`, `DaprApplicationTokenMiddlewareTests`, `AccessTelemetryQualificationWorkloadTests`, `DeploymentConfigurationContractTests`, `ProductionDeploymentArtifactsTests`, `ClockSigningReadinessHealthCheckTests`, `ClockAttestationCheckpointTests`, `PhysicalReclamationEvidenceEndpointTests`, `McpEndpointChallengeBodyTests`, `McpEndpointAllowAnonymousPathsTests`, and `McpCompositionRootTests`.
- Verification used in-memory hosts and a local Kustomize render. The Qualification overlay was not applied.

## Review Triage Log

- Medium, patched. Standalone Qualification middleware previously passed requests when the process token was absent or blank. Protected requests now receive 401 for both values, with or without a supplied header. Probe routes remain reachable. Production startup still requires both tokens through the registered validator.
- Medium, patched. Environment references alone did not establish the sidecar configuration. The rendered overlay check asserts sidecar injection, matching token annotations and required Secret references, and the absence of inline token values.
- Medium, patched. A direct validator call did not prove host startup refusal. The regression starts a WebApplication with the registered Service Defaults and checks missing and blank values for each token.
- Low, patched. The token instructions appeared in a Production-specific section. The runbook gives both overlay namespaces and the required Secret key in a dedicated authentication section.

The post-review Debug builds used `--artifacts-path "$TMPDIR/build/artifacts"` and the same test class filters listed above. All 102 Server, 31 AccessTelemetry, and 13 MCP cases passed with zero failures or skips. All three builds passed with zero warnings and errors.
