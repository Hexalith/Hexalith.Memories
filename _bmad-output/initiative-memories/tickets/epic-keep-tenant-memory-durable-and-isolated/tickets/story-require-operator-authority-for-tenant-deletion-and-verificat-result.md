---
title: "Require operator authority for tenant deletion and verification"
ticket: 48
status: built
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
| AC1 · “neither can change on resume or retry” | [`TenantRegistryService.cs:376`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L376), [`TenantDeletionWorkflow.cs:30`](../../../../../src/Hexalith.Memories.Server/Workflows/TenantDeletionWorkflow.cs#L30), [`GetTenantRegistryActivity.cs:26`](../../../../../src/Hexalith.Memories.Server/Activities/Tenants/GetTenantRegistryActivity.cs#L26) | `DeleteTenant_RejectsConflictingClaimBeforeWorkflowLookup`, `RunAsync_RequiresTheClaimedOperatorAndTenant`, `DeletionWorkflow_InvalidBindingStopsBeforeActivities` | Mismatched principal, issuer/subject fingerprint, tenant or attempt and missing evidence prevented dispatch or cleanup. |
| AC2 · “refused before any lifecycle commit, workflow schedule, or verification probe” | [`TenantLifecycleEndpoints.cs:662`](../../../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L662), [`TenantDiagnosticsEndpoints.cs:72`](../../../../../src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs#L72) | `Lifecycle_RequiresExactOperatorPrivilegeBeforeDependencies` | All six authenticated denials returned sanitized 403 responses with zero registry reads, commands, workflow calls or backend probes. All six failed on the baseline. |
| R5 | [`MemoriesTenantAggregate.cs:126`](../../../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L126) | `DeletionClaimAndReclaim_FenceStaleClaimantsAndTerminalUpdates` | First claim, duplicate and replacement workflow preserved the original operator. |
| FR39 (initiation authority only) | [`TenantRegistryService.cs:425`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L425) | `DeleteTenant_RecoversUnprojectedEventStoreClaimAndOnlyProjectionWinnerSchedules` | One schedule used the committed tenant and operator after receipt loss. |
| R9 | [`TenantAuthorizationMiddleware.cs:47`](../../../../../src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs#L47) | `ServerEndpointAuthorizationTests` | Matched DELETE and POST use the operator lookup. Ordinary tenant operations retain their tenant checks. |
| FR44 (partial) | [`TenantLifecycleAuthority.cs:32`](../../../../../src/Hexalith.Memories.Server/Authentication/TenantLifecycleAuthority.cs#L32) | `DeleteTenant_SchedulingFailureRetainsBoundClaimAndRollsBackLegacyClaim` | A second authorized operator could not take over a bound or legacy claim. |
| NFR10 | [`TenantLifecycleAuthority.cs:43`](../../../../../src/Hexalith.Memories.Server/Authentication/TenantLifecycleAuthority.cs#L43), [`EndpointTelemetryScope.cs:31`](../../../../../src/Hexalith.Memories.Server/Telemetry/EndpointTelemetryScope.cs#L31) | `Lifecycle_ExpiredDuringRegistryReadStopsBeforeCommitOrProbe`, `Verification_ExpiryDuringEnumerationCancelsBackendProbes` | Expiry at 60 seconds returned 503, stopped backend dispatch and recorded deletion rejection under event 7515. |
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
- NOT VERIFIED — unrelated integration suites and remote CI.

## Review

Two independent reviewers performed the medium two-pass review of the HTTP and persistence changes and their shared callers. Reproduced and fixed all four findings. Verification now honors the remaining authority lifetime across lookup and enumeration. Invalid operator artifacts and malformed callers produce distinct responses. Rejected deletes emit error telemetry without a tenant tag identifying the target. No unresolved or rejected findings. The repository lacks the documented `tools/tenant-isolation-surfaces.txt` and `tools/check-tenant-isolation-evidence.py`. The automated evidence check is NOT VERIFIED.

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

- [ ] [Review][Decision] Legacy pre-command `DeletionEvidence` reservation permanently pins untouched `Active` tenants — For legacy streams (`ProvisioningAttemptId is null && DeletionEvidence is null`), iteration 0 saves `DeletionEvidence` while `Tenant.Status` is still `Active` and before `_commandStore.AcceptAsync` or workflow scheduling runs (`TenantRegistryService.cs:456-465`). Any subsequent failure (`!authority.IsFresh()`, `AcceptAsync` error, CAS exhaustion, crash) leaves the untouched `Active` tenant permanently pinned so `TenantLifecycleAuthority.CanClaim` rejects all other authorized `TenantDeletion` operators with `403 OPERATOR_FORBIDDEN`. Options: (1) Roll back reservation only on deterministic pre-command abort (`!authority.IsFresh()` before `AcceptAsync`), keep pin on ambiguous `AcceptAsync` failure, and document manual recovery; (2) Keep permanent first-caller pin and require retry by the same operator or manual state repair; (3) Add explicit reservation expiry/lease or require migrating legacy streams onto the bound receipt path before deletion. Recommended: (1) — prevents pinning on guaranteed-unsubmitted aborts without risking dual-operator binding if `AcceptAsync` landed remotely.
- [ ] [Review][Decision] `MemoriesTenantAggregateAdapter` skips actor verification for legacy `Deleting` commands and never binds `DeletionEvidence.InitiatingPrincipal` to a gateway-verified actor — Unlike `RegisterTenantCommand` and `AmendTenantGrantCommand`, `MemoriesTenantAggregateAdapter.Handle(UpdateTenantLifecycleStatusCommand, ...)` skips `RequireAuthenticatedActor` on legacy `Deleting` commands even when `command.DeletionEvidence` is non-null (`MemoriesTenantAggregateAdapter.cs:36-52`), and sets `explicitRefusal: false`. For bound deletions, `TenantRegistryService.cs:438-439` passes `workflowInstanceId` (not `evidence.InitiatingPrincipal`) as `actorId`, so the EventStore gateway only authenticates the workload ID. Options: (1) Accept Server-enforced `DeletionEvidence` for Story 34.48, document the trust boundary, and add DomainService tests for current behavior; (2) Require gateway-verified human operator actor verification for bound `Deleting` commands now (cross-service protocol change); (3) Retire legacy unattested `Deleting` commands and require bound provisioning metadata before deletion. Recommended: (1) — avoids an unplanned cross-service EventStore gateway change inside Story 34.48 while accurately documenting the boundary.
- [ ] [Review][Decision] Unprojected EventStore claim owned by another operator returns `503 DAPR_UNAVAILABLE` with target `tenantId` in EventId 7515 telemetry — When EventStore already committed `Deleting` for Operator A while the Dapr snapshot is still `Active` with `DeletionEvidence == null`, Operator B passes `CanClaim` (setting `scope.TenantIdTag = tenantId` at `TenantLifecycleEndpoints.cs:496`), receives `NoOp()` from `MemoriesTenantAggregate.Handle`, retries 3x 50 ms, and gets `503 DAPR_UNAVAILABLE` (`TenantLifecycleEndpoints.cs:581`) with target `tenantId` retained in EventId `7515` (contradicting the broad telemetry statement in `## Review` line 54). Options: (1) Propagate explicit refusal from `MemoriesTenantAggregateAdapter` / `ClaimTenantDeletionAsync` to return `403 OPERATOR_FORBIDDEN` with `__rejected__`; (2) Keep `503 DAPR_UNAVAILABLE` and qualify line 54 to state only `OPERATOR_FORBIDDEN` / `OPERATOR_AUTHORITY_UNAVAILABLE` scrub `tenantId`; (3) Scrub `TenantIdTag` on line 581 too (hides tenant ID on legitimate Dapr outages). Recommended: (2) for minimal change now (or (1) if strict non-disclosure on stale-projection conflicts is required).
- [ ] [Review][Patch] Add canonical `## Change Log` table, phase test-count deltas, and backward-looking cumulative File List reconciliation (`matched 40/40`) per `story-phase-ledger.md` [`_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md:1`]
- [ ] [Review][Patch] Guard legacy reservation write against empty ETag, pass `ConcurrencyMode.FirstWrite`, check save result, and avoid consuming 1 of 3 `MaxDeletionStartRetries` iterations [`src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs:456`]
- [ ] [Review][Patch] Re-check `authority.IsFresh()` after async EventStore calls and before projecting `TenantStatus.Deleting` via `TrySaveStateAsync` [`src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs:484`]
- [ ] [Review][Patch] Align `GetTenantRegistryActivity` and `TenantDeletionWorkflow` mismatch contract so deterministic authority mismatches do not burn 5 retries or hit dead branches/mocks [`src/Hexalith.Memories.Server/Workflows/TenantDeletionWorkflow.cs:60`]
- [ ] [Review][Patch] Stop pre-seeding `DeletionEvidence` on non-deleting rows in `TenantRegistryServiceTests`, propagate `DeletionEvidence` in `CapturingCommandStore`, and add reservation/freshness/receipt/later-revision/tenant-mismatch tests [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs:442`]
- [ ] [Review][Patch] Add a post-`:496` expiry/rejection test proving `RejectedTenantErrorCodes` reverts `scope.TenantIdTag` to `__rejected__` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:102`]
- [ ] [Review][Patch] Cover untested `GetTenantRegistryActivity` ownership and pre-read input validation guards with zero `DaprClient` calls [`tests/Hexalith.Memories.Server.Tests/Activities/Tenants/GetTenantRegistryActivityTests.cs:25`]
- [ ] [Review][Patch] Assert `@event.DeletionEvidence` and add negative tests for legacy-stream and pre-upgrade `DeletionEvidence` guards plus non-`Deleting` mismatch rejection [`tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs:467`]
- [ ] [Review][Patch] Add explicit `remediation-runtime-checklist.md` applicability classification and Category 1/3/4/5 dispositions [`_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md:16`]
- [ ] [Review][Patch] Catch deadline-triggered Dapr `RpcException(StatusCode.Cancelled)` on `GetTenantForStatusGuardAsync` and return `503 OPERATOR_AUTHORITY_UNAVAILABLE` [`src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs:59`]
- [ ] [Review][Patch] Validate `MemoriesTenantAggregate.IsDeletionEvidenceValid(input.TenantId, evidence)` in `GetTenantRegistryActivity.RunAsync` [`src/Hexalith.Memories.Server/Activities/Tenants/GetTenantRegistryActivity.cs:29`]
- [ ] [Review][Patch] Expand `503 OPERATOR_AUTHORITY_UNAVAILABLE` documentation in `route-surface.md` to include malformed/invalid artifacts and 60-second expiry [`docs/operations/route-surface.md:178`]
- [ ] [Review][Patch] Fix stale line anchors (`TenantLifecycleAuthority.cs:43` -> `:45`, `TenantDeletionWorkflow.cs:30` -> `:32`) [`_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md:27`]
- [ ] [Review][Patch] Isolate `BoundTenantId != input.TenantId` and add fingerprint/revision/prefix-collision/`tenant.Id` mismatch cases in `TenantDeletionWorkflowTests` [`tests/Hexalith.Memories.Server.Tests/Workflows/TenantDeletionWorkflowTests.cs:277`]
- [ ] [Review][Patch] Advance mock ETags and test a later `OperatorArtifactRevision` retry in `DeleteTenant_SchedulingFailureRetainsBoundClaimAndRollsBackLegacyClaim` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:922`]
- [ ] [Review][Patch] Assert `persisted.DeletionEvidence` and reservation call count in `Delete_ScheduleOutage_PreservesServiceUnavailableAndDeletionOwnership` [`tests/Hexalith.Memories.Server.Tests/Endpoints/TenantLifecycleEndpointTests.cs:206`]
- [ ] [Review][Patch] Add bound-tenant mismatch (`ProvisioningAttemptId != null && DeletionWorkflowInstanceId != owner`) and EventId `7515` assertions in `DeleteTenant_RejectsConflictingClaimBeforeWorkflowLookup` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:192`]
- [ ] [Review][Patch] Assert zero `DaprClient.GetState*`, Redis, and FalkorDB calls plus audit telemetry in `Lifecycle_DistinguishesMalformedCallerFromInvalidArtifact` [`tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs:141`]
- [x] [Review][Defer] Untouched sibling `TenantLifecycleEndpoints.Grant.cs:215-220` maps artifact `WildcardNotAllowed` unconditionally to `403 OPERATOR_FORBIDDEN` [`src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs:215`] — deferred: pre-existing defect outside Story 34.48 diff; align with `IsOperatorRefusal` in `TenantLifecycleEndpoints.cs:941-949`

#### Local Review Readiness Audit (2026-12-31)

- **Artifact:** `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md`
- **Actual status:** `built` (`state: review` in `tickets.py find "34.48"`); **Evaluated prospective status:** `done` (**BLOCKED**)
- **C1 — File List:** FAIL — forward-looking `## File Scope` matches 40/40 paths in `git diff --name-status --no-renames -z 9e9d331ee9da09326463a24cf2a3a0a5329178fc af74487d`, but backward-looking cumulative File List reconciliation is missing.
- **C2 — Ledger:** FAIL — canonical `## Change Log` table, ordered phase rows, and same-unit discovery deltas are missing.
- **C3 — Status:** `built` is valid; transition to `done` is blocked until C1, C2, remediation checklist, and open review decisions/patches resolve.
- **C4 — Artifact ownership:** PASS — `tickets.py find "34.48"` resolves `epic-keep-tenant-memory-durable-and-isolated`, ticket `48`, matching frontmatter `ticket: 48`.
- **C6 — Checkpoints:** PASS — `## Verification & AC Proof` carries no `Review status`/`Review state` column and no pending rows.
- **Historical Slice Guard:** PASS — `tickets.toml` (`id = 48`) carries `Historical Context Classification` and `Slice Proof`.
- **Epic AC Verification:** PASS (with minor anchor/overclaim fixes tracked above); absence of `tools/tenant-isolation-surfaces.txt` and `tools/check-tenant-isolation-evidence.py` re-verified live.

#### Rejected

None (all 26 raw candidates verified live against `/tmp/bmad-code-review-74374swz/tree`).
