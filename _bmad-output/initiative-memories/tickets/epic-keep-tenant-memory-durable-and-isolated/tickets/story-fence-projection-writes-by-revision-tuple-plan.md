---
title: 'Fence projection writes by revision tuple'
type: feature
ticket: 3
created: '2026-12-17'
status: in-review
baseline_revision: 'd7cf9a772db6fae8956868d772f46a4eed051cac'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
  - '{project-root}/_bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md'
  - '{project-root}/docs/dev/ingestion-workflow-determinism.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces** R1, R3, R19. FR6, FR13, FR75. AD-3 and AD-14.

Carry the confirmed EventStore revision into projection work. Make source-version ordering atomic within a document's generation and epoch on all four adapters.

Provide an explicit native V1 resume operation for file and URL ingestion after a confirmed acceptance returns `503 INGESTION_SCHEDULING_PENDING_RECOVERY`. Use the original unit and operation IDs as locators. The caller retains those IDs and supplies the original request data and file bytes or a verifiable content reference. Preserve tokenless submission semantics and existing file preflight behavior. Preserve same-token retry behavior from Story 34.1.

## Boundaries & Constraints

**Always** Preserve tenant and case scope, tenant ownership checks, tombstones, source publication visibility and replay determinism. Preserve retrieval and maintenance for the first pair. Keep the durable tuple under server control.

**Never** Extend this slice to CloudEvent acceptance (34.2), attempt fencing and completion (34.4), replay (34.5), lifecycle generation fencing (34.14), or pair activation and query leases (34.31). Use the approved pre-release reset for old documents. Keep revisioned case correction under the fence and route its delivery to approved [Story 34.62](story-correct-case-ownership-for-revisioned-source-artifacts.md).

## I/O & Edge-Case Matrix

| ID | Input / state | Observable result |
| -- | ------------- | ----------------- |
| R1, R3 | Confirmed acceptance and verified tenant pair | Scheduling captures tenant, case, unit, the matching accepted event's committed sequence, and the pair. Later events do not change the captured sequence. |
| R1, R3 | Missing, unreadable, mismatched, or ambiguous proof or pair | Admission stays retryable after the durable commit, with zero projection dispatch. Provisioning persists the first declared pair and retries preserve it. |
| R3, R19 | Authorized resume with original IDs and matching inputs after confirmed acceptance | Revalidate the initiating principal and current tenant, case, and unit eligibility. Verify the exact accepted event and tenant pair. Schedule the original unit and operation once across retries and replica replacement, with zero additional EventStore acceptance mutations. Later stream events cannot substitute their sequence for the accepted event. |
| R3, R19 | Resume with mismatched inputs or IDs, revoked scope, deleted unit, or acceptance that cannot be proved | Dispatch no workflow. Return a scoped refusal or retryable pending result as applicable, with recovery guidance for the authorized caller. |
| R1, R3, R19 | Newer write followed by stale delivery, stale retry, duplicate delivery, or older concurrent work | Each adapter retains the newer stored payload and version. Stale graph edges, vector chunks, and publication bookkeeping cannot reappear. A late compensation cannot delete the newer result. |
| R19 | Same case and unit with a different schema generation or embedding epoch | Each declared target pair gets a separate persisted document, including at the same sequence. Writing one leaves its sibling unchanged. |
| R19 | Same case, unit, pair and sequence in two tenants | Tenant A's write and retries cannot change tenant B's stored content or query result. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs` owns confirmed V1 file/URL acceptance and accepted-but-unscheduled recovery. `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs` shows native stream proof validation with the registered reader.
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs` creates `TenantRegisteredEvent`. `src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs` is the AD-14 access boundary for that lifecycle fact.
- `src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.cs` and `TenantIngestionOwnership.cs` already wrap Redis publication writes. `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs` owns index prefixes and key parsing.
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexGraphActivity.cs` writes nodes and edges with separate `IGraphQueryBuilder` commands. `src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs` stores source artifacts through `SaveSourceArtifactAsync`. Its existing SourceVersion checks govern the separate binding and correction flow.

## Tasks & Acceptance

- [ ] Register any new V1 wire names with the same change and synchronize the native route and recovery guidance. Verify file and URL resume in a hosted run with enrolled authoritative reads. Inject refusal after a confirmed commit, observe both IDs and zero dispatch, restore reads, and prove one workflow after concurrent or restarted resumes. Exercise exact acceptance sequence despite a later event, absent or ambiguous proof or pair, input and authority mismatch, tombstones, same-token retry, and ordinary tokenless submission. Use bounded tenant admission and retain actionable scheduling-pending status on transient failure.

- [x] In `src/Hexalith.Memories.EventStore/Keys/`, extend `KeyFamilyRegistry`, `KeyFamily`, `KeyComponent` and `CloudEventKeyBuilder` for explicit projection destination schemas and tag-specific vectors. Reuse issued identifier encoding and register canonical positive schema and epoch components. Keep the existing CloudEvent vectors and accepted destinations fixed.
- [x] In `src/Hexalith.Memories.EventStore/Domain/{Aggregates,Events,States}/`, declare and persist the initial pair `(1, 1)` with tenant registration. Extend `src/Hexalith.Memories.Server/{EventStoreIntegration/CommittedTenantAdmissionReader,Actors/TenantConfigurationActor,Actors/ITenantConfigurationActor}.cs` to resolve verified committed state through the existing actor. A missing pair blocks admission.
- [ ] In `src/Hexalith.Memories.Server/{Ingestion/V1IngestionAcceptanceCoordinator,Ingestion/DaprIngestionWorkflowScheduler,Workflows/IngestionWorkflow,Hosting/MemoriesServerServiceCollectionExtensions}.cs`, bind the tuple to the exact accepted event before scheduling. Carry it through claim-check, retries, projection fan-out and compensation. Preserve old-history replay. Audit directory, annotation, CloudEvent, repair, restore and re-ingestion writers that bypass Story 34.1. Compatibility writers without a tuple cannot mutate a fenced document.
- [x] In `src/Hexalith.Memories.Server/{Infrastructure/IndexSchemaDefinitions,Ingestion/SourcePublicationVisibility,Ingestion/TenantIngestionOwnership}.cs` and `src/Hexalith.Memories.Server/Activities/Indexing/`, make the Redis compare and mutation atomic. Cover syntactic, raw full and chunked vectors, and natural-language vectors. Use exact Int64 comparison and a shared unit/pair guard that prevents older chunks from reappearing after the set shrinks.
- [ ] In `src/Hexalith.Memories.Server/{Graph/GraphQueryBuilder,Graph/IGraphQueryBuilder,Activities/Indexing/IndexGraphActivity,DerivedStores/RedisDerivedStoreService,DerivedStores/PromoteDerivedStoreSourceArtifactActivity}.cs`, guard the graph node and revision-owned edges in one parameterized mutation within the tenant's graph, and guard source-artifact persistence within the existing Redis ownership operation. Scope graph endpoints and publication keys to the same pair. Keep first-pair lookups working and sibling pairs out of current retrieval. Update the existing cleanup activities so compensation matches its own stored revision atomically and unit deletion reaches all its pair documents.
- [x] In `tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs`, run one shared theory through all four real adapters. Read persisted payloads and exercise adjacent sequences above Redis Lua's exact integer range, retries, concurrent ordering, generation and epoch changes independently, and cross-tenant negatives. Add focused registry, provisioning, stream capture and replay cases in the owning test projects.

## Implementation Notes

- 2026-12-17 — The user approved the frozen plan and chose to continue. The status advanced from draft through ready-for-dev to in-progress. Workspace commit `4e79d3e6` recorded the plan before approval. The ledger retains the original comparison revision.

## Plan Change Log

- Decision: 2026-12-17 — The user approved native V1 resume of accepted ingestion, a separate EventStore-backed case correction story (34.62), and the Story 34.4 handoff gate. The Memories ingestion owner leads the resume contract at the existing Story 34.1 acceptance boundary. Platform Operations owns hosted readiness and native-read enrollment with EventStore. The story reviewer verifies recovery evidence. Review remains open. See [the Epic 34 decision](../epic-keep-tenant-memory-durable-and-isolated.md#notes) for the approved order.

- 2026-12-17 — The current File List includes the three approved planning paths for this replan and the accepted-scheduling issuance guard updated in `2b102fa5`. The external gitlink changes in `3e93e388` are declared below. The earlier review counts describe their original snapshots. The resumed runtime review must reconcile against the original baseline and include the issuance guard.

## Review Triage Log

### Quick review — 2026-12-17

Six high, four medium, zero low, one false and zero unverified findings. Eight review patches passed verification. Two compatibility decisions remain open.

| Finding | Verdict | Route | Evidence and disposition |
| ------- | ------- | ----- | ------------------------ |
| Tokenless recovery after accepted readback failure | high | intent_gap | V1 tokenless calls deliberately issue fresh unit and operation IDs, and the 503 carries identifiers that no current retry input consumes. Preserving tokenless semantics and resuming the same accepted work need a recovery contract. |
| Sibling work and ingestion dedup | false | rejected | The current coordinator gets only the tenant registration pair, which provisioning declares as the first pair. It admits no sibling workflow, and the four projection write operations independently admit and persist a distinct pair. The existing active-ingestion workflow is outside Story 34.31's future rebuild and activation entry point. |
| Different-width sibling vectors | high | patch | The sibling hash keys sit outside the current index while all vector activities consulted the first-pair schema. Scope index readiness to writers targeting the current index. |
| Sibling-only unit and case erasure | high | patch | Unit delete checked only the initial syntactic document and case delete enumerated only initial graph labels. Resolve missing initial ownership through the exact unit inventory and enumerate sibling graph nodes for deletion while export keeps its existing query. |
| Stale ordinary publication bookkeeping | high | patch | The revision check now gates publication and independently guards inventory completion and alias retention in the Redis CAS. |
| Obsolete compatibility graph edges | medium | patch | The initial fenced write can inherit stale untagged ingestion relationships. Remove obsolete relationships owned by the compatibility projection. |
| False success from guarded maintenance | medium | patch | Compatibility graph repair and orphan deletion inspect the guarded result or the postcondition before reporting success. |
| Skipped restore mutates inventory | high | patch | A refused compatibility write enters the existing restore failure path before reporting progress or marking inventory. |
| First-pair derived correction | high | intent_gap | The correction endpoint can accept a binding whose revisioned artifact cannot be re-associated through the legacy direct-write worker. Preserving the correction requires authoritative case-reassignment semantics. |
| Complete Redis key limit | medium | patch | Enforce the declared destination limit on the rendered Redis document address including the tenant prefix and chunk ordinal. |
| Cross-tenant query and admission evidence | medium | patch | Assert tenant B's actual query window in the shared test and cite the separate committed-reader identity mismatch coverage. |

### Resumed quick review — 2026-12-17

| Finding | Verdict | Route | Evidence and disposition |
| ------- | ------- | ----- | ------------------------ |
| Tokenless recovery after accepted readback failure | high | patch | The approved replan resolves the original intent gap. Both resume routes use original IDs and compare the committed payload and actor without accepting another command. Ordinary tokenless submissions and same-token retries still use the existing acceptance branch. |
| Case deletion before the case projection updates | high | patch | An active case projection can lag the independent case stream. Resume requires native case proof and refuses a committed deletion as well as a deleted unit. |
| Successful file resume leaves the preflight winner unset | high | patch | Resume promotes its own file preflight reservation after successful scheduling. The endpoint test then repeats an ordinary file submission and observes the original IDs and one command. |
| Unverifiable file reference consumes pending quota | high | patch | Verify referenced bytes, reconcile completed admissions and finish local scheduling preparation before reserving a new pending slot in the accepted scheduler. The exact quota identity and scheduler admission checks remain in use. |
| Transient authority reads lose the recovery response | medium | patch | Resume returns its IDs and retry interval if a case, tenant or source-admission dependency fails transiently before the native proof check. |
| Acceptance and recovery resolve different principal claims | medium | patch | Resume requires an authenticated JWT subject and rejects a conflicting name identifier. A submission using a legacy fallback claim can still use ordinary acceptance and the existing same-token path. A retained actor value from that fallback format carries no claim-type evidence, so this hosted run qualifies operations accepted with a JWT subject. |
| Direct Redis coordination for the workflow lease | high | patch | The existing tenant quota actor persists and owner-checks the bounded lease through Dapr. It serializes state inspection and dispatch across replicas. Pending Dapr inputs and lease contention return retryable recovery. |
| Compatibility graph cleanup removes a newer edge | high | patch | Preserve unversioned endpoints with an incident revision-owned relationship during compatibility cleanup. The FalkorDB contract test creates a causation stub, attempts cleanup, and confirms the relationship persists. An explicit tombstone still permits full deletion. |
| Converged resumes inflate ingestion throughput | medium | patch | The endpoint counts a resumed document when the scheduler receives its Dapr start, even if persistence of the scheduling acknowledgement then fails. A converged response carries zero additional document count. |
| Earlier revision tuple has no full wire closure in the register | medium | carry | Registered the new public refusal code and the observed `ProjectionRevision` field names. The parent `IngestionInput.revision` omits null to preserve historical workflow history. The current additive V1 REST guard requires every new parent field to be emitted. Keep the workflow-parent reservation open pending an explicit compatibility disposition. |
| Revised story paths and phase evidence | medium | patch | Reconciled from the original ledger revision. Local receipt counts distinguish test methods from expanded xUnit execution cases. |

## Design Notes

The pair belongs in physical document identity and the source version belongs in the comparison. Reuse existing backend mutations and shared Redis publication mechanics. Keep alternate documents in the tenant's existing resources under AD-14 Phase 1. Preserve pair-local publication and unit erasure reachability independently.

## Verification

- Within `run-with-temp`, build `tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj` in Debug with `-m:1 --artifacts-path "$TMPDIR/artifacts"` and run the resulting assembly with `-class Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests -noLogo` using the existing Redis Stack and FalkorDB fixtures.
- Run the focused key registry, tenant lifecycle, V1 acceptance, source-publication, ownership and workflow determinism tests by class. Repeat baseline discovery with the same configuration for each affected project.

The resumed verification uses `run-with-temp bash TestResults/story-34.3/resume-focused.sh resume-final`. That script builds the Server and Contracts projects in an isolated checkout with the catalog pinned by this module, runs Debug xUnit v3 `-list full -noLogo`, counts `^    Test method:` rows, then invokes the focused classes with `-class`. The disposable native-readback fault and proof are reproducible with `MEMORIES_RESUME_PROBE_BODY="$PWD/TestResults/story-34.3/resume-native-probe-body.cs" run-with-temp bash TestResults/story-34.3/resume-native-probe.sh`.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| ---------- | -------------- | ------------- |
| Epic 34's September story reservations | `anti-template` | Problem inventory only. The registered October scope governs. |
| 34.7 registry at `392554d98c24c308af7e853aa023a5eeff15f0fc` | `current-narrow-pattern` | Reuse destination schemas, codecs and fixed vectors. |
| Earlier Story 34.3 definition | `historical-reference-only` | Preserve the registered scope and use current source for implementation facts. |
| 34.1 confirmed V1 acceptance | `historical-reference-only` | Consume its accepted result and retry path. |

### Slice Proof

Capture, ordering, and pair disjointness are the three criteria for one source-version fencing slice. The shared storage contract proves ordering and disjointness for the production operations that carry the tuple. Successor stories own coordinator-issued attempts, completion, and pair activation.

### Epic AC Verification

Verified 2026-12-17 against remote main `131a912f01ff16d429da4b3778e38f00063c9c50` and local main `d7cf9a772db6fae8956868d772f46a4eed051cac`. The latter contains the local codec implementation and a gitlink-only commit recording the checkouts already present. The separate workspace sync later replaced the gitlink commit with `cd04c6af54f25663e43c734ca5c035abd67314a0`, restoring the pinned Builds pointer. The product source is identical between those two local revisions.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| ---------- | ----- | ------------------ | -------- | ------- |
| “RedisDerivedStoreService currently compares request.SourceVersion” | Behavior | `git grep -n 'request.SourceVersion < existing.SourceVersion' origin/main -- src/Hexalith.Memories.Server/DerivedStores` | The binding path compares it. Inspection of `SaveSourceArtifactAsync` confirms the projection write records no sequence. | confirmed |
| “Projection code carries no revision tuple” | Absence | `git grep -n -E 'SchemaGeneration|EmbeddingConfigurationEpoch' origin/main -- src` | Exit 1. No tuple definitions or provisioning initialization. | confirmed |
| “Index writes are unconditional” | Behavior | `git grep -n -E 'SourcePublicationVisibility.WriteAsync|BuildMergeMemoryUnitNode' origin/main -- src/Hexalith.Memories.Server/Activities/Indexing` | Current publication, migration and tombstone conditions apply. None compares the committed sequence for its pair. The old claim described the registered October snapshot. | corrected |
| “No projection checkpoint coordinator exists” | Absence | `git grep -in -E 'ProjectionCheckpoint|ProjectionCoordinator' origin/main -- src` | Exit 1. Story 34.4 owns the coordinator. | confirmed |
| “EventStore acceptance returns no source version” | Behavior | `git show origin/main:src/Hexalith.Memories.Server/EventStoreIntegration/CommandAcceptanceResult.cs` | The acceptance receipt supplies no committed sequence. | confirmed |
| “The pinned EventStore client ships an authoritative stream reader that Memories does not use yet” | Existence | `git grep -n 'IAuthoritativeEventStreamReader' origin/main -- src` | Tenant admission consumes the registered reader. The epic's dated note precedes that change. Memory-unit revision capture is still missing. | corrected |
| AD-3 “the generation and epoch are part of the document's identity” and Story 34.31 owns “one tenant-wide atomic active-pair value” | Design | Read adopted AD-3 and AD-14 and resolve `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.31`. | Current architecture also specifies coordinator-installed attempt enforcement. Story 34.4 owns that dependency, and Story 34.31 owns pair activation. | confirmed |

### Remediation Runtime Checklist Applicability

Exercise durable fan-out through the registered ingestion activities. Prove stale delivery and late compensation leave the newer document, ownership inventory, graph edges, publication visibility and chunk set intact. Exercise the existing tombstone and migration-marker rejection paths where they compose with the new fence.

The resume amendment applies to dispatch and owner-checked deduplication. It adds no workflow start site or activity registration. The hosted probe verifies native authority, a bounded Dapr lease, no dispatch during refusal and one dispatch after concurrent resumes. The file test covers the preflight winner, principal and tenant mismatch, mismatched data and a unit tombstone. The live graph test verifies the late compatibility cleanup does not remove a revision-owned relationship. C1 below covers the touched files.

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml`
- `docs/dev/ingestion-workflow-determinism.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Contracts/V1/IngestionInput.cs`
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs`
- `src/Hexalith.Memories.Contracts/V1/MemoriesRoutes.cs`
- `src/Hexalith.Memories.Contracts/V1/ProjectionRevision.cs`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs`
- `src/Hexalith.Memories.EventStore/Domain/Events/TenantRegisteredEvent.cs`
- `src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs`
- `src/Hexalith.Memories.EventStore/Keys/CloudEventKeyBuilder.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyComponent.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyFamily.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyFamilyRegistry.cs`
- `src/Hexalith.Memories.EventStore/Keys/ProjectionDocumentKey.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/DeleteCaseProjectionActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Cases/MemoryUnitDeletionProjectionInput.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/CleanupGraphActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/CleanupInput.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/CleanupSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/CleanupSyntacticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexGraphActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexNaturalLanguageSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticChunksActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSyntacticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/RepairUnitActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/SemanticChunkIndexInput.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/QueueNaturalLanguageEmbeddingRetryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/RecordSourceInventoryOutputActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/SourceInventoryOutputInput.cs`
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreReindexUnitActivity.cs`
- `src/Hexalith.Memories.Server/Actors/ITenantConfigurationActor.cs`
- `src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs`
- `src/Hexalith.Memories.Server/Actors/TenantProjectionPair.cs`
- `src/Hexalith.Memories.Server/Admission/ITenantWorkQuotaActor.cs`
- `src/Hexalith.Memories.Server/Admission/IngestionSchedulingLease.cs`
- `src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs`
- `src/Hexalith.Memories.Server/Cases/CaseService.cs`
- `src/Hexalith.Memories.Server/Consistency/GraphNodeMerger.cs`
- `src/Hexalith.Memories.Server/DerivedStores/DurableDerivedStoreSourceArtifact.cs`
- `src/Hexalith.Memories.Server/DerivedStores/PromoteDerivedStoreSourceArtifactActivity.cs`
- `src/Hexalith.Memories.Server/DerivedStores/PromoteDerivedStoreSourceArtifactInput.cs`
- `src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs`
- `src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedMemoryUnitProjectionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionState.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/IAcceptedProjectionRevisionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/InMemoryMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/MemoryUnitStreamReadProofSource.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/RedisSearchIndexMaintenanceAdapter.cs`
- `src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.Projection.cs`
- `src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs`
- `src/Hexalith.Memories.Server/Graph/IGraphQueryBuilder.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs`
- `src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs`
- `src/Hexalith.Memories.Server/Ingestion/IIngestionWorkflowScheduler.cs`
- `src/Hexalith.Memories.Server/Ingestion/IngestionAcceptanceIdentity.cs`
- `src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs`
- `src/Hexalith.Memories.Server/Ingestion/RefreshPublicationStore.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourceInventoryFailureReconciler.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.Revision.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.cs`
- `src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs`
- `src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs`
- `src/Hexalith.Memories.Server/Migration/RedisNaturalLanguageNamespaceMigrator.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/RetryNaturalLanguageEmbeddingActivity.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/FailedNaturalLanguageEmbeddingRecord.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/IndexInput.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/NaturalLanguageIndexInput.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/QueueNaturalLanguageEmbeddingRetryInput.cs`
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/IngestionInputSerializationTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/CloudEventKeyBuilderTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs`
- `tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RefreshPublicationIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/CleanupActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/RepairUnitActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Restore/RestoreDataPlaneActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Restore/RestoreReindexUnitActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Admission/WorkAdmissionActorSubstitute.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/CaseAndMemoryUnitIdIssuanceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Cases/CaseServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/IngestionEndpointE2ETests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedMemoryUnitProjectionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreWebAppFactory.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/RedisSearchIndexMaintenanceAdapterTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/DaprIngestionWorkflowSchedulerTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs`

### File List Exclusions

- `references/Hexalith.Builds` — owner: Hexalith.CiCd; external shared catalog pin restored by the concurrent workspace sync. Compared from the original ledger baseline and excluded from Story 34.3.
- `references/Hexalith.CiCd` — owner: Hexalith.CiCd; external gitlink recorded by the independent workspace sync `3e93e388`.
- `references/Hexalith.EventStore` — owner: Hexalith.EventStore; external gitlink recorded by the independent workspace sync `3e93e388`.
- `references/Hexalith.Platform` — owner: Hexalith.Platform; external gitlink recorded by the independent workspace sync `3e93e388`.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-17 | create-story | Revalidated the registered v7 ticket and captured the implementation baseline. Existing live Redis and FalkorDB refresh tests passed 8/8. | Debug xUnit v3 `-list full -noLogo`, phase and cumulative delta +0 in each discovery unit. Contracts.Tests 374, EventStore.Tests 217, DomainService.Tests 11, Server.Tests 2886, DerivedStores.Tests 12, IntegrationTests 580 test cases. Command below. | Matched 1/1 against `d7cf9a772db6fae8956868d772f46a4eed051cac` using `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-17 | dev-story | Implemented committed-event capture and verified tenant pair admission. Fenced syntactic, raw and natural-language vector, graph and source-artifact mutation and compensation. Verified native fixtures and legacy replay. | The same Debug xUnit v3 `-list full -noLogo` method-row command below measured Contracts.Tests 374 → 375 (+1), EventStore.Tests 217 → 218 (+1), DomainService.Tests 11 → 11 (+0), Server.Tests 2886 → 2892 (+6), DerivedStores.Tests 12 → 12 (+0), IntegrationTests 580 → 581 (+1). Phase and cumulative deltas agree. Focused execution passed Contracts.Tests 14, EventStore.Tests 106, DomainService.Tests 22, Server.Tests 518, DerivedStores.Tests 22, and live IntegrationTests 4 revision-contract rows plus 8 refresh cases. | Matched 86/86 using `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac --` and `git ls-files --others --exclude-standard -z`, with the named Builds exclusion. |
| 2026-12-17 | code-review | Reviewed all adapter paths, patched the eight in-scope review findings and re-ran the focused matrix. Kept in-review while resolving the two compatibility decisions. | Debug xUnit v3 `-list full -noLogo`, counting the same discovery rows. Contracts 375 → 375 (phase +0, cumulative +1), EventStore 218 → 218 (+0, +1), DomainService 11 → 11 (+0, +0), Server 2892 → 2896 (+4, +10), DerivedStores 12 → 12 (+0, +0), IntegrationTests 581 → 583 (+2, +3). Final execution passed 14, 106, 22, 629, 22 and 14 cases respectively. | Matched 95/95 from the original ledger revision with the same two Git commands and the Builds exclusion. |
| 2026-12-17 | dev-story | Implemented the approved accepted-ingestion resume amendment, native memory-unit and case proof and actor identity checks, preflight promotion, durable owner-checked scheduling, and the hosted probe. | `run-with-temp bash TestResults/story-34.3/resume-focused.sh resume-baseline a69fe36b393cacad125bee3ae4362978c11b8135` and `run-with-temp bash TestResults/story-34.3/resume-focused.sh resume-final` ran comparable Debug xUnit v3 `-list full -noLogo` method-row discovery. Server 2896 → 2898 (phase +2, cumulative +12) and Contracts 375 → 375 (phase +0, cumulative +1). The adapter project stayed at 583 (phase +0, cumulative +3). The scratch hosted probe is excluded from product discovery. | Matched 107/107 cumulatively from the original ledger revision with the two recorded Git commands and the four named gitlink exclusions. |
| 2026-12-17 | code-review | Reviewed the amended diff, corrected stale case reads and claim-check ordering, moved the dispatch lease to Dapr, verified the graph cleanup fence, registered the refusal and the revision tuple fields, and verified the source guards. | The code-review verification and final repeat used the same `resume-focused.sh` Debug discovery lane. Server 2898 → 2898 (phase +0, cumulative +12), Contracts 375 → 375 (phase +0, cumulative +1), and Integration 583 → 583 (phase +0, cumulative +3). Focused execution passed 172 Server cases, 61 Contracts cases and 14 real-adapter cases. | Matched 107/107 from `d7cf9a772db6fae8956868d772f46a4eed051cac` using `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac --` and `git ls-files --others --exclude-standard -z`, applying the declared exclusions. |

Discovery for each named project `$project` in the same `run-with-temp` workspace uses `dotnet build "tests/$project/$project.csproj" --configuration Debug -m:1 --artifacts-path "$TMPDIR/artifacts"`, then `DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/$project/debug/$project.dll" -list full -noLogo`, counting `^    Test method:` rows with `rg -c`. Runner logs are under `TestResults/story-34.3/`. After the external Builds pin change at `cd04c6af54f25663e43c734ca5c035abd67314a0`, all six discovery totals matched and the same live refresh suite passed 8/8 again.


## Cross-Tenant Negative Evidence

**Surfaces:** Redis syntactic and vector keys, search indexes and inventories, the tenant FalkorDB graph, and durable source-artifact persistence.

**Tests:** `Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests`

**Command:** `run-with-temp bash -c 'dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug -m:1 --artifacts-path "$TMPDIR/artifacts" && DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests -noLogo'`

**Result:** Four theory rows passed against live Redis Stack and FalkorDB. Writes, retries, compensation, and erasure for one tenant preserved the second tenant's persisted payload and version for the identical case, unit and pair. First-pair search queries in each tenant returned only their own active documents and excluded sibling pairs. Results are in `TestResults/story-34.3/review-IntegrationTests-focused.log`.

**Resume negative:** In `V1IngestionEventStoreAcceptanceTests.TokenlessResumeUsesTheCommittedIdsWithoutAnotherAcceptance`, a bearer scoped only to tenant B supplies tenant B in the query and tenant A in the original accepted body. The route returns `403` before invoking workflow state or scheduling. The same test independently refuses a different subject from tenant A, mismatched original data, and a tombstoned unit. See the Server receipt from `run-with-temp bash TestResults/story-34.3/resume-focused.sh resume-final`.

## Local Review Readiness

Audited this plan for Epic 34 ticket 3 (Story 34.3) on 2026-12-17. Actual status was `in-progress` and the evaluated status was prospective `in-review`.

| Check | Disposition |
| ----- | ----------- |
| C1 | Passed. The two NUL-delimited Git commands in the development ledger, with the single named external Builds exclusion, match the File List exactly (86/86). |
| C2 | Passed. The create and development rows are contiguous and chronological. Independent Debug builds and xUnit discovery reproduced 375, 218, 11, 2892, 12, and 581 reported discovery entries in the same project order. The ledger counts discovery rows, while execution expands theory cases separately. |
| C3 | Passed. `in-progress` can advance to `in-review` after verification of the full matrix. |
| C4 | Passed. The ticket finder at `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.3` joins ticket 3 to this plan. The archived sprint is read-only. |
| C6 | Passed. No checkpoint-state table is declared in the plan or ticket. |

Independent execution repeated the Verification section's Debug builds and focused xUnit classes, including source guards with `Hexalith.Memories.slnx` and `src` linked under the temporary artifact root. The results were Contracts 14, EventStore 106, DomainService 22, Server 518, DerivedStores 22, IntegrationTests 12 (four revision-contract rows and eight refresh cases), all passed. Logs are the `independent-*-run.log` and `independent-*-discovery.log` files under `TestResults/story-34.3/`.

### Final review disposition

On 2026-12-17, C1 revalidated all 95 paths and C2 reconciled the comparable discovery rows against the original baseline. The final Debug commands repeat the Verification section, with the Server case-service and key-schema classes added and the live revision-contract and refresh classes run together. See `TestResults/story-34.3/final-*-run.log` and `final-*-discovery.log`. C4 still joins Story 34.3 to v7 ticket 3. C6 has no checkpoint-state table. C3 stays `in-review`. No `built` or `done` transition was published.

- Tokenless accepted work cannot be resumed after a native readback refusal without an approved recovery contract. The Memories ingestion owner must determine how to correlate retries without changing tokenless request identity semantics. This does not affect the tested same-token recovery.
- Revisioned source-artifact correction refuses a legacy case relocation. The Memories domain owner must decide how to authorize and commit the reassignment before the workflow can preserve both the correction behavior and projection identity.
- The standalone Aspire fixture started the two projection backends but EventStore exited with status 1 before Memories was ready. The fixture was stopped. Hosted verification depends on healthy EventStore and enrolled native memory-unit reads. The passing adapter tests use dedicated live Redis Stack and FalkorDB fixtures.

### Resumed native EventStore execution

A disposable source topology ran the real Memories and EventStore Gateway and DomainService processes, Dapr 1.19.3 under mTLS, Redis Stack, and FalkorDB. The probe enrolled bound native tenant, case and memory-unit reads. Its scratch Gateway fault returned HTTP 503 after verifying the memory-unit stream and recording its exact sequence and operation, without interrupting command acceptance or other stream reads. The fixture used a tenant ID that satisfies the registered projection-key grammar. The scratch-only observer counted actual Dapr start calls for the tested units.

For both file and URL, the initial submission and explicit resume during the fault returned recovery 503s. The durable stream held one accepted event at sequence 1 and Dapr recorded zero starts during the outage. After restoration, concurrent resumes and a repeat returned the original IDs after one dispatch. The observed workflow inputs carried the captured revision tuple `(1, 1, 1)`. The first run exposed a missing Dapr data contract for the projection pair. A subsequent race exposed a partially visible workflow during a concurrent resume. The pair now serializes through actor remoting, and lease contention or a temporarily unreadable workflow input remains retryable.

| Ingress | Original memory-unit ID | Original EventStore operation ID | Accepted events | Starts with readback blocked | Starts after restoration |
| ------- | ----------------------- | -------------------------------- | --------------- | ---------------------------- | ------------------------ |
| File | `01MA27TMA1ZY72R5H6E8AF44HB` | `01MA27TMA1XRP10G4FG7QFFJN4` | 1 | 0 | 1 |
| Url | `01MA27V4QWFSGE92ME4C55XQNZ` | `01MA27V4QWC4VPAPTZBH2FRA81` | 1 | 0 | 1 |

Evidence is in `TestResults/story-34.3/resume-native-probe-run.log`, `resume-native-read-receipts.log`, and `resume-native-dispatch-receipts.log`. The probe executes one expanded xUnit case containing the file and URL scenarios from a scratch-only fixture amendment. It does not change discovery in the product integration test project.

The separately declared Platform run remains blocked. From the standalone Platform checkout, `dotnet tool run hexalith-module -- debug --manifest references/Hexalith.Memories/module/hexalith.module-manifest.v2.json` exited 2 with `PrerequisiteUnavailable` diagnostics `HXW009` and `HXR015`. Its checked-out Builds catalog `da1456df95616075a909d9e6aadb074a4ef3e49a` differs from the staged pin `1baff7c591cc184838d7b269301626b1b13c9ee3`, and Aspire `17.0.0` differs from the required `17.0.1`. Its catalog bootstrap provisions Memories for bound commands and still needs verified bound-read enrollment for all three domains. Platform Operations owns the named topology qualification. Reopen when that exact launcher starts the candidate with the pinned prerequisites and the gateway verifies the three domains. The rerun does not change the Platform workspace.

### Resumed Review Readiness

The exact artifact is this v7 plan for ticket 3, resolved by `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.3`. Its actual status is `in-review`. The prospective completion status is `done`, and the Platform and workflow wire dispositions prevent that transition.

| Check | Disposition |
| ----- | ----------- |
| C1 | Passed. The cumulative non-empty Git path set matches all 107 File List entries, including the untracked scheduling-lease source. The four named gitlinks are omitted from this count. |
| C2 | Passed for the observed discovery lanes. The append-only ledger records comparable Debug xUnit results and the exact reference revision. Scratch-only fault instrumentation and local result files are ignored evidence under `TestResults/story-34.3/`. |
| C3 | Remains `in-review`. Platform-owned topology verification and the workflow-parent wire reservation remain open. No completion transition was published. |
| C4 | Passed. The ticket finder joins ticket 3 to this in-review plan and identifies prerequisites 34.1 and 34.7. |
| C6 | No checkpoint-state table is declared. The hosted command and the unresolved Platform disposition are recorded with their owner and reopen trigger above. |

### Approved handoff from review

Story 34.3 supplies the authenticated resume contract and its hosted evidence. Story 34.62 supplies the authorized correction contract and its evidence. The Administrator starts [Story 34.4](tickets.toml) after both paths pass their owner verification. The handoff supplies the confirmed tenant, case, unit, EventStore sequence, schema generation, and embedding epoch. Resumed work uses the original committed identity. Corrected work uses the replacement identity after old ownership is closed. Story 34.4 owns coordinator-issued attempts and three current projection acknowledgements.

## Code Review

### 2026-12-17 — Chunk Group 1 (Contracts, EventStore domain/keys, docs/planning; 19/107 files)

**Code review complete.** 7 `decision-needed`, 22 `patch`, 0 `defer`, 6 rejected. (`edge-case-hunter` returned empty results `[]`.)

#### Decision-Needed (Resolved — 2026-12-17)

- [x] [Review][Decision] Non-AD-23 canonical tenant IDs pass provisioning and EventStore acceptance but deterministically crash all projection activities — **Resolved (Option 1 → Patch):** Reject non-AD-23 tenant IDs before EventStore acceptance on revisioned V1 ingestion (fail closed with clear guidance).
- [x] [Review][Decision] Public V1 wire-contract closure incomplete: `IngestionInput.Revision` is unregistered in `WireContractRegister.json` — **Resolved (Option 1 → Patch):** Explicitly approve and register `IngestionInput` and `revision` (`omitNull`) in `WireContractRegister.json` and `WireContractSnapshot.cs` under AD-12.
- [x] [Review][Decision] Story 34.3 bundles two independently demonstrable slices (>5 gates, 107 files) without splitting, checkpoint table, or `tickets.toml` sync — **Resolved (Option 1 → Patch):** Explicitly approve Story 34.3 as a checkpointed umbrella story, add a per-gate checkpoint table, and synchronize `Slice Proof` and `tickets.toml` entry `id = 3`.
- [x] [Review][Decision] Split-created Story 34.62 reproduces broad multi-slice / >5-gate anti-template scope without splitting, dependency edges, or a checkpoint table — **Resolved (Option 1 → Patch):** Split Story 34.62 into Stories 34.62 (authoritative deletion & replacement-ingestion orchestration) and 34.63 (destination graph rebuild, old-scope cleanup, and conditional binding CAS) with `after` edges to Stories 34.9/34.46 and aligned `R9 — Revalidation`.
- [x] [Review][Decision] Chunked review incomplete (`group1` covers 19 of 107 cumulative in-scope paths) — **Resolved (Option 1):** Keep status `in-review`, do not finalize the `code-review` ledger row, and continue sequentially through Groups 2, 3, and 4.
- [x] [Review][Decision] Missing source-payload durability and multi-entry partial-failure contract in Story 34.62; Story 34.4 risk remains `low` — **Resolved (Option 1 → Patch):** Add source-payload retention-until-destination-commit and multi-entry partial-progress requirements to split Stories 34.62 / 34.63 and raise Story 34.4 to `risk = "high"` in `tickets.toml`.
- [x] [Review][Decision] Missing client `*Path` builders for `ResumeIngest` and `ResumeIngestUrl` in `MemoriesRoutes.cs` — **Resolved (Option 1 → Patch):** Add public `ResumeIngestPath` and `ResumeIngestUrlPath` relative segment-escaped builders + `MemoriesRoutesTests` cases.

#### Patch

- [ ] [Review][Patch] Reject non-AD-23 canonical tenant IDs before EventStore acceptance on revisioned V1 ingestion [src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs]
- [ ] [Review][Patch] Register `IngestionInput` and `revision` (`omitNull`) in `WireContractRegister.json` and `WireContractSnapshot.cs` under AD-12 [src/Hexalith.Memories.Contracts/V1/WireContractRegister.json]
- [ ] [Review][Patch] Approve Story 34.3 as a checkpointed umbrella story, add per-gate checkpoint table, and synchronize `Slice Proof` and `tickets.toml` entry `id = 3` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:140-142]
- [ ] [Review][Patch] Split Story 34.62 into focused Stories 34.62 and 34.63 with `after` edges to 34.9/34.46, payload-durability and partial-failure contracts, mandatory `Historical Context Classification`/`Slice Proof`, and Story 34.4 `risk = "high"` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md:1-66]
- [ ] [Review][Patch] Add public `ResumeIngestPath` and `ResumeIngestUrlPath` builders in `MemoriesRoutes.cs` plus `MemoriesRoutesTests` cases [src/Hexalith.Memories.Contracts/V1/MemoriesRoutes.cs:59-62]

- [ ] [Review][Patch] Resume endpoints are rate-limited twice and mis-partitioned before tenant authorization [src/Hexalith.Memories.Server/Hosting/InboundRateLimitPartitionFactory.cs:67-73]
- [ ] [Review][Patch] Newly authored Story 34.62 omits mandatory `Historical Context Classification` and `Slice Proof` sections [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md:1-66]
- [ ] [Review][Patch] Hosted native-readback proof lives only in git-ignored scratch scripts while declared Platform topology remains blocked [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:330-341]
- [ ] [Review][Patch] Missing `correct-course` Change Log row for the approved 2026-12-17 replan (`96448e7f`/`a69fe36b`) and `2b102fa5` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:287-288]
- [ ] [Review][Patch] Resumed `dev-story` Change Log row (Row 4) backfills post-review evidence (`resume-final`), post-review File List (`107/107`), and unexecuted `IntegrationTests` discovery [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:288]
- [ ] [Review][Patch] `ProjectionRevision.IsInitialPair` returns `true` for invalid revisions with `SourceVersion <= 0` [src/Hexalith.Memories.Contracts/V1/ProjectionRevision.cs:24-25]
- [ ] [Review][Patch] `KeyFamilyRegistry.Register` and `ProjectionDocumentKey.Build` validate unprefixed token length against `RedisProjectionMaxBytes` (`153`) [src/Hexalith.Memories.EventStore/Keys/ProjectionDocumentKey.cs:44]
- [ ] [Review][Patch] `CommittedTenantAdmissionReader.IsValidRegistration` accepts half-populated or non-positive projection pair values [src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs:119-140]
- [ ] [Review][Patch] Stale route count (`59` vs `61`), stale review date (`2026-12-07`), and incomplete resume error/ACL documentation [docs/operations/route-surface.md:1-48]
- [ ] [Review][Patch] Stale scheduler names, missing `ProjectionRevision` serializer checklist entry, inverted phrasing, and missing guard test classes [docs/dev/ingestion-workflow-determinism.md:25-228]
- [ ] [Review][Patch] Client-supplied `IngestionInput.Revision` rejection is unverified at the HTTP and scheduler boundaries [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:472-489]
- [ ] [Review][Patch] `ProjectionRevision.IsValid` rejection of zero and negative tuple components is untested [tests/Hexalith.Memories.Contracts.Tests/V1/IngestionInputSerializationTests.cs:15]
- [ ] [Review][Patch] `CloudEventKeyBuilder` refusal of newly registered projection key families is untested [tests/Hexalith.Memories.EventStore.Tests/Keys/CloudEventKeyBuilderTests.cs:91-95]
- [ ] [Review][Patch] `KeyFamilyRegistry` projection destination schema validation is untested [tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs:17-40]
- [ ] [Review][Patch] `ProjectionDocumentKey.Build` rejection of non-projection registered families is untested [tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs:30-36]
- [ ] [Review][Patch] Resume `409 Conflict` endpoint tests do not verify `INGESTION_RESUME_REFUSED` wire code at runtime [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:207-261]
- [ ] [Review][Patch] Baseline `create-story` Change Log row mislabels `Test method:` counts as `test cases` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:285]
- [ ] [Review][Patch] Resumed `code-review` row omits exact `IntegrationTests` discovery/run command and Cross-Tenant Negative Evidence cites stale pre-patch log [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:289-302]
- [ ] [Review][Patch] Blocked Platform record omits explicit `consequence`; carried wire-register disposition omits owner/consequence/reopen trigger [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:115-353]
- [ ] [Review][Patch] Two `corrected` Epic AC Verification rows lack planning-artifact corrections in `tickets.toml` and cite floating `origin/main` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:146-156]
- [ ] [Review][Patch] `IngestionInput.Revision` declared above `MaxContentBytes` and `ProjectionRevision` unsorted in `WireContractRegister.json` [src/Hexalith.Memories.Contracts/V1/IngestionInput.cs:11-16]
- [ ] [Review][Patch] Plan tracking hygiene drift (unchecked completed tasks on lines 67 & 69, `review_loop_iteration: 0`, present-tense superseded disposition, unanchored Story 34.4 link) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:14-357]

#### Rejected

- Failed-provisioning retry omits projection pair and `TenantProvisioningReceipt` drops pair confirmation (`false`) — newly registered tenants commit `(1, 1)` on initial `TenantRegisteredEvent` and preserve it across retries; pre-34.3 tenants intentionally require the approved pre-release reset rather than guessing a pair; no caller or AC requires the pair on `TenantProvisioningReceipt`.
- Group 1 patch contains primitives/docs only with 0 Server/test files (`false`) — artifact of user-requested Chunk Group 1 partitioning; Server runtime files and tests are in Groups 2–4.
- Nullable `IngestionInput.Revision` leaves compatibility writers unfenced (`false`) — explicitly approved in frozen plan `<frozen-after-approval>` (`Boundaries & Constraints` and `Tasks & Acceptance` line 67).
- Initial pair `(1, 1)` keeps legacy Redis addresses / graph labels (`false`) — explicitly approved in frozen plan `Always: Preserve retrieval and maintenance for the first pair`.
- Active-ingestion coordinator reads only initial pair; multi-pair non-suppression is adapter-only (`false`) — explicitly bounded out to Story 34.31 in frozen plan `Boundaries & Constraints`.
- Parent epic R1/R3 three-axis checkpoint coordination / `indexed` completion absent (`false`) — explicitly bounded out to Story 34.4 in Story 34.3 `Slice Proof` and frozen plan `Boundaries & Constraints`.

### 2026-12-17 — Chunk Group 2 (Server Activities, Actors, Admission, Cases, Consistency, DerivedStores; 31/109 in-scope files)

**Code review complete.** 5 `decision-needed`, 29 `patch`, 0 `defer`, 6 rejected. (All 6 lenses completed with zero failed layers; 5 previously logged `story-phase-ledger` findings from Group 1 were carried forward without duplication.)

#### Decision-Needed (Resolved — 2026-12-18)

- [x] [Review][Decision] Group 2 bundles `TenantWorkQuotaActor` scheduling leases and cross-subsystem compatibility-maintenance/erasure surfaces into Story 34.3 beyond Group 1's 2-slice umbrella without per-checkpoint governance — **Resolved (Option 1 → Patch):** Expand Story 34.3's checkpoint table to 4 explicit rows (4-adapter fencing, fenced compensation & sibling erasure, compatibility-writer refusal across repair/restore/derived-store, and V1 resume / `TenantWorkQuotaActor` scheduling lease) and synchronize `Slice Proof` + `tickets.toml` entry `id = 3`.
- [x] [Review][Decision] Chunked review incomplete (Groups 1–2 cover 50 of 109 in-scope paths) and 2 newly surfaced CLI files require chunk assignment and frozen-CLI scope confirmation — **Resolved (Option 1):** Keep status `in-review`, do not finalize the `code-review` ledger row, confirm `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs` and `tests/Hexalith.Memories.Cli.Tests/Cli/ErrorCatalogTests.cs` as narrow continuity fixes for `INGESTION_RESUME_REFUSED`, reconcile them into `File List`, and review them in Chunk Group 4.
- [x] [Review][Decision] `RecordSourceInventoryOutputActivity` skips `inventory.CompleteAsync` on non-initial projection pairs while `IngestionWorkflow` discards the `false` return — **Resolved (Option 2 → Patch):** Fail closed explicitly (`source-inventory-non-initial-pair-unsupported`) in `RecordSourceInventoryOutputActivity` when `input.Revision is { IsInitialPair: false }` and leave pair-aware source-inventory activation to Story 34.31.
- [x] [Review][Decision] `TenantConfigurationActor.GetProjectionPairAsync` holds the non-reentrant actor lock across an uncached remote EventStore read and silently returns `null` when `_tenantReader` is unwired — **Resolved (Option 1 → Patch):** Remove the silent null `_tenantReader` fallback in `TenantConfigurationActor` (require reader in DI or log error / fail loudly when unwired) and keep the authoritative EventStore read uncached until Story 34.31 wires synchronous AD-2 activation/erasure invalidation.
- [x] [Review][Decision] `CORRECTION_PROJECTION_REVISION_REQUIRED` is emitted by `RedisDerivedStoreService.MigrateUnitAsync` and documented in `docs/operations/route-surface.md:44` but unregistered in `WireContractRegister.json` — **Resolved (Option 2 → Patch):** Keep it as a background worker `FailureReasonCode` matching sibling `ApplyCorrectionAsync` codes (outside the HTTP `ErrorResponse.Code` register) and clarify `docs/operations/route-surface.md:44` to state `failureReasonCode: "correction_projection_revision_required"`.

#### Patch

- [ ] [Review][Patch] Expand Story 34.3's checkpoint table to 4 explicit rows (4-adapter fencing, fenced compensation & sibling erasure, compatibility-writer refusal, and V1 resume / `TenantWorkQuotaActor` scheduling lease) and synchronize `Slice Proof` + `tickets.toml` entry `id = 3` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:140-142]
- [ ] [Review][Patch] Fail closed explicitly in `RecordSourceInventoryOutputActivity.RunAsync` when `input.Revision is { IsInitialPair: false }` instead of silently returning `false` before `inventory.CompleteAsync` [src/Hexalith.Memories.Server/Activities/Ingestion/RecordSourceInventoryOutputActivity.cs:13-20]
- [ ] [Review][Patch] Remove silent null `_tenantReader` fallback in `TenantConfigurationActor.GetProjectionPairAsync` (require reader in DI or emit error log on null) and document the uncached EventStore lock-serialization bound for Story 34.31 [src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs:39-85]
- [ ] [Review][Patch] Clarify `docs/operations/route-surface.md:44` that the correction worker persists `failureReasonCode: "correction_projection_revision_required"` on correction status rather than returning an HTTP `ErrorResponse.Code` [docs/operations/route-surface.md:44]

- [ ] [Review][Patch] Make `IndexGraphActivity` fail closed on tombstoned or cross-case fenced revision writes (distinguishing stale no-op from tombstone/case mismatch) and restore `LogInformation` + self-edge debug logging parity [src/Hexalith.Memories.Server/Activities/Indexing/IndexGraphActivity.cs:65-88]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Move `RedisProjectionFence.DeleteAllPairsAsync` out of `Task.WhenAll` in `DeleteMemoryUnitProjectionActivity.DeleteOneAsync` so `muKey` and `UnitInventory` are deleted only after semantic, source-artifact, and FalkorDB deletions succeed [src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs:89-95]
- [ ] [Review][Patch] Thread `SourceUri` through `SemanticChunkIndexInput` and `NaturalLanguageIndexInput` into `SourcePublicationVisibility.WriteRevisionAsync` so parallel `IndexSemanticChunksActivity` and `IndexNaturalLanguageSemanticActivity` runs cannot race `IndexSyntacticActivity` and bypass `admissionClosed` / managed-source visibility [src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticChunksActivity.cs:135-136]
- [ ] [Review][Patch] Guard `RedisDerivedStoreService.SaveSourceArtifactAsync` against overwriting an existing unversioned source artifact (`KEYS[4]`) belonging to a different case or tenant when no revision guard key (`KEYS[1]`) exists yet [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:136-158]
- [ ] [Review][Patch] Reject `RedisDerivedStoreService.MigrateUnitAsync` with `CORRECTION_PROJECTION_REVISION_REQUIRED` when `syntacticKey` (or semantic hashes) carry `projectionSourceVersion`, preventing silent no-op regeneration and split-brain case ownership [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:611-638]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Refuse compatibility re-merge in `GraphNodeMerger.ReMergeFromSyntacticAsync` when `syntacticKey` carries `projectionSourceVersion` (preventing downgrade to an unversioned graph node) and verify `BuildMergeEdge` mutation statistics [src/Hexalith.Memories.Server/Consistency/GraphNodeMerger.cs:79-139]
- [ ] [Review][Patch] Inspect FalkorDB `ResultSet.Statistics` for `BuildRestoreMemoryUnitNode`, `BuildMergeEdge`, and `BuildRestoreEdge` in `RestoreDataPlaneActivity` so version-fenced graph restores throw instead of silently reporting restored [src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs:327-353]
- [ ] [Review][Patch] Pre-check the syntactic revision fence before calling `SourceInventoryStore.InvalidateForRestoreAsync` in `RestoreDataPlaneActivity` so coverage invalidation happens before writing the syntactic hash without mutating inventory on a fenced unit [src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs:310-320]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Include `MemoryUnitProjectionFence {caseId:$caseId}` nodes in `BuildListCaseProjectionIdsForDeletion` so `CaseService.DeleteCaseAsync` erases and tombstones compensated units that have no `CONTAINS` edges [src/Hexalith.Memories.Server/Cases/CaseService.cs:751-758]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Validate `TenantId` and `MemoryUnitId` on `CleanupSemanticActivity`'s revisioned initial-pair branch before constructing Redis keys and executing Lua compensation [src/Hexalith.Memories.Server/Activities/Indexing/CleanupSemanticActivity.cs:50-59]
- [ ] [Review][Patch] Reconcile the 5 unaccounted cumulative diff paths since `d7cf9a77` (add `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs` and `tests/Hexalith.Memories.Cli.Tests/Cli/ErrorCatalogTests.cs` to `File List`; add `.github/hexalith-ci.json`, `.github/workflows/ci.yml`, and `.github/workflows/release.yml` under `File List Exclusions` with `owner: Hexalith.CiCd` for `370dd38f`; update `references/Hexalith.Builds` exclusion reason and repair stale `107/107`, `four named gitlinks`, and `untracked scheduling-lease source` text) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:164-289]
- [ ] [Review][Patch] Run comparable Debug xUnit v3 `-list full -noLogo` discovery for affected `Hexalith.Memories.Cli.Tests` and refresh stale pre-`370dd38f` / pre-`382b8dd1` discovery receipts before finalizing the ledger [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:283-291]
- [ ] [Review][Patch] Guard `_readinessVerifier.EnsureReadyAsync` in `IndexSyntacticActivity` with `if (input.Revision is null or { IsInitialPair: true })` to match all semantic indexing activities [src/Hexalith.Memories.Server/Activities/Indexing/IndexSyntacticActivity.cs:60-62]
- [ ] [Review][Patch] Reject non-empty `AnnotationMemoryUnitIds` on `DeleteMemoryUnitProjectionActivity`'s revision-compensation branch, purge queued NL retry state if applicable, and apply a FalkorDB operation timeout [src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs:37-49]
- [ ] [Review][Patch] Distinguish foreign-case ownership from non-hash residual `UnitInventory` keys in `CaseService.DeleteMemoryUnitAsync` (so residual non-hash keys do not block FalkorDB ownership fallback) and propagate `cancellationToken` / graph timeout on new Redis and FalkorDB calls [src/Hexalith.Memories.Server/Cases/CaseService.cs:687-701]
- [ ] [Review][Patch] Avoid registering uncreated fence keys (`guard`, `guard:documents`, `UnitInventory`) in `TenantIngestionOwnership` on unversioned `RedisDerivedStoreService.SaveSourceArtifactAsync` writes (use `__unused-` / read-only key) and throw `DerivedStoreStateException` on invalid revision [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:128-149]
- [ ] [Review][Patch] Distinguish version-fenced graph nodes from missing corrected case nodes in `RedisDerivedStoreService.MigrateGraphAsync` instead of reporting `CORRECTION_GRAPH_CASE_MISSING` for both [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:670-681]
- [ ] [Review][Patch] Fix compensation activity consistency: log the actual pair-scoped key in `CleanupSyntacticActivity`, emit the compensation `LogWarning` on `CleanupSemanticActivity`'s revisioned branch, and reject whitespace `CaseId` + add a FalkorDB timeout in `CleanupGraphActivity` [src/Hexalith.Memories.Server/Activities/Indexing/CleanupGraphActivity.cs:46-51]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Validate `workflowId` and `owner` with `ArgumentException.ThrowIfNullOrWhiteSpace` in `TenantWorkQuotaActor.TryClaimIngestionScheduleAsync` / `ReleaseIngestionScheduleAsync`, treat same-owner active-lease retry as idempotent (`true`), and distinguish active-lease contention from `TenantPending` exhaustion in diagnostics [src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs:39-75]
- [ ] [Review][Patch] Update `Historical Context Classification` and `Slice Proof` to classify Story 34.28 (`current-narrow-pattern`), Historical Stories 1.5/1.6 (`anti-template`), and touched compatibility-writer stories (`historical-reference-only`) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:131-143]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Add real-actor unit tests in `WorkAdmissionQuotaTests.cs` covering `TenantWorkQuotaActor.TryClaimIngestionScheduleAsync` / `ReleaseIngestionScheduleAsync` (duplicate claim refusal, same-owner idempotency, 30s expiry eviction, `TenantPending` cap, owner-checked release, state persistence) [src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs:39-85]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Add unit and live Redis/FalkorDB integration tests exercising revision-scoped compensation (exact rollback, stale-revision no-op, blank-`CaseId` refusal) in `CleanupSyntacticActivity`, `CleanupSemanticActivity`, and `CleanupGraphActivity` [src/Hexalith.Memories.Server/Activities/Indexing/CleanupSyntacticActivity.cs:44-52]
- [ ] [Review][Patch] Add unit tests in `RedisDerivedStoreServiceTests.cs` exercising `ApplyCorrectionAsync` on a revisioned `DurableDerivedStoreSourceArtifact` (`CORRECTION_PROJECTION_REVISION_REQUIRED`, zero `regenerateAsync` calls, no intake-fence mutation) and `BuildMoveUnversionedMemoryUnitCase` [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:612-616]
- [ ] [Review][Patch] (Remediation Checklist Cat. 3) Add unit tests in `CaseServiceTests.cs` exercising `DeleteMemoryUnitAsync` fallback ownership branches when initial syntactic hash is absent (`HasOwnedCaseAsync == true`, foreign-case refusal, non-hash inventory fallback, and FalkorDB single-owner/mismatch/multi-owner) [src/Hexalith.Memories.Server/Cases/CaseService.cs:687-701]
- [ ] [Review][Patch] Assert direct `:CaseProjection` node absence (`MATCH (c:CaseProjection {id:$caseId}) RETURN count(c) == 0`) after `DeleteCaseProjectionActivity.RunAsync` in `SiblingOnlyUnitCanBeResolvedForErasureWithoutChangingExport` [src/Hexalith.Memories.Server/Activities/Cases/DeleteCaseProjectionActivity.cs:42-43]
- [ ] [Review][Patch] Add test verifying `PromoteDerivedStoreSourceArtifactActivity` forwards non-null `Revision` (and resulting `ProjectionKey`) to `SaveSourceArtifactAsync` [src/Hexalith.Memories.Server/DerivedStores/PromoteDerivedStoreSourceArtifactActivity.cs:59]
- [ ] [Review][Patch] Add test verifying `QueueNaturalLanguageEmbeddingRetryActivity` forwards non-null `Revision` onto `FailedNaturalLanguageEmbeddingRecord` [src/Hexalith.Memories.Server/Activities/Ingestion/QueueNaturalLanguageEmbeddingRetryActivity.cs:83]
- [ ] [Review][Patch] Add test verifying `RedisDerivedStoreService.SaveSourceArtifactAsync` throws `DerivedStoreStateException("SOURCE_ARTIFACT_SCOPE_INVALID")` on cross-case Lua refusal (`-2`) [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:155-158]
- [ ] [Review][Patch] Add live Redis Stack integration coverage for fenced-document refusal in `RestoreDataPlaneActivity`, `RestoreReindexUnitActivity`, and `RepairUnitActivity`, plus a `DataContractSerializer` round-trip test for `TenantProjectionPair` [src/Hexalith.Memories.Server/Actors/TenantProjectionPair.cs:1-15]

#### Rejected

- Group 2 diff lacks tests, V1 admission/resume, provisioning, and workflow orchestration (`false`) — artifact of user-requested Chunk Group 2 partitioning; those surfaces are covered in Groups 1, 3, and 4.
- Initial-pair `(1, 1)` storage keys use legacy addresses/labels rather than uniform pair-encoded keys (`false`) — explicitly approved in frozen plan `<frozen-after-approval>` (`Always: Preserve retrieval and maintenance for the first pair`).
- Optional `Revision == null` compatibility path accepted at adapter boundaries (`false`) — explicitly approved in frozen plan `<frozen-after-approval>` and `Tasks & Acceptance` line 67 for legacy/compatibility writers.
- `RedisDerivedStoreService.FinalizeBindingAsync` accepts revisioned source artifacts (`false`) — intentional per Story 34.3 / Story 34.62 design: bindings remain finalizable for revisioned units while legacy direct-write case correction refuses with `CORRECTION_PROJECTION_REVISION_REQUIRED`.
- `RedisProjectionFence.HasOwnedCaseAsync` matches compensated guard hashes during `CaseService.DeleteMemoryUnitAsync` (`false`) — intended so deletion of an accepted-but-compensated unit reaches and cleans up its retained guard hashes and `MemoryUnitProjectionFence` nodes.
- Unversioned `CleanupSyntacticActivity` omits `SourceArtifact` and `CleanupGraphActivity` / `DeleteMemoryUnitProjectionActivity` always return `true` (`low`) — preserves pre-34.3 behavior with no caller depending on `false`; changing it adds complexity without concrete caller harm.
