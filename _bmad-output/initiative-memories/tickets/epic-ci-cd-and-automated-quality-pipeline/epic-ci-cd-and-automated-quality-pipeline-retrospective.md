---
type: "retrospective"
epic: "epic-ci-cd-and-automated-quality-pipeline"
title: "CI/CD & Automated Quality Pipeline retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-11-retro-2026-04-26.md", "_bmad-output/initiative-memories/archive-v6/retrospectives/epic-11-retro-2026-04-30.md"]
---

# CI/CD & Automated Quality Pipeline retrospective

## epic-11-retro-2026-04-26

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-11-retro-2026-04-26.md`

# Epic 11 Retrospective — CI/CD & Automated Quality Pipeline

- **Epic:** 11 — CI/CD & Automated Quality Pipeline
- **Stories:** 11.1 (GitHub Actions Build & Test Pipeline), 11.2 (Semantic Release & NuGet Publishing)
- **Status:** Both `done` — bundled in commit `5eecf4c` on 2026-04-26
- **Retrospective date:** 2026-04-26
- **Facilitator:** Amelia (Senior Software Engineer)
- **Project lead:** Jerome
- **Format:** First formal retrospective for this project; no prior commitments to audit
- **Forward scope:** Epic 11 is the **final planned epic** in `_bmad-output/initiative-memories/archive-v6/epics.md` — the next-epic-preparation track is replaced by a post-MVP transition discussion

---

## Epic 11 Summary

### Delivery Metrics

| Metric | Value |
|---|---|
| Stories planned | 2 |
| Stories delivered | 2 (100%) |
| Delivery shape | Single bundled diff on `main` (uncommitted at review time, then squashed into commit `5eecf4c`) |
| Adversarial review layers | 3 (Blind Hunter + Edge Case Hunter + Acceptance Auditor) |
| Review findings | 8 decision-needed + 18 patch + 25 defer + 17 dismissed |
| Patches applied | 16 of 18 (P9, P16 deferred as S11-FB, S11-FC) |
| Decisions resolved | 8 of 8 |
| New deferred-work entries | 4 (S11-FA, S11-FB, S11-FC, S11-FD) |
| Course corrections post-`done` | 1 (W10 — AC #6 status visibility) |
| Pre-existing baseline test failures touched | 4 (3 fixed in 11.1, 1 retained as S11-FA tracked baseline) |
| Final integration-fast result | 159 passed / 49 skipped / 0 failed |
| Final Docker-free `test-unit-contract` count | Contracts 468 + Server 1514 + Cli 325 + Mcp 76 + EventStore 84 = **2,467 tests** |
| Packages packed (validated, not yet published) | 7 (`Contracts`, `Client.Rest`, `Redis`, `Cli`, `Mcp`, `EventStore`, `Telemetry`) |

### Quality and Technical State

- ✅ CI workflow shipped with three stable check names: `build`, `test-unit-contract`, `integration-fast`
- ✅ Reflection-based public-contract serialization coverage test prevents undocumented Contracts.V1 type drift
- ✅ Single source of truth for test-project inventories (`tools/test-projects.*.txt`) — read by `test.sh`, `test.ps1`, `test-release.ps1`, and asserted by `CiTestInventoryTests`
- ✅ semantic-release configured with `branches: ["main"]`, conventional-commits classification, `tagFormat: "v${version}"`, and full plugin chain
- ✅ `pack-release.ps1` redesigned — one solution-wide `dotnet build` with version pinned, then `dotnet pack --no-build` per package — eliminates diamond-dependency metadata drift
- ✅ Package validation script enforces case-sensitive PackageId equality (`-cne`) and strict-equality NuGet bracket-range parsing (`[X, )`) for cross-package dependency versions
- ✅ Workflow action versions consistently pinned at `@v6` / `@v5` across `ci.yml` and `release.yml`
- ⚠️ AC #6 (`main` branch protection) is **External Action Pending** — maintainer-only GitHub-settings step waiting on the first CI run to expose check names
- ⚠️ `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag` retained as a tracked baseline filter in `tools/test-release.ps1` (S11-FA)
- ⚠️ `release.yml` does not gate publish behind `integration-fast` (D3 accepted dev-note deviation); partial-publish alerting deferred (S11-FD)

### Business Outcomes

- ✅ **Epic 11 goal met**: every PR will be auto-built and tested; releases will publish NuGet packages with semantic versioning from conventional commits; CONTRIBUTING.md covers the open-source contributor journey
- ✅ **Cross-cutting infrastructure thesis validated**: a contributor can clone, run `dotnet build` and the Docker-free test command, and get green without Docker
- ✅ **Release automation self-contained** — Story 11.2 ships independently of Story 11.1 by design (AC #6 in 11.2)
- ⚠️ **First real release has not yet run** — branch protection + first green workflow run + first conventional commit landing on `main` are all required before the system proves itself end-to-end

---

## Discussion — What Went Well

> Amelia (Developer): "Let's start with the wins. This was a hard epic — cross-cutting infrastructure, two stories bundled into one diff, and a 3-layer adversarial review on top. A lot still went right."

> Alice (Product Owner): "I'll start with the obvious one. We delivered the entire CI/CD foundation in a single working day — both stories from `ready-for-dev` to `done` on 2026-04-26."

> Charlie (Senior Dev): "And not a sloppy 'done' — we shipped through a 3-layer adversarial review and resolved all 8 decisions plus 16 of 18 patches. The two we deferred (S11-FB compile-time surfaces, S11-FC stale-tag preflight) are explicit follow-ups, not abandoned issues."

**Concrete wins worth replicating:**

1. **Single-source-of-truth pattern for test inventories.** `tools/test-projects.unit-contract.txt`, `…integration-fast.txt`, `…benchmark.txt` are read by every script and the workflow, with `CiTestInventoryTests` asserting drift detection. This pattern caught P4 (test-release.ps1 reintroducing a divergent list) and is reusable wherever "same list in N places" appears.
2. **Reflection-based contract coverage** (`PublicContractSerializationCoverageTests`). Discoverability beats manual lists — if a new public `Contracts.V1` type ships without a round-trip test, CI fails. Generalizable to any "must enumerate every X" requirement.
3. **`pack-release.ps1` build-once-pack-many redesign** (D7). One solution-wide `dotnet build -p:Version=$Version`, then loop `dotnet pack --no-build` per package. Eliminates a class of diamond-dependency intermediate-metadata bugs that wouldn't have shown up until the first multi-package release.
4. **Bundled adversarial review on a coupled diff.** Reviewing 11.1 + 11.2 together (because they shared workflow files, scripts, and CONTRIBUTING.md) found cross-story drift (P3 action versions, P4 inventory) that two separate single-story reviews would likely have missed.
5. **Task 0 "reconcile inventory before writing YAML"** in 11.1. Catching that `tools/test.*` was missing `Mcp.Tests` and `EventStore.Tests` — and including `Benchmarks` it shouldn't run — *before* writing CI YAML prevented a green-but-misleading first run. Load-bearing scoping work.
6. **Integration-fast stabilization made a real signal.** The first run failed 11 tests (MCP DAPR, audit/log streams, semantic ranking). Fixing them produced 159/49/0 — the signal is now trustworthy rather than "always-flaky-so-ignore."
7. **Course correction is now a visible status, not a buried concession.** W10's "External Action Pending" header on `11-1-…md` makes AC #6's maintainer dependency unmissable. This is a documentation pattern worth keeping.

---

## Discussion — What Didn't Go Well

> Amelia (Developer): "Now the harder half. None of this is blame — these are systemic patterns to learn from."

> Charlie (Senior Dev): "I want to flag the biggest one first: D5."

### Pattern 1 — Story file-scope guardrail is unenforced

**What happened:** Story 11.2's spec explicitly said *"Avoid runtime `.cs` changes unless Task 0 deliberately changes package boundaries. This story should not change service behavior."* The bundled diff included **runtime `.cs` changes** in `src/Hexalith.Memories.AppHost/Program.cs`, `src/Hexalith.Memories.Mcp/McpCompositionRoot.cs`, and `src/Hexalith.Memories.Server/Search/SemanticSearchService.cs` — all unanchored to specific tasks until D5 forced explicit anchoring in completion notes.

**Why it happened:** Integration-fast had to actually pass for AC #4. Pre-existing reliability issues (MCP DAPR app-id drift, semantic-ranking non-determinism, cancellation conflation in stream readers) only surfaced *because we finally had a CI lane that ran them*. Fixing them was the right call — but it leaked into a story whose file-scope guardrail forbade it.

**Why this matters:** No tooling enforced "this story should not touch `src/**/*.cs`." Future infrastructure stories will repeat this pattern unless we do something concrete.

### Pattern 2 — Pre-existing baseline failures hid behind "review → done" transitions

**What happened:** When 11.1 first ran the Docker-free lane, three Server.Tests were failing — not new failures, but pre-existing ones inherited from the Story 8.5 Rev 0.2 era:

- `Validate_Event_WithNullBytes_Throws` (Server.Tests)
- `RunAsync_IndexAlreadyExistsWithMatchingSchema_ShouldReturnTrue` (Server.Tests)
- `EventStoreIntegrationDoc_HasRequiredSectionsAndKeyContent` (Server.Tests)
- Plus `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag`

11.1 fixed three of them; the fourth is now tracked as **S11-FA** baseline filter in `test-release.ps1`.

**Why it matters:** Stories 8.5, 9.1, 9.2, 9.3, 10.1, 10.2 all transitioned to `done` while these tests were red. Without CI, "all tests pass" was tribal knowledge maintained by `tools/test.*` filters. **The absence of CI created an authoritative-greenness vacuum** that let baseline failures accumulate. Epic 11's first job was effectively repaying that debt.

### Pattern 3 — Silent-failure idioms appeared in multiple places

The review surfaced four distinct silent-failure patterns in a single epic:

| Pattern | Location | Caught by |
|---|---|---|
| Process-substitution swallows exit code | `tools/test.sh` `read_inventory` | P2 |
| `if-no-files-found: ignore` masks pack failure | `release.yml` upload step | P15 |
| `--skip-duplicate` masks partial NuGet publish | `tools/publish-nuget.ps1` | D4 (accepted, S11-FD alerting deferred) |
| Per-project zero-test count silently passes verifier | `tools/verify-integration-fast-coverage.py` | D8 |

All four are the same shape: a layer designed to be "tolerant" hides a real failure. Worth treating as a **category** rather than four unrelated bugs.

### Pattern 4 — Convention drift between sibling files

Without a structural check, sibling files diverge:

- `release.yml` pinned actions at `@v4` while `ci.yml` shipped at `@v6`/`@v5` (P3)
- `tools/test-release.ps1` reintroduced a hand-maintained project list that already lived in `tools/test-projects.unit-contract.txt` (P4) — within the same epic that *centralized* the list
- `validate-release-packages.ps1` used PowerShell's case-insensitive `-ne` for PackageId comparison (P11) — would have permitted a lowercase-vs-canonical drift to lock the wrong case on nuget.org

The drift-detection guard (`CiTestInventoryTests`) caught one instance after the fact. There is no equivalent guard for action versions or for case-sensitivity of identifier comparisons.

### Pattern 5 — Status checkboxes can lie about reality

W10: AC #6's `[x]` task checkboxes were correct from a documentation perspective (the docs were written), but misleading from an outcome perspective (branch protection was not yet applied). The course correction added an explicit `External Action Pending` header — a pattern we now have, but it was a post-`done` patch, not a pre-`done` discipline.

### Pattern 6 — Untracked file caught only at review (P1)

`package-lock.json` was in the working tree but untracked. The release workflow's `npm ci` would have failed on first run. Caught by the human review pass, not by any pre-commit / pre-push check.

---

## Key Insights

1. **CI is the missing keystone for trust in tribal "done" states.** Six prior stories shipped with red baseline tests because the green-or-not signal lived in developer machines, not in repository state. Epic 11 doesn't just *add* CI — it *retrofits* a truth signal that should have been load-bearing earlier. Expect more S11-FA-style baseline-cleanup follow-ups as the new lane runs against history.

2. **Bundled stories with shared infrastructure deserve bundled review.** The 3-layer adversarial pass on the unified 11.1+11.2 diff found cross-story drift that single-story reviews would have missed. This bundling pattern is worth a permanent slot in the team's review playbook for coupled work.

3. **Tolerance idioms are a category to govern, not isolated bugs.** "Don't fail when no files match," "don't fail when no tests run," "skip duplicates silently" — these read as defensible defaults but compound into a green-but-broken pipeline. A simple "list of forbidden default tolerances" in a CONTRIBUTING / code-review checklist would have caught all four patterns at once.

4. **The roadmap is exhausted.** Epic 11 is the last planned epic. Everything after this is **post-MVP**: a real first release, branch protection turn-on, contributor onboarding observation, runtime hardening, possibly Phase 2 work that the deferred items keep referencing (per-tenant LLM config, tokenizer-accurate budgets, projection registries, etc.). The team needs an explicit decision about *what comes next*, not an automatic "create Epic 12" reflex.

5. **External-action items deserve first-class tracking.** AC #6 (branch protection) and the future `NUGET_API_KEY` secret turn-on are both maintainer-only and both invisible from inside the repo. The W10 `External Action Pending` header pattern works — extend it to the NuGet-publishing path.

---

## Action Items

### Process Improvements

| # | Action | Owner | Deadline | Success Criteria |
|---|---|---|---|---|
| A1 | **Apply `main` branch protection in GitHub repository settings** after the first CI workflow run on `main` exposes the `build`, `test-unit-contract`, and `integration-fast` check names. Follow `docs/dev/branch-protection.md` exactly. | Jerome (maintainer) | Before first conventional-commit merge to `main` | Branch protection visibly enforces three required checks + 1 approval; direct push to `main` blocked |
| A2 | **Add `NUGET_API_KEY` repository secret** in GitHub settings before the first release tag lands. | Jerome (maintainer) | Before first non-`chore:`/`docs:` commit hits `main` | `release.yml` `npm ci` + `npx semantic-release` succeed end-to-end on a real release |
| A3 | **Add a `Forbidden Default Tolerances` checklist** to `CONTRIBUTING.md` Code Review section: explicit rules against `if-no-files-found: ignore`, `--skip-duplicate` without idempotency proof, process-substitution exit-code swallowing, per-row zero-count silent-pass. Reference Pattern 3 above. | Amelia / Charlie | Next time `CONTRIBUTING.md` is touched | Reviewer can point at checklist when one of the four patterns reappears |
| A4 | **Promote story-file-scope guardrail to a pre-commit / CI check.** Each story's `File Scope` section is scanned for `src/**/*.cs` patterns; if the diff touches `src/**/*.cs` and the story scope forbids it, fail loudly (or require an explicit `Scope-Override:` line in the commit). Avoids future D5 leaks. | Amelia | Captured as deferred-work follow-up; implement when a second D5-shape leak appears | Either zero D5-shape findings in next adversarial review, or rule fires at PR time |
| A5 | **Run a "baseline-failures sweep" against the new CI lane.** Now that `test-unit-contract` is real, replay it across recent stories and document any other inherited red tests that were tolerated by the old script-only flow. S11-FA is one; there may be more hiding behind tier filters. | Charlie | Within first week of CI lane being live | Either zero new tracked baselines, or every new baseline has a `S11-FA`-style entry with re-open trigger |

### Technical Debt

| # | Item | Priority | Notes |
|---|---|---|---|
| T1 | **S11-FA — `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag`** baseline filter in `test-release.ps1`. | Medium | Inherited from Story 8.5 Rev 0.2 era. Investigate root cause; either fix or formally accept and document the metric-tag contract divergence. |
| T2 | **S11-FB — Compile-time symbol verification for `tools/integration-fast-required-surfaces.txt`** (review patch P9 deferred). | Low | Current verifier's runtime "missing required surface" failure is clear enough; promote to compile-time only if a surface drift slips past the verifier. |
| T3 | **S11-FC — `release.yml` stale-tag preflight** (review patch P16 deferred). | Low | Natural `git push tag` failure is acceptable for first-release; revisit if a stale-tag collision actually bites. |
| T4 | **S11-FD — Partial-publish alerting** for the 4-of-7-then-network-failure scenario in `tools/publish-nuget.ps1` (D4 accepted-current-model, alerting deferred). | Medium | Without alerting, a half-published release goes silently green. Wire to a Slack/issue-creation step when first release runs. |

### Documentation

| # | Item | Owner |
|---|---|---|
| D1 | Update `MEMORY.md` with **`feedback_release_readiness.md`** memory: capture the "external maintainer action" pattern (branch protection + NUGET_API_KEY) and the "tolerance idioms are a category" insight so future infrastructure stories load this context. | Claude (auto-memory) |
| D2 | Optional: add a single **`docs/dev/release-runbook.md`** capturing the end-to-end first-release sequence (branch protection → conventional commit → release.yml fires → packages validate → publish → tag → GitHub Release). Currently the knowledge is split across `CONTRIBUTING.md` + `branch-protection.md` + the two story files. | Deferred — write when first release happens |

### Team Agreements

- **For coupled stories sharing infrastructure files:** review them as a single bundled diff with the 3-layer adversarial pass, not as two separate reviews.
- **`External Action Pending` header is the canonical pattern** for any AC whose enforcement happens outside the repository.
- **Story `File Scope` is a contract, not a hint.** Anchored deviations belong in completion notes; unanchored deviations are a review finding.

---

## Post-MVP Transition Discussion (replaces "Next Epic Preparation")

> Amelia (Developer): "Normally we'd preview Epic 12 here. There isn't one. Let's talk about what *should* come next."

There is no Epic 12 in `_bmad-output/initiative-memories/archive-v6/epics.md`. Epic 11 was scoped as the final infrastructure epic enabling the open-source contributor journey. The team now has a decision to make.

### State of the world (2026-04-26)

- 11 epics planned, 11 epics in-flight or done; **all stories across Epics 1-11 are `done`**
- Epics 1-6, 8, 9, 10, 11 still show as `in-progress` in `sprint-status.yaml` — they need a final manual `→ done` transition (the workflow notes this is manual)
- Epic 7 is `done`
- 4 retrospective entries (Epic 1-6, 8, 9, 10) are still `optional` (only Epic 11 will become `done` after this retro)
- 7 NuGet packages built, validated, **never published** — first real release has not happened
- Branch protection not yet applied — `main` is currently writable by direct push
- A long deferred-work backlog (~40+ items) carrying every "Phase 2" or "Re-open trigger" promise from prior epics

### Forward options worth considering (for Jerome to direct, not for me to decide)

1. **Cut the first release** — fold A1 + A2 above, push a single `feat:` or `fix:` commit, watch `release.yml` fire end-to-end, validate NuGet publish, observe what breaks. This is the only way to truly close Epic 11.
2. **Sweep the deferred-work backlog** for items that became urgent now that infrastructure is real (e.g., S11-FD alerting before first publish, S11-FA baseline cleanup, A5 baseline sweep).
3. **Plan an Epic 12 if there's a real product driver.** The PRD/architecture would need a new chapter — likely "Phase 2" — covering items the deferred-work list keeps pointing at: per-tenant LLM config, tokenizer-accurate budgets, projection registry, MCP trace-hop assertion, etc.
4. **Declare MVP-done and pivot to operations** — branch protection, first release, contributor experience observation, runbook hardening — without scoping a new feature epic.

The retrospective recommends **(1) → (2) → choose (3)/(4)** in that order: prove the release path works, repay the most urgent deferred-work, then make the strategic call.

---

## Readiness Assessment — Epic 11 (and by extension, the project)

| Dimension | Status | Notes |
|---|---|---|
| Stories complete | ✅ | 11.1 + 11.2 both `done`, both reviewed |
| Tests passing | ✅ | Docker-free 2,467/2,467; integration-fast 159/49/0 |
| Documentation | ✅ | `CONTRIBUTING.md`, `docs/dev/branch-protection.md`, story files all current |
| Branch protection applied | ⚠️ | **Pending maintainer action** (A1) |
| First release executed | ⚠️ | **Not yet** — CI shipped, release.yml shipped, but no real release has run |
| `NUGET_API_KEY` secret configured | ⚠️ | **Pending maintainer action** (A2) |
| Baseline failure cleanup | ⚠️ | 1 tracked (S11-FA); A5 sweep recommended |
| Tolerance-idiom hygiene | ⚠️ | 4 patterns surfaced in this epic; A3 checklist proposed |
| Story-file-scope discipline | ⚠️ | D5 leaked unanchored runtime changes; A4 enforcement proposed |

Epic 11 is **complete from a story perspective and verifiable from a quality perspective**, but the project is **not yet release-proven**. The infrastructure is built; it has not been exercised against a real release event.

---

## Significant Discoveries

1. **The roadmap is exhausted.** Epic 11 is the last planned epic. The team must explicitly decide what (if anything) comes next.
2. **Pre-existing baseline failures accumulated under script-only test execution.** Now that CI is real, expect more S11-FA-style discoveries on the next sweep.
3. **D5 — runtime `.cs` leak from a CI story** revealed the file-scope guardrail is not enforced anywhere.
4. **Tolerance idioms are a recurring failure category**, not four isolated bugs.

**Epic update required for next-epic planning?** N/A — there is no next epic defined. Significant discoveries inform the **post-MVP transition decision** above instead.

---

## Commitments Made Today

- Action items: **5** (A1-A5)
- Technical debt items: **4** (T1-T4 / S11-FA-D)
- Documentation items: **2** (D1-D2)
- Team agreements: **3**
- External-action prerequisites for first release: **2** (A1 branch protection, A2 NUGET_API_KEY)

---

## Closing Notes

> Amelia (Developer): "Epic 11 delivered the infrastructure thesis: every PR builds, every test runs, every release is reproducible. The hard part now is the first time it has to do all of that for real."

> Alice (Product Owner): "And we did it in one bundled day, through a 3-layer adversarial review, while also retrofitting baseline failures the rest of the project had been quietly tolerating. That's not nothing."

> Charlie (Senior Dev): "Forward action: branch protection on. First release. Then we decide what 'next' actually means."

> Jerome (Project Lead): _retrospective acknowledged 2026-04-26._

---

_Retrospective document generated 2026-04-26. Stored at `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-11-retro-2026-04-26.md`. Sprint-status `epic-11-retrospective` transitioned `optional → done` on the same date._

## epic-11-retro-2026-04-30

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-11-retro-2026-04-30.md`

# Epic 11 Retrospective Refresh: CI/CD & Automated Quality Pipeline

Project: Hexalith.Memories
Facilitator: Amelia (Developer)
Project Lead: Jerome
Retrospective refresh date: 2026-04-30
Status: Complete
Source evidence: `sprint-status.yaml`, stories 11.1 and 11.2, Epic 10 retrospective, Epic 11 retrospective from 2026-04-26, `epics.md`, `prd.md`, `architecture.md`, `sprint-change-proposal-2026-04-26.md`, `deferred-work.md`

## Epic Review

Epic 11 delivered the cross-cutting CI/CD and automated quality pipeline:

- 11.1 GitHub Actions Build & Test Pipeline
- 11.2 Semantic Release & NuGet Publishing

Both stories are marked `done` in sprint status. The epic is also marked `done`. The original Epic 11 retrospective was created on 2026-04-26; this refresh preserves that record and updates the forward-looking section for the current roadmap, where Epic 12 now exists as the operations and first-release follow-through epic.

## Facilitation Snapshot

Amelia (Developer): "Jerome selected Epic 11 directly. Sprint status confirms the epic, both stories, and the retrospective are already done, so this session is a retrospective refresh rather than first closure."

Alice (Product Owner): "The product result is clear: contributors now have PR checks, maintainers have release automation, and the first-release path is explicitly modeled instead of implied."

Winston (System Architect): "The key architecture point is that D17 became executable: GitHub Actions, semantic-release, package validation, and branch-protection guidance now exist as repository contracts."

Murat (Test Architect): "The quality win is not just more tests. It is a visible test inventory, zero-test guards, integration-fast evidence mapping, and a baseline-failure model that cannot hide as easily."

Paige (Technical Writer): "The documentation moved from scattered project knowledge to contributor-facing operating instructions: `CONTRIBUTING.md`, branch-protection guidance, and release workflow expectations."

## Delivery Summary

- Stories completed: 2 of 2
- Epic status: `done`
- Retrospective status before refresh: `done`
- Original retrospective: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-11-retro-2026-04-26.md`
- Refreshed retrospective: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-11-retro-2026-04-30.md`
- Review model: bundled 11.1 + 11.2 adversarial review with Blind Hunter, Edge Case Hunter, and Acceptance Auditor layers
- Review outcome: 8 decision-needed findings resolved; 16 of 18 patch findings applied; P9 and P16 deferred as S11-FB and S11-FC
- Active Epic 11 follow-through: A1-A5 plus S11-FA, S11-FB, S11-FC, S11-FD are now represented by Epic 12 stories or deferred-work entries

## What Went Well

1. The CI surface became explicit and stable.

   The repository now has stable check names for `build`, `test-unit-contract`, and `integration-fast`. That gives branch protection concrete handles instead of vague "CI should pass" language.

2. Test selection moved to shared inventories.

   `tools/test-projects.unit-contract.txt`, `tools/test-projects.integration-fast.txt`, and related scripts reduced hand-maintained drift between PowerShell, Bash, and workflow YAML. `CiTestInventoryTests` gives that contract an executable guard.

3. The integration lane became meaningful.

   Story 11.1 did not accept a broad command as proof. It mapped ingestion, search axes, tenant isolation, telemetry, and MCP coverage to concrete integration tests and added a verifier for required surfaces.

4. Package publication became deliberate.

   Story 11.2 reconciled the stale PRD package list with actual project reality. The approved package set is seven packages: `Contracts`, `Client.Rest`, `Redis`, `Cli`, `Mcp`, `EventStore`, and `Telemetry`.

5. Release packaging was hardened during review.

   The build-once, pack-many design in `tools/pack-release.ps1` removed a real diamond-dependency metadata risk. Package validation now checks package identity case-sensitively and parses NuGet bracket ranges strictly.

6. The bundled review caught cross-story drift.

   Reviewing 11.1 and 11.2 together surfaced issues that lived between story boundaries: action-version divergence, release-test inventory drift, release workflow permissions, artifact upload tolerance, and shared script behavior.

7. External maintainer work became visible.

   The `External Action Pending` header on Story 11.1 makes branch protection status honest. The same pattern now informs Epic 12 Story 12.1 for branch protection and `NUGET_API_KEY`.

## Challenges

1. Story file-scope discipline was enforced by review, not tooling.

   Story 11.2 warned against runtime `.cs` changes unless package boundaries required them. The bundled work still included runtime stabilization changes, and D5 had to force explicit anchoring after the fact. The work was useful, but the guardrail was manual.

2. Pre-existing test failures had accumulated under script-only execution.

   Epic 11 found inherited red tests while creating the first reliable automated signal. Three were fixed; `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag` remains tracked as S11-FA.

3. Tolerant defaults repeatedly hid failure.

   The review found several variants of the same shape: process-substitution exit-code swallowing, artifact upload ignoring missing files, partial-publish self-healing without a strong alert, and per-row zero-count verifier behavior. These are governance issues, not isolated syntax mistakes.

4. Sibling files drifted quickly.

   `release.yml` and `ci.yml` had different action major versions. `test-release.ps1` drifted from the shared test inventory. Package validation used a case-insensitive comparison where case matters permanently once packages are published.

5. "Done" and "externally enforced" are different states.

   Story 11.1 can document branch protection completely, but only a repository maintainer can apply it in GitHub settings. Story status needed a way to show that distinction without pretending code could enforce it.

6. The first release still has not proven the pipeline end to end.

   Epic 11 built the mechanism. Epic 12 is where the mechanism must be exercised against a real release event with branch protection and NuGet credentials in place.

## Key Insights

1. CI is a repository truth signal, not just convenience automation.

   The project had strong local practices, but baseline failures still accumulated when the authoritative green signal lived outside repository state. Epic 11 converts that into a visible, reviewable contract.

2. Infrastructure stories need adversarial review across shared files.

   When two stories share workflows, scripts, and contributor docs, reviewing them separately misses the behavior between them. The bundled review approach should remain the default for coupled infrastructure changes.

3. Tolerance needs a written policy.

   "Ignore missing artifacts," "skip duplicates," "default to everything," and "accept zero executed tests" can all be useful in narrow contexts. Without explicit proof and alerting, they create green-but-broken pipelines.

4. External-action dependencies need first-class status.

   Branch protection and `NUGET_API_KEY` are not repository edits, but they are still release blockers. The `External Action Pending` pattern should be reused for any acceptance criterion whose final enforcement lives outside the repo.

5. Epic 12 is not feature expansion.

   The current next epic exists to prove the release path, operationalize Epic 11 lessons, and clean up the strongest process risks before Phase 2 or a maintenance pivot is decided.

## Previous Retrospective Follow-Through

Epic 10 asked the team to carry MCP package, auth, trace, and release-readiness concerns into the release-hardening path. Epic 11 followed through partially:

- MCP package readiness: Applied. `Hexalith.Memories.Mcp` is included in the approved package inventory and package validation path.
- MCP tests in baseline visibility: Applied. `Mcp.Tests` is included in Docker-free test inventory, and MCP integration surfaces are represented in `integration-fast`.
- Release-readiness documentation: Applied in contributor and branch-protection documentation, with deeper first-release runbook work moved to Epic 12.
- MCP trace-hop proof: Not closed. It remains a named deferred item, outside Epic 11's CI/CD scope.
- Server-wide auth distinction: Preserved as a release-hardening concern, not solved by Epic 11.

Amelia (Developer): "Epic 11 did not erase Epic 10's remaining risks, but it gave the project a better quality and release mechanism to track them."

Winston (System Architect): "That is the right boundary. Release infrastructure can expose risk; it should not silently absorb unrelated architectural work."

Murat (Test Architect): "The important follow-through is that MCP coverage now sits in the normal lanes. It is no longer an optional side note."

## Next Epic Preview

Epic 12 now exists in `epics.md` and `sprint-status.yaml`.

Epic 12: First Release & Operations Foundation

Purpose:

- Cut the first real release to nuget.org.
- Apply branch protection on `main`.
- Configure `NUGET_API_KEY`.
- Operationalize Epic 11 retrospective action items.
- Prove the release path before additional feature investment.

Planned stories:

- 12.1 First Release Path Validation
- 12.2 Forbidden Default Tolerances Checklist
- 12.3 Story-File-Scope Enforcement
- 12.4 Baseline Failures Sweep
- 12.5 Partial-Publish Alerting
- 12.6 EmbeddingInputContentKind Baseline Resolution

Dependencies on Epic 11:

- `build`, `test-unit-contract`, and `integration-fast` check names must exist before branch protection can select them.
- `release.yml`, `.releaserc.json`, `package.json`, and `package-lock.json` must be present and correct before first release.
- `tools/pack-release.ps1`, `tools/publish-nuget.ps1`, and `tools/validate-release-packages.ps1` are the release pipeline's operational core.
- The approved seven-package inventory is the release contract for Story 12.1.
- The Epic 11 retrospective patterns directly drive Stories 12.2 through 12.6.

Preparation gaps:

- A repository maintainer must apply branch protection in GitHub settings.
- A repository maintainer must add the scoped `NUGET_API_KEY` secret.
- The first release runbook should be captured from the actual release path, not invented ahead of evidence.
- S11-FA should be resolved or explicitly accepted before release confidence can be called clean.
- Partial-publish alerting should be added once the first release behavior is understood.

Alice (Product Owner): "Epic 12 is the right next step because it turns Epic 11 from installed infrastructure into proven operating capability."

Winston (System Architect): "And it keeps Phase 2 out of scope until the release path tells us what is real."

## Significant Discovery Check

No discovery from the refreshed Epic 11 review invalidates Epic 12. Instead, Epic 12 already exists because of Epic 11's discoveries.

Significant discoveries that Epic 12 must preserve:

1. Branch protection is not complete until GitHub settings enforce the documented checks.
2. NuGet publishing is not proven until the first semantic-release run publishes the seven approved packages.
3. S11-FA is still the known tracked baseline failure.
4. Silent tolerance patterns require explicit review guidance and, where appropriate, executable checks.
5. Story file-scope discipline requires automation or an explicit override convention.
6. Partial-publish recovery needs an operator-visible signal.

Amelia (Developer): "Epic update required for Epic 12: no."

John (Product Manager): "Epic 12 already absorbed the Epic 11 retro findings. The risk now is execution drift, not planning mismatch."

## Action Items

### Process Improvements

| # | Action | Owner | Success Criteria |
|---|---|---|---|
| A1 | Apply `main` branch protection in GitHub repository settings after the required check names exist. | Jerome | `build`, `test-unit-contract`, and `integration-fast` are required checks; at least one approval is required; direct push to `main` is blocked. |
| A2 | Add the scoped `NUGET_API_KEY` repository secret before first release execution. | Jerome | `release.yml` can run semantic-release with credentials available only to the release step. |
| A3 | Add the Forbidden Default Tolerances checklist to `CONTRIBUTING.md`. | Amelia | Reviewers have written guidance for tolerance patterns that hide real failure. |
| A4 | Implement story file-scope enforcement or an explicit `Scope-Override:` convention. | Amelia | A future CI/release story touching runtime `.cs` files is flagged before review unless explicitly justified. |
| A5 | Run the baseline-failures sweep against the new lanes. | Murat | Every accepted red baseline has an explicit deferred-work entry and a corresponding script filter if it remains filtered. |

### Technical Debt

| # | Item | Owner | Success Criteria |
|---|---|---|---|
| T1 | Resolve S11-FA `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag`. | Murat | The release lane baseline filter returns to zero or the behavior is formally accepted with rationale. |
| T2 | Keep S11-FB compile-time symbol verification deferred until its trigger fires. | Murat | Runtime verifier remains the active guard; no speculative expansion is added. |
| T3 | Keep S11-FC stale-tag preflight deferred until its trigger fires. | Amelia | Natural tag failure remains acceptable unless a stale-tag collision occurs. |
| T4 | Add partial-publish alerting through Epic 12.5. | Amelia | A half-published release produces a maintainer-visible signal rather than relying on quiet rerun behavior. |

### Documentation

| # | Item | Owner | Success Criteria |
|---|---|---|---|
| D1 | Keep Epic 11 retrospective findings linked from Epic 12 story context. | Paige | Stories 12.1 through 12.6 cite the Epic 11 finding they operationalize. |
| D2 | Create `docs/dev/release-runbook.md` after first real release execution. | Paige | The second release can follow documented steps based on observed behavior. |

## Readiness Assessment

Testing and Quality: Strong enough to close Epic 11. The quality system now has stable check names, explicit inventories, zero-test guards, contract coverage, integration surface verification, and release validation scripts. Residual risk is concentrated in tracked follow-ups, especially S11-FA and S11-FD.

Deployment and Release State: Infrastructure is present but not release-proven. A real semantic-release run to nuget.org is still the key operational proof and belongs to Epic 12.

Stakeholder Acceptance: Sprint status marks Epic 11, both stories, and the retrospective as `done`. No conflicting acceptance signal was found.

Technical Health: Improved. Epic 11 reduced quality-system ambiguity and made release-package boundaries explicit. Remaining health concerns are process enforcement and operational alerting rather than core implementation uncertainty.

Unresolved Blockers: None blocking Epic 11 retrospective closure. Branch protection, `NUGET_API_KEY`, first release validation, S11-FA, file-scope enforcement, tolerance checklist, and partial-publish alerting remain blockers or prerequisites for Epic 12 success.

## Team Agreements

- Coupled infrastructure stories should be reviewed as a bundled diff when they share workflows, scripts, or contributor documentation.
- `External Action Pending` is the standard marker for acceptance criteria whose final enforcement happens outside repository files.
- Story file scope is a contract. Deviations need explicit completion-note anchoring or a `Scope-Override:` style explanation.
- Tolerant defaults must either be justified by idempotency proof, paired with an alert, or rejected during review.
- Release-readiness work should prove behavior from the actual pipeline rather than relying on documentation alone.

## Closure

Amelia (Developer): "Epic 11 remains complete. This refresh updates the retrospective with the current Epic 12 path and keeps the original 2026-04-26 record intact."

Alice (Product Owner): "The story now reads cleanly: Epic 11 built the pipeline; Epic 12 proves it in the real release path."

Winston (System Architect): "The roadmap is disciplined. No speculative Phase 2 work until operations and release evidence are in hand."

Murat (Test Architect): "The next quality objective is not more labels. It is zero unaccounted baselines and no silent green paths."

Paige (Technical Writer): "I will keep the release-runbook obligation tied to the observed first release, so the docs describe what actually happened."

Jerome (Project Lead): "Epic 11 retrospective refresh requested and recorded."

