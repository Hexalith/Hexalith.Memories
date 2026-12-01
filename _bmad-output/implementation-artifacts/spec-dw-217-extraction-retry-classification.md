---
title: 'Classify extraction retry failures for DW-217'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
---

<frozen-after-approval reason="human-owned intent">

## Intent

Stop retrying permanent Kreuzberg validation failures in the ingestion extraction activity. Continue retrying OCR and unclassified extraction failures with the ingestion settings captured for the workflow.

Given an extraction failure, when the workflow selects the retry classification patch, then only the exact persisted Kreuzberg validation type stops retrying and the failed-unit record reports the retries already made. Given an existing history on the original path, when the patched worker replays it, then the original extraction call and retry schedule still apply.

</frozen-after-approval>

## Implementation Notes

- `IngestionWorkflow` uses one Dapr patch marker at the existing extraction call site. The original activity name, input and SDK retry options are preserved on the original path. The patched path uses the same registered activity with single attempts and durable backoff timers under the captured attempt limit, first interval, coefficient and cap.
- Dapr Workflow 1.19.1 serializes the exception's full type name without assembly qualification. Its `IsCausedBy<T>` returned false for a Kreuzberg validation failure in the isolated worker. Ordinal equality against the exact wire type identifies the permanent failure. The original workflow failure handling still runs, including counter cleanup and failed-unit persistence.
- The existing procedure requires paused intake and verified workflow drain through a rollout. The patch retains the original path for older histories. [Upgrade procedure](../../docs/operations/upgrade-migration.md)
- Remediation runtime checklist category 1 applies to the extraction dispatch and has focused durable activity and workflow verification. The change retains the existing activity registration and failure compensation.
- The disposable replay in `bash artifacts/dw-217-replay.sh` used the pinned Dapr 1.19.1 SDK and runtime, Redis 7.4, and fixture-owned placement and scheduler. Native Kreuzberg validation scheduled one activity and no timer on the patched path. The historical validation history retried on the replacement patched worker and ended with three activity schedules and two timers. Injected typed OCR on the patched path became `Stalled` under the old worker and automatically resumed under the next patched worker, completing its three-attempt policy with two timers. The test recorded persisted history and terminal status. Logs are retained under `artifacts/dw-217-*`.
- The team’s isolated AppHost baseline reached a healthy `memories` resource and stopped successfully before the ingestion workflow change.
- A Debug source-reference build of `tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj` ran with `-m:1 --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true` under `run-with-temp`. Direct xUnit execution selected `IngestionWorkflowTests`, `IngestionWorkflowDualEmbeddingTests`, `ContentExtractionClientTests` and `ExtractContentActivityTests` using `-class` for each suite. All 87 cases passed with zero skips, and the build reported zero warnings and errors.

- `bash artifacts/dw-217-production-path.sh` built the production Server by source reference. It dispatched the actual `IngestionWorkflow`, `CheckIdempotencyActivity`, `ExtractContentActivity` and `PersistFailedUnitActivity` on an isolated Dapr 1.19.1 runtime with Redis 7.4, placement and scheduler. The disposable fixture supplied counter and case-activity delegates. It let an empty payload pass the entry validator in the validation case so native Kreuzberg could reject it, and injected the typed OCR error through the extraction client. The workflow recorded `Failed` with one extraction attempt, zero timers and zero stored retries for validation. OCR recorded three attempts, two timers and two stored retries. Both real failed-unit hashes recorded `extracting` and `WorkflowTaskFailedException`, and both case sorted-set memberships existed. The representative replay above supplies worker-replacement evidence. Local runs and reproducer are retained under `artifacts/dw-217-*`.

## Review Triage Log

- Patched the backoff arithmetic scope after review. The new extraction branch caps the delay before converting to ticks and respects the last representable workflow time. Previously admitted embedding histories use their original backoff calculation.

- Medium, patched. Patched exhaustion and terminal timer refusal now persist the completed retry count. Focused cases distinguish zero retries at the time ceiling, three retries on a four-attempt policy, and historical reporting on the original path.
- Medium, patched. The recovery runbook records the observed rollback stall, the existing pause and drain gate, and recovery under a compatible worker. The isolated production workflow dispatch proves the new behavior end to end through failed-unit persistence.
- Low, patched. The recovery runbook distinguishes refetching a corrected URL from submitting replacement bytes for a non-URL source.
- Medium, resolved using the existing operator signal. The production dispatch confirms both failed-unit error codes remain `WorkflowTaskFailedException`. The runbook tells operators to look for `KreuzbergValidationException` in the extraction activity diagnostics.
