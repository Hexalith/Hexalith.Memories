---
title: 'DW-206 — Protect live embeddings from retry bursts'
type: 'feature'
created: '2026-12-03'
status: 'done'
baseline_commit: '860ad0b6eaf54f7106389acd7fe470983cbdfc08'
route: 'dispatch'
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Both retry workers drain the same embedding queue without measuring live traffic, so recovery work can starve live ingestion.

**Approach:** Add opt-in per-tenant retry admission based on the actual live consumption in the existing embedding actor. Coordinate the worker cadence and starvation budget in the tenant-owned retry store so multiple replicas see one decision for a due tick. Preserve the existing queue and per-unit scheduling safeguards.

## Boundaries & Constraints

- Reuse the Story 9.2 Task 8.5 policy: strictly above 80% live usage skips ten due ticks, then allows one record once and emits debug event 9174. Reset the budget only after a nonempty, valid dequeue accepted by the current grant. A provider cooldown is not live demand and must not spend that starvation override. Backlog strictly above 1000 makes the next interval five times its baseline, returning to baseline when it recovers.
- Preserve the shared quota, actor snapshot shape, and persisted workflow/activity payload and call sequences. Keep default operation unchanged until the operator drains old workers and enables the added policy across upgraded replicas. Enabled workers must never fall back to unguarded dequeue on unavailable state. The authorized scheduled hardening is not evidence that a production threshold fired.
- An expired, replaced, cancelled, or tenant-erased grant cannot authorize a worker to schedule. Existing per-record workflow authority and tenant erasure fences remain in force. Do not silently duplicate the item as DW-293.

</frozen-after-approval>

## Code Map

- `Actors/EmbeddingRateLimiterActor.cs` and `Activities/Ingestion/GenerateEmbeddingActivity.cs` under Server own the per-tenant window and permit call. The retry activity invokes the latter in process; the supported classification seam does not require workflow JSON changes.
- `NaturalLanguage/NaturalLanguageEmbeddingRetryHostedService.cs` and `FailedNaturalLanguageEmbeddingRegistry.cs` own discovery, safe selection and the worker interval. `Ingestion/TenantIngestionOwnership.cs` supplies atomic Redis ownership, and existing per-unit workflow fences stay independent.

## Tasks & Acceptance

- Given a real Dapr actor, when live and retry permits, a reset/elapsed window and provider cooldown are exercised, then the live count and cooldown are correctly distinguished and the total quota stays unchanged.
- Given two workers and a busy tenant plus a healthy tenant, when they contend for due ticks, then there are exactly ten busy skips followed by one scoped record on the next tick, and the healthy tenant can dequeue independently. Given an empty selection, stale acknowledgement or tenant erasure, then the caller cannot gain schedule authority and the skip budget is not incorrectly cleared.
- Given backlog crosses 1000 and returns, when ticks run under the enabled policy, then the delay follows the five-times and baseline limits. Given the policy is disabled or enabled state fails closed, then respectively existing behavior is preserved or no unguarded retry is scheduled.

## Implementation Notes

- Story 9.2 is historical-reference-only except for the narrow Task 8.5 threshold policy rechecked against current source. No sprint status change. The existing public actor fields describe shared budget and cooldown, not separated live consumption. The worker is enabled by default on multiple deployment replicas and the existing Redis lease is per workflow record.
- Remediation checklist applies to the retry admission/redis writes and existing dispatch. Verify scope, grant fencing, stale or duplicate requests, and unchanged tenant erasure behavior.
- Use the existing `NaturalLanguage` options section. Keep the new setting off by default, with no manifest change or operational rollout in this item. Non-serialized retry-origin data may travel through the activity's in-process call. Do not lose existing workflow trace linkage.
- A worker must atomically acknowledge the exact current grant after selecting valid scoped records and before it schedules. A worker holding a stolen or expired grant must not dispatch. Keep provider cooldown separate from strictly-more-than-80% live permit pressure. Reuse production Redis/Dapr fixtures and include focused negative evidence on the shared store for cross-tenant scope and erased tenants.
- The main checkout already has unrelated staged-free edits in the deferred-work ledger and archive. Do not edit either ledger, stage files, or commit from the implementer subagent. Commit and ledger closure follow parent review. Use `run-with-temp` for ad hoc verification jobs.

## Implementation evidence

- **Rollout** — `NaturalLanguage:RetryBackpressureEnabled` defaults to false. Enable it across upgraded replicas only after legacy retry workers have drained. Disabled activity calls continue using the legacy permit operation and the actor keeps only its existing durable quota key. An actor activation change or active mixed permit window is unavailable for retry admission until it expires or is reset. While enabled, workers still poll at the baseline so healthy tenants are not delayed by a different tenant's backlog. Redis stores each tenant's due time using the strict 1000-record watermark and restores baseline eligibility from the last due start after backlog recovery. The configured live queue cap itself defaults to 1000. These tests are functional hardening evidence, not evidence that a production threshold fired.
- **Remediation runtime applicability** — ownership and dedup (category 3) apply to the tenant admission hash, exact acknowledged retry records, per-unit scheduling lease, and tenant/unit erase fences. Selection acknowledges a qualified subset without spending skip debt. The atomic Redis commitment requires a current grant and an exact durable unit lease after the worker reads prior workflow state and fresh pressure. It does not make the ensuing Dapr call atomic with Redis. No workflow/activity registration, child-workflow dispatch, migration, or rollback sequence changed. File reconciliation remains part of parent review.
- **Attached tenant-isolation evidence** — `EmptyStaleCancelledOrErasedGrantsCannotAuthorizeDispatch` presents the same unit ID under another tenant, rejects a foreign grant and expired/replaced/cancelled grants, verifies the erasure fence rejects scheduling before the owned admission hash is removed, and checks the other tenant's persisted payload remains intact. `WorkerLosingGrantBeforeTerminalHistoryPurgeCannotMutateOrSchedule` replaces the grant after the worker took the per-unit lease and proves there is no Dapr purge or schedule, the replacement grant and queue item survive, and the known-unsent lease is cleared. `EnabledWorkerFailsClosedForUnavailableActorOrStoreWhileHealthyTenantSchedules` shows unavailable pressure and corrupted admission state never enter unguarded dispatch. Additional Redis cases prove a single override past invalid/occupied heads, unchanged starvation debt on fresh pressure or cooldown, a healthy tenant progressing during a stalled workflow completion, and worker cadence recovery without resetting the due time.

The review follow-up verified a private `git archive HEAD` plus the DW-206 paths with the existing Builds props and direct EventStore archive. The two Release test projects built with no warnings or errors. The test runner commands below are relative to that checkout.

```bash
dotnet tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Actors.EmbeddingRateLimiterActorTests -class Hexalith.Memories.Server.Tests.Activities.Ingestion.GenerateChunkEmbeddingsActivityTests -class Hexalith.Memories.Server.Tests.Activities.Ingestion.GenerateEmbeddingActivityTests -class Hexalith.Memories.Server.Tests.NaturalLanguage.NaturalLanguageEmbeddingRetryHostedServiceTests
dotnet tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Ingestion.RetryBackpressureIntegrationTests
dotnet tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -method '*ExactRetryAdmissionRejectsRecordReplacementDuringDescriptionOrEmbedding'
dotnet tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -method '*LiveAndRetryPermitsShareQuotaWithoutConfusingPressureAndCooldown'
```

Result on 2026-12-03. Server unit tests passed 61 of 61. The Redis-backed admission suite passed 10 of 10 using the existing fixture's owned-native mode with a disposable Redis Stack endpoint, after the initial Testcontainers resource-reaper initialization timed out. The actual queued retry activity test passed all three cases, including enabled-mode permit classification. The live Dapr actor test passed. The pre-existing comparative performance skip `BatchVsSingleIngest_ShouldNotStarveRealTimeTenant` was not part of this focused rerun.

## Review Triage Log

- High, fixed: An exact, current Redis grant and durable unit lease jointly authorize the record before any Dapr history mutation. The authorized operation is a durable dispatch commitment; an unresolved remote result retains the unit lease rather than assuming it was not submitted.
- High, fixed: Stale or replaced grants cannot purge prior terminal history. The late-replacement test explicitly supplies a terminal predecessor.
- Medium, fixed: Recheck complete, fresh pressure before every committed record. A cooldown or newly busy normal grant no longer spends debt.
- Medium, fixed: Process up to four enabled tenants independently with per-tenant bounds. Healthy-tenant progress is tested while another worker stalls or waits for completion.
- Medium, fixed: The pre-dispatch grant lasts 15 seconds and renewal is tied to exact authorizations, not multiplied by a configured maximum batch size.
- High, fixed: Atomically accept the still-owned subset of a read-only selection. Invalid or orphaned records cannot poison valid following records.
- Medium, fixed: Look beyond invalid or occupied heads and spend the override only at an exact eligible commitment. The explicit test checks only one such commitment.
- Medium, fixed: Recovered backlog uses the original start plus baseline instead of waiting for an outstanding five-times deadline. The worker test uses a nondefault interval and does not reset due time.
- Medium, fixed: The default-off actor uses only the existing durable quota state for permits, reset and cooldown.
- Medium, fixed: Pressure accounting is activation-local, so no additional retained Dapr actor key requires tenant erasure. Mixed or newly activated windows defer retry admission until current.
- Medium, fixed: Enabled chunk and actual queued-activity tests cover both classified call sites. Cross-replica Redis evidence and independent real-Dapr actor proof retain the correct distinction between these test scopes.
- Low, fixed: The operator runbook documents coordinated enablement, mixed windows, tenant cadence, and rollback without removing a live lease.
- The edge-case and verification lenses independently confirmed the above orphan-head, late-cooldown, grant, cadence, retention and activity-routing defects. Redis regressions prove those paths on final source. No production rollout or comparative performance claim is made.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant embedding actor selection and guarded Redis keys for queue admission, unit dispatch, and tenant/unit erasure.

**Tests:** `RetryBackpressureIntegrationTests.EmptyStaleCancelledOrErasedGrantsCannotAuthorizeDispatch`, `RetryBackpressureIntegrationTests.TwoWorkersShareTenSkipsAndOneOverrideWhileHealthyTenantSchedulesIndependently`, `RetryBackpressureIntegrationTests.WorkerLosingGrantBeforeTerminalHistoryPurgeCannotMutateOrSchedule`.

**Command:** `dotnet tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Ingestion.RetryBackpressureIntegrationTests` against the dedicated local Redis Stack fixture.

**Result:** 10 passed. A foreign grant, erased tenant, and expired or replaced grant could not authorize dispatch or purge prior workflow history. The same record ID under the independent tenant retained its payload and that tenant could still schedule.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-206-tenant-retry-backpressure.md`
- `docs/operations/rate-limiting.md`
- `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateChunkEmbeddingsActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs`
- `src/Hexalith.Memories.Server/Actors/EmbeddingLivePermitWindow.cs`
- `src/Hexalith.Memories.Server/Actors/EmbeddingRateLimiterActor.cs`
- `src/Hexalith.Memories.Server/Actors/EmbeddingRetryPressure.cs`
- `src/Hexalith.Memories.Server/Actors/IEmbeddingRateLimiterActor.cs`
- `src/Hexalith.Memories.Server/Actors/RateLimiterLogic.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/IFailedNaturalLanguageEmbeddingRegistry.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/NaturalLanguageDescriptionOptions.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/NaturalLanguageEmbeddingRetryHostedService.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/RetryBackpressureGrant.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/RetryBackpressureStore.cs`
- `src/Hexalith.Memories.Server/NaturalLanguage/RetryNaturalLanguageEmbeddingActivity.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/NaturalLanguageErasureIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RateLimitingIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryBackpressureIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/GenerateChunkEmbeddingsActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/GenerateEmbeddingActivityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Actors/EmbeddingRateLimiterActorTests.cs`
