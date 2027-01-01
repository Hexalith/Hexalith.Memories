---
title: "Revalidate captured tenant authority in workflows and activities"
ticket: 46
status: built
interactive: true
review: "medium"
baseline_revision: "47b8da1b3e92125fd828a0988c64db4aed6dab53"
---

# 34.46 — Workflow authority revalidation

Ruling: Run the bounded check in Dapr worker adapters before every turn and delivery - Dapr consumes replay history as soon as the workflow returns a task - a slow authority source can delay or refuse dispatch. The workflow body stays deterministic. Preserve each original Dapr name.

Ruling: Use the existing ASP.NET Core Data Protection boundary - bind evidence to one operation and instance without persisting bearer credentials - workers must retain the same keys and application discriminator. Drain unsigned histories before upgrading. [Deployment prerequisites](../../../../../docs/operations/deployment-configuration.md#durable-workflow-authority) cover the optional read-only ring. No deployment overlay changed.

Ruling: Default `AddMemoriesEventStoreIntegration` to `MissingEventIngestionWorkflowScheduler` and refuse unsigned `IngestionInput` inside `DaprEventIngestionWorkflowScheduler` - standalone hosts without an authenticated scheduler override cannot accept or hold dedup keys for unsigned work - downstream package hosts must register an authenticated `IEventIngestionWorkflowScheduler` via `AddWorkflowScheduler<TImplementation>()` (as `ServerEventStoreIntegrationExtensions` already does).

## Verification & AC Proof

Paths below start in `src/Hexalith.Memories.Server/` unless specified. Test names refer to [WorkflowAuthorityTests](../../../../../tests/Hexalith.Memories.Server.Tests/Authentication/WorkflowAuthorityTests.cs) unless specified. The original focused run executed 27 cases; the post-patch focused run executed all 61 cases (32 discovery names) plus 38 cases in [EventIngestionServiceTests](../../../../../tests/Hexalith.Memories.EventStore.Tests/EventIngestionServiceTests.cs) and 83 cases in [TenantRegistryServiceTests](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs).

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
|---|---|---|---|
| R9 | `Authentication/Durable/ActivityScope.cs:24`, `Authentication/Durable/WorkflowAuthorityCapture.cs:129`, `../Hexalith.Memories.EventStore/MissingEventIngestionWorkflowScheduler.cs:11`, `../Hexalith.Memories.EventStore/DaprEventIngestionWorkflowScheduler.cs:31` | `DenyMissingAndConflictingSubjectsBeforeAcceptingACommand`, `LifecycleAuthorityCannotAuthorizeOtherTenantsOrOrdinaryActivities`, `DefaultHostService_WithoutAuthenticatedSchedulerOverride_RefusesAcceptanceAndReleasesDedupReservation`, `StandaloneDaprScheduler_UnsignedMappedInput_RefusesBeforeDaprAndReleasesDedupReservation` | Missing or ambiguous subjects returned 403. Foreign tenant, mixed batch and ordinary work under deletion authority were refused. Standalone EventStore hosts without an authenticated scheduler override or unsigned `DaprEventIngestionWorkflowScheduler` inputs fail closed without accepting, calling Dapr, or holding dedup reservations. |
| FR44 (partial) | `Authentication/Durable/WorkflowBinding.cs:36`, `EventStoreIntegration/PubSubDeliveryAdmission.cs:110`, `Tenants/TenantRegistryService.cs:376` | `ScheduleOverwritesForgedProofAndBindsOnlyAuthenticatedSubjectAndTenant`, `WorkloadMustRemainGrantedAndActiveOnEachDelivery`, `ClaimTenantDeletionAsync_LegacySharedReservation_ExpiredCreatorCannotClearActiveSubmitterAndForeignOperatorCannotTakeOver` | Evidence survived serialization. Forged, substituted and revoked bindings failed. Shared legacy deletion reservations persist exclusive submission ownership before `AcceptAsync` so expired creators cannot clear active submitters and foreign operators cannot take over. Only durable workflows and activities are covered. |
| NFR10 | `Authentication/Durable/AuthorityWindow.cs:13`, `Authentication/Durable/ActivityAuthority.cs:64,127,162`, `Authentication/AdmissionAuthorityFreshness.cs:238` | `RenewableOperatorEvidenceSurvivesItsOriginalCacheExpiry`, `InFlightWorkStopsOnFailedRefreshOrBeforeAnUnresponsiveRefreshExpires`, `PauseAfterInitialAuthorityDecisionRefusesExpiredEvidenceBeforeAnyWork`, `PauseAfterRenewalDecisionStopsInFlightWorkWhenEvidenceExpires`, `LateRenewalAfterPriorWindowWallExpiryCannotResurrectExpiredAuthority` | Renewed beyond the first 60 seconds while anchoring both wall and monotonic clocks to the evidence observation across initial validation and renewal. Pauses past expiry on either or both clocks stop dispatch with zero work, and late renewals cannot resurrect an expired window. No system-wide qualification. |
| AD-4 | `Authentication/Durable/AuthorizedWorkflow.cs:25`, `Workflows/AnnotationProjectionWorkflow.cs:47`, `Ingestion/WorkflowPayloadLedger.cs:16`, `Ingestion/DaprWorkflowPayloadStore.cs:91` | `ReviewedWorkflowStartExceptions_PreserveCapturedStateAndClaimCheckBoundaries`, `AnnotationChildHasIndependentInstanceProof`, `DelayedPayloadLedgerReservationSettlesOnCancelPreservesPeerAndRetainsAmbiguousSave`, `PayloadSaveStopsAfterAcknowledgedWriteWhenWallClockExpiresBeforeFencedCleanup` | Preserved dispatch ordering. The child accepted only its own proof. Cancelled payload ledger reservations observe the Redis reply, settle only the exact unsubmitted write ID (preserving peers and enabling purge), and retain ambiguous Dapr saves. |
| AD-5 | `Authentication/Durable/WorkflowAuthority.cs:29`, `Hosting/MemoriesServerServiceCollectionExtensions.cs:148`, `Ingestion/SourcePublicationVisibility.cs:71`, `Ingestion/SourcePublicationVisibility.Revision.cs:115`, `Ingestion/RedisProjectionFence.cs:247,515,583` | `ReplayedTurnRechecksActiveStateBeforeSchedulingAgain`, `WorkloadMustRemainGrantedAndActiveOnEachDelivery`, `ProjectionWriteRechecksAuthorityAfterScopeReadBeforeIssuingLua`, `IndexSyntacticActivityRevocationBeforeMetadataWritePreventsSecondMutation`, `DeleteAllPairsRechecksAuthorityAfterObserveErasureBeforeDeleteScript`, `DeleteCompatibilityHashesStopsBeforeRedisLuaWhenAuthorityExpiredOrCanceled` | Rejected inactive, missing and stale state, removed grant, remapped and unlisted app IDs. Every projection write, metadata stamp, compatibility delete, and pair erasure rechecks authority after reads immediately before mutating Redis. The isolated development command store reads its own commits only for bearer work and cannot grant workload membership. |
| AC1 — captures an explicit tenant authority | `Authentication/Durable/WorkflowAuthorityCapture.cs:26`, `../Hexalith.Memories.Contracts/V1/WireContractRegister.json:217,279`, `../Hexalith.Memories.EventStore/EventStoreIntegrationServiceCollectionExtensions.cs:88` | `MissingAuthorityRefusesFirstTurnAndReplayBeforeAnyActivity`, Contracts suite (68 cases), `DefaultHostService_WithoutAuthenticatedSchedulerOverride_RefusesAcceptanceAndReleasesDedupReservation` | Both turns refused before activity dispatch. Standalone EventStore default path refuses unsigned scheduling and releases dedup reservations. The V1 register and round-trip checks passed. |
| AC2 — resumes or any activity begins | `Hosting/MemoriesWorkflowRegistration.cs:32`, `Authentication/Durable/AuthorizedActivity.cs:43` | `EveryDaprRegistrationUsesTheGuardUnderItsOriginalName`, `DirectAndTraceLinkedDeliveriesReadTheOwnerAndRejectRevokedAuthority`, `PendingFirstDeliveryRequiresTheSameRunningOwner` | All 13 workflows and 75 activities used guarded registrations. Direct, trace-linked, and pending-first deliveries revalidated the running owner and refused revoked authority. |
| AC3 — refreshes authority or stops | `Authentication/Durable/ActivityAuthority.cs:64,127,162`, `Activities/Tenants/DeleteRedisVectorActivity.cs:60`, `Ingestion/TenantIngestionOwnership.cs:143`, `Adapters/FalkorDb/FalkorDbConsistencyGraphStoreAdapter.cs:77`, `Activities/Cases/ProjectCaseGraphActivity.cs:25`, `Activities/Cases/ProjectAnnotationGraphActivity.cs:26`, `Activities/Cases/DeleteMemoryUnitProjectionActivity.cs:143` | `RevocationDuringFirstDropPreventsEverySubsequentCommand`, `CancellationDuringGraphWriteSettlesOnlyAnAcknowledgedCommand`, `UnprovableRemainingTimeRefusesWorkBeforeDispatch`, `ConsistencyGraphReMergeTracksEveryQueryUnderTenantOperationsAndBlocksPrematurePurge`, `CaseAndAnnotationGraphActivitiesTrackEveryMutationAndBlockPrematurePurge`, `DeleteMemoryUnitGraphTombstoneWriteBlocksTenantPurgeUntilSettled` | Stopped after the first issued command. Settled known graph outcomes by exact ID and retained ambiguous ones. Consistency graph re-merges, case/annotation graph projections, and graph tombstone writes all register durable tenant operations (with case/unit scope where applicable) so delayed replies block premature purge and stop subsequent dispatches. |
| AC4 — bound operator principal and its single bound tenant | `Authentication/Durable/WorkflowAuthority.cs:70`, `Tenants/TenantRegistryService.cs:376,718,737` | `LifecycleRequiresExactOperationAndOriginalOperatorWithoutActiveTenant`, `RemovalRedeliveryAcceptsAbsenceButRefusesReplacementEvenForTheSameTenant`, `ClaimTenantDeletionAsync_LegacySharedReservation_ExpiredCreatorCannotClearActiveSubmitterAndForeignOperatorCannotTakeOver`, `ClaimTenantDeletionAsync_LegacyReservation_ExpiredBeforeAccept_ClearsReservation` | Rechecked operation, issuer, subject, canonical principal and tenant without requiring Active. An absent terminal row was safe to acknowledge; a replacement was preserved. Exclusive legacy submission ownership prevents expired creators from clearing active submitters while preserving cleanup for genuinely unsubmitted reservations. |

## Cross-Tenant Negative Evidence

**Surfaces:** Workflow scheduling, EventStore standalone scheduling, authenticated tenant and subject, Dapr dispatch, workload grants, lifecycle operator claims, tenant registry deletion claim and removal, payload ledger, projection visibility/erasure, and Redis/FalkorDB graph activity dispatch. Covers denial before dependency access from Story 20.2 and isolation from Story 24.3.
**Tests:** `ScheduleOverwritesForgedProofAndBindsOnlyAuthenticatedSubjectAndTenant`, `DirectAndTraceLinkedDeliveriesReadTheOwnerAndRejectRevokedAuthority`, `LifecycleAuthorityCannotAuthorizeOtherTenantsOrOrdinaryActivities`, `DefaultHostService_WithoutAuthenticatedSchedulerOverride_RefusesAcceptanceAndReleasesDedupReservation`, `ClaimTenantDeletionAsync_LegacySharedReservation_ExpiredCreatorCannotClearActiveSubmitterAndForeignOperatorCannotTakeOver`
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Authentication.WorkflowAuthorityTests -class Hexalith.Memories.Server.Tests.Tenants.TenantRegistryServiceTests -noLogo && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.EventStore.Tests/bin/Release/net11.0/Hexalith.Memories.EventStore.Tests.dll -class Hexalith.Memories.EventStore.Tests.EventIngestionServiceTests -noLogo`
**Result:** Original focused run passed 27 cases in `WorkflowAuthorityTests` (zero skipped). Post-patch Release runs passed 61/61 cases (32 discovery names) in `WorkflowAuthorityTests`, 83/83 cases (54 discovery names) in `TenantRegistryServiceTests`, and 38/38 cases (28 discovery names) in `EventIngestionServiceTests` with zero skipped. A tenant substitution never reached scheduling; mismatched activity input stopped before the committed tenant read or business activity; unsigned standalone EventStore deliveries never reached Dapr; and foreign operators could not take over active legacy deletion reservations.

## Verification commands

### Prior build verification (preserved)

Ran in disposable copies under `run-with-temp` with .NET 11. Build each focused assembly with `dotnet build tests/<project> --configuration Debug`.

- `dotnet build Hexalith.Memories.slnx --configuration Release --nologo -v:q` passed with zero warnings and errors.
- `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract` passed 7,704 tests across nine projects.
- `python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json` passed with 46,695 of 55,382 lines covered (84.31%, required 76.50%).
- Temporary Kestrel probe against Server with test dependencies returned 403 before case command or projection and 400 for supplied workflow evidence. A live Dapr 1.19.3 worker with controlled tenant reads and Redis confirmed zero writes without proof, then one authorized write and denial on the next turn after revocation. A second process using the same profile recovered a delayed start. Logs are local under `TestResults/34-46/`.
- Ran the following selections with `I=Hexalith.Memories.IntegrationTests`, Dapr token enforcement enabled, and no inherited application or Dapr token. The 42 distinct tests passed across runs.

```bash
unset DAPR_API_TOKEN APP_API_TOKEN
export DAPR_API_TOKEN_MODE=enabled DiffEngine_Disabled=true
I=Hexalith.Memories.IntegrationTests
assembly="tests/$I/bin/Debug/net11.0/$I.dll"
dotnet exec "$assembly" \
  -class "$I.Fixtures.AspireOperatorSecretsFixtureTests" \
  -class "$I.Tenants.TenantDeletionIntegrationTests" \
  -class "$I.Tenants.TenantProvisioningIntegrationTests" \
  -class "$I.Tenants.TenantIsolationIntegrationTests" \
  -class "$I.Tenants.TenantContextEnforcementIntegrationTests" \
  -class "$I.Tenants.TrustedInternalAdmissionIntegrationTests"
dotnet exec "$assembly" -parallel none \
  -method "$I.Tenants.TrustedInternalAdmissionIntegrationTests.CommittedTenantAuthorityControlsMtlsInvocationWhileRegistryIsStale" \
  -method "$I.Ingestion.GoogleAdmissionDeadlineIntegrationTests.GoogleProviderRetryAfterSurvivesWorkerRestart" \
  -method "$I.Ingestion.EmbeddingProviderFailureIntegrationTests.ProviderHttpDateSurvivesWorkerRestartWithoutAnEarlyProviderCall"
dotnet exec "$assembly" -parallel none \
  -method "$I.Ingestion.EmbeddingProviderFailureIntegrationTests.ProviderHttpDateSurvivesWorkerRestartWithoutAnEarlyProviderCall"
```

The first selection passed 39 of 40. Two attempts failed to start the trusted fixture, one with an incomplete EventStore build in a linked copy and one during Dapr placement startup. With local project copies and serial execution, the mTLS and Google methods passed. The Ollama method timed out awaiting the limiter state while repeated HTTP 500 retries delayed EventStore reads past the provider deadline. Its isolated rerun passed after a rebuild without instrumentation. The HTTP 500 responses did not recur in the diagnostic run. Their cause remains unconfirmed. Both providers observed the durable deadline after restart, retried within five seconds and indexed both tenants’ units.

### Post-patch fresh verification (2027-01-01)

Ran directly in the active checkout after applying all 7 code-review patches and all 4 post-review fixes:

- `dotnet build Hexalith.Memories.slnx --configuration Release --nologo -v:q` passed with 0 warnings and 0 errors (10.18s).
- `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract` passed **7,805 tests** across all 9 unit/contract projects with 0 failures and 0 skips (`Contracts.Tests`: 799, `Server.Tests`: 5,153, `DerivedStores.Tests`: 24, `AccessTelemetry.Tests`: 267, `Cli.Tests`: 513, `Mcp.Tests`: 133, `EventStore.Tests`: 331, `Web.Tests`: 562, `DomainService.Tests`: 23).
- `python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json` passed with **47,478 of 55,977 lines covered (84.82%, required ≥ 76.50%)** across 9 unique Cobertura reports.
- Focused Release xUnit v3 discovery vs execution checks (`DiffEngine_Disabled=true`):
  - `EventIngestionServiceTests`: 28 discovery names (`-list tests`), 38/38 executed cases passed.
  - `WorkflowAuthorityTests`: 32 discovery names (`-list tests`), 61/61 executed cases passed.
  - `TenantRegistryServiceTests`: 54 discovery names (`-list tests`), 83/83 executed cases passed.
  - `IngestionWorkflowDeterminismGuardTests`: 25/25 executed cases passed.
  - `WireContractRegisterTests` + `IngestionInputSerializationTests`: 68/68 executed cases passed.
- Focused Docker-backed integration run against live Redis Stack, FalkorDB, and Aspire/Dapr 1.19.3 (`unset DAPR_API_TOKEN APP_API_TOKEN; export DAPR_API_TOKEN_MODE=enabled DiffEngine_Disabled=true`):
  - `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --nologo -v:q` passed with 0 warnings and 0 errors.
  - `dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -parallelMode none -class Hexalith.Memories.IntegrationTests.Ingestion.TenantIngestionLifecycleIntegrationTests -class Hexalith.Memories.IntegrationTests.EventStoreIntegration.CloudEventWorkflowReplayIntegrationTests -class Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests -noLogo` passed **224/224 cases** (0 errors, 0 failed, 0 skipped; 57.65s), verifying live Redis/FalkorDB Lua execution (`#KEYS>=4` / `#KEYS==5` in `TenantIngestionOwnership.TryBeginOperationAsync`), `FalkorDbConsistencyGraphStoreAdapter`, `ProjectAnnotationGraphActivity`, `DeleteMemoryUnitProjectionActivity`, `SourcePublicationVisibility`, `RedisProjectionFence`, and sealed standalone `DaprEventIngestionWorkflowScheduler` replay.

## Epic AC Verification

Verified 2027-01-01 against `main` (`1b673a91` plus Story 34.46 review patches). `SPINE` is `_bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md`; `REGISTRATION` is `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| Durable work "carries an explicit tenant authority captured at initiation" | Location/design | `grep -n -o -F 'carries an explicit tenant authority captured at initiation' "$SPINE"` | Present in the AD-5 rule at line 147 (previously line 119 at `3e18d0dc`). Implemented by `WorkflowAuthorityCapture`, `AuthorizedWorkflowClient`, and `WorkflowAuthority` fields on every workflow input. | `confirmed` |
| "captured configuration is not authority" | Location/design | `grep -n -o -F 'captured configuration is not authority' "$SPINE"` | Present at line 147 (previously line 119 at `3e18d0dc`). Enforced by `WorkflowBinding` and `AuthorizedWorkflow` independent of `WorkflowConfiguration` and `IngestedBy`. | `confirmed` |
| Durable work "fails closed when the tenant is not `Active`, is erased, or is absent from the initiating principal's grant" | Location/design | `grep -n -o -F "fails closed when the tenant is not \`Active\`, is erased, or is absent from the initiating principal" "$SPINE"` | Present at line 147 (previously line 119 at `3e18d0dc`). Enforced by `WorkflowAuthority.RequireAsync` + `ActivityAuthority` on every turn, activity, projection write, and graph mutation. | `confirmed` |
| Lifecycle and erasure workflows "revalidate that operator principal — not the tenant — at every resume and activity boundary" | Location/design | `grep -n -o -F 'revalidates that operator principal — not the tenant — at every resume and activity boundary' "$SPINE"` | Present at line 147 (previously line 119 at `3e18d0dc`). Enforced by `WorkflowAuthority.RequireAsync` (`binding.Operator`) and `AuthorizedActivity` (`GetTenantRegistryActivity.RequireClaimAsync`). | `confirmed` |
| "12 workflows and 57 activities are registered in one file" | Quantitative/location | `rg -c 'RegisterWorkflow<' "$REGISTRATION"`; `rg -c 'RegisterActivity<' "$REGISTRATION"`; `rg -l -e 'RegisterActivity<' -e 'RegisterWorkflow<' src --type cs` | **13 workflows and 75 activities**, all registered in `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs` (extracted from `MemoriesServerServiceCollectionExtensions.cs` after `3e18d0dc` as subsequent stories added workflows/activities). All 13 and 75 are guarded by `AuthorizedWorkflow<T>` / `AuthorizedActivity<T>` and enforced by `EveryDaprRegistrationUsesTheGuardUnderItsOriginalName`. | `corrected` (live count updated from `12`/`57` in `MemoriesServerServiceCollectionExtensions.cs` at `3e18d0dc` to `13`/`75` in `MemoriesWorkflowRegistration.cs`; scope unchanged — the inventory gate dynamically covers every `IWorkflow`/`IWorkflowActivity` type in the assembly) |
| "No workflow or activity checks tenant state today" | Existence/absence | `rg -n 'AuthorizedWorkflow<|AuthorizedActivity<' "$REGISTRATION"` | Creation-time baseline gap was confirmed at `3e18d0dc`; now remediated — all 13 workflows and 75 activities route through `AuthorizedWorkflow<T>` / `AuthorizedActivity<T>` and `WorkflowAuthority.RequireAsync`. | `confirmed` (baseline gap now implemented) |
| "Workflow inputs carry no captured authority" | Existence/absence | `rg -n 'WorkflowAuthority' src/Hexalith.Memories.Contracts/V1/ src/Hexalith.Memories.Server/Workflows/ src/Hexalith.Memories.Server/Activities/Cases/ src/Hexalith.Memories.Server/DerivedStores/` | Creation-time baseline gap was confirmed at `3e18d0dc`; now remediated — `WorkflowAuthority` is present on all 12 workflow inputs (`IngestionInput`, `TenantDeletionInput`, `TenantProvisioningWorkflowInput`, `AnnotationProjectionInput` + `ChildAuthority`, `CaseDeletionProjectionInput`, `MemoryUnitDeletionProjectionInput`, `ProjectCaseCreatedInput`, `ConsistencyRepairInput`, `ConsistencyVerificationInput`, `DerivedStoreCorrectionWorkflowInput`, `NaturalLanguageEmbeddingRetryInput`, `RestoreWorkflowInput`) and reserved at `WireContractRegister.json:217,279` (`TenantGrantWorkflowInput` carries operator evidence validated in `WorkflowAuthority`). | `confirmed` (baseline gap now implemented) |

## Remediation Runtime Checklist

Applicable — Story 34.46 modifies Dapr workflow and activity registration (`MemoriesWorkflowRegistration.cs`), child-workflow authority handoff (`AnnotationProjectionWorkflow.cs`), activity/projection cleanup and erasure (`WorkflowPayloadLedger.cs`, `DaprWorkflowPayloadStore.cs`, `SourcePublicationVisibility*.cs`, `RedisProjectionFence.cs`, `DeleteMemoryUnitProjectionActivity.cs`, `TenantIngestionOwnership.cs`, `FalkorDbConsistencyGraphStoreAdapter.cs`, `ProjectCaseGraphActivity.cs`, `ProjectAnnotationGraphActivity.cs`, `RepairUnitActivity.cs`), EventStore preflight dedup compensation (`MissingEventIngestionWorkflowScheduler.cs`, `DaprEventIngestionWorkflowScheduler.cs`), and legacy tenant deletion claim ownership (`TenantRegistryService.cs`).

| Category | Status | Evidence |
| --- | --- | --- |
| 1 — Dapr workflow activity registration | Passed | `MemoriesWorkflowRegistration.cs` registers all 13 workflows (`AuthorizedWorkflow<T>`) and 75 activities (`AuthorizedActivity<T>`) under their original Dapr names. Verified by `EveryDaprRegistrationUsesTheGuardUnderItsOriginalName`, `DirectAndTraceLinkedDeliveriesReadTheOwnerAndRejectRevokedAuthority`, `ReplayedTurnRechecksActiveStateBeforeSchedulingAgain`, and live Dapr 1.19.3 execution in `CloudEventWorkflowReplayIntegrationTests` (passed). |
| 2 — Observed child workflows | Passed | `AnnotationProjectionWorkflow.cs:117` awaits its child `IngestionWorkflow` carrying the independent `ChildAuthority` proof captured before parent scheduling. Verified by `AnnotationChildHasIndependentInstanceProof` and `IngestionWorkflowDeterminismGuardTests` (25/25 passed). |
| 3 — Owner-checked cleanup and dedup | Passed | `WorkflowPayloadLedger.BeginAsync` / `CancelUnsubmittedWriteAsync` settle only exact unsubmitted `writeId` entries on cancellation while preserving peers and ambiguous Dapr saves (`DelayedPayloadLedgerReservationSettlesOnCancelPreservesPeerAndRetainsAmbiguousSave`); `SourcePublicationVisibility` and `RedisProjectionFence` recheck authority after reads before Lua writes/deletes (`ProjectionWriteRechecksAuthorityAfterScopeReadBeforeIssuingLua`, `IndexSyntacticActivityRevocationBeforeMetadataWritePreventsSecondMutation`, `DeleteAllPairsRechecksAuthorityAfterObserveErasureBeforeDeleteScript`, `DeleteCompatibilityHashesStopsBeforeRedisLuaWhenAuthorityExpiredOrCanceled`); `TenantIngestionOwnership.GraphWriteAsync` tracks consistency re-merges, case/annotation projections, and graph tombstone writes under `Operations(tenant)` (`ConsistencyGraphReMergeTracksEveryQueryUnderTenantOperationsAndBlocksPrematurePurge`, `CaseAndAnnotationGraphActivitiesTrackEveryMutationAndBlockPrematurePurge`, `DeleteMemoryUnitGraphTombstoneWriteBlocksTenantPurgeUntilSettled`); `MissingEventIngestionWorkflowScheduler` / `DaprEventIngestionWorkflowScheduler` release preflight dedup keys on unsigned refusal (`DefaultHostService_WithoutAuthenticatedSchedulerOverride_RefusesAcceptanceAndReleasesDedupReservation`, `StandaloneDaprScheduler_UnsignedMappedInput_RefusesBeforeDaprAndReleasesDedupReservation`); `TenantRegistryService.ClaimTenantDeletionAsync` enforces CAS exclusive submission ownership (`ClaimTenantDeletionAsync_LegacySharedReservation_ExpiredCreatorCannotClearActiveSubmitterAndForeignOperatorCannotTakeOver`). Cross-tenant negative evidence attached above. |
| 4 — Rollback marker and staging-artifact preservation | Passed | Unsubmitted legacy deletion cleanup preserves operator claim when any submitter took ownership (`ClaimTenantDeletionAsync_LegacySharedReservation_ExpiredCreatorCannotClearActiveSubmitterAndForeignOperatorCannotTakeOver`) while restoring unreserved `Active` state for genuinely unsubmitted reservations (`ClaimTenantDeletionAsync_LegacyReservation_ExpiredBeforeAccept_ClearsReservation`); ambiguous Dapr payload saves and delayed FalkorDB graph writes stay fenced in `PendingKey` / `Operations(tenant)` so purge never erases prematurely (`DelayedPayloadLedgerReservationSettlesOnCancelPreservesPeerAndRetainsAmbiguousSave`, `ProjectionRevisionFenceIntegrationTests` 199/199 passed). |
| 5 — File List reconciliation | Passed | Satisfied by `## Change Log` and `## File List` below (`matched 144/144` Story 34.46 owned paths plus 59 documented external exclusions accounting for all 203 paths since `47b8da1b3e92125fd828a0988c64db4aed6dab53`). |

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2027-01-01 | `create-story` | Policy adoption baseline recorded retroactively during review-patch remediation (original cumulative baseline `47b8da1b3e92125fd828a0988c64db4aed6dab53`, owner Administrator). Pre-implementation baseline discovery counts at `47b8da1b` were not captured when `6aad6e5a` began and are not reconstructed. | Pre-`6aad6e5a` baseline discovery at `47b8da1b`: unavailable (historical commit baseline not snapshotted at story start; owner: Administrator; consequence: cumulative story delta from `47b8da1b` is unavailable; reopen trigger: full historical baseline replay if ever required). Pre-patch baseline captured at `1b673a91` before applying 2027-01-01 review patches: `EventIngestionServiceTests` 26 test names (36 cases), `WorkflowAuthorityTests` 20 test names (40 cases), `TenantRegistryServiceTests` 53 test names (81 cases) via `DiffEngine_Disabled=true dotnet exec ... -list tests -noLogo`. | Adoption baseline `47b8da1b3e92125fd828a0988c64db4aed6dab53`; no prior File List existed before this adoption row. |
| 2027-01-01 | `dev-story` | Implemented Story 34.46 durable workflow and activity authority capture, guarded Dapr registration, live revalidation, renewal, and worker restart/pending-state hardening (`6aad6e5a`, `7559ea05`, `5412bc79`, `1b673a91`). | Recorded in prior handoff and 2027-01-01 review: `WorkflowAuthorityTests` 27 cases in initial build, expanded to 20 test names / 40 cases at `1b673a91`; 7,704 Release non-integration cases across 9 projects (`84.31%` coverage); 42 targeted integration cases across runs. Exact per-commit discovery deltas against `47b8da1b` unavailable (not snapshotted during initial build; owner: Administrator; consequence: historical dev-phase delta unmeasured; reopen trigger: none — superseded by post-patch live counts below). | Reconciled into cumulative `## File List` below (`127` Story 34.46 paths across `6aad6e5a`, `7559ea05`, `5412bc79`, `1b673a91`, with concurrent Story 34.48, Story 34.47, Epic 34 planning, submodule pointer sync, and Hexalith.CiCd paths isolated in `### File List Exclusions`). |
| 2027-01-01 | `code-review` | Addressed all 7 open `[Review][Patch]` items from the 2027-01-01 Code Review plus 4 defects found by independent post-patch medium two-pass review: defaulted `AddMemoriesEventStoreIntegration` to `MissingEventIngestionWorkflowScheduler` and guarded `DaprEventIngestionWorkflowScheduler` against unsigned inputs; preserved and settled exact unsubmitted `WorkflowPayloadLedger` reservations on cancellation (and `DaprWorkflowPayloadStore` stop/post-write checkpoints); carried activity deadline tokens and post-read checkpoints through `SourcePublicationVisibility`, `RedisProjectionFence` (including `DeleteCompatibilityHashesAsync`), and projection/erasure activities; tracked consistency graph re-merges, `ProjectCaseGraphActivity`, `ProjectAnnotationGraphActivity`, `RepairUnitActivity.DeleteGraphNodeAsync`, and `DeleteMemoryUnitProjectionActivity` graph tombstones under `TenantIngestionOwnership.GraphWriteAsync`; anchored both wall and monotonic clocks via `AuthorityWindow` and closed the `ActivityAuthority.RenewAsync` prior-window TOCTOU; persisted CAS exclusive legacy deletion submission ownership (`LegacyDeletionReservationOwner`/`LegacyDeletionSubmissionOwner`); and completed Change Log, File List, Remediation Runtime Checklist, and Epic AC Verification sections. | Comparable Release xUnit v3 discovery names (`-list tests -noLogo`, `^Hexalith\.`) and executed cases (`1b673a91` -> post-patch): `EventIngestionServiceTests` 26 -> 28 test names (`+2`) / 36 -> 38 executed cases (`+2`); `WorkflowAuthorityTests` 20 -> 32 test names (`+12`) / 40 -> 61 executed cases (`+21`); `TenantRegistryServiceTests` 53 -> 54 test names (`+1`) / 81 -> 83 executed cases (`+2`). Full Release 9-project unit/contract suite (`bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract`): 7,805 passed, 0 failed, 0 skipped, union line coverage 47,478/55,977 (84.82%, required ≥ 76.50%). External concurrent Story 34.47 working-tree test additions (`TelemetrySnapshotCacheTests`, `TenantMetricsServiceTests`) also ran in the 9-project total and are excluded from 34.46's focused class deltas above. Docker integration run (`TenantIngestionLifecycleIntegrationTests`, `CloudEventWorkflowReplayIntegrationTests`, `ProjectionRevisionFenceIntegrationTests`): 224/224 passed, 0 failed, 0 skipped. | `matched 144/144` Story 34.46 owned paths (`git diff --name-status --no-renames -z 47b8da1b3e92125fd828a0988c64db4aed6dab53 --` plus `git ls-files --others --exclude-standard -z` yields 203 total paths: 144 owned in `## File List` + 59 excluded with named owners and reasons in `### File List Exclusions`; disjoint and exhaustive). |

## File List

Cumulative Story 34.46 paths since `47b8da1b3e92125fd828a0988c64db4aed6dab53` (144 paths; 0 renames):

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-revalidate-captured-tenant-authority-in-workflows-and-activi-result.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml`
- `docs/dev/eventstore-integration.md`
- `docs/dev/ingestion-workflow-determinism.md`
- `docs/operations/deployment-configuration.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Contracts/V1/IngestionInput.cs`
- `src/Hexalith.Memories.Contracts/V1/TenantDeletionInput.cs`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `src/Hexalith.Memories.EventStore/DaprEventIngestionWorkflowScheduler.cs`
- `src/Hexalith.Memories.EventStore/EventStoreIntegrationBuilder.cs`
- `src/Hexalith.Memories.EventStore/EventStoreIntegrationServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.EventStore/MissingEventIngestionWorkflowScheduler.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/AnnotationProjectionInput.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/CaseDeletionProjectionInput.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/DeleteCaseProjectionActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/DeleteCaseRouteMappingsActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/MemoryUnitDeletionProjectionInput.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/ProjectAnnotationGraphActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/ProjectCaseCreatedInput.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/ProjectCaseGraphActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/ScheduleAnnotationIngestionActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/CleanupGraphActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/CleanupSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/CleanupSyntacticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/EnumerateMemoryUnitIdsActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexGraphActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexNaturalLanguageSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticChunksActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSyntacticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/RepairUnitActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/VerifyConsistencyActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/AdmitSourceInventoryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/CheckIdempotencyActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/CleanupWorkflowPayloadsActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/ExtractContentActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/FetchUrlActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateChunkEmbeddingsActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateNaturalLanguageDescriptionActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/PauseSourceInventoryProducerActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/PersistFailedUnitActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/PublishRefreshActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/QueueNaturalLanguageEmbeddingRetryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/ReconcileRefreshPublicationActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/RecordSourceInventoryCandidateActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/RecordSourceInventoryOutputActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/SaveDedupKeyActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/SetSourceInventorySchedulingActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Restore/DeleteRestoreStagingActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreReindexBatchActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreReindexUnitActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/AmendTenantGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/DeleteFalkorDbBatchActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/DeleteFalkorDbGraphActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/DeleteRedisVectorActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/DeleteRedisVectorIndexActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/DeleteTenantDataKeysActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/GetTenantRegistryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/InitializeTenantRegistryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/MaterializeTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/ProvisionFalkorDbActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/ProvisionRediSearchActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/ProvisionRedisVectorActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/ProvisioningActivityOwnership.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/ReconcileTenantProvisioningMutationActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/RemoveTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/RemoveTenantRegistryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/UpdateTenantStatusActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/ValidateTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/VerifyTenantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/VerifyTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/WorkflowTraceLinkedActivity.cs`
- `src/Hexalith.Memories.Server/Adapters/FalkorDb/FalkorDbConsistencyGraphStoreAdapter.cs`
- `src/Hexalith.Memories.Server/Admission/CompleteAdmittedWorkBatchActivity.cs`
- `src/Hexalith.Memories.Server/Admission/StartAdmittedWorkActivity.cs`
- `src/Hexalith.Memories.Server/Admission/StartAdmittedWorkBatchActivity.cs`
- `src/Hexalith.Memories.Server/Authentication/AdmissionAuthorityFreshness.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/ActivityAuthority.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/ActivityScope.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/AuthorityWindow.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/AuthorizedActivity.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/AuthorizedActivityContext.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/AuthorizedWorkflow.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/AuthorizedWorkflowClient.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/WorkflowAuthority.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/WorkflowAuthorityCapture.cs`
- `src/Hexalith.Memories.Server/Authentication/Durable/WorkflowBinding.cs`
- `src/Hexalith.Memories.Server/Consistency/ConsistencyWorkflowService.cs`
- `src/Hexalith.Memories.Server/DerivedStores/ApplyDerivedStoreCorrectionActivity.cs`
- `src/Hexalith.Memories.Server/DerivedStores/DerivedStoreCorrectionWorkflowInput.cs`
- `src/Hexalith.Memories.Server/DerivedStores/PromoteDerivedStoreSourceArtifactActivity.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/ConsistencyEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/DerivedStoreEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/ImportEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/InMemoryMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs`
- `src/Hexalith.Memories.Server/Hosting/CandidateCaseFixture.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs`
- `src/Hexalith.Memories.Server/Ingestion/DaprWorkflowPayloadStore.cs`
- `src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.Revision.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.cs`
- `src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs`
- `src/Hexalith.Memories.Server/Ingestion/WorkflowPayloadLedger.cs`
- `src/Hexalith.Memories.Server/Serialization/PersistenceModelMapper.cs`
- `src/Hexalith.Memories.Server/Serialization/StoredTenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs`
- `src/Hexalith.Memories.Server/Workflows/AnnotationProjectionWorkflow.cs`
- `src/Hexalith.Memories.Server/Workflows/ConsistencyRepairInput.cs`
- `src/Hexalith.Memories.Server/Workflows/ConsistencyVerificationInput.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/NaturalLanguageEmbeddingRetryInput.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/RestoreWorkflowInput.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflowInput.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.EventStore.Tests/EventIngestionServiceTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/CloudEventWorkflowReplayIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/CounterStageBarrierWorker.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/CounterStageWorkflowRegistrations.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/GrantedWorkerCollection.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/GrantedWorkerFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/EmbeddingProviderFailureIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/GoogleAdmissionDeadlineIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryFailureIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantIngestionLifecycleIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantWorkAdmissionIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantProvisioningIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/ProvisioningActivityTestSetup.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/WorkflowAuthorityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Consistency/ConsistencyAdapterSubstitutionContractTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Consistency/ConsistencyInspectionServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs`

### File List Exclusions

- `.github/hexalith-ci.json` — owner: Hexalith.CiCd; centrally delivered CI/CD workflow/config update in `fb01f93c`.
- `.github/workflows/ci.yml` — owner: Hexalith.CiCd; centrally delivered CI/CD workflow/config update in `fb01f93c`.
- `.github/workflows/release.yml` — owner: Hexalith.CiCd; centrally delivered CI/CD workflow/config update in `fb01f93c`.
- `_bmad-output/initiative-memories/deferred-work.md` — owner: Story 34.48; Story 34.48 deferred-work update committed alongside 34.46 in `6aad6e5a` and already reconciled in Story 34.48.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md` — owner: Epic 34 planning (`899ebf5f`); concurrent epic planning doc update outside Story 34.46 scope.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-for-tenant-deletion-and-verificat-result.md` — owner: Story 34.48; Story 34.48 result and closure updates in `6aad6e5a`, `f40a0de6`, and `1b673a91`.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-revalidate-tenant-authority-in-actors-timers-and-background-result.md` — owner: Story 34.47; concurrent Story 34.47 result file in `ac817c13`, `4ef6d6e3`, and `1b673a91`.
- `references/Hexalith.AI.Tools` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.Builds` — owner: Hexalith.CiCd; centrally delivered Builds gitlink in `fb01f93c` and preserved unrelated local working-tree modification.
- `references/Hexalith.CiCd` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.Commons` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.EventStore` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.FrontComposer` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.McpCli` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.Platform` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.PolymorphicSerializations` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `references/Hexalith.Tenants` — owner: Repository maintainer (`7559ea05`); concurrent root submodule pointer sync outside Story 34.46 scope.
- `src/Hexalith.Memories.Server/Actors/CorpusStatisticsActor.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionReconciler.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `src/Hexalith.Memories.Server/Authentication/BackgroundTenantAuthority.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `src/Hexalith.Memories.Server/Authentication/BackgroundTenantLease.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `src/Hexalith.Memories.Server/Authentication/Durable/RetryDispatchRefusedException.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`4ef6d6e3`).
- `src/Hexalith.Memories.Server/Authentication/IBackgroundTenantAuthority.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `src/Hexalith.Memories.Server/Endpoints/TenantDiagnosticsEndpoints.cs` — owner: Story 34.48; Story 34.48 review patch committed in `6aad6e5a` and already reconciled in Story 34.48.
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs` — owner: Story 34.48; Story 34.48 review patch committed in `6aad6e5a` and already reconciled in Story 34.48.
- `src/Hexalith.Memories.Server/Hosting/IsStubBackfillMigrationHostedService.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `src/Hexalith.Memories.Server/Hosting/OrphanSemanticIndexReconciler.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `src/Hexalith.Memories.Server/NaturalLanguage/NaturalLanguageEmbeddingRetryHostedService.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `src/Hexalith.Memories.Server/NaturalLanguage/RetryBackpressureStore.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`4ef6d6e3`).
- `src/Hexalith.Memories.Server/NaturalLanguage/RetryWorkflowHistory.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`4ef6d6e3`).
- `src/Hexalith.Memories.Server/Telemetry/EmbeddingMigrationMarkerMonitor.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `src/Hexalith.Memories.Server/Telemetry/TelemetrySnapshotCache.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `src/Hexalith.Memories.Server/Tenants/TenantMetricsService.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`4ef6d6e3`).
- `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs` — owner: Story 34.48; Story 34.48 review-patch test committed in `6aad6e5a` and already reconciled in Story 34.48.
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs` — owner: Story 34.48; Story 34.48 review-patch test committed in `6aad6e5a` and already reconciled in Story 34.48.
- `tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.Integration.NightlyTests/Ingestion/RetryWorkflowErasureIntegrationTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/GrantedWorker.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/MemoryErasureProcessWorker.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.IntegrationTests/Indexing/OrphanSemanticIndexReconcilerIntegrationTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryBacklogDiscoveryIntegrationTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryBackpressureIntegrationTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `tests/Hexalith.Memories.IntegrationTests/Migration/EmbeddingMigrationMarkerMonitorIntegrationTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantDeletionIntegrationTests.cs` — owner: Story 34.47; concurrent Story 34.47 working-tree edit preserved untouched outside Story 34.46 scope.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantMetricsRealBackendIntegrationTests.cs` — owner: Story 34.47; concurrent Story 34.47 untracked test preserved untouched outside Story 34.46 scope.
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/GetTenantRegistryActivityTests.cs` — owner: Story 34.48; Story 34.48 review-patch test committed in `6aad6e5a` and already reconciled in Story 34.48.
- `tests/Hexalith.Memories.Server.Tests/Actors/CorpusStatisticsActorTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `tests/Hexalith.Memories.Server.Tests/Admission/WorkAdmissionQuotaTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.Server.Tests/Architecture/BackgroundTenantAuthorityInventoryTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `tests/Hexalith.Memories.Server.Tests/Authentication/BackgroundTenantAuthorityTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `tests/Hexalith.Memories.Server.Tests/Endpoints/TenantLifecycleEndpointTests.cs` — owner: Story 34.48; Story 34.48 review-patch test committed in `6aad6e5a` and already reconciled in Story 34.48.
- `tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.Server.Tests/Hosting/OrphanSemanticIndexReconcilerTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.Server.Tests/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistryTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`, `4ef6d6e3`).
- `tests/Hexalith.Memories.Server.Tests/NaturalLanguage/NaturalLanguageEmbeddingRetryHostedServiceTests.cs` — owner: Story 34.47; concurrent Story 34.47 autonomous-authority work (`ac817c13`).
- `tests/Hexalith.Memories.Server.Tests/Telemetry/TelemetrySnapshotCacheTests.cs` — owner: Story 34.47; concurrent Story 34.47 untracked test preserved untouched outside Story 34.46 scope.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantMetricsServiceTests.cs` — owner: Story 34.47; concurrent Story 34.47 commit (`4ef6d6e3`) and parallel working-tree edit preserved untouched outside Story 34.46 scope.
- `tests/Hexalith.Memories.Server.Tests/Workflows/TenantDeletionWorkflowTests.cs` — owner: Story 34.48; Story 34.48 review-patch test committed in `6aad6e5a` and already reconciled in Story 34.48.

## Review

Medium. Initial build used four independent reviewers on the session model across two passes covering capture and contracts, dispatch and registration, in-flight work and deletion, and fixture and restart behavior. All assignments returned coverage; no fallback or rejected findings.

Post-patch medium two-pass review (2027-01-01) used two fresh independent reviewers on the session model across all 36 patch files, shared callers, and cross-group `ActivityAuthority`/`AuthorityWindow` contracts. Both assignments returned full `Checked:` coverage; no fallback or rejected findings. Group 1 (standalone EventStore scheduler, observation-anchored authority clocks, shared legacy deletion reservation) returned clean with zero findings. Group 2 surfaced four confirmed findings: (1) `ActivityAuthority.RenewAsync` prior-window TOCTOU between `CheckWindow()` and `SetWindow(next)`; (2) `DaprWorkflowPayloadStore.SaveAsync` discarding `DispatchStoppedException` before `CancelUnsubmittedWriteAsync` and omitting `ActivityAuthority.Checkpoint()` after `CompleteWriteAsync`; (3) `RedisProjectionFence.DeleteCompatibilityHashesAsync` / `RepairUnitActivity.DeleteVectorAsync` dispatching Lua `DEL` before checking cancellation/authority; and (4) `DeleteMemoryUnitProjectionActivity` FalkorDB tombstone `MERGE` bypassing `TenantIngestionOwnership.GraphWriteAsync`. All four findings were fixed in one pass with four new targeted regression tests and verified fresh across the Release build, 7,805 unit/contract tests (84.82% coverage), and 224 Docker-backed integration tests. Review verdict is ready for handoff.

**NOT VERIFIED** Remaining slow/nightly integration suites, full `integration-fast` project sweep beyond the 224 targeted integration cases, production key custody and key rotation, Kubernetes rollout, and system-wide FR44/NFR10 qualification. A cancellation cannot retract a command already sent to a backend. Deployment requires the prerequisites above.

## Code Review

### 2027-01-01

**Code review complete.** 0 `decision-needed`, 7 `patch`, 0 `defer`, 0 rejected.
Medium two-pass review of the sharded change from `47b8da1b3e92125fd828a0988c64db4aed6dab53` through `5412bc797c22d4877535f1dbd1cd701e2905fb01` plus the uncommitted worker corrections and tests. The comparison covered 167 text files (+4768/−636) and nine submodule pointer changes. This comparison includes concurrent work.

**All 7 handoff patches resolved on 2027-01-01.** [CI 53120643000](https://github.com/Hexalith/Hexalith.Memories/actions/runs/53120643000) passed at the earlier committed revision. Post-patch verification ran fresh locally in Release and Debug/Docker (see [Post-patch fresh verification](#post-patch-fresh-verification-2027-01-01) and [Change Log](#change-log)).

#### Handoff

- [x] [Review][Patch] Prevent unsigned acceptance by the standalone scheduler [src/Hexalith.Memories.EventStore/EventIngestionService.cs:261]
  **High.** Resolved 2027-01-01: added `MissingEventIngestionWorkflowScheduler` as the default registration in `EventStoreIntegrationServiceCollectionExtensions.cs:88` (requiring `builder.AddWorkflowScheduler<TImplementation>()` on host paths, documented in `EventStoreIntegrationBuilder.cs` and `docs/dev/eventstore-integration.md`), and guarded `DaprEventIngestionWorkflowScheduler.cs:31` to throw `UnauthorizedAccessException` when `WorkflowAuthority` is missing or whitespace before calling Dapr. Verified end to end by `DefaultHostService_WithoutAuthenticatedSchedulerOverride_RefusesAcceptanceAndReleasesDedupReservation` and `StandaloneDaprScheduler_UnsignedMappedInput_RefusesBeforeDaprAndReleasesDedupReservation` in `EventIngestionServiceTests` (38/38 passed), plus `CloudEventWorkflowReplayIntegrationTests` (passed).
- [x] [Review][Patch] Keep the payload reservation ID through cancellation [src/Hexalith.Memories.Server/Ingestion/WorkflowPayloadLedger.cs:19]
  **High.** Resolved 2027-01-01: `WorkflowPayloadLedger.BeginAsync` checks authority before dispatch, awaits `TenantIngestionOwnership.WriteAsync(..., CancellationToken.None, ...)` so the Redis `Retain` reply is never abandoned, and settles only the exact unsubmitted `writeId` via `CancelUnsubmittedWriteAsync` (`HDEL` guarded by `HGET == json`) when stopped before Dapr save starts; `DaprWorkflowPayloadStore.SaveAsync` checks `TryGetAuthorityStop` before `SaveStateAsync`, settles `CompleteWriteAsync` with `CancellationToken.None` on affirmative Dapr acknowledgement, and rechecks `ActivityAuthority.Checkpoint()` before fenced cleanup while leaving ambiguous Dapr saves retained in `PendingKey`. Verified by `DelayedPayloadLedgerReservationSettlesOnCancelPreservesPeerAndRetainsAmbiguousSave` and `PayloadSaveStopsAfterAcknowledgedWriteWhenWallClockExpiresBeforeFencedCleanup`.
- [x] [Review][Patch] Recheck authority at each projection mutation [src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.cs:133, src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs:515]
  **High.** Resolved 2027-01-01: carried `CancellationToken` (defaulting to `ActivityAuthority.Token`) and post-read `ActivityAuthority.Checkpoint()` checks into `SourcePublicationVisibility.WriteAsync`, `SourcePublicationVisibility.WriteRevisionAsync`, `RedisProjectionFence.VerifyInventoryAsync`, `RedisProjectionFence.DeleteAllPairsAsync`, and `RedisProjectionFence.DeleteCompatibilityHashesAsync`, wired `ActivityAuthority.Token` from all projection/restore/erasure activities (`RestoreReindexUnitActivity`, `IndexNaturalLanguageSemanticActivity`, `IndexSyntacticActivity`, `IndexSemanticActivity`, `IndexSemanticChunksActivity`, `RestoreDataPlaneActivity`, `DeleteMemoryUnitProjectionActivity`, `RepairUnitActivity`), and added `ActivityAuthority.Checkpoint()` before `IndexSyntacticActivity.StampCompatibilityActivity`'s `HashSetAsync` without altering Lua ownership checks. Verified by `ProjectionWriteRechecksAuthorityAfterScopeReadBeforeIssuingLua`, `IndexSyntacticActivityRevocationBeforeMetadataWritePreventsSecondMutation`, `DeleteAllPairsRechecksAuthorityAfterObserveErasureBeforeDeleteScript`, and `DeleteCompatibilityHashesStopsBeforeRedisLuaWhenAuthorityExpiredOrCanceled`.
- [x] [Review][Patch] Track graph mutations outside the main ingestion path [src/Hexalith.Memories.Server/Adapters/FalkorDb/FalkorDbConsistencyGraphStoreAdapter.cs:98, src/Hexalith.Memories.Server/Activities/Cases/ProjectCaseGraphActivity.cs:31]
  **High.** Resolved 2027-01-01: extended `TenantIngestionOwnership.TryBeginOperationAsync` / `BeginOperationAsync` / `GraphWriteAsync` to support case-only (`#KEYS>=4`) and case+unit (`#KEYS==5`) scopes with pre- and post-registration authority checkpoints, and routed all three `FalkorDbConsistencyGraphStoreAdapter.ReMergeMemoryUnitAsync` queries (case+unit scope), `ProjectCaseGraphActivity` (case scope), both `ProjectAnnotationGraphActivity` queries (case+unit scope), `RepairUnitActivity.DeleteGraphNodeAsync` (tenant scope), and `DeleteMemoryUnitProjectionActivity` FalkorDB tombstone `MERGE` writes (tenant scope) through `TenantIngestionOwnership.GraphWriteAsync`. Verified by `ConsistencyGraphReMergeTracksEveryQueryUnderTenantOperationsAndBlocksPrematurePurge`, `CaseAndAnnotationGraphActivitiesTrackEveryMutationAndBlockPrematurePurge`, `DeleteMemoryUnitGraphTombstoneWriteBlocksTenantPurgeUntilSettled`, and live Docker `ProjectionRevisionFenceIntegrationTests` (199/199 passed).
- [x] [Review][Patch] Anchor both clocks to the evidence observation [src/Hexalith.Memories.Server/Authentication/Durable/ActivityAuthority.cs:63]
  **High.** Resolved 2027-01-01: added `AuthorityWindow` and `AdmissionAuthorityFreshness.TryGetWindow` overloads preserving the evidence's absolute `FreshUntilUtc` and observation-anchored monotonic start/window across `WorkflowAuthority.RequireAsync` and `ActivityAuthority.SetWindow` (both initial installation and atomic `RenewAsync` renewal with live prior-window verification under `_sync`). Verified by `PauseAfterInitialAuthorityDecisionRefusesExpiredEvidenceBeforeAnyWork`, `PauseAfterRenewalDecisionStopsInFlightWorkWhenEvidenceExpires`, and `LateRenewalAfterPriorWindowWallExpiryCannotResurrectExpiredAuthority` across `both`, `wall`, and `monotonic` clock advances.
- [x] [Review][Patch] Protect a shared legacy deletion reservation across requests [src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs:404]
  **High.** Resolved 2027-01-01: persisted `LegacyDeletionReservationOwner` and `LegacyDeletionSubmissionOwner` on `TenantRegistryEntry` / `StoredTenantRegistryEntry` via `PersistenceModelMapper`; `TenantRegistryService.ClaimTenantDeletionAsync` persists exclusive submission ownership via `FirstWrite` ETag CAS before `AcceptAsync` (revoking `LegacyDeletionReservationOwner` on takeover) and allows expired-creator cleanup only when both persisted tokens match the creator's token and `FirstWrite` CAS succeeds on that exact ETag. Verified by `ClaimTenantDeletionAsync_LegacySharedReservation_ExpiredCreatorCannotClearActiveSubmitterAndForeignOperatorCannotTakeOver` (both pre-takeover and post-takeover read interleavings) and `ClaimTenantDeletionAsync_LegacyReservation_ExpiredBeforeAccept_ClearsReservation`.
- [x] [Review][Patch] Complete the review evidence before closure [story-revalidate-captured-tenant-authority-in-workflows-and-activi-result.md:10]
  **Medium.** Resolved 2027-01-01: added `## Epic AC Verification`, `## Remediation Runtime Checklist`, `## Change Log` (recording unavailable historical baseline counts explicitly and separating discovery names from executed cases), and `## File List` + `### File List Exclusions` reconciled bidirectionally against Git from `47b8da1b3e92125fd828a0988c64db4aed6dab53`, while preserving prior verification and cross-tenant sections.

#### Decisions and deferrals

None.

#### Audit

- **Artifact:** `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-revalidate-captured-tenant-authority-in-workflows-and-activi-result.md` (ticket `34.46`).
- **Actual status:** `built` (`state: review`); **Evaluated prospective status:** `in-review` / ready for final review sign-off before `done` (`done` remains reserved for user/review closure).
- **C1 cleared (2027-01-01).** Reconciled `git diff --name-status --no-renames -z 47b8da1b3e92125fd828a0988c64db4aed6dab53 --` plus `git ls-files --others --exclude-standard -z` (203 total paths, 0 renames) bidirectionally against `## File List` (144 Story 34.46 owned paths) and `### File List Exclusions` (59 external paths with named owners and reasons). Disjoint and exact (`144 + 59 = 203`).
- **C2 cleared (2027-01-01).** Canonical `## Change Log` records ordered `create-story` adoption baseline, `dev-story`, and post-patch `code-review` rows, explicitly documenting unavailable pre-`6aad6e5a` baseline discovery counts and separating comparable xUnit v3 `-list tests` discovery names from expanded executed cases (`EventIngestionServiceTests` 26→28 names / 36→38 cases; `WorkflowAuthorityTests` 20→32 names / 40→61 cases; `TenantRegistryServiceTests` 53→54 names / 81→83 cases).
- **C3 and C4 verified.** `uv run _bmad/method/scripts/tickets.py --project-root . find 34.46` joins ticket `46` to this result file; status returns to `built` (`done` not published here).
- **C6 verified.** No checkpoint row is `pending`. Grants no system-wide FR44 or NFR10 qualification.

#### Rejected

None.
