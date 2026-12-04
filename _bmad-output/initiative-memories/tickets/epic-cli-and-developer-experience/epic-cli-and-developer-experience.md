---
type: "epic"
title: "CLI & Developer Experience"
parent: "initiative-memories"
status: "done"
covers: ["R53", "R55", "R56", "R57", "R64", "R67"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# CLI & Developer Experience

## Description

Developer can accomplish MVP thesis-validation tasks via a CLI tool with actionable error messages including recovery suggestions, multiple output formats (human-readable, JSON, table), tenant/case scope visibility, metadata origin tracking display, explain output, and a README quickstart path that proves the under-30-minute first-search gate. MVP CLI essentials are `ingest`, `search --explain`, `case create/delete`, `tenant create/delete/verify`, benchmark support, and README quickstart validation. Full CLI polish (`explore`, `status`, `handlers`, `quickstart`, batch directory ingestion, richer diagnostics) is Phase 1.5 unless explicitly pulled forward. This is the Gate 3 critical path.

## Outcome

Developer can accomplish MVP thesis-validation tasks via a CLI tool with actionable error messages including recovery suggestions, multiple output formats (human-readable, JSON, table), tenant/case scope visibility, metadata origin tracking display, explain output, and a README quickstart path that proves the under-30-minute first-search gate. MVP CLI essentials are `ingest`, `search --explain`, `case create/delete`, `tenant create/delete/verify`, benchmark support, and README quickstart validation. Full CLI polish (`explore`, `status`, `handlers`, `quickstart`, batch directory ingestion, richer diagnostics) is Phase 1.5 unless explicitly pulled forward. This is the Gate 3 critical path.

## Requirements

- R1 (parent R53): Developers can ingest and retrieve memory through working, enrolled `Hexalith.McpCli` operations for the approved Phase 1 scope. Phase 1.5 adds its approved CLI capabilities. Operations that require user authority must pass the NFR10 transport-specific admission checks before enrollment. The compatibility table records the expected output and recovery behavior. **Status:** partial pending target delivery.
- R2 (parent R55): CLI supports multiple output formats: human-readable (default), JSON, and table
- R3 (parent R56): CLI provides actionable error messages with recovery suggestions for, at minimum: server unreachable (name the boot command); authentication or tenant-claim mismatch (name the authenticated tenant without disclosing restricted evidence); unknown tenant or case id; true empty tenant or case (name an implemented next action); incomplete/delayed ingestion; active filters; stale evidence; unit `failed` (name the stage and error); backend degraded (name the unavailable/excluded axes); provider rate-limited (name the retry window). A generic "no results" message is insufficient, and unavailable target commands are never presented as completed actions. The CLI exit-code map (`CliExitCodes`) is the machine-readable side of this list
- R4 (parent R57): Developer can discover available *implemented* actions from empty states and error conditions (empty-state copy + `--help` examples). Does not require a universal command catalog of unbuilt verbs.
- R5 (parent R64): System tracks metadata origin (human-declared vs AI-inferred) and metadata confidence per metadata field on every memory unit
- R6 (parent R67): System records search and access events per tenant as access telemetry (Glossary) — infrastructure telemetry that applications may build access records on; not a tamper-evident audit trail. Telemetry delivery failure never changes domain truth or rolls back an accepted product mutation

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Developer can accomplish MVP thesis-validation tasks via a CLI tool with actionable error messages including recovery suggestions, multiple output formats (human-readable, JSON, table), tenant/case scope visibility, metadata origin tracking display, explain output, and a README quickstart path that proves the under-30-minute first-search gate. MVP CLI essentials are `ingest`, `search --explain`, `case create/delete`, `tenant create/delete/verify`, benchmark support, and README quickstart validation. Full CLI polish (`explore`, `status`, `handlers`, `quickstart`, batch directory ingestion, richer diagnostics) is Phase 1.5 unless explicitly pulled forward. This is the Gate 3 critical path.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 7)

## Original scope and routing notes

Developer can accomplish MVP thesis-validation tasks via a CLI tool with actionable error messages including recovery suggestions, multiple output formats (human-readable, JSON, table), tenant/case scope visibility, metadata origin tracking display, explain output, and a README quickstart path that proves the under-30-minute first-search gate. MVP CLI essentials are `ingest`, `search --explain`, `case create/delete`, `tenant create/delete/verify`, benchmark support, and README quickstart validation. Full CLI polish (`explore`, `status`, `handlers`, `quickstart`, batch directory ingestion, richer diagnostics) is Phase 1.5 unless explicitly pulled forward. This is the Gate 3 critical path.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-cli-and-developer-experience/epic-cli-and-developer-experience-retrospective.md`
