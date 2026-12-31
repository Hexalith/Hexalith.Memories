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

## Verification & AC Proof

Paths below start in `src/Hexalith.Memories.Server/` unless specified. Test names refer to [WorkflowAuthorityTests](../../../../../tests/Hexalith.Memories.Server.Tests/Authentication/WorkflowAuthorityTests.cs). The focused run executed all 27 cases.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
|---|---|---|---|
| R9 | `Authentication/Durable/ActivityScope.cs:24`, `Authentication/Durable/WorkflowAuthorityCapture.cs:129` | `DenyMissingAndConflictingSubjectsBeforeAcceptingACommand`, `LifecycleAuthorityCannotAuthorizeOtherTenantsOrOrdinaryActivities` | Missing or ambiguous subjects returned 403. Foreign tenant, mixed batch and ordinary work under deletion authority were refused. |
| FR44 (partial) | `Authentication/Durable/WorkflowBinding.cs:36`, `EventStoreIntegration/PubSubDeliveryAdmission.cs:110` | `ScheduleOverwritesForgedProofAndBindsOnlyAuthenticatedSubjectAndTenant`, `WorkloadMustRemainGrantedAndActiveOnEachDelivery` | Evidence survived serialization. Forged, substituted and revoked bindings failed. Only durable workflows and activities are covered. |
| NFR10 | `Authentication/Durable/ActivityAuthority.cs:79` | `RenewableOperatorEvidenceSurvivesItsOriginalCacheExpiry`, `InFlightWorkStopsOnFailedRefreshOrBeforeAnUnresponsiveRefreshExpires` | Renewed beyond the first 60 seconds. Failed and stalled renewals stopped work within the existing deadline. No system-wide qualification. |
| AD-4 | `Authentication/Durable/AuthorizedWorkflow.cs:25`, `Workflows/AnnotationProjectionWorkflow.cs:47` | `ReviewedWorkflowStartExceptions_PreserveCapturedStateAndClaimCheckBoundaries`, `AnnotationChildHasIndependentInstanceProof` | Preserved dispatch ordering. The child accepted only its own proof. |
| AD-5 | `Authentication/Durable/WorkflowAuthority.cs:26`, `Hosting/MemoriesServerServiceCollectionExtensions.cs:148` | `ReplayedTurnRechecksActiveStateBeforeSchedulingAgain`, `WorkloadMustRemainGrantedAndActiveOnEachDelivery` | Rejected inactive, missing and stale state, removed grant, remapped and unlisted app IDs. The isolated development command store reads its own commits only for bearer work. It cannot grant workload membership. |
| AC1 — captures an explicit tenant authority | `Authentication/Durable/WorkflowAuthorityCapture.cs:26`, `../Hexalith.Memories.Contracts/V1/WireContractRegister.json:217,279` | `MissingAuthorityRefusesFirstTurnAndReplayBeforeAnyActivity`, Contracts suite | Both turns refused before activity dispatch. The V1 register and round-trip checks passed. |
| AC2 — resumes or any activity begins | `Hosting/MemoriesWorkflowRegistration.cs:32`, `Authentication/Durable/AuthorizedActivity.cs:43` | `EveryDaprRegistrationUsesTheGuardUnderItsOriginalName`, `DirectAndTraceLinkedDeliveriesReadTheOwnerAndRejectRevokedAuthority` | All 13 workflows and 75 activities used guarded registrations. Both delivery styles refused revoked authority. |
| AC3 — refreshes authority or stops | `Authentication/Durable/ActivityAuthority.cs:111`, `Activities/Tenants/DeleteRedisVectorActivity.cs:60`, `Ingestion/TenantIngestionOwnership.cs:130` | `RevocationDuringFirstDropPreventsEverySubsequentCommand`, `CancellationDuringGraphWriteSettlesOnlyAnAcknowledgedCommand`, `UnprovableRemainingTimeRefusesWorkBeforeDispatch` | Stopped after the first issued command. Settled a known graph outcome by exact ID and retained an ambiguous one. Refused short and invalid budgets. |
| AC4 — bound operator principal and its single bound tenant | `Authentication/Durable/WorkflowAuthority.cs:50`, `Tenants/TenantRegistryService.cs:662,681` | `LifecycleRequiresExactOperationAndOriginalOperatorWithoutActiveTenant`, `RemovalRedeliveryAcceptsAbsenceButRefusesReplacementEvenForTheSameTenant` | Rechecked operation, issuer, subject, canonical principal and tenant without requiring Active. An absent terminal row was safe to acknowledge. A replacement was preserved. |

## Cross-Tenant Negative Evidence

**Surfaces:** Workflow scheduling, authenticated tenant and subject, Dapr dispatch, workload grants, lifecycle operator claims, tenant registry removal, Redis and graph activity dispatch. Covers denial before dependency access from Story 20.2 and isolation from Story 24.3.
**Tests:** `ScheduleOverwritesForgedProofAndBindsOnlyAuthenticatedSubjectAndTenant`, `DirectAndTraceLinkedDeliveriesReadTheOwnerAndRejectRevokedAuthority`, `LifecycleAuthorityCannotAuthorizeOtherTenantsOrOrdinaryActivities`
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Authentication.WorkflowAuthorityTests`
**Result:** 27 passed, zero skipped. A tenant substitution never reached scheduling. Mismatched activity input stopped before the committed tenant read or business activity.

## Verification commands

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

## Review

Medium. Four independent reviewers on the session model ran two passes covering capture and contracts, dispatch and registration, in-flight work and deletion, and fixture and restart behavior. All assignments returned coverage. No fallback or rejected findings. Review verdict after corrections and verification was ready for handoff.

Confirmed findings addressed before handoff include preflight before committing scheduling prerequisites, exact claim checks on removal retries, stopping between separate drops, settling only acknowledged graph operations, aging and renewing cached evidence, durable keys, and reading committed state after worker restart. The restart tests use the fixture’s native EventStore path because the development command store loses its commits with the process. Provider deadlines and assertions are unchanged.

**NOT VERIFIED** Remaining slow integration suites, production key custody and key rotation, Kubernetes rollout and system-wide NFR10 qualification. A cancellation cannot retract a command already sent to a backend. Deployment requires the prerequisites above.
