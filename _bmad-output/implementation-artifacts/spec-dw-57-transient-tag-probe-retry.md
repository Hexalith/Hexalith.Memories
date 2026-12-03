---
title: 'DW-57 — Retry transient remote release-tag probes'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** A transient failure in the read-only remote tag collision probe can abort the release preflight even when a new attempt would establish the tag state.

**Approach:** Reopen DW-57 under the delegated release-preflight decision. Retry the exact read-only Git query on recognizable transient DNS or transport failure, with at most three total attempts and delays of one and two seconds. Only a successful query may establish tag absence. Do not retry collisions, missing remotes, authorization errors or unclassified failures. Preserve both preflight call sites and existing output boundaries.

</frozen-after-approval>

## Implementation Notes

- Current preflight invokes `git ls-remote --tags <remote> <exact-ref>` once in `Test-RemoteTagCollision`. Both normal and terminal checks use it and retain their distinct missing-remote rules.
- Use disposable test fixtures to verify recovery, exhaustion, permanent failure, and a collision revealed by retry without touching remote tags. Remediation runtime checklist is not applicable because this is a read-only release tool, not a workflow or persisted state change.
- `Invoke-RemoteTagQuery` uses the common Git failure formatter. It retries only when exit 128 has no partial stdout and stderr contains a recognized Git HTTP or SSH transport failure or the exact ordered two-line OpenSSH banner timeout. Generic SSH trailer lines are ignored, but any other diagnostic preserves fail-closed behavior. Authorization, an unclassified exit, and a collision returned during a successful retry never become absence evidence.
- The Git wrapper scopes the native-error preference override so expected Git exits are inspected even under a strict caller. The retry warning is nonfatal under a strict caller's warning preference. An isolated negative control without the local native-error override reproduced the original early failure on Git's native local-ref probe.
- The regression fixture checks the exact query and one- and two-second delays, normal, terminal, and guarded modes, budget exhaustion, mixed and partial failures, and retry discovery of an exact collision. The final run in a private exact-source snapshot under `run-with-temp` used `python3 -B -m unittest discover -s tests/tooling/release_preflight -p '*_test.py' -k remote_tag -k prepare_hook -k peeled_only -k local_ref -k failure_reports_inner_exception -v` and passed all 13 selected cases in 297.347 seconds.
- PowerShell AST parse and `git diff --check` passed. A disposable `npm ci` with the unchanged lock and `npm run verify:semantic-release-config` passed the pinned lifecycle verification and fail-closed self-tests. Separate baseline findings are the existing installed root version mismatch, a Node engine warning in scratch, and one critical `cross-spawn` audit advisory from the unchanged lock. Dependencies were not edited.

## Review Triage Log

- Medium, fixed: Native Git exits now reach the wrapper even when the caller uses terminating native errors. An exact native-exit regression passed and the negative control without the local override failed.
- Medium, fixed: Accept only the observed two-line SSH banner timeout sequence plus the normal Git trailer. Mixed authorization and transport diagnostics still refuse.
- Medium, fixed: The retry notice remains nonterminating under a strict caller warning preference.
- Medium, fixed: The guarded destination checker and next-version output stay downstream of a conclusive remote probe, with no writes after exhaustion.
- Low, fixed in documentation: The partial-output rule applies to a failed query that emitted stdout. This change does not replace Git's successful ref output contract.
