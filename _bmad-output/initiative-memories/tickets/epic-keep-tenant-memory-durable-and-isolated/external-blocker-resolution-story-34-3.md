---
title: "Story 34.3 — External blocker resolution plan"
status: final
approval: approved
approved_by: Administrator
approved_on: "2026-12-20"
created: "2026-12-20"
updated: "2026-12-20"
sources:
  - ../../sprint-change-proposal-2026-12-20-story-34-3.md
  - decision-record-story-34-3-closure.md
  - tickets/story-fence-projection-writes-by-revision-tuple-plan.md
  - tickets/tickets.toml
  - epic-keep-tenant-memory-durable-and-isolated.md
  - ../../architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
  - ../../../../Directory.Packages.props
  - ../../../../Directory.Build.props
  - ../../../../Directory.Build.targets
  - ../../../../CONTRIBUTING.md
  - ../../../../module/hexalith.module-manifest.v2.json
  - ../../../../docs/operations/route-surface.md
  - ../../../../TestResults/story-34.3/bounded-DJmLOwfb/
  - ../../../../TestResults/story-34.3/catalog/
  - ../../../../TestResults/native-ingestion-resume/
  - https://github.com/Hexalith/Hexalith.EventStore/tree/713f7c77071133f39b4246d3fc15b7ec63d9880f
  - https://github.com/Hexalith/Hexalith.Platform/tree/b146c01df52685fff0dd291982a5de13f37b4c23
---

# Story 34.3 — External blocker resolution plan

**Approved by the Administrator · 20 December 2026 · Story `in-progress` · A–D and all 33 checkpoints blocked**

**Recommendation.** Reuse the published EventStore reader and recovery implementation. Request the missing hosted invocation rule and configuration inputs from their module owners, then have Platform Operations qualify one pinned composition. The checked hosted graph permits Memories to submit bound commands but denies the required stream-read POST. Updating just the two Memories gitlinks would leave that denial in place.

The [approved Option B contract][proposal], D1–D8, [six approved decisions][adr], [frozen intent and AC1–3][intent] and [dated checkpoint ledger][ledger] govern. This plan requests no new architecture, waiver, checkpoint transfer or status change. The prompts below are ready for separate authorization. None has been sent or executed.

## Decision and execution order

| Order | Accountable lead | Deliverable and dependency | Administrator action |
| --- | --- | --- | --- |
| 1 | Platform Operations with EventStore and Memories hosting | Identify the supported deployment, its owner manifests, graph, identity provider, artifact revisions and digests. If an already qualified equivalent exists, demonstrate every missing binding below before commissioning changes. | Resolution scope approved. Designate the qualification environment and accepting owners. |
| 2 | EventStore gateway and Memories hosting, independently | Supply only the missing receiver rule and host inputs for the chosen composition. Preserve current native protocol and command behavior. | Authorize owner work separately, including any module declaration or hosting changes. |
| 2 in parallel | Memories CLI, authentication, fixtures, test tooling, keys, admission and lifecycle owners | Resolve both 401s, restore surface evidence, settle 34.7 and 34.9 and record four handoff responses. These can start independently of the hosted graph. | Confirm the owner assignments and required story dispositions below. |
| 3 | Platform Operations, then Memories dependency owner | Propose one immutable set of owner revisions and the exact Memories candidate. After approval, adopt those inputs, render the deployment and demonstrate readiness with authenticated routing. | Approve the actual revisions, graph and environment before any pin change or qualification run. Keep Builds policy with Hexalith.CiCd. |
| 4 | Memories verification with Platform Operations and EventStore | Once external inputs are ready and the candidate is fixed, perform the bounded evidence pass including the checkpoint 4 matrix. Report any remaining gap once with owner and retest. | Authorize verification separately. Only after the evidence is ready, authorize one independent review and decide closure. |

**Administrator approval covers the resolution plan and proposed owner routing only.** Implementation, dependency changes, checkpoint transfers, verification, review and closure require separate authorization. The sequence remains **external blocker resolution → bounded evidence verification → one independent review → Administrator closure**.

## Revisions and evidence boundary

| Component | Confirmed state on 20 December | Minimum resolution |
| --- | --- | --- |
| Memories | Baseline `d7cf9a772db6fae8956868d772f46a4eed051cac`. [Confirmation][confirmation] used `6ddef1e46ad2e7b260f3f43603598fcb28859b2f` plus working changes. All 202 content hashes still match `bounded-DJmLOwfb/final.json` (SHA-256 `fe6f7574d56b34b3b9232e3f4ab5e0bcbb343d703da60bc14551b7f39b0ac332`). | **Missing evidence · blocks.** At [`cb6060b6`][program] plus working changes there are 203 cumulative paths under `src`, `tests`, `docs` and `tools`. The extra `src/Hexalith.Memories.Server/Program.cs` changes development catalog receiver discovery. Include it in the next freeze, discovery, host checks and path reconciliation. [Push CI on that commit][mci] failed with 38 tests, exit 2. That run excludes the working changes and is separate from the confirmation TRX. |
| Memories dependency selection | `git ls-tree HEAD references/` in Memories records EventStore `2a92ab873a0027247320ec2070e5d2be1b3450d9`, Platform `78ac9f1a3b7b5f1a476ebda0684ce39160fad1fd` and Builds `27a6f6b1123fdc961388b149a0145ffa406a9f97` (v6.22.4). The observed working checkouts `a2bf800cf` and `7205c58d` differ from the first two. | **Available but unpinned · blocks.** Keep the recorded pins as evidence. The [package catalog][packages] selects EventStore 7.4.0, above the 5.6.0 floor. Release packages, the AppHost gateway project, and the Platform deployment have separate provenance. The [local probe][probe] clones HEAD gitlinks. It cannot certify a working submodule or deployed image. |
| EventStore | [`5e2e47f3baa8db1756550c7c3c93bd289471793c`][catalog] resolves in the standalone owner checkout, outside the 7.4.0 ancestry. The Memories reference lookup failed historically. [`13dead56b295b2b04395fdd0751c71c19d161e3b`][retry] has the same stable patch ID `c6ff9356697c7dc02ff2b4e26be7f92a033ef596` and reader SHA-256 `0b6f0ebe8555695e68f5045c9dab335f5ab347c99166a9a346761eee4d25090f`. | **Already resolved upstream.** The fix is absent from `2a92ab87` and v7.2.0, present in v7.3.0 (`1885c4e842523c390e8601175673470e316ffc6f`) and [v7.4.0][es] (`713f7c77071133f39b4246d3fc15b7ec63d9880f`). Prefer 7.4.0 as the existing implementation baseline. All eight cached EventStore 7.4.0 archives matched Platform’s owner lock by SHA-512. [Owner CI][eci] passed. Deployed gateway and hosted manifest proof remain open. |
| Platform | [`bc330998126d606a33fc94f9d2941ff2bc3a47a1`][bootstrap] adds local enrollment. [`13a2e41f96b3c6f400eb741b8b83d4ccfbff7ab8`][notes] records planning and evidence only. Both predate the [command-route validation and tests at `c8e40c5e5782440378dd3ddbb6c11702e5e8c560`][refinement]. All three are absent from `78ac9f1a` and contained in v2.26.0 (`fa4daf9260dec90721a64889d56fa4e27bee9a60`). | **Available but unpinned · blocks.** v2.26.0 still selects EventStore `946688d8e2aa177e9117d54c9eef52fb5dbe836a` (7.2.0). Use [`b146c01df52685fff0dd291982a5de13f37b4c23`][platform] as the inspected integration baseline. Its [source lock][tuple] selects EventStore 7.4.0 and Memories `5d20a3da95d2789840f4f4578e702fcc5816c492`. [Owner packages][lock] include Memories 4.2.0. [Builds tooling][tool] is 6.22.2 (Builds gitlink `13b0e048675ee8e3aa2a97eaa9e322d87bad680c`). It lacks the confirmed Memories snapshot. [Tuple preflight][pci] was in progress at inspection. |

**No complete deployable revision was established.** GitHub confirmed the owner commits. The EventStore manifest at 7.4.0 and the Memories manifest at the inspected HEAD match Platform’s imported Git blobs byte for byte (SHA-256 prefixes `3ab802e96e18` and `56f6dc8134d3`). The manifests alone cannot prove which code or settings run. The owners must identify the exact successor commits or a demonstrated equivalent, package hashes, gateway, Server and DomainService image digests, graph and configuration versions, Dapr version, and deployment receipt. No floating branch, historical overlay or unapproved Builds change qualifies.

## EventStore and Platform owner requests

### EventStore native readback and catalog recovery

**Hexalith.EventStore · client, gateway and routing owners · already resolved upstream.** Neither reader needs a new implementation. Consumption and proof on the chosen pins block checkpoint 4. No separate architecture decision is needed.

- [`AuthoritativeEventStreamReader`][reader] and [`StreamsController`][streams] support native readback at both the Memories pin and 7.4.0. The command receipt supplies no accepted sequence. The [tenant reader][tenant] and [unit and case reader][unit] require matching identity, a non-erased native prefix from retained floor 1, contiguous events, consistent proof and digest through a stable head. The accepted event must match the operation, actor, scope and intent. A later event cannot supply its sequence. Require positive, malformed, missing, changed-head, erased, wrong-scope, deleted and later-event cases with zero dispatch on inconclusive or refused proof.
- The [catalog state reader][state] retries only HTTP 500 with a bounded 1–4,096 byte Dapr `ERR_STATE_GET` envelope. Permit one more strong GET of the same cell with the same credential, linked cancellation and one extra second. Require 200, usable ETag, valid state and current activation binding. Refuse a repeated error, absent recovery result, invalid ETag, malformed data or timeout. No stale fallback, generic retry, CAS or command replay. [Historical fault evidence][catalog] shows 500 → 200 in 175.5 ms. It does not attribute the two earlier unattributed failures. Keep this fault distinct from withholding the accepted stream after commit.

**Missing capability · hosted receiver declaration · blocks.** The [gateway manifest][manifest] gives `tenants` the stream-read POST and `memories` only the bound-command POST. The gap persists at inspected EventStore main `cb6cbff5d500877441a0c81dfa14101547162496`. The Administrator must authorize the owner declaration change if this hosted path is selected.

> **Implementation prompt for Hexalith.EventStore — gateway owner.** Support Memories 34.3 on the hosted declaration path. Start with the behavior of 7.4.0 at `713f7c77071133f39b4246d3fc15b7ec63d9880f` including `13dead56b`. In `module/hexalith.module-manifest.v2.json` add exactly caller `memories`, path `/api/v1/streams/read/workload`, verbs `["POST"]` to gateway `invocationRules`. Preserve the existing bound-command POST, default denial and other callers. Expose the necessary gateway public key and command/read domain configuration through the supported owner input contract if absent. Keep the existing authenticated workload policy, tenant binding and signed full native proofs. Grant no scan, public read, wildcard or auxiliary workload permission. Prove the emitted rule and wrong caller, verb, domain, tenant, key and proof-purpose refusals. Run the existing `StreamsControllerTests`, `AuthoritativeEventStreamReaderTests` and `CatalogBackendHttpTests` including bounded recovery, cancellation and repeated failure. Return the accepted source SHA, manifest hash, compatible package and image identities and test receipts to Platform. Reuse an equivalent existing delivery if demonstrated. Do not edit Platform or Memories.

### Platform enrollment and production configuration

**Hexalith.Platform Operations · local enrollment available but unpinned · hosted binding missing · blocks.** The [owner plan][pplan] reports 32/32 Release enrollment cases. [Bootstrap][binding] adds a local ACL, validates all three command domains and injects run-specific keys. The [local realm][realm] grants `eventstore:stream-read`. The [hosted graph][graph] and separate [operator graph][operator] still allow `memories` only `POST /api/v1/commands/bound/workload` at `eventstore`. The hosted domain receiver already grants `eventstore` access to `/process`. The [chart][helm] requires declared inputs, rejects unknown configuration keys and binds token references. Both JWT Authority and SigningKey appear as inputs. Neither the gateway proof configuration nor the Server private-key inputs are represented there. Verify the effective authentication mode after rendering. A local realm or ad hoc values file cannot establish enrollment.

**Hexalith.Memories hosting · configuration issue and missing evidence · blocks 4g and 4.** [Production registration][host] selects the real command store, tenant reader, and a distinct case/unit proof source. The [module manifest][mm] and [standalone Server deployment][deployment] do not deliver this proof pair. The [module Dapr policy][policy] covers inbound MCP calls to Server. Gateway permission belongs on the receiver. The Administrator should authorize only the required scoped host inputs and the render path for the selected deployment.

> **Implementation prompt for Hexalith.Memories — hosting and deployment owner.** For the 34.3 Server workload `memories`, provide a supported, Server-only secret binding for `Authentication:BoundStreamRead:PrivateKey` and `EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64` matching the same gateway SPKI registration. Use the existing secret delivery path. If Platform consumes module declarations, publish those required inputs and the workload issuer and gateway settings through `module/hexalith.module-manifest.v2.json` with appropriate scope. Prevent propagation to DomainService, telemetry or clock. Verify real registration with `Memories:Testing:UseInMemoryCommandStore=false`, exact tenant versus case/unit proof scope, consistent Dapr routing, audience, defaults and explicit overrides. Follow [B3-F35][f35]. Fail startup on malformed or sub-2048-bit configured keys. For an absent key require one startup warning and fail closed at read time. Prove absent, invalid and mismatched configuration cannot dispatch. Return the revision, input mapping, manifest hash and positive and negative host evidence. Leave ingestion, projection rules and all pins unchanged.

> **Implementation prompt for Hexalith.Platform — Operations and composition owners.** Base the 34.3 qualification on `b146c01df52685fff0dd291982a5de13f37b4c23` or an approved successor containing `c8e40c5e` and the EventStore `13dead56b` equivalent. Intake the approved EventStore and Memories manifests and exact candidate artifacts. Follow the [hosted qualification instructions][helmguide] to project, lock, render and qualify the hosted graph or substantiate an equivalent supported composition. Preserve historical graphs and unrelated workloads. Do not patch a generated ACL or import local credentials. Deliver the following configuration and return the immutable deployment record, redacted effective bindings, owner pin validation, `PlatformMemoriesBoundStreamReadTests`, realm, gateway transport, graph parity and live allow/deny receipts.
>
> 1. Configure production JWT authentication with HTTPS Authority, issuer, audience, allowed asymmetric algorithms and HTTPS metadata. Leave `Authentication:JwtBearer:SigningKey` unset in Production. Resolve the chart’s requirement for both inputs through the approved binding contract. Verify workload token issuance and validation separately. Bind `Authentication:WorkloadIssuer:Workload=memories`, the gateway audience `eventstore`, `Authentication:DaprInternal:Audience`, permitted callers and `eventstore:command-submit` and `eventstore:stream-read`. Preserve the established command status contract. Do not enroll Memories in unrelated `BoundOperations`.
> 2. Supply Server `Authentication:BoundStreamRead:PrivateKey` and `EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64` from one workload-specific PKCS#8 key matching gateway `Authentication:BoundStreamRead:PublicKeys:memories`. Preserve `Authentication:BoundCommand:AllowedDomains:memories`. Set `Authentication:BoundStreamRead:AllowedDomains:memories` to exactly `memories-cases,memories-memory-units,memories-tenants`. Omit `Authentication:BoundStreamRead:MetadataOnlyCallers:memories` entirely. Validate all three full reads and bound commands. Reject missing or foreign proof, wrong purpose, audience, tenant, domain or caller before execution.
> 3. Align `EventStore:Gateway:AppId`, `EventStore:CommandGateway:AppId` and `EventStore:CommandGateway:Audience` with `eventstore`. Use the Server’s own Dapr HTTP origin for both clients. Check `EventStore:CommandGateway:BaseAddress` against the effective `DAPR_HTTP_ENDPOINT` or local `DAPR_HTTP_PORT`. Bind scoped `DAPR_API_TOKEN` and `APP_API_TOKEN`, matching sidecar secrets, namespace and trust domain. Permit caller `memories` to POST `/api/v1/commands/bound/workload` and `/api/v1/streams/read/workload` at the gateway and route v1 commands for all three domains to `memories-domain-service` via authenticated `POST /process`. Demonstrate authenticated POSTs to `/api/v1/ingest` and `/api/v1/ingest/url` and both paths with `/resume/{memoryUnitId}/{operationId}` appended through the intended ingress. Keep the gateway’s internal operations private. Return the next owner and precise failure if any of these cannot be rendered or exercised.

**Conditional configuration issue · EventStore gateway with Memories ingestion.** [Memories command reconciliation][commands] can request `GET /api/v1/commands/status/workload/{tenant}/{messageId}` on an uncertain submit. The hosted caller policy shows no such GET. Demonstrate the existing same-token and uncertain-acceptance behavior. If a necessary lookup is denied, return the trace to the gateway owner for a separately scoped decision. This blocks only if the existing acceptance contract fails. No new GET grant is requested. A status response cannot supply native proof.

## Production qualification and checkpoint 4

**Standalone startup · configuration issue · Memories AppHost owner with EventStore hosting.** In `TestResults/story-34.3/bounded-DJmLOwfb/`, `host-enabled-start.log` records rejection of enabled mode without both Dapr tokens. With the mode unset, `host-normal.log` shows healthy Memories and EventStore exit 134. `gateway18-errors.log` identifies [JWT options validation][jwt]. The exception means both or neither Authority and SigningKey were effective. It does not distinguish them. The historical DW-728 skipped health test supplies no current diagnosis.

[AppHost][apphost] creates the gateway project and scopes Dapr tokens. JWT propagation for Server does not establish gateway JWT configuration. The ordinary path also omits the fixture’s DomainService. **Minimum action** is to capture configuration presence by resource, provide both scoped tokens and exactly one valid gateway JWT mode for that environment, and observe gateway readiness separately. Preserve the negative startup controls. A standalone fix alone earns no credit. **Production readiness blocks closure.** The standalone fixture is diagnostic and has no separate approval gate. If its repair is needed, authorize only that host work. Never substitute disabling enforcement.

| Earlier evidence | What it establishes | What remains for the selected composition |
| --- | --- | --- |
| [December 18 Platform probes][catalog] | Real HTTP authentication, signed reads, controlled catalog fault recovery, a lost acknowledgement and graceful replacement. | Development JWTs, seeded projections and indexes, local content and embeddings, modified disposable sources and older pins limit portability. Show real provisioning, routes, dependencies and disposition of identity or routing warnings. |
| [December 20 local confirmations][confirmation] | `standard-8Pl0bXXX` and `interrupt-xwr015Ic` each passed 1/1. File and URL each had eight blocked reads. Restored counts were 12/13 and 16/12 respectively. Each retained one acceptance, one dispatch and one start at (1,1,1). | The [trusted fixture][fixture] supplies its own signer, ACLs, proof keys and `memories-admission-domain`. The [probe][probe] injects faults in disposable Debug sources. The [test][scenario] replaces the worker after dispatch. The interruption is a timeout before quota confirmation. No abrupt death at that instruction was demonstrated. |

### Minimum evidence to reopen checkpoint 4

**4. V1 resume and `TenantWorkQuotaActor` scheduling lease**

**Missing evidence · Platform Operations and EventStore with Memories ingestion · blocks.** Request one correlated bundle on the approved pins. Reopen for assessment only after all of the following hold. No automatic credit for 4a–4i, 1c, 1d, 1g or 1h.

1. **Identify the run.** Supply candidate hash and delta, ten root gitlinks, resolved packages and image digests, graph, identity and Dapr configuration references, exact commands, mode, time, replica IDs, fault locations and fresh receipt directory. Verify gateway, Server, DomainService, tenant actor, workflow workers, stores and index readiness. Use the actual authenticated HTTP pipeline, real command store, valid provisioned tenants and cases, working content and embeddings. Record no secret values.
2. **Exercise four cases.** File and URL, each standard and interrupted. Submit `POST /api/v1/ingest` or `/api/v1/ingest/url`. Resume through the corresponding `/api/v1/ingest/resume/{memoryUnitId}/{operationId}` or `/api/v1/ingest/url/resume/{memoryUnitId}/{operationId}`. Keep [tokenless freshness, same-token retry, file preflight and separate uncertain acceptance][routes]. Record the initial committed operation and event, with a later-event control.
3. **Withhold native readback after confirmed commit.** Submit and authorized resume return `503 INGESTION_SCHEDULING_PENDING_RECOVERY`, `X-Memories-Memory-Unit-Id`, `X-Memories-Operation-Id`, `Retry-After: 5` and scoped guidance. Prove zero starts and zero dispatch attempts. Preserve pending work through replacement before dispatch. Separately show bounded catalog recovery and terminal refusal on a second failure.
4. **Restore and compete.** Revalidate one issuer/subject, current grant and Active tenant, live native case and unit, exact original intent, file bytes or verified reference and URL policy. Race resumes across workers, lose the dispatch reply, inject the confirmation timeout in the interruption variant and replace the worker. Pending stays retryable until proved. Repeated `202` must carry the same IDs. Correlate **every** scheduling attempt, one charge, one acceptance, zero additional mutations, one dispatch and one Dapr `ExecutionStarted`. Match completed workflow input and persisted projection to tenant, case, unit, accepted sequence and actor’s declared pair. No inference from a lease, listing or head alone.
5. **Keep the controls.** Show missing app token and missing bearer independently, wrong or revoked grant, conflicting tenants, changed principal or intent, missing versus invalid case cache, deleted scope, malformed identifiers, limits and ambiguous proof. Preserve the documented 400/401/403/409/429/503 distinctions and zero unauthorized work or disclosure. Confirm an unaffected peer tenant. Label simulated failures precisely.

The later evidence pass retains `run-with-temp bash tools/verify-native-ingestion-resume.sh` and its `--interrupt` variant as local controls. Platform must supply the equivalent authenticated hosted scenario and its invocation. A missing hosted driver or unobserved attempt remains an evidence gap. No live production fault injection is requested.

## Independently owned gates

### CLI authentication and the fast integration lane

**Hexalith.Memories · CLI continuity, authentication, telemetry and integration fixture owners · existing technical debt, cause unconfirmed · both block the full gate.** The [latest Release run][gates] ended with exit 2, **1,275 passed, two failed, three skipped** in 16m35s. The driver ended with 143 while its test process finished. The TRX and `fast-run.log` record the child result. `attribution.sh` and `attribution.xml` show both failures on `d7cf9a77` with all ten `6ddef1e4` pins, exit 1, zero skips. This establishes baseline reproduction in this environment. No specific dependency upgrade is justified.

| Failure | Required independent result |
| --- | --- |
| [`Telemetry.AspireEndToEndTraceTests.CliSearch_AuditEvent_TraceIdMatchesSpan`][trace] | HTTP 401 and CLI exit 2 preempted the audit comparison. Require successful authenticated search, exit 0, and a matching CLI root, server search span and audit trace ID. |
| [`Cli.CliErrorMessagesIntegrationTests.SearchInspect_NonexistentTenantValidFormat_EmitsCliJsonErrorEnvelope`][inspect] | HTTP 401 replaced `MEMORY_UNIT_NOT_FOUND`. Require the original JSON envelope, actionable suggestion, empty stderr and catalog exit code for a validly formed nonexistent target. |

> **Implementation prompt for Hexalith.Memories — fixture and CLI continuity owners.** Reproduce `Telemetry.AspireEndToEndTraceTests.CliSearch_AuditEvent_TraceIdMatchesSpan` and `Cli.CliErrorMessagesIntegrationTests.SearchInspect_NonexistentTenantValidFormat_EmitsCliJsonErrorEnvelope` on `d7cf9a772db6fae8956868d772f46a4eed051cac` and the candidate under identical pins and token enforcement. Inspect the first rejecting layer with redacted evidence. Both tests create clients from [`CliServices.BuildCollection`][cli] using the fixture URL and bearer. The [fixture][httpfixture] sets `dapr-api-token` on its own client. [`MemoriesAuthHandler`][auth] sets the bearer, and [`DaprApplicationTokenMiddleware`][middleware] runs before bearer authentication. Test this transport difference first. Compare authorized ingress with the fixture request, preserving missing-token, invalid-bearer and foreign-tenant refusals. Check the `tenant-error-…`, `anything` and `memory-unit-…` inspection inputs against that endpoint’s grammar independently of authentication. Correct the confirmed fixture or existing continuity path only. Never distribute app secrets to CLI users, disable checks, change expected errors or add CLI/MCP capabilities. Run both methods by full name under `Hexalith.Memories.IntegrationTests` with the Release xUnit assembly, `-method` twice and `-parallel none`, then the complete Release integration-fast lane. Return failing-layer evidence, delta, both passing outputs and TRX. Coordinate any compatibility change with Hexalith.McpCli.

**Administrator action.** Authorize this bounded continuity investigation separately. Baseline parity settles attribution only. Preserve the three existing skips for directory timing isolation, batch fairness and EventStore resource health in the report. Grant none of them passing credit.

### Required integration surface evidence

**Hexalith.Memories test tooling · missing capability and missing evidence · blocks.** [CONTRIBUTING.md][contributing] still requires `python3 tools/verify-integration-fast-coverage.py --results-directory TestResults/integration-fast`. It exited 2, file absent. [`3ab602bb51eb637c601dd1467bcb13a004fd89fd`][removal] removed the script, required-surface inventory and associated tests. The [last inventory][inventory] named 31 surfaces. All 31 selectors have matching definitions in the saved TRX. Definitions alone give no pass credit. The current project list and line-coverage check answer different questions.

> **Implementation prompt for Hexalith.Memories — test tooling owner.** Reconcile the documented integration-fast product evidence check. Identify a supported equivalent or restore a maintained verifier, reviewed surface manifest and focused tests using `ee83d071d7a53966b7e978877733d103be4da3a0` as the comparison. Map every historical surface to its current class or exact method, retaining required behavioral coverage. Validate fresh TRX identities and Passed outcomes. Reject missing or unusable input, missing required surfaces, skips as proof and malformed data. Show positive and negative fixtures and the exact supported command against the complete passing run. Synchronize contributor instructions. Keep a failed test run red independently of coverage. Route any required shared pipeline change to Hexalith.CiCd with the relevant run link. Do not edit owned workflows, weaken gates or test workflow YAML.

**Administrator action.** Confirm the supported evidence command and owner. No waiver. Use a fresh results directory inside the isolated candidate. Let the fixture provision its token pair and preserve the resulting TRX outside scratch. Require exit 0 for the complete run and the surface check.

```bash
env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled run-with-temp bash ./tools/test.sh --filter 'Category=Integration&Category!=IntegrationSlow&Category!=Performance' --configuration Release --results-directory TestResults/integration-fast
```

### Prerequisite completion and architecture handoffs

**Hexalith.Memories · missing evidence of acceptance.** The v7 ticket finder returns `in-progress` for 34.3. [Ticket 3][tickets] still lists `after = [1, 7]`. [B2-F47][b2] and [B3-F14][b3] require 34.7 and 34.9 to reach `done`. 34.1 and 34.28 already report `done`. The Administrator and planning owner should reconcile the approved dependency record when authorized. Status text in the description cannot override the live plans.

| Gate and accountable owner | Current evidence and minimum action | Closure effect and Administrator decision |
| --- | --- | --- |
| [34.7][keys] · keys and domain owner | `built`. Final review evidence exists. 34.33, 34.36 and 34.6 are `done`. Accept the existing registry, codec, collision and tenant-isolation evidence against its own contract or identify the exact outstanding item. | **Blocks.** Owner and Administrator record dated completion. Require the authoritative plan and ticket lookup to show `done`. Keep 1a here. |
| [34.9][admission] · internal admission and tenant lifecycle owner | `built`. Prior audit records 217 Server and 10 Integration cases. 34.33 and 34.8 are `done`. Grant dependencies 34.41 and 34.42 remain `built`. Resolve their acceptance in order with the grant owners, then accept the allowlist, current grant, Active-state and denial evidence. | **Blocks.** Record the owner decision and verify `done` for 34.9. Its grant dependencies stay on its own chain. Pair validation and production wiring remain with 1h and 4g. |

All four [receiving stories][tickets] are planned and have no individual assignee in the ticket finder. The [ownership inventory][ownership] and [ADR §4][handoffs] identify the scope. **For each row, missing owner acceptance blocks reliance on the handoff.** Completion of the wider successor program is not a new 34.3 prerequisite. The Administrator should name the accepting owner and record a dated response, destination, scope, consequence and reopen trigger. Until then retain the obligation locally. No checkpoint moves.

| Receiver in Hexalith.Memories | Minimum owner return | Consequence and reopen trigger |
| --- | --- | --- |
| 34.16 · Redis projections and caches, after 34.14 | Accept all epochs of syntax, vectors, derived artifacts, diagnostics, metadata, caches, publication and membership sets, `{tenant}:memories:projection-revision:`, `projection-keys:`, `projection:` and suffixes including `:documents`. | Residual projections can survive purge. Reopen on any omitted address, epoch or surviving member. |
| 34.20 · duplicate admission, after 34.14 | Accept permanent dedup, REST and CloudEvent preflight, `ingest-reserve:` and tenant digest-collision reservations, including non-tenant-prefixed locations. | Old reservations can suppress valid work. Reopen on missing ownership, an omitted family or residual reservation. |
| 34.49 · key registry, after 34.7 | Accept all Redis and Dapr builders, raw and digest forms including `ingestion-producer-scope:<digest>`, companion suffixes, case, failure and retry keys. Require tags, ordering, canonical vectors, collision reservations, rendered limits, ACLs and rejection of unregistered composition. | Collision or oversize risks persist. Reopen on an unregistered builder, failed vector, uncovered ACL or unreserved digest. |
| 34.56 · lifecycle coordination | Accept the query-admission gate and permits plus tenant and derived-store write fences after closure and drain. Distinguish per-document sequence guards. The gate and write generation come from 34.13 and 34.14. | Premature fence removal can admit late writes. Reopen on incomplete drain, missing target evidence or remaining coordination state. |

For purge work, require fenced target identity, counts and empty readback or retain `Deleting` with safe retry. Preserve graph, history, failures, migration and content assignments to 34.17, 34.18, 34.19, 34.22 and 34.55. A receiving owner’s acknowledgement cannot prove physical erasure.

## Stop conditions for the Administrator

The external work can finish when the approved composition is reproducible and ready for the four hosted cases, the independent owners have returned their fixes or documented evidence, and prerequisites and handoffs have explicit dispositions. If an item remains unresolved, return the precise owner, failed condition and finite retest. Do not start another repair cycle.

- **Local safety stays with 34.3.** ADR §§1–4 still require the approved corrections for portable Redis authority and provider boundaries, independent evidence after inventory loss, and complete key bounds (162 and 159 bytes versus 153). Preserve atomic target checks, Dapr coordination, EventStore truth and §5 revisioned restore refusal. If required local corrections remain, report them for separate authorization before verification. P355 remains [baseline failed-retry debt][p355] with Memories ingestion. Additional evidence loss, wider exposure or an A–D violation blocks here.
- **Preserve all evidence.** The prior 2,382/2,382 selected, separate 199/199 fence, two local native variants and 7,469/7,469 Release unit/contract results with 83.61% line coverage remain attached to their snapshot. Never add overlapping counts. Retain the failed parallel build (MSB4166), successful serialized build, failing fast lane and earlier failures. Follow the [fixed evidence matrix and exit rule][exit] on the final candidate, including all seven assemblies, full gates, tenant-negative and persisted-state controls, and discovery with multiplicity.
- **No automatic reopening.** Keep [1 and 1a–1l][g1], [2 and 2a–2c][g2], [3 and 3a–3e][g3] and [4 and 4a–4i][g4] individually blocked with their original labels, dates, owners and triggers. Reconcile all cumulative paths, later additions, the 55 paths last recorded outside the earlier review chunk and C1/C2/C3/C4/C6. Preserve the limited row 6 waiver and [row 24 historical transcript disposition][disposition]. Only one independent review follows sufficient evidence. Administrator closure remains a separate decision.

[proposal]: ../../sprint-change-proposal-2026-12-20-story-34-3.md#L54-L80
[exit]: ../../sprint-change-proposal-2026-12-20-story-34-3.md#L198-L225
[adr]: decision-record-story-34-3-closure.md
[handoffs]: decision-record-story-34-3-closure.md#L93-L113
[tickets]: tickets/tickets.toml
[keys]: tickets/story-compose-collision-safe-keys-through-a-registered-codec-famil-plan.md
[admission]: tickets/story-admit-internal-calls-only-with-allowlist-grant-and-active-st-plan.md
[intent]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L25-L53
[ledger]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L755-L793
[g1]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L761-L773
[g2]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L774-L777
[g3]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L778-L783
[g4]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L784-L793
[ownership]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L740-L753
[catalog]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L1218-L1246
[b2]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L1667-L1671
[b3]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L1792-L1797
[disposition]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3027-L3034
[p355]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3045
[confirmation]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3154-L3209
[gates]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L3192-L3201
[packages]: ../../../../Directory.Packages.props
[program]: https://github.com/Hexalith/Hexalith.Memories/commit/cb6060b615f9d284b8a49e5a4f0dca333c6b4ccf
[mci]: https://github.com/Hexalith/Hexalith.Memories/actions/runs/50656554724
[eci]: https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50509871857
[pci]: https://github.com/Hexalith/Hexalith.Platform/actions/runs/50668098424
[retry]: https://github.com/Hexalith/Hexalith.EventStore/commit/13dead56b295b2b04395fdd0751c71c19d161e3b
[es]: https://github.com/Hexalith/Hexalith.EventStore/tree/713f7c77071133f39b4246d3fc15b7ec63d9880f
[reader]: https://github.com/Hexalith/Hexalith.EventStore/blob/713f7c77071133f39b4246d3fc15b7ec63d9880f/src/Hexalith.EventStore.Client/Streams/AuthoritativeEventStreamReader.cs#L86-L158
[streams]: https://github.com/Hexalith/Hexalith.EventStore/blob/713f7c77071133f39b4246d3fc15b7ec63d9880f/src/Hexalith.EventStore/Controllers/StreamsController.cs#L95-L214
[state]: https://github.com/Hexalith/Hexalith.EventStore/blob/713f7c77071133f39b4246d3fc15b7ec63d9880f/src/Hexalith.EventStore.ServiceDefaults/Routing/DaprRouteCatalogStateStore.cs#L19-L110
[manifest]: https://github.com/Hexalith/Hexalith.EventStore/blob/713f7c77071133f39b4246d3fc15b7ec63d9880f/module/hexalith.module-manifest.v2.json#L419-L433
[jwt]: https://github.com/Hexalith/Hexalith.EventStore/blob/713f7c77071133f39b4246d3fc15b7ec63d9880f/src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtBearerAuthenticationContract.cs#L49-L138
[bootstrap]: https://github.com/Hexalith/Hexalith.Platform/commit/bc330998126d606a33fc94f9d2941ff2bc3a47a1
[notes]: https://github.com/Hexalith/Hexalith.Platform/commit/13a2e41f96b3c6f400eb741b8b83d4ccfbff7ab8
[refinement]: https://github.com/Hexalith/Hexalith.Platform/commit/c8e40c5e5782440378dd3ddbb6c11702e5e8c560
[platform]: https://github.com/Hexalith/Hexalith.Platform/tree/b146c01df52685fff0dd291982a5de13f37b4c23
[tuple]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/eng/current-tuple-source.json
[pplan]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/_bmad-output/initiative-platform/plan-34-3-memories-bound-stream-reads.md
[binding]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/src/Hexalith.Platform.Composition/PlatformRoutingCatalogBootstrap.cs#L101-L144
[graph]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/eng/helm-qualification/chart/reference-graph.json
[operator]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/eng/mcpcli-operator-setup/chart/reference-graph.json
[helm]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/eng/helm-qualification/chart/templates/_helpers.tpl#L287-L337
[mm]: ../../../../module/hexalith.module-manifest.v2.json
[deployment]: ../../../../deploy/kubernetes/base/server-deployment.yaml
[policy]: ../../../../deploy/kubernetes/base/dapr/config.yaml
[host]: ../../../../src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs#L109-L144
[tenant]: ../../../../src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs
[unit]: ../../../../src/Hexalith.Memories.Server/EventStoreIntegration/CommittedMemoryUnitProjectionReader.cs
[commands]: ../../../../src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreMemoriesCommandStore.cs#L365-L408
[apphost]: ../../../../src/Hexalith.Memories.AppHost/Program.cs#L289-L342
[fixture]: ../../../../tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs#L574-L619
[probe]: ../../../../tools/verify-native-ingestion-resume.sh
[scenario]: ../../../../tools/native-ingestion-resume.cs.inc
[routes]: ../../../../docs/operations/route-surface.md#L36-L48
[trace]: ../../../../tests/Hexalith.Memories.IntegrationTests/Telemetry/AspireEndToEndTraceTests.Fast.cs#L40-L100
[inspect]: ../../../../tests/Hexalith.Memories.IntegrationTests/Cli/CliErrorMessagesIntegrationTests.cs#L36-L88
[contributing]: ../../../../CONTRIBUTING.md#L350-L351
[removal]: https://github.com/Hexalith/Hexalith.Memories/commit/3ab602bb51eb637c601dd1467bcb13a004fd89fd
[inventory]: https://github.com/Hexalith/Hexalith.Memories/blob/ee83d071d7a53966b7e978877733d103be4da3a0/tools/integration-fast-required-surfaces.txt
[lock]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/eng/owner-packages.lock.json
[tool]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/eng/builds-tool.lock.json
[helmguide]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/eng/helm-qualification/README.md#L29-L45
[realm]: https://github.com/Hexalith/Hexalith.Platform/blob/b146c01df52685fff0dd291982a5de13f37b4c23/src/Hexalith.Platform.Composition/Declarations/realm-contract.v1.json#L175-L200
[f35]: tickets/story-fence-projection-writes-by-revision-tuple-plan.md#L1818-L1822
[cli]: ../../../../src/Hexalith.Memories.Cli/CliServices.cs#L73-L88
[httpfixture]: ../../../../tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs#L2937-L2947
[auth]: ../../../../src/Hexalith.Memories.Client.Rest/MemoriesAuthHandler.cs#L30-L56
[middleware]: ../../../../src/Hexalith.Memories.ServiceDefaults/Security/DaprApplicationTokenMiddleware.cs#L65-L97
