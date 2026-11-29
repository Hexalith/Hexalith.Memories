---
title: 'Alert on failed publication after tag creation (DW-804)'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

When the existing Release failure step receives an aggregate publish-failed summary, alert on an exact already-created tag for the failed run so an all-fail publication can be recovered. Establish the match with a read-only probe. Preserve partial-publish and historical child-summary behavior, and leave absent or conflicting tags unreported as partial publication. Verify with focused isolated alert fixtures.

</frozen-after-approval>

## Implementation Notes

- The alert helper now handles `publish-failed` aggregate summaries when GitHub independently confirms the exact lightweight release tag points at the failed workflow source. When the archive authorization did not produce a source SHA in the summary, the workflow SHA still binds the tag. An absent or conflicting tag skips the alert, and invalid API evidence or a stale summary fails before any issue write. The ordinary partial-publish alert and historical child-summary skip retain their existing behavior.
- `run-with-temp bash -c 'TERM=dumb python3 -B -m unittest discover -s tests/tooling/publish_nuget -p publish_nuget_test.py -k failed_aggregate -v'` passed all four focused tests with seven scenarios. The same tests against a disposable copy of the original helper failed because it skipped every `publish-failed` summary. All GitHub traffic was simulated.
- `run-with-temp bash -c 'TERM=dumb python3 -B -m unittest discover -s tests/tooling/publish_nuget -p publish_nuget_test.py -k test_issue_helper_creates_deterministic_partial_publish_issue -k test_issue_helper_skips_when_summary_status_is_publish_failed -v'` passed both compatibility controls.

## Review Triage Log

- High, patched. PowerShell could coerce array-shaped tag evidence into a matching commit. Explicit object and string checks now reject array-shaped roots, Git objects, and object types before any issue write. The four focused methods passed with the new refusal cases.
