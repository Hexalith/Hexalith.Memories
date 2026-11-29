---
title: 'Scope publication credentials during release preparation'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

DW-807 keeps publication credentials out of the SDK processes that prepare the release.
Given a credentialed semantic-release invocation, when it builds and packs packages or
creates deployment and OCI archives, then SDK processes start without the publication
and GitHub OIDC variables. The trusted source, destination and publication checks
continue to receive their existing inputs.

</frozen-after-approval>

## Implementation Notes

- PowerShell removes credentials around the synchronous SDK calls and restores them
  in `finally`. The Python adapter supplies a sanitized child environment. Both disable
  build-server reuse. The pinned read-only verifier receives the GitHub and Zot
  credentials it needs.
- Regression fixtures launched 11 package SDK commands and 10 container SDK commands
  with dummy credentials in the parent. Both regressions reproduced inherited credentials
  before the fix.

## Review Triage Log

- Medium, patched. Native invocation preserves the PowerShell output streams. Build
  and pack failure controls verify redirection, early exit, and credential restoration.
- Medium, patched. The pinned verify phase receives only the GitHub and Zot credentials
  required for its read-only probes. The fixture checks this subset.
- High, deferred. The SDK processes still share the hosted runner and workspace with
  semantic-release. Separate build and publication execution requires CI/CD ownership.
