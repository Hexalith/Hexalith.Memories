---
title: 'Reserve V1 wire names in one build guard'
type: feature
ticket: 33
created: '2026-12-04'
status: built
baseline_revision: 'c0874e2c85785815a223fb1a64a6f7693ffb828f'
route: full
route_source: auto
risk: low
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
  - _bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/spec-34-33-v1-wire-name-register/acceptance-and-evidence.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R9, CAP-1, FR19, FR44, G6, AD-12, AD-22.

**Problem:** Evidence-bearing V1 wire changes can escape the existing per-type tests and break consumers. Story 34.1 needs the reservation mechanism before adding a URL retry token.

**Approach:** Own one versioned register in Contracts and enforce it in the existing required Contracts Release test lane. The guard checks what serializes today and whether the change preserves prior reservations.

Maintainer decision, 2026-12-05: protect stable public failure-reason-to-code bindings in addition to the public wire vocabulary ("apply recommended"). Preserve the existing reservations and add semantic binding reservations. Do not bind arbitrary call-site positions, private message strings, or refactor-sensitive syntax to the public contract.

## Boundaries & Constraints

**Always:** Reserve names ordinally per owning type, including JSON shape, nullability, presence and order. Register closed sets with versioned values. Keep current omission exceptions field-specific, separate from AD-12 explicit-null intent. Reserve AD-22 states without implying their producer has shipped.

**Never:** Change production serializers, public DTOs, error producers, CLI/MCP, CI configuration, the frozen sprint tracker, or the release decision. Explicit-null emission belongs to 34.34, canonical packet bytes to 33.8, the wider telemetry/clock inventory to 34.40, and intake behavior to 34.1.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| R9 | Baseline | Live JSON contract and initial register | Required lane passes; scoped fields and required closed sets are independently accounted for | A missing required reservation fails even if the producer has not shipped |
| R9 | Drift | Unregistered field, name collision or reuse, changed shape, nullability, omission, order, or added/removed/reassigned closed value | Each independent fixture fails, including coordinated edits to the DTO and a prior reservation | Diagnostic names the owning type or set, offending name/value and expected versus observed difference |
| R9 | Compatible extension | Fresh optional field or closed value before and after registration with explicit introduction version and applicable null/presence rules | Both additions fail unregistered and pass registered, while prior reservations and existing valid payloads remain compatible | Stale or incompatible prior entries still fail |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs` — generated serializer metadata with reflection fallback; consume actual options. Roots are `EvidencePacket`, `SearchResult`, `HybridSearchResult`, `TraversalResult` and `ErrorResponse`. Walk their V1 object/collection closure, and validate `MemoryUnitStatus` and exposed packet closed sets. `TraversalResult.primaryPathIntact` is a serialized internal alias.
- `src/Hexalith.Memories.Server/Endpoints/ErrorResults.cs` and Server endpoint producers — source of emitted error codes. `tests/Hexalith.Memories.Cli.Tests/Cli/ErrorCatalogDriftTests.cs` is an inventory aid, not authoritative for target-typed creation, helper parameters, conditional values or propagated codes; the CLI catalogue includes synthetic codes.
- `tests/Hexalith.Memories.TestHelpers/Documentation/TestRepository.cs` — repository locator. `tests/Hexalith.Memories.Server.Tests/Deployment/ProcessRouteSourceGuard.cs` — precedent for Roslyn syntax checks with the centrally pinned compiler package. `tools/check-story-review-readiness.py` — precedent for trusted CI base comparisons. `.github/workflows/ci.yml` and the pinned Builds `domain-ci.yml` already run this test project in the required Release lane.

## Tasks & Acceptance

**Execution:**

- [x] `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` — add the single tracked register with field-specific observed omissions, the reserved axis vocabulary, shipped status and packet values, and independently inventoried public error codes.
- [x] `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`, `WireContractRegisterGuard.cs`, `WireContractPredecessor.cs` and `PublicV1ErrorCodes.cs` in the same folder — derive effective wire metadata, compare it with the register, validate additive changes against the trusted Git predecessor, and derive public error codes from producer source. Add the centrally pinned compiler reference to `tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj` if needed for source parsing.
- [x] `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterTests.cs` — execute the live guard, the independent negative fixtures and the two extension fixtures. In a disposable copy, change only the wire name on `EvidencePacketAxisEvidence.Score`, and capture actual Release lane rejection and the clean rerun.

**Acceptance Criteria:**

- R9: When the required Contracts lane executes against the baseline, the register guard shall pass with no production serializer changes.
- R9: When the actual score wire name is changed in a disposable copy, the same lane shall return nonzero for the register diagnostic naming `score` and the probe name, with successful compilation.

### Review rework (R9 / AD-12)

- [x] `PublicV1ErrorCodes.cs`, `WireContractSnapshot.cs`, `WireContractRegister.json` and `WireContractPublicErrorCodesTests.cs` — reserve semantic case/tenant export, deletion/provisioning status, and search backend reason-to-code bindings wherever the existing independent discovery reads their conditional producers. Keep the existing source-refresh bindings and all prior entries unchanged. Observe the actual discriminator and branch results, fail closed for an unaccounted public code decision that yields distinct values, and use stable semantic names, not source coordinates, in the register. Separate groups allow a code to carry a stable reason in more than one producer. Prove a swap fails while its token vocabulary is unchanged, and prove a coordinated code/register edit also fails historical comparison.
- [x] `WireContractSnapshot.cs` and `WireContractRegisterTests.cs` — detect integer acceptance/emission for observed closed string enums and unsupported value- or owner-dependent serialization predicates, including on writable fields. Keep framework null/default omission behavior as recorded. Add actual converter and predicate controls.
- [x] `WireContractPredecessor.cs` and `WireContractRegisterTests.cs` — in local validation compare the candidate to HEAD, any origin/main merge base, and the actual first parent, without changing hosted event-base selection. Prove a branch base without the register cannot hide committed drift from the first parent.
- [x] `WireContractSnapshot.cs`, `WireContractRegisterTests.cs` and, if needed, a `WireContract*.cs` fixture — close the backward-read hole for a new nominally optional field. Project representative payloads to prior field names and deserialize, or fail closed where custom validation prevents a supported read-compatibility check. Prove that a field whose custom validation rejects older payloads fails. Existing supported optional field and closed value additions must still pass.

When each of these guard probes runs, it shall reject only the incompatible change and name the affected type, field, set, or reason. No production serializers or error producers change. Keep the single register and existing Contracts lane.

## Design Notes

Use serializer property metadata for effective names and order and verify null/default behavior against serializer rules rather than assuming that a nullable CLR member can be omitted. Serialize closed enum values through their converters. Compare prior entries structurally by owner, member/value and introduction version. Read the trusted PR/push base revision in hosted validation and a genuine local Git predecessor for development. Distinguish an initial register from an unreadable predecessor, and never permit coordinated changes to a historical reservation. Keep standalone CLI synthetic codes and explicitly test-only qualification codes outside the public error set. Do not copy the CLI extraction regex blindly.

## Verification

- `run-with-temp bash -o pipefail -c 'dotnet build tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --configuration Release --artifacts-path "$TMPDIR/artifacts" -m:1 && dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Contracts.Tests/release/Hexalith.Memories.Contracts.Tests.dll" -list full -noLogo | rg -c "^    Test method:"'` — comparable discovery. Rows count native xUnit `Test method:` discovery records. MTP execution-case counts are tracked separately.
- Run `dotnet test --project tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --configuration Release` and the existing shared MTP shard command in disposable workspaces. Re-run both after the score-only mutation and verify successful build, exact guard failure, and nonzero test execution. Store the commands, canonical revision, content/diff identity, diagnostics and counts in this plan or linked durable evidence. The hosted check is distinct from a local run of its command.

## Implementation Notes

- The register is `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`. Initial snapshot: 29 objects, 187 fields and 14 closed sets with 185 total values, including 108 public error codes. Source-coded finite values come from the Server producers, not CLI translations. The source analyzer uses the centrally pinned Roslyn package in Contracts.Tests only.
- Release evidence on 2026-12-04 from the disposable copy of `c0874e2c85785815a223fb1a64a6f7693ffb828f` with the uncommitted story files overlaid. Register SHA-256 was `b87aa9ffbda286cb36a84b973bcc33cd0e96dccf806f58c7590ab1e46afdef9c`.
- From the disposable repository root set `project=tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj`. Direct contract command: `dotnet test --project "$project" --configuration Release --results-directory "$TMPDIR/direct" --report-xunit-trx --report-xunit-trx-filename Hexalith.Memories.Contracts.Tests.trx`. Shared CI shard reproduced locally after a Release build: `dotnet test "$project" --no-build --configuration Release --results-directory "$TMPDIR/shared" --report-xunit-trx --report-xunit-trx-filename Hexalith.Memories.Contracts.Tests.trx </dev/null`.
- Both commands initially passed 639/639. The sole mutation added `[property: JsonPropertyName("scoreDriftProbe")]` on `EvidencePacketAxisEvidence.Score` in `EvidencePacket.cs`. `dotnet build "$project" --configuration Release -m:1` succeeded with zero warnings and errors. Both test commands exited 2 with 638 passed, one failed and zero skipped. `LiveV1WireContractMatchesRegisterAndPredecessor` diagnosed the missing `EvidencePacketAxisEvidence.score` reservation and the unregistered `EvidencePacketAxisEvidence.scoreDriftProbe` wire name. Both commands produced TRX. Removing the scratch mutation restored 639/639 in both lanes. Hosted CI was not dispatched.
- Focused native xUnit ran all 21 cases in `Hexalith.Memories.Contracts.Tests.V1.WireContractRegisterTests`. The live guard and reserved-axis check cover baseline and unshipped reservations. `ReportsIndependentFieldDrift`, `ReportsIndependentClosedValueDrift`, `RejectsSameNameCollisionInSerializerMetadata`, `RejectsDuplicateWireNamesInRegister` and `RejectsCoordinatedDtoAndRegisterRedefinition` cover rejection. `RegisteredOptionalFieldIsCompatibleWithEarlierPayloads` and `RegisteredClosedValuePreservesEarlierValues` (renamed in review) cover before/after registration and prior payloads. Runtime execution cases are 618 → 639, distinct from the verbatim discovery command's 322 → 333 reported entries.

- Prospective `in-review` gate in a private history-preserving copy: `python3 tools/check-story-review-readiness.py --story-key 34-33-reserve-v1-wire-names-in-one-build-guard --changed-files0-file "$TMPDIR/changed-files0"` selected this v7 plan at `in-review`, reconciled 13/13 paths, joined the live ticket and returned `Story review readiness validation passed.` The exact same manifest passed story file scope.

### Final Review Verification

- Reviewed product overlay at Git base `c0874e2c85785815a223fb1a64a6f7693ffb828f`; no implementation commit was created. Overlay SHA-256 `cbfd0680a5c7cf3bc16b94358b12757e2caa2b574cec9c1461adb4fa8cadcaaa` is over the sorted 15 non-plan File List paths, each encoded as UTF-8 path + NUL + lowercase SHA-256 of LF-normalized file bytes + LF. Working-tree register SHA-256 `8bffa869f5a20a64d79f262dcf165a971365906872b9fa72260d0b5bd4083b3f`. The final register contains 29 objects, 187 fields and 190 tokens in 15 closed sets, including 109 HTTP error codes and the four permissions-context tokens.
- Reran both Release commands above from a fresh `run-with-temp` local Git copy with exactly that overlay. For the shared invocation, set `GITHUB_ACTIONS=true GITHUB_EVENT_NAME=pull_request GITHUB_EVENT_PATH="$TMPDIR/pr-event.json"` with the actual base commit in `pull_request.base.sha`, exercising the hosted-predecessor selection in the local run. `dotnet test --project "$project" --configuration Release --list-tests` also completed. Both clean runs passed 659/659 with zero skipped. After the score-only mutation, the standalone Release build passed with zero warnings and errors, and both invocations returned 2. Parsed TRX in each lane reported 659 executed, 658 passed, and only `LiveV1WireContractMatchesRegisterAndPredecessor` failed. Both diagnostics named registered `EvidencePacketAxisEvidence.score` as missing and `EvidencePacketAxisEvidence.scoreDriftProbe` as unregistered. Both commands again passed 659/659 after removing the scratch mutation. This was the required shard command locally, not a hosted Actions run.
- Development discovery and post-review discovery used the exact native command in Verification. Its 341 `Test method:` records are 341 distinct method names. The 19 additional methods versus the baseline expand to 41 xUnit cases in `WireContractRegisterTests` and `WireContractPublicErrorCodesTests`. The new observation fixtures cover nullable, nonfinite, and other shape/presence/order drift and enum reassignments. The public-code fixtures check the anonymous 409, reason reassignment with unchanged token membership, and fail-closed local writes. Registered field and closed-value fixtures still pass while preserving prior reservations; same-current-version additions and older-payload consumption both run.
- Reconfirmed the maintained architecture and ticket anchors, including Contracts ownership, the dedicated URL token gap, shared Contracts lane and tracker freeze. Final diff changes only the owning register, the Contracts test project and this plan. No runtime remediation or cross-tenant surface changed. Story-level evidence is complete locally; ledger-owner disposition, hosted qualification and G6 are not asserted.

- Final gates: `python3 tools/check-story-review-readiness.py --story-key 34-33-reserve-v1-wire-names-in-one-build-guard --changed-files0-file "$TMPDIR/changed-files0"` selected this exact v7 plan in both prospective states, `in-review` and `done`. Both returned `Story review readiness validation passed.` The `in-review` run matched 16/16 paths for C1, both joined the live ticket, and the `done` run applied the final phase and evidence checks. Story file scope passed on the same manifest. BMad records its completed build as `built`.

### Merged-source review verification

- On 2026-12-05, verified merged HEAD `9626e2b4cf2f221fb11dd4310e50521249144784` and implementation `4398e2e4ca4028ce5a7eba09aa95c42a3dbc3148`. All 15 product/test paths retain the recorded overlay digest. The owning register still has 29 objects, 187 fields and 190 values in 15 closed sets. Rechecked the planning anchors and original absence against the recorded baseline. No runtime remediation or cross-tenant surface changed.
- Ran the native Release discovery command under Verification before and after the review. Both runs reported 341 methods. On the clean source and again after restoring the score rename, both Release invocations in Implementation Notes passed all 659 cases, zero skipped. The shared reproduction used PR event base `e4d946c13599dc117d55238017e77f8d70a3dcf5`. On the score rename alone, Release compiled without warnings or errors and both invocations returned 2. Each TRX recorded 658 passes and one failure, the live guard, with `EvidencePacketAxisEvidence.score` missing and `scoreDriftProbe` unregistered. No hosted run is claimed.
- The separate error-code swap, integer-enum and value-dependent omission probes used the same merged source in clean scratch copies. After each single edit, `dotnet build "$project" --configuration Release -m:1` succeeded and `dotnet exec "$assembly" -method Hexalith.Memories.Contracts.Tests.V1.WireContractRegisterTests.LiveV1WireContractMatchesRegisterAndPredecessor -noLogo` passed (1 case), confirming holes in the live guard. Here `project` is the project in Implementation Notes and `assembly` is its Release `net11.0` output. The scratch edits were not applied to the repository.
- Readiness and file scope passed for the exact `in-review` plan and 16-path cumulative manifest from the recorded baseline to the implementation commit. The maintained v7 ticket joins the plan. No frozen v6 tracker row was changed.

### Reason-binding rework verification

- The six new 1.1 bindings occupy separate sets for case export, tenant workflow status and graph-scoped backend failure. A structural JSON comparison against HEAD confirmed all 187 prior field definitions and all 15 prior closed sets were unchanged. The public code catalogue still has 109 tokens. The register now has 18 sets and 196 total entries across closed sets.
- The verification workspace starts at `9626e2b4cf2f221fb11dd4310e50521249144784` with the six reworked product/test paths overlaid. The register SHA-256 is `682e011b10442c4f9d718dc727756479032f80a8703737338d012dfa7c322fa8`. The 15 cumulative non-plan paths produce normalized overlay SHA-256 `4d01f5accd89df27af7e3e8490d6da03fb308044f8f6b8a688d3cf8e5f35e774` by the method in Final Review Verification.
- Ran the direct and shared Release commands from Implementation Notes with `pull_request.base.sha` set to the actual HEAD before the overlay for the shared command. Both clean and restored runs passed 666 cases with zero skips. The isolated `score` to `scoreDriftProbe` edit compiled with zero warnings and errors. Both commands returned 2 and each TRX showed 665 passes and one failure, the live guard, with the old name missing and the new one unregistered. Hosted CI was not dispatched.
- Repeated the three pass-2 scratch probes using the focused command in Merged-source review verification. The live guard now fails on the swapped tenant-workflow codes and reports each expected and observed identity, fails on enabling integers and names the observed numeric read/write values, and fails on the value-dependent predicate and names the affected `EvidencePacketAxisEvidence.score` field. Source fixtures also cover scope-message rephrasing, actual returned search responses, coordinated register redefinitions, parentless branch-base comparison and backward reads of direct and nested additions. No scratch changes were copied back.
- Aspire pre-change check used `aspire start --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj --isolated --non-interactive --format Json` in a disposable copy. The first attempt lacked the EventStore checkout. With the root-pinned Builds and EventStore contents overlaid, start and describe succeeded (EventStore and vectors healthy; other resources starting, OpenBao not yet healthy). Stopped the fixture and removed its two isolated scratch volumes. This smoke check is not full-topology qualification.

### Final reason-binding review verification

- Final source is the same merged base plus the reviewed eight-path rework overlay. The 17 cumulative non-plan paths produce SHA-256 `db83c96a3af6518c033fe36d5317e43ad6f389836df56d4cd389af753bfd3dc7` by the normalized overlay method above. The register digest and historical reservations are unchanged from the rework.
- Both local Release invocations again passed before and after the scratch probes, at 672/672 with zero skipped. After compiling the score rename without warnings or errors, both invocations returned 2. Each TRX recorded 671 passes and one failure, the live guard, with `score` missing and `scoreDriftProbe` unregistered. The focused native invocation in Merged-source review verification rejected the tenant code swap, integer converter, value-dependent omission, caller flag inversion and reassigned helper code in separate scratch edits. Verified both focused classes using `dotnet exec "$assembly" -class <FullClassName> -noLogo` with the Release output in Merged-source review verification. `WireContractRegisterTests` passed 41 cases and `WireContractPublicErrorCodesTests` passed 13. No hosted Actions run is claimed.
- The final tests include the unchanged additive field and enum positives and negative read controls for a direct callback, nested callback, constructor failing on an omitted prior field, and a converter rejecting or remapping a declared token. The reader probes are representative, not a proof over all combinations of old inputs. No production serializer, endpoint, deployment, runtime-remediation, or cross-tenant surface changed.

- `python3 tools/check-story-review-readiness.py --story-key 34-33-reserve-v1-wire-names-in-one-build-guard --changed-files0-file "$TMPDIR/changed-files0"` selected this exact plan for actual `in-review` and prospective `done`, and both returned `Story review readiness validation passed.` The actual review run matched all 18 paths and the prospective run checked final phase and evidence rows. `python3 tools/check-story-file-scope.py` with the same arguments returned `Story file scope validation passed.`

## Plan Change Log

- 2026-12-05, `built` → `in-review`. Resumed the merged build for independent review. The Merged-source review verification and pass 2 triage record the gate result and open findings. No product rollback was performed.

- 2026-12-05, `in-review` → `in-progress`. Maintainer approved protecting stable public reason-to-code bindings. Rework the confirmed pass-2 guard gaps without rewriting the merged implementation, the reviewed reservations, or historical evidence. Keep existing catalogue/shape checks, verified drift evidence, and separate hosted qualification.

- 2026-12-05, `in-progress` → `in-review`. The updated guard passed both Release lanes on clean source, rejected the deliberate drift probes, and matched 16/16 in the prospective review readiness and file-scope gates. Evidence is under Reason-binding rework verification.

- 2026-12-05, `in-review` → `built`. All review findings are resolved. Final reason-binding review verification records the two local Release lanes, rerun probes and readiness results. No v6 tracker transition or hosted qualification is asserted.

## Review Triage Log

Quick lens, pass 1 on 2026-12-04. Verdicts: 3 high, 6 medium, 1 low, 0 false, 0 maybe-false. All changes stay within the register and test lane. All listed corrections are applied and independently re-verified below.

| Finding | Verdict | Route | Verified evidence and disposition |
|---|---|---|---|
| Anonymous public 409 missing | high | patch | `TenantLifecycleEndpoints.CreateEmbeddingConfigConflictResponse` writes `error: EMBEDDING_CONFIG_BREAKING_CHANGE`, and `TenantConfigurationIntegrationTests` asserts the token. Include the named public producer in discovery. |
| Reassigned local code missed | high | patch | Local discovery read only the declaration initializer even though the endpoint can reassign before emitting. Include resolvable local writes and reject unresolved writes. |
| Source-refresh code meanings interchangeable | medium | patch | `IngestionEndpoints` selects two tokens by the source-refresh failure reason while both register identities were the tokens alone. Record each independently observed reason binding. |
| Nonfinite wire shape not observed | medium | patch | The finite sample and null probe do not expose `AllowNamedFloatingPointLiterals`. Record the effective alternate string shape. |
| Comparison-only drift controls | medium | patch | Several controls edited snapshots and passed them to `Compare` without forcing the serializer change. Add observation-driven checks for real variant contracts and serializer settings. |
| Local committed drift self-comparison | high | patch | `git rev-parse HEAD refs/remotes/origin/main` and `git merge-base HEAD refs/remotes/origin/main` all returned the same revision in this checkout. Add a first-parent baseline when these references collapse. |
| Compatible computed property rejected | medium | patch | A `Get`/no-`Set` property was rejected before output inspection even when the real serializer emits it unconditionally. Observe ordinary getter-only fields and keep unsupported conditions explicit. |
| Same-version additive registration rejected | medium | patch | `RequireNewVersion` used `parsed <= prior`, requiring a unique increment for each change. Allow an explicitly versioned addition to the current non-initial version without relaxing historical reservations. |
| Verification identity and hosted path coverage | medium | patch | The first run named only the register digest. Record whole product-overlay content identity and run the local shared shard with the real hosted event-base code path configured. Hosted dispatch is separate and not claimed. |
| Discovery and execution units misnamed | low | patch | The exact command counts `Test method:` records, not expanded theory execution. Ledger names method discovery records and preserves separate MTP execution cases. |

### Quick lens, pass 2 — 2026-12-05

| Finding | Verdict | Route | Verified evidence and disposition |
|---|---|---|---|
| Public error meanings can swap while the catalogue stays the same | high | intent_gap | Swapped the two status-not-found codes in `TenantLifecycleEndpoints` in scratch. The live guard still passed: `PublicV1ErrorCodes.AddResponseCodes` binds source-refresh reasons but otherwise reserves the token as its own identity. Maintainer decision is needed on which operation/reason bindings are governed and how to add them without rewriting existing reservations. |
| Closed enums may start accepting and emitting integers undetected | high | patch pending loopback | Enabled integer tokens in `CamelCaseStringEnumConverter` in scratch. The live guard still passed because `ObserveEnum` serializes only declared members. Add a negative control for undefined integral values in both directions. |
| A value-dependent predicate can alter omission outside the observed samples | high | patch pending loopback | Added a `ShouldSerialize` predicate on axis `score` preserving null and ordinary-value behavior but omitting 42. The live guard still passed. Fail closed on settable predicates whose presence rule is not accounted for. |
| A local first parent can be skipped when the branch base predates the register | medium | patch pending loopback | `WireContractPredecessor.Read` then compares only HEAD (already redefined) and the pre-register merge base (no reservation). Include the actual first parent in addition to the selected base and cover the two-commit scenario. Hosted event-base selection does not use this path. |
| A field with no required metadata may still be required by the reader | high | bad_plan pending loopback | `ObserveObject` only serializes representative instances and derives `RequiredOnRead` from metadata, while the compatibility check trusts that bit. A deserialization callback can reject absence without changing it. The optional-field fixture covers a reader without custom validation. Establish backward-read evidence for additions or an explicit fail-closed rule for custom validation. |

### Quick lens, pass 3 — 2026-12-05

Four high findings, all verified and patched. This is the final in-scope review chunk.

| Finding | Verdict | Route | Verified evidence and disposition |
|---|---|---|---|
| A graph-scoped endpoint could invert the search reason before passing it to the response helper | high | patch | The live guard passed when one caller forwarded `!innerSearchStarted` in scratch. The updated guard verifies the actual forwarded flag and its callback assignment. The same probe now fails with the argument identified. |
| A helper could overwrite a public wire-code parameter after receiving it | high | patch | The live guard passed when `ErrorResults.BackendUnavailable` assigned `UNREGISTERED_PROBE` to `code`. The updated guard checks parameter writes in the catalogue and returned-code traversal. The same probe now fails at the assignment. |
| A constructor could reject a historical payload when a prior optional property was absent | high | patch | An actual constructor fixture accepts the populated projected input but rejects an older payload with an omitted property. The guard now probes representative historical omissions or nulls individually, including in nested fields. Both original compatible and failing fixtures execute. |
| Enum serialization could preserve a declared token while its reader rejected or remapped it | high | patch | The negative converter fixture preserves the original serialized token and separately rejects or remaps it on read. The guard now verifies declared-token round trips as well as closing the numeric domain. |

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
|---|---|---|
| September 12 proposed story reservations | `anti-template` | Problem inventory only |
| Approved 34.33 definition and sequenced successor stories | `historical-reference-only` | Outcome, prerequisite and explicit scope boundaries |
| Existing V1 serialization and error-catalogue tests | `current-narrow-pattern` | Serializer and inventory starting points, not comprehensive proof |

### Slice Proof

One compatibility decision before merge, demonstrated by baseline acceptance, independent drift rejection and additive acceptance. No runtime, tenant-isolation or G6 qualification result is inferred. Remediation runtime checklist is not applicable because dispatch, persistence, cleanup, dedup and rollback do not change.

### Epic AC Verification

Verified 2026-12-04 against `c0874e2c85785815a223fb1a64a6f7693ffb828f`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
|---|---|---|---|---|
| “Execution consumes the completed Story 34.33 register/guard outcome” | Dependency | `rg -n -F 'Execution consumes the completed Story 34.33' _bmad-output/initiative-memories/archive-v6/epics.md` | Story 34.1 states the prerequisite. | confirmed |
| “IngestionInput declares an optional IdempotencyToken property” and “UrlIngestionRequest has no IdempotencyToken declaration” | Transport | `rg -n IdempotencyToken src/Hexalith.Memories.Contracts/V1/{IngestionInput,UrlIngestionRequest}.cs` | Only generic input declares the nullable string. | confirmed |
| “IngestionEndpoints currently schedules an ingestion workflow” | Source behavior | `rg -n -F -e '.ScheduleAsync(candidateInstanceId' -e 'workflowScheduler.ScheduleAsync(workflowConfigurationCapture.NewUnitId()' src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs` | File and URL handlers both call the scheduler. | confirmed |
| “The name register is a single tracked file inside Hexalith.Memories.Contracts” | Adopted rule | `rg -n -F 'The name register is a single tracked file' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | AD-12 names the owning project and same-change reservation rule. The older numeric locator has moved. | confirmed |
| “no wire-name register file and no build-failing guard” | Baseline absence | `git ls-files src/Hexalith.Memories.Contracts tests/Hexalith.Memories.Contracts.Tests` and `rg -ni 'wire.?name' src/Hexalith.Memories.Contracts tests/Hexalith.Memories.Contracts.Tests` | Separate serialization assertions and no register/guard at baseline. | confirmed |
| “Contracts.V1 EvidencePacket is a current wire type” | Representation | `rg -n -e 'record EvidencePacket' -e 'WhenWritingNull' -e 'UnavailableAxes' src/Hexalith.Memories.Contracts/V1/EvidencePacket.cs` | Live packet type, legacy axis buckets and omission attributes. No AD-22 producer or canonical-null claim. | confirmed |
| “error-code catalogue” is an AD-12 reservation | Vocabulary | `rg -n 'error-code catalogue' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` and `rg -n -e 'record ErrorResponse' -e 'synthetic CLI transport codes' src/Hexalith.Memories.Contracts/V1/ErrorResponse.cs src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs` | AD-12 reserves the set; wire envelope is a string and CLI adds synthetic codes. | confirmed |
| Existing contract validation provides a build entry point | Test lane | `rg -n -F 'unit-test-projects: tests/Hexalith.Memories.Contracts.Tests/' .github/workflows/ci.yml` | Required shared CI runs Contracts.Tests; the local Release build and discovery passed. | confirmed |
| “The successor sprint tracker remains on hold” | Tracking | `rg -n -F -e 'successor sprint tracker remains on hold' -e 'tracker retains its existing freeze' _bmad-output/initiative-memories/{prd-memories/prd-memories.md,sprint-change-proposal-2026-11-20.md}` | Tracker freeze remains separate from this implementation. | confirmed |

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-reserve-v1-wire-names-in-one-build-guard-plan.md` — plan, ledger and evidence.
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` — owning register.
- `tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj` — test-only source analysis wiring if needed.
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContract*.cs` — guard, discovery and fixtures.
- `tests/Hexalith.Memories.Contracts.Tests/V1/PublicV1ErrorCodes.cs` — independent producer inventory.

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-reserve-v1-wire-names-in-one-build-guard-plan.md`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj`
- `tests/Hexalith.Memories.Contracts.Tests/V1/PublicV1ErrorCodes.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractField.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractFixture.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractFixtureState.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractPredecessor.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractPublicErrorCodesTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractReadDriftEnumConverter.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractReadValidationFixture.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractReassignedState.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegister.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterGuard.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSerializationFixture.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractValue.cs`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-04 | create-story | Established the initial v7 implementation plan and discovery baseline. | Contracts.Tests Release, 322 → 322 native xUnit method discovery records, phase +0, cumulative +0. Exact discovery command under Verification. | matched 1/1 against `c0874e2c85785815a223fb1a64a6f7693ffb828f` using `git status --porcelain=v1 -uall` and baseline diff; pre-existing BMAD and instruction changes belong to the separate Method migration and are out of scope. |
| 2026-12-04 | dev-story | Implemented and exercised the live guard, incompatible-edit fixtures and additive controls. Both clean Release test invocations passed; both score-name mutation invocations failed for the guard after successful compilation. | Contracts.Tests Release, 322 → 333 native xUnit method discovery records, phase +11, cumulative +11. Exact discovery command under Verification. The MTP execution result is a separate 618 → 639 execution-case measurement. | matched 13/13 against `c0874e2c85785815a223fb1a64a6f7693ffb828f` using `git diff --no-renames --name-status <baseline> -- <story paths>` and `git ls-files --others --exclude-standard -- <story paths>`. No outside paths credited. |
| 2026-12-04 | code-review | Reviewed all in-scope changes, patched the verified guard and evidence gaps, reran both Release clean/drift/reclean lanes and rechecked claim applicability. | Contracts.Tests Release, 333 → 341 native xUnit method discovery records, phase +8, cumulative +19 from 322. Exact discovery command under Verification. Separate MTP execution result: 639 → 659 cases, phase +20, cumulative +41 from 618. | matched 16/16 against `c0874e2c85785815a223fb1a64a6f7693ffb828f` using `git diff --no-renames --name-status <baseline> -- <story paths>` and `git ls-files --others --exclude-standard -- <story paths>`. All three review-added paths are listed. |
| 2026-12-05 | code-review | Reviewed all 16 merged story paths and independently reran the local Release clean/drift/reclean lanes. Confirmed additional guard misses and kept the plan in review for the maintainer's error-binding scope decision. No code patched. | Contracts.Tests Release, 341 → 341 native xUnit method discovery records, phase +0, cumulative +19 from 322. Exact discovery command under Verification. The separate clean MTP count remains 659 execution cases. | matched 16/16 against `c0874e2c85785815a223fb1a64a6f7693ffb828f` with `git diff --no-renames --name-only -z` to the implementation commit; checks and later-change scope under Merged-source review verification. |
| 2026-12-05 | dev-story | Applied maintainer-approved binding protection and hardened enum closure, property omission, prior-payload deserialization and local history checks. | Contracts.Tests Release, 341 → 348 native xUnit method discovery records, phase +7, cumulative +26 from 322. Exact discovery command under Verification. Separate MTP measure: 659 → 666 execution cases, phase +7, cumulative +48 from 618. | matched 16/16 against `c0874e2c85785815a223fb1a64a6f7693ffb828f` via `git diff --no-renames --name-status` limited to the story-owned paths and same-scope untracked discovery. All six current rework paths were already recorded. |
| 2026-12-05 | code-review | Reviewed all cumulative paths, repaired four findings, reran both local Release lanes and focused drift checks, and reconciled story gates. | Contracts.Tests Release, 348 → 352 native xUnit method discovery records, phase +4, cumulative +30 from 322. Exact discovery command under Verification. Separate MTP measure: 666 → 672 execution cases, phase +6, cumulative +54 from 618. | matched 18/18 against `c0874e2c85785815a223fb1a64a6f7693ffb828f` via `git diff --no-renames --name-status` limited to story-owned paths plus same-scope untracked discovery. Both new fixture paths are listed. |
