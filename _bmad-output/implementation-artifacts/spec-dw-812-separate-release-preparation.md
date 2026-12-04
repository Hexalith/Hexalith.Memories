---
title: 'DW-812: Separate release preparation from the credentialed publisher runner'
type: 'refactor'
created: '2026-12-04'
status: 'in-progress'
baseline_commit: 'df7ba4825a74577587345db577bf92b3fef8b475'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
  - '{project-root}/AGENTS.md'
  - '{project-root}/references/Hexalith.AI.Tools/hexalith-llm-instructions.md'
  - '{project-root}/references/Hexalith.AI.Tools/hexalith-git-instructions.md'
  - '{project-root}/references/Hexalith.Builds/AGENTS.md'
  - '{project-root}/references/Hexalith.Builds/DEVELOPMENT.md'
  - '{project-root}/references/Hexalith.CiCd/AGENTS.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Memories prepares packages and OCI images on the same runner that holds publishing authority. Builds accepts those bytes but rejects extra archive members.

**Decision (2026-12-04):** Build once on a read-only runner. Leave the package/OCI archive unchanged and upload one authenticated companion containing only `hexalith-memories-production.yaml`. Keep the post-failure receipt separate and bind it to both original artifacts. No new signing service or generic attachment format.

## Boundaries & Constraints

Verify both artifact IDs and raw SHA-256 digests against the expected repository, producer workflow, run and attempt, source SHA and version. Check inventories against pinned release inputs. Keep exact-source CI, fresh-main and destination checks, serialization, the deny-only publication switch, protected approval and scoped NuGet Trusted Publishing.

Preparation gets no publish credentials or publish OIDC. The publisher runs only pinned shared code and treats files as data. No archive-format change, rebuild during recovery, parallel publishing path, environment change or cutover.

## I/O & Edge-Case Matrix

| Given | When | Then |
| --- | --- | --- |
| Both artifacts from the expected producer | The verifier checks the pair | Accept ten packages, five two-platform OCI images and the exact four-workload deployment. Its image references must match the release inventory |
| A missing, extra, expired, wrong-run or wrong-digest input | The verifier checks the pair | Refuse before exposing files, draft creation, publication or token exchange |
| An eligible failed run and its failure receipt | Recovery checks the recorded pair | Use only the original verified bytes. Never rebuild or substitute either artifact |

</frozen-after-approval>

## Code Map

- Memories `.github/workflows/release.yml`, `.releaserc.json` and `tools/release-{packages,containers}.json` define the current protected runner and inventories. `.github/workflows/recover-partial-release.yml` defines retained-byte recovery.
- Builds `Github/lib/release_build.py`, `Github/lib/release_draft.py` and `Github/publish/action.yml` are the shared seams. The separate `split-publication-v1` mode is package-only.
- CiCd `templates/.github/workflows/release.yml.j2` currently passes one artifact identity. Paths are relative to their owning repositories.

## Tasks & Acceptance

- [x] Builds `Github/lib/release_build.py`, `Github/lib/release_draft.py` and `Github/publish/action.yml` — create and verify the companion, carry the verified pair to the publisher, and bind recovery to both artifact identities. Test wrong-run, wrong-digest and invalid member refusals in `Github/lib/tests/test_release_build.py` and `Github/lib/tests/test_release_draft.py`.
- [ ] CiCd `templates/.github/workflows/release.yml.j2` — prepare a non-publishing candidate using the shared contract. Verify the approval and identity mapping, refusal before writes or token exchange, and recovery without rebuilding. Leave the legacy workflows unchanged during qualification.
- Given a read-only build and a fresh protected publisher that runs only pinned shared code, when a non-publishing hosted rehearsal runs, then it proves the matrix and demonstrates that preparation cannot publish. Hosted execution and cutover follow the respective owners' approval. [CiCd issue #16](https://github.com/Hexalith/Hexalith.CiCd/issues/16).

## Implementation Notes

- Local candidate only. No remote operations, dispatch, issue updates, release/adoption/config changes, Git staging, commits, pushes, or dependency updates. Do not initialize nested submodules. Leave the unrelated DW-787 work intact. Use the existing root-declared Builds and CiCd checkouts, from their respective owning repositories.
- Do not feed unreleased Builds inputs to the delivered module template. Exercise the CiCd non-publishing candidate offline and record any hosted or released-pin gate that cannot yet run. Leave any unproven acceptance open.

- Builds working-tree candidate on `fa2ee2f2b4cb4eefa64f240882b6bdec83689c7c` adds the deployment-only companion without changing primary archive format. Draft and publisher validate both artifacts before making release writes, and failed-attempt replay binds both original digests through a separate receipt. Matching deployment assets are reusable, conflicting ones fail preflight.
- CiCd working-tree candidate on `a43085ae85939e4e3cf92f6d1838e5fe77a03507` is the [non-delivered rehearsal proposal](../../references/Hexalith.CiCd/docs/proposals/memories-release-companion/README.md). It uses the intended shared interfaces without modifying the live module template or delivering an unreleased Builds pin. The two dispatches model an original failed attempt and a separate read-only replay.
- Builds focused verification from its repo root passed 87 cases: `run-with-temp env PYTHONPATH=Github/lib/tests python3 -B -m unittest test_release_draft test_release_build.MemoriesCompanionBuildTests test_release_build.BuildTests.test_executed_build_adapter_frozen_identity_and_digest_handoff test_release_publish test_release_complete`. This covers exact byte exposure, stale or invalid artifact refusal, recoverability from the original pair and the rehearsal controls.
- Independently evaluated the exact Memories source and direct Builds inputs from private `git archive` copies. .NET SDK discovery matched ten packages and five linux/amd64 plus linux/arm64 images. PowerShell with kubectl v1.36.1 rendered version `99.0.987` and the candidate verifier accepted the exact bytes with SHA-256 `3cfaff3284686d68c0ac8d3684565a69fc3f22c63cf8ec7c44b9f08e760fb48f`. This is not a full release build.
- `actionlint` passed on the candidate rendered with the local Builds base SHA as a syntax-only placeholder. Offline checks exercised the candidate's actual handoff and summary steps for original failure, replay, incomplete identity and a missing refusal control, and verified the declared permission and action-input mapping.
- Builds release regression covered 239 tests across two runs. `run-with-temp python3 -B -m unittest discover -s Github/lib/tests -p 'test_release_*.py'` passed 236. Three SDK container cases failed with `MSB4018` and `DirectoryNotFoundException` because a reused worker referenced the baseline run's removed temp directory. All three passed (40.142 seconds) with `run-with-temp env MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 PYTHONPATH=Github/lib/tests python3 -B -m unittest -v test_release_build.BuildTests.test_real_default_rid_and_sdk_normalized_repository_publish_without_extra_restore test_release_build.BuildTests.test_real_multi_project_multi_rid_images_share_one_publisher_instant test_release_build.BuildTests.test_real_sdk_complete_container_graph`. No test or audit was disabled.
- The spec remains in progress. The hosted acceptance criterion is open until Builds releases a reviewed pin and the owners authorize the two-dispatch rehearsal. That run must prove hosted metadata, approval, read-only credentials and full package/OCI preparation. The production environment/NuGet identity mapping and legacy health/evidence parity are still unqualified. No live workflow, Git link, remote repository or publication target changed.

## Spec Change Log

- 2026-12-04 — Completed offline verification of the non-delivered CiCd rehearsal proposal. The rehearsal leaves the real publication switch closed. Builds scopes this exception to the named non-publishing workflow on main and still requires the switch for production preparation, draft and publication.
- Replaying requires a separate dispatch and authenticates the failure receipt and both original artifacts without rebuilding or passing registry credentials. The caller rejects incomplete or duplicate identities and refuses to report the original attempt as a successful rehearsal without both negative controls and the retained receipt.
- The final focused Builds run passed 89 tests with `run-with-temp env PYTHONPATH=Github/lib/tests python3 -B -m unittest test_release_draft test_release_build.MemoriesCompanionBuildTests test_release_build.BuildTests.test_executed_build_adapter_frozen_identity_and_digest_handoff test_release_publish test_release_complete`. Independent offline execution covered the exact CiCd handoff and summary steps and their refusal cases. `actionlint -no-color` passed using the local Builds base SHA as a syntax-only placeholder. The clean baseline probe separately confirmed that the unmodified package/OCI archive accepts the original 15 entries and refuses extra deployment or receipt members before exposure.
- The full Builds release regression passed 241 tests in 277.493 seconds with `run-with-temp env MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 python3 -B -m unittest discover -s Github/lib/tests -p 'test_release_*.py'`.
- Hosted qualification remains open. Builds must release a reviewed pin, then CiCd and the Memories release owner must authorize the two-dispatch rehearsal and confirm the read-only registry credential and protected approval. The production NuGet binding and legacy health/evidence parity are not qualified. The delivered CiCd template and the live Memories workflows remain unchanged.

## Review Triage Log

## Design Notes

- The [completed offline probe](spec-dw-812-prove-shared-release-handoff-parity-gap.md) is historical-reference-only. The target is one isolated, parity-preserving release handoff. No canonical Memories sprint row applies.
- The remediation runtime checklist does not apply. This changes release transport, not domain state cleanup, migration, rollback or Dapr dispatch. A simulated failure receipt demonstrates replay behavior only.

## Verification

### Epic AC Verification

Verified 2026-12-04 against Memories `df7ba4825a74577587345db577bf92b3fef8b475` and Builds `fa2ee2f2b4cb4eefa64f240882b6bdec83689c7c`.

| Review brief claim | Class | Command / evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “keeps prepare and publish on a shared runner” | Behavioral | Read `.releaserc.json` prepare/publish commands and `.github/workflows/release.yml` protected job | Semantic-release invokes both phases there | confirmed |
| “The current shared archive rejects extra members” | Behavioral | `run-with-temp python3 _bmad-output/implementation-artifacts/dw-812-builds-archive-parity.py` | Ten packages and five OCI archives passed unchanged. The rendered deployment and simulated recovery receipt were each refused before exposure | confirmed |

The release workflow, `Github` implementation and verifier files are unchanged between the tested Builds revision and [v6.13.1](https://github.com/Hexalith/Hexalith.Builds/releases/tag/v6.13.1), commit `f484b4f1f0b0c614ceca920e11a34cc46b4f9a51`. The local replay does not qualify hosted behavior. CiCd issue #16 was open without an owner decision when checked.
