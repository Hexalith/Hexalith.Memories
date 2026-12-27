---
title: "Guard the provider boundary and extract search adapters"
ticket: "37"
status: done
interactive: true
review: "medium"
baseline_revision: "410ac28a8a70ce110a7a097b8df3a3fa9fa9d3f9"
---

## Summary

Extracted all direct `StackExchange.Redis`, `NRedisStack`, and `NFalkorDB` client calls out of `src/Hexalith.Memories.Server/Search/` and `src/Hexalith.Memories.Server/Consistency/` behind provider-neutral adapter ports into `Hexalith.Memories.Server.Adapters.Redis` and `Hexalith.Memories.Server.Adapters.FalkorDb`, wired the adapters in `MemoriesServerServiceCollectionExtensions`, added a ratcheting Roslyn + compiled-assembly provider-boundary guard (`ProviderBoundaryGuardTests`) with 109 remaining legacy allowlist entries (zero under `Search/` or `Consistency/`), and added adapter-substitution contract tests proving identical tenant scope, ranking inputs, and error semantics.

## Verification & AC Proof

The following table and initial review describe the implementation at `842be739`. See [Code Review](#code-review) for post-patch results.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| :--- | :--- | :--- | :--- |
| AC1 — Ratcheting provider-boundary guard on `Hexalith.Memories.Server` | [ProviderBoundaryAllowlist.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryAllowlist.cs#L15-L155), [ProviderBoundaryAnalyzer.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryAnalyzer.cs#L20-L593), [ProviderBoundaryGuardTests.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryGuardTests.cs#L22-L493) | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Architecture.ProviderBoundaryGuardTests` | PASS — 19/19 passed (`0` failed, `0` skipped); verifies Roslyn syntax + semantic scan across all Server sources, compiled-assembly inspection of `Search` and `Consistency`, exact ceiling `MaximumAllowedFiles = 109` (42 owned by 34.59, 67 owned by 34.61), stale-entry failure, ceiling-growth failure, namespace-less adapter-dir failure, and implicit base-constructor `RedisKey` leak failure. |
| AC2 — Search and Consistency extraction into `Adapters.Redis` / `Adapters.FalkorDb` with zero `Search/` or `Consistency/` allowlist entries | [SyntacticSearchService.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Search/SyntacticSearchService.cs#L15-L246), [SemanticSearchService.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Search/SemanticSearchService.cs#L17-L407), [NaturalLanguageSemanticSearchService.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Search/NaturalLanguageSemanticSearchService.cs#L24-L309), [GraphScopedSearch.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Search/GraphScopedSearch.cs#L19-L363), [ConsistencyInspectionService.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Consistency/ConsistencyInspectionService.cs#L33-L322), [GraphNodeMerger.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Consistency/GraphNodeMerger.cs#L27-L162), [SemanticIndexer.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Consistency/SemanticIndexer.cs#L33-L94), [MemoriesServerServiceCollectionExtensions.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs#L329-L381) | `ProviderBoundaryGuardTests` + Release live integration suites (`SyntacticSearchIntegrationTests`, `SemanticSearchIntegrationTests`, `GraphScopedSearchIntegrationTests`, `RefreshPublicationIntegrationTests`, `ProjectionRevisionFenceIntegrationTests.RevisionOrderAndPairIsolationAreEnforcedByTheAdapter`, `ConsistencyWorkflowIntegrationTests`) | PASS — zero `Search/` or `Consistency/` entries on allowlist; zero provider SDK references in compiled `Search` and `Consistency` namespaces; 169/169 live Redis Stack, FalkorDB, and Aspire consistency integration tests passed (`63 + 18 + 19 + 62 + 4 + 3`). |
| AC2 — Substitutable search and consistency adapter contracts (tenant scope, ranking inputs, error semantics) | [SearchAdapterSubstitutionContractTests.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/tests/Hexalith.Memories.Server.Tests/Search/SearchAdapterSubstitutionContractTests.cs#L31-L497), [ConsistencyAdapterSubstitutionContractTests.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/tests/Hexalith.Memories.Server.Tests/Consistency/ConsistencyAdapterSubstitutionContractTests.cs#L25-L238) | `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Search.SearchAdapterSubstitutionContractTests` and `-class Hexalith.Memories.Server.Tests.Consistency.ConsistencyAdapterSubstitutionContractTests` | PASS — 15/15 search substitution contract tests and 7/7 consistency substitution contract tests passed (`0` failed, `0` skipped). |
| Solution build, full unit/contract suite, wire-contract guard, and coverage gate | [SearchEndpoints.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs#L494-L991), [GraphEndpoints.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Endpoints/GraphEndpoints.cs#L156-L185), [IndexSchemaDefinitions.cs](https://github.com/Hexalith/Hexalith.Memories/blob/842be739576b0dd25f43690e56a6881b6ce360e4/src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs#L102-L169) | `dotnet build Hexalith.Memories.slnx --configuration Release -m:1 --disable-build-servers`, `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract`, `python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json` | PASS — 34/34 projects built (`0` warnings, `0` errors); 7,575/7,575 unit and contract tests passed across 9 test projects (`WireContractPublicErrorCodesTests` 13/13 included); union line coverage `45,451/53,906 (84.32%)`, required `>= 76.50%`. |

## Review

- **Executed level:** `medium` (two fresh independent read-only reviewers on default session model: Group 1 Server adapters/services/DI/endpoints + cross-group contracts; Group 2 provider-boundary guard, allowlist, and tests).
- **Verdict:** 5 confirmed findings across both groups; 0 rejected false positives. All 5 findings fixed in one pass and re-verified across the full Release build, 7,575 unit/contract tests, 84.32% coverage gate, and 169 live Redis Stack/FalkorDB/Aspire integration tests:
  1. Restored `TenantIdGuard.Validate(tenantId)` at entry of `NaturalLanguageSemanticSearchService.SearchCoreAsync` so the public vector-only overload enforces tenant scope before calling a substituted `INaturalLanguageSemanticSearchAdapter`.
  2. Restored `TenantIdGuard.Validate(tenantId)` at entry of `GraphNodeMerger.ReMergeFromSyntacticAsync` and `SemanticIndexer.ReIndexFromSyntacticAsync`, and added defense-in-depth `TenantIdGuard.Validate(tenantId)` across `FalkorDbConsistencyGraphStoreAdapter` and `FalkorDbGraphSearchAdapter`.
  3. Closed empty-namespace bypass in `ProviderBoundaryAnalyzer.EvaluateBoundary` so global-namespace files inside `Adapters/Redis/` or `Adapters/FalkorDb/` fail closed (with regression tests in `ProviderBoundaryGuardTests`).
  4. Removed shadowing `case TypeSyntax` before `case ExpressionSyntax` in `ProviderBoundaryAnalyzer.FindProviderReferencesInCompilation` and added `ConstructorInitializerSyntax` + `PrimaryConstructorBaseTypeSyntax` checks so implicit `string -> RedisKey` conversions on identifiers and base constructors fail closed (with regression test in `ProviderBoundaryGuardTests`).
  5. Added substituted-adapter GUID-N to GUID-D fallback and invalid-tenant rejection tests in `ConsistencyAdapterSubstitutionContractTests` and `SearchAdapterSubstitutionContractTests`.
- **Coverage gaps noted by reviewers and settled:** Ran `ConsistencyWorkflowIntegrationTests` (3/3 passed against live Aspire/Dapr/Redis Stack/FalkorDB) and `tools/validate-coverage.py` (`84.32% >= 76.50%`). Benchmark runtime (`Category=Benchmark`) compiled cleanly in Release (`0` warnings/`0` errors) and was not executed live (nightly benchmark category).

## Code Review

### 2026-12-27

All five groups of the medium review are complete. The review covered the 69 original story paths, their interactions and four additional paths needed for the fixes. The user selected A1 and B1. Both decisions and all ten patches are resolved. No findings were deferred or rejected.

- [x] [Review][Decision] **A1. Preserve case scope before ranking and during enrichment.** [src/Hexalith.Memories.Server/Search/NaturalLanguageSemanticSearchService.cs:162] Standalone and hybrid searches pass the case to Redis. Missing or mismatched enrichment is discarded for scoped queries. With a one-hit window, the live test now returns the requested case even when another case has a closer vector. Tenant-wide search still returns the nearest vector.
- [x] [Review][Decision] **B1. Pass structured filters to adapters.** [src/Hexalith.Memories.Server/Search/SyntacticSearchAdapterRequest.cs:14] The syntactic request carries the normalized search query. The semantic request carries case and CloudEvent subject. Redis adapters own escaping and query syntax. Graph keys and vector bytes retain their existing formats.
- [x] [Review][Patch] Await semantic discovery before checking syntactic presence [src/Hexalith.Memories.Server/Consistency/ConsistencyInspectionService.cs:147]. A syntactic write during discovery previously triggered orphan cleanup. The regression now returns `NoOp` and verifies neither projection is deleted.
- [x] [Review][Patch] Parse the active Server build symbols [tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryGuardTests.cs:29]. Assembly metadata supplies the symbols used by the build.
- [x] [Review][Patch] Check each type's effective namespace [tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryAnalyzer.cs:35]. Global declarations in a file with an adapter namespace are detected.
- [x] [Review][Patch] Check the 109 legacy exceptions against an independent path fixture [tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryGuardTests.cs:143]. Retiring an exception requires deleting the corresponding fixture line and lowering the ceiling. Review fixture changes alongside the allowlist.
- [x] [Review][Patch] Exercise the shared production KNN builder [src/Hexalith.Memories.Server/Adapters/Redis/RedisSemanticSearchAdapter.cs:171]. Both Redis vector search paths use it, including retries.
- [x] [Review][Patch] Assert natural-language tenant, case, vector, candidate count, retry policy, scores and order with a substituted adapter [tests/Hexalith.Memories.Server.Tests/Search/SearchAdapterSubstitutionContractTests.cs:263].
- [x] [Review][Patch] Attach focused isolation evidence in [Cross-Tenant Negative Evidence](#cross-tenant-negative-evidence).
- [x] [Review][Patch] Reconcile the [Change Log](#change-log) and [File List](#file-list) against the declared baseline.
- [x] [Review][Patch] Refresh AD-8 implementation status [_bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md:169] and verify historical claims against both snapshots below.
- [x] [Review][Patch] Share enrichment validation across syntactic enrichment consumers [src/Hexalith.Memories.Server/Search/SyntacticEnrichmentRecord.cs:24].

#### Verification and readiness

- The Release solution build produced zero warnings and zero errors. All 7,579 unit and contract tests across nine projects passed with zero skips. Union line coverage was 45,439/53,893 (84.31%, minimum 76.50%). Live integration runs passed 170/170 cases across search and publication (163), projection fences (4) and Aspire/Dapr consistency workflows (3). Benchmarks were compiled and discovered only.
- The focused Server run passed 58/58 cases, including all 22 guard cases. Before the patches, the guard accepted a Redis reference under `#if NET11_0`, a global class beside an adapter namespace and a new path with the ceiling raised to 110. After the patches, isolated mutation runs rejected all three and a separate equal-count path swap.
- Remediation category 3 is covered by `RunAsync_SyntacticWriteDuringChunkDiscovery_DoesNotRemoveLiveProjections` and the live revision fence tests. Categories 1, 2 and 4 do not apply. Dapr registration, child dispatch, migration and rollback are unchanged. Category 5 is covered by C1.
- C1 and C2 initially lacked a File List and phase ledger. The [ledger](#change-log) now reconciles 73/73 paths and all three discovery units. Historical measurements are explicitly retrospective. C3 and C4 confirm that `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" find 34.37` joins ticket 37 to `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-guard-the-provider-boundary-and-extract-search-adapters-result.md` with result status `built` and board state `review`. The readiness check for `done` is prospective. C6 has no checkpoint status columns to reconcile.

```bash
export DiffEngine_Disabled=true
dotnet build Hexalith.Memories.slnx --configuration Release -m:1 --disable-build-servers
bash ./tools/test.sh --filter 'Category!=Integration' --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract
python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json
idll=tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll
dotnet exec "$idll" -class Hexalith.Memories.IntegrationTests.Search.SyntacticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.SemanticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.GraphScopedSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Ingestion.RefreshPublicationIntegrationTests
dotnet exec "$idll" -method Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests.RevisionOrderAndPairIsolationAreEnforcedByTheAdapter
env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled dotnet exec "$idll" -class Hexalith.Memories.IntegrationTests.Consistency.ConsistencyWorkflowIntegrationTests
```

#### Epic evidence

The October 8 figures of 89 and 49 at `8c7c1e96` are historical. The following counts use the declared baseline and the reviewed worktree. They measure source files, separately from the exception list.

| Claim | At `410ac28a` | After review | Verification |
| --- | --- | --- | --- |
| Natural-language service imports StackExchange.Redis | Line 22 | No match | `git grep -n 'using StackExchange.Redis' 410ac28a -- src/Hexalith.Memories.Server/Search/NaturalLanguageSemanticSearchService.cs` and the same pattern with `rg -n` on that file |
| Server Redis imports, with Search / Activities / Consistency / Workflows | 113 (6 / 41 / 3 / 0) | 112 (0 / 41 / 0 / 0) | `git grep -l 'using StackExchange.Redis' 410ac28a -- 'src/Hexalith.Memories.Server/*.cs'` and `rg -l 'using StackExchange.Redis' src/Hexalith.Memories.Server --type cs` grouped by directory |
| Graph references outside Graph | 24 | 23 | Count files matching `GRAPH\.QUERY` or `IGraphQueryBuilder` with the same commands, excluding paths containing `/Graph/` |

`rg -l 'namespace Hexalith.Memories.Server.Adapters' src --type cs` finds eight adapter files. The 109 exceptions remain assigned to 34.59 (42) and 34.61 (67). No Search or Consistency paths remain on the list. NFR15 remains unqualified.

#### Rejected

None.

### 2026-12-27 — Incremental verification

**Code review complete.** 1 `decision-needed`, 1 `patch`, 0 `defer`, 0 rejected.

The medium review covered all 24 changes since `842be739` in four groups and checked the interactions between them. The structured requests, repair ordering and provider guard held. The following findings qualify the earlier A1 result.

- [x] [Review][Patch] **High. Match case IDs exactly before natural-language ranking** [src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs:520] — A closer `Case-A` vector previously displaced `case-a` before the ordinal enrichment check. Validate the exact TAG during provisioning, staging, write readiness, isolation verification and scoped search.
- [x] [Review][Patch] **Medium. Use a one-hit window for hybrid candidates** [tests/Hexalith.Memories.IntegrationTests/Search/SemanticSearchIntegrationTests.Fast.cs:156] — The previous ten-hit window let both seeded vectors reach enrichment, masking a missing prefilter.

#### Checks before applying the incremental fixes

The fresh Release build completed with zero errors and warnings. All 151 focused Server cases and 167 live integration cases passed without skips. The four disposable probes and three schema checks above were separate from these totals. The probes copied `NaturalLanguageSearch_CaseScopePrecedesRankingForStandaloneAndHybridCandidates`, substituting `Case-A` for `case-b` in one copy and dropping `CaseId` only when `AllowLowerResultLimit` was true in two other copies. The fourth ran the original adapter with a one-hit hybrid window. A fresh natural-language index with a case-sensitive TAG then passed the original test, the one-hit control and the case-variant probe.

```bash
export DiffEngine_Disabled=true
dotnet build Hexalith.Memories.slnx --configuration Release -m:1 --disable-build-servers
udll=tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll
idll=tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll
dotnet exec "$udll" -class Hexalith.Memories.Server.Tests.Architecture.ProviderBoundaryGuardTests -class Hexalith.Memories.Server.Tests.Search.SearchAdapterSubstitutionContractTests -class Hexalith.Memories.Server.Tests.Consistency.ConsistencyAdapterSubstitutionContractTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.RepairUnitActivityTests -class Hexalith.Memories.Server.Tests.Search.NaturalLanguageSemanticSearchServiceTests -class Hexalith.Memories.Server.Tests.Search.SemanticSearchServiceTests -class Hexalith.Memories.Server.Tests.Search.SyntacticSearchServiceTests
dotnet exec "$idll" -class Hexalith.Memories.IntegrationTests.Search.SyntacticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.SemanticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.GraphScopedSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Ingestion.RefreshPublicationIntegrationTests
dotnet exec "$idll" -method Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests.RevisionOrderAndPairIsolationAreEnforcedByTheAdapter
```

The [epic checks](#epic-evidence) reproduced the recorded counts. Runtime category 3 passed the delayed-write and revision-fence tests. Categories 1, 2 and 4 remain outside this diff. Category 5 and C1 match the [File List](#file-list). C2 matches fresh discovery below. The same ticket finder command confirmed C3 and C4 for this result and 34.37 (`built`, board `review`). No C6 checkpoint columns changed. The two findings initially blocked prospective `done`.

#### Rejected

None.

#### Applied fixes and verification

The user chose the case-sensitive index and the one-hit regression. New natural-language indexes use a case-sensitive `caseId` TAG. Existing indexes can build `caseIdExact` over the same hash field with the [operator procedure](../../../../../docs/operations/index-rebuild.md#upgrade-natural-language-case-matching-before-rollout). No deployed tenant was changed. A scoped search checks the selected alias or fallback with `FT.INFO`. It waits at most 20 times for 50 ms during a scan and reports the axis unavailable if indexing continues or the exact field is absent. Tenant-wide search skips this check.

Before the fixes, the existing test passed and both new case-variant scenarios failed. The final run passed all three, including an upgrade with existing hashes and a one-hit window on both paths. A separate two-tenant Redis Stack rehearsal retained both documents, showed zero indexing failures and preserved the control tenant's original schema.

The fresh Release build had zero warnings and errors. The focused run passed 367 Server cases. The full suite passed 7,580 unit and contract tests with 84.32% line coverage (76.50% required). The live runs passed 196 cases across search and publication (165), projection fences (4), embedding migration (24) and Aspire consistency workflows (3). The focused isolation run below overlaps these totals. Benchmarks were discovered only.

```bash
export DiffEngine_Disabled=true
dotnet build Hexalith.Memories.slnx --configuration Release -m:1 --disable-build-servers
udll=tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll
idll=tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll
dotnet exec "$udll" -class Hexalith.Memories.Server.Tests.Architecture.ProviderBoundaryGuardTests -class Hexalith.Memories.Server.Tests.Search.SearchAdapterSubstitutionContractTests -class Hexalith.Memories.Server.Tests.Consistency.ConsistencyAdapterSubstitutionContractTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.RepairUnitActivityTests -class Hexalith.Memories.Server.Tests.Search.NaturalLanguageSemanticSearchServiceTests -class Hexalith.Memories.Server.Tests.Search.SemanticSearchServiceTests -class Hexalith.Memories.Server.Tests.Search.SyntacticSearchServiceTests -class Hexalith.Memories.Server.Tests.Infrastructure.IndexSchemaDefinitionsTests -class Hexalith.Memories.Server.Tests.Infrastructure.TenantIndexReadinessVerifierTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.IndexNaturalLanguageSemanticActivityTests -class Hexalith.Memories.Server.Tests.Activities.Tenants.ProvisionRedisVectorActivityTests -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Deployment.OperationalRunbookSetTests
bash ./tools/test.sh --filter 'Category!=Integration' --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract
python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json
dotnet exec "$idll" -class Hexalith.Memories.IntegrationTests.Search.SyntacticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.SemanticSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Search.GraphScopedSearchIntegrationTests -class Hexalith.Memories.IntegrationTests.Ingestion.RefreshPublicationIntegrationTests
dotnet exec "$idll" -method Hexalith.Memories.IntegrationTests.Indexing.ProjectionRevisionFenceIntegrationTests.RevisionOrderAndPairIsolationAreEnforcedByTheAdapter
dotnet exec "$idll" -class Hexalith.Memories.IntegrationTests.Migration.EmbeddingVectorMigrationRedisIntegrationTests
env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled dotnet exec "$idll" -class Hexalith.Memories.IntegrationTests.Consistency.ConsistencyWorkflowIntegrationTests
```

All four groups and their shared call paths are complete. Runtime category 3 is covered by repair and publication tests. Category 4 covers staging schema checks and live cutover, rollback and abort. No dispatch or registration changed (categories 1 and 2). Category 5 and C1 reconcile 81/81 paths. C2 matches the Release discovery row below. C3 and C4 retain `built` and `review` for this result and ticket 34.37. C6 has no checkpoint status columns. The `done` audit is prospective.

### 2026-12-27 — Full review of the provider boundary and search adapters

**Code review complete.** 0 `decision-needed`, 5 `patch`, 2 `defer`, 0 rejected.

The medium review covered all 81 paths across the architecture record, operations guide, Server, benchmarks, integration tests and Server tests. It included the interactions between those groups. The review used the live tree at `842be739` with local changes, compared with `81860016`. These findings initially blocked acceptance.

- [x] [Review][Patch] **High. Bind scoped natural-language search to the inspected index** [src/Hexalith.Memories.Server/Adapters/Redis/RedisNaturalLanguageSemanticSearchAdapter.cs:68] — Moving the alias between inspection and ranking lost the only exact hit. The adapter now validates the physical name and tenant prefix, then uses that index for visibility, search and any bounded retry. Four live cases exercise cutover and rollback with and without a retry.
- [x] [Review][Patch] **High. Reject unusable exact case fields** [src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs:641] — A non-indexed TAG or a separator such as `-` returned zero hits for an existing case. Schema validation, readiness, isolation verification and scoped search require an indexed case-sensitive TAG with a separator outside the case ID alphabet. Tests cover RESP2 and RESP3. The [operator procedure](../../../../../docs/operations/index-rebuild.md#upgrade-natural-language-case-matching-before-rollout) includes the same checks.
- [x] [Review][Patch] **Medium. Check linked Server compilation inputs** [tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryGuardTests.cs:65] — The guard missed provider calls in linked files outside the Server tree. MSBuild now records those compile inputs, and the guard scans their physical paths regardless of their display names.
- [x] [Review][Patch] **Medium. Share the snapshot field lookup** [src/Hexalith.Memories.Server/Consistency/ConsistencyHashSnapshot.cs:16] — Inspection and graph repair now use one lookup. Tests exercise mixed-case field names and projection fences from ordinal dictionaries.
- [x] [Review][Patch] **Medium. Distinguish an incompatible schema from a running scan** [src/Hexalith.Memories.Server/Search/SearchEndpointDegradationResponses.cs:42] — The endpoint logs `INDEX_SCHEMA_INCOMPATIBLE` or `INDEX_REBUILD_IN_PROGRESS` and advises operators to check the index or callers to wait, respectively. Both responses retain HTTP 503, `BACKEND_UNAVAILABLE` and `Retry-After`.
- [x] [Review][Defer] **High. Keep case variants separate in syntactic and raw semantic search** [src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs:453] — deferred: Both `SearchAsync_CaseScoping_ShouldFilterByCase` tests returned `mu-case2` from `Case-Alpha` for `case-alpha` after replacing the second case ID. The same tests failed on `81860016`. Both schemas already folded case before this extraction. Track exact filtering before ranking and upgrade coverage for both indexes separately from the natural-language change.
- [x] [Review][Defer] **Medium. Classify semantic errors on the fallback index** [src/Hexalith.Memories.Server/Adapters/Redis/RedisSemanticSearchAdapter.cs:102] — deferred: The baseline service at `81860016` already called the fallback inside a missing-index handler. The same pattern at lines 102 and 215 bypasses the sibling syntax and dimension handlers. A populated Redis index rejected a 12-byte query against an 8-byte vector field. The substitute test supplies the classified status directly. Cover a missing alias with a populated incompatible base index for both search paths.

#### Verification before applying the patches

- The three Release builds passed without warnings or errors in a disposable copy. For each of `Server.Tests`, `IntegrationTests` and `Benchmarks`, I ran `dotnet build "tests/Hexalith.Memories.$p" -c Release -m:1 --disable-build-servers -p:MinVerVersionOverride=1.0.0`.
- I reran the focused Server, search and publication, revision fence and migration commands under [Applied fixes and verification](#applied-fixes-and-verification). All 367 Server and 193 integration cases (165 + 4 + 24) passed without skips. These include the [negative isolation checks](#cross-tenant-negative-evidence). I did not rerun the full suite, coverage, benchmark workloads or the Aspire consistency workflow. The separate probes above used disposable inputs.
- Runtime categories 1 and 2 have no dispatch changes. The delayed-write and revision tests cover category 3. Category 4 remains open for the alias switch during a scoped read. Test the switch between schema selection and search on both cutover and rollback. Category 5 uses C1.
- The [epic checks](#epic-evidence) reproduced the historical, baseline and live counts. At `8c7c1e96`, the original spine was under `_bmad-output/planning-artifacts/architecture/architecture-memories-2026-09-09/ARCHITECTURE-SPINE.md` at line 141. The live guard still permits 109 exceptions (42 and 67), with none in Search or Consistency.
- C1 and C2 match the ledger below. C3 and C4 passed for the current state. `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" find 34.37` matched only `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-guard-the-provider-boundary-and-extract-search-adapters-result.md` with status `built` and board state `review`. C6 has no checkpoint status columns. Prospective `done` remains blocked pending fixes and fresh verification.

#### Patch verification

All five fixes passed verification. The two inherited findings remain in the deferred-work record. No deployed tenant was changed.

- The Release solution build passed with zero warnings and errors. I reran the commands under [Applied fixes and verification](#applied-fixes-and-verification) with `-p:MinVerVersionOverride=1.0.0` for the disposable build. The focused Server command also included `-class Hexalith.Memories.Server.Tests.Endpoints.SearchEndpointDegradationTests -class Hexalith.Memories.Server.Tests.Consistency.ConsistencyInspectionServiceTests -class Hexalith.Memories.Server.Tests.Search.GraphScopedSearchTests`. All 440 cases passed.
- The full suite passed 7,590 unit and contract cases across nine projects. Line coverage was 45,469/53,915 (84.33%) against a 76.50% gate. Benchmark verification covered compilation and discovery only.
- The first combined Redis run reached three assertions during initial scans. The fixtures now wait up to 30 seconds for setup. The production wait remains 20 polls of 50 ms. After `dotnet build tests/Hexalith.Memories.IntegrationTests -c Release -m:1 --disable-build-servers --no-dependencies --no-restore -p:MinVerVersionOverride=1.0.0`, the search and publication rerun passed 171/171. The 4 projection fence, 24 migration and 3 Aspire consistency cases also passed, for 202 live cases in total. The [eight isolation cases](#cross-tenant-negative-evidence) overlap this total.
- In a disposable build, a linked `../LinkedProvider.cs` called `StackExchange.Redis.ConnectionMultiplexer.Connect` through an object-returning method. All 22 guard cases initially passed. With the new guard, exactly one of 23 failed as intended and identified the physical file and provider. All 23 passed without the injected file.
- All six groups and their shared paths are complete. Runtime categories 1 and 2 have no dispatch changes. Delayed writes and projection fences cover category 3. Category 4 covers alias movement between inspection and ranking in both directions, bounded retries, and migration cutover, rollback and abort. Category 5 and C1 reconcile 82/82 paths. C2 matches the discovery row below. C3 and C4 retain `built` and `review` for 34.37. C6 has no checkpoint status columns. The `done` audit is prospective.

#### Rejected

None.

### Final review readiness audit

On 2026-12-27 I checked Story 34.37 at `a3e72d37` on `main`. The two merges preserved the reviewed trees. `git diff --exit-code 842be739 f2b00ee3` and `git diff --exit-code 74ed48cb 641aa6ed` both returned 0. [PR #98](https://github.com/Hexalith/Hexalith.Memories/pull/98) delivered the final five patches. The [merge run](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52108984688) stopped at the CI/CD ownership check. [CI on current main](https://github.com/Hexalith/Hexalith.Memories/actions/runs/52110617542) passed after the central update.

- **C1 passed.** The final [Change Log](#change-log) row accounts for all 119 paths. The 69 implementation paths and 40 review paths overlap on 27. Their union matches the 82 [File List](#file-list) entries in both directions, including 40 additions, 41 modifications and one deletion. `git diff --name-status --find-renames -z 410ac28a --` found no renames. `git diff --check` passed. The [37 exclusions](#file-list-exclusions) have separate owners. No untracked paths remained.
- **C2 passed.** All review groups and their shared paths are complete. All eight rows reconcile from the original baseline. Release discovery before and after the checks returned identical method lists. The SDK and CI/CD updates changed no counts.
- **C3 passed.** The actual result was `built` (board `review`) when I evaluated prospective `done`. No dependency or approval remained open.
- **C4 passed.** `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" find 34.37` resolved only ticket 37 and `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-guard-the-provider-boundary-and-extract-search-adapters-result.md`.
- **C6 passed.** This result and its history contain no `Review status` or `Review state` columns. All five final patches have passing evidence. The [two inherited findings](../../../deferred-work.md#deferred-from-code-review-of-story-guard-the-provider-boundary-and-extract-search-adapters-resultmd-2026-12-27) remain deferred. They concern case variants in syntactic and raw semantic search and error classification on the fallback semantic index.

I reran the [Release commands](#applied-fixes-and-verification) with SDK 11.0.101 and the three extra Server classes from [patch verification](#patch-verification) in a disposable checkout. All 34 projects built without warnings or errors. All 7,590 unit and contract cases passed across nine projects with zero skips. Union line coverage reached 45,471/53,915 (84.34%, minimum 76.50%). The 440 focused Server cases and [eight isolation cases](#cross-tenant-negative-evidence) passed and overlap the larger runs. Benchmarks were compiled and discovered only.

The [epic checks](#epic-evidence) reproduced the recorded counts. The guard and substitution tests confirmed both acceptance criteria, including tenant scope, ranking inputs and error handling across seven registered adapters. Search and Consistency have zero SDK references and zero exceptions. In a separate disposable copy, `DiffEngine_Disabled=true dotnet exec "$udll" -class Hexalith.Memories.Server.Tests.Architecture.ProviderBoundaryGuardTests` rejected exactly the two injected violations in 23 cases. It identified a conditional Redis reference in `../LinkedProvider.cs` and rejected a 110th exception despite the raised ceiling. Stories 34.59 and 34.61 still own the 109 exceptions elsewhere. NFR15 remains unqualified.

Runtime checks passed for delayed writes and revision fences (category 3), alias changes, retries, cutover, rollback and abort (category 4). The 202 live cases comprised 171 search and publication, four revision fence, 24 migration and three Aspire/Dapr consistency cases. No Dapr registration or child dispatch changed (categories 1 and 2). C1 covers category 5.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-specific syntactic and semantic keys and indexes, graph traversal, consistency reads and natural-language case scope.
**Tests:** `SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults`, `NaturalLanguageSearch_CaseScopePrecedesRankingForStandaloneAndHybridCandidates`, `ScopedNaturalLanguageSearch_ForeignIndexNameOrPrefix_RejectsAlias`, `SyntacticSearchService_SubstitutedAdapter_RejectsForeignTenantKeysAndInvalidTenantBeforeAdapterCall`, `SemanticSearchService_SubstitutedAdapters_PreserveDimensionMismatchMissingIndexAndTenantIsolationErrors`, `FalkorDbGraphSearchAdapter_RejectsInvalidTenantBeforeBackendCall`, `ConsistencyServicesAndFalkorDbAdapter_RejectInvalidTenantBeforeBackendCall`.
**Command:** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -method '*.SearchAsync_TenantIsolation_ShouldNotReturnCrossTenantResults' -method '*.NaturalLanguageSearch_CaseScopePrecedesRankingForStandaloneAndHybridCandidates' -method '*.ScopedNaturalLanguageSearch_ForeignIndexNameOrPrefix_RejectsAlias'`
**Result:** 8/8 live cases passed. The adapter rejected aliases with a foreign physical index name or key prefix. Searches excluded foreign results and the scoped candidate won before ranking. The focused Server command below passed 58/58 cases in the first review, including invalid-tenant rejection before dependency calls and foreign key rejection. These focused runs overlap the suite totals.

```bash
DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Architecture.ProviderBoundaryGuardTests -class Hexalith.Memories.Server.Tests.Search.SearchAdapterSubstitutionContractTests -class Hexalith.Memories.Server.Tests.Consistency.ConsistencyAdapterSubstitutionContractTests -class Hexalith.Memories.Server.Tests.Activities.Indexing.RepairUnitActivityTests
```

## Change Log

Dates record measurement on December 27. The first two rows are retrospective checks of Git snapshots because the original result lacked a phase ledger. The baseline was built from a disposable archive with the checkout's references using `dotnet build "tests/Hexalith.Memories.$p" -c Release -m:1 --disable-build-servers -p:MinVerVersionOverride=1.0.0` for each listed project. All counts use unfiltered xUnit v3 Release test methods. Each pair of deltas gives the phase and cumulative story change. The external delta is +0 for each project in every phase.

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-27 | create-story | Measure the declared baseline at `410ac28a`. | Server 2,960 → 2,960 (+0/+0), Integration 682 → 682 (+0/+0), Benchmarks 17 → 17 (+0/+0) methods. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | Baseline only, matched 0/0 at `git diff --name-status 410ac28a..410ac28a`. No exclusions. |
| 2026-12-27 | dev-story | Verify the extraction, guard and substitution tests at `842be739`. | Server 2,960 → 2,989 (+29/+29), Integration 682 → 682 (+0/+0), Benchmarks 17 → 17 (+0/+0) methods. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | matched 69/69 from `git diff --name-status --no-renames -z 410ac28a 842be739 --` after the 27 owned exclusions below. Cross-checked with `git diff --name-status 81860016..842be739`. |
| 2026-12-27 | code-review | Complete all five groups. Add two guard methods, one repair regression and one live case-scope method. Strengthen existing substitution tests and add a mixed-namespace theory case. | Server 2,989 → 2,992 (+3/+32), Integration 682 → 683 (+1/+1), Benchmarks 17 → 17 (+0/+0) methods. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | matched 73/73 from `git diff --name-status --no-renames -z 410ac28a --` (99 tracked) and `git ls-files --others --exclude-standard -z` (one new fixture) after the same 27 exclusions. Cross-checked with `git diff --name-status --no-renames -z 81860016 --` plus the untracked fixture. |
| 2026-12-27 | code-review | Incremental review of all four groups since `842be739`. Record the case-variant and hybrid test findings. No product or test changes. | Server 2,992 → 2,992 (+0/+32), Integration 683 → 683 (+0/+1), Benchmarks 17 → 17 (+0/+0) methods. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | matched 73/73 from `git diff --name-status --no-renames -z 410ac28a --` and `git ls-files --others --exclude-standard -z` after the 27 owned exclusions below. |
| 2026-12-27 | code-review | Resolve the two incremental findings. Verify new and upgraded indexes, readiness, scoped ranking and the operator procedure. | Server 2,992 → 2,993 (+1/+33), Integration 683 → 683 (+0/+1), Benchmarks 17 → 17 (+0/+0) methods. Two additional live cases share the existing theory method. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | matched 81/81 from `git diff --name-status --no-renames -z 410ac28a --` (107 tracked) and `git ls-files --others --exclude-standard -z` (one fixture), excluding the same 27 upstream paths. |
| 2026-12-27 | code-review | Complete the six groups and record five patches and two inherited issues. No product or test changes. | Server 2,993 → 2,993 (+0/+33), Integration 683 → 683 (+0/+1), Benchmarks 17 → 17 (+0/+0) methods. External change +0 each. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | matched 82/82 from `git diff --name-status --no-renames -z 410ac28a --` and `git ls-files --others --exclude-standard -z` after the same 27 exclusions. Includes the deferred-work record and untracked fixture. |
| 2026-12-27 | code-review | Apply and verify five patches. Cover linked sources, unusable TAGs, scan and schema errors, alias switches and foreign prefixes. Strengthen mixed-case snapshot checks. | Server 2,993 → 2,997 (+4/+37), Integration 683 → 685 (+2/+3), Benchmarks 17 → 17 (+0/+0) methods. External change +0 each. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | matched 82/82 from `git diff --name-status --no-renames -z 410ac28a --` and `git ls-files --others --exclude-standard -z` after the same 27 exclusions. Includes the deferred-work record and untracked fixture. |
| 2026-12-27 | code-review | Verify the merged implementation and all review groups on `main` at `a3e72d37`. Reconcile ten additional upstream paths. No product or test changes. | Server 2,997 → 2,997 (+0/+37), Integration 685 → 685 (+0/+3), Benchmarks 17 → 17 (+0/+0) methods. External change +0 each. `for p in Server.Tests IntegrationTests Benchmarks; do echo "$p"; DiffEngine_Disabled=true dotnet exec "tests/Hexalith.Memories.$p/bin/Release/net11.0/Hexalith.Memories.$p.dll" -list tests \| tail -n +3 \| grep -c .; done` | matched 82/82 from `git diff --name-status --no-renames -z 410ac28a a3e72d37 --` and independently from `git diff --name-status --no-renames -z 410ac28a --` plus `git ls-files --others --exclude-standard -z`. Both have 119 paths less the 37 owned exclusions. |

2026-12-27. `built` → `done` for Story 34.37 via `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" mark 34.37 done`. The [final audit](#final-review-readiness-audit) confirmed both acceptance criteria on `main` and preserved the two deferred findings. The finder confirmed `done` in the result and on the board.

## File List

Cumulative changes from the declared baseline. A = added, M = modified, D = deleted.

- `_bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` (M)
- `_bmad-output/initiative-memories/deferred-work.md` (M)
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-guard-the-provider-boundary-and-extract-search-adapters-result.md` (A)
- `docs/operations/index-rebuild.md` (M)
- `src/Hexalith.Memories.Server/Adapters/FalkorDb/FalkorDbConsistencyGraphStoreAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Adapters/FalkorDb/FalkorDbGraphSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Adapters/Redis/RediSearchErrorClassifier.cs` (A)
- `src/Hexalith.Memories.Server/Adapters/Redis/RedisConsistencyDocumentStoreAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Adapters/Redis/RedisNaturalLanguageSemanticSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Adapters/Redis/RedisSemanticSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Adapters/Redis/RedisSyntacticEnrichmentAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Adapters/Redis/RedisSyntacticSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Consistency/ConsistencyGraphNodeMergeRequest.cs` (A)
- `src/Hexalith.Memories.Server/Consistency/ConsistencyGraphProbeResult.cs` (A)
- `src/Hexalith.Memories.Server/Consistency/ConsistencyHashSnapshot.cs` (A)
- `src/Hexalith.Memories.Server/Consistency/ConsistencyInspectionService.cs` (M)
- `src/Hexalith.Memories.Server/Consistency/ConsistencyVectorHashSnapshot.cs` (A)
- `src/Hexalith.Memories.Server/Consistency/GraphNodeMerger.cs` (M)
- `src/Hexalith.Memories.Server/Consistency/IConsistencyDocumentStoreAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Consistency/IConsistencyGraphStoreAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Consistency/SemanticIndexer.cs` (M)
- `src/Hexalith.Memories.Server/Endpoints/GraphEndpoints.cs` (M)
- `src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs` (M)
- `src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj` (M)
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` (M)
- `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs` (M)
- `src/Hexalith.Memories.Server/Infrastructure/TenantIndexReadinessVerifier.cs` (M)
- `src/Hexalith.Memories.Server/Ingestion/SemanticKeyDiscovery.cs` (M)
- `src/Hexalith.Memories.Server/Search/GraphScopedSearch.cs` (M)
- `src/Hexalith.Memories.Server/Search/GraphTraversalResult.cs` (A)
- `src/Hexalith.Memories.Server/Search/GraphTraversedNode.cs` (A)
- `src/Hexalith.Memories.Server/Search/IGraphSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Search/INaturalLanguageSemanticSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Search/ISemanticSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Search/ISyntacticEnrichmentAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Search/ISyntacticSearchAdapter.cs` (A)
- `src/Hexalith.Memories.Server/Search/NaturalLanguageSearchAdapterRequest.cs` (A)
- `src/Hexalith.Memories.Server/Search/NaturalLanguageSearchAdapterResult.cs` (A)
- `src/Hexalith.Memories.Server/Search/NaturalLanguageSemanticSearchService.cs` (M)
- `src/Hexalith.Memories.Server/Search/RediSearchErrorClassifier.cs` (D)
- `src/Hexalith.Memories.Server/Search/SearchBackendUnavailableException.cs` (A)
- `src/Hexalith.Memories.Server/Search/SearchEndpointDegradationLog.cs` (M)
- `src/Hexalith.Memories.Server/Search/SearchEndpointDegradationResponses.cs` (M)
- `src/Hexalith.Memories.Server/Search/SemanticSearchAdapterRequest.cs` (A)
- `src/Hexalith.Memories.Server/Search/SemanticSearchAdapterResult.cs` (A)
- `src/Hexalith.Memories.Server/Search/SemanticSearchBackendStatus.cs` (A)
- `src/Hexalith.Memories.Server/Search/SemanticSearchHit.cs` (A)
- `src/Hexalith.Memories.Server/Search/SemanticSearchService.cs` (M)
- `src/Hexalith.Memories.Server/Search/SyntacticEnrichmentRecord.cs` (A)
- `src/Hexalith.Memories.Server/Search/SyntacticSearchAdapterRequest.cs` (A)
- `src/Hexalith.Memories.Server/Search/SyntacticSearchAdapterResult.cs` (A)
- `src/Hexalith.Memories.Server/Search/SyntacticSearchBackendStatus.cs` (A)
- `src/Hexalith.Memories.Server/Search/SyntacticSearchService.cs` (M)
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs` (M)
- `tests/Hexalith.Memories.Benchmarks/BenchmarkSuiteTests.cs` (M)
- `tests/Hexalith.Memories.Benchmarks/Fixtures/BenchmarkFixture.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Indexing/ProjectionRevisionFenceIntegrationTests.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/RefreshPublicationIntegrationTests.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Search/GraphScopedSearchIntegrationTests.Fast.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Search/GraphScopedSearchIntegrationTests.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Search/SemanticSearchIntegrationTests.Fast.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Search/SemanticSearchIntegrationTests.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Search/SyntacticSearchIntegrationTests.Fast.cs` (M)
- `tests/Hexalith.Memories.IntegrationTests/Search/SyntacticSearchIntegrationTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/IndexNaturalLanguageSemanticActivityTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/RepairUnitActivityTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/ProvisionRedisVectorActivityTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryAllowlist.cs` (A)
- `tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryAllowlistEntry.cs` (A)
- `tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryAnalyzer.cs` (A)
- `tests/Hexalith.Memories.Server.Tests/Architecture/ProviderBoundaryGuardTests.cs` (A)
- `tests/Hexalith.Memories.Server.Tests/Consistency/ConsistencyAdapterSubstitutionContractTests.cs` (A)
- `tests/Hexalith.Memories.Server.Tests/Consistency/ConsistencyInspectionServiceTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Endpoints/SearchEndpointDegradationTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Fixtures/Architecture/ProviderBoundaryApprovedPaths.txt` (A)
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/TenantIndexReadinessVerifierTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Search/GraphScopedSearchTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Search/NaturalLanguageSemanticSearchServiceTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Search/SearchAdapterSubstitutionContractTests.cs` (A)
- `tests/Hexalith.Memories.Server.Tests/Search/SemanticSearchServiceTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Search/SyntacticSearchServiceTests.cs` (M)
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs` (M)

### File List Exclusions

`git diff --name-status 410ac28a..81860016` accounts for the first 27 paths. The ten additional paths come from `git diff --name-status f2b00ee3..b64fdc2e`. The later delivery in `git diff --name-status 641aa6ed..a3e72d37` touches the same four CI/CD paths.

- `_bmad-output/backlog/bug-fix-ci-cd-and-release-2026-08-30-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/bug-redis-ingest-race-and-cancellation-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-diagnose-workflow-readiness-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-dw-18-redis-ingest-race-proof-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-dw-812-separate-release-preparation-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-dw-812-separate-release-preparation.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-publish-epic-23-review-and-eventstore-evidence-2026-08-02-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-publish-telemetry-evidence-and-baselines-2026-08-01-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-refresh-sdk-and-release-tooling-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-sdk-package-refresh-and-release-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/backlog/story-source-inventory-refresh-and-domain-host-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/epic-keep-tenant-memory-durable-and-isolated.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-admit-internal-calls-only-with-allowlist-grant-and-active-st-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-amend-live-tenant-grants-through-the-lifecycle-workflow-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-compose-collision-safe-keys-through-a-registered-codec-famil-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-materialize-provisioning-grants-from-lifecycle-evidence-plan.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-route-pubsub-tenant-from-authenticated-channel-plan.md.local-draft` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `_bmad-output/initiative-memories/tickets/epic-observability-and-performance-hardening/epic-observability-and-performance-hardening.md` — owner: Jérôme Piquot; upstream board reconciliation in e5f7d067.
- `references/Hexalith.AI.Tools` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.CiCd` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.Commons` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.EventStore` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.FrontComposer` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.McpCli` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.Platform` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.PolymorphicSerializations` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `references/Hexalith.Tenants` — owner: Jérôme Piquot; upstream submodule pins in 81860016.
- `.github/hexalith-ci.json` — owner: Hexalith.CiCd; delivered CI configuration in 31a5089b and a3e72d37.
- `.github/workflows/ci.yml` — owner: Hexalith.CiCd; delivered CI workflow in 31a5089b, b64fdc2e and a3e72d37.
- `.github/workflows/release.yml` — owner: Hexalith.CiCd; delivered release workflow in 31a5089b and a3e72d37.
- `references/Hexalith.Builds` — owner: Hexalith.CiCd; delivered Builds pins in 31a5089b and a3e72d37.
- `Directory.Packages.props` — owner: Jérôme Piquot; updated Aspire and validation packages in d5b668aa.
- `README.md` — owner: Jérôme Piquot; refreshed prerequisites in d5b668aa.
- `aspire.config.json` — owner: Jérôme Piquot; updated the Aspire version in d5b668aa.
- `docs/dev/quickstart.md` — owner: Jérôme Piquot; refreshed SDK instructions in d5b668aa.
- `global.json` — owner: Jérôme Piquot; selected .NET SDK 11.0.101 in d5b668aa.
- `src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` — owner: Jérôme Piquot; selected Aspire AppHost SDK 17.0.2 in d5b668aa.
