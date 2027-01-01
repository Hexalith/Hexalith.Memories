---
title: "Require operator authority for tenant deletion and verification"
ticket: 48
status: done
baseline_revision: "9e9d331ee9da09326463a24cf2a3a0a5329178fc"
interactive: true
review: "medium"
---

# Operator authority for tenant deletion and verification

Use a tenant-free operator bearer with the exact grant for each operation. Drain in-flight deletions before upgrading. An existing deletion without initiating evidence cannot be assigned to a new operator. The deletion-status GET still requires the matching tenant bearer. See [the route guide](../../../../../docs/operations/route-surface.md#tenant-deletion-and-verification-authorization).

**Ruling** — Preserve the first claim’s artifact revision across retries. A later artifact can grant the same human the same operation. A change to the canonical principal, issuer or subject blocks the retry and requires operator intervention. The workflow retains an identity fingerprint in place of raw claims. Story 34.46 owns live revalidation at resume and activity boundaries.

## Verification & AC Proof

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| AC1 · “the operation runs bound to that principal and tenant” | [`TenantLifecycleEndpoints.cs:601`](../../../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L601), [`TenantDiagnosticsEndpoints.cs:33`](../../../../../src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs#L33) | `Lifecycle_DeniesTenantAndProvisionerWithoutChangingTheRegisteredTenant` | The authorized verifier reported the requested tenant. The authorized delete returned 202 and the Dapr registry row disappeared. |
| AC1 · “neither can change on resume or retry” | [`TenantRegistryService.cs:376`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L376), [`TenantDeletionWorkflow.cs:32`](../../../../../src/Hexalith.Memories.Server/Workflows/TenantDeletionWorkflow.cs#L32), [`GetTenantRegistryActivity.cs:26`](../../../../../src/Hexalith.Memories.Server/Activities/Tenants/GetTenantRegistryActivity.cs#L26) | `DeleteTenant_RejectsConflictingClaimBeforeWorkflowLookup`, `RunAsync_RequiresTheClaimedOperatorAndTenant`, `DeletionWorkflow_InvalidBindingStopsBeforeActivities` | Mismatched principal, issuer/subject fingerprint, tenant or attempt and missing evidence prevented dispatch or cleanup. |
| AC2 · “refused before any lifecycle commit, workflow schedule, or verification probe” | [`TenantLifecycleEndpoints.cs:662`](../../../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L662), [`TenantDiagnosticsEndpoints.cs:72`](../../../../../src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs#L72) | `Lifecycle_RequiresExactOperatorPrivilegeBeforeDependencies` | All six authenticated denials returned sanitized 403 responses with zero registry reads, commands, workflow calls or backend probes. All six failed on the baseline. |
| R5 | [`MemoriesTenantAggregate.cs:126`](../../../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L126) | `DeletionClaimAndReclaim_FenceStaleClaimantsAndTerminalUpdates` | First claim, duplicate and replacement workflow preserved the original operator. |
| FR39 (initiation authority only) | [`TenantRegistryService.cs:425`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L425) | `DeleteTenant_RecoversUnprojectedEventStoreClaimAndOnlyProjectionWinnerSchedules` | One schedule used the committed tenant and operator after receipt loss. |
| R9 | [`TenantAuthorizationMiddleware.cs:47`](../../../../../src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs#L47) | `ServerEndpointAuthorizationTests` | Matched DELETE and POST use the operator lookup. Ordinary tenant operations retain their tenant checks. |
| FR44 (partial) | [`TenantLifecycleAuthority.cs:32`](../../../../../src/Hexalith.Memories.Server/Authentication/TenantLifecycleAuthority.cs#L32) | `DeleteTenant_SchedulingFailureRetainsBoundClaimAndRollsBackLegacyClaim` | A second authorized operator could not take over a bound or legacy claim. |
| NFR10 | [`TenantLifecycleAuthority.cs:45`](../../../../../src/Hexalith.Memories.Server/Authentication/TenantLifecycleAuthority.cs#L45), [`EndpointTelemetryScope.cs:31`](../../../../../src/Hexalith.Memories.Server/Telemetry/EndpointTelemetryScope.cs#L31) | `Lifecycle_ExpiredDuringRegistryReadStopsBeforeCommitOrProbe`, `Verification_ExpiryDuringEnumerationCancelsBackendProbes` | Expiry at 60 seconds returned 503, stopped backend dispatch and recorded deletion rejection under event 7515. |
| AD-5 | [`TenantLifecycleEndpoints.cs:941`](../../../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L941) | `Lifecycle_DistinguishesMalformedCallerFromInvalidArtifact` | Invalid identity returned 403. A malformed authority artifact returned 503. |
| AD-6 | [`MemoriesTenantAggregate.cs:301`](../../../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L301), [`TenantRegistryService.cs:442`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L442) | `DeleteTenant_ConcurrentRequests_ShouldReuseSingleWorkflowInstance` | Concurrent submissions reused one workflow and the fixture observed deletion. |
| V1 reservations | [`WireContractRegister.json:268`](../../../../../src/Hexalith.Memories.Contracts/V1/WireContractRegister.json#L268), [`MemoriesJsonContext.cs:112`](../../../../../src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs#L112) | `WireContractRegisterTests`, `BoundInput_PreservesTheOperatorAndTenantWhileHistoricalInputHasNoAuthority` | Revision 1.8 reserves deletion evidence. Historical input remains readable with no authority. |

These results cover initiation only. Full erasure, revocation after initiation and complete FR39, FR44 and NFR10 qualification remain outside this ticket.

## Cross-Tenant Negative Evidence

**Surfaces:** JWT authorization for tenant deletion and isolation verification, registry claim, EventStore deletion event, workflow owner and verification probes. Includes the denial-before-dependency rule from 20.2 and isolation checks from 24.3.
**Tests:** `Lifecycle_RequiresExactOperatorPrivilegeBeforeDependencies`, `DeleteTenant_RejectsConflictingClaimBeforeWorkflowLookup`, `Lifecycle_DeniesTenantAndProvisionerWithoutChangingTheRegisteredTenant`
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Fixtures.AspireOperatorSecretsFixtureTests -class Hexalith.Memories.IntegrationTests.Tenants.TenantDeletionIntegrationTests -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests -class Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests`
**Result:** 30 passed, zero skipped. Authenticated matching tenant, foreign tenant and provisioning-only requests left the tenant active and its deletion evidence empty. The focused Server run also passed 280 tests.

## Verification commands

Ran in disposable copies with `run-with-temp` and the repository SDK. The fixture used `DAPR_API_TOKEN_MODE=enabled` with `DAPR_API_TOKEN` and `APP_API_TOKEN` unset.

- `dotnet build tests/Hexalith.Memories.Server.Tests -c Debug` and `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantProvisioningOperatorAuthorityTests -class Hexalith.Memories.Server.Tests.Workflows.TenantDeletionWorkflowTests -class Hexalith.Memories.Server.Tests.Activities.Tenants.GetTenantRegistryActivityTests -class Hexalith.Memories.Server.Tests.Endpoints.TenantLifecycleEndpointTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Tenants.TenantRegistryServiceTests -class Hexalith.Memories.Server.Tests.Telemetry.MutationAuditLogStreamTests -class Hexalith.Memories.Server.Tests.NaturalLanguage.MemoriesJsonContextCompletenessTests` passed 280 cases.
- `dotnet build tests/Hexalith.Memories.IntegrationTests -c Debug` and the integration command above passed. The initial standalone `aspire run --apphost src/Hexalith.Memories.AppHost --no-build --isolated --non-interactive` showed EventStore exiting with code 1. The dedicated Aspire integration fixture started successfully and exercised real HTTP and state.
- `dotnet build Hexalith.Memories.slnx --configuration Release --nologo -v:q` completed with zero errors and zero warnings.
- `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract` passed 7,677 tests across nine projects.
- `python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json` reported 46,320 of 54,869 lines covered (84.42%). The threshold is 76.50%.
- [Release CI on 5412bc79](https://github.com/Hexalith/Hexalith.Memories/actions/runs/53120643000/job/164494879339) passed on 2027-01-01. The integration project reported 1,306 passes, four existing skips and zero failures. See the [closure audit](#closure-audit-2027-01-01).

## Review

Two independent reviewers performed the medium two-pass review of the HTTP and persistence changes and their shared callers. Reproduced and fixed all four findings. Verification now honors the remaining authority lifetime across lookup and enumeration (including deadline-triggered Dapr `RpcException(StatusCode.Cancelled)`). Invalid operator artifacts and malformed callers produce distinct responses. Rejected deletes with `OPERATOR_FORBIDDEN` or `OPERATOR_AUTHORITY_UNAVAILABLE` emit error telemetry with `TenantId = __rejected__`; an unprojected EventStore conflict that times out after 3× 50 ms returns `503 DAPR_UNAVAILABLE` (safe retryable denial) with `tenantId` retained in internal EventId `7515` telemetry. The repository lacks the documented `tools/tenant-isolation-surfaces.txt` and `tools/check-tenant-isolation-evidence.py`. The automated evidence check is NOT VERIFIED.

## Remediation Runtime Checklist

Applicable — Story 34.48 modifies Dapr workflow orchestration (`TenantDeletionWorkflow`), activity validation (`GetTenantRegistryActivity`), and tenant deletion claim/rollback (`TenantRegistryService`, `TenantLifecycleEndpoints`).

| Category | Status | Evidence |
| --- | --- | --- |
| 1 — Dapr workflow activity registration | Passed | `MemoriesWorkflowRegistration.cs:114-124` registers `TenantDeletionWorkflow`, `GetTenantRegistryActivity`, `UpdateTenantStatusActivity`, `RemoveTenantRegistryActivity`, and `DeleteTenantDataKeysActivity`; exercised by `Lifecycle_DeniesTenantAndProvisionerWithoutChangingTheRegisteredTenant`. |
| 2 — Observed child workflows | Not applicable | No child workflow invocation added or modified. |
| 3 — Owner-checked cleanup and dedup | Passed | `MemoriesTenantAggregate.Handle` + `ClaimTenantDeletionAsync` enforce `DeletionEvidence` ownership; legacy pre-command reservation enforces non-empty ETag + `ConcurrencyMode.FirstWrite` and clears only on deterministic `!authority.IsFresh()` before `AcceptAsync`; cross-tenant negative evidence attached above. Covered by `ClaimTenantDeletionAsync_LegacyReservation_*`, `ClaimTenantDeletionAsync_ExpiredDuringAccept_DoesNotProjectDeleting`, `DeleteTenant_RejectsConflictingClaimBeforeWorkflowLookup`, and `RunAsync_RequiresTheClaimedOperatorAndTenant`. |
| 4 — Rollback marker and staging-artifact preservation | Passed | `DeleteTenant_SchedulingFailureRetainsBoundClaimAndRollsBackLegacyClaim` (with advancing mock ETags and later `OperatorArtifactRevision` retry) and `Delete_ScheduleOutage_PreservesServiceUnavailableAndDeletionOwnership` verify claim retention/rollback and `DeletionEvidence` preservation. |
| 5 — File List reconciliation | Passed | Satisfied by `## Change Log` and `## File List` below (`matched 40/40` on `9e9d331e..af74487d`, plus 1 review-patch test file `MemoriesAggregateAdapterTests.cs`). |

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-31 | `create-story` | Policy adoption baseline recorded during full code review (baseline `9e9d331ee9da09326463a24cf2a3a0a5329178fc`, owner Administrator). Prior phase deltas are not reconstructed. | Baseline not re-run at `9e9d331e` (owner: Administrator; historical commit baseline; reopen trigger: full regression verification). | `matched 40/40` forward-looking `## File Scope` (`git diff --name-status --no-renames -z 9e9d331ee9da09326463a24cf2a3a0a5329178fc af74487dc59f1ab260836c23551db0d87920ce39`). |
| 2026-12-31 | `dev-story` | Implemented Story 34.48 operator authority for tenant deletion and verification (`f5a0fba9`, `af74487d`). | Prior `dev-story` recorded: 280 focused Server cases, 30 integration cases, 7,677 Release non-integration tests across 9 projects (`bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract`). Phase delta vs `9e9d331e` not separately snapshotted. | `matched 40/40` (`git diff --name-status --no-renames -z 9e9d331ee9da09326463a24cf2a3a0a5329178fc af74487dc59f1ab260836c23551db0d87920ce39`). |
| 2026-12-31 | `code-review` | Medium sharded 6-lens review of `9e9d331e..af74487d`; applied final recommendation (3 decisions resolved, 18 patches applied, 1 pre-existing sibling deferred to `deferred-work.md`). Added `MemoriesAggregateAdapterTests.DeletionCommands_PinCurrentServerEnforcedGatewayBoundary`, legacy/bound deletion guards and tests, `FirstWrite`/empty-ETag reservation hardening, deterministic pre-command clear, post-EventStore freshness check, `GetTenantRegistryActivity.RunAsync` null-on-mismatch + `IsDeletionEvidenceValid`, `TenantDiagnosticsEndpoints` deadline `RpcException(Cancelled)` handling, `route-surface.md` update, and ledger/checklist/anchor repairs. Note: uncommitted Story 34.46 changes also exist concurrently in the working tree (external lane, not absorbed into 34.48 delta). | Focused Debug xUnit v3 runs (post-patch): `DomainService.Tests` `MemoriesAggregateAdapterTests` 22/22 passed (+1 method), `EventStore.Tests` `AggregateCommandHandlerTests` 38/38 passed (+5 theory cases), `Server.Tests` 7 classes 306/306 passed (+26 cases vs prior 280-case run; 305/306 first run then `TenantRegistryServiceTests` 81/81 after mock `GetStateAsync` stub). Release solution suite not re-run after patches (concurrent Story 34.46 WIP in working tree). | `matched 41/41` cumulative Story 34.48 files (40 from `9e9d331e..af74487d` + `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs`). |
| 2027-01-01 | `code-review` | Verified the final review patches against green Release CI. Closure added no product code or tests. | The same three selections passed 22 + 38 + 306 = 366 cases. Review delta +0. The four integration classes passed all 30 cases. See the [closure audit](#closure-audit-2027-01-01) for discovery units. | Matched 41/41 owned files against the implementation and review patches. |

## File List

Cumulative Story 34.48 files: the 40 paths in `9e9d331ee9da09326463a24cf2a3a0a5329178fc..af74487dc59f1ab260836c23551db0d87920ce39` (listed under `## File Scope` below, `matched 40/40`) plus the review-patch test file:

- `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs`

### File List Exclusions

- Concurrent uncommitted Story 34.46 files in the working tree (e.g., `src/Hexalith.Memories.Server/Authentication/Durable/`, `story-revalidate-captured-tenant-authority-in-workflows-and-activi-result.md`, and unrelated 34.46 edits) — owner: Story 34.46; external active work in the same checkout, preserved and not absorbed into Story 34.48.

## File Scope

### Allowed files for this story

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml`
- `docs/operations/route-surface.md`
- `docs/operations/tenant-onboarding-offboarding.md`
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs`
- `src/Hexalith.Memories.Contracts/V1/TenantDeletionEvidence.cs`
- `src/Hexalith.Memories.Contracts/V1/TenantDeletionInput.cs`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs`
- `src/Hexalith.Memories.EventStore/Domain/Commands/UpdateTenantLifecycleStatusCommand.cs`
- `src/Hexalith.Memories.EventStore/Domain/Events/TenantLifecycleStatusUpdatedEvent.cs`
- `src/Hexalith.Memories.EventStore/Domain/Results/TenantProvisioningReceipt.cs`
- `src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/GetTenantRegistryActivity.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantLifecycleAuthority.cs`
- `src/Hexalith.Memories.Server/Endpoints/ErrorResults.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs`
- `src/Hexalith.Memories.Server/Serialization/PersistenceModelMapper.cs`
- `src/Hexalith.Memories.Server/Serialization/StoredTenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Telemetry/EndpointTelemetryScope.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantDeletionWorkflow.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/TenantDeletionInputSerializationTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/TenantGrantAmendmentTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireOperatorSecretsFixtureTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantDeletionIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/GetTenantRegistryActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/TenantLifecycleEndpointTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/MutationAuditLogStreamTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Workflows/TenantDeletionWorkflowTests.cs`

## Code Review

### 2026-12-31

> **Code review complete.** 3 `decision-needed`, 18 `patch`, 1 `defer`, 0 rejected.

Reviewed `9e9d331ee9da09326463a24cf2a3a0a5329178fc..af74487dc59f1ab260836c23551db0d87920ce39` at level `medium` (`scale_tier: sharded`, `review_mode: full`, cleanroom `/tmp/bmad-code-review-74374swz/tree`, 6/6 lenses passed, 40/40 files covered). Subsequent commits `f816920c` (`TenantMetricsService.cs`, `TenantDeletionIntegrationTests.cs`) and `47b8da1b` (`tickets.toml`, story 34.43) sit on `HEAD` outside this slice.

- [x] [Review][Decision] Legacy pre-command `DeletionEvidence` reservation permanently pins untouched `Active` tenants — Resolved 2026-12-31 (Option 1): added `legacyReservedByThisCall` + `legacyAcceptAttempted` tracking to do one best-effort CAS clear (`DeletionEvidence = null`) only on deterministic `!authority.IsFresh()` before `AcceptAsync` is invoked; ambiguous `AcceptAsync` failures retain the pin. Verified by `ClaimTenantDeletionAsync_LegacyReservation_ExpiredBeforeAccept_ClearsReservation`.
- [x] [Review][Decision] `MemoriesTenantAggregateAdapter` skips actor verification for legacy `Deleting` commands and never binds `DeletionEvidence.InitiatingPrincipal` to a gateway-verified actor — Resolved 2026-12-31 (Option 1): accepted and documented the Server-enforced `DeletionEvidence` trust boundary in `docs/operations/route-surface.md`; pinned current legacy and bound workload-actor behavior in `MemoriesAggregateAdapterTests.DeletionCommands_PinCurrentServerEnforcedGatewayBoundary` (22/22 passed).
- [x] [Review][Decision] Unprojected EventStore claim owned by another operator returns `503 DAPR_UNAVAILABLE` with target `tenantId` in EventId 7515 telemetry — Resolved 2026-12-31 (Option 2): retained `503 DAPR_UNAVAILABLE` for unprojected conflicts after 3× 50 ms and qualified `## Review` above to state only `OPERATOR_FORBIDDEN` and `OPERATOR_AUTHORITY_UNAVAILABLE` scrub `tenantId` to `__rejected__`.
- [x] [Review][Patch] Add canonical `## Change Log` table, phase test-count deltas, and backward-looking cumulative File List reconciliation (`matched 40/40`) per `story-phase-ledger.md` [`_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md:1`]
- [x] [Review][Patch] Guard legacy reservation write against empty ETag, pass `ConcurrencyMode.FirstWrite`, check save result, and avoid consuming 1 of 3 `MaxDeletionStartRetries` iterations [`src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs:456`]
- [x] [Review][Patch] Re-check `authority.IsFresh()` after async EventStore calls and before projecting `TenantStatus.Deleting` via `TrySaveStateAsync` [`src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs:484`]
- [x] [Review][Patch] Align `GetTenantRegistryActivity` and `TenantDeletionWorkflow` mismatch contract so deterministic authority mismatches do not burn 5 retries or hit dead branches/mocks [`src/Hexalith.Memories.Server/Workflows/TenantDeletionWorkflow.cs:60`]
- [x] [Review][Patch] Stop pre-seeding `DeletionEvidence` on non-deleting rows in `TenantRegistryServiceTests`, propagate `DeletionEvidence` in `CapturingCommandStore`, and add reservation/freshness/receipt/later-revision/tenant-mismatch tests [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs:442`]
- [x] [Review][Patch] Add a post-`:496` expiry/rejection test proving `RejectedTenantErrorCodes` reverts `scope.TenantIdTag` to `__rejected__` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:102`]
- [x] [Review][Patch] Cover untested `GetTenantRegistryActivity` ownership and pre-read input validation guards with zero `DaprClient` calls [`tests/Hexalith.Memories.Server.Tests/Activities/Tenants/GetTenantRegistryActivityTests.cs:25`]
- [x] [Review][Patch] Assert `@event.DeletionEvidence` and add negative tests for legacy-stream and pre-upgrade `DeletionEvidence` guards plus non-`Deleting` mismatch rejection [`tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs:467`]
- [x] [Review][Patch] Add explicit `remediation-runtime-checklist.md` applicability classification and Category 1/3/4/5 dispositions [`_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md:16`]
- [x] [Review][Patch] Catch deadline-triggered Dapr `RpcException(StatusCode.Cancelled)` on `GetTenantForStatusGuardAsync` and return `503 OPERATOR_AUTHORITY_UNAVAILABLE` [`src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs:59`]
- [x] [Review][Patch] Validate `MemoriesTenantAggregate.IsDeletionEvidenceValid(input.TenantId, evidence)` in `GetTenantRegistryActivity.RunAsync` [`src/Hexalith.Memories.Server/Activities/Tenants/GetTenantRegistryActivity.cs:29`]
- [x] [Review][Patch] Expand `503 OPERATOR_AUTHORITY_UNAVAILABLE` documentation in `route-surface.md` to include malformed/invalid artifacts and 60-second expiry [`docs/operations/route-surface.md:178`]
- [x] [Review][Patch] Fix stale line anchors (`TenantLifecycleAuthority.cs:43` -> `:45`, `TenantDeletionWorkflow.cs:30` -> `:32`) [`_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md:27`]
- [x] [Review][Patch] Isolate `BoundTenantId != input.TenantId` and add fingerprint/revision/prefix-collision/`tenant.Id` mismatch cases in `TenantDeletionWorkflowTests` [`tests/Hexalith.Memories.Server.Tests/Workflows/TenantDeletionWorkflowTests.cs:277`]
- [x] [Review][Patch] Advance mock ETags and test a later `OperatorArtifactRevision` retry in `DeleteTenant_SchedulingFailureRetainsBoundClaimAndRollsBackLegacyClaim` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:922`]
- [x] [Review][Patch] Assert `persisted.DeletionEvidence` and reservation call count in `Delete_ScheduleOutage_PreservesServiceUnavailableAndDeletionOwnership` [`tests/Hexalith.Memories.Server.Tests/Endpoints/TenantLifecycleEndpointTests.cs:206`]
- [x] [Review][Patch] Add bound-tenant mismatch (`ProvisioningAttemptId != null && DeletionWorkflowInstanceId != owner`) and EventId `7515` assertions in `DeleteTenant_RejectsConflictingClaimBeforeWorkflowLookup` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:192`]
- [x] [Review][Patch] Assert zero `DaprClient.GetState*`, Redis, and FalkorDB calls plus audit telemetry in `Lifecycle_DistinguishesMalformedCallerFromInvalidArtifact` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:141`]
- [x] [Review][Defer] Untouched sibling `TenantLifecycleEndpoints.Grant.cs:215-220` maps artifact `WildcardNotAllowed` unconditionally to `403 OPERATOR_FORBIDDEN` [`src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs:215`] — deferred: pre-existing defect outside Story 34.48 diff; align with `IsOperatorRefusal` in `TenantLifecycleEndpoints.cs:941-949`

#### Local Review Readiness Audit (2026-12-31, post-patch)

- **Artifact:** `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md`
- **Actual status:** `built` (`state: review` in `tickets.py find "34.48"`); **Evaluated prospective status:** `done` (ready for user status decision once Release suite/CI confirms alongside concurrent Story 34.46 WIP)
- **C1 — File List:** PASS — `matched 41/41` cumulative Story 34.48 files (40 from `9e9d331e..af74487d` + `MemoriesAggregateAdapterTests.cs`); concurrent Story 34.46 WIP documented in `### File List Exclusions`.
- **C2 — Ledger:** PASS — canonical `## Change Log` table, ordered adoption/dev/review rows, and focused post-patch discovery counts recorded.
- **C3 — Status:** `built` remains unchanged (frontmatter and `tickets.toml` untouched per workflow policy).
- **C4 — Artifact ownership:** PASS — `tickets.py find "34.48"` resolves `epic-keep-tenant-memory-durable-and-isolated`, ticket `48`, matching frontmatter `ticket: 48`.
- **C6 — Checkpoints:** PASS — no pending rows.
- **Remediation Runtime Checklist:** PASS — Categories 1, 3, 4, 5 evidenced above; Category 2 N/A.
- **Historical Slice Guard:** PASS — `tickets.toml` (`id = 48`) carries `Historical Context Classification` and `Slice Proof`.
- **Epic AC Verification:** PASS — anchors corrected and `## Review` telemetry claim qualified; absence of `tools/tenant-isolation-surfaces.txt` and `tools/check-tenant-isolation-evidence.py` re-verified live.

#### Closure audit 2027-01-01

The user requested completion after green CI. [Run 53120643000](https://github.com/Hexalith/Hexalith.Memories/actions/runs/53120643000) passed at `5412bc797c22d4877535f1dbd1cd701e2905fb01`. This closes the operator initiation and verification slice. The workflow and background authority changes remain separate reviews.

- **C1 passed.** Compared `git diff --name-status --no-renames -z 9e9d331e af74487d --` and `git diff --name-status --no-renames -z af74487d 5412bc79 -- tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs` against the cumulative list in both directions. All 40 original paths and the additional review test from `6aad6e5a` match. The concurrent workflow and background changes belong to 34.46 and 34.47.
- **C2 passed.** Built the Release solution in a disposable copy at `5412bc79`. For each test project, selected every class in the file list with `DiffEngine_Disabled=true dotnet exec tests/<project>/bin/Release/net11.0/<project>.dll -class <fully-qualified-class> … -list tests`. Repeated the selection with `-reporter verbose` for the four non-integration projects. Contracts, DomainService, EventStore and Server discovered 4, 11, 29 and 132 test names respectively. They executed 4, 22, 41 and 306 cases respectively with no skips or failures. The 41 EventStore cases include 38 aggregate handler and three grant amendment cases. Discovery names and expanded theory cases are separate units.
- **Cross-tenant evidence passed.** The Release integration TRX from the local rerun contained 30 passes for the four classes in [Cross-Tenant Negative Evidence](#cross-tenant-negative-evidence), including the matching-tenant refusal and successful operator deletion. That run included the local pending-state change and failed separately on Google provider restart. The green GitHub run covered the complete committed integration project.
- **C3, C4 and C6 passed.** `uv run _bmad/method/scripts/tickets.py --project-root . find 34.48` resolved this result to ticket 48, previously `built`. The user requested the transition to `done` on green CI. The three prior phases and all review chunks are complete. No checkpoint is pending. The recorded sibling deferral remains outside this slice.

#### Rejected

None (all 26 raw candidates verified live against `/tmp/bmad-code-review-74374swz/tree`).
