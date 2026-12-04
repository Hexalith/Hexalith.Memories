---
type: "feature"
ticket: 7
title: "Tenant-Configured Vector Dimension Verification"
status: "done"
baseline_revision: "8feb2a2dff986c037de2a0875d00eb9aa32705bb"
v6_key: "24-7-tenant-configured-vector-dimension-verification"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md"]
---

# Tenant-Configured Vector Dimension Verification

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Semantic isolation currently compares the raw and natural-language index dimensions only with each other, so an equally wrong pair can pass verification for the requested tenant.

**Approach:** Make the requested tenant's validated embedding configuration authoritative, compare each semantic index independently with it, and preserve index-to-index agreement as a secondary fail-closed assertion.

## Boundaries & Constraints

**Always:** Resolve configuration once for the exact requested tenant; preserve existing prefix, schema, marker, and backend checks; report failures through the existing `SemanticIsolation` result with expected/actual dimensions and tenant-scoped operator guidance; preserve cancellation and read-only verification.

**Ask First:** Any public response-shape change, provider/actor fallback-policy change, lifecycle or authorization behavior change, or implementation that requires files outside the mapped verifier, composition, tests, and lifecycle records.

**Never:** Let raw-versus-natural-language equality replace configuration authority; use another tenant's configuration; swallow cancellation; create, alter, migrate, invalidate, reindex, or delete tenant infrastructure; add Story 24.8 key-family or Story 24.9 marker-remediation scope.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| All agree | Config, raw, and NL dimensions are 768 | `SemanticIsolation` passes | Existing checks still govern the aggregate result |
| One index wrong | Config/raw are 768; NL is 1536, or the reverse | The independently wrong index fails | Name expected and actual dimensions |
| Equally wrong pair | Config is 768; raw and NL are 1536 | Verification fails | Give tenant-scoped reindex guidance |
| Cross-tenant values differ | Tenant A is requested; tenant B has another value | Only tenant A can affect the result | No tenant B lookup or fallback |
| Configuration unavailable | Provider throws a recognized backend failure | `SemanticIsolation` fails without an endpoint exception | Actionable configuration/backend retry guidance |
| Configuration invalid | Provider returns zero, negative, or otherwise invalid dimensions | Equality cannot rescue the check | Fail closed; perform no mutation |

</frozen-after-approval>

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.3 | `historical-reference-only` | Preserve FT.INFO parsing and the fail-closed result contract; do not treat pair equality as sufficient. |
| `ITenantEmbeddingConfigProvider` | `current-narrow-pattern` | Reuse the requested-tenant cached configuration source already consumed by search and tenant endpoints. |
| Raw-versus-NL equality alone | `anti-template` | Retain only as a secondary consistency assertion; never use it as dimension authority. |
| Story 20.2 | `anti-template` | Re-run only the current POST `/verify` denial-before-dependency assertion; do not reuse its wider story shape. |
| 2026-08-04 Sprint Change Proposal | `historical-reference-only` | Preserve bounded Story 24.7 approval and registration provenance; never use the proposal as completion evidence. |

## Slice Proof

- One independently demonstrable outcome: both semantic index families match the requested tenant's configured dimension.
- Demonstration boundary: focused verifier tests cover correct, equally wrong, one wrong, cross-tenant configuration, unavailable source, and invalid source cases.
- Excluded: provider migration, index recreation, marker scanning, graph evidence, and ACL routing.

## Code Map

- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:23` -- verifier type; the `ITenantEmbeddingConfigProvider` field is at line 35, the constructor guard at line 46, and `CheckSemanticIsolationAsync` at line 231 owns the single requested-tenant lookup at line 241 and validation at line 279. The configured-dimension comparisons start at lines 323 and 329, the secondary raw-versus-NL comparison starts at line 335, and the safe classification-only warning is declared at line 836. Anchors re-derived 2026-08-17 from live symbols after Story 24.8 shifted the file.
- `src/Hexalith.Memories.Server/Ingestion/ITenantEmbeddingConfigProvider.cs:17` and `TenantEmbeddingConfigProvider.cs:47` -- reuse `GetAsync(tenantId, cancellationToken)` unchanged; the concrete provider confirms ordinal tenant-keyed caching and actor IDs.
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:213` -- reuse established configuration validation; do not invent a weaker validity policy.
- `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs:430` -- keep the configured semantic schema/index path read-only and reuse the existing `FT.INFO` parsing helpers.
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs:365` -- pass the existing singleton configuration provider into the verifier factory.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs:83` -- cover one/equally/three-way dimension mismatches at lines 83, 121, and 156; requested-tenant-only lookup at line 197; safe classified provider failures at line 232; and the valid non-default dimension path at line 279, plus cancellation and no-mutation assertions.
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs:104` -- method-correct POST `/verify` denial-before-dependency evidence; a GET theory row is insufficient.
- `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md`, `deferred-work.md`, and `sprint-status.yaml` -- synchronize lifecycle, the workflow-generated review deferrals, exact evidence, complete File List, and named external exclusion; retain the story's human-owned intent.

## Tasks & Acceptance

**Execution:**
- [x] `TenantIsolationVerifier.cs` -- obtain and validate the requested tenant's configuration once, convert recognized provider failures into a failed check, and compare both indexes independently plus secondarily to each other.
- [x] `MemoriesServerServiceCollectionExtensions.cs` -- inject the already-registered provider into the singleton verifier.
- [x] `TenantIsolationVerifierTests.cs` -- implement every matrix row with valid default fixtures, exact tenant-call assertions, cancellation propagation, and read-only dependency assertions.
- [x] `ServerEndpointAuthorizationTests.cs` -- prove mismatched-tenant POST verification is forbidden before Dapr/actor, Redis, or FalkorDB access.
- [x] Story and sprint artifacts -- adopt the current implementation baseline, record phase/file deltas, replace pending tenant evidence with executed results, and reconcile review readiness.

**Acceptance Criteria:**
- Given raw and natural-language `FT.INFO` dimensions and the requested tenant configuration, when verification runs, then it passes only when all three authoritative values are present, valid, and equal.
- Given any index/configuration mismatch or unavailable/invalid requested-tenant configuration, when verification runs, then `SemanticIsolation` fails closed with bounded actionable evidence and no mutation or fallback.
- Given tenant A and B have different configurations, when tenant A is verified, then only tenant A is queried and tenant B cannot satisfy or fail the check.
- Given a principal scoped to tenant A posts to tenant B's verify route, when authorization runs, then access is denied before configuration or backend dependencies execute.

### Review Findings

Second-pass adversarial review, 2026-08-14 (six layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor, historical-slice-guard, story-phase-ledger).

- [x] [Review][Patch] Pin non-provider validation field labels in invalid-config evidence [tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs:264] — `VerifyAsync_InvalidEmbeddingConfigDimensions_FailsClosed` never asserts `invalid in field 'dimensions'`; only the `provider` arm of `GetEmbeddingConfigurationValidationField` is pinned anywhere, so eight of nine arms can silently regress to the generic `configuration` label with the whole lane green.
- [x] [Review][Patch] Log the discarded provider failure in the new fail-closed paths [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:229] — the caught exception is dropped and all four unavailability kinds produce identical sanitized Details; add a `LoggerMessage` (infrastructure exists at the bottom of the class) so operators can distinguish a Dapr outage from a timeout from an HTTP failure server-side while the response stays sanitized.
- [x] [Review][Patch] Pin deliberate propagation of unrecognized provider exceptions [tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs] — Design Notes declare the narrow catch deliberate, but no test asserts that an unrecognized exception (for example `InvalidOperationException`) escapes `VerifyAsync` instead of being converted, leaving the deliberate boundary unprotected against accidental widening or narrowing.
- [x] [Review][Patch] Cover the null-lookup-Task guard [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:231] — the `lookup is null` branch has no test; the existing null tests cover `Task.FromResult(null!)`, not a null `Task`.
- [x] [Review][Patch] Use `ArgumentNullException.ThrowIfNull` for the new constructor guard [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:41] — the coalescing-throw form deviates from the documented project idiom for public-boundary validation.
- [x] [Review][Patch] Interpolate `VectorDimensions` in the all-checks-passed assertion [tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs:74] — the assertion hardcodes `"validated 768-dimension configuration"` while sibling assertions interpolate the constant.
- [x] [Review][Patch] Resolve the pending TaskCompletionSource in the caller-cancellation test [tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs:757] — `pendingConfiguration` is never completed or cancelled, leaving an abandoned task and `WaitAsync` continuation behind after the test.
- [x] [Review][Patch] Inline the verbatim evidence commands in the dev-story ledger cell [_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md:91] — the `Test count` cell records its commands by pointer, half of which targets the mutable Planned Verification section; the phase-ledger policy requires the exact command in the cell.
- [x] [Review][Patch] Correct the stale "all eight … declared below" dev-story reconciliation clause [_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md:91] — the final File List holds seven entries after the review-phase restoration of `epic-24-context.md`; add a dated bracketed correction so the historical cell no longer contradicts the list below it.
- [x] [Review][Patch] Align Design Notes with the implemented provider-side-cancellation classification [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md:77] — "rethrow cancellation" reads as covering every `OperationCanceledException`, but provider-side cancellation without caller cancellation is deliberately classified as configuration unavailability; state both halves explicitly.
- [x] [Review][Patch] Cite Story 24.3 fail-closed verifier evidence in the completion record [_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md:72] — Dev Notes require citing Story 20.2 and Story 24.3 evidence; the Cross-Tenant Negative Evidence section carries only the Story 20.2 replacement.
- [x] [Review][Patch] Record the remediation-runtime-checklist applicability note [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md] — the change touches no workflow/runtime dispatch, cleanup/dedup, or rollback surface, but the policy requires the explicit not-applicable note rather than leaving applicability implied.
- [x] [Review][Patch] Re-derive the stale Code Map anchors [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md:46] — `TenantIsolationVerifier.cs:20` and "`CheckSemanticIsolationAsync` at line 214" predate the implementation recorded in the same commit; add dated corrections per the anchor-drift lesson.
- [x] [Review][Patch] Add the dated evidence comment on the sprint-status review entry [_bmad-output/initiative-memories/archive-v6/sprint-status.yaml:427] — every adjacent status transition carries a dated gate-evidence comment; the 24-7 `review` entry has none (to be applied at status synchronization).
- [x] [Review][Defer] Pre-existing constructor parameters remain unguarded [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:37] — deferred, pre-existing (`registry`, `redis`, `falkorDb`, and `logger` predate this story; only the new parameter was in scope).

Third-pass patch triage, 2026-08-14 (four parent-triaged patch groups).

- [x] [Review][Patch] Remove provider exception objects and messages from warning logs while retaining requested-tenant and exact safe failure-type classifications; add safe classifications for null lookup-task and null configuration-result contract violations.
- [x] [Review][Patch] Replace generated-logger-call inspection with observable capture assertions that pin warning level, requested tenant, exact classifications for Dapr/actor/timeout/HTTP/provider cancellation/null contracts, null exception payload, and absence of sensitive messages.
- [x] [Review][Patch] Prove a valid Google 1536-dimension configuration passes when both indexes agree, pin the secondary raw-versus-NL inconsistency diagnostic, and cover a complete config/raw/NL three-way mismatch.
- [x] [Review][Patch] Reconcile lifecycle records against the full baseline-to-worktree set: own `deferred-work.md`, exclude only the user-owned FrontComposer gitlink, execute C1 on `main`, correct cancellation wording/date/anchors, and append the current review ledger row.
- [x] [Review][Defer] The concrete `TenantEmbeddingConfigProvider` actor read ignores its caller cancellation token, so a cancelled verifier can stop waiting while the read continues and later populates the cache; recorded in `deferred-work.md` for a provider-focused change.
- [x] [Review][Defer] Semantic tenant-marker mismatches are accumulated without a count or length bound before being joined into `SemanticIsolation.Details`; recorded in `deferred-work.md` for the owning diagnostic-bounding slice.

Fourth-pass adversarial review, 2026-08-16 (six layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor, historical-slice-guard, story-phase-ledger).

- [x] [Review][Patch] Re-derive stale Code Map anchors in implementation spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md:46]
- [x] [Review][Patch] Mirror Historical Context Classification and Slice Proof sections in implementation spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md]
- [x] [Review][Patch] Classify Story 20.2 as anti-template with narrow permitted use [_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md:36]
- [x] [Review][Patch] Classify approving Sprint Change Proposal 2026-08-04 in story and spec context [_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md:3]
- [x] [Review][Patch] Align spec frontmatter status to 'review' during active review [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md:5]
- [x] [Review][Defer] Pre-existing constructor parameters remain unguarded [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:37] — deferred, pre-existing

Fifth-pass adversarial review, 2026-08-31 (six layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor, historical-slice-guard, story-phase-ledger).

- [x] [Review][Decision] Does Epic 24's cross-surface evidence-consistency language require an HTTP-level failing-case assertion for the new dimension-authority checks? — All AC1–AC3 coverage for independent per-index/tenant-configuration comparison is unit-level only (`TenantIsolationVerifierTests` calling `VerifyAsync` directly against mocked backends); only the authorization-denial path (AC4) is proven over the real HTTP pipeline. `epic-24-context.md`'s "Diagnostics should be bounded, payload-free, expandable, and consistent across CLI, MCP, dashboards, and future web views" could be read as requiring at least one end-to-end `/verify` assertion of an actual failing `SemanticIsolation` result, not only the denial path. The frozen Slice Proof scopes this story to "focused verifier tests" and the pattern matches the already-accepted Story 24.3 precedent. **Resolved 2026-08-31:** Administrator confirmed unit-level AC1–AC3 coverage is sufficient as-is — the public response contract carrying the result to HTTP is frozen/unchanged, and DI wiring is already proven end-to-end by the pre-existing `TenantIsolationIntegrationTests.VerifyTenant_WithTwoProvisionedTenants_CoreIsolationChecksShouldPass`. An HTTP-level failing-dimension test was evaluated and rejected as disproportionate: it would require fabricating a real Redis index/config dimension mismatch, which leans on the same index-manipulation this story's frozen boundary excludes, inside the slowest and most flaky-prone integration lane in the repo. No HTTP-level failing-case test is added. Dismissed, no code change.
- [x] [Review][Patch] Reformat the Story 24.7 `deferred-work.md` entries into the file's required active-entry schema [_bmad-output/initiative-memories/deferred-work.md:3285-3297] — the three entries this story added ("constructor leaves four pre-existing parameters unguarded", "provider ignores caller cancellation", "unbounded semantic-isolation mismatch evidence") use the legacy `source_spec:`/`summary:`/`evidence:` prose format instead of the structured `ID:`/`Status:`/`Source story:`/`Target artifact:`/`Re-open trigger:` block the file's own header mandates for entries created after Story 14.5, and that sibling Epic 24 entries elsewhere in the same file already follow. As written, `ReadOpenDeferredBaselines` cannot recognize them, so they carry no enforceable re-open trigger or CI-visible tracking. **Applied 2026-08-31:** all three entries reformatted with `ID`/`Status: carried-forward`/`Source story`/`Target artifact`/`Re-open trigger`/`Rationale` fields (IDs `24.7-CTOR-UNGUARDED-PARAMS`, `24.7-PROVIDER-CANCELLATION-IGNORED`, `24.7-SEMANTIC-EVIDENCE-UNBOUNDED`), matching the sibling Story 24.6/24.8 entry format.
- [x] [Review][Patch] Repair the stale "pending" claim in Dev Notes [_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md:63] — "Planned results are `pending` and block `done` until executed" was left unchanged while the same document's Cross-Tenant Negative Evidence and Planned Verification sections were updated in this diff to record passed/executed results (2026-08-14, rerun 2026-08-17). The sentence now contradicts the rest of the file it lives in. **Applied 2026-08-31:** replaced with a dated correction pointing to the executed Cross-Tenant Negative Evidence results.

Five false-positive/no-action items from this pass are recorded here only for the audit trail, not as action items: (1) an apparent `sprint-status.yaml` hunk touching the Story 24-6 and 24-8 rows was an artifact of how this review's diff was reconstructed across intervening commits — `git show cacb1398 -- sprint-status.yaml` confirms Story 24.7's own commit touches only its own row with a dated comment; (2) the story spec and the fourth-pass closure spec intentionally declare different `baseline_commit` values reflecting each document's own authoring time, already explained in the closure spec's scope semantics; (3) the accepted Debug-build blocker is correctly recorded in this story's phase-ledger Change Log rather than `deferred-work.md`, consistent with the closure spec's frozen boundary forbidding edits to that file; (4) `EmbeddingProviderDefaults.Validate` only ever throws `ArgumentException`, so the edge-case-hunter's "unhandled non-`ArgumentException`" scenario is not reachable; (5) the historical-slice-guard's Story 20.2 misclassification finding was already self-corrected within this diff's own fourth-pass history, with no residual state to fix.

## Spec Change Log

- 2026-08-13: Implemented all tasks at baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb`; the required Debug build succeeded with zero warnings/errors and the focused three-class lane passed 64/64 with zero skips.
- 2026-08-13: Applied code-review hardening for null safety, verifier-boundary cancellation, provider-side cancellation, Dapr actor invocation failures, and sanitized validation evidence; added five test cases and restored the Epic 24 context exactly to baseline. The Debug build remained clean and the focused three-class lane passed 69/69 with zero skips.
- 2026-08-14: Closed all fourteen second-pass patch findings: provider failures now retain server-side exception classification, unrecognized exceptions and null lookup tasks have explicit boundary tests, all nine validation-label outcomes plus cancellation cleanup are pinned, lifecycle evidence is reconciled, and the focused three-class lane passes 78/78 with zero skips.
- 2026-08-14: Applied all four third-pass patch groups: warning logs now carry only safe requested-tenant/type classifications, null contract violations are distinguishable, observable logging behavior and complete dimension diagnostics are pinned, and lifecycle scope is reconciled 9/9 as eight owned paths plus one named exclusion. Recorded the provider-cancellation and unbounded semantic-detail risks as pre-existing deferrals. The clean Debug build passed and the focused three-class lane passed 80/80 with zero skips.
- 2026-08-17: Applied four of the five fourth-pass record patches: mirrored historical/slice context, classified Story 20.2 as an anti-template, recorded the approving proposal as historical-only provenance, and re-derived live anchors after Story 24.8. The status patch remains open and this spec stays in-progress because the required Debug build is blocked by an unaccepted concurrent-tree analyzer failure.
- 2026-08-17: Administrator accepted the exact unrelated Debug-build blocker with its recorded owner, consequence, and reopen trigger; closed the fifth patch and synchronized the implementation spec to review.
- 2026-08-31: Fifth-pass adversarial review found no functional defect; resolved its one decision-needed finding (unit-level AC1-AC3 coverage confirmed sufficient) and applied its two record-only patches (reformatted `deferred-work.md` entries to the structured schema; corrected a stale "pending" Dev Notes sentence). Fresh independent build/test rerun at HEAD `b42e0f64` passed clean: 0 warnings/errors, 95/95 tests, 0 failed/skipped. No source or test file changed this pass.

## Design Notes

Validate the full returned embedding configuration so the verifier agrees with live ingestion/search policy. Catch only established provider-unavailable failures, keep validation failures explicit, and let unrecognized exceptions propagate. Caller-requested cancellation is rethrown; provider-side cancellation when the caller token is not cancelled is classified as configuration unavailability. Server diagnostics carry only the requested tenant ID and a safe concrete failure type/classification; exception objects and messages are never attached. The actor currently masks corrupt persisted state with defaults; this slice verifies the provider result and must not overclaim detection behind that boundary.

Remediation runtime checklist: not applicable — no workflow/runtime dispatch, cleanup/dedup, or rollback surface is touched.

## Verification

**Commands:**
- `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: zero warnings and errors after any audit-only fallback is recorded separately.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` -- expected: all focused verifier, cross-tenant denial, and provider-isolation tests pass with zero skips.
- `{ git diff --name-only 8feb2a2dff986c037de2a0875d00eb9aa32705bb..dc5fde62; printf '%s\n' _bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md references/Hexalith.FrontComposer; } | sort -u > /tmp/hexalith-story-24-7-closure-paths.txt` -- expected: the canonical readiness scope contains ten paths: nine owned plus the named FrontComposer exclusion.
- `python3 tools/check-story-review-readiness.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-closure-paths.txt` -- expected: C1 executes on `main`, all ten paths are declared, and the gate passes; do not use `--derive-cumulative`.
- `python3 tools/check-story-slice-scope.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-closure-paths.txt --require-record` -- expected: historical-slice guard passes.
- `python3 tools/check-tenant-isolation-evidence.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-closure-paths.txt` -- expected: cross-tenant negative evidence passes.
- `git diff --check` -- expected: no whitespace errors.

**Executed results (2026-08-14):** Clean Debug build passed in 11.58 seconds with 0 warnings and 0 errors; the focused verifier, authorization, and provider lane passed 80 tests in 7.188 seconds with 0 failures and 0 skips. The full baseline-to-worktree set contained nine paths and no untracked paths. Review readiness executed C1 on `main`, reported `C1: all 9 changed paths are declared.`, and passed; the historical-slice and tenant-isolation-evidence guards passed, and `git diff --check` reported no whitespace errors.

**Fourth-pass closure results (2026-08-17):** The exact Debug build is blocked by four concurrent-tree errors: CS0618 at `TenantExportService.cs:134`, `TenantExportService.cs:417`, and `TenantIsolationVerifier.cs:785`, plus SER301 at `ReleaseDedupKeyIfOwnedActivity.cs:35`. The Administrator accepted this exact unrelated blocker for the record-only closure; owner: concurrent tree; consequence: no fresh Debug-build certification; reopen trigger: an error enters Story 24.7-owned work or the built-assembly tenant lane regresses. The prescribed built-assembly lane passed 95/95 with zero failures/skips in 10.640 seconds; Story 24.7 accounting remains +28 and 52 -> 80, while the 15 additional observed cases are external same-lane work committed by Story 24.8 at `003fd21488d60307cd932a3139f69319a25cea66`. The fixed inventory contains ten paths (nine owned plus the FrontComposer exclusion); status-sensitive readiness, historical-slice, tenant-isolation-evidence, and whitespace gates were rerun after review synchronization. Post-review rerun: the same focused lane passed 95/95 with zero failures/skips in 11.561 seconds, the accepted four-error Debug-build blocker repeated exactly, and readiness, historical-slice, tenant-evidence, and whitespace checks remained green.

## Suggested Review Order

**Tenant-authoritative verification**

- Start with the requested-tenant lookup, validation, and independent dimension comparisons.
  [`TenantIsolationVerifier.cs:231`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L231)

- Independent configuration comparisons preserve raw-versus-NL consistency as a secondary assertion.
  [`TenantIsolationVerifier.cs:323`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L323)

- Classification-only warnings distinguish failures without logging exception payloads.
  [`TenantIsolationVerifier.cs:836`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L836)

- Confirm composition reuses the existing tenant-scoped configuration provider.
  [`MemoriesServerServiceCollectionExtensions.cs:365`](../../../../../src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs#L365)

**Tenant isolation evidence**

- Three-way mismatch coverage pins both authoritative and secondary diagnostics.
  [`TenantIsolationVerifierTests.cs:156`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L156)

- Valid 1536-dimensional configuration proves the implementation is not default-bound.
  [`TenantIsolationVerifierTests.cs:279`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L279)

- Observable logging tests pin safe classifications and exclude sensitive exception messages.
  [`TenantIsolationVerifierTests.cs:232`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L232)

- Confirm mismatched-tenant POST verification is denied before every dependency.
  [`ServerEndpointAuthorizationTests.cs:104`](../../../../../tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs#L104)

**Lifecycle and evidence**

- Review command-backed cross-tenant evidence and append-only phase accounting.
  [`24-7-tenant-configured-vector-dimension-verification.md:73`](../../../archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md#L73)

- Finish with explicitly deferred provider-cancellation and diagnostic-bounding risks.
  [`deferred-work.md:3287`](../../../deferred-work.md#L3287)

## Original planning acceptance criteria

1. Raw and natural-language `FT.INFO` dimensions are compared independently with the requested tenant's configured dimension; the check passes only when all three values agree.
2. An equally wrong raw/NL pair fails with expected and actual dimensions plus tenant-scoped reindex guidance.
3. Verification of tenant A requests only tenant A's `ITenantEmbeddingConfigProvider` value; another tenant's dimension cannot satisfy or fail the check.
4. An unavailable or invalid configuration source fails closed with actionable configuration/backend guidance and never falls back to raw-versus-NL equality; this story does not recreate indexes or run migration.

## Prior builds

### spec-24-7-fourth-pass-action-item-closure.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 24.7 is behaviorally complete, but five review patches leave its anchors, historical/slice context, provenance, and lifecycle status inconsistent.

**Approach:** Repair the records, rerun focused tenant-isolation evidence, and synchronize story/spec/sprint to `review` only after the gates pass.

## Boundaries & Constraints

**Always:** Preserve frozen intent/ACs, runtime behavior, append-only phase accounting, and unrelated dirty work. Derive anchors from live symbols and retain exact tenant-negative evidence.

**Ask First:** Any source/test or frozen-content change, public contract change, fifth writable file, accepted evidence blocker, or transition to `done`.

**Never:** Edit Story 24.6/24.8, `deferred-work.md`, submodules, source, tests, or the proposal; use history as completion proof; broaden Story 20.2 reuse; or advance status with an open finding/gate.

</frozen-after-approval>

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.7 | `current-narrow-pattern` | Close five record defects without widening the configured-dimension outcome. |
| Story 20.2 | `anti-template` | Re-run only current POST `/verify` denial-before-dependency evidence; do not reuse its wider story shape. |
| 2026-08-04 proposal | `historical-reference-only` | Preserve bounded 24.7 approval/registration provenance, never completion evidence. |

## Slice Proof

This is not a second story. It closes five record defects inside Story 24.7's existing outcome. Runtime, tests, provider policy, contracts, and adjacent stories remain unchanged; proof is record agreement plus fresh tenant-denial and lifecycle gates.

## Code Map

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md:5` -- status, mirrored history/slice, live anchors, five findings, change log.
- `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md:29` -- classifications, `code-review` row, File List, final status.
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml:427` -- synchronize only Story 24.7 after gates.
- `TenantIsolationVerifier.cs:23` -- read-only anchors: provider field `:35`, constructor `:46`, semantic check `:231`, comparisons `:323/:329/:335`, warning `:836`.
- `ITenantEmbeddingConfigProvider.cs:17`, `TenantEmbeddingConfigProvider.cs:47`, `EmbeddingProviderDefaults.cs:213`, `IndexSchemaDefinitions.cs:430`, `MemoriesServerServiceCollectionExtensions.cs:365` -- read-only lookup, routing, validation, schema, and DI anchors.
- `TenantIsolationVerifierTests.cs:83/:121/:156/:197/:232/:279` and `ServerEndpointAuthorizationTests.cs:104` -- read-only dimension matrix and POST denial proof.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md` -- close five patches without changing frozen content.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md` -- align classifications, append exact `+0` evidence, and reconcile File List.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md` -- record closure verification.
- [x] `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` -- set only Story 24.7 to `review` after gates.

**Acceptance Criteria:**
- Given five findings, when closure is recorded, then all are checked and both records agree on classification, slice, and live anchors.
- Given Story 20.2 and the proposal, when either record is read, then only anti-template denial evidence and historical-only provenance are permitted.
- Given fresh tenant evidence and green gates, when synchronization runs, then story/spec/sprint read `review`, accounting remains `+0` and `52 -> 80`, File List is nine owned paths plus the FrontComposer exclusion, and unrelated content is untouched.

## Spec Change Log

- 2026-08-17: Applied four of five record patches, reconciled nine owned paths plus the FrontComposer exclusion, and reran focused tenant evidence. The built-assembly lane passed 95/95 (Story 24.7 remains 52 -> 80 with external Story 24.8 +15); readiness, historical-slice, tenant-evidence, and whitespace gates passed. The exact Debug build is blocked by four unaccepted concurrent-tree analyzer errors, so the final review-status patch and sprint synchronization remain open.
- 2026-08-17: Administrator accepted the exact unrelated Debug-build blocker with its recorded owner, consequence, and reopen trigger. Closed the fifth patch, marked every task complete, and synchronized story, original spec, closure spec, and sprint row to review.
- 2026-08-17: Applied Step-04 verification-record patches: aligned the current focused-lane expectation to 95/95 while preserving Story 24.7's 52 -> 80 accounting plus external Story 24.8 +15, distinguished the full-review baseline from the fixed readiness inventory, and aligned the original spec's current commands to the canonical ten-path scope.
- 2026-08-17: Completed the build workflow, marked this closure spec done, and appended the concern-ordered reviewer trail.

## Verification

**Scope semantics:** Frontmatter baseline `98e27534e5c9d0fbe84795228d5291868fb58b30` governs the full adversarial review diff. The fixed `8feb2a2dff986c037de2a0875d00eb9aa32705bb..dc5fde62` inventory below is intentionally the canonical Story 24.7 readiness scope—nine owned paths plus the FrontComposer exclusion—not the full review diff.

**Commands:**
- `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: zero warnings/errors or exact unrelated blocker.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` -- expected: 95/95, zero failures/skips; Story 24.7 accounting remains 52 -> 80 and the additional 15 cases are external Story 24.8 work.
- `{ git diff --name-only 8feb2a2dff986c037de2a0875d00eb9aa32705bb..dc5fde62; printf '%s\n' _bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md references/Hexalith.FrontComposer; } | sort -u > /tmp/hexalith-story-24-7-closure-paths.txt` -- expected: ten paths: nine owned plus one named exclusion.
- `python3 tools/check-story-review-readiness.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-closure-paths.txt` -- expected: all ten paths declared; pass.
- `python3 tools/check-story-slice-scope.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-closure-paths.txt --require-record` -- expected: pass.
- `python3 tools/check-tenant-isolation-evidence.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-closure-paths.txt` -- expected: pass.
- `git diff --check` -- expected: no whitespace errors.

**Results (2026-08-17):**

- Debug build: blocked with 0 warnings and 4 errors — CS0618 at `TenantExportService.cs:134`, `TenantExportService.cs:417`, and `TenantIsolationVerifier.cs:785`; SER301 at `ReleaseDedupKeyIfOwnedActivity.cs:35`. Administrator accepted this exact unrelated blocker for the record-only closure. Owner: concurrent tree. Consequence: no fresh Debug-build certification. Reopen trigger: an error enters Story 24.7-owned work or the built-assembly tenant lane regresses.
- Built-assembly focused lane: 95/95 passed, 0 failed/skipped, 11.561 seconds. Story 24.7 accounting remains phase `+0`, cumulative `+28`, and `52 -> 80`; the external `+15` is Story 24.8 commit `003fd21488d60307cd932a3139f69319a25cea66`.
- Path inventory: 10 paths — nine owned plus `references/Hexalith.FrontComposer` as the named exclusion.
- Review readiness: passed with `C1: all 10 changed paths are declared.`
- Historical-slice guard: passed with `story-slice-scope: OK`.
- Tenant-isolation evidence guard: passed with `Cross-tenant negative evidence validation passed.`
- Whitespace: `git diff --check` exited 0; only expected line-ending notices were emitted.
- Lifecycle: Story 24.7, its implementation spec, and sprint status are synchronized to `review`; this closure spec is `done`.

## Suggested Review Order

**Closure contract**

- Start with mirrored classifications, slice boundaries, live anchors, and closed findings.
  [`spec-24-7-tenant-configured-vector-dimension-verification.md:45`](../../../archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md#L45)

- Confirm the closure preserves narrow provenance and excludes adjacent story scope.
  [`spec-24-7-fourth-pass-action-item-closure.md:33`](../../../archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md#L33)

**Lifecycle evidence**

- Review append-only phase accounting and the final post-review verification ledger.
  [`24-7-tenant-configured-vector-dimension-verification.md:102`](../../../archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md#L102)

- Verify only Story 24.7 advanced to review with blocker disposition recorded.
  [`sprint-status.yaml:427`](../../../archive-v6/sprint-status.yaml#L427)

**Certification**

- Inspect exact commands, frozen inventory semantics, results, and reopen trigger.
  [`spec-24-7-fourth-pass-action-item-closure.md:74`](../../../archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md#L74)

### 24-7-tenant-configured-vector-dimension-verification.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md`. This is earlier evidence, not a second plan.

# Story 24.7: Tenant-Configured Vector Dimension Verification

Status: done

Owner: Winston / Architect and Developer

Implementation source: [Story 24.7 implementation spec](../../../archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md).
The approved requirements and history remain canonical here; implementation tasks and command-backed
execution evidence are maintained in the linked spec and reconciled below.

## Story

As an operator,
I want semantic index dimensions checked against the requested tenant's embedding configuration,
so that two equally wrong indexes cannot pass isolation verification.

## Acceptance Criteria

1. Given the requested tenant's configured dimensions and `FT.INFO` for raw and natural-language semantic indexes, when verification runs, then each index is compared independently with the tenant configuration and the check passes only when all three values agree.
2. Given both indexes report the same dimension but the requested tenant's configuration reports a different dimension, when verification runs, then `SemanticIsolation` fails with expected and actual dimensions plus tenant-scoped reindex guidance.
3. Given tenant A and tenant B have different configured dimensions, when tenant A is verified, then `ITenantEmbeddingConfigProvider.GetAsync` is called only for tenant A and tenant B's value cannot satisfy or fail tenant A's check.
4. Given the tenant configuration source is unavailable or returns invalid dimensions, when verification runs, then it fails closed with actionable backend/configuration guidance and does not fall back to raw-versus-NL equality. This story does not recreate indexes or run migration.

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.3 | `historical-reference-only` | Preserve FT.INFO parsing and the fail-closed result contract; do not treat pair equality as sufficient. |
| `ITenantEmbeddingConfigProvider` | `current-narrow-pattern` | Reuse the requested-tenant cached configuration source already consumed by search and tenant endpoints. |
| Raw-versus-NL equality alone | `anti-template` | Retain only as a secondary consistency assertion; never use it as dimension authority. |
| Story 20.2 | `anti-template` | Re-run only the current POST `/verify` denial-before-dependency assertion; do not reuse its wider story shape. |
| 2026-08-04 Sprint Change Proposal | `historical-reference-only` | Preserve bounded Story 24.7 approval and registration provenance; never use the proposal as completion evidence. |

## Slice Proof

- One independently demonstrable outcome: both semantic index families match the requested tenant's configured dimension.
- Demonstration boundary: focused verifier tests cover correct, equally wrong, one wrong, cross-tenant configuration, unavailable source, and invalid source cases.
- Excluded: provider migration, index recreation, marker scanning, graph evidence, and ACL routing.

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md` — UPDATE lifecycle, evidence, phase ledger, scope, and File List.
- `_bmad-output/initiative-memories/deferred-work.md` — UPDATE with the workflow-generated Story 24.7 review deferrals.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md` — ADD implementation contract, verification record, and review trail.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md` — ADD fourth-pass record repair and verification closure.
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` — UPDATE only through workflow status synchronization.
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` — UPDATE verifier composition with the existing configuration provider.
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` — UPDATE tenant-authoritative dimension verification and fail-closed handling.
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs` — UPDATE method-correct denial-before-dependency evidence.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs` — UPDATE dimension, tenant, failure, cancellation, and read-only coverage.

## Dev Notes

Inject or otherwise consume `ITenantEmbeddingConfigProvider` at the verifier boundary. The configured dimension is authoritative for the requested tenant; raw-versus-NL equality remains a secondary consistency check. Configuration lookup must fail closed and must not trigger tenant lifecycle or reindex behavior.

Affected tenant-sensitive surfaces are `TenantIsolationVerifier`, its dependency registration, `ITenantEmbeddingConfigProvider`, semantic `FT.INFO` evidence, and the tenant verification endpoint. Completion must cite Story 20.2 denial-before-dependency evidence and Story 24.3 fail-closed verifier/tenant-marker evidence. **[Correction 2026-08-31: executed, not pending — see Cross-Tenant Negative Evidence below, passed 2026-08-14 and rerun 2026-08-17.]**

### Epic AC Verification

Verified 2026-08-04 against `e902181dcdce599187e74fd2c3c9b12f995dcc18`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| Story 24.3 compares raw and natural-language dimensions but an equally wrong pair can pass. | implementation | `rg -n 'rawDimensions|naturalLanguageDimensions' src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` | Current verifier compares the two index values with each other only. | confirmed |
| A requested-tenant embedding configuration source already exists. | capability | `rg -n 'interface ITenantEmbeddingConfigProvider|GetAsync\\(' src/Hexalith.Memories.Server/Ingestion/ITenantEmbeddingConfigProvider.cs` | The provider exposes tenant-scoped `GetAsync`. | confirmed |
| Tenant configuration provider registration exists but the verifier does not consume it. | composition | `rg -n 'ITenantEmbeddingConfigProvider|TenantIsolationVerifier' src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` | The provider is registered; the verifier has no provider dependency. | confirmed |

## Cross-Tenant Negative Evidence

- **Surfaces:** Tenant verification endpoint, `TenantIsolationVerifier`, requested-tenant embedding configuration lookup, and semantic index metadata.
- **Tests:** `TenantIsolationVerifierTests.VerifyAsync_UsesRequestedTenantConfigurationOnly`, `TenantIsolationVerifierTests.VerifyAsync_EqualIndexDimensionsDifferentFromTenantConfig_ReturnsFailed`, and `ServerEndpointAuthorizationTests.TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies`.
- **Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests`.
- **Result:** passed 2026-08-14 — 80 test cases passed with zero failures or skips; tenant A was the sole configuration lookup, the valid 1536-dimension path passed, equal and three-way dimension mismatches produced both configured-dimension and secondary raw-versus-NL diagnostics, every mapped invalid-configuration field label was pinned, null/unavailable/invalid provider responses failed closed with sanitized evidence and safe server-side classifications, unrecognized provider exceptions propagated, caller cancellation interrupted the verifier while the fake provider task remained pending and was manually cancelled afterward for test cleanup, and the tenant-B POST verification route was forbidden before Dapr/actor, Redis, or FalkorDB access.
- **Fresh closure rerun:** passed 2026-08-17 — the prescribed built-assembly lane passed 95/95 with zero failures/skips in 10.640 seconds. Story 24.7 remains the original 80-case share (52 + 28); the 15 additional observed cases are external same-lane Story 24.8 work committed at `003fd21488d60307cd932a3139f69319a25cea66`. The tenant-B POST denial-before-dependency case reran in the passing lane. The Administrator subsequently accepted the exact unrelated Debug-build blocker recorded below, so the record is synchronized to review.
- **Story 24.3 fail-closed/tenant-marker evidence:** the canonical [Story 24.3 completion record](../../../archive-v6/build-records/spec-24-3-physical-tenant-isolation-and-verifier-scaling.md#validation-results) records the verifier plus raw/chunk/NL semantic-writer lane passing 35 tests, including planted tenant-marker mismatch and missing-marker fail-closed behavior; Story 24.7 preserves those structural checks and reruns the complete current verifier class above.

## Planned Verification

| Focused evidence | Command | Required result | Status |
| :--------------- | :------ | :-------------- | :----- |
| Dimension authority negatives | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` | Includes passing `VerifyAsync_ValidNonDefaultConfiguredDimensions_AllChecksPass`, `VerifyAsync_ConfigRawAndNaturalLanguageDimensionsAllDiffer_ReturnsEveryDiagnostic`, `VerifyAsync_EqualIndexDimensionsDifferentFromTenantConfig_ReturnsFailed`, `VerifyAsync_UsesRequestedTenantConfigurationOnly`, and `VerifyAsync_EmbeddingConfigUnavailable_FailsClosed`. | passed 2026-08-14 — combined required lane 80/80, zero failures/skips |
| Story 20.2 denial-before-dependency | Same combined command above; method-correct proof is `TenantVerifyPost_WithMismatchedTenant_ReturnsTenantForbiddenBeforeDependencies`. | Unauthorized tenant verification is denied before config and backend access where applicable. | passed 2026-08-14 — POST returned `TENANT_FORBIDDEN` with all Dapr/actor, Redis, and FalkorDB call ledgers empty |

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-08-13 | create-story | Adopted the canonical phase ledger before implementation, linked the implementation spec, aligned the story status and baseline to the current implementation handoff, and preserved the approved Story and Acceptance Criteria unchanged. Owner: Amelia / Developer. Earlier deltas are not reconstructed; this runner-observed point is the story baseline. | Phase delta **+0 test cases**; cumulative story delta **+0**. Baseline discovery: **52 test cases**, 0 failed, 0 skipped. Command: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false`, then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests`. | `matched 4/4` against baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb`: the story record, implementation spec, epic context refresh, and sprint-status transition are the complete pre-implementation story-scoped worktree set. No exclusions. |
| 2026-08-13 | dev-story | Made the requested tenant's fully validated embedding configuration authoritative for both semantic index dimensions, preserved the independent raw-versus-NL assertion and existing structural checks, converted only established configuration-backend failures into a failed `SemanticIsolation` result, preserved cancellation, wired the existing singleton provider, and added matrix plus POST denial-before-dependency evidence. | Phase delta **+12 test cases**; cumulative story delta **+12**. The comparable three-class xUnit lane increased **52 -> 64 test cases** and passed with 0 failures/skips in 5.799 seconds. No external same-lane delta. Exact commands: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false`; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests`. | `matched 8/8` against baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb` using `{ git diff --name-only HEAD; git ls-files --others --exclude-standard; } | sort -u`: all eight cumulative story paths were declared at that phase. [Correction 2026-08-14: review restored `epic-24-context.md` to baseline, so the current cumulative File List is the seven-entry list below.] No exclusions. |
| 2026-08-13 | code-review | Guarded the injected provider and null lookup results, enforced caller cancellation over a genuinely pending provider task with `WaitAsync`, classified provider-side cancellation and `ActorMethodInvocationException` as fail-closed configuration unavailability, and replaced validation exception text with bounded field-level evidence while retaining tenant-scoped correction/retry guidance. Restored the Epic 24 context exactly to baseline so it is absent from the cumulative diff. | Phase delta **+5 test cases**; cumulative story delta **+17**. The comparable three-class xUnit lane increased **64 -> 69 test cases** during review (**52 -> 69** cumulative) and passed with 0 failures/skips in 6.126 seconds. Exact commands/results: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` — succeeded in 11.15 seconds with 0 warnings/errors; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` — 69/69 passed, 0 failed/skipped. | `matched 7/7` against baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb` using `{ git diff --name-only HEAD; git ls-files --others --exclude-standard; } | sort -u`: all seven cumulative story paths are declared below; restored `_bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md` is absent. No exclusions. |
| 2026-08-14 | code-review | Second-pass six-layer adversarial review (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor, historical-slice-guard, story-phase-ledger) over the full 917-line cumulative diff in one unchunked pass. No acceptance-criteria, scope-guard, or ledger violations; no code changes applied this pass. 14 patch findings and 1 deferred finding recorded in the spec Review Findings section; Epic AC rows, remediation-runtime-checklist applicability (not applicable — note pending as an action item), and Story 20.2 denial evidence independently re-derived. Status returned to in-progress pending the action items. | Phase delta **+0 test cases**; cumulative story delta **+17** (52 -> 69); no external same-lane delta. Independent re-run: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` — succeeded, 0 warnings/errors; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` — 69/69 passed, 0 failed/skipped. Readiness gate re-run: `python3 tools/check-story-review-readiness.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file <(git diff --name-only 8feb2a2d..HEAD \| sort -u) --derive-cumulative` — final line `Story review readiness validation passed.`; the bare `--story-key` form fails closed with C1 empty-changed-set, as documented for committed work on the default branch. | `matched 7/7` against baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb` using `git diff --name-only 8feb2a2d..HEAD \| sort -u`: all seven cumulative story paths are declared below. Uncommitted `references/Hexalith.FrontComposer` gitlink drift is inherited worktree noise outside story scope and was not absorbed. Review not chunked. No exclusions. |
| 2026-08-14 | code-review | Applied all fourteen second-pass patches: retained sanitized client evidence while logging recognized provider exceptions with concrete types, pinned every validation-label arm plus the deliberately narrow exception/cancellation/null-task boundaries, repaired the constructor/test idioms and historical evidence, and recorded checklist/Story 24.3 continuity. | Phase delta **+9 test cases**; cumulative story delta **+26**. The comparable three-class xUnit lane increased **69 -> 78 test cases** during this patch pass (**52 -> 78** cumulative) and passed with 0 failures/skips in 8.054 seconds. No external same-lane delta. Exact commands: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` — succeeded in 2.05 seconds with 0 warnings/errors; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` — 78/78 passed, 0 failed/skipped. | `matched 7/7` against baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb` using `git diff --name-only 8feb2a2d..HEAD \| sort -u`: all seven cumulative story paths are declared below. Uncommitted `_bmad-output/initiative-memories/deferred-work.md` and `references/Hexalith.FrontComposer` changes are inherited worktree noise outside Story 24.7 scope and were not absorbed. No exclusions. **[Correction 2026-08-14: `deferred-work.md` is a workflow-generated Story 24.7 deferral and therefore joins the current File List; `references/Hexalith.FrontComposer` remains externally owned and is now recorded under `### File List Exclusions`.]** |
| 2026-08-14 | code-review | Applied the four triaged third-pass patches without changing the frozen intent: removed exception objects/messages from provider-failure logs while retaining exact safe classifications, added classifications for null lookup contracts, pinned observable warning behavior, added the valid non-default and complete three-way dimension paths, reconciled lifecycle scope against the full worktree, and recorded the provider-cancellation and unbounded semantic-detail risks as pre-existing deferrals. | Phase delta **+2 test cases**; cumulative story delta **+28**. The comparable three-class xUnit lane increased **78 -> 80 test cases** during this patch pass (**52 -> 80** cumulative) and passed with 0 failures/skips in 7.188 seconds. No external same-lane delta. Exact commands: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` — succeeded in 11.58 seconds with 0 warnings/errors; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` — 80/80 passed, 0 failed/skipped. | `matched 9/9` against baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb` using `{ git diff --name-only 8feb2a2d; git ls-files --others --exclude-standard; } \| sort -u`: eight paths are declared in the current File List and the pre-existing `references/Hexalith.FrontComposer` gitlink drift is the one machine-readable exclusion owned by `workspace user`. No untracked paths were present. |
| 2026-08-16 | code-review | Fourth-pass six-layer adversarial review (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor, historical-slice-guard, story-phase-ledger) over the full 1279-line cumulative diff (8 files, +1027/-21 lines) against baseline `8feb2a2d`. All four Acceptance Criteria and constraints re-confirmed in substance. 14 raw findings triaged across layers: 0 decisions, 5 patches (left as open action items in `spec-24-7-...md` per Administrator election), 1 pre-existing deferred finding, and 8 dismissed. No source, test, or governance defect was repaired this phase; 5 patch action items remain open. Status returned to in-progress pending the action items. | Phase delta **+0 test cases**; cumulative story delta **+28** (52 -> 80); no external same-lane delta. Independent re-run: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` — passed 80/80 with 0 failures/skips in 10.542 s. | `matched 9/9` against baseline `8feb2a2dff986c037de2a0875d00eb9aa32705bb` using `git diff --name-only 8feb2a2d..dc5fde62 \| sort -u`: all eight cumulative story paths are declared in `## File List` plus the one named `references/Hexalith.FrontComposer` exclusion. Readiness gate re-run `python3 tools/check-story-review-readiness.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-scope-paths.txt` passed with final line `Story review readiness validation passed.`; historical-slice and cross-tenant evidence guards passed. Review not chunked. |
| 2026-08-17 | code-review | Applied four fourth-pass record patches without changing frozen intent or runtime: re-derived live anchors after Story 24.8, mirrored Historical Context Classification and Slice Proof, restricted Story 20.2 to the POST denial anti-template, recorded the approving proposal as historical-only provenance, and reconciled the closure artifact as the ninth owned path. The review-status patch initially remained open because the required build blocker had not yet been accepted. | Phase delta **+0 test cases**; cumulative Story 24.7 delta **+28** (**52 -> 80**). External same-lane delta **+15 test cases** from Story 24.8 commit `003fd21488d60307cd932a3139f69319a25cea66`, so the current built-assembly command observed **95/95**, 0 failed/skipped in 10.640 seconds. Exact command: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests`. Build command `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` is blocked by CS0618 at `TenantExportService.cs:134/:417` and `TenantIsolationVerifier.cs:785`, plus SER301 at `ReleaseDedupKeyIfOwnedActivity.cs:35`; owner: concurrent tree, consequence: no fresh build certification, reopen trigger: those four analyzer errors are resolved or the blocker is explicitly accepted. | `matched 10/10` using `{ git diff --name-only 8feb2a2dff986c037de2a0875d00eb9aa32705bb..dc5fde62; printf '%s\n' _bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md references/Hexalith.FrontComposer; } \| sort -u`: nine owned paths are declared below and `references/Hexalith.FrontComposer` is the one named exclusion. Readiness reported `C1: all 10 changed paths are declared.` and passed; historical-slice and tenant-evidence guards passed. |
| 2026-08-17 | code-review | Administrator accepted the exact unrelated Debug-build blocker for this record-only closure after reviewing the recorded scope, consequence, and reopen trigger; closed the fifth patch and synchronized story/spec/closure/sprint to review. | Phase delta **+0 test cases**; cumulative Story 24.7 delta remains **+28** (**52 -> 80**) with external Story 24.8 delta **+15** and the prior built-assembly result **95/95**, 0 failed/skipped. Evidence command remains `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests`. Accepted blocker owner: concurrent tree. Consequence: no fresh Debug-build certification for this record-only closure. Reopen trigger: any of the four analyzer errors enters a Story 24.7-owned change or the built-assembly tenant lane regresses. | `matched 10/10` against the same fixed inventory: nine owned paths plus the named FrontComposer exclusion. Status-sensitive readiness, historical-slice, tenant-evidence, and whitespace gates were rerun after synchronization. |

| 2026-08-17 | code-review | Applied the three Step-04 verification-record patches: aligned the current focused-lane expectation to 95/95 without changing Story 24.7 accounting, distinguished the full adversarial-review baseline from the fixed canonical readiness inventory, and aligned the original implementation spec's current verification commands to that ten-path scope. | Phase delta **+0 test cases**; cumulative Story 24.7 delta remains **+28** (**52 -> 80**). External same-lane Story 24.8 delta remains **+15**, producing the current observed **95/95**, 0 failed/skipped in **11.561 seconds**. Exact focused command: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests`. The accepted Debug-build blocker repeated exactly: CS0618 at `TenantExportService.cs:134`, `TenantExportService.cs:417`, and `TenantIsolationVerifier.cs:785`, plus SER301 at `ReleaseDedupKeyIfOwnedActivity.cs:35`; 0 warnings, 4 errors. | `matched 10/10` using `{ git diff --name-only 8feb2a2dff986c037de2a0875d00eb9aa32705bb..dc5fde62; printf '%s\n' _bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md references/Hexalith.FrontComposer; } \| sort -u`: nine owned paths plus the named FrontComposer exclusion. Readiness passed with `C1: all 10 changed paths are declared.`; historical-slice, tenant-evidence, and whitespace gates passed. |
| 2026-08-31 | code-review | Fifth-pass six-layer adversarial review (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor, historical-slice-guard, story-phase-ledger), diff reconstructed as `8feb2a2d..dc5fde62` plus the four record-only paths from `dc5fde62..cacb1398` (12 files, +1229/-43 lines). 21 raw findings after dedup: 1 decision (resolved — unit-level AC1-AC3 coverage confirmed sufficient, no HTTP-level failing-case test added), 2 patches (applied — `deferred-work.md` entries reformatted to the structured schema; stale "pending" Dev Notes sentence corrected), 18 dismissed (mostly a diff-reconstruction artifact independently confirmed via `git show cacb1398` plus items already recorded as accepted deferrals). No new source or test defect found; all four Acceptance Criteria and Boundaries re-confirmed. Story and spec Review Findings sections updated; no functional code changed. | Phase delta **+0 test cases** (doc-only patches). Cumulative Story 24.7 delta remains **+28** (**52 -> 80**). External same-lane Story 24.8 delta remains **+15**. Fresh independent re-run at HEAD `b42e0f64` (build no longer blocked — the previously accepted CS0618/SER301 blocker does not reproduce, as expected once the concurrent-tree commits that carried it landed): `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` — succeeded in 39.58 seconds with 0 warnings/errors; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests` — 95/95 passed, 0 failed/skipped in 12.335 seconds. | `matched 9/9`: this pass's own uncommitted edits (`git status --short`) touched only `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md`, `deferred-work.md`, and `spec-24-7-tenant-configured-vector-dimension-verification.md`, all three already declared in the canonical File List below; no new path added, no exclusion changed. `24-8-semantic-isolation-key-family-classification.md`, `spec-24-8-...md`, and `sprint-status.yaml` also show as modified on disk from a concurrent session working Story 24.8; those changes are not owned by this review and were not touched or absorbed. |

### Final Gate Evidence

- Full-worktree changed set: `{ git diff --name-only 8feb2a2d; git ls-files --others --exclude-standard; } | sort -u > /tmp/hexalith-story-24-7-scope-paths.txt` — produced nine paths: eight declared File List entries plus the one named FrontComposer exclusion; no untracked paths were present.
- Review readiness: `python3 tools/check-story-review-readiness.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-scope-paths.txt` — passed 2026-08-14 with `C1: all 9 changed paths are declared.` and final line `Story review readiness validation passed.`; C1 executed on `main` because `--derive-cumulative` was deliberately omitted.
- Historical-slice guard: `python3 tools/check-story-slice-scope.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-scope-paths.txt --require-record` — passed 2026-08-14 with `story-slice-scope: OK` for the story artifact.
- Tenant-isolation evidence guard: `python3 tools/check-tenant-isolation-evidence.py --story-key 24-7-tenant-configured-vector-dimension-verification --changed-files-file /tmp/hexalith-story-24-7-scope-paths.txt` — passed 2026-08-14 with final line `Cross-tenant negative evidence validation passed.`
- Whitespace: `git diff --check` — passed 2026-08-14 with no whitespace errors; Git emitted only expected checkout line-ending notices for touched CRLF-policy files.
- Fourth-pass closure gates: the ten-path inventory, readiness, historical-slice, tenant-evidence, and whitespace checks passed 2026-08-17. The built-assembly tenant/auth/provider lane passed 95/95 with the external +15 mapping above. The Administrator accepted the exact unrelated Debug-build blocker; Story 24.7 is synchronized to review.

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-fourth-pass-action-item-closure.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs`

### File List Exclusions

- `references/Hexalith.FrontComposer` — owner: workspace user; pre-existing unrelated gitlink drift explicitly preserved by the user and not owned by Story 24.7.
