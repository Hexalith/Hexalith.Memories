---
title: "Expire cached admission authority within 60 seconds"
ticket: 43
status: done
interactive: true
review: "high"
baseline_revision: "308dc8ab0a88e68e186660bd35fc0051d97fab59"
---

## File Scope

Allowed files for this story:

- `Directory.Build.targets`
- `src/Hexalith.Memories.AccessTelemetry.Contracts/Hexalith.Memories.AccessTelemetry.Contracts.csproj`
- `tests/tooling/built_packages/test_validate_built_packages.py`
- `src/Hexalith.Memories.EventStore/EventIngestionService.cs`
- `src/Hexalith.Memories.EventStore/IPubSubAdmissionFreshness.cs`
- `src/Hexalith.Memories.EventStore/PubSubDeliveryAdmissionResult.cs`
- `src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/HumanOperatorResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactValidator.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/PubSubCandidateRouteResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/ValidatedOperatorIdentityArtifact.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/WorkloadIdentityResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationEndpointFilter.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmissionMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAuthorizationResultHandler.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalPrincipal.cs`
- `src/Hexalith.Memories.Server/Cases/CaseService.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionState.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubAdmissionFreshnessGuard.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubAdmissionFreshnessLease.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/RedisSearchIndexMaintenanceAdapter.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `docs/operations/route-surface.md`
- `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/TrustedInternalAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/PubSubDeliveryAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/RetentionScenario.cs`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-27 | create-story | Adopted the story phase ledger for ticket `34.43` (owner: `Administrator`) at baseline `308dc8ab0a88e68e186660bd35fc0051d97fab59`. Re-derived all four Epic AC Verification claims against live code (AD-5 line anchor drifted `119 -> 147`; prerequisite Stories `34.8`, `34.41`, `34.42`, and `34.9` landed). | Baseline discovery (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo -class <FullClass> \| rg -c '^    Test method:'`, unit: `test methods`; Debug == Release verified live with zero `#if` directives): `Hexalith.Memories.Server.Tests.Authentication.AdmissionAuthorityFreshnessTests` `0` (new), `Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests` `6`, `Hexalith.Memories.Server.Tests.Authentication.TrustedInternalAdmissionTests` `5`, `Hexalith.Memories.Server.Tests.EventStoreIntegration.PubSubDeliveryAdmissionTests` `2`, `Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact.OperatorIdentityArtifactLookupTests` `11`, `Hexalith.Memories.Server.Tests.Tenants.TenantProvisioningOperatorAuthorityTests` `23`, `Hexalith.Memories.Server.Tests.Actors.TenantConfigurationActorTests` `41`, `Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests` `22`, `Hexalith.Memories.Server.Tests.Authentication.TenantAuthorizationEndpointFilterTests` `8`; `Hexalith.Memories.EventStore.Tests.EventIngestionServiceTests` `26` (phase `+0` test methods, cumulative `+0` test methods, external `+0`). | `matched 1/1` against `308dc8ab0a88e68e186660bd35fc0051d97fab59` (result artifact only, `0` exclusions) via `git diff --name-status --no-renames -z 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-27 | dev-story | Added shared fail-closed `AdmissionAuthorityFreshness` guard enforcing `revocationMaxAgeSeconds = 60`, non-default change times, and clock evidence; hardened `DaprOperatorIdentityArtifactReader`, `OperatorIdentityArtifactLookupService`, `CommittedTenantAdmissionReader`, `TrustedInternalAdmission`, `TrustedInternalAdmissionMiddleware`, `PubSubDeliveryAdmission`, and `TenantLifecycleEndpoints` (`POST /api/v1/tenants`, `GET .../provision-status/...`, `PATCH .../grant`); updated `docs/operations/route-surface.md`; added unit and hosted HTTP verification in `AdmissionAuthorityFreshnessTests` and `CommittedTenantAdmissionReaderTests`. | Release discovery (unit: `test methods`; explicit `Debug -> Release` comparability mapping verified live — `0` `#if` directives across all tracked test classes and identical Debug/Release counts): `AdmissionAuthorityFreshnessTests` `0 -> 9` (`+9`), `CommittedTenantAdmissionReaderTests` `6 -> 7` (`+1`), `TrustedInternalAdmissionTests` `5 -> 5` (`+0`), `PubSubDeliveryAdmissionTests` `2 -> 2` (`+0`), `OperatorIdentityArtifactLookupTests` `11 -> 11` (`+0`), `TenantProvisioningOperatorAuthorityTests` `23 -> 23` (`+0`), `TenantConfigurationActorTests` `41 -> 41` (`+0`), `TelemetryRetentionTests` `22 -> 22` (`+0`), `TenantAuthorizationEndpointFilterTests` `8 -> 8` (`+0`), `EventIngestionServiceTests` `26 -> 26` (`+0`); phase `+10` test methods, cumulative `+10` test methods, external `+0`. Executed focused `Hexalith.Memories.Server.Tests` Debug (`449/449` test cases) and Release (`230/230` test cases) classes. | `matched 19/19` against `308dc8ab0a88e68e186660bd35fc0051d97fab59` (`16` modified + `3` untracked, `0` exclusions) via `git diff --name-status --no-renames -z 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-27 | code-review | Completed build-phase medium two-pass review (`f476ddd4-86cb-4355-9893-48411db8ad2c`) and patched all 3 confirmed findings (2 medium, 1 low): blocked expired-workload fallback to delegated bearer claims in policy/middleware/filter and rechecked freshness before `CasesEndpoints` handler execution; added monotonic timestamp and last-observed wall-clock tracking in `DaprOperatorIdentityArtifactReader`; removed structural-only fallback in `OperatorIdentityArtifactLookupService` when `_timeProvider` is null and passed `Clock` in `RetentionScenario`. Committed as `35f7ed6b`. | Release discovery (unit: `test methods`, exact `-list full -noLogo` per class): `AdmissionAuthorityFreshnessTests` `9 -> 12` (`+3`), `CommittedTenantAdmissionReaderTests` `7 -> 7` (`+0`), `TrustedInternalAdmissionTests` `5 -> 5` (`+0`), `PubSubDeliveryAdmissionTests` `2 -> 2` (`+0`), `OperatorIdentityArtifactLookupTests` `11 -> 11` (`+0`), `TenantProvisioningOperatorAuthorityTests` `23 -> 23` (`+0`), `TenantConfigurationActorTests` `41 -> 41` (`+0`), `TelemetryRetentionTests` `22 -> 22` (`+0`), `TenantAuthorizationEndpointFilterTests` `8 -> 8` (`+0`), `EventIngestionServiceTests` `26 -> 26` (`+0`); phase `+3` test methods, cumulative `+13` test methods, external `+0`. Executed Release test cases per assembly: `Hexalith.Memories.Server.Tests` `5,000/5,000`, `Hexalith.Memories.Contracts.Tests` `797/797`, `Hexalith.Memories.EventStore.Tests` `324/324`, `Hexalith.Memories.DomainService.Tests` `22/22` (`0` warnings, `0` errors). | `matched 23/23` against `308dc8ab0a88e68e186660bd35fc0051d97fab59` (`20` modified + `3` added in `35f7ed6b`, `0` exclusions) via `git diff --name-status --no-renames -z 308dc8ab0a88e68e186660bd35fc0051d97fab59 35f7ed6b --`. |
| 2026-12-27 | code-review | Completed standalone `high`-depth `bmad-code-review` on `308dc8ab..35f7ed6b` across 10 parallel lenses + Bounded Gap Sweep; fixed all 24 confirmed in-scope findings (`F1`–`F20`, `F27`–`F30`), deferred 6 immutable/out-of-scope/pre-existing/plausible findings (`F21`–`F26`), and rejected 2 refuted candidates (`R27`–`R28`): serialized `TryGetUtcNow` inside `_cacheGate` (`F1`), added `TrustedInternalAuthorizationResultHandler` and removed dead policy fallback (`F2`), propagated internal monotonic timestamps and tight pre-aged/short-lived monotonic budgets end-to-end (`F3`, `F28`), carried `IPubSubAdmissionFreshness` through `EventIngestionService` dispatch with early-timer `RETRY` and curated-index/`Duplicate` expiry guards (`F4`, `F27`, `F29`), failed closed on `TimestampFrequency <= 0`, `CreateTimer` faults, near-`MaxValue` skew overflow, and lookup clock regression (`F6`–`F9`), added post-`ListCasesAsync` freshness recheck + deadline cancellation (`F10`), fixed post-workflow `PATCH /grant` revocation `403` and pub/sub `InvalidArtifact` `RETRY` (`F11`–`F12`), repaired/added behavior tests (`F13`–`F16`, `F30`), clarified `timeProvider` XML doc (`F20`), repaired Story Scope / Ledger / Epic AC records (`F5`, `F18`, `F19`), and executed full CI coverage gate + live Docker/Dapr 1.19.3 integration verification (`F17`). | Independent live Release discovery (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo -class <FullClass> \| rg -c '^    Test method:'`, unit: `test methods`; Debug == Release verified live on every class): `Hexalith.Memories.Server.Tests.Authentication.AdmissionAuthorityFreshnessTests` `12 -> 14` (`+2`), `Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests` `7 -> 8` (`+1`), `Hexalith.Memories.Server.Tests.Authentication.TrustedInternalAdmissionTests` `5 -> 5` (`+0`), `Hexalith.Memories.Server.Tests.EventStoreIntegration.PubSubDeliveryAdmissionTests` `2 -> 2` (`+0`), `Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact.OperatorIdentityArtifactLookupTests` `11 -> 11` (`+0`), `Hexalith.Memories.Server.Tests.Tenants.TenantProvisioningOperatorAuthorityTests` `23 -> 23` (`+0`), `Hexalith.Memories.Server.Tests.Actors.TenantConfigurationActorTests` `41 -> 41` (`+0`), `Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests` `22 -> 22` (`+0`), `Hexalith.Memories.Server.Tests.Authentication.TenantAuthorizationEndpointFilterTests` `8 -> 8` (`+0`), `Hexalith.Memories.EventStore.Tests.EventIngestionServiceTests` `26 -> 26` (`+0`); phase `+3` test methods, cumulative `+16` test methods (`+14` `AdmissionAuthorityFreshnessTests`, `+2` `CommittedTenantAdmissionReaderTests`), external `+0`. Executed fresh via `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract && python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json` (unit: `test cases` per assembly): `Contracts.Tests` `797/797`, `Server.Tests` `5,003/5,003`, `DerivedStores.Tests` `24/24`, `AccessTelemetry.Tests` `267/267`, `Cli.Tests` `513/513`, `Mcp.Tests` `133/133`, `EventStore.Tests` `324/324`, `Web.Tests` `562/562`, `DomainService.Tests` `22/22` (union line coverage `46,168/54,711 = 84.39% >= 76.50%`); plus live Linux Docker/Dapr 1.19.3 `Hexalith.Memories.IntegrationTests.Tenants.TrustedInternalAdmissionIntegrationTests` `1/1` test case passed (`100.460s`). | `matched 38/38` against baseline `308dc8ab0a88e68e186660bd35fc0051d97fab59` (`34` tracked + `4` untracked, `0` renames, `0` exclusions) via `git diff --name-status --no-renames -z 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-31 | dev-story | Package validation (`a021a298`). Restored the unconditional release declaration and enabled private packing only for the contracts project in candidate mode. | `built_packages` grew from 8 to 9 test methods (phase +1, cumulative +1, external +0). All 9 passed, along with 13 release package tests and 2 published host tests. [Commands and comparison](#final-acceptance-2026-12-31). | 4 story paths against `29f3715e` (two build files, one test file and this receipt). [C1](#final-acceptance-2026-12-31) matched 42/42 from `308dc8ab`. |
| 2026-12-31 | code-review | Completed the incremental review of the packaging fix and checked all admission and isolation evidence on the integrated revision. Corrected the preceding phase label from “Package validation” and reconciled its scope. No product edits. | [C2 discovery and execution](#final-acceptance-2026-12-31) gave phase +0 in every class, cumulative +16 xUnit methods and +1 Python test. Story 34.48 added 5 external xUnit methods. | [C1](#final-acceptance-2026-12-31) matched 42/42 from `308dc8ab`, with 122 [owned exclusions](#file-list-exclusions). |

2026-12-28. Story 34.43 stayed `built` (review). The Product Owner resolved F21 and [recorded the failed package gate](#closure-check-2026-12-28) on the board. Only the ticket, this receipt and the deferred-work entry changed during this check.

2026-12-31. Story 34.43 moved from `built` to `done` via `uv run _bmad/method/scripts/tickets.py --project-root . mark 34.43 done`. [Final acceptance](#final-acceptance-2026-12-31) verified both criteria and all closure checks on [green main CI](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52965659608), clearing the package blocker.

## File List

- `Directory.Build.targets`
- `src/Hexalith.Memories.AccessTelemetry.Contracts/Hexalith.Memories.AccessTelemetry.Contracts.csproj`
- `tests/tooling/built_packages/test_validate_built_packages.py`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.EventStore/EventIngestionService.cs`
- `src/Hexalith.Memories.EventStore/IPubSubAdmissionFreshness.cs`
- `src/Hexalith.Memories.EventStore/PubSubDeliveryAdmissionResult.cs`
- `src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/HumanOperatorResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactValidator.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/PubSubCandidateRouteResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/ValidatedOperatorIdentityArtifact.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/WorkloadIdentityResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationEndpointFilter.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmissionMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAuthorizationResultHandler.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalPrincipal.cs`
- `src/Hexalith.Memories.Server/Cases/CaseService.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionState.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubAdmissionFreshnessGuard.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubAdmissionFreshnessLease.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/RedisSearchIndexMaintenanceAdapter.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/TrustedInternalAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/PubSubDeliveryAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/RetentionScenario.cs`

### File List Exclusions

<details>
<summary>122 paths owned by other changes since the original baseline</summary>

- `.github/hexalith-ci.json` — owner: Hexalith.CiCd; shared configuration delivered by 48332185 and ca80acd8 outside this story.
- `.github/workflows/ci.yml` — owner: Hexalith.CiCd; shared CI workflow delivery outside this story.
- `.github/workflows/release.yml` — owner: Hexalith.CiCd; shared release workflow delivery outside this story.
- `references/Hexalith.Builds` — owner: Hexalith.CiCd; shared Builds pin delivered outside this story.
- `.agents/skills/bmad-tea-automate/checklist.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/atdd-checklist-template.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/checklist.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-c/step-01-preflight-and-context.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-c/step-03-test-strategy.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-c/step-04-generate-tests.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-c/step-04a-subagent-api-failing.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-c/step-04b-subagent-e2e-failing.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-c/step-04c-aggregate.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-c/step-05-validate-and-complete.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/red/steps-v/step-01-validate.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/resources/run-and-heal.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-01-preflight-and-context.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-02-identify-targets.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-03-generate-tests.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-03a-subagent-api.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-03b-subagent-backend.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-03b-subagent-e2e.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-03b-subagent-mobile.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-automate/steps-c/step-03c-aggregate.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/checklist.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/ci/steps-c/step-01-preflight.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/ci/steps-c/step-02-generate-pipeline.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/ci/steps-c/step-03-configure-quality-gates.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/resources/hooks/tea-enforce.cjs` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/resources/setup-parallel.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/steps-c/step-01-preflight.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/steps-c/step-02-select-framework.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/steps-c/step-03-scaffold-framework.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/steps-c/step-04-docs-and-scripts.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-framework/steps-c/step-05-validate-and-summary.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/SKILL.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/data/curriculum.yaml` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/data/quiz-questions.yaml` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/data/session-content-map.yaml` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/data/tea-resources-index.yaml` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/instructions.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/resources/tea-completion-summary.example.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/steps-c/step-03-session-menu.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/steps-c/step-04-session-01.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/steps-c/step-04-session-06.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/steps-c/step-04-session-07.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/steps-c/step-05-completion.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-teach-me-testing/templates/completion-summary-template.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-design/checklist.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-design/steps-c/step-02-load-context.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/checklist.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/steps-c/criteria-registry.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/steps-c/step-01-load-context.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/steps-c/step-02-discover-tests.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/steps-c/step-03-quality-evaluation.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/steps-c/step-03a-subagent-determinism.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/steps-c/step-03c-subagent-maintainability.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/steps-c/step-03f-aggregate-scores.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea-test-review/workflow.yaml` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmad-tea/SKILL.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/bmod.toml` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/help/integrations.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/evidence-integrity.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/library-integration-mandate.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/maestro-flows.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/mobile-ci-device-lab.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/mobile-test-strategy.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/mobilewright-tests.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/overview.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/playwright-utils-java.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/playwright-utils-mandate.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/playwright-utils-python.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/tea-index.csv` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/knowledge/test-healing-patterns.md` — owner: Memories maintainer; tooling sync in a021a298.
- `.agents/skills/bmod-tea/roster.toml` — owner: Memories maintainer; tooling sync in a021a298.
- `skills-lock.json` — owner: Memories maintainer; tooling sync in a021a298.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `docs/operations/tenant-onboarding-offboarding.md` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Contracts/V1/TenantDeletionEvidence.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Contracts/V1/TenantDeletionInput.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.EventStore/Domain/Commands/UpdateTenantLifecycleStatusCommand.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.EventStore/Domain/Events/TenantLifecycleStatusUpdatedEvent.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.EventStore/Domain/Results/TenantProvisioningReceipt.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Activities/Tenants/GetTenantRegistryActivity.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Authentication/TenantLifecycleAuthority.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Endpoints/ErrorResults.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Serialization/PersistenceModelMapper.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Serialization/StoredTenantRegistryEntry.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Telemetry/EndpointTelemetryScope.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryEntry.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `src/Hexalith.Memories.Server/Workflows/TenantDeletionWorkflow.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Contracts.Tests/V1/TenantDeletionInputSerializationTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.EventStore.Tests/Domain/TenantGrantAmendmentTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireOperatorSecretsFixtureTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantDeletionIntegrationTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 and graph checks in f816920c.
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/GetTenantRegistryActivityTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Server.Tests/Endpoints/TenantLifecycleEndpointTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Server.Tests/Telemetry/MutationAuditLogStreamTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `tests/Hexalith.Memories.Server.Tests/Workflows/TenantDeletionWorkflowTests.cs` — owner: Story 34.48 (Administrator); Story 34.48 operator binding.
- `references/Hexalith.AI.Tools` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.CiCd` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.Commons` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.EventStore` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.FrontComposer` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.McpCli` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.Platform` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.PolymorphicSerializations` — owner: Memories maintainer; dependency sync in a021a298.
- `references/Hexalith.Tenants` — owner: Memories maintainer; dependency sync in a021a298.
- `src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj` — owner: Memories maintainer; SDK metadata in 29f3715e.
- `src/Hexalith.Memories.Server/Tenants/TenantMetricsService.cs` — owner: Memories maintainer; graph cleanup in f816920c.

</details>

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| :--- | :------------- | :------------ |
| 2026-09-12 proposed Epic 34 story reservations | `anti-template` | Problem inventory only; current PRD, final spine (`architecture-memories-2026-09-09.md`), and live source govern this independently observable slice. Whole-story task shape and AC breadth are not reused. |
| Previously registered Story `34.9` definition ("Enforce tenant grants and revocation bound") | `historical-reference-only` | Source of this story's revocation-bound goal moved here by the 2026-10-08 split. Its bundled criterion is not reused; durable-work revalidation belongs to planned Stories `34.46` and `34.47`. |
| Story `34.8` (`OperatorIdentityArtifact`, `DaprOperatorIdentityArtifactReader`, `OperatorIdentityArtifactLookupService`) | `current-narrow-pattern` | Reused fetch-start freshness stamping and fail-closed `OperatorArtifactDiagnosticCode` handling verified against live source. |
| Story `34.9` (`CommittedTenantAdmissionReader`, `TrustedInternalAdmission*`, `CasesEndpoints`, `EventStoreWebAppFactory`) | `current-narrow-pattern` | Reused committed-stream admission protocol, enrolled workload endpoint policy, and hosted test harness verified against live source. |
| Story `34.10` (`PubSubDeliveryAdmission`, `EventIngestionService`) | `current-narrow-pattern` | Reused authenticated pub/sub candidate-route admission seam and `RETRY`/`DROP` delivery classification to enforce 60-second freshness through intake dispatch. |
| Story `34.38` (`TelemetryPurgeReceipt` 1-second skew policy, `RetentionScenario`) | `current-narrow-pattern` | Reused 1-second `MaxEventClockSkew` policy for EventStore event timestamps and passed `Clock` in `RetentionScenario` after removing the null-clock fallback in `OperatorIdentityArtifactLookupService`. |
| Stories `34.42` & `34.44` (`TenantLifecycleEndpoints`, `TenantLifecycleEndpoints.Grant`) | `current-narrow-pattern` | Reused human-operator authorization and sanitized `403`/`503` diagnostic mapping across `POST /api/v1/tenants`, `GET .../provision-status/...`, and `PATCH .../grant`. |

### Slice Proof

This story delivers one independently demonstrable vertical slice: enforcing the AD-5 60-second revocation freshness bound (`revocationMaxAgeSeconds = 60`) and fail-closed sanitized refusal on every call-time admission input (allowlist, committed tenant grant, pub/sub candidate route and intake dispatch, and human-operator lifecycle endpoints), measured from fetch or observation start rather than cache insertion, with monotonic clock enforcement across backward wall-clock steps. It consumes Story `34.8`'s published revisions, Story `34.9`'s committed admission gate, Story `34.10`'s pub/sub channel-admission seam, and Story `34.42`'s committed grant removals; `TenantConfigurationActorTests.cs` and `RetentionScenario.cs` carry constructor-parameter updates only. Explicitly out of scope for this slice: in-flight durable workflows and activities (planned Story `34.46`), actors, timers, and background services (planned Story `34.47`), operator authority for tenant deletion and verification (planned Story `34.48`), AD-15 rotated-credential bounds, and full FR44/NFR10 qualification credit.

### Epic AC Verification

Rechecked 2026-12-31 on `main` at `f816920c839893ced2eefa924e9ab67d160dd6f1`. F21 corrects the October source snapshot. Run from the repository root with `SPINE=_bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` and `S=src/Hexalith.Memories.Server`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| "revocationMaxAgeSeconds = 60" | Location/design | `grep -n -o -F 'revocationMaxAgeSeconds = 60' "$SPINE"` and `rg -n 'const int Required' "$S/Authentication/OperatorArtifact/OperatorIdentityArtifact.cs" "$S/Authentication/AdmissionAuthorityFreshness.cs"` | AD-5 moved from line 119 to 147. The artifact fixes the value at 60 (line 39) and the freshness guard uses that constant (line 20). | `corrected` |
| "long-running activities refresh authority or stop before it expires, and unavailable freshness proof fails closed" | Location/design | `grep -n -o -F 'long-running activities refresh authority or stop before it expires, and unavailable freshness proof fails closed' "$SPINE"` | AD-5 moved from line 119 to 147. This story checks call admission. Stories 34.46 and 34.47 own revalidation of durable work. | `corrected` |
| "The tenant status-read cache TTL defaults to 10 seconds and is clamped to 1–60 seconds" | Source behavior/location | `sed -n '15p;37,38p' "$S/Tenants/TenantReadCacheOptions.cs"` | The default is 10 seconds (line 15) and the clamp is 1–60 (lines 37–38). This cache supplies status only. | `confirmed` |
| "No grant or app-ID authority cache exists to bound yet" | Existence/absence | `rg -n -i 'grant' src --type cs \| wc -l`, `rg -n -i -e callerAppId -e caller-app-id -e x-dapr src --type cs`, `rg -n -e 'TryGetFreshCached' -e 'fetchStartedUtc' "$S/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs"` and `sed -n '77,114p' "$S/EventStoreIntegration/CommittedTenantAdmissionReader.cs"` | 490 grant-related lines (489 before Story 34.48) and two caller matches (TrustedInternalTransport.cs:21 and TrustedInternalAdmissionFixture.cs:292). The Dapr reader caches the operator artifact from fetch start (117, 266, 378). Each grant check reads the committed EventStore stream and uses the earlier of observation and read start (77, 98–100). | `corrected` |
| "no call is admitted under the superseded authority more than 60 seconds after that change, whether through a cached decision or an established session," | Behavior | `sed -n '87,463p' tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs` and the Release run in the result receipt | Reused sessions refused a removed allowlist entry 55 seconds after publication, removed operator authority after 56 seconds and a committed grant removal immediately. All three still refused at 61 seconds. | `confirmed` |
| "admission fails closed with a sanitized diagnostic." | Behavior | `sed -n '1106,1585p' tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs` and the Release run in the result receipt | Source outages after expiry, unknown change times and missing clock evidence produced sanitized HTTP denials or pub/sub retry without restricted output. | `confirmed` |

### Remediation Runtime Checklist

The 2026-12-28 check covers category 3 at the pub/sub dispatch boundary. `EventIngestionService.cs:214–249,279–291` releases a preflight key on expiry only when this call received `Reserved`. `AdmissionAuthorityFreshnessTests.PubSubDeliveryAdmission_ExpiresCachedRouteAndMidFlightAuthorityWithin60SecondsFromPublish` verified one release and zero scheduling on expiry, and retry on an expired duplicate. `EventIngestionServiceTests.ProcessAsync_PreflightFailOpen_DoesNotReleaseOnScheduleFailure` verified the unreserved path. See [cross-tenant evidence](#cross-tenant-negative-evidence). The Redis reservation protocol, workflow registrations, child orchestration and migration paths are unchanged. C1 covers category 5.

### Rulings

- `Ruling: Keep CommittedTenantAdmissionReader live-read (uncached) with observation-start, monotonic-window, and committed change-time freshness enforcement rather than adding a 60s tenant grant cache — AD-6 requires authoritative committed EventStore reads and Story 34.9 integration tests assert immediate refusal after PATCH /grant — cost if wrong: higher per-call EventStore read frequency until an explicitly invalidated cache is introduced.`
- `Ruling: Allow 1-second MaxEventClockSkew between EventStore event commit timestamps and Server observation time (using overflow-safe subtraction) while rejecting default/sentinel or >1s future timestamps — matches Story 34.38 clock-skew policy for cross-node NTP jitter without weakening the 60s expiry ceiling; AuthoritativeEventStream.ObservedAt is stamped by Server's local TimeProvider (AuthoritativeEventStreamReader.cs:153) and needs no cross-node skew tolerance — cost if wrong: deployments with >1s NTP skew between EventStore and Server fail closed until clocks resynchronize.`

## Verification & AC Proof

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| :--- | :------------------------- | :---------------------- | :-------------- |
| AC1 — Revoked allowlist stops admitting within 60s measured from published change time (not cache insertion), including concurrent hits, short-lived artifacts, and backward wall-clock steps | `DaprOperatorIdentityArtifactReader.cs:68-135,175-260,378-445`, `AdmissionAuthorityFreshness.cs:69-280,374-475`, `ValidatedOperatorIdentityArtifact.cs:27-75`, `OperatorIdentityArtifactValidator.cs:58-90,263-370`, `TrustedInternalAdmission.cs:36-135`, `TrustedInternalAdmissionMiddleware.cs:34-103` | `AllowlistRemoval_MeasuredFromPublishedChangeTime_NotCacheInsertion_DeniesEstablishedHttpSessionWithin60Seconds`, `BackwardWallClockStepWithinCachedWindow_ForcesReloadAndStopsSupersededAuthorityWithin60RealSeconds`, `EndToEndMonotonicExpiry_ConcurrentCacheReads_AndFaultedClockHelpers_FailClosedCorrectly`, `OperatorIdentityArtifactLookupTests` (`11` test methods) | Cold fetch at `t=0s` inserted at `t=20s` while rev2 publishes at `t=5s` denies established `HttpClient` (`403 TENANT_FORBIDDEN`, zero Redis calls) at `t=60s` (`55s` after publish, `40s` after insertion). Pure monotonic cache expiry (`wallNow > _cachedLastObservedUtc`), sub-60s `_cachedLastObservedUtc` regression, monotonic slow-fetch rejection, short-lived `20s` artifact monotonic expiry, 32-thread concurrent cache reads without false eviction, and end-to-end idle backward NTP step + rate-limiter wait all pass. |
| AC1 — Committed grant removal stops admitting within 60s measured from committed change time (not cache insertion), including hanging reads, slow reads, pre-aged snapshots, and combined freshness ceiling | `CommittedTenantAdmissionReader.cs:40-150,200-235`, `CommittedTenantAdmissionState.cs:19-46`, `TrustedInternalAdmission.cs:62-135` | `CommittedGrantRemoval_MeasuredFromCommittedChangeTime_StopsAdmittingEstablishedHttpSessionWithin60Seconds`, `CommittedTenantAdmissionReaderTests` (`8` test methods, including `CancelsHangingStreamReadAtFreshnessBoundAndHandlesClockFaultsAndNearMaxSkew`), `PubSubAndGrantReviewGaps_...` | Live committed grant removal denies immediately (`0s <= 60s`) on the same established `HttpClient`; stale/slow reads, hanging reads at tighter `maxReadWindow` (`10s`), pre-aged `t0-40s` stream snapshots under backward wall-clock steps, near-`MaxValue` `Fold:138` skew checks, and combined `min(workload.FreshUntilUtc, tenant.FreshUntilUtc)` when `tenant.ObservedAtUtc < workload.LoadedAtUtc` all pass. |
| AC1 — Withdrawn operator authority and pub/sub routes stop admitting within 60s across established sessions, mid-flight boundaries, and `EventIngestionService` dispatch | `TenantLifecycleEndpoints.cs:161-315,755-780,873-886`, `TenantLifecycleEndpoints.Grant.cs:38-220`, `PubSubDeliveryAdmission.cs:25-96`, `PubSubAdmissionFreshnessGuard.cs:20-72`, `EventIngestionService.cs:109-310`, `RedisSearchIndexMaintenanceAdapter.cs:62-155` | `OperatorAuthorityRemoval_MeasuredFromPublishedChangeTime_NotCacheInsertion_DeniesEstablishedBearerSessionWithin60Seconds`, `MidFlightExpiry_BetweenArtifactLookupAndStreamReadOrHandlerDispatch_FailsClosed`, `PubSubDeliveryAdmission_ExpiresCachedRouteAndMidFlightAuthorityWithin60SecondsFromPublish`, `PubSubAndGrantReviewGaps_...`, `TenantProvisioningOperatorAuthorityTests` (`23` test methods), `EventIngestionServiceTests` (`26` test methods) | Reused 1-hour operator JWT denied (`403 OPERATOR_FORBIDDEN`) across `POST /api/v1/tenants`, `GET .../provision-status/...`, and `PATCH .../grant` at `t=60s`; mid-flight expiry and mid-request backward clock regression fail closed (`503 OPERATOR_AUTHORITY_UNAVAILABLE`) across all three operator endpoints; post-workflow explicit revocation on `PATCH /grant` returns `403 OPERATOR_FORBIDDEN`; pub/sub route removal returns `DROP`, while mid-flight `AuthorizeAsync`, `Router.ResolveAsync`, `PreflightDedup` (releasing held reservation and blocking `Duplicate`), curated `SearchIndexEntryChanged`, and early deadline timer firing all return `RETRY` (`channel-proof-unavailable`) with zero downstream side effects. |
| AC1 — Expired trusted-internal workload cannot fall back to delegated bearer, leak `Request.Path` on `401`, or bypass post-rate-limiter / post-`ListCasesAsync` rechecks | `TrustedInternalAuthorizationResultHandler.cs:19-34`, `MemoriesServerServiceCollectionExtensions.cs:171-178`, `TrustedInternalAdmissionMiddleware.cs:55-103`, `TenantAuthorizationMiddleware.cs:35`, `TenantAuthorizationEndpointFilter.cs:61-75`, `CasesEndpoints.cs:88-137`, `CaseService.cs:310-368` | `ExpiredWorkloadWithDelegatedBearer_AndPostMiddlewareExpiry_DenyWithoutBearerFallbackOrCaseAccess`, `TrustedInternalAdmissionTests` (`5` test methods), `TenantAuthorizationEndpointFilterTests` (`8` test methods) | Delegated-bearer and bearerless workloads expiring before `UseAuthorization()`, inside `TenantAuthorizationEndpointFilter`, inside `UseRateLimiter()`, or during `CaseService.ListCasesAsync` all return sanitized `403 TENANT_FORBIDDEN` (`AssertSanitizedForbiddenAsync`, zero `TenantA`/case leakage, zero unauthorized output). |
| AC2 — Unreachable source, unknown change time, invalid bound, or missing/faulted/regressed clock fails closed with sanitized diagnostics across all admission surfaces | `AdmissionAuthorityFreshness.cs:29-147,312-475`, `DaprOperatorIdentityArtifactReader.cs:68-135,355-445`, `OperatorIdentityArtifactLookupService.cs:28-44,241-271`, `CommittedTenantAdmissionReader.cs:40-150`, `PubSubDeliveryAdmission.cs:33-96` | `UnreachableSource_AfterFreshnessWindowExpires_FailsClosedWithSanitizedDiagnosticsAcrossAllAdmissionSurfaces`, `UnknownChangeTimeOrInvalidBound_FailsClosedWithSanitizedDiagnostics`, `MissingOrFaultedClockEvidence_FailsClosedAcrossReaderLookupAdmissionPubSubAndOperatorEndpoints`, `LookupService_WithMissingClockOnNonDaprReader_FailsClosedWithSanitizedDiagnostic`, `EndToEndMonotonicExpiry_...`, `PubSubAndGrantReviewGaps_...` | Secret-store/EventStore outages, `default`/`MaxValue`/throwing/`CreateTimer`-throwing/`TimestampFrequency<=0`/null/regressed clocks, missing `PublishedAtUtc`/`LoadedAtUtc`/`ObservedAt`/`StreamReadEvent.Timestamp`, `InvalidArtifact`, and `revocationMaxAgeSeconds != 60` fail closed across reader, lookup service, workload HTTP, operator HTTP (`POST`, `PATCH`, `GET`), and hosted `POST /events/ingest` (`403 TENANT_FORBIDDEN`, `503 OPERATOR_AUTHORITY_UNAVAILABLE`, `RETRY channel-proof-unavailable`, `ArtifactStale`) with zero secret/tenant/app leakage. |
| R9 · FR44 (partial) · NFR10 · AD-5 — Full Release build + CI unit/contract coverage gate | `docs/operations/route-surface.md:34` + all 35 changed/added `.cs` files | `dotnet build Hexalith.Memories.slnx --configuration Release --nologo -v:q`; `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract && python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json` | `0` warnings, `0` errors; all 9 unit/contract Release projects passed (`Contracts.Tests` `797/797`, `Server.Tests` `5,003/5,003`, `DerivedStores.Tests` `24/24`, `AccessTelemetry.Tests` `267/267`, `Cli.Tests` `513/513`, `Mcp.Tests` `133/133`, `EventStore.Tests` `324/324`, `Web.Tests` `562/562`, `DomainService.Tests` `22/22` test cases); union line coverage `46,168/54,711 (84.39%) >= 76.50%` (`EventStore: 91.30%`, `Server: 82.94%`). |
| Live Linux Docker/Dapr 1.19.3 Aspire integration (`TrustedInternalAdmissionIntegrationTests`) | `CommittedTenantAdmissionReader.cs`, `TrustedInternalAdmission.cs`, `TrustedInternalAdmissionMiddleware.cs`, `TrustedInternalAuthorizationResultHandler.cs`, `CasesEndpoints.cs` | `export UseHexalithProjectReferences=true && dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug -m:1 --nologo -v:q && env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -noLogo -class Hexalith.Memories.IntegrationTests.Tenants.TrustedInternalAdmissionIntegrationTests` | `1/1` test case passed (`CommittedTenantAuthorityControlsMtlsInvocationWhileRegistryIsStale`, `0` errors, `0` failed, `0` skipped, `100.460s`) against real Docker, digest-pinned Dapr 1.19.3 mTLS sidecars, EventStore Gateway, and `Memories.DomainService`. |
| Release inventory | `Hexalith.Memories.AccessTelemetry.Contracts.csproj:4` | `run-with-temp python3 tools/validate-built-packages.py`, then `scripts/pack-release-packages.py`, `scripts/validate-nuget-packages.py` and `scripts/validate-consumer-package-references.py` on a temporary feed | 10 packages and 5 container declarations passed. All 9 isolated consumers and the CLI archive passed. Ordinary Release packing emitted no contracts archive for AccessTelemetry. |
| Candidate packaging | `Directory.Build.targets:5–8` | `dotnet build` and `dotnet pack --no-build` in Release with `-p:HexalithCandidatePackages=true` | A fresh consumer restored the private 4.6.0 archive and ran with the exact producer DLL. The other six non-packable projects stayed non-packable. |

## Cross-Tenant Negative Evidence

**Surfaces:** Story `20.2` denial-before-dependency surfaces (`TenantAuthorizationMiddleware.cs`, `TenantAuthorizationEndpointFilter.cs`), trusted-internal workload admission & authorization result handling (`TrustedInternalAdmission*.cs`, `TrustedInternalAuthorizationResultHandler.cs`, `AdmissionAuthorityFreshness.cs`), operator identity artifact lookup/cache (`OperatorArtifact/*`), committed tenant admission stream reader (`CommittedTenantAdmission*.cs`), pub/sub delivery admission & event intake (`PubSubDeliveryAdmission.cs`, `PubSubAdmissionFreshness*.cs`, `EventIngestionService.cs`, `RedisSearchIndexMaintenanceAdapter.cs`), and tenant/case endpoints (`CasesEndpoints.cs`, `CaseService.cs`, `TenantLifecycleEndpoints*.cs`). Story `20.2` denial-before-dependency behavior is preserved and verified alongside Story `34.43` freshness expiry.
**Tests:** `AdmissionAuthorityFreshnessTests.CrossTenantDenial_OnRevokedOrUnprovableAuthority_NeverTouchesForeignOrRevokedTenantData`, `AdmissionAuthorityFreshnessTests.ExpiredWorkloadWithDelegatedBearer_AndPostMiddlewareExpiry_DenyWithoutBearerFallbackOrCaseAccess`, `TrustedInternalAdmissionTests.DeniedWorkloadsProduceNoRestrictedOutputOrDownstreamCall`, `PubSubDeliveryAdmissionTests.BothDeliveryBranchesRefuseWithoutTenantEffects`, `TenantAuthorizationEndpointFilterTests` (Story `20.2` denial-before-dependency suite).
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -noLogo -class Hexalith.Memories.Server.Tests.Authentication.AdmissionAuthorityFreshnessTests -class Hexalith.Memories.Server.Tests.Authentication.TrustedInternalAdmissionTests -class Hexalith.Memories.Server.Tests.EventStoreIntegration.PubSubDeliveryAdmissionTests -class Hexalith.Memories.Server.Tests.Authentication.TenantAuthorizationEndpointFilterTests`
**Result:** `82` test cases passed, `0` failed, `0` skipped (`52.402s`). Cross-tenant requests from `WorkerA` against `TenantB`, expired delegated-bearer and bearerless workloads, and revoked/unprovable requests against both `TenantA` and `TenantB` return sanitized `403 TENANT_FORBIDDEN` with zero Redis/CaseService/Router/Scheduler side effects and zero case/tenant/secret leakage, while unaffected `WorkerB` retains access to `TenantB`. Note: `tools/tenant-isolation-surfaces.txt` is absent in this checkout.

## Review

- **Package validation (2026-12-31)** — An independent medium two-pass review found no defects in the build files, regression test or their interactions with the release and private candidate callers.
- **Build-phase review (2026-12-27):** `medium` two-pass reviewer subagent (`f476ddd4-86cb-4355-9893-48411db8ad2c`); patched 3 findings prior to commit `35f7ed6b`.
- **Standalone full review (2026-12-27):** `high`-depth `bmad-code-review` across 10 parallel lenses + Bounded Gap Sweep; detailed checklist recorded under `## Code Review` below.

## Code Review

### 2026-12-27

**Code review complete.** 0 `decision-needed`, 24 `patch`, 6 `defer`, 2 rejected.

Executed `high`-depth standalone code review (`mode: change`, `scale_tier: sharded`, `review_root` active checkout, `cleanroom: false`, `failed_layers: none`, `gap_sweep_ran: true`) over `308dc8ab0a88e68e186660bd35fc0051d97fab59..35f7ed6b8938592a46d9d070b7fe4683d4e803e8` across all 10 parallel lenses (`enclosing-flow` ×2, `cross-file-history`, `verification-gap`, `intent-alignment`, `standards-and-context`, `security-concurrency`, `cross-cluster-seam`, `historical-slice-guard`, `story-phase-ledger`) plus Bounded Gap Sweep; records written to this artifact and `_bmad-output/initiative-memories/deferred-work.md`.

- [x] [Review][Patch] Serialize `TryGetUtcNow` inside `lock (_cacheGate)` in `DaprOperatorIdentityArtifactReader.TryGetFreshCached` to prevent concurrent wall-clock sampling races from spuriously evicting fresh cache entries [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:378]
- [x] [Review][Patch] Register `TrustedInternalAuthorizationResultHandler` so expired workloads rejected in `UseAuthorization()` always return sanitized `403 TENANT_FORBIDDEN` (never `401` echoing `Request.Path` or empty `403`), and remove dead fallback clause in `Memories.TrustedInternal.CaseList` policy [src/Hexalith.Memories.Server/Authentication/TrustedInternalAuthorizationResultHandler.cs:19]
- [x] [Review][Patch] Propagate internal monotonic load/observation timestamps across `DaprOperatorIdentityArtifactReader`, `OperatorIdentityArtifactValidator`, `ValidatedOperatorIdentityArtifact`, resolution records, `CommittedTenantAdmissionReader`/`State`, `TrustedInternalPrincipal`, `TrustedInternalAdmissionMiddleware`, and `AdmissionAuthorityFreshness.IsFresh` so backward wall-clock steps cannot extend admission beyond 60 real seconds [src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs:69]
- [x] [Review][Patch] Propagate internal `IPubSubAdmissionFreshness` (`PubSubAdmissionFreshnessGuard`/`PubSubAdmissionFreshnessLease`) on `PubSubDeliveryAdmissionResult` into `EventIngestionService.ProcessAsync` to bound routing, case creation, curated index maintenance, preflight dedup, and workflow scheduling through dispatch (`RETRY channel-proof-unavailable` on expiry) [src/Hexalith.Memories.Server/EventStoreIntegration/PubSubAdmissionFreshnessGuard.cs:20]
- [x] [Review][Patch] Add mandatory `### Historical Context Classification` and `### Slice Proof` sections under `## Dev Notes` per `_bmad/custom/story-scope-guard.md` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md:83]
- [x] [Review][Patch] Fail closed when `TimeProvider.TimestampFrequency <= 0` in `AdmissionAuthorityFreshness.TryGetMonotonicTimestamp` / `DaprOperatorIdentityArtifactReader` and stub positive `TimestampFrequency` in mutable-clock test helpers [src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs:69]
- [x] [Review][Patch] Replace overflow-prone `+ MaxEventClockSkew` additions with overflow-safe subtraction (`a - b > MaxEventClockSkew`) in `AdmissionAuthorityFreshness.IsFresh` and `CommittedTenantAdmissionReader.Fold` [src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs:325]
- [x] [Review][Patch] Add `AdmissionAuthorityFreshness.TryCreateDeadline` and handle unexpected `TimeProvider.CreateTimer`/clock faults fail-closed (preserving caller cancellation) across `DaprOperatorIdentityArtifactReader`, `CommittedTenantAdmissionReader`, and `PubSubDeliveryAdmission` [src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs:127]
- [x] [Review][Patch] Capture pre- and post-read UTC timestamps in `OperatorIdentityArtifactLookupService.GetFreshArtifactAsync` and fail closed (`ArtifactStale`) on backward wall-clock steps across `_reader.GetCurrentAsync` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs:241]
- [x] [Review][Patch] Bound `CaseService.ListCasesAsync` with the remaining workload freshness deadline, honor `cancellationToken.ThrowIfCancellationRequested()`, and recheck workload freshness in `CasesEndpoints` after `ListCasesAsync` before returning `Results.Ok(cases)` [src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs:88]
- [x] [Review][Patch] Preserve `DiagnosticCode` classification (`403 OPERATOR_FORBIDDEN` vs `503 OPERATOR_AUTHORITY_UNAVAILABLE`) on post-workflow operator re-authorization in `PATCH /api/v1/tenants/{tenantId}/grant` [src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs:164]
- [x] [Review][Patch] Classify `InvalidArtifact`, `ArtifactMalformed`, `UnsupportedSchemaVersion`, and `MissingReviewRecord` (including unknown `PublishedAtUtc` change time) as `RETRY` (`"channel-proof-unavailable"`) instead of permanent `DROP` in `PubSubDeliveryAdmission` [src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs:40]
- [x] [Review][Patch] Add hosted `/events/ingest` tests exercising `PubSubDeliveryAdmission` clock faults, unreachable secret store after 60s, `InvalidArtifact` `RETRY`, mid-flight `AuthorizeAsync` expiry, and post-admission `EventIngestionService` expiry [tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs:659]
- [x] [Review][Patch] Insert `expiryHandler` ahead of `PassThroughAuthorizationHandler` in `ExpiredWorkloadWithDelegatedBearer_AndPostMiddlewareExpiry_DenyWithoutBearerFallbackOrCaseAccess` and assert `AssertSanitizedForbiddenAsync` (`403 TENANT_FORBIDDEN`) for both delegated-bearer and bearerless expired workloads in `UseAuthorization()` [tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs:1310]
- [x] [Review][Patch] Split backward-clock tests to independently pin monotonic cache expiry (`wallNow > _cachedLastObservedUtc`), sub-60s `_cachedLastObservedUtc` regression, monotonic slow-fetch rejection, 32-thread concurrent cache reads, and end-to-end monotonic expiry across `CommittedTenantAdmissionReader` and hosted `CasesEndpoints` [tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs:1456]
- [x] [Review][Patch] Add focused regression tests covering direct `DaprOperatorIdentityArtifactReader` clock/`CreateTimer`/`TimestampFrequency<=0` faults, `OperatorIdentityArtifactLookupService` valid-clock stale snapshot and mid-read regression guards, `CommittedTenantAdmissionReader` hanging-read `maxReadWindow` cancellation, combined `tenant.ObservedAtUtc < workload.LoadedAtUtc` ceiling, `CasesEndpoints` post-read expiry, `PATCH /grant` mid-flight expiry + post-workflow `403` + hosted unknown change time, and `IsOperatorResolutionStillFresh` backward clock step [tests/Hexalith.Memories.Server.Tests/Authentication/AdmissionAuthorityFreshnessTests.cs:1630]
- [x] [Review][Patch] Execute full unit/contract Release coverage gate (`./tools/test.sh ... --coverage` + `tools/validate-coverage.py`: `84.39% >= 76.50%`) and live Linux Docker/Dapr 1.19.3 `TrustedInternalAdmissionIntegrationTests` (`1/1` passed) and record observed results [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md:124]
- [x] [Review][Patch] Repair Story Phase Ledger comparability (`Debug -> Release` live parity, all 10 affected test classes with exact namespace-qualified commands and `test methods`/`test cases` units, adoption owner `Administrator`, per-assembly counts with no unlabeled totals), `-z` Git reconciliation commands, Story `20.2` citation in `Cross-Tenant Negative Evidence`, accurate `Verification & AC Proof` line ranges, and final `Local Review Readiness Audit` for prospective status `done` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md:45]
- [x] [Review][Patch] Quote exact `tickets.toml:345` claims in `Epic AC Verification` Rows 1–2, add `TrustedInternalAdmissionFixture.cs:292` to Row 4, and add an `Epic AC Verification` row disclosing deferred immutable `tickets.toml:345` refresh in `Local Review Readiness Audit` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md:102]
- [x] [Review][Patch] Clarify `<param name="timeProvider">` XML doc on `OperatorIdentityArtifactLookupService` constructor regarding fail-closed `ArtifactStale` behavior on non-`DaprOperatorIdentityArtifactReader` readers [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs:28]
- [x] [Review][Patch] *(Gap Sweep)* Track `_activeDeadlineToken` in `PubSubAdmissionFreshnessGuard` so early freshness-deadline timer firing always returns `false` from `IsStillFresh()` and maps to `RETRY` instead of HTTP `500` in `EventIngestionService` [src/Hexalith.Memories.Server/EventStoreIntegration/PubSubAdmissionFreshnessGuard.cs:28]
- [x] [Review][Patch] *(Gap Sweep)* Enforce tighter monotonic budgets (`freshUntilUtc - loadedAtUtc` for short-lived artifacts and `freshUntilUtc - readStartedUtc` for pre-aged stream snapshots) instead of hardcoded `60s` across `DaprOperatorIdentityArtifactReader`, `CommittedTenantAdmissionReader`, `CommittedTenantAdmissionState`, `TrustedInternalPrincipal`, and `AdmissionAuthorityFreshness` [src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs:335]
- [x] [Review][Patch] *(Gap Sweep)* Add `cancellationToken.ThrowIfCancellationRequested()` guards before Redis mutations in `RedisSearchIndexMaintenanceAdapter`, check `freshness.IsStillFresh()` before returning `PreflightReservationResult.Duplicate` in `EventIngestionService`, and add regression tests for both [src/Hexalith.Memories.EventStore/EventIngestionService.cs:225]
- [x] [Review][Patch] *(Gap Sweep)* Strengthen `CommittedTenantAdmissionReaderTests` F7 near-`MaxValue` skew test to start at `MaxValue - 60_500ms` and assert a non-null `CommittedTenantAdmissionState` so `Fold:138` actually executes without overflow [tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs:257]
- [x] [Review][Defer] F21 resolved by the Product Owner on 2026-12-28. [Ticket 34.43](tickets.toml#L345) and [Epic AC Verification](#epic-ac-verification) now agree on both AD-5 locations and the live admission readers.
- [x] [Review][Defer] Enforce `AdmissionAuthorityFreshness` and remaining-freshness commit deadlines in `ValidateTenantProvisioningGrantActivity`, `TenantGrantWorkflowInput`, `AmendTenantGrantActivity`, and `TenantRegistryService.AmendGrantAsync` [src/Hexalith.Memories.Server/Activities/Tenants/AmendTenantGrantActivity.cs:26] — deferred: explicitly outside Story `34.43` slice boundary; owned by planned Story `34.46` (workflows and activities)
- [x] [Review][Defer] Propagate `TrustedInternalPrincipal` freshness from `TrustedInternalProvisioningAdmission` into `VerifyTenantProvisioningGrantActivity` [src/Hexalith.Memories.Server/Activities/Tenants/VerifyTenantProvisioningGrantActivity.cs:33] — deferred: explicitly outside Story `34.43` slice boundary; owned by planned Story `34.46` (workflows and activities)
- [x] [Review][Defer] Migrate pre-existing `TelemetryRetention.AdvanceAsync` inline freshness checks onto `AdmissionAuthorityFreshness.IsFresh` with sliding watermark and monotonic checks [src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryRetention.cs:43] — deferred: pre-existing outside Story `34.43` diff; background-service authority revalidation owned by planned Story `34.47`
- [x] [Review][Defer] Sanitize pre-existing raw `ex.Message` serialization in `EventIngestionService` HTTP 500 error responses [src/Hexalith.Memories.EventStore/EventIngestionService.cs:126] — deferred: pre-existing outside Story `34.43` diff
- [x] [Review][Defer] Verify linearizable OpenBao secret-store reads and EventStore native leader-read guarantees under replication lag [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:117] — deferred: `PLAUSIBLE` medium; settling check: verify OpenBao read consistency and EventStore leader-read configuration during Epic 35 / NFR10 deployment qualification

#### Rejected

- **R27 (`intent-alignment`) — `CommittedTenantAdmissionReader.cs:84` rejecting `stream.ObservedAt > readCompletedUtc` without `MaxEventClockSkew`:** `REFUTED` — `references/Hexalith.EventStore/src/Hexalith.EventStore.Client/Streams/AuthoritativeEventStreamReader.cs:153` stamps `AuthoritativeEventStream.ObservedAt` using the Server's own in-process `timeProvider.GetUtcNow()`, not a remote node clock.
- **R28 (`intent-alignment`) — Potential stateful/streaming sessions bypassing per-request HTTP middleware:** `REFUTED` — repo-wide inspection of `src/Hexalith.Memories.Server/` confirms zero SignalR hubs (`MapHub`), WebSocket handlers (`UseWebSockets`/`AcceptWebSocket`), SSE streams (`text/event-stream`/`ServerSentEvents`), or gRPC streaming endpoints (`MapGrpcService`).

## Local Review Readiness Audit

### Final acceptance (2026-12-31)

[Main CI run 52965659608](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52965659608/job/163988992547) passed on `f816920c839893ced2eefa924e9ab67d160dd6f1`. The guard, Release build, tests, package validation, integration and both hooks passed. This supersedes the package hold below. The [CI artifact](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52965659608/artifacts/18332738074) matched its manifests. All 7,678 unit and contract cases passed. Integration recorded 1,299 passes and four unrelated skips (EventStore resource startup and three load or latency cases). The trusted internal admission case passed. The nine coverage reports gave 46,322/54,870 lines (84.42% against 76.50%) after mapping the runner checkout path to the local repository.

- **AC1 passed.** Reused sessions refused revoked grants immediately, allowlist removals after 55 seconds and withdrawn operator authority after 56 seconds from commit or publication. All remained denied at 61 seconds. The tests distinguish fetch start from later cache insertion.
- **AC2 passed.** Missing change times, clock faults and unavailable sources without fresh proof returned sanitized denials or pub/sub retry. The [negative cases](#cross-tenant-negative-evidence) prevented fallback and foreign effects. The [runtime checks](#remediation-runtime-checklist) confirmed only held reservations were released. All 20 admission freshness cases passed in CI and locally.
- **C1 passed.** `git diff --name-status --no-renames -z 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard -z` returned 164 tracked paths and zero untracked. The rename-aware diff found no renames. The File List matched 42/42 in both directions after 122 owned exclusions. The 39 paths through `9e9d331e` include all five later shared with Story 34.48. The four packaging paths include this existing receipt, adding three distinct paths.
- **C2 passed.** Repeated the [December 28 discovery and execution commands](#closure-check-2026-12-28) against Release assemblies stamped with the CI revision. In ledger order the method counts were 14, 8, 5, 2, 11, 28, 41, 22, 8 and 26. Story 34.43 added 14 freshness and two committed-reader methods. Only `TenantProvisioningOperatorAuthorityTests` changed externally (23 to 28, `git diff 9e9d331e af74487d -- tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs`). All 336 Server and 36 EventStore cases passed without skips.
- **Package review passed.** Ran `python3 -B -m unittest discover -s tests/tooling/<suite> -p 'test_*.py'` under `run-with-temp`. For `built_packages` a disposable `git archive 29f3715e tests/tooling/built_packages tools src` reproduced the duplicate declaration error in eight tests. The corrected revision passed 9/9, plus `release_packages` 13/13 and `published_host_profile` 2/2. The contracts project has one unconditional false declaration. Only candidate mode enables it and the six other excluded projects remain non-packable. `run-with-temp python3 tools/validate-built-packages.py` validated ten packages and five container declarations.
- **C3, C4 and C6 passed.** `uv run _bmad/method/scripts/tickets.py --project-root . find 34.43` resolved this single receipt to entry 43 with no separate leaf. The pre-transition check confirmed that `built` could advance to `done`. The ticket, epic and receipt history contain no review-state checkpoint tables. The epic trace has no missing context or coverage drift for R9. F21 remains resolved. F22–F26 stay open under their existing owners, including workflow and activity revalidation in Story 34.46. Acceptance covers new calls only.

### Package validation (2026-12-31, before CI)

The working tree based on `29f3715e0b50226860aee9042cc6d94f31338575` reproduced the duplicate declaration failure before the fix and passed [local package verification](#verification--ac-proof) afterward. At this point the story awaited main CI and a closure recheck. [Final acceptance](#final-acceptance-2026-12-31) records the outcome.

### Closure check (2026-12-28)

**Closure blocked.** [Main CI run 52294574197](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52294574197/job/161726136752) on `6f12ef7a2b14e8dff3d713fca58ce9f708e05f03` passed the guard, Release build, unit tests and line coverage (46,170/54,711, 84.39% against 76.50%). The after-unit-tests hook failed before hosted integration. Locally, `run-with-temp python3 tools/validate-built-packages.py` also exited 1 with `Hexalith.Memories.AccessTelemetry.Contracts.csproj: declares <IsPackable> multiple times`. Lines 4–5 already contained both conditional declarations at baseline `308dc8ab`. The Memories packaging owner needs to reconcile candidate packaging with the release inventory. Recheck the gates on the corrected revision after green main CI.

| Check | Evidence | Disposition |
| :--- | :--- | :--- |
| AC1 and AC2 | [Epic AC Verification](#epic-ac-verification) and [cross-tenant denials](#cross-tenant-negative-evidence) passed on the reviewed Release binaries. F21 is [resolved](../../../deferred-work.md#L6581). F22–F26 stay open. This check covers admission only. | Pass |
| C1 — File List | `git diff --name-status --no-renames -z 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard -z` gave 43 tracked paths, zero untracked and no renames. The four [exclusions](#file-list-exclusions) exactly match `git diff --name-only 308dc8ab ca80acd8 --`. The 38 implementation and review paths plus the PO correction to `tickets.toml` matched 39/39 in both directions. | Pass |
| C2 — Ledger | Creation, development and both reviews reconcile. Repeated Release discovery for the ten classes in the last review row using `DiffEngine_Disabled=true dotnet exec tests/<Assembly>/bin/Release/net11.0/<Assembly>.dll -list full -noLogo -class <FullClass>` and counted `^    Test method:`. In row order the counts were 14, 8, 5, 2, 11, 23, 41, 22, 8 and 26. The story added 16 methods (10 + 3 + 3). External and closure deltas were zero. | Pass |
| C3 and C4 — Status and ownership | `uv run _bmad/method/scripts/tickets.py --project-root . find 34.43` joins entry 43 to this one result, with no separate leaf. The epic trace shows no missing IDs or context for 34.43. Actual status stays `built` with a dated CI blocker. | Pass for review, hold `done` |
| C6 — Checkpoints | No review-state or review-status columns in the ticket, epic, current receipt or prior receipt versions at `35f7ed6b`, `3497aa7a` and `6f12ef7a`. | Pass |

Execution used `DiffEngine_Disabled=true dotnet exec tests/<Assembly>/bin/Release/net11.0/<Assembly>.dll -noLogo` with one `-class <FullClass>` per class above, grouped by assembly. Server passed 316/316 cases and EventStore passed 36/36. With `DAPR_API_TOKEN_MODE`, `DAPR_API_TOKEN` and `APP_API_TOKEN` unset, the same Release command for `Hexalith.Memories.IntegrationTests.Tenants.TrustedInternalAdmissionIntegrationTests` passed 1/1 against live Docker and Dapr. No focused cases failed or skipped.

The full local Release run passed 7,645/7,645 unit and contract cases across nine projects, including the focused suites. Local line coverage was 46,168/54,711 (84.39%). The commands were `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/34.43-close-6f12ef7a` and `python3 tools/validate-coverage.py --results-directory TestResults/34.43-close-6f12ef7a --config tests/tooling/coverage_gate/line-coverage-gate.json`.

### Standalone review snapshot (2026-12-27)

The closure check above supersedes this snapshot for file ownership, F21 and CI status.

Evaluated 2026-12-27 after standalone `high` code review, Verified Patch Pass (`F1`–`F20`, `F27`–`F30`), Bounded Gap Sweep, and final `code-review` ledger row for **prospective status `done`** on artifact `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-cached-admission-authority-within-60-seconds-result.md` (ticket `34.43`, `id = 43`; **actual status remains `built` / board state `review`** until PO/maintainer transitions `done`).

| Check | Command / Evidence | Observed | Disposition |
| :--- | :----------------- | :------- | :---------- |
| C1 — File List | `git diff --name-status --no-renames -z 308dc8ab0a88e68e186660bd35fc0051d97fab59 --` and `git ls-files --others --exclude-standard -z` | `34` tracked + `4` untracked = `38/38` exact bidirectional match against `## File List`; `0` renames; `0` exclusions; `35/35` changed/added `.cs` files contain exactly `1` C# type per file. | `pass` |
| C2 — Ledger | Chronological `create-story` -> `dev-story` -> `code-review` -> `code-review` rows in `## Change Log`; independent live Release & Debug discovery (`-list full -noLogo`) across all 10 affected test classes (`0` `#if` directives, exact Debug == Release parity); `./tools/test.sh ... --coverage` + `validate-coverage.py` + live `TrustedInternalAdmissionIntegrationTests` | Phase delta `+3` test methods, cumulative `+16` test methods (`AdmissionAuthorityFreshnessTests` `0 -> 14`, `CommittedTenantAdmissionReaderTests` `6 -> 8`, 8 unchanged classes `+0`), external `+0`. All 9 unit/contract Release suites passed per assembly (`Contracts` `797`, `Server` `5,003`, `DerivedStores` `24`, `AccessTelemetry` `267`, `Cli` `513`, `Mcp` `133`, `EventStore` `324`, `Web` `562`, `DomainService` `22` test cases; union line coverage `46,168/54,711 = 84.39% >= 76.50%`), and live Docker/Dapr 1.19.3 `TrustedInternalAdmissionIntegrationTests` passed `1/1` (`100.460s`). | `pass` |
| C3 — Status | `uv run _bmad/method/scripts/tickets.py --project-root . find 34.43` | Actual status `built` (board state `review`); frontmatter `status: built` matches. Prospective transition `built -> done` is valid under v7 vocabulary; actual status and ticket file remain unchanged. | `pass` |
| C4 — Artifact ownership | `uv run _bmad/method/scripts/tickets.py --project-root . find 34.43` | Resolves `ref: "34.43"`, `epic: "epic-keep-tenant-memory-durable-and-isolated"`, `id: 43`, single joined `plan` result artifact, `story_file: null`; `tickets.toml` untouched. | `pass` |
| C6 — Checkpoints | Inspected this result artifact, `tickets.toml` (`id = 43`), and `epic-keep-tenant-memory-durable-and-isolated.md` | No tables with `Review status` or `Review state` columns declared; zero pending or dateless checkpoint rows. | `pass` |
| Epic AC Verification | Independently re-ran all 4 commands in `### Epic AC Verification`; compared against `tickets.toml:345` | All 4 rows verified against live source (`SPINE` line `147`, `TenantReadCacheOptions.cs:15,37-38`, `485` baseline / `487` head `'grant'` matches, `TrustedInternalTransport.cs:21` + `TrustedInternalAdmissionFixture.cs:292`). Immutable `tickets.toml:345` still carries historical `line 119` anchors and pre-prerequisite Row 4 text; tracked as deferred item `F21` in `_bmad-output/initiative-memories/deferred-work.md` to refresh before marking `34.43` `done` (matching Story `34.38`). | `partial` (refresh immutable `tickets.toml:345` on closure before `done`) |
| Pre-push Builds guard | `python3 references/Hexalith.Builds/check.py` | Intentionally requires committed inputs (`module: commit all staged, modified and untracked inputs before checking`); run immediately after committing applied review patches prior to push. | `pending commit` |
