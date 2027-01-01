---
title: "Revalidate tenant authority in actors, timers, and background services"
ticket: 47
status: built
interactive: true
review: "medium"
review_model: "session model"
baseline_revision: "899ebf5f9e45891801db7f18705e5bec8546071e"
---

# 34.47 — Tenant authority for autonomous work

The [admission check](../../../../../src/Hexalith.Memories.Server/Authentication/BackgroundTenantAuthority.cs) authenticates the local Dapr worker and requires an allowlisted `system:*` identity, an exact grant and committed `Active` state. A lease expires with the earlier source of evidence. A failed tick stops the timer for the activation. [Deployment prerequisites](../../../../../docs/operations/deployment-configuration.md#durable-workflow-authority) describe enrollment and recovery.

**Ruling** — Apply the same grant check to the corpus timer as to hosted workers. The actor remembers its first binding only to reject a change of identity. Include the quota reconciler, migration monitor and metrics refresh found in current source. Leave AD-17 lifecycle reminders under their existing exemption.

**Ruling** — Release a retry history lease after local capture refuses the request. Retain the fence if a submitted Dapr mutation has an unknown outcome. Cancellation cannot recall a command already sent to a backend.

## Verification & AC Proof

Paths start at [Server](../../../../../src/Hexalith.Memories.Server/). See [authority tests](../../../../../tests/Hexalith.Memories.Server.Tests/Authentication/BackgroundTenantAuthorityTests.cs) and [inventory](../../../../../tests/Hexalith.Memories.Server.Tests/Architecture/BackgroundTenantAuthorityInventoryTests.cs).

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
|---|---|---|---|
| R9 | `Authentication/BackgroundTenantAuthority.cs:22` | `DeniedTenantDoesNotReadBacklogOrDispatch` | A foreign tenant failed before the backlog read or workflow call in both retry modes. |
| FR44 (partial) | `Authentication/Durable/WorkflowAuthorityCapture.cs:87` | `ActiveGrantIsReadAgainForEveryRetryAndForeignRecordsNeverSchedule` | Only the first authorized record scheduled. Its proof contained the exact tenant, worker and principal. |
| NFR10 | `Authentication/BackgroundTenantLease.cs:38`, `NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs:405` | `WorkloadLeaseExpiresAndDispatchCannotSwitchPrincipal`, `ExpiryDuringTimerReadCannotPersistStatistics`, `ExpiryDuringObservationPreventsRequeue`, `ExpiryDuringFirstProbeStopsFurtherIndexAndGraphReads` | Advancing the clock 60 seconds cancelled the lease. Expiry stopped subsequent state writes, requeue and metrics reads. |
| AD-4 | `NaturalLanguage/NaturalLanguageEmbeddingRetryHostedService.cs:424` and `:513`, `Authentication/Durable/AuthorizedWorkflowClient.cs:27` | `LocalCaptureRefusalReleasesOnlyTheUnsubmittedAttempt`, `AmbiguousDispatchKeepsTheAttemptFenced` | Redis retained the queued record in both cases. Only the unknown remote outcome retained the scheduling lease. |
| AD-5 | `Hosting/IsStubBackfillMigrationHostedService.cs:61`, `Admission/WorkAdmissionReconciler.cs:68`, `Telemetry/EmbeddingMigrationMarkerMonitor.cs:126`, `Telemetry/TelemetrySnapshotCache.cs:135` | `RegistryAndPartitionHintsCannotAuthorizeBackfillQuotaOrMarkerReads`, `EveryWorkerAndTimerHasAnAuthorityDisposition` | Denied registry and partition candidates reached neither actor nor storage. The inventory checks registrations and admission order, including both retry modes. |
| AD-6 | `Authentication/BackgroundTenantAuthority.cs:29`, `Authentication/TrustedInternalAdmission.cs:133` | `IndexHintNeverOverridesDeniedAuthorityAndDiagnosticsAreSanitized` | Missing, stale, unavailable, foreign or inactive evidence could not authorize deletion. |
| AC1 — actor timer | `Actors/CorpusStatisticsActor.cs:157` | `DeniedTickStopsTimerDespiteCachedStatistics` | A valid tick read the index. Removal of the grant, identity change or failed lifecycle check stopped the next tick, unregistered the timer and blocked a queued callback. |
| AC2 — hosted service | `NaturalLanguage/NaturalLanguageEmbeddingRetryHostedService.cs:174` and `:313`, `Authentication/BackgroundTenantLease.cs:53` | `EveryWorkerAndTimerHasAnAuthorityDisposition`, `WorkloadLeaseExpiresAndDispatchCannotSwitchPrincipal` | The inventory passed. Dispatch rejected remapped principals and substituted instance IDs. |
| AC3 — index name or key prefix | `Hosting/OrphanSemanticIndexReconciler.cs:136`, `NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs:506` and `:746` | `DeniedOrphanRemainsWhileGrantedOrphanIsRemoved`, `DeniedPrefixesCannotRepairOrRemoveMembershipUntilGranted`, `IndexHintNeverOverridesDeniedAuthorityAndDiagnosticsAreSanitized` | Redis kept the denied orphan and queue membership intact. The warning omitted the candidate, dependency text and exception. |

## Cross-Tenant Negative Evidence

**Surfaces:** Actor timers, tenant registry, retry queues and workflow dispatch, graph backfill, quota actors, migration markers, telemetry and orphan cleanup. Applies Story 20.2 denial before dependency access and Story 24.3 tenant isolation.
**Tests:** `DeniedTickStopsTimerDespiteCachedStatistics`, `ActiveGrantIsReadAgainForEveryRetryAndForeignRecordsNeverSchedule`, `RegistryAndPartitionHintsCannotAuthorizeBackfillQuotaOrMarkerReads`, `IndexHintNeverOverridesDeniedAuthorityAndDiagnosticsAreSanitized`
**Command:** `DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll" -class Hexalith.Memories.Server.Tests.Authentication.BackgroundTenantAuthorityTests -class Hexalith.Memories.Server.Tests.Admission.WorkAdmissionQuotaTests -class Hexalith.Memories.Server.Tests.Architecture.BackgroundTenantAuthorityInventoryTests -class Hexalith.Memories.Server.Tests.Actors.CorpusStatisticsActorTests -class Hexalith.Memories.Server.Tests.Hosting.OrphanSemanticIndexReconcilerTests -class Hexalith.Memories.Server.Tests.NaturalLanguage.NaturalLanguageEmbeddingRetryHostedServiceTests -class Hexalith.Memories.Server.Tests.NaturalLanguage.FailedNaturalLanguageEmbeddingRegistryTests -class Hexalith.Memories.Server.Tests.Authentication.WorkflowAuthorityTests -class Hexalith.Memories.Server.Tests.Tenants.TenantMetricsServiceTests`
**Result:** 208 passed, zero skipped. A tenant substitution reached no protected storage or workflow dispatch.

## Verification commands

Ran in disposable copies with `run-with-temp`. The Release copy included Git metadata for the wire contract check. The initial copy lacked that metadata. One Redis test container startup timed out during regression testing. The final container run completed.

```bash
dotnet build tests/Hexalith.Memories.Server.Tests --configuration Debug -v:q --nologo
# Run the focused command above.
export DiffEngine_Disabled=true DAPR_API_TOKEN_MODE=enabled
unset APP_API_TOKEN DAPR_API_TOKEN
I=Hexalith.Memories.IntegrationTests
dotnet build tests/$I --configuration Debug -v:q --nologo
dotnet exec tests/$I/bin/Debug/net11.0/$I.dll -parallel none \
  -class $I.Indexing.OrphanSemanticIndexReconcilerIntegrationTests \
  -class $I.Ingestion.RetryBacklogDiscoveryIntegrationTests \
  -class $I.Ingestion.RetryBackpressureIntegrationTests \
  -class $I.Migration.EmbeddingMigrationMarkerMonitorIntegrationTests \
  -class $I.Ingestion.NaturalLanguageErasureIntegrationTests \
  -class $I.Ingestion.RefreshPublicationIntegrationTests
dotnet build Hexalith.Memories.slnx --configuration Release --nologo -v:q
bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract
python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json
git diff --check f40a0de6
```

- Debug passed 208 focused tests and 288 Redis Stack and FalkorDB integration tests. No skips.
- Release built with zero warnings and zero errors. All 7,762 non-integration tests passed with zero skips. Union line coverage reached 46,957 of 55,635 lines (84.40%) against the 76.50% gate.
- The first post-review `aspire wait memories --timeout 45` timed out while EventStore exited 134 with JWT options validation. With temporary test-only Dapr and application tokens and local JWT settings, `aspire start --isolated --non-interactive --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` and `aspire wait memories --timeout 120 --non-interactive` succeeded. `aspire describe` showed Memories, EventStore, Redis and FalkorDB healthy. The Memories `/alive` endpoint returned HTTP 200. `aspire stop` completed.

## Review

Three independent reviewers on the session model ran the medium two-pass review. They covered the actor and hosted services, admission and cross-component contracts, and retry discovery, scheduling and erasure. All returned their assigned coverage. No fallback or rejected findings.

Regression cases exposed active tenants with a revoked worker grant, repeated database scans for denied prefixes, expiry between store operations and stranded scheduling leases after local refusal. The fixes passed the focused and integration runs. The review verdict is ready for handoff.

**NOT VERIFIED** Live Dapr timer unregistration and identity revocation against a deployed EventStore, the remaining slow and external suites, and system-wide FR44 or NFR10 qualification. Timer tests used a substituted Dapr timer manager. Admission tests used the production committed-event fold with controlled stream and sidecar responses.

## Code Review

### 2027-01-01

**Code review complete.** 0 `decision-needed`, 7 `patch`, 0 `defer`, 0 rejected.
Medium two-pass review of the sharded change from `899ebf5f9e45891801db7f18705e5bec8546071e` through `5412bc797c22d4877535f1dbd1cd701e2905fb01` plus the uncommitted worker corrections and tests. The comparison covered 55 text files (+1855/−353) and nine submodule pointer changes. This comparison includes concurrent work.

**Keep in review.** [CI 53120643000](https://github.com/Hexalith/Hexalith.Memories/actions/runs/53120643000) passed at the committed revision. Separate local Release validation used the original `4ef6d6e3` dependency pins with the integration fixes. The selections above discovered 133 Server test names and 98 integration test names with `-list tests`. Discovery runs class and method filters separately. The Server run passed 221 cases and the full integration TRX contains 288 passing cases for the selection. These results cover existing tests. The checks proposed below remain open.

#### Handoff

- [ ] [Review][Patch] Prevent durable quota from becoming unreachable [src/Hexalith.Memories.Server/Admission/WorkAdmissionReconciler.cs:54, src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs:738]
  **High.** The reconciler needs a registry candidate and a granted Active worker before it reads outstanding work. `IngestionWorkflow.cs:90` relies on terminal observation for release. `TenantLifecycleEndpoints.cs:262` permits an empty grant and durable reservations have no interactive expiry. The granted fixture covers the enrolled case only. Require an authorized release path with the original execution, partition and fence checks. Test a missing grant, revocation after dispatch and recovery with a second tenant still able to progress. Removing the registry candidate also removes the reconciliation route. `TenantWorkQuotaActor.cs:415` and `DeploymentWorkQuotaActor.cs:481` retain durable capacity. Complete authorized, fenced terminal reconciliation before removing the last owner evidence. Test deletion with outstanding work and check deployment capacity from a surviving tenant.
- [ ] [Review][Patch] Include migration writes in the tenant erasure fence [src/Hexalith.Memories.Server/Migrations/IsStubBackfillMigration.cs:50]
  **High.** `IsStubBackfillMigrationHostedService.cs:67` passes the lease token, but the migration checks it once and submits a graph-creating query without a pending operation. A delayed command can recreate a graph after erasure. Register the command under the exact tenant before dispatch and preserve `GraphWriteAsync` settlement rules. Race a delayed backfill with cancellation and purge, then verify the peer graph is unchanged.
- [ ] [Review][Patch] Distinguish a failed purge preflight from an unknown mutation [src/Hexalith.Memories.Server/NaturalLanguage/NaturalLanguageEmbeddingRetryHostedService.cs:410, src/Hexalith.Memories.Server/NaturalLanguage/RetryWorkflowErasure.cs:33]
  **High.** Both retry modes set `unresolved` at lines 410 and 494 before `RetryWorkflowErasure.cs:33` re-reads the terminal workflow. A failed read can retain a non-expiring attempt even if no purge started. Make the actual mutation boundary observable. In both modes fail the read and verify exact lease release, then lose the purge reply and verify the fence remains. The guarded caller also uses `WaitAsync(token)` while the read may finish late. Prove cancellation prevents any subsequent purge before releasing the exact attempt. Hold the read open across cancellation, return it late and assert zero remote mutations.
- [ ] [Review][Patch] Expire each tenant’s measurements independently [src/Hexalith.Memories.Server/Telemetry/TelemetrySnapshotCache.cs:101]
  **High.** `GetSnapshot` serves the old data during refresh. If A loses its grant and B fails a probe, lines 198–210 retain the previous snapshot, including A. A long sweep also timestamps earlier samples at completion. Suppress expired and denied samples on both snapshot and gauge reads. Advance the clock during a sweep and fail a peer probe after revocation. Verify A disappears even on repeated refresh failures.
- [ ] [Review][Patch] Cover every protected branch in the worker inventory [tests/Hexalith.Memories.Server.Tests/Architecture/BackgroundTenantAuthorityInventoryTests.cs:62]
  **Medium.** Lines 77–83 compare the first awaited guard with the first dependency in a method. Removing the guard from the second telemetry loop or ignoring a denied result can still pass. Exercise denial before each distinct dependency, both retry modes and both telemetry loops. Verify removing any one guard fails the inventory.
- [ ] [Review][Patch] Document the full worker enrollment checks [docs/operations/deployment-configuration.md:80]
  **Medium.** `TrustedInternalTransport.cs:26–37,66–84` also requires `TrustedInternalAdmission__Enabled`, `TrustedInternalAdmission__Namespace`, `TrustedInternalAdmission__ReceiverChannelToken` matching `APP_API_TOKEN`, a distinct `DAPR_API_TOKEN`, loopback endpoints and Dapr 1.19.x with patch 3 or later. Document the settings and quota impact of missing enrollment. Verify an enrolled worker and denial when each prerequisite is missing.
- [ ] [Review][Patch] Complete the review evidence before closure [story-revalidate-tenant-authority-in-actors-timers-and-background-result.md:11]
  **Medium.** The result omits the required Change Log, File List, Remediation Runtime Checklist and Epic AC Verification sections. Reconcile the story-owned paths against Git in both directions, separate discovery names from expanded cases and link the live acceptance checks. Record any missing historical evidence as unavailable. Preserve the existing verification and cross-tenant results.

#### Decisions and deferrals

None.

#### Audit

- **C1 open.** Before recording this review, `git diff --name-status --no-renames -z "$baseline" --` for the revision above returned 64 paths and `git ls-files --others --exclude-standard -z` returned none. The cumulative list is missing.
- **C2 open.** The current results do not establish historical phase counts. Reconcile the original evidence before closure.
- **C3 and C4 verified.** `uv run _bmad/method/scripts/tickets.py --project-root . find 34.47` joined the ticket to `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-revalidate-tenant-authority-in-actors-timers-and-background-result.md`. The actual status stays `built`. Prospective `done` is blocked.
- **C6 verified.** No checkpoint awaits a decision. The review made no product changes and grants no system-wide FR44 or NFR10 qualification.

#### Rejected

None.
