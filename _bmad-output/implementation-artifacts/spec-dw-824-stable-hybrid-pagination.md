---
title: 'Keep the hybrid search candidate window stable across pages'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The hybrid search service grows its per-axis candidate window with the requested offset and page size. Additional cross-axis matches can change fusion ranks and repeat a result across pages even when the data stays fixed.

**Approach:** Use one bounded candidate window for all pages of the same query and slice the fused order after reranking. Preserve the supported pagination range, result shape, tenant scope, and degradation behavior. Verify cross-axis ranking and measure the first-page retrieval cost against the previous behavior.

</frozen-after-approval>

## Implementation Notes

- Hybrid ranks a fixed offset-zero prefix for each enabled axis and then applies the public offset and size. Syntactic, semantic, and graph retrieval can contribute up to 1,000 candidates each. Natural-language retrieval can contribute up to 100. A separate public page guard still enforces the combined offset and size limit.
- The syntactic axis validates the completed aggregate profile and exact hydration identities. A hybrid-only retry honors a smaller explicit result limit from Redis for either command. Both vector adapters retry an explicit lower search limit with the existing query embedding. The semantic KNN query projects the ID and score used for enrichment.
- Disposable Redis Stack timing used 10,000 synthetic units, deterministic 768-dimensional vectors, both syntactic and semantic axes, and 100 measured calls per variant in alternating batches of ten after warm-up. The control requested ten candidates per axis as the old first page did. Before the vector projection, broad-match p95 increased from 517.85 ms to 1,084.04 ms. A workload with 20 percent lexical matches increased from 95.27 ms to 635.27 ms.
- With the projection, the broad-match p50 and p95 were 376.20 and 403.08 ms for the ten-candidate control and 725.58 and 898.16 ms for the fixed window. The fixed lexical and vector p95 values were 745.58 and 812.32 ms. The shared host exposed 14 vCPUs and showed a load average of 23 to 26 during this run. The measurement covers the service and local Redis with synthetic embeddings. Production end-to-end latency, including HTTP and the embedding provider, remains unverified.
- Release builds of `Hexalith.Memories.Server.Tests` and `Hexalith.Memories.IntegrationTests` passed with zero warnings and errors using `dotnet build --configuration Release -m:1 --disable-build-servers` for each project. The xUnit v3 Search namespace passed 272 tests. Ten focused Redis tests passed, including both protocol variants for independent aggregate and hydration caps, timeout refusal, semantic depth, and the lower limit shared by both vector axes. All five live AppHost hybrid API tests passed, including overlapping-axis paging, both deep-page axes, and the public offset bound.

## Review Triage Log

- High, patched. An explicit lower Redis result limit triggers one bounded retry for the affected retrieval call. Real Redis exercises aggregate, hydration, semantic and natural-language limits.
- Medium, patched. Hybrid retrieves a stable raw prefix per axis and no longer scans successive windows beyond that prefix when some candidates lack hydration.
- Medium, pre-existing natural-language limit. The natural-language adapter keeps its 100-candidate ceiling. The paging contract documents that individual axes can contribute fewer than 1,000 candidates.
- Medium, measured. The broad local workload initially exceeded one second at p95. Limiting the KNN response to its two used fields reduced the fixed-window p95 to 898.16 ms. The comparison excludes HTTP and the remote embedding provider.
- Low, patched. The live hybrid REST regression compares adjacent pages with a larger page across two real axes.
- Low, patched. The evidence-packet contract explains the fused total and the public offset-plus-size bound.
