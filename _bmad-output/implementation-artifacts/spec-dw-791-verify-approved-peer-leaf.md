---
title: 'Verify the approved OpenBao peer leaf before reporting success'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
baseline_commit: '8ad4d436235369db1f4bb2c6b3d4a82fdf911a38'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The read-only OpenBao peer TLS recorder can report a successful post-rollout even if the Ready Pod set is empty and the presented leaf differs across all peers. Require a custodian-supplied public leaf SHA-256 for post-rollout and rollback, verify the expected fingerprint on each selected peer, and require exactly the three expected Ready OpenBao Pods before and after the probes. Keep all existing probe, config hash, and stability checks. Preflight remains usable before the new leaf is issued. Do not change the live cluster, run the recorder against it, or claim a rollout occurred.

Given valid fingerprints, all three Ready Pods, and healthy matching evidence, when a staged or full run is simulated, then the recorder succeeds and reports what it verified. Given a missing, malformed, or mismatched fingerprint, or missing, surplus, or unready OpenBao Pods, then the verification does not report success. Invalid arguments fail before opening an evidence path or contacting a target.

</frozen-after-approval>

## Implementation Notes

- Standalone offline verifier hardening. The remediation does not mutate or compensate runtime state. Recorded historical receipts remain unchanged. The live certificate change still requires Platform Operations' issuance/install/restore procedure and approval.

- Updated the recorder, offline tests and operator runbook. The public fingerprint uses peer SNI on a separate port-forward. This is independent of the CA-verifying status probe, not proof from a single handshake. Only a complete post-rollout receipt can assert `full_post_rollout_pass`.
- `python3 -m unittest discover -s tests/tooling/runtime_secret_store -p 'test_*.py' -q` passed 16 tests under `run-with-temp` with BusyBox 1.37.0 from the configured Ubuntu package archive extracted in scratch and added to PATH. The original invocation without BusyBox passed new recorder tests but failed the three pre-existing scope probe setups with `busybox is required for probe replay`. No cluster was contacted.

## Review Triage Log

- **Medium, patched.** Use peer SNI for the inventory and explicitly distinguish the two handshakes in the runbook.
- **Medium, patched.** Emit selected peers, staged/full scope and a separate full post-rollout verdict.
- **Medium, patched.** Project deletion state and reject terminating Pods even if they still report Ready.
- **Medium, patched.** Exercise the real metadata projection with Ready and non-Ready snapshots and distinguish before and after snapshot failures.
- **Medium, patched.** Exercise original-leaf rollback with the known DNS failures and one additional Service failure.
- **Medium, patched.** Provide a separate preflight invocation and point both commands at a new owner-approved evidence directory.
