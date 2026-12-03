---
title: 'DW-58 — Read the release version from semantic-release’s API'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Automatic release preflight infers the version from human-readable English messages. Changes to the logger wording or formatting can block a valid release.

**Approach:** Run the pinned semantic-release JavaScript API in the same classification-only dry-run mode. Carry its next release version through a separate structured result channel and validate strict SemVer before any tag/destination check. Keep negative outcomes fail-closed: a no-version API result needs an unambiguous supported no-release or stale-checkout classification, and a guarded stale checkout remains a rejection. Keep explicitly supplied historical dry-run output fixtures compatible. Do not change publication, workflows, package versions or tags.

</frozen-after-approval>

## Implementation Notes

- The exact lock selects `semantic-release@26.0.1` and `@semantic-release/core@1.0.0-beta.13`. The pinned API exposes `nextRelease.version` and still emits the first-release English positive marker and differentiated negative messages in a disposable Git fixture. Inspecting only the core entrypoint did not prove the positive message was absent. This is a proactive hardening decision, not a claim that the current text already fails. Installed workspace node_modules is older and not evidence for the lock.
- Use an actual disposable Git checkout and local bare remote to exercise the exact pinned API and source-compatible dry-run path. The historical negative classification and release output order remain unchanged. No operational workflow runtime or persistence is changed.
- `tools/classify-semantic-release.mjs` resolves the selected checkout's installed package even when the helper lives elsewhere. It runs that package's CLI in help-only mode to retain its Node and Git eligibility checks without running a second classification. It then invokes the dry-run API and writes one strict result to the transient file provided by the caller. Preflight checks child success, exact object/property shape and SemVer, then keeps the tag and destination checks before publishing a version to the calling workflow. The log still establishes supported negative outcomes or shows conflict with the structured result. The historical log-only fixture mode remains separate.
- `run-with-temp env DOTNET_PROCESSOR_COUNT=2 python3 -m unittest discover -s tests/tooling/release_preflight -p 'release_preflight_test.py' -v -k live_` passed four test methods covering 19 subcases, including non-English logs, untrusted or ambiguous results, conflicting null outcomes, stale refusal and destination ordering.
- `run-with-temp env npm_config_offline=true bash tests/tooling/release_preflight/pinned_classification_test.sh` passed against the exact lock under workflow-pinned Node 26.13.1. Initial 1.0.0 and follow-on 1.0.1 reached the guarded destination fixture from an external helper with poisoned neighboring dependencies, genuine no-release wrote no version, and stale guarded preflight refused with no version. Prepare and publish sentinels never ran and no release tag was created. The fixture exercised the pinned CLI's Git eligibility and the valid and malformed API result shapes. The same command passed the existing configuration verifier and self-test.
- A genuine native exit under the caller's Stop preference initially replaced the stable preflight diagnostic. The invocation now scopes native exit handling locally, gives actionable fixed diagnostics without forwarding raw plugin output, removes the temporary result, and refuses release output on that failure.
- The broad release-preflight run imported a pre-fix harness snapshot, where the annotation canary still referenced the removed fake-npm helper. It was stopped as superseded and is not reported as passing. The corrected harness passed all nine tests on Python 3.14.4 and 3.9.25. The focused legacy command `run-with-temp env DOTNET_PROCESSOR_COUNT=2 python3 -m unittest discover -s tests/tooling/release_preflight -p 'release_preflight_test.py' -v -k stale_checkout_plus -k guarded_preflight_rejects_stale_checkout_without_next_version` passed four methods. The isolated historical first-release version test also passed.

## Review Triage Log

- Medium, fixed: Resolve the selected checkout's installed API and CLI, not an adjacent checkout's packages. The exact-lock harness poisons helper-neighbor dependencies as a control.
- Medium, fixed: Runtime eligibility, dependency resolution, classification, and malformed results now get fixed actionable diagnostics without forwarding arbitrary plugin output.
- Medium, fixed: Only explicit false or the pinned add-channel-only result can mean there is no version. Unexpected API objects fail closed.
- Medium, fixed: A positive core log cannot select a version or turn a contradictory structured negative into no release. Focused controls assert no destination or version output.
- Medium, fixed: The committed exact-lock harness exercises both guarded positive versions, no release, stale checkout, and no publication against a disposable bare remote.
