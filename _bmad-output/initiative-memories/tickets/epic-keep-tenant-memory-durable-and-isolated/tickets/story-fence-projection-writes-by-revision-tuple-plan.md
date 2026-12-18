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
review_loop_iteration: 1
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

- [x] Register any new V1 wire names with the same change and synchronize the native route and recovery guidance. Verify file and URL resume in a hosted run with enrolled authoritative reads. Inject refusal after a confirmed commit, observe both IDs and zero dispatch, restore reads, and prove one workflow after concurrent or restarted resumes. Exercise exact acceptance sequence despite a later event, absent or ambiguous proof or pair, input and authority mismatch, tombstones, same-token retry, and ordinary tokenless submission. Use bounded tenant admission and retain actionable scheduling-pending status on transient failure.

- [x] In `src/Hexalith.Memories.EventStore/Keys/`, extend `KeyFamilyRegistry`, `KeyFamily`, `KeyComponent` and `CloudEventKeyBuilder` for explicit projection destination schemas and tag-specific vectors. Reuse issued identifier encoding and register canonical positive schema and epoch components. Keep the existing CloudEvent vectors and accepted destinations fixed.
- [x] In `src/Hexalith.Memories.EventStore/Domain/{Aggregates,Events,States}/`, declare and persist the initial pair `(1, 1)` with tenant registration. Extend `src/Hexalith.Memories.Server/{EventStoreIntegration/CommittedTenantAdmissionReader,Actors/TenantConfigurationActor,Actors/ITenantConfigurationActor}.cs` to resolve verified committed state through the existing actor. A missing pair blocks admission.
- [x] In `src/Hexalith.Memories.Server/{Ingestion/V1IngestionAcceptanceCoordinator,Ingestion/DaprIngestionWorkflowScheduler,Workflows/IngestionWorkflow,Hosting/MemoriesServerServiceCollectionExtensions}.cs`, bind the tuple to the exact accepted event before scheduling. Carry it through claim-check, retries, projection fan-out and compensation. Preserve old-history replay. Audit directory, annotation, CloudEvent, repair, restore and re-ingestion writers that bypass Story 34.1. Compatibility writers without a tuple cannot mutate a fenced document.
- [x] In `src/Hexalith.Memories.Server/{Infrastructure/IndexSchemaDefinitions,Ingestion/SourcePublicationVisibility,Ingestion/TenantIngestionOwnership}.cs` and `src/Hexalith.Memories.Server/Activities/Indexing/`, make the Redis compare and mutation atomic. Cover syntactic, raw full and chunked vectors, and natural-language vectors. Use exact Int64 comparison and a shared unit/pair guard that prevents older chunks from reappearing after the set shrinks.
- [x] In `src/Hexalith.Memories.Server/{Graph/GraphQueryBuilder,Graph/IGraphQueryBuilder,Activities/Indexing/IndexGraphActivity,DerivedStores/RedisDerivedStoreService,DerivedStores/PromoteDerivedStoreSourceArtifactActivity}.cs`, guard the graph node and revision-owned edges in one parameterized mutation within the tenant's graph, and guard source-artifact persistence within the existing Redis ownership operation. Scope graph endpoints and publication keys to the same pair. Keep first-pair lookups working and sibling pairs out of current retrieval. Update the existing cleanup activities so compensation matches its own stored revision atomically and unit deletion reaches all its pair documents.
- [x] In `tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs`, run one shared theory through all four real adapters. Read persisted payloads and exercise adjacent sequences above Redis Lua's exact integer range, retries, concurrent ordering, generation and epoch changes independently, and cross-tenant negatives. Add focused registry, provisioning, stream capture and replay cases in the owning test projects.

## Implementation Notes

- 2026-12-17 — The user approved the frozen plan and chose to continue. The status advanced from draft through ready-for-dev to in-progress. Workspace commit `4e79d3e6` recorded the plan before approval. The ledger retains the original comparison revision.

## Plan Change Log

- Decision: 2026-12-17 — The user approved native V1 resume of accepted ingestion, a separate EventStore-backed case correction story (34.62), and the Story 34.4 handoff gate. The Memories ingestion owner leads the resume contract at the existing Story 34.1 acceptance boundary. Platform Operations owns hosted readiness and native-read enrollment with EventStore. The story reviewer verifies recovery evidence. Review remained open at that point. See [the Epic 34 decision](../epic-keep-tenant-memory-durable-and-isolated.md#notes) for the approved order.

- 2026-12-17 — The current File List includes the three approved planning paths for this replan and the accepted-scheduling issuance guard updated in `2b102fa5`. The external gitlink changes in `3e93e388` are declared below. The earlier review counts describe their original snapshots. The 2026-12-18 reconciliation includes the issuance guard and all later external changes.

- 2026-12-18 — Applied all four groups of review patches. The approved identity decision requires one authenticated subject at acceptance and recovery. The approved four checkpoints retain separate evidence. The planning split leaves 34.62, 34.63 and 34.4 unstarted. The frozen intent and matrix are unchanged.

## Review Triage Log

### Quick review — 2026-12-17

The two December 17 tables record decisions at those snapshots. The checkpoint evidence below gives the current disposition.

Six high, four medium, zero low, one false and zero unverified findings. Eight review patches passed verification. Two compatibility decisions were open at that review. The approved recovery and correction split superseded them.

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
| Acceptance and recovery resolve different principal claims | medium | patch | The first patch checked `sub` at resume only. Group 3 Option 1 now requires the same issuer-bound subject at acceptance and recovery. |
| Direct Redis coordination for the workflow lease | high | patch | The existing tenant quota actor persists and owner-checks the bounded lease through Dapr. It serializes state inspection and dispatch across replicas. Pending Dapr inputs and lease contention return retryable recovery. |
| Compatibility graph cleanup removes a newer edge | high | patch | Preserve unversioned endpoints with an incident revision-owned relationship during compatibility cleanup. The FalkorDB contract test creates a causation stub, attempts cleanup, and confirms the relationship persists. An explicit tombstone still permits full deletion. |
| Converged resumes inflate ingestion throughput | medium | patch | The endpoint counts a resumed document when the scheduler receives its Dapr start, even if persistence of the scheduling acknowledgement then fails. A converged response carries zero additional document count. |
| Earlier revision tuple has no full wire closure in the register | medium | resolved | Owner: Memories Contracts. Consequence: the missing parent reservation held workflow compatibility open. Reopen trigger: explicit approval of the AD-12 `omitNull` exception. Group 1 approved it. The register’s 1.7 entries and the observed snapshot now cover `IngestionInput.revision` and its nested types. The exception applies only to first registration of this optional replay field. |
| Revised story paths and phase evidence | medium | patch | Reconciled from the original ledger revision. Local receipt counts distinguish test methods from expanded xUnit execution cases. |

## Design Notes

The pair belongs in physical document identity and the source version belongs in the comparison. Reuse existing backend mutations and shared Redis publication mechanics. Keep alternate documents in the tenant's existing resources under AD-14 Phase 1. Preserve pair-local publication and unit erasure reachability independently.

## Verification

- Within `run-with-temp`, build `tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj` in Debug with `-m:1 --artifacts-path "$TMPDIR/artifacts"` and run the resulting assembly with `-class Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests -noLogo` using the existing Redis Stack and FalkorDB fixtures.
- Run the focused key registry, tenant lifecycle, V1 acceptance, source-publication, ownership and workflow determinism tests by class. Repeat baseline discovery with the same configuration for each affected project.

Run `run-with-temp bash tools/verify-native-ingestion-resume.sh` from the repository root with the local EventStore sources, Docker, Dapr and Aspire available. It copies current sources to the private workspace, injects a native read outage and a lost start acknowledgement, and replaces the Memories worker. The persistent results are under `TestResults/native-ingestion-resume/`. The final discovery and execution commands are recorded with the Change Log.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| ---------- | -------------- | ------------- |
| Epic 34's September story reservations | `anti-template` | Problem inventory only. The registered October scope governs. |
| 34.7 registry at `392554d98c24c308af7e853aa023a5eeff15f0fc` | `current-narrow-pattern` | Reuse destination schemas, codecs and fixed vectors. |
| Earlier Story 34.3 definition | `historical-reference-only` | Preserve the registered scope and use current source for implementation facts. |
| 34.1 confirmed V1 acceptance | `historical-reference-only` | Consume its accepted result and retry path. |
| Story 34.28 | `current-narrow-pattern` | Reuse tenant quota ownership, bounded pending work and Dapr actor persistence. |
| Stories 34.36, 34.6 and 34.1 | `current-narrow-pattern` | Use issued identifiers, committed tenant readback and the V1 acceptance receipt. |
| Stories 1.5 and 1.6 | `anti-template` | Earlier fan-out and unconditional write assumptions cannot prove revision ordering. |
| Stories 8.2, 9.2, 23.7 and 26.2 | `historical-reference-only` | Locate repair, natural-language retry, curated indexing and restore paths. Verify each against current ownership checks. |

### Slice Proof

Story 34.3 has four approved checkpoints with separate evidence. The first captures a verified revision and orders writes within each physical pair across syntactic, vector, graph and source-artifact adapters. The second scopes compensation to the exact winner and erases siblings only on terminal deletion. The third refuses incompatible repair, restore, correction and curated writes. The fourth binds V1 file and URL recovery to the accepted subject, IDs and request, with a durable TenantWorkQuotaActor scheduling lease. See the story plan for the owner, state and evidence of each checkpoint.

Capture, ordering, and pair disjointness are the three criteria for one source-version fencing slice. The shared storage contract proves ordering and disjointness for the production operations that carry the tuple. Successor stories own coordinator-issued attempts, completion, and pair activation.

### Checkpoint evidence

| Checkpoint | Review state | Completion date | Disposition |
| ---------- | ------------ | --------------- | ----------- |
| 1. Four-adapter fencing | completed | 2026-12-18 | Owner: Memories projections. Tests verified the committed sequence and pair, issued keys, replay and fan-out. `RevisionOrderAndPairIsolationAreEnforcedByTheAdapter` covers separate generation and epoch changes, ordering above 2^53, duplicate delivery and persisted cross-tenant results on all four adapters. |
| 2. Fenced compensation and sibling erasure | completed | 2026-12-18 | Owner: Memories storage. Tests verified version, owner, guard and publication checks before cleanup. Live adapter and inventory tests cover stale and duplicate compensation, corrupt metadata, retained graph endpoints, partial erasure and terminal removal across pairs. |
| 3. Compatibility-writer refusal | completed | 2026-12-18 | Owner: Memories ingestion. Tests verified repair, restore, curated ownership, source artifacts, namespace migration and retries. The live restore regression now returns `source-inventory-admission-closed` before any restored output. Revisioned targets refuse mutation before inventory invalidation. |
| 4. V1 resume and `TenantWorkQuotaActor` scheduling lease | completed | 2026-12-18 | Memories verified [authenticated file and URL recovery](#route-catalog-and-authenticated-recovery--2026-12-18) through the named local Platform with the EventStore candidate. Both retained the original IDs through a read outage, lost acknowledgement and worker replacement. Each had one acceptance, zero starts during the outage, one eventual start and a persisted tuple. Dependency pins are unchanged. C2 keeps 34.3 in review. |

### Epic AC Verification

Verified 2026-12-17 against remote main `131a912f01ff16d429da4b3778e38f00063c9c50` and local main `d7cf9a772db6fae8956868d772f46a4eed051cac`. The latter contains the local codec implementation and a gitlink-only commit recording the checkouts already present. The separate workspace sync later replaced the gitlink commit with `cd04c6af54f25663e43c734ca5c035abd67314a0`, restoring the pinned Builds pointer. The product source is identical between those two local revisions.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| ---------- | ----- | ------------------ | -------- | ------- |
| “RedisDerivedStoreService currently compares request.SourceVersion” | Behavior | `git grep -n 'request.SourceVersion < existing.SourceVersion' 131a912f01ff16d429da4b3778e38f00063c9c50 -- src/Hexalith.Memories.Server/DerivedStores` | The binding path compares it. Inspection of `SaveSourceArtifactAsync` confirms the projection write records no sequence. | confirmed |
| “Projection code carries no revision tuple” | Absence | `git grep -n -E 'SchemaGeneration\|EmbeddingConfigurationEpoch' 131a912f01ff16d429da4b3778e38f00063c9c50 -- src` | Exit 1. No tuple definitions or provisioning initialization. | confirmed |
| “Index writes are unconditional” | Behavior | `git grep -n -E 'SourcePublicationVisibility.WriteAsync\|BuildMergeMemoryUnitNode' 131a912f01ff16d429da4b3778e38f00063c9c50 -- src/Hexalith.Memories.Server/Activities/Indexing` | Current publication, migration and tombstone conditions apply. None compares the committed sequence for its pair. The old claim described the registered October snapshot. | corrected |
| “No projection checkpoint coordinator exists” | Absence | `git grep -in -E 'ProjectionCheckpoint\|ProjectionCoordinator' 131a912f01ff16d429da4b3778e38f00063c9c50 -- src` | Exit 1. Story 34.4 owns the coordinator. | confirmed |
| “EventStore acceptance returns no source version” | Behavior | `git show 131a912f01ff16d429da4b3778e38f00063c9c50:src/Hexalith.Memories.Server/EventStoreIntegration/CommandAcceptanceResult.cs` | The acceptance receipt supplies no committed sequence. | confirmed |
| “The pinned EventStore client ships an authoritative stream reader that Memories does not use yet” | Existence | `git grep -n 'IAuthoritativeEventStreamReader' 131a912f01ff16d429da4b3778e38f00063c9c50 -- src` | Tenant admission consumes the registered reader. The epic's dated note precedes that change. Memory-unit revision capture is still missing. | corrected |
| AD-3 “the generation and epoch are part of the document's identity” and Story 34.31 owns “one tenant-wide atomic active-pair value” | Design | Read adopted AD-3 and AD-14 and resolve `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.31`. | Current architecture also specifies coordinator-installed attempt enforcement. Story 34.4 owns that dependency, and Story 34.31 owns pair activation. | confirmed |

On 2026-12-18 the same commands at both named commits and on the working tree reproduced one binding comparison, five indexing call sites and zero coordinator matches. Tuple matches changed from 0 to 39 and reader references from 2 to 3. Native proof now covers unit and case streams. The command receipt still omits sequence. Rechecked AD-3 and AD-14 and the 34.31 ticket. Ticket 3 records the corrected baseline claims about publication gates and tenant readback.

### Remediation Runtime Checklist Applicability

Exercise durable fan-out through the registered ingestion activities. Prove stale delivery and late compensation leave the newer document, ownership inventory, graph edges, publication visibility and chunk set intact. Exercise the existing tombstone and migration-marker rejection paths where they compose with the new fence.

1. **Dispatch.** All 29 unique `nameof(...Activity)` references in `IngestionWorkflow` have a matching `RegisterActivity<T>` in `MemoriesWorkflowRegistration`. Workflow, determinism and hosted dispatch tests passed.
2. **Child workflows.** No new child start or unobserved orchestration. Replay, claim-check ordering and workflow input serialization guards passed.
3. **Ownership.** The negative evidence below covers tenant isolation. Real store tests include quota release on definite refusal, ambiguous scheduling, owner replacement and expiry, publication CAS, stale retries, source provenance, graph and inventory repair and guarded erasure. Non-initial inventory publication fails explicitly until 34.31.
4. **Migration.** The namespace migrator and marker monitor suites passed. Guarded legacy documents refuse incompatible migration. Rollback and staging cleanup are unchanged.
5. **File ownership.** See C1 and the cumulative ledger.

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml`
- `docs/dev/ingestion-workflow-determinism.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs`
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
- `src/Hexalith.Memories.Server/Activities/Ingestion/PublishRefreshActivity.cs`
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
- `src/Hexalith.Memories.Server/Admission/WorkReservation.cs`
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
- `src/Hexalith.Memories.Server/Hosting/InboundRateLimitPartitionFactory.cs`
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
- `src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/RetryNaturalLanguageEmbeddingActivity.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/FailedNaturalLanguageEmbeddingRecord.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/IndexInput.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/NaturalLanguageIndexInput.cs`
- `src/Hexalith.Memories.Server/Workflows/Contracts/QueueNaturalLanguageEmbeddingRetryInput.cs`
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs`
- `tests/Hexalith.Memories.Cli.Tests/Cli/ErrorCatalogTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/IngestionInputSerializationTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/MemoriesRoutesTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterGuard.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/CloudEventKeyBuilderTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs`
- `tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/NaturalLanguageErasureIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/ReferencedSourceProducerIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RefreshPublicationIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/SourceInventoryIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/SourceInventoryProducerIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/CleanupActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/IndexGraphActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/RepairUnitActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/QueueNaturalLanguageEmbeddingRetryActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Restore/RestoreDataPlaneActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Restore/RestoreReindexUnitActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Admission/WorkAdmissionActorSubstitute.cs`
- `tests/Hexalith.Memories.Server.Tests/Admission/WorkAdmissionQuotaTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/CaseAndMemoryUnitIdIssuanceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Cases/CaseServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/DerivedStores/RedisDerivedStoreServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/IngestionEndpointE2ETests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedMemoryUnitProjectionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreWebAppFactory.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/RedisSearchIndexMaintenanceAdapterTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/DaprIngestionWorkflowSchedulerTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/IngestionAcceptanceIdentityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowDualEmbeddingTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs`
- `tools/native-ingestion-resume.cs.inc`
- `tools/verify-native-ingestion-resume.sh`

### File List Exclusions

- `.github/hexalith-ci.json` — owner: Hexalith.CiCd; external module policy delivered in `370dd38f`.
- `.github/workflows/ci.yml` — owner: Hexalith.CiCd; external CI delivery in `370dd38f`.
- `.github/workflows/release.yml` — owner: Hexalith.CiCd; external release delivery in `370dd38f`.
- `references/Hexalith.Builds` — owner: Hexalith.CiCd; shared catalog restoration in `cd04c6af` and independent pin deliveries in `370dd38f` and `b6e6c7c3`.
- `references/Hexalith.CiCd` — owner: Hexalith.CiCd; external gitlink from the independent sync in `3e93e388`.
- `references/Hexalith.EventStore` — owner: Hexalith.EventStore; external gitlink from the independent sync in `3e93e388`.
- `references/Hexalith.Platform` — owner: Hexalith.Platform; external gitlink from the independent sync in `3e93e388`.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-17 | create-story | Revalidated the registered v7 ticket and captured the implementation baseline. Existing live Redis and FalkorDB refresh tests passed 8/8. | Debug xUnit v3 `-list full -noLogo`, phase and cumulative delta +0 in each discovery unit. Contracts.Tests 374, EventStore.Tests 217, DomainService.Tests 11, Server.Tests 2886, DerivedStores.Tests 12, IntegrationTests 580 and Cli.Tests 380 test methods. CLI discovery was repeated retrospectively. See the commands below. | Matched 1/1 at `4e79d3e6` excluding the Hexalith.CiCd Builds restoration in `cd04c6af` against `d7cf9a772db6fae8956868d772f46a4eed051cac` using `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac 4e79d3e6 --`. |
| 2026-12-17 | dev-story | Implemented committed-event capture and verified tenant pair admission. Fenced syntactic, raw and natural-language vector, graph and source-artifact mutation and compensation. Verified native fixtures and legacy replay. | The same Debug xUnit v3 `-list full -noLogo` method-row command below measured Contracts.Tests 374 → 375 (+1), EventStore.Tests 217 → 218 (+1), DomainService.Tests 11 → 11 (+0), Server.Tests 2886 → 2892 (+6), DerivedStores.Tests 12 → 12 (+0), IntegrationTests 580 → 581 (+1). CLI 380 → 380 (+0) verified on the bracketing commits with no CLI changes. Phase and cumulative deltas agree. Focused execution passed Contracts.Tests 14, EventStore.Tests 106, DomainService.Tests 22, Server.Tests 518, DerivedStores.Tests 22, and live IntegrationTests 4 revision-contract rows plus 8 refresh cases. | Matched 86/86 in `TestResults/story-34.3/implementation.patch` using `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac --` and `git ls-files --others --exclude-standard -z`, with the named Builds exclusion. |
| 2026-12-17 | code-review | Reviewed all adapter paths, patched the eight in-scope review findings and re-ran the focused matrix. Kept in-review while resolving the two compatibility decisions. | Debug xUnit v3 `-list full -noLogo`, counting the same discovery rows. Contracts 375 → 375 (phase +0, cumulative +1), EventStore 218 → 218 (+0, +1), DomainService 11 → 11 (+0, +0), Server 2892 → 2896 (+4, +10), DerivedStores 12 → 12 (+0, +0), IntegrationTests 581 → 583 (+2, +3), CLI 380 → 380 (+0, +0, unchanged on the bracketing commits). Final execution passed 14, 106, 22, 629, 22 and 14 cases respectively for the first six units. | Matched 95/95 in `TestResults/story-34.3/final-review.patch` and at `d355a04d` from the original ledger revision with the same two Git commands and the Builds exclusion. |
| 2026-12-17 | code-review | Restored phase attribution for `2b102fa5`. Strengthened the existing issuance inventory to include accepted scheduling. | Debug xUnit test methods at `d355a04d` and `2b102fa5` via `bash "$g/history.sh"`. Contracts 375 (+0, +1), EventStore 218 (+0, +1), DomainService 11 (+0, +0), Server 2896 (+0, +10), DerivedStores 12 (+0, +0), Integration 583 (+0, +3), CLI 380 (+0, +0). | Matched 96/96 using `git diff --name-status --no-renames -z d7cf9a77 2b102fa5 --` with the Builds exclusion. |
| 2026-12-17 | correct-course | Restored the approved recovery and correction replan in `96448e7f` and `a69fe36b`. The three gitlinks in `3e93e388` are external. | Debug xUnit test methods at `2b102fa5` and `a69fe36b` via `bash "$g/history.sh"`. Contracts 375 (+0, +1), EventStore 218 (+0, +1), DomainService 11 (+0, +0), Server 2896 (+0, +10), DerivedStores 12 (+0, +0), Integration 583 (+0, +3), CLI 380 (+0, +0). | Matched 99/99 using `git diff --name-status --no-renames -z d7cf9a77 a69fe36b --` with four gitlink exclusions. |
| 2026-12-17 | dev-story | Implemented the approved native recovery amendment. The development receipts predate the final actor lease and deleted-case review. | `run-with-temp bash TestResults/story-34.3/resume-focused.sh resume-baseline a69fe36b393cacad125bee3ae4362978c11b8135` and `run-with-temp bash TestResults/story-34.3/resume-focused.sh resume-dev`. Debug test methods, Server 2896 → 2898 (+2, +12), Contracts 375 → 375 (+0, +1). Executed 171 and 61 cases. Only these two projects ran at that handoff. | Blocked for the intermediate path set. `git reflog` and `git diff --name-status --no-renames -z d7cf9a77 d4b86f13 --` identify a combined post-review snapshot only. Owner: Memories story owner. Consequence: the pre-review File List cannot be independently certified. Reopen trigger: recover the development-only patch or exact path manifest. |
| 2026-12-17 | code-review | Checked stale case reads, lease ownership, claim-check ordering, graph cleanup and wire registration. The deleted-case extension `AndCases` strengthened an existing method. Focused Server execution rose from 171 to 172 cases. | `run-with-temp bash TestResults/story-34.3/resume-focused.sh resume-review` and the same command with `resume-final`. Server 2898 → 2898 (+0, +12), Contracts 375 → 375 (+0, +1) with 61 cases. `run-with-temp bash "$g/historical.sh"` independently reproduced Integration 583 (+0, +3) and 14 cases at `382b8dd1`. Other bracketing method counts via `bash "$g/history.sh"` were EventStore 218 (+0, +1), DomainService 11 (+0, +0), DerivedStores 12 (+0, +0), CLI 380 (+0, +0). | Matched 107/107 at `d4b86f13` with four gitlink exclusions using `git diff --name-status --no-renames -z d7cf9a77 d4b86f13 --`. The rebase onto `370dd38f` preserved 107/107 at `5b74a952` with seven exclusions. |
| 2026-12-17 | code-review | CLI continuity amendment at `382b8dd1` added one refusal message and one expanded theory case. No proprietary command was added. | `bash "$g/history.sh"` at `370dd38f` and `382b8dd1` plus `git diff --name-status 5b74a952 382b8dd1`. CLI 380 → 380 methods (+0, +0). Only those two CLI paths changed in the amendment. Server 2898 (+0, +12), Contracts 375 (+0, +1), Integration 583 (+0, +3), EventStore 218 (+0, +1), DomainService 11 (+0, +0), DerivedStores 12 (+0, +0). | Matched 109/109 using `git diff --name-status --no-renames -z d7cf9a77 382b8dd1 --` with all seven exclusions. |
| 2026-12-18 | code-review | Reviewed all four groups (19 + 31 + 31 + 28 = 109 paths) at `5d20a3da`. The user left all 16 new Group 4 findings open as action items. No patches applied. | Debug xUnit v3 test methods, review phase +0 and external delta +0 in each assembly. Baseline → final (cumulative story delta) Contracts 374 → 375 (+1), EventStore 217 → 218 (+1), DomainService 11 → 11 (+0), Server 2886 → 2898 (+12), DerivedStores 12 → 12 (+0), Integration 580 → 583 (+3), CLI 380 → 380 (+0). With `g=TestResults/story-34.3/g4-5d20a3da`, ran `run-with-temp bash "$g/base.sh"`, `run-with-temp bash "$g/run.sh"` and `run-with-temp bash "$g/discovery.sh"`. The last two runs produced identical method lists. See Group 4 for the original receipts. | Originally blocked at 107/112 after four exclusions. Retrospective reconciliation matched 109/109 via `git diff --name-status --no-renames -z d7cf9a77 5d20a3da --` after including both CLI paths and the three CI exclusions. |
| 2026-12-18 | code-review | The user confirmed completion of Groups 1–4. Applied the selected patches in four checkpoints, including Group 3 Option 1, restore ordering, owner-checked erasure, compatibility refusal, wire closure, hosted restart and planning corrections. | `run-with-temp bash "$g/before.sh"` at `3cb04a8c` and `run-with-temp bash "$g/check.sh"` on the candidate. Debug xUnit test methods, Contracts 375 → 377 (+2, +3), EventStore 218 → 218 (+0, +1), DomainService 11 → 11 (+0, +0), Server 2898 → 2908 (+10, +22), DerivedStores 12 → 14 (+2, +2), Integration 583 → 589 (+6, +9), CLI 380 → 380 (+0, +0). External delta +0 per unit. | Matched 128/128 against `d7cf9a772db6fae8956868d772f46a4eed051cac` using `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac --` and `git ls-files --others --exclude-standard -z` with seven exclusions. |
| 2026-12-18 | dev-story | Verified the EventStore catalog fix and authenticated recovery on the named Platform. Only this plan changed in Memories. | No Memories test source changed. External `Hexalith.EventStore.Server.Tests` Debug discovery via `run-with-temp bash TestResults/story-34.3/catalog/event-tests.sh before` and the same command with `final`, counting `^    Test method:` from `dotnet exec "$d" -list full -noLogo`, 5422 → 5424 (+2 phase, +2 cumulative for this external fix). | Matched 128/128 Memories paths with seven exclusions. The two external paths are `src/Hexalith.EventStore.ServiceDefaults/Routing/DaprRouteCatalogStateStore.cs` and `tests/Hexalith.EventStore.Server.Tests/Routing/CatalogBackendHttpTests.cs`. |

The 2026-12-18 audit restored missing historical rows and corrected attribution without changing the original baseline. Parentheses give phase and cumulative deltas in test methods. Expanded test cases are separate. No separate QA phase ran. Abbreviations refer to `Hexalith.Memories.{Contracts.Tests,EventStore.Tests,DomainService.Tests,Server.Tests,DerivedStores.Tests,IntegrationTests,Cli.Tests}` in the order used above.

Local receipts use `g=TestResults/story-34.3/remediation`. `run-with-temp bash "$g/base.sh"`, `bash "$g/history.sh"` (each revision runs under `run-with-temp`), and `run-with-temp bash "$g/before.sh"` repeat discovery at the original baseline, five intermediate revisions and the pre-patch HEAD. The external catalog and CI deliveries contributed +0 methods per unit. Counts at `370dd38f` equal `a69fe36b` and counts at `3cb04a8c` equal `382b8dd1`. The 2026-12-17 CLI amendment is isolated by `git diff 5b74a952 382b8dd1`. Discovery for unexecuted intermediate lanes is attributed only to the available bracketing snapshots.

Each isolated copy runs `dotnet build "tests/$project/$project.csproj" --configuration Debug -m:1 --artifacts-path "$scratch/artifacts"`, then `DiffEngine_Disabled=true dotnet exec "$scratch/artifacts/bin/$project/debug/$project.dll" -list full -noLogo`. Count `^    Test method:` with `rg -c`. For the historical adapter repeat, set `project=Hexalith.Memories.IntegrationTests` and run `DiffEngine_Disabled=true dotnet exec "$scratch/artifacts/bin/$project/debug/$project.dll" -class "$project.Indexing.ProjectionRevisionFenceIntegrationTests" -class "$project.Ingestion.RefreshPublicationIntegrationTests" -parallel none -noLogo`. Both `resume-adapters-run.log` and the independent `historical-IntegrationTests-run.log` show 14 passing cases.

### Candidate execution — 2026-12-18

The commands below use the runner and paths above in disposable workspaces. All reported executions passed with zero failures, errors or skips. Each runner invokes `DiffEngine_Disabled=true dotnet exec "$dll"` with the named `-class` selectors followed by `-parallel none -noLogo`. The standard Server run uses the test project's default `bin/Debug/net11.0` layout because its repository discovery guards resolve paths from that directory.

| Execution | Command or runner input | Expanded cases |
| --------- | ----------------------- | -------------- |
| Contracts, EventStore, DomainService, DerivedStores and CLI | `run-with-temp bash "$g/check.sh"` with `after Contracts.Tests,EventStore.Tests,DomainService.Tests,DerivedStores.Tests,Cli.Tests all` | 797, 323, 22, 24 and 513 |
| Server including issuance, routing, workflow replay, cleanup and admission | `run-with-temp bash "$g/default.sh" <<<"complete Server.Tests all"` | 4,690 |
| Focused Server repeat and comparable discovery | `run-with-temp bash "$g/check.sh"` with `final Server.Tests focused` followed by `final IntegrationTests,Contracts.Tests,EventStore.Tests,DomainService.Tests,DerivedStores.Tests,Cli.Tests list` | 536 Server cases, already included above |
| Live adapters, publication, inventory, producer, migration and erasure | `run-with-temp bash "$g/check.sh"` with `recheck IntegrationTests Indexing.ProjectionRevisionFenceIntegrationTests Ingestion.RefreshPublicationIntegrationTests Ingestion.SourceInventoryIntegrationTests Ingestion.ReferencedSourceProducerIntegrationTests Ingestion.NaturalLanguageErasureIntegrationTests Migration.EmbeddingMigrationMarkerMonitorIntegrationTests Ingestion.SourceInventoryProducerIntegrationTests` | 216 |
| Native file and URL recovery | `run-with-temp bash tools/verify-native-ingestion-resume.sh` | 1 additional case in an instrumented temporary checkout |

These six full suites, the selected integration classes and the separate hosted case account for 6,586 passing cases. The focused Server repeat is excluded from that total. The local verification receipt is `TestResults/story-34.3/remediation/audit.log`.

The native probe runs directly from the module. The local runner scripts and expanded receipts are ignored evidence. To reproduce the integration selection without a local runner, build as above and supply one `-class "$project.$class"` per relative class in the integration row. The previously failing `SourceInventoryIntegrationTests.ActualRestoreActivityHonorsSourceInventoryBeforeAnyRestoredOutputWrite` and `RestoreReindexAndRepairCannotReplaceOrRemoveFencedVectors` both ran in that selection.

## Cross-Tenant Negative Evidence

**Storage.** `ProjectionRevisionFenceIntegrationTests.RevisionOrderAndPairIsolationAreEnforcedByTheAdapter` ran against Redis Stack and FalkorDB. Across syntactic, vector, graph and artifact writes, tenant A's late writes, retries, compensation and erasure preserved B's payload and version for the same unit, case and pair. First-pair queries in each tenant excluded the other tenant and sibling pairs. See the integration command above and `TestResults/story-34.3/remediation/recheck-IntegrationTests-run.log`.

**Admission and recovery.** Both file and URL variants of `InvalidScopeOrLocatorRefusesBeforeAcceptanceAndDispatch` and `TokenlessResumeUsesTheCommittedIdsWithoutAnotherAcceptance` ran in the Server selection. A conflicting query and body returned `403`. A valid B principal with B's active case and body replayed A's IDs and received `409`. Exactly one proof request went to B, no A case read occurred, and no new mutation or workflow call followed. Changed principal or content also returned `INGESTION_RESUME_REFUSED`. The quota actor tests isolate identical workflow IDs by tenant. See `TestResults/story-34.3/remediation/final-Server.Tests-run.log` and `complete-Server.Tests-run.log`.

## Local Review Readiness

Audited this plan for Epic 34 ticket 3 (Story 34.3) on 2026-12-17. Actual status was `in-progress` and the evaluated status was prospective `in-review`.

| Check | Disposition |
| ----- | ----------- |
| C1 | Passed. The two NUL-delimited Git commands in the development ledger, with the single named external Builds exclusion, match the File List exactly (86/86). |
| C2 | Passed. The create and development rows are contiguous and chronological. Independent Debug builds and xUnit discovery reproduced 375, 218, 11, 2892, 12, and 581 reported discovery entries in the same project order. The ledger counts discovery rows, while execution expands theory cases separately. |
| C3 | Passed. `in-progress` can advance to `in-review` after verification of the full matrix. |
| C4 | Passed. The ticket finder at `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.3` joins ticket 3 to this plan. The archived sprint is read-only. |
| C6 | Passed. No checkpoint-state table had been declared at that snapshot. |

Independent execution repeated the Verification section's Debug builds and focused xUnit classes, including source guards with `Hexalith.Memories.slnx` and `src` linked under the temporary artifact root. The results were Contracts 14, EventStore 106, DomainService 22, Server 518, DerivedStores 22, IntegrationTests 12 (four revision-contract rows and eight refresh cases), all passed. Logs are the `independent-*-run.log` and `independent-*-discovery.log` files under `TestResults/story-34.3/`.

### Earlier review disposition — 2026-12-17

The first review verified 95 paths and retained `in-review` pending tokenless recovery and revisioned case correction decisions. The approved replan added native V1 resume and assigned correction to the successor backlog. Its four-checkpoint refinement and the new receipts below supersede that review's readiness assessment. Historical test logs remain under `TestResults/story-34.3/`.

### Resumed native EventStore execution

On 2026-12-18 the trusted fixture ran the real Memories and EventStore Gateway and DomainService processes with Dapr 1.19.3 under mTLS, Redis Stack and FalkorDB. It enrolled bound tenant, case and memory-unit reads. After verifying the committed memory-unit event and recording the exact sequence and operation, the temporary Gateway fault returned HTTP 503. Both submission and explicit resume returned the original IDs while reads were blocked. No workflow started during the outage.

After restoration the probe discarded one acknowledgement after dispatch and restarted the Memories worker with durable state intact. Repeated recovery converged on the original IDs. Both the Dapr dispatch receipt and history counted one start. Each completed workflow's input and the Redis syntactic document for the same tenant, case and unit held sequence 1, generation 1 and epoch 1.

| Ingress | Original memory-unit ID | Original EventStore operation ID | Accepted events | Starts with readback blocked | Starts after restoration |
| ------- | ----------------------- | -------------------------------- | --------------- | ---------------------------- | ------------------------ |
| File | `01MA4KRYXNF18PS6Y1SSZMTR0Z` | `01MA4KRYXN7DRMQJ4C4SWZKXFP` | 1 | 0 | 1 |
| URL | `01MA4KTJ82HNSDMFRT2C8TT22K` | `01MA4KTJ83042QKNX15CQ0PP5S` | 1 | 0 | 1 |

The final `run-with-temp bash tools/verify-native-ingestion-resume.sh` passed. The probe body is `tools/native-ingestion-resume.cs.inc`. Retained `resume-native-probe-run.log`, `resume-native-read-receipts.log` and `resume-native-dispatch-receipts.log` under `TestResults/native-ingestion-resume/`. The earlier concurrent recovery run is preserved in `TestResults/story-34.3/resume-native-probe-run.log`.

**Earlier Platform prerequisite check on 2026-12-18.** From the standalone Platform checkout at `f8e0c139`, `run-with-temp dotnet tool run hexalith-module -- debug --manifest references/Hexalith.Memories/module/hexalith.module-manifest.v2.json` exited 2 with `PrerequisiteUnavailable HXR015`. The launcher observed Aspire CLI `17.0.0+2d325b13709752ba6d9a943635c5e2940a2530c0` and required `Aspire.AppHost.Sdk/17.0.1`. The previous `HXW009` catalog mismatch cleared. The checked-out and staged Builds pins agree at `53b8ac80`. Platform references Memories `370dd38f`, which predates the candidate. See `TestResults/story-34.3/remediation/platform.log`.

Owner: Platform Operations with EventStore. Consequence: the local trusted fixture proves recovery but the named Platform deployment cannot receive qualification and 34.3 cannot close. Reopen trigger: run the candidate through the declared launcher with matching prerequisites, confirm native read enrollment for all three domains and repeat file and URL recovery. No Platform files or dependencies changed.

The separate local AppHost diagnostic `run-with-temp bash "$g/aspire.sh"` started the containers. `aspire wait memories --timeout 20 --non-interactive` timed out after 20 seconds. `aspire describe --non-interactive` showed EventStore exited 1 and Memories waiting. The fixture was stopped. The trusted fixture supplied the successful local proof above.

### Resumed Review Readiness

The actual artifact is `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md`. The 2026-12-18 audit evaluated prospective `done` against actual `in-review`.

| Check | Disposition |
| ----- | ----------- |
| C1 | Passed. The two NUL-delimited commands in the final row returned 133 tracked paths and two new probe files. `git diff --name-status -M -z d7cf9a77 --` found no renames. The seven named exclusions leave 128/128 in both directions. The lease is tracked and both CLI paths are included. |
| C2 | All seven method counts and phase deltas reconcile. The amended ledger distinguishes the 171-case development receipt from the 172-case review, records the issuance guard, replan and CLI amendment, and preserves the historical development-only path blocker. The missing intermediate manifest prevents full historical certification. |
| C3 | Kept `in-review`. No completion transition while the historical evidence gap and named Platform qualification remain open. |
| C4 | Passed. `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.3` and the folder-specific `find` for ticket 3 resolve this plan and prerequisites 34.1 and 34.7. No archived tracker changed. |
| C6 | Four dated dispositions above, three completed and one explicitly blocked. `git log -p --` for this plan contained no earlier checkpoint labels to preserve. The wire reservation is closed. Named Platform evidence is still required. |

### Direct review readiness recheck — 2026-12-18

Ticket 34.3, `story-fence-projection-writes-by-revision-tuple-plan.md` at the path above. Actual and evaluated state `in-review`. The readiness audit paused before a new review pass. No status change or final review row.

| Check | Result |
| ----- | ------ |
| C1 | Passed. Repeated the last ledger row’s two Git commands and the rename check against `d7cf9a772db6fae8956868d772f46a4eed051cac`. All 128 paths match after seven owned exclusions, including both untracked probe files in scope. No renames. |
| C2 | Blocked on historical file ownership. The original and current discovery lists match their respective receipts for all seven assemblies. `git reflog`, `git fsck --no-reflogs --unreachable --no-progress` and the saved patches yielded no development-only manifest for the December 17 recovery amendment. The pre-rebase snapshot `d4b86f1376e4b4bf605b6e2787dfc8316e7e43e2` already contains the reviewed lease. The user knows of no separate copy. The development row’s owner, consequence and reopen trigger still apply. |
| C3 | Retain `in-review`. Completion requires both historical reconciliation and Platform recovery evidence. |
| C4 | Passed. `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.3` and the same lookup with `find epic-keep-tenant-memory-durable-and-isolated 3` resolve this plan alone. |
| C6 | Checked `git log -p --` for this plan. No earlier checkpoint labels were dropped. Three completed rows and one dated blocker remain. |

With `g=TestResults/story-34.3/remediation`, repeated the commands under Candidate execution and the original `base.sh` discovery in disposable workspaces. The repeat used separate log names. See `$g/audit343-counts.log`, `$g/audit343-*` and `$g/repeat343-Server.Tests-run.log`. All 6,586 candidate cases passed with zero skips. The hosted probe again observed one acceptance, zero starts during the outage and one start after recovery for each ingress. All 29 workflow activity names have registrations. Repeating the Epic AC checks reproduced the counts above.

**Platform readiness passed. Native recovery remains blocked.** In a disposable copy of Platform `841612a425a29693959c1cc174d8a572eb36c34f`, the current Memories worktree was applied over the pinned Memories sources without changing gitlinks. `run-with-temp bash "$g/audit343-pinned.sh"` ran `dotnet tool run hexalith-module -- debug --manifest references/Hexalith.Memories/module/hexalith.module-manifest.v2.json` with Aspire CLI 17.0.1, Dapr CLI 1.19.1 and runtime 1.19.3. The launcher reported all resources healthy in 203.516 seconds and confirmed cleanup. Direct Aspire inspection found no standalone AppHost. See `$g/audit343-pinned.log`.

`run-with-temp bash "$g/audit343-enrollment.sh"` repeated the launch with startup diagnostics in the temporary copies. All resources were healthy after 173.454 seconds and teardown succeeded. The services recorded only configuration presence and domain membership in `$g/audit343-enrollment.log`. Memories used the real command store and had bound command configuration, but lacked `Authentication:BoundStreamRead:PrivateKey`. EventStore registered a public key for Memories and allowed bound commands. Its `Authentication:BoundStreamRead:AllowedDomains:memories` included none of `memories-tenants`, `memories-cases` or `memories-memory-units`. This matches Platform’s `src/Hexalith.Platform.Composition/PlatformRoutingCatalogBootstrap.cs` participant loop. With no read key, `MemoryUnitStreamReadProofSource.IssueAsync` returns no proof and the EventStore client refuses the read. Platform Operations and EventStore must enroll all three domains and configure the corresponding read proof before repeating the file and URL outage, restart and single-dispatch checks on Platform.

### Platform configuration recheck — 2026-12-18

Step 1 repeated both ticket lookups from the direct review recheck (C4). Only `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md` matched 34.3. Actual and evaluated status remain `in-review` (C3). At Memories `5b7b9dfe983aa12b17a6089383f629e076c5c9f1`, with `baseline=d7cf9a772db6fae8956868d772f46a4eed051cac`, `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z` matched all 128 listed paths and seven exclusions (C1). `git diff --name-status -M --diff-filter=R -z "$baseline" --` found no renames. The reflog still lacks a separate pre-review recovery patch or path manifest (C2). The Memories story owner needs that December 17 snapshot to certify the intermediate file list. The readiness audit paused before another review. Plan history retains all four checkpoint labels, with three completed and one blocked (C6).

Standalone Platform `bc330998126d606a33fc94f9d2941ff2bc3a47a1` supersedes the enrollment finding at `841612a4`. Its local catalog bootstrap uses the Memories workload’s run-specific key for both proof purposes. It requires the three native domains on `memories-domain-service`, grants only those reads, retains command permissions and adds the workload read POST and local realm operation. No hosted chart, dependency or gitlink changed. The launcher used the Memories candidate over Platform’s `5d20a3da` pin in disposable copies.

**Platform verification.** Logs are under `g=TestResults/story-34.3/platform-config`. `run-with-temp bash "$g/published.sh" published` verified the 6.20.1 tool archive against the lock, ran `python3 eng/verify-platform-pins.py`, built the composition tests in Release with `HexalithBuildsPublishedToolRoot` and ran xUnit directly. The catalog and Dapr checks passed (2/2), including native proofs for each domain, cross-tenant refusal, rejection of missing domains and key isolation. The local realm and Memories container transport classes passed (68/68). Discovery matched the original 585 methods (+0). This resolved the earlier container fixture failure with locally built Tooling 1.0.0.

**Separate limits.** `run-with-temp bash "$g/test.sh" before` stopped at Debug restore with NU1903 for Microsoft.Bcl.Cryptography 10.0.2 in TestExtension. `run-with-temp bash "$g/check.sh" final` passed the two focused checks but the historical hosted graph test required `HEXALITH_PLATFORM_HOSTED_EVENTSTORE_ROOT` and an approved historical revision. No audit settings or reference pins changed.

**Runtime evidence.** `run-with-temp bash "$g/control.sh"` repeated `tools/verify-native-ingestion-resume.sh` with a separate log directory. Both HTTP ingress paths passed in the single trusted fixture test, including the Redis tuple. See `control/resume-native-probe-run.log`.

`run-with-temp bash "$g/launch.sh"` exercised the initial binding through the declared launcher. Each tenant, case and memory-unit command produced one authoritative event at head 1 with matching correlation. A repeat (`final.sh`) hit MSB4018 on a locked ServiceDefaults dependency file and timed out with HXR027. On the committed Platform candidate, `run-with-temp bash "$g/recovery.sh"` reached healthy status in 252.915 seconds and confirmed all three domains, the read and command keys and the real store. The synthetic tenant setup stopped at `TenantProvisioningProjectionException` before ingestion. See `launch.log`, `final.log` and `restart.log`.

**Named Platform recovery probes.** The disposable Memories server called the production coordinator with a synthetic claims principal. EventStore, its signed native reads, Dapr and the quota actor used the actual local Platform bindings. The probes used the checked-in fault injection from `tools/verify-native-ingestion-resume.sh` in the disposable sources. They did not exercise the HTTP authentication boundary.

- `run-with-temp bash "$g/second.sh"` verified tenant registration, activation and case creation against the committed correlations. File and URL each recorded one acceptance, zero starts during the read outage and one dispatch after restoration with a lost acknowledgement. The replacement worker could not confirm completion. The file lacked an embedding credential and the synthetic URL had no content service.
- `run-with-temp bash "$g/third.sh"` supplied the development embedding fixture and loopback content. Both dispatch counts repeated. The test tenant lacked indexes and the file workflow failed. The replacement correctly declined to acknowledge a failed workflow.
- `run-with-temp bash "$g/fourth.sh"` added fixture setup for tenant indexes and aliases. The initial command stopped at `RouteCatalogUnavailableException` in `DaprRouteCatalogStateStore.ReadAsync` after launcher readiness. See `second.log`, `third.log` and `fourth.log`.
- `run-with-temp bash "$g/repeat.sh"` repeated the indexed probe. The launcher reported healthy in 143.775 seconds. The first tenant command again failed at the catalog state read before any ingestion or fault injection. The backend reported unavailable and the run exited 1. Teardown succeeded. See `last.log` and `last-errors.log`. Both indexed attempts used the same Platform revision. The underlying cause remains unconfirmed.

### Route catalog and authenticated recovery — 2026-12-18

**Diagnosis.** The original `platform-config/fourth.log` and `last.log` locate the refusal on the first tenant command, before tenant index creation or ingestion fault injection. They preserve neither a Dapr status nor a correlated backend exception. `last-errors.log` groups unrelated failures by type. The original indexed coordinator replay and an authenticated control both passed without a catalog fault (`diag2.log`, `http1.log`). The cause of those two historical failures remains unproven.

**Reproduction.** Local receipts below use `g=TestResults/story-34.3/catalog`. With Platform `bc330998126d606a33fc94f9d2941ff2bc3a47a1`, Builds 6.20.1 and the pinned EventStore `946688d8e2aa177e9117d54c9eef52fb5dbe836a`, the launcher reported healthy in 240.547 s. After authenticated recovery, pausing only that run’s Redis reproduced `RouteCatalogUnavailableException` (Backend) in `DaprRouteCatalogStateStore.ReadAsync`. The strong GET took 10,544.9 ms. Dapr 1.19.3 returned HTTP 500 with `ERR_STATE_GET` and a timeout. `EnsureSuccessStatusCode` threw and the store translated the exception into a generic refusal. The same worker made 85 successful reads and refused one. See `http2.log`, `http2-delay.log` and `http2-catalog.log`. Independent Dapr calibration confirmed the Redis I/O timeout and immediate recovery (`calibrate.log`).

**EventStore fix.** `RouteCatalogStateHttpClientFilter` deliberately removes generic retries to protect writes. That left a transient read failure terminal even when the next strong GET could recover. In standalone Hexalith.EventStore, `src/Hexalith.EventStore.ServiceDefaults/Routing/DaprRouteCatalogStateStore.cs` now allows one additional strong GET only for HTTP 500 with a bounded Dapr `ERR_STATE_GET` envelope. It uses the same cell and credential, honors caller cancellation and allows one extra second. Recovery requires HTTP 200, a usable ETag and the existing state and binding checks. No stale or absent fallback, write replay, disclosure of backend text, or change to tenant scope, ACLs or lease checks. The production file in `5e2e47f3b` matched both candidate copies (SHA-256 `0b6f0ebe8555695e68f5045c9dab335f5ab347c99166a9a346761eee4d25090f`).

**Platform runs.** Disposable copies used Memories `3108d323` over the launcher pin, Aspire CLI 17.0.1 and `dotnet tool run hexalith-module -- debug --manifest references/Hexalith.Memories/module/hexalith.module-manifest.v2.json` with matching `down`. Baseline diagnostics classified status and error type only. Candidate runs used the uninstrumented EventStore reader alongside the test-only probe hooks. No pin change.

- On Platform `13a2e41f96b3c6f400eb741b8b83d4ccfbff7ab8` with Builds 6.22.0, readiness took 267.907 s. After worker replacement the same controlled catalog fault produced a 10,545 ms GET/500 followed immediately by GET/200 in 175.5 ms. All 84 reads returned committed state with ETag. See `current2-pair.log`, `current2-delay.log`, `current2-catalog.log` and `current2.log`.
- On the December 18 Platform revision, readiness took 352.327 s. The pause began 17 s later, just before tenant registration. The outer gateway attempt timed out. On the next attempt the strong GET returned 500 in 7,033.6 ms and a fresh GET returned 200 in 193.8 ms. Registration, activation and case creation then matched their native correlations. Workers 74900 and 97198 completed both recovery paths below. The URL returned pending until the replacement could confirm it. See `matched-interval.log`, `matched-pair.log`, `matched.log` and `matched-receipts.log` (file 8 blocked and 4 restored reads, URL 8 and 12).

**Startup limit.** A separate attempt at the first command with the original reader (`run-with-temp bash "$g/initial.sh"`) exited 1 with HXR025 before readiness. EventStore finished and the launcher cleaned up. The retry (`run-with-temp bash "$g/original.sh"`) hit MSB4018 because another build held `Hexalith.Memories.Contracts.deps.json`. The failed launcher was stopped and `down` completed. See `initial.log`, `original-msbuild.log` and `original.log`. Neither attempt injected a fault. The unpatched reproduction above is a post-readiness catalog read following ingestion. The candidate also exercised the first tenant command.

**Authenticated V1 evidence.** `current2.log` and `current2-receipts.log` record worker 27868 and replacement 18320. Both routes returned 401 independently for missing app channel token and missing bearer, 403 for a different tenant at submit and resume, and 409 for a different subject on resume. During the injected native read outage, submit and resume returned 503 `INGESTION_SCHEDULING_PENDING_RECOVERY` with the original IDs, zero dispatches and no workflow. Restoration followed by acknowledgement loss after scheduling returned 503 with one dispatch. The replacement returned 202 twice for each original pair.

| Source | Memory unit | Operation | Blocked / restored native reads | Acceptances / dispatches / execution starts | Persisted version / generation / epoch |
| --- | --- | --- | --- | --- | --- |
| File | `01MA4Z6W1KETM5Y6651G2QEBXN` | `01MA4Z6W1KTYG6K0FS6BY85AXT` | 8 / 4 | 1 / 1 / 1 | 1 / 1 / 1 |
| URL | `01MA4Z7D9EN532BE6PDF16ABXF` | `01MA4Z7D9E945DGJW7WC3WV4SD` | 7 / 7 | 1 / 1 / 1 | 1 / 1 / 1 |

Every native read showed head 1 and one sequence-1 acceptance matching the operation. Dapr history contained one `ExecutionStarted` per unit and both workflows completed. The workflow input tuple matched the tenant-specific Redis syntactic hash, including checks of tenant, case and unit.

**Scope.** The disposable server exercised the real HTTP pipeline with short-lived non-admin development JWTs from the Builds composition factory and the run’s app token. Native registration, activation, case and ingestion commands, signed reads, the quota actor, workflows and stores used Platform. Fixtures seeded tenant and case projections and indexes, allowed a loopback URL only in the disposable worker and supplied development embeddings, withheld a native read result after recording proof, dropped a scheduling acknowledgement and gracefully replaced the worker process. These are local recovery checks. They do not qualify production identity, provisioning or deployable pins. Separate local identity and undeclared projection target messages also appeared on passing runs.

**Local replay.** The local `story-34.3-catalog.zip` contains the Platform probe scripts, selected logs, test summaries and checksums. From Memories, `run-with-temp bash "$g/replay.sh" baseline` and `run-with-temp bash "$g/replay.sh" candidate` pair the post-recovery fault with each reader on the December 18 revision. Use `run-with-temp bash "$g/replay.sh" first` to target the first tenant command with the candidate. Use `run-with-temp bash "$g/replay.sh" current` for the newer revision. The scripts use the existing `platform-config/fourth.py` setup and fault hooks from `tools/verify-native-ingestion-resume.sh`. Each verifies the Redis container’s run label and resumes it on cleanup.

**Checks.** In disposable standalone EventStore copies, `run-with-temp bash "$g/event-tests.sh" red` failed five expected cases on the original reader. The same command with `final` passed 60/60 focused cases. The first routing run observed only one request in the missing-ETag test. An unchanged repeat passed all 1,769 regular cases at `5e2e47f3b`. Using the existing in-process HTTP transport to remove the loopback timing dependency, `run-with-temp bash "$g/suite.sh" deterministic` passed all 1,769 non-explicit routing cases, including all 11 new cases. `run-with-temp bash "$g/explicit.sh"` passed the one explicit digest benchmark separately. No failures or skips in the final runs. See `rerun-tests.log`, `deterministic-tests.log` and `explicit.log`. A concurrent repository operation held the test-only rewrite separately during its checks. The evidence archive includes that exact difference as `test-transport.patch`.

Both ticket lookups again resolved only 34.3 (C4). Status stays `in-review` (C3). `python3 "$g/audit.py"` repeated the preceding C1 commands at `3108d323` and reconciled 128 listed paths plus seven exclusions with no renames. All four checkpoint labels remain (C6). C2 still requires the December 17 intermediate recovery development manifest from the Memories story owner. No new formal review, closure or successor work.

### Approved handoff from review

Story 34.3 owns authenticated recovery. The approved backlog split assigns authorized deletion and replacement ingestion to [34.62](story-correct-case-ownership-for-revisioned-source-artifacts.md) and destination graph reconstruction, old-scope cleanup and conditional binding to [34.63](tickets.toml#L133). The Administrator starts [34.4](tickets.toml#L147) only after 34.3, 34.62 and 34.63 pass their gates. Its coordinator consumes the confirmed tenant, case, unit, EventStore sequence, generation and epoch of the original or replacement acceptance. No successor implementation started.

## Code Review

**Remediation record — 2026-12-18.** The user confirmed all four reviews were complete. This pass used those findings and the approved checkpoint decisions. The group narratives and line numbers below describe the original review snapshots. Checkboxes reflect remediation, with current evidence in the checkpoint table, Change Log and readiness audit above. A checked patch for the hosted probe covers reproducibility and local verification only. The subsequent [named Platform recheck](#route-catalog-and-authenticated-recovery--2026-12-18) records the local candidate result.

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

- [x] [Review][Patch] Reject non-AD-23 canonical tenant IDs before EventStore acceptance on revisioned V1 ingestion [src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs]
- [x] [Review][Patch] Register `IngestionInput` and `revision` (`omitNull`) in `WireContractRegister.json` and `WireContractSnapshot.cs` under AD-12 [src/Hexalith.Memories.Contracts/V1/WireContractRegister.json]
- [x] [Review][Patch] Approve Story 34.3 as a checkpointed umbrella story, add per-gate checkpoint table, and synchronize `Slice Proof` and `tickets.toml` entry `id = 3` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:140-142]
- [x] [Review][Patch] Split Story 34.62 into focused Stories 34.62 and 34.63 with `after` edges to 34.9/34.46, payload-durability and partial-failure contracts, mandatory `Historical Context Classification`/`Slice Proof`, and Story 34.4 `risk = "high"` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md:1-66]
- [x] [Review][Patch] Add public `ResumeIngestPath` and `ResumeIngestUrlPath` builders in `MemoriesRoutes.cs` plus `MemoriesRoutesTests` cases [src/Hexalith.Memories.Contracts/V1/MemoriesRoutes.cs:59-62]

- [x] [Review][Patch] Resume endpoints are rate-limited twice and mis-partitioned before tenant authorization [src/Hexalith.Memories.Server/Hosting/InboundRateLimitPartitionFactory.cs:67-73]
- [x] [Review][Patch] Newly authored Story 34.62 omits mandatory `Historical Context Classification` and `Slice Proof` sections [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md:1-66]
- [x] [Review][Patch] Hosted native-readback proof lives only in git-ignored scratch scripts while declared Platform topology remains blocked [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:330-341]
- [x] [Review][Patch] Missing `correct-course` Change Log row for the approved 2026-12-17 replan (`96448e7f`/`a69fe36b`) and `2b102fa5` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:287-288]
- [x] [Review][Patch] Resumed `dev-story` Change Log row (Row 4) backfills post-review evidence (`resume-final`), post-review File List (`107/107`), and unexecuted `IntegrationTests` discovery [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:288]
- [x] [Review][Patch] `ProjectionRevision.IsInitialPair` returns `true` for invalid revisions with `SourceVersion <= 0` [src/Hexalith.Memories.Contracts/V1/ProjectionRevision.cs:24-25]
- [x] [Review][Patch] `KeyFamilyRegistry.Register` and `ProjectionDocumentKey.Build` validate unprefixed token length against `RedisProjectionMaxBytes` (`153`) [src/Hexalith.Memories.EventStore/Keys/ProjectionDocumentKey.cs:44]
- [x] [Review][Patch] `CommittedTenantAdmissionReader.IsValidRegistration` accepts half-populated or non-positive projection pair values [src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs:119-140]
- [x] [Review][Patch] Stale route count (`59` vs `61`), stale review date (`2026-12-07`), and incomplete resume error/ACL documentation [docs/operations/route-surface.md:1-48]
- [x] [Review][Patch] Stale scheduler names, missing `ProjectionRevision` serializer checklist entry, inverted phrasing, and missing guard test classes [docs/dev/ingestion-workflow-determinism.md:25-228]
- [x] [Review][Patch] Client-supplied `IngestionInput.Revision` rejection is unverified at the HTTP and scheduler boundaries [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:472-489]
- [x] [Review][Patch] `ProjectionRevision.IsValid` rejection of zero and negative tuple components is untested [tests/Hexalith.Memories.Contracts.Tests/V1/IngestionInputSerializationTests.cs:15]
- [x] [Review][Patch] `CloudEventKeyBuilder` refusal of newly registered projection key families is untested [tests/Hexalith.Memories.EventStore.Tests/Keys/CloudEventKeyBuilderTests.cs:91-95]
- [x] [Review][Patch] `KeyFamilyRegistry` projection destination schema validation is untested [tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs:17-40]
- [x] [Review][Patch] `ProjectionDocumentKey.Build` rejection of non-projection registered families is untested [tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs:30-36]
- [x] [Review][Patch] Resume `409 Conflict` endpoint tests do not verify `INGESTION_RESUME_REFUSED` wire code at runtime [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:207-261]
- [x] [Review][Patch] Baseline `create-story` Change Log row mislabels `Test method:` counts as `test cases` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:285]
- [x] [Review][Patch] Resumed `code-review` row omits exact `IntegrationTests` discovery/run command and Cross-Tenant Negative Evidence cites stale pre-patch log [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:289-302]
- [x] [Review][Patch] Blocked Platform record omits explicit `consequence`; carried wire-register disposition omits owner/consequence/reopen trigger [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:115-353]
- [x] [Review][Patch] Two `corrected` Epic AC Verification rows lack planning-artifact corrections in `tickets.toml` and cite floating `origin/main` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:146-156]
- [x] [Review][Patch] `IngestionInput.Revision` declared above `MaxContentBytes` and `ProjectionRevision` unsorted in `WireContractRegister.json` [src/Hexalith.Memories.Contracts/V1/IngestionInput.cs:11-16]
- [x] [Review][Patch] Plan tracking hygiene drift (unchecked completed tasks on lines 67 & 69, `review_loop_iteration: 1`, present-tense superseded disposition, unanchored Story 34.4 link) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:14-357]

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

- [x] [Review][Patch] Expand Story 34.3's checkpoint table to 4 explicit rows (4-adapter fencing, fenced compensation & sibling erasure, compatibility-writer refusal, and V1 resume / `TenantWorkQuotaActor` scheduling lease) and synchronize `Slice Proof` + `tickets.toml` entry `id = 3` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:140-142]
- [x] [Review][Patch] Fail closed explicitly in `RecordSourceInventoryOutputActivity.RunAsync` when `input.Revision is { IsInitialPair: false }` instead of silently returning `false` before `inventory.CompleteAsync` [src/Hexalith.Memories.Server/Activities/Ingestion/RecordSourceInventoryOutputActivity.cs:13-20]
- [x] [Review][Patch] Remove silent null `_tenantReader` fallback in `TenantConfigurationActor.GetProjectionPairAsync` (require reader in DI or emit error log on null) and document the uncached EventStore lock-serialization bound for Story 34.31 [src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs:39-85]
- [x] [Review][Patch] Clarify `docs/operations/route-surface.md:44` that the correction worker persists `failureReasonCode: "correction_projection_revision_required"` on correction status rather than returning an HTTP `ErrorResponse.Code` [docs/operations/route-surface.md:44]

- [x] [Review][Patch] Make `IndexGraphActivity` fail closed on tombstoned or cross-case fenced revision writes (distinguishing stale no-op from tombstone/case mismatch) and restore `LogInformation` + self-edge debug logging parity [src/Hexalith.Memories.Server/Activities/Indexing/IndexGraphActivity.cs:65-88]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Move `RedisProjectionFence.DeleteAllPairsAsync` out of `Task.WhenAll` in `DeleteMemoryUnitProjectionActivity.DeleteOneAsync` so `muKey` and `UnitInventory` are deleted only after semantic, source-artifact, and FalkorDB deletions succeed [src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs:89-95]
- [x] [Review][Patch] Thread `SourceUri` through `SemanticChunkIndexInput` and `NaturalLanguageIndexInput` into `SourcePublicationVisibility.WriteRevisionAsync` so parallel `IndexSemanticChunksActivity` and `IndexNaturalLanguageSemanticActivity` runs cannot race `IndexSyntacticActivity` and bypass `admissionClosed` / managed-source visibility [src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticChunksActivity.cs:135-136]
- [x] [Review][Patch] Guard `RedisDerivedStoreService.SaveSourceArtifactAsync` against overwriting an existing unversioned source artifact (`KEYS[4]`) belonging to a different case or tenant when no revision guard key (`KEYS[1]`) exists yet [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:136-158]
- [x] [Review][Patch] Reject `RedisDerivedStoreService.MigrateUnitAsync` with `CORRECTION_PROJECTION_REVISION_REQUIRED` when `syntacticKey` (or semantic hashes) carry `projectionSourceVersion`, preventing silent no-op regeneration and split-brain case ownership [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:611-638]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Refuse compatibility re-merge in `GraphNodeMerger.ReMergeFromSyntacticAsync` when `syntacticKey` carries `projectionSourceVersion` (preventing downgrade to an unversioned graph node) and verify `BuildMergeEdge` mutation statistics [src/Hexalith.Memories.Server/Consistency/GraphNodeMerger.cs:79-139]
- [x] [Review][Patch] Inspect FalkorDB `ResultSet.Statistics` for `BuildRestoreMemoryUnitNode`, `BuildMergeEdge`, and `BuildRestoreEdge` in `RestoreDataPlaneActivity` so version-fenced graph restores throw instead of silently reporting restored [src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs:327-353]
- [x] [Review][Patch] Pre-check the syntactic revision fence before calling `SourceInventoryStore.InvalidateForRestoreAsync` in `RestoreDataPlaneActivity` so coverage invalidation happens before writing the syntactic hash without mutating inventory on a fenced unit [src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs:310-320]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Include `MemoryUnitProjectionFence {caseId:$caseId}` nodes in `BuildListCaseProjectionIdsForDeletion` so `CaseService.DeleteCaseAsync` erases and tombstones compensated units that have no `CONTAINS` edges [src/Hexalith.Memories.Server/Cases/CaseService.cs:751-758]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Validate `TenantId` and `MemoryUnitId` on `CleanupSemanticActivity`'s revisioned initial-pair branch before constructing Redis keys and executing Lua compensation [src/Hexalith.Memories.Server/Activities/Indexing/CleanupSemanticActivity.cs:50-59]
- [x] [Review][Patch] Reconcile the 5 unaccounted cumulative diff paths since `d7cf9a77` (add `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs` and `tests/Hexalith.Memories.Cli.Tests/Cli/ErrorCatalogTests.cs` to `File List`; add `.github/hexalith-ci.json`, `.github/workflows/ci.yml`, and `.github/workflows/release.yml` under `File List Exclusions` with `owner: Hexalith.CiCd` for `370dd38f`; update `references/Hexalith.Builds` exclusion reason and repair stale `107/107`, `four named gitlinks`, and `untracked scheduling-lease source` text) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:164-289]
- [x] [Review][Patch] Run comparable Debug xUnit v3 `-list full -noLogo` discovery for affected `Hexalith.Memories.Cli.Tests` and refresh stale pre-`370dd38f` / pre-`382b8dd1` discovery receipts before finalizing the ledger [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:283-291]
- [x] [Review][Patch] Guard `_readinessVerifier.EnsureReadyAsync` in `IndexSyntacticActivity` with `if (input.Revision is null or { IsInitialPair: true })` to match all semantic indexing activities [src/Hexalith.Memories.Server/Activities/Indexing/IndexSyntacticActivity.cs:60-62]
- [x] [Review][Patch] Reject non-empty `AnnotationMemoryUnitIds` on `DeleteMemoryUnitProjectionActivity`'s revision-compensation branch, purge queued NL retry state if applicable, and apply a FalkorDB operation timeout [src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs:37-49]
- [x] [Review][Patch] Distinguish foreign-case ownership from non-hash residual `UnitInventory` keys in `CaseService.DeleteMemoryUnitAsync` (so residual non-hash keys do not block FalkorDB ownership fallback) and propagate `cancellationToken` / graph timeout on new Redis and FalkorDB calls [src/Hexalith.Memories.Server/Cases/CaseService.cs:687-701]
- [x] [Review][Patch] Avoid registering uncreated fence keys (`guard`, `guard:documents`, `UnitInventory`) in `TenantIngestionOwnership` on unversioned `RedisDerivedStoreService.SaveSourceArtifactAsync` writes (use `__unused-` / read-only key) and throw `DerivedStoreStateException` on invalid revision [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:128-149]
- [x] [Review][Patch] Distinguish version-fenced graph nodes from missing corrected case nodes in `RedisDerivedStoreService.MigrateGraphAsync` instead of reporting `CORRECTION_GRAPH_CASE_MISSING` for both [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:670-681]
- [x] [Review][Patch] Fix compensation activity consistency: log the actual pair-scoped key in `CleanupSyntacticActivity`, emit the compensation `LogWarning` on `CleanupSemanticActivity`'s revisioned branch, and reject whitespace `CaseId` + add a FalkorDB timeout in `CleanupGraphActivity` [src/Hexalith.Memories.Server/Activities/Indexing/CleanupGraphActivity.cs:46-51]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Validate `workflowId` and `owner` with `ArgumentException.ThrowIfNullOrWhiteSpace` in `TenantWorkQuotaActor.TryClaimIngestionScheduleAsync` / `ReleaseIngestionScheduleAsync`, treat same-owner active-lease retry as idempotent (`true`), and distinguish active-lease contention from `TenantPending` exhaustion in diagnostics [src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs:39-75]
- [x] [Review][Patch] Update `Historical Context Classification` and `Slice Proof` to classify Story 34.28 (`current-narrow-pattern`), Historical Stories 1.5/1.6 (`anti-template`), and touched compatibility-writer stories (`historical-reference-only`) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:131-143]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Add real-actor unit tests in `WorkAdmissionQuotaTests.cs` covering `TenantWorkQuotaActor.TryClaimIngestionScheduleAsync` / `ReleaseIngestionScheduleAsync` (duplicate claim refusal, same-owner idempotency, 30s expiry eviction, `TenantPending` cap, owner-checked release, state persistence) [src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs:39-85]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Add unit and live Redis/FalkorDB integration tests exercising revision-scoped compensation (exact rollback, stale-revision no-op, blank-`CaseId` refusal) in `CleanupSyntacticActivity`, `CleanupSemanticActivity`, and `CleanupGraphActivity` [src/Hexalith.Memories.Server/Activities/Indexing/CleanupSyntacticActivity.cs:44-52]
- [x] [Review][Patch] Add unit tests in `RedisDerivedStoreServiceTests.cs` exercising `ApplyCorrectionAsync` on a revisioned `DurableDerivedStoreSourceArtifact` (`CORRECTION_PROJECTION_REVISION_REQUIRED`, zero `regenerateAsync` calls, no intake-fence mutation) and `BuildMoveUnversionedMemoryUnitCase` [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:612-616]
- [x] [Review][Patch] (Remediation Checklist Cat. 3) Add unit tests in `CaseServiceTests.cs` exercising `DeleteMemoryUnitAsync` fallback ownership branches when initial syntactic hash is absent (`HasOwnedCaseAsync == true`, foreign-case refusal, non-hash inventory fallback, and FalkorDB single-owner/mismatch/multi-owner) [src/Hexalith.Memories.Server/Cases/CaseService.cs:687-701]
- [x] [Review][Patch] Assert direct `:CaseProjection` node absence (`MATCH (c:CaseProjection {id:$caseId}) RETURN count(c) == 0`) after `DeleteCaseProjectionActivity.RunAsync` in `SiblingOnlyUnitCanBeResolvedForErasureWithoutChangingExport` [src/Hexalith.Memories.Server/Activities/Cases/DeleteCaseProjectionActivity.cs:42-43]
- [x] [Review][Patch] Add test verifying `PromoteDerivedStoreSourceArtifactActivity` forwards non-null `Revision` (and resulting `ProjectionKey`) to `SaveSourceArtifactAsync` [src/Hexalith.Memories.Server/DerivedStores/PromoteDerivedStoreSourceArtifactActivity.cs:59]
- [x] [Review][Patch] Add test verifying `QueueNaturalLanguageEmbeddingRetryActivity` forwards non-null `Revision` onto `FailedNaturalLanguageEmbeddingRecord` [src/Hexalith.Memories.Server/Activities/Ingestion/QueueNaturalLanguageEmbeddingRetryActivity.cs:83]
- [x] [Review][Patch] Add test verifying `RedisDerivedStoreService.SaveSourceArtifactAsync` throws `DerivedStoreStateException("SOURCE_ARTIFACT_SCOPE_INVALID")` on cross-case Lua refusal (`-2`) [src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs:155-158]
- [x] [Review][Patch] Add live Redis Stack integration coverage for fenced-document refusal in `RestoreDataPlaneActivity`, `RestoreReindexUnitActivity`, and `RepairUnitActivity`, plus a `DataContractSerializer` round-trip test for `TenantProjectionPair` [src/Hexalith.Memories.Server/Actors/TenantProjectionPair.cs:1-15]

#### Rejected

- Group 2 diff lacks tests, V1 admission/resume, provisioning, and workflow orchestration (`false`) — artifact of user-requested Chunk Group 2 partitioning; those surfaces are covered in Groups 1, 3, and 4.
- Initial-pair `(1, 1)` storage keys use legacy addresses/labels rather than uniform pair-encoded keys (`false`) — explicitly approved in frozen plan `<frozen-after-approval>` (`Always: Preserve retrieval and maintenance for the first pair`).
- Optional `Revision == null` compatibility path accepted at adapter boundaries (`false`) — explicitly approved in frozen plan `<frozen-after-approval>` and `Tasks & Acceptance` line 67 for legacy/compatibility writers.
- `RedisDerivedStoreService.FinalizeBindingAsync` accepts revisioned source artifacts (`false`) — intentional per Story 34.3 / Story 34.62 design: bindings remain finalizable for revisioned units while legacy direct-write case correction refuses with `CORRECTION_PROJECTION_REVISION_REQUIRED`.
- `RedisProjectionFence.HasOwnedCaseAsync` matches compensated guard hashes during `CaseService.DeleteMemoryUnitAsync` (`false`) — intended so deletion of an accepted-but-compensated unit reaches and cleans up its retained guard hashes and `MemoryUnitProjectionFence` nodes.
- Unversioned `CleanupSyntacticActivity` omits `SourceArtifact` and `CleanupGraphActivity` / `DeleteMemoryUnitProjectionActivity` always return `true` (`low`) — preserves pre-34.3 behavior with no caller depending on `false`; changing it adds complexity without concrete caller harm.

### 2026-12-18 — Chunk Group 3 (Server Endpoints through Workflows, 31/109 in-scope files)

**Code review complete for Group 3.** 1 `decision-needed`, 29 `patch`, 0 `defer`, 10 raw reports rejected for seven reasons. Eight existing findings carry forward without duplicate actions. All six lenses returned findings.

Reviewed the remaining 31 Server implementation files in `d7cf9a77..5d20a3da` (1,649 additions and 156 deletions). Groups 1–3 cover 81/109 paths. The review used the blind, edge-case, verification-gap, intent-alignment, historical-slice and story-phase-ledger lenses. All prior decisions stand.

#### Decision-Needed (Resolved — 2026-12-18)

- [x] [Review][Decision] **High — Option 1 approved.** Require one unambiguous authenticated JWT subject before accepting resumable V1 work. Reject recovery without matching proof of that identity. The alternative of persisting provenance for fallback claims was declined.
- **Caller compatibility.** The two V1 submission handlers share the only production consumer of the former fallback resolver. The JWT bearer configuration preserves raw claims (`MapInboundClaims = false`). The existing Server bearer fixture supplies `sub`. The file and URL paths, including ordinary tokenless and same-token calls, pass with that claim. The fallback-only tests described a real behavior change. Principals with only a username, client ID or mapped name identifier now receive `403` before acceptance. A conflicting identifier, a second subject or multiple authenticated identities also fail. No assumption is made about externally issued tokens.
- **Persisted identity.** Both operations use `v1-sub-` and a digest over length-prefixed validated issuer and exact subject. Neither `ingestedBy` nor an older untyped actor string proves the initiating principal. See `IngestionAcceptanceIdentityTests.ResumableActorRequiresOneAuthenticatedSubjectAndBindsItsIssuer`, `V1IngestionEventStoreAcceptanceTests` and `docs/operations/route-surface.md`.

#### Patch

##### Admission and resume

- [x] [Review][Patch] **High** — Bind original file and URL submissions to the authorized tenant too. The filter can select query scope before body scope, while the equality check applies only to resume. Prove a mismatch reaches no tenant read, acceptance or dispatch. [src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs:120-125,356-361,800-810]
- [x] [Review][Patch] **High** — Validate the case with `CaseAndMemoryUnitIdentifierValidator` before V1 acceptance. A nonempty bounded value can still fail `KeyComponent` at projection time. Exercise both ingress routes with zero committed commands on rejection. [src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs:105-115]
- [x] [Review][Patch] **High** — Check committed deletion independently of actor matching. A same-token retry without a scheduled winner takes the actorless path, ignores a unit deletion and skips case proof. Prove zero new dispatch for either deletion while Redis lags. [src/Hexalith.Memories.Server/EventStoreIntegration/CommittedMemoryUnitProjectionReader.cs:36-38,61-68,155-156]
- [x] [Review][Patch] **High** — Validate the native case creation event before admitting resume. Counting one matching type name accepts an unreadable or foreign payload. Check the creation position, format, supported version, tenant and case against the stream identity. [src/Hexalith.Memories.Server/EventStoreIntegration/CommittedMemoryUnitProjectionReader.cs:78-88]
- [x] [Review][Patch] **High** — Require explicit stored tenant and recognized active status for the resume case check. The general case reader substitutes the requested tenant and defaults unknown or missing status to `Active`. Refuse incomplete records without dispatch. [src/Hexalith.Memories.Server/Cases/CaseService.cs:971-993] [src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs:839-842]
- [x] [Review][Patch] **High** — Preserve the pending 503, both committed IDs and `Retry-After` if quota release throws after readback fails. A tokenless caller otherwise loses its only recovery locators. Record and reconcile failed release separately. [src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs:257-265]
- [x] [Review][Patch] **High** — Make quota release conditional on exclusive ownership of an undispatched reservation. Concurrent same-token calls can both miss `FindAsync`, obtain the same fence and claim creation. A failed proof can then release the winner’s running work. Test that interleaving against the actor. [src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs:157-168,257-263]
- [x] [Review][Patch] **High** — Keep quota refusal recoverable. A revisioned attempt enters `Scheduling` and in-flight tracking before `ReserveWorkAsync`. Refusal leaves a nonexistent workflow as the latest failed-retry predecessor. Reserve after local preparation but before this transition, or settle only the owned, provably undispatched attempt. Exercise retry and source closure against real inventory. [src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs:295-365]
- [x] [Review][Patch] **High** — Preserve handoff ambiguity if post-dispatch inspection itself throws. Missing workflow input or a failed inventory read can bypass the exception marker and release the scheduling lease. Verify no early release or duplicate start until the outcome is known. [src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs:118-135,389-407]
- [x] [Review][Patch] **Medium** — Use the same convergence rules on initial lookup and post-failure inspection. Matching identity alone can mark failed, terminated, suspended or unproved completed instances `Scheduled`. Cover each state without starting another execution. [src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs:242-249,299-310]
- [x] [Review][Patch] **Medium** — Validate both resume locators before any fallible dependency read. The transient handler currently reflects any nonempty route values into recovery headers before the later format checks. Exercise invalid locators during an outage. [src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs:791-797,830-837]
- [x] [Review][Patch] **Medium** — Map stale refresh, identity and predecessor conflicts from `PrepareAsync` to a permanent refusal. A change after the initial validation currently returns a transient scheduling 503. Reproduce the race and assert no new dispatch. [src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs:472-485]
- [x] [Review][Patch] **Medium** — Prove recovery across replica replacement after an ambiguous dispatch or lost acknowledgement. Keep the durable actor and Dapr state, retry on a new host and verify one acceptance and one workflow start for file and URL. [src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs:105-137]

##### Projection writes, publication and cleanup

- [x] [Review][Patch] **High** — Compare against the surviving document when the companion guard is missing or behind. Version 8 was a no-op with the guard present but replaced version 9 after only the guard disappeared. Reject inconsistent state without mutation across the Redis-backed families. [src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.Revision.cs:27-32,54-65] [src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs:21-32]
- [x] [Review][Patch] **High** — Check key types before the first destructive Redis operation, including the source-artifact path. A wrong-type unit inventory caused `WRONGTYPE` after the version 7 document was written, leaving no guard. Verify prior data and ownership stay intact on refusal. [src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.Revision.cs:42-79]
- [x] [Review][Patch] **High** — Validate each inventory member against its exact owner and key family before replacement, compensation or unit erasure. An obsolete entry in the document set caused replacement to delete a foreign hash. Exercise stale membership and require no collateral deletion. [src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.Revision.cs:35-50] [src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs:58-68,104-113]
- [x] [Review][Patch] **High** — Validate all required ordinary publication members before changing any visibility. The script reported success for a mixed set while exposing version 9 and leaving version 8 hidden. Test missing and mismatched members with no partial changes. [src/Hexalith.Memories.Server/Ingestion/RefreshPublicationStore.cs:271-281]
- [x] [Review][Patch] **High** — Propagate initial-pair publication and completion refusal. The workflow discards `false` and the inventory CAS treats a missing or changed syntactic version as success. Check the tombstone in the CAS and distinguish lost ownership from durable output before returning `Indexed`. Cover pointer loss, version change and deletion between calls. [src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs:759-782] [src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs:698-708]
- [x] [Review][Patch] **High** — Fence refresh provenance before publication. `PublishRefreshActivity` omits `input.Input.Revision`, so stale work can retain aliases and mark a producer `Completed` before publication refuses it. Pass and enforce the tuple while preserving valid superseded-candidate accounting. [src/Hexalith.Memories.Server/Activities/Ingestion/PublishRefreshActivity.cs:13-15] [src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs:406-427]
- [x] [Review][Patch] **High** — Accept and validate the optional revision in `HasQualifiedShape`. A serialized `(2,1,1)` record round-trips but fails qualification, blocking selection and purge. Cover legacy and current records through enqueue, retry and deletion while retaining strict rejection of malformed properties. [src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs:338-351,662,708] [src/Hexalith.Memories.Server/Workflows/Contracts/FailedNaturalLanguageEmbeddingRecord.cs:39-42]
- [x] [Review][Patch] **High** — Require the queued natural-language retry to match the live syntactic case, pair and version atomically. The exact payload plus key existence allowed a version 8 vector against syntactic version 9 with no vector guard. Exercise this with a qualified retry record. [src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.Revision.cs:18,137-138]
- [x] [Review][Patch] **High** — Require the expected current owner and consistent containment before moving an unversioned unit. A delayed A-to-C correction on B set `caseId` to C and retained both B and C edges. Test stale refusal and idempotent replay. [src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.Projection.cs:155-163]
- [x] [Review][Patch] **High** — Keep case ownership consistent when resolving a revision-created stub through a compatibility merge. The stub had no version of its own. Resolution in B kept a revision-owned causal edge to A. Refuse the mismatch and verify same-case resolution still works. [src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs:111]
- [x] [Review][Patch] **High** — Remove failed unversioned content and its containment during compensation while retaining the minimal stub needed by protected edges. FalkorDB kept the failed payload and B containment when a revision-owned relationship was present. Check both cleanup and relationship survival. [src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs:327-336]
- [x] [Review][Patch] **Medium** — Keep curated upserts and removals from exhausting the 65,536-key tenant inventory. The wrapper registers read-only and uncreated keys, and removal leaves stale membership. Test repeated create/remove cycles while preserving shared keys. [src/Hexalith.Memories.Server/EventStoreIntegration/RedisSearchIndexMaintenanceAdapter.cs:116-138]
- [x] [Review][Patch] **Medium** — Verify ordering inside an already populated noninitial pair on all four adapters. Write a newer revision then an older one to that same sibling and assert both the sibling and initial pair remain unchanged. Check the shared contract in Group 4. [src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs:35-38]
- [x] [Review][Patch] **Low** — Emit `LogEntryUpserted` only when `WriteAsync` returns true. A compatibility write refused by a revision fence currently logs success. [src/Hexalith.Memories.Server/EventStoreIntegration/RedisSearchIndexMaintenanceAdapter.cs:116-119]

##### Review evidence

- [x] [Review][Patch] **Medium** — Account for the initial Builds exclusion in the `create-story` reconciliation evidence. `d7cf9a77..4e79d3e6` includes the plan and `references/Hexalith.Builds`. Tie `1/1` to the declared Hexalith.CiCd pin restoration and owner. [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:285]
- [x] [Review][Patch] **Medium** — Record the strengthened deleted-case check in the historical review evidence. The Server method gained `AndCases` with 2,898 methods on both sides. The focused run changed from 171 to 172 cases. Preserve the method delta of `+0`. [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:289]

#### Project guards and verification

- **C3 and C4 passed for this review.** `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" find "_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets" 3` resolved ticket 3 to `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md` with prerequisites 34.1 and 34.7. Actual and evaluated status remain `in-review`. The final review row remains open.
- **C1 at review time.** Ran `git diff --name-status --no-renames -z d7cf9a77 HEAD --`, `git diff --name-status --no-renames -z d7cf9a77 --`, `git diff --name-status -M d7cf9a77..HEAD` and `git ls-files --others --exclude-standard -z`. Both snapshots show 116 tracked paths (14 added, 102 modified), zero renames and zero additional untracked paths. All 31 Group 3 paths are listed. The 107 listed paths and four declared exclusions leave the same five paths from Group 2. Two CLI continuity paths belong to Group 4 and three configuration paths belong to Hexalith.CiCd. Include the later Builds movement in `b6e6c7c3` in the existing reconciliation.
- **C2 at review time.** Independent Debug xUnit v3 discovery at `d7cf9a77` and `5d20a3da` used `dotnet build "tests/$project/$project.csproj" --configuration Debug -m:1 --artifacts-path "$scratch/artifacts"` and `DiffEngine_Disabled=true dotnet exec "$scratch/artifacts/bin/$project/debug/$project.dll" -list full -noLogo`. Counted `^    Test method:` per assembly. Contracts.Tests 374 → 375, EventStore.Tests 217 → 218, DomainService.Tests 11 → 11, Server.Tests 2,886 → 2,898, DerivedStores.Tests 12 → 12, IntegrationTests 580 → 583, Cli.Tests 380 → 380. These two snapshots cannot substitute for missing phase receipts. For Group 1’s phase repair, `2b102fa5` is a separate issuance guard repair before the replan (96 in scope there, 99 at `a69fe36b`).
- **C6 and historical scope at review time.** No prior checkpoint-state table was found in the plan history. The four approved Group 2 checkpoints still need their evidence. Treat issuer validation and committed tenant readback as narrow current-source patterns under the existing classification action. No additional independent slice identified.
- **Epic AC verification at review time.** Rechecked all seven rows against the baseline and `origin/main` at `5d20a3da`, including AD-3, AD-14 and the 34.31 ticket. The binding comparison remains. Tuple matches rose from 0 to 36, the five compatibility call sites now have guards, and native reads extend from tenant to unit and case. The receipt still lacks the sequence and the coordinator remains with 34.4. The two dated planning corrections and moving reference remain under Group 1.
- **Runtime categories 1 and 2.** All 29 named ingestion activities resolve in `MemoriesWorkflowRegistration`. Focused dispatch, replay, claim-check, route, issuance, serialization and architecture guards passed. No child workflow start was added.
- **Category 3 at review time.** The admission, retry, publication and cleanup actions above are the adversarial checklist. Passing negative evidence includes `TokenlessResumeUsesTheCommittedIdsWithoutAnotherAcceptance`, `ResumeMatchesTheCommittedPrincipalAndRefusesDeletedUnitsAndCases` and `RevisionOrderAndPairIsolationAreEnforcedByTheAdapter`. The latter exercises tenant isolation across real adapters. These do not cover the original-route scope mismatch. Group 2 already tracks compensated case discovery and restore ordering.
- **Categories 4 and 5.** Marker and namespace suites passed. Direct Redis probes refused migration for a guarded or revisioned legacy hash, migrated the control, and preserved markers and inventories on recovery, phase change and tombstone refusal. No rollback or staging cleanup change. Category 5 follows C1. `tools/check-story-slice-scope.py`, `tools/check-tenant-isolation-evidence.py` and `tools/tenant-isolation-surfaces.txt` are absent. The policy checks used the actual diff, project guidance and executed evidence.
- **Focused execution.** Local commands and logs are under `g=TestResults/story-34.3/g3-5d20a3da` (ignored). Isolated runs of `run-with-temp bash "$g/base.sh"`, `run-with-temp bash "$g/run-guards.sh"` and `run-with-temp bash "$g/extra.sh"` used the respective catalog pins. At HEAD, Server passed 294/294 and 235/235, Contracts passed 75/75 and integration passed 30/30 and 157/158. The extra integration run exited 1. The Redis, FalkorDB and compiled record probes are reproducible with `run-with-temp python3 "$g/backend-probes.py"`, `run-with-temp python3 "$g/marker-probes.py"` and `run-with-temp bash "$g/shape.sh"`.
- **Existing Group 2 restore finding, line 441.** `run-with-temp bash "$g/restore.sh"` reproduced the failure alone at HEAD (exit 1). The same method passed at baseline. `DiffEngine_Disabled=true dotnet exec "$scratch/artifacts/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -method Hexalith.Memories.IntegrationTests.Ingestion.SourceInventoryIntegrationTests.ActualRestoreActivityHonorsSourceInventoryBeforeAnyRestoredOutputWrite -parallel none -noLogo` expected `source-inventory-admission-closed` and observed `source-publication-write-fenced-or-full`. The write guard now runs before inventory invalidation.
- **Hosted evidence.** `MEMORIES_RESUME_PROBE_BODY="$PWD/TestResults/story-34.3/resume-native-probe-body.cs" run-with-temp bash "$g/native.sh"` passed one additional scratch case. File and URL each produced one acceptance, zero starts during the native read outage and one start after concurrent recovery. Case enrollment still relies on the disposable fixture identified in Group 1. Replica replacement and the separate Platform topology remain unverified.

Group 4 retains the 26 other test files and the two approved CLI continuity paths. Resolve accumulated findings and verify completion after that review. The handoff to 34.62 and then 34.4 remains gated by the approved prerequisites.

#### Rejected

- Noninitial ordinary publication and epoch rescheduling are required here (`false`) — The frozen scope covers disjoint adapter writes. Story 34.31 owns activation, and Group 2 already requires explicit refusal of unsupported output.
- Compensating a superseded refresh necessarily loses all output evidence (`false`) — `PublishRefreshActivity` records provenance first. The separate defect is that it omits the revision.
- Pre-feature chunk inventories require a migration (`false`) — The approved reset and re-ingestion cover old documents.
- The live retry selector must activate sibling-only documents (`false`) — Active-pair selection belongs to 34.31. Exact revision checks on writes remain in scope.
- All compatibility producers must now supply revisions (`false`) — The approved compatibility path permits absent tuples under write fences.
- The partition proves provisioning, derived stores or tests are absent (`false`) — Those paths belong to other groups.
- Prior action counts prove missing patches (`false`) — Earlier summaries count original patch findings separately from decisions converted to patches.

### 2026-12-18 — Chunk Group 4 (tests and CLI compatibility, 28/109 files)

**Code review complete.** 0 new `decision-needed`, 16 new `patch`, 0 `defer`, 1 rejected. Ten findings already have actions in earlier groups. All six reviewers reported.

Reviewed `git diff d7cf9a77 -- tests/ src/Hexalith.Memories.Cli/` at `5d20a3da` (1,233 additions, 103 deletions). The 26 test files and two CLI compatibility files complete the four groups of 19, 31, 31 and 28 paths. All 109 story paths have been reviewed. The CLI change maps an existing refusal to guidance and exit code 1. It adds no command.

#### Patch

##### Admission and recovery

- [x] [Review][Patch] **High** — Capture the mutation count inside each reader callback and assert it after the request. The coordinator catches assertion exceptions as pending recovery. All three cases passed with an impossible expected count of `-42`. [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:95]
- [x] [Review][Patch] **Medium** — Enroll `MemoriesDomain.Cases` for bound stream reads in the trusted resume fixture and exercise a real file and URL resume. The gateway currently allows only tenant and memory-unit reads. The earlier hosted probe patched its copy of this list. [tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs:581]
- [x] [Review][Patch] **Medium** — For both resume routes, assert the pending error code, both original IDs, `Retry-After` and actionable guidance during unavailable readback and concurrent dispatch. The existing Group 1 action covers the separate 409 refusal code. [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:201]
- [x] [Review][Patch] **Medium** — Try tenant A’s unit and operation IDs with a valid tenant B principal, body and case. Verify no read of A’s private state, no workflow start and no new acceptance. The existing query/body conflict stops earlier. [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:213]
- [x] [Review][Patch] **Medium** — Assert zero scheduling calls on rejected inputs across all scheduler methods and ownership generations. The current matcher misses legacy dispatch and non-null generations. Cover the equivalent assertion in `V1IngestionEventStoreAcceptanceTests`. [tests/Hexalith.Memories.Server.Tests/Endpoints/IngestionEndpointE2ETests.cs:223]
- [x] [Review][Patch] **Medium** — Exercise `ScheduleAcceptedAsync` with an invalid revision or caller-selected failed-retry lineage and assert rejection before any durable work. Keep the existing Group 1 caller-supplied revision checks. [tests/Hexalith.Memories.Server.Tests/Ingestion/DaprIngestionWorkflowSchedulerTests.cs:65]
- [x] [Review][Patch] **Medium** — Scope the test scheduling lease store by tenant actor ID. Show that tenants can claim the same workflow ID independently and that releasing one lease leaves the other intact. [tests/Hexalith.Memories.Server.Tests/Admission/WorkAdmissionActorSubstitute.cs:39]
- [x] [Review][Patch] **Medium** — Vary the native proof independently of the stream. Cover mismatched tenant, domain, aggregate and head, a raised retained floor and erasure. Require no revision or pair lookup on invalid unit proof. [tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedMemoryUnitProjectionReaderTests.cs:57]
- [x] [Review][Patch] **Medium** — Exercise two successive failed-workflow retries with a revisioned predecessor. Verify the exact tuple on both deserialized replacements. The source guard only checks the copy expression. [tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs:85]

##### Projection writes and cleanup

- [x] [Review][Patch] **High** — Assert that each Redis document key is absent after compensation and erasure. Reading three fields missed an embedding-only natural-language hash reinserted after deletion in the isolated probe. [tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs:452]
- [x] [Review][Patch] **High** — Check graph erasure by unit identity without requiring `sourceVersion` or a pair on the returned node. Verify that any stub retained during compensation has no content or obsolete ownership edges and that terminal erasure removes the unit. [tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs:408]
- [x] [Review][Patch] **Medium** — Exercise whole-vector, chunk and natural-language writes separately during migration recovery and after erasure. The first expected exception skips the remaining writers. Inspect each stored result after refusal. [tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs:177]
- [x] [Review][Patch] **Medium** — Check both sibling pairs immediately after exact compensation, stale retry and recovery on every adapter. They share the winner’s source version. Full erasure currently hides premature sibling deletion. [tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs:203]
- [x] [Review][Patch] **Medium** — Compare the natural-language vector bytes and dimensions to the expected input on each pair. The current description and revision checks permit stale embeddings. [tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs:404]
- [x] [Review][Patch] **Medium** — Assert the exact committed tuple on the workflow’s graph, natural-language, retry queue, source artifact and inventory inputs. The current fan-out assertions stop at syntactic and chunk inputs. [tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs:195]
- [x] [Review][Patch] **Medium** — Link the hosted acceptance receipt and scheduled revision to persisted output for the same unit. The endpoint substitute supplies a fixed pair and the adapter theory constructs its own inputs, so neither catches a mismatch between the stages. [tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreWebAppFactory.cs:206]

#### Evidence and open checks

- **Focused execution.** From the repository root with `g=TestResults/story-34.3/g4-5d20a3da`, `run-with-temp bash "$g/run.sh"` passed 507 Server, 75 Contracts, 72 EventStore, 64 CLI and 30 integration cases (748 total, zero skipped). These local scripts and logs are ignored. Passing negatives include `MissingMismatchedOrAmbiguousAcceptanceNeverResolvesAPair`, `TokenlessResumeUsesTheCommittedIdsWithoutAnotherAcceptance` and `RevisionOrderAndPairIsolationAreEnforcedByTheAdapter`. They exercise native stream identity checks, conflicting tenant scope at resume and persisted isolation in Redis and FalkorDB. The coherent foreign-tenant replay remains unproved.
- **Fault probes.** `run-with-temp bash "$g/probes.sh"` changed tests only in a disposable copy. The three endpoint cases passed despite three logged assertion failures. All four adapter cases passed after reinserting a Redis hash with only embedding bytes in the vector case. These probes demonstrate gaps in the assertions. They do not establish that production leaves such a hash.
- **Restore regression, existing Group 2 action at line 441.** `run-with-temp bash "$g/base.sh"` passed the baseline control. `run-with-temp bash "$g/restore.sh"` exited 1 at HEAD. `ActualRestoreActivityHonorsSourceInventoryBeforeAnyRestoredOutputWrite` expected `source-inventory-admission-closed` and received `source-publication-write-fenced-or-full` at `SourceInventoryIntegrationTests.cs:229`.
- **C1 at review time.** `git diff --name-status --no-renames -z d7cf9a77 HEAD --` and `git diff --name-status --no-renames -z d7cf9a77 --` returned the same 116 paths. `git diff --name-status -M d7cf9a77..HEAD` found no renames and `git ls-files --others --exclude-standard -z` found no untracked files. The 107 listed paths and four exclusions omit the two CLI paths and three CI-owned files. The lease is tracked. Retain the reconciliation action at line 444.
- **C2 at review time.** The baseline and current scripts above each ran `dotnet build "tests/$project/$project.csproj" --configuration Debug -m:1 --artifacts-path "$scratch/artifacts"` and `DiffEngine_Disabled=true dotnet exec "$scratch/artifacts/bin/$project/debug/$project.dll" -list full -noLogo`, counting `^    Test method:` per assembly. Contracts 374 → 375 (+1), EventStore 217 → 218 (+1), DomainService 11 → 11 (+0), Server 2,886 → 2,898 (+12), DerivedStores 12 → 12 (+0), Integration 580 → 583 (+3), CLI 380 → 380 (+0, one added theory case). These counts reproduce Group 3. The missing intermediate phase records, discovery attribution and CLI ledger coverage remain open at lines 386–387, 399–400, 445 and 524–525.
- **C3 and C4 passed for the active review.** `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" find 34.3` and the folder-specific lookup recorded in Group 3 resolve ticket 3 to `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md`. Actual and evaluated status is `in-review`. The principal decision was unresolved at that point. Group 3 records the subsequent Option 1 resolution.
- **C6 and scope at review time.** No prior review-state table appeared in `git log -p --` for this plan. Keep the four approved checkpoints and classification repairs at lines 429 and 453. Issuance and committed tenant readback are narrow current patterns. Story 9.2’s dual cleanup is historical context only. No further split identified.
- **Epic claims.** Repeated all seven verification rows against `d7cf9a77` and `origin/main` at `5d20a3da`, including AD-3, AD-14 and ticket 34.31. The binding comparison remains, tuple matches changed from 0 to 36, five existing write sites now have guards, and native reads extend to unit and case streams. The acceptance receipt still lacks the sequence and the coordinator remains with 34.4. The two planning corrections remain open.
- **Runtime checklist.** This group changes no production dispatch, registration, child workflow, rollback or migration behavior. Dispatch and migration guards passed. Category 3 remains open for real lease expiry and stale release, revisioned cleanup, artifact promotion and sibling ordering (lines 454–455, 459 and 519), plus the new checks above. Category 5 follows C1. The separate Platform run and replica replacement remain unverified. The user retained all 16 new findings as action items. The prospective `done` audit fails C1, C2 and C6. C4 still resolves the same ticket and plan. C3 permits no completion transition while these checks and required runtime evidence remain open.

#### Rejected

- Extending the derived-store test to require revisioned binding finalization (`false`) — The approved projection target is the source artifact. Binding finalization is a separate operation. Server implementation changes were reviewed in Groups 2 and 3.

### 2026-12-18 — Chunk B1 (Contracts, EventStore, CLI, docs & planning; 20/128 in-scope files)

**Code review complete.** 9 `decision-needed` (all 9 resolved; 8 → `patch`, 1 process-only `F5`), 39 original `patch` (**47 `patch` actions total**), 0 `defer`, 16 rejected. *(Intermediate chunk B1 of B1–B6 against `d7cf9a772db6fae8956868d772f46a4eed051cac` → working tree; all 6 lenses completed with 0 failed layers; 108 in-scope paths remain in B2–B6; final `code-review` Change Log row withheld and `status` kept `in-review`.)*

#### Decision-Needed (Resolved — 2026-12-18)

- [x] [Review][Decision] **F1 (high)** — Checkpoint 4 marked completed on unpinned external candidates with unchanged submodule pins — The uncommitted edit flips Checkpoint 4 from blocked to completed using standalone Hexalith.EventStore 5e2e47f3b (plus external test-transport.patch) and standalone Platform bc330998/13a2e41f while references/Hexalith.EventStore stays at 2a92ab87 (5e2e47f3b absent) and references/Hexalith.Platform stays at 78ac9f1a (13a2e41f absent). It drops the blocked owner/consequence/reopen trigger even though the prior RouteCatalogUnavailableException root cause is unproven (line 464), unpatched first-command baseline runs exited 1 (line 475), and line 486 states the runs do not qualify deployable pins (C6 fail-closed blocker). Options:
  - 1. Revert Checkpoint 4 to dated `blocked` with explicit owner, consequence, and reopen trigger until the required `Hexalith.EventStore` (`5e2e47f3b`) and `Hexalith.Platform` (`bc330998`/`13a2e41f`) changes are pinned in submodules and re-verified.
  - 2. Accept the unpinned local candidate runs as completing Checkpoint 4, add an explicit owner, and record a dated accepted-deviation / pin-follow-up entry (preserving the non-qualification caveat at line 486).
  Recommended: Option 1 — Matches C6 (`story-phase-ledger.md:171`) and AD-19/AD-20 — `references/Hexalith.EventStore` (`2a92ab87`) and `references/Hexalith.Platform` (`78ac9f1a`) do not contain the verified commits, so a fresh pinned checkout cannot reproduce the pass.
  - **Resolved (Option 1 → Patch, 2026-12-18):** Revert Checkpoint 4 to dated `blocked` (`2026-12-18`) with explicit owner, consequence, and reopen trigger until `Hexalith.EventStore` (`5e2e47f3b`) and `Hexalith.Platform` (`bc330998`/`13a2e41f`) changes are pinned and re-verified, keeping the link to the passing local candidate receipt.
- [x] [Review][Decision] **F2 (high)** — Story 34.3 aggregates >5 independently verifiable gates in a 4-row umbrella with un-checkpointed scope — Story 34.3 spans 128 in-scope files, 7 I/O matrix rows, and 7 multi-part tasks yet collapses them into 4 coarse checkpoint rows, violating story-scope-guard.md:54-56 and epics.md:785 (one row per gate when >5 gates). Two additional independently verifiable changes sit outside the 4 rows: the breaking single-JWT-sub V1 ingress restriction (403 on fallback-only principals, approved in Group 3 Option 1) and the standalone EventStore 5e2e47f3b fix recorded as a Story 34.3 dev-story row. (Any edit to <frozen-after-approval> is excluded unless explicitly renegotiated.) Options:
  - 1. Ratify Story 34.3 as an expanded checkpointed umbrella with one checkpoint row per independently verifiable gate (covering key families, tenant-registration pair, sequence capture, 4-adapter fencing, compensation, multi-pair erasure, compatibility refusal, wire/route surface, approved `sub`-only V1 ingress, scheduling lease, and V1 resume), and move the external `Hexalith.EventStore` fix out of Story 34.3's `dev-story` row.
  - 2. Split the extra independently demonstrable outcomes (`sub`-only V1 ingress restriction, `TenantWorkQuotaActor` lease/resume, and compatibility-writer refusal) into newly numbered stories.
  - 3. Keep the 4-row umbrella as explicitly waived by the Administrator (requires noting the exception to `epics.md:785` and `story-scope-guard.md:54-56`).
  Recommended: Option 1 — Preserves the already-implemented work in place while restoring per-gate visibility required by `story-scope-guard.md:54-56` and `epics.md:785`, without editing `<frozen-after-approval>`.
  - **Resolved (Option 1 → Patch, 2026-12-18):** Ratify Story 34.3 as an expanded checkpointed umbrella with one checkpoint row per independently verifiable gate (including the approved `sub`-only V1 ingress restriction) and move the external `Hexalith.EventStore` fix out of Story 34.3's `dev-story` row (leaving `<frozen-after-approval>` unchanged).
- [x] [Review][Decision] **F3 (high)** — Split-created Stories 34.62 and 34.63 reproduce >5-gate multi-slice scope at registration — Story 34.62 enumerates 11 requirement bullets and Story 34.63 bundles 8 independently verifiable obligations (with no standalone story file), neither carrying a checkpoint table or explicit umbrella approval. Under story-scope-guard.md:27-31,38-43,70, splits are bound at registration (including backlog) and must not reproduce the shape they were executed to cure. Options:
  - 1. Split Stories 34.62 (11 bullets) and 34.63 (8 obligations) into newly numbered `<= 5`-gate stories (e.g., separating durable payload retention and multi-entry progress/status from deletion/replacement acceptance; separating destination verification/graph rebuild, old-scope cleanup, and CAS binding commit).
  - 2. Explicitly approve Stories 34.62 and 34.63 as checkpointed umbrella stories and add one checkpoint row per gate (owner, evidence command/artifact, review state, completion state) to both (plus a standalone story file for 34.63).
  Recommended: Option 1 — Directly satisfies `story-scope-guard.md:38-40` ('a split must not reproduce the shape it was executed to cure') while both stories remain unstarted in `backlog`.
  - **Resolved (Option 2 → Patch, 2026-12-18):** Keep Stories 34.62 and 34.63 as 2 approved checkpointed umbrellas in `backlog` (`refine = true`); add one `pending` checkpoint row per gate (owner, evidence command/artifact, review state, completion state) to Story 34.62 and create a matching standalone story file for Story 34.63.
- [x] [Review][Decision] **F5 (high)** — Incomplete chunked review: 20 of 128 in-scope paths present in Chunk B1 — Chunk B1 covers 20/128 in-scope paths; 108 paths (66 Server, 40 tests, 2 tools) remain in Chunks B2-B6. Prior 4-group completion covered 109 paths at 5d20a3da before 5b7b9dfe (87 files, +19 cumulative paths). Fail-closed blocker: do not append the final code-review row or advance status to done until all sibling chunks complete. Options:
  - 1. Keep `status: in-review`, do not append the final `code-review` Change Log row or advance to `done`, record Chunk B1 findings here, and proceed sequentially through remaining Chunks B2–B6 (108 files).
  - 2. Re-group the remaining 108 files into different chunks (or switch to unchunked review), still keeping `status: in-review` and withholding the final `code-review` row until all 128 in-scope paths are covered.
  Recommended: Option 1 — Required by `story-phase-ledger.md:211-214` (fail-closed gate) and keeps every remaining chunk under 2,321 diff lines.
  - **Resolved (Option 1, 2026-12-18):** Keep `status: in-review`, withhold the final `code-review` Change Log row, and proceed sequentially through remaining Chunks B2–B6 (108 in-scope paths).
- [x] [Review][Decision] **F7 (high)** — Ambiguous external-repository scope in Change Log row 11 — Row 11 records two standalone ../eventstore paths (5e2e47f3b) in File List reconciliation without repo/commit baseline, owner, or exclusion entry, and introduces Hexalith.EventStore.Server.Tests as a '+2 cumulative' lane with no create-story baseline while references/Hexalith.EventStore remains pinned at 2a92ab87. Options:
  - 1. Treat standalone `Hexalith.EventStore` (`5e2e47f3b`) and `Hexalith.Platform` (`bc330998`/`13a2e41f`) changes as external dependency evidence outside Story 34.3's File List and test-count lanes — keep row 11 scoped to Memories (plan update + 7 Memories units `+0`) and cite the EventStore/Platform SHAs as referenced external dependencies.
  - 2. Retain them as Story 34.3-owned external lanes by adding explicit external-repo baseline/target SHAs, owner, and matching coverage across row 11 and the `3108d323` row.
  Recommended: Option 1 — Matches `AGENTS.md` repository-boundary rules and `story-phase-ledger.md:56-60` (do not absorb out-of-repo work without a `create-story` baseline into the story delta).
  - **Resolved (Option 1 → Patch, 2026-12-18):** Treat standalone `Hexalith.EventStore` (`5e2e47f3b`) and `Hexalith.Platform` (`bc330998`/`13a2e41f`) changes as referenced external dependency evidence outside Story 34.3's File List and test-count lanes; scope Change Log row 11 strictly to Memories.
- [x] [Review][Decision] **F10 (high)** — Change Log row 6 File List reconciliation remains an unresolved historical blocker — Missing Dec 17 dev-only path manifest (a69fe36b..d4b86f13 contains 26 combined dev+review files) and lacks an explicit disposition date distinct from the 2026-12-17 row date. Blocks done until recovered or given an approved, dated policy waiver. Options:
  - 1. Keep `status: in-review` and add an explicit disposition date to row 6's `blocked` File List record while the Memories story owner attempts to recover the Dec 17 dev-only path manifest.
  - 2. Record an explicitly approved, dated human policy waiver/acceptance for the lost intermediate Dec 17 dev-only manifest (noting that the combined post-review `107/107` and current `128/128` cumulative sets are verified).
  Recommended: Option 1 — Preserves fail-closed compliance with `story-phase-ledger.md:168` until you explicitly choose to waive the unrecoverable intermediate manifest.
  - **Resolved (Option 2 → Patch, 2026-12-18):** Record an explicit, dated (`2026-12-18`), owner-signed human policy waiver in Change Log row 6 and `Plan Change Log` for the confirmed-lost Dec 17 intermediate dev-only path manifest (relying on verified `107/107` post-review and `128/128` cumulative sets; keep F9's omitted-lane record transparent and `status: in-review`).
- [x] [Review][Decision] **F12 (high)** — Baseline d7cf9a77 and cited commits d4b86f13 / 5b74a952 are unreachable from any Git ref — Zero Git refs contain d7cf9a77, d4b86f13, or 5b74a952 and none is an ancestor of HEAD; fresh clones or post-GC repos fail C1 with unknown baseline. Reachable cd04c6af differs from d7cf9a77 solely by M references/Hexalith.Builds. Options:
  - 1. Keep original `baseline_revision` `d7cf9a772db6fae8956868d772f46a4eed051cac` in the ledger and record an approved equivalence/fallback note to reachable `cd04c6af` (verified to differ solely by excluded `M references/Hexalith.Builds`) for fresh clones or post-GC environments.
  - 2. Also create/push an archival Git ref or tag retaining `d7cf9a77`, `d4b86f13`, and `5b74a952` so the exact original commits stay reachable across clones.
  Recommended: Option 1 — Honors `story-phase-ledger.md:167` (never silently replace the original baseline) without mutating Git refs or remote state, while giving fresh clones a verified equivalent.
  - **Resolved (Option 1 → Patch, 2026-12-18):** Keep original `baseline_revision` `d7cf9a772db6fae8956868d772f46a4eed051cac` in the ledger and record an approved equivalence/fallback note to reachable `cd04c6af` (differing solely by excluded `M references/Hexalith.Builds`) for fresh clones / post-GC reproduction, plus note `370dd38f..382b8dd1` for the reachable post-rebase recovery range.
- [x] [Review][Decision] **F16 (medium)** — ProjectionRevision lacks required JSON members and IsInitialPair misroutes invalid (<=0, 1, 1) tuples — Missing JSON fields deserialize silently to 0 (requiredOnRead: false), and IsInitialPair returns false for SourceVersion <= 0, sending (0, 1, 1) into non-initial branches (and making RecordSourceInventoryOutputActivity throw 'source-inventory-non-initial-pair-unsupported' instead of an invalid-revision error). Options:
  - 1. Add `IsValid` guards in internal Server helpers/activities (`RecordSourceInventoryOutputActivity`, `IndexSchemaDefinitions`, `RedisProjectionFence`, `RedisDerivedStoreService`) so invalid `(<= 0, 1, 1)` throws `projection-revision-invalid` instead of entering non-initial branches; leave `ProjectionRevision`'s public positional record and `WireContractRegister.json` unchanged.
  - 2. Also add `required` members / `RespectRequiredConstructorParameters` (or update `ProjectionRevision` / `WireContractRegister.json` `requiredOnRead` to `true`) alongside the internal guards.
  Recommended: Option 1 — Fixes misleading error/branch routing without changing the public `Contracts.V1` wire/constructor surface or breaking existing callers.
  - **Resolved (Option 1 → Patch, 2026-12-18):** Add `IsValid` guards inside internal Server helpers/activities (`RecordSourceInventoryOutputActivity`, `IndexSchemaDefinitions`, `RedisProjectionFence`, `RedisDerivedStoreService`) so invalid `(<= 0, 1, 1)` throws `projection-revision-invalid` before branching on `IsInitialPair`; leave public `ProjectionRevision` and `WireContractRegister.json` unchanged.
- [x] [Review][Decision] **F18 (medium)** — MemoriesTenantAggregate allows retrying failed pre-34.3 provisioning with a null projection pair — Retrying a failed pairless pre-34.3 registration emits TenantLifecycleStatusUpdatedEvent back to Provisioning and allows activation without a pair, after which V1 ingests durably commit and stall in 503. Options:
  - 1. Reject failed-provisioning retry in `MemoriesTenantAggregate.Handle(RegisterTenantCommand)` (`MemoriesTenantAggregate.cs:74-80`) when `state.SchemaGeneration is not > 0 || state.EmbeddingConfigurationEpoch is not > 0` (return `NoOp()`), enforcing the pre-release reset instead of allowing pairless activation.
  - 2. Keep aggregate retry permissive for pre-34.3 failed tenants, rely operationally on the approved pre-release reset, and note that pairless retry remains blocked at V1 ingestion (`503`) in `route-surface.md`.
  Recommended: Option 1 — Fails closed in code before a pairless tenant can transition back to `Active` and strand newly accepted V1 ingestions in `503 INGESTION_SCHEDULING_PENDING_RECOVERY`.
  - **Resolved (Option 1 → Patch, 2026-12-18):** Reject pairless failed-provisioning retries in `MemoriesTenantAggregate.Handle(RegisterTenantCommand)` (return `NoOp()` when `SchemaGeneration` or `EmbeddingConfigurationEpoch` is not `> 0`), plus a focused unit test and brief note in `docs/operations/route-surface.md:48`.

#### Patch

- [ ] [Review][Patch] **F1 (high, from Decision Option 1)** — Revert Checkpoint 4 to dated `blocked` (`2026-12-18`) with owner, consequence, reopen trigger, and link to passing local candidate receipt [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:156-161]
- [ ] [Review][Patch] **F2 (high, from Decision Option 1)** — Expand Story 34.3 checkpoint table to one row per independently verifiable gate (including approved `sub`-only V1 ingress) and ratify expanded umbrella [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:154-161]
- [ ] [Review][Patch] **F3 (high, from Decision Option 2)** — Approve Stories 34.62 and 34.63 as 2 checkpointed umbrellas (`backlog`, `refine = true`), add 1-row-per-gate `pending` checkpoint tables, and add standalone story file for 34.63 [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md:1-67]
- [ ] [Review][Patch] **F7 (high, from Decision Option 1)** — Move standalone `Hexalith.EventStore` (`5e2e47f3b`) and `Hexalith.Platform` (`bc330998`/`13a2e41f`) references out of Story 34.3 File List and test-count lanes into referenced external dependency prose [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:344]
- [ ] [Review][Patch] **F10 (high, from Decision Option 2)** — Record explicit dated (`2026-12-18`) owner-signed human policy waiver in Change Log row 6 and `Plan Change Log` for the confirmed-lost Dec 17 dev-only path manifest [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:339]
- [ ] [Review][Patch] **F12 (high, from Decision Option 1)** — Retain `d7cf9a77` baseline and record approved equivalence/fallback note to reachable `cd04c6af` (and reachable `370dd38f..382b8dd1` range) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:7]
- [ ] [Review][Patch] **F16 (medium, from Decision Option 1)** — Add `IsValid` guards before `IsInitialPair` branches in internal Server helpers/activities (`RecordSourceInventoryOutputActivity`, `IndexSchemaDefinitions`, `RedisProjectionFence`, `RedisDerivedStoreService`) plus unit test *(outside Chunk B1 diff; Server files in B2/B3/B4)* [src/Hexalith.Memories.Server/Activities/Ingestion/RecordSourceInventoryOutputActivity.cs:13-16]
- [ ] [Review][Patch] **F18 (medium, from Decision Option 1)** — Reject pairless failed-provisioning retries with `NoOp()` in `MemoriesTenantAggregate.Handle(RegisterTenantCommand)`, plus unit test and `route-surface.md:48` note [src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs:74-80]

- [ ] [Review][Patch] **F4 (high)** — Checkpoint evidence table omits dedicated Owner, runnable evidence commands, and separates Review state from Completion state [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:154-161]
- [ ] [Review][Patch] **F6 (high)** — Change Log row 11 (dev-story) omits all 7 Memories discovery units, C1 baseline/commands, and revision-pinned external discovery [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:344]
- [ ] [Review][Patch] **F8 (high)** — Missing Change Log row for governed commit 3108d323 [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:343-344]
- [ ] [Review][Patch] **F9 (high)** — Change Log row 6 (dev-story, 2026-12-17) omits 5 discovery units without a complete blocked-evidence record [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:339]
- [ ] [Review][Patch] **F11 (high)** — Change Log row 8 cites 370dd38f (Server 2,896) as before-snapshot for 5b74a952..382b8dd1 CLI amendment [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:340-341]
- [ ] [Review][Patch] **F13 (medium)** — Companion Redis keys exceed KeyFamily.RedisProjectionMaxBytes (153) [src/Hexalith.Memories.EventStore/Keys/KeyFamily.cs:36-37]
- [ ] [Review][Patch] **F14 (medium)** — Chunk-ordinal byte reservation is hardcoded to rvv1 tag [src/Hexalith.Memories.EventStore/Keys/ProjectionDocumentKey.cs:15-21]
- [ ] [Review][Patch] **F15 (medium)** — WireContractRegister.json splits introducedIn across shipped 1.6 and 1.7 in one change [src/Hexalith.Memories.Contracts/V1/WireContractRegister.json:225-227]
- [ ] [Review][Patch] **F17 (medium)** — MemoriesTenantAggregateState.Apply(TenantRegisteredEvent) accepts half-populated or non-positive pairs [src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs:116-117]
- [ ] [Review][Patch] **F19 (medium)** — CLI ErrorMessageCatalog leaves INGESTION_SCHEDULING_PENDING_RECOVERY stale and INGESTION_RESUME_REFUSED vague [src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs:364-379]
- [ ] [Review][Patch] **F20 (medium)** — IngestionInput.Revision XML doc and route-surface.md:46 omit file-resume rejection of client-supplied revision [docs/operations/route-surface.md:46]
- [ ] [Review][Patch] **F21 (medium)** — route-surface.md and ingestion-workflow-determinism.md omit memories-cases native read on initial acceptance [docs/operations/route-surface.md:42]
- [ ] [Review][Patch] **F22 (medium)** — route-surface.md:44 omits explicit-refresh PayloadReference restriction and WorkflowPayloadReference preconditions [docs/operations/route-surface.md:44]
- [ ] [Review][Patch] **F23 (medium)** — route-surface.md:48 omits bound stream-read public-key config name, encodings, workload key, and manifest/openbao gap [docs/operations/route-surface.md:48]
- [ ] [Review][Patch] **F24 (medium)** — route-surface.md:40-44 omits error codes and validation ordering on submit and resume [docs/operations/route-surface.md:40-44]
- [ ] [Review][Patch] **F25 (medium)** — Verification gap: KeyFamilyRegistry unregistered destination rejection masked for 4-component command families *(outside Chunk B1 diff; test file in B5/B6)* [tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs:104]
- [ ] [Review][Patch] **F26 (medium)** — Verification gap: KeyFamilyRegistry projection component order, classes, and IssuedAscii codec checks untested *(outside Chunk B1 diff; test file in B5/B6)* [tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs:39-44]
- [ ] [Review][Patch] **F27 (medium)** — Verification gap: Resume routes' global rate-limit bypass and single-charge tenant partitioning untested *(outside Chunk B1 diff; test file in B5/B6)* [tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointRateLimitTests.cs:100]
- [ ] [Review][Patch] **F28 (medium)** — Verification gap: Pre-acceptance rejection of non-AD-23 tenant IDs on V1 ingestion and resume untested *(outside Chunk B1 diff; test file in B5/B6)* [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:89-125]
- [ ] [Review][Patch] **F29 (medium)** — Verification gap: CommittedTenantAdmissionReader.IsValidRegistration untested for zero epoch and negative pair values *(outside Chunk B1 diff; test file in B5/B6)* [tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs:65-86]
- [ ] [Review][Patch] **F30 (medium)** — Verification gap: DaprIngestionWorkflowScheduler.MatchesScheduledIdentity revision equality untested during convergence *(outside Chunk B1 diff; test file in B5/B6)* [tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs:1144-1275]
- [ ] [Review][Patch] **F31 (medium)** — Stale-verification gap: IngestionPipelineTests posts non-AD-23 tenant and case IDs and asserts 202 Accepted *(outside Chunk B1 diff; test file in B5/B6)* [tests/Hexalith.Memories.IntegrationTests/Ingestion/IngestionPipelineTests.cs:35-78]
- [ ] [Review][Patch] **F32 (medium)** — Hosted tuple check covers syntactic hash only and plan:370 overstates 4-adapter query proof [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:370]
- [ ] [Review][Patch] **F33 (medium)** — Untriaged local identity and undeclared projection target messages on passing Platform runs [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:486]
- [ ] [Review][Patch] **F34 (medium)** — Stories 34.62 and 34.63 omit retention bound, owner, and abort/revocation/erasure cleanup for retained payloads [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md:35]
- [ ] [Review][Patch] **F35 (medium)** — Story 34.62 tickets.toml entry drops hosted native readback verify sentence and two references [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml:123]
- [ ] [Review][Patch] **F36 (medium)** — Epic AC Verification paraphrases quoted claims in tickets.toml id=3 and cites stale AD-3 line 105 / non-verbatim quotes [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml:109]
- [ ] [Review][Patch] **F37 (medium)** — Stories 34.62 and 34.63 use prose-only Historical Context Classification missing required fields [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-correct-case-ownership-for-revisioned-source-artifacts.md:49-51]
- [ ] [Review][Patch] **F38 (medium)** — Story 34.3 and 34.4 classification/slice-proof records have duplicate 34.1 label, misattributions, omissions, and drift [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:135-153]
- [ ] [Review][Patch] **F39 (medium)** — Change Log row 10 omits 1 removed Server.Tests method (+11/-1) and cites ambiguous $g / incomplete check.sh command [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:343]
- [ ] [Review][Patch] **F40 (medium)** — File List Exclusions for three .github/* paths omit commit b6e6c7c3 [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:322-324]
- [ ] [Review][Patch] **F41 (medium)** — Readiness subsections retain stale C1/C6 references and blur matched vs current2 Platform runs [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:417-492]
- [ ] [Review][Patch] **F42 (low)** — WorkflowPayloadKind numeric enum tokens lack documented history-freeze rationale [src/Hexalith.Memories.Contracts/V1/WireContractRegister.json:621-628]
- [ ] [Review][Patch] **F43 (low)** — route-surface.md omits note that provisioning still admits non-AD-23 tenant IDs unusable by V1 ingestion [docs/operations/route-surface.md:38-48]
- [ ] [Review][Patch] **F44 (low)** — New public/internal members omit required XML documentation tags [src/Hexalith.Memories.Contracts/V1/MemoriesRoutes.cs:219-227]
- [ ] [Review][Patch] **F45 (low)** — ingestion-workflow-determinism.md:51 lists internal scheduler methods beside interface methods [docs/dev/ingestion-workflow-determinism.md:51]
- [ ] [Review][Patch] **F46 (low)** — ingestion-workflow-determinism.md omits 4 registered nested types from checklist and 3 test classes from command block [docs/dev/ingestion-workflow-determinism.md:212-244]
- [ ] [Review][Patch] **F47 (low)** — Stale plan frontmatter (lenses_ran and review_loop_iteration) despite checked-off hygiene item [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-fence-projection-writes-by-revision-tuple-plan.md:11-14]
- [ ] [Review][Patch] **F48 (low)** — tickets.toml id=4 handoff gate requiring 34.63 is dated 2026-12-17 instead of noting 2026-12-18 split [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml:150]

#### Rejected

- ProjectionDocumentKey.Build hardcodes Default registry and duplicates length/prefix literals (`R3`, `low`) — Low-severity developer-only inconvenience with no active caller; adding a registry parameter and cross-project constant refactoring creates extra complexity beyond a direct correction.
- Unrelated whitespace-only edits on TenantProvisioningWorkflowStatus and moved TenantStatus in WireContractRegister.json (`R5`, `low`) — Cosmetic diff noise rarely affecting users or developers; reformatting/reverting adds churn with zero runtime or contract impact.
- Missing IngestUrlPath() helper on MemoriesRoutes (`R12`, `low`) — Low-severity symmetry gap; adding an unrequested public API method creates extra surface/complexity beyond a direct correction.
- Plan file is 736 lines (~138 KB) of run-by-run logs referencing git-ignored TestResults (`R26`, `low`) — Low-severity style tension with the repo's own append-only story-phase-ledger.md; rewriting/condensing 736 lines of audit trail creates complexity and risks dropping ledger evidence.
- plan.md:496 uses hardcoded TOML line anchors and epic.md:57 omits links to 34.62/34.63 (`R31`, `low`) — Low-severity cosmetic item; TOML lacks non-line anchors so replacing #L133/#L147 offers no simpler valid anchor.
- RegisterTenantCommand admits canonical non-AD-23 tenant ID (e.g. tenant-1) (`R36`, `false`) — False finding: conflicts with approved Story 34.52 boundary and resolved Group 1 decision (doc gap tracked separately in R10).
- Div 1: No runtime enforcement surface inside the 20-file patch (`R47`, `false`) — False finding: chunk-partition artifact, not a missing implementation.
- Div 2: Zero automated test surface inside the 20-file patch (`R48`, `false`) — False finding: chunk-partition artifact, not missing tests.
- Div 3: V1-only tuple capture vs 'every projection write' (`R49`, `false`) — False finding: intentional approved plan boundary.
- Div 4: Legacy (1, 1) physical addressing vs registered key-family physical addressing (`R50`, `false`) — False finding: intentional approved plan requirement.
- Div 6: Provisioning tenant-ID grammar vs projection key-family grammar; no pair on ProvisioningReceipt (`R52`, `false`) — False finding for the aggregate/receipt design (intentional per Story 34.52 and Group 1 decision); actionable sub-items tracked in R9/R37 and R10.
- Div 7: Derived-store adapter scope limited to sav1 and split case correction (`R53`, `false`) — False finding: intentional approved boundary and Group 2 decision.
- Div 8: Multi-pair non-suppression is adapter-only, not admission/workflow-level (`R54`, `false`) — False finding: intentional approved boundary.
- Div 9: Resume maps unverifiable ownership to retryable 503 vs 409; breaking single JWT sub narrowing (`R55`, `false`) — False finding for the 503/409 contract and approved sub narrowing; doc/governance sub-items tracked in R18 and R61.
- Div 10: Public REST IngestionInput.Revision reuse, omitNull, 1.6 vs 1.7 split, requiredOnRead:false, 3-of-6 tuple arity (`R56`, `false`) — False finding for approved contract choices; actionable 1.6/1.7 and requiredOnRead sub-items are already tracked in R4 and R6.
- Div 14: Self-modification of ticket record and adjacent planning entries (`R60`, `false`) — False finding: approved planning updates, not unauthorized self-modification.

#### Activation-gate audit (Chunk B1)

- **C1 (File List):** `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac --` and `git ls-files --others --exclude-standard -z` returned 135 tracked paths, 0 untracked, and 0 renames (`-M --diff-filter=R`); 128/128 matched after 7 exclusions with 0 overlap. Open issues: `d7cf9a77` (and `d4b86f13`/`5b74a952`) are unreachable from any Git ref (`F12`), and the 3 `.github/*` exclusions omit `b6e6c7c3` (`F40`).
- **C2 (Ledger):** Blocked/open on row 6 missing manifest (`F10`) and 5 omitted discovery units (`F9`), row 8 `370dd38f` snapshot (`F11`), missing row for `3108d323` (`F8`), row 10 removed method/command (`F39`), and row 11 missing Memories units/C1/pinned external command (`F6`) plus ambiguous external-repo scope (`F7`). Existing `TestResults/story-34.3/remediation/final-*-discovery.log` files match 377/218/11/2908/14/589/380 test methods.
- **C3 & C4 (Status & Ownership):** Actual and evaluated status remain `in-review` (cannot advance to `done` while Chunk B1 is 1/6 and C2/C6 blockers remain). `tickets.py find 34.3` and folder-specific `find ... 3` resolve uniquely to this plan (C4 passes).
- **C6 (Checkpoints):** Fails on Checkpoint 4 `blocked → completed` contradiction on unpinned external candidates (`F1`), dropped `Owner:` / merged `Review state` & `Completion state` (`F4`), and stale readiness subsections (`F41`). Zero rows are `pending` or dateless; zero historical checkpoint labels were dropped.
- **Epic AC Verification:** Re-ran all 7 table commands against `131a912f`, `d7cf9a77`, and `HEAD` (row 1: 1 match at line 145/199; row 2: 0→39; row 3: 5 indexing sites; row 4: 0; row 5: no sequence; row 6: 2→3; row 8: `34.31` resolves). Paraphrased claims in `tickets.toml` `id = 3` rows 3/6/8 and stale AD-3 line-105 / non-verbatim quotes are logged in `F36`.
- **Remediation Runtime Checklist:** Chunk B1 touches 0 workflow orchestration, child-workflow, cleanup/deletion/dedup, or migration/rollback production files (covered in Chunks B2–B4). Independently confirmed all 29 unique `nameof(...Activity)` references in `IngestionWorkflow.cs` have matching `RegisterActivity<T>` entries in `MemoriesWorkflowRegistration.cs` (0 missing). Category 5 follows C1.
