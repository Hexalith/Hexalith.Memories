---
title: 'Accept V1 ingestion at EventStore first'
type: feature
ticket: 1
created: '2026-12-06'
status: built
baseline_revision: '02360271243c9dd239d8af6b413adc817df84b23'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 1
context:
  - _bmad/custom/story-scope-guard.md
  - _bmad/custom/story-phase-ledger.md
  - _bmad/custom/epic-ac-verification.md
  - _bmad/custom/remediation-runtime-checklist.md
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
  - docs/dev/ingestion-workflow-determinism.md
  - docs/operations/route-surface.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R3, R19, FR13, FR75, AD-2, AD-4, AD-5, AD-12.

**Problem:** `POST /api/v1/ingest` and `POST /api/v1/ingest/url` schedule Dapr `IngestionWorkflow` directly without accepting an authoritative domain mutation in `Hexalith.EventStore`, and `UrlIngestionRequest` lacks an optional retry token. Concurrent retries, process restarts, timeouts, and scheduling failures can duplicate memory units or lose operation identity.

**Approach:** Route V1 file and dedicated URL ingestion through an EventStore-first acceptance boundary scoped ordinally by `(tenant, case, operation, idempotencyToken)` before projection scheduling starts, expose a registered optional retry token on `UrlIngestionRequest`, distinguish confirmed acceptance, rejection, uncertain acceptance, and accepted-but-unscheduled recovery, and refuse unauthorized requests before any acceptance, content access, reservation, or scheduling side effect.

**Maintainer decisions (2026-12-06):**
- **V1 HTTP wire contract (Option 1A):** Normal accepted + scheduled responses return `202 Accepted` (`Location: /api/v1/ingest/{instanceId}`) with typed registered `IngestionAcceptedResponse(InstanceId, MemoryUnitId, OperationId)` for `POST /api/v1/ingest` and `UrlIngestionResponse` populating `MemoryUnitId` plus additive optional `OperationId` for `POST /api/v1/ingest/url`. Rejections return `409` (`INGESTION_IDEMPOTENCY_CONFLICT`) or `422` (`INGESTION_COMMAND_REJECTED`) with `ErrorResponse` and zero scheduling. Uncertain acceptance after timeout returns `503` + `Retry-After` + `ErrorResponse("INGESTION_ACCEPTANCE_UNCERTAIN", ...)` and zero scheduling. Durable acceptance followed by scheduling failure returns `503` + `Retry-After` + headers `X-Memories-Memory-Unit-Id` and `X-Memories-Operation-Id` + `ErrorResponse("INGESTION_SCHEDULING_PENDING_RECOVERY", ...)` without rolling back EventStore, preserving `202` as strictly "accepted and scheduled" for existing V1 callers.
- **Case-scope validation (Option 2A):** Keep authenticated tenant-claim authorization (`TenantAuthorizationEndpointFilter` -> `401`/`403 TENANT_FORBIDDEN` before acceptance, content access, reservation, or scheduling), active-tenant guard, `PayloadReference.TenantId == input.TenantId` enforcement, and ordinal `(tenant, case, operation, token)` isolation without adding a Redis `CaseService.GetCaseAsync` lookup in Story 34.1. Full internal/case grant admission stays in Stories `34.8`–`34.9`.

## Boundaries & Constraints

**Always:**
- R3 / AD-2: Confirm durable EventStore acceptance before scheduling `IngestionWorkflow`; never roll back an EventStore commit on scheduling failure.
- R19 / AD-4: Scope V1 idempotency ordinally by `(tenantId, caseId, operationScope, idempotencyToken)` with no case folding or Unicode normalization; keep raw content bytes out of EventStore command payloads and durable workflow history; bound `IdempotencyToken` (<= 200 chars, no control chars); use a fresh per-attempt opaque acquisition token with atomic compare-and-delete on Redis preflight reservation cleanup.
- AD-5: Authorize authenticated principals before acceptance, content access, reservation, or scheduling without disclosing another scope's operation; derive EventStore command `actorId` from the authenticated principal rather than caller-supplied `IngestedBy`.
- AD-12: Register every new/modified V1 contract type, field, and public error code in `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` with explicit-null (`presence: "always"`) additive semantics and preserve backwards compatibility for V1 callers omitting `IdempotencyToken`.

**Never:**
- Never reach into Story `34.2` (CloudEvent duplicate suppression / `source` validation), `34.3` (revision-tuple write fencing / `AuthoritativeEventStreamReader`), `34.4` (three-axis projection completion coordinator), `34.7` (AD-23 general key codec registry), `34.8` / `34.9` (operator artifact / internal-call grants), `34.12` (tenant content store), `34.15` (CloudEvent preflight key family), `34.27` (normalized `iss|sub` `ingested_by`), `34.34` (explicit-null migration on prior V1 types), `34.36` (canonical ULID issuance across all paths), or `34.40` (telemetry catalogue).
- Never bypass `IIngestionWorkflowScheduler` or break `IngestionWorkflow` replay determinism (`docs/dev/ingestion-workflow-determinism.md`).
- Never add new CLI/MCP tools (`Hexalith.Memories.Cli` / `Mcp` are frozen compatibility surfaces; only keep `ErrorMessageCatalog.cs` in sync with new Server `ErrorResponse` codes so `ErrorCatalogDriftTests` stays green).
- Never add `/process` to `Hexalith.Memories.Server` or change existing `/api/v1/*` route paths.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| R3, R19 | Authorized V1 file or URL ingest with `IdempotencyToken` (first call, concurrent repeat, and post-restart retry) | Same authenticated tenant, case, operation (`ingest-file`, `ingest-refresh`, or `ingest-url`), and `IdempotencyToken` | Exactly one durable `AcceptMemoryUnitIngestionCommand` mutation in EventStore producing the same `memoryUnitId` and `operationId`; `IngestionWorkflow` scheduled only after confirmed acceptance | No error; returns `202 Accepted` with the same `instanceId`/`memoryUnitId` and `operationId` |
| R19 | Dedicated URL request with and without optional retry token | `POST /api/v1/ingest/url` with `idempotencyToken` populated vs omitted/null | Populated token enters the same EventStore-first acceptance protocol; omitted token retains V1 compatibility with a fresh unit/operation identity | Invalid token (>200 chars or control chars) returns `400 INVALID_INPUT` before acceptance |
| R3 | EventStore rejection vs uncertain acceptance after timeout | EventStore returns domain rejection (`422`) or idempotency conflict (`409`), vs timeout / unreachable / unknown idempotency outcome | Responses clearly distinguish rejection from uncertain acceptance; zero projection scheduling on either; retry with same token reconciles original identity once EventStore confirms | Rejection returns `422` / `409`; uncertain returns `503` + `Retry-After`; owned preflight reservation released atomically |
| R3 | Durable acceptance followed by scheduling failure, then caller retry | EventStore confirms acceptance, then `IIngestionWorkflowScheduler.ScheduleAsync` throws a transient scheduling failure; caller retries with same token | First call preserves EventStore commit (no rollback), releases owned preflight reservation, and returns `503` + `Retry-After` + `X-Memories-Memory-Unit-Id` / `X-Memories-Operation-Id` + `ErrorResponse("INGESTION_SCHEDULING_PENDING_RECOVERY", ...)`; retry confirms existing operation without a second mutation and resumes scheduling | Retry succeeds with `202 Accepted` and the original `memoryUnitId` + `operationId` |
| R19 | Cross-scope token reuse and unauthorized access | Matching `IdempotencyToken` across different authorized tenants, cases, or operations; unauthenticated or wrong-tenant/unauthorized principal | Distinct scopes yield distinct `memoryUnitId` and `operationId`; unauthorized callers fail before EventStore acceptance, content access/claim-check, Redis reservation, or scheduling | `401` / `403 TENANT_FORBIDDEN` with zero side effects and zero cross-scope disclosure |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Contracts/V1/UrlIngestionRequest.cs` (L9–28) & `UrlIngestionResponse.cs` (L13–17) & `IngestionInput.cs` (L71) & `IngestionResult.cs` (L14–26 precedent) & `MemoriesJsonContext.cs` (L77, L131–132) — V1 ingestion transport DTOs; add `IdempotencyToken` to `UrlIngestionRequest`, add typed `IngestionAcceptedResponse(InstanceId, MemoryUnitId, OperationId)`, and add `public string? OperationId { get; init; }` as a property on `UrlIngestionResponse` **outside** its 4-parameter primary constructor (matching `IngestionResult.cs:24-25` so binary compatibility and 4-tuple `Deconstruct` stay intact); register `IngestionAcceptedResponse` in `MemoriesJsonContext`.
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` & `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs` (L33–52) & `PublicV1ErrorCodes.cs` — Story 34.33 wire guard; observe `IngestionAcceptedResponse`, `UrlIngestionRequest`, `UrlIngestionResponse` and reserve their fields, `MetadataField`, `MetadataOrigin`, and the 4 new error codes at `"1.2"` with `presence: "always"`. Every Server `new ErrorResponse(code, ...)` must resolve statically to a compile-time literal.
- `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs` — add matching entries for the 4 new Server `ErrorResponse` codes so `ErrorCatalogDriftTests` passes.
- `src/Hexalith.Memories.EventStore/Domain/` (`Commands/`, `Events/`, `Aggregates/MemoryUnitAggregate.cs`, `States/MemoryUnitAggregateState.cs`, `Results/MemoriesDomainResult.cs`) & `Routing/MemoriesCatalogDeclarations.cs` (L28–34) & `src/Hexalith.Memories.EventStoreExtensions/MemoriesCatalogAdapters.cs` (L17–23) & `src/Hexalith.Memories.DomainService/MemoriesMemoryUnitAggregateAdapter.cs` (L15–32) — add `AcceptMemoryUnitIngestionCommand` (`"accept-memory-unit-ingestion"`, deterministic payload: NO wall-clock timestamp because `CanonicalIntentPayload.Sha256` hashes full payload, NO raw `ContentBytes` to respect EventStore's 1 MiB limit and AD-4), `MemoryUnitIngestionAcceptedEvent`, `MemoryUnitIngestionConflictRejectionEvent` (`IRejectionEvent`), rejection result support, aggregate/state/adapter handlers, and catalog registration (updating count `6` -> `7` in `MemoriesCatalogTests.cs`, `ProductionCatalogAdapterTests.cs`, and `docs/operations/route-surface.md:144`).
- `src/Hexalith.Memories.Server/EventStoreIntegration/` (`CommandAcceptanceOutcome.cs`, `CommandAcceptanceResult.cs`, `IMemoriesCommandStore.cs`, `EventStoreMemoriesCommandStore.cs`, `InMemoryMemoriesCommandStore.cs`, `MemoryUnitsStatusGatewayClient.cs`, `SingleDomainWorkloadAssertionAdapter.cs`) & `Hosting/MemoriesServerServiceCollectionExtensions.cs` (L99–107, L545–576) — add deterministic `(messageId, idempotencyKey)` acceptance method. Check `response.ResultPayloadOmissionReason == ResultPayloadOmissionReason.InFlight` (never treat `InFlight`/`Pending` as `Accepted`; attempt status reconciliation and otherwise return `Uncertain`). Classify `400`/`401`/`403`/`404`/`422` as `Rejected(isConflict: false)`, non-retryable `409` as `Rejected(isConflict: true)`, and timeouts/`5xx`/retryable `409` (`idempotency_outcome_unknown`, concurrency-conflict) as `Uncertain`. In `TryReconcileStatusAsync`, also catch `InvalidOperationException` and `ArgumentException`. For single-domain `MemoryUnits` status reconciliation, put `SingleDomainWorkloadAssertionAdapter` and `MemoryUnitsStatusGatewayClient` in their own files and create a fresh `HttpClient` from `IHttpClientFactory` per request (never capture an `HttpClient` in a singleton). In `InMemoryMemoriesCommandStore`, use atomic `TryAdd` + `TryGetValue` (never `GetOrAdd` with a side-effecting factory).
- `src/Hexalith.Memories.Server/Ingestion/` (`IngestionAcceptanceIdentity.cs`, `V1IngestionAcceptanceCoordinator.cs`, `IngestDedupReservation.cs`, `DaprIngestionWorkflowScheduler.cs`, `SourceInventoryStore.cs`, `RefreshPublicationStore.cs`) & `Activities/Ingestion/` (`DedupKeyBuilder.cs`, `CheckIdempotencyActivity.cs`) & `Workflows/IngestionWorkflow.cs` & `Endpoints/IngestionEndpoints.cs` —
  - Call `sourceInventory.EnsureAdmissionOpenAsync` BEFORE `acceptanceCoordinator.ExecuteAsync` on BOTH `POST /api/v1/ingest` (non-refresh) and `POST /api/v1/ingest/url`; call `refreshPublication.PrepareAsync` BEFORE `acceptanceCoordinator.ExecuteAsync` on `POST /api/v1/ingest` when `RefreshExistingSource == true` (and in `DaprIngestionWorkflowScheduler.cs`, reuse pre-populated `RefreshIdentityDigest` if present without re-failing) so fenced/stale/mismatched requests return `409 Conflict` BEFORE committing in EventStore.
  - In `SourceInventoryStore.cs` & `DaprIngestionWorkflowScheduler.cs`: allow `("Unscheduled", "Scheduling")` retry transition on the same admitted `WorkflowInstanceId`, and when `AdmitWithOwnershipAsync` encounters an already-completed non-deleted entry matching the exact `WorkflowInstanceId` (`prior.MemoryUnitId == instanceId && prior.State != "Deleted"` and matching scope/token/payload/revision/digest), treat it as idempotent completion returning `instanceId` without throwing `"source-inventory-producer-identity-terminal"` or rescheduling a second workflow.
  - In `IngestDedupReservation.cs` & `V1IngestionAcceptanceCoordinator.cs`: use two-phase lease values (`"{acqToken}|pending|{memoryUnitId}|{operationId}"` before scheduling, atomically promoted via Lua CAS to `"{acqToken}|scheduled|{memoryUnitId}|{operationId}"` ONLY after `ScheduleAsync` succeeds, and atomically compare-and-deleted on failure). Never return `202` on a `"pending"` lease (return `503 INGESTION_SCHEDULING_PENDING_RECOVERY` with accepted headers so `202` strictly means accepted AND scheduled); for tokenless requests with `PreflightDedupEnabled`, check for an already-`"scheduled"` (or legacy plain-id) winner BEFORE committing to EventStore so racing tokenless calls never commit orphaned EventStore mutations or pair `mu-1` with `op-2`.
  - In `DedupKeyBuilder.cs`, `CheckIdempotencyActivity.cs`, `IngestionWorkflow.cs`, `RefreshPublicationStore.cs`: scope workflow token dedup keys by operation (`ingest-file` preserves `dedup:{tenant}:{case}:tok:{hash}`; `ingest-url` uses `dedup:{tenant}:{case}:tok:ingest-url:{hash}`; `ingest-refresh` uses `dedup:{tenant}:{case}:tok:ingest-refresh:{hash}`) so matching tokens across different operations in the same `(tenant, case)` are never suppressed in workflow projection.
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs` (L91–96) — update lexical assertions cleanly while keeping all capture-before-claim-check and start-inventory invariants intact.
- `tests/Hexalith.Memories.Server.Tests/Endpoints/` (`IngestionEndpointE2ETests.cs`, `V1IngestionEventStoreAcceptanceTests.cs`, `RecordingCommandStore.cs` in its own file), `Authentication/ServerEndpointAuthorizationTests.cs`, `Hosting/MemoriesGatewayCompositionTests.cs`, `Ingestion/IngestDedupReservationTests.cs`, `Activities/Ingestion/DedupKeyBuilderTests.cs`, `Activities/Ingestion/CheckIdempotencyActivityTests.cs`, `tests/Hexalith.Memories.IntegrationTests/Ingestion/RefreshPublicationIntegrationTests.cs` — single type per `.cs` file, XML docs on all public/protected/internal members.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Memories.Contracts/V1/UrlIngestionRequest.cs`, `UrlIngestionResponse.cs`, `IngestionAcceptedResponse.cs` (new), `MemoriesJsonContext.cs`, `WireContractRegister.json`, `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`, `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs`, and `docs/operations/route-surface.md` — add optional `IdempotencyToken` to `UrlIngestionRequest`, add `IngestionAcceptedResponse(InstanceId, MemoryUnitId, OperationId)`, add `public string? OperationId { get; init; }` as an init-only property on `UrlIngestionResponse` preserving its 4-param primary constructor and 4-tuple `Deconstruct`, register all new wire types/fields/codes (`"1.2"`, `presence: "always"`), synchronize CLI catalog, and update `docs/operations/route-surface.md:144` from six to seven DomainService commands — satisfies AD-12, AC 2, and doc sync.
- [x] `src/Hexalith.Memories.EventStore/Domain/Commands/AcceptMemoryUnitIngestionCommand.cs`, `Domain/Events/MemoryUnitIngestionAcceptedEvent.cs`, `Domain/Events/MemoryUnitIngestionConflictRejectionEvent.cs`, `Domain/Results/MemoriesDomainResult.cs`, `Domain/Aggregates/MemoryUnitAggregate.cs`, `Domain/States/MemoryUnitAggregateState.cs`, `Routing/MemoriesCatalogDeclarations.cs`, `src/Hexalith.Memories.EventStoreExtensions/MemoriesCatalogAdapters.cs`, and `src/Hexalith.Memories.DomainService/MemoriesMemoryUnitAggregateAdapter.cs` — implement deterministic content-free/timestamp-free ingestion acceptance command/event, idempotent no-op on exact repeat, domain rejection on conflicting reuse/deleted/annotated unit, and 7th catalog/adapter enrollment — establishes EventStore as domain mutation truth (AD-2 / AC 1).
- [x] `src/Hexalith.Memories.Server/EventStoreIntegration/CommandAcceptanceOutcome.cs`, `CommandAcceptanceResult.cs`, `IMemoriesCommandStore.cs`, `EventStoreMemoriesCommandStore.cs`, `InMemoryMemoriesCommandStore.cs`, `MemoryUnitsStatusGatewayClient.cs` (new), `SingleDomainWorkloadAssertionAdapter.cs` (new), and `Hosting/MemoriesServerServiceCollectionExtensions.cs` — implement deterministic `(messageId, idempotencyKey)` acceptance classifying `ResultPayloadOmissionReason.InFlight` as `Uncertain` (unless status reconciliation confirms `EventsStored`/`EventsPublished`/`Completed` or `IsRejected`), classifying `400`/`401`/`403`/`404`/`422` as `Rejected(isConflict: false)`, catching `InvalidOperationException`/`ArgumentException` in status reconciliation, creating fresh `HttpClient` instances via `IHttpClientFactory` in `MemoryUnitsStatusGatewayClient`, and using atomic `TryAdd` + `TryGetValue` in `InMemoryMemoriesCommandStore` — satisfies AC 1 & AC 3.
- [x] `src/Hexalith.Memories.Server/Ingestion/IngestionAcceptanceIdentity.cs` (new), `V1IngestionAcceptanceCoordinator.cs` (new, with constructor XML doc), `IngestDedupReservation.cs`, `DaprIngestionWorkflowScheduler.cs`, `SourceInventoryStore.cs`, `RefreshPublicationStore.cs`, `Activities/Ingestion/DedupKeyBuilder.cs`, `Activities/Ingestion/CheckIdempotencyActivity.cs`, `Workflows/IngestionWorkflow.cs`, and `Endpoints/IngestionEndpoints.cs` — enforce pre-EventStore admission/refresh fence checks on both `/api/v1/ingest` and `/api/v1/ingest/url`; implement two-phase `pending` -> CAS `scheduled` preflight lease with fresh opaque acquisition token (zero premature `202` on `pending`, zero orphaned tokenless EventStore commits); allow `("Unscheduled", "Scheduling")` retry and idempotent already-completed reconciliation in `SourceInventoryStore` + `DaprIngestionWorkflowScheduler`; scope workflow token dedup keys by operation scope across `DedupKeyBuilder`, `CheckIdempotencyActivity`, `IngestionWorkflow`, and `RefreshPublicationStore` — satisfies AC 1–AC 5 and Remediation Runtime Checklist Category 3.
- [x] `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterTests.cs`, `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs`, `MemoriesCatalogTests.cs`, `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs`, `ProductionCatalogAdapterTests.cs`, `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs`, `Endpoints/IngestionEndpointE2ETests.cs`, `Endpoints/RecordingCommandStore.cs` (new), `Endpoints/V1IngestionEventStoreAcceptanceTests.cs` (new), `Authentication/ServerEndpointAuthorizationTests.cs`, `Hosting/MemoriesGatewayCompositionTests.cs`, `Ingestion/IngestDedupReservationTests.cs`, `Activities/Ingestion/DedupKeyBuilderTests.cs`, `Activities/Ingestion/CheckIdempotencyActivityTests.cs`, `Serialization/UrlAndDirectoryIngestionSerializationTests.cs`, and `tests/Hexalith.Memories.IntegrationTests/Ingestion/RefreshPublicationIntegrationTests.cs` — cover every I/O matrix row AND every Pass 1 review scenario: `InFlight` non-acceptance, `401`/`403`/`404` rejection & status-client exception fallback, real `DaprIngestionWorkflowScheduler` + `SourceInventoryStore` completed-retry & `"Unscheduled"`-retry recovery, workflow-level operation-scoped token isolation (`CheckIdempotencyActivity` + `DedupKeyBuilder`), tokenless vs same-token `pending`/`scheduled` `DuplicateInFlight` race safety, pre-EventStore fenced URL & stale refresh `409` with zero EventStore calls, `UrlIngestionResponse` 4-param constructor & 4-tuple `Deconstruct` compatibility, and authenticated cross-tenant negative evidence.

**Acceptance Criteria:**
- R3, R19: WHEN an authorized caller repeats a V1 file or URL ingestion request with the same `(tenant, case, operation, idempotencyToken)` concurrently or after process restart, the system shall produce one durable EventStore mutation with identical `memoryUnitId` and `operationId`, and schedule `IngestionWorkflow` only after confirmed EventStore acceptance.
- R19: WHEN `POST /api/v1/ingest/url` supplies the registered optional `idempotencyToken` field, the system shall execute the same EventStore-first acceptance protocol; WHEN omitted or null, the system shall preserve V1 compatibility.
- R3: WHEN EventStore rejects a command vs times out / yields an uncertain outcome, the system shall return distinct responses, schedule zero workflows until acceptance is confirmed, and reconcile the original `(memoryUnitId, operationId)` upon retry.
- R3: WHEN EventStore confirms durable acceptance and workflow scheduling fails, the system shall not roll back the EventStore mutation, shall release only its own fresh preflight acquisition token, shall report pending recovery accurately, and upon retry shall resume scheduling for the accepted operation without a second mutation.
- R19: WHEN matching `IdempotencyToken` values are submitted under different authorized tenants, cases, or operations, the system shall produce distinct identities; WHEN an unauthenticated or unauthorized principal calls either endpoint, the system shall refuse before EventStore acceptance, content access, reservation, or scheduling without revealing another scope's operation.

## Design Notes

- **Deterministic identity without an auxiliary mutable store:** For non-empty `IdempotencyToken`, encode `(tenantId, caseId, operationScope, idempotencyToken)` using explicit UTF-8 byte-length prefixes (`"{len}:{value}|..."`, ordinal, no normalization) and domain-separated SHA-256 digests to derive:
  - `memoryUnitId`: `ownershipConfiguration.QualifyUnitId(new Guid(unitDigest[..16]).ToString())` (matches existing GUID / `owned-{gen}-{guid}` format and EventStore `AggregateId` grammar).
  - `operationId` (`MessageId`): `"ing-" + Convert.ToHexStringLower(opDigest[..16])` (36 chars, valid `MessageIdGrammar`, never starts with `"wrk-"`).
  - `idempotencyKey`: `"v1ing-" + Convert.ToHexStringLower(keyDigest[..16])` (valid EventStore `IdempotencyKey`, never starts with `"wrk-"`).
  Without `IdempotencyToken`, issue fresh `ownershipConfiguration.NewUnitId()` and fresh monotonic ULID `operationId`, with `idempotencyKey = null`.
- **Deterministic command payload:** `AcceptMemoryUnitIngestionCommand` carries `(TenantId, CaseId, MemoryUnitId, OperationScope, IdempotencyToken, SourceUri, SourceType, ContentType, IngestedBy, PayloadSha256, PayloadByteLength, CausationId, CorrelationId)` — zero wall-clock timestamps and zero raw `ContentBytes`. EventStore stamps commit timestamps automatically, payload stays tiny (< EventStore 1 MiB limit), and retries hash identically under `CanonicalIntentPayload.Sha256`.
- **Execution order on both `POST /api/v1/ingest` and `POST /api/v1/ingest/url`:**
  1. Auth (`TenantAuthorizationEndpointFilter` -> `401`/`403`) & rate limit.
  2. Request validation (`ValidateIngestionRequest` / `ValidateUrlIngestionRequest`, including `IdempotencyToken` length/control check) & `TenantStatusGuard.ValidateTenantActiveAsync`.
  3. Pre-EventStore admission/refresh fences:
     - For non-refresh `POST /api/v1/ingest` AND `POST /api/v1/ingest/url`: call `sourceInventory.EnsureAdmissionOpenAsync(...)` before EventStore acceptance.
     - For `RefreshExistingSource = true`: call `refreshPublication.PrepareAsync(input, ...)` before EventStore acceptance (attaching `RefreshIdentityDigest` on `input`; `DaprIngestionWorkflowScheduler` skips redundant `PrepareAsync` when `RefreshIdentityDigest` is already prepared, keeping determinism guard assertions intact) so stale/mismatched/fenced refreshes return `409 Conflict` without committing in EventStore.
  4. Tokenless preflight short-circuit (only when `IdempotencyToken` is absent, `PreflightDedupEnabled == true`, and `!RefreshExistingSource`): read Redis preflight entry first; ONLY if an already-`"scheduled"` (or legacy plain-id) winner exists, return `202 Accepted` with that winner's exact `(memoryUnitId, operationId)` without committing an orphaned EventStore mutation.
  5. Derive `(memoryUnitId, operationId, idempotencyKey)` and submit `AcceptMemoryUnitIngestionCommand` to EventStore (`IMemoriesCommandStore.AcceptIdempotentAsync`).
     - If `ResultPayloadOmissionReason == ResultPayloadOmissionReason.InFlight`: try single-domain `MemoryUnits` status reconciliation; if not confirmed `EventsStored`/`EventsPublished`/`Completed` (or `IsRejected`), return `Uncertain` (`503 INGESTION_ACCEPTANCE_UNCERTAIN`), NEVER `Accepted`.
     - `Rejected` (`400`/`401`/`403`/`404`/`422` -> `422 INGESTION_COMMAND_REJECTED`; non-retryable `409` -> `409 INGESTION_IDEMPOTENCY_CONFLICT`) -> zero reservation/scheduling.
     - `Uncertain` (`gateway-timeout`/`gateway-unreachable`/`5xx`/retryable `409` / `InFlight`) -> `503` + `Retry-After` + `INGESTION_ACCEPTANCE_UNCERTAIN`, zero reservation/scheduling.
  6. Only after confirmed `Accepted`: optional two-phase Redis preflight reservation (`IngestDedupReservation` storing `"{freshAcquisitionToken}|pending|{memoryUnitId}|{operationId}"`):
     - If `DuplicateInFlight` returns a `"scheduled"` (or legacy plain-id) winner matching this scope -> return `202 Accepted` with that confirmed winner's `(memoryUnitId, operationId)` without rescheduling.
     - If `DuplicateInFlight` returns a `"pending"` (unscheduled) lease -> NEVER return `202`; return `503` + `Retry-After` + `X-Memories-Memory-Unit-Id` / `X-Memories-Operation-Id` + `INGESTION_SCHEDULING_PENDING_RECOVERY`.
     - Otherwise call `workflowScheduler.ScheduleAsync(memoryUnitId, input, ...)`:
       - `SourceInventoryStore` allows `("Unscheduled", "Scheduling")` retry transition on the same admitted `WorkflowInstanceId` and returns already-completed (without throwing `"source-inventory-producer-identity-terminal"`) when `prior.MemoryUnitId == instanceId && prior.State != "Deleted"` and scope/intent matches.
       - On `ScheduleAsync` success -> atomically promote owned lease via Lua CAS from `"{acqToken}|pending|..."` to `"{acqToken}|scheduled|..."` and return `202 Accepted`.
       - On known source-inventory/refresh conflict -> release owned `pending` lease and rethrow (`409`).
       - On any other transient failure -> release ONLY the owned `"{acqToken}|pending|..."` lease via Lua CAS, NEVER roll back EventStore, and return `503` + `Retry-After` + `X-Memories-Memory-Unit-Id` / `X-Memories-Operation-Id` + `ErrorResponse("INGESTION_SCHEDULING_PENDING_RECOVERY", ...)`.
- **Operation-scoped workflow dedup keys:** Extend `DedupKeyBuilder.BuildTokenKey(tenantId, caseId, operationScope, idempotencyToken)` so `ingest-file` retains `dedup:{tenant}:{case}:tok:{hash}`, `ingest-url` uses `dedup:{tenant}:{case}:tok:ingest-url:{hash}`, and `ingest-refresh` uses `dedup:{tenant}:{case}:tok:ingest-refresh:{hash}` across `CheckIdempotencyActivity`, `IngestionWorkflow`, and `RefreshPublicationStore`.
- **Binary-compatible V1 DTO evolution & coding standards:** Add `OperationId` on `UrlIngestionResponse` as `public string? OperationId { get; init; }` outside the 4-param primary constructor; keep one C# type per `.cs` file (`MemoryUnitsStatusGatewayClient.cs`, `SingleDomainWorkloadAssertionAdapter.cs`, `RecordingCommandStore.cs`); create fresh `HttpClient` per status query via `IHttpClientFactory`; add XML doc to `V1IngestionAcceptanceCoordinator` constructor; use atomic `TryAdd` + `TryGetValue` in `InMemoryMemoriesCommandStore`.
- **Shared coordinator over duplication:** Consolidate the EventStore acceptance + scheduling + recovery logic into `V1IngestionAcceptanceCoordinator` rather than duplicating the state machine across `POST /api/v1/ingest` and `POST /api/v1/ingest/url`.

## Verification

**Commands:**
- Native xUnit baseline & post-phase discovery (exact comparable `Test method:` unit):
  `dotnet build <TestProj> --configuration Release -m:1 --nologo -v minimal && dotnet exec <TestProjDir>/bin/Release/net11.0/<Assembly>.dll -list full -noLogo | rg -c "^    Test method:"`
- Targeted lane verification (Release):
  - `dotnet test --project tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --configuration Release`
  - `dotnet test --project tests/Hexalith.Memories.EventStore.Tests/Hexalith.Memories.EventStore.Tests.csproj --configuration Release`
  - `dotnet test --project tests/Hexalith.Memories.DomainService.Tests/Hexalith.Memories.DomainService.Tests.csproj --configuration Release`
  - `dotnet test --project tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj --configuration Release`
  - `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Endpoints.IngestionEndpointE2ETests -class Hexalith.Memories.Server.Tests.Endpoints.V1IngestionEventStoreAcceptanceTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Architecture.IngestionWorkflowDeterminismGuardTests -class Hexalith.Memories.Server.Tests.Hosting.MemoriesGatewayCompositionTests -class Hexalith.Memories.Server.Tests.Deployment.RouteSurfaceContractTests`
- Governance gates before review and done:
  - `python3 tools/check-story-file-scope.py --story-key 34-1-accept-v1-ingestion-at-eventstore-first --changed-files0-file <cumulative-nul-paths>`
  - `python3 tools/check-story-review-readiness.py --story-key 34-1-accept-v1-ingestion-at-eventstore-first --changed-files0-file <cumulative-nul-paths>`
  - `python3 tools/check-tenant-isolation-evidence.py --story-key 34-1-accept-v1-ingestion-at-eventstore-first --changed-files0-file <cumulative-nul-paths>`

## Implementation Notes

- **Contracts & Wire Register (`1.2`):** Added `UrlIngestionRequest.IdempotencyToken`, additive `UrlIngestionResponse.OperationId { get; init; }` outside the 4-param primary constructor (preserving binary & 4-tuple `Deconstruct` compatibility), and `IngestionAcceptedResponse(InstanceId, MemoryUnitId, OperationId)`, registered source-gen metadata in `MemoriesJsonContext`, reserved all new V1 roots (`IngestionAcceptedResponse`, `MetadataField`, `UrlIngestionRequest`, `UrlIngestionResponse`), `MetadataOrigin`, and the 4 new error codes (`INGESTION_ACCEPTANCE_UNCERTAIN`, `INGESTION_COMMAND_REJECTED`, `INGESTION_IDEMPOTENCY_CONFLICT`, `INGESTION_SCHEDULING_PENDING_RECOVERY`) in `WireContractRegister.json` (`introducedIn: "1.2"`, `presence: "always"`), synchronized `ErrorMessageCatalog.cs`, and updated `docs/operations/route-surface.md:144` from six to seven commands.
- **EventStore Domain & DomainService:** Added `AcceptMemoryUnitIngestionCommand` (`"accept-memory-unit-ingestion"`, deterministic payload with zero wall-clock timestamps and zero raw `ContentBytes`), `MemoryUnitIngestionAcceptedEvent`, `MemoryUnitIngestionConflictRejectionEvent` (`IRejectionEvent`), rejection support in `MemoriesDomainResult`, pure `MemoryUnitAggregate.Handle` + `MemoryUnitAggregateState.Apply`, `MemoriesMemoryUnitAggregateAdapter.Handle`, and 7th command/adapter enrollment in `MemoriesCatalogDeclarations` and `MemoriesCatalogAdapters`.
- **EventStore Gateway Integration:** Added `CommandAcceptanceOutcome`, `CommandAcceptanceResult`, default-implemented `IMemoriesCommandStore.AcceptIdempotentAsync`, deterministic classification in `EventStoreMemoriesCommandStore` (`ResultPayloadOmissionReason.InFlight` reconciled via single-domain `MemoryUnitsStatusGatewayClient` using per-call `IHttpClientFactory` + `SingleDomainWorkloadAssertionAdapter` or classified `Uncertain`, never blind `Accepted`; `400`/`401`/`403`/`404`/`422` classified `Rejected(isConflict: false)`; non-retryable `409` classified `Rejected(isConflict: true)`; retryable `409` including `/concurrency-conflict`, `Retry-After`, and `idempotency_outcome_unknown` reconciled or classified `Uncertain`; status reconciliation catching `InvalidOperationException`/`ArgumentException`), and atomic `TryAdd`+`TryGetValue` semantics in `InMemoryMemoriesCommandStore`.
- **V1 EventStore-First Acceptance, Two-Phase Preflight, Inventory Recovery & Operation-Scoped Workflow Dedup:** Added `IngestionAcceptanceIdentity` (ordinal UTF-8 byte-length-prefixed `(tenantId, caseId, operationScope, idempotencyToken)` derivation without case folding/Unicode normalization, shared token validation on both `/api/v1/ingest` and `/api/v1/ingest/url`, and principal-derived `actorId`), two-phase `IngestDedupReservation` (`"{acqToken}|pending|{memoryUnitId}|{operationId}"` with bounded `<= 30s` pending TTL, Lua CAS promotion to `"{acqToken}|scheduled|{memoryUnitId}|{operationId}"` with full `PreflightDedupTtl`, best-effort release if promotion returns `false` or on `OperationCanceledException` from `ScheduleAsync`, and atomic compare-and-delete on failure), strictly read-only `RefreshPublicationStore.ValidateBeforeAcceptanceAsync` + `SourceInventoryStore.EnsureAdmissionOpenAsync` before EventStore acceptance (mutating `PrepareAsync` stays inside `DaprIngestionWorkflowScheduler` after EventStore confirmation), guarded `("Unscheduled", "Scheduling")` transitions and idempotent `State == "Completed"` admission reconciliation in `SourceInventoryStore` + `DaprIngestionWorkflowScheduler`, tokenless URL AC 2 compatibility when `PreflightDedupEnabled = true`, and operation-scoped workflow token keys across `DedupKeyBuilder`, `CheckIdempotencyActivity`, `IngestionWorkflow`, and `RefreshPublicationStore`.

## Plan Change Log

- **2026-12-06, Review Loop 1 (`in-review` → `in-progress`, `bad_plan` loopback):**
  - **Triggering findings (Pass 1 Quick review, 7 high / 3 medium):** (1) `EventStoreMemoriesCommandStore` treated `ResultPayloadOmissionReason.InFlight` (`Pending`) as confirmed `Accepted`; (2) real `DaprIngestionWorkflowScheduler` + `SourceInventoryStore` threw `"source-inventory-producer-identity-terminal"` on completed post-restart retries and `"source-inventory-scheduling-conflict"` on `"Unscheduled"` retries; (3) workflow-level `CheckIdempotencyActivity` / `SaveDedupKeyActivity` / `DedupKeyBuilder` omitted `operationScope`, suppressing cross-operation matching tokens; (4) `DuplicateInFlight` could commit orphaned tokenless EventStore mutations or return `202` before scheduling succeeded on same-token races; (5) URL fenced admission and file refresh `PrepareAsync` ran after EventStore commit; (6) `UrlIngestionResponse` primary constructor expansion broke binary/4-tuple deconstruction compatibility; (7) `401`/`403`/`404` EventStore errors were misclassified as `Uncertain` and `TryReconcileStatusAsync` leaked `InvalidOperationException`/`ArgumentException`; (8) `InMemoryMemoriesCommandStore` used non-atomic `GetOrAdd`; (9) singleton `HttpClient` capture, multi-type `.cs` files, and missing constructor XML doc; (10) stale six-command prose in `docs/operations/route-surface.md:144` and missing `### File List Exclusions`.
  - **Amended:** Expanded `## Code Map`, `## Tasks & Acceptance`, `## Design Notes`, and `## File Scope` to cover all 10 root causes and added `### File List Exclusions`. Reverted the 38 Pass 1 code/test files before clean re-derivation. `<frozen-after-approval>` remained untouched.
  - **Known-bad states avoided:** Scheduling or returning `202` on `InFlight` or unscheduled `pending` leases; permanently trapping completed or `"Unscheduled"` retries in `503`; workflow-level cross-operation token suppression; EventStore mutation before `409` admission/refresh refusal; breaking `UrlIngestionResponse` 4-param constructor/`Deconstruct`; capturing `HttpClient` in a singleton.
  - **KEEP instructions:** Preserve the `WireContractRegister.json` v1.2 structure & guard roots (`IngestionAcceptedResponse`, `UrlIngestionRequest`, `UrlIngestionResponse`, `MetadataField`, `MetadataOrigin`, 4 error codes), deterministic content-free/timestamp-free `AcceptMemoryUnitIngestionCommand`, `MemoryUnitAggregate` + `MemoriesDomainResult.Rejection` + 7-command catalog enrollment, `IngestionAcceptanceIdentity` ordinal UTF-8 byte-length-prefixed scope derivation, `IngestDedupReservation` fresh per-attempt opaque acquisition token Lua compare-and-delete, `ErrorMessageCatalog` parity, and `ServerEndpointAuthorizationTests` authenticated cross-tenant negative evidence.

## Review Triage Log

### Quick lens, pass 1 — 2026-12-06

Verdicts: 7 high, 3 medium, 0 low, 0 false, 0 maybe-false. Routed to `bad_plan` loopback (iteration 1); code reverted for clean re-derivation from amended plan.

| Finding | Verdict | Route | Verified evidence and disposition |
|---|---|---|---|
| `EventStoreMemoriesCommandStore` treats `ResultPayloadOmissionReason.InFlight` (`Pending`) as `Accepted` | high | bad_plan | Verified at `SubmitCommandHandler.cs:211-217`: `Pending` returns HTTP `202` with `ResultPayloadOmissionReason.InFlight`. Amended plan to reconcile status or return `Uncertain` when `InFlight`. |
| Real `DaprIngestionWorkflowScheduler` + `SourceInventoryStore` fail completed retries (`source-inventory-producer-identity-terminal`) and `"Unscheduled"` retries (`source-inventory-scheduling-conflict`) | high | bad_plan | Verified at `SourceInventoryStore.cs:39-42,115-118`. Amended plan + File Scope to support `("Unscheduled", "Scheduling")` retry, idempotent completed reconciliation, and real-scheduler tests. |
| Workflow dedup keys (`DedupKeyBuilder.BuildTokenKey` / `CheckIdempotencyActivity` / `IngestionWorkflow`) omit `operationScope` | high | bad_plan | Verified at `CheckIdempotencyActivity.cs:44` and `DedupKeyBuilder.cs:23-24`. Amended plan + File Scope to scope workflow token keys by operation across `DedupKeyBuilder`, `CheckIdempotencyActivity`, `IngestionWorkflow`, and `RefreshPublicationStore`. |
| `DuplicateInFlight` commits orphaned tokenless EventStore mutation with mismatched `(mu-1, op-2)` and returns `202` on same-token races before scheduling finishes | high | bad_plan | Verified at `V1IngestionAcceptanceCoordinator.cs:168-195`. Amended plan to use two-phase `pending` -> CAS `scheduled` preflight lease and pre-EventStore scheduled-winner check for tokenless requests. |
| `POST /api/v1/ingest/url` missing `EnsureAdmissionOpenAsync` and refresh `PrepareAsync` runs after EventStore commit | high | bad_plan | Verified at `IngestionEndpoints.cs` and `DaprIngestionWorkflowScheduler.cs:117-122`. Amended plan to run both checks before `acceptanceCoordinator.ExecuteAsync`. |
| `UrlIngestionResponse` primary constructor expansion breaks 4-param binary/deconstruction compatibility | high | bad_plan | Verified against `IngestionResult.cs:24-25` precedent and AD-12. Amended plan to declare `public string? OperationId { get; init; }` outside the 4-param primary constructor. |
| `EventStoreMemoriesCommandStore` misclassifies `401`/`403`/`404` as `Uncertain` and `TryReconcileStatusAsync` leaks `InvalidOperationException`/`ArgumentException` | high | bad_plan | Verified at `DomainRejectionProblemCatalog.cs:45-47` and `EventStoreGatewayClient.cs:194,296`. Amended plan to classify `400`/`401`/`403`/`404`/`422` as `Rejected` and catch both exceptions in status fallback. |
| `InMemoryMemoriesCommandStore` `GetOrAdd` factory race miscounts mutations and skips conflict checks | medium | bad_plan | Verified at `InMemoryMemoriesCommandStore.cs:61-84`. Amended plan to require atomic `TryAdd` + `TryGetValue`. |
| Singleton-captured `HttpClient`, multi-type `.cs` files (`SingleDomainWorkloadAssertionAdapter`, `RecordingCommandStore`), and missing constructor XML doc | medium | bad_plan | Verified against `hexalith-llm-instructions.md:26-28,177` and `MemoriesServerServiceCollectionExtensions.cs:587-613`. Amended plan + File Scope to use per-call `IHttpClientFactory` in `MemoryUnitsStatusGatewayClient.cs`, separate type files, and add XML docs. |
| `docs/operations/route-surface.md:144` still states six commands and plan lacks machine-readable `### File List Exclusions` | medium | bad_plan | Verified at `docs/operations/route-surface.md:144` and `_bmad/custom/story-phase-ledger.md:118-131`. Added `docs/operations/route-surface.md` to File Scope and added `### File List Exclusions` to plan. |

### Quick lens, pass 2 — 2026-12-06

Verdicts: 6 high, 2 medium, 2 low, 0 false, 0 maybe-false. All 10 verified; zero `intent_gap` or `bad_plan` — routed all 10 to `patch` via the Loop 1 implementer subagent (`65fb64cc-ada7-4174-8ba6-d52d74455a8b`), with full post-patch re-verification and final ledger reconciliation.

| Finding | Verdict | Route | Verified evidence and disposition |
|---|---|---|---|
| `"pending"` preflight lease can wedge retries in `503` for 24h on crash/restart, `PromoteToScheduledAsync == false`, or `OperationCanceledException` from `ScheduleAsync` | high | patch | Verified at `TenantEventRoutingOptions.cs:89` (24h default), `V1IngestionAcceptanceCoordinator.cs:209-270`, and `IngestDedupReservation.cs:183`. Patch to use bounded short pending TTL (<=30s), release pending lease on `PromoteToScheduledAsync == false` and on `OperationCanceledException` from `ScheduleAsync` (returning `503`), and proceed through idempotent `_workflowScheduler.ScheduleAsync` when `DuplicateInFlight` sees `IsScheduled == false` instead of wedging in `503`. |
| `SourceInventoryStore.SetSchedulingAsync` allows `("Unscheduled", "Scheduling")` without checking `!AdmissionClosed`, `State != "Deleted"`, `!TerminalVerified`, `MemoryUnitId is null` | high | patch | Verified at `SourceInventoryStore.cs:117-128,202-259` and `SourceInventoryFailureReconciler.cs:21-26,55-99`. Patch `SetSchedulingAsync` to guard transitions into `"Scheduling"` with `!current.AdmissionClosed`, `entry.State != "Deleted"`, `!entry.TerminalVerified`, and `entry.MemoryUnitId is null`. |
| Calling `RefreshPublicationStore.PrepareAsync` before EventStore acceptance mutates Redis and FalkorDB prior to EventStore commit | high | patch | Verified at `RefreshPublicationStore.cs:45-105` (writes `ReopenAsync`, permanent token binding, `RetainCanonicalAsync`, FalkorDB `SetCurrentAsync`, managed keys). Patch to add read-only `RefreshPublicationStore.ValidateBeforeAcceptanceAsync` before EventStore acceptance and keep mutating `PrepareAsync` inside `DaprIngestionWorkflowScheduler` after confirmed EventStore acceptance. |
| EventStore `ConcurrencyConflictException` (`409`, `type = ".../concurrency-conflict"`, `Retry-After: 1`, null reason/code) misclassified as non-retryable `Rejected` instead of `Uncertain` | high | patch | Verified at `ConcurrencyConflictExceptionHandler.cs:85-99`. Patch `IsUncertainOrRetryableConflict` to also check `ex.Type?.EndsWith("/concurrency-conflict", StringComparison.OrdinalIgnoreCase) == true` and `!string.IsNullOrWhiteSpace(ex.RetryAfter)`. |
| 24h preflight dedup applied to tokenless `POST /api/v1/ingest/url` breaks V1 tokenless compatibility and `UrlIngestionIntegrationTests` | high | patch | Verified at `UrlIngestionIntegrationTests.cs:60-67,104` and `TenantEventRoutingOptions.cs:85,89`. Patch `usePreflight` in `V1IngestionAcceptanceCoordinator` to skip preflight dedup for tokenless `ingest-url` (`!hasToken && operationScope == OperationIngestUrl`), preserving V1 compatibility and fresh unit/operation identities. |
| Concurrent tokenless `POST /api/v1/ingest` racing into `DuplicateInFlight` orphans `mu-B`/`op-B` or returns mismatched `(mu-A, op-B)` on legacy plain-id fallback | medium | patch | Verified at `V1IngestionAcceptanceCoordinator.cs:104-122,209-226`. Patch legacy fallback to `winnerUnitId` (never another request's `confirmedOperationId`) and, once EventStore has already accepted a tokenless request's `memoryUnitId`, schedule that accepted `memoryUnitId` instead of discarding it on `DuplicateInFlight`. |
| Completed `sourceUri`-duplicate workflow (`prior.MemoryUnitId == mu-old != instanceId`, `prior.State == "Completed"`) throws `"source-inventory-producer-identity-terminal"` -> `503` on token retry | high | patch | Verified at `SourceInventoryStore.cs:44-50,268-280,357`. Patch `AdmitWithOwnershipAsync` and `IsCompletedAdmissionAsync` to treat `prior.MemoryUnitId is not null && prior.State == "Completed" && matchesIntent` as idempotently completed (keeping `"Deleted"` terminal rejection intact). |
| `POST /api/v1/ingest` allows whitespace-only `IdempotencyToken` > 200 chars, diverging from `POST /api/v1/ingest/url` | medium | patch | Verified at `IngestionIdentityGuard.cs:34-35` vs `IngestionAcceptanceIdentity.ValidateIdempotencyToken`. Patch `ValidateIngestionRequest` in `IngestionEndpoints.cs` to call `IngestionAcceptanceIdentity.ValidateIdempotencyToken(input.IdempotencyToken)`. |
| `IngestDedupReservation` `internal static` helpers (`BuildReservationKey`, `FormatLeaseValue`, `TryParseLease`) omit XML doc comments | low | patch | Verified at `IngestDedupReservation.cs:298-314` against `hexalith-llm-instructions.md:177`. Add XML doc comments to all three methods. |
| `## Implementation Notes` in plan retains stale Pass 1 lease format and omits `401`/`403`/`404`/`InFlight` | low | patch | Verified at plan L147–148. Update `## Implementation Notes` cleanly after patches land. |

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| :--- | :--- | :--- |
| 2026-09-12 proposed Epic 34 story reservations | `anti-template` | Problem inventory only; current PRD, final spine, and live source govern this independently observable slice. |
| Previously registered Story 34.1 definition | `historical-reference-only` | Retain approved goal, story ID, and clarified criteria approved on 2026-10-05 after Story 34.33. |
| Story 34.33 V1 wire-name register & guard (`story-reserve-v1-wire-names-in-one-build-guard-plan.md`) | `current-narrow-pattern` | Consume the completed `WireContractRegister.json` and `WireContractRegisterGuard` for Story 34.1's additive V1 URL retry token and response/error reservations. |

### Slice Proof

One authoritative V1 file/URL acceptance boundary is the independently demonstrable outcome. Its normal retry, transport compatibility, rejected/uncertain acceptance, accepted-but-unscheduled recovery, and authority/scope checks are failure and compatibility cases of that same boundary. The five criteria do not qualify projection completion (`34.3`/`34.4`), CloudEvent identity (`34.2`), or all internal authority paths (`34.8`/`34.9`). Execution consumes the completed Story 34.33 register/guard (`status: done`). New acceptance-path tests use authenticated principals and assert refusal before EventStore acceptance, content access, reservation, and scheduling for unauthorized scopes.

### Remediation Runtime Checklist Applicability

- **Category 1 (Dapr workflow activity registration):** Not applicable — no new workflow or activity is added; existing `IngestionWorkflow` continues to be dispatched via `IIngestionWorkflowScheduler`.
- **Category 2 (Observed child workflows):** Not applicable — no child workflow is added or modified.
- **Category 3 (Owner-checked cleanup and dedup):** **Applicable** — touches `IngestDedupReservation` (REST preflight reservation/release) and tenant-scoped ingestion deduplication/admission. Covered by explicit adversarial tests proving (a) fresh per-attempt opaque acquisition token with atomic compare-and-delete prevents an earlier failed/canceled attempt from deleting a newer retry's reservation, (b) concurrent/duplicate/late retries converge to one durable EventStore mutation without miscounting or false-positive acceptance prior to EventStore confirmation, and (c) cross-tenant negative evidence (cited in `## Cross-Tenant Negative Evidence`).
- **Category 4 (Rollback marker and staging-artifact preservation):** Not applicable — no migration, cutover, rollback marker, or staging index is touched (AD-2 explicitly forbids rolling back EventStore commits).
- **Category 5 (File List reconciliation):** Satisfied by `## Change Log` cumulative File List reconciliation (`matched N/N`).

### Epic AC Verification

Verified 2026-12-06 against `main` at `02360271243c9dd239d8af6b413adc817df84b23`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| "IngestionEndpoints currently schedules an ingestion workflow" | Existence / behavior / location | `rg -n -e 'ScheduleAsync\(candidateInstanceId' -e 'workflowScheduler\.ScheduleAsync\(' src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs` | File handler calls `.ScheduleAsync(candidateInstanceId, ...)` at L157 (was L140); URL handler now calls `workflowScheduler.ScheduleAsync(workflowConfigurationCapture.NewUnitId(), ...)` at L360 (was direct `ScheduleNewWorkflowAsync` at L319). Behavioral premise holds; line/method anchors refreshed. | `confirmed` |
| "IngestionInput declares an optional IdempotencyToken property" | Existence / location | `rg -n '^    public string\? IdempotencyToken' src/Hexalith.Memories.Contracts/V1/IngestionInput.cs` | Nullable string property present at L71 (shifted from L65). | `confirmed` |
| "UrlIngestionRequest has no IdempotencyToken declaration" | Absence / location | `rg -n 'IdempotencyToken' src/Hexalith.Memories.Contracts/V1/UrlIngestionRequest.cs` | No match (exit 1). | `confirmed` |
| "The endpoint and scheduler files contain no IMemoriesCommandStore or AcceptAsync reference" | Absence / location | `rg -n -e 'IMemoriesCommandStore' -e 'AcceptAsync' src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs` | No match (exit 1). | `confirmed` |
| "EventStoreMemoriesCommandStore generates a new message ID and returns response.CorrelationId" | Source behavior / location | `rg -n -e 'string messageId = BaUlid\.New' -e 'return response\.CorrelationId' src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreMemoriesCommandStore.cs` | Present at L45 and L68 (shifted from L40 and L58). | `confirmed` |

## Cross-Tenant Negative Evidence

- **Surfaces:** `src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs` (matches `src/Hexalith.Memories.Server/Endpoints/**` in `tools/tenant-isolation-surfaces.txt`).
- **Tests:**
  - `Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests.V1IngestEndpoints_UnauthenticatedAndCrossTenantPrincipals_RefuseBeforeEventStoreContentReservationOrScheduling` (proves unauthenticated `401` and authenticated `tenant-a` principal targeting `tenant-b` with active `IdempotencyToken` on both `POST /api/v1/ingest` and `POST /api/v1/ingest/url` refuse with `403 TENANT_FORBIDDEN` before EventStore acceptance, content/payload access, Redis reservation, or workflow scheduling, with zero cross-scope disclosure).
  - `Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests.TenantScopedIngestSchedulingEndpoint_WithMismatchedBodyTenant_ReturnsTenantForbiddenBeforeSchedulingDependencies` and `TenantScopedIngestSchedulingEndpoint_WithMalformedBodyTenant_ReturnsTenantForbiddenBeforeSchedulingDependencies`.
  - `Hexalith.Memories.Server.Tests.Endpoints.V1IngestionEventStoreAcceptanceTests.CrossScopeAndOrdinalTokenReuse_ProducesDistinctIdentitiesAcrossTenantCaseOperationAndTokenEncoding` (proves matching `IdempotencyToken` across authorized `tenant-a` vs `tenant-b`, cases, operations, casing, and Unicode forms yields distinct `memoryUnitId` and `operationId`).
- **Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Endpoints.V1IngestionEventStoreAcceptanceTests -noLogo`
- **Result:** Passed (`Total: 53, Errors: 0, Failed: 0, Skipped: 0`; targeted 10-class Server run `Total: 175, Errors: 0, Failed: 0, Skipped: 0`; full `Hexalith.Memories.Server.Tests` assembly run `Total: 3797, Errors: 0, Failed: 0, Skipped: 0`).

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-accept-v1-ingestion-at-eventstore-first-plan.md` — plan, ledger, and evidence.
- `docs/operations/route-surface.md` — update DomainService command count prose (`six` -> `seven`) at L144.
- `src/Hexalith.Memories.Contracts/V1/UrlIngestionRequest.cs` — optional `IdempotencyToken` field.
- `src/Hexalith.Memories.Contracts/V1/UrlIngestionResponse.cs` — additive `OperationId { get; init; }` property preserving 4-param constructor.
- `src/Hexalith.Memories.Contracts/V1/IngestionAcceptedResponse.cs` — typed V1 response for `POST /api/v1/ingest`.
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs` — source-gen registration for new/updated V1 response types.
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` — AD-12 V1 wire-name and error-code reservations.
- `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs` — error-code catalogue parity only (no new CLI commands).
- `src/Hexalith.Memories.EventStore/Domain/Commands/AcceptMemoryUnitIngestionCommand.cs` — authoritative ingestion acceptance command.
- `src/Hexalith.Memories.EventStore/Domain/Events/MemoryUnitIngestionAcceptedEvent.cs` — ingestion acceptance domain event.
- `src/Hexalith.Memories.EventStore/Domain/Events/MemoryUnitIngestionConflictRejectionEvent.cs` — domain rejection event on conflicting identity reuse.
- `src/Hexalith.Memories.EventStore/Domain/Results/MemoriesDomainResult.cs` — rejection result support.
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoryUnitAggregate.cs` — pure ingestion acceptance handler.
- `src/Hexalith.Memories.EventStore/Domain/States/MemoryUnitAggregateState.cs` — folded ingestion acceptance state.
- `src/Hexalith.Memories.EventStore/Routing/MemoriesCatalogDeclarations.cs` — command declaration enrollment.
- `src/Hexalith.Memories.EventStoreExtensions/MemoriesCatalogAdapters.cs` — idempotency intent adapter enrollment.
- `src/Hexalith.Memories.DomainService/MemoriesMemoryUnitAggregateAdapter.cs` — domain-service adapter for `AcceptMemoryUnitIngestionCommand`.
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommandAcceptanceOutcome.cs` — typed acceptance outcome enum.
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommandAcceptanceResult.cs` — typed acceptance result record.
- `src/Hexalith.Memories.Server/EventStoreIntegration/IMemoriesCommandStore.cs` — idempotent acceptance method.
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreMemoriesCommandStore.cs` — EventStore gateway idempotent acceptance, `InFlight` handling, & outcome classification.
- `src/Hexalith.Memories.Server/EventStoreIntegration/InMemoryMemoriesCommandStore.cs` — atomic in-memory idempotent acceptance semantics for tests.
- `src/Hexalith.Memories.Server/EventStoreIntegration/MemoryUnitsStatusGatewayClient.cs` — per-call `IHttpClientFactory` single-domain `MemoryUnits` status client.
- `src/Hexalith.Memories.Server/EventStoreIntegration/SingleDomainWorkloadAssertionAdapter.cs` — single-domain assertion adapter in its own file.
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` — DI registration for ingestion acceptance coordinator and status client.
- `src/Hexalith.Memories.Server/Ingestion/IngestionAcceptanceIdentity.cs` — deterministic ordinal scope identity derivation.
- `src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs` — shared V1 EventStore-first acceptance & scheduling-recovery coordinator.
- `src/Hexalith.Memories.Server/Ingestion/IngestDedupReservation.cs` — operation-scoped key + fresh acquisition token + two-phase `pending` -> CAS `scheduled` lease.
- `src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs` — completed-unit idempotent return, `"Unscheduled"` retry, and pre-prepared refresh digest reuse.
- `src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs` — allow `("Unscheduled", "Scheduling")` retry transition and idempotent already-completed admission recognition.
- `src/Hexalith.Memories.Server/Ingestion/RefreshPublicationStore.cs` — operation-scoped refresh token dedup key.
- `src/Hexalith.Memories.Server/Activities/Ingestion/DedupKeyBuilder.cs` — operation-scoped token dedup key builder.
- `src/Hexalith.Memories.Server/Activities/Ingestion/CheckIdempotencyActivity.cs` — operation-scoped token lookup.
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` — operation-scoped token persistence.
- `src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs` — EventStore-first file and URL ingestion handlers with pre-EventStore admission/refresh fence checks.
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContract*.cs` — register snapshot roots and additive compatibility tests.
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs` — pure `MemoryUnitAggregate` ingestion acceptance tests.
- `tests/Hexalith.Memories.EventStore.Tests/MemoriesCatalogTests.cs` — updated catalog count and declaration assertions.
- `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs` — adapter dispatch, replay, and scope refusal tests.
- `tests/Hexalith.Memories.DomainService.Tests/ProductionCatalogAdapterTests.cs` — updated catalog adapter count and closure assertions.
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs` — updated URL/refresh guard anchors preserving determinism boundaries.
- `tests/Hexalith.Memories.Server.Tests/Endpoints/IngestionEndpointE2ETests.cs` — updated existing E2E assertions for EventStore-first acceptance, pre-EventStore refresh, & recovery.
- `tests/Hexalith.Memories.Server.Tests/Endpoints/RecordingCommandStore.cs` — test command store double in its own file.
- `tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs` — comprehensive AC 1–AC 5, real-scheduler, race, fence, and cross-tenant tests.
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` — authenticated cross-tenant refusal before acceptance/side-effects proof.
- `tests/Hexalith.Memories.Server.Tests/Hosting/MemoriesGatewayCompositionTests.cs` — EventStore gateway bound-command `InFlight`, `401`/`403`/`404`, rejection, timeout, and status-reconciliation tests.
- `tests/Hexalith.Memories.Server.Tests/Ingestion/IngestDedupReservationTests.cs` — fresh acquisition-token ownership, two-phase promotion, and operation-scope tests.
- `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/DedupKeyBuilderTests.cs` — operation-scoped token key tests.
- `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/CheckIdempotencyActivityTests.cs` — operation-scoped workflow dedup isolation tests.
- `tests/Hexalith.Memories.Server.Tests/Serialization/UrlAndDirectoryIngestionSerializationTests.cs` — V1 URL retry token, 4-tuple `Deconstruct`, & response serialization tests.
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RefreshPublicationIntegrationTests.cs` — update refresh token dedup key lookup to operation-scoped `ingest-refresh`.

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-accept-v1-ingestion-at-eventstore-first-plan.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs`
- `src/Hexalith.Memories.Contracts/V1/IngestionAcceptedResponse.cs`
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs`
- `src/Hexalith.Memories.Contracts/V1/UrlIngestionRequest.cs`
- `src/Hexalith.Memories.Contracts/V1/UrlIngestionResponse.cs`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `src/Hexalith.Memories.DomainService/MemoriesMemoryUnitAggregateAdapter.cs`
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoryUnitAggregate.cs`
- `src/Hexalith.Memories.EventStore/Domain/Commands/AcceptMemoryUnitIngestionCommand.cs`
- `src/Hexalith.Memories.EventStore/Domain/Events/MemoryUnitIngestionAcceptedEvent.cs`
- `src/Hexalith.Memories.EventStore/Domain/Events/MemoryUnitIngestionConflictRejectionEvent.cs`
- `src/Hexalith.Memories.EventStore/Domain/Results/MemoriesDomainResult.cs`
- `src/Hexalith.Memories.EventStore/Domain/States/MemoryUnitAggregateState.cs`
- `src/Hexalith.Memories.EventStore/Routing/MemoriesCatalogDeclarations.cs`
- `src/Hexalith.Memories.EventStoreExtensions/MemoriesCatalogAdapters.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/CheckIdempotencyActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/DedupKeyBuilder.cs`
- `src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommandAcceptanceOutcome.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommandAcceptanceResult.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/IMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/InMemoryMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/MemoryUnitsStatusGatewayClient.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/SingleDomainWorkloadAssertionAdapter.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs`
- `src/Hexalith.Memories.Server/Ingestion/IngestDedupReservation.cs`
- `src/Hexalith.Memories.Server/Ingestion/IngestionAcceptanceIdentity.cs`
- `src/Hexalith.Memories.Server/Ingestion/RefreshPublicationStore.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs`
- `src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs`
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs`
- `tests/Hexalith.Memories.DomainService.Tests/ProductionCatalogAdapterTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/MemoriesCatalogTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RefreshPublicationIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/CheckIdempotencyActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/DedupKeyBuilderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/IngestionEndpointE2ETests.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/RecordingCommandStore.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/V1IngestionEventStoreAcceptanceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Hosting/MemoriesGatewayCompositionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/IngestDedupReservationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Serialization/UrlAndDirectoryIngestionSerializationTests.cs`

### File List Exclusions

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-reserve-v1-wire-names-in-one-build-guard-plan.md` — owner: Administrator; pre-existing working-tree status update from running `tickets.py mark 34.33 done` prior to Story 34.1 and outside Story 34.1 scope.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-06 | create-story | Created Story 34.1 v7 draft plan, verified live Epic AC claims against `02360271243c9dd239d8af6b413adc817df84b23`, classified Remediation Runtime Checklist Category 3, and established baseline test discovery counts across all five affected test projects. | Release native xUnit `Test method:` discovery records — `Contracts.Tests`: 352 → 352 (phase +0, cum +0); `EventStore.Tests`: 179 → 179 (phase +0, cum +0); `DomainService.Tests`: 6 → 6 (phase +0, cum +0); `Server.Tests`: 2667 → 2667 (phase +0, cum +0); `Cli.Tests`: 378 → 378 (phase +0, cum +0). Command: `dotnet build <TestProj> --configuration Release -m:1 --nologo -v minimal && dotnet exec <Assembly> -list full -noLogo \| rg -c "^    Test method:"`. | matched 1/1 against `02360271243c9dd239d8af6b413adc817df84b23`; excluded pre-existing Story 34.33 plan under `### File List Exclusions`. |
| 2026-12-06 | dev-story | Implemented EventStore-first V1 file and URL ingestion acceptance (`AcceptMemoryUnitIngestionCommand`, events, aggregate/adapter, catalog enrollment, `EventStoreMemoriesCommandStore.AcceptIdempotentAsync` with single-domain `MemoryUnits` status reconciliation, `IngestionAcceptanceIdentity`, `V1IngestionAcceptanceCoordinator`, fresh acquisition-token `IngestDedupReservation`, `WireContractRegister.json` v1.2 reservations, CLI error catalog parity, and full AC 1–AC 5 + Remediation Category 3 + cross-tenant tests). | Release native xUnit `Test method:` discovery records — `Contracts.Tests`: 352 → 353 (phase +1, cum +1); `EventStore.Tests`: 179 → 184 (phase +5, cum +5); `DomainService.Tests`: 6 → 7 (phase +1, cum +1); `Server.Tests`: 2667 → 2678 (phase +11, cum +11); `Cli.Tests`: 378 → 378 (phase +0, cum +0). Command: `dotnet exec <TestProjDir>/bin/Release/net11.0/<Assembly>.dll -list full -noLogo \| rg -c "^    Test method:"`. All targeted lanes (Contracts 674/674, EventStore 223/223, DomainService 14/14, Cli 506/506, Server targeted 153/153, Server determinism 149/149 + Contracts serialization 13/13, and full Server.Tests exit 0) and `IntegrationTests` Release build passed. | matched 39/39 against `02360271243c9dd239d8af6b413adc817df84b23`; excluded pre-existing Story 34.33 plan under `### File List Exclusions`. |
| 2026-12-06 | code-review | Pass 1 `quick` review identified 7 high and 3 medium `bad_plan` findings (InFlight handling, real-scheduler completed/`Unscheduled` retries, workflow operation-scoped token keys, `DuplicateInFlight` race safety, pre-EventStore URL/refresh fences, `UrlIngestionResponse` binary compatibility, `401`/`403`/`404` classification & status fallback catches, atomic `InMemoryMemoriesCommandStore`, per-call `HttpClientFactory` & single-type-per-file standards, route-surface doc & exclusions). Amended plan, reverted 38 code/test files, and looped back to `in-progress` (iteration 1). | Release native xUnit `Test method:` discovery records returned to baseline after code revert — `Contracts.Tests`: 353 → 352 (phase -1, cum +0); `EventStore.Tests`: 184 → 179 (phase -5, cum +0); `DomainService.Tests`: 7 → 6 (phase -1, cum +0); `Server.Tests`: 2678 → 2667 (phase -11, cum +0); `Cli.Tests`: 378 → 378 (phase +0, cum +0). | matched 1/1 against `02360271243c9dd239d8af6b413adc817df84b23` after reverting Pass 1 code/test changes; excluded pre-existing Story 34.33 plan under `### File List Exclusions`. |
| 2026-12-06 | dev-story | Clean re-implementation from amended iteration-1 plan addressing all 10 Pass 1 findings: additive binary-compatible `UrlIngestionResponse.OperationId` init property & `IngestionAcceptedResponse`, v1.2 `WireContractRegister.json` + CLI catalog + `route-surface.md` seven-command sync, deterministic `AcceptMemoryUnitIngestionCommand` + aggregate/adapter/catalog enrollment, `EventStoreMemoriesCommandStore` `InFlight`/`401`/`403`/`404`/status-reconciliation classification + per-call `IHttpClientFactory` `MemoryUnitsStatusGatewayClient` + `SingleDomainWorkloadAssertionAdapter`, atomic `InMemoryMemoriesCommandStore`, pre-EventStore URL/refresh fence admission checks, two-phase `pending`→CAS `scheduled` `IngestDedupReservation`, `SourceInventoryStore` `("Unscheduled","Scheduling")` + completed-admission reconciliation in `DaprIngestionWorkflowScheduler`, operation-scoped workflow token dedup keys across `DedupKeyBuilder`/`CheckIdempotencyActivity`/`IngestionWorkflow`/`RefreshPublicationStore`, and comprehensive AC 1–AC 5 + Pass 1 adversarial + cross-tenant tests. | Release native xUnit `Test method:` discovery records — `Contracts.Tests`: 352 → 353 (phase +1, cum +1); `EventStore.Tests`: 179 → 184 (phase +5, cum +5); `DomainService.Tests`: 6 → 7 (phase +1, cum +1); `Server.Tests`: 2667 → 2684 (phase +17, cum +17); `Cli.Tests`: 378 → 378 (phase +0, cum +0). Command: `DiffEngine_Disabled=true dotnet exec <Assembly> -list full -noLogo \| rg -c "^    Test method:"`. Execution: `Contracts.Tests` 674/674, `EventStore.Tests` 219/219, `DomainService.Tests` 14/14, `Cli.Tests` 506/506, `Server.Tests` targeted 10-class 175/175, cross-tenant evidence 53/53, full `Server.Tests` 3797/3797, and `IntegrationTests` Release build 0 warnings/0 errors. | matched 52/52 against `02360271243c9dd239d8af6b413adc817df84b23`; excluded pre-existing Story 34.33 plan under `### File List Exclusions`. |
| 2026-12-06 | code-review | Pass 2 `quick` review (final in-scope chunk) verified 6 high, 2 medium, and 2 low findings; patched all 10 via the Loop 1 implementer (bounded <=30s pending lease TTL, `PromoteToScheduledAsync == false` and `OperationCanceledException` lease cleanup, non-wedging pending fallthrough to idempotent `ScheduleAsync`, erasure-fenced `SetSchedulingAsync`, read-only `RefreshPublicationStore.ValidateBeforeAcceptanceAsync` before EventStore acceptance, `/concurrency-conflict` & `Retry-After` `409` classification, tokenless URL AC 2 compatibility under default `PreflightDedupEnabled = true`, tokenless concurrent `DuplicateInFlight` orphan prevention & legacy fallback fix, `sourceUri`-duplicate completed admission retry reconciliation, whitespace >200-char token validation on `/api/v1/ingest`, XML docs, and refreshed Implementation Notes) and re-ran full post-patch Release builds, discovery, and tests. | Release native xUnit `Test method:` discovery records (existing test methods strengthened with new assertions/cases; method totals unchanged) — `Contracts.Tests`: 353 → 353 (phase +0, cum +1 from 352); `EventStore.Tests`: 184 → 184 (phase +0, cum +5 from 179); `DomainService.Tests`: 7 → 7 (phase +0, cum +1 from 6); `Server.Tests`: 2684 → 2684 (phase +0, cum +17 from 2667); `Cli.Tests`: 378 → 378 (phase +0, cum +0 from 378). Command: `dotnet build <TestProj> --configuration Release -m:1 --nologo -v minimal && dotnet exec <Assembly> -list full -noLogo \| rg -c "^    Test method:"`. Post-patch Release execution: `Contracts.Tests` 674/674, `EventStore.Tests` 219/219, `DomainService.Tests` 14/14, `Cli.Tests` 506/506, `Server.Tests` targeted 10-class 175/175, `IntegrationTests` Release build 0 warnings/0 errors. | matched 52/52 against `02360271243c9dd239d8af6b413adc817df84b23`; excluded pre-existing Story 34.33 plan under `### File List Exclusions`. |
