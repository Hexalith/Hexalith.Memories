---
type: "epic"
title: "Use Memories through the shared Hexalith CLI"
parent: "initiative-memories"
covers: ["R1", "R2", "R3", "R10", "R11", "R12", "R23", "R26", "R27", "R28", "R29", "R30", "R31", "R36", "R38", "R39", "R40", "R41", "R45", "R53", "R54", "R55", "R56", "R57", "R58", "R64"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Use Memories through the shared Hexalith CLI

## Description

A developer or operator can perform eligible Memories operations through `Hexalith.McpCli`, inspect scope and progress, recover from errors, and use human, table, JSON, and MCP forms with the same truthful meaning. The epic delivers each enrolled operation against its current server contract and proves compatibility before any old-surface retirement; it does not claim G3 until the clean-machine manual path is measured. **FRs reinforced:** FR1–FR3, FR10–FR11, FR23, FR26–FR31, FR36, FR38–FR41, FR45, FR47–FR48, FR53–FR58, FR64. FR12 enrollment is conditional on the owner inventory; its Phase 1 REST delivery remains sufficient. Search/evidence presentation consumes the Epic 33 contract wherever the owner inventory enrolls it. **NFR/gate obligations:** NFR23, NFR30, NFR37; G3. Phase 1.5 MCP work remains gated by L1 and the PRD phase boundary. **Owner boundary:** Shared command/enrollment/output behavior belongs in the McpCli owner repository; Memories supplies its versioned operations, server authority, and compatibility fixtures. **Registration hold, rechecked 2026-11-21.** McpCli Stories 4.4 and 4.5 are done. The approved v1.1.0 inventory defers L03 search and withdraws the L06 compatibility wizard. For FR53 and the G3 walkthrough, the Memories and McpCli owners must identify an eligible search query, its handler and tenant/user authorization, and record the approved disposition before registering its operation story. Story 35.7 needs the delivered tenant, case, ingest and search path. [Owner inventory](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md) · [Approval receipt](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/evidence/story-5-10/approval.json)

## Outcome

A developer or operator can perform eligible Memories operations through `Hexalith.McpCli`, inspect scope and progress, recover from errors, and use human, table, JSON, and MCP forms with the same truthful meaning. The epic delivers each enrolled operation against its current server contract and proves compatibility before any old-surface retirement; it does not claim G3 until the clean-machine manual path is measured. **FRs reinforced:** FR1–FR3, FR10–FR11, FR23, FR26–FR31, FR36, FR38–FR41, FR45, FR47–FR48, FR53–FR58, FR64. FR12 enrollment is conditional on the owner inventory; its Phase 1 REST delivery remains sufficient. Search/evidence presentation consumes the Epic 33 contract wherever the owner inventory enrolls it. **NFR/gate obligations:** NFR23, NFR30, NFR37; G3. Phase 1.5 MCP work remains gated by L1 and the PRD phase boundary. **Owner boundary:** Shared command/enrollment/output behavior belongs in the McpCli owner repository; Memories supplies its versioned operations, server authority, and compatibility fixtures. **Registration hold, rechecked 2026-11-21.** McpCli Stories 4.4 and 4.5 are done. The approved v1.1.0 inventory defers L03 search and withdraws the L06 compatibility wizard. For FR53 and the G3 walkthrough, the Memories and McpCli owners must identify an eligible search query, its handler and tenant/user authorization, and record the approved disposition before registering its operation story. Story 35.7 needs the delivered tenant, case, ingest and search path. [Owner inventory](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md) · [Approval receipt](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/evidence/story-5-10/approval.json)

## Requirements

- R1 (parent R1): Developer can ingest content from local files into a specified case
- R2 (parent R2): Developers can ingest a URL into a specified case. Fetch and scoped duplicate detection use the original source. On success, duplicate delivery and failure, sensitive URL path and query values must be absent from structured logs, rendered logs and the case activity described in FR36.
- R3 (parent R3): Developer can batch-ingest content from a directory into a specified case
- R4 (parent R10): Developer can view ingestion status per case as counts per ingestion state (`pending`, `extracting`, `embedding`, `projecting`, `indexed`, `failed`)
- R5 (parent R11): Developer can view failed ingestion units with error details and failure stage
- R6 (parent R12): Developer can manually trigger re-ingestion of failed or previously ingested content, individually or in bulk
- R7 (parent R23): LLM Agent can constrain search response size by token budget. **Phase:** 1.5
- R8 (parent R26): Developer can create a case within a tenant
- R9 (parent R27): Developer can delete a case and all its memory units
- R10 (parent R28): Developer can add members to a case. Membership is attribution metadata (listings, activity feed); it does not authorize access in the current phase
- R11 (parent R29): Developer can remove members from a case
- R12 (parent R30): Developer can list cases within a tenant
- R13 (parent R31): Developer can view case status including memory unit count, last activity timestamp, and the ingestion state of the most recent unit (one of the Glossary ingestion states)
- R14 (parent R36): Developers can view recent ingestion, search and membership activity within a case. Both stored activity and its API representation must protect sensitive URL values under FR2.
- R15 (parent R38): Operator can create a tenant with tenant-scoped backend principals and tenant-scoped indexes (isolation *outcome* is NFR8; mechanism is architecture-owned)
- R16 (parent R39): Operator can complete verified tenant erasure: purge every product projection, make EventStore-held tenant content irreversibly inaccessible, and record the access-telemetry erasure handoff. Replay, restart, and restore cannot resurrect erased content; unreadable restored payloads are quarantined, and the deleted tenant ID cannot be reused
- R17 (parent R40): Operator can verify tenant isolation via automated checks
- R18 (parent R41): Operator can list tenants
- R19 (parent R45): Operator can view current configuration of a tenant (embedding provider, rate limits, index status)
- R20 (parent R53): Developers can ingest and retrieve memory through working, enrolled `Hexalith.McpCli` operations for the approved Phase 1 scope. Phase 1.5 adds its approved CLI capabilities. Operations that require user authority must pass the NFR10 transport-specific admission checks before enrollment. The compatibility table records the expected output and recovery behavior. **Status:** partial pending target delivery.
- R21 (parent R54): Developer can interact with search, ingestion, traversal, and case-info capabilities via MCP tools. **Phase:** 1.5
- R22 (parent R55): CLI supports multiple output formats: human-readable (default), JSON, and table
- R23 (parent R56): CLI provides actionable error messages with recovery suggestions for, at minimum: server unreachable (name the boot command); authentication or tenant-claim mismatch (name the authenticated tenant without disclosing restricted evidence); unknown tenant or case id; true empty tenant or case (name an implemented next action); incomplete/delayed ingestion; active filters; stale evidence; unit `failed` (name the stage and error); backend degraded (name the unavailable/excluded axes); provider rate-limited (name the retry window). A generic "no results" message is insufficient, and unavailable target commands are never presented as completed actions. The CLI exit-code map (`CliExitCodes`) is the machine-readable side of this list
- R24 (parent R57): Developer can discover available *implemented* actions from empty states and error conditions (empty-state copy + `--help` examples). Does not require a universal command catalog of unbuilt verbs.
- R25 (parent R58): MCP tools include typed parameter schemas with descriptions for LLM agent consumption. **Phase:** 1.5
- R26 (parent R64): System tracks metadata origin (human-declared vs AI-inferred) and metadata confidence per metadata field on every memory unit

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

A developer or operator can perform eligible Memories operations through `Hexalith.McpCli`, inspect scope and progress, recover from errors, and use human, table, JSON, and MCP forms with the same truthful meaning. The epic delivers each enrolled operation against its current server contract and proves compatibility before any old-surface retirement; it does not claim G3 until the clean-machine manual path is measured. **FRs reinforced:** FR1–FR3, FR10–FR11, FR23, FR26–FR31, FR36, FR38–FR41, FR45, FR47–FR48, FR53–FR58, FR64. FR12 enrollment is conditional on the owner inventory; its Phase 1 REST delivery remains sufficient. Search/evidence presentation consumes the Epic 33 contract wherever the owner inventory enrolls it. **NFR/gate obligations:** NFR23, NFR30, NFR37; G3. Phase 1.5 MCP work remains gated by L1 and the PRD phase boundary. **Owner boundary:** Shared command/enrollment/output behavior belongs in the McpCli owner repository; Memories supplies its versioned operations, server authority, and compatibility fixtures. **Registration hold, rechecked 2026-11-21.** McpCli Stories 4.4 and 4.5 are done. The approved v1.1.0 inventory defers L03 search and withdraws the L06 compatibility wizard. For FR53 and the G3 walkthrough, the Memories and McpCli owners must identify an eligible search query, its handler and tenant/user authorization, and record the approved disposition before registering its operation story. Story 35.7 needs the delivered tenant, case, ingest and search path. [Owner inventory](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md) · [Approval receipt](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/evidence/story-5-10/approval.json)

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 32)

## Original scope and routing notes

A developer or operator can perform eligible Memories operations through `Hexalith.McpCli`, inspect scope and progress, recover from errors, and use human, table, JSON, and MCP forms with the same truthful meaning. The epic delivers each enrolled operation against its current server contract and proves compatibility before any old-surface retirement; it does not claim G3 until the clean-machine manual path is measured.
**FRs reinforced:** FR1–FR3, FR10–FR11, FR23, FR26–FR31, FR36, FR38–FR41, FR45, FR47–FR48, FR53–FR58, FR64. FR12 enrollment is conditional on the owner inventory; its Phase 1 REST delivery remains sufficient. Search/evidence presentation consumes the Epic 33 contract wherever the owner inventory enrolls it.
**NFR/gate obligations:** NFR23, NFR30, NFR37; G3. Phase 1.5 MCP work remains gated by L1 and the PRD phase boundary.
**Owner boundary:** Shared command/enrollment/output behavior belongs in the McpCli owner repository; Memories supplies its versioned operations, server authority, and compatibility fixtures.
**Registration hold, rechecked 2026-11-21.** McpCli Stories 4.4 and 4.5 are done. The approved v1.1.0 inventory defers L03 search and withdraws the L06 compatibility wizard. For FR53 and the G3 walkthrough, the Memories and McpCli owners must identify an eligible search query, its handler and tenant/user authorization, and record the approved disposition before registering its operation story. Story 35.7 needs the delivered tenant, case, ingest and search path. [Owner inventory](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md) · [Approval receipt](../../../../references/Hexalith.McpCli/_bmad-output/implementation-artifacts/evidence/story-5-10/approval.json)

| Epic claim | Class | Command / evidence from repository root | Observed | Verdict |
| --- | --- | --- | --- | --- |
| "Stories 4.4 and 4.5 are still `backlog`" | Status | `rg -e '^  4-4-' -e '^  4-5-' references/Hexalith.McpCli/_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` | Both entries are done at McpCli `8042275f`. | corrected |
| "The approved v1.1.0 inventory defers L03 search and withdraws the L06 compatibility wizard." | Disposition | Read the linked receipt's decision and rows L03 and L06 of the linked inventory. | Approved. Both rows are excluded from coverage. | confirmed |


