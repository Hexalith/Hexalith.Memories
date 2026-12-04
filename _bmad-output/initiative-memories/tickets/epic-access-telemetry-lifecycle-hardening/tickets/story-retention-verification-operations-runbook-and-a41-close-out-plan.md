---
type: "chore"
ticket: 4
title: "Retention Verification, Operations Runbook, and A41 Close-Out"
status: "done"
baseline_revision: "78f875ea47d826ed7abcd8d9641a3400e4c6176d"
v6_key: "27-4-retention-verification-operations-runbook-and-a41-close-out"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/27-4-bootstrap-recovery-result-2026-10-16.md", "_bmad-output/initiative-memories/archive-v6/build-records/27-4-isolated-target-approval-2026-10-16.md", "_bmad-output/initiative-memories/archive-v6/build-records/27-4-owner-approval-and-acceptance-2026-10-12.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-hxp020-packaged-child-loader.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-prerequisite-decision-adoption.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-reliable-telemetry-admission.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-15.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-16.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-17.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-18.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-19.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-20.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-22.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-23.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-24.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-25.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-26.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-strict-predecessor-consumption.md"]
---

# Retention Verification, Operations Runbook, and A41 Close-Out

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The approved isolated-target profile migration already exists in code, but the
current GitHub authority and declared-observation contracts still publish former
PG2 pins. Align those two current contract tables with the approved manifest and
existing consumers, and identify the dated discovery record as historical.
Preserve all runtime code, dated linkage examples, prior approvals and evidence,
Spec 14 live tasks, sprint status, Production and A41 holds. This supporting
one-shot completes only documentation alignment; it grants no target contact,
bootstrap retry, qualification acceptance, Git mutation or story completion.

</frozen-after-approval>

## Implementation Notes

2026-10-16: Read-only investigation found QT1-P selectors already migrated in
the baseline commit. The source-bound D0 discovery collector intentionally
retains the former profile for its completed twelve-query archive. The approved
bootstrap consumed its only attempt before VM launch. A separate private
recovery proposal exists without actual recovery approval; it is not executed
by this documentation slice.

Before development, three independent unittest discovery units reported 12
profile-adoption, 43 GitHub-authority and 25 capture-semantics test cases, with
zero loader errors. The profile-adoption lane already ran 12/12 successfully
in 11.339s; raw log `/tmp/story-27-4-current-profile-investigation.log`.
No new tests are needed for these reversible text corrections. Verify exact
authoritative table rows against current consumer constants, and run the two
affected consumer lanes, including their existing old-profile/target refusals.

The existing owner handoff prohibits Git/sprint mutations during preparation;
it takes precedence over the generic one-shot commit/status actions. Story
27.4 remains in-progress and all six live tasks remain unchecked. No staging,
commit, branch, push or dependency operation is part of this slice.

2026-10-16 development: Corrected only the current profile hash in
`c1-github-authority-contract.md` and the profile identity/hash/context rows in
`c1-observation-pin-inspection-contract.md`; both now link the exact approved
manifest. The D0 archive and dated production-appendix linkage samples remain
historical and byte-identical. No review layer is skipped: this one-shot
configures only Blind Hunter, running in a context-free subagent.

Executed validation (all exits 0, zero failures/errors/skips):

- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_github_authority.py' -v` — 43 tests in 12.585s; `/tmp/story-27-4-authority-contract-alignment.log`.
- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_capture_semantics.py' -v` — 25 tests in 0.488s; `/tmp/story-27-4-observation-contract-alignment.log`.
- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 /tmp/story-27-4-validate-contract-tables.py` — exact unique rows in the named ATX sections match consumer constants and the approved manifest; leaked tool markup absent. The initial scratch checker incorrectly normalized backticks inside row labels and refused its own comparison; correcting that checker, without changing the documents, produced the passing result.

Affected scope documentation: GitHub authority and C1.15 declaration profile/
target labels only. Attached negative evidence from the two executed commands:
`GitHubAuthorityTests.test_scope_cannot_label_historical_or_inexact_profile_workload_hashes_pg2`,
`test_cross_target_tenant_session_profile_workload_and_source_denials_before_dependents`,
`CaptureSemanticTests.test_former_profile_and_target_are_historical_only_even_when_self_consistent`
and `test_each_target_substitution_is_self_consistent_before_pin_refusal` all
pass. They preserve the Story 20.2 denial-before-dependency and Story 24.3
verifier/tenant-marker boundaries. These are offline tests, not live passes.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-16 | create-story | Codex recorded the documentation-only adoption baseline. | Adoption 12 -> 12, authority 43 -> 43, semantics 25 -> 25 test cases; phase/cumulative/external +0; zero loader errors. Exact discovery command is recorded below. | matched 1/1 against 78f875ea47d826ed7abcd8d9641a3400e4c6176d using git diff --name-only 78f875ea47d826ed7abcd8d9641a3400e4c6176d plus git ls-files --others --exclude-standard; only this spec, no exclusions. |
| 2026-10-16 | dev-story | Aligned two current contract tables with the already adopted profile; consumer tests and exact section/table validation pass. | Adoption 12 -> 12, authority 43 -> 43, semantics 25 -> 25 test cases; phase/cumulative/external +0; zero loader errors. Exact discovery command below. | matched 3/3 against 78f875ea47d826ed7abcd8d9641a3400e4c6176d using git diff --name-only 78f875ea47d826ed7abcd8d9641a3400e4c6176d plus git ls-files --others --exclude-standard; no exclusions. |
| 2026-10-16 | code-review | All three Blind Hunter findings triaged and corrected; exact linked grammar and 22 focused command cases pass. No deferred finding. | Adoption 12 -> 12, authority 43 -> 43, semantics 25 -> 25 test cases; command scope mapped at review as 22 -> 22 cases. Each phase/cumulative/external delta +0; zero loader errors. Exact four-scope discovery command in Code Review Record. | matched 4/4 against 78f875ea47d826ed7abcd8d9641a3400e4c6176d using git diff --name-only 78f875ea47d826ed7abcd8d9641a3400e4c6176d plus git ls-files --others --exclude-standard; no exclusions; all other tracked paths unchanged. |

Discovery command (run from the repository root):

```bash
env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 - <<'PY'
import unittest
for directory, pattern in [('tests/tooling/access_telemetry_lifecycle', 'test_pg_onprem_2_adoption.py'), ('tests/tooling/access_telemetry_c1_interchange', 'test_github_authority.py'), ('tests/tooling/access_telemetry_c1_interchange', 'test_capture_semantics.py')]:
    loader = unittest.TestLoader()
    suite = loader.discover(directory, pattern=pattern)
    print(directory, pattern, suite.countTestCases(), 'test cases; loader errors', len(loader.errors))
PY
```

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-26.md`

- `docs/operations/c1-github-authority-contract.md`
- `docs/operations/c1-observation-pin-inspection-contract.md`

- `docs/operations/c1-command-declaration-inspection-contract.md`

## Review Triage Log

| Finding | Verdict | Evidence and disposition |
| :------ | :------ | :----------------------- |
| R1: File List contains only creation artifact. | low; patched | Reviewer read the initial creation snapshot. Development independently added both contract paths and a 3/3 reconciliation before the review returned. Final scope also includes the linked grammar correction, reconciled 4/4. |
| R2: Verification results are not recorded. | low; patched | Reviewer read the initial snapshot. The independently appended development record contains exact commands, measured results and the table comparison. Final review evidence also records the command-grammar lane. |
| R3: Linked command grammar still selects the former context. | low; patched | Confirmed exact SCOPE in its current command section contradicted the consumer and updated pin table. Changed that literal to the current KVM context and dated the supersession; preserved historical archives. No runtime/API change. |

All configured review work is complete. No unresolved or deferred finding remains.

## Code Review Record

2026-10-16: Root checked all three Blind Hunter findings against the current
files and consumer code. The first two referred to the earlier creation snapshot
and were corrected during development; the third required the simple linked
command-document correction. The frozen intent is unchanged. The added grammar
edit is directly necessary for the corrected table's linked API instructions.
The grammar discovery unit is mapped at review: `test_capture_commands.py`
had 22 cases before and after its text-only correction; phase/cumulative/external
+0. Other units remain adoption 12, authority 43 and semantics 25 test cases,
all with zero loader errors. No test, runtime or dependency file changed.

The table-validation script now also extracts the exact grammar section's sole
SCOPE array and compares its context/namespace against the consumer constants.
It passes with exact unique table rows and no leaked tool markup. The checker
is a temporary read-only verification artifact, not a new test or public API.

Read-only recovery inspection: `python3 /tmp/story-27-4-validate-recovery-proposal.py`
passes for the prepared private proposal SHA-256
`50321897837eec8ca816dd5f66ccf370e98045fbc78ac0e9812304efc2292b20`,
commands, ten bound artifacts, retained result/probe/full-read receipts and
retained OS metadata. The pinned LF private manifest and current CRLF repository
copy differ only in line endings; their raw hashes are deliberately distinct.
The initial scratch check selected the repository copy for that private raw pin
and refused; selecting the actual retained artifact corrected the check without
changing either manifest or proposal. Twelve original guest reads remain fixed,
`data.raw` is absent, and recovery status has no actual decision or executable
authority. No OS full reread, target query, disk write or guest launch occurred;
execution still requires fresh full OS/content/resource/ACL/authority checks.
Standing policy and target-profile approvals remain effective; the consumed
bootstrap attempt cannot be replayed.

Final command-grammar evidence:
`env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_capture_commands.py' -v`
— 22 tests in 44.937s, exit 0, zero failures/errors/skips. Raw log:
`/tmp/story-27-4-command-contract-alignment.log`. Named denial evidence:
`CaptureCommandTests.test_wrong_cluster_namespace_selector_projection_and_container_refuse`
and `test_every_argument_including_later_pods_rehashed_substitution_refuses`
pass, preserving target/namespace attribution refusal for the linked grammar.
Across the four separate executed lanes, 102 test cases passed; none was added.

Exact final discovery command (all four units unchanged, zero loader errors):

```bash
env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 - <<'PYDISCOVERY'
import unittest
for directory, pattern in [('tests/tooling/access_telemetry_lifecycle', 'test_pg_onprem_2_adoption.py'), ('tests/tooling/access_telemetry_c1_interchange', 'test_github_authority.py'), ('tests/tooling/access_telemetry_c1_interchange', 'test_capture_semantics.py'), ('tests/tooling/access_telemetry_c1_interchange', 'test_capture_commands.py')]:
    loader = unittest.TestLoader()
    suite = loader.discover(directory, pattern=pattern)
    print(directory, pattern, suite.countTestCases(), 'test cases; loader errors', len(loader.errors))
PYDISCOVERY
```

Root reviewed the complete final documentation diff and the supporting spec.
The exact four-path union matches File List with no exclusions. Markdown CRLF
and `git diff --check` pass. No broader test run is needed: only current prose
literals changed; code, tests, protected history and runtime configuration are
byte-identical to the baseline. The configured review is complete, and the
parent story's sprint/A41/Production holds and six live tasks stay unchanged.

The explicit four-path readiness gate passed in in-progress status with final
line `Story review readiness validation passed.` The one-shot's own completion
records only this reviewed documentation slice; it does not synchronize Story
27.4 to review/done, commit work or reopen the consumed operational budget.

## Original planning acceptance criteria

Acceptance and verification are preserved in the full source record below.

## Prior builds

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-25.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-25.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Spec 24 holds plan/run/status during corroboration; other evidence arrives without acquisition custody.

**Approach:** Acquire private retained files inside approved-plan composition; inspect and corroborate before final readback.

## Boundaries & Constraints

**Always:** Preserve outside approval, fresh withdrawal, explicit UTC `now`, `observe`, owner/PG2/self-review checks and existing contracts. Hold evidence descriptors through inspection, Git and evidence readback; finish owner checks with status last. Enforce canonical private single-link files/ancestors, distinct artifact paths/inodes, 1 MiB per artifact and incremental 32 MiB semantic occurrence accounting including run/both source forms. Control manifests have separate 1 MiB caps. Preserve Git enforcement/deadlines.

**Never:** Contact targets, execute candidate code/collectors, create checkouts or mutate Git/dependencies. Grant no execution, registration, acceptance, simultaneous snapshot or continuing lock. Preserve live tasks, sprint/history, Production and A41; owner policy approval persists.

## I/O & Edge-Case Matrix

| Scenario | Input/state | Behavior |
| --- | --- | --- |
| Valid | Approved files/clean standalone checkout | Frozen corroboration, detached bytes, self-review disclosure |
| Invalid authority | Bad binding, expiry/withdrawal | Refuse before evidence acquisition/Git |
| Invalid evidence | Schema/hash/budget, aliases, unsafe files or foreign scope | Refuse before Git |
| Concurrent change | Drift, withdrawal/cleanup fault | Discard result; close files/children; content-free refusal |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_owner_custody.py`: `_compose_owner_run_files`, current authority/status-last checks and shared artifact identities.
- `tools/access_telemetry_c1_owner_dispatch.py`: reuse `_open_held_file` guards.
- `tools/access_telemetry_c1_owner_c115.py`: reuse `inspect_owner_c115`/budgets.
- `tools/access_telemetry_c1_owner_c115_provenance.py`: reuse `_corroborate_owner_inspection`.

## Tasks & Acceptance

**Execution:**

- [x] `tools/access_telemetry_c1_owner_custody.py`: share artifact identity tracking with the private evidence composition, covering control/evidence aliases without changing public wrappers.
- [x] `tools/access_telemetry_c1_retained_files.py`: extract a private callback seam retaining packet/stream descriptors through callback/readback. Preserve public API/sidecar format.
- [x] `tools/access_telemetry_c1_owner_c115_retained.py`: add `corroborate_owner_c115_retained_files(plan_path, approved_plan_sha256, *, custody_root, repository_root, now)`. Within held owner composition, require plan-bound `evidenceManifestPath`/`evidenceManifestSha256`. Verify manifest digest before following refs. Define closed schema `hexalith.access-telemetry.c1.owner-retained-evidence/v1` of five JSON refs (registry, capture, statement, command contract, role policy) and nineteen complete SourceSnapshot descriptors with file refs replacing byte slots; reuse capture's ordered stream sidecar. Refs bind canonical paths below custody and exact SHA-256. Validate inventory before following paths; bound reads incrementally. Inspect once, corroborate, reread evidence, then complete outer status checks/cleanup. Raise content-free `OwnerC115RetainedFilesError` with bounded `owner-c115-retained-...` codes after cleanup/handlers, without cause/context/partial result.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_retained.py`: reuse private-file/multi-Pod/Git fixtures without importing TestCases directly. Cover matrix, 1/2/3 Pods, identities, budgets, foreign tenant/namespace/session/commit, counted denial order, same-size drift, mid-Git/final withdrawal, held descriptors and cleanup faults.
- [x] `docs/operations/access-telemetry-c1-owner-verification.md`: document schema/layout/API/order/limits, remaining execution/acceptance boundary and later standalone-checkout preparation.

**Acceptance Criteria:**

- Given valid files, when composition succeeds, then acquired bytes feed one inspection and corroboration before evidence readback and status-last finalization.
- Given invalid or drifting inputs, when invoked, then barriers prove ordered refusal and cleanup without data leaks.
- Given existing callers, when regressions run, then behavior/deployed refusal stay compatible.

## Implementation Notes

2026-10-15: Owner chose "approve and stop". Spec approved and ready for development; the frozen intent is locked. Implementation remains pending.

2026-10-15: Development completed the retained-evidence acquisition composition, sharing control/evidence path and inode identities and holding evidence descriptors through the complete inspection, enforced local Git and exact evidence readback. The existing public wrappers and stream sidecar format remain compatible. This completion is limited to Spec 25: its frozen prohibition preserves live tasks, sprint/history, owner policy approval, Production and A41. No workspace Git mutation, dependency update or operational checkout preparation was performed; disposable Git repositories belong only to test fixtures.

## Spec Change Log

## Review Triage Log

| ID / layer | Finding | Verdict | Evidence and disposition |
| --- | --- | --- | --- |
| B1 / blind-hunter | Evidence descriptors close before outer plan/run/status readback. | false | The approved lifetime is explicitly through inspection, Git and evidence readback, followed by status-last owner checks. The evidence stack encloses all those evidence operations; the outer stack retains every control descriptor through its final readback. The successful lifetime test observes every descriptor still open during post-Git evidence reads. No continuing lock or simultaneous snapshot is promised; extending evidence custody through later control reads is not an unmet requirement. |
| B2 / blind-hunter | The runbook's before-read size claim includes outer control files. | low | Confirmed: the unchanged owner reader takes at most 1 MiB plus one overflow-detection byte before JsonSnapshot rejects oversized plan/run/status. The new evidence reader prechecks size, but the runbook states the stronger condition for all artifacts. Route: patch the runbook to distinguish evidence preflight from bounded control reads, preserving existing public behavior. |
| B3 / blind-hunter | Reopened ancestor descriptors can exhaust a 1024-file limit for a 20-Pod capture below byte limits. | low | Independently reproduced with a disposable 20-Pod fixture and RLIMIT_NOFILE=1024: bounded `owner-c115-retained-filesystem-unavailable` before inspection, with descriptor count unchanged after cleanup. This is a resource-availability condition, not acceptance of unsafe evidence. Route: patch the runbook to disclose per-artifact held ancestor costs and the need for sufficient OS descriptor capacity; no automatic limit change or new pooling machinery. |
| B4 / blind-hunter | Packet/stream files receive two readback passes. | low | Confirmed in the private stream seam and outer complete-evidence readback. Both remain bounded and preserve the existing standalone helper's checks; they introduce no incorrect result. Reject: material overhead is unlikely in everyday small captures, and eliminating the overlap while preserving directory-inventory validation adds a private mode/branch or callback machinery. |
| B5 / blind-hunter | The plan's registry digest mismatch is detected after other evidence acquisition. | low | Confirmed: the manifest authenticates registry bytes on acquisition and the one complete owner inspector later checks the plan's registry digest, before all checkout/Git access. Only approved manifest refs inside private custody are read. Reject: conflicting approved bindings are exceptional, no unsafe result or target operation follows, and an earlier duplicate guard adds a branch without changing the required refusal boundary. |
| B6 / blind-hunter | A syntactically valid foreign source commit survives inventory shape validation. | low | Confirmed: complete descriptors are shape/path/digest validated before following refs, and cross-scope semantics are enforced by the complete owner inspector before Git. The executed foreign-source test proves that denial order. Reject: an extra plan-commit branch/parameter duplicates semantic validation for an exceptional invalid manifest; no valid result or outside-custody read occurs. |
| B7 / blind-hunter | Lexically ancestor-related file refs survive inventory shape validation. | low | Confirmed: canonical distinct names can be lexically ancestor-related, then the held regular-file/non-following opener refuses the impossible layout before Git. This grants no additional path or authority and returns no partial result. Reject: this malformed approved layout is unlikely in everyday use; pairwise ancestry/sidecar collision guards add complexity beyond the required canonical/distinct-file checks. |
| B8 / blind-hunter | New evidence lacks focused late ownership/permission mutation tests. | false | The unchanged `_HeldFile.read/revalidate` applies the same uid/gid/mode/nlink and ancestor identity/ctime checks to every new artifact, and the retained tests verify all descriptors survive Git and are read back. Existing `test_replacement_removal_or_rewrite_of_each_file_during_inspection_returns_nothing` and `test_restored_permissions_require_directory_ctime_for_root_and_each_artifact_chain` exercise late privacy failure in that shared guard. No unverified new ownership branch was identified. |
| B9 / blind-hunter | Valid executable and identical source byte forms lack positive retained integration coverage. | low | The new reconstruction transfers SourceSnapshot metadata and bytes, while successful fixtures only exercise 100644 and CRLF/LF pairs. Route: patch a valid executable source case that also uses identical executed/blob bytes in distinct files and verifies metadata and occurrence accounting. |
| E1 / edge-case-hunter | Oversized controls are read before the newly documented pre-read refusal. | low | Same factual mismatch as B2: existing controls use bounded overflow-detecting reads, while new evidence uses size preflight. Route: patch the overbroad documentation, grouped with B2 by the same runbook wording root cause. |
| V1 / verification-gap | Losing 100755 during retained reconstruction survives all 28 tests. | low | Pre-verified regression gap: the reviewer ran the mode-forcing mutation against all retained tests and a separate real executable fixture. Route: patch positive executable-mode acquisition/corroboration coverage; grouped with the executable-mode part of B9. |

All three review layers completed before triage. Surviving patches are documentation corrections/resource disclosure and valid-source-variant verification. No production defect, intent/spec gap or deferred entry remains; all other findings are individually refuted or rejected above under the workflow's low-impact complexity rule.

## Verification

Run unittest discovery/execution in `tests/tooling/access_telemetry_c1_interchange`: `test_owner_c115_retained.py`, then `test_*.py`, with `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0`; require zero failures/errors/skips. Check `git diff --check` and path accounting.

## Dev Agent Record

- Baseline discovery immediately before development: 611 test cases, loader errors 0. Post-development discovery: 639 cases, loader errors 0; phase +28, cumulative +28, external +0. New `test_owner_c115_retained.py` discovery scope: 0 -> 28 cases. Fixture TestCases remain module-qualified and are not rediscovered.
- Focused execution: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115_retained.py'` — 28 tests in 49.720s, `OK`; failures 0, errors 0, skips 0. Log: `/tmp/owner-c115-retained-focused.log`.
- Full affected regression execution: the same command with `-p 'test_*.py'` — 639 tests in 339.984s, `OK`; failures 0, errors 0, skips 0. Log: `/tmp/owner-c115-retained-interchange.log`. Existing pure/current-plan/explicit-anchor/legacy-fixture/deployed-refusal contracts pass.
- The root agent read the baseline-derived unified diff including all untracked files at `/tmp/story27-4-retained-implementation-881_h416.diff` and verified all five execution tasks. Every approved matrix row has passing focused evidence: valid one/two/three-Pod corroboration; authority refusal before evidence acquisition; invalid schema/hash/budget/aliases/privacy/scope before Git; drift/withdrawal/cleanup discarding results after closing held files and children.
- Named cross-tenant/namespace/session/commit denial evidence: `OwnerC115RetainedTests.test_foreign_tenant_namespace_session_and_commit_deny_before_git` and `test_foreign_source_commit_registry_and_owner_materials_deny_before_git` pass in the focused and full commands. Counted barriers deny checkout/Git/process/network/ambient-clock access. These are the new retained-acquisition surface's denial evidence, preserving the Story 20.2 and Story 24.3 boundaries.
- Descriptor/race evidence: `test_all_evidence_descriptors_survive_git_and_readback_with_status_last`, `test_same_size_evidence_drift_discards_computed_result_with_coarse_metadata`, `test_mid_git_and_final_withdrawal_discard_result_and_close_children`, `test_cleanup_faults_normalize_after_closing_every_descriptor`, `test_initial_evidence_substitution_refuses_before_git_and_cleans_files`, `test_git_deadline_and_child_cleanup_faults_close_all_evidence_and_child`, and `test_effective_user_drift_after_git_discards_retained_result` pass. Refusals verify bounded content-free codes, no original cause/context and no partial result.
- Scope: the baseline-derived changed-path union matches the six cumulative File List paths exactly, without exclusions; `git diff --check` exits 0. Python remains LF and Markdown remains CRLF.

## Code Review Record

2026-10-15: All three context-free review layers completed against the full baseline-derived diff, including untracked files. All eleven findings were independently classified before grouping; the verification gap's executable-mode mutation evidence was accepted as pre-verified. Every finding and disposition is retained in Review Triage Log. Three patch groups produced only runbook clarifications and one positive executable/identical-byte-forms test. No runtime changes, unresolved findings, intent/spec gaps or deferred work remain.

- Root final focused verification: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115_retained.py' -v` — 29 tests in 54.761s, `OK`; failures 0, errors 0, skips 0. Complete raw log: `/tmp/story27-4-spec25-focused-final.log`.
- Root final affected regression verification: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*.py' -v` — 640 tests in 343.932s, `OK`; failures 0, errors 0, skips 0. Complete raw log: `/tmp/story27-4-spec25-interchange-final.log`.
- Root matrix execution audit matched every one of the 29 discovered retained-case IDs to its verbose passing output. Every frozen matrix row has executed passing coverage, including the named cross-tenant/namespace/session/commit denials in Dev Agent Record, authority-before-acquisition, schema/hash/budget/privacy refusal before Git, and same-size drift/withdrawal/cleanup discarding computed results. The added `test_committed_executable_and_identical_byte_forms_preserve_metadata_and_occurrences` passes through real local corroboration and verifies all returned source metadata, distinct single-link files and both byte occurrences.
- Root post-patch discovery: 640 interchange test cases, loader errors 0; review phase +1, cumulative +29, external +0. Retained discovery unit 28 -> 29 cases; create baseline 611 + development 28 + review 1 = 640. Evidence command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`.
- Root independently reproduced the descriptor-capacity limitation with a disposable 20-Pod fixture under RLIMIT_NOFILE=1024: bounded `owner-c115-retained-filesystem-unavailable` before inspection; descriptor count unchanged after cleanup. The runbook now explicitly describes resource availability separately from byte caps. Larger/deeper captures need sufficient OS descriptor capacity; no limit is changed automatically.
- Root reread the final patch delta after rewriting `/tmp/story27-4-retained-implementation-881_h416.diff`. Final path union from `git diff --name-only 99431f0fed102ea6ddbae33d28b9da4fc7f215a0` plus `git ls-files --others --exclude-standard` exactly matches the six File List paths, with no exclusions. Frozen intent SHA-256 is unchanged. Python LF, Markdown CRLF and `git diff --check` pass.
- Before review, the explicit six-path readiness gate passed in `in-progress` status with final line `Story review readiness validation passed.` The repository checker does not recognize the workflow's temporary `in-review` status; terminal `done` is checked separately without a bypass. Its terminal C1 skip is covered by the independent six-path audit above.
- Completion applies only to Spec 25. Its approved prohibition on workspace Git and sprint/history mutation takes precedence over the generic workflow's terminal commit/sprint-update actions. No staging, commit, push, branch, dependency update, sprint/history, Production or A41 mutation occurred. Story 27.4 and Spec 14 live qualification, standalone-checkout preparation, registration/gate acceptance and Production activation remain open; A41 remains partially closed. Existing owner policy approval persists.

- The first terminal readiness run could not see development/review ledger rows because pre-existing/inter-row blank lines split the Markdown table. Joining the existing rows without changing their content corrected the formatting; the final readiness result below supersedes that refusal.

- Final readiness gate: `python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-25 --changed-files-file /tmp/story27-4-retained-changed-files.txt` — exit 0; final line `Story review readiness validation passed.` No bypass or checker change. `git diff --check` exits 0.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-15 | create-story | Codex drafted retained-evidence acquisition; implementation awaits approval. | Interchange 611 -> 611 test cases; phase/cumulative/external +0; loader errors 0. Command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. | matched 1/1 against frontmatter baseline using `git diff --name-only HEAD` plus `git ls-files --others --exclude-standard`; only this spec. |
| 2026-10-15 | create-story | Owner approved and stopped; status set to ready-for-dev with frozen intent unchanged. | Interchange 611 -> 611 test cases; phase/cumulative/external +0; loader errors 0. Command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. | matched 1/1 against frontmatter baseline using `git diff --name-only HEAD` plus `git ls-files --others --exclude-standard`; only this spec. |
| 2026-10-15 | dev-story | Added retained-evidence acquisition, shared control/evidence identity checks, private stream callback composition, 28 matrix/denial/race/cleanup cases and schema/API runbook documentation. Focused 28/28 and full interchange 639/639 pass without failures/errors/skips. | Interchange 611 -> 639 test cases; phase +28, cumulative +28, external +0; loader errors 0. New `test_owner_c115_retained.py` scope 0 -> 28 cases. Discovery: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. Execution commands/results are in Dev Agent Record. | matched 6/6 against `99431f0fed102ea6ddbae33d28b9da4fc7f215a0` using `git diff --name-only 99431f0fed102ea6ddbae33d28b9da4fc7f215a0` plus `git ls-files --others --exclude-standard`; no exclusions. `git diff --check` exits 0. |
| 2026-10-15 | code-review | Completed all three review layers and all eleven individual triage rows. Patched size-read wording, documented descriptor capacity and added a valid executable/identical-source-forms regression case. No runtime patch or deferred work. Root matrix audit, focused 29/29 and full interchange 640/640 pass without failures/errors/skips. | Interchange 639 -> 640 test cases; phase +1, cumulative +29, external +0; loader errors 0. Retained discovery scope 28 -> 29 cases. Discovery: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. Final execution commands/results are in Code Review Record. | matched 6/6 against `99431f0fed102ea6ddbae33d28b9da4fc7f215a0` using `git diff --name-only 99431f0fed102ea6ddbae33d28b9da4fc7f215a0` plus `git ls-files --others --exclude-standard`; no exclusions. `git diff --check` clean. |

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-25.md`
- `docs/operations/access-telemetry-c1-owner-verification.md`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_retained.py`
- `tools/access_telemetry_c1_owner_c115_retained.py`
- `tools/access_telemetry_c1_owner_custody.py`
- `tools/access_telemetry_c1_retained_files.py`

2026-10-15: The user explicitly requested a commit after implementation and review. That request authorizes staging and a local commit of this completed slice. This scope records the existing execution tasks and cumulative File List for the commit hook; the frozen implementation intent is unchanged. Earlier no-commit statements describe the completed build phase before this request.

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-25.md`
- `docs/operations/access-telemetry-c1-owner-verification.md`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_retained.py`
- `tools/access_telemetry_c1_owner_c115_retained.py`
- `tools/access_telemetry_c1_owner_custody.py`
- `tools/access_telemetry_c1_retained_files.py`

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-24.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-24.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Current-plan C1.15 inspection and local checkout corroboration are separate APIs. Sequential calls release plan/run/status descriptors before Git and require caller anchors again.

**Approach:** Compose both under held current-plan acquisition; return the existing result after final readback. Spec 14 live tasks remain open.

## Boundaries & Constraints

**Always:** Derive anchors solely from outside-approved plan bytes. Preserve `observe`, explicit UTC `now`, owner/PG2/self-review checks, budgets, detachment and existing public contracts. Hold plan/run/status and ancestor descriptors through corroboration and status-last readback. Reuse the enforced local Git lane, deadlines and clean standalone checkout requirement.

**Never:** Contact targets, run candidate code/collectors, fetch, grant authority or weaken predecessor refusal. No dependency, Git mutation, Production, sprint/history or A41 changes. Claim no complete custody, simultaneous snapshot or continuing lock. Existing owner policy approval persists.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Behavior | Failure Behavior |
| --- | --- | --- | --- |
| Current plan and checkout | Approved files/evidence and clean checkout | Existing frozen corroboration and self-review disclosure | No gate verdict |
| Stale or inconsistent input | Invalid bytes/bindings, withdrawal/expiry or foreign scope | Reject at the existing validation boundary before local Git | Content-free refusal |
| Local or final drift | Unsafe checkout/Git failure or file/withdrawal drift | Discard result; clean up files/children | No partial result or exception detail leak |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_owner_custody.py` — reuse `_compose_owner_run_files` unchanged for held lifetime/readback.
- `tools/access_telemetry_c1_source_provenance.py` — reuse `_corroborate_inspected_sources(..., owner_safety_preflight=True)` unchanged.
- `test_owner_custody.py` and `test_owner_c115_provenance.py` provide private-file/disposable-checkout fixtures; import modules without rediscovering TestCases.

## Tasks & Acceptance

**Execution:**

- [x] `tools/access_telemetry_c1_owner_c115_plan_files.py` — extract a private composition seam invoking an internal callback after full inspection and before held final readback; preserve existing wrapper behavior.
- [x] `tools/access_telemetry_c1_owner_c115_provenance.py` — add `corroborate_owner_c115_sources_from_plan_files` with existing plan-files inputs plus `repository_root`; accept no caller run, anchors, withdrawal or registry digest. Share checked-source corroboration/result construction with the existing API. Return existing frozen `OwnerC115LocalSourceCorroboration` after final cleanup. Add bounded content-free `OwnerC115PlanSourceCorroborationError` (`owner-c115-plan-source-...`), raised without cause/context/partial result after cleanup.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_plan_provenance.py` — cover the matrix, fresh bindings, detachment/budgets, one/two/three Pods, foreign tenant/namespace/session/commit denial, held lifetime, mid-Git/final withdrawal, same-size drift and cleanup faults. Count forbidden calls: invalid containers precede file reads; invalid current files/evidence precede Git; successes allow only the existing bounded local Git lane.
- [x] `docs/operations/access-telemetry-c1-owner-verification.md` — document API/order/limits and remove the obsolete composition gap. This workspace's initialized submodules are unsupported; corroboration needs an existing clean standalone checkout. Creating one remains later preparation.

**Acceptance Criteria:**

- Given valid inputs, when composition succeeds, then exactly one full inspection supplies detached sources to corroboration before final status readback releases the result.
- Given drift or withdrawal during corroboration, when final readback runs, then no result escapes and descriptors/children are cleaned up.
- Given existing callers, when regressions run, then public behavior and deployed refusal remain compatible.

## Implementation Notes

2026-10-15: Owner chose "approve and stop". Spec approved and ready for development; the frozen intent is locked. Implementation remains pending.

2026-10-15: Development added a private checked-inspection continuation within the existing held-file composition and the current-plan local-source API. Existing explicit-anchor corroboration shares the checked-source/result builder; the file-custody and enforced local Git implementations are unchanged. No target operation, dependency update, workspace Git mutation, Production/sprint/history/A41 change or operational standalone-checkout preparation occurred. Disposable repositories are test fixtures only.

## Spec Change Log

## Review Triage Log

| ID / layer | Finding | Verdict | Evidence and disposition |
| --- | --- | --- | --- |
| B1 / blind-hunter | `forbidden_calls` does not deny direct/prebound environment reads. | low | The helper guards `os.getenv` but not `os.environ`, so the isolated probe demonstrates a test-barrier blind spot. The new production modules read no environment and the shared Git lane supplies a literal environment; no current ambient-configuration regression was shown. Reject: this speculative future test defect is unlikely in everyday use, and an environment proxy/alias guard adds machinery beyond a direct correction. |
| B2 / blind-hunter | Pre-Git refusal barriers do not whitelist every filesystem operation. | low | The probe demonstrates that unrelated `os.stat` calls are uncounted, while the current call graph reaches checkout/filesystem access exclusively through the explicitly denied shared helper. Invalid containers separately use the all-filesystem denial lane. Reject: no unauthorized read occurs in the implementation, and a path/descriptor whitelist would add substantial guarding for a hypothetical future path. |
| B3 / blind-hunter | Invalid-container denial inventory omits newly composed modules' hypothetical prebound filesystem aliases. | low | `checkout.denials` omits those modules and an injected `os.open` alias can bypass its scan. The new production modules have no prebound filesystem aliases; custody/dispatch access OS functions through the globally patched `os` module, so their actual file calls are denied. Reject: the future-alias case is unlikely in everyday use and requires additional alias guarding/probe machinery. |
| B4 / blind-hunter | The new success case checks blob-ID count rather than exact returned identity order. | low | Confirmed at the one/two/three-Pod success assertion: paths are checked exactly, but IDs only by length. Existing callers verify the shared builder's exact IDs; strengthen the new entry point directly with the expected ordered tuple. Route: patch; no public or production behavior change. |
| B5 / blind-hunter | The new composed suite lacks a post-Git effective-UID change case. | false | `test_effective_os_uid_is_custody_evidence_only_and_changes_refuse` already tests the unchanged custody helper's final UID check. The composition runs entirely in that helper's existing callback interval; the new held-lifetime/status-last tests prove the callback returns into the same final readback and cleanup. No UID-check bypass or distinct untested branch is introduced. |
| B6 / blind-hunter | Every named-file/privacy mutation needs repetition during composed Git. | false | The unchanged held-file revalidation is exercised for every artifact and replacement/removal/rewrite/mode/hardlink mutation by `test_replacement_removal_or_rewrite_of_each_file_during_inspection_returns_nothing`; `test_custody_ancestor_replacement_or_outside_symlink_during_inspection_refuses` covers late symlink substitution; the new tests prove held descriptors and final readback surround the whole Git callback and reject late byte/ancestor drift. The assertion that the introduced interval lacks its named-identity/privacy enforcement is disproved by that unchanged path and its passing tests. |
| B7 / blind-hunter | Additional child-failure leaves need composed tests to prove wrapper mapping/cleanup. | false | Output overflow and enforcement failure are covered by `test_local_git_output_bound_and_timeout_reap_children_without_partial_results` and `test_native_enforcement_unavailable_refuses_in_the_owned_child`. They raise the same `InterchangeFormatError` normalized by the new facade; the new real deadline and child-close cases prove normalization after held-stack/child cleanup. No distinct new mapping or cleanup branch exists for the proposed additional leaves. |
| B8 / blind-hunter | The documentation omits `tools` import-path setup. | false | The same document's Pure API section explicitly says to put the repository's `tools` directory on the Python import path before using its examples. The new section follows that shared prerequisite; it does not claim the tools module is installed. |
| B9 / blind-hunter | The historical approval note says implementation remains pending. | false | That dated note records the owner's earlier approve-and-stop state and is immediately followed by the dated development entry and completed evidence. It is historical continuity, not the current status. Also reject any proposed fix that edits the build spec itself, as directed by the review workflow. |

Verification-gap reviewer: no verification gaps found. Edge-case hunter: empty findings list. All three layers completed before triage; no functional defect, intent/spec gap or deferred issue survived. B4 is the only patch.

## Verification

- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115_plan_provenance.py' -v` — new composition and named cross-scope denial cases pass.
- Same command with `-p 'test_*.py'` — all affected regressions pass without failures/errors/skips; record discovery deltas separately.
- `git diff --check` and baseline-derived changed-file/File List comparison — whitespace clean, exact scope accounted for.

## Dev Agent Record

- Read the full spec, both frontmatter context files, root guidance/configuration, owner verification documentation, and the existing held-file/owner/local-Git implementation and fixtures before editing.
- Focused verification: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115_plan_provenance.py' -v` — 27 tests in 57.187s, `OK`; failures 0, errors 0, skips 0.
- Full affected regression verification: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*.py' -v` — 611 tests in 280.774s, `OK`; failures 0, errors 0, skips 0. Existing pure/current-plan/explicit-anchor/legacy-fixture/deployed-refusal behavior remains green.
- Named tenant/namespace/session/commit denial evidence: `test_rehashed_foreign_tenant_and_namespace_refuse_before_git`, `test_rehashed_foreign_session_and_commit_refuse_before_git`, `test_rehashed_later_pod_foreign_argv_outputs_and_recheck_refuse_before_git`, and `test_foreign_sources_refs_and_raw_stream_inconsistency_refuse_before_git` pass in that focused command. Counted barriers assert no checkout/Git/process/network/ambient-clock access on those refusals. This is the focused denial evidence for the new owner-evidence composition surface; it preserves the earlier Story 20.2 and Story 24.3 boundaries.
- Named withdrawal/drift/cleanup evidence: `test_mid_git_withdrawal_discards_result_after_cleaning_held_files_and_children`, `test_final_readback_withdrawal_after_successful_git_discards_computed_result`, `test_same_size_coarse_timestamp_plan_run_and_status_drift_discard_local_result`, `test_acquisition_seek_and_cleanup_faults_are_content_free_after_complete_cleanup`, and `test_child_output_cleanup_fault_refuses_after_closing_files_and_child` pass. Exceptions assert bounded exact codes, no cause/context or partial inspection, and descriptor/child cleanup.
- Discovery: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"` — 611 test cases, loader errors 0. Compared with the immediately observed 584-case development baseline: phase +27, cumulative +27, external +0; new `test_owner_c115_plan_provenance.py` scope `0 -> 27` test cases. Fixture modules are imported without rediscovering TestCases.
- Scope/whitespace: `git diff --check` exits 0. The set union from `git diff --name-only 785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9` and `git ls-files --others --exclude-standard` matches the five cumulative File List paths exactly, with no exclusions. Changed Python files have LF and clean trailing whitespace; changed Markdown files retain CRLF.
- Limits: only existing clean standalone checkouts are supported. This workspace's initialized submodules remain unsupported; preparing a standalone checkout is later work. Source/stream/declaration acquisition custody, live Spec 14 tasks, gate/result acceptance, Production activation and A41 close-out remain open.

## Code Review Record

2026-10-15: All three context-free reviewers completed against the full baseline-derived diff, including untracked files. Edge-case and verification-gap layers returned no findings. Each of the nine blind-hunter findings was independently triaged above; B4 received the sole patch, an exact ordered blob-ID assertion in the one/two/three-Pod success case. No production change, unresolved finding, deferral, intent gap or spec gap resulted from review.

The root agent read the entire diff, checked all execution tasks and all three matrix rows, and confirmed every new test ran and passed from the complete final focused log. Positive frozen/self-review output, pre-Git cross-tenant/namespace/session/commit refusal, and local/final drift/withdrawal cleanup all have executed focused evidence. The four named cross-scope tests and five named withdrawal/drift/cleanup tests in Dev Agent Record pass in the final commands below. Original custody and enforced local Git implementations remain unchanged.

- Patch-only check by implementation agent: the one/two/three-Pod success test passed, 1 test in 4.381s.
- Final root focused command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115_plan_provenance.py' -v` — 27 tests in 32.029s, `OK`; failures 0, errors 0, skips 0. Full raw output: `/tmp/story27-4-spec24-focused-final.log`.
- Final root regression command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*.py' -v` — 611 tests in 261.361s, `OK`; failures 0, errors 0, skips 0. Full raw output: `/tmp/story27-4-spec24-interchange-final.log`.
- Independent post-review discovery: 611 test cases, loader errors 0; phase +0, cumulative +27, external +0. New composition discovery remains 27 cases. File List matches 5/5 against full baseline `785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9`; no exclusions.
- Readiness invocation without explicit changed paths first refused an empty changed set. Supplying the five baseline-derived changed paths made the check pass before review. The repository checker does not recognize the workflow's temporary `in-review` status; completion uses its recognized `done` status and is checked separately below. No bypass or checker edit was used.
- This completion applies only to Spec 24. The approved prohibition on Git and sprint/history mutation takes precedence over the generic workflow's terminal commit and sprint-update actions. No staging, commit, push, branch, dependency update, sprint mutation or A41 mutation is performed. Story 27.4 and Spec 14 live qualification, standalone-checkout preparation, complete evidence custody, acceptance and Production activation remain open.

- Final readiness gate: `python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-24 --changed-files-file /tmp/story27-4-spec24-changed-files.txt` — exit 0; final line `Story review readiness validation passed.` The terminal checker skips cumulative comparison for `done`; the independent five-file set audit above supplies that evidence. `git diff --check` exits 0.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-15 | create-story | Codex drafted the composition; implementation awaits approval. | Interchange 584 -> 584 test cases; phase/cumulative/external +0; loader errors 0. Evidence: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. | matched 1/1 against `785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9` using `git diff --name-only HEAD` and `git ls-files --others --exclude-standard`; only this spec changed. |
| 2026-10-15 | create-story | Owner approved and stopped; status set to ready-for-dev with frozen intent unchanged. | Interchange 584 -> 584 test cases; phase/cumulative/external +0; loader errors 0. Evidence: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. | matched 1/1 against `785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9` using `git diff --name-only HEAD` and `git ls-files --others --exclude-standard`; only this spec changed. |
| 2026-10-15 | dev-story | Added held-current-plan local-source composition, shared checked-source corroboration/result construction, 27 matrix/denial/cleanup cases and API/order/limit documentation; original custody/local-Git lanes unchanged. Focused 27/27 and full interchange 611/611 pass without failures/errors/skips; named cross-scope and withdrawal evidence is recorded in Dev Agent Record. | Interchange 584 -> 611 test cases; phase +27, cumulative +27, external +0; loader errors 0. New `test_owner_c115_plan_provenance.py` scope 0 -> 27 test cases. Discovery evidence: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. Focused execution: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115_plan_provenance.py' -v`; full execution uses the same command with `-p 'test_*.py'`. | matched 5/5 against `785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9` using `git diff --name-only 785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9` plus `git ls-files --others --exclude-standard`; no exclusions. `git diff --check` exits 0. |
| 2026-10-15 | code-review | All three review layers complete; nine blind-hunter findings triaged, exact ordered blob-ID assertion patched, no functional defect or deferred work. Root matrix audit observed all 27 new cases passing. Post-patch focused 27/27 and full interchange 611/611 pass; no failures/errors/skips. | Interchange 611 -> 611 test cases; phase +0, cumulative +27, external +0; loader errors 0. Composition scope 27 -> 27 cases. Evidence: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(len(loader.errors))"`. Final execution commands/results are in Code Review Record. | matched 5/5 against `785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9` using `git diff --name-only 785e2ae4cc5e7ff1e4ea5d2a530be0cb374b19e9` plus `git ls-files --others --exclude-standard`; no exclusions. `git diff --check` clean. |

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-24.md` - record the approved specification and verification evidence.
- `tools/access_telemetry_c1_owner_c115_plan_files.py` - compose checked inspection within held file custody.
- `tools/access_telemetry_c1_owner_c115_provenance.py` - expose current-plan local source corroboration.
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_plan_provenance.py` - verify composition, refusal boundaries, and cleanup.
- `docs/operations/access-telemetry-c1-owner-verification.md` - document the API and its operational limits.

2026-10-15: The user requested a commit. Commit preparation adds this explicit
scope from the existing execution tasks and File List to satisfy the repository
hook; the frozen intent and implementation scope are unchanged.

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-24.md`
- `tools/access_telemetry_c1_owner_c115_plan_files.py`
- `tools/access_telemetry_c1_owner_c115_provenance.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_plan_provenance.py`
- `docs/operations/access-telemetry-c1-owner-verification.md`

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-23.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-23.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** C1.15 inspection relies on caller-acquired run anchors and withdrawal data. The private-file wrapper checks plan/run/status but releases its descriptors before C1.15 inspection.

**Approach:** Hold the approved plan, current record and status through complete offline C1.15 inspection and final readback. Spec 14 live tasks remain open.

## Boundaries & Constraints

**Always:** Preserve owner policy/principal/self-review, PG2 pins, exact-byte checks, budgets and existing APIs/results. Derive anchors solely from outside-digest-approved plan bytes. Fix action to `observe`; require caller-supplied aware UTC `now`. Custody covers only the three acquired files; supplied evidence receives byte-consistency checks. The retained 2026-10-12 owner decision delegates repository implementation.

**Never:** Contact targets, invoke Git/producers/ambient clocks, issue execution/registration/acceptance authority, invent acceptance schemas, weaken deployed/predecessor refusal, update dependencies/submodules, stage/commit/push, or change Production/sprint/history/A41. Claim no complete evidence custody, simultaneous snapshot or continuing lock.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Behavior | Failure Behavior |
| --- | --- | --- | --- |
| Current approved plan | Matching private plan/run/status and valid one/two/three-Pod evidence | Existing frozen `OwnerC115Inspection` with detached exact evidence and self-review disclosure | No authority flag |
| Stale or unsafe files | Withdrawal, expiry, binding drift, missing/oversized/nonprivate/linked files, ancestor movement or readback drift | No result | Content-free refusal after descriptor cleanup |
| Foreign or forged evidence | Scope/source/Ref/argv/output mismatch, altered caches or excessive byte occurrences | Reinspect exact detached bytes and refuse inconsistencies | No partial inspection or dependency execution |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_owner_dispatch.py` — reuse `_validated_plan`, `_open_held_file` and closed status validation; preserve its seven-field contract.
- `tools/access_telemetry_c1_owner_c115.py` — reuse `inspect_owner_c115`, occurrence budgets, reparsing and detachment.
- `tests/tooling/access_telemetry_c1_interchange/test_owner_custody.py`, `test_owner_c115.py` — reuse filesystem/multi-Pod fixtures without duplicate test discovery.

## Tasks & Acceptance

**Execution:**

- [x] `tools/access_telemetry_c1_owner_custody.py` — extract private held-file composition. Preserve public checks/refusals and complete descriptor lifetime. Run composed inspection before exact bounded readback, status last.
- [x] `tools/access_telemetry_c1_owner_c115_plan_files.py` — add `inspect_owner_c115_from_plan_files(plan_path, approved_plan_sha256, *, custody_root, registry, capture, sources, streams, statement, command_contract, review_role_policy, now)`. Reuse plan `recordPath`; require additional canonical raw `registrySha256` only in this API. Derive six `OwnerRunAnchors` from the approved plan; acquire run/status through the held helper. Preflight supplied closed types/budgets, reparse snapshots and copy source/stream records before filesystem callbacks; include acquired run in the existing C1.15 budget. Call the full inspector for `observe` with validated status. Return existing result after final checks. Raise bounded content-free `OwnerC115PlanFilesError` without cause/context/partial result.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_plan_files.py` — cover the matrix, repeated fresh reads, plan-derived bindings, one/two/three Pods, caller/cache mutation, rehashed foreign namespace/tenant/session/commit/Pod inputs, byte boundaries, mid-inspection/final-readback withdrawal, coarse-timestamp rewrites and descriptor cleanup. Invalid supplied containers must precede filesystem reads; rejected run/status must precede C1.15 inspection. Count forbidden process/network/Git/clock calls; retain legacy regression coverage.
- [x] `docs/operations/access-telemetry-c1-owner-verification.md` — document API/bindings, acquisition order, custody limits and remaining live work.

**Acceptance Criteria:**

- Given an outside-approved plan and current private files, when the wrapper succeeds, then C1.15 uses that plan's exact registry digest and anchors and the freshly acquired run, with all three descriptors held through inspection and final status readback.
- Given final file drift, when readback runs, then even a computed valid inspection cannot escape.
- Given existing fixture and owner consumers, when affected regression suites run, then their public behavior and unconditional deployed refusal remain compatible.

## Implementation Notes

- Extracted `_compose_owner_run_files` in the existing custody module. Its
  optional composed inspector runs after the current owner run/status checks
  and before the existing exact readback (plan, record, status last). Public
  `dispatch_owner_run_files` retains its original result and refusal contract.
- Added `inspect_owner_c115_from_plan_files` with the specified explicit inputs.
  Supplied occurrence budgets, closed types, aware UTC, copied source/stream
  records and five reparsed snapshots are checked before filesystem callbacks.
  The six anchors and canonical raw `registrySha256` come only from the exact
  outside-digest-approved plan. The acquired run counts in the full C1.15 budget.
- All three file/ancestor descriptor chains survive complete `observe` inspection
  and final exact-byte readback; no inspection escapes a later drift refusal.
  The new bounded content-free error is raised after cleanup without a retained
  cause/context. No process, producer, Git, network or ambient clock is used.
- Added 27 tests using the existing private-file and multi-Pod fixture modules,
  without importing their TestCase classes into new discovery. The runbook now
  describes the API, acquisition order, byte budgets and limited custody.
  Spec 14 live work, complete evidence custody, Production and A41 remain open.

## File Scope

**Allowed to modify:**

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-23.md`
- `tools/access_telemetry_c1_owner_custody.py`
- `tools/access_telemetry_c1_owner_c115_plan_files.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_plan_files.py`
- `docs/operations/access-telemetry-c1-owner-verification.md`

## Spec Change Log

## Review Triage Log

All three independent review layers completed. Edge-case hunter returned `[]`;
verification-gap reviewer reported no gaps. Blind hunter's 64.852 kB diff gave
`min(floor(sqrt(64.852) + 1), 10) = 9` findings, individually triaged below.

| Finding | Verdict | Route | Evidence |
| :--- | :--- | :--- | :--- |
| BH1 — impossible stream collection copies | low | rejected | The count bound permits a large zero-byte tuple and detachment copies it before receipt-count refusal. The existing bound and occurrence budget still apply; this is bounded overhead for deliberately inconsistent input. Adding cardinality guards and parsing branches is more than a direct correction for this uncommon case. |
| BH2 — repeated detachment/reparsing | low | rejected | Pre-I/O detachment and the full existing inspector both copy records/reparse snapshots; immutable byte objects are shared. This satisfies the approved preflight and full-inspection requirements. A new internal validated API or allocation policy would add complexity to remove negligible ordinary-call overhead. |
| BH3 — registry binding checked after acquisition | low | rejected | Missing registrySha256 causes two extra bounded private-file acquisitions, then refuses before full C1.15. All reads stay within the approved custody root and no result escapes. Earlier validation requires a new helper callback or duplicated acquisition, beyond a direct correction for this uncommon invalid-plan case. |
| BH4 — evidence preflight before argument validation | low | rejected | Invalid caller paths/digests are refused before filesystem access, after bounded evidence preflight. Inexpensive reordering would require duplicate path/digest validation and additional error translation. The existing ordering meets the specified refusal contract; the wasted bounded work is negligible in ordinary use. |
| BH5 — callback TypeError label | low | rejected | An injected callback TypeError is normalized as filesystem-unavailable. The required bounded content-free error, cleanup and absence of a partial result are preserved. The sole real callback is the existing full inspector; separating exception boundaries for an internal callback failure adds complexity without changing the promised public refusal behavior. |
| BH6 — dispatch-module prebound dependencies | medium | patch | The new barrier scans omit owner_dispatch although _compose_owner_run_files calls its dispatcher and held-file implementation. Canonical patches cannot detect a prebound alias in that composed module. Include it and retain a counted prebound-alias self-check. |
| BH7 — direct environment reads | low | rejected | Direct environment reads are outside this new fixture's counted process/network/Git/clock barrier. Neither new wrapper nor composed dispatch/custody code reads environment configuration, and the pure inspector retains its existing configuration-denial suite. Additional environment-mapping guards are more than a direct correction to the stated new barrier contract. |
| BH8 — new public API filesystem-error translation | medium | patch | Existing custody tests inject acquisition/seek/cleanup failures only through the legacy public API. New tests do not yet prove canary cause/context removal and computed-result suppression through OwnerC115PlanFilesError. Add focused fault-injection checks using the real composition. |
| BH9 — replacing an approved plan between calls | medium | patch | The repeated-read success test reacquires unchanged files; changed-anchor tests only exercise mismatch refusal. A successful second approved plan with changed registry/run bindings and later withdrawal is untested through this API. Add that transition to prove fresh binding consumption. |

## Verification

Baseline: 554 interchange test cases discovered, zero loader errors; 42 existing custody tests passed, zero failures/errors/skips. Development discovery: 581 interchange test cases, zero loader errors; new plan-files scope: 27 test cases. Phase and cumulative story discovery delta: +27; unrelated discovery delta: +0.

**Commands:**

- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115_plan_files.py' -v` — all new matrix/scope/dependency tests pass.
- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*.py' -v` — all affected legacy/owner tests pass without failures/errors/skips; record discovery deltas separately from execution.
- `git diff --check` — no whitespace errors; manually confirm the four implementation paths plus this spec are the entire change footprint.

**Executed development evidence (2026-10-14):**

- Focused command above, with output redirected to `/tmp/spec23-plan-files-tests.log`: 27 tests passed in 20.101 seconds, zero failures/errors/skips.
- Full command above, with output redirected to `/tmp/spec23-interchange-tests.log`: 581 tests passed in 240.290 seconds, zero failures/errors/skips. All 554 existing cases remained discovered and executed, including the 42 existing custody cases, owner/fixture registration, command contracts and unconditional deployed refusal.
- Discovery command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases())"` — 581. Focused discovery with `pattern='test_owner_c115_plan_files.py'` — 27; loader error count — 0.
- Matrix coverage passed: approved current plans and one/two/three Pods (`test_one_two_three_pods_and_orders_return_existing_frozen_detached_inspection`); stale/unsafe files and cleanup (`test_changed_record_status_withdrawal_expiry_and_observe_reject_before_c115`, `test_missing_oversized_nonprivate_linked_and_moved_files_refuse_before_c115`, `test_early_plan_run_and_status_refusals_close_all_partial_descriptor_stacks`); forged/foreign evidence and budgets (`test_forged_snapshot_caches_are_discarded_before_file_acquisition`, `test_filesystem_callback_caller_mutations_cannot_replace_detached_evidence`, `test_excessive_occurrences_and_every_artifact_byte_form_refuse_before_io`, `test_32_mib_boundary_charges_acquired_run_and_one_extra_byte_refuses`).
- Cross-tenant/scope denial evidence passed in the focused and full commands: `test_rehashed_foreign_namespace_tenant_session_commit_refuse`, `test_rehashed_foreign_later_pod_arguments_and_outputs_refuse`, and `test_foreign_source_ref_and_raw_output_consistency_refuse`. Counted process/network/Git/clock barriers recorded no attempted dependency calls during inspection.
- Descriptor lifetime and result suppression passed: `test_all_artifact_and_ancestor_descriptors_survive_complete_c115_then_close`, `test_mid_source_inspection_withdrawal_prevents_complete_valid_inspection_escaping`, `test_withdrawal_during_inspection_discards_computed_valid_result_and_closes`, `test_final_readback_withdrawal_is_checked_after_plan_and_run`, and `test_coarse_timestamp_same_size_rewrites_of_each_artifact_refuse_exact_bytes`.
- `git diff --check` — exit 0, no whitespace errors. Syntax parsing of all three affected Python files also passed. Changed-file reconciliation: exactly the four implementation paths and this spec; no dependencies/submodules, staging, commits, pushes, Production, sprint, history or A41 records changed.

## Code Review Record

All three independent review layers and every in-scope chunk completed on
2026-10-14. Every blind-hunter finding has its own verdict above; none was
deferred. BH6, BH8 and BH9 were patched with three additional test cases:
`test_dispatch_prebound_process_and_clock_aliases_are_counted_and_denied`,
`test_acquisition_seek_and_cleanup_canary_faults_normalize_after_descriptor_cleanup`,
and `test_between_call_approved_plan_registry_and_run_replacements_use_new_bindings`.
The parent reread the complete patched unified diff at
`/tmp/spec23-implementation-k89xtc9y.diff`, checked all four tasks and three
acceptance criteria, and confirmed that every matrix row has executed passing
tests. The production implementation needed no review patch.

Final parent execution used the exact focused/full commands in Verification,
redirected respectively to `/tmp/spec23-parent-focused-tests.log` and
`/tmp/spec23-parent-interchange-tests.log`: 30 focused tests passed in 19.958
seconds and all 584 interchange tests passed in 222.770 seconds, both exit 0,
with zero failures/errors/skips. All 554 legacy cases remain discovered and
executed. Final discovery is 584 interchange and 30 plan-files test cases,
zero loader errors. Review delta is +3 (581 -> 584; focused 27 -> 30), cumulative
story delta +30 from 554, external delta +0; the focused cases are included in
the interchange count, not added twice. Evidence command:
`env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_owner_c115_plan_files.py').countTestCases()); print('loader errors:', len(loader.errors))"`.
The named cross-tenant/scope denial, withdrawal/readback, descriptor cleanup,
byte-boundary and counted dependency tests all passed on the patched tree.

Repository completion commands use this standalone spec key:

- `env PYTHONDONTWRITEBYTECODE=1 python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-23 --changed-files-file /tmp/spec23-changed-files.txt`.
- `python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-23 --changed-files-file /tmp/spec23-changed-files.txt`.
- `git diff --check`.

Before review the readiness command passed at in-progress, accounting for all
five paths. At the workflow's transient in-review state it exited 1: C3 reports
that in-review is not one of backlog, ready-for-dev, in-progress, review, done.
The final done state uses a recognized label; no bypass or gate change is used.
The initial file-scope command exited 1 because this spec had no parseable File
Scope; completion metadata now declares exactly the five already-approved paths.
File List is independently compared for exact set equality against the actual
baseline-derived changed/untracked inventory, because the readiness tool skips
its diff comparison at done. No exclusion is needed.

Completion receipt: the file-scope command above exited 0, final line
`Story file scope validation passed.` The readiness command exited 0 at done,
final line `Story review readiness validation passed.` `git diff --check`
exited 0. The independent baseline-derived inventory/File List comparison
matched 5/5 with no missing or extra path; HEAD and the index are unchanged.

Only this standalone spec completes. Its frozen constraints prohibit the
generic workflow's local commit and sprint synchronization defaults. HEAD and
the index, Production, sprint/history/A41 and Spec 14 live tasks remain
unchanged. Custody covers acquired plan/run/status only; this result grants no
execution, deployed registration, gate acceptance or continuing lock.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-14 | create-story | Spec 23 baseline adopted by Codex; owner approved and stopped before implementation. | Interchange: 554 -> 554 test cases; phase +0, cumulative +0. Command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases())"`. | matched 1/1 against `379cb1a2f031f63c4a7148bbf32eb9d4d917dd6a`; `git diff --name-only HEAD` plus `git ls-files --others --exclude-standard`; sole change is this spec. |
| 2026-10-14 | dev-story | Added current-plan C1.15 inspection within held private plan/run/status acquisition, detached preflight evidence, final status-last exact readback, bounded refusals and runbook documentation. Focused 27 and full 581 cases passed with zero failures/errors/skips; live work remains open. | Interchange: 554 -> 581 test cases; phase +27, cumulative +27, external +0. New plan-files discovery scope: 0 -> 27 test cases, included in the interchange +27 (not added twice). Command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases())"`; focused discovery uses `pattern='test_owner_c115_plan_files.py'`. Loader errors: 0. | matched 5/5 against `379cb1a2f031f63c4a7148bbf32eb9d4d917dd6a`; `git diff --name-only HEAD` plus `git ls-files --others --exclude-standard`; four implementation paths plus this spec, with no exclusions. |
| 2026-10-14 | code-review | All three independent review layers and all in-scope chunks completed; owner: Codex parent reviewer. Triaged all nine findings, patched three verification gaps with three cases, independently reread the patched diff and passed every task/AC/matrix check. No deferred findings; scope metadata records the existing five approved paths. | Interchange: 581 -> 584 test cases; phase +3, cumulative +30 from 554, external +0. Plan-files scope: 27 -> 30 test cases, included in interchange +3. Command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_owner_c115_plan_files.py').countTestCases()); print('loader errors:', len(loader.errors))"` — 584 / 30 / zero loader errors. Parent focused 30 and full 584 passed, zero failures/errors/skips, exit 0. | matched 5/5 against `379cb1a2f031f63c4a7148bbf32eb9d4d917dd6a`; `git diff --name-only HEAD` plus `git ls-files --others --exclude-standard`, with exact File List set equality and no exclusions. HEAD/index and all protected paths unchanged. |

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-23.md`
- `tools/access_telemetry_c1_owner_custody.py`
- `tools/access_telemetry_c1_owner_c115_plan_files.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_plan_files.py`
- `docs/operations/access-telemetry-c1-owner-verification.md`

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-22.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-22.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The local Git corroborator accepts only legacy fixture registration. The completed owner C1.15 inspector compares supplied bytes without establishing their presence in a clean local checkout.

**Approach:** Add an owner-specific API that fully reinspects retained owner inputs before reusing the existing bounded local source checks.

## Boundaries & Constraints

**Always:** Preserve the adopted owner policy, principal, self-review disclosure, PG2 pins, outside approval anchors and occurrence-counted byte budgets. Use detached reinspected inputs. Permit bounded local Git reads with isolated environment, network protocols/lazy fetching disabled and no shell. Add an owner-local safety preflight before Git status to prevent checkout-configured command execution. Keep valid legacy API/results and deployed refusals compatible; unsafe-checkout refusal ordering may change.

**Never:** Contact targets, run producers/verifiers, issue acceptance or execution authority, invent acceptance schemas, alter deployed/predecessor refusal, dependencies, submodules, Production, sprint, history or A41. No project staging, commits or pushes; disposable Git fixture creation is permitted. Spec 14 live tasks stay open.

## I/O & Edge-Case Matrix

| Input | Outcome |
| --- | --- |
| Matching owner bytes and clean standalone checkout at approved commit | Frozen owner-labelled source corroboration; no gate verdict |
| Rehashed foreign scope, withdrawn/expired run, forged snapshots, Ref/source/argv/output drift or excess bytes | Content-free refusal before local filesystem/Git access |
| Dirty/foreign checkout, missing objects, links/aliases, unsupported attributes/index flags or checkout drift | Bounded local refusal; no partial result |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_source_provenance.py` — reuse its complete local Git lane, nineteen-source and story/verifier checks; legacy entry calls `inspect_registration`.
- `tools/access_telemetry_c1_owner_c115.py` — reuse `inspect_owner_c115` and its detached sources, exact raw snapshots and explicit `now`/withdrawal checks.
- `tests/tooling/access_telemetry_c1_interchange/test_registration_provenance.py`, `test_owner_c115.py` in that directory — reuse isolated Git and owner/multi-Pod fixtures without importing extra discoverable test classes.

## Tasks & Acceptance

**Execution:**

- [x] `tools/access_telemetry_c1_source_provenance.py` — extract shared local corroboration over inspected source data and retained sources. Preserve both legacy command versions, valid results, clean-HEAD checks, auxiliary story/verifier presence, final rereads, bounds and process cleanup. The owner lane may add bounded configuration/attribute safety checks before status; unsafe-checkout refusal ordering may change.
- [x] `tools/access_telemetry_c1_owner_c115_provenance.py` — add `corroborate_owner_c115_sources` accepting all existing owner-inspector inputs plus explicit canonical `repository_root`. Call the complete pure inspector before any local dependency; corroborate only its detached sources and inspected registration. Return frozen `OwnerC115LocalSourceCorroboration` carrying concealed inspection, commit/root, ordered paths/blob OIDs and owner/assurance. Normalize errors outside handlers to bounded content-free refusals with no cause/context or partial result.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_provenance.py` — cover every matrix row with actual disposable Git checkouts, one/two/three Pods, frozen results, cache/caller mutation, rehashed cross-namespace/tenant/Pod inputs, budget/time/status boundaries, local drift and counted dependency barriers. Include the confirmed same-size dirty-file clean-filter regression and ensure no marker command executes before refusal. Positive calls allow only the fixed bounded local Git lane and approved safety preflight; invalid retained inputs must call zero filesystem/process/network/configuration/clock dependencies, including known prebound aliases.
- [x] `docs/operations/access-telemetry-c1-owner-verification.md` — document API, supported standalone `.git` directory checkout, point-in-time local evidence, ignored-file limits and remaining custody/live acceptance work.

**Acceptance Criteria:**

- Given valid owner materials and a matching clean checkout, when corroboration runs, then all nineteen sources and distinct tracked story/verifier files match the approved commit and the returned inspection retains the exact checked bytes with self-review disclosure.
- Given unsafe retained inputs, when corroboration runs, then it refuses before local access; given unsafe or drifting local inputs, when local checks run, then no result escapes.
- Given existing fixture consumers, when affected regression lanes execute, then their behavior and deployed refusal remain intact.

## Implementation Notes

Review iteration 1 implementation requirements (no unresolved intent question):

- Preserve the public owner API/result/refusal shape and the complete pure-inspection-before-local-access ordering. Preserve exact detached bytes, all owner/PG2 anchors and every legacy valid result/deployed refusal.
- A metadata-only preflight is insufficient under checkout drift. Use an owner-only trusted Python subprocess launcher with isolated interpreter settings, which installs an architecture-checked Linux seccomp filter before execing the fixed Git command. Deny process creation, networking and file mutations; fail closed if enforcement is unavailable. Prepare/run the launcher inside the existing per-child deadline; avoid unbounded parent preexec callbacks. No external packages or installed dependency changes. Primary kernel interface: https://docs.kernel.org/userspace-api/seccomp_filter.html. A local native probe denied fork/socket and still execed /usr/bin/git successfully.
- Read and validate the bounded no-follow config bytes independently before invoking any repository-aware Git command; use a closed safe syntax/key subset so includes/helpers cannot be reached during setup. Preserve supported ordinary standalone-clone core/user/remote/branch settings.
- Validate Git metadata directory/file aliases with descriptor-relative no-follow checks before Git reads them, including objects, index and info/attributes. Compare retained metadata/config/Git-link safety state at final checks. Keep source/auxiliary rereads and all existing per-artifact/output bounds. Bound retained local attribute bytes in aggregate at 32 MiB and attribute-path state at the existing 1 MiB/8192-entry preflight limits; refuse before retaining an over-budget entry.
- Owner Git flags must enforce filemode/ctime/default stat checks regardless of checkout config and avoid nested-repository entry even if an empty Git link changes. Empty uninitialized root-declared entries still work. Preserve the legacy call path and command versions. Force single-threaded owner index reads/status so the no-process-creation policy supports large ordinary indexes; verify with a real large-index positive.
- Run each owner child in an owned process group and kill/reap the whole group on refusal/cleanup. Keep standard input isolated. Add native positive/safety tests and regressions for every demonstrated finding, including post-preflight filter/nested-checkout mutation, external include FIFO, metadata aliases, unrelated cached-byte/mode drift, auxiliary mode drift, descendants and supported config changing between preflights. All invalid retained-input dependency barriers still report zero calls.
- Document the resulting supported Linux runtime/enforcement requirements and the point-in-time evidence limit precisely. Do not claim an OS filesystem sandbox or immutable checkout merely from syscall filtering.

KEEP: the 39 passing owner fixture cases, exact one/two/three-Pod input construction, frozen concealed results, source/cache/caller detachment, all pre-local scope/budget/time/status denials, the original nineteen-source and distinct auxiliary checks, final sweeps, isolated Git environment/output bounds, legacy API behavior and the five-file footprint. Preservation snapshots in frontmatter context are known-bad code plus passing fixture evidence; use them only to preserve these positive properties, never as the new safety design.

No unresolved intent gaps or irreversible actions. Five-file footprint; new caller-facing API. Existing owner delegation covers repository implementation; concrete live plans and result acceptance remain separate. Only this standalone spec can advance to done.

2026-10-14 initial owner approval: "approve and stop". Implementation resumed under this build request. After a same-size dirty-file probe confirmed checkout clean-filter execution inside Git status, the owner selected "Harden the Git checks (Recommended)" and approved a safety preflight before status, preserving valid owner/legacy results while allowing unsafe-checkout refusal ordering to change. No live task, target or publication authority was added.

## Spec Change Log

- 2026-10-14 review iteration 1: B1/B2/B3/B4/B5/B6/B10 showed that preflight-only configuration/metadata checks do not enforce the approved execution/read boundary and process lifecycle. Amended non-frozen implementation notes with independent config inspection, checked metadata, owner-only enforced child restrictions, stronger Git flags, group cleanup and explicit regressions. Avoid accepting alias/drift inputs or executing checkout-configured programs. KEEP instructions above preserve all positive owner and legacy behavior. Owner-approved frozen intent remains unchanged in this loopback.
- 2026-10-14: Owner approved bounded safety preflight before status after confirmed clean-filter execution. Amended the frozen local-read restriction and task ordering only to authorize this correction; all other boundaries remain unchanged.

## Review Triage Log

| ID | Verdict | Route | Verified evidence |
| --- | --- | --- | --- |
| B1 | medium | bad_spec | Git setup reads an external include FIFO despite config --no-includes and waits for its deadline. Configuration must be inspected independently before repository-aware Git setup. |
| B2 | high | bad_spec | Adding a configured clean filter after preflight but before first status executed its marker. Mutable preflight state cannot enforce the no-shell constraint during Git execution. |
| B3 | high | bad_spec | Initializing an empty Git-link directory after its preflight let status enter it and execute its filter. Same missing execution boundary as B2. |
| B4 | medium | bad_spec | A symlinked .git/objects directory to an external store was accepted; intermediate directory links bypass the current alternate-store check. |
| B5 | medium | bad_spec | A symlinked .git/index to an external file was accepted; index aliases have no checked local boundary. |
| B6 | medium | bad_spec | A symlinked .git/info/attributes was accepted and read by check-attr. Same missing metadata alias boundary as B4/B5. |
| B7 | medium | patch | Permitted trustctime=false/checkstat=minimal concealed a same-size unrelated tracked edit with restored mtime. Owner Git settings must enforce the clean-status checks. |
| B8 | medium | patch | Permitted filemode=false concealed executable-mode drift on unrelated tracked files. Same configuration-weakening root cause as B7. |
| B9 | medium | patch | Auxiliary final rereads discard mode; with filemode=false, story/verifier execute-mode drift escaped. Retain and compare the committed mode. |
| B10 | high | bad_spec | Deadline cleanup reaps only the immediate process; a spawned sleeping descendant survived. Owner-owned process groups need complete cleanup; legacy valid results must remain compatible. |
| E1 | medium | patch | Edge tracing reproduced the same auxiliary execute-mode drift as B9; the final auxiliary mode is discarded. |
| V1 | medium | patch | A mutation removing config from the returned safety state passed all 57 tests. A benign between-preflight config change correctly refuses now but needs a regression asserting one status call. |
| B2.1 | medium | patch | Parent disposable-checkout probe accepted a clean 2 MiB .git/info/attributes with nineteen paths; it bypasses both attribute budgets. Include the existing higher-precedence file in the retained attribute inventory. |
| B2.2 | low | patch | Parent native probe changed the trusted launcher's pathname buffer and execed /bin/echo at the permitted pointer. This does not show a reachable repository-config exploit, but disproves unconditional executable authentication by pointer equality. Narrow comments/docs to the trusted launcher/system-Git boundary. |
| B2.3 | medium | patch | Parent probe: Git reports clean after branch.feature+audit.remote is configured, but owner corroboration refuses. Valid quoted subsection names should not be rejected while permitted keys remain closed. |
| B2.4 | medium | patch | Parent clean-checkout probes with unrelated:notes.txt and ~notes.txt both refuse under wire-reference rules. Validate unrelated native Git paths safely without applying evidence-reference syntax; keep reference validation unchanged. |
| B2.5 | medium | patch | Parent positive accepts an 850-file checkout at default stack; its preflight refuses at the all-path check-attr command with a 512 KiB stack. Bounded inventory bytes do not bound argv under Linux's lower argument limit. Use small byte-bounded batches. |
| B2.6 | low | rejected | Per-child deadlines are the documented contract, with finite retained inventory/command counts; no whole-lane deadline is claimed. A separate global limit adds deadline/cleanup state for a workload not shown in ordinary use. Reject this negligible enhancement requiring additional complexity. |
| B2.7 | medium | patch | Searches and test inspection confirm missing metadata entry/depth/state and attribute-path boundary assertions. The existing cap code is correct but guard removal can go unobserved; add focused boundary regressions. |
| B2.8 | medium | patch | The unavailable-enforcement test bypasses the architecture or first prctl only; actual second-prctl failure and native ABI rejection branches are unverified. Add owned-child probes, preserving fail-closed behavior. |
| B2.9 | medium | patch | All current positive fixtures are loose-object stores. Parent packed-object probe succeeds with nineteen paths, but that ordinary-clone loading branch lacks a regression under the new syscall policy. Add a packed positive fixture. |
| B2.10 | low | rejected | The transient status follows the rendered workflow's exact in-review instruction; final done must pass the repository gate. Reject this finding because its fix edits this build's spec. The mismatch is recorded, not bypassed. |
| E2.1 | medium | patch | Edge fixture independently accepted oversized .git/info/attributes. Same verified missing attribute-inventory member as B2.1. |
| V2.1 | medium | patch | Preverified gap: disabling metadata entry/byte caps passed all 53 owner tests and accepted 8200 extra metadata files. Add actual over-budget entry and retained-state cases refusing before every Git child. |
| V2.2 | medium | patch | Preverified gap: removing core.ignorecase=false accepted untracked UNRELATED.txt beside tracked unrelated.txt with core.ignorecase=true; six affected tests still passed. Add the case-collision dirty-checkout regression. |

All twelve first-pass findings were graded before grouping. Groups: B2/B3 execution boundary; B4/B5/B6 metadata aliases; B7/B8 weak Git stat settings; B9/E1 auxiliary mode; B1 include parsing; B10 lifecycle; V1 missing regression. The bad_spec groups triggered the completed implementation loopback; lower routes were preserved as requirements for re-derivation rather than separately patched/deferred.

Second-pass findings were individually graded before grouping. Groups: B2.1/E2.1 attribute inventory; B2.7/V2.1 metadata/path-budget verification; separate config names, native filenames, argv batches, executable-assurance wording, installation/ABI verification, packed storage and case-collision verification. Every surviving smallest correction is private, guards demonstrated existing state and adds no public surface; these routed to patch and are now corrected. The final 84-test focused output covers all surviving corrections and all 66 owner methods; no intent_gap, bad_spec, patch or defer remains pending. The full final run completed successfully; all twenty-three kept findings are addressed, two negligible/spec-edit findings are rejected, and nothing is deferred.

## Verification

Final patched implementation, review iteration 1:

- Focused: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*provenance.py' -v` — 84 tests (66 owner + 18 legacy), 116.518 seconds, exit 0, zero failures/errors/skips. Exact output: `/tmp/spec-22-provenance-final-focused.log`. All 66 owner test methods were individually matched to executed passing output; none was omitted or skipped.
- Full: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*.py' -v` — 554 tests, 231.759 seconds, exit 0, zero failures/errors/skips. Exact completed parent-owned output: `/tmp/spec-22-provenance-final-full.log`.
- Discovery only, separately measured with `unittest.TestLoader().discover(...).countTestCases()`: interchange 488 -> 554 (+66), legacy provenance 18 -> 18, owner provenance 0 -> 66; zero loader errors. Exact output: `/tmp/spec-22-provenance-final-discovery.log`. No duplicate imported test classes.

Matrix audit: all three rows have executed passing coverage in the final focused output. `test_one_two_three_pods_reinspect_then_corroborate_exact_bounded_local_lane` and `test_local_lane_uses_only_detached_inspection_despite_caller_mutation` establish the frozen owner-labelled result and exact nineteen-source/auxiliary correspondence. Explicit pre-local scope, run, snapshot, Ref, source, argv/output and budget tests cover retained-input refusals. Dirty/foreign checkout, missing-object, link/alias, attribute/index, metadata/config and final-reread tests cover local refusals without partial results. `test_legacy_registration_and_deployed_refusal_remain_compatible` and all 18 legacy provenance tests pass.

Tenant/scope negative evidence: affected surfaces are the owner corroboration API and source/target attribution. `test_rehashed_cross_namespace_tenant_session_and_commit_refuse_before_local_access` and `test_rehashed_later_pod_argv_output_and_final_recheck_drift_refuse_before_local_access` passed with zero counted filesystem/process/network/configuration/clock calls, including known prebound aliases. This is offline source-boundary evidence; no live tenant-isolation credit is claimed.

Review-regression evidence: independent config parsing refuses the external include FIFO before every Git child. Post-preflight filter/nested-checkout changes cannot execute their markers. Metadata directory/file aliases refuse before repository-aware Git; supported config, index and actual .gitattributes identity changes refuse after one status. Strong Git flags detect unrelated cached-byte/mode drift, auxiliary rereads retain executable mode, and process-group cleanup kills an injected descendant. The native seccomp probe denies 17 operations and still executes the trusted installed Git. Additional owned-child probes exercise actual PR_SET_SECCOMP failure, unknown/x32 denials and the i386 architecture kill path. No filter installs in the test parent and no unenforced fallback runs.

The thirteen second-pass regression methods all pass: info-attribute exact/over-file limits and aggregate accounting; ordinary quoted subsection names; native colon/tilde/space filenames while malformed evidence references still refuse before local access; 850 long paths with a native 512 KiB stack and bounded batches; metadata entry/state/depth boundaries; attribute-path entry/state limits; actual installation/ABI refusals; packed-object source identities; and case-colliding untracked files. A real 1,100-file index and empty uninitialized Git links remain supported. The complete final focused output proves each matrix row and each retained regression executed.

Historical verification has no final-tree credit: the first implementation passed 57 focused / 527 full but review found twelve defects. Re-derived interim 69 focused / 539 full passed before final bounds; the reviewed pre-patch version passed 71 focused / 541 full (parent-owned full: 220.817 seconds, `/tmp/spec-22-provenance-parent-full.log`). The attempted agent-session handoff stopped without a final result; `/tmp/spec-22-provenance-v2-final-full.log` is incomplete and carries no completion credit. Thirteen targeted patch tests passed in 12.749 seconds, `/tmp/spec-22-provenance-review-fixes-targeted.log`, before parent final verification.

Repository gates: final `git diff --check` and the explicit slice-key file-scope check passed, exit 0. The following explicit commands completed successfully at done status, exit 0: `env PYTHONDONTWRITEBYTECODE=1 python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-22 --changed-files-file /tmp/spec-22-own-bincdgcz.txt` and `env PYTHONDONTWRITEBYTECODE=1 python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-22 --changed-files-file /tmp/spec-22-cumulative-vjvbty7f.txt`. Readiness also passed at in-progress with all ten cumulative paths accounted for. At done, the gate recognizes the status but skips C1 by design; a separate final audit using its tracked parse_section_paths/parse_exclusions functions compared the actual baseline-derived ten-path inventory and found exactly five owned paths plus five named pre-existing exclusions, with no missing or extra path. The workflow's transient in-review label is not recognized by the repository gate: C3 returned exit 1 because recognized labels are backlog, ready-for-dev, in-progress, review, done. The final done gate passes without alteration or bypass. Only this standalone slice advances; sprint/live/A41/Production/history paths remain unchanged.

## File Scope

**Allowed to modify:**

- `tools/access_telemetry_c1_source_provenance.py`
- `tools/access_telemetry_c1_owner_c115_provenance.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_provenance.py`
- `docs/operations/access-telemetry-c1-owner-verification.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-22.md`

## File List

- `tools/access_telemetry_c1_source_provenance.py`
- `tools/access_telemetry_c1_owner_c115_provenance.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115_provenance.py`
- `docs/operations/access-telemetry-c1-owner-verification.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-22.md`

### File List Exclusions

- `references/Hexalith.Builds` — owner: pre-existing workspace synchronization; committed in `e864054d518021ba4a7870f42c07e9101178dd2f` before this build, not credited to this slice.
- `references/Hexalith.EventStore` — owner: pre-existing workspace synchronization; committed in `e864054d518021ba4a7870f42c07e9101178dd2f` before this build, not credited to this slice.
- `references/Hexalith.FrontComposer` — owner: pre-existing workspace synchronization; committed in `e864054d518021ba4a7870f42c07e9101178dd2f` before this build, not credited to this slice.
- `references/Hexalith.Platform` — owner: pre-existing workspace synchronization; committed in `e864054d518021ba4a7870f42c07e9101178dd2f` before this build, not credited to this slice.
- `references/Hexalith.Tenants` — owner: pre-existing workspace synchronization; committed in `e864054d518021ba4a7870f42c07e9101178dd2f` before this build, not credited to this slice.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-14 | create-story | Prepare owner local-source corroboration; owner: build agent. | Phase/cumulative +0; interchange 488 -> 488 unittest cases; legacy provenance 18 -> 18; new owner provenance 0 -> 0. Discovery: `env PYTHONDONTWRITEBYTECODE=1 python3 -c "import unittest; l=unittest.TestLoader(); print([(p,l.discover('tests/tooling/access_telemetry_c1_interchange',pattern=p).countTestCases()) for p in ('test_*.py','test_registration_provenance.py','test_owner_c115_provenance.py')]); print(l.errors)"`; no errors. Discovery only; no execution claim. | Matched 1/1 against `git diff --name-status ed70998ddb0a26407b08724e347e490f10b67305` plus `git ls-files --others --exclude-standard`: this spec only; no exclusions. |
| 2026-10-14 | dev-story | Implement owner corroboration and the owner-approved pre-status safety correction; owner: build agent. | Phase/cumulative +39; discovery 488 -> 527 interchange, legacy 18 -> 18, owner 0 -> 39, zero loader errors. Execution: 57 focused and 527 full tests passed, zero failures/errors/skips; exact commands and logs in Verification. | Matched 5/5 owned files against `git diff --name-status ed70998ddb0a26407b08724e347e490f10b67305` plus untracked inventory; five pre-existing committed pointer paths are named exclusions, yielding 10/10 cumulative paths accounted for. Protected worktree paths unchanged. |
| 2026-10-14 | code-review | Grade all 12 first-pass findings; re-derive the bounded owner execution and metadata boundary; owner: build agent. | Review adds +0 tests; cumulative discovery +39 (488 -> 527). Prior iteration execution remains 57 focused / 527 full passed; it does not certify the re-derived implementation. | Matched 5/5 owned paths and 10/10 cumulative paths with the five named pre-existing exclusions before loopback. Preservation snapshots are outside the repository. |
| 2026-10-14 | dev-story | Re-derive owner-only enforced Git reads, independent config/metadata checks, stronger stat/mode checks, complete group cleanup and bounded attributes; owner: build agent. | Phase +14, cumulative +53; discovery interchange 527 -> 541, owner 39 -> 53, legacy 18 unchanged, zero loader errors. Pre-patch focused 71 passed in 94.073 seconds; completed parent full 541 passed in 220.817 seconds, exit 0, zero failures/errors/skips. Repeat verification after second-pass patches. | Matched 5/5 owned paths and 10/10 cumulative paths with the same five pre-existing committed pointer exclusions; protected worktree paths unchanged. |
| 2026-10-14 | code-review | Grade all thirteen second-pass findings individually; reject the global-deadline enhancement and spec-status edit, route the remaining bounded corrections/coverage to patch; owner: build agent. | Review adds +0 tests; cumulative +53 (488 -> 541), 71 focused / 541 full passed before patches, no patched-tree credit yet. | Matched 5/5 owned paths and 10/10 cumulative paths with the same five exclusions; no protected-path changes. |
| 2026-10-14 | code-review | Apply the eleven kept second-pass findings through minimal private corrections and thirteen retained regressions; owner: build agent. | Phase +13, cumulative +66; interchange 541 -> 554, owner 53 -> 66, legacy 18 unchanged, zero loader errors. Targeted 13 passed; parent focused 84 passed in 116.518 seconds, exit 0, zero failures/errors/skips; parent full 554 passed in 231.759 seconds, exit 0, zero failures/errors/skips. | Matched 5/5 owned paths and 10/10 cumulative paths with the same five exclusions; no protected-path changes. |
| 2026-10-14 | code-review | Complete independent review and final verification; standalone slice done with no deferred findings; owner: build agent. Approved constraints prohibit project commits and sprint/history changes, overriding the rendered completion defaults. | Phase +0, cumulative +66 (488 -> 554); 66 owner and 18 legacy provenance cases, zero loader errors. Parent final 84 focused / 554 full passed with zero failures/errors/skips. | Matched 5/5 owned paths and 10/10 cumulative paths with the five named pre-existing pointer exclusions; sprint/live/A41/Production and HEAD/index unchanged. |

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Owner-run and C1.15 byte inspections are separate. Fixture registration cannot express the adopted owner mode.

**Approach:** Compose existing checks through a pure owner-bound C1.15 inspector and distinct owner registration schemas, preparing later acceptance/assembly.

## Boundaries & Constraints

**Always:** Use `sole-owner-qualification/2026-10-12`, `github:user:6775094`, `sole-owner/self-reviewed`, non-Production PG2 and unchanged profile/workload pins. Obtain approval anchors outside candidates; reparse bytes; reject unknown fields/versions; preserve legacy APIs.

**Never:** Use filesystem/process/network/configuration/clock dependencies, register deployment, accept gates, authorize targets, change Production/sprint/A41/history, stage, commit, push or update dependencies. Spec 14's live tasks remain open.

## I/O & Edge-Case Matrix

| Input | Outcome |
| --- | --- |
| Matching owner run, registry/materials, nineteen sources, one/multi-Pod capture/streams | Frozen combined inspection; no pass or execution flag |
| Rehashed foreign target/session/source, changed policy/registry, missing/withdrawn/expired run or out-of-window capture | Content-free refusal |
| Forged cache, altered later-Pod argv/output, wrong sources/schema/budget | Refusal before dependencies; no partial result |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_owner_run.py` — pure run/time/status checks.
- `tools/access_telemetry_c1_producer_bindings.py` — registry/source/Ref checks; preserve legacy refusal.
- `tools/access_telemetry_c1_capture_streams.py` — strict argv/output consistency; no execution/provenance claim.

## Tasks & Acceptance

**Execution:**

- [x] `docs/operations/access-telemetry-c1-owner-verification.md` — document API, schemas, anchors and assurance.
- [x] `tools/access_telemetry_c1_owner_c115.py` — implement `inspect_owner_c115` with registry/capture/material snapshots, source/stream tuples, run snapshot/anchors, outside approved registry SHA-256, aware UTC `now`, boolean `withdrawn`. Reinspect inputs; require `observe`; match profile/workload/session/target/source to run. Capture start/finish must be within collection and finish at/before `now`. Bind source/Refs/argv/streams; return frozen inspection with tuples and concealed bytes.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_owner_c115.py` — cover matrix, multi-Pod permutations, immutability, budget/time boundaries and counted dependency denial including prebound aliases; prove rehashed cross-namespace/tenant/Pod refusal.

**Acceptance Criteria:**

- Given complete same-run owner materials, when inspection runs, then component results bind identical bytes/run and disclose self-review.
- Given unsafe or inconsistent input, when inspection runs, then it refuses without invoking dependencies or returning partial inspection.
- Given existing fixtures and consumers, when affected regression lanes run, then legacy behavior and deployed refusal remain intact.

## Design Notes

Under `hexalith.access-telemetry.c1`, select `owner-registration/v1`, `owner-command-contract/v1`, `owner-review-role-policy/v1`. Registration: existing fixture-registration fields plus `policyId`, `policySha256`, `ownerPrincipal`, `assuranceMode`, matched to run. Command: existing seven fields/six ordered kinds, strict v2 argv and false cleanup. Role: exactly schemaVersion, gate, profileId and four owner fields. Bind three exact Refs; approved registry digest covers raw bytes. Matching caller approval assertions authenticates no owner/registration.

Before reparsing/hashing, cap each artifact at 1 MiB and all byte occurrences at 32 MiB, including streams/source forms. Reuse source metadata/normalization; require clean observed capture, zero failures/skips, unchanged final recheck. Add no filesystem wrapper or acceptance record.

## Implementation Notes

2026-10-14: Owner approved this spec and requested "approve and stop". The frozen intent is unchanged. Implementation has not started; all execution tasks remain open.
Approval-state validation: the declared file-scope and review-readiness commands both passed with exit 0; `git diff --check` also exited 0. This supersedes the earlier draft-status refusal, without claiming implementation or live evidence.

2026-10-14 implementation: Implemented the pure owner-bound C1.15 composition, distinct closed owner materials, raw registry approval binding, capture/run scope and 100 ns timing checks, occurrence-counted budgets, 35 focused tests and the API contract. Every approved execution task is complete. Legacy inspectors and deployed refusal are unchanged. Parent Story 27.4, sprint status, Production, A41, historical evidence and Spec 14 live tasks remain untouched. This completion covers this bounded offline slice only.

2026-10-14 final review record: All three independent layers completed and all twelve findings were individually triaged. Six patch groups were resolved: purpose type/callback safety, missing exact-instance fields, detached source/stream results, composed prebound/native-clock barriers, owner statement inventory/source comparisons and six-snapshot returned-cache assertions. The outer agent read the patched cumulative diff. No findings were deferred; rejected findings and their evidence remain in Review Triage Log. Parent/sprint/A41/live status is unchanged by this standalone spec. The repository's canonical `review` spelling is used for the completion gate.

## Spec Change Log

## Review Triage Log

2026-10-14: All three review layers completed before triage. Every finding below was assessed separately before grouping. The blind review's finding-floor arithmetic is metadata, not a defect.

| ID | Verdict | Route | Verified evidence / disposition |
| --- | --- | --- | --- |
| B1 | high | patch | A forged first stream purpose with custom equality was accepted and its callback executed once. This lets untrusted metadata execute dependencies in the pure API; revalidate the exact string type before comparison. Same root cause as E1/E2. |
| B2 | medium | patch | Deleting capture.raw, source.executed_bytes, stream.stdout or anchors.record_sha256 produced AttributeError in four executable probes. Convert missing exact-instance fields to the documented content-free refusal without preserving exception context. |
| B3 | medium | patch | Mutating the original source after inspection changed the result's retained bytes while inspected identities/count stayed fixed. Detach validated source and stream snapshots from caller instances so downstream readers retain the inspected bytes. |
| B4 | medium | patch | With the new test barriers active, owner_run.datetime remained the original class while owner_inspector.datetime was denied. Cover composed modules' known prebound dependencies too, including counted alias probes. |
| B5 | low | reject | Empty streams do cause bounded source checks before sequence refusal, but hashing is permitted pure work and all supplied bytes are capped before it. A new early-count branch addresses unusual invalid input rather than an everyday defect; reject the added complexity under the low-finding rule. |
| B6 | medium | patch | Complete rehashed owner statement inventory/source mismatches lack direct assertions. This shares V1's verified mutant-survival gap; add a present-field mismatch table after rebinding the Ref. |
| B7 | medium | patch | The six-cache test only asserts capture bytes, so it cannot detect returning a stale caller registry/run/material while checks use fresh snapshots. Assert each corresponding returned snapshot's exact raw bytes and recomputed digest. |
| B8 | false | reject | The composition delegates metadata/UTF-8 to unchanged inspect_sources, whose transform/nonregular and bounded-UTF-8 cases ran in the 482-case lane. No new metadata implementation or bypass was shown; focused wrapper coverage plus executed reusable-rule coverage satisfies this slice without duplicate assertions for every inherited rule. |
| B9 | low | reject | Approval/draft statements describe the earlier approval checkpoint, followed by dated implementation and execution evidence. The requested remedy edits the build spec, so it is rejected under the workflow's explicit spec-edit finding rule; final completion bookkeeping will record current gates. |
| E1 | high | patch | The cited purpose guard is absent; the B1 probe confirms custom equality runs on the retained purpose. Apply the same exact-string preflight fix. |
| E2 | high | patch | The claim about dependency-free refusal is violated by the same executable purpose callback; a clock call can occur before rejection. Same verified root cause as B1/E1. |
| V1 | medium | patch | Pre-verified gap: replacing the statement inventory comparison loop with pass leaves all 35 owner tests green and admits a foreign producerPath after rehashing. Add present-field mismatch assertions to prevent contradictory registration results. Same root cause as B6. |

## Verification

- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_c115.py' -v` — nonzero positive/negative tests pass without skips.
- Repeat with `-p 'test_*.py'`; baseline 447 unittest cases; discovery proves no execution.
- `git diff --check` and file-scope gate passed. Review-readiness invocation `python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21 --changed-file _bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21.md` exited 1: draft status is unrecognized. Keep workflow draft until approval, then rerun. Protected tracked bytes equal baseline.

2026-10-14 executed evidence: focused command above exited 0, **35 unittest cases** in 11.797s, OK; full `test_*.py` command exited 0, **482 unittest cases** in 135.379s, OK. Both runs had zero failures/errors/skips. Regression output: `/tmp/owner-c115-interchange-regression.log`. The outer workflow independently read the cumulative unified diff `/tmp/owner-c115-implementation-eimf4ld8.diff` and verified all 35 named owner cases actually passed in that output.

Matrix audit: matching materials/one-to-three Pod permutations are covered by `test_same_run_combines_identical_reparsed_bytes_and_discloses_self_review`, `test_one_two_three_pods_in_every_observation_order_bind_complete_command_blocks` and the frozen-results test. Foreign target/session/source, policy/registry, missing/withdrawn/expired and capture-time cases are covered by their named refusal tests. Forged caches, later-Pod argv/output, source/schema and artifact/aggregate boundaries are covered by their named tests. Every inspector case uses counted ambient/prebound dependency-denial barriers; all three matrix rows are covered by executed passing cases.

2026-10-14 post-review verification: the focused `test_owner_c115.py` command passed **41 unittest cases**, zero skips; the full `test_*.py` command exited 0 with **488 unittest cases** in 131.544s, OK, zero failures/errors/skips. These post-patch totals supersede the earlier implementation totals for current verification. Exact full command: `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*.py' -v`; output `/tmp/owner-c115-interchange-review.log`. The outer agent matched all 41 named owner tests to executed passing output; all three matrix rows remain covered.

2026-10-14 completion receipt: `python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21 --changed-files-file /tmp/owner-c115-changed-files-mlaftpi4.txt` exited 0, final line `Story file scope validation passed.` The corresponding `python3 tools/check-story-review-readiness.py` invocation with the same arguments exited 0 in canonical review and done states, final line `Story review readiness validation passed.` `git diff --check` exited 0. Cumulative scope matches 4/4; frozen intent and all tracked paths outside this spec are unchanged. HEAD/index are unchanged. The bounded spec alone is done; parent 27.4 remains in-progress and A41/live tasks stay open. No commit or sprint mutation was made because this approved scope explicitly forbids them.

## File Scope

**Allowed to modify:**

- `tools/access_telemetry_c1_owner_c115.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115.py`
- `docs/operations/access-telemetry-c1-owner-verification.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21.md`

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-21.md`
- `docs/operations/access-telemetry-c1-owner-verification.md`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_c115.py`
- `tools/access_telemetry_c1_owner_c115.py`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-13 | create-story | Prepare owner verification; owner: build agent; no implementation/live evidence. | Phase/cumulative +0; interchange 447 -> 447 unittest cases; new scope 0. Command: `env PYTHONDONTWRITEBYTECODE=1 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1_interchange').countTestCases())"`. | Matched 1/1 against `git diff --name-status 8d09c91d134a7f78e40bb169bb4556e588d7915c` plus `git ls-files --others --exclude-standard`: this spec only; no exclusions. |
| 2026-10-14 | dev-story | Implement pure owner-bound byte composition, closed owner schemas, API documentation and complete matrix/dependency-denial coverage; owner: build agent. | Phase +35; cumulative +35; interchange 447 -> 482 unittest cases; new owner scope 0 -> 35 unittest cases. Discovery: `env PYTHONDONTWRITEBYTECODE=1 python3 -c "import unittest; l=unittest.TestLoader(); print('interchange', l.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print('owner', l.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_owner_c115.py').countTestCases())"`. Both focused/full execution commands in Verification passed without skips. | Matched 4/4 against `git diff --name-status 8d09c91d134a7f78e40bb169bb4556e588d7915c` plus `git ls-files --others --exclude-standard`; all four File List paths; no exclusions. |
| 2026-10-14 | code-review | Complete all three independent review layers; resolve six patch groups and independently audit final diff, executed matrix coverage, ledger arithmetic and protected scope; owner: build agent; no deferred findings. | Phase +6; cumulative +41; interchange 482 -> 488 unittest cases; owner scope 35 -> 41 unittest cases. Discovery: `env PYTHONDONTWRITEBYTECODE=1 python3 -c "import unittest; l=unittest.TestLoader(); print('interchange', l.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_*.py').countTestCases()); print('owner', l.discover('tests/tooling/access_telemetry_c1_interchange', pattern='test_owner_c115.py').countTestCases())"`. Focused 41 and full 488 executions passed with zero skips; 447 + 35 + 6 = 488; external delta +0. | Matched 4/4 against `git diff --name-status 8d09c91d134a7f78e40bb169bb4556e588d7915c` plus `git ls-files --others --exclude-standard`; all four File List paths; no exclusions. |

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-20.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-20.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Offline registration inspection requires exactly six command receipts. The real C1.15 grammar emits three receipts per Pod plus three shared receipts, so valid multi-Pod captures cannot complete registration inspection.

**Approach:** Add explicitly dispatched `hexalith.access-telemetry.c1.fixture-command-contract/v2`, using the existing strict C1.15 command inspector. Preserve v1 behavior and return the unchanged frozen registration inspection.

## Boundaries & Constraints

**Always:** Keep v2's seven fields identical to v1. Its six ordered `purposes` are grammar kinds: context, selection, version/metadata/alpha for each observed Pod in order, then recheck. Validate exact pinned argv through `inspect_c115_command_declarations`; bind all existing Ref bytes, clean source receipts, nineteen source snapshots and budgets. Require `cleanupRequired: false`. Preserve the existing registration and independent role-policy schemas. Document v2 as an offline fixture declaration, with no owner-registration claim.

**Never:** Change v1 acceptance/refusals, owner policy or deployed lookup; reinterpret producer exclusion; execute collectors/verifiers or contact targets; change Production, sprint status, historical evidence or A41; stage, commit, push or update dependencies.

## I/O & Edge-Case Matrix

| Scenario | Input | Outcome |
| --- | --- | --- |
| Complete v2 | One, two or three Pods; matching ordered argv and source/Ref bytes | Frozen inspection, including reversed Pod order |
| Substitution | Rehashed later-Pod argv, probe, scope or reordered receipt blocks | Content-free refusal before local Git/filesystem access |
| Binding drift | Source, Ref, schema, kinds, cleanup or role mismatch | Existing bounded refusal; no inspection |
| Legacy | Existing v1 fixtures, including multi-Pod refusal | Identical behavior |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_producer_bindings.py:319` — `inspect_registration` authenticates materials, then compares six flattened purposes. Extend only command-schema dispatch; reuse strict inspection from `access_telemetry_c1_capture_semantics.py`.
- `tools/access_telemetry_c1_source_provenance.py:219` — calls registration before any local dependency. Preserve its implementation and return type.
- `tests/tooling/access_telemetry_c1_interchange/test_capture_commands.py:49` — independently authored `command_fixture`; combine its strict receipt/Pod facts with nineteen source snapshots from `test_producer_bindings.fixture_sources`.

## Tasks & Acceptance

**Execution:**

- [x] `tools/access_telemetry_c1_producer_bindings.py` — add closed v2 dispatch without altering v1 or role checks.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_registration_commands.py` — cover every matrix row with independent fixtures and counted process/network/filesystem/configuration/clock denial barriers.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_registration_provenance.py` — prove valid v2 reaches clean local corroboration and malformed v2 refuses before its dependencies.
- [x] `docs/operations/c1-producer-binding-inspection-contract.md` — document version selection, expanded grammar and unchanged assurance limits; preserve the historical manifest/results.

**Acceptance Criteria:**

- Given a clean multi-Pod capture and matching retained materials, when v2 registration and isolated local corroboration run, then both retain exact byte hashes and return inspection without gate or execution authority.
- Given another tenant/namespace/Pod or unsafe command with recomputed hashes, when v2 is inspected, then denial precedes local dependencies.
- Given existing consumers and v1 fixtures, when the affected lane runs, then compatibility, deployed refusal, Production disablement and open A41 are preserved.

## Implementation Notes

V2 explicitly dispatches to `inspect_c115_command_declarations` after the existing
source, exact Ref, registration-field and shared-budget checks. V1 keeps its
six-receipt flattened-purpose comparison and existing refusals. Both versions
keep the seven command fields, six ordered kinds, false cleanup requirement,
unchanged independent role policy and frozen `RegistrationInspection` surface.
No deployed entry or execution authority is introduced.

Independent fixtures combine `test_capture_commands.command_fixture` with all
nineteen retained snapshots and source receipts from `test_producer_bindings`.
Positive cases cover all one/two/three-Pod observation permutations and exact
retained bytes. Cross-tenant/scope/Pod denial evidence is
`test_every_rehashed_argument_including_later_pods_refuses`,
`test_probe_scope_unsafe_verb_and_cross_pod_substitution_refuse`,
`test_rehashed_target_identity_and_image_pin_drift_refuse`, and
`test_v2_rehashed_later_pod_commands_refuse_before_every_local_dependency`.
Counted barriers cover filesystem, process, network, configuration and clocks,
including prebound aliases and local provenance entry points. Successful local
corroboration uses disposable clean Git repositories only. These tests carry
forward the denial-before-dependency pattern of Stories 20.2/24.3; they provide
no live target observation, owner-registration claim or gate credit.

The original `baseline_commit` is preserved. The eleven unrelated committed
paths below were already present at current-start HEAD
`42b4dc4d58731d4e9ee777285ba1f65f26e4a0c0`; they belong to Jérôme Piquot's
module/clock readiness commits
`a2825bbf7d5da9c71b4f7096032fad67b03aa74d` and
`7034b839791fd8dbe0c6aff50b907fbecd90701a`. They are excluded from this spec's
cumulative changed-file set and Python test deltas. The earlier create row's
one-file result describes its bounded ownership set; a raw comparison against
the older baseline additionally includes that pre-existing committed work.
The current-start HEAD is an additional preservation comparison, not a
replacement baseline. Sprint status, Production disablement, historical
evidence and open A41 remain unchanged.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Route | Verified evidence |
| --- | --- | --- | --- |
| Blind 1: incomplete prebound dependency scan | medium | patch | Reproduced a prebound `time.perf_counter` call returning a float with zero barrier counts. The shared harness denies that dependency, but the new bindings/provenance alias scan omits it; extend that scan and its sentinel checks. |
| Blind 2: successful corroboration process barrier | medium | patch | The new positive provenance case patches sockets/HTTP and `os.system`, while allowing every `subprocess.Popen` launch. Actual provenance currently emits only fixed local Git commands; assert that closed process/environment grammar in the v2 positive case so a collector/target process regression cannot escape. |
| Blind 3: unknown-schema fallback control | low | patch | Unknown-version cases all use two Pods, and v1 refuses those too. A clean one-Pod v1 control accepts; include it when checking unknown-version refusal to distinguish closed dispatch from fallback. |
| Blind 4: arbitrary renamed-Pod fixture | low | rejected | Samples use three fixture names, but the unchanged strict inspector derives all names directly from observations and the v2 wrapper introduces no Pod-name constant. All observation permutations and cross-Pod substitutions are covered. Additional source/receipt renaming machinery supplies negligible protection for this dispatch-only change. |
| Blind 5: Kubernetes clock verifier settings | high | rejected outside intent | Confirmed the earlier clock health-check requires both lifecycle verifier settings, absent from the clock Deployment; its startup/readiness probes call `/ready`. This is committed module/clock work, excluded from the offline registration intent and its explicit runtime/Production preservation boundary. Preserve it here as a separate-owner follow-up, with no fix or qualification credit in this build. |
| Blind 6: malformed key and missing epoch clock cases | low | rejected outside intent | The prior clock theory lacks those three cases, although the decoder is inside its fail-closed catch and missing configuration returns unhealthy. This concerns earlier C# readiness work, outside the offline command-inspection intent. |
| Blind 7: wall-clock source fixture scheduling | medium | rejected outside intent | The prior handler samples `UtcNow` separately with 50ms intervals; a scheduling gap can remove their required majority overlap. This earlier C# fixture is outside the offline registration intent and is preserved. |
| Blind 8: reminder state bookkeeping fixture | low | rejected outside intent | The prior reminder test deliberately lacks actor state and expects the post-purge exception; it proves disablement and the remaining record, but cannot prove successful persisted bookkeeping. That runtime test is outside this command-inspection intent. |
| Blind 9: first retry terminal finalization | low | rejected outside intent | The earlier worker test leaves completion state null; `TryFinalizeRetryAsync` then returns false. Its assertions prove second-record disablement, without proving completed first-record disposition. This prior worker behavior is outside the offline registration intent. |
| Blind 10: temporary log references | low | rejected | Raw logs are temporary; the tracked Verification section retains dated exact commands, results and counts. The suggested fix edits this build's spec, which the review workflow expressly rejects as a finding-driven fix. No durable-log authority is claimed. |
| Edge 1: Kubernetes clock verifier settings | high | rejected outside intent | Independently traced the same required-setting guard and absent Deployment environment. The earlier committed runtime change is outside the offline registration intent; retain separate ownership and no Production mutation. |
| Verification 1: Kubernetes clock verifier settings | high | rejected outside intent | Reviewer read the readiness tests and rendered the Production overlay: telemetry has the verifier settings and the clock does not. The test injects them rather than consuming deployed clock configuration. This independently confirmed earlier runtime defect remains outside the approved offline intent. |

All three review layers completed before triage. Findings were classified individually
before grouping; the three surviving test-harness/control defects have separate
root causes and receive direct test-only patches. No findings are deferred by this
build, and no outside-intent file or historical evidence is modified.

## Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_registration*.py' -v` — focused positive, denial and compatibility checks pass.
- Same command without `-p 'test_registration*.py'` — full affected lane passes without skips.
- `git diff --check` and story-key file-scope/readiness gates — only declared paths, protected state unchanged.

Executed offline on 2026-10-13: the focused command above passed 34 tests in
7.488s; the full command without `-p 'test_registration*.py'` passed 447 tests
in 124.598s. Both returned `OK` with zero failures, errors or skips. Logs are
retained at `/tmp/c1-registration-v2-focused-tests.log` and
`/tmp/c1-registration-v2-interchange-tests.log` for the review handoff.

`git diff --check` exited zero. The following gates selected this bounded
standalone artifact explicitly, using the five changed paths recorded in File
List; they do not claim readiness for the umbrella Story 27.4:

- `python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-20 --changed-files-file /tmp/c1-registration-v2-changed-files.txt` — exit 0; final line `Story file scope validation passed.`
- `python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-20 --changed-files-file /tmp/c1-registration-v2-changed-files.txt` — exit 0; final line `Story review readiness validation passed.`

The changed-path receipt was derived from `git diff --name-only
42b4dc4d58731d4e9ee777285ba1f65f26e4a0c0` plus `git ls-files --others
--exclude-standard`. An additional read-only preservation comparison against
that HEAD found all twelve manifest paths unchanged and verified the historical
manifest/results section and frozen intent are unchanged. HEAD and root
gitlinks remain unchanged. No staging, commits, pushes or dependency updates
were performed. Implementation is complete; subsequent review owns status
advancement. Production, sprint status, historical evidence and A41 receive no
new acceptance credit.

The workflow's intermediate `in-review` label was rejected by the repository
readiness gate as unrecognized. This artifact uses the repository's canonical
`review` label for the same phase, without synchronizing the umbrella sprint
story. Final completion remains limited to this bounded spec.

Review patches completed offline: the alias scan now covers the shared denial
set and counts a prebound `perf_counter` sentinel; successful v2 provenance
allows only exact local Git argv/environment/launch options; unknown-schema
refusals use an accepting one-Pod v1 control. The edited-file run passed all
34 tests in 6.069s; discovery remains unchanged. Final full verification and the
code-review ledger are recorded below.

Final review verification on 2026-10-13: the full affected command passed
447 tests in 120.796s, zero failures/errors/skips, with its log at
`/tmp/c1-registration-v2-final-interchange-tests.log`. All nineteen new matrix
methods appear as `ok` in that final run. Independent live discovery returned
447/16/18/34 for the affected lane/command scope/provenance scope/focused lane.
All twelve review findings received an individual verdict, and all three
in-scope patches are applied and verified. No deferred entry is created.

Final preservation checks compare the five-path working set against current-start
HEAD, verify all twelve protected manifest paths and the historical manifest/results
section, and compare the frozen intent with its committed approved bytes. All
pass. The umbrella sprint story remains `in-progress`; this spec alone completes.
The earlier Kubernetes clock readiness finding remains explicitly recorded above
for its module/clock owner. No outside-intent runtime change is included.

The final bounded file-scope and review-readiness gates both returned exit 0
with `Story file scope validation passed.` and
`Story review readiness validation passed.`; `git diff --check` also returned
exit 0. Review readiness was checked at canonical `review` before the final
`done` transition. The frozen intent forbids staging, commits and sprint changes,
so this completed spec does not run the generic workflow's commit or umbrella
status synchronization actions.

## File Scope

**Allowed to modify:**

- `tools/access_telemetry_c1_producer_bindings.py`
- `tests/tooling/access_telemetry_c1_interchange/test_registration_commands.py`
- `tests/tooling/access_telemetry_c1_interchange/test_registration_provenance.py`
- `docs/operations/c1-producer-binding-inspection-contract.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-20.md`

## File List

- `tools/access_telemetry_c1_producer_bindings.py`
- `tests/tooling/access_telemetry_c1_interchange/test_registration_commands.py`
- `tests/tooling/access_telemetry_c1_interchange/test_registration_provenance.py`
- `docs/operations/c1-producer-binding-inspection-contract.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-20.md`

### File List Exclusions

- `module/hexalith.module-manifest.v2.json` — owner: Jérôme Piquot; pre-existing module/clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d` and `7034b839791fd8dbe0c6aff50b907fbecd90701a`, outside this spec.
- `src/Hexalith.Memories.AccessTelemetry.Clock/ClockSigningReadinessHealthCheck.cs` — owner: Jérôme Piquot; pre-existing clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d`, outside this spec.
- `src/Hexalith.Memories.AppHost/Program.cs` — owner: Jérôme Piquot; pre-existing module/clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d`, outside this spec.
- `tests/Hexalith.Memories.AccessTelemetry.Tests/Clock/ClockSigningReadinessHealthCheckTests.cs` — owner: Jérôme Piquot; pre-existing clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d`, outside this spec.
- `tests/Hexalith.Memories.AccessTelemetry.Tests/Clock/ConfiguredUtcSourceHandler.cs` — owner: Jérôme Piquot; pre-existing clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d` and `7034b839791fd8dbe0c6aff50b907fbecd90701a`, outside this spec.
- `tests/Hexalith.Memories.AccessTelemetry.Tests/Clock/InvalidSigner.cs` — owner: Jérôme Piquot; pre-existing clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d`, outside this spec.
- `tests/Hexalith.Memories.AccessTelemetry.Tests/Clock/StaleSource.cs` — owner: Jérôme Piquot; pre-existing clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d`, outside this spec.
- `tests/Hexalith.Memories.AccessTelemetry.Tests/Lifecycle/AccessTelemetryRetentionDisableTests.cs` — owner: Jérôme Piquot; pre-existing clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d`, outside this spec.
- `tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs` — owner: Jérôme Piquot; pre-existing module/clock work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d` and `7034b839791fd8dbe0c6aff50b907fbecd90701a`, outside this spec.
- `tests/Hexalith.Memories.Server.Tests/Hosting/StartupWorkerDisableRegistrationTests.cs` — owner: Jérôme Piquot; pre-existing workspace work in `7034b839791fd8dbe0c6aff50b907fbecd90701a`, outside this spec.
- `tests/Hexalith.Memories.Server.Tests/NaturalLanguage/NaturalLanguageEmbeddingRetryHostedServiceTests.cs` — owner: Jérôme Piquot; pre-existing workspace work in `a2825bbf7d5da9c71b4f7096032fad67b03aa74d`, outside this spec.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-13 | create-story | Prepare versioned command inspection; owner: current build agent. Offline reproduction: v1 returns inspection for one Pod; two/three Pods refuse `command-contract-unsupported`. No live observation or gate credit. | Phase +0, cumulative +0; interchange 428 -> 428 unittest methods. New command-test scope baseline 0 methods. Command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1_interchange').countTestCases())"` — 428. | Matched 1/1 against `git diff --name-status 24b1fa7408eabc1db24b7536fd35f575c7a572a7` plus `git ls-files --others --exclude-standard`: this spec only, no exclusions. |
| 2026-10-13 | dev-story | Implement explicit v2 strict grammar dispatch, independent multi-Pod/source/Ref fixtures, counted dependency denial and isolated local corroboration; document unchanged assurance limits. Owner: current implementation agent. No live observation or gate credit. | Phase +19, cumulative +19; interchange 428 -> 447 unittest methods. New `test_registration_commands.py` scope 0 -> 16 methods (+16); `test_registration_provenance.py` 15 -> 18 methods (+3); focused registration scope 15 -> 34 methods (+19). External Python discovery delta +0. Evidence: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange',pattern='test_registration_commands.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange',pattern='test_registration_provenance.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange',pattern='test_registration*.py').countTestCases())"` — 447, 16, 18, 34. | Matched 5/5 against `git diff --name-status 24b1fa7408eabc1db24b7536fd35f575c7a572a7` plus `git ls-files --others --exclude-standard`, excluding exactly the eleven named pre-existing committed paths above. Additional `git diff --name-status 42b4dc4d58731d4e9ee777285ba1f65f26e4a0c0` plus untracked inventory contains only the five declared paths. |
| 2026-10-13 | code-review | All three independent review layers and all in-scope chunks completed. Owner: current build reviewer. Classified all twelve findings; applied three direct test-only corrections, rejected the negligible renamed-Pod suggestion, spec-edit suggestion and earlier outside-intent findings. No deferred entries; earlier clock deployment defect retains separate ownership. Final matrix audit and preservation checks pass. | Phase +0, cumulative +19; interchange 447 -> 447 unittest methods; command scope 16 -> 16; provenance 18 -> 18; focused registration 34 -> 34. External Python delta +0. Exact discovery: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1_interchange').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange',pattern='test_registration_commands.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange',pattern='test_registration_provenance.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_interchange',pattern='test_registration*.py').countTestCases())"` — 447, 16, 18, 34. Final full lane: 447 passed, zero failures/errors/skips; focused patches: 34 passed. | Matched 5/5 against `git diff --name-status 24b1fa7408eabc1db24b7536fd35f575c7a572a7` plus `git ls-files --others --exclude-standard`, excluding the eleven named pre-existing committed paths. Additional current-start comparison `git diff --name-status 42b4dc4d58731d4e9ee777285ba1f65f26e4a0c0` plus untracked inventory equals File List exactly. No generated or session artifact enters scope. |

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-19.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-19.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The PG2 C1.15 producer hashes kubectl stdout and stderr, then discards their exact bytes. The retained-output inspector has no producer-owned files to inspect.

**Approach:** Retain safe streams in a private, packet-bound sidecar and read them through `inspect_c115_retained_streams`.

## Boundaries & Constraints

**Always:** Apply only to PG2 C1.15. Preserve the closed v2 packet, neutral gate fields and PG1/C1.16 behavior. Retain untrimmed bytes, including empty stderr. Require an owner-only evidence root and a fresh per-capture sidecar named `<packet filename>.streams/`, containing only `manifest.json` and zero-padded indexed `.stdout`/`.stderr` pairs. The closed manifest binds packet SHA-256, receipt order and stream hashes. Keep 1 MiB per stream and 32 MiB aggregate. Writer and reader require exclusive creation, regular single-link files, no symlinks, stable identities, bounded reads and exact-byte readback. Publish an observed packet only with a complete sidecar.

**Never:** Contact a target during offline reading; infer execution, provenance or authority from matching bytes; print or stage raw streams; alter deployed refusals, Production state, story status or A41; commit, push or update dependencies.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Complete | Safe fake outputs for 1–3 Pods | Neutral v2 packet; private sidecar; frozen inspection | No gate claim |
| Incomplete | Missing, surplus or cross-packet files | No inspection | Content-free refusal |
| Tampered | Bytes/hash drift or file race | No inspection | No stale result |
| Unsafe | Secret, invalid UTF-8, size or custody failure | No observed inspectable pair | Bounded refusal |
| Legacy | PG1 or C1.16 invocation | Existing packet/output behavior | No new sidecar requirement |

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1.ps1:166,558,1125` — transient streams, packet writer and publication; retain validated bytes before disposal.
- `tools/access_telemetry_c1_capture_streams.py:407` — existing pure semantic/hash inspector; keep it free of I/O.
- `tools/access_telemetry_c1_owner_custody.py:30` and `tools/access_telemetry_c1_owner_dispatch.py:142` — private, non-following read pattern; preserve owner semantics.

## Tasks & Acceptance

**Execution:**

- [x] `tools/verify-access-telemetry-c1.ps1` — write validated pairs and closed manifest before publishing the packet; refuse unsafe custody or incomplete retention with no observed inspectable packet.
- [x] `tools/access_telemetry_c1_retained_files.py` — add `inspect_c115_retained_files(packet_path, *, custody_root)`: safely read the private packet and exact sidecar, validate the manifest/pair set and final readback, then call the pure inspector. Return inspection only.
- [x] `tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py` and `tests/tooling/access_telemetry_c1_interchange/test_capture_retained_files.py` — cover the matrix, limits, races and unchanged legacy behavior with fake kubectl and offline dependency barriers.
- [x] `docs/operations/c1-retained-output-inspection-contract.md` and `docs/operations/access-telemetry-c1-pg2-c1-15-contract.md` — document exact layout, private handling, reader API, refusals and proof limits.

**Acceptance Criteria:**

- Given a safe fake PG2 C1.15 run, when read back, then exact bytes reproduce each receipt and observation without adding v2 fields.
- Given any missing, unsafe, changed or substituted input, when offline readback runs, then it returns no inspection and performs no target call.
- Given protected consumers and status files, when tests pass, then deployed refusals, Production disablement and A41 remain unchanged.

## Implementation Notes

Only PG2 C1.15 retains validated original target streams. The embedded Linux
writer holds descriptor-relative custody, creates private artifacts exclusively,
validates receipt hashes and the closed manifest, checks exact readback, and
publishes the observed packet only after the complete sidecar exists. It applies
strict raw/decoded credential and JSON safety before retention. The Python file
reader reuses the unchanged owner descriptor checks and pure semantic inspector.
PG1/C1.16 and the existing pure/owner APIs retain their behavior.

The writer requires Linux `statx`; the reader requires POSIX custody operations.
OS resource failures refuse without inspection, including descriptor exhaustion
with unusually large artifact sets. Private safe orphan sidecars require the
contract's owner handling procedure. Matching bytes confer no execution,
provenance, freshness, authority or gate credit.

No target was contacted outside fake transports. No raw stream was printed or
staged. Parent story/status, deployment refusals, Production disablement and A41
were preserved; the 53-file protection receipt is
`/tmp/story-27-4-streams-protected-sha256.json`. Initial mixed-source or incomplete
producer runs are excluded from verification; the final complete runs below are
authoritative for this slice. Changes remain uncommitted under the frozen scope.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Route | Evidence / decision |
| :--- | :--- | :--- | :--- |
| B1 | high | patch | SafeScan catches recognizable-fragment JsonException and continues; reproduced malformed named credential JSON is written in an observed sidecar. Refuse that existing failed parse branch before retaining bytes. |
| B2 | medium | patch | SafeTree enumerates object properties without checking decoded-key uniqueness; reproduced duplicate diagnostics are published and then refused by the pure reader. Add the missing uniqueness check. |
| B3 | medium | patch | The existing MaxDepth=30 parse throws for a 31-level fragment, but the catch continues. The writer publishes bytes the reader refuses; the failed-parse correction covers this outcome. |
| B4 | high | patch | SafeTree has no numeric-validation branch and failed NaN parses are ignored. Reproduced overflow and credential-bearing nonfinite fragments are published; validate existing numeric nodes and refuse failed candidate parses. |
| B5 | medium | patch | A numeric JsonElement can retain a 381-character integer lexeme; the pure reader caps it at 380. Add that existing numeric-node limit before retention. |
| B6 | low | reject | Per-artifact ancestor chains can exceed an OS descriptor limit for a 30-Pod fixture. The refusal is bounded and returns no inspection. This uncommon replica/resource combination does not justify a new shared-descriptor implementation in the bounded 1–3 Pod slice; unsupported resource availability remains fail-closed. |
| B7 | medium | patch | The writer permits an evidence root whose fresh packet path exceeds the unchanged 512-character canonical reader limit. Reproduced publication succeeds and readback refuses; check the generated-path budget before target calls. |
| B8 | medium | patch | Writer disposal is outside publication error handling. A demonstrated cleanup failure can escape unsanitized after creating a packet. Make cleanup best-effort across all owned descriptors and handle its refusal within the bounded publication policy. |
| B9 | false | reject | The frozen slice and both contracts promise current exact-byte readback and private custody, not crash durability, certified retention or power-loss recovery. Loss of directory names would make the reader refuse; no documented crash-durability guarantee is violated. |
| B10 | low | patch | The new contract explicitly permits private safe orphan sidecars but gives no handling steps. Add direct operational instructions to distinguish incomplete orphans from complete packet/sidecar pairs and preserve current status authority. |
| E1 | high | patch | Reproduced incomplete named credential fragments reach the same ignored JsonException branch as B1. Their nonempty credential values are retained; refuse before persistence. |
| E2 | high | patch | Reproduced U+001C–U+001F separators are whitespace for Python credential patterns but not the copied .NET patterns. Normalize those characters for safety scanning only, preserving original bytes. |
| E3 | medium | patch | Reproduced safe duplicate/nonfinite diagnostic JSON is published but cannot be inspected. Existing parse/property/numeric checks must match the pure reader refusal boundaries. |
| V1 | medium | patch | Verified regression gap: no test forces publication failure after creating the packet. Add end-state assertions that rollback removes the owned packet and preserves a substituted name. |
| V2 | medium | patch | Verified regression gap: current producer budget tests exceed 32 MiB in streams alone, before packet accounting. Add a case that fits collection but exceeds publication only when packet bytes are charged. |

## Design Notes

`manifest.json` has exactly `schemaVersion`, `captureSha256` and `receipts`. Each receipt has exactly `index`, `purpose`, `stdoutSha256` and `stderrSha256`; `index` is zero-based packet order. Stream filenames are four-digit indexes such as `0000.stdout` and `0000.stderr`. Hash the packet's original bytes and each stream's original bytes. Reject extra files. The 32 MiB inspector budget charges packet plus all stream occurrences; the manifest has its own 1 MiB cap.

## Verification

**Commands:**

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'pg2_runtime_control_plane_identity_test.py' -v` — fake producer cases pass.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v` — affected offline cases pass with no skips.
- `git diff --check` and story-key file-scope/readiness checks — declared files only; protected bytes unchanged.

## File Scope

**Allowed to modify:**

- `tools/verify-access-telemetry-c1.ps1`
- `tools/access_telemetry_c1_retained_files.py`
- `tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py`
- `tests/tooling/access_telemetry_c1_interchange/test_capture_retained_files.py`
- `docs/operations/c1-retained-output-inspection-contract.md`
- `docs/operations/access-telemetry-c1-pg2-c1-15-contract.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-19.md`

## File List

- `tools/verify-access-telemetry-c1.ps1`
- `tools/access_telemetry_c1_retained_files.py`
- `tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py`
- `tests/tooling/access_telemetry_c1_interchange/test_capture_retained_files.py`
- `docs/operations/c1-retained-output-inspection-contract.md`
- `docs/operations/access-telemetry-c1-pg2-c1-15-contract.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-19.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-13 | create-story | Adopt the phase ledger for this approved bounded slice; owner: Administrator. Preserve existing baseline revision and frozen intent. | Adoption phase +0, cumulative +0. Baseline: 26 producer unittest methods and 408 interchange unittest methods. Exact discovery command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1', pattern='pg2_runtime_control_plane_identity_test.py').countTestCases()); print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1_interchange').countTestCases())"`. No historical delta reconstructed. | Matched 1/1 against `git diff --name-status ec6b6c93787494cd0a1521fd3b542cb7d372837f` plus `git ls-files --others --exclude-standard`: this specification only; no exclusions. |
| 2026-10-13 | dev-story | Implement the private exact-byte writer, reader, regression matrix and operations contracts. Focused reader, producer roundtrip/legacy, credential-safety and budget cases passed. Full specified lanes are running; no pending execution result is claimed passed. | Producer phase +8, cumulative +8: 26 -> 34 unittest methods. Interchange phase +20, cumulative +20: 408 -> 428 unittest methods. New reader scope: 0 -> 20 methods. Exact discovery command is the create-story command above, rerun after implementation. Required execution logs pending: `/tmp/story-27-4-retention-producer-final.log` and `/tmp/story-27-4-retention-interchange-final.log`; owner: current build agent; consequence: final verification/completion held; reopen trigger: both commands finish successfully with zero skips. | Matched 7/7 against `git diff --name-status ec6b6c93787494cd0a1521fd3b542cb7d372837f` plus `git ls-files --others --exclude-standard`; the seven File List paths, no exclusions. |
| 2026-10-13 | code-review | Finish blind, edge-case and verification-gap review; record all 15 findings, apply all 13 selected corrections and reject two documented claims. Add five producer regression methods and verify the final patched tree. Nothing deferred. | Producer phase +5, cumulative +13: 34 -> 39 unittest methods; 39 passed in 684.569s, exit 0, no failures/errors/skips. Command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'pg2_runtime_control_plane_identity_test.py' -v > /tmp/story-27-4-retention-root-final-producer.log 2>&1`. Interchange phase +0, cumulative +20: 428 -> 428 unittest methods; 428 passed in 106.448s, exit 0, no failures/errors/skips. Command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v > /tmp/story-27-4-retention-root-final-interchange.log 2>&1`. New reader scope unchanged at 20 methods, all executed in the interchange lane. Exact create-story discovery command rerun: 39 and 428. | Matched 7/7 against `git diff --name-status ec6b6c93787494cd0a1521fd3b542cb7d372837f` plus `git ls-files --others --exclude-standard`; the exact seven File List paths, no exclusions. Frozen intent preserved and all 53 protected hashes unchanged. |

## Final Verification Record

- Producer command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'pg2_runtime_control_plane_identity_test.py' -v > /tmp/story-27-4-retention-root-final-producer.log 2>&1` — 39 methods passed, 684.569s, exit 0; zero failures/errors/skips.
- Offline command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v > /tmp/story-27-4-retention-root-final-interchange.log 2>&1` — 428 methods passed, 106.448s, exit 0; zero failures/errors/skips.
- Discovery command in the adoption row rerun after review: 39 producer and 428 interchange methods. Producer baseline 26 + development 8 + review 5 = 39. Interchange baseline 408 + development 20 + review 0 = 428.
- All five frozen matrix rows are covered by executed passing tests: exact one/two/three-Pod and private-sidecar roundtrips; missing/surplus/cross-packet inputs; byte/name/permission and coarse-metadata races; credential/UTF-8/size/custody refusals; PG1/C1.16 compatibility.
- All 15 review rows were triaged individually. Safety parsing/whitespace, generated-path limits, bounded cleanup, owned-packet/substituted-name rollback, packet-inclusive aggregate accounting and orphan handling corrections are complete. No finding was deferred.
- `git diff --check` — exit 0. Story-key file-scope/readiness gates cover all seven declared paths. Parent story/status and A41 receive no completion transition or gate credit.

Final gate commands (exit 0):

- `python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-19 --changed-files-file /tmp/story-27-4-retention-changed-files.txt` — `Story file scope validation passed.`
- `python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-19 --changed-files-file /tmp/story-27-4-retention-changed-files.txt` — `Story review readiness validation passed.`

The rendered workflow's transient `in-review` spelling is not accepted by the
repository readiness validator; its final `done` spelling is. The final bounded
spec alone is done. Parent sprint/story status is preserved, and no commit,
push, dependency update, live gate pass or A41 transition was performed.

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-18.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-18.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Exact C1.15 command declarations still permit correctly rehashed output receipts whose contents contradict the observations.

**Approach:** Add pure inspection of caller-supplied retained stdout/stderr bytes, binding every command receipt and deriving the declared observations from those outputs.

## Boundaries & Constraints

**Always:** Reuse strict command inspection and PG2 pins. Hash untrimmed bytes; trim only for producer-compatible parsing. Limit each stream to 1 MiB and capture plus all stream occurrences to 32 MiB. Check strict UTF-8, depth-30 JSON, duplicate decoded keys and raw/decoded credential safety throughout, including stderr. Support harmless extra fields/finite numbers. Return frozen consistency data and content-free refusals.

**Never:** Perform filesystem/process/network/configuration/clock access. Change existing APIs, deployed refusals, producers, registries, consumers, sprint/history or A41. Claim execution, provenance, custody, authority or gate acceptance. Commit, push or update dependencies. Separate owner inspection uses `dispatch_owner_run_files` without execution authority.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected behavior | Refusal |
| --- | --- | --- | --- |
| Complete | One immutable pair per command, exact hashes and consistent contents | Frozen result retaining exact capture and stream bytes | No acceptance flags |
| Missing/drift | Missing, duplicate, surplus, reordered, mutable or hash-mismatched streams | No inspection | Content-free code |
| Contradiction | Rehashed foreign context/Pod/UID/image, runtime, metadata or alpha | No inspection | Content-free code |
| Unsafe | Invalid UTF-8, malformed/duplicate/deep JSON, escaped credentials, excess bytes | No inspection | No raw error context |
| Stable recheck | Reordered frames and harmless annotations/timestamps | Match stable Running identities | Changed identity refuses |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_capture_semantics.py` — reuse `inspect_c115_command_declarations`.
- `tools/verify-access-telemetry-c1.ps1` — authoritative parsing; read only.
- `tools/access-telemetry-c1-component-backend.ps1` — credential scanning; read only.
- `tests/tooling/access_telemetry_c1_interchange/test_capture_commands.py` — declarations/producer harness.

## Tasks & Acceptance

**Execution:**

- [x] `tools/access_telemetry_c1_capture_streams.py` — add frozen `C115CommandStreams(purpose, stdout, stderr)`, `C115StreamInspection` and `inspect_c115_retained_streams(snapshot, streams)`. Require an exact tuple in receipt order and built-in bytes. Retain snapshot/streams/Pod names/command count; omit raw content from representations.
- [x] `tools/access_telemetry_c1_capture_streams.py` — derive context, complete initial Running Pod identities/order, version, metadata and booleans; compare all observations/projection hashes. Parse successive `[metadata,status]` frames. Match rechecked Running identities by name, UID, app label, deletion, Ready and lifecycle/daprd names/readiness/raw images; ignore incidental metadata/non-Running identities. Support either scheduler spelling, refuse both; compare duplicate-free arrays using producer semantics. Permit safe nonempty stderr.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_capture_streams.py` — cover the matrix, 1/2/3 Pods/order, later-Pod/completeness negatives, rehashed contradictions, exact bytes/budgets, immutability and counted dependency barriers. Discover actual offline producer compatibility for framing/trimming, diagnostics, extra numbers and rechecks.
- [x] `docs/operations/c1-retained-output-inspection-contract.md` — document API/limits, refusals, compatibility and remaining acquisition/custody/registration.

**Acceptance Criteria:**

- Given rehashed contradictory outputs, when inspected, then declaration inspection succeeds and retained-output inspection refuses.
- Given consistent outputs, when inspected, then exact bytes/counts remain immutable without authority.
- Given the baseline, when tests and three review layers finish, then legacy behavior remains intact, 27.4 in-progress, Production disabled and A41 open.

## Implementation Notes

No intent gaps or irreversibles; four-file footprint. Live actions/publication need separate plans. Approved by the owner with “approve and continue” on 2026-10-13. This delegated implementation runs this spec within the existing Build workflow.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Evidence and disposition |
| --- | --- | --- |
| BH1 overlapping fragments | medium | Parent reproduced inspection of an unmatched-quote diagnostic with an earlier harmless object followed by a credential pair or duplicate JSON keys. Patch inspection of every overlapping recognizable fragment. |
| BH2 malformed overlap | medium | Parent reproduced inspection for incomplete/malformed recognizable objects hidden by a diagnostic quote. Patch strict refusal for these observed fragments while preserving harmless literal prose. |
| BH3 standalone nonfinite | medium | Parent reproduced bare NaN, Infinity and 1e9999 stderr returning inspection. Patch bounded standalone-number inspection, retaining safe prose. |
| BH4 quoted prose | medium | Parent reproduced refusal of ordinary quoted backslash prose; the reviewer verified the unchanged producer accepts it. Patch token scanning to ignore non-JSON quoted prose after raw safety scanning. |
| BH5 integer configuration | medium | Parent reproduced a 700-digit extra integer changing verdict at Python digit limits 4300/640. Local ConvertFrom-Json accepts lexemes of at most 380 characters including minus and refuses longer integers. Patch deterministic producer-compatible lexical bound and boundary tests. |
| BH6 array-order wording | low | Unsorted rehashed declarations inspect by intentional exact-membership comparison without ambient culture. Producer sort order is not established. Directly clarify the contract that declared projection order is hash-bound but no locale normalization is independently proved; preserve the approved membership implementation. |
| BH7 empty credential pairs | medium | Parent reproduced inspection of name token with empty list/object value; reviewer verified producer refusal. Patch the distinct non-null non-string pair rule, retaining harmless empty direct credential fields. |
| BH8 surplus cardinality | medium | Code walks all surplus pair objects and allocates their purpose tuple before mismatch. Patch exact tuple cardinality immediately after the declaration prerequisite; test early refusal without traversing surplus contents. |
| BH9 affirmative alpha coverage | medium | Existing successful independent and actual-producer fixtures declare only false/false, allowing an affirmative-only rejection regression to escape. Patch true/true and false/true successful cases, including later Pods and actual producer output. |
| EC1 array nonfinite | medium | Parent reproduced [NaN] and [Infinity] stderr returning inspection because the fragment-start matcher omits those constants. Patch those observed candidate forms; same nonfinite-recognition family as BH3. |
| EC2 case-varied pairs | medium | Parent reproduced NAME/VALUE credential-pair bytes returning inspection, contrary to the producer case-insensitive property lookup. Patch case-insensitive pair-key matching and both-stream fixtures. |
| P1 diagnostic suffix scans | medium | Parent metered 8,192 diagnostic bytes: 4,238 candidate searches examined 8,401,806 suffix characters. Repeated quoted prose causes quadratic work within the accepted byte limit. Patch monotonic candidate traversal and deterministic work-budget coverage. |

## Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_capture*.py' -v`
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v`
- `git diff --check`; explicit slice-key file-scope/readiness checks; compare protected bytes with baseline.

## File Scope

**Allowed to modify:**

- `tools/access_telemetry_c1_capture_streams.py`
- `tests/tooling/access_telemetry_c1_interchange/test_capture_streams.py`
- `docs/operations/c1-retained-output-inspection-contract.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-18.md`

## File List

- `tools/access_telemetry_c1_capture_streams.py`
- `tests/tooling/access_telemetry_c1_interchange/test_capture_streams.py`
- `docs/operations/c1-retained-output-inspection-contract.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-18.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| --- | --- | --- | --- | --- |
| 2026-10-13 | create-story | Prepare additive retained-output consistency inspection. | Phase +0, cumulative +0; 369 -> 369 unittest methods. Full Verification command: 369 passed in 72.694s, exit 0, zero failures/errors/skips; /tmp/story-27-4-retained-streams-create-before.log. No test edits. | Matched 1/1: git diff --name-status 47187a8acdda52b56b110adee4067173872161ee plus git ls-files --others --exclude-standard; draft only, no exclusions. |
| 2026-10-13 | dev-story | Implement retained streams, independent fixtures and producer compatibility; parent corrects raw decoder exception contexts and strengthens all contradiction assertions. | Full Verification command: phase +31, cumulative +31; 369 -> 400 unittest methods; 400 passed in 87.606s, zero failures/errors/skips, exit 0, /tmp/story-27-4-retained-streams-dev-full.log. Capture Verification command: phase +31, cumulative +31; mapped baseline 46 -> 77 methods; 77 passed in 40.620s, exit 0, /tmp/story-27-4-retained-streams-dev-capture.log. Context correction strengthens existing methods, phase +0. | Matched 4/4 against git diff --name-status 47187a8acdda52b56b110adee4067173872161ee plus git ls-files --others --exclude-standard; four declared files, no exclusions. |
| 2026-10-13 | code-review | Complete all three review layers and all twelve selected corrections; add eight regression methods, including producer affirmative alpha/integer/prose compatibility and deterministic work checks. | Full Verification command: phase +8, cumulative +39; 400 -> 408 unittest methods; 408 passed in 107.549s, exit 0, zero failures/errors/skips, /tmp/story-27-4-retained-streams-final-full.log. Capture Verification command: phase +8, cumulative +39; 77 -> 85 methods; 85 passed in 49.142s, exit 0, zero failures/errors/skips, /tmp/story-27-4-retained-streams-final-capture.log. New focused file: 31 -> 39 methods; 39 passed in 40.243s with -p test_capture_streams.py, /tmp/story-27-4-retained-streams-review-focused.log. | Matched 4/4 against git diff --name-status 47187a8acdda52b56b110adee4067173872161ee plus git ls-files --others --exclude-standard; four declared files, no exclusions. |

## Development Verification

Parent read the complete unified diff and subsequent development delta. All four tasks are implemented. Every matrix row ran in the 77-method capture lane: Complete uses one/two/three Pods and exact retention; Missing/drift uses closed-type, missing/duplicate/order and each-stream hash negatives; Contradiction covers foreign context/runtime, every initial Pod, later metadata and alpha; Unsafe covers both-stream UTF-8/JSON/depth/credential/budget refusals with null cause/context; Stable recheck covers incidental metadata/reordering and every identity/image change. The actual unchanged offline producer compatibility method ran and passed under counted dependency barriers after fixture I/O. Full affected lane passed 400 methods. Remaining formal reviews are the final acceptance step.

Focused baseline mapping: create-before.log contains exactly 46 passed runner-emitted method rows from test_capture_semantics and test_capture_commands, the complete prior test_capture*.py scope. The new module contributes 31 discovered methods; the mapped 46 + 31 = 77 is separate from full discovery 369 + 31 = 400. No external discovery delta.

## Cross-Tenant Negative Evidence

Affected surface: offline scope/Pod attribution only. test_rehashed_foreign_context_and_runtime_outputs_refuse, test_every_initial_pod_uid_label_ready_deletion_and_images_are_checked and test_metadata_foreign_id_runtime_scheduler_actor_and_features_refuse_for_later_pods all ran and passed in the exact capture Verification command (77 methods, zero failures/errors/skips). They deny foreign supplied scope/Pod/app observations before any dependency attempt. These fixtures establish no live tenant-isolation qualification. Existing tenant routing and deployed consumers remain unchanged.

## Final Reviewed Verification

All three review layers finished against reviewed diff SHA-256 `337d554004680eb2cacded981ff30b2b8f6f3c2279d19110bf9401553f24c3d2`. Twelve individual triage rows were recorded before grouping. Every selected correction is implemented; no intent gap, spec re-derivation or deferred finding remains. Parent read the complete original diff, development delta and 409-line review patch. Every original matrix row remains covered by executed passing tests.

Final exact Verification commands passed 85 capture methods in 49.142s and 408 full affected methods in 107.549s, both exit 0, zero failures/errors/skips. Independent regression additions cover overlapping fragments, nonfinite documents, diagnostic prose, deterministic integer bounds, credential pairs, immediate surplus refusal, monotonic candidate work and all permitted alpha pairs. The actual unchanged offline producer method passed for one/two/three Pods and false/false, false/true and true/true alpha pairs. Parent independently reproduced each reported parser/credential/nonfinite refusal with null cause/context and safe quoted-prose success; receipt: `/tmp/story-27-4-retained-streams-parent-review-repro.log`.

The approved frozen block and all 6,194 pre-existing tracked files remain byte-identical. Scope is exactly the four declared new files. Parent 27.4 remains in-progress, A41 stays open, and Production remains disabled. The generic workflow parent review transition and automatic local commit are superseded by the approved spec explicitly forbidding sprint/history changes and commits. Only this offline inspection slice is done; actual acquisition/custody, source eligibility, deployed registration and live gate/owner acceptance remain outstanding.

Private readback-checked receipts: `/home/administrator/.local/state/hexalith/memories/access-telemetry/retained-streams-20261013-29845f17fe3e`. The 0700 directory and 0600 files retain the original approved intent, protected-byte baseline, exact baseline/development/final logs, original reviewed diff/sources, review findings, patched diff, final source/spec snapshots and SHA-256/length manifests. This is local evidence retention without immutability or live gate credit.

Pre-review readiness check passed at in-progress with all four explicit changed-file arguments: final line `Story review readiness validation passed.` Final slice-key gates are recorded below.

Exact review-patch focused command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p test_capture_streams.py -v`; 39 methods passed in 40.243s, exit 0, zero failures/errors/skips.

Final file-scope command: `python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-18 --changed-files-file /tmp/story-27-4-retained-streams-changed-files.txt`; exit 0, `Story file scope validation passed.` Final readiness command: `python3 tools/check-story-review-readiness.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-18 --changed-files-file /tmp/story-27-4-retained-streams-changed-files.txt`; exit 0, `Story review readiness validation passed.` Cumulative comparison is skipped at done; the earlier in-progress gate and independent four-file baseline reconciliation provide the comparison evidence. `python3 tools/check-tenant-isolation-evidence.py` with the same arguments exits 0, `No tenant-isolation surface changed; evidence check is a no-op.` The explicit offline foreign-scope/Pod negatives did execute and pass in the final 85-method capture lane. `git diff --check` exits 0.

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-17.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-17.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Pinned C1.15 captures can declare correctly hashed commands that target another cluster or perform another operation.

**Approach:** Add a separate pure inspector reusing pin inspection and checking exact producer arguments and per-Pod command sequence. Return inspection data only.

## Boundaries & Constraints

**Always:** Bind exact context, namespace, selector, projection, Pod, container, executable and both fixed probes. Require context, initial selection, three commands per Pod in observation order, final recheck. Preserve immutable bytes, structural/hash/chronology checks and sanitized refusals. Reuse dispatch_owner_run_files for any current owner inspection; it grants no execution authority.

**Never:** Execute commands, read ambient configuration/time, access targets, faults, purge or publish. Alter existing APIs, deployed refusals, Production disablement, parent Story 27.4 in-progress, A41 open or history. Matching declarations prove no execution, source provenance, stream content, custody, authority, registration or gate acceptance.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Complete | Exact producer arguments, 1/2/3 Pods and any Pod order | Immutable inspection retaining exact snapshot and derived commands | No authority flags |
| Wrong meaning | Rehashed context/namespace/selector/Pod/container/probe/verb/option substitution | No command inspection | Content-free refusal |
| Wrong sequence | Same structurally valid receipts reordered, missing or surplus | No command inspection | Sequence or inherited structural refusal |
| Invalid capture | Blocked, pin mismatch, malformed/hash/chronology contradiction | No command inspection | Existing refusals preserved |
| Compatibility | Simplified structural fixtures and legacy consumers | Existing APIs behave as before | New strict API may refuse |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_capture_semantics.py` — reuse inspect_c115_observation_pins; add C115CommandInspection and inspect_c115_command_declarations.
- `tools/verify-access-telemetry-c1.ps1` — read-only grammar at 678, 683, 789, 803, 904, 939; preserves observation Pod order.
- `tools/access_telemetry_c1_interchange.py` — unchanged parse_capture validates hashes, purpose sets and chronology, not argv meaning.
- `tools/access_telemetry_c1_producer_bindings.py` — unchanged source API; one-Pod fixture registration is separate outstanding work.
- `tests/tooling/access_telemetry_c1_interchange/test_capture_semantics.py` — independent fixtures and counted denial barriers; preserve simplified-fixture tests.

## Tasks & Acceptance

**Execution:**
- [x] `tools/access_telemetry_c1_capture_semantics.py` — implement exact grammar/sequence comparison and immutable command inspection; no I/O or accepting consumer.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_capture_commands.py` — test every matrix row using independent argv fixtures, rehashed negatives, later Pods, order, immutable bytes and dependency barriers.
- [x] `docs/operations/c1-command-declaration-inspection-contract.md`, `docs/operations/c1-observation-pin-inspection-contract.md` — document API, grammar, compatibility and proof limits.
- [x] `_bmad-output/initiative-memories/evidence/tests/27-4-capture-command-verification/verification-receipts.zip` — retain exact focused/affected/review evidence and source/diff hashes.

**Acceptance Criteria:**
- Given a correctly hashed and pinned capture whose command selects a different scope or operation, when strict command inspection runs, then it refuses even though the old declaration inspector succeeds.
- Given valid commands for every declared Pod, when strict inspection runs, then its count is 3 times Pod count plus 3 and its purposes follow observation order, without acceptance or execution authority.
- Given the protected baseline, when affected tests and all three review layers finish, then legacy refusals and protected state remain unchanged and only this slice completes locally.

## Implementation Notes

No intent gaps or irreversibles. Implementation and local commit are explicitly authorized. This pure API needs no current owner record.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Evidence and disposition |
| --- | --- | --- |
| BH1 discovered integration | medium | Actual producer-to-inspector compatibility was checked only by the archived runner; normal CI discovery misses future producer literal drift. Patch by promoting that check to the existing new test file. |
| BH2 archive completion | medium | Reviewed ZIP lacks review reports and reviewed diff/spec snapshot. Patch final explicit archive inventory after review, retaining original diff/hash and each layer report. |
| BH3 wildcard archive inventory | low | Generator glob admits any matching /tmp file, so a later run can absorb stale receipts. Patch direct correction to a closed named inventory; retain only this invocation's identified evidence. |
| BH4 hardcoded runner root | low | Both archived scripts use this checkout's absolute path. Patch direct correction to repository-root CWD and document exact runner invocation. |
| BH5 Git receipt grammar wording | low | sourceCommands arguments receive inherited structural/hash checks, so rehashed Git clean arguments remain inspectable. Broad read-only grammar wording is ambiguous. Patch documentation explicitly limiting exact argv checks to kubectl; source provenance stays separate. |
| BH6 later argument lengths | medium | New negative tests substitute all positions but cover added/removed argv mainly on initial selection. Patch same tests across all command families, later Pods and final recheck. |
| BH7 strict summary order | medium | Explicit summary-order positive coverage exists for the legacy pin API only. Patch an independently reordered-summary positive case for the strict API. |
| BH8 Code Map test location | false | Code Map accurately identifies test_capture_semantics.py as the fixture/barrier source, while Tasks & Acceptance explicitly identifies test_capture_commands.py as the implementation/test destination. It does not claim the former is the new test location; reject the proposed spec-only edit. |
| EC1 archive review identity | medium | Reviewed ZIP cannot yet identify the reviewed diff or review reports. Same root cause as BH2; patch final archive without changing frozen intent. |
| VG1 discovered producer compatibility | medium | Pre-verified symbol/CI search and alpha-probe mutation demonstrate producer/inspector drift can evade ordinary discovery. Same root cause as BH1; patch the discovered actual-producer regression. |

## Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_capture*.py' -v`
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v`
- `git diff --check`; explicit spec-key scope/readiness checks; protected-path baseline comparison; pre/post commitlint.

## File Scope

**Allowed to modify:**

- `tools/access_telemetry_c1_capture_semantics.py`
- `tests/tooling/access_telemetry_c1_interchange/test_capture_commands.py`
- `docs/operations/c1-command-declaration-inspection-contract.md`
- `docs/operations/c1-observation-pin-inspection-contract.md`
- `_bmad-output/initiative-memories/evidence/tests/27-4-capture-command-verification/verification-receipts.zip`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-17.md`

## File List

- `tools/access_telemetry_c1_capture_semantics.py`
- `tests/tooling/access_telemetry_c1_interchange/test_capture_commands.py`
- `docs/operations/c1-command-declaration-inspection-contract.md`
- `docs/operations/c1-observation-pin-inspection-contract.md`
- `_bmad-output/initiative-memories/evidence/tests/27-4-capture-command-verification/verification-receipts.zip`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-17.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| --- | --- | --- | --- | --- |
| 2026-10-12 | create-story | Plan strict C1.15 command declarations under explicit repository authorization. | Phase +0, cumulative +0; 347 -> 347 unittest methods. Exact full Verification command: 347 passed, zero failures/errors/skips in 56.455s; receipt /tmp/story-27-4-capture-verification-create-before.log. | Matched 1/1 against git diff --name-status 0281b30fb2618668efa9b8904afc75e18820eed8 plus git ls-files --others --exclude-standard; this spec only, no exclusions. |
| 2026-10-12 | dev-story | Add strict grammar/ordered per-Pod inspection, twenty regression methods, API documentation and retained receipts. | Phase +20, cumulative +20; 347 -> 367 unittest methods using exact full Verification command. Before: 347 passed in 49.397s, dev-before.log; after: 367 passed in 55.879s, dev-after.log; zero failures/errors/skips. Focused capture lane: 44 methods passed in 2.353s. Existing producer regression: 1 -> 1 method, phase +0/cumulative +0 using PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'pg2_runtime_control_plane_identity_test.py' -k 'index_child_bare_and_two_pods' -v; before/after passed in 32.856s/34.039s. | Matched 6/6 against git diff --name-status 0281b30fb2618668efa9b8904afc75e18820eed8 plus git ls-files --others --exclude-standard; six declared paths, no exclusions. |
| 2026-10-12 | code-review | Complete blind, edge-case and verification-gap layers; promote actual producer integration into discovery, strengthen argv-length/summary coverage, clarify Git proof limits and seal exact archive evidence. | Phase +2, cumulative +22; 367 -> 369 unittest methods with exact full Verification command; 369 passed in 66.015s, zero failures/errors/skips, final-full.log. Focused capture lane 44 -> 46 methods, phase +2/cumulative +22 relative to its 24-method baseline; 46 passed in 15.967s, final-focused.log. Existing producer regression remains 1 -> 1 method, phase +0/cumulative +0. | Matched 6/6 against git diff --name-status 0281b30fb2618668efa9b8904afc75e18820eed8 plus git ls-files --others --exclude-standard; six declared paths, no exclusions. |

## Development Evidence

Full/focused commands are in Verification. Exact logs use /tmp/story-27-4-capture-verification- prefix and are retained in the receipt ZIP. No external discovery delta.

The separate supporting producer-inspection.py runner executed one offline integration method in 13.071s: actual PowerShell producer packets for 1/2/3 Pods passed strict inspection with 6/9/12 commands, reversed Pod order, exact bytes and zero counted dependency attempts. This supporting runner is reported separately from repository discovery arithmetic. Exact packet identities: e4d91964421e63c9f74b9fe1cf2ae5f0b54300bb7e03b54b169cfae7a193ba25 (141132 bytes), 56398716083abecedf6c387d882c0a4cfcd01a06358d6ee911d9b155a13dc783 (146647 bytes), e7b3351b2f9577b087f4dc17a5d8882d7e8a637aa7634075ee20c3150e03baea (152162 bytes). All are dirty-development offline fixtures, granting no source eligibility or live credit.

| Matrix row | Executed covering methods in CaptureCommandTests | Result |
| --- | --- | --- |
| Complete | test_one_two_three_pods_in_every_observation_order; test_exact_retained_json_bytes_are_never_reserialized; test_result_snapshot_and_derived_command_values_are_frozen | Pass; counts, sequence and frozen bytes retained. |
| Wrong meaning | test_every_argument_including_later_pods_rehashed_substitution_refuses; test_wrong_cluster_namespace_selector_projection_and_container_refuse; test_cross_pod_version_metadata_and_alpha_refuse; test_both_fixed_probe_substitutions_and_exchange_refuse; test_rehashed_verb_option_addition_removal_split_and_option_reorder_refuse | Pass; old inspectors admit consistent hashes, strict API refuses. |
| Wrong sequence | test_context_selection_per_pod_and_recheck_reorders_with_valid_chronology_refuse; test_complete_pod_blocks_must_follow_observation_order; test_missing_surplus_and_duplicate_receipts_keep_structural_refusals | Pass; reordered complete receipts or invalid sets return no command inspection. |
| Invalid capture | test_hash_and_chronology_contradictions_keep_existing_refusals; test_blocked_pin_summary_and_observation_contradictions_keep_existing_refusals; test_snapshot_schema_neutral_markers_and_malformed_inputs_keep_refusals | Pass; inherited refusals preserved. |
| Compatibility | test_simplified_structural_fixture_and_legacy_pin_api_are_unchanged; test_neutral_session_evidence_directory_timeout_and_dirty_facts_grant_no_authority | Pass; legacy API/neutral behavior retained. |

All twenty methods passed without skips in the focused and full lanes. Counted barriers apply to every strict, legacy and structural API case; deliberate prebound/ambient barrier probes also pass. Existing observation API/result ASTs match baseline. Fifty-eight protected working-byte hashes and frozen intent match snapshots; exact protected baseline diff exits 0 in protected-check.log. Parent Story 27.4 remains in-progress, Production disabled and A41 open. Current owner inspection is unnecessary for this pure API; dispatch_owner_run_files remains unchanged and inspection-only.

## Cross-Tenant Negative Evidence

Surface: offline capture scope and Pod command attribution only; no live tenant routing or dependency change. test_wrong_cluster_namespace_selector_projection_and_container_refuse, test_cross_pod_version_metadata_and_alpha_refuse and test_every_argument_including_later_pods_rehashed_substitution_refuses deny foreign scope/Pod declarations under counted no-dependency barriers. Exact focused Verification command: 44 methods passed, zero failures/errors/skips. These are offline negative fixtures, not live tenant-isolation qualification.

## Final Reviewed Verification

All three review layers completed against SHA-256 a16c41ea90312eb4b00efb2eb268e00f17e6e6903ca6b2cd22581fd8471e54b5. Ten individual findings have triage rows; duplicate root causes were grouped only after each verdict. Every selected correction is implemented. The Code Map allegation is refuted by the explicit new test task and accurate fixture/barrier mapping; no deferred work or frozen intent edit.

Parent read the complete original diff and patch delta. Final focused command: 46 unittest methods passed in 15.967s; final affected command: 369 passed in 66.015s; zero failures/errors/skips, exit 0. Added review methods test_summary_array_reordering_retains_pod_and_receipt_order and CaptureCommandProducerTests.test_existing_offline_producer_packets_match_strict_inspection both executed and passed. Existing argv negative coverage now adds/removes every argument across all twelve three-Pod receipts. Every original matrix row retains passing coverage.

The receipt archive uses a closed named inventory. It retains exact original reviewed diff, each layer report, patched diff, complete baseline/development/final logs, frozen intent/protected working-byte hashes, actual producer packet bytes, a portable repository-root runner, source/spec snapshots and manifest entry hashes/lengths. The original runner's reproduced packet receipts remain separate from the newly discovered regression. No stale wildcard receipts are admitted.

Parent Story 27.4 remains in-progress; A41 remains open and Production disabled. Only this local inspection slice is complete. Integrated source/stream/custody/authority/registration/gate work and separately approved live operations remain outstanding.

Focused baseline mapping: create-before.log contains exactly 24 runner-emitted CaptureSemanticTests method rows, all passed. No command-test module existed then. focused-baseline-mapping.log retains those exact rows and explicitly maps the capture subset from full discovery to the later test_capture*.py command: 24 unchanged legacy methods + 22 new command methods = 46. This mapping supports the focused cumulative delta; full discovery arithmetic remains independently 347 + 22 = 369.

The workflow's default parent sprint transition is superseded by the invocation's explicit instruction to preserve Story 27.4 in-progress. The slice spec alone transitions to done; sprint/history bytes stay unchanged.

Final readiness initially refused because a blank line separated the appended code-review table row. Joining the canonical table rows corrected the record; the original failed receipt is retained as final-gates-first-attempt.log. No executable gate was changed or bypassed.

Final gates: python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-17 --changed-files-file /tmp/story-27-4-capture-verification-changed-files.txt exits 0, Story file scope validation passed. Same arguments to tools/check-story-review-readiness.py exit 0, Story review readiness validation passed. Its cumulative check is skipped at done; the earlier in-progress check and independent six-file baseline reconciliation provide that evidence. tools/check-tenant-isolation-evidence.py with the same arguments exits 0, No tenant-isolation surface changed; evidence check is a no-op. Focused offline scope denials did execute and pass. git diff --check and pre-commitlint pass.

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-16.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-16.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The owner-plan dispatcher requires its caller to read the current record, but no filesystem caller establishes that freshness or private custody.

**Approach:** Add an offline file wrapper that binds the plan-named current record, checks local private custody, and retains file identities through dispatch before returning the existing inspection.

## Boundaries & Constraints

**Always:** Preserve PG2, owner policy, action/time checks and self-review. Compare caller custody root with approved plan; pin its exact bytes to the outside digest. Require canonical, distinct plan/record/status paths below the plan's custody root. The wrapper requires an additional plan `recordPath`; the existing byte dispatcher retains its seven-field contract. Check effective OS-user ownership, no group/other permissions on custody directories/files, regular single-link files, bounded reads, stable metadata and non-following canonical traversal. Hold plan/record/status and ancestor identities through dispatch; revalidate before return. OS ownership proves custody only. Sanitize refusals.

**Never:** Produce execution, gate, checkpoint, publication or A41 authority. Alter deployed refusals, pure inspector, sprint/history, Production configuration or A41; contact targets or register collectors. Cache record/status bytes between calls or downgrade on refusal. Infer GitHub authentication from an OS UID.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| :--- | :--- | :--- | :--- |
| Current | Private bound plan/record/status; valid action/window | Existing `OwnerRunInspection` only | No execution flag |
| Drift | Replacement, removal, rewrite or ancestor movement during dispatch | No returned inspection | Revalidate held identities |
| Custody | Outside, aliased, symlink, hard-link, foreign-owner or non-private input | Refusal | No outside read |
| Later use | Record or withdrawal changed since prior call | Fresh refusal | No cached approval |
| Invalid | Missing binding, malformed, oversized, unsupported filesystem | Content-free refusal | No partial result or exception chain |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_owner_dispatch.py` — reuse plan/status validation and descriptor traversal; existing bytes API behavior stays compatible.
- `tools/access_telemetry_c1_owner_run.py` — pure inspector/result, unchanged.
- `tools/access_telemetry_c1_interchange.py` — `JsonSnapshot`, canonical validation and artifact bounds; no filesystem reader.

## Tasks & Acceptance

**Execution:**
- [x] `tools/access_telemetry_c1_owner_custody.py`, `tools/access_telemetry_c1_owner_dispatch.py` — implement the file wrapper and reuse traversal safely; keep descriptors through dispatch and normalize refusals after internal handlers exit.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_owner_custody.py` — cover every matrix row, record/plan/status races during dispatch, private-mode/UID denials, exact/oversize budgets and forbidden process/network dependencies.
- [x] `docs/operations/access-telemetry-owner-handoff.md`, `_bmad-output/initiative-memories/spec-pg2-c1-authenticated-predecessor-interchange/owner-run-records.md` — document actual API, recordPath binding, local permission/freshness evidence and remaining execution requirements.

**Acceptance Criteria:**
- Given an approved plan and current private files, when the wrapper is called twice, then each result uses freshly read matching bytes and grants only the requested inspection.
- Given record, plan, status or ancestor drift before return, when dispatch runs, then no inspection escapes and no target dependency runs.
- Given existing byte-dispatch callers and deployed consumers, when the affected suite runs, then compatibility and deployed refusals remain intact.

## Implementation Notes

- Added `dispatch_owner_run_files(plan_path, approved_plan_sha256, *, custody_root, now, action)` and content-free `OwnerRunCustodyError`. The plan's new `recordPath` binds the current record; exact caller/plan custody root equality and outside plan digest validation precede record/status reads.
- Reused the existing byte dispatcher's seven-field plan validation, bounded non-following descriptor traversal, status binding and pure inspector path. The byte API remains compatible; the pure inspector and deployed consumers are unchanged.
- Enforced effective OS-user ownership, no group/other permissions at/below custody, regular single-link distinct files, metadata/read bounds, and held plan/record/status/ancestor descriptors through inspection and final revalidation. Custody directory ctime checks begin at the approved root; unrelated public-ancestor content changes do not invalidate stable private inputs. Refusals are normalized after descriptor cleanup and handlers exit.
- OS ownership is local custody evidence only. No process/network/target call, collector registration, execution/gate/checkpoint/publication/A41 authority or persistent byte/status cache was added. Metadata checks describe local freshness at those checks, not immutability or a lock after return.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Evidence and disposition |
| :--- | :--- | :--- |
| BH1 timestamp repetition | medium | Parent reproduced 77/100 inspections after same-size false-to-true status rewrites with restored mtime. Patch exact-byte readback of held artifacts and a deterministic coarse-timestamp regression. |
| BH2 late withdrawal | medium | Parent reproduced status withdrawal during the second post-inspection root-stat check while an observe inspection returned. Patch final validation/readback order with status last and cover mutations during other artifacts' checks. |
| BH3 public ancestor link count | medium | Parent reproduced refusal when an unrelated sibling directory was created above custody. Patch directory identity comparison to ignore directory link-count churn while retaining file single-link enforcement; cover mkdir/rmdir. |
| BH4 unavailable metadata | medium | Parent supplied otherwise valid os.stat_result values with absent nanosecond timestamps; inspection returned. Patch rejection of unavailable required freshness metadata and regressions. |
| BH5 device-open activation | maybe-false | Leaf open precedes its regular-file check, but the alleged device activation was not demonstrated; it would need an allowed private device whose open has an observable side effect. In this owner-controlled inspection boundary that hypothetical harm is low. Rejected: a new metadata-handle protocol adds platform dependence and branches beyond a direct correction; no device bytes are read. |
| BH6 traceback locals | low | Python frames retain plan bytes as reported; normal exception rendering emits the code and no raw input or chain. Rejected: clearing caller/frame locals adds complexity for deliberate debugger-local inspection and does not establish a new confidentiality boundary. |
| BH7 custody scope wording | medium | The reader checks three named inputs and their ancestor chains, while both documents say every descendant is checked. Patch those documents to describe the actual checked scope; no recursive archive scan is required. |
| BH8 distinct-file branch evidence | low | No existing test reaches the distinct single-link device/inode refusal; ordinary hard links and equal paths fail earlier. Patch a consistent alias-metadata denial fixture without production changes. |
| BH9 denied-file read ordering | medium | Permission/UID/hard-link tests assert refusal and inspector call count but do not observe denied-file reads. Patch inode-specific read sentinels so a read-before-denial regression fails. |
| EC1 public ancestor mkdir/rmdir | medium | Independently reproduced public-directory link-count churn; same root cause as BH3. Patch with BH3, retaining full-chain name/inode/mode/ownership checks. |
| EC2 all-drift-before-return claim | medium | The reported late status rewrite is reproduced by the parent. The proposed spec-only narrowing is rejected under the workflow; the runtime ordering correction and regression are covered by BH2 without editing frozen intent. Individual filesystem checks remain point-in-time evidence. |
| VG1 restored directory permissions | medium | Pre-verified mutation removes private-directory ctime checks while all 99 owner tests pass; restored directory chmod then returns inspection. Patch root/nested-directory restoration regressions with deterministic changed-ctime evidence. |

## Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_*.py' -v` — all owner cases pass without skips.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v` — comparable affected discovery and regression results.
- `git diff --check` and baseline diff of pure inspector, deployed refusals, sprint/A41/Production files — no protected changes.

### Development evidence (2026-10-12)

- Focused command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_*.py' -v` — 99 unittest methods passed, zero failures/errors/skips; receipt `/tmp/story-27-4-owner-custody-owner-after.log`.
- Comparable full command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v` — pre-development 305 unittest methods passed (`/tmp/story-27-4-owner-custody-dev-before.log`); post-development 341 passed, zero failures/errors/skips in 68.249s (`/tmp/story-27-4-owner-custody-dev-final.log`). Phase +36, cumulative +36; no external discovery delta.
- `git diff --check` passed. `git diff --exit-code e001d1d60c695ab172120ca458c70e58edeacdd2 -- tools/access_telemetry_c1_owner_run.py tools/access_telemetry_c1_interchange.py tools/access_telemetry_c1_approval_policy.py tools/access_telemetry_c1_live_harness.py tools/access_telemetry_c1_predecessor.py _bmad-output/initiative-memories/archive-v6/sprint-status.yaml docs/governance src tests/Hexalith.Memories.AccessTelemetry.Tests .github deploy` exited 0; the entire cumulative changed set is the six allowed paths below. Pure inspector, deployed refusals, sprint/history, A41 and Production configuration are unchanged.

| Matrix row | Focused evidence in `OwnerRunCustodyTests` | Observed result |
| :--- | :--- | :--- |
| Current | `test_each_call_reads_all_current_files_and_returns_only_existing_inspection`, `test_existing_actions_windows_pg2_policy_and_self_review_checks_are_preserved` | Every call freshly reads all three files; only the requested immutable self-reviewed inspection returns. Existing action/time/PG2/policy refusals hold. |
| Drift | `test_replacement_removal_or_rewrite_of_each_file_during_inspection_returns_nothing`, `test_plan_or_record_replacement_while_reading_is_not_used_for_dispatch`, `test_file_rewrite_during_final_ancestor_checks_is_revalidated_before_return`, ancestor movement and nested-plan movement tests | Plan/record/status replacement, removal, rewrite and mode/link drift during inspection, read races and named ancestor movement return no inspection; descriptors stay held and are closed on success/refusal. |
| Custody | `test_outside_and_prefix_sibling_paths_are_refused_without_outside_reads`, `test_non_following_traversal_refuses_symlink_ancestor_above_custody_without_reads`, `test_foreign_owner_on_custody_directories_and_files_refuses`, private-mode, symlink and hard-link tests | Canonical/distinct/root bindings, effective UID, permissions, regular/single-link checks deny unsafe custody before inspection without following outside aliases. |
| Later use | `test_record_changes_between_calls_are_not_cached`, `test_withdrawal_and_missing_status_between_calls_are_not_cached` | Changed records, withdrawal and missing state produce fresh refusals; updated approved bindings are read anew. |
| Invalid | `test_malformed_duplicate_secret_and_status_binding_errors_are_sanitized`, `test_exact_limit_each_file_is_accepted_with_bounded_reads`, `test_each_oversize_file_consumes_only_its_budget_then_refuses`, `test_filesystem_errors_unsupported_operations_and_cleanup_errors_have_no_exception_chain` | Exact limits pass; malformed/oversize/unsupported inputs refuse with no partial result or internal cause/context. |
| No target dependencies | `test_positive_and_negative_calls_never_use_process_network_target_or_hidden_clock` | Positive and negative calls pass with process, network, target-adjacent file helpers and hidden clock dependencies forbidden. |
| Public ancestor availability | `test_unrelated_sibling_change_above_custody_does_not_invalidate_private_inputs` | Unrelated public-ancestor content changes pass; all named ancestor identity checks remain enforced. |

## File Scope

**Allowed to modify:**

- `tools/access_telemetry_c1_owner_custody.py`
- `tools/access_telemetry_c1_owner_dispatch.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_custody.py`
- `docs/operations/access-telemetry-owner-handoff.md`
- `_bmad-output/initiative-memories/spec-pg2-c1-authenticated-predecessor-interchange/owner-run-records.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-16.md`

## File List

- `tools/access_telemetry_c1_owner_custody.py`
- `tools/access_telemetry_c1_owner_dispatch.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_custody.py`
- `docs/operations/access-telemetry-owner-handoff.md`
- `_bmad-output/initiative-memories/spec-pg2-c1-authenticated-predecessor-interchange/owner-run-records.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-16.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :--- | :--- | :--- | :--- |
| 2026-10-12 | create-story | Plan current-record/private-custody wrapper under retained owner repository-implementation approval. | Phase +0, cumulative +0; 305 -> 305 unittest methods. Full discovery command above: 305 passed, zero failures/errors/skips; receipt `/tmp/story-27-4-owner-custody-before.log`. | Matched 1/1 against `git diff --name-only e001d1d60c695ab172120ca458c70e58edeacdd2` plus `git ls-files --others --exclude-standard`; this spec only, no exclusions. |
| 2026-10-12 | dev-story | Implement current plan-bound record/private custody wrapper, retained descriptor traversal and final revalidation; preserve byte API and deployed refusal boundaries; document API and remaining execution requirements. | Phase +36, cumulative +36; 305 -> 341 unittest methods. Exact comparable command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v`; receipts `/tmp/story-27-4-owner-custody-dev-before.log` and `/tmp/story-27-4-owner-custody-dev-final.log`. Post: 341 passed, zero failures/errors/skips. Focused owner regression: 99 methods passed via the owner command above, receipt `/tmp/story-27-4-owner-custody-owner-after.log`. | Matched 6/6 against `git diff --name-status e001d1d60c695ab172120ca458c70e58edeacdd2` plus `git ls-files --others --exclude-standard`; six allowed paths, no exclusions. |
| 2026-10-12 | code-review | Complete all three review layers; implement exact-byte readback/status-last ordering, timestamp availability, public-directory identity correction, denial regressions and precise custody documentation. No deferral. | Phase +6, cumulative +42; 341 -> 347 unittest methods; exact comparable full Verification command above. Parent post-patch receipt `/tmp/story-27-4-owner-custody-parent-final-full.log`: 347 passed, zero failures/errors/skips. Focused owner result 105 passed; its scope is reported separately without a separate delta. | Matched 6/6 against `git diff --name-status e001d1d60c695ab172120ca458c70e58edeacdd2` plus `git ls-files --others --exclude-standard`; six declared paths, no exclusions. |

## Final Reviewed Verification

All three review layers completed against diff SHA-256 `9092766a8f961fd66ed2c447026910628de9eed8a9707d3a262c5c391cbab63d`. All twelve findings have individual triage rows. Every selected correction is implemented; nothing is deferred. The parent read the entire original diff and the complete correction delta; patched diff SHA-256 `cd139bd6862773d70f390d89b77ccfb12e388b926b7e6ab80c1bebe1101c31cf` is retained at `/tmp/story-27-4-owner-custody-patched-pjrufjw1.diff` (before final evidence notes).

Final parent full Verification command: 347 unittest methods passed in 48.465s, zero failures/errors/skips, exit 0; receipt `/tmp/story-27-4-owner-custody-parent-final-full.log`. Final parent focused owner command: 105 methods passed in 0.522s, zero failures/errors/skips, exit 0; receipt `/tmp/story-27-4-owner-custody-parent-final-focused.log`.

New review regressions executed and passed: `test_same_size_rewrite_with_repeated_ctime_and_restored_mtime_refuses_each_artifact`, `test_late_withdrawal_during_plan_or_record_final_checks_is_read_back_last`, `test_required_file_and_private_directory_nanoseconds_must_exist_as_integers`, `test_distinct_single_link_device_inode_alias_is_refused_before_status_read`, `test_restored_permissions_require_directory_ctime_for_root_and_each_artifact_chain`, and `test_unrelated_sibling_directory_creation_and_removal_above_custody_are_allowed`. Existing permission/foreign-owner/hard-link tests now assert no denied-artifact read by actual inode. Every original matrix row has passing coverage in the final run; exact-limit reads remain bounded and unsupported seek operations refuse.

The implementation keeps its inspection-only result and no execution authority. Byte/file acquisition checks provide sequential point-in-time evidence ending with status readback and validation; they do not establish a simultaneous filesystem snapshot or continuing lock. Only this bounded slice is complete. Parent Story 27.4 remains in-progress; six live tasks, gate/consumer integration, qualification and A41 close-out remain outstanding. The parent sprint row is deliberately unchanged by this slice.

Nine protected file hashes and frozen intent match their pre-implementation snapshots. `git diff --check` passes. Scope/readiness checks with this slice's explicit spec key and all six paths pass before the workflow's temporary in-review transition; the checker recognizes review rather than in-review, so final readiness is checked again at done without changing the checker or parent tracker.

## Cross-Tenant Negative Evidence

**Surfaces:** Offline owner record/plan/status selection, attribution and custody paths. No live tenant routing, storage or authorization changes.
**Tests:** `test_outside_and_prefix_sibling_paths_are_refused_without_outside_reads`, `test_malformed_duplicate_secret_and_status_binding_errors_are_sanitized`, `test_foreign_owner_on_custody_directories_and_files_refuses`, `test_distinct_single_link_device_inode_alias_is_refused_before_status_read` and the no-target-dependency sentinel.
**Command:** `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_*.py' -v`.
**Result:** 105 unittest methods passed, zero failures/errors/skips; wrong-root/session/status/owner and alias cases refuse without inspection or denied-file reads. Offline fixtures supply no live cross-tenant qualification evidence.

Final executable gates (all six changed paths in `/tmp/story-27-4-owner-custody-changed-files.txt`): `python3 tools/check-story-file-scope.py --story-key spec-27-4-retention-verification-operations-runbook-and-a41-close-out-16 --changed-files-file /tmp/story-27-4-owner-custody-changed-files.txt` exits 0 with `Story file scope validation passed.`; the same key/path arguments to `tools/check-story-review-readiness.py` exit 0 with `Story review readiness validation passed.` at done. Its status-dependent cumulative check is skipped at done; the prior in-progress check and independent six-file reconciliation supply that evidence. `tools/check-tenant-isolation-evidence.py` reports `No tenant-isolation surface changed; evidence check is a no-op.` The attached offline negative tests did run and pass.

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-15.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-15.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `inspect_owner_run` checks a record only when the caller already supplies anchors and a withdrawal fact. Nothing yet proves those facts from a retained plan approval and a fresh status read, so a candidate record can still be mistaken for authority.

**Approach:** Add an offline dispatcher that accepts one action only after the outside plan digest matches the retained plan, the plan binds the record, and a fresh status read is a matching `withdrawn: false`. Return the existing inspection result and leave execution closed.

## Boundaries & Constraints

**Always:** Bind profile SHA-256 `7f9f69322353cb22ec1254f1d486ee12337c9a9d579dbc80d6d842d32b339efe` and workload SHA-256 `71903bb8cc1889a015e066b0276fba2c7f073b2bdfc4d3b11225fc79ec6f091f`. Derive `OwnerRunAnchors` only from retained plan bytes whose outside digest matches. Re-read the plan-named status file immediately before inspection. Treat missing, unreadable, mismatched, or non-boolean withdrawal state as unknown. Keep `sole-owner/self-reviewed` disclosure. Leave `inspect_owner_run` free of I/O.

**Never:** Admit a gate, checkpoint, target action, or A41 close-out. Change `_validate_predecessor`, `require_authenticated_disposition`, or `lookup_deployed_binding`. Contact a cluster, register a collector, or follow a status path outside the plan custody root. Fall back from a failed owner path to predecessor/v2, PG1, or a cached `withdrawn: false`. Treat the adopted policy or the 2026-10-12 offline acceptance as a run approval.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|---------------------------|----------------|
| Current plan | Matching plan digest, bound record, fresh `withdrawn: false`, in-window action | `OwnerRunInspection` for that action only | No execution handle |
| Drift | Plan, record, session, or status key mismatch | No inspection | Content-free refusal |
| Unknown status | Missing, unreadable, or non-boolean withdrawal | No inspection | Do not coerce to false |
| Closed action | Absent, expired, withdrawn, or wrong-phase action | Existing inspector refusal | No partial authority |
| Other versions | predecessor/v2 or institutional receipts | Dispatcher does not select them | Lifecycle refusal unchanged |

</frozen-after-approval>

## Code Map

- `tools/access_telemetry_c1_owner_run.py` — reuse `inspect_owner_run`, `OwnerRunAnchors`, and `OwnerRunInspection`. Do not add filesystem or network calls.
- `tools/verify_access_telemetry_lifecycle.py` — `_validate_predecessor` still refuses predecessor/v2 after the shape check. Do not edit it.
- `tools/access_telemetry_c1_authority_boundary.py` — `require_authenticated_disposition` remains a terminal refusal. Do not edit it.
- `tools/access_telemetry_c1_producer_bindings.py` — `lookup_deployed_binding` remains `deployed-producer-binding-unavailable`. Do not edit it.
- `tests/tooling/access_telemetry_c1_interchange/test_owner_run.py` — copy its fixture pattern; do not weaken its no-authority assertions.
- `_bmad-output/initiative-memories/spec-pg2-c1-authenticated-predecessor-interchange/owner-run-records.md` — plan digest, record binding, and fresh-status rules. Resource lists in a plan grant nothing here.

## Tasks & Acceptance

**Execution:**
- [x] `tools/access_telemetry_c1_owner_dispatch.py` — add a reader that hashes the caller-supplied plan bytes against the outside digest, requires `recordSha256`, `policySha256`, `sessionId`, `sourceCommit`, `targetSha256`, `custodyRoot`, and a canonical `statusPath` inside that custody root, ignores every other plan field as non-authority, re-reads a status object keyed by plan digest, record digest, and session, and calls `inspect_owner_run` only when `withdrawn` is a boolean.
- [x] `tests/tooling/access_telemetry_c1_interchange/test_owner_dispatch.py` — cover the matrix, including symlink or non-canonical status paths, a later call that observes a changed withdrawal file, and refusal that returns no inspection.

**Acceptance Criteria:**
- Given matching plan bytes and a fresh in-window `withdrawn: false` status, when dispatch requests one included action, then it returns that action's `OwnerRunInspection` and no gate or execution flag.
- Given a missing or mismatched plan, record, session, or status, when dispatch runs, then it refuses and does not substitute `withdrawn: false`.
- Given the current lifecycle, authority, and binding modules, when this slice finishes, then their refusal behavior is unchanged.

## Implementation Notes

2026-10-12: Resumed this existing ready-for-dev slice under the owner's repository implementation delegation. `dispatch_owner_run(snapshot, plan_bytes, approved_plan_sha256, *, now, action)` matches exact plan/record bytes, derives anchors from the retained plan, and freshly reads the closed keyed status using non-following directory descriptors. Resource and cleanup fields remain non-authoritative. The pure inspector and three existing deployed refusal modules are unchanged.

Matrix audit: all five rows passed in the 52-test owner command. Matching/action-only results are covered by `test_matching_fresh_status_returns_only_one_inspection_and_self_review`; drift by the plan/record/status digest and anchor tests; unknown status by the missing/unreadable and non-boolean tests; closed actions by the phase/window/withdrawal tests; other versions by `test_pg1_other_versions_and_institutional_records_are_not_selected`. Symlink/outside-path tests prove refusal before status content is read; the target sentinel proves no target/process/network call.

Focused verification: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_*.py' -v` passed 52 test methods in 0.162s, zero failures/errors/skips. Parent receipt: `/tmp/story-27-4-owner-dispatch-focused.log`. Implementation-agent full affected verification: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v` passed 294 methods in 75.893s, zero failures/errors/skips. Pre-change parent baseline passed 267 methods in 61.151s; receipt: `/tmp/story-27-4-owner-dispatch-before.log`.

The four-file protected-module diff command in Verification and `git diff --check` both exit 0. The six live tasks in spec-14 remain open. Parent Story 27.4 stays in-progress; this bounded offline inspection slice supplies no gate, target action, or A41 closure.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Evidence and disposition |
| :--- | :--- | :--- |
| BH1 obsolete status inode | medium | Parent reproduced inspection after replacement with matching withdrawn:true and after unlink during the first read. Patch named-file identity validation and regressions. |
| BH2 incoherent multiple-read snapshot | medium | Reviewer reproduced short-read/rewrite synthesis; parent reproduced an in-place rewrite to withdrawn:true while the old false bytes were accepted. Patch before/after metadata stability and a deterministic short-read regression. |
| BH3 close-failure descriptor leak | low | Injected close failure can strand the next descriptor; healthy valid-descriptor close does not encounter this path in ordinary use. Rejected: additional cleanup branches for a rare injected close failure add complexity beyond a direct correction. |
| BH4 unsupported operation exception | low | Parent injected NotImplementedError at the filesystem boundary and observed the unrestricted exception. Patch the existing normalization envelope; no capability fallback or public surface is added. |
| BH5 raw filesystem error context | medium | Parent reproduced PermissionError retained in the refusal's __context__. Patch sanitized refusal outside active internal exception handlers, including dispatch parsing, and inspect the exception chain in regressions. |
| BH6 byte-budget regression gap | medium | Existing oversize test verifies eventual refusal only, so unbounded reading would satisfy it. Patch byte-consumption and exact-boundary tests. |
| BH7 durable dispatcher contract absent | medium | Both durable operational documents describe plan/status requirements but do not describe the implemented dispatcher contract. Directly document the seven bindings, closed status, current-record caller responsibility and unsupported filesystem refusal without execution credit. |
| EC1 status pathname replacement/removal | medium | Independently reproduced by reviewer and parent; same file-identity root cause as BH1. Patch with BH1. |
| EC2 opened custody moved outside canonical path | medium | Parent reproduced rename/replacement of the opened custody root: old false status was inspected while canonical status was true. Patch canonical traversal revalidation and directory-swap coverage. |
| EC3 missing-status acceptance claim | medium | Parent reproduced inspection after unlink during read. Same root cause as BH1/EC1; patch together. |
| VG1 traversal-replacement regression gap | medium | Pre-verified mutation retained static symlink checks but passed all 27 methods while substituting outside status during a directory swap. Add a deterministic directory-swap test that requires refusal/no returned inspection. |

No intent gap or spec amendment is required: these corrections enforce the already approved current, canonical, content-free status read. Existing public dispatcher/inspector result shapes and protected refusal modules stay unchanged.

## Design Notes

The plan schema stays open for resource grammar. This dispatcher requires only the seven binding fields above and does not interpret resource, verb, or cleanup entries. A status document is `{planSha256, recordSha256, sessionId, withdrawn}` with no extra authority fields. `statusPath` must already be canonical; a resolved path that differs from the spelled path refuses.

## Verification

**Commands:**
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_*.py' -v` — owner-run and dispatch tests pass.
- `git diff --exit-code -- tools/verify_access_telemetry_lifecycle.py tools/access_telemetry_c1_authority_boundary.py tools/access_telemetry_c1_producer_bindings.py tools/access_telemetry_c1_owner_run.py` — exit 0; those four files stay unchanged.

## File Scope

**Allowed to modify:**

- `tools/access_telemetry_c1_owner_dispatch.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_dispatch.py`
- `_bmad-output/initiative-memories/spec-pg2-c1-authenticated-predecessor-interchange/owner-run-records.md`
- `docs/operations/access-telemetry-owner-handoff.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-15.md`

## Cross-Tenant Negative Evidence

**Surfaces:** Offline record/plan/session binding and custody/status selection; no live tenant/case routing, storage, marker or authorization behavior changes.
**Tests:** `test_status_key_drift_refuses_before_inspection`, `test_outside_and_prefix_sibling_status_paths_refuse_before_io`, `test_custody_replaced_by_outside_symlink_during_read_is_never_followed`, `test_unknown_or_non_boolean_withdrawal_is_never_coerced_to_false`.
**Command:** `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_owner_*.py' -v`.
**Result:** 63 unittest test methods passed, zero failures/errors/skips; wrong session/custody/status and outside substitution refuse before returning inspection. No live cross-tenant proof is claimed by offline fixtures.

## File List

- `tools/access_telemetry_c1_owner_dispatch.py`
- `tests/tooling/access_telemetry_c1_interchange/test_owner_dispatch.py`
- `_bmad-output/initiative-memories/spec-pg2-c1-authenticated-predecessor-interchange/owner-run-records.md`
- `docs/operations/access-telemetry-owner-handoff.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-15.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-12 | create-story | Adopt phase ledger for the resumed approved slice; owner: Administrator. Capture pre-development comparable discovery baseline. | Phase +0, cumulative +0; 267 -> 267 unittest test methods. Command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v`. | Matched 1/1 initial changed path (this resumed spec) against `git diff --name-only f68fb6d60d8b4d0510d5f6584c71fff0455ea508`; later cumulative set tracked below. No earlier deltas reconstructed. |
| 2026-10-12 | dev-story | Implement plan/status dispatcher and 27 regression methods; audit every matrix row. | Phase +27, cumulative +27; 267 -> 294 unittest test methods, same command/scope as create baseline; 52 owner methods passed. | Matched 3/3 against `git diff --name-only f68fb6d60d8b4d0510d5f6584c71fff0455ea508` plus `git ls-files --others --exclude-standard`; no session exclusions. The preserved spec baseline predates the session and includes already-committed root gitlink changes, which this slice does not own. |
| 2026-10-12 | code-review | All three review layers complete; correct status file/ancestor races and exception envelope, add boundary/byte-budget regressions and durable dispatcher documentation. | Phase +11, cumulative +38; 294 -> 305 unittest test methods. Same full discovery command as create baseline passed in 52.169s; 63 owner methods passed in 0.201s. | Matched 5/5 against `git diff --name-only f68fb6d60d8b4d0510d5f6584c71fff0455ea508` plus `git ls-files --others --exclude-standard`; no session exclusions. |

## Final Reviewed Verification

- Parent full affected command: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -v` — 305 methods passed in 52.169s, exit 0, zero failures/errors/skips; receipt `/tmp/story-27-4-owner-dispatch-final-full.log`.
- Parent focused owner command in Verification — 63 methods passed in 0.201s, exit 0, zero failures/errors/skips; receipt `/tmp/story-27-4-owner-dispatch-final-focused.log`.
- All three review layers finished and every finding has its own triage row. All selected corrections are complete; nothing is deferred. Retaining descriptors in an ExitStack for required ancestor checks also removes BH3's original ownership-transfer gap without a separate close-failure recovery protocol.
- All five original matrix rows and the reproduced replacement/unlink/rewrite/ancestor cases have passing test coverage. Protected inspector and deployed refusal modules are unchanged.
- Only this bounded offline slice is done. Parent Story 27.4 remains in-progress, with six live tasks open; preserve sprint/history bytes and A41/Production state. The broader parent readiness invocation is a no-op because its older artifact carries no ledger/File List/evidence table; this slice uses its own explicit spec key for executable scope/readiness validation.
- Executable final gates, each with this slice's explicit spec key and all five changed paths: `tools/check-story-file-scope.py` ends `Story file scope validation passed.`; `tools/check-story-review-readiness.py` ends `Story review readiness validation passed.`; the tenant-surface inventory reports `No tenant-isolation surface changed; evidence check is a no-op.` The attached offline denial cases still ran and passed.
- `git diff --check` and the protected inspector/refusal/sprint/A41/project-context diff command each exit 0. Frozen intent matches the session's original approved bytes.

### spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md`. This is earlier evidence, not a second plan.

# Story 27.4 — active functional retention contract

## Closed 2026-11-01 — scope reset (current)

The owner approved the [Story 27.4 scope reset](../../../sprint-change-proposal-2026-11-01.md). This spec is
closed and Story 27.4 is `done`. Its functional outcome is complete: run `0673d50339f4e1058c26e3a9b2d680a2` passed on 2026-10-25.

The full Production qualification campaign is withdrawn from this spec and parked in deferred-work entry DW-730. That
includes the node1 rootless-Docker setup, independent calibration, host capture and S3 calibration preparation below.
DW-730 reopens only when a Production deployment path (the Memories overlay or Platform composition) sets `AccessTelemetryLifecycle:Enabled=true` or runs a lifecycle Deployment above zero replicas. `20.5-A41-ACCESS-TELEMETRY-RETENTION` is resolved by accepted debt (DW-17). Production lifecycle writes remain
disabled.

Do not append continuation sections or resume the task boxes below. Open boxes are marked `[-]` (withdrawn by scope
reset), not completed, and no earlier approval is revived. Retained resources and their disposition are listed in the
[report's close-out](../../../evidence/tests/27-4-retention-verification-evidence.md#story-close-out--2026-11-01-scope-reset).

## Node1 setup approval and prerequisite observation — 2026-10-31 (current)

The owner's **“i approve”** accepts the presented Platform-owned isolated rootless
Docker setup. That approval remains valid while routine inputs are bound; do not
request it again. It supersedes the preparation-only restriction for this approved
scope. The existing calibration approval remains accepted/unused, original host
capture consumed, completed S3 review unchanged, Story 27.4 in progress and A41 open.

A new, bounded **read-only setup-prerequisite** Pod used existing `jpiquot@local`
access to the same node UID/machine/boot identity. This was a separate action under
the new setup approval; the consumed host-capture script was not replayed. Pod
`default/platform-rootless-preflight-ca5f6895af`, UID
`8f5526cd-dae6-4265-938f-973e1007bead`, had no host network/PID/IPC namespace, token
or privileged flag: only SYS_CHROOT, 100m CPU/128MiB, 60s active deadline and a
48s host-script bound. The host-root mount was proved recursively read-only by
actual runtime status before attaching the fixed-file script. Offline guards
checked identity refusal and unreserved/nonoverlapping UID/range candidates.

The host script completed in **0.501711s**; orchestration took **6.660850s**. Its
actual exit 1 and immediate runtime-removal uncertainty remain unchanged history:
API deletion succeeded, while kubelet still reported the terminating Pod. Separate
native verification at **2026-10-31T05:14:11.312715Z** proved its exact UID/name absent.
Final removal is verified and protected workload UID/container/restart projections
are byte-equal before/after. No host configuration, account, package, service,
quota, AppArmor policy or engine was changed; no calibration launched.

Current facts: systemd **255.4-1ubuntu8.18**, cgroup v2 with cpu/io/memory/pids
available, required iptables/overlay modules loaded and slirp4netns **1.2.1**.
The required UID-mapping helpers and rootless wrapper/RootlessKit were absent at
the checked standard paths. Docker/containerd/runc binaries already exist; no
engine identity is inferred. AppArmor's unprivileged-userns restriction is **1**;
an applicable private RootlessKit profile is unverified, not a measured denial.
The observed persistent mounts are ext4 with no observed quota options; quota
utilities and an enforced bounded allocation were not established. These facts
do not prove the superblock cannot support quotas or that no alternative tool
path exists. UID/GID **5000** and subordinate range **1000000:65536** are observed
available candidates only; nothing was reserved or created.

### Available preparation and remaining decisions

- [x] Record both accepted approvals distinctly and preserve the previous prepared
  proposal/bundle, original capture and all runtime source/draft hashes.
- [x] Observe prerequisites using the new read-only Pod, verify its actual
  recursive read-only status, own UID cleanup and unchanged protected workloads.
- [x] Stage Docker **29.8.2** rootless extras / RootlessKit **3.1.0** locally from
  official HTTPS with frozen raw hashes, without executing its setuptool. Stage
  Ubuntu **1:4.13+dfsg1-4ubuntu3.2** uidmap/libsubid4 candidate packages with signed
  InRelease -> package-index -> .deb SHA256 verification. These are local source
  artifacts; actual host dependency compatibility remains unobserved. Do not
  upgrade/downgrade or remove an existing dependency. A narrow candidate profile
  for the exact private RootlessKit path passes local AppArmor preprocessing only;
  no policy was loaded into any kernel.
- [-] (withdrawn by scope reset 2026-11-01) Resolve the owner's storage preference. The owner asked **“why you need
  quota?”**: Docker can run without quotas. The proposed 24GiB hard disk boundary
  protects the disk shared with Kubernetes from images/build caches/log growth;
  it is an initial ceiling, not a measured Docker minimum. A bounded volume gives
  the same boundary. Monitoring/free-space stops offer a lighter safeguard with
  residual fill risk. The owner has not waived or selected a replacement for the
  approved plan's boundary. Do not fabricate a quota, adopt protected volumes or
  enable quotas/remount/repartition/create a loop disk under existing authority.
- [-] (withdrawn by scope reset 2026-11-01) Bind actual net reservations, host I/O/network/tool/dependency inputs and
  host-write transport. Installing privileged mapping helpers, adding a private
  AppArmor exception, a new disk facility or a write-capable installer Pod are
  additional changes outside the presented setup scope. The staged proposal is
  not approval; obtain only the specific new scope when its concrete action is
  ready. Existing setup and calibration approval must not be requested again.
- [-] (withdrawn by scope reset 2026-11-01) Apply/verify the approved empty-engine setup after these prerequisites;
  keep the continuous engine/scratch/node-restart collector and remaining native
  runtime/S3/clock/authority/window admission explicit before calibration launch.

Exact evidence is `isolated-docker-approved-20261031-sl84w1p3` under the existing
preparation root, selected by `independentCalibration.isolatedDockerEngine` in
the existing index/catalogue. It preserves the earlier 19-test / 94-check snapshot
without replaying completed tests/reviews. Ten native executable hashes and the
selected **37-null** S3 draft are unchanged. No Git writes or retained-resource
disposal occurred. Live qualification/Production remain unproved and A41 open.
Approval-adoption custody verification passes **98/98**, exit 0; the existing
index/catalogue bind its exact verifier, command and result separately from the
preserved 94-check offline snapshot. No completed product suite was rerun.

## Platform-owned isolated node1 Docker engine — 2026-10-30 (active continuation)

This section is the active implementation scope; earlier sections are retained
history and completed tasks, not instructions to replay. Continue Story 27.4 on
owner-selected **node1 / 192.168.1.30**. Deliver a concrete, reviewable offline
setup for a dedicated rootless Docker engine owned by Platform. Kubernetes,
host containerd, existing workloads, retained runs/disks and their networks stay
protected. Existing calibration approval remains accepted and unused; host
capture is consumed and the S3 adapter review is complete. Do not repeat them.

### Code map, decisions and tasks

- [x] Platform implementer: inspect ordinary owner guidance/configuration,
  `eng/helm-qualification/{README.md,independent_calibration.py,campaign_lifecycle.py}`,
  and `eng/cluster-management/{README.md,RANCHER.md,QUALIFICATION.md}`. Read the
  permitted workspace Hexalith baseline, never skills below `references/`.
  Work from `references/Hexalith.Platform`, whose starting revision is
  `7efec1ad0b45b413c9ed85f5f565ebbeaae26c65`; the working tree was clean.
- [x] Add a small Platform-owned offline preparation utility and meaningful tests
  under `eng/helm-qualification/` (suggested `isolated_docker.py` and
  `test_isolated_docker.py`), with its operational recipe in
  `eng/helm-qualification/ISOLATED-DOCKER.md` and an additive README link. The
  utility renders only a fresh private local bundle; it must never contact a
  daemon, run host commands, install packages, create accounts, or start/stop
  services. Reject existing/symlink outputs, preserve all prior bytes, use private
  permissions and record exact generated-file hashes. It is an offline setup
  proposal, not an executable calibration plan or reservation signer.
- [x] Prepare the exact rootless user-service/configuration proposal, using a
  dedicated `hexalith-calibration` account and private home, Unix socket, data,
  exec, PID, RootlessKit and managed private containerd paths. No host Docker
  socket, TCP API, docker group, host networking, host containerd endpoint,
  system Docker service enablement or ambient Docker context. Use existing
  verified binaries from a private versioned path; their actual versions/hashes,
  account UID/subordinate ranges and host prerequisite observations remain
  explicit operational inputs. No package-manager dependency replacement.
  RootlessKit/slirp networking must disable host-loopback and published ports
  bind loopback; local isolation is not an egress security boundary. No existing
  host firewall/routes/sysctls/kernel modules/AppArmor/cgroup boot setting is
  changed silently. Missing user namespaces, helpers, nonoverlapping >=65536
  subordinate IDs, native overlay compatibility, cgroup v2/systemd delegation,
  rootless kind networking or required kernel settings block setup.
- [x] Make aggregate enforcement explicit: preserve calibration's small workload
  **10250m CPU / 19GiB** and PostgreSQL **2000m / 4GiB**. Propose an additional
  **2000m CPU / 4GiB** daemon/build/unpack allowance, for a dedicated user-slice
  ceiling **12250m CPU / 23GiB**, swap disabled and bounded PIDs/logs. Cap the
  entire dedicated user's slice so systemd container scopes and runner siblings
  cannot escape a service-only cap. These are proposed ceilings, not net
  reservations, measurements or capacity qualification. Reserve **24GiB** extra
  bounded engine/image/build scratch separately from existing primary/S3 staging
  allocations; require an actual enforced filesystem/quota boundary and free
  margin before use. A directory, free-space observation or shell ulimit is
  insufficient. Do not create a loop disk/repartition or change kubelet
  reservations. Host custodian must account competing Kubernetes/OS/management
  reservations and approve enforceable headroom and I/O limits before activation.
- [x] Document staged installation/preflight, empty-engine verification, explicit
  local runner routing and teardown. Execute on node1, with the runner in the
  same capped account: the current plan requires `unix:///...`, not a remote
  SSH/TCP engine or the protected cluster. Inspect actual rootless security,
  engine ID, cgroup v2/systemd, data/containerd/process ownership, effective
  ancestor CPU/memory/swap/PID and disk limits, empty containers/volumes and
  private networking. Only then bind real observations to the existing draft;
  preserve runtime authority, trusted time, reservations, S3 identity/credentials,
  window and monitoring gates. Verification creates no test container or kind
  cluster and consumes no calibration attempt. Actual kind compatibility is
  tested inside the already-approved one calibration attempt, after admission.
  Record protected Kubernetes/service/process/network baselines before/after the
  newly authorized setup, refuse drift, and keep absent evidence explicit.
- [x] Cleanup recipe: first supported calibration disposal under its original
  cumulative **900s** allowance and exact run/engine/UID selectors; preserve
  locked S3 objects and evidence. Engine teardown is separate, empty-only and
  identity/ownership checked: stop only the dedicated unit/user, verify process,
  socket/network/mount absence, then remove only freshly owned paths if
  authorized. Never prune shared Docker, delete by broad label, stop host
  containerd/kubelet, remove pre-existing accounts/artifacts or reuse old cleanup
  approvals. Failed/unknown cleanup remains retained/unverified.
- [x] Run focused offline tests, generated-file/configuration syntax checks where
  available, and one scoped review of this new delta. Report actual results and
  limitations. Do not rerun completed S3 or full qualification reviews.
- [x] Coordinator only, after implementer returns: materialize one private bundle
  and receipt, inspect existing local access metadata without credentials or
  remote execution, then update this Spec 14, the single retention report and
  existing preparation index/catalogue. Preserve original hashes and historic
  receipts, ten native bindings, selected 37-null draft and approval accounting.
  Leave actual host installation/activation pending an exact new-host-change
  approval; no prepare/launch, infrastructure/provider contact, secret-value
  reads, staging, commit, push, submodule/dependency updates or old-resource
  disposal. No additional numbered spec, report or independent CLI/MCP server.

### Acceptance

- Given a fresh local output, when preparation runs, then it writes a private,
  hash-bound reproducible proposal without host contact; existing/symlink output
  refuses without altering prior contents. Tests verify actual filesystem state.
- Given node1's existing containerd workloads, when proposed setup is inspected,
  then daemon, network, storage, user and cgroups are separately owned, full-user
  limits include all descendants, and missing operational evidence blocks use.
- Given completed offline work, when readiness is recorded, then setup approval
  covers only newly enumerated host changes, existing calibration approval is
  not requested again, capture stays consumed, Story 27.4 stays in progress and
  A41 open until live qualification passes.

### Access and evidence known before implementation

The retained 2026-10-28 capture binds node UID
`46d8d528-420d-4501-a6d8-12680d8a6ac6`, machine ID
`af92d428c6104784a4011c389e3bc6e6`, containerd 2.3.3 and an unavailable
`unix:///var/run/docker.sock`. Gross CPU/RAM/free disk are not reservations.
Current local kubeconfig metadata selects `jpiquot@local` at
`https://192.168.1.30:6443`; it is Kubernetes access, not an approved host-write
channel. Earlier SSH attempts failed before remote execution; historical Platform
host access is encrypted and does not confer a current account mapping. The
coordinator is on `DESKTOP-VIOG240`, not node1. No new host capture or SSH retry.

Official design references (2026-10-30):
[Docker rootless prerequisites](https://docs.docker.com/engine/security/rootless/),
[user-service and cgroup limits](https://docs.docker.com/engine/security/rootless/tips/),
[kind rootless requirements](https://kind.sigs.k8s.io/docs/user/rootless/).
Documentation commands that disable shared Docker, restart global services or
change global sysctls are not adopted. If practical evidence requires deviation,
record it as an explicit new host change before asking the coordinator to proceed.

### Review Triage Log — isolated Docker engine

One three-layer review of this new delta returned 13 individually retained
findings (12 patch root causes, B1/E3 duplicate). No completed S3 review or
historical source campaign was repeated. All corrections are small owner-code,
coverage or operational-recipe changes; actual host controls remain unverified.
All corrections were inspected against the reviewed input. Final focused
verification passes 19/19; no current delta finding remains unresolved.

| Finding | Verdict | Route and evidence |
| :--- | :--- | :--- |
| B1 | medium | patch: Receipt fsync can fail after complete JSON is visible; publish a final receipt only after successful staged persistence and cover that failure. Same root cause as E3. |
| B2 | medium | patch: Upstream rootless startup invokes sysctl; current PATH omits common system administrative utility locations. Include verified sbin paths while pinning runtime executables. |
| B3 | medium | patch: The retained script reads DOCKERD, _DOCKERD_ROOTLESS_CHILD and extra RootlessKit flags. Bind/clear these manager overrides explicitly. |
| B4 | medium | patch: Current lifecycle source bind-mounts the owned primary data directory; pinned kind also mounts /lib/modules read-only. Replace blanket mount prose with an exact allowlist and operational identity checks. |
| B5 | medium | patch: Daemon environment is separate from the runner and native child whitelist drops some cache variables. Specify retained TMPDIR/NUGET_PACKAGES and enforced allocation for default-home growth. |
| B6 | medium | patch: The new network checklist omits transit, pod/service and CNI ranges; inventory/check all layers before launch rather than infer compatibility. |
| B7 | medium | patch: Existing monitoring has a closed original allocation set and does not cover new scratch. Define freshness/cadence/stop requirements and keep the actual continuous collector an explicit launch hold. |
| B8 | medium | patch: New empty setup can fail before calibration state exists. Document identity-checked setup rollback using separate authority, without attempting nonexistent native state disposal. |
| B9 | medium | patch: Pinned kind 0.31.0 selects on-failure:1. Existing RestartCount capture alone is not proof of continuous zero-restart enforcement; disclose policy and actual observer/failed-disposition prerequisite, leaving native sources unchanged. |
| E1 | medium | patch: Dockerd official configuration has no default-pids-limit directive; remove it and the unsupported per-container claim, retain full-user TasksMax. |
| E2 | medium | patch: Docker lookupBinPath checks system libexec directories before PATH. Bind userland-proxy-path to the private verified helper. |
| E3 | medium | patch: A failed final receipt fsync leaves complete=true readable. Same verified defect as B1; one persistence fix with one actual failure regression. |
| V1 | medium | patch: The verified gap is real: all original refusals exercise render directly. Add actual CLI subprocess exit/stdout/preservation assertions for existing output and invalid parent. |

### Offline result and remaining live work

The private eight-file setup proposal is materialized and hash-bound by
`independentCalibration.isolatedDockerEngine` in the existing preparation index.
The final Platform filesystem/refusal/isolation suite passes 19/19 in 0.423s,
including real CLI refusal and receipt-fsync failure. Python AST 2/2, generated
JSON 3/3, local substituted systemd syntax 3/3 (no warnings) and both owner
whitespace checks pass. One scoped three-layer review completed; all 13 findings
(12 root causes) are corrected. The initial 17-case pass and the restrictive-umask
fixture failure/correction remain separately retained. Exact commands and
custody are retained in the single
[report](../../../evidence/tests/27-4-retention-verification-evidence.md#platform-owned-isolated-node1-docker-preparation--2026-10-30-current).
Final local custody/preservation verification passes 94/94; the existing
index/catalogue bind its verifier, exact command and result.
No host action, credential read or calibration prepare/launch occurred. All ten
native source bindings and the selected 37-null draft remain unchanged.

- [-] (withdrawn by scope reset 2026-11-01) Bind actual custodian transport, UID/ranges, verified tools, supported host
  controls, enforceable quota/device/I/O/CIDRs, net reservations and protected
  before baseline plus exact after-verification/rollback plan; obtain approval
  for the exact newly bound host changes, then apply
  and verify the empty private engine. Existing run approval is not requested again.
- [-] (withdrawn by scope reset 2026-11-01) Implement and bind continuous engine/scratch/ancestor/node-restart
  observation and finite failure-to-stop enforcement before calibration launch.
  The existing allocation collector does not cover these added resources; its
  absence is an explicit prerequisite, not an offline pass. Bounded empty-engine
  setup uses separate custodian checks and newly approved setup rollback.
- [-] (withdrawn by scope reset 2026-11-01) Pass actual admitted live qualification with runtime/S3/clock/authority/
  monitoring/window prerequisites and original attempt/time/cleanup bounds.
  Keep Story 27.4 in progress and A41 open until that evidence exists.

## Workspace package-boundary verification — 2026-10-30 (active continuation)

Resume the existing story after its changes were pushed. Reopen the precisely
identified offline broad-gate blocker through workspace-aware source evaluation,
as permitted by the existing report. Completed S3 implementation and review below
remain historical evidence, not work to repeat. This small correction grants no
live operational readiness, gate credit or A41 closure. Keep the existing story
baseline, owner approval, unused calibration attempt and consumed host capture.

### Code map and tasks

- [x] `references/Hexalith.Platform/eng/helm-qualification/test_qualify.py`:
  correct `test_source_package_boundary_keeps_catalog_pins_and_exposes_conflicts`
  to resolve existing Builds, EventStore and Commons sources in the supported
  sibling-workspace and standalone nested layouts. Match Platform's existing
  `Directory.Build.props` precedence and actual owner files; preserve both
  cryptography pins, owner-specific ByteAether.Ulid and conflicting-version
  assertions. Missing sources must fail explicitly, never skip or initialize.
  Keep this test-only resolver local and cover both layouts, precedence and
  missing inputs with temporary directories rather than real submodule changes.
- [x] Execute the previously failing case meaningfully before and after the
  correction, then the complete `test_qualify` suite with the existing pinned
  `HELM_BIN` and `PYTHONPATH=eng/helm-qualification`. Use Debug source evaluation;
  no restore, build-output cleanup, dependency install or remote operation.
- [x] Coordinator: inspect the small delta, preserve all ten current native-source
  bindings and the selected 37-null draft, and update this spec, the single
  report, full-campaign runbook, existing preparation index/catalogue and
  append-only deferred ledger with
  authentic new evidence. Preserve prior receipts and failed-gate results as
  history; do not relabel the earlier 89-case run as passing. No new numbered
  execution specification, completed S3 review campaign or live launch.

### Acceptance

- Given either supported source layout, when the source-package boundary is
  evaluated, then both catalog pins occur exactly once, Commons owner additions
  survive, and conflicting versions remain visible rather than deduplicated away.
- Given both layouts or missing dependencies, when resolved, then existing sibling
  inputs have Platform's documented priority and missing source fails with the
  dependency/path identified; no recursive discovery, submodule mutation or skip.
- Given the correction, when the affected qualifier suite runs, then every case
  executes and passes; retain exact command/result and pre-fix failure separately.
- Given completed offline verification, when readiness is reported, then the
  absent isolated node1 Docker engine, actual reservations/runtime/credentials,
  independent clock/action/window and real provider identity/ownership observations
  remain blockers. Story 27.4 stays in progress, A41 open and launch unused.

### Implementation Notes

The parent workspace and Platform working trees were clean before this
continuation. Capture full canonical source revisions directly from Git for evidence. This continuation owns only the test path above and the six named
Memories records. Work from the owning repository. Follow the root AGENTS.md and
ordinary Hexalith baseline; never discover, load or execute skills under
`references/`. Prior live permissions are not broadened: no infrastructure,
cluster/provider contact, secret-value read, installation, staging, commit or
push. The coordinator updates records after the implementer returns. The
implementer changes only the test, captures verification and reports its result.

### Verification result — current continuation

The original source-package case reproduced its missing-nested-Builds error
before the correction. The corrected final qualifier passes 18/18 (2.335s),
including three new layout/precedence/missing-source cases. The coordinator's
complete compatibility command passes 92/92 (125.040s), exit 0, with no errors,
failures or skips: 74 existing campaign/capacity/chart and 18 qualifier cases.
The earlier 89-case failed run remains historical evidence, unchanged.

Only Platform's `eng/helm-qualification/test_qualify.py` changed. Both actual
cryptography catalogue pins remain 10.0.14; Commons additions and conflicting
versions remain asserted. The ten native executable source hashes, selected
37-null draft, original owner approval and absent operational state are unchanged.
Local inspect returns exit 1 / `invalid-operational-input` in 0.183s without
creating state. No prepare/launch, provider/cluster contact or credential read
occurred. Full source revisions, pre/post logs, final file hash and exact command
receipts are bound by `independentCalibration.workspacePackageBoundaryVerification`
in the existing preparation index; current review applies only to this delta.
The existing story baseline and all earlier accepted evidence are retained.

### Review Triage Log — workspace package boundary

All three review layers completed once. Edge-case and verification-gap layers
reported no findings. Each blind-review finding is retained individually below.

| Finding | Verdict | Route and evidence |
| :--- | :--- | :--- |
| B1 | false | Rejected: owner source selection uses the existing Contracts directory marker. The package-boundary test validates required catalogues, not a complete project build graph; missing package inputs already fail explicitly. Requiring a project file would change the owner selector. |
| B2 | medium | Deferred: the unchanged original ByteAether.Ulid assertion names a shared Builds package, so it cannot prove an owner-only addition survives. A distinct pre-existing coverage entry is appended to the ledger. |
| B3 | medium | Deferred: the unchanged original Commons evaluation lacks the Platform evaluation's exact cryptography pin/count assertions. A separate pre-existing coverage entry is appended; no current wrong pin is demonstrated. |
| B4 | low | Rejected: two actual owner MSBuild property evaluations, without root overrides, agree for all three roots. All existing selector orders have temporary-layout coverage. A future-policy drift harness would add complexity for a rare change without a demonstrated current mismatch. |
| B5 | low | Patched: both new verification objects explicitly supersede the named older blocked-result fields and preserve their historical result; operational holds remain active. |

The correction is complete: 92/92 compatibility cases pass on the final unchanged
test source; no code finding remains. Two pre-existing coverage gaps are deferred.
New JSON supersession metadata passed focused pointer, preservation and digest
checks; no product suite needed repeating after this record-only patch. Final artifact verification passes 69/69; the
single report and private review triage retain exact evidence. This closes only the
current offline correction. Overall Story 27.4 and its sprint entry remain
`in-progress`, its live attempt is unused and A41 open; no commit is authorized
by this continuation's explicit no-staging/no-commit boundary.

## Approved Platform S3 calibration integration — 2026-10-29 (active continuation)

The owner replied **“approve”** to using Platform's existing Scaleway backup
route with selected host **node1 / 192.168.1.30**. Implement the necessary
Platform-owned S3 adapter now. This replaces only independent calibration's
requirement for a different-host mounted Linux backup directory when the explicit
S3 mode is selected. Preserve independent off-node custody, legacy Linux mode,
full campaign admission, all workload/resource/security limits and technical gates.
Existing one-run approval persists, with its attempt unused. This implementation
itself launches no infrastructure, installs no dependency, contacts no live
provider, reads no real credential values and performs no Git write. Actual
engine/reservations/runtime/authority/time inputs still precede any live attempt.

### Intent and approved decisions

Provide an opt-in closed `s3Backup` configuration bound into the exact independent
plan/profile identity. Omitted configuration keeps legacy identity, admission and
execution compatible. Pin Platform's existing destination: project
`bed84924-0e48-4275-8b7c-5d9a1f57a8dd`, bucket `hexalith-recovery-points`,
`https://s3.fr-par.scw.cloud`, region `fr-par`, a fresh exact-run key under
`memories/`. The ordinary Velero bucket is not this destination. Local
`paths.backup` in S3 mode is private staging only and confers no independence.
Its space consumption must fit the existing host-workspace reservation; preserve
at least 20% headroom. Use a signed current provider/project/bucket/region/prefix/
failure-domain/capacity reservation in place of the Linux backup reservation;
compute and primary reservation checks stay unchanged. Missing, stale, reused,
unsigned or mismatched bindings refuse before mutation. Finite campaign continues
to reject independent plans; no campaign or legacy allocation is relabelled.

Reuse the existing bounded runner and the available pinned curl 8.18.0 transport,
not a new SDK/CLI dependency or a separate environment runner. Bind curl, CA,
source closure and distinct writer/validator credential references in the plan.
Never source env files or expose credentials in argv, logs, receipts or results.
Use explicit authenticated HTTPS/SigV4, payload SHA256, TLS CA/hostname validation,
no ambient curl configuration/proxy, no redirects, no retries, bounded response/
artifact sizes and timeouts inside the original execution budget. Credential
values are read only by the future authorized execution path, through exact
private refs, with distinct actual access identities. Recheck current action
and reservation authority before remote work. Use Platform's existing provider
setup as a destination definition, not as fresh credential/provider proof.

After verified measurement quiescence, capture the exact owned PostgreSQL database
as a real custom archive, preserving binary bytes in private files rather than
UTF-8 stdout. Bound its size and staging/readback footprint before transfer. Use
exact Pod UID/namespace/container binding and the existing pinned image/tools;
verify native archive validity without claiming an actual restore. Record durable
upload intent before the one create-only PUT. Require current versioning/object
lock, provider-managed AES256 (Scaleway SSE-ONE) and at least 30-day COMPLIANCE
retention with validator readback. The current [SSE-ONE provider contract](https://www.scaleway.com/en/docs/object-storage/api-cli/enable-sse-one/)
requires actual per-object verification; historical AES256 labels prove nothing
about current settings or objects. Do not silently substitute unencrypted upload
or introduce customer-held encryption keys.
Bind the returned nonempty immutable VersionId to exact bucket/key/run/profile,
size and SHA256, then independently download that exact version with the distinct
validator and compare actual bytes and storage/retention properties. Never use
ETag as content SHA256 or silently select latest. Preserve uncertainty and never
replay a consumed/uncertain upload. No delete, overwrite, retention shortening,
permission or bucket-configuration change is part of this adapter.

S3 success is required before independent calibration can publish a completed
result or remove the primary copy. On backup failure/uncertainty, capture failure,
stop exact owned compute within the original cleanup budget and retain primary/
staging custody with an explicit unverified backup disposition. No successful
backup/restore/qualification is inferred. Full restore/C1/C2/Production/A41 credit
remains false, including after a verified transfer. Retain the actual immutable
object identity and verification receipt on success; separate restore proof stays
outside this bounded implementation.

### Code map and tasks

- [x] `references/Hexalith.Platform/eng/helm-qualification/independent_calibration.py`:
  wire optional S3 identity/admission/provider reservation, independent-only source
  closure, monitoring/result/inspect and completion/cleanup gates. Remove the
  confirmed duplicate monitor dispatch in `launch` (the superclass already calls
  the overridden monitor), preserving one-attempt semantics and legacy behavior.
- [x] `references/Hexalith.Platform/eng/helm-qualification/calibration_s3_backup.py`:
  implement focused configuration/custody checks, bounded native curl S3 transport,
  real archive capture, one-shot immutable upload and independent exact-version
  readback. Reuse lifecycle process/state/ownership primitives; do not import or
  execute the old recovery preparation's offline or historical operational scripts.
- [x] `references/Hexalith.Platform/eng/helm-qualification/test_calibration_s3_backup.py`
  and `test_independent_calibration.py`: verify actual private-file end-state,
  binary fidelity, exact-version/identity/checksum/retention validation, native
  transport construction, denial-before-command, invalid/aliased/stale credentials
  and reservations, uncertain upload/no replay, capacity/time bounds, failed-backup
  primary retention, single monitor dispatch and legacy/campaign compatibility.
  Use fictional credentials and offline doubles; include a loopback TLS/curl
  fixture where practical, with no provider/daemon/cluster access.
- [x] `references/Hexalith.Platform/eng/helm-qualification/README.md`: document
  explicit schema/commands, actual transfer semantics, limits, failure retention
  and absence of restore/qualification credit. Existing campaign code/chart and
  dependency files remain byte-stable unless a demonstrated necessary seam cannot
  be specialized in the independent subclass.
- [x] Coordinator: perform one ordinary inspection of this new delta, run focused
  S3+independent regressions and unchanged campaign/capacity/chart checks. Update
  this active spec, the single retention report and existing preparation index/
  catalogue with authentic results/source hashes, explicit current nulls and a
  clearly incomplete optional-S3 draft. Preserve historical receipt/draft bytes;
  no replacement numbered spec, repeated old review campaign or fake readiness.

### Acceptance and verification

- Given an exact approved S3-mode plan and current independently scoped inputs,
  when its measurement finishes, then a real binary PostgreSQL archive is uploaded
  once and independently verified at its immutable version before success/disposal.
- Given wrong endpoint/bucket/run/profile/credentials, stale/unsigned reservation,
  lost authority, excess space/time, failed readback, substituted version/content or
  insufficient retention, when checked, then refuse without fallback/retry and
  retain the primary copy if its backup is unverified.
- Given a legacy independent plan or full campaign, when checked, then original
  identity/admission/defaults remain compatible, and no small/S3 transfer earns
  campaign/restore/Production/A41 credit or a new operational attempt.
- Given completed offline implementation, when reported, then exact executed
  commands/results distinguish verified code from missing real engine, capacity,
  secrets, runtime/monitor/clock/action and backup/restore observations. Overall
  Story 27.4 remains in progress and A41 open until its separate full requirements.

### S3 final review triage — 2026-10-29

One three-layer pass reviewed this S3 delta. All13 individual findings are
retained below; B4/E1 share one cleanup cause. No intent gap or spec re-derivation
is needed: patches correct demonstrated existing states without a new public
surface. Provider IAM/project observations remain unverified operational inputs,
not inferred technical passes.

| Finding | Verdict | Route and verified evidence |
| :--- | :--- | :--- |
| B1 | medium | patch (resolved): Remote backup usage is read but not added to the pending archive; an80%-used allocation can cross headroom. Use existing backup observation before capture/PUT. |
| B2 | medium | patch (resolved): pg_restore --list reads only TOC; native archive integrity claim needs bounded full decode without a database restore. Existing captured archive is the demonstrated state. |
| B3 | medium | patch (resolved): verified() accepts a rehashed receipt missing archive/security/native fields. Reject malformed existing receipt state and bind it to durable upload intent before removal. |
| B4 | medium | patch (resolved): Inherited stop exceptions bypass the S3 disposition save; exact existing failure state lacks mandatory custody reporting. |
| B5 | maybe-false | defer: Different actual access-key/secret pairs do not independently measure IAM principal identity. The current outside-approved plan binds claimed identity+digest, but no real provider keys/authority were inspected. Severity medium, unverified; settle with current native credential-to-principal evidence before operational admission. |
| B6 | maybe-false | defer: Project metadata is uploader-supplied; fixed destination and signed reservation bind the owner assertion, not a native current bucket-owner measurement. Severity medium, unverified; settle with current native bucket/project ownership evidence before admission. |
| B7 | medium | patch (resolved): Synchronous archive hash loops have no chunk-level deadline/cancellation/authority checks; large/slow reads can overrun original execution bounds. |
| B8 | low | patch (resolved): This fixed Days30 destination route rejects Years defaults. Correct README to state explicit Days-only support; do not broaden the provider/profile in this patch. |
| B9 | low | patch (resolved): Expected TLS hostname denial can emit BrokenPipeError, not only ConnectionResetError; direct fixture exception correction is enough. |
| B10 | medium | patch (resolved): Active cleanup summaries promise removal even though new S3 mode retains primary/staging until verified; correct current metadata, retaining previous text under history. |
| E1 | medium | patch (resolved): Confirmed same stop-exception disposition issue asB4; shared cause, separately retained finding row. |
| V1 | medium | patch (resolved): Pre-verified gap: removing bucket prerequisites leaves18 S3 tests green. Add invalid versioning/lock/retention/encryption cases proving zero uploads and retained unverified state. |
| V2 | medium | patch (resolved): Pre-verified gap: removing kubectl --stdin leaves18 tests green. Add real kube-to-run offline executable transport coverage for binary forwarding and validation. |

All 11 patch findings (10 root causes, including the duplicated B4/E1 claim)
are corrected and verified. B5/B6 remain medium-unverified provider identity/
ownership prerequisites in the deferred ledger; neither waives a gate.

### Implementation result and current handoff

Platform's optional S3 adapter and its single ordinary inspection are complete.
Five concrete issues found during this delta were corrected: binary-input log
redaction, setup failure descriptor cleanup, FIFO refusal before blocking open,
credential-byte rechecks before every provider request, and exact approved-plan
metadata on the immutable object/readback. None was deferred. The necessary
shared seam is `eng/helm-qualification/qualify.py`'s bounded private binary stdin/
stdout; ordinary defaults stay compatible. No campaign admission, topology,
workload, dependency or toolchain input changed. Its source/byte evidence is in
[the single report](../../../evidence/tests/27-4-retention-verification-evidence.md#platform-s3-calibration-integration--2026-10-29-current).

The coordinator's final reviewed run passes 60/60 tests (24 S3 + 36 independent)
in 21.534s with zero failures/errors/skips or traceback. Earlier 53/53 and 3/3
checks are archived snapshots; their source changes were covered by this final run.
Campaign/capacity/chart74/74 and14 qualifier cases pass. One of the89 shared
cases remains environment-blocked by an absent nested Builds source, reproduced
on pristine HEAD; separate root-declared source evaluations pass2/2 without
passing that broader gate. The report records exact commands, raw results,
initial duplicate-discovery/fixture issues and the named blocker/reopen trigger.
No red/green, live-provider, actual-restore or full-qualification claim is made.

The existing index/catalogue now select a clearly incomplete optional-S3 small
draft with **37 nulls** and10 current native-source bindings. Actual destination,
local candidate curl and CA references are bound; real credential values were
not read. The former31-null Linux drafts, approvals and historical23/9 readiness
receipts retain their original bytes. Those old source checks are historical
after this change; they are not rerun or relabelled as current verification.
The new mode uses local same-filesystem staging and a genuinely off-node signed
S3 reservation, replacing only its Linux backup transport prerequisite.

The selected host remains192.168.1.30/node1. Its recorded containerd runtime and
missing Docker socket are unchanged observations: this integration does not
install an engine or adopt the protected cluster. Actual engine, signed net
capacity/primary/provider allocations, private staging/archive bound, exact
credential/runtime/monitoring refs, run/key/profile and UTC/action/window still
precede prepare/launch. Original calibration approval persists and its one attempt
is unused; host capture stays consumed. Story27.4 remains in progress, full
qualification/Production unproved and A41 open.

### Final reviewed outcome

The approved S3 implementation is complete. One three-layer final pass
produced 13 individual findings: 11 patch findings (10 root causes) were
corrected; two medium-unverified provider IAM/project observations remain
operational prerequisites. The final native path now checks additive remote
headroom, fully decodes archive data to `/dev/null`, validates closed receipts
against durable upload intent, preserves cleanup custody through exceptions
and checks original authority/time/stop state between hashing chunks. Bucket
prerequisite negatives and actual executable kubectl binary transport are
covered. Selected default-retention support is explicitly Days-only.

Final code verification is **60/60**; existing campaign/capacity/chart **74/74**
and qualifier **14/15** evidence stands, with its unchanged missing-nested-Builds
error still explicit. No broader gate is claimed green. Current selectors
bind the reviewed 37-null draft and ten native sources; earlier drafts and
receipts preserve their bytes. Story frontmatter returns to `in-progress`
because full qualification and A41 remain open; this does not reopen a code
review or consume the existing approved calibration attempt.

## Owner-selected Platform host — 2026-10-29 (current)

The owner directed **“use the one defined in Hexalith.Platform : 192.168.1.30”**.
Use Platform's existing `node1` definition for this continuation; no additional
host-selection approval is needed. This identifies the host, not a signed
reservation, isolated engine or independent backup allocation.

Platform's [recovery destination definition](../../../../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/evidence/epic-4/recovery-destination-setup.md)
backs its source node up to Scaleway `hexalith-recovery-points`, region `fr-par`,
under `memories/`. The defined destination is object storage, not a mounted Linux
directory on node1. Its historical setup grants no current calibration proof.
The existing calibration runner requires private primary/backup directories and
different host, pool, filesystem and failure-domain identities. Platform's read-only
S3 readback helper and offline PostgreSQL recovery planner supply no live backup
adapter. A node1-local second directory cannot establish independent backup.

The [single report](../../../evidence/tests/27-4-retention-verification-evidence.md#owner-selected-platform-host--2026-10-29-current)
and existing preparation index/catalogue bind exact source hashes and the owner
selection. The remaining choice is to integrate Platform's existing S3 backup or
bind a genuine independent Linux mount; no transport or independence requirement
has been silently substituted. Existing run approval persists, its attempt is
unused, and the host capture remains consumed. The small draft's 31 technical
nulls, original source/approval bytes and absent operational state are preserved.
No remote contact, credential read, installation, prepare or launch occurred.
Story 27.4 remains in progress; full qualification/Production unproved, A41 open.

## Resumption after pushed changes — 2026-10-28 (current)

Existing implementation/source bindings remain intact: focused verification
passes 23/23 artifact hashes and 9/9 source bindings. The local 14 CPU Docker host
exceeds the small 10.25 CPU/19GiB gross budget; that observation establishes no net
reservation, isolated target or independent backup. The draft retains 31 nulls;
no executable plan/state exists. The [single report](../../../evidence/tests/27-4-retention-verification-evidence.md#resumption-after-pushed-changes--2026-10-28-current)
and existing preparation index bind the exact checks, source revisions and local
metadata limits. Existing run approval persists and its launch remains unused;
the host capture stays consumed. No completed implementation/review is repeated.
Actual operational inputs still precede execution; Story 27.4 in progress, A41 open.

## Host capture completed through kubectl — 2026-10-28 (current)

The owner's **“use kubectl”** supplied the approved node1 capture's transport.
The unchanged script ran once in a bounded temporary diagnostic Pod. Capture took
0.897811s; orchestration and removal took 5.372118s. Exact-UID deletion, API absence and a
separate kubelet runtime read verified removal. No existing workload or credential
changed. The [single report](../../../evidence/tests/27-4-retention-verification-evidence.md#host-capture-through-kubectl--2026-10-28-current)
and index/catalogue bind commands, hashes and limitations. The host-capture attempt
is consumed; do not repeat it or request SSH access for this completed action.
The calibration launch remains unused and owner run approval remains accepted.

Observed 32 CPUs, 120387510272 available RAM bytes and 845941534720 free root bytes
are not net reservations. The configured Docker socket is unavailable; node1
runs containerd 2.3.3. Actual isolated engine, signed reservations, independent
Linux backup and runtime/time/authority bindings remain missing; the small draft
still has 31 null fields. Do not install Docker or substitute the existing cluster
under this metadata action. Story 27.4 stays in progress and A41 open.

## Smaller calibration resource profile — owner-approved continuation, 2026-10-27

The owner asked why calibration reserves 16.25 CPU / 31GiB. Those are configured
budgets, not measured minima. The owner replied **“ok”** to revising and measuring
a smaller calibration profile before requesting more hardware. This supersedes
only the earlier requirement that independent calibration keep those compute caps.
It authorizes the necessary Platform runner and focused offline test changes.
Preserve prior scope/approvals as history; no Git write, dependency change or
infrastructure launch is part of this implementation. Actual prerequisites still
precede a live attempt. Story 27.4 stays in progress and A41 open.

### Intent and decisions

Provide an explicit smaller independent calibration candidate: PostgreSQL
**2000m CPU / 4GiB RAM**, aggregate **10250m CPU / 19GiB RAM**. All other existing
application, sidecar, control, Scheduler and host allocations stay unchanged.
These are initial configured ceilings pending real measurement; report no proven
minimum, performance result or qualified capacity. Keep the legacy independent
16250m/31GiB plan supported and full campaign defaults/admission byte-stable.

Plan-bound limits select the candidate, including PostgreSQL requests/limits and
memory tuning (1GB shared_buffers, 3GB effective_cache_size for the small choice).
The original template's 4GB/12GB tuning must not survive in the 4GiB candidate.
Keep TLS, SCRAM, durability, probes, credentials, identities and all other object
fields unchanged. Reuse the existing maintained topology; create no new runner.

The exact signed plan/profile identity already includes limits. Bind admission,
net reservations, persisted/rendered resources, metrics checks, inspect and result
to the same selected limits. Reject mixed, modified or insufficient limits and
missing/stale readbacks. Preserve the existing schema/application identity and
fail-closed finite-campaign rejection; a small calibration grants no campaign,
C1/C2/Production/A41 credit and cannot supply same-input proof for a larger target.

Workload is unchanged: separate150000-record backlog; two125/s writers;
>=1800s common overlap; >=450000 accepted records; >=900000 component operations.
Keep topology/replicas, original startup/execution/cleanup/one-attempt budgets,
latency/errors, complete physical/WAL/rewrite checks, 20% storage headroom and
independent backup/security requirements. Do not silently increase caps on failure.

### Code map and tasks

- [x] `references/Hexalith.Platform/eng/helm-qualification/independent_calibration.py`:
  preserve legacy limits, expose the explicit small candidate, validate exact
  selection and use selected caps throughout reservation/admission/topology/sample
  and result/inspection paths. Prefer specializing only the independently admitted
  PostgreSQL object; leave shared campaign sizing/environment code unchanged when
  possible. The original signed plan remains immutable after preparation.
- [x] `references/Hexalith.Platform/eng/helm-qualification/test_independent_calibration.py`:
  add meaningful tests for small+legacy admission, complete PostgreSQL sizing and
  memory tuning/security preservation, selected metrics bounds, insufficient/mixed/
  mutated reservations and identity, unchanged workload and campaign refusal.
  Cover actual persisted prepared resources where feasible using existing doubles;
  no daemon/cluster or fixture-as-measurement credit.
- [x] `references/Hexalith.Platform/eng/helm-qualification/README.md`:
  document the candidate selection, compute breakdown and pending live measurement;
  retain the existing full campaign budget and all technical prerequisites.
- [x] Coordinator: update this spec, the single retention evidence report,
  `docs/operations/access-telemetry-full-qualification.md` and the existing
  preparation index/catalogue after verification. Preserve all old receipt/draft
  bytes; retain the old draft and create a clearly incomplete small candidate copy
  with updated actual source references. Preserve unresolved inputs as null and
  the original unused attempt. Refresh affected hashes without inventing authority.

The implementation subagent owns Platform code/tests/README only. The coordinator
owns Memories records, verification receipts and this section's task completion.

### Acceptance and verification

- Given a complete small plan and current exact signed reservations, when admitted,
  then compute10250m/19GiB and PostgreSQL2CPU/4GiB with1GB/3GB tuning are used in
  actual prepared resources and enforced by native readbacks.
- Given a legacy independent plan or full campaign, when validated/rendered,
  then its former caps/tuning/acceptance remain unchanged; the small schema is
  rejected by campaign qualification and earns no live qualification credit.
- Given insufficient, mixed, drifted, unsigned or stale inputs, when checked,
  then admission/monitoring refuses and no budget, retry or acceptance is relaxed.
- Given the completed offline change, when reported, then exact focused commands,
  results and limits distinguish code verification from pending live measurements.

Run relevant independent calibration and unchanged campaign capacity/lifecycle/
chart regressions using the existing private pinned Helm binary. Perform one
ordinary inspection of this delta; do not repeat older completed review campaigns.
Retain exact source revisions from Git in the single report. The supported live
run remains pending actual engine/storage/reservation/runtime/time inputs.


### Result of this continuation

Implementation and offline verification are complete. Initial independent36/36,
unchanged campaign/capacity/chart74/74 and final affected2/2 pass; one intermediate
strengthened-fixture failure and corrected1/1 rerun are retained in the single
report and exact command manifest. Coordinator actual-template checks pass4/4.
Three ordinary-inspection issues are fixed, none deferred. The new incomplete
small draft retains31 nulls; old approval/draft bytes and unused attempt are intact.
Configured10.25CPU/19GiB is not measured capacity. Live measurements remain pending
actual engine, reserved capacity, independent Linux backup and runtime/time inputs;
Story27.4 stays in progress, full qualification/Production unproved and A41 open.

## Host reservation and independent calibration capability — 2026-10-26 (active continuation)

This is the current owner-authorized scope; earlier implementation/reviews and
historical approvals below stay intact. Complete available preparation using this
Spec 14 and the single retention report. Do not launch infrastructure, execute
calibration, contact Kubernetes clusters, change dependencies/submodules, stage,
commit or push. Configured access permits bounded read-only host/Docker metadata
only. Story 27.4 remains in progress and A41 open. No previous live permission is
revived. Do not ask the owner to manufacture a missing prerequisite packet.

### Owner run approval — 2026-10-27 (current)

The owner's **“I approve”** is accepted for the proposed one isolated
non-Production calibration run within the existing limits and exact owned
cleanup. No repeat approval is needed for unchanged scope. This supersedes the
earlier preparation-only launch hold; it does not waive actual technical inputs
or mint an operational signature/profile identity. The existing draft has31 null
inputs, including the isolated Unix Docker engine, primary/independent Linux
backup paths, reservations, monitoring, authority/clock and window. Supported
`--calibration inspect` returns exit1 / `invalid-operational-input` because no
prepared state exists. No prepare/launch or attempt consumption occurred.
The single report and existing preparation index/catalogue bind the approval and
readiness receipt. Story27.4 remains in progress; A41 open.

### Approval record reconciliation — 2026-10-27

The existing preparation index/catalogue now consistently record accepted
`launchAuthorized:true` with `launchReady:false`. Their prior flags and prerequisite
wording remain under `history`; the catalogue hash is refreshed. Missing absolute
window, exact executable plan and operational authority bindings remain technical
prerequisites. No repeat owner approval, completed review or implementation suite
is required; original approval/draft bytes, limits and unused attempts are preserved.
The single report records focused documentary verification. No launch occurred;
Story27.4 remains in progress and A41 open.

### Kubernetes metadata access — 2026-10-27 (current steering)

The owner said **“you can access to kubectl”**. This supersedes the earlier
Kubernetes-contact restriction for bounded read-only metadata through the existing
`jpiquot@local` context. Seven reads succeeded in 1.735s against node1 / 192.168.1.30;
node identity, allocatable resources, existing requests, metrics, filesystem and
storage inventory are now observed. The single report and preparation index bind
the exact commands, sanitized artifacts and hashes. Earlier SSH-only blocker notes
remain history of the host-script transport; SSH is not required for these reads.
Keep the original host-local capture's approval and unused attempt unchanged.
No exec, pod creation, workload change, reservation, calibration or launch occurred.
Signed net reservations, isolated engine and separate primary/independent Linux
backup remain missing; observations grant no campaign/Production/A41 credit.

### Approved observation: access remains blocked

The owner replied **“approve”** for the exact prepared <=60s node1 metadata
capture. This scope remains authorized; no capture attempt has started or been
consumed. Local and Windows agent checks show no available authentication agent;
no console tool or SSH config is available. Do not repeat rejected credentials,
guess accounts, mutate credentials or contact Kubernetes to bypass that blocker.
The [single report](../../../evidence/tests/27-4-retention-verification-evidence.md#approved-host-observation--2026-10-26)
and existing index bind the approval receipt. Resume the unchanged capture when a
working existing trusted host-local access channel is available. No reservation,
calibration, infrastructure or broader action is authorized by this reply.

### Access resumption — 2026-10-27

Local-only checks at **17:12:46Z** confirm the existing dispatch blocker:
Linux `ssh-add -l` and Windows
`/mnt/c/Windows/System32/OpenSSH/ssh-add.exe -l` each returned **exit 2,
authentication agent unavailable**. Neither configured SSH file exists, this
shell is not node1, and no host-console tool is exposed. No rejected credential
was retried, no SSH transport or remote command ran, and no capture attempt was
consumed. The exact approved script and approval receipt still match their
indexed hashes. The existing index/catalogue now bind the private
`access-resumption-20261027-4txekp_v/access-checks.json` receipt; the single report
records its exact scope and verification. No implementation or completed review
was repeated. Resume the unchanged approved capture when a working existing
trusted host-local channel is available; Story27.4 stays in progress and A41 open.

### Tasks & Acceptance — current continuation

- [x] Locate existing reservations and eligible same-input calibration evidence.
  Given retained host/provider records, distinguish actual signed authority from
  observations. Search allowed local evidence/owner repositories, excluding skills
  inside references. Record exact scope, actual nulls and evidence hashes.
- [x] Establish current observable candidate capacity using only bounded read-only
  configured access. Start node1 / 192.168.1.30; protect all existing workloads.
  Unchanged requirement is net 16250m CPU / 33285996544 bytes (31GiB), Linux primary
  and independently backed backup. Gross totals/load/free bytes confer neither
  competing commitments nor a reservation. Report blocked access truthfully.
- [x] Resolve the missing independent calibration command boundary in owning
  Platform `eng/helm-qualification`, reusing existing Qualification bounded
  process/lifecycle/ownership primitives rather than creating a Memories runner.
  Provide supported independent prepare/inspect/launch/monitor/stop/remove or
  equivalent commands with separate plan/authority/reservation admission. No
  finite campaign profile, synthetic fixture or internal C2 call may substitute
  for this independent bootstrap. Full campaign admission must remain unchanged
  and must reject calibration results unless its actual existing checks pass.
  A complete independently approved plan must bind exact isolated target,
  physical engine/host/source/tool/image/value/credential inputs, actual separate
  storage allocation, independently authenticated time/status, original budgets,
  measurement commands and exact resource cleanup authority. Missing operational
  data refuses before mutation; do not fabricate complete inputs or receipts.
- [x] Prepare the concrete independent measurement target and native command plan
  from actual supported sources, including a separate 150000-record backlog lane,
  two 125-record/s writers for >=1800s common overlap, >=450000 accepted records,
  >=900000 component operations, physical heap/TOAST/all support/index state,
  WAL/rewrite, CPU/memory/latency readbacks. Preserve same-input requirements and
  all campaign security gates; calibration output earns no C1/C2/A41 credit.
  Reserve one attempt, zero retries/restarts, <=600s startup, <=50400s execution,
  <=900s cumulative stop/remove (51900s total). PG caps remain 8000m/16GiB;
  aggregate 16250m/31GiB unchanged. No calibration storage allocation is invented
  from campaign single-collection diagnostics. Missing capability or inputs must
  remain explicit instead of describing unsupported commands as executable.
- [x] Run focused offline capability/failure/cleanup checks and unchanged campaign
  admission regressions, with no daemon/cluster access. Coordinator performs one
  ordinary inspection of this delta only; do not repeat completed reviews or
  launch adversarial review loops. Record exact checks/limits in the single report.
- [x] Update the existing preparation index/catalogue and campaign register with
  actual results, concrete command support, monitoring/failure/verified cleanup
  plan and remaining authority/reservation/measurement gaps. Preserve original
  contents as history. Present exactly one concrete bounded next action for
  approval only after all possible preparation. Do not imply approval can replace
  missing capacity or independent backup. Leave campaign sizes/renewal count null
  until compatible real measurements exist.

### Implementation return — 2026-10-26

Available implementation/preparation is complete. Platform's independent
`PG-INDEPENDENT-CALIBRATION-1` mode supplies the six lifecycle commands and native
separate150000-record lane, two125/s writers, actual component-counter, physical
heap/TOAST/all support/index/WAL/rewrite and fresh CPU/memory/latency readbacks.
It reuses Qualification's bounded process, original budgets, persistent ownership,
failure capture and verified disposal; the application gate has its own explicit
run/plan/component binding. Finite campaign admission remains unchanged and rejects
the independent schema. Actual missing operational inputs still refuse.

The [single report](../../../evidence/tests/27-4-retention-verification-evidence.md#independent-calibration-capability-and-blocked-host-access--2026-10-26)
retains exact commands, initial/final failures and limits: existing campaign55/55,
focused20/20, final independent19/19, source Debug build0 warnings/errors after
pinned restore and direct C# gates6/6. Offline doubles confer no measurements.
One ordinary coordinator inspection of this delta is complete; five findings are fixed, none deferred.

The existing preparation index/catalogue retains earlier contents as history and
binds actual hashes/nulls. Both known node1 SSH paths failed before remote
execution; no credentials were retried. Current capacity, signed net reservations,
separate actual allocations and independent Linux backup remain unavailable.
A concrete automated host-local <=60s metadata capture is prepared as the single
next action for coordinator presentation, with no manually authored packet or
infrastructure mutation. This session lacks a working trusted dispatch channel.
No launch is authorized; approval cannot replace access, capacity or backup.
Campaign sizes/renewal count stay null, Story27.4 in progress and A41 open.

### Coordinator verification — 2026-10-26

The one ordinary inspection is complete. R1 fixed cumulative emit transport drift
and acknowledgement latency; R2 fixed the inherited suspended reporter phase;
R3 fixed unsettled measurement quiescence and rewrite monitoring under the original
execution budget; R4 added signed reservation identity/owner/validity/revocation
and retained 20% allocation-headroom failures; R5 made launch supervise measurement
and removal in the foreground, corrected CLI exit status and enforced the unchanged
4GiB WAL ceiling. All five are resolved; none deferred. Final combined Platform
verification passes **86/86**, and Memories gate verification passes **6/6**.
Exact argv/logs and intermediate results are in the single report/current index.
No historical review was repeated. Original baseline/frontmatter and prior text
remain intact; Story27.4 stays in progress and A41 open. Current net capacity,
reservations, independent Linux backup, measurements and authority remain missing.

### Investigation available at dispatch

Memories HEAD is `092191bc` (use canonical `git rev-parse HEAD` in evidence);
Platform HEAD is `935d74b` (likewise canonicalize). Both source trees were clean;
Platform is ahead 1 / behind 16 relative to its already cached origin/main. No
fetch or reconciliation is authorized/needed. Platform has no root AGENTS.md or
.editorconfig; workspace baseline and owner architecture/README/configuration
were inspected. Its declared root location is an allowed dependency; no nested
submodule is initialized. Builds is not a planned code owner for this change.

Existing private preparation root remains
`/home/administrator/.local/state/hexalith/memories/access-telemetry/full-campaign-offline-20261025-buc4thfg`.
New `host-discovery-20261026/` contains source-preservation.json, original document
copies, remote-observation.py and transport.json/windows-transport.json. Both
strict-host-key SSH attempts to the historically verified account quentindv failed
exit 255 `Permission denied (publickey,password)` before any remote script ran.
First used configured Linux hexalith-kube-c1; second the two configured Windows
keys through native OpenSSH. Both known_hosts pins match the historical
`SHA256:cC09u9n08cO/+GKfx4TL6xMuFHQUiQXm3UFaF3TWFGw`; independent trust remains
unproved. No current CPU/available-memory/engine/storage measurement exists.
Readback keys under `.config/hexalith*` are age decryption identities, not an SSH
host grant. Do not probe those as host keys or use Kubernetes for discovery.
Do not repeat failed credentials or guess accounts. Existing 32-thread/134924496896
RAM/849498918912 free-root records are October 2 historical observations only.
The existing Scaleway backup lead is not the required independent Linux path.

The circularity is real: campaign_lifecycle.admit requires capacity.read_bound,
its same-input measurements and measured renewals before prepare. Keep that path
intact. qualify.py main currently exposes --campaign and --campaign-capacity only;
command-catalog.json explicitly has null independent bootstrap/monitor/stop/remove
and backlog commands. Resolve that missing supported capability in Platform, with
honest non-admission for unresolved physical inputs. The runbook and original
source-bound producer commands remain authoritative; no direct internal `_c2` or
fixture route is permitted. Missing live inputs cannot be solved by code/test
fixtures; this turn supplies implementation and a concrete bounded preparation
result, not measurements or a launch grant.

## Operational prerequisite resolution — 2026-10-25 (active continuation)

Continue the existing preparation; implementation/reviews and the original
inventory are not repeated. The [current prerequisite result](../../../../../docs/operations/access-telemetry-full-qualification.md#operational-prerequisite-resolution--2026-10-25-current)
and existing [preparation index](../../../../../docs/operations/qualification/full-campaign-preparation-2026-10-25/preparation.json)
bind the new actual inputs and retained evidence.

- [x] Identify the retained larger host candidate `node1` / `192.168.1.30`
  (32 threads, 134924496896 total RAM bytes), its current retained node identity,
  and actual Scaleway recovery destination/credential references. Record their
  scope and validity limits; none establishes a campaign reservation or grant.
- [x] Retrieve the unchanged pinned Dapr 1.18.7/Gateway 1.5.1 artifacts and verify
  all six Dapr linux/amd64 manifest/config chains. Bind real paths/hashes/images
  into the existing private drafts. Existing Platform Dapr rendering/validation
  passes on these changed inputs; no supported prepare or rollout is claimed.
- [x] Make the host custodian's read-only argv and one bounded Platform calibration
  action concrete in the existing command catalogue. Explicitly retain missing
  actual target, independent bootstrap command packet, backlog command, authority
  and reservations; the full campaign cannot bootstrap its own missing measurements.
- [-] (withdrawn by scope reset 2026-11-01) Obtain the actual net 16250m/31GiB host/engine and Linux primary/independent
  backup reservation packet, scoped credentials/providers/trust, same-input
  calibration/renewals, application/provider/reporter/CNI artifacts and clean
  adopted source. Only then run supported prepare and present a complete prepared
  plan before requesting launch authorization.

The 14-slot host stays rejected. The larger host's October 2 gross capacity is
not current net capacity; its existing protected cluster cannot be substituted.
Story 4.0 backup/credential references are concrete leads, not this campaign's
Linux-backed allocation or finite authority. The Redis/FalkorDB restore expired
October 2. No measurement, renewal count, reservation term, run identity or grant
was invented. All original workload, timing, security, cleanup and historical
profile requirements remain unchanged. Results continue only in the single
retention report. Story 27.4 remains in progress and A41 remains open.

## Actual operational inputs — 2026-10-25 (active continuation)

The owner requests operational preparation only. Platform's full-campaign
implementation and its one ordinary review are complete; neither is repeated.
The [current operational plan](../../../../../docs/operations/access-telemetry-full-qualification.md#operational-input-preparation--2026-10-25-current)
and [prepared input index](../../../../../docs/operations/qualification/full-campaign-preparation-2026-10-25/preparation.json)
bind this continuation. Earlier implementation and review sections remain intact.

- [x] Inspect local source/contracts, artifacts and historical evidence without
  cluster/daemon/external access. Retain raw source/tool/configuration hashes and
  provenance limits; preserve the existing staged and unstaged changes.
- [x] Retain actual local tool copies/support hashes, Helm archive verification,
  PostgreSQL/OpenBao immutable pins, full graph input/credential/monitoring
  requirements and all25 parent-ordered C1 gates in the finite workload contract.
- [x] Record actual host observations and supported offline sizing, retaining null
  schedule/PG/backup allocation when measurements do not support selection.
- [x] Specify exact supported prepare/inspect/launch/monitor/stop/remove commands,
  producer handoff, original budgets, failure/disposal evidence, and the smallest
  bounded external prerequisite actions with their cleanup plans.
- [-] (withdrawn by scope reset 2026-11-01) Bind actual compatible measured renewals, immutable runtime/provider/reporter
  inputs, trusted UTC/status/monitoring, scoped credentials, clean adopted source,
  aggregate reservations/independent backup and outside-approved action authority.
  Only then run supported prepare and present its actual artifacts for launch
  authorization. The incomplete private draft is not executable or approved.

Eight local version/help/sizing commands passed; sizing itself remains blocked on
`compatible-finite-renewal-plan-required`. No prepare or lifecycle command was
attempted, no state/run identity issued, no infrastructure launched, no ordinary
review or implementation test suite repeated, and no Git write performed by this agent. The
14-slot host is short by2250m before competing demand against the unchanged
16250m/31GiB model. The actual producer also requires an approved clean committed
source worktree; this continuation does not commit the existing changes.

Keep the336h envelope provisional, C2/C4 at50400s, original C3 at777600s, real
1/24/168h cohorts,900s purge,24h reclamation and900s cumulative stop/remove.
Dependency pins, historical profiles, completed WINDOW evidence, all25 C1 gates
and the full security/workload/cleanup contracts remain unchanged. Story27.4 is
in progress and A41 is open. No launch authorization is requested while required
inputs are missing. Results are appended only to the existing single report.

Artifact verification and the report disclose concurrent external commits in
all3 repositories, including initial preparation JSON files. Original package/
toolchain/profile/document/gate bytes are preserved; HEAD/index preservation is
not claimed. No concurrent Git change was undone. The root's recorded dependency
gitlinks remain unchanged; working submodule HEADs advanced externally.

## Supported full-campaign environment and lifecycle — 2026-10-25 (active continuation)

The owner's current instruction supersedes earlier implementation handoffs below: the finite campaign profile and authority/continuation implementation are complete. Implement Platform's supported full-campaign environment and lifecycle in the owning repositories. Reuse Platform/Builds' existing runner, descriptor, readiness, cancellation and disposal contracts; do not create a Memories environment runner. This is implementation work, not another planning-only handoff. Preserve the original baseline frontmatter, historical profiles, completed WINDOW evidence, all 25 C1 gates, existing workload/timing/security/cleanup requirements and every dependency pin. Do not launch infrastructure, contact clusters, initialize/update submodules, stage, commit or push. Story 27.4 and A41 stay open. Missing actual measurements, reservations, credentials and authority inputs remain explicit prerequisites, never fabricated evidence. Do not request launch authorization until a complete concrete operational plan is reviewable.

### Implementation map — lifecycle continuation

- Platform: `eng/helm-qualification/qualify.py`, new `campaign_lifecycle.py` and `campaign_environment.py`, existing `campaign_capacity.py`, `chart/templates/application.yaml`, `chart/templates/_helpers.tpl`, focused lifecycle/qualifier/chart tests and README. Existing `toolchain.json` and owning architecture remain authoritative and unchanged.
- Builds: `src/libraries/Hexalith.Builds.Module.Cli/ModuleCommandApplication.cs` exposes the existing `TestEnvironmentContractReader` through `validate --environment`; README documents the command. The existing descriptor schema and runtime contracts remain unchanged.
- Memories: existing `tools/access_telemetry_campaign_profile.py`, `tools/verify_access_telemetry_lifecycle.py` and qualification/authority consumers; `docs/operations/access-telemetry-full-qualification.md`; this Spec 14; single report `_bmad-output/initiative-memories/evidence/tests/27-4-retention-verification-evidence.md`.
- Read the required Hexalith baseline and relevant tracked owner guidance/configuration/tests before editing each owner. The workspace baseline is `references/Hexalith.AI.Tools/hexalith-llm-instructions.md` (declared root dependency); never discover/load/execute a skill inside `references/`. Work from each owning repository. Initial Memories, Platform and Builds working trees were clean on `main`.

### Tasks & Acceptance — lifecycle continuation

- [x] Supply the real full-campaign PostgreSQL/OpenBao/Dapr topology with Placement, Scheduler/reminders and application/reporter configuration through Platform's existing environment/runner contracts. Given missing operational credentials, immutable runtime inputs, independent clock/authority or capacity prerequisites, preparing/launching must fail closed before infrastructure mutation; offline fixtures are never live evidence. Preserve the real chart and dependency pins.
- [x] Implement persistent exact-run ownership, bounded monitoring, cancellation/failure capture and supported stop/disposal. Given restart, timeout, cancellation, partial creation or drift, the runner retains durable original ownership and applies original cumulative budgets; exact stop/removal verification must distinguish foreign/retained resources and never claim success with owned remnants. Use supported Platform/Builds lifecycle commands, including inspectable preparation and explicit launch, monitoring, stop and removal paths.
- [x] Integrate existing finite capacity admission and Memories qualification consumers so launch inputs/descriptor/readback bind the exact profile, source/configuration and physical target. Preserve all 25 gates, renewal/C3 origin, security, workload and cleanup invariants; no shortcut to full qualification or A41.
- [x] Complete focused offline failure/cancellation/isolation/cleanup checks and affected capacity/consumer regressions without infrastructure or cluster contact. Record exact commands/results and any actual blocked checks. Complete one ordinary review of only this new continuation after implementation/tests, resolve substantive findings, and do not repeat earlier completed reviews or use an adversarial multi-review loop. Implementation agent returns before review; coordinator owns that one review.
- [x] Continue this Spec 14 and the single retention report; update the existing campaign register with the supported lifecycle commands, concrete conditional disposal plan and remaining operational inputs. Keep all unexecuted campaign work, Story 27.4 and A41 open. Do not create another spec or retention report.

Implementation may adjust API/file details to match the actual existing owner contracts while preserving these requirements. Record such choices and verification in this section/report. The active continuation is bounded to implementation/offline checks and one ordinary review; previous sections remain historical evidence and do not authorize live execution or repeated review.

### Review triage — lifecycle continuation (one ordinary review)

This review covers only the new lifecycle delta from the clean session heads:
Memories `7b0c8b5692600e293346eea7a84652eb87e4c346`, Platform
`fbac4610309c6f9f9df334cfd5b029dcb3a9e354`, Builds
`e171c5a788eab183b32683431b084198c9b8d373`. The original spec baseline is preserved.
The requested single ordinary coordinator review replaces the skill's adversarial
review layers and loopbacks for this continuation. Earlier reviews were not repeated.
The reviewed diff includes untracked implementation/tests and is retained at
`/tmp/spec14-lifecycle-review-byod03ka/changes.diff`; no Git staging occurred.

| ID | Verdict and verified behavior | Resolution |
| :--- | :--- | :--- |
| R1 | high: one-shot readiness races scale-to-zero; completed reporter Pods are rejected; expected-fault resources are reported ready. The ephemeral-Job subclaim is false: the producer unsuspends/reuses its fixed Job (producer_common.py:651–659,2436–2503), so undeclared extra Jobs must remain rejected. | Resolved: original-budget startup/reporter settling, fixed Job and successful Pod lineage, truthful expected-fault readiness; undeclared Jobs still refuse. |
| R2 | high: Docker stop/removal omits verified gate/Lease/workload quiescence; volume names alone cannot distinguish recreated foreign volumes. | Resolved: exact gate/Lease/workload quiescence, volume creation and primary-directory identity, retained backup/evidence, explicit unverified disposition. Stop/reopen/remove preserves the original deadline and requires the unchanged stopped-node lifecycle receipt. |
| R3 | high: generated Dapr install inputs can change after preparation; same-UID workload image/configuration drift escapes observation. | Resolved: prepared artifacts are held/revalidated before mutation; live admitted image/configuration/resource/security drift refuses. Only the exact source-authorized C4 settings and resource deltas are allowed in their bounded intervals, with strict restoration. |
| R4 | high: a leader can exit while its descendant retains output files; cancellation then skips the surviving process group. | Resolved: bounded pipe draining, process-group termination and descendant reaping cover timeout, cancellation and early leader exit; safe outcome metadata survives. |
| R5 | high: failures retain a generic code and omitted command logs but no sanitized resource failure snapshot before stop. | Resolved: bounded sanitized resource/event/termination capture precedes containment; capture failures cannot replace the original terminal cause. |
| R6 | high: whole-filesystem headroom and six PG counters do not enforce component reservations or complete required aggregate monitoring. | Resolved: authenticated complete allocation/PG/runtime receipts bind source, exact target and original ownership; stale/missing/excess data refuses. Expected-error allowances require exact rule/resource/window attribution and retain one cumulative budget across receipts. |
| R7 | medium: polling replaces descriptor/readback files that consumers pin by raw hash; readers can receive a replaced or mixed pair. | Resolved: immutable descriptor/readback pairs remain available for their full freshness interval; atomic latest reference and lock-free inspection support coherent pinned Memories consumption. |

Coordinator acceptance of these fixes also exercised stop/reopen/remove, the
unchanged C4 environment/resource faults and restoration in
`access_telemetry_producer_common.py:1038–1110`, and continuity/observability at
lines1162–1195. The corrections retain exact stopped-node identity, bounded
source-authorized fault deltas, cumulative metric allowances and declared
`monitoring` namespace ownership/readiness/resource budgets. All seven substantive
findings are resolved; none is deferred. No second ordinary/adversarial review,
new spec, historical review or planning loop was launched.

Final coordinator verification passed **37/37 lifecycle tests**, **3/3 affected
process cancellation/timeout tests**, and **18/18 Memories handoff/profile/cleanup
tests**. The existing capacity lane passed18/18, actual application Helm rendering
2/2, pinned Dapr rendering passed, and the Builds Debug CLI build passed with zero
warnings/errors. Exact commands, intermediate failures and two broader-suite
limitations are retained in the single report. These are offline results, not
live topology, capacity or qualification evidence.

Implementation choice: Platform extends its existing `Qualification` runner through
`CampaignQualification`; Builds' two-module Redis persisted-profile executor is not
a Kubernetes environment provider. The existing Builds reader is exposed through
`validate --environment`, and Memories only validates the handoff. No Memories
environment runner or alternate qualification authority was introduced.

The implementation/offline continuation is complete. The [campaign register](../../../../../docs/operations/access-telemetry-full-qualification.md#supported-platform-lifecycle-commands--2026-10-25)
contains all six supported commands and the remaining real measurements,
reservations, immutable artifacts/configuration, credentials, trusted sources and
authority inputs. Story27.4, full qualification, Production and A41 remain open.
No infrastructure/cluster operation, dependency update, staging, commit or push
occurred; no operational authorization is requested for the incomplete inputs.

## Smaller full campaign profile — 2026-10-25 (current implementation scope)

This owner-authorized continuation controls the present work. Continue this Spec 14 and the single report; preserve the completed WINDOW local functional evidence, all implemented authority/continuation work, historical profile constructors/identities and original baseline frontmatter. Implement a smaller full qualification profile across the owning repositories; do not create another planning-only handoff or a Memories environment runner. Platform owns sizing/configuration/infrastructure/lifecycle; Memories owns assertions and profile-bound evidence semantics. Read the workspace baseline, relevant tracked guidance/configuration and owning architecture before edits. Do not launch infrastructure, contact clusters, change dependencies, initialize submodules, stage, commit, push or change sprint state. Overall Story 27.4/A41 stay open, dates provisional. Operational authorization is requested only when actual launch inputs and disposal plan are complete and reviewable; missing measurements are blockers, never invented evidence.

### Investigation and Code Map — smaller campaign

- `tools/verify_access_telemetry_lifecycle.py` owns historical canonical PG1/PG2/KVM constructors, selectors, `calculate_capacity`, `evaluate_capacity_admission`, `collect_capacity_evidence` and full consumers. Existing KVM hash is `95aa36e8aba8d9914566f6df894c33098739251040dd0cc4b2917f76a994ccdb`. Its 400 GiB/70-80-90% rule, multiplier 2, 128 GiB reclamation floor and seven-day exclusion must remain historical rules. Do not merely lower their constants. Add an explicit new-profile path only after exact inputs are bound; unbound proposals may size/inspect but cannot authorize execution or reinterpret old evidence.
- `tools/access_telemetry_c1_gate_semantics.py` C1.13 currently recomputes continuous horizon inventories `{1h:900000,24h:21600000,7d:151200000}` against the old formula. New finite-campaign semantics must be explicit and profile-bound; keep all other 25-gate semantics, distinct Operations/Security records, authority/current-status/freshness and C1.24 parent ordering.
- `tools/access_telemetry_producer_common.py::_c2` overlaps two 125-record/s writers for 1800 seconds: 450000 accepted records, at least 900000 component operations; 150000 backlog remains required. `_c3` starts with an empty lifecycle table/index, seeds 125 rows each at 168/24/1 hours, and seeds 125 newer controls near the 168-hour boundary. Trace actual fixed workload, retry/idempotence, C1/C4 and due-index/reminder state before deriving a peak. Campaign duration does not imply continuous ingestion. Preserve all producer timing/coverage and the 50400-second C2/C4, 777600-second C3 ceilings, original reclamation and cleanup bounds.
- `docs/operations/access-telemetry-full-qualification.md` is the existing campaign register. It inherits 400 GiB and records only a host free-space observation, which is not reservation evidence. `docs/operations/access-telemetry-adapter-production.md` contains the old fixed 32 GiB control, 128 GiB workspace, three 16 GiB Scheduler allowances. Revision of those allowances is explicitly authorized for the new profile, with defensible formula/limits and missing-measurement admission.
- Owning Platform is the root-declared `references/Hexalith.Platform` repository. Its maintained `eng/helm-qualification/chart/`, `toolchain.json`, `qualify.py` and offline tests provide application render/admission and exact isolated cleanup; qualifier fixtures disable Scheduler and do not supply real PostgreSQL/OpenBao. Read ordinary source/documentation there; never load skills from `references/`. Implement campaign capacity/configuration through the existing Platform boundary (for example a cohesive module beside that qualifier), reuse lifecycle ownership rather than building a second framework. Preserve toolchain versions and historical chart fixtures unless a narrowly scoped real-profile override is needed. Relevant Platform architecture is `_bmad-output/planning-artifacts/architecture/architecture-platform-2026-09-27/ARCHITECTURE-SPINE.md`.
- Existing focused Memories tests are `tests/tooling/access_telemetry_lifecycle/` and `tests/tooling/access_telemetry_c1_interchange/`; extend meaningful cases for finite inventory, storage/compute admission, binding/drift and old/new identity separation. Investigate retained local private WINDOW evidence and other accessible measured artifacts without starting tools/services. Report exact unavailable paths/measurements instead of treating assumptions as observations.

### Tasks & Acceptance — smaller campaign

- [x] Investigate actual campaign requirements and accessible measurements. Given the unchanged producers and retained evidence, when sizing, then distinguish C2's 30-minute workload, C3's small long-lived cohorts, phase overlap/empty boundary, peak live/dead data and indexes, WAL, reclamation workspace, application/control-plane/Scheduler volumes, host workspace and a separate recoverable backup destination. Record source paths, exact measured values and limitations; no invented measurements or campaign-wide ingestion extrapolation.
- [x] Implement the smallest defensible new qualification sizing/configuration in Platform and assertion/profile semantics in Memories. Given measured operands or explicit conservative configured bounds, when sizing, then produce selected allocations and explain every term, rounding, safety margin and compute requirement. Given missing measurement, unreserved backing capacity, aggregate competing demands, stale/drifted inputs or insufficient CPU/memory/storage/backup, when launch admission runs, then refuse before any launch. Missing measurements may leave a provisional candidate with deterministic requirements; they cannot yield a ready/adopted/qualified profile. Bind actual tool/runtime/image/chart/values/render/component/application/reporter/storage/measurement inputs into a distinct canonical identity when available; preserve exact old identities/evidence and never imply qualification of 400 GiB.
- [x] Preserve behavioral coverage. Given the smaller candidate, when verifying capacity and gate packets, then enforce all 25 C1 gates, distinct Operations/Security records, two writers, 250 accepted records/s, at least 500 component operations/s, 30 minutes, 150000 backlog, real 1/24/168-hour cohorts, physical reclamation/newer-record/strong-read/freshness assertions and original execution/cleanup budgets. New finite 168-hour cohort admission must confer no continuous-seven-day workload or old-profile credit. Make new semantics usable by the owning consumer path once actual profile inputs are bound; a disconnected calculator alone is insufficient.
- [x] Run focused offline positive/negative checks for sizing math, component allocations/aggregate admission, incomplete or tampered profile inputs and historical identity separation, plus relevant authority/continuation regressions. No infrastructure or cluster contact. Capture exact commands/results. Complete exactly one ordinary review of this continuation and resolve its substantive findings; no adversarial multi-review loop.
- [x] Update this Spec 14, the existing campaign register and single retention report with selected allocations, sizing evidence, focused verification/review results, remaining Platform prerequisites and one concrete launch/disposal plan (exact target/context/ownership, supported route, resource and time limits, no retries, capacity/input admission, failure capture, stop/removal verification and exclusions). Keep actual operational identities or measurements explicitly missing where unavailable; do not request operational authorization for an incomplete plan. Parent remains in-progress and all unexecuted campaign gates/A41 remain open.

### Coordinator sizing acceptance correction — finite C1 renewal workload

The unchanged authority code (`gate-capture-window-invalid` / `run-expired-during-verification`) limits technical captures to96h and observe/fault/purge/reclaim to the original<=72h collection window. One C1 collection cannot authorize the216h C3 or336h campaign. Its parent-hash graph also prevents refreshing root identity evidence while silently reusing dependent stale decisions. The initial1350500-row /24GiB PG candidate omitted finite fresh C1.9/C1.10 collections required during continuation. That initial sizing is not a full-campaign allocation; the implemented dynamic renewal-aware formula supersedes it without changing policy or resetting C3.

Account for a source-bound finite renewal plan, its full throughput/backlog/other command inventories, real capture/parent/decision windows and overlaps with C3's exact cohorts, purge deadlines, newer control and reclamation assertions. Derive selected allocations from the admitted renewal bound; no invented collection duration/count or continuous-ingestion extrapolation. Missing or incompatible renewal inputs must refuse before launch. This is a coordinator acceptance correction discovered after the one ordinary review, not another review or planning workflow. Existing parent state, original baseline and evidence remain unchanged.

### Review Triage Log — smaller campaign (one ordinary review)

The single ordinary review is complete. Root verified all four findings against the consumer paths and accepts them within the approved continuation. All four findings are fixed; exact focused regression results are in the single report; no second review, planning loop, reversal or launch is required.

| Finding | Verdict / verified evidence | Required resolution |
| :--- | :--- | :--- |
| First-use measurement freshness bypass | high: `selected_campaign_profile` and CLI receipt admission disable initial freshness without authenticated prior fresh admission; a new 48-hour-old measurement profile can enter launch selection. | Fixed: strict fresh issuance with authenticated independent UTC/boot clock; outside-approved original receipt/issuer/key required before C3 dispatch and verified for archival continuation. Actual three-day selection keeps the immutable profile/C3 origin; missing/foreign anchors refuse. |
| Refresh changes backing identities | high: `admit_launch` substitutes the storage list without comparing original pool/failure-domain/allocation identity; a foreign fresh receipt can pass with the old digest. | Fixed: refresh compares original pool/failureDomain/Linux/allocation ownership before accepting observations; all foreign backing permutations refuse and need new adoption. |
| Input drift prevents owned cleanup | high: disable command construction and fallback reopen all finite capacity inputs; changed components/receipts refuse before owned gate patch/scale. | Fixed: original held owner plan/profile/physical target/session/Lease authorize actual disable-only and fallback despite component/measurement drift; foreign target/session/Lease denials remain. Failure packets retain the captured original profile. |
| Historical packet source-set regression | medium: the current validator unconditionally adds a file absent from old committed producer closures, so authentic historical PG2 packets fail exact-set validation. | Fixed: committed verifier imports authenticate source-closure version; authentic old C0/C2-C4 sets pass archival validation, actual current imports are mandatory and historical source cannot earn finite-profile credit. |

### Smaller campaign implementation handoff — 2026-10-25

Platform's additive finite capacity/configuration path and Memories' explicit
profile-bound authority/consumer/runtime semantics are implemented. The renewal
acceptance correction is implemented as dynamic minimal4GiB allocation math over
an explicitly validated finite schedule: R=650000*N+700500 cumulative live/dead
records, then the configured4096B/record bound requiring measurement,25% margin, full rewrite/WAL/fixed terms,
20% free and4GiB rounding. The former24/57/16GiB values are a single-collection
lower bound and are superseded for the full campaign. Fixed non-data primary
storage is33GiB; compute16250m/31GiB. No exact full-campaign PG/backup allocation
is selected until actual compatible renewal/workload/timing/isolation inputs bind.

All25 descendants recapture on each root refresh; the owner consumer binds actual
captures to an outside-approved round and unchanged campaign/C3 origin. Original
72h collection/24h review/96h capture, phase/cleanup/purge/reclamation budgets and
C3 exact-row/newer-control/physical assertions remain. Source-bound per-round
measurements, C2 drain, unchanged cohort/due/reminder readback and no unrelated
live/dead/support state are required. Missing proof refuses; synthetic unit
schedules are not operational evidence and no real renewal count is invented.

The [single report](../../../evidence/tests/27-4-retention-verification-evidence.md#smaller-finite-campaign-implementation--2026-10-25)
records exact focused fixes/checks, sizing/measurement limitations and the narrow
C# fallback/existing restore-assets blocker. The [campaign register](../../../../../docs/operations/access-telemetry-full-qualification.md#conditional-concrete-launch-and-disposition-plan--not-ready-for-authorization)
records the concrete conditional target/disposal plan and missing actual timeline,
measurements, reservations, original-admission issuer/key/UTC custody and full
Platform lifecycle/routes/identities. It is not deployable or ready for operational
authorization. The one ordinary review is complete and four findings are fixed;
final coordinator verification and documentary evidence are complete. Parent stays
in-progress and all unexecuted full/A41 gates stay open.

Focused fix evidence: Platform capacity/CLI18/18 (1.367s); Memories finite/profile/
review-fix15/15 (8.637s); affected authority/review/offline/frozen25/25 (42.276s,
before final C3 reservation measurement detail, followed by the15-case rerun);
two failed legacy cleanup cases corrected and rerun2/2 (80.535s). Exact commands,
failed-check disclosure and pre-fix coordinator33/41 compatibility results are in
the single report. Both repository diff checks pass. No broad verification or
second review was run during fixes. Final coordinator checks pass33 authority,41 retention,18 capacity and16 finite-consumer cases; the single report records exact commands/results and preservation checks. No finding is deferred.

Implementation may adjust API/file details after inspecting existing contracts while satisfying these criteria. The user has authorized implementation and focused checks already; no intermediate approval gate is needed. Earlier current-scope authority sections below are completed retained context, not instructions to redo those implementations or relaunch historical runs.


## Full-gate authority and continuation — 2026-10-25 (current implementation scope)

The owner explicitly requests implementation of the two Memories-owned prerequisites in `docs/operations/access-telemetry-full-qualification.md`, focused verification and **one ordinary review**, with no planning-only handoff. This section controls the present continuation; earlier functional launch instructions are completed history. Preserve the original baseline, this Spec 14, the single retention-verification report, and all pre-existing user changes. Overall Story 27.4 stays `in-progress`, A41 and all full-campaign gates stay open. No infrastructure launch, cluster contact, dependency/version change, staging, commit, push or sprint-state mutation. Proposed campaign dates remain provisional. Platform still owns environments/capacity; add no Memories environment runner.

### Investigation and Code Map

- `tools/verify_access_telemetry_lifecycle.py::_validate_predecessor` structurally parses predecessor/v2 and then always refuses. Its callers cover producer launch, offline checkpoints, terminal/preflight; `_authenticate_preflight` also has an unconditional refusal. The producer launcher incorrectly expects legacy `approvals` objects after v2 validation, copies a small import set and resets its process timeout on each invocation.
- `tools/access_telemetry_c1_owner_run.py`, `access_telemetry_c1_owner_dispatch.py` and `access_telemetry_c1_owner_custody.py` already inspect the adopted owner, outside-approved plan digest, exact record/session/source/target/custody/action and freshly read withdrawal state with held private files and readback. They are prerequisites, not by themselves qualification authority. Investigate and reuse their contracts before editing. `access_telemetry_c1_interchange.py` strictly parses v2 refs/manifests, but its v1 dispositions require independent review; owner mode needs explicit version dispatch rather than weakening the historical protocol. GitHub authority remains the stronger legacy protocol, not a required institution for sole-owner mode.
- The approved numerical policy is in `_bmad-output/initiative-memories/spec-pg2-c1-authenticated-predecessor-interchange/p1-p4-security-operations-decision-packet.md`: 24-hour captures, 72-hour collection and 24-hour review/use phases, at most seven-day decisions, 96-hour gate evidence horizon, one-second future skew, trusted UTC sample age 60 seconds advanced using same-boot CLOCK_BOOTTIME, current status/whole-chain age at most 300 seconds and final authorization at most 15 minutes. Adopted private owner custody replaces institutional status/receipt services, not numerical freshness. The parent graph, especially C1.24 before C1.23/C1.25, and all gate semantics remain mandatory.
- `tools/access_telemetry_producer_common.py::_C3Journal` locks/fsyncs hash-chained command results and reuses exact prefixes, but has no durable execution start/deadline or in-flight marker, and initial runtime inspection precedes journal checks. `_c3` binds target/source/runtime in its context but not explicit session authority. Investigate actual contracts and existing tests before deciding the minimal extension. Bound any uncertain interrupted operation; do not silently repeat mutations or reset consumed time.
- Existing focused verification is `tests/tooling/access_telemetry_lifecycle/test_retention_verification.py` and `tests/tooling/access_telemetry_c1_interchange/test_owner_{run,dispatch,custody}.py`. Retention semantic validators, source verification, cleanup and credential-safety assertions must survive. Runtime independent UTC and exact current profile checks remain mandatory. New kind profile adoption is separate work; current KVM identity must not qualify the proposed kind/Dapr target.

### Tasks & Acceptance — authority and continuation

- [x] Implement actual full-gate sole-owner predecessor verification in the existing lifecycle consumer boundary, with explicit owner-mode versions/bindings where needed. Given an outside-approved plan and private current status, when all exact same-session/source/profile/target references, 25 distinct technical gate packets, dependencies, cleanup, source/command evidence and distinct accepted Operations/Security decisions verify, then allow the relevant authorized non-Production action. Given missing, wrong-owner/profile/session/target/action, expired/revoked/unknown references or tampered bytes, then refuse before target or dependent operations. Hashes/labels inside a proposed predecessor cannot appoint their own approval root; retain legacy refusal and stronger-protocol rules.
- [x] Wire verified authority through producer, offline, terminal and close-out continuation consumers that read C1, including CLI routes and frozen-source imports. Given a freshness bypass flag, forged summary/preflight or mixed authority, when used at an execution boundary, then recheck current authority and refuse. A read-only inspection must not become authority. No publication or Production permission is inferred from qualification.
- [x] Extend C3's existing durable journal/launcher for verified multi-day continuation. Given fresh approved same-session continuation authority and an exact completed prefix, when resumed, then retain the original start, real UTC/elapsed interval, fixed 777600-second ceiling and every observed cohort/reclamation bound. Renew short authority windows only through explicit outside-approved records without widening any freshness/session policy or resetting budgets. Recheck authority before operations and during long waits; stop with bounded cleanup on withdrawal/expiry. Given wrong session/context, journal tampering/truncation/reordering, interrupted uncertain mutation, concurrent run, reboot/clock regression or exhausted original budget, then fail closed before further work. Keep C2/C4's 50400-second ceilings and cleanup limits.
- [x] Execute focused positive/negative verification covering valid owner authority, all 25 gates and distinct role records, continuation over multiple days, wrong owner/profile/session, expired/revoked references, tampering, interrupted execution and exhaustion. Use real temporary files and actual consumer/journal paths; simulated elapsed inputs in unit tests confer no live elapsed evidence. Preserve existing retention, physical reclamation, strong-read/newer-control and cleanup assertions; no infrastructure or cluster contact during tests.
- [x] Update the single current report and relevant runbook/handoff/campaign register with exact implementation/test results and remaining Platform lifecycle, service, capacity and new-profile prerequisites; complete one ordinary review and resolve its substantive findings. Keep local WINDOW evidence unchanged, all campaign/A41 gates open and dates provisional. Do not mark the parent spec/story done; this is prerequisite implementation only.

### Review Triage Log — authority and continuation (one ordinary review)

The context-free ordinary reviewer found four implementation defects. All were verified against the consumer code and accepted as `high`; all four are now resolved within the approved scope. No planning loopback, code reversal or second review is required. The reviewer also exercised actual `_c3` through its legitimate prefix (controls, empty preflight and all three seeds), interrupted the read-only 1-hour wait, then resumed the exact approved journal/state without replaying seeds. Its earlier journal-only positive test is insufficient orchestration coverage by itself.

| Finding | Verdict / evidence | Resolution |
| :--- | :--- | :--- |
| The immutable 900-second authorization prevents C2's required 1800-second workload | High: the pinned plan/status equality and five-second rechecks terminate every valid C2 before its workload can complete. | Fixed: a finite outside-approved grant bounds renewable current verdicts; each verdict retains the15-minute ceiling and300-second status limit, exact plan/record/session, action subset and earliest expiry. Actual parent C2 supervision crosses the first short verdict boundary; out-of-grant/session/action renewal refuses. |
| Owner terminal validation reads legacy reviewer labels from approval references | High: `_validate_terminal_bundle` requires `reviewer` from owner ArtifactRefs, which only contain path/hash/length; the resulting set is unused. | Fixed: removed the unused legacy reviewer extraction. Actual complete owner terminal, preflight and postflight functions pass over distinct C5/C6 records and the outside-approved bundle; changed bundle authority refuses. Git clean/index facts are local fixtures and no repository is staged. |
| Fallback disable is blocked by the execution authority it must clean up after | High: actual missing-authority `--disable-only` returns1 before any kubectl operation; the initial identity read remains gated and fallback omits child context. | Fixed: cleanup authenticates the original private approved plan independently of expired/withdrawn execution, then verifies the physical target, approved runtime and exact owned Lease. A per-execution nonce is retained in primary/fallback context; active foreign invocations, including the same session with another nonce, and changed targets refuse. Actual expired/withdrawn CLI cleanup and failed-primary fallback pass; missing original approval anchors still deny. |
| Parent C3 supervision gets a fresh ceiling instead of the original remaining budget | High: the actual supervisor with launch-style environment allowed a2-second child to pass in2.323seconds with1000ms left on its approved C3 origin. Only operation children currently receive the original deadline. | Fixed: parent admission and supervision authenticate the same approved original UTC/boottime origin, reject exhaustion before child launch and clamp the remaining timeout. A real2-second local child cannot pass with1second remaining. Actual `_c3` retains its controls/empty-preflight/three-seed prefix across an interrupted wait and explicitly approved simulated3-day continuation without seed replay or origin reset. |

Implementation evidence: [current authority/continuation results](../../../evidence/tests/27-4-retention-verification-evidence.md#owner-authority-and-continuation-implementation--2026-10-25). Final coordinator runs pass **33/33 authority/continuation/review-fix tests in 65.539 s** and **41/41 retention/cleanup tests in 86.559 s**; the unchanged owner prerequisite lane passed **106/106**. Syntax checks on eight files, current-profile validation, whitespace checks and preservation readback pass. The single ordinary review is complete; all four accepted findings are fixed, with none deferred. All five tasks in this prerequisite continuation are complete. Actual Platform inputs/services/lifecycle/capacity, new kind-profile adoption and launch authorization remain prerequisites. The original baseline and parent `in-progress` state are unchanged; no full gate or A41 state changes.

Review-fix command from Memories root: `PYTHONPATH=tests/tooling/access_telemetry_lifecycle python3 -B -m unittest -v test_owner_review_fixes test_owner_authority.OwnerAuthorityTests.test_current_reference_revocation_unknown_expiry_clock_and_withdrawal_refuse test_owner_authority.OwnerAuthorityTests.test_child_wait_cannot_reset_the_original_c3_deadline` — **10/10 passed in27.455s**, no failures/errors/skips; `/tmp/story27-review-fixes-final.log`. Only tests covering the edited authority/consumer/producer files were run for the fixes. Test clocks and controlled C2/terminal/target facts confer no live elapsed, infrastructure, full-campaign or A41 credit.

Implementation may adjust API details from the investigated existing code while satisfying every acceptance criterion; do not replace the approved policy with the stronger historical institution or infer live evidence from fixtures.


Approved 2026-10-21 by the owner's **“do recommended”** response. This replaces accumulated preparation, source-freeze and review-loop instructions. The owner subsequently requested removal of obsolete history; superseded continuation specs, preparation diaries and execution proposals are removed. Outstanding resource disposition is recorded in the [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#retained-resources).

## One outcome

Prove local retention with the existing `functional-retention` test: one writer emits 125 records in cohort A and 125 in B at least 1800 real seconds apart. At 3600-second retention, A remains strongly readable before expiry, then becomes strongly absent with due-index cleanup and reminder progress within 900 seconds. B must remain unchanged. Keep real Dapr/PostgreSQL, stored-row/TTL observations, signed-clock validation and UTC/monotonic measurements. No fake time, injected results or direct backend writes.

## Prepare once, run once

1. Use Platform's supported local tool **4.35.2**, source mode and Debug project references. Keep the declared Dapr **1.18.1** and PostgreSQL **18.6** immutable images. Platform/Builds owns environment, readiness, resource limits and disposal; Memories owns assertions.
2. Select one isolated copy of the required source/configuration or reserve the selected build outputs against concurrent rebuilds. Build once. Record the runner payload, loaded application/dependency files, test entry/imports, owner manifest, generated Platform/Dapr configuration and image identities. Preserve supported resolver/direct-mapping checks. Changes to an actual input require rebuilding/rechecking that affected input; unrelated Markdown, reviews, Git HEAD changes alone, or files in unused modules do not invalidate frozen inputs. No 19-repository byte census, repeated source-settling loop or private verification framework.
3. Prepare one concrete local run plan: resolved paths, tool/artifact identities, fresh evidence directory, resource ownership/limits, absolute window, retries and disposition. Keep the existing 14400-second execution ceiling, 600-second startup within it and separate 900-second stopping ceiling. Check actual capacity/isolation once immediately before launch. The current time window ends 2026-10-25T14:42:22Z (latest full-budget start 10:27:22Z); a later run needs a new window.
4. Obtain one operational authorization for that complete plan. It covers setup, test and normal stopping/disposition; no separate approval for unchanged steps, passing results or evidence-file hashes. Default: one launch, no automatic restart; uncertain cohort submission may reconcile the same identity once. Any startup retry must be explicitly bounded in that plan. Material changes to target, actions, permissions or resource/time limits require a new decision. The current approval implements this contract; it is not an approval of an as-yet-unprepared live plan.
5. Run the existing command below. Keep a failed result and fix the concrete failing input; do not restart the preparation ceremony. Old retained resources are outside this run's disposal authority.

From the selected Platform source directory in the [current report](../../../evidence/tests/27-4-retention-verification-evidence.md), with `RETENTION_EVIDENCE` set to a fresh canonical repository-relative JSON path under the declared Memories owner (the supported tool refuses absolute evidence paths):

```bash
dotnet tool run hexalith-module -- test \
  --manifest references/Hexalith.Memories/module/hexalith.module-manifest.v2.json \
  --profile functional-retention --mode source \
  --evidence "${RETENTION_EVIDENCE:?set the fresh owner-relative JSON evidence path}" --output json
```

The runner invokes `tools/verify-access-telemetry-lifecycle.py` through its selected-test handoff. Do not invoke the historical VM checkpoint or construct a handoff manually. Version/help checks establish CLI availability only; model/startup compatibility must still pass.

## Finish and report

Functional completion requires passing native TRX and `functional-observations.json`, plus Platform's actual terminal result and successful bounded resource disposition. Failure, withdrawal or unverified disposal is recorded explicitly. Update the [single current report](../../../evidence/tests/27-4-retention-verification-evidence.md) with versions/configuration, command, timestamps, behavioral result, log/artifact paths and disposition. Keep private credentials out of the report. One ordinary review of changed behavior is sufficient; no repeated three-reviewer/readback chain for documentary changes.

| Track | Owner | Evidence | Review state | Completion state |
| :--- | :--- | :--- | :--- | :--- |
| Local functional retention | Jérôme Piquot; Memories assertions, Platform/Builds lifecycle | WINDOW run `0673d50339f4e1058c26e3a9b2d680a2`: real125/125, both pre-expiry reads, TTL/strong absence/index/reminder/B checks passed; native completed/0/HXI005 and1/1 TRX | One ordinary review complete, no substantive findings; actual native removed/unverified:false and exact private cleanup verified in5.366938 s | Local functional track complete. One launch consumed; engine stopped. Parent27.4 stays in progress; full qualification/Production/A41 remain open. |
| Full qualification / A41 | Jérôme Piquot; Platform Operations and Security roles | Current per-gate inventory linked below | Pending | Deferred to a separately scheduled campaign; open |

## Full qualification and close-out checkpoints

The [current per-gate inventory](../../../../../docs/operations/access-telemetry-full-qualification.md) remains the full campaign's requirements/owner/state register, subject to adopting its exact current target/profile. Its workload, capacity, faults, backup/restore, long-duration, security, terminal and publication obligations do not gate local functional completion. Functional success earns no full-profile or Production credit and cannot close A41. Overall Story 27.4 stays in progress until its separate full close-out obligations are met.

### Full-campaign preparation — 2026-10-25

After the local pass, the owner answered **“I dont know, do recommended”** to selection of the remaining full campaign's target/profile and UTC window. Prepare the recommendation in the existing inventory/report, retaining this spec and its original baseline. The [recommended target and schedule](../../../../../docs/operations/access-telemetry-full-qualification.md#recommended-target-and-provisional-schedule--2026-10-25) use Platform's maintained isolated kind/chart foundation, require a new exact full profile, and propose a separate 336-hour reservation containing the existing 216-hour C3 ceiling. The inspected Platform capability is chart/admission-only; it does not supply the required complete environment or capacity. Preparation does not make those missing capabilities ready.

**Code Map:** Platform's `eng/helm-qualification/{README.md,toolchain.json,qualify.py}`, `chart/templates/application.yaml` and `docs/contracts/test-environment-v1.md` establish the reusable lifecycle/chart seams and their limits. Memories' `module/hexalith.module-manifest.v2.json` declares only the local functional suite. `tools/verify_access_telemetry_lifecycle.py::canonical_pg_onprem_2_profile`, `validate_current_profile_inputs` and `run_story_27_4_producer_checkpoint` bind the former full identity and fixed producer ceilings; `_validate_predecessor` intentionally refuses current full-gate execution pending verified authority migration. The lifecycle runbook's qualification-tier/sole-owner sections also require verified multi-day continuation. Reuse these boundaries; preserve current pins, historical evidence, retained resources and all gate assertions.

#### Tasks & Acceptance — full-campaign preparation

- [x] `docs/operations/access-telemetry-full-qualification.md` — record the recommended isolated target, exact inspected toolchain, full-profile migration boundary, concrete Platform/Builds/Memories prerequisites and capacity finding. Given chart-only capability, when planning full qualification, then expose its missing services/lifecycle/storage instead of granting gate credit.
- [x] `docs/operations/access-telemetry-full-qualification.md` — propose an absolute UTC reservation covering setup, both 14-hour producer ceilings, C3's 216 hours, owner review, terminal state and final disposal. Given an unready target or missed boundary, when the proposal expires, then require a replacement schedule without extending a running budget.
- [x] `tests/27-4-retention-verification-evidence.md`, `docs/operations/access-telemetry-owner-handoff.md` and `epic-27-context.md` — reconcile the next action to that recommendation and preserve the local pass, parent in-progress and every full/A41 gate open. Given the owner's delegated selection, when recording preparation, then distinguish it from final profile adoption and operational launch authorization.

Preparation is documentary only. The owning Platform implementation/capacity, Memories' authority-consumer migration and multi-day continuation, exact new profile adoption and complete operational plan remain incomplete prerequisites. No infrastructure, dependency, Git or sprint state is changed by this continuation.

One ordinary review verified the recommendation, original/new profile distinction, capacity finding and 336-hour arithmetic. Its substantive finding was accepted: `_validate_predecessor` unconditionally refuses current v2 authority, and the runbook requires verified owner-mode migration and multi-day continuation before C2–C4. Those concrete Memories-owned prerequisites are now explicit in the campaign inventory and handoff. The preparation finding is resolved; the underlying implementation remains open. No execution prerequisite is silently deferred or marked passed.

| Review finding | Verdict / evidence | Resolution |
| :--- | :--- | :--- |
| Full-gate consumer migration missing from campaign prerequisites | Medium: `_validate_predecessor` always refuses current v2 authority before C2–C4 launch; the lifecycle runbook also requires verified multi-day continuation. Environment/profile changes alone leave execution blocked. | Added explicit Memories-owned authority/continuation work and completion evidence to the inventory; reconciled report, handoff and epic context. Implementation stays open; the preparation omission is fixed. |

## Review Triage Log — corrected pre-expiry window and complete plan

One context-free ordinary review found no substantive findings in current behavior/tests and the complete WINDOW plan. Independent330/36/58/489 hashes, nonzero1089/35/50 source documents and14 Server source checks matched. All59 current affected case IDs have passing executed evidence across the disclosed56/56 prior-import run, settled28/28 retry run and5/5 selected focus; no single final59-suite claim. Root independently audited actual native1/1/TRX/artifact hashes, complete local behavior and genuine removed/verified disposition. No finding was deferred and no repeated three-layer/documentary review chain was run. Parent/full/Production/A41 states stay open.

## Review Triage Log — Sentry admission and next launch

One context-free ordinary reviewer found no substantive findings. Capture ordering cannot deadlock startup; all exact discovery/security checks remain. Genuine nonzero 35/50 document source proof and two negative refusals pass. Independent hashes match 330 selected / 36 model / 58 operational / 489 runtime inputs. The exact command, single-dispatch controls, fixed bounds and owned cleanup were reviewed. Root replaced inherited review/correction administration fields only, then bound the actual owner scope authorization to the final plan and command. No repeated review or permission request is required. Historical READ cause remains unproved and no live pass is inferred.

## Review Triage Log — read-attribution diagnostics and next launch

One context-free ordinary reviewer read the current-continuation diff and concrete plan, found no substantive issue, and independently rechecked 330 selected / 36 model / 54 operational / 489 runtime hashes with no mismatch. Root read the changed source/tests and independently reconciled all 103 current affected case IDs to passing executed evidence. The stale test-only shape expectation and missing copied observer fixture were corrected with named passing reruns; their original failures are retained, without a single all-green suite claim. No finding is deferred. The existing active spec's one-review simplification replaces the generic three-layer chain and keeps the parent in progress.

The owner's actual **“authorize next lunch”** statement authorizes one next launch under unchanged limits; final file binding is recorded as coordinator action, without claiming owner review of later hashes. Concrete plan and exact command are in the single current report. The only selected runtime source change is the diagnostic Python consumer. Source/Debug, pins, all retention assertions and security remain unchanged. Preparation readback refused and corrected an inherited evidence-relative basename before any launch, retaining prior evidence. The current report now records startup-admission refusal before cohorts, the consumed launch, and verified supported/private disposal; no cause or retention pass is inferred.

## Review Triage Log — capability diagnostics and CAPABILITY plan (current ordinary review)

One context-free reviewer checked the diff from `c7957a641067be2d28c8697caa2a90c671685f22` and the concrete fresh private plan. No substantive application diagnostic defect was found. Root accepted both operational findings and verified the corrections; no finding is deferred.

| Finding | Resolution / evidence |
| :--- | :--- |
| P2: latest start checked only before admission; execution/stopping omitted absolute endpoints | Private controller rechecks before dispatch, and a shared deadline helper clamps UTC/monotonic execution and stopping. No retry or budget reset. |
| P2: pre-launch disposal required an absent stopping receipt; failed collector startup needed ownership evidence | Explicit stopping/failure anchors once, disposal reuses the receipt, and collector PID/start is persisted before execution release. Supported `down` uses only an actual plan; missing identity is recorded inapplicable and cleanup failures remain unverified. |

Final private control tests **23/23**; observer regressions/source-binding cases **48/48**. Root also corrected a helper-name collision found during patch inspection and verified the actual admission path. Application lanes: **83/83** Capability, **297/297** Server telemetry and **73/73** Python. The owning fully external-source Server build blocker remains disclosed separately; the compatible candidate's Server/lifecycle source builds pass. Exact commands, limits and never-red disclosures are in the [current report](../../../evidence/tests/27-4-retention-verification-evidence.md). `CAPABILITY/root-review.json` and `root-preparation-readback.json` record the resolved findings and final 330/36/54/489 input checks.

The diagnostic continuation's offline tasks and preparation are complete. The owner subsequently approved one execution: `55eb672cd9f30d006caa815eae60a867` failed the missing-record assertion after both cohorts passed accounting; supported down and private cleanup are verified. Approval is consumed. The parent stays **in-progress**; no retention, full qualification, Production or A41 credit follows. The current report records the exact result and unresolved read-phase attribution.

## Review Triage Log — step-04 review, bootstrap-stage breakdown (loop 2)

Three layers (blind, edge-case, verification-gap) reviewed the loop-2 diff from preparation baseline `014a4ad3`. Verdicts are root's, after checking each claim against the code. No intent_gap or bad_spec was found, so no loopback is needed. The patches below go to the loop-2 implementer, and the `BOOTSTRAP` candidate and plan must be re-adopted afterwards.

| Finding | Verdict / evidence | Route |
| :--- | :--- | :--- |
| gRPC `PermissionDenied`/`Unauthenticated` from secret or configuration calls (`DaprException` wrapping `RpcException`, or a bare `RpcException`) is classified `DaprApi` (blind, edge-case) | **low**. `ClassifyRpc` maps only `DeadlineExceeded`/`Cancelled`/`Unavailable`, while invocation denials map to `RemoteDenied`. A secret-scope ACL or API-token denial, which generated configuration can produce, would be routed to the wrong owner. | patch: map both codes to the existing `RemoteDenied` kind (stage tells which call), update the enum doc, the locking test and the table. |
| Hosted test asserts status right after `Attempts >= 1`, but the catch-all calls `CompleteFailure` before `status.Publish` (edge-case) | **low**. `AccessTelemetryLifecycleBootstrapProgressTests.cs:133-136` starts from `NoData`, so it races. | patch (grouped as test robustness) |
| `PersistentRemoteDenial_…` waits only for `Attempts >= 1`, but the denial branch publishes `CapabilityUnproven` after `CompleteFailure` (edge-case) | **low**. `AccessTelemetryQualificationRejectionBreakdownTests.cs:215`: early records can be counted under `RemoteValidationPending`. | patch (grouped) |
| `WaitForAsync` has a fixed real-time limit of about 5 s (blind) | **low**. CI-load flakiness is plausible; raising the bound is a direct fix. | patch (grouped) |
| In-place marker-key-change terminal exit is untested (verification-gap, pre-verified, filed `defer`) | **low**. A regression gap at `AccessTelemetryLifecycleBootstrapService.cs:108`. The filed reason for deferring (pinned inventory) no longer applies, because these patches re-adopt test files anyway. | patch |
| No hosted test covers a failing Dapr `GetConfiguration` call (blind) | **low**. Every hosted test uses `DevelopmentDefault`, so the Configuration-stage catch-all is never run. | patch |
| Verifier accepts impossible bootstrap states (`failureStage` of `NotStarted`/`Published`/`Unobserved`; no cross-field consistency); fixtures and `PASS_BOOTSTRAP` model impossible states (blind) | **low**. | patch: restrict the `failureStage` allow-list to `Configuration`/`Secret`/`RemoteValidation`/`null`, add the cross-field consistency check to the diagnostic `rejectionBreakdownComplete` only, and use valid fixtures. |
| Breakdown tests hard-code the gate profile hash instead of `AccessTelemetryQualificationGate.ApprovedProfileSha256` (blind) | **low**, direct fix. | patch |
| Outcome table is incomplete or overclaims (blind, edge-case). Missing rows: post-queue remainder, `Unobserved` miswiring, published-then-terminal-clear, a mixed unavailable-plus-refused segment, `Canceled`/`Other` kinds, a store-reported absent secret as `DaprApi`, non-atomic lifecycle-versus-bootstrap snapshots, post-validation steps attributed to `RemoteValidation`. Overclaims: "attempts span startup" relies on time data that is not recorded, and stage cannot separate a hung retry from waiting to retry. | **low**. These are documentation accuracy gaps. | patch (report) |
| Evidence misreports: Python directory run shown as 129/129 though its log ends `FAILED (errors=1)` from `RenderTests.setUpClass`; impossible "18 RESOLVER copies equalled `014a4ad3`"; unnamed PDB 441→445 baseline; untested recording sites missing from the never-red list (blind) | **low**. These are honesty and accuracy gaps in the report. | patch (report) |
| `rejectionBreakdownComplete` has no lower bound, so an all-zero breakdown beside 125 rejections reads complete (blind) | carried: same location and claim as the loop-1 row "`rejectionBreakdownComplete` meaning overstated", **low**, rejected. All pre-queue rejections go through the two recording methods. | Rejected (carried). |
| Add a `Waiting` stage so a hung retry differs from waiting to retry; add a publication stage after remote validation (blind) | **low**, rejected as code. Either needs new response vocabulary, and the next action is the same (diagnose the failing stage's dependency). The table overclaim is corrected in the report patch. | Rejected (code); report patch covers wording. |
| Reviewed diff leaves out the spec (blind) | **false**. The workflow deliberately gives the spec only to the edge-case layer. | Rejected. |
| `Counters.Rejections` snapshot is not atomic under concurrent writes; record equality compares dictionaries by reference (blind) | **false**. Logging is synchronous inside the runner's emission loop, so no writer for that correlation is active when the result is built. Aggregate-last ordering serves the completion wait, and no caller compares breakdowns for equality. | Rejected. |
| A sixth stage value, `Unobserved`, beyond the spec's five names (edge-case, claim) | **low**, rejected. It is documented in the snapshot type and allow-listed in Python, and no consumer assumes five names. | Rejected. |

## Review Triage Log — bootstrap-stage breakdown and BOOTSTRAP plan (loop 2 ordinary review)

One independent read-only reviewer checked the loop-2 diff from `014a4ad3` and the concrete `BOOTSTRAP` plan. It found no High or Medium issue, recomputed the plan's 394 pinned hashes with no mismatch, and confirmed read order, single attempt completion, DI construction, owned dictionaries, adoption hunks and plan bounds. Root verified each finding (`BOOTSTRAP/root-review.json`).

| Finding | Verdict / evidence | Resolution |
| :--- | :--- | :--- |
| L1: a marker key rejected by sanitizer construction (for example under 256 bits) is recorded at `RemoteValidation`/`Format`, which resembles a malformed validation response | Low, verified: the sanitizer is constructed after remote validation succeeds | Documented attribution limit in plan `limits[2]` and the report table; lifecycle reason `ConfigurationInvalid` versus `RemoteValidationPending` separates them. No behaviour or call-order change. |
| L2: `attempts 0` also fits a slow or hung first call; one recorded failure is not necessarily persistent | Low, verified | Plan `limits[0]`/`[1]` and the outcome table now say "first attempt not completed (not run, in progress or hung)" and require attempts spanning startup for persistence. No field beyond the spec list. |
| L3: report/spec not yet updated | Low | Report section and spec updated with verbatim commands, never-red disclosure, blocker text, count changes and outcome table. |
| L4: read-order swap has no regression | Low, inherent race | Disclosed as never red; source-inspected. |
| L5: nothing proved the composed HTTP JSON options keep the explicit nulls the verifier requires | Low, not a current defect | Composition test serializes with the composed `IOptions<JsonOptions>` and requires all fields with nulls; a `WhenWritingNull` mutant turns it red. |
| N1-N4: shutdown leaves an attempt uncompleted; hosted tests asserted the initial status; trivial singleton assertion; candidate Builds index stat refresh; key change recorded at `RemoteValidation` | Nits | Disclosed; hosted tests now start from `NoData` (a removed catch-all publish turns them red); trivial assertion removed; index refresh disclosed. |

### Coordinator review of the loop-2 implementation

| Finding | Resolution |
| :--- | :--- |
| gRPC `PermissionDenied`/`Unauthenticated` from secret/configuration calls classified `DaprApi` | Both codes map to `RemoteDenied` for every call (the failure stage names the call); enum doc and `Classify` test updated. |
| Two tests asserted a status published after the waited-for progress (catch-all; persistent denial) | Both now wait for the published status/reason; `WaitForAsync` allows about 30 s. |
| In-place key-change terminal exit and a failing `GetConfiguration` call untested | Added a hosted in-place key-change test and a `DaprConfiguration`-sourced `GetConfiguration` failure case. |
| Verifier accepted impossible `failureStage` values; no bootstrap cross-field check; impossible fixtures | `failureStage` allow-list is `Configuration`/`Secret`/`RemoteValidation`/null; cross-field checks only in diagnostic `rejectionBreakdownComplete`; fixtures use valid states; inconsistent-bootstrap variant added. |
| Hard-coded gate profile hash in breakdown tests | Uses `AccessTelemetryQualificationGate.ApprovedProfileSha256`. |
| Report outcome table incomplete/overclaiming; verification and adoption statements inaccurate | Rows added (post-queue remainder, `Unobserved` composition, published-then-cleared, mixed segment, `Canceled`/`Other`, store-reported absent secret, non-atomic snapshots, post-validation attribution); persistence/hung-retry claims removed; Python directory, adoption (10 existing + 8 new + 2 hunk-only), PDB baseline and never-red statements corrected. |
| Candidate, bindings and plan hashes stale | Re-adopted the 7 changed files, recomputed selected inputs, rebuilt/rebound the Server proof, regenerated the plan, rechecked the reused engine, reran context and readback. |

## Review Triage Log — step-04 review, pre-enqueue rejection breakdown (loop 1)

Three layers (blind, edge-case, verification-gap) reviewed the loop-1 diff from preparation baseline `014a4ad3`. Verdicts are root's, after checking each claim against the code.

| Finding | Verdict / evidence | Route |
| :--- | :--- | :--- |
| Breakdown cannot separate emission-before-publication from a persistently failing Dapr configuration, secret or remote-validation call (blind) | **medium**. `AccessTelemetryLifecycleStatus(enabled: true)` starts as Degraded/`RemoteValidationPending`, and the bootstrap catch-all publishes the same pair for every non-format exception. Both hypotheses therefore yield `{RemoteValidationPending: 125}`, which defeats the one remaining launch's diagnostic purpose. | bad_spec: loopback. Grouped with the next row. |
| No bootstrap progress is captured anywhere, and the bootstrap catch-all does not log (blind) | **medium**, same root cause: bootstrap stage and progress are unobservable. | bad_spec (grouped). |
| Lifecycle reason is read after the null-sanitizer read, so a publication race is counted under `None` (blind, edge-case) | **low**. Real narrow window in `AccessTelemetryLifecycleLogger.Log`; swapping the read order is a direct fix. | Carried into the amended task (moot under loopback). |
| `rejectionBreakdownComplete` reason-sum and `<=` clauses are never decisive in any test (verification-gap, pre-verified) | **low**. Fixtures are all-zero or fail on another clause. | Carried into the amended task. |
| Runner `Since(before)` is never run against a non-empty baseline (verification-gap, pre-verified) | **low**. Same-process re-execution after a faulted attempt is reachable via `EvictIfUnsuccessful`, and current code subtracts correctly. | Carried into the amended task. |
| Production DI choice of the status-aware runner constructor is untested; `Unobserved` passes silently (blind) | **low**. `AddAccessTelemetryLifecycle` registers `status` unconditionally, and DI picks the 5-argument constructor today, but no test pins it. | Carried into the amended task. |
| Shared mutable `SortedDictionary` behind `IReadOnlyDictionary` in `Empty`/snapshots (blind) | **low**. No caller mutates it; wrapping is direct. | Carried into the amended task. |
| Missing Python negatives (non-dict, single missing field, out-of-range count); parity test hard-codes `Unobserved` (blind) | **low**. Validation logic rejects these, but untested. | Carried into the amended task. |
| Report precision: operational inputs 37→39 and newly selected Server sources unexplained; commands not reproducible; red/green sets differ; .NET broad-lane blocker lacks baseline; no outcome-interpretation guidance (blind) | **low**. The spec requires exact commands; the other gaps are honesty and readability gaps. | Carried into the amended task. |
| `rejectionBreakdownComplete` meaning overstated; post-queue remainder unbucketed (blind) | **low**, rejected. The flag concerns breakdown fields; pre- versus post-queue can be read from `enqueued` versus `attempted`. Fixing it would add counters. | Rejected. |
| Swallowed logger exception leaves an attempted record with no outcome (blind) | **low**, pre-existing, rejected. Counters still distinguish it (`rejected: 0`, `enqueued < attempted`), and the fix would add a counter. | Rejected. |
| Tests serialize with `MemoriesJsonContext.Options`, not the HTTP JSON options (blind) | **false**. `ConfigureHttpJsonOptions` copies the same camelCase policy and resolver chain, with no dictionary-key policy in either, so output is identical. | Rejected. |
| Full-qualification `access_telemetry_producer_common.py` ignores the breakdown (blind) | **low**, out of scope by contract (full qualification is separate). Verified that it reads fields individually, so the new field does not break it. | Rejected. |
| Explicit `null` to the non-nullable status constructor parameter (edge-case) | **false**. DI supplies the registered singleton; a source `null` is CS8625, an error under `TreatWarningsAsErrors`. | Rejected. |

## Review Triage Log — pre-enqueue rejection breakdown (loop-1 implementer self-review; code since reverted)

| Finding | Verdict / evidence | Resolution |
| :--- | :--- | :--- |
| Unused reasonless pre-queue `RecordRejected(string?)` | Low: a future caller would recreate an unattributed rejection. | Removed; pre-queue callers use the sanitizer-unavailable/sanitation-failed methods. |
| Python allow-lists not tied to Server enums; silent drops; overstated test names | Low. | Enum parity test; diagnostic `rejectionBreakdownComplete`; renamed variants and pinned reason codes. |
| `RecordActivity` race and catch-all `RemoteValidationPending` | Low, existing behaviour outside this correction. | Recorded as accuracy limits in plan, spec and report; behaviour unchanged. |
| Test gaps, nits, inspector copy and feasibility wording | Low/nit. | Mixed-segment test, field assertions, required `RejectionBreakdown`, docs, modified-copy record, asserted feasibility; re-adopted and re-verified. |

## Review Triage Log — sidecar-loss continuation

| Finding | Verdict / evidence | Resolution |
| :--- | :--- | :--- |
| Native shutdown completeness overclaimed | Medium: installed DCP stops public watchers before cleanup; a final Running snapshot does not prove exit. | Capture receipts now distinguish reported terminal state/exit code from delivered-record persistence and explicitly disclose absence. Stale-Running public-service regression passes; report/plan corrected. No lifetime or cleanup behavior changed. |
| Reported Terminated state discarded | Medium: controller termination is reported as Terminated by DCP but was mapped to unavailable. | Fixed safe-state list; public notification regression preserves Terminated and reported exit metadata. |

The single ordinary review is complete. Both patches are covered by the final **8/8** focused run and a clean compatible source/Debug model build. No findings deferred. Live retention, full qualification, Production admission and A41 remain open; no further launch is authorized.

## Spec Change Log

### Loop 1 — 2026-10-24, step-04 bad_spec loopback (pre-enqueue rejection continuation)

- **Trigger:** the step-04 blind review found the loop-1 breakdown cannot separate the leading hypothesis (cohort A emitted before the sanitizer was published) from a persistently failing Dapr configuration, secret or remote-validation call. The initial lifecycle status and the bootstrap catch-all both report Degraded/`RemoteValidationPending`. Verdict medium, grouped with "no bootstrap progress captured".
- **Amended:**
  - Task 2 now requires bounded bootstrap-stage evidence (attempts, stage, failure stage and kind, first-publication time, stage at rejection) plus the carried low-severity items.
  - Task 3 now requires reproducible commands and outcome interpretation.
  - Tasks 2–4 are unchecked. Code, the report section, the `BREAKDOWN` candidate and the plan are reverted or withdrawn.
- **Known-bad state avoided:** spending the last launch in the window (latest start 2026-10-25T10:27:22Z) on a run that could fail again as `{RemoteValidationPending: 125}` with no way to tell which hypothesis is true.
- **KEEP:**
  - Reuse `DIAG/loop1-reverted-implementation.patch` as the starting point: `git apply` it to `014a4ad3`, then extend it. Keep its shape:
    - the `AccessTelemetryQualificationRejectionBreakdown` record (own file);
    - `RecordSanitizerUnavailable`/`RecordSanitationFailed`, with the reasonless pre-queue `RecordRejected(string?)` removed;
    - kind counters published before the aggregate;
    - per-segment `Since(before)` deltas;
    - the status-aware public runner constructor chosen by DI;
    - camelCase `rejectionBreakdown` serialized through the existing options;
    - Python `bounded_rejection_breakdown` allow-listing;
    - an empty breakdown required on a pass;
    - any rejection still failing `functional-accounting-loss`;
    - retained `cohort-*-accounting.json` with `rejectionBreakdownComplete`;
    - the three JSON-level replays of the retained `dd8512…` identity, the mixed-segment logger test and the Server-enum parity test.
  - Keep the loop-1 diagnosis and its limits (`DIAG/diagnosis.json`, `evidence-comparison.json`): no cause is attributed, emission ordering is unchanged, and the 401 does not discriminate.
  - Keep all preparation invariants (versions, source/Debug, assertions, resources, one launch/zero retries, 14400/600/900 s, window).

## Dev Notes

### Pre-expiry observation-window correction — 2026-10-25 (current scope)

Resumption baseline **`22ff0afe00ccb337b0d76074c976f1a49ed61913`**; preserve the original frontmatter baseline and parent `in-progress` status. The approved simplification/handoff authorizes correcting the concrete failing input without another implementation approval. This continuation supersedes earlier completed continuation task lists for the current handoff. SENTRY's single launch is consumed and its engine is stopped. The new owner's actual authorization and single current invocation are recorded below; no old grant is reused. No new numbered spec, Git/sprint/dependency mutation or replacement preparation framework.

**Intent and boundaries.** SENTRY proved that a valid 16.996-second final observation started at age 3590 and crossed expiry. Make the selected consumer's two complete 125-record observations occur before expiry with room for their existing bounds. Use ages **3300 and 3450 seconds**: first read120 plus SQL10 ends by3430, second read120 ends by3570. These are scheduled targets, not guarantees under unbounded scheduling delay; enforce actual response eligibility, and refuse late work. Keep cohort spacing1800, retention3600, purge900, concurrency16, aggregate120, attempts/backoff, real UTC/monotonic, signed-clock/security/input checks, strong consistency, every record/hash/expiry, physical TTL, due-index/reminder and B-preservation assertion. Never shorten real retention, fake a live result, hide early absence, mutate old evidence, or change the retired VM sequence.

Coordinator ordinary review found no substantive findings and independently checked all330/36/58/489 hashes, source proofs, exact command, timing/SQL/privacy behavior and original operational bounds. The owner then said **"i authorize a live run"**. `WINDOW/approval.json` binds that actual statement to plan SHA-256 **`adaffa7461369aff3a48361710adbd2321ce6a6f6e1a570444535ffb004dd87d`** and command SHA-256 **`b3ad627d565a317283684ae9969c3f93e52feff9312bd00ad014d54dbe76aed5`**; coordinator binding is not a claim of owner review of later hashes. Actual admission passed once, then supported native run **`0673d50339f4e1058c26e3a9b2d680a2`** dispatched **2026-10-25T06:24:15.597776Z**, one launch/zero retries. Startup/readiness and the real local retention outcome subsequently passed, with verified actual disposition as recorded below. The original execution deadline is **10:24:15.597776Z**, with stopping900 separate; exact owned disposal follows automatically after controller terminal. No plan or selected runtime input may change during this invocation.

#### Code Map — observation window

- `tools/access_telemetry_functional_retention.py::_PlatformRetentionConsumer.execute/states/cohort`: selected sequence, fixed diagnostic phase names, bounded per-key request/response timing and previously validated expiries. Correct only this route; `_run_sequence` is historical.
- `tests/tooling/access_telemetry_functional_retention/test_selected_active_sequence.py`: real selected consumer under controlled UTC/monotonic/HTTP/SQL. Extend its deterministic batch-latency fixture rather than build a new harness. Existing `late-a`, early-absence, B-loss/mutation, TTL, source/gate and exclusive-evidence cases stay meaningful with truthful phase names.
- `tests/tooling/access_telemetry_functional_retention/test_selected_read_retry.py`: existing attempt/backoff/shared-budget guards and read-attribution/privacy cases. Add timing-boundary cases here if the helper is the lowest useful seam.
- Private `SENTRY=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-sentry-admission-20261025-z0opew38`: immutable actual failure, `read-attribution-summary.json`, existing preparation/engine/image/binding/readback/controller/disposal helpers. Coordinator reuses these in a fresh physical sibling; never modify SENTRY or root submodules.

#### Tasks & Acceptance — observation window

- [x] In the two existing Python test files, reproduce the schedule defect before changing production, then cover corrected16-second and near-budget batches, SQL10, late dispatch/response, genuine early absence with slow guard, and unchanged B/TTL/retry/security/privacy behavior. Record exact executed red/green commands, results, inventory deltas and never-red cases; no test-only clock earns live credit.
- [x] In the selected consumer, schedule complete observations at3300/3450 with truthful finite phase names. Bound usable pre-expiry time using validated expiries and UTC/monotonic, including retries and scheduler delay. Reject late scheduling or late responses even if a record is still returned. Preserve bounded private timing evidence on failure and original early-absence semantics; accept an early response despite a later slow guard only according to its recorded response time and existing shared-budget checks.
- [x] Update the single current report `tests/27-4-retention-verification-evidence.md` with diagnosis, changed behavior/files, actual commands/results and limits. Run the affected Python modules and `git diff --check`. Attach named fail-closed cases for affected evidence timing/scope and retain Story20.2/24.3 authority boundaries. Stop implementation handoff here; coordinator owns the remaining task.
- [x] Coordinator: independently inspect the diff and execute one ordinary review, resolve findings, then reuse existing helpers to prepare one fresh physical sibling with the corrected selected inputs and unchanged compatible application proofs/images/pins. Produce exact supported command, fresh evidence/state/engine/process identities, bounded plan and cleanup before asking for one new native-launch authorization. Preserve the existing absolute window if still usable; otherwise propose a new explicit window. No run before that approval. After approval execute once, preserve authentic result/TRX and verify owned bounded disposal; keep parent/full/Production/A41 open unless their own obligations actually pass.

**Acceptance criteria:** Given two125-record cohorts and a16-second or near120-second observation, when the selected sequence runs, then both complete pre-expiry observations and physical TTL proof finish before the earliest validated expiry without changing retention or purge bounds. Given late scheduling or a response at/after its validated expiry, when the pre-expiry check executes, then it refuses with bounded timing attribution and grants no passing observations/TRX. Given a genuinely absent response before expiry, when its subsequent guard is slow, then its retained response time still demonstrates early absence and the original failure is preserved. Given successful corrected offline checks, when reporting, then describe only offline correctness; a real retention/disposition pass still requires the separately authorized native invocation.

Current execution outcome: **local functional completion proved**. Run **`0673d50339f4e1058c26e3a9b2d680a2`** completed/Success/0/HXI005, native TRX1/1, actual removed/empty/unverified:false, private disposal verified **07:26:23.784748Z** in **5.366938 s**. Both125-record cohorts, real UTC1800.002 s / monotonic1800.087879501 s spacing,3300/3450 observations before expiry, physical TTL bounds, post-expiry strong A absence,125 due-index removals, reminder0→17 and unchanged canonical B pass. Final pre-expiry responses precede earliest expiry by at least133674 ms. Last SQL still contains125 expired physical tuples: no physical reclamation/full-profile/Production/A41 claim. The native lifecycle-pending observation snapshot and completed/removed native terminal remain authentic separate records. `WINDOW/run-result.json`, actual artifacts and the [current report](../../../evidence/tests/27-4-retention-verification-evidence.md) retain exact commands/timestamps/hashes/limits. All four current-continuation tasks are complete; no finding is deferred. No further launch is authorized. Preserve parent `in-progress`, original baseline and full-campaign obligations.

### Sentry-admission continuation — 2026-10-25 (current scope)

The owner's new **“approve next lunch”** authorizes **one next launch**, interpreted as launch in context, after concrete preparation and one ordinary review. No second confirmation is required; no consumed approval is reused. Preparation baseline `947f2f118d9b0266d4028e455e4d8b05ba2e47c1`; preserve the frontmatter baseline. Private sibling **`/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-sentry-admission-20261025-z0opew38`** is this continuation's sole preparation/evidence directory. Prior `READ=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-read-attribution-20261024-uo6hlya3` remains historical and untouched. Its actual refused Sentry values were not retained, so the reason alone establishes no runtime cause.

#### Tasks & Acceptance — Sentry admission

- [x] Investigate `READ/observe-startup.py::discovery_configuration`, its existing `test_discovery_admission.py` and generated-config producers in `READ/compatible-platform` offline. Given the previous refusal, distinguish demonstrable observer defects from unproved historical causes. In the new sibling only, retain bounded secret-free address classifications and file hashes at refusal; do not retain arbitrary configuration secrets. If a concrete defect is reproduced against actual generation behavior, correct only that demonstrated input with a failing-before/passing-after regression. Given invalid/non-loopback/disagreeing addresses or changed ACL/mTLS/configuration, never admit. Preserve the existing startup bound and all original security/retention assertions. Do not mutate root submodules or prior candidates.
- [x] Reuse `READ/prepare-continuation.py`, `prepare-engine.py`, `prepare-images.py`, `bind-preparation.py`, `readback.py`, `execute-approved.py`, `dispose-owned.py` and their existing helper/proof strategy to prepare this fresh physical sibling candidate and independently isolated empty private engine. Adopt only the demonstrated observer/diagnostic correction; preserve the 330 selected inputs, source/Debug, tool 4.35.2, Platform `7021c41bea55bd6c690ba96082cf3dcfc95c9fca`, Builds `007bb9bc2806a0ead02d4831555bf2134a38d256`, EventStore 3.127.0, Dapr 1.18.1, PostgreSQL 18.6 and seven immutable images. Preserve real 125/125 cohorts, 1800/3600/900 s, strong reads, signed clocks, diagnostic capture and all TTL/due-index/reminder/B-preservation assertions. Rebind only affected path/input proofs, reuse unaffected application evidence; no new environment framework or census.
- [x] Run focused offline observer/security/routing/operator tests appropriate to the correction and preparation. Record commands/counts, changed files, failures/corrections and limits in the single current report. Prepare exact supported command, fresh owner-relative evidence/state, process/engine/image identities and full cleanup. One launch, zero retries/restarts, 14400 s including 600 s startup, separate cumulative 900 s stopping; latest dispatch 2026-10-25T10:27:22Z, execution end 14:27:22Z, outer end 14:42:22Z. Admission requires 8 CPUs, Docker/Linux available memory 16 GiB and both disk floors 20 GiB; retain PostgreSQL 8 CPU/16 GiB limits. Preparation may create the fresh engine; native retention test is unstarted until coordinator review. Given any preparation blocker, preserve evidence and dispose only this continuation's exact owned preparation resources within bounds.
- [x] Coordinator: perform one ordinary review of actual changed behavior and complete plan, bind the owner's scope authorization honestly to final files without claiming owner review of later hashes, check capacity/isolation once at launch, and execute exactly one supported native test with no second permission request. Preserve authentic diagnostics/native TRX/results. Invoke supported exact-run down and verify bounded private-engine disposal; do not rewrite native markers or touch earlier/shared resources. Update the current report and track row with actual outcome/limits; local retention, full qualification, Production and A41 earn only their own actual evidence. Parent story stays in progress.

Implementation handoff covers offline diagnosis/correction and concrete preparation (first three tasks). The coordinator owns the single ordinary review, approval binding, native launch and disposition (fourth task). Follow this current scope; earlier completed or consumed continuation tasks remain history. No Git/sprint/dependency mutation and no new numbered spec.

Coordinator review: one context-free ordinary review found no substantive issue and independently rechecked all 330/36/58/489 hashes, the capture ordering, nonzero source proof and original operational bounds. Current plan and command are bound in `SENTRY/approval.json` to the actual owner statement; administrative review-field corrections change no operational input. The authorized launch and bounded cleanup completed once; see the execution outcome below.

Execution outcome: run **`76c939886c135f6fbfa78e80b98cb7ff`** passed startup and both 125/125 cohorts, then failed `functional-selected-record-missing` in `pre-expiry-3590`. Final A read **01:15:29.003–01:15:45.999Z** took **16.996 s** across expected expiry **01:15:39.002–01:15:39.126Z**. All **45** absent ordinals **81–125** began their requests **788–5125 ms after their own validated expected expiry**. Initial A/B and 3540-second A reads each found all 125. This establishes the test timing defect for this run, not early loss or a retention pass; older unattributed runs remain unchanged. No post-expiry/purge/B-preservation assertions were reached. Native failed/4/HXT006 and TRX 1 executed/1 failed remain authentic. Supported down returned 0/HXI001, then exact private cleanup verified all owned processes/socket/namespace/workspace/state absent at **01:16:13.219361Z**, **26.149464 s** after stopping began. The native retained/unverified:true snapshot is preserved alongside separate actual disposal receipts. Current report and `SENTRY/run-result.json` retain the evidence. **One launch consumed; no further launch authorized; engine stopped.** Changing the prescribed final pre-expiry window is the concrete next issue; no scheduled-read/concurrency/budget assertion was changed during this continuation. Parent Story 27.4 remains in progress and full qualification/Production/A41 remain open.

Named fail-closed evidence for native-host/discovery/source attribution: `SchedulingTests.test_foreign_accounting_is_refused`, `test_foreign_plan_or_native_state_is_refused`; `DiscoveryAdmissionTests.test_foreign_registry_refuses`, `test_acl_or_mtls_change_refuses`, `test_mixed_generation_after_native_host_refuses`; `NativeHostAdmissionTests.test_wrong_pid_refuses`; `AdditionalSources.test_stale_source_or_zero_document_pdb_refuses`. Command, cwd and 54/54 passing receipt are in the [current report](../../../evidence/tests/27-4-retention-verification-evidence.md); exact IDs are in `SENTRY/run-result.json`. They preserve Story 20.2/24.3 boundaries. All four current-continuation tasks are complete as a failed-but-attributed single invocation with verified cleanup; no parent/story/full gate is marked done.

### Missing-record attribution continuation — 2026-10-24 (current scope)

The owner's `$bmad-build 27.4` resumes this existing spec after consumed run `55eb672cd9f30d006caa815eae60a867`. The owner then said **“authorize next lunch”**, understood as authorization for **one next launch** under the unchanged active contract, after the concrete plan and affected diagnostics are prepared and verified. No second confirmation is required. Preparation baseline **`15be1d88b2f7113acea3ad01f092a1e06c0cb7f5`**; preserve the historical frontmatter baseline. Private evidence directory **`/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-read-attribution-20261024-uo6hlya3`**. Preserve prior evidence/candidates, all security, immutable versions, source/Debug, one launch/zero retries, 14400 s including 600 s startup, cumulative 900 s stopping, latest start 2026-10-25T10:27:22Z, execution/outer ends 14:27:22Z/14:42:22Z. No Git/sprint/dependency mutation, no new numbered spec.

#### Code Map and diagnosis

`tools/access_telemetry_functional_retention.py`: `_PlatformRetentionConsumer.execute` invokes initial A/B reads, A at 3540/3590 seconds and B preservation after A expiry. `states` reads 125 fixed keys in batches of 16 under one 120 s budget. `cohort` throws `selected-record-missing` for any non-object without retaining which phase or when the read happened. The last A check begins only ten seconds before expiry, so a boundary crossing is possible; the retained live result does not establish that cause. Reuse `test_selected_active_sequence.py` controlled clocks/HTTP/SQL, existing custody and transport diagnostics; don't retime or relax acceptance based on a hypothesis. Active spec overrides the baseline suggestion to boot Aspire for this offline-only diagnostic change.

#### Tasks & Acceptance — missing-record attribution

- [x] Add bounded secret-free phase/segment/read timing diagnostics to the existing selected consumer, retained before missing-record validation can throw. Given initial A/B, both A pre-expiry phases, post-expiry A/bucket checks and B preservation, diagnostic phase/segment identifies the observation. Retain actual aggregate and per-key ordinal UTC/monotonic timings, missing/non-object counts and fixed status vocabulary; no record values/keys, credentials, URLs, exception text or raw responses. Keep evidence paths fixed, private, exclusive and bounded. Known expected expiry may be recorded from validated source/record times; do not infer a live cause automatically.
- [x] Reproduce a late pre-expiry read crossing expiry with controlled offline time and retain its phase, missing ordinal/count and timing. Also cover truly early A absence and B loss so they remain distinguishable. Given all of these failures, the original missing-record error still fails and no passing observations exist. Cover ordinary success, secret exclusion and exclusive artifact refusal. Do not change 125/125 accounting, 1800/3600/900 s, scheduled reads, strong consistency, retries/concurrency, TTL/due-index/reminder/preservation or signed-clock assertions.
- [x] Run meaningful pre-change red then focused and affected Python tests; record exact commands, counts, changed files, failures/corrections and honest limits in the single current report. No application or infrastructure launch during offline implementation. Leave current live-result history intact.
- [x] Coordinator: review changed behavior and concrete preparation once, preserve unaffected source/output proof and adopt only changed test inputs into a fresh physical sibling candidate and empty isolated engine using existing supported scripts. Record exact command, identities, window, resources, capacity/isolation admission and outcome-aware disposal before launch. The owner has authorized this next launch; execute once without another permission request, or record a concrete admission blocker. Do not reuse an earlier consumed approval.
- [x] Coordinator: preserve authentic results, invoke supported exact-run down and verify bounded private-engine cleanup. Update the current report and track row with actual outcome and limits. Passing local retention earns no full qualification, Production or A41 credit; keep the parent story in progress.

Implementation handoff covers the first three offline tasks only. Coordinator owns concrete preparation/execution/reporting. One ordinary review of changed behavior and plan is sufficient under the approved simplification; do not recreate the historical three-layer chain.

Execution completed once as `2807e9becd49e1353453bfd7b21c24f2`; startup admission refused `retention-discovery-sentry-mismatch`, native withdrawal/130/HXC130, zero cohorts/test execution. Supported down returned 0 and exact private cleanup verified removal in 15.808138 s. Actual refused addresses were not retained, so the cause remains unproved; no admission/security behavior was changed. The current report records complete evidence and limits. Approval consumed, private engine stopped, no further launch authorized. Parent status remains in-progress; no functional/full/Production/A41 pass is claimed. The current continuation changed exactly five tracked paths: this spec, the single current report, the consumer, and the two named Python test modules. No Git/sprint/dependency mutation occurred.

### Capability-refusal diagnosis continuation — 2026-10-24 (active preparation scope)

The owner's `$bmad-build 27.4` resumes the existing implementation contract after consumed `BOOTSTRAP` run `1441c0dbdd973a0f9c0cbf6a8c8eb817`. Preparation baseline is **`c7957a641067be2d28c8697caa2a90c671685f22`**; retain the historical frontmatter baseline and in-progress story/sprint state. Implement the narrow offline diagnostic below, review it once, then prepare the affected inputs for one concrete operational plan. The existing simplification authorizes implementation/preparation; no additional spec approval is needed. **No topology or retention launch is authorized.** Preserve all earlier evidence, candidates, consumed approvals, unrelated changes, dependencies and security; no staging, commits, pushes or branches.

#### Diagnosis and Code Map

- `src/Hexalith.Memories.AccessTelemetry/Capability/AccessTelemetryCapabilityProbeRunner.cs`: local preflight can return `CapabilityUnproven` before starting any probes (profile/run/source identity, expiry, mode or changed immutable context). It also collapses required-probe failure, malformed results, timeout and exceptions into that reason. Keep its six required local capabilities, ten unique result names, 30-second budget and once-per-process decision.
- `AccessTelemetryCapabilityProbeHostedService.cs`: binds Development, deployment/run and source mapping. `/validate` in `src/Hexalith.Memories.AccessTelemetry/Program.cs` establishes only options readiness and request epoch/profile equality, not the complete hosted binding. The last run proves persistent refusal, not which internal branch ran. The retained plan deadline is later than failure; process-local binding and probe outcomes were not captured. No evidence supports changing retries, emission order or SQLite discovery.
- `DaprAccessTelemetryCapabilityProbe.cs` currently returns only capability/pass; an exception is collapsed to false. Reuse its exact calls and preserve cancellation/cleanup behavior. New diagnostics must distinguish returned-false, exception and cancellation using bounded categories, excluding exception objects, messages, keys, values, paths, endpoints and identity material.
- `src/Hexalith.Memories.AccessTelemetry.Contracts/AccessTelemetryRuntimeValidationResponse.cs` is the existing authenticated response. Add optional diagnostic data compatibly; do not add an endpoint. Propagate it through Server `AccessTelemetryLifecycleBootstrapService`, `AccessTelemetryLifecycleBootstrapProgress`/`Snapshot` and the existing qualification response. `tools/access_telemetry_functional_retention.py` already retains bounded cohort accounting before its unchanged loss check.
- Reuse `tests/Hexalith.Memories.AccessTelemetry.Tests/Capability/CapabilityAndObservabilityCheckpointTests.cs`, the Server bootstrap/qualification tests and Python `test_functional_retention.py`/`test_selected_active_sequence.py`. Ownership is Memories. Read repository guidance/configuration first; no skill beneath `references/`. The fresh private evidence directory must be a sibling of `BOOTSTRAP` (path in the current report), not a modification of it.

#### Tasks & Acceptance — capability-refusal diagnosis

- [x] Add an immutable process-local capability diagnostic snapshot: a fixed runner disposition distinguishing not-started, preflight refusal, running, passed, failed, timeout and cancellation; a bounded preflight reason; and fixed-name per-capability outcomes distinguishing not-started/running/passed/returned-false/exception/canceled, with a fixed secret-free failure category where useful. Each C# type gets its own named file. Given local preflight refusal, no probe is called and the snapshot names that branch. Given probe failure or timeout, completed outcomes and pending/canceled states remain observable without claiming a false return. Late asynchronous completion cannot overwrite terminal evidence or the retained decision. Unknown/malformed capability names never enter the snapshot; preserve malformed-result fail-closed checks.
- [x] Carry the optional snapshot through the existing exact-profile validation response, Server bootstrap and qualification accounting. Given an inexact epoch/profile request, no snapshot is disclosed. Given an older response without diagnostics, existing admission/JSON contracts continue to work. Diagnostics never affect AllowsWrites, health/readiness, retention assertions, retry policy or the gate. Snapshots and dictionary collections own immutable copies, including across serialization and with-expressions.
- [x] Extend Python's bounded accounting projection and diagnostic-completeness indicator for the optional snapshot. Given unknown keys/enums, oversized/duplicate/missing capabilities or arbitrary secret text, nothing untrusted is persisted; invalid diagnostics are disclosed incomplete rather than granting admission. Given 125 rejections, accounting still fails. Preserve backward compatibility for responses without the optional diagnostic, all real 1800/3600/900-second timing, 125/125, TTL/due-index/reminder/newer-record/signed-time/strong-read assertions and current authorization.
- [x] Build/run focused owning Debug tests, including named negative evidence for foreign epoch/profile disclosure, incorrect local binding, secret exclusion, timeout/late completion and old response compatibility. Establish meaningful failing-before/passing-after evidence for missing diagnostics; distinguish compile failures from executed red tests. Run affected existing lanes once; record exact commands, test-count deltas, results and limitations in the single current report. Do not launch Aspire/Dapr/PostgreSQL; controlled doubles are sufficient for this diagnostic change. Preserve broad-build blockers separately if encountered.
- [x] Update the current report's interpretation: prior capability refusal excludes sanitation/configuration/secret failure in the writer bootstrap, but does not establish that any lifecycle probe ran. Keep this distinction beside the historical result without rewriting its actual evidence. Record changed paths, tests and one ordinary review. Do not recreate numbered specs or a repeated review chain.

After these offline tasks, the coordinator prepares/reviews the concrete next plan using only affected source/output rebinding and existing supported preparation. A fresh private empty engine, exact command/context, source/Debug tool **4.35.2**, Platform **`7021c41bea55bd6c690ba96082cf3dcfc95c9fca`**, Builds **`007bb9bc2806a0ead02d4831555bf2134a38d256`**, EventStore **3.127.0**, Dapr **1.18.1**, PostgreSQL **18.6**, existing isolation/resource caps, one launch/zero retries, **14400 s / 600 s included startup / separate cumulative 900 s stopping**, latest start **2026-10-25T10:27:22Z** and outer end **14:42:22Z** remain required. Check actual UTC; never extend an expired window. Prepare all authorized work before asking for the single launch decision. Retention, Story 27.4, full qualification, Production and A41 remain open.


### Bootstrap-stage execution — 2026-10-24; lifecycle capability refusal, disposal verified

The owner's **“approve”** authorized the reviewed `BOOTSTRAP` plan once. `BOOTSTRAP/approval.json` binds the reply at **19:57:35.569071Z** to plan `100bb6613d88bfe14564bca273a5ddd41fe42cb0cf6a50a83b5e302151b9cb3b` and command `2d35f059…`. Once-before-launch admission passed at **19:57:44.543784Z**: **319/36/39/489** inputs, seven images, the reused engine `6dd698f6…` empty, owned process identities, and capacity of 14 CPU / 91,336,089,600 available bytes. The single native invocation started at **19:57:44.677179Z**, run **`1441c0dbdd973a0f9c0cbf6a8c8eb817`**. Startup admission persisted at **19:59:14.424736Z** and preceded cohort A.

**Result: failed, 4 / HXT006.** The native test completed at **19:59:16.038388Z**. The TRX shows **1 executed, 0 passed, 1 failed**, reason `functional-accounting-loss`; wrapper counts were not reported. Cohort A had **125 attempted / 125 rejected / zero enqueued**. The new retained breakdown was complete:

- **Sanitizer never published:** `sanitizerUnavailable` was **125**, with `sanitationFailed` **0**, and `firstPublishedUtcMs` was null.
- **Bootstrap:** **3 completed attempts**, each failing at stage `RemoteValidation` with kind `RemoteDenied`; all 125 rejections were counted at stage `RemoteValidation`.
- **Lifecycle:** Degraded / **`CapabilityUnproven`**.

No cohort B, retention wait or passing observations exist.

**What this establishes (interpretation corrected during the capability-diagnostic continuation).** The writer bootstrap reached the lifecycle validation endpoint and received repeated fail-closed `CapabilityUnproven` responses with matching epoch/profile. Sanitation and writer configuration/secret failures do not explain those rejections. This does not establish that lifecycle probes ran: hosted run/source/environment binding, local preflight refusal, an unfinished initial attempt, and actual probe failure/timeout remain distinguishable possibilities. Emission before publication is observed, but its causal significance is unresolved; no emission-ordering change is justified.

In the local functional profile, `AccessTelemetryCapabilityProbeRunner` runs its capability probes **once per process**, with a 30 s budget. A failed, timed-out or refused attempt is kept for the life of the process, which matches the three identical refusals.

**Hypothesis, not proven:** the lifecycle app's local capability attempt failed or ran past its budget; preflight refusal or incomplete initial work can produce the same endpoint reason. The same refusal shape follows every run on the `RESOLVER`-derived candidate (`MAPPING` and this run), while `GUARD` accepted 125/125. The scoped SQLite discovery `cleanupInterval: "0s"` edit is the only known structural difference.

**Limits:** the lifecycle app's own console, its per-capability probe results and its runtime-gate metrics were not captured; only its sidecar console was. The owned-graph-loss receipt at **19:59:17.888Z** follows the native terminal and records teardown, not an initiating loss.

**Verified disposition.** Supported same-prefix `down --run-id 1441c0dbdd973a0f9c0cbf6a8c8eb817` started **19:59:16.998261Z** and returned **0 / HXI001** at **19:59:19.969503Z**. `dispose-owned.py` was copied from `MAPPING`, with guards added only for a missing run ID or missing receipts. It confirmed the engine empty, stopped captures, observer and the exact owned daemon/keeper/slirp identities, and verified their absence at **19:59:31.791139Z**, **14.794657 s** after the native terminal and within the **900 s** budget. No owned processes or namespace members remain, and the socket, workspace and run state are absent. `BOOTSTRAP/run-result.json`, `private-engine-disposition.json`, `before-disposal/` (including `native-tests/cohort-a-accounting.json`), the native/down receipts and the TRX retain the evidence.

**One launch, zero retries; this approval is consumed and the private engine is stopped. No further launch is authorized or prepared.** Next owner: Memories, to diagnose offline why the lifecycle app's one-shot local capability probe does not pass on this candidate. That needs per-capability probe evidence from the lifecycle app before any fix. Story 27.4, local retention, full qualification, Production and A41 remain open.

### Pre-enqueue rejection continuation — 2026-10-24 (current preparation scope)

The owner's `/bmad-build 27.4` resumes this spec after consumed run `dd8512086bb377547e89eda7d028b986` (cohort A **125 attempted / 125 rejected / zero enqueued**). Under the approved contract, keep that failed result and fix its concrete failing input. Preparation baseline **`014a4ad365f6d4d6e47c806aba1621c85da2757d`**; preserve the frontmatter baseline. **No launch, topology, Production test, other-session interruption, dependency change, staging, commit or push.** Prior approvals are consumed. Read owning guidance before changes, never load skills under `references/`, and write new private receipts into a fresh sibling directory. Earlier evidence/candidates stay unchanged.

Code map (investigation starting points, not conclusions):

- `src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/AccessTelemetryLifecycleLogger.cs` `Log`: rejects when `_sanitizerAccessor.Current` is null (metric reason `RemoteValidationPending`) or `TrySanitize` fails (`SchemaMismatch`). `_qualificationAccounting.RecordRejected` keeps no reason, so the retained counters cannot tell these apart.
- `AccessTelemetryLifecycleBootstrapService.cs`: publishes the sanitizer only after Dapr configuration `retentionSeconds`, Dapr secret `MarkerKeyReference` and remote `InvokeMethodAsync(LifecycleAppId, "v1/access-telemetry/validate")` all succeed. On failure it retries after 5–10 s, while business startup and health continue.
- `AccessTelemetryQualificationWorkloadRunner.cs` and `tools/verify-access-telemetry-lifecycle.py`: cohort A was accounted **1.6 s** after startup admission. Business readiness and the qualification gate do not establish that the sanitizer is ready.
- Comparison: consumed run `b5f8ad4f27345347ca7e857e8b2bfa2f` (`GUARD`) accepted A/B **125/125** on the candidate before the two SQLite discovery `cleanupInterval: "0s"` edits. `MAPPING` (path in the report) retains four sidecar consoles, container logs, `functional-final.json`, TRX, generated runtime inputs (including `accesscontrol.memories-access-telemetry.yaml`) and the captured sidecar subscription-endpoint 401.

#### Tasks & Acceptance — pre-enqueue rejection

- [x] Diagnose from retained `MAPPING` and `GUARD` evidence, matched sources and controlled offline reproductions only. Given the 125/125 rejection, establish which rejection branch ran: no sanitizer published (configuration, secret, remote validation, service-invocation resolution/ACL/app-token, or emission before publication), or sanitation failure (record schema, key or clock). Also determine whether the 401 or the discovery edits contributed. Record facts, hypotheses and limits separately. Never attribute a cause from timing alone. *(Complete in loop 1; `DIAG` evidence stays valid, so do not repeat it.)*
- [x] Fix the demonstrated cause in its owning repository (Memories, or Platform/Builds for generated configuration), with a failing-before/passing-after focused regression. If retained evidence cannot uniquely establish the cause, add a bounded, secret-free per-reason rejection breakdown to the existing qualification accounting/response: sanitizer-unavailable versus sanitation-failed. Change emission ordering only if the diagnosis demonstrates emission before publication, and then make the existing selected path wait, bounded inside the 600 s startup, for the existing lifecycle readiness before cohort A. Given either fix, any rejection still fails the run: keep 125/125 acceptance, real 1800/3600/900 s timing, strong reads, TTL/due-index/reminder/newer-record/signed-time assertions, security, ACL/mTLS and resources unchanged. No fake time, injected results or direct backend writes.
  - **Bootstrap-stage evidence (loop-1 amendment).** The lifecycle status reason alone cannot separate "emission before the sanitizer was published" from "a Dapr call kept failing": both read `RemoteValidationPending`. So the breakdown must also carry bounded bootstrap progress.
    - Add one new process-local singleton type in its own file. `AccessTelemetryLifecycleBootstrapService` updates it, and the runner reads it. Do not add fields to `AccessTelemetryLifecycleStatusSnapshot`, and change no health, metric or status semantics.
    - It records:
      - the completed bootstrap attempt count;
      - the in-flight or last stage, from the fixed names `NotStarted`, `Configuration`, `Secret`, `RemoteValidation`, `Published`;
      - the last failure stage, plus a failure kind mapped from a fixed allow-list: `ConfigurationInvalid`, `SecretMissing`, `RemoteDenied`, `Timeout`, `Canceled`, `Transport`, `DaprApi`, `Format`, `Other`. Never exception text, messages, URLs, keys or values;
      - the UTC milliseconds when the sanitizer was first published (`null` until then).
    - Count sanitizer-unavailable rejections both by lifecycle reason and by the bootstrap stage observed at rejection.
    - Return a `bootstrap` snapshot inside `rejectionBreakdown` when the response is built.
    - The Python verifier allow-lists, bounds and retains these fields in `cohort-*-accounting.json`, and validates their shape on a passing segment. Bootstrap fields must never turn a correct 125/125 segment into a failure, beyond shape and allow-list validity.
  - **Carried review items:**
    - In `AccessTelemetryLifecycleLogger.Log`, read the lifecycle status before the sanitizer.
    - Expose every breakdown dictionary read-only, with no shared mutable instance.
    - Add a runner test with a non-empty earlier baseline for the same correlation. It must show `rejected: 0` and an empty breakdown after publication.
    - Add a test resolving the runner from the real `AddAccessTelemetryLifecycle` composition. It must show status-aware construction, not `Unobserved`.
    - Add Python variants for a consistent non-zero breakdown (`rejectionBreakdownComplete: true`) and a reason-sum mismatch (`false`).
    - Add Python negatives for a non-dict breakdown, a single missing field and out-of-range counts.
    - The parity test reads the C# `Unobserved` constant instead of hard-coding it.
- [x] Run the focused Debug regressions in the owning repository: build the test project, then run the built xUnit v3 assembly with `-class`/`-method` filters. Record exact commands/results, and record any broad-lane blocker separately from the focused fallback. Adopt only the affected inputs into a fresh physical sibling of `RESOLVER/compatible-platform`, keeping genuine Platform **`7021c41bea55bd6c690ba96082cf3dcfc95c9fca`** / Builds **`007bb9bc2806a0ead02d4831555bf2134a38d256`**, EventStore **3.127.0**, tool **4.35.2**, Dapr **1.18.1**, PostgreSQL **18.6** and source/Debug. Re-run the supported selected-manifest mapping and native offline model/DLL/PDB binding for the affected sources, and reuse unaffected proof (observer, guard, graph, prerequisite).
  - **Report precision (loop-1 amendment).** Each recorded command must be reproducible verbatim: full assembly path, fully qualified class or method names, named Python tests and any repeat loop. Disclose which new tests never had a red run. Back the .NET broad-lane `kubectl` blocker with its exact error text or a baseline run. Explain any change in selected or operational input counts. Add a short outcome-interpretation table saying how each likely breakdown result (all pending with no publication, published during the burst, persistent stage failure, sanitation failed) would be read and what the next step would be.
- [x] Prepare one concrete fresh plan in this spec and the current report. It needs a fresh independently isolated empty private engine (zero containers), routing/context checks, the exact supported command, fresh state and owner-relative evidence, and observer configuration updated only for changed identities. Keep **one launch / zero retries**, **14400 s including 600 s startup / separate cumulative 900 s stopping**, latest start **2026-10-25T10:27:22Z** and outer end **14:42:22Z** (check actual UTC; never extend an expired window), plus supported exact-run `down` and private-engine disposal. Root completes **one ordinary review** of changed behavior and the plan, then presents it for **one launch authorization**. No launch is authorized. Story 27.4, retention, full qualification, Production and A41 remain open.

#### Bootstrap-stage rejection breakdown — loop 2; reviewed preparation awaiting one authorization

**Fix.** No cause is attributed and emission ordering is unchanged. The loop-1 patch was re-applied to `014a4ad3` without its report hunk, keeping its shape, then extended:

- A new process-local singleton, `AccessTelemetryLifecycleBootstrapProgress`, lives in its own file, with snapshot, stage and failure-kind types. It is registered unconditionally and updated by the bootstrap service. It records completed attempts, the in-flight/last stage, the last failure stage and allow-listed kind, and the first publication UTC milliseconds.
- The logger reads the status and the bootstrap stage before the sanitizer. Each sanitizer-unavailable rejection is counted by lifecycle reason and by bootstrap stage.
- `rejectionBreakdown` adds `sanitizerUnavailableBootstrapStages` and a response-time `bootstrap` snapshot, built from owned immutable dictionaries.
- DI selects the status-and-bootstrap-aware runner, and the logger provider receives the progress.
- The selected verifier allow-lists, bounds and retains the new fields, shape-checks them on a passing segment, and still fails any rejection as `functional-accounting-loss`.
- Health, status, metric and retry semantics are unchanged.

All carried review items are implemented:

- status read before the sanitizer;
- read-only dictionaries;
- a runner test with a non-empty earlier baseline (`rejected: 0`, empty breakdown);
- a real-composition runner test, which also checks the composed HTTP JSON options;
- Python consistent non-zero, reason-sum and stage-sum mismatch variants;
- negatives for a non-dict value, each single missing field and out-of-range counts;
- the parity test reads the C# `Unobserved` constant and the new Server enums.

**Focused proof.**

- Test-project build: 0 warnings/errors.
- Focused classes **90/90**; `Telemetry` namespaces **295/295**; **20/20** repeat runs. After the coordinator review, only the covering tests were rerun: C# **11/11** and Python **11/11** (owning and candidate).
- Python named **9/9**. The tooling directory ran 129 tests, all `ok`, but exits `FAILED (errors=1)` from the `RenderTests.setUpClass` `kubectl` blocker.
- **15/15** in-place mutants red, with restoration hash-verified.
- Never-red tests and the read-order race are disclosed in the report.
- Broad-lane blockers are recorded separately with exact text: 8 `kubectl`-absent `ProductionDeploymentArtifactsTests` failures out of 3053, and Python `RenderTests` `offline-render-requires-kubectl`, reproduced on a pristine `014a4ad3` export.

**Adoption and preparation.** **`BOOTSTRAP=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-bootstrap-stage-20261024-nj4ub5_x`** is a fresh physical sibling of `RESOLVER/compatible-platform`:

- **Adoption.** 20 affected files: 18 whole (10 existing RESOLVER copies equal to `014a4ad3` apart from line endings, plus 8 new files), plus the owning hunk only for two older-snapshot candidate files. After the coordinator review, only the 7 changed files were re-adopted.
- **Selected inputs.** **306/308** unchanged, 2 changed, 11 newly selected (**319**). Operational inputs stay **39**.
- **Mapping.** **`79e432172896c1104e9609c360ca84d72dfe1f88022d54d8fcf97592a01fdb86`** (17 entries, no findings), equal to the withdrawn/consumed mappings after root rebasing apart from the hash.
- **Model.** 36 outputs, 20 byte-identical; 16 path-dependent outputs bind identical root-relative sources (1089/1089).
- **Server.** After the coordinator-review rebuild: 445/445 PDB documents (441 in the loop-1 `BREAKDOWN` proof) and 14/14 inspector sources; the old DLL is refused.
- **Engine.** The withdrawn preparation's empty engine **`6dd698f6-b6a6-4c9e-9729-4f2e744c3b3d`** (keeper 63126, daemon 63148) is reused only after its exact identity/emptiness recheck passed: zero containers, seven images, seven owned identities.
- **Context checks.** Routing **16/16**, installed prerequisite in the exact new context (Aspire 13.6.1), context/plan **16/16**.
- **Review.** Root's single ordinary review found no High/Medium issue. All Low findings and nits, and then the coordinator review findings, were resolved and re-verified (triage logs above). The reused-engine recheck and readback at **2026-10-24T19:45:20Z** passed.

`BOOTSTRAP/run-plan.json` (SHA-256 **`100bb6613d88bfe14564bca273a5ddd41fe42cb0cf6a50a83b5e302151b9cb3b`**) and `launch-command.txt` (SHA-256 `2d35f059…`, unchanged) keep:

- **one launch / zero retries**;
- **14400 s including 600 s startup / separate 900 s stopping**;
- latest start **2026-10-25T10:27:22Z** and outer end **14:42:22Z**;
- supported exact-run `down` plus PID/start-checked private-engine disposal.

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#bootstrap-stage-rejection-breakdown--2026-10-24-reviewed-preparation-awaiting-one-authorization) retains commands, the outcome-interpretation table and limits. **No launch is authorized; one operational authorization remains.** Story 27.4, retention, full qualification, Production and A41 remain open.

#### Pre-enqueue rejection breakdown — loop 1; reverted for re-derivation

**Superseded by the loop-1 change-log entry below.** The Diagnosis paragraph remains valid evidence. The loop-1 code, report section, `BREAKDOWN` candidate and plan (`ef9bcdcb…`, never authorized) are withdrawn. The exact reverted implementation is preserved as `DIAG/loop1-reverted-implementation.patch`, SHA-256 `561f37ccb56339e1c47d456c76e4996b86c7c29ec90a275e217f90be80214470`; it applies cleanly to `014a4ad3`. The fresh empty private engine `6dd698f6-b6a6-4c9e-9729-4f2e744c3b3d` (keeper 63126, daemon 63148) is still running with zero containers. The re-derivation may reuse it only if its exact identity and emptiness checks pass again; otherwise it must be disposed with verified absence. Disposal follows `BREAKDOWN/run-plan.json`: run `cleanup.privateEmptyCheck`, then the `cleanup.privateEngineStopping` procedure against `preparation-owned-processes.json`, with PID and start time checked at each step.

**Diagnosis.** Private **`DIAG=/home/administrator/.local/state/hexalith/memories/access-telemetry/diagnose-spec14-pre-enqueue-rejection-20261024-FNmayDll`** (`diagnosis.json`, secret-free `evidence-comparison.json`) separates facts, hypotheses and limits. The matched logger can reject before enqueue only when no sanitizer is published or when the published sanitizer refuses the record. Offline replay of the exact retained identity through the production-rate runner (from DI) gives three results. An unpublished sanitizer reproduces 125 attempted / 125 rejected / zeros exactly. A published sanitizer (retained `development-key-1`, 3600 s) accepts all 125. A controlled refusal yields the same counters as the unpublished case. The **401 also occurs in `GUARD`** (accepted 125/125), so it does not distinguish the runs. The only structural configuration difference from `GUARD` is the scoped discovery `cleanupInterval: 0s`, which is neither demonstrated nor excluded as a contributor. No Server or lifecycle status was retained. Emission before publication is the most consistent hypothesis, but only timing supports it, so **no cause is attributed and emission ordering is unchanged**.

**Fix and focused proof.** Memories now returns a bounded, secret-free `rejectionBreakdown`: sanitizer-unavailable counted by the current lifecycle status reason, sanitation-failed, and lifecycle health/reason. The selected verifier retains an allow-listed copy in `cohort-*-accounting.json` before validation. Any rejection still fails `functional-accounting-loss`, and a passing segment must report an empty breakdown. A diagnostic-only `rejectionBreakdownComplete` flag discloses dropped or inconsistent fields, and the reasonless pre-queue `RecordRejected(string?)` is removed. Red: the three JSON-level regressions fail only at the missing breakdown on pre-fix source; Python red has 4 failures plus 1 schema error. Green after review: test-project build **0 warnings/errors**; focused classes **80/80**; `Telemetry` and `Telemetry.AccessTelemetryLifecycle` namespaces **285/285**; Python focused **7/7**, including the Server-enum parity test; tooling directory **126/126 executed**. Broad-lane blockers are recorded separately and are all `kubectl` absence: the whole Server assembly is 3043 cases (3034 pass, 1 skip) with 8 deployment-render failures, and Python `RenderTests` stops in `setUpClass`, which the unchanged pre-fix copy reproduces.

**Adoption and preparation.** **`BREAKDOWN=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-rejection-breakdown-20261024-sv84pzjt`** is a fresh physical sibling of `RESOLVER/compatible-platform` with only the adopted files. Selected inputs are **306/308 unchanged**, with 2 changed and 4 newly selected. Genuine Platform `7021c41…` / Builds `007bb9b…`, EventStore 3.127.0, tool 4.35.2, Dapr 1.18.1, PostgreSQL 18.6 and source/Debug are unchanged. The supported selected-manifest mapping is **`ed7f9161904b4a42f6d0741712dc435074f9cae7b59defb4b1bb24b0518983b4`** (17 entries, no findings), equal to the consumed mapping after root rebasing apart from the derived hash. The native offline model passes, and its 16 rebuilt path-dependent outputs bind identical root-relative sources. The Server DLL/PDB binds 441/441 documents; an extended copy of the existing read-only inspector checks 7/7 affected sources and refuses the old binary. Observer, MON graph, guard parser and prerequisite proof are reused. The fresh engine is **`6dd698f6-b6a6-4c9e-9729-4f2e744c3b3d`** on `unix:///run/hx-retention-sv84pzjt/docker.sock` (keeper 63126, daemon 63148) with seven images and **zero containers**. Routing passes **16/16** and context/plan **14/14**; the genuine Aspire 13.6.1 checker passes in the exact context. Root's single ordinary review found no High/Medium issues; every Low finding and nit was fixed and re-verified, two existing accuracy limits are recorded, and none is deferred (`root-review.json`). The readback at 2026-10-24T17:51:14Z passed: correct empty engine, seven images, seven owned identities, 312/36/39/489 hashes and absent fresh state. Reviewed plan SHA-256: `ef9bcdcb…`. `BREAKDOWN/run-plan.json` / `launch-command.txt` keep **one launch / zero retries**, **14400 s including 600 s startup / separate 900 s stopping**, latest start **2026-10-25T10:27:22Z** and outer end **14:42:22Z**, with supported exact-run `down` plus private-engine disposal. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#pre-enqueue-rejection-breakdown--2026-10-24-reviewed-preparation-awaiting-one-authorization) retains commands and limits. **No launch is authorized**. Story 27.4, retention, full qualification, Production and A41 remain open.

### Corrected-mapping execution — 2026-10-24; cohort A rejected, disposal verified

The owner's **“approve”** authorized the reviewed `MAPPING` plan once at **16:26:12.182975Z**. Native run **`dd8512086bb377547e89eda7d028b986`** launched **16:26:14.064099Z**. Once-before-launch admission passed; all **15 resources** became healthy. The actual selected mapping, model/loaded Server, all four effective SQLite discovery configurations and sidecar consoles, native host and complete owned graph passed startup admission at **16:27:52.007551Z**, with ordering confirmed before cohort A's returned accounting. The previous mapping refusal and HXP020 did not recur; the historical HXP020 cause remains unresolved.

Cohort A returned **125 attempted / 125 rejected / zero enqueued, acknowledged, persisted, transaction acknowledgements, dropped or conflicted** at **16:27:53.609Z**. The native test failed **`functional-accounting-loss`**, terminal **failed / 4 / HXT006** at **16:27:53.6427089Z**. Native TRX contains **one failed test, zero passed**; wrapper counts remain unreported. No cohort B or passing observations exist. The rejection occurred before enqueue; retained counters do not distinguish unavailable sanitizer/bootstrap from sanitizer validation failure. No causal fix is asserted. Retention, expiry/purge, unchanged B and long-duration discovery behavior remain unproved.

Supported exact-run `down` returned **0/HXI001** at **16:27:56.756168Z**. The authoritative native record reports **removed / empty / unverified:false**; original `functional.json` retains its earlier retained/unverified snapshot. Private engine disposal was verified **16:31:18.115893Z**. Final verification at **16:32:01.432644Z** confirms all **29** bound native graph process identities and the recorded operator/preparation identities absent, with empty engine before stopping, no private namespace members, socket, native workspace or state. Conservatively charge **247.823644s** from the failed accounting observation, within **900s**. `MAPPING/run-result.json` and the [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-mapping-execution--2026-10-24-cohort-a-rejected-disposal-verified) retain evidence and limits. **One launch, zero retries; authorization consumed and engine stopped.** No further launch is authorized or prepared. Story 27.4, local retention, full qualification, Production and A41 remain open.

### SQLite-workaround execution — 2026-10-24; startup refusal, disposal verified

The owner's **“approe”** approved the reviewed `RESOLVER` plan once. Invocation **15:53:34.306040Z**, native run **`011cf1200ded0150b2d21d06d4d086a8`**, passed initial admission but the observer refused **`native-catalog-or-source-mismatch`** at **15:53:48.159316Z**. Prepared hash **`114b131d59b9648f56603cbe797c77d90447a713daa153271e7921f49df2db7f`** differs from actual **`bc9396119bf71dbbdb2e8abfa4501468decedd878e295c2a6d6bb17bbc867502`**. Supported stopping began before native **failed / 3 / HXP020** at **15:53:48.6318229Z**. The offline diagnosis below establishes the wrong preparation manifest as the mismatch cause. HXP020/teardown causation remains unresolved; no startup/cohort/TRX/passing-retention proof exists.

Supported exact-run `down` returned **0/HXI001**. Final independent disposal at **15:58:09.225265Z** verifies all **18** recorded owned process identities, private namespace/socket, native workspace/state and capture children absent, with empty engine verified before stopping: **261.074841s** cumulative, within **900s**. Preserve the authentic native **retained / empty sets / unverified:true** marker alongside independent verified disposal. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#sqlite-workaround-invocation--2026-10-24-startup-refusal-disposal-verified) retains commands, hashes, timing and limits. **Approval consumed; daemon stopped; no retry or further launch authorized.** Keep the failed result and diagnose/fix only the demonstrated input offline. Story 27.4, retention, full qualification, Production and A41 remain open.

### Selected-manifest mapping correction — 2026-10-24; historical reviewed preparation

**Historical reviewed preparation; the approved execution above consumed this plan and its one launch. The preparation engine is now stopped.**

The actual installed **4.35.2** resolver reproduces both mappings on the unchanged candidate: preparation passed `hexalith-platform.json`, yielding active module **`compatible-platform`**, **18 entries** and **`114b131d…`**; the supported command selects the Memories manifest, yielding **`Hexalith.Memories`**, **17 entries** and exact actual hash **`bc9396119bf71dbbdb2e8abfa4501468decedd878e295c2a6d6bb17bbc867502`**. Apart from the derived hash, only active module and the extra Platform-root entry differ. The new observer expectation uses the selected-manifest result; equality, catalog/Platform identity and every later admission check remain unchanged. Six offline discovery regressions pass. All **36** actual failed-run model files equal the prepared model; the loader-only check against installed host/type/method identities passes without invoking composition or startup. HXP020 remains unresolved: supported down can kill the tagged preflight child and produce blank nonzero exit, but timing/source establish compatibility, not actual attribution.

Fresh **`MAPPING=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-selected-mapping-20261024-0bzfsk_f`** reuses the exact **`RESOLVER/compatible-platform`** candidate and existing **308 selected / 36 model / 489 runtime** proof in place. No source copy/rebuild, version, product, assertion, security, resource or timing change. The prior scoped SQLite discovery workaround remains explicit in the plan; its code and observer/guard/graph tests are reused. The original approved plan, observer, candidate, actual failed result and authentic retained/unverified marker remain preserved.

Fresh independent Docker **29.8.2**, engine **`a745268a-dcce-4242-96a7-c056868a39e0`**, socket **`unix:///run/hx-retention-0bzfsk_f/docker.sock`**, keeper **76930**, daemon **76955**, has seven exact owned preparation process identities, seven matching immutable images and **zero containers/native launches**. New routes derive from one full user/namespace prefix; routing **16/16**, context/plan **13/13**, the actual installed prerequisite checker and selected-manifest resolver in that context pass. Fresh state/evidence are absent. No native preflight, handoff, topology or source build was run.

`MAPPING/run-plan.json` and `launch-command.txt` contain the replacement command, exact context, ownership/disposal and evidence paths: earliest **2026-10-24T16:19:26.377530Z**, latest **2026-10-25T10:27:22Z**, outer end **14:42:22Z**, **one launch / zero retries**, **14400s including 600s startup / separate cumulative 900s stopping**. All real retention assertions and resource limits remain. **Root's single ordinary review and 16:23:51Z readback are complete; `readyForOperationalApproval:true`, with no unresolved or deferred findings. One fresh operational authorization remains; no launch is authorized.** The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#selected-manifest-mapping-correction--2026-10-24-reviewed-and-awaiting-authorization) retains commands and proof. Story 27.4, retention, full qualification, Production and A41 remain open.

### Selected SQLite discovery workaround — 2026-10-24; historical reviewed preparation

Continue the existing failed-input correction after the consumed `b5f8ad4f27345347ca7e857e8b2bfa2f` run. Owning Platform now sets **SQLite service-discovery `cleanupInterval: "0s"` only for the selected local `functional-retention` profile**, retaining its exact run-owned registry. This disables the pinned upstream resolver's defective registration GC; it does **not** repair upstream GC or change PostgreSQL telemetry cleanup/TTL. The exact resolver source with the executed binary's kit/mapstructure/SQLite dependency versions passes four offline subchecks: explicit zero stays zero and selects `gcNoOp`; fresh registration survives cleanup, renews and resolves; default five-second lookup rejects boundary/stale entries. Normal profiles, renewal/timeout defaults, mTLS/ACL, dependencies, real timing, assertions and PostgreSQL's five-minute cleanup remain unchanged. One bounded run/no restarts plus supported workspace disposal bounds the discovery registry.

Fresh private **`RESOLVER=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-sqlite-discovery-20261024-qxzlfc5f`** physically copies the last candidate and adopts only the two production edits: **306/308** selected inputs unchanged. The supported **4.35.2** offline native model build preserves genuine Platform **`7021c41bea55bd6c690ba96082cf3dcfc95c9fca`** / Builds **`007bb9bc2806a0ead02d4831555bf2134a38d256`**, EventStore **3.127.0**, unchanged native Dapr **1.18.1** / PostgreSQL **18.6** and source/Debug. Its model/PDB binds seven relevant sources and 36 output files; final owning **10/10** and actual installed-model **5/5** checks pass with clean builds. The broad candidate test project under forced installed-assembly references remains separately blocked; its exact command, MSB3277/CS0234 evidence and focused fallback are recorded in the current report.

The existing startup observer now requires all four actual generated discovery configurations and unchanged security before admission. Empty/partial files wait before first proof; missing/partial/replaced proof subsequently refuses. Final **40/40** scheduler/native-host/discovery cases pass. Fresh independent Docker engine **`341db0c8-1943-4ded-a2c6-f3670b5e8291`**, **`unix:///run/hx-retention-qxzlfc5f/docker.sock`**, keeper **30223**, daemon **30245**, seven owned PID/start identities and seven unchanged images are prepared with **zero containers/native launches**. Routing **16/16**, full-context/plan **11/11**, and the real installed prerequisite checker pass. Earlier stopped engines/evidence and other sessions are untouched.

`RESOLVER/run-plan.json` and `launch-command.txt` contain the complete fresh plan: start **2026-10-24T15:41:19.298997Z–2026-10-25T10:27:22Z**, unchanged outer end **14:42:22Z**, **one launch / zero retries**, **14400s including 600s startup / separate cumulative 900s cleanup**, original resource/security/retention bounds, fresh state/evidence, exact routing, pre-wait config/loaded-input/console/graph admission and supported exact-run plus private-engine disposition. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#selected-sqlite-discovery-workaround--2026-10-24-historical-reviewed-preparation) retains commands, provenance, failed checks and limits. Root's single ordinary review and **15:47:00Z** final readback are complete: seven image/process identities, 37 operational inputs, 36 model outputs and seven source/PDB bindings match; zero containers and fresh state/evidence/approval remain absent. All three findings are resolved, none deferred. **At preparation, one operational authorization remained; the invocation above subsequently consumed that approval**. Story 27.4, live retention, older exit attribution, full qualification, Production and A41 remain open.

### Docker-guard corrected execution — 2026-10-24; resolver failure, verified disposal

The owner's **“approve”** at **13:49:36.146279Z** authorized the reviewed `GUARD` plan once. The unchanged command launched **13:49:37.990865Z**, native run **`b5f8ad4f27345347ca7e857e8b2bfa2f`**. Final admission passed; all **15 resources** became healthy and complete startup/loaded-input/console/graph admission preceded the long wait. A and B each recorded **125 persisted / zero rejected, dropped or conflicted**, at accounting observations **13:51:30.163Z / 14:21:30.134Z**. These accounting timestamps do not independently prove emission-clock separation.

At **14:49:59.61Z**, native EventStore Dapr logged SQLite **`Host registration lost`** and reported **exit 1**, following deletion of four registrations. Monitoring detected loss at **14:50:00.662516Z** and immediately withdrew: authentic selected terminal **withdrawn / HXC130**, CLI **130**, no native TRX or passing observations. Exact binary/module-bound source and an isolated in-memory SQL reproduction support an upstream SQLite cleanup predicate that deletes fresh registrations. No post-cleanup live SQLite snapshot was retained, and older losses remain unattributed. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#docker-guard-corrected-invocation--2026-10-24-withdrawn-after-sqlite-resolver-failure-cleanup-verified) records source links, exact timing, evidence and limits. Next repair owner is Platform/Builds for the generated local name-resolution configuration; no dependency, assertion, security or cleanup-interval change was made.

Initial supported exact-run `down` returned **3/HXR028**; same-run disposal verification returned **0/HXI001**. Empty engine and exact private-engine process/socket/namespace absence were verified **14:51:51.548357Z**. Final verification **14:54:40.726118Z** found all **38** known owned PID/start identities absent, capture children stopped and workspace/native state absent: **280.073106s** from detected loss, conservatively **281.111935s** from reported sidecar exit, within **900s**. Preserve authentic native **`remaining`** disposition with empty sets / **unverified:false** alongside the independent disposal receipt. `GUARD/run-result.json` and `final-disposition.json` retain the result. The private daemon is stopped; this one approval is consumed, with no retry or further launch. Retention/expiry/purge/newer-record proof, Story 27.4, full qualification, Production and A41 remain open.

### Docker argument-boundary correction — 2026-10-24 (historical reviewed preparation)

The owner subsequently approved this complete reviewed `GUARD/run-plan.json` at **2026-10-24T13:49:36.146279Z**, bound in `GUARD/approval.json`. The single invocation and verified disposal above consumed that authorization. The plan remains the original hash-bound preparation snapshot; its `launchAuthorized:false` field was not rewritten, and the separate approval receipt records the decision. No further launch is authorized.

Continue the existing failed-input correction under this spec. The exact consumed private Docker guard deterministically rejects the unchanged candidate's **Sentry `--config`**, **PostgreSQL server `-c`** and **read-only `psql -c`** after their image/container boundary. Actual failed-run DCP argv/guard stderr were not retained; this demonstrates an operator defect compatible with the startup failure, not its sole historical cause or the earlier one-hour AppHost-loss cause.

Fresh **`GUARD=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-docker-guard-20261024-lejuikdo`** corrects only this existing operational guard: consume known pinned Docker option values before IMAGE/CONTAINER, preserve payload after it, and retain fail-closed routing/namespace/configuration/engine checks. **40/40** focused cases pass, including five actual Docker **29.8.2** parser checks against a private non-creating Unix-socket double. Root's ordinary review identified missing exec coverage; exec/container exec and exact psql regressions are now fixed/passing. The single ordinary review is complete with no unresolved or deferred findings.

Fresh independent engine **`2880e4ca-c119-47c2-bf1d-b321a6004a07`**, **`unix:///run/hx-retention-lejuikdo/docker.sock`**, keeper **97205**, daemon **97227**, seven owned PID/start identities and seven unchanged immutable images are prepared with **zero containers/native invocations**. Real routing/refusal checks pass **16/16**, fresh context/plan checks **9/9**, and the reused actual installed **4.35.2** prerequisite checker passes with genuine **Aspire 13.6.1** under the exact new full user/namespace context. Unchanged candidate/binaries, **308/36/489** retained input/output/runtime proof, assertions and prior evidence are reused; three argument-source identities match and 19 operational inputs are bound. No rebuild or dependency/product/lifetime/security/retry change occurred.

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#docker-argument-boundary-correction--2026-10-24-historical-reviewed-preparation), `GUARD/run-plan.json` and full `launch-command.txt` contain the concrete fresh plan: **2026-10-24T13:45:00Z–2026-10-25T10:27:22Z**, unchanged outer end **14:42:22Z**, **one launch / zero retries**, **14400s including 600s startup / separate cumulative 900s cleanup**, unchanged stack/source/Debug/resources/real assertions, existing monitoring and supported exact-run plus private-engine disposal. The old CTX approval remains consumed. **This historical plan was approved and consumed by the invocation above; the private engine is now stopped and no further launch is authorized.** `GUARD/root-review.json` and `root-preparation-readback.json` record the reviewed plan, all seven matching images, zero containers, seven live owned PID/start/namespace identities, 19 unchanged operational inputs, actual installed probe context and absent new state/evidence at **2026-10-24T13:45:55Z**. This was preparation review; the subsequent once-before-launch admission and actual result are recorded above. Overall Story 27.4 stays in progress; local retention, historical loss attribution, full qualification, Production and A41 remain open.

### Corrected-context execution — 2026-10-24; failed startup, cleanup verified

The owner's **“yes”** authorized the complete reviewed `CTX/run-plan.json` once. Admission passed **13:15:40.709066Z**; the one invocation began **13:15:40.844234Z**, native run **`12e991cbd8284e5784656fe0d11d28e5`**, using the exact corrected namespace/runuser context, unchanged stack/source/Debug/assertions/resources and reviewed observers. The genuine Aspire prerequisite passed and the supported runner created its own plan/AppHost.

Native terminal **13:16:10.2928079Z**, CLI **exit 3 / HXR025**, reports Dapr Sentry/Placement/Scheduler **FailedToStart**, dependent failures/waits and PostgreSQL Starting. Startup lasted **29.1392963s**; complete admission and native test execution were not reached. No cohort, native TRX or passing observations exists, and no retention/expiry/purge/newer-record proof follows. Native capture records AppHost **80528**, resource failures, SIGTERM/stopping/stopped and process exit **3** after failure; initiating caller and underlying Dapr startup error remain unproved. Historical one-hour AppHost-loss attribution remains open.

Supported exact-run `down` returned **0**; authoritative native terminal remains failed/HXR025 with **removed / empty / unverified:false**. The frozen owner evidence's earlier retained/unverified:true marker is preserved separately. Final independent disposition at **2026-10-24T13:18:41.634865Z** verifies empty engine, stopped exact owned processes/collectors/children, absent workspace/native state/socket and empty private-namespace scan. Conservative total charge from original invocation **180.797185s**, inside **900s**, with unchanged **14400/600/900** bounds and outer window. `CTX/run-result.json`, final native record/captures and `final-disposition.json` retain authentic results. **This one approval is consumed; no retry/restart or further launch is authorized and the private daemon is stopped.** The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-context-native-invocation--2026-10-24-failed-startup-cleanup-verified) holds evidence and limits. Next owner: Platform/Builds for actual Dapr control-plane startup diagnosis. Story 27.4 stays in progress; A41, full qualification/Production and historical loss attribution stay open.

### User-context correction continuation — 2026-10-24 (current preparation scope)

Resume the existing Spec 14 and report only. The last approved `EXIT` invocation failed before startup, exit 2/HXR015 (Aspire child exit 20, empty version); no native run, AppHost, container or cohort was created. Cleanup is verified and authorization consumed. Preserve the original consumed artifacts. Work from Memories and retain existing source/configuration/build outputs and evidence; do not restart planning, change dependencies, launch retention/topology, interrupt sessions, test Production, stage, commit or push. Baseline for this preparation remains `986ee5c01ae50606dbf96b47843a9f6390e5fac0`; preserve frontmatter baseline and current dirty changes.

#### Tasks & Acceptance — corrected context and fresh engine

- [x] Inspect `EXIT/aspire-prerequisite-context-*` and the consumed command. In a fresh private sibling preparation directory, correct the operator prefix from bare `nsenter --setuid/--setgid` to privileged namespace entry followed by `runuser -u administrator -- env` with the intended complete user context. Reuse `EXIT/compatible-platform` and unaffected binaries/evidence; use fresh native state and owner-relative evidence. Given the demonstrated context defect, when the installed prerequisite child runs, then it receives the exact proposed cwd, environment, private namespace and user context.
- [x] Prepare a fresh independently isolated empty Docker daemon using the existing private engine tools/configuration pattern, distinct socket/engine ID/data/exec/PID/containerd/network/mount ownership, private slirp with host loopback disabled, and explicit guarded routing for Docker/Aspire/DCP/selected-test/captures/observer/cleanup. Do not reuse or restart the stopped EXIT daemon, create any container, or touch the shared engine. Given installed 4.35.2 scrubbed children, when routing is exercised, then every client proves the private engine; missing/wrong/override routing refuses without shared-engine access. Retain exact owned PID/start identities and absence of native state/evidence/containers.
- [x] Verify through the **actual installed 4.35.2 prerequisite-child path** (inspect matched installed release sources and invoke its real prerequisite checker or version-child method offline, without a native test run or handoff). Use the exact proposed cwd/environment/user context **inside the fresh private namespace**. Do not bypass the checker, mock/synthesize version output, alter installed payload, or change any dependency version. Module-tool version/help alone is insufficient. Given the real installed checker, when it probes Aspire, then the genuine child returns 0 and exact 13.6.1, and routing/user/namespace/cwd proof is retained. Record exact probe code/commands, installed assembly hashes, results and limits.
- [x] Run focused offline checks on changed context/routing and update this existing report with a concrete `run-plan.json` and full `launch-command.txt` in the fresh directory. Preserve Platform/Builds 4.35.2, EventStore 3.127.0, Dapr 1.18.1, PostgreSQL 18.6, source/Debug, all real timing/assertions/resource limits above, one launch/zero retries, 14400s including 600s startup, separate cumulative 900s cleanup. Check actual UTC versus latest start 2026-10-25T10:27:22Z and outer end 14:42:22Z; do not extend an expired window. Repoint all affected monitoring/configuration/cleanup routes to fresh paths while reusing reviewed unaffected scripts. Given an early prerequisite refusal with no run ID, then cleanup requires no invented down identity; otherwise use supported same-prefix `down --run-id <actual-new-run-id>`, then verify empty engine and exact owned process/socket/namespace absence within the same cleanup allowance. Root completes **one ordinary review** of changed behavior and complete plan before presenting its exact command/isolation/window/cleanup for **one launch approval**. No launch is authorized by this preparation; Story 27.4, A41 and historical AppHost-loss attribution remain open.

#### Corrected user context and fresh engine — reviewed preparation snapshot

Fresh private **`CTX=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-user-context-20261024-biuqwy81`** reuses `EXIT/compatible-platform` and unaffected source/Debug binaries and evidence. The complete prefix enters the new network namespace while privileged, then applies **`runuser -u administrator -- env`** with explicit intended home/user/context and guarded private routes. Original consumed `EXIT` artifacts remain unchanged.

The actual installed **4.35.2** `CompositionPrerequisiteProbe.ProbeAspireAsync` passes offline in that exact proposed cwd/environment/user/private namespace: **diagnostic null**, genuine scrubbed Aspire child **exit 0 / exact 13.6.1**. The actual loaded Tooling copy matches the installed DLL hash; three release sources match the installed PDB. Installed scrubbed-child proof records UID/GID **1000**, supplementary groups, intended home and cwd, private namespace/client/socket/engine. Installed allowlisting drops `SHELL`/`XDG_DATA_HOME` from that version child; this is disclosed rather than bypassed. No native run, selected-test handoff, AppHost or topology was invoked.

Fresh Docker **29.8.2**, ID **`8f84f434-573e-4dfb-8f63-b8c8b6e72aab`**, owns **`unix:///run/hx-retention-biuqwy81/docker.sock`**, new data/exec/PID/containerd state, keeper **75911**, daemon **75936**, private network and mount ownership, and private slirp with host loopback disabled. Exact PID/start identities are retained. Kernel reuse of the disposed old namespace inode number is disclosed; the old stopped daemon/socket/state was not reused or restarted. All seven unchanged immutable images are prepared; **zero containers**, absent fresh native state and owner evidence. **16/16** routing/refusal checks and **9/9** focused context/plan checks pass; probe build has **zero warnings/errors**. Unaffected **17/17** owning and installed lanes, **28/28** observer and **16/16** graph proof are reused.

`CTX/run-plan.json` and full `launch-command.txt` propose **2026-10-24T13:15:00Z–2026-10-25T10:27:22Z**, checked feasible **13:06:05Z**, with unchanged **one launch / zero retries**, **14400s execution including 600s startup**, separate cumulative **900s stopping**, **2026-10-25T14:42:22Z** outer end, stack/assertions/resources and fresh state/evidence. Every monitoring/configuration/cleanup route is concrete and fresh. A genuine pre-run prerequisite refusal needs no invented `down` identity; otherwise same-prefix supported `down --run-id <actual-new-run-id>` precedes empty-engine and exact process/socket/namespace disposal within the same allowance. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-user-context-and-fresh-engine--2026-10-24-reviewed-preparation-snapshot) retains commands, results, limits and initial preparation refusals. **Historical preparation snapshot:** root's ordinary review completed with no unresolved or deferred findings. The later one approved invocation failed startup and its private engine is now verified stopped; no further launch is authorized. `CTX/root-review.json` at **2026-10-24T13:09:01Z** verifies the same private engine, seven images, zero containers, all seven owned PID/start/namespace identities, absent fresh state/evidence, identical actual-probe and launch prefix/cwd, installed DLL identity and unchanged assertions/resources. Actual admission remains once immediately before any newly approved launch. Overall Story 27.4 remains in progress; retention, historical process-loss attribution, full qualification, Production and A41 remain open.

### Independent-engine execution result — 2026-10-24; prerequisite refusal, cleanup verified

The owner replied **“oui”** to the complete reviewed `EXIT/run-plan.json`. This authorizes that plan **once**, including once-before-launch admission, existing captures/startup observation, the exact supported native test, evidence preservation and normal bounded exact-run/private-engine cleanup. Preserve **one launch / zero retries**, **14400s execution including 600s startup**, separate cumulative **900s stopping**, start window **2026-10-24T12:30:00Z–2026-10-25T10:27:22Z** and outer end **2026-10-25T14:42:22Z**. `EXIT/approval.json` binds the approved plan and reply; actual budget starts only with this launch. Earlier permissions/reservations are not reused. Keep all approved stack, real timing, assertions, resources and security. No Production test, other-session interruption, commit/push or prior-resource disposal is authorized. Execute and report authentic outcome/disposition without another confirmation for unchanged approved steps. Story 27.4 and A41 remain open.

The one authorized invocation began **2026-10-24T12:31:19.420986Z**, after actual admission passed: **308 selected inputs / 36 model outputs / 12 operational inputs / 489 same-version Aspire prerequisites**, all seven image IDs, engine/namespace/process identity, capacity and fresh state/evidence. Captures and startup observer were ready first. The tool returned **exit 2 / HXR015** because the actual Aspire prerequisite child returned **20 / empty version output**. It refused before creating any native plan, run ID/state, AppHost or container. No cohort, native TRX, observations or live native exit-capture result exists; no retention or historical-exit attribution follows.

The native Aspire log reports `CliExecutionContext` / `Path.GetFullPath` rejecting an empty path. Version-only offline reproduction after cleanup reproduces **20** with the approved bare `nsenter --setuid/--setgid` context and returns exact **13.6.1** with a complete intended-user context. Entering the current namespace and then `runuser -u administrator --` before the same environment also returns **0 / 13.6.1**. This demonstrates a concrete operator prerequisite-context defect; it does not identify the exact empty folder or the previous AppHost-loss cause. The approved command is retained unchanged as consumed evidence; `EXIT/aspire-prerequisite-context-correction.json` retains the narrowly verified correction recipe. No corrected private topology is launched or authorized.

At **2026-10-24T12:33:08.534820Z**, independent disposition verified zero created containers, no native plan/state/workspace, stopped collectors/observer and children, stopped private daemon/containerd/slirp/namespace, empty exact namespace scan and absent private socket. Stopping took **109.118481 monotonic seconds** conservatively from the original invocation, inside 900s. Supported `down` is inapplicable because no run identity was created; none was fabricated. `EXIT/native-terminal.json`, `final-disposition.json`, native CLI logs and `run-result.json` retain the authentic refusal and limits. A PTY allocation failure created no process before the one pipe-based invocation and is separately retained. **This one approval is consumed; no retry/restart or further launch is authorized.** Full qualification/Production remain separate, Story 27.4 stays **in progress**, A41 **open**, and earlier resources and other sessions are untouched.

### Native AppHost loss continuation — 2026-10-24 (preparation scope)

The owner explicitly resumed this existing spec and the current report after run `86c304ce2363ee92f36b6be38a2cf058`. Preparation baseline is `986ee5c01ae50606dbf96b47843a9f6390e5fac0`; preserve the original frontmatter baseline. Diagnose native AppHost/process loss from retained evidence and the actual installed Platform/Builds **4.35.2** lifetime, watchdog and shutdown paths. Parties container-test overlap is established; causation and a one-hour timeout are unproved. Do not restart planning or create another spec. **Do not launch another functional/topology run, interrupt other sessions, test in Production, stage, commit, push, branch, or change dependencies.** Earlier launch permissions and today's shared-engine reservation are consumed/expired.

#### Tasks & Acceptance — native exit evidence and independent-engine preparation

- [x] Trace the installed 4.35.2 AppHost/Tooling DLL/PDB and matching release sources, the retained actual candidate composition, CLI-owned child/process lifetime, cancellation, watchdog, stdin, shutdown and disposal paths. Use retained `OBS` evidence (path below) and focused offline reproductions with controlled children/doubles only. Given the observed graph-wide process loss, when each plausible path is checked, then record evidence, reproducibility and limits without attributing a caller from timing or overlap. Preserve historical evidence; store new private bounded diagnostic receipts in a fresh sibling directory.
- [x] Fix a demonstrated cause in its owning repository after reading owning guidance/configuration. If attribution remains impossible, improve **native AppHost exit capture** at the owning Platform/Builds seam so the next attempt retains actionable initiating-path, PID/exit/signal/cancellation/watchdog/shutdown evidence where available, and explicit unavailable reasons otherwise. Candidate ownership starts at `/home/administrator/projects/hexalith/platform` and its root-declared Builds checkout; actual installed AppHost is `/home/administrator/.nuget/packages/hexalith.builds.module.cli/4.35.2/tools/net10.0/any/g4-host/Hexalith.Builds.Module.AppHost.dll`. Preserve security, retries, lifetime and assertions absent demonstrated cause; do not replace the supported runner or handoff. Given normal exit, cancellation, child failure or abrupt death, when controlled offline checks execute, then private bounded secret-free evidence identifies the observed path and honestly distinguishes observed from unavailable exit data. Adopt the correction into the prepared actual inputs without silently substituting the installed approved tool version.
- [x] Complete concrete preparation for **one** functional-retention attempt on an **independently isolated Docker engine**. Reuse unaffected `FIX/compatible-platform`, `MON` complete-graph checks and `OBS` startup admission; recheck only affected inputs. Prepare and verify distinct engine socket/identity, data/exec/PID/containerd/network ownership and explicit routing for every Docker/Aspire/DCP/capture/cleanup client, without starting retention workloads or using Production/other sessions' resources. Preparing an empty private daemon is within this preparation scope if necessary to prove isolation; no test container or topology is authorized. Given the plan, when isolation is checked, then a shared default engine cannot be accidentally selected, retained resources stay untouched, and the exact supported command, fresh state/evidence, affected binary/source proof, valid window and bounded cleanup are reviewable. Keep **4.35.2 / EventStore 3.127.0 / Dapr 1.18.1 / PostgreSQL 18.6**, source/Debug, **125/125**, real **1800/3600/900s**, all strong-read/TTL/due-index/reminder/newer-record/signed-time assertions, **7 containers / 15 resources**, existing PostgreSQL resource caps, **8 CPU / 16 GiB Docker and Linux / 20 GiB staging and backing** floors. Keep **one launch / zero retries**, **14400s execution including 600s startup**, separate cumulative **900s stopping**, outer end **2026-10-25T14:42:22Z** and latest full-budget launch **10:27:22Z** that day. Use current UTC to select a feasible start window; do not revive the expired shared-engine reservation.
- [x] Run focused offline checks and update this existing spec plus `tests/27-4-retention-verification-evidence.md` with exact commands, results, limitations, isolation evidence, launch command, window, monitoring and exact-run cleanup plan. Root then completes **one ordinary review** of changed behavior and the concrete plan, resolving verified findings. Given completed preparation, when presented to the owner, then only **one launch approval** remains; no run has started and **Spec 14 / Story 27.4 stays in progress, A41 open**, with full qualification and Production admission separate.

Current evidence: `OBS=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-startup-observer-20261024-c5wxrk9k`; prepared immutable candidate `FIX=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-allocated-console-20261023-beps5_uj`; existing monitoring `MON=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-owned-graph-20261023-paues9lm`. The report's corrected-observer and concurrent-session sections are current evidence, not proof of initiating cause. Preserve other owners' changes and previously retained failed resources; no skills under `references/`. All new file output is in English.

#### Native exit correction and independent engine — reviewed; awaiting one launch authorization

Private **`EXIT=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-native-exit-20261024-rdaale7k`** retains the matched installed **4.35.2** DLL/PDB/release-source trace (**11/11**), actual installed stdin/retained-lifecycle checks (**7/7**), path/attribution matrix and new native AppHost capture. The initiating historical caller remains **unproved**; no one-hour watchdog or lifetime/retry/security/assertion fix is inferred. Owning Platform's existing selected-profile diagnostics now retain bounded private native process/lifetime/signal and public owned-child terminal/PID/exit observations, with explicit unavailable caller/cancellation/watchdog/SIGKILL reasons. Process hooks survive DI disposal. Final root owning and unchanged installed-API source/Debug lanes each pass **17/17**, with **zero build warnings/errors**.

A fresh physical **`EXIT/compatible-platform`** adopts only capture/registration production changes and two focused test files. **306/307** former selected inputs are unchanged; one new capture source makes **308**. The actual supported native offline model build/PDB binds all **six** capture/registration sources, native model SHA-256 **`de8220b1e6ba681b2ad6e9229a7d53ac5b91042eb0576c68b36aa9e9fd68c55d`**, genuine Platform **`7021c41bea55bd6c690ba96082cf3dcfc95c9fca`** / Builds **`007bb9bc2806a0ead02d4831555bf2134a38d256`**, EventStore **3.127.0**. Installed 4.35.2 binaries are unmodified. The existing startup observer is copied with one necessary read-only native-host PID/freshness admission check; **28/28** offline cases pass (**23 existing + 5 new**). Unaffected MON checks and Server/retention proof are reused.

Independently prepared Docker **29.8.2**, ID **`7b35cea8-c40b-4847-812c-b5e773ff8000`**, owns **`unix:///run/hx-retention-rdaale7k/docker.sock`**, private data/exec/PID/containerd, network **`net:[4026532296]`** and mount **`mnt:[4026532929]`** namespaces with cgroup v2. Private slirp/bridge/firewall networking requires no host veth/firewall/routes or installed system package/service. All seven unchanged immutable images are pulled/inspected; **zero containers/topology launches**. Actual installed scrubbed-child routing proves the private namespace/socket/guarded client/engine. Endpoint/context override and missing-routing refusals pass; default shared-engine selection cannot pass. Exact ownership, tool hashes, daemon setup refusals, unchanged-pin prerequisite restore and limitations are retained in `EXIT`.

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#native-apphost-exit-capture-and-independent-engine-preparation--2026-10-24-reviewed) records exact commands/results, artifact binding, new fresh state/evidence, capture usage and bounded exact-run/private-engine cleanup. `EXIT/run-plan.json` / `launch-command.txt` propose **2026-10-24T12:30:00Z–2026-10-25T10:27:22Z**, within the unchanged **2026-10-25T14:42:22Z** outer end; feasible at **12:01:50Z**. All stack/assertion/resource/capacity/retry/execution/startup/stopping bounds above remain. The private empty daemon is prepared only; historical resources and other sessions are untouched. **Root's one ordinary behavior/plan review is complete**, with its single verified capture-disposal finding fixed and no unresolved or deferred findings. Final root Debug build has zero warnings/errors; owning and installed-API checks pass **17/17** each, observer **28/28**, installed lifetime **7/7**. `EXIT/root-review.json` retains exact commands/results and `root-preparation-readback.json` proves the empty isolated engine, matching process starts, sufficient capacity and absent new native state/evidence. Only **one new launch authorization** remains. No topology is started or authorized; overall Spec 14 / Story 27.4 stays **in progress**, retention unproved, full qualification/Production separate and A41 **open**.

### Review triage — native exit and independent engine

| Finding | Verdict / evidence | Resolution |
| :--- | :--- | :--- |
| Immediate disposal may close stream admission before a published allocation is consumed, losing already published output. | Medium; root's initial focused run was 15/16, with an empty console tail in `ContainerOwnedSubscriberDrainsOnApplicationDisposalAsync`. This capture race does not attribute the historical native AppHost loss. | Public cached allocation replay before closing admission, with original three-second drain and exact ownership/stream completion preserved. New deterministic blocked-delivery regression fails pre-fix and passes corrected; final owning and installed lanes each pass 17/17. |

No finding is unresolved or deferred. Current File List: this spec and its existing report; owning Platform `PlatformDaprDiagnostics.cs`, new `PlatformNativeHostDiagnostics.cs`, `PlatformDaprDiagnosticsTests.cs` and new `PlatformNativeHostDiagnosticsTests.cs`. Private correction/engine/observer/proof artifacts remain under `EXIT`. No staging, commit, push, other-session interruption, Production test or native topology launch occurred. The original spec baseline and Story 27.4/A41 open states are preserved.

### Corrected-observer live result — 2026-10-24; failed, disposal verified (current)

The owner's **“approve”** authorized the reviewed `OBS` plan once. Run **`86c304ce2363ee92f36b6be38a2cf058`** requested **07:59:40.1969943Z**; unchanged capacity/exclusive-engine and **307/133** frozen input/output checks passed. Actual loaded Server/model/catalog, four console streams and complete graph admission finished **08:01:07.119088Z**, **1.629912s before A accounting**. The observer completed successfully and both A/B accounted for **125/125**, zero rejected/dropped/conflicted. This establishes the scheduling correction's actual admission, not retention completion.

At **09:00:01.345743Z** the graph monitor latched loss of `eventstore-dapr-cli`; the following snapshot found all bound native AppHost/DCP/project/sidecar/loaded-Server PIDs absent. Native result is **4/HXT006**, failed TRX **`functional-selected-state-read-transport-exhausted`**, **1 executed / 1 failed**; no passing observations exist. The approximately one-hour timing does not establish an initiating caller or a timeout. Native AppHost exit metadata and final public sidecar stop receipts were unavailable; fixed AppHost markers and the queried host journal/kernel interval do not establish a cause. No speculative lifetime/security/dependency change was made.

The owner's follow-up prompted a read-only [concurrent-session check](../../../evidence/tests/27-4-retention-verification-evidence.md#concurrent-codex-and-claude-session-check--2026-10-24). Across **198** recent transcripts, the execution interval contains **six Parties / two Platform** sessions besides this run, with **561 other tool calls** and no explicit recorded stop/kill/Docker cleanup command. Parties' **26/26** Testcontainers batch finished **08:59:11.8524704Z**, **49.4932726s before** first observed loss; reviewed wrapper/fixtures only manage their own child/container. Shared-engine use is inferred from default routing, because historical endpoint/event attribution is unavailable; continuous exclusivity is not established. Platform's reviewed top-level campaign receipts show normal exits/no termination signals. Claude has no recorded activity in the run interval (latest **05:18:40.502Z**); all 12 earlier background candidates have completed notifications, four undated. **Overlap is established; the initiating AppHost exit caller remains unproved.** Private `OBS/concurrent-agent-session-investigation.json` retains scope/evidence/limits. No other session was contacted/interrupted, and no topology/runtime/dependency change occurred.

Supported exact-run down returned **0**. Actual **failed/removed, empty/unverified:false** and independent resource/capture/workspace absence were verified **09:03:21.259757Z**, **199.914014 UTC seconds / 199.924057 monotonic seconds** from first detected loss, within **900s**. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-observer-native-run--2026-10-24-failed-disposal-verified) and private `OBS/run-result.json` retain all evidence and limitations. This one launch is consumed, no retry/restart is authorized, and the **09:05:59Z** latest full-startup/observation start for today's reservation has passed. Root recorded the authentic failed result; Platform/Builds must establish attributable native AppHost/process exit before any lifetime fix or further prepared execution. Retention, overall Story 27.4, full qualification, Production and A41 remain open.

### Exclusive-window result and startup observation correction — 2026-10-24 (prior withdrawal and correction)

The owner approved the reserved plan and then authorized the exact conflicting Tenants AppHost stop. Its supported stop returned 0, refreshed exclusivity/capacity and **307/133** input/output admission passed. One native run **`17a84801715eae686512262767f4b535`** reached all 15 resources healthy and A **125/125**, but root failed to finish loaded-Server/all-console/complete-graph admission before the native long wait. Required graph binding was never called in time. Root withdrew this operator-sequencing failure; authentic native terminal is **130/HXC130, withdrawn/removed, empty/unverified:false**. Fresh disposal at **07:16:38.556338Z** was **162.842338s** from the conservative A anchor. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#exclusive-window-run--2026-10-24-withdrawn-disposal-verified) retains facts, limitations and exact paths. No retention/product failure or pass is inferred. The launch is consumed; no retry/restart or Tenants restart is authorized.

#### Tasks & Acceptance — schedule existing read-only startup admission checks

Keep this failed result and fix its concrete operator-sequencing input under the existing preparation authority. No topology, native runner/handoff/assertion/security/resource/dependency change, selected-output rebuild, Git mutation or prior-resource disposal. Reuse unchanged candidate, existing graph collector/binding/operator-gate functions, retained source/PDB proof and the existing binary inspection helper. This is correction of existing observation/check scheduling only; do not add an environment or lifecycle runner. A small private read-only observer may schedule these existing checks without an LLM/tool-turn delay. It must never launch, stop, restart, mutate a backend or construct a selected-test handoff.

- [x] Prepare a fresh private sibling of PREP that continuously schedules the existing model/catalog/source/loaded-Server, four allocated console and exact-graph checks as their actual files/PIDs appear. Preload unaffected retained proof and arrange the existing Server DLL/PDB inspector before readiness; resolve actual resource/container/process ownership from native evidence, not labels or assumed names alone. Record actual UTC/monotonic proof before the native long wait; any missing, mismatched, late or uninspectable input signals failure, never post-hoc admission.
- [x] Verify that read-only check scheduling offline with controlled native-file/process/CLI doubles and retained shapes. Exercise a narrow readiness-to-A interval, ordering/race and late-proof refusal, replaced identities/foreign-run exclusion, missing/failed helper/capture, bounded child/output/storage and private permissions. Keep original assertions and tenant/auth boundaries unchanged; no live Docker/topology reproduction. Reuse the reviewed graph tests; run only affected regressions.
- [x] Root performs one ordinary review. Update this same spec and current report with concrete corrected observation usage and a fresh exact native state/evidence path. Reuse the unchanged candidate and today's owner reservation, **execution cutoff 10:31Z / verified-disposal cutoff 10:46Z**, native **14400/600/900s ceilings**, one launch/zero retries, and existing retention/security/resource assertions. A further launch requires one new operational authorization after this correction and review; do not infer it from unused time or the consumed approval. If the remaining window no longer fits startup plus the real selected observation allowance, report that fact without shortening assertions.

#### Corrected observation result — 2026-10-24; offline verified

This preparation was subsequently authorized once and consumed by the corrected-observer live failure above; the recorded offline checks remain valid, and no further launch is authorized.

Fresh private **`OBS=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-startup-observer-20261024-c5wxrk9k`** contains `observe-startup.py`, existing compiled inspectors, `observer-config.json`, affected tests, `observation-usage.json` and the fresh `run-plan.json`. The observer preloads unchanged proof and schedules checks from partial native progress; follows the actual mapped Server descendant rather than assuming the native project launcher loads it; binds that child plus native AppHost/DCP ownership; and reconciles native custom/allocated container identities with exact creator/UID/run evidence. It waits for the collector's real bound health before calling the existing latching gate, handles incomplete trailing JSONL as pending, and refuses missing/foreign/replaced/late proof. After persisted pre-A admission and confirmed A ordering it finishes; the unchanged graph collector/operator gate owns the long wait. No lifecycle, handoff, product or selected output was changed.

Root's one ordinary review of the code, complete current diff and concrete replacement plan is complete; the plan is ready for one new operational authorization. The launcher, custom-name, dependency-location and JSONL findings are resolved, with none unresolved or deferred. Final **`python3 -B -m unittest -v test_observe_startup`**, cwd `OBS`, passes **23/23 in 3.154s**, exit **0**, zero failures/errors/skips (`root-final-tests.log`, `root-review.json`). Exact installed 4.35.2 atomic JSON writer/field proof, retained native shapes and existing-inspector checks are in `native-shape-provenance.json`; `verification.json` retains earlier results and bounds. Existing **16/16** graph evidence is reused unchanged.

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-startup-observation--2026-10-24-reviewed-preparation-and-successful-live-admission) records concrete usage and the replacement plan: unchanged candidate, absent **`OBS/native-run`** state and fresh owner-relative evidence, same exclusive engine, **10:31Z execution / 10:46Z verified-disposal cutoffs today**, unchanged **14400/600/900s ceilings**, **one launch / zero retries** and all retention/security/resource assertions. The existing **600s startup + 4501s observation** allowance fits only through latest launch **09:05:59Z**; delays reduce time and never shorten assertions. No further launch is authorized by this correction or prior unused time. Local retention, overall Story 27.4, full qualification, Production and A41 remain open.

### Reserved shared-engine plan — 2026-10-24; historical consumed plan

The owner selected **“Use the shared Docker engine during an exclusive window; I will arrange that window”**, then supplied **“now for 4 hours”** as the reservation. Root conservatively records **2026-10-24T06:46:00Z–10:46:00Z**, using the earlier whole minute rather than extending the interval by reply-processing time. All other Aspire/Docker lifecycle, test and cleanup clients on that engine must remain paused from admission through verified disposition. This supplies the previously missing preparation choice/window; it is **not launch authorization**. Actual engine identity, capacity, effective exclusivity and relevant frozen inputs remain once-immediately-before-launch checks after authorization.

Fresh private **`PREP=/home/administrator/.local/state/hexalith/memories/access-telemetry/prepare-spec14-exclusive-window-20261024-zfqwjbny`** holds `run-plan.json`, exact `launch-command.txt` and `owner-window.json`. The plan reuses unchanged `FIX/compatible-platform` and reviewed `MON` capture/check sources, with absent `PREP/native-run` state and fresh owner-relative evidence. Historical candidate, failed results, plan/review evidence and consumed permissions remain untouched. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#reserved-shared-engine-plan--2026-10-24-historical-consumed-plan) contains resolved paths and command for root's single ordinary plan review and one new operational decision. Current preparation baseline is **`38128624763c313238904c30aaeb88eb4fd9a6d0`**; the original spec baseline and parent graph-monitor lineage are preserved.

Preserve **one launch / zero retries**, native **14400s execution / 600s included startup** ceilings and separate cumulative **900s stopping**, but impose the earlier absolute **10:31:00Z execution cutoff / 10:46:00Z verified-disposal cutoff today**. Preparation and authorization delays reduce available execution; neither timeout nor cleanup may extend this reservation. Use existing supported stopping at the earlier elapsed/absolute limit, with the first applicable loss/detection/stopping/terminal anchor. Keep unchanged real cohorts, retention/purge/security/resources, complete-graph/event and all-four-console/loaded-input pre-wait admission. No topology, source rebuild, dependency/Git mutation or prior-resource disposal occurred. This historical plan was reviewed, authorized and executed once; its withdrawal above consumed that approval. The corrected replacement plan requires a new operational authorization; local retention, overall Story 27.4, full qualification, Production and A41 remain open.

### Corrected-console live execution — 2026-10-23; failed, authorization consumed

The owner's latest **“I approve”** authorizes the exact reviewed corrected plan in `FIX=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-allocated-console-20261023-beps5_uj` once. Approval covers setup, once-before-launch capacity/isolation and frozen-input/freshness checks, existing retained captures, the supported native `functional-retention` command, normal exact-run stopping/disposition and authentic report updates. Preserve this plan's **one launch, zero startup retries, no automatic restart**, **14400s execution including 600s startup**, separate cumulative **900s stopping/capture/disposal**, start window **2026-10-23T18:45:00Z–2026-10-25T10:27:22Z** and **2026-10-25T14:42:22Z** outer end. Earlier withdrawn-run permission/time is not reused.

Execute without further confirmation for unchanged approved steps. Start the existing read-only checks as the native plan/model, service outputs and PIDs appear; bind actual catalog/model/EventStore and loaded Server using prepared checksum/PDB source proof immediately, and verify all four actual allocated console streams plus PID/state. Record a timestamped UTC/monotonic admission receipt **before the native long wait**. Missing/mismatched or late proof consumes this launch and requires bounded supported stopping, without retry. Keep actual native result/failure/withdrawal and original disposition markers; preserve before disposal. Do not construct a new runner or handoff, change assertions/security/resources/dependencies, rebuild locked outputs, make Git mutations or dispose of earlier retained resources. Local functional completion requires passing native TRX/observations plus actual successful native terminal/disposition. Overall Story 27.4, full qualification, Production and A41 remain separate/open.

The one authorized launch is **consumed**. Run **`a03c93f5d7838c56b377422c5edd05fc`** launched **19:39:37.580401Z**, passed all-four-console/catalog/loaded-source admission **3.193879s before** A's 125/125 accounting, and returned **4 / HXT006** at **20:15:26.140611Z**. Authentic TRX fails **`functional-selected-emit-budget`**; B accounting and passing observations are absent. Retained Docker events establish that all seven containers received signal 9 at **19:46:44Z** and exited 137/destructed by **19:46:47Z**. Surviving sidecar Running/output checks missed that graph loss; the initiator and B persistence are unproved. Both bounded read-only A/B snapshots failed before SQL because PostgreSQL's recorded container was already absent.

Supported exact-run down exits **0**; native record is genuinely **failed/removed**, **unverified:false**, empty sets. Fresh **20:20:07.128856Z** verification finds all exact resources/captures/children gone, with four successful capture-stopped receipts and unavailable public terminal/exit metadata. Operator disposal took **281.002955s** from the native-return anchor, leaving **618.997045s**; earlier container loss was identified after disposal, **2003.128856s** before verified absence, so no 900s stopping compliance from that loss is claimed. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-native-run--2026-10-23-failed-resources-removed) retains authentic TRX/accounting, container/sidecar evidence, snapshot errors, actual markers and concise diagnosis under `FIX`. No retry/restart, new live topology or runtime/source change is authorized. Fixing the concrete removal/detection input requires preserving this result; retention, overall Story 27.4, full qualification, Production and A41 remain open.

### Tasks & Acceptance — detect complete owned-graph loss (current continuation)

The 2026-10-23 story resumption and owner instruction to continue checking records
extend the existing failure investigation. Preserve failed run
`a03c93f5d7838c56b377422c5edd05fc`, its immutable candidate, all consumed permissions
and actual failed/removed markers. This continuation authorizes offline correction
of the demonstrated operator monitoring defect and documentation only; no topology,
new launch, dependency change, source rebuild, Git mutation or prior-resource disposal.
Do not change retention assertions, native runner, handoff, security or resource limits.

- [x] Inspect retained container events and narrowly relevant concurrent command/runtime records. Given the seven losses, when attribution is investigated, then distinguish proven sidecar-only monitoring and shared-Docker/private-PID setup from unproved historical delete caller. Private sanitized receipts: `/home/administrator/.local/state/hexalith/memories/access-telemetry/diagnose-spec14-container-removal-20261023-_9kzv6id/diagnosis.json` and its linked validation/scan outputs. No literal Docker mutation was found in 4561 inspected tool calls; concurrent MCP Aspire startup is a hypothesis, not attributed cause.
- [x] In a fresh private sibling of the retained `FIX` directory, correct copies of the existing `capture-container-logs.py` and only necessary existing operator checks. Given a native selected run, when a bound owned container or process is lost, paused, restarted, replaced or uninspectable, or event capture fails, then emit an immediate private, timestamped graph-loss signal for the operator. Bind the complete exact-run expected container/process identities before the long wait; sidecar survival cannot substitute. Retain Docker events and bounded log tails, ignore foreign runs, and detect missed events through bounded exact-run membership/state inspection. Keep this a correction of existing capture/checks, without another runner, environment framework, manually constructed handoff, automatic restart or direct backend mutation. No live Docker or namespace reproduction is authorized.
- [x] Verify the affected capture/check path offline using retained seven-container loss events and controlled process/CLI doubles. Prove foreign-event exclusion, unchanged-identity survival, identity reuse/replacement refusal, missed-event detection, observer failure signaling, private permissions, finite storage, bounded subprocess/disposal behavior and no lifecycle/mutation call. Retain exact commands/results and limits; do not invent live evidence or assert the historical initiating caller.
- [x] Root completes one ordinary review and updates this same spec and current report. Prepare concrete reuse of unchanged candidate/inputs and a fresh evidence/state path only when practical. Any future operational plan must require an effective exclusive Docker-runtime window or independently isolated engine, continuous complete-graph/event checks, stopping/preservation anchored to first loss/detection/terminal (whichever starts the obligation), and original one-launch/zero-retry, 14400s execution with 600s startup, separate cumulative 900s stopping and 2026-10-25T14:42:22Z outer end. Do not request live approval while runtime isolation is unresolved. Overall Story 27.4, retention, full qualification, Production and A41 remain open.

#### Complete-graph correction result — offline work complete; runtime isolation pending

Fresh private `MON=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-owned-graph-20261023-paues9lm` contains the corrected existing collector, unchanged input-capture copy, tests, integration instructions and conditional plan. The old collector fails the retained seven-loss replay; root final verification passes **16/16** in **3.021s**. One ordinary review found and corrected atomic first-loss publication and freshness-margin defects; deterministic concurrency/cadence cases pass, with no unresolved/deferred review finding. Actual native readiness/ownership binding and prompt supported stopping remain future operational obligations. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#offline-complete-graph-monitoring-correction--2026-10-23-reviewed) retains exact commands, bounds, evidence and limitations.

The concurrent private-PID/shared-Docker Aspire run remains a plausible cleanup hypothesis, not a proved historical caller. At correction completion, runtime isolation was **not established**. The historical `MON/conditional-run-plan.json` reuses the unchanged candidate with fresh absent state/evidence and all original stack/assertion/resource/time bounds; it is **not ready for live approval**, and no launch is authorized or executed. The preparation-only isolation choice was pending at that correction; the owner-selected reserved shared-engine plan above supersedes that preparation state. Spec and sprint stay **in progress**; retention, full qualification, Production and A41 remain open. No candidate rebuild, dependency/Git mutation or earlier-resource disposal occurred.

Graph-monitor continuation accounting: private graph tests **0 -> 14** during implementation and **14 -> 16** at review (**+16** total); repository test inventory unchanged. The exact final command is `python3 -B -m unittest -v test_capture_container_logs` from `MON`. Current repository File List is this Spec 14 and its existing current report; private correction/evidence paths are recorded above and are not repository test/product sources. The historical `baseline_commit` is preserved; that graph-monitor continuation diff scope starts at **`5ced7864ebd10c99b69786e341a18e770bdf6d31`**. All earlier completed/failed work and permissions remain historical.

## Review Triage Log — complete-graph monitoring

| Finding | Verdict / evidence | Resolution |
| :--- | :--- | :--- |
| Collector/operator can race to overwrite the first-loss file or collide on the shared temporary file. | Medium: both writers can pass the former exists check before either replacement. | Unique private staging and atomic no-replace hard-link publication; deterministic simultaneous-publication test and final suite pass. |
| Five-second freshness leaves no margin beyond the permitted poll/read cadence. | Medium: one-second polling plus two two-second reads can exceed five seconds with normal scheduling/serialization. | Seven-second limit adds an explicit two-second margin; full-cadence acceptance and stale-boundary refusal pass. |

### Tasks & Acceptance — repair allocated console stream binding (complete)

Continue this story's existing instruction to keep the failed result and fix its concrete failing input. Run `97f7d0542335ba34c85f5a3b4e868577` is withdrawn and its one launch is consumed. The installed API and retained distinct logical/allocated IDs identify an early subscription defect to reproduce offline; they do not establish the historical one-hour sidecar exit cause. Preserve `READY=/home/administrator/.local/state/hexalith/memories/access-telemetry/adopt-spec14-compatible31270-20261023-l4em38o7`, its failed runtime inputs/results and native withdrawn/remaining marker. No live topology, startup/retention retry, dependency change, further staging/commit/push/branch or prior-resource disposal is authorized.

- [x] In owning `/home/administrator/projects/hexalith/platform`, inspect current guidance/configuration and preserve concurrent owner changes. Add a focused regression in `tests/Hexalith.Platform.Composition.Tests/PlatformDaprDiagnosticsTests.cs` using the actual public logging/notification services with an allocated instance ID different from its logical resource name. Given allocation after `BeforeStart`, when real stream messages are written under the allocated ID and capture is disposed, then the console tail contains those messages and the exact subscribed stream drains without the observed key mismatch. Retain the failing pre-fix result; do not use a topology or manually constructed selected-test handoff as a regression.
- [x] Correct `src/Hexalith.Platform.Composition/PlatformDaprDiagnostics.cs` and only necessary existing helpers so console subscription and completion use the same stable allocated public instance identity, including allocation after early lifecycle registration. Given an owned native resource, when its public instance identity becomes available, then capture follows the producer's actual key while retaining backlog/live output, attributable metadata, foreign-resource exclusion, 0700/0600 permissions, redaction, bounded tails and honest cancellation/failure/terminal-unavailability markers. Keep public Aspire APIs compatible with installed 4.35.2; no reflection/internal API in production, sidecar wrapper, new runner or lifetime/retry/security change.
- [x] Run the new allocated-ID case and existing focused public capture regressions in source/Debug, retaining exact commands, red/green results and source/binary bindings in a fresh private sibling of `READY`. Verify only affected inputs; record any broad owning-project blocker separately from the supported focused fallback. Reuse unchanged EventStore 3.127.0, Server assertion/correction, 4.35.2 tool, native Dapr 1.18.1 and PostgreSQL 18.6 proof; do not weaken expectations to match the implementation.
- [x] Adopt only the correction into a fresh physical copy of the prepared candidate, preserving genuine Platform `7021c41bea55bd6c690ba96082cf3dcfc95c9fca` and Builds `007bb9bc2806a0ead02d4831555bf2134a38d256` authority. Run supported mapping and actual native offline model build/binding for the affected capture sources, then update this same spec/report with one concrete replacement plan for root's single ordinary review. Preserve all real 125/125, time/expiry/purge/newer-record, capture-admission, security, resource and stopping obligations. Use current UTC within the unchanged latest start `2026-10-25T10:27:22Z` / outer end `2026-10-25T14:42:22Z`. A proposed new one-launch/zero-retry, 14400s execution (600s included startup) and separate 900s stopping budget needs one new operational authorization; unused time from the withdrawn run grants no restart or budget reset. Overall Story 27.4, retention, full qualification, Production and A41 remain open.

#### Allocated-console correction result — 2026-10-23; reviewed

Owning Platform now binds console subscription and completion to the same validated public allocated instance ID, retains a separate line cursor per stream, and uses that instance for final snapshot lookup. The final public-service regression reproduces the missing allocated backlog against pre-fix sources (**1 expected failure**) and verifies backlog/live output, foreign exclusion, exact drain and terminal/exit preservation after correction. Existing fixture setup now publishes the initial native allocation notification; earlier assertions remain intact. Installed **4.35.2** and ordinary owning source/Debug lanes each pass **9/9**; the ordinary test-project build passes with zero warnings/errors. Retained forced-old-tool and corrected fixture/constant failures remain separately classified.

Fresh physical **`FIX=/home/administrator/.local/state/hexalith/memories/access-telemetry/repair-spec14-allocated-console-20261023-beps5_uj`** adopts only the two capture sources and existing test class, preserving genuine Platform **`7021c41bea55bd6c690ba96082cf3dcfc95c9fca`** / Builds **`007bb9bc2806a0ead02d4831555bf2134a38d256`** authority. Supported native offline build/binding passes; all five capture/registration sources bind, native EventStore stays **3.127.0**, and **305/307** selected inputs remain unchanged. The withdrawn `READY` candidate/evidence and native marker are preserved. No other dependency, lifetime/retry/security or topology behavior changes.

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#offline-allocated-console-correction--2026-10-23-reviewed) retains exact red/green commands, owning/installed/native DLL/PDB/source proof and the [concrete replacement plan](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-console-replacement-plan--awaiting-new-authorization). Proposed start **2026-10-23T18:45:00Z–2026-10-25T10:27:22Z**, feasible at **18:35:48Z**; unchanged **one launch / zero retries**, **14400s execution / 600s included startup / separate cumulative 900s stopping**, all-four-sidecar pre-wait admission and **2026-10-25T14:42:22Z** outer end. Root ordinary review is complete with no unresolved findings or deferred work; all four offline correction/preparation tasks are complete. The reviewed plan awaits one new operational authorization; previous unused time grants no restart or reset. No launch, staging, commit, push or branch occurred. Story 27.4, retention, historical exit cause, full qualification, Production and A41 remain open.

### Tasks & Acceptance — adopt EventStore 3.127.0 into the prepared candidate (complete)

Continue the already approved repository preparation after the owner reports the changes pushed. Preserve the remaining Builds catalog edit selecting 3.127.0; do not stage, commit, push, branch, change another dependency or launch/restart a topology. Overall Story 27.4 and A41 remain open. The previous native-capture proposal is historical until this affected-input adoption completes.

- [x] In a fresh private sibling of `DIAG=/home/administrator/.local/state/hexalith/memories/access-telemetry/diagnose-spec14-native-capture-20261023-7wlh50dh`, reuse its physical `compatible-platform` candidate, supported 4.35.2 tool/configuration, compatible Platform capture correction and existing Memories retention assertions. Adopt only affected EventStore 3.127.0 source/catalog inputs from the approved direct release `e1d8b17160202761ab5c9606cafbcf4d1a4b92c3` and current owning Builds catalog, preserving all previous evidence/candidates. Inspect owning guidance/configuration before changes; never load skills under `references/`. Given the updated workspace, when the candidate is prepared, then supported direct mapping and physical project references select these adopted inputs without writing through links to shared repositories.
- [x] Rebuild affected candidate Server and Platform composition outputs in source/Debug, run relevant existing catalog/configuration and public capture regressions, and retain exact commands/results plus DLL/PDB/source and affected-input identity checks in the fresh private directory. Reuse valid unaffected proof; retain failures and distinguish focused fallback results from broad blockers. Given the candidate, when builds and relevant checks finish, then the actual proposed outputs bind the approved EventStore release/catalog and existing capture correction with unchanged tool 4.35.2, native Dapr 1.18.1 and PostgreSQL 18.6. Do not run the long retention test or any real topology as a regression.
- [x] Update this existing spec and `tests/27-4-retention-verification-evidence.md` with one concrete replacement run plan: resolved cwd, evidence/state paths, actual input/artifact identities, exact native command, valid absolute start/end window, unchanged resource/assertion/retry bounds and exact-run stopping/disposition. Preserve the 14400s execution (600s included startup), separate cumulative 900s stopping and existing 2026-10-25T14:42:22Z outer end; use the actual current UTC time for a feasible window and identify an expired window explicitly. Given successful preparation, when the root completes one ordinary review, then the owner can authorize this complete plan once; preparation itself grants no launch/restart authority. Include proof of all-four-sidecar capture and loaded-input binding before the long wait in the admission plan.

#### Authorized compatible catalog commits — 2026-10-23 (current continuation)

The owner replied **“yes”** to creating the compatible Builds catalog commit and corresponding Platform pin commit. This supersedes the staging/commit prohibition above only for these two local commits and their necessary isolated checkout preparation. Apply the checked `builds-eventstore-only.patch` against genuine Builds `66b9136a0b223925e51177a51eb48852e2f12787`, then commit only the corresponding `references/Hexalith.Builds` gitlink change against compatible Platform `261779bfa862a40a8db648cfe3f7c2619704c2ad`. Use fresh independent private repository copies; preserve current owning repositories, prior candidates, branch/index state and unrelated versions/security entries. Validate each Conventional Commit message with commitlint before and after committing; do not bypass hooks or checks. No push or other remote Git operation is authorized.

Continue the three adoption tasks above using the newly committed compatible catalog authority in a fresh physical candidate based on retained `ADOPT`. Reuse unaffected proof, supported 4.35.2 and the existing capture/assertion sources; run affected supported mapping/native model and DLL/PDB/source binding checks, then prepare and review one ready concrete replacement plan in the existing report. Preserve all execution, security, retry/resource and absolute window bounds. This approval authorizes commits and offline preparation only; no topology launch/restart, retention execution, Production or A41 credit is granted.

#### Authorized live execution — 2026-10-23 (current)

The owner replied **“I approve”** to the complete reviewed replacement plan in `READY=/home/administrator/.local/state/hexalith/memories/access-telemetry/adopt-spec14-compatible31270-20261023-l4em38o7`. Execute its exact supported native `functional-retention` command once, after its once-before-launch capacity/isolation, input/output binding and freshness checks. Approval covers setup, the two retained capture scripts, the real test, ordinary exact-run stopping/disposition, and authentic evidence/report updates. No further confirmation is required for unchanged approved steps or passing results.

Preserve **one launch, zero startup retries, no automatic restart**, **14400s execution including 600s startup**, separate cumulative **900s stopping/capture/disposal**, start window **2026-10-23T17:35:00Z–2026-10-25T10:27:22Z** and **2026-10-25T14:42:22Z** outer end. Anchor actual UTC/monotonic execution budget to this launch without resetting it. Use supported Platform lifecycle commands, bind actual generated/loaded inputs and all four sidecars' real console/PID/state evidence before the long wait, retain authentic native results/failures before disposal, and verify exact-run removal. Do not create a new runner/handoff, change the approved assertions/security/resources/dependencies, rebuild locked outputs, retry/restart or dispose of prior retained resources. Record a failed admission or runtime result honestly; do not infer additional launch authority. Local functional completion needs passing native TRX/observations plus actual successful Platform terminal/disposition. Overall Story 27.4, full qualification, Production and A41 remain separate/open.

#### Authorized live result — 2026-10-23; admission failed, withdrawn

The approved one launch **`97f7d0542335ba34c85f5a3b4e868577`** ran **18:10:23.552340Z–18:13:44.342673Z**. Capacity/isolation/frozen-input admission passed; all **15 resources** became healthy and cohort A accounted for **125/125** with zero rejected/dropped/conflicted. Actual native model and EventStore **3.127.0** binding passed. Required real console output never appeared for any of the four sidecars, so complete pre-wait admission failed and the run was intentionally withdrawn through supported stopping. The native test had entered its existing wait; there is no B accounting, native TRX or passing observations. Actual native outcome is **130 / HXC130**, with **HXT002** missing/uninspectable report; no retention assertion outcome is claimed.

Stopping/capture/disposal was independently verified empty in **168.334162s** from **18:13:34.451283Z / monotonic 217452.968614486**, inside **900s**. Initial `down` returned **3 / HXR028** (`stdin-listener` blocked after stop); same-run supported disposal verification returned **0**. The authentic native record still says **withdrawn / remaining**, empty owned sets and **unverified:false**; no native `removed` marker is invented. All capture groups/children stopped, with four failure/terminal-unavailable receipts. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#authorized-native-run--2026-10-23-admission-failed-withdrawn) retains exact evidence, actual loaded source binding and the read-only diagnosis of early logical console subscriptions versus later allocated instance IDs. That causal interpretation is identified as inference; the historical initiating sidecar exit cause remains unknown. **This launch authorization is consumed; no retry/restart or further launch is authorized.** Story 27.4, local retention, full qualification, Production and A41 remain open.

#### Compatible adoption result — 2026-10-23; offline preparation complete

The authorized private commits are genuine Builds **`007bb9bc2806a0ead02d4831555bf2134a38d256`** (only the family property on `66b9136a0b223925e51177a51eb48852e2f12787`) and Platform **`7021c41bea55bd6c690ba96082cf3dcfc95c9fca`** (only the corresponding gitlink on `261779bfa862a40a8db648cfe3f7c2619704c2ad`). Both messages pass owning pinned commitlint before/after; root reviewed the commit scopes without findings. Fresh physical **`READY=/home/administrator/.local/state/hexalith/memories/access-telemetry/adopt-spec14-compatible31270-20261023-l4em38o7`** preserves retained candidate sources and all **307** assertion/capture inputs. Current owner repositories, branches/indexes, prior candidates and evidence remain unchanged; no remote Git operation occurred.

The actual supported 4.35.2 resolver/native model now binds those identities and **EventStore 3.127.0**; every unrelated catalog version/security exclusion is preserved. Source/Debug builds, **11/11** existing configuration checks and both catalog validators pass. Actual native EventStore DLL/PDB/source binding and all five capture/registration sources match; unaffected **8/8** public capture checks are reused. Exact commands, hashes and limits are in the [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#compatible-eventstore-adoption--2026-10-23-prepared). The earlier native catalog blockers below are resolved for this candidate and retained as historical evidence.

The [replacement plan](../../../evidence/tests/27-4-retention-verification-evidence.md#replacement-run-plan--awaiting-one-operational-authorization) has fresh state/evidence and start window **2026-10-23T17:35:00Z–2026-10-25T10:27:22Z**, feasible at **2026-10-23T17:26:24Z**. **One launch / zero retries**, **14400s execution / 600s included startup / separate cumulative 900s stopping**, all-four-sidecar capture and actual loaded-input admission, unchanged assertions/resources/security, exact-run disposal and **2026-10-25T14:42:22Z** outer end remain explicit. Root ordinary review of the final candidate/plan is complete with no unresolved findings or deferred work; all three preparation tasks are complete. The ready plan awaits its single operational authorization. No topology or retention test was launched. Story 27.4, initiating sidecar cause, full qualification, Production and A41 remain open.

#### EventStore candidate adoption result — 2026-10-23; blocked

A fresh physical candidate is retained at `ADOPT=/home/administrator/.local/state/hexalith/memories/access-telemetry/prepare-spec14-eventstore31270-20261023-fz54y5zo`. Approved release source/catalog adoption, mapped Server and compatible composition Debug builds, **11/11** ordinary package/configuration checks, **8/8** public capture checks, catalog validators and DLL/PDB/source checks succeeded. The existing **307** assertion/capture inputs are unchanged; prior candidates/evidence remain preserved.

**Native admission is not satisfied.** Installed 4.35.2's actual public model-build API succeeded offline but materialized the candidate Platform identity's Builds **`66b9136a0b223925e51177a51eb48852e2f12787`** catalog: EventStore **3.126.1**, also observed in the native-built assemblies. Working-catalog 3.127.0 outputs cannot stand in for those native outputs. The concurrent owner push committed owning Builds **`58cebcca755eb80b678a1d2870e3779ea7eb5349`** with 3.127.0; current Platform **`858d02c05eb837a4ee85c5215430201f117dc24d`** still pins a 3.126.1 catalog. A matching approved compatible Platform catalog pin remains required; no Git identity or check was bypassed.

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#eventstore-candidate-adoption--2026-10-23-blocked-by-native-catalog-pin) records exact checks, retained failures and the concrete **conditional** replacement plan. Its feasible window is **2026-10-23T15:30:00Z–2026-10-25T10:27:22Z**, with unchanged **14400s / 600s included startup / separate cumulative 900s stopping** and **2026-10-25T14:42:22Z** outer end. The plan is **not ready for operational authorization**. The unchecked acceptance tasks remain incomplete until the native path binds the approved catalog and root reviews a ready plan. No topology was launched/restarted; no staging, commits, pushes, branches or shared source changes were performed by this preparation. Story 27.4, initiating sidecar cause, full qualification, Production and A41 remain open.

#### Compatible-catalog recheck — 2026-10-23; still blocked

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#compatible-catalog-recheck--2026-10-23-blocked) records owning Platform **`ae932d038a03846e1349fc550a3ae1a3a5d14ab0`** and its genuine Builds **`8c9caa77feb85a2dce03153519d81684128890a6`** pin. That catalog contains EventStore 3.127.0 but also changes the retained Aspire **13.6.1 → 13.6.3** hosting inputs and other dependencies outside this EventStore-only adoption. No compatible EventStore-only committed catalog was found in the inspected local history. Earlier `230a26f` removes required source/security entries; it is not a substitute.

Private **`/home/administrator/.local/state/hexalith/memories/access-telemetry/unblock-spec14-eventstore31270-20261023-m_0si23g/builds-eventstore-only.patch`** makes the minimal catalog correction against `66b9136` concrete; patch applicability and both existing catalog validators pass. Reopening requires an approved genuine Builds commit carrying that correction and a genuine compatible Platform gitlink selecting it, followed by affected-input adoption/native binding and root review of the ready plan. Existing candidate/evidence, unaffected passing proof and the conditional plan are preserved. At **2026-10-23T17:13:47Z** its absolute window remains feasible; all execution/stopping bounds remain unchanged. The tasks stay unchecked. No unrelated dependency, Platform/Builds source, Git index/ref or topology was changed; no launch/restart is authorized. Story 27.4 and A41 remain open.

### Owner-directed EventStore update — 2026-10-23

The owner's later **“update to latest eventstore version”** authorizes EventStore **3.127.0**, superseding the prior no-dependency-update constraint for this dependency only. Memories' direct EventStore source now selects stable release **`e1d8b17160202761ab5c9606cafbcf4d1a4b92c3`**; the owning Builds central family pin and existing catalog/restore regression use **3.127.0**. Server, test-project and source AppHost Debug builds pass with zero warnings/errors; existing dependency/security configuration checks pass **11/11**, and both central catalog validators pass. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#owner-directed-eventstore-update--2026-10-23) retains exact checks and limitations.

The earlier private native-capture run proposal remains unexecuted and predates this workspace update; affected EventStore source/catalog outputs still require adoption/rebuild/binding before proposing a 3.127.0 run. Reuse unaffected preparation. No launch/restart is authorized, and all earlier permissions remain consumed. Platform tool **4.35.2**, native Dapr **1.18.1**, PostgreSQL **18.6**, source/Debug, real timing, assertions and resource limits remain fixed. Historical evidence and user changes are preserved; no staging, commits or pushes. The initiating sidecar exit cause, full qualification, Production admission and A41 remain open.

### Sidecar-loss continuation — 2026-10-23 (active)

Resume run `7448fa8d180acc30f866d87a3612e667` from the unchanged private evidence at `/home/administrator/.local/state/hexalith/memories/access-telemetry/prepare-spec14-transport-20261023-6yl941ny`. Diagnose the actual executed binary/source provenance before changing behavior. Readiness and retained listeners show resource names ending `-dapr-cli` ran native `daprd`; installed AppHost is `/home/administrator/.nuget/packages/hexalith.builds.module.cli/4.35.2/tools/net10.0/any/g4-host/Hexalith.Builds.Module.AppHost.dll`. The private Platform composition uses a compatible older source snapshot, not current shared HEAD. One-hour coincidence alone establishes no initiating cause.

#### Tasks & Acceptance (sidecar-loss continuation)

- [x] Trace actual installed AppHost/Tooling, private composed Platform DLL/PDB/source, native Dapr and retained container/configuration evidence. Save bounded, secret-free provenance and findings in a fresh sibling diagnostic directory; do not modify historical evidence. Given the failed run, when provenance is inspected, then distinguish executed inputs from merely current source and distinguish facts from hypotheses.
- [x] Establish an initiating exit cause before any lifetime/retry/security behavior fix. If retained evidence cannot establish it, fix supported native sidecar console-log and resource-state/exit capture in the owning `/home/administrator/projects/hexalith/platform` repository (or Builds only if necessary), using public Aspire resource logging/notification APIs compatible with installed 4.35.2; do not wrap sidecars or add another runner. Capture private bounded logs and attributable PID/exit metadata without dumping environment, arguments or secrets; disclose unavailable exit reason explicitly rather than inferring one. Relevant code: `src/Hexalith.Platform.Composition/PlatformAppModel.cs`, `PlatformDaprEndpointSubscriber.cs`, existing composition tests, and Builds' `src/hosts/Hexalith.Builds.Module.AppHost/AppHostRunner.cs`. Given missing native evidence, when an actual sidecar logs/exits, then evidence survives stopping and identifies its resource and reported exit data. Tests must exercise the actual public log/notification path, private file permissions, bounded capture, disposal/cancellation and secret exclusion. No real topology launch/restart is authorized for regressions.
- [x] Run focused Debug regressions and record exact commands, results, warnings and limitations in the current report. Preserve shared dirty files and existing resource limits. Read owning repository guidance/configuration first. No staging, commits, pushes, branches or dependency version changes; no skills under `references/`.
- [x] Root completes one ordinary review and prepares a fresh concrete run plan in this existing spec/report before requesting its single operational authorization. Preserve supported Platform tool 4.35.2, Dapr 1.18.1, PostgreSQL 18.6, source/Debug, real timing, current retries and all retention assertions. Reuse prior unaffected preparation and recheck only affected actual inputs; preserve prior evidence/source. Old authorizations are consumed: do not launch/restart. Full qualification, Production admission and A41 stay separate/open.

#### Capture correction and verification

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#sidecar-loss-diagnosis-and-capture-correction--2026-10-23) records executed installed tool/PDB/release-source provenance, actual runtime composition/PDB sources and verified native Dapr identity. The initiating exit cause remains unknown; no lifetime or retry change was made. Platform owns a supported public-API console/state/PID/exit collector with bounded private tails and explicit unavailable exit reason, failure and truncation markers. Focused direct public-service tests pass **8/8**; the compatible source/Debug model build passes with zero warnings/errors. The broad owning test-project build remains separately blocked by pre-existing EventStore `CS0234`; exact command/result and initial failed checks remain in the report.

The report's [fresh concrete native-capture plan](../../../evidence/tests/27-4-retention-verification-evidence.md#fresh-native-capture-run-plan--awaiting-one-operational-authorization) uses the unchanged 4.35.2 / 1.18.1 / 18.6 source/Debug stack, existing real timing/assertions, resource limits and one-launch/zero-retry bounds. Start window **2026-10-23T12:15:00Z–2026-10-25T10:27:22Z**, outer end **2026-10-25T14:42:22Z**; **14400s execution / 600s included startup / cumulative separate 900s stopping**. All prior permissions remain consumed. One ordinary review is complete; its two verified findings are fixed and no finding is deferred. Public producers stop before native cleanup, so receipts explicitly disclose unavailable terminal evidence instead of claiming complete shutdown capture. No new topology has been launched. Overall Spec 14 / Story 27.4 remains **in progress**, and full qualification, Production admission and A41 stay separate/open.

### Diagnostic live result — 2026-10-23; failed, disposal verified

The owner approved the complete prepared plan with **“I approve”**. One invocation ran **09:18:03.098695Z–10:19:11.191117Z**, native run `7448fa8d180acc30f866d87a3612e667`, returning **exit 4 / HXT006** at the first pre-expiry strong read. All 15 resources reached readiness and both cohorts accounted for 125/125, with no rejected/dropped/conflicted records. The actual correction was loaded, and 303 selected inputs / 201 output files remained unchanged. The trace observes sidecar launchers disappearing at **10:18:31–35Z**, followed by 48 connection refusals in the unchanged bounded read batch; the initiating sidecar exit cause remains unresolved. Native TRX reports one failed test and no passing observations file exists. Retention, expiry/purge and final canonical B preservation remain unproved.

Supported exact-run disposal returned exit 0 and was verified **removed / empty / unverified:false** at **10:23:39.855987Z**, with all captures/children stopped. Conservatively charging from the earliest observed sidecar disappearance, stopping/capture/disposal took **308.377546s**, within 900s. No restart or retry occurred; this launch permission is consumed. The [single current report](../../../evidence/tests/27-4-retention-verification-evidence.md#diagnostic-live-run--2026-10-23-failed-disposal-verified) retains actual commands, native evidence, availability timeline, limitations and disposition. Platform/Builds owns the remaining sidecar-lifetime/log-access diagnosis; full qualification, Production and A41 remain separate/open.

### Prepared diagnostic run — 2026-10-23

The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#prepared-diagnostic-run--2026-10-23-historical-snapshot) contains the complete fresh plan: isolated source/configuration, supported 4.35.2, source/Debug, unchanged immutable images and retention assertions, fresh state/evidence, one launch with zero startup retries, admission and exact-run disposition. Proposed start window **2026-10-23T09:15:00Z–2026-10-25T10:27:22Z** retains the **14400s execution / 600s startup / separate cumulative 900s stopping** limits and **2026-10-25T14:42:22Z** outer end. At preparation no run was launched or authorized; this proposal snapshot is superseded by the actual approved result above.

The previous transport cause remains unknown. A bounded private diagnostic now retains fixed transport category/phase, attempt/ordinal and UTC/elapsed time, excluding keys, URLs, credentials, exception text and bodies; retry/security/acceptance behavior is unchanged. The fresh Debug build also demonstrated a submodule-guard gap, repaired in Memories by recognizing the genuine enclosing Platform root while retaining `CheckSubmodules` and missing-root refusal. Selected checks pass **49/49**, isolated diagnostics **19/19**, source/archive guards **4/4**, and both isolated builds pass with no warnings/errors. Input identities, supported mapping, binary/source binding and exact commands are in the current report. Earlier failed evidence and consumed permissions remain preserved. Functional retention, full qualification, Production credit and A41 remain open; the prepared plan needs one fresh operational decision.

### Corrected-queue live result — 2026-10-22

The owner approved the complete prepared plan. Its one invocation ran **19:52:29.939073Z–20:53:32.663803Z**, native run **`7323f05526580a313a045fc305def117`**. All 15 resources reached readiness. The actual loaded Server DLL/PDB binds to the three corrected source checksums; all 16 loaded DLLs remained unchanged at failure. Both cohorts reported exact **125/125** accounting with zero rejected/dropped/conflicted.

The native test failed **`functional-selected-state-read-transport-exhausted`**, CLI **4 / HXT006**, at A's first pre-expiry strong read. Expiry/purge, full one-hour retention and final newer-record preservation remain unproved; no passing observations file exists and the underlying transport cause is not established. Supported exact-run disposal returned exit 0. At **20:55:22.938586Z**, actual terminal was `removed`, ownership and fresh exact-run Docker scan were empty, `unverified: false`, and capture processes/children were stopped. Total stopping/capture/disposal was **110.650687s**, within the cumulative 900s allowance. No retry or restart occurred; this launch permission is consumed. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-queue-live-run--2026-10-22-failed-disposal-verified) retains commands, native TRX, binary proof, accounting, logs and disposition. Full qualification, Production credit and A41 remain separate/open.

### Prepared corrected-queue run — 2026-10-22

Preparation from `93307043953a02e3629488785cbedcec2ff888ac` is complete in the [single current report](../../../evidence/tests/27-4-retention-verification-evidence.md#prepared-corrected-queue-run--2026-10-22-historical-snapshot). The selected isolated Memories checkout contains the three exact production correction files; its Debug Server DLL/PDB was checked against all three source checksums. The private Platform composition source reuses the previously ready 4.35.2-compatible revision; its model build passes. Shared concurrent edits remain untouched. Two duplicate package declarations were corrected only in the private copy, with both versions unchanged. Existing runner, diagnostics, 125/125 cohorts, one-hour retention and expiry/purge/newer-record checks are preserved. Per-run loaded binaries still require the recorded startup binding because Platform generates them only during launch.

**Historical preparation snapshot; the approved execution and consumed permission are recorded above.** The proposed fresh start window is **2026-10-22T18:20:00Z–20:00:00Z**, with one launch, zero startup/automatic retries, 14400s execution including 600s startup, and separate cumulative 900s cleanup. Absolute latest execution/cleanup is **2026-10-23T00:00:00Z / 00:15:00Z**. Approval of this complete plan would grant a new budget; the earlier continuation's permissions and deadline are not reused or reset. The report contains exact command, fresh paths, actual binary proof, resource limits, admission and disposal. Local functional, full qualification and A41 statuses remain open.

### Offline reliable-admission correction — 2026-10-22

The owner-approved [focused correction](../../../archive-v6/build-records/spec-27-4-reliable-telemetry-admission.md) separates concurrent producer admission from consumer-owned pending delivery, retains atomic record/byte reservations through acknowledgement or expiry, and removes consumer-gate acquisition from logger metric reads. Worker drain passes are serialized, and qualification accounting is registered before a record is published. Marker ownership covers accepted reservations before publication and is capped for heartbeat reporting; transfer preserves head visibility, and ordinary logging omits the qualification callback. The [current report](../../../evidence/tests/27-4-retention-verification-evidence.md#offline-reliable-admission-correction--2026-10-22) records exact commands and limits: Debug build passed with no warnings/errors; the final combined run passed **73/73** (44 checkpoint and 29 qualification cases), with zero errors, failures or skips. All review findings were resolved; none was deferred. The report preserves the earlier corrected fixture failures and final verification. Barrier-controlled fixed-workload coverage verifies **125/125 expected IDs**, retained canonical-byte size bounds and exact segment accounting, with acknowledgement complete before the last producer barrier is released. Direct drain overlap is tested; shutdown's reuse of that method is source-inspected, without a hosted shutdown-overlap claim. Payload bodies are not independently compared. The unchanged accounting diagnostic regressions passed **3/3** in final verification. Memories projects are source-built; existing unconditional external package references remain despite the source-reference flag and no fully external-source build is claimed.

These are offline correction results. The prior 124/125 live cause remains unproved, retention remains unproved, and the functional/full-qualification completion states above are unchanged. The existing live test, one-hour retention, 125/125 acceptance, diagnostic capture, native evidence, expiry/purge/newer-record assertions and Platform terminal/disposition requirements remain the execution contract. No further launch is authorized; any new run requires fresh authorization under this contract. No Production or A41 credit follows from this correction.

### Current resumption — 2026-10-22

The owner approved the prepared plan on 2026-10-22; its one launch `2397010f0d8da3011f1c7a1ead881586` failed during startup (HXR025; Dapr Sentry exited with code 1) and was removed/verified empty. The current report records that outcome. The previous operational budget ended at 2026-10-21T20:13:22.9004007Z. On 2026-10-22 the owner authorized this continuation inside the unchanged outer window (ends 2026-10-25T14:42:22Z; latest full-budget start 10:27:22Z) and existing resource limits:

- Diagnose and fix that demonstrated startup failure, then run the existing `functional-retention` test.
- Up to two diagnostic startup attempts and one retention-test launch.
- One shared 14400-second execution budget, anchored to the first launch of this continuation. Startup stays bounded to 600 seconds per attempt and remains inside that shared budget.
- 900 seconds cumulative cleanup. Capture actual resource logs and failure details before cleanup.
- Proceed within these bounds without further confirmation. No automatic restarts and no budget resets.
- Reuse existing preparation and relevant input identities. Preserve source/Debug mode, Platform tool 4.35.2, immutable Dapr 1.18.1 and PostgreSQL 18.6 pins, security checks, user changes, and previously retained resources. Old retained resources stay outside this run's disposal authority.
- Use the container graph only. Do not create a KVM or QEMU guest. The next container admission requires Docker memory and Linux `MemAvailable` of at least 17,179,869,184 bytes (16 GiB), the PostgreSQL container memory cap. Keep the 8 CPU floor and the 20 GiB disk floors. The qualification guest profile stays unused by this run.
- Fix the demonstrated cause in its owning repository and run focused regressions there. Do not modify another repository's unrelated existing fixes.
- Use supported Platform lifecycle commands. Verify removal of each new run's resources.
- Update the single current report with authentic results. Local functional completion stays separate from full qualification and A41 closure.

The earlier transport-edge repair remains historical preparation unless a later diagnosis shows it is the demonstrated cause. Do not restart the preparation ceremony, create another spec, or claim full qualification.

This continuation's once-before-launch check at 2026-10-22T07:32:14.751678Z refused admission. Linux `MemAvailable` was 34,637,570,048 bytes, below the 42,949,672,960-byte floor then in force. The shared 14400-second budget was not anchored. Zero of two diagnostic attempts and the one retention launch were used. No resources were created, and previously retained resources were not disposed. The HXR025 Sentry exit remains unexplained.

Later on 2026-10-22 the owner directed the functional run to stay on containers and lowered that memory prerequisite to 17,179,869,184 bytes (16 GiB), the PostgreSQL container cap. The 07:32:14Z refusal remains the check that ran. The lowered floor applies to the next container admission and does not by itself start a run.

The owner subsequently replied **“I approve”** on 2026-10-22 to using the currently supported Platform **4.35.2** payload for this same container continuation. This narrowly replaces 4.35.1; the target, source/Debug mode, immutable images, security checks, resource floors/limits, two diagnostic startup attempts, one retention launch, shared execution/startup/stopping budgets and outer window remain unchanged. The current report records the installed payload and supported resolver checks. No version pin was changed, and this decision does not claim startup or retention success.

The approved 4.35.2 continuation launched at **2026-10-22T15:08:27.343741Z**, run `8b77763653bf84d6ff2b35c02fffda74`. All 15 resources reached readiness; the native test failed `functional-selected-mapping-hash` before cohorts. Supported disposal completed and a fresh exact-run check verified removal/empty resources within 119.959932 seconds of terminal completion. The authentic mapping proves a Python/.NET JSON escaping mismatch; the narrow Memories repair and offline regressions are recorded in the current report. **The one retention launch is consumed; zero diagnostic-only attempts were used.** No additional native-test retry is authorized by the tool substitution. A fresh command is prepared in the report for an explicit additional-launch decision, preserving the shared **19:08:27.343741Z** execution deadline and **780.040068 seconds** cumulative cleanup remaining. No budget reset or full qualification credit is inferred.

The owner then replied **“approve”** for exactly one additional retention launch with the reviewed mapping repair, unchanged container/security/resource bounds, original **2026-10-22T19:08:27.343741Z** execution deadline, latest complete-observation start **17:43:26.343741Z**, and **780.040068 seconds** cumulative cleanup remaining. This is explicit authorization for that prepared additional command only; it grants no automatic restart or budget reset. Runtime inputs must be preserved before supported cleanup.

That one additional launch executed at **15:52:57.859407Z**, run `42f30245ad0e0cbf77e3ec400ad4e74e`, and reached all-resource readiness with the mapping repair accepted. It failed `functional-accounting-loss`; a later read-only PostgreSQL snapshot observed 124/125 A rows, ordinal 30 absent. The returned counters were not retained, so rejection/drop/incomplete accounting/durable loss and the cause remain unresolved. Generated runtime inputs and actual logs were captured before supported disposal; fresh verification at **15:57:27.053258Z** established `removed`/empty. Cumulative cleanup charge is **282.870915 seconds**, leaving **617.129085 seconds**. A narrow owner-private bounded accounting observation now precedes validation; all original assertions remain, and **43/43** selected offline regressions pass. **Both authorized retention launches are consumed; zero diagnostic-only attempts were used. No further launch is authorized or prepared.** The original shared **19:08:27.343741Z** deadline is unchanged. Functional completion and full qualification/A41 remain open; the current report retains actual evidence and its limits.

### Historical Context Classification

| Prior work | Classification | Permitted use |
| :--- | :--- | :--- |
| Accumulated Spec 14 preparation/review loops | anti-template | Removed; do not reproduce their execution shape. |
| Existing selected Platform retention consumer | current-narrow-pattern | Reuse the registered test and real two-cohort assertions. |
| Earlier approvals and failed runs | historical-reference-only | Use the retained-resource summary; do not revive consumed permissions. |

### Slice Proof

One measurable local retention outcome; full qualification remains separately tracked above. No new story number, runner, environment framework or gate packet is needed.

### Epic AC Verification

The compact command/verdict table in the [approved correction](../../../sprint-change-proposal-2026-10-21.md#verification) records pre-run verification as of 2026-10-21. The [2026-10-25 WINDOW result](../../../evidence/tests/27-4-retention-verification-evidence.md#corrected-window-execution--2026-10-25-local-functional-retention-passed-cleanup-verified) subsequently establishes local functional retention and verified disposal. Full-profile qualification, Production admission and A41 remain open under the separate campaign requirements above.

### spec-27-4-reliable-telemetry-admission.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-reliable-telemetry-admission.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 27.4 combines functional testing with a qualification campaign. Its last run stopped at 124/125 rows. Independently, the queue rejects records when its consumer holds a lock despite spare capacity; a unit test requires this behavior. The live failure's cause remains unproved.

**Approach:** Fix admission, verify concurrent delivery in fast tests, then reuse the existing retention scenario. Spec 14 remains the execution contract.

## Boundaries & Constraints

**Always:** Preserve record/byte bounds, FIFO acknowledgement, retry accounting, expiry removal, nonblocking admission, business-request isolation and tenant/privacy checks. Use the current result report.

**Never:** Drop on consumer contention, wait for backend I/O/capacity in logging, retry-until-pass, lower 125/125 acceptance, shorten retention, replace Dapr/Platform or add a runner. No live launch, dependency update or Production/A41 completion is authorized.

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/BoundedAccessTelemetryQueue.cs` — `TryEnqueue` conflates lock contention with capacity exhaustion. Consumer scans and queue-property reads share that lock.
- `src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/AccessTelemetryDeliveryWorker.cs` — owns expiry, batch delivery, retry and acknowledgement; preserve these semantics.
- `src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/AccessTelemetryLifecycleLogger.cs` — admission/drop accounting and queue metrics; successful admission currently reads locking properties.
- `tests/Hexalith.Memories.Server.Tests/Telemetry/AccessTelemetryLifecycle/AccessTelemetryDeliveryCheckpointTests.cs` — existing capacity and delivery tests; replace the test requiring contention rejection.
- `tests/Hexalith.Memories.Server.Tests/Telemetry/AccessTelemetryLifecycle/AccessTelemetryQualificationWorkloadTests.cs` — existing fixed-workload accounting coverage.
- `tools/access_telemetry_functional_retention.py` — existing first-cohort accounting/readback precedes the long wait; reuse unchanged acceptance and diagnostic capture.

## Tasks & Acceptance

**Execution:**
- [x] Queue and delivery worker paths above — use standard producer/consumer concurrency primitives, with one consumer owning pending delivery; retain both capacity bounds through acknowledgement. Choose the smallest implementation that satisfies the existing public-internal contract; no general queue framework.
- [x] Logger path above — ensure metric reads do not restore the consumer-lock dependency; preserve bounded counters and privacy.
- [x] Both test paths above — cover admission during consumer activity, simultaneous producers near both bounds, retry/partial acknowledgement, expiry and exact fixed-workload accounting. Use synchronization barriers rather than timing luck.
- [x] `spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md` and `tests/27-4-retention-verification-evidence.md` in this directory — record the correction and focused results. Live results belong only after a newly authorized run under the existing contract.

**Acceptance Criteria:**
- Given remaining capacity and a paused consumer, when another thread submits a valid record, then admission succeeds and returns before the consumer resumes.
- Given concurrent producers and pending retries, when capacity is exhausted or records are acknowledged/expired, then neither bound is exceeded and every removal is counted exactly once.
- Given 125 valid records and an available successful delivery dependency, when producer and worker overlap, then all 125 are enqueued and persisted without rejection/drop.
- Given only offline passing tests, when results are reported, then retention remains unproved; the full live finish requires existing native evidence, expiry/purge/newer-record assertions and verified Platform disposition.

## Implementation Notes

2026-10-22: Owner approved and continued this focused correction. Preserve the frozen intent. No live launch is authorized, so the repository's usual Aspire startup baseline is outside this scope; use focused offline tests. Initial worktree contains only this draft. HEAD has advanced to `8b9f27e6b23e6831b6645feda4478185eb914e29`; its six submodule pointer changes since the preserved baseline are pre-existing and excluded from this correction. Parent Story 27.4 and Epic 27 are already in progress; do not advance their status for this supporting correction.

2026-10-22 implementation: ConcurrentQueue handoff and consumer-owned pending FIFO retain atomic record/byte reservations. Producer metrics read snapshots; worker drain passes serialize; qualification admission accounting precedes publication. All four tasks and offline acceptance criteria verified against the full diff. The paused-consumer, capacity, retry/partial acknowledgement/expiry and 125-record overlap tests passed. No I/O matrix is present. [Current results](../../../evidence/tests/27-4-retention-verification-evidence.md#offline-reliable-admission-correction--2026-10-22) contain exact commands: Debug build 0 warnings/errors; two xUnit classes 68/68; accounting diagnostics 3/3. External Hexalith package references remain despite the source-reference flag; no dependency changes were made. Live retention remains unproved.

## Verification

Investigation reproduced the mechanism using actual queue source in a temporary harness, with stub record serialization/types: `dotnet run --project /tmp/story27-4-queue-contention-5doijof2/QueueContention.csproj --configuration Release` exited 0. Admission returned `false/QueueFull` at 1/8192 records and 100/67108864 bytes while a scan held the gate; it succeeded after release. This is not a full Server integration test or proof of the earlier run's cause.

Existing diagnostic regression command: `python3 -B -m unittest discover -s tests/tooling/access_telemetry_functional_retention -p 'test_selected_active_sequence.py' -k accounting -v` — 3/3 passed during investigation.

Build the Server test project in Debug with source references; execute the two named classes through its xUnit assembly and record exact commands/results. The unchanged live test needs fresh authorization: previous launches are consumed.

Proposed planning change: functional delivery gets its own completion status; the existing full-qualification checklist retains the separate campaign and A41 obligations. No status change is adopted here.

## Review Triage Log

| Finding | Verdict | Evidence and disposition |
| --- | --- | --- |
| B1: marker counts omit unpublished reservations | medium | Admission reserves capacity and records qualification ownership before publication, but CountByMarkerKey sees only incoming/pending records. Heartbeat drain reporting must remain conservative during this demonstrated state. Patch internal marker reservation accounting; preserve nonblocking producer behavior. |
| B2: oldest-head gap during incoming transfer | low | CollectIncoming removes the incoming head before publishing the pending snapshot; concurrent metrics can briefly report no/younger work. Directly preserve head visibility across transfer and recheck it in the reader. |
| B3: admission racing capacity release lacks coverage | medium | Current capacity tests finish admission before releasing entries; add a barrier-controlled varying-size admission/removal regression with exact final accounting. |
| B4: callback failure rollback lacks coverage | low | The new catch releases reservations but is untested. Cover a throwing callback and restored capacity/marker ownership. The sole production callback performs internal accounting; no general callback transaction framework is needed. |
| B5: drain cancellation lacks coverage | medium | Same gate-cancellation gap as V1; additionally verify active cancellation preserves unacknowledged reservations and permits a later drain. Patch focused tests. |
| B6: actual hosted shutdown overlap is not exercised | low | StopAsync calls the serialized method, but the added regression directly invokes two drains. Narrow the verification claim to exercised overlap and describe shutdown reuse as source inspection. |
| B7: exact payload comparison is overstated | low | The substitute retains canonical bytes and tests their size plus record IDs, not independently expected body equality. Correct report wording rather than add unrelated payload-contract tests. |
| B8: ordinary logging allocates qualification callback | low | Capturing lambda is currently unconditional even when accounting is absent. Pass null for ordinary logging; a direct local correction. |
| E1: fake-time acknowledgement timer registration race | medium | RunSegmentAsync publishes Emit before checking accounting/registering its delay; the test's single clock advance can precede timer creation. Complete controlled delivery before allowing emission to return, avoiding this wait entirely. |
| V1: cancellation while waiting for drain gate | medium | Verified gap: no current test cancels a waiter while another delivery holds the semaphore. Add the proposed controlled cancellation test; shared correction with B5. |
| V2: acknowledged head timestamp advancement | medium | Current partial-ack records have equal times and only count assertions. Use distinct timestamps and verify head/age after partial and final acknowledgement. |

All findings are bounded patches to implementation, tests or evidence wording; none changes the approved intent or requires another qualification framework.

2026-10-22 review closure: all eleven findings above were resolved in one bounded patch pass; none was deferred. Marker counts also remain within the heartbeat protocol maximum during simultaneous admission attempts. Final combined verification passed **73/73** (44 checkpoint and 29 qualification cases), with no errors, failures, skips or unrun cases, in **1.701 seconds**; unchanged Python accounting checks passed **3/3** in **0.147 seconds**. Debug build passed with zero warnings/errors. Two earlier checkpoint fixture failures were corrected before this final run. The result report records commands, logs and limits. This focused correction is done; parent Story 27.4, full qualification and A41 remain open.

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-reliable-telemetry-admission.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md`
- `_bmad-output/initiative-memories/evidence/tests/27-4-retention-verification-evidence.md`
- `src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/AccessTelemetryDeliveryWorker.cs`
- `src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/AccessTelemetryLifecycleLogger.cs`
- `src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/BoundedAccessTelemetryQueue.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/AccessTelemetryLifecycle/AccessTelemetryDeliveryCheckpointTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/AccessTelemetryLifecycle/AccessTelemetryQualificationWorkloadTests.cs`

### spec-27-4-hxp020-packaged-child-loader.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-hxp020-packaged-child-loader.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Repair HXP020 in the owning Builds source used by failed run `f482f16095f3027867cec221b0a35220`. Trace actual referenced/resolved assembly paths and identities, make the minimal owning correction, add a regression executing the packaged AppHost `--validate-platform` child, and verify offline. Preserve the failed run, workspace, diagnostics and retained/unverified resource verdict. Update the existing evidence handoff and prepare a concrete separately approved new-run proposal. Do not run functional-retention, start workloads, clean resources, publish packages, upgrade dependencies, attribute this failure to HXW010, close A41 or complete Story 27.4. This bounded blocker repair does not synchronize the parent story/sprint status.

</frozen-after-approval>

## Implementation Notes

- Investigation: the actual owner is `/home/administrator/projects/hexalith/platform/references/Hexalith.Builds`, clean detached HEAD `544fd2e907d62ccdc4b8f24168b8ab5dfcc13eb9`; the Memories reference is a distinct checkout and will not be edited. External Platform has unrelated dirty planning/evidence paths; preserve them.
- Actual model SHA `c50613998a55e69318ba6c877b0400ad9d9af96f44f37f1ad6406adf5a3c5087` references Tooling4.31.2.0, matching root CLI Tooling SHA8285cbea. Packaged AppHost references Tooling1.0.0.0 and carries that lower identity. `Tools/build-g4-tool-packages.ps1` versions only pack, after an unversioned solution build. `RunTopology.ComposePlatform` uses the default assembly context shared with the host.
- Small reversible footprint: propagate the same version properties to restore/build/pack; add an offline packaged-child fixture/gate and hook it before successful inventory. No intent gaps, irreversible operations or dependency changes. Use newly created private artifact directories; never overwrite the failed installation/model/plan.
- Verification: record red old-package child failure and actual host binding; run corrected official local build/pack and packaged-child regression, focused existing validation tests, whitespace and preservation hashes. Local diagnostic packages remain unsigned, unpublished, release-ineligible. Leave source changes uncommitted under the task's preservation scope.
- Private preservation baseline: `/home/administrator/.local/state/hexalith/memories/access-telemetry/loader-fix-20261018/preservation-before.json` hashes63 failed-run files. `evidence-before.md` preserves all original report bytes for append-only comparison.

- Final outcome: the requested version now reaches restore/build/pack; the official builder runs the packaged validation-child regression before inventory. The old package still fails child3/0x80131040; the fixed package and exact retained model pass child0. Five focused xUnit cases and63 artifact scenarios pass; wrapper controls prove consistent version arguments and inventory refusal after loader failure.
- Review corrections isolate fixture MSBuild imports even under the checkout; preserve partial timeout logs/structured failure; bound execution, termination and collection waits to one deadline; add a BeforeStartEvent sentinel; emit receipt success after all assertions. Deliberate one-second timeout refused, retained output and reported incomplete diagnostics/unknown exit rather than fabricating termination. Current fixture regression was rerun after corrections.
- Source remains uncommitted in the actual owning Builds checkout. No Platform source/dependency change, primary Builds gitlink update, workload, functional test, cleanup, publication, A41 edit or story/sprint completion occurred. The root evidence file preserves all original body bytes. New-run proposal is unapproved and expires if its proposed admission window lapses.

## Review Triage Log

| Finding | Verdict and disposition |
| --- | --- |
| Timeout loses logs/receipt | Medium, patched: stream directly to retained log files; finally writes a failed/timed-out receipt. Forced-delay control retains composition stdout and both log files. |
| Unbounded termination/drain waits | Medium, patched: execution reserves collection time, every wait uses the same remaining deadline, asynchronous stream copies accept cancellation. No unbounded WaitForExit/GetResult remains. Timeout reports incomplete diagnostics and unknown exit truthfully. |
| Default output inherits checkout build configuration | High, patched: disable Directory.Build.props/targets and Directory.Packages.props discovery for the fixture; copy only source/project files. In-repository output control passes with cleared feeds. |
| Readiness absence does not prove no startup | Low, patched: fixture subscribes to BeforeStartEvent, writes a sentinel and throws before resource startup; successful validation asserts sentinel absent. Exact-model probe separately retains zero runtime-tool trap calls; no broader live proof is claimed. |
| Wrapper version and loader-refusal controls missing | Medium, patched: existing gate controls now execute a sandbox copy of the real wrapper, capture all four dotnet calls and force post-pack loader refusal. All four artifacts remain, inventory absent, versions equal; lane passes. |
| Receipt outcome and publication-proof expansion | Low for receipt ambiguity, patched: result remains failed until every contract/startup assertion passes, including child-exit0 assertion failures. Publication expansion rejected as unsupported by a reachable bypass: the official wrapper runs the loader gate before either inventory mode and full qualification invokes that wrapper; existing publisher requires immutable clean qualified source. These uncommitted diagnostic artifacts remain release-ineligible. No publisher acceptance is claimed or authorized. |

### spec-27-4-strict-predecessor-consumption.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-strict-predecessor-consumption.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 27.4 consumers still accept an unversioned C1 predecessor with structural gate fields and reviewer labels. That path can report a pass or reach a live launcher without the authenticated P1–P7 interchange selected by the owner. The Platform response requested in issue #57 has not arrived, so an accepting v2 path cannot yet be proved.

**Approach:** Make every 27.4 C1 consumer reject legacy and incomplete v2 authorization before target or other dependency access. Retain historical inspection separately. Wire an accepting v2 path only after its authenticated verifier and approved operational inputs exist; this slice records the refusal boundary and its coverage.

## Boundaries & Constraints

**Always:** Apply one strict authorization boundary to the C2–C4 producer launchers, offline checkpoint, terminal bundle, close-out preflight and CLI input routes. Require `hexalith.access-telemetry.c1.predecessor/v2`, exact retained references, current authority and session status, and the approved P7 time limits for any future acceptance. Keep PG-ONPREM-2 profile and workload hashes, disabled Production writes, pending C1–C6, and open A41.

**Never:** Convert v2 into legacy fields, infer approval from `status: passed`, labels, fixture readers, local paths or issue #57. Do not add an accepting registry/provider stub, run live producers, contact a target, mutate A41, or advance the whole-story sprint status. Do not change the earlier frozen 27.4 handoff.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Legacy | Unversioned `gates` or `successors`, including 25 claimed passes | No authorization or checkpoint pass | Explicit version refusal before dependency access |
| Incomplete v2 | Exact v2 shape without authenticated I3–I5 verdict/current status | No authorization or terminal pass | Explicit unavailable-authority refusal before dependency access |
| Bypass attempt | `--input`, offline/terminal path or freshness opt-out | Same strict result | No downgrade or alternate accepting route |

</frozen-after-approval>

## Code Map

- `tools/verify_access_telemetry_lifecycle.py:2642` — `_validate_predecessor` currently accepts legacy `gates`/`successors`; replace its authorizing use with a shared strict boundary. Its label, hash and optional freshness checks are insufficient for v2 authority.
- `tools/verify_access_telemetry_lifecycle.py:3679`, `:3805`, `:4058` — direct checkpoint validation, offline runner and live producer runner consume C1; reject before target creation/calls.
- `tools/verify_access_telemetry_lifecycle.py:4527`, `:4918` — terminal bundle and close-out preflight assume legacy C1 fields before calling `_validate_predecessor`; route C1 through strict dispatch and preserve bounded artifact accounting.
- `tools/verify-access-telemetry-lifecycle.py:79` — CLI `--input`/`--scenario-input` routes must share the refusal boundary.
- `tools/access_telemetry_c1_interchange.py:1000` — v2 reader is inspection only; its structural result cannot authorize execution.
- `tests/tooling/access_telemetry_lifecycle/test_retention_verification.py` — replace legacy authorization expectations and add zero-dependency-call denial cases; retain independent historical inspection tests.

## Tasks & Acceptance

**Execution:**
- [x] `tools/verify_access_telemetry_lifecycle.py` — introduce strict C1 authorization dispatch and use it in direct, offline, producer, terminal and close-out consumers; refuse legacy and unverifiable v2 before side effects.
- [x] `tools/verify-access-telemetry-lifecycle.py` — ensure both CLI input routes and freshness flags cannot bypass dispatch.
- [x] `tests/tooling/access_telemetry_lifecycle/test_retention_verification.py` — cover all matrix cases, producer dependency sentinels and terminal/preflight denial; update legacy happy-path fixtures to express historical inspection only.
- [x] `_bmad-output/initiative-memories/evidence/tests/27-4-retention-verification-evidence.md` — append an offline refusal receipt; preserve prior packet bytes and C0–C6 verdicts.

**Acceptance Criteria:**
- Given a complete-looking legacy C1 packet, when any 27.4 authorizing consumer reads it, then it refuses before target access and emits no passing checkpoint.
- Given a structurally valid v2 packet without independently verified current authority, when a launcher or close-out guard reads it, then it refuses before dependency access.
- Given any CLI mode or freshness option, when the same unverified packet is supplied, then no mode can downgrade the refusal.

## Implementation Notes

## Spec Change Log

## Review Triage Log

| Finding | Verdict and route | Evidence |
| --- | --- | --- |
| Blind 1: postflight/publish consume a self-hashed preflight without C1 recheck | high; patch | `_authenticate_preflight` validates packet shape and its own digest but never revalidates C1; both close-out continuations call it. A fabricated passing preflight can reach downstream mutation checks despite the new preflight refusal. Fail closed at that shared continuation boundary. |
| Blind 2: producer expects legacy reviewer objects after future v2 acceptance | false; rejected | `_validate_predecessor` always raises for v2 before reviewer extraction in `run_story_27_4_producer_checkpoint`; no current v2 packet reaches that line. Future acceptance needs a separate implementation. |
| Blind 3: terminal loop expects legacy C1 fields after future v2 acceptance | false; rejected | `_validate_terminal_bundle` calls `_validate_predecessor` before entering the later loop, and v2 always refuses, so the claimed current failure path is unreachable. |
| Blind 4: terminal C1 snapshot can change between two reads | false; rejected | The first C1 read always ends in `_validate_predecessor` refusal; the later read does not occur in the present implementation. |
| Blind 5: v2 references lack terminal aggregate accounting | false; rejected | No v2 reference is accepted or traversed; the dispatch refuses before the terminal chain loop. Accounting belongs to the future authenticated accepting path. |
| Blind 6: canonicalized v2 mapping loses original bytes | false; rejected | Canonicalization is used only for structural rejection. No authorization is inferred from those bytes, and every v2 packet ends in an explicit unavailable-authority refusal. |
| Blind 7: successful producer and terminal chain test was removed | low; rejected | The prior success test depended on legacy C1 authorization, which is now intentionally unavailable. Recreating a passing test would need a synthetic accepting path or future verifier; current denial behavior is covered by executed tests. |
| Blind 8: postflight, publish, branch, remote and tampered-bundle assertions were removed | low; rejected | Those assertions depended on the same now-unavailable passing legacy preflight. They are not exercisable in ordinary current operation; restoring them requires an accepting verifier or substantial isolated fixture work. |
| Blind 9: malformed-v2 denial cases are absent from the new lifecycle tests | false; rejected | The requested matrix covers structurally valid v2 lacking current authority; that case ran and passed. `parse_predecessor` shape checks run before dependencies, and the interchange suite covers malformed shapes. |
| Blind 10: five gitlinks changed without C1 justification | false; rejected | The gitlinks were committed between the spec's older baseline and current HEAD; `git status --short` showed no gitlink changes at implementation start or now. This slice did not change them. |
| Edge 1: removed chain test leaves postflight/publish untested | low; rejected | Same deleted legacy success path as Blind 8. Current close-out cannot legitimately pass C1, and the shared continuation refusal is being patched directly. |

## Verification

**Commands:**
- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_lifecycle -p 'test_*.py' -v` — focused lifecycle suite passes with explicit zero-call denials.
- `env PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p 'test_*.py' -v` — historical structural readers remain inspection only.
- `git diff --check` — no whitespace errors.

### spec-27-4-prerequisite-decision-adoption.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-4-prerequisite-decision-adoption.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The owner has chosen a pragmatic path for Story 27.4 prerequisites, but the decision packet and handoff still present several of those choices as undecided. That obscures what Platform must return and what remains blocked.

**Approach:** Record the owner's selected route in the existing P1–P7 decision and request artifacts: use Platform's P1 v1 contract if it can be operated, reuse only authenticated target/custody resources, assign genuinely independent reviewers, audit C1.16 original facts once then recapture if incomplete, and approve strict versioned predecessor dispatch. Preserve every `NO_*` denial, live gate, Production and A41 hold until independently verifiable operational evidence exists.

</frozen-after-approval>

## Implementation Notes

The owner selected a bounded documentation handoff. Operational enrollment, reviewer appointment, target contact, issue publication, and P7 code migration remain separate evidence-bearing work. Existing working-tree edits are preserved.

Updated the P1–P4 decision packet, the I2 Operations/Security request, the interchange implementation handoff, and the Story 27.4 implementation notes. The decision fixes the completion route without changing the current deny states or any executable consumer. The existing public issue was not edited.

## Review Triage Log

- `medium`, patched: The existing Story 27.4 predecessor wording could be read as blocking C1 capture before C1 acceptance. The delivery route now states that C1 capture uses its own grant and session; C0/C2–C4 require accepted C1.
- `medium`, patched: The existing checklist obscured A41 execution order. The delivery route now spells out terminal validation, preflight, mutation, postflight, publication and remote verification.
- `medium`, patched: A 15-minute authorization verdict could obscure P2's shorter status limit. P7 now requires independent nonce-bound status within the 300-second whole-chain limit and revalidation before use.
- `medium`, patched: C1.16 provenance completeness alone could overlook expiry, revocation or the 96-hour age limit. Each now triggers fresh authorized capture.
- `low`, patched: The frozen 27.4 summary lists the profile digest but not the workload digest. An implementation note now states the required workload digest without changing the frozen intent.
- `medium`, patched: The conditional P1 v1 route needed an explicit Platform feasibility result. The I2 required response now requests that disposition and an alternative proposal if it cannot be operated.

### 27-4-isolated-target-approval-2026-10-16.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/27-4-isolated-target-approval-2026-10-16.md`. This is earlier evidence, not a second plan.

# Story 27.4 isolated target approval and bounded bootstrap result

Date: 2026-10-16. Actual owner response: **“yes I approve”** to the immediately
preceding exact bootstrap and target-profile decision. Principal
`github:user:6775094`; assurance `sole-owner/self-reviewed`. This is the actual
conversation decision, with no independent-review or external-receipt claim.
Standing `sole-owner-qualification/2026-10-12` approval persists.

## Approved scope

- Exact bootstrap plan SHA-256:
  `0ced06b1c116de9f9155aba832150f69172fecd17d3e938d01aad36bb512160a`.
- Adopt the specific isolated-target PG2 profile SHA-256
  `95aa36e8aba8d9914566f6df894c33098739251040dd0cc4b2917f76a994ccdb`. Canonical profile and three-path delta are in the
  target plan (superseded document removed; [current contract](../../../archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md))
  and [approved manifest](../../../../../docs/operations/qualification/pg2-kvm-approved-profile-2026-10-16.json).
- One new local guest: 8 vCPUs, 40 GiB RAM, 40 GiB OS plus 600 GiB data;
  planned instance `2fe71a5c-bdda-4767-8780-8f27f5bcd520` on `DESKTOP-VIOG240`.
  At most one hour, one attempt, before `2026-10-17T16:30:00Z`; twelve fixed
  guest metadata commands; restricted guest egress and loopback-only forwarding.
- The decision excludes source access, Kubernetes installation, application
  deployment, faults/purge/reclaim, gate acceptance, A41/Git publication and
  Production activation. Technical gates, time bounds and protected history
  remain required. The target-profile adoption permits the necessary source
  migration under the existing implementation delegation; it supplies no
  qualification execution or acceptance authority.

This explicitly renegotiates Spec 14's current target/profile selection only.
Its other frozen intent and all six live execution requirements are unchanged.
The previous `7f9f69322353cb22ec1254f1d486ee12337c9a9d579dbc80d6d842d32b339efe` PG2 approval, PG1, dated source inputs and captures
remain historical; none can satisfy the newly selected current target/session.
The approved new manifest retains all other technical identity fields,
capabilities and workload SHA-256
`71903bb8cc1889a015e066b0276fba2c7f073b2bdfc4d3b11225fc79ec6f091f`.

## Actual bootstrap result

The actual decision was retained at `2026-10-16T07:05:33.486792Z` in private
`/home/administrator/.local/state/hexalith/memories/access-telemetry/isolated-target-20261016T064337Z-506bfc/evidence/decisions/bootstrap-owner-approval.json`, SHA-256
`f0f35950e7ff3711815c9fb3e5c6d977ff31d18b2d13ac5891d0657232642c2b`.
Fresh exact-byte, expiry, withdrawal, owner, classification, scope, private
credential/ACL, source/tool and available-resource checks preceded target writes.

- Base conversion completed, exit 0, 45.787 seconds.
- OS expansion returned exit **124** after **300.264 seconds**, hitting the
  approved deadline. The run stopped; no deadline extension or retry occurred.
- The 40-GiB task-owned OS raw file is retained. Linux and recovered Windows
  native allocation readback both show 42,949,672,960 physically allocated bytes,
  no sparse/compressed flag, with the prepared private owner/SYSTEM/Admin DACL.
- Data disk was not created; the VM was never launched; zero guest commands ran.
  Process inspection found no matching QEMU, qemu-img or timeout child; no QEMU
  PID or QMP socket exists. This proves bootstrap stopped, not gate/Lease/replica
  cleanup for a qualification run.
- Post-failure Windows metadata first failed with a transient WSL
  `UtilAcceptVsock` error 110. A fresh host command and native ACL/allocation
  readback subsequently succeeded. Both facts are retained.
- The one-attempt budget is consumed and executable status closed. `withdrawn`
  remains false: closure follows the execution failure, not owner withdrawal of
  either approved profile adoption or standing policy.

Read exact argv/times/streams/hashes in private `bootstrap-execution/`, including
`allocation-0.json`, `allocation-1.json`, `allocation-failure.json`,
`stopped-state.json` and `windows-stopped-readback.json`. Do not replay the old
plan. Prepare any bounded recovery from measured allocation state and the failed
step, then obtain only the genuinely missing changed execution scope.

Current execution follows the [Platform functional contract](../../../archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md). This expired bootstrap decision is retained only for the actual result and resource ownership; it grants no new action.

### 27-4-bootstrap-recovery-result-2026-10-16.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/27-4-bootstrap-recovery-result-2026-10-16.md`. This is earlier evidence, not a second plan.

# Story 27.4 bounded bootstrap recovery result

Supporting operational record, 2026-10-16. Story 27.4 remains in-progress;
its six live tasks and A41 remain open. This record grants no qualification,
terminal gate/Lease/replica, publication or Production credit.

## Actual approval and execution

The owner replied **“I appeove”** to the immediately preceding exact recovery
proposal. The decision was retained with principal `github:user:6775094` and
assurance `sole-owner/self-reviewed`; no external or independent receipt is
claimed. Standing policy and isolated-target profile approvals persist.

- Approved recovery plan SHA-256:
  `50321897837eec8ca816dd5f66ccf370e98045fbc78ac0e9812304efc2292b20`.
- Actual decision SHA-256:
  `7c4a9ef380dcf7cb492c19ac3eb4a2e9564481b5147f29553cf9bb79ef389939`.
- Executed supervisor SHA-256:
  `996681d66ff22caa1b88aa26969ad63dc8aff387300b329a1ea4ccca1eb86e89`.
- Execution: `2026-10-16T10:37:41.599813Z` through approximately
  `2026-10-16T10:41:29.594350Z`; measured execution 227.456 seconds before
  terminal metadata/status finalization.

Exact host invocation:

```bash
/usr/bin/timeout --signal=TERM --kill-after=60s 3600s /usr/bin/python3 -B /home/administrator/.local/state/hexalith/memories/access-telemetry/isolated-target-20261016T064337Z-506bfc/control/recovery-supervision.py
```

It exited **1**. The original attempt remains closed; this recovery also consumed
its single attempt and now has `executableAuthority: false`. Neither failure
withdraws the standing policy or adopted profile.

## Measured results

- Fresh plan/decision/status/tool/seed/key and native host/NTFS/DACL checks passed.
  Ten offline denial-before-spawn cases and no-guest restoration checks passed
  before execution; they provide preparation evidence only.
- The complete 42,949,672,960-byte OS read passed in 225.890 seconds. SHA-256
  remained `074502ca51d9cb20a79cdabd715f5e06afbbbec298e19b84a6770104da6361de`;
  file identity and metadata remained unchanged.
- The exact new 644,245,094,400-byte data image was created, exit 0, in 0.108
  seconds. Both Linux allocated-block accounting and Windows
  `GetCompressedFileSizeW` reported the full allocation for both disk files.
  Neither file was sparse, compressed or a reparse point. Native owner and
  inherited owner/SYSTEM/Administrators DACL readback passed.
- Terminal readback retained both 40/600-GiB disks, with 191,945,895,936 bytes
  (about 178.76 GiB) free on C:. No disk was deleted or reformatted.
- QEMU exited **1** before a bound running guest or SSH was observed. Its exact
  error was: `Block format 'raw' does not support the option 'serial'`.
  The prepared command put each disk's serial in the raw-drive backend.
  Zero guest metadata commands ran.
- Independent process inspection found no matching QEMU/qemu-img/timeout
  process; both loopback ports were unbound and no QEMU PID file remained.
  A task-owned QMP socket file remained, but connection returned
  `ECONNREFUSED`. It was retained rather than reused or removed.

The raw supervisor's `vmStarted: true` denotes launch-process invocation. It
does **not** establish guest execution, QMP binding or completed boot. The
independent postflight explicitly records `runningGuestObserved: false`.
This stopped-process proof cannot satisfy qualification gate/Lease/replica
cleanup evidence for a deployed application.

## Evidence custody

Private root:
`/home/administrator/.local/state/hexalith/memories/access-telemetry/isolated-target-20261016T064337Z-506bfc`.
Exact argv, times, exits, bounded streams and metadata are retained under
`evidence/bootstrap-recovery-execution/`. Sixteen completed evidence files had
their private regular-file/single-link metadata and bytes independently read
back. Command stream hashes/lengths and the QEMU stream receipt match.

| Artifact | SHA-256 |
| :------- | :------ |
| `result.json` | `422dd84accde80bd1f181e4f56ae5a5078863a6d097dcc1196028f868f19856a` |
| `independent-postflight.json` | `0492c220206609d5e48e33d1a7d3ee61f1d70c907fcbad2634d51a3b7ddaba5d` |
| `evidence-manifest.json` | `5556c189191c774b3fa47880063f2311836773495721731ee71e63ddae1e87fe` |

The repository advanced externally to
`61074e981bd92019488db19da0c8572bd4bf8b97` during execution. This agent performed
no stage, commit, push, branch or dependency update. The bootstrap claims no
qualification-source eligibility for that revision.

Current execution uses the [Platform functional contract](../../../archive-v6/build-records/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-14.md). The superseded boot-only proposal is removed; this result grants no retry or resource disposal.

### 27-4-owner-approval-and-acceptance-2026-10-12.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/27-4-owner-approval-and-acceptance-2026-10-12.md`. This is earlier evidence, not a second plan.

# Story 27.4 owner approval and offline result acceptance

Date: 2026-10-12. Owner statement: **“I approve and accept”**.
Policy: `sole-owner-qualification/2026-10-12`. Selected project principal:
`github:user:6775094`. Assurance: `sole-owner/self-reviewed`. This is the
owner's conversation decision, not an independently authenticated receipt.

## Accepted work

The owner approves the sole-owner approach and accepts the results already
presented: the completed pure owner-run record inspector, 25 focused tests and
267 affected interchange tests, with zero failures/errors/skips. Three review
layers were triaged and their concrete findings corrected. Repository
implementation may continue under the existing delegation; repeat policy or
offline-result approval is unnecessary.

Acceptance applies to those measured offline results. Live C1, C2–C6, terminal
cleanup and publication results have not been produced and are not marked passed.
The statement does not supply missing technical observations or a concrete
mutating run record. The six Story 27.4 live tasks remain open.

## Retained evidence

Private owner-controlled archive: `/home/administrator/.local/state/hexalith/memories/access-telemetry/owner-acceptance-20261012-5c9216ec`. Its directory mode
is `0700`, retained files are `0600`, and exact-byte readback passed for all
16 source/contract/log/readiness snapshots. `acceptance.json` binds
those bytes and this owner statement. This archive makes no independent
immutability or certified retention claim.

| Retained item | SHA-256 |
| :--- | :--- |
| Acceptance record | `c509977473f5b817c107e232da2f06774cfa1b74c41337d54bb9b97317fcac40` |
| Exact approved policy snapshot | `3d873ae32ad20e649ecb142180cc4c2d296dcbafa23fae8c41dd4456f15a9f1a` |
| Full 267-test stderr | `431e213837cb8a158561b3bd461cc6ce0184f496e97dc788e0ac4315f23364e2` |

The archive contains the exact commands, focused/full logs, original preservation
receipt and new source bytes. No commit, push, dependency or tracker transition
is part of this acceptance.

## Read-only readiness observations

Following the approval, bounded read-only API queries used the existing local
`jpiquot@local` context. No Secret, credential value, log, Pod exec, mutation or
fault was requested. Each API command used `--request-timeout=10s` and an outer
20-second deadline. These observations are planning facts, not gate evidence.

| Observation | Actual result |
| :--- | :--- |
| Local API metadata | HTTPS `192.168.1.30:6443`; TLS verification enabled, embedded CA configured |
| C1 namespace lookup | `hexalith-memories`, UID `b4890577-70a6-4296-8025-d1e43de1e0e4`; exit 0 |
| Telemetry deployment projection | `memories-access-telemetry`, UID `ce58cb74-9118-414c-8a62-801802deb9ab`; desired 1, ready 1; exit 0 |
| Telemetry Pod projection | `memories-access-telemetry-cb49f44d-cscb4`, UID `e5800b59-f089-46c9-b6c7-b65e3c66c546`; Running; exit 0 |
| Dapr observed image identity | `sha256:b7f7d296f01f0b4b82bf3c5f087ecf26165ce08caf3e87f94b8c72b9e11873f8`, matches the recorded OCI index pin |
| Isolated qualification namespace lookup | `hexalith-memories-qualification` NotFound; exit 1 |

The queries ran between `2026-10-12T15:51:11Z` and `2026-10-12T15:53:26Z`.
The existing workload was already running; no replica state was changed. The
repository's Production-disabled overlay remains unchanged. These observations
do not establish that the existing namespace is non-Production or that its
lifecycle gate is enabled. Source and command snapshots are retained in the
private archive and `/tmp/story-27-4-owner-acceptance-m954shu3`.

## Next implementation work

Implement missing collectors and the complete owner-mode verifier/consumer
integration. Prepare the exact isolated-resource test plan from fresh observed
facts, including namespace creation, action budgets and owned-resource failure
restoration, before qualification mutations. The agent prepares its machine
records; the owner does not need external authority grants, fabricated evidence
or another contributor. Future result acceptance follows actual execution.
