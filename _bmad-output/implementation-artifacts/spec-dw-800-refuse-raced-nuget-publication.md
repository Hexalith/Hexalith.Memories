---
title: 'Refuse raced NuGet publication (DW-800)'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The current release publisher counts an HTTP 409 after the destination preflight as a successful upload. In `tools/publish-nuget.ps1`, let the NuGet CLI return a genuine push failure for a duplicate. Preserve the per-package publishing and summary behavior for successful and other failed pushes. Replace the fixture that expects duplicate success with a regression for a 409 after a successful absence probe, and align the runbook with this outcome. Recovery keeps its separate immutable identity checks.

</frozen-after-approval>

## Implementation Notes

- The publisher lets `dotnet nuget push` return a failure for HTTP 409. The existing failure path records the conflict and continues with the remaining packages. The runbook directs operators to the retained-byte recovery procedure.
- `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_nuget -p publish_nuget_test.py -k post_probe_duplicate -v` failed on the old publisher, which counted all ten packages as pushed. It passed after the change and verified one failed package, nine successful pushes, and zero unattempted packages.
- A disposable loopback feed returned HTTP 409 to the real .NET 11.0.100 CLI. `dotnet nuget push` exited `0` with `--skip-duplicate` and `1` without it.
- `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_nuget -p publish_nuget_test.py -k PublishNuGetTests -v` passed all 10 cases.

## Review Triage Log

- Medium, patched. The regression now runs the actual PowerShell preflight in a disposable Git checkout with a controlled successful destination proof before the package CLI returns HTTP 409. The revised focused case passed.
