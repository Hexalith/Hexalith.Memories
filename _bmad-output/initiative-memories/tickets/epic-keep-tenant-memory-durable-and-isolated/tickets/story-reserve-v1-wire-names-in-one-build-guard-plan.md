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
review_loop_iteration: 0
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

## Plan Change Log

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
