---
title: "Story 34.3 — Projection ownership and closure boundaries"
template: decision-record
version: 1.4.0
category: decisions
status: final
created: "2026-12-20"
updated: "2026-12-20"
sources:
  - ../../sprint-change-proposal-2026-12-20-story-34-3.md
  - ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
  - epic-keep-tenant-memory-durable-and-isolated.md
  - tickets/tickets.toml
  - tickets/story-fence-projection-writes-by-revision-tuple-plan.md
  - ../../../../src/Hexalith.Memories.EventStore/
  - ../../../../src/Hexalith.Memories.Server/
  - ../../../../tests/Hexalith.Memories.IntegrationTests/
  - ../../../../docs/dev/ingestion-workflow-determinism.md
  - ../../../../docs/operations/backup-restore.md
  - ../../../../docs/operations/capacity-planning.md
  - ../../../../docs/operations/route-surface.md
---

# Story 34.3 — Projection ownership and closure boundaries

## Status

**The Administrator approved all six architecture decisions on 20 December 2026.** Keep Story 34.3 `in-progress`. Outcomes A–D and all [33 checkpoints][checkpoints] remain blocked.

The Administrator approved [Option B][proposal] and D1–D8 on 20 December. This record preserves the supplied sequence and leaves those decisions unchanged. Approval here settles architecture only. It grants no implementation, exception, transfer, pin change, review, release or story closure.

## Context

[Ticket 3][ticket] and the [frozen plan][intent] bind Epic 34 R1, R3 and R19 to FR6, FR13 and FR75. Preserve AC1–3, exact compensation and terminal erasure, compatibility refusal and authenticated native file and URL resume. The [approved acceptance contract][contract] and individual checkpoint owners, dates, evidence and reopening conditions govern unchanged.

The [latest confirmation][confirmation] covers `6ddef1e4` plus recorded working changes against `d7cf9a77` with Builds `27a6f6b1`. Its 202-path manifest identifies that evidence. The [ownership inventory][inventory] shows that several Redis records also control Dapr or FalkorDB work.

## Decision drivers

Keep one authority for each fact. Prevent stale writes, false publication, cross-tenant access and unverified erasure. Preserve the supported capacities, historical inputs and recovery contract.

## Options considered

[Option B][options] retains atomic target checks and existing authorities. Leaving every Redis use in place would extend unregistered coordination. Moving every check to Dapr would separate a target write from its decisive comparison. The rejected patch cycle and projection redesign remain out of scope.

## Decision

**Memories will keep atomic projection metadata with its target, use Dapr for portable coordination and rely on EventStore for domain truth.**

Each classification covers one responsibility. No classification awards checkpoint credit. “New” refers to the cumulative change since `d7cf9a77`, including work before Option B.

### 1. Redis boundary · Requires correction

**Accountable owner — Memories projections.** [AD-3][ad3] requires the target to compare and mutate atomically. [AD-8][ad8] and the [exception registry][exceptions] restrict direct provider access.

- **Compliant use.** A target may keep metadata used solely to identify, compare, publish or remove its own documents atomically. Examples include the high-water mark, exact chunk set and visible membership. A Dapr precheck cannot serialize that write.
- **Confirmed violations.** Redis controls [graph write admission][graphio], [payload saves][ledger] and [failed-retry claims][claims] outside its own target. These are portable decisions. Lua atomicity and purge registration confer no exception. The new [fence][fence] and [revision writer][revision] also import the Redis SDK in `Server.Ingestion`. AD-8 requires provider calls in composition roots or the named internal adapters.
- **Minimum action and closure.** Confine new provider access to `Adapters.Redis` or `Adapters.FalkorDb`. Remove new portable authority from Redis or use the existing Dapr owner. Close when each changed transition has one authorized owner and target-side race protection survives. Preserve ownership evidence. Add no second guard or Redis exception. The [existing extraction debt][debt] stays with 34.37, 34.59 and 34.61.

### 2. State ownership · Requires correction where Redis controls portable work

Classify each use of a shared key separately. Memories owns the following responsibilities. Apply §1 to new or extended portable authority.

| Family and implementation evidence | Classification and accountable owner | Minimum action and objective closure criterion |
| --- | --- | --- |
| [Tenant registration][registration], [actor pair][actor], [unit and case streams][reader] | **Compliant** · Domain and admission | Keep acceptance and ownership in EventStore. Resolve the committed active pair only through the actor. Provision and preserve `(1,1)` on retry. Later events leave the accepted sequence unchanged. Ambiguous proof or a missing pair yields zero dispatches. |
| [Quota actor][quota] units, prepared claims, deployment intent, exclusive release, scheduling leases and [Dapr workflow history][scheduler] | **Compliant** · Admission and workflows | Persist the 34.28 extensions, including up to 32 producer claims per unit and owner-only release. Include `ingestion-prepared-claims` and `ingestion-scheduling-leases` in 34.18 purge. A lease authorizes a start decision. Only the matching instance, scope, input and tuple prove convergence. Restart and competing callers yield one start, one charge and no foreign release. |
| [Redis syntax, whole and chunked vectors, natural-language vectors][revision], [source artifacts][artifact], guards, document counts and unit membership | **Compliant** for target ordering · Projections and derived stores | Carry the tuple unchanged through fan-out, retry and cleanup. Compare only the positive Int64 sequence within tenant, case, unit and declared pair. Atomically replace complete sets. Stale and duplicate deliveries leave live winners unchanged, including adjacent values above 2⁵³. Sibling and peer data stay disjoint. |
| [Tenant graph][graph] nodes, case labels, stubs, revision-owned edges, fences and tombstones | **Compliant** for target ordering · Graph | Keep `MemoryUnitProjectionFence`, `MemoryUnitTombstone`, `MemoryUnitProjection` and `CaseProjection` in the physical tenant graph. Check owner and version in parameterized mutations. Read back the node, edges and fence. Refused work cannot attach foreign neighbors or revive old edges. |
| [Publication][publication] membership, visibility, pointer observation, [case activity and summary][activity] | **Compliant** for derived visibility · Storage and cases | Confirm visible owned syntax, membership, pointer, applicable token and terminal fences through final inventory compare-and-set. Only own output or a verified duplicate proves a winner. Compensation and supersession cannot announce success. Activity cannot establish completion. |
| [REST preflight][preflight] and CloudEvent preflight | **Compliant** for the preflight primitive only · Ingestion | Require finite TTL, fresh acquisition token, atomic set-if-absent and owner-checked release. Only this optimization can fail open to durable suppression. Stale cleanup preserves the next owner. Existing CloudEvent identity and namespace debt stays with 34.2 and 34.15. |
| [Permanent source/token dedup][dedup], refresh version, token binding and managed-source mapping | **Requires correction** · Ingestion | Existing Redis suppression and mapping authority is debt. Keep the target's visibility comparison. Durable identity follows EventStore and Dapr. Close when no new durable decision depends on a Redis reservation and winner replacement preserves the successor. |
| [Source inventory][source], output aliases, deletion receipts, scheduling states and [in-flight registry][flight] with member lookup and drain marker | **Requires correction** · Ingestion and workflows | Existing Redis tracking is debt. Keep discovery and exact predecessor evidence. Dapr owns dispatch and recovery. Release only proved undispatched work. Retain ambiguous starts for reconciliation. Preserve the 1,024-entry source bound. A lost reply leaves work recoverable without a second start or retirement from a listing alone. |
| [Unit authority, generation, provenance and producer scope][authority], [tenant ownership, ordinary file/URL candidates, terminal fences and pending graph writes][ownership] | **Requires correction** · Ingestion and cases | Keep local membership and tombstone checks. Dapr owns producer admission and cross-store draining. Retain exact producer scope and issuance evidence through reconciliation. Candidate lists cannot authorize deletion. Unresolved writers block closure across restart. |
| [Dapr claim-check bytes][bytes] and exact references | **Compliant** for storage path · Storage | Keep tenant-bound references through [workflow replay][workflow]. Verify all owned bytes disappear while a peer survives. This does not qualify the full AD-4 content store. |
| [Redis payload-unit index, ledger, pending writes, unit and historical source fences][ledger] | **Requires correction** · Storage | The existing ledger and new [source fences][sourcefence] control Dapr writes. Retain the 4,096-reference and pending-write bounds. Preserve pre-save ownership and exact post-save settlement under Dapr authority. Late saves cannot survive a successful erasure. Apply §3. |
| [Failed-unit hash, case order, delivery and closed-case marker][failed], [claim, restoration and retry candidates][claims] | **Requires correction** · Reingestion | The registry predates 34.3. Redis claims, delivery and closed-case decisions extend it. Preserve all physical obligations. Cancellation allows the next eligible retry. Only the exact proven successor retires a restored failure. A replacement survives. |
| [Natural-language live/dead queues, payloads, backlog, completion lineage][queue], [grants][grants], [scheduler lease and history coverage][history] | **Requires correction** · Indexing | Keep queue selection separate from target ordering. Existing Redis retry coordination remains debt. Changed settlement must respect Dapr ownership. Exact payload and score checks, rollback, protected-peer progress, restart and history purge must hold. |
| [Derived binding, correction status and intake/unit fences][binding], [migration markers][migration] and staging | **Requires correction** for portable state · Derived stores and migration | Existing Redis process-state debt stays separate from artifact comparison. Preserve marker and binding safety. A guarded conflict leaves the winner and rollback evidence intact. No binding version substitutes for the accepted sequence. |

**Scope of correction.** Any extension of unauthorized coordination blocks 34.3 until corrected or safely removed with equivalent evidence. Existing debt alone does not reopen a subsystem. A regression or breach of A–D on a touched path still blocks. If a necessary platform capability is unavailable, the owning team must identify that dependency before proceeding.

### 3. Erasure after inventory loss · Requires correction

**Accountable owners — Memories cases for unit and case closure, storage for physical evidence, tenant lifecycle for tenant completion.** [AD-16][ad16] requires identical purge and verification scope.

| Situation | Evidence and minimum action | Objective closure criterion |
| --- | --- | --- |
| Compensation | [Exact compensation][compensate] removes only the owned pair and sequence. Retain the high-water mark. Stop on lost established authority. | Newer, sibling and peer data survive. Only eligible reapplication can restore the compensated revision. Ordinary late work cannot reset a lost fence. |
| Terminal unit or case deletion | [Discovery][discovery] combines graph, syntax, failures, retries and ordinary producers, including URLs before fetch. [Recheck ownership at mutation][erase] and [close the case][closecase] only after pending writes settle. | Every owned pair, artifact, edge, retry and actual payload copy is absent. Preserve terminal protection, unrelated aliases and peers. Erase only proven graph stubs as references. Interruption resumes with admission closed. Incomplete discovery remains retryable, distinct from missing scope. |
| Lost producer or tenant inventory | [Tenant fallback][purge] covers `projection-revision:`, `projection-keys:`, `projection:`, case and failure families. [Tenant purge][tenantpurge] explicitly removes candidate and source-fence sets. Neither independently enumerates `ingestion-producer-scope:<digest>`. | A surviving independent source must prove the full authorized population. A lost candidate index can hide a URL producer before graph or syntax exists. Keep admission closed pending reconciliation. An empty range alone cannot prove absence. |
| Lost payload-unit index, ledger, pending records or both inventories | Tenant purge iterates `PayloadUnits`. [Ledger purge][ledgerpurge] iterates retained references. Missing sets can yield zero iterations. An exact failure reference proves only its own address. | Establish independently complete, fenced coverage of current and historical copies, including pending and late saves. For each loss separately and together, demonstrate exact recovery with physical absence or continued refusal with evidence preserved. Never scan foreign digest namespaces, infer absence from a lost index or purge a whole alias. |

**Evidence limit.** Refusal demonstrates containment only. Successful erasure still requires complete physical readback. The [tenant tests][tenanttests] separately demonstrate prefix cleanup without the ownership set and byte cleanup with inventories. The [case tests][casetests] cover early, pending and late URL writes. Neither proves recovery after inventory loss. If `PayloadUnits` disappears while Dapr still holds bytes, the owned-key sweep can delete the ledger without checking those bytes. This is a control-flow gap. No production incident is established.

Keep [existing limits][capacity] of 256 per discovery page, 16 per erasure batch, 65,536 tenant members and 4,096 keys per publication. Preserve the 4,096/4,097 boundary and the 8,192 admitted and 7,281 completed fixtures. The tenant lifecycle owner requires known-present samples followed by absence and complete fenced emptiness, or independent empty/inapplicable evidence. Missing evidence keeps the tenant `Deleting`. Only the AD-21 completion tombstone establishes `Erased`. Technical fences cannot establish that result. Full tenant erasure qualification stays with the lifecycle stories.

### 4. Registered families and handoff · Requires correction

**Accountable owner — Memories keys with each writer in §2.** [AD-23][ad23] applies to the rendered address. [B4-F11 Option 1][retention] retains the current shapes and local purge duty. The raw companions and digest-only forms remain outside the registered codec. Retention grants no exception and requires no immediate wholesale migration.

- **Compliant identity.** The [registry][registry] assigns the [family tags][family] `spv1`, `rvv1`, `nlvv1`, `sav1` and `gpv1` to syntax, raw vectors, natural-language vectors, source artifacts and graph identities. [Composition][codec] fixes tenant, case, unit, schema and epoch in order. Preserve existing first-pair addresses and labels. [Sibling addresses][addresses] stay outside active search. Source sequence orders writes within that identity.
- **Confirmed gap.** With maximum pair components, the [raw chunk vector][chunk] fits the declared 153 bytes. Appending `:revision:documents` to the 143-byte natural-language root yields 162 bytes. The 142-byte syntax root plus `:publication-keys` yields 159 bytes. These suffixes bypass the root budget check. This violates the declared bound. Redis runtime failure remains unproven.
- **Minimum action and closure for 34.3.** Account for each retained physical form, including the three `{tenant}:memories:` projection prefixes, guard suffixes, publication sets, digest keys, case and retry keys. Require a named owner, actual bounds, mutation, refusal, tenant discovery, purge and readback. Close when complete rendered vectors fit their budgets, invalid schemas and scopes fail, and erasure evidence covers each form. [Checkpoint 1a][keyscheck] retains its original tests. An ownership entry cannot register a codec.

| Pending handoff · External dependency | Receiving responsibility and objective acceptance |
| --- | --- |
| [34.16][s16] · Redis purge | Enumerate search, vectors, derived artifacts, diagnostics, metadata, caches and projection companions across all declared epochs. |
| [34.20][s20] · Duplicate admission | Enumerate permanent dedup, REST and CloudEvent preflight, `ingest-reserve:` and tenant digest-collision reservations. |
| [34.49][s49] · Existing Redis and Dapr state keys | Inventory all builders, including raw prefixes and hashed forms. Enforce immutable tags, component order, codecs, canonical vectors, destination limits and ACL coverage. Reject unregistered composition. Digests require tenant-scoped canonical collision reservations. |
| [34.56][s56] · Lifecycle coordination | Cover the admission gate, permits, tenant and derived-store write fences after closure and drain. Distinguish these from per-document sequence guards. |

Each purge owner must record fenced target identity, counts and empty readback or retain `Deleting` with safe retry. Keep the [existing assignments][tickets] for graph (34.17), history and actors (34.18), failures and checkpoints (34.19), migration (34.22) and content (34.55). **No transfer has occurred.** The Administrator must record dated approval, destination, accepting owner, consequence and reopen trigger before any transfer. Local safety remains with 34.3.

### 5. Revisioned restore refusal · Compliant

**Accountable owner — Memories restore, with each compatibility writer.** [AD-2][ad2] treats application export as import. The export lacks the committed tuple. [Restore][restore] writes cases before units. The [hosted control][restoretests] shows that HTTP 202 can precede `restore-syntactic-projection-revision-fenced` after projection loss. The V1 refusal preserved guards and ownership and recreated no units or vectors. The two positive fidelity variants use unversioned directory input.

**Minimum action.** Retain explicit refusal for a revisioned or guard-only target, even after compensation. Apply the same boundary to repair, curated changes, migration, correction, directory, annotation, event and cleanup paths. Preserve supported unfenced behavior and historical workflow patches. Follow the [restore stop conditions][restoreguide] if writes may have occurred. Keep intake paused and the partial target offline. Refuse erased or uncertain origins. Preserve workflow ID, ownership, guards and markers. Never clear a guard, guess a tuple or resubmit over partial state.

**Closure criterion.** Guarded and racing writes leave protected state unchanged, create no partial protected output and report no success. Unfenced controls preserve hashes, vectors, edges and the independent tenant. Successful revisioned recovery remains unqualified. For this story, the [pre-release reset][reset] covers old documents only. It cannot clear tombstones, histories or retained references. Authoritative replay belongs to 34.5. Revisioned case movement stays refused in place under the [34.62 and 34.63 split][epic].

### 6. Production enrollment · External dependency

| Accountable owner | Evidence and minimum action | Objective closure criterion |
| --- | --- | --- |
| Hexalith.EventStore | At `2a92ab87`, [the catalog reader][esroute] makes one strong GET. Supply the [bounded read recovery][catalog] identified by `5e2e47f3b` and native authoritative stream proofs. | On transient Dapr `ERR_STATE_GET`, permit one additional strong read with the same scope. Require a usable ETag and current binding. Otherwise refuse. No stale fallback or command replay. Return the complete non-erased native prefix through the verified head. Later events cannot replace the accepted event's sequence. |
| Hexalith.Platform Operations | At `78ac9f1a`, [Platform bootstrap][platformroute] grants Memories bound commands without the matching read enrollment. Deliver the [Platform changes][platform] identified by `bc330998` and `13a2e41f` on deployable pins. | Demonstrate an authenticated gateway and DomainService route, valid JWT configuration, Dapr tokens and allowed POSTs. Enroll the Memories workload for bound commands and separately for `POST /api/v1/streams/read/workload`. Match the Server's `Authentication:BoundStreamRead:PrivateKey` to the gateway public key. Verify workload, audience and `AllowedDomains` for `memories-tenants`, `memories-cases` and `memories-memory-units`. Reject unauthorized scope. |
| Memories hosting and ingestion | Use the [production registration][host], [bound proofs][proof] and [existing POST routes][routes]. Preserve same-token retry, fresh tokenless submission, file preflight and distinct refusal codes. Reject mismatched or deleted ownership without dispatch. The [local receipts][receipts] cover the fixture only. | On the approved composition, file and URL must each pass both standard and interruption scenarios. During read outage return `503 INGESTION_SCHEDULING_PENDING_RECOVERY`, both original IDs and `Retry-After`, with zero starts. Revalidate issuer, subject, grant, tenant, live case, unit, original intent and file bytes or reference. Concurrent resumes, lost acknowledgement and worker replacement yield `202` with the original IDs. Count every attempt. Require one acceptance, one dispatch and one matching start at the committed tuple. |

Keep [checkpoint 4][hostcheck] blocked until the referenced changes are pinned and the production composition produces these results. The confirmation found neither Platform candidate in the pinned ancestry and could not resolve the EventStore candidate locally. The standalone host recorded EventStore exit 134 because JWT configuration requires exactly one Authority or SigningKey. The interruption fixture injected a quota confirmation timeout. It did not demonstrate process death at that instruction.

## Consequences

Under [AD-14][ad14], the active pair remains the ordinary destination. Only a declared rebuild can write a non-active Phase 1 epoch. Adapter tests authorize no rollout. Graphless sibling-only case discovery must precede that rollout under 34.31. Any currently reachable producer remains covered here. Attempt ordering and three-axis completion stay with 34.4, lifecycle generation with 34.14 and activation, query leases and retirement with 34.31.

Memories ingestion retains [P355, lost claim acknowledgement][lostclaim]. On both baseline and candidate, the next failed-unit retry found no public failure. This is separate from native resume. New evidence loss, wider exposure or an A–D breach blocks here. No retry redesign follows from this record.

## Confirmation

[Confirmation results][confirmation] preserve 2,382/2,382 selected passes, 199/199 separate fence cases, both local native variants, 7,469/7,469 Release unit and contract tests and 83.61% coverage. Do not sum overlapping runs. The [integration gate][gates] (`integration-fast`) remains open at 1,275 passed, two failed and three skipped. Both CLI 401s reproduced on the baseline with matching pins. Cause remains unattributed. CLI, authentication and fixture owners retain those failures. Tooling owns the absent coverage verifier.

[34.7][prereq7] and [34.9][prereq9] remain `built`. Both must reach `done` before closure. Keep the existing evidence limits and [finite exit rule][exit]. After architecture approval, the sequence is external blocker resolution → bounded evidence verification → one independent review → Administrator closure.

## Links

The [checkpoint ledger][checkpoints] retains every dated disposition. Use the original rows for [1 and 1a–1l][group1], [2 and 2a–2c][group2], [3 and 3a–3e][group3] and [4 and 4a–4i][group4]. The [evidence matrix][matrix] and [cross-tenant results][negatives] remain attached to those obligations.

[checkpoints]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L755-L793
[proposal]: ../../sprint-change-proposal-2026-12-20-story-34-3.md#L3-L7
[ticket]: tickets/tickets.toml#L105-L116
[intent]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L25-L53
[contract]: ../../sprint-change-proposal-2026-12-20-story-34-3.md#L54-L80
[confirmation]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3154-L3209
[inventory]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L740-L753
[options]: ../../sprint-change-proposal-2026-12-20-story-34-3.md#L82-L121
[ad3]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L115-L133
[ad8]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L165-L169
[exceptions]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L340-L348
[fence]: ../../../../src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs#L6-L42
[revision]: ../../../../src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.Revision.cs#L6-L111
[debt]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L476
[registration]: ../../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L45-L46
[actor]: ../../../../src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs#L76-L84
[reader]: ../../../../src/Hexalith.Memories.Server/EventStoreIntegration/CommittedMemoryUnitProjectionReader.cs#L119-L254
[quota]: ../../../../src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs#L23-L135
[scheduler]: ../../../../src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs#L534-L663
[artifact]: ../../../../src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs#L111-L181
[graph]: ../../../../src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.Projection.cs#L13-L129
[publication]: ../../../../src/Hexalith.Memories.Server/Ingestion/RefreshPublicationStore.cs#L361-L437
[activity]: ../../../../src/Hexalith.Memories.Server/Cases/CaseActivityService.cs#L83-L112
[preflight]: ../../../../src/Hexalith.Memories.Server/Ingestion/IngestDedupReservation.cs#L139-L284
[dedup]: ../../../../src/Hexalith.Memories.Server/Activities/Ingestion/SaveDedupKeyActivity.cs#L21-L85
[source]: ../../../../src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs#L498-L599
[flight]: ../../../../src/Hexalith.Memories.Server/Ingestion/RedisIngestionWorkflowInFlightRegistry.cs#L12-L48
[authority]: ../../../../src/Hexalith.Memories.Server/Ingestion/UnitOwnershipAuthority.cs#L63-L106
[ownership]: ../../../../src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs#L10-L160
[bytes]: ../../../../src/Hexalith.Memories.Server/Ingestion/DaprWorkflowPayloadStore.cs#L92-L179
[workflow]: ../../../../docs/dev/ingestion-workflow-determinism.md#L3-L51
[ledger]: ../../../../src/Hexalith.Memories.Server/Ingestion/WorkflowPayloadLedger.cs#L10-L124
[failed]: ../../../../src/Hexalith.Memories.Server/Activities/Ingestion/PersistFailedUnitActivity.cs#L172-L185
[claims]: ../../../../src/Hexalith.Memories.Server/Ingestion/FailedUnitsRegistry.cs#L25-L124
[queue]: ../../../../src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs#L28-L32
[grants]: ../../../../src/Hexalith.Memories.Server/NaturalLanguage/RetryBackpressureStore.cs#L171-L206
[history]: ../../../../src/Hexalith.Memories.Server/NaturalLanguage/RetryWorkflowHistory.cs#L11-L22
[binding]: ../../../../src/Hexalith.Memories.Server/DerivedStores/RedisDerivedStoreService.cs#L963-L978
[migration]: ../../../../src/Hexalith.Memories.Server/Migration/RedisNaturalLanguageNamespaceMigrator.cs#L47-L88
[ad16]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L219-L233
[compensate]: ../../../../src/Hexalith.Memories.Server/Ingestion/RedisProjectionFence.cs#L121-L175
[discovery]: ../../../../src/Hexalith.Memories.Server/Cases/CaseService.cs#L765-L862
[erase]: ../../../../src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs#L65-L208
[closecase]: ../../../../src/Hexalith.Memories.Server/Activities/Cases/DeleteCaseProjectionActivity.cs#L36-L63
[purge]: ../../../../src/Hexalith.Memories.Server/Activities/Tenants/DeleteTenantDataKeysActivity.cs#L99-L135
[tenantpurge]: ../../../../src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs#L169-L195
[ledgerpurge]: ../../../../src/Hexalith.Memories.Server/Ingestion/WorkflowPayloadLedger.cs#L49-L112
[tenanttests]: ../../../../tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantIngestionLifecycleIntegrationTests.cs#L39-L118
[casetests]: ../../../../tests/Hexalith.Memories.IntegrationTests/Indexing/CaseProducerErasureIntegrationTests.cs#L55-L201
[capacity]: ../../../../docs/operations/capacity-planning.md#L124-L160
[ad23]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L298-L320
[retention]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L2480-L2484
[registry]: ../../../../src/Hexalith.Memories.EventStore/Keys/KeyFamilyRegistry.cs#L19-L44
[codec]: ../../../../src/Hexalith.Memories.EventStore/Keys/ProjectionDocumentKey.cs#L10-L51
[addresses]: ../../../../src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs#L118-L160
[chunk]: ../../../../tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs#L39-L50
[keyscheck]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L762
[s16]: tickets/tickets.toml#L511-L515
[s20]: tickets/tickets.toml#L563-L567
[s49]: tickets/tickets.toml#L420-L424
[s56]: tickets/tickets.toml#L654-L658
[tickets]: tickets/tickets.toml
[ad2]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L107-L113
[restore]: ../../../../src/Hexalith.Memories.Server/Activities/Restore/RestoreDataPlaneActivity.cs#L173-L327
[restoretests]: ../../../../tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.cs#L55-L199
[restoreguide]: ../../../../docs/operations/backup-restore.md#L400-L414
[epic]: epic-keep-tenant-memory-durable-and-isolated.md#L55-L57
[catalog]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L1218-L1230
[platform]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L1195-L1205
[host]: ../../../../src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs#L109-L144
[proof]: ../../../../src/Hexalith.Memories.Server/EventStoreIntegration/MemoryUnitStreamReadProofSource.cs#L14-L38
[routes]: ../../../../docs/operations/route-surface.md#L36-L48
[receipts]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3181-L3190
[hostcheck]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L784
[ad14]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L203-L211
[lostclaim]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3045
[gates]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3192-L3201
[prereq7]: tickets/story-compose-collision-safe-keys-through-a-registered-codec-famil-plan.md#L6
[prereq9]: tickets/story-admit-internal-calls-only-with-allowlist-grant-and-active-st-plan.md#L6
[exit]: ../../sprint-change-proposal-2026-12-20-story-34-3.md#L214-L225
[esroute]: https://github.com/Hexalith/Hexalith.EventStore/blob/2a92ab873a0027247320ec2070e5d2be1b3450d9/src/Hexalith.EventStore.ServiceDefaults/Routing/DaprRouteCatalogStateStore.cs#L19-L45
[platformroute]: https://github.com/Hexalith/Hexalith.Platform/blob/78ac9f1a3b7b5f1a476ebda0684ce39160fad1fd/src/Hexalith.Platform.Composition/PlatformRoutingCatalogBootstrap.cs#L112-L121
[family]: ../../../../src/Hexalith.Memories.EventStore/Keys/KeyFamily.cs#L32-L63
[graphio]: ../../../../src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs#L130-L160
[sourcefence]: ../../../../src/Hexalith.Memories.Server/Ingestion/WorkflowPayloadLedger.cs#L77-L110
[reset]: ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md#L306
[group1]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L761-L773
[group2]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L774-L777
[group3]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L778-L783
[group4]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L784-L793
[negatives]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L1109-L1126
[matrix]: ../../sprint-change-proposal-2026-12-20-story-34-3.md#L198-L212
