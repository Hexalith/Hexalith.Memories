---
title: "Expire the tenant telemetry representation mapping"
ticket: 38
status: done
interactive: true
review: "medium"
baseline_revision: "9793896cb39e93581307e7317acd49b11ae3b699"
---

## File Scope

Allowed files for this story:

- `src/Hexalith.Memories.Server/Telemetry/Retention/*.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/*.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-27 | create-story | Adopt the ledger for ticket `34.38`. Start at the accepted handoff. Require cross-owner denial, conditional removal and restart proof. | New `TelemetryRetentionTests` scope `0 -> 0` test methods (phase `+0`, cumulative `+0`; class did not exist at `9793896cb39e93581307e7317acd49b11ae3b699`, so `-list tests` was not run against the absent class). | matched 1/1 against `9793896cb39e93581307e7317acd49b11ae3b699` (result artifact only) via `git diff --name-status --no-renames -z 9793896cb39e93581307e7317acd49b11ae3b699 --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-27 | dev-story | Govern access and require durable empty proof, conditional removal and verified readback. | `TelemetryRetentionTests` `0 -> 16` test methods (phase `+16`, cumulative `+16`, external `+0`) via `DiffEngine_Disabled=true dotnet exec "$dll" -list tests -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests` (16 test cases passed). | matched 13/13 against `9793896cb39e93581307e7317acd49b11ae3b699` (1 modified + 12 untracked) via `git diff --name-status --no-renames -z 9793896cb39e93581307e7317acd49b11ae3b699 --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-27 | code-review | Bound the verified version across restart and sanitized simultaneous cancellation and provider failure. | `TelemetryRetentionTests` `16 -> 17` test methods (phase `+1`, cumulative `+17`, external `+0`) via `DiffEngine_Disabled=true dotnet exec "$dll" -list tests -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests` (17 test cases passed Debug and Release). | matched 13/13 in-scope files plus 9 declared exclusions (22 total against `9793896cb39e93581307e7317acd49b11ae3b699`; 13/13 against `2a1431bc7e9392a18a0376e6df5949e76cc98c22`) via `git diff --name-status --no-renames -z` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-27 | code-review | Apply 11 confirmed review patches: allow 1s local-to-trusted-clock future skew on `EmptyVerifiedAtUtc`, align `RetentionScenario.Store` with `DaprReadModelStore`/`IReadModelConditionalEraser`, add real `DaprReadModelStore` TTL/CAS/multi-tenant survival, cached artifact freshness, Category 3 concurrent-worker race, default DI capability/auth, and negative receipt/proof/handoff tests, and reconcile Epic AC Verification, C1 exclusions, C2 ledger commands, proof anchors, and C1–C6 readiness audit. | `TelemetryRetentionTests` `17 -> 22` test methods (phase `+5`, cumulative `+22`, external `+0`) via `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -list tests -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests` (22 test cases passed Debug and Release; full Release `Hexalith.Memories.Server.Tests` assembly 4,970 test cases passed). | matched 14/14 in-scope files plus 9 declared exclusions (23 total against `9793896cb39e93581307e7317acd49b11ae3b699`; matched 14/14 against `2a1431bc7e9392a18a0376e6df5949e76cc98c22`) via `git diff --name-status --no-renames -z 9793896cb39e93581307e7317acd49b11ae3b699 --` and `git ls-files --others --exclude-standard -z`. |

2026-12-27. `built` → `done` for Story 34.38 via `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" mark 34.38 done`. [Final Acceptance](#final-acceptance-2026-12-27) verified green `main` CI on `a276183a`, refreshed the stale `MarkerKeyReference` anchor (`56`/`58` → `64`/`66`) in `tickets.toml:176` (resolving that deferral in `deferred-work.md` while retaining both runtime follow-ups), reconciled 15/15 in-scope paths plus 9 declared `2a1431bc` exclusions against `9793896cb39e93581307e7317acd49b11ae3b699`, and confirmed `done` in the result and on the board.

## File List

- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md`
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/IRetainedTelemetryPartition.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/IRetentionPurgeStream.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryHandoff.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryLocator.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryLocatorUse.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryPurgeReceipt.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryPurgeStage.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryRetention.cs`
- `src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryRetentionResult.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/RetentionScenario.cs`
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/TelemetryRetentionTests.cs`

### File List Exclusions

- `references/Hexalith.AI.Tools` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.CiCd` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.Commons` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.EventStore` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.FrontComposer` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.McpCli` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.Platform` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.PolymorphicSerializations` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.
- `references/Hexalith.Tenants` — owner: Jérôme Piquot; upstream commit `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (`build: sync local changes via /pushall`) updated submodule pin only, outside Story 34.38 scope.

## Dev Notes

### Epic AC Verification

Verified 2026-12-27 against `main` at `2a1431bc7e9392a18a0376e6df5949e76cc98c22` (source unchanged from `baseline_revision` `9793896cb39e93581307e7317acd49b11ae3b699`).

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| "AccessTelemetryLifecycleBootstrapService currently loads marker-key material" | Existence/location | `rg -n "MarkerKeyReference" src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/AccessTelemetryLifecycleBootstrapService.cs` | Lines 64 and 66 resolve `options.MarkerKeyReference` (drifted +8 lines from `56` and `58` recorded at `8c7c1e96`). Refreshed `tickets.toml:176` to lines `64` and `66` at `a276183a` and resolved the anchor deferral in `_bmad-output/initiative-memories/deferred-work.md` during Story 34.38 closure; `archive-v6/epics.md:8261` remains read-only archive history. | `corrected` |

## Verification & AC Proof

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| :--- | :--- | :--- | :--- |
| operator artifact enumerates its readers | `TelemetryRetention.cs:35-54,145`, `TelemetryLocator.cs:22-27` | `OnlyAnEnumeratedRetentionWorkerCanResume`, `ExpiringAuthorityDuringTheSweepStopsBeforeAnyReceipt`, `MissingForeignOrMalformedLocatorCannotBeUsedAsProof`, `UnenrolledWorkerInvalidArtifactCachedFreshnessAndClockRegressionFailClosed` | Only an enrolled local workload with `OperatorScoped = true`, exact `RetentionAccounting` operation, fresh AD-5 artifact window, current scope, and `Locator.Readers` grant reaches the target. Expiry cancels the linked token and stops work; cached freshness truncates `authorizedUntilUtc`. |
| every use is recorded against the governed retention period | `TelemetryRetention.cs:130-151` | `OriginalExpiriesGovernEveryUseAndOnlyTheLastPurgeRetiresAccess`, `MissingUseReceiptOrUnboundStreamPreventsAnyLocatorRead`, `GovernedRetentionLimitsForwardExactTtlAndRejectUnsupportedOrMalformedStoreStates` | Each lookup writes a unique canonical ULID expiring use record with exact governed retention (`1h`, `2h`, `7d`) before reading the locator. Failed recording prevents any read. The original maximum expiry survives retries. |
| mapping and reader access are removed | `TelemetryRetention.cs:96-116` | `ConditionalEraseConflictOrFailedReadbackPreventsCompletion`, `AReplacementBetweenSweepAndRetirementMustSurvive`, `ConcurrentWorkersRacingOnSameHandoffFailClosedWithoutDuplicateRetirement`, `DaprReadModelStoreSerializationTtlConditionalEraseAndMultiTenantSurvival` | Verified retirement precedes conditional deletion of the locator and readback absence check. A changed ETag blocks on restart; concurrent workers converge without duplicate retirement; Tenant A purge preserves Tenant B's locator in `DaprReadModelStore`. |
| AD-21 register records the proof | `IRetentionPurgeStream.cs:10-22`, `TelemetryPurgeReceipt.cs:19-42`, `TelemetryRetention.cs:85-93,118-121,153-157` | `LostAcknowledgementsAndMissingLocatorResumeOnlyFromVerifiedEvidence`, `TrustedVerificationTimeWithinOneSecondFutureSkewSucceedsAndLargerSkewBlocks` | One accepted handoff, one verified-empty receipt (honoring the 1s local-to-trusted-clock skew bound), and one purge completion in the mocked `IRetentionPurgeStream` fixture. AD-21 assigns these records to `memories-platform` / `retention-purge` without advancing the erased-tenant tombstone sequence; concrete platform-stream durability and register-isolation proof are `NOT VERIFIED` live in this slice (owned by Story 34.24). |
| unavailable purge target blocks completion | `TelemetryRetention.cs:25-33,74-83,158-165` | `UnavailablePartitionPreservesMappingAndRecordsAttempt`, `UnconfirmedEmptyReceiptBlocksDestruction`, `CancellationDuringTargetFailureDoesNotExposeTheLocator`, `DefaultServerHasNoAuthorityToPurge` | No completion on unconfirmed proof, missing adapters/capabilities, unenrolled default host, or target failure. Cancellation omits provider details. |
| R5 · FR39 | `TelemetryRetention.cs:55-59` | `DifferentTenantGenerationPopulationOrHandoffCannotReachOperatorStorage`, `DaprReadModelStoreSerializationTtlConditionalEraseAndMultiTenantSurvival` | Checks the existing generation-bound handoff before storage/partition access and preserves other tenants' locators. No tenant deletion or tombstone qualification. |
| R11 · FR67 | `MemoriesServerServiceCollectionExtensions.cs:123-124` | `DefaultServerHasNoAuthorityToPurge`, `AccessTelemetryLifecycleRegistrationTests`, `AccessTelemetryLifecycleProductionCompositionTests`, `AccessTelemetryA41CloseOutTests` | Operations remains separate from accepted product writes; DI registers `DaprReadModelStore` and `TelemetryRetention` without `IRetentionPurgeStream`/`IRetainedTelemetryPartition` or any change to Production lifecycle activation. |
| NFR34 | `TelemetryRetention.cs:134-136`, `TelemetryHandoff.cs:23-32` | `InvalidScopeOrRetentionFailsBeforeAuthentication`, `GovernedRetentionLimitsForwardExactTtlAndRejectUnsupportedOrMalformedStoreStates`, `DaprReadModelStoreSerializationTtlConditionalEraseAndMultiTenantSurvival` | Enforces 1-hour to 7-day retention bounds and forwards exact governed TTL (`ttlInSeconds == "7200"` through real `DaprReadModelStore` JSON serialization and `1h`/`7d` bounds in unit tests). |

## Cross-Tenant Negative Evidence

**Surfaces:** Operator authorization, tenant deletion generation, retained partition and locator cleanup. Remediation runtime checklist: Category 3 applies (owner-checked CAS cleanup, concurrent-worker races, idempotency, and multi-tenant isolation verified below); Categories 1, 2, and 4 are not applicable (no Dapr workflow, child workflow, or migration surface touched); Category 5 is satisfied by C1 File List reconciliation (`matched 14/14` plus 9 declared exclusions).
**Tests:** `DifferentTenantGenerationPopulationOrHandoffCannotReachOperatorStorage`, `MissingForeignOrMalformedLocatorCannotBeUsedAsProof`, `EmptyProofMustCoverTheExactScopeAndFinalExpiry`, `ConcurrentWorkersRacingOnSameHandoffFailClosedWithoutDuplicateRetirement`, `DaprReadModelStoreSerializationTtlConditionalEraseAndMultiTenantSurvival`
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests`
**Result:** 22 passed, 0 failed. A different tenant, generation, revision, population, handoff, expiry, or TTL cannot reach operator storage; a foreign stored owner cannot reach the partition; concurrent workers converge without duplicate retirement; purging Tenant A in `DaprReadModelStore` preserves Tenant B's locator. The documented `tools/tenant-isolation-surfaces.txt` is absent.

## Checks and boundaries

The creation baseline (`9793896cb39e93581307e7317acd49b11ae3b699`) did not contain `TelemetryRetentionTests`. With Story 34.38 changes applied atop `2a1431bc7e9392a18a0376e6df5949e76cc98c22`, the same Debug discovery command returned 16 test methods after `dev-story`, 17 after the first `code-review` pass, and 22 after this review's verified patch pass.

```bash
proj=Hexalith.Memories.Server.Tests
export DiffEngine_Disabled=true
dotnet build "tests/$proj/$proj.csproj" --configuration Debug -p:UseHexalithProjectReferences=true -m:4 --nologo -v:q
debug_dll="tests/$proj/bin/Debug/net11.0/$proj.dll"
dotnet exec "$debug_dll" -list tests -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests
dotnet exec "$debug_dll" -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests
dotnet exec "$debug_dll" -namespace Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact
dotnet exec "$debug_dll" -namespace Hexalith.Memories.Server.Tests.Telemetry.Retention
dotnet exec "$debug_dll" -namespace Hexalith.Memories.Server.Tests.Telemetry.AccessTelemetryLifecycle
dotnet exec "$debug_dll" -class Hexalith.Memories.Server.Tests.Architecture.AccessTelemetryRetentionDecisionTests
dotnet exec "$debug_dll" -class Hexalith.Memories.Server.Tests.Architecture.AccessTelemetryA41CloseOutTests
dotnet exec "$debug_dll" -class Hexalith.Memories.Server.Tests.Authentication.TrustedInternalAdmissionTests
dotnet exec "$debug_dll" -class Hexalith.Memories.Server.Tests.Architecture.ProviderBoundaryGuardTests
dotnet exec "$debug_dll" -class Hexalith.Memories.Server.Tests.Hosting.StartupWorkerDisableRegistrationTests
dotnet build "tests/$proj/$proj.csproj" --configuration Release -m:1 --nologo -v:q
rel_dll="tests/$proj/bin/Release/net11.0/$proj.dll"
dotnet exec "$rel_dll" -list tests -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests
dotnet exec "$rel_dll" -class Hexalith.Memories.Server.Tests.Telemetry.Retention.TelemetryRetentionTests
dotnet exec "$rel_dll"
```

Observed results on `2a1431bc7e9392a18a0376e6df5949e76cc98c22` after all review patches (0 warnings, 0 errors in both Debug and Release):

- Debug `-list tests` (`TelemetryRetentionTests`): 22 test methods; Debug execution: 22 test cases passed, 0 failed.
- Debug per-namespace runs: `Authentication.OperatorArtifact` 71 passed; `Telemetry.Retention` 22 passed; `Telemetry.AccessTelemetryLifecycle` 127 passed (0 failed).
- Debug per-class guard runs: `AccessTelemetryRetentionDecisionTests` 12 passed; `AccessTelemetryA41CloseOutTests` 5 passed; `TrustedInternalAdmissionTests` 37 passed; `ProviderBoundaryGuardTests` 23 passed; `StartupWorkerDisableRegistrationTests` 7 passed (0 failed).
- Release `-list tests` (`TelemetryRetentionTests`): 22 test methods; Release execution: 22 test cases passed, 0 failed.
- Full Release `Hexalith.Memories.Server.Tests` assembly: 4,970 test cases passed, 0 errors, 0 failed, 0 skipped.

An earlier non-committed manual diagnostic probe (not counted as committed AC proof) exercised `DaprReadModelStore` against daprd 1.19.3 and isolated Redis 7.4 (1 case: denied retirement preserved the locator, retry removed it, a second tenant survived, and 3 use records had 7,199–7,200 s TTLs remaining).

**NOT VERIFIED** in a live deployment are partition provisioning, physical partition retirement, reader revocation, and platform receipt durability. The scoped `IRetainedTelemetryPartition` and `IRetentionPurgeStream` adapters belong to Stories 34.32 and 34.24. Without them the registered service blocks. The baseline `aspire run --no-build --isolated --non-interactive --detach` fixture showed EventStore finished and Memories waiting. Production remains disabled. No full FR39, FR67, or NFR34 credit.

## Review

Medium independent two-pass review (4 parallel lenses: `two-pass-server`, `two-pass-tests`, `two-pass-artifact`, `two-pass-seam`) covered all 13 pre-patch files and shared callers with 0 `failed_layers`, producing 11 `patch` findings and 3 `defer` findings. All 11 confirmed patches were applied and re-verified on fresh Debug and Release builds. Three deferred items were appended to `_bmad-output/initiative-memories/deferred-work.md`.

**Ruling** — Use operator-scoped workload readers and canonical ULIDs for population, handoff and partition alias at this internal boundary. The enrolled worker authenticates locally and the stream independently binds one accepted handoff. A different issuer format would require contract alignment before activation.

### Local Review Readiness Audit

- **Artifact:** `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md`
- **Ticket key:** `34.38` (resolved via `uv run "_bmad/method/scripts/tickets.py" --project-root "$PWD" find 34.38` → `id: 38`, `ref: "34.38"`, `status: "built"`, `state: "review"`, unique plan join)
- **Actual status:** `built` (board state: `review`) | **Evaluated prospective status:** `done` (not transitioned by review; remains user's call)
- **Git & discovery commands:** `git diff --name-status --no-renames -z 9793896cb39e93581307e7317acd49b11ae3b699 --` (11 paths: 2 in-scope modified + 9 upstream `2a1431bc` submodule pins) and `git ls-files --others --exclude-standard -z` (12 untracked in-scope paths) = 23 total paths (14 in-scope + 9 declared exclusions); `git diff --name-status --no-renames -z 2a1431bc7e9392a18a0376e6df5949e76cc98c22 --` (2 modified) + untracked (12) = 14/14 in-scope paths; `-list tests` = 22 test methods (Debug and Release); full Release assembly = 4,970 passed.
- **C1 — File List:** **PASS.** `matched 14/14` in-scope paths plus 9 machine-readable declared exclusions (`### File List Exclusions`) against original ledger baseline `9793896cb39e93581307e7317acd49b11ae3b699` (23/23 accounted for; 14/14 against `2a1431bc`).
- **C2 — Ledger:** **PASS.** Ordered phases (`create-story` → `dev-story` → `code-review` → `code-review`), exact discovery commands, same-unit arithmetic (`0 -> 16 -> 17 -> 22` test methods, `+0` external delta), and reconciled per-lane counts.
- **C3 — Status:** **PASS.** Frontmatter `status: built` matches v7 vocabulary (`review` on board); prospective `done` labeled without premature mutation.
- **C4 — Artifact ownership:** **PASS.** `tickets.py find 34.38` uniquely binds ticket `34.38` (`id: 38`) to this result file; `tickets.py status` reports no tree errors.
- **C6 — Checkpoints:** **PASS.** No table in this artifact or its history carries a `Review status` or `Review state` column.
- **Remediation Runtime Checklist:** **PASS.** Categories 1, 2, 4 not applicable; Category 3 backed by executed negative, CAS, concurrent-worker race, and multi-tenant isolation tests; Category 5 satisfied by C1.
- **Epic AC Verification:** **PARTIAL (prospective `done` note).** Canonical `### Epic AC Verification` table is present and live-verified (`corrected`: lines `64` and `66` in `AccessTelemetryLifecycleBootstrapService.cs`); updating the immutable ticket file (`tickets.toml:176`) is deferred in `_bmad-output/initiative-memories/deferred-work.md` because code review keeps ticket files untouched — apply that one-line anchor refresh in `tickets.toml` before marking `34.38` `done`.

### Final Acceptance (2026-12-27)

On 2026-12-27 Product Owner closure accepted Story 34.38 (`Expire the tenant telemetry representation mapping`) on `main` commit `a276183a4dcd3d92202ba6265d991620ff904448` (`feat(telemetry): expire tenant telemetry representation mappings on purge`):

- **Main CI verified green:** [CI run 52129319957](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52129319957) (`push` on `main`, `a276183a`) completed with conclusion `success` — job `ci / Build and tests` (`161192175151`) passed Stage 1 (owned CI/CD guard), Stage 2 (restore and Release build), Stage 3 (unit tests and packaged README samples), and Stage 4 (integration tests, rollout/OCI handoff verification, and post-integration hook); `ci / Restore owned CI/CD content` was skipped as expected. [Release run 52135216709](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52135216709) on `a276183a` completed all eight preparation, CodeQL (`csharp` and `python`), audited payload build, draft authentication, and outcome-report jobs with `success` (`publish` queued).
- **Epic AC Verification anchor closed:** Re-verified `rg -n "MarkerKeyReference" src/Hexalith.Memories.Server/Telemetry/AccessTelemetryLifecycle/AccessTelemetryLifecycleBootstrapService.cs` at `a276183a` (`64` and `66`), refreshed `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml:176` (`56`/`58` → `64`/`66`), and marked the corresponding anchor deferral resolved in `_bmad-output/initiative-memories/deferred-work.md`. This clears the prior `PARTIAL` readiness note; read-only `archive-v6/epics.md:8261` stays archival history.
- **Acceptance criteria and scope boundaries confirmed:** Both acceptance criteria (governed reader enumeration and bounded retention use recording; verified-empty proof, conditional removal, AD-21 register stream handoff, and fail-closed unavailable target handling) are backed by committed `a276183a` tests and passing `main` CI. Slice boundaries remain intact: Production access-telemetry lifecycle stays disabled under `DW-17`/`DW-730`, concrete `IRetainedTelemetryPartition` and `IRetentionPurgeStream` adapters remain owned by Stories 34.32 and 34.24, and this slice claims no full FR39, FR67, or NFR34 qualification credit.
- **Deferred follow-ups preserved:** The two runtime follow-ups remain open in `_bmad-output/initiative-memories/deferred-work.md` — `VersionProof` delete-and-recreate ETag reset on Dapr `state.redis` (settling check with Story 34.32) and strong physical-absence reads on `DaprReadModelStore.TryEraseAsync` / `TryReadEtagAsync` (settling check with `Hexalith.EventStore` / `telemetry-retention-locators`).
- **Final readiness and board transition:** C1–C4, C6, and Epic AC Verification all **PASS** for `done` (15/15 in-scope committed paths plus 9 declared `2a1431bc` submodule-pin exclusions against `9793896cb39e93581307e7317acd49b11ae3b699`; unrelated uncommitted `MEMORIES_CANDIDATE` / `Platform.CandidateTests` working-tree files left untouched outside the closure commit). Transitioned `built` → `done` via `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" mark 34.38 done` and verified with `tickets.py find 34.38` and `tickets.py status epic-keep-tenant-memory-durable-and-isolated`.

## Code Review

### 2026-12-27

**Code review complete.** 0 `decision-needed`, 11 `patch`, 3 `defer`, 0 rejected.

- [x] [Review][Patch] Add machine-readable `### File List Exclusions` for the 9 upstream `2a1431bc` submodule pins and record baseline SHA, diff commands, and exclusions in Change Log reconciliation cells (C1 / Remediation Category 5) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md:23]
- [x] [Review][Patch] Complete Change Log `Test count` cells with exact commands, before/after baseline totals (`0 -> 0`), accurate runner unit labels (`test methods` vs `test cases`), per-lane counts, and unambiguous baseline wording (C2) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md:23]
- [x] [Review][Patch] Add canonical `### Epic AC Verification` table recording live `corrected` anchors (`64` and `66`, drifted from `56` and `58`) for `AccessTelemetryLifecycleBootstrapService.cs` [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md:43]
- [x] [Review][Patch] Allow the repository's 1-second local-vs-trusted-clock future-skew bound (`TimeSpan.FromSeconds(1)`) on `EmptyVerifiedAtUtc` in `TelemetryPurgeReceipt.IsConsistent` while keeping `time >= Handoff.LastExpiryUtc` exact and adding skew boundary tests [src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryPurgeReceipt.cs:30]
- [x] [Review][Patch] Align `RetentionScenario.Store` with `DaprReadModelStore`/`IReadModelConditionalEraser` (unique non-empty ULID use keys, non-hardcoded retention TTL forwarding, idempotent absent erase, `"readback"` trace) and add committed tests covering capability guards, ETag edge states, `Uses[1..2]` stage/time, real `DaprReadModelStore` serialization/`ttlInSeconds`/CAS, and multi-tenant locator survival [tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/RetentionScenario.cs:79]
- [x] [Review][Patch] Pin `authorizedUntilUtc` and linked expiry `CancellationTokenSource` propagation, worker authentication denial (`AuthenticateLocalWorkerAsync` null), invalid/stale operator artifact guards, `DaprOperatorIdentityArtifactReader` cached-freshness truncation/eviction, `WorkloadIdentityResolution` forwarding, retirement expiry, and clock regression in tests [tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/TelemetryRetentionTests.cs:195]
- [x] [Review][Patch] Strengthen `DefaultServerHasNoAuthorityToPurge` to isolate host environment variables, verify `IRetentionPurgeStream`/`IRetainedTelemetryPartition` absence and DI `IReadModelStore` capabilities (`IReadModelConditionalEraser`, `IReadModelExpiringStore`), and verify unenrolled default-host auth denial when adapters are supplied [tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/TelemetryRetentionTests.cs:327]
- [x] [Review][Patch] Add Category 3 concurrent-worker race tests (`Accepted` -> `VerifiedEmpty` losing-worker readback block and `VerifiedEmpty` -> `Purged` race) and negative tests for inconsistent `Purged`/`Accepted`/undefined receipts, `null`/future/non-UTC proofs, `null`/`MinValue`/non-UTC handoffs, and raw-ETag redaction [tests/Hexalith.Memories.Server.Tests/Telemetry/Retention/TelemetryRetentionTests.cs:220]
- [x] [Review][Patch] Remove unverified `"The tombstone sequence does not advance."` claim from observed unit-test proof and replace uncommitted `"disposable Dapr check"` NFR34 citation with committed `DaprReadModelStore` TTL test proof [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md:50]
- [x] [Review][Patch] Repair drifted/incomplete `file:line` citations and missing test names in `Verification & AC Proof` rows 1, 6, 7, and 8 [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md:47]
- [x] [Review][Patch] Replace non-working ticket key `38` with `34.38` (`tickets.py find 34.38`) and record explicit C1/C2/C3/C4/C6 Local Review Readiness Audit dispositions, exact commands, and actual vs prospective status [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-expire-the-tenant-telemetry-representation-mapping-result.md:91]
- [x] [Review][Defer] Refresh stale `Lines 56 and 58` Epic AC anchor in immutable ticket file `tickets.toml:176` (live source lines `64` and `66`) [_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml:176] — deferred: immutable ticket file outside story File Scope (`present-act.md` keeps ticket files untouched); apply when ticket store is updated before closing 34.38
- [x] [Review][Defer] Protect `VersionProof` against delete-and-recreate ETag reset on Dapr `state.redis` [src/Hexalith.Memories.Server/Telemetry/Retention/TelemetryPurgeReceipt.cs:20] — deferred: PLAUSIBLE high; settling check: verify when Story 34.32 implements the locator writer whether `expected.HandoffId` can be recreated after `TryEraseAsync` on a `state.redis`-style store whose ETags reset to `"1"`, and bind a random per-locator version nonce or require monotonic ETags if reachable
- [x] [Review][Defer] Verify strong physical-absence reads on `DaprReadModelStore.TryEraseAsync` and `TryReadEtagAsync` [references/Hexalith.EventStore/src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs:202] — deferred: pre-existing upstream `Hexalith.EventStore` SDK behavior outside this diff (`PLAUSIBLE high`); settling check: verify consistency guarantees of the provisioned `telemetry-retention-locators` Dapr state-store component and whether locators can be batch-wrapped, and update `Hexalith.EventStore` if strong physical-absence verification is required before activation

#### Rejected

None.
