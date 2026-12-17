---
title: 'Issue canonical ULIDs for every new case and memory unit'
type: feature
ticket: 36
created: '2026-12-17'
status: done
baseline_revision: 'b73c3fe4f4c68a476c34b1c0c93d6344179ab19c'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad/custom/story-scope-guard.md
  - _bmad/custom/story-phase-ledger.md
  - _bmad/custom/epic-ac-verification.md
  - _bmad/custom/remediation-runtime-checklist.md
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
  - docs/dev/ingestion-workflow-determinism.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces** R9, FR26, FR32, FR44 (partial), AD-4 and AD-23.

Every freshly allocated case or memory-unit ID comes from one issuer and conforms to the shared Identifier Grammar V1 validator. Test the producers and workflow replay through their existing entry points.

## Boundaries & Constraints

**Always** Preserve ordinal identity, tenant and case scope, durable acceptance, producer-bound cleanup authority, and the original ID on failed retry or replay of historical workflows. Preserve the approved pre-release reset and require writers and accepted-but-unscheduled work to be drained before changing token or event identity derivation. After cutover, retries of the same accepted input resolve to the issued ID.

**Never** Enforce the new validator at general read/import boundaries (34.50), implement registered key composition (34.7), redesign CloudEvent duplicate identity (34.2), remap stored IDs, or execute the operator cutover.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected behavior |
|---|---|---|---|
| R9 / AD-23 | Issue | Case, annotation, REST file/URL/refresh, directory item, or CloudEvent with or without configured ownership | Returned or persisted new unit/case ID matches `[0-7][0-9A-HJKMNP-TV-Z]{25}`. The inventory test fails if an issuance site bypasses the common issuer. |
| R9 / AD-23 | Validate | Exact ULID, lowercase, GUID, out-of-range lead, invalid alphabet, or trailing whitespace | Golden tests prove exact acceptance and rejection without folding. |
| R9 / AD-4 | Replay | Same durable workflow history executes twice | The same canonical ID reaches activities and the result. Unpatched histories and registered failed retries retain the original ID. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Contracts/V1/Identifiers/` contains the tenant grammar. Add a shared case/unit validator there. `src/Hexalith.Memories.Server/Identifiers/` will house the issuer using the existing ByteAether library.
- `src/Hexalith.Memories.Server/Cases/CaseService.cs` issues both case and annotation IDs, including the case-creation adapter path. `src/Hexalith.Memories.Server/Ingestion/{DirectoryIngestionService,IngestionAcceptanceIdentity,IngestionWorkflowConfigurationCapture,V1IngestionAcceptanceCoordinator}.cs` own directory and native REST issuance. EventStore's `EventIngestionWorkflowSchedulerAdapter` delegates to the shared Server scheduler. The standalone EventStore package schedules a raw dedup instance directly.
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` resolves output IDs. `DaprIngestionWorkflowScheduler`, `AnnotationProjectionWorkflow`, and the annotation scheduling activity carry IDs into it. Restore reuses exported IDs in `Activities/Restore/RestoreDataPlaneActivity.cs`.
- `src/Hexalith.Memories.Server/Ingestion/{SourceInventoryStore,UnitOwnershipAuthority}.cs` reserve virgin unit authority in Redis. `docs/operations/pipeline-persistence.md` specifies writer exclusion, foreign-record rejection, and lifetime of retained proof.

## Tasks & Acceptance

- [x] Add `CaseAndMemoryUnitIdentifierValidator.cs` and `CaseAndMemoryUnitIdIssuer.cs` under the mapped locations. Reuse ByteAether for fresh and deterministic formatting. Add exact grammar vectors in `tests/Hexalith.Memories.Contracts.Tests/V1/Identifiers/CaseAndMemoryUnitIdentifierValidatorTests.cs`.
- [x] Convert the mapped case, annotation, directory, REST and CloudEvent producers. Keep existing REST token scope and EventStore operation keys. Derive a stable canonical Server CloudEvent instance/unit from the existing scoped key and preserve duplicate detection. Keep standalone CloudEvent scheduling semantics and use a Dapr workflow patch plus durable context inputs for independent unit issuance in `IngestionWorkflow.cs`. Keep claim-check scope, old workflow branches and failed retry output coherent.
- [x] Carry explicit server-only generation evidence from fresh producers through `DaprIngestionWorkflowScheduler.cs` and annotation admission in `Activities/{Cases/AnnotationProjectionInput,Ingestion/SourceInventoryAdmissionInput,Ingestion/AdmitSourceInventoryActivity}.cs`. In `SourceInventoryStore.cs` and `UnitOwnershipAuthority.cs`, reserve canonical-ID authority in the existing CAS with an explicit record kind. Retain the old record reader, exact producer and generation binding, and tombstone checks. A bare canonical ID grants no deletion authority. Update `docs/operations/pipeline-persistence.md` and `docs/dev/ingestion-workflow-determinism.md` with cutover and replay rules.
- [x] Add a bypass-sensitive issuance inventory under `tests/Hexalith.Memories.Server.Tests/Architecture/`. Extend the existing case, directory, REST acceptance, EventStore adapter and workflow test classes. Compare the ID sent to activities and returned by the workflow on initial execution and replay, and exercise historical and failed-retry branches. Run `tests/Hexalith.Memories.IntegrationTests/Ingestion/UnitOwnershipAuthorityIntegrationTests.cs` against Redis for producer mismatch, foreign tenant, collision, tombstone, and old proof cases. Include an issuance-bypass mutation that fails the inventory test.

## Implementation Notes

- One ByteAether issuer supplies fresh ULIDs, domain-separated stable IDs for existing REST token and Server CloudEvent scopes, and an independent patched workflow ID from durable UTC time and deterministic entropy. Restore and registered failed retries keep the original IDs.
- The configured producer passes generation evidence only on internal scheduling and annotation admission. The Redis CAS records the tenant, unit, producer and generation as `issued-canonical-v3`. Candidate retention seals that record as provenance. Legacy issuance and historical reconciliation proofs remain readable.
- Verified 78 Contracts cases, including exact grammar, ingestion input serialization and the V1 wire register. Verified 36 EventStore cases, including standalone raw-key scheduling and duplicate behavior.
- Verified 208 Server cases, including file, URL and refresh acceptance, directory batch IDs, annotation admission and child dispatch, Server EventStore scheduling, workflow replay and failed retry, and both architecture guards.
- In disposable source trees, replaced the case issuer call with `Guid.NewGuid().ToString()`, then restored the issuer call and passed a fresh GUID directly to `CreateCaseCommand`. In each mutation, `DiffEngine_Disabled=true dotnet exec "$assembly" -class "*.CaseAndMemoryUnitIdIssuanceTests" -noLogo` exited 1 on the affected inventory assertion. The original source passed.
- Verified 79 cases across `UnitOwnershipAuthorityIntegrationTests` and `SourceInventoryProducerIntegrationTests` against Redis Stack and FalkorDB. This covers producer mismatch, foreign tenant, collision, tombstones, legacy proof, registration and failed retries.

- Live Dapr 1.19.3 replay passed `CloudEventWorkflowReplayIntegrationTests.DirectCloudEventWorkflowRetainsTheIssuedUnitAcrossHistoryReplay`. The standalone scheduler used the raw `dedup:` instance. The first candidate activity persisted a canonical ID before extraction. Dapr history recorded multiple orchestrator starts, and the final output, source inventory, Redis dedup value and indexed unit agreed on the candidate ID.
- REST endpoint smoke testing passed all 27 cases. The supplemental document, workflow and issuance-guard run passed 82 cases.

## Plan Change Log

- 2026-12-17, `draft` to `ready-for-dev` to `in-progress`. The maintainer approved the recorded scope and continuing in this session.

- 2026-12-17, `in-progress` to `in-review`. Prospective audit passed and the live replay proof completed.

- 2026-12-17, `in-review` to `built`. All review patches passed the final focused Release runs. The readiness audit and live Dapr history evidence are recorded below.

- 2026-12-17. `built` to `done`. The [final review](#final-review-readiness-audit) verified canonical issuance across all five producer families, exact validation, ownership checks and stable IDs during live Dapr replay. C1 matched 40/40 paths with `git diff --name-status --no-renames -z b73c3fe4 --` and `git ls-files --others --exclude-standard -z`. C2 reconciled both development rows and final review. Release discovery confirmed 374 Contracts, 2,886 Server, 197 EventStore and 579 Integration methods. C3 and C4 passed when `tickets.py find 34.36` resolved this built plan alone for the prospective transition. C6 found no checkpoint tables. Applied `tickets.py mark 34.36 done`.

  **Open verification item.** The [supplemental trusted-broker test](#verification) stopped before CloudEvent processing. The EventStore gateway returned HTTP 403 during tenant provisioning on both the candidate and untouched baseline `b73c3fe4`. The trusted-admission fixture owner should rerun it once the gateway credential permits provisioning.

## Review Triage Log

Pass 1 (`quick`), 2026-12-17. Two high and two medium findings.

| Finding | Verdict | Route | Evidence and disposition |
|---|---|---|---|
| Issuer output can be overwritten before the sink | medium | patch | A disposable `caseId = Guid.NewGuid().ToString()` overwrite passed the unpatched inventory while preserving its two expected syntax sites. Guard the writes to the issued local and verify the mutation fails. |
| A competing Redis write can land between admission and canonical candidate sealing | high | patch | Restore preserves the imported unit ID, and the publication script permits the write while the source is unfenced. The v3 seal previously skipped the artifact checks in this interval. Recheck in the CAS and verify preservation of the competing write. |
| An old scheduled REST token can cross the documented derivation cutover | high | patch | The composed retry re-derives a unit aggregate after a scheduled-token hit. The legacy and current aggregate IDs differ and EventStore acceptance is aggregate-scoped. Require completion of the already ratified reset before enabling the derivation or allowing token retries. |
| Durable annotation generation fields lack serialization proof | medium | patch | The workflow substitution verified CLR argument propagation. Add current and omitted-field serialization coverage and preserve the historical absent shape. |

The four patches passed. The post-issuance GUID overwrite mutation exited 1 on the new write guard. The Redis regression preserved the intervening hash, reserved authority and original inventory bytes, with no provenance write. The Dapr serializer covered both history shapes. The cutover runbook requires completion of the approved reset before ordinary ingress and token retries resume.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Use |
|---|---|---|
| September 2026 Epic 34 reservations | `anti-template` | Problem inventory only |
| Original broad 34.36 and October narrowing | `historical-reference-only` | Approved scope, reset, and deferred validation |
| Story 34.6 tenant validator | `current-narrow-pattern` | Confirmed Contracts namespace and golden test placement |

### Slice Proof

One identifier issuance rule covers the five producer families and both fresh and repeat workflow execution. The ownership changes preserve the existing admission and cleanup guarantees of those same producers.

### Epic AC Verification

Verified 2026-12-17. `git ls-remote origin refs/heads/main` and `git rev-parse HEAD` both returned `b73c3fe4f4c68a476c34b1c0c93d6344179ab19c`. Commands below run from the module root.

| Registered claim | Class | Command or evidence | Observed | Verdict |
|---|---|---|---|---|
| “CaseService currently creates case IDs with BaUlid.New” | Behavior/location | `rg -n "string caseId = BaUlid.New" src/Hexalith.Memories.Server/Cases/CaseService.cs` | Line 86 uses the existing monotonic options. | `confirmed` |
| “ByteAether.Ulid.ToString emits the canonical Crockford form” | Behavior | `rg -n 'ByteAether.Ulid' references/Hexalith.Builds/Props/Directory.Packages.props` and `rg -A5 'name="M:ByteAether.Ulid.Ulid.ToString"' ~/.nuget/packages/byteaether.ulid/1.4.2/lib/net10.0/ByteAether.Ulid.xml` | Pin is now 1.4.2. The XML documents Crockford output. Golden tests will exercise bytes. | `confirmed` |
| “the uppercase Crockford base32 ULIDs the platform already issues for cases and memory units” | Behavior/location | `rg -n -e 'Current writers and cutover' -e 'Mixed current issuers' -e 'Identifier Grammar V1' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | The live spine already replaces the claim with a current-writers note and records ownership fencing as a cutover requirement. | `corrected` |
| “Memory-unit IDs are issued in three forms” | Behavior/location | `rg -n -e 'NewUnitId' -e 'unitDigest' -e 'requestedInstanceId =' -e 'annotationMuId =' -e 'ResolveMemoryUnitId' -e 'QualifyUnitId' src/Hexalith.Memories.Server` | Both REST routes now use EventStore-first GUID or digest-derived GUID identities, refresh shares that coordinator, directory and annotation use ULIDs with optional ownership prefixes, and the composed EventStore adapter may prefix the dedup instance. An unprefixed dedup event issues a deterministic GUID in the workflow. The live spine already records these categories. Clarify the token-backed REST variant in its current-writers note when updating implementation status. | `corrected` |
| “A legacy seam accepts GUID unit IDs” and “Case and unit IDs are barely validated today” | Behavior/count | `rg -n -e 'GUID \(D or N' -e 'ValidateMemoryUnitId' -e 'CaseIdRegex' src/Hexalith.Memories.Server` and `rg -oc '\{(caseId|memoryUnitId|unitId)\}' src/Hexalith.Memories.Contracts/V1/MemoriesRoutes.cs` | Consistency still accepts D/N GUIDs, index keys only reject blank IDs, export case regex lacks the leading-digit bound, and 34 route parameters bind case/unit IDs. | `confirmed` |
| Identifier Grammar V1 case/unit forms and “Workflows are deterministic process managers” | Design/location | `rg -n -F -e '[0-7][0-9A-HJKMNP-TV-Z]{25}' -e 'Workflows are deterministic process managers' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | Lines 313–314 and 139 establish the target. | `confirmed` |

### Runtime checklist

Category 1 covers dispatch through the existing candidate/admission activities and the adapter. Category 2 covers the awaited annotation child and failure/compensation tests. Category 3 covers ownership CAS, lost scheduling acknowledgements, retry, and foreign cleanup refusal. Category 5 is covered in the File List. Migration and rollback execution are outside this code change.

## Verification

- Supplemental trusted-broker verification could not reach CloudEvent processing. From the standard Release output layout in disposable clones, `env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.EventStoreIntegration.EventIngestionPipelineIntegrationTests.BrokerRefusesForeignDeclarationBeforeAnyTenantEffectAndOnlyAdmitsTheChannelTenant -noLogo` failed during tenant provisioning on both the candidate and untouched `b73c3fe4f4c68a476c34b1c0c93d6344179ab19c`. The EventStore gateway returned HTTP 403, then the fixture reported `NotFound` after the two-minute activation deadline. The trusted-admission fixture owner can reopen this check once its gateway credential admits provisioning. The live standalone Dapr replay and the Server adapter and Redis ownership tests passed.

- Discovery for each lane uses `run-with-temp bash -o pipefail -c 'project=$1; dotnet build "tests/$project/$project.csproj" --configuration Release --artifacts-path "$TMPDIR/artifacts" -m:1 && dotnet exec "$TMPDIR/artifacts/bin/$project/release/$project.dll" -list full -noLogo | rg -c "^    Test method:"' bash "$project"`. Keep matching Release scope during every ledger phase.
- Execute the affected native xUnit assemblies with `DiffEngine_Disabled=true dotnet exec "$assembly" -class "$class" -noLogo`. Use the focused classes above plus `IngestionWorkflowDeterminismGuardTests`, annotation projection, candidate admission and wire-register guards. Use the native test with independent initial/replaying contexts for the ID and activity arguments.
- For live history, use a `run-with-temp` local copy of the baseline with the working changes and pinned Builds/EventStore checkouts. Build `tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj` with `--configuration Release -m:1` and its standard project output layout. Run `env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.EventStoreIntegration.CloudEventWorkflowReplayIntegrationTests -noLogo`.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant and case scope in REST acceptance, Server event scheduling, and Redis unit ownership admission and cleanup.
**Tests:** `V1IngestionEventStoreAcceptanceTests.CrossScopeAndOrdinalTokenReuse_ProducesDistinctIdentitiesAcrossTenantCaseOperationAndTokenEncoding`, `UnitOwnershipAuthorityIntegrationTests.CanonicalAdmissionRequiresEvidenceAndRefusesForeignRecordsCollisionsAndTombstones`, `UnitOwnershipAuthorityIntegrationTests.UnconfiguredProducerCannotBorrowIssuedAuthorityForUnscheduledCleanup`.
**Command:** With the Release assemblies built using Verification, run `DiffEngine_Disabled=true dotnet exec "$assembly" -class "*.V1IngestionEventStoreAcceptanceTests" -noLogo` and `DiffEngine_Disabled=true dotnet exec "$assembly" -class "*.UnitOwnershipAuthorityIntegrationTests" -class "*.SourceInventoryProducerIntegrationTests" -noLogo` in the matching test projects.
**Result:** Both Server cross-scope acceptance and the Redis-backed run passed. The Redis-backed run covered 79 cases. A receipt copied from another tenant granted no authority in the requesting tenant, the original receipt was preserved, and no new source admission was written.

### Local Review Readiness Audit

2026-12-17. This artifact joins ticket 34.36 through `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.36`. Actual `in-progress`, evaluated `in-review`.

- C1 passed. `git diff --name-status --no-renames -z b73c3fe4f4c68a476c34b1c0c93d6344179ab19c --` plus `git ls-files --others --exclude-standard -z` matched 40/40 paths against the File List in both directions. No renames or exclusions.
- C2 passed. Ordered create and development records reconcile against Release discovery. Final development totals are 374 Contracts, 2885 Server, 197 EventStore and 578 Integration test methods. The scoped tests and live Dapr history passed as recorded above.
- C3 passed. The approved plan reached `in-progress` and satisfies the prospective transition.
- C4 passed. The finder returned one live ticket, entry 36, and this exact plan path. The v7 plan owns the lifecycle status.
- C6 passed. The artifact has no evidence checkpoint tables with a review-state column.

### Final Review Readiness Audit

2026-12-17. This exact plan joins ticket `34.36`, entry 36. Actual `in-review`, evaluated `built` and prospective `done`. Maintainer closeout remains pending.

- C1 passed. The original-baseline NUL-delimited name-status and untracked-path commands above matched 40/40 final paths with no renames or exclusions. `git diff --check` passed.
- C2 passed. The final review row follows both development rows and records matching discovery units and the review deltas. Independent Release verification passed 78 Contracts cases, 229 Server cases, 36 EventStore cases, 80 Redis/FalkorDB cases and one live Dapr replay case. All passed with zero skips. The standalone history verified the same candidate, result, dedup value and indexed unit ID. The supplemental broker fixture remains blocked on the baseline-reproduced gateway refusal recorded in Verification.
- C3 passed. The approved plan advanced through `ready-for-dev`, `in-progress` and `in-review`. Prospective `done` was audited for evidence agreement and is unpublished.
- C4 passed. The ticket finder resolved a single live entry with this plan as the lifecycle artifact.
- C6 passed. The plan has no checkpoint tables with a `Review state` or `Review status` column. The four Quick findings have evidence and completed patch dispositions.

The independent Release execution used the standard project layout in a disposable copy with pinned Builds and EventStore, as specified above. The native runner selected `CaseAndMemoryUnitIdentifierValidatorTests`, `IngestionInputSerializationTests`, and `WireContractRegisterTests` in Contracts; `MemoryUnitIdStabilityContractTests`, `CaseAndMemoryUnitIdIssuanceTests`, `IngestionWorkflowDeterminismGuardTests`, `IngestionWorkflowTests`, `CaseServiceTests`, `DirectoryIngestionServiceTests`, `V1IngestionEventStoreAcceptanceTests`, `IngestionEndpointE2ETests`, `EventIngestionWorkflowSchedulerAdapterTests`, `AnnotationProjectionWorkflowTests`, `IngestionAcceptanceIdentityTests`, `DaprIngestionWorkflowSchedulerTests`, and `IngestionPayloadClaimCheckTests` in Server; `EventIngestionServiceTests` in EventStore; `UnitOwnershipAuthorityIntegrationTests`, `SourceInventoryProducerIntegrationTests`, and the separately invoked `CloudEventWorkflowReplayIntegrationTests` in Integration.

### File List

- `_bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-issue-canonical-ulids-for-every-new-case-and-memory-unit-plan.md`
- `docs/dev/ingest-contract.md`
- `docs/dev/ingestion-workflow-determinism.md`
- `docs/dev/memory-unit-id-stability.md`
- `docs/operations/pipeline-persistence.md`
- `src/Hexalith.Memories.Contracts/V1/Identifiers/CaseAndMemoryUnitIdentifierValidator.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/AnnotationProjectionInput.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/ScheduleAnnotationIngestionActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/AdmitSourceInventoryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/SourceInventoryAdmissionInput.cs`
- `src/Hexalith.Memories.Server/Cases/CaseService.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventIngestionWorkflowSchedulerAdapter.cs`
- `src/Hexalith.Memories.Server/Identifiers/CaseAndMemoryUnitIdIssuer.cs`
- `src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs`
- `src/Hexalith.Memories.Server/Ingestion/DirectoryIngestionService.cs`
- `src/Hexalith.Memories.Server/Ingestion/IIngestionWorkflowScheduler.cs`
- `src/Hexalith.Memories.Server/Ingestion/IngestionAcceptanceIdentity.cs`
- `src/Hexalith.Memories.Server/Ingestion/IngestionWorkflowConfigurationCapture.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs`
- `src/Hexalith.Memories.Server/Ingestion/UnitOwnershipAuthority.cs`
- `src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs`
- `src/Hexalith.Memories.Server/Workflows/AnnotationProjectionWorkflow.cs`
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/Identifiers/CaseAndMemoryUnitIdentifierValidatorTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/CloudEventWorkflowReplayIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/SourceInventoryProducerIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/UnitOwnershipAuthorityIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/CaseAndMemoryUnitIdIssuanceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Cases/CaseServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/IngestionEndpointE2ETests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventIngestionWorkflowSchedulerAdapterTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/DirectoryIngestionServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/IngestionAcceptanceIdentityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/MemoryUnitIdStabilityContractTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Workflows/AnnotationProjectionWorkflowTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
|---|---|---|---|---|
| 2026-12-17 | create-story | Established the current-main planning and discovery baseline for ticket 34.36. | Release `Test method:` discovery records from the Verification command: Contracts.Tests 373, Server.Tests 2884, EventStore.Tests 197, IntegrationTests 576. Phase and cumulative delta +0 for each lane. | matched 1/1 against `b73c3fe4f4c68a476c34b1c0c93d6344179ab19c` using `git diff --name-status --no-renames b73c3fe4f4c68a476c34b1c0c93d6344179ab19c --` and `git ls-files --others --exclude-standard`. |
| 2026-12-17 | dev-story | Implemented shared canonical issuance, replay-stable standalone workflow IDs and producer-bound Redis authority. Added issuance and scope checks and updated cutover and replay documentation. | Release xUnit `Test method:` discovery using the exact command under Verification. Contracts.Tests 373 to 374 (phase +1, cumulative +1), Server.Tests 2884 to 2885 (phase +1, cumulative +1), EventStore.Tests 197 to 197 (phase +0, cumulative +0), IntegrationTests 576 to 578 (phase +2, cumulative +2). | matched 37/37 against `b73c3fe4f4c68a476c34b1c0c93d6344179ab19c` using `git diff --name-status --no-renames -z b73c3fe4f4c68a476c34b1c0c93d6344179ab19c --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-17 | dev-story | Isolated the live Dapr replay probe from the broker authentication fixture and synchronized the ID-stability documentation guard. | Verification Release discoveries unchanged at Contracts.Tests 374, Server.Tests 2885, EventStore.Tests 197 and IntegrationTests 578 `Test method:` records, all phase +0. Cumulative deltas +1, +1, +0 and +2 respectively. | matched 40/40 against `b73c3fe4f4c68a476c34b1c0c93d6344179ab19c` using `git diff --name-status --no-renames -z b73c3fe4f4c68a476c34b1c0c93d6344179ab19c --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-17 | code-review | Completed the Quick review, fixed all four findings, repeated the overwrite mutation and independently ran the final Release matrix and live Dapr replay. | Release xUnit `Test method:` discovery per Verification: Contracts.Tests 374 to 374 (phase +0, cumulative +1), Server.Tests 2885 to 2886 (phase +1, cumulative +2), EventStore.Tests 197 to 197 (phase +0, cumulative +0), IntegrationTests 578 to 579 (phase +1, cumulative +3). | matched 40/40 against `b73c3fe4f4c68a476c34b1c0c93d6344179ab19c` using `git diff --name-status --no-renames -z b73c3fe4f4c68a476c34b1c0c93d6344179ab19c --` and `git ls-files --others --exclude-standard -z`. |
