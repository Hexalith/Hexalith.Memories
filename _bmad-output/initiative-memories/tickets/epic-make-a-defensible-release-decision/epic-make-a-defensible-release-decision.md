---
type: "epic"
title: "Make a Defensible Release Decision"
parent: "initiative-memories"
covers: ["R1", "R2", "R3", "R4", "R5", "R6", "R7", "R8", "R9", "R10", "R11", "R12", "R13", "R14", "R15", "R16", "R17", "R18", "R19", "R20", "R21", "R22", "R23", "R24", "R25", "R26", "R27", "R28", "R29", "R30", "R31", "R32", "R33", "R34", "R35", "R36", "R37", "R38", "R39", "R40", "R41", "R42", "R43", "R44", "R45", "R46", "R47", "R48", "R49", "R50", "R51", "R52", "R53", "R54", "R55", "R56", "R57", "R58", "R59", "R60", "R61", "R62", "R63", "R64", "R65", "R66", "R67", "R68", "R69", "R70", "R71", "R72", "R73", "R74", "R75"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Make a Defensible Release Decision

## Description

Make a Defensible Release Decision

## Outcome

Make a Defensible Release Decision

## Requirements

- R1 (parent R1): Developer can ingest content from local files into a specified case
- R2 (parent R2): Developers can ingest a URL into a specified case. Fetch and scoped duplicate detection use the original source. On success, duplicate delivery and failure, sensitive URL path and query values must be absent from structured logs, rendered logs and the case activity described in FR36.
- R3 (parent R3): Developer can batch-ingest content from a directory into a specified case
- R4 (parent R4): System can extract text from ingested content (plain text, PDF, markdown)
- R5 (parent R5): System can generate embeddings for ingested content via a configurable embedding provider
- R6 (parent R6): System marks a memory unit `indexed` (searchable as complete on all three axes) only after search, vector, and graph projections each acknowledge the current authoritative EventStore revision under the active schema generation and embedding configuration; stale or incompatible acknowledgements cannot complete a newer revision
- R7 (parent R7): Developer can attach metadata to ingested content, with each field tracking its origin (human-declared vs AI-inferred) and metadata confidence score
- R8 (parent R8): System applies the measurable bounded per-tenant admission and concurrency contract in NFR13 so one tenant's batch, repair, recovery, or migration work cannot starve another tenant's interactive ingestion or query work
- R9 (parent R9): System retries failed ingestion automatically with configurable limits
- R10 (parent R10): Developer can view ingestion status per case as counts per ingestion state (`pending`, `extracting`, `embedding`, `projecting`, `indexed`, `failed`)
- R11 (parent R11): Developer can view failed ingestion units with error details and failure stage
- R12 (parent R12): Developer can manually trigger re-ingestion of failed or previously ingested content, individually or in bulk
- R13 (parent R13): Partial projection failure never yields a silently complete two-of-three unit. EventStore acknowledgement is the durable commit; retry, repair, and replay converge through the same current-revision completion contract until `indexed` or actionable `failed`. Query-time degradation cannot promote an incomplete revision. No distributed transaction is claimed, and rollback of the EventStore commit is not the recovery model.
- R14 (parent R14): Developer can search memory units by syntactic matching within a tenant
- R15 (parent R15): Developer can search memory units by semantic similarity within a tenant
- R16 (parent R16): Developer can search memory units by graph traversal within a tenant
- R17 (parent R17): Developer can search memory units by hybrid fusion combining all available axes; when no graph start node is supplied, the graph axis is auto-seeded from the top syntactic and semantic candidates (Measurable Outcomes › Graph seeding). For tenant-wide search, seeds and traversal are partitioned by each result's authoritative case and never cross case boundaries. Hybrid never silently degrades to two axes on a populated graph. **Status:** partial (auto-seeding and tenant-wide case merge not implemented)
- R18 (parent R18): Developer can control which axes are included in a search query
- R19 (parent R19): Developers can inspect the score semantics of a native single-axis result or the unweighted normalized rank contributions and composite weights of a hybrid result (NFR24).
- R20 (parent R20): Developer can filter search results by case
- R21 (parent R21): Developer can filter search results by metadata field values
- R22 (parent R22): Developer can paginate search results
- R23 (parent R23): LLM Agent can constrain search response size by token budget. **Phase:** 1.5
- R24 (parent R24): System returns the origin identifier (file path, URL, or event ID) and origin type for each search result
- R25 (parent R25): Developer can run automated benchmark comparisons of hybrid vs the BM25+semantic control (with single-axis diagnostics) and get per-topic NDCG@10 output in the thesis-gate protocol's terms. **Status:** partial (two-axis control not implemented)
- R26 (parent R26): Developer can create a case within a tenant
- R27 (parent R27): Developer can delete a case and all its memory units
- R28 (parent R28): Developer can add members to a case. Membership is attribution metadata (listings, activity feed); it does not authorize access in the current phase
- R29 (parent R29): Developer can remove members from a case
- R30 (parent R30): Developer can list cases within a tenant
- R31 (parent R31): Developer can view case status including memory unit count, last activity timestamp, and the ingestion state of the most recent unit (one of the Glossary ingestion states)
- R32 (parent R32): System enforces strict single-case ownership per memory unit — reassignment requires deletion and re-ingestion
- R33 (parent R33): System maintains case-scoped graph edges and paths between memory units within a case; cross-case edges and traversal remain forbidden through Phase 1.5
- R34 (parent R34): Developer can search across all cases within a tenant, returning independently ranked results with mandatory case attribution while every graph contribution remains case-local
- R35 (parent R35): Developer can delete an individual memory unit from a case
- R36 (parent R36): Developers can view recent ingestion, search and membership activity within a case. Both stored activity and its API representation must protect sensitive URL values under FR2.
- R37 (parent R37): Developer can annotate or correct a memory unit, with annotations tracked as linked memory units
- R38 (parent R38): Operator can create a tenant with tenant-scoped backend principals and tenant-scoped indexes (isolation *outcome* is NFR8; mechanism is architecture-owned)
- R39 (parent R39): Operator can complete verified tenant erasure: purge every product projection, make EventStore-held tenant content irreversibly inaccessible, and record the access-telemetry erasure handoff. Replay, restart, and restore cannot resurrect erased content; unreadable restored payloads are quarantined, and the deleted tenant ID cannot be reused
- R40 (parent R40): Operator can verify tenant isolation via automated checks
- R41 (parent R41): Operator can list tenants
- R42 (parent R42): Operator can update tenant configuration after creation (rate limits, display name, settings)
- R43 (parent R43): Before accepting an embedding-provider or index-schema change that requires reindexing, the Phase 1 native API must tell the operator that existing vectors require rebuilding and require explicit acknowledgement. The acknowledged rebuild may degrade service for that tenant. It must catch up to authoritative changes, verify parity and activate the new configuration atomically for the tenant. Any later CLI exposure must relay the warning and acknowledgement.
- R44 (parent R44): System derives or verifies tenant and case authority server-side on every external and internal path. An explicit tenant conflict is rejected before retrieval or mutation with a clear error and zero restricted output. Request fields, app identity, case membership and channel credentials alone confer no authority.
- R45 (parent R45): Operator can view current configuration of a tenant (embedding provider, rate limits, index status)
- R46 (parent R46): System can index CausationId and CorrelationId carried by ingested content metadata as typed, directional graph edges
- R47 (parent R47): Developer can traverse the graph from a starting node with configurable depth, including causal chains where causal edges exist
- R48 (parent R48): Developer can filter graph traversal by edge type
- R49 (parent R49): When an intermediate node in a causal chain is not indexed, the traversal result includes a gap marker with the missing node identifier
- R50 (parent R50): System supports edge types: `caused_by`, `correlated_with`, `references`, `contains`, `annotates` — each with default confidence
- R51 (parent R51): Developer can promote AI-inferred edge confidence when verifying a relationship
- R52 (parent R52): System maintains chronological ordering and timestamps on causal chain nodes
- R53 (parent R53): Developers can ingest and retrieve memory through working, enrolled `Hexalith.McpCli` operations for the approved Phase 1 scope. Phase 1.5 adds its approved CLI capabilities. Operations that require user authority must pass the NFR10 transport-specific admission checks before enrollment. The compatibility table records the expected output and recovery behavior. **Status:** partial pending target delivery.
- R54 (parent R54): Developer can interact with search, ingestion, traversal, and case-info capabilities via MCP tools. **Phase:** 1.5
- R55 (parent R55): CLI supports multiple output formats: human-readable (default), JSON, and table
- R56 (parent R56): CLI provides actionable error messages with recovery suggestions for, at minimum: server unreachable (name the boot command); authentication or tenant-claim mismatch (name the authenticated tenant without disclosing restricted evidence); unknown tenant or case id; true empty tenant or case (name an implemented next action); incomplete/delayed ingestion; active filters; stale evidence; unit `failed` (name the stage and error); backend degraded (name the unavailable/excluded axes); provider rate-limited (name the retry window). A generic "no results" message is insufficient, and unavailable target commands are never presented as completed actions. The CLI exit-code map (`CliExitCodes`) is the machine-readable side of this list
- R57 (parent R57): Developer can discover available *implemented* actions from empty states and error conditions (empty-state copy + `--help` examples). Does not require a universal command catalog of unbuilt verbs.
- R58 (parent R58): MCP tools include typed parameter schemas with descriptions for LLM agent consumption. **Phase:** 1.5
- R59 (parent R59): System can auto-discover event types published to DAPR pub/sub topics. **Phase:** 1.5. Happy path is conventions + subscription; schema evolution requires handler registration.
- R60 (parent R60): System can generate dual embeddings for events (raw payload + natural language description). **Phase:** 1.5
- R61 (parent R61): System can automatically index CausationId/CorrelationId metadata as graph edges without developer mapping code on the EventStore happy path. **Phase:** 1.5
- R62 (parent R62): Developer can list registered event handlers and detect handler registration mismatches. **Phase:** 1.5
- R63 (parent R63): A hybrid result exposes relevance confidence in 0.0–1.0 and unweighted normalized per-axis rank contributions. Native single-axis results identify their own score measure (FR19/NFR24).
- R64 (parent R64): System tracks metadata origin (human-declared vs AI-inferred) and metadata confidence per metadata field on every memory unit
- R65 (parent R65): Every memory unit records `ingested_by`. External attribution binds to the authenticated issuer and subject, normalized once at ingress and compared ordinally thereafter. The same subject at different issuers yields distinct actors. Trusted internal attribution uses the canonical `system:*` principal for the authenticated allowlisted workload after its active-tenant grant check. Caller-supplied provenance cannot override either identity.
- R66 (parent R66): When selected search axes degrade, the system returns a safe partial result if at least one selected axis can respond and fails only when none can. The Evidence Packet distinguishes unavailable, excluded, and available-with-no-hits axes and reports freshness impact plus recovery guidance; empty results distinguish true absence, empty/wrong scope, incomplete or delayed ingestion, filters, stale evidence, authorization refusal, and backend degradation. Unauthorized responses contain no restricted evidence, and no surface promotes an incomplete ingestion revision
- R67 (parent R67): System records search and access events per tenant as access telemetry (Glossary) — infrastructure telemetry that applications may build access records on; not a tamper-evident audit trail. Telemetry delivery failure never changes domain truth or rolls back an accepted product mutation
- R68 (parent R68): Operator can configure embedding provider and model per tenant
- R69 (parent R69): System enforces per-tenant rate limit ceilings for embedding API calls
- R70 (parent R70): System tracks the embedding provider and model used for each memory unit's vectors
- R71 (parent R71): A developer can export all memory units, metadata and graph edges for a case or tenant in a portable format. Story 8.3 delivered basic streamed JSON ahead of Phase 2. The application capability belongs to Phase 2. Its deployed paths require verifiable origin and payload integrity, controlled custody transfer, cleanup of source-held copies and refusal of same-population imports from an erased origin. These safeguards also protect the active FR39/NFR16 erasure boundary under AD-16/AD-21. Epic 26 owns operational backup and recovery.
- R72 (parent R72): System exposes liveness for process viability and readiness for authentication configuration, the DAPR control boundary, and EventStore command availability. Search-backend outages report capability degradation while safe selected axes remain usable rather than making the entire server unready
- R73 (parent R73): Operator can detect index/graph divergence via consistency check
- R74 (parent R74): Operator can repair detected index/graph inconsistencies via a dry-run-then-apply consistency repair that cannot cross tenants, cannot silently delete units without provenance in access telemetry, and cannot invent edges the current authoritative EventStore revision does not support
- R75 (parent R75): Retried V1 commands with the same tenant-, case-, and operation-scoped idempotency token, and retried CloudEvents with the same tenant, case, exact validated source, and event ID, produce one durable domain mutation. Each authoritative source-version/schema-generation/embedding-configuration tuple may produce one idempotent projection outcome, so a legitimate reprojection under a new epoch is not suppressed; duplicate delivery never creates another memory unit. **Phase:** MVP. **Status:** partial (authoritative durable suppression is incomplete)

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Make a Defensible Release Decision

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 35)

## Original scope and routing notes

**Status:** approved epic; the stories below are approved backlog evidence units, not sprint-selected and not proof that G1–G6 pass. **Owner:** Administrator. Each measurement or profile packet is independently rerunnable. The G6 matrix marks missing evidence as blocker; it never grants credit from a story status or risk acceptance.
