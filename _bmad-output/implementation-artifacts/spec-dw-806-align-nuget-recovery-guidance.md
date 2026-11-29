---
title: 'Align NuGet publication recovery guidance (DW-806)'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Update the current release’s NuGet child summary, console and GitHub step summary/annotation to point at the supported retained-byte Recover Partial Release workflow using the version and failed run ID. Keep exact-version no-overwrite rules and explain the production approval requirement. Preserve historical tagged caller behavior as applicable. Verify the user-facing surfaces with existing focused tooling tests.

</frozen-after-approval>

## Implementation Notes

- The current release path uses the frozen image-manifest boundary already used by the container publisher and recovery tooling. The NuGet JSON summary, console, GitHub error annotation and step summary now share one recovery instruction with the exact version, the failed workflow run ID and the retained-byte and production approval requirements. Missing or malformed run IDs identify the input the operator must supply. Historical source trees retain manual reconciliation guidance.
- `TERM=dumb run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_nuget -p publish_nuget_test.py -k recovery_guidance -k middle_package_failure -v` passed both methods after the fix. The partial-publish fixture checks all four outputs and keeps the existing error redaction assertions. The local fixture covers missing and malformed run IDs and a disposable historical source tree. The updated expectations failed on the old publisher.

## Review Triage Log

- Medium, patched. Recovery instructions now require the exact tag to point to the failed run and name the retained bundle and failed-run rerun restriction.
- Medium, patched. An actual run ID is included only in the guarded Release workflow context. The final focused methods passed with local, other-workflow, malformed-run-ID and historical partial-publication cases. Historical summaries still direct operators to manual reconciliation.
