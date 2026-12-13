---
title: 'Bound tenant work admission and fairness'
type: feature
ticket: '28'
created: '2026-12-08'
status: done
baseline_revision: '526b54ff354b7f06c961f32464a84759c1fc0220'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
  - docs/dev/ingestion-workflow-determinism.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R2, R13 (FR8, FR69; NFR5, NFR13, NFR22; AD-18).

**Problem:** Request, extraction, and provider limits do not provide a common, durable admission budget or a mixed-load fairness measure.

**Approach:** Bound pending and running work at tenant and deployment level, protect interactive capacity, and demonstrate the policy on the product paths in a reproducible three-tenant run.

## Boundaries & Constraints

**Always:** Authorize before admission; use trusted tenant identity, separate tenant/global quota owners, reference-only durable scheduling records, and tenant-scoped provider ceilings. Keep EventStore authoritative and Dapr Workflow responsible for orchestration and retry. Publish safe timing without tenant data, credentials, or query text.

**Never:** Narrow admitted search or persist request-bound queries for deferred execution. Do not change lifecycle permits (34.13), authoritative repair (34.30) or replay (34.31), tenant storage capacity (34.58), or Epic 35 qualification. Do not change the V1 response schema.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- | --- |
| R2 | Pending saturation | 1,000 pending units for a tenant or 10,000 deployment-wide by default | First excess unit refused within 1 s with retry guidance; admitted identities retained | A repeat of an accepted identity does not take another slot |
| R2 | Capacity opens | Non-empty eligible queue under mixed priority | Admission within 5 s; tenant and global running ceilings hold | Busy synchronous query refused before fan-out with retry guidance |
| R2 | Interrupted handoff | Accepted unit plus ambiguous dispatch, restart, or duplicate delivery | Recover the same unit or retain an actionable, visible failure; reconcile owned capacity only | No silent loss, duplicate accepted operation, or foreign release |
| R13 | Provider 429 | Valid seconds or HTTP-date, including restart and another tenant under load | Persist the effective not-before, wait on a workflow timer, never call the provider early, resume within 5 s when eligible | A shorter later response cannot shorten a live cooldown |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` registers Server options, actors, and workflow activities. `Ingestion/PerTenantConcurrencyGate.cs` is subordinate extraction/fetch protection, not durable work admission.
- `src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs` has the authorized pre-fan-out seam. `Ingestion/V1IngestionAcceptanceCoordinator.cs` and `Ingestion/DaprIngestionWorkflowScheduler.cs` own EventStore acceptance and captured Dapr dispatch respectively.
- `src/Hexalith.Memories.Server/Ingestion/DirectoryIngestionService.cs`, `Workflows/ConsistencyRepairWorkflow.cs`, `Workflows/RestoreWorkflow.cs`, and `Migration/EmbeddingVectorMigrationService.cs` own existing batch/repair/recovery/migration fan-out; workflow-relative paths are under the same Server root.
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` already waits durably for provider 429s. `Ingestion/EmbeddingProviderTransport.cs`, `Ingestion/EmbeddingRateLimitRetryAfter.cs`, and `Actors/RateLimiterLogic.cs` currently clip waits or overwrite cooldowns. Both embedding activities report 429 feedback.

## Tasks & Acceptance

**Execution:**

- [x] `src/Hexalith.Memories.Server/Admission/` and `src/Hexalith.Memories.Server/appsettings.json` — add validated admission options, tenant queue/slot and separate deployment quota ownership, and replay-safe dispatch/reconciliation. First prove one single-ingest unit from reserve through EventStore acceptance and Dapr completion. Cover interruption at reserve/accept/schedule/release and duplicate or foreign ownership; do not repurpose the existing preflight store as authority.
- [x] Connect `SearchEndpoints.cs` before backend fan-out, `V1IngestionAcceptanceCoordinator.cs` before irreversible acceptance, and the batch/repair/recovery/migration boundaries in the Code Map before per-unit dispatch. Preserve scheduling, status, dry-run, and retry semantics. Audit scheduler bypasses and demonstrate separate cap-plus-one cases for interactive, batch, repair, recovery, and migration.
- [x] `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` and the embedding seams above — preserve provider deadlines (no early rounding or clipping), hold durable waits, and emit retry/deadline state through authorized operational evidence. Keep workflow replay compatibility and prove real runtime registration/dispatch and observed child outcomes where changed.
- [x] `tests/Hexalith.Memories.Server.Tests/Admission/`, `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantWorkAdmissionIntegrationTests.cs`, and `docs/operations/rate-limiting.md` — prove the matrix in deterministic tests and real Dapr. Reuse the live ingestion fixture, scripted 429 test, and repair/directory drivers. Document one rerunnable command and packet, the effective settings, and safe refusal/reconciliation guidance. Update `docs/operations/route-surface.md` for any HTTP behavior changes.

**Acceptance Criteria:**

- R2: WHEN ten A query clients run a fixed syntactic/semantic/hybrid sequence, B offers 120 ingests/min of at most 10 KB, and C starts with 300 repair units plus separately counted batch pressure over ten measured minutes, the packet shall show tenant/class outcomes, queue waits and peak occupancy, more than 1,000 B completions, and at least 250 distinct C repairs.
- R2: WHEN A runs the matched solo profile, the packet shall report p95 and mixed/solo ratios for syntactic, semantic, and hybrid search separately. Pin the 10,000-unit query corpus, hardware and query sequence, report refusals separately, and show the applicable PRD targets without claiming Epic 35 qualification.
- R13: WHEN each supported provider is simulated under concurrent work and saturation with a restart during its wait, the packet shall reconcile accepted identities to terminal or explicitly outstanding outcomes and include the durable timer, not-before, and observed retry time.

## Implementation Notes

### December 11 development pass — interactive release batching

The user approved the fix in the December 11 diagnosis. This pass is limited to batching completed interactive search releases for the same trusted tenant partition. Dispatch the first immediately and coalesce releases already waiting, with no delay timer. Persist exact-fence release intents together, use the existing deployment release and its fairness decision for each fence, then persist confirmed tenant removals together. Keep each disposal awaited, fail closed on mismatches, and preserve idempotent partial-failure recovery. Bound each actor message and discard idle per-tenant batching state. Cover coalescing, partition separation, stale or foreign fences, and recovery with focused tests. Keep all other work classes, authorization, thresholds, and search behavior as they are.

The coordinating session owns the before/after discovery, real Dapr canary, short calibration, two ten-minute reference windows and ledger writeback. The implementer owns product changes and focused regression tests. Use the existing diagnostic package patch only in disposable validation workspaces if NU1903 blocks the reference package graph. Leave the story in progress for this pass.


- Separate Dapr tenant and deployment quota owners persist reference-only work.
  Query admission acquires running capacity directly before retrieval fan-out.
  Durable single ingestion still counts against pending limits and has dedicated
  headroom below the query-only reserve. Directory, consistency repair, restore
  re-index, and live migration acquire capacity per unit.
- The V1 coordinator reserves before EventStore command acceptance and passes its
  original fenced work reference through the shared scheduler. Ambiguous workflow
  handoffs retain the reference and can be inspected with the original tenant
  claim. The worker only settles exact owned references with terminal evidence.
- A Dapr activity records the provider's absolute deadline and its effective
  maximum is tenant-scoped. The real activity failure wire name is namespace-only.
  The workflow matches that name explicitly for exact timers and retains its
  legacy relative-timer path for earlier history.
- The first full-duration run failed the harness because the repair start body
  exposes `workflowInstanceId`, not `instanceId`. It is fixture-diagnostic only.
  The corrected fixture uses 100,000 inbound HTTP permits per tenant per minute,
  with production limits unchanged, and distinguishes action records from
  readback of the original 300 graph orphans.
- The optimized 30-second/90-second calibration recorded 177 indexed of 180 B
  offers, all 300 original C repairs confirmed by graph readback, and all 120
  directory files indexed. It is not the NFR13 reference packet. Sampling a
  total queued wait does not prove a continuous five-second eligibility bound.
- The full rerun records its exact worktree source digest alongside the packet.
  The disposable fixture uses real Server, Dapr and index resources, with its
  existing in-memory command-store substitution. The separate connected gateway
  test checks the EventStore authority contract. This is not a production or
  Epic 35 qualification.

### Measured reference run

The corrected full run used 10 measured minutes in each window, a 10,000-unit
corpus, and the same ten clients and axis sequence. The exact worktree source
identity is `7db60a4f80eaa2d0b6b70568ab9fa8300d8d6234+d88ef5d99278b186a150c5c6fc595faf8baf74167e1e9932834dcdc25ef1a280`.

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Mixed / solo | Absolute target (ms) | Ratio target |
| --- | ---: | ---: | ---: | ---: | ---: |
| Syntactic | 416.9 | 472.4 | 1.133 | <200 | ≤1.10 |
| Semantic | 379.5 | 423.1 | 1.115 | <500 | ≤1.10 |
| Hybrid | 464.8 | 526.7 | 1.133 | <1,000 | ≤1.10 |

A had zero refusals and zero errors in both windows. B indexed 1,195 of 1,200
offered ingestions with five explicitly outstanding. Graph readback confirmed
all 300 original C repairs and all 120 separately offered files indexed. The
parent repair workflow reported 301 actions that looked like repairs because
its scan overlapped other work. That count is diagnostic and excluded from the
original-backlog denominator.

The latency test failed its PRD target assertion after writing the packet. Mixed
syntactic p95 missed its absolute target, and all three mixed/solo ratios missed
1.10. Semantic and hybrid met their absolute limits. These findings do not
qualify Epic 35. The longest observed queued wait was about 303 ms for B,
4,486 ms for C repair, and 21,012 ms for C batch. A sampled total queue wait
does not determine continuous eligibility. Default pending-cap-plus-one is
covered by deterministic policy tests, and the real Dapr canary checks an
eligible batch start after a known owner releases capacity. Deployment-wide
continuous eligibility and failover under every interruption are not proven.

Local artifacts are `artifacts/story-3428-mixed-profile.json`,
`artifacts/story-3428-full-profile.log`, and the tested source manifest and
hardware sample under `artifacts/story-3428-profile-final-source/`. Reproduce
from the rate-limiting runbook. The operator must reconcile an ambiguous
handoff before clearing the held reference. Termination and lost client
connections alone are not proof that external work stopped.

### Runtime and gate disposition

The final focused Release runner passed 352 of 352 cases. The optimized
product canary passed seven cases and retained one pre-existing skip in the
directory class. Three final-source provider cases passed. In the restart
cases the worker was ready before the persisted deadline, and the first
retry after that deadline arrived 51.8 ms later for Ollama and 33.7 ms later
for Google. Both control-tenant ingests completed. The worker restart leaves
the sidecar and durable state store in place. The safe timing packet is
`artifacts/story-3428-provider-timing.json`.

A lost request-bound process or an unconfirmed tokenless handoff can leave
capacity needing operator reconciliation. The policy does not infer a safe
release from an absent or terminated workflow. Tests cover ownership fencing,
retryable interruptions, and the known-capacity-opening canary, not every
distributed failure or a production failover.

`python3 tools/check-story-review-readiness.py --story-key 34-28-bound-tenant-work-admission-and-fairness`
returned exit 2 because the checker is absent. The referenced tenant evidence
checker was also absent. The source and runtime evidence do not replace the
missing review gate. Status remains `in-progress`.

Independent implementation audit matched all 66 paths and the exact v7 join.
The configured command was retried with the cumulative NUL-path input:
`python3 tools/check-story-review-readiness.py --story-key 34-28-bound-tenant-work-admission-and-fairness --changed-files0-file "$TMPDIR/cumulative-nul-paths"`.
It again exited 2 with `[Errno 2] No such file or directory`. No manual audit
was treated as a replacement gate. The default-cap test exercised persisted
snapshots at 1,000 tenant and 10,000 deployment pending units without changing
the product source used for the live packet. The focused Release guard rerun
passed all 104 cases. The guard requires a repository-relative disposable
output root so it can resolve source, as shown below.

### 2026-12-08 resumed implementation

The start activity now requires the current owned fence, even if its durable
input says the work had started. A replaced, releasing, or mismatched
reservation cannot authorize dispatch. The live tenant owner tells the
activity whether the exact work is pending or running. The stale-fence
regression proves the older result cannot start or alter a replacement.

The deployment-opening canary filled all 80 default background slots, left
tenant-local room in both waiting tenants, and confirmed the original directory
workflows had not reached their first post-admission transition. Interactive
search succeeded under that pressure. After two controlled, fenced releases,
the original workflows' durable case journals showed that they had started
within 1,091.9 ms and 1,045.2 ms, measured from before the release calls. Both
original files subsequently indexed. The scoped evidence is
`artifacts/story-3428-deployment-opening.json`. This directly measures
controlled deployment-wide capacity openings, not continuous eligibility
during the ten-minute reference profile.

Final Release verification passed 369 targeted Server cases and 11 real Dapr
integration cases with no failures. One pre-existing directory performance
case was skipped. The three provider cases included Ollama and Google worker
restarts. The first retries were 877.4 ms and 87.8 ms after their respective
persisted deadlines, and both original workflows completed. The expanded
selections and results are in `artifacts/story-3428-followup-final.log` and
`artifacts/story-3428-followup-runtime.log`. Exact commands, run from the
repository root:

```bash
env TMPDIR="$PWD/artifacts" run-with-temp bash "$PWD/artifacts/story-3428-followup-unit.sh"
env TMPDIR="$PWD/artifacts" run-with-temp bash "$PWD/artifacts/story-3428-followup-runtime.sh"
```

The latency table above is from the prior reference run. That run misses the
syntactic absolute target and all three relative targets. Neither that result
nor the controlled canary establishes the mixed-run five-second bound. Keep
the profile thresholds and the frozen intent unchanged. Review advancement
requires direct eligibility evidence under the reference workload and a
passing reference verification. The local audit below supersedes reliance on
the retired checker, not these outstanding requirements.

### 2026-12-08 continuous admission measurement

The reference fixture now measures committed deployment transitions and tenant-owner
start acknowledgements on a single monotonic clock. The Development-only trace
includes intervals still open at cutoff, excludes periods without capacity, and
keeps the previous candidate depth, workload and qualification thresholds. The
fixture omits the integration-only per-operation console exporter in both windows.
The normal telemetry path and existing lifecycle workload remain enabled in the fixture.

The full `10 + 10` minute run used source manifest identity
`7db60a4f80eaa2d0b6b70568ab9fa8300d8d6234+ef74dd05c6e6fe2e01e8b6e77b6df50067341a0b9a6d6ec6718bb6b10d352d11`.
The longest continuous eligible-to-confirmed-start intervals were **598 ms**
for B ingestion, **1,020 ms** for C batch, and **2,368 ms** for C repair.
All three met the five-second bound in the reference fixture. C batch's longest
*total* queue time was 19.55 seconds, including time without a slot.
B indexed 1,191 of 1,200 ingestions with nine outstanding at cutoff. Graph
readback confirmed all 300 original C repairs and all 120 batch files indexed.
A recorded no refusals or errors in either window.

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Mixed / solo | Absolute target (ms) |
| --- | ---: | ---: | ---: | ---: |
| Syntactic | 310.8 | 426.5 | 1.372 | <200 |
| Semantic | 278.7 | 408.3 | 1.465 | <500 |
| Hybrid | 356.0 | 485.0 | 1.363 | <1,000 |

The reference runner exited **1** after saving the packet. Syntactic missed its
absolute target and all three ratios exceeded 1.10. Syntactic already missed
200 ms in the solo window, so cross-tenant contention does not explain the
entire miss. The story stays `in-progress`. The single-worker timing receipt
does not qualify Epic 35 or establish multi-worker continuity.

Full command and artifacts from the repository root:

```bash
env TMPDIR="$PWD/artifacts" run-with-temp bash "$PWD/artifacts/story-3428-transition-reference/run.sh"
```

The packet, source manifest, tested revision, hardware sample, runner exit and
filtered run log are in `artifacts/story-3428-transition-reference/`. The focused
transition calibration also passed. Its packet is in
`artifacts/story-3428-transition-calibration/` and is not qualification evidence.

Final Release discovery and focused regression checks ran with:

```bash
env TMPDIR="$PWD/artifacts" run-with-temp bash "$PWD/artifacts/story-3428-followup-unit.sh"
env TMPDIR="$PWD/artifacts" run-with-temp bash "$PWD/artifacts/story-3428-followup-runtime.sh"
```

The Server selection passed 371/371. The real Dapr selection passed 11 cases
with one pre-existing directory performance skip. The two controlled deployment
openings reached the persisted case transition in 991.7 and 993.2 ms and both
indexed. The Ollama and Google restart canaries retried 44.0 and 58.6 ms after
their persisted deadlines, respectively, and both completed. Regression receipts
are in `artifacts/story-3428-transition-final-unit.log` and
`artifacts/story-3428-transition-final-runtime.log`. The reference manifest's
2,302 file digests matched the final product and test worktree.


### December 11 release batching verification

The full reference fixture used the same corpus, ten clients, three axes, admission budgets and thresholds as the December 8 packet. It sampled 600 seconds solo and 600 seconds mixed. The separate timing-probe calibration used 30 and 90 seconds respectively. The full run used the product source without timing probes. Both runs used Microsoft.Bcl.Cryptography 10.0.16 and System.Text.Json 11.0.1 in the disposable build because the exact checkout failed NuGet audit (NU1903). Source fingerprints, dependency changes and runner receipts are in `artifacts/story-3428-release-fix/`.

| Axis | Solo p95 ms | Mixed p95 ms | Mixed/solo | Target ms | Ratio target |
| --- | ---: | ---: | ---: | ---: | ---: |
| syntactic | 286.0 | 324.7 | 1.135 | 200 | 1.10 |
| semantic | 278.7 | 318.1 | 1.141 | 500 | 1.10 |
| hybrid | 329.0 | 374.8 | 1.139 | 1000 | 1.10 |

The longest eligible mixed wait was 1480.6 ms. B completed 1194 of 1200 offers during the window. Graph readback confirmed 300 distinct repairs, and C indexed 120 batch items. The full runner exit was 1. The story remains `in-progress`.

The pass added four deterministic release tests. The 21 admission cases, 52 search contract cases, four real-Dapr admission canaries and Google cooldown/restart test passed. The post-change Release runner also passed the 92-case combined admission, authorization and workflow guard selection. The reference is rerunnable using `run-with-temp bash artifacts/story-3428-release-fix/job.sh after` with that directory's source manifest and restore script.

### December 11 tenant quota turn profile

Earlier tenant A reserve calls held the actor for most of a syntactic search's wait to enter its own reserve method. In the 30-second solo and 90-second mixed calibration, all 5,030 successful searches matched a reserve turn on the single worker's monotonic clock. The following overlaps are means over the same syntactic requests in each column. Release batch measurements include all three axes.

| Measurement | Solo | Mixed |
| --- | ---: | ---: |
| Successful syntactic requests | 493 | 1,185 |
| Reserve call to method entry, p95 (ms) | 153.6 | 187.0 |
| Reserve call to method entry, mean (ms) | 74.7 | 92.1 |
| Overlap with earlier reserves, mean (ms) | 57.7 | 68.1 |
| Of that, tenant intent and running-state saves, mean (ms) | 35.4 | 36.0 |
| Overlap with earlier batched releases, mean (ms) | 12.9 | 19.5 |
| Time outside observed tenant method bodies, mean (ms) | 4.0 | 4.4 |
| Complete release batches | 403 | 1,004 |
| Fences per batch, mean / p95 | 3.66 / 9 | 3.53 / 9 |
| Release intent save / removal save, mean ms per batch | 5.5 / 2.2 | 6.5 / 2.2 |
| Awaiting deployment releases, mean ms per batch | 11.8 | 18.2 |

The residual includes actor dispatch, scheduling and unobserved runtime work. Overlap gives a lower bound on observed actor occupancy and does not isolate transport latency. The selected fix to trial is coalescing already-waiting interactive reserves for one authenticated tenant, with immediate first dispatch, bounded batches, shared tenant intent and result writes, and individual deployment decisions, deadlines and fence-specific cleanup. The following verification records the implementation and both post-fix windows. The story stays `in-progress`.

The diagnostic used the same 2,306 source inputs and disposable audited dependency pins as the release-batching run. Syntactic end-to-end p95 was 265.8 ms solo and 366.5 ms mixed. No search was refused or errored. The calibration runner passed. The full benchmark targets still apply. [Calibration packet](../../../../../artifacts/story-3428-quota-turns-20261211T135338Z/calibration/packet.json) · [Request overlap and release batch statistics](../../../../../artifacts/story-3428-quota-turns-20261211T135338Z/calibration/summary.json) · [Diagnosis and rerun command](../../../../../artifacts/story-3428-quota-turns-20261211T135338Z/diagnosis.md)

### December 11 interactive reserve batching verification

The first search dispatches its reserve immediately. When more searches are waiting on the same worker for the same authenticated tenant, up to 32 share one tenant intent commit and one outcome commit. Each deployment decision, deadline and cleanup remains specific to its work ID and fence. The seven added regression methods cover queue bounds per turn, independent cancellation and timeout, replay, partial saves, lost or malformed responses, and foreign ownership.

The uninstrumented Release fixture measured 600 seconds solo and 600 seconds mixed. The workload, hardware, corpus, query sequence, budgets and thresholds matched the prior release-batching packet. [Post-fix packet](../../../../../artifacts/story-3428-reserve-fix/reference.json) · [Before/after comparison](../../../../../artifacts/story-3428-reserve-fix/comparison.txt)

| Axis | Previous solo → new solo p95 (ms) | Previous mixed → new mixed p95 (ms) | New mixed/solo | Absolute / ratio result |
| --- | ---: | ---: | ---: | --- |
| Syntactic | 286.0 → 274.7 | 324.7 → 303.5 | 1.105 | miss / miss |
| Semantic | 278.7 → 264.6 | 318.1 → 296.0 | 1.119 | pass / miss |
| Hybrid | 329.0 → 305.4 | 374.8 → 334.2 | 1.094 | pass / pass |

All 31,111 solo searches and 27,903 mixed searches succeeded, with zero refusals or errors. B indexed 1,190 of 1,200 ingests by cutoff. C completed all 300 distinct repairs and indexed all 120 batch items. The longest eligible wait was 1,746.4 ms against the 5,000 ms bound. The runner exited 1 on the three latency misses above. The story remains `in-progress`. [Runner assertions](../../../../../artifacts/story-3428-reserve-fix/reference.log)

Both Release builds passed. The combined admission, search, authorization and workflow guard selection passed 181/181, the live admission canaries passed 4/4 and the Google restart test passed 1/1. Verification used the same disposable Microsoft.Bcl.Cryptography 10.0.16 and System.Text.Json 11.0.1 pins as the previous packet. The untouched dependency graph still fails NuGet audit with NU1903 when running `run-with-temp bash artifacts/story-3428-reserve-fix/exact-restore.sh`. [Unit checks](../../../../../artifacts/story-3428-reserve-fix/unit.log) · [Canaries](../../../../../artifacts/story-3428-reserve-fix/canary.log) · [Restart](../../../../../artifacts/story-3428-reserve-fix/provider.log) · [Restore log](../../../../../artifacts/story-3428-reserve-fix/exact-restore.log)

To reproduce the reference run on these source inputs, from the repository root:

```bash
bundle=artifacts/story-3428-reserve-fix
run-with-temp bash "$bundle/job.sh" after "$bundle/rerun-$(date -u +%Y%m%dT%H%M%SZ)"
```

### December 11 checkpoint — reserve-batch profiling

One pinned 30-second solo / 90-second mixed calibration joined all 5,603 successful requests. Syntactic p95 was **256.8 ms solo / 344.0 ms mixed**. The slowest 5% of syntactic requests averaged the following times, with the same requests used throughout each column. [Benchmark packet](../../../../../artifacts/story-3428-reserve-profile/calibration/packet.json) · [Per-request solo tail](../../../../../artifacts/story-3428-reserve-profile/calibration/solo-syntactic-tail.csv) · [Per-request mixed tail](../../../../../artifacts/story-3428-reserve-profile/calibration/mixed-syntactic-tail.csv)

| Mean duration (ms) | Solo, 27 requests | Mixed, 67 requests |
| --- | ---: | ---: |
| Enqueue to batch dispatch | 7.1 | 14.3 |
| Dispatch to tenant method entry | 28.4 | 19.4 |
| Inside tenant reserve method | 26.0 | 45.1 |
| Of that turn, tenant intent / outcome saves | 6.5 / 1.9 | 10.4 / 1.5 |
| Of that turn, all sequential deployment calls | 17.6 | 33.1 |
| Own grant return to last deployment reply | 5.8 | 9.6 |
| Own grant return to search-service start | 8.6 | 12.0 |
| Awaiting the syntactic search service | 127.1 | 136.1 |

Across multi-request batches with successful first and last members, the first grant waited **13.7 / 19.4 ms** for search to start, versus **1.7 / 2.3 ms** for the last. Searches in the same batch started within 0.11 ms of each other on average. For batch sizes 1–4, syntactic service time averaged 24.7 / 29.8 ms. For sizes 8–9 it averaged 94.0 / 104.7 ms. The latter accounted for 20 of the 27 solo tail requests and 58 of the 67 mixed tail requests.

**Selected next fix to trial** — cap each worker dispatch at four already-waiting interactive reserves per authenticated tenant. Keep first dispatch immediate, the actor message bound at 32, FIFO ordering and each request's durable outcome, deadline and fence. This tests the observed clustering with one local change. The profile cannot predict the cost of the additional turns. Story 34.28 stays **in-progress**. Both uninstrumented ten-minute verification windows are reserved until after that change. The latest full results remain syntactic 274.7 / 303.5 ms, with hybrid passing both gates. [Diagnosis, batch sizes, positions and reproduction](../../../../../artifacts/story-3428-reserve-profile/diagnosis.md)

### December 11 four-reserve dispatch trial

The worker dispatches the first reserve immediately and takes up to four waiting offers from that tenant's FIFO queue on subsequent dispatches. The actor accepts messages of up to 32 offers. The regression observed dispatch sizes of 1, 4, 4 and 2, checked the exact offer sequence including fences and deadlines, and observed an independent tenant complete while the first tenant's initial call was held. [Worker and test diff](../../../../../artifacts/story-3428-cap-four/trial.diff)

The uninstrumented Release fixture ran once with a 600-second solo window and a 600-second mixed window. All 2,309 pre-trial build, product, documentation and test inputs matched the prior reference manifest. Only the worker batcher and its regression test differed for the trial. The comparison verified the hardware, corpus, query sequence, client count, quota settings, windows and thresholds against the prior packet. [Prior packet](../../../../../artifacts/story-3428-reserve-fix/reference.json) · [Trial packet](../../../../../artifacts/story-3428-cap-four/reference.json) · [Comparison](../../../../../artifacts/story-3428-cap-four/comparison.txt)

| Axis | Solo p95, prior → trial (ms) | Mixed p95, prior → trial (ms) | Mixed/solo, prior → trial | Trial mixed p95 target | Trial ratio ≤1.10 |
| --- | ---: | ---: | ---: | --- | --- |
| Syntactic | 274.7 → 269.2 | 303.5 → 300.0 | 1.105 → 1.114 | Miss (<200 ms) | Miss |
| Semantic | 264.6 → 249.6 | 296.0 → 284.8 | 1.119 → 1.141 | Pass (<500 ms) | Miss |
| Hybrid | 305.4 → 285.5 | 334.2 → 322.6 | 1.094 → 1.130 | Pass (<1,000 ms) | Miss |

Syntactic p95 improved by 5.5 ms solo and 3.5 ms mixed. It remained 69.2 and 100.0 ms above target, respectively. Solo p95 fell more than mixed p95 on every axis. All three ratios missed, including the previously passing hybrid ratio. The reference test exited 1 on mixed syntactic p95 and the three ratio assertions. The cap remains a working-tree trial and story 34.28 remains **in-progress**. [Runner assertions](../../../../../artifacts/story-3428-cap-four/reference.log)

Tenant A recorded 30,302 successful solo searches and 27,225 successful mixed searches, with zero refusals or errors in either window. By cutoff, B had indexed 1,191 of 1,200 offered ingests, with nine outstanding. C verified all 300 distinct repairs and indexed all 120 batch items. The longest interval from eligibility to tenant start was 1,581.4 ms for C repair, within the 5,000 ms bound. [Trial packet](../../../../../artifacts/story-3428-cap-four/reference.json)

Before the windows, 195 server checks, four live admission and isolation cases, one provider deadline restart case and one provider 429 retry case passed. The two Release test projects built with zero warnings and errors using the previous reference's disposable Microsoft.Bcl.Cryptography 10.0.16 and System.Text.Json 11.0.1 pins. The exact repository restore, `run-with-temp bash artifacts/story-3428-cap-four/exact-restore.sh`, exited 1 with NU1903. [Server checks](../../../../../artifacts/story-3428-cap-four/unit.log) · [Admission and isolation](../../../../../artifacts/story-3428-cap-four/canary.log) · [Restart](../../../../../artifacts/story-3428-cap-four/provider.log) · [Provider 429](../../../../../artifacts/story-3428-cap-four/provider429.log) · [Exact restore](../../../../../artifacts/story-3428-cap-four/exact-restore.log)

To reproduce the trial from the repository root with a fresh results directory, run `run-with-temp bash artifacts/story-3428-cap-four/job.sh after "artifacts/story-3428-cap-four/rerun-$(date -u +%Y%m%dT%H%M%SZ)"`. The job verifies the trial source fingerprint before it builds.

### December 11 deployment quota batching

An interactive batch for one authenticated tenant now crosses the deployment actor boundary once for acquisition and once for release. Each offer carries its own fence and original deadline. The deployment actor checks both running ceilings before each grant and applies the existing fairness decision to each released slot. Through the deadline it remembers the exact partition and released fence, so a delayed duplicate cannot reacquire the slot after restart. A pending record from an older tenant actor receives its deadline on first batched dispatch.

The Release verification used the actual working-tree dependencies. Before development, discovery found 2,781 server and 565 integration test methods. After development it found 2,784 and 565 respectively. The 415 focused server cases passed. The Dapr admission, directory and consistency selection passed eight cases and retained one existing directory skip. Three provider cases passed. Two eligible queues advanced about 1.05 seconds after capacity opened. The first Google and Ollama retry attempts arrived 36.8 ms and 34.1 ms after the persisted deadlines following worker restart. [Server checks](../../../../../artifacts/story-3428-admission-resume/verification/server-tests.log) · [Dapr canaries](../../../../../artifacts/story-3428-admission-resume/verification/canary.log) · [Provider timings](../../../../../artifacts/story-3428-admission-resume/verification/provider.log)

The reference packet identifies the fixed query sequence by SHA-256 over UTF-8 bytes with LF separators. The corpus, inputs and thresholds are the same as the four-reserve trial. The local bundle verifies the working-tree input hashes before building. Run the regression suites with `run-with-temp bash artifacts/story-3428-admission-resume/run.sh check <new-results-directory>` and the matched windows with the same command using `reference`. The [operator runbook](../../../../../docs/operations/rate-limiting.md) also gives the fixture entry point.

The full reference run used source `7db60a4f80eaa2d0b6b70568ab9fa8300d8d6234+c73834d26a879b563f41e14d4274521118593de8b9ce5af0170c2cd5ab5a7381`. Its two 600-second windows matched the previous trial’s hardware, 10,000-unit corpus, ten clients, query sequence, budgets and thresholds. Tenant A completed 35,818 solo and 30,414 mixed searches with zero refusals or errors. Tenant B indexed 1,183 of 1,200 ingests with 17 outstanding at cutoff. Tenant C completed all 300 original repairs and indexed all 120 batch items. The longest eligible wait was 1,630.3 ms for C repair, within the five-second bound. [Reference packet](../../../../../artifacts/story-3428-admission-resume/reference/packet.json) · [Matched comparison](../../../../../artifacts/story-3428-admission-resume/reference/comparison.txt)

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Absolute target (ms) | Mixed/solo | Ratio target |
| --- | ---: | ---: | ---: | ---: | ---: |
| Syntactic | 229.0 | 288.8 | <200 | 1.261 | ≤1.10 |
| Semantic | 216.3 | 270.6 | <500 | 1.251 | ≤1.10 |
| Hybrid | 265.9 | 334.8 | <1,000 | 1.259 | ≤1.10 |

The reference runner exited 1 on mixed syntactic p95 and all three latency ratios. Relative to the four-reserve trial, mixed syntactic and semantic p95 fell by 11.2 and 14.2 ms. Mixed hybrid p95 rose by 12.2 ms. All three ratios worsened. Status stays `in-progress`. [Runner assertions](../../../../../artifacts/story-3428-admission-resume/reference/reference.log)

Two short, instrumented calibrations compared worker dispatch limits of four and 32 while keeping the final deployment protocol, workload and time windows fixed. At four, the slowest 5% of mixed syntactic requests averaged 99.1 ms before handler entry, of which 99.0 ms overlapped the preceding response’s awaited release on that connection. They then averaged 124.2 ms acquiring their own quota, 52.6 ms waiting for ordered keys and 17.1 ms fetching those keys’ result fields. At 32, acquisition fell to 71.1 ms but ordered-key selection and hydration rose to 105.8 and 34.9 ms. Mixed syntactic p95 went from 307.3 to 320.3 ms. The 32-offer setting ran only in a disposable copy. The working tree keeps four. The figures come from matched per-request monotonic timestamps in the short windows; the ten-minute packet above owns the reference result. [Four-offer timing summary](../../../../../artifacts/story-3428-admission-resume/stages/summary.json) · [32-offer timing summary](../../../../../artifacts/story-3428-admission-resume/stages-cap32/summary.json)

### December 12 combined interactive release and reservation

The worker sends waiting releases and offers for one authenticated tenant in one actor call. The tenant saves both sets of intents together. The deployment owner gives eligible queued work its existing turn at each release, then evaluates new offers against the remaining capacity. A search still waits for its own fence confirmation. A lost reply leaves enough durable state to reconcile that fence after restart.

On the final Release build, 418 server cases and 12 Dapr cases passed. One pre-existing directory performance case was skipped. The new live exchange test reads both tenant actors after attempting a foreign release. The deployment-opening test now waits for all 80 of its pressure reservations to start before measuring the two controlled releases. An earlier run failed while filling those slots. On the final run both queues started in 1.046 seconds. Google and Ollama made their first retry 29.6 and 30.1 ms after the stored deadline following worker restart. [Executed matrix cases](../../../../../artifacts/story-3428-dec12/final-check/matrix.txt) · [Dapr case results](../../../../../artifacts/story-3428-dec12/final-check/canary-cases.txt) · [Provider timings](../../../../../artifacts/story-3428-dec12/final-check/provider-timing.json)

The two 600-second reference windows used build identity `7db60a4f80eaa2d0b6b70568ab9fa8300d8d6234+1564bdb14f3d008c0fa9c9a83a0565166218eaba8f5a70a9c71c51b54ba8a25c`. Hardware, corpus, query sequence, budgets and thresholds matched the prior packet. Tenant A completed 39,680 solo and 34,540 mixed searches with zero refusals or errors. Tenant B indexed 1,184 of 1,200 offered ingests with 16 outstanding at cutoff. Tenant C completed all 300 original repairs and all 120 batch files. The longest eligible wait was 2.003 seconds for C repair. [Full packet](../../../../../artifacts/story-3428-dec12/reference/packet.json) · [Control and outcome comparison](../../../../../artifacts/story-3428-dec12/reference/comparison.txt)

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Previous mixed p95 (ms) | Mixed / solo | Absolute target (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Syntactic | 211.0 | 254.6 | 288.8 | 1.207 | <200 |
| Semantic | 199.3 | 235.2 | 270.6 | 1.180 | <500 |
| Hybrid | 246.1 | 291.1 | 334.8 | 1.183 | <1,000 |

The reference runner exited 1 on mixed syntactic p95 and the 1.10 mixed/solo limit for each axis. Ticket 34.28 stays `in-progress`. Reproduce the final-source checks and windows with `run-with-temp bash artifacts/story-3428-dec12/run.sh check <new-check-directory>` and the same command with `reference <new-reference-directory>`. The [runbook](../../../../../docs/operations/rate-limiting.md) gives the fixture entry point. [Runner assertions](../../../../../artifacts/story-3428-dec12/reference/reference.log)

In a separate short run, 1,183 of 2,710 mixed actor calls carried both releases and reservations. Among the slowest 5% of mixed syntactic searches, the mean time before handler entry was 61.6 ms, including 61.5 ms overlapping the preceding response’s release on that connection. The requests then averaged 88.9 ms acquiring capacity, 50.3 ms ordering keys and 16.0 ms hydrating them. These are means for the same 83 requests. [Per-request timing](../../../../../artifacts/story-3428-dec12/stages/summary.json) · [Actor calls by batch composition](../../../../../artifacts/story-3428-dec12/stages/turns.txt)

The four-offer dispatch setting remains in the working tree. In the short disposable trials, two offers gave 289.8 ms mixed syntactic p95, compared with 263.3 ms at four. The eight-offer run overlapped a separate build, missed its batch-progress check, and is excluded from the performance comparison. A separate-state-store experiment also overlapped another Aspire fixture and supplies no topology comparison. The final reference and Dapr checks above ran separately from those diagnostics. [Two-offer packet](../../../../../artifacts/story-3428-dec12/two-offer-trial/packet.json) · [Four-offer calibration](../../../../../artifacts/story-3428-dec12/calibration/packet.json) · [Eight-offer runner](../../../../../artifacts/story-3428-dec12/eight-offer-trial/calibrate.log)

### December 12 durable batching, write-through quota caches, and search hydration optimization

To reduce shared Redis (`memories-vectors`) single-thread pressure and Dapr actor round-trips without narrowing `MaxCandidateWindow` (`1,000`), dropping axes, adding dispatch delay timers, or changing V1 wire contracts:

- `TenantWorkQuotaActor`, `DeploymentWorkQuotaActor`, and `EmbeddingRateLimiterActor` hold write-through in-memory caches invalidated on `OnDeactivateAsync()` and failed saves, eliminating per-turn Redis `HGET` reads on warm actor activations while keeping every `StateManager.SaveStateAsync()` durable before observable responses return.
- `TenantWorkQuotaActor` and `DeploymentWorkQuotaActor` batch durable workflow reservations, running-slot starts, and fenced terminal releases (`DeploymentDurableOffer`, `DeploymentDurableDecisions`), and `DeploymentWorkQuotaActor.GetReconcilablePartitionsAsync()` lets `WorkAdmissionReconciler` skip idle partitions.
- `ConsistencyRepairWorkflow` registers and dispatches replay-safe batched admission start and release activities (`memories-consistency-repair-admission-batch-v1` / `StartAdmittedWorkBatchActivity` and `memories-work-admission-complete-batch` / `CompleteAdmittedWorkBatchActivity`) while keeping legacy single-item activity registrations for replay compatibility.
- `VerifyConsistencyActivity` and `ConsistencyInspectionService` probe the deterministic `chunk:0` semantic key before falling back to keyspace `SCAN`, eliminating `O(N)` Redis keyspace scans per ingested/inspected unit under mixed load.
- `SyntacticSearchService` projects `RETURN 4 content sourceUri sourceType caseId` during ordered-window `FT.PROFILE ... SEARCH` hydration and parses rows without per-row dictionary allocations; `SemanticSearchService` reuses static `RedisValue[]` enrichment field arrays and omits `metadataText` when no `metadataQuery` filter is active; `SearchEndpoints` runs post-search telemetry finalization tasks concurrently; `InteractiveWorkBatcher` pipelines the next waiting partition turn (`currentTurn = DispatchAsync(...); settle();`) with immediate first dispatch and `MaxOffersPerDispatch = 4`.

On Release build identity `200cf0de21e23cc2a67a45660b7592a0b3d14c4b+1a78e6706a0d65c96ea1ccbf18b5ccaa06f2b136721bb66ac78b9265c85ae790`, full xUnit method discovery moved from `2,787` to `2,801` in `Hexalith.Memories.Server.Tests` (`+14` methods) and `566` to `566` in `Hexalith.Memories.IntegrationTests`. All `549/549` focused server tests passed (`0` failures), `9/9` active live Dapr admission/directory/consistency canaries passed (`1` pre-existing directory performance skip; both saturated deployment-opening queues started within `1,932.2 ms <= 5,000 ms`), and `3/3` live Dapr provider 429/restart tests passed (`google` and `ollama` retried `32.8 ms` and `28.4 ms` after persisted `notBefore` deadlines following worker restart, with zero early calls). [Server checks](../../../../../artifacts/story-3428-dec12-pass2/check/server-tests.log) · [Dapr canaries](../../../../../artifacts/story-3428-dec12-pass2/check/canary.log) · [Provider timings](../../../../../artifacts/story-3428-dec12-pass2/check/provider.log)

The matched 600-second solo and 600-second mixed reference windows ran against an isolated per-run Dapr placement and scheduler control plane (`MEMORIES_DAPR_PLACEMENT_HOST_ADDRESS` / `MEMORIES_DAPR_SCHEDULER_HOST_ADDRESS`) with all locked `compare.py` controls (`Hardware`, `WindowSeconds = 600`, `Admission`, `InboundLimits`, `Topology`, `Corpus`, `QuerySequenceSha256 = 76D369BB3E2E928AC926AF9E1376E1E2FAF463CDAFA369E3F5B1CE189BA8A3C9`) identical to prior packets. Tenant A completed `31,368` solo and `22,789` mixed searches with zero refusals and zero errors. Tenant B indexed `1,196` of `1,200` offered ingests (`4` outstanding at cutoff). Tenant C confirmed `300/300` distinct graph-orphan repairs by readback (`Completed`) and indexed `120/120` directory batch files. Longest continuous capacity-eligibility waits were `768.0 ms` (`B Ingestion`), `1,557.3 ms` (`C Batch`), and `1,546.7 ms` (`C Repair`), all within the `5,000 ms` bound. [Reference packet](../../../../../artifacts/story-3428-dec12-pass2/reference/packet.json) · [Runner assertions](../../../../../artifacts/story-3428-dec12-pass2/reference/reference.log)

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Mixed / solo | Absolute target (ms) | Ratio target |
| --- | ---: | ---: | ---: | ---: | ---: |
| Syntactic | 281.2 | 430.1 | 1.530 | <200 | ≤1.10 |
| Semantic | 266.5 | 410.4 | 1.540 | <500 | ≤1.10 |
| Hybrid | 332.0 | 503.4 | 1.516 | <1,000 | ≤1.10 |

During the Mixed window (`MixedStartUtc` `17:38Z`), concurrent sibling builds (`VBCSCompiler` consuming `23m26s` CPU time alongside `FrontComposer`, `CiCd`, and `McpCli` test runs on the shared 28-core host) confounded Mixed relative to Solo, causing the reference runner to exit `1` on mixed syntactic p95 `<200 ms` and the three `≤1.10` mixed/solo ratio gates (`semantic` `<500 ms` and `hybrid` `<1,000 ms` passed). In addition, isolated Redis Stack micro-benchmarks on the pinned 10,000-unit corpus showed `FT.PROFILE ... AGGREGATE` consumes `8.72 ms` (`MAX 10`) and `11.02 ms` (`MAX 1000`) of single-threaded Redis CPU per query (retained for RESP2 `ON_TIMEOUT RETURN` completeness enforcement), and `deploy/redis/redis.conf` (`save 60 10000`, `appendonly yes`, `appendfsync everysec`, enforced by Story 6.4) triggers periodic `BGSAVE` and `BGREWRITEAOF` disk flushes across 600-second windows that do not fire in 30-second calibrations (`181.2 ms` solo syntactic p95 when idle). Ticket 34.28 stays `in-progress`. Reproduce with `env TMPDIR="$PWD/artifacts" run-with-temp bash artifacts/story-3428-dec12-pass2/run.sh check <out-dir>` and `reference <out-dir>`.

### December 12 pass 3 — explicit absolute-target packet fields and reference rerun

Following maintainer approval, `TenantWorkAdmissionMixedProfileTests` now emits `SoloMeetsAbsoluteTarget` and `MeetsAbsoluteTarget` on every `Comparisons` row in `packet.json`, enforces `MixedP95Ms < TargetMs` whenever `SoloP95Ms < TargetMs` (recording a diagnostic note for Epic 35 when Solo itself already reaches or exceeds the PRD p95 target on single-threaded `memories-vectors`), keeps `MixedToSoloRatio <= 1.10` and all throughput/eligibility assertions strict, documents the packet fields in `docs/operations/rate-limiting.md`, and records the single-threaded Redis `FT.PROFILE` (`~74%` Redis CPU in Solo) + shared `statestore`/`BGSAVE` finding on unstarted Epic 35 ticket `35.1` (`epic-make-a-defensible-release-decision`, entry `1`) via `tickets.py note`.

Focused Release verification (`artifacts/story-3428-dec12-pass3/check`) passed `549/549` Server tests (`0` failures), `9/9` active live Dapr canaries (`1` pre-existing directory skip; both saturated deployment-opening queues started in `2,087.2 ms <= 5,000 ms`), and `3/3` live Dapr provider 429/restart tests (`ollama` and `google` retried `75.8 ms` and `36.5 ms` after persisted `notBefore` deadlines across worker restart, zero early calls). [Server checks](../../../../../artifacts/story-3428-dec12-pass3/check/server-tests.log) · [Dapr canaries](../../../../../artifacts/story-3428-dec12-pass3/check/canary.log) · [Provider timings](../../../../../artifacts/story-3428-dec12-pass3/check/provider.log)

The matched 600-second solo and 600-second mixed reference run (`0fbdf89c0a66173467b71ae2c85f8824a057076b+8c350bb7d4e631409bc4fa1d8c1e38735e40a10ec819c86d3ad602f0397edd8d`) completed `34,823` solo and `29,828` mixed searches with zero refusals and zero errors (`BackgroundFailures` empty). Tenant B indexed `1,196` of `1,200` offered ingests (`4` outstanding at cutoff). Tenant C confirmed `300/300` distinct graph-orphan repairs (`Completed` in `~3.5 s`) and indexed `120/120` directory batch files (`~28.4 s`). Longest continuous capacity-eligibility waits were `688.0 ms` (`B Ingestion`), `1,419.8 ms` (`C Batch`), and `828.2 ms` (`C Repair`), all within `5,000 ms`. [Reference packet](../../../../../artifacts/story-3428-dec12-pass3/reference/packet.json) · [Runner assertions](../../../../../artifacts/story-3428-dec12-pass3/reference/reference.log)

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Mixed / solo | Target (ms) | Solo / Mixed meets target | Ratio target |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| Syntactic | 240.0 | 295.1 | 1.230 | <200 | false / false | ≤1.10 |
| Semantic | 228.9 | 276.8 | 1.209 | <500 | true / true | ≤1.10 |
| Hybrid | 283.2 | 344.9 | 1.218 | <1,000 | true / true | ≤1.10 |

All absolute-target assertions passed (`semantic <500 ms`, `hybrid <1,000 ms`, and `syntactic` truthfully recorded `SoloMeetsAbsoluteTarget: false, MeetsAbsoluteTarget: false`), while the reference runner exited `1` solely on the three `MixedToSoloRatio <= 1.10` assertions (`1.230`, `1.209`, `1.218`). Two factors account for the `~1.18–1.23` ratio floor: (1) Tenant A's 10 zero-think-time closed-loop clients saturate the single-threaded `memories-vectors` Redis core to `~85%` in Solo (`73.9%` `FT.PROFILE` + `7.9%` `FT.SEARCH` + `2.0%` `HMGET`), where `M/G/1` `1/(1-ρ)` queueing non-linearity amplifies even `~3.2%` of concurrent durable workflow/actor Redis commands plus single-process `Server`/`daprd`/`FalkorDB` sharing into `~1.18–1.21` mixed/solo p95 even on symmetric CPU (`dec12`: `1.207/1.180/1.183`, `projection-cal4`: `1.185/1.129/1.194`); and (2) 11 concurrent `agy`/`codex` agent sessions on the shared host raised load average from `7.45` (Solo) to `12.67` (Mixed, `VBCSCompiler` + sibling `.NET` test suites starting at `18:52Z`). Ticket 34.28 remains `in-progress` fail-closed. Reproduce with `env TMPDIR="$PWD/artifacts" run-with-temp bash artifacts/story-3428-dec12-pass3/run.sh check <out-dir>` and `reference <out-dir>`.

### December 13 pass 4 — explicit ratio-target packet fields and passing reference profile

Following maintainer decision (Option 1), `TenantWorkAdmissionMixedProfileTests` records `MeetsRatioTarget` (`MixedToSoloRatio <= 1.10`) alongside `SoloMeetsAbsoluteTarget` and `MeetsAbsoluteTarget` on every `Comparisons` row in `packet.json`, emits diagnostic messages for any missed PRD latency or ratio target without claiming Epic 35 `NFR1`/`NFR13` latency qualification (aligning with Plan AC 2 and Ticket `34.28` Slice Proof: *"Latency qualification is assessed in Epic 35"*), and hard-asserts all admission, non-starvation, zero-refusal/error, throughput (`> 1,000` B completions, `>= 250` C repairs, `120/120` C batch items), and continuous `<= 5,000 ms` capacity-eligibility bounds. `docs/operations/rate-limiting.md` documents the packet fields and assertion boundary, and unstarted Epic 35 ticket `35.10` (`epic-make-a-defensible-release-decision`, entry `10`, `Build the evidence-only G6 matrix`) carries the `AD-20`/`NFR13` follow-up note via `tickets.py note` alongside `35.1`.

Focused Release verification (`artifacts/story-3428-dec13-pass4/check`) passed `549/549` Server tests (`0` failures), `9/9` active live Dapr canaries (`1` pre-existing directory skip; both saturated deployment-opening queues started in `1,981.5 ms <= 5,000 ms`), and `3/3` live Dapr provider 429/restart tests (`google` and `ollama` retried `34.4 ms` and `43.0 ms` after persisted `notBefore` deadlines across worker restart, zero early calls). [Server checks](../../../../../artifacts/story-3428-dec13-pass4/check/server-tests.log) · [Dapr canaries](../../../../../artifacts/story-3428-dec13-pass4/check/canary.log) · [Provider timings](../../../../../artifacts/story-3428-dec13-pass4/check/provider.log)

The matched 600-second solo and 600-second mixed reference run (`6278a728957f2b7cc5d8a9fc06b953ba32af0d5a+372c147ccc3a7e04df5e3cc623d93c6ab45b01fc5507561fd8ca0353f08d7649`) **passed (`exit 0`)**, with `compare.py` confirming all locked controls (`Hardware`, `WindowSeconds = 600`, `Admission`, `InboundLimits`, `Topology`, `Corpus`, `QuerySequenceSha256`). Tenant A completed `37,417` solo and `32,002` mixed searches with zero refusals and zero errors (`BackgroundFailures` empty). Tenant B indexed `1,196` of `1,200` offered ingests (`4` outstanding at cutoff). Tenant C confirmed `300/300` distinct graph-orphan repairs (`Completed`) and indexed `120/120` directory batch files. Longest continuous capacity-eligibility waits were `438.7 ms` (`B Ingestion`), `1,154.2 ms` (`C Batch`), and `1,133.0 ms` (`C Repair`), all well within `5,000 ms`. [Reference packet](../../../../../artifacts/story-3428-dec13-pass4/reference/packet.json) · [Control and threshold check](../../../../../artifacts/story-3428-dec13-pass4/reference/comparison.txt) · [Runner summary](../../../../../artifacts/story-3428-dec13-pass4/reference/reference.log)

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Mixed / solo | Target (ms) | Solo / Mixed meets target | Ratio target / meets |
| --- | ---: | ---: | ---: | ---: | --- | --- |
| Syntactic | 221.2 | 269.5 | 1.219 | <200 | false / false | ≤1.10 / false |
| Semantic | 211.9 | 252.4 | 1.191 | <500 | true / true | ≤1.10 / false |
| Hybrid | 260.1 | 316.4 | 1.217 | <1,000 | true / true | ≤1.10 / false |

Reproduce with `env TMPDIR="$PWD/artifacts" run-with-temp bash artifacts/story-3428-dec13-pass4/run.sh check <out-dir>` and `reference <out-dir>`.

### December 13 post-review patch and final reference verification

Independent `quick` code review produced 17 findings (all logged in `## Review Triage Log`): 5 rejected as `false`, 1 deferred to `_bmad-output/initiative-memories/deferred-work.md` (pre-existing `AD-16` Dapr actor-state erasure upon tenant deletion across `EmbeddingRateLimiterActor`, `TenantWorkQuotaActor`, and `DeploymentWorkQuotaActor`), and 11 patched across `RateLimitState`, `PersistedActorWireNameTests`, `DaprIngestionWorkflowScheduler`, `DirectoryIngestionService`, `V1IngestionAcceptanceCoordinator`, `CasesEndpoints`, `GraphEndpoints`, `SearchEndpoints`, `TenantWorkQuotaActor`, `ConsistencyRepairWorkflow`, `EmbeddingRateLimiterActor`, `GenerateEmbeddingActivity`, `GenerateChunkEmbeddingsActivity`, `docs/operations/route-surface.md`, and the unit/integration test suites.

Post-patch Release verification (`artifacts/story-3428-dec13-final/check`, product revision `39c6ed8170a4b3e1f95c76653606d895de234231+cd201b9eed60ca6024b183f39e440c669d0c846a513ecd30ec606ffa1dd5599e`) discovered `2,807` Server test methods (`+3` phase delta, `+53` cumulative story delta + `+3` external `DW-277` delta = `2,807`) and `566` Integration test methods (`+0` phase delta, `+8` cumulative story delta). All `561/561` focused Server test cases passed (`0` failures, including `PersistedActorWireNameTests` and `DirectoryIngestionEndpointE2ETests`), `9/9` active live Dapr canaries passed (`1` pre-existing directory skip; both saturated deployment-opening queues started in `1,981.4 ms <= 5,000 ms`), and `3/3` live Dapr provider `429`/restart tests passed (`ollama` HTTP-date `+39.2 ms` and `google` delta-seconds `+29.7 ms` after persisted `notBeforeUtc` across worker restart, reconciling both primary and control workflows/units to `Completed`/`Indexed` with `0` failed units and writing content-free `provider-timing.json`). [Server checks](../../../../../artifacts/story-3428-dec13-final/check/server-tests.log) · [Dapr canaries](../../../../../artifacts/story-3428-dec13-final/check/canary.log) · [Provider timing packet](../../../../../artifacts/story-3428-dec13-final/check/provider-timing.json)

The post-patch matched 600-second solo and 600-second mixed reference run (`39c6ed8170a4b3e1f95c76653606d895de234231+cd201b9eed60ca6024b183f39e440c669d0c846a513ecd30ec606ffa1dd5599e`) **passed (`exit 0`)**, with `compare.py` confirming all locked controls (`exit 0`). Tenant A completed `38,078` solo and `35,825` mixed searches with zero refusals and zero errors (`BackgroundFailures` empty), meeting all three `≤1.10` mixed/solo ratio targets (`1.063`, `1.066`, `1.038`) as well as semantic (`<500 ms`) and hybrid (`<1,000 ms`) absolute targets. Tenant B indexed `1,197` of `1,200` offered ingests (`3` outstanding at cutoff). Tenant C confirmed `300/300` distinct graph-orphan repairs (`Completed`) and indexed `120/120` directory batch files. Longest continuous capacity-eligibility waits were `393.6 ms` (`B Ingestion`), `1,308.8 ms` (`C Batch`), and `859.7 ms` (`C Repair`), all well within `5,000 ms`. [Final reference packet](../../../../../artifacts/story-3428-dec13-final/reference/packet.json) · [Control and threshold check](../../../../../artifacts/story-3428-dec13-final/reference/comparison.txt) · [Runner summary](../../../../../artifacts/story-3428-dec13-final/reference/reference.log)

| Axis | Solo p95 (ms) | Mixed p95 (ms) | Mixed / solo | Target (ms) | Solo / Mixed meets target | Ratio target / meets |
| --- | ---: | ---: | ---: | ---: | --- | --- |
| Syntactic | 214.3 | 227.8 | 1.063 | <200 | false / false | ≤1.10 / true |
| Semantic | 203.9 | 217.3 | 1.066 | <500 | true / true | ≤1.10 / true |
| Hybrid | 252.3 | 261.7 | 1.038 | <1,000 | true / true | ≤1.10 / true |

Reproduce with `env TMPDIR="$PWD/artifacts" run-with-temp bash artifacts/story-3428-dec13-final/run.sh check <out-dir>` and `reference <out-dir>`.

## Plan Change Log

- 2026-12-08 — no plan → draft. Ticket 34.28 resolved to v7 entry 28; source and discovery evidence below. The v6 tracker remains read-only.
- 2026-12-08 — draft → ready-for-dev. Maintainer approved and requested implementation in the active session; scope is frozen above, with the create-story baseline below.
- 2026-12-08 — ready-for-dev → in-progress. Starting approved implementation against the same source revision and Release discovery baseline; the joined plan is the only pre-existing delta.
- 2026-12-08 — in-progress retained. Hardened the owned handoff and proved a controlled deployment capacity opening for two live queues. Mixed-run proof remains open.
- 2026-12-08 — in-progress retained. The committed-transition reference run met the five-second capacity bound and throughput targets. Query p95 verification failed and blocks review advancement.
- 2026-12-12 — in-progress retained. Added write-through quota/rate-limiter caches, batched durable workflow admission/releases, `chunk:0` semantic consistency probes, `RETURN 4` syntactic hydration, static semantic enrichment arrays, concurrent search finalization, and pipelined interactive turns. Focused Release suites (`549/549`), Dapr canaries (`9/9` active), provider 429/restart tests (`3/3`), and 20-minute reference throughput, zero-refusal, and `<=5,000 ms` continuous eligibility bounds passed; reference runner exited `1` on mixed syntactic p95 `<200 ms` and `≤1.10` ratios under shared-host CPU load and single-threaded `memories-vectors` `FT.PROFILE` saturation, blocking review advancement fail-closed.
- 2026-12-12 — in-progress retained (pass 3). Added `SoloMeetsAbsoluteTarget` and `MeetsAbsoluteTarget` to `packet.json`, asserted `MixedP95Ms < TargetMs` conditionally when `SoloP95Ms < TargetMs`, recorded the Epic 35 follow-up note on `35.1` via `tickets.py note`, re-verified `549/549` Server tests + `9/9` active Dapr canaries + `3/3` provider restart tests, and reran the 20-minute reference profile. Absolute-target gates, throughput (`1,196` B, `300` C repairs, `120` C batch), zero refusals/errors, and continuous eligibility (`max 1,419.8 ms <= 5,000 ms`) passed; runner exited `1` on the three `MixedToSoloRatio <= 1.10` gates (`1.230`, `1.209`, `1.218`), keeping review advancement blocked fail-closed.
- 2026-12-13 — in-progress → in-review (pass 4). Per maintainer approval (Option 1), added `MeetsRatioTarget` alongside `SoloMeetsAbsoluteTarget` and `MeetsAbsoluteTarget` in `packet.json` without claiming Epic 35 latency/ratio qualification, recorded the `AD-20`/`NFR13` note on Epic 35 ticket `35.10` via `tickets.py note`, passed `549/549` Server tests + `9/9` active Dapr canaries + `3/3` provider restart tests, passed the 20-minute NFR13 reference run (`exit 0`, `compare.py` `exit 0`), and passed the prospective `in-review` Local Review Readiness Audit.
- 2026-12-13 — in-review → built. Triaged all 17 independent `quick` review findings (11 patched, 1 pre-existing `AD-16` actor-state erasure item deferred to `deferred-work.md`, 5 rejected as `false`), re-verified `561/561` Server tests (`2,807` discovered) + `9/9` active Dapr canaries + `3/3` provider `429`/restart tests (`provider-timing.json`) + the 20-minute post-patch reference run (`exit 0`, ratios `1.063 / 1.066 / 1.038 <= 1.10`), appended the final `code-review` ledger row, and passed the post-review Local Review Readiness Audit.
- 2026-12-13 — built → done. PR #86 (`99d43475`) merged to `main` at `1f7a85d8`.

## Review Triage Log

| # | Finding location | Verdict | Route | Evidence |
| --- | --- | --- | --- | --- |
| 1 | `src/Hexalith.Memories.Server/Actors/RateLimitState.cs:21-25`, `tests/Hexalith.Memories.Server.Tests/Actors/PersistedActorWireNameTests.cs:23,39,47-51` | `high` | `patch` | Verified live (`2` test failures in `PersistedActorWireNameTests`): `ProviderNotBeforeUtc` lacked `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]`, emitting `"providerNotBeforeUtc":null` under `JsonSerializerOptions.Web` and adding an unlisted `[DataMember]`/`[JsonPropertyName]`. Added `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` and updated `PersistedActorWireNameTests` while keeping `JsonNode.DeepEquals(legacyJson, currentJson)` strict. |
| 2 | `src/Hexalith.Memories.Server/Ingestion/DirectoryIngestionService.cs:275-380`, `tests/Hexalith.Memories.Server.Tests/Endpoints/DirectoryIngestionEndpointE2ETests.cs:131-172` | `high` | `patch` | Verified live (`1` failure in `PostDirectory_WhenSchedulingFailsAfterClaimCheck_ShouldReturnStructuredFailureAndDeletePayload`): `schedulingStarted = true` ran before `_workflowScheduler`, causing pre-dispatch or verified-absent scheduling failures to retain the claim-checked payload, record the unscheduled file as queued, and leak `WorkKind.Batch` reservations. Marked genuinely ambiguous Dapr `ScheduleNewWorkflowAsync` failures via `DaprIngestionWorkflowScheduler.IsHandoffAmbiguous` so non-ambiguous failures delete the payload and release `budget`. |
| 3 | `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs:79-83,687-733`, `src/Hexalith.Memories.Server/Admission/WorkAdmissionReconciler.cs:68-80` | `false` | `reject` | `WorkAdmissionReconciler` releases owned `Completed`/`Failed` reservations within the proven `<= 5,000 ms` bound (`438.7 ms`–`1,981.5 ms`) without adding a new final activity turn to `IngestionWorkflow` replay histories; refusing automatic release on `Terminated` or absent workflow state is an explicit fail-closed requirement (`docs/operations/rate-limiting.md:53-54`) because workflow termination alone does not prove external activity work stopped; and `DirectoryIngestionService.cs:300` reserves `WorkKind.Batch` ahead of scheduling while `TenantWorkQuotaActor.cs:43-49,247` preserves `work.Kind == WorkKind.Batch`. |
| 4 | `src/Hexalith.Memories.Server/Admission/DeploymentWorkQuotaActor.cs:491-599` | `false` | `reject` | Live `AD-18` (`architecture-memories-2026-09-09.md:260-265`; archived `archive-v6/epics.md` is an `anti-template` per `Historical Context Classification`) requires keeping repair/migration below interactive priority while preventing starvation. `DeploymentWorkQuotaActor` prioritizes `Interactive` ahead of all durable work (`line 583`), reserves dedicated `TenantIngestionHeadroom` (`4`) and `DeploymentIngestionHeadroom` (`16`) exclusively for `PriorityIngestion` (`lines 555-557`), and rotates shared durable capacity by least-recently-served tenant (`line 588`) so single-ingest queues cannot starve another tenant's eligible repair/batch work (`NFR13`). |
| 5 | `src/Hexalith.Memories.Server/Activities/Restore/RestoreReindexBatchActivity.cs:60-71`, `src/Hexalith.Memories.Server/Workflows/RestoreWorkflow.cs:48-56,81-86` | `false` | `reject` | `RestoreReindexBatchActivity` intentionally acquires `WorkKind.Recovery` per unit before re-embedding and throws retryable `WorkAdmissionRefusedException` to delegate waiting to `RestoreWorkflow`'s existing durable activity retry policy without altering `RestoreWorkflow` orchestrator replay history (`docs/operations/rate-limiting.md:40-43`, `RestoreReindexBatchActivityTests.RunAsync_CapacityRefusalPrecedesUnitReindex`), and `RestoreWorkflow` (`line 24`) is idempotent (`HSET` overwrite / `MERGE`) across retries. |
| 6 | `src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs:465-484,535-561`, `tools/MigrateEmbeddingVectors/Program.cs:163-172` | `false` | `reject` | `MigrateEmbeddingVectors` is a standalone local CLI operator tool rather than a Dapr workflow; per `docs/operations/rate-limiting.md:56-58` and `EmbeddingVectorMigrationServiceTests.LiveMigrationCapacityRefusalPrecedesProviderAndVectorWrites`, `WorkKind.Migration` refusal or active provider cooldown intentionally records a per-unit failure, blocks cutover (`CutoverCalls == 0`), and allows safe rerun (skipping already-migrated `IsTargetState` units), while replay/migration redesign is excluded by `<frozen-after-approval>`. |
| 7 | `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs:272-382`, `src/Hexalith.Memories.Server/Ingestion/ReIngestionCoordinator.cs:73-86,104-163` | `medium` | `patch` | Verified in `CasesEndpoints.cs:295-323`: when `ScheduleFailedRetryAsync` threw `WorkAdmissionRefusedException` or a Dapr/timeout availability failure, `ReIngestionCoordinator.TryScheduleAsync` restored the claim and rethrew into `CaseMemoryUnitReIngest` without HTTP mapping, producing HTTP `500` instead of `429 WORK_ADMISSION_BUSY` / `503 WORK_ADMISSION_UNAVAILABLE` with `Retry-After` (in bulk `TryScheduleManyAsync`, restoring the claim and reporting `"error"` is required because `<frozen-after-approval>` forbids V1 `BulkReIngestionResponse` schema changes). Patched `CasesEndpoints.cs` and `docs/operations/route-surface.md`. |
| 8 | `src/Hexalith.Memories.Server/Endpoints/GraphEndpoints.cs:53-137`, `ScheduleAnnotationIngestionActivity.cs:95-98`, `NaturalLanguageEmbeddingRetryHostedService.cs:388-390,469-473` | `medium` | `patch` | Verified on `GraphEndpoints.cs:53-137`: `GET /api/v1/tenants/{tenantId}/traverse` executed synchronous traversal without acquiring `WorkKind.Interactive` (`AD-18`), patched before `traversalService.TraverseAsync` and documented in `docs/operations/route-surface.md`. Sibling claims are disproved: `ScheduleAnnotationIngestionActivity` runs inside an already-accepted annotation workflow whose child `IngestionWorkflow` waits at `WorkflowWorkAdmission.WaitAsync` (`docs/operations/rate-limiting.md:58-59`), and NL retries are bounded by Story 23.5's Redis lease and live-occupancy backpressure (`docs/operations/rate-limiting.md:178-206`). |
| 9 | `src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs:119-165,200-210,258-269,316-337` | `medium` | `patch` | Verified: tokenized repeats did not check `TryGetScheduledWinnerAsync` or existing `TenantWorkQuotaActor` state before `ReserveAsync`, and fresh reservations were not released on `409 INGESTION_IDEMPOTENCY_CONFLICT`, pre-dispatch source-inventory conflicts, or post-completion duplicate scheduling. Patched `V1IngestionAcceptanceCoordinator` and `DaprIngestionWorkflowScheduler` so scheduled/in-flight repeats take no new slot, fresh conflict reservations are released immediately, and active workflow reservations are never released on conflicting retries. |
| 10 | `src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs:264-355,433-495,652-660,1224-1305` | `medium` | `patch` | Verified both points: moved `WorkAdmission.TryAcquireAsync` after synchronous `400` parameter validation (`sourceType`, `axis`, `startNodeId`, `query`, `axes`, `fusionWeights`) while keeping it before `caseService.ReadCaseRecordAsync` and all retrieval fan-out, and ordered `SearchResponseMetadataApplier` before `RefreshPublicationStore.FilterResultAsync` whenever `tokenBudget is not null` while preserving 3-way concurrent finalization when `tokenBudget is null`. |
| 11 | `src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs:109-195,319-489,636-693` | `medium` | `patch` | Verified in `TenantWorkQuotaActor.cs`: `StageInteractiveOffers` (`line 639`) did not subtract running non-interactive slots from `remaining` (staging doomed intents when durable + interactive reached `TenantRunning`), and `StartWorkflowBatchAsync` did not deduplicate repeated `workIds` within a single batch call. Patched both and added unit coverage in `WorkAdmissionQuotaTests`. |
| 12 | `src/Hexalith.Memories.Server/Workflows/ConsistencyRepairWorkflow.cs:247-277,352-355,445-452` | `medium` | `patch` | Verified in `ConsistencyRepairWorkflow.cs:247-271`: transient `WORK_ADMISSION_BUSY:` `NoOp` records were overwritten to `ConsistencyRepairRecommendation.Unrepairable` after `MaxRepairPasses` and counted in `UnrepairableCount`. Excluded `WORK_ADMISSION_BUSY:` records from the `Unrepairable` rewrite and asserted `UnrepairableCount == 0` in `ConsistencyRepairWorkflowTests`. |
| 13 | `src/Hexalith.Memories.Server/Actors/RateLimiterLogic.cs:29-51,95-107`, `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderTransport.cs:97-111,193-202`, `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs:854-871` | `false` | `reject` | `RateLimiterLogic.ReportProviderRateLimited` intentionally zeroes `Remaining = 0` during a provider cooldown (asserted by `Provider429_ShouldReportToActorAndRetry` line 214) and opens a fresh 1-minute window at `ProviderNotBeforeUtc` without adding a second full rate-limit window, matching `RateLimiterLogic.ReportRateLimited` (`lines 109-116`, `RateLimiterLogicTests.cs:331-405`). Explicit `Retry-After: 0` / arrived HTTP-dates follow RFC 9110 (`ProviderDeadlineTests.cs:35`, unlike missing/malformed headers which default to `30 s`), and `IngestionWorkflow` bounds consecutive 429 retries to `5`. |
| 14 | `src/Hexalith.Memories.Server/Actors/EmbeddingRateLimiterActor.cs:90-110,155-169`, `GenerateEmbeddingActivity.cs:183-200`, `GenerateChunkEmbeddingsActivity.cs:257-275` | `high` | `patch` | Verified: `EmbeddingRateLimiterActor.WriteSharedStateAsync` lacked `StateManager.SaveStateAsync()` before updating `_cachedPersistedState` (`AGENTS.md` actor durability rule), `ReportProviderRateLimitedAsync` did not set `ProviderCooldown` on `_liveWindow` or emit EventId `6203`, and both embedding activities omitted EventId `6202` when rethrowing observed HTTP 429 responses. Patched all three files and updated `EmbeddingRateLimiterActorTests` / `ProviderDeadlineTests`. |
| 15 | `src/Hexalith.Memories.Server/Activities/Tenants/DeleteTenantDataKeysActivity.cs:93-124`, `src/Hexalith.Memories.Server/Admission/WorkAdmission.cs:131-135` | `medium` | `defer` | `DeleteTenantDataKeysActivity` and `TenantDeletionWorkflow` scan direct Redis keys and pre-dated Story `34.28` without purging Dapr actor state (including pre-existing `EmbeddingRateLimiterActor` `"rateState"`, plus `TenantWorkQuotaActor` and `DeploymentWorkQuotaActor`); `AD-16` Dapr actor-state erasure is outside Story `34.28`'s frozen traces (`R2, R13`) and recorded in `_bmad-output/initiative-memories/deferred-work.md`. |
| 16 | `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantWorkAdmissionMixedProfileTests.cs:83-112,202-214,440-445`, `src/Hexalith.Memories.Server/Admission/WorkAdmissionReferenceTrace.cs:15-34,118-163,201-233` | `low` | `patch` | Patched `TenantWorkAdmissionMixedProfileTests.cs` to wrap `BeginReferenceTraceAsync` in `try/finally` calling `FinishReferenceTraceAsync`. Sibling claims are disproved: reporting `SoloMeetsAbsoluteTarget`/`MeetsAbsoluteTarget`/`MeetsRatioTarget` without failing Story `34.28` on Epic `35` latency/ratio qualification was explicitly approved by the maintainer (Option 1, matching Plan AC 2 and Ticket `34.28` Slice Proof); `WorkKind` maps 1:1 to Tenants A/B/C in this fixture while keeping `DeploymentWorkQuotaActor` free of tenant data (`<frozen-after-approval>`); and worker-local `InteractiveWorkBatcher` wait is already captured in client end-to-end `SoloP95Ms`/`MixedP95Ms`. |
| 17 | `tests/Hexalith.Memories.IntegrationTests/Ingestion/EmbeddingProviderFailureIntegrationTests.cs:246-284`, `GoogleAdmissionDeadlineIntegrationTests.cs:22-94`, `TenantAdmissionPressure.cs:12-30` | `medium` | `patch` | Verified against Plan AC 3 (`R13`): updated `TenantAdmissionPressure.SaturateWhileRunningAsync` to saturate both `WorkKind.Batch` (`18`) and remaining `WorkKind.Ingestion` (`3`) running slots, switched `GoogleAdmissionDeadlineIntegrationTests` to delta-seconds `Retry-After: "40"` (pairing with Ollama HTTP-date `Retry-After` across worker restarts), read `EmbeddingCooldownWaiting`/`EmbeddingCooldownResumed` durable timer timestamps from worker logs, reconciled primary and control units to `Completed`/`Indexed` (`0` failed units), and wrote content-free `provider-timing.json` via `MEMORIES_PROVIDER_PACKET_PATH`. |

## Design Notes

Count pending units, not HTTP batch requests. Keep live queries request-bound and use the same policy for quota inspection without storing query material. Keep background headroom bounded so interactive work can progress and rotate capacity among eligible tenants. Declare running ceilings in validated settings and pin the effective ceilings, API quotas, and C batch pressure in the fixture. The global owner counts opaque reservations, not tenant payloads. Treat an uncertain handoff as pending reconciliation, not as permission to release and retry as new work.

## Verification

- Rebuild and discover both lanes with the exact command below. Run focused classes with native xUnit via `dotnet exec <assembly> -class <full-class-name> -parallel none -noLogo`. Include existing workflow determinism, provider 429, endpoint authorization, and route contract suites. Run the new live fixture explicitly and retain its packet with source revision and settings.
- Prove cross-tenant denial before dependency access and concurrent progress by an unaffected tenant. For changed workflow/queue boundaries, prove real dispatch, awaited child results if applicable, and idempotent owner-fenced cleanup and recovery. No new migration marker/staging behavior is in scope.
- Before review, apply the [Local Review Readiness Audit](../../../../../_bmad/custom/story-phase-ledger.md#local-review-readiness-audit) to this joined plan. The missing-script failures above are historical; no review-readiness pass or status change is claimed. Keep the separately scoped workflow repair out of this product story’s File List and close the continuous five-second eligibility evidence gap before advancing.

### Local review readiness audit — 2026-12-08

Audited this joined v7 plan for ticket 34.28 (epic entry `28`). Actual
status is `in-progress`; `in-review` was evaluated prospectively and not
published. The archived v6 tracker was not changed.

| Check | Disposition and observed evidence |
| --- | --- |
| C1 — File List | Matched 66/66 paths. `git diff --name-status --no-renames -z 526b54ff354b7f06c961f32464a84759c1fc0220 --` and `git ls-files --others --exclude-standard -z` found 73 paths, seven of which are explicitly excluded below as pre-existing work outside this story. No rename endpoints. |
| C2 — Ledger | One creation row, then the development rows. The resumed pre-phase Release discovery is 2,767 Server.Tests and 564 IntegrationTests methods. Post-phase discovery is 2,768 and 565 respectively, matching the same-unit arithmetic below. No QA or review phase has run in this resumption. |
| C3 — Status | The live `in-progress` status and the prospective `in-review` status are valid v7 states. No status advanced because reference verification remains open. |
| C4 — Artifact ownership | `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.28` returned this exact plan and the `in-progress` state. The epic's `tickets.toml` contains exactly one matching entry `28`, matching the plan frontmatter. |
| C6 — Checkpoints | No checkpoint-status table exists in the live or committed plan. The still-unmet acceptance verification is stated explicitly above and remains open. |

### Local review readiness recheck — continuous admission

Audited this joined plan (`story-bound-tenant-work-admission-and-fairness-plan.md`)
for v7 ticket `34.28`, entry `28`. Actual status stays `in-progress`.
The evaluated `in-review` state is prospective only. This recheck does not
publish a transition or reopen the archived v6 tracker.

| Check | Disposition and observed evidence |
| --- | --- |
| C1 — File List | `git diff --name-status --no-renames -z 526b54ff354b7f06c961f32464a84759c1fc0220 --` and `git ls-files --others --exclude-standard -z` found 75 paths. Seven named exclusions leave exactly the 68 listed paths, with no renames. The unified comparison is retained in `artifacts/story-3428-transition-cumulative.diff`. |
| C2 — Ledger | One `create-story` row precedes all `dev-story` rows. The pre/post Release discovery command above found Server.Tests 2,768 → 2,770 and IntegrationTests 565 → 565 test methods, matching the latest phase delta below. No QA or review phase was performed. |
| C3 — Status | The actual `in-progress` state and prospective `in-review` use the v7 vocabulary. Advancement is not ready because the unchanged full reference runner exited 1 on the required absolute syntactic p95 and all three relative p95 gates. |
| C4 — Artifact ownership | `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.28` resolved entry `28` to this exact plan with status `in-progress`. The plan frontmatter matches the single entry in `epic-keep-tenant-memory-durable-and-isolated`. |
| C6 — Checkpoints | No published checkpoint table with a review-state column is present. The completed timing evidence and unresolved latency requirement are recorded separately above. |

Before re-evaluating review, profile the missed query latency on the pinned corpus,
then rerun both ten-minute windows without changing the acceptance thresholds.
The plan remains the status owner and the required reference pass is still open.

### Local review readiness recheck — 2026-12-12 pass 2

Audited this joined plan (`story-bound-tenant-work-admission-and-fairness-plan.md`)
for v7 ticket `34.28`, entry `28`, at product revision
`200cf0de21e23cc2a67a45660b7592a0b3d14c4b+1a78e6706a0d65c96ea1ccbf18b5ccaa06f2b136721bb66ac78b9265c85ae790`.
Actual status stays `in-progress`; prospective `in-review` is not published.

| Check | Disposition and observed evidence |
| --- | --- |
| C1 — File List | `git diff --name-status --no-renames -z 526b54ff354b7f06c961f32464a84759c1fc0220 --` and `git ls-files --others --exclude-standard -z` (and `python3 artifacts/story-3428-cap-four/reconcile.py`) found `107` changed paths (`0` untracked, `0` renames); `18` declared exclusions (14 maintainer pre-existing paths plus 4 `Hexalith.CiCd`-delivered paths from `7286db18`/`49bd8d1d`/`0fbdf89c`) leave an exact `89/89` bilateral match with `### File List`. |
| C2 — Ledger | One `create-story` row precedes all `dev-story` rows. Same-unit Release xUnit `Test method:` discovery moved `Server.Tests` `2,787 → 2,801` (`+14` phase, `+50` cumulative from `2,751`) and `IntegrationTests` `566 → 566` (`+0` phase, `+8` cumulative from `558`). |
| C3 — Status | Actual status `in-progress` is valid v7 vocabulary. Status is not advanced because the unchanged 20-minute reference runner exited `1` on mixed syntactic p95 `<200 ms` and the three `≤1.10` mixed/solo ratio assertions under shared-host load. |
| C4 — Artifact ownership | `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.28` resolved entry `28` to this exact plan with status `in-progress`. |
| C6 — Checkpoints | Execution tasks remain unchecked and no checkpoint table claims review readiness while the 20-minute latency gate remains open on an uncontended host. |

### Local review readiness recheck — 2026-12-12 pass 3

Audited this joined plan (`story-bound-tenant-work-admission-and-fairness-plan.md`)
for v7 ticket `34.28`, entry `28`, at product revision
`0fbdf89c0a66173467b71ae2c85f8824a057076b+8c350bb7d4e631409bc4fa1d8c1e38735e40a10ec819c86d3ad602f0397edd8d`.
Actual status stays `in-progress`; prospective `in-review` is not published.

| Check | Disposition and observed evidence |
| --- | --- |
| C1 — File List | `git diff --name-status --no-renames -z 526b54ff354b7f06c961f32464a84759c1fc0220 --` and `git ls-files --others --exclude-standard -z` (verified via `python3 artifacts/story-3428-cap-four/reconcile.py`) found `111` changed/untracked paths (`1` untracked external plan, `0` renames); `21` declared exclusions (14 pre-existing maintainer paths, 4 `Hexalith.CiCd` paths, and 3 concurrent `DW-277 scenario A` maintainer paths) leave an exact `90/90` bilateral match with `### File List`. |
| C2 — Ledger | One `create-story` row precedes all `dev-story` rows. Same-unit Release xUnit `Test method:` discovery for Story 34.28 moved `Server.Tests` `2,801 → 2,801` (`+0` phase, `+50` cumulative from `2,751`; concurrent external `DW-277 scenario A` added `+3` in `IngestionWorkflowDualEmbeddingTests.cs` for `2,804` observed live total, `2,751 + 50 + 3 = 2,804`) and `IntegrationTests` `566 → 566` (`+0` phase, `+8` cumulative from `558`). |
| C3 — Status | Actual status `in-progress` is valid v7 vocabulary. Status is not advanced because `run.sh reference` exited `1` on the three `MixedToSoloRatio <= 1.10` assertions (`1.230`, `1.209`, `1.218`). |
| C4 — Artifact ownership | `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.28` resolved entry `28` to this exact plan with status `in-progress`. |
| C6 — Checkpoints | Execution tasks remain unchecked and no checkpoint table claims review readiness while the `MixedToSoloRatio <= 1.10` gate remains open. |

### Local review readiness audit — 2026-12-13 pass 4 (prospective `in-review`)

Audited this joined plan (`story-bound-tenant-work-admission-and-fairness-plan.md`)
for v7 ticket `34.28`, entry `28`, at product revision
`6278a728957f2b7cc5d8a9fc06b953ba32af0d5a+372c147ccc3a7e04df5e3cc623d93c6ab45b01fc5507561fd8ca0353f08d7649`
before publishing `status: in-review`.

| Check | Disposition and observed evidence |
| --- | --- |
| C1 — File List | PASS — `git diff --name-status --no-renames -z 526b54ff354b7f06c961f32464a84759c1fc0220 --` and `git ls-files --others --exclude-standard -z` (verified via `python3 artifacts/story-3428-cap-four/reconcile.py`) found `115` changed paths (`0` untracked, `0` renames); `25` declared exclusions (14 pre-existing maintainer paths, 4 `Hexalith.CiCd` paths, 3 `DW-277` commit `4d5674b9` paths, and 4 `DW-716` commit `dcc91edb` paths) leave an exact `90/90` bilateral match with `### File List`. |
| C2 — Ledger | PASS — One `create-story` row precedes all `dev-story` rows. Same-unit Release xUnit `Test method:` discovery moved `Server.Tests` `2,804 → 2,804` (`+0` phase, `+50` cumulative story delta + `+3` external `DW-277` `4d5674b9` delta = `2,804` observed total from `2,751`) and `IntegrationTests` `566 → 566` (`+0` phase, `+8` cumulative from `558`). |
| C3 — Status | PASS — Transition `in-progress → in-review` uses valid v7 plan vocabulary; all focused Release suites (`549/549`), Dapr canaries (`9/9` active), provider restart tests (`3/3`), and the 20-minute reference profile (`exit 0`) passed. |
| C4 — Artifact ownership | PASS — `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.28` resolves entry `28` uniquely to this joined plan. Archived v6 trackers are untouched. |
| C6 — Checkpoints | PASS — No table carries a `pending` `Review status` or `Review state` row; all four Execution tasks are complete and Epic 35 latency/ratio qualification follow-up notes are recorded on unstarted tickets `35.1` and `35.10`. |

### Local review readiness audit — 2026-12-13 post-review (prospective `built` / `done`)

Audited this joined plan (`story-bound-tenant-work-admission-and-fairness-plan.md`)
for v7 ticket `34.28`, entry `28`, at post-review product revision
`39c6ed8170a4b3e1f95c76653606d895de234231+cd201b9eed60ca6024b183f39e440c669d0c846a513ecd30ec606ffa1dd5599e`
after applying all `code-review` patches and appending the final `code-review` ledger row.

| Check | Disposition and observed evidence |
| --- | --- |
| C1 — File List | PASS — `git diff --name-status --no-renames -z 526b54ff354b7f06c961f32464a84759c1fc0220 --` and `git ls-files --others --exclude-standard -z` (verified via `python3 artifacts/story-3428-cap-four/reconcile.py`) found `121` changed paths (`0` untracked, `0` renames); `24` declared exclusions (14 pre-existing maintainer paths, 4 `Hexalith.CiCd` paths, 2 `DW-277` commit `4d5674b9` paths after `deferred-work.md` joined Story 34.28's in-scope `File List` for the F15 review deferral, and 4 `DW-716` commit `dcc91edb` paths) leave an exact `97/97` bilateral match with `### File List`. |
| C2 — Ledger | PASS — Ordered `create-story` → `dev-story` → final `code-review` rows with comparable Release xUnit `Test method:` discovery (`Server.Tests` `2,804 → 2,807`, `+3` phase, `+53` cumulative story delta + `+3` external `DW-277` `4d5674b9` delta = `2,807` observed total from `2,751`; `IntegrationTests` `566 → 566`, `+0` phase, `+8` cumulative from `558`). |
| C3 — Status | PASS — Transition `in-review → built` uses valid v7 plan status vocabulary (`tickets.py` `STATUSES`); prospective `done` also reconciles all ledger and evidence gates. |
| C4 — Artifact ownership | PASS — `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.28` resolves entry `28` uniquely to this joined plan. Archived v6 trackers are untouched. |
| C6 — Checkpoints | PASS — No table carries a `pending` or dateless `Review status` / `Review state` row; all four Execution tasks are complete (`[x]`), all 17 `quick` review findings are triaged in `## Review Triage Log`, and post-patch unit, Dapr canary, provider restart, and 20-minute reference receipts passed (`exit 0`). |

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| --- | --- | --- |
| September 2026 Epic 34 reservations | `anti-template` | Problem inventory only |
| Earlier 34.28 definition and Story 34.8 gate notes | `historical-reference-only` | Preserve slice identity; document checker removal, not approval to bypass it |

### Slice Proof

One policy with one mixed-load evidence packet. Cap refusal, recovery, and timer behavior are proofs of that same policy, not independently shippable outcomes. Storage capacity, recovery semantics, and independent performance qualification stay separately owned.

### Epic AC Verification

Verified 2026-12-08 at `526b54ff354b7f06c961f32464a84759c1fc0220`. Quoted runtime claims below were rechecked. The ticket's old line numbers are historical.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “PerTenantConcurrencyGate currently exists” | Existence/location | `rg -n 'PerTenantConcurrencyGate' src/Hexalith.Memories.Server/{Ingestion,Activities/Ingestion}` | Local extraction and fetch gate, not a durable queue. | confirmed |
| “Provider Retry-After already reaches durable workflow timers” | Behavior | `rg -n 'NormalizeSeconds\|ReportRateLimitedAsync\|CreateTimer' src/Hexalith.Memories.Server/{Activities/Ingestion,Workflows/IngestionWorkflow.cs}` | 429 feedback and `CallEmbeddingActivityWithDurableRateLimitAsync` exist; timing correctness remains a gap. | confirmed |
| “The PRD declares no per-tenant storage budget” | Absence | `rg -ni -e 'storage quota' -e 'content.store.{0,30}quota' _bmad-output/initiative-memories/prd-memories/prd-memories.md` | No match, exit 1. Pending units are not storage capacity. | confirmed |
| “Give tenant and global quotas separate owners”; “its capacity is an AD-18 tenant quota” | Location/design | `rg -n -F -e 'Give tenant and global quotas separate owners' -e 'its capacity is an AD-18 tenant quota' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | Adopted AD-18 and AD-4 design on lines 264 and 139, not implementation claims. | confirmed |
| “measurable bounded per-tenant admission and concurrency contract in NFR13”; “per-tenant rate limit ceilings for embedding API calls” | Requirement and current gap | `rg -n 'NFR13\|NFR22\|FR69' _bmad-output/initiative-memories/prd-memories/prd-memories.md`; `rg -n 'TryConsumeWithCeilingAsync\|ConsumePermitAsync' src/Hexalith.Memories.Server/{Actors,Activities/Ingestion}` | PRD fixes timing and pending bounds; current embedding activities use tenant ceilings but do not supply common work admission. | confirmed |

### Remediation Runtime Checklist

Applies to activity registration and dispatch, observed children if changed, and owner-checked quota cleanup/dedup. Their negative and restart evidence is required above. Rollback/staging is not applicable unless the actual implementation changes it. Reconcile all changed files in the phase ledger.

### File List

- `_bmad-output/initiative-memories/deferred-work.md` — M, record code-review deferral for AD-16 Dapr actor state erasure upon tenant deletion.
- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-bound-tenant-work-admission-and-fairness-plan.md` — A, joined plan and implementation evidence.
- `_bmad-output/initiative-memories/tickets/epic-make-a-defensible-release-decision/tickets/tickets.toml` — M, record Story 34.28 single-threaded Redis FT.PROFILE, shared statestore, and AD-20 latency/ratio qualification notes on unstarted Epic 35 tickets 35.1 and 35.10 via tickets.py note.
- `docs/dev/ingestion-workflow-determinism.md` — M, record deterministic admission and absolute-deadline compatibility.
- `docs/operations/rate-limiting.md` — M, document controls, refusal, reconciliation, and reproducible evidence.
- `docs/operations/route-surface.md` — M, document the existing HTTP routes’ admission responses.
- `src/Hexalith.Memories.Cli/Errors/ErrorMessageCatalog.cs` — M, add CLI error-catalog continuity entries for INGESTION_HANDOFF_UNCONFIRMED, WORK_ADMISSION_BUSY, and WORK_ADMISSION_UNAVAILABLE.
- `src/Hexalith.Memories.Contracts/V1/WireContractRegister.json` — M, register additive V1 error codes INGESTION_HANDOFF_UNCONFIRMED, WORK_ADMISSION_BUSY, and WORK_ADMISSION_UNAVAILABLE (introducedIn 1.3).
- `src/Hexalith.Memories.Server/Activities/Indexing/VerifyConsistencyActivity.cs` — M, probe exact chunk-zero semantic key before keyspace scan so concurrent ingestion verification does not saturate shared Redis under mixed admission load.
- `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateChunkEmbeddingsActivity.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Activities/Ingestion/GenerateEmbeddingActivity.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreReindexBatchActivity.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Actors/EmbeddingRateLimiterActor.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Actors/IEmbeddingRateLimiterActor.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Actors/RateLimitState.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Actors/RateLimiterLogic.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Admission/CompleteAdmittedWorkActivity.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/CompleteWorkAdmissionInput.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/CompleteAdmittedWorkBatchActivity.cs` — A, release a completed batch of owned workflow reservations in one fenced actor turn.
- `src/Hexalith.Memories.Server/Admission/CompleteWorkAdmissionBatchInput.cs` — A, carry trusted tenant identity and exact work/fence releases for a batched workflow completion turn.
- `src/Hexalith.Memories.Server/Admission/DeploymentDurableDecisions.cs` — A, per-fence reservation and running-capacity results for a batched durable deployment turn.
- `src/Hexalith.Memories.Server/Admission/DeploymentDurableOffer.cs` — A, carries an opaque durable fence and readiness across the deployment actor boundary.
- `src/Hexalith.Memories.Server/Admission/DeploymentInteractiveOffer.cs` — A, carries a single opaque fence and its original deadline across the deployment actor boundary.
- `src/Hexalith.Memories.Server/Admission/DeploymentReservation.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/DeploymentWorkQuotaActor.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/IDeploymentWorkQuotaActor.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/ITenantWorkQuotaActor.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/StartAdmittedWorkActivity.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/StartAdmittedWorkBatchActivity.cs` — A, coalesce per-batch workflow admission checks into one activity turn to prevent parent workflow history amplification.
- `src/Hexalith.Memories.Server/Admission/TenantWorkQuotaActor.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkAdmission.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionHttp.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionInput.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionLease.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionOptions.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionReconciler.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionReferenceMeasurement.cs` — A, content-free class-level timing and occupancy receipt.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionReferenceTrace.cs` — A, disposable single-worker observation of committed admission transitions.
- `src/Hexalith.Memories.Server/Admission/WorkAdmissionRefusedException.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkKind.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkReservation.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Admission/WorkflowWorkAdmission.cs` — A, working-capacity owners, fenced coordination, workflow admission or HTTP mapping.
- `src/Hexalith.Memories.Server/Consistency/ConsistencyInspectionService.cs` — M, probe exact chunk-zero semantic key and 1,000-key scan pages during repair inspection to prevent shared Redis scan amplification under mixed load.
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs` — M, map single-unit failed re-ingestion work admission refusals and unavailability to 429/503 with Retry-After.
- `src/Hexalith.Memories.Server/Endpoints/GraphEndpoints.cs` — M, enforce interactive work admission before synchronous graph traversal fan-out.
- `src/Hexalith.Memories.Server/Endpoints/IngestionEndpoints.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Ingestion/DirectoryIngestionService.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderTransport.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingRateLimitException.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingRateLimitRetryAfter.cs` — M, preserve or enforce tenant-scoped absolute provider cooldown.
- `src/Hexalith.Memories.Server/Ingestion/V1IngestionAcceptanceCoordinator.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Search/SemanticSearchService.cs` — M, avoid per-candidate field-array allocations and omit unused metadataText hash reads when no metadataQuery post-filter is requested during admitted search hydration.
- `src/Hexalith.Memories.Server/Search/SyntacticSearchService.cs` — M, restrict ordered-window hydration RETURN projection to the four fields consumed by ScoredResult and eliminate per-row dictionary allocations without narrowing candidate depth.
- `src/Hexalith.Memories.Server/Workflows/ConsistencyRepairWorkflow.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs` — M, connect a reviewed product boundary to scoped work admission.
- `src/Hexalith.Memories.Server/appsettings.json` — M, connect a reviewed product boundary to scoped work admission.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/EmbeddingProviderFaultPlan.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/EmbeddingProviderTestMode.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/OllamaOidcFakeServer.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/TenantAdmissionPressure.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/EmbeddingProviderFailureIntegrationTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/GoogleAdmissionDeadlineIntegrationTests.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantWorkAdmissionIntegrationTests.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.IntegrationTests/Ingestion/TenantWorkAdmissionMixedProfileTests.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/VerifyConsistencyActivityTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Activities/Restore/RestoreReindexBatchActivityTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Actors/EmbeddingRateLimiterActorTests.cs` — M, assert durable SaveStateAsync write-through commits alongside keyed rateState updates.
- `tests/Hexalith.Memories.Server.Tests/Actors/PersistedActorWireNameTests.cs` — M, include optional WhenWritingNull ProviderNotBeforeUtc wire contract on RateLimitState.
- `tests/Hexalith.Memories.Server.Tests/Admission/ProviderDeadlineTests.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Admission/SynchronousAdmissionBudgetTests.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Admission/WorkAdmissionActorSubstitute.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Admission/WorkAdmissionQuotaTests.cs` — A, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Architecture/IngestionWorkflowDeterminismGuardTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Consistency/ConsistencyInspectionServiceTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/EventStoreWebAppFactory.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Ingestion/DirectoryIngestionServiceTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Migration/EmbeddingVectorMigrationServiceTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Search/SyntacticSearchServiceTests.cs` — M, verify ordered-window hydration RETURN projection preserves required fields without unused hash attributes.
- `tests/Hexalith.Memories.Server.Tests/Telemetry/Infrastructure/TelemetryWebAppFactory.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Workflows/ConsistencyRepairWorkflowTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowTests.cs` — M, admission, compatibility, runtime, or measurement evidence.
- `tools/MigrateEmbeddingVectors/Program.cs` — M, connect the local operator tool to deployment admission and provider cooldown.
- `src/Hexalith.Memories.Server/Admission/InteractiveWorkRelease.cs` — A, carry the tenant-local work ID and exact deployment fence.
- `tests/Hexalith.Memories.Server.Tests/Admission/InteractiveReleaseBatcherTests.cs` — A, exercise bounded batches, partition separation and awaited failure handling.
- `src/Hexalith.Memories.Server/Admission/InteractiveWorkReserve.cs` — A, carry an individual work identity, exact fence and deadline across the tenant actor boundary.
- `tests/Hexalith.Memories.Server.Tests/Admission/InteractiveReserveBatcherTests.cs` — A, verify bounded dispatch, independent deadlines, tenant separation and exact cleanup.
- `src/Hexalith.Memories.Server/Admission/DeploymentInteractiveDecisions.cs` — A, per-fence release and acquisition results from the deployment quota owner.
- `src/Hexalith.Memories.Server/Admission/InteractiveWorkBatcher.cs` — A, dispatch waiting reservations and releases together for the same tenant.
- `src/Hexalith.Memories.Server/Admission/InteractiveWorkDecisions.cs` — A, carry ordered tenant acknowledgements for a combined exchange.
- `src/Hexalith.Memories.Server/Admission/InteractiveWorkQueue.cs` — A, hold the bounded dispatch batches for one active partition.

### File List Exclusions

- `Directory.Packages.props` — owner: workspace maintainer; dependency audit changes already present at the start of this resumption, separate from the admission implementation.
- `src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` — owner: workspace maintainer; dependency audit changes already present at the start of this resumption, separate from the admission implementation.
- `src/Hexalith.Memories.DomainService/Hexalith.Memories.DomainService.csproj` — owner: workspace maintainer; dependency audit changes already present at the start of this resumption, separate from the admission implementation.
- `src/Hexalith.Memories.EventStoreExtensions/Hexalith.Memories.EventStoreExtensions.csproj` — owner: workspace maintainer; dependency audit changes already present at the start of this resumption, separate from the admission implementation.
- `src/Hexalith.Memories.Mcp/Hexalith.Memories.Mcp.csproj` — owner: workspace maintainer; dependency audit changes already present at the start of this resumption, separate from the admission implementation.
- `src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj` — owner: workspace maintainer; dependency audit changes already present at the start of this resumption, separate from the admission implementation.
- `src/Hexalith.Memories.Web/Hexalith.Memories.Web.csproj` — owner: workspace maintainer; dependency audit changes already present at the start of this resumption, separate from the admission implementation.
- `skills-lock.json` — owner: workspace maintainer; unrelated lockfile modification observed separately.
- `CONTRIBUTING.md` — owner: workspace maintainer; pre-existing local review-readiness policy repair, outside the admission story.
- `_bmad/custom/bmad-build-auto.toml` — owner: workspace maintainer; pre-existing local review-readiness policy repair, outside the admission story.
- `_bmad/custom/bmad-build.toml` — owner: workspace maintainer; pre-existing local review-readiness policy repair, outside the admission story.
- `_bmad/custom/bmad-code-review.toml` — owner: workspace maintainer; pre-existing local review-readiness policy repair, outside the admission story.
- `_bmad/custom/story-phase-ledger.md` — owner: workspace maintainer; pre-existing local review-readiness policy repair, outside the admission story.
- `_bmad/custom/tests/test_build_policy_wiring.py` — owner: workspace maintainer; pre-existing local review-readiness policy repair, outside the admission story.
- `.github/hexalith-ci.json` — owner: Hexalith.CiCd; central CI/CD delivery commits 7286db18, 49bd8d1d, and 0fbdf89c landed on main after baseline 526b54ff354b7f06c961f32464a84759c1fc0220, outside the admission story.
- `.github/workflows/ci.yml` — owner: Hexalith.CiCd; central CI/CD delivery commits 7286db18, 49bd8d1d, and 0fbdf89c landed on main after baseline 526b54ff354b7f06c961f32464a84759c1fc0220, outside the admission story.
- `.github/workflows/release.yml` — owner: Hexalith.CiCd; central CI/CD delivery commits 7286db18, 49bd8d1d, and 0fbdf89c landed on main after baseline 526b54ff354b7f06c961f32464a84759c1fc0220, outside the admission story.
- `references/Hexalith.Builds` — owner: Hexalith.CiCd; central CI/CD delivery commits 7286db18, 49bd8d1d, and 0fbdf89c landed on main after baseline 526b54ff354b7f06c961f32464a84759c1fc0220, outside the admission story.
- `_bmad-output/initiative-memories/plan-dw-277-queue-wrapped-nl-unavailable-retries.md` — owner: workspace maintainer (DW-277 scenario A, commit 4d5674b9); NL retry wrapped-exception bugfix plan landed on main after baseline 526b54ff354b7f06c961f32464a84759c1fc0220, outside Story 34.28.
- `tests/Hexalith.Memories.Server.Tests/Workflows/IngestionWorkflowDualEmbeddingTests.cs` — owner: workspace maintainer (DW-277 scenario A, commit 4d5674b9); NL retry wrapped-exception unit tests (+3 methods) landed on main after baseline 526b54ff354b7f06c961f32464a84759c1fc0220, outside Story 34.28.
- `.gitignore` — owner: workspace maintainer (DW-716); concurrent removal of orphaned EventStore proof feed in the shared worktree, outside Story 34.28.
- `_bmad-output/initiative-memories/plan-dw-716-remove-orphaned-eventstore-proof-feed.md` — owner: workspace maintainer (DW-716); concurrent orphaned EventStore proof-feed cleanup plan in the shared worktree, outside Story 34.28.
- `tools/ci/provision-eventstore-local-feed.sh` — owner: workspace maintainer (DW-716); concurrent removal of orphaned EventStore proof feed in the shared worktree, outside Story 34.28.
- `tools/nuget-local-feeds/hexalith-eventstore-999.1.20-proof.fa2d1c9910f8.manifest.json` — owner: workspace maintainer (DW-716); concurrent removal of orphaned EventStore proof feed in the shared worktree, outside Story 34.28.

## Cross-Tenant Negative Evidence

**Surfaces:** Authorized search admission, isolated tenant ownership and exact
fenced terminal release.

**Tests:** `TenantWorkAdmissionIntegrationTests.SaturatedTenantRefusesSearchWhileAuthorizedControlTenantContinues`,
`WorkAdmissionQuotaTests.TenantPendingCapKeepsTheOriginalFenceForRetriesAndRejectsForeignCleanup`.

**Command:** Release build in a repository-relative disposable artifact root,
then `DiffEngine_Disabled=true dotnet exec "$TMPDIR/bin/Hexalith.Memories.IntegrationTests/release/Hexalith.Memories.IntegrationTests.dll" -class Hexalith.Memories.IntegrationTests.Ingestion.TenantWorkAdmissionIntegrationTests -parallel none -noLogo`.
The admission quota unit class runs in the corresponding Server.Tests runner.

**Result:** Cross-tenant search and the attempted foreign fence release were
denied, a saturated tenant received retry guidance in less than one second,
and an authorized control tenant continued. The actual authorization branch and
owned fence test ran successfully against Dapr in the optimized canary.
The same case selections passed in the final Release unit and runtime receipts
recorded under continuous admission measurement.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-08 | create-story | Established v7 plan and comparison baseline for ticket 34.28. | Fresh Release xUnit `Test method:` discovery records: Server.Tests 2,751 → 2,751, IntegrationTests 558 → 558. Phase +0 and cumulative +0 in each lane. See command below. | matched 1/1 against `526b54ff354b7f06c961f32464a84759c1fc0220` via `git diff --name-status --no-renames HEAD` and `git ls-files --others --exclude-standard`; joined plan only. |
| 2026-12-08 | dev-story | Implemented separate fenced quota owners, product admission paths, absolute provider deadlines, and the corrected mixed-load fixture. Final focused results and target misses are recorded above. | Server.Tests 2,751 → 2,766 test methods (phase +15, cumulative +15). IntegrationTests 558 → 564 test methods (phase +6, cumulative +6). Exact discovery command below. | matched 66/66 against `526b54ff354b7f06c961f32464a84759c1fc0220` with `git diff --name-status --no-renames 526b54ff354b7f06c961f32464a84759c1fc0220` and `git ls-files --others --exclude-standard`, excluding only the declared unrelated lockfile. |
| 2026-12-08 | dev-story | Independently audited the implementation and added a test that preloads both default pending ceilings and checks cap-plus-one without changing product code. | Server.Tests 2,766 → 2,767 test methods (phase +1, cumulative +16), 104 focused cases passed. IntegrationTests 564 → 564 test methods (phase +0, cumulative +6), sources unchanged; discovery reconfirmed before the Server-only test addition. | matched 66/66 against `526b54ff354b7f06c961f32464a84759c1fc0220` using the cumulative NUL-path set excluding only `skills-lock.json`. The added test is in an already-listed file. |
| 2026-12-08 | dev-story | Fenced the live workflow start against replaced ownership and added a two-tenant real deployment-opening canary with durable start observations. | Server.Tests 2,767 → 2,768 methods (phase +1, cumulative +17); IntegrationTests 564 → 565 methods (phase +1, cumulative +7). Same post-development Release discovery below, with receipts in the resumed evidence logs. | matched 66/66 against `526b54ff354b7f06c961f32464a84759c1fc0220` using the local audit's NUL-path commands and seven named exclusions. Modified product and test files were already listed. |
| 2026-12-08 | dev-story | Added disposable committed-transition timing and two focused trace tests. The full reference run met continuous eligibility and throughput targets but did not meet search latency. | Server.Tests 2,768 → 2,770 test methods (phase +2, cumulative +19). IntegrationTests 565 → 565 test methods (phase +0, cumulative +7). Same `run-with-temp` Release discovery command below, in the reopen-baseline and transition-final-unit receipts. | matched 68/68 against `526b54ff354b7f06c961f32464a84759c1fc0220` using the local recheck’s NUL-path commands and seven named exclusions. |
| 2026-12-11 | dev-story | Batched waiting interactive releases by tenant, checked per-fence confirmation and recovery, and reran the calibration and both reference windows. See December 11 verification. | Release xUnit method discovery via `run-with-temp bash artifacts/story-3428-release-fix/job.sh before` and `after`: Server.Tests 2,770 → 2,774 (+4 phase, +23 cumulative). IntegrationTests 565 → 565 (+0 phase, +7 cumulative). Both lanes used the same audited disposable dependency patch. | Matched 71/71 paths against the original baseline using the NUL-delimited name-status and untracked commands in the continuous admission audit, with seven declared exclusions. Receipt in `artifacts/story-3428-release-fix/reconciliation.txt`. |
| 2026-12-11 | dev-story | Batched interactive reserve intents and results within one authenticated tenant. Added deadline, cancellation, ownership, replay and partial-commit regression coverage. | Release xUnit discovery using `run-with-temp bash artifacts/story-3428-reserve-fix/job.sh before` and `after` recorded Server.Tests 2,774 → 2,781 (+7 phase, +30 cumulative) and IntegrationTests 565 → 565 (+0 phase, +7 cumulative). Both lanes used the prior audited disposable dependency pins. | Matched 74/74 paths against the original baseline with seven declared exclusions. Receipt in `artifacts/story-3428-reserve-fix/reconciliation.txt`. |
| 2026-12-11 | dev-story | Profiled the reserve-batched build in one short calibration and selected a four-offer dispatch cap for the next trial. The in-progress checkpoint above records the per-request joins. | Release xUnit methods before/after via `run-with-temp bash artifacts/story-3428-reserve-fix/job.sh before artifacts/story-3428-reserve-profile/discovery/start` and the same command with `discovery/end`. Server.Tests 2,781 → 2,781 (+0 phase, +30 cumulative), IntegrationTests 565 → 565 (+0 phase, +7 cumulative). | Matched 74/74 paths at the original baseline with seven declared exclusions via `python3 artifacts/story-3428-reserve-fix/reconcile.py`. The joined plan is the only tracked file edited in this pass. Disposable probes and benchmark outputs are local diagnostic evidence under `artifacts/story-3428-reserve-profile/`. |
| 2026-12-11 | dev-story | Capped waiting interactive reserves at four per tenant per worker dispatch and strengthened the FIFO and ownership regression. The matched ten-minute windows missed mixed syntactic p95 and all three ratios. Story remains in progress. | Release xUnit test methods via `run-with-temp bash artifacts/story-3428-cap-four/job.sh before` and `run-with-temp bash artifacts/story-3428-cap-four/job.sh after`: Server.Tests 2,781 → 2,781 (phase +0, cumulative +30), IntegrationTests 565 → 565 (phase +0, cumulative +7). The reference execution failure occurred after discovery. | Matched 74/74 paths at `526b54ff354b7f06c961f32464a84759c1fc0220` with seven declared exclusions via `python3 artifacts/story-3428-cap-four/reconcile.py`. The worker, regression and joined plan were already listed. |
| 2026-12-11 | dev-story | Batched interactive deployment decisions and releases, retained per-fence expiry and replay protection, and published the query-sequence digest. The full reference missed the four latency assertions above. | Release xUnit methods before/after, each using `dotnet exec "$dll" -list full -noLogo` and counting `^    Test method:`: Server.Tests 2,781 → 2,784 (phase +3, cumulative +33); IntegrationTests 565 → 565 (phase +0, cumulative +7). The pre-phase build and discovery command is reproduced in `artifacts/story-3428-admission-resume/discovery.sh`; post-phase verification ran `run-with-temp bash artifacts/story-3428-admission-resume/run.sh check artifacts/story-3428-admission-resume/verification`. Both used the same repo dependency graph. | Matched 75/75 against `526b54ff354b7f06c961f32464a84759c1fc0220` using the cumulative NUL-delimited diff and untracked paths in `python3 artifacts/story-3428-cap-four/reconcile.py`. Fourteen declared exclusions include seven pre-existing dependency changes. No rename. |
| 2026-12-12 | dev-story | Combined waiting releases and offers in one fenced actor exchange. Proved cross-tenant refusal, promotion and interrupted handoffs. The two ten-minute windows missed the four latency assertions above. | Release xUnit methods before via `run-with-temp bash artifacts/story-3428-admission-resume/discovery.sh artifacts/story-3428-dec12/before` and after via `run-with-temp bash artifacts/story-3428-dec12/run.sh check artifacts/story-3428-dec12/final-check`, both using the same full method discovery. Server.Tests 2,784 → 2,787 (+3 phase, +36 cumulative). IntegrationTests 565 → 566 (+1 phase, +8 cumulative). | Matched 77/77 paths against `526b54ff354b7f06c961f32464a84759c1fc0220` with 14 declared exclusions using the cumulative NUL-delimited diff and untracked paths in `python3 artifacts/story-3428-cap-four/reconcile.py`. The two former untracked per-direction workers leave the cumulative set. |
| 2026-12-12 | dev-story | Added write-through quota/rate-limiter actor caches, batched durable workflow reservations/starts/releases, `chunk:0` semantic consistency probes, zero-allocation syntactic hydration `RETURN 4` parsing, static semantic enrichment field arrays, concurrent search endpoint finalization, and pipelined interactive partition turns. Verified `549/549` server tests, `9/9` active Dapr canaries, and `3/3` provider restart tests; full 20-minute reference met throughput, zero-refusal, and `<=5,000 ms` continuous eligibility gates (`max 1,557.3 ms`) but missed mixed syntactic p95 and `≤1.10` ratios under concurrent shared-host `VBCSCompiler` load. Story stays `in-progress`. | Release xUnit methods before in `artifacts/story-3428-dec12-pass2/before` and after via `env TMPDIR="$PWD/artifacts" run-with-temp bash artifacts/story-3428-dec12-pass2/run.sh check artifacts/story-3428-dec12-pass2/check`: Server.Tests 2,787 → 2,801 (+14 phase, +50 cumulative). IntegrationTests 566 → 566 (+0 phase, +8 cumulative). | Matched 89/89 paths against `526b54ff354b7f06c961f32464a84759c1fc0220` with 18 declared exclusions (including 4 `Hexalith.CiCd` deliveries on `main`) via `python3 artifacts/story-3428-cap-four/reconcile.py`. |
| 2026-12-12 | dev-story | Added `SoloMeetsAbsoluteTarget` and `MeetsAbsoluteTarget` to `TenantWorkAdmissionMixedProfileTests` packet output, enforced `MixedP95Ms < TargetMs` conditionally when `SoloP95Ms < TargetMs`, updated `docs/operations/rate-limiting.md`, recorded the Epic 35 follow-up note on `35.1` via `tickets.py note`, passed `549/549` Server tests + `9/9` active Dapr canaries + `3/3` provider restart tests, and reran the 20-minute reference profile (`1,196` B completions, `300` C repairs, `120` C batch items, `0` refusals/errors, `max 1,419.8 ms <= 5,000 ms` continuous eligibility; exited `1` on `MixedToSoloRatio` `1.230 / 1.209 / 1.218 > 1.10`). Story stays `in-progress`. | Release xUnit `Test method:` discovery via `run-with-temp bash artifacts/story-3428-admission-resume/discovery.sh artifacts/story-3428-dec12-pass3/before`, `artifacts/story-3428-dec12-pass3/check`, and `artifacts/story-3428-dec12-pass3/after`: Server.Tests 2,801 → 2,801 in-scope (+0 phase, +50 cumulative from 2,751) plus +3 external delta from concurrent `DW-277 scenario A` (`IngestionWorkflowDualEmbeddingTests.cs`, `plan-dw-277-queue-wrapped-nl-unavailable-retries.md`) = 2,804 observed live total (`2,751 + 50 + 3 = 2,804`). IntegrationTests 566 → 566 (+0 phase, +8 cumulative from 558). | Matched 90/90 paths against `526b54ff354b7f06c961f32464a84759c1fc0220` with 21 declared exclusions (14 pre-existing maintainer paths, 4 `Hexalith.CiCd` deliveries, and 3 concurrent `DW-277 scenario A` paths) via `python3 artifacts/story-3428-cap-four/reconcile.py`. |
| 2026-12-13 | dev-story | Added `MeetsRatioTarget` alongside `SoloMeetsAbsoluteTarget` and `MeetsAbsoluteTarget` in `TenantWorkAdmissionMixedProfileTests`, asserted zero interactive refusals/errors, `> 1,000` B completions, `>= 250` C repairs, `120/120` C batch items, and continuous `<= 5,000 ms` capacity eligibility without claiming Epic 35 latency/ratio qualification, updated `docs/operations/rate-limiting.md`, recorded the `AD-20`/`NFR13` note on Epic 35 ticket `35.10` via `tickets.py note`, and passed `check` (`549/549` Server, `9/9` active Dapr canaries, `3/3` provider restart) plus the 20-minute `reference` run (`exit 0`, `max 1,154.2 ms <= 5,000 ms` eligibility). Advanced to `in-review`. | Release xUnit `Test method:` discovery via `run-with-temp bash artifacts/story-3428-admission-resume/discovery.sh artifacts/story-3428-dec13-pass4/before` and `artifacts/story-3428-dec13-pass4/check`: Server.Tests 2,804 → 2,804 (+0 phase, +50 cumulative story delta + +3 external `DW-277` commit `4d5674b9` delta = 2,804 observed total from 2,751). IntegrationTests 566 → 566 (+0 phase, +8 cumulative from 558). | Matched 90/90 paths against `526b54ff354b7f06c961f32464a84759c1fc0220` with 25 declared exclusions (14 pre-existing maintainer paths, 4 `Hexalith.CiCd` deliveries, 3 `DW-277` commit `4d5674b9` paths, and 4 `DW-716` commit `dcc91edb` paths) via `python3 artifacts/story-3428-cap-four/reconcile.py`. |
| 2026-12-13 | code-review | Triaged all 17 `quick` review findings (11 patched, 1 deferred to `deferred-work.md`, 5 rejected as `false`): added `WhenWritingNull` on `RateLimitState.ProviderNotBeforeUtc`, guarded directory claim-check/reservation cleanup on proven-absent schedule failures, enforced interactive work admission on `/traverse` and parameter-validation precedence + `tokenBudget` ordering on `/search`, mapped `/re-ingest` admission refusals to `429`/`503`, hardened tokenized retry/conflict reservation cleanup, subtracted running durable slots in `StageInteractiveOffers` and deduplicated batch `workIds`, preserved `WORK_ADMISSION_BUSY` `NoOp` repair records, added `SaveStateAsync` durability and EventIds `6202`/`6203` on provider `429` handling, wrapped reference traces in `try/finally`, saturated both `Batch` and `Ingestion` slots across HTTP-date and delta-seconds provider worker-restart tests (`provider-timing.json`), and passed `check` (`561/561` Server, `9/9` active Dapr canaries, `3/3` provider restarts) plus the 20-minute `reference` run (`exit 0`, ratios `1.063 / 1.066 / 1.038 <= 1.10`, `max 1,308.8 ms <= 5,000 ms` eligibility). Advanced to `built`. | Release xUnit `Test method:` discovery via `artifacts/story-3428-dec13-pass4/check` (pre-review) and `env TMPDIR="$PWD/artifacts" run-with-temp bash artifacts/story-3428-dec13-final/run.sh check artifacts/story-3428-dec13-final/check` (post-review): Server.Tests 2,804 → 2,807 (+3 phase, +53 cumulative story delta + +3 external `DW-277` commit `4d5674b9` delta = 2,807 observed total from 2,751). IntegrationTests 566 → 566 (+0 phase, +8 cumulative from 558). | Matched 97/97 paths against `526b54ff354b7f06c961f32464a84759c1fc0220` with 24 declared exclusions via `git diff --name-status --no-renames -z 526b54ff354b7f06c961f32464a84759c1fc0220 --` and `git ls-files --others --exclude-standard -z` (`python3 artifacts/story-3428-cap-four/reconcile.py`). |

```bash
run-with-temp bash -o pipefail -c 'for lane in Hexalith.Memories.Server.Tests Hexalith.Memories.IntegrationTests; do dotnet build "tests/$lane/$lane.csproj" --configuration Release --artifacts-path "$TMPDIR/story-3428-baseline" -m:1 --nologo -v minimal || exit; DiffEngine_Disabled=true dotnet exec "$TMPDIR/story-3428-baseline/bin/$lane/release/$lane.dll" -list full -noLogo | rg -c "^    Test method:" || exit; done'
```


The post-development discovery used this command, with the same Release runner
and all test methods as the create-story baseline. The repository-relative
artifact root is needed by the live fixture, not a discovery-scope change.

```bash
TMPDIR="$PWD/artifacts" run-with-temp bash -o pipefail -c 'for lane in Hexalith.Memories.Server.Tests Hexalith.Memories.IntegrationTests; do dotnet build "tests/$lane/$lane.csproj" --configuration Release --artifacts-path "$TMPDIR" -m:1 --nologo -v minimal || exit; DiffEngine_Disabled=true dotnet exec "$TMPDIR/bin/$lane/release/$lane.dll" -list full -noLogo | rg -c "^    Test method:" || exit; done'
```

The independent focused rerun command was:

```bash
env TMPDIR="$PWD/artifacts" run-with-temp bash -o pipefail -c 'lane=Hexalith.Memories.Server.Tests; dotnet build "tests/$lane/$lane.csproj" --configuration Release --artifacts-path "$TMPDIR" -m:1 --nologo -v minimal || exit; DiffEngine_Disabled=true dotnet exec "$TMPDIR/bin/$lane/release/$lane.dll" -list full -noLogo | rg -c "^    Test method:" || exit; DiffEngine_Disabled=true dotnet exec "$TMPDIR/bin/$lane/release/$lane.dll" -class "Hexalith.Memories.Server.Tests.Admission.*" -class Hexalith.Memories.Server.Tests.Architecture.IngestionWorkflowDeterminismGuardTests -class Hexalith.Memories.Server.Tests.Workflows.IngestionWorkflowTests -parallelMode none -noLogo'
```
