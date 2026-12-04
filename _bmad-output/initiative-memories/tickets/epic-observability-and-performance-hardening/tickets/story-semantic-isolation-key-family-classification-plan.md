---
type: "feature"
ticket: 8
title: "Semantic Isolation Key-Family Classification"
status: "done"
baseline_revision: "98e27534e5c9d0fbe84795228d5291868fb58b30"
v6_key: "24-8-semantic-isolation-key-family-classification"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/24-8-semantic-isolation-key-family-classification.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-24-8-semantic-isolation-key-family-classification.md"]
---

# Semantic Isolation Key-Family Classification

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Broad raw and natural-language semantic key scans currently treat markerless migration-staging and legacy hashes as active tenant evidence, creating false isolation failures.

**Approach:** Add an explicit semantic key-family classifier based on canonical key reconstruction and bounded record shape, then restrict tenant-marker evidence to proven active raw base/chunk and current-NL records while failing unknown or ambiguous shapes as classification gaps.

## Boundaries & Constraints

**Always:** Preserve Story 24.7 configured-dimension checks, active missing/foreign-marker fail-closed behavior, cursor cancellation, cross-endpoint deduplication, authorization, and read-only verification. Keep classification gaps distinct from marker mismatches and retain exact requested-tenant scope.

**Ask First:** Any public V1 response-shape change, new persisted discriminator field, migration-writer/lifecycle change, or change outside the mapped classifier, schema, verifier, focused tests, and lifecycle records.

**Never:** Classify by a broad prefix/suffix shortcut or tenant-marker presence; mutate/delete/reindex data; expose payloads; weaken unknown-family failure; implement Story 24.9 remediation semantics; modify the five pre-existing Story 24.6/submodule dirty paths.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Healthy coexistence | Active raw base/chunk and current NL plus markerless raw/NL staging and legacy NL | Only three active families enter marker evidence; non-active families are excluded | Verification passes when active markers are healthy |
| Active marker defect | Proven-active record has a missing or foreign `tenantId` | Existing fail-closed marker evidence remains | `SemanticIsolation` fails without mutation |
| Opaque-ID collision | Active ID resembles `staging:`, `nl:`, a version, or numeric chunk suffix | Stored identity and record shape reconstruct the active canonical key | No false staging/legacy exclusion |
| True non-active collision | Staging/legacy key resembles an active opaque ID | Stored identity reconstructs only its registered non-active family | Exclude from marker evidence |
| Unknown or contradictory shape | No unique registered family matches key plus record shape | Report an evidence-classification gap | Fail closed without inventing a marker mismatch |
| Cancellation | Cursor or bounded hash-field read is cancelled | Cancellation propagates and later reads stop | No mutation or swallowed cancellation |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs:43` -- canonical active, staging, and legacy builders; add exact collision-safe staging parsing/registration reuse without changing wire keys.
- `src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamily.cs` -- add the exhaustive active/non-active/unknown family model.
- `src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamilyClassifier.cs` -- add the single classifier/registry using canonical reconstruction and bounded hash fields.
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:222` -- classify broad-scan discoveries before marker checks; preserve dimensions, cancellation, deduplication, and read-only behavior.
- `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:594` -- read-only evidence for raw/NL staging shape and intentional absence of `tenantId`; do not change unless Ask First is approved.
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs:20` -- family totality, exact reconstruction, future-family failure, and opaque-ID collision matrix.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs:608` -- coexistence, active-marker failures, gaps, cancellation, counts, and no-mutation evidence.
- `tests/Hexalith.Memories.Server.Tests/Migration/RedisEmbeddingMigrationStoreTests.cs:25` -- pin staging provenance/shape and coexistence without lifecycle mutation.
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs:103` -- rerun the existing method-correct POST denial-before-dependency proof.
- `_bmad-output/initiative-memories/archive-v6/build-records/24-8-semantic-isolation-key-family-classification.md` and `sprint-status.yaml` -- reconcile baseline, phase ledger, evidence, File List/exclusions, and lifecycle status.

## Tasks & Acceptance

**Execution:**
- [x] `Infrastructure/SemanticKeyFamily*.cs` and `IndexSchemaDefinitions.cs` -- register every current family and classify exact canonical key plus record shape, returning unknown/ambiguous rather than guessing.
- [x] `Tenants/TenantIsolationVerifier.cs` -- apply classification before active-marker evidence and report gaps separately while remaining bounded, cancellable, deduplicated, and read-only.
- [x] Focused server tests -- implement the matrix, totality/future guard, migration coexistence, cancellation, no-mutation, and existing authorization evidence.
- [x] Story lifecycle records -- adopt the 122-case pre-change baseline, record the external build blocker separately, reconcile all eleven owned paths, the five specified pre-existing exclusions, and three concurrent workspace-user exclusions, and execute repository story/isolation gates.

**Acceptance Criteria:**
- Given every current semantic key shape, when classification runs, then exactly one explicit family is returned and only active raw base/chunk and current NL permit marker evidence.
- Given markerless staging/legacy records coexist with healthy active records, when verification runs, then they are excluded while missing/foreign markers on proven-active records still fail closed.
- Given reserved-looking opaque IDs, when classification runs, then canonical reconstruction plus record shape—not token parsing—keeps legitimate active keys active; unresolved evidence becomes a classification gap.
- Given an unregistered future namespace or migration shape, when schema/classifier guards and verification run, then classification fails closed and no staging or tenant data is mutated.

### Review Findings

- [x] [Review][Patch] Family-totality test partially compares the classifier registry against itself, so `Classify()`'s hardcoded dispatch could silently drift from the registry with no test catching it [tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs:267-270]
- [x] [Review][Patch] Public `TryParseSemanticStagingVersion`/`TryParseNaturalLanguageSemanticStagingVersion` throw `ArgumentException` instead of returning `false` for null/whitespace input, violating the Try-pattern convention on a public API surface [src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs:808-809]
- [x] [Review][Patch] No test exercises a natural-language record that also carries complete chunk fields; it falls through to `Unknown` correctly today but is unverified [src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamilyClassifier.cs:59-113]
- [x] [Review][Patch] `discriminatorValues[0..4]` magic positional indices are tied to `_semanticDiscriminatorFields` field order 30+ lines away with no compile-time safety, feeding tenant-isolation classification [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:594-601]
- [x] [Review][Patch] The new shared `CreateNoConnectedRedisServerException` helper extraction touches the pre-existing syntactic scan path, outside this story's declared "semantic classification" File Scope wording; message-only, no behavior change [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:504]
- [x] [Review][Patch] `SemanticKeyFamily.Ambiguous` branch has no reachable/passing test proving it fires; three independent review layers converged on this [src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamilyClassifier.cs:115-120]
- [x] [Review][Defer] Transient Redis exception during the second of two sequential semantic scans discards already-collected first-scan evidence, downgrading to a generic "backend unavailable" result [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:343-397] — deferred, pre-existing pattern predating Story 24.8
- [x] [Review][Defer] `Remediation` text always prioritizes classification-gap wording over marker-mismatch (or dimension-mismatch) wording when both co-occur in the same check [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:365-377] — deferred; this diff did not close the pre-existing carried-forward ledger item `24.6-F8-W9` ("dual remediation when classification gap and dimension mismatch co-occur"), which already names Story 24.8 as its natural closure point
- [x] [Review][Defer] The two-round-trip discriminator read (`HashGetAsync` + separate `HashExistsAsync`) was not folded into one batched call [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:578-585] — deferred; this diff did not close the pre-existing carried-forward ledger item `24.6-F8-W7`, which already names Story 24.8 as its natural closure point

## Spec Change Log

- 2026-08-17 — Implemented the approved family registry/classifier, bounded verifier integration, exact staging reconstruction, focused matrix, migration-shape proof, and lifecycle evidence without changing the frozen intent or migration writer.
- 2026-08-17 — Closed independent implementation-verification findings: registered every declared semantic key-prefix constant to a classifier disposition, preserved the exact pre-24.8 remediation outside classification gaps, corrected authorization evidence, and reconciled the complete 19-path worktree as ten owned paths plus nine exclusions.
- 2026-08-17 — Applied all Step 4 patch findings: tightened active chunk provenance to canonical positive spans, bounded exact read-command evidence, completed the active marker and cancellation matrices, preserved mixed diagnostics, and classified WRONGTYPE discriminator reads as gaps. Recorded the review's Redis-timeout finding as a deferral without modifying the frozen intent.

## Review Findings

- **Applied patches:** canonical chunk numeric/span proof; exact Redis/FalkorDB read-only call assertions; missing/foreign marker evidence for raw base, raw chunk, and current NL; mixed classification-gap/marker evidence; pending cursor and HEXISTS cancellation; and WRONGTYPE handling for both bounded discriminator reads.
- **Deferred:** `RedisTimeoutException` can still escape the verifier's structured backend-unavailable contract. The workflow-owned record is appended to `deferred-work.md`; no timeout behavior was changed by Story 24.8.
- **Disposition:** no intent gap or bad-spec loopback, no frozen-section change, and no Story 24.9 remediation redesign.

## Design Notes

Classification first reads only discriminator fields (`memoryUnitId`, `tenantId`, semantic/NL/chunk shape fields), never vector or content payloads. It rebuilds candidate keys through canonical builders and accepts exactly one family. Marker presence is evaluated only after an active classification, so a markerless active record still fails while a markerless staging record does not masquerade as contamination. Remediation runtime checklist category 4 applies at the staging-preservation boundary: focused evidence must prove the verifier performs no writes, deletes, transactions, alias changes, or index changes.

## Verification

**Commands:**
- `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: zero warnings/errors, or the exact pre-existing Builds-catalog blocker recorded separately without weakening the gate.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests -class Hexalith.Memories.Server.Tests.Migration.RedisEmbeddingMigrationStoreTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` -- expected: all focused cases pass with zero skips and runner-derived phase counts.
- `python3 tools/check-story-file-scope.py --story-key 24-8-semantic-isolation-key-family-classification --changed-files-file /tmp/hexalith-story-24-8-owned-paths.txt && python3 tools/check-story-slice-scope.py --story-key 24-8-semantic-isolation-key-family-classification --changed-files-file /tmp/hexalith-story-24-8-scope-paths.txt --require-record && python3 tools/check-tenant-isolation-evidence.py --story-key 24-8-semantic-isolation-key-family-classification --changed-files-file /tmp/hexalith-story-24-8-scope-paths.txt && python3 tools/check-story-review-readiness.py --story-key 24-8-semantic-isolation-key-family-classification --changed-files-file /tmp/hexalith-story-24-8-scope-paths.txt` -- expected: file-scope passes over the eleven owned paths, and every complete-set lifecycle/evidence gate passes over the full baseline-to-worktree set including machine-readable exclusions.
- `git diff --check` -- expected: no whitespace errors.

**Observed 2026-08-17:**

- The normal build command reached the compiler but remained blocked by inherited `StackExchange.Redis` 3.1.13 catalog diagnostics: `CS0618` in `TenantExportService.cs` and the existing no-server exception path in `TenantIsolationVerifier.cs`, plus `SER301` in `ReleaseDedupKeyIfOwnedActivity.cs`. A diagnostic build demoting exactly `CS0618;SER301` succeeded with 104 warnings and 0 errors in 13.24 seconds; this is compile evidence, not a replacement for the blocked normal gate.
- The final exact four-class focused command passed **161/161** test cases with 0 failures or skips in 7.784 seconds. The comparable pre-change run passed **122/122**, yielding a runner-derived cumulative delta of **+39** and a Step 4 phase delta of **+13** over the prior 148-case lane. Coverage now includes canonical positive-span chunks, all six active marker cells, mixed defects, both WRONGTYPE discriminator reads, pending cursor/HMGET/HEXISTS cancellation, exact read-only command arguments, and the schema/enum/disposition guards.
- Story file-scope passed against all eleven owned Story 24.8 paths. Slice-scope and tenant-isolation evidence passed, and story review-readiness passed against the complete 19-path baseline-to-worktree set: eleven File List paths plus eight machine-readable workspace-user exclusions.

## Suggested Review Order

**Verifier evidence flow**

- Classify each discovered hash before any tenant-marker evidence is trusted.
  [`TenantIsolationVerifier.cs:547`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L547)

- Keep classification gaps distinct while preserving ordinary marker remediation.
  [`TenantIsolationVerifier.cs:365`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L365)

**Canonical provenance**

- Reconstruct exact active and non-active candidates from stored identity and bounded shape.
  [`SemanticKeyFamilyClassifier.cs:34`](../../../../../src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamilyClassifier.cs#L34)

- Bind every declared semantic namespace to an explicit family disposition.
  [`IndexSchemaDefinitions.cs:22`](../../../../../src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs#L22)

- Recover staging versions only when canonical builders reproduce the complete key.
  [`IndexSchemaDefinitions.cs:351`](../../../../../src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs#L351)

- Keep active, staging, legacy, unknown, and ambiguous outcomes exhaustive.
  [`SemanticKeyFamily.cs:9`](../../../../../src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamily.cs#L9)

**Boundary proofs**

- Pin missing and foreign markers across every active semantic family.
  [`TenantIsolationVerifierTests.cs:697`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L697)

- Prove healthy active records coexist with markerless staging and legacy hashes.
  [`TenantIsolationVerifierTests.cs:750`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L750)

- Preserve mixed gap and active-marker evidence without mutation.
  [`TenantIsolationVerifierTests.cs:855`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L855)

- Exercise WRONGTYPE and cancellation boundaries through the real verifier flow.
  [`TenantIsolationVerifierTests.cs:895`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L895)

- Guard namespace registration, enum totality, and active-marker disposition together.
  [`IndexSchemaDefinitionsTests.cs:247`](../../../../../tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs#L247)

- Pin canonical markerless migration writes without lifecycle mutation.
  [`RedisEmbeddingMigrationStoreTests.cs:122`](../../../../../tests/Hexalith.Memories.Server.Tests/Migration/RedisEmbeddingMigrationStoreTests.cs#L122)

**Lifecycle evidence**

- Reconcile phase counts, build blocker, owned paths, and exclusions.
  [`24-8-semantic-isolation-key-family-classification.md:92`](../../../archive-v6/build-records/24-8-semantic-isolation-key-family-classification.md#L92)

- Carry the pre-existing Redis-timeout contract gap forward explicitly.
  [`deferred-work.md:3389`](../../../deferred-work.md#L3389)

- Present Story 24.8 as ready for independent review.
  [`sprint-status.yaml:428`](../../../archive-v6/sprint-status.yaml#L428)

## Original planning acceptance criteria

1. Active raw base/chunk, active current-NL, raw/NL staging, and legacy nested-NL shapes receive explicit classifications; only proven active raw and current-NL records enter active marker evidence.
2. Markerless staging and legacy records do not become marker-mismatch evidence, while markerless or foreign-marked proven-active records still fail closed.
3. Canonical namespace provenance and record shape—not broad prefix/suffix shortcuts—classify opaque, colon-bearing memory-unit identifiers; collision-shaped tests prevent legitimate active keys from being excluded, and ambiguity is reported as an evidence-classification gap rather than an invented marker mismatch.
4. Unknown future namespaces fail a schema/architecture guard, and verification neither deletes nor mutates Story 21.9 staging state.

## Prior builds

### 24-8-semantic-isolation-key-family-classification.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/24-8-semantic-isolation-key-family-classification.md`. This is earlier evidence, not a second plan.

# Story 24.8: Semantic Isolation Key-Family Classification

Status: done

Owner: Developer and Murat / Test Architect

Implementation source: [Story 24.8 implementation spec](../../../archive-v6/build-records/spec-24-8-semantic-isolation-key-family-classification.md).
The approved requirements remain canonical here; implementation tasks, executable evidence, and lifecycle reconciliation are maintained in the linked spec and recorded below.

## Story

As an operator,
I want tenant-marker scans limited to proven active semantic key families,
so that migration staging and legacy hashes do not create false isolation failures.

## Acceptance Criteria

1. Given active raw base/chunk hashes, active current-NL hashes, raw/NL migration staging hashes, and legacy nested-NL hashes, when semantic family classification runs, then every shape has one explicit classification and only proven active raw base/chunk and current-NL hashes enter active tenant-marker evidence.
2. Given markerless staging or legacy hashes coexist with healthy active hashes, when verification runs, then those non-active families are excluded from marker-mismatch evidence, while a markerless or foreign-marked proven-active hash still fails closed.
3. Given memory-unit identifiers are opaque and may contain colon-delimited text that resembles `staging:`, `nl:`, a version, or a chunk suffix, when classification runs, then canonical namespace provenance and record shape—not a broad prefix or suffix shortcut—decide the family. Collision-shaped opaque-ID tests prove a legitimate active key is not excluded as staging or legacy. If provenance cannot distinguish a key, the verifier reports an evidence-classification gap rather than inventing an active-marker mismatch.
4. Given a future semantic namespace or Story 21.9 migration state is introduced, when verifier, schema, and migration tests run, then unknown families fail the classification guard and the verifier never deletes, mutates, or treats staging state as active evidence.

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Stories 21.3 and 21.9 | `current-narrow-pattern` | Reuse canonical legacy/current/staging builders and migration ownership, after verifying them against current source. |
| Story 24.3 | `historical-reference-only` | Preserve fail-closed active marker checks; correct only evidence membership and classification wording. |
| Broad `keyPrefix + "*"` scan | `anti-template` | Use only to reproduce the false-positive baseline; never use it as an active-family classifier. |
| Prefix-only staging/legacy parsing | `anti-template` | Use only as a negative test oracle because opaque memory-unit IDs can mimic reserved-looking suffixes. |
| Story 20.2 | `current-narrow-pattern` | Re-run denial-before-dependency evidence for the tenant verifier surface. |

## Slice Proof

- One independently demonstrable outcome: collision-safe membership in active semantic marker evidence.
- Demonstration boundary: a focused inclusion/exclusion matrix covers active raw base/chunk, current NL, raw/NL staging, legacy nested NL, unknown families, and opaque-ID collision shapes.
- Excluded: missing-versus-foreign remediation wording, data backfill, vector dimensions, graph proof, and physical isolation enforcement.

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/24-8-semantic-isolation-key-family-classification.md` — UPDATE lifecycle, evidence, phase ledger, scope, and File List.
- `_bmad-output/initiative-memories/deferred-work.md` — UPDATE only with the workflow-generated Story 24.8 review deferral.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-8-semantic-isolation-key-family-classification.md` — ADD the approved implementation contract and verification record.
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` — UPDATE only through workflow status synchronization.
- `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs` — UPDATE exact canonical staging reconstruction helpers.
- `src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamily.cs` — ADD the exhaustive semantic family model.
- `src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamilyClassifier.cs` — ADD the bounded, collision-safe family registry and classifier.
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` — UPDATE semantic classification before tenant-marker evidence; also extracts the pre-existing syntactic-scan's connectivity-exception construction into the shared `CreateNoConnectedRedisServerException` helper (message-only, no behavior change) so the new semantic scan can reuse it.
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` — UPDATE only if method-correct denial-before-dependency evidence requires it.
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs` — UPDATE family totality, exact reconstruction, future-family, and opaque-ID coverage.
- `tests/Hexalith.Memories.Server.Tests/Migration/RedisEmbeddingMigrationStoreTests.cs` — UPDATE markerless staging shape and no-lifecycle-mutation evidence.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs` — UPDATE coexistence, marker failure, classification gap, cancellation, deduplication, and read-only coverage.

## Dev Notes

The implementation must establish provenance without assuming `ValidateMemoryUnitId` restricts colons: it currently validates nonblank input only. A bare key prefix cannot distinguish a raw active memory-unit ID shaped like `staging:{version}:{id}` from a staging key. Use canonical builders plus authoritative migration/index or record metadata and field shape; unresolved ambiguity is an evidence-classification gap, not proof of a tenant-marker mismatch. Add a schema/architecture guard so future families must be registered explicitly.

Affected tenant-sensitive surfaces are `TenantIsolationVerifier`, `IndexSchemaDefinitions`, semantic index/schema registration, `RedisEmbeddingMigrationStore`, migration marker evidence, and tenant verification output. Completion must retain Story 20.2 denial-before-dependency evidence and Story 24.3 fail-closed active-marker evidence. Planned results are `pending` and block `done` until executed.

### Epic AC Verification

Verified 2026-08-04 against `e902181dcdce599187e74fd2c3c9b12f995dcc18`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| Story 24.3 broad raw/NL scan patterns overlap staging and legacy namespaces. | implementation | `rg -n 'SemanticKeyPrefixSuffix|LegacyNaturalLanguageSemanticKeyPrefixSuffix|Staging.*KeyPrefix' src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs` | Current constants nest staging and legacy shapes beneath broad active prefixes. | confirmed |
| Migration staging hashes omit the `tenantId` field used by verifier marker evidence. | implementation | `sed -n '595,678p' src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs` | Both staging write entry lists omit `tenantId`. | confirmed |
| Opaque memory-unit IDs make prefix-only family classification ambiguous. | implementation | `rg -n 'ValidateMemoryUnitId|ThrowIfNullOrWhiteSpace' src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs` | Validation requires nonblank text but does not reserve colon-delimited namespace tokens. | confirmed |

## Cross-Tenant Negative Evidence

- **Surfaces:** `TenantIsolationVerifier`, semantic key/index routing, `IndexSchemaDefinitions`, migration staging storage, and tenant marker evidence.
- **Tests:** `TenantIsolationVerifierTests.VerifyAsync_MarkerlessStagingAndLegacyKeys_DoNotReportActiveMismatch`, `IndexSchemaDefinitionsTests.SemanticFamilyClassifier_ReservedLookingOpaqueId_UsesStoredIdentityAndCanonicalReconstruction`, `RedisEmbeddingMigrationStoreTests.StagingSemanticWrites_UseCanonicalMarkerlessShapesWithoutLifecycleMutation`, and `ServerEndpointAuthorizationTests.TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies`.
- **Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests -class Hexalith.Memories.Server.Tests.Migration.RedisEmbeddingMigrationStoreTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` (2026-08-17 runner).
- **Result:** passed 2026-08-17 — the final required four-class lane passed 161/161 test cases with zero failures or skips in 7.784 seconds. It covered healthy active/staging/legacy coexistence, missing and foreign markers across all active families, reserved-looking opaque identifiers, canonical positive-span chunk provenance, true non-active collisions, mixed and WRONGTYPE classification gaps, schema namespace registration coverage, cursor/HMGET/HEXISTS cancellation, cross-endpoint deduplication, markerless migration storage, exact read-only Redis/FalkorDB commands, no mutation, exact pre-24.8 remediation preservation outside classification gaps, and the existing denial-before-dependency proof.

## Planned Verification

The `net10.0` commands document the August 2026 runs. For the current focused migration
check, build Server.Tests in Debug and use the `net11.0` command below.

| Focused evidence | Command | Required result | Status |
| :--------------- | :------ | :-------------- | :----- |
| Family inclusion/exclusion matrix | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests` | Active families are included; staging/legacy excluded; unknown and opaque-ID collision cases fail safely without false marker-mismatch claims. | passed 2026-08-17 — covered by the 161/161 combined lane with zero failures/skips; all six active-family marker cells, canonical chunk discriminators, mixed/WRONGTYPE gaps, and every declared semantic key-prefix registration are pinned |
| Migration coexistence | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Migration.RedisEmbeddingMigrationStoreTests.StagingSemanticWrites_UseCanonicalMarkerlessShapesWithoutLifecycleMutation -method Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests.VerifyAsync_MarkerlessStagingAndLegacyKeys_DoNotReportActiveMismatch` | The migration store writes both markerless staging families and leaves the active migration marker intact. The verifier classifies staging keys without reporting active marker contamination or issuing mutation calls. | Passed 2/2 on 2026-11-23 |
| Story 20.2 denial-before-dependency | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` | Unauthorized tenant verification is denied before Redis/config dependencies where applicable. | passed 2026-08-17 — existing authorization class was included in the 161/161 combined lane; exact method `TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies` passed |

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-08-17 | create-story | Adopted the canonical phase ledger at the implementation handoff, linked the approved implementation spec, aligned the story baseline and lifecycle status, and preserved the approved Story and Acceptance Criteria unchanged. Owner: Amelia / Developer. Earlier deltas are not reconstructed; this runner-observed point is the story baseline. | Phase delta **+0 test cases**; cumulative story delta **+0**. Baseline discovery: **122 test cases**, 0 failed, 0 skipped. Command: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests -class Hexalith.Memories.Server.Tests.Migration.RedisEmbeddingMigrationStoreTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. | `matched 2/2` against baseline `98e27534e5c9d0fbe84795228d5291868fb58b30`: the canonical story and approved implementation spec were the pre-implementation lifecycle artifacts. The five inherited Story 24.6/submodule paths listed below were explicitly excluded. |
| 2026-08-17 | dev-story | Added an exhaustive semantic family registry and collision-safe classifier using exact canonical key reconstruction plus bounded hash shape; classified before marker evidence; excluded proven markerless staging/legacy records; failed unknown or ambiguous evidence separately; preserved configured dimensions, cancellation, deduplication, authorization, and read-only behavior; preserved the exact pre-24.8 remediation for ordinary failures; and added the full matrix, schema namespace guard, and migration-shape proofs. | Phase delta **+26 test cases**; cumulative story delta **+26**. The comparable four-class xUnit lane increased **122 -> 148 test cases** and the final run passed 148/148 with 0 failures/skips in 8.089 seconds. Normal build remained blocked only by the inherited `StackExchange.Redis` 3.1.13 catalog diagnostics `CS0618` and `SER301`; a diagnostic build demoting exactly those two known catalog diagnostics completed with 0 errors. | `matched 19/19` against baseline `98e27534e5c9d0fbe84795228d5291868fb58b30`: all ten Story 24.8 File List paths plus nine named workspace-user exclusions cover the complete baseline-to-worktree set. The overlapping sprint-status path owns only the 24.8 row and 2026-08-17 synchronization; concurrent Story 24.6/24.7 content remains user-owned. |
| 2026-08-17 | code-review | Applied the complete Step 4 patch set without changing frozen intent: required canonical positive chunk spans, made non-canonical numeric discriminator text unknown, converted WRONGTYPE discriminator reads into distinct fail-closed gaps, pinned all active marker cells and mixed defects, covered cursor and HEXISTS cancellation, and restricted no-mutation evidence to exact verifier read commands/arguments. Recorded the independently triaged Redis timeout issue as one workflow deferral. | Phase delta **+13 test cases**; cumulative story delta **+39**. The comparable four-class lane increased **148 -> 161 test cases** during review (**122 -> 161** cumulative) and passed 161/161 with 0 failures/skips in 7.784 seconds. Normal build remained blocked only by three inherited `CS0618` diagnostics and one inherited `SER301`; the exact diagnostic compile succeeded with 104 warnings and 0 errors in 13.24 seconds. | `matched 19/19` against baseline `98e27534e5c9d0fbe84795228d5291868fb58b30`: all eleven Story 24.8 File List paths plus eight named workspace-user exclusions cover the complete baseline-to-worktree set. `deferred-work.md` is now an overlapping Story-owned review output; its pre-existing content was preserved. |
| 2026-08-31 | code-review | Ran a second, independent code-review pass (6 parallel adversarial layers plus orchestrator-level remediation-checklist, epic-AC, and review-readiness re-derivation). Applied all 6 confirmed `patch` findings without changing frozen intent: made `TryParseStagingVersion` return `false` instead of throwing for invalid tenant/memory-unit-id input; replaced the tautological registry-vs-itself totality assertion with an independent enum-derived comparison; added a test for the untested NL+complete-chunk-field shape; replaced magic `discriminatorValues[0..4]` indices with named constants; documented the provably-unreachable-under-current-design `Ambiguous` branch; and noted the shared `CreateNoConnectedRedisServerException` extraction in the File Scope wording. Deferred 3 findings to `deferred-work.md`, two of which cross-reference the pre-existing carried-forward ledger items `24.6-F8-W7` and `24.6-F8-W9` (already named Story 24.8 as their natural closure point but left open by both code-review passes). | Phase delta **+5 test cases**; cumulative story delta **+44**. The comparable four-class lane increased **161 -> 166 test cases** and passed 166/166 with 0 failures/skips in 7.72 seconds. Normal build succeeded with **0 warnings, 0 errors** (the previously inherited `CS0618`/`SER301` catalog diagnostics are no longer present in the tree). Command: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests -class Hexalith.Memories.Server.Tests.Migration.RedisEmbeddingMigrationStoreTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. | `matched 11/11` against baseline `98e27534e5c9d0fbe84795228d5291868fb58b30`: all eleven Story 24.8 File List paths reconcile; no new paths were added or removed by this review round. On `main`, `baseline_commit..HEAD` now spans unrelated intervening branch history (per `story-phase-ledger.md`'s documented default-branch limitation) and was not used for this comparison; the reconciliation is scoped to the story's own File List paths, consistent with the prior two rows' method. `python3 tools/check-story-review-readiness.py --story-key 24-8-semantic-isolation-key-family-classification --changed-files-file <these 11 paths>` exited `0`: `C1: all 11 changed paths are declared`; `check-story-file-scope.py`, `check-story-slice-scope.py --require-record`, and `check-tenant-isolation-evidence.py` all passed on the same input. |

### Final Gate Evidence

- Build gate: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` — blocked 2026-08-17 by the inherited `StackExchange.Redis` 3.1.13 catalog diagnostics `CS0618` in `TenantExportService.cs` and `TenantIsolationVerifier.cs`, plus `SER301` in `ReleaseDedupKeyIfOwnedActivity.cs`; no Story 24.8 compile error remained. Re-run 2026-08-31: succeeded with **0 warnings, 0 errors** in 25.25 seconds — the inherited catalog diagnostics are no longer present in the tree (resolved by unrelated intervening work), so the previously-blocked gate is now clean.
- Diagnostic compile: the same command with `-p:WarningsNotAsErrors=CS0618%3BSER301 -clp:ErrorsOnly` — succeeded 2026-08-17 with 104 warnings and 0 errors in 13.24 seconds; superseded by the clean 2026-08-31 normal build gate above.
- Focused lane: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests -class Hexalith.Memories.Server.Tests.Migration.RedisEmbeddingMigrationStoreTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` — final run 2026-08-31 passed **166/166**, 0 failed/skipped, in 7.72 seconds.
- Story gates: file-scope validation passed for the eleven owned paths; slice-scope and tenant-evidence validation passed; review-readiness passed 2026-08-31 against the eleven File List paths (`C1: all 11 changed paths are declared`) — see the 2026-08-31 Change Log row for the default-branch cumulative-diff scoping note.
- Whitespace: `git diff --check` passed 2026-08-31 with no whitespace errors after CRLF-policy normalization of all files touched by the second code-review pass.

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/24-8-semantic-isolation-key-family-classification.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-8-semantic-isolation-key-family-classification.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs`
- `src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamily.cs`
- `src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamilyClassifier.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs`
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Migration/RedisEmbeddingMigrationStoreTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs`

### File List Exclusions

- `_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md` — owner: workspace user; pre-existing unrelated Story 24.6 lifecycle work explicitly preserved and not owned by Story 24.8.
- `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md` — owner: workspace user; concurrent unrelated Story 24.7 lifecycle work explicitly preserved and not owned by Story 24.8.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-eighth-pass-action-item-closure.md` — owner: workspace user; pre-existing unrelated Story 24.6 review work explicitly preserved and not owned by Story 24.8.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md` — owner: workspace user; pre-existing unrelated Story 24.6 specification work explicitly preserved and not owned by Story 24.8.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md` — owner: workspace user; concurrent unrelated Story 24.7 action-item closure explicitly preserved and not owned by Story 24.8.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md` — owner: workspace user; concurrent unrelated Story 24.7 specification work explicitly preserved and not owned by Story 24.8.
- `references/Hexalith.Builds` — owner: workspace user; pre-existing unrelated submodule work explicitly preserved and not owned by Story 24.8.
- `references/Hexalith.FrontComposer` — owner: workspace user; pre-existing unrelated submodule work explicitly preserved and not owned by Story 24.8.
