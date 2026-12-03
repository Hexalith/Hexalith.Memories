### DW-13: `MEM-2-ASPIRATE` and `MEM-3-OPENAPI` target Story 19.2 unless the story

origin: migrated from legacy ledger ("Deferred Register Backlog Home Rollup (2026-06-30)"), 2026-09-01
location: n/a
reason: - `MEM-2-ASPIRATE` and `MEM-3-OPENAPI` target Story 19.2 unless the story explicitly accepts or reassigns them.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/19-2-downstream-contract-artifact-generation-decisions.md:7 records Status: done.

### DW-14: `12.4-RV20` and `15.1-RV1` through `15.1-RV16` target Story 19.3 unless the

origin: migrated from legacy ledger ("Deferred Register Backlog Home Rollup (2026-06-30)"), 2026-09-01
location: n/a
reason: - `12.4-RV20` and `15.1-RV1` through `15.1-RV16` target Story 19.3 unless the story explicitly accepts or reassigns them.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/19-3-release-preflight-and-baseline-evidence-residual-sweep.md:7 records Status: done.

### DW-15: `15.2-RV1` through `15.2-RV9` and Story 15.3 migration-marker residuals

origin: migrated from legacy ledger ("Deferred Register Backlog Home Rollup (2026-06-30)"), 2026-09-01
location: n/a
reason: - `15.2-RV1` through `15.2-RV9` and Story 15.3 migration-marker residuals target Story 19.4 unless the story explicitly accepts or reassigns them.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/19-4-provider-registry-and-migration-residual-sweep.md:7 records Status: done.

### DW-16: Other active `open` or `carried-forward` entries are classified by Story 19.1

origin: migrated from legacy ledger ("Deferred Register Backlog Home Rollup (2026-06-30)"), 2026-09-01
location: n/a
reason: - Other active `open` or `carried-forward` entries are classified by Story 19.1
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/19-1-deferred-register-active-entry-classification-sweep.md:7 records Status: done.

### DW-17: 20.5-A41-ACCESS-TELEMETRY-RETENTION: carried-forward. Audit finding A41 also requires a bounded retention/TTL policy for access telemetry. Story 20.5 implemented inbound request rate limiting and expanded mutating-operation audit emission, but retention is intentionally kept separate because access telemetry storage ownership and purge cadence need an operator-facing policy decision.

origin: migrated from legacy ledger ("Story 20.5 Deferred Retention Slice (2026-07-04)"), 2026-09-01
location: docs/dev/telemetry.md`, the Story 27.1 architecture decision, the selected access-telemetry sink/storage deployment and purge implementation, and focused lifecycle/tenant-privacy tests, or this entry updated to a complete explicit accepted-debt disposition.
reason: - **20.5-A41-ACCESS-TELEMETRY-RETENTION - carried-forward.** Audit finding A41 also requires a bounded retention/TTL policy for access telemetry. Story 20.5 implemented inbound request rate limiting and expanded mutating-operation audit emission, but retention is intentionally kept separate because access telemetry storage ownership and purge cadence need an operator-facing policy decision. - ID: 20.5-A41-ACCESS-TELEMETRY-RETENTION - Status: carried-forward - Source story: 20-5-inbound-rate-limiting-quotas-and-audit-completeness - Backlog home: Epic 27, registered Stories 27.1-27.4, plus the held C1 successor definitions in approved Sprint Change Proposal 2026-08-01. Story 27.3 owns C0 and independent C2/C3/C4 adapter qualification; all twenty-five C1 gates have no registered story owner; Story 27.4 owns deployment-shaped verification and close-out but remains `backlog` until compliant successor files are later registered and every C1 gate passes on its own evidence. Production lifecycle writes remain disabled and A41 remains open. Scheduling or a held proposal annex does not satisfy the resolution gate. **Corrected 2026-08-01 by approved Sprint Change Proposal 2026-08-01.** - Target artifact: `docs/dev/telemetry.md`, the Story 27.1 architecture decision, the selected access-telemetry sink/storage deployment and purge implementation, and focused lifecycle/tenant-privacy tests, or this entry updated to a complete explicit accepted-debt disposition. - Resolution gate: Keep this entry `carried-forward` and the matching sprint action `open` until bounded retention/TTL is implemented, documented, and validated, or accepted debt records a named approver and owner, affected storage/scope, rationale, risk and consequence, compensating controls, and a time-bounded review/expiry date or measurable reopen trigger. - Re-open trigger: Review before any claim that A41 is fully closed, before any production-retention assurance is made, and at the accepted-debt review/expiry trigger if that path is selected. - Rationale: Inbound quotas and audit completeness are implemented in Story 20.5; access telemetry retention remains unaddressed and is carried forward to avoid falsely closing the A41 retention requirement. Owner: operations maintainer / security remediation owner. **Current correction 2026-09-01:** Story 27.21 is the registered `in-progress` owner of C1.15; the remaining twenty-four C1 gates stay unowned. This dated correction changes no A41, Production-write, Story 27.4, or deferred-record status.
status: done 2026-11-01
archived: 2026-11-23
resolution: 2026-11-01 — Resolved by accepted debt; not closed as qualified (`_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01.md`). Evidence: bounded retention/TTL is implemented by Story 27.2 and functionally validated by Story 27.4 run `0673d50339f4e1058c26e3a9b2d680a2` (real Dapr 1.18.1 / PostgreSQL 18.6; native TRX 1/1; `functional-observations-passed`; verified disposal; `_bmad-output/implementation-artifacts/tests/27-4-retention-verification-evidence.md`). Approver and owner: Jérôme Piquot (`github:user:6775094`). Scope of the debt: Production use of the PostgreSQL access-telemetry lifecycle store — two-writer Production shape; workload/sidecar/actor/Placement/Scheduler/backend fault recovery; backup/restore; physical tuple deletion and reclamation; capacity at the 151.2M-record / 7-day envelope. Evidence limits: one writer, Development, file secrets and development UTC, 3600-second retention, logical expiry / strong absence / due-index and reminder progress only. Rationale: no Production consumer exists and lifecycle writes are disabled. Risk and consequence: Production access telemetry exists only as JSON-console/OTLP emission (tenant, user and operation fields of `AccessTelemetryEvent`) whose retention is set by the operator's log platform; Memories does not bound Production retention while the store is disabled. Compensating controls: (1) operators configure access-telemetry retention of 7 days or less on the log/OTLP backend (`docs/operations/access-telemetry-lifecycle.md`, section "Production access-telemetry retention"); (2) the Memories Production overlay keeps `ACCESS_TELEMETRY_ENABLED=false`, pinned in CI by `tests/tooling/access_telemetry_c1` (`ci.yml:388`) and `integration-fast` (`ci.yml:545`), and lifecycle `replicas: 0`, pinned by `AccessTelemetryA41CloseOutTests` and `ProductionDeploymentArtifactsTests` in `test-unit-contract` (`ci.yml:421`); (3) the Production options validator requires Dapr-configuration retention and a 64-hex component profile hash, and the overlay ships `unproven`; (4) the PRD states access telemetry is not a retention-compliance guarantee (`prd.md:551`). Reopen trigger: any Production deployment path (the Memories overlay or Platform composition through manifest reference `accesstelemetrylifecycle-enabled`) that sets `AccessTelemetryLifecycle:Enabled=true` or runs a lifecycle Deployment above zero replicas; reopening this entry also reopens DW-730. Review date: 2027-05-01 (sprint-status Epic 27 action item).
decision: 2026-11-01 resolve-by-accepted-debt — owner Jérôme Piquot answered "yes" to D1–D4 of sprint-change-proposal-2026-11-01.md (Story 27.4 scope reset).
decision: 2026-09-01 Implement bounded retention — Define the approved period and scope, implement purge or TTL behavior, document it, and add privacy verification.
decision: 2026-09-01 Implement bounded retention — Define the approved period and scope, implement purge or TTL behavior, document it, and add privacy verification.

### DW-18: 18.4-REDIS-RACE: accepted. Real two-thread Redis race test for the Story 18.4 atomic ingest-dedup reservation runs only in an Aspire/Testcontainers lane this sandbox cannot execute.

origin: migrated from legacy ledger ("New accepted-debt entries (Epic 18 retrospective Action Item 4)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Ingestion/IngestDedupReservationTests.cs (real-Redis / Aspire-Testcontainers concurrency lane)
reason: - **18.4-REDIS-RACE - accepted.** Real two-thread Redis race test for the Story 18.4 atomic ingest-dedup reservation runs only in an Aspire/Testcontainers lane this sandbox cannot execute. - ID: 18.4-REDIS-RACE - Status: accepted - Source story: 19-1-deferred-register-active-entry-classification-sweep - Target artifact: tests/Hexalith.Memories.Server.Tests/Ingestion/IngestDedupReservationTests.cs (real-Redis / Aspire-Testcontainers concurrency lane) - Re-open trigger: before any production claim about concurrent ingest, run the real two-thread Redis race wherever a Docker/Aspire lane is available, or that lane becomes runnable in CI. - Rationale: Story 18.4 is substitute-proven by a deterministic winner/loser reservation test and unit-proven today; the real two-thread Redis race is infra-lane-deferred because this sandbox cannot run the Docker/Aspire lane. Owner: Amelia / release maintainer. [Source: epic-18-retro-2026-06-25.md Action Item 4; Story 18.4 / MEM-4]
status: done 2026-09-01
archived: 2026-11-23
resolution: resolved by sweep bundle dw-redis-ingest-race-proof
resolution-undo: 359d6619c61ffa57f0fd81f56e167e58a181ed120faa003eb485b6f0fda64b4a 2026-09-01 7374617475733a206f70656e

### DW-19: 18.8-DAPR-SMOKE: accepted. Dapr-sidecar pub/sub smoke for cross-module event delivery (Story 18.8) runs only in an Aspire/Testcontainers lane this sandbox cannot execute.

origin: migrated from legacy ledger ("New accepted-debt entries (Epic 18 retrospective Action Item 4)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests (Dapr-sidecar pub/sub smoke lane over /events/ingest)
reason: - **18.8-DAPR-SMOKE - accepted.** Dapr-sidecar pub/sub smoke for cross-module event delivery (Story 18.8) runs only in an Aspire/Testcontainers lane this sandbox cannot execute. - ID: 18.8-DAPR-SMOKE - Status: accepted - Source story: 19-1-deferred-register-active-entry-classification-sweep - Target artifact: tests/Hexalith.Memories.IntegrationTests (Dapr-sidecar pub/sub smoke lane over /events/ingest) - Re-open trigger: before any production claim about cross-module event delivery, run the Dapr-sidecar pub/sub smoke wherever a Docker/Aspire lane is available, or that lane becomes runnable in CI. - Rationale: Story 18.8 is proven today by in-process HTTP E2E tests over `/events/ingest`; the Dapr-sidecar smoke is infra-lane-deferred because this sandbox cannot run the sidecar lane. Owner: Amelia / release maintainer. [Source: epic-18-retro-2026-06-25.md Action Item 4; Story 18.8]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.cs:123-134

### DW-22: 12.6-RV5: resolved. The `EmbeddingInputContentKindTests` telemetry

origin: migrated from legacy ledger ("Story 15.5 Triage Rollup (2026-05-15)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs
reason: - **12.6-RV5 - resolved.** The `EmbeddingInputContentKindTests` telemetry assertions now use per-test unique tenant ids, tenant-filtered captures, and a thread-safe capture queue, removing the dormant static-meter contamination risk that originally motivated the S11-FA release-lane baseline. - ID: 12.6-RV5 - Status: resolved - Source story: deferred-work-implementation-2026-05-19 - Target artifact: tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs - Re-open trigger: `EmbeddingInputContentKindTests` flakes again, or another story adds a concurrent `MemoriesMeter.EmbeddingApiCalls` assertion path that could share static meter captures. - Evidence: The focused telemetry tests now call `UniqueTenantId(...)`, capture only matching `tenant_id` measurements from `MemoriesMeter.EmbeddingApiCalls`, store observations in `ConcurrentQueue<(TenantId, ContentKind, Delta)>`, and assert a single matching metric event per test case.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs:87-89

### DW-23: Story-9.3-ProjectionRegistryCrossCheck: resolved. Handler mismatch

origin: migrated from legacy ledger ("Story 15.5 Triage Rollup (2026-05-15)"), 2026-09-01
location: src/Hexalith.Memories.EventStore/IProjectionBindingProvider.cs; src/Hexalith.Memories.EventStore/ProjectionBinding.cs; src/Hexalith.Memories.EventStore/ProjectionBindingSnapshot.cs; src/Hexalith.Memories.Server/Handlers/HandlerMismatchDetector.cs; src/Hexalith.Memories.Server/Handlers/ProjectionBindingMatcher.cs; tests/Hexalith.Memories.Server.Tests/Handlers/HandlerMismatchDetectorTests.cs
reason: - **Story-9.3-ProjectionRegistryCrossCheck - resolved.** Handler mismatch detection now has a repository-owned projection binding provider contract and emits `ProjectionBindingMissing` only when an authoritative tenant-scoped registry proves a configured route lacks a runtime projection binding. - ID: Story-9.3-ProjectionRegistryCrossCheck - Status: resolved - Source story: 16-1-projection-registry-cross-check-design - Target artifact: src/Hexalith.Memories.EventStore/IProjectionBindingProvider.cs; src/Hexalith.Memories.EventStore/ProjectionBinding.cs; src/Hexalith.Memories.EventStore/ProjectionBindingSnapshot.cs; src/Hexalith.Memories.Server/Handlers/HandlerMismatchDetector.cs; src/Hexalith.Memories.Server/Handlers/ProjectionBindingMatcher.cs; tests/Hexalith.Memories.Server.Tests/Handlers/HandlerMismatchDetectorTests.cs - Re-open trigger: A host needs automatic EventStore discovery adaptation, projection liveness or lag evidence, or authoritative registry detection beyond the host-provided tenant boundary. - Evidence: Story 16.1 adds `IProjectionBindingProvider`, default `Unknown` posture, authoritative-only `ProjectionBindingMissing` diagnostics, tenant-scoped deterministic matching, CLI/contract coverage, and operator documentation.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Handlers/HandlerMismatchDetector.cs:178-203

### DW-24: 12.4-RV10: accepted. A parse-time warning for dropped bare-token bullets

origin: migrated from legacy ledger ("Story 15.5 Triage Rollup (2026-05-15)"), 2026-09-01
location: tools/check-story-file-scope.py
reason: - **12.4-RV10 - accepted.** A parse-time warning for dropped bare-token bullets may help story authors, but the current out-of-scope-files diagnostic already catches the issue once a changed file lands outside the parsed allow-list. - ID: 12.4-RV10 - Status: accepted - Source story: 15-5-deferred-register-triage-sweep - Target artifact: tools/check-story-file-scope.py - Re-open trigger: A contributor confusion incident or story-template redesign shows that pre-commit author warnings are needed before any changed-file validation runs. - Rationale: The value is low until there is evidence of author confusion, and adding parse-time stderr warnings could create noise for legitimate non-bullet prose.
status: done 2026-10-28
archived: 2026-11-23
resolution: Direct unbackticked allowed-list bullets now emit artifact/line-specific stderr warnings while remaining unauthorized; fenced, indented and read-only bullets stay silent. Reopen if warnings disappear or imply write access. Evidence: spec-five-deferred-story-scope.md and tests/tooling/story_scope/story_scope_validator_test.py; PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/story_scope -p '*_test.py' -q passed 71/71 methods on 2026-10-28.

### DW-25: 12.4-RV11: accepted. Local Windows absolute-path cosmetic noise remains

origin: migrated from legacy ledger ("Story 15.5 Triage Rollup (2026-05-15)"), 2026-09-01
location: tools/check-story-file-scope.py
reason: - **12.4-RV11 - accepted.** Local Windows absolute-path cosmetic noise remains intentionally accepted because CI diagnostics use repository-relative paths and do not expose maintainer-visible drive letters. - ID: 12.4-RV11 - Status: accepted - Source story: 15-5-deferred-register-triage-sweep - Target artifact: tools/check-story-file-scope.py - Re-open trigger: A PR review comment or release-evidence document cites a local Windows drive-letter path emitted by `tools/check-story-file-scope.py`, or a maintainer reports that pasting story-scope tooling output from a local Windows run into a shared review channel leaks a drive letter. - Rationale: The remaining issue is cosmetic and local-only; changing it now would add story-scope tooling churn without improving CI or reviewer evidence.
status: done 2026-10-28
archived: 2026-11-23
resolution: Artifact and local-input diagnostics now render relative POSIX paths; Windows cross-drive and UNC paths use an external marker without the drive/share anchor. Lookup and authorization stay independent of formatting. Reopen if a local path diagnostic emits an absolute drive prefix or names the wrong artifact. Evidence: spec-five-deferred-story-scope.md and tests/tooling/story_scope/story_scope_validator_test.py; PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/story_scope -p '*_test.py' -q passed 71/71 methods on 2026-10-28.

### DW-26: `S11-FC`, `12.1-RV3`, and `12.1-RV4` are already reconciled by Story 15.1:

origin: migrated from legacy ledger ("Epic 14 Retrospective Reconciliation"), 2026-09-01
location: n/a
reason: - `S11-FC`, `12.1-RV3`, and `12.1-RV4` are already reconciled by Story 15.1: `S11-FC` and `12.1-RV4` are resolved, while `12.1-RV3` is accepted with a documented release-maintainer risk decision.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/15-1-release-edge-case-preflight-hardening.md:236 records the three dispositions.

### DW-27: `13.1-RV6`, `13.1-RV10`, `13.1-RV11`, and `13.3-RV8` are already reconciled

origin: migrated from legacy ledger ("Epic 14 Retrospective Reconciliation"), 2026-09-01
location: n/a
reason: - `13.1-RV6`, `13.1-RV10`, `13.1-RV11`, and `13.3-RV8` are already reconciled by Story 15.2 through the provider/model/dimension registry work.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/15-2-provider-model-dimension-registry.md:269 records the resolved provider-registry findings.

### DW-28: `13.6-RV1` and `13.6-RV3` are already reconciled by Story 15.3 through live

origin: migrated from legacy ledger ("Epic 14 Retrospective Reconciliation"), 2026-09-01
location: n/a
reason: - `13.6-RV1` and `13.6-RV3` are already reconciled by Story 15.3 through live migration marker enforcement and accepted migration result semantics.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/15-3-live-migration-coordination-policy.md:244 records the migration dispositions.

### DW-29: `13.2-RV4` is already reconciled by Story 15.4 through token endpoint transport

origin: migrated from legacy ledger ("Epic 14 Retrospective Reconciliation"), 2026-09-01
location: n/a
reason: - `13.2-RV4` is already reconciled by Story 15.4 through token endpoint transport policy enforcement and operations documentation.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e68cd2e4

### DW-30: `13.7-RV4` is already resolved by the AppHost-owned `RepositoryRootLocator`

origin: migrated from legacy ledger ("Epic 14 Retrospective Reconciliation"), 2026-09-01
location: n/a
reason: - `13.7-RV4` is already resolved by the AppHost-owned `RepositoryRootLocator` structured entry dated 2026-05-12; no new backlog item is created here.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit acfdf211

### DW-36: 15.4-RV1: Sanitization-message assertions are tautological. `OidcTokenProviderTests.cs:656-669` and `EmbeddingProviderDefaultsTests.cs:876-889` — the positive `ShouldContain("HTTPS")`/`("loopback")`/`("localhost")`/`("127.0.0.1")`/`("[::1]")` assertions in `AssertSanitizedTransportPolicyMessage` re-state the constant the implementation throws and provide zero discrimination beyond confirming the exception is reached. The actual non-leak safety is enforced by `ShouldNotContain(endpoint)` and the dedicated `Bearer`/`abc.def.ghi`/`client-secret-value` checks. Re-open trigger: any test-hardening sweep that strengthens negative-content assertions across the server test suite, or a regression where the implementation changes the user-facing exception text and the test misses the divergence.

origin: migrated from legacy ledger ("Deferred from: code review of 15-4-token-endpoint-transport-policy (2026-05-15)"), 2026-09-01
location: n/a
reason: - **15.4-RV1 — Sanitization-message assertions are tautological.** `OidcTokenProviderTests.cs:656-669` and `EmbeddingProviderDefaultsTests.cs:876-889` — the positive `ShouldContain("HTTPS")`/`("loopback")`/`("localhost")`/`("127.0.0.1")`/`("[::1]")` assertions in `AssertSanitizedTransportPolicyMessage` re-state the constant the implementation throws and provide zero discrimination beyond confirming the exception is reached. The actual non-leak safety is enforced by `ShouldNotContain(endpoint)` and the dedicated `Bearer`/`abc.def.ghi`/`client-secret-value` checks. Re-open trigger: any test-hardening sweep that strengthens negative-content assertions across the server test suite, or a regression where the implementation changes the user-facing exception text and the test misses the divergence.
status: done 2026-10-28
archived: 2026-11-23
resolution: 2026-10-28 — `spec-five-deferred-embedding-regressions.md`: Removed constant policy-vocabulary assertions from both sanitization helpers and added AcquireToken_RejectedEndpoint_DoesNotLeakIndividualUriSegments / Validate_RejectedOidcEndpoint_DoesNotLeakIndividualUriSegments with independent user-info, query, fragment and HTTP transport rejection rows. Both token entry points verify no logger leakage. Distinct user-info, host, encoded/decoded path, query name/value and fragment canaries must be absent; both ordinary and refresh token acquisition send zero requests. Existing parameter, host/path and credential-marker checks remain. Reopen if diagnostic formatting changes or a new URI component can leak. Focused verification: `dotnet tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class '*OidcTokenProviderTests' -class '*EmbeddingProviderDefaultsTests' -class '*EmbeddingClientTests' -class '*HybridSearchServiceTests' -class '*TenantEmbeddingConfigEndpointTests' -class '*EventIngestionWorkflowSchedulerAdapterTests'` passed 354 cases with zero failures/errors/skips/not-run; Debug build passed with zero warnings/errors.

### DW-37: 13.2-RV4: resolved. OIDC token endpoint validation now enforces HTTPS for production and

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.4 Token Endpoint Transport Policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/OidcTokenProvider.cs; src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs; docs/operations/embedding-providers.md
reason: - **13.2-RV4 - resolved.** OIDC token endpoint validation now enforces HTTPS for production and permits `http://` only for literal local loopback hosts (`localhost`, `127.0.0.1`, and `[::1]`). The same policy is applied before tenant/default config persistence and before direct `IOidcTokenProvider` token acquisition, with sanitized errors that do not echo full endpoint URLs. - ID: 13.2-RV4 - Status: resolved - Source story: 15-4-token-endpoint-transport-policy - Target artifact: src/Hexalith.Memories.Server/Ingestion/OidcTokenProvider.cs; src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs; docs/operations/embedding-providers.md - Re-open trigger: Any non-loopback `http://` OIDC token endpoint reaches tenant config persistence, direct token acquisition, an outbound token HTTP request, logs, or snapshots without being rejected by the HTTPS/local-loopback policy. - Evidence: Story 15.4 added `OidcTokenProvider.ValidateTokenEndpointTransport(...)`, reused it from `EmbeddingProviderDefaults.ValidateOptionalHttpUrl(...)` for `OidcTokenEndpoint`, documented the production HTTPS/local loopback exception in `docs/operations/embedding-providers.md`, and added focused `OidcTokenProviderTests` plus `EmbeddingProviderDefaultsTests` coverage for accepted loopback HTTP, rejected public/private/link-local/Docker/DNS-alias/127.0.0.2 HTTP, no-request-before-rejection, and non-leaking error text.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/OidcTokenProvider.cs:128-136

### DW-38: 13.6-RV1: resolved. Live migration cutover now writes a durable

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.3 Live Migration Coordination Policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs
reason: - **13.6-RV1 - resolved.** Live migration cutover now writes a durable tenant-scoped active marker before index recreation or tenant config update, and runtime ingestion/indexing reads that marker to block stale provider/model writes for the migrating tenant. - ID: 13.6-RV1 - Status: resolved - Source story: 15-3-live-migration-coordination-policy - Target artifact: src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs - Re-open trigger: A production or test migration completes while raw or natural-language semantic hashes for the tenant contain a provider/model/dimensions tuple different from the active migration target after cutover. - Evidence: Story 15.3 added active marker writes in `RedisEmbeddingMigrationStore.StartMigrationMarkerAsync`, read/write guards in `GenerateEmbeddingActivity`, `IndexSemanticActivity`, and `IndexNaturalLanguageSemanticActivity`, plus focused tests proving old-provider generation and raw/NL semantic writes are blocked while the marker is active.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d673a0e2

### DW-39: 13.6-RV2: resolved. `IndexSemanticActivity.cs` now carries the standard

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.3 Live Migration Coordination Policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs
reason: - **13.6-RV2 - resolved.** `IndexSemanticActivity.cs` now carries the standard ITANEO MIT copyright header because Story 15.3 touched the file substantively for the mandatory semantic write guard. - ID: 13.6-RV2 - Status: resolved - Source story: 15-3-live-migration-coordination-policy - Target artifact: src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs - Re-open trigger: A future hand-written C# source file touched by a story lacks the standard project copyright header. - Evidence: Story 15.3 added the missing copyright header while updating `IndexSemanticActivity` for active migration marker enforcement.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs:1

### DW-41: 13.1-RV6: resolved. Provider validation now has a shared maximum

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.2 Provider Model Dimension Registry (2026-05-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs
reason: - **13.1-RV6 - resolved.** Provider validation now has a shared maximum vector-dimension policy and rejects out-of-policy dimensions before any tenant state or index path can consume them. - ID: 13.1-RV6 - Status: resolved - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs - Re-open trigger: A future registry entry accepts a vector dimension above the shared maximum without a story that explicitly raises the storage/memory policy, or a tenant config with `Dimensions = int.MaxValue` reaches persistence/index creation. - Evidence: Story 15.2 added `MaxSupportedDimensions = 16_384` in `EmbeddingProviderDefaults`, validates dimensions before model-specific allowlist checks, and added `EmbeddingProviderDefaultsTests.Validate_DimensionsAboveSharedMaximum_ShouldThrowAtConfigTime`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:213-259

### DW-43: 13.1-RV11: resolved. Provider/model/dimension validation now uses a

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.2 Provider Model Dimension Registry (2026-05-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs
reason: - **13.1-RV11 - resolved.** Provider/model/dimension validation now uses a closed provider-scoped registry, so cross-pollinated and unknown models fail by construction. - ID: 13.1-RV11 - Status: resolved - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs - Re-open trigger: Any provider/model pair validates without being present in the local registry, or a provider falls back to another provider's defaults, dimensions, models, or rate-limit ceiling. - Evidence: Story 15.2 replaced scattered provider/model/dimension/rate-limit checks with a single local registry in `EmbeddingProviderDefaults` and added `EmbeddingProviderDefaultsTests.Validate_CrossProviderModelPairs_ShouldThrow`, `Validate_UnknownModelForProvider_ShouldThrowAndListProviderModels`, `Validate_SyntacticallyValidButUnregisteredModel_ShouldThrow`, and provider-scoped rate-limit tests.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:46-70

### DW-47: 15.2-RV3: accepted. Other test files still use unregistered model literals.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Search/HybridSearchServiceTests.cs, tests/Hexalith.Memories.Server.Tests/Endpoints/TenantEmbeddingConfigEndpointTests.cs
reason: - **15.2-RV3 - accepted.** Other test files still use unregistered model literals. - ID: 15.2-RV3 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: tests/Hexalith.Memories.Server.Tests/Search/HybridSearchServiceTests.cs, tests/Hexalith.Memories.Server.Tests/Endpoints/TenantEmbeddingConfigEndpointTests.cs - Re-open trigger: The covered code paths add a Validate-preflight, OR a registry-wide test-fixture-hygiene sweep is scheduled. - Rationale: `HybridSearchServiceTests` (line 74) and `TenantEmbeddingConfigEndpointTests` (lines 30, 39) use `"text-embedding-004"` / `"different-model"` literals that compile only because those tests do not call `Validate`. Pre-existing; out of File Scope. Story 19.4 (2026-06-30) accepts this as fixture-hygiene debt: the literals remain harmless until those paths begin validating tenant configs or a registry-wide test-fixture sweep is scheduled. Natural future home: a registry-wide test-fixture hygiene sweep. Owner: Server test maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: 2026-10-28 — `spec-five-deferred-embedding-regressions.md`: HybridSearchServiceTests.MakeEmbeddingConfig now uses the registered Google default with its original rate/key overrides and validates it. EmbeddingConfigChangeException_ShouldContainAllFields uses validated Google-to-Ollama configs, checks the complete returned records and exact provider/model/dimensions list. Removed the two named consumers' unsupported model literals without registry or runtime changes. Reopen if fixtures introduce unsupported combinations or either consumer begins requiring different validation semantics. Focused verification: `dotnet tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class '*OidcTokenProviderTests' -class '*EmbeddingProviderDefaultsTests' -class '*EmbeddingClientTests' -class '*HybridSearchServiceTests' -class '*TenantEmbeddingConfigEndpointTests' -class '*EventIngestionWorkflowSchedulerAdapterTests'` passed 354 cases with zero failures/errors/skips/not-run; Debug build passed with zero warnings/errors.

### DW-48: 15.2-RV4: accepted. `EmbeddingClient.IsGoogle/IsOllama` dispatch is hardcoded.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs
reason: - **15.2-RV4 - accepted.** `EmbeddingClient.IsGoogle/IsOllama` dispatch is hardcoded. - ID: 15.2-RV4 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs - Re-open trigger: Registry adds a third provider, OR an operator reports a failed identifier parse for a registered provider/model pair. - Rationale: Closed-allowlist behavior of `EmbeddingProviderDefaults` does not extend to `EmbeddingClient.ParseEmbeddingProviderIdentifier` or the dispatch site, which binary-check `IsGoogle || IsOllama`. Architectural follow-up; out of this story's File Scope. Story 19.4 (2026-06-30) verified `EmbeddingClient` still dispatches via `IsGoogle`/`IsOllama` and parses only those two providers; this is safe while the registry holds two providers and stays accepted until a third provider is added or an operator reports a failed parse for a registered pair. It is the strongest implement-now cluster with `15.2-RV5` and `15.2-RV6` (runtime dispatch, persisted identifier casing, migration target selection) and must be solved together, not in isolation. Natural future home: a provider-runtime dispatch abstraction story for a third provider. Owner: Server / ingestion maintainer.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:79-123

### DW-52: 15.2-RV8: accepted. Already-persisted invalid configs not surfaced on read.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs
reason: - **15.2-RV8 - accepted.** Already-persisted invalid configs not surfaced on read. - ID: 15.2-RV8 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs - Re-open trigger: Operator needs visibility into tenants whose persisted config no longer validates under the closed registry. - Rationale: Closed-registry validation runs on write only — tenants whose state was valid under loose rules continue to be served. Story 15.2 documents this as intentional compatibility behavior; operator-visibility design is a follow-up. Story 19.4 (2026-06-30) accepts this until operator visibility for already-persisted invalid configs is explicitly needed; per the scope boundary, no read-time tenant-config rejection is added without an approved operator remediation path. Natural future home: an operator visibility/remediation story for persisted invalid configs. Owner: Server / ingestion maintainer.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs:103-116

### DW-53: 15.2-RV9: accepted. "Order-sensitive metric test passed in isolation" acknowledged.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests (test ordering)
reason: - **15.2-RV9 - accepted.** "Order-sensitive metric test passed in isolation" acknowledged. - ID: 15.2-RV9 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: tests/Hexalith.Memories.Server.Tests (test ordering) - Re-open trigger: The order-sensitive metric test fails intermittently in CI, OR a test-isolation sweep is scheduled. - Rationale: Acknowledged in the Dev Agent Record but not fixed; not caused by this story. Story 19.4 (2026-06-30) accepts this until the order-sensitive metric test flakes in CI or a test-isolation sweep is scheduled. Natural future home: a test-isolation sweep if the metric test flakes. Owner: Server test maintainer.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs:87-89

### DW-54: S11-FC: resolved. Release execution now has a repository-owned stale-tag

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.1 Release Edge-Case Preflight Hardening (2026-05-13)"), 2026-09-01
location: tools/release-preflight.ps1
reason: - **S11-FC - resolved.** Release execution now has a repository-owned stale-tag preflight before `npx semantic-release`. The script obtains the next version from semantic-release dry-run output, applies `.releaserc.json` `tagFormat: "v${version}"`, and checks exact local and remote refs before prepare or publish hooks can run. - ID: S11-FC - Status: resolved - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tools/release-preflight.ps1 - Re-open trigger: semantic-release output changes so `tools/release-preflight.ps1` can no longer parse the next release version, or a release post-mortem shows a stale tag reached the publish-capable `npx semantic-release` step. - Evidence: Story 15.1 added `tools/release-preflight.ps1`, wired `.github/workflows/release.yml` to run it before `npx semantic-release`, and added `tests/tooling/release_preflight/release_preflight_test.py` coverage for no tag, local-only collision, remote-only collision, matching local/remote collision path, no-release dry-run output, and similarly prefixed non-colliding refs.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 3445e66b

### DW-55: 12.1-RV3: accepted. The repository removed its partial job-level

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.1 Release Edge-Case Preflight Hardening (2026-05-13)"), 2026-09-01
location: docs/dev/release-runbook.md
reason: - **12.1-RV3 - accepted.** The repository removed its partial job-level `github.event.head_commit.message` skip parser and documents GitHub's native push skip handling as the release contract. The remaining edge is accepted because a workflow skipped by GitHub before job creation cannot run an in-workflow repository validator. - ID: 12.1-RV3 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: docs/dev/release-runbook.md - Re-open trigger: first silently skipped release caused by a bracketed skip instruction in a release-eligible merge/squash commit message, or GitHub exposes a pre-job policy hook that can reject such commits before native skip handling suppresses the workflow. - Rationale: Release maintainer ownership remains with the final merge/squash message author and reviewer. Story 15.1 makes the outcome predictable by removing the repository's partial parser, adding `CiTestInventoryTests.ReleaseWorkflow_ReleaseJob_DoesNotUseHeadCommitSkipCondition`, and documenting that bracketed skip instructions anywhere in the final commit message can suppress release. Accepted until 2026-08-13 unless the re-open trigger fires sooner.
status: done 2026-09-01
archived: 2026-11-23
decision: 2026-09-01 Renew accepted risk — Re-accept the limitation with an owner, review control, and new review date.
resolution: closed by human decision: Re-accept the limitation with an owner, review control, and new review date.
decision: 2026-09-01 Renew accepted risk — Re-accept the limitation with an owner, review control, and new review date.

### DW-56: 12.1-RV4: resolved. The release restore contract is now explicitly

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.1 Release Edge-Case Preflight Hardening (2026-05-13)"), 2026-09-01
location: package-lock.json
reason: - **12.1-RV4 - resolved.** The release restore contract is now explicitly verified: `package-lock.json` is tracked, matches root `package.json` for `npm ci`, and the workflow installs release tooling through `npm ci`. - ID: 12.1-RV4 - Status: resolved - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: package-lock.json - Re-open trigger: `npm ci --ignore-scripts` fails from an isolated checkout/worktree, `package-lock.json` is removed from git tracking, or `.github/workflows/release.yml` stops using `npm ci` for release tooling restore. - Evidence: Story 15.1 confirmed `git ls-files -- package-lock.json package.json` lists both files, added `CiTestInventoryTests.ReleaseWorkflow_InstallReleaseTooling_UsesNpmCi`, documented the `npm ci` lockfile contract in `docs/dev/release-runbook.md`, and validated the fresh-clone-style restore with `npm ci --ignore-scripts` in an isolated worktree. Fresh-clone proof: `npm ci --ignore-scripts` run in working directory `D:\Hexalith.Memories` after deleting any pre-existing `node_modules/`; the command resolved the tracked `package-lock.json` against `package.json` without writing back to either file; post-run `git status -- package-lock.json package.json` reported zero changes.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: .github/workflows/release.yml:83

### DW-59: 15.1-RV3: accepted. Final `catch` block loses inner-exception and stack trace.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tools/release-preflight.ps1
reason: - **15.1-RV3 - accepted.** Final `catch` block loses inner-exception and stack trace. - ID: 15.1-RV3 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tools/release-preflight.ps1 - Re-open trigger: A release failure investigation requires the original stack/inner exception and the operator only has the truncated `Write-Error -Message $_.Exception.Message` output. - Rationale: `Write-Error -Message $_.Exception.Message` discards inner exception and stack. Switch to `Write-Error -ErrorRecord $_` or `$_.Exception.ToString()` when a future release post-mortem proves the loss matters. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release-preflight script robustness sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: Final failure reporting retains Exception.ToString() (including inner causes) and the original PowerShell ScriptStackTrace. Contextual ref/repository diagnostics use bare rethrow rather than replacing the ErrorRecord. A nested-exception fixture proves both original causes and Invoke-GitCommand stack context survive. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/release_preflight -p '*_test.py' passed 36/36 methods (120.463s, exit 0); the subsequently strengthened diagnostic assertions also passed in the focused method (10.375s, exit 0). See spec-five-deferred-release-preflight.md. Reopen if this preflight behavior or its regression coverage is lost.

### DW-61: 15.1-RV5: accepted. Windows tempdir cleanup can raise `PermissionError`.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tests/tooling/release_preflight/release_preflight_test.py
reason: - **15.1-RV5 - accepted.** Windows tempdir cleanup can raise `PermissionError`. - ID: 15.1-RV5 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tests/tooling/release_preflight/release_preflight_test.py - Re-open trigger: CI or a Windows developer hits intermittent `PermissionError` on tempdir cleanup because git keeps an index lock open when the test ends. - Rationale: Tests currently pass locally and in CI. Switching to `tempfile.TemporaryDirectory(ignore_cleanup_errors=True)` (Py 3.10+) is a one-line hardening but Story 15.1 has no evidence the path manifests yet. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release test-helper hardening sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: `spec-five-deferred-preflight-harness.md` — All release-preflight fixtures now use bounded permission-error cleanup retries (three attempts with 50/100 ms delays); persistent and unrelated errors still fail. Focused regressions prove transient recovery removes the directory, persistent exhaustion propagates, unrelated failures are not retried and test-body exceptions survive successful cleanup. Reopen if a real Windows file-handle failure outlasts this bound or cleanup can leave resources without a failing run.

### DW-62: 15.1-RV6: accepted. `Path | None` union syntax requires Python 3.10+.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tests/tooling/release_preflight/release_preflight_test.py
reason: - **15.1-RV6 - accepted.** `Path | None` union syntax requires Python 3.10+. - ID: 15.1-RV6 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tests/tooling/release_preflight/release_preflight_test.py - Re-open trigger: A contributor runs the test on Python 3.9 (or the project lowers its minimum) and gets a `TypeError` on test collection. - Rationale: Current CI runs Python 3.11+. Lowering to `Optional[Path]` would broaden compatibility but is not needed today. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release test-helper hardening sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: `spec-five-deferred-preflight-harness.md` — Replace evaluated Python 3.10 union annotations with Optional for _git and _run_preflight. CPython 3.9.25 successfully imports the actual module and resolves all four helper signatures with typing.get_type_hints; all nine final helper regressions also pass on that interpreter. This qualifies this harness only. Reopen if module collection or annotation evaluation again needs a newer interpreter than the documented Python 3.9 minimum.

### DW-63: 15.1-RV7: accepted. Non-UTF-8 Windows codepage may raise `UnicodeDecodeError` on subprocess output.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tests/tooling/release_preflight/release_preflight_test.py
reason: - **15.1-RV7 - accepted.** Non-UTF-8 Windows codepage may raise `UnicodeDecodeError` on subprocess output. - ID: 15.1-RV7 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tests/tooling/release_preflight/release_preflight_test.py - Re-open trigger: A test runner uses a non-UTF-8 codepage and `pwsh` stderr contains non-ASCII characters, raising `UnicodeDecodeError` on `subprocess.run(..., text=True)`. - Rationale: Pass `encoding='utf-8', errors='replace'` to `subprocess.run`. Deferred as low-impact hardening; CI codepages are UTF-8. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release test-helper hardening sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: `spec-five-deferred-preflight-harness.md` — All three subprocess capture paths explicitly decode UTF-8 with errors=replace. A real child process emits UTF-8 café and malformed 0xff on both output streams through each helper; the regression preserves Unicode, replaces malformed bytes and retains the exit code. The same regression passes on CPython 3.9.25 and 3.14.4. Reopen if another capture path relies on the ambient codepage or raises a decoding error.

### DW-64: 15.1-RV8: accepted. `git init` default branch depends on host `init.defaultBranch`.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tests/tooling/release_preflight/release_preflight_test.py
reason: - **15.1-RV8 - accepted.** `git init` default branch depends on host `init.defaultBranch`. - ID: 15.1-RV8 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tests/tooling/release_preflight/release_preflight_test.py - Re-open trigger: A future test that relies on the default branch name (rather than just tags) fails on a runner with a non-standard `init.defaultBranch` value. - Rationale: Current tests only push tags, so the default-branch name is irrelevant. Adding `--initial-branch=main` would future-proof the helper. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release test-helper hardening sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: `spec-five-deferred-preflight-harness.md` — Working fixtures and the shared bare-fixture helper explicitly pass --initial-branch=main. An isolated real Git global configuration proves ordinary init chooses ambient-topic, then verifies both fixture kinds select main. Reopen if a new fixture bypasses these helpers or inherits host init.defaultBranch.

### DW-65: 15.1-RV9: accepted. Test runner hardcodes `pwsh` without availability guard.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tests/tooling/release_preflight/release_preflight_test.py
reason: - **15.1-RV9 - accepted.** Test runner hardcodes `pwsh` without availability guard. - ID: 15.1-RV9 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tests/tooling/release_preflight/release_preflight_test.py - Re-open trigger: A non-Windows developer environment without PowerShell 7 runs `pytest`/`unittest discover` and sees a confusing `FileNotFoundError` instead of a clear skip. - Rationale: Add `@unittest.skipUnless(shutil.which('pwsh'), 'pwsh required')`. Deferred because CI and dev environments today all have pwsh. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release test-helper hardening sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: `spec-five-deferred-preflight-harness.md` — Resolve pwsh with shutil.which and mark the script execution class with an explicit PowerShell 7 prerequisite skip. The isolated no-pwsh discovery regression proves one recorded skip and no fixture creation/errors/failures; helper regressions remain runnable. With pwsh installed the existing execution suite remains enabled. Reopen if absent PowerShell causes FileNotFoundError or skips are presented as execution evidence.

### DW-68: 15.1-RV12: accepted. `12.1-RV3` accepted-until 2026-08-13 has no automated reminder.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/deferred-work.md
reason: - **15.1-RV12 - accepted.** `12.1-RV3` accepted-until 2026-08-13 has no automated reminder. - ID: 15.1-RV12 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: _bmad-output/implementation-artifacts/deferred-work.md - Re-open trigger: Accepted-until date `2026-08-13` passes with no review surfacing the expired entry. - Rationale: No infrastructure today surfaces expired `accepted` entries. A scheduled check would close the gap. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: docs/governance hygiene sweep. Owner: release maintainer.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: Commit fa1ecb52 records the renewed accepted-risk decision and closes the reminder target.

### DW-69: 15.1-RV13: accepted. `git show-ref --verify` allowed exit codes do not cover `128`.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tools/release-preflight.ps1
reason: - **15.1-RV13 - accepted.** `git show-ref --verify` allowed exit codes do not cover `128`. - ID: 15.1-RV13 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tools/release-preflight.ps1 - Re-open trigger: A release attempt fails with the generic "git failed with exit code 128" wrapper because the ref store is corrupt or otherwise unreadable. - Rationale: A clearer "ref-state probe failed" diagnostic would shorten release-day investigation. Current wrapper is acceptable for the common case. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release-preflight script robustness sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: Unexpected local show-ref failures remain fatal and now identify the queried tag ref with repository-ref recovery direction before bare rethrow preserves original Git details. The exit-128 fixture configures origin and proves the remote sentinel is never reached; 128 is not treated as missing-tag success. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/release_preflight -p '*_test.py' passed 36/36 methods (120.463s, exit 0); the subsequently strengthened diagnostic assertions also passed in the focused method (10.375s, exit 0). See spec-five-deferred-release-preflight.md. Reopen if this preflight behavior or its regression coverage is lost.

### DW-70: 15.1-RV14: accepted. Peeled-only-ref remote response not fixtured.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tests/tooling/release_preflight/release_preflight_test.py
reason: - **15.1-RV14 - accepted.** Peeled-only-ref remote response not fixtured. - ID: 15.1-RV14 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tests/tooling/release_preflight/release_preflight_test.py - Re-open trigger: A real remote returns only peeled refs (`refs/tags/vX.Y.Z^{}`) without the unpeeled entry and the contract is not test-fixtured. - Rationale: The script accepts either, but no fixture proves the peeled-only path. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release test-helper hardening sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: Retained a controlled peeled-only remote response regression: refs/tags/v1.2.3^{} rejects the requested tag while refs/tags/v1.2.30^{} does not collide. Both cases prove the ls-remote fixture executes; existing correct exact-ref production behavior is preserved. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/release_preflight -p '*_test.py' passed 36/36 methods (120.463s, exit 0); the subsequently strengthened diagnostic assertions also passed in the focused method (10.375s, exit 0). See spec-five-deferred-release-preflight.md. Reopen if this preflight behavior or its regression coverage is lost.

### DW-71: 15.1-RV15: accepted. `Resolve-Path` throws a cryptic error when `-RepositoryPath` is missing.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: tools/release-preflight.ps1
reason: - **15.1-RV15 - accepted.** `Resolve-Path` throws a cryptic error when `-RepositoryPath` is missing. - ID: 15.1-RV15 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: tools/release-preflight.ps1 - Re-open trigger: A caller invokes the script with a stale or wrong `-RepositoryPath` and gets a generic `Cannot find path` error instead of an actionable message. - Rationale: Pre-check with `Test-Path -PathType Container` and throw a script-owned message. Minor UX improvement. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: release-preflight script robustness sweep. Owner: release maintainer.
status: done 2026-10-28
archived: 2026-11-23
resolution: Missing paths, files and existing non-Git directories now receive actionable RepositoryPath checkout-directory guidance, including the supplied path. Original Git failure details and stack survive for the existing-directory case. The three-case regression rejects each invalid input. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/release_preflight -p '*_test.py' passed 36/36 methods (120.463s, exit 0); the subsequently strengthened diagnostic assertions also passed in the focused method (10.375s, exit 0). See spec-five-deferred-release-preflight.md. Reopen if this preflight behavior or its regression coverage is lost.

### DW-73: 13.7-RV4: resolved. The AppHost and Aspire integration fixture now share the

origin: migrated from legacy ledger ("Closed by: Deferred Work 13.7-RV4 Repository Root Locator Consolidation (2026-05-12)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/RepositoryRootLocator.cs
reason: - **13.7-RV4 — resolved.** The AppHost and Aspire integration fixture now share the AppHost-owned `RepositoryRootLocator` helper instead of maintaining duplicate `ResolveRepositoryRoot` implementations. The helper walks upward from the current directory and `AppContext.BaseDirectory`, fails closed when `Hexalith.Memories.slnx` is not found, and has focused unit coverage for both nested-directory discovery and missing-marker failure. - ID: 13.7-RV4 - Status: resolved - Source story: 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide - Target artifact: src/Hexalith.Memories.AppHost/RepositoryRootLocator.cs - Re-open trigger: a third repository-root locator is introduced outside `RepositoryRootLocator`, or either AppHost startup or Aspire integration tests drift to a different root-discovery contract. - Evidence: Deferred-work implementation on 2026-05-12 added `RepositoryRootLocator`, replaced the AppHost and fixture helper copies with calls to it, and added `RepositoryRootLocator_NestedCurrentDirectory_ReturnsMarkerDirectory` plus `RepositoryRootLocator_MissingMarker_Throws`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit acfdf211

### DW-74: 12.4-RV6: resolved. `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`

origin: migrated from legacy ledger ("Closed by: Story 14.5 Deferred Register Governance and Sprint-Status Hygiene (2026-05-04)"), 2026-09-01
location: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs
reason: - **12.4-RV6 — resolved.** `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs` no longer classifies entries by substring scans for `baseline`, `test-release.ps1`, or `release lane`. The new `ParseStructuredDeferredEntries` reader matches anchored field labels (`ID:`, `Status:`, `Source story:`, `Target artifact:`, `Re-open trigger:`, `Evidence:` / `Rationale:`, optional `Test:`), and `ReadOpenDeferredBaselines` reports only entries whose `Target artifact` references the release-lane script with `Status: open`. - ID: 12.4-RV6 - Status: resolved - Source story: 12-4-baseline-failures-sweep - Target artifact: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs - Re-open trigger: any future change that reintroduces prose-substring classification of baseline-related deferred entries, or a parser regression where unrelated narrative mentions of `baseline` / `release lane` are once again counted as baseline filters. - Evidence: Story 14.5 replaced the substring-driven `baselineRelated` / `HasReleaseFilter` classifier with field-aware parsing; new fixture tests prove that prose mentions of `baseline`, `release lane`, and `test-release.ps1` in non-structured entries do not trigger baseline classification.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-75: 12.4-RV19: resolved. The legacy `DeferredKeyRegex` (`S11-F[A-Z0-9]+\.` with a

origin: migrated from legacy ledger ("Closed by: Story 14.5 Deferred Register Governance and Sprint-Status Hygiene (2026-05-04)"), 2026-09-01
location: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs
reason: - **12.4-RV19 — resolved.** The legacy `DeferredKeyRegex` (`S11-F[A-Z0-9]+\.` with a literal trailing period) is replaced by reading the structured `ID:` field verbatim. The new parser accepts any ID token that the schema admits and rejects near-matches such as `12x4-RV6` or `112.4-RV6` exactly because field equality is enforced after extraction. - ID: 12.4-RV19 - Status: resolved - Source story: 12-4-baseline-failures-sweep - Target artifact: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs - Re-open trigger: a future deferred-work format change that adds new ID shapes (lowercase, em-dash, alternate suffix punctuation) without exercising them in `CiTestInventoryTests` fixtures. - Evidence: Story 14.5 deleted `DeferredKeyRegex` and now resolves IDs from the structured `ID:` field. Fixture tests cover `12.4-RV6`, `S11-FX`, lowercase / mixed-case rejection, and exact-ID boundaries against `12x4-RV6` and `112.4-RV6`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-76: 12.6-RV2: resolved. This entry explicitly realized 12.4-RV6 and is closed

origin: migrated from legacy ledger ("Closed by: Story 14.5 Deferred Register Governance and Sprint-Status Hygiene (2026-05-04)"), 2026-09-01
location: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs
reason: - **12.6-RV2 — resolved.** This entry explicitly realized 12.4-RV6 and is closed by the same parser change. The unconditional `ShouldBeEmpty` assertion now rests on the structured-field reader rather than substring heuristics, so a prose-only edit to an unrelated entry (for example renaming "release pipeline" to "release lane") cannot flip an entry's classification. - ID: 12.6-RV2 - Status: resolved - Source story: 12-6-embedding-input-content-kind-baseline-resolution - Target artifact: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs - Re-open trigger: a parser regression that reintroduces substring-based baseline classification, or a future story that adds a new release-lane filter without a paired structured deferred-work entry. - Evidence: closed alongside 12.4-RV6 by the Story 14.5 structured-field parser; new fixture test `ReadOpenDeferredBaselines_NarrativeMentionsBaseline_NotMisclassified` proves prose mentions are no longer load-bearing for classification.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-77: 13.7-RV5: resolved. Sprint-status history hygiene is now a documented

origin: migrated from legacy ledger ("Closed by: Story 14.5 Deferred Register Governance and Sprint-Status Hygiene (2026-05-04)"), 2026-09-01
location: CONTRIBUTING.md
reason: - **13.7-RV5 — resolved.** Sprint-status history hygiene is now a documented forward-looking convention in `CONTRIBUTING.md`. Future status entries should use short dated breadcrumbs that link to the relevant story artifact, deferred entry, run log, or review document instead of accumulating multi-sentence evidence on a single YAML line. Historical Epic 1-13 history comments are intentionally not rewritten — that cleanup remains out of scope per the Story 14.5 dev notes. - ID: 13.7-RV5 - Status: resolved - Source story: 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide - Target artifact: CONTRIBUTING.md - Re-open trigger: a future parser, dashboard, or auditor that fails on the long historical YAML lines and proves a targeted edit to specific entries is required, or a contributor-process change that takes ownership of bulk sprint-status history rewriting. - Evidence: Story 14.5 added the "Sprint Status History Conventions" section to `CONTRIBUTING.md`; the Epic 14 bookkeeping rules in the same file require future Epic 14 stories to point at story artifacts and deferred IDs rather than appending narratives on the YAML status line.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: CONTRIBUTING.md:201-221

### DW-78: 13.6-RV4: closed. `EmbeddingMigrationRedactor` now masks AWS long-term/temporary access key IDs (`A[KS]IA` + 16 alphanumeric, word-boundary anchored), raw JWT-shape tokens (`eyJ...` triplet) without a `Bearer` prefix, and HTTP Basic authorization values (`Basic <base64≥8>`) in addition to existing Bearer/Google/`client_secret`/JSON-escaped redactions. Boundary-spanning truncation guard preserved (redact-then-truncate-then-redact). New theory + fact tests cover AKIA/ASIA, raw JWT, Basic auth, JSON-escaped secrets, the existing happy path, and the truncation-boundary scenario.

origin: migrated from legacy ledger ("Closed by: Story 14.4 Migration and Integration Test Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.6-RV4 — closed.** `EmbeddingMigrationRedactor` now masks AWS long-term/temporary access key IDs (`A[KS]IA` + 16 alphanumeric, word-boundary anchored), raw JWT-shape tokens (`eyJ...` triplet) without a `Bearer` prefix, and HTTP Basic authorization values (`Basic <base64≥8>`) in addition to existing Bearer/Google/`client_secret`/JSON-escaped redactions. Boundary-spanning truncation guard preserved (redact-then-truncate-then-redact). New theory + fact tests cover AKIA/ASIA, raw JWT, Basic auth, JSON-escaped secrets, the existing happy path, and the truncation-boundary scenario.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-79: 13.6-RV5: closed. Verified preservation of name-only secret references (`client_secret named memories-embedding-client-secret`, `ApiSecretKeyName memories-embedding-client-secret`, `the secret 'memories-embedding-client-secret' could not be resolved`) via a new `[Theory]` test that asserts `[redacted]` does NOT appear and the benign secret-name remains operator-visible. The existing key=value redaction continues to mask actual secret values.

origin: migrated from legacy ledger ("Closed by: Story 14.4 Migration and Integration Test Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.6-RV5 — closed.** Verified preservation of name-only secret references (`client_secret named memories-embedding-client-secret`, `ApiSecretKeyName memories-embedding-client-secret`, `the secret 'memories-embedding-client-secret' could not be resolved`) via a new `[Theory]` test that asserts `[redacted]` does NOT appear and the benign secret-name remains operator-visible. The existing key=value redaction continues to mask actual secret values.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-80: 13.7-RV1: closed. `OllamaEmbeddingEndToEndTests.WaitForSemanticHashAsync` no longer enumerates the broad `{tenantId}:vec:*` pattern at default page size. Workflow status is parsed for `serializedOutput.memoryUnitId` and used for a targeted `HGET` against `{tenantId}:vec:{memoryUnitId}` whenever available. When the workflow has not yet produced a result, polling falls back to bounded SCAN with explicit `pageSize: 64` (SE.Redis maps `IServer.Keys` to SCAN under the hood for Redis 2.8+), wrapped in a linked `CancellationTokenSource` so the inter-poll `Task.Delay` is cancellation-aware. The timeout-diagnostic enumeration is also bounded (page size 64, top-50 keys only).

origin: migrated from legacy ledger ("Closed by: Story 14.4 Migration and Integration Test Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.7-RV1 — closed.** `OllamaEmbeddingEndToEndTests.WaitForSemanticHashAsync` no longer enumerates the broad `{tenantId}:vec:*` pattern at default page size. Workflow status is parsed for `serializedOutput.memoryUnitId` and used for a targeted `HGET` against `{tenantId}:vec:{memoryUnitId}` whenever available. When the workflow has not yet produced a result, polling falls back to bounded SCAN with explicit `pageSize: 64` (SE.Redis maps `IServer.Keys` to SCAN under the hood for Redis 2.8+), wrapped in a linked `CancellationTokenSource` so the inter-poll `Task.Delay` is cancellation-aware. The timeout-diagnostic enumeration is also bounded (page size 64, top-50 keys only).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-81: 13.7-RV2: closed. Search query interpolation in `OllamaEmbeddingEndToEndTests` now uses `Uri.EscapeDataString` on `tenantId` and `canary` so future generator changes that introduce reserved URL characters cannot poison the request. Existing assertions unchanged.

origin: migrated from legacy ledger ("Closed by: Story 14.4 Migration and Integration Test Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.7-RV2 — closed.** Search query interpolation in `OllamaEmbeddingEndToEndTests` now uses `Uri.EscapeDataString` on `tenantId` and `canary` so future generator changes that introduce reserved URL characters cannot poison the request. Existing assertions unchanged.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/Ingestion/OllamaEmbeddingEndToEndTests.cs:144-148

### DW-82: 13.7-RV3: closed. `AspireIngestionPipelineFixture.DeleteTempDaprConfig` now removes the fixture-owned `%TEMP%/hexalith-memories-dapr/{daprAppId}` directory in addition to `config.yaml`, including any AppHost-generated component yamls. Cleanup logic extracted into `internal static AspireIngestionPipelineFixture.DeleteFixtureOwnedTempDaprDirectory(configFilePath, fixtureAppId)` with defense-in-depth: the leaf directory name must equal `fixtureAppId` before recursive deletion. The shared `%TEMP%/hexalith-memories-dapr` parent is never deleted. New Tier-2 tests in `OllamaOidcFakeServerTests` cover normal dispose, init-failure (file never written), defense-in-depth refusal on leaf-name mismatch, and null-config no-op.

origin: migrated from legacy ledger ("Closed by: Story 14.4 Migration and Integration Test Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.7-RV3 — closed.** `AspireIngestionPipelineFixture.DeleteTempDaprConfig` now removes the fixture-owned `%TEMP%/hexalith-memories-dapr/{daprAppId}` directory in addition to `config.yaml`, including any AppHost-generated component yamls. Cleanup logic extracted into `internal static AspireIngestionPipelineFixture.DeleteFixtureOwnedTempDaprDirectory(configFilePath, fixtureAppId)` with defense-in-depth: the leaf directory name must equal `fixtureAppId` before recursive deletion. The shared `%TEMP%/hexalith-memories-dapr` parent is never deleted. New Tier-2 tests in `OllamaOidcFakeServerTests` cover normal dispose, init-failure (file never written), defense-in-depth refusal on leaf-name mismatch, and null-config no-op.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs:1819

### DW-83: 13.7-RV6: closed. `OllamaOidcFakeServerTests` now contains an `[Theory]` with eleven `TokenRejectionScenario` cases covering missing `Content-Type` (text/plain body), missing `grant_type`, missing `client_id`, missing `client_secret`, duplicate values for each form field, wrong grant type, wrong scope, malformed body, and wrong HTTP method. Each case asserts `400 BadRequest`, `TokenRequestCount == 0`, `EmbedRequestCount == 0`, and `RequestEvidence` empty so a future regression that falls through to `AddEvidence`/`Increment` is caught immediately.

origin: migrated from legacy ledger ("Closed by: Story 14.4 Migration and Integration Test Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.7-RV6 — closed.** `OllamaOidcFakeServerTests` now contains an `[Theory]` with eleven `TokenRejectionScenario` cases covering missing `Content-Type` (text/plain body), missing `grant_type`, missing `client_id`, missing `client_secret`, duplicate values for each form field, wrong grant type, wrong scope, malformed body, and wrong HTTP method. Each case asserts `400 BadRequest`, `TokenRequestCount == 0`, `EmbedRequestCount == 0`, and `RequestEvidence` empty so a future regression that falls through to `AddEvidence`/`Increment` is caught immediately.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/Fixtures/OllamaOidcFakeServerTests.cs:235-247

### DW-84: 13.7-RV7: closed. The magic `ShouldBeGreaterThanOrEqualTo(2)` and `(1)` thresholds in `OllamaEmbeddingEndToEndTests` are replaced with named constants `MinimumRawAndNaturalLanguageEmbeddings` (= 2, raw + NL embed-call floor) and `MinimumTokenRequests` (= 1, with a comment explaining cached tokens may collapse multiple ingestions). A future refactor that legitimately changes either floor must update the named constant, making the rationale explicit.

origin: migrated from legacy ledger ("Closed by: Story 14.4 Migration and Integration Test Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.7-RV7 — closed.** The magic `ShouldBeGreaterThanOrEqualTo(2)` and `(1)` thresholds in `OllamaEmbeddingEndToEndTests` are replaced with named constants `MinimumRawAndNaturalLanguageEmbeddings` (= 2, raw + NL embed-call floor) and `MinimumTokenRequests` (= 1, with a comment explaining cached tokens may collapse multiple ingestions). A future refactor that legitimately changes either floor must update the named constant, making the rationale explicit.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/Ingestion/OllamaEmbeddingEndToEndTests.cs:35

### DW-85: 13.6-RV1: carried forward. Story 14.4 did not add ingestion-vs-migration coordination (out of scope per Dev Notes "Out of scope unless explicitly approved"). Story 13.7 integration evidence ran the migration tool to convergence without reproducing a mixed-provider tenant in the deterministic fake-Ollama path, but the production race window between `SetEmbeddingConfigAsync` and `EnumerateSyntacticUnitsAsync` remains structurally present. Re-open trigger sharpened: any production migration where post-completion inventory shows a mixed-provider tenant, or any future story that introduces ingestion-vs-migration locking semantics.

origin: migrated from legacy ledger ("Carried forward by Story 14.4 (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.6-RV1 — carried forward.** Story 14.4 did not add ingestion-vs-migration coordination (out of scope per Dev Notes "Out of scope unless explicitly approved"). Story 13.7 integration evidence ran the migration tool to convergence without reproducing a mixed-provider tenant in the deterministic fake-Ollama path, but the production race window between `SetEmbeddingConfigAsync` and `EnumerateSyntacticUnitsAsync` remains structurally present. Re-open trigger sharpened: any production migration where post-completion inventory shows a mixed-provider tenant, or any future story that introduces ingestion-vs-migration locking semantics.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d673a0e2

### DW-87: 13.7-RV4: resolved 2026-05-12. Story 14.4 did not introduce a new shared helper or touch a third copy of `ResolveRepositoryRoot`, so it carried the item forward. The later deferred-work implementation added the AppHost-owned `RepositoryRootLocator` and replaced both local helper copies with calls to it.

origin: migrated from legacy ledger ("Carried forward by Story 14.4 (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.7-RV4 — resolved 2026-05-12.** Story 14.4 did not introduce a new shared helper or touch a third copy of `ResolveRepositoryRoot`, so it carried the item forward. The later deferred-work implementation added the AppHost-owned `RepositoryRootLocator` and replaced both local helper copies with calls to it.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit acfdf211

### DW-88: 13.2-RV1: closed. `OidcTokenProvider.GetOrFetchAsync` no longer flows the caller's `CancellationToken` into `_httpClient.SendAsync`. The fetch runs detached on the leader; per-caller cancellation flows through `Task.WaitAsync(ct)` at the public surface. New test `GetAccessTokenAsync_CancelledLeader_DoesNotPoisonSharedAcquisition` proves the leader's cancellation does not cancel the shared HTTP fetch and a same-key waiter still receives the original token without a second HTTP request.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.2-RV1 — closed.** `OidcTokenProvider.GetOrFetchAsync` no longer flows the caller's `CancellationToken` into `_httpClient.SendAsync`. The fetch runs detached on the leader; per-caller cancellation flows through `Task.WaitAsync(ct)` at the public surface. New test `GetAccessTokenAsync_CancelledLeader_DoesNotPoisonSharedAcquisition` proves the leader's cancellation does not cancel the shared HTTP fetch and a same-key waiter still receives the original token without a second HTTP request.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-89: 13.2-RV2: closed. `OidcTokenProvider` now takes `IHttpClientFactory` and resolves a fresh `HttpClient` per fetch via `factory.CreateClient(HttpClientName)`, so handler rotation (DNS, TLS session pooling, `PooledConnectionLifetime`) is honored. `Program.cs` registration updated; `tools/MigrateEmbeddingVectors/Program.cs` updated as a Scope-Override to keep the standalone tool building (`SimpleHttpClientFactory` already implements `IHttpClientFactory`).

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: tools/MigrateEmbeddingVectors/Program.cs
reason: - **13.2-RV2 — closed.** `OidcTokenProvider` now takes `IHttpClientFactory` and resolves a fresh `HttpClient` per fetch via `factory.CreateClient(HttpClientName)`, so handler rotation (DNS, TLS session pooling, `PooledConnectionLifetime`) is honored. `Program.cs` registration updated; `tools/MigrateEmbeddingVectors/Program.cs` updated as a Scope-Override to keep the standalone tool building (`SimpleHttpClientFactory` already implements `IHttpClientFactory`).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-90: 13.2-RV3: closed. `FetchTokenAsync` wraps `HttpRequestException`, `TaskCanceledException` (timeout, since the fetch is detached so any TCE here is a Timeout), and `IOException` in `OidcTokenAcquisitionException` with a sanitized correlation id, endpoint, and client id. New tests cover the three paths.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.2-RV3 — closed.** `FetchTokenAsync` wraps `HttpRequestException`, `TaskCanceledException` (timeout, since the fetch is detached so any TCE here is a Timeout), and `IOException` in `OidcTokenAcquisitionException` with a sanitized correlation id, endpoint, and client id. New tests cover the three paths.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-91: 13.2-RV5: closed. `ValidateAndCreateKey` rejects token endpoints with non-empty `Uri.UserInfo`, query strings, and fragments. Error text deliberately does not echo any embedded credential value. New tests cover userinfo, query, and fragment rejection.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.2-RV5 — closed.** `ValidateAndCreateKey` rejects token endpoints with non-empty `Uri.UserInfo`, query strings, and fragments. Error text deliberately does not echo any embedded credential value. New tests cover userinfo, query, and fragment rejection.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-92: 13.2-RV6: closed. Concurrent `InvalidateAndRefreshAsync` callers for the same key now collapse to a single in-flight fetch via the shared `_inflight` ConcurrentDictionary used by both regular and forced-refresh paths. New test `InvalidateAndRefreshAsync_ConcurrentForcedCallers_CollapseToOneRequest` proves the cap.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.2-RV6 — closed.** Concurrent `InvalidateAndRefreshAsync` callers for the same key now collapse to a single in-flight fetch via the shared `_inflight` ConcurrentDictionary used by both regular and forced-refresh paths. New test `InvalidateAndRefreshAsync_ConcurrentForcedCallers_CollapseToOneRequest` proves the cap.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-93: 13.3-RV6: closed. Removed the optional default value from the 5-argument `EmbeddingClient` constructor; the 4-arg overload remains for tests/DI without `IOidcTokenProvider`, and the 5-arg overload requires explicit specification so DI ambiguity is closed.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.3-RV6 — closed.** Removed the optional default value from the 5-argument `EmbeddingClient` constructor; the 4-arg overload remains for tests/DI without `IOidcTokenProvider`, and the 5-arg overload requires explicit specification so DI ambiguity is closed.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-94: 13.3-RV7: closed. `EmbeddingClient.RedactSensitiveValues` now filters null/blank, applies `RedactionMinLength = 8`, deduplicates, and orders by descending length. New tests cover overlapping secrets and short benign substrings.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.3-RV7 — closed.** `EmbeddingClient.RedactSensitiveValues` now filters null/blank, applies `RedactionMinLength = 8`, deduplicates, and orders by descending length. New tests cover overlapping secrets and short benign substrings.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-95: 13.3-RV11: closed. `HandleEmbeddingResponseAsync` replaced `params string?[]` with `IReadOnlyCollection<string?> sensitiveValues`, moved the `CancellationToken` to the last parameter, and call-sites pass explicit collection-expression literals so accidentally added arguments cannot silently become redaction values.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.3-RV11 — closed.** `HandleEmbeddingResponseAsync` replaced `params string?[]` with `IReadOnlyCollection<string?> sensitiveValues`, moved the `CancellationToken` to the last parameter, and call-sites pass explicit collection-expression literals so accidentally added arguments cannot silently become redaction values.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-96: 13.3-RV12: closed. `EmbeddingClient` now calls `EnsureNonBlankBearerToken(...)` before constructing `AuthenticationHeaderValue("Bearer", token)` for both the initial token and the refreshed token. Whitespace tokens fail with a sanitized `EmbeddingApiException`. Theory test covers null/empty/whitespace.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.3-RV12 — closed.** `EmbeddingClient` now calls `EnsureNonBlankBearerToken(...)` before constructing `AuthenticationHeaderValue("Bearer", token)` for both the initial token and the refreshed token. Whitespace tokens fail with a sanitized `EmbeddingApiException`. Theory test covers null/empty/whitespace.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-97: 13.3-RV14: closed. `EmbeddingClient.GenerateOllamaAsync` now wraps `OidcTokenAcquisitionException`, `HttpRequestException`, `IOException`, and `TaskCanceledException` (timeout) from both `GetAccessTokenAsync` and `InvalidateAndRefreshAsync` in `EmbeddingApiException` with the original exception preserved as `InnerException`. Caller cancellation is preserved as `OperationCanceledException`. New tests cover token acquisition exception wrapping and the Ollama transport-failure wrapping.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.3-RV14 — closed.** `EmbeddingClient.GenerateOllamaAsync` now wraps `OidcTokenAcquisitionException`, `HttpRequestException`, `IOException`, and `TaskCanceledException` (timeout) from both `GetAccessTokenAsync` and `InvalidateAndRefreshAsync` in `EmbeddingApiException` with the original exception preserved as `InnerException`. Caller cancellation is preserved as `OperationCanceledException`. New tests cover token acquisition exception wrapping and the Ollama transport-failure wrapping.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-98: 13.3-RV15: closed. `EmbeddingClient.GenerateOllamaAsync` evicts `_apiKeyCache.TryRemove(config.ApiSecretKeyName, out _)` before the 401/403 retry, then re-fetches the DAPR `client_secret` and uses the rotated value when calling `tokenProvider.InvalidateAndRefreshAsync(...)`. New test `GenerateAsync_Ollama_Unauthorized_EvictsApiKeyCacheBeforeRefresh` proves the rotated value reaches the token provider.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.3-RV15 — closed.** `EmbeddingClient.GenerateOllamaAsync` evicts `_apiKeyCache.TryRemove(config.ApiSecretKeyName, out _)` before the 401/403 retry, then re-fetches the DAPR `client_secret` and uses the rotated value when calling `tokenProvider.InvalidateAndRefreshAsync(...)`. New test `GenerateAsync_Ollama_Unauthorized_EvictsApiKeyCacheBeforeRefresh` proves the rotated value reaches the token provider.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-99: 13.4-RV5: closed. `EmbeddingProviderDefaults.ValidateOptionalHttpUrl` rejects URLs with embedded user-info, query strings, and fragments for both `BaseUrl` and `OidcTokenEndpoint`. Error text does not echo any embedded credential or query value. New tests cover the three shapes per field.

origin: migrated from legacy ledger ("Closed by: Story 14.3 OIDC and Embedding Security Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **13.4-RV5 — closed.** `EmbeddingProviderDefaults.ValidateOptionalHttpUrl` rejects URLs with embedded user-info, query strings, and fragments for both `BaseUrl` and `OidcTokenEndpoint`. Error text does not echo any embedded credential or query value. New tests cover the three shapes per field.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-100: 13.6-RV1: Concurrent ingestion racing the migration. `src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs` — Between `SetEmbeddingConfigAsync` and `EnumerateSyntacticUnitsAsync`, a separate ingestion workflow with cached old config can write a fresh hash with the old provider/model; that unit is not picked up by enumeration and ends up in a mixed-vector tenant. Out of scope: ingestion-vs-migration coordination is broader than this tool. Re-open trigger: Story 13.7 integration suite, or any production migration that produces a mixed-provider tenant after run completion.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.6 (2026-05-03)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs
reason: - **13.6-RV1 — Concurrent ingestion racing the migration.** `src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs` — Between `SetEmbeddingConfigAsync` and `EnumerateSyntacticUnitsAsync`, a separate ingestion workflow with cached old config can write a fresh hash with the old provider/model; that unit is not picked up by enumeration and ends up in a mixed-vector tenant. Out of scope: ingestion-vs-migration coordination is broader than this tool. Re-open trigger: Story 13.7 integration suite, or any production migration that produces a mixed-provider tenant after run completion.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d673a0e2

### DW-101: 13.6-RV2: Pre-existing missing copyright header. `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs` — File lacks the standard `// <copyright file="..." company="ITANEO">` block. Pre-existing in HEAD; story 13.6 only added 3 lines for resume metadata stamping. Re-open trigger: any future story that touches the file substantively.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.6 (2026-05-03)"), 2026-09-01
location: src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs
reason: - **13.6-RV2 — Pre-existing missing copyright header.** `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs` — File lacks the standard `// <copyright file="..." company="ITANEO">` block. Pre-existing in HEAD; story 13.6 only added 3 lines for resume metadata stamping. Re-open trigger: any future story that touches the file substantively.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs:1

### DW-103: 13.6-RV4: Redactor does not match AWS access keys, raw JWT signatures, or HTTP Basic auth. `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationRedactor.cs` — Embedding-provider error surfaces are unlikely to expose these credential shapes (Google API key + OIDC bearer + `client_secret` are the realistic vectors). Re-open trigger: a real exception payload caught in production that contains one of these shapes unredacted, or expansion to a third embedding provider.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.6 (2026-05-03)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingMigrationRedactor.cs
reason: - **13.6-RV4 — Redactor does not match AWS access keys, raw JWT signatures, or HTTP Basic auth.** `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationRedactor.cs` — Embedding-provider error surfaces are unlikely to expose these credential shapes (Google API key + OIDC bearer + `client_secret` are the realistic vectors). Re-open trigger: a real exception payload caught in production that contains one of these shapes unredacted, or expansion to a third embedding provider.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-104: 13.6-RV5: Redactor skips `client_secret named foo` style strings without `:` or `=` separator. `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationRedactor.cs` — The regex correctly distinguishes secret-value from secret-name in the typical `key=value` shape; name-only references (e.g., "secret 'foo' not found") are not credential exposure. Re-open trigger: a CISO review or red-team finding flagging name-only references as exposure-equivalent.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.6 (2026-05-03)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingMigrationRedactor.cs
reason: - **13.6-RV5 — Redactor skips `client_secret named foo` style strings without `:` or `=` separator.** `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationRedactor.cs` — The regex correctly distinguishes secret-value from secret-name in the typical `key=value` shape; name-only references (e.g., "secret 'foo' not found") are not credential exposure. Re-open trigger: a CISO review or red-team finding flagging name-only references as exposure-equivalent.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-105: 13.5-RV1: `Hexalith.EventStore` submodule pointer bump bundled in feat commit. Commit `8afea97` ("feat: Enhance TenantConfigurationActor and related tests for Ollama OIDC support") moved `Hexalith.EventStore` from `f812bfb` → `f8e8f14`. The story's "Expected edited files" list (`13-5-...md:241-246`) does not include `Hexalith.EventStore`, and project memory `feedback_submodule_init.md` plus `Hexalith.Commons/_bmad-output/project-context.md:99` explicitly warn against modifying Hexalith submodule pointers without explicit approval. Drift content verified innocuous (5 doc/story-tracking commits authored by Jerome — `f8e8f14`, `3bb39b8`, `56ccc45`, `e76adff`, `68b6957` — none touch the EventStore .NET binary surface). Accepted in-place; reverting now would just create churn. Process note: future feat commits should isolate ecosystem submodule bumps into a separate `chore: update subproject commit reference for Hexalith.EventStore` commit. Re-open trigger: any future feat commit that bundles a submodule pointer change.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.5 (2026-05-02)"), 2026-09-01
location: Hexalith.Commons/_bmad-output/project-context.md:99
reason: - **13.5-RV1 — `Hexalith.EventStore` submodule pointer bump bundled in feat commit.** Commit `8afea97` ("feat: Enhance TenantConfigurationActor and related tests for Ollama OIDC support") moved `Hexalith.EventStore` from `f812bfb` → `f8e8f14`. The story's "Expected edited files" list (`13-5-...md:241-246`) does not include `Hexalith.EventStore`, and project memory `feedback_submodule_init.md` plus `Hexalith.Commons/_bmad-output/project-context.md:99` explicitly warn against modifying Hexalith submodule pointers without explicit approval. Drift content verified innocuous (5 doc/story-tracking commits authored by Jerome — `f8e8f14`, `3bb39b8`, `56ccc45`, `e76adff`, `68b6957` — none touch the EventStore .NET binary surface). Accepted in-place; reverting now would just create churn. **Process note:** future feat commits should isolate ecosystem submodule bumps into a separate `chore: update subproject commit reference for Hexalith.EventStore` commit. Re-open trigger: any future feat commit that bundles a submodule pointer change.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: references/Hexalith.AI.Tools/hexalith-git-instructions.md:45-46 requires content and parent-gitlink commits separately.

### DW-106: 13.5-RV2: AC6 PUT/Conflict body not pinned end-to-end through ASP.NET Core's `HttpJsonOptions` pipeline. `tests/Hexalith.Memories.Server.Tests/Endpoints/TenantEmbeddingConfigEndpointTests.cs:69-130` — all new tests serialize via `MemoriesJsonContext.Options` directly; production `Program.cs` uses `Results.Ok(updatedConfig)` and `Results.Conflict(body)` which serialize through `IHttpJsonOptions`. If runtime HTTP JSON options ever diverge (different naming policy or converters), tests stay green while real bodies change. Re-open trigger: Story 13.7 integration suite landing is the natural enforcement point.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.5 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Endpoints/TenantEmbeddingConfigEndpointTests.cs:69-130
reason: - **13.5-RV2 — AC6 PUT/Conflict body not pinned end-to-end through ASP.NET Core's `HttpJsonOptions` pipeline.** `tests/Hexalith.Memories.Server.Tests/Endpoints/TenantEmbeddingConfigEndpointTests.cs:69-130` — all new tests serialize via `MemoriesJsonContext.Options` directly; production `Program.cs` uses `Results.Ok(updatedConfig)` and `Results.Conflict(body)` which serialize through `IHttpJsonOptions`. If runtime HTTP JSON options ever diverge (different naming policy or converters), tests stay green while real bodies change. Re-open trigger: Story 13.7 integration suite landing is the natural enforcement point.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantConfigurationIntegrationTests.cs:145-168

### DW-108: 13.5-RV4: Legacy `provider="ollama"` payload with missing OIDC fields not exercised. `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:480-496` (`DeserializeLegacyGoogleConfig`) — pre-13.4 actor state cannot legitimately be Ollama because the provider was added in Story 13.1, but a hypothetical injected legacy Ollama payload's deserialize-then-Validate fallback path is un-pinned. Re-open trigger: any operational incident where an actor state predates the current provider list.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.5 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:480-496
reason: - **13.5-RV4 — Legacy `provider="ollama"` payload with missing OIDC fields not exercised.** `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:480-496` (`DeserializeLegacyGoogleConfig`) — pre-13.4 actor state cannot legitimately be Ollama because the provider was added in Story 13.1, but a hypothetical injected legacy Ollama payload's deserialize-then-Validate fallback path is un-pinned. Re-open trigger: any operational incident where an actor state predates the current provider list.
status: done 2026-10-28
archived: 2026-11-23
resolution: Resolved by spec-five-deferred-ollama-config. Evidence: TenantConfigurationActorTests.GetEmbeddingConfigAsync_LegacyOllamaState_ShouldValidateDefaultedAuthWithoutWriting; literal legacy JSON covers missing/empty/space/tab/valid BaseUrl with both reindex flags and proves missing authentication fields default to api-key, absent BaseUrl falls back to Google, a valid BaseUrl retains Ollama metadata, and only read-only state-manager calls occur. Both affected classes executed: 231 passed, zero failures/errors/skips. Command and build evidence: _bmad-output/implementation-artifacts/spec-five-deferred-ollama-config.md. Re-open trigger: legacy authentication defaults or provider BaseUrl requirements change.

### DW-109: 13.5-RV5: Whitespace-only / empty-string `BaseUrl` legacy state behavior not pinned. `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:197-219` — `ValidateOptionalHttpUrl` early-returns on whitespace for non-Ollama providers, so an empty/whitespace `BaseUrl` persists into `TenantConfigurationView`; for Ollama, validation rejects and the read path falls back to Google defaults. Low likelihood, low impact. Re-open trigger: a tenant config audit that surfaces an empty/whitespace `BaseUrl` in the wild.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.5 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:197-219
reason: - **13.5-RV5 — Whitespace-only / empty-string `BaseUrl` legacy state behavior not pinned.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:197-219` — `ValidateOptionalHttpUrl` early-returns on whitespace for non-Ollama providers, so an empty/whitespace `BaseUrl` persists into `TenantConfigurationView`; for Ollama, validation rejects and the read path falls back to Google defaults. Low likelihood, low impact. Re-open trigger: a tenant config audit that surfaces an empty/whitespace `BaseUrl` in the wild.
status: done 2026-10-28
archived: 2026-11-23
resolution: Resolved by spec-five-deferred-ollama-config. Evidence: TenantConfigurationActorTests.GetEmbeddingConfigAsync_GoogleStateWithBlankBaseUrl_ShouldPreserveStateWithoutWriting and GetEmbeddingConfigAsync_OllamaStateWithBlankBaseUrl_ShouldReturnDefaultsWithoutWriting; empty, space-only and tab-only BaseUrl cases, including omitted legacy authentication fields and both preserved Google reindex flags, prove complete Google configuration preservation and Ollama fallback with only read-only state-manager calls. Both affected classes executed: 231 passed, zero failures/errors/skips. Command and build evidence: _bmad-output/implementation-artifacts/spec-five-deferred-ollama-config.md. Re-open trigger: blank URL validation or actor read fallback changes.

### DW-110: 13.5-RV6: `FirstOllamaWrite_ShouldIgnoreClientSuppliedReindexFlag` does not isolate the two signals. `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:361-381` — passes both `forceReindex: true` and `newConfig.ReindexRequired = true`, so a regression respecting only one signal while ignoring the other would still pass. Mirrors the pre-existing Google `FirstWrite_ShouldIgnoreClientSuppliedReindexFlag` pattern (line 343); not a 13.5-introduced regression. Re-open trigger: a refactor of `TenantConfigurationActor`'s first-write semantics where the two signals are split into distinct branches.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.5 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:361-381
reason: - **13.5-RV6 — `FirstOllamaWrite_ShouldIgnoreClientSuppliedReindexFlag` does not isolate the two signals.** `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:361-381` — passes both `forceReindex: true` and `newConfig.ReindexRequired = true`, so a regression respecting only one signal while ignoring the other would still pass. Mirrors the pre-existing Google `FirstWrite_ShouldIgnoreClientSuppliedReindexFlag` pattern (line 343); not a 13.5-introduced regression. Re-open trigger: a refactor of `TenantConfigurationActor`'s first-write semantics where the two signals are split into distinct branches.
status: done 2026-10-28
archived: 2026-11-23
resolution: Resolved by spec-five-deferred-ollama-config. Evidence: TenantConfigurationActorTests.SetEmbeddingConfigAsync_FirstWrite_ShouldIgnoreClientSuppliedReindexFlag and SetEmbeddingConfigAsync_FirstOllamaWrite_ShouldIgnoreClientSuppliedReindexFlag; all four independent client ReindexRequired/forceReindex combinations for each provider assert exactly one complete persisted custom configuration with ReindexRequired false. Both affected classes executed: 231 passed, zero failures/errors/skips. Command and build evidence: _bmad-output/implementation-artifacts/spec-five-deferred-ollama-config.md. Re-open trigger: first-write reindex semantics or persisted metadata mapping changes.

### DW-111: 13.3-RV6 [resolved in 14.3] — Two public constructors create DI ambiguity surface.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:39-46,54-70
reason: - **13.3-RV6 [resolved in 14.3] — Two public constructors create DI ambiguity surface.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:39-46,54-70` — 4-arg ctor delegates to 5-arg with `null`; 5-arg also has `IOidcTokenProvider? = null` default. MS DI does not honor C# default values, so the 4-arg overload is currently necessary. Remove the redundant default on the 5-arg side at next refactor. Re-open trigger: Story 13.7 wires `IOidcTokenProvider` into DI and the constructor surface is touched again.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-112: 13.3-RV7 [resolved in 14.3] — `RedactSensitiveValues` substring replace can over- or under-redact.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:483-495
reason: - **13.3-RV7 [resolved in 14.3] — `RedactSensitiveValues` substring replace can over- or under-redact.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:483-495` — Short tokens or short input text could mask coincidental substrings of the upstream JSON; longer tokens with overlapping substrings get clobbered. Apply a length floor and order-by-length-descending replacement. Re-open trigger: a real-world incident where a redacted exception body becomes unreadable, or a security review.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-115: 13.3-RV10: No 429/Retry-After test on the Ollama path. `tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingClientTests.cs` — 429 mapping is provider-agnostic and reused for Ollama, but no test exercises it via the Ollama dispatch. Re-open trigger: Story 13.7 production hardening pass or a real Ollama gateway 429 incident.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingClientTests.cs
reason: - **13.3-RV10 — No 429/Retry-After test on the Ollama path.** `tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingClientTests.cs` — 429 mapping is provider-agnostic and reused for Ollama, but no test exercises it via the Ollama dispatch. Re-open trigger: Story 13.7 production hardening pass or a real Ollama gateway 429 incident.
status: done 2026-10-28
archived: 2026-11-23
resolution: 2026-10-28 — `spec-five-deferred-embedding-regressions.md`: GenerateAsync_Ollama_Http429_ReportsRetryAfterWithoutCredentialRefresh covers missing, 120-second, capped 7200-second, zero, malformed, past-date and far-future-date Retry-After headers through the Ollama POST /api/embed bearer dispatch. Every case verifies tenant, expected delay, exactly one HTTP request, Dapr secret read and token acquisition with no credential refresh. Reopen if Ollama transport dispatch, retry headers or refresh policy changes. Focused verification: `dotnet tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class '*OidcTokenProviderTests' -class '*EmbeddingProviderDefaultsTests' -class '*EmbeddingClientTests' -class '*HybridSearchServiceTests' -class '*TenantEmbeddingConfigEndpointTests' -class '*EventIngestionWorkflowSchedulerAdapterTests'` passed 354 cases with zero failures/errors/skips/not-run; Debug build passed with zero warnings/errors.

### DW-116: 13.3-RV11 [resolved in 14.3] — `params string?[]` after `CancellationToken` in `HandleEmbeddingResponseAsync`.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:291-297
reason: - **13.3-RV11 [resolved in 14.3] — `params string?[]` after `CancellationToken` in `HandleEmbeddingResponseAsync`.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:291-297` — Accidentally-added positional argument silently becomes a "sensitive value". Replace `params` with an explicit `IReadOnlyList<string?>` for security-critical parameters. Re-open trigger: any new caller of `HandleEmbeddingResponseAsync`, or a new sensitive value to redact.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-117: 13.3-RV12 [resolved in 14.3] — Whitespace token would crash `AuthenticationHeaderValue`.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:285
reason: - **13.3-RV12 [resolved in 14.3] — Whitespace token would crash `AuthenticationHeaderValue`.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:285` — Interface does not enforce non-blank token. Current `OidcTokenProvider` validates; future provider implementation could return whitespace and crash with `FormatException`. Re-open trigger: a third-party `IOidcTokenProvider` is added, or the interface is opened to non-Hexalith implementations.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-118: 13.3-RV13: `BaseUrl` with query string or fragment silently dropped. `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:250-261` — `Uri.TryCreate` accepts `https://host/?k=v#frag`; the relative `Uri` resolution drops both. Story 13.4 validation narrows the gap. Re-open trigger: a tenant config audit surfaces a query/fragment in the wild.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:250-261
reason: - **13.3-RV13 — `BaseUrl` with query string or fragment silently dropped.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:250-261` — `Uri.TryCreate` accepts `https://host/?k=v#frag`; the relative `Uri` resolution drops both. Story 13.4 validation narrows the gap. Re-open trigger: a tenant config audit surfaces a query/fragment in the wild.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:352-395

### DW-119: 13.3-RV14 [resolved in 14.3] — `InvalidateAndRefreshAsync` exceptions not wrapped in `EmbeddingApiException`.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:216-218
reason: - **13.3-RV14 [resolved in 14.3] — `InvalidateAndRefreshAsync` exceptions not wrapped in `EmbeddingApiException`.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:216-218` — `OidcTokenAcquisitionException`, `HttpRequestException`, `TaskCanceledException` leak past the EmbeddingClient boundary. Mirrors deferred 13.2-RV3. Re-open trigger: a 401-retry production incident where typed transport errors are needed for retry classification at higher layers.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-120: 13.3-RV15 [resolved in 14.3] — Stale `client_secret` on Ollama 401 retry.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:201,217
reason: - **13.3-RV15 [resolved in 14.3] — Stale `client_secret` on Ollama 401 retry.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:201,217` — If the DAPR `client_secret` is rotated, cached secret stays in `_apiKeyCache`; bearer-token refresh hands the IdP the stale secret. Google path evicts the secret cache symmetrically (line 176); Ollama does not. AC5 does not strictly require this. Re-open trigger: a secret-rotation runbook where Ollama tenants degrade until restart.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-123: 13.4-RV3: OIDC mode does not enforce `ApiSecretKeyName` distinctness/role. `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:163-181` — A tenant migrating from Google to OIDC Ollama could carry over a Google API-key secret name (`google-embedding-api-key`); validator only enforces the regex shape. Operator footgun. Re-open trigger: Story 13.5 surface change that exposes a tenant-config diff/mutation endpoint where naive carry-over is plausible.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.4 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:163-181
reason: - **13.4-RV3 — OIDC mode does not enforce `ApiSecretKeyName` distinctness/role.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:163-181` — A tenant migrating from Google to OIDC Ollama could carry over a Google API-key secret name (`google-embedding-api-key`); validator only enforces the regex shape. Operator footgun. Re-open trigger: Story 13.5 surface change that exposes a tenant-config diff/mutation endpoint where naive carry-over is plausible.
status: done 2026-09-01
archived: 2026-11-23
decision: 2026-09-01 Keep names opaque — Let lookup and authentication determine role and document that contract.
resolution: closed by human decision: Let lookup and authentication determine role and document that contract.
decision: 2026-09-01 Keep names opaque — Let lookup and authentication determine role and document that contract.

### DW-124: 13.4-RV4: No assertion that endpoint paths invoke `Validate`. `src/Hexalith.Memories.Server/Endpoints/*` — Validator hardening (auth modes, URL shape, OIDC requirements) is dead code if no caller invokes it on POST/PUT. The single endpoint test in this story asserts JSON projection on a hand-built `TenantConfigurationView`, not the full ingest path. Cross-cutting concern. Re-open trigger: Story 13.5 (`TenantConfigurationActor` storage flow) or Story 13.7 (integration tests) — at least one should pin the actor/endpoint→Validate contract.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.4 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Endpoints/*
reason: - **13.4-RV4 — No assertion that endpoint paths invoke `Validate`.** `src/Hexalith.Memories.Server/Endpoints/*` — Validator hardening (auth modes, URL shape, OIDC requirements) is dead code if no caller invokes it on POST/PUT. The single endpoint test in this story asserts JSON projection on a hand-built `TenantConfigurationView`, not the full ingest path. Cross-cutting concern. Re-open trigger: Story 13.5 (`TenantConfigurationActor` storage flow) or Story 13.7 (integration tests) — at least one should pin the actor/endpoint→Validate contract.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs:53

### DW-125: 13.4-RV5 [resolved in 14.3] — URLs with userinfo (`https://user:pw@host`) accepted by `ValidateRequiredHttpUrl`.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.4 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:214-226
reason: - **13.4-RV5 [resolved in 14.3] — URLs with userinfo (`https://user:pw@host`) accepted by `ValidateRequiredHttpUrl`.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:214-226` — Mirrors deferred 13.2-RV5 in the OIDC token provider. `Uri.TryCreate` accepts userinfo and the value is preserved; backend-configured endpoints make tenant exploitation rare, but defensive rejection is cheap and uniform across providers. Re-open trigger: any tenant config audit that finds embedded credentials, or a security review that wants the rule applied uniformly across `OidcTokenProvider` + `EmbeddingProviderDefaults`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-126: 13.2-RV1 [resolved in 14.3] — Leader cancellation poisons shared HTTP fetch.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV1 [resolved in 14.3] — Leader cancellation poisons shared HTTP fetch.** `OidcTokenProvider.cs:117,167` — the leader's `CancellationToken` is passed straight into `_httpClient.SendAsync`. AC6 narrow text only requires waiter cancellation isolation (current test `GetAccessTokenAsync_CancelledWaiter_DoesNotCancelSharedAcquisition` covers this). Dev Notes Implementation Guidance is stricter: "a single caller cancellation must cancel that caller's wait without cancelling the in-flight fetch for remaining waiters." If the leader cancels mid-fetch, queued waiters re-enter and refire. Fix requires TCS-based detached-fetch refactor or linked-CTS where the inner SendAsync uses `CancellationToken.None` and waiters await via `Task.WaitAsync(ct)`. Re-open trigger: Story 13.3 retry integration where leader-cancel under 401 retry becomes concrete; or a production incident where IdP traffic spikes correlate with caller cancellations.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-127: 13.2-RV2 [resolved in 14.3] — Singleton-captured HttpClient bypasses `IHttpClientFactory` handler rotation.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV2 [resolved in 14.3] — Singleton-captured HttpClient bypasses `IHttpClientFactory` handler rotation.** `Program.cs:110-118` and `OidcTokenProvider.cs:34-42` — the named HttpClient is resolved once at singleton activation and stored for the service lifetime. DNS changes, TLS session rotation, and `SocketsHttpHandler.PooledConnectionLifetime` rotation never apply. The same caveat exists for `EmbeddingClient` registration (line 108). Fix options: inject `IHttpClientFactory` and `CreateClient(name)` per call, or convert to typed-HttpClient + scoped lifetime. Re-open trigger: an ops incident traceable to stale TLS/DNS, or an ecosystem-wide pass to standardize HttpClient lifecycle across `EmbeddingClient` + `OidcTokenProvider`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-128: 13.2-RV3 [resolved in 14.3] — Network/timeout exceptions not wrapped in `OidcTokenAcquisitionException`.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV3 [resolved in 14.3] — Network/timeout exceptions not wrapped in `OidcTokenAcquisitionException`.** `OidcTokenProvider.cs:167` — `HttpRequestException`, `TaskCanceledException` (timeout), `IOException` from `SendAsync` propagate raw. AC7 only requires wrapping non-2xx responses, but Story 13.3's 401-retry will distinguish recoverable vs terminal failures. Re-open trigger: Story 13.3 surfaces a need for typed transport errors during retry classification.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-129: 13.2-RV4 [resolved in 15.4] — `http://` token endpoint scheme accepted (no TLS enforcement).

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV4 [resolved in 15.4] — `http://` token endpoint scheme accepted (no TLS enforcement).** `OidcTokenProvider.cs:80` — `uri.Scheme is not "https" and not "http"` is the only scheme guard. Dev/local Keycloak needs `http://localhost`; production must be constrained at the operations/config layer. Re-open trigger: Story 13.7 operations docs / production hardening pass.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e68cd2e4

### DW-130: 13.2-RV5 [resolved in 14.3] — Token endpoint with userinfo (`https://user:pw@host`) accepted.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV5 [resolved in 14.3] — Token endpoint with userinfo (`https://user:pw@host`) accepted.** `OidcTokenProvider.cs:79-89` — `Uri.TryCreate` accepts userinfo and it is preserved through `UriComponents.SchemeAndServer`. Backend-configured endpoints make this rare; defensive rejection is still cheap. Re-open trigger: any tenant config audit that finds embedded userinfo, or a security review.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-131: 13.2-RV6 [resolved in 14.3] — Concurrent `InvalidateAndRefreshAsync` callers can each fire a fetch.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV6 [resolved in 14.3] — Concurrent `InvalidateAndRefreshAsync` callers can each fire a fetch.** `OidcTokenProvider.cs:65,116-119` — two concurrent forced-refresh callers both skip the cache double-check inside the guard and each issue a fresh HTTP fetch. AC5 is silent on concurrent forced refresh; AC6's "exactly one outbound HTTP request" applies to cache-miss collapse, not invalidation. Re-open trigger: a 401 storm during ingestion that hammers Keycloak via simultaneous retry-after-401 paths in Story 13.3.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 90bf620a

### DW-134: 13.2-RV9: `ScriptedTokenHandler.Requests` is a non-thread-safe `List<T>` mutated from concurrent `SendAsync`; `WaitForRequestsAsync` TCS is single-shot. `tests/Hexalith.Memories.Server.Tests/Ingestion/OidcTokenProviderTests.cs:404,406-412` — concurrency tests fire two parallel handler invocations; `List.Add` resizing under contention can throw or produce wrong `Count`. Tests pass on current schedulers. Re-open trigger: first observed flake in `GetAccessTokenAsync_ConcurrentDifferentKeys_DoNotBlockEachOther` or `GetAccessTokenAsync_ConcurrentSameKey_SendsSingleRequest`.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Ingestion/OidcTokenProviderTests.cs:404,406-412
reason: - **13.2-RV9 — `ScriptedTokenHandler.Requests` is a non-thread-safe `List<T>` mutated from concurrent `SendAsync`; `WaitForRequestsAsync` TCS is single-shot.** `tests/Hexalith.Memories.Server.Tests/Ingestion/OidcTokenProviderTests.cs:404,406-412` — concurrency tests fire two parallel handler invocations; `List.Add` resizing under contention can throw or produce wrong `Count`. Tests pass on current schedulers. Re-open trigger: first observed flake in `GetAccessTokenAsync_ConcurrentDifferentKeys_DoNotBlockEachOther` or `GetAccessTokenAsync_ConcurrentSameKey_SendsSingleRequest`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/Ingestion/OidcTokenProviderTests.cs:817-821

### DW-135: 13.1-RV1: `Validate_GoogleAtRateLimitAboveOllamaCeiling_ShouldThrow` test name vs body. Test uses `RateLimitPerMinute=5000`, ABOVE Google's 3000 ceiling but BELOW Ollama's 60_000 ceiling. Name is internally inconsistent with the value — test correctly verifies per-provider partitioning; the name is misleading. Spec-mandated; rename should accompany next provider addition. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:266-272`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:266-272
reason: - **13.1-RV1 — `Validate_GoogleAtRateLimitAboveOllamaCeiling_ShouldThrow` test name vs body.** Test uses `RateLimitPerMinute=5000`, ABOVE Google's 3000 ceiling but BELOW Ollama's 60_000 ceiling. Name is internally inconsistent with the value — test correctly verifies per-provider partitioning; the name is misleading. Spec-mandated; rename should accompany next provider addition. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:266-272`)
status: done 2026-10-28
archived: 2026-11-23
resolution: 2026-10-28 — `spec-five-deferred-embedding-regressions.md`: Replaced the misleading Google-above-Ollama-ceiling test with Validate_RateAboveGoogleCeilingWithinOllamaCeiling_AppliesProviderLimit. Rates 3001, 5000 and 60000 all reject Google specifically for RateLimitPerMinute and accept Ollama. Reopen if provider ceilings or rate-validation ordering changes. Focused verification: `dotnet tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class '*OidcTokenProviderTests' -class '*EmbeddingProviderDefaultsTests' -class '*EmbeddingClientTests' -class '*HybridSearchServiceTests' -class '*TenantEmbeddingConfigEndpointTests' -class '*EventIngestionWorkflowSchedulerAdapterTests'` passed 354 cases with zero failures/errors/skips/not-run; Debug build passed with zero warnings/errors.

### DW-136: 13.1-RV2: `Validate_OllamaQwen3_AcceptsExactly2560` named "accepts" but asserts "rejects". Every `[InlineData]` value (2559, 2561, 768, 1024, 1536) expects throw; no positive case covers 2560 except via the default factory. Spec-mandated name (Subtask 3.12). Cleanup: rename to `Validate_OllamaQwen3_RejectsAnyDimensionExcept2560` plus explicit `[InlineData(2560)] => ShouldNotThrow` companion. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:296-307`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:296-307
reason: - **13.1-RV2 — `Validate_OllamaQwen3_AcceptsExactly2560` named "accepts" but asserts "rejects".** Every `[InlineData]` value (2559, 2561, 768, 1024, 1536) expects throw; no positive case covers 2560 except via the default factory. Spec-mandated name (Subtask 3.12). Cleanup: rename to `Validate_OllamaQwen3_RejectsAnyDimensionExcept2560` plus explicit `[InlineData(2560)] => ShouldNotThrow` companion. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:296-307`)
status: done 2026-10-28
archived: 2026-11-23
resolution: Resolved by spec-five-deferred-ollama-config. Evidence: EmbeddingProviderDefaultsTests.Validate_OllamaQwen3_RejectsAnyDimensionExcept2560 and Validate_OllamaQwen3_AcceptsExactly2560; the renamed negative theory asserts Dimensions errors for five unsupported widths and a dedicated positive test explicitly validates 2560. Both affected classes executed: 231 passed, zero failures/errors/skips. Command and build evidence: _bmad-output/implementation-artifacts/spec-five-deferred-ollama-config.md. Re-open trigger: the registered Ollama model or supported dimensions change.

### DW-137: 13.1-RV3: `Validate_OllamaProviderWithGoogleModel_DimensionMismatch_ShouldThrow` body uses Ollama model, not Google. Test name says "GoogleModel"; body uses `Model="qwen3-embedding:4b"` (Ollama). Dev followed spec body verbatim — spec body itself is internally inconsistent with the test name. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:274-284`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:274-284
reason: - **13.1-RV3 — `Validate_OllamaProviderWithGoogleModel_DimensionMismatch_ShouldThrow` body uses Ollama model, not Google.** Test name says "GoogleModel"; body uses `Model="qwen3-embedding:4b"` (Ollama). Dev followed spec body verbatim — spec body itself is internally inconsistent with the test name. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:274-284`)
status: done 2026-10-28
archived: 2026-11-23
resolution: Resolved by spec-five-deferred-ollama-config. Evidence: EmbeddingProviderDefaultsTests.Validate_OllamaQwen3WithGoogleDimensions_ShouldThrowDimensionsError and Validate_CrossProviderModelPairs_ShouldThrow; the corrected name identifies qwen3 with unsupported 768 dimensions, asserts ParamName Dimensions, and the distinct cross-provider tests assert ParamName Model. Both affected classes executed: 231 passed, zero failures/errors/skips. Command and build evidence: _bmad-output/implementation-artifacts/spec-five-deferred-ollama-config.md. Re-open trigger: model/provider compatibility or validation error attribution changes.

### DW-139: 13.1-RV5: Per-provider rate-limit ternary fragile for future providers. `int maxRateLimit = provider == ollama ? 60_000 : 3_000` silently uses Google's ceiling for any unknown provider added through `IsSupportedProvider`. Refactor to `IDictionary<string,int>` ceiling lookup at the same pass that introduces the per-model dim registry (Round 1 finding §2 / spec "When a third Ollama model is added"). (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:140-145`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:140-145
reason: - **13.1-RV5 — Per-provider rate-limit ternary fragile for future providers.** `int maxRateLimit = provider == ollama ? 60_000 : 3_000` silently uses Google's ceiling for any unknown provider added through `IsSupportedProvider`. Refactor to `IDictionary<string,int>` ceiling lookup at the same pass that introduces the per-model dim registry (Round 1 finding §2 / spec "When a third Ollama model is added"). (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:140-145`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:46-70

### DW-140: 13.1-RV6: `Dimensions = int.MaxValue` accepted. Pre-existing — only the `<=0` lower-bound is checked. A 2.1B-dim vector would 404 at the index store rather than failing at config-time. Cap at a shared upper bound (e.g., 16_384) when the embedding registry refactor lands. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:117`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:117
reason: - **13.1-RV6 — `Dimensions = int.MaxValue` accepted.** Pre-existing — only the `<=0` lower-bound is checked. A 2.1B-dim vector would 404 at the index store rather than failing at config-time. Cap at a shared upper bound (e.g., 16_384) when the embedding registry refactor lands. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:117`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:239-247

### DW-141: 13.1-RV7: `GetBreakingChangeFields` case-sensitivity contract not pinned by tests. Pre-13.1 `GetBreakingChangeFields` uses `OrdinalIgnoreCase` for Provider/Model — a regression flipping to ordinal would silently report a casing-only delta as a breaking change. Pre-existing test gap. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:50-67`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:50-67
reason: - **13.1-RV7 — `GetBreakingChangeFields` case-sensitivity contract not pinned by tests.** Pre-13.1 `GetBreakingChangeFields` uses `OrdinalIgnoreCase` for Provider/Model — a regression flipping to ordinal would silently report a casing-only delta as a breaking change. Pre-existing test gap. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:50-67`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:785-805

### DW-142: 13.1-RV8: No null-config test for `Validate(null!)`. `ArgumentNullException.ThrowIfNull(config)` is at the top of `Validate` but no test pins the contract. Pre-existing pattern across the suite. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs
reason: - **13.1-RV8 — No null-config test for `Validate(null!)`.** `ArgumentNullException.ThrowIfNull(config)` is at the top of `Validate` but no test pins the contract. Pre-existing pattern across the suite. (`tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingProviderDefaultsTests.cs:170

### DW-145: 13.1-RV11: Tolerant defaults in `Validate(...)`: cross-pollinated configs slip through (HIGH, owner Story 13.4). The dim assertion is keyed on model name only (not provider+model), and `ModelNamePattern` (`^[A-Za-z0-9.:_-]+$`) requires no alphanumeric. Validator currently accepts: (a) `Provider="google", Model="qwen3-embedding:4b", Dimensions=2560`; (b) `Provider="ollama", Model="gemini-embedding-001", Dimensions=768`; (c) `Provider="ollama", Model="totally-fake", Dimensions=1`; (d) `Model=":::"` / `Model="-"`. Action when 13.4 lands: (1) introduce `provider→{model→dim-allowlist}` registry, (2) tighten regex to `^[A-Za-z0-9][A-Za-z0-9.:_-]*$`, (3) add cross-pollination negative tests. Re-open trigger if 13.4 ships without: any 13.2/13.3 test having to special-case a cross-provider config; any operational incident where config validates but embedding fails. Bundled per `feedback_tolerance_idioms.md`. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:117-145, 167`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:117-145, 167
reason: - **13.1-RV11 — Tolerant defaults in `Validate(...)`: cross-pollinated configs slip through (HIGH, owner Story 13.4).** The dim assertion is keyed on model name only (not provider+model), and `ModelNamePattern` (`^[A-Za-z0-9.:_-]+$`) requires no alphanumeric. Validator currently accepts: (a) `Provider="google", Model="qwen3-embedding:4b", Dimensions=2560`; (b) `Provider="ollama", Model="gemini-embedding-001", Dimensions=768`; (c) `Provider="ollama", Model="totally-fake", Dimensions=1`; (d) `Model=":::"` / `Model="-"`. **Action when 13.4 lands:** (1) introduce `provider→{model→dim-allowlist}` registry, (2) tighten regex to `^[A-Za-z0-9][A-Za-z0-9.:_-]*$`, (3) add cross-pollination negative tests. **Re-open trigger if 13.4 ships without:** any 13.2/13.3 test having to special-case a cross-provider config; any operational incident where config validates but embedding fails. Bundled per `feedback_tolerance_idioms.md`. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:117-145, 167`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:219-259

### DW-147: 12.6-RV2 [resolved in 14.5] — `baselineRelated` heuristic backs the unconditional `ShouldBeEmpty` assertion.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.6 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:372-377
reason: - **12.6-RV2 [resolved in 14.5] — `baselineRelated` heuristic backs the unconditional `ShouldBeEmpty` assertion.** `ParseDeferredBaseline` classifies an entry as "baseline-related" via case-insensitive substring of `baseline` or `test-release.ps1`. A pure-prose deferred-work edit (e.g., S11-FD "release pipeline" → "release lane") could flip an entry's classification and break the inventory test with no functional change. Migrate to a structured classifier (e.g., explicit `Filter:` field per entry) before the surface grows. Realizes the 12.4-RV6 concern. (`tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:372-377`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:1094-1110

### DW-150: 12.6-RV5 [resolved 2026-05-19] — Underlying S11-FA test still used fixed tenant id `"t"` and a non-thread-safe capture list.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.6 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs
reason: - **12.6-RV5 [resolved 2026-05-19] — Underlying S11-FA test still used fixed tenant id `"t"` and a non-thread-safe capture list.** `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag` filtered captures by neither tenant nor instrument-source, while its sibling `GenerateEmbeddingActivityTests.ContentKind_PropagatesToTelemetryTag` used unique tenant id + `ShouldHaveSingleItem`. The flake mode that originally motivated S11-FA was dormant, not eliminated, and could re-trip under heavier xunit parallelism or any other test that emits on the static `MemoriesMeter.EmbeddingApiCalls` counter. Resolved by the 2026-05-19 deferred-work implementation: the affected telemetry tests now use unique tenant ids, tenant-filtered metric capture, `ConcurrentQueue`, and single-event assertions. Re-open trigger: any flake reappearance on `EmbeddingInputContentKindTests`, or before any future story that adds a third concurrent `EmbeddingApiCalls` test path. (`tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs:87-89

### DW-152: 12.5-RV2: `gh issue list --search` lacks `in:title` qualifier and uses default `--limit 30`. `tools/create-partial-publish-issue.ps1:92`. Local `Where-Object { $_.title -eq $title }` defends against substring collisions today, but a high-volume backlog of partial-publish issues could push the exact match off the result page. Switch to `--search "in:title \"$title\""` and bump limit when revisited.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.5 (2026-05-02)"), 2026-09-01
location: tools/create-partial-publish-issue.ps1:92
reason: - **12.5-RV2 — `gh issue list --search` lacks `in:title` qualifier and uses default `--limit 30`.** `tools/create-partial-publish-issue.ps1:92`. Local `Where-Object { $_.title -eq $title }` defends against substring collisions today, but a high-volume backlog of partial-publish issues could push the exact match off the result page. Switch to `--search "in:title \"$title\""` and bump limit when revisited.
status: done 2026-10-28
archived: 2026-11-23
resolution: `_bmad-output/implementation-artifacts/spec-five-deferred-release-alerts.md` — Quoted in:title search with an explicit limit of 100 retains exact-title verification; IssueHelperReliabilityTests.test_lookup_uses_quoted_title_and_explicit_limit_and_exact_match proves a match beyond the former 30-result default and ignores near matches. Verification: `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/publish_nuget -p '*_test.py' -v` passed 30/30 methods (2026-10-28).
reopen-trigger: The corresponding retained fake-GitHub CLI regression fails, or live alert evidence contradicts the documented behavior.

### DW-154: 12.5-RV4: `Format-ListSection` does not skip `$null` items. `tools/create-partial-publish-issue.ps1:52-67`. Current JSON shape never emits nulls; a future contract change could produce blank `- :` bullets.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.5 (2026-05-02)"), 2026-09-01
location: tools/create-partial-publish-issue.ps1:52-67
reason: - **12.5-RV4 — `Format-ListSection` does not skip `$null` items.** `tools/create-partial-publish-issue.ps1:52-67`. Current JSON shape never emits nulls; a future contract change could produce blank `- :` bullets.
status: done 2026-10-28
archived: 2026-11-23
resolution: `_bmad-output/implementation-artifacts/spec-five-deferred-release-alerts.md` — Format-ListSection filters null members before counting/rendering; IssueHelperReliabilityTests.test_null_artifacts_are_omitted_and_all_null_lists_render_none proves mixed lists omit null bullets and all-null/missing lists say None. Verification: `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/publish_nuget -p '*_test.py' -v` passed 30/30 methods (2026-10-28).
reopen-trigger: The corresponding retained fake-GitHub CLI regression fails, or live alert evidence contradicts the documented behavior.

### DW-155: 12.5-RV5: No retry/backoff for transient `gh` failures in the alert path. `tools/create-partial-publish-issue.ps1:92-128`. A flaky GitHub API turns partial-publish into "release failed AND alert step failed." Release failure is still loud; alert reliability is the deferred gap.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.5 (2026-05-02)"), 2026-09-01
location: tools/create-partial-publish-issue.ps1:92-128
reason: - **12.5-RV5 — No retry/backoff for transient `gh` failures in the alert path.** `tools/create-partial-publish-issue.ps1:92-128`. A flaky GitHub API turns partial-publish into "release failed AND alert step failed." Release failure is still loud; alert reliability is the deferred gap.
status: done 2026-10-28
archived: 2026-11-23
resolution: `_bmad-output/implementation-artifacts/spec-five-deferred-release-alerts.md` — Three-attempt transient GitHub retries use visible one-/two-second transport backoff, rate-limit-specific pacing within a shared 180-second wait budget, retained redacted diagnostics, immediate permanent-error refusal and validated issue/comment readback before repeating an ambiguous write, preserving the current evidence when readback finds an older incident. Subprocess fixtures prove recovery, exhausted query/write budgets, applied writes with lost responses, and refusal after failed or invalid readback. Independent concurrent runs remain the existing DW-153 scope. Verification: `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/publish_nuget -p '*_test.py' -v` passed 30/30 methods (2026-10-28).
reopen-trigger: The corresponding retained fake-GitHub CLI regression fails, or live alert evidence contradicts the documented behavior.

### DW-156: 12.5-RV6: Malformed `publish-summary.json` makes the alert step throw. `tools/create-partial-publish-issue.ps1:32`. `ConvertFrom-Json` has no `try`; a half-written summary causes the alert step to fail with a JSON-parse trace and obscure the original publish failure.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.5 (2026-05-02)"), 2026-09-01
location: tools/create-partial-publish-issue.ps1:32
reason: - **12.5-RV6 — Malformed `publish-summary.json` makes the alert step throw.** `tools/create-partial-publish-issue.ps1:32`. `ConvertFrom-Json` has no `try`; a half-written summary causes the alert step to fail with a JSON-parse trace and obscure the original publish failure.
status: done 2026-10-28
archived: 2026-11-23
resolution: `_bmad-output/implementation-artifacts/spec-five-deferred-release-alerts.md` — Summary parsing fails with a path-specific, actionable preserve-evidence diagnostic before GitHub invocation, without echoing malformed JSON; IssueHelperReliabilityTests.test_malformed_summary_fails_with_context_before_github proves this refusal. Verification: `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/publish_nuget -p '*_test.py' -v` passed 30/30 methods (2026-10-28).
reopen-trigger: The corresponding retained fake-GitHub CLI regression fails, or live alert evidence contradicts the documented behavior.

### DW-157: 12.5-RV7: Empty stdout from `gh issue list` trips `ConvertFrom-Json`. `tools/create-partial-publish-issue.ps1:97`. Add `if ([string]::IsNullOrWhiteSpace($issuesJson)) { $issues = @() }` guard.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.5 (2026-05-02)"), 2026-09-01
location: tools/create-partial-publish-issue.ps1:97
reason: - **12.5-RV7 — Empty stdout from `gh issue list` trips `ConvertFrom-Json`.** `tools/create-partial-publish-issue.ps1:97`. Add `if ([string]::IsNullOrWhiteSpace($issuesJson)) { $issues = @() }` guard.
status: done 2026-10-28
archived: 2026-11-23
resolution: `_bmad-output/implementation-artifacts/spec-five-deferred-release-alerts.md` — Blank and whitespace lookup stdout explicitly normalize to an empty issue collection; IssueHelperReliabilityTests.test_empty_lookup_output_is_an_empty_collection proves incident creation. The historical crash did not reproduce on installed PowerShell (the previous null sentinel was filtered), so this closes explicit handling and compatibility coverage, not a reproduced crash. Verification: `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/publish_nuget -p '*_test.py' -v` passed 30/30 methods (2026-10-28).
reopen-trigger: The corresponding retained fake-GitHub CLI regression fails, or live alert evidence contradicts the documented behavior.

### DW-159: 12.3-RV1: CI duplicate runs on `pull_request` and `push`. Concurrency keys differ (`pull_request.number` vs `github.ref`) so neither cancels the other. Not regression-critical; revisit when CI minutes become a constraint or when divergent results from the two paths cause confusion.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: .github/workflows/ci.yml:3-9
reason: - **12.3-RV1 — CI duplicate runs on `pull_request` and `push`.** Concurrency keys differ (`pull_request.number` vs `github.ref`) so neither cancels the other. Not regression-critical; revisit when CI minutes become a constraint or when divergent results from the two paths cause confusion. [.github/workflows/ci.yml:3-9]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 6ef83aa6

### DW-161: 12.3-RV3: CI brand-new branch first push enumerates entire head commit. `git diff-tree --no-commit-id --name-only -r "$head_sha"` lists every file at HEAD when `before` is `0000…0`, producing a massive out-of-scope list. Pair with the force-push hardening patch P5; for now, the failure mode is loud and recoverable.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: .github/workflows/ci.yml:51-52
reason: - **12.3-RV3 — CI brand-new branch first push enumerates entire head commit.** `git diff-tree --no-commit-id --name-only -r "$head_sha"` lists every file at HEAD when `before` is `0000…0`, producing a massive out-of-scope list. Pair with the force-push hardening patch P5; for now, the failure mode is loud and recoverable. [.github/workflows/ci.yml:51-52]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: .github/workflows/ci.yml:95-130

### DW-164: 12.3-RV6: `read_commit_message` raises `UnicodeDecodeError` on non-UTF-8 messages. Edge case; clean error wrapping is a follow-up nicety.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:114-118
reason: - **12.3-RV6 — `read_commit_message` raises `UnicodeDecodeError` on non-UTF-8 messages.** Edge case; clean error wrapping is a follow-up nicety. [tools/check-story-file-scope.py:114-118]
status: done 2026-10-28
archived: 2026-11-23
resolution: UTF-8 input decoding failures now become actionable ValidationError diagnostics naming the commit-message file, with exit 1 and no traceback; missing input files also receive clean errors. Reopen if malformed commit-message bytes bypass validation or expose a traceback. Evidence: spec-five-deferred-story-scope.md and tests/tooling/story_scope/story_scope_validator_test.py; PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/story_scope -p '*_test.py' -q passed 71/71 methods on 2026-10-28.

### DW-165: 12.3-RV7: `--changed-files-file` does not strip a UTF-8 BOM. A PowerShell `Set-Content`-emitted file would silently mismatch the first path. Switch to `utf-8-sig` decoding when revisited.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:246
reason: - **12.3-RV7 — `--changed-files-file` does not strip a UTF-8 BOM.** A PowerShell `Set-Content`-emitted file would silently mismatch the first path. Switch to `utf-8-sig` decoding when revisited. [tools/check-story-file-scope.py:246]
status: done 2026-10-28
archived: 2026-11-23
resolution: UTF-8-sig decoding removes an optional leading BOM from changed-files input before normalizing paths. BOM and BOM-free fixtures prove both first-path authorization and forbidden-default classification, including remaining list entries. Reopen if BOM-prefixed input changes scope decisions. Evidence: spec-five-deferred-story-scope.md and tests/tooling/story_scope/story_scope_validator_test.py; PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/story_scope -p '*_test.py' -q passed 71/71 methods on 2026-10-28.

### DW-167: 12.3-RV9: Pre-commit fails closed during rebase / cherry-pick / detached-HEAD. `git branch --show-current` returns empty; with no other story-key source the validator blocks. Needs UX design before patching.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: .githooks/pre-commit:7
reason: - **12.3-RV9 — Pre-commit fails closed during rebase / cherry-pick / detached-HEAD.** `git branch --show-current` returns empty; with no other story-key source the validator blocks. Needs UX design before patching. [.githooks/pre-commit:7]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tools/check-story-file-scope.py:475-486

### DW-170: 12.3-RV12: `is_vague` mixes raw `pattern` and post-normalized `normalized` for special-char check. Backslashes get normalized away before the test. Pair with override-vagueness rework P6.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:286-288
reason: - **12.3-RV12 — `is_vague` mixes raw `pattern` and post-normalized `normalized` for special-char check.** Backslashes get normalized away before the test. Pair with override-vagueness rework P6. [tools/check-story-file-scope.py:286-288]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tools/check-story-file-scope.py:442-449

### DW-171: 12.3-RV13: `parse_allowed_scope` does not honor `## ` subheadings inside `## File Scope`. No current story uses this shape.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:206-211
reason: - **12.3-RV13 — `parse_allowed_scope` does not honor `## ` subheadings inside `## File Scope`.** No current story uses this shape. [tools/check-story-file-scope.py:206-211]
status: done 2026-10-28
archived: 2026-11-23
resolution: Proper ATX Markdown subsections at heading levels three through six now recognize allowed/read-only/forbidden labels and reset collection at unrelated headings. Sibling level-two and parent headings end File Scope. The historical wording calling a level-two heading nested was corrected in the build trace. Reopen if subsection content leaks into writable scope or explicit allowed lists cannot resume. Evidence: spec-five-deferred-story-scope.md and tests/tooling/story_scope/story_scope_validator_test.py; PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/story_scope -p '*_test.py' -q passed 71/71 methods on 2026-10-28.

### DW-173: 12.3-RV15 [resolved in 14.1] — Multiple `Allowed files for this story:` blocks in one story merge silently.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:217-223
reason: - **12.3-RV15 [resolved in 14.1] — Multiple `Allowed files for this story:` blocks in one story merge silently.** No current story uses this shape. [tools/check-story-file-scope.py:217-223]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-174: W10: closed. AC #6 in Story 11.1 was marked `[x]` while branch protection remained pending maintainer action; `docs/dev/branch-protection.md` already documented the dependency but the task checkboxes alone were misleading. Course correction added an explicit `External Action Pending` status line at the top of `_bmad-output/implementation-artifacts/11-1-github-actions-build-and-test-pipeline.md` calling out the maintainer-only GitHub-settings step. AC #6 task checkboxes (3.4, 3.5, 4.4) remain `[x]` because they cover the documentation work, which is complete; the in-GitHub apply step lives outside the repository and is now visible at the top of the story file rather than buried in the AC text. P1 (`git add package-lock.json`) was resolved separately by commit `5eecf4c` which bundled `package-lock.json` with the rest of the 11.1 + 11.2 work.

origin: migrated from legacy ledger ("Closed by: course correction (2026-04-26)"), 2026-09-01
location: docs/dev/branch-protection.md
reason: - **W10 — closed.** AC #6 in Story 11.1 was marked `[x]` while branch protection remained pending maintainer action; `docs/dev/branch-protection.md` already documented the dependency but the task checkboxes alone were misleading. Course correction added an explicit `External Action Pending` status line at the top of `_bmad-output/implementation-artifacts/11-1-github-actions-build-and-test-pipeline.md` calling out the maintainer-only GitHub-settings step. AC #6 task checkboxes (3.4, 3.5, 4.4) remain `[x]` because they cover the documentation work, which is complete; the in-GitHub apply step lives outside the repository and is now visible at the top of the story file rather than buried in the AC text. P1 (`git add package-lock.json`) was resolved separately by commit `5eecf4c` which bundled `package-lock.json` with the rest of the 11.1 + 11.2 work.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/11-1-github-actions-build-and-test-pipeline.md:4

### DW-175: S11-FA: closed. `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag` passed under a clean Release test run, the full `EmbeddingInputContentKindTests` class passed, and the stronger `GenerateEmbeddingActivityTests.ContentKind_PropagatesToTelemetryTag` theory passed. The stale `tools/test-release.ps1` `FullyQualifiedName!~EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag` filter was removed, returning accepted Server.Tests release-lane baseline filters to zero.

origin: migrated from legacy ledger ("Closed by: Story 12.6 EmbeddingInputContentKind Baseline Resolution (2026-05-02)"), 2026-09-01
location: tools/test-release.ps1
reason: - **S11-FA — closed.** `EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag` passed under a clean Release test run, the full `EmbeddingInputContentKindTests` class passed, and the stronger `GenerateEmbeddingActivityTests.ContentKind_PropagatesToTelemetryTag` theory passed. The stale `tools/test-release.ps1` `FullyQualifiedName!~EmbeddingInputContentKindTests.ContentKind_PropagatesToEmbeddingApiCallsMetricTag` filter was removed, returning accepted Server.Tests release-lane baseline filters to zero.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/NaturalLanguage/EmbeddingInputContentKindTests.cs:87-89

### DW-176: Story-10.2-TokenBudgetServerTruncation: closed. MCP forwards `tokenBudget` to the server, server-side search/traverse truncation populates `omittedCount`, `estimatedTokensTotal`, and `omittedReason`, and the 10.1 client-side soft clamp was removed.

origin: migrated from legacy ledger ("Closed by: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.2-TokenBudgetServerTruncation — closed.** MCP forwards `tokenBudget` to the server, server-side search/traverse truncation populates `omittedCount`, `estimatedTokensTotal`, and `omittedReason`, and the 10.1 client-side soft clamp was removed.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Contracts/V1/SearchResult.cs:33-43

### DW-177: Story-10.2-DegradedStateAnnotations: closed for MCP ingress. Search and traversal response contracts now expose degraded-state metadata, and the server populates single-axis/hybrid/traverse response envelopes where degradation can be detected.

origin: migrated from legacy ledger ("Closed by: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.2-DegradedStateAnnotations — closed for MCP ingress.** Search and traversal response contracts now expose degraded-state metadata, and the server populates single-axis/hybrid/traverse response envelopes where degradation can be detected.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Contracts/V1/SearchResult.cs:45-65

### DW-178: Story-10.2-IngressAuthentication-NFR11: closed for MCP ingress. `/mcp` now uses JWT bearer auth, MCP auth metadata, SDK authorization filters, endpoint authorization, and per-tool tenant-claim checks; `McpUnauthenticatedStartupGuard` and its tests were deleted.

origin: migrated from legacy ledger ("Closed by: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.2-IngressAuthentication-NFR11 — closed for MCP ingress.** `/mcp` now uses JWT bearer auth, MCP auth metadata, SDK authorization filters, endpoint authorization, and per-tool tenant-claim checks; `McpUnauthenticatedStartupGuard` and its tests were deleted.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Mcp/Program.cs:20-23

### DW-184: Story-10.x-RetroLessonForwardReferenceGuards (A16). Capture the "10.1 `McpUnauthenticatedStartupGuard` lifecycle pattern" as a retro lesson (forward-reference guards have non-trivial N+1 deletion cost; account for it in N+1 effort estimates). Lands in the Story 10.2 retro deliverable.

origin: migrated from legacy ledger ("Deferred from: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.x-RetroLessonForwardReferenceGuards (A16).** Capture the "10.1 `McpUnauthenticatedStartupGuard` lifecycle pattern" as a retro lesson (forward-reference guards have non-trivial N+1 deletion cost; account for it in N+1 effort estimates). Lands in the Story 10.2 retro deliverable.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/epic-10-retro-2026-04-30.md:47 records the forward-reference lifecycle lesson.

### DW-186: Story-10.x-StatelessModeAuditFor10.2Auth: closed for bearer auth. Story 10.2 kept `WithHttpTransport(o => o.Stateless = true)` because the implemented flow is bearer-only and validates each request independently. Re-open if OAuth-PKCE, refresh-token rotation, sampling, or elicitation requires server-side session state.

origin: migrated from legacy ledger ("Deferred from: Story 10.1 MCP Server & Tool Registration (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.x-StatelessModeAuditFor10.2Auth — closed for bearer auth.** Story 10.2 kept `WithHttpTransport(o => o.Stateless = true)` because the implemented flow is bearer-only and validates each request independently. Re-open if OAuth-PKCE, refresh-token rotation, sampling, or elicitation requires server-side session state.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Mcp/McpCompositionRoot.cs:82

### DW-190: Story-10.x-OpenTelemetryAspNetCoreAlignment. Story 10.1 bumped `OpenTelemetry`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`, `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.InMemory` from 1.15.1 → 1.15.3 to clear NU1902 advisories (GHSA-mr8r-92fq-pj8p, GHSA-q834-8qmm-v933). `OpenTelemetry.Instrumentation.AspNetCore` only has 1.15.2 published (no 1.15.3), so it stays at 1.15.2 — the advisories did not target it. Re-open trigger: AspNetCore instrumentation lands a 1.15.3 patch and we want to re-align all OTel pins on the same point release.

origin: migrated from legacy ledger ("Deferred from: Story 10.1 MCP Server & Tool Registration (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.x-OpenTelemetryAspNetCoreAlignment.** Story 10.1 bumped `OpenTelemetry`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`, `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.InMemory` from 1.15.1 → 1.15.3 to clear NU1902 advisories (GHSA-mr8r-92fq-pj8p, GHSA-q834-8qmm-v933). `OpenTelemetry.Instrumentation.AspNetCore` only has 1.15.2 published (no 1.15.3), so it stays at 1.15.2 — the advisories did not target it. **Re-open trigger:** AspNetCore instrumentation lands a 1.15.3 patch and we want to re-align all OTel pins on the same point release.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: references/Hexalith.Builds/Props/Directory.Packages.props:266-270 aligns the OpenTelemetry packages at 1.18.0.

### DW-191: Story-9.3-MemoriesServerAuthN: resolved by Story 20.1. Memories Server now registers JWT bearer authentication and fallback `RequireAuthenticatedUser` authorization, wires authentication/authorization middleware, and keeps only named infrastructure/Dapr exceptions anonymous (`/health`, `/alive`, `/ready`, `/dapr/subscribe`, `/events/ingest`, plus Dapr actor runtime handlers as a non-`/api` internal exception). Evidence: `src/Hexalith.Memories.Server/Authentication/*`, `src/Hexalith.Memories.Server/Program.cs`, `src/Hexalith.Memories.ServiceDefaults/Extensions.cs`, `src/Hexalith.Memories.EventStore/EventIngestionController.cs`, and `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`. Tenant membership authorization and principal-derived audit identity are resolved separately by Story 20.2.

origin: migrated from legacy ledger ("Deferred from: Story 9.3 Handler Registration & Mismatch Detection (2026-04-24)"), 2026-09-01
location: src/Hexalith.Memories.Server/Authentication/*
reason: - **Story-9.3-MemoriesServerAuthN — resolved by Story 20.1.** Memories Server now registers JWT bearer authentication and fallback `RequireAuthenticatedUser` authorization, wires authentication/authorization middleware, and keeps only named infrastructure/Dapr exceptions anonymous (`/health`, `/alive`, `/ready`, `/dapr/subscribe`, `/events/ingest`, plus Dapr actor runtime handlers as a non-`/api` internal exception). Evidence: `src/Hexalith.Memories.Server/Authentication/*`, `src/Hexalith.Memories.Server/Program.cs`, `src/Hexalith.Memories.ServiceDefaults/Extensions.cs`, `src/Hexalith.Memories.EventStore/EventIngestionController.cs`, and `tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs`. Tenant membership authorization and principal-derived audit identity are resolved separately by Story 20.2.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit b48a519b

### DW-192: D8 TenantAuthorizationMiddleware / A2 caller-asserted tenant identity — resolved by Story 20.2.

origin: migrated from legacy ledger ("Deferred from: Story 9.3 Handler Registration & Mismatch Detection (2026-04-24)"), 2026-09-01
location: src/Hexalith.Memories.Server/Authentication/ServerTenantClaimsTransformation.cs
reason: - **D8 TenantAuthorizationMiddleware / A2 caller-asserted tenant identity — resolved by Story 20.2.** Memories Server now normalizes authenticated principal tenant claims into a server-owned `memories:tenant` claim, rejects well-formed cross-tenant `/api/tenants/{tenantId}/**`, `/api/search?tenantId=...`, and ingest scheduling requests before endpoint business logic/backend access, and derives audit user identity from the authenticated principal instead of `x-user-id` or request-body attribution fields. Evidence: `src/Hexalith.Memories.Server/Authentication/ServerTenantClaimsTransformation.cs`, `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`, `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationEndpointFilter.cs`, `src/Hexalith.Memories.Server/Program.cs`, `tests/Hexalith.Memories.Server.Tests/Authentication/*`, and `tests/Hexalith.Memories.Server.Tests/Telemetry/AuditLogStreamTests.cs`. Residual tenantless workflow/batch status scoping remains Story 20.3 scope, not a duplicate D8/A2 entry.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit ae9558fe

### DW-194: Story-9.3-ProjectionRegistryCrossCheck. The detector validates observed events against the ROUTING config (`SourceToTenantMap`), NOT against the set of projections the tenant's application code has bound at runtime. An event can be "handled from routing's POV" but silently ignored downstream by the application. A declarative projection registry (attribute-scanned, reflection-verified) is the right future solution. Re-open trigger: operator-driven demand for this gap to be closed.

origin: migrated from legacy ledger ("Deferred from: Story 9.3 Handler Registration & Mismatch Detection (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Story-9.3-ProjectionRegistryCrossCheck.** The detector validates observed events against the ROUTING config (`SourceToTenantMap`), NOT against the set of projections the tenant's application code has bound at runtime. An event can be "handled from routing's POV" but silently ignored downstream by the application. A declarative projection registry (attribute-scanned, reflection-verified) is the right future solution. **Re-open trigger:** operator-driven demand for this gap to be closed.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Handlers/HandlerMismatchDetector.cs:178-203

### DW-198: Story-9.3-SubscriptionStatusConfigured. 4-state `HandlerSubscriptionStatus` enum (add `Configured` between `Unknown` and `Active`) to disambiguate "routing is set up but has never seen events" from "routing is set up and has seen events." Breaking change for downstream C# `switch` consumers. Re-open trigger: operator feedback post-landing indicates the 3-state model is ambiguous.

origin: migrated from legacy ledger ("Deferred from: Story 9.3 Handler Registration & Mismatch Detection (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Story-9.3-SubscriptionStatusConfigured.** 4-state `HandlerSubscriptionStatus` enum (add `Configured` between `Unknown` and `Active`) to disambiguate "routing is set up but has never seen events" from "routing is set up and has seen events." Breaking change for downstream C# `switch` consumers. **Re-open trigger:** operator feedback post-landing indicates the 3-state model is ambiguous.
status: done 2026-09-01
archived: 2026-11-23
decision: 2026-09-01 Keep three states — Retain the stable enum until concrete ambiguity justifies a break.
resolution: closed by human decision: Retain the stable enum until concrete ambiguity justifies a break.
decision: 2026-09-01 Keep three states — Retain the stable enum until concrete ambiguity justifies a break.

### DW-216: DataContract/DataMember attributes missing on V1 contracts

origin: migrated from legacy ledger ("Deferred from: code review of 1-3-content-extraction-via-kreuzberg (2026-03-28)"), 2026-09-01
location: n/a
reason: - **DataContract/DataMember attributes missing on V1 contracts** — Systematic gap across all V1 contracts (ExtractionInput, ExtractionResult, MemoryUnit, GraphEdge, etc.). None use DataContract/DataMember/JsonPropertyOrder/JsonConstructor attributes per project-context.md rules. Should be addressed as a batch across all V1 types.
status: done 2026-09-06
archived: 2026-11-23
resolution: closed by human decision: Document System.Text.Json as authoritative.
decision: 2026-09-06 Retain System.Text.Json — Document System.Text.Json as authoritative.

### DW-218: Large byte[] in ExtractionInput persisted to workflow state store

origin: migrated from legacy ledger ("Deferred from: code review of 1-3-content-extraction-via-kreuzberg (2026-03-28)"), 2026-09-01
location: n/a
reason: - **Large byte[] in ExtractionInput persisted to workflow state store** — DAPR Workflow serializes activity inputs to state store. For 1MB files, this means ~1.33MB base64 per workflow instance. Accepted per D13 (MVP payloads ≤1MB). Future work: consider streaming or external storage for larger payloads.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 906f819f

### DW-220: End-to-end embedding flow is not wired into orchestration

origin: migrated from legacy ledger ("Deferred from: code review of 1-4-embedding-generation (2026-03-29)"), 2026-09-01
location: n/a
reason: - **End-to-end embedding flow is not wired into orchestration** — Deferred because orchestration and memory-unit persistence belong to upcoming ingestion workflow work and depend on the final pipeline shape.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs:153-187

### DW-221: Rate-limiting scope conflicts with credential scope

origin: migrated from legacy ledger ("Deferred from: code review of 1-4-embedding-generation (2026-03-29)"), 2026-09-01
location: n/a
reason: - **Rate-limiting scope conflicts with credential scope** — Deferred because Story 1.7 introduces provider configuration and is the right place to decide per-tenant vs per-credential quota enforcement.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs:82-107

### DW-223: Story status requires manual dual-write across tracking files

origin: migrated from legacy ledger ("Deferred from: code review of 1-4-embedding-generation (2026-03-29)"), 2026-09-01
location: n/a
reason: - **Story status requires manual dual-write across tracking files** — The workflow duplicates status in both the story artifact and `sprint-status.yaml`, which is a pre-existing consistency risk whenever one file changes without the other.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tools/check-story-review-readiness.py:803-817

### DW-226: ContentBytes serialized inline in DAPR workflow state

origin: migrated from legacy ledger ("Deferred from: code review of 1-6-ingestion-workflow-orchestration (2026-03-29)"), 2026-09-01
location: n/a
reason: - **ContentBytes serialized inline in DAPR workflow state** — Base64-encoded byte[] in IngestionInput causes replay amplification for large files. Accepted per D13 (MVP payloads <= 1MB). Same issue as Story 1.3 ExtractionInput. Future: external blob storage for content.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 906f819f

### DW-229: CaseId not validated for special characters

origin: migrated from legacy ledger ("Deferred from: adversarial code review of 1-6-ingestion-workflow-orchestration (2026-03-30)"), 2026-09-01
location: n/a
reason: - **CaseId not validated for special characters** — `TenantId` has a strict alphanumeric+hyphen regex via `TenantIdGuard.Validate`, but `CaseId` only checks for null/empty. Not spec-required; CaseId is used as hash field values (not key names or graph names), so the blast radius is limited to potential key scan interference.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Cases/CaseValidator.cs:161-168 enforces a safe CaseId.

### DW-231: InternalsVisibleTo in packable library without strong-name key

origin: migrated from legacy ledger ("Deferred from: code review of 2-7-benchmark-suite-and-thesis-validation (2026-04-12)"), 2026-09-01
location: n/a
reason: - **InternalsVisibleTo in packable library without strong-name key** — `Hexalith.Memories.Redis.csproj` has `IsPackable=true` and `InternalsVisibleTo` for Benchmarks without a strong-name key. Any consumer assembly named `Hexalith.Memories.Benchmarks` could access internals. Pre-existing pattern across the project; low practical risk.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 01b8cad6

### DW-232: FusionEngine non-finite handling asymmetry across axes

origin: migrated from legacy ledger ("Deferred from: code review of 2-7-benchmark-suite-and-thesis-validation (2026-04-12)"), 2026-09-01
location: n/a
reason: - **FusionEngine non-finite handling asymmetry across axes** — Graph axis skips non-finite scores entirely (`continue` in FusionEngine), while syntactic/semantic axes normalize non-finite to 0.0 via ScoreNormalizer. Both paths produce safe results, but the mechanism differs: a document with a NaN graph-only score is excluded from fusion, while a NaN syntactic-only score becomes 0.0 and is included. Defensible design — graph scores bypass normalizer.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 14c19428

### DW-233: Case creation is non-atomic across Redis and FalkorDB

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-create-and-list-cases (2026-04-12)"), 2026-09-01
location: n/a
reason: - **Case creation is non-atomic across Redis and FalkorDB** — `CreateCaseAsync` writes the Redis hash before creating the FalkorDB case node, so a graph failure can leave a Redis-visible phantom case. The story already records this as an accepted MVP gap, so it remains deferred for now.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit c350b7ab

### DW-234: Case creation is non-atomic across Redis and FalkorDB

origin: migrated from legacy ledger ("Deferred from: code review of 3-2-case-status-and-activity.md (2026-04-12)"), 2026-09-01
location: n/a
reason: - **Case creation is non-atomic across Redis and FalkorDB** — `CreateCaseAsync` still writes the Redis hash before creating the FalkorDB case node, so a graph failure can leave a Redis-visible phantom case. This remains a pre-existing MVP gap from Story 3.1 rather than a regression introduced by Story 3.2.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit c350b7ab

### DW-235: Case deletion (Story 3.5) must cascade-delete `{tenantId}:case:{caseId}:members` key

origin: migrated from legacy ledger ("Deferred from: 3-3-case-member-management (2026-04-12)"), 2026-09-01
location: n/a
reason: - **Case deletion (Story 3.5) must cascade-delete `{tenantId}:case:{caseId}:members` key** — Story 3.3 introduces a `:members` Redis Hash key per case for member storage. When Story 3.5 implements case deletion, it must also delete this key alongside the case hash and `:activity` stream to avoid orphaned data.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Activities/Cases/DeleteCaseProjectionActivity.cs:46-47

### DW-238: Story 3.6 must extend `DeleteMemoryUnitAsync` for annotation cascade

origin: migrated from legacy ledger ("Deferred from: 3-5-memory-unit-deletion-and-case-deletion (2026-04-12)"), 2026-09-01
location: n/a
reason: - **Story 3.6 must extend `DeleteMemoryUnitAsync` for annotation cascade** — Story 3.5's `DETACH DELETE` removes `annotates` edges but leaves connected annotation MU nodes intact. When Story 3.6 implements annotations, `DeleteMemoryUnitAsync` must first traverse outgoing `annotates` edges, recursively delete annotation MUs, then delete the target MU.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Activities/Cases/DeleteMemoryUnitProjectionActivity.cs:31-33

### DW-241: No input validation on caseId format before Redis key construction

origin: migrated from legacy ledger ("Deferred from: code review of 3-4-case-scoped-and-cross-case-search (2026-04-12)"), 2026-09-01
location: n/a
reason: - **No input validation on caseId format before Redis key construction** — `caseId` undergoes no format validation (unlike `tenantId` which has `TenantIdGuard`). A caseId containing `:` is used directly in Redis key patterns. Defense-in-depth gap, though read-only lookups limit blast radius. [Program.cs:472]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Cases/CaseValidator.cs:161

### DW-243: Keep actor-proxy fallback for tenant summaries instead of forcing the Task 1.6 state-store bypass

origin: migrated from legacy ledger ("Deferred from: code review of 5-5-tenant-configuration-and-listing (2026-04-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Program.cs:1829
reason: - **Keep actor-proxy fallback for tenant summaries instead of forcing the Task 1.6 state-store bypass** — Deferred by review decision. Reason: state-store key format is not empirically verified yet, so the actor fallback is the safer MVP path for now. [src/Hexalith.Memories.Server/Program.cs:1829]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Endpoints/TenantEndpointHandlers.cs:76

### DW-245: Per-run Docker named volumes are never torn down

origin: migrated from legacy ledger ("Deferred from: code review of 6-4-pipeline-state-persistence-and-zero-data-loss (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs:175-181
reason: - **Per-run Docker named volumes are never torn down** — Fixture generates `hexalith-memories-it-<guid>` volumes for test isolation but nothing cleans them up. CI hosts accumulate disk usage over time. [src/Hexalith.Memories.AppHost/Program.cs:175-181]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs:1292

### DW-252: `IOutputFormatter<T>.Write` signature has no `CancellationToken`

origin: migrated from legacy ledger ("Deferred from: code review of 7-2-output-formats-and-explain-display (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Output/IOutputFormatter.cs
reason: - **`IOutputFormatter<T>.Write` signature has no `CancellationToken`** — Broken downstream pipe (`memories … | head -1` on a large body) surfaces as "Unexpected error contacting Memories Server" rather than a clean broken-pipe exit; Ctrl+C during a synchronous write has no effect. Signature change is architectural and out-of-scope for 7.2. [src/Hexalith.Memories.Cli/Output/IOutputFormatter.cs]
status: done 2026-09-01
archived: 2026-11-23
decision: 2026-09-01 Retain bounded sync writes — The bounded payloads do not justify broad API churn.
resolution: closed by human decision: The bounded payloads do not justify broad API churn.
decision: 2026-09-01 Retain bounded sync writes — The bounded payloads do not justify broad API churn.

### DW-256: `IngestAsync` returns `Task<string>` (workflow id) not `Task<MemoryUnit>` and takes `byte[]` + `contentType` + `ingestedBy`

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:401
reason: - **`IngestAsync` returns `Task<string>` (workflow id) not `Task<MemoryUnit>` and takes `byte[]` + `contentType` + `ingestedBy`** — spec line 168 allowed "or equivalent — grep first" flexibility, but the signature divergence cascades into validation step's inability to match by `MemoryUnitId`. To be reconsidered during Group 2 (MemoriesClient) review of this story. [src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:401]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit c4af9b0c

### DW-262: `CreateCaseAsync` exceeds spec-authorized HXL001 surface (Story 7.4 TL;DR items 4-5)

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs:285-289, src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:341
reason: - **`CreateCaseAsync` exceeds spec-authorized HXL001 surface (Story 7.4 TL;DR items 4-5)** — docs/dev/experimental-apis.md already lists all three HXL001 methods; the story spec should be amended (TL;DR item 5) to acknowledge `CreateCaseAsync`. Alternative: remove `CreateCaseAsync` and rely on server-side auto-create (requires server support). [src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs:285-289, src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:341]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/dev/experimental-apis.md:7

### DW-264: `CreateTenantAsync` returns `Task<string>` and `IngestAsync` returns `Task<string>`, diverging from spec TL;DR items 4 and 5

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation — Group 2 (MemoriesClient) (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:267, src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:451
reason: - **`CreateTenantAsync` returns `Task<string>` and `IngestAsync` returns `Task<string>`, diverging from spec TL;DR items 4 and 5** (which called for `Task<TenantSummary>` and `Task<MemoryUnit>`). Both server endpoints are 202 Accepted fire-and-forget, so returning the workflow instance id is the honest contract; the spec signatures were drafted before the server surface was verified. Amend spec TL;DR items 4-5 to match and document the polling pattern (`CreateTenantAsync` → poll `GetTenantAsync` until `TenantStatus.Active`; `IngestAsync` → poll via the workflow id route) in the next spec touch. [src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:267, src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:451]
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:260

### DW-269: Review findings from the planning validation (Review Findings block in the story file)

origin: migrated from legacy ledger ("Deferred from: 9-1-event-auto-discovery-and-dapr-pub-sub-subscription (2026-04-22)"), 2026-09-01
location: n/a
reason: - **Review findings from the planning validation (Review Findings block in the story file)** — Several \[Review\]\[Patch\] entries in the story's Review Findings section surfaced during planning iteration and were folded into Tasks 1-4 during implementation (controller `[Topic]` binding, EventStore package boundary with Server adapters, typed router outcomes, compensated hybrid dedup, response DTO with `instanceId` contract, configurable `PubSubName`, canonical middleware order, queryable subject metadata, severity-correct 9100-9129 log bank). Any remaining bullets that did not turn into task-level checkboxes are documentation refinements (e.g. AC #17 wording), not code-level deferrals, and can be cleaned up in a follow-up story pass. Touching the Review Findings block would violate the dev-story "only modify the story file in permitted areas" rule.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/9-1-eventstoredb-integration-tests.md:274 records all planning findings as dispositioned.

### DW-282: Integration tests for `NaturalLanguageSemanticSearchService`.

origin: migrated from legacy ledger ("Deferred from: 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Integration tests for `NaturalLanguageSemanticSearchService`.** The library class ships without being wired into `HybridSearchService` (AC #7 — staged rollout). Follow-up story wires it in behind an opt-in `axis=naturalLanguage` query parameter and adds end-to-end search tests.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs:59

### DW-283: Workflow-version metadata threading for replay-safety startup gate (AC #11 / Task 5.9).

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Workflow-version metadata threading for replay-safety startup gate (AC #11 / Task 5.9).** `Dapr.Workflow.WorkflowState` (SDK 1.17.6) does not expose a code-version field per active instance, so `ShouldCountWorkflow` falls back to "any in-flight IngestionWorkflow." Clean same-version redeploys wait for the drain window (up to 5 min). Follow-up: (a) investigate SDK surface across Dapr 1.18+ for a workflow-version metadata hook, (b) if unavailable, thread a `"workflowCodeVersion"` tag through `IngestionInput` and persist to workflow state so the gate can compare against `Assembly.GetEntryAssembly().GetName().Version`. AC #11 updated 2026-04-24 to document the relaxation.
status: done 2026-09-06
archived: 2026-11-23
resolution: closed by human decision: Keep the any-active-workflow gate.
decision: 2026-09-06 Retain current guard — Keep the any-active-workflow gate.

### DW-290: Task 7.1 reflection test

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Task 7.1 reflection test** — `GraphQueryBuilderTests.AllCallers_PassStubCreatedAt` (reflection-based enumeration of `BuildMergeStubNode` callers asserting 2-arg form). Tied to the patch-level deprecation of the 1-arg overload.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/Graph/GraphQueryBuilderTests.cs:242

### DW-299: S6-F6. Move `MetadataField = typeof(WorkflowState).GetField(...)` from static cctor to `Lazy<FieldInfo?>` with try/catch + 9173 emission.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F6. Move `MetadataField = typeof(WorkflowState).GetField(...)` from static cctor to `Lazy<FieldInfo?>` with try/catch + 9173 emission.** A missing/version-mismatched `Dapr.Workflow` assembly currently throws `TypeInitializationException` on first hosted-service invocation, bypassing the 9173 path entirely. Follow-up: lazy + structured log.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/HostedServices/WorkflowReplaySafetyHostedService.cs:216

### DW-302: S6-F9. Add `BatchSize=1` accumulator test for the notes/discrepancies routing across batch boundaries.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F9. Add `BatchSize=1` accumulator test for the notes/discrepancies routing across batch boundaries.** The current `[10_001]` test always bumps batches in chunks of 64 (default); a `BatchSize=2` mixed-result test would catch carry-over off-by-one.
status: done 2026-11-23
archived: 2026-11-23
resolution: The mixed-result workflow test requests batch size one and verifies the exact order, totals, and completion of three batches at the supported minimum of ten. See [consistency reporting verification](spec-five-deferred-consistency-reporting.md).

### DW-303: S6-FA. Operator-runbook PR — 9173 multi-reason documentation + Notes-split documentation in `docs/dev/consistency.md`.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: docs/dev/consistency.md
reason: - **S6-FA. Operator-runbook PR — 9173 multi-reason documentation + Notes-split documentation in `docs/dev/consistency.md`.** Resolves S6-D4 (9173 EventId now overloaded with `workflow-name-reflection-null` / `sidecar-query-timeout` / `sidecar-query-exception` / `metadata-field-missing`) and S6-P15 (consistency.md still describes Discrepancies as the all-encompassing list, missing the Notes split + independent-cap behavior). One docs PR covers both: enumerate the four 9173 reasons + per-reason triage steps; update the consistency.md "Discrepancies" section to describe the structural split and the new EventId 8210 NotesListTruncated.
status: done 2026-11-23
archived: 2026-11-23
resolution: The consistency runbook documents both independent caps, per-list counts and log recovery, plus event 9173 triage for current and older hosts. See [consistency reporting verification](spec-five-deferred-consistency-reporting.md).

### DW-304: S6-FB. Extend `LogDiscrepancyDetected` (EventId 8201) with an `EntryKind` parameter (Discrepancy | Note) so operators consuming the spec-documented truncation-fallback log can disambiguate Note entries from Discrepancy entries.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-FB. Extend `LogDiscrepancyDetected` (EventId 8201) with an `EntryKind` parameter (Discrepancy | Note) so operators consuming the spec-documented truncation-fallback log can disambiguate Note entries from Discrepancy entries.** Currently the `{Recommendation}` field is overloaded with `ConsistencyNoteKind` strings (e.g., `Recommendation NaturalLanguageEmbeddingMissing`) for note-only entries. This is a wire-shape change for log consumers; should land alongside S6-FA so the operator runbook can be updated atomically.
status: done 2026-11-23
archived: 2026-11-23
resolution: Verification event 8201 includes a structured EntryKind of Note or Discrepancy alongside the existing Recommendation field. The workflow test inspects captured structured fields. See [consistency reporting verification](spec-five-deferred-consistency-reporting.md).

### DW-305: S6-FC. Add `ConsistencyVerificationResult_RoundTripsThroughMemoriesJsonContext` test asserting `Notes`, `NoteCount`, `TotalNoteCount` round-trip via the source-gen path.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: tests/Hexalith.Memories.Contracts.Tests/V1/ConsistencyContractSerializationTests.cs
reason: - **S6-FC. Add `ConsistencyVerificationResult_RoundTripsThroughMemoriesJsonContext` test asserting `Notes`, `NoteCount`, `TotalNoteCount` round-trip via the source-gen path.** Existing CLI JSON round-trip already exercises these properties end-to-end; the standalone source-gen contract test is helpful but not blocking. Track in `tests/Hexalith.Memories.Contracts.Tests/V1/ConsistencyContractSerializationTests.cs`.
status: done 2026-11-23
archived: 2026-11-23
resolution: ConsistencyVerificationResult_RoundTripsThroughMemoriesJsonContext checks the generated resolver, wire fields and deserialized note records with distinct retained and total counts. See [consistency reporting verification](spec-five-deferred-consistency-reporting.md).

### DW-306: S6-FD. Add `TryGetWorkflowName` end-to-end test that constructs a real `Dapr.Workflow.WorkflowState` (or a credible test double) and exercises both the happy path AND the `MetadataField is null` short-circuit.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-FD. Add `TryGetWorkflowName` end-to-end test that constructs a real `Dapr.Workflow.WorkflowState` (or a credible test double) and exercises both the happy path AND the `MetadataField is null` short-circuit.** Constructing `WorkflowState` requires test-double scaffolding the SDK does not document; gated on Story 9.x integration-test infrastructure.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/HostedServices/WorkflowReplaySafetyHostedService.cs:216

### DW-308: S6-FF. Strengthen the CLI table-formatter tests with `Shouldly.Case.Sensitive` + numeric-value assertions for the `notes`/`discrepancies` columns.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-FF. Strengthen the CLI table-formatter tests with `Shouldly.Case.Sensitive` + numeric-value assertions for the `notes`/`discrepancies` columns.** Existing tests pass against the corrected D6 column semantic; this is a test-quality follow-up. <!-- End of deferred items -->
status: done 2026-11-23
archived: 2026-11-23
resolution: The CLI command test checks case-sensitive column names and their numeric contents with each list independently truncated. See [consistency reporting verification](spec-five-deferred-consistency-reporting.md).

### DW-309: W1 [resolved in 14.2]. SHA-pin actions in `release.yml`.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: actions/*
reason: - **W1 [resolved in 14.2]. SHA-pin actions in `release.yml`.** All five third-party `actions/*` references in `.github/workflows/release.yml` are now pinned to a 40-char commit SHA with a trailing `# v<x.y.z>` comment for review context. `CiTestInventoryTests.ReleaseWorkflow_ThirdPartyActions_ArePinnedToCommitSha` enforces the SHA shape so a future bump back to a floating tag fails the test.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-310: W2 [resolved in 14.2]. `validate-release-packages.ps1` doesn't enforce non-Packable inventory completeness.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: src/**/*.csproj
reason: - **W2 [resolved in 14.2]. `validate-release-packages.ps1` doesn't enforce non-Packable inventory completeness.** The validator now iterates every `src/**/*.csproj`, requires an explicit `<IsPackable>true|false</IsPackable>` declaration, and asserts every project is in exactly one of `packages` or `nonPackableProjects`. Coverage in `tests/tooling/release_packages/release_packages_test.py` exercises missing/unexpected/duplicate inventory entries and missing/blank/unsupported `IsPackable` values.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-314: W6. `submodules: recursive` cannot fetch private submodules without PAT.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: .github/workflows/ci.yml:30,52,84
reason: - **W6. `submodules: recursive` cannot fetch private submodules without PAT.** `Hexalith.Commons` and `Hexalith.EventStore` are public today; revisit if either becomes private. (`.github/workflows/ci.yml:30,52,84`; `release.yml:24`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: .github/workflows/ci.yml:43

### DW-318: W12 [resolved in 14.2]. `tools/release-packages.json` has no `$schema` reference.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/release-packages.json
reason: - **W12 [resolved in 14.2]. `tools/release-packages.json` has no `$schema` reference.** New `tools/release-packages.schema.json` now defines required keys, `additionalProperties: false`, and `pattern`/`minItems` constraints. The inventory references the schema via `$schema` and `validate-release-packages.ps1` invokes `Test-Json -SchemaFile` before any structural use, so misspellings such as `packageID`, `projectPath`, or `nonPackableProject` fail loudly before pack/publish scripts run.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-319: W13. `Cli/README.md` pre-announces the global tool before first publish on nuget.org.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: Cli/README.md
reason: - **W13. `Cli/README.md` pre-announces the global tool before first publish on nuget.org.** Either ship the tool first, or document `--prerelease` until 1.0.0 lands. (`src/Hexalith.Memories.Cli/README.md:7-9`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/dev/release-runbook.md:280

### DW-320: W14. CI workflow `fetch-depth: 0` not set on PR checkout.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: .github/workflows/ci.yml:28-30
reason: - **W14. CI workflow `fetch-depth: 0` not set on PR checkout.** commitlint isn't run in CI yet (only locally per CONTRIBUTING); add when CI adopts commit validation. (`.github/workflows/ci.yml:28-30`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: .github/workflows/ci.yml:43

### DW-321: W15 [resolved in 14.2]. `validate-release-packages.ps1 -Version` regex not enforced inside the script.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tests/tooling/release_packages/
reason: - **W15 [resolved in 14.2]. `validate-release-packages.ps1 -Version` regex not enforced inside the script.** `ConvertTo-NormalizedNuGetVersion` strips `+...` build metadata before equality compare, emits a `Note:` diagnostic naming both the original and NuGet-normalized form, and threads the normalized value through both the per-package version assertion and the internal cross-package dependency-version assertion. Coverage: `test_version_with_build_metadata_normalizes_with_clear_message` in `tests/tooling/release_packages/`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-325: W19 [resolved in 14.2]. `concurrency: cancel-in-progress: false` enables stuck-release deadlock with `--skip-duplicate` self-heal.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/publish-nuget.ps1 --skip-duplicate
reason: - **W19 [resolved in 14.2]. `concurrency: cancel-in-progress: false` enables stuck-release deadlock with `--skip-duplicate` self-heal.** Story 14.2 keeps `cancel-in-progress: false` deliberately because cancelling a release mid-publish would convert a recoverable partial-publish into an indeterminate half-state — `tools/publish-nuget.ps1 --skip-duplicate` rerun-and-self-heal recovery requires that the in-flight release runs to completion. The 30-minute job timeout and the partial-publish issue alert (S11-FD) bound the worst-case stuck-release window. `CiTestInventoryTests.ReleaseWorkflow_Concurrency_PreservesPartialPublishSelfHeal` enforces the policy so a future flag flip lands with an explicit recovery model rather than a silent edit.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-332: S11-FC. Pre-flight stale-tag detection on release.yml (review patch P16).

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: n/a
reason: - **S11-FC. Pre-flight stale-tag detection on release.yml (review patch P16).** `tagFormat: "v${version}"` collides with stale tags from manual or aborted releases. Currently the natural `git push tag` failure is the gate. Adding a structured pre-flight requires running `npx semantic-release --dry-run` to compute `nextRelease.version` (wasteful on every release) or carrying our own version-computation logic. Story 14.2 reassessed and chose to carry forward — neither preflight option meets the cost/benefit bar without an observed collision. Re-open trigger: first stale-tag-collision incident on `main`, migration from another release tool that left tags behind, or a release-time decision that the dry-run cost is acceptable. Defer-by: 2026-08-04 (re-evaluate at the next release-pipeline hardening pass if no triggering incident occurs).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 3445e66b

### DW-333: S11-FD [resolved in 14.2]. Partial-publish alerting on the release pipeline (review decision D4).

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/publish-nuget.ps1
reason: - **S11-FD [resolved in 14.2]. Partial-publish alerting on the release pipeline (review decision D4).** Story 14.2 audited the existing path and confirmed it satisfies the spec: `tools/publish-nuget.ps1` writes a structured `publish-summary.json` (pushed/failed/notAttempted), emits a `PARTIAL PUBLISH - manual reconciliation required` GitHub Actions error annotation, and appends a Markdown step summary; `.github/workflows/release.yml` invokes `tools/create-partial-publish-issue.ps1` on workflow failure; the helper opens or comments on a `PARTIAL PUBLISH <version>` GitHub Issue with the run URL, status, package lists, and runbook reference. Coverage in `tests/tooling/publish_nuget/publish_nuget_test.py` exercises success, all-fail (`publish-failed`), middle-package-fail (`partial-publish`), pre-push validation failure, issue creation, issue commenting on rerun, and helper skip on `publish-failed` status. Operator recovery is explicit in `docs/dev/release-runbook.md` Failure And Recovery Notes (HTTP 409 vs non-409 distinction, rerun-and-self-heal contract).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-334: 12.1-RV1 [resolved in 14.2]. Add SHA-256 / checksum evidence to release-runbook package table.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.1 (2026-04-30)"), 2026-09-01
location: docs/dev/release-runbook.md
reason: - **12.1-RV1 [resolved in 14.2]. Add SHA-256 / checksum evidence to release-runbook package table.** `docs/dev/release-runbook.md` now ships a `Per-Release Package Audit Evidence` subsection that requires SHA-256 capture for every future release alongside the Package Evidence table, with deterministic Windows pwsh (`Get-FileHash -Algorithm SHA256`) and Linux (`sha256sum`) commands and explicit equivalents (`dotnet nuget verify --all`, `nuget verify -Signatures`) for signature-based provenance. The historical `v1.2.0` block remains as-is because the source CI artifacts are no longer available locally; the requirement applies to releases after Story 14.2.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-335: 12.1-RV2 [resolved in 14.2]. Pin "semantic-release-bot" display name to a concrete GitHub App / user identity.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.1 (2026-04-30)"), 2026-09-01
location: docs/dev/release-runbook.md
reason: - **12.1-RV2 [resolved in 14.2]. Pin "semantic-release-bot" display name to a concrete GitHub App / user identity.** `docs/dev/release-runbook.md` adds a `Release Identity And Forensic Anchors` section that pins the GitHub Actions GitHub App (App ID `41898282`, posts as `github-actions[bot]`) as the canonical token identity for tag, GitHub Release, and package-asset writes; lists the four anchors reviewers should capture per release (Actions run URL, tag commit SHA + tagger identity, Release "Created by", trigger event); and treats anything else as a forensic red flag.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-336: 12.1-RV3. Document edge case where PR-merge commit body contains `[skip ci]` substring.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.1 (2026-04-30)"), 2026-09-01
location: .github/workflows/release.yml:18
reason: - **12.1-RV3. Document edge case where PR-merge commit body contains `[skip ci]` substring.** `release.yml`'s skip-CI guard checks `head_commit.message` for the substring. A merge commit whose squash body legitimately contains `[skip ci]` (quoting another commit, copying changelog text) would silently suppress the release. Branch protection now blocks direct pushes, so the only producer of merge commits is PRs. Re-open trigger: first observed silently-skipped release. (`.github/workflows/release.yml:18`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 3445e66b

### DW-337: 12.1-RV4. Verify `package-lock.json` is tracked in git.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.1 (2026-04-30)"), 2026-09-01
location: n/a
reason: - **12.1-RV4. Verify `package-lock.json` is tracked in git.** Sprint-status comment dated 2026-04-26 (Epic 11 closeout, P1) flagged the file as in working tree but untracked. `v1.2.0` shipped successfully on 2026-04-30, which implies `npm ci` worked, but neither this story's runbook nor the Dev Agent Record confirms `package-lock.json` is committed. Re-open trigger: first `npm ci` failure on a fresh clone, or sweep of Epic 11 leftover P-items. (`package-lock.json`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: package-lock.json:1

### DW-338: 12.1-RV5. Add `CONTRIBUTING.md` cross-link to the new release runbook.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.1 (2026-04-30)"), 2026-09-01
location: n/a
reason: - **12.1-RV5. Add `CONTRIBUTING.md` cross-link to the new release runbook.** File Scope explicitly permits an `UPDATE only for a cross-link to the runbook`; spec intent treats the runbook as the new operational source of truth. Adds discoverability without scope creep into Story 12.2. (`CONTRIBUTING.md`)
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: CONTRIBUTING.md:541

### DW-339: 12.1-RV6 [resolved in 12.1].

origin: migrated from legacy ledger ("Deferred from: code review of story-12.1 (2026-04-30)"), 2026-09-01
location: n/a
reason: - **12.1-RV6 [resolved in 12.1].** Cross-reference of S11-FA / Story 12.6 from release runbook recovery notes was applied as a patch during the 12.1 code-review pass instead of being deferred. Operator-context only; the resolution of S11-FA itself remains tracked under S11-FA and Story 12.6.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-340: 12.4-RV1 [resolved in 14.1]. CI shallow `git fetch ... || true` swallows ALL fetch failures.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: .github/workflows/ci.yml:37
reason: - **12.4-RV1 [resolved in 14.1]. CI shallow `git fetch ... || true` swallows ALL fetch failures.** `.github/workflows/ci.yml:37` masks auth/network/repository-rename errors and silently degrades the story-scope diff to `git diff-tree -r HEAD` (every file in HEAD). Drop `|| true` so fetch failures are loud. Out of Story 12.4 file scope; should land in a CI-hardening story.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-341: 12.4-RV2 [resolved in 14.1]. CI uses 3-dot `git diff origin/main..."$head_sha"` with `--depth=1` shallow fetch.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: .github/workflows/ci.yml:39
reason: - **12.4-RV2 [resolved in 14.1]. CI uses 3-dot `git diff origin/main..."$head_sha"` with `--depth=1` shallow fetch.** `.github/workflows/ci.yml:39` — `A...B` requires a reachable merge-base, which depth=1 cannot guarantee. Either fetch enough history (`--depth=50` or `--unshallow`) or switch to 2-dot semantics. Out of Story 12.4 file scope.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-342: 12.4-RV3 [resolved in 14.1]. CI force-push fallback no-ops on first push to `main` itself.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: .github/workflows/ci.yml:36-46
reason: - **12.4-RV3 [resolved in 14.1]. CI force-push fallback no-ops on first push to `main` itself.** `.github/workflows/ci.yml:36-46` — when `origin/main` after fetch equals `head_sha`, `git diff` returns empty and the validator silently passes. A direct push to main bypasses story-scope checks entirely. Branch protection should normally prevent this, but the workflow should fail loudly when the diff is empty under push-to-main.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-343: 12.4-RV4 [resolved in 14.1]. CI `BRANCH_NAME` heredoc uses fixed sentinel `__STORY_SCOPE_EOF__`.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: .github/workflows/ci.yml:51-55
reason: - **12.4-RV4 [resolved in 14.1]. CI `BRANCH_NAME` heredoc uses fixed sentinel `__STORY_SCOPE_EOF__`.** `.github/workflows/ci.yml:51-55` — predictable delimiter that a hostile branch name could contain. Defense-in-depth; replace with a randomized sentinel.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-344: 12.4-RV5 [resolved in 14.1]. CI propagates empty / blank `branch_name` with unhelpful diagnostic.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: .github/workflows/ci.yml:23-27
reason: - **12.4-RV5 [resolved in 14.1]. CI propagates empty / blank `branch_name` with unhelpful diagnostic.** `.github/workflows/ci.yml:23-27` — when both `PR_HEAD_REF` and `GITHUB_REF_NAME` are empty, downstream errors blame "no story key" instead of identifying the missing env. Hard-fail at the env-binding step.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-345: 12.4-RV6 [resolved in 14.5]. `baselineRelated` and `HasReleaseFilter` rely on substring heuristics over author-controlled prose.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:189-202
reason: - **12.4-RV6 [resolved in 14.5]. `baselineRelated` and `HasReleaseFilter` rely on substring heuristics over author-controlled prose.** `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:189-202` — tokens `baseline`, `test-release.ps1`, `release lane` drive classification. Schema-strengthen the deferred-work entry format (e.g., a `Filter:` line per entry) and parse structure rather than prose. Follow-up to the patches landed in this review pass.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-346: 12.4-RV7 [resolved in 14.1]. `--story-key` value with multiple keys silently picks the first match.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:170-178
reason: - **12.4-RV7 [resolved in 14.1]. `--story-key` value with multiple keys silently picks the first match.** `tools/check-story-file-scope.py:170-178` — inconsistent with trailer multi-key rejection. Story 12.3 territory; reject loudly to mirror trailer behavior.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-347: 12.4-RV8 [resolved in 14.1]. Branch name with multiple keys silently picks the first match.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:183-185
reason: - **12.4-RV8 [resolved in 14.1]. Branch name with multiple keys silently picks the first match.** `tools/check-story-file-scope.py:183-185` — same asymmetry as 12.4-RV7. Story 12.3 territory.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-348: 12.4-RV9 [resolved in 14.1]. `STORY_KEY_PATTERN` lacks unit assertions for boundary cases.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:13-16
reason: - **12.4-RV9 [resolved in 14.1]. `STORY_KEY_PATTERN` lacks unit assertions for boundary cases.** `tools/check-story-file-scope.py:13-16` — single-letter third segment, trailing-hyphen rejection are not directly tested. Story 12.3 territory.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-351: 12.4-RV12 [resolved in 14.1]. Code-fence toggle mis-parses fences of length > 3 with nested 3-backtick content.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:20,222-228
reason: - **12.4-RV12 [resolved in 14.1]. Code-fence toggle mis-parses fences of length > 3 with nested 3-backtick content.** `tools/check-story-file-scope.py:20,222-228` — Markdown's nested-fence form is supported by parsers but breaks the toggle. Story 12.3 territory.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-352: 12.4-RV13 [resolved in 14.1]. `ALLOWED_LABELS` trailing-`:` heuristic truncates allow-list on legitimate trailing-colon prose.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:243-247
reason: - **12.4-RV13 [resolved in 14.1]. `ALLOWED_LABELS` trailing-`:` heuristic truncates allow-list on legitimate trailing-colon prose.** `tools/check-story-file-scope.py:243-247` — only known section markers should terminate the allow-list. Story 12.3 territory.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-353: 12.4-RV14 [resolved in 14.1]. `git interpret-trailers` not on PATH crashes the validator with raw `FileNotFoundError`.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:133-141
reason: - **12.4-RV14 [resolved in 14.1]. `git interpret-trailers` not on PATH crashes the validator with raw `FileNotFoundError`.** `tools/check-story-file-scope.py:133-141` — emit a clean `ValidationError` with actionable message. Story 12.3 territory.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-354: 12.4-RV15 [resolved in 14.1]. `section_block` test helper trims blank lines as section terminators.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tests/tooling/story_scope/story_scope_validator_test.py:1108-1120
reason: - **12.4-RV15 [resolved in 14.1]. `section_block` test helper trims blank lines as section terminators.** `tests/tooling/story_scope/story_scope_validator_test.py:1108-1120` — could mask future validator regressions where Out-of-scope sections gain a blank-line continuation. Test-helper hardening.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-355: 12.4-RV16 [resolved in 14.1]. `test_branch_and_trailer_agreement_passes` lacks `assertNotIn("Conflicting", ...)` negative assertion.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tests/tooling/story_scope/story_scope_validator_test.py:1196-1199
reason: - **12.4-RV16 [resolved in 14.1]. `test_branch_and_trailer_agreement_passes` lacks `assertNotIn("Conflicting", ...)` negative assertion.** `tests/tooling/story_scope/story_scope_validator_test.py:1196-1199` — passes today but would silently co-exist with a future conflict-detection regression that exits 0. Test hardening.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-356: 12.4-RV17 [resolved in 14.1]. `test_unparseable_explicit_story_key_fails_closed` couples to stdout sink.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tests/tooling/story_scope/story_scope_validator_test.py:1324-1334
reason: - **12.4-RV17 [resolved in 14.1]. `test_unparseable_explicit_story_key_fails_closed` couples to stdout sink.** `tests/tooling/story_scope/story_scope_validator_test.py:1324-1334` — `assertIn` only checks stdout; if the error path moves to stderr, the test silently breaks. Test hardening.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-357: 12.4-RV18 [resolved in 14.1]. Fixture-based scope tests do not assert which story file was loaded.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tests/tooling/story_scope/story_scope_validator_test.py:1426-1456
reason: - **12.4-RV18 [resolved in 14.1]. Fixture-based scope tests do not assert which story file was loaded.** `tests/tooling/story_scope/story_scope_validator_test.py:1426-1456` — a future loader-precedence bug could silently load a different file. Test hardening.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-358: 12.4-RV19 [resolved in 14.5]. `DeferredKeyRegex` format brittleness — uppercase `S11-F[A-Z0-9]+\.` with literal trailing dot only.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:1041
reason: - **12.4-RV19 [resolved in 14.5]. `DeferredKeyRegex` format brittleness — uppercase `S11-F[A-Z0-9]+\.` with literal trailing dot only.** `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:1041` — em-dash, colon, or lowercase variants are silently ignored. Today all S11-F* entries use the literal-period format, so future-resilience only. Re-open trigger: first deferred-work format change.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-360: 12.4-RV1: closed. `.github/workflows/ci.yml` no longer wraps `git fetch ... origin main` with

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: .github/workflows/ci.yml
reason: - **12.4-RV1 — closed.** `.github/workflows/ci.yml` no longer wraps `git fetch ... origin main` with `|| true` and no longer falls back to `git diff-tree -r HEAD`. Fetch failures exit 1 with a `::error::story-file-scope:` diagnostic that names the failed operation.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-361: 12.4-RV2: closed. The push-fallback path now resolves an explicit `base_sha=$(git rev-parse

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: actions/checkout@v6
reason: - **12.4-RV2 — closed.** The push-fallback path now resolves an explicit `base_sha=$(git rev-parse origin/main)` and runs a 2-dot `git diff --name-only "$base_sha" "$head_sha"`, on top of `actions/checkout@v6`'s `fetch-depth: 0` clone. No more 3-dot reachability against shallow history.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-362: 12.4-RV3: closed. When `origin/main` resolves to the same commit as `head_sha`, the job

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: origin/main
reason: - **12.4-RV3 — closed.** When `origin/main` resolves to the same commit as `head_sha`, the job exits 1 with a direct-push / empty-diff diagnostic instead of silently passing file-scope validation.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-363: 12.4-RV4: closed. `BRANCH_NAME` heredoc delimiter is randomized per run as

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV4 — closed.** `BRANCH_NAME` heredoc delimiter is randomized per run as `STORY_SCOPE_EOF_$(date +%s%N)_${$}_${RANDOM}_${RANDOM}` so a hostile branch name cannot collide with the closer.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-364: 12.4-RV5: closed. Empty `branch_name` (and empty `head_sha` / `base_sha`) hard-fails the

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV5 — closed.** Empty `branch_name` (and empty `head_sha` / `base_sha`) hard-fails the job at the env-binding step with a diagnostic that names the missing variable; "no story key resolved" no longer hides a missing-env case.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-365: 12.4-RV7: closed. `--story-key` rejects values containing more than one story key and lists

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV7 — closed.** `--story-key` rejects values containing more than one story key and lists every detected key. Test: `test_multiple_keys_in_explicit_story_key_value_fails_with_all_keys_reported`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-366: 12.4-RV8: closed. Branch-name parsing rejects branches whose value contains more than one

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: \w-
reason: - **12.4-RV8 — closed.** Branch-name parsing rejects branches whose value contains more than one distinct story key (separated by a non-`[\w-]` character such as `/`) and lists every detected key. Test: `test_multiple_keys_in_branch_name_fails_with_all_keys_reported`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-367: 12.4-RV9: closed. Added `STORY_KEY_PATTERN` boundary tests for trailing-hyphen rejection,

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV9 — closed.** Added `STORY_KEY_PATTERN` boundary tests for trailing-hyphen rejection, uppercase normalization, and single-letter title segment.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-368: 12.4-RV12: closed. `parse_allowed_scope` tracks the open fence's marker character and

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV12 — closed.** `parse_allowed_scope` tracks the open fence's marker character and length so fences longer than three backticks containing nested 3-backtick fences (and tilde fences containing nested backtick fences) both parse correctly. Tests: `test_parser_handles_fences_longer_than_three_backticks`, `test_parser_handles_tilde_fence_with_nested_backtick_fence`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-369: 12.4-RV13: closed. Allow-list collection terminates only on known section labels

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: Read/verify only:
reason: - **12.4-RV13 — closed.** Allow-list collection terminates only on known section labels (`Read/verify only:`, `Forbidden by default:`, including their `**bold:**` variants) or `## ` headings; bullets whose rationale ends with `:` are no longer dropped. Tests: `test_parser_does_not_terminate_on_bullet_with_trailing_colon_rationale`, `test_parser_terminates_on_known_section_label_only`, `test_parser_does_not_terminate_on_unrecognized_prose_with_trailing_colon`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-370: 12.4-RV14: closed. `subprocess.run(["git", ...])` calls in `parse_trailers` and `run_git`

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV14 — closed.** `subprocess.run(["git", ...])` calls in `parse_trailers` and `run_git` catch `FileNotFoundError` and raise a clean `ValidationError` naming `git interpret-trailers` with an install / `PATH` hint. No Python traceback reaches contributors. Test: `test_missing_git_interpret_trailers_reports_clean_validation_error`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-371: 12.4-RV15: closed. `section_block` helper no longer terminates on blank lines; only

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV15 — closed.** `section_block` helper no longer terminates on blank lines; only non-blank, non-bullet lines end a section.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-372: 12.4-RV16: closed. `test_branch_and_trailer_agreement_passes` asserts the diagnostic does

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV16 — closed.** `test_branch_and_trailer_agreement_passes` asserts the diagnostic does NOT contain `Conflicting story keys`, so a future regression that exits 0 while emitting the conflict diagnostic cannot silently co-exist with the test.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-373: 12.4-RV17: closed. `test_unparseable_explicit_story_key_fails_closed` matches against

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV17 — closed.** `test_unparseable_explicit_story_key_fails_closed` matches against combined stdout + stderr via the `stdio()` helper, so the test does not break silently if the error path moves between sinks.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-374: 12.4-RV18: closed. `test_fixture_test_reports_loaded_story_artifact_path` pins the full

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV18 — closed.** `test_fixture_test_reports_loaded_story_artifact_path` pins the full `Story artifact:` line under the fixture artifacts root, so a future loader-precedence bug that loads a different file fails loudly.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-375: 12.3-RV15: closed. Multi-block `Allowed files for this story:` parsing is now exercised by

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.3-RV15 — closed.** Multi-block `Allowed files for this story:` parsing is now exercised by `test_parser_merges_multiple_allowed_files_blocks`. The validator merges entries across blocks consistently; future shape drift fails the test instead of changing scope silently.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 749c4e7c

### DW-376: 12.4-RV6: out of 14.1 scope (CI test inventory parser, not the story-scope lane).

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV6** — out of 14.1 scope (CI test inventory parser, not the story-scope lane).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-379: 12.4-RV19: out of 14.1 scope (deferred-work parser brittleness in `CiTestInventoryTests`).

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV19** — out of 14.1 scope (deferred-work parser brittleness in `CiTestInventoryTests`).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-381: W1: closed. `.github/workflows/release.yml` pins `actions/checkout`, `actions/setup-dotnet`,

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: .github/workflows/release.yml
reason: - **W1 — closed.** `.github/workflows/release.yml` pins `actions/checkout`, `actions/setup-dotnet`, `actions/setup-node`, `actions/cache`, and `actions/upload-artifact` to 40-char commit SHAs with trailing `# v<x.y.z>` comments. `CiTestInventoryTests.ReleaseWorkflow_ThirdPartyActions_ArePinnedToCommitSha` enforces the SHA shape so a future revert to a floating major-tag fails the test.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-382: W2: closed. `tools/validate-release-packages.ps1` iterates every `src//*.csproj`, requires

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: tools/validate-release-packages.ps1
reason: - **W2 — closed.** `tools/validate-release-packages.ps1` iterates every `src/**/*.csproj`, requires an explicit `<IsPackable>true|false</IsPackable>` declaration, asserts the project appears in exactly one inventory bucket, and rejects missing/blank/unsupported `IsPackable` values. New Python fixture suite at `tests/tooling/release_packages/release_packages_test.py` covers missing/unexpected/duplicate inventory entries, both bucket misuses, and the three IsPackable failure modes via temporary sentinel csproj files under `src/`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-383: W12: closed. `tools/release-packages.schema.json` defines required keys with

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: tools/release-packages.schema.json
reason: - **W12 — closed.** `tools/release-packages.schema.json` defines required keys with `additionalProperties: false`, `pattern` constraints on IDs and project paths, and `uniqueItems`. `tools/release-packages.json` now references the schema via `$schema`, and the validator runs `Test-Json -SchemaFile` before any structural use, so misspellings such as `packageID`, `projectPath`, or `nonPackableProject` fail loudly before pack/publish scripts run.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-384: W15: closed. `validate-release-packages.ps1` normalizes `-Version 1.2.3+local` to the

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **W15 — closed.** `validate-release-packages.ps1` normalizes `-Version 1.2.3+local` to the NuGet-comparable `1.2.3` via `ConvertTo-NormalizedNuGetVersion`, emits a `Note:` diagnostic naming both forms, and threads the normalized value through both per-package and internal cross-package dependency-version assertions. `pack-release.ps1` is unchanged because semantic-release passes versions without build metadata in the CI path.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-385: W19: closed. `concurrency: cancel-in-progress: false` is preserved deliberately to keep

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: tools/publish-nuget.ps1 --skip-duplicate
reason: - **W19 — closed.** `concurrency: cancel-in-progress: false` is preserved deliberately to keep rerun-and-self-heal partial-publish recovery viable (`tools/publish-nuget.ps1 --skip-duplicate`). An inline comment in `release.yml` documents the trade-off and `CiTestInventoryTests.ReleaseWorkflow_Concurrency_PreservesPartialPublishSelfHeal` enforces it.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-386: S11-FD: closed. Existing structured `publish-summary.json`, `PARTIAL PUBLISH` annotation,

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: tools/create-partial-publish-issue.ps1
reason: - **S11-FD — closed.** Existing structured `publish-summary.json`, `PARTIAL PUBLISH` annotation, step-summary, and `tools/create-partial-publish-issue.ps1` issue/comment path were audited as sufficient. `tests/tooling/publish_nuget/publish_nuget_test.py` exercises success, all-fail, middle-package-fail, pre-push validation failure, issue creation, issue commenting on rerun, and helper skip on `publish-failed` status. Operator recovery (HTTP 409 vs non-409, rerun contract) is explicit in `docs/dev/release-runbook.md` Failure And Recovery Notes.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-387: 12.1-RV1: closed. `docs/dev/release-runbook.md` Per-Release Package Audit Evidence

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: docs/dev/release-runbook.md
reason: - **12.1-RV1 — closed.** `docs/dev/release-runbook.md` Per-Release Package Audit Evidence subsection now requires SHA-256 capture for every release with deterministic Windows pwsh (`Get-FileHash -Algorithm SHA256`) and Linux (`sha256sum`) commands, plus `dotnet nuget verify --all` and `nuget verify -Signatures` as audit-equivalent options for signature-based provenance. Historical `v1.2.0` is not retroactively backfilled.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-388: 12.1-RV2: closed. `docs/dev/release-runbook.md` Release Identity And Forensic Anchors

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: docs/dev/release-runbook.md
reason: - **12.1-RV2 — closed.** `docs/dev/release-runbook.md` Release Identity And Forensic Anchors section pins the GitHub Actions GitHub App (App ID `41898282`, posts as `github-actions[bot]`) as the canonical token identity and lists the four anchors reviewers must capture per release.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit e4318116

### DW-392: S11-FC: carried forward with fresh defer-by 2026-08-04. Stale-tag preflight still requires

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **S11-FC — carried forward with fresh defer-by 2026-08-04.** Stale-tag preflight still requires either an `npx semantic-release --dry-run` cost on every release or carrying our own version-computation logic. Story 14.2 reassessed and confirmed neither option meets the cost/benefit bar without an observed collision; refreshed the re-open trigger and defer-by date.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 3445e66b

### DW-395: 13.7-RV3. Clean up parent temp directory in `DeleteTempDaprConfig`.

origin: migrated from legacy ledger ("Deferred from: code review of 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide (2026-05-03)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs:474-487
reason: - **13.7-RV3. Clean up parent temp directory in `DeleteTempDaprConfig`.** `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs:474-487` — only `config.yaml` is removed; AppHost-generated component yamls accumulate per random `daprAppId` under `%TEMP%/hexalith-memories-dapr/`. Low impact; cleanup is feasible if the AppHost-generated files are also enumerated. Re-open trigger: CI temp-space exhaustion or first complaint.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-396: 13.7-RV4 [resolved 2026-05-12]. Consolidate duplicate `ResolveRepositoryRoot` helpers.

origin: migrated from legacy ledger ("Deferred from: code review of 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide (2026-05-03)"), 2026-09-01
location: tests/.../AspireIngestionPipelineFixture.cs:489-501
reason: - **13.7-RV4 [resolved 2026-05-12]. Consolidate duplicate `ResolveRepositoryRoot` helpers.** `tests/.../AspireIngestionPipelineFixture.cs:489-501` and `src/Hexalith.Memories.AppHost/Program.cs` — same concept, two implementations, brittle five-`..` magic count in the fixture fallback. Resolved by the AppHost-owned `RepositoryRootLocator` shared by AppHost startup and the Aspire integration fixture.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit acfdf211

### DW-397: 13.7-RV5 [resolved in 14.5]. Truncate or rewrite `sprint-status.yaml` history comment lines.

origin: migrated from legacy ledger ("Deferred from: code review of 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide (2026-05-03)"), 2026-09-01
location: _bmad-output/implementation-artifacts/sprint-status.yaml
reason: - **13.7-RV5 [resolved in 14.5]. Truncate or rewrite `sprint-status.yaml` history comment lines.** `_bmad-output/implementation-artifacts/sprint-status.yaml` — entries accumulate per-event comment blurbs into multi-thousand-character logical lines (existing 13-2..13-7 entries all exhibit this). Project-wide pattern; coordinated convention change required. Re-open trigger: a parser/tool that fails on the long lines, or readability complaint.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 2af177e2

### DW-398: 13.7-RV6. Add dedicated `[Fact]` cases for AC4 malformed-token-form rejection branches.

origin: migrated from legacy ledger ("Deferred from: code review of 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide (2026-05-03)"), 2026-09-01
location: tests/.../OllamaOidcFakeServerTests.cs
reason: - **13.7-RV6. Add dedicated `[Fact]` cases for AC4 malformed-token-form rejection branches.** `tests/.../OllamaOidcFakeServerTests.cs` — fake rejects missing `Content-Type`, missing `grant_type`, missing `client_id`, missing `client_secret`, and malformed bodies at runtime, but no `[Theory]+[InlineData]` enumerates each branch. Coverage gap rather than behavior gap; AC4 spirit met via wrong-path test plus runtime guards. Re-open trigger: a regression where the fake's rejection logic was weakened without tests catching it.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-399: 13.7-RV7. Replace `EmbedRequestCount.ShouldBeGreaterThanOrEqualTo(2)` magic number.

origin: migrated from legacy ledger ("Deferred from: code review of 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide (2026-05-03)"), 2026-09-01
location: tests/.../OllamaEmbeddingEndToEndTests.cs:116
reason: - **13.7-RV7. Replace `EmbedRequestCount.ShouldBeGreaterThanOrEqualTo(2)` magic number.** `tests/.../OllamaEmbeddingEndToEndTests.cs:116` — the rationale (raw + NL embeddings = 2 calls) is implicit. A named constant or comment would prevent brittleness if production legitimately changes the call count. Re-open trigger: assertion fails after a refactor and the cause is not immediately obvious.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d2510226

### DW-403: 15.3-RV13. `OrdinalIgnoreCase` provider/model comparison vs case-sensitive downstream Redis hash keys.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs:92-93
reason: - **15.3-RV13. `OrdinalIgnoreCase` provider/model comparison vs case-sensitive downstream Redis hash keys.** `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs:92-93` — requires a broader audit of downstream key generation across raw/NL/migration paths to confirm whether a case-distinct write that passes the guard can still produce mixed-metadata Redis state. Re-open trigger: an incident where a tenant ends up with mixed-case provider/model metadata after migration.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d673a0e2

### DW-404: 15.3-RV15. `StartMigrationMarkerAsync` does not detect an existing active marker pointing to a different target on the same tenant.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:172-200
reason: - **15.3-RV15. `StartMigrationMarkerAsync` does not detect an existing active marker pointing to a different target on the same tenant.** `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:172-200` — a fresh non-resume start for target B silently overwrites the active marker while a B different target A migration may still be in progress. Out of story 15.3 scope. Re-open trigger: an operator-coordination incident where two migrations are launched concurrently on the same tenant.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d673a0e2

### DW-405: 15.3-RV16. `CompleteMigrationMarkerAsync` does not verify the active marker target matches the completing target.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:211-223
reason: - **15.3-RV16. `CompleteMigrationMarkerAsync` does not verify the active marker target matches the completing target.** `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:211-223` — same root cause as 15.3-RV15: completion writes `status=completed` to the active-marker key regardless of which migration is completing. Re-open trigger: same as 15.3-RV15.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit d673a0e2

### DW-409: 15.3-RV25. Operator-docs downtime statement could be sharper about per-tenant retry disruption.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: docs/operations/embedding-providers.md
reason: - **15.3-RV25. Operator-docs downtime statement could be sharper about per-tenant retry disruption.** `docs/operations/embedding-providers.md` — "Tenant-specific ingestion downtime is not required" is correct but some readers will interpret operator-visible per-tenant retry as "effective downtime"; phrasing could be tightened. Re-open trigger: operator confusion or escalation citing the downtime statement.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/operations/embedding-providers.md:244

### DW-410: 15.3-RV26. `HashEntry` integer value culture-dependent parsing is a future-regression risk.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs:64-65
reason: - **15.3-RV26. `HashEntry` integer value culture-dependent parsing is a future-regression risk.** `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs:64-65` — current path stores `int` via `HashEntry(string, int)` overload which is invariant; a future refactor to a string overload could silently regress to locale-sensitive parsing → fail-open. Re-open trigger: any refactor of the marker write path away from the `int`-typed `HashEntry` overload.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs:73

### DW-411: 15.3-RV27. Stale per-target marker can resume against drifted state.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:179-187
reason: - **15.3-RV27. Stale per-target marker can resume against drifted state.** `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:179-187` — `--resume` only checks per-target key existence; does not verify active marker still references same target. Overlaps 15.3-RV15/16. Re-open trigger: same as 15.3-RV15.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:828

### DW-422: 15.6-CR4: resolved. `ResolveAllocatedEndpoint` is no longer called before awaiting the rewrite TCS in `BeforeResourceStartedEvent`. The endpoint lookup now occurs after `WaitForRedisComponentRewriteAsync`, so an early sidecar-start event gives Redis allocation and component-file rewrite a chance to complete before the lookup runs.

origin: migrated from legacy ledger ("Deferred from: code review of 15-6-scaffolding-hardening-sweep (2026-05-18)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **15.6-CR4 - resolved.** `ResolveAllocatedEndpoint` is no longer called before awaiting the rewrite TCS in `BeforeResourceStartedEvent`. The endpoint lookup now occurs after `WaitForRedisComponentRewriteAsync`, so an early sidecar-start event gives Redis allocation and component-file rewrite a chance to complete before the lookup runs. - ID: 15.6-CR4 - Status: resolved - Source story: deferred-work-implementation-2026-05-19 - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: `ResolveAllocatedEndpoint(redis.Resource, "redis")` moves back above the rewrite wait, an Aspire upgrade changes the `BeforeResourceStartedEvent`-vs-allocation contract, or the `AppHostComponentFileOrderingTests` behavioral guard reproduces an early InvalidOperationException. - Evidence: `src/Hexalith.Memories.AppHost/Program.cs` snapshots the rewrite task, awaits `WaitForRedisComponentRewriteAsync(...)`, then resolves the Redis endpoint before `WaitForRedisPingAsync(...)`; `tests/Hexalith.Memories.IntegrationTests/Fixtures/AppHostComponentFileOrderingTests.cs` carries the Docker/Aspire behavioral guard for the ordering invariant.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.AppHost/Program.cs:191

### DW-423: 2.7-CR1. Canonical `EvidencePacketFixtures` not shared cross-surface.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR1. Canonical `EvidencePacketFixtures` not shared cross-surface.** Currently `internal static class` in `Hexalith.Memories.Contracts.Tests`; only consumed by `EvidencePacketSerializationTests`. Spec Task 5 demanded cross-surface fixture reuse (CLI, MCP, server tests). Rationale: requires moving fixtures to a shared test helper assembly (cross-cutting refactor) and re-keying CLI/MCP/server tests; paired with 2.7-CR2/CR3/CR4/CR5.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.TestHelpers/EvidencePackets/EvidencePacketCanonicalFixtures.cs:18

### DW-424: 2.7-CR2. No CLI tests for empty/degraded/unauthorized/token-budget-compressed packets.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR2. No CLI tests for empty/degraded/unauthorized/token-budget-compressed packets.** `EvidencePacketCliOutputTests.cs` has a single hybrid happy-path `[Fact]`. Spec Task 5 demanded full state coverage at the CLI surface. Rationale: significant test-scope expansion; depends on 2.7-CR1 shared fixtures.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Cli.Tests/Cli/EvidencePacketCliOutputTests.cs:28

### DW-425: 2.7-CR3. No table-driven sanitization tests across the spec'd categories

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR3. No table-driven sanitization tests across the spec'd categories** (unauthorized, all-backend failure, partial degradation, token-budget compression, server diagnostics, MCP error mapping). Rationale: paired with 2.7-CR1 shared fixtures.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Contracts.Tests/V1/EvidencePacketSanitizationTests.cs:48

### DW-426: 2.7-CR4. No tenant/case negative isolation fixtures.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR4. No tenant/case negative isolation fixtures.** Tests use only `tenant-a`/`case-a` happy-paths. Rationale: paired with decision on 2.7-CR9 (scope-consistency policy).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Contracts.Tests/V1/EvidencePacketIsolationTests.cs:20

### DW-427: 2.7-CR5. No server-side `EvidencePacketMapper` tests

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR5. No server-side `EvidencePacketMapper` tests** (tenant/case scope, empty results, partial backend degradation, all-backend/unauthorized diagnostics, token-budget omitted metadata). Rationale: needs new test class scaffolding in `Hexalith.Memories.Server.Tests`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/Search/EvidencePacketServerMappingTests.cs:21

### DW-432: 2.7-CR10. CLI does not emit `EvidencePacket` on error responses

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR10. CLI does not emit `EvidencePacket` on error responses** (decision-needed). Rationale: changes CLI JSON error envelope shape (`CliErrorWriter.WriteForCommand`); needs explicit decision about CLI error envelope schema, possibly affecting ADR-7.3-002.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Cli.Tests/Cli/EvidencePacketCliOutputTests.cs:238

### DW-433: 2.7-CR11. Empty-vs-unauthorized discrimination cannot be made in the mapper without an upstream signal

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR11. Empty-vs-unauthorized discrimination cannot be made in the mapper without an upstream signal** (decision-needed). Rationale: needs a server-side change to expose authorization-driven emptiness; paired with 2.7-CR15.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Server.Tests/Search/EvidencePacketServerMappingTests.cs:165

### DW-434: 2.7-CR12. `evidenceStrength: None` + `state: Complete` contradiction when best score is 0.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR12. `evidenceStrength: None` + `state: Complete` contradiction when best score is 0.** Rationale: needs precedence design between strength and state.
status: done 2026-09-01
archived: 2026-11-23
decision: 2026-09-01 Keep semantics orthogonal — State describes execution and evidenceStrength describes quality; document that split.
resolution: closed by human decision: State describes execution and evidenceStrength describes quality; document that split.
decision: 2026-09-01 Keep semantics orthogonal — State describes execution and evidenceStrength describes quality; document that split.

### DW-435: 2.7-CR13. `EvidencePacketSource.Score` always serializes (required `double` source) — cannot represent "score unknown".

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR13. `EvidencePacketSource.Score` always serializes (required `double` source) — cannot represent "score unknown".** Rationale: lower-level `ScoredResult.Score` schema would need to become nullable.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Contracts/V1/EvidencePacket.cs:61

### DW-440: 2.7-CR18. No single-axis MCP packet test, no default-caveat-fallback CLI test, no `AxisEvidence` determinism-ordering test, no CLI-stable-property-names story-assertion.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR18. No single-axis MCP packet test, no default-caveat-fallback CLI test, no `AxisEvidence` determinism-ordering test, no CLI-stable-property-names story-assertion.** Rationale: paired with 2.7-CR1/CR2 coverage expansion.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Contracts.Tests/V1/EvidencePacketCanonicalParityTests.cs:21

### DW-441: 2.7-CR19. `EvidencePacket` placed directly on lower-level `SearchResult`/`HybridSearchResult` records

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR19. `EvidencePacket` placed directly on lower-level `SearchResult`/`HybridSearchResult` records** instead of an envelope wrapper (design smell). Rationale: revert would require envelope wrapping at every consumer; mitigated by `[JsonIgnore(WhenWritingNull)]`.
status: done 2026-09-01
archived: 2026-11-23
decision: 2026-09-01 Ratify nullable property — The additive property is compatible and protected by serialization tests.
resolution: closed by human decision: The additive property is compatible and protected by serialization tests.
decision: 2026-09-01 Ratify nullable property — The additive property is compatible and protected by serialization tests.

### DW-444: 2.7-CR22. `ExpansionHandle.CaseId` JSON-ignored when null, `TenantId` always present (asymmetry).

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR22. `ExpansionHandle.CaseId` JSON-ignored when null, `TenantId` always present (asymmetry).** Rationale: borderline scope-shape oracle; minor.
status: done 2026-09-06
archived: 2026-11-23
resolution: closed by human decision: Keep TenantId required and omit CaseId when null.
decision: 2026-09-06 Retain current shape — Keep TenantId required and omit CaseId when null.

### DW-448: 2.7-CR26. CLI test substring match for `"evidencePacket"` and serialization-test camelCase spot-check are brittle.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR26. CLI test substring match for `"evidencePacket"` and serialization-test camelCase spot-check are brittle.** Rationale: paired with 2.7-CR1/CR2 coverage expansion.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Contracts.Tests/V1/EvidencePacketCanonicalParityTests.cs:21

### DW-449: 2.7-CR27. `EvidencePacketCliOutputTests` stub `MemoriesClient` only overrides `HybridSearchAsync`.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR27. `EvidencePacketCliOutputTests` stub `MemoriesClient` only overrides `HybridSearchAsync`.** Rationale: paired with 2.7-CR2 single-axis CLI coverage.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Cli.Tests/Cli/EvidencePacketCliOutputTests.cs:390

### DW-458: 17.1-CR1. `EvidenceDisplay.Label` is locale-insensitive humanization that bypasses FrontComposer's `IStringLocalizer<FcShellResources>` pattern

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: src/Hexalith.Memories.Web/Components/Evidence/EvidenceDisplay.cs:11-13
reason: - **17.1-CR1. `EvidenceDisplay.Label` is locale-insensitive humanization that bypasses FrontComposer's `IStringLocalizer<FcShellResources>` pattern** (`src/Hexalith.Memories.Web/Components/Evidence/EvidenceDisplay.cs:11-13` and all display copy across the RCL). Rationale: broader localization work spans the whole new RCL, not just Evidence Cockpit; needs a Memories resource bundle decision before retrofitting.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 16958753

### DW-465: 17.1-CR8. `aria-label="Inspect source N"` exposes raw Rank including 0

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR8. `aria-label="Inspect source N"` exposes raw Rank including 0** (`MemoriesSourceCitationStack.razor:34`). Rationale: only relevant if Inspect button is reinstated with command wiring; the dead-button removal patch closes this path.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor:20

### DW-466: 17.1-CR9. No negative tests for copy/export/MCP-inspect payload redaction parity

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs
reason: - **17.1-CR9. No negative tests for copy/export/MCP-inspect payload redaction parity** (`tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs`). Rationale: Task 5 mandates these tests, but they are vacuous until command primitives exist; couples to dead-button removal patch.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Web.Tests/Components/Validation/Epic17SanitizationCanaryTests.cs:123

### DW-467: 17.1-CR10. No transition-state a11y coverage (loading→complete, complete→degraded, etc.)

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs
reason: - **17.1-CR10. No transition-state a11y coverage (loading→complete, complete→degraded, etc.)** (`tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs`). Rationale: useful when actions trigger real state changes; trivial today since all states are rendered in isolation.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitRecoveryTransitionTests.cs:29

### DW-471: 17.1-CR14. `EvidencePacketSource.SourceType` and `axis.Axis` not wrapped in `SafeText`

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR14. `EvidencePacketSource.SourceType` and `axis.Axis` not wrapped in `SafeText`** (`MemoriesSourceCitationStack.razor:17`, `MemoriesRetrievalAxisBreakdown.razor:17`). Rationale: enum-like strings have controlled vocabulary; revisit if contract loosens to free-form strings.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor:26

### DW-472: 17.1-CR15. Stale state never tested by fixture

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR15. Stale state never tested by fixture** — covered by the broader "5 of 8 states untested" patch above; standalone deferred.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Web.Specimens/Epic17EvidencePacketFixtures.cs:216

### DW-473: 17.1-CR16. CSS uses raw `flex-wrap: wrap` instead of `FluentStack` for Trust Strip layout

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR16. CSS uses raw `flex-wrap: wrap` instead of `FluentStack` for Trust Strip layout** (`MemoriesEvidenceCockpit.razor.css`). Rationale: minor compliance gap with Fluent UI primitive preference; wrapping behavior itself is correct.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Web.Tests/Components/Validation/Epic17ConformanceRemediationTests.cs:57

### DW-476: ID: 17.1-CR1

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 25.7 Evidence Cockpit UX Conformance); `src/Hexalith.Memories.Web/Components/Evidence/EvidenceDisplay.cs`; `src/Hexalith.Memories.Web/Resources/*
reason: - ID: 17.1-CR1 - Status: resolved - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 25.7 Evidence Cockpit UX Conformance); `src/Hexalith.Memories.Web/Components/Evidence/EvidenceDisplay.cs`; `src/Hexalith.Memories.Web/Resources/*` - Re-open trigger: any new Evidence Cockpit visible or assistive copy bypasses `EvidenceResourceKeys` and the EN/FR resource bundle. - Rationale: Story 25.7 routed cockpit headings, banners, enum labels, counts, freshness, timestamps, scores, captions, fallbacks, and accessible names through `IStringLocalizer<MemoriesWebResources>` with EN/FR parity tests. - Evidence: `EvidenceResourceKeys.cs`, localized Evidence components/helpers, and `EvidenceCockpitTests.Localization_EveryEvidenceKeyResolvesInEnglishAndFrench` plus the French multi-state rendering test.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 16958753

### DW-490: ID: 17.1-CR15

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidencePacketFixtures.cs`; `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs
reason: - ID: 17.1-CR15 - Status: resolved - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidencePacketFixtures.cs`; `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs` - Re-open trigger: stale-state fixture coverage is removed or a new stale-state rendering path bypasses the existing fixture and per-state assertions. - Evidence: Story 17.1 review patch added the `Stale` fixture as part of the broader empty/stale/degraded/partial/weak fixture expansion, and current tests still reference `EvidencePacketFixtures.StalePacket()` in Evidence Cockpit, recovery, filters, lenses, and responsive/accessibility suites.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs:432-443 exercises the current EvidencePacketFixtures.StalePacket degraded-state fixture.

### DW-491: ID: 17.1-CR16

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 25.7 Evidence Cockpit UX Conformance); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor.css
reason: - ID: 17.1-CR16 - Status: resolved - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 25.7 Evidence Cockpit UX Conformance); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor.css` - Re-open trigger: Trust Strip wrapping is moved out of `FluentStack Wrap="true"` into hand-authored layout CSS. - Rationale: Story 25.7 keeps wrapping in the Fluent V5 stack primitive and verifies that the cockpit stylesheet contains no raw `flex-wrap` declaration. - Evidence: `MemoriesTrustStrip.razor` and `Epic17ConformanceRemediationTests.TrustStrip_UsesFluentStackWrappingInsteadOfRawFlexWrap`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Web/Components/Evidence/MemoriesTrustStrip.razor:8-11 renders the trust strip in a wrapping FluentStack.

### DW-499: ID: MEM-1

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: docs/dev/public-surface-stability.md (review-enforced Mcp `PackageId` stability half); _bmad-output/implementation-artifacts/18-1-apphost-project-resolution-guard-and-public-surface-stability-contract.md
reason: - ID: MEM-1 - Status: carried-forward - Source story: parties-consumer-integration-intake-2026-05-27 - Target artifact: docs/dev/public-surface-stability.md (review-enforced Mcp `PackageId` stability half); _bmad-output/implementation-artifacts/18-1-apphost-project-resolution-guard-and-public-surface-stability-contract.md - Re-open trigger: the published `Hexalith.Memories.Mcp` NuGet `PackageId` is renamed without a semantic-release `BREAKING CHANGE:` note, or a pack-time/analyzer guard becomes available to enforce the `PackageId` half that reflection cannot cover. - Rationale: Story 18.1 (done) delivered the compile-resolution guard test (`AppHostProjectResolutionTests`) and the name-stability contract (`docs/dev/public-surface-stability.md`), test-enforcing 5 of 6 contract items (project-symbol resolution, Server/Mcp assembly name + root namespace, Aspire symbol shape); the Mcp `PackageId` is a pack-time NuGet property not reflectable from a built assembly, so it stays review-enforced only and is carried forward as the residual half. Owner: AppHost/release maintainer. Story 19.1 (2026-06-30) refreshed this entry against the now-completed Story 18.1 without reopening Epic 18.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: tests/Hexalith.Memories.IntegrationTests/Fixtures/PublicSurfaceStabilityTests.cs:68-77 pins the exact MCP PackageId.

### DW-500: ID: MEM-2

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 18.2)
reason: - ID: MEM-2 - Status: resolved - Source story: parties-consumer-integration-intake-2026-05-27 - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 18.2) - Re-open trigger: a downstream operator cannot fill deployment placeholders because the canonical env/port/OTLP config surface is undocumented or has drifted from code. - Evidence: Story 18.2 published the canonical deploy-config contract at `docs/operations/deployment-configuration.md` (OTLP env gate, Dapr sidecar ports, required runtime env, pub/sub event-intake surface, app-id reconciliation) and guards it against drift with `tests/Hexalith.Memories.Server.Tests/Deployment/DeploymentConfigurationContractTests.cs` (bidirectional doc<->code tie on the `EventIngestionController` constants plus authoritative source-file cross-checks). Residual full aspirate manifest emission is carried forward as `MEM-2-ASPIRATE`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/operations/deployment-configuration.md and tests/Hexalith.Memories.Server.Tests/Deployment/DeploymentConfigurationContractTests.cs publish and guard the deployment configuration contract.

### DW-502: ID: MEM-3

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 18.3)
reason: - ID: MEM-3 - Status: resolved - Source story: parties-consumer-integration-intake-2026-05-27 - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 18.3) - Re-open trigger: an external Dapr ACL cannot be verified against the Memories operation surface, or the published surface drifts from the mapped endpoints. - Evidence: Story 18.3 published the invocable route/operation-surface contract at `docs/operations/route-surface.md` (full 45-route `/api/*` inventory, pub/sub `/dapr/subscribe` + `POST /events/ingest` operation surface, health and MCP probes, and the explicit `/process` refutation tied to code) and guards it against drift with `tests/Hexalith.Memories.Server.Tests/Deployment/RouteSurfaceContractTests.cs` (forward code->doc route tie deriving the list from `Program.cs`, a 45-route count tie, bidirectional pub/sub + health constant ties, an MCP source-text tie, and a code-tied `/process` negative assertion). Residual OpenAPI/Swagger document emission is carried forward as `MEM-3-OPENAPI`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/operations/route-surface.md and tests/Hexalith.Memories.Server.Tests/Deployment/RouteSurfaceContractTests.cs publish and guard the current route surface.

### DW-504: ID: MEM-4

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 18.4)
reason: - ID: MEM-4 - Status: resolved - Source story: parties-consumer-integration-intake-2026-05-27 - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 18.4) - Re-open trigger: concurrent same-source ingests race into duplicate/partial memory units, or consumers still require the `HXL001` suppression to ingest. - Evidence: Story 18.4 graduated `MemoriesClient.IngestAsync` out of `[Experimental("HXL001")]` (stable 8-param overload preserved + additive `idempotencyToken` overload; `src/Hexalith.Memories.Client.Rest/MemoriesClient.cs`), added the optional `IngestionInput.IdempotencyToken` contract property (`src/Hexalith.Memories.Contracts/V1/IngestionInput.cs`), and closed the REST `/api/ingest` check-then-act race with an atomic Redis `SET … NX` preflight reservation (`src/Hexalith.Memories.Server/Ingestion/IngestDedupReservation.cs`, wired in `Program.cs`) keyed by idempotency-token-precedence/`sourceUri`-fallback while preserving the permanent `sourceUri → MemoryUnitId` mapping for Stories 18.5/18.6. Proven by `tests/Hexalith.Memories.Server.Tests/Ingestion/IngestDedupReservationTests.cs` (winner/loser concurrent-ingest + fail-open), `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/CheckIdempotencyActivityTests.cs` (token precedence + sourceUri fallback), `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs` (token-keyed duplicate short-circuit + dual permanent record), `tests/Hexalith.Memories.Cli.Tests/ClientRest/MemoriesClientTests.cs` (stable client, token on the wire), and `tests/Hexalith.Memories.Contracts.Tests/V1/IngestionInputSerializationTests.cs` (camelCase round-trip + back-compat). Stable contract documented at `docs/dev/ingest-contract.md`; `HXL001` ledger updated at `docs/dev/experimental-apis.md`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs:59 uses IngestDedupReservation, covered by IngestDedupReservationTests.cs.

### DW-505: ID: MEM-5

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 18.5)
reason: - ID: MEM-5 - Status: resolved - Source story: parties-consumer-integration-intake-2026-05-27 - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 18.5) - Re-open trigger: a consumer resolving a memory unit from a known source URI must rely on free-text search and silently degrades graph mode to local. - Evidence: Story 18.5 exposed an exact source-URI-keyed lookup that reads the permanent dedup record as the authoritative index (no parallel store): new route `GET /api/tenants/{tenantId}/cases/{caseId}/memory-units/by-source-uri` (`src/Hexalith.Memories.Server/Endpoints/MemoryUnitLookupEndpoint.cs`, mapped in `Program.cs`) backed by the lookup seam `src/Hexalith.Memories.Server/Ingestion/SourceUriMemoryUnitLookup.cs` (reuses `DedupKeyBuilder.BuildKey`, excludes the transient `PreflightDedupReservation` marker, and propagates Redis failures so the endpoint returns a structured `503 LOOKUP_BACKEND_UNAVAILABLE` rather than a false `404`). Surfaced through the additive `Contracts.V1` record `MemoryUnitIdLookupResponse` (registered in `MemoriesJsonContext`), the public `MemoriesClient.LookupMemoryUnitIdBySourceUriAsync` (`string?`, 404→null; D9 concrete/virtual), and the CLI diagnostic `memories search lookup` (`src/Hexalith.Memories.Cli/Commands/SearchLookupCommand.cs`, `CliExitCodes.NotFound` on miss). MCP exposure deliberately declined (operational/diagnostic resolution). Proven by `tests/Hexalith.Memories.Server.Tests/Ingestion/SourceUriMemoryUnitLookupTests.cs`, `tests/Hexalith.Memories.Server.Tests/Endpoints/MemoryUnitLookupEndpointTests.cs` (200 / structured-404 / 400 / cross-tenant / different-case / transient-reserved / Redis-down→503 / literal-route precedence), `tests/Hexalith.Memories.Contracts.Tests/V1/MemoryUnitIdLookupSerializationTests.cs` (camelCase round-trip), `tests/Hexalith.Memories.Cli.Tests/ClientRest/MemoriesClientLookupTests.cs` (path/encoding, 200→id, 404→null, error→MemoriesRemoteException), and `tests/Hexalith.Memories.Cli.Tests/Cli/SearchLookupCommandTests.cs`. Published route surface updated at `docs/operations/route-surface.md` (45→46) with `RouteSurfaceContractTests` green.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs:266 delegates source-URI lookup to MemoryUnitLookupEndpoint.HandleAsync, covered by MemoryUnitLookupEndpointTests.cs.

### DW-506: ID: MEM-6

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 18.6)
reason: - ID: MEM-6 - Status: resolved - Source story: parties-consumer-integration-intake-2026-05-27 - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 18.6) - Re-open trigger: a consumer's `MemoryUnitId`-keyed mapping accumulates ghost ids after a Memories restart/contract change because the stability semantics are unspecified. - Evidence: Story 18.6 published the MemoryUnitId stability contract at `docs/dev/memory-unit-id-stability.md` (MemoryUnitId is an opaque id string, not derived from `sourceUri` and not guaranteed to be a ULID; same `(tenantId, caseId, sourceUri)` re-ingestion returns the same canonical id while the permanent `dedup:{tenantId}:{caseId}:{sha256(sourceUri)}` record persists; TTL-less `expiry: null` dependency made explicit; Redis-eviction / manual-deletion / TTL / key-format-change / cross-environment-reindex loss modes documented; the dedup record is the id-resolution authority, not the backend index; Story 18.4 token records `dedup:{tenantId}:{caseId}:tok:{sha256(token)}` augment-never-replace the source-URI record; Story 18.5 `MemoriesClient.LookupMemoryUnitIdBySourceUriAsync` / `GET .../memory-units/by-source-uri` named the authoritative resolution path; Parties 'decision D1' clarified as unrelated to Memories Architecture Decision D1 'FalkorDB for MVP') with an authoritative-guarantee cross-link added at `docs/dev/ingest-contract.md` section 6. Guarded by `tests/Hexalith.Memories.Server.Tests/Ingestion/MemoryUnitIdStabilityContractTests.cs` (doc<->code ties on SaveDedupKeyActivity `expiry: null`, DedupKeyBuilder `dedup:{tenantId}:{caseId}:` / `:tok:` shapes, and SourceUriMemoryUnitLookup `DedupKeyBuilder.BuildKey`) and `tests/Hexalith.Memories.Server.Tests/Activities/Ingestion/SaveDedupKeyActivityTests.cs` (TTL-less expiry assertion); existing IngestionWorkflowTests / DedupKeyBuilderTests continue to prove stable-instance-id reuse, independent id for `dedup:` event workflows, duplicate short-circuit, and dual permanent records.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/dev/memory-unit-id-stability.md is guarded by MemoryUnitIdStabilityContractTests.cs.

### DW-507: ID: MEM-7

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 18.7)
reason: - ID: MEM-7 - Status: resolved - Source story: parties-consumer-integration-intake-2026-05-27 - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 18.7) - Re-open trigger: `MemoriesClient` is sealed or has `virtual` members removed, breaking consumer subclass-based test fixtures. - Evidence: Story 18.7 published the MemoriesClient mockability stability contract at `docs/dev/client-mockability.md` (reaffirms Architecture Decision D9 — concrete class, avoid the abstraction tax, extract an interface only when a second implementation arrives — and explicitly declines to add `IMemoriesClient`; documents the two supported seams: the recommended `HttpClient`/`IHttpClientFactory` boundary with a worked example and subclass override; guarantees `MemoriesClient` stays public + non-sealed with `virtual` public methods; records the breaking-change rule that sealing the class or removing `virtual` requires the D9 escape hatch (extract `IMemoriesClient`) plus a sprint change; notes the non-virtual `BaseAddress` passthrough is outside the mock seam) with companion cross-links added in `docs/dev/public-surface-stability.md` and `docs/dev/experimental-apis.md`. Guarded by `tests/Hexalith.Memories.Cli.Tests/ClientRest/MemoriesClientMockabilityContractTests.cs` (doc mandatory-claims content ties + reflection guard asserting `MemoriesClient` is public, non-sealed, exposes no `IMemoriesClient`, and that every public declared instance method is `IsVirtual && !IsFinal`, plus worked-example `[Fact]`s for both seams). The subclass seam remains proven by `tests/Hexalith.Memories.Mcp.Tests/StubMemoriesClient.cs` and the `HttpClient` seam by the `tests/Hexalith.Memories.Cli.Tests/ClientRest/*` suite; no production code changed (`MemoriesClient` already satisfied the contract).
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/dev/client-mockability.md and its contract tests preserve the non-sealed virtual MemoriesClient seam.

### DW-511: [src/Hexalith.Memories.Contracts/V1/EvidencePacket.cs] — optional `EvidencePacketSource.Freshness` and packet-level `EvidencePacketMetadata.Freshness` now cover source freshness, freshness state, produced/last-checked/expiry timestamps, and age metadata. The web cockpit and lens mappers render freshness/last-checked when present and keep unavailable boundaries when absent.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-06-30)"), 2026-09-01
location: src/Hexalith.Memories.Contracts/V1/EvidencePacket.cs
reason: - **RESOLVED 2026-07-05 — `EvidencePacketSource` has no freshness field** [src/Hexalith.Memories.Contracts/V1/EvidencePacket.cs] — optional `EvidencePacketSource.Freshness` and packet-level `EvidencePacketMetadata.Freshness` now cover source freshness, freshness state, produced/last-checked/expiry timestamps, and age metadata. The web cockpit and lens mappers render freshness/last-checked when present and keep unavailable boundaries when absent.
status: done 2026-07-05
archived: 2026-11-23
resolution: `EvidencePacketSource` has no freshness field** [src/Hexalith.Memories.Contracts/V1/EvidencePacket.cs] — optional `EvidencePacketSource.Freshness` and packet-level `EvidencePacketMetadata.Freshness` now cover source freshness, freshness state, produced/last-checked/expiry timestamps, and age metadata. The web cockpit and lens mappers render freshness/last-checked when present and keep unavailable boundaries when absent.

### DW-513: Story 24.3 graph content and honest test evidence.

origin: migrated from legacy ledger ("Deferred from: story-21.2 dev (2026-07-04)"), 2026-09-01
location: _bmad-output/implementation-artifacts/24-6-graph-content-level-tenant-isolation-evidence.md
reason: - **Story 24.3 graph content and honest test evidence.** - ID: 24.3-GRAPH-CONTENT-EVIDENCE - Status: carried-forward - Source story: 24-3-physical-tenant-isolation-and-verifier-scaling - Target artifact: _bmad-output/implementation-artifacts/24-6-graph-content-level-tenant-isolation-evidence.md - Backlog home: Story 24.6 - Owner: Murat / Test Architect and Developer - Rationale: The graph-content evidence is implemented and verified, but its owning Story 24.6 remains in review. Keeping the entry carried forward preserves the deferred-work lifecycle contract until the story reaches `done`. - Evidence: Story 24.6 implemented `TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` with identical tenant A/B node IDs, topology, insertion order, graph-scoped relationship-ID collision, authenticated dual-tenant traversal, tenant-local node/edge markers, and zero foreign markers. The assertion-sensitivity control `VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage` plants a tenant B edge-marker literal in tenant A and proves the edge-locality assertion rejects it; it is not cross-tenant access evidence and does not mutation-test the node-marker assertions. The final authoritative real Aspire/FalkorDB owning-class run on 2026-08-14 passed 7 total, 0 failed, 0 skipped in 254.358 seconds with `MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=localhost:6050` and `MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=localhost:6060` (following the tenant-B PreviousConfidence obligation); it supersedes every earlier method/class duration. The current verifier/runbook/authorization result is recorded once in the target story's verification table rather than duplicated with a competing duration here. Proof boundary: `SeedCollisionGraphAsync` writes through `falkor.SelectGraph(tenantId)` directly rather than through production ingestion, so this evidence proves authenticated read-path tenant routing and graph-content locality under collisions, not production write-path tenant selection; write-path isolation remains separately deferred. Exact commands are recorded in the target artifact and its linked implementation spec. This entry remains carried forward while Story 24.6 is in review and moves to resolved only when Story 24.6 reaches `done`. - Re-open trigger: Story 24.6 reaches `done` (promote this entry to `resolved`), or any change to the graph fixture, `AssertTraversalIsFixtureLocal`, `GraphQueryBuilder`, traversal route/authorization, FalkorDB tenant selection, removal/skip/rename of either the positive or assertion-sensitivity method, any claim that `GRAPH.LIST` or unit mocks prove content isolation, or a future required lane that cannot execute the real backend.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 24.6 is done and TenantIsolationIntegrationTests.cs:76 implements the identical-graph-structure isolation proof.

### DW-514: Story 24.3 configured vector-dimension authority.

origin: migrated from legacy ledger ("Deferred from: story-21.2 dev (2026-07-04)"), 2026-09-01
location: _bmad-output/implementation-artifacts/24-7-tenant-configured-vector-dimension-verification.md
reason: - **Story 24.3 configured vector-dimension authority.** - ID: 24.3-VECTOR-DIMENSION-SOURCE - Status: carried-forward - Source story: 24-3-physical-tenant-isolation-and-verifier-scaling - Target artifact: _bmad-output/implementation-artifacts/24-7-tenant-configured-vector-dimension-verification.md - Backlog home: Story 24.7 - Owner: Winston / Architect and Developer - Rationale: Story 24.3 compares raw and natural-language semantic dimensions only with each other, so an equally wrong pair can pass. Story 24.7 makes the requested tenant's existing `ITenantEmbeddingConfigProvider` value authoritative without recreating indexes or running migration. - Re-open trigger: Story 24.7 is selected, or any verifier assurance relies only on raw-versus-natural-language dimension equality.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 24.7 is done and TenantIsolationVerifierTests.cs:279 verifies non-default tenant-configured dimensions.

### DW-515: Story 24.3 collision-safe semantic key-family membership.

origin: migrated from legacy ledger ("Deferred from: story-21.2 dev (2026-07-04)"), 2026-09-01
location: _bmad-output/implementation-artifacts/24-8-semantic-isolation-key-family-classification.md
reason: - **Story 24.3 collision-safe semantic key-family membership.** - ID: 24.3-SEMANTIC-KEY-FAMILY - Status: carried-forward - Source story: 24-3-physical-tenant-isolation-and-verifier-scaling - Target artifact: _bmad-output/implementation-artifacts/24-8-semantic-isolation-key-family-classification.md - Backlog home: Story 24.8 - Owner: Developer and Murat / Test Architect - Rationale: Broad `{tenantId}:vec:*` and `{tenantId}:vecnl:*` scans include markerless raw/NL migration staging hashes and legacy nested-NL hashes, causing false marker-mismatch evidence. Because memory-unit IDs are opaque, Story 24.8 requires canonical provenance and record shape rather than prefix-only shortcuts, plus collision-shaped tests and a guarded unknown-family outcome. - Re-open trigger: Story 24.8 is selected, a migration or legacy tenant reports false `SemanticIsolation`, a new semantic namespace appears, or a classifier assumes reserved-looking colon text cannot occur inside an opaque memory-unit ID.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 24.8 is done and IndexSchemaDefinitionsTests.cs:213 covers reserved-looking opaque identifiers.

### DW-516: Story 24.3 distinct and non-destructive marker remediation.

origin: migrated from legacy ledger ("Deferred from: story-21.2 dev (2026-07-04)"), 2026-09-01
location: _bmad-output/implementation-artifacts/24-9-non-destructive-tenant-marker-diagnostics.md
reason: - **Story 24.3 distinct and non-destructive marker remediation.** - ID: 24.3-MARKER-REMEDIATION - Status: resolved - Source story: 24-3-physical-tenant-isolation-and-verifier-scaling - Target artifact: _bmad-output/implementation-artifacts/24-9-non-destructive-tenant-marker-diagnostics.md - Backlog home: Story 24.9 - Owner: Winston / Architect, Murat / Test Architect, and Developer - Rationale: Pre-Story-24.3 active hashes can lack `tenantId`, yet current verification combines missing and foreign markers and recommends removing mismatched target-prefix hashes. Story 24.9 keeps both outcomes fail-closed but classifies missing markers as incomplete evidence, foreign values as possible contamination, and limits remediation to named-key inspection/quarantine plus tenant-scoped repair or reindex after provenance verification. - Evidence: Discharged 2026-08-31 by Story 24.9 dev-story. `TenantIsolationVerifier.ScanSemanticHashPrefixForTenantEvidenceAsync` (src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs) now carries an internal `MarkerDefectKind` (`Missing`/`Foreign`) on each `MarkerMismatchEvidence` entry, never exposed through the public V1 contract. `CheckSemanticIsolationAsync`'s non-classification-gap `Details`/`Remediation` construction branches on that kind via the new `BuildSemanticIsolationRemediation` helper: a foreign non-empty `tenantId` reports a confirmed marker mismatch/possible contamination naming the exact key, expected tenant, and observed tenant; a missing `tenantId` reports incomplete evidence, not confirmed cross-tenant leakage; a mixed check preserves both distinct diagnoses. Every marker-related `Remediation` path now directs named-key inspection/quarantine and tenant-scoped marker repair or reindex only after provenance is verified, and the anti-template "remove mismatched target-prefix hashes" phrase is removed from every marker path (the syntactic-only `ScanHashPrefixForTenantFieldMismatchesAsync` scanner, a separate non-semantic check, is untouched and still out of this story's scope). The V1 `TenantIsolationCheckResult.Details`/`Remediation` plain-string shape is unchanged. Focused evidence: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests` passed 94/94, 0 failed/skipped; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Debug/net10.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.TenantIsolationCheckResultSerializationTests` passed 7/7, 0 failed/skipped. New tests `TenantIsolationVerifierTests.VerifyAsync_MissingActiveMarker_ReturnsIncompleteEvidenceWithoutDeleteGuidance`, `VerifyAsync_ForeignActiveMarker_ReturnsPossibleContaminationWithNamedKey`, and `VerifyAsync_MixedMissingAndForeignActiveMarkers_PreservesBothDistinctDiagnoses` each assert the new wording and that no marker `Remediation` contains the retired blanket-deletion phrase. Full detail is in `_bmad-output/implementation-artifacts/24-9-non-destructive-tenant-marker-diagnostics.md`'s 2026-08-31 dev-story Change Log row; the story remains at `Status: review` pending code review, so this ledger discharge is scoped to the rationale/re-open condition below, not a claim that Story 24.9 itself is `done`. **Scope precision (2026-08-31 code review):** this discharge applies only when no classification gap co-occurs with the marker mismatch in the same `SemanticIsolation` check. When a classification gap and an active marker defect are both present, `CheckSemanticIsolationAsync`'s `Remediation` ternary still selects the classification-gap-only sentence and does not compose in the marker-specific guidance this entry describes; `TenantIsolationVerifierTests.VerifyAsync_ClassificationGapAndActiveMarkerDefect_PreservesBothDiagnostics` now pins that exact behavior. That co-occurrence prioritization gap is the pre-existing, separately tracked `24.6-F8-W9` entry below, which remains open and unchanged by this discharge. - Re-open trigger: missing markers are described as confirmed leakage, operator guidance recommends broad prefix deletion, or Story 24.9's code-review phase finds the marker `Remediation`/`Details` wording regresses to the pre-24.9 shared/destructive form.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 24.9 is done and TenantIsolationVerifier.cs:673-731 preserves distinct missing/foreign marker diagnostics and non-destructive remediation.

### DW-521: 24.2-RV3: Pre-existing: two `DeleteMemoryUnitProjectionActivityTests` fail at HEAD (unrelated to Story 24.2). `RunAsync_HappyPath_ShouldDeleteAnnotationsBeforeTargetAndSyntacticHashLast` and `RunAsync_VectorDeleteFails_ShouldKeepSyntacticHashForRetry` fail on the full server slice (2 of 2441). Verified pre-existing by stashing the 24.2 review patches and re-running the class (still 2/3 failing), so NOT introduced by read-path caching — the delete-projection Redis hash/vector ordering area, likely from a later commit (24.3/24.4/CI). Flagged during the 24.2 code review for separate triage. Re-open trigger: whoever owns the delete-projection area investigates the NSubstitute in-order sequence assertion on annotation/target/syntactic-hash deletion.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-4-metric-naming-and-committed-dashboards (2026-07-05)"), 2026-09-01
location: n/a
reason: - **24.2-RV3 — Pre-existing: two `DeleteMemoryUnitProjectionActivityTests` fail at HEAD (unrelated to Story 24.2).** `RunAsync_HappyPath_ShouldDeleteAnnotationsBeforeTargetAndSyntacticHashLast` and `RunAsync_VectorDeleteFails_ShouldKeepSyntacticHashForRetry` fail on the full server slice (2 of 2441). Verified pre-existing by stashing the 24.2 review patches and re-running the class (still 2/3 failing), so NOT introduced by read-path caching — the delete-projection Redis hash/vector ordering area, likely from a later commit (24.3/24.4/CI). Flagged during the 24.2 code review for separate triage. Re-open trigger: whoever owns the delete-projection area investigates the NSubstitute in-order sequence assertion on annotation/target/syntactic-hash deletion.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: At HEAD, both named DeleteMemoryUnitProjectionActivityTests pass individually in Release.

### DW-530: Graph traversal treats comma-only `edgeTypes` input as an empty explicit edge-type filter instead of defaulting or rejecting.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-25-1-program-cs-decomposition (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md` summary: Graph traversal treats comma-only `edgeTypes` input as an empty explicit edge-type filter instead of defaulting or rejecting. evidence: The review traced `/api/tenants/{tenantId}/traverse`; `edgeTypes=","` produces an empty split result and assigns an empty `parsedEdgeTypes` list. This behavior existed before endpoint extraction and can return no edges where the default traversal would have applied.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs:415-417 treats null or empty edge types as defaults.

### DW-537: Hexalith.Memories.Web.Tests — including the Epic 17 machine-checked inventory/over-claim guards — is in the .slnx test inventory but absent from every tools/test-projects.*.txt lane, so it never runs in CI.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto follow-up review of spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md` summary: Hexalith.Memories.Web.Tests — including the Epic 17 machine-checked inventory/over-claim guards — is in the .slnx test inventory but absent from every tools/test-projects.*.txt lane, so it never runs in CI. evidence: grep finds no reference to Web.Tests under `.github/` or `tools/`; the `test-unit-contract` CI job runs only the five projects listed in `tools/test-projects.unit-contract.txt` (Contracts/Server/Cli/Mcp/EventStore), yet that file's own header says "Keep in sync with Hexalith.Memories.slnx test inventory." The 476-test suite runs locally/pre-commit and passed here via `dotnet exec` (DiffEngine_Disabled=true), but no CI lane executes it, so the story's fail-closed inventory guards are not CI-enforced. bUnit is in-process/docker-free, so wiring Web.Tests into the unit-contract lane is viable but must be confirmed with a headless CI run that this sandbox cannot perform. Pre-existing drift broader than Story 17.7, surfaced because 17.7's headline machine-checked guards depend on CI execution.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tools/test-projects.unit-contract.txt:8 includes Hexalith.Memories.Web.Tests and CI executes the unit-contract lane.

### DW-540: Release preflight does not recognize semantic-release's alternate first-release version message when no prior tag exists.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto follow-up review of spec-25-8-dead-code-and-topology-cleanup (2026-07-11)"), 2026-09-01
location: n/a
reason: - source_spec: `/home/administrator/projects/hexalith/memories/_bmad-output/implementation-artifacts/spec-gh-29158532353-release-preflight-stale-branch.md` summary: Release preflight does not recognize semantic-release's alternate first-release version message when no prior tag exists. evidence: Repository-pinned semantic-release 25.0.5 emits `There is no previous release, the next release version is <version>`, while the pre-existing parser expects `The next release version is <version>`; this repository already has release tags, so first-release support is outside the stale-checkout incident fix.
status: done 2026-10-28
archived: 2026-11-23
resolution: The existing terminal parser now recognizes the exact first-release version record confirmed in pinned semantic-release 25.0.8 while preserving logger provenance, collision checks and malformed/conflicting-record rejection. Fixtures cover plain/logger/ANSI records, first-release local collisions, the live 2x2 payload/logger marker matrix and payload-only failures. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/release_preflight -p '*_test.py' passed 36/36 methods (120.463s, exit 0); the subsequently strengthened diagnostic assertions also passed in the focused method (10.375s, exit 0). See spec-five-deferred-release-preflight.md. Reopen if this preflight behavior or its regression coverage is lost.

### DW-541: The new release-package topology validation — the `-PackageDirectory` throws in `tools/validate-release-packages.ps1`, the `tests/tooling/release_packages` and `tests/tooling/publish_nuget` fixtures, and the real packed-nuspec dependency closure — runs only post-merge in `release.yml`, never on the PR (`ci.yml`) lane, so package-topology and validator regressions merge green and first fail during the release run.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto follow-up review of spec-25-8-dead-code-and-topology-cleanup (2026-07-11)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-8-dead-code-and-topology-cleanup.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-8-dead-code-and-topology-cleanup.md` summary: The new release-package topology validation — the `-PackageDirectory` throws in `tools/validate-release-packages.ps1`, the `tests/tooling/release_packages` and `tests/tooling/publish_nuget` fixtures, and the real packed-nuspec dependency closure — runs only post-merge in `release.yml`, never on the PR (`ci.yml`) lane, so package-topology and validator regressions merge green and first fail during the release run. evidence: `.github/workflows/ci.yml` has no step that runs `validate-release-packages.ps1 -PackageDirectory`, no `python -m unittest` over `tests/tooling/release_packages` or `tests/tooling/publish_nuget`, and no `dotnet pack`; the `release.yml` bare invocation passes no `-PackageDirectory` (skipping the whole new block), the `release_packages` fixtures run only inside `release.yml`, and the real-package throws fire only inside `semantic-release` → `pack-release.ps1`. A PR that re-adds a `Hexalith.Memories.*` ProjectReference to the Redis compatibility package, drifts the Mcp→ServiceDefaults dependency version out of lockstep, or edits the ServiceDefaults/Redis/publish tooling passes all PR checks — the only PR-lane guard, `BackendProjects_ShouldNotUseRedisCompatibilityPackageAsDependencyFacade`, asserts csproj text, not packed nuspec dependency graphs. `tests/tooling/publish_nuget/publish_nuget_test.py` is edited by this story yet is discovered by no CI lane at all. Pre-existing CI-lane architecture (release validation has always run at release time), surfaced by Story 25.8 adding substantial new post-merge-only validation; closing it means wiring the tooling fixtures (and ideally a pack plus `-PackageDirectory` validation) into the PR lane, which must be confirmed with a headless CI run this sandbox cannot perform.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: .github/workflows/ci.yml:289-293 runs release_packages and publish_nuget tests; line 330 runs pack-release.ps1 with PackageOnly.

### DW-547: [HIGH — gating, environment-blocked] The mandatory no-skip disposable-cluster DAPR rollout (`tools/verify-production-deployment.ps1`) has never executed; every runtime AC (AC-3/4/5 aggregate-health/degradation/fail-closed + AC-1 container-start) rests on it.

origin: migrated from legacy ledger ("Deferred from: code review of spec-26-1-production-deployment-artifacts (2026-07-12)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md` summary: [HIGH — gating, environment-blocked] The mandatory no-skip disposable-cluster DAPR rollout (`tools/verify-production-deployment.ps1`) has never executed; every runtime AC (AC-3/4/5 aggregate-health/degradation/fail-closed + AC-1 container-start) rests on it. evidence: Dev sandbox lacks `docker`/`kind`; the story is correctly at `review`, not `done`. Must run green with ZERO skips on CI/an operator cluster before `done`. Prerequisite: the verifier's image-tag naming mismatch (patch finding, `verify-production-deployment.ps1:189-190` vs `publish-containers.ps1:64,72`) will likely make the first run fail at `docker tag` — fix it before relying on this gate. Re-open trigger: any change to the deploy topology, health/ACL semantics, or container publication.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 27.3 line 1633 records qualifying CI run 33400812038 at the reviewed source with all required steps.

### DW-554: [LOW] Case-scoped restore does not enforce per-record case membership.

origin: migrated from legacy ledger ("Deferred from: code review of story-26.2 (2026-07-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/26-2-backup-and-restore.md
reason: - source_spec: `_bmad-output/implementation-artifacts/26-2-backup-and-restore.md` summary: [LOW] Case-scoped restore does not enforce per-record case membership. evidence: `RestoreDataPlaneActivity.RunAsync` (`:71-124`) restores every case/unit/edge in the envelope and never reads `input.CaseId`; `ImportRequestValidator` checks only `manifest.CaseId`. No cross-tenant impact (caller is tenant-authorized). Re-open trigger: hardening the import validator to reject records outside the route case, or a multi-case case-scoped-export defect.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: RestoreDataPlaneActivity.cs:105-116 validates case, memory-unit, and manifest targets before writes.

### DW-557: [LOW] Re-index treats a missing syntactic hash as success; `RestoredMemoryUnits` counts the data-plane total.

origin: migrated from legacy ledger ("Deferred from: code review of story-26.2 (2026-07-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/26-2-backup-and-restore.md
reason: - source_spec: `_bmad-output/implementation-artifacts/26-2-backup-and-restore.md` summary: [LOW] Re-index treats a missing syntactic hash as success; `RestoredMemoryUnits` counts the data-plane total. evidence: `RestoreReindexUnitActivity.RunAsync` (`:85-95`) returns `RestoreReindexResult(id, 0)` when the syntactic hash is absent, and `RestoreWorkflow` (`:68-71`) reports `RestoredMemoryUnits` from the data-plane count — so a partially-failed restore could report `completed` with full counts and units that are `Indexed` but have no `:vec:` vectors. Largely unreachable in the happy path (the data-plane activity writes every hash first and fails the workflow if it can't). Re-open trigger: any change that decouples data-plane restore from re-index, or an observed partial-restore incident.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: RestoreWorkflow.cs:47-75 totals actual ProcessedMemoryUnits, and restore reindexing fails when syntactic content is missing.

### DW-572: Reconcile the access-telemetry retention deferred-entry schema, accepted-debt validation, and proposal wording before using that evidence to close A41.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-one-shot-artifact-tracking.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-one-shot-artifact-tracking.md` summary: Reconcile the access-telemetry retention deferred-entry schema, accepted-debt validation, and proposal wording before using that evidence to close A41. evidence: Blind review found non-canonical `Target artifacts:` and `Re-open/claim trigger:` labels, a validator that accepts incomplete debt metadata, and contradictory proposed/applied and open-action wording in the concurrent A41 artifacts; these issues predate and are outside the one-shot tracking correction.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: Commit e335a89b and tools/verify_access_telemetry_lifecycle.py:1949-1961 require a published resolved A41 state and full evidence.

### DW-573: Reconcile the architecture's structured access-log storage claim with the documented JSON-console telemetry implementation.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-one-shot-artifact-tracking.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-one-shot-artifact-tracking.md` summary: Reconcile the architecture's structured access-log storage claim with the documented JSON-console telemetry implementation. evidence: Blind review found that `architecture.md` describes a structured log file while `docs/dev/telemetry.md` documents console emission plus an operator-selected external pipeline; this unrelated documentation conflict predates the one-shot tracking correction.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/architecture.md:227 and docs/dev/telemetry.md:27 consistently define JSON console plus optional OTLP without an owned collector.

### DW-574: Resolve opaque-ID error-code and mixed GUID-form fallback contradictions before implementing the consistency-inspect proposal.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-one-shot-artifact-tracking.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-one-shot-artifact-tracking.md` summary: Resolve opaque-ID error-code and mixed GUID-form fallback contradictions before implementing the consistency-inspect proposal. evidence: Blind review found that the concurrent proposal both preserves and changes the unknown-ID error contract and omits the mixed GUID-N/GUID-D backend case that can suppress fallback; this is outside the one-shot tracking correction.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: ConsistencyEndpointTests.cs:198-222 proves opaque identifier misses return 404 without GUID syntax.

### DW-577: Align the repository's OpenTelemetry core packages with the versions imported by the current Hexalith.Builds pointer so the exact working tree restores and builds again.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-consistency-inspect-opaque-id-contract.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-consistency-inspect-opaque-id-contract.md` summary: Align the repository's OpenTelemetry core packages with the versions imported by the current Hexalith.Builds pointer so the exact working tree restores and builds again. evidence: Exact-tree restore/build fails with NU1605 because Hexalith.Builds@8e0e2da imports OTLP exporter and hosting 1.17.0 while Directory.Packages.props pins OpenTelemetry core 1.16.0; the opaque-ID change neither caused nor is authorized to alter that concurrent dependency state.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: references/Hexalith.Builds/Props/Directory.Packages.props:266-273 aligns OpenTelemetry core and exporters at 1.18.0.

### DW-579: Restate or intentionally retire the `docs/operations/rate-limiting.md` documentation obligation dropped from the `20.5-A41-ACCESS-TELEMETRY-RETENTION` target-artifact list.

origin: migrated from legacy ledger ("Deferred from: code review of 27-1-access-telemetry-retention-ownership-decision (2026-07-17)"), 2026-09-01
location: _bmad-output/implementation-artifacts/27-1-access-telemetry-retention-ownership-decision.md
reason: - source_spec: `_bmad-output/implementation-artifacts/27-1-access-telemetry-retention-ownership-decision.md` summary: Restate or intentionally retire the `docs/operations/rate-limiting.md` documentation obligation dropped from the `20.5-A41-ACCESS-TELEMETRY-RETENTION` target-artifact list. evidence: The concurrent A41-entry rewrite in commit `8bb0708a` (sprint-change-proposal scope, not Story 27.1) replaced the old `Target artifact: docs/operations/rate-limiting.md and the future access-telemetry storage/purge implementation` line with a new target list that omits rate-limiting.md entirely, leaving that file's documentation obligation without a stated disposition. The fourth code-review pass of Story 27.1 (2026-07-17) surfaced the orphaned obligation; ownership belongs to the A41/Story 27.4 close-out coordination after Story 27.3 qualification, not this decision story.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: Commit e335a89b and docs/operations/rate-limiting.md:161-168 restore the obligation.
decision: 2026-09-01 Restore obligation — Restore the document to A41 or Story 27.4 targets and reconcile it during close-out.
decision: 2026-09-01 Restore obligation — Restore the document to A41 or Story 27.4 targets and reconcile it during close-out.

### DW-588: Live test-count totals recorded in the 27.3 Change Log predate current HEAD.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-21)"), 2026-09-01
location: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md
reason: - Live test-count totals recorded in the 27.3 Change Log predate current HEAD. - ID: 27.3-CR2 - Status: resolved 2026-07-26 — the live runner recount executes in this sandbox and was run again by dev-story. - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 1/3) - Target artifact: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md - Re-open trigger: before Story 27.3 advances to done, or when any File List assembly changes. - Evidence: recount executed 2026-07-26 by dev-story on a clean tree at HEAD `a6753c11` with fresh Release builds (0 warnings, 0 errors). Pre-development: Server.Tests 2,190 / `bd27c3da547f6efacc2fc9ce9abd2360794c77e52e4a5fd7c6a4a5e73a28b4d0`, IntegrationTests 297 / `7836151bdf59ff8712f59911ed138a2f7afc792a7c4d2415c64122695c163856`, AccessTelemetry.Tests 55 / `973244b8ebcdfd55eeaf01ba56b8f33a1836aee158a98906817b5a5b2e3e60ef`, Cli.Tests 384 / `55e179bb6678fb671b1b342eeef71876b5f2f2c6106903c36507bb16769de312`. Command: `DiffEngine_Disabled=true dotnet exec <assembly> -list methods -noLogo | grep -E '^Hexalith\.'`. - Rationale: The entry's recorded figures (Server 2,188 / Integration 297 / AccessTelemetry 43) were stale: they predated the chunk-1 and chunk-2 review patches. The correct pre-development figures at HEAD `a6753c11` are recorded in the Evidence field above, and the post-development figures are in the 2026-07-26 `dev-story` Change Log row. The original claim that a full live runner recount "could not be executed in this sandbox" is false and is corrected here.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md:15 records Status: done and the corrected recount.

### DW-589: recordId charset is not validated before it is interpolated into the Dapr state key.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-21)"), 2026-09-01
location: src/Hexalith.Memories.AccessTelemetry/Lifecycle/DaprAccessTelemetryStateStore.cs
reason: - recordId charset is not validated before it is interpolated into the Dapr state key. - ID: 27.3-CR3 - Status: open - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 1/3) - Target artifact: src/Hexalith.Memories.AccessTelemetry/Lifecycle/DaprAccessTelemetryStateStore.cs - Re-open trigger: a RecordId containing '/' or other key-delimiter characters can reach GetRecordKey/GetBucketKey. - Rationale: GetRecordKey builds `records/{shard}/{recordId}` and GetShard only guards null/whitespace; confirm the AccessTelemetryRecord contract constrains RecordId to a safe charset, otherwise add explicit validation.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: DaprAccessTelemetryStateStore.cs:40 canonicalizes before key construction and AccessTelemetryCanonicalizer enforces uppercase Crockford ULIDs.

### DW-590: Recompute the 27.3 Change Log Server.Tests story-vs-external split at the final-chunk reconciliation.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-21)"), 2026-09-01
location: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md
reason: - Recompute the 27.3 Change Log Server.Tests story-vs-external split at the final-chunk reconciliation. - ID: 27.3-CR4 - Status: resolved 2026-07-26 — the Server story/external attribution is restated and the recompute is done. - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 1/3) - Target artifact: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md - Re-open trigger: before Story 27.3 advances to done / at the final-chunk code-review ledger reconciliation. - Evidence: the authoritative equation is `2,157 create + 6 Story 27.3 + 1 Story 31.1 + 26 external = 2,190`, recorded by the 2026-07-26 chunk-3b `code-review` Change Log row and restated in the 2026-07-26 `dev-story` row. It supersedes both the recorded `+1/+30` and this entry's own `+5/+26` target, which was correct only at Server 2,188. The `+1` is `OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal`, which follows Story 31.1 with `deploy/openbao/values.yaml` per the 2026-07-26 Administrator decision. Live discovery at HEAD `a6753c11` confirms Server 2,190 at hash `bd27c3da547f6efacc2fc9ce9abd2360794c77e52e4a5fd7c6a4a5e73a28b4d0`; the 2026-07-26 dev-story phase added no Server method, so the equation is unchanged after it. - Rationale: 4 Story-27.3 C1 methods (Adr_C1SourceEventMapping, Adr_C1TypedStateAndNullableMapping, Adr_C1QueryAndErrorMappings, Adr_ProductionAdapterQualification in AccessTelemetryRetentionDecisionTests.cs 6->10; plus ProductionDeploymentArtifactsTests +2) are booked under the +30 external delta rather than the +1 story delta. Recompute with live discovery (expected Server +5 story / +26 external) when the final review chunk finalizes the ledger. Administrator approved deferring the recompute to the final chunk on 2026-07-21.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 27.3 records the reconciled Server.Tests total as 2,190.

### DW-591: Split the four-image release/publish pipeline out of Story 27.3 into a newly numbered story.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-21)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md
reason: - Split the four-image release/publish pipeline out of Story 27.3 into a newly numbered story. - ID: 27.3-CR5 - Status: resolved 2026-07-26 — split executed by the approved Sprint Change Proposal 2026-07-26 into Epic 30 / Story 30.1 (`epics.md`), registered in `sprint-status.yaml`, and removed from Story 27.3's File List. - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 1/3) - Target artifact: _bmad-output/planning-artifacts/epics.md - Re-open trigger: before Story 27.3 advances to done; the release/publish-pipeline work must own a separate story. - Evidence: `_bmad-output/planning-artifacts/sprint-change-proposal-2026-07-26-readiness-coherence-and-27-3-splits.md` (approved 2026-07-26) enumerates the ten transferred paths; `_bmad-output/planning-artifacts/epics.md` carries Epic 30 / Story 30.1; `_bmad-output/implementation-artifacts/sprint-status.yaml` registers `30-1-...` as `backlog`; Story 27.3's File List no longer declares any of the ten paths. - Rationale: The four-image publish/partial-recovery pipeline (CiTestInventoryTests.cs + tests/tooling/publish_containers/*) is independently demonstrable and was ledgered as an external CI/CD lane, yet is bundled into the single C1 adapter-qualification slice. Administrator approved splitting it into a new story via correct-course on 2026-07-21; 27.3's File List and ledger shrink to adapter/qualification scope.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: epics.md and sprint-status.yaml register the Epic 30 release/publish stories.

### DW-592: Fail-closed `done` blockers: chunk 3 unreviewed; live method/case recount not runnable in this sandbox; Server story/external split +1/+30 -> +5/+26 (see DW 27.3-CR4). Story stays `in-progress`.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile chunk 2 (2026-07-21)"), 2026-09-01
location: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md
reason: - Fail-closed `done` blockers: chunk 3 unreviewed; live method/case recount not runnable in this sandbox; Server story/external split +1/+30 -> +5/+26 (see DW 27.3-CR4). Story stays `in-progress`. - ID: 27.3-CR18 - Status: resolved 2026-07-26 — chunk 3a and chunk 3b are now reviewed and the live recount ran successfully; the surviving obligations are DW 27.3-CR4 (Server attribution) and the open review action items. (`superseded` is not one of the register's four documented statuses; corrected to `resolved` on 2026-07-26 by dev-story.) - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 2/3) - Target artifact: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md - Re-open trigger: superseded; do not reopen under this ID. - Evidence: chunk 3a (2026-07-26, HEAD `159d7216`) and chunk 3b (2026-07-26, HEAD `c9dfb06f`) are both recorded in **Code Review Evidence** of the story file, and the live recount executed successfully at `159d7216` (Server 2,190 / IntegrationTests 297 / AccessTelemetry.Tests 55). The surviving obligation is tracked separately as DW 27.3-CR4.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 27.3 records completed chunk-3a/chunk-3b review and a successful live recount.

### DW-594: `maxConns: 64` x 2 replicas (128) can exceed PostgreSQL `max_connections=100` under the C1 two-writer load; reconcile before/at the load probe.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile chunk 2 (2026-07-21)"), 2026-09-01
location: deploy/kubernetes/base/dapr/access-telemetry-store.yaml:25
reason: - ~~`maxConns: 64` x 2 replicas (128) can exceed PostgreSQL `max_connections=100` under the C1 two-writer load; reconcile before/at the load probe.~~ [deploy/kubernetes/base/dapr/access-telemetry-store.yaml:25] — **resolved 2026-07-26 (dev-story)**: `maxConns` lowered to `40`, so `2 x 40 + 3 superuser-reserved + 10 evidence sessions = 93 <= max_connections 100`. The derivation is a comment on the metadata entry and is enforced by the new `ProductionDeploymentArtifactsTests.ProductionOverlay_AccessTelemetryConnectionPoolFitsPostgreSqlMaxConnections`, which failed RED at `141 > 100` before the fix.
status: done 2026-07-26
archived: 2026-11-23
resolution: story)**: `maxConns` lowered to `40`, so `2 x 40 + 3 superuser-reserved + 10 evidence sessions = 93 <= max_connections 100`. The derivation is a comment on the metadata entry and is enforced by the new `ProductionDeploymentArtifactsTests.ProductionOverlay_AccessTelemetryConnectionPoolFitsPostgreSqlMaxConnections`, which failed RED at `141 > 100` before the fix.

### DW-595: Verification coverage gap: `skipVerify:"false"`, pg_hba `hostnossl...reject`, init-SQL least-privilege grants, new RBAC secret-reader Roles, `actorStateStore:"true"`, and the telemetry ACL are unbound by static guard tests; add assertions to the chunk-1 guard tests.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile chunk 2 (2026-07-21)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs
reason: - ~~Verification coverage gap: `skipVerify:"false"`, pg_hba `hostnossl...reject`, init-SQL least-privilege grants, new RBAC secret-reader Roles, `actorStateStore:"true"`, and the telemetry ACL are unbound by static guard tests; add assertions to the chunk-1 guard tests.~~ [tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs] — **resolved 2026-07-26 (dev-story)**: all six surfaces are now bound by `ProductionDeploymentArtifactsTests.ProductionOverlay_AccessTelemetryProfileSecurityContractsAreBound`. Because the guard passed on first authoring, it was mutation-proven rather than RED-proven: six independent drift injections (`skipVerify:"true"`, `actorStateStore:"false"`, dropped `hostnossl ... reject`, RBAC verbs widened to `get,list`, ACL `defaultAction: allow`, and an extra secret smuggled into `allowedSecrets`) each failed the suite, and the baseline returned green after every revert.
status: done 2026-07-26
archived: 2026-11-23
resolution: story)**: all six surfaces are now bound by `ProductionDeploymentArtifactsTests.ProductionOverlay_AccessTelemetryProfileSecurityContractsAreBound`. Because the guard passed on first authoring, it was mutation-proven rather than RED-proven: six independent drift injections (`skipVerify:"true"`, `actorStateStore:"false"`, dropped `hostnossl ... reject`, RBAC verbs widened to `get,list`, ACL `defaultAction: allow`, and an extra secret smuggled into `allowedSecrets`) each failed the suite, and the baseline returned green after every revert.

### DW-598: 27.3-CR23: chunk 3b unreviewed; fail-closed for `done`. (Renumbered 2026-07-26 by code review, chunk 3b: this entry was minted as `27.3-CR7`, colliding with the existing `DW 27.3-CR7` create-story-verifier entry. Both were open and both were cited as `done` blockers, so the ID resolved to two unrelated obligations. Resolved 2026-07-26: chunk 3b has now been reviewed; this entry is closed by that review. Renumbered again 2026-07-27 by code review, chunk 3: a later, unrelated entry — the AC6/C2 production-deployment-verification red-run record — was independently minted as `27.3-CR17`, recreating the identical collision this entry was renumbered once already to escape. This entry, being resolved and historical, is renumbered to `27.3-CR18` rather than the active, currently-cited `27.3-CR17`. Renumbered a third time 2026-07-27 by dev-story: `27.3-CR18` was itself already taken by the resolved chunk-2 fail-closed-blockers entry above, so that renumber recreated the very collision it was performing. This entry moves to `27.3-CR23`, the first free ID; the pre-existing `27.3-CR18` above keeps the ID it held first. The recurrence is now bound by `CiTestInventoryTests.DeferredWorkRegister_RealRepo_DeclaresEachIdExactlyOnce`, which failed RED on this exact duplicate.) The eight governance/planning record

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-26)"), 2026-09-01
location: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md
reason: - **27.3-CR23 - chunk 3b unreviewed; fail-closed for `done`.** (Renumbered 2026-07-26 by code review, chunk 3b: this entry was minted as `27.3-CR7`, colliding with the existing `DW 27.3-CR7` create-story-verifier entry. Both were open and both were cited as `done` blockers, so the ID resolved to two unrelated obligations. Resolved 2026-07-26: chunk 3b has now been reviewed; this entry is closed by that review. **Renumbered again 2026-07-27 by code review, chunk 3:** a later, unrelated entry — the AC6/C2 production-deployment-verification red-run record — was independently minted as `27.3-CR17`, recreating the identical collision this entry was renumbered once already to escape. This entry, being resolved and historical, is renumbered to `27.3-CR18` rather than the active, currently-cited `27.3-CR17`. **Renumbered a third time 2026-07-27 by dev-story:** `27.3-CR18` was itself already taken by the resolved chunk-2 fail-closed-blockers entry above, so that renumber recreated the very collision it was performing. This entry moves to `27.3-CR23`, the first free ID; the pre-existing `27.3-CR18` above keeps the ID it held first. The recurrence is now bound by `CiTestInventoryTests.DeferredWorkRegister_RealRepo_DeclaresEachIdExactlyOnce`, which failed RED on this exact duplicate.) The eight governance/planning record - ID: 27.3-CR23 - Status: resolved 2026-07-26 — chunk 3b reviewed; all in-scope chunks are now complete. - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 3a/3) - Target artifact: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md - Re-open trigger: resolved; a new chunk would need a new ID. - Evidence: the chunk-3b record in **Code Review Evidence** of the story file (8 governance/planning paths, 2,264 diff lines at HEAD `c9dfb06f`, manifest SHA-256 `605152e597357936680f5f171d9a87e09dfcb7887e21ecd953bfab6d550d6344`), which states that chunk 3b completes path-level review coverage. paths of Story 27.3 (story file, `epics.md`, `architecture.md`, the 2026-07-20 sprint change proposal, `deferred-work.md`, `sprint-status.yaml`, and the create-scope and adapter-profile evidence packets; 2,076 diff lines) have not been reviewed. Per `story-phase-ledger.md`, an intermediate chunk may emit findings but cannot finalize the ledger or synchronize completion status. Owner: Story 27.3 review owner. Consequence: the final `code-review` row cannot be appended and Story 27.3 cannot reach `done`. Reopen trigger: run code review over the chunk-3b path set, then append the final row carrying evidence that all three chunks are complete.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 27.3 records the completed chunk-3b review closing 27.3-CR23.

### DW-600: 27.3-CR9: commit `358bef35` bypasses the Conventional Commits contract. Its subject carries

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-26)"), 2026-09-01
location: .githooks / commitlint configuration
reason: - **27.3-CR9 - commit `358bef35` bypasses the Conventional Commits contract.** Its subject carries - ID: 27.3-CR9 - Status: open - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 3a/3) - Target artifact: .githooks / commitlint configuration - Re-open trigger: confirm the commit-msg hook rejects a missing type prefix, and decide whether the omitted product change needs a follow-up release note. - Rationale: Commit `358bef35` carries no Conventional Commits type prefix, and its body lists only the three new test files while omitting the `InMemoryAccessTelemetryStateStore.cs` purge-ordering product change in the same commit. It is already published on `main`, so correcting the message needs a history rewrite; the durable fix is the commit-msg gate, not this commit. Owner: repository workflow owner. Consequence: release semantics and the changed-surface audit trail are both wrong for that one commit. no type prefix and its body enumerates only the three new test files, omitting the `InMemoryAccessTelemetryStateStore.cs` purge-ordering product change in the same commit. The commit is already published on `main`, so correcting the message itself would require a history rewrite. Owner: repository workflow owner. Consequence: `feat`/`fix` release semantics and the changed-surface audit trail are both wrong for that commit. Reopen trigger: confirm the commit-msg hook rejects a missing type prefix, and record whether the omitted product change needs a follow-up release note.
status: done 2026-10-28
archived: 2026-11-23
resolution: Recorded the omitted expiry timestamp ordering change from canonical commit 358bef352bf657bcd2a7c4e91cb0a6d298c3f7a4 in docs/dev/release-runbook.md, including its in-memory test-adapter scope. Real commit-msg fixtures reject untyped headers and preserve valid commits; published history is retained. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/commitlint -p '*_test.py' -v passed 13/13 methods (exit 0); see spec-five-deferred-commit-validation.md. Reopen if the gate or caller contract permits these bypasses again.
decision: 2026-09-01 Add follow-up note — Add a release-note correction and regression-test the commit-msg gate.
decision: 2026-09-01 Add follow-up note — Add a release-note correction and regression-test the commit-msg gate.

### DW-616: The local commitlint hook fails open when repository dependencies are absent.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: The local commitlint hook fails open when repository dependencies are absent. evidence: `.githooks/commit-msg` prints an installation hint but exits successfully when `node_modules/.bin/commitlint` is unavailable, contrary to mandatory local validation policy.
status: done 2026-10-28
archived: 2026-11-23
resolution: .githooks/commit-msg now exits 1 with npm ci guidance if the pinned CLI is absent or non-executable. Disposable real Git commit fixtures prove no commit is created and no downstream gate is reached in either case. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/commitlint -p '*_test.py' -v passed 13/13 methods (exit 0); see spec-five-deferred-commit-validation.md. Reopen if the gate or caller contract permits these bypasses again.

### DW-617: Commitlint default ignores allow merge- and version-shaped messages through the stated every-commit policy.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: Commitlint default ignores allow merge- and version-shaped messages through the stated every-commit policy. evidence: `commitlint.config.mjs` does not disable default ignores, so commitlint's built-in ignored message shapes are outside the configured Conventional Commit rules.
status: done 2026-10-28
archived: 2026-11-23
resolution: commitlint.config.mjs disables built-in ignores. Pinned-CLI and actual-hook fixtures reject merge, version, revert, reapply and fixup/squash subjects that lack a valid Conventional Commit header; all eleven supported types remain accepted. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/commitlint -p '*_test.py' -v passed 13/13 methods (exit 0); see spec-five-deferred-commit-validation.md. Reopen if the gate or caller contract permits these bypasses again.

### DW-618: Main-push commitlint runs can cancel an earlier range before it is validated.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: Main-push commitlint runs can cancel an earlier range before it is validated. evidence: The workflow groups all main pushes together with `cancel-in-progress: true`, while each reusable run validates only its event-specific before-to-after range.
status: done 2026-10-28
archived: 2026-11-23
resolution: .github/workflows/commitlint.yml assigns every main push a run_id-specific group and limits cancellation to pull_request events. Parsed caller fixtures pin these expressions and preserve PR supersession; distinct groups protect queued as well as running push ranges. Actual GitHub scheduling is not executed locally. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/commitlint -p '*_test.py' -v passed 13/13 methods (exit 0); see spec-five-deferred-commit-validation.md. Reopen if the gate or caller contract permits these bypasses again.

### DW-619: Contributor guidance still recommends the forbidden chore branch and commit type.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: Contributor guidance still recommends the forbidden chore branch and commit type. evidence: `CONTRIBUTING.md` contains `chore/<short-name>` and `chore:` examples while the shared baseline and current commitlint type enum forbid `chore`.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: Commit 7df55c12 records the correction; the root baseline permits the chore commit type.

### DW-620: The dirty commitlint policy and PR-title workflow changes lack negative behavioral verification.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: The dirty commitlint policy and PR-title workflow changes lack negative behavioral verification. evidence: Repository tests do not execute the hook against an invalid message, reject forbidden message shapes through the pinned config, or contract-test PR-title edit wiring.
status: done 2026-10-28
archived: 2026-11-23
resolution: Retained executable policy/hook tests use the installed pinned CLI and actual git commit in disposable repositories, with only unrelated downstream gates isolated. Parsed caller checks retain PR edited triggers, exact title forwarding and mandatory shared-validator invocation. CLI and hook matrices reject invalid messages and accept valid controls; remote reusable execution is outside local evidence. Verification: PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/commitlint -p '*_test.py' -v passed 13/13 methods (exit 0); see spec-five-deferred-commit-validation.md. Reopen if the gate or caller contract permits these bypasses again.

### DW-621: Plain internal OperationCanceledException timeout mapping in the Tenants REST client lacks regression tests.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: Plain internal OperationCanceledException timeout mapping in the Tenants REST client lacks regression tests. evidence: The new header- and body-phase catches handle `OperationCanceledException`, but tests throw only the narrower `TaskCanceledException` unless caller cancellation is requested.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantsRestQueryClientTests.cs:911 and :929 cover plain non-caller OperationCanceledException at header and body reads and map it to timeout.

### DW-622: Tenants invalid-cursor transport mapping is not integrated with gateway retry coverage.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: Tenants invalid-cursor transport mapping is not integrated with gateway retry coverage. evidence: REST-client tests stop at the `InvalidCursor` enum and gateway tests inject an already mapped `invalid-cursor` exception, leaving `ToReasonCode` disconnected from page-one recovery tests.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantsRestQueryClientTests.cs:468 distinguishes invalid cursors and TenantQueryGatewayTests.cs:2362 verifies typed transport mapping before recovery.

### DW-623: Independent tenant-detail and member read fault containment lacks page-level verification.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: Independent tenant-detail and member read fault containment lacks page-level verification. evidence: The page now maps each faulted initial read to its own unavailable state, but existing tests cover pending success and cancellation rather than either read faulting independently.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantDetailSurfaceTests.cs:2378 verifies each independently faulted initial detail/member read while the sibling is still observed.

### DW-624: The Tenants member paging state machine has only happy-path coverage.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: The Tenants member paging state machine has only happy-path coverage. evidence: Existing tests do not verify retained previous data, invalid-cursor recovery, failed-page state preservation, the 50-entry history cap, or navigation from an empty later page.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantDetailSurfaceTests.cs covers the 50-row cap, invalid-cursor recovery, and failed refresh retaining confirmed rows.

### DW-625: Failed refresh-subscription retry and duplicate-subscription protection lack verification.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: Failed refresh-subscription retry and duplicate-subscription protection lack verification. evidence: Tests do not assert `Empty.IsSubscribed` is false followed by successful retry, nor exercise the audit page's in-flight setup guard under overlapping parameter passes.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantReadRefreshSubscriptionTests.cs:254-268 proves failed leases are unsubscribed and retry succeeds; TenantAuditPageTests.cs:167 covers overlapping setup.

### DW-626: The Tenants command-side URI scheme gate lacks non-HTTP composition tests.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-resolve-story-gate-commit-path.md` summary: The Tenants command-side URI scheme gate lacks non-HTTP composition tests. evidence: Existing malformed-scheme theories vary only `Tenants:BaseAddress` while retaining a valid EventStore address, so command-gateway fallback is not pinned.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantsUiCompositionTests.cs:622-640 covers non-HTTP and malformed EventStore base addresses.

### DW-628: Chunked review is incomplete. Chunk 3 (governance/planning records) of the 2026-07-29 three-chunk review has not started, and 15 chunk-1 findings remain unchecked (2 `[Review][Decision]`, 13 `[Review][Patch]`). Already tracked as `DW 27.3-CR28` with the reopen trigger "before Story 27.3 leaves `in-progress`"; recorded here because `story-phase-ledger.md` makes it a fail-closed blocker — an intermediate chunk cannot finalize the ledger or set `done`. Owner: Story 27.3 review owner.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-30)"), 2026-09-01
location: n/a
reason: - Chunked review is incomplete. Chunk 3 (governance/planning records) of the 2026-07-29 three-chunk review has not started, and 15 chunk-1 findings remain unchecked (2 `[Review][Decision]`, 13 `[Review][Patch]`). Already tracked as `DW 27.3-CR28` with the reopen trigger "before Story 27.3 leaves `in-progress`"; recorded here because `story-phase-ledger.md` makes it a fail-closed blocker — an intermediate chunk cannot finalize the ledger or set `done`. Owner: Story 27.3 review owner.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Story 27.3 line 625 explicitly records both review chunks complete.

### DW-629: `tools/check-story-review-readiness.py` exits `1` for Story 27.3 on the default branch through the empty-changed-set fail-closed path, not through any File List defect. Re-verified 2026-07-30 by code review: the same gate exits `0` with `Story review readiness validation passed.` when given the real reviewed changed set via `--changed-files-file` (8 in-scope paths, and 11 paths including the declared-excluded `references/` gitlinks). Owner: the concurrent `spec-resolve-story-gate-commit-path` session. Re-open trigger: when that spec lands, confirm the bare `--story-key` invocation is no longer a vacuous or misleading signal for a governed story on `main`.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-30)"), 2026-09-01
location: tools/check-story-review-readiness.py
reason: - `tools/check-story-review-readiness.py` exits `1` for Story 27.3 on the default branch through the empty-changed-set fail-closed path, not through any File List defect. Re-verified 2026-07-30 by code review: the same gate exits `0` with `Story review readiness validation passed.` when given the real reviewed changed set via `--changed-files-file` (8 in-scope paths, and 11 paths including the declared-excluded `references/` gitlinks). Owner: the concurrent `spec-resolve-story-gate-commit-path` session. Re-open trigger: when that spec lands, confirm the bare `--story-key` invocation is no longer a vacuous or misleading signal for a governed story on `main`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: tools/check-story-review-readiness.py:851-855 rejects empty changed sets with a clear fail-closed message.

### DW-633: Fix integration-fast Dapr actor Connection refused failures from CI run 30990821240 (rate limiting + tenant configuration tests against 127.0.0.1:35131).

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: n/a
reason: - source_spec: none summary: Fix integration-fast Dapr actor Connection refused failures from CI run 30990821240 (rate limiting + tenant configuration tests against 127.0.0.1:35131). evidence: Split from the CI fix intent so BMAD customization fixture drift can ship independently without waiting on sidecar/harness diagnosis.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/24-6-graph-content-level-tenant-isolation-evidence.md:78 records the recovered actor-proxy checkpoint as complete.

### DW-638: Align Story 24.6 Cross-Tenant Negative Evidence with the three axis-specific search classes required before removing the all-axis test.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md` summary: Align Story 24.6 Cross-Tenant Negative Evidence with the three axis-specific search classes required before removing the all-axis test. evidence: Review found the registered 24.6 evidence contract omits GraphScopedSearchIntegrationTests, SyntacticSearchIntegrationTests, and SemanticSearchIntegrationTests that Dev Notes and Planned Verification require citing.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/24-6-graph-content-level-tenant-isolation-evidence.md:85-87 lists all three required axis-specific test classes.
decision: 2026-09-01 Add axis-specific evidence — Add three axis-specific integration classes or equivalent cases without weakening the all-axis proof.
decision: 2026-09-01 Add axis-specific evidence — Add three axis-specific integration classes or equivalent cases without weakening the all-axis proof.

### DW-639: Resolve Story 24.7 AC1 wording so missing FT.INFO dimensions fail closed instead of ambiguous “all available” vs “all three” agreement.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md` summary: Resolve Story 24.7 AC1 wording so missing FT.INFO dimensions fail closed instead of ambiguous “all available” vs “all three” agreement. evidence: The approved proposal says “all available values agree” while the registered story and epics.md require “all three values agree,” leaving undefined behavior when one index dimension is missing.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/24-7-tenant-configured-vector-dimension-verification.md:24 and TenantIsolationVerifier.cs:808 show agreement validation that fails closed when dimensions are missing.
decision: 2026-09-01 Fail closed — Return incomplete verification whenever any required FT.INFO dimension is absent and test each field.
decision: 2026-09-01 Fail closed — Return incomplete verification whenever any required FT.INFO dimension is absent and test each field.

### DW-640: Define blank or whitespace-only tenantId handling for Story 24.9 marker diagnostics.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md` summary: Define blank or whitespace-only tenantId handling for Story 24.9 marker diagnostics. evidence: Edge-case review showed proven-active hashes with empty/whitespace tenantId are unclassified and can be mislabeled as foreign contamination.
status: done 2026-11-23
archived: 2026-11-23
resolution: Blank and whitespace-only markers now use the missing-marker diagnosis. VerifyAsync_ActiveFamilyMarkerEvidence_MissingAndForeignFailClosed covers all three active semantic families.
decision: 2026-09-01 Treat as missing marker — Classify blank tenantId as incomplete structural evidence and use non-destructive remediation.
decision: 2026-09-01 Treat as missing marker — Classify blank tenantId as incomplete structural evidence and use non-destructive remediation.

### DW-656: The verifier class-level contract had been narrowed beyond Story 24.6.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **The verifier class-level contract had been narrowed beyond Story 24.6.** - ID: 24.6-CR-W5 - Status: resolved - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Evidence: Fifth-pass Decision D2 restored the broad class-level architectural-isolation XML summary and kept the structural-only hedge local to `CheckGraphIsolationAsync`; focused verifier tests passed after the repair. - Re-open trigger: A future change again applies the graph-specific structural-only limitation to the verifier's class-wide Redis and semantic responsibilities.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:21-22 restores the broad class summary.

### DW-657: Non-passing graph-isolation branches do not repeat the structural-only label.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Non-passing graph-isolation branches do not repeat the structural-only label.** - ID: 24.6-CR-W6 - Status: resolved - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Evidence: E-P12 prefixed the missing-graph and backend-unavailable `GraphIsolation.Details` branches with the structural-only label, confirmed by inspection of `TenantIsolationVerifier.cs`. The focused verifier, runbook, and authorization gate (the same three classes as the 86-case snapshot, since revised) passed 101/101 on 2026-08-29 after the `references/Hexalith.Builds` submodule bump unblocked the build; see the twelfth-pass Change Log row on `24-6-graph-content-level-tenant-isolation-evidence.md`. - Re-open trigger: An operator or automated consumer interprets a failed or unavailable `GraphIsolation` result as graph-content proof, or those branch messages are otherwise revised.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantIsolationVerifier.cs:448 and :915-918 qualify missing/backend-unavailable results as structural-only.

### DW-658: The HTTP-visible graph detail has no explicit length or format contract.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **The HTTP-visible graph detail has no explicit length or format contract.** - ID: 24.6-CR-W7 - Status: carried-forward - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Rationale: The roughly 330-character prose detail is intentionally operator-facing and is now pinned for its required structural-only, `GRAPH.LIST`, and proof-method tokens; introducing a new structured or maximum-length contract would expand the public API surface. - Re-open trigger: The V1 response receives a formal details-length/format requirement or an operator surface truncates the required proof citation.
status: done 2026-09-01
archived: 2026-11-23
decision: 2026-09-01 Retain prose contract — Keep the current bounded token assertions as the supported contract.
resolution: closed by human decision: Keep the current bounded token assertions as the supported contract.
decision: 2026-09-01 Retain prose contract — Keep the current bounded token assertions as the supported contract.

### DW-662: Verifier unit mocks no longer rely on unconfigured graph-query defaults.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs
reason: - **Verifier unit mocks no longer rely on unconfigured graph-query defaults.** - ID: 24.6-CR-W11 - Status: resolved - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs - Evidence: Fifth-pass repair inspects all `ReceivedCalls()` arguments for every `GRAPH.*` command and requires the non-empty executed set to contain only `GRAPH.LIST`; the companion source guard scans every `TenantIsolationVerifier*.cs` file and rejects any other graph command token. - Re-open trigger: A verifier collaborator can execute a graph command without being captured by `ReceivedCalls()`, or graph-command construction moves outside the guarded source family.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: TenantIsolationVerifierTests.cs:1693-1720 and :1979 inspect graph calls and require GRAPH.LIST only.

### DW-664: `ReconnectPrimaryDaprClients` disposes before installing replacements.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs
reason: - **`ReconnectPrimaryDaprClients` disposes before installing replacements.** - ID: 24.6-F5-W2 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs - Rationale: The rewritten method constructs both actor-proxy replacements first and only then disposes `_actorHttpMessageHandler` and swaps `_actorProxyFactory`/`_actorProxyOptions`. The original dispose-before-assign window is closed; a brief null window remains during the swap. Not currently reachable: `[Collection("AspireIngestionPipeline")]` serialises the tests and the restart regression creates its proxy after the rotation. The untested allocation-failure cleanup path is recorded separately as `24.6-F8-W2`. - Re-open trigger: Any test caches an actor proxy across the OpenBao restart, or the collection gains parallel execution.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: AspireIngestionPipelineFixture.cs:1191-1206 constructs replacements before disposing old clients at :1215-1218.

### DW-675: Hexalith.Builds still has an uncommitted Props/Directory.Packages.props change after the 2026-08-09 envelope closed.

origin: migrated from legacy ledger ("Deferred from: bmad-build review of spec-pushall-sync-2026-08-09 (2026-08-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-pushall-sync-2026-08-09.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-pushall-sync-2026-08-09.md` summary: Hexalith.Builds still has an uncommitted Props/Directory.Packages.props change after the 2026-08-09 envelope closed. evidence: The working tree shows `references/Hexalith.Builds` dirty at `5d268c6b` with `Props/Directory.Packages.props` modified. That leftover is owned by `spec-submodule-bumps-2026-08-11.md`, not this envelope, which was required to preserve unrelated root work.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 8ed18ed6 bumps references/Hexalith.Builds; its checked-out worktree is clean on main.

### DW-676: spec-pushall-sync-2026-08-05 remains ready-for-dev with overlapping Builds, EventStore, and FrontComposer File Scope.

origin: migrated from legacy ledger ("Deferred from: bmad-build review of spec-pushall-sync-2026-08-09 (2026-08-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-pushall-sync-2026-08-09.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-pushall-sync-2026-08-09.md` summary: spec-pushall-sync-2026-08-05 remains ready-for-dev with overlapping Builds, EventStore, and FrontComposer File Scope. evidence: The 2026-08-05 envelope still has an unchecked superproject-push task and was not superseded or partitioned by the 2026-08-09 closeout, so a later operator can restage the same gitlinks under a second Story-Key.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: _bmad-output/implementation-artifacts/spec-pushall-sync-2026-08-05.md:5 is done.

### DW-678: Builds catalog still pins HexalithMemoriesVersion at 2.20.7 while NuGet Hexalith.Memories.Contracts is 2.20.11.

origin: migrated from legacy ledger ("Deferred from: bmad-build review of spec-submodule-bumps-2026-08-11 (2026-08-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-submodule-bumps-2026-08-11.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-submodule-bumps-2026-08-11.md` summary: Builds catalog still pins HexalithMemoriesVersion at 2.20.7 while NuGet Hexalith.Memories.Contracts is 2.20.11. evidence: Memories consumes its own contracts via ProjectReference, so this pin is not a direct PackageReference AC failure; bumping it locally would move Builds off origin/main unless a Builds PR lands first.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: references/Hexalith.Builds/Props/Directory.Packages.props:10 pins HexalithMemoriesVersion 2.22.1 in commit 12b69515.

### DW-680: TenantIsolationVerifier constructor leaves the four pre-existing parameters unguarded.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-7-tenant-configured-vector-dimension-verification (2026-08-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **TenantIsolationVerifier constructor leaves the four pre-existing parameters unguarded.** - ID: 24.7-CTOR-UNGUARDED-PARAMS - Status: carried-forward - Source story: 24-7-tenant-configured-vector-dimension-verification - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: A future change to `TenantIsolationVerifier`'s constructor, or a dedicated null-safety hardening pass. - Rationale: Only the new `embeddingConfigProvider` parameter gained an ArgumentNullException guard; `registry`, `redis`, `falkorDb`, and `logger` predate Story 24.7 and still surface null as NullReferenceException at first use, deviating from the documented `ArgumentNullException.ThrowIfNull` boundary rule. Pre-existing behavior; only the new parameter was in Story 24.7's scope.
status: done 2026-11-22
archived: 2026-11-23
resolution: Both constructor paths validate the shared verifier dependencies by name. Evidence: `TenantIsolationVerifierTests.Constructor_NullDependency_ThrowsForThatParameter`.

### DW-682: Bound semantic-isolation mismatch evidence returned for large tenant key sets.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-7-tenant-configured-vector-dimension-verification (2026-08-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Bound semantic-isolation mismatch evidence returned for large tenant key sets.** - ID: 24.7-SEMANTIC-EVIDENCE-UNBOUNDED - Status: carried-forward - Source story: 24-7-tenant-configured-vector-dimension-verification - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: The owning diagnostic-bounding slice is selected, or an operator reports an oversized `SemanticIsolation.Details` response. - Rationale: `ScanHashPrefixForTenantFieldMismatchesAsync` records every missing or foreign tenant marker and `CheckSemanticIsolationAsync` joins the full list into `Details`; this behavior predates Story 24.7 and can produce an unbounded diagnostic response when many hashes are contaminated. Pre-existing behavior; bounding it is out of Story 24.7's frozen scope.
status: done 2026-11-22
archived: 2026-11-23
resolution: Semantic verification retains up to ten examples per finding category across both prefixes, counts omitted findings and continues scanning. Timeout results preserve samples and counts collected before the failure. Evidence: `TenantIsolationVerifierTests.VerifyAsync_LargeSemanticScan_BoundsEachEvidenceCategoryAndKeepsScanning`.

### DW-683: `GraphIsolation` discloses a cluster-wide graph-database count over a per-tenant endpoint.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **`GraphIsolation` discloses a cluster-wide graph-database count over a per-tenant endpoint.** - ID: 24.6-F8-W1 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Rationale: The success `Details` string reports `({graphDatabases.Count} graph database(s))` over `POST /api/v1/tenants/{tenantId}/verify`, which is a count of other tenants returned to a single tenant's caller. The count predates Story 24.6 and the endpoint is operator-facing rather than tenant-facing, so this is not a live cross-tenant data leak. It is recorded because this range rewrote that exact string for a story whose thesis is not overstating isolation evidence, and no existing entry covers it. - Re-open trigger: The verify endpoint becomes reachable by a tenant-scoped caller, or any story re-scopes `GraphIsolation` evidence semantics.
status: done 2026-11-22
archived: 2026-11-23
resolution: The structural graph and successful orphan checks omit the cluster database total. The structural result identifies the requested tenant and retains the content-proof citation. Evidence: `TenantIsolationVerifierTests.VerifyAsync_GraphIsolation_IsStructuralOnlyAndCitesContentProof`.

### DW-695: Bound tenant-isolation embedding-configuration lookup time independently of caller cancellation.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md` summary: Bound tenant-isolation embedding-configuration lookup time independently of caller cancellation. evidence: `TenantIsolationVerifier.CheckSemanticIsolationAsync` waits only on the caller token, so a provider that ignores cancellation can hang verification indefinitely.
status: done 2026-11-22
archived: 2026-11-23
resolution: The verifier caps the requested tenant's configuration wait at five seconds. A stalled provider produces a failed, sanitized SemanticIsolation check while the other checks continue. Evidence: VerifyAsync_EmbeddingConfigLookupDeadline_FailsClosedAndContinuesIndependentChecks in the 81-case verifier run recorded in `spec-five-deferred-tenant-isolation-reliability.md`. Reopen if a stalled lookup blocks verification past its deadline or supplies an unchecked semantic result.

### DW-699: Convert Redis command timeouts across tenant-isolation checks into structured backend-unavailable evidence.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md` summary: Convert Redis command timeouts across tenant-isolation checks into structured backend-unavailable evidence. evidence: `TenantIsolationVerifier` catches connection and server exceptions but not `RedisTimeoutException`, so an index-info, cursor-adjacent, or hash-field timeout can escape `VerifyAsync` instead of returning the verifier's backend-unavailable result contract.
status: done 2026-11-22
archived: 2026-11-23
resolution: All five checks report structured backend-unavailable results for Redis/FalkorDB timeouts. Driver messages are omitted, including for a disconnected backlog reported as a connection exception. Evidence: VerifyAsync_CommandTimeouts_ReportEveryAffectedCheckWithoutDriverDetails and VerifyAsync_SyntacticScanAndInitialGraphFailures_AffectOnlyThoseChecks in the 81-case verifier run recorded in `spec-five-deferred-tenant-isolation-reliability.md`. Reopen if a command or cursor timeout escapes the verifier, discloses driver diagnostics, or suppresses an independent check.

### DW-700: Missing CancellationToken and unhandled WRONGTYPE in syntactic hash prefix scan.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Missing CancellationToken and unhandled WRONGTYPE in syntactic hash prefix scan.** - ID: 24.6-F8-W5 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: Syntactic isolation verification fails on non-hash Redis keys under tenant prefix or is unable to cancel in-flight hash inspections. - Rationale: `TenantIsolationVerifier.ScanHashPrefixForTenantFieldMismatchesAsync` calls `await db.HashGetAsync(key, "tenantId")` without passing `CancellationToken ct` and does not handle `RedisServerException` on WRONGTYPE non-hash keys. Pre-existing behavior outside story scope.
status: done 2026-11-22
archived: 2026-11-23
resolution: Syntactic hash reads stop waiting on caller cancellation. WRONGTYPE identifies the affected key and still allows later keys under the requested tenant prefix to be inspected. Evidence: VerifyAsync_SyntacticWrongType_ReportsKeyAndContinuesCheckingThePrefix and VerifyAsync_PendingSyntacticHashRead_StopsWaitingWhenCancelled in the 81-case verifier run recorded in `spec-five-deferred-tenant-isolation-reliability.md`. Reopen if a non-hash key prevents later marker checks or a canceled hash read keeps verification waiting.

### DW-701: Inconsistent entry CancellationToken checks in TenantIsolationVerifier methods.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Inconsistent entry CancellationToken checks in TenantIsolationVerifier methods.** - ID: 24.6-F8-W6 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: Cancellation token propagation standards are audited across all server verification services. - Rationale: `CheckIndexExistenceAsync`, `CheckSyntacticIsolationAsync`, and `CheckOrphanedDatabasesAsync` lack entry `ct.ThrowIfCancellationRequested()` and do not bind Redis operations to `ct`. Pre-existing behavior outside story scope.
status: done 2026-11-22
archived: 2026-11-23
resolution: The verifier rejects cancellation before its first dependency read and checks cancellation before dispatching index, graph and key reads. Evidence: VerifyAsync_AlreadyCancelled_DoesNotDispatchBackendReads and VerifyAsync_PendingIndexOrGraphRead_StopsWaitingWhenCancelled in the 81-case verifier run recorded in `spec-five-deferred-tenant-isolation-reliability.md`. Reopen if a canceled invocation reaches the registry or places further Redis/FalkorDB commands.

### DW-703: Broaden IsEmbeddingConfigurationUnavailable exception filters in TenantIsolationVerifier.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Broaden IsEmbeddingConfigurationUnavailable exception filters in TenantIsolationVerifier.** - ID: 24.6-F8-W8 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: Story 24.7 audits provider lookup error handling. - Rationale: `IsEmbeddingConfigurationUnavailable` filters for four specific exception types; unexpected I/O or RPC exceptions during provider lookups could surface as unhandled 500 errors instead of structured check results. Pre-existing behavior owned by Story 24.7.
status: done 2026-11-23
archived: 2026-11-23
resolution: VerifyAsync_EmbeddingConfigUnavailable_FailsClosed covers I/O and gRPC lookup failures, sanitized evidence and completion of independent checks.

### DW-704: Support dual remediation when classification gap and dimension mismatch co-occur.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Support dual remediation when classification gap and dimension mismatch co-occur.** - ID: 24.6-F8-W9 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: Story 24.8 addresses dual remediation formatting. - Rationale: `TenantIsolationVerifier.CheckSemanticIsolationAsync` suppresses vector dimension remediation guidance when a key classification gap is also present. Pre-existing behavior owned by Story 24.8.
status: done 2026-11-23
archived: 2026-11-23
resolution: VerifyAsync_ClassificationGapAndActiveMarkerDefect_PreservesAllRemediation verifies configured-dimension guidance alongside a classification gap.

### DW-705: Add replica endpoint filtering in GetConnectedServers for clustered Redis deployments.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Add replica endpoint filtering in GetConnectedServers for clustered Redis deployments.** - ID: 24.6-F8-W10 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: Redis cluster deployment topology validation is performed. - Rationale: `TenantIsolationVerifier.GetConnectedServers` does not filter out `server.IsReplica`, which can cause duplicate scans across replicas in clustered or primary-replica topologies. Pre-existing behavior outside story scope.
status: done 2026-11-22
archived: 2026-11-23
resolution: Both Redis cursor scans select connected primaries, and key inspection requires primary routing. A replica-only view or a missing primary during the read yields failed availability evidence. Evidence: `TenantIsolationVerifierTests.VerifyAsync_RedisReplica_DisregardsReplicaKeysAndRequiresConnectedPrimary` and `TenantIsolationVerifierTests.VerifyAsync_PrimaryLostAfterEnumeration_ReportsUnavailableMarkerRead`.

### DW-706: Tenants worktree HEAD `4a3eec38` is ahead of the staged gitlink `c5fa0082`.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-bump-eventstore-3-100-0.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-bump-eventstore-3-100-0.md` summary: Tenants worktree HEAD `4a3eec38` is ahead of the staged gitlink `c5fa0082`. evidence: Pre-existing `MM` submodule state; this story must not unstage or edit Tenants, so a later parent commit of the staged SHA can miss checkout `4a3eec38`.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: commit 8ed18ed6 bumps references/Hexalith.Tenants to clean main commit aa88a037.

### DW-707: Isolate the server embedding-provider options test from parallel static options state.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-fix-ci-cd-and-release-2026-08-30.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-fix-ci-cd-and-release-2026-08-30.md` summary: Isolate the server embedding-provider options test from parallel static options state. evidence: `AddMemoriesServerServices_WithHostEmbeddingProvidersConfig_SeedsCurrentOptionsAndOllama` observed the repository default endpoint during one full release-suite run, passed alone, and passed on an immediate complete rerun; the CI runner and telemetry-root changes do not touch that options surface.
status: done 2026-10-28
archived: 2026-11-23
resolution: 2026-10-28 — `spec-five-deferred-embedding-regressions.md`: Already resolved by 5b43fe2f8a0f04dc021921a077dff1a573c2ce5e: EventIngestionWorkflowSchedulerAdapterTests belongs to EmbeddingProviderDefaultsStateCollection, whose DisableParallelization=true excludes concurrent collections, and the host-options method restores previous options in finally. The existing AddMemoriesServerServices_WithHostEmbeddingProvidersConfig_SeedsCurrentOptionsAndOllama test passes alongside the embedding-default tests. The full Server.Tests assembly also passed with 3123 passing cases, zero failures/errors and one pre-existing disabled submodule-mutation test (25.692 seconds). No redundant isolation implementation added. Reopen if this class leaves that collection, parallelization is enabled, options restoration is removed or the host-config test flakes again. Focused verification: `dotnet tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -class '*OidcTokenProviderTests' -class '*EmbeddingProviderDefaultsTests' -class '*EmbeddingClientTests' -class '*HybridSearchServiceTests' -class '*TenantEmbeddingConfigEndpointTests' -class '*EventIngestionWorkflowSchedulerAdapterTests'` passed 354 cases with zero failures/errors/skips/not-run; Debug build passed with zero warnings/errors.

### DW-708: Transient Redis exception during the second of two sequential semantic scans discards already-collected first-scan evidence.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-8-semantic-isolation-key-family-classification (2026-08-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md` summary: Transient Redis exception during the second of two sequential semantic scans discards already-collected first-scan evidence. evidence: `CheckSemanticIsolationAsync` awaits the raw-prefix scan then the natural-language-prefix scan under one shared `try`/`catch (RedisConnectionException/RedisServerException)`; if the second scan throws, any marker mismatches or classification gaps the first scan already collected are discarded and the check returns a generic backend-unavailable result instead of surfacing the already-detected isolation problem. Pre-existing pattern predating Story 24.8 (the same shared-try shape already existed for `ScanHashPrefixForTenantFieldMismatchesAsync`'s raw/NL split); this diff extends it to also carry classification-gap evidence.
status: done 2026-11-22
archived: 2026-11-23
resolution: The failed semantic check retains classification and marker evidence already gathered across both scans, including findings before an interruption during the natural-language scan. Evidence: VerifyAsync_NaturalLanguageScanTimeout_RetainsAllPreviouslyCollectedEvidence in the 81-case verifier run recorded in `spec-five-deferred-tenant-isolation-reliability.md`. Reopen if a scan interruption drops previously collected findings or produces a passing semantic check.

### DW-709: `Remediation` text still does not support dual guidance when a classification gap co-occurs with another problem.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-8-semantic-isolation-key-family-classification (2026-08-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md` summary: `Remediation` text still does not support dual guidance when a classification gap co-occurs with another problem. evidence: `CheckSemanticIsolationAsync`'s `hasClassificationGap ? "Register or migrate..." : "Repair or re-provision..."` ternary always picks gap wording over marker-mismatch (or dimension-mismatch) wording when both are present in `Details`. This is the same unresolved gap as carried-forward ledger item `24.6-F8-W9` ("dual remediation when classification gap and dimension mismatch co-occur"), which already named Story 24.8 as its natural closure point; this diff did not close it, only extended the same single-priority pattern to also cover the new classification-gap case.
status: done 2026-11-23
archived: 2026-11-23
resolution: Duplicate of DW-704 and DW-714. The same mixed-finding tests verify both the dimension and marker guidance.

### DW-711: `references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs` still calls `AddHexalithMemoriesSearchIndexServer` with the retired `string secretStoreComponentPath` positional argument and will fail to build once it references an updated `Hexalith.Memories.Aspire` package.

origin: migrated from legacy ledger ("Deferred from: code review of spec-29-2-provider-neutral-aspire-composition-and-secret-verification (2026-08-31)"), 2026-09-01
location: references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-29-2-provider-neutral-aspire-composition-and-secret-verification.md` summary: `references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs` still calls `AddHexalithMemoriesSearchIndexServer` with the retired `string secretStoreComponentPath` positional argument and will fail to build once it references an updated `Hexalith.Memories.Aspire` package. evidence: Story 29.2 changed that parameter to `IResourceBuilder<IDaprComponentResource> secretStore` (an intentional, spec-required breaking change so the reusable extension accepts an externally-provisioned secret-store resource instead of hard-coding `secretstores.local.file`). Fixing the Tenants call site requires a coordinated change in the `Hexalith.Tenants` submodule/repo, which this story's boundaries explicitly exclude from casual editing. - ID: 29.2-TENANTS-SECRETSTORE-CALLSITE - Status: resolved - Source story: spec-29-2-provider-neutral-aspire-composition-and-secret-verification - Target artifact: references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs - Re-open trigger: a future `Hexalith.Memories.Aspire` signature change breaks the Tenants AppHost call site again, or the Tenants submodule pin is bumped without picking up commit `7453ba5b`. - Evidence: Hexalith.Tenants commit `7453ba5b` ("fix: update Memories secret-store call site for the Aspire 29.2 signature change") builds an externally-provisioned `secretstores.local.file` component via `AddDaprComponent` and passes it to `AddHexalithMemoriesSearchIndexServer`, matching the new signature; committed and pushed to `origin/main` during code review.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: Hexalith.Tenants commit 7453ba5b updates the secret-store call site; Program.cs:124-129 passes the Dapr component builder.

### DW-712: `docs/operations/openbao.md`'s new Story 29.2 passage claims a standalone Dapr self-hosted host (not just Kubernetes) can supply the `openbao-runtime-bootstrap`/`openbao-access-telemetry-bootstrap` bootstrap Secrets that `deploy/dapr/components/secretstore.yaml` and `access-telemetry-secrets.yaml` reference via `secretKeyRef`, but this has not been verified against Dapr's actual self-hosted secret-store resolution behavior outside Kubernetes.

origin: migrated from legacy ledger ("Deferred from: code review of spec-29-2-provider-neutral-aspire-composition-and-secret-verification (2026-08-31)"), 2026-09-01
location: docs/operations/openbao.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-29-2-provider-neutral-aspire-composition-and-secret-verification.md` summary: `docs/operations/openbao.md`'s new Story 29.2 passage claims a standalone Dapr self-hosted host (not just Kubernetes) can supply the `openbao-runtime-bootstrap`/`openbao-access-telemetry-bootstrap` bootstrap Secrets that `deploy/dapr/components/secretstore.yaml` and `access-telemetry-secrets.yaml` reference via `secretKeyRef`, but this has not been verified against Dapr's actual self-hosted secret-store resolution behavior outside Kubernetes. evidence: `secretKeyRef` in a Dapr component's metadata typically resolves through a Kubernetes secret store in k8s-hosted Dapr; a bare self-hosted Dapr install would need its own separately configured secret-store component to resolve those references, which these standalone templates do not define or document. If that mechanism does not work outside Kubernetes as claimed, the "standalone Dapr self-hosted host" deployability statement in `docs/operations/openbao.md` is inaccurate and should be corrected or scoped to Kubernetes only. - ID: 29.2-OPENBAO-SELFHOSTED-SECRETKEYREF-CLAIM - Status: resolved - Source story: spec-29-2-provider-neutral-aspire-composition-and-secret-verification - Target artifact: docs/operations/openbao.md - Re-open trigger: a standalone (non-Kubernetes) Dapr self-hosted deployment is actually exercised and its `secretKeyRef` resolution behavior is verified, positively or negatively, which should replace this caveat with a confirmed statement. - Evidence: `docs/operations/openbao.md`'s Dapr secret boundaries section now scopes the `secretKeyRef` bootstrap resolution explicitly to Kubernetes and marks the standalone self-hosted case as unverified rather than asserting it works, resolved during code review.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: docs/operations/openbao.md:366-375 scopes secretKeyRef bootstrap to Kubernetes and states the standalone resolver requirement.

### DW-714: Classification-gap co-occurring with an active marker defect still suppresses marker-specific `Remediation` entirely.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-9-non-destructive-tenant-marker-diagnostics (2026-08-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-9-non-destructive-tenant-marker-diagnostics.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-9-non-destructive-tenant-marker-diagnostics.md` summary: Classification-gap co-occurring with an active marker defect still suppresses marker-specific `Remediation` entirely. evidence: `TenantIsolationVerifier.CheckSemanticIsolationAsync`'s `Remediation` ternary (`src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:389-395`) still selects only the classification-gap sentence whenever a classification gap co-occurs with a marker mismatch in the same `SemanticIsolation` check, giving the operator no inspect/quarantine/named-key guidance for the marker defect at all in that case. Pre-existing behavior, not introduced by Story 24.9; already tracked as ledger item `24.6-F8-W9` below, and Story 24.9's own spec Boundaries ("Ask First") explicitly declined to resolve it here since it is a different axis than this story's AC. Reopen trigger: Story 24.8/24.9 follow-up work touching the same ternary, or an operator report that this suppression hid actionable marker guidance during a real co-occurring incident.
status: done 2026-11-23
archived: 2026-11-23
resolution: VerifyAsync_ClassificationGapAndActiveMarkerDefect_PreservesAllRemediation and VerifyAsync_LargeSemanticScan_BoundsEachEvidenceCategoryAndKeepsScanning verify provenance guidance for sampled marker defects alongside classification gaps.

### DW-715: `CheckSyntacticIsolationAsync` still returns the anti-template blanket-deletion wording Story 24.9 removed from `SemanticIsolation`.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-9-non-destructive-tenant-marker-diagnostics (2026-08-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-9-non-destructive-tenant-marker-diagnostics.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-9-non-destructive-tenant-marker-diagnostics.md` summary: `CheckSyntacticIsolationAsync` still returns the anti-template blanket-deletion wording Story 24.9 removed from `SemanticIsolation`. evidence: `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs:216` still reads `"Repair or re-provision the tenant RediSearch index and remove mismatched target-prefix hashes"`. Story 24.9's Boundaries explicitly forbid touching the syntactic-only `ScanHashPrefixForTenantFieldMismatchesAsync`/`CheckSyntacticIsolationAsync` path ("a separate, non-semantic check outside this AC's `SemanticIsolation` scope"), so this is pre-existing and correctly out of this story's scope — but it now leaves an inconsistent operator experience: `SemanticIsolation` failures get non-destructive, named-key guidance while `SyntacticIsolation` failures still get blanket-deletion language. Reopen trigger: a follow-up story extending the non-destructive marker-diagnostic pattern to `SyntacticIsolation`.
status: done 2026-11-22
archived: 2026-11-23
resolution: Syntactic verification identifies the affected keys and gives independent guidance for marker, metadata and wrong-type findings. Marker repair requires provenance verification. Evidence: `TenantIsolationVerifierTests.VerifyAsync_SyntacticMarkerDefect_ReportsNamedKeyAndProvenanceGuidance` and `TenantIsolationVerifierTests.VerifyAsync_SyntacticWrongType_ReportsKeyAndContinuesCheckingThePrefix`.

### DW-717: `production-deployment-verification` CI job not wired to the ephemeral EventStore local-feed provisioning script; unconfirmed whether it needs it.

origin: code review of spec-28-1-adopt-owner-approved-eventstore-runtime-identity, 2026-09-01
location: .github/workflows/ci.yml
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-28-1-adopt-owner-approved-eventstore-runtime-identity.md` summary: the `production-deployment-verification` job in `ci.yml` builds container images via `tools/publish-containers.ps1`, which was not traced this session to confirm whether its own internal `dotnet publish`/`dotnet pack` calls also resolve `Hexalith.EventStore.Client` at the proof-identity version pinned in `references/Hexalith.Builds/Props/Directory.Packages.props`. Every other CI job that restores the full `Hexalith.Memories.slnx` graph was wired to `tools/ci/provision-eventstore-local-feed.sh` (see DW-716 and the spec's Task 2/CI checklist entries) because a plain `dotnet restore`/`dotnet build` against the tracked `NuGet.config` alone fails with `NU1102` for that version; `production-deployment-verification` was left unwired because its build path goes through a PowerShell script rather than a direct `dotnet restore`/`build` step in the YAML, and tracing that script's own restore graph was out of scope for the patch pass that wired the other 7 jobs. evidence: `.github/workflows/ci.yml`'s `production-deployment-verification` job (`Publish local release OCI archives` step, `run: ./tools/publish-containers.ps1 ...`) has no `Provision ephemeral EventStore local NuGet feed` step and no `--configfile`/`RestoreConfigFile` wiring, unlike `build`, `test-unit-contract`, `web-e2e-specimen`, and `integration-fast`. - Re-open trigger: `production-deployment-verification` is observed failing with `NU1102` (or an equivalent EventStore-package restore failure) in CI; or a follow-up story/review traces `tools/publish-containers.ps1`'s restore graph and confirms (or rules out) that it needs the same provisioning.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: Commits 2f85536d and f7fef9fb replace the ephemeral feed with published Hexalith.EventStore 3.102.0.

### DW-718: Capture and independently review the real C1.15 Production runtime/control-plane identity packet.

origin: Story 27.21 C1.15 producer identity hardening, 2026-09-01
location: artifacts/access-telemetry-c1/C1.15; _bmad-output/implementation-artifacts/27-21-runtime-and-control-plane-identity.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-2.md` summary: Capture a complete immutable C1.15 packet from the approved PG-ONPREM-1 target and obtain independent review without treating producer success as gate acceptance. evidence: Repository fixtures prove fail-closed producer behavior only. The approved target is not currently eligible while either named lifecycle Deployment (`memories-access-telemetry` and `memories-access-telemetry-clock`) remains zero-scaled or the Production inputs lack the explicit `AccessTelemetryLifecycle__ComponentIsAlpha` / `AccessTelemetryLifecycle__AllowAlphaComponent` pair; no real packet or reviewer disposition was produced during this hardening pass. - ID: 27.21-C1.15-REAL-PACKET-REVIEW - Status: open - Source story: 27-21-runtime-and-control-plane-identity - Target artifact: `artifacts/access-telemetry-c1/C1.15` and `_bmad-output/implementation-artifacts/27-21-runtime-and-control-plane-identity.md` - Re-open trigger: the approved `jpiquot@local` / `hexalith-memories` target has at least one Ready lifecycle pod and explicit alpha values, allowing the exact operator command to run and an independent reviewer to record the C1.15 disposition. - Rationale: Cluster mutation, scaling, rollout, and synthesized Production evidence are outside this hardening scope; C1.15 therefore remains `pending` / `not complete`, Story 27.21 remains `in-progress`, and Production lifecycle writes remain disabled. Owner: Deployment Adapter Developer for capture; independent code/planning reviewer for disposition. **2026-09-05 reconfirmation:** Fresh read-only checks reconfirmed Production lifecycle Deployments still `replicas: 0` ×2 in `deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml`, explicit `AccessTelemetryLifecycle__ComponentIsAlpha` / `AccessTelemetryLifecycle__AllowAlphaComponent` still absent from `deploy/kubernetes/base/access-telemetry-deployments.yaml`, and `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry` returned no resources; DW-718 capture halted by human decision without cluster or manifest mutation. C1.15 remains `pending` / `not complete`; Story 27.21 remains `in-progress`; no packet was synthesized.
status: done 2026-10-04
archived: 2026-11-23

2026-10-04 authorized capture attempt: the superseding scope in `spec-27-21-runtime-control-plane-identity-6.md` prepared only live `deployment/memories-access-telemetry` at the approved context/namespace with the existing image digest, all three authorized runtime settings `false`, and desired/Ready replicas `1/1`; clock remains at zero. The exact C1.15 command exited 1 and preserved `artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T091704026Z-c37b747735b14e19a30a867e1ac31c3b.json` (SHA-256 `d2c45271e58086e57f8f551ee04363961fd388f8103a5b158d729d8ba0da6d12`, mode `0444`). `secret-shaped-output` blocked the pod-list response before producer exec/metadata/alpha collection. Boolean-only diagnostics identify the unchanged lifecycle credential-placeholder probe templates as matching the producer predicate. Capture is halted without source/manifest changes or bypass; the successfully prepared target remains Ready with writes disabled. Independent review is pending after implementation handoff. DW-718 stays open, C1.15 pending/not complete, and Story 27.21 in-progress; no other gate, write, Story 27.4, or A41 authority advances. Exact command evidence and the review handoff are appended to the execution spec and story record.

2026-10-04 successful recapture after the narrowly authorized producer projection correction: the exact C1.15 command exited 0 and preserved `artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T093016130Z-c77f2729e2e249228379aac843de4b03.json` (SHA-256 `df2fd0177b63d4a7caf69e6ea8c21ace74eabf183545b0e9c8cc82dce81ac5ab`, mode `0444`, 4,429 bytes). Discovery/recheck collect only pod metadata/status with bounded typed-pair parsing and secret scans before projection hashes; the unchanged predicate, full Dapr metadata scan, prior identity/readiness/drift checks, and first immutable blocker are preserved. All required runtime/control-plane identity families were observed; packet gate/write status remains unevaluated and `productionGatePassed: false`. Focused updated pod fixtures passed 9/9; full 30-method verification and independent review are pending. DW-718 remains open until accepted independent real-evidence disposition; story/gate/write/other-gate/Story 27.4/A41 authority is unchanged. The target remains one Ready replica with all three authorized options false. Exact artifact/command/hash evidence is in the execution spec and story record.

2026-10-04 final implementation verification: the complete updated directory-wide C1 fixture lane passed 30/30 methods in 306.537 seconds; syntax, one-story scope, and whitespace checks pass. Both local immutable packet hashes are preserved. Independent accepted disposition remains pending after implementation handoff; DW-718 stays open. Capture and fixture success alone supply no gate/write authority.

historical_resolution: 2026-10-04 — Independent reviewer `/root/review_c1_packet` accepted [the real observed C1.15 packet](../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T093016130Z-c77f2729e2e249228379aac843de4b03.json) (SHA-256 `df2fd0177b63d4a7caf69e6ea8c21ace74eabf183545b0e9c8cc82dce81ac5ab`) through [the immutable independent packet disposition](../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-packet-review-20261004T094017772000Z-cc92883d00a0416fa4da1e90f3ff5149.json) (SHA-256 `4a903a708758b2d92355af94c6f21ae1c884a74791e8be1169bd2b8798d23058`, 18,264 bytes, mode `0444`). All six command and ten source hashes and live identity/readiness/disabled settings matched independent verification. DW-718 capture/review is complete; only the C1.15 runtime/control-plane identity capture outcome is accepted/complete. Story 27.21 stays `review` pending final implementation code review. Original unavailable-target and blocker/pending-review notes are historical and retained; the initial immutable blocker is unchanged. Packets remain neutral (`gateStatus: not-evaluated`, `productionGatePassed: false`, `productionLifecycleWrites: not-evaluated`); Production writes remain disabled, other C1 gates/C1.25/human approval are not granted, Story 27.4 is unchanged, and A41 remains open. The original handoff is preserved. Low pre-existing generic source labels are nonblocking and mapped in the immutable review; no producer/cluster/Git mutation accompanies this reconciliation.

historical_field_major_resolution: 2026-10-04 — Independent reviewer `/root/review_c1_packet` accepted [the real observed C1.15 packet](../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T100311363Z-ee01d2344f2b45d6a66b5dce519d0666.json) (SHA-256 `c0bcbb984451fbf1d14cd165016d46dead90cb7dc19341897f38dd8ffa8082ed`) through [the immutable independent packet disposition](../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-final-packet-review-20261004T100712521349Z-06c438ae2dad4b7685ff270513adfb78.json) (SHA-256 `8295a00b86ec721d6ec573fc2bdbc9c5940f1b772dfef621d5c907cb2e80ed8c`, 20,021 bytes, mode `0444`). All six command and ten source hashes and live identity/readiness/disabled settings matched independent verification. DW-718 capture/review is complete; only the C1.15 runtime/control-plane identity capture outcome is accepted/complete. Story 27.21 stays `review` pending final implementation code review. Original unavailable-target and blocker/pending-review notes are historical and retained; the initial immutable blocker is unchanged. Packets remain neutral (`gateStatus: not-evaluated`, `productionGatePassed: false`, `productionLifecycleWrites: not-evaluated`); Production writes remain disabled, other C1 gates/C1.25/human approval are not granted, Story 27.4 is unchanged, and A41 remains open. The original handoff is preserved. Low pre-existing generic source labels are nonblocking and mapped in the immutable review; no producer/cluster/Git mutation accompanies this reconciliation. Final evidence binds the corrected collector 030152bd368ccf1fd8d4e577b33cddef8fd8659b2ce7b3a347f9c9638eaac8d7; its complete fixture lane passed31/31 in287.955 seconds. Earlier packet/review remains accepted historical evidence.

resolution: 2026-10-04 — Independent reviewer `/root/review_c1_packet` accepted [the real observed C1.15 packet](../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T104156676Z-af39ddb5939044f38e438e6e584c3268.json) (SHA-256 `17d7f350c3193ce6663364b0b4e6ef52d8f319f4ca4c0a25e9886a006ff0ed87`) through [the immutable independent packet disposition](../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-framed-packet-review-20261004T104839838701Z-1b6be26b1d604a50bc53eefcc2203278.json) (SHA-256 `8a70077297e68962f12da991d76c37a58a2faa86697ea0e2212f590941e62c73`, 32,097 bytes, mode `0444`). All six command and ten source hashes and live identity/readiness/disabled settings matched independent verification. DW-718 capture/review is complete; only the C1.15 runtime/control-plane identity capture outcome is accepted/complete. Story 27.21 is `done` after full 33-method verification and final implementation code review. Original unavailable-target and blocker/pending-review notes are historical and retained; the initial immutable blocker is unchanged. Packets remain neutral (`gateStatus: not-evaluated`, `productionGatePassed: false`, `productionLifecycleWrites: not-evaluated`); Production writes remain disabled, other C1 gates/C1.25/human approval are not granted, Story 27.4 is unchanged, and A41 remains open. The original handoff is preserved. Low pre-existing generic source labels are nonblocking and mapped in the immutable review; no producer/cluster/Git mutation accompanies this reconciliation. Final evidence binds the per-Pod-framed collector 00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab and records exact safe argument/output provenance for all five extra disabled/readiness queries; the complete fixture lane passed 33/33 in 497.470 seconds and final code review is complete with pre-existing follow-ups recorded. Earlier packets/reviews remain accepted historical evidence.


### DW-719: Decode and scan the complete Dapr metadata object for secret-shaped values before allowlist projection.

origin: migrated from legacy ledger (""), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-2.md
reason: The pre-existing collector scans raw metadata text and the allowlisted projection, so a Unicode-escaped canary in an unallowlisted property can be decoded and discarded between those checks without blocking; the packet remains secret-safe, but the original secret-shaped-output fail-closed contract is not fully enforced.
status: done 2026-10-03
archived: 2026-11-23
resolution: 2026-10-03 — Implemented `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-4.md`: scan decoded metadata names and string values, including discarded nested objects/arrays, immediately after bounded parsing and before extraction, projection hashing, or the alpha probe. Reuse the unchanged secret predicate and constant `secret-shaped-output` blocker; only the allowlisted projection is hashed. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed 24/24 methods, including encoded canaries/tokens/credential names, safe packets and ledgers, benign projection/hash equality, and bounded invalid metadata. Only DW-719 closes; DW-718 and DW-645 remain open, C1.15 remains `pending` / `not complete`, Story 27.21 remains `in-progress`, the original handoff remains `awaiting-operator`, and no Production gate, lifecycle write, Story 27.4, or A41 status advances.

### DW-720: Two new `deferred-work.md` entries under `spec-24-9` (the syntactic-isolation-wording and classification-gap items added earlier in this same file, immediately preceding this section) use only the legacy free-text `source_spec`/`summary`/`evidence` shape, missing the `ID`/`Status`/`Source story`/`Target artifact`/`Re-open trigger` fields the file's own reformatted schema requires (as used by, e.g., the neighboring `DW-716`-`DW-718` entries and the reformatted `24.7-*` items).

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-09-01)"), 2026-09-01
location: _bmad-output/implementation-artifacts/deferred-work.md
reason: Reviewer-confirmed inspection found that the two recent `spec-24-9-non-destructive-tenant-marker-diagnostics` entries used only the legacy free-text `source_spec`/`summary`/`evidence` shape and omitted the ledger schema's `ID`/`Status`/`Source story`/`Target artifact`/`Re-open trigger` fields. This pre-existing schema-migration drift in a shared governance file was authored by Story 24.9 rather than Story 27.3 and was deferred to that session or file owner for reformatting.
status: done 2026-09-01
archived: 2026-11-23
resolution: already resolved: deferred-work.md:4997-5008 gives DW-714 and DW-715 canonical headings, origin, location, reason, and status fields.

### DW-728: `eventstore` AppHost gateway resource cannot start under Memories' mandated SDK 10.0.400 alone — Aspire always launches it via `dotnet run` against the EventStore submodule's own project, which pins SDK 10.0.302.

origin: code review of spec-28-1-adopt-owner-approved-eventstore-runtime-identity, 2026-09-05, discovered by actually running a new runtime-health test this review added (`tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/EventStoreAppHostResourceGraphTests.cs`, `EventStoreResource_StartsAndBecomesHealthy`, currently `[Fact(Skip = ...)]`)
location: references/Hexalith.EventStore/src/Hexalith.EventStore.Aspire/HexalithEventStorePlatformExtensions.cs:92-99 (`AddHexalithEventStoreGatewayProject`); references/Hexalith.EventStore/global.json; src/Hexalith.Memories.AppHost/Program.cs:289-309
source_spec: `_bmad-output/implementation-artifacts/spec-28-1-adopt-owner-approved-eventstore-runtime-identity.md`
severity: high
reason: `AddHexalithEventStoreGatewayProject()` unconditionally calls `builder.AddProject<EventStoreProjectMetadata>(eventStoreName)` — a project resource, which Aspire always launches via `dotnet run` against `references/Hexalith.EventStore/src/Hexalith.EventStore/Hexalith.EventStore.csproj`, regardless of Memories' own `UseHexalithProjectReferences` package/source mode setting for its EventStore *client* dependency. .NET SDK resolution walks up from that project's own directory and finds `references/Hexalith.EventStore/global.json` (pinned `"version": "10.0.302"`, `"rollForward": "latestPatch"`) before it ever reaches Memories' root `global.json` (`"version": "10.0.400"`). Confirmed live: with only SDK 10.0.400 installed, starting the full AppHost topology and waiting for the `eventstore` resource to become healthy fails — the launched `dotnet run` process logs "Install the [10.0.302] .NET SDK or update [references/Hexalith.EventStore/global.json] to match an installed SDK" and the resource never starts, causing `WaitForResourceHealthyAsync("eventstore", ...)` to throw `DistributedApplicationException`. This means the `eventstore` resource Story 28.1 added exists in the Aspire resource graph (satisfying that AC's narrow letter, and the existing build-only `EventStoreAppHostResourceGraphTests.EventStoreResource_HasExpectedDaprSidecarAndComponentReferences` test) but cannot actually run in any environment following this repo's own SDK 10.0.400 mandate — which per this story's own extensive narrative is meant to be every Memories dev/CI environment. Both obvious fixes are out of this story's own scope: installing SDK 10.0.302 alongside 10.0.400 is an environment/toolchain change, not a code change; editing `references/Hexalith.EventStore/global.json` is forbidden by this spec's own "submodule content is not edited" boundary. Whether a fix exists that doesn't require either (e.g. an EventStore-side Aspire hosting change so the gateway project resource's SDK resolution isn't controlled by the submodule's own `global.json`, or Memories choosing to run the gateway some other way) needs an architecture-level decision, not a unilateral patch.
status: done 2026-09-05
archived: 2026-11-23
resolution: already resolved: Commit 86844b59 and references/Hexalith.EventStore/global.json:3 show the SDK is now pinned to 10.0.400.

### DW-12: Case activity stream append and summary-hash update should be made atomic if duplicate retry side effects become observable.

origin: migrated from legacy ledger ("Story 24.5 Review Deferred Items (2026-07-06)"), 2026-09-01
location: src/Hexalith.Memories.Server/Cases/CaseActivityService.cs
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-5-hot-path-write-amplification-cleanup.md` summary: Case activity stream append and summary-hash update should be made atomic if duplicate retry side effects become observable. evidence: Story 24.5 bounded the stream and added summary backfill for missing legacy summaries, but `XADD` and summary hash updates remain separate Redis operations, so a failure between them can leave a read-model summary temporarily stale until rebuild/backfill. - ID: 24.5-CASE-ACTIVITY-ATOMIC-SUMMARY - Status: open - Source story: 24-5-hot-path-write-amplification-cleanup - Target artifact: src/Hexalith.Memories.Server/Cases/CaseActivityService.cs - Re-open trigger: duplicate case activity appends, stale failed-count/last-activity summaries, or Redis partial-write telemetry are observed after Story 24.5 ships. - Evidence: Review pass found `RecordEventAsync` writes the stream and summary hash separately; Story 24.5 mitigated missing legacy summaries with backfill but did not introduce Lua/transactional atomicity for this projection summary.
status: done 2026-11-28
archived: 2026-11-29
resolution: ccbe552b7aecd2f97816446bbe3a13b63b8b14fc — Case activity now appends and updates its event count and timestamp in one guarded Redis script. Both baseline ACL-fault cases reproduced a partial append. The fixed patch passed seven live Redis cases and 66 unit cases. A direct Redis probe also verified approximate trim with 300 appends. The guarantee applies to updated writers. Legacy backfill can reconstruct a prior summary independently of an attempted append.
note: 2026-11-24 — Skipped. The recorded trigger requires observed duplicate appends or stale summaries, and no such incident is linked.

### DW-31: The Epic 14 retrospective's "Preparation For The Next Work" note is stale

origin: migrated from legacy ledger ("Epic 14 Retrospective Reconciliation"), 2026-09-01
location: n/a
reason: - The Epic 14 retrospective's "Preparation For The Next Work" note is stale because Epic 15 now exists. This rollup records the reconciliation instead of rewriting retrospective history.
status: done 2026-11-24
archived: 2026-11-29
resolution: The Epic 14 retrospective now links to the later Epic 15 plan and the Story 15.5 ownership reconciliation.

### DW-32: 15.5-RV1: `git diff --check` validation claim is inaccurate. Story 15.5 Dev Agent Record states `git diff --check ... passed with only expected LF-to-CRLF working-copy warnings`, but actual `git diff --check 9042c17..c2e575c` reports trailing-whitespace errors on `_15-5-review-diff.patch`. Re-open trigger: any future story's validation block reuses the same tolerance wording without verifying `--check` output is genuinely error-free.

origin: migrated from legacy ledger ("Deferred from: code review of 15-5-deferred-register-triage-sweep (2026-05-15)"), 2026-09-01
location: n/a
reason: - **15.5-RV1 — `git diff --check` validation claim is inaccurate.** Story 15.5 Dev Agent Record states `git diff --check ... passed with only expected LF-to-CRLF working-copy warnings`, but actual `git diff --check 9042c17..c2e575c` reports trailing-whitespace errors on `_15-5-review-diff.patch`. Re-open trigger: any future story's validation block reuses the same tolerance wording without verifying `--check` output is genuinely error-free.
status: done 2026-11-23
archived: 2026-11-29
resolution: Story 15.5 distinguishes the scoped check from the historical full-range failure and verifies the range after patch removal. See spec-ten-deferred-verification-references.md.

### DW-34: 15.5-RV3: Task 3 prose "`13.1-RV6` and related provider work" is looser than the rollup's explicit 4-ID enumeration. `15-5-deferred-register-triage-sweep.md:79` lists one ID; `deferred-work.md:119` enumerates `13.1-RV6`, `13.1-RV10`, `13.1-RV11`, `13.3-RV8`. Rollup is accurate; task description was provisional. Re-open trigger: a future story re-reads Task 3 prose as a complete ownership list and misses one of the four IDs.

origin: migrated from legacy ledger ("Deferred from: code review of 15-5-deferred-register-triage-sweep (2026-05-15)"), 2026-09-01
location: n/a
reason: - **15.5-RV3 — Task 3 prose "`13.1-RV6` and related provider work" is looser than the rollup's explicit 4-ID enumeration.** `15-5-deferred-register-triage-sweep.md:79` lists one ID; `deferred-work.md:119` enumerates `13.1-RV6`, `13.1-RV10`, `13.1-RV11`, `13.3-RV8`. Rollup is accurate; task description was provisional. Re-open trigger: a future story re-reads Task 3 prose as a complete ownership list and misses one of the four IDs.
status: done 2026-11-23
archived: 2026-11-29
resolution: Story 15.5 Task 3 names all four provider findings assigned to Story 15.2. See spec-ten-deferred-verification-references.md.

### DW-35: 15.5-RV4: `Target artifact:` field uses `;`-joined multi-paths in `12.4-RV20` and `Story-9.3-ProjectionRegistryCrossCheck` blocks. `deferred-work.md:68,92` — the Story 14.5 schema describes `Target artifact:` as singular, but Story 15.4's `13.2-RV4` (line 178) and Story 15.2's HybridSearch entry (line 293) already use multi-path joined formats and the `CiTestInventoryTests` parser tolerates them (48/48 PASS). Pre-existing pattern; a Story-14.5-owned schema-cleanliness pass should either tighten the parser to require single-path values or formalize a multi-path separator. Re-open trigger: a parser regression where the joined string is treated as one literal path and a target-artifact filter misses a real consumer.

origin: migrated from legacy ledger ("Deferred from: code review of 15-5-deferred-register-triage-sweep (2026-05-15)"), 2026-09-01
location: n/a
reason: - **15.5-RV4 — `Target artifact:` field uses `;`-joined multi-paths in `12.4-RV20` and `Story-9.3-ProjectionRegistryCrossCheck` blocks.** `deferred-work.md:68,92` — the Story 14.5 schema describes `Target artifact:` as singular, but Story 15.4's `13.2-RV4` (line 178) and Story 15.2's HybridSearch entry (line 293) already use multi-path joined formats and the `CiTestInventoryTests` parser tolerates them (48/48 PASS). Pre-existing pattern; a Story-14.5-owned schema-cleanliness pass should either tighten the parser to require single-path values or formalize a multi-path separator. Re-open trigger: a parser regression where the joined string is treated as one literal path and a target-artifact filter misses a real consumer.
status: done 2026-11-24
archived: 2026-11-29
resolution: Documented the semicolon-and-space separator for multiple paths and how it relates to legacy Target artifact values.

### DW-42: 13.1-RV10: accepted. Provider and model validation remains

origin: migrated from legacy ledger ("Closed/Accepted by: Story 15.2 Provider Model Dimension Registry (2026-05-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs
reason: - **13.1-RV10 - accepted.** Provider and model validation remains case-insensitive for compatibility, and caller-provided casing is preserved rather than normalized at validation time. - ID: 13.1-RV10 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs - Re-open trigger: A persisted mixed-case provider/model value causes runtime dispatch, reindex detection, search metadata, or migration state comparisons to diverge. - Rationale: Ollama model tags may be case-sensitive outside the committed `qwen3-embedding:4b` model, so Story 15.2 keeps validation case-insensitive while preserving original values. Evidence is pinned by `EmbeddingProviderDefaultsTests.Validate_MixedCaseProviderAndModel_ShouldUseCaseInsensitiveRegistryLookup`; compatibility consumers continue to use `OrdinalIgnoreCase` where provider/model equality matters.
status: done 2026-11-23
archived: 2026-11-29
resolution: Case-insensitive registry validation and the actor casing-only update test verify that registered provider and model spelling survives storage and does not trigger a reindex. See spec-ten-deferred-embedding-configuration.md.

### DW-45: 15.2-RV1: accepted. AC5 contract-tier serialization test not updated.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: tests/Hexalith.Memories.Contracts.Tests/V1/TenantEmbeddingConfigSerializationTests.cs
reason: - **15.2-RV1 - accepted.** AC5 contract-tier serialization test not updated. - ID: 15.2-RV1 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: tests/Hexalith.Memories.Contracts.Tests/V1/TenantEmbeddingConfigSerializationTests.cs - Re-open trigger: A casing/canonicalization change at the contract boundary is later considered. - Rationale: Task 2 chose `accepted` for casing semantics, so contract-tier serialization is intentionally unchanged. Recorded for traceability against AC5's "contract/server tests cover ... deferred-work dispositions" wording. Story 19.4 (2026-06-30) re-reviewed the current contract serializer against live code and accepts this until the contract boundary changes: the contract tests still preserve JSON shape and value round-trip, and provider/model validation lives in server/provider paths, not the contract serializer, so no contract-tier change is warranted now. Natural future home: a contract casing/canonicalization story, only if the contract boundary changes. Owner: Contracts / Server maintainer.
status: done 2026-11-23
archived: 2026-11-29
resolution: TenantEmbeddingConfigSerializationTests verifies the raw JSON values and round-trip spelling for mixed-case Google and tagged Ollama configurations. See spec-ten-deferred-embedding-configuration.md.

### DW-49: 15.2-RV5: accepted. `GenerateEmbeddingActivity` may emit mixed-case provider in persisted identifier.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs
reason: - **15.2-RV5 - accepted.** `GenerateEmbeddingActivity` may emit mixed-case provider in persisted identifier. - ID: 15.2-RV5 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs - Re-open trigger: A tenant persists `Provider = "Google"` (mixed case, now accepted by Validate) and an equality comparison or migration state diverges from the lowercased parsed form. - Rationale: Tenant-persisted casing is preserved, but `ParseEmbeddingProviderIdentifier` lowercases the provider on read — write and read forms can diverge. Related to 15.2-RV4. Out of File Scope. Story 19.4 (2026-06-30) confirmed `GenerateEmbeddingActivity` writes the raw `$"{config.Provider}:{config.Model}"` form while the parser lowercases the provider, and the migration marker guard compares with `OrdinalIgnoreCase`, so this is accepted compatibility today, not a current defect. Accepted until a casing-sensitive equality or migration-state divergence is observed. Natural future home: a provider identifier canonicalization story covering write/read/migration equality (bundled with `15.2-RV4`/`15.2-RV6`). Owner: Server / ingestion maintainer.
status: done 2026-11-24
archived: 2026-11-29
resolution: Single and chunked embedding activities lowercase the provider component of new identifiers and preserve the model spelling. All 104 focused activity and client tests passed.

### DW-50: 15.2-RV6: accepted. Migration tool uses binary Google/Ollama coin-flip, not registry.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs
reason: - **15.2-RV6 - accepted.** Migration tool uses binary Google/Ollama coin-flip, not registry. - ID: 15.2-RV6 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs - Re-open trigger: Registry adds a third provider, OR a migration plan needs to target a new provider. - Rationale: `TargetProvider` defaults to `Ollama()` if not Google (lines 125-149). Related to 15.2-RV4. Out of File Scope. Story 19.4 (2026-06-30) confirmed `EmbeddingVectorMigrationService.TryBuildTargetConfig(...)` still chooses Google defaults for a Google target and Ollama defaults otherwise, then relies on `EmbeddingProviderDefaults.Validate(...)` to reject unsupported providers — safe for two providers but a binary defaulting path, accepted until a third provider or a new migration target lands. Natural future home: a migration target factory/registry story for a third provider (bundled with `15.2-RV4`/`15.2-RV5`). Owner: Server / migration maintainer.
status: done 2026-11-23
archived: 2026-11-29
resolution: EmbeddingVectorMigrationService gets target defaults from the configuration registry. Dry-run tests cover omitted, mixed-case registered, and invalid providers. See spec-ten-deferred-embedding-configuration.md.

### DW-51: 15.2-RV7: accepted. Whitespace-prefixed provider not trimmed before registry lookup.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs
reason: - **15.2-RV7 - accepted.** Whitespace-prefixed provider not trimmed before registry lookup. - ID: 15.2-RV7 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs - Re-open trigger: Operator reports an unhelpful "Provider ' google' is not supported" error and the registry path needs to suggest the whitespace cause. - Rationale: `ArgumentException.ThrowIfNullOrWhiteSpace` accepts `" google"`, then `FindProvider` misses (no trim). Already family-deferred as `13.1-RV4`; surfaces again in the registry path. Story 19.4 (2026-06-30) accepts this until an operator UX issue justifies whitespace-specific diagnostics in `EmbeddingProviderDefaults.Validate(...)`. Natural future home: a provider validation UX cleanup if whitespace diagnostics become operator-visible. Owner: Server / ingestion maintainer.
status: done 2026-11-23
archived: 2026-11-29
resolution: Provider validation gives a whitespace-specific Provider error for a padded registered name. Validator and dry-run migration tests pin the behavior. See spec-ten-deferred-embedding-configuration.md.

### DW-66: 15.1-RV10: accepted. Runbook release-day checklist renumbered to 17 items; other docs may reference old step numbers.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: docs/dev/release-runbook.md
reason: - **15.1-RV10 - accepted.** Runbook release-day checklist renumbered to 17 items; other docs may reference old step numbers. - ID: 15.1-RV10 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: docs/dev/release-runbook.md - Re-open trigger: A maintainer follows a stale "see step 7" cross-reference in CONTRIBUTING.md or another doc that no longer matches the renumbered checklist. - Rationale: A repo-wide `rg "step 7|step 8|step 9" docs/` sweep is warranted but out of scope for Story 15.1. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: docs/governance hygiene sweep. Owner: release maintainer.
status: done 2026-11-24
archived: 2026-11-29
resolution: The release runbook now links a named Release-Day Checklist for guarded dispatch and current assets. Reopen if maintained guidance points to retired step numbers. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-67: 15.1-RV11: accepted. `S11-FC` re-open trigger names `tools/release-preflight.ps1` by path.

origin: migrated from legacy ledger ("Deferred from: code review of 15-1-release-edge-case-preflight-hardening (2026-05-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/deferred-work.md
reason: - **15.1-RV11 - accepted.** `S11-FC` re-open trigger names `tools/release-preflight.ps1` by path. - ID: 15.1-RV11 - Status: accepted - Source story: 15-1-release-edge-case-preflight-hardening - Target artifact: _bmad-output/implementation-artifacts/deferred-work.md - Re-open trigger: The preflight script is renamed or relocated and the `S11-FC` re-open trigger silently fails to reference the right artifact. - Rationale: Use a more stable artifact phrasing like "the repository-owned release preflight script in `tools/`" if the script ever moves. Story 19.3 (2026-06-30) buckets this as accept-until-trigger (no current failure or trigger; the fix is a release-owner decision); natural future home: docs/governance hygiene sweep. Owner: release maintainer.
status: done 2026-11-24
archived: 2026-11-29
resolution: The runbook Stale-Tag Preflight section gives S11-FC a path-independent trigger and names owner-approved collision handling. Reopen if the guarded release can publish after a collision or inconclusive tag read. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-107: 13.5-RV3: No Ollama-flavored Provider/Model/Dimensions breaking-change actor tests. `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:91-119` — existing Model/Dimensions breaking-change coverage uses `EmbeddingProviderDefaults.Google()` only; Ollama-specific `Validate(...)` ceilings (qwen3 dim lock at 2560, rate-limit ceiling 60_000) are exercised in `EmbeddingProviderDefaultsTests` separately. Re-open trigger: a second Ollama model lands and the dim/provider breaking-change matrix grows.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.5 (2026-05-02)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:91-119
reason: - **13.5-RV3 — No Ollama-flavored Provider/Model/Dimensions breaking-change actor tests.** `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs:91-119` — existing Model/Dimensions breaking-change coverage uses `EmbeddingProviderDefaults.Google()` only; Ollama-specific `Validate(...)` ceilings (qwen3 dim lock at 2560, rate-limit ceiling 60_000) are exercised in `EmbeddingProviderDefaultsTests` separately. Re-open trigger: a second Ollama model lands and the dim/provider breaking-change matrix grows.
status: done 2026-11-24
archived: 2026-11-29
resolution: Actor tests now cover both Google/Ollama switch directions, exact conflict fields, no unforced write, and one forced write with the reindex flag. All 244 actor and registry tests passed.

### DW-113: 13.3-RV8: Asymmetric provider/model casing in parser output. `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:139-146` — Provider lowercased, model preserved verbatim. May be intentional (Ollama tags can be case-sensitive). Re-open trigger: Story 13.4 / 13.5 introduces a persisted-config consumer that needs round-trip equality.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:139-146
reason: - **13.3-RV8 — Asymmetric provider/model casing in parser output.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:139-146` — Provider lowercased, model preserved verbatim. May be intentional (Ollama tags can be case-sensitive). Re-open trigger: Story 13.4 / 13.5 introduces a persisted-config consumer that needs round-trip equality.
status: done 2026-11-23
archived: 2026-11-29
resolution: The identifier parser tests verify that the provider normalizes and the tagged model retains its spelling. IndexSemanticActivityTests verifies acceptance by the runtime migration marker guard and verifies the spelling of the written fields. See spec-ten-deferred-embedding-configuration.md.

### DW-121: 13.4-RV1: `RateLimitPerMinute` boundary / arithmetic overflow concerns. `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:147-161` — Validator caps the value but downstream arithmetic on it is not audited. Pre-existing. Re-open trigger: any throughput refactor that multiplies rate by a window size or uses it in token-bucket math.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.4 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:147-161
reason: - **13.4-RV1 — `RateLimitPerMinute` boundary / arithmetic overflow concerns.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:147-161` — Validator caps the value but downstream arithmetic on it is not audited. Pre-existing. Re-open trigger: any throughput refactor that multiplies rate by a window size or uses it in token-bucket math.
status: done 2026-11-23
archived: 2026-11-29
resolution: The rate limiter uses a fixed one-minute window, a minimum clamp, and a single decrement. RateLimiterLogicTests exercises the validated 60,000 Ollama ceiling before and at refill. See spec-ten-deferred-embedding-configuration.md.

### DW-122: 13.4-RV2: `OidcScope` whitespace-only not validated. `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:163-181` — Spec leaves `OidcScope` optional and unvalidated; a non-null whitespace-only value would silently flow into the token request and surface as `invalid_scope` from Keycloak. Out of story scope. Re-open trigger: Story 13.2 / 13.3 surfaces an IdP-side regression caused by malformed scope.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.4 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:163-181
reason: - **13.4-RV2 — `OidcScope` whitespace-only not validated.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:163-181` — Spec leaves `OidcScope` optional and unvalidated; a non-null whitespace-only value would silently flow into the token request and surface as `invalid_scope` from Keycloak. Out of story scope. Re-open trigger: Story 13.2 / 13.3 surfaces an IdP-side regression caused by malformed scope.
status: done 2026-11-23
archived: 2026-11-29
resolution: OidcTokenProviderTests verifies that a blank or omitted scope on the first request omits the form field and shares the unscoped cache entry. See spec-ten-deferred-embedding-configuration.md.

### DW-132: 13.2-RV7: Unbounded `_cache` and `_guards` growth + undisposed `SemaphoreSlim`. `OidcTokenProvider.cs:24-25` — singleton dictionary growth is bounded by unique `(endpoint, clientId, scope)` tuples but never evicted; semaphores in `_guards` are never `Dispose()`'d. Re-open trigger: a long-running tenant churn scenario or a leak diagnostic that traces growth to this provider.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV7 — Unbounded `_cache` and `_guards` growth + undisposed `SemaphoreSlim`.** `OidcTokenProvider.cs:24-25` — singleton dictionary growth is bounded by unique `(endpoint, clientId, scope)` tuples but never evicted; semaphores in `_guards` are never `Dispose()`'d. Re-open trigger: a long-running tenant churn scenario or a leak diagnostic that traces growth to this provider.
status: done 2026-11-24
archived: 2026-11-29
resolution: The token cache is capped at 1,024 keys, evicts expired or nearest-to-expiry entries, and retains existing detached-fetch cleanup. All 68 focused cache tests passed.

### DW-133: 13.2-RV8: `JsonDocument.Parse` materializes adversarial large bodies; `InvalidOperationException.Message` may pass provider-controlled text. `OidcTokenProvider.cs:188,217` — a 200 OK with an outsized body is read fully before parsing; provider-supplied `tokenType`/`propertyName` values appear inside the malformed-response reason string (then in the typed exception message). Modern HttpClient defaults bound the buffer at 2 MiB so practical risk is low. Re-open trigger: an SLA pass that wants explicit `MaxResponseContentBufferSize` or a sanitization audit on exception text.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.2 (2026-05-02)"), 2026-09-01
location: n/a
reason: - **13.2-RV8 — `JsonDocument.Parse` materializes adversarial large bodies; `InvalidOperationException.Message` may pass provider-controlled text.** `OidcTokenProvider.cs:188,217` — a 200 OK with an outsized body is read fully before parsing; provider-supplied `tokenType`/`propertyName` values appear inside the malformed-response reason string (then in the typed exception message). Modern HttpClient defaults bound the buffer at 2 MiB so practical risk is low. Re-open trigger: an SLA pass that wants explicit `MaxResponseContentBufferSize` or a sanitization audit on exception text.
status: done 2026-11-24
archived: 2026-11-29
resolution: Token responses buffer at most 64 KiB. Malformed successful responses use fixed diagnostics without raw bodies, and both declared and undeclared oversized bodies are rejected. All 146 focused provider and client tests passed.

### DW-138: 13.1-RV4: Provider whitespace UX gap. `Validate(... with { Provider = " ollama" })` throws `Provider ' ollama' is not supported. Supported providers: 'google', 'ollama'.` — technically correct but obscures the leading-whitespace root cause. No security risk. Trim before comparing or surface a "leading/trailing whitespace?" hint. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:99-104`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:99-104
reason: - **13.1-RV4 — Provider whitespace UX gap.** `Validate(... with { Provider = " ollama" })` throws `Provider ' ollama' is not supported. Supported providers: 'google', 'ollama'.` — technically correct but obscures the leading-whitespace root cause. No security risk. Trim before comparing or surface a "leading/trailing whitespace?" hint. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:99-104`)
status: done 2026-11-23
archived: 2026-11-29
resolution: Registered provider names with leading or trailing whitespace now report the exact validation problem. EmbeddingProviderDefaultsTests covers both edges and both providers. See spec-ten-deferred-embedding-configuration.md.

### DW-143: 13.1-RV9: Default Ollama RateLimit (6000) vs ceiling (60_000) divergence undocumented at call-site. Spec rationale exists but the constant doc on `OllamaMaxRateLimitPerMinute` only documents the ceiling. Add an inline XML comment at `Ollama()`'s `RateLimitPerMinute = 6000` line when 13.5 wires the actor surface. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:50-57`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:50-57
reason: - **13.1-RV9 — Default Ollama RateLimit (6000) vs ceiling (60_000) divergence undocumented at call-site.** Spec rationale exists but the constant doc on `OllamaMaxRateLimitPerMinute` only documents the ceiling. Add an inline XML comment at `Ollama()`'s `RateLimitPerMinute = 6000` line when 13.5 wires the actor surface. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:50-57`)
status: done 2026-11-23
archived: 2026-11-29
resolution: The Ollama factory documents why its 6,000 requests-per-minute default is lower than the registry ceiling. See spec-ten-deferred-embedding-configuration.md.

### DW-144: 13.1-RV10: Mixed-case provider/model strings persisted verbatim. `OrdinalIgnoreCase` matching but no normalization of stored values. A tenant config persisting `Provider="Ollama"` survives validation; a downstream comparator using ordinal equality (e.g., the `{provider}:{model}` parser owed by Story 13.3) would silently disagree. Story 13.3's `ParseProvider` contract test is the natural enforcement point. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:99-104`)

origin: migrated from legacy ledger ("Deferred from: code review of story-13.1 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:99-104
reason: - **13.1-RV10 — Mixed-case provider/model strings persisted verbatim.** `OrdinalIgnoreCase` matching but no normalization of stored values. A tenant config persisting `Provider="Ollama"` survives validation; a downstream comparator using ordinal equality (e.g., the `{provider}:{model}` parser owed by Story 13.3) would silently disagree. Story 13.3's `ParseProvider` contract test is the natural enforcement point. (`src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderDefaults.cs:99-104`)
status: done 2026-11-23
archived: 2026-11-29
resolution: TenantConfigurationActorTests verifies that a casing-only Ollama update preserves provider and model spelling and retains the durable reindex flag for both prior states. See spec-ten-deferred-embedding-configuration.md.

### DW-149: 12.6-RV4: Discoverability breadcrumb removed from `tools/test-release.ps1`. Along with the `$projectFilters` block went the only on-script reference to deferred-work bookkeeping. Consider a one-line trailing comment such as `# No per-project baseline waivers; if one becomes necessary, register it in _bmad-output/implementation-artifacts/deferred-work.md and pair it here.` so a future maintainer searching the script for "baseline" finds the policy. (`tools/test-release.ps1:25`)

origin: migrated from legacy ledger ("Deferred from: code review of story-12.6 (2026-05-02)"), 2026-09-01
location: tools/test-release.ps1
reason: - **12.6-RV4 — Discoverability breadcrumb removed from `tools/test-release.ps1`.** Along with the `$projectFilters` block went the only on-script reference to deferred-work bookkeeping. Consider a one-line trailing comment such as `# No per-project baseline waivers; if one becomes necessary, register it in _bmad-output/implementation-artifacts/deferred-work.md and pair it here.` so a future maintainer searching the script for "baseline" finds the policy. (`tools/test-release.ps1:25`)
status: done 2026-11-24
archived: 2026-11-29
resolution: The current tools/test.ps1 header points to Release Test Baseline and the deferred-work ledger. Reopen if operators can no longer locate the baseline waiver records from the maintained runner. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-158: 12.5-RV8: Closed-then-reopened partial-publish issue creates a duplicate. `tools/create-partial-publish-issue.ps1:92` filters `--state open` only. After a maintainer manually reconciles and closes the issue, a same-version rerun creates a new issue rather than reopening or commenting. Spec is silent; semantics may need refinement after first real reconciliation cycle.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.5 (2026-05-02)"), 2026-09-01
location: tools/create-partial-publish-issue.ps1:92
reason: - **12.5-RV8 — Closed-then-reopened partial-publish issue creates a duplicate.** `tools/create-partial-publish-issue.ps1:92` filters `--state open` only. After a maintainer manually reconciles and closes the issue, a same-version rerun creates a new issue rather than reopening or commenting. Spec is silent; semantics may need refinement after first real reconciliation cycle.
status: done 2026-11-24
archived: 2026-11-29
resolution: The alert helper reopens exact-title closed incidents and appends the current evidence. The fake-GitHub tests cover search lag, an existing open match, lost responses and verified reopen retries. Reopen if a same-version alert opens a duplicate instead of reusing an existing exact match. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.
decision: 2026-09-01 Reopen and comment — Search open and closed exact-title matches, reopen the prior incident, append evidence, and test reruns.
decision: 2026-09-01 Reopen and comment — Search open and closed exact-title matches, reopen the prior incident, append evidence, and test reruns.

### DW-162: 12.3-RV4: Branch with no story key + no `Story:` trailer fails closed across all CI. No allowlist for automation branches (dependabot, renovate). Defer until automation PRs are configured for this repo.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:168-172
reason: - **12.3-RV4 — Branch with no story key + no `Story:` trailer fails closed across all CI.** No allowlist for automation branches (dependabot, renovate). Defer until automation PRs are configured for this repo. [tools/check-story-file-scope.py:168-172]
status: done 2026-11-24
archived: 2026-11-29
resolution: The shared validator explicitly treats a missing owner as a no-op. CONTRIBUTING.md records the current rule, and the dependency-automation fixture proves an absent owner passes while an invalid owner fails.

### DW-163: 12.3-RV5: `commit-msg` re-reads index after pre-commit may have modified it. File set seen by the two hooks can differ in environments that auto-format during pre-commit. Low impact in this repo; reconsider if formatters are introduced.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: .githooks/commit-msg:12
reason: - **12.3-RV5 — `commit-msg` re-reads index after pre-commit may have modified it.** File set seen by the two hooks can differ in environments that auto-format during pre-commit. Low impact in this repo; reconsider if formatters are introduced. [.githooks/commit-msg:12]
status: done 2026-11-24
archived: 2026-11-29
resolution: Both hooks read the current index at their own phase. The real Git commit fixture stages a file during pre-commit and proves all three message checks receive the same refreshed snapshot.

### DW-166: 12.3-RV8: `collect_changed_files` silently drops paths normalizing to empty. Theoretical; `..`-only inputs are not produced by `git diff --name-only`.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:250
reason: - **12.3-RV8 — `collect_changed_files` silently drops paths normalizing to empty.** Theoretical; `..`-only inputs are not produced by `git diff --name-only`. [tools/check-story-file-scope.py:250]
status: done 2026-11-24
archived: 2026-11-29
resolution: The scope validator rejects a nonblank operand that normalizes to no path. The changed-file input fixture checks invalid entries, and verifies that a genuinely empty diff still passes.

### DW-168: 12.3-RV10: `python` fallback may land on Python 2 on legacy systems. Not a target environment today.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: .githooks/pre-commit:13-17
reason: - **12.3-RV10 — `python` fallback may land on Python 2 on legacy systems.** Not a target environment today. [.githooks/pre-commit:13-17]
status: done 2026-11-24
archived: 2026-11-29
resolution: Both hooks use the shared Python 3.9 or newer interpreter selection. The staged-path fixture checks recovery guidance with an incompatible interpreter and successful use of a compatible python fallback.

### DW-169: 12.3-RV11: Hooks consume newline-separated `git diff --name-only` output. Filenames containing newlines (legal POSIX) mishandled. No such filenames in repo.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: .githooks/pre-commit:12
reason: - **12.3-RV11 — Hooks consume newline-separated `git diff --name-only` output.** Filenames containing newlines (legal POSIX) mishandled. No such filenames in repo. [.githooks/pre-commit:12]
status: done 2026-11-24
archived: 2026-11-29
resolution: Both hooks use NUL-delimited staged path records and preserve both rename endpoints. The real Git fixtures cover spaces, Unicode, newlines and the forbidden-path decision.

### DW-172: 12.3-RV14: `ALLOWED_LABELS` set has aliases (`Expected files to add or edit:`, `Allowed to modify:`) not in CONTRIBUTING.md. Either remove the aliases or document them in a follow-up.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.3 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:19-23
reason: - **12.3-RV14 — `ALLOWED_LABELS` set has aliases (`Expected files to add or edit:`, `Allowed to modify:`) not in CONTRIBUTING.md.** Either remove the aliases or document them in a follow-up. [tools/check-story-file-scope.py:19-23]
status: done 2026-11-24
archived: 2026-11-29
resolution: CONTRIBUTING.md documents both supported historical labels. The scope fixture verifies that each label still authorizes backticked paths and warns about bare entries.

### DW-179: Story-10.x-McpTraceHopAspire (closes AC #12).

origin: migrated from legacy ledger ("Deferred from: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Mcp/McpServerIntegrationTests.Trace.cs; tests/Hexalith.Memories.IntegrationTests/Telemetry/Infrastructure/DaprTraceCapture.cs
reason: - **Story-10.x-McpTraceHopAspire (closes AC #12).** `tests/Hexalith.Memories.IntegrationTests/Telemetry/AspireEndToEndTraceTests.cs::TraceHop_McpToServer_PreservesTraceparent` — assert MCP→Memories Server parent/child trace span relationship at Tier-3. Implementation requires a parallel breadcrumb path through the MCP Aspire process (the existing `AspireEndToEndTraceTests` uses an in-process collector for the CLI side and audit-log JSON breadcrumbs for the Server side; the MCP service emits ActivitySource spans into its own process and lacks an in-test exporter). 10.2 ships the prerequisite Tier-3 auth bearer-minting fixture (`AspireIngestionPipelineFixture.MintDevBearer`) so the trace-hop work can attach to it directly. Re-open trigger: nightly Tier-3 lane stabilizes against the new auth-required surface and an in-test exporter for the MCP process becomes affordable; or first observation of MCP→Server trace breakage in production OTel data.
status: done 2026-11-28
archived: 2026-11-29
resolution: f2dfda9d22203496c43ca0c1d0dad80e2d58f8e2 (follow-up ef169af067a241dde1591f23edfc5d278660b107) — The authenticated tool call verified seven causal spans, including each configured Dapr exporter role. The review follow-up also requires the exact test in the fast evidence catalog.
note: 2026-11-24 — Skipped. End-to-end parent-span evidence needs an exporter and correlation harness across Aspire processes.

### DW-180: Story-10.x-McpAuthTier3ExtendedSuite. Additional Tier-3 cases beyond the four critical scenarios shipped in 10.2 (`PostMcp_NoAuthorizationHeader_ReturnsBearerChallenge`, `GetHealth_AllowsAnonymous`, `CallTool_ValidBearer_MatchingTenantClaim_Succeeds`, `CallTool_ValidBearer_CrossTenantClaim_ReturnsTenantForbidden`): expired-bearer test, clock-skew tolerance test (M3), cross-request alternating-tenants leak test (P2), tool-class lifetime convention test (P1). Tier-2 already covers expiry / clock-skew at unit level (`ConfigureJwtBearerOptionsTests`); cross-request leak is structurally prevented by `TenantClaimAuthorizationFilter`'s `InvalidOperationException` guard (P3). Re-open trigger: first nightly Tier-3 regression against the auth path, or first cross-request leakage report.

origin: migrated from legacy ledger ("Deferred from: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.x-McpAuthTier3ExtendedSuite.** Additional Tier-3 cases beyond the four critical scenarios shipped in 10.2 (`PostMcp_NoAuthorizationHeader_ReturnsBearerChallenge`, `GetHealth_AllowsAnonymous`, `CallTool_ValidBearer_MatchingTenantClaim_Succeeds`, `CallTool_ValidBearer_CrossTenantClaim_ReturnsTenantForbidden`): expired-bearer test, clock-skew tolerance test (M3), cross-request alternating-tenants leak test (P2), tool-class lifetime convention test (P1). Tier-2 already covers expiry / clock-skew at unit level (`ConfigureJwtBearerOptionsTests`); cross-request leak is structurally prevented by `TenantClaimAuthorizationFilter`'s `InvalidOperationException` guard (P3). Re-open trigger: first nightly Tier-3 regression against the auth path, or first cross-request leakage report.
status: done 2026-11-24
archived: 2026-11-29
resolution: Added live JWT expiry/skew, alternating-tenant isolation and crossed-tenant denial tests plus a composition lifetime guard. All 7 live auth tests and 6 composition tests passed.

### DW-181: Story-10.x-McpStatelessTripwireTest (W3). `McpServerStatelessTransportGuardTests.Stateless_IsTrue_AndChangeRequiresAdrUpdate` — assert `WithHttpTransport(o => o.Stateless).Should().BeTrue()`. Requires an MCP-builder introspection surface that the SDK does not currently expose. Re-open trigger: SDK exposes a public reader for `WithHttpTransport` configuration, or any follow-up story discusses OAuth-PKCE / sampling / elicitation.

origin: migrated from legacy ledger ("Deferred from: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.x-McpStatelessTripwireTest (W3).** `McpServerStatelessTransportGuardTests.Stateless_IsTrue_AndChangeRequiresAdrUpdate` — assert `WithHttpTransport(o => o.Stateless).Should().BeTrue()`. Requires an MCP-builder introspection surface that the SDK does not currently expose. Re-open trigger: SDK exposes a public reader for `WithHttpTransport` configuration, or any follow-up story discusses OAuth-PKCE / sampling / elicitation.
status: done 2026-11-24
archived: 2026-11-29
resolution: The composition test seeds a stateful value and asserts the registered MCP HTTP options override it to stateless, guarding against SDK default masking. All 7 composition tests passed.

### DW-219: byte[] mutable on immutable record

origin: migrated from legacy ledger ("Deferred from: code review of 1-3-content-extraction-via-kreuzberg (2026-03-28)"), 2026-09-01
location: n/a
reason: - **byte[] mutable on immutable record** — ExtractionInput uses byte[] which is mutable, breaking record immutability semantics and reference-based equality. No practical alternative exists in .NET for JSON-serializable binary data (ImmutableArray/ReadOnlyMemory don't serialize well).
status: done 2026-11-28
archived: 2026-11-29
resolution: 0caf7ca59f1af21477701409d70ae777b0087819 — ExtractionInput snapshots constructor and init bytes, and returns defensive copies through its public surface. Dapr and source-generated JSON preserve retained base64, missing and null payloads. Markdown reads the owned span. All 127 focused cases passed. Independently created records compare their separate snapshots by reference.
note: 2026-11-24 — Skipped. Changing the binary workflow record needs a wire-compatibility and allocation review for retained workflow payloads.

### DW-230: Return `offset` and `maxResults` pagination metadata in search response envelopes

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-explain-mode-and-confidence-scores (2026-04-02)"), 2026-09-01
location: n/a
reason: - **Return `offset` and `maxResults` pagination metadata in search response envelopes** — AC 3 still calls for `offset`, `maxResults`, and `totalCount` in paginated responses, but the response contracts still expose only `TotalCount`. This appears to predate the explain-mode change and would require a broader response-contract update across `SearchResult` and `HybridSearchResult`.
status: done 2026-11-24
archived: 2026-11-29
resolution: Both HTTP search envelopes report the effective page window, including clamped and empty pages. REST callers can set the hybrid offset. Endpoint and client tests verify the window and legacy JSON compatibility. See spec-ten-deferred-search-response-reliability.md.
decision: 2026-09-01 Add pagination metadata — Add fields to paginated envelopes, populate them consistently, update consumers, and test compatibility.
decision: 2026-09-01 Add pagination metadata — Add fields to paginated envelopes, populate them consistently, update consumers, and test compatibility.

### DW-240: cancellationToken not propagated in ResolveNamesAsync

origin: migrated from legacy ledger ("Deferred from: code review of 3-4-case-scoped-and-cross-case-search (2026-04-12)"), 2026-09-01
location: n/a
reason: - **cancellationToken not propagated in ResolveNamesAsync** — `CaseService.ResolveNamesAsync` accepts a CancellationToken but never passes it to Redis batch operations or Task.WhenAll. StackExchange.Redis batch ops have limited cancellation support; pre-existing pattern in other batch methods. [CaseService.cs:321]
status: done 2026-11-24
archived: 2026-11-29
resolution: Case-name resolution checks cancellation before dispatch and stops waiting when the caller cancels an in-flight Redis batch. All 43 CaseService tests passed.

### DW-242: No error handling for Redis failure in case name enrichment

origin: migrated from legacy ledger ("Deferred from: code review of 3-4-case-scoped-and-cross-case-search (2026-04-12)"), 2026-09-01
location: n/a
reason: - **No error handling for Redis failure in case name enrichment** — If Redis fails during the optional `ResolveNamesAsync` call, the entire search request returns 500 even though core search results are already available. Should degrade gracefully by returning results without case names. [Program.cs:988]
status: done 2026-11-24
archived: 2026-11-29
resolution: Search preserves hits and case-ID groups during Redis case-name timeout or disconnect. Per-hit names are omitted; command errors still propagate. All 76 focused service and endpoint tests passed.

### DW-244: Breaking-change conflict response still returns the wrong error contract

origin: migrated from legacy ledger ("Deferred from: code review of 5-5-tenant-configuration-and-listing (2026-04-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Program.cs:1888
reason: - **Breaking-change conflict response still returns the wrong error contract** — `CreateEmbeddingConfigConflictResponse` still emits `error = "EmbeddingConfigChangeRequired"` instead of the pinned `EMBEDDING_CONFIG_BREAKING_CHANGE` response contract. This predates Story 5.5 and was not introduced by the current diff, so it remains deferred here. [src/Hexalith.Memories.Server/Program.cs:1888]
status: done 2026-11-24
archived: 2026-11-29
resolution: The embedding configuration PUT conflict returns EMBEDDING_CONFIG_BREAKING_CHANGE with both configurations and affected fields. The serialization tests exercise the production formatter and the integration assertion checks the HTTP contract.

### DW-246: `_logProvider` in the fixture accumulates entries across restart lifetimes

origin: migrated from legacy ledger ("Deferred from: code review of 6-4-pipeline-state-persistence-and-zero-data-loss (2026-04-16)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs
reason: - **`_logProvider` in the fixture accumulates entries across restart lifetimes** — `RestartTopologyAsync` does not reset the shared log provider, so any future test code that captures a pre-restart index and inspects post-restart entries will see mixed lifetimes. Latent trap rather than a current bug. [tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs]
status: done 2026-11-24
archived: 2026-11-29
resolution: Each full topology start registers a fresh capture provider and carries forward the cursor. Fixture tests cover late writes to the previous provider and the live restart test verifies that public snapshots contain only current logs.

### DW-247: `[DataMember]` attributes omit explicit `Name`

origin: migrated from legacy ledger ("Deferred from: code review of 6-4-pipeline-state-persistence-and-zero-data-loss (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.Server/Actors/CorpusStatistics.cs, RateLimitState.cs; src/Hexalith.Memories.Contracts/V1/CaseIngestionCounts.cs
reason: - **`[DataMember]` attributes omit explicit `Name`** — Property renames on `CorpusStatistics`, `RateLimitState`, and `CaseIngestionCounts` will silently break wire format for existing persisted actor state. Set `[DataMember(Name = "...")]` explicitly before the next rename. [src/Hexalith.Memories.Server/Actors/CorpusStatistics.cs, RateLimitState.cs; src/Hexalith.Memories.Contracts/V1/CaseIngestionCounts.cs]
status: done 2026-11-24
archived: 2026-11-29
resolution: The affected DataContract and actor JSON members explicitly use their established wire names. Tests check DataMember metadata and round-trip legacy JSON for persisted state and the counts response.

### DW-248: `BuildDedupKey` duplicates server-side hash logic in the test

origin: migrated from legacy ledger ("Deferred from: code review of 6-4-pipeline-state-persistence-and-zero-data-loss (2026-04-16)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/PipelinePersistenceIntegrationTests.cs:770-774
reason: - **`BuildDedupKey` duplicates server-side hash logic in the test** — `PipelinePersistenceIntegrationTests.BuildDedupKey` recomputes `SHA256(sourceUri)` exactly the way the server does today. Any future change to URI normalization on the server will be invisible to the test. Replace with a server-side dedup-inspection query or an exposed helper. [tests/Hexalith.Memories.IntegrationTests/Ingestion/PipelinePersistenceIntegrationTests.cs:770-774]
status: done 2026-11-24
archived: 2026-11-29
resolution: The restart durability test uses DedupKeyBuilder.BuildKey and continues to verify the persisted dedup entry, syntactic and semantic keys, and indexed unit.

### DW-250: Dictionary iteration order in `AxisDetails` / `Metadata` is not sorted

origin: migrated from legacy ledger ("Deferred from: code review of 7-2-output-formats-and-explain-display (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Output/Formatters/HybridSearchResultHumanFormatter.cs, SearchResultHumanFormatter.cs, MemoryUnitHumanFormatter.cs, MemoryUnitTableFormatter.cs
reason: - **Dictionary iteration order in `AxisDetails` / `Metadata` is not sorted** — `SearchExplanation.AxisDetails` and `MemoryUnit.Metadata` formatters enumerate the underlying `Dictionary<,>` in server-insertion order. Test-fragility for golden snapshots if the server ever reorders its JSON payload; no AC broken today. Sort keys at emit time when that becomes load-bearing. [src/Hexalith.Memories.Cli/Output/Formatters/HybridSearchResultHumanFormatter.cs, SearchResultHumanFormatter.cs, MemoryUnitHumanFormatter.cs, MemoryUnitTableFormatter.cs]
status: done 2026-11-24
archived: 2026-11-29
resolution: Human explanation and human/table metadata formatters sort dictionary keys with StringComparer.Ordinal. Mixed-case keys inserted in reverse order verify the output order. See spec-ten-deferred-search-response-reliability.md.

### DW-251: `NaN` / `Infinity` confidence or composite scores poison the JSON envelope

origin: migrated from legacy ledger ("Deferred from: code review of 7-2-output-formats-and-explain-display (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Output/Formatters/HybridSearchResultHumanFormatter.cs, MemoryUnitHumanFormatter.cs
reason: - **`NaN` / `Infinity` confidence or composite scores poison the JSON envelope** — If the server ever emits non-finite floats, human/table prints `NaN`/`Infinity` and the JSON envelope emits bare `NaN` tokens that strict parsers (jq, `JSON.parse`, Python `allow_nan=False`) reject. Contracts don't currently enable `AllowNamedFloatingPointLiterals`; treat as contract-boundary work if non-finite scores ever become legitimate. [src/Hexalith.Memories.Cli/Output/Formatters/HybridSearchResultHumanFormatter.cs, MemoryUnitHumanFormatter.cs]
status: done 2026-11-24
archived: 2026-11-29
resolution: REST decoding returns INVALID_RESPONSE for non-finite search scores, explanation weights, or memory metadata confidence. Overflow regressions cover the REST reader and the CLI human, table, and JSON command paths. See spec-ten-deferred-search-response-reliability.md.

### DW-253: `Uri.EscapeDataString` on path-segment IDs produces `%2F` for embedded slashes

origin: migrated from legacy ledger ("Deferred from: code review of 7-2-output-formats-and-explain-display (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:810
reason: - **`Uri.EscapeDataString` on path-segment IDs produces `%2F` for embedded slashes** — ASP.NET Core rejects `%2F` in path segments by default (404 Not Found), surfacing as an opaque "not found" error to the user. IDs containing `/` are unusual; the clean fix is CLI-side rejection or server-side `AllowEncodedSlashes`. Server concern. [src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:810]
status: done 2026-11-24
archived: 2026-11-29
resolution: Compatibility CLI commands reject slash-bearing path identifiers with INVALID_INPUT before dispatch. CLI command tests cover the affected routes and lookup tests preserve source URIs in query parameters.

### DW-254: `BuildSearchPath` drops subpath when `--endpoint` has one

origin: migrated from legacy ledger ("Deferred from: code review of 7-2-output-formats-and-explain-display (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.Client.Rest/MemoriesClient.cs BuildSearchPath
reason: - **`BuildSearchPath` drops subpath when `--endpoint` has one** — Constructing `"api/search?..."` as a relative URI against an `HttpClient.BaseAddress` like `http://host:5000/v1` drops `/v1` per `Uri` resolution rules. No 7.2 AC exercises subpath endpoints; Story 7.1 owns endpoint normalization. [src/Hexalith.Memories.Client.Rest/MemoriesClient.cs BuildSearchPath]
status: done 2026-11-24
archived: 2026-11-29
resolution: Both REST search methods keep the configured endpoint path prefix. Client tests cover slash-terminated, unterminated, and percent-escaped prefixes. See spec-ten-deferred-search-response-reliability.md.

### DW-255: `--max-results abc` exits via System.CommandLine default error

origin: migrated from legacy ledger ("Deferred from: code review of 7-2-output-formats-and-explain-display (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Commands/SearchQueryCommand.cs Options
reason: - **`--max-results abc` exits via System.CommandLine default error** — Non-integer input bypasses the 7.2 "plumbing = 2" exit-code contract because System.CommandLine's built-in parser emits its own error format. Parser-level concern consistent with the Story 7.1 baseline; neither story tests this edge. [src/Hexalith.Memories.Cli/Commands/SearchQueryCommand.cs Options]
status: done 2026-11-24
archived: 2026-11-29
resolution: CLI search validates the integer in its command action, returning INVALID_INPUT and plumbing exit code 2 for a nonnumeric or overflowing value. JSON command tests pin the envelope. See spec-ten-deferred-search-response-reliability.md.

### DW-257: Port availability check binds `IPAddress.Loopback` only; IPv6-only services missed, and bind-success is TOCTOU-advisory on Windows port reservations

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Quickstart/PrerequisiteChecks.cs:182
reason: - **Port availability check binds `IPAddress.Loopback` only; IPv6-only services missed, and bind-success is TOCTOU-advisory on Windows port reservations** — platform-specific caveat is already acknowledged in spec Task 2.4; upgrade to dual-stack check and/or `IpGlobalProperties.GetActiveTcpListeners` lookup when touched next. [src/Hexalith.Memories.Cli/Quickstart/PrerequisiteChecks.cs:182]
status: done 2026-11-24
archived: 2026-11-29
resolution: The advisory check binds both loopback addresses when available. Tests cover an occupied IPv6-only port and the quickstart guide records the platform reservation caveat.

### DW-258: `EnsureSampleCaseAsync` picks first match of `DefaultCaseName` without stable ordering

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs:276-283
reason: - **`EnsureSampleCaseAsync` picks first match of `DefaultCaseName` without stable ordering** — only manifests after repeated failed runs leave duplicate cases in the tenant. Low likelihood; will be neutralized if `CreateCaseAsync` is removed per the open decision. [src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs:276-283]
status: done 2026-11-24
archived: 2026-11-29
resolution: The server sorts cases by newest creation time and ordinal ID before applying the limit. Quickstart uses the same order for identically named sample cases regardless of response order.

### DW-259: `NegativeCanaryQuery` is a literal constant — any future fixture copying the token into a sample body silently breaks the canary invariant

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs:31
reason: - **`NegativeCanaryQuery` is a literal constant — any future fixture copying the token into a sample body silently breaks the canary invariant** — add a startup self-check (assert `SampleDocumentText` does not contain the canary token) when touched next. [src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs:31]
status: done 2026-11-24
archived: 2026-11-29
resolution: Quickstart verifies at startup that the negative canary is absent from the embedded document. Tests verify both submitted sample bodies exclude the token.

### DW-260: `HealthStep` failure suggestion interpolates `result.LastError` raw

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Commands/QuickstartCommand.cs:349-354
reason: - **`HealthStep` failure suggestion interpolates `result.LastError` raw** — may surface exception messages with proxy URLs or paths in CI logs. Low sensitivity for a dev wizard; sanitize when the wizard grows a non-local-dev use case. [src/Hexalith.Memories.Cli/Commands/QuickstartCommand.cs:349-354]
status: done 2026-11-24
archived: 2026-11-29
resolution: The health probe returns a fixed diagnostic after an exception. The regression test injects a credential-bearing proxy URL and pins the safe diagnostic.

### DW-261: `DurationMs` uses `checked((int)Math.Round(...))` — overflows at ~24.85 days and would throw mid-serialization

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Quickstart/QuickstartStepResult.cs:89
reason: - **`DurationMs` uses `checked((int)Math.Round(...))` — overflows at ~24.85 days and would throw mid-serialization** — real-world risk negligible given the wizard's bounded 60s probe + 30s provisioning. Switch to `long` or clamp if the wizard ever grows unbounded polls. [src/Hexalith.Memories.Cli/Quickstart/QuickstartStepResult.cs:89]
status: done 2026-11-24
archived: 2026-11-29
resolution: Quickstart durations preserve away-from-zero rounding and clamp to the existing Int32 JSON range. Serialization tests cover both bounds and ordinary rounding.

### DW-263: `PrerequisiteCheckResult.IsSkipped` is a 7.4 refinement beyond the spec-pinned 3-field signature

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Cli/Quickstart/PrerequisiteCheckResult.cs:18
reason: - **`PrerequisiteCheckResult.IsSkipped` is a 7.4 refinement beyond the spec-pinned 3-field signature** — provides clearer "advisory pass" UX (SKIP vs. OK-with-advisory). Spec Task 2.1 should be amended to acknowledge the 4-field record and the "SKIP for soft-fail" rendering convention. [src/Hexalith.Memories.Cli/Quickstart/PrerequisiteCheckResult.cs:18]
status: done 2026-11-24
archived: 2026-11-29
resolution: Story 7.4 documents IsSkipped and the optional Dapr sub-check rendering. Quickstart tests cover both a missing and an installed Dapr CLI.

### DW-265: `IngestAsync` has no client-side content-size guard

origin: migrated from legacy ledger ("Deferred from: code review of 7-4-quickstart-and-documentation — Group 2 (MemoriesClient) (2026-04-17)"), 2026-09-01
location: src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:401
reason: - **`IngestAsync` has no client-side content-size guard** — server rejects >1 MiB via `IngestionInputValidator` (returns `INVALID_INPUT`) and >2 MiB via `RequestSizeLimitAttribute` (returns 413 with no `ErrorResponse` body, so `ErrorResponseDecoder.DecodeAsync` yields a terse diagnostic). UX polish, not correctness — the quickstart sample is well under 1 MiB. Revisit if `IngestAsync` grows beyond quickstart scope. [src/Hexalith.Memories.Client.Rest/MemoriesClient.cs:401]
status: done 2026-11-24
archived: 2026-11-29
resolution: The REST ingest and refresh paths share the server-side 1 MiB limit and reject oversized content before sending HTTP. The retained MCP tool preserves INVALID_INPUT for oversized UTF-8 data. Boundary and error-mapping tests passed.

### DW-270: Activity / HttpResponseMessage using-scope pattern inconsistency in retry test

origin: migrated from legacy ledger ("Deferred from: code review of 8-4-end-to-end-telemetry-integration-tests (2026-04-22)"), 2026-09-01
location: n/a
reason: - **Activity / HttpResponseMessage using-scope pattern inconsistency in retry test** — `SearchOperation_RetrySequence_EmitsDistinctAuditEventsPerStatus` uses mixed `using` statement vs `using` statement scopes for `Activity retryRoot` vs `Activity secondAttempt`; the pattern is correct, just inconsistent. Pre-existing style nit, not caused by 8.4 scope boundary.
status: done 2026-11-24
archived: 2026-11-29
resolution: The nightly audit retry test now scopes both HTTP responses and attempt spans to matching sibling blocks. The live Dapr/Aspire test passed.

### DW-271: `OpenTelemetry.Instrumentation.StackExchangeRedis` prerelease pin — upgrade-on-GA trigger.

origin: migrated from legacy ledger ("Deferred from: 8-5-redis-otel-instrumentation (2026-04-23)"), 2026-09-01
location: Directory.Packages.props, NuGet.config, docs/dev/telemetry.md ADR-8.5-001
reason: - **`OpenTelemetry.Instrumentation.StackExchangeRedis` prerelease pin — upgrade-on-GA trigger.** Package pinned at `1.15.1-beta.1` in `Directory.Packages.props` per ADR-8.5-001 (b). Revisit this pin within **14 days of `1.15.0`** (non-prerelease) shipping on nuget.org, **OR by 2026-09-30**, whichever comes first. Owner: Memories release-manager rotation. Review-by: **2026-09-30**. On review, either (a) bump to the GA version and remove the `-beta.N` tag from `Directory.Packages.props` + update `packageSourceMapping` comment, or (b) file a new deferred-work entry with a fresh review-by if GA is still not shipped. Tracking: ADR-8.5-001 (g). [Directory.Packages.props, NuGet.config, docs/dev/telemetry.md ADR-8.5-001]
status: done 2026-11-24
archived: 2026-11-29
resolution: NuGet still lists only prerelease versions and the imported Hexalith.Builds catalog pins 1.21.0-beta.1. ADR-8.5-001 documents the review and tracks the next review in DW-739.

### DW-272: Malformed or truncated Redis breadcrumbs are still silently dropped by `ServerActivityStreamReader`.

origin: migrated from legacy ledger ("Deferred from: code review of 8-5-redis-otel-instrumentation (2026-04-23)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Telemetry/Infrastructure/ServerActivityStreamReader.cs
reason: - **Malformed or truncated Redis breadcrumbs are still silently dropped by `ServerActivityStreamReader`.** `TryParse(...)` catches `JsonException` and returns `null`, so the Story 8.5 hard Redis-span assertion can report a missing span when the real failure is capture corruption / truncation. Deferred as pre-existing review debt in the existing stderr-breadcrumb reader path. [tests/Hexalith.Memories.IntegrationTests/Telemetry/Infrastructure/ServerActivityStreamReader.cs]
status: done 2026-11-24
archived: 2026-11-29
resolution: The trace reader identifies malformed Memories-server activity breadcrumbs with a sanitized capture position. Seven parser cases cover truncation, malformed fields, and ordinary log messages that mention the marker.

### DW-275: Task 9.1 — `DualEmbeddingRoundTripTests` (Tier 2/3).

origin: migrated from legacy ledger ("Deferred from: 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/
reason: - **Task 9.1 — `DualEmbeddingRoundTripTests` (Tier 2/3).** Publishes a test CloudEvent via `DaprClient.PublishEventAsync` and polls both raw + NL hashes for dual indexing within 7s. Requires Aspire `DistributedApplicationTestingBuilder` + DAPR slim + Redis + FalkorDB + `conversation.echo` component. Follow-up: add under `tests/Hexalith.Memories.IntegrationTests/Ingestion/`.
status: done 2026-11-24
archived: 2026-11-29
resolution: The live nightly test publishes one CloudEvent through Dapr and checks both persisted vectors, their tenant and case, the AI description, the resolved graph node, and the completed Indexed workflow result within seven seconds.

### DW-285: Risk #3 coverage gap at unit level

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Risk #3 coverage gap at unit level** — `IndexGraphActivityTests.MultipleEventsSameCorrelationId_NoFanOut` and `GraphTraversalServiceTests.CorrelatedWith_InboundDirection_ReturnsCorrelatedSiblings` — the fan-out-prevention and inbound-traversal tests name-listed in Risk #3 that go beyond the two shipped tests. Tied to Task 9.4 `CorrelationRootEdgeTests`.
status: done 2026-11-24
archived: 2026-11-29
resolution: The traversal regression decodes the FalkorDB compact edge-map response for a correlated sibling and verifies the scoped CorrelatedWith query. The existing indexing test covers the no-fan-out producer behavior.

### DW-286: Risk #4 gap-marker unit tests

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Risk #4 gap-marker unit tests** — `GraphTraversalServiceTests.ExplicitIsStubTrue_IdentifiesGapMarker` + `.ExplicitIsStubFalse_IncludedInTraversal` + `.ContentAbsentHeuristicFallback_ForLegacyNodes`. Tied to Task 9.2 `OutOfOrderEventTests`.
status: done 2026-11-24
archived: 2026-11-29
resolution: The traversal test proves explicit stubs and legacy content-absent nodes are gap markers, while an explicitly non-stub node remains a normal result.

### DW-287: Risk #6 unit tests

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Risk #6 unit tests** — `GenerateEmbeddingActivityTests.ContentKind_PropagatesToTelemetryTag` + `EmbeddingRateLimiterActorTests.BothContentKinds_ConsumeSameBudget`. Tied to Task 8.7 `RateLimiterSizingValidator` deferral (Risk #6 guard + follow-up).
status: done 2026-11-24
archived: 2026-11-29
resolution: Both embedding kinds consume the same real tenant rate-limit actor state and the exhausted budget prevents another provider call. The existing telemetry theory verifies both content_kind values.

### DW-288: Risk #9 follow-up tests

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Risk #9 follow-up tests** — `MultipleTenantsWithBacklog_FairlyDequeuesAcrossTenants`, `RestartMidIteration_DoesNotDoubleScheduleSameRecord`, `NaturalLanguageEmbeddingRetryWorkflowTests.Idempotency_DuplicateScheduling_DoesNotDoubleIndex`. Tied to Task 9.3 `DegradedNaturalLanguageEmbeddingTests`.
status: done 2026-11-24
archived: 2026-11-29
resolution: The retry worker test verifies fair batch progress across 100 tenants. Live Redis and Dapr tests cover interruption after dequeue, restart with an accepted schedule whose acknowledgement was lost, and a repeated retry while one workflow owns the same record. Only the original attempt generates and publishes the vector.

### DW-291: Task 1.9 Improvement AD dynamic-compilation `ProjectCompilationTests`

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Task 1.9 Improvement AD dynamic-compilation `ProjectCompilationTests`** — diff ships the weaker file-content-string form (`File.ReadAllText` + regex assertions). The stronger dynamic-compilation variant that builds a throwaway project and asserts zero `DAPR_CONVERSATION` diagnostics is deferred; current form still catches the regression the Improvement AD cared about.
status: done 2026-11-24
archived: 2026-11-29
resolution: ProjectCompilationTests compiles the pinned Dapr API with the evaluated Server and Contracts MSBuild suppression settings. Server emits successfully while the control fails with DAPR_CONVERSATION. A source-project check covers direct suppression elsewhere.

### DW-294: S6-F1. Comparer-rebuild guard test/analyzer for `new Dictionary<string, MetadataField>(...)` without explicit comparer.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F1. Comparer-rebuild guard test/analyzer for `new Dictionary<string, MetadataField>(...)` without explicit comparer.** D6 normalizes Ordinal at the contract boundary (`IngestionInput.Metadata` / `IndexInput.Metadata` `init` accessors), but intermediate copies that build a fresh `Dictionary` without passing the comparer escape the safety net. Follow-up: add a unit test that scans the server project sources for `new Dictionary<string, MetadataField>` calls and asserts each one passes a comparer, OR introduce a Roslyn analyzer.
status: done 2026-11-24
archived: 2026-11-29
resolution: The Roslyn guard binds explicit, aliased and target-typed metadata dictionary constructors. Case annotation metadata and directory ingestion copies now pass StringComparer.Ordinal. All 58 focused guard and service tests passed.

### DW-295: S6-F2. Replace `LogGateFailedOpen` side-comment contract with explicit outer-caller log on null return.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F2. Replace `LogGateFailedOpen` side-comment contract with explicit outer-caller log on null return.** `WorkflowReplaySafetyHostedService.cs:75-77` currently relies on a code comment that "TryCountInFlightAsync already logged" — fragile to inner-method refactors. Follow-up: add an outer "gate-bypassed" Critical log whenever the count is null, regardless of inner-method logging.
status: done 2026-11-24
archived: 2026-11-29
resolution: StartingAsync emits a single Critical 9173 at the fail-open decision, carrying the count failure reason and exception. A registry-failure regression checks the logged fields and absence of further sidecar enumeration.

### DW-296: S6-F3. Replace reflection-on-private-static in `BuildIndexMetadata_*` test with `internal` + `InternalsVisibleTo`.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F3. Replace reflection-on-private-static in `BuildIndexMetadata_*` test with `internal` + `InternalsVisibleTo`.** Test currently uses `BindingFlags.NonPublic | BindingFlags.Static` to reach `IngestionWorkflow.BuildIndexMetadata`. Follow-up: mark the method `internal`, add `InternalsVisibleTo` to `Hexalith.Memories.Server.Tests`, and rewrite the test to call directly.
status: done 2026-11-24
archived: 2026-11-29
resolution: The Server test assembly calls internal IngestionWorkflow.BuildIndexMetadata directly using the existing friend assembly declaration. The workflow tests verify ordinal, case-sensitive lookup across the copy.

### DW-297: S6-F4. Split `LogDiscrepancyDetected` emission for note-only vs. true-discrepancy cases.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F4. Split `LogDiscrepancyDetected` emission for note-only vs. true-discrepancy cases.** Notes now flow through the same Warning logger event as discrepancies, inflating volume for healthy tenants during NL rollout. Follow-up: split into `LogDiscrepancyDetected` (Warn) + `LogConsistencyNoteObserved` (Info/Debug).
status: done 2026-11-24
archived: 2026-11-29
resolution: Consistency verification emits Warning 8201 for repair findings and Information 8212 for note-only observations. The structured fields and historic recovery guidance are documented. The mixed and over-cap tests verify both streams.

### DW-298: S6-F5. Tighten OCE `when` filter at `WorkflowReplaySafetyHostedService.cs:177-181` to log per-call timeouts even during host shutdown.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F5. Tighten OCE `when` filter at `WorkflowReplaySafetyHostedService.cs:177-181` to log per-call timeouts even during host shutdown.** Currently `when (!cancellationToken.IsCancellationRequested)` swallows the per-call timeout when outer cancellation is concurrent. Follow-up: track the per-call CTS source explicitly and log if it was the cause regardless of outer state.
status: done 2026-11-24
archived: 2026-11-29
resolution: Each Dapr query uses its own timeout source linked to startup cancellation. Fake-clock tests cover an isolated timeout, a timeout concurrent with shutdown, and shutdown alone. The first two retain the Critical sidecar-query-timeout reason.

### DW-301: S6-F8. Add inner-loop deadline check to `WorkflowReplaySafetyHostedService.TryCountInFlightAsync`.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-F8. Add inner-loop deadline check to `WorkflowReplaySafetyHostedService.TryCountInFlightAsync`.** With 100-instance pages and 10s per-query timeout, hundreds of active instances can outlive the documented 5-min `TotalTimeout`. Follow-up: thread the outer deadline through the inner enumeration.
status: done 2026-11-24
archived: 2026-11-29
resolution: One startup deadline now bounds registry operations, tracked state reads, fallback pages and polling delays. Fake-clock coverage runs a slow batch on each path, observes 9172 within the budget, and proves there are no later calls.

### DW-307: S6-FE. Normalize the `ConsistencyVerificationResultHumanFormatter` "notes: none" / "Notes:" header layout across the discrepancy-empty / discrepancy-populated branches.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing Session 6 (2026-04-25)"), 2026-09-01
location: n/a
reason: - **S6-FE. Normalize the `ConsistencyVerificationResultHumanFormatter` "notes: none" / "Notes:" header layout across the discrepancy-empty / discrepancy-populated branches.** Cosmetic; minimal operator impact.
status: done 2026-11-24
archived: 2026-11-29
resolution: Human verification output always uses the Notes heading, with an indented none line when empty. Four CLI invocation cases check the exact layout with and without notes and discrepancies.

### DW-311: W3. `tools/test.sh` Python heredoc has no error path if `python3` is missing.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/test.sh
reason: - **W3. `tools/test.sh` Python heredoc has no error path if `python3` is missing.** Linux/macOS runners always have it; Windows uses `test.ps1`. Add `command -v python3` guard with a clear error if Linux/macOS distros are added later that omit it. (`tools/test.sh:134`)
status: done 2026-11-23
archived: 2026-11-29
resolution: 2026-11-23 — spec-five-deferred-integration-tooling.md. The Bash wrapper checks that python3 can run and import the report parser before replacing the results directory or running dotnet. Isolated PATH regressions prove that existing reports survive when Python is missing or broken and that runs without a results directory still work.

### DW-312: W4. Python `{*}Counters` namespace XPath requires Python ≥ 3.8.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/test.sh:140
reason: - **W4. Python `{*}Counters` namespace XPath requires Python ≥ 3.8.** Current ubuntu-latest ships 3.10+; document as a runner-version floor or hardcode the TRX namespace `http://microsoft.com/schemas/VisualStudio/TeamTest/2010`. (`tools/test.sh:140`, `tools/verify-integration-fast-coverage.py:54`)
status: done 2026-11-23
archived: 2026-11-29
resolution: 2026-11-23 — spec-five-deferred-integration-tooling.md. The Bash runner and integration-fast verifier qualify element names from the TRX root namespace, avoiding wildcard XPath. The focused suite exercises standard namespaced and namespace-free reports through both entry points.

### DW-315: W7. `Substitute.For<WorkflowActivityContext>()` may fail if Dapr.Workflow seals the type in a future SDK.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Telemetry/AspireEndToEndTraceTests.cs:330
reason: - **W7. `Substitute.For<WorkflowActivityContext>()` may fail if Dapr.Workflow seals the type in a future SDK.** Works against 1.17.6; failure mode is loud (NSubstitute throws at instantiation). (`tests/Hexalith.Memories.IntegrationTests/Telemetry/AspireEndToEndTraceTests.cs:330`)
status: done 2026-11-24
archived: 2026-11-29
resolution: The nightly Aspire trace seeds Redis using the canonical syntactic projection and tenant key builder without constructing a WorkflowActivityContext proxy. The trace test requires the CLI to return the seeded unit.

### DW-316: W9. CONTRIBUTING.md skip wording (`Requires Docker - see CONTRIBUTING.md`) is documented but not wired into any test SkipAttribute.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: n/a
reason: - **W9. CONTRIBUTING.md skip wording (`Requires Docker - see CONTRIBUTING.md`) is documented but not wired into any test SkipAttribute.** Spec text is aspirational, not enforced as a contract. Wire it via a custom SkipAttribute when Docker-required local skips are needed. (`CONTRIBUTING.md:76-81`)
status: done 2026-11-23
archived: 2026-11-29
resolution: 2026-11-23 — spec-five-deferred-integration-tooling.md. CONTRIBUTING.md now points contributors without Docker to the unit and contract lane and describes a running engine as a prerequisite for integration and benchmarks. The guide no longer promises a skip diagnostic.

### DW-322: W16 [partially resolved in 14.2]. `Where-Object {-notlike *.snupkg}` masks regression risk.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/validate-release-packages.ps1
reason: - **W16 [partially resolved in 14.2]. `Where-Object {-notlike *.snupkg}` masks regression risk.** `tools/validate-release-packages.ps1` now uses `Where-Object { $_.Extension -ieq '.nupkg' }` for explicit extension matching. The mirror in `tools/publish-nuget.ps1:40-42` is intentionally not touched in 14.2 because the story's file scope only permits a `publish-nuget.ps1` edit when there is a concrete partial-publish gap; cosmetic alignment alone does not meet that bar. Re-open trigger: a partial-publish recovery story that already touches `publish-nuget.ps1`, or first .snupkg-symbol introduction.
status: done 2026-11-24
archived: 2026-11-29
resolution: The package validator and publisher both require regular files with the exact .nupkg extension. The successful publish fixture excludes symbols, directories and links. Reopen if the two selectors accept different staged files. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-323: W17. `verify-integration-fast-coverage.py` exit codes don't distinguish "missing surface" from "tool error".

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/verify-integration-fast-coverage.py
reason: - **W17. `verify-integration-fast-coverage.py` exit codes don't distinguish "missing surface" from "tool error".** Both yield exit 1; use distinct codes (e.g., 2 for parse error, 3 for empty results, 1 for missing surfaces). (`tools/verify-integration-fast-coverage.py`)
status: done 2026-11-23
archived: 2026-11-29
resolution: 2026-11-23 — spec-five-deferred-integration-tooling.md. The integration-fast verifier distinguishes covered surfaces (0), missing surfaces (1), invalid input (2) and unusable evidence (3). Focused subprocess tests cover the exit codes and input diagnostics.

### DW-327: W21. `tools/test.sh` Slow/Integration arms collapsed via `|`.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/test.sh
reason: - **W21. `tools/test.sh` Slow/Integration arms collapsed via `|`.** Functionally correct today (same project list); diverges from `test.ps1`. Resync if Slow ever gets its own list. (`tools/test.sh:79`)
status: done 2026-11-23
archived: 2026-11-29
resolution: 2026-11-23 — spec-five-deferred-integration-tooling.md. The separated fast and slow inventories already route correctly in Bash and PowerShell. Added executable regressions for both wrappers covering project selection and trait arguments for the all-integration, fast, slow and performance selectors.

### DW-331: S11-FB. Compile-time symbol verification for `tools/integration-fast-required-surfaces.txt` (review patch P9).

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tools/integration-fast-required-surfaces.txt
reason: - **S11-FB. Compile-time symbol verification for `tools/integration-fast-required-surfaces.txt` (review patch P9).** Currently the verifier surfaces missing classes only after CI runs the lane. Promoting the check to compile-time requires either (a) a `ProjectReference` to `Hexalith.Memories.IntegrationTests` from a Docker-free test project (pulls integration deps), (b) a refactor of the surfaces file into a typed C# inventory consumed by both the verifier (after build) and a unit test, or (c) a `dotnet test --list-tests` step in CI before the test run. Re-open trigger: first surface drift incident, or the next time the surfaces list grows past ~10 entries.
status: done 2026-11-24
archived: 2026-11-29
resolution: The fast integration build generates nameof references from the 21 registered class and method entries before CoreCompile. A disposable inventory containing a missing class and method failed compilation with CS0234 and CS0117.

### DW-349: 12.4-RV10. `extract_backtick_path` silently drops bare-token bullets without an author-facing diagnostic.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:204-212
reason: - **12.4-RV10. `extract_backtick_path` silently drops bare-token bullets without an author-facing diagnostic.** `tools/check-story-file-scope.py:204-212` — author who forgets backticks gets no warning. Story 12.3 author UX.
status: done 2026-11-24
archived: 2026-11-29
resolution: The current parser emits a file-and-line warning for an unbackticked allowed-scope bullet. The scope fixture proves the warning and the subsequent refusal if the bare path is changed.

### DW-350: 12.4-RV11. `to_posix(path)` embeds Windows drive letter in diagnostic header.

origin: migrated from legacy ledger ("Deferred from: code review of story-12.4 (2026-05-01)"), 2026-09-01
location: tools/check-story-file-scope.py:347-348
reason: - **12.4-RV11. `to_posix(path)` embeds Windows drive letter in diagnostic header.** `tools/check-story-file-scope.py:347-348` — emit `story_path.relative_to(REPO_ROOT).as_posix()` instead. Story 12.3 territory; cosmetic.
status: done 2026-11-24
archived: 2026-11-29
resolution: The current display_path helper omits Windows drive and UNC anchors. The diagnostics fixture covers same-drive, cross-drive and UNC paths with Windows path semantics.

### DW-377: 12.4-RV10: the existing `Out-of-scope files:` diagnostic surfaces dropped bare-token bullets

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV10** — the existing `Out-of-scope files:` diagnostic surfaces dropped bare-token bullets whenever a contributor's changed-file landing references one. A separate parse-time stderr warning would help story authors before any commit, but adding it was not part of 14.1's ACs and risks noisy false positives on legitimate non-bullet prose. Re-open trigger: an author-confusion incident or a story template redesign that needs pre-commit author warnings.
status: done 2026-11-24
archived: 2026-11-29
resolution: The current parser issues a parse-time warning for a bare bullet even when that file is absent from the changed set. The scope fixture checks both the warning and the later scope refusal.

### DW-378: 12.4-RV11: cosmetic only. CI uses a repo-relative `_bmad-output/implementation-artifacts`

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: _bmad-output/implementation-artifacts
reason: - **12.4-RV11** — cosmetic only. CI uses a repo-relative `_bmad-output/implementation-artifacts` artifacts root, so production diagnostics never embed a drive letter; the issue surfaces only in local Windows runs. Re-open trigger: a maintainer-visible diagnostic that exposes a local Windows path in a maintainer-facing channel.
status: done 2026-11-24
archived: 2026-11-29
resolution: The Windows diagnostics fixture verifies repo-relative same-drive paths and drive-free external diagnostics. CONTRIBUTING.md documents both forms.

### DW-390: W16: partially closed. Cleaned up in `tools/validate-release-packages.ps1`. The mirror in

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: tools/validate-release-packages.ps1
reason: - **W16 — partially closed.** Cleaned up in `tools/validate-release-packages.ps1`. The mirror in `tools/publish-nuget.ps1` is intentionally not touched in 14.2 because the story's file scope only permits a `publish-nuget.ps1` edit when there is a concrete partial-publish gap; cosmetic alignment alone does not meet that bar.
status: done 2026-11-24
archived: 2026-11-29
resolution: The publish-nuget.ps1 half of W16 now matches validation by exact .nupkg extension and regular file type. Reopen if the actual upload list includes staged symbols, directories or links. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-391: S11-FB: out of 14.2 scope (compile-time symbol verification for integration-fast surfaces).

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **S11-FB** — out of 14.2 scope (compile-time symbol verification for integration-fast surfaces).
status: done 2026-11-24
archived: 2026-11-29
resolution: Already resolved. S11-FB is the item completed as DW-331 in 7bbfe9d075c47d3563ed3613cc45a39e0808c2ff: the fast integration build generates compile-time references for every registered surface. Closed as a duplicate during the spec-seven-ordered-deferred-items.md triage.

### DW-393: 13.7-RV1. End-to-end uses Redis `KEYS` in 3-minute polling loop.

origin: migrated from legacy ledger ("Deferred from: code review of 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide (2026-05-03)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/OllamaEmbeddingEndToEndTests.cs:192
reason: - **13.7-RV1. End-to-end uses Redis `KEYS` in 3-minute polling loop.** `tests/Hexalith.Memories.IntegrationTests/Ingestion/OllamaEmbeddingEndToEndTests.cs:192` — `KEYS` is O(n) and prod-banned but acceptable in tests with bounded data and a non-parallel collection; the 3-min budget masks slow CI. Re-open trigger: any flake report attributing to this wait, or a need to scale the integration suite.
status: done 2026-11-24
archived: 2026-11-29
resolution: Already resolved. Since d251022615d6fd331ec90fae4baa726750d88f4f (Story 14.4) the Ollama end-to-end wait reads the targeted semantic and chunk hashes built by IndexSchemaDefinitions and never enumerates the keyspace with KEYS. The three-minute ceiling remains only as the wait budget. Verified during the spec-seven-ordered-deferred-items.md triage.

### DW-394: 13.7-RV2. URL-escape `tenantId`/`canary` in search query interpolation.

origin: migrated from legacy ledger ("Deferred from: code review of 13-7-integration-tests-aspire-fixtures-and-operator-deployment-guide (2026-05-03)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/OllamaEmbeddingEndToEndTests.cs:107
reason: - **13.7-RV2. URL-escape `tenantId`/`canary` in search query interpolation.** `tests/Hexalith.Memories.IntegrationTests/Ingestion/OllamaEmbeddingEndToEndTests.cs:107` — defensive only; both values are `Guid.NewGuid().ToString("N")` hex without URL-reserved characters. Re-open trigger: generator change that introduces non-hex chars.
status: done 2026-11-24
archived: 2026-11-29
resolution: Already resolved. Since d251022615d6fd331ec90fae4baa726750d88f4f (Story 14.4) the search request escapes tenantId and canary with Uri.EscapeDataString. Verified during the spec-seven-ordered-deferred-items.md triage.

### DW-400: 15.3-RV6. `GenerateEmbeddingActivity._redis is not null` silent no-op when keyed Redis service is missing.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs:81-91
reason: - **15.3-RV6. `GenerateEmbeddingActivity._redis is not null` silent no-op when keyed Redis service is missing.** `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs:81-91` — File Scope L88 wording "if the runtime marker reader can be injected cleanly" treats this guard as intentionally optional; the mandatory correctness gate is at both indexing activities. Follow-up: either make `IConnectionMultiplexer` required at this site or emit a startup warning when the keyed registration is absent. Re-open trigger: any production deployment where DI omits the `"redis"` keyed `IConnectionMultiplexer` registration but the indexing activities also become optional, or a missed-write incident attributed to this site.
status: done 2026-11-24
archived: 2026-11-29
resolution: GenerateEmbeddingActivity and GenerateChunkEmbeddingsActivity now require the keyed "redis" connection and always read the active migration marker before calling the provider. A host without that registration cannot create either activity. Focused tests cover null construction, ActivatorUtilities creation with and without the keyed registration, and a chunked write blocked by a marker for another target. See spec-seven-ordered-deferred-items.md.

### DW-413: 1.1-RR2. `DAPR_API_TOKEN_MODE` default silently disables token authentication.

origin: migrated from legacy ledger ("Deferred from: code review of 1-1-project-scaffolding-and-single-command-boot (2026-05-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **1.1-RR2. `DAPR_API_TOKEN_MODE` default silently disables token authentication.** A missing or typo'd `DAPR_API_TOKEN_MODE` value yields `(null, null)` from `ResolveDaprApiTokens` and skips both sidecar and application token wiring with no log entry. - ID: 1.1-RR2 - Status: accepted - Source story: 1-1-project-scaffolding-and-single-command-boot - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: A production incident traces a missing-token deployment back to a `DAPR_API_TOKEN_MODE` typo or omission. - Rationale: Default-disabled is the intentional posture for local dev and the Aspire integration-test fixture; production runs ship `DAPR_API_TOKEN_MODE=enabled` via secret manifest and never go through this branch silently.
status: done 2026-11-24
archived: 2026-11-29
resolution: DaprApiTokenConfiguration now accepts only enabled, disabled, blank or unset DAPR_API_TOKEN_MODE values in the AppHost. Any other value stops startup without echoing the value, so a typo cannot start the sidecars without token authentication. DaprApiTokenConfigurationTests cover the accepted modes, missing tokens, typos and the non-echo rule. See spec-seven-ordered-deferred-items.md.

### DW-414: 1.1-RR3. Obsolete `WithReference` (CS0618) suppression hides upstream Aspire migration.

origin: migrated from legacy ledger ("Deferred from: code review of 1-1-project-scaffolding-and-single-command-boot (2026-05-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs; Directory.Packages.props
reason: - **1.1-RR3. Obsolete `WithReference` (CS0618) suppression hides upstream Aspire migration.** `#pragma warning disable CS0618` wraps the project-level component references; Aspire 14.x will remove the API. - ID: 1.1-RR3 - Status: carried-forward - Source story: 1-1-project-scaffolding-and-single-command-boot - Target artifact: src/Hexalith.Memories.AppHost/Program.cs; Directory.Packages.props - Re-open trigger: Aspire 14.x package bump turns the warning into an error, or CommunityToolkit.Aspire.Hosting.Dapr releases a non-obsolete component-binding API. - Rationale: CommunityToolkit.Aspire.Hosting.Dapr 9.7 still reads project-level component references; removing the suppression now would break sidecar wiring with no upstream replacement. Owner: the AppHost/release maintainer carries the CS0618 suppression and removes it when the trigger fires (the Aspire 14.x bump, or a non-obsolete CommunityToolkit.Aspire.Hosting.Dapr component-binding API). Re-confirmed carried-forward by Story 19.1 (2026-06-30).
status: done 2026-11-24
archived: 2026-11-29
resolution: The pinned CommunityToolkit.Aspire.Hosting.Dapr lifecycle hook reads component references only from sidecar resources, and every project already had identical sidecar references. The obsolete project-level references and their CS0618 pragmas are removed. The AppHost-wide CS0618 NoWarn is replaced by pragmas around the four AddProject calls, so new obsolete APIs surface again. AppHostDaprComponentReferenceTests verifies each sidecar component set and that no project carries a reference. AppHostComponentFileOrderingTests started the real topology. See spec-seven-ordered-deferred-items.md.

### DW-415: 1.1-RR4. `RepositoryRootLocator.Resolve()` failure is unhandled in AppHost helpers.

origin: migrated from legacy ledger ("Deferred from: code review of 1-1-project-scaffolding-and-single-command-boot (2026-05-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **1.1-RR4. `RepositoryRootLocator.Resolve()` failure is unhandled in AppHost helpers.** `EnsureTestDataRoot`, `EnsureSecretsFile`, `ResolveDaprConfigPath`, and `ResolveRedisConfigPath` propagate raw `InvalidOperationException` if the AppHost runs from outside a recognizable repo layout. - ID: 1.1-RR4 - Status: accepted - Source story: 1-1-project-scaffolding-and-single-command-boot - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: A user runs the AppHost from a packaged distribution or detached workspace and files an issue about the cryptic "repository root not found" error. - Rationale: AppHost is dev/CI-side only and always launched from within the repo today; the locator's own exception message names the lookup keys and is debuggable.
status: done 2026-11-24
archived: 2026-11-29
resolution: Already resolved. Since acfdf2114d5f649397f9dfbe58a5253ccba86484 RepositoryRootLocator reports the marker file, both searched directories and the remedy instead of a bare not-found error, and RepositoryRootLocator_MissingMarker_Throws covers the message. Verified during the spec-seven-ordered-deferred-items.md triage.

### DW-416: 1.1-RR5. `test-data/README.md` write race between parallel AppHosts.

origin: migrated from legacy ledger ("Deferred from: code review of 1-1-project-scaffolding-and-single-command-boot (2026-05-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **1.1-RR5. `test-data/README.md` write race between parallel AppHosts.** `EnsureTestDataRoot` uses non-atomic `File.Exists` then `File.WriteAllText`; two simultaneous AppHost runs can collide on the README. - ID: 1.1-RR5 - Status: accepted - Source story: 1-1-project-scaffolding-and-single-command-boot - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: A developer reports a transient `IOException: file in use` on AppHost startup, or CI begins running multiple parallel AppHosts in a single sandbox. - Rationale: The README is created once per workspace lifetime; subsequent AppHost runs short-circuit on `File.Exists`. Collision window is sub-millisecond and only on the first ever run.
status: done 2026-11-24
archived: 2026-11-29
resolution: TestDataRoot stages the first-run README in a unique temporary file and installs it with a non-overwriting move. Concurrent AppHosts therefore neither collide on an open file nor truncate an existing README. TestDataRootTests cover creation, preservation of an existing README, and 32 concurrent first runs that leave one complete README and no temporary files. See spec-seven-ordered-deferred-items.md.

### DW-418: 1.1-RR7. `ResolveAllocatedEndpoint` `Single()` failure lacks context.

origin: migrated from legacy ledger ("Deferred from: code review of 1-1-project-scaffolding-and-single-command-boot (2026-05-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **1.1-RR7. `ResolveAllocatedEndpoint` `Single()` failure lacks context.** A missing or duplicated endpoint name surfaces as a bare `InvalidOperationException` with no message naming the resource or endpoint. - ID: 1.1-RR7 - Status: accepted - Source story: 1-1-project-scaffolding-and-single-command-boot - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: An Aspire upgrade renames endpoint keys and the unmatched lookup produces a triage ticket that costs more than the wrapping cost would have saved. - Rationale: AppHost-internal helper used for two known endpoint names (`redis`, `falkordb`); the surrounding `OnResourceReady`/`BeforeResourceStartedEvent` callbacks would themselves fail in a debuggable way if the endpoint contract drifts.
status: done 2026-11-24
archived: 2026-11-29
resolution: AllocatedEndpointResolver replaces the Single() lookup for the Redis and OpenBao endpoints. A missing name reports the resource, the endpoint and the available endpoint names, and a duplicate name reports the resource, endpoint and count. AllocatedEndpointResolverTests cover host normalization, missing, duplicate and unallocated endpoints, and a resource without endpoints. See spec-seven-ordered-deferred-items.md.

### DW-419: 15.6-CR1. Tight Redis PING reconnect loop without exponential backoff.

origin: migrated from legacy ledger ("Deferred from: code review of 15-6-scaffolding-hardening-sweep (2026-05-18)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **15.6-CR1. Tight Redis PING reconnect loop without exponential backoff.** `WaitForRedisPingAsync` reconnects every 500 ms for up to 2 minutes against a Redis that may already be struggling; no backoff, no jitter. - ID: 15.6-CR1 - Status: accepted - Source story: 15-6-scaffolding-hardening-sweep - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: A developer reports AppHost log spam or a Redis backpressure incident traces back to the readiness probe loop. - Rationale: Cosmetic vs functional under current single-developer / CI load profile; the 500 ms cadence is below SE.Redis's own retry intervals and never has more than one in-flight connection.
status: done 2026-11-24
archived: 2026-11-29
resolution: The AppHost Redis readiness probe now waits between failed attempts using RedisReadinessBackoff: 1 s doubling to a 4 s cap, with equal jitter, so no wait is shorter than the former fixed 500 ms cadence and none runs past the probe deadline. RedisReadinessBackoffTests cover growth, the cap, jitter bounds, the 500 ms floor, deadline clamping and argument validation. See spec-seven-ordered-deferred-items.md.

### DW-421: 15.6-CR3. `File.WriteAllText` on DAPR component files is not atomic.

origin: migrated from legacy ledger ("Deferred from: code review of 15-6-scaffolding-hardening-sweep (2026-05-18)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **15.6-CR3. `File.WriteAllText` on DAPR component files is not atomic.** AppHost writes component YAMLs via `File.WriteAllText` which truncates-then-writes; a hot-reload watcher could read a partial file. - ID: 15.6-CR3 - Status: accepted - Source story: 15-6-scaffolding-hardening-sweep - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: `DAPR_COMPONENT_RELOAD_INTERVAL` gets enabled for local dev, or a developer reports a transient "invalid YAML" sidecar error during AppHost restart. - Rationale: Per-PID directory isolation means no other daprd process watches the same path; the local daprd does not have hot-reload enabled by default. Switching to write-temp-then-rename is a standalone hardening, not a Story 15.6 regression.
status: done 2026-11-24
archived: 2026-11-29
resolution: DaprRedisComponentFiles now installs the state store, pub/sub, access-telemetry store and configuration components through OpenBaoProtectedFileSystem.WriteAllTextAtomically, and the llm component uses the same helper. Each file is staged and moved into place, so a reader never sees a truncated document. DaprRedisComponentFilesTests prove an open reader keeps the complete earlier document after a rewrite, leave no temporary files and check owner-only modes. AppHostComponentFileOrderingTests started the real topology. See spec-seven-ordered-deferred-items.md.

### DW-428: 2.7-CR6. MCP error path uses `UnknownScope()` for known-tenant errors.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR6. MCP error path uses `UnknownScope()` for known-tenant errors.** `McpErrorMapper.cs:61, 86, 105, 132` — only the forbidden branch passes real scope. Rationale: requires plumbing `requestedTenantId`/`@case` through `Map`/`MapGeneric`/`MapValidation` from `SearchMemoryTool`; touches every MCP tool that hits the error mapper.
status: done 2026-11-24
archived: 2026-11-29
resolution: MCP search diagnostics keep the well-formed tenant and case request context with unknown isolation. Missing or malformed identifiers are suppressed, and search tool tests cover validation and remote errors. See spec-ten-deferred-search-response-reliability.md.

### DW-429: 2.7-CR7. `MapOmittedReason` falls to default `None` for future enum values

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR7. `MapOmittedReason` falls to default `None` for future enum values** (Density, Redaction, Policy, Authorization, TrueAbsence). Rationale: lower-level `OmittedReason` enum doesn't expose those today; reopens when the server starts emitting them.
status: done 2026-11-24
archived: 2026-11-29
resolution: The mapper explicitly handles all current omission reasons and refuses unknown values with a fixed diagnostic. SearchPackets_RejectUnrecognizedOmissionReasons covers single-axis and degraded hybrid input. See spec-ten-deferred-evidence-packet-mapping.md.

### DW-430: 2.7-CR8. SHA-256 expansion handle truncated to 16 hex (64 bits) + `|`-delimited material allows injection collisions.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR8. SHA-256 expansion handle truncated to 16 hex (64 bits) + `|`-delimited material allows injection collisions.** `EvidencePacketMapper.cs:508-513`. Rationale: needs handle-format decision (length, delimiter, length-prefix vs delimiter).
status: done 2026-11-24
archived: 2026-11-29
resolution: The mapper emits v2 handles with four length-prefixed fields and 128 bits of SHA-256. The golden vector and v1 JSON round trip are covered in the mapper and serialization suites. See spec-ten-deferred-evidence-packet-mapping.md.
decision: 2026-09-01 Versioned length-prefixed handle — Emit a v2 length-prefixed handle with at least 128 hash bits and accept v1 during migration.
decision: 2026-09-01 Versioned length-prefixed handle — Emit a v2 length-prefixed handle with at least 128 hash bits and accept v1 during migration.

### DW-431: 2.7-CR9. `source.CaseId` copied verbatim from upstream with no scope-consistency check

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR9. `source.CaseId` copied verbatim from upstream with no scope-consistency check** (decision-needed). Rationale: needs design call between trust-upstream / overwrite / skip / throw.
status: done 2026-11-24
archived: 2026-11-29
resolution: Single-axis and hybrid mapping reject a source that explicitly names a different case. Contracts, CLI and MCP tests confirm the refusal and verify that the failed surface response carries no source results. See spec-ten-deferred-evidence-packet-mapping.md.
decision: 2026-09-06 Reject mismatch — Validate CaseId consistency and return a stable fail-closed error.
decision: 2026-09-06 Reject mismatch — Validate CaseId consistency and return a stable fail-closed error.

### DW-436: 2.7-CR14. Inconsistent `permissionsContext` values across surfaces

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR14. Inconsistent `permissionsContext` values across surfaces** (`tenant`/`tenant-case`/`mcp-auth`/`mcp-error`). Rationale: needs a single source-of-truth constant list.
status: done 2026-11-24
archived: 2026-11-29
resolution: EvidencePacketPermissionsContext defines the existing scope vocabulary used by CLI, MCP and the mapper. The contract guide records when each wire value is used. See spec-ten-deferred-search-response-reliability.md.

### DW-438: 2.7-CR16. `Combined` omission reason on degraded result strips token-budget hint from recovery.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR16. `Combined` omission reason on degraded result strips token-budget hint from recovery.** Rationale: paired with 2.7-CR11/CR12 precedence redesign.
status: done 2026-11-24
archived: 2026-11-29
resolution: Combined backend and budget omissions keep retry and backend health guidance first, followed by IncreaseTokenBudget. The mapper and CLI JSON tests pin the order. See spec-ten-deferred-evidence-packet-mapping.md.
decision: 2026-09-01 Emit additive recoveries — Keep backend recovery primary and add deterministic IncreaseTokenBudget when Combined includes budget omission.
decision: 2026-09-01 Emit additive recoveries — Keep backend recovery primary and add deterministic IncreaseTokenBudget when Combined includes budget omission.

### DW-439: 2.7-CR17. `McpErrorPayload` not registered in source-gen `MemoriesJsonContext`

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR17. `McpErrorPayload` not registered in source-gen `MemoriesJsonContext`** (AOT-only risk; works today via reflection fallback). Rationale: needs Mcp-side source-gen context.
status: done 2026-11-24
archived: 2026-11-29
resolution: McpErrorJsonContext generates the structured error envelope and packet metadata. MCP mapper and tool tests verify the existing camel-case fields and optional case behavior. See spec-ten-deferred-search-response-reliability.md.

### DW-442: 2.7-CR20. `EvidencePacketResultSummary.Query` echoes raw caller query verbatim

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR20. `EvidencePacketResultSummary.Query` echoes raw caller query verbatim** (defense-in-depth length cap / sanitize). Rationale: caller-supplied, not a leak.
status: done 2026-11-24
archived: 2026-11-29
resolution: Search and diagnostic packets suppress queries matching the shared sensitive-text filter and limit query display to 1,024 UTF-16 code units. The mapper test covers a surrogate boundary, a sensitive suffix, and distinct handles for identical display text. See spec-ten-deferred-evidence-packet-mapping.md.

### DW-443: 2.7-CR21. Whitespace-only `caseId` inconsistency

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR21. Whitespace-only `caseId` inconsistency** (`permissionsContext: "tenant"` while `scope.caseId: " "`). Rationale: input-validation polish.
status: done 2026-11-24
archived: 2026-11-29
resolution: Search and diagnostic mapping normalize blank case IDs to tenant scope. SearchAndErrorPackets_NormalizeWhitespaceOnlyCaseScope also checks the expansion handle scope. See spec-ten-deferred-evidence-packet-mapping.md.

### DW-445: 2.7-CR23. `HybridSearchResult.Results` not null-guarded in mapper.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR23. `HybridSearchResult.Results` not null-guarded in mapper.** Rationale: contract guarantees non-null via `required`; defensive-only.
status: done 2026-11-24
archived: 2026-11-29
resolution: Both mappers reject a null results collection with a fixed diagnostic. SearchPackets_RejectMissingResultsCollections covers single-axis and hybrid results. See spec-ten-deferred-evidence-packet-mapping.md.

### DW-446: 2.7-CR24. `FromSearchResult` passes `null` for `AllEnabledAxesUnavailable` vs hybrid passing actual value.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR24. `FromSearchResult` passes `null` for `AllEnabledAxesUnavailable` vs hybrid passing actual value.** Rationale: cosmetic; semantically correct since single-axis has no multi-axis concept.
status: done 2026-11-24
archived: 2026-11-29
resolution: The all-axes availability signal is intentionally hybrid-only. The mapping guide and single-axis null regression pin this contract alongside the existing hybrid-degradation test. See spec-ten-deferred-evidence-packet-mapping.md.

### DW-447: 2.7-CR25. `McpErrorMapper.MapAuthorization` forbidden message echoes `requestedTenantId`.

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-05-20)"), 2026-09-01
location: n/a
reason: - **2.7-CR25. `McpErrorMapper.MapAuthorization` forbidden message echoes `requestedTenantId`.** Rationale: caller-supplied input echoed back, not a confirmation of alternate tenant existence.
status: done 2026-11-24
archived: 2026-11-29
resolution: Forbidden MCP prose and its message use fixed wording. MapAuthorization_Mismatch_ReturnsTenantForbidden checks both messages and the validated requested scope. See spec-ten-deferred-evidence-packet-mapping.md.

### DW-450: 16.1-CR1. Whitespace-only entry in `SupportedEventTypePatterns` silently promoted to wildcard `*`

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: src/Hexalith.Memories.Server/Handlers/ProjectionBindingMatcher.cs:137-140
reason: - **16.1-CR1. Whitespace-only entry in `SupportedEventTypePatterns` silently promoted to wildcard `*`** (`src/Hexalith.Memories.Server/Handlers/ProjectionBindingMatcher.cs:137-140`). Rationale: operator-error edge; promote to wildcard is consistent with empty-string semantics documented in `ProjectionBinding.SupportedEventTypePatterns` XML doc. Sweep later if any host reports surprise.
status: done 2026-11-24
archived: 2026-11-29
resolution: Whitespace-only pattern entries grant no coverage. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-451: 16.1-CR2. Trailing `.` or `/` in event names/source prefixes not trimmed before terminal-segment split

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: n/a
reason: - **16.1-CR2. Trailing `.` or `/` in event names/source prefixes not trimmed before terminal-segment split** (`ProjectionBindingMatcher.cs:155-159, 183-187`). Rationale: not produced by current callers; defensive normalization deferred to a normalization sweep.
status: done 2026-11-24
archived: 2026-11-29
resolution: Trim trailing separators before extracting route and event terminal segments. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-452: 16.1-CR3. Embedded `\` in event names not normalized to `.` or `/`

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: n/a
reason: - **16.1-CR3. Embedded `\` in event names not normalized to `.` or `/`** (`ProjectionBindingMatcher.cs:135`). Rationale: serializers in this stack emit `.`-separated event types; backslash variant is theoretical.
status: done 2026-11-24
archived: 2026-11-29
resolution: Normalize backslash-separated event names to their terminal segment. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-453: 16.1-CR4. Turkish-I / Unicode invariant casing produces non-byte-equal forms across tenants/routes

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: n/a
reason: - **16.1-CR4. Turkish-I / Unicode invariant casing produces non-byte-equal forms across tenants/routes** (`ProjectionBindingMatcher.cs:132, 167`). Rationale: current tenants/aggregates are ASCII; revisit when non-ASCII tenant ids are introduced.
status: done 2026-11-24
archived: 2026-11-29
resolution: Normalize comparison tokens with NFC and invariant casing, with ordinal tenant identity checks. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-454: 16.1-CR5. Bare `V2` input yields empty event key → `tenant/source//` double-slash comparison key

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: tenant/source//
reason: - **16.1-CR5. Bare `V2` input yields empty event key → `tenant/source//` double-slash comparison key** (`ProjectionBindingMatcher.cs:161`). Rationale: cosmetic — comparison key is internal, only surfaces in Subject if a bare `V2` event reaches the detector; unlikely.
status: done 2026-11-24
archived: 2026-11-29
resolution: Keep a nonempty key for event names that consist only of a version token. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-455: 16.1-CR6. Tenant-leakage assertion absent on structured log/telemetry payload

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Handlers/HandlerMismatchDetectorTests.cs
reason: - **16.1-CR6. Tenant-leakage assertion absent on structured log/telemetry payload** (`tests/Hexalith.Memories.Server.Tests/Handlers/HandlerMismatchDetectorTests.cs`). Rationale: currently no foreign-tenant fields are emitted on the warning; defensive assertion to add when telemetry shape expands.
status: done 2026-11-24
archived: 2026-11-29
resolution: Assert requested tenant and route on structured mismatch logs and meter tags. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-456: 16.1-CR7. Multi-slash collapse (`while (... "//")`) has no direct test

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: n/a
reason: - **16.1-CR7. Multi-slash collapse (`while (... "//")`) has no direct test** (`ProjectionBindingMatcher.cs:127-130`). Rationale: covered transitively by slash-normalization tests; explicit regression test is low priority.
status: done 2026-11-24
archived: 2026-11-29
resolution: Verify repeated source slashes collapse and duplicate route expectations coalesce. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-457: 16.1-CR8. Wildcard suffix matching test depth — current tests pass via exact-match coincidence, not via `*` honoring

origin: migrated from legacy ledger ("Deferred from: code review of 16-1-projection-registry-cross-check-design (2026-05-20)"), 2026-09-01
location: n/a
reason: - **16.1-CR8. Wildcard suffix matching test depth — current tests pass via exact-match coincidence, not via `*` honoring** (`ProjectionBindingMatcher.cs:108-111`). Rationale: add a targeted test when wildcard semantics is widened.
status: done 2026-11-24
archived: 2026-11-29
resolution: Verify a nonexact suffix-wildcard prefix matches and an unrelated prefix fails. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-459: 17.1-CR2. `EvidencePacketScope.PermissionsContext` not surfaced anywhere in `MemoriesScopeHeader` or mapping

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: src/Hexalith.Memories.Web/Components/Evidence/MemoriesScopeHeader.razor
reason: - **17.1-CR2. `EvidencePacketScope.PermissionsContext` not surfaced anywhere in `MemoriesScopeHeader` or mapping** (`src/Hexalith.Memories.Web/Components/Evidence/MemoriesScopeHeader.razor`, `EvidencePacketViewMapping.cs`). Rationale: needs a UX call on where/how to display the machine-readable permission context (chip? expandable detail?); not blocking AC1.
status: done 2026-11-25
archived: 2026-11-29
resolution: The scope header displays localized, allowlisted permission context labels with an unavailable fallback. MemoriesScopeHeader_PermissionsContext_ShouldRenderOnlyKnownLabels covers tenant, case and MCP contexts and rejects unknown input.

### DW-461: 17.1-CR4. `EvidencePacketSource.AnnotationsCount/CaseId/CaseName` not rendered in Source Citation Stack

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: EvidencePacketSource.AnnotationsCount/CaseId/CaseName
reason: - **17.1-CR4. `EvidencePacketSource.AnnotationsCount/CaseId/CaseName` not rendered in Source Citation Stack** (`MemoriesSourceCitationStack.razor`). Rationale: deemed not load-bearing for AC3 inspection workflow; revisit when annotations or cross-case visibility surfaces are designed.
status: done 2026-11-25
archived: 2026-11-29
resolution: Citations display localized case identifiers, case names and annotation counts from authorized packets. Component tests verify optional fields, safe text, case mismatch and restrictive scopes.

### DW-462: 17.1-CR5. `EvidencePacketResultSummary.TotalCount/ReturnedCount/HasIndexedMemoryUnits` not surfaced

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: EvidencePacketResultSummary.TotalCount/ReturnedCount/HasIndexedMemoryUnits
reason: - **17.1-CR5. `EvidencePacketResultSummary.TotalCount/ReturnedCount/HasIndexedMemoryUnits` not surfaced** (`MemoriesEvidenceCockpit.razor:20-31`). Rationale: distinguishes empty-tenant from empty-result, but not strictly required by AC1; adds value when an Empty fixture lands.
status: done 2026-11-25
archived: 2026-11-29
resolution: The authorized result section distinguishes returned and reported match counts, missing retrieval counts, and the three indexed-memory states. Component tests verify large counts, degraded diagnostics and authorization suppression.

### DW-463: 17.1-CR6. `EvidencePacketEvidence.Degraded` / `AllEnabledAxesUnavailable` flags not fed into Trust Strip

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR6. `EvidencePacketEvidence.Degraded` / `AllEnabledAxesUnavailable` flags not fed into Trust Strip** (`MemoriesTrustStrip.razor`). Rationale: overlapping signal with `State`; defer until the precedence ladder is implemented and these flags can layer cleanly.
status: done 2026-11-25
archived: 2026-11-29
resolution: The trust-strip health badge applies authorization and isolation before either backend degradation flag, then uses the packet state. Component tests verify both flags, scope precedence and the ordinary complete state.

### DW-464: 17.1-CR7. Task 6 accessibility checkboxes marked `[x]` despite no automated forced-colors / focus-return / touch-target / no-text-overlap check

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: _bmad-output/implementation-artifacts/17-1-evidence-cockpit-and-trust-components.md:90-95
reason: - **17.1-CR7. Task 6 accessibility checkboxes marked `[x]` despite no automated forced-colors / focus-return / touch-target / no-text-overlap check** (`_bmad-output/implementation-artifacts/17-1-evidence-cockpit-and-trust-components.md:90-95`). Rationale: Completion Notes correctly call out Playwright/axe deferred because no runnable web host was added in this RCL-only slice; refile a hardening story when a host (e.g., 17.5) lands.
status: done 2026-11-25
archived: 2026-11-29
resolution: Story 17.1 now identifies the component checks it ran and links the later Story 17.7 Chromium specimen evidence. Outstanding product-route and assistive-technology validation stays tracked in DW-482.

### DW-469: 17.1-CR12. Source citation order test asserts `data-source-rank` attribute values rather than DOM iteration order

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR12. Source citation order test asserts `data-source-rank` attribute values rather than DOM iteration order** (`EvidenceCockpitTests.cs:104-106`). Rationale: acceptable proxy with the current rank-stable contract; tighten when contract permits rank duplication or absent ranks.
status: done 2026-11-25
archived: 2026-11-29
resolution: The bUnit test reverses the source identities, uses nonconsecutive ranks, and checks the rendered citation text in DOM order alongside the order-basis message.

### DW-470: 17.1-CR13. `SourceCountLabel` does not handle negative or `int.MaxValue` counts

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR13. `SourceCountLabel` does not handle negative or `int.MaxValue` counts** (`EvidenceDisplay.cs:14-15`). Rationale: contract precludes negative counts; defensive-only.
status: done 2026-11-25
archived: 2026-11-29
resolution: Both source count formatters use the unavailable label for negative or unavailable counts and display the full int.MaxValue value. Boundary tests cover both overloads and both locale catalogs.

### DW-477: ID: 17.1-CR2

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesScopeHeader.razor`; `src/Hexalith.Memories.Web/Components/Evidence/EvidencePacketViewMapping.cs
reason: - ID: 17.1-CR2 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesScopeHeader.razor`; `src/Hexalith.Memories.Web/Components/Evidence/EvidencePacketViewMapping.cs` - Re-open trigger: before the web surface claims to render the full Evidence Packet scope contract or adds a permissions-context chip/detail surface. - Rationale: `permissionsContext` placement is a UX information-architecture decision. It should be implemented with the other metadata surfacing work so scope, permission, and isolation signals stay coherent.
status: done 2026-11-25
archived: 2026-11-29
resolution: Duplicate of DW-459. Covered by the scope header, field mapping and localization tests.

### DW-479: ID: 17.1-CR4

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor
reason: - ID: 17.1-CR4 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor` - Re-open trigger: when annotations, cross-case source visibility, or case-name inspection becomes part of a selected web workflow. - Rationale: Source annotation and case metadata are valuable only when their placement is designed with trust marks and cross-case visibility; keep them in the metadata surfacing story rather than broadening Story 25.7.
status: done 2026-11-25
archived: 2026-11-29
resolution: Duplicate of DW-461. Covered by the source citation metadata and scope tests.

### DW-480: ID: 17.1-CR5

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor
reason: - ID: 17.1-CR5 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor` - Re-open trigger: before the web surface ships an empty-tenant, empty-result, or indexed-memory-unit distinction to users. - Rationale: Result-summary counts affect user interpretation of empty and partial states. They belong with the metadata surfacing story so empty-result language, counts, and indexed-unit signals are tested together.
status: done 2026-11-25
archived: 2026-11-29
resolution: Duplicate of DW-462. Covered by the cockpit result metadata and authorization tests.

### DW-481: ID: 17.1-CR6

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesTrustStrip.razor
reason: - ID: 17.1-CR6 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesTrustStrip.razor` - Re-open trigger: before the Trust Strip adds a precedence ladder for `Degraded` or `AllEnabledAxesUnavailable`, or any new surface claims all-axis availability status. - Rationale: These flags overlap with `State` and recovery semantics. They should be layered only after UX approves precedence and display rules.
status: done 2026-11-25
archived: 2026-11-29
resolution: Duplicate of DW-463. Covered by the trust-strip health and precedence tests.

### DW-483: ID: 17.1-CR8

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Command Surface Scope and Redaction Safety); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor
reason: - ID: 17.1-CR8 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Command Surface Scope and Redaction Safety); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor` - Re-open trigger: before an Inspect Source command/button is reintroduced or wired to command-palette activation. - Rationale: The dead-button removal closed the immediate path, but command wiring can reintroduce rank-label leakage. Keep the fix coupled to the command-surface story.
status: done 2026-11-25
archived: 2026-11-29
resolution: Inspect Source resolves the selected row to its scoped memory-unit ID and suppresses invalid targets and rank labels. All 13 command surface tests passed.

### DW-484: ID: 17.1-CR9

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Command Surface Scope and Redaction Safety); `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs
reason: - ID: 17.1-CR9 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Command Surface Scope and Redaction Safety); `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs` - Re-open trigger: before copy, export, or MCP-inspect commands are exposed from the web cockpit or command palette. - Rationale: Redaction parity tests are vacuous until the relevant command primitives exist. They become mandatory acceptance evidence for the command-surface story.
status: done 2026-11-25
archived: 2026-11-29
resolution: Authorization omissions suppress evidence in the Agent Packet preview and copy payload and disable export and MCP inspection callbacks. All 21 focused command and lens tests passed.

### DW-485: ID: 17.1-CR10

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 17.7 Runnable Web Specimen and Browser/AT Accessibility Gap Closure); `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs
reason: - ID: 17.1-CR10 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 17.7 Runnable Web Specimen and Browser/AT Accessibility Gap Closure); `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs` - Re-open trigger: when a runnable host/specimen app exists or web actions introduce real loading-to-complete, complete-to-degraded, or recovery transition paths. - Rationale: Transition-state accessibility is meaningful only when state changes happen in a running interaction surface; current isolated fixture rendering does not exercise those paths.
status: done 2026-11-25
archived: 2026-11-29
resolution: The interactive Chromium specimen now verifies keyboard-driven loading, completion, degradation and recovery, including the status live region and the recovery callback.

### DW-487: ID: 17.1-CR12

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs
reason: - ID: 17.1-CR12 - Status: accepted - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitTests.cs` - Re-open trigger: the Evidence Packet source-ranking contract allows duplicate ranks, absent ranks, or a separate user-visible order that can diverge from `data-source-rank`. - Rationale: The current rank-stable contract makes the attribute assertion an adequate proxy. Tightening to DOM-iteration assertions is defensive polish until the ordering contract changes.
status: done 2026-11-25
archived: 2026-11-29
resolution: Duplicate of DW-469. The packet-order test now verifies the sequence of visible source identities.

### DW-488: ID: 17.1-CR13

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: src/Hexalith.Memories.Web/Components/Evidence/EvidenceDisplay.cs
reason: - ID: 17.1-CR13 - Status: accepted - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `src/Hexalith.Memories.Web/Components/Evidence/EvidenceDisplay.cs` - Re-open trigger: source counts become externally supplied, nullable, unbounded, or otherwise no longer contract-controlled non-negative integers. - Rationale: The contract precludes negative source counts. Adding defensive negative or `int.MaxValue` labels now would spend scope on an unreachable state.
status: done 2026-11-25
archived: 2026-11-29
resolution: Duplicate of DW-470. The shared source count formatter now handles invalid and maximum integer counts.

### DW-494: Non-cockpit grid and lens callers still consume locale-insensitive `EvidenceDisplay` overloads.

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-7-evidence-cockpit-ux-conformance.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-7-evidence-cockpit-ux-conformance.md` summary: Non-cockpit grid and lens callers still consume locale-insensitive `EvidenceDisplay` overloads. evidence: The reviewed cockpit and its Evidence child components use localized overloads, but `Components/Grid` and `Components/Lenses` retain pre-existing calls to the invariant enum, timestamp, freshness, and score formatters; localizing those mapper-driven surfaces requires a separate cross-RCL design rather than widening Story 25.7.
status: done 2026-11-25
archived: 2026-11-29
resolution: Grid and lens components now use the evidence localizer for score, timestamp, freshness, and enum presentation. French rendering tests and all 551 Web.Tests passed.

### DW-508: `HasIndexedMemoryUnits` captured but never consulted

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-06-30)"), 2026-09-01
location: src/Hexalith.Memories.Contracts/V1/EvidencePacketMapper.cs:61
reason: - **`HasIndexedMemoryUnits` captured but never consulted** [src/Hexalith.Memories.Contracts/V1/EvidencePacketMapper.cs:61] — true-empty (no index for the tenant) is not distinguished from query-empty; both yield `state: empty` + `broadenScope`, which is misleading for an unindexed tenant. Needs a recovery/state design choice (e.g. an "ingest first" recovery when `HasIndexedMemoryUnits==false`).
status: done 2026-11-25
archived: 2026-11-29
resolution: Authorized empty search with no indexed units now gives ingest-first retry guidance. All 50 mapper tests passed, and a real tenant moved from an empty index to a persisted, searchable unit through the URL ingestion workflow.
decision: 2026-09-06 Build ingest-first proof — Create an unindexed tenant through ingestion and prove its first index.
decision: 2026-09-06 Build ingest-first proof — Create an unindexed tenant through ingestion and prove its first index.

### DW-509: `state: empty` emitted when `returnedCount==0` but `totalCount>0` and nothing omitted

origin: migrated from legacy ledger ("Deferred from: code review of story-2.7-evidence-packet-contract-mapping (2026-06-30)"), 2026-09-01
location: src/Hexalith.Memories.Contracts/V1/EvidencePacketMapper.cs:224
reason: - **`state: empty` emitted when `returnedCount==0` but `totalCount>0` and nothing omitted** [src/Hexalith.Memories.Contracts/V1/EvidencePacketMapper.cs:224] — the `returnedCount==0` short-circuit ignores `totalCount`, producing a self-contradictory empty packet. Low likelihood (requires upstream to report a contradictory result).
status: done 2026-11-24
archived: 2026-11-29
resolution: A healthy zero-row page with a positive total now maps to partial with preserved counts and retry guidance. SearchPackets_ReportEmptyPageWithMatchesAsPartial covers both mappers. See spec-ten-deferred-evidence-packet-mapping.md.

### DW-517: 24.2-RV1: One tenant's enrichment exception fails the entire `GET /api/tenants` page. `TenantEndpointHandlers.cs:73` — `Task.WhenAll` rethrows the first fault and discards all other already-computed summaries, so there is no per-tenant isolation. Mitigated because `BuildTenantSummaryCoreAsync` catches embedding-config exceptions and `TenantMetricsService` is designed not to throw (returns null/degraded); triggering it needs an unexpected exception such as `ObjectDisposedException` on multiplexer teardown. Re-open trigger: any change that lets `BuildTenantSummaryCoreAsync` throw for a single tenant, or a report of `GET /api/tenants` returning 500 in a multi-tenant deployment.

origin: migrated from legacy ledger ("Deferred from: code review of 24-2-read-path-caching-and-tenant-list-bounding (2026-07-05)"), 2026-09-01
location: n/a
reason: - **24.2-RV1 — One tenant's enrichment exception fails the entire `GET /api/tenants` page.** `TenantEndpointHandlers.cs:73` — `Task.WhenAll` rethrows the first fault and discards all other already-computed summaries, so there is no per-tenant isolation. Mitigated because `BuildTenantSummaryCoreAsync` catches embedding-config exceptions and `TenantMetricsService` is designed not to throw (returns null/degraded); triggering it needs an unexpected exception such as `ObjectDisposedException` on multiplexer teardown. Re-open trigger: any change that lets `BuildTenantSummaryCoreAsync` throw for a single tenant, or a report of `GET /api/tenants` returning 500 in a multi-tenant deployment.
status: done 2026-11-25
archived: 2026-11-29
resolution: An unexpected tenant enrichment failure returns an identity-only summary with unknown metrics while healthy tenant metrics remain in order. The paging and tenant configuration checks passed.

### DW-518: 24.2-RV2: Degraded/null metric snapshots are cached for the full summary TTL. `TenantEndpointHandlers.cs:82` + `TenantSummaryCache.cs:49` — a summary composed during a transient backend outage (null counts / Unknown / Degraded health) is cached wholesale for the full summary TTL (default 15s), so the degraded view persists after backend recovery. AC6 letter is met (nulls preserved, not false zeros); bounded by the short default TTL. Re-open trigger: summary TTL raised toward its 120s clamp, or operators reporting stale degraded tenant health after a backend recovers.

origin: migrated from legacy ledger ("Deferred from: code review of 24-2-read-path-caching-and-tenant-list-bounding (2026-07-05)"), 2026-09-01
location: n/a
reason: - **24.2-RV2 — Degraded/null metric snapshots are cached for the full summary TTL.** `TenantEndpointHandlers.cs:82` + `TenantSummaryCache.cs:49` — a summary composed during a transient backend outage (null counts / Unknown / Degraded health) is cached wholesale for the full summary TTL (default 15s), so the degraded view persists after backend recovery. AC6 letter is met (nulls preserved, not false zeros); bounded by the short default TTL. Re-open trigger: summary TTL raised toward its 120s clamp, or operators reporting stale degraded tenant health after a backend recovers.
status: done 2026-11-25
archived: 2026-11-29
resolution: Transiently incomplete summaries are returned without caching. Available empty or missing indexes remain cacheable, and a tenant refresh preserves the neighboring cache entry. All 41 metric, enrichment and cache tests passed.

### DW-519: Tune explicit histogram bucket boundaries for the search-duration and natural-language-description latency instruments so the committed p95 dashboard panels are accurate at seconds scale.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-4-metric-naming-and-committed-dashboards (2026-07-05)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-4-metric-naming-and-committed-dashboards.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-4-metric-naming-and-committed-dashboards.md` summary: Tune explicit histogram bucket boundaries for the search-duration and natural-language-description latency instruments so the committed p95 dashboard panels are accurate at seconds scale. evidence: Neither `memories.search.duration` nor `memories.natural.language.description.duration` configures bucket boundaries (no `AddView` in the metrics pipeline), so both use the SDK default buckets (...1000, 2500, 5000, 7500, 10000 ms). Natural-language description latency is documented at ~1-3s p95, so `histogram_quantile(0.95, ...)` over those coarse buckets can misreport a true 2.6s p95 by seconds. Pre-existing emission config surfaced by the new p95 panels; Story 24.4's "Never" boundary forbids changing emission behavior, so bucket tuning is separate work.
status: done 2026-11-25
archived: 2026-11-29
resolution: The OpenTelemetry pipeline exports explicit millisecond buckets for search and natural-language description latency, with 250 ms steps in the 1–3 second range. Runtime exporter tests cover both instruments.

### DW-520: Decide whether historical BMAD implementation-artifact records (stories 9.2/9.3/20.5) should be forward-referenced or updated so they stop citing pre-rename metric names.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-4-metric-naming-and-committed-dashboards (2026-07-05)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-4-metric-naming-and-committed-dashboards.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-4-metric-naming-and-committed-dashboards.md` summary: Decide whether historical BMAD implementation-artifact records (stories 9.2/9.3/20.5) should be forward-referenced or updated so they stop citing pre-rename metric names. evidence: Story 24.4 renamed instruments (e.g. `memories_conversation_cache_hit_total` -> `memories.conversation.cache.hits`, `memories.rate_limit.rejections` -> `memories.rate.limit.rejections`), but `_bmad-output/implementation-artifacts/9-2-*.md`, `20-5-*.md`, and `7-5-*.md` still name the old instruments. These are point-in-time story records outside the spec's "source, tests, or docs" scope, so whether to rewrite history or add forward-reference notes is a judgment call the orchestrator owns.
status: done 2026-11-25
archived: 2026-11-29
resolution: Dated links in Stories 7.5, 9.2, 9.3 and 20.5 point to the current telemetry catalog and preserve the original evidence.
decision: 2026-09-01 Add forward references — Add concise dated pointers to current architecture without rewriting historical assertions.
decision: 2026-09-01 Add forward references — Add concise dated pointers to current architecture without rewriting historical assertions.

### DW-522: Case activity legacy `failedCount` one-time backfill is pre-empted by the write-path `HashIncrement`, so a legacy case whose first post-24.5 event is `IngestionFailed` permanently undercounts its pre-existing stream failures.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-5-hot-path-write-amplification-cleanup (2026-07-06)"), 2026-09-01
location: src/Hexalith.Memories.Server/Cases/CaseActivityService.cs
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-5-hot-path-write-amplification-cleanup.md` summary: Case activity legacy `failedCount` one-time backfill is pre-empted by the write-path `HashIncrement`, so a legacy case whose first post-24.5 event is `IngestionFailed` permanently undercounts its pre-existing stream failures. evidence: `GetFailedCountAsync` (src/Hexalith.Memories.Server/Cases/CaseActivityService.cs:141-147) backfills from the stream only when the `failedCount` summary field is absent, but `UpdateSummaryAsync` (:260-265) calls `HashIncrementAsync(failedCount)` on every `IngestionFailed`, creating the field at 1. A legacy case (no summary hash yet) whose first post-deploy event is a failure therefore reports `1` forever and never reconciles the older stream failures. A naive backfill-then-increment would double-count the just-appended event, so the fix needs an explicit "summary initialized" marker or a backfill-before-append restructuring. Related: `BackfillSummaryFromStreamAsync` (:185-232) also undercounts when a case exceeded `StreamMaxLength` and older failed entries were trimmed. - ID: 24.5-CASE-ACTIVITY-BACKFILL-PREEMPTED - Status: open - Source story: 24-5-hot-path-write-amplification-cleanup - Target artifact: `src/Hexalith.Memories.Server/Cases/CaseActivityService.cs` - Evidence: `GetFailedCountAsync` only backfills while the `failedCount` field is absent, but `UpdateSummaryAsync` creates that field with `HashIncrementAsync` on the first post-deploy failure; legacy stream failures can therefore remain unreconciled. - Re-open trigger: an operator or dashboard reports a case `failedCount` lower than the observed `IngestionFailed` events, or the summary/stream reconciliation is redesigned.
status: done 2026-11-25
archived: 2026-11-29
resolution: Reconciles the retained case activity stream before the first failure append. An optimistic summary transaction repairs missing, malformed, or undercounted fields while preserving larger lifetime counts. Redis tests cover concurrent readers and failure writers.

### DW-524: NL retry legacy-tenant discovery runs only when the new tenant-set is entirely empty, so pre-24.5 legacy tenant queues are never surfaced once any new enqueue populates the set.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-5-hot-path-write-amplification-cleanup (2026-07-06)"), 2026-09-01
location: src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-5-hot-path-write-amplification-cleanup.md` summary: NL retry legacy-tenant discovery runs only when the new tenant-set is entirely empty, so pre-24.5 legacy tenant queues are never surfaced once any new enqueue populates the set. evidence: `ListTenantsWithBacklogAsync` (src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs:259-268) calls `ListLegacyTenantsWithBacklogAsync` only inside `if (tenantIds.Length == 0)`. During a 24.5 rollout, the first new failure for any tenant populates `nl-embedding-retry-tenants`, after which legacy tenants (queues with no tenant-set entry) are never discovered and their retries stall until each receives a fresh failure. Running the legacy KEYS scan unconditionally each poll is barred by the story's "no key scans on hot paths" boundary, so the fix needs a one-time startup migration sweep. - ID: 24.5-NL-RETRY-LEGACY-TENANT-DISCOVERY - Status: open - Source story: 24-5-hot-path-write-amplification-cleanup - Target artifact: `src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs` - Evidence: `ListTenantsWithBacklogAsync` calls the legacy tenant discovery path only when the new tenant set is empty, so any new enqueue can hide existing legacy queues until each legacy tenant receives fresh work. - Re-open trigger: legacy NL retry work remains unprocessed after a 24.5 deployment that also enqueued new failures.
status: done 2026-11-25
archived: 2026-11-29
resolution: The first backlog poll reconciles legacy queues even when the tenant index is populated. Redis registers only nonempty unfenced queues, and indexed queues stay available after a failed discovery attempt.

### DW-525: NL retry `CompleteAsync`/`IncrementAttemptsAsync` skip their optimistic condition when the current payload-hash field is null (legacy JSON member or already-deleted), so an unconditional remove can silently clobber a concurrent fresh re-enqueue for the same memory unit.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-5-hot-path-write-amplification-cleanup (2026-07-06)"), 2026-09-01
location: src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-5-hot-path-write-amplification-cleanup.md` summary: NL retry `CompleteAsync`/`IncrementAttemptsAsync` skip their optimistic condition when the current payload-hash field is null (legacy JSON member or already-deleted), so an unconditional remove can silently clobber a concurrent fresh re-enqueue for the same memory unit. evidence: In `CompleteAsync` (src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs:123-136) and `IncrementAttemptsAsync` (:168-176) the `Condition.HashEqual` guard is added only when `currentPayload.HasValue`; when it is null the transaction commits unconditionally and `SortedSetRemove(memoryUnitId)` + `HashDelete` run, so a fresh enqueue that wrote a payload + member for the same `MemoryUnitId` between the null `HashGet` and the transaction is deleted and the new failure is lost. Adding a `Condition.HashNotExists(payloadKey, memoryUnitId)` on the null branch would abort the transaction if a fresh payload appeared while still removing genuine legacy members; needs a regression test proving the concurrent-enqueue case. - ID: 24.5-NL-RETRY-NULL-PAYLOAD-CLOBBER - Status: open - Source story: 24-5-hot-path-write-amplification-cleanup - Target artifact: `src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs` - Evidence: `CompleteAsync` and `IncrementAttemptsAsync` add the optimistic `HashEqual` condition only when the current payload exists; the null-payload branch can remove a concurrently re-enqueued payload/member for the same memory unit. - Re-open trigger: a freshly enqueued NL retry disappears during legacy-format migration, or the null-payload transaction path is hardened.
status: done 2026-11-25
archived: 2026-11-29
resolution: Complete, requeue and dead-letter compare the originally observed retry hash presence and bytes inside the mutation. Redis regression tests cover byte-identical concurrent enqueues and successful legacy mutations.

### DW-527: The replay-safety in-flight registry marks itself initialized on the first `TrackAsync` against shared Redis, so a multi-replica rolling upgrade can disable the one-time enumeration fallback for a sibling replica that still has untracked pre-24.5 in-flight workflows.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-5-hot-path-write-amplification-cleanup (2026-07-06)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/RedisIngestionWorkflowInFlightRegistry.cs
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-5-hot-path-write-amplification-cleanup.md` summary: The replay-safety in-flight registry marks itself initialized on the first `TrackAsync` against shared Redis, so a multi-replica rolling upgrade can disable the one-time enumeration fallback for a sibling replica that still has untracked pre-24.5 in-flight workflows. evidence: `TrackAsync` (src/Hexalith.Memories.Server/Ingestion/RedisIngestionWorkflowInFlightRegistry.cs:45) unconditionally sets `InitializedKey`, and `WorkflowReplaySafetyHostedService.TryCountInFlightAsync` (src/Hexalith.Memories.Server/Hosting/WorkflowReplaySafetyHostedService.cs:122-132) runs the enumeration fallback only while the registry is empty AND uninitialized. In a rolling upgrade sharing one Redis, if the first upgraded replica proceeds past the 5-minute drain timeout (`event 9172`, already a Critical degraded state) with old pre-24.5 workflows still active and then schedules new work, `TrackAsync` sets the marker; a sibling replica starting afterward sees `IsInitialized=true`, skips enumeration, checks only tracked ids, and never observes the still-active untracked old workflows — the version-mismatch replay the gate exists to prevent. Marking initialized only after a confirmed zero-drain (not on track), or a rollout-scoped initialization signal, would close it. - ID: 24.5-REPLAY-GATE-ROLLOUT-MARKER - Status: open - Source story: 24-5-hot-path-write-amplification-cleanup - Target artifact: `src/Hexalith.Memories.Server/Ingestion/RedisIngestionWorkflowInFlightRegistry.cs` - Evidence: `TrackAsync` sets the shared initialized marker before the startup gate has proven a zero-drain state, so another replica can skip enumeration fallback during a rolling upgrade. - Re-open trigger: a multi-replica rollout replays a pre-registry in-flight ingestion workflow after another replica passed the gate.
status: done 2026-11-25
archived: 2026-11-29
resolution: The new Redis marker records only a complete zero-drain check. Tracking no longer initializes the registry, and terminal tracked entries cannot prevent legacy enumeration. Tests cover the obsolete key and two replicas sharing the drain confirmation.

### DW-528: Ingestion endpoints dereference null JSON request bodies while setting telemetry before reaching the existing structured validation response.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-25-1-program-cs-decomposition (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md` summary: Ingestion endpoints dereference null JSON request bodies while setting telemetry before reaching the existing structured validation response. evidence: The review traced `POST /api/ingest`, `/api/ingest/url`, and `/api/ingest/directory`; each path reads `input.TenantId` or `request.TenantId` before the existing `Validate*Request` helper can return `INVALID_INPUT`. This behavior existed in the original inline `Program.cs` handlers and was preserved by the decomposition.
status: done 2026-11-26
archived: 2026-11-29
resolution: File, URL, and directory ingestion return an audited INVALID_INPUT for omitted or JSON-null bodies before accessing tenant storage or scheduling.

### DW-529: Search source-type validation accepts numeric enum values that do not correspond to defined `SourceType` members.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-25-1-program-cs-decomposition (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md` summary: Search source-type validation accepts numeric enum values that do not correspond to defined `SourceType` members. evidence: The review traced `/api/search` validation and found `Enum.TryParse<SourceType>(sourceType, ignoreCase: true, out _)` without `Enum.IsDefined`; numeric values can parse and flow into search filters. This behavior existed before endpoint extraction and is outside the mechanical decomposition scope.
status: done 2026-11-24
archived: 2026-11-29
resolution: The endpoint rejects undefined enum values and comma lists with INVALID_SOURCE_TYPE before case lookup or retrieval. Endpoint tests cover rejected inputs and canonicalized defined values. See spec-ten-deferred-search-response-reliability.md.

### DW-531: Edge-confidence promotion does not reject undefined `EdgeType` enum values after deserialization.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-25-1-program-cs-decomposition (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md` summary: Edge-confidence promotion does not reject undefined `EdgeType` enum values after deserialization. evidence: The review traced `/api/tenants/{tenantId}/edges/confidence`; the payload is deserialized into `ConfidencePromotionRequest` and field presence is validated, but `Enum.IsDefined(request.EdgeType)` is not checked before the graph update. This behavior existed before endpoint extraction.
status: done 2026-11-26
archived: 2026-11-29
resolution: Edge confidence promotion rejects undefined and combined edge types before graph access, including mixed-case duplicate properties.

### DW-532: Tenant provision/deletion status endpoints do not translate Dapr sidecar outages into structured `DAPR_UNAVAILABLE` responses.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-25-1-program-cs-decomposition (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md` summary: Tenant provision/deletion status endpoints do not translate Dapr sidecar outages into structured `DAPR_UNAVAILABLE` responses. evidence: The review traced `GET /api/tenants/{tenantId}/provision-status/{instanceId}` and `GET /api/tenants/{tenantId}/deletion-status/{instanceId}`; `GetWorkflowStateAsync` exceptions flow to the generic unhandled-exception path. This behavior existed before endpoint extraction.
status: done 2026-11-26
archived: 2026-11-29
resolution: Provisioning and deletion status reads return DAPR_UNAVAILABLE for sidecar unavailability and timeouts. Status routes keep deletion inbox retries and reject workflow IDs issued for neighboring tenants.

### DW-533: Tenant deletion Dapr-unavailable rollback catches only `InvalidOperationException`, so other rollback failures can replace the intended 503 response.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-25-1-program-cs-decomposition (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md` summary: Tenant deletion Dapr-unavailable rollback catches only `InvalidOperationException`, so other rollback failures can replace the intended 503 response. evidence: The review traced the Dapr-unavailable branch in `DELETE /api/tenants/{tenantId}`; rollback errors other than `InvalidOperationException` are not swallowed or logged. This behavior existed before endpoint extraction and can leave a tenant in deleting state while returning an unexpected 500.
status: done 2026-11-26
archived: 2026-11-29
resolution: Deletion preserves the structured 503 when rollback fails and logs a sanitized diagnostic. The registry’s ownership check prevents stale rollback, and a lost gRPC response preserves the claim.

### DW-534: Large extracted endpoint and service-registration files remain candidates for further focused decomposition.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-25-1-program-cs-decomposition (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-1-program-cs-decomposition.md` summary: Large extracted endpoint and service-registration files remain candidates for further focused decomposition. evidence: The review noted that behavior was moved into per-resource files, but `SearchEndpoints`, `CasesEndpoints`, `TenantLifecycleEndpoints`, and `MemoriesServerServiceCollectionExtensions` remain large. Story 25.1 intentionally stopped at per-resource mechanical extraction to preserve behavior; finer-grained slices should be a follow-up once the route surface is stable.
status: done 2026-11-26
archived: 2026-11-29
resolution: Case membership, tenant diagnostics, search result enrichment, and workflow registration are now separate units. Runtime tests verify the moved route templates, verbs, and authorization metadata.

### DW-535: The existing benchmark comparator happy-state progress indicator needs source-owned browser accessibility remediation before that state can be claimed axe-clean.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md` summary: The existing benchmark comparator happy-state progress indicator needs source-owned browser accessibility remediation before that state can be claimed axe-clean. evidence: The Story 17.7 Playwright axe lane initially exposed an `aria-prohibited-attr` issue on the benchmark comparator progress indicator when rendered with the happy packet fixture. Story 17.7 source ownership is specimen/test-only, so the browser specimen uses the existing empty-state fixture and keeps the happy-state remediation deferred.
status: done 2026-11-26
archived: 2026-11-29
resolution: The populated comparator exposes the exact score as text and hides the redundant Fluent bar from assistive technology. The Chromium fixture renders scored axes and passes its axe scan with zero violations and zero incomplete checks.

### DW-538: Generic MCP tool failures direct operators to inspect server logs, but the current tool/executor path does not log the original exception.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto follow-up review of spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-6-mcp-tool-executor.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-6-mcp-tool-executor.md` summary: Generic MCP tool failures direct operators to inspect server logs, but the current tool/executor path does not log the original exception. evidence: `McpErrorMapper.MapGeneric` emits a sanitized suggestion to inspect MCP server logs, while the pre-existing tool catch blocks and the new shared executor map the exception without an `ILogger` emission; adding redacted source-generated diagnostics requires focused logging and telemetry ownership beyond this behavior-preserving refactor.
status: done 2026-11-24
archived: 2026-11-29
resolution: The MCP executor records the tool name, exception type, and HRESULT through source-generated logging. Tests exercise sanitized validation and operation failures and the HTTP timeout mapping. See spec-ten-deferred-search-response-reliability.md.

### DW-539: The trust strip still renders the packet's confidence (evidence strength) and freshness for an unauthorized or unknown-isolation packet, even though the source-count badge is now fail-closed to "sources unavailable"; the residual confidence/freshness badges leak a coarse "strong evidence exists" inference past the authorization wall.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto follow-up review of spec-25-7-evidence-cockpit-ux-conformance (2026-07-11)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-7-evidence-cockpit-ux-conformance.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-7-evidence-cockpit-ux-conformance.md` summary: The trust strip still renders the packet's confidence (evidence strength) and freshness for an unauthorized or unknown-isolation packet, even though the source-count badge is now fail-closed to "sources unavailable"; the residual confidence/freshness badges leak a coarse "strong evidence exists" inference past the authorization wall. evidence: `MemoriesTrustStrip.razor` gates the source-count badge on `Packet.State == Unauthorized || IsRestrictiveScope(Packet.Scope.IsolationStatus)` but gates `ConfidenceLabel`, `FreshnessText`, and `TokenBudgetText` only on `ShowPacketValues` (Packet mode), so a restrictive packet carrying real `EvidenceStrength`/`Freshness` still shows "Confidence: Strong" and the actual freshness while the count is suppressed. The exposure is pre-existing — the trust strip has always rendered confidence/freshness in Packet mode — and was surfaced incidentally because Story 25.7 hardened only the source-count badge. The intent scopes fail-closed suppression to source/axis/graph detail and explicitly forbids introducing new trust semantics, so tightening the trust-summary badges is out of scope for this story and needs a focused fail-closed trust-surface decision.
status: done 2026-11-26
archived: 2026-11-29
decision: 2026-09-06 Suppress all metadata — Suppress all trust metadata for unauthorized callers.
decision: 2026-09-06 Suppress all metadata — Suppress all trust metadata for unauthorized callers.
resolution: The trust strip withholds confidence, freshness, source counts, and token-budget details for unauthorized and unverified packets. Component tests cover each restrictive signal and preserve authorized rendering.

### DW-543: NonDisposingRateLimiter has no disposed-state guard; a host-shutdown ordering race can call a disposed inner limiter and throw ObjectDisposedException on an in-flight request.

origin: migrated from legacy ledger ("Deferred from: code review of spec-25-4-contract-persistence-separation-and-route-versioning (2026-07-12)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-4-contract-persistence-separation-and-route-versioning.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-4-contract-persistence-separation-and-route-versioning.md` summary: NonDisposingRateLimiter has no disposed-state guard; a host-shutdown ordering race can call a disposed inner limiter and throw ObjectDisposedException on an in-flight request. evidence: `src/Hexalith.Memories.Server/RateLimiting/NonDisposingRateLimiter.cs:24` delegates `AcquireAsyncCore`/`AttemptAcquireCore` blindly to `_inner`; `InboundRequestRateLimiter.DisposeAsync` (`src/Hexalith.Memories.Server/RateLimiting/InboundRequestRateLimiter.cs:56`) disposes every shared inner `FixedWindowRateLimiter` while the ASP.NET partitioned limiter may still hold the `NonDisposingRateLimiter` wrappers. Low-impact (shutdown only) and the fix (disposed-state guard or shutdown-ordering) is a design choice, so deferred rather than patched. The wrapper correctly solves the framework idle-eviction disposal it was written for; only the shutdown corner is unguarded.
status: done 2026-11-26
archived: 2026-11-29
decision: 2026-09-06 Add lifecycle guard — Add a shutdown-state guard and concurrency tests.
decision: 2026-09-06 Add lifecycle guard — Add a shutdown-state guard and concurrency tests.
resolution: The host owns and disposes the shared limiter. Shutdown denies queued, existing-partition, and late-partition requests while framework partition eviction leaves the owner usable.

### DW-544: The array element values of `deletedBackends`/`compensatedBackends` changed vocabulary (RediSearch→syntactic, RedisVector→semantic, FalkorDB→graph, RedisDataKeys→state); the JSON keys are pinned but no test pins the workflow-emitted values.

origin: migrated from legacy ledger ("Deferred from: code review of spec-25-4-contract-persistence-separation-and-route-versioning (2026-07-12)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-4-contract-persistence-separation-and-route-versioning.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-4-contract-persistence-separation-and-route-versioning.md` summary: The array element values of `deletedBackends`/`compensatedBackends` changed vocabulary (RediSearch→syntactic, RedisVector→semantic, FalkorDB→graph, RedisDataKeys→state); the JSON keys are pinned but no test pins the workflow-emitted values. evidence: `[JsonPropertyName]` preserves the keys, but `TenantDeletionWorkflow.cs`/`TenantProvisioningWorkflow.cs` now emit axis names in the arrays. `TenantProvisioningResultSerializationTests` uses arbitrary sample values (e.g. `["RediSearch","RedisVector"]`) that no longer reflect production output, so a regression in the emitted vocabulary would not be caught. Intended part of the retrieval-axis migration; deferred as a minor test-pin gap. Any downstream ACL/runbook that string-matches the old element values would break silently — relates to the "release as breaking" decision recorded in the story's Review Findings.
status: done 2026-11-26
archived: 2026-11-29
resolution: Workflow tests serialize the actual deletion and compensation results and pin the ordered values under deletedBackends and compensatedBackends.

### DW-548: [MEDIUM — hardening beyond AC] Redis Stack and FalkorDB containers run as root (only `allowPrivilegeEscalation:false` + `drop:[ALL]` + seccomp; no `runAsNonRoot`/`runAsUser`).

origin: migrated from legacy ledger ("Deferred from: code review of spec-26-1-production-deployment-artifacts (2026-07-12)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md` summary: [MEDIUM — hardening beyond AC] Redis Stack and FalkorDB containers run as root (only `allowPrivilegeEscalation:false` + `drop:[ALL]` + seccomp; no `runAsNonRoot`/`runAsUser`). evidence: `deploy/kubernetes/base/{redis,falkordb}-statefulset.yaml`. AC-1 mandates non-root only for Server/MCP (both UID 1654, satisfied). Making the data stores non-root needs `fsGroup`/PVC-permission handling for `/data`. Re-open trigger: a security-hardening pass on the deployment topology, or a Pod Security Standards enforcement decision.
status: done 2026-11-26
archived: 2026-11-29
resolution: Redis Stack and FalkorDB run as UID/GID 1654 with fsGroup-based PVC access. A disposable kind rollout preserved root-owned AOF data, accepted new writes, and reopened both stores after a second restart.

### DW-550: [LOW — drift seam] The cross-tenant cache-safety guard validates a container-bundled copy of the Conversation component, not the deployed one.

origin: migrated from legacy ledger ("Deferred from: code review of spec-26-1-production-deployment-artifacts (2026-07-12)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md` summary: [LOW — drift seam] The cross-tenant cache-safety guard validates a container-bundled copy of the Conversation component, not the deployed one. evidence: `NaturalLanguageDescriptionOptionsValidator` reads `deploy/dapr/components/conversation-llm.yaml` (baked into the Server image); DAPR loads `deploy/kubernetes/base/dapr/conversation-openai.yaml`. Both `responseCacheTTL: 0s` today and the Production no-TTL branch (event 9165) closes the missing-material hole, but a nonzero TTL set on the deployed component is invisible to the guard. Near-best-achievable (an app cannot read a control-plane component). Re-open trigger: any change to `responseCacheTTL` handling or the component material path.
status: done 2026-11-26
archived: 2026-11-29
resolution: Kubernetes startup reads the applied Dapr Component through a namespaced, resource-bound service account grant. Startup fails closed when the cache setting cannot be resolved. Tests cover live TTL changes, ambiguity, API denial, and the production and qualification renders.

### DW-555: [LOW] Unknown edge `origin` is silently coerced to `Inferred` on restore.

origin: migrated from legacy ledger ("Deferred from: code review of story-26.2 (2026-07-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/26-2-backup-and-restore.md
reason: - source_spec: `_bmad-output/implementation-artifacts/26-2-backup-and-restore.md` summary: [LOW] Unknown edge `origin` is silently coerced to `Inferred` on restore. evidence: `RestoreDataPlaneActivity.RestoreEdgeAsync` (`:232-235`) rewrites an unrecognized/future `origin` to `EdgeOrigin.Inferred` rather than preserving or rejecting it — a fidelity change on an audit field the story claims to round-trip exactly. Only fires on corrupt/foreign export data. Re-open trigger: an export produced by a newer edge-origin schema.
status: done 2026-11-26
archived: 2026-11-29
resolution: Restore skips unsupported edge origins before graph writes, counts them in skippedRecords, and continues restoring valid records. The export contract and restore runbook name the supported origin values.

### DW-556: [LOW] No operation-level idempotency token — concurrent/duplicate import POSTs run duplicate full re-embeds.

origin: migrated from legacy ledger ("Deferred from: code review of story-26.2 (2026-07-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/26-2-backup-and-restore.md
reason: - source_spec: `_bmad-output/implementation-artifacts/26-2-backup-and-restore.md` summary: [LOW] No operation-level idempotency token — concurrent/duplicate import POSTs run duplicate full re-embeds. evidence: `ImportEndpoints.HandleImportAsync` (`:147,164`) mints a fresh GUID instance id per request and unconditionally schedules a new `RestoreWorkflow`. End state converges (HSET overwrite + graph MERGE) so AC5's idempotency clause holds; the impact is doubled embedding-provider cost/load and interleaved writes on a retry/double-submit. Re-open trigger: an operator restore-cost incident, or a decision to reject a second in-flight restore per tenant.
status: done 2026-11-26
archived: 2026-11-29
resolution: Atomically reserve or read the tenant lease, return the existing workflow only after Dapr confirms it, and release staging on pre-scheduling cancellation. API retry and live Redis contention tests cover conflicts and tenant isolation.
decision: 2026-09-06 Build idempotency — Add tenant-scoped idempotency and in-flight suppression.
decision: 2026-09-06 Build idempotency — Add tenant-scoped idempotency and in-flight suppression.

### DW-559: 26.3-PRIVATE-HOST-FIXTURE: accepted. The shared Aspire ingestion fixture sets `Ingestion__UrlFetcher__AllowPrivateHosts=true` before AppHost startup and cannot vary that startup-only option per test.

origin: migrated from legacy ledger ("Story 26.3 Explicit Integration Deferrals (2026-07-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/UrlIngestionIntegrationTests.cs
reason: - **26.3-PRIVATE-HOST-FIXTURE - accepted.** The shared Aspire ingestion fixture sets `Ingestion__UrlFetcher__AllowPrivateHosts=true` before AppHost startup and cannot vary that startup-only option per test. - ID: 26.3-PRIVATE-HOST-FIXTURE - Status: accepted - Source story: 26-3-integration-stub-closure - Target artifact: tests/Hexalith.Memories.IntegrationTests/Ingestion/UrlIngestionIntegrationTests.cs - Re-open trigger: add an isolated `AllowPrivateHosts=false` AppHost fixture variant that proves rejection creates neither workflow nor Redis/DAPR state. - Rationale: The production validation path is unit/API covered, but the current shared topology is intentionally private-host-enabled for scripted loopback ingestion. Owner: integration test maintainer.
status: done 2026-11-26
archived: 2026-11-29
resolution: The isolated Aspire topology disables private hosts. A loopback canary is denied before fetching or scheduling, and Redis, source inventory, and case actor state remain unchanged. The normal fixture retains its positive URL coverage.

### DW-560: 26.3-BULK-REINGEST-HICCUP: accepted. The five-way bulk re-ingestion scenario needs deterministic per-unit missing, claimed, and Redis-write-failure control in one request.

origin: migrated from legacy ledger ("Story 26.3 Explicit Integration Deferrals (2026-07-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryFailureIntegrationTests.cs
reason: - **26.3-BULK-REINGEST-HICCUP - accepted.** The five-way bulk re-ingestion scenario needs deterministic per-unit missing, claimed, and Redis-write-failure control in one request. - ID: 26.3-BULK-REINGEST-HICCUP - Status: accepted - Source story: 26-3-integration-stub-closure - Target artifact: tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryFailureIntegrationTests.cs - Re-open trigger: provide a fixture-scoped claim/hiccup seam that can assign Scheduled, NotFound, Conflicted, and Errored outcomes without process-global mutation. - Rationale: Existing topology controls cannot inject one scoped Redis failure while preserving the four sibling outcomes and shared state store. Owner: ingestion reliability maintainer.
status: done 2026-11-26
archived: 2026-11-29
resolution: The bulk API emits five ordered outcomes under a live scoped Redis fault with two completed retry workflows. Hosted route coverage controls a competing claim and claim write failure. Real Redis rejects a claim write without losing its record, and only one retry wins after repair.

### DW-564: 26.3-SEMANTIC-CAPABILITY-FAULT: accepted. Semantic search shares the single `memories-vectors` Redis Stack resource with syntactic search, DAPR state, actors, workflows, and pub/sub.

origin: migrated from legacy ledger ("Story 26.3 Explicit Integration Deferrals (2026-07-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Search/DegradationIntegrationTests.cs
reason: - **26.3-SEMANTIC-CAPABILITY-FAULT - accepted.** Semantic search shares the single `memories-vectors` Redis Stack resource with syntactic search, DAPR state, actors, workflows, and pub/sub. - ID: 26.3-SEMANTIC-CAPABILITY-FAULT - Status: accepted - Source story: 26-3-integration-stub-closure - Target artifact: tests/Hexalith.Memories.IntegrationTests/Search/DegradationIntegrationTests.cs - Re-open trigger: add a Development-only, request-scoped semantic capability fault that leaves RediSearch and DAPR state available and matches production exception behavior. - Rationale: Stopping `memories-vectors` cannot truthfully represent a semantic-only outage. Owner: search reliability maintainer.
status: done 2026-11-26
archived: 2026-11-29
resolution: A test-owned provider injects one failure for the exact query in the live Aspire topology. Only semantic search degrades, both surviving axes contribute, persisted state is preserved, and healthy control/retry requests recover all axes.

### DW-565: 26.3-ALL-BACKENDS-STATESTORE: accepted. Stopping Redis Stack and FalkorDB also removes workflow, actor, pub/sub, and state-store availability.

origin: migrated from legacy ledger ("Story 26.3 Explicit Integration Deferrals (2026-07-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Search/DegradationIntegrationTests.cs
reason: - **26.3-ALL-BACKENDS-STATESTORE - accepted.** Stopping Redis Stack and FalkorDB also removes workflow, actor, pub/sub, and state-store availability. - ID: 26.3-ALL-BACKENDS-STATESTORE - Status: accepted - Source story: 26-3-integration-stub-closure - Target artifact: tests/Hexalith.Memories.IntegrationTests/Search/DegradationIntegrationTests.cs - Re-open trigger: define and implement the supported API contract for total Redis-backed control-plane collapse, then add bounded recovery assertions against that real dependency graph. - Rationale: The legacy `ALL_BACKENDS_UNAVAILABLE` comment assumes independent retrieval containers that the AppHost does not have. Owner: platform reliability maintainer.
status: done 2026-11-26
archived: 2026-11-29
resolution: Search fails closed with bounded 503 DAPR_UNAVAILABLE and Retry-After when tenant or case state cannot be verified. The nightly test stops both storage backends, verifies refusal, and checks persisted state and all three search scores after recovery.
decision: 2026-09-01 Define fail-closed 503 — Define a bounded unavailable response and recovery contract, then add integration evidence.
decision: 2026-09-01 Define fail-closed 503 — Define a bounded unavailable response and recovery contract, then add integration evidence.

### DW-566: 26.3-SINGLE-AXIS-REDIS-COLLAPSE: accepted. A Redis resource stop is not a syntactic-only outage and can prevent the service from reading authorization, tenant, workflow, and actor state.

origin: migrated from legacy ledger ("Story 26.3 Explicit Integration Deferrals (2026-07-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Search/DegradationIntegrationTests.cs
reason: - **26.3-SINGLE-AXIS-REDIS-COLLAPSE - accepted.** A Redis resource stop is not a syntactic-only outage and can prevent the service from reading authorization, tenant, workflow, and actor state. - ID: 26.3-SINGLE-AXIS-REDIS-COLLAPSE - Status: accepted - Source story: 26-3-integration-stub-closure - Target artifact: tests/Hexalith.Memories.IntegrationTests/Search/DegradationIntegrationTests.cs - Re-open trigger: add a request-scoped RediSearch capability fault or publish a truthful state-store-collapse contract for the single-axis endpoint. - Rationale: A resource stop would overclaim `BACKEND_UNAVAILABLE` syntactic-only semantics. Owner: search reliability maintainer.
status: done 2026-11-26
archived: 2026-11-29
resolution: The nightly single-axis scenario stops shared Redis, observes the explicit control-plane 503 while direct graph reads still succeed, then verifies syntactic retrieval and its original persisted hash after restart.

### DW-567: Distinguish a confirmed missing remote manifest from registry authentication, availability, and malformed-response failures before authorizing a container push.

origin: migrated from legacy ledger ("Story 26.3 Explicit Integration Deferrals (2026-07-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-fix-container-publication-and-rollout-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-fix-container-publication-and-rollout-verification.md` summary: Distinguish a confirmed missing remote manifest from registry authentication, availability, and malformed-response failures before authorizing a container push. evidence: The pre-existing publisher treats every nonzero `docker manifest inspect` exit as tag absence and pushes immediately, so an outage or authorization error can enter the blind retry path.
status: done 2026-11-24
archived: 2026-11-29
resolution: Historical publication requires authenticated HTTP 404 and the structured MANIFEST_UNKNOWN code before copying the exact manifest tag. Local TLS and publisher fixtures distinguish absence from outage, denial and malformed responses. Reopen if an uncertain read can authorize copying. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-568: [MEDIUM] Add representative boundary coverage for the documented 512 MiB / approximately 100K-unit restore contract.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/26-2-backup-and-restore.md
reason: - source_spec: `_bmad-output/implementation-artifacts/26-2-backup-and-restore.md` summary: [MEDIUM] Add representative boundary coverage for the documented 512 MiB / approximately 100K-unit restore contract. evidence: The current fidelity integration restores three small units and `RedisChunkReadStreamTests` reads five mocked bytes; neither observes the endpoint ceiling, real multi-chunk staging, retention renewal, or high-cardinality workflow paging. Re-open trigger: restore-size/staging hardening or the first supported large-tenant recovery rehearsal.
status: done 2026-11-26
archived: 2026-11-29
resolution: Both HTTP import routes pin 512 MiB and map limit rejection to 413. Live Redis verifies byte-exact staging and all key TTLs at the ceiling, cleanup and one-byte-over rejection. Workflow tests cover 1,001 pages, including the 3-ID tail and cleanup ordering.

### DW-569: Distinguish "manifest unknown" from transient errors in remote registry inspect so a transient failure cannot bypass the digest-conflict fail-closed guard before push.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-fix-release-container-push-unauthorized.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-fix-release-container-push-unauthorized.md` summary: Distinguish "manifest unknown" from transient errors in remote registry inspect so a transient failure cannot bypass the digest-conflict fail-closed guard before push. evidence: publish-containers.ps1 treats any nonzero skopeo/docker remote inspect as "tag absent" and proceeds to push; behavior predates this story and was preserved as explicit spec parity, flagged by two independent review layers.
status: done 2026-11-24
archived: 2026-11-29
resolution: The historical immutable-tag guard rejects ambiguous reads and malformed digest objects, and retains matching-tag skip and conflicting-tag refusal. PublishContainersTests covers absent, matching, conflicting and uncertain tags. Reopen if a failed inspect can bypass the digest check and authorize a copy. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-570: Probe skopeo availability in release-preflight so a missing runner binary fails before NuGet publish and tag creation instead of causing a partial release.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-fix-release-container-push-unauthorized.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-fix-release-container-push-unauthorized.md` summary: Probe skopeo availability in release-preflight so a missing runner binary fails before NuGet publish and tag creation instead of causing a partial release. evidence: Container publish now hard-depends on the runner-preinstalled skopeo; the publish-time tooling-missing check fires only after NuGet packages and the release tag exist. The story spec froze "no touching preflight", so this hardening was out of scope.
status: done 2026-11-24
archived: 2026-11-29
resolution: The current release step requires Skopeo availability and version output before destination preflight, NuGet OIDC and tag creation. Executing the step with a failing Skopeo stopped at exit 42. Reopen if the first tooling check moves after a publication side effect. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-571: Make independent-process benchmark reproducibility a permanent fail-closed CI comparison.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-26-benchmark-quality-gate.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-26-benchmark-quality-gate.md` summary: Make independent-process benchmark reproducibility a permanent fail-closed CI comparison. evidence: Story 26.8 retained and compared two independent benchmark processes, but the nightly lane launches one process and its in-process reproducibility check cannot detect process-initialized drift. A future lane should normalize and compare two independently generated result payloads without weakening the existing gate.
status: done 2026-11-26
archived: 2026-11-29
resolution: The nightly benchmark command runs the full quality gate and a fresh benchmark process, compares complete JSON results after removing only runTimestamp, and fails on drift, missing output, or invalid payloads. The live runs matched, and comparator fixtures exercise rejection.

### DW-575: Generalize positive route discovery beyond Program.cs and top-level `Endpoints/*Endpoints.cs` files so nested endpoint files, controllers, and differently named registration files cannot evade the route-surface guard.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-contract-doc-drift-guard-hardening.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-contract-doc-drift-guard-hardening.md` summary: Generalize positive route discovery beyond Program.cs and top-level `Endpoints/*Endpoints.cs` files so nested endpoint files, controllers, and differently named registration files cannot evade the route-surface guard. evidence: Review confirmed the approved hardening preserves the pre-existing route-source scope; a future endpoint outside that scope would not enter the source-derived route count or exact-row tie.
status: done 2026-11-26
archived: 2026-11-29
resolution: The contract uses the real Server EndpointDataSource, including route groups, arbitrary registration files and controllers, to pin each registered application method/template and the exact documentation count. A grouped multi-method fixture verifies the discovery.

### DW-576: Generalize the `/process` negative route scan across every production host and controller source so an unexpected route cannot evade the refutation guard by appearing outside the currently enumerated files.

origin: migrated from legacy ledger ("Deferred from: code review of 26-2-backup-and-restore (2026-07-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-contract-doc-drift-guard-hardening.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-contract-doc-drift-guard-hardening.md` summary: Generalize the `/process` negative route scan across every production host and controller source so an unexpected route cannot evade the refutation guard by appearing outside the currently enumerated files. evidence: Review confirmed the existing negative check reads Server Program/decomposed endpoint sources plus EventIngestionController only; broader production-source discovery predates and exceeds this contract-document hardening change.
status: done 2026-11-26
archived: 2026-11-29
resolution: The guard scans C# and Razor route declarations across production projects, resolves constant composition and aliases, and checks actual native Server endpoints. Dedicated EventStore SDK POST /process remains explicitly documented.

### DW-578: Reconcile raw privacy-sensitive state on the preserved JSON-console and optional OTLP routes with the bounded lifecycle target.

origin: migrated from legacy ledger ("Deferred from: code review of 27-1-access-telemetry-retention-ownership-decision (2026-07-17)"), 2026-09-01
location: _bmad-output/implementation-artifacts/27-1-access-telemetry-retention-ownership-decision.md
reason: - source_spec: `_bmad-output/implementation-artifacts/27-1-access-telemetry-retention-ownership-decision.md` summary: Reconcile raw privacy-sensitive state on the preserved JSON-console and optional OTLP routes with the bounded lifecycle target. evidence: Search and source-URI events can already expose raw query, subject, or source URI values through the existing logging routes. Story 27.1 documents that pre-existing deviation and sanitizes only the accepted Dapr lifecycle path; a later scope decision must choose sanitization before provider fan-out or explicit category exclusion from durable external routes.
status: done 2026-11-26
archived: 2026-11-29
resolution: All access-audit emitters apply the lifecycle request-parameter projection ahead of logger providers. Provider captures prove private query, subject, URI and unit values are excluded, and lifecycle tests verify all operation families including tenant deletion. Console correlation fields follow the existing audit contract.
decision: 2026-09-01 Sanitize before fan-out — Apply the lifecycle sanitizer before every provider and add privacy-negative tests.
decision: 2026-09-01 Sanitize before fan-out — Apply the lifecycle sanitizer before every provider and add privacy-negative tests.

### DW-582: Reconcile the canonical project context's stale Aspire AppHost SDK version with the repository pin.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-retention-verification-operations-runbook-and-a41-close-out (2026-07-18)"), 2026-09-01
location: _bmad-output/implementation-artifacts/27-3-retention-verification-operations-runbook-and-a41-close-out.md
reason: - source_spec: `_bmad-output/implementation-artifacts/27-3-retention-verification-operations-runbook-and-a41-close-out.md` summary: Reconcile the canonical project context's stale Aspire AppHost SDK version with the repository pin. evidence: `_bmad-output/project-context.md` still names `Aspire.AppHost.Sdk/13.3.3`, while `src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` and the reviewed story use the actual `13.4.6` SDK pin. The context drift predates Story 27.3; current source remains authoritative until its owning documentation lane repairs the canonical context.
status: done 2026-11-23
archived: 2026-11-29
resolution: The canonical project context records Aspire AppHost SDK and Aspire.Hosting.Testing 17.0.0 and identifies the Builds Dapr version property. See spec-ten-deferred-verification-references.md.

### DW-583: Sibling helper `ContractDocumentGuard.cs`'s private `NormalizeLineEndings` has the same repeated-CR mishandling bug just fixed in `MarkdownContractDocument.cs`.

origin: migrated from legacy ledger ("Deferred from: code review of spec-run-tests-and-fix-failures (2026-07-18)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md` summary: Sibling helper `ContractDocumentGuard.cs`'s private `NormalizeLineEndings` has the same repeated-CR mishandling bug just fixed in `MarkdownContractDocument.cs`. evidence: `tests/Hexalith.Memories.TestHelpers/Documentation/ContractDocumentGuard.cs:250-251` still uses the old `markdown.Replace("\r\n", "\n", ...).Replace('\r', '\n')` pattern (used by `FindLeakedToolCallMarkup`), which turns a doubled `\r` (e.g. `"\r\r\n"`) into an extra blank line instead of collapsing to one `\n` — the exact defect just fixed in the sibling file. Out of this spec's Code Map scope (which named only `MarkdownContractDocument.cs`); worth the same fix if the `\r\r\n` corruption risk is judged real for this file's consumers too.
status: done 2026-11-26
archived: 2026-11-29
resolution: The document parser and markup guard share one normalizer. Regression coverage confirms repeated CR line endings preserve multiline code spans and the reported line number.

### DW-585: The `[Collection(...)]` convention preventing cross-test pollution of `AccessTelemetryLifecycleMetrics`'s static counter is enforced only by an XML doc comment, not by tooling.

origin: migrated from legacy ledger ("Deferred from: code review of spec-run-tests-and-fix-failures (2026-07-18)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md` summary: The `[Collection(...)]` convention preventing cross-test pollution of `AccessTelemetryLifecycleMetrics`'s static counter is enforced only by an XML doc comment, not by tooling. evidence: `AccessTelemetryLifecycleMetricsTestCollection`'s doc comment states every test class touching the static `Records` counter via `MeterListener` "MUST be annotated" with the collection attribute, but nothing (analyzer or reflection-based guard test) verifies this. A third class added later that records to or listens on the counter without the attribute would silently reintroduce the exact flake this spec fixed, surfacing only as an intermittent CI failure. The same gap pre-exists for `Hexalith.Memories.Server.Tests`'s `TelemetryTestCollection`, suggesting a repo-wide guard test (e.g. reflection over `MeterListener` usages cross-checked against `[Collection]` attributes) would be the durable fix.
status: done 2026-11-27
archived: 2026-11-29
resolution: A Server architecture guard checks both test projects for shared listener and lifecycle instrument use, verifies nonparallel collection definitions, and covers accepted and rejected annotations. Affected tests now use nonparallel collections.

### DW-586: `MinimumDotnetSdkVersion` and its "10.0.302" user-facing message strings are duplicated as separate literals across multiple call sites instead of derived from one source of truth.

origin: migrated from legacy ledger ("Deferred from: code review of spec-run-tests-and-fix-failures (2026-07-18)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md` summary: `MinimumDotnetSdkVersion` and its "10.0.302" user-facing message strings are duplicated as separate literals across multiple call sites instead of derived from one source of truth. evidence: `src/Hexalith.Memories.Cli/Quickstart/PrerequisiteChecks.cs:27`'s `MinimumDotnetSdkVersion` constant and `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs:148`'s `"Install .NET SDK 10.0.302 or newer and retry."` string (plus other CLI message sites) each hardcode the version independently. This is the exact duplication pattern that caused the drift bug this spec fixed (the constant fell behind when messaging was bumped); deriving all user-facing strings from `MinimumDotnetSdkVersion.ToString()` would prevent recurrence, but is a refactor beyond this bugfix spec's scope.
status: done 2026-11-27
archived: 2026-11-29
resolution: Quickstart comparisons, recovery guidance, and the error catalog share one SDK floor. Tests cover missing, failed, empty, and too-old SDK listings plus runtime recovery guidance.

### DW-597: Docs: release-runbook four-image expansion belongs with DW 27.3-CR5; ADR byte-bucket boundary overlap and `edgeTypeCount>16` ambiguity; verify ADR `Story 27.2 C1 mapping` block attribution.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile chunk 2 (2026-07-21)"), 2026-09-01
location: docs/dev/adr-27.1-001-access-telemetry-lifecycle.md
reason: - Docs: release-runbook four-image expansion belongs with DW 27.3-CR5; ADR byte-bucket boundary overlap and `edgeTypeCount>16` ambiguity; verify ADR `Story 27.2 C1 mapping` block attribution. [docs/dev/release-runbook.md; docs/dev/adr-27.1-001-access-telemetry-lifecycle.md] - ID: 27.3-CR21 - Status: open (release-runbook arm transferred to Story 30.1 on 2026-07-26 and reassigned to Story 30.3 on 2026-07-27 by the approved Sprint Change Proposal 2026-07-27, which owns the four-image expansion of `docs/dev/release-runbook.md`; Story 30.5 owns its cutover and rollback sections. The ADR arms remain Story 27.3's) - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 2/3) - Target artifact: docs/dev/adr-27.1-001-access-telemetry-lifecycle.md - Re-open trigger: before Story 27.3 advances to done; the ADR byte-bucket boundary overlap and the `edgeTypeCount>16` clamp-vs-reject ambiguity must be resolved. - Rationale: Two documentation defects in the ADR that no code reads today: adjacent byte-bucket labels overlap at their 64KiB/1MiB/10MiB boundaries, so a value exactly on a boundary has two valid labels, and the behaviour for `edgeTypeCount > 16` is unspecified between clamping and rejecting. The `Story 27.2 C1 mapping` block's attribution also needs confirmation. Owner: ADR owner. Consequence: an implementer reading the ADR can pick either reading; no shipped code depends on the ambiguity yet. The release-runbook arm of this entry transferred to Story 30.1 on 2026-07-26.
status: done 2026-11-27
archived: 2026-11-29
resolution: The ADR links the Story 27.2 mapping decision and specifies byte intervals, sanitizer saturation, and canonical record validation. The release runbook already records the image inventory. Boundary tests exercise the existing V1 mapping.

### DW-599: 27.3-CR8: test-double state store ships in the product container assembly.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-26)"), 2026-09-01
location: src/Hexalith.Memories.AccessTelemetry/Lifecycle/InMemoryAccessTelemetryStateStore.cs
reason: - **27.3-CR8 - test-double state store ships in the product container assembly.** - ID: 27.3-CR8 - Status: open - Source story: 27-3-production-adapter-and-deployment-profile (code review, chunk 3a/3) - Target artifact: src/Hexalith.Memories.AccessTelemetry/Lifecycle/InMemoryAccessTelemetryStateStore.cs - Re-open trigger: when the Story 27.2-origin structural move to a shared test-support project is scheduled. - Rationale: The class documents itself as a test double the runtime host does not register, yet it ships inside a project with `EnableContainer=true` and `ContainerRepository memories-access-telemetry`, reachable only through `InternalsVisibleTo`. A DI misregistration would satisfy `IAccessTelemetryStateStore` with no durability. Moving it to a shared test-support project is a Story 27.2-origin structural change. Owner: AccessTelemetry adapter owner. Consequence: a test double is present in the released image's assembly surface. Partially mitigated 2026-07-26 by dev-story: the adapter now validates `ttlInSeconds`, models the anti-resurrection conflict, prunes drained expiry minutes, and performs the same strong post-delete verification as the Dapr adapter, so a misregistration no longer silently discards expiry - but the structural placement is unchanged. `src/Hexalith.Memories.AccessTelemetry/Lifecycle/InMemoryAccessTelemetryStateStore.cs` documents itself as a deterministic adapter for lifecycle tests that the runtime host does not register, yet it lives in a project with `EnableContainer=true` and `ContainerRepository` `memories-access-telemetry`, reachable only via `InternalsVisibleTo` from the two test assemblies. It is non-durable, non-transactional, and discards `ttlInSeconds`, so a DI misregistration would satisfy `IAccessTelemetryStateStore` with no durability and no expiry. Owner: AccessTelemetry adapter owner. Consequence: a test double is present in the released image's assembly surface. Reopen trigger: move it to a shared test-support project, or add a guard asserting the runtime composition root never registers it. Pre-existing: introduced by Story 27.2, not by this chunk.
status: done 2026-11-27
archived: 2026-11-29
resolution: Moved the in-memory lifecycle store to a non-packable test-support assembly used by both test projects. Tests and a Release publish verify the product assembly and output exclude the test double.

### DW-627: Contributor coverage guidance still describes six projects although the authoritative Docker-free inventory contains seven.

origin: migrated from legacy ledger ("DW 27.3-CR24 - the deferred-work status verifier is wired to nothing"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-30423676094-access-telemetry-coverage-collector.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-30423676094-access-telemetry-coverage-collector.md` summary: Contributor coverage guidance still describes six projects although the authoritative Docker-free inventory contains seven. evidence: The mismatch predates this fix; `tests/README.md` and `CONTRIBUTING.md` omit AccessTelemetry while `tools/test-projects.unit-contract.txt` and `requiredReportProjects` include it.
status: done 2026-11-23
archived: 2026-11-29
resolution: The contributor guide, coverage inventory and required report projects agree on nine projects, including AccessTelemetry. The test README links to both machine-readable sources. See spec-ten-deferred-verification-references.md.

### DW-630: The C6 evidence-row gate can be satisfied by deleting rows rather than proving them. The 2026-07-30 correction moved the C1 umbrella row from `pending` to `complete` and deleted twelve `pending` child-gate rows, clearing thirteen mechanical C6 blockers by record edit alone; the gate now sees one evidence table where the story carried two. Not a defect of this story — the transfer is Administrator-approved and `epics.md` now carries a stronger 25-row table with a consequence-and-reopen-trigger column the deleted table lacked, so the record was moved, not erased. Owner: story-gate tooling. Re-open trigger: when `check-story-review-readiness.py` is next revised, make a `complete` completion state distinguishable from an administrative scope transfer that proved nothing.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-30)"), 2026-09-01
location: n/a
reason: - The C6 evidence-row gate can be satisfied by deleting rows rather than proving them. The 2026-07-30 correction moved the C1 umbrella row from `pending` to `complete` and deleted twelve `pending` child-gate rows, clearing thirteen mechanical C6 blockers by record edit alone; the gate now sees one evidence table where the story carried two. Not a defect of this story — the transfer is Administrator-approved and `epics.md` now carries a stronger 25-row table with a consequence-and-reopen-trigger column the deleted table lacked, so the record was moved, not erased. Owner: story-gate tooling. Re-open trigger: when `check-story-review-readiness.py` is next revised, make a `complete` completion state distinguishable from an administrative scope transfer that proved nothing.
status: done 2026-11-27
archived: 2026-11-29
resolution: The C6 checker retains previously committed checkpoint labels and recognizes an approved transfer as a dated disposition with a destination and accountability. Git-backed regressions cover deletion, renaming, misclassification, and incomplete records.

### DW-631: Reconcile the documented approximately five-minute `integration-fast` budget with observed 15–20 minute executions.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-30655137033-fix-ci-cd-issues.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-30655137033-fix-ci-cd-issues.md` summary: Reconcile the documented approximately five-minute `integration-fast` budget with observed 15–20 minute executions. evidence: The final exact selector passed in 15m38s and earlier unchanged broad runs took 19–20 minutes, while `tests/README.md` still defines this lane as an approximately five-minute budget; the discrepancy predates and is not caused by the OpenBao/MCP stabilization patch.
status: done 2026-11-27
archived: 2026-11-29
resolution: Dated hosted measurements replace the five-minute estimate. The guide distinguishes test-step and job runtime, cites slower historical runs, and confirms the existing 35-minute required job and 30-minute manual job accommodate setup and measured execution.
decision: 2026-09-01 Adopt measured budget — Benchmark current runs and update docs, workflow timeouts, and naming to the measured budget.
decision: 2026-09-01 Adopt measured budget — Benchmark current runs and update docs, workflow timeouts, and naming to the measured budget.

### DW-632: Make the normal story-readiness gate require an executed C0 receipt and reviewer-owned command evidence before accepting review or done.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-27-2-lifecycle-checkpoint-gaps-cr42-cr46.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-27-2-lifecycle-checkpoint-gaps-cr42-cr46.md` summary: Make the normal story-readiness gate require an executed C0 receipt and reviewer-owned command evidence before accepting review or done. evidence: The current readiness gate can accept a story whose C0 remains blocked because it validates declared paths, status vocabulary, sprint-status agreement, and evidence-table row state, but does not mechanically require this receipt row or prove that its recorded commands executed; independent review remains the fail-closed control.
status: done 2026-11-27
archived: 2026-11-29
resolution: The story-readiness checker requires the reviewed current C0 handoff and successful independent clean, build, discovery and canonical run records. CLI tests cover missing, blocked, reopened and invalid evidence.

### DW-634: Refresh historical governance docs that still cite `_bmad/custom/bmad-generate-project-context.toml` after the skill rename.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-30990821240-bmad-customization-fixtures.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-30990821240-bmad-customization-fixtures.md` summary: Refresh historical governance docs that still cite `_bmad/custom/bmad-generate-project-context.toml` after the skill rename. evidence: Cross-tenant carry-forward and related process notes still document the deleted generate custom path and generate-skill verification commands; this fixture fix deleted that path without updating those historical references.
status: done 2026-11-23
archived: 2026-11-29
resolution: The carry-forward spec links the current bmad-project-context override and gives rerun commands for both agent surfaces. See spec-ten-deferred-verification-references.md.

### DW-636: Workflow 2-or-4 Server/MCP evidence gates are only source-text pinned in CiTestInventoryTests, not executed as PowerShell.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-29354084222-fix-ci-cd-issues.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-29354084222-fix-ci-cd-issues.md` summary: Workflow 2-or-4 Server/MCP evidence gates are only source-text pinned in CiTestInventoryTests, not executed as PowerShell. evidence: Verification-gap review showed deleting the hasServer/hasMcp throw while leaving pinned substrings would keep CiTestInventoryTests green.
status: done 2026-11-24
archived: 2026-11-29
resolution: The historical inventory fixture executes the staged PowerShell publisher, asserts the GITHUB_OUTPUT selection for two and four images, and rejects two-row sets missing Server or MCP before any command or output. Reopen if the active recovery gate loses executable negative coverage. Evidence: `_bmad-output/implementation-artifacts/spec-ten-deferred-release-safeguards.md`.

### DW-641: Add a retrospective addendum or reopen note when epic-24 returns to in-progress after epic-24-retrospective is done for Stories 24.6-24.9.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md` summary: Add a retrospective addendum or reopen note when epic-24 returns to in-progress after epic-24-retrospective is done for Stories 24.6-24.9. evidence: sprint-status.yaml reopens epic-24 while leaving epic-24-retrospective done with no addendum covering the residual backlog registration.
status: done 2026-11-23
archived: 2026-11-29
resolution: A dated Epic 24 retrospective addendum documents the residual backlog registration and current sprint state. See spec-ten-deferred-verification-references.md.
decision: 2026-09-01 Append dated addendum — Add a dated correction with links to the governing artifacts and preserve the original record.
decision: 2026-09-01 Append dated addendum — Add a dated correction with links to the governing artifacts and preserve the original record.

### DW-642: Align Story 24.6 accepted-blocker schema so “proof boundary” is required consistently across proposal and registered story/epics text.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md` summary: Align Story 24.6 accepted-blocker schema so “proof boundary” is required consistently across proposal and registered story/epics text. evidence: Registered AC4 requires a proof boundary field while the matching proposal AC omits it.
status: done 2026-11-23
archived: 2026-11-29
resolution: The 2026-08-04 proposal requires a proof boundary. Its V7 check validates the three criteria and the existing Story 24.6 blocker. See spec-ten-deferred-verification-references.md.
decision: 2026-09-01 Require proof boundary — Add the field to the proposal schema, migrate the entry, and guard it in validation.
decision: 2026-09-01 Require proof boundary — Add the field to the proposal schema, migrate the entry, and guard it in validation.

### DW-643: Name the concrete RedisEmbeddingMigrationStoreTests method required by Story 24.8 Cross-Tenant Negative Evidence.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-24-verifier-residual-backlog-2026-08-04.md` summary: Name the concrete RedisEmbeddingMigrationStoreTests method required by Story 24.8 Cross-Tenant Negative Evidence. evidence: Planned Verification commands the migration store tests without a named assertion contract in the evidence table.
status: done 2026-11-23
archived: 2026-11-29
resolution: Story 24.8 names and provides the exact runner command for StagingSemanticWrites_UseCanonicalMarkerlessShapesWithoutLifecycleMutation. See spec-ten-deferred-verification-references.md.
decision: 2026-09-01 Name exact method — Record the exact RedisEmbeddingMigrationStoreTests method and verify the command selects it.
decision: 2026-09-01 Name exact method — Record the exact RedisEmbeddingMigrationStoreTests method and verify the command selects it.

### DW-644: Add a reciprocal pointer from docs/operations/route-surface.md to the new directory-ingestion authoritative contract.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-23-documentation-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-23-documentation-verification.md` summary: Add a reciprocal pointer from docs/operations/route-surface.md to the new directory-ingestion authoritative contract. evidence: Directory guidance links to route-surface as the prior route home, but route-surface is outside this story File Scope and gained no back-link.
status: done 2026-11-23
archived: 2026-11-29
resolution: The REST route contract links to Directory Ingestion Operations for the directory submission and status routes. See spec-ten-deferred-verification-references.md.

### DW-645: Reconcile AccessTelemetry C1 ownership guard text with Story 27.21 C1.15 registration and the frozen Never/test File Scope carve-out.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-epic-23-documentation-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-epic-23-documentation-verification.md` summary: Reconcile AccessTelemetry C1 ownership guard text with Story 27.21 C1.15 registration and the frozen Never/test File Scope carve-out. evidence: This story co-shipped AccessTelemetryRetentionDecisionTests pinning unowned C1 text; later 27.21 registration and planning copies partially supersede that pin without updating the guard.
status: done 2026-11-27
archived: 2026-11-29
resolution: The Security Architecture and its section-scoped test recognize the limited C1.15 and C1.16 owners and the 23 unregistered gates. The frozen Epic 23 scope record was preserved. All 12 AccessTelemetryRetentionDecisionTests passed.
decision: 2026-09-01 Update the guard — Recognize Story 27.21 and C1.15 ownership while preserving the frozen-artifact carve-out.
decision: 2026-09-01 Update the guard — Recognize Story 27.21 and C1.15 ownership while preserving the frozen-artifact carve-out.

### DW-646: OpenBao root/unseal/scoped tokens and KV field values still ride kubectl exec / bao argv during disposable bootstrap.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md` summary: OpenBao root/unseal/scoped tokens and KV field values still ride kubectl exec / bao argv during disposable bootstrap. evidence: Review found BAO_TOKEN= and key=value on process argv; Protect-EvidenceText redacts evidence output but cannot hide argv from node process lists or kubectl audit trails without redesigning away from bao CLI over kubectl exec.
status: done 2026-11-27
archived: 2026-11-29
resolution: The disposable bootstrap sends root and scoped tokens, unseal JSON, KV JSON and policies through kubectl stdin. Executable argv and payload tests cover the transport through the container shell.

### DW-647: Disposable OpenBao namespace objects and unseal material are not retired by OpenBao helper code beyond local work-dir deletion.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md` summary: Disposable OpenBao namespace objects and unseal material are not retired by OpenBao helper code beyond local work-dir deletion. evidence: Review noted only the local TLS/work directory is deleted; cluster-scoped OpenBao Deployment/Secrets/ConfigMaps and unseal keys rely on kind cluster teardown rather than an explicit OpenBao cleanup stage.
status: done 2026-11-27
archived: 2026-11-29
resolution: The verifier deletes its own bootstrap Secrets and OpenBao namespace after capturing diagnostics, including on partial failure and in retained kind clusters. Cleanup tests cover context refusal, partial ownership and retry.

### DW-648: Protect-EvidenceText token regex can redact ordinary s./b./r. substrings in diagnostics.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md` summary: Protect-EvidenceText token regex can redact ordinary s./b./r. substrings in diagnostics. evidence: Blind-hunter noted `\b(?:hvs|hvb|hvr|s|b|r)\.[A-Za-z0-9_-]{16,}\b` is broader than OpenBao/Vault token shapes and can over-redact unrelated diagnostics.
status: done 2026-11-27
archived: 2026-11-29
resolution: Fallback redaction uses the documented token length and token-family alphabets. Executable tests prove diagnostics survive and registered, legacy and Base64URL tokens remain redacted.

### DW-649: Disposable OpenBao container still runs with readOnlyRootFilesystem false despite emptyDir data volume.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md` summary: Disposable OpenBao container still runs with readOnlyRootFilesystem false despite emptyDir data volume. evidence: Edge/hardening review; securityContext is otherwise hardened but root filesystem writability remains a residual disposable-verifier hardening gap.
status: done 2026-11-27
archived: 2026-11-29
resolution: The pinned disposable OpenBao container uses a read-only root and retains its writable emptyDir data volume. The executed manifest test checks both properties.

### DW-650: Full stubbed-kubectl execution suite for OpenBao init/unseal/KV/policy/seed/token paths is not unit-tested beyond source pins and kind e2e.

origin: migrated from legacy ledger ("Deferred from: code review of 27-3-production-adapter-and-deployment-profile (2026-07-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-29804293613-fix-production-deployment-verification.md` summary: Full stubbed-kubectl execution suite for OpenBao init/unseal/KV/policy/seed/token paths is not unit-tested beyond source pins and kind e2e. evidence: Verification-gap review; kind verification exercised the live path, but Confirm/Get-HealthResponse-style stub execution coverage was not added for every OpenBao helper function.
status: done 2026-11-27
archived: 2026-11-29
resolution: Executed the real bootstrap through a native kubectl stub. Two success variants and 16 failure variants verify stage order, scoped policies and credentials, root revocation, retained evidence, and cleanup.

### DW-652: Runbook proof text is duplicated across two operator documents.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: docs/operations/route-surface.md
reason: - **Runbook proof text is duplicated across two operator documents.** - ID: 24.6-CR-W1 - Status: carried-forward - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: docs/operations/route-surface.md - Rationale: Roughly 30 lines of build, port-discovery, and proof-invocation text remain duplicated here and in companion `docs/operations/tenant-onboarding-offboarding.md`. `OperationalRunbookSetTests.GraphIsolationEvidenceBoundary_SeparatesStructuralAndContentProof` asserts that each section contains the required tokens; it does not compare the sections to each other, and the sections are not identical. Extracting shared documentation is outside the bounded proof closure. - Re-open trigger: Either operator document drops a required token, a later change treats the two sections as byte-identical, or the documentation build gains a supported shared-snippet mechanism.
status: done 2026-11-24
archived: 2026-11-29
resolution: The route contract links to the tenant runbook for one canonical graph proof procedure. The runbook guard verifies the link, proof identity, and commands. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-653: Collision fixtures remain in the shared real-backend topology.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **Collision fixtures remain in the shared real-backend topology.** - ID: 24.6-CR-W2 - Status: carried-forward - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: The proof seeds collision nodes, edges, and two provisioned tenants without teardown; unique tenant identifiers prevent cross-test identity conflicts, while shared-topology cleanup is a wider fixture-lifecycle concern. - Re-open trigger: A later test observes these records, integration storage growth becomes material, or the shared fixture adds a safe tenant teardown API.
status: done 2026-11-27
archived: 2026-11-29
resolution: The two graph collision proofs now attempt lifecycle cleanup for both owned tenants even after partial setup or proof failure. Both live proofs verify registry removal and absence of the physical graph and Redis indexes.

### DW-654: The collision proof assumes newly provisioned graphs contain no relationships.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **The collision proof assumes newly provisioned graphs contain no relationships.** - ID: 24.6-CR-W3 - Status: carried-forward - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: A pre-existing relationship would report a failed collision precondition rather than a dedicated fixture-precondition assertion; unique tenant provisioning makes that condition unlikely and diagnostic refinement is outside the closure. - Re-open trigger: The collision precondition fails on a non-empty newly provisioned graph or fixture provisioning begins seeding relationships.
status: done 2026-11-23
archived: 2026-11-29
resolution: The collision and planted-marker integration fixtures now assert zero existing relationships before seeding each tenant graph. See spec-ten-deferred-isolation-verification.md.

### DW-659: Production graph write-path tenant selection lacks a direct negative control.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/IngestionPipelineTests.cs
reason: - **Production graph write-path tenant selection lacks a direct negative control.** - ID: 24.6-CR-W8 - Status: carried-forward - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Ingestion/IngestionPipelineTests.cs - Rationale: The collision proof writes directly through `falkor.SelectGraph(tenantId)` and proves authenticated read-path routing and content locality; production `IndexGraphActivity` tenant scoping is only pinned indirectly by post-ingestion node counts and requires a distinct ingestion-owned negative scenario. - Re-open trigger: An ingestion story changes graph selection or claims direct write-path cross-tenant proof, or a tenant A ingestion is observed in tenant B's graph.
status: done 2026-11-27
archived: 2026-11-29
resolution: The live REST ingestion test provisions a second tenant and, after the source exists in the first tenant graph, asserts that the same source URI is absent from the second tenant’s existing FalkorDB graph.

### DW-661: Some traversal response assertions do not prove JSON wire presence.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **Some traversal response assertions do not prove JSON wire presence.** - ID: 24.6-CR-W10 - Status: carried-forward - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: `Degraded`, `OmittedCount`, `UnavailableAxes`, and `PrimaryPathIntact` are asserted after deserialization, so omitted default-valued members could pass; the required node, edge, marker, completeness, and topology assertions still fail closed for the accepted content-isolation fixture. - Re-open trigger: The API serializer or response contract changes default-member emission, or these fields become part of the content-isolation acceptance claim.
status: done 2026-11-23
archived: 2026-11-29
resolution: The live collision test checks traversal arrays directly on the JSON wire and verifies omission of the four healthy default members. See spec-ten-deferred-isolation-verification.md.

### DW-663: Verifier source guard still lives in a runbook test class.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs
reason: - **Verifier source guard still lives in a runbook test class.** - ID: 24.6-F5-W1 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.Server.Tests/Deployment/OperationalRunbookSetTests.cs - Rationale: The first-pass patch read "strengthen **and relocate** the source-text guard". N5 strengthened it on 2026-08-13, but the assertion about `TenantIsolationVerifier.cs` source still sits in the runbook/deployment doc-contract class, so a verifier regression is reported by a test named for runbooks. Relocation is cosmetic to behaviour and was not attempted while the guard is green. - Re-open trigger: The guard fails and the failure is misattributed to runbook content, or another verifier source assertion is added to the same class.
status: done 2026-11-23
archived: 2026-11-29
resolution: The partial-class graph command source guard now runs in TenantIsolationVerifierTests. The runbook test retains the documentation checks. See spec-ten-deferred-isolation-verification.md.

### DW-666: Traversal assertions dereference without null guards.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **Traversal assertions dereference without null guards.** - ID: 24.6-F5-W4 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: `AssertTraversalIsFixtureLocal` dereferences `Nodes`, per-node `Edges`, and `GapMarkers` without null checks, so a response that omits or nulls one of them raises a `NullReferenceException` instead of an assertion naming the field that lost its marker. Diagnostic quality only; the assertions still fail closed. - Re-open trigger: A traversal failure is reported as a `NullReferenceException`, or the traversal contract makes any of those members nullable.
status: done 2026-11-23
archived: 2026-11-29
resolution: Traversal assertions identify missing or null Nodes, per-node Edges and GapMarkers by field. See spec-ten-deferred-isolation-verification.md.

### DW-667: No cancellation coverage on `VerifyAsync`.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs
reason: - **No cancellation coverage on `VerifyAsync`.** - ID: 24.6-F5-W5 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs - Rationale: No test invokes `VerifyAsync` with an already-cancelled token, so the graph check's cancellation behaviour is unpinned and a regression would pass unnoticed. Outside AC3's structural-only scope. - Re-open trigger: Cancellation handling in `TenantIsolationVerifier` is changed, or a cancellation defect is observed in the verify endpoint.
status: done 2026-11-23
archived: 2026-11-29
resolution: The existing VerifyAsync_AlreadyCancelled_DoesNotDispatchBackendReads regression passed in the focused verifier run. See spec-ten-deferred-isolation-verification.md.

### DW-668: No `/traverse` denial rows for invalid or out-of-range `depth`.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs
reason: - **No `/traverse` denial rows for invalid or out-of-range `depth`.** - ID: 24.6-F5-W6 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.Server.Tests/Authentication/ServerEndpointAuthorizationTests.cs - Rationale: The Story 20.2 denial-before-dependency rows cover missing and blank `startNodeId` but not a malformed or out-of-range `depth`, where a 400 could pre-empt the 403 and reveal that the handler was reached. Beyond AC1's stated boundary. - Re-open trigger: `depth` validation moves relative to the tenant authorization filter, or a new query parameter is added to the traverse route.
status: done 2026-11-24
archived: 2026-11-29
resolution: The endpoint authorization theory covers malformed depth and both bounds. All cases return TENANT_FORBIDDEN before backend reads. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-669: Restart regression dereferences an actor config without a null guard.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs
reason: - **Restart regression dereferences an actor config without a null guard.** - ID: 24.6-F5-W7 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.cs - Rationale: The post-rotation actor call dereferences its result without a null guard and silently depends on the `OpenBaoRecoveryTenantId` tenant carrying a seeded embedding configuration, so a fixture-data gap surfaces as a `NullReferenceException` rather than a named assertion. - Re-open trigger: The regression fails with a `NullReferenceException`, or `OpenBaoRecoveryTenantId` seeding changes.
status: done 2026-11-23
archived: 2026-11-29
resolution: The live OpenBao restart test checks the recovered actor configuration before accessing Dimensions and names the recovery tenant on failure. See spec-ten-deferred-isolation-verification.md.

### DW-670: The HTTP-visible AC3 citation is hard-coded where the unit guards are manifest-bound.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — sixth pass (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **The HTTP-visible AC3 citation is hard-coded where the unit guards are manifest-bound.** - ID: 24.6-F6-W1 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: F5-P8 bound the operator proof citation to `tools/integration-fast-required-surfaces.txt` through `OperationalRunbookSetTests.GraphContentProofCitation`, and both Server.Tests guards now derive it. The real-backend assertion cannot reach that `internal` member from a different assembly, so it keeps the literal `TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes`. The binding is fail-closed — a manifest-driven rename reds the unit lane — so this is maintenance duplication in three places, not an escape hatch, and the fix would mean duplicating the manifest reader into the integration assembly. - Re-open trigger: The graph-content proof method is renamed or re-keyed in the manifest, or a shared test-support assembly becomes available to both test projects.
status: done 2026-11-23
archived: 2026-11-29
resolution: The runbook, verifier and HTTP tests derive one exact proof identity from the graph-content-isolation inventory row. The HTTP test checks the compiled identity. See spec-ten-deferred-isolation-verification.md.

### DW-671: The restored verifier class-level summary has no test pinning either wording.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — sixth pass (2026-08-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **The restored verifier class-level summary has no test pinning either wording.** - ID: 24.6-F6-W2 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Rationale: `24.6-CR-W5` was closed on the strength of fifth-pass Decision F5-D2 restoring the broad architectural-isolation XML summary and keeping the structural-only hedge local to `CheckGraphIsolationAsync`. The original finding's second half — "no test pins either wording" — was not addressed, so the entry's own re-open trigger ("a future change again applies the graph-specific structural-only limitation to the verifier's class-wide responsibilities") has no detector and would have to be caught by review. The reverted wording is net-zero against baseline `0ecdffed`, so nothing regressed; only the guard is missing. - Re-open trigger: The class-level summary is edited again in either direction, or a Story 24.7-24.9 slice re-scopes the verifier's Redis marker responsibilities.
status: done 2026-11-23
archived: 2026-11-29
resolution: The executed verifier source guard pins the class-wide architectural summary and the graph method's narrower structural scope. See spec-ten-deferred-isolation-verification.md.

### DW-672: The graph-check lookup throws an undiagnosable exception when the check is absent.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — sixth pass (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **The graph-check lookup throws an undiagnosable exception when the check is absent.** - ID: 24.6-F6-W3 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: The new HTTP-observable AC3 block resolves the check with `result.Checks.Single(check => check.CheckName == "GraphIsolation")`. If the verifier stops emitting `GraphIsolation`, or emits it twice, the test fails with a bare `InvalidOperationException` naming neither the check nor the contract, instead of a Shouldly assertion. The surrounding `AssertCoreIsolationChecksPassed(result)` already fails closed on a missing check, so the diagnosis cost is the only impact. - Re-open trigger: The test fails with `InvalidOperationException`, or the verifier begins emitting per-backend `GraphIsolation` results.
status: done 2026-11-23
archived: 2026-11-29
resolution: HTTP verifier tests use a named uniqueness assertion for core checks and the checks in the planted-data controls. See spec-ten-deferred-isolation-verification.md.

### DW-673: Node-marker assertions lack a mutation-sensitivity control.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — sixth pass (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **Node-marker assertions lack a mutation-sensitivity control.** - ID: 24.6-F6-W4 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: The positive real-backend fixture proves tenant-local node and edge markers, while the planted-marker mutation control exercises only the edge-marker assertion. The Administrator ratified C1's completed boundary as edge-only for mutation sensitivity; a node-marker control remains useful hardening but is outside that boundary. - Re-open trigger: A node-marker assertion is weakened or removed, a foreign-node regression appears, or Story 24.6's ratified C1 mutation-sensitivity boundary is reopened.
status: done 2026-11-24
archived: 2026-11-29
resolution: The live collision proof swaps each node marker field independently with the corresponding foreign node value and verifies that its locality assertion rejects the swap. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-674: Graph-isolation verification does not convert a FalkorDB `RedisTimeoutException` into a failed backend check.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — sixth pass (2026-08-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Graph-isolation verification does not convert a FalkorDB `RedisTimeoutException` into a failed backend check.** - ID: 24.6-F6-W5 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Rationale: `CheckGraphIsolationAsync` catches `RedisConnectionException` and `RedisServerException` but not `RedisTimeoutException`, so a timeout can escape the verifier instead of preserving the existing graceful backend-unavailable result shape. - Re-open trigger: A FalkorDB timeout escapes `VerifyAsync` as an unhandled exception, or a later story converts `RedisTimeoutException` into a failed `GraphIsolation` check.
status: done 2026-11-23
archived: 2026-11-29
resolution: The existing VerifyAsync_CommandTimeouts_ReportEveryAffectedCheckWithoutDriverDetails theory passed, including the FalkorDB timeout row. See spec-ten-deferred-isolation-verification.md.

### DW-681: Make the concrete tenant embedding configuration provider stop its actor read when caller cancellation wins.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-7-tenant-configured-vector-dimension-verification (2026-08-13)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/TenantEmbeddingConfigProvider.cs
reason: - **Make the concrete tenant embedding configuration provider stop its actor read when caller cancellation wins.** - ID: 24.7-PROVIDER-CANCELLATION-IGNORED - Status: carried-forward - Source story: 24-7-tenant-configured-vector-dimension-verification - Target artifact: src/Hexalith.Memories.Server/Ingestion/TenantEmbeddingConfigProvider.cs - Re-open trigger: A provider-focused change to `TenantEmbeddingConfigProvider`, or evidence that a cancelled verification populates the cache with a result the caller never observed. - Rationale: `TenantEmbeddingConfigProvider.GetAsync` accepts a cancellation token but awaits `GetEmbeddingConfigAsync()` without applying it, so `TenantIsolationVerifier` can stop waiting through `WaitAsync` while the actor call continues and may populate the cache after the verification request is cancelled. Pre-existing behavior outside Story 24.7's mapped file scope.
status: done 2026-11-27
archived: 2026-11-29
resolution: The provider passes caller cancellation through the typed Dapr transport and actor state read and checks cancellation before caching. Tests cover transport cancellation and a late actor result; all nine live configuration tests passed.

### DW-684: The allocation-failure cleanup path in `ReconnectPrimaryDaprClients` has no test in any lane.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs
reason: - **The allocation-failure cleanup path in `ReconnectPrimaryDaprClients` has no test in any lane.** - ID: 24.6-F8-W2 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs - Rationale: The seventh pass added a `try`/`catch` that disposes the partially constructed `HttpClientHandler` and state client on construction failure and rethrows. The ledger records that phase as `+0 test cases / +0 test methods`, and the path is not reachable from any existing test because it requires a client construction failure mid-rotation. Forcing it would mean injecting a fault into fixture startup, which the current fixture design does not expose. - Re-open trigger: The fixture gains a fault-injection seam, or a rotation failure is observed in CI leaving a leaked handler.
status: done 2026-11-27
archived: 2026-11-29
resolution: Two fault-injection tests exercise failure both before and after actor transport allocation. Each disposes the allocated candidates and confirms the existing generation and both clients still work.

### DW-685: The planted-marker negative control leaves its mutation in a provisioned tenant graph and is now a required CI surface.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **The planted-marker negative control leaves its mutation in a provisioned tenant graph and is now a required CI surface.** - ID: 24.6-F8-W3 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: `VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage` writes a foreign edge marker into tenant A's real graph with no teardown, and this range pinned it as a required `integration-fast` method surface. Each run provisions fresh GUID-suffixed tenants, so the corruption does not cross runs; the residual concern is that pinning a deliberately data-corrupting method into the required lane widens exactly the fixture-cleanup risk `24.6-CR-W2` already describes, without either entry recording the change. - Re-open trigger: A test outside this method observes a foreign marker on a shared fixture tenant, or the fixture moves to reused rather than per-run tenant identifiers.
status: done 2026-11-24
archived: 2026-11-29
resolution: The planted-edge control restores the fixture marker and previous-confidence state in finally and verifies the restored traversal and persisted state. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-686: The new assertions lack defensive guards that would name the failing field instead of throwing.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **The new assertions lack defensive guards that would name the failing field instead of throwing.** - ID: 24.6-F8-W4 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: Six hardening gaps were identified across the new assertions: no null guards on `traversal.Nodes`, `traversal.GapMarkers`, or per-node `Edges`; no already-cancelled `CancellationToken` case for `VerifyAsync`; no empty or null `GRAPH.LIST` case pinning `ParseGraphList`; `Single()` rather than `ShouldHaveSingleItem` for the graph-check lookup; no linked cancellation token on the seed query, so a command abandoned by `WaitAsync` is not actually cancelled; and no null guard on the OpenBao recovery tenant's embedding configuration. Each degrades diagnosis quality on failure rather than weakening the proof — the assertions themselves fail closed — so they are hardening, not correctness defects. `24.6-F6-W3` already covers the `Single()` case alone. - Re-open trigger: Any of these sites fails with a bare `NullReferenceException` or `InvalidOperationException` in CI, or the seed query is observed duplicating relationships.
status: done 2026-11-24
archived: 2026-11-29
resolution: The earlier null, lookup, and cancellation guards remain covered. New empty/null GRAPH.LIST cases fail closed, and collision seeding awaits each bounded graph mutation before honoring cancellation. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-687: Older Story 27.2 and `spec-gh-30838751196` still describe a standalone Access Telemetry AppHost for the routed Dapr proof.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-gh-31871199175-fix-ci-cd.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-gh-31871199175-fix-ci-cd.md` summary: Older Story 27.2 and `spec-gh-30838751196` still describe a standalone Access Telemetry AppHost for the routed Dapr proof. evidence: This change joined that proof to `AspireIngestionPipeline`; those artifacts were outside file scope and still document a second AppHost.
status: done 2026-11-23
archived: 2026-11-29
resolution: Story 27.2 and the historical CI spec direct current routed Dapr reruns to the shared AspireIngestionPipeline fixture. See spec-ten-deferred-verification-references.md.

### DW-689: Make first creation of the aggregate-to-case mapping index concurrency-safe.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md` summary: Make first creation of the aggregate-to-case mapping index concurrency-safe. evidence: `DaprAggregateCaseMappingStore.EnsureIndexedAsync` creates an absent index without `FirstWrite`, so concurrent first mappings can both save from an empty ETag and lose one aggregate type.
status: done 2026-11-27
archived: 2026-11-29
resolution: Empty-ETag index creation uses Dapr FirstWrite. Deterministic tests verify both conflict forms, lost replies after commit, and bounded rollback after cancellation. Persisted membership separates a committed index from an unindexed partial write.

### DW-690: Make case-mapping deletion recoverable when map-key deletion fails after index removal.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md` summary: Make case-mapping deletion recoverable when map-key deletion fails after index removal. evidence: `DeleteByCaseAsync` commits aggregate-type removal from the index before deleting map keys, so a later delete failure leaves unindexed state that retries cannot enumerate.
status: done 2026-11-27
archived: 2026-11-29
resolution: Case cleanup conditionally deletes matching map keys before pruning the index. Tenant purge preserves discovery until its map and lock deletes acknowledge. A completed replacement advances the index revision so purge retries its snapshot. The upgrade runbook documents scoped recovery for older unindexed rows.

### DW-692: Rebuild missing observed-event discovery indexes when membership markers survive index expiry.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md` summary: Rebuild missing observed-event discovery indexes when membership markers survive index expiry. evidence: `UpdateDiscoveryIndexAsync` treats an existing membership marker as sufficient and `RefreshIndexTtlAsync` returns on a missing index, allowing stored observations to disappear from discovery indefinitely.
status: done 2026-11-24
archived: 2026-11-29
resolution: Rebuild missing discovery from surviving membership markers with batched reads. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-693: Handle failed TTL refresh writes for observed-event indexes.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md` summary: Handle failed TTL refresh writes for observed-event indexes. evidence: Written and discovery index refresh paths discard false `TrySaveStateAsync` results while returning success, so indexes can expire before the observation keys they enumerate.
status: done 2026-11-24
archived: 2026-11-29
resolution: Retry and report rejected TTL writes for indexes and membership markers. See _bmad-output/implementation-artifacts/spec-ten-deferred-projection-registry.md.

### DW-697: Restrict filesystem permissions on temporary OpenBao bootstrap credentials.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md` summary: Restrict filesystem permissions on temporary OpenBao bootstrap credentials. evidence: `Publish-OpenBaoBootstrapSecrets` writes live runtime and access tokens to a normal temporary directory without explicitly enforcing owner-only directory and file permissions on Unix hosts.
status: done 2026-11-27
archived: 2026-11-29
resolution: Temporary Unix bootstrap directories and files enforce owner-only permissions, and kubectl-path tests verify their modes and cleanup.

### DW-698: Make the fake Dapr state store copy mutable values and enforce state options.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-publish-approved-module-baselines-2026-08-01.md` summary: Make the fake Dapr state store copy mutable values and enforce state options. evidence: `FakeDaprStateStore` returns backing lists and dictionaries directly and ignores `StateOptions`, so failed-save and FirstWrite/TTL tests can mutate fake persistence in place or prove weaker semantics than production.
status: done 2026-11-27
archived: 2026-11-29
resolution: The test Dapr state store detaches mutable values and exercises conditional writes and expiration using deterministic state-store tests.

### DW-702: Optimize ScanSemanticHashPrefixForTenantEvidenceAsync to single Redis command round-trip per key.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence — eighth pass (2026-08-14)"), 2026-09-01
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
reason: - **Optimize ScanSemanticHashPrefixForTenantEvidenceAsync to single Redis command round-trip per key.** - ID: 24.6-F8-W7 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs - Re-open trigger: Story 24.8 optimizes semantic hash prefix scanning performance. - Rationale: For every scanned key, `ScanSemanticHashPrefixForTenantEvidenceAsync` executes separate `HashGetAsync` and `HashExistsAsync` calls; retrieving `naturalLanguageDescription` in the discriminator batch avoids redundant round-trips. Pre-existing behavior owned by Story 24.8.
status: done 2026-11-24
archived: 2026-11-29
resolution: One read-only Redis script on the primary reads the discriminator fields and reports description presence without returning its text. Tests cover exact calls, empty descriptions, cancellation, wrong value types, and duplicate discovery. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-710: The two-round-trip discriminator read was not folded into one batched call.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-8-semantic-isolation-key-family-classification (2026-08-31)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-8-semantic-isolation-key-family-classification.md` summary: The two-round-trip discriminator read was not folded into one batched call. evidence: `ScanSemanticHashPrefixForTenantEvidenceAsync` still issues a separate `HashGetAsync` (5 fields) and `HashExistsAsync` (`naturalLanguageDescription`) per scanned key. This is the same unresolved gap as carried-forward ledger item `24.6-F8-W7`, which already named Story 24.8 as its natural closure point; this diff did not close it.
status: done 2026-11-24
archived: 2026-11-29
resolution: Same underlying read as DW-702. HMGET and HEXISTS run inside one Redis script with no separate client request. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-721: A `correct-course` pass is needed to amend AC6's binding text (this story `:39` and its `epics.md` copy) to match the current staged-OpenBao verification design instead of the superseded vault-Component-substitution workaround it still literally describes.

origin: migrated from legacy ledger (""), 2026-09-01
location: _bmad-output/implementation-artifacts/27-3-production-adapter-and-deployment-profile.md:39; _bmad-output/planning-artifacts/epics.md
reason: Commit `8a5fa3c6` (2026-08-08, landed under `spec-gh-29804293613-fix-production-deployment-verification`, outside Story 27.3) redesigned the lane to stage a real disposable OpenBao before scale-up; qualifying run `33400812038` (job `99516369413`, artifact `9761351293`) reports `secret-store-substitution.json` with `substitutionPerformed: false` and `substitutionVerified: true`, both Components still typed `secretstores.hashicorp.vault`, and a confirmed `200` health packet showing `dapr-statestore: Healthy`. This demonstrates the real OpenBao secret-resolution path that AC6 still calls unproven while making AC6's literal "the patch, the post-patch readback" clause structurally unreachable under the improved design; the 2026-09-01 review closed checkpoint C2 on this evidence, but the binding text still needs human-approved correction in both governed copies. Source story: 27-3-production-adapter-and-deployment-profile. Re-open trigger: an approved `correct-course` proposal rewrites AC6's patch/post-patch-readback clause and OpenBao-path disclosure in both governed copies.
status: done 2026-11-27
archived: 2026-11-29
resolution: Both binding AC6 copies now match the staged OpenBao verification and anchor the qualifying evidence for retained vault Components.
decision: 2026-09-06 Correct the criterion — Run a focused correct-course update and reconcile evidence anchors.
decision: 2026-09-06 Correct the criterion — Run a focused correct-course update and reconcile evidence anchors.

### DW-724: Follow-up review still recommended for dw-redis-ingest-race-proof after the damping cap was spent
origin: review-budget-followup
location: n/a
source_spec: `spec-dw-18-redis-ingest-race-proof.md`
severity: low
reason: The follow-up-review damping cap (limits.max_followup_reviews = 1) was spent with the story finalized (status: done, verify green) while the review pass still recommended an independent follow-up. The work was committed by bmad-loop run 20260901-065621-43db; this entry preserves the lingering recommendation for a deliberate later review.
status: done 2026-11-27
archived: 2026-11-29
resolution: The independent follow-up found that failed scheduling could delete a successor reservation. Release now compares the workflow owner atomically, and the original proof spec records the focused verification.

### DW-729: `deployment-seal-external` NetworkPolicy `.spec` was not captured, so it is unknown whether it widens port 8200 while `hexalith-keys` still matches.

origin: Deferred from: code review of 31-1-openbao-platform-hardening-and-documentation.md (2026-09-07)
location: _bmad-output/implementation-artifacts/tests/31-1-openbao-platform-evidence.md:831
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation.md`
severity: medium (unverified)
reason: Evidence §8.8 names NetworkPolicy `deployment-seal-external` with no `.spec`. The `hexalith-keys` policy was captured and matched the 2026-07-28 table; this extra policy was not, so a second ingress source on 8200 would be invisible while the bound NetworkPolicy probe still reads as unchanged. Pre-existing relative to this continuation’s frozen probe list (nodes, replicas, HA, `hexalith-keys` NetworkPolicy, automount, secret names/types). - ID: 31.1-CR-NP-SPEC - Status: open - Source story: 31-1-openbao-platform-hardening-and-documentation - Target artifact: `_bmad-output/implementation-artifacts/tests/31-1-openbao-platform-evidence.md` - Re-open trigger: `kubectl -n openbao get networkpolicy deployment-seal-external -o jsonpath='{.spec}'` against `jpiquot@local` shows whether the policy admits extra 8200 sources.
status: done 2026-11-28
archived: 2026-11-29
note: 2026-11-28 (Epic 31 retro A5) — Closed. Story 31.1 evidence section 9.2 (2026-11-16) captured the additive `deployment-seal-external` NetworkPolicy `.spec` (admitting `traefik` pods and `192.168.1.30/32` on TCP/8200) and documented it in `docs/operations/openbao.md:362`; a 2026-11-27 read-only check confirmed the same rules.

### DW-756: Telemetry, consistency, and MCP WebAppFactory hosts omit `Hexalith:Dapr:ApplicationTokenOverride`, so leaked `APP_API_TOKEN` can 401 those in-memory hosts.

origin: migrated from attended ledger ("Deferred from: code review of 31-1-openbao-platform-hardening-and-documentation.md (2026-09-07)"), 2026-11-27
location: tests/Hexalith.Memories.Server.Tests/Telemetry/Infrastructure/TelemetryWebAppFactory.cs; tests/Hexalith.Memories.Server.Tests/Endpoints/ConsistencyEndpointTests.cs; tests/Hexalith.Memories.Mcp.Tests/Authentication/McpEndpointAllowAnonymousPathsTests.cs; tests/Hexalith.Memories.Mcp.Tests/Authentication/McpEndpointChallengeBodyTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
severity: medium
reason: Concurrent Dapr-token overlay in this worktree, not Story 31.1. Settled by applying the EventStore/HealthCheck empty overlay to `TelemetryWebAppFactory`, `ConsistencyEndpointFactory`, and both `McpWebAppFactory` classes.
status: done 2026-11-27
archived: 2026-11-29
resolution: 8761278acccc0190a11ff92d84ed41f16a6e71a8 (follow-up b81c111e167bb9d0968b69df6e99de2c52aa14f3) — The four fixtures isolate the inherited token in their default Development environment. All 42 server and six MCP cases passed with an inherited token. The derived-host test preserved Qualification and Production authentication and proved both missing-token refusals.

### DW-770: `DaprTokenEnvironmentCollection` comment and duplicate `UseSetting` paths disagree with the overlay design.

origin: migrated from attended ledger ('Deferred from: code review of 31-1-openbao-platform-hardening-and-documentation.md (2026-09-07)'), 2026-11-28
location: tests/Hexalith.Memories.Server.Tests/Authentication/DaprTokenEnvironmentCollection.cs; tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreWebAppFactory.cs; tests/Hexalith.Memories.Server.Tests/Telemetry/AccessTelemetryLifecycle/AccessTelemetryDaprHttpClientFactoryTests.cs; tests/Hexalith.Memories.Server.Tests/Telemetry/AccessTelemetryLifecycle/AccessTelemetryQualificationWorkloadTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
severity: low
reason: Concurrent Dapr test-host work. Align the comment, use the collection name constant, and keep a single configuration path.
status: done 2026-11-28
archived: 2026-11-29
resolution: b5ffa821ab2d058db06d0ff52122126e0a3e6e1e — The EventStore test factory uses one Development-only token override and token-mutating telemetry tests reference the shared collection name. A source Debug build and 92 focused tests passed with inherited synthetic app and sidecar tokens. Review fixes bdba7a74 passed focused checks.

### DW-753: `tools/init-dapr-runtime.sh` starts placement/scheduler without waiting for ports 50005/50006.

origin: migrated from attended ledger ("Deferred from: code review of 31-1-openbao-platform-hardening-and-documentation.md (2026-09-07)"), 2026-11-27
location: tools/init-dapr-runtime.sh; tests/tooling/integration_fast_coverage/dapr_runtime_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
severity: medium
reason: Concurrent CI work. Wait for the ports (or container health) before integration tests, and do not `dapr uninstall --all` on a slim-init failure.
status: done 2026-11-27
archived: 2026-11-29
resolution: 7f69c64822bab06592b8dc437f21ba77e0c54e31 (follow-up 10ba1d0764265f8c2af8cba9110951803e149e60) — The initializer retries slim installation without global uninstall and requires gRPC responses from both IPv4 listeners within one 30-second budget. The focused fixtures passed, both owned Dapr services responded, and a TCP-only listener was refused at the deadline.

### DW-757: After Dapr reconnect, `AspireIngestionPipelineFixture` waits for HTTP listen and does not call the OpenBao sidecar matrix wait.

origin: migrated from attended ledger ("Deferred from: code review of 31-1-openbao-platform-hardening-and-documentation.md (2026-09-07)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs; tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixtureTests.cs; tests/Hexalith.Memories.IntegrationTests/Fixtures/OpenBaoTopologyIntegrationTests.Fast.cs
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
severity: medium
reason: Concurrent integration-test work. Reuse `WaitForOpenBaoSidecarMatrixReadinessAsync` on that path.
status: done 2026-11-27
archived: 2026-11-29
resolution: 99cbcc8d96726d068d236dac0931e6c648801b77 (follow-up ce0f21bd21a24a99c5e017fbf4971a21b017c8ce) — In-place OpenBao recovery now waits for fresh auxiliary listener observations and permitted secret reads after primary Dapr reconnect. All 67 fixture cases and both live OpenBao cases passed. Controlled and live restart checks verified fresh evidence across reused or superseded listeners and rejected incorrect fields and fingerprints.


### DW-767: Reject singleton-array Dapr scalar identity values before PowerShell comparison casts.

origin: migrated from attended ledger ('Deferred from: Story 27.21 final framed review (2026-10-04)'), 2026-11-28
location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
severity: medium
reason: Root independently reproduced id and runtimeVersion singleton arrays returning an observed packet on both baseline 905e6628 and current source. The casts are pre-existing; this is separate from Pod raw-type follow-up 27.21-C1.15-RAW-IDENTITY-TYPES. Current real Dapr values were independently observed as strings. Exact synthetic results: `/tmp/c1-15-review3-root-finding-verification.log`.
status: done 2026-11-28
archived: 2026-11-29
resolution: 188e3a455d441d5cc7c6fd3e1e1f403e958000df — Legacy C1.15 requires string id and runtimeVersion values before comparison and hashing. Ten malformed identity cases and a valid fixture passed, and three focused PG2 tests confirmed the existing version pin and diagnostics.
legacy-id: 27.21-C1.15-DAPR-SCALAR-TYPES
source-story: 27-21-runtime-and-control-plane-identity
previous-location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py
owner: Deployment Adapter Developer
re-open-trigger: the next Dapr metadata raw-type maintenance change.
acceptance-criteria: require actual JSON strings for metadata id/runtimeVersion before casting; negative regressions reject singleton arrays and other scalar/root types without exposing secrets, hashing rejected metadata or continuing the alpha probe.

### DW-793: Load repository verification policies in both BMAD Build workflows

origin: migrated from the Story 27.4 review of 2026-10-06
location: _bmad/custom/bmad-build.toml; _bmad/custom/bmad-build-auto.toml; _bmad/custom/tests/test_build_policy_wiring.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
reason: bmad-build, the official implementation route, has no `_bmad/custom/bmad-build*.toml`, so `story-scope-guard.md`, `story-phase-ledger.md`, `epic-ac-verification.md` and `remediation-runtime-checklist.md` never load when it authors or implements a spec. Every Story 27.4 spec (four, since 2026-09-02) lacks a Change Log, File List, Historical Context Classification, Slice Proof, checkpoint table and Epic AC Verification section; `tools/check-story-slice-scope.py --require-record` exits 1 on the reviewed change set. Fix edits customization files and the resolver fixture (`tests/tooling/bmad_customization/bmad_customization_test.py`), so it is out of review scope. Owner: BMAD process maintainer. Reopen trigger: wire the four policies into bmad-build (and bmad-build-auto) the same way the story-authoring routes are wired, then extend the fixture.
status: done 2026-11-28
archived: 2026-11-29
resolution: 38ff7b386394f5ea24f19556697fc41f0c27be1e — Both Build routes load and carry the four repository policies for applicable work. The local regression verifies all installed Build routes and detects either missing team override.

### DW-768: `tools/check-story-review-readiness.py:771` resolves a sprint story key only to `<key>.md` or `spec-<key>.md`, so numbered follow-up specs (`spec-<key>-2.md` and later) are never selected by story key and the gate no-ops green on the original spec.

origin: migrated from attended ledger ('Deferred from: code review of spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md (2026-10-06)'), 2026-11-28
location: tools/check-story-review-readiness.py; tests/tooling/story_review_readiness/story_artifact_resolution_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
severity: medium
reason: 2026-10-06: `--story-key 27-4-retention-verification-operations-runbook-and-a41-close-out` selected the 2026-09-02 spec and printed `Artifact carries no ledger, File List, or evidence table; check is a no-op.` (exit 0). Pre-existing tooling limitation. Owner: BMAD process maintainer. Reopen trigger: the gate selects the latest active numbered spec for a key (or fails closed on ambiguity), with tests under `tests/tooling/`.
status: done 2026-11-28
archived: 2026-11-29
resolution: 6392ab48e5ae668db0e87edd7c537c6a7f535290 — Explicit sprint story keys select the latest active numbered specification, with same-revision ambiguity refused and exact pins preserved. Five focused and 22 adjacent tests passed. Historical Story 27.4 reran C1 against active revision 4 and rejected an out-of-scope change the baseline missed.

### DW-769: `tools/check-story-review-readiness.py:83` `VALID_STATUSES` lacks bmad-build's `in-review` status, so a bmad-build spec under review fails C3 and skips the C1 File List comparison.

origin: migrated from attended ledger ('Deferred from: patch-application review of spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md (2026-10-06)'), 2026-11-28
location: tools/check-story-review-readiness.py; tests/tooling/story_review_readiness/story_artifact_resolution_test.py; CONTRIBUTING.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
severity: medium
reason: 2026-10-06: the `--story-key spec-27-4-…-close-out-4 --changed-files-file <21 paths>` run exited 1 with `C3: status 'in-review' is not one of backlog, ready-for-dev, in-progress, review, done.` and `C1: status 'in-review' is outside {in-progress, review}; cumulative-diff comparison skipped.` The same bytes with `in-progress` pass. This is a pre-existing vocabulary mismatch between bmad-build (draft/ready-for-dev/in-progress/in-review/done) and the gate. Owner: BMAD process maintainer.
status: done 2026-11-28
archived: 2026-11-29
resolution: 5ca990742d4920e06fd520838da5fcb8d6804827 — BMAD in-review runs the same File List, phase ledger and evidence gates as review and agrees with the canonical sprint status. Five new CLI cases and the complete 10-test readiness suite passed. Review fixes 408a2064 passed focused checks.

### DW-754: Deployment Adapter Developer owns binding the disposable SQL-contract lane to its authorized local Docker endpoint before resource creation.

origin: migrated from attended ledger ("Deferred from: offline resumption review of spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md (2026-10-07)"), 2026-11-27
location: tests/tooling/access_telemetry_c1_sql_contract/linkage_sql_contract_test.py; docs/operations/access-telemetry-adapter-production.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
severity: medium
reason: B4: tests/tooling/access_telemetry_c1_sql_contract/linkage_sql_contract_test.py:383 checks daemon OS/architecture but invokes ambient Docker context/environment without an endpoint binding, so remote DOCKER_HOST/context can receive the lane's owned resources. This pre-existing Story 27.22 harness issue was reviewed read-only; no remote daemon was contacted. Reopen with an explicitly authorized endpoint contract, refusal before creation for another endpoint, and owned-resource cleanup regressions.
status: done 2026-11-27
archived: 2026-11-29
resolution: d5f92c8a78123f39134c27a1f4b268d8a5a77309 — The SQL lane refuses nonlocal Docker selections before daemon calls and pins setup, the generated observer and cleanup to the approved Unix socket. All 21 cases passed. The receipt verified each bound Docker command and removal of every owned resource.

### DW-758: Deployment Adapter Developer owns asserting deployment image identity in the real SQL-contract lane's manifest contract.

origin: migrated from attended ledger ("Deferred from: offline resumption review of spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md (2026-10-07)"), 2026-11-27
location: tests/tooling/access_telemetry_c1_sql_contract/linkage_sql_contract_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
severity: medium
reason: B5: an isolated temporary manifest changed to postgres:18.7 with an unapproved digest still passed assert_manifest_contract, while actual SQL execution uses the hardcoded approved 18.6 child. This pre-existing Story 27.22 test contract can validate a changed deployment against the old image. Reopen with exact approved deployment/index/child identity checks and executed image-drift refusal cases; no tracked deployment bytes changed.
status: done 2026-11-27
archived: 2026-11-29
resolution: eac9d4aa3c9218e60ca8c1e6a8450be788791346 (follow-up 98cd0d5998c624fc4c14c05adafead50a665cc21) — The lane requires the approved tag and immutable index of the named StatefulSet container, resolves its approved Linux amd64 child and verifies the image IDs of both running containers. All 25 SQL-contract cases passed and the receipt bound the deployment and executed PostgreSQL 18.6 identities.

### DW-765: Deployment Adapter Developer owns a regression proving C1.16 source drift after target observation blocks positive publication.

origin: migrated from attended ledger ('Deferred from: offline resumption review of spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md (2026-10-07)'), 2026-11-28
location: tests/tooling/access_telemetry_c1/linkage_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
severity: medium
reason: V2: linkage_test.py's existing drift fixtures change sources before contact, while the SQL-contract lane imports selected functions and never runs the final collector publication path. Removing the final Assert-LinkageSourcesStable call at tools/verify-access-telemetry-c1-linkage.ps1:885 is not caught by those tests. This predates the Story 27.4 resumption. Reopen with a copied-input mutation after an observed target call that asserts the drift blocker, null observations and neutral gate fields.
status: done 2026-11-28
archived: 2026-11-29
resolution: 2f518bbf2db3ed8414000b209b14354182fe2729 — A copied configuration mutation after the backend pod recheck blocks positive publication and retains the exact allowed source hashes with neutral fields. All 27 linkage tests passed, and the focused regression failed against a copy with the final stability guard removed.

### DW-749: Add live non-health-route denial checks for absent and wrong APP_API_TOKEN values.

origin: migrated from attended ledger ("Deferred from: offline resumption review of spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md (2026-10-07)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-5-4-tenant-context-requalification.md`
severity: medium
reason: Review B5 (medium, pre-existing). The fixture now sets the valid token on direct clients in token mode, while only middleware unit tests cover invalid app tokens. Reopen with an enabled-mode direct application request that proves denial before protected endpoint work.
status: done 2026-11-27
archived: 2026-11-29
resolution: 9c62f9d87bbb79a473135c8c89a78f3be2407834 — The protected read refused missing and incorrect app tokens and returned the persisted memory with the matching token. The default bearer-only case also passed.

### DW-750: Make direct MCP integration transports usable and verifiable with APP_API_TOKEN enabled.

origin: migrated from attended ledger ("Deferred from: offline resumption review of spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md (2026-10-07)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Mcp/McpServerIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-5-4-tenant-context-requalification.md`
severity: medium
reason: Review V3 (medium, pre-existing). McpServerIntegrationTests and McpAuthenticationIntegrationTests construct independent HttpClientTransport headers with bearer authorization but no dapr-api-token. In token mode their requests can receive app-token 401 before bearer or tool assertions. Reopen with header propagation and one enabled-mode MCP request.
status: done 2026-11-27
archived: 2026-11-29
resolution: 81a5008fcc701b4bec09ef7378729c67128b4a0f — The transport now uses the fixture-owned client, including its optional app token. All nine live MCP cases passed in each token mode.

### DW-736: Add live authenticated HTTP proof that tenant A's bearer cannot traverse tenant B's graph route.

origin: migrated from legacy ledger on 2026-11-24
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
source_spec: _bmad-output/implementation-artifacts/spec-5-4-live-tenant-isolation-evidence.md
reason: Blind review B2 (medium, pre-existing). The executed two-tenant graph method mints a bearer matching each route, while the focused in-memory endpoint theory proves A-to-B denial before graph dependencies but does not exercise the live Aspire transport. Owner: tenant authorization integration tests. Reopen with an A-bearer-to-B-route request that returns 403 `TENANT_FORBIDDEN` and no foreign response data.
status: done 2026-11-24
archived: 2026-11-29
resolution: The live two-tenant collision proof obtains both graphs with their own tokens, then sends tenant A’s bearer to the tenant B route and asserts 403 TENANT_FORBIDDEN without either foreign graph marker. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-776: Validate release versions consistently against the complete SemVer grammar in direct input and both semantic-release terminal marker forms.

origin: migrated from attended ledger ('Deferred from: review of spec-five-deferred-release-preflight.md (2026-10-28)'), 2026-11-28
location: tools/release-preflight.ps1; tests/tooling/release_preflight/release_preflight_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-release-preflight.md`
severity: medium
reason: Independent disposable-repository execution confirms the grammar predates this change: baseline 46692dd0f6c7cd780608ce74fd827d81c481ae6d and changed tools/release-preflight.ps1 both exit 0 for invalid 01.0.0 and exit 1 for valid 1.0.0-beta.1+build.1 through ordinary next-version records and direct -NextVersion. The alternate first-release marker inherits the same grammar. Owner: release maintainer. Consequence: malformed version tags can pass preflight and valid prerelease-plus-build versions are refused. Reopen trigger: a version-parser hardening change or a release using these boundary forms.
status: done 2026-11-28
archived: 2026-11-29
resolution: 067b8fac4f9d82f84f4b072e8d2b6f4f55c8c576 — One SemVer validator covers direct input and both release records. All 45 matrix cases and the 54-test preflight suite passed.

### DW-779: Align the pre-existing CI-ownership documentation with the current shared CI build timeout and eight-project coverage lane.

origin: migrated from attended ledger ('Deferred from: code review of spec-30-4-five-image-publication-contract.md round 3 (2026-11-10)'), 2026-11-28
location: CONTRIBUTING.md; docs/dev/release-runbook.md
source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
severity: low
reason: Review R3-B6 (low; pre-existing), corrected in review round 4 (R4-B13). `docs/dev/release-runbook.md:45` still says "Seven Coverlet project reports" and `:50` says "a 20-minute build timeout". `CONTRIBUTING.md:506-507` says `shared-ci` calls `Hexalith/Hexalith.Builds/.github/workflows/domain-ci.yml` at `81c88b34d09d34260b92d7f0928dbbc1c7446baa` with "a 20-minute budget", while `.github/workflows/ci.yml:171` uses `6e7011fc754e74ac2a8864da1ce0b6d8f7178a48`. Those lines date from aa097b52 (Story 30.1). External commits 3d6e4662 (shared build timeout), 73510013 and 7e2e87e8 (which moved the `ci.yml` pin off 81c88b34 and then to 6e7011fc) and 246157a7 (eighth coverage project, DomainService.Tests) made them stale. Owner: Jérôme Piquot. Consequence: contributors read the wrong timeout, Builds workflow pin and coverage inventory. Reopen trigger: the next edit to the CI-ownership table or the CONTRIBUTING CI section.
status: done 2026-11-28
archived: 2026-11-29
resolution: 4c7cb7efb3ed918b3b8c3d09ef940186e511b278 (follow-up 7d7ca81c10b58960093fa806d39e6b2b8a69f103) — The docs now match the active Builds pin, execution SHA, 60-minute timeout, and nine-report Coverlet inventory. All 26 coverage fixtures and the source cross-check passed.

### DW-794: Verify whether an interrupted failed-retry admission blocks subsequent re-ingestion.

origin: migrated from the Story 30.4 round 4 review (R4-E13), 2026-11-10
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/SourceInventoryProducerIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
severity: medium
reason: Review R4-E13. External ingestion commit 3a62bfe1 (`src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs:57-61`): if the process dies between `AdmitFailedRetryAsync` and the `Unscheduled` catch, a FailedRetry entry may stay in Preparing with no workflow state, and `LatestRetryPredecessor` may then answer Conflict permanently. Not caused by Story 30.4. Owner: Jérôme Piquot. Consequence, if real: one memory unit can no longer be re-ingested. Settle with a crash-injection test that stops after admission and before scheduling, then retries the same unit.
status: done 2026-11-28
archived: 2026-11-29
resolution: 36a2b7d97dfcd02da01cb51ea8b74e5e3284b0ea — A real Redis fail-stop simulation proved that interruption after the failed-record claim and the persisted Preparing admission causes repeated NotFound. Restoring the failed record exposes the independent inventory refusal and makes the coordinator return Conflict. The row remains unchanged and no Dapr workflow is looked up or scheduled. All six focused integration cases passed.

### DW-760: Verify mutation sensitivity of the clock startup ordering regression under controlled Redis allocation and readiness delay.

origin: migrated from attended ledger ("Deferred from: code review of spec-30-4-five-image-publication-contract.md round 6 (2026-11-11)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AppHostComponentFileOrderingTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-current-dependencies-ci-release.md`
severity: medium
reason: Review could not establish whether fast Redis startup can mask removal of the clock enrollment; actual start-boundary and existing sidecar endpoint checks pass, and production explicitly awaits rewrite and PING.
status: done 2026-11-27
archived: 2026-11-29
resolution: 1faf94b28d67ddbf888ae3b9172300be14eff01e (follow-up 39f8acaad2899f3303601c269d50f1cb1c48b17f) — A controlled Redis listener and retry responder drive the real clock start callback through the current allocation gate. The complete live ordering case passed. A disposable clone with only the clock enrollment removed failed at the targeted readiness assertion while its preceding live startup and restart checks passed.

### DW-795: Complete fenced erasure after an unscheduled retry retains issued predecessor provenance.

origin: migrated from the Story 30.4 round 7 review (R7-B1), 2026-11-15
location: src/Hexalith.Memories.Server/Ingestion/SourceInventoryFailureReconciler.cs; src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs
source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
severity: medium
reason: R7-B1; external ingestion code selects FailedRetryMemoryUnitId for the Unscheduled entry, then the never-scheduled reconciliation refuses retained KeyProvenance, which projection deletion preserves. Current preparation-failure cases stop after rescheduling rather than asserting full erasure. Owner: Memories ingestion/erasure maintainer. Consequence: a failed retry may leave its source-inventory obligation permanently unreconciled. Reopen trigger: add a real Redis/graph prepare-or-track-failure plus fencing/erasure end-state regression, then correct the reconciliation ownership semantics in the ingestion work.
status: done 2026-11-28
archived: 2026-11-29
resolution: 234f51e7d3edd50853b077a4e088e1b0363c5725 — Settlement now requires the matching issued predecessor and rechecks its authority, deletion receipt, and tombstone in the Redis inventory update. Forty-five live integration cases passed, including tracker failure, proof invalidation, repeated settlement and preservation of a separate canonical winner and control tenant. Historical authority without a producer binding still requires separate reconciliation evidence.

### DW-796: Repair a retained tracked annotation scheduling acknowledgement after Dapr accepts it.

origin: migrated from the Story 30.4 round 7 review (R8-B8), 2026-11-15
location: src/Hexalith.Memories.Server/Activities/Cases/ScheduleAnnotationIngestionActivity.cs; src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs
source_spec: `spec-30-4-five-image-publication-contract.md`
severity: medium
reason: Preserved external ingestion change c4addf98c6a4017d54e0c3aaeb3b57a52f82bffa makes AdmitSourceInventoryActivity accept an existing matching tracked workflow but return only IngestionInput. ScheduleAnnotationIngestionActivity then re-enters payload preparation, leaves Scheduling unchanged and calls ScheduleNewWorkflowAsync; DaprIngestionWorkflowScheduler instead repairs tracking/Scheduled state and returns for the accepted workflow. Owner: ingestion/workspace maintainer Jérôme Piquot. Consequence: an annotation activity retry after a lost scheduling acknowledgement can repeat a remote schedule and fail or reuse existing workflow authority; no annotation retry-safety credit is claimed. Reopen trigger: owning ingestion work adds an actual Dapr annotation lost-acknowledgement regression, demonstrates one accepted execution with repaired scheduling state and persisted source/output/history end-state, and verifies fence/identity refusals remain intact. This is outside the five-image publication intent and does not activate another story.
status: done 2026-11-28
archived: 2026-11-29
resolution: 9bd564d48ecd3b31da318ebfe4375fe894116c77 — Initial and recovered acknowledgements verify the exact admission and source fence. Active and completed accepted children survived lost responses without duplicate scheduling or payload recreation. Five live nightly cases and 29 Server cases passed, including normal acknowledgement, fenced refusal and a stable already-acknowledged replay.

### DW-778: Verify the NuGet repository-signing ZIP-entry identity rule against real retained and nuget.org-served bytes.

origin: migrated from attended ledger ('Deferred from: Story 30.5 remaining prerequisites and validation (2026-11-15)'), 2026-11-28
location: docs/dev/release-runbook.md
source_spec: `_bmad-output/implementation-artifacts/spec-30-5-partial-release-recovery.md`
severity: medium
reason: Offline fixtures compare every original ZIP entry and permit only repository `.signature.p7s` addition; they are no live NuGet compatibility proof. Owner: Jérôme Piquot. Consequence: live signing compatibility remains unverified and no live recovery credit is claimed. Reopen trigger: an authorized read-only download comparison of a real retained nupkg with its nuget.org-served counterpart retains exact hashes and entry differences proving the rule; any mismatch requires an owner-reviewed identity decision.
status: done 2026-11-28
archived: 2026-11-29
resolution: 57ff19d1dd376002b3c6bacae47501760c644cdc (follow-up 679f0617f071dc12e61d7963ecdf91c3f3db812a) — An immutable v4.1.4 release receipt binds the retained Contracts package. Independent ZIP readers, the production comparator, and NuGet signature verification confirmed identical original entries and the repository signature as the sole added entry.

### DW-731: Sixty untagged IntegrationTests source methods have no automatic CI lane

location: tests/Hexalith.Memories.IntegrationTests; tools/integration-fast-required-surfaces.txt
- ID: 30.8-UNTAGGED-INTEGRATION
status: done 2026-11-28
archived: 2026-11-29
resolution: 448ac4b8b6a51de160d25d6d3b5416e926828283 — The exact hosted selector ran all 145 formerly omitted cases across eight classes. All 735 discovery identities matched TRX, with 731 passes and four existing skips. Removing either predecessor proof failed the coverage check.
note: 2026-11-27 — Skipped. Automatic integration selection requires its own lane qualification, including the flaky producer case and exact discovered-versus-executed identities. Hosted lane ownership remains with Hexalith.CiCd.
- Source story: 30.8 — Restore the orphaned Integration tests and guard CI lane selection
- Target artifact: `tests/Hexalith.Memories.IntegrationTests/Fixtures/OllamaOidcFakeServerTests.cs` (11 methods), `Fixtures/PublicSurfaceStabilityTests.cs` (5), `Ingestion/InventoryWirePaginationIntegrationTests.cs` (1), `Ingestion/MemoryErasureProcessProtocolTests.cs` (5), `Ingestion/ReferencedSourceProducerIntegrationTests.cs` (4), `Ingestion/SourceInventoryProducerIntegrationTests.cs` (17), `Ingestion/TenantIngestionLifecycleIntegrationTests.cs` (5), `Ingestion/UnitOwnershipAuthorityIntegrationTests.cs` (12); all paths after the first share the IntegrationTests project root.
- Re-open trigger: The next story that touches any of those eight files or the integration-fast filter must review and assign their automatic CI lane, resolve the failing producer case, and shrink `CiTestInventoryTests.ReviewedUnselectedTests` as methods gain selection.
- Evidence: Baseline xUnit discovery across all ten Release-built projects at `dd422905e563d0c23b7232df910a0c41d82d7b03` found these 60 untagged source methods were never selected by a lane, including the retired runner. The six Testcontainers classes passed 117/118 expanded cases locally; `ReferencedSourceProducerIntegrationTests` fails non-deterministically in 1–3 cases per run, always including `FailedReingestionCopiesPriorSourceAndReconcilesOnlyTheNewOwnerAcrossRestart(failBeforeScheduling: True, storedOwner: "foreign")`. `OllamaOidcFakeServerTests` needs the Aspire fixture; `PublicSurfaceStabilityTests` has no fixture. Story 30.8 preserves these sources and registers exact per-file counts in `UnselectedTests_MatchTheReviewedRegister`; tagging them before resolving the failure would not be earned coverage. Owner: Murat. Consequence: these 60 methods remain outside automatic CI until the trigger is handled. The inert pipe-worker entry point and opt-in CLI benchmark are separate design exclusions, not part of this debt.

**2026-11-20 priority update.** The PR filter selects 492 of 638 expanded integration cases on `11343d16b968`. The 146 omissions include all 55 source-inventory producer cases and all 13 tenant-ingestion lifecycle cases. The historical 60 above counts source methods. Prioritize this work for the next integration-lane change. Resolve the known flaky producer case, and compare discovered test identities with the union of executed lane results. Owner: Murat. Reproduction commands are in the [audit course correction](../planning-artifacts/sprint-change-proposal-2026-11-20.md).

### DW-737: Set a byte budget for individual stored values displayed in tenant isolation evidence.

origin: migrated from legacy ledger on 2026-11-24
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
source_spec: _bmad-output/implementation-artifacts/spec-five-deferred-tenant-isolation-diagnostics.md
reason: Sampling bounds the number of findings. A single unusually large key or stored tenant marker can still dominate the response. Define a display form that preserves evidence and lets operators identify affected keys.
status: done 2026-11-24
archived: 2026-11-29
resolution: Oversized and non-UTF-8 key or stored tenant-marker references use a Unicode-safe prefix and SHA256 of the original Redis bytes. Focused tests verify the 256-byte budget, both scan axes, and remediation. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-738: Inspect surviving syntactic keys when the tenant index is missing and Redis is reachable.

origin: migrated from legacy ledger on 2026-11-24
location: tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs
source_spec: _bmad-output/implementation-artifacts/spec-five-deferred-tenant-isolation-diagnostics.md
reason: The missing-index branch returns provisioning guidance before the prefix scan. Existing hashes can still need provenance review before the index is recreated.
prior-evidence: 2026-11-23 — VerifyAsync_MissingSyntacticIndex_RetainsSurvivingKeyFindings proves the tenant prefix is scanned after the index disappears and that partial evidence survives a backend timeout.
status: done 2026-11-24
archived: 2026-11-29
resolution: VerifyAsync_MissingSyntacticIndex_RetainsSurvivingKeyFindings passed for complete and interrupted scans. The previously implemented scan and its partial evidence were verified on this source. See spec-ten-deferred-tenant-isolation-evidence.md.

### DW-741: Refuse Bash test results paths that resolve to the repository root.

origin: migrated from attended ledger ("Deferred from the 2026-11-20 repository audit"), 2026-11-27
location: tools/test.sh; tests/tooling/integration_fast_coverage/test_runner_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-integration-tooling.md`
severity: critical
reason: Independent review reproduced the pre-existing defect in a disposable copy. A dot-only results path passes the relative-path guard and lets report cleanup remove the checkout. Match the PowerShell wrapper's strict descendant check.
status: done 2026-11-27
archived: 2026-11-29
resolution: a357e0ed0dbb4772b4053f48e2160158b5fcacf2 — The runner requires a strict physical descendant before cleanup. The 14-case tooling suite accepted valid nested paths and rejected five unsafe aliases.

### DW-743: Preserve Bash test failure details when dotnet exits without writing TRX.

origin: migrated from attended ledger ("Deferred from the 2026-11-20 repository audit"), 2026-11-27
location: tools/test.sh; tests/tooling/integration_fast_coverage/test_runner_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-integration-tooling.md`
severity: medium
reason: When dotnet fails before emitting the report, the pre-existing Bash report loop raises a missing-file error before reporting the native test process status. Preserve both the failure status and report diagnostics where a report exists.
status: done 2026-11-27
archived: 2026-11-29
resolution: 7f546eccb050674c5ccf65f5cea808431d38a234 — The Bash wrapper preserves the native error status and available reports. All 18 focused tooling tests passed, including absent and malformed reports.

### DW-775: Represent literal Git filenames in the story review-readiness File List.

origin: migrated from attended ledger ('Deferred from: review of spec-ten-deferred-story-scope-hooks.md (2026-11-24)'), 2026-11-28
location: tools/check-story-review-readiness.py; CONTRIBUTING.md; tests/tooling/story_review_readiness/story_artifact_resolution_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-ten-deferred-story-scope-hooks.md`
severity: medium
reason: A disposable repository proved C1 cannot represent a filename containing a literal newline or backslash, even when File Scope authorizes the parent glob. The Markdown path grammar needs a lossless representation for that case.
status: done 2026-11-28
archived: 2026-11-29
resolution: b7f49e3396b5008508a075e4edece5c2d6a41046 — Canonical JSON path bullets preserve exact Git path identities in File List and Exclusions. All 15 local readiness tests and 22 story-scope controls passed.

### DW-745: Share one AppHost Redis readiness probe per Redis allocation cycle instead of one probe loop per starting resource.

origin: migrated from attended ledger ("Deferred from review of spec-seven-ordered-deferred-items.md (2026-11-24)"), 2026-11-27
location: src/Hexalith.Memories.AppHost/Program.cs; src/Hexalith.Memories.AppHost/RedisReadinessGate.cs; tests/Hexalith.Memories.IntegrationTests/Fixtures/AppHostComponentFileOrderingTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-seven-ordered-deferred-items.md`
severity: medium
reason: The BeforeResourceStartedEvent handler in src/Hexalith.Memories.AppHost/Program.cs runs WaitForRedisPingAsync separately for each Redis-consuming project and its Dapr CLI resource, up to eight concurrent loops. DW-419 spaced each loop out but did not reduce their number. The handler could await one shared readiness task, as it already shares the component rewrite signal.
status: done 2026-11-27
archived: 2026-11-29
resolution: 81a2e6efb340cd0a3cce3e98793c146156331ca6 (follow-up 2b97916624e94781d85f0b75ef169b5c5aec398b) — Redis consumers share one readiness probe per resource start. Four gate tests and an in-place Redis/MCP restart verified generation isolation and component rewrite.

### DW-797: Require keyed Redis authority for all graph indexing activity callers.

origin: migrated from review of spec-seven-ordered-deferred-items.md, 2026-11-24
location: src/Hexalith.Memories.Server/Activities/Indexing/IndexGraphActivity.cs; tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantIngestionLifecycleIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-seven-ordered-deferred-items.md`
reason: IndexGraphActivity keeps a public constructor without the keyed "redis" connection and then skips TenantIngestionOwnership.BeginOperationAsync. The server host always registers that connection, so the guard runs today, but a host without it would silently create the unguarded activity, the pattern DW-400 removed from the embedding activities.
status: done 2026-11-28
archived: 2026-11-29
resolution: fa45ad3a2df7f5b010f19dc5732d0818680bcacd — Graph indexing requires the keyed Redis connection and retains tenant write authority before mutation. Fifteen Server and 78 live integration cases passed. Identical unit and case IDs could be written for the active control tenant while the fenced tenant produced no graph data.

### DW-744: Make the nightly PipelinePersistenceIntegrationTests topology restart reliable when restarted container host ports are slow to become reachable.

origin: migrated from attended ledger ("Deferred from review of spec-seven-ordered-deferred-items.md (2026-11-24)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs; tests/Hexalith.Memories.Integration.NightlyTests/Ingestion/PipelinePersistenceIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-seven-ordered-deferred-items.md`
severity: medium
reason: On 2026-11-24 the restart class failed in five of ten runs (four of nine isolated runs) on a host with load average 26 to 33. The AppHost Redis probe timed out against the restarted host port, or the restarted server failed its startup FalkorDB connection in ServiceDefaults ConnectRequiredMultiplexer and /alive never became ready. The same cases passed on unchanged sources in other runs, and the previous batch recorded the same restart timeout. Capture the DCP proxy and container port state at the restart boundary to separate a host-port forwarding delay from a fixture ordering defect.
status: done 2026-11-27
archived: 2026-11-29
resolution: a763f11369aac03472ffe39d089c9dd90755f303 — The remaining restart diagnostic records backend allocation and bounded listener status without replacing the original error. All 62 fixture cases and the live restart passed.
note: 2026-11-25 — Aspire reported an active Redis container disappearing during an isolated restart-class run, followed by Dapr state-store I/O timeouts. All originally failing nightly tests passed across the class reruns and three method-level reruns with dedicated loopback placement and scheduler services. The cause of the shared-host removal is still open. See spec-seven-deferred-evidence-cockpit.md.

### DW-740: Include annotation child ingestion in the replay-safety drain.

origin: code review of spec-six-deferred-telemetry-and-recovery.md, 2026-11-25
location: src/Hexalith.Memories.Server/Workflows/AnnotationProjectionWorkflow.cs; src/Hexalith.Memories.Server/Hosting/WorkflowReplaySafetyHostedService.cs
source_spec: spec-six-deferred-telemetry-and-recovery.md
severity: medium
reason: AnnotationProjectionWorkflow invokes IngestionWorkflow directly as a child, bypassing the scheduler that tracks workflow instance IDs. After the legacy drain is confirmed, the startup gate can miss an active annotation child. Track that entry point without changing existing workflow history replay.
status: done 2026-11-27
archived: 2026-11-29
resolution: The replay-safety drain accounts for annotation child ingestion while preserving the existing workflow history.

### DW-766: Propagate the tenant verifier’s lookup deadline into the Dapr embedding configuration actor read.

origin: migrated from attended ledger ('Deferred from the review of the six-item bootstrap, graph, and mapping batch (2026-11-27)'), 2026-11-28
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs; tests/Hexalith.Memories.Server.Tests/Ingestion/CancellationTrackingActorHandler.cs; tests/Hexalith.Memories.Server.Tests/Ingestion/TenantEmbeddingConfigProviderTests.cs; tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs; _bmad-output/implementation-artifacts/spec-dw-766-tenant-verifier-deadline.md
source_spec: `_bmad-output/implementation-artifacts/spec-six-deferred-bootstrap-graph-and-mapping.md`
severity: medium
reason: The verifier applies its deadline to its own wait while the actor receives the caller token. Add a controlled live state read to verify deadline propagation across both Dapr hops and verify that an expired result cannot fill the cache.
status: done 2026-11-28
archived: 2026-11-29
resolution: 51ed43854b3ac31a65054ace33842185e43bbb8a — The verifier propagates its deadline and caller cancellation through the typed Dapr actor request. All 176 focused tests and three focused Release checks passed, including foreign-marker rejection without mutation. An isolated Dapr 1.19.1 run observed cancellation at both HTTP hops and verified that a fresh follow-up filled the cache.

### DW-777: Verify and document first-index creation during mixed-version Memories rollouts.

origin: migrated from attended ledger ('Deferred from the review of the six-item bootstrap, graph, and mapping batch (2026-11-27)'), 2026-11-28
location: docs/operations/upgrade-migration.md; tests/Hexalith.Memories.IntegrationTests/EventStore/DaprStateStoreLiveSidecarTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-six-deferred-bootstrap-graph-and-mapping.md`
severity: medium
reason: Dapr Redis 1.19.1 rejects missing-ETag updates to rows marked FirstWrite. A running pre-fix writer can still create an index without the marker between an upgraded writer’s read and creation attempt. Existing rows with an ETag still use compare-and-save. Settle safe initialization while both versions can receive writes.
status: done 2026-11-28
archived: 2026-11-29
resolution: 2b9e49bcf079034ffa12c59a20f523fff4dfb6a8 (follow-up f787262af2a6994cbd6fcef9c7f4a38fdb124737) — The live Dapr/Redis cases confirmed the mixed-writer failure and the ETag controls. The upgrade runbook records the paused-writer cutover and persisted canary. Thirteen live cases and ten runbook checks passed.

### DW-747: Diagnose intermittent Redis startup timeouts in the isolated Ollama integration fixture.

origin: migrated from attended ledger ("Deferred from full test verification of the six-item batch (2026-11-27)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs; tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixtureTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-six-deferred-bootstrap-graph-and-mapping.md`
severity: medium
reason: The full fast suite recorded a two-minute timeout waiting for the AppHost Redis host port before the Ollama proof started. A single fresh focused rerun completed the same proof successfully. Investigate port readiness and collect the Redis allocation and resource states when it recurs.
status: done 2026-11-27
archived: 2026-11-29
resolution: 0a07d08bbe5e445aeabd3470f9b61aa9339f6f62 — Failed Ollama startup captures Redis state and loopback reachability before disposal. All 64 fixture cases and the live Ollama proof passed.

### DW-748: Diagnose intermittent OpenBao loopback startup timeouts in the embedding-provider failure fixture.

origin: migrated from attended ledger ("Deferred from full verification of the six-item purge and verification batch (2026-11-27)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs; tests/Hexalith.Memories.IntegrationTests/Ingestion/EmbeddingProviderFailureIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-six-deferred-purge-and-verification.md`
severity: medium
reason: The full fast run timed out initializing OpenBao before `HybridSearch_WhenQueryEmbeddingFails_DegradesOnlySemanticAndRecoversAsync` entered its test body. An isolated execution passed on the same revision. Capture DCP OpenBao allocation and listener state if startup times out again.
status: done 2026-11-27
archived: 2026-11-29
resolution: 9d6189453b553924e0c2940dd552d2d4c91f0d04 (follow-up ed0945e2ee331b8840af2967b41a609d6e286083) — Failed Ollama startup records OpenBao allocation and bounded loopback reachability. All 65 fixture cases and the live hybrid-search recovery proof passed.

### DW-742: Bound and diagnose the disposable Redis startup wait in the deep-window syntactic search tests.

origin: migrated from attended ledger ("Deferred from full verification of the six-item purge and verification batch (2026-11-27)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/RedisStackFixture.cs; tests/Hexalith.Memories.IntegrationTests/Search/SyntacticSearchIntegrationTests.Fast.cs
source_spec: `_bmad-output/implementation-artifacts/spec-six-deferred-purge-and-verification.md`
severity: high
reason: In the full fast run the published port refused connections and Testcontainers stayed in Docker's exit-code wait even though the owned Redis container was running. Stopping that container let the suite continue. All four `SearchAsync_DeepWindowBeyondAggregateCap_ShouldRejectPartialSuccess` cases passed in an isolated execution on the same revision.
status: done 2026-11-27
archived: 2026-11-29
resolution: 0aa7a573e515c97c205ce477f5c1b1c434b3b726 (follow-up 1e42eda6b5b60f00ee50b4c47539bc405b2da01d) — Owned Redis startup now uses cancellable Docker allocation and a bounded real handshake. Three startup cases and six live Redis cases passed.

### DW-746: Diagnose intermittent subprocess timeouts in the C1.16 tooling bounds fixture.

origin: migrated from attended ledger ("Deferred from full verification of the six-item purge and verification batch (2026-11-27)"), 2026-11-27
location: tests/tooling/access_telemetry_c1/gate_c1_16_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-six-deferred-purge-and-verification.md`
severity: medium
reason: `test_literal_credentials_process_failures_timeouts_and_output_bounds_are_safe` exceeded its PowerShell outer subprocess deadline during the parallel tooling run. The same test passed in an isolated invocation on the final product revision. Preserve the existing timeout assertions while investigating the harness launch and termination path.
status: done 2026-11-27
archived: 2026-11-29
resolution: 8e9fa49cf28b86d96233c9ce67639656ea92e4c2 — The harness computes a capture budget from the sequential observations. The regression exceeded the former outer deadline and passed with the existing subprocess and credential checks.

### DW-751: Restrict test-results cleanup to runner-owned output directories.

origin: migrated from attended ledger ("Deferred from review of test execution reliability (2026-11-27)"), 2026-11-27
location: tools/test.sh; tools/test.ps1; tests/tooling/integration_fast_coverage/test_runner_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: high
reason: The strict descendant check prevents checkout-root cleanup. An existing tracked descendant selected explicitly still enters recursive cleanup. Add ownership verification that preserves supported report locations.
status: done 2026-11-27
archived: 2026-11-29
resolution: f72878f958edc58ec37ef0040cef90e00d6e2926 (follow-up 15ad6120afd63817e3735461286ec3f95a9501a7) — The wrappers claim new or empty results roots with a shared ownership marker and refuse source, Git metadata and unowned report directories. The 21-case Bash and PowerShell tooling run verified nested paths, stale report removal and refusal before cleanup.

### DW-752: Keep Bash results cleanup anchored to the validated directory when parent links change.

origin: migrated from attended ledger ("Deferred from review of test execution reliability (2026-11-27)"), 2026-11-27
location: tools/test.sh; tests/tooling/integration_fast_coverage/test_runner_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: medium
reason: The path is resolved for containment before cleanup. Concurrent replacement of an intermediate parent can redirect raw-path deletion. Use a descriptor-anchored operation and verify safe replacement handling.
status: done 2026-11-27
archived: 2026-11-29
resolution: 6cecc43e36f4195f1d3a7b9bd0843097c6dfa4a8 — Bash anchors ownership and cleanup to opened directories. A controlled replacement of an intermediate parent preserves the unrelated file and aborts before dotnet. All 22 tooling cases and a Python 3.9 Bash lane passed.

### DW-755: Reap child processes when the C1.16 test harness capture watchdog expires.

origin: migrated from attended ledger ("Deferred from review of test execution reliability (2026-11-27)"), 2026-11-27
location: tests/tooling/access_telemetry_c1/gate_c1_16_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: medium
reason: The outer subprocess watchdog stops PowerShell. Exercise forced expiry with a child still running and verify the caller waits for the complete owned process tree before deleting the workspace.
status: done 2026-11-27
archived: 2026-11-29
resolution: b751cac9dd9f125aad66f0f972932ad83a80d8b4 (follow-up 6abc5f46b8b5e68cf98a6e81c7ca22afee886e53) — The watchdog terminates the capture process group and reaps its descendants before temporary files are removed. All 22 C1.16 cases passed on Linux. The forced-expiry, caller interruption and exited-leader checks proved descendant reaping and preserved redacted timeout diagnostics.

### DW-759: Exercise backend diagnostics on a deliberately failed full Aspire startup and restart.

origin: migrated from attended ledger ("Deferred from review of test execution reliability (2026-11-27)"), 2026-11-27
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs; tests/Hexalith.Memories.Integration.NightlyTests/Fixtures/AspireIngestionPipelineFailureIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: medium
reason: The diagnostic helpers passed simulated endpoint failures and the live topologies passed normal startup. Inject a controlled failure at both full fixture boundaries to prove the original error retains pre-cleanup port evidence.
status: done 2026-11-27
archived: 2026-11-29
resolution: 17d986b3e0951dcbf166d946847895a964186c8f (follow-up 966f16b73bb88b0ff4f2b776edd0961b3b34b99a) — Two live failure cases proved exception identity and exact pre-disposal backend port evidence, followed by owned host, OpenBao container, volume and configuration cleanup. The successful full restart control and 67 helper tests also passed.

### DW-761: Anchor PowerShell test-results cleanup to the directory that passed ownership validation.

origin: migrated from attended ledger ('Deferred from the review of test runner and fixture reliability (2026-11-27)'), 2026-11-28
location: tools/test.ps1; tools/prepare-test-results.ps1; tools/prepare-test-results.py; tests/tooling/integration_fast_coverage/test_runner_test.py; CONTRIBUTING.md
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: high
reason: The ownership marker and recursive deletion are separate pathname operations. A concurrent parent replacement can redirect cleanup. Verify that an unrelated destination survives replacement on the PowerShell platforms supported by the runner.
status: done 2026-11-28
archived: 2026-11-29
resolution: 0f2c57146a071882a07a6dc40901f8110135257f — Handle-relative cleanup preserves unrelated files during parent or destination replacement. Linux tooling passed 27 tests; the native Windows regression and report/coverage smoke passed separately. The WSL UNC redirector is refused before cleanup.

### DW-762: Keep Bash report generation bound to the verified results destination after cleanup.

origin: migrated from attended ledger ('Deferred from the review of test runner and fixture reliability (2026-11-27)'), 2026-11-28
location: tools/test.sh; tests/tooling/integration_fast_coverage/test_runner_test.py; tools/prepare-test-results.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: medium
reason: DW-752 anchors recursive cleanup to opened directories. The harness closes those handles before invoking dotnet and later uses pathname-based reports. Test a parent replacement during the handoff before adopting a safe output transfer.
status: done 2026-11-28
archived: 2026-11-29
resolution: fc39c9dfb8d3a91935f47c34bb2dc1610483c55d — Verified destination descriptors stay open through private staging, validation and publication. The runner passed 18 cases with one platform skip, both Python runtimes passed 13 Bash cases, and a real .NET run verified TRX, Cobertura and attachment layout. Review fixes eb36d016 passed focused checks.

### DW-763: Coordinate simultaneous wrapper invocations that select one results directory.

origin: migrated from attended ledger ('Deferred from the review of test runner and fixture reliability (2026-11-27)'), 2026-11-28
location: tools/test.sh; tools/test.ps1; tests/tooling/integration_fast_coverage/test_runner_test.py; tools/prepare-test-results.py; tools/prepare-test-results.ps1
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: medium
reason: The ownership marker allows repeated use of a directory and carries no active-run lease. Simultaneous Bash or PowerShell executions can clear each other's report files. Preserve repeatable and mixed-wrapper use while testing same-destination overlap.
status: done 2026-11-28
archived: 2026-11-29
resolution: 24188883e8f1c391ce24464556bd0ebcf1f4e459 — Bash and PowerShell hold a destination lease through private staging and report publication. Linux tooling passed 36 cases, two Windows-only cases passed natively, and mixed Windows/WSL overlap, reuse and hard-kill recovery were verified. Review fixes eb36d016, 9692ad82 passed focused checks.

### DW-764: Bound the Dapr setup commands that precede the service readiness check.

origin: migrated from attended ledger ('Deferred from the review of test runner and fixture reliability (2026-11-27)'), 2026-11-28
location: tools/init-dapr-runtime.sh; tests/tooling/integration_fast_coverage/dapr_runtime_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-reliability.md`
severity: medium
reason: DW-753 bounds the readiness phase and retry attempts. Slim installation and Docker client commands can still consume the enclosing job deadline if they stall. Qualify command timeouts against a deliberately stalled fake launcher without changing cleanup ownership.
status: done 2026-11-28
archived: 2026-11-29
resolution: a6a277ff6fc794a8d408b6bfb783f59bc7bee6cd — Slim install and pre-readiness Docker commands use per-operation budgets and owned process-group cleanup. Six focused cases passed with both timeout implementations. The broader tooling run passed 39 cases with two Windows-only skips. Review fixes 7ca91333 passed focused checks.

### DW-771: Protect active test runs when results directories overlap by ancestry.

origin: migrated from attended ledger ('Deferred from review of test execution and verification follow-ups (2026-11-28)'), 2026-11-28
location: tools/prepare-test-results.py; tests/tooling/integration_fast_coverage/test_runner_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-and-verification-follow-ups.md`
severity: high
reason: A run that owns reports can recursively remove reports/child while a separate POSIX invocation holds the child directory lease. Verify safe behavior in both start orders without changing same-directory lease semantics.
status: done 2026-11-28
archived: 2026-11-29
resolution: b37b7ca87aa4d8b38c1ff45c2eef0f78fadc1ffb — Shared POSIX ancestor leases and an exclusive destination lease prevent damage in both overlap orders and allow disjoint runs. The focused suite passed 27 tests and the NTFS WSL-to-WSL probe passed. Native and mixed execution follow-up is DW-780.

### DW-772: Preserve PowerShell test failures when TRX or Cobertura output is missing.

origin: migrated from attended ledger ('Deferred from review of test execution and verification follow-ups (2026-11-28)'), 2026-11-28
location: tools/test.ps1; tests/tooling/integration_fast_coverage/test_runner_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-and-verification-follow-ups.md`
severity: medium
reason: PowerShell validates expected reports before reporting the native test failure. A dotnet exit of 37 with no TRX is reported as a missing-TRX error. Preserve available diagnostics and validate a successful run's report requirements.
status: done 2026-11-28
archived: 2026-11-29
resolution: 7073b4ea5767cfc010409f07296b87223c17294e (follow-up 453c7b0a5e41468b3e04820b2aa5fbcbd97a73df, 10cc6518188e715c66a527fddda4f4cef2ff0661) — The wrapper retains the native failure and publishes partial evidence. Successful results require valid XML and real TRX counters, and explicitly failed TRX cannot pass. Focused Linux and native Windows regressions passed.

### DW-773: Distinguish absent Dapr containers from Docker pre-cleanup failures.

origin: migrated from attended ledger ('Deferred from review of test execution and verification follow-ups (2026-11-28)'), 2026-11-28
location: tools/init-dapr-runtime.sh; tests/tooling/integration_fast_coverage/dapr_runtime_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-deferred-test-execution-and-verification-follow-ups.md`
severity: medium
reason: The bootstrap tolerates non-timeout docker rm failures for absent containers. It also discards daemon and permission failures. Preserve legitimate first-run behavior and retain operational diagnostics when cleanup fails.
status: done 2026-11-28
archived: 2026-11-29
resolution: c546d436a042e38f099050f45fc2a86eee95f2d0 (follow-up c78d08f0bd0d66d83b4b633049fdc0c454837434) — Exact legacy absence is tolerated, and other failures preserve Docker diagnostics and stop startup. A fault-injected EXIT cleanup retains the primary status. All 12 Dapr tooling tests and an isolated Docker CLI protocol probe passed.

### DW-780: Protect active overlapping results runs on native Windows and mixed Windows/WSL checkouts.

origin: focused review of DW-771, 2026-11-28
location: tools/prepare-test-results.ps1; tools/prepare-test-results.py; tests/tooling/integration_fast_coverage/test_runner_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-dw-771-results-ancestry.md`
severity: high
reason: On NTFS a native or mixed descendant can occupy an active ancestor's report path. A native Windows ancestor also deleted a WSL descendant's sentinel before refusing. Verify fail-before-cleanup in both start orders with native and mixed ownership, preserve same-directory lease behavior and independently usable sibling destinations, and exercise recovery after the owning process exits.
status: done 2026-11-28
archived: 2026-11-29
resolution: b567eaa10bfb8c36c15827bc84541504a4699585 — Native Windows and WSL coordinate ancestor and destination leases on NTFS. Native and mixed regression runs verified both ancestry orders, same destinations, sibling destinations and abrupt owner exit.

### DW-786: Document the non-CSI restore and Dapr upgrade procedure

origin: Story 31.2 November 28 rollout-spec review (Blind 19), 2026-11-28
location: docs/operations/backup-restore.md; docs/operations/upgrade-migration.md
source_spec: `_bmad-output/implementation-artifacts/spec-31-2-runtime-dapr-secret-store-migration-2.md`
severity: medium
reason: Restores from `includeClusterResources: false` backups, including the `forgejo-hourly` schedule, keep spec.volumeName and stay Pending unless a resource modifier removes it, and a stuck Restore needed a Velero Deployment restart. `dapr upgrade` resets chart values and passes the trust bundle as release values, so the upgrade used Helm with derived values. The deny-all intake pause blocked the MCP upstream check. Document the recovery and upgrade lessons before repeating this maintenance procedure. Owners: Platform Operations and Memories Maintainer.
status: done 2026-11-29
archived: 2026-11-29
resolution: 85c4b4d829d636f554a0a07cb6bb54f768602a13 — Documented the approved non-CSI Velero rehearsal, scoped PVC rebinding, stalled restore recovery, and explicit-values Helm upgrade with the MCP health path preserved. All ten runbook tests passed. Mocked commands refused an empty or source rehearsal namespace before invoking Kubernetes or Velero. Review follow-up 0387c857edd418cfd458e3e2ca39f15d820c13fe.

### DW-789: Align Redis and FalkorDB startup probes with password newline handling

origin: Story 31.2 November 28 Option B restore and sole-owner decision D6, 2026-11-28
location: Redis and FalkorDB startup probe definitions in deploy/kubernetes/base
source_spec: `_bmad-output/implementation-artifacts/spec-31-2-runtime-dapr-secret-store-migration-2.md`
severity: medium
reason: The synthetic password files ended in a newline. The startup probes included the newline and --requirepass dropped it, so startup checks failed while parity succeeded with a trimmed password. A rotation can reproduce the failure. Reopen at the next restore rehearsal or before rotating these Secrets. Owners: Platform Operations and Memories Maintainer.
status: done 2026-11-29
archived: 2026-11-29
resolution: 9479e9a4bb1a6774c899c4f0c5a77731636bb34c — Aligned Redis and FalkorDB startup, readiness, and liveness authentication with image entrypoint trailing-LF handling. All six render regressions failed on the baseline and passed on the fix. Forty-eight checks passed against the pinned images, including wrong credentials and CR preservation. Base, qualification, and production overlays rendered.

### DW-792: Consolidate Epic 31 deployment test structural debt and OpenBao constant duplication

origin: Epic 31 retrospective A8 (F7, F8, F9), 2026-11-28
location: tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs; tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs; tests/tooling/runtime_secret_store/fail_closed.py
source_spec: `_bmad-output/implementation-artifacts/epic-31-retro-2026-11-28.md`
severity: low
reason: Consolidate the nine duplicated Deployment `ResolveRepoRoot`/`ReadRepoFile` helpers onto `RepositoryRootLocator`, split `OpenBaoPlatformDocumentationTests` (2,829 lines across four partial files) into cohesive validator/test types, standardize Deployment YAML assertions on `YamlDotNet`, unify scattered OpenBao image and KV-prefix constants (linked to `epic-29-retro-item-85`), harden `fail_closed.py` ephemeral-port allocation, and keep future story/evidence artifacts concise per `hexalith-llm-instructions.md:365-366`. Reopen trigger: next edit to `OpenBaoPlatformDocumentationTests` or `ProductionDeploymentArtifactsTests`. Owners: Winston, Amelia.
status: done 2026-11-29
archived: 2026-11-29
resolution: eb6bfaa54e4c80c6eb092ed7e8b04f3b233adf82 — Consolidated deployment repository lookup, YAML assertions, and OpenBao evidence checks while preserving existing test methods and approved manifest bytes. AppHost and tools share image and KV pins with malformed-input refusal. Local daprd retries confirmed allocated-port conflicts. Focused tests and mutations proved registry reference enforcement, Secret refusal, and both fail-closed store cases. Review follow-up dacd58c20e757f0dce77e5d2f31c4267f94c20da.

### DW-1: `ID:` — unique entry id, exactly as referenced elsewhere (e.g. `12.4-RV6`,

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `ID:` — unique entry id, exactly as referenced elsewhere (e.g. `12.4-RV6`, `S11-FX`, `13.6-RV1`). Tests match the field value as a verbatim token; partial prose mentions and near-matches such as `12x4-RV6` or `112.4-RV6` do not count.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-2: `Status:` — one of `open`, `resolved`, `accepted`, or `carried-forward`. The

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `Status:` — one of `open`, `resolved`, `accepted`, or `carried-forward`. The vocabulary is closed and lowercase. Synonyms such as `done`, `closed`, `fixed`, or `deferred-again` are not allowed and will fail validation.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-3: `Source story:` — the story key, retro key, or review pass that produced the

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `Source story:` — the story key, retro key, or review pass that produced the entry (for example `12-4-baseline-failures-sweep`).
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-4: `Target artifact:` — the repository-relative path or planning artifact the entry

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: tools/test-release.ps1
reason: - `Target artifact:` — the repository-relative path or planning artifact the entry targets. For release-lane baseline entries, this points at the consumer that owns the release filter (typically `tools/test-release.ps1` or a parser test).
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule for the release-test runner. Story 30.6 retired tools/test-release.ps1.
note: 2026-11-16 — Story 30.6 code review. Story 30.6 retired `tools/test-release.ps1` (D4), so no release-lane baseline consumer exists. The structured field contract (DW-1..DW-6) stays enforced by `DeferredWorkRegister_RealRepo_StructuredEntriesSatisfyFieldContract` in `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-5: `Re-open trigger:` — one sentence describing the event or evidence that would

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `Re-open trigger:` — one sentence describing the event or evidence that would re-open the entry. Required even for `resolved` and `accepted` so a future reviewer knows when the disposition no longer applies.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-6: One of `Evidence:` or `Rationale:` — `Evidence:` is required when `Status` is

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - One of `Evidence:` or `Rationale:` — `Evidence:` is required when `Status` is `resolved` and names the change (story, commit, test, or doc) that closes the risk; `Rationale:` is required when `Status` is `accepted` or `carried-forward` and explains why the risk remains intentionally.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-7: `open` — planned action is still needed.

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `open` — planned action is still needed.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-8: `resolved` — code, test, or documentation evidence shows the risk no longer

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `resolved` — code, test, or documentation evidence shows the risk no longer applies.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-9: `accepted` — the risk remains but is intentionally accepted with a written

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `accepted` — the risk remains but is intentionally accepted with a written rationale.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-10: `carried-forward` — the risk remains and has been moved to a named future

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: n/a
reason: - `carried-forward` — the risk remains and has been moved to a named future artifact, story, or trigger.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule as a backlog item. The rule is historical documentation.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-11: `Test:` — fully-qualified `Class.Method` name when the entry is paired with a

origin: migrated from legacy ledger ("Schema for Active Entries"), 2026-09-01
location: tools/test-release.ps1
reason: - `Test:` — fully-qualified `Class.Method` name when the entry is paired with a release-lane filter in `tools/test-release.ps1`. Required when `Target artifact` references the release-lane test script.
status: done 2026-12-01
archived: 2026-12-02
resolution: The legacy register migration imported a schema rule for the release-test runner. Story 30.6 retired tools/test-release.ps1.
note: 2026-11-16 — Story 30.6 code review. The `tools/test-release.ps1` release-lane pairing was retired with the runner (D4). The structured reader still recognises a legacy `Test:` field, but no current check pairs it with a release filter.
note: 2026-11-24 — Skipped. This is an imported schema rule with no standalone change to implement.

### DW-17: 20.5-A41-ACCESS-TELEMETRY-RETENTION: carried-forward. Audit finding A41 also requires a bounded retention/TTL policy for access telemetry. Story 20.5 implemented inbound request rate limiting and expanded mutating-operation audit emission, but retention is intentionally kept separate because access telemetry storage ownership and purge cadence need an operator-facing policy decision.

status: done 2026-11-01
archived: 2026-12-02
origin: migrated from legacy ledger ("Story 20.5 Deferred Retention Slice (2026-07-04)"), 2026-09-01
archived: 2026-11-23
note: 2026-11-30 — Current CI evidence for compensating control (2). In `test-unit-contract`, [`ProductionDeploymentArtifactsTests.ProductionOverlay_DisabledLifecycleIsInert`](../../tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs) checks that the rendered Production overlay pins `ACCESS_TELEMETRY_ENABLED=false`, the `unproven` profile hash, and zero replicas for both lifecycle Deployments and the PostgreSQL StatefulSet. In `integration-fast`, [`AccessTelemetryLifecycleIntegrationCheckpointTests.ProductionOverlay_RequiresUnprovenProfileToRemainDisabledAndLeavesPhysicalProofPending`](../../tests/Hexalith.Memories.IntegrationTests/Telemetry/AccessTelemetryLifecycleIntegrationCheckpointTests.cs) checks the disabled configuration and records physical proof as pending. The [archived DW-17 decision](deferred-work-archive.md) records the historical C1 tooling and CI line references. That suite is parked under DW-730. A41 remains resolved by accepted debt.

### DW-182: Story-10.x-McpAuthAnonymousDevBindAddress (A2). Bind-address invariant for the anonymous-dev gate — refuse to run when `Authentication:JwtBearer:Authority` AND `SigningKey` are both unset and the process binds a non-loopback address. The 10.2 wiring requires `Authority` OR `SigningKey` at startup (validator hard-fails otherwise), so the anonymous-dev path no longer exists; this defense-in-depth check is N/A unless the anonymous-dev path is reintroduced. Re-open trigger: any future story re-introducing an anonymous mode for development.

origin: migrated from legacy ledger ("Deferred from: Story 10.2 Token-Budget Responses & Authentication (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Story-10.x-McpAuthAnonymousDevBindAddress (A2).** Bind-address invariant for the anonymous-dev gate — refuse to run when `Authentication:JwtBearer:Authority` AND `SigningKey` are both unset and the process binds a non-loopback address. The 10.2 wiring requires `Authority` OR `SigningKey` at startup (validator hard-fails otherwise), so the anonymous-dev path no longer exists; this defense-in-depth check is N/A unless the anonymous-dev path is reintroduced. Re-open trigger: any future story re-introducing an anonymous mode for development.
status: done 2026-12-01
archived: 2026-12-02
resolution: Obsolete. ValidateMcpAuthenticationOptions requires JWT bearer Authority or SigningKey at startup. The anonymous development mode was removed.
note: 2026-11-24 — Skipped. Startup authentication already requires issuer credentials and the anonymous development mode was removed.

### DW-185: Story-10.x-McpTraceHopAssertion. `tests/Hexalith.Memories.IntegrationTests/Telemetry/AspireEndToEndTraceTests.cs` does not yet include an MCP-hop assertion — adding one is out of scope for 10.1 and tempting-but-fragile until 10.2 auth is wired (so the test does not need to mint bearer tokens). The MCP integration test (`McpServerIntegrationTests.CallSearchMemory_EndToEnd_ExecutesAcrossDaprHop`) covers a happy-path execution, but does NOT yet assert that the outbound trace contains a span resolving to the DAPR sidecar invocation path (`/v1.0/invoke/memories-server/method/*`). Re-open trigger: post-10.2 follow-up story or first observation that direct-HTTP regressions slip through.

origin: migrated from legacy ledger ("Deferred from: Story 10.1 MCP Server & Tool Registration (2026-04-25)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Telemetry/AspireEndToEndTraceTests.cs
reason: - **Story-10.x-McpTraceHopAssertion.** `tests/Hexalith.Memories.IntegrationTests/Telemetry/AspireEndToEndTraceTests.cs` does not yet include an MCP-hop assertion — adding one is out of scope for 10.1 and tempting-but-fragile until 10.2 auth is wired (so the test does not need to mint bearer tokens). The MCP integration test (`McpServerIntegrationTests.CallSearchMemory_EndToEnd_ExecutesAcrossDaprHop`) covers a happy-path execution, but does NOT yet assert that the outbound trace contains a span resolving to the DAPR sidecar invocation path (`/v1.0/invoke/memories-server/method/*`). **Re-open trigger:** post-10.2 follow-up story or first observation that direct-HTTP regressions slip through.
status: done 2026-12-01
archived: 2026-12-02
resolution: Superseded by DW-179. McpServerIntegrationTests.TraceHop_McpToServer_PreservesTraceparent verifies the live MCP-to-Server causal trace using the current Dapr invocation transport.
note: 2026-11-24 — Skipped. The existing fixture cannot attribute and export the outbound sidecar span to the same request without a cross-process trace harness.
note: 2026-11-28 — Skipped. The URL form in the entry is obsolete. The current MCP client uses the configured Dapr HTTP endpoint and a dapr-app-id routing header. DW-179 verifies the actual live causal trace.

### DW-215: F10: `IsStubBackfillMigration` atomic gate-write + backfill safety. Partial-commit risk after backfill if `MERGE SchemaMigration` throws. Defer to ops runbook monitoring; re-open if migration re-runs cause operator friction.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing committed-branch (2026-04-24)"), 2026-09-01
location: n/a
reason: - **F10 — `IsStubBackfillMigration` atomic gate-write + backfill safety.** Partial-commit risk after backfill if `MERGE SchemaMigration` throws. Defer to ops runbook monitoring; re-open if migration re-runs cause operator friction.
status: done 2026-12-01
archived: 2026-12-02
resolution: The graph writer lock serializes the marker check and commits the flag backfill with the completion marker. Five live tests passed on both pinned FalkorDB versions, including rollback, concurrent starts, and the untouched foreign graph. See [the atomic backfill verification](spec-dw-215-atomic-stub-backfill.md).
note: 2026-11-24 — Skipped. The recorded operator trigger is absent, and changing the graph migration requires an atomicity and retry proof on FalkorDB.

### DW-217: No transient/permanent exception classification for Kreuzberg errors

origin: migrated from legacy ledger ("Deferred from: code review of 1-3-content-extraction-via-kreuzberg (2026-03-28)"), 2026-09-01
location: n/a
reason: - **No transient/permanent exception classification for Kreuzberg errors** — AC4 is met (exceptions propagate for DAPR Workflow retry). However, permanent failures (corrupt files) will be retried indefinitely. Future work: classify KreuzbergValidationException as non-retriable, KreuzbergOcrException as retriable.
status: done 2026-12-01
archived: 2026-12-02
resolution: Patched workflows stop after invalid Kreuzberg input and retain configured retries for OCR and other extraction failures. Live Dapr verified one native validation attempt and zero persisted retries, and three OCR attempts and two persisted retries. Earlier histories retain their original retry path. See [the extraction retry verification](spec-dw-217-extraction-retry-classification.md).
note: 2026-11-24 — Skipped. Changing extraction retry behavior requires classifying provider failures while preserving deterministic workflow replay.
note: 2026-11-28 — Skipped. Dapr Workflow 1.19.1 offers no typed retry filter. The pinned SDK retried both actual Kreuzberg validation and typed OCR failures five times. The normal rolling Server deployment does not prevent old workers from replaying a new failure branch. A compatible SDK or verified versioned cutover is required.

### DW-222: Story transition rationale is comment-only and not machine-readable

origin: migrated from legacy ledger ("Deferred from: code review of 1-4-embedding-generation (2026-03-29)"), 2026-09-01
location: n/a
reason: - **Story transition rationale is comment-only and not machine-readable** — The sprint tracking update relies on a free-form YAML comment for rationale, so tooling cannot query or validate why a story moved between workflow states.
status: done 2026-11-30
archived: 2026-12-02
resolution: afc3ade948fbf8079503f861454c85eca5478dd2 records queryable, validated story transition rationale and preserves history on regeneration. The canonical registry and both regeneration modes passed after the timestamp fix in 8ca20b137efe46efa801cef08b2bc104f7727af4.
note: 2026-11-30 — Debug and Release builds and the full product test inventory passed on 8589a72f1845156914ec8161dbdeef8787a0adb2. Local runtime and release-fixture timeouts did not recur in the hosted runs. [CI](https://github.com/Hexalith/Hexalith.Memories/actions/runs/46472373641) and [Nightly Integration Tests](https://github.com/Hexalith/Hexalith.Memories/actions/runs/46473409681).
decision: 2026-09-06 Add evidence field — Add and validate a machine-readable transition-rationale field.
decision: 2026-09-06 Add evidence field — Add and validate a machine-readable transition-rationale field.
note: 2026-11-24 — Skipped. A machine-readable transition field requires a shared writer, schema migration, and consumer updates.

### DW-224: ValidateResult.IsValid/ErrorMessage is dead code on failure path

origin: migrated from legacy ledger ("Deferred from: code review of 1-6-ingestion-workflow-orchestration (2026-03-29)"), 2026-09-01
location: n/a
reason: - **ValidateResult.IsValid/ErrorMessage is dead code on failure path** — ValidateContentActivity throws exceptions for invalid input; the ValidateResult record is only used for the success path. Spec mandates this contract shape, so keeping as-is.
status: done 2026-12-01
archived: 2026-12-02
resolution: Obsolete as a cleanup item. ValidateContentActivity throws on invalid input. ValidateResult remains part of the persisted workflow activity result contract.
note: 2026-11-24 — Skipped. The result shape is prescribed by the existing workflow contract and may appear in historical payloads.

### DW-239: metadataQuery no length/content validation

origin: migrated from legacy ledger ("Deferred from: code review of 3-4-case-scoped-and-cross-case-search (2026-04-12)"), 2026-09-01
location: n/a
reason: - **metadataQuery no length/content validation** — The `metadataQuery` query parameter has no length limit or format validation at the endpoint level, unlike `sourceType` (enum-validated) and `caseId` (existence-checked). General input validation concern across all query parameters. [Program.cs:436]
status: done 2026-12-01
archived: 2026-12-02
resolution: REST search validates decoded metadata filters before case lookup or retrieval and preserves valid free text across the search paths. Sixty-six focused tests and the tenant-isolation evidence check passed. See [the metadata-query verification](spec-dw-239-metadata-query-validation.md).
note: 2026-11-24 — Skipped. The metadata filter is free text and has no agreed format or compatible length limit.
note: 2026-11-30 — Skipped during the bounded retrieval batch. The current metadata filter is free text. An agreed compatible bound or grammar is still needed.

### DW-279: Task 9.5 — `IngestionWorkflowReplaySafetyTests` (Tier 1).

origin: migrated from legacy ledger ("Deferred from: 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Task 9.5 — `IngestionWorkflowReplaySafetyTests` (Tier 1).** Simulates a 9.1-shape history replaying under 9.2 code. Requires fabricating a `durable-task` state snapshot — the SDK surface for this is undocumented. Document the failure mode as deterministic (it is) and rely on the runbook quiesce (AC #11) + `WorkflowReplaySafetyHostedService` startup gate (Task 5.9) as the combined mitigation.
status: done 2026-12-01
archived: 2026-12-02
resolution: Exact Story 9.1 and 9.2 workflow sources ran with Dapr Workflow SDK 1.17.6 on disposable Dapr 1.19.1. Same-version replay and fresh 9.2 ingestion completed. The sidecar refused the 9.2 replay at the committed IndexSemanticActivity operation 9, preserved the historical event digests and dispatched no new task. Restoring 9.1 completed the same instance. See [the DW-279 verification](spec-dw-279-historical-ingestion-replay.md).
note: 2026-11-24 — Skipped. There is no captured pre-9.2 durable-task history that can verify replay against the current workflow. A fabricated mock transcript cannot establish compatibility.

### DW-284: Risk-mapped guard tests that depend on integration topology

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Risk-mapped guard tests that depend on integration topology** — `DualEmbeddingLatencyTests` (Risk #2, P95 benchmark), `DaprConversationIntegrationTests.ApiSurfaceSmokeTest` (Risk #11), `GraphQueryBuilderTests.BuildMergeStubNode_OnExistingNonStub_DoesNotRegressIsStubFlag` (Risk #12 Tier-2 FalkorDB fixture), `EmbeddingInputReplaySafetyTests.PreNineTwoEmbeddingActivityHistory_ReplaysSuccessfully` (Risk #17). All bound to the Task 9.x integration-test deferral above.
status: done 2026-12-01
archived: 2026-12-02
resolution: Both active Redis vector aliases returned the expected documents for each of 50 Dapr events. With Conversation echo and fake embeddings, p50 was 294.3 ms and p95 was 392.2 ms. FalkorDB preserved the existing non-stub node fields after a late stub merge. The exact Story 9.2 worker completed the retained Story 9.1 embedding task with the default payload kind. See [the DW-284 verification](spec-dw-284-risk-mapped-guard-proof.md).
note: 2026-11-24 — Skipped. The risk bundle includes replay of a pre-9.2 activity history and a P95 workload baseline. No historical history fixture or controlled baseline is available. The conversation path has direct live coverage in DW-275.

### DW-328: W22. `PublicContractSerializationCoverageTests` uses name-suffix filter (`Validator`/`Defaults`/`Taxonomy`).

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tests/Hexalith.Memories.Contracts.Tests/V1/PublicContractSerializationCoverageTests.cs:54-58
reason: - **W22. `PublicContractSerializationCoverageTests` uses name-suffix filter (`Validator`/`Defaults`/`Taxonomy`).** Fragile but works today; replace with `[ExcludeFromContractCoverage]` attribute when a false-positive is observed. (`tests/Hexalith.Memories.Contracts.Tests/V1/PublicContractSerializationCoverageTests.cs:54-58`)
status: done 2026-12-01
archived: 2026-12-02
resolution: Serialization coverage discovers eligible public types by their CLR shape. All 618 contract tests passed, with all four disposable payloads bearing formerly excluded names detected by the mutation check. See [the coverage verification](spec-dw-328-public-contract-coverage.md).
note: 2026-11-24 — Skipped. No observed false positive meets the recorded trigger for changing the public contract coverage exclusions.

### DW-329: W23. `CiTestInventoryTests` uses `Contains` for workflow text.

origin: migrated from legacy ledger ("Deferred from: code review of stories 11-1 + 11-2 (2026-04-26)"), 2026-09-01
location: tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:66-68
reason: - **W23. `CiTestInventoryTests` uses `Contains` for workflow text.** Too permissive; a future workflow refactor adding another `dotnet test` step with the wrong arguments still passes the assertion. Replace with structural YAML parsing. (`tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs:66-68`)
status: done 2026-12-01
archived: 2026-12-02
resolution: Obsolete. Commit 39d1ad8b removed CiTestInventoryTests and the cited workflow-text assertion.
note: 2026-11-24 — Skipped. The cited CiTestInventoryTests file has been removed. The current CI ownership rules also prohibit tests that assert workflow YAML.
note: 2026-11-28 — Skipped. Obsolete. The workflow-text test was removed with the old inventory suite.

### DW-402: 15.3-RV10. `CompleteMigrationMarkerAsync` leaves stale `targetProvider/Model/Dimensions` on the active-marker key after `status=completed`.

origin: migrated from legacy ledger ("Deferred from: code review of 15-3-live-migration-coordination-policy (2026-05-14)"), 2026-09-01
location: targetProvider/Model/Dimensions
reason: - **15.3-RV10. `CompleteMigrationMarkerAsync` leaves stale `targetProvider/Model/Dimensions` on the active-marker key after `status=completed`.** `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs:217-223` — reader short-circuits on `status == completed` so no functional issue today; debugging hygiene only. Re-open trigger: a future code path reading the active-marker hash without checking `status` first, or an operator complaint that completed markers show contradictory target metadata.
status: done 2026-12-01
archived: 2026-12-02
resolution: Resume and completion write the selected target with the active marker status under the current Redis lease and preserve per-target history. The Redis Stack regressions confirmed the target guard, owner and generation refusal, tenant isolation and completed marker fields. See [the DW-402 verification](spec-dw-402-migration-marker-target.md).
note: 2026-11-24 — Skipped. Removing the target fields from a completed active marker would break resume: a resume writes only owner, version, status and timestamp fields to the active marker, and the fail-closed reader rejects a non-completed marker without target fields. The only active-marker reader already ignores completed markers.

### DW-420: 15.6-CR2. Submodule guard `.git`-existence check does not detect partially-cloned submodules.

origin: migrated from legacy ledger ("Deferred from: code review of 15-6-scaffolding-hardening-sweep (2026-05-18)"), 2026-09-01
location: Directory.Build.props
reason: - **15.6-CR2. Submodule guard `.git`-existence check does not detect partially-cloned submodules.** `Exists('{path}/.git')` passes as long as a `.git` file or directory is present at that path; it does not verify `HEAD` validity or that `git submodule update --init` actually populated content. - ID: 15.6-CR2 - Status: accepted - Source story: 15-6-scaffolding-hardening-sweep - Target artifact: Directory.Build.props - Re-open trigger: A developer reports a fresh clone that "passes the submodule guard" but actually has missing content, traced to a network failure mid `git submodule update`. - Rationale: Story 15.6 only expanded the *count* of checked submodules (Story 1.1's pre-existing guard pattern); tightening the predicate to verify `HEAD` validity is a separate, broader scope and would require shelling out to git.
status: done 2026-12-01
archived: 2026-12-02
resolution: `2db1174fc7aec76b66eb8f84661b90423d567a34` requires the Git marker and a tracked dependency file in the same checkout, validates an explicitly selected root, and preserves complete fallback layouts. All 19 isolated guard regressions passed, along with the full Debug source and Release builds and the unfiltered Release suite.
note: 2026-11-24 — Skipped. A partially populated submodule still fails the build loudly at its first missing file. A stricter guard needs a per-submodule sentinel or a git call in the shared build configuration across the standalone, sibling, superproject and resolved-root layouts, and no such partial checkout has been reported.
note: 2026-11-28 — Skipped. No partially populated checkout has reproduced the recorded guard failure.

### DW-468: 17.1-CR11. `<article>` + nested `<section aria-label>` creates a verbose landmark list under assistive tech

origin: migrated from legacy ledger ("Deferred from: code review of 17-1-evidence-cockpit-and-trust-components (2026-05-20)"), 2026-09-01
location: n/a
reason: - **17.1-CR11. `<article>` + nested `<section aria-label>` creates a verbose landmark list under assistive tech** (`MemoriesEvidenceCockpit.razor:1-2` and children). Rationale: a11y refinement after primary leakage / precedence findings settle; not blocking AC2.
status: done 2026-12-01
archived: 2026-12-02
resolution: Evidence accordion items expose a single named landmark while standalone components retain their labels. The actual Chromium specimen verified keyboard, headings, landmarks, and standalone behavior. See [the cockpit verification](spec-dw-468-evidence-cockpit-landmarks.md).
note: 2026-11-25 — Skipped. The current cockpit has named sections inside its accordion. Changing their shared semantics requires the screen-reader landmark audit tracked by DW-486.

### DW-523: NL retry `EnqueueAsync` writes tenant backlog-set membership, payload hash, and sorted-set member as three non-atomic Redis ops, and the tenant set is pruned by a check-then-`SREM`; the resulting TOCTOU can strand a tenant's live retry entries and can orphan payload-hash fields on a crash.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-24-5-hot-path-write-amplification-cleanup (2026-07-06)"), 2026-09-01
location: src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-24-5-hot-path-write-amplification-cleanup.md` summary: NL retry `EnqueueAsync` writes tenant backlog-set membership, payload hash, and sorted-set member as three non-atomic Redis ops, and the tenant set is pruned by a check-then-`SREM`; the resulting TOCTOU can strand a tenant's live retry entries and can orphan payload-hash fields on a crash. evidence: `EnqueueAsync` (src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs:55-57) does `SetAdd(TenantBacklogKey)`, `HashSet(payload)`, `SortedSetAdd(member)` in sequence; `RemoveTenantBacklogIfEmptyAsync` (:341-348, called from Complete :139, dead-letter :190, trim :436, corrupt-remove :338) reads `SortedSetLength==0` then `SREM`. If a completion's length-read and `SREM` interleave around a concurrent enqueue's `SetAdd`/`SortedSetAdd`, the tenant is dropped from `nl-embedding-retry-tenants` while a live member remains; `ListTenantsWithBacklogAsync` (:270-286) then skips it and the legacy KEYS fallback runs only when the whole set is empty (:260), so the entry is retried only on that tenant's next enqueue. A crash between :56 and :57 also orphans a payload-hash field with no member (DequeueBatch reads members only), leaking `GetBacklogBytes`. A correct fix needs atomic (Lua) enqueue/prune rather than op reordering. - ID: 24.5-NL-RETRY-TENANT-SET-ATOMICITY - Status: open - Source story: 24-5-hot-path-write-amplification-cleanup - Target artifact: `src/Hexalith.Memories.Server/NaturalLanguage/FailedNaturalLanguageEmbeddingRegistry.cs` - Evidence: `EnqueueAsync` writes tenant-set membership, payload hash, and sorted-set member as separate Redis operations, while `RemoveTenantBacklogIfEmptyAsync` uses a check-then-remove sequence that can interleave with enqueue. - Re-open trigger: a tenant's queued NL retry stops being polled while a live member remains, or payload-hash memory grows without a matching sorted-set member.
status: done 2026-12-01
archived: 2026-12-02
resolution: Already resolved by 7b0c8b56 and 22b792cf. The retry registry updates queue and tenant membership atomically and guards pruning against active entries.
note: 2026-11-25 — Skipped. Atomic Lua enqueue and empty-queue pruning already ship in the retry registry. Commits 7b0c8b56 and 22b792cf and the natural-language erasure integration tests cover the existing behavior.
note: 2026-11-28 — Skipped. Already resolved by 7b0c8b56 and 22b792cf. The natural-language retry registry updates enqueue and tenant backlog membership atomically and protects pruning.

### DW-553: [LOW — unverified] `readOnlyRootFilesystem: true` with only `/tmp` writable may fault ASP.NET Core Data Protection.

origin: migrated from legacy ledger ("Deferred from: code review of spec-26-1-production-deployment-artifacts (2026-07-12)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-26-1-production-deployment-artifacts.md` summary: [LOW — unverified] `readOnlyRootFilesystem: true` with only `/tmp` writable may fault ASP.NET Core Data Protection. evidence: The default Data Protection key ring path (`~/.aspnet/DataProtection-Keys`) is not under the single writable `emptyDir` at `/tmp`; if antiforgery/cookie/ephemeral key material is ever touched, the app faults or warns. Unverified — no gate that ran boots the app under the read-only rootfs. Re-open trigger: the disposable-cluster rollout running, or adding any Data-Protection-dependent feature.
status: done 2026-12-01
archived: 2026-12-02
resolution: The pinned read-only non-root runtime verifies same-process inventory cursor protection and foreign-scope rejection without writing key files. Deployment guidance records first-page recovery after a cross-process rejection and the separate key custody decision. See [the read-only runtime verification](spec-dw-553-read-only-data-protection.md).
note: 2026-11-26 — Skipped. The current Server and MCP APIs are bearer-authenticated and have no data-protection key-ring consumer. Read-only-root startup is covered by the production verification path.

### DW-561: 26.3-COUNTER-STAGE-BARRIER: accepted. Exact simultaneous queued/extracting/embedding counts require deterministic workflow stage barriers.

origin: migrated from legacy ledger ("Story 26.3 Explicit Integration Deferrals (2026-07-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryFailureIntegrationTests.cs
reason: - **26.3-COUNTER-STAGE-BARRIER - accepted.** Exact simultaneous queued/extracting/embedding counts require deterministic workflow stage barriers. - ID: 26.3-COUNTER-STAGE-BARRIER - Status: accepted - Source story: 26-3-integration-stub-closure - Target artifact: tests/Hexalith.Memories.IntegrationTests/Ingestion/RetryFailureIntegrationTests.cs - Re-open trigger: add fixture-scoped extraction and embedding barriers that hold six real workflows at requested stages while the public case-status API and actor state are sampled. - Rationale: Direct actor transitions would not prove concurrent workflow integration, and timing-only delays would be flaky. Owner: workflow test maintainer.
status: done 2026-12-01
archived: 2026-12-02
resolution: Six actual Dapr ingestion workflows held deterministic stages. The public case-status route and persisted actor both returned one queued, two extracting, and three embedding. After release, six indexed units, six terminal actor transitions, zero in-flight counts, and registry cleanup were verified. Both live tests passed after independent review. See [the stage-barrier verification](spec-dw-561-counter-stage-barriers.md).
note: 2026-11-26 — Skipped. The out-of-process fixture cannot inject deterministic barriers at the three real workflow transitions. The shared test topology has no independently controlled worker to provide the required simultaneous-stage proof.

### DW-655: Graph proof coverage is one bounded edge/origin/source/depth shape.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-12)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs
reason: - **Graph proof coverage is one bounded edge/origin/source/depth shape.** - ID: 24.6-CR-W4 - Status: carried-forward - Source story: spec-24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs - Rationale: Story 24.6 proves the required `EdgeType.CausedBy`, `EdgeOrigin.Explicit`, `SourceType.File`, depth-one collision fixture; additional relationship variants and traversal depths are useful expansion coverage but not part of the accepted NFR8 slice. - Re-open trigger: A new edge type, origin, source type, or deeper traversal path changes tenant-routing behavior or a leakage defect appears outside the proven fixture.
status: done 2026-12-01
archived: 2026-12-02
resolution: The actual Aspire fixture now proves tenant-local graph payloads across a two-hop mixed path, two relationship origins, and a URL source. Both foreign route requests refused and payload swaps were detected. See [the expanded graph verification](spec-dw-655-graph-isolation-coverage.md).
note: 2026-11-27 — Skipped. The bounded NFR8 proof still covers the accepted shape. Tenant graph selection precedes edge, origin, source, and depth processing, and no routing change or leakage outside that fixture was identified.
note: 2026-11-30 — Skipped during the bounded retrieval batch. The current work does not introduce a new routing shape outside the accepted graph boundary fixture. The recorded reopen trigger remains unmet.

### DW-722: The REST /api/v1/ingest DuplicateInFlight branch — the loser receiving the winner's instance id instead of scheduling a second workflow — has no test at any level.
origin: spec-deferred 5cecf9383b7b
location: src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs:127
source_spec: `spec-dw-18-redis-ingest-race-proof.md`
severity: medium
reason: Grepping DuplicateInFlight across src/ and tests/ returns only IngestDedupReservation.cs, IngestDedupReservationTests.cs (substitute unit) and the new IngestDedupReservationIntegrationTests.cs. The endpoint branch at src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs:127 that returns Accepted(IngestStatusLocation(winnerInstanceId)) is observed by none of them, so returning the caller's own instance id there — or falling through to a second ScheduleAsync — would not fail any test. Pre-existing: this bundle adds the class-level race proof and does not touch the endpoint.
status: done 2026-12-01
archived: 2026-12-02
resolution: Already resolved by f11ce839. IngestionEndpointE2ETests.PostIngest_DuplicateInFlight_ReturnsWinnerWithoutScheduling verifies the winning status URI and no second dispatch.
note: 2026-11-27 — Skipped. Already implemented by f11ce839. IngestionEndpointE2ETests.PostIngest_DuplicateInFlight_ReturnsWinnerWithoutScheduling proves the response points to the winner and schedules no duplicate.
note: 2026-11-28 — Skipped. Already resolved by f11ce839. The current REST test verifies that an in-flight duplicate returns the winning status URI without scheduling again.

### DW-723: IngestDedupReservation.TryReserveAsync and ReleaseAsync accept a CancellationToken and never pass it to any StackExchange.Redis call, so an aborted ingest request keeps waiting on Redis.
origin: spec-deferred 6eb563b84d8e
location: src/Hexalith.Memories.Server/Ingestion/IngestDedupReservation.cs:71,116
source_spec: `spec-dw-18-redis-ingest-race-proof.md`
severity: medium
reason: src/Hexalith.Memories.Server/Ingestion/IngestDedupReservation.cs declares `CancellationToken cancellationToken` on both public methods; the bodies call StringSetAsync, StringGetAsync and KeyDeleteAsync with no token overload and never read the parameter. The repository convention (project-context.md, "Async APIs carry CancellationToken - public async service/client methods should accept and pass through cancellation") is therefore only half met, and the dead parameter reads as if cancellation were honoured. Pre-existing: this test-only bundle does not touch the production class, and both new tests pass CancellationToken.None, which keeps the gap invisible.
status: done 2026-12-01
archived: 2026-12-02
resolution: Already resolved by f11ce839. Reservation and release waits honor cancellation, and IngestDedupReservationTests verify ownership-checked compensation of a late reservation write.
note: 2026-11-27 — Skipped. Already implemented by f11ce839. The reservation and release waits honor caller cancellation, and a late successful reservation write is compensated using an ownership check.
note: 2026-11-28 — Skipped. Already resolved by f11ce839. Current code and the cancellation regression preserve the owner and compensate a late successful reservation.

### DW-832: Publish the approved MIT commitment in the README

origin: migrated from Epic 31 planning review (2026-09-07), 2026-11-30
location: README.md; _bmad-output/planning-artifacts/prd.md; _bmad-output/planning-artifacts/addendum.md
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
reason: Concurrent PRD close-out. Add the required README sentence or drop the PRD requirement.
status: done 2026-11-30
archived: 2026-12-02
resolution: a1b276ca01dec57f52782c193622f7c66cce6437 — Published the owner-approved wording in the README License section with a link to the MIT license. The PRD and addendum link to the published commitment.
original-summary: `prd.md` now requires a README MIT-license pledge that `README.md` does not contain.

### DW-819: Require raw scalar identity values in legacy C1.15 Pod comparisons

origin: migrated from attended ledger (Deferred from: Story 27.21 capture review (2026-10-04)), 2026-11-30
location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
severity: low
reason: Independent final review reproduced singleton-array phase/label discovery and name/UID/label/image recheck values being coerced to matching strings. Those casts predate this capture correction; actual Kubernetes typed fields are strings. This low malformed-input limitation is separate from the new per-Pod collection framing and supplies no Production or other-gate acceptance.
status: done 2026-11-30
archived: 2026-12-02
resolution: 834a6a46bca1349336faa5f3bca32520bbaf379f — Legacy C1.15 rejects singleton-array label, readiness, container name and image values before comparison on both reads. All 14 earlier false accepts became refusals.
legacy-id: 27.21-C1.15-RAW-IDENTITY-TYPES
source-story: 27-21-runtime-and-control-plane-identity
historical-location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py
owner: Deployment Adapter Developer
re-open-trigger: the next raw Pod identity/type-validation maintenance change.
acceptance-criteria: reject non-string phase and label values during discovery, and non-string name/UID/label/image-ID values during recheck, including singleton arrays that PowerShell otherwise coerces; add negative regressions without weakening valid Kubernetes observations or constant safe blockers.
original-summary: Deployment Adapter Developer should replace pre-existing comparison casts with explicit raw-type checks for malformed Pod identity fields.

### DW-817: Validate every C1.15 selected Pod before filtering by phase

origin: migrated from attended ledger (Deferred from: Story 27.21 final framed review (2026-10-04)), 2026-11-30
location: tools/verify-access-telemetry-c1.ps1; tools/access_telemetry_c1_capture_streams.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
severity: medium
reason: Root independently reproduced null phase, invalid phase string and Pending missing name beside a valid Running Pod returning observed on both baseline 905e6628 and the corrected collector. The pre-existing phase filter ignores those malformed siblings. Current real selected identities were independently complete and typed; no captured gate authority is broadened. Exact synthetic results: `/tmp/c1-15-review3-root-finding-verification.log`.
status: done 2026-11-30
archived: 2026-12-02
resolution: 022dec4bfaf13f186b2814884e63749706d2ae28 — Both C1.15 profiles reject malformed selected Pod phase, name and UID before filtering or hashing. A valid Pending sibling remains safe to omit. The retained-stream reader understands the current capture and preserves historical receipt rules.
legacy-id: 27.21-C1.15-SELECTED-POD-SCHEMA
source-story: 27-21-runtime-and-control-plane-identity
historical-location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py
owner: Deployment Adapter Developer
re-open-trigger: the next selected-Pod schema maintenance change.
acceptance-criteria: require valid selected-Pod phase values and complete typed name/UID identities before filtering Running Pods; reject null/invalid phases and incomplete Pending siblings with constant safe blockers before provenance/exec; retain legitimate Pending siblings and exact associations.
original-summary: Validate complete selected-Pod schema before non-Running observations are filtered away.

### DW-815: Verify lifecycle and sidecar container incarnation during C1.15 capture

origin: migrated from attended ledger (Deferred from: Story 27.21 final framed review (2026-10-04)), 2026-11-30
location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
severity: medium
reason: Root independently increased both restartCount values between discovery/recheck and reproduced observed on current and baseline 905e6628 collectors. The existing recheck verifies Ready/UID/label/image but not process-instance continuity, a medium pre-existing stability limitation. The accepted real packet has matching initial/recheck projection hashes and independently observed zero restarts, so this does not falsify current identity acceptance. Exact synthetic results: `/tmp/c1-15-review3-root-finding-verification.log`.
status: done 2026-11-30
archived: 2026-12-02
resolution: 2945f27406fd1e5904917f98e04463d70b27888e — Both C1.15 profiles reject malformed markers before exec and reject changes to container ID or restart count across reads. The packet retains its existing observation fields.
legacy-id: 27.21-C1.15-CONTAINER-INSTANCE-DRIFT
source-story: 27-21-runtime-and-control-plane-identity
historical-location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py
owner: Deployment Adapter Developer
re-open-trigger: the next lifecycle capture/recheck stability maintenance change.
acceptance-criteria: retain and compare lifecycle/daprd process-instance markers such as restart counts/container IDs across discovery/recheck; fail closed on changes while preserving Ready/UID/image checks; add a regression that changes either container between observations.
original-summary: Detect container restarts between identity capture and Pod recheck.

### DW-814: Bound authenticated C1 metadata before remote shell buffering

origin: migrated from attended ledger (Deferred from: Story 27.21 final framed review (2026-10-04)), 2026-11-30
location: tools/verify-access-telemetry-c1.ps1; tools/access-telemetry-c1-component-backend.ps1; tests/tooling/access_telemetry_c1/metadata_response_bound_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-c1-16-component-backend-capture-preparation.md`
severity: high
reason: Existing C1.15 wget probe and inherited C1.16 probe buffer the full HTTP response before local one-megabyte capture limits apply; an oversized response can allocate remote memory. Reopen with a bounded remote reader and oversized actual-probe rejection evidence.
status: done 2026-11-30
archived: 2026-12-02
resolution: 7d669797327425ea994ddb5800bb1913a459cf05 — Both collectors stop reading at 1 MiB plus one byte, and oversized responses return a constant diagnostic. Loopback and pinned BusyBox replay verified the cap and the exact receipt reader accepted both generations.
original-summary: Bound the shared authenticated metadata response before remote shell command substitution.

### DW-816: Verify lifecycle, sidecar and PostgreSQL container incarnation during C1.16 capture

origin: migrated from attended ledger (Deferred from: Story 27.21 final framed review (2026-10-04)), 2026-11-30
location: tools/access-telemetry-c1-component-backend.ps1; tests/tooling/access_telemetry_c1/gate_c1_16_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-pg-onprem-2-approved-profile-adoption.md`
severity: medium
reason: B4/E1: the inherited tools/access-telemetry-c1-component-backend.ps1 Pod recheck compares UID/imageID but omits containerID/restartCount; an in-Pod restart retains an observed neutral capture. This predates the PG2 adoption snapshot. Current captures cannot prove unchanged process incarnation. Reopen by comparing typed initial/final containerID and restartCount and executing actual-path restart rejection fixtures while preserving immutable historical packets.
status: done 2026-11-30
archived: 2026-12-02
resolution: 044b811ada2d98e388e5706429a623e02b4c8362 — The C1.16 component and backend collector verifies container IDs and restart counts across reads. Both profiles refused changed or malformed markers in disposable fixtures.
original-summary: Deployment Adapter Developer owns separately scoped C1 container-incarnation continuity maintenance before evidence relies on uninterrupted processes.

### DW-818: Validate every C1.16 selected Pod before filtering by phase

origin: migrated from attended ledger (Deferred from: Story 27.21 final framed review (2026-10-04)), 2026-11-30
location: tools/access-telemetry-c1-component-backend.ps1; tests/tooling/access_telemetry_c1/gate_c1_16_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-pg-onprem-2-approved-profile-adoption.md`
severity: medium
reason: B6: inherited Get-C1StablePods in tools/access-telemetry-c1-component-backend.ps1 accepts any alphabetic phase and filters non-Running observations before validating complete name/UID identity; a malformed non-Running sibling beside a valid Running Pod can be omitted from an observed capture. This predates PG2 adoption. Reopen by validating Kubernetes phase values and complete typed identities for every selected Pod before filtering, with executed Bogus-phase/missing-UID negative fixtures and legitimate Pending-sibling coverage.
status: done 2026-11-30
archived: 2026-12-02
resolution: fbd9f915003c67c430e5338f064081e197e16b70 — The C1.16 lifecycle and PostgreSQL selections validate all selected Pod identities on both reads. Valid non-Running siblings leave the Running source projection unchanged.
original-summary: Deployment Adapter Developer owns separately scoped complete selected-Pod schema validation before filtering non-Running siblings.

### DW-826: Restore Epic 27 lifecycle design decisions

origin: migrated from Story 27.4 code review (2026-10-06), 2026-11-30
location: _bmad-output/implementation-artifacts/epic-27-context.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
severity: medium
reason: medium (unverified). The edit fell outside both 27.4 reviews because `baseline_commit` was rewritten from `ed4528d5` to `b7a4377a`. Agent-context file, so deferred rather than patched. Settle by diffing `git show ed4528d5:_bmad-output/implementation-artifacts/epic-27-context.md` against `docs/dev/adr-27.1-001-access-telemetry-lifecycle.md` and the architecture spine: restore any decision still current, or confirm each removal is intentional. Story 27.22 has since edited the same file.
status: done 2026-11-30
archived: 2026-12-02
resolution: 77d1051623b5b036b2da3de142efc2c8635c9e61 — Restored Dapr lifecycle architecture, signed UTC, writer/key-rotation rules, separate authorities and scoped secret references, and the 250 events/s envelope from the current ADR and architecture.
original-summary: The Story 27.4 planning commit `b7a4377a` recompiled `epic-27-context.md` and dropped Technical Decisions: Dapr-only typed-state/actor/reminder lifecycle, millisecond logical timestamps with a one-second UTC attestation bound, writer/key-rotation barriers, separate clock/adapter authorities and secret-store prefixes, and the 250-events/s cluster-wide capacity envelope.

### DW-829: Record the completed C1.16 window in Epic 27

origin: migrated from Story 27.4 second-pass patch review (2026-10-06), 2026-11-30
location: _bmad-output/planning-artifacts/epics.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
reason: Found by the Story 27.4 Epic AC Verification on 2026-10-06. Both passages are dated and were true when written, but no dated note records Story 27.22's 2026-10-06 completion. Story 27.4 cannot edit `epics.md`: it is a protected path in the A41 close-out set and outside this spec's scope. Owner: Epic 27 planning sync, the same owner as the `sprint-status.yaml` epic-27 reason entry above (Story 27.22 completion sync, Deployment Adapter Developer). Consequence: a reader can mistake the dated text for the current C1.16 state. Reopen trigger: the next approved Epic 27 planning correction adds a dated note recording Story 27.22's completion, its captured-window-only acceptance and its retained canonical single-session limitation, with no Story 27.4 or A41 credit.
status: done 2026-11-30
archived: 2026-12-02
resolution: 85a8ecb41939d9959f4184c855e6485aa799523a — Recorded Story 27.22 completion and the historical C1.16 acceptance for the October 6 capture window, including the canonical linkage tool’s single-session limit.
original-summary: `epics.md` Epic 27 text still records Story 27.22/C1.16 capture, connection linkage and acceptance as pending (dated 2026-10-04 correction at `epics.md:5192-5204` and registration receipt at `epics.md:5360-5364`), while `sprint-status.yaml` marks `27-22-component-and-backend-identity: done` (2026-10-06).

### DW-830: Restore Epic 27 lifecycle requirements and constraints

origin: migrated from Story 27.4 patch review (2026-10-06), 2026-11-30
location: _bmad-output/implementation-artifacts/epic-27-context.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
reason: `git diff ed4528d5 -- _bmad-output/implementation-artifacts/epic-27-context.md` shows each removed line. `docs/dev/adr-27.1-001-access-telemetry-lifecycle.md` still carries the decisions (for example `:133`, `:166`, `:235`). bmad-build step-01 loads a valid epic context instead of the raw planning docs, so agents lose them. This is an agent-context file, so the fix is deferred. Settle it by recompiling or diffing against the ADR and architecture spine together with the earlier Technical Decisions deferral.
status: done 2026-11-30
archived: 2026-12-02
resolution: d554746dcbe8dcf80e7334e2db31bea28c36690f — Restored the operation scope, malformed authority and startup checks, expiry-crossing evidence, and the exact boundary of the historical PostgreSQL pod/process proof.
original-summary: The `b7a4377a` recompile of `epic-27-context.md` also dropped content that the existing Technical Decisions deferral does not list. The losses are: Requirements scope "Search, ingestion, mutation, and rejected access" (now "search/access operations"), the "malformed" tenant-scope fail-closed case, startup qualification/configuration fail-closed, the short-expiry-window crossing, the PostgreSQL pod/process zero-loss bound, and the Dapr-only lifecycle sentences.
### DW-831: Make the Story 27.22 historical evidence notes searchable

origin: migrated from Story 27.4 patch review (2026-10-06), 2026-11-30
location: _bmad-output/implementation-artifacts/deferred-work.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
severity: low
reason: `grep -c 'Story27\.' _bmad-output/implementation-artifacts/deferred-work.md` returns 6 (2026-10-06). The text is pre-existing Story 27.22 ledger text that Story 27.4 must not modify. Owner: Story 27.22 owner (Deployment Adapter Developer).
status: done 2026-11-30
archived: 2026-12-02
resolution: 3dd9d533ed142fb64a6db75c75502183e639a484 — Restored spaces in unsearchable references and no-credit statements while preserving historical facts, hashes, and archive contents.
original-summary: The Story 27.22 deferred-work entries added in `f5beeed5`/`8b9d87ab`/`b969cf32` are missing spaces, with run-together tokens such as "Story27.4", "Story27.22", "exit0" and "identity20/20". A search for "Story 27.4" therefore misses their no-credit disclaimers.

### DW-827: Refresh the current CI evidence for DW-17

origin: migrated from Epic 27 retrospective items 63 and 64 (2026-11-02), 2026-11-30
location: _bmad-output/implementation-artifacts/deferred-work.md
source_spec: `_bmad-output/implementation-artifacts/spec-epic-27-retro-63-64-inert-disabled-lifecycle.md`
severity: medium
reason: Review finding BH1 (medium). The intent reserves DW-17 for the next prompt (retro items 65/66), so this change left it untouched. The Production disable pins now run in `ProductionDeploymentArtifactsTests.ProductionOverlay_DisabledLifecycleIsInert` (`ACCESS_TELEMETRY_ENABLED: "false"`, hash `unproven`, three zero-replica workloads) in test-unit-contract, and in `AccessTelemetryLifecycleIntegrationCheckpointTests.ProductionOverlay_RequiresUnprovenProfileToRemainDisabledAndLeavesPhysicalProofPending` in integration-fast. Re-derive every `ci.yml` anchor before citing it. Owner: Jérôme Piquot. Reopen with the DW-17 correction.
status: done 2026-11-30
archived: 2026-12-02
resolution: 55cbdaa05caaf31429456baebef8937b8e904e62 — Dated the current evidence on DW-17 and linked the two executed Production-disable tests, preserving the archived owner decision and the parked C1 lane.
original-summary: The DW-17 accepted-debt record cites CI controls that this change moved: compensating control (2) names `tests/tooling/access_telemetry_c1` (`ci.yml:388`), which no workflow runs now, and its `ci.yml:421` and `ci.yml:545` line anchors shifted when the parked steps left `test-unit-contract`.

### DW-828: Reconcile Epic 27 retrospective actions with current deployment and CI

origin: migrated from Epic 27 retrospective items 63 and 64 (2026-11-02), 2026-11-30
location: _bmad-output/implementation-artifacts/sprint-status.yaml
source_spec: `_bmad-output/implementation-artifacts/spec-epic-27-retro-63-64-inert-disabled-lifecycle.md`
severity: medium
reason: Review finding BH2 (medium). The intent records the fix against items 63 and 64 only and forbids changing other retro items, so both entries stay as written. Since this change, the Production render runs `access-telemetry-postgresql` at 0 replicas with no PDB. The three drifted lanes run in no workflow (`CiTestInventoryTests.ParkedToolingSuites`), and the two setup steps that served them stay in `ci.yml` with comments deferring to item 68. Owner: Jérôme Piquot. Reopen when item 65 or item 68 is executed.
status: done 2026-11-30
archived: 2026-12-02
resolution: 2b94e664c0f0989ecec1958fc78883bce53d9ef3 — Aligned retrospective items 65 and 68 with the rendered inert Production topology, completed provider sanitization and parked suites. The parser, production render, and focused tests passed.
original-summary: Sprint-status retro items 65 and 68 describe a state this change overtook: item 65 says only the lifecycle Deployments, not the PostgreSQL StatefulSet, run at zero replicas, and item 68 plans to move the parked lanes to nightly or path-filtered runs that would now refuse with `approved-profile-input-drift`.

### DW-800: Reject a NuGet duplicate response that races the destination absence probe instead of recording it as a successful push.

origin: migrated from attended ledger ("Deferred from: Story 30.3 review — NuGet duplicate after absence probe (2026-11-02)"), 2026-11-29
location: tools/publish-nuget.ps1; tests/tooling/publish_nuget/publish_nuget_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
severity: high
reason: Round 2 Blind 5 (high). The pre-existing `publish-nuget.ps1` calls `dotnet nuget push --skip-duplicate` and records zero exit as pushed. A package uploaded by another writer after the probe can therefore produce false complete-release evidence. Story 30.5 must reconcile occupied immutable destinations and package identity. Owner: Story 30.5 release maintainer. Consequence: a raced HTTP 409 can be misreported as a successful package push. Reopen trigger: Story 30.5 reconciles immutable NuGet identities and removes false-success handling.
status: done 2026-11-29
archived: 2026-12-02
resolution: HTTP 409 is recorded as an unsuccessful push, and the regression proves the remaining packages are still attempted. Commit: 7f103fef2ee0d8569e575991e4ef40826489a3cd.
handoff: Story 30.6 (owner decision D3, 2026-11-15). Release-path `publish-nuget.ps1 --skip-duplicate` remains open. Recovery independently compares retained ZIP entries, omits `--skip-duplicate`, and fails on HTTP 409 (`test_409_push_refuses_without_release_completion_or_success_credit`); that is no release-path false-success fix.

retarget: 2026-11-15 — Story 30.6 D4; target and reopen trigger are `epic-30-retrospective` (Jérôme Piquot), parity row `nuget-duplicate` in `30-6-cutover/parity-matrix.md`. This remains open as a shared gap; the prior 30.6 implementation trigger is superseded. No release-path fix was implemented.

### DW-811: Regenerate `epic-30-context.md` from `epics.md`; the Story 30.3 rewrite (commit `637eaa1b`) dropped binding constraints that later stories read as loaded context.

origin: migrated from attended ledger ('Deferred from: code review of spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md (2026-11-02)'), 2026-11-29
location: _bmad-output/implementation-artifacts/epic-30-context.md; _bmad-output/planning-artifacts/epics.md
source_spec: `_bmad-output/implementation-artifacts/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
severity: medium
reason: Review findings HSG-F6, BH10, AA9 (medium). Removed or weakened: the Zot challenge-response 401 re-check before calling publication green, "one immutable Builds revision", never `@main`, `cancel-in-progress: false`, registry push-blocker owner/consequence/trigger, "remove duplicate work only after equivalence is proven", and the Story 30.4/30.6 runbook section ownership. `epics.md` still carries them. Deferred because the fix edits an agent-context file. Owner: Jérôme Piquot. Reopen trigger: the next Epic 30 story (30.4) is created or its context is compiled.
status: done 2026-11-29
archived: 2026-12-02
resolution: Restored the Zot challenge-response recheck and runbook ownership, preserved the separately owned registry race policy, and rechecked all seven original constraints. Corrected the coverage inventory and DW-731 disposition against current sources. Release dispatch passed 12 cases and release cutover passed 34. Commit: 098c51bbd2c60ed12463793490b280997a83082f.

### DW-801: Prove a proposed release version is newer than every stable version observed at the external package and image destinations.

origin: migrated from attended ledger ("Deferred from: Story 30.3 final review — External version floor (2026-11-02)"), 2026-11-29
location: tools/check-release-destinations.py; tools/release-preflight.ps1; tests/tooling/release_dispatch/release_dispatch_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
severity: medium
reason: Final Blind 4 (medium; pre-existing publisher gap). `check-release-destinations.py` invokes the pinned helper's exact-version `validate_destination_absence` but never calls its `validate_version_floor` or `read_external_version_observations`. An unoccupied candidate can therefore pass when an external destination holds a newer stable version; the prior publisher lacked this floor as well. Owner: Story 30.6 release maintainer. Consequence: a stale version may publish if Git tags lag an external destination. Reopen trigger: Story 30.6 cutover parity validates the floor with the complete current set.
status: done 2026-11-29
archived: 2026-12-02
resolution: The pinned destination helper checks stable GitHub, NuGet and registry versions before all 15 exact absence probes. Commit: c16a7968188edc02da43025b618396aed8bd2608.

retarget: 2026-11-15 — Story 30.6 D4; target and reopen trigger are `epic-30-retrospective` (Jérôme Piquot), parity row `version-floor` in `30-6-cutover/parity-matrix.md`. This remains open as a shared gap; the prior 30.6 implementation trigger is superseded. No release-path fix was implemented.

### DW-802: Recheck exact tag absence at the terminal preparation boundary or reconcile an identically bound concurrent tag explicitly.

origin: migrated from attended ledger ("Deferred from: Story 30.3 resumed build review (2026-11-03)"), 2026-11-29
location: tools/release-preflight.ps1; .releaserc.json; tests/tooling/release_preflight/release_preflight_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
severity: medium
reason: Round 3 Blind 5 (medium; pre-existing). Initial local/remote tag checks precede packing in both baseline and current workflows. Installed semantic-release pushes tags without force before publication, rejecting different tag objects, but Git accepts a matching lightweight tag created concurrently on the same source commit. Owner: Story 30.6 cutover maintainer. Consequence: an initial tag-absence observation can age during preparation. Reopen trigger: Story 30.6 validates terminal tag collision or immutable-tag reconciliation semantics.
status: done 2026-11-29
archived: 2026-12-02
resolution: The last prepare command verifies exact local and advertised remote tag absence before semantic-release creates the tag. Commit: 363639f776c621bc7f2c736c13dd2ad03063ec60.

retarget: 2026-11-15 — Story 30.6 D4; target and reopen trigger are `epic-30-retrospective` (Jérôme Piquot), parity row `terminal-tag` in `30-6-cutover/parity-matrix.md`. This remains open as a shared gap; the prior 30.6 implementation trigger is superseded. No release-path fix was implemented.

### DW-805: Include failed GitHub Release and asset completion in aggregate partial-release incident handling.

origin: migrated from attended ledger ("Deferred from: Story 30.3 resumed build review (2026-11-03)"), 2026-11-29
location: tools/create-partial-publish-issue.ps1; tests/tooling/publish_nuget/publish_nuget_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
severity: medium
reason: Round 3 Blind 8 (medium; pre-existing). Both publisher families can succeed before the GitHub semantic-release plugin fails. The unchanged aggregate remains succeeded, and create-partial-publish-issue.ps1 skips statuses other than partial-publish. Owner: Story 30.5 recovery maintainer. Consequence: a release missing GitHub assets can fail without the expected partial-publish incident. Reopen trigger: Story 30.5 qualifies complete-unit publication and GitHub asset recovery.
status: done 2026-11-29
archived: 2026-12-02
resolution: The existing failure alert recognizes a missing or incomplete GitHub Release after successful package and image publication and reuses incident deduplication. Commit: 8a54af2ddbf68b454763f3c9ab94b35aedbe0456.
handoff: Story 30.6 (owner decision D3, 2026-11-15). The publish-failed and GitHub-plugin incident alert remains open; Story 30.5 implements asset recovery but does not change alert eligibility.

retarget: 2026-11-15 — Story 30.6 D4; target and reopen trigger are `epic-30-retrospective` (Jérôme Piquot), parity row `github-plugin-incident` in `30-6-cutover/parity-matrix.md`. This remains open as a shared gap; the prior 30.6 implementation trigger is superseded. No release-path fix was implemented.

### DW-803: Establish whether skopeo can exit nonzero or time out after writing the release tag, which would leave an occupied tag recorded as `transported: false` (unverified medium).

origin: migrated from attended ledger ("Deferred from: code review of spec-30-4-five-image-publication-contract.md (2026-11-03)"), 2026-11-29
location: tools/container-publication-contract.py; tests/tooling/publish_containers/publication_contract_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
severity: medium
reason: Review R2-E4. `publish_archives` sets `transported` only after `run([skopeo, "copy", ...])` returns 0. If the index PUT lands before a nonzero exit or the 1800 s timeout, the summary understates registry side effects. Owner: Jérôme Piquot. Consequence: partial-publish evidence could omit an occupied tag. Reopen trigger: a registry fixture that fails skopeo after the manifest PUT, or a post-failure tag re-probe, settles it before Story 30.5 relies on transport outcomes.
status: done 2026-11-29
archived: 2026-12-02
resolution: An authenticated exact-tag readback persists expected and observed OCI digests immediately after a failed copy. The run remains failed. Commit: 8ac2642f8a3011de5afc00e868a0e080f93d0237.
Follow-up 2026-11-10: every skopeo copy in authorized runs 42108808279 and 42134622308 exited 0, and all ten transports recorded `transported: true`. Neither a post-failure tag re-probe nor a failing-registry fixture exists, so this trigger has not fired. The entry stays open. Follow-up 2026-11-15 (Story 30.5): `PartialReleaseRecoveryTests.test_copy_failure_after_manifest_put_is_reconciled_by_read_only_graph_on_rerun` now proves recovery re-probes every member instead of trusting `transported`; a landed index is skipped on the next run. The original release-path summary finding remains open; this fixture supplies no live interruption or registry-policy proof.

### DW-804: Owner decision D3 hands release-path publish-failed incident eligibility to Story 30.6; GitHub-plugin failure is tracked by the existing Story 30.3 Round 3 Blind 8 entry.

origin: migrated from attended ledger ("Deferred from: Story 30.5 owner scope decision D3 (2026-11-15)"), 2026-11-29
location: tools/create-partial-publish-issue.ps1; tests/tooling/publish_nuget/publish_nuget_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-30-5-partial-release-recovery.md`
severity: medium
reason: Owner decision D3 leaves publish-failed incident alerts out of Story 30.5. `create-partial-publish-issue.ps1` still skips statuses other than partial-publish; the existing all-fail fixture pins that behavior. Consequence: an all-fail post-tag publication may have no incident. Reopen trigger: Story 30.6 implements release-path incident parity. Do not duplicate the separately owned GitHub-plugin failure entry.
status: done 2026-11-29
archived: 2026-12-02
resolution: All-fail aggregate publication opens an incident only after confirming the exact release tag points to the failed workflow's commit. Commit: a0c16b681f55b74c92853ce7fcb63564d53c3f88.
target: Story 30.6 release cutover maintainer (Jérôme Piquot).

retarget: 2026-11-15 — Story 30.6 D4; target and reopen trigger are `epic-30-retrospective` (Jérôme Piquot), parity row `publish-failed-incident` in `30-6-cutover/parity-matrix.md`. This remains open as a shared gap; the prior 30.6 implementation trigger is superseded. No release-path fix was implemented.

### DW-806: Align the `publish-nuget.ps1` child-summary, `::error` and step-summary guidance with the current Recover Partial Release path.

origin: migrated from attended ledger ("Deferred from: code review of spec-30-5-partial-release-recovery.md (2026-11-15)"), 2026-11-29
location: tools/publish-nuget.ps1; tests/tooling/publish_nuget/publish_nuget_test.py; docs/dev/release-runbook.md
source_spec: `_bmad-output/implementation-artifacts/spec-30-5-partial-release-recovery.md`
severity: low
reason: Code review 2026-11-15 (Verification Gap). `tools/publish-nuget.ps1:45-47`, `:91` and `:106` still say "manually reconcile NuGet publication", and `publish_nuget_test.py:472-482` pins that text and asserts "Recover Partial Release" is absent. Story 30.5 changed the aggregate (`publish-release.ps1:196`) and incident guidance, so a current partial publish now carries contradictory guidance in one aggregate summary. `publish-nuget.ps1` is outside the Story 30.5 File Scope. Owner: Jérôme Piquot (Story 30.6 release cutover maintainer). Consequence: operators read contradictory recovery instructions inside one release evidence summary. Reopen trigger: Story 30.6 edits `publish-nuget.ps1` for the D3 `--skip-duplicate` hand-off.
status: done 2026-11-29
archived: 2026-12-02
resolution: NuGet outputs name the exact tagged-run and retained-bundle prerequisites, version, run ID and approval requirement, with historical guidance preserved. Commit: 8c5599200f8b6bc0d33fc301b16cc5b8f676f45a.

retarget: 2026-11-15 — Story 30.6 D4; target and reopen trigger are `epic-30-retrospective` (Jérôme Piquot), parity row `nuget-child-guidance` in `30-6-cutover/parity-matrix.md`. This remains open as a shared gap; the prior 30.6 implementation trigger is superseded. No release-path fix was implemented.

### DW-833: Reconcile the committed Builds gitlink with release qualification

origin: Story 30.5 remaining prerequisites and validation (2026-11-15), numbered 2026-12-01
location: tools/builds-publication-qualification.json; tools/check-release-source.py; tools/check-release-destinations.py; tools/container-publication-contract.py; .github/workflows/ci.yml; .github/workflows/release.yml; .github/workflows/recover-partial-release.yml
source_spec: `_bmad-output/implementation-artifacts/spec-30-5-partial-release-recovery.md`
reason: At HEAD 1306a0f84cf78160a192be6bc341798fe32427d4, `git ls-tree HEAD references/Hexalith.Builds` selects e2bbbd0893f586e4d447ef8358ff747ea3d34435; `tools/builds-publication-qualification.json` declares 73e60af8a1fcdf3f06726d5d1b6e1199cce778ee. Neither changed in this run. Exact commands: `run-with-temp python3 -B -m unittest discover -s tests/tooling/release_dispatch -p '*_test.py' -v` reports 16/17 passing, with the pin agreement failure; the same discovery command for `builds_publication_qualification` executes 60 tests with 3 failures/9 errors after the prerequisite failure (70 discoverable). Focused unaffected fallbacks pass 16/16 and 48/48 respectively. Owner: Jérôme Piquot / workspace-release maintainer. Consequence: broad qualification and story completion remain blocked; fixture passes do not authorize publication. Reopen trigger: explicitly authorized identity reconciliation followed by both exact full commands passing and exact-source push CI. The spec at that checkpoint forbade dependency/Builds pin changes in this implementation.
status: done 2026-12-01
archived: 2026-12-02
resolution: `caf7b1e992ea89dee2646dfe863e8904226bdfa8` aligns qualification, CI and release guards to approved Builds `28c6d245bcb1584efbb6e8e1cbbcb12b7feeb250` and preserves the former revision’s full OCI attestation inventory for recovery. Local tests passed, including 13 release-dispatch, 24 qualification and 181 publisher and recovery tests. [Exact-source push CI](https://github.com/Hexalith/Hexalith.Memories/actions/runs/46610223084) and [hosted qualification](https://github.com/Hexalith/Hexalith.Memories/actions/runs/46610222458) passed. All six hosted checkpoint records bind the clean implementation commit and the approved Builds gitlink.
note: 2026-11-15 — Owner decision D4 explicitly authorized reconciling only the qualification profile and current test expectation with existing committed/index/checkout Builds e2bbbd0893f586e4d447ef8358ff747ea3d34435. The two exact full commands now pass under run-with-temp: release_dispatch 17/17 (0.342 seconds), builds_publication_qualification 70/70 (28.896 seconds), both zero skips. Logs: artifacts/partial-release-d4-dispatch.log and artifacts/partial-release-d4-builds.log. Malformed/staged/checkout/helper drift refusals and immutable capture checks all executed. The local mismatch is resolved; this entry stays open for successful exact-source push CI. Owner: Jérôme Piquot / workspace-release maintainer. Consequence: no current clean-source CI qualification or live publication credit until that remaining trigger fires. No gitlink, release execution pin, D2 recovery allowlist, historical capture, setting, commit, push or release changed.
note: 2026-11-29 — Skipped. Already resolved. Successful push CI run 46276588535 at 3de244b8699b87f6f5dc99b3a429e0dedd79e8d2 used the matching qualification and committed Builds identity that remains selected.
note: 2026-12-01 — Commit `4f2719f6127f755ade9af0a3f0e95d5055fa2a61` introduced the mismatch. The current profile refused the advanced gitlink and exact-source hosted qualification failed. The release maintainer chose to keep and qualify the advanced revision. [Failure run](https://github.com/Hexalith/Hexalith.Memories/actions/runs/46602573354).

### DW-810: Measure the supported recovery bundle's peak disk footprint on the GitHub runner (unverified medium).

origin: migrated from attended ledger ('Deferred from: Story 30.5 independent workflow review R4 (2026-11-15)'), 2026-11-29
location: docs/dev/release-runbook.md; tools/container-publication-contract.py
source_spec: `_bmad-output/implementation-artifacts/spec-30-5-partial-release-recovery.md`
severity: medium
reason: R4 BH9. Downloaded ZIP, retained bundle, extraction and materialized OCI layouts coexist; the review supplied no supported-size/free-space or ENOSPC execution. Owner: Jérôme Piquot / platform operations. Consequence: runner capacity for a full live release bundle is unqualified. Reopen trigger: measure a supported bundle's peak filesystem usage and runner free space, or reproduce a controlled capacity failure, before selecting cleanup/capacity changes. Offline tiny fixtures are not capacity evidence.
status: done 2026-11-29
archived: 2026-12-02
resolution: The complete ten-package, five-image bundle reached 3,757,355,008 allocated bytes in the 4 GiB local control. An actual ENOSPC during metadata extraction removed temporary extraction, preserved the verified download and left destination writes at zero. The runbook records the reproduction and hosted measurement limits. Initial implementation: 75647bc586ee6340693965f97a6b4818591e80b1. Commit: e2a4e65a5873968fc18a0878c81d737533d85791.

### DW-807: Keep publication credentials out of the semantic-release prepareCmd build environment. This is the remaining half of Epic 30 retro F13, after `persist-credentials: false`.

origin: migrated from attended ledger ('Deferred from: code review of spec-30-7-epic-30-retro-blockers.md (2026-11-16)'), 2026-11-29
location: tools/pack-release.ps1; tools/container-publication-contract.py; tests/tooling/publish_containers
source_spec: `_bmad-output/implementation-artifacts/spec-30-7-epic-30-retro-blockers.md`
severity: medium
reason: Review finding 16 (medium, pre-existing). In `release.yml`, the "Run semantic-release" step passes `GITHUB_TOKEN`, `NUGET_API_KEY`, `HEXALITH_ZOT_USERNAME` and `HEXALITH_ZOT_API_KEY` to the whole semantic-release process tree. That tree includes prepareCmd's `pack-release.ps1` (`dotnet build`/`pack`), which runs MSBuild targets and analyzers from every restored package. Story 30.7 removed only the persisted `.git/config` token. Owner: Jérôme Piquot. Consequence: a compromised restored package or build target could read the one-hour NuGet key or the registry credentials during preparation. Reopen trigger: the next change to the release publication hooks (`.releaserc.json`, `publish-release.ps1` or `pack-release.ps1`), or the A4 "Release-path failure-handling residuals" story, whichever comes first. Settle by scoping each secret to the step or child process that needs it, for example by packing before credentials enter the environment.
status: done 2026-11-29
archived: 2026-12-02
resolution: Real child-process fixtures verify that package and container SDK invocations exclude publication credentials, including on failure. Trusted verifier probes retain the GitHub and Zot credentials they require. Release orchestration passed 9 cases and the container publication contract passed 58. Runner-level isolation is tracked by DW-812. Commit: b56e9059c3650cf22f560eda0d86b0498dee3f0b.

### DW-774: Report incomplete Redis key coverage when a known cluster shard has no reachable primary.

origin: migrated from attended ledger ('Deferred from the 2026-11-20 repository audit'), 2026-11-28
location: src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-tenant-isolation-diagnostics.md`
severity: medium
reason: The scanner proceeds with any connected primary and does not account for expected slot ownership. A cluster-topology check needs to distinguish missing shard coverage from a disconnected seed or a completed failover.
status: done 2026-12-01
archived: 2026-12-02
resolution: Cluster scans use a fresh, agreed map and return incomplete coverage when a slot owner, an advertised primary view, or topology evidence is unavailable. The live replay verified failover and idle or importing zero-slot nodes. See [the Redis coverage verification](spec-dw-774-redis-slot-coverage.md).
note: 2026-11-28 — Skipped. A live three-primary Redis 7.4 test showed StackExchange.Redis 3.4.35 blocks current topology queries with AllowAdmin=false, and ConfigureAsync left a discovered primary’s migrating-slot view stale. A supported fresh read path is required to distinguish healthy, failover, and incomplete coverage.
note: 2026-11-28 — Skipped. A fresh three-primary Redis 7.4.12 replay confirmed that the pinned client rejects typed and generic CLUSTER topology reads with AllowAdmin=false. ROLE has no slot coverage and ConfigureAsync left the migrated-slot view stale. A supported fresh read or a separately approved diagnostic identity is required.

### DW-824: Keep the hybrid fusion candidate set stable across pages.

origin: migrated from attended ledger review of spec-ten-deferred-search-response-reliability.md, 2026-11-30
location: src/Hexalith.Memories.Server/Search/HybridSearchService.cs; tests/Hexalith.Memories.IntegrationTests/Search/HybridSearchApiIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-ten-deferred-search-response-reliability.md`
severity: medium
reason: HybridSearchService sizes each axis candidate set from offset plus maxResults before fusion. With equal weights and axis rankings [A, X] and [B, X], the first page of size one returns A and the second can return A again after X gains two contributions. A stable retrieval window or continuation design needs its own ranking and latency validation.
status: done 2026-11-30
archived: 2026-12-02
resolution: 7cf7c9a61b424d517391147dd263bad8175c1528 — Fusion and reranking use stable, bounded axis prefixes before paging. Live two-axis paging, deep pages, and capped Redis prefixes passed.
note: Remediation runtime checklist is not applicable to the read-only retrieval and ranking change.

### DW-825: Reuse a quickstart sample case when other cases push it outside the default case-list page.

origin: migrated from attended ledger review of spec-ten-ordered-deferred-work-follow-up.md, 2026-11-30
location: src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs; src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs; tests/Hexalith.Memories.IntegrationTests/Cases/CaseEndpointIntegrationTests.cs
source_spec: `_bmad-output/implementation-artifacts/spec-ten-ordered-deferred-work-follow-up.md`
severity: medium
reason: The server's default 100-case limit can omit an older sample before the wizard can match its name. The client and server now apply the same deterministic order. An exact-name filter or a lookup needs compatible REST and client behavior.
status: done 2026-11-30
archived: 2026-12-02
resolution: 5dc10bb4acc402725cdcf2a5a8542fb5eb9b5a6d — The tenant-scoped exact-name filter runs before the limit. Live REST proof covered an item beyond the 100-case default, tenant separation, name encoding and tie-breaking.
note: Remediation runtime checklist Category 3 is covered by tenant ownership and exact-name checks, the live foreign-tenant negative and wizard reuse without case creation.

### DW-782: Update the McpCli proprietary-surface census for the probe

origin: Story 31.2 November 28 rollout-spec review (Edge 6), 2026-11-28
location: references/Hexalith.McpCli/tools/proprietary-surfaces/v1/amendments/1.0.14.json
source_spec: `_bmad-output/implementation-artifacts/spec-31-2-runtime-dapr-secret-store-migration-2.md`
severity: medium
reason: Lines 1440–1443 of the exact-source census pin `tools/probe-dapr-secret-scope.sh` for the memories-mcp identity at SHA-256 `b932a85ad5dfb7491984b24e36fc9722962162b6bcb71491323b5528b38ab895`, the probe bytes from commit `0a4e76ae` through `3662d5be`. File the amendment in Hexalith.McpCli for the final probe bytes, SHA-256 `d1c13491052c5e7f556c95b86d0611d2d6eee65de90698dfefd2e471957ea7df` (updated from `049756fd2999cbeb1311539b9c88171f75ed0c57609b98fa7bee213c36fea120` after Epic 31 retro A4 added CR/LF token validation), before the next Memories gitlink update there. Re-derive the target if the probe changes again. Owner: Memories Maintainer with the McpCli owner.
status: done 2026-12-01
archived: 2026-12-02
resolution: Already resolved by pinned Hexalith.McpCli amendment 1.0.22. The approved memories-mcp probe digest matches the tracked tools/probe-dapr-secret-scope.sh.
note: 2026-11-29 — Skipped. The pinned and current upstream McpCli census end at 1.0.16 and still bind the probe to the older Memories source. The final d1c13491 digest requires the McpCli owning maintainer’s exact approval and a new append-only receipt.
note: 2026-12-01 — Skipped as already resolved upstream. The McpCli pin `4dea2534d4b5e20765acb16753f884e43bb6160d` includes amendment 1.0.22 from `8f445dd340e39634bad3e3504be8981d8b00607e`. Its `memories-mcp` record approves SHA-256 `9898246686f2ad0dd2617d2fe367ba52517289e518aa433ca702f6e4b6ef2373`, which matches the current tracked probe.

### DW-790: Check the access-telemetry linkage tool for the nc half-close cancellation

origin: Story 31.2 November 22 review (maybe-false), normalized by the November 28 second code review, 2026-11-28
location: tools/verify-access-telemetry-c1-linkage.ps1
source_spec: `_bmad-output/implementation-artifacts/spec-31-2-runtime-dapr-secret-store-migration.md`
severity: medium
reason: Unverified. The Story 31.2 evidence shows that BusyBox nc half-closes at stdin EOF and that daprd then cancels an in-flight secret-store read. The linkage tool sends state requests the same way, through `printf ... | nc -w 5 127.0.0.1 3500` at line 316. It is parked under DW-730, so nothing runs it today. Settle by replaying its request against a local daprd with an outbound-backed store, or by switching to the `nc -e` transport used by the Story 31.2 probe. Owner: Story 27.3 / Memories Maintainer. Reopen trigger: DW-730's production-enablement trigger fires.
status: done 2026-12-01
archived: 2026-12-02
resolution: The collector's exact BusyBox command canceled the disposable PostgreSQL-backed Dapr state read. The same request over a connection held open returned empty HTTP 204 after a verified database lock wait. See [the repeatable verification](spec-dw-790-linkage-half-close-verification.md). The Story 27.4 follow-up retains permanent canonical transport correction and live qualification.
note: Moved from the free-form list nested under DW-735, where it had no ID.
note: 2026-11-29 — Skipped. The linkage collector inherits DW-730’s Production lifecycle enablement trigger, which remains pending.
note: 2026-11-30 — Skipped. The canonical linkage transport remains parked with Production enablement. The historical external collector correction covers a separate accepted capture.

### DW-799: Diagnose the intermittent C1.15 stream-budget chronology refusal.

origin: Full tooling verification of the tenant data deferred-work batch, 2026-11-28
location: tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py; tools/verify-access-telemetry-c1.ps1
severity: low
reason: One tooling attempt rejected the retained packet in test_producer_exact_stream_limit_and_aggregate_occurrences_are_bounded with artifact-command-chronology. The first attempt and the final 40-case group on 1dd0c8be18bc4e52306179de39fc1b8c25682a54 passed. Capture the failing command intervals and host clock behavior on recurrence while preserving chronology validation.
status: done 2026-11-30
archived: 2026-12-02
resolution: 6e57c64710690c4f534ad5b7a022a225f17bf481 — Three affected fixtures preserve bounded command intervals and host clock samples on refusal. Both readers retained strict chronology under a controlled cross-ledger overlap. A monitored replay observed a backward realtime step, and the historical cause remains undetermined.
note: 2026-11-29 — Skipped. The exact fixture and five monitored reruns passed. A controlled 2 microsecond overlap captured the command intervals and confirmed the chronology refusal. The historical cause remains unknown. Revisit when a fresh failure preserves its receipt intervals and host clock samples.

### DW-813: Diagnose removal of live AppHost containers during the integration suite.

origin: deferred release batch full-suite verification, 2026-11-29
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs
severity: medium
reason: The initial unfiltered Release run lost its OpenBao, Redis and FalkorDB containers together while the DCP controller was still running. Docker events recorded the removals at 18:28:39 CET. OpenBao recovery and subsequent shared-fixture tests failed. A fresh five-case OpenBao run and the full suite rerun passed. Correlate DCP lifecycle and Docker removal events on recurrence so active fixture resources can be distinguished from abandoned ones.
status: done 2026-11-29
archived: 2026-12-02
resolution: 399a5fb0c30fb5f01b9b9003a7db3e8c45b43975 records a bounded Docker removal timeline scoped to the affected topology’s creator PID and start label, plus the AppHost stopping time and DCP liveness at report time. The nightly project source link was added in ecb64caa3531d897a8998f772b76b631576f0700. The controlled Docker removal, 70 focused fixture checks, five live OpenBao tests, and full Release suite passed. The historical removal initiator remains undetermined.

### DW-820: Keep authenticated C1 metadata requests on the intended loopback endpoint.

origin: C1 evidence collector review, 2026-11-30
location: tools/verify-access-telemetry-c1.ps1; tools/access-telemetry-c1-component-backend.ps1
source_spec: `_bmad-output/implementation-artifacts/spec-dw-814-bound-c1-metadata-response.md`
severity: high
reason: An isolated BusyBox fixture confirmed the inherited transport can send its credential header to a redirect recipient or a configured proxy. Any replacement needs exact command declarations and disposable transport verification.
status: done 2026-11-30
archived: 2026-12-02
resolution: 4d73df3e07c6d9ca0ccd93c06550b1d022692e8f — Both collectors send a single loopback request, with bounded reads and refusal of redirects or malformed responses. Digest-pinned Dapr and Alpine replays passed.

### DW-821: Preserve in-limit C1 metadata body bytes until validation.

origin: C1 evidence collector review, 2026-11-30
location: tools/verify-access-telemetry-c1.ps1; tools/access-telemetry-c1-component-backend.ps1; tools/access_telemetry_c1_capture_streams.py
source_spec: `_bmad-output/implementation-artifacts/spec-dw-814-bound-c1-metadata-response.md`
severity: medium
reason: A disposable shell replay confirmed that the inherited command substitution removes an embedded NUL before the JSON reader sees it. The response cap has independent byte-count proof.
status: done 2026-11-30
archived: 2026-12-02
resolution: 96b1e9b9784ff4bc66b721a0958c29bfdec516b7 — The probe preserves exact in-limit body bytes. Strict metadata validation refuses malformed input, and accepted PG2 capture bytes remain independently inspectable.

### DW-822: Independently verify C1.15 container incarnation from retained Pod streams.

origin: C1 evidence collector review, 2026-11-30
location: tools/access_telemetry_c1_capture_streams.py; tests/tooling/access_telemetry_c1_interchange/test_capture_streams.py
source_spec: `_bmad-output/implementation-artifacts/spec-dw-815-c1-runtime-container-incarnation.md`
severity: medium
reason: The collector compares both typed incarnation markers. The independent reader implements its existing narrower stable comparison and does not compare the retained markers. Preserve support for historical packets that lack the markers.
status: done 2026-11-30
archived: 2026-12-02
resolution: 922964ef90f384dac7b8caf76fe94fc4c60e1f1f — The independent reader validates and compares the lifecycle and daprd incarnation markers across reads, including compatibility with historical unmarked captures.

### DW-823: Isolate scheduler-sensitive PG2 verification fixture deadlines.

origin: C1 evidence collector review, 2026-11-30
location: tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-dw-799-c1-command-chronology-diagnostics.md`
severity: low
reason: The Git deadline, late Git query, and command timeout fixtures failed timing checks during parallel .NET and tooling runs on 5fa5f0d4123e3985e6c9c0f4bb7f93d054368a08. All three passed on a serial retry without changes. Separate collector timing proof from the fixture watchdog and preserve the production deadlines.
status: done 2026-11-30
archived: 2026-12-02
resolution: 63bd0c56aea535b34a6a47c0e568e9ac8c45f855 — Fixture watchdogs are independent of collector deadlines. The affected regressions verify the deadline and final recheck outcomes.

### DW-21: 12.4-RV20: accepted. Strict literal per-SHA replay evidence is a

origin: migrated from legacy ledger ("Story 15.5 Triage Rollup (2026-05-15)"), 2026-09-01
location: _bmad-output/implementation-artifacts/12-4-baseline-failures-sweep.md; tools/test-release.ps1; tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs
reason: - **12.4-RV20 - accepted.** Strict literal per-SHA replay evidence is a release-quality proof candidate, not a runtime defect. Ancestry-based HEAD-inheritance proof remains acceptable for existing close-out evidence; Story 19.3 declines to schedule a strict replay evidence story now. - ID: 12.4-RV20 - Status: accepted - Source story: 15-5-deferred-register-triage-sweep - Target artifact: _bmad-output/implementation-artifacts/12-4-baseline-failures-sweep.md; tools/test-release.ps1; tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs - Re-open trigger: A release post-mortem traces a regression to a test that existed at one of the named anchor SHAs but was silently fixed before HEAD, or a release-quality story explicitly requests strict literal replay evidence over ancestry-based proof. - Rationale: Story 19.3 (2026-06-30) reviewed the release-evidence need (AC1) and accepts ancestry-based HEAD-inheritance proof as sufficient for current close-out evidence, declining to create the proposed "Strict Release Baseline Replay Evidence" story until the re-open trigger fires. This governance sweep does not run historical checkout/build/test lanes or mutate release tooling. Owner: release maintainer.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-359 (12.4-RV20), which retains the strict per-SHA replay trigger. Story 19.3 accepted ancestry evidence. No historical replay is claimed.
note: 2026-11-24 — Skipped. Story 19.3 accepted ancestry evidence, and no trigger justifies historical replay through the retired release lane.

### DW-46: 15.2-RV2: accepted. Actor reindex tests lost same-Provider/different-Model isolation.

origin: migrated from legacy ledger ("Deferred from: code review of 15-2-provider-model-dimension-registry (2026-05-14)"), 2026-09-01
location: tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs
reason: - **15.2-RV2 - accepted.** Actor reindex tests lost same-Provider/different-Model isolation. - ID: 15.2-RV2 - Status: accepted - Source story: 15-2-provider-model-dimension-registry - Target artifact: tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs - Re-open trigger: Registry adds a second model under Google or Ollama, OR `GetBreakingChangeFields` regresses to flag only provider changes. - Rationale: Tests now switch Provider AND Model (Google→Ollama) instead of Model-only; same-provider/model-change reindex-trigger coverage cannot be restored inside this story because the closed registry currently lists exactly one model per provider. Story 19.4 (2026-06-30) confirmed the closed registry still lists exactly one model per provider (Google + Ollama only), so same-provider/different-model reindex coverage stays trigger-bound and accepted until a supported provider gains a second model or `GetBreakingChangeFields(...)` regresses. Natural future home: provider-registry model-expansion tests when a second model lands under one provider. Owner: Server test maintainer.
status: done 2026-12-03
archived: 2026-12-03
note: 2026-11-24 — Skipped. Each provider still has only one registered model, so a valid model-only actor transition cannot be constructed.
resolution: The actor update tests use an isolated two-model fixture to verify model-only refusal without force and persisted reindexing with force in both directions. The normal actor constructor still rejects the unregistered model. The focused Server suites passed all 252 cases after review. See [the DW-46 verification](spec-dw-46-model-only-reindex.md).

### DW-86: 13.6-RV3: carried forward. `EmbeddingVectorMigrationService` retains string-shaped error returns from `ValidateOptions` and `TryBuildTargetConfig` and routes all operator-visible failures through the structured `EmbeddingMigrationResult` surface. Adopting Hexalith's `ValueOrError<T>` convention requires a project reference to `Hexalith.Commons` (`src/libraries/Hexalith.Commons/Errors/ValueOrError{T}.cs` + `ApplicationError.cs`), which is in this story's forbidden-by-default file scope and would cascade through `Hexalith.Memories.Server`'s reference graph. The internal helpers feed exactly one consumer (the orchestrator) which immediately wraps each message into the public `EmbeddingMigrationResult`, so the local string shape is structurally equivalent to a `ValueOrError<T>` for this surface. Re-open trigger: a Hexalith-wide audit of result-pattern adoption that drops the `Hexalith.Commons` cross-project boundary, or any feature that needs to surface migration errors with `ApplicationError`'s richer shape (Title/Detail/TechnicalDetail/Arguments/Category) rather than a flat operator sentence.

origin: migrated from legacy ledger ("Carried forward by Story 14.4 (2026-05-04)"), 2026-09-01
location: src/libraries/Hexalith.Commons/Errors/ValueOrError{T}.cs
reason: - **13.6-RV3 — carried forward.** `EmbeddingVectorMigrationService` retains string-shaped error returns from `ValidateOptions` and `TryBuildTargetConfig` and routes all operator-visible failures through the structured `EmbeddingMigrationResult` surface. Adopting Hexalith's `ValueOrError<T>` convention requires a project reference to `Hexalith.Commons` (`src/libraries/Hexalith.Commons/Errors/ValueOrError{T}.cs` + `ApplicationError.cs`), which is in this story's forbidden-by-default file scope and would cascade through `Hexalith.Memories.Server`'s reference graph. The internal helpers feed exactly one consumer (the orchestrator) which immediately wraps each message into the public `EmbeddingMigrationResult`, so the local string shape is structurally equivalent to a `ValueOrError<T>` for this surface. Re-open trigger: a Hexalith-wide audit of result-pattern adoption that drops the `Hexalith.Commons` cross-project boundary, or any feature that needs to surface migration errors with `ApplicationError`'s richer shape (Title/Detail/TechnicalDetail/Arguments/Category) rather than a flat operator sentence.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-40, which remains open for richer Commons error metadata or a wider result-convention change.
note: 2026-11-24 — Skipped. Duplicates the migration error-shape decision in DW-40, which requires wider dependency scope.

### DW-102: 13.6-RV3: Migration tool surfaces use ad-hoc string error returns + exit codes rather than `ValueOrError<T>`. `src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs` — `ValidateOptions` returns `string?`; result construction is manual. Hexalith convention prefers `ValueOrError<T>` for expected business failures. Re-open trigger: a refactor of the migration service surface, or a Hexalith-wide audit of result-pattern adoption.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.6 (2026-05-03)"), 2026-09-01
location: src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs
reason: - **13.6-RV3 — Migration tool surfaces use ad-hoc string error returns + exit codes rather than `ValueOrError<T>`.** `src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs` — `ValidateOptions` returns `string?`; result construction is manual. Hexalith convention prefers `ValueOrError<T>` for expected business failures. Re-open trigger: a refactor of the migration service surface, or a Hexalith-wide audit of result-pattern adoption.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-40. Its open 13.6-RV3 disposition retains the migration-error-shape decision and dependency trigger.
note: 2026-11-24 — Skipped. Duplicates DW-40 and DW-86, whose richer error shape depends on a cross-module decision.

### DW-114: 13.3-RV9: No per-tenant circuit-breaker on persistent OIDC 401s. `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:213-234` — AC5 mandates "exactly once" per request. Across many requests with a misconfigured client, each call still hits the IdP. Re-open trigger: a production incident where Keycloak traffic spikes correlate with embedding 401 storms.

origin: migrated from legacy ledger ("Deferred from: code review of story-13.3 (2026-05-02)"), 2026-09-01
location: src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:213-234
reason: - **13.3-RV9 — No per-tenant circuit-breaker on persistent OIDC 401s.** `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs:213-234` — AC5 mandates "exactly once" per request. Across many requests with a misconfigured client, each call still hits the IdP. Re-open trigger: a production incident where Keycloak traffic spikes correlate with embedding 401 storms.
status: done 2026-12-03
archived: 2026-12-03
note: 2026-11-24 — Skipped. The trigger requires a production OIDC retry storm, and circuit-breaker timing and tenant partitioning need an operational decision.
resolution: Persistent gateway or token-endpoint 401s now trip a tenant- and configuration-scoped cooldown with one generation-protected recovery probe. Debug source build and 210 focused embedding/OIDC tests passed. See [the DW-114 verification](spec-dw-114-oidc-unauthorized-circuit.md).


### DW-193: Story-9.3-ObservationWindowConfig. The 24h observation window is hardcoded in `HandlerRegistryService.ObservationWindow`. Making it configurable per-tenant complicates Redis TTL (TTL must exceed the widest possible window) and global-config awkwardness. Re-open trigger: first operator explicitly requests a non-24h window in a real deployment.

origin: migrated from legacy ledger ("Deferred from: Story 9.3 Handler Registration & Mismatch Detection (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Story-9.3-ObservationWindowConfig.** The 24h observation window is hardcoded in `HandlerRegistryService.ObservationWindow`. Making it configurable per-tenant complicates Redis TTL (TTL must exceed the widest possible window) and global-config awkwardness. **Re-open trigger:** first operator explicitly requests a non-24h window in a real deployment.
status: done 2026-12-03
archived: 2026-12-03
note: 2026-11-24 — Skipped. No operator request defines the replacement window or how the observation retention should grow.
resolution: Both handler endpoints resolve a validated 1–24 hour window by exact tenant ID, defaulting to 24 hours. Physical observation and discovery retention remains 48 hours. The reviewed Debug source builds and all 97 focused tests passed. See [the DW-193 verification](spec-dw-193-tenant-observation-window.md).

### DW-204: Source-prefix observation granularity / true per-handler fidelity.

origin: migrated from legacy ledger ("Deferred from: code review of 9-3-handler-registration-and-mismatch-detection (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Source-prefix observation granularity / true per-handler fidelity.** The current observation store records tenant + aggregateType + eventType only; it does not persist the CloudEvent `source` or matched `SourceToTenantMap` prefix. As a result, `HandlerRegistryService` duplicates one tenant-wide observation set across every row, `StaleHandler` can only mean "tenant saw nothing" rather than "this configured sourcePrefix saw nothing", and `UnhandledEventType` remains heuristic versus the real longest-prefix router on `source`. Re-open trigger: first operator/reporting need for true per-`sourcePrefix` fidelity, or any follow-up story that revisits the observation-store write model.
status: done 2026-12-03
archived: 2026-12-03
note: 2026-11-24 — Skipped. A handler-keyed observation contract requires coordinated producer and subscriber identity semantics.
resolution: New observations carry the exact winning configured prefix through routing, storage, and diagnostics. Missing or unattributed evidence is not used to assert a route is stale. Debug solution and 136 focused unit plus one real Dapr/Redis isolation and purge test passed. See [the DW-204 verification](spec-dw-204-routed-handler-observations.md).

### DW-205: Rolling 24h counts in `RedisObservedEventTypeStore`.

origin: migrated from legacy ledger ("Deferred from: code review of 9-3-handler-registration-and-mismatch-detection (2026-04-25)"), 2026-09-01
location: n/a
reason: - **Rolling 24h counts in `RedisObservedEventTypeStore`.** `GetObservedTypesAsync` currently reads last-seen membership from the zset and counts from a lifetime `HINCRBY` hash, so `eventsProcessedCount` and per-type counts are not truly window-bounded. Accurate rolling counts require a different write model (per-occurrence events, rolling buckets, or another substrate) rather than a small read-side patch. Re-open trigger: when the observation-store model is next revised — ideally in the same change as the source-prefix-fidelity fix so the write/read contracts only churn once.
status: done 2026-12-03
archived: 2026-12-03
note: 2026-11-24 — Skipped. An exact sliding window needs a new aggregation model for the current Dapr-backed observation store.
resolution: Tenant and routed occurrence counts now use bounded UTC-minute buckets with exact last-seen visibility and safe concurrent read and write handling. Debug source builds, 94 focused unit tests, and one real Dapr/Redis isolation test passed. See [the DW-205 verification](spec-dw-205-rolling-observation-counts.md).

### DW-214: F9: `OrphanSemanticIndexReconciler` interval-based re-run. Currently one-shot startup sweep only (per D3 decision pending). Re-open if post-startup SIGKILL-during-provisioning produces orphan NL indexes in production.

origin: migrated from legacy ledger ("Deferred from: code review of 9-2-dual-embedding-and-causal-chain-indexing committed-branch (2026-04-24)"), 2026-09-01
location: n/a
reason: - **F9 — `OrphanSemanticIndexReconciler` interval-based re-run.** Currently one-shot startup sweep only (per D3 decision pending). Re-open if post-startup SIGKILL-during-provisioning produces orphan NL indexes in production.
status: done 2026-12-03
archived: 2026-12-03
note: 2026-11-24 — Skipped. Periodic orphan cleanup needs a guard against racing live provisioning; the one-shot startup policy remains in effect.
resolution: A 15-minute sweep atomically rechecks the index definition, active aliases, and migration state before removing only an unbound orphan definition. Documents are retained. Both Debug builds and all 13 focused and live Redis tests passed. See [the DW-214 verification](spec-dw-214-periodic-orphan-index-reconciliation.md).

### DW-249: AppHost token propagation uses process-env side effects

origin: migrated from legacy ledger ("Deferred from: code review of 6-4-pipeline-state-persistence-and-zero-data-loss (2026-04-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs:183-198
reason: - **AppHost token propagation uses process-env side effects** — `ApplyProcessEnvironmentTokens` seeds `APP_API_TOKEN` / `DAPR_API_TOKEN` into the AppHost process environment because CommunityToolkit.Aspire.Hosting.Dapr 9.7 does not expose a sidecar-scoped env API. Tokens leak to every child container/subprocess and are never unset. Revisit when the toolkit exposes a sidecar-env builder. [src/Hexalith.Memories.AppHost/Program.cs:183-198]
status: done 2026-12-03
archived: 2026-12-03
resolution: Standalone AppHost capture preserves documented inputs and clears ambient credentials and aliases. The intended apps and Dapr sidecars receive the pair through scoped parameters. A real spawned child inherited neither credential, and seven enabled live integration tests passed. See [DW-249 implementation and verification](spec-dw-249-scope-local-dapr-tokens.md).
note: 2026-11-24 — Skipped. The pinned toolkit can scope sidecar annotations, but Aspire child executables still inherit the documented ambient token inputs. Removing the redundant process assignments alone leaves that exposure. Closure needs an AppHost-scoped token source compatible with existing operators or verified filtering of inherited values.

### DW-273: Task 8.7 — `RateLimiterSizingValidator` (Winston promoted, Improvement AB).

origin: migrated from legacy ledger ("Deferred from: 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Task 8.7 — `RateLimiterSizingValidator` (Winston promoted, Improvement AB).** Validator emits `9163 RateLimiterUnderSizedForEvents` at Warning when a tenant's `EmbeddingRateLimiterActor` ceiling is below `sustainedUsage * 2` over a 15-min sliding window. Core dual-embedding path ships without the validator; the degraded-state queue path already protects against cascade failure under doubled API volume. Follow-up: add `RateLimiterSizingValidator.cs` that reuses the retry hosted service's scheduling slot, plus unit tests `.SustainedUnderSizing_Emits9163 / .TransientBurst_DoesNotEmit / .CeilingSufficient_DoesNotEmit`.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-208, the same Task 8.7 sizing validator and 9163 warning. The production sizing trigger remains open.
note: 2026-11-24 — Skipped. This is the sizing validator tracked by DW-208. No production measurement has triggered a sizing policy and the actor still exposes no sustained-utilization signal.

### DW-274: Task 8.8 — `memories retry-nl-embeddings` CLI surface (Improvement F).

origin: migrated from legacy ledger ("Deferred from: 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: n/a
reason: - **Task 8.8 — `memories retry-nl-embeddings` CLI surface (Improvement F).** Dead-letter inspection + re-enqueue is interim via `redis-cli` commands (documented in operator runbook section 10.1.3). Follow-up: add the sub-command to `Hexalith.Memories.Cli` once that project surfaces — current story scope ships no CLI project. Interim commands: `redis-cli ZCARD nl-embedding-retry-dead:{tenant}` + `redis-cli ZRANGEBYSCORE ... | xargs redis-cli ZADD nl-embedding-retry:{tenant} ...`.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-209, the same Task 8.8 retry dead-letter operation. The compatibility CLI remains frozen and a designated owner is still required.
note: 2026-11-24 — Skipped. The new command would extend the frozen proprietary CLI. The dead-letter operation needs an authorized McpCli contract or another designated owner, as recorded in DW-209.

### DW-280: Per-tenant LLM provider configuration (Phase 2 per architecture L1254).

origin: migrated from legacy ledger ("Deferred from: 9-2-dual-embedding-and-causal-chain-indexing (2026-04-24)"), 2026-09-01
location: deploy/dapr/components/conversation-llm.yaml
reason: - **Per-tenant LLM provider configuration (Phase 2 per architecture L1254).** MVP ships one system-wide `llm` DAPR Conversation component. Operators swap providers by editing `deploy/dapr/components/conversation-llm.yaml` (no code change required). Per-tenant LLM is tracked as a Phase 2 follow-up.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-211, which remains open for the Phase 2 provider, credential, and per-tenant routing decision.
note: 2026-11-24 — Skipped. This duplicates the Phase 2 provider selection and credential-routing decision already recorded in DW-211.

### DW-380: 12.4-RV20: out of 14.1 scope (Story 12.4 strict-literal AC #1 evidence drill).

origin: migrated from legacy ledger ("Closed by: Story 14.1 CI Story-Scope Enforcement Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **12.4-RV20** — out of 14.1 scope (Story 12.4 strict-literal AC #1 evidence drill).
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-359, which retains the Story 12.4 strict per-SHA replay requirement and its reopen trigger.
note: 2026-11-24 — Skipped. Duplicates DW-359 (12.4-RV20).

### DW-389: W3..W11, W13, W14, W17, W18, W20..W24

origin: migrated from legacy ledger ("Closed by: Story 14.2 Release Pipeline Audit Hardening (2026-05-04)"), 2026-09-01
location: n/a
reason: - **W3..W11, W13, W14, W17, W18, W20..W24** — out of 14.2 scope (CI workflow, test infra, and contracts/CLI hardening unrelated to the release-lane audit). 14.2 limits its file scope to release-pipeline artifacts.
status: done 2026-12-03
archived: 2026-12-03
resolution: Retired the Story 14.2 out-of-scope umbrella pointer. The individual Story 11.1/11.2 W3–W24 records retain their own dispositions and triggers.
note: 2026-11-24 — Skipped. This is an umbrella pointer for the 11-1/11-2 review items W3–W24, which have their own entries DW-311 to DW-330. Those entries are done or carry their own skip reasons.

### DW-412: 1.1-RR1. Process-wide environment mutation when wiring DAPR API tokens.

origin: migrated from legacy ledger ("Deferred from: code review of 1-1-project-scaffolding-and-single-command-boot (2026-05-16)"), 2026-09-01
location: src/Hexalith.Memories.AppHost/Program.cs
reason: - **1.1-RR1. Process-wide environment mutation when wiring DAPR API tokens.** `ApplyProcessEnvironmentTokens` sets `APP_API_TOKEN`/`DAPR_API_TOKEN` on the AppHost process so spawned daprd sidecars inherit them, but the variables persist for every child process the AppHost spawns afterwards. - ID: 1.1-RR1 - Status: accepted - Source story: 1-1-project-scaffolding-and-single-command-boot - Target artifact: src/Hexalith.Memories.AppHost/Program.cs - Re-open trigger: A child-process leak surfaces in audit (token visible in unrelated process env), or CommunityToolkit.Aspire.Hosting.Dapr exposes a per-sidecar env API that replaces the global mutation. - Rationale: CommunityToolkit.Aspire.Hosting.Dapr 9.7 has no sidecar-specific env-builder API; the documented workaround is process env inheritance, and the AppHost only runs in development/CI/staging where the surface area is tightly scoped.
status: done 2026-12-03
archived: 2026-12-03
resolution: DW-249 and commit bf226788 replaced process-wide Dapr token inheritance with AppHost-scoped propagation. The real child-process and enabled-lane verification is in spec-dw-249-scope-local-dapr-tokens.md.
note: 2026-11-24 — Skipped. Duplicates DW-249 (process-environment token propagation), which records why removing the process assignments alone does not close the exposure.

### DW-478: ID: 17.1-CR3

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Omitted Details Expansion UX); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesTrustStrip.razor`; `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor
reason: - ID: 17.1-CR3 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Omitted Details Expansion UX); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesTrustStrip.razor`; `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor` - Re-open trigger: before omitted detail groups or expansion handles are exposed in any web cockpit, lens, copy/export, or command surface. - Rationale: Omitted detail expansion needs a deliberate disclosure pattern with token-budget, authorization, and backend-degradation semantics; adding ad hoc fields to the Trust Strip would make the state grammar harder to reason about.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-460, which remains open for the approved disclosure and authorized expansion-handle resolver. Safe re-run guidance does not complete that work.
note: 2026-11-25 — Skipped. Duplicate of DW-460. The web recovery panel has safe re-run guidance, and the expansion handles are opaque without an authorized resolver.

### DW-486: ID: 17.1-CR11

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 17.7 Runnable Web Specimen and Browser/AT Accessibility Gap Closure); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor
reason: - ID: 17.1-CR11 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 17.7 Runnable Web Specimen and Browser/AT Accessibility Gap Closure); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor` - Re-open trigger: during the first screen-reader pass or host-level landmark/heading audit for the web cockpit. - Rationale: Landmark verbosity is a real browser/assistive-technology concern. It should be fixed with screen-reader evidence rather than guessed from host-less markup.
status: done 2026-12-03
archived: 2026-12-03
resolution: The specific 17.1-CR11 landmark issue was addressed in DW-468. DW-482 retains the outstanding live screen-reader and broader product accessibility proof.
note: 2026-11-25 — Skipped. Duplicate of DW-468. Story 17.7 used a checklist and did not run an OS screen reader.

### DW-492: ID: 17.1-CR17

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor
reason: - ID: 17.1-CR17 - Status: carried-forward - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (future web story: Evidence Metadata and Trust Semantics Surfacing); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesSourceCitationStack.razor` - Re-open trigger: before source trust marks, external/local source distinction, or cross-case source cues are productized. - Rationale: Trust-mark badging needs a UX decision alongside source metadata and case visibility. Implementing it alone would risk adding a visual security claim without a shared legend.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-474, which remains open for a source classification contract and an approved local-versus-external trust legend.
note: 2026-11-25 — Skipped. Duplicates DW-474. The shared source trust legend and classification contract are still undefined.

### DW-493: ID: 17.1-CR18

origin: migrated from legacy ledger ("Triage: Story 17.1 deferred web items and architecture decisions (2026-07-06)"), 2026-09-01
location: _bmad-output/planning-artifacts/epics.md` (Story 25.7 Evidence Cockpit UX Conformance); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesGraphPathSummary.razor
reason: - ID: 17.1-CR18 - Status: accepted - Source story: 17-1-evidence-cockpit-and-trust-components - Target artifact: `_bmad-output/planning-artifacts/epics.md` (Story 25.7 Evidence Cockpit UX Conformance); `src/Hexalith.Memories.Web/Components/Evidence/MemoriesGraphPathSummary.razor` - Re-open trigger: the pinned Fluent UI package or FrontComposer adds a description-list primitive. - Rationale: Story 25.7 verified that the pinned Fluent V5 assembly has no `FluentDescriptionList`; the semantic `<dl>/<dt>/<dd>` fallback remains explicitly allowlisted under owner Story 25.7. - Evidence: `Epic17ConformanceAllowlist` description-list entries and `Epic17ConformanceRemediationTests.GraphSummary_PinnedFluentPackageHasNoDescriptionListPrimitive`.
status: done 2026-12-03
archived: 2026-12-03
resolution: Consolidated under DW-475. Story 25.7 accepted semantic HTML until a description-list primitive is available in the pinned component libraries.
note: 2026-11-25 — Skipped. Duplicates DW-475. The semantic description list remains the accepted fallback until the component libraries provide a primitive.

### DW-501: ID: MEM-2-ASPIRATE

origin: migrated from legacy ledger ("Parties Consumer Integration Intake (2026-05-27)"), 2026-09-01
location: docs/operations/deployment-configuration.md (maintained deploy-config contract) guarded by tests/Hexalith.Memories.Server.Tests/Deployment/DeploymentConfigurationContractTests.cs; a future aspirate/Aspir8 manifest-emission story stays unassigned until the re-open trigger fires.
reason: - ID: MEM-2-ASPIRATE - Status: accepted - Source story: 18-2-deployment-configuration-contract-publication - Target artifact: docs/operations/deployment-configuration.md (maintained deploy-config contract) guarded by tests/Hexalith.Memories.Server.Tests/Deployment/DeploymentConfigurationContractTests.cs; a future aspirate/Aspir8 manifest-emission story stays unassigned until the re-open trigger fires. - Re-open trigger: a downstream consumer needs ready-to-apply Kubernetes/Dapr manifests emitted from the AppHost topology rather than a hand-filled documented contract. - Rationale: Story 19.2 (2026-06-30) accepts the documented-contract approach as sufficient for current consumers and declines to schedule aspirate emission. The maintained deploy-config contract publishes every env/port/OTLP/pub-sub literal an operator must supply, and DeploymentConfigurationContractTests fails the build on doc<->code drift, so consumers fill kustomization placeholders today without generated manifests; no current consumer requires emitted manifests, and no aspirate tooling exists in src/** or tools/**. Per the 2026-05-27 "document now, defer aspirate" locked decision this is accept-until-trigger. Owner: AppHost / release maintainer.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 26.1 superseded the old Aspirate artifact request with the authoritative Kustomize base and production overlay, as recorded in docs/operations/deployment-configuration.md.
note: 2026-11-25 — Skipped. The maintained deployment contract still serves current consumers. No downstream need for generated apply-ready manifests is recorded.

### DW-536: The existing benchmark comparator happy-state progress indicator remains source-owned browser accessibility follow-up work.

origin: migrated from legacy ledger ("Deferred from: bmad-dev-auto review of spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure (2026-07-06)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md` summary: The existing benchmark comparator happy-state progress indicator remains source-owned browser accessibility follow-up work. evidence: The Story 17.7 review confirmed the browser specimen intentionally avoids claiming the benchmark happy-state progress-bar path as axe-clean because the underlying RCL/Fluent progress indicator produced `aria-prohibited-attr` browser accessibility evidence outside this specimen/test-only story's source ownership.
status: done 2026-12-03
archived: 2026-12-03
resolution: DW-535 and commit 66aa2f26 remediated the populated comparator and verified the scored-axis state with Chromium axe.
note: 2026-11-26 — Skipped. This entry repeats DW-535. The populated comparator remediation and Chromium evidence are recorded there.


### DW-545: [Decision resolved — document & accept] Commits `94eb4c8` and `376096d` bumped the `references/Hexalith.EventStore` and `references/Hexalith.FrontComposer` submodule gitlinks despite the story's "Never edit submodules" constraint.

origin: migrated from legacy ledger ("Deferred from: code review of spec-25-4-contract-persistence-separation-and-route-versioning (2026-07-12)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-25-4-contract-persistence-separation-and-route-versioning.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-25-4-contract-persistence-separation-and-route-versioning.md` summary: [Decision resolved — document & accept] Commits `94eb4c8` and `376096d` bumped the `references/Hexalith.EventStore` and `references/Hexalith.FrontComposer` submodule gitlinks despite the story's "Never edit submodules" constraint. evidence: Both gitlink changes are already published on `main`; `Hexalith.FrontComposer` (Web UI composer) is unrelated to the contract/persistence/route scope of Story 25.4. User decision 2026-07-12: document and accept rather than rewrite published history (same resolution as the Story 25.3 review of commit `8e92fe7`). No revert performed. If a future release surfaces an unintended FrontComposer or EventStore change, revisit this entry.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 25.4 records the maintainer decision to document and accept the published gitlink advances. No new dependency changes or history rewrite are implied.
note: 2026-11-26 — Skipped. Story 25.4 records the maintainer decision to accept the already published gitlink changes. There is no new dependency regression to remediate.

### DW-580: Creation-lock release in `DaprAggregateCaseMappingStore.ReleaseCreationLockAsync` deletes unconditionally and can release a rival instance's active lock after the holder's TTL lease expired.

origin: migrated from legacy ledger ("Deferred from: code review of spec-infrastructure-dependency-abstraction (2026-07-17)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-infrastructure-dependency-abstraction.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-infrastructure-dependency-abstraction.md` summary: Creation-lock release in `DaprAggregateCaseMappingStore.ReleaseCreationLockAsync` deletes unconditionally and can release a rival instance's active lock after the holder's TTL lease expired. evidence: `src/Hexalith.Memories.EventStore/DaprAggregateCaseMappingStore.cs:92-99` calls `DeleteStateAsync` without an owner token or ETag condition. Deferred as pre-existing: the prior Redis implementation used the same unconditional `DEL` after `SET NX`+TTL, so the migration preserved (did not introduce) this semantics; revisit if the F6 store design is reworked under the D1 review decision.
status: done 2026-12-03
archived: 2026-12-03
note: 2026-11-26 — Skipped. Dapr Redis reuses the first ETag when an expired key is recreated. Reading the owner and then issuing an ETag delete still permits a stale delete. Safe immediate release with a physical TTL needs an owner-conditional primitive and the recorded F6 design review.
resolution: The built-in Dapr store leaves leases to expire rather than deleting a replacement holder’s key. Already mapped cases still route immediately, and unmapped cases can retry while the old lease expires. Both Debug builds, 49 focused unit tests, and three live Dapr/Redis tests passed. See [the DW-580 verification](spec-dw-580-preserve-replacement-case-lease.md).

### DW-584: Reconcile the `20.5-A41-ACCESS-TELEMETRY-RETENTION` entry's now-partially-resolved non-canonical labels with the earlier tracking entry that named them.

origin: migrated from legacy ledger ("Deferred from: code review of spec-run-tests-and-fix-failures (2026-07-18)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-run-tests-and-fix-failures.md` summary: Reconcile the `20.5-A41-ACCESS-TELEMETRY-RETENTION` entry's now-partially-resolved non-canonical labels with the earlier tracking entry that named them. evidence: An existing entry (source_spec `spec-one-shot-artifact-tracking.md`, "Reconcile the access-telemetry retention deferred-entry schema...") named both `Target artifacts:` and `Re-open/claim trigger:` as non-canonical labels needing reconciliation. This spec's fix renamed both labels on the `20.5-A41-ACCESS-TELEMETRY-RETENTION` entry to the canonical singular form, but the other issues that same tracking entry names (a validator accepting incomplete accepted-debt metadata, contradictory proposed/applied and open-action wording) remain unresolved. Flagging so the earlier entry isn't treated as fully obsolete, nor its label-naming half duplicated as new work.
status: done 2026-12-03
archived: 2026-12-03
resolution: DW-572 records the reconciled field labels, accepted-debt validation, and proposal wording. The later DW-17 disposition and DW-730 production qualification boundary are unchanged.
note: 2026-11-27 — Skipped. DW-572 already reconciles the canonical labels, validation, and proposal wording. The 2026-11-01 scope reset records the later disposition of DW-17.

### DW-665: Reconnect fires only when the sidecar endpoint changes.

origin: migrated from legacy ledger ("Deferred from: code review of spec-24-6-graph-content-level-tenant-isolation-evidence (2026-08-13)"), 2026-09-01
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs
reason: - **Reconnect fires only when the sidecar endpoint changes.** - ID: 24.6-F5-W3 - Status: carried-forward - Source story: 24-6-graph-content-level-tenant-isolation-evidence - Target artifact: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs - Rationale: The guard is `if (currentDaprEndpoint != DaprSidecarHttpEndpoint)`, so a sidecar that restarts on the same port skips the reconnect entirely and the fixture keeps pooled connections to the killed process. The correct trigger condition (endpoint change **or** process restart) needs a restart signal the fixture does not currently expose. - Re-open trigger: The restart regression flakes with a connection error on an unchanged port, or a process-restart signal becomes available.
status: done 2026-12-03
archived: 2026-12-03
resolution: The fixture reconnects after a fresh primary Dapr listener rather than an OpenBao credential rotation, with a second readiness check for superseding listeners. The live same-port restart passed and read back actor state written before the restart. See [DW-665 implementation and verification](spec-dw-665-same-port-sidecar-reconnect.md).
note: 2026-11-27 — Skipped. The in-place identity-rotation flow already rebinds the first generation on an unchanged port. The existing OpenBao restart test checks the client generation and actor recovery.
note: 2026-11-28 — Skipped. Already covered. The in-place OpenBao rotation rebinds clients on an unchanged sidecar URI and the regression checks its new generation.

### DW-679: Restore/build still surfaces NU1903 for SSH.NET 2025.1.0.

origin: migrated from legacy ledger ("Deferred from: bmad-build review of spec-submodule-bumps-2026-08-11 (2026-08-13)"), 2026-09-01
location: _bmad-output/implementation-artifacts/spec-submodule-bumps-2026-08-11.md
reason: - source_spec: `_bmad-output/implementation-artifacts/spec-submodule-bumps-2026-08-11.md` summary: Restore/build still surfaces NU1903 for SSH.NET 2025.1.0. evidence: Pre-existing advisory warning observed during the Release package-mode verification of this dependency refresh; unrelated to the submodule gitlink bumps.
status: done 2026-12-03
archived: 2026-12-03
resolution: The current integration test assets resolve SSH.NET 2026.0.0, not the 2025.1.0 advisory pin. The exact-source Release screening build completed with zero warnings and errors and audits enabled.
note: 2026-11-27 — Skipped. The current Release asset graphs resolve SSH.NET 2026.0.0, and a clean Release solution build produced zero warnings.

### DW-834: Empty `Hexalith:Dapr:ApplicationTokenOverride` skips Dapr app-token checks in every environment, including Production.

origin: migrated from legacy ledger 860ad0b6:L4758, 2026-12-03
location: src/Hexalith.Memories.ServiceDefaults/Security/DaprApplicationTokenMiddleware.cs; src/Hexalith.Memories.ServiceDefaults/Security/DaprTokenStartupValidator.cs
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Deployment hosts ignore the override at request time and reject a configured override at startup. DaprApplicationTokenMiddlewareTests and DaprTokenStartupValidatorTests cover Production and Qualification.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
      summary: Empty `Hexalith:Dapr:ApplicationTokenOverride` skips Dapr app-token checks in every environment, including Production.
      evidence: Concurrent `DaprApplicationTokenMiddleware` change. Restrict the bypass to test/Development, or document and test missing-overlay vs env fallback.
      note: 2026-11-27 — Skipped. Already resolved for Production. The middleware ignores the override there and DaprTokenStartupValidator rejects configured overrides at startup. Existing tests prove both outcomes.

### DW-835: `addendum.md` still treats launch/release dates as assistant assumptions after Jerome confirmed 2027-01-01 / 2026-12-01.

origin: migrated from legacy ledger 860ad0b6:L4779, 2026-12-03
location: _bmad-output/planning-artifacts/addendum.md; _bmad-output/planning-artifacts/prd.md
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The current addendum and PRD agree on the prior dates, missed checkpoint, no-go and Administrator-owned reset. No current launch verdict is claimed.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
      summary: `addendum.md` still treats launch/release dates as assistant assumptions after Jerome confirmed 2027-01-01 / 2026-12-01.
      evidence: Concurrent planning review. Rewrite the Release decision paragraph so it does not contradict the PRD it must not override.
      note: 2026-11-30 — Skipped. Already addressed. The approved November 20 disposition and the current addendum identify the previously approved dates, the missed checkpoint, and the Administrator-owned reset.

### DW-836: G1 is rewritten as a hard protocol with no owning story while FR17/FR25 remain partial.

origin: migrated from legacy ledger 860ad0b6:L4791, 2026-12-03
location: _bmad-output/planning-artifacts/epics.md; _bmad-output/planning-artifacts/prd.md
source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Epic 33 assigns the engineering and corpus prerequisites to Stories 33.2, 33.3, 33.4 and 33.6. The PRD records no-go, with reviewer and qualifying-run prerequisites still open. This closes the missing planning disposition only.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-31-1-openbao-platform-hardening-and-documentation-2.md`
      summary: G1 is rewritten as a hard protocol with no owning story while FR17/FR25 remain partial.
      evidence: Concurrent PRD rewrite. Add backlog stories or an SCP that G1 is unreachable.
      note: 2026-11-30 — Skipped. Already addressed for planning ownership. Epic 33 Stories 33.2, 33.3, 33.4 and 33.6 own the engineering and corpus prerequisites. The November 20 proposal records the gate date as unreachable on the evidence available. Independent reviewers and a qualifying run are still required.

### DW-837: Deployment Adapter Developer should correct pre-existing kubectl stdout/stderr source labels to include exact purpose and stream and add a provenance-label regression.

origin: migrated from legacy ledger 860ad0b6:L4843, 2026-12-03
location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
legacy-id: 27.21-C1.15-SOURCE-LABELS
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The PG2 source-receipt regression verifies distinct purpose and stdout/stderr labels for current context, Dapr version, and alpha opt-in. Historical packets were not relabelled.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
      ID: 27.21-C1.15-SOURCE-LABELS
      Status: open
      Source story: 27-21-runtime-and-control-plane-identity
      Target artifact: tools/verify-access-telemetry-c1.ps1
      Owner: Deployment Adapter Developer
      Re-open trigger: the next collector provenance maintenance change.
      Acceptance criteria: produce purpose/stream-specific kubectl source labels and a regression proving unambiguous context/version/alpha stdout and stderr mapping; retain every immutable historical packet.
      summary: Deployment Adapter Developer should correct pre-existing kubectl stdout/stderr source labels to include exact purpose and stream and add a provenance-label regression.
      Evidence: Hash-bound collector interpolation labels six sources `kubectl:`; the independent review recovered and recomputed all six exactly by deterministic position, so current packet acceptance is unaffected. Completion requires purpose/stream-specific labels and a regression proving unambiguous context/version/alpha stdout and stderr mapping while preserving all immutable historical packets.
      note: 2026-11-30 — Skipped. Already covered by the purpose-specific labels and the executed PG2 retained receipt regression.

### DW-838: Make future Pod source-projection hashes independently recomputable after live metadata changes.

origin: migrated from legacy ledger 860ad0b6:L4889, 2026-12-03
location: tools/verify-access-telemetry-c1.ps1; tests/tooling/access_telemetry_c1/pg2_runtime_control_plane_identity_test.py
source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
legacy-id: 27.21-C1.15-PROJECTION-PROVENANCE-RETENTION
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The PG2 source-receipt regression recomputes discovery and recheck hashes from the exact observation streams and rejects altered receipts. The historical archive ownership and retrieval obligation is unchanged.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-21-runtime-control-plane-identity-6.md`
      ID: 27.21-C1.15-PROJECTION-PROVENANCE-RETENTION
      Status: open
      Source story: 27-21-runtime-and-control-plane-identity
      Target artifact: tools/verify-access-telemetry-c1.ps1; artifacts/access-telemetry-c1/C1.15/
      Owner: Deployment Adapter Developer
      Re-open trigger: future evidence needs source-projection recomputation after live Kubernetes metadata changes.
      Acceptance criteria: design and retain a reconstructible secret-safe canonical identity projection or its exact validated input bytes for future packets; independently recompute its hashes from retained evidence without live state; preserve all earlier immutable packets and their capture-time verification limits.
      summary: Make future Pod source-projection hashes independently recomputable after live metadata changes.
      Evidence: Baseline and current producers hash raw Pod observation text but retain only packet observations, excluding transient metadata/status detail. The independent reviewer recomputed all current hashes against matching live responses; that proves capture-time provenance. Once live metadata changes, the discarded exact Pod input cannot be reconstructed solely from packet observations. This pre-existing temporal limitation is separate from locating/owning the external archive; no historical bytes may be fabricated and current accepted evidence remains unchanged.
      note: 2026-11-30 — Skipped. Already covered for current PG2 captures. The retained-stream regression recomputes hashes from the original observed bytes.

### DW-839: Preserve container incarnation when shared C1 capture coherence must exclude in-Pod restarts.

origin: migrated from legacy ledger 860ad0b6:L4901, 2026-12-03
location: tools/verify-access-telemetry-c1.ps1; tools/access-telemetry-c1-component-backend.ps1
source_spec: `_bmad-output/implementation-artifacts/spec-c1-16-component-backend-capture-preparation.md`
reason: Resolved duplicate. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: DW-815 and DW-816 cover container IDs and restart counts across capture and recheck. Historical packet limitations remain unchanged.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-c1-16-component-backend-capture-preparation.md`
      summary: Preserve container incarnation when shared C1 capture coherence must exclude in-Pod restarts.
      evidence: Existing C1.15 and inherited C1.16 identity patterns compare Pod UID and imageID only; injected containerID/restartCount changes leave an observed neutral capture. Future qualifying evidence must compare real incarnation before and after.
      note: 2026-11-30 — Skipped. Duplicate of DW-815 and DW-816. The separate linkage collector already checks container incarnation.

### DW-840: Deployment Adapter Developer owns separately scoped remote metadata-reader bounding before response size is relied on as a remote memory bound.

origin: migrated from legacy ledger 860ad0b6:L4922, 2026-12-03
location: tools/verify-access-telemetry-c1.ps1; tools/access-telemetry-c1-component-backend.ps1
source_spec: `_bmad-output/implementation-artifacts/spec-pg-onprem-2-approved-profile-adoption.md`
reason: Resolved duplicate. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: DW-814 bounded the metadata read in both collectors and verified the oversized-response refusal against the pinned BusyBox transport.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-pg-onprem-2-approved-profile-adoption.md`
      summary: Deployment Adapter Developer owns separately scoped remote metadata-reader bounding before response size is relied on as a remote memory bound.
      evidence: B5/E2: the inherited authenticated wget probe in tools/access-telemetry-c1-component-backend.ps1 buffers the full HTTP response in remote shell command substitution before the local one-megabyte limit; oversized responses can allocate remote memory. This predates PG2 adoption. Reopen with a remote reader bounded before substitution and executed oversized actual-probe rejection evidence, including secret-safe output and preserved historical packets.
      note: 2026-11-30 — Skipped. Duplicate of DW-814, which updated and verified both collectors.

### DW-841: Platform Operations must bind and protect the approved kubeconfig context's actual endpoint and cluster trust identity before live C1.16 collection.

origin: migrated from legacy ledger 860ad0b6:L4935, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 27.22 records accepted protected endpoint/trust binding for the historical C1.16 capture. A future target still requires its own current operator authority and binding.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity.md`
      summary: Platform Operations must bind and protect the approved kubeconfig context's actual endpoint and cluster trust identity before live C1.16 collection.
      evidence: B6: Existing C1 producers and the new candidate collector trust a context-name mapping, which can be repointed independently of the scope receipt. This inherited operator trust boundary is not live-authorized by offline preparation. Reopen only with retrievable target authority binding the actual endpoint/trust fingerprint and protected configuration throughout the observation window; missing or uncertain binding prohibits contact and leaves C1.16 pending.
      note: 2026-11-30 — Skipped. The separately protected binding was accepted for the historical C1.16 capture. A new live window requires current operator authority.

### DW-842: Deployment Adapter Developer must execute the emitted session query contract in an isolated PostgreSQL 18.6 environment before live C1.16 collection.

origin: migrated from legacy ledger 860ad0b6:L4940, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 27.22 records the independent V3 review and completed real PostgreSQL 18.6 verification of the emitted SQL.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity.md`
      summary: Deployment Adapter Developer must execute the emitted session query contract in an isolated PostgreSQL 18.6 environment before live C1.16 collection.
      evidence: V3: The synthetic kubectl fixture manufactures JSON independently of SQL execution, so renaming a SQL output alias does not fail the 16-method suite. The approved slice is synthetic offline preparation. Reopen with an isolated same-version query execution check proving exact fields, role/database, timestamp and TLS shapes without tenant records; the live checkpoint stays pending until this prerequisite is met.
      note: 2026-11-30 — Skipped. Already resolved by the isolated PostgreSQL 18.6 proof and follow-up acceptance recorded in this ledger.

### DW-843: V3 remains open after real isolated PostgreSQL 18.6 execution exposed the emitted client-address contract mismatch.

origin: migrated from legacy ledger 860ad0b6:L4945, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-2.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The original V3 failure remains recorded. Story 27.22 subsequently corrected the address projection and accepted independently reviewed real PostgreSQL 18.6 verification.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-2.md`
      summary: V3 remains open after real isolated PostgreSQL 18.6 execution exposed the emitted client-address contract mismatch.
      evidence: 2026-10-06 — The 10-method disposable integration run exited 1 (9 passed, 1 failed, zero errors/skips): unchanged `a.client_addr::text` returned `172.18.0.3/32`, and existing validation denied the valid idle TLS runtime-role/database session against selected IP `172.18.0.3` with `session-identity-or-tls-invalid`. Receipt `/tmp/c1-sql-receipt-hmkwj_j_/receipt.json` SHA-256 `f8b61d24ae5e324477f7ecc95d3dd4876e49e366a062731a1fb977980b61b168` binds actual 18.6 / 180006 / peer:postgres, exact approved child, source/query/test/command/raw-log hashes and successful uniquely owned cleanup. Raw runner log `/tmp/story-27-22-sql-contract-final-v2.log` SHA-256 `79efbe42cea6b790b574dbac793a75ed3e7e58f47da79adebc3e50c4d57c7486`. A temporary-copy `host(a.client_addr)` diagnostic passed existing validation; tracked collector/deployment bytes remain unchanged. Owner: Deployment Adapter Developer. Consequence: V3 unresolved; no live linkage collection. Reopen trigger: separately authorized collector correction, full no-skip successful integration execution and independent review. Original V3 and B6 endpoint/trust authority remain open; eligible target, credentials, exclusive window, external archive, named reviewer and pending C1.16 still apply. No other-gate, Production, Story 27.4 or A41 credit.

### DW-844: The user-authorized V3 client-address projection correction passes isolated execution; V3 closure is pending independent review.

origin: migrated from legacy ledger 860ad0b6:L4949, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-2.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The pending V3 review was completed in Story 27.22. The original isolated proof and subsequent independent verification keep their own outcomes.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-2.md`
      summary: The user-authorized V3 client-address projection correction passes isolated execution; V3 closure is pending independent review.
      evidence: 2026-10-06 — After explicit "Approve the collector fix and finish verification" approval, emitted SQL uses `host(a.client_addr)` while existing validation/transport/neutral packet fields remain unchanged. Integration exits 0, 10/10 test methods, zero failures/errors/skips in 25.468 seconds, including restored old-projection real `/32` rejection and broken-alias mutation. Receipt `/tmp/c1-sql-receipt-gylthuxh/receipt.json` SHA-256 `12b08a9a9030c8b6d5ddec3437d44132127ceaea96fe42f3bd4f9c8e2050aaa3`; log `/tmp/story-27-22-sql-contract-corrected.log` SHA-256 `5e41e6c86996b89f7c0227dc8281ec7fbdef4e2b2cf4276eb2962a7b53362e1f`. This supersedes the source-correction blocker only. Owner: Deployment Adapter Developer. Consequence: V3 remains open until independent review; no live linkage collection. Reopen trigger: parent independent review of exact successful execution and focused regression evidence. B6 target endpoint/trust authority and all live target/credentials/exclusive-window/archive/reviewer prerequisites remain open; Story 27.22 in-progress, C1.16 pending, no other-gate/Production/Story 27.4/A41 credit.

      focused_regressions: 2026-10-06 — Existing linkage fixture command `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'linkage_test.py' -v` exits 0, 26/26 methods, zero failures/errors/skips in 280.057 seconds; `/tmp/story-27-22-linkage-corrected.log` SHA-256 `446f925434011a2bcb5b6023a99d1604ece8d14fd89e743df12e84bef698939f`. Slice, file scope, review-readiness, whitespace and PowerShell parse checks pass. V3 disposition is still pending parent independent review; B6/live boundaries remain open.

### DW-845: V3 isolated PostgreSQL emitted-SQL prerequisite closed after independent review and complete parent verification; B6 and live C1.16 remain open.

origin: migrated from legacy ledger 860ad0b6:L4955, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-2.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 27.22 subsequently completed the remaining B6 and actual C1.16 checkpoints for that historical capture. This does not pre-approve any future live window.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-2.md`
      summary: V3 isolated PostgreSQL emitted-SQL prerequisite closed after independent review and complete parent verification; B6 and live C1.16 remain open.
      evidence: 2026-10-06 — All three review layers completed; all 14 findings were triaged and patched, with an independent 9/9 harness recheck. Parent `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -v` exited 0: 19/19 methods (10 real PostgreSQL, 9 harness), zero failures/errors/skips, 26.289 seconds. Receipt `/tmp/c1-sql-receipt-3bd_gjy6/receipt.json` SHA-256 `c42eb91b0b356cee4135c8da8b2289e07469a93b289eae8aa87425f226ac52b9` binds exact approved child, actual 18.6 / 180006 / peer:postgres, all expected outcomes, current source/query/command/raw hashes and verified owned cleanup. Parent log `/tmp/story-27-22-parent-final-sql.log` SHA-256 `32482e58654fba8683843c39b4892dd6673c260a38e0233907cdeffb1978a111`; focused existing linkage 26/26 passed. This supersedes original V3 and both subsequent pending/correction-blocker entries only; original evidence remains historical. Owner: Deployment Adapter Developer. Reopen trigger: source/query/profile drift requires same-version re-execution and review. B6 actual endpoint/trust and protected configuration, eligible target, protected credentials, exclusive window, external archive and named live reviewer remain open. Story 27.22 in-progress, C1.16 pending / not complete, all neutral fields preserved; no live linkage, other-gate, Production, Story 27.4 or A41 credit.

### DW-846: B6 target binding and bounded live preparation fulfilled; actual C1.16 capture is independently blocked by the collector capability contract.

origin: migrated from legacy ledger 860ad0b6:L4959, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 27.22 records the approved capability correction and independently accepted subsequent C1.16 evidence. The earlier blocked attempt stays blocked.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
      summary: B6 target binding and bounded live preparation fulfilled; actual C1.16 capture is independently blocked by the collector capability contract.
      evidence: 2026-10-06 — User "do it yourself" delegated target preparation/archive/reviewer ownership. Protected endpoint/trust/config authority and narrow maxConns addendum are retained outside Git; approved PostgreSQL 18.6 / 180006 / peer:postgres and original 400 GiB PVC verified. Lifecycle has one Ready literal-disabled replica, clock zero, Production false, original ingress policy restored and zero owned probes. Two actual identity commands exited 1 with no positive partials: component-settings-mismatch, then metadata-component-capabilities-mismatch. Approved Dapr 1.18.1 advertises ACTOR in addition to the four required capabilities; no linkage/reminder calls ran. Independent blocked disposition `/home/administrator/evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/independent-blocked-disposition-1.json` SHA-256 `d25f8a805908df98efd633a0fef0f8dd3a135182667ca7a8449491def5b55454` verifies 203 retained operator entries and 111 operation ledgers. This supersedes only fulfilled B6 target binding/access/archive/reviewer preparation, not actual identity/linkage or exclusivity proof. Owner: Deployment Adapter Developer. Consequence: Story 27.22 in-progress, C1.16 pending / not complete. Reopen trigger: narrowly approved source correction, post-application regressions and V3 re-execution/review under new helper hash, fresh attributable live capture and independent acceptance.
      proposed_correction: Reviewed unapplied three-file patch `/home/administrator/evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/collector-fix-proposal/v2/proposed.patch` SHA-256 `9085be3a099cbb6bea0ff441701ed9ebe9e6c1c44bd95f1e649e334481787d84`; four private-copy test methods, two actual-metadata offline replay cases and seven independent helper cases pass. Current repository source/profile bytes remain unchanged; current discovery 85 C1 / 19 SQL methods, delta +0. Scope amendment is concrete and pending; no synthetic/live acceptance, other-gate, Production, Story 27.4 or A41 credit. Retention is persistent local filesystem outside Git, with 0444/fsync/readback but no off-site/WORM guarantee. Original failed packets and prior V3 receipts remain immutable historical records.

### DW-847: Approved capability correction and fresh V3 verified; live identity succeeds but actual Scheduler reminder lookup returns HTTP500 before linkage.

origin: migrated from legacy ledger 860ad0b6:L4964, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 27.22 records the separately reviewed lookup transport and fresh accepted C1.16 evidence. The earlier HTTP 500 attempt was not accepted.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
      summary: Approved capability correction and fresh V3 verified; live identity succeeds but actual Scheduler reminder lookup returns HTTP500 before linkage.
      evidence: 2026-10-06 — Exact approved three-file patch applied; complete no-skip identity 20/20, linkage 26/26 and real SQL 19/19 modules pass. Fresh retained V3 receipt SHA-256 `859968055fd93a9551fc877b6f4dfd1d01ed6ad17b86e7b5232ffbf3d3fad582` is independently accepted for disposable SQL only in disposition `76a789eaf2a84fd6a0c8e858ec4ef6912d406dae207087b9cd4a59937de91f77`. Source binding `046f7f733b5122efe70827642cc486eba80157724d2aaeffab15185fd4dc7b77` precedes contact. Two fresh identity commands exit 0 with neutral fields; latest packet SHA-256 `c0ae4a1193951b8a729742f146bcf54f37d0ae3fc8b6d92d1359d0b2d87c8e99`. The exact private reminder response is HTTP 500 / ERR_ACTOR_REMINDER_GET, well-framed 157 bytes; no response body/header values retained. Genuine 404 absence is not established and linkage never runs. Latest window post SHA-256 `f909290793624fa2dfd622d0c413109066a971af4b620494a64fdb02ff61657a` verifies restored original ingress, zero owned probes and no restoration errors; final controls SHA-256 `f75d778cdbe07f2b02ad4dfd36e91afdb178165de5e2e68647a9acbe30698bfd` keep lifecycle 1 Ready disabled, clock 0, actual Production reference false and original PVC. Artifacts are persistent local 0444/fsync/readback under `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa`, with no off-site/WORM claim. This supersedes the collector capability and fresh-V3-review prerequisites only; blocked attempt independent review and underlying runtime classification are pending. Owner: Deployment Adapter Developer. Consequence: Story 27.22 in-progress, C1.16 pending / not complete. Reopen trigger: diagnose and resolve Scheduler reminder lookup under reviewed authority, then fresh genuine before/after absence and independently attributable accepted linkage. No Production activation, reminder/tenant mutation, other-gate, Story 27.4 or A41 credit.

### DW-848: The reminder diagnosis is resolved by bounded external transport; fresh attributable C1.16 capture and acceptance remain required.

origin: migrated from legacy ledger 860ad0b6:L4968, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The fresh C1.16 capture and full-set independent acceptance are recorded in Story 27.22. This does not retire the separate permanent-transport or multi-session limitations.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
      summary: The reminder diagnosis is resolved by bounded external transport; fresh attributable C1.16 capture and acceptance remain required.
      evidence: 2026-10-06 — Independent interim blocked disposition 272c60 verifies earlier immutable attempts and restoration. A new private lookup classified request-canceled; actual BusyBox EOF and pinned Go context behavior support the transport correction, without reconstructing historical bodies. Eight bounded/privacy checks and independent disposition 1ebac6 pass. Corrected actual read-only reminder receipt SHA-256 `493cdc413bb1b3091b3d31e9cfc1cdd38036c2e79a0cc27f2a928a59b46abecf` establishes genuine 404 / ERR_ACTOR_REMINDER_NOT_FOUND, stable selected incarnation/protected binding and unchanged controls. Canonical repository collectors remain unchanged; transparent external state GET transport bridge passes 27 checks and independent disposition 38c1de, with exact submitted/executed command provenance and mandatory native 0/real 204/empty body. Root released exact external scripts for a fresh bounded sole-operator capture. This supersedes the unresolved diagnosis only; it does not accept historical failures or fresh linkage prospectively. Owner: Deployment Adapter Developer. Consequence: C1.16 and Story 27.22 remain pending until the fresh capture is independently accepted and full build review passes. Reopen trigger: actual before/after absence, exclusive attribution, immutable source/response/command evidence and restored controls satisfy the independent reviewer. No Production activation, reminder/tenant mutation, other-gate, Story 27.4 or A41 credit.

### DW-849: Canonical exact-one linkage refused two actual startup pool sessions; a separate full-set observer is being prepared without changing its contract.

origin: migrated from legacy ledger 860ad0b6:L4972, 2026-12-03
location: _bmad-output/implementation-artifacts/27-22-component-and-backend-identity.md
source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The separately reviewed full-set observer supplied accepted C1.16 linkage per Story 27.22. The unchanged canonical collector still refuses multiple sessions, as retained in the later ledger notes.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-22-component-and-backend-identity-3.md`
      summary: Canonical exact-one linkage refused two actual startup pool sessions; a separate full-set observer is being prepared without changing its contract.
      evidence: 2026-10-06 — Fresh identity exits 0, but unchanged Observe linkage exits 1 with session-attribution-ambiguous before the state GET; packet SHA-256 `b8499bc2f221a6e5579961b00f4207b3aad07243bdaeb3a95b28b697ee3c2476`, observations=null and neutral acceptance fields. Actual query retains both same-pod idle TLS1.3 runtime sessions, PID 21593/21594. Independent closed-attempt disposition SHA-256 `a0f0abf3f4c90f3f0d84b9ca35b0724c2cac66bdcb48af930c5a17f15baad716` verifies 202 entries/77 ledgers, before 404/actors 0 and restored policy/probe/disabled controls, with no linkage/gate acceptance. Pinned startup pool analysis SHA-256 `e4b607a13948efbb8aa22cf5c4a6370c37da63e86928bdce03241335bae6d0af` explains two acquired connections and five-minute idle retirement; no assured exact-one procedure exists before the 240-second capture boundary. Root authorizes only separate external full-set read-only attribution preparation within existing independent-linkage scope, preserving every actual candidate and the canonical refusal. Owner: Deployment Adapter Developer. Consequence: this fresh attempt remains unaccepted; the canonical tool's exact-one limitation remains for future captures. Reopen trigger: a separately reviewed full-set observer with meaningful actual PostgreSQL cases, exact fresh authority/source release, genuine 204 correlation, before/after absence and independent acceptance; any permanent repository collector enhancement needs its own authorized change. No configuration/session termination/filtering, Production activation, other-gate, Story 27.4 or A41 credit.

### DW-850: `sprint-status.yaml:165` epic-27 order reason still says Story 27.22 C1.16 capture, connection linkage and independent acceptance remain pending, while `:473` marks `27-22-component-and-backend-identity: done` (2026-10-06).

origin: migrated from legacy ledger 860ad0b6:L4986, 2026-12-03
location: _bmad-output/implementation-artifacts/sprint-status.yaml
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Epic 27 current execution-order reason records all stories done. The stale pending language is explicitly marked as superseded history.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
      summary: `sprint-status.yaml:165` epic-27 order reason still says Story 27.22 C1.16 capture, connection linkage and independent acceptance remain pending, while `:473` marks `27-22-component-and-backend-identity: done` (2026-10-06).
      evidence: Pre-existing relative to the Story 27.4 review; the Story 27.4 spec forbids 27.4 edits to `sprint-status.yaml`. Owner: Story 27.22 completion sync (Deployment Adapter Developer). Consequence: the execution-order reason misstates C1.16 as pending. Reopen trigger: next approved sprint-status sync for Epic 27 reconciles the reason with Story 27.22's done row and its retained canonical single-session limitation.

### DW-851: Deployment Adapter Developer owns enrolling the existing real PostgreSQL SQL-contract assertions in an automated verification lane with their pinned prerequisites.

origin: migrated from legacy ledger 860ad0b6:L5070, 2026-12-03
location: .github/workflows/ci.yml
source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The access-telemetry-sql-contract job pulls the pinned PostgreSQL image and runs the isolated real SQL contract suite. No new hosted run is claimed.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-27-4-retention-verification-operations-runbook-and-a41-close-out-4.md`
      summary: Deployment Adapter Developer owns enrolling the existing real PostgreSQL SQL-contract assertions in an automated verification lane with their pinned prerequisites.
      evidence: V1: .github/workflows/ci.yml:297 discovers access_telemetry_c1 only; its fake transport manufactures normalized clientAddr values. The real valid-session and old-inet-projection regression tests are in the separate manual access_telemetry_c1_sql_contract lane. A restored a.client_addr::text projection can pass CI fixtures while refusing valid actual IPv4 sessions. This predates the Story 27.4 resumption. Reopen with automated isolated discovery and documented Docker/PowerShell/OpenSSL/pinned-image setup, proving the real projection mutation fails the gate.
      note: 2026-11-27 — Skipped. Already enrolled. The access-telemetry-sql-contract CI job pulls the approved PostgreSQL child and discovers the real SQL suite, including the old-projection regression.
      note: 2026-11-28 — Skipped. Already enrolled in the access-telemetry-sql-contract CI job.

### DW-852: Restore stable Aspire fixture startup for token-free sidecar and authenticated HTTP graph checks.

origin: migrated from legacy ledger 860ad0b6:L5115, 2026-12-03
location: tests/Hexalith.Memories.IntegrationTests; spec-ten-deferred-tenant-isolation-evidence.md
source_spec: `_bmad-output/implementation-artifacts/spec-5-4-tenant-context-requalification.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The recorded full integration rerun exercised the token-free fixture after startup correction and DW-736 preserves the live authenticated cross-tenant graph denial proof.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-5-4-tenant-context-requalification.md`
      summary: Restore stable Aspire fixture startup for token-free sidecar and authenticated HTTP graph checks.
      evidence: Review B1/B2 (medium, pre-existing). The token-free method timed out after 65 seconds with test JWT settings and xUnit Total: 0; the HTTP graph test also stopped before its body after 120 seconds. The real-FalkorDB graph boundary test passed, but endpoint graph choice and default-mode sidecar behavior remain unverified locally. Reopen when fixture startup can complete both methods with bounded runs.
      note: 2026-11-27 — Skipped. The full integration rerun passed the token-free sidecar proof and the live graph isolation already recorded under DW-736.
      note: 2026-11-28 — Skipped. Already covered by the full live rerun after the fixture correction and the DW-736 graph proof.

### DW-853: Verify that the routine integration lane supplies the test JWT settings needed for Aspire fixture startup.

origin: migrated from legacy ledger 860ad0b6:L5143, 2026-12-03
location: tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs
source_spec: `_bmad-output/implementation-artifacts/spec-5-4-live-tenant-isolation-evidence.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: ConfigureGatewayTestAuthentication supplies test issuer, audience, and signing key at fixture startup. The recorded full IntegrationTests run did not need ambient test JWT settings.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-5-4-live-tenant-isolation-evidence.md`
      summary: Verify that the routine integration lane supplies the test JWT settings needed for Aspire fixture startup.
      evidence: Blind review B1 (medium if reproduced, pre-existing). `.github/workflows/ci.yml` invokes `tools/test.sh` without the test JWT environment used by the focused Story 5.4 runs; the earlier local env-free attempt failed EventStore gateway startup before any test body. A CI-equivalent run with those variables unset, or a workflow inspection showing another source of equivalent settings, would settle whether the routine lane is affected. Owner: CI/AppHost integration maintainers. Reopen when qualifying the routine integration lane.
      note: 2026-11-27 — Skipped. The fixture already supplies an explicit symmetric issuer, audience and signing key in ConfigureGatewayTestAuthentication. The batch ran the full integration project without ambient JWT configuration.
      note: 2026-11-28 — Skipped. Already covered by the fixture-owned gateway test authentication and prior environment-free verification.

### DW-854: Enroll the release-preflight fixture suite in pull-request validation before changes reach main.

origin: migrated from legacy ledger 860ad0b6:L5178, 2026-12-03
location: .github/workflows/ci.yml
source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-preflight-harness.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: The PR unit/contract job discovers the release_preflight fixture suite. This closes the enrollment gap only.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-preflight-harness.md`
      summary: Enroll the release-preflight fixture suite in pull-request validation before changes reach main.
      evidence: Independent review confirmed .github/workflows/release.yml:118 runs the suite only in its main-push workflow, while ci.yml has no release_preflight discovery step. This predates DW-61 through DW-65 corrections; their executed focused suite is local evidence only. Owner: CI/release maintainer. Reopen with a focused PR lane that supplies Git and PowerShell and proves a deliberately failing fixture blocks PR validation; retain an explicit missing-prerequisite policy.
      note: 2026-11-28 — Skipped. Already enrolled through the release_preflight discovery step in the PR test-unit-contract job.

### DW-855: The planned empty-override overlay for `TelemetryWebAppFactory` (`deferred-work.md:5570`) would make that factory's derived Production host fail startup.

origin: migrated from legacy ledger 860ad0b6:L5222, 2026-12-03
location: tests/Hexalith.Memories.Server.Tests/Telemetry/Infrastructure/TelemetryWebAppFactory.cs
source_spec: `_bmad-output/implementation-artifacts/spec-epic-27-retro-62-dapr-app-token-production-guard.md`
reason: Resolved duplicate. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: DW-756 limits the fixture override to Development and verifies derived Production hosts continue to start and enforce the token.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-epic-27-retro-62-dapr-app-token-production-guard.md`
      summary: The planned empty-override overlay for `TelemetryWebAppFactory` (`deferred-work.md:5570`) would make that factory's derived Production host fail startup.
      evidence: `AccessTelemetryQualificationWorkloadTests.Program_MapsTheQualificationRouteOnlyInTheQualificationEnvironment` (`:574`) derives a Production host from `TelemetryWebAppFactory` (`:602`). `RemoveInfrastructureHostedServices` keeps `DaprTokenStartupValidator`, which now fails Production startup while the override holds a value. Apply the overlay only to non-Production hosts derived from the factory. This change verified the leak itself as pre-existing: with `APP_API_TOKEN=leaked-process-token`, 5 `ServerEndpointRateLimitTests` cases return 401 because `TelemetryWebAppFactory` never set the override. Owner: Memories test maintainers. Reopen with the `deferred-work.md:5570` fix.
      note: 2026-11-27 — Skipped. Addressed in DW-756 with the Development-only overlay and a derived Production test that verifies startup and token enforcement. This duplicate case did not receive a separate implementation.

### DW-856: Resolved 2026-11-03 — production settings and protected reviewer approval independently verified in authorized Release run 41624526890.

origin: migrated from legacy ledger 860ad0b6:L5265, 2026-12-03
location: spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md
source_spec: `_bmad-output/implementation-artifacts/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
reason: Historical checkpoint. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Story 30.3 records independent production settings and the protected approval exercised in authorized Release run 41624526890. No fresh run or present settings readback is claimed.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-30-3-guarded-release-dispatch-and-shared-caller-adoption.md`
      summary: Resolved 2026-11-03 — production settings and protected reviewer approval independently verified in authorized Release run 41624526890.
      evidence: Review finding Blind 2 (high; external prerequisite). On 2026-11-02, `gh api repos/Hexalith/Hexalith.Memories/environments/production` returned `protection_rules: []` and `deployment_branch_policy: null`. The new source job fails closed on that state. The approved Story 30.3 intent excludes GitHub settings changes; a repository administrator must install the reviewer rule and verify it by API readback before a live release can be accepted. Update 2026-11-03 (code review round 2): commit `66822bc5` added a one-run owner bypass of both in-workflow readbacks, Release run `41495447050` published `v3.0.18` through it, and `d9d61d8a` removed it. The protection settings are unchanged, and no environment approval has been exercised. Owner: Jérôme Piquot (repository administrator). Consequence: a guarded dispatch at the current tip cannot enter the protected job. Reopen trigger: the administrator configures reviewers, disables admin bypass and restricts deployment branches, records an API readback, and the next dispatch's run approvals readback shows an approval. Update 2026-11-03, 10:34 UTC (explicit settings authorization): the user authorized required reviewer jpiquot, disabled admin bypass and main-only deployments. PUT environment and POST deployment-branch-policy both succeeded. GET environment confirms required reviewer `jpiquot` (`6775094`), `can_admins_bypass: false` and custom branch policies enabled; GET deployment-branch-policies confirms exactly one policy, branch `main` (`65337355`). The live workflow protection predicate exits 0. The settings portion is complete. Remaining consequence: no post-configuration run has exercised protected approval. Remaining reopen trigger: the next intentionally authorized dispatch records an approval in its run approvals readback. Owner remains Jérôme Piquot; this authorization covered settings only. Resolution 2026-11-03, 11:12 UTC: the user separately authorized one guarded dispatch (may publish). Exact-source push CI `41621265465` succeeded for `d7e44d01b66f0800bdb7edca8553934fe44dc145`; Release run `41624526890` passed source/protection proof and waited for production. The configured reviewer `jpiquot` submitted approval on the user's behalf through the normal pending-deployments API. Independent approvals GET records `state: approved`, user `jpiquot` (`6775094`), production environment `24712111554`, and the explicit authorization comment; pending deployments become empty. This exercised the approval gate without bypass or settings changes. The checkpoint and this deferred action are resolved; the publication flag remains unset.

### DW-857: Verify whether fresh-candidate modern provenance can suppress discovery and deletion of chunk-only legacy semantic output (potentially high, unverified).

origin: migrated from legacy ledger 860ad0b6:L5497, 2026-12-03
location: src/Hexalith.Memories.Server/Ingestion/SourceInventoryStore.cs
source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: Commit 7a5c8925 separated fresh admission from legacy-coverage certification. The recorded Redis/FalkorDB and chunk-only proofs verified exact reconciliation without deleting control artifacts.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
      summary: Verify whether fresh-candidate modern provenance can suppress discovery and deletion of chunk-only legacy semantic output (potentially high, unverified).
      evidence: R5-E4 points to SourceInventoryStore.cs:405-417, introduced by external ingestion work: fresh admission checks exact output keys before retaining modern provenance. A candidate with only untracked historical semantic chunks may therefore need a stronger legacy reconciliation guard, but the complete deletion consequence is not yet established. This is outside the five-image publication intent and is not caused by Story 30.4. Owner: Jérôme Piquot. Consequence if real: a source deletion could leave historical vectors behind. Reopen trigger: a real Redis/graph seed-admit-delete test with chunk-only legacy output either proves it is removed or demonstrates the remaining keys/vectors; fix the owning ingestion story if demonstrated.
      note: 2026-11-28 — Skipped. Already resolved by 7a5c892508700b2e5c71c921cdaeedf68de5f03d. Five checked-in Redis/FalkorDB cases and two disposable chunk-only variants confirmed that admission does not certify legacy coverage, and exact reconciliation permits physical deletion while preserving control artifacts.

### DW-858: Restore the full `org.opencontainers.image.base.name` label on multi-RID image children.

origin: migrated from legacy ledger 860ad0b6:L5532, 2026-12-03
location: global.json; spec-30-4-five-image-publication-contract.md
source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
reason: Resolved. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: SDK 11.0.100 publication evidence at 6772ab29 verified the complete digest-qualified base image label in both platform children of all five OCI archives.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
      summary: Restore the full `org.opencontainers.image.base.name` label on multi-RID image children.
      evidence: Review R6-E1/R6-E2, decision D2 (owner, 2026-11-11: defer and track). The SDK passes generated labels to each inner RID build as `Identity:Value` and rebuilds them with `Split(':')[1]`. In the retained v3.0.26 packet (run 43018206370), both children of every image therefore carry `"org.opencontainers.image.base.name": "mcr.microsoft.com/dotnet/aspnet"`; the declared base is `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` (`Directory.Build.targets:10`). `org.opencontainers.image.base.digest` is intact. Runtime-config parity compares only the six runtime fields, so it cannot detect label drift. Owner reason for deferring: low-severity metadata only; base identity stays provable through base.digest. Owner: Jérôme Piquot. Consequence: tooling that reads `base.name` sees an untagged base reference on v3.0.20 and later multi-RID images, which are immutable. Reopen trigger: the next change to `Directory.Build.targets` container rebinding, or an SDK release that fixes the multi-RID label parser.
      note: 2026-11-29 — Skipped. Already resolved by SDK 11.0.100. Offline release builds at 6772ab29 verified the full digest-qualified base image reference in both platform children of all five OCI archives.

### DW-859: Enroll the failed-retry and fresh-candidate producer integration proofs in normal CI execution (medium).

origin: migrated from legacy ledger 860ad0b6:L5575, 2026-12-03
location: tools/integration-fast-required-surfaces.txt; tests/Hexalith.Memories.IntegrationTests
source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
reason: Resolved duplicate. The original finding and evidence are retained below.
status: done 2026-12-03
archived: 2026-12-03
resolution: DW-731 records hosted discovery and exact TRX matching for the formerly omitted producer classes and predecessor cases.

Original legacy entry:

    - source_spec: `_bmad-output/implementation-artifacts/spec-30-4-five-image-publication-contract.md`
      summary: Enroll the failed-retry and fresh-candidate producer integration proofs in normal CI execution (medium).
      evidence: R7-V1 pre-verified gap; SourceInventoryProducerIntegrationTests and ReferencedSourceProducerIntegrationTests have no Category=Integration trait on their classes, assembly or RedisStack collection, while CI filters by that category and unit-contract inventory excludes this project. Owner: Memories ingestion/test maintainer. Consequence: predecessor-status and coverage assertions can remain unexecuted while normal lanes pass. Reopen trigger: assign the integration category, register critical methods in tools/integration-fast-required-surfaces.txt, and retain passing required TRX records for the running/mismatched/fenced/tombstoned predecessor cases.
      note: 2026-11-28 — Skipped. The proof is included in DW-731's eight-class enrollment and exact predecessor TRX catalog. This duplicate did not count toward the batch.
      note: 2026-11-28 — Skipped. Already covered by DW-731, including the predecessor result catalog.

