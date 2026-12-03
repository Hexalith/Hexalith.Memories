---
title: 'Prove the DW-812 shared release handoff parity gap'
type: 'chore'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
baseline_commit: '8ad4d436235369db1f4bb2c6b3d4a82fdf911a38'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Give Hexalith.CiCd a runnable offline checkout probe for the release archive compatibility question. Use the existing Builds verifier and synthetic packages and OCI images for the actual Memories inventory. Include the deployment bytes from the real Memories renderer as a negative control and a separate simulated recovery receipt as another. Do not edit CI configuration, select a new shared contract, issue credentials, or publish anything.

Given the ordinary inventory and the correct SHA-256, when Builds checks the archive then it accepts the exact package and OCI members. Given either Memories-only member is added and the SHA-256 correctly recomputed, then Builds refuses the archive and exposes no member bytes. This evidence does not substitute for CiCd choosing an authenticated transfer and approving a hosted non-publishing run.

</frozen-after-approval>

## Implementation Notes

- Standalone offline proof, not a workflow or sprint story. No runtime remediation surface is touched. Use the release manifests in `tools/`, the source-owned renderer, and the Builds `release_draft` verifier directly.

- `run-with-temp python3 _bmad-output/implementation-artifacts/dw-812-builds-archive-parity.py` passed. The candidate shared Builds gitlink `b8db475b152bca412d2d2cc03fb75b4f700b5817` accepted the synthetic 10-package and five-image handoff byte-for-byte, and rejected each extra at the correct archive digest before exposure.
- This is not the legacy publisher currently pinned to `28c6d245bcb1584efbb6e8e1cbbcb12b7feeb250`. The recovery receipt in the negative fixture is a simulation. The current workflow retains the actual bundle and receipt together as a separate failure artifact. The result rules out putting them unmodified into the tested shared ZIP, not the companion-artifact design. [CiCd issue #16](https://github.com/Hexalith/Hexalith.CiCd/issues/16) remains the owner decision point.

## Review Triage Log

- **Medium, patched.** Check the Builds revision and source directory before importing the candidate verifier and fixtures.
- **Medium, patched.** Refuse drift in the Memories inventory, renderer, or Kustomize inputs before stamping the revision.
- **Medium, patched.** Independently validate the exact platform pair on the five synthetic OCI archives.
- **Medium, patched in evidence.** Distinguish the shared contract gitlink from the deployed legacy pin and limit claims to offline parity.
- **Medium, patched in evidence.** Explain how the synthetic extra-member control differs from the real failure-only recovery transport.
