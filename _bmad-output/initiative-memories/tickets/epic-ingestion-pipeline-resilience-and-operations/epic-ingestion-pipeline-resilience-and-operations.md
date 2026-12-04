---
type: "epic"
title: "Ingestion Pipeline Resilience & Operations"
parent: "initiative-memories"
status: "done"
covers: ["R2", "R3", "R8", "R9", "R10", "R11", "R12"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Ingestion Pipeline Resilience & Operations

## Description

Developer can ingest from URLs and directories, monitor pipeline status per case, view failed units with error details, re-ingest failed content, and rely on per-tenant load management with automatic retry. System survives restarts without data loss. This is production-grade ingestion that builds on the basic pipeline from Epic 1.

## Outcome

Developer can ingest from URLs and directories, monitor pipeline status per case, view failed units with error details, re-ingest failed content, and rely on per-tenant load management with automatic retry. System survives restarts without data loss. This is production-grade ingestion that builds on the basic pipeline from Epic 1.

## Requirements

- R1 (parent R2): Developers can ingest a URL into a specified case. Fetch and scoped duplicate detection use the original source. On success, duplicate delivery and failure, sensitive URL path and query values must be absent from structured logs, rendered logs and the case activity described in FR36.
- R2 (parent R3): Developer can batch-ingest content from a directory into a specified case
- R3 (parent R8): System applies the measurable bounded per-tenant admission and concurrency contract in NFR13 so one tenant's batch, repair, recovery, or migration work cannot starve another tenant's interactive ingestion or query work
- R4 (parent R9): System retries failed ingestion automatically with configurable limits
- R5 (parent R10): Developer can view ingestion status per case as counts per ingestion state (`pending`, `extracting`, `embedding`, `projecting`, `indexed`, `failed`)
- R6 (parent R11): Developer can view failed ingestion units with error details and failure stage
- R7 (parent R12): Developer can manually trigger re-ingestion of failed or previously ingested content, individually or in bulk

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Developer can ingest from URLs and directories, monitor pipeline status per case, view failed units with error details, re-ingest failed content, and rely on per-tenant load management with automatic retry. System survives restarts without data loss. This is production-grade ingestion that builds on the basic pipeline from Epic 1.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 6)

## Original scope and routing notes

Developer can ingest from URLs and directories, monitor pipeline status per case, view failed units with error details, re-ingest failed content, and rely on per-tenant load management with automatic retry. System survives restarts without data loss. This is production-grade ingestion that builds on the basic pipeline from Epic 1.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-ingestion-pipeline-resilience-and-operations/epic-ingestion-pipeline-resilience-and-operations-retrospective.md`
