---
title: 'Keep authenticated metadata on loopback for DW-820'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Keep authenticated C1.15 and C1.16 metadata requests on the fixed Dapr loopback endpoint even when the caller has proxy settings or receives an HTTP redirect. Preserve bounded response collection, constant safe failures, the existing packet contract, and independent verification of historical command declarations.

</frozen-after-approval>

## Implementation Notes

- Remediation runtime checklist is out of scope for this read-only probe. The deferral is based on the collector review, with no inherited epic acceptance claims.
- Both collectors build the exact command in one existing helper. BusyBox sends a single HTTP/1.0 request to fixed loopback and rejects redirects and unsuccessful or unsupported responses. Credential controls are refused before opening the socket. The standalone linkage tool retains its separately declared transport.
- The receipt reader recognizes the new exact declaration alongside the two historical generations and preserves per-capture generation consistency. Both bounded generations use strict selected-Pod verification.
- The native transport fixture passed under Ubuntu BusyBox 1.37 using a disposable loopback server. It exercised proxy environment settings, redirect refusal, malformed framing, overflow, the exact body cap, token echo and control-byte refusal. A separate digest-pinned Alpine BusyBox replay passed positive, redirect and overflow cases inside an isolated container.
- A disposable authenticated request with the exact helper against digest-pinned Dapr 1.18.1 returned the expected app identity and runtime version. The exact command-declaration suite passed 23 tests.
- Six focused collector, linkage and stream-reader checks passed, including the PG1 lowercase route, C1.16 PG2, and strict inspection of an actual PG2 C1.15 retained capture.
- Review verification confirmed the 8 KiB header limit accounts for each wire byte and refuses NUL. The timed socket process becomes the bounded body reader, so partial-body stalls close cleanly with no output. The separate disposable proxy and redirect sink recorded zero requests. The Ubuntu suite, 23 strict declaration tests, four pinned Alpine synthetic cases, and the authenticated Dapr 1.18.1 replay passed after these changes.

## Review Triage Log

- Medium, patched. An exhausted header budget cannot start another read. The fixture keeps the stream open at the exact cap and verifies refusal.
- Medium, patched. The header reader counts every byte and refuses NUL before handling any fields.
- Medium, patched. The socket process executes the bounded body read directly, so the probe timeout also stops a stalled body. The refusal exposes no transport diagnostics.
- Low, patched. The command contract documents the BusyBox prerequisite for native fixture execution.
- Medium, patched. Separate sinks receive zero proxy or redirect requests in the regression.
