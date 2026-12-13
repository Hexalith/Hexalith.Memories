---
title: 'DW-277 scenario A: queue NL retries for Dapr-wrapped model-unavailable failures'
type: bugfix
ticket: ''
created: '2026-12-12'
status: built
baseline_revision: '0fbdf89c0a66173467b71ae2c85f8824a057076b'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - docs/dev/ingestion-workflow-determinism.md
  - _bmad/custom/story-scope-guard.md
  - _bmad/custom/story-phase-ledger.md
  - _bmad/custom/epic-ac-verification.md
  - _bmad/custom/remediation-runtime-checklist.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Deferred item DW-277 scenario A ("LLM transient failure → `Queued`") does not work under real Dapr. `IngestionWorkflow` catches only the raw `NaturalLanguageDescriptionUnavailableException`, but Dapr delivers activity failures as `WorkflowTaskFailedException` whose `FailureDetails.ErrorType` names the original type. So when the model is unavailable the unit fails and compensates instead of being queued for NL retry. The existing unit test throws the raw exception and hides this.

**Approach:** Also catch a `WorkflowTaskFailedException` whose failure details identify `NaturalLanguageDescriptionUnavailableException`. Route it to the existing queue-for-retry branch. Gate this behind a new replay-safe patch `memories-nl-description-unavailable-wrapped-retry-v1` so in-flight histories replay consistently. Document the patch, then record a dated DW-277 ledger note. DW-277 stays open because scenarios B and C remain blocked.

**Success signal:** A wrapped model-unavailable failure on a patched history returns `Indexed` with NL status `Queued`, and the queue activity is called exactly once.

## Boundaries & Constraints

**Always:** Keep the orchestration replay-safe: no new I/O, clock, or random calls in the orchestrator. Call `context.IsPatched` only on the wrapped NL-unavailable failure path. Match the error type ordinally against the type's `FullName`, or with `IsCausedBy<T>()`, mirroring `TryGetProviderRateLimitDeadline`. Keep the raw-exception catch unchanged. Reuse the existing queue activity call, `nlStatus = Queued`, and log line unchanged. Write tests with Shouldly and NSubstitute, with no `using Xunit;`.

**Never:** Do not widen the catch to other `WorkflowTaskFailedException` error types. Do not change `QueueNaturalLanguageEmbeddingRetryActivity`, its registration, the retry options passed to the NL description activity, or the V1 contracts. Do not implement scenarios B or C (NL index-side fault injection and the durable failure contract). Do not close DW-277 or edit other ledger entries. Do not touch the pre-existing dirty paths.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| A-1 | Wrapped + patched | Event source; NL description activity fails with `WorkflowTaskFailedException` whose `ErrorType` = `NaturalLanguageDescriptionUnavailableException` FullName; `IsPatched(new id)` = true | Result `Indexed`, NL status `Queued`; queue activity received once; NL index activity not called; syntactic index metadata `event.naturalLanguageEmbeddingStatus` = `Queued` | Failure swallowed into degraded path |
| A-2 | Wrapped + unpatched (legacy history) | Same failure; `IsPatched(new id)` = false | Legacy behavior: `RunAsync` throws the same `WorkflowTaskFailedException`; queue activity not called | Propagates to existing failure/compensation path |
| A-3 | Wrapped, different error type | `ErrorType` = another type (e.g. `System.InvalidOperationException`); patched | `RunAsync` throws the same exception; queue activity not called | Propagates |
| A-4 | Raw exception (existing) | Raw `NaturalLanguageDescriptionUnavailableException` | Unchanged: `Queued` | Existing test stays green |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` -- L30-33 patch constants (`ExtractionRetryClassificationPatch` pattern). L253-303: Event-gated NL block. The `catch (NaturalLanguageDescriptionUnavailableException)` at L279 holds the queue-for-retry body to reuse. L893-903 `TryGetProviderRateLimitDeadline`: the ErrorType ordinal / `IsCausedBy` matching idiom to mirror.
- `src/Hexalith.Memories.Server/NaturalLanguage/NaturalLanguageDescriptionUnavailableException.cs` -- the type to match. Namespace `Hexalith.Memories.Server.NaturalLanguage`. Do not change it.
- Dapr.Workflow 1.19.1 `WorkflowVersionTracker.RequestPatch` (decompiled): returns true when the patch is in history or the code is not replaying, and records it per turn. Evaluating it on the failure path therefore makes new failures take the new branch. Histories that already replayed a legacy failure keep the legacy branch.
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowDualEmbeddingTests.cs` -- `CreateEventInput`, `CreateMockContext`, `SetupHappyPathIncludingNl` helpers. L73-108 is the raw-exception test, which stays as is. On an NSubstitute `WorkflowContext`, `IsPatched` returns false unless configured.
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs` L1790-1830 -- precedent for `IsPatched(...).Returns(...)` and `WorkflowTaskFailedException`/`WorkflowTaskFailureDetails` construction (DW-217).
- `docs/dev/ingestion-workflow-determinism.md` -- section "Work admission and provider timers" (L70-93) lists patches. Add the new patch there or in a sibling paragraph.
- `_bmad-output/initiative-memories/deferred-work.md` L1782-1788 -- DW-277 entry. Append one `note:` line after L1788.
- `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs` L50 -- the queue activity is already registered. No change.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` -- add the const `NaturalLanguageUnavailableWrappedRetryPatch = "memories-nl-description-unavailable-wrapped-retry-v1"`. Add the private static helper `IsNaturalLanguageDescriptionUnavailable(WorkflowTaskFailedException)` (ordinal FullName or `IsCausedBy<T>`). Change the catch to `catch (Exception ex) when (ex is NaturalLanguageDescriptionUnavailableException || (ex is WorkflowTaskFailedException wrapped && IsNaturalLanguageDescriptionUnavailable(wrapped) && context.IsPatched(...)))`, or use an equivalent second catch that shares one queue body. Update the block comment. -- This fixes the production gap without duplicating the queue body.
- [x] `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowDualEmbeddingTests.cs` -- add tests for A-1, A-2, and A-3 (a `[Theory]` or separate `[Fact]`s). Assert the result/exception identity, `Received(1)`/`DidNotReceive` on the queue activity, and that the NL index activity is not called in A-1. -- These prove the matrix.
- [x] `docs/dev/ingestion-workflow-determinism.md` -- document the new patch: what it gates, legacy behavior for unpatched histories, and the matching rule. -- This doc is mandatory for workflow edits.
- [x] `_bmad-output/initiative-memories/deferred-work.md` -- after the commit subject is known, append `note: 2026-12-12 — ...` to DW-277. The note states that scenario A's wrapped-exception retry gap is fixed (cite the commit subject), and that B/C remain blocked: they need an integration fault-injection seam for `IndexNaturalLanguageSemanticActivity` plus a durable NL index failure contract. Keep `status: open`.

**Acceptance Criteria:**
- WHEN a patched ingestion history receives a Dapr-wrapped `NaturalLanguageDescriptionUnavailableException` from the NL description activity, the system shall queue the unit for NL retry once and complete with NL status `Queued`.
- WHEN an unpatched history receives the same wrapped failure, the system shall preserve the legacy failure behavior.
- WHEN the wrapped failure names any other error type, the system shall propagate it unchanged.
- WHEN the determinism guard and Server tests run, the system shall report zero failures.

## Implementation Notes

- 2026-12-12: Implemented the golden-shape filter (`catch (Exception ex) when ...`) sharing the original queue body; helper `IsNaturalLanguageDescriptionUnavailable` mirrors `TryGetProviderRateLimitDeadline` (ordinal `FullName` or `IsCausedBy<T>`). Tests A-1/A-2/A-3 added to `IngestionWorkflowDualEmbeddingTests`; A-1 also asserts `IsPatched` is evaluated once, A-3 asserts it is never evaluated for other error types. Mutation check: against the baseline workflow source, A-1 and A-2 fail; with the fix, all pass.
- The DW-277 ledger note cites the proposed commit subject `fix(ingestion): queue retries for wrapped model-unavailable failures for DW-277`; no commit was made by the implementer.

- 2026-12-12 verification after the review patches:
  - `dotnet build tests/Hexalith.Memories.Server.Tests --configuration Debug` gave 0 warnings and 0 errors.
  - The focused lane (DualEmbedding + IngestionWorkflow + DeterminismGuard, `-parallel none`) ran 101 tests: 0 failed and 0 skipped.
  - Full Server.Tests ran 4330 tests with 3 failures. All 3 also fail on the baseline source, as the implementer confirmed by swapping the baseline back in, so they are unrelated to this change:
    - `PersistedActorWireNameTests` ×2: `RateLimitState` gained `ProviderNotBeforeUtc` in 45caa16c.
    - `DirectoryIngestionEndpointE2ETests.PostDirectory_WhenSchedulingFailsAfterClaimCheck_ShouldReturnStructuredFailureAndDeletePayload`.
  - AC4 ("zero failures") holds for this change's lanes. The 3 failures are outside this item's scope.
  - The `tests/tooling/workflow-replay-9-2` replay check builds pinned historical revisions (`OLD`/`NEW` SHAs), so this change does not affect it. It was not rerun (it needs Docker and daprd 1.19.1).

## Plan Change Log

## Review Triage Log

Pass 1 (2026-12-12, lens: quick). Verdicts: high 0, medium 0, low 5, false 1, maybe-false 0.

| # | Finding | Verdict | Route | Evidence / action |
|---|---------|---------|-------|-------------------|
| 1 | The `IsCausedBy<T>()` disjunct in `IsNaturalLanguageDescriptionUnavailable` is untested | low | patch | Real: all wrapped tests use `FullName`, so removing the disjunct would keep them green. Action: add an assembly-qualified `ErrorType` variant of A-1. |
| 2 | Remediation checklist Category 1 (activity registration) has no executed proof | low | accepted blocker | The registration is unchanged pre-existing code (`MemoriesWorkflowRegistration.cs` L50, read 2026-12-12). A-1 executes the workflow→activity dispatch. An executable registration assertion needs Dapr-internal `IWorkflowsFactory`/`TaskIdentifier`. Blocker: owner is DW-277 (open). Consequence: a registration regression would surface only at runtime. Reopen trigger: the DW-277 integration fault seam lands, enabling the Tier-2 scenario A proof under real Dapr. |
| 3 | Story-phase-ledger audit (Change Log, File List, C4 ticket join) missing | false | reject | This is freeform deferred-work, not a canonical Memories story. Workflow scoping states that a freeform request or generated spec confers no ledger governance. Verification evidence is recorded in Implementation Notes. |
| 4 | Ledger note cites a proposed commit subject that does not exist | low | patch | Real: the cited subject differs from the commitlint-validated final subject. Action: cite `fix(ingestion): queue retries for wrapped model-unavailable failures for DW-277`. |
| 5 | Ledger note could be read as closing all of scenario A | low | patch | Real: the Tier-2 proof and retry-completes-on-next-tick are still unproven. Action: state this in the note. |
| 6 | Doc replay guarantee lacks the SDK version it was verified against | low | patch | Real: it relies on `WorkflowVersionTracker.RequestPatch` semantics in Dapr.Workflow 1.19.1. Action: add a verified-against note and a re-verify-on-upgrade caveat. |

## Design Notes

Historical Context Classification: Story 9.2 Task 5.3 / the DW-277 origin text is `historical-reference-only`. The DW-217 extraction retry patch (`d9716d9e`) is `current-narrow-pattern`, re-verified at L775-822 and in tests at L1790-1830. Slice Proof: one independently demonstrable outcome (scenario A under real Dapr failure wrapping). Scenarios B and C are explicitly out.

Epic AC Verification (verified 2026-12-12 against `0fbdf89c`):

| Claim | Class | Evidence | Verdict |
|---|---|---|---|
| "Scenario A: LLM transient failure → `Queued`" works | Behavioral | `IngestionWorkflow.cs` L279 catches only the raw type; Dapr `GrpcProtocolHandler` sets `ErrorType = ex.GetType().FullName` and surfaces `WorkflowTaskFailedException` | corrected (gap fixed here; ledger note records it) |
| "Requires NSubstitute-replaceable DAPR Conversation client + fault injector for `IndexNaturalLanguageSemanticActivity`" | Existence | No per-activity NL index fault seam in integration topology (DW-277 note 2026-11-24) | confirmed — B/C stay blocked |

Remediation runtime checklist: this change touches Dapr workflow orchestration. Category 1 (activity registration) applies: `QueueNaturalLanguageEmbeddingRetryActivity` is registered (`MemoriesWorkflowRegistration.cs` L50), and test A-1 exercises its dispatch. Categories 2-4 do not apply (no child workflows, cleanup/dedup ownership, or migration/rollback changes). Category 5 is covered by the commit file list.

Patch golden shape:

```csharp
catch (Exception ex) when (ex is NaturalLanguageDescriptionUnavailableException
    || (ex is WorkflowTaskFailedException wrapped
        && IsNaturalLanguageDescriptionUnavailable(wrapped)
        && context.IsPatched(NaturalLanguageUnavailableWrappedRetryPatch)))
```

Put the type check before `IsPatched` so the patch is recorded only on that failure path.

## Verification

**Commands:**
- `dotnet build tests/Hexalith.Memories.Server.Tests --configuration Debug` -- expected: 0 warnings, 0 errors
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Workflows.IngestionWorkflowDualEmbeddingTests -class Hexalith.Memories.Server.Tests.Workflows.IngestionWorkflowTests -class Hexalith.Memories.Server.Tests.Architecture.IngestionWorkflowDeterminismGuardTests -parallel none -noLogo` -- expected: all pass
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -noLogo` -- expected: full Server.Tests pass (report any pre-existing environmental failures separately)
