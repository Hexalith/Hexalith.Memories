---
type: "retrospective"
epic: "epic-owner-approved-eventstore-runtime-adoption"
title: "Owner-Approved EventStore Runtime Adoption retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-28-retro-2026-11-02.md"]
---

# Owner-Approved EventStore Runtime Adoption retrospective

## epic-28-retro-2026-11-02

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-28-retro-2026-11-02.md`

# Epic 28 Retrospective — Owner-Approved EventStore Runtime Adoption

## Epic summary

- **Epic:** 28, Owner-Approved EventStore Runtime Adoption (Operational Readiness track, `mvpReadiness: excluded`;
  `sprint-status.yaml:122`).
- **Stories (1, `done`):** 28.1 Adopt Owner-Approved EventStore Runtime Identity. `detect-epic --epic 28` returned
  `story_count: 1`, `pending_stories: []`, retro key `optional`. No unfinished story was retro'd over.
- **Epic status key:** `epic-28: in-progress` (`sprint-status.yaml:501`), although its only story is `done`.
- **Diff range:** `d1b95ab2^..86844b59`, from 28.1's `baseline_commit` `bcfd8401` (the parent of `d1b95ab2` is
  `cce96b8e`, which follows `bcfd8401`) to the code-review commit `86844b59` (2026-09-05). It holds 31 commits and
  no merges. 2,705 paths changed, almost all from concurrent work (BMAD 6.12 skill installs, Story 27.x telemetry,
  24.9, 29.2). Whole-range churn is not Epic 28 churn.
- **Timeline:** spec created 2026-08-31; first code commit `d1b95ab2` 2026-08-31 22:24; `dd7dd881` 2026-09-01;
  CI pin restorations `396f8381` and `d5ea1e28` 2026-09-05 morning; owner supersession `f7fef9fb` 2026-09-05 14:41;
  code-review commit `86844b59` 2026-09-05 15:45.

### Commit attribution

`git_evidence.py --range d1b95ab2^..86844b59 --stories 28-1,28.1` attributes only 4 of the 31 commits by subject:
`d1b95ab2`, `dd7dd881` (`28-1`) and `396f8381`, `d5ea1e28` (`28.1`). Three more commits carry 28.1 work under
other subjects, so I scoped Epic 28 by commit and path instead of by subject:

| Commit | Date | Subject | 28.1 content |
| :--- | :--- | :--- | :--- |
| `d1b95ab2` | 2026-08-31 | feat(28-1): implement owner-approved EventStore runtime identity… | AppHost `eventstore` resource (+28), test constants, EventStore/Builds/**Tenants** gitlinks |
| `2b51fcf0` | 2026-08-31 | build: sync local changes via /pushall | `tools/ci/provision-eventstore-local-feed.sh` (+312), manifest, `ci.yml`/`nightly.yml` wiring, `.gitignore`, sprint change proposal, epics.md amendment; also bundles 24.9 and 29.2 work and 6 gitlinks |
| `dd7dd881` | 2026-09-01 | feat(28-1): adopt owner-approved EventStore runtime identity | `EventStoreAppHostResourceGraphTests.cs` (+116), script hardening (+135/−32), CI `env:` centralization, `deferred-work.md` (+4,901/−3,397, mostly ledger migration) |
| `396f8381` | 2026-09-05 | fix(ci): restore Story 28.1 EventStore identity and release feed wiring | Re-pins EventStore/Builds, wires `release.yml`; also bundles npm and test changes |
| `d5ea1e28` | 2026-09-05 | fix(ci): restore Story 28.1 EventStore pins after telemetry submodule sync | Re-pins EventStore/Builds after the 27.4 sync `e335a89b` moved them |
| `f7fef9fb` | 2026-09-05 | feat(deps): adopt owner-approved EventStore 3.102.0 from nuget.org | **Supersedes the package-identity work.** Removes all CI provisioning (−40 `ci.yml`, −46 `nightly.yml`, −10 `release.yml`); EventStore `fa2d1c99`→`4ae9cee1`; owner-approval record |
| `86844b59` | 2026-09-05 | fix(eventstore): address high-severity defect preventing eventstore resource from starting… | Adds the skipped `EventStoreResource_StartsAndBecomesHealthy` test (+46), widens two gate scripts, files DW-728. **It does not fix the defect its subject names.** |

Three interleaved gitlink-only commits (`cce96b8e`, `8ea55b1d`, `29581caf`) moved the EventStore pointer in between.
The 2026-09-05 code review traced the sequence `1194dfe5`→…→`fa2d1c99`→`d6b8d2e5`→`fa2d1c99` (spec:111).

### Evidence inventory

| Evidence | Source | State |
| :--- | :--- | :--- |
| Epic spec and declared ACs | `_bmad-output/initiative-memories/archive-v6/epics.md:5460-5540` (7 Given/When/Then blocks) | Present. ACs are declared, so the verdict uses **declared** criteria. |
| Epic context | `epic-28-context.md` (108 lines) | Present |
| Story spec | `spec-28-1-adopt-owner-approved-eventstore-runtime-identity.md` (275 lines, `status: done`) | Present |
| Sprint change proposal | `planning-artifacts/sprint-change-proposal-2026-08-31-story-28-1-eventstore-identity-toolchain-mismatch.md` | Present |
| Owner approval (supersession) | `owner-approval-2026-09-05-eventstore-3.102.0.md` | Present |
| Deferred work | `deferred-work.md` DW-512 (`23.7-APPHOST-EVENTSTORE-FULLSTACK`), DW-713, DW-716, DW-717, DW-728 | Present |
| Sprint status | `sprint-status.yaml:495-503` | Present |
| Previous retro | `epic-27-retro-2026-11-01.md` (written after Epic 28's work, see follow-through) | Present |
| Code at HEAD (`d9d61d8a`) | AppHost `Program.cs:285-309`, `EventStoreAppHostResourceGraphTests.cs`, `Directory.Packages.props:13-18`, gitlinks | Present |
| Runtime behavior | `aspire start --isolated` on the HEAD AppHost by this retro (see Behavior verification) | Exercised |
| Session logs | The oldest Claude Code transcript for this project is dated 2026-10-06. Four commits are co-authored by Cursor, and no Cursor logs are available. | **Missing.** Process lessons come from commits, specs and the ledger, not from session transcripts. |

## Findings

Each finding has a source and two dispositions: **instance** (fix now / defer / accept) and **prevention** (the upstream
lesson). F-numbers are aggregate views and behavior; R-numbers come from the `bmad-review` lenses.

### Aggregate views

Aggregate views computed inline: one story with a seven-commit scope doesn't justify sub-agents. No .NET dependency-graph
tool is installed, so I derived the architecture delta from the changed files and the EventStore Aspire helper source.
God-class view: the AppHost `Program.cs` is 1,566 lines at HEAD, and Epic 28 added +28 of them. It is a candidate, but
the growth belongs to other epics, so I report no Epic 28 finding there.

**F1 — The epic's core outcome no longer holds: Memories doesn't converge on one owner-approved EventStore identity.**
*(spec-to-implementation reconciliation, architecture delta)*
- **Delivered:** the source pin `fa2d1c99` plus a locally rebuilt package `999.1.20-proof.fa2d1c9910f8` (`dd7dd881`,
  2026-09-01).
- **Lifetime:** four days. `f7fef9fb` (2026-09-05 14:41) replaced it, with a recorded owner approval, by nuget.org
  `3.102.0` and EventStore `4ae9cee1` (`owner-approval-2026-09-05-eventstore-3.102.0.md`).
- **State at HEAD:**
  - The EventStore gitlink is `7c93a123` (`v3.132.2`). Routine syncs moved it there, most recently
    `dd94e3d3 build: sync local changes via /pushall` (2026-11-02).
  - The Builds catalog selects `3.132.2` (`references/Hexalith.Builds/Props/Directory.Packages.props:16`).
  - Memories' own `Directory.Packages.props:13-18` adds a `3.129.0` **floor**. It came from `b8f6d298` (2026-10-31),
    which the spec `spec-effective-eventstore-package-floor.md` calls "owner explicitly floors".
- **Approval records:** only `3.102.0` has an owner-approval record.
- **Guards:** none of the epic's required executable guards exists (`epic-28-context.md` "Required executable guards").
  - Nothing rejects a gitlink that drifts from the approved SHA. A grep for `fa2d1c99`/`4ae9cee1`/`7c93a123` across
    `tests/`, `tools/` and the workflows finds only the dead script and manifest from F5.
  - Nothing rejects local version authority. The root floor *is* local version authority.
  - `BuildsCatalog_PinsEventStoreFamilyAtSelectedCentralVersion` (`AppHostSecurityConfigurationTests.cs:99-105`)
    requires only "one concrete stable central version".
- **Planning artifacts:** `epics.md:5460-5540`, `epic-28-context.md` and the 28.1 spec still describe the exact-identity
  policy. The spec never mentions `3.102.0` (0 occurrences).
- **Instance:** spec reconciliation, which needs a human decision (Open question Q1).
- **Prevention:** an owner decision that retires an epic's invariant must also amend the epic and its guards in the
  same change.

**F2 — The `eventstore` resource cannot start at HEAD, and DW-728 was closed on a misdiagnosis.**
*(behavior check; see Behavior verification)*
- **Observed:** the resource exits with code 1 because DCP launches the gateway with `--no-build` and nothing ever
  builds it (`SuppressBuild => true`).
- **The closure:** sweep `1f13c61d` (2026-09-05 18:46) closed DW-728 as "already resolved: Commit 86844b59 and
  references/Hexalith.EventStore/global.json:3 show the SDK is now pinned to 10.0.400". That is inaccurate:
  - `86844b59` didn't change EventStore's `global.json`. The `10.0.400` pin arrived with `f7fef9fb`'s gitlink move.
  - The SDK fix was only the first of two blockers.
  - The test that would have shown it (`EventStoreResource_StartsAndBecomesHealthy`) was never unskipped.
- **Seam:** `86844b59`'s live diagnosis (the `10.0.302` pin) described the `fa2d1c99` checkout. That commit was made
  an hour after `f7fef9fb` had already moved the gitlink to `4ae9cee1`, whose `global.json` was `10.0.400`.
- **Consequence:** the default dev topology routes authoritative commands to app-id `eventstore`
  (`MemoriesServerServiceCollectionExtensions.cs:98-110`), and that resource doesn't run. Every fixture bypasses it
  (`AspireIngestionPipelineFixture.cs:1272`).
- **Instance:** fix now. Reopen DW-728 with the real cause, choose a build mechanism for the gateway, and unskip the
  test once it passes.
- **Prevention:** a deferred-work closure gated by a skipped test must remove the skip and cite a green run of it.

**F3 — The story was accepted with its decisive evidence pending, and the ledger later converted that into "resolved".**
*(verification gap)*
- **Story close:** the 2026-09-05 decision closed 28.1 with AC4 "Not met" (spec:89) and DW-728 "accepted as
  story-closing" (`sprint-status.yaml:502`).
- **Afterwards:** the sweep marked DW-728 `done` with no execution evidence (F2). DW-717 was likewise closed as
  "already resolved" because `f7fef9fb` deleted the provisioning, which was its subject. That closure is sound.
- **Net effect:** a "high-severity residual gap" stayed open in the code but disappeared from the ledger.
  `sprint-status.yaml:502` still calls the package rebuild and CI provisioning "done and verified".
- **Instance:** fix now. Correct the sprint-status note and reopen DW-728 (A1, A3).
- **Prevention:** same as F2; the memory note on presence-versus-execution evidence applies.

**F4 — The story that existed to pin submodule identity was repeatedly knocked off its pin by unguarded submodule moves.**
*(pattern divergence, process)*
- **Recorded in the spec:** an "out-of-band automated process repeatedly force-checked-out the
  `Hexalith.EventStore`/`Hexalith.Builds` submodules … and fast-forward-merged/pushed local commits to `origin/main`
  mid-session" (spec:129). The EventStore pin "drifted at least twice more mid-session" (spec:204).
- **Commit evidence:**
  - `e335a89b` (27.4) moved EventStore and Builds off the pin, and `d5ea1e28` restored them ("restore Story 28.1
    EventStore pins after telemetry submodule sync").
  - `396f8381` restored them before that.
  - `d1b95ab2` carried an out-of-scope `Hexalith.Tenants` move (spec:124).
  - The script, CI wiring, sprint change proposal and epics.md amendment all landed under
    `2b51fcf0 build: sync local changes via /pushall`, bundled with 24.9 and 29.2 work and six gitlink moves.
- **Context:** the Epic 25 and Epic 26 action items asking for exactly this guard are still `open`.
- **Instance:** accept. The pins were superseded anyway.
- **Prevention:** see Action item A5. This is the third epic in a row to show it.

**F5 — Dead tooling and stray trust material survived the supersession.** *(duplication map, dead code)*
- **Dead tracked files:** `tools/ci/provision-eventstore-local-feed.sh` (415 lines) and
  `tools/nuget-local-feeds/hexalith-eventstore-999.1.20-proof.fa2d1c9910f8.manifest.json` have had no caller since
  `f7fef9fb`. That commit removed all 14/12/5/2 references from `ci.yml`, `nightly.yml`, `release.yml` and
  `publish-containers.ps1`.
- **Duplicated logic:** the script reimplements `pack-release-packages.py` to change the working directory (spec:188).
- **Local leftovers on this workstation (untracked):**
  - the gitignored 2.3 MB feed of 14 self-signed proof packages;
  - `NuGet.local.config`, which holds a `trustedSigners/author` entry trusting that throwaway certificate with
    `allowUntrustedRoot="true"` (spec:74). It is inert unless passed with `--configfile`.
- **Ledger:** DW-716 is still `open` and its re-open trigger already says to remove "this whole workaround". Its
  2026-09-01 decision ("Extract the action…") is moot. Both DW-713 and DW-716 carry duplicated `decision:` lines
  (`deferred-work.md:5421-5422`, `:5444-5445`).
- **Instance:** fix now. Delete the two tracked files, split DW-716 (retire the CI half, keep the `WaitFor` half),
  and decide on local cleanup.
- **Prevention:** a supersession commit should retire its predecessor's artifacts and ledger entries.

**F6 — Status and narrative drift across the epic's records.** *(spec reconciliation)*
- `epics.md:5486` still says "**Status:** in-progress".
- `sprint-status.yaml:501` has `epic-28: in-progress`, although its only story is `done`.
- `sprint-status.yaml:502` describes the superseded package-identity state as "done and verified".
- Spec Design Notes (spec:136) still say the local feed is "wired into `NuGet.config` via `packageSourceMapping`",
  which contradicts spec:130 and :140.
- `epic-28-context.md` sequences Epic 31/Story 31.2 after "this epic's dependency-identity work lands", an identity
  that no longer exists.
- **Instance:** fix now (A2).
- **Prevention:** none beyond F1's.

**F7 — The epic's headline goal (closing `23.7-APPHOST-EVENTSTORE-FULLSTACK`) isn't met, and its routing went
nowhere.** *(spec reconciliation)*
- **Status:** DW-512 is still `accepted`, and DW-713 is still `open`.
- **The decision:** DW-713 records a 2026-09-01 decision, "Own a domain service — Add a Memories-owned EventStore
  domain-service resource and prove commands through it end to end" (`deferred-work.md:5421`).
- **No story was created:** Epic 28 has only Story 28.1 (`epics.md`), and sprint-status has no 28.x successor.
- **What worked:** the fail-closed clause was used correctly. The retro credits the decision not to fabricate proof
  (W1).
- **What didn't:** the follow-on "separately approved compatibility story" the clause requires was never created.
- **Instance:** defer, but give it an owner and a story (A4).
- **Prevention:** a fail-closed deferral that carries a recorded decision must create the backlog entry in the same
  change.

**F8 — Package mode doesn't isolate the gateway's runtime identity.** *(architecture delta)*
- **Mechanism:** `AddHexalithEventStoreGatewayProject()` resolves the gateway from the EventStore **source tree**
  (`RepositoryProjectPaths.GetReferencedModuleProjectPath`, `EventStorePlatformProjectMetadata.cs:20-24`), whatever
  Memories' `UseHexalithProjectReferences`/package mode says.
- **Effect:** in Release/package mode the client packages follow the catalog or floor, while the gateway runtime
  follows the submodule checkout and its `global.json`. These are two independent selectors, against the epic's "one
  auditable dependency contract".
- **Today:** they coincide (`v3.132.2` on both sides, and SDK `10.0.403` on both sides). EventStore's `rollForward` is
  `latestPatch` and Memories' is `latestFeature`, so the DW-728 class of failure comes back the next time the two pins
  diverge.
- **Instance:** defer, folded into the F1 decision.
- **Prevention:** a dependency-identity epic should list every runtime selector, not only the package graph.

### Wins confirmed by evidence

- **W1 — Fail-closed instead of fabricating proof.**
  - Task 4 investigated EventStore's own proof pattern (`AspirePubSubProofTestFixture`, `PubSubDeliveryProofTests`).
  - It found the missing domain-service resource and set aside a self-referential shortcut with a stated reason.
  - It filed DW-713 with two candidate resolutions (spec:78-82).
  - This is the behavior the fail-closed clause asked for.
- **W2 — Security review caught a repo-wide trust weakening before it reached `main`.**
  - The `trustedSigners/author` entry was moved out of the tracked `NuGet.config` (spec:130, :140).
  - `git diff --stat bcfd8401 86844b59 -- NuGet.config` is empty, and `signatureValidationMode=require` was never
    weakened.
  - CI's Option B kept no persisted key material (spec:131).
- **W3 — The component-collision boundary holds and is regression-tested.**
  - `AddHexalithEventStoreGatewayProject()` is used instead of `AddHexalithEventStore(...)`.
  - The build-only graph test was shown to catch a planted AppId typo (spec:208), and it passes today
    (Behavior verification, step 2).
- **W4 — The code review ran the system instead of trusting the graph.** Adding a real-start test surfaced a real
  defect (spec:100). The diagnosis was incomplete (F2), but the method was right.

### Review lenses (`bmad-review`: adversarial, edge-case, verification-gap)

**Scope:** I ran `bmad-review` on the story's own code diff. That diff is the 28.1 paths of `d1b95ab2`, `2b51fcf0`,
`dd7dd881`, `396f8381`, `d5ea1e28`, `f7fef9fb` and `86844b59`: 23 file diffs, 2,917 lines. Each lens ran as an
independent sub-agent and judged findings against HEAD. The lenses returned 40 findings (adversarial 17, edge-case 16,
verification-gap 7).

**Verification:** I re-checked every finding the action items rely on against the primary source, and the result is
noted inline. Lens overlap is recorded as signal (e.g. "3 lenses"). Findings that restate F1–F8 are folded into those
and are not repeated here:
- missing build reference → F2;
- false skip premise / DW-728 → F2, F3;
- no identity guard → F1;
- dead script → F5;
- unreconciled spec → F1, F6.

**R1 — The `eventstore` sidecar cannot load `statestore`, so the gateway has no state or actor store.** *(3 lenses)*
- **The scope:** the generated `statestore.yaml` scopes the component to `{daprAppId}` only
  (`src/Hexalith.Memories.AppHost/Program.cs:863-864`; the default app-id is `memories`). `pubsub` has no scopes
  (`:866-887`), so the gateway can publish but cannot persist.
- **The annotations don't help:** `WithReference(stateStore)` on the sidecar and the project (`:302`, `:309`) adds Aspire
  annotations only.
- **The comment overstates it:** the Story 28.1 comment "each Redis-backed component keeps exactly one owner"
  (`:285-290`) is true for the annotations, not at runtime.
- **The test can't see it:** `EventStoreAppHostResourceGraphTests` asserts the annotations, not the effective scopes
  (`:100-116`).
- **Instance:** fix now, as part of A1. **Prevention:** see R6.

**R2 — The `eventstore` sidecar skips the Redis component-rewrite gate.** *(2 lenses)*
- **The gate:** the `usesRedis` list in the `BeforeResourceStartedEvent` handler (`Program.cs:179-183`) names every
  Memories sidecar but not `eventstore`, `eventstore-dapr` or `eventstore-dapr-cli`.
- **The race:** the sidecar can start against the placeholder `127.0.0.1:6379` component files, before Aspire rewrites
  them with the allocated port.
- **The test doesn't watch it:** `AppHostComponentFileOrderingTests` exists to catch this, but it never observes the
  `eventstore` sidecar.
- **Instance:** fix now (A1).

**R3 — The gateway is composed without the security and routing its siblings apply.** *(2 lenses)*
- **No app-channel token:** `AddHexalithEventStore(...)` applies `WithGeneratedEventStoreAppChannelToken()`
  (`references/Hexalith.EventStore/src/Hexalith.EventStore.Aspire/HexalithEventStoreExtensions.cs:277`). The manual
  gateway wiring doesn't.
- **No JWT security or Dapr tokens:** `WithJwtBearerSecurity(security)` is applied to `memories` and `mcp` only
  (`Program.cs:387`, `:523`), and `APP_API_TOKEN`/`DAPR_API_TOKEN` are propagated to those two only (`:377-382`, `:513`).
- **No domain-service registrations:** the Tenants AppHost sets them on its gateway
  (`references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs:85-90`). Memories registers none for its
  `tenants`, `cases` and `memory-units` domains.
- **Effect:** even once the gateway starts, `EventStoreMemoriesCommandStore` traffic has nowhere to route, and in token
  mode it would be refused.
- **Instance:** fix now or gate the resource off (A1).

**R4 — The gateway escapes port randomization.** *(edge-case)*
- `RandomizeProjectHttpEndpointIfRequested` is applied to `server`, `accessTelemetryClock`, `accessTelemetry` and `mcp`
  (`Program.cs:346`, `:430`, `:470`, `:509`), but not to `eventStoreGateway`.
- With `MEMORIES_ASPIRE_RANDOMIZE_PROJECT_PORTS=true`, the gateway keeps its launch-profile port.
- **Instance:** fix now (A1).

**R5 — No health check, no ordering and no opt-out.** *(adversarial, edge-case; overlaps DW-716)*
- The gateway has no HTTP health check, and `memories` has no `WaitFor(eventStoreGateway)`.
- Every `aspire run` and every Aspire fixture launches it, yet the fixtures force the in-memory command store.
- **Effect:** the resource adds startup cost and shows as failed in every topology without being used. The cost is
  suspected, not measured.
- **Instance:** decide in A1: complete the gateway, or gate it behind a switch.

**R6 — The regression guard checks annotations, not behavior.** *(adversarial, edge-case, verification-gap)*
- **What it asserts:** `EventStoreAppHostResourceGraphTests.cs:51-117` checks the AppId, ports, component-reference
  annotations and counts.
- **What it misses:** the generated YAML scopes (R1), the `WaitAnnotation`, and placement/scheduler/config options. R1
  passes it today.
- **When unskipped:** the start test (`:146-161`) has no cancellation token and no isolated app-id or volume names,
  unlike `AspireIngestionPipelineFixture.cs:1274-1276`.
- **Instance:** fix with A1. **Prevention:** a topology test must assert what the runtime reads, not the builder model.

**R7 — The skip-closure guard can't see this skip.** *(verification-gap; verified)*
- **The regex:** `SkipReasonRegex` (`tests/Hexalith.Memories.Server.Tests/Architecture/IntegrationStubClosureGuardTests.cs:315`)
  matches `Skip = "…"` but not the verbatim `Skip = @"…"` used at `EventStoreAppHostResourceGraphTests.cs:145`, the only
  verbatim-string skip in `tests/`.
- **The status check:** the guard checks the format of the reason, not whether the cited DW entry is still open.
- **Instance:** fix now (A2). This is the mechanical cause of F3.

**R8 — A review patch recorded as "Applied" never landed.** *(adversarial; verified)*
- **The claim:** spec:101 says `timeout-minutes` was raised from 6 to 15 on all seven provisioning steps, "both workflow
  files re-validated".
- **The record:** at `f7fef9fb^` the `ci.yml` steps still read `timeout-minutes: 6`, apart from the
  `production-deployment-verification` step at 15. `f7fef9fb` (14:41) deleted the steps, and `86844b59` (15:45) touches
  no workflow file.
- **Cause:** the review session worked against a tree that had already changed under it.
- **Instance:** fix the record (A3). **Prevention:** a `[Review][Patch]` marked applied cites the commit and
  `file:line` that carry it (A8).

**R9 — `86844b59` is typed `fix` but fixes nothing, so semantic-release cut v2.25.1 for it.** *(adversarial; verified)*
- **The release:** tag `v2.25.1` resolves to `86844b59`.
- **The content:** the commit adds a skipped test, widens two gate scripts, and moves the Builds, FrontComposer and
  Tenants gitlinks. None of those three moves is listed under the spec's File List Exclusions, which name only the
  earlier Tenants drift.
- **Instance:** accept; it's historical. **Prevention:** A8 and the open Epic 27 commit-type item 69.

**R10 — Four releases were cut while the shared catalog pointed at the self-signed proof packages.** *(adversarial;
verified, narrowed)*
- **The releases:** `v2.23.0`, `v2.23.1`, `v2.24.0` and `v2.24.1` (`2f85536d`…`e83f061f`, 2026-09-05) all resolve to a
  Builds catalog of `999.1.20-proof.fa2d1c9910f8`.
- **Unapproved extension:** `396f8381` extended per-run provisioning to `release.yml`, beyond the CI jobs the 2026-08-31
  Option B decision named.
- **The Option B contradiction:** that same `release.yml` also ran `actions/cache` on `~/.nuget/packages` (lines 70-73).
  On a cache-key miss, the self-signed proof packages would be saved to the Actions cache, which Option B forbids.
  Whether a save actually happened is unverified.
- **Narrowing:** the published `Hexalith.Memories.EventStore` 2.23.0 nuspec has no `Hexalith.EventStore.*`
  dependency, so NuGet consumers were not exposed. The exposure is the build and container provenance of those four
  releases.
- **Instance:** accept as historical, and record it in the release-provenance notes (A3).

**R11 — Story 28.1 pushed an unpublished version onto shared `Hexalith.Builds` main, three times.** *(adversarial;
verified)*
- **The commits:** `069d1168` (2026-08-31 21:17), `9d77ed7c` (23:01) and `fe6002d7` (2026-09-05 11:48) all set
  `HexalithEventStoreVersion=999.1.20-proof.fa2d1c9910f8`, and all three are on Builds `origin/main`. The Builds owners
  had already reverted the same pin once (`8f32f12`→`bb02cdc`, spec:128).
- **The alternative:** a Memories-local override was available, because the Builds property is conditional on `== ''`.
  That is the mechanism the root floor uses today.
- **Impact:** restore breakage for other Builds consumers is plausible but not verified.
- **Instance:** accept as historical. **Prevention:** story-scoped dependency overrides belong in the consuming repo or
  on a non-main Builds branch (A8).

**R12 — The local feed's recorded provenance contradicts itself.** *(adversarial; verified)*
- **The fields:** the manifest records `"packCommand": "python3 references/Hexalith.EventStore/tools/pack-release-packages.py …"`
  and `"rebuildSdkVersion": "10.0.400"`.
- **Why both can't be true:** at `fa2d1c99` that script runs `dotnet pack` with `cwd` set to the EventStore root
  (`tools/pack-release-packages.py:14`, `:55`). That resolves EventStore's `10.0.302`/`latestPatch` `global.json`.
- **The spec agrees:** spec:188 records that this exact command fails without a 10.0.30x SDK.
- **Consequence:** the toolchain that produced the local-feed bytes is unknown. The sprint change attributed the hash
  divergence to SDK 10.0.302 versus 10.0.400 (`sprint-change-proposal-2026-08-31-…md:31`), and its own repack used
  this same script, so that attribution was never isolated.
- **Instance:** moot once F5 deletes the manifest. **Prevention:** record the measured `dotnet --version` from the
  command's own working directory, not the mandated one.

**R13 — The supersession approval is weaker than the bar the epic set.** *(adversarial; verified)*
- **The record:** `owner-approval-2026-09-05-eventstore-3.102.0.md` names "repository owner (chat directive: 'I, owner
  Approve')" and carries no package SHA-256 inventory.
- **The bar:** Epic 28's activation required named owner approval plus the version and a SHA-256 inventory
  (`epics.md:5467-5469`).
- **Instance:** decide with Q1. **Prevention:** an approval that replaces a pinned identity meets the original bar.

**R14 — The story gates' new `spec-` fallback is untested and ambiguous.** *(3 lenses; verified)*
- **No fixtures:** `86844b59` widened `tools/check-story-review-readiness.py:904-911` and
  `tools/check-story-slice-scope.py:40-42`, `:487-494` to accept `spec-<key>.md`. No fixture covers the change:
  `tests/tooling/story_slice_scope` has no `spec-` case.
- **Ambiguity:** when both `<key>.md` and `spec-<key>.md` exist, which is true for 6 keys at HEAD, the plain file wins
  silently.
- **C4 exemption:** a `spec-` artifact found by fallback keeps an unprefixed key, so the readiness gate's C4 spec
  exemption doesn't apply (`check-story-review-readiness.py:946-955`, edge-case lens; not re-run).
- **Instance:** fix now (A7).

**Dropped:** dormant defects in `provision-eventstore-local-feed.sh` (the signing-loop count, `shred` exit status, temp
cleanup; edge-case lens). F5 deletes the file. The lens's claim about missing provisioning in the
`production-deployment-verification`, nightly and release lanes at `dd7dd881` is the known DW-717 history, already
closed.

## Behavior verification

Epic 28 changed runtime behavior: the AppHost now composes an `eventstore` gateway project resource with a Dapr
sidecar. This retro checked it at HEAD `d9d61d8a`, with SDKs 10.0.302, 10.0.400–10.0.403 installed.

1. **SDK resolution (the DW-728 root cause).** `dotnet --version` inside
   `references/Hexalith.EventStore/src/Hexalith.EventStore` → `10.0.403`. Both `global.json` files now pin
   `10.0.403`, so the SDK mismatch DW-728 described no longer occurs.
2. **Resource-graph test (build-only).** `DiffEngine_Disabled=true dotnet exec
   tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -class
   …EventStoreAppHostResourceGraphTests` → **Total 2, Failed 0, Skipped 1**. The skipped test is
   `EventStoreResource_StartsAndBecomesHealthy`, still `[Fact(Skip = "28.1-DW-728: …")]` at
   `EventStoreAppHostResourceGraphTests.cs:145`. The dll was built at 08:51 today, and no commit after that touched
   the AppHost or this test directory.
3. **Real start.** `aspire start --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj --isolated`
   then `aspire wait eventstore --status healthy --timeout 300` → **exit 18**: "Resource 'eventstore' entered a failed
   state … because it failed to start." `aspire logs eventstore`:
   - DCP ran `dotnet run --project …/references/Hexalith.EventStore/src/Hexalith.EventStore/Hexalith.EventStore.csproj
     --no-build --configuration Debug --no-launch-profile`.
   - It failed with "An error occurred trying to start process
     '…/Hexalith.EventStore/bin/Debug/net10.0/Hexalith.EventStore' … No such file or directory".
   - `aspire describe` showed the project resource `Finished` with exit code 1, while its Dapr sidecar
     (`eventstore-dapr-cli`) was `Running/Healthy`.
   - Cause: `EventStoreProjectMetadata.SuppressBuild => true`
     (`references/Hexalith.EventStore/src/Hexalith.EventStore.Aspire/EventStorePlatformProjectMetadata.cs:27`), so
     building the AppHost never builds the gateway, and DCP launches it with `--no-build`. Nothing in Memories builds it
     either: `references/Hexalith.EventStore/src/Hexalith.EventStore/bin` does not exist.
   - On 2026-09-05 the SDK error came first and hid this second failure.
4. **Consumers of the resource.** The Memories Server sends authoritative Tenant/Case/MemoryUnit commands to Dapr
   app-id `eventstore` unless `Memories:Testing:UseInMemoryCommandStore=true`
   (`src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs:98-110`). The AppHost does not
   set that flag, but every AppHost integration fixture does (`AspireIngestionPipelineFixture.cs:1272`). No test or
   lane ever routes a command through the gateway. In this run the `memories` resource stayed `Waiting` (its `WaitFor`
   chain is `redis`, `falkordb`, `openBao`, `secretStore`, `conversationLlm`; the `security` container was
   `Unhealthy`). I did not diagnose why. No command reached the missing gateway. That
   consequence is inferred from the wiring, not observed.
5. **Cleanup.** `aspire stop` succeeded. The two named volumes this run created at 18:38Z
   (`hexalith-memories-falkor-data`, `hexalith-memories-redis-data`) were attached to no container and were
   removed. `git status` was unchanged apart from this document.

**Not exercised:** a real EventStore-originated Dapr publish into Memories (DW-713). No component in the topology can
originate one: there is no domain-service resource, and the gateway does not start.

## Previous-retro follow-through

The previous retrospective is Epic 27's (`epic-27-retro-2026-11-01.md`). It was written two months **after** Epic
28's work (2026-08-31 → 2026-09-05), so its items could not have landed inside Epic 28. Following the rubric, I list
every `action_items` entry from an earlier epic that is not `done`: 23 of 71. Each one gets whatever evidence
Epic 28 adds, plus a current check. **No status transition is proposed**, because no item has landing evidence.
Where Epic 28 shows a recurrence, I note it as new evidence for keeping the item open.

| # | Selector (`id`, or `epic` + exact `action`) | Status now | Landed? Evidence | Proposed |
| ---: | :--- | :--- | :--- | :--- |
| 1 | epic 0: "Strengthen story creation and review checks so historical broad slices are not reused as templates" | `in-progress` | No new evidence from Epic 28's scope. | none |
| 2 | epic 0: "Keep cross-tenant negative validation evidence attached to future scope-sensitive changes" | `in-progress` | Practice continues: `spec-effective-eventstore-package-floor.md` has a Cross-Tenant Negative Evidence section. Epic 28 itself went the other way: 28.1's AC required cross-tenant negative evidence, and it was deferred with Task 4 (DW-713). | none (stays `in-progress`) |
| 3 | epic 17: "Track test counts in the Change Log at each phase (create-story, dev-story, QA gap-closure, review) to stop dev/QA/review count drift and File List omissions" | `in-progress` | No evidence found. The 28.1 spec has no Change Log test-count ledger; test totals appear only in Verification prose (spec:103, :168). | none |
| 4 | epic 18: "Reconcile architecture.md stale anchors against live code: MemoryUnitId is opaque/GUID-derived (not ULID); tests are xunit.v3 3.2.2 (not 2.9.3); routes are minimal-API app.MapX (not Controllers/*Controller.cs); Server Dapr app-id default is memories (not memories-server)" | `open` | No evidence found in Epic 28's scope. | none |
| 5 | epic 21: "Reconcile the consistency inspect opaque-ID contract across docs and API messaging" | `open` | No evidence found in Epic 28's scope. | none |
| 6 | epic 24: "Convert Story 24.5 concurrency and rollout residuals into explicit backlog decisions for case activity summaries, NL retry atomicity, in-flight registry bounds, and rollout marker behavior" | `open` | No evidence found in Epic 28's scope. | none |
| 7 | epic 24: "Validate the committed Memories Grafana dashboard in a live or documented-equivalent Prometheus/Grafana path" | `open` | No evidence found in Epic 28's scope. | none |
| 8 | epic 25: "Add a pre-story verify-epic-AC-against-code step to story creation so planning counts and claims are reconciled before implementation (60 literals, no Client.Rest, double authorization were all false against code)" | `in-progress` | Partial: 28.1's sprint change proposal has a claim-verification table (`sprint-change-proposal-2026-08-31-…md:29-31`), but it ran during development, after the SDK mismatch was found, not before the story was created. | none (stays `in-progress`) |
| 9 | epic 25: "Add a submodule-pointer scope guard on the commit/CI lane so a story excluding submodule edits cannot advance root submodule pointers (25.3 8e92fe7; 25.4 94eb4c8/376096d)" | `open` | **Not landed, and Epic 28 shows it recurring.** No hook or CI step guards root gitlinks: `tools/check-approved-publication.py` (added `98e27534`, 2026-08-16) validates exact gitlink OIDs but nothing calls it. In Epic 28, `d1b95ab2` moved `references/Hexalith.Tenants` out of scope (spec:124), `2b51fcf0` moved six gitlinks, and `e335a89b` knocked EventStore and Builds off the approved pin, which `d5ea1e28` then restored. | none (stays `open`; add Epic 28 as evidence) |
| 10 | epic 25: "Carry a BREAKING CHANGE footer onto the Epic 25 release PR for the 25.3 TraverseAsync reorder and the 25.4 api/v1 plus CLR renames before semantic-release runs" | `open` | No evidence found in Epic 28's scope. | none |
| 11 | epic 26: "Establish an executable operational-review entry gate that requires realistic execution evidence, exact end-state assertions, fail-closed behavior, complete artifact inventory, and zero unapproved skips before review" | `open` | Not landed. Epic 28 closed DW-728 with its gating test still skipped (see F3). | none |
| 12 | epic 26: "Repair Epic 26 traceability so the epic context includes Stories 26.6 and 26.7 and canonical story, frontmatter, sprint-status, and action-ledger records agree" | `open` | No evidence found in Epic 28's scope. | none |
| 13 | epic 26: "Complete the carried repository-governance controls: enforce or formally accept root line-ending policy and reject or explicitly annotate undeclared root-submodule pointer changes" | `open` | Not landed. Same Epic 28 recurrence as the Epic 25 submodule-pointer item above. | none |
| 14 | epic 26: "Preserve the Epic 25 breaking-change obligation by recording the api/v1, CLR rename, and TraverseAsync changes with the required breaking-change signal before semantic release" | `open` | No evidence found in Epic 28's scope. | none |
| 15 | epic 26: "Reassess the eight accepted integration skips, representative large-restore boundary proof, and deployment-hardening residuals so each retains an owner, disposition, and executable reopen trigger" | `open` | Not landed. Epic 28 added another accepted skip (`EventStoreAppHostResourceGraphTests.cs:145`); `tests/` now has 11 `Skip =` attributes. | none |
| 16 | epic 27: "Review the A41 accepted-debt disposition (DW-17) and the parked Production access-telemetry qualification entry (DW-730) by 2027-05-01, or earlier if a Production deployment path enables lifecycle writes" | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |
| 17 | `epic-27-retro-item-65-correct-the-dw-17-accepted-debt-record-a` | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |
| 18 | `epic-27-retro-item-66-add-a-dated-2026-11-01-correction-to-adr` | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |
| 19 | `epic-27-retro-item-67-append-a-pre-enablement-defect-register` | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |
| 20 | `epic-27-retro-item-68-move-the-parked-access-telemetry-tooling` | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |
| 21 | `epic-27-retro-item-69-reject-story-number-only-commit-subjects` | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |
| 22 | `epic-27-retro-item-70-amend-lesson-l15-to-date-the-reference-f` | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |
| 23 | `epic-27-retro-item-71-triage-the-two-out-of-epic-program-cs-ob` | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, two months after Epic 28's work, and nothing has landed since. | none |

## Action items

All items are **proposed**. Remediation runs through the normal dev loop. Spec reconciliations (A3, and A4 once Q1 is
answered) are applied by a human, and this retro hasn't edited any spec, epic or ledger entry. The
submodule-pointer guard is already an open action item (Epic 25 and Epic 26). F4 is recorded there as recurrence
evidence rather than added as a duplicate.

| # | Action | Owner | Kind | Sources |
| ---: | :--- | :--- | :--- | :--- |
| A1 | **Make the `eventstore` AppHost resource run, or gate it off (Q2).** Reopen DW-728 with the real causes. **Either** complete the composition: build-only `ProjectReference` to the gateway (Tenants AppHost pattern, per EventStore's own metadata contract); `eventstore` in the `statestore` scopes; eventstore names in the `usesRedis` gate; app-channel token, JWT security and Dapr token propagation; domain-service registrations for `tenants`, `cases` and `memory-units`; port randomization; an HTTP health check; and the DW-716 ordering decision. Then unskip `EventStoreResource_StartsAndBecomesHealthy` (with a cancellation token and an isolated app-id and volumes), and extend the graph test to assert the generated scopes and wait annotations. **Or** put the gateway behind a default-off switch and record that the dev topology doesn't run EventStore. | Amelia (Winston decides) | Remediation | F2, R1–R6 |
| A2 | Fix `IntegrationStubClosureGuardTests`: match the verbatim `Skip = @"…"` form, and fail when a skip reason cites a `DW-NNN` entry whose ledger status is `done`. | Murat | Remediation | F3, R7 |
| A3 | **Bring Epic 28's records in line with the as-built state.** Record the `f7fef9fb` supersession (and the Q1 outcome) in `epics.md` Story 28.1 (`:5486` status, identity ACs) and in the spec's Change Log. Correct spec:101 (R8) and spec:136. Refresh `sprint-status.yaml:502`. Move `epic-28` to `done` once Q1/Q2 are settled. Update `epic-28-context.md`'s Epic 31 sequencing. Rewrite DW-728's resolution text. Add a release-provenance note for v2.23.0–v2.24.1 (R10). | Paige, John | Spec reconciliation | F1, F3, F6, R8, R10 |
| A4 | **Decide and enforce the EventStore identity policy (Q1).** **Exact identity:** add a contract test or CI step that compares the EventStore gitlink and tag with the selected `HexalithEventStoreVersion`, and require an approval record meeting the activation bar (named approver, version, SHA-256 inventory) for each move. **Catalog plus floor:** retire the invariant in `epics.md` and `epic-28-context.md`, and record which selector governs the AppHost gateway's runtime. | Jérôme Piquot (decision), Winston | Spec reconciliation + guard | F1, F8, R13 |
| A5 | **Route DW-713.** Create the follow-up story for its recorded 2026-09-01 "Own a domain service" decision in `epics.md` and `sprint-status.yaml`, or withdraw the decision. Keep DW-512 `accepted` until it closes. Remove the duplicated `decision:` lines in DW-713 and DW-716. | John, Winston | Backlog | F7 |
| A6 | **Retire the superseded proof-feed workaround.** Delete `tools/ci/provision-eventstore-local-feed.sh`, the `999.1.20-proof` manifest and the `.gitignore:228` rule. Close DW-716's CI half (its ordering half moves to A1). Ask developers to delete their local `tools/nuget-local-feeds/NuGet.local.config` and proof feed; this workstation has both. | Amelia | Remediation | F5, R12 |
| A7 | **Tighten the `spec-` fallback** in `check-story-review-readiness.py` and `check-story-slice-scope.py`. Add fixtures for numeric `spec-<n>-<n>-slug.md` resolution. Fail on the ambiguous both-files case (6 keys at HEAD). Apply the C4 spec exemption to fallback-resolved artifacts. | Murat, Amelia | Remediation | R14 |
| A8 | **Record the Epic 28 process lessons.** (a) A supersession commit retires its predecessor's artifacts, ledger entries and epic text in the same change. (b) A deferred-work closure gated by a skipped test removes the skip and cites a green run. (c) A `[Review][Patch]` marked applied cites the commit and `file:line` that carry it. (d) Story-scoped dependency overrides go in the consuming repo or a non-main Builds branch, never shared Builds main. (e) A commit that only adds a skipped test or ledger text doesn't use `fix:`. (f) Toolchain claims record the version measured in the command's own working directory. | John, Amelia | Process | F2, F3, F5, R8, R9, R11, R12 |

## Acceptance verdict

**Machine verdict: rejected.** The criteria are **declared**: the seven Given/When/Then blocks at `epics.md:5492-5540`.
`pending_stories` is empty, so the verdict rests on the criteria and the findings.

| # | Declared criterion | State at HEAD | Evidence |
| ---: | :--- | :--- | :--- |
| 1 | Stay `backlog` if Story 1.20 isn't authorizing | Met (not triggered) | Re-verified live twice (spec:154, :172) |
| 2 | Source mode: the EventStore gitlink equals the approved SHA | Met from 2026-09-01 to 2026-09-05. Superseded by owner decision. **Not held at HEAD.** | `dd7dd881`; `f7fef9fb`→`4ae9cee1`; HEAD `7c93a123`, with no approval record (F1) |
| 3 | Package mode: approved source rebuilt into an isolated, hash-pinned feed | Met in the amended form until `f7fef9fb`, then replaced by owner-approved `3.102.0`. At HEAD: catalog `3.132.2` plus a `3.129.0` floor, with no guard. | F1, R13 |
| 4 | Preserve the ingestion composition chain | Met | The chain is still present at HEAD (`Server/Program.cs`, `EventIngestionController.cs`, `MEMORIES_EVENTSTORE_TOPIC`). EventStoreIntegration 45/45 on 2026-09-01 (spec:212), not re-run by this retro. |
| 5 | Debug/Release builds, exact assets, focused tests, **and a real Dapr publish that is persisted and searchable, with duplicate replay ignored** | Builds and focused tests met at the time. **The real publish is not met.** | spec:209-213; DW-713 |
| 6 | Close `23.7-APPHOST-EVENTSTORE-FULLSTACK`: one `eventstore` resource without duplicate ownership, a real EventStore publish, Redis/FalkorDB outcomes, tenant-isolation negative evidence | **Not met.** The resource exists in the model but doesn't start, has no state store and has no domain routing. No EventStore-originated publish exists. | Behavior verification step 3; R1, R3; DW-512 still `accepted` |
| 7 | Fail closed on incompatibility and route to a separately approved story | Fail-closed met. The routing was never done. | W1, F7 |

**Why rejected:**
- Criteria 5 (its real-publish clause) and 6 are not met.
- A blocking finding stands: the only runtime component the epic added cannot run (F2, R1).
- The identity invariant behind criteria 2 and 3 no longer holds and has no guard (F1).

**Human decisions on record:**
- The 2026-09-05 code review accepted Task 4's DW-713 deferral and DW-728 as *story-closing* (spec:96,
  `sprint-status.yaml:502`). That decision covered the story's `done` transition. It was made while DW-728 was
  believed to be an SDK-only defect and package identity was recorded as "done and verified".
- The 2026-09-05 owner approval of `3.102.0` superseded criteria 2 and 3's identity.

Neither decision addresses epic acceptance, so under the rubric the epic is recorded as **not accepted**.

**Override available:** the owner can extend the 2026-09-05 decision to the epic. The verdict then becomes
**accepted-with-open-items**, with A1, A4 and A5 as the tracked open items.

## Open questions

- **Q1 — Which EventStore identity policy is current?** Epic 28 as written requires the exact owner-approved identity.
  The as-built state since 2026-10-31 is the Builds catalog plus a local floor. The answer decides whether F1 is a
  defect or a spec reconciliation, and what A3 and A4 do.
- **Q2 — Should the dev AppHost run the EventStore gateway before a domain-service resource exists (DW-713)?** The
  answer decides whether A1 completes the composition or gates the gateway off.
- **Q3 — Unverified release provenance (R10).** Were container images published for v2.23.0–v2.24.1? Did the release
  job's NuGet cache ever save the self-signed proof packages?
- **Q4 — Unverified ecosystem impact (R11).** Did the three proof pins on Builds main break restores for other Builds
  consumers?
- **Q5 — Priority of the submodule-pointer guard.** Its third recurrence (F4) is the root mechanism behind the pin
  flapping. Should the open Epic 25/26 items be prioritized?
- **Unresolved:**
  - The 2026-09-05 review recorded "only SDK 10.0.400 installed", but spec:158 and :170 record a successful pack that
    needed a 10.0.30x SDK, and SDK 10.0.302 is installed today. The session logs that would explain this are missing.

