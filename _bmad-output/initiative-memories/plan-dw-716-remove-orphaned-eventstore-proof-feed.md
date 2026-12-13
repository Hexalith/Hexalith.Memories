---
title: 'DW-716: remove the orphaned EventStore proof-feed workaround'
type: chore
ticket: ''
created: '2026-12-13'
status: built
baseline_revision: '4d5674b989d8b7c34993c2bd90d9658cbb321c81'
route: oneshot
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Deferred item DW-716 has two halves. The first is Story 28.1's self-signed EventStore proof-feed workaround (`tools/ci/provision-eventstore-local-feed.sh` plus the tracked `999.1.20-proof` manifest). It is now orphaned: Memories restores the published `Hexalith.EventStore.*` packages (`MemoriesEventStoreMinimumVersion` 5.6.0 in `Directory.Packages.props`), and nothing in `.github`, `src`, `tests`, `tools` or `docs` references either file. The entry's own re-open trigger says to remove the workaround once a real package is available. The second half (`WaitFor(eventStoreGateway)` start-ordering in `src/Hexalith.Memories.AppHost/Program.cs`) stays blocked, because the baseline EventStore gateway exits and there is no start-order evidence.

**Approach:** Delete the two tracked workaround files. Keep the `.gitignore` line `tools/nuget-local-feeds/NuGet.local.config` as a guard, and reword its 3-line comment to say the workaround is retired and the line only stops leftover local proof-feed artifacts (the trusted-signer config) from being committed. Append a dated `note: 2026-12-13` to DW-716 recording the resolved half (citing the commit subject) and why the start-ordering half stays blocked. DW-716 stays `status: open`.

**Decisions (orchestrator, 2026-12-13):** Option C. Do not delete the ignored local artifacts on this machine (`tools/nuget-local-feeds/NuGet.local.config`, `tools/nuget-local-feeds/hexalith-eventstore-999.1.20-proof.fa2d1c9910f8/`). They are outside git and their deletion cannot be undone. Keep the ignore line, and list those paths in the final report. Do not change the AppHost, any Hexalith.CiCd-owned path, or any other ledger entry. Leave the historical `_bmad-output` records that mention the workaround as they are.

**Success signal:** `git grep` finds no reference to the script, the manifest, or `999.1.20-proof` outside the historical `_bmad-output` records, and Release builds of the Server and AppHost restore the EventStore packages from nuget.org without the local feed.

</frozen-after-approval>

## Implementation Notes

Oneshot route: a mechanical removal of two orphaned tracked files, a 3-line `.gitignore` comment rewording and a one-line ledger note. No product code changes. Remediation runtime checklist: not applicable, because no workflow or runtime surface is touched. Story phase ledger: not applicable, because this is a deferred-work item, not a governed story.

Pre-change grep (HEAD 4d5674b9): `git grep -E "provision-eventstore-local-feed|nuget-local-feeds|999\.1\.20-proof|NuGet\.local\.config|fa2d1c9910f8" -- . ':(exclude)_bmad-output' ':(exclude)references'` matched only the two files themselves and `.gitignore:228`. Tests, `tests/tooling`, `docs`, `src`, `.github` and the remaining `tools` had no hits, and no test enumerates `tools/ci` or `tools/nuget-local-feeds`.

Files changed: deleted `tools/ci/provision-eventstore-local-feed.sh` and `tools/nuget-local-feeds/hexalith-eventstore-999.1.20-proof.fa2d1c9910f8.manifest.json`; reworded the `.gitignore` comment above the kept `tools/nuget-local-feeds/NuGet.local.config` guard; appended the DW-716 `note: 2026-12-13` line.

Verification run: the post-change grep matches only `.gitignore:228`. `dotnet build src/Hexalith.Memories.Server -c Release` and `dotnet build src/Hexalith.Memories.AppHost -c Release` both succeeded with 0 warnings and 0 errors. Both `project.assets.json` files list only `https://api.nuget.org/v3/index.json` as a source, list only the root `NuGet.config` and the user `NuGet.Config` as config files, and resolve `Hexalith.EventStore.*` 6.0.0.

Surprise: two ignored local artifacts from the workaround still exist on this machine (`tools/nuget-local-feeds/NuGet.local.config` and `tools/nuget-local-feeds/hexalith-eventstore-999.1.20-proof.fa2d1c9910f8/`). The orchestrator chose option C: keep them and keep the ignore guard.

Commit type: the shared commitlint policy (`references/Hexalith.Builds/Github/guard/commitlint_bridge.mjs` `type-enum`, the same at the pinned 75991ae3) rejects `chore`. The commit therefore uses `build(tooling): ...`, because the removed files were NuGet restore-feed build tooling. The ledger note cites that subject.

## Review Triage Log

Quick review, pass 1. Verdicts: high 0, medium 0, low 2, false 2, maybe-false 0.

- low, patched: the DW-716 note stated "still exits" as a 2026-12-13 observation without a new run. It now reads "exited when last observed (2026-11-29, exit code 1; not re-run in this change)".
- low, rejected: the DW-716 `location:` field and re-open trigger still name the retired workflows and script. The brief limits this change to appending a dated note, and the new note records the resolution.
- false: "unrelated working-tree changes could be committed". Process advice, not a defect in the diff. The commit stages explicit paths only, and `.gitignore` and `deferred-work.md` contain only this change's hunks (checked with `git diff`).
- false: "plan review metadata is out of date". The diff was generated before the frontmatter update. The on-disk plan, which is what gets committed, has `review: quick`, `review_source: pinned` and `lenses_ran: [quick]`.

## Verification

**Commands:**
- `git grep -n -I -E "provision-eventstore-local-feed|999\.1\.20-proof|fa2d1c9910f8|nuget-local-feeds" -- . ':(exclude)_bmad-output' ':(exclude)references'` -- expected: only the `.gitignore` guard line and its comment
- `dotnet build src/Hexalith.Memories.Server -c Release` -- expected: success, EventStore packages restored from nuget.org
- `dotnet build src/Hexalith.Memories.AppHost -c Release` -- expected: success
