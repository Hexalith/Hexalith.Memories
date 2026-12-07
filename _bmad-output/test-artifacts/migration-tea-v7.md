---
type: migration
status: draft
created: "2026-12-07"
module: tea
from: "3 with v6 story keys"
to: "3 with v7 story keys"
backup: ".tea-v7-migration-backup-20261207-1724"
---

# TEA v7 Story-Key Migration Plan

## Scope & Backup

- **Test artifacts folder:** `_bmad-output/test-artifacts`
- **Backup folder:** `.tea-v7-migration-backup-20261207-1724/` (11/11 files verified; self-ignored via `.gitignore` holding `*`; never stage).
- **Method v7 verification:** `_bmad-output/migration-v6-v7/migration-v6-v7.md` has `status: done`; `tickets.py status initiative-memories` and `tickets.py status backlog` both succeed.

## Planned Moves (Approved Sets)

### Set 1 — Story `8.2` (`memories--e8-s2`)

- **Disposition:** `adopted`
- **Old path:** `_bmad-output/test-artifacts/atdd-checklist-8-2.md`
- **New path:** `_bmad-output/test-artifacts/atdd/atdd-checklist-memories--e8-s2.md`
- **Ticket `ref` & container:** `8.2` @ `_bmad-output/initiative-memories/tickets/epic-observability-and-system-health`
- **Confirmed via:** `uv run _bmad/method/scripts/tickets.py --project-root . find "initiative-memories" "8.2"` (`title: "Consistency Verification & Repair"`, `status: "done"`, `file: null`, `plan: ".../story-consistency-verification-and-repair-plan.md"`).
- **Exact evidence used:**
  1. Frontmatter `inputDocuments[0]` cites `_bmad-output/implementation-artifacts/8-2-consistency-verification-and-repair.md`, which `_bmad-output/migration-v6-v7/migration-v6-v7.md` (lines 151 and 751) maps directly to v7 ticket `8.2` in `epic-observability-and-system-health` and archives at `_bmad-output/initiative-memories/archive-v6/build-records/8-2-consistency-verification-and-repair.md`.
  2. Frontmatter `story_id: '8-2'` and H1 heading `# ATDD Checklist — Story 8.2: Consistency Verification & Repair` match v7 ticket `8.2` (`Consistency Verification & Repair`).
- **Identity field changes:**
  - `storyId`: *(none; legacy `story_id: '8-2'`)* → `'8.2'`
  - `storyKey`: *(none)* → `'memories--e8-s2'`
  - `runKey`: *(none)* → `'story-memories--e8-s2'`
  - `ticketRef`: *(none)* → `'8.2 @ _bmad-output/initiative-memories/tickets/epic-observability-and-system-health'`
  - `storyFile`: *(none)* → `''` (entry is not a pulled leaf file)
  - `migratedFrom`: added with `{ path: '_bmad-output/test-artifacts/atdd-checklist-8-2.md', story_id: '8-2', storyKey: '8-2' }`
- **Citation resolution (`inputDocuments` preserved verbatim; `resolvedSources` added):**

| Original citation | Current location | Status |
|---|---|---|
| `_bmad-output/implementation-artifacts/8-2-consistency-verification-and-repair.md` | `_bmad-output/initiative-memories/archive-v6/build-records/8-2-consistency-verification-and-repair.md` | `resolved` |
| `_bmad/tea/config.yaml` | `_bmad/config.toml` | `resolved` |
| `_bmad/core/config.yaml` | `_bmad/config.toml` | `resolved` |
| `_bmad/tea/testarch/knowledge/test-levels-framework.md` | `.agents/skills/bmod-tea/knowledge/test-levels-framework.md` | `resolved` |
| `_bmad/tea/testarch/knowledge/test-priorities-matrix.md` | `.agents/skills/bmod-tea/knowledge/test-priorities-matrix.md` | `resolved` |
| `_bmad/tea/testarch/knowledge/test-quality.md` | `.agents/skills/bmod-tea/knowledge/test-quality.md` | `resolved` |
| `tests/Hexalith.Memories.Server.Tests/Workflows/TenantDeletionWorkflowTests.cs` | `tests/Hexalith.Memories.Server.Tests/Workflows/TenantDeletionWorkflowTests.cs` | `resolved` |
| `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/VerifyConsistencyActivityTests.cs` | `tests/Hexalith.Memories.Server.Tests/Activities/Indexing/VerifyConsistencyActivityTests.cs` | `resolved` |
| `tests/Hexalith.Memories.Server.Tests/Endpoints/TenantConfigurationEndpointTests.cs` | `tests/Hexalith.Memories.Server.Tests/Endpoints/TenantConfigurationEndpointTests.cs` | `resolved` |
| `tests/Hexalith.Memories.Cli.Tests/ClientRest/MemoriesClientTests.cs` | `tests/Hexalith.Memories.Cli.Tests/ClientRest/MemoriesClientTests.cs` | `resolved` |
| `src/Hexalith.Memories.Server/Activities/Indexing/VerifyConsistencyActivity.cs` | `src/Hexalith.Memories.Server/Activities/Indexing/VerifyConsistencyActivity.cs` | `resolved` |
| `src/Hexalith.Memories.Server/Activities/Indexing/ConsistencyResult.cs` | `src/Hexalith.Memories.Server/Activities/Indexing/ConsistencyResult.cs` | `resolved` |

## Conflicts

None. `_bmad-output/test-artifacts/atdd/atdd-checklist-memories--e8-s2.md` does not exist.

## Unresolved Sets (Left in Place Unchanged)

| Path | Disposition | Reason |
|---|---|---|
| `_bmad-output/test-artifacts/atdd-checklist-epic-1.md` | `unresolved` | Matches root `atdd-checklist-<key>.md` pattern with pre-v7 key `epic-1`, but covers Epic 1 across 6 stories (1.1–1.6) rather than a single story ticket. |
| `_bmad-output/test-artifacts/automation-summary.md` | `unresolved` | Fixed root output combining multiple scopes (Epic 1 Gap Closure for Stories 1.1–1.5, Story 18.8, and Story 2.7); names no single story. |

## Non-Story Outputs (Out of Scope — Untouched)

- `_bmad-output/test-artifacts/automation-summary-epic-1-2026-03-29.md` (epic-scoped automation summary)
- `_bmad-output/test-artifacts/framework-setup-progress.md` (framework setup checkpoint)
- `_bmad-output/test-artifacts/traceability/traceability-matrix.md`, `e2e-trace-summary.json`, `gate-decision.json` (release-scoped gate traceability, `gateType: release`)
- `_bmad-output/test-artifacts/automation-temp/*.json` (3 intermediate run logs)

## File Journal

| Source | Destination | Disposition | State |
|---|---|---|---|
| `_bmad-output/test-artifacts/atdd-checklist-8-2.md` | `_bmad-output/test-artifacts/atdd/atdd-checklist-memories--e8-s2.md` | `adopted` | `pending` |
| `_bmad-output/test-artifacts/atdd-checklist-epic-1.md` | *(unchanged)* | `unresolved` | `left` |
| `_bmad-output/test-artifacts/automation-summary.md` | *(unchanged)* | `unresolved` | `left` |

## Verification Checklist

- [ ] Approved set at planned path; no file overwritten
- [ ] Tracked moved file preserves git rename history (`git log --follow`); no commit includes backup
- [ ] No workflow folder holds two files with one story key; no preserved conflicts needed
- [ ] Adopted checkpoint `runKey`, `storyKey`, `ticketRef`, `storyId`, `storyFile` match new location and body/status/steps equal backup
- [ ] Adopted checkpoint check (N/A for in-progress resume — Story 8.2 ATDD checklist is completed at `step-05-validate-and-complete`)
- [ ] All 12 `inputDocuments` verbatim against backup; every `resolvedSources` row points to an existing path
- [ ] Preserved files check (0 preserved conflicts)
- [ ] Re-running detect recognizes completed plan + unresolved list and changes nothing
- [ ] `.tea-v7-migration-backup-20261207-1724/` holds all 11 original test artifact files
