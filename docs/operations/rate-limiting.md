# Rate Limiting — Per-Tenant and Shared Provider Quotas

## Tenant work admission (Story 34.28)

The work budget counts units, not HTTP batch requests. It is separate from inbound
request quotas, extraction concurrency, embedding-provider quotas and lifecycle
permits. Authorize the tenant before reserving work. The tenant Dapr actor owns
operation references and fences. A separate deployment actor sees only opaque
partition and reservation handles, capacity class, and queue order. EventStore
remains the authority on ingestion acceptance. Dapr Workflow owns execution and
retry. The admission store does not hold document bytes, source URLs, queries,
credentials, or embeddings.

| Setting under `WorkAdmission` | Default |
| --- | ---: |
| `TenantPending` | 1,000 |
| `DeploymentPending` | 10,000 |
| `TenantRunning` | 32 |
| `DeploymentRunning` | 128 |
| `TenantInteractiveHeadroom` | 10 |
| `DeploymentInteractiveHeadroom` | 32 |
| `TenantIngestionHeadroom` | 4 |
| `DeploymentIngestionHeadroom` | 16 |
| `RetryAfterSeconds` | 1 |

Pending limits count all durable units, including single ingestion. Background
work cannot consume the reserved single-ingest or query slots. Single ingestion
can use its own reserved slots but cannot consume query-only headroom.
Interactive search refuses when running capacity is unavailable. It never waits in a durable queue, persists the
query, or changes the requested search axes or candidate depth. Eligible durable
work rotates by least-recently-served tenant, with FIFO ordering inside a turn.
A released slot can be granted to a waiting tenant before its next workflow poll.
When a search completes while other searches for the same tenant are waiting,
the worker can send their release and reserve requests in one actor call. Each
completed request waits for its own release confirmation. Each new search keeps
its original admission deadline. The deployment owner considers eligible queued
work at each release before granting slots to those new searches.
Dapr owns the retry timer. These defaults are not a measured SLO.

- `WORK_ADMISSION_BUSY` is a retryable capacity refusal before fan-out or
  irreversible acceptance. HTTP returns 429 with `Retry-After`. A directory
  response can be a partial refusal. Follow its `Location` to inspect previously scheduled
  files before resubmitting. A restore activity uses the existing workflow retry policy.
- If the admission state cannot be proved, do not assume there is room. For an
  uncertain ingestion handoff, keep the original operation and exact idempotency
  token. With the original tenant claim, use
  `GET /api/v1/ingest/{instanceId}?tenantId={tenantId}`. If the owned reference
  exists but workflow state is not confirmed, it returns
  `INGESTION_HANDOFF_UNCONFIRMED`. This is not proof of EventStore acceptance.
- A missing workflow or interrupted response is not proof the work was never
  dispatched. Do not clear capacity on a guess or substitute a new ID. Reconcile
  the EventStore operation and the original workflow. Fenced cleanup removes
  only the confirmed owned reservation. Termination alone does not establish that
  in-flight external work has stopped.
- Admit one file at a time for directory batches, one action per consistency
  repair unit, one restore re-index unit, and one live migration vector write
  at a time. Migration dry-run and rollback marker semantics are unchanged.
  Annotation ingestion's direct and child starts still execute the patched
  admission step before ingestion activities.

### Repeatable evidence

The real Dapr smoke tests drive the normal HTTP and workflow paths and check
projection completion, fenced capacity release, and control-tenant progress.
The deployment-opening canary fills all 80 default background running slots,
queues one real directory workflow in each of two tenants with local slots
available, and checks that interactive search still progresses. It then
releases two owned slots and measures the time until each queued workflow's
first persisted case-counter transition is observed. Both must start within five seconds
and reach indexed status. The `DeploymentOpening` output records only the
queue ordinal, class, effective ceiling, elapsed time, and terminal outcome.
This controlled opening verifies that the granted workflows reached their first persisted
product transition. The reference profile measures the quota transition bound throughout
its full mixed window.

Run from the repository root with the usual test Docker/Dapr prerequisites.
The artifact build must retain the fixture's repository-relative output layout.

```bash
mkdir -p artifacts
TMPDIR="$PWD/artifacts" run-with-temp bash -o pipefail -c '
  lane=Hexalith.Memories.IntegrationTests
  dotnet build "tests/$lane/$lane.csproj" --configuration Release --artifacts-path "$TMPDIR" -m:1 --nologo -v minimal &&
  DiffEngine_Disabled=true dotnet exec "$TMPDIR/bin/$lane/release/$lane.dll" \
    -class Hexalith.Memories.IntegrationTests.Ingestion.TenantWorkAdmissionIntegrationTests \
    -parallelMode none -noLogo -showLiveOutput
'
```

For the NFR13 reference profile, set `MEMORIES_ADMISSION_PACKET_PATH` to an
absolute path outside the disposable job and `MEMORIES_ADMISSION_SOURCE_REVISION`
to the tested revision (record any working-tree delta). Substitute the class
`Hexalith.Memories.IntegrationTests.Ingestion.TenantWorkAdmissionMixedProfileTests`.
Allow at least twenty minutes plus seeding and startup. The profile uses a
10,000-unit deterministic derived corpus, ten clients, 120 B requests/minute,
300 C repair candidates and a separate 120-file C directory batch. The fixture
uses 100,000 inbound HTTP permits per tenant per 60 seconds so query clients and
B status polling do not measure the ordinary ingress throttle. This does not
change production settings. Set `MEMORIES_ADMISSION_CALIBRATE=true` to smoke-test
setup with a 30-second solo window and a 90-second mixed window before the full run.
Calibration is never reference-load evidence. Both windows keep the normal telemetry
path and omit the integration-only processor that serializes every traced operation
to the test console. This does not disable the fixture's existing access-telemetry workload.

The packet identifies the fixed query sequence by `Corpus.QuerySequenceSha256`.
To reproduce the uppercase hexadecimal SHA-256 digest, join the fixture's `_queries`
entries in declaration order with one LF between entries, then hash the UTF-8 bytes.
[Reference profile fixture](../../tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantWorkAdmissionMixedProfileTests.cs)

The reference trace observes every committed deployment quota transition and
confirmation from the tenant owner on the fixture's single worker. It uses a
monotonic clock and the same tenant, deployment and priority limits as dispatch.
Timing starts as soon as a reserved unit has capacity, even before its first
workflow poll. If capacity closes before the unit receives a grant, that interval
ends and a later opening starts a new interval. After the grant, the clock keeps
running until the tenant owner commits the start. The packet includes intervals
still open or awaiting confirmation at cutoff. Total queue wait is reported
separately because it can include time when the unit had no capacity.

The packet separates latency, refusals, outcomes, and peak pending and running
occupancy by workload and class. Each comparison row records the PRD p95 target
and `1.10` mixed/solo ratio target alongside `SoloMeetsAbsoluteTarget`,
`MeetsAbsoluteTarget`, and `MeetsRatioTarget` without claiming Epic 35 latency
qualification; the reference assertion enforces zero interactive errors or
refusals, background throughput (`> 1,000` B completions, `>= 250` C repairs, and
all `120` C batch items), and the continuous `<= 5,000 ms` capacity-eligibility
bound across all durable classes. It exports no tenant identifiers, reservation
fences, URLs, credentials or query content from the trace. The trace is enabled
only in the disposable Development profile and cannot establish multi-worker
continuity or substitute for the separate restart tests. None of these runs
qualifies Epic 35.

## Inbound HTTP request quotas (Story 20.5)

The Memories Server registers ASP.NET Core inbound request limiting with the
`InboundRateLimiting` configuration section:

| Setting | Default | Production default | Description |
|---------|---------|--------------------|-------------|
| `InboundRateLimiting:PermitLimit` | `120` | `600` | Fixed-window permits per partition. |
| `InboundRateLimiting:WindowSeconds` | `60` | `60` | Fixed-window duration. |
| `InboundRateLimiting:QueueLimit` | `0` | `0` | Rejections are immediate; requests are not queued. |

Route/query API traffic is partitioned by authenticated and authorized tenant context, not by raw
caller-supplied route/query values. Body-bound ingest routes use the same tenant quota store after
body binding and tenant authorization. Tenant creation uses an authenticated-principal partition
because the target tenant may not exist yet. Health and Dapr infrastructure endpoints remain aligned
with their explicit anonymous policy.

Rejected requests return HTTP `429` with `ErrorResponse.Code = RATE_LIMIT_EXCEEDED` and emit the
`memories.rate.limit.rejections` counter tagged only by `tenant_id` and `error_code`.

## Embedding-provider admission (Stories 6.2, 23.3, and 23.5)

Each tenant has an `EmbeddingRateLimiterActor` (Actor ID = tenant ID). It enforces
the `RateLimitPerMinute` ceiling from `TenantEmbeddingConfig` (Story 1.7 / 5.5).
Configuration validation rejects a non-positive `RateLimitPerMinute` before admission
can use it. The actor state is independent per tenant. This outbound provider-admission
path is separate from the ASP.NET inbound HTTP limiter above.

Embedding activities read tenant embedding configuration through a process-local,
tenant-keyed cache. `Ingestion:EmbeddingConfigCache:CacheTtlSeconds` defaults to **30**
and is clamped to **1-300 seconds**. Each process retains at most
`MaxCacheEntries` entries per config/fusion-weight cache (default **10,000**, clamped
to **100-1,000,000**). The embedding-config `PUT` invalidates the current process
before rereading the actor; another server process can retain its prior value until
that process's TTL expires. The cache stores the configuration contract, including
the provider secret *name*, but never the resolved secret value.

`GenerateEmbeddingActivity` makes one actor admission call before its single provider
call. `GenerateChunkEmbeddingsActivity` makes one admission call before each bounded
provider batch (up to `Ingestion:Chunking:MaxChunksPerBatch`, default **32**, chunks per
call). Each admission supplies the cached current ceiling; the actor updates that
ceiling, consumes one token when admitted, and persists the tenant-scoped state before
the provider call. A ceiling change is therefore applied by that process on its first
admission after configuration refresh or invalidation.

## Natural-language embedding retry backpressure

`NaturalLanguage:RetryBackpressureEnabled` defaults to `false`. Leave it off until
all replicas run a version that supports classified permits and legacy retry
workers have drained. To transition, use `NaturalLanguage:RetryWorkerEnabled=false`
on the existing workers, let in-flight retry work settle, set the policy consistently
across the upgraded replicas, and then resume the workers. For rollback, pause and
drain retry work again, turn the policy off across all replicas, then resume the
legacy workers. Resolve any outstanding workflow scheduling obligations before
reintroducing old workers. Do not clear the shared retry queues or leases.

Single live embeddings and live chunk batches count toward the same provider
quota as queued retries, but only live permits drive retry backpressure. An
actor activation change or mixed use of classified and legacy permits leaves the
current window unclassified. Retry admission fails closed until the existing
window rolls over or is explicitly reset. A provider cooldown closes retry
admission without spending starvation debt. Live requests still use the same
tenant quota and provider Retry-After rules.

Redis coordinates one due retry decision per tenant across replicas. Above
80% live occupancy, the worker skips ten due ticks and then can commit at most
one eligible queued record, logging debug event 9174 when it commits. A normal
tick can inspect and process up to the configured batch size (bounded at 100),
with up to four tenants processed concurrently per replica. These are upper
bounds, not drain-rate guarantees. A short grant, active workflow, ambiguous
workflow submission, or provider cooldown can defer work. Backlog above
1,000 extends only that tenant's interval to five times baseline. Once the
backlog recovers, the next tick is eligible at the baseline measured from the
last tick start.

## Shared provider quota (Known Limitation)

If multiple tenants resolve `TenantEmbeddingConfig.ApiSecretKeyName` to the same
provider credential, their separate tenant actors do **not** coordinate the
provider-level quota. The effective provider quota is external configuration and must
be confirmed with that provider; this runbook does not assert a numeric provider
limit.

**Mitigation for MVP:** assign distinct `ApiSecretKeyName` values per tenant via the
operator secrets store. The per-tenant ceiling enforced by the actor is a *protection*,
not an *isolation*, when keys are shared.

A former Phase 3 sketch for a cross-tenant `SharedEmbeddingRateLimiterActor` is **not**
an approved current delivery commitment. Treat shared-key coordination as deferred
product work; do not expect that actor in the current tree.

## Provider 429 handling (Stories 6.2, 23.3, and 34.28)

The embedding transport resolves a provider HTTP 429's delta or HTTP-date to
an absolute UTC deadline. It does not truncate a date to whole remaining seconds
or clamp valid long waits to an hour. A missing or malformed header defaults to
30 seconds. The embedding activities persist the effective deadline with the
tenant's rate limiter actor. The shared HTTP transport checks the tenant's
persisted cooldown before issuing any provider request, including requests from
search, restore and live migration. A later shorter response cannot move an active
cooldown earlier. During the cooldown the actor denies a new embedding permit.

`IngestionWorkflow` uses that absolute value to wait on a Dapr durable timer,
including through worker restart. It preserves the legacy relative-seconds branch
for recorded activity failures from earlier workflow histories. Both raw chunk
embedding and natural-language embedding follow this rule. Local quota exhaustion
does not generate provider feedback. The workflow retains its existing bound of
five provider waits, separate from ordinary activity retries and compensation.

Use `EmbeddingCooldownWaiting` and `EmbeddingCooldownResumed` from the worker's
operational logs to compare deadline and observed resume UTC ticks. These new events
carry no input, tenant, credential, or provider response body. Restart exercises
must also observe the actual provider attempt time and reconcile the workflow outcome.

## Per-tenant CPU gate (Story 6.2)

`PerTenantConcurrencyGate` caps concurrent `ExtractContentActivity` and
`FetchUrlActivity` invocations per tenant. Prevents a tenant's batch from monopolizing
the Memories Server extraction threadpool.

### Configuration

| Setting | Default | Description |
|---------|---------|-------------|
| `Ingestion:PerTenantExtractionConcurrency` | `4` | Max concurrent extraction/fetch activities per tenant. |
| `Ingestion:ExtractionGateAcquireTimeoutSeconds` | `300` | Max time a queued activity waits before `TimeoutException`. |

### Operator tuning heuristic

- **Baseline:** `min(4, Environment.ProcessorCount / 2)` per tenant. Default 4 fits a
  typical 8-core dev/CI box with ~2 tenants.
- **Raise** when: (a) the Aspire dashboard shows `ExtractionGateContended` (event 6205)
  firing >10 /min for a tenant with CPU headroom (<60 % process CPU), OR (b) a
  single-tenant deployment where starvation is not a concern.
- **Lower** when: (a) multi-tenant deployment with PDF-heavy batches saturates CPU
  (>85 % sustained), OR (b) embedding provider 429s correlate with extraction spikes.
- **Upper bound:** `Environment.ProcessorCount` — beyond that you're just paying
  context-switching cost.

### Horizontal scale-out

The gate is **process-local**. Horizontal scale-out (distributed semaphore via actor or
Redis lock) is Phase 2. A server process restart resets the gate; in-flight DAPR
Workflow history replays, and activities re-acquire the fresh gate naturally.

## Jitter (Story 6.2)

`GenerateEmbeddingActivity` adds uniform-random jitter in `[0, 500)` ms before a
**retry** provider call, not on the first attempt. Retry detection is process-local and
tracked for at most one hour, keyed by workflow instance/task execution identity.
`GenerateChunkEmbeddingsActivity` does not apply this jitter. DAPR 1.17.6
`WorkflowRetryPolicy` has no jitter parameter, so the single-call jitter lives in the
activity rather than the retry policy.

Jitter is NOT applied to `ExtractContentActivity` / `FetchUrlActivity`: extraction is
CPU-bound locally (no thundering-herd risk), fetch hits arbitrary URLs already spaced
by the workflow retry schedule.

## Metrics and logs

Structured log events (Story 6.2):

| Event ID | Level | Name | Fields |
|----------|-------|------|--------|
| 6201 | Warning | `RateLimitExceededLocally` | `tenantId` |
| 6202 | Warning | `ProviderRateLimitReceived` | `tenantId`, `retryAfterSeconds` |
| 6203 | Information | `RateLimitActorUpdated` | `tenantId`, `remaining`, `windowStart` |
| 6204 | Debug | `ExtractionGateAcquired` | `tenantId`, `availableCount` |
| 6205 | Information | `ExtractionGateContended` | `tenantId`, `queueDepth` |
| 6206 | Warning | `ExtractionGateTimeout` | `tenantId`, `timeoutSeconds` |

OpenTelemetry metric counters for provider/extraction throttling are Epic 8 (Observability &
System Health). Inbound HTTP request rejections use the Story 20.5
`memories.rate.limit.rejections` counter described above.

## Related ingestion guidance

- [Failure recovery and re-ingestion](./failure-recovery.md)
- [Directory ingestion](./directory-ingestion.md)
- [Ingestion workflow determinism (contributor)](../dev/ingestion-workflow-determinism.md)

## Access-telemetry lifecycle obligation

Story 20.5's inbound per-tenant quota behavior is complete and unchanged. Rate
limiting neither supplies nor closes access-telemetry retention. The residual
`20.5-A41-ACCESS-TELEMETRY-RETENTION` is resolved by accepted debt (DW-17, 2026-11-01), not
closed as qualified; see [Access Telemetry Lifecycle Operations](./access-telemetry-lifecycle.md).
A qualified closure still needs the parked Production qualification campaign (DW-730);
scheduling, documentation, static manifests, or quota tests cannot discharge it.
