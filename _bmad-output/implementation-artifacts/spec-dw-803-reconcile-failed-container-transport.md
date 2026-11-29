---
title: 'Reconcile failed container transport (DW-803)'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The ordinary container publisher records an unsuccessful Skopeo copy as no transport even if the registry accepted the release manifest first. After a failed copy, use an authenticated read-only probe, and distinguish the intended index, absence, and unverifiable or conflicting state. Keep failed transports failed, preserve their diagnostics, and record that the expected index landed when verified. Add a focused local failure-after-write regression and positive controls without publishing images externally.

</frozen-after-approval>

## Implementation Notes

- The ordinary publisher reuses the recovery image classifier only after a copy error. Its authenticated read checks the exact target tag. A validated matching index sets `transported` and stays in the failed list. The same failed outcome records absence, a differing digest, or an ambiguous read. The normal success and health paths keep their prior evidence.
- `run-with-temp python3 -B -m unittest discover -s tests/tooling/publish_containers -p 'publication_contract_test.py' -k failed_copies_report -v` failed on the baseline because it performed no post-copy reads. It passed after the fix. The fixture checks authenticated HEAD, matching and differing remote index bytes, HTTP 404, 503 and 403, a single copy attempt per image, preserved transport logs, and zero health checks on failed copies.
- Remediation runtime checklist does not apply. The patch adds read-only release evidence collection and changes no workflow orchestration or state mutation.

## Review Triage Log

- Medium, patched. Readback now distinguishes the prepared digest from a validated observed digest and persists a per-member diagnostic before processing later copies.
- Medium, patched. The focused regression uses the real command-result and redaction path with a controlled nonzero subprocess result, verifies the saved diagnostic, and covers a tag that returned HTTP 200 but whose index failed validation. The focused regression passed.
