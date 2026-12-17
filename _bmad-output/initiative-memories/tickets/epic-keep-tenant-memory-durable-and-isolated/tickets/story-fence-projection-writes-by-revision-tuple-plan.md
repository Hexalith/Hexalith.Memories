---
title: 'Fence projection writes by revision tuple'
type: feature
ticket: 3
created: '2026-12-17'
status: draft
baseline_revision: 'd7cf9a772db6fae8956868d772f46a4eed051cac'
route: full
route_source: auto
risk: high
review: ''
review_source: ''
lenses_ran: []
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

## Boundaries & Constraints

**Always** Preserve tenant and case scope, tenant ownership checks, tombstones, source publication visibility and replay determinism. Preserve retrieval and maintenance for the first pair. Keep the durable tuple under server control.

**Never** Extend this slice to CloudEvent acceptance (34.2), attempt fencing and completion (34.4), replay (34.5), lifecycle generation fencing (34.14), or pair activation and query leases (34.31). Use the approved pre-release reset for old documents.

## I/O & Edge-Case Matrix

| ID | Input / state | Observable result |
| -- | ------------- | ----------------- |
| R1, R3 | Confirmed acceptance and verified tenant pair | Scheduling captures tenant, case, unit, the matching accepted event's committed sequence, and the pair. Later events do not change the captured sequence. |
| R1, R3 | Missing, unreadable, mismatched, or ambiguous proof or pair | Admission stays retryable after the durable commit, with zero projection dispatch. Provisioning persists the first declared pair and retries preserve it. |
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

- [ ] In `src/Hexalith.Memories.EventStore/Keys/`, extend `KeyFamilyRegistry`, `KeyFamily`, `KeyComponent` and `CloudEventKeyBuilder` for explicit projection destination schemas and tag-specific vectors. Reuse issued identifier encoding and register canonical positive schema and epoch components. Keep the existing CloudEvent vectors and accepted destinations fixed.
- [ ] In `src/Hexalith.Memories.EventStore/Domain/{Aggregates,Events,States}/`, declare and persist the initial pair `(1, 1)` with tenant registration. Extend `src/Hexalith.Memories.Server/{EventStoreIntegration/CommittedTenantAdmissionReader,Actors/TenantConfigurationActor,Actors/ITenantConfigurationActor}.cs` to resolve verified committed state through the existing actor. A missing pair blocks admission.
- [ ] In `src/Hexalith.Memories.Server/{Ingestion/V1IngestionAcceptanceCoordinator,Ingestion/DaprIngestionWorkflowScheduler,Workflows/IngestionWorkflow,Hosting/MemoriesServerServiceCollectionExtensions}.cs`, bind the tuple to the exact accepted event before scheduling. Carry it through claim-check, retries, projection fan-out and compensation. Preserve old-history replay. Audit directory, annotation, CloudEvent, repair, restore and re-ingestion writers that bypass Story 34.1. Compatibility writers without a tuple cannot mutate a fenced document.
- [ ] In `src/Hexalith.Memories.Server/{Infrastructure/IndexSchemaDefinitions,Ingestion/SourcePublicationVisibility,Ingestion/TenantIngestionOwnership}.cs` and `src/Hexalith.Memories.Server/Activities/Indexing/`, make the Redis compare and mutation atomic. Cover syntactic, raw full and chunked vectors, and natural-language vectors. Use exact Int64 comparison and a shared unit/pair guard that prevents older chunks from reappearing after the set shrinks.
- [ ] In `src/Hexalith.Memories.Server/{Graph/GraphQueryBuilder,Graph/IGraphQueryBuilder,Activities/Indexing/IndexGraphActivity,DerivedStores/RedisDerivedStoreService,DerivedStores/PromoteDerivedStoreSourceArtifactActivity}.cs`, guard the graph node and revision-owned edges in one parameterized mutation within the tenant's graph, and guard source-artifact persistence within the existing Redis ownership operation. Scope graph endpoints and publication keys to the same pair. Keep first-pair lookups working and sibling pairs out of current retrieval. Update the existing cleanup activities so compensation matches its own stored revision atomically and unit deletion reaches all its pair documents.
- [ ] In `tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs`, run one shared theory through all four real adapters. Read persisted payloads and exercise adjacent sequences above Redis Lua's exact integer range, retries, concurrent ordering, generation and epoch changes independently, and cross-tenant negatives. Add focused registry, provisioning, stream capture and replay cases in the owning test projects.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

### File List Exclusions

- `references/Hexalith.Builds` — owner: Hexalith.CiCd; external shared catalog pin restored by the concurrent workspace sync. Compared from the original ledger baseline and excluded from Story 34.3.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-17 | create-story | Revalidated the registered v7 ticket and captured the implementation baseline. Existing live Redis and FalkorDB refresh tests passed 8/8. | Debug xUnit v3 `-list full -noLogo`, phase and cumulative delta +0 in each discovery unit. Contracts.Tests 374, EventStore.Tests 217, DomainService.Tests 11, Server.Tests 2886, DerivedStores.Tests 12, IntegrationTests 580 test cases. Command below. | Matched 1/1 against `d7cf9a772db6fae8956868d772f46a4eed051cac` using `git diff --name-status --no-renames -z d7cf9a772db6fae8956868d772f46a4eed051cac --` and `git ls-files --others --exclude-standard -z`. |

Discovery for each named project `$project` in the same `run-with-temp` workspace uses `dotnet build "tests/$project/$project.csproj" --configuration Debug -m:1 --artifacts-path "$TMPDIR/artifacts"`, then `DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/$project/debug/$project.dll" -list full -noLogo`, counting `^    Test method:` rows with `rg -c`. Runner logs are under `TestResults/story-34.3/`. After the external Builds pin change at `cd04c6af54f25663e43c734ca5c035abd67314a0`, all six discovery totals matched and the same live refresh suite passed 8/8 again.
