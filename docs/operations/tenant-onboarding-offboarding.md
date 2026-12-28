# Tenant Onboarding and Offboarding

## Purpose and scope

Owner: tenant lifecycle operations. Review cadence: quarterly and after route, authorization, tenant
workflow, embedding configuration, deletion cleanup, export/restore, or CLI-surface changes. Last
verified: 2026-07-14 at repository revision
`1553ee6708f644f3a4bc3638d3aaceed682b2371`.

This runbook executes the current authenticated, asynchronous tenant lifecycle contract. It covers one
tenant's registry entry, physical Redis indexes/prefixes, FalkorDB graph, tenant state, provider/secret
references, quota, canary, and handoff/retirement evidence. Backend capacity and lifecycle mistakes can
affect all tenants, so the platform operator must confirm shared-backend headroom and isolation.

The shipped CLI supports tenant listing only. Create, provision-status, verify, delete, and
deletion-status operations use the REST paths in `MemoriesRoutes`. The typed REST client supports
`CreateTenantAsync(tenantId, displayName, cancellationToken)` but has no dimensions parameter; it sends
the contract default of 768. Use the REST body when another dimension is required.

## Prerequisites and authorization

- Onboarding approvals: tenant/business owner, identity owner for claim mapping, platform/data owner for
  capacity and dimensions, and provider/secret owner for quota and secret references.
- Offboarding approvals: tenant/business owner, retention/legal owner, data owner, identity/secret owner,
  and platform operator. Record retention, export destination, deletion window, and rollback limits.
- Use the approved bearer/OIDC flow. Supply `OPERATOR_TOKEN` for onboarding with an operator granted
  `TenantProvisioning` in the current artifact and carrying zero tenant claims. Use tenant-free
  operator tokens with `TenantVerification` for isolation checks and `TenantDeletion` for deletion.
  Supply `TOKEN` with the matching tenant claim for registry reads, the canary and deletion status.
  Keep credentials out of shell history and evidence.
- Initialize the non-secret scope and require the tenant bearer.

  ```bash
  set -euo pipefail
  MEMORIES_BASE_URL="${MEMORIES_BASE_URL:-https://memories.example.invalid}"
  MEMORIES_BASE_URL="${MEMORIES_BASE_URL%/}"
  TENANT_ID="${TENANT_ID:-tenant-canary}"
  DISPLAY_NAME="${DISPLAY_NAME:-Tenant Canary}"
  VECTOR_DIMENSIONS="${VECTOR_DIMENSIONS:-768}"
  POLL_INTERVAL_SECONDS="${POLL_INTERVAL_SECONDS:-5}"
  POLL_DEADLINE_SECONDS="${POLL_DEADLINE_SECONDS:-900}"
  : "${TOKEN:?TOKEN must be supplied by the approved identity flow}"
  case "$TENANT_ID" in
    ''|*[!A-Za-z0-9-]*) printf 'invalid tenant id\n' >&2; exit 1 ;;
  esac
  printf 'base=%s tenant=%s dimensions=%s\n' "$MEMORIES_BASE_URL" "$TENANT_ID" "$VECTOR_DIMENSIONS"
  ```

- Validate `VECTOR_DIMENSIONS` against the selected provider/model and the accepted range 1–4096.
- Confirm physical capacity/quota, tenant ID/claim mapping, external Secret reference ownership, and no
  conflicting tenant/graph/index before create.
- Tenant delete is destructive and non-reversible without retained export/backup. Stop when approvals,
  original scope, backup consistency, workflow state, or cross-tenant reference ownership is uncertain.

## Signals and evidence

Retain the sanitized request scope, HTTP status/`Location`, workflow instance ID/runtime status/output,
registry state, embedding provider/model/dimensions and secret *reference*, isolation verification,
index/graph evidence, canary ingest/search results, queue/error/telemetry evidence, and handoff or deletion
approvals. Redact bearer tokens, Secret values/manifests, content, users, and unrelated tenant data.

Canonical lifecycle paths:

| Operation | Method and path | Success contract |
|---|---|---|
| Create | `POST /api/v1/tenants` | `202 Accepted`, provisioning workflow status `Location` |
| Provision status | `GET /api/v1/tenants/{tenantId}/provision-status/{instanceId}` | workflow state; poll to terminal completion |
| Independent tenant state | `GET /api/v1/tenants/{tenantId}` | tenant `status` must be `Active` before handoff |
| Isolation verify | `POST /api/v1/tenants/{tenantId}/verify` | all required checks pass |
| Delete | `DELETE /api/v1/tenants/{tenantId}` | `202 Accepted`, deletion workflow status `Location` |
| Deletion status | `GET /api/v1/tenants/{tenantId}/deletion-status/{instanceId}` | available only while the registry entry exists |

An initial 202 proves scheduling, not completion. Successful deletion removes the registry entry, so
subsequent deletion-status and tenant requests can return `404 TENANT_NOT_FOUND`. There is no durable
`Deleted` tenant state to await.

## Procedure

### Onboarding

1. Record identity-to-tenant claim mapping, provider/model/dimensions, secret reference, provider quota,
   shared capacity, retention owner, and expected physical index/graph names.
2. Submit the exact create contract. Capture headers and body in an access-controlled temporary
   location. Use a canonical lowercase tenant ID of 1–64 characters with an alphanumeric first and
   last character. The tenant registry reserves `index`. Require the current `202 Accepted` contract
   and use the server-returned `Location`.

   ```bash
   : "${OPERATOR_TOKEN:?OPERATOR_TOKEN must be supplied by the approved operator identity flow}"
   [[ "$TENANT_ID" =~ ^[a-z0-9]([a-z0-9-]{0,62}[a-z0-9])?$ ]] || {
     printf 'invalid tenant provisioning id\n' >&2
     exit 1
   }
   RESPONSE_HEADERS="$(mktemp)"
   RESPONSE_BODY="$(mktemp)"
   trap 'rm -f "$RESPONSE_HEADERS" "$RESPONSE_BODY"' EXIT HUP INT TERM
   HTTP_STATUS="$(
     jq -n --arg tenantId "$TENANT_ID" --arg displayName "$DISPLAY_NAME" \
       --argjson vectorDimensions "$VECTOR_DIMENSIONS" \
       '{tenantId:$tenantId,displayName:$displayName,vectorDimensions:$vectorDimensions}' \
       | curl -sS -X POST "$MEMORIES_BASE_URL/api/v1/tenants" \
           -H "Authorization: Bearer $OPERATOR_TOKEN" -H 'Content-Type: application/json' \
           --data-binary @- -D "$RESPONSE_HEADERS" -o "$RESPONSE_BODY" \
           --write-out '%{http_code}'
   )"
   test "$HTTP_STATUS" = 202 || { printf 'tenant create returned HTTP %s\n' "$HTTP_STATUS" >&2; exit 1; }
   WORKFLOW_ID="$(jq -er '.workflowInstanceId | select(type == "string" and length > 0)' "$RESPONSE_BODY")"
   RETURNED_LOCATION="$(awk 'tolower($1) == "location:" { sub(/\r$/, "", $2); print $2; exit }' "$RESPONSE_HEADERS")"
   EXPECTED_LOCATION="/api/v1/tenants/$TENANT_ID/provision-status/$WORKFLOW_ID"
   test "$RETURNED_LOCATION" = "$EXPECTED_LOCATION" || { printf 'unexpected provisioning Location\n' >&2; exit 1; }
   STATUS_URL="$MEMORIES_BASE_URL$RETURNED_LOCATION"
   printf 'tenant=%s workflow=%s statusUrl=%s\n' "$TENANT_ID" "$WORKFLOW_ID" "$STATUS_URL"
   ```

3. Poll the returned Location with the initiating operator bearer to a bounded deadline. Durable
   start evidence can take a moment to become readable. Retry an initial 403 only at this exact
   returned URL and only within the polling deadline. Once a status read succeeds, require 200 for
   each subsequent read. Use `isWorkflowCompleted` to identify a terminal run and check its
   `provisioningStatus` before proceeding.

   ```bash
   POLL_DEADLINE_EPOCH=$(( $(date +%s) + POLL_DEADLINE_SECONDS ))
   STATUS_VISIBLE=false
   while :; do
     POLL_REMAINING=$(( POLL_DEADLINE_EPOCH - $(date +%s) ))
     test "$POLL_REMAINING" -gt 0 || { printf 'provision polling timed out\n' >&2; exit 1; }
     HTTP_STATUS="$(curl -sS --max-time "$POLL_REMAINING" "$STATUS_URL" \
       -H "Authorization: Bearer $OPERATOR_TOKEN" -o "$RESPONSE_BODY" --write-out '%{http_code}')"
     POLL_REMAINING=$(( POLL_DEADLINE_EPOCH - $(date +%s) ))
     test "$POLL_REMAINING" -gt 0 || { printf 'provision polling timed out\n' >&2; exit 1; }
     if [ "$HTTP_STATUS" = 200 ]; then
       STATUS_VISIBLE=true
       WORKFLOW_COMPLETE="$(jq -er '.isWorkflowCompleted | tostring | select(. == "true" or . == "false")' "$RESPONSE_BODY")"
       if [ "$WORKFLOW_COMPLETE" = true ]; then
         PROVISIONING_STATUS="$(jq -r '.provisioningStatus // "unavailable"' "$RESPONSE_BODY")"
         test "$PROVISIONING_STATUS" = active || {
           printf 'provisioning ended with outcome %s\n' "$PROVISIONING_STATUS" >&2
           exit 1
         }
         break
       fi
     elif [ "$HTTP_STATUS" != 403 ] || [ "$STATUS_VISIBLE" = true ]; then
       printf 'provision status returned HTTP %s\n' "$HTTP_STATUS" >&2
       exit 1
     fi
     sleep "$(( POLL_INTERVAL_SECONDS < POLL_REMAINING ? POLL_INTERVAL_SECONDS : POLL_REMAINING ))"
   done
   ```

   A completed run can report `failed` or `compensationFailed`. To inspect the failed step and cleanup
   details, use the authorized Dapr management client to read the exact workflow from the accepted
   Location. Decode `properties["dapr.workflow.output"]` from `GET /v1.0/workflows/dapr/{instanceId}`.
   Confirm the output's tenant ID and use its `message` and `compensatedAxes` to guide the tenant backend
   inventory. Verify the resulting backend state before the initiating operator retries. For
   `compensationFailed`, keep the tenant disabled and record which resources remain. Use the
   authenticated DELETE lifecycle when permanent retirement is intended. Verify registry, index, graph,
   and state absence before onboarding with a new tenant identity.
4. Use the matching tenant bearer to verify the registry state is `active`.

   ```bash
   curl -fsS "$MEMORIES_BASE_URL/api/v1/tenants/$TENANT_ID" \
     -H "Authorization: Bearer $TOKEN" | jq -e '.status == "active"'
   rm -f "$RESPONSE_HEADERS" "$RESPONSE_BODY"
   trap - EXIT HUP INT TERM
   ```

5. Configure/verify provider, model, dimensions, secret-store reference, allowed-secret scope, and
   provider quota through [Embedding Providers](./embedding-providers.md). Never send a secret value in
   tenant configuration.
6. Run tenant isolation verification with the verification operator bearer and require every result to pass.

   ```bash
   : "${VERIFY_TOKEN:?Supply the TenantVerification operator bearer}"
   curl -fsS -X POST "$MEMORIES_BASE_URL/api/v1/tenants/$TENANT_ID/verify" \
     -H "Authorization: Bearer $VERIFY_TOKEN" | jq -e '.allPassed == true'
   ```

7. Create an approved canary case, ingest a non-sensitive canary through the canonical routes, poll its
   workflow, and verify syntactic/semantic/hybrid search plus graph behavior when applicable. Verify
   tenant-scoped telemetry, rate-limit/quota behavior, queue progress, and absence from a control tenant.
8. Hand off the tenant ID, owner, identity mapping, dimensions/provider/secret reference, quota,
   capacity assumptions, canary results, dashboards/runbooks, escalation contacts, and review cadence.


### Recover an interrupted provisioning projection

When the workflow is waiting on durable state, restore the EventStore and Dapr state dependencies.
Use authenticated Dapr workflow management to read the original workflow ID from the accepted
Location. Read `properties["dapr.workflow.custom_status"]` from
`GET /v1.0/workflows/dapr/{instanceId}` and decode the JSON string. A waiting run reports
`AwaitingProjectionRetry:<phase>:<round>`, where the phase is `Initialize`, `Active`,
`Failed`, `CompensationFailed`, or `RemoveGrant`. A pending slot lookup or an already approved reconciliation can
also wait on `ReadMutation-<phase>-<mutation-round>` or
`ReconcileMutation-<phase>-<mutation-round>`, where the phase identifies the terminal status or
the pending compensation activity. [Dapr workflow API reference](https://v1-19.docs.dapr.io/reference/api/workflow_api/)

Set `RETRY_MARKER` to that exact decoded value and raise the event on the original instance.
Use the deployment's authorized Dapr management credentials.

```bash
dapr workflow raise-event "$WORKFLOW_ID/RetryTenantProvisioningProjection" \
  --kubernetes --namespace "$DAPR_NAMESPACE" --app-id "$DAPR_APP_ID" \
  --input "$(jq -cn --arg marker "$RETRY_MARKER" '$marker')"
```

For self-hosted Dapr, omit the Kubernetes and namespace flags. Retain the original workflow history.
The event retries only the pending registry activity under the existing owner. Poll the returned
Location with the initiating operator bearer and verify the projected registry state with the tenant
bearer. If the run reports another waiting round, recheck both dependencies and use the new marker.

#### Reconcile an unresolved backend mutation

`AwaitingMutationReconciliation:<phase>:<round>:<token>` identifies a backend mutation
whose outcome the workflow could not establish. The phase names a terminal status or the blocked
compensation activity. The tenant stays `Provisioning` and cannot start a successor while the slot
is held. Use authorized Dapr management to confirm the exact application, namespace, workflow
instance, tenant, phase, round, and current custom status.

1. Establish that each delivery that could hold this slot has stopped executing and all Redis or
   FalkorDB commands it issued or queued have settled. Check worker activity and backend execution
   records. If a worker is unreachable, use the platform's worker and backend controls to quiesce
   its write authority and verify that no outstanding command can still commit. Workflow status,
   client timeout, or process termination alone cannot establish that the backend is quiescent.
2. Reconcile only the resources of the bound tenant against the pending phase. Inspect
   the syntactic index, the raw and natural-language vector indexes and aliases, the NL retry
   coverage marker written during syntactic provisioning, and the tenant graph as applicable.
   Check for partly completed creates or drops, preserve pre-existing data, and verify any repairs
   before continuing. For `Active`, confirm every required axis, including index schema and tenant
   scope. For `Failed`, confirm the interrupted or compensated writes leave the tenant safe for
   an authorized retry. For `CompensationFailed`, record residual resources and their disposition
   before permitting repair. During a compensation phase, verify the interrupted operation's effects
   and leave the known resources safe for the pending cleanup activities. Keep the slot held if
   quiescence or a safe outcome remains uncertain.
3. Read the Dapr custom status again. When it still matches the reconciled tenant, run, phase, round,
   and token, set `RECONCILIATION_MARKER` to the exact decoded string and raise the dedicated event
   on the original instance. Handle this marker in workflow management only.

   ```bash
   dapr workflow raise-event "$WORKFLOW_ID/ReconcileTenantProvisioningMutation" \
     --kubernetes --namespace "$DAPR_NAMESPACE" --app-id "$DAPR_APP_ID" \
     --input "$(jq -cn --arg marker "$RECONCILIATION_MARKER" '$marker')"
   ```

   For self-hosted Dapr, omit the Kubernetes and namespace flags. The activity compares the exact
   token and recorded phase before clearing the slot. The workflow resumes the pending compensation
   activity or terminal projection. A new marker requires a fresh check
   of the worker and backend outcome. A subsequent `AwaitingProjectionRetry` marker follows the
   dependency recovery procedure above.


### Graph isolation evidence boundary

`GraphIsolation` is structural database-existence evidence only: the runtime verifier confirms that
the tenant-named database appears in `GRAPH.LIST`; it does not query graph content. Independent
execution of the real-backend method
`TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes`, which
seeds colliding graph identifiers for two tenants and traverses each through its authenticated tenant
context, is required for content-isolation evidence. From the repository root, build the integration
assembly first:

```bash
dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --disable-build-servers -m:1 /nr:false
```

The cited proof provisions a full real Aspire/FalkorDB topology, typically takes several
minutes, and requires a container runtime. It deletes both fixture tenants through the
tenant lifecycle API and verifies that their graph databases and search indexes are gone.
If Dapr placement and scheduler are not exposed at the CLI defaults (`localhost:50005` and
`localhost:50006`), discover the active local service endpoints from the local Dapr or container
runtime configuration and export them before running the proof:

```bash
export MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS=<active-placement-host:port>
export MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS=<active-scheduler-host:port>
```

Then run the exact proof invocation:

```bash
DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes
```

Record this result separately from the authenticated canary traversal in onboarding step 7. Neither a successful
`GRAPH.LIST` lookup nor an onboarding canary substitutes for the two-tenant collision proof.

### Offboarding

1. Freeze new intake/publishers and require every in-flight workflow to reach a terminal state, or execute
   an explicitly approved cancellation/disposition that prevents late writes. Merely recording active
   workflows is not a deletion boundary. Inventory cross-tenant graph/domain references; deletion does
   not remove references owned by another tenant automatically.
2. Obtain retention/legal and stakeholder approval. Produce a tenant logical export and a physically
   consistent paired Redis/FalkorDB backup per [Backup and Restore](./backup-restore.md). Verify both
   before deletion.
3. Submit deletion and retain the returned `Location` and workflow ID. Use the same operator
   identity and tenant on every retry.

   ```bash
   : "${DELETE_TOKEN:?Supply the TenantDeletion operator bearer}"
   DELETE_HEADERS="$(mktemp)"
   DELETE_BODY="$(mktemp)"
   trap 'rm -f "$DELETE_HEADERS" "$DELETE_BODY"' EXIT HUP INT TERM
   HTTP_STATUS="$(curl -sS -X DELETE "$MEMORIES_BASE_URL/api/v1/tenants/$TENANT_ID" \
     -H "Authorization: Bearer $DELETE_TOKEN" -D "$DELETE_HEADERS" -o "$DELETE_BODY" \
     --write-out '%{http_code}')"
   test "$HTTP_STATUS" = 202 || { printf 'tenant delete returned HTTP %s\n' "$HTTP_STATUS" >&2; exit 1; }
   WORKFLOW_ID="$(jq -er '.workflowInstanceId | select(type == "string" and length > 0)' "$DELETE_BODY")"
   RETURNED_LOCATION="$(awk 'tolower($1) == "location:" { sub(/\r$/, "", $2); print $2; exit }' "$DELETE_HEADERS")"
   EXPECTED_LOCATION="/api/v1/tenants/$TENANT_ID/deletion-status/$WORKFLOW_ID"
   test "$RETURNED_LOCATION" = "$EXPECTED_LOCATION" || { printf 'unexpected deletion Location\n' >&2; exit 1; }
   STATUS_URL="$MEMORIES_BASE_URL$RETURNED_LOCATION"
   printf 'tenant=%s workflow=%s statusUrl=%s\n' "$TENANT_ID" "$WORKFLOW_ID" "$STATUS_URL"
   ```

4. Poll deletion status only while the registry entry exists, using the same bounded interval/deadline.
   A `404 TENANT_NOT_FOUND` ends polling only when the structured error code matches; it starts the
   independent absence checks and is not completion by itself:

   ```bash
   POLL_DEADLINE_EPOCH=$(( $(date +%s) + POLL_DEADLINE_SECONDS ))
   while :; do
     HTTP_STATUS="$(curl -sS "$STATUS_URL" -H "Authorization: Bearer $TOKEN" \
       -o "$DELETE_BODY" --write-out '%{http_code}')"
     if test "$HTTP_STATUS" = 404; then
       jq -e '.code == "TENANT_NOT_FOUND"' "$DELETE_BODY" >/dev/null
       break
     fi
     test "$HTTP_STATUS" = 200 || { printf 'deletion status returned HTTP %s\n' "$HTTP_STATUS" >&2; exit 1; }
     RUNTIME_STATUS="$(jq -er '.runtimeStatus | if type == "number" then tostring else . end' "$DELETE_BODY")"
     case "$RUNTIME_STATUS" in
       Completed|3) break ;;
       Failed|5|Canceled|6|Terminated|7)
         printf 'delete workflow stopped in %s\n' "$RUNTIME_STATUS" >&2; exit 1 ;;
     esac
     test "$(date +%s)" -lt "$POLL_DEADLINE_EPOCH" || { printf 'deletion polling timed out\n' >&2; exit 1; }
     sleep "$POLL_INTERVAL_SECONDS"
   done
   ```

   Treat a surviving registry state of `Failed` or `CompensationFailed` as incomplete; after diagnosis,
   re-trigger the same DELETE route, whose current workflow is idempotent/resumable across already-cleaned
   axes.
5. A `404 TENANT_NOT_FOUND` from the status route is expected after successful registry removal but is
   not sufficient evidence. Never wait for a `Deleted` state. Verify all of the following independently:

   - `GET /api/v1/tenants/{tenantId}` returns `404 TENANT_NOT_FOUND` and tenant list omits the ID;
   - RediSearch/Vector active, staging, previous, and natural-language indexes/aliases for the tenant
     are absent;
   - read-only Redis scans find no `{tenantId}:mu:*`, `{tenantId}:vec:*`, `{tenantId}:vecnl:*`, legacy
     `{tenantId}:vec:nl:*`, `{tenantId}:case:*`, `dedup:{tenantId}:*`,
     `{tenantId}:eventstore:*`, `{tenantId}:embedding-migration:*`, `{tenantId}:failed-unit:*`,
     `{tenantId}:failed-unit-delivery:*`, `{tenantId}:failed-unit-claim:*`, `{tenantId}:memories:projection-revision:*`,
     `{tenantId}:memories:projection-keys:*`, or `{tenantId}:memories:projection:*` keys.
     The last three checks cover revision guards, unit inventories and sibling pairs even if the
     tenant ownership set is missing. Verify hashed producer records and payload erasure separately.
   - `GRAPH.LIST` omits the tenant graph and workflow deletion evidence records graph/state/registry
     cleanup;
   - an authorized stale tenant request is denied/not found and cannot search or mutate data; and
   - a control tenant remains operational and isolated.

6. Reconcile external cross-tenant references with their owners. Only after deletion verification,
   retire externally managed Kubernetes/Dapr/provider secret material and identity/quota assignments.
7. Record the export/backup retention disposition, deletion workflow/result, independent absence
   evidence, stale-access denial, external secret retirement, unresolved cross-references, and approvers.

Telemetry and ordinary access logs are operational evidence, not automatically a tamper-evident
compliance/audit record. Preserve any compliance evidence through the organization's approved system.

## Verification and evidence

Onboarding is complete only when workflow success, independent `Active`, provider/dimensions/secret
reference, physical isolation, canary ingest/search, telemetry, quota, capacity, control-tenant denial,
and handoff evidence all pass. Offboarding is complete only after accepted deletion, independent
registry/index/graph/state absence, stale-access denial, retained recovery evidence, cross-reference
disposition, and post-verification secret retirement.

Record actual UTC times and results; do not turn pending workflow, missing telemetry, a 202, or a 404
alone into success. Retain redacted HTTP statuses/locations, workflow IDs/states, isolation results,
index/graph/state inventories, canary/control results, backup identities, approvals, and ownership
handoff/retirement evidence.

## Rollback, recovery, and stop conditions

- Onboarding: stop before handoff if provisioning is non-terminal, tenant is not independently Active,
  dimensions/provider/indexes disagree, isolation fails, provider quota is insufficient, or canary/
  control tests fail. A `Failed` tenant may use the supported provisioning retry only after compensation
  evidence is complete. A `CompensationFailed` tenant requires orphan-axis inventory and supported DELETE
  cleanup only for permanent retirement, with full absence verification.
- Offboarding before DELETE: unfreeze intake only if approvals and the tenant owner cancel the change.
- After DELETE, keep the retired identity and intake disabled. Preserve erasure evidence independently of recovery media. Review a suspect backup only in an isolated recovery environment with intake disabled. Older exports and snapshots must never rehydrate this tenant, including during an all-tenant disaster recovery. Follow the [restore stop conditions](./backup-restore.md#rollback-and-stop-conditions) when its status is uncertain.
- Failed/compensation-failed deletion: preserve the workflow ID and cleaned-axis evidence, fix the
  blocking dependency, and re-trigger DELETE through the idempotent recovery path.

Stop immediately on tenant-scope ambiguity, missing/invalid backup, cross-tenant data suspicion,
unexpected surviving data, control-tenant regression, or a request to delete external secrets before
absence verification.

## Escalation evidence

Provide lifecycle/change ID, tenant and owner, revision/image/config, identity mapping, dimensions/
provider/secret reference (never the value), quota/capacity evidence, HTTP statuses/locations, workflow
IDs/states/output, registry/index/graph/state evidence, canary/control results, export and paired-backup
identities, cross-reference findings, approvals, stop point, and requested decision. Redact credentials,
content, user identities, and unrelated tenants.

## Related runbooks and sources

- [Route Surface](./route-surface.md)
- [Deployment Configuration](./deployment-configuration.md)
- [Embedding Providers](./embedding-providers.md)
- [Rate Limiting](./rate-limiting.md)
- [Capacity Planning](./capacity-planning.md)
- [Backup and Restore](./backup-restore.md)
- [Disaster Recovery](./disaster-recovery.md)
- [Incident Response](./incident-response.md)
- [Index Rebuild](./index-rebuild.md)
- [Telemetry](../dev/telemetry.md)
- [`MemoriesRoutes`](../../src/Hexalith.Memories.Contracts/V1/MemoriesRoutes.cs)
- [`TenantLifecycleEndpoints`](../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs)
