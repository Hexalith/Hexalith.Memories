---
title: 'Materialize provisioning grants from lifecycle evidence'
type: feature
ticket: 41
created: '2026-12-14'
status: done
baseline_revision: 'f801c2f48045de6d525a8b0ab4623e8dbde815b2'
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

**Problem:** Operators can start tenant provisioning. They have no way to bind and provision a tenant-specific internal-caller grant.

**Approach:** Bind the operator's selected app IDs to registration evidence in EventStore. Materialize and verify that grant within the owning provisioning attempt, and remove it when that attempt compensates.

## Boundaries & Constraints

**Always:** Use one validated operator-artifact snapshot for the operator decision and ordinal membership checks. Give old V1 requests that omit the optional set zero privileges. Preserve missing evidence in historical workflow inputs and failed registrations. Record an explicit empty set as empty evidence and zero memberships. Keep the principal and committed set immutable on replay and retry.

**Never:** Change the existing status or axis vocabulary, expose grant members in public status or diagnostics, grant authority from ordinary configuration, or implement the grant amendment (34.42), call-time enforcement (34.9), or erasure revocation (34.45) in this slice.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- | --- |
| R9 | Valid provisioning | Authorized operator and enumerated allowlisted IDs | Commit the canonical set and principal before materialization. A fresh exact tenant/app-ID read reflects the materialized set before activation. | Unconfirmed or mismatched verification prevents activation. |
| R9 | Empty provisioning | Explicit empty list | Commit an empty set and verify no app ID is granted. | Preserve the distinction from old evidence with no set. |
| R9 | Invalid selection | Unknown, case-mismatched, wildcard or pattern entry | Refuse before registration, scheduling or backend work. | Return a sanitized validation error. |
| R9 | Failure and resume | Materialized or possibly materialized grant followed by provisioning failure | Remove the grant and verify absence with the existing backend compensation. Retain the original committed set. | Resume the same owned cleanup. A conflicting retry or stale delivery cannot change the grant. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs` and `Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs` own authorization and scheduling. Use the validated artifact's ordinal workload index. The startup route already refuses implicit scheduling.
- `src/Hexalith.Memories.Server/Activities/Tenants/InitializeTenantRegistryActivity.cs` and `Tenants/TenantRegistryService.cs` commit registration and reconcile the registry projection using the exact EventStore receipt. `Tenants/TenantRegistryService.Provisioning.cs` owns the tenant-row ETag, active attempt, compensation and terminal seal.
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs` decides registration and retry ownership. `src/Hexalith.Memories.DomainService/MemoriesTenantAggregateAdapter.cs` enforces gateway actor binding. The production and in-memory gateway adapters are under `src/Hexalith.Memories.Server/EventStoreIntegration/`.
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs` sequences initialization, resource dispatch, verification, compensation and terminal projection. Activities are registered in `Hosting/MemoriesWorkflowRegistration.cs`.

## Tasks & Acceptance

**Execution**

- [x] `src/Hexalith.Memories.Contracts/V1/TenantProvisioningInput.cs`, `WireContractRegister.json` in the same folder and `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs` — reserve additive `grantAppIds` with the effective DTO shape, preserving historical reads and the public constructor and deconstruction.
- [x] `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs` and `Authentication/OperatorArtifact/` — keep authorization before parsing, validate the selected set against the same snapshot, and schedule an ordinal canonical set. Return sanitized `INVALID_INPUT` on invalid selection or a conflicting retry before scheduling.
- [x] `src/Hexalith.Memories.EventStore/Domain/`, `src/Hexalith.Memories.Server/EventStoreIntegration/`, `Tenants/TenantRegistryService.cs` and `Serialization/` — carry the optional set through the registration command, event, fold, receipt and registry projection. Compare the immutable set on same-instance replay and exact failed-predecessor replacement, including an authoritative commit whose projection needs replay.
- [x] `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs`, `Activities/Tenants/`, `Tenants/TenantRegistryService.Provisioning.cs` and `Hosting/MemoriesWorkflowRegistration.cs` — dispatch and verify the grant projection from the committed set. Fence materialization, cleanup and activation on the exact tenant and attempt. Confirm removal after lost acknowledgments and on resumed compensation.
- [x] `tests/Hexalith.Memories.{Contracts.Tests,DomainService.Tests,EventStore.Tests,Server.Tests,IntegrationTests}/` — extend the V1 serialization, gateway receipt, aggregate, registry, workflow and real Dapr provisioning proof. Verify persisted nonempty and empty grants, committed evidence after compensation and an unaffected second tenant. Update `docs/operations/route-surface.md`.

**Acceptance Criteria**

- R9: When registration evidence commits but its projection or a grant operation loses its response, the same authorized attempt shall reconcile the exact original set or stay out of Active.
- R9: When an activity receives an old or foreign attempt, it shall refuse before writing, reading back or removing the other tenant's grant. An exact tenant/app-ID membership read shall grant only a materialized member.

## Implementation Notes

- The authorized operator resolution carries the frozen ordinal workload index from the same artifact read. Validation precedes registry access, and a failed retry compares its canonical selection with the committed registration projection before scheduling.
- EventStore records the selected app IDs alongside the original principal. New registrations without a selection commit an empty set. Historical workflow inputs and their recorded absence remain replay-compatible. The registry checks the exact EventStore receipt when replay repairs a missing projection or replaces the authorized failed predecessor.
- Grant materialization and cleanup share the tenant registry ETag with the attempt owner and lifecycle seal. Strong reads verify the complete materialized value. Compensation closes grant creation, removes the value, and verifies absence before reporting failure. Registration evidence survives compensation. The workflow resumes an unconfirmed cleanup with the exact `RemoveGrant` retry marker.
- Runtime checklist categories 1 and 3 use the live Dapr activity dispatch and the focused tests that deliver lost acknowledgments, foreign and stale activity calls, and a materialization racing with cleanup. Category 5 uses the reconciled File List.

- Review closed seven findings. The workflow durably validates grant-bearing input before registration and checks tenant scope before registry I/O. It materializes only after the existing Redis retirement check. The POST compares a known grant only for its recorded owner, preserving uniform duplicate handling for other operators. EventStore retains raw membership in the registration event and a canonical set fingerprint in serialized aggregate state. The rollout and recovery guides cover mixed-version workers and the `RemoveGrant` phase.

## Plan Change Log

- 2026-12-14, new → `draft`. The ticket finder resolved 34.41 and returned all three prerequisite plans as done. Created the plan and captured comparable baseline discovery below.

- 2026-12-14, `draft` → `ready-for-dev`. The user approved the plan and asked to continue implementation.

- 2026-12-14, `ready-for-dev` → `in-progress`. Began implementation after an isolated Aspire fixture baseline. `aspire start --isolated --non-interactive --no-build --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` and `aspire wait memories --timeout 40` reported Memories healthy. Redis, FalkorDB, OpenBao and the Memories Dapr sidecar were healthy. The EventStore process showed Finished in this standalone fixture. The isolated AppHost was stopped.

- 2026-12-14, `in-progress` → `in-review`. The Local Review Readiness Audit passed after independent discovery and 283 passing focused cases.

- 2026-12-14, `in-review` → `built`. All execution tasks, Quick review fixes and the final readiness audit are complete. All 294 focused cases and the package-reference Server Release build passed.

- 2026-12-26, `built` → `done`. Owner confirmed PO closeout via `tickets.py mark 34.41 done`. Merged to `main` via [PR #88](https://github.com/Hexalith/Hexalith.Memories/pull/88) (`de0448d6`, 42/42 File List match), shipped in `v4.3.0` (`9a7ce6e7`, green CI run `51731531446` and Release run `51736447224`), with Quick review (7/7 findings patched, 0 deferred), 294 focused cases + full `check.py` unit suite, and C1–C6 readiness checks passing.

## Review Triage Log

### 2026-12-14 Quick review

2 high, 4 medium, 1 low, 0 false, 0 maybe-false.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Direct workflow start skips the grant allowlist | high | patch | The real Dapr fixture starts the named workflow directly. The first workflow and aggregate checks can accept canonical input without checking its membership. Validate grant-bearing starts against the exact artifact snapshot before registration. |
| Foreign activity reads the supplied tenant's grant before checking scope | medium | patch | Each operation reads the ETagged registry row after checking only the workflow instance provided in the payload. Bind the tenant to the actual instance before any registry operation and preserve the existing ETag owner check. |
| Stale status permits scheduling a request that conflicts with known evidence | medium | patch | The strong registry read can hold a committed set while the status still reads Provisioning. Compare the known set before scheduling regardless of that status. When no registry row is available, a concurrent request carries no failed predecessor and the authoritative register command must refuse it. That first-writer race cannot change the grant or touch resources. |
| Conflict handling reveals selection equality to a non-owner | medium | patch | The first review patch compares a known grant in a Provisioning row for any authorized provisioning operator. A different operator can distinguish the exact original selection by the response. Gate that comparison on the recorded principal and issuer/subject fingerprint. |
| Administrative state diff exposes raw membership | high | patch | EventStore's authenticated stream diff consumes the replayed state and returns changed values. Preserve the full set in the registration event and a canonical set fingerprint in the folded state so administrative replay exposes no raw app IDs. |
| The linked recovery runbook omits the `RemoveGrant` phase | low | patch | The generic recovery event already accepts the exact marker. The linked guide lists the phases and omits the new one. |
| Materialization precedes the existing retirement fence | medium | patch | Redis admission checks the same-ID fence in `ProvisionRediSearchActivity` before backend creation. Materialization must follow that existing check, including when a restored lifecycle stream could no longer reject an already retired ID. |

## Design Notes

Use additive nullable fields internally so an old durable workflow can replay its old activity sequence. Normalize omitted membership to an empty set for new registrations. For failed legacy registrations, preserve missing original evidence and refuse a different set. Check the original set again at the serialized EventStore decision even if a registry snapshot allowed scheduling.

Use a distinct materialized field in the existing single-tenant registry projection and reuse its strong-read and ETag write helpers. Read the value back and compare the entire ordinal set, including an explicitly empty value. Use the same row for the activation check and compensation fence so a late delivery cannot recreate the grant. Attempt cleanup even if materialization never returned. Keep the EventStore registration evidence. Preserve the existing recovery path if the Active commit may already have succeeded.

## Verification

- Use the discovery command below with the same five projects for every phase. Run focused classes `TenantProvisioningInputSerializationTests`, `WireContractRegisterTests`, `MemoriesAggregateAdapterTests`, `AggregateCommandHandlerTests`, `TenantProvisioningOperatorAuthorityTests`, `TenantRegistryServiceTests`, `TenantProvisioningWorkflowTests` and `TenantProvisioningMutationTests` using native xUnit `-class` on their built assemblies.
- Run the live `Hexalith.Memories.IntegrationTests.Tenants.TenantProvisioningIntegrationTests` class from the built integration assembly with Dapr API and app tokens unset and `DAPR_API_TOKEN_MODE=enabled`. Inspect the persisted grant and immutable evidence for success, failure and a separate tenant. Exercise the EventStore receipt bearer binding through the gateway adapter in addition to the Dapr fixture.
- Build in a disposable copy of the repository. Place discovery artifacts beneath that copy so the V1 register test can locate the source tree. Build the live fixture with the standard project output paths in the same disposable copy because Aspire launches its projects with `--no-build`.
- Run `git diff --check` and compare the exact plan-ledger paths on review readiness.

### Local Review Readiness Audit

2026-12-14. This is the canonical v7 plan for ticket 34.41, entry 41. Actual status `in-progress`, evaluated status `in-review` (prospective).

- C1 passed. With `baseline=f801c2f48045de6d525a8b0ab4623e8dbde815b2`, `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z` match all 40 File List paths in both directions. No rename or exclusion. `git diff --check` passed.
- C2 passed. Ordered create-story and dev-story rows reconcile. Independently reran `run-with-temp bash TestResults/story-34.41/provisioning-grants.sh`. Native xUnit discovery matched 369 Contracts, 194 EventStore, 10 DomainService, 2,860 Server and 572 Integration methods. The disposable checkout preserves the discovery configuration and supplies the expected repository ancestry. All 283 focused cases passed, with zero failures, errors or skips. [Verification output](../../../../../TestResults/story-34.41/independent-verification.log)
- C3 passed. The plan is `in-progress` and the prospective `in-review` transition is valid after development verification.
- C4 passed. `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.41` returned this plan with entry 41 and status `in-progress`. The current v7 plan owns status.
- C6 passed. The plan declares no checkpoint-state tables to reconcile.

Matrix evidence came from executed tests. `RunAsync_GrantProjectionFollowsCommittedRegistrationAndPrecedesActivation` and the live provisioning class cover valid and explicit empty input. `PostTenants_RefusesInvalidGrantBeforeRegistryOrScheduling` covers ordinal, unknown, wildcard and pattern refusal. `RunAsync_ResumesExactGrantRemovalAfterLostAcknowledgment`, `LostGrantAcknowledgmentsReconcileAndDoNotTouchAnotherTenant` and the live class cover compensation and resume.

### Final Local Review Readiness Audit

2026-12-14. This is the canonical v7 plan for ticket 34.41, entry 41. Audited status `in-review`. Evaluated terminal states `built` (attended Build output) and `done` (prospective).

- C1 passed. The original baseline is `f801c2f48045de6d525a8b0ab4623e8dbde815b2`. `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z` match all 42 File List paths in both directions. No rename or exclusion. `git diff --check` passed.
- C2 passed. The final code-review row follows create-story and dev-story. The independent five-lane run discovered 369 Contracts, 195 EventStore, 10 DomainService, 2,862 Server and 573 Integration methods. The final verification passed 286 non-integration and eight live cases. The package-reference Server Release build passed with zero warnings and errors.
- C3 passed. The reviewed plan is `in-review`. The prospective completion checks pass after the Quick lens and verification. The attended Build workflow publishes `built` at presentation.
- C4 passed. `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.41` returns this exact in-review plan and entry 41. Prerequisite plans 34.8, 34.33 and 34.44 resolve as done.
- C6 passed. The artifact has no evidence checkpoint-state tables. The completed Quick triage contains a verified disposition for every finding and no open work.

Comparable native xUnit discovery and focused checks used `run-with-temp bash TestResults/story-34.41/provisioning-grants.sh`. The retained log shows a Redis connection failure in fixture initialization before live execution. This is a fixture startup reliability bug, observed in `AspireIngestionPipelineFixture.StartTopologyAsync`. One unchanged-source rerun with `run-with-temp bash TestResults/story-34.41/provisioning-grants.sh IntegrationTests` passed all eight cases. [Unit execution, discovery and first fixture attempt](../../../../../TestResults/story-34.41/final-reviewed-verification.log) · [Live rerun](../../../../../TestResults/story-34.41/final-reviewed-live-retry.log)

The package-reference build ran with `run-with-temp bash -c 'dotnet build src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj --configuration Release -p:UseHexalithProjectReferences=false --artifacts-path "$TMPDIR/artifacts" -m:1 -v:minimal'`. [Release build](../../../../../TestResults/story-34.41/final-release-server-build.log)

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| --- | --- | --- |
| September 2026 Epic 34 reservations | anti-template | Problem inventory only. |
| Story 5.1 provisioning saga | historical-reference-only | Origin of workflow, verification and compensation. |
| Stories 34.8, 34.33 and 34.44 | current-narrow-pattern | Reuse the live ordinal artifact, V1 guard and fenced provisioning seams. |

### Slice Proof

The observable outcome is the tenant/app-ID lookup after verified provisioning and after compensated failure. That outcome is independently testable without call-time enforcement, amendment or erasure. The ticket finder returns 34.8, 34.33 and 34.44 as done.

### Epic AC Verification

Verified 2026-12-14 against `f801c2f48045de6d525a8b0ab4623e8dbde815b2`. Here `S` is `src/Hexalith.Memories.Server` and `SPINE` is the architecture file listed in frontmatter.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “explicit app-ID set in the tenant's AD-6 lifecycle evidence” and “limited to app IDs already present in the operator artifact's allowlist” | Location | `rg -n -F -e 'explicit app-ID set' -e 'limited to app IDs already present' "$SPINE"` | AD-5 records the intended set, authorizer and membership constraint. | confirmed |
| “grants are enumerated and any wildcard requires its own architecture decision” | Location | `rg -n -F 'grants are enumerated and any wildcard requires its own architecture decision' "$SPINE"` | AD-5 records the wildcard rule. | confirmed |
| “AD-6 binds per-tenant grants and requires verification, compensation, and resumable cleanup” | Location | `rg -n -F -e 'per-tenant grants' -e 'verification, compensation, and resumable cleanup' "$SPINE"` | AD-6 records both. | confirmed |
| “TenantProvisioningWorkflow has no grant step” | Absence | `rg -in 'grant' "$S/Workflows/TenantProvisioningWorkflow.cs"` | Exit 1. The workflow initializes, provisions, verifies and compensates existing backends. | confirmed |
| “VerifyTenantActivity verifies only the three backends” | Behavior | `rg -n '// Verify' "$S/Activities/Tenants/VerifyTenantActivity.cs"` | RediSearch, Redis Vector and FalkorDB checks. | confirmed |
| “No current source declares a tenant grant” | Absence | `rg -in -e 'tenant.*grant' -e 'grant.*tenant' src --glob '*.cs'` | Current grant mentions cover operator-artifact references and unrelated grants. The historical five-hit count describes its original revision. No provisioning-grant resource is declared. | confirmed |
| “TenantProvisioningInput carries no app-ID grant set” | Shape | `cat src/Hexalith.Memories.Contracts/V1/TenantProvisioningInput.cs` | Tenant ID, display name and vector dimensions. | confirmed |

Independently re-ran the architecture phrase lookups and live path checks after development and review. The AD-5 and AD-6 clauses remain at their governing headings. `rg -n 'nameof\(.*GrantActivity\)|GrantAppIds' src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs` shows validation, materialization, verification and compensated removal. The three backend checks remain in `VerifyTenantActivity.cs`. `rg -n 'GrantAppIds' src/Hexalith.Memories.Contracts/V1/TenantProvisioningInput.cs src/Hexalith.Memories.EventStore/Domain/Events/TenantRegisteredEvent.cs` confirms the new V1 field and original event evidence. The absence claims above describe the creation baseline.

### Remediation Runtime Checklist

Categories 1 and 3 apply. Prove real dispatch of registered activities and exact-owner, duplicate-safe grant removal on resumed compensation. Cover lost acknowledgments and racing deliveries. Category 5 is reconciled in the ledger. This slice adds no child workflow or migration. Review confirmed all four grant activities in `MemoriesWorkflowRegistration.cs` and ran live dispatch with token enforcement. The mutation tests verified that scope refusal precedes registry I/O, exact-owner retry reconciles uncertain writes, and late delivery cannot recreate the materialized grant after the compensation fence.

## Cross-Tenant Negative Evidence

**Surfaces:** Grant materialization, membership, activation and compensation for one tenant and provisioning attempt.
**Tests:** `TenantProvisioningMutationTests.LostGrantAcknowledgmentsReconcileAndDoNotTouchAnotherTenant`, `TenantProvisioningMutationTests.GrantMaterializationRacingWithCompensationCannotRecreateTheGrant`, and `TenantProvisioningIntegrationTests.ProvisioningWithInitiatingBearer_PreservesExistingGraphAndCompensatesIndexes`.
**Command:** Run `run-with-temp bash TestResults/story-34.41/provisioning-grants.sh Server.Tests IntegrationTests` from the module root, or build the same Debug projects in a disposable checkout and run their built assemblies with native xUnit `-class` for `Hexalith.Memories.Server.Tests.Activities.Tenants.TenantProvisioningMutationTests` and `Hexalith.Memories.IntegrationTests.Tenants.TenantProvisioningIntegrationTests`. The latter runs with both Dapr token variables unset and `DAPR_API_TOKEN_MODE=enabled`.
**Result:** Seven mutation cases and eight live Dapr cases passed. The four direct-start negatives left no registration or backends, and the same tenant ID subsequently provisioned successfully with a valid grant. The owner-privacy regression confirmed equal responses to matching and differing guesses by another authorized operator. Foreign deliveries were refused, and stale deliveries after replacement left both the replacement grant and the second tenant's membership intact. The durable fixture retained a second tenant's nonempty grant during compensation, persisted explicit empty evidence, and kept the failed tenant's original evidence after removing its materialized grant.

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-materialize-provisioning-grants-from-lifecycle-evidence-plan.md`
- `src/Hexalith.Memories.Contracts/V1/TenantProvisioningInput.cs`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `src/Hexalith.Memories.EventStore/Domain/**`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/**`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/*MemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistry*.cs`
- `src/Hexalith.Memories.Server/Serialization/PersistenceModelMapper.cs`
- `src/Hexalith.Memories.Server/Serialization/StoredTenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflowInput.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/*Provisioning*.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/InitializeTenantRegistry*.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/**`
- `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/**`
- `tests/Hexalith.Memories.Server.Tests/Authentication/OperatorArtifact/**`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/**`
- `tests/Hexalith.Memories.Server.Tests/Tenants/**`
- `tests/Hexalith.Memories.Server.Tests/Workflows/**`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantProvisioningIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `docs/operations/route-surface.md`
- `docs/operations/tenant-onboarding-offboarding.md`

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-materialize-provisioning-grants-from-lifecycle-evidence-plan.md`
- `docs/operations/route-surface.md`
- `docs/operations/tenant-onboarding-offboarding.md`
- `src/Hexalith.Memories.Contracts/V1/TenantProvisioningInput.cs`
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json`
- `src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs`
- `src/Hexalith.Memories.EventStore/Domain/Commands/RegisterTenantCommand.cs`
- `src/Hexalith.Memories.EventStore/Domain/Commands/UpdateTenantLifecycleStatusCommand.cs`
- `src/Hexalith.Memories.EventStore/Domain/Events/TenantRegisteredEvent.cs`
- `src/Hexalith.Memories.EventStore/Domain/Results/TenantProvisioningReceipt.cs`
- `src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs`
- `src/Hexalith.Memories.EventStore/Domain/TenantProvisioningGrant.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/InitializeTenantRegistryActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/InitializeTenantRegistryInput.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/MaterializeTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/RemoveTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/TenantProvisioningGrantInput.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/ValidateTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/VerifyTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/HumanOperatorResolution.cs`
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreMemoriesCommandStore.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs`
- `src/Hexalith.Memories.Server/Serialization/PersistenceModelMapper.cs`
- `src/Hexalith.Memories.Server/Serialization/StoredTenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryEntry.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflowInput.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/TenantProvisioningInputSerializationTests.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/WireContractSnapshot.cs`
- `tests/Hexalith.Memories.DomainService.Tests/MemoriesAggregateAdapterTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TenantProvisioningIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Activities/Tenants/TenantProvisioningMutationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/TenantProvisioningGrantReceiptTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Workflows/TenantProvisioningWorkflowTests.cs`

## Change Log

Original cumulative comparison revision `f801c2f48045de6d525a8b0ab4623e8dbde815b2`.

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-14 | create-story | Created the joined Story 34.41 Build plan. | Native xUnit test methods, phase +0 and cumulative +0 in each lane. Contracts 368 → 368, EventStore 194 → 194, DomainService 10 → 10, Server 2851 → 2851, Integration 572 → 572. Discovery command below. | Matched 1/1 from the original baseline. `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z` show the new plan. |
| 2026-12-14 | dev-story | Implemented grant selection, authoritative evidence and fenced projection. Native xUnit ran 283 focused cases across ten classes, including four in the token-enforced Dapr fixture. The gateway class verified signed payload binding and exact receipts. | Native xUnit test methods discovered using the five-project command below in a disposable checkout. Phase and cumulative deltas are Contracts 368 → 369 (+1), EventStore 194 → 194 (+0), DomainService 10 → 10 (+0), Server 2851 → 2860 (+9), Integration 572 → 572 (+0). EventStore and live integration strengthened existing methods. | Matched 40/40 from `f801c2f48045de6d525a8b0ab4623e8dbde815b2` using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. `git diff --check` passed. |

| 2026-12-14 | code-review | Closed the seven recorded findings. Independently verified the final Server Release build and all 294 focused cases. The live retry passed after a fixture Redis startup failure. | Native xUnit test methods, review phase and cumulative deltas. Contracts 369 → 369 (phase +0, cumulative +1), EventStore 194 → 195 (+1, +1), DomainService 10 → 10 (+0, +0), Server 2860 → 2862 (+2, +11), Integration 572 → 573 (+1, +1). Commands and logs are in the Final Local Review Readiness Audit. | Matched 42/42 against the original baseline using both Git commands in C1. The Quick review and all in-scope review patches are complete. |

```bash
run-with-temp bash -o pipefail -c 'for lane in Contracts.Tests EventStore.Tests DomainService.Tests Server.Tests IntegrationTests; do project="Hexalith.Memories.$lane"; printf "\n%s\n" "$project"; if dotnet build "tests/$project/$project.csproj" --configuration Debug -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" -m:1 > "$TMPDIR/$lane.log" 2>&1; then dotnet exec "$TMPDIR/artifacts/bin/$project/debug/$project.dll" -list full -noLogo | rg -c "^    Test method:"; else tail -35 "$TMPDIR/$lane.log"; fi; done'
```
