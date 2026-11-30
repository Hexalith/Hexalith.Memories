---
title: 'Bound authenticated C1 metadata responses for DW-814'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Both C1 metadata collectors buffer the authenticated response on the target before the local byte limit applies. Bound the response inside the target process, preserve successful metadata and safe failure behavior, and prove the limit by executing the actual probe against a disposable HTTP fixture.

</frozen-after-approval>

## Implementation Notes

- `tools/verify-access-telemetry-c1.ps1` and `tools/access-telemetry-c1-component-backend.ps1` invoke the same unbounded shell probe for C1.15 and C1.16. The two attended deferrals describe the same response bound and have been assigned DW-814.
- The remediation checklist has no applicable dispatch, cleanup, or rollback category. This change is to read-only collection. Existing qualification receipts remain historical evidence.
- Both collectors cap the native stream at the limit plus one byte before command substitution. Base64 preserves the byte count for trailing newlines and binary data. The exact-command readers handle both historical and bounded probe declarations.
- The focused collector fixtures passed two methods. The pinned Alpine BusyBox replay passed one method and observed early cutoff of a streamed 16 MiB body. The strict command reader passed 23 tests, and the PG2 fixture parsed the actual retained capture with the new command.

## Review Triage Log

- Medium, patched. The declaration contract now documents the exact argument for both current and historical receipts.
- High, deferred. The inherited BusyBox transport can forward the runtime credential on redirects and when a proxy is configured. Both findings were reproduced with a synthetic credential in a network-isolated image.
- Medium, deferred. The inherited shell capture can erase an embedded NUL before JSON parsing. The new regression proves that binary padding cannot bypass the byte cap. Exact preservation of in-limit response bytes needs its own change.
