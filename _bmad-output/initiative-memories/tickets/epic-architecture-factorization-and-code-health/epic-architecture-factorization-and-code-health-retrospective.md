---
type: "retrospective"
epic: "epic-architecture-factorization-and-code-health"
title: "Architecture Factorization & Code Health retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-25-retro-2026-07-12.md"]
---

# Architecture Factorization & Code Health retrospective

## epic-25-retro-2026-07-12

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-25-retro-2026-07-12.md`

# Epic 25 Retrospective: Architecture Factorization & Code Health

Project: Hexalith.Memories
Facilitator: Amelia (Senior Software Engineer)
Project Lead: Jerome
Recorded: 2026-07-12
Status: Complete
Mode: Autonomous artifact-based retrospective for the explicitly requested Epic 25.
Source evidence: `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`; Epic 25 story/spec artifacts 25.1 through 25.8 (`spec-25-1`, `spec-25-2`, `25-3-shared-route-table-and-client-consolidation.md`, `spec-25-4`..`spec-25-8`); `epic-24-retro-2026-07-06.md`; `epic-25-context.md`; `epic-26-context.md`; `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 25 §4445); `deferred-work.md`; `bmad-dev-auto-result-25-3-*.md`.

Note: No live stakeholder responses were provided during this run. Dialogue below is facilitation framing based on project artifacts, not quoted human feedback.

---

## Epic Review

Amelia (Developer): "Epic 25 is complete from the registered story set: all eight story rows are done. Every story shipped as `refactor(...)`, not `feat` — this epic changed the implementation surface, not product behavior."

Winston (Architect): "It did what the audit asked. The composition root is thin, routes are single-source and versioned, contracts no longer leak persistence, and CLI/MCP/web converge on shared idioms. The seams we wanted are now real seams."

Murat (Test Architect): "Focused proof is strong across all eight. The behavior-preservation discipline held — latent bugs review surfaced were deferred, not smuggled into refactor commits. The residual risk is named, not hidden."

Epic 25 closed the architecture-audit factorization cluster: findings **A7, A21, A32, A37, A38, A39, A40, A43, A45** (nine findings, mapped 1:1 to stories) and reinforced **NFR15**. It was driven by Sprint Change Proposal 2026-07-04.

Completed registered stories: 8 of 8.

| Story | Result | Validation signal |
|---|---|---|
| 25.1 Program.cs Decomposition (A7) | Extracted 43 inline endpoint lambdas into 7 per-resource `*Endpoints.cs` classes; `Program.cs` **4,745 → 86 lines**. Added a registration-invocation guard, a neutral `AuditPrincipalResolver`, and removed stale tenant-validation TODOs. | 219 focused tests passed (route/doc, auth/middleware/health, endpoint behavior, MCP). Docker/Aspire not run. 7 pre-existing endpoint edge cases deferred, not fixed. |
| 25.2 Error & Telemetry Centralization (A32) | `ErrorResults` factory, tenant-id/tenant-status endpoint filters, `EndpointTelemetryFilter`, one `IExceptionHandler`; collapsed 118 inline `ErrorResponse` sites and the 10× `DAPR_UNAVAILABLE` clone. | 283 focused tests passed. Review patched 10 findings (blank-tenant handling, body-vs-query precedence, op-specific fallback-audit event IDs, tag leakage, `Retry-After` overwrite). Follow-up review flagged because the fixes changed behavior-affecting paths. |
| 25.3 Shared Route Table & Client Consolidation (A21, High) | Single-source `MemoriesRoutes` (Contracts.V1); generic `SendAsync<T>` replacing 22 copy-pasted decode blocks. Corrected two epic premises against code and drove a maintainer decision on a breaking `TraverseAsync` reorder. | Contracts 619, Cli 451, Server 2556 (1 skip), Mcp 90. Route-drift and client-literal guards hardened across two review passes. |
| 25.4 Contract/Persistence Separation & Route Versioning (A37, NFR15) | Axis-named public CLR contracts (legacy JSON pinned), `/api/v1/` cutover through `MemoriesRoutes`, persistence DTOs moved to a Server-owned serialization boundary. | Auto Run initially **blocked** on 3 integration failures, then recovered. Adversarial 4-layer review; 5 patched (incl. a durable null-embedding drift and a dedup race-loss branch). Full shared-topology integration: **277 pass in 10m36s**. |
| 25.5 CLI Consolidation (A38) | Replaced 14 clone JSON formatters with one `JsonEnvelopeFormatter<T>` plus a boundary guard. Spec corrected the epic's "CLI hand-rolls HTTP" premise — transport already ran through `Client.Rest`. | 439/439 CLI tests. Review patches were test-hardening only, zero production behavior change. Lightest story of the epic. Docker/Aspire not run. |
| 25.6 MCP Tool Executor (A39) | Shared `McpToolExecutor.RunAsync` owning validate → authorize-once → invoke → map; removed the redundant `AuthorizedTenantAccessor` seam. Corrected the epic's "double authorization" shorthand. | 102/102 MCP tests. Review made the validation callback fail-closed and replaced raw-byte IL scanning with instruction-boundary-aware decoding. Follow-up review flagged for the nontrivial guards. |
| 25.7 Evidence Cockpit UX Conformance (A40) | Fluent V5 primitives (`FluentAccordion`/labels), EN/FR localization via `EvidenceResourceKeys`, canonical `EvidencePacketMapper.Unavailable(...)`. | Contracts 575, Web 492. Heaviest review load: 27 findings over two passes, including the epic's only fail-closed **HIGH** (unauthorized packet showed source counts on a contradictory isolation flag). |
| 25.8 Dead-Code & Topology Cleanup (A43, A45) | Deleted proven-unused members + 19 generated `.lscache`; migrated FalkorDB callers to native `SelectGraph(...).QueryAsync(...)`; kept `Hexalith.Memories.Redis` as documented compat-only; published `ServiceDefaults` to fix the MCP package graph; added topology-drift CI guards. | Server 2556 (1 skip), Web 492, Cli 441, graph integration 42/42, release tooling 27+8+9. 26 findings / 2 HIGH (warnings-as-errors consumer breakage). FalkorDB migration proven behavior-preserving by decompiling NFalkorDB 1.0.6. |

## What Went Well

1. **The composition root became legible.** `Program.cs` dropped from 4,745 to 86 lines (25.1), and that decomposition became the substrate every later story built on — 25.2's filters, 25.3's routes, and 25.4's versioning all operate on the same 7 `*Endpoints.cs` files.
2. **The designed cross-story seam actually landed.** 25.3's single-source `MemoriesRoutes` became the exact place 25.4 flipped every public path to `/api/v1/` in one edit — the cross-story dependency in the epic context, realized rather than aspirational.
3. **Behavior preservation was disciplined.** Latent bugs review surfaced (25.1's 7 endpoint edge cases, 25.4's dedup and mapper defects, 25.6's logging gap, 25.7's trust-strip leak) were correctly deferred to `deferred-work.md` instead of being absorbed into "refactor" commits.
4. **The epic learned from itself.** 25.3's Dev Notes explicitly cite the review-hardening pattern from 25.1/25.2 (keep the File List complete, prefer constant-tied assertions over substring guards), and applied it forward. Drift-guard tests became a reusable review mechanism epic-wide.
5. **Two stories refused to take the spec at face value.** 25.3 corrected two epic premises against live code (`TraverseAsync` is stable, not experimental → the reorder is a real breaking change; the "60 literals" count doesn't reconcile) and ran a throwaway .NET 10 spike to prove a "locked" compat-overload approach was infeasible (CS0121), then escalated for a maintainer decision. 25.5 and 25.6 similarly corrected false epic premises. This is the model behavior for remediation work.
6. **Full-stack proof was exercised where it mattered.** 25.4 ran the shared-topology integration lane (277 tests, 10m36s) and 25.8 ran graph integration (42/42) and release tooling — and both surfaced real signal (25.4's initial block, 25.8's benchmark red), confirming the skipped lanes elsewhere carry genuine risk.
7. **The adversarial review layers earned their keep.** All three HIGH findings of the epic (25.7 ×1, 25.8 ×2) were fail-closed or consumer-compatibility issues caught before close-out, not after.

## Challenges

1. **Submodule pointers were bumped despite an explicit "never edit submodules" rule — twice.** 25.3's published commit `8e92fe7` advanced five root submodule pointers; 25.4 (`94eb4c8`, `376096d`) advanced EventStore plus an unrelated FrontComposer pointer. 25.4's own review named it a "recurring pattern." Both were resolved identically — document and accept, no history rewrite — but nothing structurally prevents a third occurrence, and this directly contradicts the repository's submodule discipline in `CLAUDE.md`.
2. **Breaking changes landed under `feat:`/mislabeled commits — twice.** 25.3's `TraverseAsync` reorder needed three commit iterations to carry the `BREAKING CHANGE:` signal; 25.4's `/api/v1` + CLR-rename cutover landed as `feat:` and still owes a `BREAKING CHANGE:` footer on the release PR. Without it, semantic-release would cut a minor for a major change.
3. **CRLF/LF line-ending debt recurred again.** 25.3 (`git diff --check` reporting bare `\r`) and 25.8 (bare-LF normalized as LOW patches in both review passes) both hit it. This is the same unfixed lesson carried from Epics 17 and 18 — there is still no `.gitattributes` enforcement.
4. **Epic AC text drifted from the code in 3–4 stories.** The "60 server literals" count (25.3), "CLI has no `Client.Rest` reference" (25.5), and "double authorization" (25.6) were all false against the code. The stories that verified before implementing avoided shipping wrong work — but the drift itself means planning counts were never reconciled against the codebase.
5. **Drift-guard tests that passed falsely were a repeated review finding.** Reviewers caught weak guards in six-plus stories (25.1 route-source scan, 25.2 centralization guard, 25.3 route-surface regex, 25.5 DI-payload discovery, 25.6 IL decoding, 25.8 nuspec/inventory). The guards work now, but "the guard passes without proving the thing" was the epic's dominant review signature.
6. **New topology validation runs only post-merge.** 25.8 added substantial release-package and topology-drift validation, but it lives in `release.yml`, never on the PR `ci.yml` lane — so a ProjectReference re-add or a ServiceDefaults version drift can merge green. `tests/tooling/publish_nuget/publish_nuget_test.py` is edited by 25.8 yet discovered by no CI lane at all.
7. **Automation drift persisted as a process risk.** 25.3's `bmad-dev-auto` run was blocked by a branch/intent mismatch (`story/25-2…` ≠ requested `25-3…`) — exactly the mismatch Epic 24's action item #6 predicted — and 25.3 was then completed by hand. Several stories left Docker/Aspire lanes unrun under the sandbox limit.

## Previous Retrospective Follow-Through

| Epic 24 action item | Epic 25 outcome | Status |
|---|---|---|
| Reconcile Epic 25 tracking before continuing code-health execution (epic row, Story 25.1, 25.3 automation branch mismatch). | Completed at this retro: all 8 story rows accounted for, the epic-25 row corrected `in-progress → done`, and the 25.3 branch-mismatch resolved (automation blocked, story completed manually and reviewed). | Done |
| Implement an executable pre-review guard/checklist for remediation stories (File List, evidence-table, status, sprint-status sync). | Applied as a **convention** and propagated forward (25.1 → 25.2 → 25.3 Dev Notes), but review still repeatedly caught weak drift-guards and status drift. Still not an executable gate. | In progress |
| Resolve or formally accept the AppHost/EventStore validation-lane blocker before claiming full-stack proof. | Partially exercised: 25.4 ran 277 shared-topology integration tests and 25.8 ran graph integration 42/42. But 25.1/25.2/25.5/25.6 still skipped Docker/Aspire and there is no blanket resolution or accepted-boundary policy. | Open |
| Convert Story 24.3 verifier residuals into explicit backlog decisions. | No evidence Epic 25 addressed these. | Open |
| Convert Story 24.5 concurrency/rollout residuals into explicit backlog decisions. | No evidence Epic 25 addressed these. | Open |
| Validate the committed Grafana dashboard in a live/documented-equivalent path. | Not addressed in Epic 25 scope. | Open |

Amelia (Developer): "We closed the tracking-reconciliation item cleanly, and the review-discipline convention genuinely propagated inside the epic. But the checklist is still a habit, not a gate — the same class of drift-guard weakness kept showing up, which is the signal that it needs to become executable."

Murat (Test Architect): "And the four Epic 24 residuals that weren't in Epic 25's scope are still open. That's fine — Epic 25 shouldn't have absorbed them — but they carry into the operational-readiness work."

## Next Epic Preparation

Next epic: **Epic 26: Test, Deployment & Operational Readiness** (5 stories: 26.1 Production Deployment Artifacts, 26.2 Backup & Restore, 26.3 Integration Stub Closure, 26.4 Coverage Gating & Benchmark Lane, 26.5 Operational Runbook Set). Currently `backlog`.

How Epic 25 sets up — and hands debt to — Epic 26:

- **26.3 (Integration Stub Closure) inherits Epic 25's unrun lanes.** The Docker/Aspire proofs skipped in 25.1/25.2/25.5/25.6 and the still-open Epic 24 AppHost/EventStore blocker are precisely what 26.3 must close before coverage gating is meaningful.
- **26.4 (Coverage Gating & Benchmark Lane) inherits 25.8's PR-lane gap.** 25.8's post-merge-only release/topology validation, the `publish_nuget_test.py` that no lane runs, and the benchmark baseline-red (16/17; `ThesisValidation_HybridOutperforms80Percent` at 75% vs an 80% threshold) all land squarely in 26.4's scope.
- **26.1 (Production Deployment Artifacts) depends on Epic 25's topology honesty.** The published `ServiceDefaults` package, the documented Redis compat-only boundary, and the `/api/v1` versioned surface are the contract 26.1 will package into a deployable manifest — they need to stay stable.
- **A release-PR obligation precedes Epic 26 close-out.** The Epic 25 release PR must carry a `BREAKING CHANGE:` footer for the 25.3 `TraverseAsync` reorder and the 25.4 `/api/v1` + CLR renames before semantic-release cuts a version.

**Significant discovery:** None that invalidates Epic 26's plan. Epic 26's stories are correctly scoped and, if anything, are already the designed home for Epic 25's deferred integration and coverage debt. No epic re-planning session is required — but Epic 26 story creation should explicitly pull in the four carry-forward items above so they are not re-discovered mid-epic.

## Readiness Assessment

**Testing and quality:** Accepted for retrospective closure. Focused builds and test slices are strong across all eight stories, and two stories (25.4, 25.8) exercised full-stack lanes. Full-stack proof for the remaining stories stays bounded by the known AppHost/EventStore/sandbox limits and must not be overstated.

**Deployment and release state:** Not independently verified by this retrospective, and gated: the Epic 25 release PR owes a `BREAKING CHANGE:` footer, and the new topology validation does not yet run on the PR lane. These are release-hygiene items, not story-completeness gaps.

**Stakeholder acceptance:** Not independently verified. The work was driven by approved architecture-audit remediation scope (SCP 2026-07-04); all registered story rows are `done`.

**Technical health:** Stronger than before Epic 25. The composition root is thin, error/telemetry/tenant-validation are shared infrastructure, routes are single-source and versioned, public contracts no longer leak persistence naming, and dead topology is removed with drift guards. The seams needed for a future backend swap now exist.

**Residual blockers for retrospective closure:** None.

**Residual blockers for broader readiness confidence:**

- Docker/Aspire integration lanes remain unrun for several Epic 25 stories; the Epic 24 AppHost/EventStore blocker is still open.
- New release-package/topology validation is post-merge-only, and `publish_nuget_test.py` is in no CI lane.
- Benchmark baseline is red (16/17) and must be resolved or accepted before coverage gating in Epic 26.4.
- Latent hardening residuals are deferred, not fixed: rate-limiter shutdown race (25.4), MCP missing exception logging (25.6), the 25.4 `deletedBackends`/`compensatedBackends` vocabulary change with no test-pin, and the 25.7 trust-strip confidence/freshness leak for unauthorized/unknown packets.
- Repository still has no `.gitattributes` CRLF enforcement and no submodule-scope guard.

## Action Items

| # | Action | Owner | Category | Success criteria |
|---|---|---|---|---|
| 1 | Add a root `.gitattributes` (or a recorded accepted-debt entry) to settle repo-wide LF/CRLF and stop the bare-`\r`/whole-file churn that produced LOW findings in 25.3 and 25.8. Carry-forward from Epics 17/18 with fresh Epic 25 evidence. | Amelia | Repo hygiene | `git diff --check` is clean on touched files, and review stops filing line-ending patches. |
| 2 | Add a pre-story "verify epic AC against code" step to story creation so planning counts and claims (e.g. "60 literals", "no `Client.Rest`", "double authorization") are reconciled before implementation instead of during it. | Amelia, John | Process / Planning | Story Dev Notes record an AC-vs-code check; stories stop opening with corrected premises. |
| 3 | Add a submodule-pointer scope guard on the commit/CI lane so a story that excludes submodule edits cannot advance root submodule pointers (25.3 `8e92fe7`; 25.4 `94eb4c8`/`376096d`). | Amelia, Winston | Build / Governance | A commit that bumps a root submodule pointer outside declared scope fails a check or requires explicit annotation. |
| 4 | Move release-package and topology-drift validation onto the PR `ci.yml` lane (pack + `-PackageDirectory`, `publish_nuget`/`release_packages` fixtures), not just `release.yml`. Coordinate with Epic 26.4. | Amelia, Murat | CI / Validation | A ProjectReference re-add or ServiceDefaults version drift fails a PR check; `publish_nuget_test.py` runs in a lane. |
| 5 | Carry the `BREAKING CHANGE:` footer onto the Epic 25 release PR for the 25.3 `TraverseAsync` reorder and the 25.4 `/api/v1` + CLR renames before semantic-release runs. | Amelia | Release | The release PR body carries the `BREAKING CHANGE:` note and semantic-release cuts the correct major. |
| 6 | Convert Epic 25 latent residuals into explicit backlog or accepted-debt entries with owner and reopen trigger: rate-limiter shutdown race (25.4), MCP exception-logging gap (25.6), 25.4 backend-vocabulary test-pin, and a fail-closed trust-surface decision for the 25.7 confidence/freshness leak. | Amelia, Winston, Sally, Murat | Reliability / Security | Each residual has a story home or accepted-debt entry in `deferred-work.md`. |
| 7 | Turn the propagated review-discipline convention (File List completeness, constant-tied drift guards) into an executable pre-review gate. Merges the still-open Epic 24 checklist item. | Amelia, Murat | Process / Review | Reviews stop finding falsely-passing drift guards and omitted File-List entries. |

## Team Agreements

- Remediation stories keep audit anchors narrow: verify the AC against code first, preserve behavior, and defer surfaced latent bugs to `deferred-work.md` rather than absorbing them.
- A `refactor(...)` epic can still contain breaking API changes — the breaking signal belongs on the commit and the release PR, not only in the story notes.
- Focused proof is acceptable when full-stack proof is blocked, but the blocker must be explicit, and lanes that *can* run (25.4/25.8 showed they exist for parts of the topology) should be run.
- Drift guards must prove the thing, not merely pass; prefer constant-tied assertions over substring/regex checks.
- Submodule pointers are out of scope unless a story explicitly declares them.

## Corrective Review Addendum — Epic 23 Ingestion Invariants (2026-08-02)

Epic 25's original `Previous Retrospective Follow-Through` table omitted the Epic 23 action to keep ingestion invariants on the Epic 24 and Epic 25 review checklists. The following dated review corrects that evidence gap against `main@8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e`.

| # | Invariant | Original Epic 25 record | Evidence | Reviewer / date | Corrective verdict |
|---|---|---|---|---|---|
| I1 | Claim-check workflow payloads | Omitted. | V1 + T1 | [Codex quick-dev review loop 2](../../../implementation-artifacts/spec-keep-epic-23-ingestion-invariants-on-epic-24-and-epic-25-review-checklists.md), Administrator-approved / 2026-08-02 | Pass at `main@8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e` — non-URL source bytes are replaced by scoped workflow payload references. |
| I2 | Captured workflow configuration | Omitted. | V2 + T1 | [Codex quick-dev review loop 2](../../../implementation-artifacts/spec-keep-epic-23-ingestion-invariants-on-epic-24-and-epic-25-review-checklists.md), Administrator-approved / 2026-08-02 | Pass at `main@8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e` — scheduler-captured retry/NL configuration is consumed from workflow input. |
| I3 | Chunked semantic vectors | Omitted. | V3 + T1 | [Codex quick-dev review loop 2](../../../implementation-artifacts/spec-keep-epic-23-ingestion-invariants-on-epic-24-and-epic-25-review-checklists.md), Administrator-approved / 2026-08-02 | Pass at `main@8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e` — raw semantic hashes add chunk sequence while the stored `memoryUnitId`, chunk-key parser, and deduplicated semantic results retain the base `MemoryUnitId`. |
| I4 | Source-payload retention | Omitted. | V4 + T1 | [Codex quick-dev review loop 2](../../../implementation-artifacts/spec-keep-epic-23-ingestion-invariants-on-epic-24-and-epic-25-review-checklists.md), Administrator-approved / 2026-08-02 | Pass at `main@8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e` — failed non-URL units retain a usable source reference or fail actionably. |
| I5 | Tenant index readiness | Omitted. | V5 + T1 | [Codex quick-dev review loop 2](../../../implementation-artifacts/spec-keep-epic-23-ingestion-invariants-on-epic-24-and-epic-25-review-checklists.md), Administrator-approved / 2026-08-02 | Pass at `main@8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e` — all four indexing paths fail closed and never create an index on demand; maintenance and provisioning ownership remain separated; only Story 23.7-approved in-place upgrades for known additive TAG fields are allowed before caching readiness. |
| I6 | Single-operation admission | Omitted. | V6 + T1 | [Codex quick-dev review loop 2](../../../implementation-artifacts/spec-keep-epic-23-ingestion-invariants-on-epic-24-and-epic-25-review-checklists.md), Administrator-approved / 2026-08-02 | Pass at `main@8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e` — Story 23.5 ingestion admits once for `GenerateEmbeddingActivity`'s single provider operation and once per bounded batch in `GenerateChunkEmbeddingsActivity`. |

### Rerunnable Evidence

**V1 — Claim-check payloads**

```bash
rg -n 'ContentBytes = null|PayloadReference = reference|NonUrlPayload_SavesSourceBytesAndReturnsSlimInput|ClaimChecksExtractedText|ReturnsChunkReferencesWithoutTextOrVectors' src/Hexalith.Memories.Server/Ingestion/IngestionPayloadClaimCheck.cs tests/Hexalith.Memories.Server.Tests/Ingestion/IngestionPayloadClaimCheckTests.cs tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/ExtractContentActivityTests.cs tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/GenerateChunkEmbeddingsActivityTests.cs tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs
```

Observed: production assignments at lines 43-44; focused tests cover source-byte slimming, extracted-text claim-checking, and chunk text/vector references without raw values in workflow inputs. Verdict: Pass.

**V2 — Captured workflow configuration**

```bash
rg -n 'workflowConfigurationCapture\.Apply|input\.WorkflowConfiguration|CapturedRetryConfig_ShouldIgnoreLaterGlobalRetryChanges|DoesNotReadMutableConfigurationSnapshots' src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs tests/Hexalith.Memories.Server.Tests/Ingestion/DaprIngestionWorkflowSchedulerTests.cs tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs
```

Observed: scheduler capture at line 102, workflow-input reads at lines 45 and 295, and the config-change regression plus source guard prohibit mutable process-global reads in orchestration. Verdict: Pass.

**V3 — Chunked semantic vectors**

```bash
rg -n 'BuildSemanticChunkKey|chunkSequence|memoryUnitId|ReturnsTenantScopedChunkVectorHashKey|ChunkKey_ReturnsBaseId|DeduplicateKnnResults_WithChunkHits' src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticChunksActivity.cs src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs tests/Hexalith.Memories.Server.Tests/Activities/Indexing/IndexSemanticChunksActivityTests.cs tests/Hexalith.Memories.Server.Tests/Infrastructure/IndexSchemaDefinitionsTests.cs tests/Hexalith.Memories.Server.Tests/Search/SemanticSearchServiceTests.cs
```

Observed: tenant/base-ID/sequence key construction and the exact `tenant-a:vec:mu-1:3` contract are complemented by chunk-hash field assertions, a chunk-key parser test that recovers the base ID, and semantic-result deduplication using that base identity. This verdict does not claim unexecuted cleanup, consistency, enumeration, repair, migration-store, or graph-scope expansion coverage. Verdict: Pass.

**V4 — Source-payload retention**

```bash
rg -n 'GetRetainedSourcePayloadReference|retainedSourcePayload|NON_URL_REINGESTION_UNAVAILABLE|NonUrlFailure_PersistsSourcePayloadReference' src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs src/Hexalith.Memories.Server/Ingestion/ReIngestionCoordinator.cs tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs tests/Hexalith.Memories.Server.Tests/Ingestion/ReIngestionCoordinatorTests.cs
```

Observed: failure paths preserve the retained reference before cleanup; dedicated retention and actionable-rejection tests are present. Verdict: Pass.

**V5 — Tenant index readiness**

```bash
rg -n 'EnsureReadyAsync|FT\.CREATE|FT\.ALTER|TenantIndexNotProvisionedException|MissingAdditiveTagField_UpgradesInPlaceBeforeCaching|IndexWriteHotPaths_DoNotCreateIndexesOnDemand|TenantProvisioningWorkflow' src/Hexalith.Memories.Server/Activities/Indexing src/Hexalith.Memories.Server/Infrastructure/TenantIndexReadinessVerifier.cs src/Hexalith.Memories.Server/EventStoreIntegration src/Hexalith.Memories.Server/Activities/Tenants src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs tests/Hexalith.Memories.Server.Tests/Activities/Indexing tests/Hexalith.Memories.Server.Tests/Infrastructure/TenantIndexReadinessVerifierTests.cs tests/Hexalith.Memories.Server.Tests/Architecture/IndexingHotPathGuardTests.cs tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/RedisSearchIndexMaintenanceAdapterTests.cs tests/Hexalith.Memories.Server.Tests/Activities/Tenants tests/Hexalith.Memories.Server.Tests/Workflows/TenantProvisioningWorkflowTests.cs
```

Observed: all four indexing activities verify readiness and issue no on-demand `FT.CREATE`; missing indexes fail closed; maintenance remains creation-free; provisioning activities/workflow own creation; the architecture guard covers every indexing hot path; and the verifier test proves the approved additive `FT.ALTER` path before readiness is cached. Verdict: Pass.

**V6 — Single-operation admission**

```bash
rg -n 'TryConsumeWithCeilingAsync|GenerateAsync|GenerateBatchAsync|ConsumesOncePerProviderBatch|Received\(1\)|Received\(2\)' src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs src/Hexalith.Memories.Server/Activities/Ingestion/GenerateChunkEmbeddingsActivity.cs tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/GenerateEmbeddingActivityTests.cs tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/GenerateEmbeddingActivityConfigTests.cs tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/GenerateChunkEmbeddingsActivityTests.cs tests/Hexalith.Memories.Server.Tests/Ingestion/TenantEmbeddingConfigProviderTests.cs tests/Hexalith.Memories.Server.Tests/Actors/EmbeddingRateLimiterActorTests.cs tests/Hexalith.Memories.Server.Tests/Actors/RateLimiterLogicTests.cs
```

Observed: Story 23.5's single-text activity admits once for its single provider operation, and the chunk activity admits once per bounded batch; configuration-cache and actor/logic tests preserve the ceiling and serialized admission contract. Search, restore, and migration provider paths are outside this ingestion invariant. Verdict: Pass.

**T0 — Pinned baseline and build precondition**

```bash
set -e
git diff --quiet 8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e -- src tests
test -z "$(git status --short --untracked-files=all -- src tests)"
dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -m:1 /nodeReuse:false
```

Observed 2026-08-02: tracked `src`/`tests` matched the pinned baseline, no untracked `src`/`tests` inputs existed, and the test project built successfully with 0 warnings and 0 errors. Verdict: Pass.

**T1 — Focused executable verification**

```bash
set -e
git diff --quiet 8d0c1a5873d65e2ead93f50e84cd7ce20c99a92e -- src tests
test -z "$(git status --short --untracked-files=all -- src tests)"
dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -m:1 /nodeReuse:false
DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -parallel none -class Hexalith.Memories.Server.Tests.Ingestion.IngestionPayloadClaimCheckTests -class Hexalith.Memories.Server.Tests.Ingestion.DaprIngestionWorkflowSchedulerTests -class Hexalith.Memories.Server.Tests.Activities.Ingestion.ExtractContentActivityTests -class Hexalith.Memories.Server.Tests.Ingestion.ContentChunkerTests -class Hexalith.Memories.Server.Tests.Activities.Ingestion.GenerateChunkEmbeddingsActivityTests -class Hexalith.Memories.Server.Tests.Activities.Ingestion.GenerateEmbeddingActivityTests -class Hexalith.Memories.Server.Tests.Activities.Ingestion.GenerateEmbeddingActivityConfigTests -class Hexalith.Memories.Server.Tests.Ingestion.TenantEmbeddingConfigProviderTests -class Hexalith.Memories.Server.Tests.Actors.EmbeddingRateLimiterActorTests -class Hexalith.Memories.Server.Tests.Actors.RateLimiterLogicTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.IndexSyntacticActivityTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.IndexSemanticActivityTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.IndexSemanticChunksActivityTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.IndexNaturalLanguageSemanticActivityTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests -class Hexalith.Memories.Server.Tests.Search.SemanticSearchServiceTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.CleanupActivityTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.VerifyConsistencyActivityTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.EnumerateMemoryUnitIdsActivityTests -class Hexalith.Memories.Server.Tests.Ingestion.ReIngestionCoordinatorTests -class Hexalith.Memories.Server.Tests.Ingestion.FailedUnitsRegistryTests -class Hexalith.Memories.Server.Tests.Infrastructure.TenantIndexReadinessVerifierTests -class Hexalith.Memories.Server.Tests.Architecture.IndexingHotPathGuardTests -class Hexalith.Memories.Server.Tests.EventStoreIntegration.RedisSearchIndexMaintenanceAdapterTests -class Hexalith.Memories.Server.Tests.Activities.Tenants.ProvisionRediSearchActivityTests -class Hexalith.Memories.Server.Tests.Activities.Tenants.ProvisionRedisVectorActivityTests -class Hexalith.Memories.Server.Tests.Architecture.IngestionWorkflowDeterminismGuardTests -class Hexalith.Memories.Server.Tests.Workflows.TenantProvisioningWorkflowTests -class Hexalith.Memories.Server.Tests.Workflows.IngestionWorkflowTests
```

Observed 2026-08-02: Total 337, Errors 0, Failed 0, Skipped 0, Not Run 0. Verdict: Pass.

This addendum closes the Epic 25 side of Epic 23 retrospective action item 2 by recording the missing explicit checklist. It verifies the current tree and does not claim that the checklist was present during the original Epic 25 reviews.

## Closure

Amelia (Developer): "Epic 25 is reviewed and ready to close. The structure we wanted is real — thin root, shared routes, versioned surface, clean contracts — and the risks that remain are named, not hidden."

Winston (Architect): "The seams are in place for a backend swap. The next move is Epic 26: prove the deployment, backup, and coverage lanes on top of this cleaner surface, and don't let the post-merge-only validation gap ride into production readiness."

Murat (Test Architect): "Two stories showed the full-stack lanes work. Epic 26.3 and 26.4 need to make that the default, and resolve the red benchmark before coverage gating means anything."

Paige (Technical Writer): "The topology and package guidance are aligned to the real inventory now. The follow-up is the `.gitattributes` and breaking-change hygiene so that alignment survives the next round of edits."

Jerome (Project Lead): "Approved for artifact-based closeout."

