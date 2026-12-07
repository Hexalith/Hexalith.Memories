---
title: 'DW-718: Enable Memories package consumer validation under governed CI'
type: chore
ticket: ''
created: '2026-12-07'
status: built
baseline_revision: '33a4392ab5bcd3366d1bc73f215305e8ed4e02f5'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - tools/release-packages.json
  - tools/validate_built_packages.py
  - tests/tooling/release_packages/consumers/product-validation.json
  - references/Hexalith.Builds/Github/lib/product_validation.py
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `scripts/pack-release-packages.py` and `scripts/validate-nuget-packages.py` still shell out to deleted PowerShell scripts (`tools/pack-release.ps1`, `tools/validate-release-packages.ps1` retired in `4f217184`), and `.github/actions/after-unit-tests/action.yml` only validates `.nuspec` metadata without running the isolated 10-archive / 9-library-consumer restore, build, and runtime load proof (`DW-718`).

**Approach:** Align the three Python consumer-validation scripts with governed CI (`Hexalith.Builds@v6.16.2`) using Stage 2's built Release outputs (`--no-build --no-restore` at the evaluated `PackageVersion`), wire them plus `tests/tooling/release_packages` fixtures into `.github/actions/after-unit-tests/action.yml`, and verify locally and on hosted `main` CI.

**Success signal:** Hosted `CI` on `main` executes and passes the non-skipped package consumer validation step proving all 10 archives, 9 library consumers, and 1 archive-only `DotnetTool` (`Hexalith.Memories.Cli`) without fallback.

## Boundaries & Constraints

**Always:**
- Preserve all existing steps in `.github/actions/after-unit-tests/action.yml` (Coverlet gate, `tools/validate-built-packages.py`, and all retained Python fixture suites).
- Pack exclusively from Stage 2's already-built Release outputs with `--no-build --no-restore` and `UseHexalithProjectReferences=false`, matching the compiled assemblies' evaluated `PackageVersion` (`1.0.0`) so `product_validation.py`'s `AssemblyInformationalVersion` and runtime SHA-256 checks succeed without rebuilding.
- Reuse `tools/validate_built_packages.py` (`validate_inventory`, `validate_nupkgs`) for package topology/metadata validation and `references/Hexalith.Builds/Github/lib/product_validation.py` (`hexalith.product-validation.existing-feed.v1`) for signing, isolated non-fallback restore, compile, and execution.
- Keep `.py` and `.yml` files on LF line endings and preserve unrelated dirty working-tree files outside DW-718 scope.

**Never:**
- Edit CiCd-owned files (`.github/workflows/**`, `.github/hexalith-ci.json`, `.github/dependabot.yml`, `references/Hexalith.Builds` gitlink) or `tools/release-packages.json` / `tools/release-containers.json`.
- Write tests that assert workflow or action YAML text.
- Relax NuGet signature verification, `NuGetAudit`, or exclusive candidate source-mapping isolation.
- Rebuild the solution during consumer packing or leave temporary package feeds inside the repository working tree.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| CV-01 | Pack from Stage 2 Release outputs | Non-existent `output_dir` outside repo + `1.0.0` (or omitted auto-evaluated version) | Produces 10 unsigned `<id>.<ver>.nupkg` files via `--no-build --no-restore` without altering `bin/Release` outputs | Exit non-zero if `output_dir` exists, is a symlink, contains `..`, or `version` disagrees with evaluated `PackageVersion` |
| CV-02 | Validate archive feed standalone & as `archiveValidator` | Feed dir with 10 `.nupkg`s (and optional `release-artifacts.sha256` from `product_validation.py`) | Validates inventory, single version, `.nuspec` metadata, and Redis/ServiceDefaults/Mcp dependency rules; exits `0` | Exit non-zero on missing/extra/symlink/non-`.nupkg` files, mixed versions, or violated topology rules |
| CV-03 | Isolated consumer restore, build, and runtime load | Valid 10-archive feed + `product-validation.json` + Builds `v6.16.2` `product_validation.py` | Signs private copy, validates 1 `DotnetTool` (`Hexalith.Memories.Cli`/`memories`), restores/builds/runs 9 library consumers with SHA-256 & informational-version proof; exits `0` | Exit non-zero if `product_validation.py` missing, version mismatches, or any candidate archive is missing (no public feed fallback) |
| CV-04 | Hosted CI `after-unit-tests` hook | Governed CI Stage 2/3 outputs on `ubuntu-latest` with `$RUNNER_TEMP` | Packs to `$RUNNER_TEMP/memories-consumer-packages`, runs archive + consumer validation + `release_packages` fixtures, cleans temp feed on exit | Fails job on any step failure; never skips consumer validation |

</frozen-after-approval>

## Code Map

- `scripts/pack-release-packages.py` -- Replace deleted `tools/pack-release.ps1` call with direct Python `--no-build --no-restore` packing of all 10 projects in `tools/release-packages.json` at the evaluated built `PackageVersion`.
- `scripts/validate-nuget-packages.py` -- Replace deleted `tools/validate-release-packages.ps1` call; reuse `tools/validate_built_packages.py` (`validate_inventory`, `validate_nupkgs`, `read_nuspec`) so it works both standalone and as `product_validation.py`'s single-arg `archiveValidator`.
- `scripts/validate-consumer-package-references.py` -- Align `--version` handling (auto-detect single feed version or accept `--version`) and pass `--workspace`, `--contract`, `--existing-feed`, `--version` to `references/Hexalith.Builds/Github/lib/product_validation.py`.
- `tests/tooling/release_packages/consumers/product-validation.json` -- Existing `hexalith.product-validation.existing-feed.v1` contract (9 consumers + `Hexalith.Memories.Cli: memories`); keep unchanged unless a consumer smoke check fails against current APIs.
- `tests/tooling/release_packages/test_consumer_validation.py` -- New unittest suite (re-establishing `tests/tooling/release_packages` fixtures retired in `4f217184`) covering CV-01..CV-03 and contract alignment without inspecting workflow YAML.
- `.github/actions/after-unit-tests/action.yml` -- Wire consumer pack/validate/proof step (using `$RUNNER_TEMP` + cleanup `trap`) and `tests/tooling/release_packages` fixture step alongside existing checks.
- `tools/validate_built_packages.py` -- Reuse `validate_inventory`, `validate_nupkgs`, `read_nuspec`; do not break existing `tests/tooling/built_packages/test_validate_built_packages.py`.

## Tasks & Acceptance

**Execution:**
- [x] Sync local `references/Hexalith.Builds` checkout to committed `HEAD` pin `4335a967` (`v6.16.2`) via `git submodule update -- references/Hexalith.Builds` -- ensures local validation runs the exact `v6.16.2` `product_validation.py` and `check.py` without changing gitlink.
- [x] `scripts/pack-release-packages.py` -- Implement stdlib Python `--no-build --no-restore` Release packing from `tools/release-packages.json` with evaluated `PackageVersion` agreement, traversal/existing-dir guards, and `UseHexalithProjectReferences=false` -- eliminates deleted `.ps1` dependency and guarantees `--no-build` safety with Stage 2 outputs.
- [x] `scripts/validate-nuget-packages.py` -- Implement stdlib Python archive validator delegating to `tools/validate_built_packages.py`, allowing optional `release-artifacts.sha256` and deriving/verifying the single feed version -- restores both direct and `product_validation.py` `archiveValidator` paths without duplicating rules.
- [x] `scripts/validate-consumer-package-references.py` -- Align version resolution (detect unique `.nupkg` version or accept explicit `--version`), reject invalid/mixed feeds before invoking `product_validation.py`, and propagate its exact exit code -- aligns with Stage 2 built version (`1.0.0`) while preserving strict existing-feed isolation.
- [x] `tests/tooling/release_packages/test_consumer_validation.py` -- Add unittest fixtures covering `product-validation.json` partition, pack guards/flags, archive validation (positive + negative), wrapper failure propagation, and missing-candidate non-fallback proof -- satisfies CV-01..CV-03 unit verification.
- [x] `.github/actions/after-unit-tests/action.yml` -- Add the package consumer validation step (packing into disposable `$RUNNER_TEMP` path with `trap` cleanup and running all 3 scripts) and `tests/tooling/release_packages` unittest step -- enables DW-718 in governed CI without disturbing existing hook steps.
- [x] Run local qualification (Stage 2 Release build, all 3 consumer scripts + negative missing-package non-fallback check, `tests/tooling/release_packages`, `tests/tooling/built_packages`, and `python3 references/Hexalith.Builds/check.py`); do not commit or push during implementation (commit, push to `main`, and hosted `CI` verification happen after review).

**Acceptance Criteria:**
- AC-1: WHEN `pack-release-packages.py`, `validate-nuget-packages.py`, and `validate-consumer-package-references.py` run sequentially against Stage 2 Release outputs, the system shall pack all 10 archives without rebuilding, authenticate `Hexalith.Memories.Cli` as a `DotnetTool`, and restore/build/execute all 9 library consumers with matching informational version and runtime assembly SHA-256.
- AC-2: WHEN any candidate `.nupkg` is removed from the feed before running `validate-consumer-package-references.py`, the system shall fail closed without falling back to `nuget.org`.
- AC-3: WHEN `tests/tooling/release_packages` and `tests/tooling/built_packages` unittest suites run, all tests shall pass with zero skips.
- AC-4: WHEN pushed to `main`, hosted `CI` (`Hexalith/Hexalith.Builds/.github/workflows/ci.yml@v6.16.2`) shall execute and pass `After unit tests hook` including the package consumer validation step with zero skips, producing the commit SHA and Actions run/job/step URL for `DW-718` closure.

## Implementation Notes

- Synced local `references/Hexalith.Builds` checkout to `HEAD` pin `4335a967` (`v6.16.2`).
- Updated `scripts/pack-release-packages.py`, `scripts/validate-nuget-packages.py`, `scripts/validate-consumer-package-references.py`, `.github/actions/after-unit-tests/action.yml`, `CONTRIBUTING.md`, and added `tests/tooling/release_packages/test_consumer_validation.py` (13/13 tests pass; `built_packages` 8/8 pass; `tools/validate-built-packages.py` passes; `guard_actions.py` 0 findings; live 10-archive / 9-consumer / archive-only-CLI + missing-candidate fail-closed qualification passed).
- Upstream `Hexalith.Builds@v6.16.2` defect observed and reproduced directly: `Github/lib/product_validation.py:job_signer()` generates a self-signed certificate with `openssl req -x509 -days 1` (no `-not_before` backdate) and immediately signs package 0 (`Hexalith.Memories.Aspire`) against `http://timestamp.digicert.com`; when the RFC 3161 timestamp falls in the same UTC second as `NotBefore` (`Valid from == Timestamp`), `dotnet restore -warnaserror` fails with `NU3037`. Reported to user / `Hexalith.CiCd` without weakening checks or editing owned Builds files.

## Plan Change Log

## Review Triage Log

Pass 1 (`quick` lens) — Verdicts: `0 high`, `2 medium`, `2 low`, `1 false`, `0 maybe-false`.

| Finding | Verdict | Route | Evidence & Action |
| :--- | :--- | :--- | :--- |
| `scripts/pack-release-packages.py:194-224` partial feed directory left on disk if pack or post-pack check fails | `medium` | `patch` | Verified: `output.mkdir(exist_ok=False)` has no cleanup on subsequent `dotnet pack`, digest, or output-name failure, leaving a partial directory that blocks retry. Patch with `try/except` `shutil.rmtree(output, ignore_errors=True)` and unit test. |
| `scripts/pack-release-packages.py:68-78` does not reject output directories inside `REPO_ROOT` | `false` | rejected | Refuted: `.github/actions/after-unit-tests/action.yml` uses `${RUNNER_TEMP:-/tmp}/memories-consumer-packages` with `trap` cleanup; `product_validation.py` explicitly permits `--existing-feed` inside a disposable checkout and only restricts its internal `scratch` dir. |
| `CONTRIBUTING.md:561-578` documents `pack-release-packages.py ./nupkgs 0.0.0-ci-test`, which now fails closed against Stage 2 evaluated `1.0.0` | `medium` | `patch` | Verified at `CONTRIBUTING.md:561-578`: instructions cite retired sentinel `0.0.0-ci-test` and legacy `domain-ci` flow. Patch `CONTRIBUTING.md:561-578` to document the governed CI 3-command sequence with a temp dir outside the repo. |
| `scripts/pack-release-packages.py:69-70` empty-path guard unreachable for `Path("")` | `low` | rejected | Verified: `str(Path("")) == "."`, so empty CLI args still fail closed at `output.exists()` with exit `1`; negligible developer impact and not worth adding raw-string parsing complexity. |
| `scripts/pack-release-packages.py:142-159` omits `-p:MinVerVersionOverride={version}` | `low` | `patch` | Verified against `product_validation.py:559` and `Design Notes`: 1-line direct addition keeps `--no-build` packing aligned with `product_validation.py` if MinVer is adopted later. |

## Design Notes

- **Why evaluated `PackageVersion` (`1.0.0`) instead of `0.0.0-ci-test`:** Governed CI Stage 2 builds `Hexalith.Memories.slnx` once without a custom `-p:Version`, embedding `AssemblyInformationalVersion = 1.0.0+<sha>` in all 10 packable assemblies. `product_validation.py` asserts `AssemblyInformationalVersion.Split('+')[0] == version` at runtime. Packing with `--no-build --no-restore` at `0.0.0-ci-test` would create a `.nuspec`/`.dll` version mismatch. Evaluating `PackageVersion` across all 10 packable projects (and rejecting any explicit `version` argument that disagrees) keeps `--no-build --no-restore` safe, matches `product_validation.py` `v1` semantics, and remains future-proof if MinVer is added later.
- **No duplication with `tools/validate_built_packages.py`:** `scripts/validate-nuget-packages.py` imports `validate_inventory`, `validate_nupkgs`, and `read_nuspec` from `tools/validate_built_packages.py` rather than copying `.nuspec` checks.
- **Remediation runtime checklist:** Not applicable — no Dapr workflow, actor, cleanup/dedup, or migration runtime surface is touched.

## Verification

**Commands:**
- `python3 -m unittest discover -s tests/tooling/release_packages -p "test_*.py"` -- expected: all tests pass (exit 0)
- `python3 -m unittest discover -s tests/tooling/built_packages -p "test_*.py"` -- expected: all tests pass (exit 0)
- `dotnet build Hexalith.Memories.slnx --configuration Release -p:UseHexalithProjectReferences=false` then `pack-release-packages.py` -> `validate-nuget-packages.py` -> `validate-consumer-package-references.py` in a temp dir outside repo -- expected: 10 archives validated, 9 library consumers + 1 archive-only tool pass (exit 0), and removing one `.nupkg` fails closed (exit non-zero)
- `python3 references/Hexalith.Builds/check.py` -- expected: exit 0 before push
- `gh run watch` / `gh run view` on pushed `main` commit -- expected: `CI` passes with non-skipped consumer validation step
