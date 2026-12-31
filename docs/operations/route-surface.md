<!-- Review cadence: update when an application `/api/v1/*` route is added/removed/renamed, when the pub/sub delivery or subscription-discovery route changes, when a health-probe path changes, or when the MCP transport route changes; otherwise quarterly — whichever comes first. Last reviewed: 2026-12-18. -->

# Invocable Route and Operation Surface Contract (Story 18.3)

This document publishes the canonical invocable surface of the Memories Server — every `/api/v1/*` REST route plus the Dapr pub/sub delivery and subscription-discovery operations — in one operator-facing place so an external Dapr access-control policy (`accesscontrol.memories.yaml`) can be verified against real operation paths instead of an unverified `/process` placeholder.

Origin: MEM-3 (Parties consumer integration intake, Sprint Change Proposal 2026-05-27). The routes below already exist in code (61 minimal-API endpoints in the Server host, a pub/sub controller, and the framework-emitted subscription handler); this contract **publishes** them as the ACL-verifiable surface and **guards** them against drift. **Full OpenAPI/Swagger document emission stays explicitly deferred** — see [Deferred: OpenAPI document generation](#deferred-openapi-document-generation) below.

> **Code is the source of truth.** Every route in this document is mirrored from the authoritative source file named in its section. A structure-aware drift-guard test (see [Automated enforcement](#automated-enforcement)) fails the build if a mapped endpoint is added without documenting it, or if a documented route diverges from code.

## Dapr ACL framing and operation semantics

The ACL `accesscontrol.memories.yaml` governs the **Memories Server** Dapr app-id `memories` (the default; overridable with `MEMORIES_DAPR_APP_ID` — see [`./deployment-configuration.md`](./deployment-configuration.md#dapr-sidecar-ports)). The Memories MCP host runs under the **separate** app-id `memories-mcp` and is a different ACL target — an ACL for `memories` must not reference the MCP surface (see [MCP transport surface](#mcp-transport-surface-separate-app-id)).

The surface decomposes into two Dapr operation kinds, and an ACL must treat them differently:

- **Service invocation — the `/api/v1/*` table.** A caller reaches a REST route through Dapr service invocation at `/v1.0/invoke/memories/method/<path>`. The ACL `operation` is the route path **without the leading slash** (the `method/…` segment), the `app` is `memories`, and `httpVerb` is the row's HTTP method. Translate each table row directly: `operation` = `method` joined with the path column, `httpVerb` = the method column. For example, the search row maps to operation `method/api/v1/search` with verb `GET`, and the primary ingest row to operation `method/api/v1/ingest` with verb `POST`.
- **Pub/sub delivery — `POST /events/ingest`.** This route is **not** reached through service invocation. The Dapr sidecar delivers CloudEvents to it after discovering the subscription via `/dapr/subscribe`; a service-invocation `method/*` ACL rule does not gate pub/sub delivery. See [Pub/sub event-intake operation surface](#pubsub-event-intake-operation-surface).

The Server also enforces application-layer security on `/api/v1/*`: Story 20.1 added JWT bearer fallback authorization, Story 20.2 added principal-claim tenant authorization for tenant path/query/body routes, and Story 20.5 added inbound request limiting partitioned by authenticated tenant context. The health and Dapr infrastructure routes remain explicit anonymous exceptions for platform probes and sidecar delivery.

This satisfies "method, path, and Dapr operation semantics" (AC2): the table gives method + path, and the two bullets above give the Dapr operation mapping for each.

### Trusted workload admission

`GET /api/v1/tenants/{tenantId}/cases` is the enrolled workload operation. Enrollment requires a qualified Dapr 1.19 runtime at patch 1.19.3 or later, mTLS with a deny-by-default invocation policy, and a receiver-exclusive application token on the local sidecar-to-Server channel. Configure the receiver ACL with the intended workload identities, namespace, method, and route. The Server derives the caller from receiving-sidecar metadata after verifying the protected channel and requires the exact enrolled endpoint. This endpoint check also covers descendant paths that match a Dapr ACL prefix. Direct bearer clients continue to use their validated tenant claim. [Dapr 1.19.3 ACL path matching](https://github.com/dapr/dapr/blob/v1.19.3/pkg/config/acl_trie.go#L47-L72)

The Server resolves the workload's canonical `system:*` principal from the operator artifact and requires an explicit app-ID grant plus committed `Active` status from a verified `memories-tenants` EventStore prefix. It preserves any validated delegated bearer subject and refuses a delegated tenant conflict. Invalid identity, absent membership, non-Active state, or unavailable stream proof produces a sanitized `403 TENANT_FORBIDDEN` before the case handler runs. The application-token middleware rejects an invalid or missing token on a protected hop with `401`.

Read-only grant verification within tenant provisioning uses the same workload checks. The enrolled worker uses a dedicated local Dapr API token and a Dapr workflow access policy that confines verification dispatch to its own app. The local worker may verify its exact committed `Provisioning` attempt when the operator artifact grants `TenantVerification` and the Server-sealed start binds the Dapr runtime instance, worker, and tenant. The isolated test topology supplies the enrollment and bound stream-read credentials. [Dapr workflow access policies](https://v1-19.docs.dapr.io/operations/security/workflow-access-policy/)

The opt-in fixture runs on Linux with Docker, the Dapr CLI, and the repository's .NET SDK. It extracts the native sidecars from the digest-pinned Dapr 1.19.3 image and generates its own scoped Dapr tokens. [Focused fixture command](../../_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-admit-internal-calls-only-with-allowlist-grant-and-active-st-plan.md#focused-linux-runtime-check)

Enable or disable enrollment in a fresh topology or after pending provisioning attempts have drained. Configure `DAPR_HTTP_ENDPOINT` as a bare loopback HTTP origin for the native EventStore reader. A worker that might resume an attempt after a restart or on another replica needs the same persistent Data Protection key ring and application discriminator as the worker that sealed it. Every admission input — cached operator artifact allowlist, operator authority, pub/sub candidate route, and committed tenant grant/lifecycle read — enforces the operator artifact's `revocationMaxAgeSeconds = 60` bound anchored at fetch or observation start rather than cache insertion, rechecks combined freshness through dispatch and established sessions, and fails closed with a sanitized diagnostic when the source is unreachable, change time is unknown, or clock evidence is missing or regressed.

### Confirmed ingestion projection admission

Allow POST on both original ingestion paths and both resume templates below in the caller's Dapr invocation ACL. A grant for the submission path alone does not grant either resume operation. The Server authorizes the body tenant against the bearer grant and charges the authorized tenant once. Use a canonical 20-character tenant ID, an uppercase case ULID and one authenticated JWT subject (`sub`). The same issuer and subject must be present on recovery. Caller-supplied `ingestedBy`, usernames and client IDs cannot establish identity. Earlier acceptances with only a bare actor string lack this proof.

Authentication failure returns `401`. A mismatched tenant or ambiguous or missing subject returns `403 TENANT_FORBIDDEN`. Invalid identifiers, malformed recovery locators and client-supplied file revisions return `400 INVALID_INPUT`. Resume requires verified creation in the same case stream and no committed case or unit deletion. An absent case cache entry requires native proof. An existing incomplete, foreign or inactive case entry prevents dispatch. A changed or unavailable grant can prevent recovery. Respect `429` and `Retry-After` when admission capacity is exhausted.

After EventStore confirms file or URL ingestion, the Server reads the matching event from the verified native `memories-memory-units` stream. It obtains the committed schema generation and embedding epoch from the tenant configuration actor before scheduling. An unavailable proof or active pair returns `503 INGESTION_SCHEDULING_PENDING_RECOVERY` with `Retry-After`, `X-Memories-Memory-Unit-Id`, and `X-Memories-Operation-Id`. Keep both IDs and the original request. A proven conflict with the submitted intent, principal or current eligibility returns `409 INGESTION_IDEMPOTENCY_CONFLICT` on submission.

After the retry interval, send the original `IngestionInput` to `POST /api/v1/ingest/resume/{memoryUnitId}/{operationId}` or the original `UrlIngestionRequest` to `POST /api/v1/ingest/url/resume/{memoryUnitId}/{operationId}`. Use the original bearer subject and file bytes or a verifiable source reference. The Server checks current tenant access, the case projection and its native EventStore stream, and the exact committed operation, principal, and request before reusing the original workflow ID. It returns the usual `202` response with the original operation ID or a retryable `503` while proof or scheduling is unavailable. An ineligible case or unit, different principal, or mismatched intent returns `409 INGESTION_RESUME_REFUSED` when the conflict can be verified.

Submissions with an idempotency token can still reconcile by retrying the original submission with the same token. Ordinary tokenless submissions retain fresh identities and the existing file preflight. File submission and resume reject a client-supplied `revision` or `admissionFence` with `400 INVALID_INPUT`.

Enroll the Server workload for bound native stream reads on `memories-tenants`, `memories-memory-units`, and `memories-cases` at the EventStore gateway. Set its comma-delimited `Authentication:BoundStreamRead:AllowedDomains:<workload>` entry and public key at the gateway, and configure the corresponding Server-side `Authentication:BoundStreamRead:PrivateKey` through the deployment's secret delivery. Use the existing Dapr EventStore invocation route. Tenant registrations from before projection-pair provisioning require the approved pre-release reset to obtain committed pair evidence. Derived-store case correction needs an authoritative reassignment for revisioned source artifacts. The correction worker persists `failureReasonCode: "correction_projection_revision_required"` on the failed correction status. This worker result is outside the HTTP `ErrorResponse.Code` register.

## REST `/api/v1/*` operation surface

All 61 routes below are minimal-API endpoints mapped in `src/Hexalith.Memories.Server/Program.cs` (`app.MapGet/Post/Put/Delete/Patch`). There are no `MapGroup`/route-group prefixes; each path is the full template. The drift-guard test derives this list from the source, so a newly added endpoint that is not documented here fails the build.

For the directory submission and status routes, see the allowlist, batch scheduling, and
recovery contract in [Directory Ingestion Operations](./directory-ingestion.md).

| Area | Method + path | Purpose |
| :--- | :--- | :--- |
| Ingestion | `POST /api/v1/ingest` | Start a content-ingestion workflow. |
| Source inventory | `GET /api/v1/tenants/{tenantId}/source-inventory` | Read a bounded source snapshot with explicit legacy coverage and workflow/deletion provenance. |
| Source inventory | `POST /api/v1/tenants/{tenantId}/source-inventory/fence` | Durably close exact-source admission for transient cleanup or permanent erasure. |
| Ingestion | `GET /api/v1/ingest/{instanceId}` | Read a tenant-authorized safe ingestion workflow status projection (`IngestionWorkflowStatus`), not raw Dapr `WorkflowState`. |
| Ingestion | `POST /api/v1/ingest/url` | Ingest content from a URL. |
| Ingestion | `POST /api/v1/ingest/resume/{memoryUnitId}/{operationId}` | Resume scheduling of durably accepted file ingestion. |
| Ingestion | `POST /api/v1/ingest/url/resume/{memoryUnitId}/{operationId}` | Resume scheduling of durably accepted URL ingestion. |
| Ingestion | `POST /api/v1/ingest/directory` | Ingest a directory batch. |
| Ingestion | `GET /api/v1/ingest/batches/{batchId}` | Read directory-batch ingestion status after authorizing the stored batch tenant before per-file status fan-out. |
| Tenants | `GET /api/v1/tenants/{tenantId}/embedding-config` | Read the tenant embedding configuration. |
| Tenants | `PUT /api/v1/tenants/{tenantId}/embedding-config` | Replace the tenant embedding configuration. |
| Tenants | `POST /api/v1/tenants` | Start tenant provisioning with an authenticated, tenant-claim-free operator granted `TenantProvisioning` by the current operator artifact. |
| Tenants | `GET /api/v1/tenants/{tenantId}/provision-status/{instanceId}` | Read provisioning status with the matching tenant claim or the initiating operator's bearer for the exact tenant and workflow. |
| Tenants | `GET /api/v1/tenants` | List tenants. |
| Tenants | `GET /api/v1/tenants/{tenantId}` | Read a tenant. |
| Tenants | `GET /api/v1/tenants/{tenantId}/configuration` | Read the resolved tenant configuration. |
| Tenants | `PATCH /api/v1/tenants/{tenantId}/grant` | Amend an Active tenant's workload grant as a tenant-free operator with `GrantAmendment`. |
| Tenants | `PATCH /api/v1/tenants/{tenantId}` | Update the tenant display name. |
| Tenants | `DELETE /api/v1/tenants/{tenantId}` | Start tenant deletion with a tenant-free operator granted `TenantDeletion`. |
| Tenants | `GET /api/v1/tenants/{tenantId}/deletion-status/{instanceId}` | Read tenant-deletion workflow status. |
| Tenants | `POST /api/v1/tenants/{tenantId}/verify` | Verify isolation with a tenant-free operator granted `TenantVerification`. |
| Consistency | `POST /api/v1/tenants/{tenantId}/consistency/verify` | Start a consistency-verification run. |
| Consistency | `GET /api/v1/tenants/{tenantId}/consistency/verify/{instanceId}` | Read consistency-verification status. |
| Consistency | `GET /api/v1/tenants/{tenantId}/consistency/inspect/{memoryUnitId}` | Inspect a memory unit's consistency. |
| Consistency | `POST /api/v1/tenants/{tenantId}/consistency/repair` | Start a consistency-repair run. |
| Consistency | `GET /api/v1/tenants/{tenantId}/consistency/repair/{instanceId}` | Read consistency-repair status. |
| Export | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/export` | Export a single case. |
| Export | `GET /api/v1/tenants/{tenantId}/export` | Export all cases for a tenant. |
| Import | `POST /api/v1/tenants/{tenantId}/cases/{caseId}/import` | Restore a case export (schedules a durable restore workflow). |
| Import | `POST /api/v1/tenants/{tenantId}/import` | Restore a tenant export (schedules a durable restore workflow). |
| Import | `GET /api/v1/tenants/{tenantId}/restore/{instanceId}` | Read a tenant-authorized restore workflow status projection. |
| Cases | `POST /api/v1/tenants/{tenantId}/cases` | Create a case. |
| Cases | `GET /api/v1/tenants/{tenantId}/cases` | List cases. Optional `name` matches the exact case-sensitive name before applying `limit`. |
| Cases | `GET /api/v1/tenants/{tenantId}/cases/{caseId}` | Read a case. |
| Cases | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/status` | Read case status. |
| Cases | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/failed-units` | List a case's failed memory units. |
| Memory units | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}` | Read a memory unit. |
| Memory units | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/by-source-uri` | Resolve a source URI to its canonical memory-unit id by exact key (Story 18.5; literal segment, beats the `{memoryUnitId}` template). |
| Memory units | `POST /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}/re-ingest` | Re-ingest a single memory unit. |
| Memory units | `POST /api/v1/tenants/{tenantId}/cases/{caseId}/failed-units/re-ingest` | Re-ingest all failed units in a case. |
| Cases | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/activity` | Read case activity. |
| Members | `PUT /api/v1/tenants/{tenantId}/cases/{caseId}/members/{memberId}` | Add or update a case member. |
| Members | `DELETE /api/v1/tenants/{tenantId}/cases/{caseId}/members/{memberId}` | Remove a case member. |
| Members | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/members` | List case members. |
| Memory units | `DELETE /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}` | Delete a memory unit. |
| Cases | `DELETE /api/v1/tenants/{tenantId}/cases/{caseId}` | Request case deletion. A missing case returns 404. Incomplete or conflicting producer ownership returns 503 BACKEND_UNAVAILABLE. Retry after pending writes finish or request ownership reconciliation. |
| Annotations | `POST /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}/annotations` | Add an annotation to a memory unit. |
| Annotations | `GET /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}/annotations` | List a memory unit's annotations. |
| Search | `GET /api/v1/search` | Hybrid (semantic + keyword + graph) search. |
| Graph | `GET /api/v1/tenants/{tenantId}/traverse` | Traverse the tenant relation graph. |
| Telemetry | `GET /api/v1/tenants/{tenantId}/telemetry/summary` | Read the tenant telemetry summary. |
| Handlers | `GET /api/v1/handlers` | Inspect the registered-handler snapshot. **Experimental (`HXL002`).** |
| Handlers | `GET /api/v1/tenants/{tenantId}/handlers/mismatches` | Detect handler routing mismatches. **Experimental (`HXL002`).** |
| Graph | `PATCH /api/v1/tenants/{tenantId}/edges/confidence` | Adjust relation-edge confidence. |
| Derived stores | `PUT /api/v1/tenants/{tenantId}/diagnostics/derived-stores/{storeClass}/{resourceId}` | Put a tenant-scoped metadata-only diagnostic derived-store entry. |
| Derived stores | `GET /api/v1/tenants/{tenantId}/diagnostics/derived-stores/{storeClass}/{resourceId}` | Read a tenant-scoped metadata-only diagnostic derived-store entry. |
| Derived stores | `GET /api/v1/tenants/{tenantId}/diagnostics/derived-stores/{storeClass}` | List tenant-scoped metadata-only diagnostic derived-store entries. |
| Derived stores | `DELETE /api/v1/tenants/{tenantId}/diagnostics/derived-stores/{storeClass}/{resourceId}` | Delete a tenant-scoped metadata-only diagnostic derived-store entry. |
| Derived stores | `POST /api/v1/tenants/{tenantId}/derived-stores/bindings` | Finalize an ingestion-created derived-store binding. |
| Derived stores | `POST /api/v1/tenants/{tenantId}/derived-stores/corrections` | Start or rejoin a derived-store correction workflow. |
| Derived stores | `GET /api/v1/tenants/{tenantId}/derived-stores/corrections/{operationId}` | Read derived-store correction status. |

**Experimental diagnostics (`HXL002`).** The two `Handlers` rows are an experimental surface: each emits the `X-Memories-API-Experimental: HXL002` response header on every 2xx response, and SDK callers see the compile-time `[Experimental("HXL002")]` attribute. See [`../dev/experimental-apis.md`](../dev/experimental-apis.md). They are real, mapped routes today and are part of the ACL-verifiable surface; treat them as provisional rather than absent.

The optional `metadataQuery` on `GET /api/v1/search` accepts up to 8,192 UTF-8 bytes after URL decoding.
The filter accepts whitespace, Unicode, and punctuation. For every search axis, the endpoint returns
HTTP 400 with `INVALID_INPUT` for NUL, other non-whitespace control characters, or values over the byte limit.
The web server and proxies can apply their own size limits to the encoded URL before it reaches the endpoint.

#### Work admission responses

- Search (`GET /api/v1/search`) and interactive graph traversal (`GET /api/v1/tenants/{tenantId}/traverse`) may return `429 WORK_ADMISSION_BUSY` (or `503 WORK_ADMISSION_UNAVAILABLE` when capacity owners cannot be reached) with `Retry-After` before any retrieval or traversal fan-out. Admission does not change successful query semantics.
- Inline, URL, directory ingestion, and single-unit failed re-ingestion (`POST /api/v1/tenants/{tenantId}/cases/{caseId}/memory-units/{memoryUnitId}/re-ingest`) may return `429 WORK_ADMISSION_BUSY` with `Retry-After` (single-unit failed re-ingestion restores its failed-unit claim before returning `429` or `503 WORK_ADMISSION_UNAVAILABLE`). A directory batch can retain some scheduled files. Inspect the batch ID before retrying.
- If a competing claim or terminal case or unit fence prevents re-ingestion,
  the single-unit route returns `409 RE_INGESTION_IN_PROGRESS`. Check the
  failed-unit list and deletion status before retrying. Claimed files can
  disappear from that list while deletion still tracks their source bytes.
  A late scheduler cannot restore a failure after erasure.
- Inline and URL ingest may return `503 WORK_ADMISSION_UNAVAILABLE` when
  deployment capacity cannot be proved. The authorized `tenantId` query hint
  on ingestion status enables an exact ownership check when workflow state is
  missing. A retained reservation then yields `503 INGESTION_HANDOFF_UNCONFIRMED`.
  It does not independently confirm EventStore acceptance.

## Workflow start authorization

Tenant-scoped HTTP requests that schedule ingestion, case projections,
consistency checks, derived-store correction or import require a single
authenticated subject across `sub` and `NameIdentifier`. Missing or conflicting
subjects return `403 TENANT_FORBIDDEN` before the command handler. Callers
must omit the server-owned `workflowAuthority` value on ingestion requests.

The Server binds each start to its tenant, initiating principal and runtime
instance. Every turn and activity rechecks the committed active tenant and,
for workloads, the current app-ID grant and allowlist entry. Provisioning,
deletion and grant amendments recheck the original operator for the exact
operation and tenant. See [durable workflow authority](deployment-configuration.md#durable-workflow-authority)
before changing replicas or upgrading existing histories.

## Tenant grant amendments

Send JSON such as `{"amendmentId":"change-42","expectedRevision":0,"add":["worker-a"],"remove":[]}`.
Use a unique ID per tenant (1–64 ASCII letters, digits, hyphens or underscores).
Both lists are required, disjoint and duplicate-free. Supply at least one change.
App IDs must match the current operator allowlist exactly, including case, for both lists.
Revision zero covers the original grant or a tenant with no recorded grant.

A 200 response returns the verified `revision`. An authorized revision conflict
returns 409 with `X-Grant-Revision` when the current projection is available.
Review the conflicting decision before submitting a new amendment with a new ID.
After a timeout, lost response or 503, retry the same tenant, operator, ID,
revision and delta. The bounded wait can expire while the workflow continues.
An exact retry verifies the latest committed decision without another event.
A stale retry cannot overwrite a subsequent change. Reusing an earlier amendment ID
at the current revision also returns 409.

Revoking the original operator or withdrawing an affected workload from the
allowlist after commit prevents projection. Another operator cannot take over.
Use the reviewed operator process to restore the original identity, principal,
`GrantAmendment` permission and allowlist entries before an identical retry.
Leave the amendment pending if restoration is not approved.

The PATCH handler protects each workflow binding with ASP.NET Core Data Protection.
All Server replicas and workflow workers must share a persistent, access-controlled
key ring and application discriminator. Retain the issuing keys across deployments
and rotation for as long as an attempt can resume. A missing key prevents that
attempt from projecting the grant.

## Tenant deletion and verification authorization

Use an authenticated operator bearer without tenant claims. The current operator artifact must grant
`TenantDeletion` for DELETE or `TenantVerification` for POST to the isolation verifier. Each grant
covers only its named operation. The route selects one tenant. A matching tenant claim, an unknown
operator or a missing grant returns `403 OPERATOR_FORBIDDEN` before tenant lookup. An unavailable
authority source, a malformed or invalid operator artifact, or an expired authority window (60 seconds)
returns `503 OPERATOR_AUTHORITY_UNAVAILABLE`.

Retry a deletion with the original operator, issuer, subject and tenant. A replacement workflow
retains that binding. Drain older deletion workflows before rollout. The new worker refuses a
deletion without operator evidence. On deletion initiation, the EventStore gateway authenticates the
server workload (`workflowInstanceId` on bound streams) while Server enforces the human operator
authority and supplies `DeletionEvidence`; legacy streams have no gateway actor check on `Deleting`.
If a legacy pre-command reservation expires before `AcceptAsync` is called, Server attempts a
best-effort clear; after an ambiguous command error or process crash, retry with the same operator
or repair the row manually. To read deletion status, use the matching tenant bearer while
the tenant registry entry exists. The separate consistency verification routes still use tenant claims.

## Tenant provisioning authorization

`POST /api/v1/tenants` checks operator authority before parsing the request body. A valid artifact that denies the caller yields `403 OPERATOR_FORBIDDEN`. An unavailable or invalid artifact yields `503 OPERATOR_AUTHORITY_UNAVAILABLE`. A human entry with `OperatorScoped = false` invalidates the artifact.

The optional `grantAppIds` array selects exact app IDs from the workload allowlist in the same artifact that authorized the operator. Matching is case-sensitive. Unknown IDs and patterns return `400 INVALID_INPUT`. An omitted or empty array grants no membership. A retry of a failed provisioning preserves the committed selection and refuses a different selection before scheduling. Provisioning verifies the materialized grant before activation, and compensation removes it while preserving the original registration evidence.

If compensation cannot confirm grant removal, the workflow reports `AwaitingProjectionRetry:RemoveGrant:<round>` in its Dapr custom status. After the state store recovers, use that exact marker to resume the original attempt. [Provisioning recovery](./tenant-onboarding-offboarding.md#recover-an-interrupted-provisioning-projection)

The initiating operator can use the `Location` from the 202 response with its bearer. Before reading workflow state, the operator route requires the issued `provision-{tenantId}-{attemptId}` format with an exact tenant match and 32 lowercase hexadecimal digits for the attempt ID. The status route verifies current provisioning authority and matches the exact tenant, workflow instance, issuer, subject, and canonical principal in the durable workflow input. This permits polling before registry initialization and after completion. A completed run can report the tenant provisioning outcome as well as the Dapr runtime status. Matching tenant claims continue to authorize existing status reads, including completed legacy workflows.

### Drain legacy provisioning before rollout

Legacy in-flight provisioning histories carry no durable operator evidence. Drain them with the old version while it can finish provisioning or compensation.

Keep grant-bearing requests paused throughout a mixed-version rollout. Use the same procedure to drain existing provisioning workflows and retire every worker that lacks grant validation before reopening provisioning.

1. Pause `POST /api/v1/tenants` at each ingress serving the old version. Set `EventStoreIntegration:Routing:AutoProvisionRoutedTenants` to `false` for any old-version replica that starts during the drain. Keep the existing workers and Dapr sidecars available.
2. Run the workflow inventory for every Dapr app ID and namespace that could have scheduled provisioning. Use either command for the deployment mode. Use the deployment's Dapr API credentials when token enforcement is enabled. The inventory must include pending instances and all pages. [Dapr workflow CLI reference](https://v1-18.docs.dapr.io/reference/cli/dapr-workflow/)

   ```bash
   dapr workflow list --kubernetes --namespace "$namespace" --app-id "$app_id" --output json
   dapr workflow list --app-id "$app_id" --output json
   ```

   Include every instance whose name is `TenantProvisioningWorkflow` or whose ID starts with `provision-`. Require `COMPLETED`, `FAILED`, `CANCELED`, or `TERMINATED` for each one. An incomplete inventory, ambiguous empty output, or any other state blocks rollout. Let active runs finish on the old version. For failed, canceled, or terminated runs, confirm that all executing activity deliveries have stopped and that all issued and queued Redis and FalkorDB commands have settled before reconciling residual resources. Dapr can report a workflow as terminated while an activity is still executing. If worker or backend quiescence cannot be established, keep the rollout blocked. [Dapr termination behavior](https://v1-18.docs.dapr.io/reference/api/workflow_api/#terminate-workflow-request)
3. After the tenant summary cache lifetime has elapsed (`Tenants:ReadCache:TenantSummaryTtlSeconds`, 15 seconds by default), page through `GET /api/v1/tenants?offset=0&limit=100` on each affected deployment. Verify that every page returns the expected `X-Hexalith-Offset` and that the row count equals the smaller of the returned `X-Hexalith-Limit` and the number of rows remaining in `X-Hexalith-Total-Count`. Advance the offset by that row count and follow `X-Hexalith-Has-More` through the final page. Require zero rows whose `status` is `provisioning` and resolve missing or inconsistent pages before rollout.
4. Repeat both checks immediately before rollout and record the time, target app IDs and namespaces, terminal instance counts, any worker and backend drain evidence, and registry result. Reopen explicit operator-authorized provisioning after the last old-version replica retires. See [provisioning recovery](./tenant-onboarding-offboarding.md#recover-an-interrupted-provisioning-projection) for the operator procedure on the new version.

Standalone AppHost provisioning requires the OpenBao operator artifact. Until DW-787 and DW-860 supply it, tenant-free provisioning requests return `503 OPERATOR_AUTHORITY_UNAVAILABLE`.

## Graph isolation evidence boundary

The `GraphIsolation` result returned by `POST /api/v1/tenants/{tenantId}/verify` is
structural database-existence evidence only. It uses `GRAPH.LIST` to confirm that the tenant-named
database exists and performs no runtime content query. Independent execution of the real-backend method
`TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes` is required
for content-isolation evidence. Use the repository build, Dapr endpoint discovery, and exact test
invocation in the [tenant runbook's graph isolation evidence boundary](./tenant-onboarding-offboarding.md#graph-isolation-evidence-boundary).

The authenticated canary traversal through `GET /api/v1/tenants/{tenantId}/traverse` is a separate
operator check.

## Pub/sub event-intake operation surface

Hexalith modules publish CloudEvents through the scoped publisher on an enrolled Dapr channel. The Memories Server is the sidecar-managed subscriber. The pub/sub operation surface is:

| Operation | Method + path | Authoritative source | Notes |
| :--- | :--- | :--- | :--- |
| Subscription discovery | `GET /dapr/subscribe` | `app.MapSubscribeHandler()` — `Program.cs` | Framework-emitted; advertises `MEMORIES_EVENTSTORE_TOPIC` with `/events/ingest` on the enrolled component (`pubsub` by default). |
| Pub/sub delivery | `POST /events/ingest` | `EventIngestionController` — `[Route("events")]` + `[HttpPost("ingest")]` | CloudEvents intake; content types `application/json`, `application/cloudevents+json`. Delivery requires the startup enrollment and dedicated receiver token. The protected channel maps to one candidate tenant. |

The topic is resolved at startup from the `MEMORIES_EVENTSTORE_TOPIC` environment variable (constant `EventIngestionController.TopicEnvVar`); the component name `pubsub` is the constant `EventIngestionController.PubSubName`. Because delivery is a pub/sub operation rather than a service-invocation `method/*` operation, an ACL that allows or denies `method/*` operations does not control event delivery to `/events/ingest`.

For the deep routing semantics (CloudEvents envelope requirements, at-least-once + replay behaviour, publisher-trust mitigations) see [`../dev/eventstore-integration.md`](../dev/eventstore-integration.md) §1.3–§1.6, and for the deployment-config view (ports, env vars, component name) see [`./deployment-configuration.md`](./deployment-configuration.md#pubsub-event-intake-deployment-surface). This document publishes only the enumerated operation surface and does not duplicate those semantics.

## Health and infrastructure probes

The three health-probe paths below are mapped by `app.MapDefaultEndpoints()` on **both** the Server and the MCP host; their path constants live in `HealthEndpointPaths` (`src/Hexalith.Memories.ServiceDefaults/Health/HealthEndpointPaths.cs`). They are infrastructure probes, not part of the application operation surface, and a downstream `memories` ACL normally does not need to allow service invocation to them.

| Probe | Path | Constant | Semantics |
| :--- | :--- | :--- | :--- |
| Aggregate health | `/health` | `HealthEndpointPaths.Health` | Surfaces every registered health check. |
| Liveness | `/alive` | `HealthEndpointPaths.Alive` | Runs only checks tagged `live`. |
| Readiness | `/ready` | `HealthEndpointPaths.Ready` | Runs only checks tagged `ready`. |

See [`../dev/health-checks.md`](../dev/health-checks.md) for probe semantics and tag conventions.

## MCP transport surface (separate app-id)

The Memories MCP host (`src/Hexalith.Memories.Mcp/Program.cs`) exposes a single transport route `POST /mcp` (`app.MapMcp("/mcp").RequireAuthorization()`), a JWT-Bearer-authenticated Streamable HTTP endpoint serving the agent tools (`search_memory`, `ingest_content`, `traverse_relations`, `get_case_info`). It runs under the **separate** Dapr app-id `memories-mcp`, so an ACL for the `memories` app-id **must not** reference `/mcp`. The MCP host also maps the same `/health`, `/alive`, and `/ready` probes via `MapDefaultEndpoints()`. See [`../dev/mcp-server.md`](../dev/mcp-server.md).

## No `/process` operation exists

There is **no `/process` operation anywhere on the native Memories Server surface** — not in its `/api/v1/*` REST routes, pub/sub controller or framework routes. Domain-event intake still uses `POST /events/ingest`. The drift guard checks the native Server endpoints and scans route declarations across production host, controller, and Razor sources.

The separate `Hexalith.Memories.DomainService` executable hosts authoritative commands and replay for `memories-tenants`, `memories-cases` and `memories-memory-units` through the canonical EventStore SDK. Its independently authenticated SDK routes include `POST /process`, `POST /replay-state` and `POST /admin/operational-index-metadata`; they do not become native Server or pub/sub routes. Route the three exact domains to this host with version `v1`, and permit only the authenticated EventStore caller through deny-default Dapr ACLs and app-channel/workload authentication. The host executes the seven registered domain commands and their corresponding event contracts. Publishing and configuring this additional workload is an owner deployment prerequisite, independent of native REST route compatibility.

## The guarantee (rename = breaking-change-for-consumers)

The route templates, the pub/sub delivery and discovery routes, the topic env var, and the pub/sub component name above form an **operation-surface contract** for downstream ACL authors. Renaming or removing any `/api/v1/*` route, the `/events/ingest` delivery route, the `/dapr/subscribe` discovery route, the `MEMORIES_EVENTSTORE_TOPIC` env var, or the `pubsub` component name silently breaks every consumer ACL rule that targets the old operation, even though no C# member signature changed. Such a change is therefore a **breaking change for consumers** and must carry a breaking-change note. This mirrors the additive-only posture of the Story 18.1 [public-surface-stability contract](../dev/public-surface-stability.md) and the Story 18.2 [deployment-configuration contract](./deployment-configuration.md).

## Automated enforcement

A structure-aware drift-guard test protects this contract:
[`tests/Hexalith.Memories.Server.Tests/Deployment/RouteSurfaceContractTests.cs`](../../tests/Hexalith.Memories.Server.Tests/Deployment/RouteSurfaceContractTests.cs). It runs on every build in the Docker-free Server test project and enforces:

- **Forward tie (code → exact row), the core sync guard:** every registered application HTTP method and route pattern from the Production Server endpoint data source must be unique and appear exactly once as the normalized Method + path cell in the exact REST table.
- **Count tie:** the number of registered application `/api/v1/*` routes (currently **61**, excluding the separate Dapr health probe) must equal the REST table's data-row count — defending against silent omission, duplicate rows, and phantom rows.
- **Pub/sub constant tie (bidirectional):** the exact two-row pub/sub table is tied to `MapSubscribeHandler()`, `EventIngestionController.PubSubName`, `TopicEnvVar`, `[Route("events")]`, and `[HttpPost("ingest")]`.
- **Health constant tie:** the exact three-row health table binds each path cell to its adjacent `HealthEndpointPaths.Health` / `.Alive` / `.Ready` constant cell.
- **`/process` negative tie:** inspects registered native Server endpoints and recursively scans production C# and Razor route declarations. The owning section also records the dedicated EventStore SDK route.
- **MCP route tie (source-text):** reads `src/Hexalith.Memories.Mcp/Program.cs` and asserts it contains `MapMcp("/mcp")`, and that this document documents `/mcp` under the `memories-mcp` app-id.
- **Bounded narrative ties:** Dapr operation mapping, publish-via-DAPR, MCP, and `/process` claims must remain inside their exact owning sections.
- **Experimental marker tie (`HXL002`, code ↔ doc):** source still stamps the header, the REST section still names it, and exactly two complete `Handlers` rows retain their `Experimental (HXL002)` purpose cells.
- **Anti-corruption check:** rejects leaked `content`, `invoke`, `parameter`, or `tool_call` markup through the shared assertion-neutral helper.
- **Framework-emitted route tie:** `/dapr/subscribe` has no app-code route literal, so its exact table row is tied to the presence of `MapSubscribeHandler()` in `Program.cs`. Purpose text outside the two exact `HXL002` rows remains review-enforced.

## Deferred: OpenAPI document generation

AC2 permits "an OpenAPI document **or** a maintained route-surface doc". The repository has **no** OpenAPI/Swagger setup today (`AddOpenApi`, `MapOpenApi`, `AddSwaggerGen`, `UseSwagger`, Swashbuckle, and `Microsoft.AspNetCore.OpenApi` are all absent; no `openapi.json` exists). Standing up OpenAPI generation for 61 minimal-API endpoints plus the pub/sub controller is a larger, separable effort and is **explicitly deferred**. This story delivers the maintained route-surface contract and its drift guard only. The deferral is recorded as `MEM-3-OPENAPI` in [`../../_bmad-output/implementation-artifacts/deferred-work.md`](../../_bmad-output/implementation-artifacts/deferred-work.md); no follow-up story id is assigned yet.

## References

- Story 18.3 — Invocable Route and Operation Surface Publication (this contract).
- MEM-3 — Parties consumer integration intake (Sprint Change Proposal 2026-05-27): publish the real operation surface so the Parties ACL can replace the unverified `/process` placeholder; defer OpenAPI emission.
- [`./deployment-configuration.md`](./deployment-configuration.md) — sibling Story 18.2 operations contract (app-id, ports, env vars, pub/sub deployment surface).
- [`../dev/eventstore-integration.md`](../dev/eventstore-integration.md) §1.3–§1.6 — pub/sub broker wiring, routing config, route surface, and the `/process` refutation; the canonical home for event-intake routing semantics.
- [`../dev/experimental-apis.md`](../dev/experimental-apis.md) — the `HXL002` experimental diagnostic for the two `Handlers` routes.
- [`../dev/mcp-server.md`](../dev/mcp-server.md) — MCP `/mcp` transport surface and the four agent tools.
- [`../dev/health-checks.md`](../dev/health-checks.md) — health-probe semantics and tag conventions.
- [`../dev/public-surface-stability.md`](../dev/public-surface-stability.md) — companion Story 18.1 contract (host project / assembly / namespace name stability).
- `src/Hexalith.Memories.Server/Program.cs` plus `Endpoints/*Endpoints.cs` — the 59 `/api/v1/*` `app.MapX` route registrations; `MapDefaultEndpoints()`; middleware order `UseCloudEvents()` → `MapControllers()` → `MapSubscribeHandler()`.
- `src/Hexalith.Memories.EventStore/EventIngestionController.cs` — `[Route("events")]`, `[HttpPost("ingest")]`, `PubSubName`, `TopicEnvVar`.
- `src/Hexalith.Memories.ServiceDefaults/Health/HealthEndpointPaths.cs` — `/health`, `/alive`, `/ready` path constants.
- `src/Hexalith.Memories.Mcp/Program.cs` — `MapMcp("/mcp").RequireAuthorization()` and the MCP host `MapDefaultEndpoints()`.
- `tests/Hexalith.Memories.Server.Tests/Deployment/RouteSurfaceContractTests.cs` — the drift-guard test enforcing this contract.
