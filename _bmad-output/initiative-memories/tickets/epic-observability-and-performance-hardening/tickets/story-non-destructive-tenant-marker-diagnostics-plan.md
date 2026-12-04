---
type: "feature"
ticket: 9
title: "Non-Destructive Tenant-Marker Diagnostics"
status: "done"
baseline_revision: "bcfd84012f346efc83fa1f13b1dbe3413ef6f52a"
v6_key: "24-9-non-destructive-tenant-marker-diagnostics"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-24-9-non-destructive-tenant-marker-diagnostics.md"]
---

# Non-Destructive Tenant-Marker Diagnostics

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** For a proven-active semantic hash, missing and foreign `tenantId` markers share one `markerMismatches` list and one shared `Remediation` string in `TenantIsolationVerifier`; foreign markers are not distinguished from missing markers in `Details`, and the shared marker-mismatch `Remediation` branch still tells operators to "remove mismatched target-prefix hashes" — the exact blanket-deletion guidance this story must stop giving.

**Approach:** Carry a missing-vs-foreign kind alongside each marker-evidence entry captured in `ScanSemanticHashPrefixForTenantEvidenceAsync`, then branch `CheckSemanticIsolationAsync`'s `Details`/`Remediation` construction on that kind so foreign markers read as confirmed mismatch/possible contamination and missing markers read as incomplete evidence, each with distinct non-destructive remediation naming the exact key. Leave the classification-gap and dimension-mismatch branches, the V1 JSON shape, and Story 24.8's classifier untouched.

## Boundaries & Constraints

**Always:** Preserve Story 24.8's classify-before-marker-evidence ordering, fail-closed behavior on every path, cursor cancellation, cross-endpoint deduplication, authorization, read-only verification (no writes/deletes/reindex), and the `TenantIsolationCheckResult.Details`/`Remediation` plain-string V1 shape.

**Ask First:** Whether to also resolve deferred ledger item `24.6-F8-W9` (classification-gap vs. dimension-mismatch `Remediation` suppression when both co-occur) while touching the same ternary — it is a different axis than this story's AC and not required to close it.

**Never:** Recommend blanket prefix/hash deletion in any marker `Remediation` text; mutate, delete, or reindex tenant data; expose payload/vector content in `Details`; change the public V1 JSON response shape; reimplement Story 24.8 family classification; modify the syntactic-only `ScanHashPrefixForTenantFieldMismatchesAsync` scanner (a separate, non-semantic check outside this AC's `SemanticIsolation` scope).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Foreign marker on proven-active record | Active raw/NL semantic hash has a non-empty `tenantId` differing from the requested tenant | `SemanticIsolation` fails; `Details` states confirmed marker mismatch/possible contamination, naming the exact key, expected tenant, and observed tenant | No payload/vector data included |
| Missing marker on proven-active record | Active raw/NL semantic hash has no `tenantId` field | `SemanticIsolation` still fails closed; `Details` classifies the result as incomplete evidence, not confirmed leakage | No payload/vector data included |
| Remediation for foreign marker | Foreign-marker `Details` present | `Remediation` directs inspecting/quarantining the named key, then tenant-scoped marker repair or reindex only after provenance verification | Never recommends blanket prefix deletion |
| Remediation for missing marker | Missing-marker `Details` present | `Remediation` gives wording distinct from the foreign-marker case, same non-destructive inspect/quarantine pattern | Never recommends blanket prefix deletion |
| Mixed markers in one check | Both missing and foreign markers found across scanned keys in the same verification | Both distinct diagnoses are preserved in `Details`/`Remediation`, not collapsed into one generic message | Existing classification-gap handling unaffected |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:602-645` -- `ScanSemanticHashPrefixForTenantEvidenceAsync`: classifies each hash via `SemanticKeyFamilyClassifier.Classify` (602) before marker checks, excludes non-active families (618-622), and captures missing-marker (633-638) and foreign-marker (640-645) entries into one shared `markerMismatches` list with no kind distinction today.
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:369-385` -- `CheckSemanticIsolationAsync`: merges classification-gap and marker-mismatch problems into one `problems` list; the `Remediation` ternary (382-384) keys only on `hasClassificationGap`, and its non-gap branch currently ends "...and remove mismatched target-prefix hashes" — the anti-template phrase AC3 forbids continuing.
- `src/Hexalith.Memories.Server/Infrastructure/SemanticKeyFamily.cs:9`, `SemanticKeyFamilyClassifier.cs:34,134` -- `Classify(...)` and `IsActiveMarkerEvidenceFamily(...)`, the existing Story 24.8 integration points; call, do not reimplement.
- `src/Hexalith.Memories.Contracts/V1/TenantIsolationCheckResult.cs:21,25` -- `Details`/`Remediation` are plain nullable strings with `JsonIgnore(WhenWritingNull)`; no shape change needed.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs:609-633,667-688,690-747,827,855` -- existing foreign/missing/classification-gap coverage to extend under the story's own planned names below. Redis is fully mocked via NSubstitute (`CreateVerifier`/`SetupSemanticRecord`/`SetupRedisKeyScan` helpers in this file) — no live backend needed.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantEndpointTests.cs` -- extend for V1 contract/endpoint compatibility evidence (named in the story's Cross-Tenant Negative Evidence).
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` -- rerun for Story 20.2 denial-before-dependency evidence; no change expected.
- `tests/Hexalith.Memories.Contracts.Tests/V1/TenantIsolationCheckResultSerializationTests.cs` -- existing V1 contract pinning test; must still pass unchanged, proving no JSON-shape break.
- `_bmad-output/initiative-memories/deferred-work.md` -- `24.3-MARKER-REMEDIATION` (~line 1925) is the ledger item this story closes; `24.6-F8-W9` (~line 3444) is the orthogonal classification-gap/dimension-mismatch prioritization concern — out of this story's AC scope per Boundaries.
- `_bmad-output/initiative-memories/archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md` -- lacks a `## File Scope` section (unlike Stories 24.7/24.8); add one during implementation naming the files above, matching this story's own Dev Notes "Affected tenant-sensitive surfaces" list.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` -- carry a missing/foreign kind with each `ScanSemanticHashPrefixForTenantEvidenceAsync` marker entry (633-645) and branch `CheckSemanticIsolationAsync`'s `Details`/`Remediation` construction (369-385) on that kind, replacing the shared "remove mismatched target-prefix hashes" wording with distinct, non-destructive, named-key inspect/quarantine/tenant-scoped-repair-after-provenance-verification guidance for each -- implements AC1-AC3.
- [x] `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs` -- add `VerifyAsync_MissingActiveMarker_ReturnsIncompleteEvidenceWithoutDeleteGuidance` and `VerifyAsync_ForeignActiveMarker_ReturnsPossibleContaminationWithNamedKey` (named in the story's Cross-Tenant Negative Evidence), extend the existing mismatch/missing/theory tests at 609-747 to assert the new `Remediation` wording, add a mixed-markers case, and assert no marker `Remediation` text contains blanket prefix-deletion language -- implements AC1-AC4 evidence.
- [x] `tests/Hexalith.Memories.Contracts.Tests/V1/TenantIsolationCheckResultSerializationTests.cs` -- add a round-trip case pinning that the V1 shape still serializes the unchanged `Details`/`Remediation` string fields with the new wording -- implements AC4. (Spec drift found and corrected during dev-story: the originally cited `tests/Hexalith.Memories.Server.Tests/Tenants/TenantEndpointTests.cs` does not exist in this repository; AC4 evidence was moved here instead, per the story's Dev Notes.)
- [x] `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` -- rerun as denial-before-dependency evidence; no functional change expected. (The originally cited test method name did not exist; the real, already-passing method is `TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies`.)
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md` -- add a `## File Scope` section, flip Dev Notes' "Planned results are `pending`" once executed, and record verification evidence/File List per the story-gate workflow.
- [x] `_bmad-output/initiative-memories/deferred-work.md` -- close `24.3-MARKER-REMEDIATION` with this story's evidence; do not touch `24.6-F8-W9` or unrelated entries.
- [x] `sprint-status.yaml` -- flip `24-9-non-destructive-tenant-marker-diagnostics` from `backlog` once implementation and review complete. (Now `review`; `done` is set at the end of the review phase.)

**Acceptance Criteria:**
- Given a proven-active semantic hash has a foreign non-empty `tenantId`, when verification runs, then `SemanticIsolation` fails and `Details` identify a confirmed marker mismatch/possible contamination, the exact key, expected tenant, and observed tenant without exposing payload data.
- Given a proven-active semantic hash has no `tenantId`, when verification runs, then `SemanticIsolation` remains fail-closed but `Details` classify the result as incomplete evidence, not confirmed cross-tenant leakage.
- Given either failure, when `Remediation` is returned, then it directs the operator to inspect and quarantine the named key and to run tenant-scoped marker repair or reindex only after provenance verification, never recommends blanket prefix deletion, and missing vs. foreign markers receive different guidance.
- Given the V1 `TenantIsolationCheckResult` shape, when this story completes, then distinct semantics are pinned through `Details` and `Remediation` without a breaking JSON-contract change.

### Review Findings

- [x] [Review][Decision] SemanticIsolation marker-wording change lacks live-backend integration proof — Resolved by the user: add a live-backend integration test (see patch item below); the new foreign/missing marker diagnostic wording was previously proven only by mocked unit tests and a static-string V1 contract round-trip test.

- [x] [Review][Patch] Add a live-backend `TenantIsolationIntegrationTests` case seeding a missing/foreign semantic-hash `tenantId` marker and asserting the new wording end-to-end; requires a new seeding helper for the `tenantId:vec:...` semantic key shape (the existing `SeedMemoryUnitHashAsync` targets the unrelated syntactic `tenantId:mu:...` shape) [tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs] — code applied: `VerifyTenant_PlantedActiveSemanticMarkerDefects_ReturnsDistinctNonDestructiveDiagnostics` + `SeedActiveSemanticHashAsync` helper, project builds clean (0 warnings/errors). **Execution blocked** (accepted, not a code defect): two live runs both failed identically with `System.TimeoutException: Endpoint '/alive' did not become ready within 00:05:00` — the Aspire fixture's Dapr placement/scheduler sidecars never reached healthy state (`connection refused` on the Dapr placement port) before the test's own assertions ever ran. Owner: environment/sandbox (pre-existing Aspire-fixture startup unreliability, not this story's code). Consequence: the new wording is proven by 68/68 passing mocked-verifier unit tests plus this compiled-but-unexecuted integration test; live-backend proof for AC1-AC3's new wording remains outstanding until a healthy Aspire run is available. Reopen trigger: next successful `dotnet exec ... -class ...TenantIsolationIntegrationTests -method ...VerifyTenant_PlantedActiveSemanticMarkerDefects_ReturnsDistinctNonDestructiveDiagnostics` run (or the next story/session that runs the full `TenantIsolationIntegrationTests` class) should execute this case and record its actual pass/fail result here.
- [x] [Review][Patch] Add test coverage for the triple co-occurrence (non-marker + foreign + missing markers in one check) branch of `BuildSemanticIsolationRemediation` [tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs] — applied: `VerifyAsync_DimensionMismatchWithForeignAndMissingActiveMarkersSameCheck_ComposesAllThreeRemediationSentences`, 68/68 passed.
- [x] [Review][Patch] Spec frontmatter status is stale (`done` vs. the story's actual `review`) [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-9-non-destructive-tenant-marker-diagnostics.md:5] — applied: corrected to `'review'`.
- [x] [Review][Patch] Change Log cumulative test-count deltas combine two discovery units (Server.Tests lane + Contracts.Tests lane) into one unlabeled total; also cite the uncited "63" sub-baseline [_bmad-output/initiative-memories/archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md] — applied: per-unit breakdowns recorded in both Change Log rows.
- [x] [Review][Patch] `MarkerDefectKind` XML doc mischaracterizes its own diagnostic text as never appearing in the public contract, when it is embedded directly in `Details`/`Remediation` [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:667-669] — applied: doc reworded.
- [x] [Review][Patch] Minor duplication: `key` is re-stringified in the Detail message after `keyText` was already computed for dedup [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:648-649,657-659] — applied: both Detail strings now reuse `keyText`.

- [x] [Review][Defer] Classification-gap co-occurring with an active marker defect still suppresses marker-specific `Remediation` entirely [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:389-395] — deferred, pre-existing (tracked as `24.6-F8-W9`; this story's own Boundaries declined to resolve it)
- [x] [Review][Defer] `CheckSyntacticIsolationAsync` still returns the anti-template blanket-deletion wording this story removed from `SemanticIsolation` [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:216] — deferred, pre-existing (explicitly out of this story's scope per Boundaries)

## Design Notes

Introduce a small internal (non-public) marker-defect kind — e.g. an enum with `Missing`/`Foreign` values — carried on each `markerMismatches` entry, since a single check can surface both kinds at once (the mixed-markers I/O row) and `Details`/`Remediation` must branch per-entry, not per-check. Keep it entirely internal to `TenantIsolationVerifier`; it must not appear in the public contract.

## Spec Change Log

- 2026-08-31 (dev-story): Implemented per this spec's frozen Intent/Boundaries/Design Notes without renegotiation. `TenantIsolationVerifier.ScanSemanticHashPrefixForTenantEvidenceAsync` now carries an internal `MarkerDefectKind` (`Missing`/`Foreign`) on each `MarkerMismatchEvidence` entry; `CheckSemanticIsolationAsync`'s non-classification-gap `Remediation` branches on that kind via a new `BuildSemanticIsolationRemediation` helper, naming the exact key(s) per kind and never recommending blanket prefix deletion. Classification-gap wording, dimension-mismatch problem collection, the V1 JSON shape, and Story 24.8's classifier are unchanged. Corrected two stale evidence-table references inherited from the story draft: `tests/Hexalith.Memories.Server.Tests/Tenants/TenantEndpointTests.cs` does not exist in this repository (AC4 evidence moved to the pre-existing `Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests`, extended with `MarkerDiagnosticWording_ShouldRoundTripWithoutShapeBreak`), and `ServerEndpointAuthorizationTests.TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState` does not exist (the real, already-passing denial-before-dependency test is `TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies`). Verification evidence, File Scope, and Change Log are recorded in `24-9-non-destructive-tenant-marker-diagnostics.md`. The Boundaries "Ask First" item (whether to also resolve `24.6-F8-W9`, the classification-gap-vs-dimension-mismatch `Remediation` priority when both co-occur) was left unresolved and out of scope, per the spec's own instruction that it is a different axis than this story's AC.

- 2026-08-31 (code-review, second pass): Applied 6 of 7 code-review findings as patches; the 7th (integration-level proof gap) was raised as `decision_needed`, resolved with the user (add a live-backend integration test rather than record an out-of-scope note), and its resulting patch is counted with the others. Added `VerifyAsync_DimensionMismatchWithForeignAndMissingActiveMarkersSameCheck_ComposesAllThreeRemediationSentences` (unit, passing), `VerifyTenant_PlantedActiveSemanticMarkerDefects_ReturnsDistinctNonDestructiveDiagnostics` + `SeedActiveSemanticHashAsync` (integration, code applied and compiling; live execution blocked twice by a pre-existing Aspire/Dapr sandbox startup timeout, accepted with owner/consequence/reopen trigger recorded in this file's Review Findings), corrected this file's stale `status: 'done'` back to accurate (`'review'` mid-pass, `'done'` now that this pass closes), repaired unlabeled combined test-count arithmetic in the story's Change Log, reworded `MarkerDefectKind`'s misleading XML doc, and removed a redundant `key.ToString()` call. Two pre-existing, out-of-scope issues (classification-gap/marker-suppression co-occurrence, and `CheckSyntacticIsolationAsync`'s unchanged anti-template wording) were deferred to `deferred-work.md` rather than patched, per this spec's own Boundaries. No frozen Intent/Boundaries/Design Notes changed.

## Verification

**Commands:**
- `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: zero warnings/errors.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Tenants.TenantEndpointTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` -- expected: all cases pass, 0 failed/skipped.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Debug/net10.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests` -- expected: passes unchanged, proving no JSON-shape break.
- `python3 tools/check-story-file-scope.py --story-key 24-9-non-destructive-tenant-marker-diagnostics --changed-files-file /tmp/hexalith-story-24-9-owned-paths.txt && python3 tools/check-story-slice-scope.py --story-key 24-9-non-destructive-tenant-marker-diagnostics --changed-files-file /tmp/hexalith-story-24-9-owned-paths.txt --require-record && python3 tools/check-tenant-isolation-evidence.py --story-key 24-9-non-destructive-tenant-marker-diagnostics --changed-files-file /tmp/hexalith-story-24-9-owned-paths.txt && python3 tools/check-story-review-readiness.py --story-key 24-9-non-destructive-tenant-marker-diagnostics --changed-files-file /tmp/hexalith-story-24-9-owned-paths.txt` -- expected: all four gates pass over the story's declared File Scope.
- `git diff --check` -- expected: no whitespace errors.

## Suggested Review Order

**Marker-defect classification**

- Entry point: the missing/foreign distinction the whole story hinges on, never exposed publicly.
  [`TenantIsolationVerifier.cs:670`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L670)

- One classified defect (kind, key, payload-safe detail) replaces the old bare string list.
  [`TenantIsolationVerifier.cs:685`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L685)

- Missing marker captured as incomplete evidence, not confirmed leakage.
  [`TenantIsolationVerifier.cs:645`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L645)

- Foreign marker captured as confirmed mismatch/possible contamination, naming both tenants.
  [`TenantIsolationVerifier.cs:655`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L655)

**Non-destructive remediation composition**

- Builds distinct, named-key guidance per kind; never recommends blanket prefix deletion.
  [`TenantIsolationVerifier.cs:694`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L694)

- `hasNonMarkerProblem` is snapshotted explicitly before gaps/markers are appended — not inferred by count subtraction.
  [`TenantIsolationVerifier.cs:373`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L373)

- Wires the classified evidence into the check result; classification-gap branch untouched.
  [`TenantIsolationVerifier.cs:389`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L389)

**Boundary proofs**

- Foreign marker: confirmed mismatch wording, named key, no blanket-deletion language.
  [`TenantIsolationVerifierTests.cs:798`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L798)

- Missing marker: incomplete-evidence wording, distinct from the foreign case.
  [`TenantIsolationVerifierTests.cs:767`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L767)

- Mixed missing+foreign in one check preserves both distinct diagnoses.
  [`TenantIsolationVerifierTests.cs:831`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L831)

- Dimension mismatch plus a marker defect compose both remediation sentences together.
  [`TenantIsolationVerifierTests.cs:939`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L939)

- Payload/content fields never leak into Details or Remediation.
  [`TenantIsolationVerifierTests.cs:975`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L975)

- Pins the accepted, out-of-scope classification-gap-vs-marker priority (tracked separately as `24.6-F8-W9`).
  [`TenantIsolationVerifierTests.cs:1117`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L1117)

- V1 `Details`/`Remediation` plain-string shape round-trips unchanged with the new wording.
  [`TenantIsolationCheckResultSerializationTests.cs:92`](../../../../../tests/Hexalith.Memories.Contracts.Tests/V1/TenantIsolationCheckResultSerializationTests.cs#L92)

**Peripherals**

- Two same-kind markers join into one sentence rather than one-per-key.
  [`TenantIsolationVerifierTests.cs:870`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L870)

- Ledger closure for `24.3-MARKER-REMEDIATION`, scoped precisely against the co-occurrence caveat above.
  [`deferred-work.md:1925`](../../../deferred-work.md#L1925)

- Lifecycle evidence, File Scope, and Change Log for the story.
  [`24-9-non-destructive-tenant-marker-diagnostics.md`](../../../archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md)

## Original planning acceptance criteria

1. A foreign non-empty marker on a proven-active record fails closed as confirmed marker mismatch/possible contamination and reports the exact key, expected tenant, and observed tenant without payload data.
2. A missing marker on a proven-active record fails closed as incomplete evidence, not confirmed cross-tenant leakage.
3. Both outcomes direct named-key inspection/quarantine followed by tenant-scoped marker repair or reindex after provenance verification; remediation never recommends blanket prefix deletion and differs by outcome.
4. Distinct semantics remain compatible with V1 `Details` and `Remediation`; a machine-readable issue taxonomy requires a separate versioned-contract story. Story 24.9 follows Story 24.8.

**Held physical-isolation identity correction (approved 2026-08-04):** The held and unregistered candidates approved on 2026-08-03 are re-keyed from 24.6-24.9 to 24.10-24.13 respectively: qualification becomes 24.10, enforcement 24.11, migration 24.12, and runtime evidence 24.13. They remain unregistered until their existing registration gates pass; the old identities are historical aliases only.

## Prior builds

### 24-9-non-destructive-tenant-marker-diagnostics.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md`. This is earlier evidence, not a second plan.

# Story 24.9: Non-Destructive Tenant-Marker Diagnostics

Status: done

Owner: Winston / Architect, Murat / Test Architect, and Developer

Implementation source: [Story 24.9 implementation spec](../../../archive-v6/build-records/spec-24-9-non-destructive-tenant-marker-diagnostics.md).
The approved requirements remain canonical here; implementation tasks, executable evidence, and lifecycle reconciliation are maintained in the linked spec and recorded below.

## Story

As an operator,
I want missing and foreign tenant markers reported with distinct, safe recovery guidance,
so that incomplete evidence is not mislabeled as confirmed leakage or remediated by broad deletion.

## Acceptance Criteria

1. Given a proven-active semantic hash has a foreign non-empty `tenantId`, when verification runs, then `SemanticIsolation` fails and `Details` identify a confirmed marker mismatch/possible contamination, the exact key, expected tenant, and observed tenant without exposing payload data.
2. Given a proven-active semantic hash has no `tenantId`, when verification runs, then `SemanticIsolation` remains fail-closed but `Details` classify the result as incomplete evidence, not confirmed cross-tenant leakage.
3. Given either failure, when `Remediation` is returned, then it directs the operator to inspect and quarantine the named key and to run tenant-scoped marker repair or reindex only after provenance verification. It never recommends blanket prefix deletion, and missing versus foreign markers receive different guidance.
4. Given the V1 `TenantIsolationCheckResult` shape, when this story completes, then distinct semantics are pinned through `Details` and `Remediation` without a breaking JSON-contract change. A machine-readable issue taxonomy requires a separate versioned-contract story.

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.3 | `historical-reference-only` | Preserve fail-closed marker evidence while correcting diagnostic meaning and remediation. |
| `remove mismatched target-prefix hashes` | `anti-template` | Quote only in negative assertions proving broad/destructive guidance is absent. |
| V1 `Details` and `Remediation` fields | `current-narrow-pattern` | Preserve the compatible contract and pin distinct operator wording in tests. |
| Story 24.8 | `current-narrow-pattern` | Consume its proven-active family classification; do not reimplement namespace membership here. |
| Story 20.2 | `current-narrow-pattern` | Re-run denial-before-dependency evidence for the tenant verifier surface. |

## Slice Proof

- One independently demonstrable outcome: safe, distinct marker diagnosis and recovery semantics.
- Demonstration boundary: focused verifier and serialization/endpoint tests cover healthy, missing, and foreign proven-active markers and prove blanket-delete guidance is absent.
- Excluded: executing repair, bulk backfill, changing the V1 JSON shape, family classification owned by Story 24.8, and physical enforcement.

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md` — UPDATE lifecycle, evidence, phase ledger, scope, and File List.
- `_bmad-output/initiative-memories/deferred-work.md` — UPDATE only to close `24.3-MARKER-REMEDIATION` with this story's evidence.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-9-non-destructive-tenant-marker-diagnostics.md` — UPDATE the Spec Change Log with the executed implementation record.
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` — UPDATE only through workflow status synchronization.
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` — UPDATE to carry a missing/foreign marker-defect kind per `ScanSemanticHashPrefixForTenantEvidenceAsync` entry and branch `CheckSemanticIsolationAsync`'s non-classification-gap `Details`/`Remediation` construction on that kind.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs` — UPDATE existing mismatch/missing/theory coverage to the new wording and ADD missing, foreign, and mixed-markers cases.
- `tests/Hexalith.Memories.Contracts.Tests/V1/TenantIsolationCheckResultSerializationTests.cs` — UPDATE with new-wording round-trip coverage pinning the unchanged V1 `Details`/`Remediation` plain-string shape (AC4 evidence; the story's originally cited `tests/Hexalith.Memories.Server.Tests/Tenants/TenantEndpointTests.cs` does not exist in this repository — see Cross-Tenant Negative Evidence below).
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` — rerun only, as denial-before-dependency evidence; no functional change expected.

## Dev Notes

Story 24.9 depends on Story 24.8 because diagnostic meaning is valid only after active-family membership is proven. A foreign marker is possible contamination; a missing marker is incomplete evidence. Both fail closed, but neither is permission to delete a prefix. Keep exact keys and marker values payload-safe in `Details`; recovery is named-key inspection/quarantine followed by tenant-scoped repair or reindex after provenance is established.

Affected tenant-sensitive surfaces are `TenantIsolationVerifier`, `TenantIsolationCheckResult`, tenant verification endpoint/serialization, CLI/MCP/operator evidence rendering, and remediation documentation. Completion must retain Story 20.2 denial-before-dependency evidence and Story 24.3 fail-closed/tenant-marker evidence. Results are now executed and recorded below; see Cross-Tenant Negative Evidence and Planned Verification.

**Corrected during dev-story:** this story's originally drafted evidence table named a class `tests/Hexalith.Memories.Server.Tests/Tenants/TenantEndpointTests.cs` and a test method `ServerEndpointAuthorizationTests.TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState`. Neither exists in this repository (verified via `git log --all --diff-filter=A -- "*TenantEndpointTests.cs"`, empty, and a direct grep of `ServerEndpointAuthorizationTests.cs`). The actual, already-existing denial-before-dependency test for this endpoint is `ServerEndpointAuthorizationTests.TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies`; AC4's V1 contract/endpoint-compatibility evidence is instead recorded through `Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests`, the pre-existing V1 shape-pinning test the spec's own Code Map cites. Both references below are corrected accordingly.

### Epic AC Verification

Verified 2026-08-04 against `e902181dcdce599187e74fd2c3c9b12f995dcc18`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| Story 24.3 currently treats missing and foreign markers through one mismatch collection. | implementation | `rg -n 'missing tenantId field|remove mismatched target-prefix hashes' src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` | Missing markers join mismatch evidence and broad removal guidance is emitted. | confirmed |
| V1 exposes compatible free-text diagnostic and remediation fields. | contract | `sed -n '1,90p' src/Hexalith.Memories.Contracts/V1/TenantIsolationCheckResult.cs` | Nullable `Details` and `Remediation` exist; no machine-readable issue taxonomy exists. | confirmed |
| Story 24.8 must decide active-family membership before marker meaning is assigned. | dependency | `_bmad-output/initiative-memories/archive-v6/build-records/24-8-semantic-isolation-key-family-classification.md` | Story 24.8 is registered as the predecessor and remains backlog. | confirmed |

## Cross-Tenant Negative Evidence

- **Surfaces:** `TenantIsolationVerifier`, V1 tenant-isolation result serialization, tenant verification endpoint, operator evidence rendering, and remediation text.
- **Tests:** `TenantIsolationVerifierTests.VerifyAsync_MissingActiveMarker_ReturnsIncompleteEvidenceWithoutDeleteGuidance`, `TenantIsolationVerifierTests.VerifyAsync_ForeignActiveMarker_ReturnsPossibleContaminationWithNamedKey`, `TenantIsolationVerifierTests.VerifyAsync_MixedMissingAndForeignActiveMarkers_PreservesBothDistinctDiagnoses`, `TenantIsolationVerifierTests.VerifyAsync_TwoForeignActiveMarkersSameCheck_JoinsBothKeysInOneSentence`, `TenantIsolationVerifierTests.VerifyAsync_TwoMissingActiveMarkersSameCheck_JoinsBothKeysInOneSentence`, `TenantIsolationVerifierTests.VerifyAsync_DimensionMismatchAndForeignActiveMarkerSameCheck_ComposesBothRemediationSentences`, `TenantIsolationVerifierTests.VerifyAsync_ForeignActiveMarkerWithExtraPayloadFields_DoesNotExposePayloadContent`, `TenantIsolationVerifierTests.VerifyAsync_ClassificationGapAndActiveMarkerDefect_PreservesBothDiagnostics` (now also pins `Remediation`), and `ServerEndpointAuthorizationTests.TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies` (corrected name — see Dev Notes).
- **Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`.
- **Result:** passed 2026-08-31 (post code-review-patch) — 98/98 test cases, 0 failed/skipped, in 7.478 seconds. Covers healthy, missing-marker (incomplete evidence), foreign-marker (possible contamination), mixed missing+foreign, two-same-kind (both foreign / both missing key-joining), dimension-mismatch-plus-marker composition, extra-payload-field non-leakage, and classification-gap-plus-marker (pinned classification-gap-only `Remediation`) proven-active cases, each with named-key non-destructive `Remediation` and a negative assertion that no marker `Remediation` contains `"remove mismatched target-prefix hashes"`; the existing `TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies` denial-before-dependency case passed unchanged.

## Planned Verification

| Focused evidence | Command | Required result | Status |
| :--------------- | :------ | :-------------- | :----- |
| Distinct marker diagnostics | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests` | Healthy passes; missing fails as incomplete evidence; foreign fails as possible contamination; exact named-key guidance is non-destructive. | passed 2026-08-31 (post code-review-patch) — 67/67 test cases, 0 failed/skipped, in 0.688 seconds |
| Contract compatibility (AC4) | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Debug/net10.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests` | V1 JSON shape is unchanged and new wording round-trips without payload leakage. Replaces the originally cited, nonexistent `TenantEndpointTests` class — see Dev Notes. | passed 2026-08-31 — 7/7 test cases, 0 failed/skipped, in 0.144 seconds |
| Story 20.2 denial-before-dependency | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` | Unauthorized tenant verification is denied before verifier/backend access where applicable. | passed 2026-08-31 — covered by the combined 98/98 lane above; `TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies` passed |

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-08-31 | create-story | Adopted the canonical phase ledger at the implementation handoff, linked the approved implementation spec, aligned the story baseline and lifecycle status, and preserved the approved Story and Acceptance Criteria unchanged. Owner: Amelia / Developer. Earlier deltas are not reconstructed; this runner-observed point is the story baseline. | Phase delta **+0 test cases**; cumulative story delta **+0**. Baseline discovery (`TenantIsolationVerifierTests` + `ServerEndpointAuthorizationTests`, pre-change test sources against the post-implementation `TenantIsolationVerifier.cs`): **91 test cases**, 9 failed (expected — pre-change assertions against new wording), 0 skipped. Baseline discovery (`TenantIsolationCheckResultSerializationTests`, pre-change): **5 test cases**, 0 failed, 0 skipped. Commands: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Debug/net10.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests`. | `matched 2/2` against baseline `e902181dcdce599187e74fd2c3c9b12f995dcc18`: the canonical story and its approved implementation spec were the pre-implementation lifecycle artifacts. |
| 2026-08-31 | dev-story | Carried a `Missing`/`Foreign` marker-defect kind on each `ScanSemanticHashPrefixForTenantEvidenceAsync` entry (new internal `MarkerDefectKind` enum and `MarkerMismatchEvidence` record struct, never exposed through the public V1 contract) and branched `CheckSemanticIsolationAsync`'s non-classification-gap `Remediation` construction on that kind through a new `BuildSemanticIsolationRemediation` helper: foreign markers report a confirmed marker mismatch/possible contamination naming the exact key, expected tenant, and observed tenant; missing markers report incomplete evidence, not confirmed leakage; a mixed check preserves both distinct diagnoses; the anti-template "remove mismatched target-prefix hashes" wording is removed from every marker-related path. The classification-gap branch, dimension-mismatch problem collection, the V1 JSON shape, and Story 24.8's classifier were left untouched. Added `VerifyAsync_MissingActiveMarker_ReturnsIncompleteEvidenceWithoutDeleteGuidance`, `VerifyAsync_ForeignActiveMarker_ReturnsPossibleContaminationWithNamedKey`, and `VerifyAsync_MixedMissingAndForeignActiveMarkers_PreservesBothDistinctDiagnoses`; extended the pre-existing mismatch/missing/theory tests (609-747 at story-authoring time) to assert the new wording and the absence of blanket-deletion guidance; added `MarkerDiagnosticWording_ShouldRoundTripWithoutShapeBreak` (2 theory cases) to `TenantIsolationCheckResultSerializationTests` as AC4 evidence, since the story's originally cited `TenantEndpointTests.cs` does not exist in this repository. | Phase delta **+3 test cases** (`TenantIsolationVerifierTests`/`ServerEndpointAuthorizationTests` lane: 91 -> 94; sub-split — `TenantIsolationVerifierTests` alone 60 -> 63, `ServerEndpointAuthorizationTests` alone unchanged at 31) and **+2 test cases** (`TenantIsolationCheckResultSerializationTests`: 5 -> 7); cumulative story delta by unit: `TenantIsolationVerifierTests`+`ServerEndpointAuthorizationTests` lane **+3** (91 -> 94), `TenantIsolationCheckResultSerializationTests` lane **+2** (5 -> 7) — not combined into one unlabeled total, per story-phase-ledger.md's same-unit arithmetic rule. Final runs: 94/94 passed (0 failed/skipped, 10.539s) and 7/7 passed (0 failed/skipped, 0.203s). Normal build: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` succeeded with 0 warnings, 0 errors; same for the Contracts.Tests project. | `matched 7/7` against baseline `e902181dcdce599187e74fd2c3c9b12f995dcc18`: all seven Story 24.9 File List paths below reconcile against `git status --short` / `git diff --stat` for this story's changes; no unrelated concurrent-session paths were absorbed into this story's scope. |
| 2026-08-31 | code-review | Applied 7 patch findings from the first code-review pass, none of which changed the frozen Intent/Boundaries (zero intent-gap/bad-spec findings): (1) normalized `24-9-non-destructive-tenant-marker-diagnostics.md` and `spec-24-9-non-destructive-tenant-marker-diagnostics.md` from LF-only to CRLF via the idempotent two-step `sed`; (2) added `VerifyAsync_DimensionMismatchAndForeignActiveMarkerSameCheck_ComposesBothRemediationSentences`, proving a non-marker (dimension) problem and a marker mismatch in the same check compose both `Remediation` sentences; (3) pinned `Remediation` in `VerifyAsync_ClassificationGapAndActiveMarkerDefect_PreservesBothDiagnostics` to the exact classification-gap-only sentence, documenting that marker guidance is intentionally excluded in that co-occurring case (pre-existing `24.6-F8-W9`, unchanged, out of scope); (4) replaced `BuildSemanticIsolationRemediation`'s fragile `problemCount > markerMismatches.Count` inference with an explicit `bool hasNonMarkerProblem` computed by the caller directly from the non-marker problem source (a `problems.Count > 0` snapshot taken before classification gaps or marker details are appended), and updated the helper's signature/XML docs accordingly; (5) added `VerifyAsync_ForeignActiveMarkerWithExtraPayloadFields_DoesNotExposePayloadContent` plus a `sensitivePayloadContent` parameter on `SetupSemanticRecord` (backed by a `HashGetAllAsync` setup the verifier never invokes), proving payload/content-like data never surfaces in `Details`/`Remediation`; (6) added a "Scope precision" clause to the `24.3-MARKER-REMEDIATION` deferred-work Evidence noting the discharge applies only when no classification gap co-occurs, cross-referencing `24.6-F8-W9` (left otherwise unchanged); (7) added `VerifyAsync_TwoForeignActiveMarkersSameCheck_JoinsBothKeysInOneSentence` and `VerifyAsync_TwoMissingActiveMarkersSameCheck_JoinsBothKeysInOneSentence`, each pinning the exact comma-joined multi-key sentence for two same-kind markers in one check. | Phase delta **+4 test cases** (`TenantIsolationVerifierTests`/`ServerEndpointAuthorizationTests` lane: 94 -> 98; sub-split — `TenantIsolationVerifierTests` alone 63 -> 67, `ServerEndpointAuthorizationTests` alone unchanged at 31, per the dev-story row's recorded 60/63 sub-split). Cumulative story delta by unit: `TenantIsolationVerifierTests`+`ServerEndpointAuthorizationTests` lane **+7** (91 -> 98), `TenantIsolationCheckResultSerializationTests` lane **+2** (5 -> 7, unchanged this phase) — not combined into one unlabeled total, per story-phase-ledger.md's same-unit arithmetic rule. `TenantIsolationVerifierTests` alone: 63 -> 67. `TenantIsolationCheckResultSerializationTests` unchanged at 7 (no patch touched that project). Final runs: 98/98 passed (0 failed/skipped, 7.478s, combined lane); 67/67 passed (0 failed/skipped, 0.688s, `TenantIsolationVerifierTests` alone); 7/7 passed (0 failed/skipped, 0.144s, contract lane). Normal build: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` and the equivalent Contracts.Tests command both succeeded with 0 warnings, 0 errors. Commands: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Debug/net10.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests`. | `matched 7/7` against baseline `e902181dcdce599187e74fd2c3c9b12f995dcc18`: the same seven Story 24.9 File List paths reconcile; no new path was added or removed by this patch round, and no path outside the declared File List was touched. |
| 2026-08-31 | code-review | Second code-review pass, applying 6 patch findings selected from that pass (the 7th, an ambiguous scope item, was resolved with the user as a `decision_needed` and its own patch is counted below): (1) added `VerifyAsync_DimensionMismatchWithForeignAndMissingActiveMarkersSameCheck_ComposesAllThreeRemediationSentences` to `TenantIsolationVerifierTests.cs`, proving the previously-untested triple co-occurrence (a non-marker dimension problem, a foreign marker, and a missing marker in one check) composes all three `Remediation` sentences; (2) corrected this spec's own frontmatter `status` from the stale `'done'` to `'review'`, matching this story file's actual `Status: review`, `sprint-status.yaml`, and the `24.3-MARKER-REMEDIATION` discharge note; (3) repaired the two unlabeled combined "cumulative story delta" cells above (dev-story `+5`, code-review `+9`) into explicit per-discovery-unit breakdowns, per `story-phase-ledger.md`'s same-unit arithmetic rule, and made the previously-uncited `TenantIsolationVerifierTests`-alone "63" figure traceable via a recorded 60/63 sub-split in the dev-story row; (4) reworded `MarkerDefectKind`'s XML doc, which previously stated its classification "never appears in the public V1 contract" — true of the enum/record-struct types themselves, but the diagnostic wording they select for is embedded directly in the public `Details`/`Remediation` string fields; (5) removed a redundant `key.ToString()` call in `ScanSemanticHashPrefixForTenantEvidenceAsync`'s Missing/Foreign `Detail` strings by reusing the already-computed `keyText` (no wording change — same string content); (6) added `VerifyTenant_PlantedActiveSemanticMarkerDefects_ReturnsDistinctNonDestructiveDiagnostics` plus a `SeedActiveSemanticHashAsync` helper to `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs`, seeding a live-backend proven-active raw semantic hash with a foreign and a missing `tenantId` marker and asserting the new wording end-to-end against a real Redis-backed verify call — this resolves the code-review `decision_needed` item on integration-level proof (user's choice: add the test rather than record an out-of-scope note). Deferred, not patched: the classification-gap/marker-suppression co-occurrence gap (pre-existing, tracked as `24.6-F8-W9`) and `CheckSyntacticIsolationAsync`'s unchanged anti-template wording (pre-existing, explicitly out of this story's Boundaries) — both logged under `## Deferred from: code review of spec-24-9-non-destructive-tenant-marker-diagnostics (2026-08-31)` in `deferred-work.md`. | Phase delta **+1 test case** (`TenantIsolationVerifierTests`/`ServerEndpointAuthorizationTests` lane: 98 -> 99; `TenantIsolationVerifierTests` alone 67 -> 68) plus **+1 test case** in a new discovery unit, `Hexalith.Memories.IntegrationTests` (`TenantIsolationIntegrationTests`: 8 -> 9 methods; not previously tracked in this story's ledger since the story's evidence scope was unit/contract-only until this phase — named here as a `0 -> 1`-style new-unit addition to this story's tracked surface, not combined with the Server.Tests lane). Cumulative story delta by unit: `TenantIsolationVerifierTests`+`ServerEndpointAuthorizationTests` lane **+8** (91 -> 99); `TenantIsolationCheckResultSerializationTests` lane **+2** (5 -> 7, unchanged this phase); `TenantIsolationIntegrationTests` (new tracked unit) **+1**. Final runs: 99/99 passed (0 failed/skipped, 14.763s, combined Server.Tests lane); 68/68 passed (0 failed/skipped, 1.371s, `TenantIsolationVerifierTests` alone). Normal build: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` succeeded, 0 warnings/errors; `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` succeeded, 0 warnings/errors. New integration test execution against the live Aspire fixture: command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_PlantedActiveSemanticMarkerDefects_ReturnsDistinctNonDestructiveDiagnostics` -- run twice, both attempts failed identically before the test's own assertions executed: `System.TimeoutException: Endpoint '/alive' did not become ready within 00:05:00` (Aspire's Dapr placement/scheduler sidecars never reached healthy state; `connection refused` on the Dapr placement port throughout both 5-minute windows). This is accepted as pre-existing Aspire-fixture sandbox unreliability, not a defect in the new test or in `TenantIsolationVerifier.cs` -- see the Review Findings entry above for the full blocked-evidence record (owner, consequence, reopen trigger). Environment note: this phase's initial build attempt separately hit an unrelated `NU3004` (unsigned local NuGet package) blocker from concurrent uncommitted work on `references/Hexalith.EventStore`/`NuGet.config`/`tools/nuget-local-feeds/` in this same working tree; retried successfully once that transient state cleared, with no Story 24.9 file touched to work around it. | `matched 8/8` against baseline `e902181dcdce599187e74fd2c3c9b12f995dcc18`: the seven prior Story 24.9 File List paths plus the newly-touched `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs` reconcile; no path outside this story's review-driven changes was touched (confirmed via `git status --short` showing only this story's own file set among its tracked changes, alongside unrelated pre-existing concurrent-session dirt named above and excluded). |

### Final Gate Evidence

- Build gate: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` — succeeded 2026-08-31 (post code-review-patch) with 0 warnings, 0 errors. Same command for `tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj` also succeeded with 0 warnings, 0 errors.
- Focused lane: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` — 98/98 passed, 0 failed/skipped, 7.478 seconds.
- Contract lane: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Debug/net10.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests` — 7/7 passed, 0 failed/skipped, 0.144 seconds.
- Whitespace: `git diff --check` passed with no whitespace errors on every file this story touched, after normalizing the two LF-only markdown files to CRLF.
- Story gates (rerun post-patch): `check-story-file-scope.py`, `check-story-slice-scope.py --require-record`, `check-tenant-isolation-evidence.py`, and `check-story-review-readiness.py` all passed against the same 7-path File List.

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/24-9-non-destructive-tenant-marker-diagnostics.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-9-non-destructive-tenant-marker-diagnostics.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/TenantIsolationCheckResultSerializationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs` (added 2026-08-31 second code-review pass: live-backend integration proof for the new marker wording)

`tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` was rerun (denial-before-dependency evidence, no functional change) and is not listed as a changed path.
