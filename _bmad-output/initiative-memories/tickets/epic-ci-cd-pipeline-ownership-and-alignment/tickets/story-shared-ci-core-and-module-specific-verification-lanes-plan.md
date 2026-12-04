---
type: "chore"
ticket: 1
title: "Shared CI Core and Module-Specific Verification Lanes"
status: "done"
baseline_revision: "00919bdd6fe97284da5f4f1657da4a5b336867cc"
v6_key: "30-1-shared-ci-core-and-module-specific-verification-lanes"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/30-1-ci-adoption-notes.md", "_bmad-output/initiative-memories/archive-v6/build-records/30-1-shared-ci-core-and-module-specific-verification-lanes.md"]
---

# Shared CI Core and Module-Specific Verification Lanes

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** CI duplicates standard build mechanics locally, while the Epic 30 registry contradicts its approved execution sequence.

**Approach:** Adopt the pinned shared Release build and compatible Contracts test shard, preserve specialized verification locally, and reconcile six-story ordering with historical aliases.

## Boundaries & Constraints

**Approved 2026-10-31:** The user selected shared CI first; preserve ten packages/five images; later guarded release uses pinned prepare-domain-release with caller-owned Trusted Publishing. Numbering reconciliation and future guarded scope are planning changes here, not completed release work.

**Always:** Keep exact build, test-unit-contract and integration-fast required-check names. Build passes only when shared-ci and source-debug both succeed. Retain seven-project Coverlet coverage at 76.5%, package topology, tenant-negative/scope gates, web E2E, fast integration, deployment, SQL, nightly benchmarks, explicit PR-title commitlint and existing failure artifacts. Use full Builds SHA 81c88b34d09d34260b92d7f0928dbbc1c7446baa. Declare Microsoft.Testing.Platform and explicit project selections. Keep Contracts coverage locally until equivalence is proved; its small test overlap is intentional.

**Never:** Introduce publication, container cutover, new collectors, source dependency changes, governed provenance machinery or remote operations. No existing validation may become advisory.

## I/O & Edge-Case Matrix

| Scenario | Expected behavior |
| --- | --- |
| PR/main push | Shared Release build and Contracts shard; existing local gates |
| Shared or source verification fails, skips or cancels | Stable build check fails |
| All build dependencies succeed | Stable build check succeeds |
| Wrong SHA/platform/project list or bypassed required gate | Regression fixtures reject configuration |
| Source catalog absent/empty/failed/skipped | Source lane fails; XML retained |

</frozen-after-approval>

## Code Map

- `.github/workflows/ci.yml`: current combined build plus specialized lanes; shared workflow has no integration-exclusion input.
- `references/Hexalith.Builds/.github/workflows/domain-ci.yml`: pinned standard Release restore/build, Contracts MTP reporting; coverage/consumer conventions do not match Memories yet.

## Tasks & Acceptance

The [canonical lane-by-lane migration and rollback table](../../../archive-v6/build-records/30-1-ci-adoption-notes.md#lane-migration-and-rollback) is incorporated here as this story’s implementation evidence.

- [x] `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md`, `_bmad-output/initiative-memories/archive-v6/epics.md`, `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, `_bmad-output/initiative-memories/archive-v6/epic-context/epic-30-context.md` — reconcile order, aliases and approved inventory/authentication decisions without claiming later prerequisites.
- [x] `.github/workflows/ci.yml` — add shared-ci and source-debug, retain stable aggregate build check and local lanes.
- [x] `tests/tooling/ci_alignment/`, `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`, `tests/tooling/story_review_readiness/readiness_entrypoints_test.py` — verify matrix, exact pin, audit ownership and retained mandatory checks; wire fixtures into CI.
- [x] `CONTRIBUTING.md`, `docs/dev/branch-protection.md`, `docs/dev/release-runbook.md`, `tests/README.md` — record lane migration, retained coverage/consumer exceptions, check/artifact identities and rollback. Preserve historical settings evidence.
- [x] Verify focused tooling, lint and project checks.

**Acceptance Criteria:**
- Given a PR or main push, when standard CI runs, then approved immutable shared code owns Release build and the explicit compatible test shard.
- Given module-specific evidence, when adoption occurs, then every current gate remains blocking with equivalent commands and downloadable artifacts.
- Given branch protection using build, when either build dependency is unsuccessful, then the required status fails without remote settings changes.
- Given approved ordering, when plans are read, then 30.1 means shared CI; aliases and later prerequisites remain.

## Historical Context Classification

| Source | Classification | Permitted use |
| --- | --- | --- |
| Former Story 30.2 | historical-reference-only | CI outcome, corrected to new 30.1 |
| Former Story 30.1 | historical-reference-only | Guarded-release intent moved to 30.3 |
| Story 27.3 | anti-template | Preserve deployment boundary only |

## Slice Proof

One maintainer outcome: consistent shared build without losing Memories verification. Later release and recovery implementation retain separate owners.

## File Scope

Allowed files for this story:

- `.github/workflows/ci.yml`
- `tests/tooling/ci_alignment/**`
- `tests/tooling/story_review_readiness/readiness_entrypoints_test.py`
- `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`
- `CONTRIBUTING.md`
- `docs/dev/branch-protection.md`
- `docs/dev/release-runbook.md`
- `tests/README.md`
- `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md`
- `_bmad-output/initiative-memories/archive-v6/epics.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-30-context.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/30-1-ci-adoption-notes.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/30-1-shared-ci-core-and-module-specific-verification-lanes.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`

## Cross-Tenant Negative Evidence

CI/configuration only; existing tenant-negative evidence gates remain mandatory.

## Checkpoint Evidence

Evidence verifies implementation locally; live workflow execution remains a separate adoption check.

| Gate | Owner | Evidence | Review state | Completion |
| --- | --- | --- | --- | --- |
| Immutable pin | Maintainer | ci_alignment identity cases | reviewed 2026-10-31 | complete 2026-10-31 |
| MTP selection | Maintainer | Contracts TRX: 596 passed | reviewed 2026-10-31 | complete 2026-10-31 |
| Local gates retained | Maintainer | ci_alignment gate mutations | reviewed 2026-10-31 | complete 2026-10-31 |
| Coverage retained | Maintainer | coverage_gate: 36 passed | reviewed 2026-10-31 | complete 2026-10-31 |
| Source lane retained | Maintainer | Actual source catalog: three passed; negative XML scenarios | reviewed 2026-10-31 | complete 2026-10-31 |
| Aggregate result | Maintainer | ci_alignment: 49 combinations | reviewed 2026-10-31 | complete 2026-10-31 |
| Commitlint retained | Maintainer | commitlint: 13 passed | reviewed 2026-10-31 | complete 2026-10-31 |
| Artifacts retained | Maintainer | ci_alignment upload assertions | reviewed 2026-10-31 | complete 2026-10-31 |
| Check names/rollback | Maintainer | Lane map; CLI inventory: 136 passed | reviewed 2026-10-31 | complete 2026-10-31 |

## Implementation Notes

Approved decisions applied; canonical filename supports scope tooling. Evidence: context notes. Repository story/sprint statuses are synchronized; automatic staging/committing is omitted under the user’s AGENTS.md baseline.

## Spec Change Log

## Review Triage Log

All three review layers completed. Edge-case and verification-gap reviewers returned no findings. Blind-review findings were individually verified before grouping:

| Finding | Verdict | Evidence and disposition |
| --- | --- | --- |
| B1 source report execution proof | medium | The new positive fixture and retained checker accept total=3 with no passed count; a contradictory passed=0 report can also pass. Patch the report check and scenario fixtures with explicit successful-count consistency. |
| B2 no-op critical commands | medium | assert_adoption checks names/conditions for tenant-negative and SQL gates but accepts run=true. Patch command assertions and replacement mutations. |
| B3 omitted mandatory fixture steps | medium | Lifecycle fixture steps are outside the new critical inventory and can become advisory undetected. Patch the retained mandatory fixture inventory and conditions. |
| B4 uploader substitution | medium | Existing artifact assertions accept a checkout action carrying upload-shaped inputs. Patch exact approved uploader identities and substitution mutations. |
| B5 trigger exclusions | medium | Adding paths-ignore=['**'] leaves the new trigger assertions green. Patch PR/push filter rejection and mutation scenarios. |
| B6 source lane execution evidence | medium | Only synthetic source-report cases were run initially. Execute actual Debug/source restore/build/catalog checks and record the result distinctly. |
| B7 Coverlet evidence overstatement | medium | Epic row cites generated reports/verdict although this run proved retained configuration and 36 validator fixtures. Correct its evidence to configuration preservation; do not claim fresh measured coverage. |
| B8 artifact download evidence | low | No new fixture downloads an artifact; it validates upload identity/configuration and local XML preservation. Directly correct the evidence label. |
| B9 future guarded checkpoints | medium | Future draft has four combined rows while its reconciled epic defines ten. Align the draft rows without granting implementation/qualification credit. |
| B10 lane table incorporation | low | The required table is loaded through frontmatter context but lacks explicit body incorporation. Add a direct canonical-table link to satisfy repository evidence policy without duplicating the table. |

## Verification

Release and Debug/source builds passed with zero warnings/errors; 990 focused cases passed (255 Python, 136 CLI, 596 Contracts, three source catalog). Actionlint and repository scope/slice/readiness gates passed. Live CI pending.

## File List

- `.github/workflows/ci.yml`
- `CONTRIBUTING.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/30-1-ci-adoption-notes.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/30-1-shared-ci-core-and-module-specific-verification-lanes.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-30-context.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md`
- `_bmad-output/initiative-memories/archive-v6/epics.md`
- `docs/dev/branch-protection.md`
- `docs/dev/release-runbook.md`
- `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`
- `tests/README.md`
- `tests/tooling/ci_alignment/ci_alignment_test.py`
- `tests/tooling/story_review_readiness/readiness_entrypoints_test.py`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| --- | --- | --- | --- | --- |
| 2026-10-31 | create-story | Approved bounded CI scope; ledger initialized before review. Baseline observations were reproduced from canonical source snapshots after implementation, not claimed as earlier execution. | Phase +0, cumulative +0. Baseline Python unittest cases: 244 across the six named suites; CLI class discovery: 68 deferred-theory methods; affected action-policy theory: 15 executed cases. Exact reproducible discovery commands and snapshot build are in context notes. | matched 15/15 current cumulative paths against 00919bdd6fe97284da5f4f1657da4a5b336867cc plus untracked files, using /tmp/memories-30-1-changed-files.txt; creation/planning paths included, no exclusions. |
| 2026-10-31 | correct-course | Applied user-approved numbering, ten-package/five-image preservation and later OIDC composite choice; reconciled D17. | Phase +0 Python cases and +0 CLI methods/action-policy cases; cumulative +0 at planning boundary. Planning changes do not add tests. Same source-snapshot discovery scopes as create-story. | matched 15/15 cumulative paths from canonical baseline plus untracked files; active aliases preserve historical references. |
| 2026-10-31 | dev-story | Shared Release/Contracts caller, source-debug and stable aggregate implemented; specialized gates preserved. | Python unittest cases 244 -> 252: phase/cumulative +8 (ci_alignment 0 -> 7; readiness 104 -> 105; coverage 36, scope 71, slice 20 and commitlint 13 unchanged). CLI discovery methods 68 -> 68: phase/cumulative +0; action-policy execution cases 15 -> 19: phase/cumulative +4. Current whole CLI class: 136 passed; Contracts MTP: 596 passed. Exact commands/evidence in context notes; units are not mixed. | matched 15/15 using git diff --name-only 00919bdd6fe97284da5f4f1657da4a5b336867cc and git ls-files --others --exclude-standard; no exclusions. |
| 2026-10-31 | code-review | Three independent layers completed; verified each finding and patched commands, triggers, uploads, report integrity and evidence prose. No deferred item; all in-scope review chunks complete. | Review phase +3 Python unittest cases (ci_alignment 7 -> 10); cumulative +11: 244 -> 255. CLI methods +0/cumulative +0 (68); action-policy cases +0/cumulative +4 (15 -> 19), current whole class 136 passed. Existing Contracts scope 596 passed and newly executed existing source-catalog scope three passed; no added-test delta claimed for that scope. Evidence: final-python.log, final-cli.xml and actual source-catalog workflow command in context notes. | matched 15/15 current cumulative paths against 00919bdd6fe97284da5f4f1657da4a5b336867cc plus untracked files; no exclusions. |

### Review Resolution Evidence

All three independent layers completed; all ten blind findings were addressed with no deferred items.

| Finding | Resolution |
| --- | --- |
| B1 | Explicit counters and actual Pass records now reconcile; valid, incomplete, contradictory and failed-report scenarios pass. Actual source workflow command also passes all three real catalog tests. |
| B2 | Literal mandatory-command inventory and replacement-with-true mutations pass. |
| B3 | All retained local tooling fixture commands are in the mandatory inventory; deletion/conditional/advisory mutations pass. |
| B4 | Exact uploader identities are checked; checkout substitutions are rejected. |
| B5 | PR/main-push trigger mappings are exact; path/branch/tag/type exclusions are rejected. |
| B6 | Actual Debug/source restore and solution build passed, zero warnings/errors; exact current catalog workflow command passed three tests. |
| B7 | Epic evidence explicitly records configuration preservation and validator fixtures, without claiming a new coverage collection/verdict. |
| B8 | Epic evidence records uploader identity/retention assertions and local XML preservation, without claiming downloads. |
| B9 | Future guarded draft now carries all ten canonical checkpoint rows, still pending behind qualification. |
| B10 | This story explicitly incorporates the linked canonical lane migration/rollback table. |

## Original planning acceptance criteria

**Given** pull requests and pushes to `main`,
**When** `ci.yml` runs,
**Then** its standard restore, Release build, warnings-as-errors, and compatible per-project test work is delegated to `Hexalith/Hexalith.Builds/.github/workflows/domain-ci.yml` pinned to an approved lowercase 40-character SHA identical to `builds-execution-sha`
**And** test projects and platform selection are explicit rather than inferred. The bounded shared MTP lane selects `Hexalith.Memories.Contracts.Tests` only; the existing seven-project local Coverlet inventory remains authoritative for unioned coverage, including the documented small Contracts overlap.
**And** the existing Debug/source build becomes `source-debug`; the stable required check `build` always runs and succeeds only when both `shared-ci` and `source-debug` succeeded, rejecting failures, cancellations, and skipped predecessors.

**Given** Memories has verification that the reusable workflow does not model,
**When** the pipeline is reorganized,
**Then** story-file scope, tenant-negative evidence, tooling fixtures, release-package topology, web E2E, fast integration, and production-deployment verification remain named local jobs or companion workflows
**And** nightly slow integration and benchmark lanes remain intact.

**Given** consumer validation, Coverlet unioned coverage, source-debug verification, or package validation cannot use an existing shared input without weakening evidence,
**When** alignment is implemented,
**Then** the missing reusable capability is added to Hexalith.Builds or retained locally with a documented exception
**And** shared workflow logic is not copied into Memories.

**Given** commit and pull-request title validation,
**When** a pull-request title is opened, synchronized, reopened, or edited, or a commit reaches `main`,
**Then** commitlint runs with the pull-request title supplied explicitly and enforces the repository Conventional Commit contract.

**Given** the aligned pipeline is proposed for required-check adoption,
**When** old and new lanes are compared,
**Then** every existing required gate has equivalent or stronger executable evidence, stable check names are documented for branch protection, TRX and coverage evidence remain downloadable, and duplicate work is removed only after equivalence is proven.

**Implementation evidence:** The story file must contain a lane-by-lane migration table naming the old owner, new owner, trigger, required-check name, validation command or artifact, and rollback path.


**Checkpoint evidence:** Local implementation and preservation checks are verified in the Story 30.1 record. Live GitHub adoption and later release qualification remain separate; these rows claim neither.

| Checkpoint | Owner | Evidence command or artifact | Review state | Completion state |
| --- | --- | --- | --- | --- |
| Approved immutable CI identity | Build Maintainer | `.github/workflows/ci.yml` full-SHA caller and identity-refusal fixtures | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| Explicit per-project MTP selection | Memories Maintainer | `CiTestInventoryTests` and Contracts-only shared-caller fixtures | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| Named local gates preserved | Memories Maintainer | Story 30.1 lane migration table and caller-equivalence fixtures | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| Seven-project Coverlet union | Memories Maintainer | Preserved seven-project Coverlet configuration; `coverage_gate` 36 passing validator cases | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| Source-debug lane retained | Memories Maintainer | `source-debug` workflow and lane-preservation fixtures | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| Always-run build result | Memories Maintainer | Aggregate fixtures for success, failure, cancellation, and skipped predecessors | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| PR title and commit validation | Memories Maintainer | Edited-title trigger and explicit-title commitlint fixtures | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| Downloadable TRX and coverage | Memories Maintainer | Uploader identity/retention assertions and local XML preservation scenarios | reviewed locally 2026-10-31 | complete locally 2026-10-31 |
| Required-check parity and rollback | Memories Maintainer | Story 30.1 lane migration table and branch-protection check-name documentation | reviewed locally 2026-10-31 | complete locally 2026-10-31 |

## Prior builds

### 30-1-ci-adoption-notes.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/30-1-ci-adoption-notes.md`. This is earlier evidence, not a second plan.

# Story 30.1 Implementation Notes and Lane Map

User approval: “apply recommended” on 2026-10-31 selects bounded shared CI first, the current ten-package/five-image inventory, and the pinned OIDC-preserving composite for later guarded release. The old guarded draft is now spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md; it is not implementation scope.

## Implementation constraints

- Read repository AGENTS.md, the permitted baseline, build configuration and tests before editing. Root .gitmodules declares references/Hexalith.AI.Tools; its hexalith-llm-instructions.md is the baseline. Never load skills under references. No staging, commits, pushes, dependency changes, nested-submodule initialization, publication or remote configuration changes are authorized.
- Planning reconciliation in epics.md, sprint-status.yaml and epic-30-context.md is already handled by the parent; preserve it. The implementation agent owns the workflow, its focused test updates and procedural docs; report verification to the parent.
- Invoke domain-ci.yml at approved 81c88b34d09d34260b92d7f0928dbbc1c7446baa. Supply solution Hexalith.Memories.slnx, global.json, microsoft-testing-platform, Contracts.Tests only as unit-test-projects, empty integration-test-projects/aspire-test-project, and false run-consumer-validation/run-coverage-gate. Set finite 20-minute build timeout. Leave module-manifest and governed-ci disabled: neither is necessary to pin the caller. The shared workflow uses pinned bootstrap and hardcodes Release/warnings-as-errors. Do not invent a module-build-configuration input or enable obsolete proof-feed preparation.
- Retain all existing test-unit-contract steps, Coverlet 76.5% gate and seven required project reports, package-only validation and 14-day artifacts. Shared MTP tests lack an integration-exclusion input; do not pass the entire local project inventory. Contracts.Tests runs twice intentionally because its canonical coverage report must remain until collector/report equivalence is proved. Do not add a collector or migrate coverage merely to remove this small overlap.
- Existing build job combines Release and Debug/source. Delegate its Release portion to shared-ci; retain Debug/source in source-debug with source-selected catalog tests, >=3 executed and no failed/errors/skipped/not-run, and source-catalog-verification upload. The existing stable build check becomes a small always-run aggregate needing shared-ci and source-debug, returning failure for either failure/cancelled/skipped/unknown result. Pass result values via env, not untrusted shell interpolation. Keep all other local jobs and nightly behavior.
- Four remaining local restore invocations must retain their declared audit exceptions. The shared Release/package graph uses Directory.Build.props audit policy, unlike retained Debug source dependencies. Validate the actual shared restore/build; do not suppress audits or loosen warnings for convenience.

## Lane migration and rollback

| Old owner | New owner | Trigger | Check | Evidence | Rollback |
| --- | --- | --- | --- | --- | --- |
| local build Release | pinned Builds domain-ci | main PR/push | shared-ci / build-and-test; aggregated by build | Release -warnaserror; Contracts TRX blocking-test-results (7 days) | Restore prior local Release steps from baseline |
| local build Debug/source | local source-debug | main PR/push | source-debug; aggregated by build | Debug source catalog XML, source-catalog-verification | Restore original combined build job |
| local build required status | local aggregate | always after both dependencies | build (unchanged) | All dependency-result combinations exercised | Restore prior combined build job |
| local test-unit-contract | same | main PR/push | test-unit-contract | Seven-project Coverlet TRX/Cobertura, 76.5%; pack validation; 14-day test-unit-contract-results | No lane migration |
| local story-file-scope | same | existing PR condition | story-file-scope | Scope/isolation/slice/readiness checks | No lane migration |
| local web E2E | same | main PR/push | web-e2e-specimen | Existing browser checks/artifacts | No lane migration |
| local fast integration | same | main PR/push | integration-fast | Existing tests, coverage verifier and failure artifacts | No lane migration |
| local deployment | same | main PR/push | production-deployment-verification | Existing archive/rollout/evidence checks | No lane migration |
| local SQL contract | same | main PR/push | access-telemetry-sql-contract | Existing PostgreSQL contract fixtures | No lane migration |
| commitlint | same | PR opened/sync/reopened/edited; main push | existing commitlint | Explicit PR title, existing Conventional Commit fixtures | No lane migration |
| nightly | same | existing schedule/manual | existing slow integration/benchmark jobs | Existing TRX, quality evidence | No lane migration |

## Focused testing requirements

Use Python stdlib unittest fixtures for real caller wiring and mutations if appropriate. Add a ci_alignment suite and wire it into test-unit-contract. Validate approved SHA, solution/platform and Contracts-only list; missing or bypassed required lanes; Debug catalog evidence; retained coverage/package gates; aggregate all-success vs failure/cancelled/skipped; no publication. Reuse existing YAML/test helpers rather than build a generic policy framework.

CiTestInventoryTests currently counts five literal restores; update it to semantic ownership (four local + delegated Release restore), not a relaxed arbitrary count. Its external-action allowlist currently permits Builds @main only; authorize exactly domain-ci.yml@the reviewed SHA with positive/negative cases, preserving other policy. Do not allow every Builds SHA or silently weaken other actions. The scope extraction in tests/tooling/story_review_readiness/readiness_entrypoints_test.py splits on the literal next build job; replace it with a true next-job boundary and cover a later job's unrelated condition.

Focused commands: actionlint .github/workflows/ci.yml; Python unittest discovery -p '*_test.py' individually for ci_alignment, coverage_gate, story_review_readiness, story_scope, story_slice_scope and commitlint. Build the CLI test project, then run its assembly with -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests. Also exercise the shared Release restore/build and Contracts MTP command when environment prerequisites permit; report exact blockers and focused fallback evidence without weakening gates. Run per-project tests, never solution-level dotnet test.

## Runtime baseline captured by parent

Before implementation, aspire start --non-interactive --isolated --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj succeeded. aspire describe reported Redis/FalkorDB/OpenBao and telemetry resources healthy, security unhealthy, EventStore finished, and Memories/MCP waiting. The exact owned AppHost was then stopped successfully with aspire stop --apphost ... --non-interactive to release build outputs; the unrelated Tenants AppHost was untouched. This is a mixed existing runtime baseline, not proof of full topology health. Do not repeat startup for this CI-only change.

## Verification results (2026-10-31)

- actionlint .github/workflows/ci.yml: passed. git diff --check: passed.
- PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py': ci_alignment 7, coverage_gate 36, story_review_readiness 105, story_scope 71, story_slice_scope 20, commitlint 13; every named discovery ran and passed, 252 unittest cases total. The six commands were run independently.
- dotnet restore Hexalith.Memories.slnx -p:Configuration=Release: passed unchanged from the shared workflow. Log /tmp/memories-story30-1-shared-restore.log.
- dotnet build Hexalith.Memories.slnx --no-restore --configuration Release -warnaserror: passed, 0 warnings/errors. Log /tmp/memories-story30-1-shared-build.log.
- dotnet build tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj --configuration Release --no-restore: passed. Log /tmp/memories-story30-1-cli-build.log.
- dotnet tests/Hexalith.Memories.Cli.Tests/bin/Release/net10.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests -xml /tmp/memories-story30-1-cli-inventory.xml: 136 cases, zero failures/errors/skips/not-run.
- dotnet test tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --no-build --configuration Release --results-directory /tmp/memories-story30-1-contracts-results --report-xunit-trx --report-xunit-trx-filename Hexalith.Memories.Contracts.Tests.trx: 596 passed, zero failed/skipped.
- Scope and slice guards pass for the explicit complete fifteen-path changed-file list; no default-branch no-op is used as evidence.

Matrix mapping: real caller preservation test covers PR/push wiring; aggregate execution covers all-success and unsuccessful dependency rows (49 combinations); config and bypass mutations cover wrong SHA/platform/projects and missing gates (126 gate mutations); the source command executes 11 report/process scenarios, preserving any produced XML and failing absent reports. Node/js-yaml reads the actual YAML. Live GitHub execution and live remote settings were not evaluated.

## Discovery arithmetic evidence

The ledger baseline was reproduced from commit 00919bdd6fe97284da5f4f1657da4a5b336867cc after implementation, transparently recording revision-based observations rather than inventing earlier execution. Python unittest.TestLoader().discover(path, pattern='*_test.py').countTestCases() observes the six current suite counts above. The baseline readiness_entrypoints_test.py source was loaded from git show with its unchanged helper imports and unittest.TestLoader().loadTestsFromModule: 6 -> 7 cases; the full readiness discovery is therefore 104 -> 105. ci_alignment is absent from the baseline tree: its named transition is 0 -> 7. Other four suites are byte-unchanged, yielding 244 -> 252 Python cases.

CLI baseline source was obtained by git show 00919bdd6fe97284da5f4f1657da4a5b336867cc:tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs and built through the unchanged test project with an isolated temporary output directory and a temporary BeforeTargets=CoreCompile replacement of that one Compile item. Exact build: dotnet build tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj --configuration Release --no-restore -p:CustomAfterMicrosoftCommonTargets=/tmp/memories-30-1-baseline-doojspq3/baseline.targets -p:OutputPath=/tmp/memories-30-1-baseline-doojspq3/bin/. Both baseline/current assemblies were discovered with dotnet <assembly> -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests -list full/json: 68 deferred-theory method records each. Both executed -method Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests.Workflows_ExternalActionReferenceSecurityMatrix -result-xml <report>: baseline 15 cases, current 19 cases, all passed. Reports and snapshots are under /tmp/memories-30-1-baseline-doojspq3. Four added InlineData cases explain the runtime delta without pretending deferred discovery methods are expanded cases. No repository source was temporarily overwritten.

## Final review-patch verification

All three independent review layers completed. Ten blind findings were individually triaged and fixed; other layers found no gaps. The parent reran all six focused Python suites after patches: 10 + 36 + 105 + 71 + 20 + 13 = 255 unittest cases, all passed. Exact output: /tmp/memories-story30-1-final-python.log. The same CLI inventory class reran with -result-xml /tmp/memories-story30-1-final-cli.xml: 136 passed, zero failures/errors/skips/not-run. Contracts' unchanged shared MTP selection remains 596 passed from its actual run.

Actual source lane now also executed: dotnet restore Hexalith.Memories.slnx -p:Configuration=Debug -p:UseHexalithProjectReferences=true -p:WarningsNotAsErrors=NU1901%3BNU1902%3BNU1903%3BNU1904; dotnet build Hexalith.Memories.slnx --configuration Debug -p:UseHexalithProjectReferences=true --no-restore. Both passed; build reports zero warnings/errors. Logs: /tmp/memories-story30-1-source-restore.log and /tmp/memories-story30-1-source-build.log. The parent parsed ci.yml with the pinned js-yaml parser and ran its exact Verify source-selected owner catalog contracts command through bash -e: three real tests passed, and the stricter XML integrity check passed. Output: /tmp/memories-story30-1-source-catalog.log; report: TestResults/source-catalog.xml. The review patch adds three Python unittest methods (7 -> 10 ci_alignment cases), no C# tests; cumulative Python delta is +11 from 244 -> 255. Source catalog tests already existed; this is new execution evidence, not three added tests.

Local verification totals 990 cases across the four explicitly named scopes: Python 255, CLI 136, Contracts 596 and source catalog three. The original source fixture's positive report was replaced with valid complete XML, and missing/contradictory summaries or individual records now fail. Current artifact assertions verify action identity/configuration and report preservation; they claim neither a live GitHub download nor a fresh seven-project coverage collection.
