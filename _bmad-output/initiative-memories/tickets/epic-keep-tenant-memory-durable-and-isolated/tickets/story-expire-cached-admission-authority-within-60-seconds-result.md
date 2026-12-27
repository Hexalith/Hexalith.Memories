---
title: "Expire cached admission authority within 60 seconds"
ticket: 43
status: built
interactive: true
review: "medium"
baseline_revision: "308dc8ab0a88e68e186660bd35fc0051d97fab59"
---

## File Scope

Allowed files for this story:

- `src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationEndpointFilter.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmissionMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalPrincipal.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionState.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `docs/operations/route-surface.md`
- `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/TrustedInternalAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/PubSubDeliveryAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/RetentionScenario.cs`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-27 | create-story | Adopt the phase ledger for ticket `34.43` at `308dc8ab0a88e68e186660bd35fc0051d97fab59`. Re-derived all four Epic AC Verification claims against live code (AD-5 line anchor drifted `119 -> 147`; prerequisite Stories 34.8, 34.41, 34.42, and 34.9 landed). | Baseline discovery (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo -class <Class> \| rg -c '^    Test method:'`): `AdmissionAuthorityFreshnessTests` `0` (new), `TrustedInternalAdmissionTests` `5`, `CommittedTenantAdmissionReaderTests` `6`, `PubSubDeliveryAdmissionTests` `2`, `OperatorIdentityArtifactLookupTests` `11`, `TenantProvisioningOperatorAuthorityTests` `23` (phase `+0`, cumulative `+0`). | matched 1/1 against `308dc8ab0a88e68e186660bd35fc0051d97fab59` (result artifact only) via `git diff --name-status --no-renames 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard`. |
| 2026-12-27 | dev-story | Added shared fail-closed `AdmissionAuthorityFreshness` guard enforcing `revocationMaxAgeSeconds = 60`, non-default change times, and monotonic clock evidence; hardened `DaprOperatorIdentityArtifactReader`, `OperatorIdentityArtifactLookupService`, `CommittedTenantAdmissionReader`, `TrustedInternalAdmission`, `TrustedInternalAdmissionMiddleware`, `PubSubDeliveryAdmission`, and `TenantLifecycleEndpoints` (`POST /api/v1/tenants`, `GET .../provision-status/...`, `PATCH .../grant`); updated `docs/operations/route-surface.md`; added unit and hosted HTTP verification in `AdmissionAuthorityFreshnessTests` and `CommittedTenantAdmissionReaderTests`. | Release discovery (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo -class <Class> \| rg -c '^    Test method:'`): `AdmissionAuthorityFreshnessTests` `0 -> 9` (`+9`), `CommittedTenantAdmissionReaderTests` `6 -> 7` (`+1`), `TrustedInternalAdmissionTests` `5 -> 5` (`+0`), `PubSubDeliveryAdmissionTests` `2 -> 2` (`+0`), `OperatorIdentityArtifactLookupTests` `11 -> 11` (`+0`), `TenantProvisioningOperatorAuthorityTests` `23 -> 23` (`+0`); phase `+10`, cumulative `+10`, external `+0`. Executed: 14 focused Debug classes 449/449 passed; 8 focused Release classes 230/230 passed. | matched 19/19 against `308dc8ab0a88e68e186660bd35fc0051d97fab59` (16 modified + 3 untracked, 0 exclusions) via `git diff --name-status --no-renames 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard`. |
| 2026-12-27 | code-review | Completed independent medium two-pass review (`f476ddd4-86cb-4355-9893-48411db8ad2c`) and patched all 3 confirmed findings (2 medium, 1 low) after reproducing each with a failing behavior test: blocked expired-workload fallback to delegated bearer claims in policy/middleware/filter and rechecked freshness before `CasesEndpoints` handler execution; added monotonic timestamp and last-observed wall-clock tracking in `DaprOperatorIdentityArtifactReader` against backward wall-clock steps; removed structural-only fallback in `OperatorIdentityArtifactLookupService` when `_timeProvider` is null and passed `Clock` in `RetentionScenario`. | Release discovery (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo -class <Class> \| rg -c '^    Test method:'`): `AdmissionAuthorityFreshnessTests` `9 -> 12` (`+3`), `CommittedTenantAdmissionReaderTests` `7 -> 7` (`+0`), `TrustedInternalAdmissionTests` `5 -> 5` (`+0`), `PubSubDeliveryAdmissionTests` `2 -> 2` (`+0`), `OperatorIdentityArtifactLookupTests` `11 -> 11` (`+0`), `TenantProvisioningOperatorAuthorityTests` `23 -> 23` (`+0`); phase `+3`, cumulative `+13`, external `+0`. Executed Release: 15 focused Server classes 460/460 passed; full `Server.Tests` 5,000/5,000 passed; `Contracts.Tests` 797/797 passed; `EventStore.Tests` 324/324 passed; `DomainService.Tests` 22/22 passed (6,143/6,143 total, 0 warnings, 0 errors). | matched 23/23 against `308dc8ab0a88e68e186660bd35fc0051d97fab59` (20 modified + 3 untracked, 0 exclusions) via `git diff --name-status --no-renames 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard`. |

## File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationEndpointFilter.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmissionMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalPrincipal.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionState.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/TrustedInternalAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/PubSubDeliveryAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/RetentionScenario.cs`

## Dev Notes

### Epic AC Verification

Verified 2026-12-27 against `main` at `308dc8ab0a88e68e186660bd35fc0051d97fab59` (admission/operator-artifact/tenant source unchanged from `da37f26308ffadf7b6d073424fa80dbaa9b89b8a`). Ticket file `tickets.toml` stays immutable during `built`; refreshing the stale `tickets.toml` anchors (`119 -> 147` and prerequisite status) belongs to review/PO acceptance.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :---- | :----------------- | :------- | :------ |
| `"revocationMaxAgeSeconds = 60"` at SPINE line 119 | Location/design | `grep -n -o -F 'revocationMaxAgeSeconds = 60' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | Present at line `147` (drifted +28 from historical line 119). Enforced in `OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds = 60` (`OperatorIdentityArtifact.cs:39`) and `AdmissionAuthorityFreshness.RequiredMaxAgeSeconds`. | `corrected` |
| `"long-running activities refresh authority or stop before it expires, and unavailable freshness proof fails closed"` at SPINE line 119 | Location/design | `grep -n -o -F 'long-running activities refresh authority or stop before it expires, and unavailable freshness proof fails closed' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | Present at line `147` (drifted +28 from historical line 119). In-flight durable work remains scoped to Stories 34.46–34.47. | `corrected` |
| `"The tenant status-read cache TTL defaults to 10 seconds and is clamped to 1–60 seconds"` | Source behavior/location | `sed -n '15p;37,38p' src/Hexalith.Memories.Server/Tenants/TenantReadCacheOptions.cs` | Line 15 `TenantStatusTtlSeconds = 10`, lines 37–38 `Math.Clamp(TenantStatusTtlSeconds, 1, 60)` match verbatim. Context only; Story 34.9 forbids using the status cache as authority. | `confirmed` |
| `"No grant or app-ID authority cache exists to bound yet"` | Existence/absence | `rg -n -i 'grant' src --type cs \| wc -l`; `rg -n -i -e 'callerAppId' -e 'caller-app-id' -e 'x-dapr' src --type cs` | Superseded by completed prerequisites 34.8, 34.41, 34.42, and 34.9: 485 `'grant'` matches in `src/`, `dapr-caller-app-id` at `TrustedInternalTransport.cs:21`, cached operator artifact in `DaprOperatorIdentityArtifactReader`, and live EventStore grant reads in `CommittedTenantAdmissionReader`. | `corrected` |

### Remediation Runtime Checklist

`remediation runtime checklist: not applicable — no Dapr workflow orchestration, child-workflow registration, shared-state cleanup/dedup, or migration/rollback surface touched.`

### Rulings

- `Ruling: Keep CommittedTenantAdmissionReader live-read (uncached) with observation-start and committed change-time freshness enforcement rather than adding a 60s tenant grant cache — AD-6 requires authoritative committed EventStore reads and Story 34.9 integration tests assert immediate refusal after PATCH /grant — cost if wrong: higher per-call EventStore read frequency until an explicitly invalidated cache is introduced.`
- `Ruling: Allow 1-second MaxEventClockSkew between EventStore event commit timestamps and Server observation time while rejecting default/sentinel or >1s future timestamps — matches Story 34.38 clock-skew policy for cross-node NTP jitter without weakening the 60s expiry ceiling — cost if wrong: deployments with >1s NTP skew between EventStore and Server fail closed until clocks resynchronize.`

## Verification & AC Proof

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| :--- | :------------------------- | :---------------------- | :-------------- |
| AC1 — Revoked allowlist stops admitting within 60s measured from published change time (not cache insertion), including established HTTP sessions and backward wall-clock steps | `DaprOperatorIdentityArtifactReader.cs:70-130,184-215,385-470`, `AdmissionAuthorityFreshness.cs:69-215`, `TrustedInternalAdmission.cs:36-119`, `TrustedInternalAdmissionMiddleware.cs:34-70`, `CasesEndpoints.cs:88-92` | `AllowlistRemoval_MeasuredFromPublishedChangeTime_NotCacheInsertion_DeniesEstablishedHttpSessionWithin60Seconds`, `BackwardWallClockStepWithinCachedWindow_ForcesReloadAndStopsSupersededAuthorityWithin60RealSeconds`, `OperatorIdentityArtifactLookupTests` | Cold fetch starts at `t=0s`, inserts at `t=20s` while rev2 publishes at `t=5s`; same established `HttpClient` denied (`403 TENANT_FORBIDDEN`, zero Redis calls) at `t=60s` (`55s` after publish, `40s` after insertion) and `t=66s`. Backward 30s NTP step at `t=55s` still forces reload and denies at `t=75s` real time. |
| AC1 — Committed grant removal stops admitting within 60s measured from committed change time (not cache insertion), including slow reads and stale observations | `CommittedTenantAdmissionReader.cs:32-135`, `CommittedTenantAdmissionState.cs:19-39`, `TrustedInternalAdmission.cs:62-97` | `CommittedGrantRemoval_MeasuredFromCommittedChangeTime_StopsAdmittingEstablishedHttpSessionWithin60Seconds`, `CommittedTenantAdmissionReaderTests` (35/35) | Live committed grant removal denies immediately (`0s <= 60s`) on the same established `HttpClient`; stale upstream stream captured at `t=0s` (commit at `t=5s`, cached at `t=20s`) and slow 60s reads both fail closed (`403 TENANT_FORBIDDEN`, zero Redis calls) at `t=60s` and `t=66s`. |
| AC1 — Withdrawn operator authority stops admitting within 60s measured from published change time over established bearer sessions and mid-flight async boundaries | `TenantLifecycleEndpoints.cs:193,243,304,772,873`, `TenantLifecycleEndpoints.Grant.cs:83-190`, `PubSubDeliveryAdmission.cs:25-77` | `OperatorAuthorityRemoval_MeasuredFromPublishedChangeTime_NotCacheInsertion_DeniesEstablishedBearerSessionWithin60Seconds`, `MidFlightExpiry_BetweenArtifactLookupAndStreamReadOrHandlerDispatch_FailsClosed`, `PubSubDeliveryAdmission_ExpiresCachedRouteAndMidFlightAuthorityWithin60SecondsFromPublish`, `TenantProvisioningOperatorAuthorityTests` (86/86) | Reused valid 1-hour operator JWT denied (`403 OPERATOR_FORBIDDEN`, zero workflow/command side effects) across `POST /api/v1/tenants`, `GET .../provision-status/...`, and `PATCH .../grant` at `t=60s` (`56s` after publish, `42s` after cache insertion). Mid-flight expiry across lookup, stream read, rate-limiter queue, registry read, and workflow read fails closed. |
| AC1 — Expired trusted-internal workload with delegated bearer cannot fall back to bearer claims or bypass post-rate-limiter recheck | `TrustedInternalAdmissionMiddleware.cs:60-70`, `MemoriesServerServiceCollectionExtensions.cs:172-179`, `TenantAuthorizationMiddleware.cs:35`, `TenantAuthorizationEndpointFilter.cs:61-75`, `CasesEndpoints.cs:88-92` | `ExpiredWorkloadWithDelegatedBearer_AndPostMiddlewareExpiry_DenyWithoutBearerFallbackOrCaseAccess`, `TrustedInternalAdmissionTests` (37/37) | Expired workload carrying a valid delegated tenant bearer fails closed (`403 TENANT_FORBIDDEN`, zero Redis calls) in `UseAuthorization`, `TenantAuthorizationEndpointFilter`, and immediately after `UseRateLimiter` before `CaseService.ListCasesAsync`. |
| AC2 — Unreachable source, unknown change time, invalid bound, or missing/faulted/regressed clock fails closed with sanitized diagnostics | `AdmissionAuthorityFreshness.cs:29-62,218-295`, `DaprOperatorIdentityArtifactReader.cs:70-80,362-383`, `OperatorIdentityArtifactLookupService.cs:237-266`, `CommittedTenantAdmissionReader.cs:35-135`, `TrustedInternalAdmission.cs:36-97,121-133`, `PubSubDeliveryAdmission.cs:34-77` | `UnreachableSource_AfterFreshnessWindowExpires_FailsClosedWithSanitizedDiagnosticsAcrossAllAdmissionSurfaces`, `UnknownChangeTimeOrInvalidBound_FailsClosedWithSanitizedDiagnostics`, `MissingOrFaultedClockEvidence_FailsClosedAcrossReaderLookupAdmissionPubSubAndOperatorEndpoints`, `LookupService_WithMissingClockOnNonDaprReader_FailsClosedWithSanitizedDiagnostic` | Secret-store/EventStore outages, `default`/`MaxValue`/throwing/null/regressed clocks, missing `PublishedAtUtc`/`LoadedAtUtc`/`ObservedAt`/`StreamReadEvent.Timestamp`, and `revocationMaxAgeSeconds != 60` fail closed across all surfaces with sanitized codes (`403 TENANT_FORBIDDEN`, `503 OPERATOR_AUTHORITY_UNAVAILABLE`, `RETRY channel-proof-unavailable`, `ArtifactStale`) and zero secret/tenant/app leakage in responses or logs. |
| R9 · FR44 (partial) · NFR10 · AD-5 | `docs/operations/route-surface.md:34` + all admission files above | `dotnet build Hexalith.Memories.slnx --configuration Release --nologo -v:q`; full Release `Server.Tests` (5,000/5,000), `Contracts.Tests` (797/797), `EventStore.Tests` (324/324), `DomainService.Tests` (22/22); `RouteSurfaceContractTests` (14/14), `OperationalRunbookSetTests` (10/10), `ProviderBoundaryGuardTests` (23/23), `TelemetryRetentionTests` (22/22) | 0 warnings, 0 errors; 6,143/6,143 Release test cases passed, 0 failed, 0 skipped. |
| Live Docker/Dapr 1.19.3 Aspire integration (`TrustedInternalAdmissionIntegrationTests`) | `CommittedTenantAdmissionReader.cs`, `TrustedInternalAdmission.cs`, `TrustedInternalAdmissionMiddleware.cs` | `NOT VERIFIED` — Docker/Dapr sidecar integration lane not run in this session. | `NOT VERIFIED`: live EventStore `StreamReadEvent.Timestamp` and Dapr 1.19.3 sidecar invocation require the Linux Docker/Dapr integration environment (`Category=Integration`). |

## Cross-Tenant Negative Evidence

**Surfaces:** Trusted-internal workload admission, operator identity artifact lookup/cache, committed tenant admission stream reader, pub/sub delivery admission, and tenant authorization middleware/endpoint filter (`Authentication/*`, `EventStoreIntegration/CommittedTenantAdmission*`, `EventStoreIntegration/PubSubDeliveryAdmission.cs`, `Endpoints/CasesEndpoints.cs`, `Endpoints/TenantLifecycleEndpoints*.cs`).
**Tests:** `CrossTenantDenial_OnRevokedOrUnprovableAuthority_NeverTouchesForeignOrRevokedTenantData`, `ExpiredWorkloadWithDelegatedBearer_AndPostMiddlewareExpiry_DenyWithoutBearerFallbackOrCaseAccess`, `TrustedInternalAdmissionTests.DeniedWorkloadsProduceNoRestrictedOutputOrDownstreamCall`, `PubSubDeliveryAdmissionTests.BothDeliveryBranchesRefuseWithoutTenantEffects`
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -noLogo -class Hexalith.Memories.Server.Tests.Authentication.AdmissionAuthorityFreshnessTests -class Hexalith.Memories.Server.Tests.Authentication.TrustedInternalAdmissionTests -class Hexalith.Memories.Server.Tests.EventStoreIntegration.PubSubDeliveryAdmissionTests`
**Result:** 72 passed, 0 failed (18 + 37 + 17). Cross-tenant requests from `WorkerA` against `TenantB` and revoked/expired requests against both `TenantA` and `TenantB` return sanitized `403 TENANT_FORBIDDEN` with zero Redis/CaseService calls and zero case/tenant/secret leakage, while unaffected `WorkerB` retains access to `TenantB`. Note: `tools/tenant-isolation-surfaces.txt` is absent in this checkout.

## Review

- **Level:** `medium` (independent two-pass reviewer subagent `f476ddd4-86cb-4355-9893-48411db8ad2c`, session model fallback; read-only).
- **Verdict:** All 3 confirmed findings patched in one pass, each reproduced with a failing behavior test first, followed by fresh full Release build + 6,143/6,143 Release test execution.
- **Confirmed findings fixed:**
  1. `[Medium]` Expired trusted-internal workload admission fell back to delegated bearer claims in policy/filter and lacked a post-`UseRateLimiter` recheck before `CasesEndpoints` — fixed via `HasWorkloadAdmissionContext`, strict policy/filter denial (`WorkloadAdmissionExpired`), and handler recheck; verified by `ExpiredWorkloadWithDelegatedBearer_AndPostMiddlewareExpiry_DenyWithoutBearerFallbackOrCaseAccess`.
  2. `[Medium]` Backward wall-clock steps within `[LoadedAtUtc, lastObservedUtc)` could extend `DaprOperatorIdentityArtifactReader` cache past 60 real seconds — fixed via `_cachedLastObservedUtc` and monotonic `TimeProvider.GetTimestamp()` / `GetElapsedTime()` checks; verified by `BackwardWallClockStepWithinCachedWindow_ForcesReloadAndStopsSupersededAuthorityWithin60RealSeconds`.
  3. `[Low]` `OperatorIdentityArtifactLookupService` took a structural-only fallback when constructed without a `TimeProvider` on a non-Dapr reader — fixed to fail closed (`ArtifactStale`) unconditionally and passed `Clock` in `RetentionScenario`; verified by `LookupService_WithMissingClockOnNonDaprReader_FailsClosedWithSanitizedDiagnostic`.
- **Rejected findings:** None.
- **Coverage gaps (`NOT VERIFIED`):** Live Docker/Dapr 1.19.3 `TrustedInternalAdmissionIntegrationTests` and the full CI coverage-gate wrapper (`./tools/test.sh ... --coverage` + `validate-coverage.py`) were not run in this session.

## Local Review Readiness Audit

Evaluated 2026-12-27 for prospective status `built` on artifact `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md` (ticket `34.43`, actual status transitioned `in-progress -> built` via `tickets.py mark 34.43 built`).

| Check | Command / Evidence | Observed | Disposition |
| :--- | :----------------- | :------- | :---------- |
| C1 — File List | `git diff --name-status --no-renames 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard` | 20 modified + 3 untracked = 23/23 exact match against `## File List`; 0 exclusions; 21/21 `.cs` files have 1 type per file. | `pass` |
| C2 — Ledger | `create-story` -> `dev-story` -> `code-review` rows in `## Change Log` with native xUnit `-list full -noLogo` `Test method:` counts | Cumulative delta `+13` (`AdmissionAuthorityFreshnessTests` `0 -> 12`, `CommittedTenantAdmissionReaderTests` `6 -> 7`, other tracked classes `+0`); all executed Release suites green (6,143/6,143). | `pass` |
| C3 — Status | `tickets.py mark 34.43 built` | Valid v7 transition `in-progress -> built`. | `pass` |
| C4 — Artifact ownership | `tickets.py` join on `ticket: 43` in `epic-keep-tenant-memory-durable-and-isolated` | Single joined result artifact beside `tickets.toml`; `tickets.toml` kept immutable during build. | `pass` |
| C6 — Checkpoints | Inspected artifact for `Review status`/`Review state` tables | None declared; no pending checkpoint rows. | `pass` |
