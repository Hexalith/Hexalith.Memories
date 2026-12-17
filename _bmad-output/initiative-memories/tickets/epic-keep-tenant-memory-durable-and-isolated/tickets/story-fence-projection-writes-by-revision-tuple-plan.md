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

## Design Notes

The pair belongs in physical document identity and the source version belongs in the comparison. Reuse existing backend mutations and shared Redis publication mechanics. Keep alternate documents in the tenant's existing resources under AD-14 Phase 1. Preserve pair-local publication and unit erasure reachability independently.

## Verification

- Within `run-with-temp`, build `tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj` in Debug with `-m:1 --artifacts-path "$TMPDIR/artifacts"` and run the resulting assembly with `-class Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests -noLogo` using the existing Redis Stack and FalkorDB fixtures.
- Run the focused key registry, tenant lifecycle, V1 acceptance, source-publication, ownership and workflow determinism tests by class. Repeat baseline discovery with the same configuration for each affected project.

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

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md`
- `docs/dev/ingestion-workflow-determinism.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Contracts/V1/IngestionInput.cs`
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs`
- `src/Hexalith.Memories.Contracts/V1/ProjectionRevision.cs`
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

Discovery for each named project `$project` in the same `run-with-temp` workspace uses `dotnet build "tests/$project/$project.csproj" --configuration Debug -m:1 --artifacts-path "$TMPDIR/artifacts"`, then `DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/$project/debug/$project.dll" -list full -noLogo`, counting `^    Test method:` rows with `rg -c`. Runner logs are under `TestResults/story-34.3/`. After the external Builds pin change at `cd04c6af54f25663e43c734ca5c035abd67314a0`, all six discovery totals matched and the same live refresh suite passed 8/8 again.


## Cross-Tenant Negative Evidence

**Surfaces:** Redis syntactic and vector keys, search indexes and inventories, the tenant FalkorDB graph, and durable source-artifact persistence.

**Tests:** `Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests`

**Command:** `run-with-temp bash -c 'dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug -m:1 --artifacts-path "$TMPDIR/artifacts" && DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests -noLogo'`

**Result:** Four theory rows passed against live Redis Stack and FalkorDB. Writes, retries, compensation, and erasure for one tenant preserved the second tenant's persisted payload and version for the identical case, unit and pair. First-pair search queries in each tenant returned only their own active documents and excluded sibling pairs. Results are in `TestResults/story-34.3/review-IntegrationTests-focused.log`.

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

### Approved handoff from review

Story 34.3 supplies the authenticated resume contract and its hosted evidence. Story 34.62 supplies the authorized correction contract and its evidence. The Administrator starts [Story 34.4](tickets.toml) after both paths pass their owner verification. The handoff supplies the confirmed tenant, case, unit, EventStore sequence, schema generation, and embedding epoch. Resumed work uses the original committed identity. Corrected work uses the replacement identity after old ownership is closed. Story 34.4 owns coordinator-issued attempts and three current projection acknowledgements.
