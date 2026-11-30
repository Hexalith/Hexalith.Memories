---
title: 'Preserve in-limit C1 metadata bytes for DW-821'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Preserve the exact bytes of in-limit C1.15 and C1.16 metadata until validation. Reject malformed response bodies through existing safe failures, preserve exact successful retained captures, and keep the byte cap, credential checks and historical command declarations compatible.

</frozen-after-approval>

## Implementation Notes

- This read-only probe and capture change has no applicable remediation runtime category or inherited epic acceptance claims.
- Both collectors keep the framed body encoded until its size and exact literal credential scan finish. The BusyBox scanner consumes the full body with the credential in its environment. The probe then decodes directly to stdout.
- The local capture enforces its byte limit before strict UTF-8 decoding, validates the original metadata text, and records PG2 stream hashes only after credential and JSON checks. The independent reader uses the exact new command declaration to select untrimmed metadata validation. Earlier command generations remain recognized.
- The shipped probe matched the exact declaration and passed four isolated native replays against the digest-pinned Alpine runtime. Valid and binary response bytes were exact, and token matches after NUL/CR or at the start of a 1 MiB body reported only `secret-shaped-output`.
- Serial verification passed `python3 -m unittest discover -s tests/tooling/access_telemetry_c1_interchange -p test_capture_commands.py` (23 methods) and `python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p metadata_response_bound_test.py -v` (2 methods). The first parallel command-suite attempt encountered the existing chronology refusal in one generated receipt. The serial rerun passed.
- The exact historical trim fixture passed separately. The current PG2 capture retained every supplied byte, and its independent reader refused a metadata stream with non-JSON leading whitespace even after rebinding the stream receipt.

## Review Triage Log

- Medium, patched. The original byte cap now takes precedence over strict decoding, including when truncation cuts a UTF-8 sequence.
- Low, patched. The native probe prerequisites include the literal scanner's BusyBox awk applet.
- Medium, patched. Both non-retained collectors have raw invalid UTF-8 and overflow precedence regressions.
- Medium, patched. PG2 runs its credential guards before exact JSON validation and binds hashes only after both pass.
