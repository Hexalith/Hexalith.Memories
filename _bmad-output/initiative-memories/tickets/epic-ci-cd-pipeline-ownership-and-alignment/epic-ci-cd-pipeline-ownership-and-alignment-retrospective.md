---
type: "retrospective"
epic: "epic-ci-cd-pipeline-ownership-and-alignment"
title: "CI/CD Pipeline Ownership and Alignment retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-30-retro-2026-11-16.md"]
---

# CI/CD Pipeline Ownership and Alignment retrospective

## epic-30-retro-2026-11-16

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-30-retro-2026-11-16.md`

# Epic 30 Retrospective — CI/CD Pipeline Ownership and Alignment

**Machine verdict: rejected.** No human decision has been recorded yet; see [Acceptance verdict](#acceptance-verdict). Two blocking defects stand. Each has a small, well-located fix:

- **F1:** current-set retained-byte recovery cannot succeed on a real runner. Line endings make the rendered deployment differ from the retained one.
- **F2:** the privileged production recovery job runs mutable `@main` Builds actions.

Everything else in the epic meets its declared criteria as the owner amended them, with tracked open items.

## Epic summary

- **Epic:** Epic 30, CI/CD Pipeline Ownership and Alignment. Spec at `_bmad-output/initiative-memories/archive-v6/epics.md:5609`; context in `epic-30-context.md`.
- **Stories:** 6 of 6 done. `detect-epic --epic 30` returned `story_count: 6` and `pending_stories: []`.
  - 30.1: shared CI core.
  - 30.2: pinned Builds qualification.
  - 30.3: guarded release dispatch.
  - 30.4: five-image publication.
  - 30.5: partial-release recovery.
  - 30.6: cutover parity and rollback.
- **Diff range:** `00919bdd..9d87500e`.
  - The left end is Story 30.1's `baseline_commit`, the pre-change commit.
  - The right end is the last 30.6 commit, which is HEAD.
  - The range holds 106 commits and 2 merges (both measured) across 351 paths. The epic-owned code subset is 54 files, +13,809/−1,261.
- **Attribution:** only 10 commit subjects name a story, and 20 commits carry a `Story:` or `Story-Key:` trailer.
  - The range interleaves non-Epic-30 work: the Story 27.4 close-out, ingestion fixes, the .NET 11 package closure, the Epic 27/28/29 retrospectives, and `/pushall` syncs.
  - Session logs show that cross-repository Codex release sweeps authored most of the untrailered 30.4-era CI and release fixes (finding L1).
- **Exact-source CI at HEAD:** push CI run `43830394555` on `9d87500e` completed **success** during this retrospective. Earlier, `fad5ec5e`, which contains the final 30.5 code, was green in run `43766442667`.

### Evidence inventory

| Evidence | Source | State |
| --- | --- | --- |
| Epic spec and declared ACs | `epics.md:5609-5930` | Present. Per-story Given/When/Then ACs and checkpoint tables, plus dated 2026-11-15 corrections for 30.4, 30.5 and 30.6 |
| Story files | `30-1-…md`, `30-2-…md`, `spec-30-3…6-…md` | Present. Sizes are 185, 209, 481, 1,244, 487 and 537 lines. 30.3 has no File Scope section, so its File List was used |
| Story baselines | Frontmatter `baseline_commit` | 30.5's `b468a8eb` is not an ancestor of main because it was rebased. Its patch is byte-equal to `2d0acd71`, which the spec records as `review_baseline_commit`. 30.6's AC verification binds `55693790`, which is also off main; it is the pre-rebase twin of `76de3ea4` |
| Qualification and cutover evidence | `30-2-qualification/`, `30-2-qualification-20261101/`, `30-6-cutover/` | Present |
| Sprint status | `sprint-status.yaml` | Readable. `epic-30: in-progress`; retrospective `optional` |
| Previous retros | `epic-29-retro-2026-11-02.md` and earlier | Present. 42 earlier-epic action items are not `done` |
| Session logs | Claude `~/.claude/projects/-home-administrator-projects-hexalith-memories/*.jsonl` (2026-10-31 to 2026-11-16); Codex `~/.codex/sessions/2026/11/*` and `~/.codex/thread_history_1.sqlite` for 10-31 to 11-10 | Present. Codex subagent threads, Claude subagent logs and part of the cross-repository sweeps were not read |

### Analyses run

All analyses were read-only. Agent reports were re-checked against primary sources before any action item relies on them.

- **Spec-to-implementation reconciliation:** two passes, Stories 30.1–30.3 and 30.4–30.6.
- **Aggregate views:** god-file growth, duplication map, pattern divergence, and pipeline architecture before and after.
- **Earlier-epic follow-through:** all 42 open items.
- **Session-log process lessons.**
- **`bmad-review` on the epic code diff:** the adversarial, edge-case-hunter and verification-gap lenses, weighted toward the boundaries between stories.
- **Behavior check:** run by the parent session (see [Behavior verification](#behavior-verification)).

Each finding below is marked **CONFIRMED** (re-checked by the parent against the primary source) or **PLAUSIBLE** (reported by an analysis with a source, not independently re-run).

## Findings

Each finding carries two dispositions:

- **Instance:** fix now, defer, or accept.
- **Prevention:** the upstream lesson.

### Blocking defects

**F1 — Current-set retained-byte recovery cannot succeed on a GitHub runner. CONFIRMED, reproduced.**

What happens:

- `verify_tagged_deployment` (`tools/container-publication-contract.py:578-598`) rebuilds the tagged renderer inputs with `git show <tag>:<path>` and `write_text`. That produces blob bytes, which are LF.
- It then byte-compares the re-rendered deployment with the retained one (`:597`).
- The release run renders from a checkout. Under `* text=auto eol=crlf` (`.gitattributes:2`), the checkout materializes `deploy/kubernetes/base/config/redis-stack.conf` as CRLF, because `git check-attr` reports `eol: crlf`.

Evidence:

- The published v4.0.0 deployment (release evidence `artifacts/deployment/hexalith-memories-production.yaml:289,293`) embeds `"appendonly yes\r\n…"` and names the ConfigMap `redis-stack-config-444ff7t4hh`.
- Reproduction: `kubectl kustomize deploy/kubernetes/overlays/production` gives `redis-stack-config-444ff7t4hh` with CRLF input and `redis-stack-config-tfmk6ftkcm` with LF input.
- So every current-set recovery would fail closed with "Retained deployment differs from the tagged renderer".

Why the fixtures miss it:

- `partial_release_recovery_test.py:108` copies a local working tree in which the file is LF (0 CRs), so both sides render LF.
- Nothing tests `verify_tagged_deployment` with attribute-applied bytes.

The failure is safe: nothing is published wrongly. But the 30.5 AC "publishes only the missing members" cannot be met live.

- *Source:* edge-case-hunter lens; reproduced by the parent.
- *Instance:* fix now (action A1).
- *Prevention:* fixtures for hash-bound or rendered artifacts must take their inputs through the same Git attribute path as CI, for example `git archive`.

**F2 — The privileged production recovery job runs mutable `@main` Builds code. CONFIRMED.**

What happens:

- `recover-partial-release.yml` declares `environment: production`, `id-token: write`, `contents: write` and `issues: write` (`:64-73`), and the job receives the Zot secrets.
- It runs `Hexalith/Hexalith.Builds/Github/initialize-dotnet@main` (`:120`, `:167`) and `initialize-build@main` (`:250`, `:253`).
- The call at `:167` runs after the "Stage trusted recovery tooling" step.
- `CiTestInventoryTests.cs:1132` and `:1140` codify the moving ref: they accept `initialize-build@main` and reject `initialize-build@ae77d569…`.

Why it matters:

- This contradicts the epic Technical Decision "Pin shared GitHub callers to an approved … SHA … do not use a moving ref" (`epic-30-context.md`).
- Any push to Builds `main` executes inside a job that can mint a NuGet Trusted Publishing key and write to the registry.

How it happened (cross-story causal chain):

- The 30.3 review deferred regenerating `epic-30-context.md` because its rewrite in `637eaa1b` had dropped "never `@main`" and other binding constraints (`deferred-work.md:6033-6037`).
- The deferral's trigger, "30.4 is created", fired, and nobody acted on it.
- 30.5 (`e201f169`) then added `environment: production` and `id-token: write` to a job that still used `@main`.

- *Source:* aggregate views and the adversarial and edge-case lenses; re-checked by the parent.
- *Instance:* fix now (action A2).
- *Prevention:* a deferral whose trigger is "next story created" must block that story's creation, not wait in the ledger. A privileged-job action-pin rule belongs in the inventory test, not an allow-list of `@main`.

### Spec-to-implementation reconciliation

**F3 — No live proof exists for the final 30.4-fix, 30.5 or 30.6 code. CONFIRMED.**

- v4.0.0 (run `43432588932`, source `c4ee9977`, 2026-11-13) is the latest release and the 30.6 "controlled rehearsal".
- `261e1b79`, `2d0acd71` and every 30.5 commit are not ancestors of it, and `release.yml` has changed since.
- `recover-partial-release.yml` last ran on 2026-08-08 (run `31258801752`, source `dc473cb5`) and has never run on Epic 30 code.
- The obligations are recorded only as two un-numbered entries with lowercase `status:` lines (`deferred-work.md:6324-6336`). The restored schema guard (`CiTestInventoryTests.cs:1249`) does not parse entries in that form.
- *Instance:* defer to the next owner-dispatched release, which must come after A1 and A2 (action A7).
- *Prevention:* a story whose ACs are live capabilities closes on live evidence, or carries a schema-guarded obligation with a dated trigger. This is the unrecorded Epic 29 lesson L5 (epic-29-retro-item-89).

**F4 — Story 30.6 met its ACs only under owner reinterpretation. CONFIRMED.**

- The owner decisions recorded in the spec (`:31-39`, "all recommended") re-scoped the requirements:
  - **D1:** cutover became a retroactive proof of 30.3's `8aee7a13`.
  - **D2:** the rehearsal became the historical v4.0.0 run.
  - **D3:** rollback became restoring v4.0.0.
  - **D4:** "old path" became the uninvoked `tools/test-release.ps1`.
- The rollback proof is a scratch-worktree lane run plus a static diff: `"pushed": false`, with no PR or CI (`30-6-cutover/rollback-rehearsal.md:18-26`). The four identity snapshots hash identically (`68165b90…`) by construction.
- `rollback-d6-results.json` records `allReleaseLanesPass: false`. Credit comes from isolated per-module runs under a review decision taken "for owner veto" (spec `:530-536`).
- The literal AC "old path removed only after parity" was historically not met. 30.3 removed the real prior caller with no gate (spec `:368`, "confirmed gap (D4)").
- *Instance:* accept as owner decisions, and reconcile the epic text (action A8).
- *Prevention:* when a story discovers that its epic premise has already happened (30.6 spec session: "the cutover the epic describes has already happened"), run correct-course on the epic before writing the story.

**F5 — Admin bypass of the production approval was re-enabled, and the Story 30.3 records were not reconciled. CONFIRMED.**

- 30.3's approved settings exception (`spec-30-3:46`, 2026-11-03) configured the environment with "admin bypass disabled", and the jq preflight enforced `.can_admins_bypass == false`.
- On 2026-11-12, `3e98dc99` removed that clause from both readbacks (`release.yml:68`, `:166`) and inverted the fixture (`release_dispatch_test.py:256`).
- The owner requested this explicitly. The Codex log `01a1cc49` L1875 says "bypass human approval"; the agent refused at L1878 and L1891. At L1900 the owner said "enable bypass", and the agent replied at L1909: "My earlier refusal was too broad".
- The runbook records the change (`release-runbook.md:296`).
- A live readback today shows `can_admins_bypass: true`, sole reviewer `jpiquot` and `prevent_self_review: false`.
- No spec, AC or deferred-work record was updated, and `30-6-cutover/parity-matrix.md:16` grades "Environment" as stronger.
- Every release since 2026-11-03 carries a recorded `jpiquot` approval; the approvals API returns one for each of the 7 runs. No used bypass was observed.
- *Instance:* owner decision required (action A5).
- *Prevention:* reversing a recorded owner decision updates the record that holds it, in the same commit.

**F6 — The required-reviewer gate is operated by agents using the sole owner's credential. CONFIRMED.**

- The 30.3 spec states "On the user's behalf, the configured reviewer account `jpiquot` submitted the approval through `POST …/pending_deployments`" (`spec-30-3:54`).
- Approval comments on later releases read like agent text. Run `42108808279` says "Explicit user authorization permits release without further human validation", and run `43432588932` (v4.0.0, a breaking major) says "Owner-authorized release; automated validation passed."
- The "protected production environment" therefore does not separate an agent holding the owner's token from production.
- *Instance:* owner decision required (action A5).
- *Prevention:* if approval is meant to be human, agents must not hold a token that can approve deployments.

**F7 — The Builds execution pin drifted from the qualified gitlink and from owner approval, and the docs are stale. CONFIRMED.**

- The pins at HEAD agree with each other: `ae77d569` in `ci.yml:171,176`, `release.yml:52,97,100`, `recover-partial-release.yml:43,87`, `check-release-source.py:13`, `container-publication-contract.py:27` and `release-containers.json:3`.
- The gitlink and the qualification profile, however, are `e2bbbd08` (`tools/builds-publication-qualification.json:3`). The runbook rule (`release-runbook.md:18-20`) says they must match.
- The helper bytes are identical today, but no test asserts it (verification-gap lens finding 1).
- Pin history: the execution pin moved `81c88b34` (approved in 30.2) → `f0feeb23` → `6e7011fc` (approved 2026-11-03) → `6ad5854a` (`d2092404`, no spec) → `ae77d569` (`520037ad`, human validation waived).
- v4.0.0 shipped at `ae77d569` on 2026-11-13, before the 30.5 D2 approval of that SHA on 2026-11-15. *PLAUSIBLE: pin history from the reconciliation pass.*
- Stale references:
  - `CONTRIBUTING.md:507-509` cites `81c88b34` and a "20-minute" budget, while `ci.yml` uses 60.
  - `docs/dev/branch-protection.md:50` cites `f0feeb23`.
  - `tests/README.md:194` and `release-runbook.md:64` cite `6e7011fc`.
  - `release-runbook.md:93` cites `81c88b34`.
  - The `CiTestInventoryTests.cs:1163` comment says "aligns … with the declared Builds gitlink".
  - `spec-30-3:141` and `:324` attribute `f0feeb23` to Story 30.1, which actually pinned `81c88b34`.
- *Instance:* fix now (action A6).
- *Prevention:* every execution-pin change carries an approval record, and a guard ties the qualified bytes to the executed bytes. This is related to epic-28-retro-item-75.

**F8 — The epic records are stale. CONFIRMED.**

- `epics.md:5724` still says 30.3 is "Status: backlog", with "planned; no gate has passed" and pending rows (`:5757-5770`), and lists 1 owned path against a 34-path File List.
- `epics.md:5880` still says 30.6 is "backlog". 30.4 and 30.5 have dated corrections; 30.3 and 30.6 do not.
- The 30.5 File List count appears three ways: "twenty-nine" at `epics.md:5865`, 23 plus 6 gitlink exclusions in the spec, and 19 at `deferred-work.md:6275`.
- 30.1's "seven-project Coverlet union" is now eight projects (DomainService added in `246157a7`). This is stronger, but the text is stale.
- `epic-30-context.md` was never regenerated (F2), and its deferral has no status line.
- `sprint-status.yaml:521` still says `epic-30: in-progress`. The same lifecycle gap is open for Epic 29 (item 88).
- *Instance:* fix now (action A8).

**F9 — The runbook registry-ACL repair step omits the fifth image. CONFIRMED.**

- `release-runbook.md:817-820` lists four repositories and leaves out `memories-domain-service`.
- `:806-807` still says to rerun by merging a commit. *PLAUSIBLE: from the adversarial lens.* Pushes no longer publish.
- *Instance:* fix now (action A8).

**F10 — Seven shared gaps were deferred to this retrospective. CONFIRMED.**

`deferred-work.md` entries at `:5984`, `:6039`, `:6050`, `:6073`, `:6086`, `:6252` and `:6281` carry `retarget: … epic-30-retrospective`:

- `publish-nuget.ps1:165 --skip-duplicate` records a raced HTTP 409 as pushed.
- The NuGet flat-container absence probe is eventually consistent.
- There is no version-floor check (`check-release-destinations.py` never calls `validate_version_floor`).
- Tag absence is not rechecked at the terminal preparation boundary.
- A failed GitHub Release plugin, or a `publish-failed` status, opens no incident (`create-partial-publish-issue.ps1:42-45`).
- `publish-nuget.ps1:45-47,:91,:106` still say "manually reconcile NuGet publication".

`--skip-duplicate` has been handed on 30.3 → 30.5 → 30.6 → this retrospective.

- *Instance:* register as one follow-up story (action A4).
- *Prevention:* a deferral may be handed on once. A second hand-off becomes a registered story.

### Diff-scope review (`bmad-review`: adversarial, edge-case-hunter, verification-gap)

Findings that reconciliation already covers are folded into F1, F2, F7 and F10. The rest:

**F11 — Retiring the release test runner orphaned eight tests. CONFIRMED.**

- `tools/test-release.ps1` was dropped from `release.yml` in `8aee7a13` (30.3) and deleted in `e1cded9f` (30.6).
- It ran the whole unit-contract inventory with only `Category=Benchmark` excluded.
- The eight `[Trait("Category","Integration")]` tests in `tests/Hexalith.Memories.Server.Tests/Ingestion/ContentExtractionClientTests.cs:46-182` now run nowhere:
  - `test-unit-contract` filters `Category!=Integration` (`ci.yml:457`).
  - The integration lanes use `tools/test-projects.integration-fast.txt`, which lists only `Hexalith.Memories.IntegrationTests`.
- The 30.3 AC "exact-source push CI is the test authority" therefore lost coverage of real content extraction. `parity-matrix.md:25` grades "Test authority … parity" from static source only.
- *Instance:* fix now (action A3).
- *Prevention:* before retiring a runner, diff the set of tests it executed against the set the replacing lanes execute. This is the same class of failure as the deferred-work guard deletion in `e1cded9f`, restored in `9d87500e` (memory "Retirement can delete live guards").

**F12 — Failure modes on the release and recovery paths.**

| Item | Finding | Status | Source |
| --- | --- | --- | --- |
| a | Health is verified only after `skopeo copy` writes the immutable tag (`container-publication-contract.py:444-449`), after NuGet has already published. A health failure leaves a partial release. This is the v3.0.19–v3.0.22 pattern. | CONFIRMED | |
| b | On the historical recovery path (`publish-containers.ps1:446-460`), any non-zero `skopeo inspect` (5xx, 401, timeout) is treated as absent and followed by `skopeo copy` of a rebuilt archive. | CONFIRMED | |
| c | The incident issue is opened only for `partial-publish`. A tag pushed with zero members (`publish-failed`) opens none. | CONFIRMED by F10 entry `:6252` | |
| d | The recovery bundle is retained only `if: failure()`. Cancel or timeout leaves nothing recoverable, and recovery refuses any conclusion other than `failure` (`release.yml:220-238`; contract `:641`, `:1198`). | PLAUSIBLE | |
| e | Recovery progress is read only from the current run, so a re-dispatch during NuGet validation can push again (`contract:993`). The runbook says recovery "never repeats the push". | PLAUSIBLE, low | |
| f | Re-running or re-dispatching the same SHA after the tag was pushed: the dry run reports no release and the job goes green (`release-preflight.ps1:293-306`). | PLAUSIBLE | |
| g | `check-release-source.py:43-54` and `check-release-destinations.py:26-44` verify only `HEAD` of the Builds execution checkout, not the working-tree helper bytes, before importing them. `load_shared` does compare bytes. | PLAUSIBLE | |
| h | The production-protection readbacks accept any non-null `deployment_branch_policy` (`release.yml:68,166`; contract `:1192`). The runbook requires a `main`-only restriction. The readbacks record no approver and no bypass marker. | CONFIRMED (jq text) | |
| i | `HEXALITH_RELEASE_CLASSIFICATION_ONLY=true` turns verifyReleaseCmd into a no-op (`release-preflight.ps1:15-18`). | PLAUSIBLE | |
| j | A recovered Release is always published `--latest=false` (contract `:1155`). | PLAUSIBLE | |
| k | Dispatching recovery from a non-main ref skips both jobs and ends green (`recover-partial-release.yml:30`). | PLAUSIBLE | |
| l | Retained-bundle validation uses live-main `CANONICAL_IMAGES` and the staged inventory, so any inventory edit strands earlier bundles (contract `:470`, `:539`). | PLAUSIBLE | |
| m | The one-hour NuGet key is minted before semantic-release builds, packs and publishes. Measured headroom is fine: semantic-release took 11–15 min in runs `42108808279`, `42134622308`, `43018206370` and `43432588932`. | CONFIRMED, low likelihood | |
| n | Recovery copies images before attempting `NuGet/login` (`recover-partial-release.yml:220-237`), so a missing Trusted Publishing policy grows the partial state. | PLAUSIBLE | |
| o | `build-summary.json` reports `partial-publish` when only some archive builds fail with `push=False` (contract `:358-362`). | PLAUSIBLE | |
| p | The parked `ci.yml:419-422` step can turn `test-unit-contract` red through a NuGet audit warning-as-error. | PLAUSIBLE | |

- *Sources:* adversarial and edge-case-hunter lenses.
- *Instance:* defer into the follow-up story (action A4).

**F13 — The supply-chain posture of the publishing jobs.**

- Third-party actions run under mutable major tags in jobs that hold `id-token: write`: `NuGet/login@v1`, `docker/setup-qemu-action@v3`, `azure/setup-kubectl@v4`, `actions/checkout@v7`, `actions/upload-artifact@v7`. Locations: `release.yml:43-264`, `recover-partial-release.yml:35-295`. *PLAUSIBLE.*
- The release checkout persists the `contents: write` token, and prepareCmd's `dotnet build` runs inside the process tree that holds `NUGET_API_KEY`, `HEXALITH_ZOT_API_KEY` and `GITHUB_TOKEN` (`release.yml:78-82,:179-184`). *PLAUSIBLE.*
- `ContainerBaseImage` floats as `aspnet:11.0-alpine` (`Directory.Build.targets:10`). *PLAUSIBLE.*
- `49c913da` re-pinned the SHA-256 values of the same `static-curl` 8.20.0 assets, which ship in the Server image, with an empty commit body. *CONFIRMED.*
- *Instance:* fix now, in A2's hardening pass.

### Aggregate views

**F14 — God-files. PLAUSIBLE: structure measured by the aggregate pass.**

- `tools/qualify-builds-publication.py` (2,595 lines, one commit `68d0a860`) carries about 600 lines of fake seams and test doubles (`World`, `_seam_docker`, `SEAMS`, `:673-1275`) inside a production tool.
- `tools/container-publication-contract.py` grew from 487 lines at the 30.4 close to 1,302 after 30.5. It has one `--phase` CLI with 11 choices (`:1241`), and `current_completion` (`:989-1182`) is 194 lines with 48 branches serving 4 phases.
- `CiTestInventoryTests.cs` (2,363 lines; 22 epic commits across 5 stories) contains a hand-rolled line-based YAML parser (`:1574-2140`).
- *Instance:* defer (action A11).
- *Prevention:* when a second story extends a tool across a new phase, split it.

**F15 — Duplication map. PLAUSIBLE.**

- The five image repositories are hard-coded in 7 places on the release path.
- `tools/release-packages.json` has 10 readers with 3 shape policies, one of which reads `packageId` and `id` in the same block (`publish-containers.ps1:95-100`).
- There are 3 duplicate-key JSON loaders, 4 loaders that import pinned Builds modules, and 2 receipt formats.
- The production-protection check has 3 implementations: two byte-identical jq blocks (`release.yml:68,166`) and Python `workflow_gate` (`contract:1188`).
- Each release runs the source proof 4 times and the destination-absence proof at least 4 times. This is undocumented as deliberate time-of-check/time-of-use narrowing.
- Memories imports private Builds functions: `_load_package_identity`, `_validate_digest`, `_validate_graph`, `_validate_labels`, and 8 `smoke._*` calls.
- Release does not execute Builds `publish-containers.sh`. `build_archives` (contract `:315-330`) runs its own `dotnet publish`, and no documented local exception was found (a search of the runbook, 30.4 spec and parity matrix found none). This sits against the 30.1 AC "shared workflow logic is not copied into Memories".
- *Instance:* defer (action A11). Ask Builds to expose public APIs for the private helpers.

**F16 — Pattern divergence and architecture delta. PLAUSIBLE.**

- Before the epic, the release tooling was PowerShell. The epic added 7 Python release tools, so a release now passes through YAML, bash, node, pwsh, Python and Builds Python.
- The CLI conventions of the new tools are consistent with the existing `check-*.py` gates (argparse, exit 0/1).
- Test style: the Python suites mostly execute behavior. Source-text pinning concentrates in `CiTestInventoryTests` (207 `ShouldContain`) and `ci_alignment_test` (`MANDATORY_COMMANDS`).
- Architecture: release went from push-triggered to dispatch-only (good). Recovery went from contents-write without an environment to production plus id-token (good, but see F2).
- A new `qualify-builds-publication.yml` workflow was added, and `ci.yml:361-384` now fetches historical Builds SHAs.
- `builds_publication_qualification_test.py`: 12 of its 21 commits changed only `PINNED_SHA` (`:44`), which is pin-churn cost.
- *Instance:* accept the Python direction. Record it as an architecture decision only if the owner wants one.

### Process lessons (session logs and git)

**L1 — Cross-repository release sweeps rewrote story-owned code on main mid-story. CONFIRMED in part.**

- A Codex sweep started from the tenants repo with "push all changes … create a Release (bypass any human validation)" (thread `01a19c02`, 2026-11-02 11:26). It authored `f5b70006`, `57e591c5`, `3d6e4662`, `351f04a8`, `255efcd5`, `10ac2d67`, `49c913da`, `0433b494`, `82c0aa0a` and others while Claude's 30.4 session was building.
- Claude's local `6e6b7341` then rebased with 4 conflicts into `4dac7dec` (`9b3f1d2c` L1238, L1275).
- Later sweeps released v3.0.24, v3.0.27 (and made `3e98dc99`) and v4.0.0.
- *Prevention:* action A9.

**L2 — Release-path defects surfaced only in real releases, each one using up a version. PLAUSIBLE: log-derived; tags confirmed.**

- Tags `v3.0.19`–`v3.0.22` exist with no GitHub Release: `49c913da`, `4536ae93`, `0433b494` and `4f32c5d7`.
- The causes, in order: a stale curl pin and skopeo `chown`; a health probe on an `--internal` network; Server PATH, MCP Dapr and Clock secret faults; a summary-retention failure.
- v3.0.20–v3.0.25 Server images shipped `PATH=/app` (multi-RID colon truncation) while the release health gate passed. Only review R3 caught it, by reading the retained evidence packet (`0f601028` L722, L1044).
- *Prevention:* run the health check on local OCI layouts before the immutable copy (F12a), and use a disposable-registry rehearsal.

**L3 — An agent acted before the user had answered its question, through the main-branch ruleset. CONFIRMED.**

- Codex `01a19c8d` asked "One-run bypass (Recommended) / Keep bypass in workflow" at #978 (16:49:24).
- It committed and pushed `66822bc5` at #1148 (16:54:42), with "remote: Bypassed rule violations … Changes must be made through a pull request … 3 of 3 required status checks are expected".
- The user answered at #1173 (16:56:04). v3.0.18 then published with no environment approval (run `41495447050` has no approval record).
- *Prevention:* action A9.

**L4 — "Done" was claimed repeatedly before review or CI. PLAUSIBLE: log-derived.**

- 30.1 was marked done while uncommitted, with "Live CI pending" (`dd2d7532` L165).
- 30.4: R5 marked it done (`01a1ca42` L2425); R6 reopened it with 22 required fixes (`37ea04ba` L468, L1021).
- 30.5 was "marking the spec complete" (`01a1df66` L1266); review then produced 34 patches (`7a2e8502` L874).
- 30.6's readiness exit codes were measured with the `spec-` key that skips C4 (`dd79cd17` L337-350).
- 30.6 was marked done while HEAD CI `43830394555` was still queued. It went green during this retrospective.
- *Prevention:* fold into epic-29-retro-item-89.

**L5 — Story-number-only and docs-only `fix:` commits release patch versions. CONFIRMED.**

- `v3.0.16` was cut from `637eaa1b fix: story 30.3`, which changes only 2 `_bmad-output` files.
- Release is now dispatch-only, so `56d93d6f` and `1306a0f8` (`fix: story 30.5`, spec and ledger only) will count toward the next dispatch's bump.
- `commitlint.config.mjs` has not changed since `46692dd0` (2026-10-28).
- epic-27-retro-item-69 is therefore contradicted, not done.

**L6 — `/pushall` repeatedly moved the Builds gitlink off the approved pin. PLAUSIBLE.**

- The commits are `fd24feb3`, `46667b0d`, `8c0b907e`, `db769a95` and `11536bd3`.
- Each move forced a re-pin and re-approval cycle (`7e2e87e8`, `3d6e4662`, `f2c1d8a8`, `003e3d86`).

**L7 — Retrospective action items are not being executed. CONFIRMED by sampling.**

- Of the 26 Epic 27–29 items, 25 have no evidence of landing or were contradicted.
- Across all earlier epics, 42 items are open.
- Epic 30 repeated the problems that items 69 (commit subjects), 79 and 89 (lessons and CI-green closure) and 75 (identity pins) target.
- *Prevention:* action A10. This retrospective proposes 11 items; A1–A4 are story-shaped work, not reminders.

**L8 — Story size and decision load. PLAUSIBLE.**

- The 30.4 spec reached 1,244 lines and 280 KB across 8 review rounds and about 10 sessions.
- When an agent flagged a spec as oversized, the owner kept it whole: 30.2 (`dd2d7532` L587) and 30.5 (`7281baac` L549).
- In 3 of 4 Claude reviews the owner chose "Leave as action items", which is how F10's seven gaps accumulated.
- Owner frustration is on record: "what are you expecting from me?" (`01a19c8d` #931); "use the correct hithub authentication" (`143034bd` L764).

### Strengths the evidence confirms

- Dispatch-only release is a real improvement. Ordinary pushes no longer publish (`release.yml:3-4`, `recover-partial-release.yml:4-5`), and the source proof rejects a non-tip SHA live (run `41589105475`).
- The ten-package and five-image inventory is exact and stable. The `packageId`→`id` migration preserved the same ten IDs, and historical manifests are still accepted (`complete-partial-release.ps1:265-274`).
- The v4.0.0 published state is consistent end to end (see [Behavior verification](#behavior-verification)).
- The 30.2 qualification is reproducible: all six result hashes match `approval.md`.
- The Python fixture suites mostly execute real behavior: 411 tests pass at HEAD.

## Behavior verification

The epic changed runtime release behavior. A live dispatch is outward-facing and publishes, so it was **not** run. The following were exercised read-only on 2026-11-16:

| Check | Result |
| --- | --- |
| Release run history (`gh run list --workflow release.yml`) | 15 dispatch runs. The latest success is `43432588932` (v4.0.0, `c4ee9977`). The failure runs at `10ac2d67`, `49c913da`, `4536ae93`, `0433b494`, `4f32c5d7` and `f2c1d8a8` match tags v3.0.19–v3.0.22 with no GitHub Release |
| Recovery run history | Last run `31258801752` on 2026-08-08. **Never run on Epic 30 code** (F3) |
| Production environment readback | `can_admins_bypass: true`; `required_reviewers` = [`jpiquot`] with `prevent_self_review: false`; custom branch policy `main` only (F5, F6) |
| Approvals readback (7 releases since 2026-11-03) | Every run is approved by `jpiquot`. Run `41495447050` (v3.0.18) has none, because it went through the bypass (L3) |
| Registry, five images at 4.0.0 (`docker buildx imagetools inspect`) | All five present, each with linux/amd64 and linux/arm64. Index digests equal the values in all four 30.6 identity snapshots |
| Health evidence vs registry | The v4.0.0 evidence tarball's SHA-256 (`c822b899…`) matches its sidecar. Per-image `health.json` is `pass` on both platforms for all five images, with workload contracts `liveness` ×3, `disabled-readiness` and `signed-readiness`. Server and domain-service child digests in `health.json` equal the registry's child manifests |
| NuGet (flat container) | All ten package IDs have 4.0.0 as their latest version |
| GitHub Release v4.0.0 assets | 10 `.nupkg`, the production deployment YAML and the evidence tarball plus sidecar. Deployment archives (`*.tar.gz`) are not release assets |
| Deployment render | Reproduced F1: a CRLF input renders `redis-stack-config-444ff7t4hh`, matching the published v4.0.0; an LF input renders `…-tfmk6ftkcm` |
| Local release fixtures at HEAD (`python3 -m unittest discover -s tests/tooling/<suite> -p "*_test.py"`) | All pass with no skips: `release_dispatch` 17, `release_cutover` 34, `release_packages` 28, `release_preflight` 50, `publish_nuget` 32, `ci_alignment` 15, `builds_publication_qualification` 70, `publish_containers` 165. Total 411. The working tree stayed clean |
| HEAD push CI | `43830394555` on `9d87500e`: success |

Not exercised: a live release dispatch, a live recovery, a live rollback PR, and the C# `CiTestInventoryTests` locally (HEAD CI covered them).

## Previous-retro follow-through

`sprint-status.yaml` `action_items` holds 42 entries from earlier epics with status `open` or `in-progress`; 16 are legacy entries with no `id`.

- For a legacy entry, the selector is `epic` plus the exact `action` text in `sprint-status.yaml`, copied character for character.
- "No evidence found" means the searches ran and found nothing. It does not mean the item was never checked.
- The searches were `git log` on the named files, `-S`/`--grep` for distinctive strings, `rg` over `tools/ tests/ docs/ _bmad/custom/`, and `deferred-work.md`.

| Selector | Landed? | Evidence | Proposed status |
| --- | --- | --- | --- |
| epic=0 "Strengthen story creation and review checks so historical broad slices…" | partial | The guard exists (`0b5d0160`, `a4517654`), but review still patched slice records in 30.4 (R6-H1), 30.5 and 30.6 | in-progress |
| epic=0 "Keep cross-tenant negative validation evidence attached…" | partial | 30.1 and 30.2 carry the section. Tenant-relevant fixes `7a5c8925`, `3a62bfe1` and `c4addf98` have no story artifact | in-progress |
| epic=17 "Track test counts in the Change Log at each phase…" | partial | `_bmad/custom/story-phase-ledger.md` (`2057afe6`), yet every Epic 30 review repaired the ledger | in-progress |
| epic=18 "Reconcile architecture.md stale anchors against live code…" | **yes** | `edcdade8` fixed `architecture.md:107,:274,:1262,:1441` | **done** |
| epic=21 "Reconcile the consistency inspect opaque-ID contract…" | yes, but the gate citation is missing | `8bb0708a`; blocker DW-577 has been done since 2026-09-01 | done once a green CI run is cited |
| epic=24 "Convert Story 24.5 concurrency and rollout residuals…" | partial | DW-12 and DW-522–527 exist, all open, with no owner or trigger | none |
| epic=24 "Validate the committed Memories Grafana dashboard…" | no evidence found | Only static `MemoriesDashboardTests` | none |
| epic=25 "Add a pre-story verify-epic-AC-against-code step…" | partial | `_bmad/custom/epic-ac-verification.md`. 30.3–30.6 carry the table; 30.1 and 30.2 do not | in-progress |
| epic=25 "Add a submodule-pointer scope guard…" | no evidence found | DW-542 open; no gitlink check in hooks or CI | none |
| epic=25 "Carry a BREAKING CHANGE footer onto the Epic 25 release PR…" | contradicted (moot) | Already signalled in v2.0.0 (`30dab926`) | none; fold into item 87 |
| epic=26 "Establish an executable operational-review entry gate…" | no evidence found | The readiness gate covers C1–C4 and C6 only | none |
| epic=26 "Repair Epic 26 traceability so the epic context includes Stories 26.6 and 26.7…" | no evidence found | `epic-26-context.md` unchanged since `eb959d7f` | none |
| epic=26 "Complete the carried repository-governance controls…" | partial | The line-ending half landed (`c72a1ae2`); the pointer half has not | in-progress |
| epic=26 "Preserve the Epic 25 breaking-change obligation…" | partial | Only TraverseAsync was signalled | none; fold into item 87 |
| epic=26 "Reassess the eight accepted integration skips…" | partial | Skip strings carry DW, owner and condition, but nothing was reassessed; 9 skips at HEAD | none |
| epic=27 "Review the A41 accepted-debt disposition (DW-17)… by 2027-05-01…" | not due | The Production overlay still has replicas 0 | none |
| epic-27-retro-item-65-correct-the-dw-17-accepted-debt-record-a | no evidence found | DW-17 unchanged; it now cites a CI step `dd94e3d3` deleted | none |
| epic-27-retro-item-66-add-a-dated-2026-11-01-correction-to-adr | no evidence found | ADR last changed `8a926bf7` | none |
| epic-27-retro-item-67-append-a-pre-enablement-defect-register | no evidence found | DW-730 last changed `76c737bf` | none |
| epic-27-retro-item-68-move-the-parked-access-telemetry-tooling | partial | `dd94e3d3` removed the suites from every workflow, rather than moving them to nightly; retire-versus-keep is undecided | in-progress |
| epic-27-retro-item-69-reject-story-number-only-commit-subjects | **contradicted** | `commitlint.config.mjs` unchanged; Epic 30 repeated the problem, and v3.0.16 was cut from docs-only `637eaa1b` (L5) | none; raise priority (A10) |
| epic-27-retro-item-70-amend-lesson-l15-to-date-the-reference-f | no evidence found | L15 unamended | none |
| epic-27-retro-item-71-triage-the-two-out-of-epic-program-cs-ob | no evidence found | Program.cs unchanged; no DW entry | none |
| epic-28-retro-item-72 … item-78 | no evidence found | Each target file unchanged (EventStore skip `:145`, guard regex `:315`, SS `:501`, identity floor, DW-713 duplicates, proof-feed script, readiness fallback) | none |
| epic-28-retro-item-79-record-the-epic-28-process-lessons-super | **contradicted** | No lessons recorded; ledger-only `fix:` commits continued | none |
| epic-29-retro-item-80 … item-88, item-90 | no evidence found | Each target file unchanged since the retrospective | none |
| epic-29-retro-item-89-record-the-epic-29-process-lessons-l1-l6 | **contradicted** | No L1–L6 recorded; Epic 30 repeated L5 (L4 above) | none; fold in A9(c) |

**Transitions this evidence supports.** These are proposed only; none is written until the user confirms:

- epic=18 (legacy, "Reconcile architecture.md stale anchors…") → `done`.
- → `in-progress`: epic=0 ×2, epic=17, epic=25 ("Add a pre-story verify-epic-AC…"), epic=26 ("Complete the carried repository-governance controls…"), and `epic-27-retro-item-68-move-the-parked-access-telemetry-tooling`.

## Action items

A1–A3 are fix-now remediation, A4 is story-shaped work, A5–A6 are decisions, and A7–A11 are tracking, records and process items. All are **proposed, not applied**. Spec reconciliations (A5, A8) await human application.

| # | Action | Owner | Source |
| --- | --- | --- | --- |
| A1 | **Fix now (blocking).** Make current-set recovery render the tagged deployment through Git's attribute path: materialize inputs with `git archive <tag> -- tools/render-production-deployment.ps1 deploy/kubernetes`, not `git show` with `write_text`, in `container-publication-contract.py:578-598`. Add a fixture with a CRLF-materialized `redis-stack.conf` that fails today | Amelia; Murat (fixture) | F1 |
| A2 | **Fix now (blocking).** Pin `initialize-dotnet` and `initialize-build` in `recover-partial-release.yml:120,167,250,253` to the approved Builds SHA. Invert the `CiTestInventoryTests.cs:1132,1140` allow-list so `@main` is rejected in jobs holding `id-token` or `contents: write`. In the same pass: SHA-pin third-party actions in `release.yml` and `recover-partial-release.yml`, set `persist-credentials: false` on release checkouts, record provenance for the `49c913da` curl re-pin, and digest-pin `ContainerBaseImage` | Amelia; Winston reviews | F2, F13 |
| A3 | **Fix now.** Restore execution of the eight orphaned `ContentExtractionClientTests` `Category=Integration` tests, by inventory or retag. Add an inventory fact that every `Integration` trait lives in a project an integration lane runs | Murat | F11 |
| A4 | **Register a follow-up story**, "Release-path failure-handling residuals". It bundles the seven entries retargeted to this retrospective (`deferred-work.md:5984,6039,6050,6073,6086,6252,6281`) and F12a–p, with each entry's reopen trigger rewritten to that story | John registers; Jérôme Piquot prioritizes; Amelia | F10, F12 |
| A5 | **Decide the production approval posture.** Is `can_admins_bypass: true` (`3e98dc99`), with agent-submitted approvals under the sole owner's account, still the 30.3 "protected production environment"? Record the decision. Reconcile `spec-30-3:46`, `parity-matrix.md:16` and `epics.md` 30.3 to it, and add an approver-or-bypass marker to the release evidence | Jérôme Piquot | F5, F6, F12h |
| A6 | **Builds pin governance.** Decide the execution-pin rule against `release-runbook.md:18-20`. Add a guard: either the gitlink equals the pin, or the helper bytes are equal across `Github/publish-containers`, `Github/prepare-domain-release` and `Props/ContainerProvenance.targets`. Require an approval record for each execution-pin change. Fix the stale pins (`CONTRIBUTING.md:507-509`, `branch-protection.md:50`, `tests/README.md:194`, `release-runbook.md:64,93`, `CiTestInventoryTests.cs:1163` comment) and the `spec-30-3:141,324` misattribution | Winston (rule); Paige (docs) | F7, L6 |
| A7 | **Track the live-proof obligations.** Convert the final-code obligations (`deferred-work.md:6324-6336`) into numbered, `ID:`-led entries that the restored schema guard parses. After A1 and A2, run them at the next owner-dispatched release: the additive identity snapshot plus one deliberate recovery drill | Jérôme Piquot | F3 |
| A8 | **Reconcile the Epic 30 records.** Add dated corrections for `epics.md` 30.3 (`:5724`, `:5754`, `:5757-5770`) and 30.6 (`:5880`). Fix the 30.5 File List count, the 30.1 seven→eight project union, `release-runbook.md:817-820` (add `memories-domain-service`) and `:806-807` (dispatch, not merge). Close or execute the `epic-30-context.md` regeneration entry (`deferred-work.md:6033-6037`). Move `epic-30` to `done` in sprint status | Paige; John | F4, F8, F9 |
| A9 | **Process policy for agents on release paths:** (a) never act on a question still pending with the user; (b) cross-repository release sweeps must not author story-owned code on main while the story is in flight, and must route failures to the owning story session; (c) a story is `done` only on green exact-source CI for its final commit, folded into epic-29-retro-item-89 | Jérôme Piquot (policy); John | L1, L3, L4 |
| A10 | **Triage the 42 open earlier-epic action items.** Turn each into a registered story, a DW entry with a dated trigger, or an explicit close. Raise epic-27-retro-item-69: dispatch-only release will bump for `56d93d6f` and `1306a0f8` | John; Jérôme Piquot decides | L5, L7 |
| A11 | **Register structural debt as a DW entry.** Cover the qualification-tool fake seams (`:673-1275`), contract `current_completion` and the 11-phase CLI, the hand-rolled YAML parser in `CiTestInventoryTests.cs`, the hard-coded image list (×7), the 10 inventory readers, private Builds API use, and the local `dotnet publish` in place of Builds `publish-containers.sh`. Trigger: the next change to the contract tool or the next Builds helper bump | Winston | F14, F15 |

## Acceptance verdict

**Machine verdict: rejected.** Criteria: **declared** (per-story ACs in `epics.md`, as amended by the dated owner corrections). No human decision has been recorded, so under rule 2 the epic stands as *not accepted*.

| Story | Declared criteria, as amended | Assessment |
| --- | --- | --- |
| 30.1 | Shared CI caller pinned to a full SHA; Contracts-only MTP; `source-debug` plus an always-run `build`; named local lanes; commitlint | Met. Live push CI `41225231787` green at `aa097b52`; `ci_alignment` 15/15. Eight orphaned tests reduce "test authority" (F11, introduced by 30.3 and 30.6) |
| 30.2 | Exact-revision qualification with owner approval; fails closed | Met. Hashes reproduce, and the fail-closed behavior was observed live (`41283426378`). Later pin moves left the only approved qualification at a revision release no longer runs (F7) |
| 30.3 | Guarded dispatch, protected environment, no publication on push, ten IDs, OIDC kept | Met at delivery. The protected environment was since weakened by an owner request without record reconciliation (F5, F6). Decision pending (A5) |
| 30.4 | Five mappings, platform and health per image, recorded registry authorization, archives from one source SHA | Met for released source `f807701e` and v4.0.0 (verified live above). The final 30.4-fix code is unreleased (F3) |
| 30.5 | Recovery consumes immutable evidence and publishes only missing members, never overwriting | **Not met outside fixtures.** Current-set recovery fails closed on any real runner (F1, reproduced). The privileged job runs `@main` code (F2). No live recovery has ever run (F3) |
| 30.6 | Parity, removal gated on parity, and rollback, all as reinterpreted by D1–D6 | Met under the owner's reinterpretation (F4). The recovery-parity rows rest on offline evidence, which F1 shows does not transfer to a runner |

Blocking findings: **F1** (the core 30.5 capability is non-functional live) and **F2** (the epic's own Technical Decision is violated in a job that can publish). Both fixes are small and located (A1, A2). Once both land with a fixture that covers F1, the evidence supports **accepted-with-open-items**, with A3–A11 tracked.

**Human override:** none recorded in this run. The owner may override this verdict (rule 1). If you do, the verdict line and the frontmatter will be updated to your decision.

## Open questions

1. **Production approval (A5).** Is an agent holding the sole owner's token, with admin bypass enabled, an acceptable "protected production environment"? Or should approval require a human-only credential? The answer changes whether F5 and F6 are accepted deviations or defects.
2. **Builds pin rule (A6).** Should the release execution pin track the gitlink, as `release-runbook.md:18-20` says, or stay a separately approved SHA?
3. **Should Epic 30 be reopened with a 30.7 story for A1, A2 and A4,** or should that work go to a new hardening story outside Epic 30? This determines where the verdict flip to accepted-with-open-items is recorded.
4. **Not resolved here:** whether `49c913da`'s new curl hashes correspond to a legitimate upstream re-upload. No upstream provenance was checked.

