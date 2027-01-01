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

## Code Review

### 2027-01-01

**Code review complete.** 0 `decision-needed`, 7 `patch`, 0 `defer`, 0 rejected.
Medium two-pass review of the sharded change from `47b8da1b3e92125fd828a0988c64db4aed6dab53` through `5412bc797c22d4877535f1dbd1cd701e2905fb01` plus the uncommitted worker corrections and tests. The comparison covered 167 text files (+4768/−636) and nine submodule pointer changes. This comparison includes concurrent work.

**Keep in review.** [CI 53120643000](https://github.com/Hexalith/Hexalith.Memories/actions/runs/53120643000) passed at the committed revision. Separate local Release validation used the original `4ef6d6e3` dependency pins with the integration fixes. The selections above discovered 20 Server test names and 38 integration test names with `-list tests`. Discovery runs class and method filters separately. The Server run passed 40 cases and the full integration TRX contains 42 passing cases for the selection. These results cover existing tests. The checks proposed below remain open.

#### Handoff

- [ ] [Review][Patch] Prevent unsigned acceptance by the standalone scheduler [src/Hexalith.Memories.EventStore/EventIngestionService.cs:261]
  **High.** The mapper at line 207 supplies no workflow proof. `DaprEventIngestionWorkflowScheduler.cs:34` submits that input, so the service can return Accepted and keep a dedup reservation before `AuthorizedWorkflow.cs:28` refuses the first turn. `CloudEventWorkflowReplayIntegrationTests.cs:54` seals its own proof. Require authenticated scheduling via the existing override on the documented host path. Test the default service end to end and verify that lack of authority prevents acceptance and releases reserved dedup state.
- [ ] [Review][Patch] Keep the payload reservation ID through cancellation [src/Hexalith.Memories.Server/Ingestion/WorkflowPayloadLedger.cs:19]
  **High.** `GenerateChunkEmbeddingsActivity.cs:222,232` now passes a revocable token. `TenantIngestionOwnership.WriteAsync` at line 64 can abandon the Redis reply before `BeginAsync` returns its GUID. A late HSET then blocks purge at line 53 even though `DaprWorkflowPayloadStore.cs:92` never started a save. Observe the reservation result and settle only the exact known unsubmitted write. Delay the Redis reply and cancel, then verify successful purge, peer isolation and retention for an ambiguous Dapr save.
- [ ] [Review][Patch] Recheck authority at each projection mutation [src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.cs:133, src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs:515]
  **High.** `RestoreReindexUnitActivity.cs:211` and `IndexNaturalLanguageSemanticActivity.cs:126` can pass an early check, await the scope read at line 90 and issue Lua with a default token. `SourcePublicationVisibility.Revision.cs:131,193` and the metadata update in `IndexSyntacticActivity.cs:121` have the same gap. Carry the activity deadline through both variants and check it immediately before each write. Revoke during the read and before the second write and assert no subsequent mutation. `DeleteMemoryUnitProjectionActivity.cs:212` checks before calling `DeleteAllPairsAsync`. `VerifyInventoryAsync` awaits `ObserveErasureAsync` before the destructive script at line 561. Recheck authority after the read without replacing Lua ownership checks. Revoke during the read and verify no delete reaches Redis.
- [ ] [Review][Patch] Track graph mutations outside the main ingestion path [src/Hexalith.Memories.Server/Adapters/FalkorDb/FalkorDbConsistencyGraphStoreAdapter.cs:98, src/Hexalith.Memories.Server/Activities/Cases/ProjectCaseGraphActivity.cs:31]
  **High.** `RepairUnitActivity.cs:312` reaches three `QueryAsync` calls at lines 98, 106 and 115 through `GraphNodeMerger.cs:110`. Each dispatch precedes its cancellation wait. The tenant purge cannot see these operations. Require fresh authority and a durable tenant operation for each mutation, including case and unit scope where applicable. Delay each reply, revoke, attempt purge and verify no later dispatch or premature erasure. `ProjectCaseGraphActivity.cs:30–31` and `ProjectAnnotationGraphActivity.cs:29–39` check authority but bypass the operation set used by `TenantIngestionOwnership.PurgeAsync`. Include these commands in the same delayed-reply and erasure tests.
- [ ] [Review][Patch] Anchor both clocks to the evidence observation [src/Hexalith.Memories.Server/Authentication/Durable/ActivityAuthority.cs:63]
  **High.** `WorkflowAuthority.RequireAsync` returns relative time. `SetWindow` samples new start times after the await at lines 86–95 and 129–132. A pause of one second after a 600 ms decision can create a new 350 ms window for expired evidence. Keep the original deadline and elapsed time through initial validation and renewal. Advance both clocks between decision and installation and verify zero work after expiry.
- [ ] [Review][Patch] Protect a shared legacy deletion reservation across requests [src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs:404]
  **High.** In the 34.48 legacy path A reserves an Active row. B from the same operator can submit at line 497 without changing the ETag. If A expires before submitting, its local flags allow it to clear B’s reservation. C can then claim under a different operator. `EventStoreMemoriesCommandStore.cs:48` returns a submission correlation ID. It does not prove that `MemoriesTenantAggregate.cs:126` accepted the new operator. Persist exclusive submission ownership before accepting and condition cleanup on proof that no submitter took it. Pause B inside acceptance, expire A and verify C cannot replace the original operator. Preserve cleanup for a genuinely unsubmitted reservation.
- [ ] [Review][Patch] Complete the review evidence before closure [story-revalidate-captured-tenant-authority-in-workflows-and-activi-result.md:10]
  **Medium.** The result omits the required Change Log, File List, Remediation Runtime Checklist and Epic AC Verification sections. Reconcile the story-owned paths against Git in both directions, separate discovery names from expanded cases and link the live acceptance checks. Record any missing historical evidence as unavailable. Preserve the existing verification and cross-tenant results.

#### Decisions and deferrals

None.

#### Audit

- **C1 open.** Before recording this review, `git diff --name-status --no-renames -z "$baseline" --` for the revision above returned 176 paths and `git ls-files --others --exclude-standard -z` returned none. The cumulative list is missing.
- **C2 open.** The current results do not establish historical phase counts. Reconcile the original evidence before closure.
- **C3 and C4 verified.** `uv run _bmad/method/scripts/tickets.py --project-root . find 34.46` joined the ticket to `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-revalidate-captured-tenant-authority-in-workflows-and-activi-result.md`. The actual status stays `built`. Prospective `done` is blocked.
- **C6 verified.** No checkpoint awaits a decision. The review made no product changes and grants no system-wide FR44 or NFR10 qualification.

#### Rejected

None.
