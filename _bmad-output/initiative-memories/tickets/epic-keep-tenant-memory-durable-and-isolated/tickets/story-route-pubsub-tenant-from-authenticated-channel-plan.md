---
title: 'Route pub/sub tenant from the authenticated channel'
type: feature
ticket: 10
created: '2026-12-16'
status: done
baseline_revision: '8200767863b7aa853f4929a12f040d56d26f2428'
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

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R9 tenant authority and R19 tenant component of CloudEvent identity (FR44, FR75 in part, NFR8/NFR10, AD-5).

**Problem:** The pub/sub callback currently selects a tenant from a publisher-supplied `source` prefix.

**Approach:** Bind `/events/ingest` to one authenticated subscription. Look up its exact component, topic and scoped publisher in the protected Story 34.8 artifact, then apply the merged Story 34.9 admission checks before any tenant write.

## Boundaries & Constraints

**Always:** One tenant per subscribed topic. Compare channel identifiers and declared tenant IDs ordinally. Apply the same gate to ordinary and curated events. Keep `source` as event metadata.

**Never:** Envelope fields, request headers and legacy source maps establish no channel identity or tenant authority. Story 34.2 owns durable duplicate identity, 34.15 owns preflight semantics, 34.27 owns persisted attribution, 34.44 owns provisioning authority, and 34.43/34.46 own renewed authority. Phase 1.5 owns per-tenant topics and production activation.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected behavior | Delivery outcome |
| --- | --- | --- | --- | --- |
| R9, R19 | Admitted | Exact binding, allowlisted publisher, explicit grant, committed `Active`, tenant declaration absent or equal | Case/workflow or curated index uses the admitted tenant, including when `source` matches a legacy map for another tenant | Existing success behavior |
| R9 | Channel or declaration denied | Missing or ambiguous route, ordinal mismatch, malformed or conflicting tenant declaration | Zero tenant effects, sanitized reason code | `DROP` |
| R9 | Admission refused | Unlisted publisher, missing grant, non-`Active` tenant, unavailable or invalid committed proof | Zero tenant effects, sanitized reason code | Bounded Dapr retry for the shared gate's opaque refusal |
| R9 | Transport denied | Unscoped publisher, missing token, or service invocation to the callback | Delivery never enters candidate routing | Dapr or HTTP denial |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreSubscriptionStartup.cs` validates the single unconditional MVC `ITopicMetadata` binding in programmatic mode. `src/Hexalith.Memories.ServiceDefaults/Security/DaprApplicationTokenMiddleware.cs` validates the app token when configured.
- `src/Hexalith.Memories.Server/Authentication/OperatorArtifact/OperatorIdentityArtifactLookupService.cs` resolves exact tuples. `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs` reads the allowlist and uses `CommittedTenantAdmissionReader` for the grant and lifecycle state.
- `src/Hexalith.Memories.EventStore/EventIngestionService.cs` enters `TenantEventRouter` before the curated and workflow branches. The router owns case mapping and may create a case. `CloudEventRequestNormalizer.cs` and `CloudEventEnvelopeParser.cs` own envelope parsing.

## Tasks & Acceptance

**Execution:**

- [x] In `EventStoreSubscriptionStartup.cs`, `ServerEventStoreIntegrationExtensions.cs` and `DaprApplicationTokenMiddleware.cs`, bind admission to the startup-validated callback and require positive receiver-token verification. Load the preflight's read-only transport binding at startup and require its component and topic to equal endpoint metadata. Close unqualified, declarative and tokenless delivery.
- [x] Add `tools/validate_pubsub_channel.py` and `tests/tooling/production_deployment_evidence/test_validate_pubsub_channel.py`. Before enrollment or channel changes, verify the effective manifests and operator artifact. Require one protected publisher, the intended sole subscriber, deny-by-default mTLS invocation policy excluding the callback, a dedicated receiver token reference, and exactly one matching artifact row. On success export only the component, topic and publisher for the operator to mount read-only. Report failures with reason codes. Qualify against an isolated broker with no alternative writer.
- [x] Add a fail-closed admission dependency in `src/Hexalith.Memories.EventStore/EventIngestionService.cs` and a Server adapter in `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs`. Reuse exact artifact routing and `TrustedInternalAdmission` with no delegation or lifecycle exception. Require the workload resolution and route to agree on artifact revision. Pass only the admitted tenant to `TenantEventRouter.cs` before case lookup, leases, dedup, workflow, curated index or tenant-scoped observation. Preserve public signatures and existing case, dedup and workflow behavior for admitted deliveries.
- [x] In the normalizer/parser and `src/Hexalith.Memories.EventStore/EventIngestionController.cs`, preserve the captured outer envelope and check `tenantid`, binary `ce-tenantid`, and `metadata.tenantId` within native EventStore envelopes for ordinal consistency. Treat duplicate or malformed declarations as invalid. Map refusal to sanitized Dapr status and logs without envelope values, tenant IDs, or credentials. Retry transient artifact read failures.
- [x] Cover the matrix in `tests/Hexalith.Memories.EventStore.Tests/EventIngestionServiceTests.cs`, the hosted `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/` tests, and `tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.cs`. Reuse `src/Hexalith.Memories.AppHost/TrustedInternalAdmissionFixture.cs` and its committed stream and scoped sidecars. Migrate the nightly intake and `tests/Hexalith.Memories.Integration.NightlyTests/Restore/BackupRestoreFidelityIntegrationTests.Nightly.cs` publishes to a scoped publisher, with isolated one-route setups for distinct tenants.
- [x] Update `docs/dev/eventstore-integration.md`, `docs/dev/telemetry.md`, `docs/operations/deployment-configuration.md`, `docs/operations/route-surface.md`, and the CloudEvent paragraph in `prd-memories.md`. Replace source-routing examples, resolve the dated PRD gap note and document opt-in, validator, migration and the one-topic limit. Update `DocumentationCompletenessTests` and affected deployment or route contract assertions.

**Acceptance Criteria:**

- R9: When an operator preflights a channel for enrollment, the check shall reject publisher scope drift, ambiguity or an alternate callback path before enabling delivery.
- R9, R19: When Dapr delivers an admitted event, durable effects shall appear only under the artifact-selected tenant. When Dapr delivers a denied event, neither tenant shall gain a case, reservation, workflow or curated index mutation.

## Implementation Notes

- Resolve paths from the Git root containing this plan, `/home/administrator/projects/hexalith/memories-story-34-10`. Baseline discovery and the isolated Aspire startup run from pinned, disposable copies. Their logs are in `TestResults/story-34.10/`. Wait for the worktree root submodule checkout to finish before launching a build.

## Plan Change Log

- 2026-12-16. `draft` to `ready-for-dev`. The user approved implementation from the fetched baseline `8200767863b7aa853f4929a12f040d56d26f2428`.

- 2026-12-16. `ready-for-dev` to `in-progress`. The worktree is based on the approved origin/main revision and the pinned discovery run is active.

- 2026-12-16. `in-progress` to `in-review`. The Local Review Readiness Audit evaluated prospective `in-review` for the canonical v7 ticket 34.10 and its actual `in-progress` plan. C1 matched 53/53 using the ledger commands and the exact baseline. C2 confirmed ordered phases, per-project native discovery and Python baseline/candidate counts. C3 passed the proposed transition, C4 joined exactly one ticket using `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.10`, and C6 found no review-state evidence tables on this artifact. Scoped Dapr, nightly replay and focused checks passed. See the worktree test logs.

- 2026-12-16. The branch synchronization captured the reviewed source in `206fef203815056c36db326b25c04f804cb417c8`. Reopened the worktree at that exact commit, reconciled it against the original baseline, and repeated verification from the synchronized source. The interrupted nightly attempt did not supply the final full-suite result.

- 2026-12-16. `in-review` to `built`. The Local Review Readiness Audit checked the canonical v7 plan against ticket 34.10 and the original baseline. C1 matched the exact 54 changed paths against both lists, C2 reconciled all five comparable discovery units and the final Quick review row, C3 verified the attended workflow's `built` transition, C4 resolved the same live ticket, and C6 found no unresolved checkpoint table. All seven selected cases passed in the full nightly rerun at `206fef203815056c36db326b25c04f804cb417c8`.

- 2026-12-16. `built` to `done`. The Local Review Readiness Audit passed for this plan. C1 matched 54/54 paths and statuses using `git diff --name-status --no-renames` from `82007678` to `2289ed1e` and from `5437f2ab^1` to `5437f2ab`. C2 matched the ordered ledger against native discovery logs for all four projects and the Python suite. C3 and C4 used `tickets.py find 34.10` to confirm the prior state and canonical plan, then `tickets.py mark 34.10 done` applied the transition. C6 found zero review-state checkpoint tables. The final review passed seven live Dapr cases with no skips and built the signed published-package candidate profile. On the merged checkout, `python3 references/Hexalith.Builds/check.py` passed the Release build and 7,147 cases across nine unit-test projects. The deployment evidence suite passed 105 cases. The GitHub push guard rejected the generated merge subject with `subject-empty, type-empty` before product tests ran. [PR #92](https://github.com/Hexalith/Hexalith.Memories/pull/92), [merge CI guard](https://github.com/Hexalith/Hexalith.Memories/actions/runs/49829106990/job/153531966653).

## Review Triage Log

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Curated payload target | high | patch | The V1 upsert and removal contracts identify the index partition with `data.tenantId`. The shared parser now treats it as an explicit declaration before route effects. Hosted cases cover both contracts and the isolated broker checks the foreign payload declaration. |
| Alternate sidecar callback source | high | patch | Dapr inputs can use a configured callback and the receiver token identifies the sidecar only. Preflight now refuses receiver-visible input bindings that could use the enrollment callback. [Dapr input binding routing](https://v1-19.docs.dapr.io/developing-applications/building-blocks/bindings/howto-triggers/) |
| Incomplete operator artifact | medium | patch | The earlier positive fixture omitted required schema-v1 writer, review, operator and workload fields. Preflight now rejects structurally incomplete payloads. Runtime remains authoritative for full artifact validation. |
| Durable denial evidence | medium | patch | A same-ID positive replay could obscure which delivery created the workflow. The live test now uses independent positive identity and compares the workflow inventory around the denied deliveries. |
| Isolated broker evidence | medium | patch | Redis logical databases share credentials and network reachability. The test broker now uses a separate Redis instance with an ACL for the scoped sidecars and a read-only test observer. |
| Default published-host dependency cohort | medium | defer | The exact same explicit profile fails on the fetched baseline against 4.1.5 with missing `TenantGrantAmendedEvent` and `RoutedObservationSnapshot`. The candidate profile compiles using signed matching packages. The release dependency is recorded in the deferred register. |
| Legacy response documentation | medium | patch | The broker retried application-specific `accepted` and `duplicate` statuses. The guide now documents the observed bounded retries. [Dapr subscriber responses](https://docs.dapr.io/reference/api/pubsub_api/) |
| Pre-existing broker acknowledgement behavior | medium | defer | The baseline controller returns the same application-specific response statuses. Preserve the approved existing success behavior and review an acknowledgement change with the intake owner. The issue is in the deferred register. |
| Story file scope | medium | patch | CONTRIBUTING requires a direct writable allowlist on the joined v7 plan. The exact reviewed paths are now present under File Scope. |
| Effective receiver secret custody | medium | patch | Manifest reference checks cannot establish namespace-wide Secret read authorization. The operator instructions now require checking effective ServiceAccount and Dapr secret-store access before enrollment. |

## Design Notes

The immutable transport binding carries no tenant or credentials. The shipped manifests' binding is `pubsub`, `memories-events`, `eventstore`. Require a new preflight and coordinated deployment for scope changes. Drain or isolate the subscription backlog before rebinding it to another tenant. Keep `SourceToTenantMap` for handler inventory and diagnostics. The pinned Tenants and Platform local consumers must migrate to an enrolled channel for intake. This story's product proof uses the isolated Dapr/EventStore fixture. Production enrollment and credentials are owned by deployment operators. [Dapr app-token authentication](https://docs.dapr.io/operations/security/app-api-token/), [Dapr pub/sub responses](https://docs.dapr.io/reference/api/pubsub_api/)

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/deferred-work.md` - review-owned follow-up record
- `_bmad-output/initiative-memories/prd-memories/prd-memories.md` - published intake or operator contract
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-route-pubsub-tenant-from-authenticated-channel-plan.md` - story scope, evidence and implementation record
- `docs/dev/eventstore-integration.md` - published intake or operator contract
- `docs/dev/telemetry.md` - published intake or operator contract
- `docs/operations/deployment-configuration.md` - published intake or operator contract
- `docs/operations/route-surface.md` - published intake or operator contract
- `src/Hexalith.Memories.AppHost/Program.cs` - isolated broker and sidecar enrollment fixture
- `src/Hexalith.Memories.AppHost/TrustedInternalAdmissionFixture.cs` - isolated broker and sidecar enrollment fixture
- `src/Hexalith.Memories.EventStore/CloudEventEnvelopeCaptureMiddleware.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/CloudEventEnvelopeParser.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/CloudEventRequestNormalizer.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/EventIngestionController.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/EventIngestionOutcome.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/EventIngestionService.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/EventStoreIntegrationLog.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/IPubSubDeliveryAdmission.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/ITenantEventRouter.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/NormalizedCloudEventEnvelope.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/PubSubDeliveryAdmissionResult.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/TenantEventRouter.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.EventStore/TenantEventRoutingOptions.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreSubscriptionStartup.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubTransportBinding.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.Server/EventStoreIntegration/ServerEventStoreIntegrationExtensions.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.Server/Program.cs` - callback authentication, declarations and EventStore admission
- `src/Hexalith.Memories.ServiceDefaults/Security/DaprApplicationTokenMiddleware.cs` - callback authentication, declarations and EventStore admission
- `tests/Hexalith.Memories.EventStore.Tests/DaprAggregateCaseMappingStoreTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.EventStore.Tests/EventIngestionServiceTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.EventStore.Tests/TenantEventRouterTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Integration.NightlyTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.Nightly.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Integration.NightlyTests/Restore/BackupRestoreFidelityIntegrationTests.Nightly.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprCaseCreationLeaseTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/ReferencedSourceProducerIntegrationTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.Shared.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/Authentication/DaprApplicationTokenMiddlewareTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/Deployment/DeploymentConfigurationContractTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/Deployment/RouteSurfaceContractTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CrossModuleEventIntakeE2ETests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/DocumentationCompletenessTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventIngestionOutcomeTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreSubscriptionStartupTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreWebAppFactory.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/MiddlewareOrderTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/PubSubDeliveryAdmissionTests.cs` - scoped admission, compatibility or persisted-state evidence
- `tests/tooling/production_deployment_evidence/test_validate_pubsub_channel.py` - scoped admission, compatibility or persisted-state evidence
- `tools/validate_pubsub_channel.py` - operator preflight

## Verification

In a `run-with-temp` checkout of the exact baseline with its root pins, capture native discovery before and after each governed implementation phase. Build each affected test project with `dotnet build "tests/$project/$project.csproj" -c Debug -m:1` and discover with `DiffEngine_Disabled=true dotnet exec "tests/$project/bin/Debug/net11.0/$project.dll" -list full -noLogo`. Record `Test method:` counts per project. Run the ingress, router, admission, subscription, documentation and route contract classes with native `-class` filters. Run the scoped integration classes with `env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled`, using the fixture's private tokens. Run `python3 -m unittest discover -s tests/tooling/production_deployment_evidence -p 'test_*.py'` for manifest preflight. Compare persisted end state for both tenants.

Verify the Server's explicit `HexalithUsePublishedSdkForHostedTests` profile against matching candidate packages in a disposable local feed if the admission boundary crosses an assembly API. Retain the published-package profile and its version floor. `bash TestResults/story-34.10/verify-published-candidate.sh` built the final Server Release profile against the four signed candidate packages with zero warnings and zero errors. The isolated SDK trusted only the additional disposable signing and timestamping identities. See `TestResults/story-34.10/final-published-server-signed.log`. The unmodified baseline already fails against the profile's published 4.1.5 default cohort. Its exact build command and errors are recorded in the deferred register.

## Cross-Tenant Negative Evidence

**Surfaces:** Dapr publishing and subscription, authoritative grant and lifecycle reads, case mapping, dedup reservations, workflow starts and curated Redis writes.

**Tests:** `PubSubDeliveryAdmissionTests.BothDeliveryBranchesRefuseWithoutTenantEffects`, `EventIngestionPipelineIntegrationTests.BrokerRefusesForeignDeclarationBeforeAnyTenantEffectAndOnlyAdmitsTheChannelTenant`, `EventIngestionServiceTests.RefusalPrecedesRoutingDedupDispatchAndTenantTelemetry`.

**Command:** After the per-project build in Verification, run `env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled UseHexalithProjectReferences=true DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -noLogo -class Hexalith.Memories.IntegrationTests.EventStoreIntegration.EventIngestionPipelineIntegrationTests`. For hosted and service coverage, run the respective project test assemblies with native `-class "*PubSubDeliveryAdmissionTests"` and `-class "*EventIngestionServiceTests"`.

**Result:** The scoped Dapr test observed sanitized outer and curated-payload declaration denials. Both tenants' persisted data snapshots and the durable workflow inventory were identical before the separate admitted delivery. Its dedicated Redis broker denied writes under the read-only observer credential. Only the enrolled tenant received the ordinary case, workflow and persisted searchable unit. The admitted curated event wrote its index entry only to that same tenant. Hosted refusal cases covered both event branches, zero downstream calls and redacted responses and logs. See `TestResults/story-34.10/synced-final-nightly.log` and `TestResults/story-34.10/review-independent-server-focused.log`.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Use |
| --- | --- | --- |
| September Epic 34 reservation and archived story container | `anti-template` | Problem inventory only |
| October Story 34.10 definition and Story 9.1 subscription | `historical-reference-only` | Approved scope, decision history and existing entry point |
| Stories 34.8 operator artifact and 34.9 workload admission | `current-narrow-pattern` | Reuse the exact tuple lookup and shared committed-state gate verified on the fetched revision |

### Slice Proof

One observable outcome: the subscribed channel determines the only candidate tenant and the ordinary workload gate runs before effects. The manifest preflight, callback wiring and negative tests all prove this boundary.

### Epic AC Verification

Verified 2026-12-16 against `8200767863b7aa853f4929a12f040d56d26f2428`. Commands use that revision via `origin/main` as fetched for this draft. Corrections below supersede the corresponding October evidence anchors. Carry the corrected deployment and compatibility text into the same change's PRD and operator docs.

| Inherited claim | Class | Rerunnable evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “TenantEventRoutingOptions currently declares SourceToTenantMap” and “Routing is bound from ordinary configuration” | Existence | `git grep -n -E 'SourceToTenantMap|\.Bind\(routing\)' origin/main -- src/Hexalith.Memories.EventStore` | Case-insensitive dictionary, longest-prefix selection and ordinary configuration binding | `confirmed` |
| “The router selects the tenant from envelope source” | Behavior / location | `git grep -n 'MatchRoute(envelope.Source' origin/main -- src/Hexalith.Memories.EventStore/TenantEventRouter.cs` | `MatchRoute`, replacing the older `MatchTenant` anchor | `confirmed` |
| “Shipped configuration routes no source” | Existence | `git grep -n SourceToTenantMap origin/main -- 'src/Hexalith.Memories.Server/appsettings.*.json'` and `git -C "references/$m" grep -n SourceToTenantMap "$(git rev-parse "origin/main:references/$m")" -- src deploy` for `m=Hexalith.Tenants` and `m=Hexalith.Platform` | Both Server environment maps are empty. The pinned Tenants and Platform local profiles have entries and require migration. | `corrected` |
| “The delivery channel requires the sidecar app token” | Behavior | `git grep -n -E 'DaprApplicationTokenMiddleware|_requiresApplicationToken|RequiresDaprTokens' origin/main -- src/Hexalith.Memories.{Server,ServiceDefaults}` | Production and Qualification require tokens. Default Development can pass without an app token. | `corrected` |
| “Only eventstore may publish to memories-events, and only memories may subscribe” / “One topic is configured for Memories” | Scope / count | `git grep -n -E 'protectedTopics|publishingScopes|subscriptionScopes|memories-events' origin/main -- deploy/dapr/components/pubsub.yaml deploy/kubernetes/base/dapr/pubsub.yaml deploy/kubernetes/base/server-deployment.yaml src/Hexalith.Memories.AppHost` | Both committed component manifests enforce the singleton. The generated default fixture component is unscoped. Dapr requires explicit scope when a topic is protected. [Dapr topic scoping](https://docs.dapr.io/developing-applications/building-blocks/pubsub/pubsub-scopes/) | `confirmed` |
| “Hexalith.EventStore publishes per-tenant topics unless a domain override applies” | Behavior | `git -C references/Hexalith.EventStore grep -n -E 'TopicOverrides|\.events' d66002db98ba5147decff3c10739f293bd16a240 -- '*EventPublisherOptions.cs' '*AggregateIdentity.cs'` | Tenant/domain topic for ordinary tenants, domain-only for `system`, domain override takes precedence | `confirmed` |
| AD-5 “Channel-identity tuple lookups are exact and ordinal” and rejects unknown channels and mismatched declarations | Design | `git grep -n -F 'Channel-identity tuple lookups are exact and ordinal' origin/main -- '*architecture-memories-2026-09-09.md'` | Adopted rule expressly rejects source-based authority | `confirmed` |
| “prd.md line 265 describes source-prefix routing” / “Operational docs describe source-prefix routing” | Location | `git grep -n -i -E 'Implementation gap, recorded 2026-10-08|SourceToTenantMap|source-prefix' origin/main -- '*prd-memories.md' docs/dev/eventstore-integration.md docs/dev/telemetry.md docs/operations/deployment-configuration.md` | The PRD describes channel-based intent with the implementation-gap note at line 276. All three docs still carry legacy prose. | `corrected` |
| Story 34.9 supplies the ordinary admission checks | Existence / behavior | `git merge-base --is-ancestor 9507bb506d52086aa24395f90411b727193ff1a0 origin/main` and `git show origin/main:src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs` | Merge is an ancestor. Gate requires exact app identity, committed `Active` state and an ordinal grant. Startup follow-up is included at the fetched tip. | `confirmed` |

### Remediation Runtime Checklist

The admission gate changes which events reach Dapr workflow dispatch and dedup. Exercise live dispatch through the existing registered workflow, and prove that denial reaches neither scheduling nor case lease/reservation storage. Preserve the existing dedup and lease ownership semantics and run their admitted-delivery regressions. File reconciliation uses the ledger.

### Development Verification

- All four discovery projects built. The EventStore assembly passed 249 cases and the focused Server selection passed 280. The production deployment evidence Python suite passed 100 tests.
- The scoped Dapr 1.19.3 and EventStore topology preserved the foreign tenant across ordinary and curated rejection and acceptance. The nightly intake and restore classes passed five methods on the first run. The two remaining methods passed after correcting the admitted-tenant observation assertion and enrolling the restore fixture's memory-unit command domain. The restore replay proof retained the original workflow and compared the neighboring tenant's hashes, vectors, graph and index inventory.
- The Server Release build passed with `HexalithUsePublishedSdkForHostedTests=true` against signed candidate packages in a disposable local feed. The version floor and signature and audit checks stayed enabled.
- The scoped broker observed Dapr retries for the existing application-specific `accepted` and `duplicate` response statuses. The bounded retry and durable duplicate behavior remained observable. Changes to accepted-delivery idempotency belong to the separate deduplication stories.
- Operator enrollment of built-in deployments and migration of the pinned downstream local profiles require their owners' effective broker and receiver settings. This development phase used only the isolated topology.

## File List

- `_bmad-output/initiative-memories/deferred-work.md` (modified)
- `_bmad-output/initiative-memories/prd-memories/prd-memories.md` (modified)
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-route-pubsub-tenant-from-authenticated-channel-plan.md` (added)
- `docs/dev/eventstore-integration.md` (modified)
- `docs/dev/telemetry.md` (modified)
- `docs/operations/deployment-configuration.md` (modified)
- `docs/operations/route-surface.md` (modified)
- `src/Hexalith.Memories.AppHost/Program.cs` (modified)
- `src/Hexalith.Memories.AppHost/TrustedInternalAdmissionFixture.cs` (modified)
- `src/Hexalith.Memories.EventStore/CloudEventEnvelopeCaptureMiddleware.cs` (modified)
- `src/Hexalith.Memories.EventStore/CloudEventEnvelopeParser.cs` (modified)
- `src/Hexalith.Memories.EventStore/CloudEventRequestNormalizer.cs` (modified)
- `src/Hexalith.Memories.EventStore/EventIngestionController.cs` (modified)
- `src/Hexalith.Memories.EventStore/EventIngestionOutcome.cs` (modified)
- `src/Hexalith.Memories.EventStore/EventIngestionService.cs` (modified)
- `src/Hexalith.Memories.EventStore/EventStoreIntegrationLog.cs` (modified)
- `src/Hexalith.Memories.EventStore/IPubSubDeliveryAdmission.cs` (added)
- `src/Hexalith.Memories.EventStore/ITenantEventRouter.cs` (modified)
- `src/Hexalith.Memories.EventStore/NormalizedCloudEventEnvelope.cs` (added)
- `src/Hexalith.Memories.EventStore/PubSubDeliveryAdmissionResult.cs` (added)
- `src/Hexalith.Memories.EventStore/TenantEventRouter.cs` (modified)
- `src/Hexalith.Memories.EventStore/TenantEventRoutingOptions.cs` (modified)
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs` (modified)
- `src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreSubscriptionStartup.cs` (modified)
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubDeliveryAdmission.cs` (added)
- `src/Hexalith.Memories.Server/EventStoreIntegration/PubSubTransportBinding.cs` (added)
- `src/Hexalith.Memories.Server/EventStoreIntegration/ServerEventStoreIntegrationExtensions.cs` (modified)
- `src/Hexalith.Memories.Server/Program.cs` (modified)
- `src/Hexalith.Memories.ServiceDefaults/Security/DaprApplicationTokenMiddleware.cs` (modified)
- `tests/Hexalith.Memories.EventStore.Tests/DaprAggregateCaseMappingStoreTests.cs` (modified)
- `tests/Hexalith.Memories.EventStore.Tests/EventIngestionServiceTests.cs` (modified)
- `tests/Hexalith.Memories.EventStore.Tests/TenantEventRouterTests.cs` (modified)
- `tests/Hexalith.Memories.Integration.NightlyTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.Nightly.cs` (modified)
- `tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj` (modified)
- `tests/Hexalith.Memories.Integration.NightlyTests/Restore/BackupRestoreFidelityIntegrationTests.Nightly.cs` (modified)
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprCaseCreationLeaseTests.cs` (modified)
- `tests/Hexalith.Memories.IntegrationTests/EventStoreIntegration/EventIngestionPipelineIntegrationTests.cs` (modified)
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs` (modified)
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` (modified)
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/ReferencedSourceProducerIntegrationTests.cs` (modified)
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.Shared.cs` (modified)
- `tests/Hexalith.Memories.IntegrationTests/Restore/BackupRestoreFidelityIntegrationTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/Authentication/DaprApplicationTokenMiddlewareTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/Deployment/DeploymentConfigurationContractTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/Deployment/RouteSurfaceContractTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CrossModuleEventIntakeE2ETests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/DocumentationCompletenessTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventIngestionOutcomeTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreSubscriptionStartupTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreWebAppFactory.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/MiddlewareOrderTests.cs` (modified)
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/PubSubDeliveryAdmissionTests.cs` (added)
- `tests/tooling/production_deployment_evidence/test_validate_pubsub_channel.py` (added)
- `tools/validate_pubsub_channel.py` (added)

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| --- | --- | --- | --- | --- |
| 2026-12-16 | create-story | Drafted the canonical v7 plan for ticket 34.10. Status `draft`, approval pending. | Phase delta +0 and cumulative +0 in test sources. Discovery deferred to the approved development phase because this checkpoint changed only the plan. Use the per-project native discovery command in Verification before editing product code. | Matched 1/1 against `8200767863b7aa853f4929a12f040d56d26f2428` using `git diff --name-status --no-renames -z origin/main --` and `git ls-files --others --exclude-standard -z`. The pre-existing local commit `178a029d18f3b083b35f82cf59f1a4b64c0afe40` owns ten unrelated root gitlink changes outside the story scope. |
| 2026-12-16 | dev-story | Implemented startup enrollment, scoped publisher and callback authentication, committed workload admission, declaration consistency, and operator preflight. Preserved the case, workflow and dedup paths for admitted events. Migrated the scoped test publishers and updated the PRD and operator contracts. | Named native xUnit `Test method:` counts using `DiffEngine_Disabled=true dotnet exec "tests/$project/bin/Debug/net11.0/$project.dll" -list full -noLogo`. EventStore.Tests 198 → 197, phase and cumulative −1 (3 added and 4 obsolete router status methods removed). Server.Tests 2880 → 2883, phase and cumulative +3. IntegrationTests 575 → 576, phase and cumulative +1. Integration.NightlyTests 51 → 52, phase and cumulative +1. The nightly direct-callback test retains its discovery unit and now exercises the scoped publisher. Baseline and development discovery logs are under `TestResults/story-34.10/`. Python production deployment evidence `python3 -m unittest discover -s tests/tooling/production_deployment_evidence -p 'test_*.py'` ran 92 → 100 test cases, phase and cumulative +8, comparing the pinned baseline snapshot and the developed tree. | Matched 53/53 against `8200767863b7aa853f4929a12f040d56d26f2428` using `git diff --name-status --no-renames -z 8200767863b7aa853f4929a12f040d56d26f2428 --` and `git ls-files --others --exclude-standard -z`. No exclusions. |
| 2026-12-16 | code-review | Quick review added curated tenant consistency, stronger channel preflight and durable denial proof with a separate ACL broker. Verified the synchronized source, documented legacy retry and package-cohort follow-ups, and corrected the route documentation. | Compared `DiffEngine_Disabled=true dotnet exec "tests/$project/bin/Debug/net11.0/$project.dll" -list full -noLogo` in the same four C# projects. EventStore.Tests 197 → 197, phase +0 cumulative −1. Server.Tests 2883 → 2883, phase +0 cumulative +3. IntegrationTests 576 → 576, phase +0 cumulative +1. Integration.NightlyTests 52 → 52, phase +0 cumulative +1. Python `python3 -m unittest discover -s tests/tooling/production_deployment_evidence -p 'test_*.py'` ran 100 → 105 cases, phase +5 cumulative +13. Focused runs passed 249 EventStore and 151 Server cases. `bash TestResults/story-34.10/verify-final-nightly.sh` passed seven live cases with no skips. Signed matching published packages built the Release host. | Matched 54/54 against `8200767863b7aa853f4929a12f040d56d26f2428` using `git diff --name-status --no-renames -z 8200767863b7aa853f4929a12f040d56d26f2428 --` and `git ls-files --others --exclude-standard -z`, including the deferred-work register. No exclusions. |
