---
title: 'Reduce duplicate evidence cockpit landmarks for DW-468'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Remove redundant landmark roles from content inside already labeled evidence cockpit accordion regions. Preserve the reusable component's standalone landmark, the visible headings, accessible names of accordion buttons, and trust and recovery content.

Given the populated evidence cockpit, when an accessibility tree is inspected, then each actionable accordion region has one landmark and nested content is still navigable. Given each changed component rendered on its own, when its accessible structure is inspected, then its labeled region remains available.

</frozen-after-approval>

## Implementation Notes

- The Chromium specimen originally exposed an `Evidence` accordion region containing a second `Evidence result` region. The source, retrieval axis, and graph sections also had their own labels inside the corresponding accordion items.
- The populated cockpit uses the existing Fluent accordion landmarks and omits the duplicate inner labels. Source, retrieval axis, and graph components keep labeled regions by default outside this composition. The cockpit's idle result region and separate trust region retain their labels.
- The bUnit fixtures check both embedding and standalone rendering. The Chromium specimen checks the accessibility tree, keyboard expansion, named heading and button, and a single region for each item. It also checks the three standalone routes. The existing transition test exercises the recovery callback.
- DW-486 records the same landmark issue. DW-482 tracks broader product-route and assistive-technology qualification.
- Remediation runtime checklist applicability is N/A for presentation markup.
- The disposable Debug source-reference build of `tests/Hexalith.Memories.Web.Tests/Hexalith.Memories.Web.Tests.csproj` passed with zero warnings and errors. The test assembly passed all 152 cases selected by `-class '*EvidenceCockpitTests' -class '*Epic17Conformance*' -class '*RecoveryActionPanel*'`.
- The disposable Debug build of `tests/Hexalith.Memories.Web.SpecimenHost/Hexalith.Memories.Web.SpecimenHost.csproj` passed with zero warnings and errors. On the running specimen host, `npm run typecheck`, `PLAYWRIGHT_SKIP_WEBSERVER=1 BASE_URL=http://127.0.0.1:5189 npm test`, and `npm run validate:artifacts` passed. Chromium ran all seven tests, including the text inside each opened evidence region, and the validator checked nine evidence artifacts.

## Review Triage Log

- Verified standalone callers preserve their region labels and only the accordion embeds unlabelled sections. The real Chromium test passed with the focus and content checks.
