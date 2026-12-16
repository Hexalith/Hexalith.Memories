# Evidence Packet contract

Story 2.7 adds `EvidencePacket` as the shared trust envelope for search, MCP, CLI JSON,
diagnostics, and future web consumers. It is additive: lower-level contracts such as
`SearchResult`, `HybridSearchResult`, `ScoredResult`, `FusedScoredResult`, and
`SearchExplanation` remain the retrieval contracts and keep their existing JSON fields.

Confidence language is intentionally narrow. Packet scores and `evidenceStrength` describe
query-result relevance and retrieval evidence only. They do not claim factual accuracy, source
truthfulness, or corpus completeness.

## Packet sections

The V1 REST serializer writes a JSON `null` for each nullable property whose value is
absent in a present Evidence Packet object. For example, a tenant-wide packet has
`"caseId": null` in its scope. A present empty collection is serialized as `[]`.
V1 readers accept earlier packets with missing optional properties and treat those
properties as absent. Reserializing such a packet with the V1 REST serializer writes
the corresponding explicit nulls. The absence rules below describe the V1 REST writer.

| Section | Purpose |
|---|---|
| `scope` | Tenant/case boundary, isolation status, and permission context. |
| `result` | Query, total count, returned count, and indexed-memory signal when known. |
| `sources` | Ranked source snippets and source metadata included in the current response. |
| `evidence` | Evidence strength, caveat, axes used, unavailable axes, and per-axis score summary. |
| `graph` | Graph path, edge type, and gap summary when graph evidence is available. Search packets currently emit an explicit unavailable graph summary when no graph traversal evidence exists. |
| `state` | One of `complete`, `partial`, `weak`, `empty`, `stale`, `degraded`, `unauthorized`, or `pendingExpansion`. |
| `omittedDetails` | Omitted fields, detail groups, omission reason, counts, token estimate, and scoped expansion handles. |
| `recovery` | Safe next actions such as retrying, checking authorization, increasing `tokenBudget`, or broadening the authorized query scope. |
| `metadata` | Optional cross-surface metadata for freshness, benchmark evidence, and MCP schema/tool consumers. `null` when the producer supplies no metadata object. |

## Search mapping table

| Packet field | Source member | Transformation | Absence behavior | Redaction rule | Recovery guidance |
|---|---|---|---|---|---|
| `scope.tenantId` | CLI/MCP request tenant | Passed explicitly by the surface, never inferred from result rows. | Required. | Do not replace with row metadata. | Unauthorized packets use `checkAuthorization` only. |
| `scope.caseId` | CLI/MCP request case | Passed explicitly. A blank identifier maps to tenant-wide scope. | `null` for tenant-wide scope. | Do not reveal alternate cases. | Empty packets may suggest broadening authorized scope. |
| `result.query` | `SearchResult.Query` / `HybridSearchResult.Query` | Display text is capped at 1,024 UTF-16 code units without cutting a surrogate pair. | Empty when a query is absent or matches the diagnostic sensitive-text filter. | Do not place query text inside expansion handles. | Re-run search with changed query only through authorized surfaces. |
| `result.totalCount` | `TotalCount` | Copied. | `0` for diagnostics. | No cross-tenant totals. | Empty packets suggest broadening query/scope. |
| `sources[]` | `ScoredResult` / `FusedScoredResult` | Preserve rank order and map id, URI, type, snippet, score, case metadata and annotation count. A source with a different explicit case ID fails the case-scoped response. | Empty list means no source evidence is exposed in this packet. | Do not add backend keys, local diagnostic paths, tokens, prompts, or hidden scope identifiers. | Omitted ranked sources use `increaseTokenBudget` guidance. |
| `sources[].timestamp` | Producer activity metadata | ISO-8601 timestamp for source activity, when known. | `null` when no chronological signal exists. | Do not infer from local clock or filesystem timestamps. | UI keeps deterministic rank order when absent. |
| `sources[].freshness` | Producer freshness metadata | Optional source-level freshness state and last-checked/produced timestamps. | `null` when no freshness object is available. | Do not expose backend hostnames, probe paths, or provider internals. | UI renders an explicit unavailable freshness state when absent. |
| `sources[].ingestion` | Producer ingestion lifecycle metadata | Optional stable ingestion stage taxonomy, safe detail, update timestamp, and retry count. | `null` when no ingestion status is attached to the source. | Stage detail must be sanitized before serialization. | UI renders stage unavailable when absent. |
| `evidence.caveat` | `SearchExplanation.Caveat` | Copied when present; otherwise uses the standard relevance caveat. | Standard caveat. | Never describe scores as factual truth. | None for complete packets. |
| `evidence.axesUsed` | `AxesUsed` or row axis metadata | Normalized to lowercase, ordered deterministically. | Empty list when unavailable. | Do not invent axes. | Degraded packets expose unavailable axes separately. |
| `evidence.axisEvidence[]` | `SearchExplanation.AxisDetails`, row scores | Merge explain metadata and best per-axis scores. | `null` for missing score or explain fields. | No backend identifiers or formulas from exceptions. | None. |
| `evidence.degraded` / `unavailableAxes` | `Degraded`, `UnavailableAxes`, `AllEnabledAxesUnavailable` | Copied and normalized. | `false` and empty list when no degradation is reported. | Include axis names only. The all-axes signal is hybrid-only. | `retry` and `inspectBackendHealth`. |
| `state` | Scope, degradation, omitted count, totals, evidence strength | Apply precedence in this order — unauthorized, degraded, pending expansion, empty, partial, weak, complete. | A page with a positive match total and zero returned sources is `partial`. | Unauthorized dominates all expansion guidance. | See state-specific recovery. |
| `omittedDetails.reason` | `OmittedReason`, degradation flags | Maps `tokenBudget`, backend degradation and combined signals. An unrecognized reason fails the response. | `none` when no omission is reported. | Redaction/policy/authorization are distinct from true absence. | `increaseTokenBudget`, `retry`, or `checkAuthorization`. |
| `omittedDetails.expansionHandles[]` | Request scope plus query hash | New v2 handles bind the original query, tenant, case and detail group with a length-prefixed SHA-256 hash truncated to 128 bits. Existing v1 handles remain readable as opaque strings. | Empty for unauthorized, degraded-only, and complete packets. | No raw query, backend key, file path, token, prompt, connection string, or storage id. | Re-run authorized commands with larger budget or result count. |
| `recovery[]` | Packet state and omission reason | Machine-readable action kind plus safe guidance. | Empty for complete packets. | Unauthorized guidance must not reveal whether another tenant or case exists. | Combined backend and budget omissions include backend guidance first, followed by budget guidance. |
| `metadata.freshness` | Producer freshness check | Optional packet-level freshness state, produced timestamp, last-checked timestamp, expiry, and age. | `null` when no producer-side freshness check exists. | Never echo probe URLs, credentials, backend IDs, or local paths. | UI renders freshness and operator last-checked only when present. |
| `metadata.benchmark` | Benchmark runner output | Optional hybrid/single-axis NDCG@10 scores, threshold status, run/corpus identifiers, per-query rows, and reproducible evidence URI. | `null` when benchmark evidence is unavailable. | Evidence URI must be safe to show and must not expose local paths or secrets. | UI renders benchmark unavailable when absent; it never computes NDCG@10. |
| `metadata.mcpSchema` | MCP surface metadata | Optional tool name, schema name, schema version, and transport. | `null` when schema metadata is unavailable. | Tool/schema strings must be stable identifiers, not raw request payloads. | Agent Packet Inspector renders MCP fields only when present. |

## Diagnostic mapping

`EvidencePacketMapper.FromError` maps `ErrorResponse` into a diagnostic packet without copying raw
exception text into packet fields. Unauthorized and forbidden codes produce `state:
unauthorized`, `scope.isolationStatus: unauthorized`, no sources, no expansion handles, and a
single `checkAuthorization` recovery action. Other diagnostics produce `state: degraded` and
retry-oriented recovery. MCP search errors retain syntactically valid request scope identifiers with
unknown isolation unless the error indicates an authorization denial. Missing or malformed request
identifiers are suppressed.

CLI and MCP use `tenant` for a tenant request and `tenant-case` for a case request. MCP uses
`mcp-auth` for tenant authorization rejections and `mcp-error` when the request scope is unknown.

Recovery guidance is sanitized before serialization. Guidance that looks like a bearer token,
connection string, backend identifier, local path, stack trace, prompt, or embedding payload is
replaced with generic safe guidance.

## Surface behavior

CLI JSON and MCP search results keep the existing lower-level payload shape and add an optional
`evidencePacket` member to `SearchResult` and `HybridSearchResult`. Human and table CLI formats explain when a result page is empty even though the search reports matches.

Successful HTTP search responses report `offset` and `maxResults` on the retrieval envelope.
They describe the effective request window before token budgeting. The HTTP endpoint clamps
`offset` to zero or greater and `maxResults` to 1 through 100. Older responses may omit these fields.
In syntactic search, advance the offset by the window size even when the response contains fewer
rows. REST callers can request a hybrid window with `HybridSearchRequest.Offset`. Hybrid search
fuses a bounded candidate set before slicing the requested page. Changing the offset or page size
leaves fused rankings and totals stable while matching data, query settings, and axis availability
remain the same. Syntactic, semantic, and graph retrieval each use a window of up to 1,000 candidates.
The optional natural-language retrieval axis uses up to 100 candidates. Redis can impose lower
limits on its retrieval axes. The total counts the deduplicated union after enrichment and can exceed
the supported paging range, which requires `offset + maxResults` to be at most 1,000.

MCP success results serialize the same object to both `content[0].text` and `structuredContent`.
MCP error results keep `isError=true`, `code`, `service`, `tool`, `message`, and `suggestion`, and
may include `evidencePacket` for packet-style state and recovery semantics.

Web surfaces consume the same packet contract. They may render optional metadata when present, but
must keep fail-closed unavailable or unauthorized states when metadata is absent or the packet scope is
restrictive. Web components must not invent benchmark scores, ingestion stages, timestamps, freshness,
or MCP schema names from raw logs, local clocks, browser state, or backend diagnostics.

