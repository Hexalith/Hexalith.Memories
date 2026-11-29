---
title: 'Report incomplete GitHub Release publication (DW-805)'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

If the existing Release failure step has an aggregate success for packages and images, check whether the exact GitHub Release and expected assets finished publishing. Create or update the existing incident when release completion is absent or incomplete, using a read-only check and preserving existing incident deduplication. Skip an independently complete release. Test missing release, incomplete assets, complete release, and read/protocol failure without sending any live message.

</frozen-after-approval>

## Implementation Notes

- The Release failure alert binds a succeeded aggregate to the workflow repository, source SHA, and exact Git ref before reading the Release by tag. An absent or draft Release or an unfinished expected upload uses the existing incident path. A complete inventory skips the alert. Invalid protocol responses and read failures stop before issue writes.
- The alert obtains expected NuGet names from the release package manifest and other asset names from the semantic-release configuration. The REST check uses upload metadata. Retained-byte comparison remains part of recovery. [GitHub release lookup](https://docs.github.com/en/rest/releases/releases#get-a-release-by-tag-name) · [GitHub asset upload states](https://docs.github.com/en/rest/releases/assets#upload-a-release-asset)
- The missing-Release fixture failed in a disposable copy using the preceding alert helper because it made no GitHub reads. On the implementation, `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_nuget -p '*_test.py' -k github_release -v` passed all five fixture methods, including ten total cases across the parameterized scenarios.

## Review Triage Log

- High, patched. Malformed or duplicate JSON fields, array-shaped records, and conflicting HTTP statuses now stop the alert before an issue write. The five focused methods passed.
- Medium, patched. Completion requires the exact expected asset set, nonempty uploads, and valid digest metadata. The retained-byte recovery verifier independently binds asset contents. The missing-published-Release case covers both a missing Release and drafts that the by-tag API does not return.
