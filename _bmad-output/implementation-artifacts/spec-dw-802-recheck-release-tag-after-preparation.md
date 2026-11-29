---
title: 'Recheck the release tag after preparation (DW-802)'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

At the end of semantic-release preparation, recheck exact local and remote absence of the candidate tag before semantic-release can create it. Reuse the existing release tag validation where practical and fail closed on an unverified remote. Verify locally against a disposable Git repository, including a concurrent matching lightweight tag, an unrelated tag, and failed remote read. Preserve the initial preflight and ordinary release configuration.

</frozen-after-approval>

## Implementation Notes

- The semantic-release prepare hook runs `release-preflight.ps1 -NextVersion … -CheckTerminalTag` after packing, destination checks, and source verification. The mode checks the exact local and configured remote tag refs. An existing tag, a missing remote, or a failed remote read stops preparation. The classification-only flag applies to the initial verify hook.
- `run-with-temp python3 -B tests/tooling/release_preflight/release_preflight_test.py ReleasePreflightTests.test_prepare_hook_rechecks_tag_after_packing_and_terminal_source_proof -v` failed in five subcases on the old hook and passed all five with the terminal check. The fixture inserts a matching lightweight tag after the terminal source check and before the new probe using a disposable bare Git repository. It also checks the local collision, missing and unreadable remote, and similarly prefixed tag cases.
- `npm ci --no-fund` and `npm run verify:semantic-release-config` passed in a disposable checkout with workflow Node.js 26.13.1 and semantic-release 26.0.1. npm audited 329 packages and reported zero vulnerabilities.

## Review Triage Log

- Medium, patched. The configuration verifier now rejects a package repository override, so the tracked no-argument semantic-release invocation uses the same origin as the terminal check. The pinned configuration and negative self-tests passed.
- Medium, deferred. A custom Git server can hide a ref from upload-pack while accepting it in receive-pack. The supported caller uses the GitHub origin and the terminal probe establishes advertised ref absence. It leaves the final interval before tag creation to the push and GitHub ref handling.
