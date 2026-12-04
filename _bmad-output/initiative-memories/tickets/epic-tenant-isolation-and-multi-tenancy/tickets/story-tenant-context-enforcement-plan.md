---
type: "chore"
ticket: 4
title: "Tenant Context Enforcement"
status: "done"
baseline_revision: "cac4a329b94300bf8cfa433530a24d4bd1a25f73"
v6_key: "5-4-tenant-context-enforcement"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/5-4-tenant-context-enforcement.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-5-4-live-tenant-isolation-evidence.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-5-4-tenant-context-requalification.md"]
---

# Tenant Context Enforcement

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 5.4 and its recent requalification are marked done, but the token-free sidecar and authenticated HTTP graph isolation tests did not reach their test bodies in bounded Aspire runs. Their live endpoint evidence remains open.

**Approach:** Restore reliable test-fixture startup, execute those two existing checks against the real sidecar and application, and record the exact negative isolation evidence. Change product code only if an executed test demonstrates a defect.

**Decision:** The user selected the live fixture evidence follow-up on 2026-10-10. The separately deferred app-token denial, token-enabled CI, and MCP transport work remain outside this spec.

## Boundaries & Constraints

**Always:** Preserve bearer tenant authorization and caller-facing 403 `TENANT_FORBIDDEN`, authorized unknown-tenant 404 `TENANT_NOT_FOUND`, and internal Critical `TENANT_MISMATCH` for corrupt records. Production requires Dapr tokens; local/test defaults remain token-free. Attach focused cross-tenant denial evidence.

**Never:** Reset the completed story, change API error codes or secrets, force token mode into every local test, or treat direct FalkorDB graph separation as proof of authenticated HTTP graph selection.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|---------------------------|----------------|
| Default sidecar | No token mode; direct metadata request | Real sidecar returns 200, as the existing test requires | Fixture failure is reported with its failing resource and cause |
| Authenticated graph | Two bearer-scoped tenants with colliding edge IDs | Tenant A's HTTP traversal returns no tenant B nodes or edges | Foreign tenant request is denied before graph work |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` -- locate the startup wait or failing resource; preserve token propagation already added for direct clients.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs` -- run the existing direct sidecar method in default mode; its enabled branch passed in the prior requalification.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs` -- run `VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` through authenticated HTTP and its planted-foreign-marker negative control; prior graph runs timed out before the body.
- `src/Hexalith.Memories.AppHost/Program.cs` -- retain `DAPR_API_TOKEN_MODE=enabled` behavior and production token wiring.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-5-4-tenant-context-requalification.md` -- prior evidence and accepted deferrals; do not rewrite its frozen intent.

## Tasks & Acceptance

**Execution:**
- [x] `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` -- diagnose and fix fixture startup only where an observed failure requires it.
- [x] `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs` -- run the token-free direct-sidecar assertion to completion; strengthen it only if it can false-pass.
- [x] `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantIsolationIntegrationTests.cs` -- run the authenticated two-tenant graph test and `VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage` to completion; assert isolation and that the proof detects planted leakage.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/spec-5-4-live-tenant-isolation-evidence.md` -- record commands, test results, negative evidence, and any accepted blocker with owner and reopen trigger.

**Acceptance Criteria:**
- Given default token mode and a running Aspire fixture, when the direct sidecar test executes, then it reaches its assertion and passes against the real sidecar.
- Given two authenticated tenants with identical graph structures and colliding edge IDs, when tenant A traverses through the HTTP endpoint, then the result contains no tenant B nodes or edges.
- Given a deliberately planted foreign graph marker, when the negative-control test runs, then its collision assertions detect the contamination.

## Implementation Notes

- The fixture's first token-free startup took 147.602 seconds, and the planted-marker run took 142.174 seconds; the intervening graph run took 14.366 seconds. All reached their test bodies and passed within their bounds. Startup logs showed transient OTLP exporter connection refusals and a Dapr workflow gRPC ping/reconnect, but no persistent failed resource or test failure. The earlier 65- and 120-second bounds were too short to establish a fixture defect. No fixture, test, AppHost, or product code was changed. The direct sidecar test already resolves the exact `memories-dapr-cli` endpoint and asserts HTTP 200 from `/v1.0/metadata`, so it cannot pass by calling the application port.
- The authenticated graph test provisioned separate A and B tenants, inserted the same source/target node IDs and relationship type in both graphs, confirmed their edge IDs collided, and traversed both tenant paths over HTTP using bearer tokens scoped by the fixture to each requested tenant. Its strict node content, source URI, and edge `VerifiedBy` marker assertions passed for A and B, excluding foreign nodes and edges.
- The planted-marker negative control retained the colliding edge IDs, wrote tenant B's edge marker into tenant A's edge, then traversed A over authenticated HTTP. It required that the returned edge expose the planted B marker and that `AssertTraversalIsFixtureLocal` throw `ShouldAssertException` naming the tenant-local edge marker. Tenant B's traversal and underlying `previousConfidence` stayed unchanged. This demonstrates that the isolation assertion detects contamination instead of passing vacuously.
- The focused endpoint authorization theory ran all six cases, including tenant A's bearer requesting tenant B's traversal route. Each returned 403 `TENANT_FORBIDDEN` with no Dapr, actor, Redis, or FalkorDB dependency calls. This is the denial-before-graph-work evidence for the matrix row.
- No accepted blocker remains. Fixture startup latency is a residual operational risk; the Fixture/AppHost integration owner should reopen if a future 360-second bounded run reports `Total: 0` or a named resource fails readiness, using that run's resource logs to identify the cause.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| B1 routine integration JWT settings | maybe-false | defer | `ci.yml` runs the integration lane without the test JWT environment used by this focused run, and the earlier local run without it stopped at EventStore gateway startup. CI failure has not been observed in this run; an env-free CI-equivalent run would settle it. This predates the selected live-evidence follow-up. |
| B2 live foreign-bearer denial | medium | defer | The live graph method attaches a route-matching bearer, so it does not prove live A-to-B caller denial. `ServerEndpointAuthorizationTests.TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState` ran all six cases, including traversal, and verifies 403 before dependencies. The additional live mismatch proof is a separate pre-existing gap beyond the two blocked methods selected here. |
| B3 external test timeout below fixture timeout | low | reject | The fixture permits up to 12 minutes while the evidence commands bound runs at 180/360 seconds; all three methods actually reached assertions and passed inside those bounds. The proposed correction is only to this spec's future command text, so it is rejected under the review rule for spec-only fixes. |
| B4 whole-run timing and log attribution | low | reject | The numbers are whole test-run durations and the transient OTLP/Dapr messages were observed without retained log excerpts. This does not change the recorded 1/1 executed results or show a product defect; narrowing those notes or attaching excerpts would edit only this spec, so the review rule rejects it. |

## Verification

**Commands:**
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug -m:1` -- passed: 0 warnings, 0 errors.
- Run each method below from the built xUnit v3 DLL with `-method`; unset `DAPR_API_TOKEN_MODE`, `DAPR_API_TOKEN`, and `APP_API_TOKEN`, and supply the fixture's test JWT settings (`Authentication__JwtBearer__SigningKey=hexalith-memories-test-signing-key-32b`, `Authentication__JwtBearer__Issuer=hexalith-memories-test`, `Authentication__JwtBearer__Audience=hexalith-memories-server`). Bound each run and distinguish a fixture timeout (`Total: 0`) from a test failure:
  - `timeout -s INT 180s env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN Authentication__JwtBearer__SigningKey=hexalith-memories-test-signing-key-32b Authentication__JwtBearer__Issuer=hexalith-memories-test Authentication__JwtBearer__Audience=hexalith-memories-server dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.DaprSidecar_RequestWithoutApiToken_IsRejected` -- exit 0; 1/1 passed, 0 skipped, 147.602 seconds. The real sidecar metadata request returned 200 in default token mode.
  - `timeout -s INT 360s env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN Authentication__JwtBearer__SigningKey=hexalith-memories-test-signing-key-32b Authentication__JwtBearer__Issuer=hexalith-memories-test Authentication__JwtBearer__Audience=hexalith-memories-server dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` -- exit 0; 1/1 passed, 0 skipped, 14.366 seconds. Authenticated HTTP traversal excluded foreign nodes and edges in both directions despite equal edge IDs.
  - `timeout -s INT 360s env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN Authentication__JwtBearer__SigningKey=hexalith-memories-test-signing-key-32b Authentication__JwtBearer__Issuer=hexalith-memories-test Authentication__JwtBearer__Audience=hexalith-memories-server dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_PlantedForeignGraphEdgeMarker_CollisionAssertionsDetectLeakage` -- exit 0; 1/1 passed, 0 skipped, 142.174 seconds. The assertion caught the planted foreign marker.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug -m:1` -- passed: 0 warnings, 0 errors.
- `dotnet tests/Hexalith.Memories.Server.Tests/bin/Debug/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests.TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState` -- passed 6/6 theory cases, 0 skipped, 4.830 seconds; traversal mismatch returned 403 `TENANT_FORBIDDEN` before dependencies.
- `git diff --check` -- passed: no whitespace errors.

## Original planning acceptance criteria

**Given** a request with a tenant ID in the payload
**When** the Memories Server processes it
**Then** the tenant ID is validated against the tenant registry before any operation
**And** unknown tenant IDs are rejected with error code `TENANT_NOT_FOUND` and suggestion to list tenants (FR44)

**Given** a request authenticated as tenant A attempting to access tenant B
**When** the server processes it
**Then** it is rejected with error code `TENANT_MISMATCH` and clear error message (FR44)

**Given** inter-service communication between Memories Server components
**When** any call is made
**Then** DAPR API token authentication is required (NFR10)
**And** unauthenticated requests are rejected

**Given** all FalkorDB graph queries
**When** executed
**Then** they are scoped to the tenant's dedicated database
**And** parameterized Cypher via `IGraphQueryBuilder` prevents query injection that could access other databases

## Prior builds

### spec-5-4-tenant-context-requalification.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-5-4-tenant-context-requalification.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 5.4 is done, but the default integration run does not exercise Dapr's token-enabled denial path. The old epic's caller-facing `TENANT_MISMATCH` wording differs from today's secure response contract.

**Approach:** The user chose requalification against the current architecture. Strengthen one sidecar integration test, run focused tenant/graph tests and the token-enabled Aspire case, then record evidence. Fix a runtime defect only if these checks demonstrate one.

## Boundaries & Constraints

**Always:** Bearer claims authorize tenant scope. Keep caller-facing 403 `TENANT_FORBIDDEN`, authorized unknown-tenant 404 `TENANT_NOT_FOUND`, and internal Critical `TENANT_MISMATCH` for corrupt stored records. Production requires Dapr tokens; local/test default remains token-free. Graph calls select the tenant database and parameterize user data. Attach negative evidence for any changed isolation surface.

**Never:** Reveal foreign tenant data, change API error codes or production secrets, force tokens into all local tests, mutate production tenant data, or reset the completed story. Constant tenant-scoped infrastructure Cypher needs an audit, not a new abstraction.

## I/O & Edge-Case Matrix

| State | Action | Expected result |
|-------|--------|-----------------|
| Bearer tenant A requests B | Call tenant route | 403 `TENANT_FORBIDDEN`; no B evidence |
| A key contains B tenant field | Read record | 404; Critical mismatch signal |
| Token mode enabled | Call real sidecar metadata without, with wrong, then with valid token | 401/403, 401/403, then 200 |
| Tenant A graph and hostile value | Build/query graph | A graph; value bound; no B result |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Tenants/TenantStatusGuard.cs:21` and `Endpoints/TenantLifecycleEndpoints.cs:53` -- registry guards; reuse.
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationEndpointFilter.cs:43`, `TenantAuthorizationMiddleware.cs:24`, and `Endpoints/ErrorResults.cs:33` -- bearer tenant enforcement and 403 response; reuse.
- `src/Hexalith.Memories.Server/Cases/CaseService.cs:234` and `Tenants/TenantMismatchMonitor.cs:40` -- corrupt-record denial and Critical signal; reuse.
- `src/Hexalith.Memories.AppHost/Program.cs:1132` and `src/Hexalith.Memories.ServiceDefaults/Security/DaprTokenStartupValidator.cs:16` -- token-mode switch and production gate; preserve.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs:1170` -- valid-token sidecar client factory; reuse in the test.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs:175` -- extend the existing direct-sidecar test with wrong/valid token assertions.
- `src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs` and `tests/Hexalith.Memories.Server.Tests/Graph/GraphQueryBuilderTests.cs` -- parameterized graph behavior; audit tenant selection at callers.

## Tasks & Acceptance

**Execution:**
- [x] `tests/Hexalith.Memories.Server.Tests/Tenants/TenantContextEnforcementTests.cs` and `Authentication/ServerEndpointAuthorizationTests.cs`, `Authentication/DaprApplicationTokenMiddlewareTests.cs`, `Authentication/DaprTokenStartupValidatorTests.cs`, `Graph/GraphQueryBuilderTests.cs` -- run the five focused classes; 195 passed before approval.
- [x] `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs` -- extend the existing sidecar test to assert missing and wrong tokens fail and a valid token succeeds in enabled mode; retain default-mode behavior.
- [x] `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs` -- build its project and run only the edited method with test-only tokens and Aspire; inspect the real sidecar status. If transport fails, correct `Fixtures/AspireIngestionPipelineFixture.cs` and rerun.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/spec-5-4-tenant-context-requalification.md` -- record exact results, tenant-graph call-site audit, and any blocker or fix.

**Acceptance Criteria:**
- Given enabled token mode, when the direct sidecar test runs, then missing/wrong tokens are denied and the valid token reaches metadata.
- Given the focused tenant and graph tests, when run, then caller denials and parameterized tenant-scoped graph behavior pass without cross-tenant disclosure.

## Implementation Notes

- The direct metadata test now sends three requests to the fixture-resolved daprd HTTP endpoint when token mode is enabled: no `dapr-api-token`, a deliberately wrong token, and the fixture's configured valid token. It asserts 401/403, 401/403, and 200 respectively. The token-free branch retains its 200 assertion.
- The fixture's direct Memories and MCP application clients now attach `APP_API_TOKEN` when configured. In token mode those clients otherwise bypass daprd and receive 401 from `DaprApplicationTokenMiddleware` during fixture startup. No production authentication or token defaults changed.
- The existing planted-corruption integration test now asserts the 404 error code, absence of tenant B and stored payload in the response, and a captured Critical `TENANT_MISMATCH` event naming the requested tenant A, stored tenant B, and memory-unit ID. This is one request against the corrupted Redis hash, not separate unit-level inferences.
- A real-FalkorDB test now seeds an injection-shaped value in A and a private value in B through parameterized builder calls, counts both graphs, and verifies that A's graph contains no B node.
- Current tenant-graph audit: `rg -n 'SelectGraph\(|GRAPH\.QUERY|GRAPH\.RO_QUERY|GRAPH\.DELETE' src --glob '*.cs'` found 51 `SelectGraph` calls across 26 Server files. Each selects `tenantId`, `input.TenantId`, or `graphId` assigned from one of those tenant values. This includes indexing, search, traversal, case operations, consistency/repair, restore/import/export, derived-store correction, tenant lifecycle and metrics, and the search annotation-count path. The sole direct `GRAPH.DELETE` passes `input.TenantId`; `GRAPH.LIST` callers are infrastructure probes. Builder-generated data queries pass values through parameter dictionaries; the migration gate/backfill and lifecycle/metrics probes use constant Cypher (with parameters where values exist). No raw user value concatenation or tenant graph selection defect was found, so no graph runtime change was needed.
- The standalone `aspire run` baseline did not reach a ready Memories resource: `aspire describe` showed Redis, FalkorDB, and OpenBao healthy, `security` unhealthy, and Memories waiting. The test fixture disables Keycloak and the token-enabled focused test did reach its real sidecar.
- A token-free repeat was attempted with `env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN ... -method ...`; the fixture's EventStore gateway exited with `Authentication:JwtBearer requires either 'Authority' (production OIDC) or 'SigningKey' (development symmetric key) to be configured.` A second token-free attempt supplied the test JWT key, issuer, and audience; it still did not finish fixture startup within 65 seconds (`timeout` exit 124, xUnit `Total: 0`). Default-mode real-sidecar behavior remains unverified in this run. Fixture/AppHost integration ownership should reopen this check when startup is stable.
- For the additional matrix runs, supplying test-only `Authentication__JwtBearer__SigningKey`, `Issuer`, and `Audience` to the process removed the EventStore JWT startup failure. The corrupted-record test completed. The existing two-tenant HTTP graph test still produced no test result within a bounded 120-second run after Aspire started its application resources; it was stopped (`Total: 0`). Its endpoint traversal assertions remain unexecuted in this pass. The real-FalkorDB test proves graph separation and parameter binding below the HTTP caller, while the source audit above covers tenant graph selection at call sites.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| B1 token-free branch unexecuted | medium | defer | The branch at `TenantContextEnforcementIntegrationTests.cs:225` is unchanged, but local fixture startup prevented execution; a second run with test JWT settings timed out at 65 seconds with `Total: 0`. The default-mode lane predates this change. |
| B2 HTTP graph path unexecuted | medium | defer | `TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` did not reach its body in the bounded Aspire runs. The direct FalkorDB test covers graph separation, but cannot prove authenticated endpoint graph choice. This HTTP fixture gap predates the requalification. |
| B3 graph check only A excludes B | low | patch | `GraphQueryBuilderIntegrationTests.cs:170` checks B's node ID in A, while B could still contain A's ID. Add the symmetric count assertion. |
| B4 hostile content not read back | medium | patch | `GraphQueryBuilderIntegrationTests.cs:151` verifies the bound value before execution and node counts after, but could miss changed stored content. Read the exact A and B content back. |
| B5 missing live app-token denial check | medium | defer | The fixture now supplies the valid app token for direct clients; middleware unit tests cover missing and wrong tokens, but no live non-health-route denial ran. That live negative proof was absent before this test change. |
| B6 response code matched as text | low | patch | `TenantContextEnforcementIntegrationTests.cs:155` could find `MEMORY_UNIT_NOT_FOUND` outside the error `Code` field. Deserialize `ErrorResponse` and assert `Code`. |
| B7 mismatch log match too broad | low | patch | `TenantContextEnforcementIntegrationTests.cs:162` accepts any captured category and a non-Critical entry containing a Critical JSON fragment. Bind the match to the Memories resource and actual Critical level or exact serialized event 5400. |
| V1 enabled token branch absent from routine CI | medium | defer | CI and nightly run the integration filter without `DAPR_API_TOKEN_MODE=enabled`; the prior version already had an enabled-only sidecar assertion. The new assertions were run manually, but an enabled routine lane remains a separate pre-existing gate gap. |
| V2 live graph content not read back | medium | patch | The executed graph test checks query text, parameters, and counts, so altered stored hostile content would pass. Same root cause as B4; assert exact persisted content for both graphs. |
| V3 MCP direct transports omit app token | medium | defer | `McpServerIntegrationTests` and `McpAuthenticationIntegrationTests` construct their own transports without `dapr-api-token`; they predate this fixture change and were not part of the focused sidecar run. Token-mode MCP transport coverage needs separate ownership. |

## Verification

**Commands:**
- `aspire run` then `aspire describe` -- Redis, FalkorDB, OpenBao healthy; security unhealthy; Memories waiting. Stopped the standalone AppHost before the integration test.
- `dotnet restore tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -m:1` -- succeeded after the first test attempt exposed stale 3.117.1 integration assets against AppHost's EventStore.Aspire 3.119.0.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --no-restore -m:1` -- succeeded, 0 warnings, 0 errors.
- `env DAPR_API_TOKEN_MODE=enabled DAPR_API_TOKEN=story54-test-sidecar-token APP_API_TOKEN=story54-test-app-token dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.DaprSidecar_RequestWithoutApiToken_IsRejected` -- passed 1/1, 0 skipped, in the final 9.357s run. The test asserted missing token 401/403, wrong token 401/403, and valid token 200 against the real sidecar. Diagnostic direct HTTP probes observed 401, 401, and 200 respectively.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug -m:1` -- succeeded, 0 warnings, 0 errors. Built test assembly runs with `-class Hexalith.Memories.Server.Tests.<class>` passed: `Tenants.TenantContextEnforcementTests` 17/17; `Authentication.ServerEndpointAuthorizationTests` 31/31; `Authentication.DaprApplicationTokenMiddlewareTests` 6/6; `Authentication.DaprTokenStartupValidatorTests` 3/3; `Graph.GraphQueryBuilderTests` 138/138. Total 195/195. Negative evidence includes `TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState` and the graph builder `InjectionPrevention_*` tests.
- `env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.DaprSidecar_RequestWithoutApiToken_IsRejected` -- infrastructure-blocked before execution, then stopped (`Total: 0`): EventStore gateway missing JWT Authority/SigningKey as described above.
- `timeout -s INT 65s env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN Authentication__JwtBearer__SigningKey=<test key> Authentication__JwtBearer__Issuer=<test issuer> Authentication__JwtBearer__Audience=<test audience> dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.DaprSidecar_RequestWithoutApiToken_IsRejected` -- exit 124, xUnit `Total: 0`; fixture startup did not finish, without the prior JWT configuration error.
- `env DAPR_API_TOKEN_MODE=enabled DAPR_API_TOKEN=story54-test-sidecar-token APP_API_TOKEN=story54-test-app-token Authentication__JwtBearer__SigningKey=<test key> Authentication__JwtBearer__Issuer=<test issuer> Authentication__JwtBearer__Audience=<test audience> timeout -s INT 55s dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.MemoryUnit_CorruptedTenantId_Returns404WithoutLeakingData` -- passed 1/1, 0 skipped, 9.511s. The same request returned `404 MEMORY_UNIT_NOT_FOUND` without the foreign tenant or payload, and AppHost captured event 5400, `LogLevel: Critical`, `TENANT_MISMATCH` with requested tenant A, actual tenant B, and `mu-xyz`.
- `timeout 40s dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Graph.GraphQueryBuilderIntegrationTests.TenantIsolation_SeparateGraphs_ShouldNotLeakData` -- passed 1/1, 0 skipped, 3.312s against real FalkorDB: hostile A content absent from query text and present in `content` parameter; A and B each had one node in separate graphs; A graph returned count 0 for B's node ID.
- The token-enabled Aspire `TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` was attempted with the same test-only JWT settings and `timeout -s INT 120s`; Aspire started Memories, MCP, and EventStore, but the fixture did not finish initialization before the bound. Exit 124, xUnit `Total: 0`; no HTTP graph assertion executed. Earlier bounded 55s and 90s attempts also stopped before the test body (the first two runs logged the EventStore JWT failure). This is a remaining endpoint-level evidence gap; the real-FalkorDB test above covers the graph matrix row.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --no-restore -v:q` -- succeeded after the matrix test edits, 0 warnings, 0 errors.
- After review fixes, the integration project built with 0 warnings/errors and `GraphQueryBuilderIntegrationTests.TenantIsolation_SeparateGraphs_ShouldNotLeakData` passed 1/1 with bidirectional node exclusion and exact A/B content readback.
- `timeout -s INT 90s env DAPR_API_TOKEN_MODE=enabled DAPR_API_TOKEN=story54-test-sidecar-token APP_API_TOKEN=story54-test-app-token Authentication__JwtBearer__SigningKey=<test key> Authentication__JwtBearer__Issuer=<test issuer> Authentication__JwtBearer__Audience=<test audience> dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.MemoryUnit_CorruptedTenantId_Returns404WithoutLeakingData` -- passed 1/1, 0 skipped, 11.078s after review fixes; the captured log showed event 5400 at Critical.
- `timeout -s INT 75s env DAPR_API_TOKEN_MODE=enabled DAPR_API_TOKEN=story54-test-sidecar-token APP_API_TOKEN=story54-test-app-token Authentication__JwtBearer__SigningKey=<test key> Authentication__JwtBearer__Issuer=<test issuer> Authentication__JwtBearer__Audience=<test audience> dotnet tests/Hexalith.Memories.IntegrationTests/bin/Debug/net10.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.DaprSidecar_RequestWithoutApiToken_IsRejected` -- passed 1/1, 0 skipped, 11.958s after review fixes.
- `git diff --check` -- clean.

### 5-4-tenant-context-enforcement.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/5-4-tenant-context-enforcement.md`. This is earlier evidence, not a second plan.

# Story 5.4: Tenant Context Enforcement

Status: done

## Story

As an operator,
I want tenant context enforced at all access layers,
so that cross-tenant requests are structurally impossible, not just policy-prohibited.

## Acceptance Criteria

1. **Given** a request with a tenant ID in the payload, **when** the Memories Server processes it, **then** the tenant ID is validated against the tenant registry before any operation, **and** unknown tenant IDs are rejected with error code `TENANT_NOT_FOUND` and suggestion to list tenants (FR44).

2. **Given** a request authenticated as tenant A attempting to access tenant B, **when** the server processes it, **then** it is rejected with error code `TENANT_MISMATCH` and clear error message (FR44).

3. **Given** inter-service communication between Memories Server components, **when** any call is made, **then** DAPR API token authentication is required (NFR10), **and** unauthenticated requests are rejected.

4. **Given** all FalkorDB graph queries, **when** executed, **then** they are scoped to the tenant's dedicated database, **and** parameterized Cypher via `IGraphQueryBuilder` prevents query injection that could access other databases.

## Tasks / Subtasks

- [x] Task 1: Systematic tenant registry validation on all endpoints (AC: #1)
    - [x] 1.1 Add `ValidateTenantExistsAsync(string tenantId, CancellationToken ct)` method to `TenantStatusGuard`. Checks existence only (not active status). Returns `TENANT_NOT_FOUND` (404) for missing tenants but allows any status. Keeps validation responsibility centralized in `TenantStatusGuard` rather than scattering `TenantRegistryService.GetTenantAsync()` calls across endpoints.
    - [x] 1.2 **Status-code-aware response pattern:** `TenantStatusGuard` returns `ErrorResponse` but the HTTP status differs by error code. Use this helper pattern (or apply inline):
        ```csharp
        // TENANT_NOT_FOUND -> 404, all other tenant status errors (DELETING, PROVISIONING, FAILED) -> 409
        static IResult ToHttpResult(ErrorResponse error) =>
            error.Code == "TENANT_NOT_FOUND" ? Results.NotFound(error) : Results.Conflict(error);
        ```
        **Pre-existing bug:** Some endpoints currently use `Results.Conflict(tenantStatusError)` for all `TenantStatusGuard` responses, which incorrectly returns 409 for `TENANT_NOT_FOUND` (should be 404). Fix this during implementation.
    - [x] 1.3 Update each partially-protected endpoint with its specific guard method (per-endpoint to prevent misapplication):
        - `GET /api/tenants/{tenantId}/embedding-config` -- add `ValidateTenantActiveAsync()` (tenant must be Active to read config)
        - `PUT /api/tenants/{tenantId}/embedding-config` -- add `ValidateTenantActiveAsync()` (tenant must be Active to update config)
        - `GET /api/tenants/{tenantId}/provision-status/{instanceId}` -- add `ValidateTenantExistsAsync()` (must work for Provisioning tenants -- that's the endpoint's purpose)
        - `GET /api/tenants/{tenantId}/deletion-status/{instanceId}` -- add `ValidateTenantExistsAsync()` (must work for Deleting tenants -- that's the endpoint's purpose)
        - `POST /api/tenants/{tenantId}/verify` -- add `ValidateTenantExistsAsync()` (should work on any existing tenant regardless of status, useful for diagnosing Failed tenants)
    - [x] 1.4 Inject `TenantStatusGuard` into endpoint delegates where not already present. Only add to the 5 endpoints above.

- [x] Task 2: Cross-tenant access mismatch detection (AC: #2)
    - [x] 2.1 Identify cross-tenant mismatch vectors in the current API surface:
        - **Ingestion:** `POST /api/ingest` receives `IngestionInput.TenantId` in the body. No path-level tenantId to mismatch against (body is the sole source). No mismatch vector here.
        - **Case operations:** `POST /api/tenants/{tenantId}/cases` -- path tenantId vs `CreateCaseInput.TenantId` in body (if present). Currently `CreateCaseInput` does NOT include a tenantId field (the path tenantId is used), so no mismatch vector.
        - **Memory unit access:** `GET /api/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}` -- the memory unit's `TenantId` field could differ from the path tenantId if data corruption exists. The current code already validates via `caseService.GetMemoryUnitAsync(tenantId, ...)` which scopes by tenant.
        - **Search:** `GET /api/search?tenantId=...` -- single source, no mismatch.
        - **Graph traversal:** Search with `startNodeId` -- graph queries already scoped to tenant-specific FalkorDB database (AC4). No mismatch vector.
    - [x] 2.2 Add **triple-defense** mismatch detection for the memory unit vector. `TENANT_MISMATCH` is an **internal observability label** (log + metric), NOT a user-facing error response. Rationale: under the physical isolation model, mismatch is structurally impossible at the request boundary -- it can only happen from data corruption. Returning a distinct error code to the user would leak information about internal state; returning a standard `MEMORY_UNIT_NOT_FOUND` (404) hides the anomaly from callers while the log/metric surfaces it to operators.

        **Defense layering:** Redis key prefixing (`{tenantId}:mu:...`) is the **primary** defense -- data from another tenant should not even be retrievable by key. Story 5.3's verifier is the **secondary** data-integrity detector. This task adds a **tertiary** runtime check in the data-access path so corruption is caught on first access rather than waiting for a verification run.

        **Design rationale (documented here to prevent future "refactoring"):** Mismatch checks live inline in `CaseService` methods rather than in a decorator wrapping `CaseService`. A decorator would be cleaner abstractionally but violates anti-pattern #6 (no new abstractions for one-time operations) and adds a layer of indirection that makes the data path harder to audit. See Comparative Analysis Matrix scoring in the story's elicitation history.

    - [x] 2.3 In `CaseService` methods that retrieve data (`GetMemoryUnitAsync`, `GetCaseAsync`): after fetching, compare the returned record's `TenantId` field against the requested tenantId. On mismatch:
        - **Return null** (treated as 404 by the endpoint -- no special response path needed). Do NOT throw -- throwing could be weaponized as a DoS vector if the mismatch is attacker-triggerable.
        - **Log at `Critical` level** with structured fields: `requestedTenantId`, `actualTenantId`, `resourceType`, `resourceId`. Use `[LoggerMessage]` source generator for zero-alloc logging.
        - **Increment a metric** (if metrics infrastructure exists) named `tenant_mismatch_detected_total` with tags `{resourceType}`. If no metrics infrastructure exists yet, a counter on a static class or simple log-based counting is acceptable for MVP -- do NOT add a full metrics library for this one signal.

        **Pre-check:** Verify that `MemoryUnit` record includes a `TenantId` field. If it doesn't, the mismatch check has nothing to compare against and the field must be added to the contract first. Same for `Case` record.

    - [x] 2.4 Document `TENANT_MISMATCH` in the story's Error Codes section (this file) as an internal-only label. Also document it in `CaseService` XML docs where the check lives.

- [x] Task 3: DAPR API token authentication (AC: #3)
    - [x] 3.1 Create `deploy/dapr/config.yaml` with secret scoping (NOT access control policy -- that's a separate DAPR mechanism):
        ```yaml
        apiVersion: dapr.io/v1alpha1
        kind: Configuration
        metadata:
            name: memories-config
        spec:
            secrets:
                scopes:
                    - storeName: secretstore
                      defaultAccess: deny
                      allowedSecrets:
                          - embedding-api-key
                          - llm-secret
        ```
        **Note:** DAPR API token authentication is configured via environment variables (`APP_API_TOKEN`, `DAPR_API_TOKEN`), NOT via the configuration YAML `api.allowed` block. The `api.allowed` block controls DAPR access control policy (which APIs are callable) -- a separate concern. Do not conflate the two mechanisms.
    - [x] 3.2 Configure DAPR API token in Aspire AppHost (`src/Hexalith.Memories.AppHost/Program.cs`). Add environment variables to the DAPR sidecar and application:
        - Set `APP_API_TOKEN` on the Memories Server project (application validates incoming sidecar-to-app calls)
        - Set `DAPR_API_TOKEN` on the DAPR sidecar (sidecar validates incoming app-to-sidecar calls)
        - Use Aspire parameter or secret for token value (development only)
    - [x] 3.3 Document the DAPR API token configuration in inline comments. For production: tokens injected via environment variables or Kubernetes secrets. For development: use a fixed dev token via Aspire configuration.
    - [x] 3.4 **Scope:** This task configures DAPR-level token authentication (sidecar rejects unauthenticated requests). It does NOT implement application-level `TenantAuthorizationMiddleware` (that's Phase 1.5, architecture decision D8). MVP validates that DAPR API tokens are configured and documented.
    - [x] 3.5 **Testability note:** AC3 is fundamentally untestable in unit tests -- DAPR API token validation is handled by the DAPR runtime, not application code. Validation requires either Aspire integration tests (verify sidecar rejects unauthenticated requests) or manual verification. Document this gap explicitly.
    - [x] 3.6 **Sidecar-only access:** Document in the AppHost comments that the application port must NOT be exposed externally -- all external access must go through the DAPR sidecar. Direct access to the app port bypasses the token check. Phase 1.5's `TenantAuthorizationMiddleware` (D8) will address external access properly.
    - [x] 3.7 **Test backward compatibility:** Configure DAPR API tokens ONLY for production/staging profiles, NOT for the test Aspire AppHost fixture. Alternatively, ensure test infrastructure injects the token into requests. Verify all 39+ existing integration tests still pass after token configuration. Breaking the test suite is a non-starter.

- [x] Task 4: FalkorDB query scoping audit (AC: #4)
    - [x] 4.1 Audit all FalkorDB query paths to confirm tenant database scoping. All callers must use `tenantId` as the FalkorDB graph/database name:
        - `IndexGraphActivity.RunAsync` -- uses `input.TenantId` as graph ID
        - `GraphScopedSearch.ExecuteAsync` -- uses `normalizedQuery.TenantId` as graph ID
        - `CaseService` graph operations -- uses tenantId parameter as graph ID
        - `GraphTraversalService` -- uses tenantId parameter as graph ID
        - `VerifyConsistencyActivity` -- uses tenantId as graph ID
        - `CleanupGraphActivity` -- uses tenantId as graph ID
        - `DeleteFalkorDbBatchActivity` -- uses tenantId as graph ID
    - [x] 4.2 Confirm all Cypher queries go through `IGraphQueryBuilder` / `GraphQueryBuilder` -- no raw Cypher string construction. Grep for `GRAPH.QUERY` calls and verify they use builder-generated queries only. Known exception: `TenantIsolationVerifier` uses `GRAPH.LIST` and `GRAPH.QUERY` directly for infrastructure-level isolation testing (not application data queries) -- this is acceptable per D9.
    - [x] 4.3 If any violations are found, fix them. If all paths are already compliant, document the audit results (file list audited, findings) in this story's Dev Agent Record section -- not in source code comments. The `IGraphQueryBuilder` interface contract is already the architectural enforcement mechanism; story IDs in comments age poorly.

- [x] Task 5: Unit tests for tenant context enforcement (AC: #1, #2)
    - [x] 5.1 `tests/Hexalith.Memories.Server.Tests/Tenants/TenantContextEnforcementTests.cs`
    - [x] 5.2 Test cases for AC1 (registry validation):
        - Embedding config endpoint rejects unknown tenant with `TENANT_NOT_FOUND`
        - Embedding config endpoint rejects non-Active tenant (Provisioning, Deleting, Failed)
        - Provision status endpoint rejects unknown tenant
        - Deletion status endpoint allows Deleting tenant (existence-only check)
        - Verify endpoint allows non-Active tenant (existence-only check)
        - Verify endpoint rejects unknown tenant
    - [x] 5.3 Test cases for AC2 (mismatch detection):
        - CaseService returns null when memory unit TenantId mismatches requested tenant
        - CaseService logs Critical when tenant mismatch detected (isolation breach indicator)
        - CaseService increments mismatch counter/metric on detection
        - Endpoint returns 404 (not data leakage) when memory unit belongs to different tenant

        **How to construct mismatch scenarios in unit tests:** Use NSubstitute to mock `IConnectionMultiplexer` / `IDatabase`. Configure `HashGetAsync` to return crafted `HashEntry[]` values where the `tenantId` field contains a different tenant ID than the one requested. Assert that `CaseService` returns null and that the `ILogger` received a Critical log call (use NSubstitute's `logger.Received(1).Log(...)` verification). Example pattern:

        ```csharp
        // Arrange: mock returns a memory unit with tenantId="tenant-b" when queried under "tenant-a"
        _database.HashGetAsync("tenant-a:mu:xyz", Arg.Any<RedisValue[]>())
            .Returns(CraftMemoryUnitHash(tenantIdField: "tenant-b"));
        // Act & Assert
        var result = await caseService.GetMemoryUnitAsync("tenant-a", "xyz", ct);
        result.ShouldBeNull();
        _logger.Received(1).Log(LogLevel.Critical, ...);
        ```

    - [x] 5.4 Test cases for AC4 (graph scoping):
        - GraphScopedSearch uses tenantId as FalkorDB database name (verify via mock)
        - **Note:** "GraphQueryBuilder produces parameterized queries" is an audit finding (Task 4), not a unit test -- you cannot unit test the absence of string interpolation. Verify via code review in Task 4.
    - [x] 5.5 **AC3 is not unit-testable.** DAPR API token validation is handled by the DAPR runtime. See Task 6 for integration-level verification.

- [x] Task 6: Integration tests for tenant context enforcement (AC: #1, #2, #3)
    - [x] 6.1 `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs`
    - [x] 6.2 Test cases:
        - Request with unknown tenantId returns 404 with `TENANT_NOT_FOUND` on data endpoints
        - Request with non-Active tenantId (Deleting/Provisioning/Failed) returns 409 with appropriate status code
        - Request targeting tenant A's case from tenant B's context returns 404 (not data leakage)
        - DAPR sidecar rejects requests without API token (if configurable in test environment)
        - Search scoped to tenant A returns zero results from tenant B's indexes
        - **Mismatch detection end-to-end:** manually plant a corrupted memory unit (tenant A's Redis key, tenant B's tenantId field) via direct Redis hash write, call the memory unit GET endpoint, assert 404 response AND assert Critical log entry emitted with `TENANT_MISMATCH` label. This validates the tertiary defense layer works end-to-end.
    - [x] 6.3 Integration tests may use `[Fact(Skip = "Requires Aspire AppHost fixture")]` consistent with 5-1, 5-2, 5-3 deferral pattern. Required before Gate 2 sign-off.

### Review Findings

- [x] \[Review\]\[Decision\] Provision-status HTTP verb mismatch — resolved by keeping `GET /api/tenants/{tenantId}/provision-status/{instanceId}` as the canonical status-read contract and updating the story/tests to match the implemented API.
- [x] \[Review\]\[Decision\] Legacy records without `tenantId` fail open — resolved by keeping backward-compatible reads for legacy hashes while continuing to enforce mismatch detection when the field is present.
- [x] \[Review\]\[Patch\] Configure sidecar token enforcement instead of only application environment injection [src/Hexalith.Memories.AppHost/Program.cs:48]
- [x] \[Review\]\[Patch\] Strengthen the DAPR token integration test so it cannot pass on HTTP 200 or direct app access [tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs:147]
- [x] \[Review\]\[Patch\] Apply tenant-mismatch checks to case list and status read paths [src/Hexalith.Memories.Server/Cases/CaseService.cs:300]
- [x] \[Review\]\[Patch\] Assert the promised AC2 behaviors in the new integration tests (404 plus Critical log, zero search results, explicit 200 on deletion status) [tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs:80]

## Dev Notes

### First Principles Framing

**What this story IS:** Closing deferred hardening gaps where existing tenant isolation could be bypassed or rendered ineffective by garbage input.

**What this story IS NOT:** Building tenant isolation from scratch. Isolation is already enforced physically:

- Redis keys are prefixed `{tenantId}:...` (RediSearch, Vector, Hash) -- cross-tenant reads by key are structurally impossible
- FalkorDB uses a separate database per tenant -- cross-tenant graph queries are impossible at the connection level
- DAPR actors use `{actorType}-{tenantId}` IDs -- cross-tenant actor state is impossible

**Mental model for the dev agent:**

- AC1 (registry validation) = _early-failure hygiene_, not isolation enforcement. Rejects garbage input before it wastes resources.
- AC2 (mismatch detection) = _corruption detection_, not access control. Catches the impossible-if-isolation-works case.
- AC3 (DAPR tokens) = _channel security_, not tenant scoping. Prevents unauthenticated sidecar-to-app calls.
- AC4 (FalkorDB scoping) = _audit of existing correct behavior_, confirming what's already built.

**If you find yourself building a new abstraction, middleware, or ambient context -- STOP.** You're going beyond the story's scope. The story closes specific, enumerated gaps. It does not redesign the isolation model.

### Dependencies

- **Story 5-1 (Tenant Provisioning):** Required -- provides `TenantRegistryService`, `TenantStatusGuard`, `TenantIdGuard`, `IndexSchemaDefinitions`, all tenant contracts. Status: done.
- **Story 5-2 (Tenant Deletion):** Provides `TenantStatusGuard` with existing status check logic. Status: done.
- **Story 5-3 (Tenant Isolation Verification):** Independent but complementary. Story 5-3 verifies **data isolation** (no cross-tenant data in indexes). Story 5-4 verifies **endpoint-level enforcement** (rejecting cross-tenant API requests). Status: review.

### Implementation Priority

Implement in this order to satisfy ACs incrementally:

1. **AC1 first:** Systematic registry validation (Task 1) -- lowest risk, highest impact, closes the biggest gap
2. **AC2 second:** Mismatch detection (Task 2) -- defense-in-depth, complements AC1
3. **AC4 third:** FalkorDB audit (Task 4) -- likely already compliant, confirms rather than changes
4. **AC3 last:** DAPR API token configuration (Task 3) -- infrastructure configuration, not code logic

### Architecture Compliance

- **NFR8 (Hard Gate):** Zero cross-tenant data leakage. This story enforces it at the API boundary layer, complementing Story 5-3's data-level verification.
- **NFR10:** All inter-service communication authenticated via DAPR API tokens. This story configures it.
- **FR44:** System enforces tenant context at all access layers, rejecting cross-tenant requests with clear error messages.
- **D8 (TenantAuthorizationMiddleware):** Phase 1.5, NOT part of this story. MVP validates tenant IDs against the registry. Phase 1.5 maps authenticated identity -> authorized tenant set.
- **D9 (IGraphQueryBuilder):** All Cypher data queries through builder. Audited in Task 4.
- **D1 (FalkorDB isolation):** Database-level isolation. Graph queries scoped by using tenantId as database/graph name.

### Existing Infrastructure to Reuse

| Component               | Location                                       | Usage in This Story                                               |
| ----------------------- | ---------------------------------------------- | ----------------------------------------------------------------- |
| `TenantStatusGuard`     | `Server/Tenants/TenantStatusGuard.cs`          | `ValidateTenantActiveAsync()` -- add to unprotected endpoints     |
| `TenantRegistryService` | `Server/Tenants/TenantRegistryService.cs`      | `GetTenantAsync()` for existence-only checks                      |
| `TenantIdGuard`         | `Server/Activities/Indexing/TenantIdGuard.cs`  | Already used via `ValidateTenantId()` helper -- no changes needed |
| `ValidateTenantId()`    | `Program.cs` (static helper at bottom of file) | Format validation -- already called on all endpoints. Keep as-is. |
| `ErrorResponse`         | `Contracts/V1/ErrorResponse.cs`                | Standard error response format                                    |
| `IGraphQueryBuilder`    | `Server/Graph/IGraphQueryBuilder.cs`           | Parameterized Cypher queries -- audit only, no changes expected   |
| `GraphQueryBuilder`     | `Server/Graph/GraphQueryBuilder.cs`            | Implementation -- audit for raw Cypher violations                 |
| `CaseService`           | `Server/Cases/CaseService.cs`                  | Add tenant mismatch checks in data retrieval methods              |

### Endpoint Audit Summary (Current State)

**Fully protected** (format + registry + status check):

- `POST /api/ingest` -- `ValidateIngestionRequest` + `TenantStatusGuard`
- `GET /api/search` -- `ValidateTenantId` + `TenantStatusGuard`
- `POST /api/tenants/{tenantId}/cases` -- `CaseValidator.ValidateTenantId` + `TenantStatusGuard`
- `GET /api/tenants/{tenantId}/cases` -- `ValidateTenantId` + `TenantStatusGuard`
- `DELETE /api/tenants/{tenantId}/cases/{caseId}` -- `CaseValidator` + `TenantStatusGuard`
- `POST /api/tenants/{tenantId}/cases/{caseId}/members` -- `CaseValidator` + `TenantStatusGuard`
- `DELETE /api/tenants/{tenantId}/cases/{caseId}/members/{memberId}` -- `CaseValidator` + `TenantStatusGuard`
- `DELETE /api/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}` -- `CaseValidator` + `TenantStatusGuard`

**Partially protected** (format check only, NO registry check -- **must fix**):

- `GET /api/tenants/{tenantId}/embedding-config` -- `ValidateTenantId` only
- `PUT /api/tenants/{tenantId}/embedding-config` -- `ValidateTenantId` only
- `GET /api/tenants/{tenantId}/provision-status/{instanceId}` -- `ValidateTenantId` only
- `GET /api/tenants/{tenantId}/deletion-status/{instanceId}` -- `ValidateTenantId` only
- `POST /api/tenants/{tenantId}/verify` -- `ValidateTenantId` + `TenantIdGuard` only

**Administrative** (no tenant context needed):

- `POST /api/tenants` -- Creates new tenant (no existing tenant to validate)
- `GET /api/tenants` -- Lists all tenants
- `GET /api/tenants/{tenantId}` -- Get tenant info (already checks registry, returns 404)
- `DELETE /api/tenants/{tenantId}` -- Tenant deletion (already checks registry)

### Error Codes (Updated)

Existing tenant error codes:

- `TENANT_NOT_FOUND` (404) -- tenant does not exist in registry
- `TENANT_ALREADY_EXISTS` (409) -- duplicate provisioning attempt
- `TENANT_DELETING` (409) -- tenant is being deleted
- `TENANT_PROVISIONING` (409) -- tenant is still provisioning
- `TENANT_FAILED` (409) -- tenant in failed state
- `TENANT_UNAVAILABLE` (409) -- tenant in unknown non-active state

New label for this story (internal observability only, NOT a user-facing response code):

- `TENANT_MISMATCH` -- logged at `Critical` level and emitted as a metric when `CaseService` detects a record whose `TenantId` field mismatches the requested tenant. The user-facing response is a standard 404 (`MEMORY_UNIT_NOT_FOUND` / `CASE_NOT_FOUND`); the mismatch label is an operator signal of possible data corruption or isolation breach. Under correct physical isolation, this label should never be emitted.

### Code Conventions

- Sealed partial class for services using `[LoggerMessage]` source generator
- File-scoped namespaces: `namespace Hexalith.Memories.Server.Tenants;`
- `ErrorResponse("CODE", "message", "suggestion")` pattern for all error responses
- Singleton DI registration for stateless services
- xUnit + Shouldly + NSubstitute for testing
- Test naming: `{ClassName}Tests.cs` with descriptive method names
- Keyed DI: `"redis"` for RediSearch/Vector, `"falkordb"` for FalkorDB

### Anti-Patterns to Avoid

1. **Do NOT implement `TenantAuthorizationMiddleware`** -- that's Phase 1.5 (D8). This story adds registry validation, not identity-based authorization.
2. **Do NOT add ASP.NET Core middleware** for tenant validation. The current codebase uses minimal API delegates with explicit validation. Adding middleware would change the architecture pattern. Stick with explicit `TenantStatusGuard` calls in each endpoint.
3. **Do NOT modify `TenantIdGuard`** -- it validates format only, which is its correct responsibility. Registry validation is `TenantStatusGuard`'s job.
4. **Do NOT duplicate validation logic** -- use `TenantStatusGuard.ValidateTenantActiveAsync()` consistently. Do NOT create a new validation helper.
5. **Do NOT modify `IGraphQueryBuilder` or `GraphQueryBuilder`** -- AC4 is an audit, not a rewrite. Only fix if actual violations are found.
6. **Do NOT add ambient tenant context (e.g., `AsyncLocal<string>`, `ITenantContext`)** -- the codebase uses explicit parameter-based multi-tenancy. This is a deliberate design choice (easier to audit, no implicit state).
7. **Do NOT use `ValidateTenantId()` as a substitute for `TenantStatusGuard.ValidateTenantActiveAsync()`** -- `ValidateTenantId()` only checks format. The whole point of AC1 is that the tenant must exist in the registry.

### Previous Story Learnings (from 5-3)

- FalkorDB `RedisServerException` for graph-not-found must be caught gracefully
- ETag-based CAS retry loop (max 3 retries) used for concurrent DAPR state updates
- `DaprException` wrapping -- catch and return 503 `DAPR_UNAVAILABLE` for sidecar issues
- Resilience pattern: catch `RedisConnectionException` / `RedisServerException` internally, return structured errors
- Endpoint pattern: top-level try-catch for `DaprException` -> 503, `RedisException` -> 503
- `Stopwatch.Elapsed.TotalMilliseconds` (not `.Milliseconds`) for timing
- 1051+ tests currently passing -- run full suite before and after to catch regressions

### Git Intelligence

Recent commits show:

- `acbcffe` -- Unit tests for tenant deletion activities and workflows (5-2)
- `5bb2655` -- Unit tests for tenant provisioning activities and workflows (5-1)
- All prior Epic 5 stories are complete with test coverage established

### Edge Cases

- **Provisioning-in-progress tenant:** `GET /api/tenants/{tenantId}/provision-status/{instanceId}` must work for Provisioning tenants (that's the whole point of the endpoint). Use existence-only check, not active-status check.
- **Deleting tenant:** `GET /api/tenants/{tenantId}/deletion-status/{instanceId}` must work for Deleting tenants. Same approach.
- **Verify endpoint:** `POST /api/tenants/{tenantId}/verify` should work for any existing tenant regardless of status (useful for diagnosing Failed tenants).
- **Tenant mismatch on physical isolation:** If a `TENANT_MISMATCH` is ever detected at the data layer, this is a **critical infrastructure bug**, not a user error. Log it at `Critical` level with full context (requested tenantId, actual tenantId, resource type, resource ID).

### Gate 2 Sign-off Criteria (Story 5.4)

Gate 2 sign-off for this story requires ALL of the following:

1. All unit tests for tenant context enforcement pass (Task 5) -- registry validation, mismatch detection, graph scoping
2. All integration tests pass on real infrastructure -- not deferred, not skipped (Task 6)
3. Endpoint audit confirms ALL tenant-scoped endpoints validate against the tenant registry (Task 1 + Task 4)
4. DAPR API token is configured and verified on a running Aspire AppHost instance (Task 3) -- manual verification acceptable since AC3 is not unit-testable
5. No `TENANT_MISMATCH` errors detected during normal operation (confirms physical isolation is intact)

### Known MVP Limitations

- **No identity-based authorization:** MVP validates tenant IDs against the registry but does not map authenticated identities to tenant sets. Any caller that provides a valid tenant ID can access that tenant's data. `TenantAuthorizationMiddleware` (D8) addresses this in Phase 1.5.
- **DAPR API token is not per-tenant:** The API token authenticates the sidecar-to-application channel, not individual tenant access. It prevents external parties from directly calling the DAPR sidecar but does not provide tenant-level access control.
- **No audit trail for tenant access:** Access telemetry is structured logging only in MVP (search activity logging exists in `CaseActivityService`). Dedicated audit store is Phase 2.
- **TOCTOU race condition:** A small time-of-check-time-of-use window exists between `TenantStatusGuard` validation and the actual data operation. If a tenant is deleted in this window (milliseconds), the operation may hit a missing index and return a 404 or empty result. Not a data leakage vector -- the worst case is an unhandled-looking error. Tenant deletion is operator-initiated, not a concurrent attack vector. Acceptable for MVP; re-evaluate if automated tenant lifecycle management is added later.
- **App port must not be externally exposed:** The DAPR API token authentication protects the sidecar channel. If the application port is exposed directly (bypassing the sidecar), the token check is bypassed. Deployment guidance must enforce sidecar-only external access. Phase 1.5's `TenantAuthorizationMiddleware` (D8) addresses this properly.

### Project Structure Notes

New files go in:

- `deploy/dapr/config.yaml` -- DAPR configuration with API token and secret scopes
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantContextEnforcementTests.cs` -- unit tests
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs` -- integration tests

Modified files:

- `src/Hexalith.Memories.Server/Program.cs` -- add `TenantStatusGuard` calls to unprotected endpoints
- `src/Hexalith.Memories.Server/Cases/CaseService.cs` -- add tenant mismatch checks
- `src/Hexalith.Memories.Server/Graph/GraphQueryBuilder.cs` -- audit comment only
- `src/Hexalith.Memories.AppHost/Program.cs` -- DAPR API token configuration

### References

- [Source: _bmad-output/initiative-memories/archive-v6/epics.md -- Epic 5, Story 5.4]
- [Source: _bmad-output/initiative-memories/architecture-memories/architecture-memories.md -- NFR8, NFR10, D1, D8, D9, FR44]
- [Source: _bmad-output/initiative-memories/prd-memories/prd-memories.md -- FR44, NFR10]
- [Source: _bmad-output/initiative-memories/archive-v6/build-records/5-3-tenant-isolation-verification.md -- Previous story patterns]
- [Source: src/Hexalith.Memories.Server/Program.cs -- Endpoint audit baseline]
- [Source: src/Hexalith.Memories.Server/Tenants/TenantStatusGuard.cs -- Existing validation]
- [Source: src/Hexalith.Memories.Server/Activities/Indexing/TenantIdGuard.cs -- Format validation]
- [Source: src/Hexalith.Memories.Server/Graph/IGraphQueryBuilder.cs -- D9 contract]
- [Source: src/Hexalith.Memories.Server/Cases/CaseService.cs -- Data access layer]
- [Source: deploy/dapr/components/statestore.yaml -- Current DAPR config baseline]

## Dev Agent Record

### Agent Model Used

- Claude Opus 4.6 (1M context) — `claude-opus-4-6[1m]` via Claude Code, BMM `bmad-dev-story` workflow.

### Debug Log References

- `dotnet build Hexalith.Memories.slnx` → 0 warnings, 0 errors after all changes.
- `dotnet test tests/Hexalith.Memories.Server.Tests` → 735 passed, 2 pre-existing failures in
  `SaveDedupKeyActivityTests` (verified unchanged vs. main baseline via `git stash`).
- `dotnet test tests/Hexalith.Memories.Contracts.Tests` → 272/272 passed.
- `dotnet test tests/Hexalith.Memories.IntegrationTests` → 98 passed, 40 pre-existing failures
  (infrastructure-dependent, identical baseline on main), 16 skipped (Aspire fixture required).
- Targeted verification for affected components (`CaseService`, `IndexSyntacticActivity`,
  `TenantStatusGuard`, `TenantIsolationVerifier`, `TenantContextEnforcement`) → 72/72 passed.

### Completion Notes List

**AC1 — Systematic tenant registry validation**

- Added `TenantStatusGuard.ValidateTenantExistsAsync` (existence-only, returns `TENANT_NOT_FOUND`
  for missing tenants, null otherwise) and a static `TenantStatusGuard.ToHttpResult(ErrorResponse)`
  helper that maps `TENANT_NOT_FOUND` → 404 and all other tenant-status codes → 409.
- Fixed the pre-existing 409-vs-404 bug on all five existing `ValidateTenantActiveAsync` call sites
  (ingest, cases create, memory-unit delete, case delete, search) — each now routes through
  `ToHttpResult`.
- Wired guards into the five partially-protected endpoints per the per-endpoint policy:
  `ValidateTenantActiveAsync` on `GET|PUT /api/tenants/{tenantId}/embedding-config`;
  `ValidateTenantExistsAsync` on `GET /api/tenants/{tenantId}/provision-status/{instanceId}`,
  `GET /api/tenants/{tenantId}/deletion-status/{instanceId}`, and `POST /api/tenants/{tenantId}/verify`.
  The verify endpoint's manual registry check was replaced with the guard so the `TenantRegistryService`
  parameter was removed — both paths reach the same registry via DI.

**AC2 — Cross-tenant mismatch detection (tertiary defense)**

- Added `tenantId` as a persisted hash field on memory units in `IndexSyntacticActivity.RunAsync`.
  Cases already stored `tenantId`; memory-unit hashes did not and were the missing contract piece.
- `CaseService.GetMemoryUnitAsync` and `CaseService.GetCaseAsync` now read the stored `tenantId`
  and compare it to the requested tenantId. On mismatch they return null (so the endpoint surfaces
  a standard 404 without leaking internal state) and record the event via the new
  `TenantMismatchMonitor`, which logs `Critical` with structured fields through `[LoggerMessage]`
  (event id 5400) and increments a process-wide `MismatchCount` counter. No metrics library was
  introduced for this one signal per anti-pattern #6.
- Legacy hashes without a `tenantId` field are treated as matches (primary defense is the key prefix)
  so existing data survives the rollout without spurious Critical alerts.

**AC3 — DAPR API token authentication**

- Created `deploy/dapr/config.yaml` with secret-scope restrictions (deny-by-default, allow only
  `embedding-api-key` and `llm-secret`). Inline comments clarify that API token auth is not driven
  by the configuration YAML `api.allowed` block (which is access-control policy) and that the
  application port must never be exposed externally — the sidecar is the token boundary.
- Updated `AppHost/Program.cs` to read `APP_API_TOKEN` / `DAPR_API_TOKEN` from the ambient
  environment only when `DAPR_API_TOKEN_MODE=enabled` is set (production/staging opt-in), load
  `deploy/dapr/config.yaml` into the DAPR sidecar, and propagate both token values to the application
  resource and the sidecar. The default (unset) keeps local dev and the integration-test fixture
  token-free so the 39+ existing tests continue to pass (task 3.7).
- AC3 cannot be exercised in unit tests (DAPR runtime owns token validation). The placeholder
  integration test `DaprSidecar_RequestWithoutApiToken_IsRejected` now targets the sidecar metadata
  endpoint directly so a future unskip cannot pass by accidentally talking to the app endpoint.

**AC4 — FalkorDB query-scoping audit**

- Audited all 18 `falkor.QueryAsync(...)` call sites across the Server project and confirmed every
  one uses a `tenantId` / `graphId` derived from `tenantId` as the graph database argument:
    - `Activities/Indexing/IndexGraphActivity.cs` (6 calls) — `graphId = input.TenantId`
    - `Activities/Indexing/CleanupGraphActivity.cs` — `input.TenantId`
    - `Activities/Indexing/VerifyConsistencyActivity.cs` — `tenantId`
    - `Activities/Tenants/VerifyTenantActivity.cs` — `input.TenantId`
    - `Activities/Tenants/DeleteFalkorDbGraphActivity.cs` — `input.TenantId`
    - `Activities/Tenants/DeleteFalkorDbBatchActivity.cs` (2 calls) — `input.TenantId`
    - `Activities/Tenants/ProvisionFalkorDbActivity.cs` — `graphId = input.TenantId`
    - `Cases/CaseService.cs` (11 calls) — `tenantId` or `input.TenantId`
    - `Graph/GraphTraversalService.cs` (2 calls) — `graphId = tenantId`
    - `Search/GraphScopedSearch.cs` (2 calls) — `graphId = normalizedQuery.TenantId`
    - `Program.cs` (1 call in helper) — `tenantId`
- All parameterized Cypher flows through `IGraphQueryBuilder` / `GraphQueryBuilder` (D9). Three
  constant-string queries exist outside the builder — all are infrastructure probes with no user
  input and no injection vector:
    1. `ProvisionFalkorDbActivity`: `"CREATE (n:_SystemInit {ts: timestamp()}) WITH n DELETE n RETURN 1"`
    2. `VerifyTenantActivity`: `"MATCH (n) RETURN count(n)"`
    3. `DeleteFalkorDbGraphActivity`: `"MATCH (n) DETACH DELETE n"`
- `TenantIsolationVerifier` uses `GRAPH.LIST` / `GRAPH.QUERY` directly for infrastructure isolation
  testing (not application data queries); acceptable per D9.
- **Finding:** All paths compliant. No source changes required for AC4; audit recorded here per the
  task 4.3 directive (no story IDs leaked into production comments).

**Tests**

- Added `tests/Hexalith.Memories.Server.Tests/Tenants/TenantContextEnforcementTests.cs` (15 tests,
  all passing): covers `ValidateTenantExistsAsync` for unknown and every tenant status, `ToHttpResult`
  status-code mapping (404 for not-found, 409 for `TENANT_DELETING`/`TENANT_PROVISIONING`/`TENANT_FAILED`/
  `TENANT_UNAVAILABLE`), `CaseService.GetMemoryUnitAsync` mismatch detection with logger + counter
  verification, legacy-hash backward compatibility, `CaseService.GetCaseAsync` mismatch detection,
  and review follow-up coverage for `ListCasesAsync` / `GetCaseStatusAsync` mismatch handling.
  A local `CapturingLogger<TCategory>` fixture avoids the NSubstitute inability to proxy
  `ILogger<CaseService>` (category class is internal + Microsoft.Extensions.Logging.Abstractions is
  strong-named).
- Added `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs`
  (8 tests, all `[Fact(Skip = "Requires Aspire AppHost fixture…")]` per the 5-1/5-2/5-3 deferral
  pattern): AC1 endpoint responses (unknown tenant → 404, provisioning → 409, deleting-status for
  deleting tenant → 200, verify on failed tenant → 200, verify on unknown → 404), AC2 end-to-end
  planted-corruption scenario that asserts 404 response plus Critical log emission via the Aspire
  fixture log sink, AC2 cross-tenant search isolation with an explicit empty-result assertion, and the
  AC3 sidecar-rejects-unauthenticated placeholder wired to the sidecar metadata endpoint.

### File List

**Modified**

- `src/Hexalith.Memories.Server/Tenants/TenantStatusGuard.cs` — added `ValidateTenantExistsAsync`
  and the static `ToHttpResult` helper (committed in `9cd3b97`).
- `src/Hexalith.Memories.Server/Program.cs` — routed existing guard call sites through
  `ToHttpResult` (5 sites), wired guards into the 5 partially-protected endpoints, removed the
  manual registry lookup from the verify endpoint.
- `src/Hexalith.Memories.Server/Cases/CaseService.cs` — tenant mismatch detection in
  `GetMemoryUnitAsync` / `GetCaseAsync`, `ReadStoredTenantId` helper, added
  `Hexalith.Memories.Server.Tenants` using.
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSyntacticActivity.cs` — persist
  `tenantId` on the memory-unit hash so mismatch detection has a field to compare against.
- `src/Hexalith.Memories.AppHost/Program.cs` — opt-in DAPR API token injection gated by
  `DAPR_API_TOKEN_MODE=enabled`; DAPR config path + sidecar token propagation now wired in AppHost.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` — added an
  in-memory log provider and exposed the fixed DAPR sidecar HTTP endpoint for integration assertions.
- `_bmad-output/initiative-memories/archive-v6/build-records/5-4-tenant-context-enforcement.md` — this file (status,
  tasks, Dev Agent Record).

**Added**

- `src/Hexalith.Memories.Server/Tenants/TenantMismatchMonitor.cs` — `[LoggerMessage]` Critical
  event 5400 and process-wide counter for TENANT_MISMATCH observability.
- `deploy/dapr/config.yaml` — DAPR Configuration with secret-scope restrictions and deployment
  guidance comments.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantContextEnforcementTests.cs` — 15 unit tests.
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantContextEnforcementIntegrationTests.cs` —
  8 skipped integration tests (Aspire fixture prerequisite).

## Change Log

| Date       | Change                                                                                                                                                                                                                            |
| ---------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 2026-04-14 | Story 5.4 implemented end-to-end (AC1–AC4). 15 unit tests pass; 8 integration tests deferred to Aspire fixture per Gate 2 sign-off checklist.                                                                                     |
| 2026-04-14 | Code review follow-up applied: kept provision-status as `GET`, preserved legacy hash compatibility, wired DAPR config/tokens into the sidecar, extended case mismatch checks, and tightened the skipped integration placeholders. |
