# Capacity Planning

## Purpose and scope

Owner: platform operations. Review cadence: quarterly and after any embedding model, index schema,
resource request, persistence, or topology change. Last source and procedure verification: 2026-07-15
against repository revision `ca0a6266598e0f4231e2ff332d0e2131bfda75c6`.

This runbook provides the measurement-first sizing method required by NFR14. It applies to one
tenant, a representative case/corpus, Redis Stack, FalkorDB, workflow/state data, and the Server/MCP
workloads. The blast radius of measurement load is the selected tenant and shared backend capacity;
an overloaded single-replica backend can affect all tenants. Run a production measurement only with
the tenant owner and platform operator's approval and within an agreed load window.

The committed Kubernetes values are bootstrap configuration, not capacity recommendations:

| Workload | CPU request / limit | Memory request / limit | Durable volume |
|---|---:|---:|---:|
| Server application | 500m / 2 | 512Mi / 2Gi | none |
| Server Dapr sidecar | 250m / 1 | 256Mi / 512Mi | none |
| MCP application | 100m / 500m | 128Mi / 512Mi | none |
| MCP Dapr sidecar | 100m / 500m | 128Mi / 256Mi | none |
| Redis Stack | 500m / 2 | 1Gi / 4Gi | 20Gi |
| FalkorDB | 500m / 2 | 1Gi / 4Gi | 10Gi |

The source is [`deploy/kubernetes/base`](../../deploy/kubernetes/base/), including the application
Deployments and backend StatefulSets. No HorizontalPodAutoscaler is committed. Redis Stack and
FalkorDB each run one replica; the topology must not be projected as linearly scalable or highly
available without measured evidence and a separately reviewed architecture change.

## Prerequisites and authorization

- Approvals: tenant owner for representative data/load, platform operator for cluster/backend
  observation, and capacity owner for any scale action.
- Use a representative tenant with known vector dimensions, content-size distribution, case/edge
  density, and chunk count. Do not use another tenant's data as a proxy.
- Confirm the namespace, pod names, index names, and non-secret scope before collection:

  ```bash
  NAMESPACE=hexalith-memories
  TENANT_ID="${TENANT_ID:-capacity-canary}"
  REDIS_POD=redis-stack-0
  FALKORDB_POD=falkordb-0
  SYNTACTIC_INDEX="${TENANT_ID}:memories:idx"
  RAW_ACTIVE_INDEX="${TENANT_ID}:memories:vec:active"
  NL_ACTIVE_INDEX="${TENANT_ID}:memories:vec:nl:active"
  RUN_ID="$(date -u +%Y%m%dT%H%M%SZ)"
  printf 'namespace=%s tenant=%s run=%s\n' "$NAMESPACE" "$TENANT_ID" "$RUN_ID"
  ```

- Confirm the in-container `REDIS_PASSWORD` and `FALKORDB_PASSWORD` references exist without printing
  their values. Do not read Secret manifests into logs; base64 is encoding, not encryption.
- Establish an observation window that includes normal load, the representative ingestion load, and
  at least one scheduled or safely induced persistence rewrite. Do not induce a rewrite during an
  incident or when write headroom is already constrained.
- Destructive steps: none are required. Scaling, PVC expansion, model changes, eviction-policy
  changes, index replacement, and data deletion are outside this measurement procedure and require a
  separate approved change.

### Pre-provision reference coefficient

Use the committed synthetic corpus at
[`tests/Hexalith.Memories.Benchmarks/Data/synthetic-corpus.json`](../../tests/Hexalith.Memories.Benchmarks/Data/synthetic-corpus.json)
as the repository reference input. It contains 35 units at 768 dimensions. On 2026-07-15 it was loaded
into the pinned Redis Stack image and the production syntactic, raw HNSW, and natural-language HNSW
schema shapes at revision `ca0a6266598e0f4231e2ff332d0e2131bfda75c6`. The deterministic reference
used one raw and one NL vector per unit, reused the committed vector bytes for both vector families,
used corpus content as the synthetic NL description, and used empty metadata. It is synthetic evidence,
not a production result.

| Reference measurement | Result |
|---|---:|
| Content bytes, average / p50 / p95 | 332 / 340 / 403 |
| Syntactic hash bytes, average / p50 / p95 | 947 / 950 / 988 |
| Raw vector hash bytes per stored vector | 3,928 |
| NL vector hash bytes, average / p50 / p95 | 4,303 / 4,320 / 4,384 |
| Raw / NL HNSW bytes per indexed vector at 35 vectors | 96,470 / 96,470 |
| Other index bytes per source unit | 10,367 |
| Observed allocator/global residual per source unit | 43,160 |
| Aggregate `used_memory` delta / reference unit | 255,645 bytes |

For an initial estimate, let `U` be source units, `R` stored raw chunk vectors, and `N` stored NL vectors:

```text
reference Redis bytes = (54,474 × U) + (100,398 × R) + (100,773 × N)
```

This coefficient is reusable only as a conservative bootstrap anchor for the pinned image, 768 dimensions,
the current field sets, and content/metadata no larger than the reference distribution. It includes the
small-corpus HNSW allocation and must not be presented as a linear scale guarantee. For another dimension,
schema, chunk/vector ratio, metadata distribution, Redis image, or migration target, run the representative
measurement below before customer-tenant approval. Add measured workflow/state, persistence rewrite,
FalkorDB, backup/replication, and policy headroom separately. If no valid coefficient exists for the proposed
shape, stop provisioning rather than substituting another tenant's data or the float32 lower bound.

### Tenant content-store measurement · 21 November 2026

Story 34.58 will charge logical bytes of live tenant-owned content. This synthetic measurement exercised the existing four-argument `DaprWorkflowPayloadStore` with its Redis ownership ledger, the default `ContentChunker`, Dapr 1.19.1, and the Redis Stack image pinned in the deployment manifest. It used a disposable instance and a single synthetic tenant. It measured the claim-check store before cleanup. [Payload writer](../../src/Hexalith.Memories.Server/Ingestion/DaprWorkflowPayloadStore.cs) · [Image pin](../../deploy/kubernetes/base/redis-statefulset.yaml)

| Input, cumulative | Live payload records | Logical payload bytes | Redis key memory, bytes |
| --- | ---: | ---: | ---: |
| 35 reference units | 140 | 142,473 | 399,095 |
| Plus one 1 MiB text unit | 416 | 3,778,697 | 6,126,815 |
| After replaying every write for the same large unit | 416 | 3,778,697 | 6,124,767 |

**Reproduction.** At Memories `45fb2308`, use the [35-unit fixture](../../tests/Hexalith.Memories.Benchmarks/Data/synthetic-corpus.json), Git blob `f696480d5304675552634ffa6059152636a04362`. Use the fixture IDs and a single tenant, `capacity-canary`. For each input, write its UTF-8 text as source bytes (suffix `source`) and extracted text (no suffix). Split with default chunking and write each chunk’s UTF-8 text and 768 float32 vector bytes using its decimal sequence as suffix. Use the fixture vector for that unit. For the large input, repeat the 16-byte ASCII string `source document ` 65,536 times, use ID `mu-large` and the first fixture vector for every chunk. Repeat the identical write sequence with the same ID.

After each phase, enumerate the tenant’s stored Dapr payload hashes and read their `data` field. Verify that the decoded payload length equals `reference.byteLength`. Sum that length once per stored key. Sum Redis `MEMORY USAGE key SAMPLES 0` across all keys of the otherwise empty instance, including ledger keys. This measures key allocations. RSS, persistence, backups and rewrite headroom require separate observations.

The ordinary units contributed 11,651 bytes each of source, extracted text and chunk text in total, plus 107,520 vector bytes. The large input produced 137 chunks. Its incremental footprint comprised 1,048,576 source bytes, 1,048,576 extracted bytes, 1,118,208 chunk-text bytes and 420,864 vector bytes. Reusing the fixture embeddings and plain-text extraction makes the input reproducible. This run measures storage behavior, including retry identity. It does not exercise an embedding provider, the whole ingest workflow, or simultaneous tenant load.

**Capacity decision still owed.** Platform Operations and the Administrator need the supported profile’s concurrent tenant count, representative retained workload over its retention window, allocatable storage and reserved headroom. Compare peak physical demand with that usable budget using the procedure below, then publish the per-tenant logical byte limit in the PRD. The 1 MiB input boundary, 100K-unit reference workload, per-unit ledger ceilings, and bootstrap PVC sizes each measure something different.

### Ingestion ownership capacity · 20 December 2026

The disposable Redis Stack fixture loaded independent three-byte file sources through
`SourceInventoryStore.AdmitAsync`. The completed-source shape also called
`CompleteAsync` with the workflow ID as the unit ID, which retained an output alias.
Each source had a distinct URI. The test read the ownership set and counted which of
its members had actual Redis keys. Reserved key names consume ownership capacity
even before the corresponding store writes a key. [Measurement test](../../tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantIngestionOwnershipCapacityTests.cs)
· [Ownership writer](../../src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs)

| Source inventory shape | Accepted sources | Ownership set members | Materialized member keys | First refused admission |
| --- | ---: | ---: | ---: | ---: |
| Admission only | 8,192 | 65,536 | 16,384 | 8,193 |
| Admission and completion | 7,281 | 65,529 | 21,843 | 7,282 |

Each admission materialized the source inventory and a producer scope key.
A separate tenant sorted set indexes ordinary producers by case before
claim-check storage or URL fetch, even without a source reference. It uses one member per producer and survives until unit or
tenant erasure. Historical event erasure can also retain a tenant set of exact
payload fences. Each set has a 65,536-member limit. Both sit outside the
ownership set, so include their allocations separately when estimating memory.
Tenant purge removes both sets.
Completion added the output alias. The producer scope replaced the read-only
legacy vector name among the eight members reserved at admission. The 7,282nd completed-shape
input hit the 65,536-member limit with seven places left. In both shapes, the refused
admission left the ownership set and materialized keys intact. Purge removed those
keys and their registry and retained the tenant fence. An independent tenant with
matching case, source and unit IDs retained its source record and all three materialized
keys.

Case deletion reads ordinary producers, graph rows, failed-unit scores and
syntax keys in pages of 256 per source. It checks up to 65,536 distinct units
independently of the 4,096-key limit for a single publication. Discovery and
the deletion activity each read the tenant registry once for multi-unit
requests. The activity verifies every owner before mutation and checks each
unit again while erasing batches of at most 16. It releases reserved physical
document names only after confirming absence, leaving room for deletion
receipts even at the admission limit. Producer scope, authority, provenance
and terminal tombstones remain.

The deleting case status prevents ordinary admissions during workflow
retries. Pending payload saves keep deletion incomplete until their exact
writes settle. Final closure requires empty producer and retry inventories
and no pending graph writes. A concurrent arrival missed during paging
requires renewed discovery. The [case erasure tests](../../tests/Hexalith.Memories.IntegrationTests/Indexing/CaseProducerErasureIntegrationTests.cs)
exercise these limits with independent issuance evidence. Historical data
without completeness proof still requires owner reconciliation.

Reproduce the two cases from the repository root with the pinned Redis Stack
Testcontainers fixture.

```bash
run-with-temp bash -c '
  dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj \
    --configuration Release --artifacts-path "$TMPDIR/dw735" -m:1 --nologo -v:q &&
  MEMORIES_TEST_OWNED_NATIVE=0 dotnet \
    "$TMPDIR/dw735/bin/Hexalith.Memories.IntegrationTests/release/Hexalith.Memories.IntegrationTests.dll" \
    -class Hexalith.Memories.IntegrationTests.Ingestion.TenantIngestionOwnershipCapacityTests
'
```

These counts apply to two source inventory shapes on a disposable instance. Certification of
the 100K-unit reference workload needs representative full-workflow inputs, payload and index
writes, and concurrent load on the qualified profile.

## Signals and evidence

Capture a timestamped, access-controlled evidence bundle with secrets and content redacted:

- Kubernetes CPU/memory working set, throttling, restarts/OOM events, pod limits, PVC capacity/used
  bytes, and node/storage pressure for the whole observation window.
- Redis `INFO memory` and `INFO persistence`; representative `MEMORY USAGE` samples; `FT.INFO` for
  syntactic, semantic, and natural-language indexes, including `vector_index_sz_mb`,
  `total_index_memory_sz_mb`, indexed document counts, and indexing failures.
- FalkorDB `GRAPH.MEMORY USAGE <graph> [SAMPLES n]`, especially `total_graph_sz_mb`,
  `indices_sz_mb`, and the node/edge/matrix breakdown. Higher sample counts cost more computation;
  use a moderate count during normal service and reserve detailed sampling for a maintenance window.
- Tenant model/provider, configured vector dimensions, source-unit count, stored-vector/chunk count,
  average and percentile content/metadata sizes, graph nodes/edges, workflow/state counts, AOF/RDB
  sizes, and backup/snapshot size.
- Application metrics and progress: `memories.ingestion.documents`,
  `memories.ingestion.failures`, `memories.pipeline.queue.depth`, and `memories.index.size`.

`memories.index.size` is a document-count gauge, not a byte measurement. Never use it as Redis or PVC
memory. Redis `maxmemory-policy noeviction` protects resident data by rejecting writes under pressure;
it does not make an undersized deployment safe.

### Worksheet

Label every input as `measured`, `configured`, `formula-derived`, or `assumed`:

| Input/result | Classification | Calculation or source |
|---|---|---|
| Vector dimensions `D` | configured | tenant embedding configuration |
| Stored-vector count `V` | measured | chunk-vector hashes, not source-document count |
| Raw float32 payload | formula-derived | `4 × D × V` bytes |
| Hash fields, metadata, content/chunk text | measured | sampled `MEMORY USAGE`, not a fixed multiplier |
| HNSW/RediSearch indexes | measured | `FT.INFO` memory fields and deltas |
| FalkorDB graph/indexes | measured | `GRAPH.MEMORY USAGE` component deltas |
| Workflow, actor, dedup, failure, and case state | measured | Redis key-family/PVC deltas |
| AOF/RDB and rewrite amplification | measured | `INFO persistence`, filesystem/PVC deltas |
| Allocator fragmentation | measured | `used_memory_rss`, `used_memory`, fragmentation fields |
| Replication/backup allowance | assumed until measured | current topology has no backend replica; record backup retention separately |
| Safety headroom | assumed then verified | capacity-owner policy validated under peak load/rewrite |

The float32 formula is a lower bound only. It excludes Redis hash/object overhead, stored content and
metadata, chunk text, HNSW structures, graph data, workflow/actor state, allocator fragmentation,
persistence copy-on-write/rewrite pressure, backups, and any future replication.

## Procedure

### 1. Freeze the baseline

1. Record tenant dimensions and a representative corpus manifest: units, bytes, chunks, vectors,
   cases, graph nodes/edges, provider quota, and the time window.
2. Capture the rendered resource/PVC configuration and point-in-time utilization. The `df` values are
   actual filesystem usage in KiB; `kubectl get pvc` capacity alone is not used-byte evidence:

   ```bash
   kubectl -n "$NAMESPACE" get deploy/memories deploy/memories-mcp \
     statefulset/redis-stack statefulset/falkordb -o yaml
   kubectl -n "$NAMESPACE" top pod --containers
   kubectl -n "$NAMESPACE" get pvc data-redis-stack-0 data-falkordb-0
   kubectl -n "$NAMESPACE" exec "$REDIS_POD" -- df -Pk /data
   kubectl -n "$NAMESPACE" exec "$FALKORDB_POD" -- df -Pk /var/lib/falkordb/data
   kubectl -n "$NAMESPACE" get pods -o json | jq -c '
     [.items[] | {
       pod: .metadata.name,
       restarts: ([.status.containerStatuses[]?.restartCount] | add // 0),
       reasons: [.status.containerStatuses[]?.lastState.terminated.reason]
     }]'
   kubectl -n "$NAMESPACE" get events --sort-by=.metadata.creationTimestamp
   ```

   Export the deployed metrics backend for the whole observation window at container granularity. It
   must cover CPU working set, throttling, memory/RSS, restarts/OOMs, node/storage pressure, and PVC
   used/capacity. Repeat the snapshot commands at baseline, peak load, persistence rewrite, and stable
   post-load. If the metrics backend or PVC-used series is unavailable, record NoData and stop capacity
   approval; an instantaneous `kubectl top` sample is not a substitute.

3. Capture backend baseline through the password already injected into each container:

   ```bash
   kubectl -n "$NAMESPACE" exec "$REDIS_POD" -- sh -ec \
     'export REDISCLI_AUTH="$REDIS_PASSWORD"; redis-cli --no-auth-warning INFO memory; redis-cli --no-auth-warning INFO persistence'
   for index in "$SYNTACTIC_INDEX" "$RAW_ACTIVE_INDEX" "$NL_ACTIVE_INDEX"; do
     kubectl -n "$NAMESPACE" exec "$REDIS_POD" -- sh -ec \
       'export REDISCLI_AUTH="$REDIS_PASSWORD"; redis-cli --no-auth-warning FT.INFO "$1"' sh "$index"
   done
   kubectl -n "$NAMESPACE" exec "$FALKORDB_POD" -- sh -ec \
     'export REDISCLI_AUTH="$FALKORDB_PASSWORD"; redis-cli --no-auth-warning GRAPH.MEMORY USAGE "$1" SAMPLES 100' sh "$TENANT_ID"
   ```

### 2. Load a representative increment

1. Ingest a recorded increment using the normal authenticated ingestion path. Keep source-size and
   chunk-count distributions representative; the extraction concurrency gate is process-local, so
   do not extrapolate one Server pod's saturation linearly across replicas.
2. Observe provider rate/quota signals and queue progress. A provider quota limit can be the capacity
   boundary before CPU, memory, or PVC capacity.
3. Stop the load if readiness becomes `Unhealthy`, ingestion stops making progress, error rates rise
   outside the approved baseline, `noeviction` rejects writes, a backend approaches its hard limit,
   or another tenant shows measurable degradation.

### 3. Measure deltas

1. Repeat all baseline captures at a stable post-ingestion point.
2. Sample a bounded distribution of each key family without exposing stored content. Missing families
   are recorded as zero/unavailable instead of aborting the remaining collection:

   ```bash
   for pattern in "$TENANT_ID:mu:*" "$TENANT_ID:vec:*" "$TENANT_ID:vecnl:*"; do
     kubectl -n "$NAMESPACE" exec "$REDIS_POD" -- sh -ec '
       export REDISCLI_AUTH="$REDIS_PASSWORD"
       pattern="$1"
       keys="$(redis-cli --no-auth-warning --scan --pattern "$pattern" | head -n 100)"
       if [ -z "$keys" ]; then
         printf "sample-unavailable pattern=%s\n" "$pattern"
       else
         printf "%s\n" "$keys" | while IFS= read -r key; do
           redis-cli --no-auth-warning MEMORY USAGE "$key"
         done
       fi
     ' sh "$pattern"
   done
   ```

   Compute count, average, p50, and p95 from the numeric results for each family. Keep staging key
   families separate when migration is active; do not mix active and staging coefficients.

3. Calculate per-unit and per-tenant deltas independently:
   `resource delta / added source units`, `resource delta / added stored vectors`, and the absolute
   tenant delta. Require both denominators to be greater than zero before division. If another tenant's
   control measurements or shared-backend idle baseline changes materially, repeat in an isolated window
   or record and justify the normalization; do not attribute the shared delta to the measured tenant.
   Do not divide graph growth only by vector count; retain graph node/edge density.
4. Compare the measured vector/hash/index total with `4 × D × V`. The difference is measured
   overhead only when the measured total is greater than or equal to the lower bound. A smaller result
   is a count/unit/schema error: reject the worksheet and reconcile it before projection.

### 4. Exercise persistence headroom

During an approved window, observe a naturally scheduled or explicitly approved `BGSAVE`/AOF rewrite.
Record `rdb_bgsave_in_progress`, `rdb_last_bgsave_status`, `aof_rewrite_in_progress`,
`aof_last_bgrewrite_status`, RSS/used-memory gap, CPU, latency, and PVC growth through completion.
Do not copy a live mutating AOF directory. Use the coordinated procedure in
[Backup and Restore](./backup-restore.md).

### 5. Project and decide

Project the measured workload mix, growth horizon, persistence/restore workspace, and backup retention.
Use evidence-based triggers rather than the bootstrap values:

- scale or expand before forecast demand consumes the approved CPU, memory, provider-quota, or PVC
  headroom during peak ingestion and persistence rewrite;
- stop onboarding when the forecast cannot preserve recovery workspace and the approved observation
  margin;
- redesign/partition rather than linearly extrapolate when single-replica latency, write throughput,
  failover, or restore time is the limiting factor.

## Verification and evidence

Capacity evidence is acceptable only when:

- before/after measurements use the same tenant, workload definition, windows, and command versions;
- unit, vector/chunk, byte, graph, workflow, and persistence counts are recorded together;
- all worksheet values have a classification and source;
- peak ingestion plus persistence rewrite remains within the capacity owner's headroom policy;
- `/ready` JSON is parsed and affected capabilities remain within the approved test boundary;
- search latency/ingestion throughput and a second tenant's control measurements do not regress beyond
  their accepted baseline;
- the evidence records uncertainty and does not claim backend redundancy or linear scaling.

Retain the rendered manifest digest, timestamps, sanitized command output, metrics export, corpus
manifest, worksheet, stop/scale decision, approvers, and follow-up owner. Remove credentials, source
content, user/case identifiers, and unbounded tenant labels from shared evidence.

## Rollback, recovery, and stop conditions

This procedure does not mutate configuration. Stop load generation first, allow already accepted
workflows to drain, and verify queue progress and `/ready`. If the measurement causes pressure, preserve
evidence and use [Incident Response](./incident-response.md); do not change eviction policy or delete
keys. Recover persistent data only through [Backup and Restore](./backup-restore.md) or
[Disaster Recovery](./disaster-recovery.md).

If a later approved capacity change fails, roll back stateless resources to the previous rendered
manifest. A Pod-template rollback does not reverse PVC expansion, index/schema changes, or durable data;
use the change's retained backup and recovery plan.

## Escalation evidence

Escalate to the platform/data owners when headroom is below policy, writes are rejected, persistence
rewrite fails, restore time exceeds the recovery objective, or tenant isolation/performance is affected.
Provide revision/render digest, non-secret scope, workload manifest, before/after worksheet, Kubernetes
and backend measurements, health JSON, correlation/workflow identifiers, stop decision, and the latest
verified paired-backend backup identities. Never attach Secret values or source memory content.

## Related runbooks and sources

- Access telemetry uses a separate 1-hour/24-hour/7-day, 70/80/90% admission
  contract and physical-reclamation workspace. Follow
  [Access Telemetry Lifecycle Operations](./access-telemetry-lifecycle.md) and
  the [PostgreSQL 18.4 Production Appendix](./access-telemetry-adapter-production.md);
  a PVC request or empty queue is not capacity evidence.

- [Deployment Configuration](./deployment-configuration.md)
- [Monitoring and Alerting Thresholds](./monitoring-alerting-thresholds.md)
- [Incident Response](./incident-response.md)
- [Backup and Restore](./backup-restore.md)
- [Disaster Recovery](./disaster-recovery.md)
- [Pipeline Persistence](./pipeline-persistence.md)
- [Rate Limiting](./rate-limiting.md)
- [Telemetry](../dev/telemetry.md)
- [`IndexSchemaDefinitions`](../../src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs)
- [Production Kubernetes base](../../deploy/kubernetes/base/)
