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
