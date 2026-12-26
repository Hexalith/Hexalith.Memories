---
title: 'Amend live-tenant grants through the lifecycle workflow'
type: feature
ticket: 42
created: '2026-12-14'
status: done
baseline_revision: 'de0448d61d04b9f39f4e38a9599f03f0715434a7'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad/custom/story-scope-guard.md
  - _bmad/custom/story-phase-ledger.md
  - _bmad/custom/epic-ac-verification.md
  - _bmad/custom/remediation-runtime-checklist.md
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
---

<frozen-after-approval reason="human-owned intent">

## Intent

**Traces:** R9, FR44 (partial), NFR10, AD-5, AD-6, AD-12.

An operator needs to change which internal applications belong to an Active tenant's grant. Let the lifecycle workflow commit each authorized amendment in EventStore and verify the resulting membership, including a first grant for an older tenant.

## Boundaries & Constraints

**Always** bind the authenticated operator, operation and one canonical tenant throughout retries. Check both additions and removals against the same fresh operator artifact. Preserve the original registration evidence.

**Never** edit the allowlist, expose a generic privilege override or extend CLI/MCP. Leave call-time admission (34.9), cached revocation (34.43), wider durable revalidation (34.46–47), deactivation (34.35) and erasure (34.45) to their owners.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- | --- |
| R9 | Amend | Active, authorized additions or removals | Commit delta and principal before changing membership. Verify the exact resulting set, including empty. | Withhold success on uncertain evidence. |
| R9 | First grant | Active with no original grant | Create and verify membership from an empty base. | Never infer membership from the allowlist. |
| R9 | Refusal | Authenticated without GrantAmendment, tenant claims, wildcard, unknown ID or non-Active tenant | No lifecycle commit or grant change. | Return a sanitized diagnostic. |
| R9 | Race or resume | Same base revision, duplicate delivery or lost response | Apply once against the observed membership or refuse. | Never rebase stale work or overwrite a later decision. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs` checks tenant paths. Limit operator handling to the exact matched method and endpoint. Reuse `AuthorizeHumanLifecycleOperationAsync` and its ordinal workload index.
- `src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs` folds the original grant fingerprint. Deletion still depends on it. Track live revision and membership separately.
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs` owns strong reads, ETag writes and `HasProvisioningGrantMembershipAsync`. Keep the initial activation check strict.

## Tasks & Acceptance

**Execution**

- [x] `src/Hexalith.Memories.Contracts/V1/` and `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs` — add route, DTO, JSON metadata and wire reservations. Update `docs/operations/route-surface.md` including retry behavior and route count.
- [x] `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs` and middleware above — authorize before parsing, validate disjoint ordinal sets, check Active and schedule one bound workflow. Use ErrorResults and endpoint telemetry.
- [x] `src/Hexalith.Memories.EventStore/Domain/`, `Routing/MemoriesCatalogDeclarations.cs`, `src/Hexalith.Memories.EventStoreExtensions/MemoriesCatalogAdapters.cs` and `src/Hexalith.Memories.DomainService/` — register amendment command, validate envelope actor and tenant, serialize Active and predecessor checks, fold the event and return an exact receipt.
- [x] Under `src/Hexalith.Memories.Server/`, implement both `EventStoreIntegration/` adapters, workflow and activity dispatch in `Workflows/`, `Activities/Tenants/` and `Hosting/MemoriesWorkflowRegistration.cs`. Revalidate authority at each boundary. In `Tenants/` and `Serialization/`, conditionally project the committed receipt and verify by strong read.
- [x] In the five test projects below, cover every matrix row, catalog and wire guards, mismatched receipts, revoked authority, deletion races, stale provisioning replay and actual Dapr dispatch. Assert persisted state for two tenants. Give the fixture a separate amendment operator and check exact permissions.

**Acceptance Criteria**

- R9 — When a second tenant's scope is substituted during replay, the workflow shall refuse before touching its grant.
- R9 — When membership returns to an earlier value, a delayed writer from that earlier revision shall still fail.
- R9 — When the projection acknowledgement is lost, an exact retry shall verify the committed result without emitting another event.

## Implementation Notes

The PATCH handler accepts an explicit predecessor revision and two disjoint lists. A grant change adds absent IDs and removes present IDs. A fresh operator lookup supplies the issuer, subject, principal and ordinal workload index. The workflow instance digest covers these identity bindings, the operation, tenant, amendment, predecessor and a server-issued attempt ID.

The tenant aggregate checks Active status and the prior fingerprint and revision. It keeps the original registration evidence intact for deletion. Only the latest exact decision can replay its receipt. A newer artifact can authorize recovery while preserving the original event's authority revision. The activity retains the pre-commit registry ETag through the conditional write, then reads the complete grant back with strong consistency. The HTTP wait is bounded to 30 seconds.

Current provisioning stores an explicit empty grant when the request omits membership. The live test starts a historical grant-less provisioning input through Dapr to cover the distinct older state.

Review tightened the authenticated workflow binding with a dedicated Data Protection purpose. Keep the same persistent key ring and application discriminator across replicas. The gateway now returns a SHA-256 digest and committed operator-artifact revision. The Server reconstructs the exact event for validation. A confirmed refusal is distinct from an uncertain result. The route guide records key sharing, ID reuse and the original-operator recovery constraint.

## Plan Change Log

- 2026-12-14, new → draft. Ticket finder resolved 34.42. Baseline discovery and claim checks appear below.
- 2026-12-14, draft → ready-for-dev. The maintainer approved the plan and requested implementation in this session. See the create-story baseline.
- 2026-12-14, ready-for-dev → in-progress. Approval includes implementation. All five pre-development discovery counts in TestResults/story-34.42/before.log match the baseline. The isolated Aspire fixture reported Memories healthy.
- 2026-12-14, in-progress → in-review. Independent checks passed. See the Local Review Readiness Audit.
- 2026-12-14, in-review → built. The Quick review and final readiness audit are complete. All 346 focused cases and both Release builds passed.
- 2026-12-26, built → done. Owner confirmed PO closeout via `tickets.py mark 34.42 done`. Merged to `main` via [PR #89](https://github.com/Hexalith/Hexalith.Memories/pull/89) (`2a8fb523`, 45/45 File List match), shipped in `v4.3.0` (`9a7ce6e7`, green CI run `51731531446` and Release run `51736447224`), with Quick review (5/5 findings patched, 0 deferred), 346 focused cases + full `check.py` unit suite, and C1–C6 readiness checks passing.

## Review Triage Log

### Quick review, 2026-12-14

Five findings. Three high, two medium, zero low, false or unverified.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Oversized result | high | patch | The EventStore CommandsController drops results over 65,536 characters. The full event repeats membership, so even 600 allowed IDs of length 60 exceed the cap. Bind the original event with a compact digest. |
| Authority withdrawn between commit and projection | medium | patch | The revoked-after-commit test proves that projection stops. AD-5 and the frozen retry boundary require this refusal. Another operator cannot take over. Document how to recover through the original operator after authorized restoration. Separate lifecycle repair is outside this operation. |
| Self-issued start | high | patch | The sidecar accepts client-selected workflow IDs. An unkeyed hash verifies consistency alone. Protect the authenticated start with the Server's registered data protection service and verify before tenant access. |
| Expired authorization | high | patch | The original time limit started after reading JSON. HumanOperatorResolution.FreshUntilUtc can pass during body or state reads. Check freshness before tenant access, dispatch and disclosure. |
| Previously consumed ID | medium | patch | CanAmend rejects older IDs at the current revision but a boolean failure produced a retryable 503. Distinguish a definitive conflict from missing evidence. |

## Design Notes

Propose `PATCH /api/v1/tenants/{tenantId}/grant` with add/remove lists, amendment ID and expected revision (initially zero). Return the verified revision on success and the current revision only to authorized callers on conflict. Bound the wait and allow exact retries after timeout. Bind retries to the original tenant, operator identity, delta and base. Compare revision and prior fingerprint in the aggregate. Distinguish missing legacy evidence from an explicitly empty grant. Reuse canonical set helpers and receipt validation patterns. Keep amended membership separate from provisioning compensation. A late activation replay must never restore the initial set.

## Verification

Run the discovery command below before and after each phase. Run focused classes on the corresponding Debug builds using `DiffEngine_Disabled=true dotnet exec "$assembly" -class "$class"` with fully qualified names in a disposable checkout. Include new amendment tests plus WireContractRegisterTests, MemoriesCatalogTests, ProductionCatalogAdapterTests, MemoriesAggregateAdapterTests, AggregateCommandHandlerTests, TenantRegistryServiceTests, TenantProvisioningMutationTests, TenantProvisioningOperatorAuthorityTests, RouteSurfaceContractTests, AspireOperatorSecretsFixtureTests and TenantProvisioningIntegrationTests. Use standard output paths for the live fixture with `env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled`. Require all to pass.

Baseline fixture probe on 2026-12-14 ran two cases. One failed at line 41 because the fixture supplies `integration-grant-workload` while the test expects zero workloads. Preserve the provisioning-only operator as a negative control.

```bash
run-with-temp bash -ec 'p=Hexalith.Memories.IntegrationTests; dotnet build "tests/$p/$p.csproj" -c Debug -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/out" -m:1 > "$TMPDIR/build.log" || { tail -30 "$TMPDIR/build.log"; exit 1; }; DiffEngine_Disabled=true dotnet exec "$TMPDIR/out/bin/$p/debug/$p.dll" -class "$p.Fixtures.AspireOperatorSecretsFixtureTests" -noLogo'
```

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| --- | --- | --- |
| September 2026 reservations | anti-template | Problem inventory only. |
| 34.8, 34.33, 34.41 | current-narrow-pattern | Verified lookup, wire guard and grant reader respectively. |

### Slice Proof

Read back one tenant's amended grant independently of enforcement. The prerequisite plans show operator lookup and wire registration done, provisioning grants built and present on main.

### Epic AC Verification

Verified 2026-12-14 against `de0448d61d04b9f39f4e38a9599f03f0715434a7`. SPINE is the architecture context above and S is `src/Hexalith.Memories.Server`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “adding or removing an app ID on a live tenant is an AD-6 grant-amendment lifecycle operation and not an edit to the operator artifact” | Design | `rg -n -F 'adding or removing an app ID' "$SPINE"` | AD-5 line 147. | confirmed |
| “grant amendment” is an enumerated lifecycle-workflow operation | Location | `rg -n -F 'lifecycle repair, grant amendment' "$SPINE"` and `rg GrantAmendment "$S/Authentication/OperatorArtifact/OperatorLifecycleOperation.cs"` | AD-5 and enum value 4. | confirmed |
| “The tenant aggregate handles only registration and status-change commands” | Existence | `rg 'public static MemoriesDomainResult Handle' src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs` | Two handlers at baseline. | confirmed |
| “No tenant lifecycle endpoint amends grants” | Absence | `rg 'app.Map' "$S"/Endpoints/Tenant*Endpoints.cs` and `cat src/Hexalith.Memories.Contracts/V1/TenantUpdateInput.cs` | Display-name PATCH only. Verify moved to TenantDiagnosticsEndpoints. | confirmed |
| “No current source declares a tenant grant” | Absence | `rg -in grant src --type cs` and `rg MaterializedGrantAppIds "$S/Tenants/TenantRegistryService.Provisioning.cs"` | 2026-12-14 correction for 34.42. The historical five hits predate 34.41. Now 267 matches include a materialized grant and exact membership reader. Reuse them. | corrected |

### Remediation Runtime Checklist

Categories 1 and 3 require live registered dispatch, owner and revision checks, duplicate suppression and cross-tenant negatives. No child workflow or migration. Category 5 uses the ledger.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant grant PATCH, operator authentication, Dapr instance and activity ownership, tenant aggregate envelope and event fold, grant projection and strong readback.

**Tests:** `TenantProvisioningOperatorAuthorityTests.GrantPatch_AuthorizesBeforeParsingAndDoesNotExemptOtherRoutes`, `TenantProvisioningMutationTests.SubstitutedTenantOrOperationRefusedBeforeEitherTenantRead`, `MemoriesAggregateAdapterTests.AmendmentRequiresGatewayPrincipalAndTenantAndReplaysOriginalReceipt`, `TenantGrantAmendmentTests.MissingEvidenceIsDistinctFromEmptyAndOnlyAnExactRetryCanRecoverTheReceipt`, `TenantProvisioningIntegrationTests.GrantAmendmentDispatch_VerifiesExactRetriesAndPreservesTheOtherTenant`.

**Command:** `run-with-temp bash TestResults/story-34.42/verify.sh EventStore.Tests DomainService.Tests IntegrationTests Server.Tests` in the local disposable checkout harness. The reproducible assembly invocation is below.

**Result:** 6 named cases passed, including both authorization cases. Wrong-tenant replay stopped before a tenant read or command. The Dapr fixture verified the legacy tenant's added and removed membership and the unchanged control grant. The fixture uses the in-memory command adapter. DomainService replay and gateway receipt tests exercise the production boundaries independently.

### Focused verification

2026-12-14 before review — All 338 focused cases passed. Contracts 51, EventStore 38, DomainService 22, Integration 11 and Server 216. No failures, errors or skipped cases. The final discovery agreed with the dev-story row, and `git diff --check` passed.

Debug builds and native xUnit v3 cases in disposable checkouts used the commands below. Each checkout included the working changes and the root-declared dependency sources. The integration run used standard output paths and Dapr token enforcement.

```bash
run_lane() {
    local p="Hexalith.Memories.$1"
    shift
    local assembly="tests/$p/bin/Debug/net11.0/$p.dll"
    local filters=()
    for class in "$@"; do filters+=(-class "$p.$class"); done
    dotnet build "tests/$p/$p.csproj" -c Debug -p:UseHexalithProjectReferences=true -m:1 &&
        env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled DiffEngine_Disabled=true dotnet exec "$assembly" "${filters[@]}" -noLogo -reporter verbose
}
run_lane Contracts.Tests V1.TenantGrantAmendmentInputTests V1.TenantProvisioningInputSerializationTests V1.WireContractRegisterTests
run_lane EventStore.Tests Domain.AggregateCommandHandlerTests Domain.TenantGrantAmendmentTests MemoriesCatalogTests
run_lane DomainService.Tests MemoriesAggregateAdapterTests ProductionCatalogAdapterTests
run_lane IntegrationTests Fixtures.AspireOperatorSecretsFixtureTests Tenants.TenantProvisioningIntegrationTests
run_lane Server.Tests Activities.Tenants.TenantProvisioningMutationTests Deployment.RouteSurfaceContractTests EventStoreIntegration.TenantProvisioningGrantReceiptTests Tenants.TenantProvisioningOperatorAuthorityTests Tenants.TenantRegistryServiceTests Workflows.TenantProvisioningWorkflowTests
```

### Local Review Readiness Audit

On 2026-12-14, `uv run "$PWD/_bmad/method/scripts/tickets.py" --project-root "$PWD" find 34.42` returned this exact plan at `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-amend-live-tenant-grants-through-the-lifecycle-workflow-plan.md`, entry 42, actual in-progress. Evaluated prospective in-review.

- C1 passed. Both NUL-delimited Git commands in the ledger matched 30 modified and 13 untracked paths against all 43 File List entries, no renames or exclusions. All paths matched File Scope. `git diff --check` passed.
- C2 passed. Ordered creation and development rows reconcile with independent discovery using the command below. The five respective totals were 370, 198, 11, 2868 and 574 methods. `run-with-temp bash TestResults/story-34.42/verify.sh` repeated the described focused checks with 338 passing, zero skipped. Both fixture-only checks passed independently. Server and DomainService Release builds passed using the default packages with no warnings.
- C3 and C4 passed. All five tasks are complete. The joined v7 plan owns the transition from in-progress to in-review. No legacy tracker applies.
- C6 passed. This new artifact has no historical or current checkpoint table. The Dapr dispatch and first grant test covers amendment and legacy creation. GrantPatch tests cover refusal. TenantGrantAmendmentTests and the lost projection cases cover competing, delayed and repeated attempts.
- Rechecked the source claims. `git grep -in grant de0448d61d04b9f39f4e38a9599f03f0715434a7 -- 'src/*.cs'` confirms the corrected 267 baseline matches. The new handler and PATCH now address the two baseline gaps. AD-5 and the operation enumeration remain unchanged.

### Final Local Review Readiness Audit

On 2026-12-14 the same ticket finder returned entry 42 and the exact plan above at in-review. Evaluated the transition to built and prospective done. The attended build publishes built only.

- C1 passed after every review edit. The two Git commands in the final row matched 45/45 paths from the original baseline in both directions. Thirty modified and fifteen new paths, no exclusions or renames. The new receipt and workflow outcome are in scope. `git diff --check` passed.
- C2 passed. All implementation and review work is accounted for in chronological rows. Repeated the discovery command before and after the patches, verified totals and reran `run-with-temp bash TestResults/story-34.42/verify.sh` using the focused classes above. All 346 cases passed with no errors or skips across Contracts (51), EventStore (38), DomainService (22), Server (224) and Integration (11). The fixture-only repeat passed 2/2. Both package-reference Release builds passed without warnings using the command below.
- C3 and C4 passed. The join and status remain unique. All five execution tasks are checked. The prospective done evidence check does not change ownership of the final transition.
- C6 passed. No checkpoint rows were introduced or removed. No findings were deferred. The reviewed diff still touches only workflow dispatch and tenant-scoped retry handling from the runtime checklist. Re-ran the claim checks above. The grant reader remains present alongside the new handler and route.
- The large event produced a gateway receipt below 256 characters. Tampering and forged admission failed. Expiry during input or registry reads withheld the revision. The live test rejected a consumed ID at the current revision, preserved the second tenant and verified the legacy grant after retries. A withdrawn operator cannot project a pending decision until the original authority is restored. See [operator recovery](../../../../../docs/operations/route-surface.md#tenant-grant-amendments).

```bash
run-with-temp bash -ec 'for lane in DomainService Server; do p=Hexalith.Memories.$lane; dotnet build "src/$p/$p.csproj" -c Release --artifacts-path "$TMPDIR/out" -m:1; done'
```

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-amend-live-tenant-grants-through-the-lifecycle-workflow-plan.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Contracts/V1/*`
- `src/Hexalith.Memories.EventStore/Domain/**`
- `src/Hexalith.Memories.EventStore/Routing/MemoriesCatalogDeclarations.cs`
- `src/Hexalith.Memories.EventStoreExtensions/MemoriesCatalogAdapters.cs`
- `src/Hexalith.Memories.DomainService/*.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Endpoints/Tenant*.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/*.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/*.cs`
- `src/Hexalith.Memories.Server/Workflows/*Grant*.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistry*.cs`
- `src/Hexalith.Memories.Server/Serialization/*.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/*.cs`
- `tests/Hexalith.Memories.DomainService.Tests/*.cs`
- `tests/Hexalith.Memories.EventStore.Tests/**`
- `tests/Hexalith.Memories.Server.Tests/**`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/Aspire*.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/*.cs`

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-amend-live-tenant-grants-through-the-lifecycle-workflow-plan.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs`
- `src/Hexalith.Memories.Contracts/V1/MemoriesRoutes.cs`
- `src/Hexalith.Memories.Contracts/V1/TenantGrantAmendmentInput.cs`
- `src/Hexalith.Memories.Contracts/V1/TenantGrantAmendmentResult.cs`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `src/Hexalith.Memories.DomainService/MemoriesTenantAggregateAdapter.cs`
- `src/Hexalith.Memories.DomainService/TenantGrantDomainResult.cs`
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs`
- `src/Hexalith.Memories.EventStore/Domain/Commands/AmendTenantGrantCommand.cs`
- `src/Hexalith.Memories.EventStore/Domain/Events/TenantGrantAmendedEvent.cs`
- `src/Hexalith.Memories.EventStore/Domain/Results/MemoriesDomainResult.cs`
- `src/Hexalith.Memories.EventStore/Domain/Results/TenantGrantReceipt.cs`
- `src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs`
- `src/Hexalith.Memories.EventStore/Routing/MemoriesCatalogDeclarations.cs`
- `src/Hexalith.Memories.EventStoreExtensions/MemoriesCatalogAdapters.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/AmendTenantGrantActivity.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.Grant.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/IMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/InMemoryMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs`
- `src/Hexalith.Memories.Server/Serialization/PersistenceModelMapper.cs`
- `src/Hexalith.Memories.Server/Serialization/StoredTenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Grant.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantGrantAmendmentWorkflow.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantGrantOutcome.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantGrantWorkflowInput.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/TenantGrantAmendmentInputTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs`
- `tests/Hexalith.Memories.DomainService.Tests/ProductionCatalogAdapterTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/TenantGrantAmendmentTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/MemoriesCatalogTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireOperatorSecretsFixtureTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantProvisioningIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/TenantProvisioningMutationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/TenantProvisioningGrantReceiptTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs`

## Change Log

Original cumulative comparison revision `de0448d61d04b9f39f4e38a9599f03f0715434a7`.

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-14 | create-story | Drafted the amendment plan. | Native xUnit test methods, phase +0 and cumulative +0 in each project. Contracts 369 → 369, EventStore 195 → 195, DomainService 10 → 10, Server 2862 → 2862, Integration 573 → 573. Exact command below. | matched 1/1 against the original baseline with `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-14 | dev-story | Implemented operator-authorized amendments, verified projection, exact retries, replay protection, wire registration and live dispatch. | Native xUnit test methods from the exact discovery command below, before and after development. Contracts 369 → 370 (phase +1, cumulative +1), EventStore 195 → 198 (+3, +3), DomainService 10 → 11 (+1, +1), Server 2862 → 2868 (+6, +6), Integration 573 → 574 (+1, +1). | matched 43/43 against the original baseline with `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`, no exclusions. |
| 2026-12-14 | code-review | Reviewed all in-scope changes. Applied all five Quick review dispositions and independently verified 346 cases. | Native xUnit test methods from the exact command below before and after review. Phase and cumulative deltas respectively are Contracts 370 → 370 (+0, +1), EventStore 198 → 198 (+0, +3), DomainService 11 → 11 (+0, +1), Server 2868 → 2869 (+1, +7), Integration 574 → 574 (+0, +1). Expanded receipt, forgery and ID reuse coverage within existing methods. | matched 45/45 against the original baseline with `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`, no exclusions. |

```bash
run-with-temp bash -eo pipefail -c 'for lane in Contracts.Tests EventStore.Tests DomainService.Tests Server.Tests IntegrationTests; do p=Hexalith.Memories.$lane; echo "$p"; dotnet build "tests/$p/$p.csproj" -c Debug -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/out" -m:1 > "$TMPDIR/build.log" 2>&1 || { tail -30 "$TMPDIR/build.log"; exit 1; }; dotnet exec "$TMPDIR/out/bin/$p/debug/$p.dll" -list full -noLogo | rg -c "^    Test method:"; done'
```
