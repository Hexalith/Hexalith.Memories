---
title: 'Verify the Story 30.4 E5 registry immutability finding'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Verify what ordinary release transport establishes about registry tag immutability. The legacy E5 entry permits authoritative policy readback. Use that route to bind the recorded registry policy and Zot image to the release source.

Given the authenticated publisher policy readback and the retained image inventory, when the documented ordinary publication checks are evaluated against the scoped update grant, then the runbook records the point-in-time assurance and the server evidence needed to claim atomic refusal for an effective registry and publisher.

</frozen-after-approval>

## Implementation Notes

- This work used the authoritative policy-readback route alone. The authenticated
  November 28 cutover record at CiCd `95deeacbb6601f67d8f78d2bcded6392fd1cbba4` binds the
  workflow's organization secret names to `hexalith-legacy-publish` at `registry.hexalith.com`.
  It records the scoped `update` grant on the five Memories repositories, ConfigMap resource
  version `52580667` and the configuration and access-control digests. The November 30 inventory at
  `e1be7961807b90743f46f5cb88c44540e200e258` records the deployed and running Zot digest.
- Checked the credential references in `.github/workflows/release.yml` and the ordinary
  publication sequence in `tools/container-publication-contract.py` against Memories
  `df5295f723969d49c74eddc69a780ac3f3907b7d`. Updated the release runbook to describe the
  point-in-time observations, effective-host and principal scope, and the evidence required
  for a separate atomic-refusal claim. Recovery admission still uses the terminal observation.
- Remediation runtime checklist is inapplicable because this change records evidence and guidance.

## Review Triage Log

- Patched the verification plan to use the authoritative readback route described by the original entry.
- Patched the runbook to distinguish the dated registry policy and image observations and record the per-run host and principal limitation.
- Patched recovery guidance to describe its actual destination check and the evidence required for an atomic-refusal claim.
