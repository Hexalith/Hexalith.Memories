---
title: 'Preserve literal Git filenames in the hosted story-scope job'
type: 'bugfix'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The deferred entry from `spec-ten-deferred-story-scope-hooks.md` tracks lost path identity in the hosted job. Its Git path list uses LF-delimited, C-quoted output, but the three validators interpret it as hand-authored text.

**Approach:** Decode the existing hosted input losslessly in the shared path reader and feed the same exact path strings to scope, tenant-evidence, and readiness checks as their NUL-delimited input. Refuse invalid hosted records, preserve existing hand-authored and NUL modes, and leave the CiCd-owned workflow unchanged. Prove parity with actual Git output in a disposable repository and exercise the validators through their existing hosted input contract.

</frozen-after-approval>

## Implementation Notes

- Standalone tooling follow-up. No canonical story, sprint transition, or runtime remediation surface.
- In GitHub Actions, the three validators recognize the existing `.story-scope/changed-files.txt` handoff and pass canonical Git records through one shared byte decoder. LF framing and Git C escapes are read before UTF-8 decoding. Exact path names reach the existing checks without manual-path normalization. The readiness check validates hosted input before story bypass or no-op decisions. Manual path lists and NUL-delimited input are unchanged. CONTRIBUTING.md documents both Git modes and the literal File List syntax they share.
- The local fixture committed filenames containing spaces, quotes, backslashes, tabs, newlines, multibyte text, a Unicode line separator, and an octal-escaped control byte. All three validators produced the same results from the original Git command and its NUL mode. Separate cases verified that invalid input fails without printing record content, that readiness refuses malformed hosted input without a governed story, and that manual Windows-style separators still normalize. No workflow or hosted test enrollment changed.
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/story_scope -p '*_test.py' -q` passed 26 tests. The analogous `tests/tooling/story_review_readiness` discovery passed 15 tests.
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 /home/administrator/.local/share/uv/python/cpython-3.9-linux-x86_64-gnu/bin/python3.9 -m unittest discover -s tests/tooling/story_scope -p 'story_scope_paths_test.py' -q` passed 12 tests. `git diff --check` passed.

## Review Triage Log

- Patched the readiness no-op path. It now validates the hosted transport first, with a regression covering both no-story and trailer bypass results.
- Patched both stale contributor paragraphs to describe the hosted contract and shared literal File List syntax.
- Low, unchanged. File Scope authoring still normalizes exact allow-list entries in both NUL and hosted modes. This change only preserves the producer's path identities.
- Low, unchanged. The checked-in workflow supplies the exact hosted handoff path. Alternative path spellings are not part of that workflow contract.
- Closed only the original path preservation issue. Routine hosted regression enrollment is a separate CiCd concern and was not claimed.
