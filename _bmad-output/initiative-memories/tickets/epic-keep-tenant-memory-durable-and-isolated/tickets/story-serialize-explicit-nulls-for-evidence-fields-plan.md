---
title: 'Serialize explicit nulls for evidence fields'
type: bugfix
ticket: 34
created: '2026-12-16'
status: done
baseline_revision: '2b6c4b61c679c8e07e4ea2ac451c307760c9307f'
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
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** FR19, G5, AD-12, AD-22.

V1 REST serialization emits a JSON `null` whenever a property of a present Evidence Packet object is nullable and has no value. A contract regression that omits an evidence field fails on the original JSON before normalization can hide the omission.

## Boundaries & Constraints

**Always:** Preserve wire names, types, order, non-null values, and the ability to read older packets with missing fields. Preserve empty collections for existing empty values.

**Never:** Change the envelope or attachment behavior for search responses, axis vocabulary, mapper or authorization logic, or the compatibility CLI/MCP implementations. Story 33.8 owns production REST packet attachment and cross-surface golden bytes. This story grants no G5 qualification.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| FR19 / AD-12 | Absent evidence | Packet with nullable values absent | Raw packet JSON through production HTTP options matches a fixed explicit-null fixture | Field omitted or changed causes a test failure |
| FR19 / AD-12 | Historical input | A V1 packet from before explicit nulls | It deserializes and absent fields reserialize as `null` | Historical names, shape, and read compatibility stay guarded |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs` owns the shared source-generated resolver. Legacy MCP success uses `Options`, legacy MCP errors use a separate generated context, and CLI has its own null-omission defaults. The seven `EvidencePacket*.cs` files carry the historical attributes consumed by those contexts.
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` registers the production HTTP resolver. `Endpoints/SearchEndpoints.cs` returns `SearchResult` or `HybridSearchResult` without attaching a packet.
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContract{RegisterGuard,Snapshot,RegisterTests}.cs` compare live and historical presence and probe old reads. Use the REST options for the live wire snapshot. `tests/Hexalith.Memories.TestHelpers/EvidencePackets/EvidencePacketCanonicalFixtures.cs` supplies deterministic fixture objects.

## Tasks & Acceptance

- [x] In `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs`, expose V1 REST serializer options using the existing source-generated resolver and an Evidence Packet-only presence modifier. Preserve the shared `Options` behavior and existing DTO annotations for legacy consumers. The modifier preserves non-null output and leaves other types under their existing rules. Wire the REST resolver into `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`, retaining the EventStore resolver.
- [x] Update the 40 matching entries in `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`. In `tests/Hexalith.Memories.Contracts.Tests/V1/WireContract{RegisterGuard,Snapshot,RegisterTests}.cs`, use the REST writer for live checks and test the one-way historical `omitNull` to `always` migration for nullable read-optional packet fields. Reject `omitNull` under the new packet policy even if a predecessor also omits it. Keep prior compatibility and all other dimensions guarded.
- [x] In `tests/Hexalith.Memories.Contracts.Tests/V1/EvidencePacketCanonicalParityTests.cs`, `tests/Hexalith.Memories.Server.Tests/Search/EvidencePacketServerMappingTests.cs` and `tests/Hexalith.Memories.TestHelpers/EvidencePackets/EvidencePacketCanonicalFixtures.cs`, compare raw JSON with a fixed shared fixture across the Contracts and composed REST writers. Extend the HTTP fixture with packets exercising the eight additional null cases, including a null case on a present expansion handle. Prove historical omitted-field reads and show one REST omission fails through both the raw fixture and register guard. Document new public methods.
- [x] In `docs/dev/evidence-packet.md`, document explicit-null absence semantics and backwards reads. Add a dated baseline count correction beside Story 34.34 in `_bmad-output/initiative-memories/archive-v6/epics.md`.

A scoped REST omission in any migrated packet field fails the relevant contract check. Existing MCP tests continue to enforce the compatibility wire output.

## Implementation Notes

### Initial implementation

- Development Release discovery used both commands under Verification before and after the edit. The Contracts project reported 370 then 373 methods. The Server project reported 2883 then 2884 methods.
- Native Release execution used a local Git copy under `run-with-temp` at the pinned baseline with the working changes overlaid. Building with `--artifacts-path "$PWD/artifacts"` inside the copy lets repository-aware tests resolve the solution and Git predecessor from the assemblies. `DiffEngine_Disabled=true dotnet exec "$contracts_assembly" -noLogo` passed 771/771 cases. `DiffEngine_Disabled=true dotnet exec "$server_assembly" -class Hexalith.Memories.Server.Tests.Search.EvidencePacketServerMappingTests -noLogo` passed 11/11 cases. Both runs had zero skips.
- Restoring `WhenWritingNull` on `EvidencePacketFreshness.AgeSeconds` in the copy compiled cleanly. The native runner selected `V1Writer_ShouldEmitExplicitNullsInRawPacketJson` and `LiveV1WireContractMatchesRegisterAndPredecessor` with `-method`. Both failed, and the guard reported `EvidencePacketFreshness.ageSeconds: expected presence 'always', observed 'omitNull'.`
- Setting the production HTTP registration's `DefaultIgnoreCondition` to `WhenWritingNull` in a separate probe compiled cleanly. The native runner selected `HttpSearchWriter_ShouldEmitExplicitNullsInRawEmbeddedPacketJson` with `-method`. Its single and hybrid cases both failed. The 771 and 11 passing cases above ran after both probes were removed.

### REST rework, 2026-12-16

- The production HTTP registration now uses `MemoriesJsonContext.RestOptions`. Its source-generated modifier clears nullable field omission only for Evidence Packet objects. The shared writer and DTO annotations retain their prior output. The HTTP tests run `Results.Ok` with the production option registration and packet-bearing single and hybrid envelopes.
- The four fixed JSON fixtures cover all 40 migrated nullable members across 13 records, including a tenant-wide expansion handle. A literal historical payload verifies omitted-field reads and pins the compatibility writer output.
- Release method discovery used both commands under Verification. The original baseline has 370 Contracts and 2,883 Server methods. The rework has 373 and 2,884 methods. In a disposable clone at the pinned baseline with its Builds pin and the candidate overlay, the native runner passed all 771 Contracts cases, all 11 focused Server cases, and all 133 MCP cases. Each run had zero skips.
- In a separate disposable clone, bypassing the REST presence modifier for `EvidencePacketFreshness.ageSeconds` built successfully. Both selected Contracts tests failed, and the live guard reported `EvidencePacketFreshness.ageSeconds: expected presence 'always', observed 'omitNull'.` Both selected HTTP cases also failed. Restoring the modifier produced a byte-identical candidate patch and all four selected cases passed.

## Plan Change Log

- 2026-12-16, `draft` to `ready-for-dev`. The maintainer approved the plan after the Release discovery baseline in the Change Log.

- 2026-12-16, `ready-for-dev` to `in-progress`. The maintainer approved implementation using the pinned baseline.

- 2026-12-16, `in-progress` to `in-review`. The prospective Local Review Readiness Audit passed.

- 2026-12-16, `in-review` to `in-progress` on rework. The shared writer changed the compatibility MCP wire contract. Re-derive production serialization through a dedicated REST options seam. Keep the registered wire names and order, backward reader fixtures, both HTTP envelope probes, and original ledger baseline.

- 2026-12-16, `in-progress` to `in-review`. The rework readiness audit passed on the REST-specific overlay.

- 2026-12-16, `in-review` to `built`. Both review passes and the final readiness audit completed. Pinned Release verification and the deliberate omission results are recorded below.

- 2026-12-17. `built` to `done`. V1 REST emits explicit nulls for all 40 fields across 13 records. The [final review](#final-review-readiness-audit) verified historical reads, omission detection and MCP compatibility. C1 matched 12/12 paths with `git diff --name-status --no-renames -z 2b6c4b61 b73c3fe4 --` after the nine documented gitlink changes in `4cd40fe0`. C2 reconciled both development rows and final review. Release discovery at `b73c3fe4` confirmed 373 Contracts and 2,884 Server methods. The raw packet and register suites passed 58 cases and the HTTP mapping suite passed 11. C3 and C4 passed when `tickets.py find 34.34` resolved this built plan alone for the prospective transition. C6 found no checkpoint tables. Applied `tickets.py mark 34.34 done`. G5 qualification remains separate.

## Review Triage Log

Pass 1 (`quick`), 2026-12-16. One high, two medium, three low.

| Finding | Verdict | Route | Evidence and disposition |
|---|---|---|---|
| Shared DTO omission removal changes frozen MCP output | high | bad_plan | In a pinned Release copy of the reviewed overlay `SearchMemoryToolTests.MissingQueryKeepsOnlySafeRequestScope` failed twice in three cases. Both regressions were unexpected `caseId: null` in error JSON. Keep the compatibility DTO annotations and use REST-only serializer metadata. |
| Eight null branches absent from raw HTTP coverage | medium | bad_plan | The fixture populates parent and source fields without a variant where they are null and leaves expansion handles empty. Cover all 40 migrated fields in the composed writer. |
| Coordinated producer/register rollback during the migration can match the pre-story predecessor | medium | bad_plan | The predecessor and live snapshot can agree on `omitNull` if both are changed. Independently require `always` for nullable packet fields in the REST register. |
| Full working-tree review diff contained ten unrelated checkout movements | low | patch | Index and HEAD both match the original gitlinks. Supply an in-scope review diff and retain the named exclusions in the ledger. |
| Inherited seven-type count was marked confirmed | low | patch | Seven files contain attribute omissions in 13 records. Correct the finding and record a dated correction at the historical source claim. |
| New public test methods lack XML documentation | low | patch | Add summaries and any parameter documentation when re-deriving the tests. |

Pass 2 (`quick`), 2026-12-16. One medium and two low. All findings corrected.

| Finding | Verdict | Route | Evidence and disposition |
|---|---|---|---|
| Recovered diff initially lacked two production paths | low | patch | The external `/pushall` run stashed the REST options and Server registration between verified build and diff creation. Both files were recovered verbatim from `2f6ab9ba188bad5bf99b340d040e36360ae14d99`. The reviewer re-read the full 12-path diff. |
| Historical fixtures omitted some reader-default checks | medium | patch | The initial historical packet had populated `metadata` members. Fixed historical bytes for each of the four variants now assert reserialization to the exact expected REST packet, including missing metadata, freshness, benchmark, MCP schema and per-query results. |
| Async test name lacked its suffix | low | patch | Renamed the public test to `HttpSearchWriter_ShouldEmitExplicitNullsInRawEmbeddedPacketJsonAsync`. Both search envelope cases still execute. |

## Design Notes

Use REST-specific source-generated type metadata for null presence. Keep the original attribute behavior for the compatibility writers that rely on it. Match a fixed JSON literal before any round-trip. Current endpoint attachment is tracked by Story 33.8.

### Historical Context Classification

| Prior work | Classification | Permitted use |
|---|---|---|
| September 2026 reservations | `anti-template` | Problem inventory only |
| Earlier 34.34 / Story 2.7 | `historical-reference-only` | Goal, McpCli correction, and fixture provenance |
| Story 34.33 | `current-narrow-pattern` | Live contract register and predecessor tests |

### Slice Proof

One explicit-null packet rule, exercised by contract and HTTP serializer checks. Scan all fields through the same register guard.

### Epic AC Verification

Verified 2026-12-16 against `2b6c4b61c679c8e07e4ea2ac451c307760c9307f`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
|---|---|---|---|---|
| EvidencePacketFreshness currently opts nullable fields out of JSON | Behavior/location | `rg -n 'WhenWritingNull' src/Hexalith.Memories.Contracts/V1/EvidencePacketFreshness.cs` | Four fields | confirmed |
| Seven evidence contract types omit nulls | Count/location | `git grep -l WhenWritingNull 2b6c4b61c679c8e07e4ea2ac451c307760c9307f -- 'src/Hexalith.Memories.Contracts/V1/EvidencePacket*.cs'` and baseline wire register | Seven files contain 40 nullable omissions on 13 records. The dated epic note corrects the distinction. | corrected |
| The Memories CLI is an obsolete compatibility asset | Decision | `rg -n -F 'Stories 7.1, 10.1, and 25.5–25.6 name obsolete Memories CLI/MCP compatibility assets' _bmad-output/initiative-memories/archive-v6/epics.md` | Approved September course correction remains recorded | confirmed |

Remediation runtime checklist is out of scope. The change touches packet serialization and its verification.

## Verification

- For each `unit` in `Contracts` and `Server`, run `run-with-temp bash -o pipefail -c 'unit=$1; project=Hexalith.Memories.$unit.Tests; dotnet build "tests/$project/$project.csproj" --configuration Release --artifacts-path "$TMPDIR/artifacts" -m:1 && dotnet exec "$TMPDIR/artifacts/bin/$project/release/$project.dll" -list full -noLogo | rg -c "^    Test method:"' bash "$unit"`. Record comparable method totals for both projects.
- Run all Contracts tests and `EvidencePacketServerMappingTests` using the Release assemblies and native runner. In a disposable copy, selectively omit one migrated field in the REST options, verify successful compilation and failure in the raw-JSON and register checks, then restore and verify clean source. Run the existing full `Hexalith.Memories.Mcp.Tests` Release assembly to confirm compatibility.

### Local Review Readiness Audit

2026-12-16. Artifact `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-serialize-explicit-nulls-for-evidence-fields-plan.md` joins ticket 34.34. Evaluated prospective `in-review` from actual `in-progress`.

- C1 passed. `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z` at `2b6c4b61c679c8e07e4ea2ac451c307760c9307f` matched all 16 paths in both directions. The ten named external checkouts had equal gitlinks in HEAD and the index. No renames.
- C2 passed. `create-story` precedes `dev-story`. The assembly discovery commands found 370 to 373 Contracts methods and 2883 to 2884 Server methods. The respective story deltas are +3 and +1. The clean native Release runs passed 771 Contracts cases and 11 focused Server cases. Both deliberate omission probes each failed two selected cases after successful compilation, then the clean source passed again.
- C3 passed. The planned `in-progress` to `in-review` transition follows the plan vocabulary and successful matrix coverage. `HttpSearchWriter_ShouldEmitExplicitNullsInRawEmbeddedPacketJson` and `V1Reader_ShouldAcceptHistoricalPacketsWithOmittedFields` ran and passed.
- C4 passed. `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.34` returned entry `34`, its exact in-progress plan, and empty `tracker_status`. The joined v7 plan owns the transition.
- C6 passed. The plan has no checkpoint tables carrying a review state or review status.

### Rework Readiness Audit

2026-12-16. Evaluated prospective `in-review` from actual `in-progress` for the same plan and joined ticket 34.34.

- C1 passed. The baseline and both commands above matched the reworked File List 12/12. Nine named submodule checkout differences were present. Index and HEAD Gitlinks matched the original baseline. No rename endpoints were omitted.
- C2 passed. `create-story` and both `dev-story` rows are ordered and reconcile Contracts 370 + 3 = 373 and Server 2883 + 1 = 2884 methods. Independent pinned Release execution passed 771 Contracts, 11 focused Server, and 133 MCP cases. One field omission failed two Contracts and two Server cases in the scratch copy. Clean Contracts and Server runs then passed again.
- C3 passed. The approved rework remained `in-progress` during implementation and both matrix tests ran successfully on the recovered overlay.
- C4 passed. `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.34` returned entry `34`, this exact plan at `in-progress`, and an empty `tracker_status`.
- C6 passed. The plan has no checkpoint tables carrying a review state or review status.

### Final Review Readiness Audit

2026-12-16. Evaluated prospective `done` against actual `in-review` for this plan and ticket 34.34. Both quick review passes completed and their findings are resolved.

- C1 passed. `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z` at `2b6c4b61c679c8e07e4ea2ac451c307760c9307f` matched all 12 story paths after the final patches. The nine named reference paths recorded by external commit `4cd40fe09962ed109be610c6b2b127d67e30d33a` are outside the story scope. No renames.
- C2 passed. `create-story`, both development rows and the final `code-review` reconcile against live Release discovery. Contracts remained 373 methods and Server remained 2884 methods. Cumulative deltas are +3 and +1 respectively. On the final overlay, 771 Contracts, 11 focused Server, and 133 MCP Release cases passed without skips. A scratch `ageSeconds` omission failed two Contracts and two Server cases with successful builds, and the restored source passed the Contracts and Server runs again.
- C3 passed. The review and all matrix evidence are complete. The raw fixture and both production HTTP envelope cases passed. The four historical input cases produced the expected explicit-null REST bytes.
- C4 passed. `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.34` joins this plan with one live entry, ID `34`, and no legacy tracker status. The plan owns the transition.
- C6 passed. The plan has no checkpoint tables carrying a review state or review status.

Review re-ran the inherited claims at `2b6c4b61c679c8e07e4ea2ac451c307760c9307f` and checked the final register structurally. The seven source files retain compatibility annotations. Exactly 40 REST presence reservations in 13 records move to `always`, with identical closed sets and all other field metadata. The dated epic correction records the file-versus-record count. Runtime remediation does not apply to the serializer change.

## File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-serialize-explicit-nulls-for-evidence-fields-plan.md` — Record REST rework and verification evidence.
- `_bmad-output/initiative-memories/archive-v6/epics.md` — Record the dated baseline count correction for Story 34.34.
- `docs/dev/evidence-packet.md` — Describe V1 REST explicit-null absence semantics and backwards reads.
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs` — Provide REST-specific Evidence Packet metadata alongside the shared options.
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` — Register the 40 explicit-null fields.
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` — Use the REST resolver for HTTP JSON and retain the EventStore resolver.
- `tests/Hexalith.Memories.Contracts.Tests/V1/EvidencePacketCanonicalParityTests.cs` — Compare raw REST JSON and verify historical reads and shared writer output.
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterGuard.cs` — Enforce current packet presence and permit the one-way historical migration.
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractRegisterTests.cs` — Exercise the migration limits, including a coordinated omission.
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs` — Observe the REST writer and probe historical omissions for migrated fields.
- `tests/Hexalith.Memories.Server.Tests/Search/EvidencePacketServerMappingTests.cs` — Check raw packet bytes from the HTTP writer for both search envelopes.
- `tests/Hexalith.Memories.TestHelpers/EvidencePackets/EvidencePacketCanonicalFixtures.cs` — Supply fixed explicit-null and omitted-field JSON and four matching packet inputs.

### File List Exclusions

- `references/Hexalith.AI.Tools` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.Builds` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.CiCd` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.Commons` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.EventStore` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.FrontComposer` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.McpCli` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.Platform` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.PolymorphicSerializations` — owner: workspace maintainer; unrelated workspace submodule change.
- `references/Hexalith.Tenants` — owner: workspace maintainer; unrelated workspace submodule change.

The external workspace commit `4cd40fe09962ed109be610c6b2b127d67e30d33a` recorded nine of the named reference changes after the rework readiness audit. The original ledger baseline and story paths are unchanged.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-16 | create-story | Established the joined plan and captured live Release discovery. | Contracts: 370→370 test methods, phase +0 and cumulative +0. Server: 2883→2883 test methods, phase +0 and cumulative +0. Both commands in Verification. | matched 1/1 against `2b6c4b61c679c8e07e4ea2ac451c307760c9307f` using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-16 | dev-story | Implemented explicit-null writes and verified the historical reader, raw HTTP JSON, and both omission probes. | Contracts 370→373 test methods, phase +3 and cumulative +3. Server 2883→2884 test methods, phase +1 and cumulative +1. Both commands in Verification. | matched 16/16 against `2b6c4b61c679c8e07e4ea2ac451c307760c9307f` using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. Excluded the ten local reference checkout changes named in File List Exclusions. |
| 2026-12-16 | dev-story | Reworked the REST writer after compatibility review. Verified raw JSON for all migrated fields, historical reads, omission detection, and the full MCP lane. | Contracts 373→373 test methods, phase +0 and cumulative +3. Server 2884→2884 test methods, phase +0 and cumulative +1. Both commands in Verification. | matched 12/12 against `2b6c4b61c679c8e07e4ea2ac451c307760c9307f` using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. Nine of the named reference exclusions currently differ in the worktree and all ten gitlinks match the baseline in the index. |
| 2026-12-16 | code-review | Completed both review passes, preserved MCP compatibility, and covered historical omission for all four fixture variants. | Contracts 373→373 test methods, phase +0 and cumulative +3. Server 2884→2884 test methods, phase +0 and cumulative +1. Both commands in Verification. | matched 12/12 against `2b6c4b61c679c8e07e4ea2ac451c307760c9307f` using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. Exclusions above account for concurrent reference changes. |
