---
title: 'Publish the approved MIT commitment in the README'
type: 'chore'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
baseline_commit: '9dfc536767ca5d9407fd00a5c998ddb21038d0ba'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/prd.md'
  - '{project-root}/_bmad-output/planning-artifacts/addendum.md'
  - '{project-root}/_bmad-output/implementation-artifacts/deferred-work.md'
---

<frozen-after-approval reason="human-owned intent">

## Intent

The PRD and planning addendum record the owner's approved public MIT commitment. The repository ships the MIT license, and the README is missing the approved statement.

Add the exact commitment from the PRD to `README.md` in a License section with a relative link to `LICENSE`. It should appear once and match the approved wording verbatim.

</frozen-after-approval>

## Implementation Notes

- The Epic 31 review entry was a legacy flat record. Its next available deferred-work ID is DW-832.
- The [PRD licensing decision](../planning-artifacts/prd.md#open-source-licensing) and [planning addendum](../planning-artifacts/addendum.md) agree on the wording. The root `LICENSE` identifies MIT, and a case-insensitive search found no license reference in the README at the baseline.
- This documentation change has no remediation runtime checklist surfaces.

## Review Triage Log

- Medium, scheduled for verified ledger closeout. The source entry under the September 7 Epic 31 review will be recorded as DW-832 after the complete build and tests.
- Low, patched. The PRD and addendum now link to the published commitment where they previously recorded it as pending.
- Low, patched. The spec links to the licensing decision and lists the source records in its context.

The focused check verified the exact pledge appears once, both planning links resolve to the README section, and the linked license is MIT. The tracked diff passed `git diff --check`.
