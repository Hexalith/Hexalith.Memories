---
type: "bugfix"
ticket: 6
title: "Graph Content-Level Tenant Isolation Evidence"
status: "done"
baseline_revision: "301041626f32d4fb9b6a1154e5e09d65a70a2fcc"
v6_key: "24-6-graph-content-level-tenant-isolation-evidence"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-eighth-pass-action-item-closure.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-fifth-pass-action-item-closure.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md"]
---

# Graph Content-Level Tenant Isolation Evidence

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 24.6's FalkorDB collision proof still holds, but the eighth-pass review left 29 action items and four fail-closed blockers: lost `NFR8`/`D29` epic-context anchors, integration-fast evidence from binaries older than the assertions, a 30/34 raw File List, and an unrecorded +28 Server.Tests delta owned by Story 24.7.

**Approach:** Apply every Administrator-resolved eighth-pass decision and patch, rebuild and rerun the owning real-backend lanes, and re-reconcile File List under story-own-commit derivation (proposal G) instead of adding exclusion bullets.

## Boundaries & Constraints

**Always:** Preserve authenticated two-tenant collision proof, structural-only `GRAPH.LIST` runtime semantics, Story 20.2 denial-before-dependency evidence, the ratified C1/C2 umbrella, tenant-explicit routing, and unrelated history. Use runner-derived totals. Attach focused negative evidence. Keep E-D4's documented C2 tension (endpoint-rotation assertion stays required; same-port restart remains an exclusion).

**Ask First:** Public API/response-shape growth beyond the GraphIsolation `Details` prefix on failure/unavailable paths; a new runtime graph-content query; production mutation; accepting a failed real-backend lane; changing C1/C2 checkpoint scope; modifying submodule contents/pointers; committing the 2026-08-14 File List SCP under a 24.6 trailer.

**Never:** Implement proposals A–F (`--derive-story-commits`, hook, CONTRIBUTING, readiness-tool changes); treat mocks, method names, `GRAPH.LIST`, synthetic TRX, or a curated path list as completion proof; weaken tenant isolation; reopen Stories 24.3 or 29.1; absorb Stories 24.7–24.9 or the untracked 2026-08-14 SCP; add eleven concurrent-work exclusion bullets.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Observable graph evidence | Real provisioned tenant verification | Success, failure, and backend-unavailable `GraphIsolation.Details` all start with the structural-only prefix; citation stays the manifest-bound method name | Missing graph fails closed |
| Collision sensitivity | Colliding IDs; plant B's edge marker into A | Positive traversal stays local; A fails on the planted marker; B remains clean | Foreign/missing markers fail |
| Source guard | Server `*.cs` tree including `bin/`/`obj/` and `sealed partial class` | Guard reads source only and still finds `TenantIsolationVerifier` | Stale `obj` copies cannot satisfy the guard |
| Story-own File List | Baseline `0ecdffed` plus worktree | Derived set matches File List plus the one `Scope-Override:` exclusion; 24.7/pushall paths are absent | Untracked 2026-08-14 SCP is named as that proposal's worktree limit, not credited here |
| Required integration lane | Rebuild then Release `--no-build` | TRX `<Times>` are after the certifying sources; 19 required surfaces pass | Record an accepted blocker or remain non-done |

</frozen-after-approval>

## Historical Context Classification

This closure spec inherits the canonical Story 24.6 classification table in
[24-6-graph-content-level-tenant-isolation-evidence.md](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md).
It does not reopen Stories 24.3 or 29.1, does not absorb Stories 24.7-24.9, and
reuses only the Story 20.2 denial-before-dependency assertion pattern.

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.3 | `historical-reference-only` | Preserve its structural verifier and fail-closed evidence; do not reopen or expand its completed slice. |
| Story 29.1 | `current-narrow-pattern` | Reuse its OpenBao restart regression and fixture ownership as the ratified C2 pattern; do not reopen its completed secret-topology slice. |
| Story 20.2 | `anti-template` | Re-run only its denial-before-dependency assertion pattern, re-verified against current source. |
| Story 24.6 | `current-narrow-pattern` | Apply the eighth-pass patches inside the ratified C1/C2 umbrella; do not widen checkpoint scope. |

## Slice Proof

This closure spec is not a second tracking story. It applies Administrator-resolved
eighth-pass decisions and patches to the existing Story 24.6 C1/C2 umbrella recorded
in [24-6-graph-content-level-tenant-isolation-evidence.md](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md).
C1 remains the collision-shaped FalkorDB fixture and authenticated graph traversal.
C2 remains the post-OpenBao-restart endpoint-rotation and recovered actor-proxy call.
E-D4 keeps the endpoint-rotation assertion required and the same-port-restart exclusion.
No additional checkpoint is created here.

## Code Map

- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:23` -- `public sealed partial class`. Success, failed-graph, and GraphIsolation-unavailable Details all start with `Structural database-existence evidence only:`. `GRAPH.LIST` at `:124`, `:392`, `:435`; zero `GRAPH.QUERY`.
- `tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs` -- source walk skips `bin`/`obj`; regex `\b(?:sealed\s+partial|partial\s+sealed)\s+class\s+TenantIsolationVerifier\b`; GRAPH runbook sections require Aspire, FalkorDB, duration, container runtime, and leftover fixture data.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs` -- `FirstArgumentStrings` stringifies non-string first args; the structural received-call test plants a typed `RedisKey` first argument so `.OfType<string>()` cannot silently drop it.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs` -- planted-edge keeps planting `edgeMarkerB` into A, re-traverses tenant B, and asserts B's collision-edge `PreviousConfidence` is still null (graph-backed when HTTP omits null).
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs` -- C2 required surface; current proof is the rebuilt Release TRX after this source's mtime, not the seventh-pass Debug 262.862s run.
- `docs/operations/{route-surface.md,tenant-onboarding-offboarding.md}` -- GRAPH sections name Aspire/FalkorDB topology, duration, container runtime, and leftover fixture data.
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md` -- Generated-from banner (no Edit freely); `NFR8`/`D29` present; tenant-identifier evidence names malformed/missing/empty/swapped/colliding; Epic 23 checklist has a Status column with dated 2026-08-02 verdicts; no File List / story-own-commit reconcile bullet.
- `_bmad-output/implementation-artifacts/{24-6-graph-content-level-tenant-isolation-evidence.md,spec-24-6-graph-content-level-tenant-isolation-evidence.md,spec-24-6-fifth-pass-action-item-closure.md,deferred-work.md,sprint-status.yaml}` -- File List is 19 owned paths plus one `Scope-Override:` exclusion; story/closure remain in review; fifth-pass readiness/tenant-evidence commands consume `/tmp/story-24-6-own-paths.txt`.
- `_bmad-output/planning-artifacts/{epics.md,sprint-change-proposal-2026-08-04-story-24-3-verifier-residual-backlog-decisions.md}` -- AC5 present after AC4; Story 24.6 Status is review.
- Proposal G command (plain git; do not wait for `--derive-story-commits`) yields 19 owned paths plus one `Scope-Override:` exclusion. The untracked 2026-08-14 SCP is that proposal's worktree limit and is not credited.

## Tasks & Acceptance

**Execution:**
- [x] `TenantIsolationVerifier.cs` plus Server.Tests guards -- E-P10 (exclude `bin`/`obj`; match `sealed`/`partial` either order), E-P12 (structural prefix on failure and unavailable GraphIsolation Details), E-P20 (stringify first call args). No new API fields.
- [x] Runbooks -- E-P13: both GRAPH sections name Aspire/FalkorDB topology, duration, container runtime, and leftover fixture data.
- [x] `TenantIsolationIntegrationTests.cs` -- E-P11 re-traverse tenant B after the plant; E-P19 drop the constant-vs-constant helper assert. Then E-P2: Release rebuild, rerun the recorded lane, prove TRX `<Times>` post-date the certifying sources.
- [x] Story/spec/epic/sprint/deferred/proposal records -- E-D1 AC5 after AC4 in the story and `epics.md`; E-D3 `correct-course` row; E-D5 amend AC3 to the D4 split; E-D2/G File List `matched` against story-own derivation; E-P1 banner + preservation-loop `NFR8`/`D29`; E-P4 record 52+6+28=86; E-P5 status/`review_loop_iteration`; E-P6–P9, P14–P18, P21–P24 ledger, dates, HCC/Slice Proof, deferred schema, and stale 30-path/28-path claims.

### Review Findings

_Pass attribution below added 2026-08-29 (twelfth-pass patch): the items were originally recorded as one flat, undated list, which made per-pass counts unverifiable by inspection alone. Boundaries for the ninth pass and the eleventh-pass chunk-2 defer items are confirmed against the story's own dated Change Log rows and Review Findings headers; the tenth/eleventh-pass chunk-1 boundary within the backfill group is not independently re-derivable from this file alone and is left as one group rather than a false precise split._

**Ninth Pass (2026-08-16)** — 5 patches, 0 deferred (matches the ninth-pass Change Log row on `24-6-graph-content-level-tenant-isolation-evidence.md`).

- [x] [Review][Patch] Set closure spec frontmatter status to 'review' [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-eighth-pass-action-item-closure.md:5]
- [x] [Review][Patch] Update stale execution duration and lane status comment [_bmad-output/initiative-memories/archive-v6/sprint-status.yaml:426]
- [x] [Review][Patch] Mark 24.6-CR-W6 as resolved in deferred-work.md following E-P12 implementation [_bmad-output/initiative-memories/deferred-work.md:3086-3094]
- [x] [Review][Patch] Add Historical Context Classification and Slice Proof sections to canonical implementation spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md]
- [x] [Review][Patch] Restore chronological row ordering for retrospective correct-course row [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:204]

**Tenth/Eleventh Pass backfill (2026-08-17/18)** — later chunk-1 ledger-repair patches.

- [x] [Review][Patch] Complete blocked discovery record and cumulative delta in row 17 of story Change Log [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:208]
- [x] [Review][Patch] Restore continuous table formatting in Change Log across row 17 [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:207-209]
- [x] [Review][Patch] Reconcile row 17 File List cell with canonical matched N/N declaration against baseline 0ecdffed [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:208]
- [x] [Review][Patch] Maintain review status during intermediate chunk review (Group A of 19 story files) [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:8]

**Eleventh Pass, chunk 2 (2026-08-18)** — deferred-work formatting patches (24.6-F8-W5 through W10).

- [x] [Review][Defer] Missing CancellationToken and unhandled WRONGTYPE in syntactic hash prefix scan [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:405] — deferred, pre-existing
- [x] [Review][Defer] Inconsistent entry CancellationToken checks in TenantIsolationVerifier methods [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs] — deferred, pre-existing
- [x] [Review][Defer] Optimize ScanSemanticHashPrefixForTenantEvidenceAsync to single Redis command round-trip per key [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:453] — deferred, pre-existing (Story 24.8)
- [x] [Review][Defer] Broaden IsEmbeddingConfigurationUnavailable exception filters [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:735] — deferred, pre-existing (Story 24.7)
- [x] [Review][Defer] Support dual remediation when classification gap and dimension mismatch co-occur [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:358] — deferred, pre-existing (Story 24.8)
- [x] [Review][Defer] Add replica endpoint filtering in GetConnectedServers for clustered Redis [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:769] — deferred, pre-existing

**Twelfth Pass (code review, 2026-08-29)** — adversarial review of commit `7b3f29ce` (the first time any of the eighth-through-eleventh-pass closure work actually landed as a real commit; diff vs parent `cacb1398`, 11 files, +201/-21). Six context-free layers plus independent parent-side re-execution and direct file verification. 5 live findings after triage: 1 decision, 4 patches, 0 deferred, 6 dismissed (stale-snapshot misreads, an already-ratified Decision-1/Option-2 concern, and a File-Scope-vs-File-List misread that inflated the File List's apparent bullet count).

- [x] [Review][Decision] RESOLVED 2026-08-29 (Administrator, option a — confirmed deliberate; Ask-First recorded here; reopen-trigger tested and satisfied; File List reconciled to 26/26, see the twelfth-pass Change Log row). Six submodule gitlink pointers (`references/Hexalith.{Builds,Commons,EventStore,FrontComposer,PolymorphicSerializations,Tenants}`) landed inside this story-keyed commit without Ask-First approval, File List reconciliation, or a rebuild attempt — Commit `7b3f29ce` (`Story-Key: 24-6-graph-content-level-tenant-isolation-evidence`) bumps six submodule pointers. This crosses the closure spec's own frozen `**Ask First:**` boundary at `spec-24-6-eighth-pass-action-item-closure.md:28` ("modifying submodule contents/pointers") — no Administrator approval for this specific action is recorded anywhere in the diff or ledger. The six paths are declared only in the forward-looking `## File Scope` allow-list (`24-6-graph-content-level-tenant-isolation-evidence.md:263-268`), never reconciled into the backward-looking `## File List` or excluded with owner+reason in `### File List Exclusions` per `story-phase-ledger.md`'s Cumulative File List Reconciliation rule — so every "matched 19/19" / "all 20 changed paths declared" readiness citation already in this document is stale relative to what this commit actually ships. Every ninth/tenth/eleventh-pass row asserts the Server.Tests build is blocked by "the dirty `references/Hexalith.Builds` pointer" and that live discovery is "unproven pending Builds submodule update" — language written in the very commit that performs that update, with no rebuild attempted to test whether its own named reopen trigger is now satisfied. Four of the six bumped submodules (`Commons`, `EventStore`, `PolymorphicSerializations`, and security-relevant `Tenants`) have no stated connection to Story 24.6's graph-content-isolation scope. Options: (a) confirm the bump was deliberate, record Ask-First approval, rerun the Server.Tests build against the new pointers to test the reopen trigger, then reconcile the File List; (b) treat it as inherited/unrelated drift and revert the six pointers (`git submodule update -- references/<name>`) before this commit's content is treated as story-closure evidence; (c) split it into a separate non-story-keyed commit and exclude it from the File List with owner+reason, matching this story's own precedent (`bmad_customization_test.py` exclusion). [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:263-268]
- [x] [Review][Patch] 24.6-CR-W6 resolution in deferred-work.md cites the disputed "86/86" figure as supporting evidence, which this same document elsewhere disclaims as a dated snapshot — reword the resolution evidence to cite the qualitative code fact (structural-only prefix present on failure/unavailable `GraphIsolation.Details` branches per E-P12) without leaning on the disputed 86/86 total [_bmad-output/initiative-memories/deferred-work.md:3086-3094] — applied
- [x] [Review][Patch] This closure spec's flat Review Findings checklist and narrative changelog conflate/omit passes — the checklist has no per-pass attribution (a reader cannot verify the ninth-pass ledger row's "5 patches, 0 deferred" count against it without cross-referencing), and the narrative changelog stops at "2026-08-16... ninth-pass" despite this same commit bundling tenth/eleventh-pass work recorded elsewhere. Add a pass-number tag/subheading per item (as this Twelfth Pass entry now does) and extend the narrative changelog with the tenth/eleventh-pass entries [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-eighth-pass-action-item-closure.md:89-105] — applied
- [x] [Review][Patch] `review_loop_iteration` frontmatter stays at 1 despite nine-plus patch items applied across the ninth/tenth/eleventh passes recorded in this same file, while the sibling canonical spec correctly bumps its own counter (8 -> 11) for equivalent activity in this diff — bump it to reflect the passes actually recorded, or state why it is intentionally pinned [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-eighth-pass-action-item-closure.md:6] — applied
- [x] [Review][Patch] Eleventh-pass chunk-1 ledger row's "(row not reordered; append-only)" parenthetical is false — the diff hunk demonstrably deletes the `2026-08-13 | correct-course` row from its old position (after the eighth-pass row) and re-inserts an edited copy earlier in the table (before it), which is the sanctioned chronological fix the closure spec's own action item calls for, but the parenthetical's factual claim is wrong; correct it to describe a sanctioned reposition rather than "not reordered" [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:209] — applied

**Acceptance Criteria:**
- Given the final verifier, tests, and runbooks, when source, received-call, and HTTP guards run, then only `GRAPH.LIST` is used, every GraphIsolation Details path is labeled structural-only, the source guard ignores build output, and operator docs state the real-topology preconditions.
- Given a rebuilt real-backend topology, when the owning tenant class and required integration-fast lane run, then local markers, planted-edge sensitivity with tenant B still clean, endpoint rotation, and recovered actor access pass, and the TRX window is after the certifying sources.
- Given baseline `0ecdffed` and the story-own-commit derivation, when File List is recorded, then it matches that derived set (owned paths plus the one `Scope-Override:` exclusion), eleven concurrent-work bullets are gone, and 24.7/pushall paths are auto-attributed.
- Given all patches and evidence, when closure is recorded, then AC3/AC5, C1/C2, E-D4 tension, ledger counts, GRAPH.LIST lines 124/392/435, deferred schema, epic-context anchors, and story/spec/epic/sprint status agree without stale 30-path or `done`-ahead-of-ledger claims.

## Spec Change Log

- 2026-08-14: Applied all five resolved eighth-pass decisions and E-P1 through E-P24.
  Re-reconciled File List under story-own derivation, restored epic-24 anchors and
  banner, recorded 52+6+28=86, rebuilt Release, and recertified the 19 required
  surfaces on a TRX that post-dates the certifying sources.
- 2026-08-14: Applied the follow-up patch set: tenant-B PreviousConfidence obligation,
  RedisKey first-arg stringify proof, gitlink restore, SCP unstage, fifth-pass
  own-paths consumption, epic-24 missing/Status restore, C2 TRX recency vs OpenBao
  source mtime, File List N = 19 owned + one Scope-Override exclusion, and the AC4
  accepted blocker for the prior Ollama `/alive` timeout. This pass the full
  integration-fast lane is green; story/closure remain in review.
- 2026-08-16: Applied all five ninth-pass review patches: review-status alignment,
  current lane duration/status, deferred W6 resolution, canonical historical/slice
  context, and chronological phase-ledger ordering. Focused governance checks pass;
  the final broad build and uncurated readiness gates remain blocked by concurrently
  modified Story 24.7/24.8 artifacts and dirty Builds/FrontComposer pointers.
- 2026-08-17: Tenth-pass review found 0 patches, 0 deferred, 15 dismissed findings; no
  source, test, or governance defect identified. Story remains in review pending live
  clean build of Server.Tests.
- 2026-08-18: Eleventh-pass review chunk 1 (code/tests/docs) backfilled the ninth-pass
  Test count command/blocker quintet and repaired stale Change Log row prose (row 17
  formatting and File List cell reconciliation). Chunk 2 (governance/planning) applied
  8 patches: canonical spec status/iteration, AC5, C2/integration-fast verification
  commands, deferred-work duration and W5-W10 schema formatting, and the sprint-status
  inline comment. Decision 1 resolved as option 2 (path-level 24.6 File List ownership;
  name 24.7/24.8 as external same-lane owners).
- 2026-08-29: Twelfth-pass review (the first pass over a real commit, `7b3f29ce`)
  resolved the outstanding submodule-pointer Ask-First decision (option a, confirmed
  deliberate), reran the Server.Tests build and discovery (0 warnings/errors, 101/101,
  closing the long-standing Builds-pointer blocker), reconciled the File List to
  `matched 26/26` including the six `references/*` gitlinks, and applied 4 further
  patches: a stale-evidence citation in the 24.6-CR-W6 deferred-work resolution, this
  pass-attribution repair, the `review_loop_iteration` counter, and a false
  "not reordered" ledger parenthetical.

## Design Notes

Proposal G is a recording change only. A–F own the `--derive-story-commits` flag; this spec runs the plain-git derivation from the 2026-08-14 SCP and must not edit `tools/check-story-review-readiness.py`. The untracked SCP path is that proposal's stated worktree limit until it lands under its own trailer.

AC5 (E-D1): after AC4, require that an in-place OpenBao restart change the primary Dapr sidecar HTTP endpoint and that a replacement actor-proxy factory complete a real post-rotation actor call in the required integration-fast surface. Scope is unchanged.

AC3 (E-D5): verifier Details carry the structural-only label plus the manifest-bound method citation; the paired runbooks carry the exact focused integration command. Do not lengthen V1 Details into a command string.

E-D4: keep the endpoint-rotation assertion and the same-port-restart exclusion; record owner Murat, consequence (same-port restart hard-fails a required gate), and reopen trigger in Slice Proof.

AC4 accepted blocker (2026-08-14): the prior eighth-pass Release lane failed on the out-of-scope Ollama e2e `/alive` timeout. Owner Murat / Test Architect and Developer. Consequence: that lane failure is not Story 24.6 proof and must not close the story. Proof boundary: the 19 required surfaces still passed on that TRX and on this pass. This pass the full lane is green (321/8/0). Reopen trigger: the same timeout appears on a required surface, or that e2e case is brought into this story's required set. Story and this closure remain in review.

## Verification

**Commands:**
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: 0 warnings, 0 errors.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` -- expected: pass; record observed total (86 plus this phase's delta) with the 52+6+28 equation.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests` -- expected: deferred-schema inventory passes.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Release --disable-build-servers -m:1 /nr:false` -- expected: clean Release build before `--no-build`; record `NU1903` if present and use `-p:NuGetAudit=false` only as the isolated compile fallback.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests` -- expected: owning class passes on one real topology; this duration is AC1-authoritative.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 bash ./tools/test.sh --filter "Category=Integration&Category!=IntegrationSlow&Category!=Performance" --configuration Release --no-build --results-directory TestResults/integration-fast` -- expected: required lane green; TRX `start` after `TenantIsolationIntegrationTests.cs` and `OpenBaoTopologyIntegrationTests.cs` mtimes.
- `python3 tools/verify-integration-fast-coverage.py --results-directory TestResults/integration-fast` -- expected: 19/19 required surfaces.
- Story-own derivation into `/tmp/story-24-6-own-paths.txt` using the 2026-08-14 SCP Group-3 command with baseline `0ecdffed0b131d05816306da1c7061eb88bda5bf` and key `24-6-graph-content-level-tenant-isolation-evidence`, then `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` -- expected: exit 0 against the derived set (not the raw 34-path union).
- `python3 tools/check-story-slice-scope.py --story-key 24-6-graph-content-level-tenant-isolation-evidence` -- expected: exit 0.
- `python3 tools/check-tenant-isolation-evidence.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` -- expected: exit 0.
- Epic 23 + NFR8/D29 preservation loop over `epic-24-context.md` and `epic-25-context.md` -- expected: checklist rows plus `rg -c NFR8` and `rg -c D29` ≥ 1 in epic-24.
- `python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py'` for `line_endings`, `integration_fast_coverage`, `story_review_readiness`, `tenant_isolation_evidence`, `story_slice_scope` -- expected: all OK.
- `python3 -c 'import pathlib, yaml; yaml.safe_load(pathlib.Path("_bmad-output/initiative-memories/archive-v6/sprint-status.yaml").read_text(encoding="utf-8")); print("sprint-status YAML: OK")'` -- expected: parses.
- `git diff --check` -- expected: no whitespace errors.

**Results (2026-08-14):**

- Server.Tests Debug build: 0 warnings, 0 errors. Three-class gate **86/86** in 6.120s (52+6+28).
- `CiTestInventoryTests` **66/66** in 0.252s after the deferred-schema repair.
- IntegrationTests Debug build: 0 errors, two `NU1903` advisories for `SSH.NET` 2025.1.0.
- Owning class **7/7** in 254.358s against one real Aspire/FalkorDB topology after the tenant-B PreviousConfidence obligation (AC1-authoritative).
- IntegrationTests Release build: 0 errors, two `NU1903` advisories. Rebuilt `--no-build` lane: 321 passed, 8 skipped, 0 failed in 19m29s. Required-surface verification **19/19**. TRX `start=2026-08-15T00:07:50+02:00` is after `TenantIsolationIntegrationTests.cs` (00:02:38+02:00), `OpenBaoTopologyIntegrationTests.cs` (2026-08-13 15:08:42 +0200), and the Release assembly (00:07:46+02:00). The prior `/alive` timeout remains the AC4 accepted blocker and is not Story 24.6 proof.
- Story-own readiness, slice-scope, and tenant-isolation-evidence: exit 0 against the derived 19 owned paths plus one `Scope-Override:` exclusion. Tooling suites 4/6/45/41/20 all OK. Epic-24 NFR8=2 and D29=3. sprint-status YAML parses. `git diff --check` clean. Gitlinks `references/Hexalith.Builds`, `references/Hexalith.EventStore`, and `references/Hexalith.FrontComposer` match HEAD. The 2026-08-14 SCP remains untracked and uncredited.

**Ninth-pass patch verification (2026-08-16):**

- Tooling suites passed 4/4, 6/6, 45/45, 41/41, and 20/20; sprint-status YAML
  parsed; `git diff --check` reported no whitespace errors; CLI inventory passed 66/66.
- The uncurated story-own derivation produced 25 paths and readiness exited 1 on five
  concurrent worktree paths: the Story 24.7 story/spec, the untracked Story 24.8 spec,
  and dirty `references/Hexalith.Builds` / `references/Hexalith.FrontComposer` pointers.
  Removing only those externally owned worktree paths yielded the expected 20 entries
  (19 owned File List paths plus one exclusion), and focused readiness plus tenant-
  isolation evidence passed; that focused result is diagnostic evidence, not a green
  uncurated completion gate.
- The required Server.Tests build failed before test execution under the dirty Builds
  dependency state: three obsolete `RedisConnectionException` constructor errors and
  `SER301` on `ReleaseDedupKeyIfOwnedActivity`. No warning or analyzer gate was
  suppressed, and no externally owned source or gitlink was modified.

## Suggested Review Order

**Structural-only GraphIsolation contract**

- Prefix failure Details so operators never read missing-graph as content proof.
  [`TenantIsolationVerifier.cs:407`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L407)

- Prefix backend-unavailable GraphIsolation the same way, leaving other checks unchanged.
  [`TenantIsolationVerifier.cs:690`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L690)

- Keep the success citation on the manifest-bound proof method, not a command string.
  [`TenantIsolationVerifier.cs:414`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L414)

**Collision write isolation**

- Re-traverse tenant B and prove the plant did not set previousConfidence.
  [`TenantIsolationIntegrationTests.cs:145`](../../../../../tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs#L145)

**Guards**

- Skip bin/obj and match sealed/partial in either order when scanning verifier source.
  [`OperationalRunbookSetTests.cs:430`](../../../../../tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs#L430)

- Stringify first call args, including typed RedisKey, so GRAPH.LIST stays the only command.
  [`TenantIsolationVerifierTests.cs:917`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L917)

**Operator docs**

- Name Aspire/FalkorDB topology, duration, container runtime, and leftover fixture data.
  [`route-surface.md:94`](../../../../../docs/operations/route-surface.md#L94)

- Keep the paired offboarding section identical on those preconditions.
  [`tenant-onboarding-offboarding.md:173`](../../../../../docs/operations/tenant-onboarding-offboarding.md#L173)

**Governance**

- Add AC5 for endpoint rotation and recovered actor access after OpenBao restart.
  [`24-6-graph-content-level-tenant-isolation-evidence.md:28`](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md#L28)

- Mirror AC5 into the epic block so C2 has a named criterion.
  [`epics.md:4614`](../../../archive-v6/epics.md#L4614)

- Reconcile File List as 19 owned paths plus one Scope-Override exclusion.
  [`24-6-graph-content-level-tenant-isolation-evidence.md:207`](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md#L207)

## Original planning acceptance criteria

1. A real tenant A/B fixture uses identical node identifiers, identical graph shapes, colliding edge identifiers, and tenant-distinct payload markers; authenticated traversal of each tenant returns zero foreign node or edge markers.
2. `VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` implements and asserts its name. The redundant `VerifyTenant_SearchFromOtherContext_ZeroResultsAcrossAllAxes` is removed only after the current axis-specific tenant search negatives are cited and pass.
3. Runtime `GraphIsolation` verifier Details carry the structural-only `GRAPH.LIST` label plus the manifest-bound method citation; the paired runbooks carry the exact focused real-backend integration command; content-leakage claims do not add a runtime graph-content scan.
4. If the real integration lane cannot run, the story remains blocked or records an accepted blocker with owner, consequence, proof boundary, and reopen trigger; unit mocks, test names, and comments are not NFR8 graph evidence.
5. An in-place OpenBao restart changes the primary Dapr sidecar HTTP endpoint, and a replacement actor-proxy factory completes a real post-rotation actor call in the required integration-fast surface.

## Prior builds

### spec-24-6-graph-content-level-tenant-isolation-evidence.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `GraphIsolation` proves only that a tenant-named FalkorDB database exists, while Story 24.6's current test incorrectly treats that structural result as content-isolation proof.

**Approach:** Build a real two-tenant collision fixture, traverse both authenticated contexts, and reject foreign node/edge markers. Keep runtime verification read-only and label `GRAPH.LIST` as structural evidence pointing to that integration proof.

## Boundaries & Constraints

**Always:** Seed identical IDs/topology in both tenant databases with distinct payload markers; assert the graph-scoped edge IDs collide. Traverse authenticated HTTP routes for both tenants and assert own-marker presence plus foreign-marker absence. Preserve `GraphIsolation`, canonical search negatives, and Story 20.2 denial-before-dependency evidence.

**Ask First:** Public response-shape changes, runtime content scans, production mutations, or accepting a real-backend blocker.

**Never:** Treat `GRAPH.LIST` or mocks as content proof; bypass authenticated traversal; add ACL, resource-isolation, vector, semantic-family, or remediation scope.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Colliding graphs | Same node/edge IDs and shape; distinct markers | Both traversals return only local markers | Foreign/missing markers fail |
| Structural check | Target appears in `GRAPH.LIST` | Passes as structural-only and cites content proof | Missing database fails closed |
| Backend unavailable | Required proof cannot run | Story stays non-done | Human-accepted blocker must record owner, consequence, boundary, and reopen trigger |

</frozen-after-approval>

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.3 | `historical-reference-only` | Preserve its structural verifier and fail-closed evidence; do not reopen or expand its completed slice. |
| Story 29.1 | `current-narrow-pattern` | Reuse its OpenBao restart regression and fixture ownership as the ratified C2 pattern; do not reopen its completed secret-topology slice. |
| Current graph/search integration-test bodies | `anti-template` | Treat their actual bodies as the current problem baseline, not as proof of their names. |
| PRD NFR8 graph fixture | `current-narrow-pattern` | Reuse the identical-structure and colliding-edge outcome. |
| Story 20.2 | `anti-template` | Re-run only its denial-before-dependency assertion pattern; do not reopen its completed authorization slice. |

## Slice Proof

Story 24.6 is the Administrator-ratified C1/C2 umbrella and remains one tracking
story. C1 is the collision-shaped FalkorDB fixture and authenticated tenant-local
graph traversal. C2 is the in-place OpenBao restart, primary Dapr endpoint rotation,
and recovered actor-proxy call. Each checkpoint retains its own owner, evidence,
review state, and completion state in the canonical story artifact. This spec does
not create another checkpoint or absorb Stories 24.7-24.9.

## Code Map

- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs` -- replace the placeholder collision test; remove the misleading all-axis test after canonical negatives pass.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` -- reuse tenant provisioning, FalkorDB, HTTP client, and route-derived authentication. Read-only **for the graph-isolation slice**; the `qa-gap-closure` phase changed it by +38/-24 (`git diff --numstat 0ecdffed..HEAD`) to reconnect the Dapr actor-proxy factory alongside the state client on sidecar-port rotation. Corrected 2026-08-13 by third-pass code review.
- `src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs`, `Contracts/V1/TraversalEdgeInfo.cs` -- reuse parameterized seeding and traversal-visible `VerifiedBy`; read-only.
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` and its tests -- retain `GRAPH.LIST` only; pin structural wording, proof citation, and no `GRAPH.QUERY`.
- `docs/operations/{tenant-onboarding-offboarding,route-surface}.md` and `OperationalRunbookSetTests.cs` -- document and guard the evidence boundary.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs` -- C2 required surface; asserts sidecar endpoint rotation and post-rotation actor call recovery across in-place OpenBao restart.
- Canonical tenant/search integration tests and `ServerEndpointAuthorizationTests.cs` -- required read-only evidence unless execution exposes a defect.

## Tasks & Acceptance

**Execution:**
- [x] `TenantIsolationIntegrationTests.cs` -- seed two databases in identical order, place bounded node markers first and edge markers in `verifiedBy`, assert relationship-ID collision, traverse both authenticated contexts, and reject foreign IDs/markers.
- [x] `TenantIsolationIntegrationTests.cs` -- delete the redundant all-axis verifier test after the four narrower search-isolation tests execute successfully.
- [x] `TenantIsolationVerifier.cs` and tests -- make the structural-only boundary explicit without content queries or contract changes; remove dead graph-query setup.
- [x] Operator runbooks and guards -- cite the exact focused real-backend method/command and keep authenticated canary traversal separate from structural verification.
- [x] Story evidence -- attach collision, canonical-search, and denial test results; do not close without real-backend proof or an accepted blocker.

**Acceptance Criteria:**
- Given tenant A and B contain identical graph identifiers and shapes with distinct payload markers, when each is traversed through its authenticated tenant context, then every returned node and edge is fixture-local and zero foreign markers appear.
- Given the collision fixture passes and the four named axis-specific negatives are verified, when evidence is recorded, then the redundant all-axis verifier test is absent.
- Given runtime `GraphIsolation` uses `GRAPH.LIST`, when verifier output and operator docs describe it, then verifier Details carry the structural-only label plus the manifest-bound method citation, the paired runbooks carry the exact focused integration command, and runtime verification does not add a content scan.
- Given the integration lane cannot run, when completion is evaluated, then status remains non-done unless a human accepts a blocker recording owner, consequence, proof boundary, and reopen trigger.
- Given an in-place OpenBao restart, when the required integration-fast surface runs, then the primary Dapr sidecar HTTP endpoint changes and a replacement actor-proxy factory completes a real post-rotation actor call.

## Spec Change Log

- 2026-08-12: Implemented the graph-collision proof, structural-only runtime wording and guards,
  canonical-negative cleanup, operator documentation, and attached verification evidence.
- 2026-08-13: Closed review finding P1 with a real FalkorDB negative control that plants tenant B's
  edge marker into tenant A's colliding graph and proves the authenticated traversal locality assertion
  fails on that foreign marker.
- 2026-08-13: Resolved N4 by the Administrator's recommended option: removed the externally owned
  customization-fixture repair from Story 24.6's checkpoint table and retained it only as the named
  File List exclusion owned by `spec-update-bmad-6-10-1n49-2026-08-04`.
- 2026-08-13: Applied all fifth-pass closure decisions and patches: repaired verifier and runbook
  guards, pinned the manifest-bound core/positive/control methods, proved endpoint rotation, restored
  governance continuity, structured the eleven deferred entries, and reconciled the raw worktree set.
- 2026-08-13: Seventh-pass `bmad-build` review applied all 26 sixth-pass patches, repaired the
  allocation-failure disposal and carried-forward ledger schema exposed by verification, reconciled
  the then-current raw union, and reran every command in this spec against current binaries.
- 2026-08-14: Eighth-pass closure applied AC5, the AC3 D4 split, story-own File List
  derivation, structural-prefix failure/unavailable Details, source and received-call
  guard repairs, planted-edge tenant-B re-traversal, and runbook topology preconditions.
- 2026-08-16: Ninth-pass review evaluated 19 findings; applied 5 governance patches (closure status,
  sprint evidence, W6 resolution, canonical historical/slice context, and chronological phase ordering).
- 2026-08-17: Tenth-pass review evaluated 15 findings; clean review with all layers passed.
- 2026-08-18: Eleventh-pass review chunk 1 (code/tests/docs) and chunk 2 (governance/planning artifacts)
  resolved Decision 1 Option 2 and applied all closure patches.

## Verification

**Commands:**
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: the project compiles; record any package-audit advisory, then use `-p:NuGetAudit=false` to isolate a warning-free compile signal.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` -- expected: real FalkorDB collision proof passes with this machine's active local Dapr placement/scheduler mappings.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.GraphScopedSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.SyntacticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.SemanticSearchIntegrationTests` -- expected: canonical negatives pass with this machine's active local Dapr placement/scheduler mappings.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` -- expected: verifier, doc, and denial-before-dependency gates pass.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Fixtures.OpenBaoTopologyIntegrationTests.InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars` -- expected: primary Dapr endpoint changes and replacement actor proxy succeeds.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 bash ./tools/test.sh --filter "Category=Integration&Category!=IntegrationSlow&Category!=Performance" --configuration Release --no-build --results-directory TestResults/integration-fast` and `python3 tools/verify-integration-fast-coverage.py --results-directory TestResults/integration-fast` -- expected: Release lane passes and covers all 19 required surfaces.

**Results (seventh-pass rerun, 2026-08-13):**

- Integration Debug build passed with 0 errors and two `NU1903` package-audit advisories for
  `SSH.NET` 2025.1.0; the audit-disabled compile fallback passed with 0 warnings and 0 errors in
  49.51 seconds.
- Real-backend collision proof passed after review hardening: 1 total, 0 failed, 0 skipped,
  15.572 seconds. The local
  Dapr services were exposed on host ports 6050/6060, so the passing invocation supplied
  `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050` and
  `MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060`; Aspire provisioned the fixture-owned
  FalkorDB and both authenticated traversal requests completed against it.
- Canonical tenant/search negatives passed after review hardening: 63 total, 0 failed, 0 skipped,
  241.613 seconds, using the same local Dapr service-address prerequisites. This reverified the four
  canonical classes after the previously gated removal of the redundant all-axis test.
- Server verifier, runbook, and denial-before-dependency gate passed after a clean Debug build:
  **58 total**, 0 failed, 0 skipped, 8.333 seconds. The count includes the authenticated
  traversal-path denial-before-dependency cases added during review.
- The exact Epic 24/Epic 25 checklist structural preservation command from
  `spec-keep-epic-23-ingestion-invariants-on-epic-24-and-epic-25-review-checklists.md` exited 0,
  proving one checklist heading and exactly one row for each of the six named invariants in both contexts.

**Tenant-isolation negative evidence:**

- Authoritative D3 result: the final full `TenantIsolationIntegrationTests` class run passed 7 total,
  0 failed, 0 skipped in 243.340 seconds against one fresh real Aspire/FalkorDB topology. This one
  owning-class run supersedes every earlier method/class duration recorded in historical review rows.

- Affected surfaces: tenant-scoped FalkorDB databases and authenticated
  `GET /api/v1/tenants/{tenantId}/traverse` responses.
- Collision test: `TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes`.
- Negative-control test: `TenantIsolationIntegrationTests.VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage`.
- Seeded boundary: identical node IDs, edge type, topology, timestamp, and insertion order in both
  tenant databases; distinct bounded node-content/source markers and `verifiedBy` edge markers.
- Assertions: graph-scoped relationship IDs collide; each traversal is complete and non-degraded,
  returns only the two fixture IDs, preserves the primary path and exact outgoing/incoming
  `CausedBy` relationship views, exposes its own node/edge markers and no gap markers, and contains
  zero foreign markers.
- Backend: real Aspire-provisioned FalkorDB; no mocked graph-content result.
- Negative-control command:
  `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage`.
- Mutation-control result: covered by the authoritative 7/7 owning-class run in 243.340 seconds; no
  earlier standalone method duration is authoritative.
- Proof boundary — write path is **not** covered: `SeedCollisionGraphAsync` obtains the tenant graph
  directly via `falkor.SelectGraph(tenantId)` (`TenantIsolationIntegrationTests.cs:213`) rather than
  ingesting through the production write path. This evidence therefore proves read-path tenant routing
  and graph-content locality under identifier collision; it does not prove that a production ingestion
  into tenant A selects tenant A's graph. That write-path claim remains an open deferred item ("no test
  asserts that ingesting into tenant A leaves another tenant's graph empty"). Written 2026-08-13 by
  third-pass code review; the first-pass patch that claimed this disclosure was checked off without the
  text ever being added.
- Structural matrix row: `TenantIsolationVerifierTests.VerifyAsync_GraphIsolation_IsStructuralOnlyAndCitesContentProof`
  ran in the passing server class gate and asserts the **boundary** — the recorded FalkorDB
  `ExecuteAsync` command set is non-empty and contains no command other than `GRAPH.LIST` — plus the
  independent proof citation. The earlier wording here ("exactly three `GRAPH.LIST` calls") described
  the assertion that first-pass patch 21 deliberately removed, because pinning the count froze three
  redundant round trips as a contract. Corrected 2026-08-13.
- Backend-unavailable matrix row: `TenantIsolationVerifierTests.VerifyAsync_BackendUnavailable_ReturnsFailedCheckNotException`
  ran in the passing server class gate. The first live collision attempt also exercised the procedural
  proof boundary: the spec remained `in-progress` while the real-backend test body could not run.
- Environment note: the first invocation without the machine-specific Dapr addresses failed during
  shared fixture startup (1 failed, 307.993 seconds) because `/alive` remained 503 while the sidecars
  targeted unused default ports 50005/50006. The test body did not run on that attempt. Supplying the
  addresses of the already-running local placement/scheduler services made the required backend proof
  runnable and produced the passing result above; no production or fixture workaround was added.
- P1 mutation control: `TenantIsolationIntegrationTests.VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage`
  passed inside the final authoritative owning-class run against the real Aspire-provisioned FalkorDB
  topology on 2026-08-13. It seeds both colliding tenant graphs, rewrites tenant A's edge with
  tenant B's marker through `GraphQueryBuilder.BuildUpdateEdgeConfidence`, confirms the foreign marker
  is returned through tenant A's authenticated traversal, and requires `AssertTraversalIsFixtureLocal`
  to throw for the tenant-local edge-marker assertion.
- P1 regression evidence: the final `TenantIsolationIntegrationTests` class passed 7 total, 0 failed,
  0 skipped in 243.340 seconds and supersedes the earlier separate positive/control timings; the
  IntegrationTests Debug build passed with 0 warnings/errors; and the combined verifier/runbook/denial
  gate passed 58 total, 0 failed, 0 skipped in 6.885 seconds after a clean Server.Tests Debug build.
  All commands used the documented `localhost:6050` placement and
  `localhost:6060` scheduler mappings where applicable.

## Review Findings

Code review 2026-08-12 against `0ecdffed..63387538` (12 files, +505/-108) — that SHA is the unsquashed PR #52 branch tip and is **not reachable from merged history**; the merged equivalent is `0ecdffed..fdc76064`, identical at 12 files, +505/-108 (re-derived 2026-08-13). Six adversarial layers
plus parent-side independent re-execution. 44 findings: 4 decision-needed, 29 patch, 11 deferred.
(An earlier revision said `46 findings ... 2 dismissed as noise`; no dismissed item was ever recorded,
so the total is corrected to the 44 items actually enumerated below. Note the 4 decisions are each
tagged `[Review][Patch]`, which is what produced the double-counted `33 patches` figure in the story
ledger. Corrected 2026-08-13.)

Independently reproduced by the reviewer, not accepted on the record alone: the server gate
(`54 total, 0 failed`), the real-backend collision proof (`1 total, 0 failed`, 175.204s),
`check-tenant-isolation-evidence.py` (pass), `check-story-file-scope.py` (**vacuous pass** — corrected
2026-08-13: the bare `--story-key` form exits 0 as a no-op on an unstaged worktree, and the non-vacuous
`--changed-files-file` form exits **1**, reporting `tests/tooling/bmad_customization/bmad_customization_test.py`
as out of scope. That is the expected D1 situation — the path was carried under its own `Scope-Override:`
trailer in `c64e5514`, which the commit-time gate honours and a cumulative-set run cannot see — but it
must not be cited as a clean pass), and all three Epic AC
rows. The claim that all seven Suggested Review Order anchors held with no drift was **wrong**: third-pass
code review re-derived every anchor on 2026-08-13 and found four materially drifted (`:65`->`:68`,
`:165`->`:168`, `:153`->`:159`, `:335`->`:362`) and one off-by-one inside a method signature
(`:305`->`:304`). The anchors below are the corrected values. The collision fixture genuinely
proves content-level isolation against a real FalkorDB backend; AC1 holds.

### Decisions resolved 2026-08-12 (Administrator) — all applied

- [x] [Review][Patch] (Decision 1 -> option 1: revert here, re-land separately) Epic-24 context regeneration bundled into the story commit — `epic-24-context.md` was regenerated by the `compile-epic-context` skill (its banner at `.claude/skills/bmad-build/compile-epic-context.md:20` matches byte-for-byte; `epic-27-context.md` got the same treatment in `8d0c1a58`). The generator is an LLM instruction file, not a deterministic script, so the rewrite is lossy and non-reproducible. It deleted the `NFR8` label (1 -> 0) and the `D29` anchor (1 -> 0) that the story is graded against, plus the approved-change text "24.6-24.9 are the canonical verifier-residual backlog homes" established by the proposal named in this story's own `approved_change` frontmatter; it added a new NFR ("nine loaded tenants / 5% / 10-tenant, 100K-units" — faithfully sourced from `prd.md:980` NFR12, verified) and silently changed "malformed, missing, swapped" to "malformed, empty, swapped". The only preservation evidence run covers the Epic 23 checklist table — a different section. Decide: revert here and re-land as its own change, or ratify the deletions.
- [x] [Review][Patch] (Decision 2 -> option 1: re-baseline the story to `0ecdffed`) Baseline conflict blocks the File List fix — story frontmatter declares `baseline_commit: e902181d` (24 commits back, spanning the whole BMAD 6.11.0 migration); the spec declares `0ecdffed` (= `HEAD~1`, the true implementation slice). `check-story-review-readiness.py` reads the *story* frontmatter, so once a `File List` is added its C1 check derives the cumulative set from `e902181d` and fails against unrelated work. C1 is skipped only on default branches; this is a feature branch, so it will run. Decide which baseline governs before fixing the File List.
- [x] [Review][Patch] (Decision 3 -> bundled with Decision 1: drop `epic-24-context.md` from the allow-list on revert) `## File Scope` was authored in the same commit whose out-of-slice edits it authorizes — the section (including `epic-24-context.md`) did not exist before `63387538`. Scope approval cannot be retroactive to the change it permits. Bundled with the epic-context decision above.
- [x] [Review][Patch] (Decision 4 -> option 1: one row per gate with owner and review state) Acceptance criteria plausibly cross the >5-gate checkpoint threshold — the four ACs decompose into ~7 independently verifiable gates, while the `Verification` table has no owner and no review-state column and its row 4 bundles three gates under one status. The executable gate keys on literal `C1`/`C2` identifiers this story does not use, so it cannot judge this.

### Patches — all applied 2026-08-12

- [x] [Review][Patch] `deferred-work.md` breaks CI: `Resolution:` must be `Evidence:` [_bmad-output/initiative-memories/deferred-work.md:1894]
- [x] [Review][Patch] Add the canonical `## Change Log` phase ledger with `create-story` and `dev-story` rows [24-6-graph-content-level-tenant-isolation-evidence.md]
- [x] [Review][Patch] Add `## File List` reconciling all 12 in-scope paths as `matched 12/12` [24-6-graph-content-level-tenant-isolation-evidence.md]
- [x] [Review][Patch] Rename the Verification table header `Status` to `Review status` so gate check C6 sees it [24-6-graph-content-level-tenant-isolation-evidence.md:75]
- [x] [Review][Patch] Record same-unit test counts: phase delta, cumulative delta, before/after totals, named unit; `54` is a theory-expanded case count and `63` a method count, presented side by side unlabeled; the deleted test (`TenantIsolationIntegrationTests` 7 -> 6 methods) is recorded nowhere [24-6-...md:70]
- [x] [Review][Patch] Pin the cited proof at method scope in `tools/integration-fast-required-surfaces.txt:14` — the entry is class-only, so deleting/renaming/skipping `VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` leaves `integration-fast` green while the production API and both runbooks keep citing it [tools/integration-fast-required-surfaces.txt:14]
- [x] [Review][Patch] Cover the untested fail-closed branch: all 15 `SetupGraphList` calls include the target tenant, so `if (!graphDatabases.Contains(tenantId))` is never exercised and the spec's "Missing database fails closed" matrix row is unproven [src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:320]
- [x] [Review][Patch] Move both runbook `### Graph isolation evidence boundary` headings out of the positions that hijack following content — in `route-surface.md` it splits the route table from its `**Experimental diagnostics (HXL002)**` footnote; in `tenant-onboarding-offboarding.md` it sits inside numbered step 6, pulling onboarding steps 7-8 into the guarded section (154-190, closing only at `### Offboarding`) [docs/operations/route-surface.md:80, docs/operations/tenant-onboarding-offboarding.md:153]
- [x] [Review][Patch] Reconcile status across artifacts: spec `status: 'done'` vs story/sprint `review` vs `epics.md:4599` still `backlog`; `review_loop_iteration: 0` contradicts "after review hardening" [spec:5, epics.md:4599]
- [x] [Review][Patch] The DW entry is resolved while its owning story is only at `review`, and its `Re-open trigger` ("Story 24.6 is selected") names the event that already fired [deferred-work.md:1894]
- [x] [Review][Patch] Cross-Tenant Negative Evidence names `ServerEndpointAuthorizationTests.SearchEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeSearchDependencies`, but the traverse case was added to `TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState`; the cited test does not cover `/traverse` [24-6-...md:68]
- [x] [Review][Patch] Run and record `-class TenantIsolationIntegrationTests` — the file changed by 191 lines but only `-method` was executed, leaving five sibling real-backend tests with build-only evidence [24-6-...md:77]
- [x] [Review][Patch] Close the open DW entry requiring the three axis-specific search classes in the story's `Tests:` bullet — the gate it guarded was spent when the all-axis test was removed [deferred-work.md, spec-epic-24-verifier-residual-backlog entry]
- [x] [Review][Patch] Re-derive the Epic AC Verification table: `Class` values `requirement`/`implementation` are not the policy's four classes, and the header still reads "Verified 2026-08-04 against e902181d" although the diff changed row 2's subject [24-6-...md:57-63]
- [x] [Review][Patch] Add the explicit remediation-runtime-checklist applicability note — absent from both story and spec; reviewer independently re-derived it as not applicable [spec / story]
- [x] [Review][Patch] Relabel the classification row for current graph/search test bodies: `current-narrow-pattern` contradicts its own permitted use ("the current problem baseline, not proof of their names"); the bodies were deleted, not reused [24-6-...md:34]
- [x] [Review][Patch] Disclose in the proof boundary that seeding bypasses the production write path — `SeedCollisionGraphAsync` selects the graph itself via `falkor.SelectGraph(tenantId)`, so only read-path tenant routing is proven [spec proof-boundary bullets]
- [x] [Review][Patch] Add traverse denial cases for missing/blank `startNodeId` so a 400 cannot pre-empt the 403 [tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs:79]
- [x] [Review][Patch] Remove the dead assertion `edge.VerifiedBy == null || !edge.VerifiedBy.Contains(foreignEdgeMarker)` — unreachable behind the preceding strict equality, and vacuous on null if that line is ever relaxed [tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs:272]
- [x] [Review][Patch] Make the outer `WaitAsync` bound strictly larger than the 30s server-side query timeout; identical values race non-deterministically and `WaitAsync` abandons rather than cancels [TenantIsolationIntegrationTests.cs:240]
- [x] [Review][Patch] Assert "no command other than GRAPH.LIST" instead of the exact triple — `executedCommands.ShouldBe(["GRAPH.LIST","GRAPH.LIST","GRAPH.LIST"])` freezes three redundant round trips as a contract [TenantIsolationVerifierTests.cs:367]
- [x] [Review][Patch] Strengthen and relocate the source-text guard: the regex only matches a literal argument on a variable named `falkorDb` in one file, and a source assertion about the verifier sits in a runbook/deployment test class [OperationalRunbookSetTests.cs:407]
- [x] [Review][Patch] Guard `ContentSnippet`/`SourceUri` against null so a null yields an assertion message rather than a NullReferenceException [TenantIsolationIntegrationTests.cs:263]
- [x] [Review][Patch] Hoist `new FalkorDB(...)` and `SelectGraph(tenantId)` out of the per-node loop and the two helpers [TenantIsolationIntegrationTests.cs:165]
- [x] [Review][Patch] Restore an acceptance criterion alongside the observed result — the `Required result` column was replaced by `Observed result`, leaving re-runners no pass criterion [24-6-...md:75]
- [x] [Review][Patch] Rename `VerifyAsync_GraphIsolation_IsStructuralOnlyAndCitesContentProof` or split it — the body still asserts `AllPassed`, `SyntacticIsolation`, and `SemanticIsolation` details the new name hides [TenantIsolationVerifierTests.cs:335]
- [x] [Review][Patch] Add the canonical story to the spec's `context:` list plus a pointer to its classification/slice-proof record; `check-story-slice-scope.py` cannot see `spec-*.md` [spec:8-11]
- [x] [Review][Patch] Update pre-implementation tense in `Slice Proof` and `Dev Notes` ("is removed only after...") to reflect completed work [24-6-...md:38-53]
- [x] [Review][Patch] Order `using Hexalith.Memories.Telemetry;` before `using Hexalith.Memories.TestHelpers.Documentation;` [OperationalRunbookSetTests.cs:14]

### Deferred

- [x] [Review][Defer] ~30 lines duplicated verbatim across both runbooks and pinned identical by one test — deferred, pre-existing pattern
- [x] [Review][Defer] No teardown for seeded collision nodes/edges and provisioned tenants in the shared fixture — deferred, pre-existing
- [x] [Review][Defer] Collision precondition assumes each tenant graph starts with zero relationships — deferred, fresh random tenants make this near-impossible
- [x] [Review][Defer] Only `CausedBy`/`Explicit`/`File` and `depth=1` are covered; other edge types, origins, and deeper hops untested — deferred, beyond AC1
- [x] [Review][Defer] Verifier class XML doc re-characterization contradicts `5-3-tenant-isolation-verification.md:180` and no test pins either wording — deferred, pre-existing
- [x] [Review][Defer] Failed and backend-unavailable `GraphIsolation` branches carry no evidence-boundary framing and no wording test — deferred
- [x] [Review][Defer] The ~330-char `Details` prose string in an operator-facing API response has no length or format contract — deferred
- [x] [Review][Defer] No test asserts that ingesting into tenant A leaves another tenant's graph empty (production write-path isolation) — deferred, new scope
- [x] [Review][Defer] A ~500-char shell loop is embedded in a Verification table cell instead of citing its owning spec — deferred
- [x] [Review][Defer] Traversal completeness fields may be omit-when-default on the wire; assert wire presence rather than deserialized defaults — deferred
- [x] [Review][Defer] Deleting `SetupGraphQueryEmpty` removed the throw-stub from 12 tests; a reintroduced `GRAPH.QUERY` would return an unconfigured default in all of them — deferred, one test now pins the command set

## Review Findings — Second Pass (code review 2026-08-12, against `c64e5514`)

Independent second-pass adversarial review run after PR #52 and PR #53 merged. Six layers
(blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor, historical-slice-guard,
story-phase-ledger) plus parent-side independent re-execution. Findings were triaged against the
post-patch worktree `c64e5514`, not the pre-patch slice `0ecdffed..fdc76064`.

Approximately 94 raw findings reduced to 18 live: 3 decision-needed, 15 patch, 0 newly deferred.
The remainder were dismissed as already fixed by the first-pass patches or already recorded on the
deferred list above. Verified green and unchanged: all three Epic AC Verification commands re-run
and confirmed; 145/145 tooling tests pass across `story_review_readiness`, `tenant_isolation_evidence`,
`integration_fast_coverage`, `bmad_customization`, and `story_slice_scope`; `TenantIsolationVerifier.cs`
issues only `GRAPH.LIST` with zero `GRAPH.QUERY`; the remediation-runtime checklist is correctly
recorded as not applicable; `epic-24-context.md` anchors (NFR8, D29, EventStore, banner) are fully
restored.

### Decisions needed — second pass

- [x] [Review][Decision] (D1) RESOLVED 2026-08-12 (Administrator, option 1 — record as a named exclusion; `### File List Exclusions` added to the story and the final ledger row restated to `matched 15/15` + 1 named exclusion). Unaccounted in-scope changed path breaks File List reconciliation — the cumulative set `git diff --name-status 0ecdffed..HEAD` returns 16 paths while `## File List` declares 15. Missing: `tests/tooling/bmad_customization/bmad_customization_test.py`, introduced by `c64e5514` under a different owner (`Story-Key: spec-update-bmad-6-10-1n49-2026-08-04`) with a carried `Scope-Override:` trailer. No `### File List Exclusions` block exists in either artifact, and the `code-review` ledger row still asserts `matched 13/13 ... No exclusions`. Per `story-phase-ledger.md` this is a fail-closed blocker for `done`. Decide: add the path to the File List, or record it as a machine-readable exclusion naming its owning story key and authorizing trailer. [24-6-...md:122,125-143]
- [x] [Review][Decision] (D2) RESOLVED 2026-08-12 (Administrator, option 2 — ratified as an approved multi-checkpoint story; `### Checkpoints` table added with owner, evidence command, review state, and completion state per outcome, and the Slice Proof no longer claims a single outcome). Hidden multi-slice scope — commit `c64e5514` bundles three independently demonstrable outcomes: graph-isolation review hardening, the OpenBao/Dapr actor-proxy CI repair, and the BMAD 6.11 customization-fixture repair owned by another story key. `## Slice Proof` still asserts "One independently demonstrable outcome" and its Excluded list never mentions CI or fixture work. Decide: re-key the two non-graph outcomes to their own numbered stories, or ratify 24.6 as a multi-checkpoint story giving each outcome its own checkpoint row with owner, evidence command, review state, and completion state. [24-6-...md:38-42,123]
- [x] [Review][Decision] (D3) RESOLVED 2026-08-12 (Administrator, option 1 — derived baseline ratified as a human-accepted blocker; the ledger row now names the accepting human and date). The only accepted blocker in the story is self-accepted — the `create-story` adoption row records `Owner: code review` for the derived (not runner-observed) baseline discovery. AC4 and `story-phase-ledger.md` both contemplate human acceptance of a blocker. Decide: ratify the derived baseline as a human-accepted blocker, or re-derive the baseline from a built historical worktree. [24-6-...md:120]

### Patches — second pass

- [x] [Review][Patch] (P1) **APPLIED 2026-08-13** — Added `VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage`. The real-backend test preserves the graph-scoped relationship-ID collision, plants tenant B's edge marker into tenant A through a parameterized `GraphQueryBuilder` update, confirms the foreign marker returns through tenant A's authenticated traversal, and proves `AssertTraversalIsFixtureLocal` throws on the tenant-local edge-marker assertion. The negative control passed 1/1 in 190.569 seconds, the unchanged positive collision method passed 1/1 in 209.076 seconds, and the full owning class passed 7/7 in 214.351 seconds. The original vacuous-empty-collection rationale remains withdrawn: cardinality and completeness assertions already fail closed on empty or degraded traversal. [tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs:96]
- [x] [Review][Patch] (P2) **APPLIED 2026-08-13** (applied — the disclosure is now written into the proof-boundary bullets above) — A first-pass patch is recorded as applied but was not applied — spec:185 is checked off for disclosing that `SeedCollisionGraphAsync` bypasses the production write path, but no such disclosure exists in the spec proof-boundary bullets, the story Slice Proof demonstration boundary, or the `deferred-work.md` entry, which is flipped to `resolved` on the unqualified claim. [spec-24-6-...md:185,95-117]
- [x] [Review][Patch] (P3) **APPLIED 2026-08-13** (resolved — status reverted to `in-progress`, so readiness C1 executes again; the residual defect is tracked as N1 below) — Status advanced to `done` ahead of the ledger, disabling the check that would have caught D1 — the readiness gate prints `C1: status 'done' is outside {in-progress, review}; cumulative-diff comparison skipped`, so no automated surface ever compared the File List to the cumulative set. [24-6-...md:8]
- [x] [Review][Patch] (P4) **APPLIED 2026-08-13** (applied — Results corrected to 58 and the structural-matrix wording restated as a boundary assertion) — Spec Verification Results are one review pass stale — records `54 total` for the server gate where the story records `58 total`, and asserts the structural matrix test proves "exactly three `GRAPH.LIST` calls" although patch 21 deliberately replaced that count assertion with a boundary assertion. [spec-24-6-...md:88-90,107-109]
- [x] [Review][Patch] (P5) **APPLIED 2026-08-13** (applied — `deferred-work.md` Evidence now carries the post-patch measurements) — `deferred-work.md` Evidence field carries superseded totals (233.919s / 241.463s / 54 total) that contradict the story's post-patch measurements. [deferred-work.md:1900]
- [x] [Review][Patch] (P6) **APPLIED 2026-08-13** (applied, with a correction: `12 files, +505/-108` was never stale — it is exact for `0ecdffed..fdc76064`. Only the unreachable SHA and the worktree-form command were defects) — The recorded comparison range is unreachable from merged history — `git merge-base --is-ancestor 63387538 HEAD` fails; the merged equivalent is `fdc76064`. The stated `12 files, +505/-108` is stale (cumulative is `16 files, +750/-111`), and `git diff --name-status 0ecdffed` is worktree-form rather than `0ecdffed..HEAD`. [24-6-...md:122; spec-24-6-...md:150]
- [x] [Review][Patch] (P7) **APPLIED 2026-08-13** (applied — the row is now the canonical `qa-gap-closure`) — `ci-repair` is not a canonical phase name — `story-phase-ledger.md` enumerates exactly `create-story`, `correct-course`, `dev-story`, `qa-gap-closure`, `code-review`. [24-6-...md:123]
- [x] [Review][Patch] (P8) **APPLIED 2026-08-13** (applied — named unit, cumulative delta, and reproducible command added; the `matched N/N` half had already been satisfied by the D1 patch) — The `ci-repair` row omits the named discovery unit, the cumulative story delta, the exact evidence command, and any `matched N/N` File List reconciliation. [24-6-...md:123]
- [x] [Review][Patch] (P9) **APPLIED 2026-08-13** (applied — the blocked command is spelled out and the adoption row reconciles `matched 0/0` at the baseline) — The `create-story` adoption row omits the exact command that could not be run, and neither it nor the `dev-story` row carries `matched N/N` as the policy requires at every phase. [24-6-...md:120-121]
- [x] [Review][Patch] (P10) **APPLIED 2026-08-13** (applied — both real Server.Tests and integration commands recorded) — The `dev-story` row's evidence command is a placeholder (`dotnet exec <assembly> -class <named classes>`) and no command at all is given for the two integration lanes the row moves. [24-6-...md:121]
- [x] [Review][Patch] (P11) **APPLIED 2026-08-13** (applied — anchors corrected (four had materially drifted) and the governance-gate row restated) — The governance-gate evidence row claims readiness "is now substantive", but C1 did not execute; and spec:157 claims "all seven Suggested Review Order anchors (no drift)" while at least three have drifted — `TenantIsolationVerifierTests.cs:335` now lands on `VerifyAsync_SingleTenant_PerformsTargetStructuralChecks` while the bullet describes the `GRAPH.LIST` call-set assertions now at :362. [24-6-...md:99; spec-24-6-...md:157]
- [x] [Review][Patch] (P12) **APPLIED 2026-08-13** (applied — the AC2 redundancy justification now cites `VerifyTenant_WithTwoProvisionedTenants_CoreIsolationChecksShouldPass` and records the ordering claim as attested, not demonstrated. AC2 itself is human-owned and was not edited) — AC2's "removed only after" ordering claim has no falsifiable evidence — only one canonical-gate execution is recorded anywhere and it is labelled post-removal, while removal and evidence landed in a single commit. Separately, the coverage that actually makes the deleted test redundant is `VerifyTenant_WithTwoProvisionedTenants_CoreIsolationChecksShouldPass`, which the AC2 justification never cites. [24-6-...md:25,92]
- [x] [Review][Patch] (P13) **APPLIED 2026-08-13** (applied — `33 patches` corrected to `4 decisions + 29 patches` and the phantom `2 dismissed` removed) — Patch accounting disagrees across artifacts — the story ledger and `sprint-status.yaml` say "33 patches applied" while spec:151 says "4 decision-needed, 29 patch"; the 4 decisions are themselves tagged `[Review][Patch]`, so 33 double-counts them. The same sentence claims "2 dismissed as noise" while zero dismissed items are recorded anywhere. [24-6-...md:122; spec-24-6-...md:151]
- [x] [Review][Patch] (P14) **APPLIED 2026-08-13** (applied — Code Map now records the +38/-24 qa-gap-closure change) — The spec Code Map still labels `AspireIngestionPipelineFixture.cs` "read-only" although the story's cumulative range changes it by +38/-24. [spec-24-6-...md:42]
- [x] [Review][Patch] (P15) **APPLIED 2026-08-13** (applied — the label is retained with its justification recorded; both `do not reopen` phrases in `20-2-...md` guard Story 20.1 scope, not Story 20.2 shape) — The Story 20.2 classification row is labelled `current-narrow-pattern` although `20-2-...md` contains the `do not reopen` trigger phrase that `story-scope-guard.md` treats as an anti-template marker; the row is also an addition beyond the approved proposal's three-row table. Either relabel, or record why 20.2's guards bind Story 20.1's scope rather than 20.2's shape. [24-6-...md:36]

## Review Findings — Third Pass (verification-focused, code review 2026-08-13)

Scope chosen by Administrator: verify the fifteen open second-pass patch findings against the current
worktree rather than re-derive them, re-run every governance gate and Epic AC command independently,
and hunt only for what P1-P15 did not cover. No review layers were launched; all verification was
performed directly by the reviewing agent.

### Independently re-executed (not accepted on the record)

- Combined server gate: **58 total, 0 failed, 0 skipped** (6.650 s pre-patch, 7.896 s post-patch after a
  clean Debug build with 0 warnings / 0 errors). This confirms the story's `58` and refutes the `54`
  this spec previously recorded.
- Owning integration class against the real Aspire/FalkorDB topology:
  **6 total, 0 failed, 0 skipped, 16.008 s**, with live Redis, Dapr sidecar, and actor traffic in the
  run log. This independently corroborates the recorded 17.572 s and closes the question of whether the
  widened lane really exercised the backend.
- `check-story-review-readiness.py --changed-files-file <cumulative>`: exit 0,
  `C1: all 16 changed paths are declared.` / `C6: 2 evidence table(s) carry no unresolved pending row.`
- `check-story-review-readiness.py --story-key <key>` (bare): **exit 1**, see N1.
- `check-story-slice-scope.py`: exit 0. `check-tenant-isolation-evidence.py --changed-files-file`: exit 0.
- Tooling suites: `line_endings` 4, `integration_fast_coverage` 6, `story_review_readiness` 45,
  `tenant_isolation_evidence` 41, `story_slice_scope` 20, `bmad_customization` 33 — 149 total, all OK.
- `CiTestInventoryTests`: **66 total**, 0 failed (see N6).
- All three Epic AC Verification commands re-run; all three verdicts hold (`prd.md:971` carries the
  claim verbatim; three `GRAPH.LIST` and zero `GRAPH.QUERY` in the verifier; all four named canonical
  search tests exist). Epic 23 checklist preservation loop: exit 0.

### Verdicts on the second-pass findings

Thirteen of fifteen confirmed and applied. Two did not survive verification intact: **P1**'s failure
scenario is refuted (the finding survives only as a missing negative control — see its restated entry
above), and **P3** is discharged by the status revert. **P6** was confirmed but overstated: the
`12 files, +505/-108` figure it called stale is exact for the merged range `0ecdffed..fdc76064`.

### New findings — third pass

- [x] [Review][Patch] (N5) **APPLIED** — the AC3 source-level guard was vacuous. `OperationalRunbookSetTests.GraphIsolationEvidenceBoundary_SeparatesStructuralAndContentProof` asserted `falkorCommands.Count.ShouldBeGreaterThan(0)` on **every** `ExecuteAsync("…")` literal in the verifier, then filtered to `GRAPH.`-prefixed commands before `ShouldAllBe`. `TenantIsolationVerifier.cs:452` issues `FT.INFO`, so deleting every `GRAPH.LIST` call left the count above zero and the filtered sequence empty — `ShouldAllBe` then passed vacuously and the guard greenlit the removal of the very thing it guards. Fixed to require the **filtered** GRAPH-prefixed set to be non-empty. Verified by mutation: replacing the three `GRAPH.LIST` literals with a `const` reference makes the repaired guard fail (1 failed); the previous form would have passed. [tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs:415-422]
- [x] [Review][Patch] (N1) **APPLIED** — the Verification table recorded the bare `check-story-review-readiness.py --story-key <key>` invocation as exiting 0. It exits **1** (`C1: the changed set is empty for a governed story`). It exited 0 only while the story read `done`, which skipped C1 entirely. The row now records both forms and their true exits. [24-6-...md Verification table]
- [x] [Review][Patch] (N2) **APPLIED** — the `24.3-GRAPH-CONTENT-EVIDENCE` deferred entry read `Status: resolved` while its owning story had reverted to `in-progress` with findings open. This is the same shape a first-pass patch already repaired once; the second-pass status revert regressed it. Now `carried-forward`, with the promotion condition recorded in its re-open trigger. [deferred-work.md]
- [x] [Review][Patch] (N3) **APPLIED** — checkpoint C1 read `complete 2026-08-12` while its own `Review state` cell named three open findings, and C2 likewise. C1 is now an explicit blocked state with owner, consequence, and reopen trigger per `story-phase-ledger.md`; C2 is genuinely complete now that P7/P8 are applied. [24-6-...md Checkpoints]
- [x] [Review][Patch] (N6) **APPLIED** — the deferred-work schema gate row recorded `65 total` for `CiTestInventoryTests`. The real discovery total is **66**, and `tests/Hexalith.Memories.Cli.Tests` is unchanged across this story's entire range, so 66 was the total throughout; `65` was never measured. Confirmed by re-running the class at HEAD with the artifact edits stashed. [24-6-...md Verification table]
- [x] [Review][Decision] (N4) **RESOLVED 2026-08-13** (Administrator selected the recommended option) — Removed checkpoint C3 from Story 24.6. The BMAD customization-fixture repair remains recorded only under `### File List Exclusions`, with owner `spec-update-bmad-6-10-1n49-2026-08-04` and its `Scope-Override:` provenance. Story 24.6's checkpoint table now tracks only its two owned outcomes. [24-6-...md Checkpoints, File List Exclusions]

### Fail-closed status

P1 and N4 are closed. Nothing found in three passes, the P1 closure, or the N4 ownership resolution
threatens AC1 — the collision fixture proves content-level tenant isolation against a real FalkorDB
backend. The story is ready for final review reconciliation.

## Review Findings — Fourth Pass (build workflow review 2026-08-13)

Three context-free layers reviewed the complete `0ecdffed..HEAD` plus worktree diff: blind hunter,
edge-case hunter, and verification-gap reviewer. The verification-gap reviewer found no gap. The
other layers repeated the already recorded proof boundaries (production write routing, fixture cleanup,
broader edge/depth coverage, wire-presence proof, verifier wording, and shared mock strictness) and the
externally owned submodule/customization changes; those were rejected as known, explicitly bounded, or
outside Story 24.6 rather than duplicated in the deferred ledger.

Applied findings:

- [x] [Review][Decision] N4 — Administrator selected the recommended option: drop externally owned
  checkpoint C3 and retain its path only as the named File List exclusion.
- [x] [Review][Patch] Pin
  `VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage` as its own
  `integration-fast` required method surface so the P1 control cannot silently disappear.
- [x] [Review][Patch] Replace abbreviated verification-table commands with the exact commands that
  produced the recorded graph, canonical-search, verifier, runbook, combined-server, and full-server
  evidence.

Post-patch checks: `integration_fast_coverage` 6/6, `line_endings` 4/4,
`story_review_readiness` 45/45, `tenant_isolation_evidence` 41/41, and `story_slice_scope` 20/20.
The substantive story gates passed for the 16-path story-scoped set (`C1: all 16 changed paths are
declared`, C6 clean, slice scope clean, tenant-isolation evidence clean); `git diff --check` passed.
The implementation subagent independently rechecked the N4/exclusion reconciliation and exact method
pin and found no defect. The real-backend negative-control result remains 1/1 from the implementation
phase; no C# source changed during review.

## Review Findings — Fifth Pass (code review 2026-08-13)

Six context-free adversarial layers (blind hunter, edge-case hunter, verification-gap, acceptance
auditor, historical-slice guard, story-phase-ledger auditor) over the complete `0ecdffed..HEAD`
range at 19 paths, plus independent parent-side re-execution. The user selected the full raw range
rather than the story-scoped 16 paths, so the submodule-exclusion claim was audited rather than
accepted.

### Independently re-executed (not accepted on the record)

- Combined server gate: **58 total, 0 failed, 0 skipped, 8.905 s**. Confirmed the recorded `58`.
- `CiTestInventoryTests`: **66 total, 0 failed**. Confirmed the N6 correction.
- `TenantIsolationIntegrationTests`: **7** `[Fact]` methods at HEAD.
- Tooling suites: `line_endings` 4, `integration_fast_coverage` 6, `story_review_readiness` 45,
  `tenant_isolation_evidence` 41, `story_slice_scope` 20 — all OK.
- `check-story-review-readiness.py --changed-files-file <16-path story set>`: exit 0.
  **`--changed-files-file <raw 19-path set>`: exit 1** (see P1). Bare `--story-key`: exit 1, as recorded.
- `check-story-slice-scope.py`: exit 0. `check-tenant-isolation-evidence.py`: passed.
- All three Epic AC Verification rows re-run and hold: `prd.md:971` carries the claim verbatim;
  three `GRAPH.LIST` at `TenantIsolationVerifier.cs:116,315,358` with zero `GRAPH.QUERY`; all four
  canonical search tests exist at `TenantContextEnforcement:155`, `Semantic:119`, `GraphScoped:118`,
  `Syntactic:108`.
- Test assemblies confirmed newer than every source file, so the 58 is a live measurement rather
  than a stale binary reproducing the recorded number for the wrong reason.
- The remediation-runtime "not applicable" note is independently re-derived and holds: the entire
  production delta is one XML doc comment and one `Details` string.
- N5's repaired source guard is genuinely non-vacuous (`graphCommands.ShouldNotBeEmpty()` runs on the
  filtered GRAPH-prefixed set). The P1 negative control is a real mutation-style control.
- **AC1 holds in substance.** The collision fixture proves content-level tenant isolation against a
  real FalkorDB backend through authenticated per-tenant routes.

### Decisions needed — fifth pass

- [x] [Review][Decision] (F5-D1) **RESOLVED 2026-08-13** (Administrator: record D2 as superseding for Story 24.6 only, and propagate the umbrella note to `epics.md`; 24.7-24.9 stay governed by the original criterion). The resulting work is patch F5-P6 plus a dated note at the proposal's completion criterion, both open below. The approved change proposal named in this story's own
  `approved_change` frontmatter still states "Stories 24.6-24.9 are registered with **one independent
  outcome**" (`sprint-change-proposal-2026-08-04-...md:502`, template at `:194-199`), while D2 ratified
  Story 24.6 as a two-checkpoint umbrella. Decide: formally amend the proposal's completion criterion,
  or record on the proposal that D2 supersedes it for Story 24.6 only.
- [x] [Review][Decision] (F5-D2) **RESOLVED 2026-08-13** (Administrator: option (a), narrow the class summary so the hedge lives only on `CheckGraphIsolationAsync`, leaving the Story 5.3/24.3/24.7-24.9 contract untouched). The `"pre-existing"` label on the deferred bullet is corrected in the same change. Open as a patch below. The verifier class-level XML doc re-characterization
  (`TenantIsolationVerifier.cs:18-19`) is introduced **by this diff** yet is deferred as
  "pre-existing"; its new wording ("check-specific structural and **tenant-marker** diagnostics")
  pre-characterizes the marker checks owned by Stories 24.7-24.9, which this story's Slice Proof
  explicitly excludes, and contradicts `5-3-tenant-isolation-verification.md:180` which still reads
  "confirms architectural guarantees hold". Decide: (a) narrow the class summary so the hedge lives
  only on `CheckGraphIsolationAsync`, or (b) ratify the whole-verifier re-characterization as owned by
  24.6, which then requires updating `5-3-...:180` and pinning one wording with a test. Either way the
  "pre-existing" label is factually wrong and is corrected.
- [x] [Review][Decision] (F5-D3) **RESOLVED 2026-08-13** (Administrator: re-run the owning class at HEAD and restate, superseding every earlier figure; if the Aspire/FalkorDB topology is unavailable the item converts to a recorded blocker with owner, consequence, and reopen trigger). Open as a patch below. Recorded durations for the same class are mutually inconsistent:
  the third-pass ledger row and `deferred-work.md:1900` record `TenantIsolationIntegrationTests` at
  **16.008 s / 17.572 s** for six methods, while post-P1 rows record **190.569 s** and **209.076 s**
  for *single* methods of that class and **214.351 s** for all seven. Each `dotnet exec` brings up its
  own Aspire topology, so a 16 s full-class run is hard to reconcile with a 209 s single-method run —
  and the third pass used the 16.008 s figure specifically to "close the question of whether the
  widened lane really exercised the backend". Decide which runs are authoritative, or re-run and
  restate.
- [x] [Review][Decision] (F5-D4) **RESOLVED 2026-08-13** (Administrator: split the obligation explicitly - the runbooks discharge AC3's command obligation, the verifier discharges the structural-only label and method citation; no API string growth). Record the reading rather than leaving it implied. Open as a patch below. AC3 requires that "verifier **and** operator documentation ... cite
  the focused integration **command**". The runbooks cite the command; the verifier's `Details` cites
  only a method name, and lengthening that operator-facing API string conflicts with the existing
  deferred item recording it as an uncontracted ~330-char prose blob. Decide: extend the `Details`
  citation, or record that the runbooks discharge AC3's command obligation and the verifier discharges
  the label obligation.

### Patches — fifth pass

- [x] [Review][Patch] (F5-P1) **[high]** Three in-scope changed paths are exempted by prose only.
  `references/Hexalith.Builds`, `references/Hexalith.EventStore`, `references/Hexalith.FrontComposer`
  are excluded in File List prose and two ledger cells, but `### File List Exclusions` holds exactly
  one bullet. `story-phase-ledger.md:118-131` is explicit that prose "does not exempt a path from the
  executable gate". Re-run independently: the raw 19-path set exits **1** with three `C1: ... changed
  but is not in the File List` violations, while the same run accepts `bmad_customization_test.py` —
  proving the machine-readable mechanism works and simply was not used. Every recorded "readiness
  passed" in this story was produced against a hand-curated 16-path input. Add three exclusion bullets
  with path, named owner, and reason, then re-record readiness against the raw set.
  [24-6-...md:163,181-183]
- [x] [Review][Patch] (F5-P2) **APPLIED 2026-08-13** — lifecycle surfaces now carry their
  phase-correct review states: story `review`, `sprint-status.yaml` `review`, `epics.md:4598`
  `in-progress`, and spec frontmatter `status: 'in-review'`; the canonical spec retains its completed
  review history at `review_loop_iteration: 5`. The separate fifth-pass closure spec remains
  `status: 'in-review'` with `review_loop_iteration: 0` until its own review begins.
  [epics.md:4598; spec:5-6]
- [x] [Review][Patch] (F5-P3) `deferred-work.md:1900` `Evidence:` is a phase stale — records the owning
  class at **6 total / 17.572 s** and the collision method at 175.204 s, superseded by 7/7 in 214.351 s
  and 1/1 in 209.076 s. It never names the P1 negative control, its `Re-open trigger:` protects only the
  positive method (so deleting the control trips nothing), and its status rationale still reads "Story
  24.6 returned to `in-progress`", a status the story no longer holds. Same shape as second-pass P5,
  regressed by the P1 closure. [deferred-work.md:1900-1901]
- [x] [Review][Patch] (F5-P4) The eleven new deferred entries appended by the first pass carry **none**
  of the required schema fields the same file documents at `:11-29` (`ID:`, `Status:`, `Source story:`,
  `Target artifact:`, `Re-open trigger:`, and one of `Evidence:`/`Rationale:`). They are bare prose
  bullets — unreferenceable by ID and invisible to the schema gate. The "legacy prose entries remain
  valid" clause covers pre-existing entries, not new ones. [deferred-work.md:3034+]
- [x] [Review][Patch] (F5-P5) Checkpoint C2's `Evidence command / artifact` cell contains only results
  ("Restart regression 1/1 passing in 2.5443 min; ..."), no command and no artifact — while
  `story-scope-guard.md` permits the umbrella exemption *only when* every checkpoint has one. C2 also has
  no row in the `## Verification` table. The reproducible invocation already exists at ledger row `:155`;
  lift it into the cell, add the PR #53 CI run as the artifact, and add a C2 verification row.
  [24-6-...md:58,117-133]
- [x] [Review][Patch] (F5-P6) The D2 umbrella ratification lives only in the story file. `epics.md:4597`
  changed by exactly one line (`backlog` -> `in-progress`) and carries no umbrella note; the repo's own
  precedent is `epics.md:5381,5395` (Story 31.1). At both surfaces the policy names as binding, Story
  24.6 still reads as a one-outcome story. [epics.md:4597]
- [x] [Review][Patch] (F5-P7) The final `code-review` ledger row omits four of the five required
  `Test count` elements — no cumulative story delta, no per-lane before/after totals, no named unit
  bound to each lane, and **no evidence command at all**. Every earlier row carries all five. This is
  the identical defect second-pass P8 recorded against the then-`ci-repair` row. [24-6-...md:159]
- [x] [Review][Patch] (F5-P8) The proof-method citation is unbound. The method name appears at seven
  sites; the two that guard it (`OperationalRunbookSetTests.cs:375`, `TenantIsolationVerifierTests.cs:381`)
  compare the verifier/runbook text to **string literals declared inside the tests**. Renaming the test
  method and updating `integration-fast-required-surfaces.txt` — the only edit CI forces — leaves both
  guards green while the operator-facing verify response and both runbooks instruct operators to run a
  `-method` invocation that resolves to no test. Derive the literal by parsing the manifest in
  `OperationalRunbookSetTests` and reuse it in the verifier assertion.
- [x] [Review][Patch] (F5-P9) Two new **required** `integration-fast` method surfaces were pinned with
  no lane evidence. The owning class carries only `[Trait("Category", "Integration")]` — not
  `IntegrationSlow` — so both methods, measured locally at 190.569 s and 209.076 s against real
  FalkorDB, now execute in CI's required fast lane (`ci.yml:429`). The only recorded post-patch evidence
  is `integration_fast_coverage` 6/6, which exercises the verifier script against synthetic TRX
  fixtures, not this manifest against a real lane result. Cite a green integration-fast run at HEAD or
  record an accepted blocker with owner, consequence, and reopen trigger.
- [x] [Review][Patch] (F5-P10) AC3's operator-observable output is pinned only by mocks. The `Details`
  string returned over `POST /api/v1/tenants/{tenantId}/verify` is asserted solely in the NSubstitute-mocked
  `TenantIsolationVerifierTests`, while the real-backend `VerifyTenant_WithTwoProvisionedTenants_CoreIsolationChecksShouldPass`
  already POSTs that endpoint and asserts nothing about `Details`. For a story whose thesis is that
  internal signals must not be mistaken for observable proof, AC3 closes on the shape it exists to
  forbid. Add the assertion to the existing real-backend test — no new method, no new lane.
- [x] [Review][Patch] (F5-P11) The P1 closure is partial and undisclosed. The negative control plants
  only `edgeMarkerB` and pins the thrown message to "tenant-local edge marker", exercising one of the
  ~15 assertions in `AssertTraversalIsFixtureLocal`. The four node-marker assertions — which carry
  NFR8's actual "zero tenant-B **nodes**" claim — have no failure-sensitivity control. Checkpoint C1
  reads an unqualified `complete` and the spec reads "P1 and N4 are closed". Disclose the boundary;
  a second control planting `nodeMarkerB` is the stronger optional fix. Related: the control is listed
  under **Cross-Tenant Negative Evidence -> Tests** although it never crosses tenants — it writes a
  literal into tenant A's own edge, making it assertion-sensitivity evidence, not cross-tenant evidence.
  [TenantIsolationIntegrationTests.cs:96-146]
- [x] [Review][Patch] (F5-P12) The repaired AC3 source guard still has escape hatches: the regex matches
  only `ExecuteAsync("<literal>")` in one file, and the only prohibition is the literal `GRAPH.QUERY`.
  A content read added as `GRAPH.RO_QUERY`, `GRAPH.EXPLAIN`, or `GRAPH.PROFILE`, issued through a
  `const`/interpolation, via sync `Execute`, or from another partial file, passes both assertions.
  Reject any `GRAPH.` command other than `GRAPH.LIST`, scan every `TenantIsolationVerifier*.cs`, and
  assert the full `ReceivedCalls()` surface rather than only calls named `ExecuteAsync`.
  [OperationalRunbookSetTests.cs:410-423; TenantIsolationVerifierTests.cs:387-394]
- [x] [Review][Patch] (F5-P13) `InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars`
  never asserts the sidecar endpoint actually rotated. `ReconnectPrimaryDaprClients` is called only when
  `currentDaprEndpoint != DaprSidecarHttpEndpoint`, so if the sidecar returns on the same port the
  reconnect never runs and the new actor call succeeds against the original factory — green, with the
  repair unexercised. Capture the endpoint before and after and assert it changed.
  [OpenBaoTopologyIntegrationTests.cs:148-156; AspireIngestionPipelineFixture.cs:642]
- [x] [Review][Patch] (F5-P14) D2's second half was never applied. The Slice Proof's **Demonstration
  boundary** still describes only the graph outcome and the **Excluded** list is unchanged from the
  pre-D2 single-outcome text — it never mentions CI or fixture work. C2 has neither a demonstration
  boundary nor exclusions. [24-6-...md:49-51]
- [x] [Review][Patch] (F5-P15) No `Historical Context Classification` row for Story 29.1, which owns
  both fixture files C2 modifies (`29-1-...md:333,340`) and whose own review created the restart
  regression this story expands (`29-1-...md:104`). `historical-reference-only` is the correct label —
  `29-1-...md` carries none of the policy's anti-template marker phrases. [24-6-...md:31-36]
- [x] [Review][Patch] (F5-P16) `VerifyTenant_WithTwoProvisionedTenants_CoreIsolationChecksShouldPass`
  is the test the AC2 redundancy justification actually rests on — the third pass established that the
  deleted test's *name* was never the real coverage — yet it is the one method not pinned in
  `integration-fast-required-surfaces.txt`. Renaming or skipping it silently removes AC2's stated
  coverage while the lane stays green. [tools/integration-fast-required-surfaces.txt]
- [x] [Review][Patch] (F5-P17) The spec now carries **two** `## Suggested Review Order` H2 sections
  (`:157` and `:382`) with divergent anchors; the fourth pass appended a new one instead of updating
  the third pass's corrected one. A top-down reader — and any heading lookup, the pattern this repo's
  own `MarkdownContractDocument.GetSection` uses — takes the stale first. [spec:157]
- [x] [Review][Patch] (F5-P18) Fourth-pass anchor drift: "CI now requires **both** positive and
  planted-leak graph methods" cites `integration-fast-required-surfaces.txt:15`, which is only the
  positive entry; the negative control is line **16**. [spec:422-423]
- [x] [Review][Patch] (F5-P19) The "Runbook evidence-boundary guard (AC3 docs)" verification row is
  dated `passed 2026-08-12`, but `OperationalRunbookSetTests.cs` was last changed **2026-08-13** by the
  N5 repair, which rewrote the assertions inside exactly that row's subject test. The standalone
  measurement predates the change it is cited to cover. [24-6-...md:127]
- [x] [Review][Patch] (F5-P20) Checkpoint C1's `Review state` reads "implementation closure ready for
  review" while its `Completion state` reads "complete 2026-08-13". Dated, so C6 passes at `review`;
  under `done` the cell asserts the checkpoint's own review was never performed — the false-record shape
  N3 repaired one pass earlier. [24-6-...md:57]
- [x] [Review][Patch] (F5-P21) `docs/operations/route-surface.md` closes the new section with two
  consecutive blank lines before `## Pub/sub event-intake operation surface`; the paired insertion in
  `tenant-onboarding-offboarding.md` closes with one. The two sections are maintained as near-duplicates
  and pinned together by `OperationalRunbookSetTests`. [docs/operations/route-surface.md:108-109]

### Deferred — fifth pass

- [x] [Review][Defer] The first-pass patch "strengthen **and relocate** the source-text guard" was only
  half-applied — N5 strengthened it, but the verifier source assertion still lives in the runbook/deployment
  doc-contract class, so a verifier regression is reported by a runbook test — deferred, pre-existing shape
- [x] [Review][Defer] `ReconnectPrimaryDaprClients` disposes `_actorHttpMessageHandler` and nulls the
  factory *before* installing replacements, so a proxy handed out before the rotation faults with
  `ObjectDisposedException`; not currently reachable because the collection runs sequentially — deferred
- [x] [Review][Defer] The reconnect fires only when the endpoint changes, so a sidecar restarting on the
  same port keeps pooled connections to the killed process — deferred
- [x] [Review][Defer] `AssertTraversalIsFixtureLocal` dereferences `Nodes`/`Edges`/`GapMarkers` without
  null guards, yielding a `NullReferenceException` instead of an assertion naming the lost field — deferred
- [x] [Review][Defer] No cancellation-token coverage on `VerifyAsync`; the graph check's cancellation
  behaviour is unpinned — deferred
- [x] [Review][Defer] No `/traverse` denial rows for invalid or out-of-range `depth`, where a 400 could
  pre-empt the 403 — deferred, beyond AC1
- [x] [Review][Defer] `var actorConfig` is dereferenced in the restart regression with no null guard, and
  the assertion silently depends on the `OpenBaoRecoveryTenantId` tenant having a seeded embedding
  config — deferred

## Review Findings — Sixth Pass (closure review 2026-08-13)

Adversarial closure review over the uncommitted fifth-pass closure delta (`git diff HEAD`, 15 files,
+476/-154, 1103 lines), scope chosen by the Administrator over the cumulative 24-path range because
the fifth pass already reviewed `0ecdffed..HEAD` in full. `HEAD` (`3e92ca36`) has a tree byte-identical
to `1d2862f4` — the two `/pushall` merges re-landed work already on `main` — so this working tree **is**
the closure delta named by `spec-24-6-fifth-pass-action-item-closure.md`. Six context-free layers
(blind hunter, edge-case hunter, verification-gap, acceptance auditor, historical-slice guard,
story-phase-ledger auditor) plus independent parent-side re-execution. **The review was not chunked:**
the complete 1103-line diff was reviewed in this single invocation, so no chunk remains outstanding.

**Independently re-executed at the current worktree, not accepted on the record:** three-class server
gate **58 total, 0 failed, 0 skipped**; `CiTestInventoryTests` **66/66**; tooling suites **4 / 6 / 45 /
41 / 20** all OK; manifest **19** non-comment entries; `verify-integration-fast-coverage.py` exit 0
with all 19 required surfaces satisfied; TRX `total="329" passed="321" failed="0"`; readiness,
slice-scope, and tenant-isolation-evidence gates exit 0 against the true 24-path union;
`git diff --check` clean; sprint-status parses as YAML. Every one of those figures matched the record.

**Refuted hypothesis, recorded so it is not re-raised:** the integration assemblies (Debug 14:12:16,
Release 14:19:59) predate the sources' `15:08:42` mtime, which suggested the real-backend evidence was
stale. An ASCII `strings` probe appeared to confirm it. That probe was wrong — .NET stores literals as
UTF-16. Re-probed with `strings -el` plus positive controls, both assemblies **do** contain
`Structural database-existence evidence only` and `the restart regression must rotate the primary Dapr
endpoint before proving actor recovery.` The later mtime is a line-ending normalization touch, not a
content edit. **The 7/7, 1/1 restart, and 321-pass lane results are current, not stale.**

**AC1 continues to hold in substance:** the collision fixture proves content-level tenant isolation
against a real FalkorDB backend through authenticated per-tenant routes. The defects below are in the
AC3 guard mechanism and in the evidence/status accounting, not in the content-isolation proof.

**Seventh-pass disposition (2026-08-13):** all 26 patch items below were applied and independently
verified. Three required context-free layers reviewed the complete diff. Their live findings converged
on the source/received-call guards, raw-union accounting, status/evidence coherence, and one fixture
allocation-failure leak; no intent gap or bad-spec loopback was found. The node-marker mutation gap
and FalkorDB timeout result-shaping remain deferred, while repeated pre-existing boundaries retain
their existing deferred homes rather than being duplicated.

### Decisions needed — sixth pass

- [x] [Review][Decision] (F6-D1) **RESOLVED 2026-08-13** (Administrator: option (a) — the ratified C1 boundary is edge-only as recorded, so C1 remains `complete`. The resulting work is new patch F6-P26 plus F6-P19, both open below and left as action items.) C1 reads `complete` while carving out the mutation-sensitivity boundary for the assertions that carry AC1's own claim. `24-6-...md:59` records "node-marker mutation sensitivity remains outside the completed boundary", and `:122-129` states the four node-marker assertions have no equivalent mutation control. But AC1 (`:24`) and PRD NFR8 (`prd.md:971`, re-derived this pass) both state the claim in terms of **nodes** — "verify zero nodes from tenant B appear even if edge IDs collide". Meanwhile the authoritative C1 exclusions list at `:51` names six exclusions and does **not** include node-marker mutation sensitivity, so the boundary is disclosed in one cell and contradicted by omission in the list that governs it. Decide: **(a)** the ratified C1 boundary is edge-only as recorded — then add node-marker mutation sensitivity to the `:51` exclusions and open a structured deferred entry (F6-P19); or **(b)** node-marker failure-sensitivity is inside C1's ratified boundary — then C1 cannot read `complete`, and a node-marker mutation control is required before `done`. This is a scope call on the ratified checkpoint, not a record repair.

### Patches — sixth pass

- [x] [Review][Patch] (F6-P1) **[high]** The recorded raw-union generation command is index-blind and does not reproduce its own recorded result [`24-6-graph-content-level-tenant-isolation-evidence.md:149`, `:181`, `:185`; `spec-24-6-fifth-pass-action-item-closure.md:84`, `:107`] — every one of the 15 changes is **staged**, so `git diff --name-only` (index→worktree) returns 0 paths and `git ls-files --others` returns 0. Run verbatim, the recorded command yields **22** paths and readiness reports `C1: all 22 changed paths are declared.` exit 0 — not the recorded 24. The two silently dropped paths are this closure's own newest artifacts: `spec-24-6-fifth-pass-action-item-closure.md` (staged add) and `sprint-change-proposal-2026-08-04-...md` (staged modify). Substituting `git diff --name-only HEAD` yields exactly 24 and readiness reports `C1: all 24 changed paths are declared.` exit 0. **The 24-path scope claim is true; the command attesting it is not**, and as written it would let any staged, undeclared path escape the gate while still exiting 0 — the same "a curated input is not a reconciliation" defect F5-P1 was raised to cure, reintroduced by the command itself. Fix: replace `git diff --name-only` with `git diff --name-only HEAD` in all four locations and re-record the observed count and C1 line.
- [x] [Review][Patch] (F6-P2) **[high]** The AC3 source guard has regressed to the vacuous shape N5 repaired one pass earlier [`OperationalRunbookSetTests.cs:424-442`] — N5 replaced a count of every `ExecuteAsync` literal with a filter over `GRAPH.`-prefixed **call-site literals**, precisely so that deleting the last `GRAPH.LIST` call could not leave the guard green. This diff replaces that with `Regex.Matches(verifierSource, @"\bGRAPH\.[A-Z][A-Z0-9_.]*\b", IgnoreCase)` over the **joined file text**, which matches prose. `TenantIsolationVerifier.cs` carries `GRAPH.LIST` in a comment (`:114`), a failure message (`:324`) and the `Details` string (`:339`). Simulated by deleting all three real `ExecuteAsync("GRAPH.LIST")` calls: tokens still found `['GRAPH.LIST']`, `ShouldNotBeEmpty()` PASS, `ShouldAllBe(== "GRAPH.LIST")` PASS — **the guard is GREEN with zero real GRAPH.LIST calls**. The `verifierSource.ShouldNotContain("GRAPH.QUERY")` line was also deleted in the same hunk. Fix: match command literals at the call site (or strip comments and string literals before tokenizing) so `ShouldNotBeEmpty()` is non-vacuous again.
- [x] [Review][Patch] (F6-P3) **[high]** The received-call assertion no longer bounds non-`GRAPH.` commands, and its new comment overclaims [`TenantIsolationVerifierTests.cs:386-395`] — the pre-diff form collected every `ExecuteAsync` first argument on the FalkorDB mock and required each to equal `GRAPH.LIST`. The new form applies `.Where(command => command.StartsWith("GRAPH.", OrdinalIgnoreCase))` **before** the equality check, so a tenant-scoped content read that is not a `GRAPH.` command — `ExecuteAsync("KEYS", $"{tenantId}:*")`, `SCAN`, `HGETALL` — is dropped from the set entirely and both this guard and the source guard stay green. The pre-diff assertion failed on exactly that change. Separately, the new comment claims the rewrite ensures "a non-first command argument cannot evade the structural-only boundary"; `IDatabase.ExecuteAsync(String, Object[])` takes a **params array**, so `GetArguments()` returns `[command, object[] args]` and `.OfType<string>()` never flattens `args` — a command placed in the params array is still invisible. Fix: assert over the unfiltered received-string set and use the `GRAPH.` filter only for the non-empty check; flatten the params array; correct the comment.
- [x] [Review][Patch] (F6-P4) **[high]** The companion closure spec declares `status: 'done'` with `review_loop_iteration: 0` [`spec-24-6-fifth-pass-action-item-closure.md:5-6`] — contradicting four records in the same change, including its own applied F5-P2 text at `spec-24-6-...md:482-483` ("The separate fifth-pass closure spec **remains `status: 'in-review'`** with `review_loop_iteration: 0` until its own review begins"), its Spec Change Log ("submitted the closure for review"), `sprint-status.yaml:426` ("Closure review remains active"), and the story's own `review`. A spec at `done` with zero review iterations asserts a review that never ran. Fix: restate to `in-review` (see F6-P15 on the vocabulary).
- [x] [Review][Patch] (F6-P5) **[high]** `24.3-GRAPH-CONTENT-EVIDENCE` promoted to `Status: resolved` while its owning story is only at `review`, with the promotion rule deleted rather than satisfied [`deferred-work.md:1891-1893`] — the removed sentence read "Status is `carried-forward` rather than `resolved` because the owning Story 24.6 returned to `in-progress`; **it moves to `resolved` when Story 24.6 reaches `done`**." Story 24.6 is `review` in this very change, and the closure ledger row itself says "Story closure remains in review". Third recurrence: the first-pass patch and third-pass N2 each repaired it before. `CiTestInventoryTests` cannot catch it (66/66 green — it checks only vocabulary and `Evidence:` presence). Fix: restore `carried-forward` with its promotion condition until Story 24.6 reaches `done`.
- [x] [Review][Patch] (F6-P6) **[medium]** `epics.md` still records Story 24.6 as `in-progress` [`epics.md:4599`] while the story file, `sprint-status.yaml:426`, and the spec all read `review`/`in-review`. The same change edited `epics.md` (adding the umbrella note two lines below) without updating the Status line, so the closure spec's AC4 requirement that "epic/spec/story/sprint status … agree without stale claims" fails on the epic surface.
- [x] [Review][Patch] (F6-P7) **[medium]** The umbrella exception is attributed to the wrong decision in two planning artifacts [`epics.md:4602`; `sprint-change-proposal-2026-08-04-...md:159-163`] — both read "Decision D2 from the fifth-pass closure review". The umbrella was ratified by **second-pass D2** on 2026-08-12 (`spec-24-6-...md:260`, "option 2 — ratified as an approved multi-checkpoint story"); the fifth pass's own **F5-D2** is the verifier class-contract decision (`:443`), and **F5-D1** (`:438`) is what authorized propagating the note. `deferred-work.md` entry `24.6-CR-W5` uses "Fifth-pass Decision D2" correctly for the verifier decision, so the same label now denotes two different decisions across the governance record. This is the L14 citation-drift class. Fix: attribute the umbrella to second-pass D2 (2026-08-12), propagated per F5-D1.
- [x] [Review][Patch] (F6-P8) **[medium]** The superseded criterion still stands at the proposal's success criteria [`sprint-change-proposal-2026-08-04-...md:507`] — "Stories 24.6-24.9 are registered with one independent outcome …". F5-P6 added the supersession blockquote at `:159-163` inside the Story 24.6 narrative but not at the criterion it supersedes, so the authoritative success-criteria section still reads Story 24.6 as a one-outcome story. The §2.2 sequencing row at `:69` carries the same reading.
- [x] [Review][Patch] (F6-P9) **[medium]** The Epic 23 checklist row records a pass for a period in which the gate was red, and was not re-dated after this diff restored it [`24-6-...md:151`] — re-derived per commit, the `## Review Checklist — Epic 23 Ingestion Invariants` heading in `epic-24-context.md` is present at `c64e5514` and `36e1c551`, and **absent at `cb8e960f`, `1d2862f4`, and `HEAD`** (lost inside this story's own range). The recorded loop exits **1** at HEAD. This diff restores the section, so the gate now passes — but the row still reads `Exit 0, re-confirmed after the review reverted the epic-24 context regeneration | passed 2026-08-12`, and the closure spec's command list omits the Epic 23 command entirely.
- [x] [Review][Patch] (F6-P10) **[medium]** Checkpoint C2 cites a CI artifact that predates the assertion it is offered to prove [`24-6-...md:60`, `:144`] — the `[PR #53 integration-fast CI run]` link resolves to work merged as `c64e5514` (2026-08-12), while the endpoint-rotation assertion is added in this 2026-08-13 diff. `git log -S 'daprEndpointBeforeRestart'` returns **no commit**: the assertion exists only in the uncommitted worktree, so that run cannot have executed it. A valid at-HEAD artifact does exist — the Release integration-fast lane whose TRX satisfies the new `openbao-restart-actor-recovery` required surface. Fix: cite the at-HEAD artifact, or mark the PR #53 link as historical.
- [x] [Review][Patch] (F6-P11) **[medium]** Two mutually exclusive "final" durations are recorded for the same authoritative 58/58 server gate — **9.978 s** "after the final review patch and a clean Debug build" [`24-6-...md:146`, `:181`; closure spec `:99`] versus **6.885 s** "after a clean Debug build" [`deferred-work.md:1899`; `spec-24-6-...md:161`]. Both are described as post-patch. This is the mutually-inconsistent-duration defect F5-D3 was raised to cure, reintroduced by the patch set that claims to close it. (Independent re-runs this pass: 17.375 s and, from a second layer, 9.764 s — count identical at 58/58, so only the recorded durations disagree.)
- [x] [Review][Patch] (F6-P12) **[medium]** The bare `--story-key` readiness invocation and its exit-1 disclosure were deleted from the Verification table — `story-phase-ledger.md:172-177` requires recording "the exact invocation and its final line", and third-pass finding N1 existed precisely to keep the bare form's failure disclosed. `grep` now finds **zero** occurrences of it in the story. Re-run this pass: `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence` exits **1** with `C1: the changed set is empty for a governed story. An empty set must fail closed rather than pass vacuously.` Fix: restore a row recording both invocation forms with their true exit codes.
- [x] [Review][Patch] (F6-P13) **[medium]** The `dev-story` ledger row asserts a declared path is out of scope [`24-6-...md:173`] — it states `epic-24-context.md` "was reverted by the first-pass code review and so is **absent from the cumulative set at HEAD**". `git diff --numstat 0ecdffed..HEAD -- _bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md` returns `24 53`: the path **is** in the cumulative set, **is** declared at `## File List` (`:189`), and is modified again by this diff (+13, the Epic 23 restoration). A top-down reader is told a declared, in-scope path is not in scope.
- [x] [Review][Patch] (F6-P14) **[medium]** Both checkpoint `Review state` cells pre-certify a review that had not run when they were written [`24-6-...md:59`, `:60`] — both now read "reviewed 2026-08-13 (fifth-pass closure…)", but the same diff's own fifth-pass ledger row records that phase repaired nothing ("no source, test, or governance defect was repaired this phase", `matched 16/19 — not reconciled`), and every substantive change here (D2 verifier restore, F5-P8/P10/P12/P13/P16) post-dates the review the cells name. The closure was "submitted for review" — this one. Fix: restate to the true state, or let the appended sixth-pass `code-review` ledger row re-date them.
- [x] [Review][Patch] (F6-P15) **[medium]** Spec status `'in-review'` is outside the repository's closed status vocabulary [`spec-24-6-...md:5`] — `tools/check-story-review-readiness.py:83` defines `VALID_STATUSES = ("backlog", "ready-for-dev", "in-progress", "review", "done")` and C3 fails any other value. `in-review` is the only such value across the implementation-artifact specs (27 use `'done'`, 9 `'ready-for-dev'`, 1 `review`). It escapes C3 only because readiness no-ops on spec artifacts that carry no ledger. Fix: use `review`.
- [x] [Review][Patch] (F6-P16) **[medium]** The "Verifier structural-only boundary (AC3)" row is still dated `passed 2026-08-12` although its subject file was rewritten on 2026-08-13 by this diff [`24-6-...md:142`] — `TenantIsolationVerifierTests.cs:381` (manifest-bound citation) and `:386-395` (received-call rewrite) both changed. The adjacent runbook row at `:143` was correctly moved to `passed 2026-08-13`; this one was not. Same F5-P19 "measurement predates the change it covers" shape.
- [x] [Review][Patch] (F6-P17) **[medium]** The verifier source scan is narrower than the comment describing it [`OperationalRunbookSetTests.cs:424-430`] — the comment says "Scan every verifier source file recursively", but `Directory.GetFiles(ResolveRepoPath("src","Hexalith.Memories.Server","Tenants"), "TenantIsolationVerifier*.cs", AllDirectories)` is rooted at one directory and one filename prefix while `TenantIsolationVerifier` is declared `partial`. A part added under any other folder, or a differently named helper, escapes the guard entirely. Only one such file exists today, so this is latent — but it compounds F6-P2. Fix: discover files by `partial class TenantIsolationVerifier` declaration across the Server project, or assert the discovered set matches the declaration sites.
- [x] [Review][Patch] (F6-P18) **[medium]** Epic AC Verification row 2 carries stale line anchors after this diff moved them [`24-6-...md:112`] — the row records "three `GRAPH.LIST` calls (lines 116, 315, 358), zero `GRAPH.QUERY`". Re-run this pass (the row's subject file is touched by the reviewed diff, so `epic-ac-verification.md:146-147` requires re-derivation): the calls are now at **116, 317, 360**, shifted by the two-line comment inserted at `:305-306`. The **verdict holds** — three `GRAPH.LIST`, zero `GRAPH.QUERY` — only the anchors are stale. Rows 1 and 3 re-derived exactly as recorded (`prd.md:971`; `TenantContextEnforcement:155`, `Semantic:119`, `Syntactic:108`, `GraphScoped:118`).
- [x] [Review][Patch] (F6-P19) **[low]** The newly disclosed node-marker mutation gap has no structured deferred entry — the story and `deferred-work.md:1899` acknowledge in prose that the control "does not mutation-test the node-marker assertions", but no entry with `ID:`/`Status:`/`Re-open trigger:` was created, in the very change that converted eleven other residual risks into exactly that form. Contingent on F6-D1 option (a).
- [x] [Review][Patch] (F6-P26) **[medium]** The C1 exclusions list does not name the boundary C1's completion cell carves out [`24-6-...md:51`] — resolved by F6-D1 option (a): the ratified C1 boundary is edge-only, so node-marker mutation sensitivity must be stated in the authoritative exclusions list at `:51` alongside the six existing exclusions, not only in the completion cell at `:59`. Until it is, the list that governs the ratified boundary contradicts the cell that discloses it.
- [x] [Review][Patch] (F6-P20) **[low]** Deferred entry `24.6-CR-W8` names a `Target artifact:` that does not exist — `tests/Hexalith.Memories.IntegrationTests/Ingestion/IngestionPipelineIntegrationTests.cs`. The repository's ingestion class is `IngestionPipelineTests.cs` (the name also used in the required-surfaces manifest). The schema gate does not check path existence, so the re-open trigger points at nothing.
- [x] [Review][Patch] (F6-P21) **[low]** Deferred entry `24.6-CR-W1` places two paths in the single-valued `Target artifact:` field, which `deferred-work.md:21-23` defines as "the repository-relative path … the entry targets".
- [x] [Review][Patch] (F6-P22) **[low]** The F5-P18 anchor repair was computed against the pre-insertion manifest [`spec-24-6-...md:398-400`] — the bullet "CI now requires both positive and planted-leak graph methods" cites `integration-fast-required-surfaces.txt:16` and `:17`. Re-derived: line **16** is `tenant-isolation-core-verifier` (a third pin added by this same diff), line **17** is `graph-content-isolation` (positive), line **18** is `graph-content-isolation-assertion-sensitivity` (planted-leak). Neither cited line is the planted-leak entry. Should be `:17` and `:18`.
- [x] [Review][Patch] (F6-P23) **[low]** Two closure-spec review-order anchors are off target [`spec-24-6-fifth-pass-action-item-closure.md:128`, `:142`] — `TenantIsolationVerifierTests.cs:383` is a **blank line** (the described received-call inspection begins at `:384-386`), and `deferred-work.md:3037` lands mid-intro-paragraph rather than on the `## Deferred from: …(2026-08-12)` heading at `:3034`. The other eight anchors in that section resolve exactly.
- [x] [Review][Patch] (F6-P24) **[low]** The D4 paragraph was inserted between a sentence and the list it introduces [`24-6-...md:64-74`] — "…the redundant all-axis test was removed after these canonical search negatives were cited and passed:" is now followed by four lines of unrelated AC3 obligation text before the four bullets it introduces.
- [x] [Review][Patch] (F6-P25) **[low]** Dev Notes retain a superseded readiness statement [`24-6-...md:98`] — "The real-backend collision and canonical search lanes executed successfully on 2026-08-12; the story is ready for review", left beside the 2026-08-13 authoritative evidence that the same document declares supersedes it.

### Deferred — sixth pass

- [x] [Review][Defer] (F6-W1) The HTTP-visible AC3 assertion hard-codes the proof-method literal that F5-P8 unbound elsewhere [`TenantIsolationIntegrationTests.cs:69-71`] — the two Server.Tests guards now derive the citation from the required-surface manifest via `OperationalRunbookSetTests.GraphContentProofCitation`, but the integration test cannot reach that `internal` member across assemblies, so the literal is maintained in three places and a manifest-driven rename surfaces only after the ~21-minute integration lane. Fail-closed, so duplication rather than an escape hatch — deferred
- [x] [Review][Defer] (F6-W2) `24.6-CR-W5` was closed without addressing the original finding's second half — "no test pins either wording" — so the restored class-level XML summary has no detector and the entry's own re-open trigger cannot fire [`TenantIsolationVerifier.cs:18-19`] — deferred
- [x] [Review][Defer] (F6-W3) `result.Checks.Single(check => check.CheckName == "GraphIsolation")` throws a bare `InvalidOperationException` rather than a diagnosable assertion when the check is absent or duplicated [`TenantIsolationIntegrationTests.cs:65`] — deferred

### Dismissed — sixth pass (recorded so they are not re-raised)

- The new `ShouldNotBe(daprEndpointBeforeRestart, …)` makes a same-port sidecar restart red a required CI surface while C1/C2 exclusions list "same-port sidecar restart recovery" as out of scope. Dismissed: the behaviour is declared intentional in the closure spec's I/O matrix ("Unchanged endpoint fails the regression"), and `AspireIngestionPipelineFixture.cs:639-645` reconnects **only** when the endpoint differs — so on a same-port restart the clients are stale and the regression should fail. The assertion converts a confusing downstream failure into a named one.
- The closure spec's `baseline_commit: '1d2862f4'` differs from the `0ecdffed` baseline all reconciliation uses. Dismissed: each is correct for its own scope — the closure spec governs the `1d2862f4`→worktree delta, the story governs `0ecdffed`→worktree, and the closure spec's Verification explicitly uses the `0ecdffed` raw union for story reconciliation.
- No current full-`Hexalith.Memories.Server.Tests` assembly run covers the 2026-08-13 edits. Dismissed: the entire cumulative production delta is one XML doc comment and one `Details` string (`git diff 0ecdffed -- src/` = 3 insertions, 1 deletion), so the clean Debug build plus the focused 58-case gate is the proportionate proof the story already declares.
- Non-passing `GraphIsolation` branches carry no structural-only framing. Dismissed at the sixth pass because it was tracked as `24.6-CR-W6`; E-P12 later added the framing and the deferred entry is now `Status: resolved`.

## Suggested Review Order

**Graph content-isolation proof**

- Start here: identical tenant graphs prove authenticated traversal remains fixture-local.
  [`TenantIsolationIntegrationTests.cs:75`](../../../../../tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs#L75)

- The planted foreign edge marker proves the locality assertion fails closed.
  [`TenantIsolationIntegrationTests.cs:103`](../../../../../tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs#L103)

- Cardinality, topology, and marker checks reject empty, degraded, or foreign results.
  [`TenantIsolationIntegrationTests.cs:300`](../../../../../tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs#L300)

**Runtime structural boundary**

- Runtime verification remains read-only and structural through `GRAPH.LIST` only.
  [`TenantIsolationVerifier.cs:304`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L304)

- Received-call inspection rejects hidden commands and flattens parameter arrays.
  [`TenantIsolationVerifierTests.cs:387`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L387)

- Project-wide source discovery prevents comments or partial files bypassing the guard.
  [`OperationalRunbookSetTests.cs:392`](../../../../../tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs#L392)

**Dapr restart recovery**

- Client replacement disposes partial allocations and swaps both Dapr clients atomically.
  [`AspireIngestionPipelineFixture.cs:1176`](../../../../../tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs#L1176)

- The regression requires endpoint rotation before a real actor call succeeds.
  [`OpenBaoTopologyIntegrationTests.cs:148`](../../../../../tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs#L148)

**Operator and CI evidence**

- Operators receive the structural/content distinction and portable proof command.
  [`tenant-onboarding-offboarding.md:161`](../../../../../docs/operations/tenant-onboarding-offboarding.md#L161)

- Route guidance keeps authenticated canaries separate from two-tenant collision proof.
  [`route-surface.md:85`](../../../../../docs/operations/route-surface.md#L85)

- Required surfaces bind restart, positive collision, and mutation-control methods to CI.
  [`integration-fast-required-surfaces.txt:9`](../../../../../tools/integration-fast-required-surfaces.txt#L9)

**Review and lifecycle accounting**

- Two ratified checkpoints expose ownership, proof boundaries, and current review evidence.
  [`24-6-graph-content-level-tenant-isolation-evidence.md:55`](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md#L55)

- Structured deferred entries retain node-marker and timeout hardening without widening C1.
  [`deferred-work.md:3242`](../../../deferred-work.md#L3242)

- Planning records preserve Story 24.6's narrow two-checkpoint umbrella exception.
  [`epics.md:4597`](../../../archive-v6/epics.md#L4597)

- The Epic 23 checklist remains intact across the regenerated Epic 24 context.
  [`epic-24-context.md:47`](../../../archive-v6/epic-context/epic-24-context.md#L47)

## Review Findings — Eighth Pass (code review 2026-08-14)

Scope chosen by the Administrator: `0ecdffed..7963579c` (29 files, +2113/-170, 2898 diff lines) — Story
24.6's own cumulative slice, isolated from Story 24.7's later commits so the reviewed range carries no
external-story contamination. **The review was not chunked:** the complete diff was reviewed in this
single invocation, so no chunk remains outstanding. Six context-free layers (blind hunter, edge-case
hunter, verification-gap, acceptance auditor, historical-slice guard, story-phase-ledger auditor) plus
independent parent-side re-execution.

AC1, AC2, and AC3 were re-confirmed to hold **in substance**. The defects below are evidence-currency and
governance-record defects, not defects in the graph-isolation proof itself.

### Independently re-executed (not accepted on the record)

- `python3 tools/check-story-slice-scope.py --story-key 24-6-graph-content-level-tenant-isolation-evidence` — exit 0.
- `python3 tools/check-tenant-isolation-evidence.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file <raw 34>` — exit 0.
- `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file <raw 34>` — **exit 1**, four unaccounted paths (E-P3).
- `python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py'` for `line_endings`, `integration_fast_coverage`, `story_review_readiness`, `tenant_isolation_evidence`, `story_slice_scope` — 4 / 6 / 45 / 41 / 20, all OK.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests` — 66 total, 0 failed.
- `dotnet build tests/Hexalith.Memories.Server.Tests/... --configuration Debug --disable-build-servers -m:1 /nr:false` — 0 warnings, 0 errors; then the three-class gate — **86 total**, 0 failed (E-P4).
- `python3 tools/verify-integration-fast-coverage.py --results-directory TestResults/integration-fast` — exit 0, 19/19 surfaces, **against a TRX that predates the assertions it certifies** (E-P2).
- Epic AC rows 1–3 re-run: `prd.md:971` carries the NFR8 claim verbatim; three `GRAPH.LIST` and zero `GRAPH.QUERY` in the verifier; all four canonical search negatives present at the recorded lines. All three verdicts hold; row 2's line anchors drifted (E-P16).
- Epic 23 checklist preservation loop — exit 0 for both epic contexts, while `grep -c NFR8` and `grep -c D29` on the same file both return 0 (E-P1).

### Decisions needed — eighth pass

- **E-D1. Checkpoint C2 has no acceptance criterion at any surface.** Story ACs 1–4 and `epics.md:4596-4620` are entirely about graph content isolation; none mentions OpenBao, Dapr sidecar endpoints, or actor proxies. C2 nevertheless records `complete 2026-08-13`. The ratified umbrella supplies owner, evidence, review state, and completion state, but no AC defines what C2's completion *means*, so it rests on the implementer's restatement. Options: (a) re-key C2 to its own numbered story with its own AC; (b) keep the umbrella and add an explicit AC5 to both the story and `epics.md`. Both change approved scope.
- **E-D2. Two exclusion bullets name one owner where the history shows two.** `references/Hexalith.FrontComposer` moved under `spec-submodule-bumps-2026-08-11` (`09b3eb61`, `cb863b46`), `spec-pushall-sync-2026-08-13` (`c58d6431`), and `spec-pushall-sync-2026-08-14` (`30104162`); `references/Hexalith.Builds` under the first and last. The named owner's own record pins FrontComposer at `1fa8b0b1` while the reviewed diff shows `d3554825`, and `spec-pushall-sync-2026-08-13.md` claims FrontComposer in its own File Scope. A single-valued owner field cannot carry two envelopes: name the latest owner, enumerate both, or split the bullet.
- **E-D3. No `correct-course` row although `epics.md` and the frontmatter-declared `approved_change` proposal were both amended in range.** The amendments rewrite Story 24.6's own success criterion from "one independent outcome" to the two-checkpoint umbrella. `story-phase-ledger.md:8-16` makes `correct-course` canonical when that phase actually ran, with Story 31.1 as the worked example. Counter-argument on record: the proposal was approved before the baseline, and the amendments were performed by the 2026-08-13 `qa-gap-closure` row, which did perform the work. Genuinely two-way.
- **E-D4. C2's declared exclusion contradicts a required CI gate.** The Slice Proof lists "same-port sidecar restart recovery" as out of scope for C2, while `OpenBaoTopologyIntegrationTests.cs` now asserts `fixture.DaprSidecarHttpEndpoint.ShouldNotBe(daprEndpointBeforeRestart, ...)` and that method is pinned as a **required** `integration-fast` surface. A same-port restart — declared out of scope — now hard-fails a required gate. Either the exclusion text or the assertion must move.
- **E-D5. AC3's text and its implementation diverge under a ratified reading.** AC3 requires that "verifier **and** operator documentation ... cite the focused integration command". The verifier's `Details` string cites a method *name* with no command; only the two runbooks carry the invocation. Decision D4 ratified this split, but the AC text was never amended. Amending frozen acceptance text is human-owned; so is deciding to put a command in the verifier instead.

### Patches — eighth pass

- **E-P1. [high] The `epic-24-context.md` anchor loss recurred and two review records assert the opposite.** Traced per commit on the file: `0ecdffed` NFR8=1/D29=1 (82 lines) → `fdc76064` 0/0 (69) → `dbab1daa` 1/1 (82, the Decision D1 restore) → holds through `36e1c551` → **`cb8e960f` 0/0 (53 lines), a `build: sync local changes via /pushall` commit that silently reverted a decision-mandated repair** → `7963579c` 0/0 (66; the seventh pass restored the *Epic 23 checklist* sibling at the same location without re-checking these) → HEAD 0/0. Also lost: the epic-wide audit-anchor preflight bullet ("re-verify the audit anchors ... record the verification date"), which binds Stories 24.7–24.13; the FalkorDB data-vs-resource isolation constraint, which is what made C1's "graph resource isolation" exclusion meaningful; and the approved-change sentence "24.6-24.9 are the canonical verifier-residual backlog homes". The banner also flipped to `Compiled from planning artifacts. Edit freely.`, disabling the byte-for-byte detector that caught the first regression — `epic-25-context.md` and `epic-26-context.md` still carry the original. The story Change Log claims the regeneration was "reverted ... restoring the `NFR8` and `D29` anchors", and this spec's second-pass preamble claims they "are fully restored". Both are false at HEAD. No gate reads this file: a search of `tools/`, `tests/`, `.github/`, `.githooks/` for `epic-*-context.md` returns zero matches. Restore the four bullets and the banner, correct both claims, and extend the Epic 23 preservation loop to require one `NFR8` and one `D29` occurrence per guarded epic context.
- **E-P2. [high] The required-lane evidence was produced from binaries that could not contain the assertions it certifies.** The only TRX on disk records `start=2026-08-13T14:20:08 finish=2026-08-13T14:41:21`, while `TenantIsolationIntegrationTests.cs` and `OpenBaoTopologyIntegrationTests.cs` were written at **15:08:42** — 27 minutes after the lane finished. `verify-integration-fast-coverage.py` exits 0 anyway because it matches `(className, methodName)` pairs, and the method names predate the assertions. Delete the endpoint-rotation assertion and the four `graphCheck.Details.ShouldContain(...)` assertions and the recorded row, the TRX, and the verifier all still pass byte-identically. Compounding: the Debug assembly is 17:45:10 while `AspireIngestionPipelineFixture.cs` is 17:52:20, so the "1/1 in 262.862 s after the seventh-pass allocation-failure cleanup" result cannot contain that cleanup either; and the Release assembly is 17:09:28, so re-running the documented `--no-build` command would still exercise pre-seventh-pass code. Rebuild Release, re-run the recorded lane command and coverage verifier, and re-record the rows with the new TRX's `<Times>` window.
- **E-P3. [high] The cumulative File List is not reconciled at HEAD: 30 of 34 raw paths.** The uncurated index-aware union is **34**, not the recorded 30. Four paths carry neither a File List entry nor an exclusion bullet: `24-7-tenant-configured-vector-dimension-verification.md`, `spec-24-7-tenant-configured-vector-dimension-verification.md`, and `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` (owner `24-7-tenant-configured-vector-dimension-verification`, commits `0f577c48`/`dc5fde62`), plus `spec-pushall-sync-2026-08-14.md` (owner `spec-pushall-sync-2026-08-14`, commit `30104162`). Readiness exits **1** naming exactly those four. This is the fourth recurrence of the same defect (D1, F5-P1, F6-P1); the durable fix is a rule that scopes the union to the story's own commits rather than a hand-counted total any concurrent commit invalidates.
- **E-P4. [high] "No external same-lane delta" is false, and the recorded lane total is stale by 28 cases.** Runner-derived at HEAD, independently executed: the three-class server gate returns **86 total, 0 failed**, against the recorded 58. `52 + 6 + 0 = 58 ≠ 86`. The unrecorded external delta is **+28 test cases** owned by Story 24.7 (`0f577c48`, `dc5fde62`). Two of the three lane classes are story-owned File List paths that now silently absorb that work (`TenantIsolationVerifierTests.cs` +639/-9, `ServerEndpointAuthorizationTests.cs` +23/-0 beyond the reviewed tip), and `TenantIsolationVerifier.cs` gained +128/-3, so the story's declared production delta of "one XML doc comment and one `Details` string" is now 3 of 131 added lines on that path. `story-phase-ledger.md:55-60` requires the external delta be named separately so `create baseline + cumulative story delta + external delta = observed total` closes.
- **E-P5. [medium] This spec's frontmatter declares `status: 'done'` while every other surface reads `review`.** Story `Status: review`, `sprint-status.yaml:426`, `epics.md:4599`, and the closure spec all read `review`. Second-pass P3 repaired exactly this ("status advanced to `done` ahead of the ledger, disabling the check that would have caught D1") and F6-P15 directed the value to `review`; the seventh pass set `done`. `review_loop_iteration: 5` also understates the seven recorded passes.
- **E-P6. [medium] The seventh-pass ledger row omits four of five required `Test count` elements.** It records only a phase delta and bare results (`58/58`, `63/63`, `66/66`, `1/1`), with no cumulative story delta, no per-lane before→after totals, no named unit bound to each lane, and no evidence command. It also omits the owning `TenantIsolationIntegrationTests` lane entirely, although that phase changed three files under `tests/Hexalith.Memories.IntegrationTests/` — the exact reopen trigger the sixth-pass row set. Verbatim the defect F5-P7 raised one pass earlier.
- **E-P7. [medium] Stale `30-path` totals across seven permitted locations.** Story File List preamble, the Verification "Story governance gates" row, the seventh-pass ledger row, `sprint-status.yaml:426`, and three statements in the closure spec all assert 30 and a passing raw gate. The union is 34 and the gate exits 1.
- **E-P8. [medium] The closure spec carries no `Historical Context Classification` or `Slice Proof`, and the gate cannot see it.** `spec-24-6-fifth-pass-action-item-closure.md` contains zero occurrences of either heading, and its `context:` list omits the canonical story that holds the record. `tools/check-story-slice-scope.py:40-43` anchors `STORY_FILE_PATTERN` to `^_bmad-output/implementation-artifacts/(\d+-\d+-[a-z][a-z0-9-]*)\.md$`, so no `spec-*.md` is ever evaluated — the story's recorded slice-scope exit 0 says nothing about either spec file. Its own Boundaries name four prior stories, and its tasks span server source, two test assemblies, two runbooks, the CI manifest, and eight governance artifacts across four bundled groups covering 25 patch IDs. First-pass patch notes already flagged this gate blindness; the closure spec created two passes later reproduced it.
- **E-P9. [medium] The sixth-pass deferred section miscounts itself and its fifth entry escapes the schema.** The header declares "Four low-severity items ... Each carries the structured field block required by the schema above", and five bullets follow. The fifth (FalkorDB `RedisTimeoutException`) uses the legacy `source_spec:/summary:/evidence:` form with no `ID:`, `Status:`, `Source story:`, `Target artifact:`, or `Re-open trigger:` — precisely the defect F5-P4 was raised to cure — and its `source_spec` is a machine-absolute path where every other entry in the file uses repo-relative paths. `CiTestInventoryTests` passes because it matches vocabulary and `Evidence:` presence, so the entry has no id and no reopen trigger.
- **E-P10. [medium] The verifier source guard scans build output and matches only one declaration form.** `OperationalRunbookSetTests.cs:425-428` runs `Directory.GetFiles(<server project>, "*.cs", SearchOption.AllDirectories)` with no `bin`/`obj` exclusion — 430 files versus 422 excluding them — so a unit test reads generated `obj/**/*.g.cs` on every run, its result depends on whether the project has been built, and a stale verifier copy under `obj/` would satisfy it. The filter also requires `\bpartial\s+class\s+TenantIsolationVerifier\b`, so a `partial sealed class` declaration escapes the guard entirely, with `ShouldNotBeEmpty()` as the only completeness check.
- **E-P11. [medium] The negative control never proves the planted marker stayed in tenant A.** `VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage` writes `edgeMarkerB` into tenant A through `falkor.SelectGraph(tenantA)` and then traverses tenant A only. Re-traversing tenant B and asserting it is still clean costs one call and distinguishes "the assertion is sensitive" from "the write corrupted both graphs" — and would be the first direct evidence that a `SelectGraph(tenant)` write lands in exactly one tenant, the write-path claim currently open as `24.6-CR-W8`.
- **E-P12. [medium] Only the success path of `GraphIsolation` carries the structural-only label.** The failed and backend-unavailable results return `Details` without the "Structural database-existence evidence only" prefix, so an operator reading a failed or degraded graph result has nothing telling them it is not content-isolation evidence. Apply the same prefix in the failure and `CreateBackendUnavailableResult` paths.
- **E-P13. [medium] The runbooks omit the preconditions that make the cited command runnable.** Both `route-surface.md` and `tenant-onboarding-offboarding.md` instruct operators to run the `-method` proof invocation but never state that it provisions a full real Aspire/FalkorDB topology, takes minutes, requires a container runtime, or that it seeds and leaves fixture data in tenant graphs.
- **E-P14. [medium] AC1's headline duration is internally inconsistent again.** The same evidence batch records the single collision method at **15.572 s** and the 7-method owning class at **243.340 s**. F5-D3 rejected an earlier 16.008 s class figure on exactly this reasoning — each `dotnet exec` brings up its own Aspire topology, so a sub-16 s run is hard to reconcile with a 209–243 s one — and resolved it by re-running to one authoritative result set. The 15.572 s figure is the AC1 row's `Observed result` and is not reconciled with the figure the same document calls authoritative.
- **E-P15. [medium] Story 29.1 is labelled `historical-reference-only` while C2 modifies its test and its fixture.** `story-scope-guard.md:15` defines that label as "dependency, decision, or evidence context" — not a modification licence. C2 adds assertions inside Story 29.1's `InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars` and restructures `AspireIngestionPipelineFixture`'s startup path. The work itself is ratified; the classification row is not.
- **E-P16. [low] Epic AC row 2's line anchors are stale at HEAD.** Recorded as "three `GRAPH.LIST` calls (lines 116, 317, 360)"; at HEAD the call sites are **124, 392, 435**, shifted by Story 24.7's +128 lines. The verdict holds — three `GRAPH.LIST`, zero `GRAPH.QUERY`. This is the L14 pattern: re-derive and record the observed location, keep acting on the substance.
- **E-P17. [low] The closure spec contradicts itself on the raw-union total.** Its Suggested Review Order cites a "28-path raw union" while the same file states 30 in three other places and no artifact anywhere records 28.
- **E-P18. [low] The Story 20.2 classification cites an authority the policy does not name.** `20-2-...md:67` and `:173` contain the `do not reopen` phrase that `story-scope-guard.md` treats as an anti-template marker. The escape hatch is worded as "unless **current epics** explicitly approve a narrower use", but the cited standing instruction lives in the sprint change proposal, not `epics.md`, and `epics.md:4596-4620` makes no Story 20.2 approval. The substance is clean narrow reuse — three `[InlineData]` rows added to an existing theory in current source — so this is a label/authority-citation defect, not anti-template reuse. Either relabel the row `anti-template` (its permitted-use text already satisfies the gate) or add the approval to `epics.md` and cite that line.
- **E-P19. [low] An assertion in the shared helper can never fail.** `AssertTraversalIsFixtureLocal` ends with `ownEdgeMarker.ShouldNotBe(foreignEdgeMarker, "the fixture must seed distinct per-tenant edge markers.")`, comparing two compile-time constants supplied by the caller rather than seeded data. It reads as a fixture invariant but proves nothing about the graph, and it sits inside the helper that both the positive proof and the mutation control depend on.
- **E-P20. [low] The received-call guard drops non-string first arguments.** `TenantIsolationVerifierTests` collects `call.GetArguments().FirstOrDefault()` and filters `.OfType<string>()`, so any typed `IDatabase` read whose first parameter is a `RedisKey`/`RedisValue` is invisible to both the executed-command and `GRAPH.` token assertions, while the adjacent comment claims "every command-like first argument, without filtering by prefix" is asserted. Realistic graph content reads do go through `ExecuteAsync(string, …)` and are caught, so this is a boundary of the guard rather than a live hole — but the comment overstates it.
- **E-P21. [low] Deferred entry `24.6-F5-W2`'s rationale no longer matches its code.** It states the method "disposes `_actorHttpMessageHandler` and nulls `_actorProxyFactory`/`_actorProxyOptions` before assigning their replacements"; the rewritten method constructs both replacements first and only then disposes and swaps. The entry remains `carried-forward` against code that no longer matches it.
- **E-P22. [low] Deferred entry `24.6-CR-W1`'s rationale misstates its own guard.** It claims the duplicated runbook lines "are intentionally pinned identical by `OperationalRunbookSetTests.GraphIsolationEvidenceBoundary_SeparatesStructuralAndContentProof`". That test asserts only that each section *contains* the required tokens; it never compares the sections, and they are in fact not identical in this diff. The reopen trigger "the identity guard fails" therefore cannot fire.
- **E-P23. [low] The approved-change proposal still reads `**Status:** backlog.` for Story 24.6**, immediately above the umbrella blockquote this range inserts. The closure spec's AC4 requires epic/spec/story/sprint status to agree without stale claims.
- **E-P24. [low] Evidence rows are dated before the changes they are offered to cover.** The "Story 20.2 denial-before-dependency" row is `passed 2026-08-12` while its subject `ServerEndpointAuthorizationTests.cs` gains rows in this range and the combined gate cited in the same cell is dated `2026-08-13`. Third recurrence of the shape F5-P19 and F6-P16 each repaired on a different row; the durable fix ties an evidence row's date to its subject file's last change.

### Deferred — eighth pass

- **E-W1.** `GraphIsolation`'s `Details` returns a cluster-wide graph-database count over a per-tenant endpoint. Pre-existing, but rewritten in this range for a story whose thesis is not overstating isolation evidence.
- **E-W2.** The seventh-pass allocation-failure cleanup in `ReconnectPrimaryDaprClients` has no test in any lane and no deferred entry; the failure path is unreachable from tests.
- **E-W3.** The negative control plants a foreign edge marker into a provisioned tenant's real graph with no teardown, and is now pinned as a required `integration-fast` surface — widening the fixture-cleanup risk `24.6-CR-W2` already describes.
- **E-W4.** Test-hardening batch on the new assertions: null guards on `traversal.Nodes`/`GapMarkers`/per-node `Edges`, an already-cancelled `CancellationToken` case for `VerifyAsync`, empty and null `GRAPH.LIST` cases for `ParseGraphList`, `ShouldHaveSingleItem` instead of `Single()` for the graph-check lookup, a linked cancellation token for the seed query so an abandoned command is actually cancelled, and a null guard on the OpenBao recovery tenant's embedding config.

### Dismissed — eighth pass (recorded so they are not re-raised)

- Node-marker mutation-sensitivity control — the Administrator ratified C1's boundary as edge-only and `24.6-F6-W4` carries it.
- `/traverse` denial row for malformed `depth` — open as `24.6-F5-W6`.
- FalkorDB `RedisTimeoutException` not converted to a failed check — substance already deferred; E-P9 repairs the record.
- `ReconnectPrimaryDaprClients` null/dispose window — already cured; the method now constructs replacements before disposing.
- `spec-pushall-sync-2026-08-01.md` as an exclusion for an unchanged path — scope artifact: it changed at `8feb2a2d`, after the reviewed tip. The reviewed range reconciles at 29 + 1 = 30 with zero unaccounted.

### Fail-closed status — eighth pass

`done` is blocked. Fail-closed blockers: **E-P1** (a ledger and spec claim a repair the tree does not
contain, contradicting a resolved Administrator decision), **E-P2** (required-lane evidence produced from
binaries predating the assertions it certifies), **E-P3** (four unaccounted in-scope paths; readiness
exits 1), and **E-P4** (live counts disagree — 86 observed against 58 recorded). E-D1 through E-D5 need
Administrator rulings before the ledger can be finalized.

### Decisions resolved 2026-08-14 (Administrator) — eighth pass

All five eighth-pass decisions were resolved by the Administrator in the review session. Each converts to
a patch item; the resolutions are recorded here so a later reader does not re-open a settled question.

- **E-D1 → add AC5.** Keep the ratified two-checkpoint umbrella and write an explicit **AC5** stating the
  post-OpenBao-restart endpoint-rotation and recovered-actor-call obligation, in **both** the story file
  (after AC4) and `epics.md` at the Story 24.6 block. C2's `complete` state becomes provable against a
  named criterion rather than resting on the implementer's restatement. Scope is unchanged: this records
  the outcome C2 already demonstrates, and does not widen it.
- **E-D2 → enumerate all owners per path.** Rewrite the `references/Hexalith.FrontComposer` and
  `references/Hexalith.Builds` exclusion bullets to list every envelope that moved the gitlink, with the
  commit each contributed: FrontComposer under `spec-submodule-bumps-2026-08-11` (`09b3eb61`,
  `cb863b46`), `spec-pushall-sync-2026-08-13` (`c58d6431`), and `spec-pushall-sync-2026-08-14`
  (`30104162`); Builds under the first and the last. The bullet becomes multi-valued by design.
- **E-D3 → append a `correct-course` row.** `story-phase-ledger.md:8-16` makes `correct-course` canonical
  when that phase actually ran, and Story 31.1 is the worked example of `epics.md` and ratification-proposal
  paths joining the cumulative set with no row accounting for them. Append the row retrospectively, dated
  to the amendments it covers, naming the success-criterion rewrite it performed.
- **E-D4 → keep both, record the tension.** The endpoint-rotation assertion stays as written and stays
  pinned as a required `integration-fast` surface; the "same-port sidecar restart recovery" exclusion stays
  in the Slice Proof. The contradiction is recorded as an accepted, documented boundary rather than
  resolved in either direction. Owner: Murat / Test Architect and Developer. Consequence: a future
  same-port sidecar restart will hard-fail a required CI gate on a case the story declares out of scope.
  Reopen trigger: the restart method fails in CI on an endpoint that did not rotate, or C2's boundary is
  re-scoped.
- **E-D5 → amend AC3 to the ratified split.** Rewrite AC3 to state what Decision D4 ratified: the verifier
  carries the structural-only label plus the manifest-bound method citation, and the paired runbooks carry
  the exact focused integration command. Recorded tension: `epic-ac-verification.md:105-107` forbids
  weakening an acceptance criterion to match code that has not reached the stated end state. This
  amendment is judged to fall outside that prohibition because D4 is a ratified **design** decision — a
  command must not be lengthened into the V1 `Details` contract string — and not an accommodation of
  unfinished work. The amendment must preserve AC3's substantive obligation on both surfaces.

## Review Findings — Eleventh Pass (chunk 1, code review 2026-08-18)

Eleventh-pass adversarial review of chunk 1 (code, tests, operator docs; 10 File List paths vs `0ecdffed`). Six layers. Chunk 2 is outstanding.

- [x] [Review][Patch] (Decision 1 -> option 2: keep path-level 24.6 File List ownership; name 24.7 and 24.8 as external same-lane owners; do not absorb their ACs; do not revert their hunks) Stop asserting Server.Tests **86** as the current observed total; record 24.8 beside 24.7 as an additional external same-lane owner; keep the blocked-evidence quintet until live discovery runs [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:164]
- [x] [Review][Patch] Add the exact evidence command or the full blocked-evidence quintet to the 2026-08-16 ninth-pass `code-review` Test count cell [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:206]
- [x] [Review][Patch] Replace the invented `58 -> 58` on the retrospective `correct-course` row with a complete blocked-evidence record or `phase delta +0` citing the surrounding runner command; do not reorder the append-only table [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:203]

## Review Findings — Eleventh Pass (chunk 2, code review 2026-08-18)

Eleventh-pass adversarial review of chunk 2 (9 governance and planning artifacts; 9 files vs `0ecdffed`). Six layers.

- [x] [Review][Patch] Set canonical spec frontmatter status to 'review' and update review_loop_iteration to 11 [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:5]
- [x] [Review][Patch] Add AC5 (post-OpenBao-restart endpoint rotation and recovered actor access) to Acceptance Criteria in canonical spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:82]
- [x] [Review][Patch] Add C2 OpenBao restart and integration-fast verification commands to canonical spec Verification section [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:110]
- [x] [Review][Patch] Update authoritative test duration in 24.3-GRAPH-CONTENT-EVIDENCE deferred entry to 254.358s on 2026-08-14 [_bmad-output/initiative-memories/deferred-work.md:1900]
- [x] [Review][Patch] Format eighth-pass deferred work entries (24.6-F8-W5 through W10) into canonical structured schema with ID, Status, Target artifact, Rationale, and Re-open trigger [_bmad-output/initiative-memories/deferred-work.md:3393-3416]
- [x] [Review][Patch] Add passes 9 and 10 to Spec Change Log in canonical spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:102]
- [x] [Review][Patch] Add OpenBaoTopologyIntegrationTests.cs to Code Map in canonical spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:67]
- [x] [Review][Patch] Update inline comment for Story 24.6 in sprint-status.yaml to reflect eleventh pass review and Decision 1 Option 2 [_bmad-output/initiative-memories/archive-v6/sprint-status.yaml:426]

### spec-24-6-fifth-pass-action-item-closure.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-fifth-pass-action-item-closure.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 24.6's real FalkorDB collision proof is substantively sound, but its fifth review pass found 25 unresolved code, test, documentation, and evidence-accounting defects. The inconsistent status and incomplete raw-range reconciliation prevent an evidence-backed close.

**Approach:** Apply every resolved fifth-pass decision and patch, strengthen the observable and mutation-sensitive tests, rerun the owning real-backend lanes, and reconcile all governed records against the final raw baseline-to-worktree path set.

## Boundaries & Constraints

**Always:** Preserve authenticated two-tenant collision proof, structural-only `GRAPH.LIST` runtime semantics, Story 20.2 denial-before-dependency evidence, tenant-explicit routing, the ratified C1/C2 umbrella, and all unrelated user/history changes. Use the final runner-derived results as authoritative and attach focused negative evidence.

**Ask First:** Public API/response-shape growth, a new runtime graph-content query, production mutation, accepting a failed real-backend lane, changing the ratified checkpoint scope, or modifying submodule contents/pointers.

**Never:** Treat mocks, method names, structural database existence, synthetic TRX fixtures, or a curated changed-file list as completion proof; weaken tenant isolation; reopen Stories 24.3 or 29.1; absorb Stories 24.7-24.9; or modify externally owned submodule/customization work.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Observable graph evidence | Real provisioned tenant verification | HTTP result labels `GraphIsolation` structural-only, cites the manifest-bound proof method, and performs no graph-content scan | Missing graph fails closed |
| Collision sensitivity | Colliding graph IDs with local/foreign markers | Positive traversal remains local; edge mutation control fails for the expected assertion and its node-coverage boundary is disclosed | Foreign/missing markers fail |
| Sidecar rotation | OpenBao restart changes the Dapr endpoint | Test proves endpoint rotation before the recovered actor call | Unchanged endpoint fails the regression |
| Required integration lane | Final code and required-surface manifest | Owning methods execute on real backends and the full required fast lane is green | Record an accepted blocker or remain non-done |

</frozen-after-approval>

## Historical Context Classification

This closure spec inherits the canonical Story 24.6 classification table in
[24-6-graph-content-level-tenant-isolation-evidence.md](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md).
It does not reopen Stories 24.3 or 29.1, does not absorb Stories 24.7-24.9, and
reuses only the Story 20.2 denial-before-dependency assertion pattern.

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.3 | `historical-reference-only` | Preserve its structural verifier and fail-closed evidence; do not reopen or expand its completed slice. |
| Story 29.1 | `current-narrow-pattern` | Reuse its OpenBao restart regression and fixture ownership as the ratified C2 pattern; do not reopen its completed secret-topology slice. |
| Story 20.2 | `anti-template` | Re-run only its denial-before-dependency assertion pattern, re-verified against current source. |
| Story 24.6 | `current-narrow-pattern` | Apply the fifth-pass patches inside the ratified C1/C2 umbrella; do not widen checkpoint scope. |

## Slice Proof

This closure spec is not a second tracking story. It applies Administrator-resolved
fifth-pass decisions and patches to the existing Story 24.6 C1/C2 umbrella recorded
in [24-6-graph-content-level-tenant-isolation-evidence.md](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md).
C1 remains the collision-shaped FalkorDB fixture and authenticated graph traversal.
C2 remains the post-OpenBao-restart endpoint-rotation and recovered actor-proxy call.
No additional checkpoint is created here.

## Code Map

- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` -- restore the broad verifier contract; keep the structural/content hedge local to `CheckGraphIsolationAsync`.
- `tests/Hexalith.Memories.Server.Tests/{Tenants/TenantIsolationVerifierTests.cs,Deployment/OperationalRunbookSetTests.cs}` -- bind citations to the required-surface manifest and reject every verifier `GRAPH.*` command except `GRAPH.LIST`, across source and received calls.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs` -- assert HTTP-visible AC3 details and retain collision/negative-control evidence.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/{OpenBaoTopologyIntegrationTests.cs,AspireIngestionPipelineFixture.cs}` -- assert endpoint rotation; fixture is reuse/read-only unless the test exposes a defect.
- `tools/integration-fast-required-surfaces.txt` -- pin the core verifier method as well as positive and mutation-control graph methods.
- `docs/operations/{tenant-onboarding-offboarding.md,route-surface.md}` -- preserve exact command boundary; normalize the paired section ending.
- `_bmad-output/{planning-artifacts/{epics.md,sprint-change-proposal-2026-08-04-story-24-3-verifier-residual-backlog-decisions.md},implementation-artifacts/{24-6-graph-content-level-tenant-isolation-evidence.md,spec-24-6-graph-content-level-tenant-isolation-evidence.md,epic-24-context.md,deferred-work.md,sprint-status.yaml}}` -- repair umbrella provenance, Epic 23 checklist continuity, deferred schema, test ledger, raw File List/exclusions, review anchors, and synchronized status.

## Tasks & Acceptance

**Execution:**
- [x] Server verifier/tests -- implement D2, P8, P10, and P12 without API growth; derive proof identity from the required-surface manifest and cover the HTTP-observable result.
- [x] Integration tests/manifest -- implement P13 and P16; disclose P11's edge-only mutation boundary; run the restart method, owning tenant class, and full required integration-fast lane.
- [x] Planning/story records -- implement D1, D4, P1-P7, P14-P15, and P17-P21; restore the Epic 23 review checklist and convert all eleven new deferred bullets to the documented structured schema.
- [x] Evidence/status -- apply D3 using one authoritative final owning-class run, remeasure affected server/tooling lanes, reconcile the uncurated raw changed set, then synchronize story/spec/epic/sprint status.

**Acceptance Criteria:**
- Given the final verifier and tests, when source, mock-call, HTTP, and required-surface guards run, then only `GRAPH.LIST` is allowed and every operator citation resolves to a passing real method.
- Given the final real-backend topology, when the restart and tenant-isolation lanes run, then endpoint rotation, recovered actor access, local node/edge markers, collision IDs, and assertion sensitivity are demonstrated with one authoritative result set.
- Given the raw `0ecdffed..worktree` path set, when readiness, slice-scope, tenant-evidence, deferred-schema, line-ending, and integration-fast gates run, then every path is declared or machine-readably excluded and every gate passes.
- Given all patches and evidence pass, when closure is recorded, then C1/C2, review iteration, File List, ledger counts, deferred evidence, epic/spec/story/sprint status, and D1/D4 rationale agree without stale claims.

## Spec Change Log

- 2026-08-13: Applied all four resolved decisions and F5-P1 through F5-P21. Reconciled the
  24-path raw baseline-to-worktree set, restored governance continuity, recorded the final
  real-backend, server, tooling, and integration-fast evidence, and submitted the closure for review.
- 2026-08-13: Seventh-pass review applied F6-P1 through F6-P26, repaired the newly exposed fixture
  allocation-failure cleanup and deferred-ledger schema issue, and reconciled the concurrent final
  raw union at 30 paths while preserving the two new synchronization-owned paths.

## Verification

**Commands:**
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: clean Debug build before direct Server.Tests execution.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` -- expected: verifier, runbook, and authorization guards pass.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests` -- expected: deferred-work and CI inventory guards pass.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` -- expected: the project compiles; record package-audit advisories and use `-p:NuGetAudit=false` for an isolated warning-free compile signal.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Fixtures.OpenBaoTopologyIntegrationTests.InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars` -- expected: endpoint rotation and recovered actor access pass.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests` -- expected: the complete owning class passes against one real topology.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Release --disable-build-servers -m:1 /nr:false` -- expected: clean Release build before the `--no-build` lane.
- `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 bash ./tools/test.sh --filter "Category=Integration&Category!=IntegrationSlow&Category!=Performance" --configuration Release --no-build --results-directory TestResults/integration-fast` -- expected: the required real-backend lane passes.
- `python3 tools/verify-integration-fast-coverage.py --results-directory TestResults/integration-fast` -- expected: every exact required class/method surface is present and passed in the lane TRX.
- Story-own derivation into `/tmp/story-24-6-own-paths.txt` using the 2026-08-14 SCP Group-3 command, excluding the untracked 2026-08-14 SCP worktree limit -- expected: the derived set matches File List plus the one `Scope-Override:` exclusion.
- `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` -- expected: raw C1 and C6 readiness evidence passes while the story is in review.
- `python3 tools/check-story-slice-scope.py --story-key 24-6-graph-content-level-tenant-isolation-evidence` -- expected: the substantive story-slice gate passes.
- `python3 tools/check-tenant-isolation-evidence.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` -- expected: the substantive tenant-isolation evidence gate passes.
- `python3 -m unittest discover -s tests/tooling/line_endings -p '*_test.py'` -- expected: 4 line-ending tests pass.
- `python3 -m unittest discover -s tests/tooling/integration_fast_coverage -p '*_test.py'` -- expected: 6 integration-fast coverage tests pass.
- `python3 -m unittest discover -s tests/tooling/story_review_readiness -p '*_test.py'` -- expected: 45 review-readiness tests pass.
- `python3 -m unittest discover -s tests/tooling/tenant_isolation_evidence -p '*_test.py'` -- expected: 41 tenant-evidence tests pass.
- `python3 -m unittest discover -s tests/tooling/story_slice_scope -p '*_test.py'` -- expected: 20 story-slice tests pass.
- `python3 -c 'import pathlib, yaml; yaml.safe_load(pathlib.Path("_bmad-output/initiative-memories/archive-v6/sprint-status.yaml").read_text(encoding="utf-8")); print("sprint-status YAML: OK")'` -- expected: sprint status parses as YAML.
- `git diff --check` -- expected: no whitespace errors.

**Results (2026-08-13):**

- Server.Tests Debug build passed with 0 warnings/errors; verifier, runbook, and authorization
  classes passed 58/58 in 8.333 seconds. `CiTestInventoryTests` passed 66/66 in 0.569 seconds after
  the carried-forward entry's required `Rationale:` field was restored.
- The unpinned IntegrationTests Debug build passed with 0 errors and two `NU1903` advisories for
  `SSH.NET` 2025.1.0; the audit-disabled fallback passed with 0 warnings/errors in 49.51 seconds.
  The restart regression passed 1/1 in 262.862 seconds and proved the endpoint changed before
  recovered actor access after the seventh-pass allocation-failure cleanup.
- The authoritative `TenantIsolationIntegrationTests` class passed 7/7 in 243.340 seconds against
  one fresh real Aspire/FalkorDB topology, superseding every earlier method/class duration.
- The Release integration-fast lane passed 321 with 8 intentional skips and 0 failures in 21m09s;
  TRX verification satisfied all 19 required surfaces, including the core verifier, positive collision,
  planted-edge-marker assertion-sensitivity, and post-OpenBao-restart actor-recovery methods.
- Historical fifth-pass raw-union readiness passed the then-current uncurated set. The current
  story-own derivation and File List are recorded on the canonical story. The five tooling unit suites passed exactly:
  line endings 4, integration-fast coverage 6, readiness 45, tenant evidence 41, and slice scope 20.
  Separately, the substantive raw-readiness, story-slice, and tenant-isolation-evidence gates passed;
  sprint-status YAML parsing and `git diff --check` also passed.

## Suggested Review Order

**Isolation contract**

- Start with the structural-only production boundary and its manifest-bound content-proof citation.
  [`TenantIsolationVerifier.cs:304`](../../../../../src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs#L304)

- Confirm clients receive the qualification and independent proof identity over HTTP.
  [`TenantIsolationIntegrationTests.cs:65`](../../../../../tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs#L65)

**Guardrails and recovery**

- Review declaration-wide, call-site-sensitive rejection of non-structural graph commands.
  [`OperationalRunbookSetTests.cs:424`](../../../../../tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs#L424)

- Verify runtime call inspection rejects every non-`GRAPH.LIST` command and scans nested arguments.
  [`TenantIsolationVerifierTests.cs:384`](../../../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs#L384)

- Confirm actor recovery is accepted only after the Dapr endpoint rotates.
  [`OpenBaoTopologyIntegrationTests.cs:148`](../../../../../tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs#L148)

**Evidence and governance**

- Check the exact restart, core, collision, and assertion-sensitivity CI pins.
  [`integration-fast-required-surfaces.txt:9`](../../../../../tools/integration-fast-required-surfaces.txt#L9)

- Reconcile the story-own File List derivation, final evidence, and review-state ledger.
  [`24-6-graph-content-level-tenant-isolation-evidence.md:149`](../../../archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md#L149)

- Inspect the structured residual-risk register and its first-pass review section.
  [`deferred-work.md:3034`](../../../deferred-work.md#L3034)

- Verify the approved two-checkpoint Story 24.6 exception remains narrowly scoped.
  [`epics.md:4602`](../../../archive-v6/epics.md#L4602)

- Finish with the sprint handoff held at review for independent acceptance.
  [`sprint-status.yaml:426`](../../../archive-v6/sprint-status.yaml#L426)

### 24-6-graph-content-level-tenant-isolation-evidence.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md`. This is earlier evidence, not a second plan.

# Story 24.6: Graph Content-Level Tenant Isolation Evidence

Status: done

Owner: Murat / Test Architect and Developer

Implementation source: [Story 24.6 implementation spec](../../../archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md).
The approved requirements and history remain canonical here; implementation tasks, review-loop changes,
and command-backed execution evidence are maintained in the linked spec and reconciled below.

## Story

As an operator,
I want executable proof that graph content remains tenant-local when identifiers collide,
so that structural database existence is not mistaken for NFR8 leakage evidence.

## Acceptance Criteria

1. Given tenant A and tenant B contain identical node identifiers, identical graph shapes, and colliding edge identifiers but tenant-distinct payload markers, when each tenant is traversed through its authenticated tenant context, then every returned node and edge belongs to the requested tenant's seeded fixture and zero foreign markers appear.
2. Given `VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes`, when this story completes, then it creates the collision-shaped fixture, traverses both tenant contexts, and asserts zero foreign node and edge markers. The redundant `VerifyTenant_SearchFromOtherContext_ZeroResultsAcrossAllAxes` test is removed after the current axis-specific cross-tenant search tests are cited and verified.
3. Given runtime `GraphIsolation` checks target database existence through `GRAPH.LIST`, when verifier and operator documentation describe the result, then verifier Details carry the structural-only label plus the manifest-bound method citation, the paired runbooks carry the exact focused integration command for content-level leakage proof, and runtime verification does not add a graph-content scan.
4. Given the integration lane cannot run, when the story is reviewed, then the story remains blocked or records an accepted blocker with owner, consequence, proof boundary, and reopen trigger; unit mocks, names, or comments cannot substitute for NFR8 graph evidence.
5. Given an in-place OpenBao restart, when the required integration-fast surface runs, then the primary Dapr sidecar HTTP endpoint changes and a replacement actor-proxy factory completes a real post-rotation actor call.

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Story 24.3 | `historical-reference-only` | Preserve its structural verifier and fail-closed evidence; do not reopen or expand its completed slice. |
| Story 29.1 | `current-narrow-pattern` | Reuse its OpenBao restart regression and fixture ownership as the ratified C2 pattern, including the in-story modification of that test and fixture; do not reopen its completed secret-topology slice. |
| Current graph/search integration-test bodies | `anti-template` | Treat their actual bodies as the current problem baseline, not as proof of their names. |
| PRD NFR8 graph fixture | `current-narrow-pattern` | Reuse the exact identical-structure and colliding-edge outcome. |
| Story 20.2 | `anti-template` | Re-run only its denial-before-dependency assertion pattern for any changed tenant entry surface. The story artifact contains the `do not reopen` phrase that `story-scope-guard.md` treats as an anti-template marker; both sentences guard **Story 20.1's** authentication-foundation scope, not Story 20.2's own shape. Only the focused denial-before-dependency assertion pattern is reused, re-verified against current source in `ServerEndpointAuthorizationTests`. The row is an addition beyond the approved proposal's three-row table, authorized by that proposal's standing instruction to attach Story 20.2 denial-before-dependency evidence to each implementation. |

## Slice Proof

Ratified 2026-08-12 by Administrator (second-pass code review, decision D2 option 2) as an
explicitly approved multi-checkpoint tracking story. Story 24.6 owns two independently
demonstrable outcomes. Commit `c64e5514` also carried a customization-fixture repair owned by
`spec-update-bmad-6-10-1n49-2026-08-04`; the Administrator's 2026-08-13 N4 decision keeps that
change solely as the named File List exclusion below, not as a Story 24.6 checkpoint. Per
`_bmad/custom/story-scope-guard.md`, an umbrella story may remain one tracking story only when
every owned checkpoint has its own owner, evidence command or artifact, review state, and
completion state; the Checkpoints table below supplies them.

- C1 outcome and demonstration boundary: the collision-shaped FalkorDB fixture and named authenticated graph traversal assertions pass while the existing axis-specific search negatives remain green.
- C1 exclusions: Redis ACL enforcement, graph resource isolation, vector dimensions, semantic key classification, tenant-marker remediation, production ingestion write-path selection, and node-marker mutation sensitivity beyond the positive real-backend proof.
- C2 outcome and demonstration boundary: the in-place OpenBao restart changes the primary Dapr sidecar endpoint and the replacement actor-proxy factory completes a real post-rotation actor call in the required integration lane.
- C2 exclusions: OpenBao deployment policy, secret rotation semantics, production actor-client lifetime changes, same-port sidecar restart recovery, and Story 29.1's completed topology scope.

E-D4 accepted tension (2026-08-14, Administrator): the endpoint-rotation assertion stays
required on the pinned integration-fast surface; same-port sidecar restart recovery remains a
C2 exclusion. Owner: Murat / Test Architect and Developer. Consequence: a future same-port
sidecar restart will hard-fail a required CI gate on a case the story declares out of scope.
Reopen trigger: the restart method fails in CI on an endpoint that did not rotate, or C2's
boundary is re-scoped.

AC4 accepted blocker (2026-08-14): the prior eighth-pass Release lane failed on the
out-of-scope
`OllamaEmbeddingEndToEndTests.Story13_7_AC2_OllamaEmbeddingEndToEnd_ShouldIndexAndSearchWith2560Dimensions`
`/alive` timeout. Owner: Murat / Test Architect and Developer. Consequence: that lane
failure is not Story 24.6 proof and must not close the story. Proof boundary: the 19
required Story 24.6 surfaces still passed on that TRX and on this pass. This pass the
full lane is green (321 passed, 8 skipped, 0 failed). Reopen trigger: the same `/alive`
timeout appears on a required surface, or the Ollama e2e case is brought into this
story's required set. Story and closure remain in review.

### Checkpoints

| Checkpoint | Owner | Evidence command / artifact | Review state | Completion state |
| :--------- | :---- | :-------------------------- | :----------- | :--------------- |
| C1. Graph content-level tenant isolation evidence (the story's primary outcome) | Murat / Test Architect and Developer | `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests` — final authoritative result recorded in Verification | reviewed 2026-08-13 — seventh-pass repairs and focused gates passed; final evidence is recorded in the Change Log | complete 2026-08-13 — positive collision proof covers local nodes and edges; the planted-foreign-edge-marker control proves edge-assertion sensitivity only, while node-marker mutation sensitivity remains outside the completed boundary |
| C2. Post-OpenBao-restart Dapr actor-proxy reconnection CI repair | Murat / Test Architect and Developer | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Fixtures.OpenBaoTopologyIntegrationTests.InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars`; current Release integration-fast result in Verification | reviewed 2026-08-13 — seventh-pass allocation-failure cleanup and the exact restart-recovery gate passed; final evidence is recorded in the Change Log | complete 2026-08-13 — endpoint rotation is asserted before the recovered actor access |

## Dev Notes

Runtime `GraphIsolation` remains a structural target-database diagnostic. Content-level NFR8 proof belongs to the real integration fixture, not a production verifier scan. The redundant all-axis test was removed after these canonical search negatives were cited and passed:

- `TenantContextEnforcementIntegrationTests.Search_CrossTenantScope_ReturnsZeroResultsFromOtherTenant`
- `GraphScopedSearchIntegrationTests.SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults`
- `SyntacticSearchIntegrationTests.SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults`
- `SemanticSearchIntegrationTests.SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults`

AC3 obligation reading (Decision D4, 2026-08-13): the verifier discharges the operator-observable
structural-only label and manifest-bound proof-method citation. The paired runbooks discharge the exact
focused integration-command obligation. This split adds no API field and does not lengthen the V1
`Details` string into a command transport.

AC2 redundancy correction (2026-08-13, third-pass code review). The deleted
`VerifyTenant_SearchFromOtherContext_ZeroResultsAcrossAllAxes` never executed a search: its body at
`0ecdffed` provisioned two tenants, called `POST /api/v1/tenants/{tenantA}/verify`, and asserted only
`SyntacticIsolation.Passed` and `SemanticIsolation.Passed`. The four canonical search negatives above
therefore cover the scenario its **name** advertised, not the assertions its **body** made; the coverage
that actually makes it redundant is `TenantIsolationIntegrationTests.VerifyTenant_WithTwoProvisionedTenants_CoreIsolationChecksShouldPass`,
which asserts the same two checks plus `IndexExistence` and `GraphIsolation` on the same two-tenant
setup — a strict superset. Reasoning from the deleted test's name is exactly the failure this story's
own `anti-template` classification row forbids; both justifications are recorded here rather than
substituting one for the other. The ordering claim in AC2 ("removed after ... cited and verified") has
no separately captured pre-removal execution: removal and evidence landed in one commit, and only the
post-removal 63/63 run is recorded. Owner: Murat / Test Architect and Developer. Consequence: the
before/after ordering is attested, not demonstrated. Reopen trigger: any dispute over whether the
canonical negatives were green before the deletion.

remediation runtime checklist: not applicable — no workflow/runtime surface touched. Independently
re-derived by code review 2026-08-12 from the diff: the only production change is a doc comment and
the `GraphIsolation` `Details` string; there is no change to Dapr workflow orchestration, child-workflow
invocation, activity registration, cleanup/deletion/compensation/dedup of shared or tenant-scoped
state, or migration/rollback/staging markers. Category 5 (File List reconciliation) is discharged by
the Change Log below.

Affected tenant-sensitive surfaces are the tenant verification endpoint, FalkorDB database routing, graph traversal fixtures, and cross-tenant search integration evidence. Completion retains Story 20.2 denial-before-dependency evidence and Story 24.3 fail-closed verifier evidence. The final real-backend owning-class result and the latest canonical-search result are recorded independently in Verification; current review status and remaining proof boundaries are stated explicitly rather than inferred from the earlier 2026-08-12 run.

### Epic AC Verification

Verified 2026-08-04 against `e902181dcdce599187e74fd2c3c9b12f995dcc18`. Independently re-derived
2026-08-12 by code review against the post-patch worktree, because the reviewed diff changed the
subject of row 2 (`TenantIsolationVerifier.cs`). Every command below was re-run; all three verdicts
hold. `Class` uses the four canonical claim classes from `_bmad/custom/epic-ac-verification.md`
(quantitative, existence/absence, behavioral, location); the earlier `requirement`/`implementation`
labels were not policy vocabulary.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| PRD NFR8 requires identical graph structures in tenants A and B, tenant-A traversal, and zero tenant-B nodes even when edge IDs collide. | existence/absence | `rg -n 'identical graph structures|edge IDs collide' _bmad-output/initiative-memories/prd-memories/prd-memories.md` | Re-derived 2026-08-12: `prd.md:971` still carries the claim verbatim. | confirmed |
| Story 24.3 left `GraphIsolation` as target database-existence evidence. | behavioral | `rg -n 'GRAPH\\.LIST|GRAPH\\.QUERY' src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` | Re-derived 2026-08-14 post-patch: three `GRAPH.LIST` calls (lines 124, 392, 435), zero `GRAPH.QUERY`. | confirmed |
| Current axis-specific cross-tenant search tests provide narrower canonical search evidence. | existence/absence | `rg -n 'Search_CrossTenantScope_ReturnsZeroResultsFromOtherTenant|SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults' tests/Hexalith.Memories.IntegrationTests` | Re-derived 2026-08-12: all four named tests exist (TenantContextEnforcement:155, Semantic:119, Syntactic:108, GraphScoped:118). | confirmed |

## Cross-Tenant Negative Evidence

- **Surfaces:** Tenant verification endpoint, FalkorDB tenant database routing, graph traversal fixtures, and graph/search result attribution.
- **Tests:** `TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes`, `TenantContextEnforcementIntegrationTests.Search_CrossTenantScope_ReturnsZeroResultsFromOtherTenant`, `GraphScopedSearchIntegrationTests.SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults`, `SyntacticSearchIntegrationTests.SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults`, `SemanticSearchIntegrationTests.SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults`, and `ServerEndpointAuthorizationTests.TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState` (the theory carrying the `/traverse` cross-tenant denial rows; `SearchEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeSearchDependencies` covers the search axes and is retained as Story 20.2 evidence).
- **Command:** `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests`; the two method-specific graph commands and the build-first, canonical-search, and server authorization commands are in the verification table below.
- **Result:** this-pass owning-class run passed 7/7 in 254.358 seconds against one fresh real Aspire/FalkorDB topology after the tenant-B PreviousConfidence obligation. That duration is AC1-authoritative. The rebuilt Release integration-fast TRX satisfied all 19 required surfaces, including the planted-edge control and the exact restart-recovery method; TRX `start=2026-08-15T00:07:50+02:00` is after `TenantIsolationIntegrationTests.cs` (00:02:38+02:00) and `OpenBaoTopologyIntegrationTests.cs` (2026-08-13 15:08:42 +0200). This pass the full lane is green (321 passed, 8 skipped, 0 failed in 19m29s). The prior `/alive` timeout remains the AC4 accepted blocker and is not Story 24.6 proof. Server.Tests three-class gate passed 86/86 in 6.120 seconds on 2026-08-14 (52+6+28, external owner 24.7). That **86** is a dated snapshot, not the current observed total: Story 24.8 later edited the same Server.Tests lane (commit `003fd214`), and live discovery remains blocked by the dirty `references/Hexalith.Builds` pointer. `CiTestInventoryTests` passed 66/66 in 0.252 seconds. Earlier durations in historical rows remain historical.

### Assertion-Sensitivity Evidence

`TenantIsolationIntegrationTests.VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage`
is a mutation control, not cross-tenant access evidence: it writes a tenant B marker literal into tenant
A's own edge, then proves the tenant-local edge-marker assertion fails through tenant A's authenticated
route. It exercises edge-marker sensitivity only; the four node-marker assertions have no equivalent
mutation control. The positive real-backend collision proof remains the evidence that both local node
and edge markers stay tenant-local.

## Verification

| Focused evidence | Command | Owner | Required result | Observed result | Review status |
| :--------------- | :------ | :---- | :-------------- | :-------------- | :------------ |
| Integration Debug build | `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false`; compile fallback: the same command with `-p:NuGetAudit=false` | Murat | The project compiles. If package-audit advisories prevent a warning-free signal, record them and rerun with audit disabled to isolate compilation. | The unpinned build succeeded with 0 errors and two `NU1903` warnings for `SSH.NET` 2025.1.0. The audit-disabled fallback then succeeded with 0 warnings and 0 errors in 49.51 seconds. | passed with advisory 2026-08-13 |
| Server.Tests Debug build | `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` | Murat | Clean build, 0 warnings and 0 errors. | Clean build, 0 warnings and 0 errors. | passed 2026-08-14 |
| Collision-shaped graph fixture (AC1) | `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests` | Murat | Real FalkorDB traversal returns complete, non-degraded local topology and zero foreign node/edge markers for both authenticated tenants. The owning-class duration is AC1-authoritative; a single-method duration is not a substitute because each `dotnet exec` brings up its own Aspire topology. | This-pass owning-class run: 7 total, 0 failed, 0 skipped, 254.358 seconds against one fresh real Aspire/FalkorDB topology after the tenant-B PreviousConfidence obligation. This duration is AC1-authoritative. | passed 2026-08-14 |
| Planted foreign graph edge marker (P1 mutation control) | `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage` | Murat | The authenticated traversal exposes the deliberately planted foreign edge marker, the same collision locality assertion fails on it, tenant B remains fixture-local, and tenant B's collision-edge PreviousConfidence stays null (seed writes null; `BuildUpdateEdgeConfidence` would set it; graph-backed when HTTP omits null). | Covered by the authoritative owning-class run after the tenant-B PreviousConfidence obligation; this is assertion-sensitivity evidence, not cross-tenant access evidence. | passed 2026-08-14 |
| Full owning integration class (authoritative D3 evidence) | `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests` | Code review | All tests in the rewritten class pass, not only the collision methods. | This pass: 7 total, 0 failed, 0 skipped, 254.358 seconds against one fresh real Aspire-provisioned topology after the tenant-B PreviousConfidence obligation; supersedes the earlier 246.564-second figure for current proof. | passed 2026-08-14 |
| Canonical search isolation negatives (AC2 precondition) | `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.GraphScopedSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.SyntacticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.SemanticSearchIntegrationTests` | Murat | All declared cross-tenant search cases pass before and after the all-axis test removal. | Seventh-pass current-binary rerun: 63 total, 0 failed, 0 skipped, 241.613 seconds. | passed 2026-08-13 |
| Story 20.2 denial-before-dependency (AC1 auth boundary) | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` | Murat | Cross-tenant `/traverse` is denied before tenant state, including missing and blank `startNodeId`. | Included in the 2026-08-14 three-class server-gate snapshot below (86 at that date, not the current observed total after Story 24.8); all traverse denial rows pass. | passed 2026-08-14 |
| Verifier structural-only boundary (AC3) | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests` | Murat | `GraphIsolation` issues only `GRAPH.LIST`, cites the content proof, and fails closed when the target database is absent. | Included in the 2026-08-14 three-class server-gate snapshot below (86 at that date, not the current observed total after Story 24.8); structural-only, fail-closed, and backend-unavailable GraphIsolation Details all start with the structural-only prefix. | passed 2026-08-14 |
| Runbook evidence-boundary guard (AC3 docs) | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests` | Murat | Both runbook sections state the structural-only boundary, cite the manifest-bound proof method and build-first command, name Aspire/FalkorDB topology, duration, container runtime, and leftover fixture data, and carry no machine-specific ports; every verifier graph command is `GRAPH.LIST`. | Included in the 2026-08-14 three-class server-gate snapshot below (86 at that date, not the current observed total after Story 24.8); all runbook cases passed. | passed 2026-08-14 |
| Post-OpenBao-restart actor-proxy reconnection (C2) | `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Fixtures.OpenBaoTopologyIntegrationTests.InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars`; current Release integration-fast result in the next row | Murat | The primary Dapr endpoint changes across restart before a real actor call succeeds through the replacement proxy factory. | Current C2 proof is the rebuilt Release integration-fast TRX in the next row: `start=2026-08-15T00:07:50+02:00` after `OpenBaoTopologyIntegrationTests.cs` (2026-08-13 15:08:42 +0200) and `TenantIsolationIntegrationTests.cs` (2026-08-15 00:02:38 +0200). The seventh-pass Debug 262.862s exact-method result is historical only and is not current proof. | passed 2026-08-14 |
| Full required integration-fast lane (P9/P16) | `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 bash ./tools/test.sh --filter "Category=Integration&Category!=IntegrationSlow&Category!=Performance" --configuration Release --no-build --results-directory TestResults/integration-fast`; `python3 tools/verify-integration-fast-coverage.py --results-directory TestResults/integration-fast` | Murat | The Release lane passes on real backends and its TRX contains passing results for the core verifier, positive collision, edge assertion-sensitivity, and post-OpenBao-restart actor-recovery required methods. | This-pass Release rebuild then `--no-build` lane: 329 total, 321 passed, 8 intentionally skipped, 0 failed in 19m29s. Required-surface verification passed all 19 manifest entries, including the three tenant-isolation methods and the exact restart-recovery method. TRX `start=2026-08-15T00:07:50+02:00` is after `TenantIsolationIntegrationTests.cs` (00:02:38+02:00), `OpenBaoTopologyIntegrationTests.cs` (2026-08-13 15:08:42 +0200), and the Release assembly (00:07:46+02:00). The prior `/alive` timeout remains the AC4 accepted blocker and is not Story 24.6 proof. | passed 2026-08-14 |
| Combined server gate | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` | Code review | All three named classes pass together. | 2026-08-14 runner result after a clean Debug rebuild: 86 total, 0 failed, 0 skipped, 6.120 seconds. Equation at that date: create baseline 52 + cumulative story delta +6 + external Story 24.7 delta +28 = 86. That **86** is not the current observed total: Story 24.8 (`003fd214`) later edited the same lane, and live discovery is blocked by the dirty `references/Hexalith.Builds` pointer. | passed 2026-08-14; snapshot only after 24.8 |
| Full Server.Tests regression (historical, before the 2026-08-13 source/test edits) | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll` | Code review | Historical broad-regression evidence only. It is not current proof. The 2026-08-14 three-class snapshot was 86; that figure is not the current observed total after Story 24.8. | Historical result: 2799 total, 0 failed, 1 skipped, 18.803 seconds. The historical 58-case gate is not current proof. | historical pass 2026-08-12 |
| Deferred-work schema gate | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests` | Code review | Every structured deferred entry satisfies the status-specific schema. | Re-executed this pass: 66 total, 0 failed, 0 skipped, 0.252 seconds. | passed 2026-08-14 |
| Story governance gates (story-own derivation) | Story-own derivation into `/tmp/story-24-6-own-paths.txt` using the 2026-08-14 SCP Group-3 command with baseline `0ecdffed0b131d05816306da1c7061eb88bda5bf` and key `24-6-graph-content-level-tenant-isolation-evidence`, excluding the untracked 2026-08-14 SCP worktree limit; `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt`; `python3 tools/check-story-slice-scope.py --story-key 24-6-graph-content-level-tenant-isolation-evidence`; `python3 tools/check-tenant-isolation-evidence.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` | Code review | The derived set matches File List plus the one `Scope-Override:` exclusion; 24.7/pushall paths are auto-attributed and absent; readiness, slice-scope, and tenant-isolation-evidence exit 0. | Eighth-pass closure records the derived set as 19 story-owned paths plus one `Scope-Override:` exclusion. The untracked 2026-08-14 SCP is that proposal's worktree limit and is not credited here. | passed 2026-08-14 |
| Bare readiness fail-closed control | `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence` | Code review | Exit 1 when no changed-file set is supplied for this governed story and include the governed-story empty-set C1 violation. | Exit 1; output included `C1: the changed set is empty for a governed story. An empty set must fail closed rather than pass vacuously.` | passed negative control 2026-08-13 |
| Tooling suites | `python3 -m unittest discover -s tests/tooling/line_endings -p '*_test.py'`; `python3 -m unittest discover -s tests/tooling/integration_fast_coverage -p '*_test.py'`; `python3 -m unittest discover -s tests/tooling/story_review_readiness -p '*_test.py'`; `python3 -m unittest discover -s tests/tooling/tenant_isolation_evidence -p '*_test.py'`; `python3 -m unittest discover -s tests/tooling/story_slice_scope -p '*_test.py'` | Code review | All five suites pass after the required-surfaces and artifact edits. | Re-executed this pass: line endings 4, integration-fast coverage 6, review readiness 45, tenant evidence 41, and story slice scope 20; all OK. | passed 2026-08-14 |
| Epic 23 + NFR8/D29 preservation | `for context_doc in _bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md _bmad-output/initiative-memories/archive-v6/epic-context/epic-25-context.md; do test "$(rg -c -F '## Review Checklist — Epic 23 Ingestion Invariants' "$context_doc")" = 1 || exit 1; for invariant_name in 'Claim-check workflow payloads' 'Captured workflow configuration' 'Chunked semantic vectors' 'Source-payload retention' 'Tenant index readiness' 'Single-operation admission'; do test "$(rg -c "^\\| $invariant_name \\|" "$context_doc")" = 1 || exit 1; done; done; test "$(rg -c NFR8 _bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md)" -ge 1 || exit 1; test "$(rg -c D29 _bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md)" -ge 1 || exit 1` | Murat | Exit 0 for both epic contexts, with `rg -c NFR8` and `rg -c D29` ≥ 1 in epic-24. | Eighth-pass closure: checklist rows hold in both contexts; epic-24 has NFR8=2 and D29=3. | passed 2026-08-14 |

The local Dapr placement and scheduler services were mapped to `localhost:6050` and `localhost:6060`
rather than their default ports, so the Aspire-backed passing commands explicitly supplied those active
addresses. Generic operator instructions in the runbooks explain how to discover and set active local
service addresses without assuming this machine's mappings.

Historical C2 evidence, superseded by the current Release integration-fast TRX rather than the seventh-pass Debug 262.862-second exact-method result: the PR
follow-up exposed a deterministic `integration-fast` baseline defect outside the graph-isolation
implementation: the in-place OpenBao restart refreshed the fixture's raw Dapr client after the sidecar
port rotated but left its actor-proxy factory bound to the retired port. The authorized CI repair now
reconnects both clients and extends the restart test with a post-rotation actor call. A Release build
passed with 0 warnings and 0 errors; the exact restart regression passed 1/1 in 2.5443 minutes; and a
combined run covering that regression plus the two formerly failing actor-dependent classes passed
11 tests with 1 intentional skip in 2.8299 minutes. Those earlier timing and 11-test figures are
historical only and are not the current C2 proof.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-08-12 | create-story | Adoption baseline appended by `code-review` on 2026-08-12. Story 24.6 was authored 2026-08-04 (commit `7b55c62f`) — after the 2026-07-16 phase-ledger policy — but no canonical table was created, so no `create-story` row existed to read. Earlier deltas are not reconstructed. Owner: Murat / Test Architect and Developer. Declared comparison baseline re-set this review to `0ecdffed` (the spec baseline and the true implementation slice); the previous story frontmatter value `e902181d` spanned 24 unrelated commits including the BMAD 6.11.0 migration. | Baseline at `0ecdffed`, **derived arithmetically from the reviewed diff, not from live discovery**: Server.Tests three named classes = **52 test cases**; `TenantIsolationIntegrationTests` = **7 test methods**; the four canonical tenant/search classes = **63 test methods**. Exact command that could not be run: `git worktree add <path> 0ecdffed`, then — inside that worktree — the same `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` and `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class <the three named classes>` invocations recorded in the Verification table, plus the integration-assembly equivalents. Blocker: that historical worktree cannot be built here because it would require uninitialised `references/` submodules. Owner: code review; **accepted 2026-08-12 by Administrator** as a human-accepted blocker (second-pass code review, decision D3 option 1), satisfying the human-acceptance requirement in AC4 and `story-phase-ledger.md`. Consequence: the create baseline is derived, not runner-observed. Reopen trigger: any dispute over the create-to-dev delta. All later rows are runner-derived. | `matched 0/0` against baseline `0ecdffed`: at the adoption baseline the cumulative story-scoped set is empty by construction (`git diff --name-only 0ecdffed..0ecdffed` returns no paths). The first non-empty reconciliation is the `dev-story` row below. No exclusions. |
| 2026-08-12 | dev-story | Implemented the collision-shaped FalkorDB fixture and authenticated dual-tenant traversal, removed the redundant all-axis verifier test after the canonical negatives passed, made the runtime `GraphIsolation` boundary explicit as structural-only with a proof citation, and documented the evidence boundary in both operator runbooks. | Server.Tests three named classes: phase delta **+2 test cases** (52 -> 54; +1 `ServerEndpointAuthorizationTests` InlineData, +1 `OperationalRunbookSetTests` Fact). `TenantIsolationIntegrationTests`: phase delta **-1 test method** (7 -> 6; `VerifyTenant_SearchFromOtherContext_ZeroResultsAcrossAllAxes` removed). Canonical four classes: phase delta **+0 test methods** (63 -> 63). Cumulative story delta at this phase: +2 cases / -1 method / +0 methods. Units are not interchangeable: `54` is theory-expanded xUnit **test cases**, `63` and `6` are **test methods** in a different assembly. Commands: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` for the Server.Tests lane; `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=<placement> MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=<scheduler> DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests` for the owning integration class; and the same runner with `-class ...Tenants.TenantContextEnforcementIntegrationTests -class ...Search.GraphScopedSearchIntegrationTests -class ...Search.SyntacticSearchIntegrationTests -class ...Search.SemanticSearchIntegrationTests` for the canonical four. | Not recorded at the time. Reconciled retrospectively 2026-08-13 against the merged dev-story slice `git diff --name-only 0ecdffed..fdc76064` = 12 paths: all 12 paths, including `_bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md`, belong to that cumulative slice and are declared below. Later review changed the context again but did not remove it from the baseline-to-worktree set. `matched 12/12 at this phase`. No exclusions at this phase. |
| 2026-08-12 | code-review | Adversarial review over `0ecdffed..63387538` — the unsquashed PR #52 branch tip, which is **not reachable from merged history**; its merged equivalent is `0ecdffed..fdc76064`, identical at 12 files, +505/-108. Six layers plus independent parent-side re-execution. 4 decisions resolved and 29 patches applied (an earlier revision of this row said `33`, which double-counted the 4 decisions — they are themselves tagged `[Review][Patch]`): repaired the `deferred-work.md` schema break that failed 2 CI tests, reverted the lossy `epic-24-context.md` regeneration (restoring the `NFR8` and `D29` anchors and the approved-change text), re-based the story to `0ecdffed`, created this ledger and the File List, pinned the cited proof at method scope in `tools/integration-fast-required-surfaces.txt`, covered the previously untested missing-target-graph fail-closed branch, restored the split verifier test, added `/traverse` denial rows for missing and blank `startNodeId`, relocated both runbook headings out of the positions that hijacked following content, and re-derived the Epic AC table against the post-patch worktree. | Review-patch phase delta: Server.Tests three named classes **+4 test cases** (54 -> 58; +2 `TenantIsolationVerifierTests` methods — the restored `VerifyAsync_SingleTenant_PerformsTargetStructuralChecks` split and the new `VerifyAsync_TargetGraphDatabaseMissing_FailsClosed` — and +2 `ServerEndpointAuthorizationTests` InlineData rows). `TenantIsolationIntegrationTests` **+0 test methods** (6 -> 6). Canonical four classes **+0 test methods** (63 -> 63). Cumulative story delta from the create baseline: **+6 test cases** (52 -> 58), **-1 test method** (7 -> 6), **+0 test methods** (63 -> 63). No external same-lane delta: no other owner changed these discovery lanes between phases, so create baseline + cumulative story delta = observed total in every lane. Commands and observed totals are in the Verification table above; the full `Hexalith.Memories.Server.Tests` assembly is 2799 passing / 1 skipped / 0 failed. | `matched 13/13` was measured against the live worktree with `git diff --name-status 0ecdffed` mid-review and is **not reproducible from merged history**; the review patches were committed in `c64e5514`, not `fdc76064`. Reproducible brackets, re-derived 2026-08-13: 12 paths at `git diff --name-only 0ecdffed..fdc76064` (pre-patch) and 16 paths at `git diff --name-only 0ecdffed..HEAD` (post-patch, including the qa-gap-closure slice). No exclusions were declared at this row; the one named exclusion was added at the second `code-review` row below. |
| 2026-08-12 | qa-gap-closure | Recorded as `ci-repair` until 2026-08-13; renamed by third-pass code review because `story-phase-ledger.md` enumerates exactly `create-story`, `correct-course`, `dev-story`, `qa-gap-closure`, and `code-review`, and this phase is story-bound gap-closure on a failing test lane. PR #53 reproduced the same post-OpenBao-restart actor connection failures in two independent GitHub runners. Reconnected the fixture's state client and actor-proxy factory together whenever the primary Dapr endpoint rotates, then required the restart regression to complete a real actor call. | Named unit: **test methods** in `Hexalith.Memories.IntegrationTests`. Existing test strengthened rather than added, so phase delta **+0 test methods** in every lane; the Server.Tests lane was untouched at **58 test cases** and `TenantIsolationIntegrationTests` at **6 test methods**. Cumulative story delta from the create baseline is therefore unchanged at **+6 test cases** (52 -> 58), **-1 test method** (7 -> 6), **+0 test methods** (63 -> 63). Release build: 0 warnings/errors. Exact restart regression: **1 passed** (2.5443 min). Combined repair lane: **11 passed, 1 intentionally skipped, 0 failed** (2.8299 min). The exact invocations were not captured at the time; the reproducible equivalent for the restart regression is `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Fixtures.OpenBaoTopologyIntegrationTests.InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars`. Owner: Murat / Test Architect and Developer. Consequence: the repair-lane totals are attested, not re-derivable from a recorded command. Reopen trigger: any dispute over the +0 delta, or any further change to `AspireIngestionPipelineFixture.cs`. | `matched 15/15` against baseline `0ecdffed` using `git diff --name-only 0ecdffed..HEAD`, plus **1 named exclusion** recorded under `### File List Exclusions` (`tests/tooling/bmad_customization/bmad_customization_test.py`, owner `spec-update-bmad-6-10-1n49-2026-08-04`). The cumulative set is 16 paths; 15 are declared and 1 is excluded with owner and reason. Added 2 exact forbidden-default test paths to File Scope and File List under the human-authorized CI repair. |
| 2026-08-12 | code-review | Second-pass adversarial review over `0ecdffed..c64e5514` (16 files, +750/-111) with six layers plus independent parent-side re-execution, run after PR #52 and PR #53 merged. The first-pass review had been performed against `63387538`, a commit no longer reachable from `main`. 3 decisions resolved by Administrator (D1 named exclusion, D2 multi-checkpoint ratification, D3 human-accepted baseline blocker); 15 patch findings recorded as open action items in the linked spec at the reviewer's election. No test or source file was modified in this phase. | Review-patch phase delta **+0** in every lane: this phase changed only governance records, and `git diff --name-only` returns 4 `_bmad-output` artifacts with no `tests/` or `src/` path. Server.Tests three named classes re-verified runner-derived after a clean Debug rebuild (0 warnings, 0 errors): **58 test cases**, 0 failed, 0 skipped, 6.870 seconds, agreeing with the `code-review` row above and refuting the stale pre-patch assembly. Cumulative story delta from the create baseline is unchanged: **+6 test cases** (52 -> 58), **-1 test method** (7 -> 6), **+0 test methods** (63 -> 63). No external same-lane delta. Command: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. The integration lanes were not re-run this phase because no integration test file changed; reopen trigger is any change under `tests/Hexalith.Memories.IntegrationTests/`. | `matched 15/15` against baseline `0ecdffed` using `git diff --name-only 0ecdffed..HEAD`, plus **1 named exclusion** under `### File List Exclusions` (decision D1). Verified by `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file <cumulative>` reporting `C1: all 16 changed paths are declared` and exiting 0. |
| 2026-08-13 | code-review | Third-pass verification-focused review, scope chosen by Administrator: verify the fifteen open second-pass patch findings against the current worktree, re-run every governance gate and Epic AC command independently, and hunt only for what P1-P15 did not cover. No review layers were launched. Thirteen of fifteen findings confirmed and applied; **P1** restated with its failure scenario withdrawn as refuted (the assertions do fail closed on an empty traversal — it is a missing negative control, not an open leak); **P3** discharged by the status revert; **P6** confirmed but overstated (`12 files, +505/-108` is exact for the merged range `0ecdffed..fdc76064`). Six new findings: N1, N2, N3, N5 and N6 applied, N4 open as a human decision. The only source change this phase is **N5**, a repair to the AC3 source-level guard, which had been vacuous: it counted every `ExecuteAsync` literal (including `FT.INFO`) before filtering to `GRAPH.`-prefixed commands, so deleting every `GRAPH.LIST` call left it green. Renamed the non-canonical `ci-repair` phase row to `qa-gap-closure`. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane: N5 rewrote assertions inside an existing `[Fact]` and added no test. Server.Tests three named classes re-measured runner-derived after a clean Debug build (0 warnings, 0 errors): **58 test cases**, 0 failed, 0 skipped, 7.896 s — unchanged from the previous row. `TenantIsolationIntegrationTests` re-measured against the real Aspire/FalkorDB topology: **6 test methods**, 0 failed, 0 skipped, 16.008 s. Canonical four classes **63 test methods**, not re-run this phase because no file under `tests/Hexalith.Memories.IntegrationTests/Search/` or `.../Tenants/TenantContextEnforcementIntegrationTests.cs` changed; reopen trigger is any change to those files. `CiTestInventoryTests` re-measured at **66 test cases** — a record correction, not a delta: the previously recorded `65` was never the discovered total, and `tests/Hexalith.Memories.Cli.Tests` is unchanged across this story's entire range. Cumulative story delta from the create baseline is unchanged: **+6 test cases** (52 -> 58), **-1 test method** (7 -> 6), **+0 test methods** (63 -> 63). No external same-lane delta. Commands: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`; and `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests`. | `matched 15/15` against baseline `0ecdffed` using `git diff --name-only 0ecdffed..HEAD` combined with the uncommitted worktree, plus **1 named exclusion** under `### File List Exclusions` (decision D1). This phase changed four already-declared paths (`24-6-...md`, `spec-24-6-...md`, `deferred-work.md`, `OperationalRunbookSetTests.cs`) and introduced no new path, so the cumulative set is unchanged at 16. Verified by `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file <cumulative>` reporting `C1: all 16 changed paths are declared` and exiting 0. |
| 2026-08-13 | qa-gap-closure | Closed P1 by adding `VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage`. The negative control preserves the graph-scoped relationship-ID collision, writes tenant B's edge marker into tenant A through the parameterized graph query builder, traverses tenant A through the authenticated route, and proves the existing locality assertion rejects the foreign marker. The assertion now carries an edge-marker-specific failure message. No production source changed. | Phase delta: `TenantIsolationIntegrationTests` **+1 test method** (6 -> 7); Server.Tests remains **58 test cases** and the canonical four classes remain **63 test methods**. Cumulative story delta from the create baseline is now **+6 test cases** (52 -> 58), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). IntegrationTests Debug build: 0 warnings/errors. Negative control: **1/1 passed** in 190.569 s. Unchanged positive collision proof: **1/1 passed** in 209.076 s. Full owning class against real Aspire/FalkorDB: **7/7 passed** in 214.351 s. Server structural/runbook/authorization gate after a clean Debug build: **58/58 passed** in 6.868 s. Exact invocations are recorded in the Verification table above. | `matched 15/15` against baseline `0ecdffed` using the 16-path story-scoped cumulative set, plus **1 named exclusion** under `### File List Exclusions`. This phase changed three already-declared paths (`24-6-...md`, `spec-24-6-...md`, and `TenantIsolationIntegrationTests.cs`) and introduced no new path. The raw baseline diff also contains the three `references/Hexalith.Builds`, `references/Hexalith.EventStore`, and `references/Hexalith.FrontComposer` pointer updates from later dependency-only commit `09b3eb61`; they are external to Story 24.6 and excluded from this ledger. Readiness passes for the resulting 16-path story set. |
| 2026-08-13 | code-review | Build-workflow fourth pass: three context-free layers reviewed the complete baseline-to-worktree diff. N4 was resolved by the Administrator's recommended option, leaving only C1/C2 as owned checkpoints and keeping the customization fixture solely as the externally owned exclusion. The planted-foreign-marker control was pinned as its own required `integration-fast` method surface. Abbreviated evidence commands were expanded to exact invocations. Repeated known boundaries and externally owned dependency changes were rejected rather than duplicated in the deferred ledger. | Named units and per-lane totals: Server.Tests three-class **test cases** 58 -> 58; `TenantIsolationIntegrationTests` **test methods** 7 -> 7; canonical four-class **test methods** 63 -> 63. Phase delta **+0 test cases / +0 test methods** in every lane. Cumulative story delta from the create baseline: **+6 test cases** (52 -> 58), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane delta: none; no other owner changed these discovery lanes in this phase. Post-patch tooling: `integration_fast_coverage` 6/6, `line_endings` 4/4, `story_review_readiness` 45/45, `tenant_isolation_evidence` 41/41, `story_slice_scope` 20/20. Exact commands: `python3 -m unittest discover -s tests/tooling/integration_fast_coverage -p '*_test.py'`; the same invocation for `line_endings`, `story_review_readiness`, `tenant_isolation_evidence`, and `story_slice_scope`; `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file <16-path-story-set>`; and `git diff --check`. The real-backend P1 1/1 and full owning class 7/7 were carried from the preceding phase because no C# source changed during this review. | `matched 15/15` against baseline `0ecdffed` using the 16-path story-scoped cumulative set, plus **1 named exclusion** under `### File List Exclusions`. No new path was introduced. |
| 2026-08-13 | code-review | Fifth-pass adversarial review over the full raw `0ecdffed..HEAD` range at **19 paths** — scope chosen by the Administrator over the story-scoped 16 so the submodule-exclusion claim was audited rather than accepted on the record. Six context-free layers (blind hunter, edge-case hunter, verification-gap, acceptance auditor, historical-slice guard, story-phase-ledger auditor) plus independent parent-side re-execution. **The review was not chunked:** the complete 1594-line diff was reviewed in this single invocation, so no chunk remains outstanding. 39 live findings: 4 decisions (all resolved by the Administrator this session), 21 patches, 7 deferred, 7 dismissed; the 4 resolved decisions convert to patches for **25 open patch items**. The Administrator elected to leave every patch as an action item, so **no source, test, or governance defect was repaired this phase**. AC1 was confirmed to hold in substance: the collision fixture proves content-level tenant isolation against a real FalkorDB backend through authenticated per-tenant routes. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane — no test or source file changed this phase; the only edits are `spec-24-6-...md`, this artifact, and `sprint-status.yaml`. Runner-derived at HEAD, independently re-executed rather than cited: Server.Tests three named classes **58 test cases**, 0 failed, 0 skipped, 8.905 s; `CiTestInventoryTests` **66 test cases**, 0 failed; tooling suites 4 / 6 / 45 / 41 / 20, all OK. `TenantIsolationIntegrationTests` **7 test methods** by static `[Fact]` count; the class was **not** executed this phase — its recorded durations are internally inconsistent and are open as F5-D3/F5-P9. Canonical four classes **63 test methods**, not re-run because no file under those paths changed; reopen trigger is any change to them. Cumulative story delta from the create baseline unchanged: **+6 test cases** (52 -> 58), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). No external same-lane delta: the three submodule pointer bumps in `09b3eb61` moved no measured lane — the live 58 was measured at HEAD, which already contains them. Commands: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests`; `python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py'` for `line_endings`, `integration_fast_coverage`, `story_review_readiness`, `tenant_isolation_evidence`, `story_slice_scope`. | **matched 16/19 — not reconciled; fail-closed for `done`.** The 15 paths declared in `## File List` plus the 1 machine-readable `### File List Exclusions` bullet account for 16 of the 19 raw cumulative paths; 3 remain unaccounted. Declared comparison baseline `0ecdffed`; evidence `git diff --name-only 0ecdffed..HEAD` = **19 paths**. 15 are declared in `## File List` and 1 (`bmad_customization_test.py`) carries a machine-readable `### File List Exclusions` bullet. `references/Hexalith.Builds`, `references/Hexalith.EventStore`, and `references/Hexalith.FrontComposer` are excluded **in prose only** and carry no exclusion bullet, so under `story-phase-ledger.md:118-131` they are not exempt: `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file <raw 19-path set>` exits **1**, naming exactly those three. The curated 16-path form exits 0 (`C1: all 16 changed paths are declared.`), but a curated input is not a reconciliation. This phase changed four already-declared paths (`24-6-...md`, `spec-24-6-...md`, `sprint-status.yaml`, `deferred-work.md`) and introduced no new path. Blocker: the three submodule paths carry no exclusion bullet. Owner: code review. Consequence: the cumulative File List is not reconciled, so `done` is blocked. Reopen trigger: F5-P1 is applied and readiness re-runs green against the raw 19-path set. |
| 2026-08-13 | qa-gap-closure | Applied all 25 fifth-pass patches arising from D1-D4 and F5-P1-P21 and submitted them for review: restored the verifier-wide contract while keeping graph qualification method-local; bound operator citations to the required-surface manifest; guarded every verifier `GRAPH.*` token and received call; pinned HTTP-visible AC3 details, endpoint rotation, and all four Story 24.6 required methods; repaired C1/C2, Epic 23, deferred, proposal, review-anchor, File List, and status evidence. Story closure remains in review. | Named units and per-lane totals: Server.Tests three-class **test cases** 58 -> 58; `TenantIsolationIntegrationTests` **test methods** 7 -> 7; canonical four-class **test methods** 63 -> 63; phase delta **+0 test cases / +0 test methods** because existing tests were strengthened. Cumulative story delta remains **+6 test cases** (52 -> 58), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane delta: none. Exact evidence: clean Debug builds; final review-patch three-class server command **58/58** in 9.978s; CLI inventory **66/66** in 0.392s; restart method **1/1** in 154.439s; authoritative owning class **7/7** in 243.340s; Release integration-fast command **321 passed / 8 skipped / 0 failed** in 21m09s, followed by required-surface verification passing all 19 manifest entries; tooling suites **4/6/45/41/20**, all green. | Historical record corrected by sixth-pass review: the raw file must be generated with `{ git diff --name-only 0ecdffed..HEAD; git diff --name-only HEAD; git ls-files --others --exclude-standard; } \| sort -u`; the index-blind form previously recorded here omitted staged-only paths and is not completion evidence. The final index-aware result is recorded by the seventh-pass row. |
| 2026-08-13 | code-review | Sixth-pass adversarial closure review over the uncommitted fifth-pass closure delta (`git diff HEAD`, 15 files, +476/-154). `HEAD` (`3e92ca36`) is tree-identical to `1d2862f4`, so the whole reviewed delta is uncommitted. Six context-free layers (blind hunter, edge-case hunter, verification-gap, acceptance auditor, historical-slice guard, story-phase-ledger auditor) plus independent parent-side re-execution. **The review was not chunked:** the complete 1103-line diff was reviewed in this single invocation, so no chunk remains outstanding. 33 live findings: 1 decision (resolved this session by the Administrator, option (a) - the ratified C1 boundary is edge-only), 25 patches, 3 deferred, 4 dismissed; the resolved decision converts to patch F6-P26 for **26 open patch items**. The Administrator elected to leave every patch as an action item, so **no source, test, or governance defect was repaired this phase** beyond appending this record and the deferred entries. AC1 was re-confirmed to hold in substance against the real FalkorDB backend. A stale-integration-evidence hypothesis was raised and **refuted**: an ASCII `strings` probe gave a false negative because .NET stores literals as UTF-16; re-probed with `strings -el` and positive controls, both integration assemblies carry this diff's new assertion literals. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane - no test or source file changed this phase; the only edits are `spec-24-6-...md`, `deferred-work.md`, this artifact, and `sprint-status.yaml`. Runner-derived at the current worktree, independently re-executed rather than cited: Server.Tests three named classes **58 test cases**, 0 failed, 0 skipped, 17.375 s (assembly built 15:09:44, after the 15:08:42 source edits); `CiTestInventoryTests` **66 test cases**, 0 failed, re-run after the deferred-work append; tooling suites 4 / 6 / 45 / 41 / 20, all OK; required-surface manifest 19 entries with `verify-integration-fast-coverage.py` exit 0 against the on-disk TRX (329 total, 321 passed, 0 failed). `TenantIsolationIntegrationTests` **7 test methods**, not executed this phase because no integration source changed; reopen trigger is any change under `tests/Hexalith.Memories.IntegrationTests/`. Canonical four classes **63 test methods**, not re-run for the same reason. Cumulative story delta from the create baseline unchanged: **+6 test cases** (52 -> 58), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). No external same-lane delta. Commands: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests`; `python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py'`. | Sixth-pass evidence used the correct index-aware command and established the then-current 24-path set. Four later, externally owned paths are now present in the baseline-to-worktree range and are reconciled by seventh-pass exclusions; the final count and gate result are recorded in the next row. The bare `--story-key` form exits **1** when the changed set is empty and is not affirmative completion evidence. |
| 2026-08-13 | code-review | Seventh-pass `bmad-build` review applied all 26 sixth-pass patch items, then repaired the newly exposed allocation-failure disposal and deferred-work schema defects. Three required context-free layers reviewed the complete baseline-to-worktree diff. No intent gap or bad-spec loopback was found. Repeated pre-existing boundaries were rejected or retained in their existing deferred homes; node-marker mutation sensitivity and FalkorDB timeout result-shaping remain explicitly deferred. | Named units and per-lane totals: Server.Tests three-class **test cases** 58 -> 58; `TenantIsolationIntegrationTests` **test methods** 7 -> 7; canonical four-class **test methods** 63 -> 63; phase delta **+0 test cases / +0 test methods**. Cumulative story delta from the create baseline: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane delta was not yet recorded at this row; the later eighth-pass measurement at HEAD named the +28 Story 24.7 delta. Exact commands: IntegrationTests Debug build (two `NU1903` advisories; audit-disabled fallback clean); `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050 MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060 DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests` and the collision, canonical-four, and restart-method variants; `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then the three-class server gate; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests`; `python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py'`. Observed: owning class **7/7**; positive collision **1/1** in 15.572s (not AC1-authoritative); canonical four **63/63** in 241.613s; restart **1/1** in 262.862s; Server.Tests **58/58** in 8.333s; CLI inventory **66/66** in 0.569s; tooling **4/6/45/41/20**. | Historical seventh-pass File List used the raw 30-path union plus twelve exclusions. That reconciliation is superseded by the eighth-pass closure story-own derivation below. |
| 2026-08-13 | correct-course | Retrospective E-D3 row for the 2026-08-13 success-criterion rewrite. The approved-change proposal and `epics.md` Story 24.6 block were amended from one independent outcome to the ratified two-checkpoint C1/C2 umbrella. That rewrite is the `correct-course` phase `story-phase-ledger.md:8-16` requires when an approved sprint change lands between creation and later development; it was previously folded into the 2026-08-13 `qa-gap-closure` row. No implementation, test, or runbook source changed in this recording. | Phase delta **+0 test cases / +0 test methods** in every lane — planning-artifact rewrite only; no test or source file changed. This phase did not run discovery and does not invent a new total. Comparable snapshot is the surrounding 2026-08-13 runner-derived Server.Tests three-class **58 test cases** from command: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. Cumulative story delta unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). Blocker: discovery was not re-run because this row records the C1/C2 planning rewrite only. Owner: code review. Consequence: this row adds no count delta. Reopen trigger: any dispute that the success-criterion rewrite changed a measured test lane. | Retrospective recording of the `epics.md` and approved-change-proposal amendments. File List reconciliation for those paths is owned by the later story-own derivation row. |
| 2026-08-14 | code-review | Eighth-pass adversarial review over the Administrator-selected range `0ecdffed..7963579c` (29 files, +2113/-170, 2898 diff lines) — Story 24.6's own cumulative slice, deliberately isolated from Story 24.7's later commits so the reviewed range carries no external-story contamination. **The review was not chunked:** the complete diff was reviewed in this single invocation, so no chunk remains outstanding. Six context-free layers (blind hunter, edge-case hunter, verification-gap, acceptance auditor, historical-slice guard, story-phase-ledger auditor) plus independent parent-side re-execution. AC1, AC2, and AC3 were re-confirmed to hold in substance against the real FalkorDB backend. 38 live findings: 5 decisions (all resolved by the Administrator this session), 24 patches, 4 deferred, 5 dismissed; the 5 resolved decisions convert to patches for **29 open patch items**. The Administrator elected to leave every patch as an action item, so **no source, test, or governance defect was repaired this phase** beyond appending the eighth-pass findings, the recorded decisions, the deferred entries, and this row. Four fail-closed blockers were newly established: the `epic-24-context.md` NFR8/D29 anchor loss recurred at `cb8e960f` after Decision D1 had restored it; the required `integration-fast` evidence was produced from binaries that predate the assertions it certifies; the cumulative File List is unreconciled at 30 of 34 raw paths; and the recorded Server.Tests lane total is stale by an unrecorded external delta. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane — no source or test file changed this phase; the only edits are `spec-24-6-...md`, `deferred-work.md`, this artifact, and `sprint-status.yaml`. Runner-derived at HEAD (`30104162`), independently re-executed rather than cited: Server.Tests three named classes **86 test cases**, 0 failed, 0 skipped, 9.145 s — **not the 58 recorded by every prior row**. **External same-lane delta +28 test cases**, owner `24-7-tenant-configured-vector-dimension-verification` (commits `0f577c48`, `dc5fde62`), which added tests to `TenantIsolationVerifierTests.cs` (+639/-9 beyond the reviewed tip) and `ServerEndpointAuthorizationTests.cs` (+23/-0). The equation now closes as create baseline **52** + cumulative story delta **+6** + external delta **+28** = **86 observed**; prior rows asserting "no external same-lane delta" are false at HEAD and are corrected by patch item E-P4. `CiTestInventoryTests` **66 test cases**, 0 failed, re-run after the deferred-work append. Tooling suites **4 / 6 / 45 / 41 / 20**, all OK, re-run after the artifact edits. `TenantIsolationIntegrationTests` **7 test methods** by static `[Fact]` count at the reviewed tip; **not executed this phase** because no integration source changed in this phase — reopen trigger is any change under `tests/Hexalith.Memories.IntegrationTests/`. Canonical four classes **63 test methods**, not re-run for the same reason. Cumulative story delta from the create baseline unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). Exact commands: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` (0 warnings, 0 errors) then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests`; and `python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py'` for `line_endings`, `integration_fast_coverage`, `story_review_readiness`, `tenant_isolation_evidence`, and `story_slice_scope`. | **matched 30/34 — not reconciled; fail-closed for `done`.** Declared comparison baseline `0ecdffed`; evidence `{ git diff --name-only 0ecdffed..HEAD; git diff --name-only HEAD; git ls-files --others --exclude-standard; } \| sort -u` = **34 paths**. The 18 paths declared in `## File List` plus the 12 machine-readable `### File List Exclusions` bullets account for 30; **four remain unaccounted**: `_bmad-output/initiative-memories/archive-v6/build-records/24-7-tenant-configured-vector-dimension-verification.md`, `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-7-tenant-configured-vector-dimension-verification.md`, and `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` (owner `24-7-tenant-configured-vector-dimension-verification`, commits `0f577c48` and `dc5fde62`), plus `_bmad-output/implementation-artifacts/spec-pushall-sync-2026-08-14.md` (owner `spec-pushall-sync-2026-08-14`, commit `30104162`). `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file <raw 34-path set>` exits **1**, naming exactly those four; slice-scope and tenant-isolation-evidence both exit 0. This phase changed two already-declared paths (`spec-24-6-...md`, `deferred-work.md`) plus this artifact and `sprint-status.yaml`, and introduced no new path. Blocker: the four paths carry no exclusion bullet, so under `story-phase-ledger.md:118-131` they are not exempt. Owner: code review. Consequence: the cumulative File List is not reconciled, so `done` is blocked. Reopen trigger: patch item E-P3 is applied and readiness re-runs green against the story-own derived set. |
| 2026-08-14 | qa-gap-closure | Applied every Administrator-resolved eighth-pass decision and patch: AC5 after AC4; AC3 amended to the D4 split; E-D4 tension recorded; verifier failure/unavailable GraphIsolation Details prefixed; source guard skips `bin`/`obj` and matches `sealed`/`partial` either order; received-call guard stringifies first args; planted-edge control re-traverses tenant B; constant-vs-constant helper assert dropped; runbooks name Aspire/FalkorDB topology, duration, container runtime, and leftover fixture data; File List re-reconciled under story-own-commit derivation (proposal G) with one `Scope-Override:` exclusion; eleven concurrent-work bullets removed; 52+6+28=86 recorded; epic-24 banner restored; NFR8/D29 preservation loop extended; fifth-pass HCC/Slice Proof added; deferred schema and stale rationales repaired; proposal status unblocked from backlog. | Named units and per-lane totals: Server.Tests three-class **test cases** 86 -> 86; `TenantIsolationIntegrationTests` **test methods** 7 -> 7; canonical four-class **test methods** 63 -> 63; phase delta **+0 test cases / +0 test methods** because existing tests were strengthened. Cumulative story delta unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane delta **+28 test cases**, owner `24-7-tenant-configured-vector-dimension-verification`. Equation: 52 + 6 + 28 = 86. Exact Server.Tests command: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` (0 warnings, 0 errors) then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` — **86 total**, 0 failed, 0 skipped, 6.540 s. Integration-lane rebuild and TRX recency evidence are recorded in Verification after the Release `--no-build` run. | Story-own derivation against baseline `0ecdffed` is **19 owned paths plus one `Scope-Override:` exclusion** (`tests/tooling/bmad_customization/bmad_customization_test.py`). That N is not the SCP's older 18+1 `matched 19/19` meaning (18 owned + 1 exclusion). E-D2 is satisfied by derivation: concurrent 24.7/pushall/submodule paths are auto-attributed. The untracked `_bmad-output/initiative-memories/sprint-change-proposal-2026-08-14-story-own-commit-file-list-scoping.md` is that proposal's stated worktree limit and is not credited here. |
| 2026-08-16 | code-review | Ninth-pass adversarial review over the full cumulative story-owned diff (19 paths, +3227/-163 lines, 4073 diff lines) against baseline `0ecdffed`. Six context-free layers plus independent parent-side re-execution. AC1, AC2, and AC3 re-confirmed in substance against the real FalkorDB backend. 19 raw findings evaluated across 6 layers: 0 decisions, 5 patches (left as open action items in `spec-24-6-eighth-pass-action-item-closure.md` per Administrator election), 0 deferred, 14 dismissed as noise/pre-existing/handled. No source, test, or governance defect was repaired this phase; the 5 patch action items remain open. Story remains in review. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane — no test or source file was modified this phase. Named units: `TenantIsolationIntegrationTests` **test methods** 7 -> 7; canonical four-class **test methods** 63 -> 63. Cumulative story delta from create baseline unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane delta **+28 test cases**, owner `24-7-tenant-configured-vector-dimension-verification`. The 2026-08-14 equation `52 + 6 + 28 = 86` is a dated snapshot cited here, not a this-phase observation. Exact command that was not executed this phase: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. Blocker: this cell originally omitted both the command and a blocker quintet; the following `qa-gap-closure` row records the dirty `references/Hexalith.Builds` pointer that still prevents live discovery. Owner: code review. Consequence: ninth-pass **86** is not a runner-derived this-phase total. Reopen trigger: live three-class discovery succeeds. | Story-own derivation against baseline `0ecdffed` is **19 owned paths plus one `Scope-Override:` exclusion** (`tests/tooling/bmad_customization/bmad_customization_test.py`). Matched 19/19 against declared File List with 1 named exclusion. Readiness check `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` exits 0. |
| 2026-08-16 | qa-gap-closure | Applied the five ninth-pass Story 24.6 patches: closure status, current sprint evidence, W6 resolution, canonical historical/slice context, and chronological phase ordering. No source or test file changed. | Phase delta **+0 test cases / +0 test methods**. Cumulative story delta unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane delta **+28 test cases**, owner `24-7-tenant-configured-vector-dimension-verification`. Last runner-derived snapshot remains the 2026-08-14 **86** (52+6+28). This phase did not observe a total. Do not treat **86** as a this-phase observation. CLI inventory passed **66/66**; tooling suites passed **4/6/45/41/20**; sprint YAML parsed and `git diff --check` was clean. Discovery command: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. Blocker: the required Server.Tests build was blocked before execution by three obsolete Redis constructor errors and `SER301` under the concurrently dirty `references/Hexalith.Builds` pointer. Owner: Murat / Test Architect and Developer. Consequence: live Server.Tests discovery count agreement was unproven at this phase; cumulative delta remains derived. Reopen trigger: `references/Hexalith.Builds` pointer restored/rebuilt and `Hexalith.Memories.Server.Tests` compiles clean. | Story-own derivation against baseline `0ecdffed` is **19 owned paths plus one `Scope-Override:` exclusion** (`tests/tooling/bmad_customization/bmad_customization_test.py`). `matched 19/19` against declared File List with 1 named exclusion. Readiness check `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` exits 0. Uncurated raw worktree union produces 25 paths due to concurrent 24.7/24.8 and submodule paths. Story remains in review until uncurated gate and build run clean. |
| 2026-08-17 | code-review | Tenth-pass adversarial review over the full cumulative story-owned diff (19 paths, +4057/-177 lines, 4998 diff lines) against baseline `0ecdffed`. Six context-free layers (blind hunter, edge-case hunter, verification-gap, acceptance auditor, historical-slice guard, story-phase-ledger auditor) plus independent parent-side re-execution. AC1, AC2, and AC3 re-confirmed in substance against the real FalkorDB backend. 15 raw findings evaluated across layers: 0 decisions, 0 patches, 0 deferred, 15 dismissed (pre-existing verifier patterns, ratified boundaries, test-internal mock checks). No source, test, or governance defect was identified; clean review with all layers passed. Story remains in review. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane — no test or source file was modified this phase. Named units: `TenantIsolationIntegrationTests` **test methods** 7 -> 7; canonical four-class **test methods** 63 -> 63. Cumulative story delta from create baseline unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane owners: `24-7-tenant-configured-vector-dimension-verification` (measured **+28** on 2026-08-14) and `24-8-semantic-isolation-key-family-classification` (commit `003fd214`; additional same-lane edits after that snapshot; delta not runner-derived). The 2026-08-14 equation `52 + 6 + 28 = 86` is a dated snapshot only and is **not** the current observed total. Do not treat **86** as live discovery. CLI inventory passed **66/66**; tooling suites passed **4/6/45/41/20**. Discovery command: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. Blocker: the required Server.Tests build is blocked before execution by obsolete Redis constructor usages and `SER301` under the dirty `references/Hexalith.Builds` submodule pointer. Owner: Murat / Test Architect and Developer. Consequence: live Server.Tests discovery count agreement was unproven at this phase; cumulative delta remains derived. Reopen trigger: `references/Hexalith.Builds` pointer restored/rebuilt and `Hexalith.Memories.Server.Tests` compiles clean. | Story-own derivation against baseline `0ecdffed` is **19 owned paths plus one `Scope-Override:` exclusion** (`tests/tooling/bmad_customization/bmad_customization_test.py`). `matched 19/19` against declared File List with 1 named exclusion. Readiness check `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` exits 0. |
| 2026-08-18 | code-review | Eleventh-pass adversarial review of **chunk 1 of 2** (code, tests, operator docs; 10 File List paths vs `0ecdffed`). Six layers. Administrator resolved Decision 1 as **option 2**: keep path-level 24.6 File List ownership; name 24.7 and 24.8 as external same-lane owners; do not absorb their ACs; do not revert their hunks. Applied the three selected patches: stop publishing **86** as the current observed total; backfill the ninth-pass Test count command/blocker quintet; replace invented `correct-course` 58 with `phase delta +0` citing the surrounding runner command (row not reordered; append-only) **[corrected 2026-08-29 by twelfth-pass code review: the row's table position WAS changed — it moved from immediately after the eighth-pass 2026-08-14 row to immediately before it, restoring chronological order per this same patch's intent; "not reordered" was inaccurate, but the reposition itself is the sanctioned fix this patch item called for]**. Chunk 2 (story/spec/ledger artifact review) is outstanding, so this row is intermediate and cannot finalize the ledger or set `done`. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane — ledger/record repairs only; no test or source file changed. Cumulative story delta unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane owners: `24-7-tenant-configured-vector-dimension-verification` (measured **+28** on 2026-08-14) and `24-8-semantic-isolation-key-family-classification` (commit `003fd214`; additional same-lane edits; delta not runner-derived). The 2026-08-14 equation `52 + 6 + 28 = 86` remains a dated snapshot only. Exact command: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. Blocker: the required Server.Tests build is blocked before execution by obsolete Redis constructor usages and `SER301` under the dirty `references/Hexalith.Builds` submodule pointer. Owner: Murat / Test Architect and Developer. Consequence: live Server.Tests discovery count agreement remains unproven; this phase invents no replacement total. Reopen trigger: `references/Hexalith.Builds` pointer restored/rebuilt, `Hexalith.Memories.Server.Tests` compiles clean, and chunk 2 of this review is complete. | Story-own derivation against baseline `0ecdffed` is **19 owned paths plus one `Scope-Override:` exclusion** (`tests/tooling/bmad_customization/bmad_customization_test.py`). `matched 19/19` against declared File List with 1 named exclusion. 24.7/24.8 hunks inside those paths remain external same-lane owners (Decision 1 option 2). Readiness check `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` exits 0 (`C1: all 19 changed paths are declared.` / `Story review readiness validation passed.`). Bare `--story-key` form exits 1 (`C1: the changed set is empty for a governed story`). Intermediate chunk: File List membership for chunk 1 paths is complete; chunk 2 artifacts are not yet reviewed. |
| 2026-08-18 | code-review | Eleventh-pass adversarial review of **chunk 2 of 2** (governance and planning artifacts; 9 File List paths vs `0ecdffed`). Six layers. Applied all 8 Chunk 2 patches: canonical spec frontmatter status set to review and iteration 11; AC5 added to spec acceptance criteria; C2 and integration-fast commands added to spec; 24.3-GRAPH-CONTENT-EVIDENCE deferred duration updated to 254.358s on 2026-08-14; eighth-pass deferred work entries (24.6-F8-W5 through W10) formatted into canonical structured schema; Spec Change Log and Code Map updated in spec; sprint-status.yaml inline comment updated. Both chunks 1 and 2 of eleventh pass are now complete. Story remains in review pending live clean build of Server.Tests. | Review-patch phase delta **+0 test cases / +0 test methods** in every lane — governance and spec repairs only; no test or source file changed. Cumulative story delta unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). External same-lane owners: `24-7-tenant-configured-vector-dimension-verification` (measured **+28** on 2026-08-14) and `24-8-semantic-isolation-key-family-classification` (commit `003fd214`; additional same-lane edits; delta not runner-derived). The 2026-08-14 equation `52 + 6 + 28 = 86` remains a dated snapshot only. Exact command: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` then `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests`. Blocker: the required Server.Tests build is blocked before execution by obsolete Redis constructor usages and `SER301` under the dirty `references/Hexalith.Builds` submodule pointer. Owner: Murat / Test Architect and Developer. Consequence: live Server.Tests discovery count agreement remains unproven; this phase invents no replacement total. Reopen trigger: `references/Hexalith.Builds` pointer restored/rebuilt and `Hexalith.Memories.Server.Tests` compiles clean. | Story-own derivation against baseline `0ecdffed` is **19 owned paths plus one `Scope-Override:` exclusion** (`tests/tooling/bmad_customization/bmad_customization_test.py`). `matched 19/19` against declared File List with 1 named exclusion. Both review chunks (chunk 1 code/tests/docs: 10 paths; chunk 2 governance/planning: 9 paths) are complete. Readiness check `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` exits 0 (`C1: all 20 changed paths are declared.` / `Story review readiness validation passed.`). Bare `--story-key` form exits 1 (`C1: the changed set is empty for a governed story`). |
| 2026-08-29 | code-review | Twelfth-pass adversarial review of commit `7b3f29ce` (the first real commit of the eighth-through-eleventh-pass closure work; diff vs parent `cacb1398`, 11 files, +201/-21) against baseline `0ecdffed`. Six context-free layers plus independent parent-side re-execution. 5 live findings: 1 decision, 4 patches, 0 deferred, 6 dismissed. **Decision resolved by the Administrator (2026-08-29, option a):** the six `references/*` gitlink pointer bumps bundled into this commit were confirmed deliberate. Reopen-trigger test executed as the resolution's own condition: `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false` now succeeds with **0 warnings, 0 errors** (previously blocked by obsolete Redis constructor usages and `SER301`) — the `Hexalith.Builds` bump resolves the blocker every ninth/tenth/eleventh-pass row named. File List reconciled to include the six gitlink paths (see File List below); this satisfies the Ask-First record this decision required. | Live runner-derived totals at HEAD (`7b3f29ce`), not cited: Server.Tests three named classes **101 test cases**, 0 failed, 0 skipped, 12.878 s — the first live discovery since the eighth-pass **86** snapshot. Equation: create baseline **52** + cumulative story delta **+6** + external Story 24.7 delta **+28** + external Story 24.8 delta **+15** (independently corroborated: Story 24.7's own sprint-status record states "external Story 24.8 +15", and `101 - 86 = 15`) = **101 observed**, closing the equation every prior row since the ninth pass left open. `CiTestInventoryTests` **66 test cases**, 0 failed, 0 skipped, 0.476 s. `TenantIsolationIntegrationTests` **7 test methods**, not executed this phase (no integration source changed); canonical four classes **63 test methods**, not re-run for the same reason. Cumulative story delta from create baseline unchanged: **+6 test cases** (52 -> 58 story-attributable), **+0 test methods** (7 -> 7), **+0 test methods** (63 -> 63). Reopen trigger `references/Hexalith.Builds` pointer restored/rebuilt and `Hexalith.Memories.Server.Tests` compiles clean: **satisfied and closed** by this row. | **matched 26/26 — reconciled.** Story-own-commit derivation (`git log 0ecdffed..HEAD --grep='Story-Key: 24-6-graph-content-level-tenant-isolation-evidence' -F --format='%H'` unioned with `git diff-tree --no-commit-id --name-only -r <each commit>`) yields 25 owned paths plus the one existing `Scope-Override:` exclusion (`tests/tooling/bmad_customization/bmad_customization_test.py`) = 26. The six `references/*` gitlink paths are now declared in `## File List` (previously only in the forward-looking `## File Scope` allow-list, which does not satisfy File List reconciliation per `story-phase-ledger.md`). `python3 tools/check-story-review-readiness.py --story-key 24-6-graph-content-level-tenant-isolation-evidence --changed-files-file /tmp/story-24-6-own-paths.txt` exits 0 (`C1: all 26 changed paths are declared.` / `Story review readiness validation passed.`); `check-story-slice-scope.py` and `check-tenant-isolation-evidence.py` both exit 0. |

## File List

Story-own-commit derivation against baseline `0ecdffed0b131d05816306da1c7061eb88bda5bf`, using `git log 0ecdffed..HEAD --grep='Story-Key: 24-6-graph-content-level-tenant-isolation-evidence' -F --format='%H'` unioned with `git diff-tree --no-commit-id --name-only -r <each commit>`. The derived set is 25 story-owned paths plus one `Scope-Override:` exclusion. Concurrent 24.7, 24.8, and pushall paths are auto-attributed at path level and are absent from this list. Hunks from Stories 24.7 and 24.8 that land inside these paths remain those stories' external same-lane ownership (Administrator 2026-08-18 decision, option 2); they are not absorbed into Story 24.6 acceptance criteria. The six `references/*` gitlink pointer bumps are included here per the Administrator's 2026-08-29 twelfth-pass decision (option a: confirmed deliberate; see the twelfth-pass ledger row) — they are story-own-commit paths by the same derivation as every other entry, not an unreviewed side effect. The untracked `_bmad-output/initiative-memories/sprint-change-proposal-2026-08-14-story-own-commit-file-list-scoping.md` is that proposal's stated worktree limit and is not credited here.

- `_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-eighth-pass-action-item-closure.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-fifth-pass-action-item-closure.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/archive-v6/epics.md`
- `_bmad-output/initiative-memories/sprint-change-proposal-2026-08-04-story-24-3-verifier-residual-backlog-decisions.md`
- `docs/operations/route-surface.md`
- `docs/operations/tenant-onboarding-offboarding.md`
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs`
- `tools/integration-fast-required-surfaces.txt`
- `references/Hexalith.Builds`
- `references/Hexalith.Commons`
- `references/Hexalith.EventStore`
- `references/Hexalith.FrontComposer`
- `references/Hexalith.PolymorphicSerializations`
- `references/Hexalith.Tenants`

### File List Exclusions

- `tests/tooling/bmad_customization/bmad_customization_test.py` — owner: spec-update-bmad-6-10-1n49-2026-08-04; carried under this story's own commit `c64e5514` with a `Scope-Override:` trailer, not credited to this story. Resolved 2026-08-12 by Administrator (second-pass code review, decision D1 option 1).

## File Scope

**Allowed to modify:**

- `_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-24-context.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-eighth-pass-action-item-closure.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-fifth-pass-action-item-closure.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/archive-v6/epics.md`
- `_bmad-output/initiative-memories/sprint-change-proposal-2026-08-04-story-24-3-verifier-residual-backlog-decisions.md`
- `docs/operations/route-surface.md`
- `docs/operations/tenant-onboarding-offboarding.md`
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs`
- `tools/integration-fast-required-surfaces.txt`
- `references/Hexalith.Builds`
- `references/Hexalith.Commons`
- `references/Hexalith.EventStore`
- `references/Hexalith.FrontComposer`
- `references/Hexalith.PolymorphicSerializations`
- `references/Hexalith.Tenants`

## Review Findings — Eleventh Pass (chunk 1, 2026-08-18)

Eleventh-pass adversarial review of chunk 1 (code, tests, operator docs; 10 files vs `0ecdffed`). Six layers. Chunk 2 (story/spec/ledger artifacts) is not complete; this pass cannot finalize the ledger or set `done`.

- [x] [Review][Patch] (Decision 1 -> option 2: keep path-level 24.6 File List ownership; name 24.7 and 24.8 as external same-lane owners; do not absorb their ACs; do not revert their hunks) Stop asserting Server.Tests **86** as the current observed total; record 24.8 beside 24.7 as an additional external same-lane owner; keep the blocked-evidence quintet until live discovery runs [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:164]
- [x] [Review][Patch] Add the exact evidence command or the full blocked-evidence quintet to the 2026-08-16 ninth-pass `code-review` Test count cell [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:206]
- [x] [Review][Patch] Replace the invented `58 -> 58` on the retrospective `correct-course` row with a complete blocked-evidence record or `phase delta +0` citing the surrounding runner command; do not reorder the append-only table [_bmad-output/initiative-memories/archive-v6/build-records/24-6-graph-content-level-tenant-isolation-evidence.md:203]

## Review Findings — Eleventh Pass (chunk 2, 2026-08-18)

Eleventh-pass adversarial review of chunk 2 (9 governance and planning artifacts; 9 files vs `0ecdffed`). Six layers.

- [x] [Review][Patch] Set canonical spec frontmatter status to 'review' and update review_loop_iteration to 11 [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:5]
- [x] [Review][Patch] Add AC5 (post-OpenBao-restart endpoint rotation and recovered actor access) to Acceptance Criteria in canonical spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:82]
- [x] [Review][Patch] Add C2 OpenBao restart and integration-fast verification commands to canonical spec Verification section [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:110]
- [x] [Review][Patch] Update authoritative test duration in 24.3-GRAPH-CONTENT-EVIDENCE deferred entry to 254.358s on 2026-08-14 [_bmad-output/initiative-memories/deferred-work.md:1900]
- [x] [Review][Patch] Format eighth-pass deferred work entries (24.6-F8-W5 through W10) into canonical structured schema with ID, Status, Target artifact, Rationale, and Re-open trigger [_bmad-output/initiative-memories/deferred-work.md:3393-3416]
- [x] [Review][Patch] Add passes 9 and 10 to Spec Change Log in canonical spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:102]
- [x] [Review][Patch] Add OpenBaoTopologyIntegrationTests.cs to Code Map in canonical spec [_bmad-output/initiative-memories/archive-v6/build-records/spec-24-6-graph-content-level-tenant-isolation-evidence.md:67]
- [x] [Review][Patch] Update inline comment for Story 24.6 in sprint-status.yaml to reflect eleventh pass review and Decision 1 Option 2 [_bmad-output/initiative-memories/archive-v6/sprint-status.yaml:426]
