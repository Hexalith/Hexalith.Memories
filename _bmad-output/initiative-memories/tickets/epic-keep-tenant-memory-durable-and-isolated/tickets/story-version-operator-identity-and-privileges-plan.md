---
title: 'Version operator identity and privileges'
type: feature
ticket: 8
created: '2026-12-08'
status: built
baseline_revision: '0e99156a66b5b3475654b8ca4f8fe3092346d311'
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
  - docs/operations/openbao.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R9, R10, FR44, FR65, NFR10, AD-5, AD-15, AD-17.

**Problem:** Hexalith.Memories has no protected, versioned AD-5 operator artifact mapping authenticated workloads to canonical `system:*` principals, finite operator-scoped lifecycle operations, exact authenticated pub/sub channel-to-tenant candidate routes, and the 60-second revocation freshness bound. Downstream Epic 34 authorization stories (34.44, 34.41, 34.42, 34.9, 34.10, 34.43, 34.48) have no authoritative, fail-closed source of workload identity, privilege, or routing facts.

**Approach:** Implement the versioned AD-5 operator artifact model, strict validator, Dapr Secrets API reader/lookup service, and single-operator-writer publisher in `Hexalith.Memories.Server` with redacted structured audit logging and comprehensive unit/negative tests.

**Maintainer decisions (2026-12-08):**
1. **Surface & transport (Option A):** Runtime reads strictly via Dapr Secrets API (`DaprClient.GetSecretAsync`) from the AD-15 operator secret store (`operator-secrets`). Publication runs through an internal authenticated `IOperatorIdentityArtifactPublisher` over a provider-neutral `IOperatorArtifactPublicationStore` port (runtime Server defaults to read-only). No new `/api/v1/*` HTTP routes or `Contracts.V1` wire types are added, so `WireContractRegister.json` and `docs/operations/route-surface.md` stay unchanged.
2. **Deployment manifests (Option A):** Keep `deploy/` manifests and `deploy/openbao/profile-pins.json` unchanged in Story 34.8 (honoring the DW-787 freeze). Product code uses provider-neutral secret store/key names via `DaprClient.GetSecretAsync`.
3. **Schema V1 coverage (Option A):** Schema v1 includes both workload `appId` entries (`appId -> system:*`, `operatorScoped`, finite lifecycle operations) and human operator OIDC `(issuer, subject)` entries (carrying no tenant claim), plus all 11 closed AD-5/AD-17 operations (`TenantProvisioning`, `TenantVerification`, `LifecycleRepair`, `GrantAmendment`, `CredentialRotation`, `TenantMigration`, `AccessTelemetryPartitionLifecycle`, `TenantDeactivation`, `TenantDeletion`, `TenantErasure`, `RetentionAccounting`).

## Boundaries & Constraints

**Always:**
- Enforce R9 and R10: derive identity, lifecycle privileges, and candidate routes strictly from the validated operator artifact using exact ordinal (`StringComparer.Ordinal`) comparison; never accept caller-supplied app names, privilege flags, request fields, or ordinary `IConfiguration` entries as authority.
- Enforce `revocationMaxAgeSeconds = 60` (`TimeProvider`-based cache expiry and artifact expiration/future-timestamp checks); fail closed with a sanitized diagnostic (zero secret values or raw artifact JSON) on unavailable, malformed, expired/stale, unsupported-version, unknown-identity, wildcard, or ambiguous mappings.
- Restrict publication to the single authenticated operator writer resolved from the AD-15 operator secret scope (via `DaprClient.GetSecretAsync`, carrying normalized `(iss, sub)` and zero tenant claims); reject unprivileged or tenant-scoped principals before any store write.
- Emit structured, redacted observability on every approved revision publication recording previous and new versions, writer `(issuer, subject)`, review record, and affected mappings without exposing secret values.
- Keep product code provider-neutral through Dapr abstractions (never import or call vendor/OpenBao SDKs or HTTP clients directly) and follow Hexalith one-type-per-`.cs`-file and XML-doc standards.

**Never:**
- Implement per-tenant grant creation/amendment (Stories 34.41, 34.42), call-time tenant grant/Active admission enforcement (Story 34.9), cached-decision/durable-work revocation enforcement (Stories 34.43, 34.46, 34.47), pub/sub delivery admission or `TenantEventRouter` cutover (Story 34.10), or tenant lifecycle endpoint operator enforcement (Stories 34.44, 34.48).
- Add HTTP `/api/v1/*` routes, `/process` routes, `Contracts.V1` wire types, or modify `deploy/`, `WireContractRegister.json`, `docs/operations/route-surface.md`, `src/Hexalith.Memories.Cli/`, `src/Hexalith.Memories.Mcp/`, or `references/Hexalith.Builds`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| :--- | :--- | :--- | :--- | :--- |
| R9, R10 | Conforming workload & human operator lookup | Authenticated allowlisted workload `appId` or operator OIDC `(iss, sub)` without tenant claims against fresh schema-v1 artifact (`revocationMaxAgeSeconds = 60`) | Returns canonical `system:*` principal, `operatorScoped`, finite lifecycle operations, exact `(component, topic, publisher)` candidate tenant route, revision, `publishedAtUtc`, and `revocationMaxAgeSeconds = 60` | No error expected |
| R9, R10 | Unavailable / malformed / unsupported / expired artifact | Dapr `GetSecretAsync` throws or returns empty/invalid JSON, unknown JSON fields, `schemaVersion != 1`, `revocationMaxAgeSeconds != 60`, `expiresAtUtc <= now`, future `publishedAtUtc > now`, or cached copy >= 60s old when reload fails | Lookup fails closed; never falls back to stale cache, default principal, or `IConfiguration` | Returns sanitized diagnostic code + message without secret values |
| R9, R10 | Unknown identity, wildcard, or ambiguous mapping | Unlisted `appId`, unlisted human operator, non-operator-scoped workload with lifecycle operations, wildcard `*` entry, duplicate `appId`/`system:*`/OIDC/route tuple, or unknown channel tuple | Rejected on validation or lookup; no default principal or partial match | Returns sanitized `UnknownIdentity`, `UnknownChannelRoute`, or `AmbiguousMapping` diagnostic |
| R9 | Unprivileged publish or privilege injection | Authenticated non-writer principal, tenant-claim-bearing principal, unauthenticated principal, or caller passing privilege claims / `IConfiguration` keys | Publish refused and lookup gains no authority; store receives zero write calls | Returns sanitized `OperatorWriterForbidden` / `TenantClaimForbiddenForOperator` / `UnauthenticatedPrincipal` |
| R9, R10 | Approved operator revision publish | Authenticated single operator writer submits revision `N+1` with matching expected revision `N`, valid schema v1, `PublishedBy == caller`, and non-empty review record | Store writes revision `N+1` atomically, reader cache invalidates, structured audit log records previous/new revisions, writer, review record, and added/removed/modified workloads, operators, and routes | Non-monotonic revision, missing review record, mismatched writer, or read-only store fails closed; zero secret values logged |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/` -- New folder owning all AD-5 operator artifact models, strict JSON serializer/validator, Dapr Secrets reader, lookup service, single-writer publisher, store port, and source-generated audit logger (one type per `.cs` file).
- `src/Hexalith.Memories.Server/Authentication/ServerTenantClaimsTransformation.cs` (`L20, L61`) -- Reference for tenant claim names (`memories:tenant`, `tenant_id`, `tenants`, `tid`, `tenant`) rejected on operator principals; do not alter existing JWT tenant normalization behavior.
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs` (`L13-58`) -- Existing tenant middleware; do not alter (Stories 34.9/34.44/34.48 own endpoint wiring).
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingSecretStore.cs` (`L15-66`) -- Reference for `DaprClient.GetSecretAsync`; do not reuse its unbounded cache (AD-5 requires 60-second freshness expiry and fail-closed reload).
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` (`L88-115`) -- Server DI composition root; register `OperatorIdentityArtifactOptions` (`ValidateOnStart()`), `TimeProvider.System` (`TryAddSingleton`), reader, lookup, default read-only publication store (`TryAddSingleton`), and publisher.
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerTestBearerToken.cs` & `tests/Hexalith.Memories.Server.Tests/Telemetry/Infrastructure/CapturingAuditLoggerProvider.cs` -- Existing test helpers for authenticated `ClaimsPrincipal` creation and structured log capture.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/` (options & schema model types, one type per file: `OperatorIdentityArtifactOptions.cs`, `ValidateOperatorIdentityArtifactOptions.cs`, `OperatorLifecycleOperation.cs`, `OperatorPrincipalIdentity.cs`, `OperatorWorkloadEntry.cs`, `OperatorHumanPrincipalEntry.cs`, `PubSubChannelRouteKey.cs`, `PubSubChannelRouteEntry.cs`, `OperatorArtifactReviewRecord.cs`, `OperatorIdentityArtifact.cs`, `OperatorArtifactDiagnosticCode.cs`) -- define the strict schema-v1 artifact, closed 11-operation enum, ordinal keys, and store/key-name-only options -- establishes bounded, strongly typed AD-5 structures without ordinary-config privilege knobs.
- [x] `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/` (validation & result types: `OperatorIdentityArtifactJson.cs`, `ValidatedOperatorIdentityArtifact.cs`, `OperatorIdentityArtifactValidator.cs`, `OperatorArtifactLookupResult.cs`, `WorkloadIdentityResolution.cs`, `HumanOperatorResolution.cs`, `PubSubCandidateRouteResolution.cs`) -- implement strict JSON parsing (`JsonUnmappedMemberHandling.Disallow`, string-only closed enum), fail-closed validation (schema v1, `revocationMaxAgeSeconds == 60`, no wildcards/duplicates/unscoped lifecycle ops), and compiled `StringComparer.Ordinal` lookup indexes -- proves deterministic, fail-closed schema and ambiguity enforcement.
- [x] `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/` (reader & lookup services: `IOperatorIdentityArtifactReader.cs`, `DaprOperatorIdentityArtifactReader.cs`, `IOperatorIdentityArtifactLookup.cs`, `OperatorIdentityArtifactLookupService.cs`, `OperatorPrincipalClaimHelper.cs`) -- read serialized artifact exclusively through `DaprClient.GetSecretAsync(options.SecretStoreName, options.ArtifactSecretKey)`, enforce 60-second `TimeProvider` freshness + expiration + fail-closed reload, enforce authenticated principal & zero-tenant-claim operator boundary, and expose workload, human-operator, lifecycle-operation, and exact channel-route lookups -- satisfies AC 1 and AC 2.
- [x] `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/` (publication & observability: `OperatorArtifactWriterConfig.cs`, `OperatorArtifactStoreReadResult.cs`, `OperatorArtifactStoreWriteResult.cs`, `IOperatorArtifactPublicationStore.cs`, `ReadOnlyOperatorArtifactPublicationStore.cs`, `OperatorArtifactPublishRequest.cs`, `OperatorArtifactChangeSummary.cs`, `OperatorArtifactPublishResult.cs`, `IOperatorIdentityArtifactPublisher.cs`, `OperatorIdentityArtifactPublisher.cs`, `OperatorArtifactLogMessages.cs`) -- resolve single operator writer from AD-15 secret scope via `DaprClient.GetSecretAsync`, reject unauthenticated/unprivileged/tenant-scoped principals before store access, enforce monotonic revisions + review record + writer match, compute redacted diff summary, invalidate reader cache, and emit source-generated structured logs with zero secret values -- satisfies AC 3 and AC 4.
- [x] `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` -- wire options validation, `TimeProvider.System`, reader, lookup, default read-only store, and publisher in DI -- makes the artifact services resolvable for downstream Epic 34 slices while keeping runtime Server read-only.
- [x] `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/` (`OperatorIdentityArtifactValidationTests.cs`, `OperatorIdentityArtifactLookupTests.cs`, `OperatorIdentityArtifactPublisherTests.cs`) -- unit and negative security tests covering every I/O matrix row, 60-second freshness expiry/reload failure via `FakeTimeProvider`, privilege-injection/ordinary-config refusal, authenticated unprivileged & tenant-scoped writer refusal with empty store `ReceivedCalls()`, and redacted revision observability assertions (confirming secret values never appear in diagnostics or logs) -- proves all four ACs and cross-tenant negative evidence.

**Acceptance Criteria:**
- R9, R10: When an authenticated workload or operator-scoped identity is resolved against a valid, fresh AD-5 artifact, lookup shall return the explicit `system:*` principal mapping, finite enumerated lifecycle operations, exact ordinal `(component, topic, publisher)` candidate route mapping, and `revocationMaxAgeSeconds = 60`.
- R9, R10: When the artifact is unavailable, malformed, expired/stale past 60 seconds, unsupported in schema version, or contains an unknown identity, wildcard, or ambiguous mapping, lookup shall fail closed with a sanitized diagnostic containing no secret values.
- R9: When an authenticated unprivileged or tenant-scoped principal attempts to publish or supply privileges via request claims or ordinary configuration, authorization shall refuse the change before persistence and grant no authority; only the single authenticated operator writer from AD-15 secret scope may publish.
- R9, R10: When the authenticated operator writer publishes an approved revision, the system shall atomically advance the monotonic version, invalidate the reader cache, and emit observable metadata (previous/new revision, writer, review record, and affected workloads/operators/routes) without exposing any secret value.

## Implementation Notes

- Implemented all 34 single-type files under `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/` (schema v1 models, closed 11-operation `OperatorLifecycleOperation` enum, strict JSON serializer with `AllowDuplicateProperties = false`, `RespectRequiredConstructorParameters = true`, `UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow`, and string-only enum converter, fail-closed `OperatorIdentityArtifactValidator`, `DaprOperatorIdentityArtifactReader` with 60-second `TimeProvider` freshness + generation-guarded cache invalidation + fail-closed eviction, `OperatorPrincipalClaimHelper`, `OperatorIdentityArtifactLookupService`, single-writer `OperatorIdentityArtifactPublisher`, default `ReadOnlyOperatorArtifactPublicationStore`, and source-generated `OperatorArtifactLogMessages`).
- Wired DI registration in `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` (`ValidateOnStart()` options, `TimeProvider.System`, reader, lookup, default read-only publication store, and publisher).
- Verified Release build (0 warnings, 0 errors), native xUnit v3 Release discovery (`2702 → 2730`, `+28` methods), `OperatorArtifact` namespace (`50/50` passed), full `Authentication` namespace (`138/138` passed, including `ServerEndpointAuthorizationTests` `46/46`), `RouteSurfaceContractTests` (`14/14` passed), and `WireContractRegisterTests` (`42/42` passed).
- Re-verified remediation runtime checklist applicability from the actual diff: `remediation runtime checklist: not applicable — no Dapr workflow orchestration/registration, shared/tenant state cleanup/dedup, or migration/rollback runtime surface is touched.`
- Ran `python3 references/Hexalith.Builds/check.py`: exited 1 solely on pre-existing `references/Hexalith.Builds` checkout HEAD (`4335a9671d11b25daa3cb64bb803e6483c3e0b64` vs committed gitlink `d4d4ba5d13d1e5c1ab6a5450930a24913f98e091`), already excluded under `File List Exclusions` and untouched by Story 34.8.
- **Post-review verification (2026-12-08):** Patched all 5 verified Quick-lens findings (strict ordinal `OperatorLifecycleOperationJsonConverter` + `RespectNullableAnnotations = true`, fetch-start freshness stamping and slow-fetch/clock-regression fail-closed guard, strict persisted-previous validation on publish with expired-revision recovery, `RevisionConflict` precedence before monotonicity check, and production `EventStoreWebAppFactory` DI composition test). Independently re-ran Release build (0 warnings, 0 errors), native xUnit v3 Release discovery (`2730 → 2735`, phase `+5`, cumulative `+33`), `OperatorArtifact` (`60/60` passed), `ServerEndpointAuthorizationTests` (`46/46` passed), `RouteSurfaceContractTests` (`14/14` passed), `TelemetryCollectionGuardTests` (`12/12` passed), `WireContractRegisterTests` (`42/42` passed), one-type-per-file check (`35/35`), and Epic AC Verification commands. Remediation runtime checklist re-verified against final diff: not applicable.
- **Post-review verification (pass 2, 2026-12-08):** Patched both verified high Quick-lens findings (defensive `ImmutableArray<T>` snapshot copy in `OperatorIdentityArtifactValidator.ValidateCore` + `OperatorIdentityArtifactPublisher` validated-source usage closing the `PublishAsync` TOCTOU window and mutable cached snapshot; authenticated-identity scoping and exact ordinal `"iss"`/`"sub"`/`ClaimTypes.NameIdentifier` matching in `OperatorPrincipalClaimHelper` blocking unauthenticated secondary-identity injection, cross-identity splicing, and `"ISS"`/`"SUB"` claim acceptance) and rejected 1 plan-only prose finding per review rules. Independently re-ran Release build (0 warnings, 0 errors), native xUnit v3 Release discovery (`2735 → 2738`, phase `+3`, cumulative `+36` from `2702`), `OperatorArtifact` (`63/63` passed), `Authentication` (`138/138` passed, incl. `ServerEndpointAuthorizationTests` `46/46`), `RouteSurfaceContractTests` (`14/14` passed), `TelemetryCollectionGuardTests` (`12/12` passed), `WireContractRegisterTests` (`42/42` passed), one-type-per-file check (`35/35`), and Epic AC Verification commands. Remediation runtime checklist re-verified against final diff: not applicable.

## Plan Change Log

## Review Triage Log

Quick lens, pass 1 on 2026-12-08. Verdicts: 3 high, 2 medium, 0 low, 0 false, 0 maybe-false. All 5 verified findings route to `patch` with zero public API surface changes.

| Finding | Verdict | Route | Verified evidence and disposition |
| :--- | :--- | :--- | :--- |
| `OperatorIdentityArtifactJson.cs:139` — `JsonStringEnumConverter<OperatorLifecycleOperation>` accepts case-insensitive names, whitespace, and comma-delimited bitwise-OR strings (e.g. `"TenantVerification, TenantDeletion"` → `TenantErasure`) | high | patch | Verified: `JsonStringEnumConverter` calls `Enum.TryParse(..., ignoreCase: true)` and bitwise-ORs comma-delimited names even on non-`[Flags]` enums (`1 \| 8 = 9 = TenantErasure`), passing `Enum.IsDefined`. Replace with an internal strict ordinal string-only converter (`OperatorLifecycleOperationJsonConverter.cs`) and add negative tests. |
| `DaprOperatorIdentityArtifactReader.cs:128,146` — Cache freshness stamped after `DaprClient.GetSecretAsync` returns instead of before fetch begins | high | patch | Verified: `_cachedLoadedAtUtc` is stamped post-await (`loadedAtUtc`), letting secret-store latency extend cached authority beyond AD-5's 60-second bound and returning already-stale snapshots when fetch duration is `>= 60s`. Capture `fetchStartedUtc` before `GetSecretAsync`, fail closed if `fetchCompletedUtc < fetchStartedUtc` or `fetchCompletedUtc - fetchStartedUtc >= 60s`, validate against `fetchCompletedUtc`, stamp `_cachedLoadedAtUtc = fetchStartedUtc`, and add latency tests. |
| `OperatorIdentityArtifactPublisher.cs:231-243` & `OperatorArtifactChangeSummary.cs` — Persisted previous artifact deserialization failure silently ignored and unvalidated | high | patch | Verified: discarding `TryDeserialize` leaves `previousArtifact == null`, fabricating an all-`Added` audit diff on corrupted stored JSON, while unvalidated persisted JSON with nulls/duplicates throws unhandled exceptions in `OperatorArtifactChangeSummary.Compute` and ignores `previousArtifact.Revision != currentState.CurrentRevision`. Enable `RespectNullableAnnotations = true`, strictly deserialize and structurally validate persisted previous artifacts (permitting expired prior revisions so recovery publish succeeds) including revision equality, fail closed as `ArtifactMalformed` on failure, and add tests. |
| `OperatorIdentityArtifactPublisher.cs:211-229` — Concurrent revision advance misclassified as `NonMonotonicRevision` instead of `RevisionConflict` | medium | patch | Verified: line 173 enforces `validated.Revision == request.ExpectedCurrentRevision + 1`, so when `persistedRevision >= ExpectedCurrentRevision + 1`, line 211 (`validated.Revision <= persistedRevision`) intercepts before line 221 (`persistedRevision != request.ExpectedCurrentRevision`). Check `persistedRevision != request.ExpectedCurrentRevision` (`RevisionConflict`) first and add a test for stale `ExpectedCurrentRevision` when store already advanced to `N+1`. |
| `OperatorIdentityArtifactLookupTests.cs:415-455` — DI test duplicates registration calls instead of testing `MemoriesServerServiceCollectionExtensions.AddMemoriesServerServices` | medium | patch | Verified: `ServiceCollectionRegistration_ResolvesArtifactServicesWithReadOnlyDefaultStore` manually repeats the 9 registration calls in an isolated `ServiceCollection` instead of resolving services from the production composition root. Update the test to resolve from `EventStoreWebAppFactory` (`AddMemoriesServerServices`). |

Quick lens, pass 2 on 2026-12-08. Verdicts: 2 high, 0 medium, 1 low (rejected — plan-only prose, no code defect), 0 false, 0 maybe-false. Both verified code findings route to `patch` with zero public API surface changes.

| Finding | Verdict | Route | Verified evidence and disposition |
| :--- | :--- | :--- | :--- |
| `OperatorIdentityArtifactValidator.cs:318-322`, `ValidatedOperatorIdentityArtifact.cs:10-38`, `OperatorIdentityArtifactPublisher.cs:160-162,196-198,255-258` — `ValidateCore` stores caller's uncopied `OperatorIdentityArtifact` reference directly in `ValidatedOperatorIdentityArtifact.Source`, creating a TOCTOU window across `await ReadCurrentAsync` in `PublishAsync` and exposing mutable `List<T>` collections on the shared cached snapshot | high | patch | Verified: `ValidateCore` passed caller/deserialized `artifact` directly into `ValidatedOperatorIdentityArtifact.Source`, and `PublishAsync` re-read `validated.Source` after `await _publicationStore.ReadCurrentAsync(...)`. Defensively copy `Workloads`, `HumanOperators`, `ChannelRoutes`, and each entry's `AllowedLifecycleOperations` into `ImmutableArray<T>` inside `ValidateCore`, use `previousValidation.Value.Source` in `PublishAsync`, and add validation + TOCTOU publish regression tests. |
| `OperatorPrincipalClaimHelper.cs:45-84,109-164` — `TryExtractOperatorPrincipal` scans `principal.Claims` across all identities with `OrdinalIgnoreCase`, permitting unauthenticated secondary-identity claim injection, cross-identity `(iss, sub)` splicing, and non-OIDC `"ISS"`/`"SUB"` claim acceptance | high | patch | Verified: line 45 checked only primary identity authentication while line 119 scanned all `principal.Claims` (including unauthenticated secondary identities like those added by `ServerTenantClaimsTransformation`) with `OrdinalIgnoreCase` at line 124. Scope `iss`/`sub`/`ClaimTypes.NameIdentifier` extraction strictly to authenticated identities using `StringComparison.Ordinal`, require a single authenticated identity to attest both without cross-identity conflict while preserving all-identities case-insensitive tenant-claim denial, and add negative + compatibility tests. |
| `story-version-operator-identity-and-privileges-plan.md:117` — `## Design Notes` still cites `JsonStringEnumConverter<OperatorLifecycleOperation>(allowIntegerValues: false)` after pass-1 review replaced it with `OperatorLifecycleOperationJsonConverter` | low | rejected | Verified stale plan prose only (`OperatorIdentityArtifactJson.cs:140` already uses `OperatorLifecycleOperationJsonConverter`); rejected per review rule rejecting plan-only findings that name no defect or deviation in the code. |

## Design Notes

- **Single-writer secret-scope identity:** `OperatorIdentityArtifactPublisher` reads the sole authorized operator writer (`Issuer`, `Subject`) from `DaprClient.GetSecretAsync(options.SecretStoreName, options.WriterIdentitySecretKey)` (JSON `{ "issuer": "...", "subject": "..." }`) on every publish call rather than from `IConfiguration`, so ordinary configuration cannot elevate any caller to operator writer.
- **No-tenant-claim enforcement for operator principals:** `OperatorPrincipalClaimHelper` extracts normalized `(iss, sub)` from `ClaimsPrincipal` (`iss` claim; `sub` or `ClaimTypes.NameIdentifier`) and rejects any principal holding `memories:tenant`, `tenant_id`, `tenants`, `tid`, `tenant`, or configured `MemoriesServerAuthenticationOptions.TenantClaimName` (case-insensitive check) per AD-5 ("carrying no tenant claim by construction").
- **Freshness and concurrency:** `DaprOperatorIdentityArtifactReader` uses a `SemaphoreSlim` to serialize refreshes, checks `now - loadedAt >= TimeSpan.FromSeconds(60)` (and `expiresAtUtc <= now`, `publishedAtUtc > now`, `loadedAt > now`) via injected `TimeProvider`, and evicts stale state on reload failure so no stale artifact survives past 60 seconds.
- **Strict JSON deserialization:** `JsonSerializerOptions` sets `PropertyNameCaseInsensitive = false`, `UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow`, and `JsonStringEnumConverter<OperatorLifecycleOperation>(allowIntegerValues: false)` so injected fields, numeric enum spoofing, or casing drift fail closed.
- **Redacted diagnostics & audit logs:** Exception messages from Dapr/JSON are never echoed verbatim into `SanitizedMessage` or structured audit logs; only closed diagnostic codes, sanitized summaries, revision numbers, writer `(issuer, subject)`, review record metadata, and sorted affected IDs/tuples are emitted.

## Verification

**Discovery command (comparable native xUnit v3 Release `Test method:` unit):**
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo | rg -c "^    Test method:"` -- baseline: `2702` methods.

**Focused & required test commands:**
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -namespace Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact -noLogo` -- expected: all Story 34.8 unit and negative tests pass with 0 failures and 0 skips.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -noLogo` -- expected: existing server auth tests remain green.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Deployment.RouteSurfaceContractTests -noLogo` -- expected: 58-route surface contract passes unchanged.
- `dotnet build tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.WireContractRegisterTests -noLogo` -- expected: Story 34.33 wire contract register guard remains green.
- `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract` (after Release build of affected projects) or focused Release execution if sandbox sockets block VSTest.

**Superseded legacy governance gates (recorded per Story 34.1 precedent):**
- **Gate:** `tools/check-story-review-readiness.py`, `tools/check-story-file-scope.py`, `tools/check-story-slice-scope.py`, `tools/check-tenant-isolation-evidence.py`
- **Status:** Policy-superseded (deleted in commits `39d1ad8b` and `3ab602bb`)
- **Owner:** Hexalith.CiCd / Memories Maintainer
- **Replacement:** Manual Story Phase Ledger / `_bmad/custom/*` policy compliance plus `python3 references/Hexalith.Builds/check.py` before push
- **Scope impact:** No Story 34.8 product gate weakened; File Scope, File List, Change Log, Epic AC Verification, and Cross-Tenant Negative Evidence remain manually enforced and audited in review.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| :--- | :--- | :--- |
| 2026-09-12 proposed Epic 34 story reservations | `anti-template` | Problem inventory only; current PRD, architecture spine, and source govern this independently observable slice. |
| Previously registered Story 34.8 definition | `historical-reference-only` | Retain approved goal, ID, and clarified criteria approved on 2026-10-05. |
| `src/Hexalith.Memories.Server/Ingestion/EmbeddingSecretStore.cs` and `tests/Hexalith.Memories.Server.Tests/Authentication/*` | `current-narrow-pattern` | Dapr `GetSecretAsync` call pattern and authenticated principal test helpers only; whole-story shape is not reused. |

### Slice Proof

One protected, versioned AD-5 operator artifact and its bounded identity, privilege, and exact channel-route lookups plus single-operator-writer publication are the single independently demonstrable outcome. Its four criteria cover conforming lookup, fail-closed lookup, the single operator writer boundary (proven with negative tests using authenticated unprivileged and tenant-scoped principals), and observable redacted revision publication. Stories 34.41/34.42 (per-tenant grants), 34.44/34.48 (lifecycle endpoint operator enforcement), 34.9 (call-time admission), 34.43/34.46/34.47 (revocation enforcement), and 34.10 (pub/sub delivery admission) stay outside this slice.

### Remediation Runtime Checklist Applicability

`remediation runtime checklist: not applicable — no Dapr workflow orchestration/registration, shared/tenant state cleanup/dedup, or migration/rollback runtime surface is touched.` Re-verify from the actual diff during development and review.

### Epic AC Verification

Verified 2026-12-08 against `main` at `0e99156a66b5b3475654b8ca4f8fe3092346d311`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| "TenantAuthorizationMiddleware is a current Server component" | Existence / location | `test -f src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs` | File exists (`L1-58`), exit 0. Establishes location only. | `confirmed` |
| "AD-5 adopts one protected operator artifact for identity, privilege and authenticated-channel routing facts" (epic line 80 cited spine line 119) | Location / rule | `rg -n "One deployment-time artifact, the operator artifact" _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | Rule text is at line 147 (shifted from historical line 119 after spine updates), including `revocationMaxAgeSeconds = 60`, 10 lifecycle ops + AD-17 exemption (3), single operator writer, and AD-15 operator secret scope. | `confirmed` |
| "Execution consumes the completed Story 34.33 contract registration outcome wherever it introduces governed wire names" | Existence / dependency | `test -f src/Hexalith.Memories.Contracts/V1/WireContractRegister.json && test -f tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterTests.cs` | Both register and guard test exist, exit 0. Option A introduces no new V1 wire names. | `confirmed` |
| Current source has no AD-5 operator artifact, `system:*` principal mapping, or AD-15 operator secret scope | Existence / absence | `rg -n "system:" src/` and `rg -n "operator-secrets\|OperatorArtifact\|OperatorIdentity" src/ deploy/` | Zero matches in `src/` and `deploy/`; only `secretstore` and `access-telemetry-secrets` exist in `deploy/`. Confirmed implementation gap. | `confirmed` |
| "Read/publish access uses the adopted AD-15 operator secret scope through Dapr" | Existence / rule | `rg -n "### AD-15" _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | AD-15 is at lines 213–217 (`secretstores.hashicorp.vault` via Dapr; no direct OpenBao SDK in product code). Option A uses `DaprClient.GetSecretAsync` for reads and a provider-neutral `IOperatorArtifactPublicationStore` port for writes. | `confirmed` |

## Cross-Tenant Negative Evidence

**Surfaces:** `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/**` (tenant/operator authorization authority boundary).
**Tests:** `OperatorIdentityArtifactLookupTests.ResolveHumanOperator_RejectsAnyTenantClaimEvenForAllowlistedHumanOperator`, `OperatorIdentityArtifactLookupTests.Lookup_RejectsUnauthenticatedPrincipalAndIgnoresInjectedPrivilegeClaimsAndOrdinaryConfig`, `OperatorIdentityArtifactLookupTests.ResolveHumanOperator_RejectsUnauthenticatedSecondaryIdentitySplicedIdentitiesAndNonOrdinalClaimTypes`, `OperatorIdentityArtifactLookupTests.Reader_FailsClosedAndEvictsCacheWhenReloadFailsPast60SecondsWithoutLeakingSecrets`, `OperatorIdentityArtifactLookupTests.Reader_DelayedFetchExpires60SecondsAfterFetchStartAndSlowFetchFailsClosedWithoutCaching`, `OperatorIdentityArtifactLookupTests.Lookup_EnforcesExactOrdinalMatchingAndRejectsUnknownOrWildcardInputs`, `OperatorIdentityArtifactPublisherTests.PublishAsync_RejectsUnauthenticatedAndUnprivilegedAndInjectedCallersWithZeroStoreCalls`, `OperatorIdentityArtifactPublisherTests.PublishAsync_RejectsTenantScopedPrincipalEvenMatchingWriterIdentityWithZeroStoreCalls`, `OperatorIdentityArtifactPublisherTests.PublishAsync_RejectsWriterMismatchMissingReviewNonMonotonicRevisionAndReadOnlyStore`, `OperatorIdentityArtifactPublisherTests.PublishAsync_FailsClosedOnRevisionConflictAndSecretStoreFailureWithoutLeakingSecrets`, `OperatorIdentityArtifactPublisherTests.PublishAsync_RejectsCorruptedStructurallyInvalidOrHeaderMismatchedPersistedArtifactBeforeWrite`, `OperatorIdentityArtifactPublisherTests.PublishAsync_ClassifiesAlreadyCommittedNextRevisionAsRevisionConflictBeforeWrite`, `OperatorIdentityArtifactPublisherTests.PublishAsync_IgnoresCallerListMutationsDuringStoreRead_PreventingToctouBypass`, and `OperatorIdentityArtifactValidationTests` (wildcard, duplicate/ambiguous, malformed, numeric/comma-OR/cased/padded enum, expired/future, non-operator-scoped lifecycle operation rejection, and immutable snapshot defensive-copy verification).
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -namespace Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact -noLogo`
**Result:** Passed (`Total: 63, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0, Time: 0.870s`).

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md` -- plan, ledger, and evidence.
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/*.cs` -- AD-5 operator artifact models, validator, Dapr Secrets reader, lookup service, single-writer publisher, and structured audit logger.
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` -- DI registration for operator artifact options, reader, lookup, default read-only store, and publisher.
- `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/*.cs` -- unit, freshness, observability, and negative authorization tests.

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/HumanOperatorResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/IOperatorArtifactPublicationStore.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/IOperatorIdentityArtifactLookup.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/IOperatorIdentityArtifactPublisher.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/IOperatorIdentityArtifactReader.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactChangeSummary.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactDiagnosticCode.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactLogMessages.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactLookupResult.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactPublishRequest.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactPublishResult.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactReviewRecord.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactStoreReadResult.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactStoreWriteResult.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactWriterConfig.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorHumanPrincipalEntry.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifact.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactJson.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactOptions.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactPublisher.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactValidator.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorLifecycleOperation.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorLifecycleOperationJsonConverter.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorPrincipalClaimHelper.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorPrincipalIdentity.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorWorkloadEntry.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/PubSubCandidateRouteResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/PubSubChannelRouteEntry.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/PubSubChannelRouteKey.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/ReadOnlyOperatorArtifactPublicationStore.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/ValidateOperatorIdentityArtifactOptions.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/ValidatedOperatorIdentityArtifact.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/WorkloadIdentityResolution.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/OperatorIdentityArtifactPublisherTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/OperatorIdentityArtifactValidationTests.cs`

### File List Exclusions

- `references/Hexalith.Builds` — owner: Hexalith.CiCd / maintainer; pre-existing submodule worktree state predating Story 34.8 baseline (`0e99156a66b5b3475654b8ca4f8fe3092346d311`), untouched by this story.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-08 | create-story | Finalized v7 implementation plan for Story 34.8 incorporating maintainer decisions (Option A for transport, deploy freeze, and schema v1), Epic AC Verification, Historical Context Classification, Slice Proof, and baseline Release discovery. | `Hexalith.Memories.Server.Tests` Release, 2702 → 2702 native xUnit `Test method:` discovery records, phase +0, cumulative +0. Exact discovery command under Verification. | matched 1/1 against `0e99156a66b5b3475654b8ca4f8fe3092346d311` (`story-version-operator-identity-and-privileges-plan.md` untracked; pre-existing `references/Hexalith.Builds` submodule state excluded under File List Exclusions). |
| 2026-12-08 | dev-story | Implemented the AD-5 versioned operator identity artifact model, strict JSON serializer and fail-closed validator, 60-second `TimeProvider`-enforced Dapr Secrets reader, ordinal lookup service, AD-15 single-operator-writer publisher with redacted structured audit logging, Server DI registration with default read-only publication store, and 50 unit/freshness/observability/negative-security test cases. | `Hexalith.Memories.Server.Tests` Release, 2702 → 2730 native xUnit `Test method:` discovery records, phase +28, cumulative +28 (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo \| rg -c "^    Test method:"`). Executed: `OperatorArtifact` 50/50 passed; `Authentication` 138/138 passed (incl. `ServerEndpointAuthorizationTests` 46/46); `RouteSurfaceContractTests` 14/14 passed; `WireContractRegisterTests` 42/42 passed. | matched 39/39 against `0e99156a66b5b3475654b8ca4f8fe3092346d311` via `git status --short -uall` (34 new Server files, 1 modified DI registration, 3 new test files, 1 plan file; pre-existing `references/Hexalith.Builds` submodule state excluded under File List Exclusions). |
| 2026-12-08 | code-review | Completed Quick-lens review (final in-scope review chunk) and patched all 5 verified findings (3 high, 2 medium): strict ordinal `OperatorLifecycleOperationJsonConverter` + `RespectNullableAnnotations = true`, fetch-start 60s freshness stamping + slow-fetch/clock-regression guard, strict persisted-previous validation on publish with expired-revision recovery, `RevisionConflict` precedence, and production `EventStoreWebAppFactory` DI wiring test. Independently re-ran Release discovery, verification suites, one-type-per-file check, Epic AC Verification commands, and remediation-checklist applicability (`not applicable`). | `Hexalith.Memories.Server.Tests` Release, 2730 → 2735 native xUnit `Test method:` discovery records, phase +5, cumulative +33 from 2702 (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo \| rg -c "^    Test method:"`). Executed: `OperatorArtifact` 60/60 passed; `ServerEndpointAuthorizationTests` 46/46 passed; `RouteSurfaceContractTests` 14/14 passed; `TelemetryCollectionGuardTests` 12/12 passed; `WireContractRegisterTests` 42/42 passed. | matched 40/40 against `0e99156a66b5b3475654b8ca4f8fe3092346d311` via `git status --short -uall` (35 new Server files including `OperatorLifecycleOperationJsonConverter.cs`, 1 modified DI registration, 3 new test files, 1 plan file; pre-existing `references/Hexalith.Builds` submodule state excluded under File List Exclusions). |
| 2026-12-08 | code-review | Completed Quick-lens review pass 2 (final in-scope review chunk) and patched both verified high findings: defensive `ImmutableArray<T>` snapshot copy in `OperatorIdentityArtifactValidator.ValidateCore` + validated-source prior snapshot in `OperatorIdentityArtifactPublisher`, and authenticated-identity scoping + exact ordinal `"iss"`/`"sub"`/`ClaimTypes.NameIdentifier` matching in `OperatorPrincipalClaimHelper`; rejected 1 plan-only prose finding per review rule. Independently re-ran Release build, discovery, verification suites, one-type-per-file check (`35/35`), Epic AC Verification commands, and remediation-checklist applicability (`not applicable`). | `Hexalith.Memories.Server.Tests` Release, 2735 → 2738 native xUnit `Test method:` discovery records, phase +3, cumulative +36 from 2702 (`DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo \| rg -c "^    Test method:"`). Executed: `OperatorArtifact` 63/63 passed; `Authentication` 138/138 passed (incl. `ServerEndpointAuthorizationTests` 46/46); `RouteSurfaceContractTests` 14/14 passed; `TelemetryCollectionGuardTests` 12/12 passed; `WireContractRegisterTests` 42/42 passed. | matched 40/40 against `0e99156a66b5b3475654b8ca4f8fe3092346d311` via `git diff --name-status 0e99156a66b5b3475654b8ca4f8fe3092346d311 -- . ':!references/Hexalith.Builds'` (35 new Server files, 1 modified DI registration, 3 new test files, 1 plan file; pre-existing `references/Hexalith.Builds` submodule state excluded under File List Exclusions). |

## Code Review

### 2026-12-08 (Thorough 6-lens review — Chunk 1 of 2: Production, DI & Plan)

**Code review complete.** 4 `decision-needed` (all 4 resolved to `patch`: F2=Option A, F8=Option A, F10=Option A, F11=Option B), 27 total `patch`, 0 `defer`, 1 rejected. *(Chunk 1 of 2: `37/40` files, `0e99156a..501fe503` for `src/` and `_bmad-output/`; Chunk 2 covers the 3 test files under `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/` and must complete before ledger finalization.)*

- [ ] [Review][Patch] F2 (Decision resolved: Option A) — Expose `LoadedAtUtc` and computed `FreshUntilUtc` (`min(LoadedAtUtc + 60s, ExpiresAtUtc)`) on `ValidatedOperatorIdentityArtifact`, `WorkloadIdentityResolution`, `HumanOperatorResolution`, and `PubSubCandidateRouteResolution`, stamped from `fetchStartedUtc` in `DaprOperatorIdentityArtifactReader` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:29,171]
- [ ] [Review][Patch] F8 (Decision resolved: Option A) — Honor Maintainer Decisions 1–2, add a deferred-work owner entry in `_bmad-output/initiative-memories/deferred-work.md` for the AD-15 `operator-secrets` component + concrete writable `IOperatorArtifactPublicationStore` adapter + Dapr integration proof, and restore the approved ticket's AD-15 scope clause and `"supplies no complete FR44 or qualification credit"` non-claim in Story 34.8's `### Slice Proof` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md:158-160]
- [ ] [Review][Patch] F10 (Decision resolved: Option A) — Number `OperatorLifecycleOperation` enum members starting at `1` (`TenantProvisioning = 1 .. RetentionAccounting = 11`) so `default(OperatorLifecycleOperation)` (`0`) fails `Enum.IsDefined` automatically without widening the vocabulary [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorLifecycleOperation.cs:15-45]
- [ ] [Review][Patch] F11 (Decision resolved: Option B) — Validate `CandidateTenantId` with `TenantAuthorizationEndpointFilter.IsWellFormedTenantId` plus rejecting `TenantIdentifierValidator.ReservedPlatformNames` and `ReservedPlatformPrefixes` (deferring 20-char Crockford V1 cutover to Stories 34.52/34.50) [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactValidator.cs:317]
- [ ] [Review][Patch] F1 — Do not return pre-invalidation snapshot on mid-fetch `InvalidateCache()`, cap `GetSecretAsync` fetch duration at 60s, and guard `Dispose()` against in-flight `_refreshLock.Release()` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:64-195]
- [ ] [Review][Patch] F3 — Catch internal Dapr/store timeouts (`TaskCanceledException` when `!cancellationToken.IsCancellationRequested`) in all four fail-closed `catch` filters [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:95, OperatorIdentityArtifactPublisher.cs:200,285,349]
- [ ] [Review][Patch] F4 — Add mapped Entra ID / WS-Fed URI tenant claim `"http://schemas.microsoft.com/identity/claims/tenantid"` to `BuiltInTenantClaimTypes` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorPrincipalClaimHelper.cs:16-23]
- [ ] [Review][Patch] F5 — Reject invisible Unicode `Format`/BiDi chars, `U+2028`/`U+2029` line separators, unpaired surrogates, internal whitespace in identifiers (keeping spaces allowed in `Review.Summary`), and enforce bounded JSON/field/collection size caps [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactValidator.cs:476-497, OperatorPrincipalClaimHelper.cs:251-267, OperatorIdentityArtifactJson.cs]
- [ ] [Review][Patch] F6 — Permit clock-skewed prior `PublishedAtUtc > nowUtc` in `ValidatePersistedPrevious`, re-check `ExpiresAtUtc > _timeProvider.GetUtcNow()` after `ReadCurrentAsync` before `TryWriteAsync`, bound `Review.ApprovedAtUtc <= nowUtc` and `<= PublishedAtUtc` on new artifacts, and enforce `PublishedAtUtc >= previous.PublishedAtUtc` when prior is not future-skewed [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactValidator.cs:56-135,377-382, OperatorIdentityArtifactPublisher.cs:159-284]
- [ ] [Review][Patch] F7 — Invalidate `_reader` cache on uncertain `TryWriteAsync` failures/cancellations, guard `null` `currentState`/`writeResult` with `Refuse(PublicationStoreFailed, ...)`, remove unreachable line 221, and guard `long.MaxValue` overflow at line 173 [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactPublisher.cs:173,193-305]
- [ ] [Review][Patch] F9 — Complete Chunk 2 review (`tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/*.cs`, 3 files) before appending the final post-all-chunks `code-review` Change Log row or advancing Story 34.8 to `done` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md:6,194-248]
- [ ] [Review][Patch] F12 — Harden `ValidateOperatorIdentityArtifactOptions` against `/`, `\`, `..`, embedded whitespace, unbounded length, and case-insensitive key aliasing, and validate options in `DaprOperatorIdentityArtifactReader` and `OperatorIdentityArtifactPublisher` constructors [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/ValidateOperatorIdentityArtifactOptions.cs:18-66, DaprOperatorIdentityArtifactReader.cs:37-52, OperatorIdentityArtifactPublisher.cs:44-68]
- [ ] [Review][Patch] F13 — Escape delimiter characters in `OperatorPrincipalIdentity.ToDisplayKey()` and `PubSubChannelRouteKey.ToDisplayKey()`, return `ImmutableArray<string>` from `OperatorArtifactChangeSummary.Diff*`, and coalesce `next` collections symmetrically in `Compute` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorPrincipalIdentity.cs:35, PubSubChannelRouteKey.cs:41, OperatorArtifactChangeSummary.cs:42-172]
- [ ] [Review][Patch] F14 — Enforce `Enum.IsDefined(diagnosticCode)` in `OperatorArtifactStoreWriteResult.Failure`, `OperatorArtifactLookupResult.Failure`, and `OperatorArtifactPublishResult.Failure` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactStoreWriteResult.cs:41-52, OperatorArtifactLookupResult.cs:53-64, OperatorArtifactPublishResult.cs:89-108]
- [ ] [Review][Patch] F15 — Add issuer-differentiation (R10) unit and negative tests across validation, lookup, and single-writer publication [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorPrincipalIdentity.cs:19-31]
- [ ] [Review][Patch] F16 — Add negative test verifying `AuthorizeHumanLifecycleOperationAsync` returns `LifecycleOperationNotAllowed` for an allowlisted human operator requesting an ungranted operation [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs:140-167]
- [ ] [Review][Patch] F17 — Add `PubSubChannelRouteKey` `SubscribingComponent` mismatch/casing negative tests and distinct-component coexistence test [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/PubSubChannelRouteKey.cs:23-37]
- [ ] [Review][Patch] F18 — Add concurrency test verifying `DaprOperatorIdentityArtifactReader` generation-guarded cache invalidation during an in-flight `GetSecretAsync` call [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:78,166-192]
- [ ] [Review][Patch] F19 — Add tests for missing-key, empty, and whitespace secret payloads in `DaprOperatorIdentityArtifactReader` on cold load (`ArtifactUnavailable`) and post-60s reload (`ArtifactStale`) [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:111-127]
- [ ] [Review][Patch] F20 — Isolate mid-fetch (`fetchCompletedUtc < fetchStartedUtc` while `>= PublishedAtUtc`) and cached (`_cachedLoadedAtUtc > nowUtc`) clock-regression tests in `OperatorIdentityArtifactLookupTests` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/DaprOperatorIdentityArtifactReader.cs:130-140,207-211]
- [ ] [Review][Patch] F21 — Add negative test verifying `OperatorIdentityArtifactPublisher.PublishAsync` rejects expired, invalid-revocation-bound, and wildcard candidate artifacts with zero store calls [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactPublisher.cs:159-170]
- [ ] [Review][Patch] F22 — Add negative tests verifying `OperatorIdentityArtifactPublisher.TryResolveAuthorizedWriterAsync` rejects missing-key, malformed/unmapped JSON, and wildcard writer-config secrets as `OperatorWriterUnavailable` with zero store calls [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactPublisher.cs:359-370]
- [ ] [Review][Patch] F23 — Add `Story 34.1` and `Story 34.33` as `historical-reference-only` rows in `### Historical Context Classification` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md:138,141,150-156,174]
- [ ] [Review][Patch] F24 — Repair unlabelled stale counts in `## Implementation Notes` (`34` -> `35` single-type files, scope historical `dev-story` `2702 → 2730` / `50/50` totals, label line 96 as `pass 1`) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md:91,93,96]
- [ ] [Review][Patch] F25 — Record inline exact discovery command and file-reconciliation command in the `create-story` Change Log row and include `owner: Hexalith.CiCd / maintainer` inline for `references/Hexalith.Builds` in phase rows [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md:245-248]
- [ ] [Review][Patch] F26 — Record the `+7` external Story 34.6 discovery delta (`2702 + (36 + review-patch delta) + 7 = observed total`) and use a bounded Story 34.8 diff range when appending the final post-all-chunks `code-review` row after Chunk 2 [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-version-operator-identity-and-privileges-plan.md:7,248]
- [ ] [Review][Patch] F27 — Add `PublishedAtUtc`/`ExpiresAtUtc` to `RevisionPublished`, structured warning logs on lookup denials, and null-key guards returning `false` on `ValidatedOperatorIdentityArtifact.TryGet*` [src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorArtifactLogMessages.cs:84-106, OperatorIdentityArtifactLookupService.cs, ValidatedOperatorIdentityArtifact.cs:74-89]

#### Rejected
- **R28 (`intent-alignment`) — Live HTTP/Dapr/pub-sub/attribution consumer wiring:** `false` — rejected because the approved Story 34.8 ticket `Slice Proof`, epic dependency chain (`34.8 → ... → 34.44 → 34.41 → 34.42 → 34.9 → 34.10 → 34.48`), and `<frozen-after-approval>` plan (`plan:35-36,48-50`) explicitly assign live consumer enforcement and routing cutover to downstream stories.
