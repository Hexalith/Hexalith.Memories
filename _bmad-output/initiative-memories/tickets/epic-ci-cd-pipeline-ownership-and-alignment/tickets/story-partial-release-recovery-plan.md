---
type: "feature"
ticket: 5
title: "Partial-Release Recovery"
status: "done"
baseline_revision: "b468a8eb9dd9779af7cc26137d5bcc7c80d678ad"
v6_key: "30-5-partial-release-recovery"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md"]
---

# Partial-Release Recovery

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** semantic-release pushes the `v*` tag before any NuGet or image push. A release that then fails part-way leaves an immutable tag with no completion path. The failed run keeps no prepared `.nupkg` or OCI bytes, and `recover-partial-release.yml` rebuilds from source. It accepts only historical two- or four-image, nine-package units and requires every package to already be on nuget.org.

**Approach:** Retain the failed run's prepared, hash-bound release set as immutable recovery evidence. A production-gated recovery proves source, version and inventory from that evidence, then classifies all fifteen members read-only. It publishes only the absent members from the retained bytes, verifies the end state, and then completes the GitHub Release.

## Boundaries & Constraints

**Always:**
- Refuse before any write unless all of these agree: the bundle receipt, every file hash, the frozen identity (`setSha256` recomputed), tag commit = identity source = failed-run head SHA, the version, and the tagged ten-package/five-image manifests.
- Write a complete fifteen-member plan before the first write. Each member is present-identical (skip), absent (publish), present-different (refuse), or ambiguous (refuse).
- Publish only retained bytes. Recheck each destination immediately before its write, re-verify all fifteen members afterwards, and run digest-bound health for every image that lacks a passing retained health record.
- Recovery runs only from the live `main` tip with successful exact-source push CI, after `environment: production` approval, with `cancel-in-progress: false`. Builds helpers load at the identity's recorded SHA and helper hashes.
- Historical trees (no `tools/release-containers.json`) keep the existing behavior, scoped to the tagged repositories and validated before any mutation.
- A rerun after a successful recovery performs zero writes.

**Never:** publish or recover a real release during implementation. Never change GitHub, nuget.org or registry settings, dependencies, or Builds gitlinks or execution pins. The sole qualification-profile reconciliation exception is D4 below. Never rebuild a current-set member from source. Never delete, retag or overwrite any package, image, tag or release asset. Never count fixture success as live NuGet or registry proof. Never take Story 30.6 cutover, rollback or version-floor scope.

**Owner decisions (2026-11-15, Jérôme Piquot):**
- **D1 — NuGet authorization.** The owner will add the nuget.org Trusted Publishing policy `Hexalith`/`Hexalith.Memories`/`recover-partial-release.yml`/`production`. Recovery runs `NuGet/login@v1` (user `vars.NUGET_USER`) only when the plan has absent packages, immediately before the push, and never uses a stored key. Until the policy exists, a package recovery fails closed at login with a named blocker (owner Jérôme Piquot); image- and asset-only recoveries proceed. Adding the policy is an owner action outside implementation.
- **D2 — Builds approval (activation gate).** The owner approves Builds `81c88b34d09d34260b92d7f0928dbbc1c7446baa` and `ae77d5690a9411a2154fa4ed5231edc373942573` for recovery. Recovery accepts only the Builds SHA and helper hashes recorded in the failed run's identity, and only if that SHA is on this explicit list in the recovery tooling. Any other SHA refuses before any write. Adding a SHA requires a recorded owner approval and a list edit.
- **D3 — Scope.** Keep the full spec, about 5,700 tokens and above the 1,600 guideline, as one goal. Release-path `--skip-duplicate` and the publish-failed and GitHub-plugin incident alerts stay out of scope and move to Story 30.6.

- **D4 — Qualification identity reconciliation (owner-authorized continuation).** On 2026-11-15 the owner answered "yes" to reconciling and requalifying the mismatched Builds identities. Set `tools/builds-publication-qualification.json` to the already committed/index/checkout Builds revision `e2bbbd0893f586e4d447ef8358ff747ea3d34435` and realign the current qualification tests. Preserve the existing gitlink, release execution pins, D2 recovery-approved SHA list, fail-closed pin/hash checks and immutable historical captures. Run the full RD and BQ commands; local synthetic success grants no live publication or new recovery-approval credit. This is an explicit exception to the prior no-profile-pin-change constraint, with no other scope expansion.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Partial images | 10/10 packages and 3/5 images present-identical | Skip 13; publish 2 from retained OCI archives; health; complete Release | N/A |
| Partial packages | 4/10 packages present-identical | Push 6 retained nupkgs; continue with images and assets | N/A |
| Completed rerun | All 15 members and the Release are complete | Zero writes; success | N/A |
| Occupied by other content | Tag digest ≠ retained index digest, or nupkg entries differ | Refuse before any write | Name the member; never overwrite |
| Ambiguous destination | Probe returns 401/403/5xx, times out or errors; push returns 409 | No success credit | Fail closed; retain diagnostics |
| Evidence drift | Bundle missing or expired; receipt, hash, identity, source, version or inventory mismatch | Refuse before any write | Named reason |
| Draft Release | Draft whose assets are a hash-identical subset | Upload the missing assets, then publish the draft | Unexpected or different asset → refuse |
| Historical tag | Tagged tree has no contract manifest | Existing historical completion | Unsupported set refused before `-Push` |

</frozen-after-approval>

## Code Map

- `.github/workflows/recover-partial-release.yml` -- single job; no `environment` or `id-token`. Stages tools from an unproven `main` checkout (L62-71). Probes five fixed repositories before checking out the tag (L86-91). Rebuilds through legacy `publish-containers.ps1`, then gates 2/4 images and 9 packages (L140, L184-186). `initialize-build@main` and `initialize-dotnet@main` are required by the ref rule.
- `tools/complete-partial-release.ps1` -- the historical completion flow. Keep its tag/HEAD proof (L178-187), `id`/`packageId` shape handling (L221-269), `gh release` create/upload/download verification (L320-387), incident close (L389-413) and `finally` summary. Reuse `Protect-LogText` and `Invoke-NativeCommand`. Its NuGet download path (L276-307) stays historical-only.
- `.github/workflows/release.yml` -- failure steps (L203-235) upload only summaries (`release-publication-evidence`, 90 days); nupkgs upload on success only (L237-251). Copy the pinned QEMU/skopeo setup, `NuGet/login@v1` (L169-175), the protection readback (L160-167) and the `release-source` job pattern (L35-68, `tools/check-release-source.py`).
- `tools/pack-release.ps1` -- rebuilds `artifacts/packages/release` (L41-45), then runs the contract build (L75-78).
- `tools/container-publication-contract.py` -- `current_identity` and `freeze_identity` (L160-203) are bound to the release-run environment. Recovery verifies the frozen file offline instead. Reuse `load_shared` (L112), `archive_graph` and `validate_archives` (L217, L346), `materialize_oci_archive` (L376), and the probe, copy, validate and health steps of `publish_archives` (L396-443). Its recovery text is at L343.
- `tools/archive-release-evidence.py` -- success packet plus `--diagnostics`; neither contains nupkg or OCI bytes (L22-27).
- Builds `Github/publish-containers/publication_preflight.py` -- reuse `destination_probe` (L1022, raw status). Never call `validate_destination_absence`, `validate_container_absence` or `validate_version_floor`: they refuse occupied destinations by design. Reuse `oci_registry_validator.py` `validate_registry` (L485) and `--observe-created`. Do not adopt `execution_identity.py`.
- `tools/verify-container-registry.ps1` -- the `-Repositories` parameter (L7-12) scopes the probe. Reuse `tools/verify-container-health.py` unchanged.
- NuGet facts: `publish-nuget.ps1:165` uses `--skip-duplicate`, so the release's "pushed" is untrusted. Flat-container returns 404 while a package validates. nuget.org repository-signs packages, so served bytes differ from the retained nupkg.
- Pinned texts: `create-partial-publish-issue.ps1:282` (`publish_nuget_test.py` L475-482, L556-559), `publish-release.ps1:196` (`release_orchestration_test.py` L271-273), `publish-containers.ps1:54-60` plus contract L343 (`publish_containers_test.py` L905-927), and the `release.yml` L6-10 comment.
- Pins: `CiTestInventoryTests.cs` L588-627 (recovery strings, step order, and the forbidden `NUGET_API_KEY` and `dotnet nuget push`) and L1070-1102 (action refs). `builds_publication_qualification_test.py` L319-322 asserts the finding `recovery-workflow-superseded-set`, which `qualify-builds-publication.py` L1835-1850 stops emitting once the 2/4 and 9 gates disappear. Update the test, not the tool.
- Tag ranges: up to v2.15 has 2 images/9 packages; v2.16.0–v3.0.11 has 4/9; v3.0.12–v3.0.18 has 5/10 without the contract and stays refused. From v3.0.19 trees carry the contract, but only failures after this change will have a bundle.

## Tasks & Acceptance

**Execution:**
- [x] `tools/builds-publication-qualification.json`, `tests/tooling/builds_publication_qualification/builds_publication_qualification_test.py` -- implement D4: bind current qualification to committed Builds `e2bbbd0893f586e4d447ef8358ff747ea3d34435`, retain malformed/staged/checkout/helper drift refusals and immutable historical evidence, and pass full RD/BQ discovery without changing the D2 allowlist.
- [x] `tools/pack-release.ps1` -- after packing and before publication, write `artifacts/release/package-identity.json` (version, sourceSha, setSha256, and id/file/sha256/size per package). Refuse unless the ten IDs equal `release-packages.json` -- records pre-publication package bytes.
- [x] `tools/archive-release-evidence.py` -- add `--recovery-bundle`. It collects the ten nupkgs, five OCI archives, the deployment yaml and the evidence records, and writes a `recovery-manifest.json` plus its SHA-256 receipt. Missing pre-publication inputs mark the bundle unrecoverable with a reason. Add package identity to the success packet.
- [x] `.github/workflows/release.yml` -- on `failure()`, build the bundle and upload artifact `release-recovery-bundle` (90 days, compression-level 0). Update the L6-10 comment.
- [x] `tools/container-publication-contract.py` -- add a read-only `recovery-plan` phase and a `recover` phase over a verified bundle. Both verify the frozen identity offline, load helpers at the identity SHA (D2 list), and classify images by authenticated manifest probe plus validator graph match. `recover` copies only absent members, each after an immediate recheck, then validates them and runs health.
- [x] `tools/complete-partial-release.ps1` -- add a current-set mode (`-RecoveryBundle`, `-ReleaseRunId`). It verifies the bundle and its bindings, classifies packages (flat-container 200 → zip-entry comparison ignoring `.signature.p7s`; 404 → absent; anything else → ambiguous) and writes the plan, all before any write. It then publishes the missing images and pushes the missing nupkgs without `--skip-duplicate`. Finally it re-probes all 15 members, creates or completes the Release with 13 assets (retained nupkgs, deployment yaml, recovery evidence packet and receipt), verifies the downloads and closes the incident. Historical mode is unchanged except that it validates before any mutation.
- [x] `.github/workflows/recover-partial-release.yml` -- inputs `version` and `release-run-id`. A read-only source job proves the `main` tip, exact push CI and the production readback. The `recover` job runs under `environment: production` with `id-token: write`. It stages proven tooling and checks the failed run (`release.yml`, head SHA = tag commit, failed conclusion). It downloads the artifact with a digest check, then branches: the current-set path does not rebuild and scopes the registry to the identity images; the historical path rebuilds with tagged-repository scope and validates before `-Push`. Always upload the recovery evidence.
- [x] `tools/create-partial-publish-issue.ps1`, `tools/publish-release.ps1`, `tools/publish-containers.ps1`, `tools/container-publication-contract.py` -- point current-set guidance at Recover Partial Release, with the version and run ID.
- [x] `tests/tooling/publish_containers/partial_release_recovery_test.py` (new), `partial_release_completion_test.py`, `publication_contract_test.py` -- cover every I/O row with fake registry, flat-container, gh, skopeo and dotnet; assert no write before the full plan; include positive controls and an idempotent rerun.
- [x] `tests/tooling/publish_nuget/publish_nuget_test.py`, `tests/tooling/publish_containers/release_orchestration_test.py`, `tests/tooling/publish_containers/publish_containers_test.py`, `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`, `tests/tooling/builds_publication_qualification/builds_publication_qualification_test.py` -- realign the pins; the superseded-set finding is now asserted absent.
- [x] `docs/dev/release-runbook.md` -- rewrite the recovery notes (L630-647) and L46-51/L147-149: procedure, prerequisites and blockers. Add no cutover or rollback text.
- [x] `_bmad-output/initiative-memories/deferred-work.md` -- resolve each 30.5-owned entry whose trigger fired, with evidence. The release-path `--skip-duplicate` and publish-failed incident entries stay open and move to 30.6.

**Acceptance Criteria:**
- Given authorized recovery of a failed run, when it starts, then no registry, NuGet or GitHub write precedes a stored fifteen-member plan with zero refused members.
- Given a dispatch, when it is not the live `main` tip with green exact-source CI, or production approval is absent, then nothing runs past the source job.
- Given a recovery that writes its missing members, when it finishes, then all 15 members, the 13 assets and the packet share one source, version and `setSha256`, and historical fixtures keep passing.

### Review Findings

Code review 2026-11-15 (Claude Opus 5.5, full mode) of `b468a8eb..2e5e71ad` across six layers: Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor, Historical Slice Guard and Story Phase Ledger. No layer failed. During the review a concurrent `/pushall` rebased `main` onto `origin/main` (16:20:58). The story commits became `56d93d6f`/`e201f169` on top of `7a5c8925` (an unrelated ingestion-erasure commit), and `git diff 2d0acd71..e201f169` is byte-identical to the reviewed snapshot. The gitlink-only `/pushall` sync (`e542613c`, now `10e8cbee`) is outside the story range. Severity is the triage verdict, not the layer's grade.

- [x] [Review][Patch] Historical tag-set detection uses project existence, not the tagged published set (high; decision resolved 2026-11-15 by Administrator: option (a), derive the tagged set) [.github/workflows/recover-partial-release.yml:258] — The `Validate historical inventory before any mutation` step and the staged `publish-containers.ps1:109-110` count an image for every `src/<project>/<project>.csproj` that exists. Re-derived per tag with `git show <tag>:…`: v2.11.0–v2.15.x contain the AccessTelemetry projects, but their tagged publisher shipped only server/mcp. The gate passes 4, write-scope covers 4, and `-Push` would create AccessTelemetry tags those releases never had. Those immutable writes cannot be removed, and completion then refuses. v3.0.0–v3.0.11 contain a DomainService project, but the tag shipped 4, so the gate refuses every one of them. Both contradict the Code Map ranges (up to v2.15 2/9; v2.16.0–v3.0.11 4/9). They also make two Story 30.5 deferred-work resolutions and the runbook historical bullet overstate the scope. Options: (a) derive the tagged set from the tagged publisher's image candidates, read as data and never executed, and restrict the staged publisher to it with an explicit repository filter, with executed v2.11-, v2.16- and v3.0-shaped gate fixtures; (b) refuse before any mutation every historical tree whose project-derived set differs from its tagged publisher's set, with a named reason, narrow the runbook/DW claims to the supported ranges, and defer full support.
- [x] [Review][Patch] Registry and GitHub write credentials are job-wide and the write token persists in `.git/config` (high) [.github/workflows/recover-partial-release.yml:69]
- [x] [Review][Patch] Workflow-only `recovery-metadata` and `recover-images` phases are never executed by a test (medium) [tools/container-publication-contract.py:972]
- [x] [Review][Patch] Producer path is never executed: `--recovery-bundle` CLI, `release.yml` retention/upload steps and the workflow download script; "Exercised partial failure" has no publish-run-failure→bundle→recovery fixture (medium) [tools/archive-release-evidence.py:305]
- [x] [Review][Patch] Inline workflow gates are pinned only as text and fail without named reasons: production readback, failed-run check, artifact selection/digest (medium) [.github/workflows/recover-partial-release.yml:98]
- [x] [Review][Patch] Identity-drift fixture never reaches `verify_bundle` bindings: all five mutations stop at the producer's unrecoverable receipt (probe-confirmed) (medium) [tests/tooling/publish_containers/partial_release_recovery_test.py:678]
- [x] [Review][Patch] Current-mode incident comment/close, multiple-match and limit refusals have no assertion (medium) [tools/container-publication-contract.py:1107]
- [x] [Review][Patch] Fake flat-container routes only on the first path segment, so URL regressions pass (medium) [tests/tooling/publish_containers/partial_release_recovery_test.py:43]
- [x] [Review][Patch] PARTIAL PUBLISH incident body renders a blank version: `$version` is never assigned (pwsh probe-confirmed) (medium) [tools/create-partial-publish-issue.ps1:282]
- [x] [Review][Patch] Recovery guidance tests never assert the rendered version and run ID (medium) [tests/tooling/publish_nuget/publish_nuget_test.py:557]
- [x] [Review][Patch] Every package recovery fails its first run: post-push flat-container 404 during NuGet validation refuses final verification, and a rerun inside the window gets 409 (medium) [tools/container-publication-contract.py:1053]
- [x] [Review][Patch] Re-running a failed `release.yml` run permanently refuses its bundle (frozen attempt binding), and no guidance warns against it (medium) [docs/dev/release-runbook.md:630]
- [x] [Review][Patch] Recovery evidence upload re-uploads `bundle.zip` and the extracted bundle (multi-GB, 90 days) (medium) [.github/workflows/recover-partial-release.yml:301]
- [x] [Review][Patch] Publishing a recovered draft can mark an older version as the repository's Latest release (medium) [tools/container-publication-contract.py:1103]
- [x] [Review][Patch] Renderer byte comparison runs the dispatching `main` kubectl pin, not the failed run's (medium) [.github/workflows/recover-partial-release.yml:25]
- [x] [Review][Patch] CI inventory pins dropped while still true: `ShouldNotContain("semantic-release")`, scope-before-restore, reconcile-before-complete; plan-before-image-write is unpinned (low) [tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:610]
- [x] [Review][Patch] `release-source` job has no `timeout-minutes` while holding the `release` concurrency group (low) [.github/workflows/recover-partial-release.yml:30]
- [x] [Review][Patch] An unobservable draft after `release create` proceeds to uploads, then fails with `TypeError` (low) [tools/container-publication-contract.py:1090]
- [x] [Review][Patch] Runbook: dangling "manual NuGet reconciliation, defined below"; removed do-not-rerun/never-push-locally warnings; no next action per blocker (medium) [docs/dev/release-runbook.md:595]
- [x] [Review][Patch] Deferred-work inaccuracies: "90 days" ignores the recorded 30-day cap; the atomicity entry lacks status, consequence and reopen trigger; the D3 alert entry duplicates Round 3 Blind 8 (medium) [_bmad-output/initiative-memories/deferred-work.md:6070]
- [x] [Review][Patch] No blocker record for the D1 Trusted Publishing prerequisite or the unverified nuget.org signing-entry rule the fixtures encode (medium) [_bmad-output/initiative-memories/deferred-work.md:6233]
- [x] [Review][Patch] Story reads `done` while sprint-status reads `review`; `check-story-review-readiness.py --story-key 30-5-partial-release-recovery` exits 1 (C4) and no invocation is recorded (high) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:5]
- [x] [Review][Patch] `create-story` ledger row was rewritten in place (Change cell, unit and separator differ from `1a70448b`) (medium) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:155]
- [x] [Review][Patch] One `code-review` row folds review R1, the dev re-derivation (PC 130→140) and review R2 (140→149) (medium) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:157]
- [x] [Review][Patch] Test-count cells lack before/after, cumulative, +0 lanes and commands; the replaced `test_new_catalog_unit_completes_with_ten_packages_and_domain_service` (+39/−1) is unrecorded (medium) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:156]
- [x] [Review][Patch] File List reconciliation cells name "allowed paths" without the compared baseline or name-status command (low) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:156]
- [x] [Review][Patch] Verification still calls revision-1 totals (28/28, PC 140) "final" (low) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:268]
- [x] [Review][Patch] Checkpoint/Verification cite git-ignored `artifacts/30-5-recovery-fixture/`, whose packet lacks the identity records the final code requires (medium) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:92]
- [x] [Review][Patch] Checkpoint table lacks rows for the other independently verifiable gates (AC2 source/production, AC3 assets and incident, historical pre-mutation, zero-write rerun, D1, D2, producer) (medium) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:90]
- [x] [Review][Patch] Historical Context Classification omits the pre-split umbrella anti-template and the 30.3/30.4 hand-offs, and mislabels the historical commits (low) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:124]
- [x] [Review][Patch] Epic AC verdict "confirmed" is outside the policy vocabulary; an unmet end state is a `confirmed` gap (low) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:143]
- [x] [Review][Patch] Remediation runtime checklist applicability is unstated; Category 3 (owner-checked compensation/dedup of shared registry, NuGet and Release state) applies (medium) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:137]
- [x] [Review][Patch] `baseline_commit` `b468a8eb` is no longer reachable from `main` after the concurrent rebase; rebind it to the rebased equivalent `2d0acd71` (the story range is proven byte-identical), or every `baseline..HEAD` gate absorbs `7a5c8925` (medium) [_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md:9]
- [x] [Review][Patch] `test_summary_root_must_be_an_object` fails in a colour terminal (pwsh ANSI codes split the message; also at baseline) (low) [tests/tooling/publish_nuget/publish_nuget_test.py:883]
- [x] [Review][Defer] `epics.md` Story 30.5 carries no dated correction for its `corrected` owned-paths and activation-gate claims [_bmad-output/initiative-memories/archive-v6/epics.md:5832] — deferred: the fix edits another planning artifact outside File Scope; recorded in deferred-work.md with owner and trigger.
- [x] [Review][Defer] `publish-nuget.ps1` still prints manual-reconciliation guidance and `publish_nuget_test.py:472-482` pins it, contradicting the new aggregate guidance [tools/publish-nuget.ps1:45] — deferred: outside Story 30.5 File Scope; joins the D3 Story 30.6 `publish-nuget.ps1` hand-off.

#### Rejected

- `false` — Producer edits are a hidden second slice (Historical Slice Guard F1): Tasks L71-73 name them explicitly, and owner decision D3 keeps the full spec as one goal. The missing checkpoint row is the separate checkpoint-table patch.
- `false` — Bundle may include private auth config, and a symlink loses the bundle (Blind Hunter, Edge Case Hunter): registry auth is written only to private temp directories (`container-publication-contract.py:425`, `:739`), and no producer writes symlinks into the evidence directory.
- `low` — Historical recovery now needs a failed `release.yml` run: Task L76 mandates the failed-run check before branching; cancelled historical runs are rare, and a fix adds branching.
- `low` — Mixed recovery writes images before NuGet login can fail: D1 places login "immediately before the push"; reruns are idempotent.
- `low` — `--generate-notes` notes differ from semantic-release notes: cosmetic.
- `low` — Bundle re-extracted and re-hashed in each of four phases: efficiency only; a cache adds state.
- `low` — `calls == 6` magic in the immediate-recheck test: developer-only fragility.
- `low` — Bundle retained on failures before a tag exists: diagnostic value; gating adds conditions.
- `low` — Catalog-adapter DomainService guard unreachable in historical mode: dead defensive code, no user harm.
- `low` — Non-default `-SummaryDirectory` misplaces `package-identity.json`: `release.yml` uses the default; the fix needs parameter plumbing.
- `low` — `--nuget-base-uri` override probes one feed and pushes to nuget.org: a test-only override.
- `low` — Changes to main's inventory or `CANONICAL_IMAGES` refuse older bundles: a deliberate trusted-tooling pin; it fails closed and needs an inventory change first.

## Checkpoint Evidence

| Checkpoint | Owner | Evidence command or artifact | Review state | Completion state |
| --- | --- | --- | --- | --- |
| Failed producer → retained bundle → recovery | Platform Operations (Jérôme Piquot) | PC: `test_failed_publish_producer_cli_workflow_download_and_recovery_complete_retained_bytes` executes failed publication, archiver CLI, workflow download and completion | Verified 2026-11-15, offline fixtures | Passed; no live credit |
| Source/version/inventory proof | Memories Maintainer (Jérôme Piquot) | PC: `test_bundle_receipt_hash_source_run_version_inventory_and_builds_drift_refuse`; every-file and helper-hash cases | Verified 2026-11-15, consumer bindings exercised | Passed; no live credit |
| Already-published members skipped | Memories Maintainer (Jérôme Piquot) | PC: `test_partial_images_copy_only_two_retained_archives_and_completed_rerun_writes_nothing` | Verified 2026-11-15 | Passed; no live credit |
| Missing members published once | Memories Maintainer (Jérôme Piquot) | PC: `test_all_missing_positive_control_verifies_fifteen_and_thirteen_assets`; `test_partial_packages_push_only_six_retained_nupkgs` | Verified 2026-11-15 | Passed; no live credit |
| Ambiguous destination refusal | Memories Maintainer (Jérôme Piquot) | PC: HTTP ambiguity, 409 refusal and pending-flat-container fixtures | Verified 2026-11-15 | Passed; no live credit |
| AC2 exact-source/main gates | Memories Maintainer (Jérôme Piquot) | RD focused 16/16; `check-release-source.py` negative/positive fixtures; CT ordering guards | Verified 2026-11-15 | Passed offline; no live approval credit |
| Production approval and failed-run gates | Memories Maintainer (Jérôme Piquot) | PC: `test_executed_workflow_production_failed_run_and_artifact_gates_have_named_refusals` | Verified 2026-11-15 | Passed offline; no live approval credit |
| AC3 thirteen immutable assets and incident closure | Memories Maintainer (Jérôme Piquot) | PC: full-set/draft/ordinary-packet tests; `test_current_incident_is_commented_then_closed_after_asset_verification`; ambiguity/limit refusal | Verified 2026-11-15 | Passed; no live GitHub write credit |
| Historical set before mutation | Memories Maintainer (Jérôme Piquot) | PC: `test_historical_tagged_publisher_inventory_limits_build_and_push_to_two_or_four`; unsupported/conflicting historical cases; actual tagged tables v2.11.0/v2.16.0/v3.0.0 parsed read-only | Verified 2026-11-15 | Passed; 2/9 and 4/9 only |
| Completed rerun has zero writes | Memories Maintainer (Jérôme Piquot) | PC: partial-image rerun and `test_fresh_runner_reuses_verified_packet_records_without_health_or_destination_writes` | Verified 2026-11-15 | Passed; zero writes and zero health reruns |
| D1 login only for missing packages | Jérôme Piquot | PC staged-plan zero/nonzero package outputs; CT conditional NuGet/login guard | Verified 2026-11-15, offline | Fixture passed; live policy blocked: owner Jérôme Piquot; consequence package recovery refuses login; reopen trigger owner configures named policy and retains authorized successful login proof |
| D2 approved exact helper identity | Jérôme Piquot | PC: `test_recovery_helper_gate_accepts_only_recorded_sha_and_hashes`; `test_approved_recorded_helper_bytes_load_and_changed_hash_refuses` | Verified 2026-11-15 | Passed offline for frozen approved list; no additional SHA approved |
| NuGet validation window | Memories Maintainer (Jérôme Piquot) | PC: `test_nuget_validation_window_waits_read_only_and_publishes_each_package_once`; timeout retains uncertainty | Verified 2026-11-15 | Passed offline; live signing-entry compatibility blocked: owner Jérôme Piquot; consequence no live compatibility claim; reopen trigger authorized real signed-package/retained-asset comparison |
| Registry atomic no-overwrite guarantee | Jérôme Piquot | Terminal recheck and archive-materialization writer fixture; deferred-work.md R2 EC1 | Deferred 2026-11-15; owner: Jérôme Piquot; consequence: no server-side race-free guarantee; reopen trigger: authoritative policy readback or isolated concurrent-writer registry proof | External evidence open; no live credit |
| Broad Builds qualification | Jérôme Piquot / workspace-release maintainer | D4 reconciliation; full RD and BQ discovery in current Verification | Verified locally 2026-11-15: RD 17/17, BQ 70/70, zero skips; exact-source push CI remains outstanding | Local identity mismatch resolved; no live publication or additional recovery approval credit |

## File Scope

Allowed files for this story:

- `tools/builds-publication-qualification.json` (D4 owner-authorized reconciliation)
- `.github/workflows/recover-partial-release.yml`
- `.github/workflows/release.yml`
- `tools/complete-partial-release.ps1`
- `tools/pack-release.ps1`
- `tools/archive-release-evidence.py`
- `tools/container-publication-contract.py`
- `tools/create-partial-publish-issue.ps1`
- `tools/publish-release.ps1`
- `tools/publish-containers.ps1`
- `tests/tooling/publish_containers/*_test.py`
- `tests/tooling/publish_nuget/publish_nuget_test.py`
- `tests/tooling/builds_publication_qualification/builds_publication_qualification_test.py`
- `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`
- `docs/dev/release-runbook.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/deferred-work.md`

## Dev Notes

### Historical Context Classification

| Source | Classification | Permitted use |
| --- | --- | --- |
| Story 30.4 five-image contract | current-narrow-pattern | Reuse identity, OCI, validator and health functions; never its publish-all preflight. |
| Story 30.2 recovery qualification | historical-reference-only | Vocabulary (published/ambiguous/not-attempted) and handoff; synthetic, no publication credit. |
| Story 30.3 guarded dispatch | current-narrow-pattern | Source proof and protection readback pattern only. |
| Historical compatibility fixes `13f83956d185338ffe614229abc3056c7fcab9d7` / `dc473cb5beeb182b8a3c504b50818508186d60ce` / `578d005c0ab97f4c4c6e1f697b0847d6d80db9e6` | historical-reference-only | Deployed-image checks, two-image evidence support and then-project-presence selection respectively. Project presence is not authority for the tagged published set; use the reviewed AST-only publisher table and explicit filter. |
| Former Story 30.4 Partial-Release Recovery alias | anti-template | Historical identity only; not the current scope. |
| Pre-split Epic 30 umbrella release migration | anti-template | Never import shared CI, publication, cutover, rollback or version-floor deliverables into recovery. |
| Story 30.3 hand-offs | historical-reference-only | Pre-mutation historical validation and failed-byte retention are discharged here; duplicate-success and incident eligibility remain D3/30.6 hand-offs. |
| Story 30.4 hand-offs | current-narrow-pattern | Consume frozen five-image/OCI/health identity; recovery re-probes transport outcomes. No release-path transport-summary or registry-policy qualification is inferred. |
| Story 30.6 cutover | historical-reference-only | Downstream boundary; no cutover, rollback or version floor. |

### Slice Proof

One outcome: evidence-driven, missing-only completion of a partial current release, with separately owned checkpoints for each independently verifiable gate. Declared cross-story edits keep evidence retention (`release.yml`, `pack-release.ps1`, the archiver and the contract), guidance text and pins truthful. No other story's goal is implemented.

### Epic AC Verification

| Epic claim | Class | Command / evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| "Story 30.4 must complete" | behavioral | `sprint-status.yaml:525` | done | confirmed |
| "owner-approved Builds revision must emit qualified immutable evidence sufficient for partial-release recovery" | behavioral | `30-2-qualification/approval.md`; `release.yml:97` | Approved and qualified at `81c88b34`; the release runs `ae77d569` | corrected (D2: owner approved both for recovery) |
| "consumes immutable release evidence" | behavioral | `recover-partial-release.yml`; producer CLI → recovery fixture in PC | Confirmed implementation gap at creation (source rebuild/no retained bytes); now covered by retained-byte current recovery | confirmed |
| "ten-package/five-image set" | quantitative | `tools/release-packages.json`, `tools/release-containers.json` | 10 IDs, 5 repositories | confirmed |
| "Owned paths: the recovery workflow and `complete-partial-release.ps1`" | location | Code Map | Evidence retention needs the declared cross-story edits | corrected |

### Remediation runtime checklist

Category 3 applies to owner-checked deduplication of shared registry, NuGet and GitHub Release state. Required coverage: refuse occupied-different and ambiguous destinations before writes; compare exact owner/source/set identity; immediately recheck before missing-only writes; preserve the immutable plan and progress on partial failure; verify all fifteen members and thirteen assets; and complete a duplicate recovery with zero writes. Executed PC fixtures cover these cases, including a writer during archive materialization, 409 refusal, partial transport/push/upload failures and completed reruns. Server-side exclusion between the terminal probe and copy remains the accountable R2 EC1 registry-policy blocker above; client checks do not prove atomic exclusion. Categories 1/2/4 do not apply: no Dapr workflow registration/child dispatch or migration/rollback state changes. Category 5 is satisfied by the cumulative File List reconciliation below.

### Discovery commands

PC: `python3 -B -m unittest discover -s tests/tooling/publish_containers -p '*_test.py' -v`. PN: the same with `-s tests/tooling/publish_nuget`; BQ: `-s tests/tooling/builds_publication_qualification`. Units are unittest methods counted by `unittest.defaultTestLoader.discover`. RD: `run-with-temp python3 -B -m unittest discover -s tests/tooling/release_dispatch -p '*_test.py' -v`. CA: the same command with `-s tests/tooling/ci_alignment`. CT: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Debug/net11.0/Hexalith.Memories.Cli.Tests.dll -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests` (xUnit cases).

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-11-15 | create-story | Drafted the spec from the investigation; no code changed. | Baseline PC 111, PN 32, BQ 70 unittest methods; CT 69 methods / 141 cases; story +0, external +0. | Matched 1/1: this new spec. |
| 2026-11-15 | dev-story | Implemented retained-byte recovery, gated workflow, package identity, complete plans, missing-only publication and evidence. | PC 130 (+19 recovery); PN 32, BQ 70, CT 141 cases; no external test additions. | Matched 21/21 allowed paths. |
| 2026-11-15 | code-review | Two rounds across three independent layers; logged 29 findings individually, re-derived non-frozen implementation once and applied final local corrections. Registry atomicity remains an accountable external-evidence deferral. | Final inventory PC 149 (+38 from baseline: 37 recovery and 1 producer), PN 32, BQ 70, dispatch 17, alignment 15; CT 141 cases. Final results recorded under Verification. | Matched 21/21 allowed paths, including tracking, runbook and deferred ledger. |
| 2026-11-15 | code-review | Round 3, an independent re-review by Claude Opus 5.5: six layers over the full `b468a8eb..2e5e71ad` diff, unchunked (single invocation; snapshot byte-identical to that range). Raised 1 decision, resolved by Administrator as option (a) and converted to a patch. A concurrent rebase found after triage added 1 more patch: 34 patch action items left open by owner choice, 2 deferred to deferred-work.md, 12 rejected. No code patch applied; only Review Findings, this row, status and two deferred entries were written. Readiness gate before the status sync: `python3 tools/check-story-review-readiness.py --story-key 30-5-partial-release-recovery --changed-files-file <21 story paths>` exited 1, `C4: story declares status 'done' but sprint-status records 'review'`. | Review-patch phase delta +0 in every lane; cumulative story delta from the create baseline; external +0. PC (`python3 -B -m unittest discover -s tests/tooling/publish_containers -p '*_test.py' -v`, unittest methods): 149 → 149, cumulative +38 (+39/−1 vs baseline 111), 149/149 passed. PN (same, `-s tests/tooling/publish_nuget`): 32 → 32, cumulative +0, 32/32 passed with `TERM=dumb` (6 subtests fail in a colour terminal, also at baseline; patch item). BQ: 70 → 70, cumulative +0, passed. release_dispatch: 17 → 17, cumulative +0, passed. ci_alignment: 15 → 15, cumulative +0, passed. CT (isolated `dotnet build … --artifacts-path "$TMPDIR/build" -p:UseHexalithProjectReferences=true -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0 -m:1`, then `DiffEngine_Disabled=true dotnet exec … -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests`, xUnit cases): 141 → 141, cumulative +0, 141/141 passed, 0 warnings/errors. All runs under `run-with-temp` with `~/.dotnet/tools` (pwsh 7.6.2) on PATH. | Matched 21/21 changed paths vs `git diff --name-status b468a8eb..2e5e71ad` (2 A, 19 M); no exclusions. After the concurrent 16:20:58 rebase, the same 21 paths and the byte-identical diff are `2d0acd71..e201f169`. `7a5c8925` (ingestion erasure) and `10e8cbee` (gitlink-only `/pushall` sync, Jérôme Piquot) are outside the story range and not absorbed. |


| 2026-11-15 | code-review | Accounting erratum for R1: the earlier two-round consolidated row is retained as history; R1 identified the non-frozen spec defects before re-derivation. Restored the original create-story row/separator verbatim from 1a70448b7f2f4df6ba7a9c3d79d3fe0bb4c23a24. | No count-changing R1 review patch: PC 130→130, phase +0, cumulative +19; PN 32→32, BQ 70→70, RD 17→17, CA 15→15, CT 141→141 cases, phase/cumulative +0; external +0. Commands: PC/PN/BQ/RD/CA discovery above; CT direct assembly command above. Original run logs provide 130/32/70/17/15 results. | Matched 21/21 story paths against the preserved first-pass patch and the original baseline; original phase-local name-status was not retained. Current canonical cumulative comparison is recorded in the current development row; no historical command run is invented. |
| 2026-11-15 | dev-story | Accounting erratum for revision 1 re-derivation: PC 130→140 added nine recovery methods and one preparation-identity method. The 139-method full run preceded the last interruption fixture; final 28-method recovery rerun passed. These are historical, not current totals. | PC phase +10, cumulative +29; PN 32→32, BQ 70→70, RD 17→17, CA 15→15, CT 141→141 cases: phase/cumulative +0, external +0. Commands: PC/PN/BQ/RD/CA discovery and CT command above. Historical logs retain PC 139/139, recovery 28/28, PN 32, BQ 70, RD 17, CA 15 and CT 141. No 140/140 full-suite pass is claimed. | Matched 21/21 cumulative paths from the preserved revision patch; phase-local name-status not retained. Current canonical comparison below supersedes the former "allowed paths" shorthand. |
| 2026-11-15 | code-review | Accounting erratum for R2 corrections: PC 140→149 added nine recovery methods. Earlier replacement of `test_new_catalog_unit_completes_with_ten_packages_and_domain_service` by its refusal successor is +1/−1, net zero, alongside 38 net new methods by R2. | PC phase +9, cumulative +38 (+39/−1 vs baseline 111); PN 32→32, BQ 70→70, RD 17→17, CA 15→15, CT 141→141 cases: phase/cumulative +0, external +0. Commands: PC/PN/BQ/RD/CA discovery and CT direct assembly above. Retained final logs show 149/32/70/17/15 and CT 141 passes. | Matched 21/21 using `git diff --name-status 2d0acd710c41a201c3b54bde74fb4cdb4b61b454..e201f1694005d5e96f124b11930147bd70e53426` (2 A, 19 M); no exclusions in that story-only range. |
| 2026-11-15 | dev-story | Implemented all 34 R3 local corrections, strengthened executed workflow/producer/incident/identity boundaries, repaired the runbook and accountable prerequisites, and preserved the frozen owner intent. Original baseline_commit remains immutable; review_baseline_commit records its proven byte-identical rebased equivalent for every current cumulative comparison. | PC 149→158 methods, phase +9 (8 recovery, 1 historical), cumulative +47 (+48/−1 vs 111); PN 32→32, BQ 70→70 discoverable, RD 17→17, CA 15→15 methods and CT 141→141 cases, phase/cumulative +0, external +0. Exact discovery commands above: PC 158/158, PN 32/32, CA 15/15; isolated Debug build 0 warnings/errors and CT 141/141. Broad RD 16/17; BQ 60 executed with 3 failures/9 errors after existing pin mismatch; focused RD 16/16 and BQ 48/48 pass. Broad gate blocker recorded below and in deferred-work.md. | Matched 21/21 story paths using `git diff --name-status 2d0acd710c41a201c3b54bde74fb4cdb4b61b454` and `git ls-files --others --exclude-standard`; 6 gitlink paths explicitly excluded below (owner Jérôme Piquot, unrelated /pushall sync). No ingestion changes absorbed. |

| 2026-11-15 | code-review | Completed the three independent workflow layers, recorded all thirteen findings individually, closed eight patch groups, and re-audited every task/matrix row. Retained unverified credential timing, continuous-main and disk-capacity follow-ups with owner/trigger; broad qualification remains blocked by the pre-existing pin mismatch. | PC 158→162 methods, review-patch +4, cumulative +51 (+52/−1 vs create baseline 111): parent 162/162, zero skips; recovery 45→49. PN 32→32, BQ 70→70 discoverable, RD 17→17, CA 15→15 methods and CT 141→141 cases: review-patch/cumulative +0; external +0 in all lanes. Commands are the exact R4 parent commands in Verification: PN 32/32, CA 15/15, CT 141/141; Debug build 0 warnings/errors. RD 16/17 and BQ 60 executed with 3 failures/9 errors; BQ focused 48/48. No broad green claim. | Matched 21/21 cumulative story paths using `git diff --name-status 2d0acd710c41a201c3b54bde74fb4cdb4b61b454` plus `git ls-files --others --exclude-standard`; same story-scoped diff from preserved baseline b468a8eb9dd9779af7cc26137d5bcc7c80d678ad is byte-identical. Six unrelated gitlinks excluded explicitly below, owner Jérôme Piquot. No ingestion paths absorbed. |

| 2026-11-15 | dev-story | Resumed the existing checkpoint without implementation changes; revalidated recovery coverage and reproduced the frozen Builds qualification blocker. Recorded the full PC failure and its passing focused rerun without granting full-suite green credit. | PC 162→162 methods, phase +0, cumulative +51 (+52/−1 vs baseline 111), recovery 49→49: 161/162 passed, 0 skips; registry rerun 1/1. RD 17→17: 16/17 passed; BQ 70→70 discoverable, 60 executed with 3 failures/9 errors. PN 32→32, CA 15→15 and CT 141→141 cases unchanged and not rerun. Phase +0 in every lane, external +0. Exact commands/logs are in Resumed checkpoint verification. | Existing 21/21 cumulative story paths retained against `git diff --name-status 2d0acd710c41a201c3b54bde74fb4cdb4b61b454` and `git ls-files --others --exclude-standard`; six unrelated gitlinks retain the explicit exclusions below. This run updates only this existing story record; all 13 pre-existing modified paths are preserved. |

| 2026-11-15 | dev-story | Applied owner-authorized D4: aligned the current qualification profile and test pin with the existing committed/index/checkout Builds revision. Preserved fail-closed checks, release execution pins, the D2 recovery allowlist and historical captures. | RD 17→17 methods: 17/17 passed; BQ 70→70 methods: 70/70 passed, both zero skips. Phase and cumulative delta +0 in these lanes; PC 162→162 methods (cumulative +51, +52/−1 vs 111): parent 162/162 passed, including recovery 49/49, zero skips; PN 32→32, CA 15→15 and CT 141→141 cases unchanged and not rerun in D4. Phase +0 and external +0 in every lane. Exact commands/logs are in D4 verification. | Matched 22/22 cumulative story paths using `git diff --name-only 2d0acd710c41a201c3b54bde74fb4cdb4b61b454` plus `git ls-files --others --exclude-standard`, excluding the same six unrelated gitlinks below. D4 adds only the qualification profile to the original 21-path File List. |

| 2026-11-15 | code-review | Completed the three R5 layers and all five accepted correction groups, including the diagnosed registry fixture connection-close race. Preserved the owner-authorized D4 boundary and the existing accountable external follow-ups. | PC 162→165 methods, review-patch +3, cumulative +54 (+55/−1 vs create baseline 111); recovery 49→52. Final parent PC 165/165, PN 32→32: 32/32, BQ 70→70: 70/70, RD 17→17: 17/17, CA 15→15: 15/15; 299/299 tooling methods, no skips. CT 141→141 cases retains unchanged-byte prior evidence; no repeat build. Phase/cumulative +0 for other lanes and external +0 throughout. Exact commands/logs are in R5 final parent verification. | Matched 23/23 story paths against git diff --name-status 2d0acd710c41a201c3b54bde74fb4cdb4b61b454 plus git ls-files --others --exclude-standard; the same six unrelated gitlink exclusions remain. The additional registry fixture stays inside the original tooling-test wildcard. |

## File List

- `tools/builds-publication-qualification.json`
- `.github/workflows/recover-partial-release.yml`
- `.github/workflows/release.yml`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-30-5-partial-release-recovery.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `docs/dev/release-runbook.md`
- `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`
- `tests/tooling/builds_publication_qualification/builds_publication_qualification_test.py`
- `tests/tooling/publish_containers/partial_release_completion_test.py`
- `tests/tooling/publish_containers/partial_release_recovery_test.py`
- `tests/tooling/publish_containers/publication_contract_test.py`
- `tests/tooling/publish_containers/publish_containers_test.py`
- `tests/tooling/publish_containers/registry_authorization_test.py`
- `tests/tooling/publish_containers/release_orchestration_test.py`
- `tests/tooling/publish_nuget/publish_nuget_test.py`
- `tools/archive-release-evidence.py`
- `tools/complete-partial-release.ps1`
- `tools/container-publication-contract.py`
- `tools/create-partial-publish-issue.ps1`
- `tools/pack-release.ps1`
- `tools/publish-containers.ps1`
- `tools/publish-release.ps1`


### File List Exclusions

- `references/Hexalith.Builds` — owner: Jérôme Piquot; unrelated gitlink-only sync in 10e8cbee109c6135009da9d3360df395770ad746, unchanged by recovery work.
- `references/Hexalith.EventStore` — owner: Jérôme Piquot; unrelated gitlink-only sync in 10e8cbee109c6135009da9d3360df395770ad746, unchanged by recovery work.
- `references/Hexalith.FrontComposer` — owner: Jérôme Piquot; unrelated gitlink-only sync in 10e8cbee109c6135009da9d3360df395770ad746, unchanged by recovery work.
- `references/Hexalith.McpCli` — owner: Jérôme Piquot; unrelated gitlink-only sync in 10e8cbee109c6135009da9d3360df395770ad746, unchanged by recovery work.
- `references/Hexalith.Platform` — owner: Jérôme Piquot; unrelated gitlink-only sync in 10e8cbee109c6135009da9d3360df395770ad746, unchanged by recovery work.
- `references/Hexalith.Tenants` — owner: Jérôme Piquot; unrelated gitlink-only sync in 10e8cbee109c6135009da9d3360df395770ad746, unchanged by recovery work.

## Implementation Notes

### Review re-derivation requirements (iteration 1)

The first-pass implementation is retained for positive preservation at `../../artifacts/30-5-first-pass.patch`. This is implementation evidence, not another source of requirements. Restore/reuse its working code while re-deriving the fixes below; do not lose the existing 19 recovery fixtures or the previously passing historical, source, helper, health and zero-write checks.

KEEP: the verified offline identity/receipt/file-hash bindings; the approved Builds allowlist and exact helper bytes; retained-byte-only image/package writes; the complete original fifteen-member plan and phase rechecks; immediate rechecks; authenticated full graph comparison; package ZIP-entry comparison; production/live-main/exact-CI gates; historical two/four-image nine-package boundaries; all existing successful refusal and idempotence fixtures; the original 21-file scope plus the D4-authorized qualification profile.

- `.github/workflows/recover-partial-release.yml`: initialize the dispatched SDK before running SDK-backed trusted fixtures and initialize the tagged SDK for current recovery before any NuGet push. Use the existing allowed SDK setup pattern without changing global.json or dependency pins.
- `tools/archive-release-evidence.py`: when building recovery evidence, validate preparation identity, package bytes/metadata and archive-compatibility result/bindings before calling a bundle recoverable. Retain incomplete/invalid preparation with named unrecoverable reasons. If a normal successful evidence packet and receipt exist, retain those exact bytes in the failed-run bundle. Compare real package bytes/metadata in success verification too. Exclude the large recovery bundle/receipt from the separate generic workflow evidence upload.
- `tools/container-publication-contract.py`: verify deployment bytes against the tagged renderer and four frozen hosted mappings before destination writes; validate the tagged renderer input rather than merely searching text. Stage the reviewed archiver if reused, or keep the renderer helper internal. Never rebuild a release member.
- Existing ordinary evidence is an immutable valid Release asset when its exact retained bytes, manifest, every record hash and source/version/set match. Preserve that packet and receipt and complete missing assets. Emit a recovery packet when no ordinary packet already occupies the name; do not overwrite or replace a valid ordinary packet. A recovery packet must include the raw OCI validation and health records/logs referenced by its embedded health/plan/results, with inventory hashes. Keep exactly thirteen assets. The Actions recovery evidence still records the recovery plan/results when the Release retains its ordinary packet.
- Keep the original fifteen-member plan unchanged and record actual attempted/verified/uncertain side effects in separate progress/failure evidence. Reprobe after failed transport/push where possible; preserve the failure and never grant success credit to uncertainty.
- Correct current incident lookup using the existing exact-title convention and sufficient result collection; report ambiguity instead of silently leaving a matching incident open.
- Extend `release_orchestration_test.py` so the real pack-release producer records ten actual package hashes/sizes/bindings and failed identity emission fails preparation. Extend `partial_release_recovery_test.py` with current staged PowerShell planning/publication entry-point fixtures; normal packet and receipt subsets; malformed/comment-only deployment rejection; invalid preparation receipts; success-package hash mismatch; raw packet record tampering; and partial-write failure summaries. These must exercise real producer/entry-point boundaries rather than call a helper in their place.


- Current-set PowerShell mode delegates to the verified Python recovery adapter. Offline identity/bundle verification precedes approved helper loading; all fifteen authenticated destination classifications precede writes. Phase rechecks retain the initial plan instead of replacing evidence of the first write decision.
- Failure bundles include exact pre-publication nupkgs and both OCI/deployment archive bytes, manifests, deployment YAML and available evidence. Missing preparation produces an explicit unrecoverable receipt/reason.
- NuGet identity compares ZIP entries while ignoring repository signing; a push has no duplicate-success flag and final flat-container absence grants no completion credit. Recovery reuses the same immutable thirteen Release assets and closes the incident only after download verification.
- No external publication, registry/NuGet/GitHub setting change, dependency change, Builds gitlink change or release/recovery execution pin change was performed. D4 reconciles only the current qualification profile and its test expectation. NuGet recovery Trusted Publishing remains an owner prerequisite. The recorded repository artifact cap is 30 days despite the requested 90-day retention; expiry refuses.
- Ordinary packet and receipt-only subsets are verified against the exact retained normal packet and preserved. New recovery publication creates an empty draft and uploads the verified packet before its receipt, preventing its own receipt-only interruption state; interruption reruns and fresh-runner zero-write/zero-health reruns pass.

## Spec Change Log

- 2026-11-15, owner-authorized continuation D4: the owner explicitly approved resolving the qualification-profile/gitlink mismatch. Narrowly amended frozen constraints and added D4, its task and the profile File Scope entry. The target is the existing committed Builds revision, without changing the gitlink, recovery allowlist, release execution pins or historical captures.
- 2026-11-15, review iteration 1: BH1/BH2/BH4/BH7/BH10 (also EC1/VG-other1) require non-frozen implementation clarification: SDK setup, ordinary immutable packet preservation, tagged-renderer proof, durable referenced records and truthful partial-failure progress. Added explicit instructions above to avoid normal-asset dead ends, invalid deployment success and lost side-effect evidence. KEEP all verified first-pass core behavior and tests; use the preserved first-pass implementation as reusable working material. Frozen owner intent is unchanged.

## Review Triage Log

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R1 BH1 | medium | bad_spec | Current tooling validation invokes real dotnet msbuild and global.json selects SDK 11.0.100, but the current branch has no setup. Explicit SDK setup must precede trusted fixtures and run for the tag before package push. |
| R1 BH2 | high | bad_spec | The normal publisher and recovery share PACKET_NAME; normal evidence-manifest.json is rejected by validate_recovery_packet. Preserve and verify the retained original packet/receipt rather than replacing assets. |
| R1 BH3 | maybe-false | defer | Receipt-only recovery packets are refused, but concurrent gh release create upload ordering was not established from local CLI implementation. Verify interruption ordering or an isolated actual CLI fixture before claiming this subset is produced. Matching normal receipts are covered by the normal-packet fix. |
| R1 BH4 | high | bad_spec | verify_bundle only searches deployment substrings; the successful fixture itself has four strings rather than renderer YAML. Compare retained bytes with the tagged four-workload renderer before writes. |
| R1 BH5 | medium | patch | archive_recovery_bundle determines recoverable from file existence and ignores failed archive-compatibility/package receipts; the later validate_archives guard prevents writes but the advertised status is false. |
| R1 BH6 | high | patch | Success archiving validates package record shape but never checks prepared nupkg existence/hash/size/metadata, so fabricated identity gets a passing success packet. |
| R1 BH7 | medium | bad_spec | The recovery packet embeds health hashes but omits the validation records they reference. Include hash-bound raw validator and health evidence so the published packet remains inspectable after Actions expiry. |
| R1 BH8 | low | patch | The new recovery bundle lives under the existing artifacts/release/** upload wildcard, duplicating large OCI payloads. Two upload exclusions directly correct this. |
| R1 BH9 | medium | patch | The new current incident search uses broad text and default CLI result limit while filtering exact title only afterwards. An exact title query and explicit result collection avoid missing the matching open incident. |
| R1 BH10 | medium | bad_spec | Failure finally writes the initial classifications, and recover_images outcomes are ignored. A failure after an immutable side effect can leave summary members absent; record progress/reprobes separately from the immutable initial plan. |
| R1 EC1 | high | bad_spec | Confirmed same normal-packet rejection as BH2: a real archive with passing evidence-manifest.json fails the recovery-only format guard. |
| R1 VG1 | medium | patch | Pre-verified mutation removed the package-identity invocation while the real preparation fixture still passed. Assert actual producer identity bytes/hash/size/bindings and failure handling. |
| R1 VG2 | high | patch | Pre-verified mutation routed -Publish to planning while all recovery/historical tests passed. Add current-set staged PowerShell execution covering planning and actual completion. |
| R1 VG-other1 | high | bad_spec | Confirmed same normal-packet rejection as BH2 and EC1 at the shared evidence asset name; ordinary-release packet preservation is required. |


| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R2 BH1 | medium | patch | Recovery renderer needs byte-identical kubectl output, but release initializes a pinned KUBECTL_VERSION and recovery relies on the runner executable before checking it. Reuse the same pin/setup before metadata. |
| R2 BH2 | medium | patch | passing_health ignores required logs; missing retained health-amd64.log is accepted, health is reused, and six packages can be pushed before packet construction fails. Treat incomplete health as needing a fresh health run. |
| R2 BH3 | medium | patch | A NuGet push followed by flat-container 404 gets uncertain=false even though the documented validation window can hide an accepted package. Only positive identity verification clears package-write uncertainty. |
| R2 BH4 | medium | patch | The existing recovery packet is fully validated but its raw health evidence is not restored, so a clean-runner completed rerun needlessly repeats five health processes. Restore its verified evidence before health selection. |
| R2 BH5 | medium | patch | Each existing-asset iteration downloads all thirteen assets again without a pending write. Compute missing names from the validated snapshot and recheck only before actual writes; retain final full verification. |
| R2 BH6 | medium | patch | Recovery-bundle custom directory inputs are accepted but serialized at custom paths that verify_bundle cannot consume. Canonicalize retained artifact paths while reading the configured source locations, or mark unsupported layouts unrecoverable before publication. |
| R2 BH7 | medium | patch | Frozen run attempt is never compared to the failed-run metadata, allowing a stale named artifact to be treated as the failed current attempt. Require matching attempt alongside ID/head/conclusion and cover drift. |
| R2 BH8 | medium | patch | validate_recovery_packet omits Development, lifecycleWritesEnabled and endpoint checks despite trusting old packet health. Apply the complete existing health semantics consistently and test rebinding attempts. |
| R2 BH9 | medium | patch | Recovery packet omits raw frozen/package identities and tagged manifests, so its set hash/helper provenance cannot be recomputed after bundle expiry. Include and validate these already-known raw records. |
| R2 BH10 | low | patch | The supported mode explicitly checks failure conclusion and retained bytes; cancellation/runner loss/timeouts cannot be assumed to execute failure retention. Document these named unsupported/missing-bundle cases without broadening live recovery or changing pins/settings. |
| R2 EC1 | high | patch + defer | Materializing an archive occurs after the last absence check and may take significant time; move/repeat the authenticated recheck immediately before copy and test a writer during materialization. Residual probe-to-write atomicity depends on the already-open registry immutability policy and remains deferred, without live proof. |
| R2 EC2 | high | patch | New authoritative GitHub CLI implementation evidence establishes concurrency=5 and concurrent asset uploads; this settles the previously unverified R1 BH3 claim. Create a draft without assets, upload the packet before its receipt sequentially, then verify and publish; test interruption/rerun at upload boundaries. |
| R2 EC3 | medium | patch | Same demonstrated NuGet validation-window uncertainty defect as BH3; a timeout does not make a following 404 proof of non-publication. |
| R2 VG1 | medium | patch | Pre-verified mutation removed absent-packages GITHUB_OUTPUT emission while all 28 tests passed. Assert output zero/nonzero via the staged planning entry point so image-only recovery avoids login. |
| R2 VG2 | medium | patch | Pre-verified mutation removed historical pre-upload conflict validation while all historical cases passed. Add a conflicting occupied plus missing asset and assert no upload/inventory change. |


### R4 independent workflow review (2026-11-15)

All three layers reviewed the complete 21-path cumulative diff; no layer failed. Each finding was classified before grouping. BH1 is a direct missing fixture-catalog path, not a new dependency pin; BH2/BH3 have demonstrated package-side effects; BH5/BH6 are direct completeness checks on the existing packet validator. Patch work preserves the frozen intent and adds no public surface.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R4 BH1 | high | patch | Fresh checkout has submodules:false and only a .hexalith Builds proof checkout, while real MSBuild fixtures import the root catalog from references/Hexalith.Builds. Reviewer reproduced MSB4019. Make the already-approved catalog available at its existing expected path before fixtures; no pin change. |
| R4 BH2 | medium | patch | A first package remaining invisible after the validation budget causes ten pushes before final refusal. Stop subsequent package writes once that attempted push remains unverified, retaining progress and uncertainty. |
| R4 BH3 | medium | patch | An unresolved package-push attempt plus another 404 in the same bound progress directory admits another push. Consult that retained uncertainty and refuse a duplicate attempt until positive identical readback settles it. |
| R4 BH4 | maybe-false | defer | Sequential per-package 600-second waits can exceed the one-hour temporary key lifetime if several packages become visible near their deadlines; no delayed multi-package credential-expiry execution was supplied. Medium if demonstrated. Owner Jérôme Piquot; consequence no slow-validation credential-budget qualification; reopen trigger controlled elapsed-time/key-expiry evidence or an authorized bounded timing fixture. |
| R4 BH5 | medium | patch | A self-consistently rehashed packet with a fifteen-member unrelated/duplicate plan passes the existing validator because plan bindings and canonical membership are not checked. Compare the plan identity and exact member set with the known retained identities. |
| R4 BH6 | medium | patch | A rehashed validation record can claim a wrong image/platform while retaining correct raw-object hashes. Compare the recorded graph's identity/platform/digest metadata with the already-recomputed graph. |
| R4 BH7 | maybe-false | defer | The last live-main proof precedes source switching and preparation; no advancement-after-switch fixture or continuous-main policy decision was supplied. Existing checks prove exact green dispatch before/after approval and before switching. Owner Jérôme Piquot; consequence no continuous tip-validity claim during later work; reopen trigger owner defines the required terminal boundary and an advance-after-switch fixture measures it. Medium if the stronger invariant is required. |
| R4 BH8 | false | reject | The durable packet already includes raw package identity and its hashes plus all fifteen final identity results; the ten exact nupkgs remain Release assets. The frozen packet obligation specifically requires raw OCI/health records, which are included. No invalid package completion or lost required record was shown; additional push/probe diagnostics would add evidence scope. |
| R4 BH9 | maybe-false | defer | Retained ZIP, bundle extraction and materialized layouts increase peak disk use, but no supported bundle size/free-space or ENOSPC run was supplied. Medium if demonstrated. Owner Jérôme Piquot; consequence no runner-capacity qualification; reopen trigger measured supported-bundle peak footprint on the runner or a controlled capacity failure. |
| R4 BH10 | medium | patch | The source job's protection JSON has no uploader; a source refusal skips recover and its always uploader. Retain generated source evidence with a separate always uploader. |
| R4 EC1 | medium | patch | Same demonstrated source-job evidence loss as BH10; grouped with that root cause after this individual verdict. |
| R4 VG1 | medium | patch | Pre-verified mutation: deleting recovery's branch-policy requirement leaves its executed gate test green. Add absent/null branch-policy negatives with valid reviewers to that test. |
| R4 VG2 | medium | patch | Pre-verified mutation: deleting HistoricalInventory's exact nine-package guard leaves positive inventory and later completion refusal tests green. Exercise substituted/missing/duplicate IDs at the pre-registry gate. |

### R5 D4 continuation review (2026-11-15)

All three workflow layers reviewed the cumulative 22-path story diff using the recorded rebased baseline. Each finding was classified before grouping. Four direct correction groups were implemented: ordinary packet completeness, the recovery-mode default filename, and two demonstrated verification gaps. Final verification additionally exposed and corrected the local registry fixture connection-close race below. No recovery SHA approval, execution pin or remote-setting change is authorized by these corrections.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R5 BH1 | low | reject | A fresh runner can repeat a package push attempt after the earlier run's validation deadline, as reproduced by deleting local progress. The supported classifier explicitly treats flat-container 404 as absent; a duplicate response still refuses without success/Release credit. The runbook directs operators to wait for validation before retrying. This is an extra failed attempt during that exceptional window, with no demonstrated immutable overwrite or false completion; global progress discovery/restoration adds state and trust rules beyond a direct correction. |
| R5 BH2 | low | reject | Carried the existing rejected test-only NuGetBaseUri finding: workflow publication never supplies a custom origin, while fixtures intentionally use one. Same probe/push locations and behavior; no approved production caller with the alleged misbinding was shown. Binding production and test transports would add branches/parameters rather than a direct correction. |
| R5 BH3 | maybe-false | defer (carried) | Carried R4 BH4, same per-package wait and single temporary-login claim with unchanged code. The review's bounded clock/expiry model illustrates the already-recorded credential-budget risk; it does not supply a live credential-lifetime qualification or choose an authorized renewal policy. Existing owner, consequence and trigger remain in deferred-work.md; no duplicate deferral or success credit. |
| R5 BH4 | medium | patch | A self-consistently inventoried ordinary packet with authorization.json removed is accepted by validate_ordinary_packet, although the producer requires that record. Require the complete producer record inventory before preserving an ordinary packet as passing evidence, and exercise missing-record refusals. Existing raw-record equality and recovery health checks remain. |
| R5 BH5 | low | reject | Truncated local progress can fail its initial read before a new completion summary is written. The workflow stops on the failed phase and a new Actions runner starts afresh; malformed progress never authorizes a publication. Atomic checkpoint replacement/recovery would add filesystem state/error branches for this exceptional local diagnostic case, with no demonstrated unsafe write or false completion. |
| R5 BH6 | maybe-false | defer (carried) | Carried R4 BH7: same final main-proof location and same request for a stronger post-switch validity boundary, unchanged code. Existing checks prove the exact green dispatched source at the documented boundaries; owner policy and advance-after-switch proof remain the existing deferred trigger. |
| R5 BH7 | maybe-false | defer (carried) | Carried R4 BH9: same peak bundle disk-capacity claim and unchanged extraction phases. No representative capacity/ENOSPC evidence was supplied. Existing owner, consequence and measurement trigger remain; no duplicate ledger entry. |
| R5 BH8 | false | reject | A non-null policy does not by itself prove a main-only restriction, but the source job independently requires refs/heads/main and exact live-main CI, and recover depends on that job. A restrictive unrelated-branch environment policy denies the job rather than permitting unauthorized publication. The runbook says rules are read back, not that this field alone establishes branch authorization. |
| R5 BH9 | low | reject | A successful incident comment followed by failed closure can yield a duplicate comment on retry; the failure is retained and the immutable member/asset verification remains intact. Zero-write rerun applies after successful completion, when the closed issue is absent from lookup. New incident checkpoints/deduplication would add state/queries for a cosmetic partial-failure notification case. |
| R5 BH10 | low | patch | The new recovery-bundle mode inherits the ordinary packet's default --output filename, so a direct invocation without --output can replace local ordinary evidence. Choose the recovery-specific default for that mode and cover preservation of existing ordinary packet/receipt bytes. Explicit workflow output paths stay valid. |
| R5 EC1 | low | reject | Same demonstrated fresh-run extra-attempt outcome as BH1, assessed individually: an early retry during pending validation fails closed on a duplicate and grants no completion credit. No server-side overwrite or falsely successful recovery was shown. Durable cross-run progress restoration is more than a direct correction for this exceptional retry window. |
| R5 VG1 | medium | patch | Pre-verified regression gap: substituting the saved plan entry for the immediate package probe leaves all 49 recovery tests green. Add a package changing after planning but before pushing, with occupied/ambiguous refusal and newly-identical skip controls, asserting package pushes and retained remote contents. |
| R5 VG2 | medium | patch | Pre-verified broken-verification gap: the existing 302 fixture has no Location, so ordinary urlopen still passes. Supply a followable redirect to a controlled target and assert ambiguous classification, no destination writes, and no target request. |
| R5 VG-other1 | low | reject | Same fresh-run behavior as BH1/EC1, verified independently by the reviewer. The gap concerns an extra refused attempt before NuGet validation becomes observable, not duplicate immutable content or success credit. The documented wait-before-retry procedure applies; global evidence restoration would add new state/trust rules. |
| R5 VFY1 | medium | patch (resolved) | Two full PC runs exposed intermittent cancellation failures in different unchanged registry fixture cases. A private instrumented verifier reproduced HttpIOException(ResponseEnded) before DELETE reached the fake server: the HTTP/1.0 fixture closed sockets without advertising Connection: close. The baseline control failed on probe 3; adding only that header passed 40/40 controls, the registry class 13/13 and 50/50 bounded repetitions, no skips. The six-line fixture override preserves every assertion and leaves the production verifier byte-unchanged. Full parent PC integration is recorded in final verification. |

### Review resolution

All local correction groups from both rounds are implemented and verified in the final suites. R1 spec defects were re-derived under the non-frozen clarification; R1 patch groups and R2 patch groups are closed. R2 EC1's materialization-window recheck is closed; the residual server-side atomicity guarantee remains deferred to authoritative registry policy evidence (owner Jérôme Piquot). The prior R1 BH3 uncertainty is settled: [GitHub CLI uses concurrent uploads](https://github.com/cli/cli/blob/trunk/pkg/cmd/release/shared/upload.go); recovery now creates an empty draft and uploads its packet before its receipt, with interruption/rerun fixtures. Earlier verdict rows are preserved as review history.

## Design Notes

- Retain, don't rebuild: SDK container builds are not reproducible. A rebuilt member would not match the `archive-compatibility.json` index digests or package hashes, so "exact" could not be proven. Retained bytes keep `--preserve-digests` identity.
- Present NuGet identity: repository signing rewrites the zip. Compare every retained entry byte for byte and allow only an added `.signature.p7s`.
- A recovered Release keeps the normal 13 asset names. Preserve an already-uploaded, verified ordinary packet and its receipt from the retained bundle. Otherwise its new evidence packet is `artifactKind: partial-release-recovery`, embeds the bundle manifest, plan, results and referenced records, and binds the same `setSha256`. Recovery Actions evidence always retains the completion plan/results.
- Only failures after this change have a bundle. An earlier failed current tag refuses with a named blocker.

## Verification

### R5 final parent verification (current, 2026-11-15)

The final local artifact passes **299/299 tooling methods**, with **zero skips**: PC **165/165** (including all **52 recovery methods**, 306.219 seconds), PN **32/32**, BQ **70/70**, RD **17/17**, and CA **15/15**. The final PC command was `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_containers -p '*_test.py' -v`; log: `artifacts/partial-release-r5-final-containers.log`. The four other lanes ran sequentially within one `run-with-temp` job using `python3 -B -m unittest discover -s tests/tooling/<lane> -p '*_test.py' -v`, with `<lane>` = `publish_nuget`, `builds_publication_qualification`, `release_dispatch`, `ci_alignment`; logs: `artifacts/partial-release-r5-<lane>.log`. The initial R5 PC 164/165 failure remains recorded in `artifacts/partial-release-r5-publish_containers.log`; it is superseded by the final green full run after the demonstrated fixture correction.

All four R5 review correction groups are closed: the ordinary producer/consumer share the complete required inventory (129 independently omitted records exercised), the recovery CLI default preserves ordinary packet/receipt bytes, a package changing after planning refuses or skips at the push boundary, and a genuinely followable redirect remains ambiguous with zero target requests or destination writes. Six focused methods passed in `artifacts/partial-release-review-fixes-focused.log`. The additional registry fixture correction advertises HTTP/1.0 connection closure explicitly: the baseline control failed on probe 3, while the corrected control passed 40/40, the registry class 13/13 and bounded formerly-failing cases 50/50, all zero skips. Diagnostic/control/focused/repetition logs are `artifacts/partial-release-registry-{diagnosis,connection-control,focused,repeated}.log`. The production verifier and every existing authorization/cleanup/redaction assertion are unchanged.

All three independent review layers completed. Fifteen findings, including the verification follow-up, are individually recorded: five direct patch groups closed, seven rejected, three existing unverified follow-ups carried without duplicate ledger entries. All eight frozen matrix rows have executed passing coverage in the final PC log. Cumulative scope is 23 story paths, including the D4 profile and the permitted registry fixture path, with the six pre-existing gitlink exclusions retained. The original and recorded rebased baselines still produce byte-identical story-scoped diffs. D1–D3, the edge-case matrix, Builds gitlinks, execution pins and recovery-approved SHA list remain unchanged; the frozen edits are solely the owner-authorized D4 exception.

The unchanged C# inventory retains its previous 141/141 cases and isolated Debug build with zero warnings/errors; those were not repeated for Python/JSON-only continuation changes. Implementation and local review are complete. Exact-source push CI, D1 Trusted Publishing, real signing compatibility and registry atomicity retain their existing owner/evidence requirements and receive no live qualification credit. Story and sprint are both done to satisfy repository C4 status agreement; the generated workflow's done/review pair would fail that authoritative repository gate. No settings change, publication or dependency/gitlink change occurred.

Final record gates passed: `run-with-temp python3 -B tools/check-story-file-scope.py --story-key spec-30-5-partial-release-recovery --changed-files-file artifacts/30-5-r5-changed-files.txt`, `run-with-temp python3 -B tools/check-story-slice-scope.py --story-key 30-5-partial-release-recovery --require-record`, `run-with-temp python3 -B tools/check-story-review-readiness.py --story-key 30-5-partial-release-recovery --changed-files-file artifacts/30-5-r5-changed-files.txt`, `run-with-temp actionlint .github/workflows/recover-partial-release.yml .github/workflows/release.yml`, Python AST/line-ending checks and `git diff --check`. The done-state C6 check required explicit consequence/reopen-trigger labels on the existing registry deferral; its owner, evidence and open disposition are unchanged.

### D4 qualification reconciliation (prior phase, 2026-11-15)

Owner-authorized D4 aligned only `tools/builds-publication-qualification.json` and the current qualification test's `PINNED_SHA` with existing committed/index/checkout Builds `e2bbbd0893f586e4d447ef8358ff747ea3d34435`. Full release dispatch passed **17/17 methods** (0.342 seconds) and full Builds publication qualification passed **70/70 methods** (28.896 seconds), both with **zero skips**. Commands: `run-with-temp python3 -B -m unittest discover -s tests/tooling/release_dispatch -p '*_test.py' -v` and `run-with-temp python3 -B -m unittest discover -s tests/tooling/builds_publication_qualification -p '*_test.py' -v`. Useful logs are `artifacts/partial-release-d4-dispatch.log` and `artifacts/partial-release-d4-builds.log`.

The complete BQ run executed malformed profile, staged gitlink, checkout and helper/reference hash drift refusals, plus immutable historical capture/hash checks. No guard was weakened and no historical evidence changed. The Builds gitlink, release execution pins and D2 recovery-approved SHA list are unchanged. Local synthetic success resolves the identity mismatch; exact-source push CI and live authorization/evidence remain outstanding and receive no credit. The deferred-work entry retains its remaining CI trigger. No publication, settings change, staging, commit or push occurred.

D4 added no tests and changed no recovery code. The parent reran full PC discovery after D4: **162/162 methods passed**, including all **49 recovery methods**, zero skips (362.226 seconds). Exact command: `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_containers -p '*_test.py' -v`; log: `artifacts/partial-release-d4-containers.log`. The earlier 161/162 run and passing focused rerun remain preserved as historical observations, without a root-cause claim. PN, CA, the isolated Debug build and CT retain their unchanged-byte prior verification. The parent also verified the profile, committed/index gitlink, checkout and helper/reference hashes agree, and all eight executed helper/reference files are byte-identical between the old and reconciled qualification revisions. Every frozen matrix row has an executed passing test in the fresh PC run. Story/sprint remain in-progress for the parent review workflow.

### Resumed checkpoint verification (2026-11-15)

Resumed at HEAD `1306a0f84cf78160a192be6bc341798fe32427d4`; implementation and recovery-approved SHAs are unchanged. The fresh PC discovery executed 162 methods with **161 passing, 1 failure and no skips**; all **49 recovery methods passed**. The unchanged `RegistryAuthorizationTests.test_standard_unauthorized_basic_challenge_is_accepted` failed upload-session cancellation for `memories-mcp`, then passed its exact focused rerun (1/1). The initial full run remains non-green; the focused pass does not replace it or establish a root cause. Logs: `artifacts/partial-release-resume-containers.log` and `artifacts/partial-release-resume-registry-recheck.log`.

Full RD again passed **16/17**; full BQ executed **60 methods with 3 failures/9 errors** (70 discoverable). Both reproduce the committed/index Builds gitlink `e2bbbd0893f586e4d447ef8358ff747ea3d34435` versus profile `73e60af8a1fcdf3f06726d5d1b6e1199cce778ee` mismatch. Exact commands: `run-with-temp python3 -B -m unittest discover -s tests/tooling/<lane> -p '*_test.py' -v`, with `<lane>` = `publish_containers`, `release_dispatch`, `builds_publication_qualification`. Focused registry command: `run-with-temp env PYTHONPATH=tests/tooling/publish_containers python3 -B -m unittest registry_authorization_test.RegistryAuthorizationTests.test_standard_unauthorized_basic_challenge_is_accepted -v`. Additional logs: `artifacts/partial-release-resume-dispatch.log`, `artifacts/partial-release-resume-builds.log`.

No code was changed or broad gate weakened. PN, CA, the isolated Debug build and CT were not repeated; their unchanged-byte results remain the prior checkpoint evidence below. The existing accountable Builds blocker still applies; story and sprint remain **in-progress** pending an explicit owner scope decision. No publication, settings change, staging, commit or push occurred.

Parent record checks passed with `artifacts/30-5-resume-changed-files.txt`: `run-with-temp python3 -B tools/check-story-file-scope.py --story-key spec-30-5-partial-release-recovery --changed-files-file artifacts/30-5-resume-changed-files.txt`, `run-with-temp python3 -B tools/check-story-slice-scope.py --story-key 30-5-partial-release-recovery --require-record`, `run-with-temp python3 -B tools/check-story-review-readiness.py --story-key 30-5-partial-release-recovery --changed-files-file artifacts/30-5-resume-changed-files.txt` and `git diff --check`. The parent also confirmed all eight frozen matrix rows have executed passing tests in the fresh PC log, all 21 story paths reconcile with the six existing gitlink exclusions, both recorded baselines produce byte-identical story diffs, and frozen owner intent matches HEAD. These checks do not replace the failed broad gates.

### R4 final parent verification (prior checkpoint, 2026-11-15)

All local R3 corrections and eight R4 patch groups are implemented. Parent verification after the review patches passed PC **162/162 methods** (including all **49 recovery methods**), PN **32/32 methods**, CA **15/15 methods**, and CT **141/141 xUnit cases**, with no skips. The isolated Debug/source build completed with **0 warnings and 0 errors**. The BQ fallback passed **48/48 methods**. Actionlint, Python AST/PowerShell parsing, CRLF preservation and whitespace checks passed. Every disposable job used `run-with-temp`; useful parent logs remain outside scratch under `artifacts/partial-release-parent-*.log`.

Broad blockers are unchanged and independently reproduced by the parent: RD **16/17**; BQ **60 methods executed, 3 failures/9 errors** (70 discoverable). The committed Builds gitlink e2bbbd0893f586e4d447ef8358ff747ea3d34435 differs from qualification profile 73e60af8a1fcdf3f06726d5d1b6e1199cce778ee. Exact broad commands: `run-with-temp python3 -B -m unittest discover -s tests/tooling/release_dispatch -p '*_test.py' -v` and `run-with-temp python3 -B -m unittest discover -s tests/tooling/builds_publication_qualification -p '*_test.py' -v`. Owner Jérôme Piquot / workspace-release maintainer; consequence broad qualification and story completion remain blocked; reopen trigger explicitly authorized identity reconciliation followed by both full commands and exact-source push CI passing. Frozen intent forbids changing dependency/Builds pins, so neither was changed. The workflow stops at this verification blocker; story and sprint status remain **in-progress**, with no completion or publication claim.

Other exact parent tooling commands use `run-with-temp python3 -B -m unittest discover -s tests/tooling/<lane> -p '*_test.py' -v`, with `<lane>` = `publish_containers`, `publish_nuget` and `ci_alignment`. The BQ fallback command is `run-with-temp env PYTHONPATH=tests/tooling/builds_publication_qualification python3 -B -m unittest builds_publication_qualification_test.CommittedEvidenceTests builds_publication_qualification_test.DocumentTests builds_publication_qualification_test.FailClosedRunTests builds_publication_qualification_test.PinVerificationTests builds_publication_qualification_test.ProfileTests builds_publication_qualification_test.ReleaseSetTests builds_publication_qualification_test.SeamTests -v`. CT uses the already-recorded isolated Debug build/direct-assembly command below. Source-job evidence retention, temporary approved-catalog setup/cleanup, first-package validation timeout, uncertain-progress retry refusal, packet plan/OCI metadata drift, missing/null branch policies and invalid historical package sets all have executed passing coverage.

The parent audited the cumulative 21-path diff, verified every task and all eight frozen matrix rows against executed passing tests, and compared the frozen block to HEAD byte for byte. Original and rebased baselines produce byte-identical diffs for those 21 paths. R4 triage records all thirteen findings individually: the eight patch groups are closed; BH4/BH7/BH9 remain accountable unverified follow-ups and BH8 is rejected on the existing durable identity/result coverage. No live release, settings change, dependency change, staging, commit or push occurred.

Final record gates: `python3 tools/check-story-review-readiness.py --story-key 30-5-partial-release-recovery --changed-files-file artifacts/30-5-r3-changed-files.txt` — `Story review readiness validation passed.` File scope with `--story-key spec-30-5-partial-release-recovery` and that same changed-files file, slice scope with `--story-key 30-5-partial-release-recovery --require-record`, and `git diff --check` pass. These record/scope checks do not replace the blocked broad qualification.

### R3 correction verification (historical; superseded by R4, 2026-11-15)

PC 158/158 methods, PN 32/32, CA 15/15 passed with zero skips. The isolated Debug build passed with zero warnings/errors and CT passed 141/141 cases, no skips. PC includes all 45 recovery methods. The forced-colour terminal regression and actual-tag AST inventory probes also passed. Each disposable verification ran under `run-with-temp`; useful logs live outside scratch at `artifacts/partial-release-patch-*.log` as supplemental local evidence. The tracked tests and exact commands, not those ignored exports, are the reproducible checkpoint authority.

Broad validation blocker: the full RD command above reports 16/17 and the full BQ discovery reports 60 executed tests with 3 failures/9 errors (70 methods discoverable; prerequisite setup prevents ten executions). The existing committed Builds gitlink is e2bbbd0893f586e4d447ef8358ff747ea3d34435, while the qualification profile declares 73e60af8a1fcdf3f06726d5d1b6e1199cce778ee. Owner Jérôme Piquot / workspace-release maintainer; consequence: no broad qualification or completion credit; reopen trigger: explicitly authorized pin reconciliation, both full discovery commands passing and exact-source push CI. No pin changed. Focused unaffected fallback classes passed BQ 48/48 and RD 16/16; they do not replace the blocked broad gate. See deferred-work.md for the accountable record.

Current cumulative comparisons use review_baseline_commit 2d0acd710c41a201c3b54bde74fb4cdb4b61b454, the byte-identical rebased equivalent of original baseline_commit b468a8eb9dd9779af7cc26137d5bcc7c80d678ad. The workflow forbids replacing an existing baseline_commit, so it remains preserved. The six later gitlink-sync paths have explicit File List exclusions. No baseline..HEAD gate should use the displaced original revision without this recorded mapping.

R3 resolution: historical derivation/filter, step-scoped secrets, workflow-only phase execution, real producer→failed bundle→workflow download→recovery, named gates, consumer-side identity drift, incident close/ambiguity/limit behavior, exact flat-container paths, rendered version/run guidance, NuGet read-only validation waiting, run-attempt warnings, large-bundle upload exclusions, Latest preservation, failed-source kubectl pin, ordering guards, source timeout, unobservable draft refusal, runbook/deferred ledger, phase accounting, durable checkpoint authority, context classification, runtime checklist and ANSI-safe assertions are corrected. Frozen owner intent is unchanged. D1, real signing compatibility, registry atomicity, planning drift and D3 follow-ups remain explicitly external/deferred; none grants live credit.

Implementation evidence (2026-11-15; offline fixtures only):

Historical R2 result (superseded by R3 below): PC 149/149, PN 32/32, BQ 70/70, release_dispatch 17/17 and ci_alignment 15/15 passed (283 tooling methods total). The CI inventory passed 141/141 cases, with no skips or failures. All 37 recovery fixtures ran in the full PC discovery and passed. Two independent three-layer review rounds are complete; local findings are corrected and the registry-policy atomicity evidence remains explicitly deferred.

Historical R2 parent verification used `run-with-temp` for every disposable job, with logs saved outside scratch under `artifacts/partial-release-final-*.log`. Required tooling lanes are PC, PN, BQ, release_dispatch and ci_alignment, each with `python3 -B -m unittest discover -s tests/tooling/<lane> -p '*_test.py' -v`. The final Debug build command is `dotnet build tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj --configuration Debug --artifacts-path "$TMPDIR/build" -p:UseHexalithProjectReferences=true -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0 -m:1`, followed within the same disposable job by `DiffEngine_Disabled=true dotnet exec "$TMPDIR/build/bin/Hexalith.Memories.Cli.Tests/debug/Hexalith.Memories.Cli.Tests.dll" -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests`. Build passed with zero warnings/errors; all 141 cases passed with no skips. Actionlint, Python AST/PowerShell parsing, file/slice scope and whitespace checks passed. Frozen owner intent was compared to HEAD and is unchanged.


Historical revision 1 superseded the first-pass totals below; it is not the current result: full PC discovery passed 139/139 before the last partial-upload test; the revision-1 recovery rerun passed 28/28 and its PC inventory was 140 (baseline 111 + 19 first-pass recovery + 9 revision recovery + 1 preparation test). PN 32/32, BQ 70/70, dispatch 17/17, ci_alignment 15/15; isolated Debug build zero warnings/errors and CI inventory 141/141. Actionlint, Python/PowerShell parsers, file/slice scope and whitespace checks passed. Logs: `artifacts/partial-release-revision-*.log`. Original first-pass totals follow as historical evidence.


- `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_containers -p '*_test.py'` — 130/130 methods passed (baseline 111 + story 19). The final recovery-specific rerun after plan-retention hardening is recorded in `artifacts/partial-release-recovery-tests.log`; the full suite log is `artifacts/partial-release-containers-tests.log`.
- `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_nuget -p '*_test.py'` — 32/32 passed; Builds publication qualification 70/70, release_dispatch 17/17 and ci_alignment 15/15 passed with the same discovery pattern. Logs: `artifacts/partial-release-{nuget,builds,dispatch,ci-alignment}-tests.log`. No skips.
- `run-with-temp bash -c 'dotnet build tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj --artifacts-path "$TMPDIR/build" -p:UseHexalithProjectReferences=true ...; DiffEngine_Disabled=true dotnet exec "$TMPDIR/build/bin/Hexalith.Memories.Cli.Tests/debug/Hexalith.Memories.Cli.Tests.dll" -class Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests ...'` — isolated Debug build succeeded with 0 warnings/errors; inventory 141/141 cases passed, no skips. Exact output: `artifacts/partial-release-dotnet-build.log`, `artifacts/partial-release-ci-inventory-tests.log`.
- `actionlint .github/workflows/recover-partial-release.yml .github/workflows/release.yml`, Python AST parsing and PowerShell parser checks — passed.
- Slice-scope with `--story-key 30-5-partial-release-recovery --require-record` passed. File scope requires `--story-key spec-30-5-partial-release-recovery`; the originally listed unprefixed command reports `Story artifact not found: .../30-5-partial-release-recovery.md`. The prefixed command passes all 21 changed files. `git diff --check` passed.
- The earlier ignored fixture export is superseded and is not durable checkpoint evidence. Regenerate a current identity-complete bundle/receipt/packet via `test_failed_publish_producer_cli_workflow_download_and_recovery_complete_retained_bytes` in the tracked PC suite; it exercises the real producer/download/consumer boundaries. No live NuGet, registry, approval or Trusted Publishing proof is supplied. The optional real-boundary download comparison was not performed.


**Commands:**
- PC, PN, BQ (Discovery commands) -- expected: all pass; any skip is named and gets no credit.
- `python3 -B -m unittest discover -s tests/tooling/release_dispatch -p '*_test.py'` and `-s tests/tooling/ci_alignment` -- expected: unchanged passes.
- `dotnet build tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj`, then CT -- expected: all cases pass.
- `python3 tools/check-story-file-scope.py --story-key spec-30-5-partial-release-recovery --changed-files-file <diff list>`; `python3 tools/check-story-slice-scope.py --story-key 30-5-partial-release-recovery --require-record`; `git diff --check` -- expected: exit 0.

**Manual checks:**
- Read-only real-boundary check (if authorized): for one v4.0.0 package, compare the GitHub Release asset with the bytes nuget.org serves, using the entry rule.

## Original planning acceptance criteria

**Given** a publish run that fails after some images are pushed,
**When** recovery is authorized,
**Then** `.github/workflows/recover-partial-release.yml` consumes immutable release evidence, proves the exact source/version/inventory, skips already-published members, and publishes only the missing members of the ten-package/five-image set
**And** recovery never overwrites, retags, or silently treats an ambiguous destination response as success.

**Implementation evidence:** The story file must carry a checkpoint table in which every row has an accountable owner, an exact evidence command or artifact, a review state, and a completion state. Required rows: an exercised partial-failure scenario; the source/version/inventory proof; the skip-already-published result; and a negative proof that an ambiguous destination response fails rather than passes.

**Owned paths:** `.github/workflows/recover-partial-release.yml`, `tools/complete-partial-release.ps1`.

**Dated correction (2026-11-15, Story 30.6; F6):** The final Story 30.5 File Scope is authoritative for delivered ownership: twenty implementation/test/doc paths plus the spec, sprint status and deferred-work ledger, and six root submodule gitlinks (twenty-nine File List entries) [corrected 2026-11-16 by Story 30.6 code review: the note first read "nineteen ... (twenty-one changed files)"; `spec-30-5-partial-release-recovery.md` File List is authoritative]. It includes retained-byte capture/validation, caller failure retention, recovery tooling, Python and C# fixtures and the runbook, beyond the two original paths above.


**Checkpoint evidence:** All artifacts below are planned; no gate has passed. Each independently verifiable gate has its own row.

| Checkpoint | Owner | Evidence command or artifact | Review state | Completion state |
| --- | --- | --- | --- | --- |
| Exercised partial failure | Platform Operations | Intentionally partial-release fixture and captured evidence | pending | not complete |
| Source/version/inventory proof | Memories Maintainer | Immutable recovery identity and drift fixtures | pending | not complete |
| Already-published members skipped | Memories Maintainer | Skip-existing recovery fixture result | pending | not complete |
| Missing members published once | Memories Maintainer | Complete-set recovery end-state fixture | pending | not complete |
| Ambiguous destination refusal | Memories Maintainer | Ambiguous response negative fixture | pending | not complete |
