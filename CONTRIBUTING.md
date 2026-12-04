# Contributing

This checkout prepares migration to Hexalith.CiCd. Root npm release tooling has
been retired. The module still runs the story and evidence checks described below
and uses root npm tooling for local commit validation. Shared adoption and hosted
release qualification await the released prerequisites.

## Setup

Clone with root-declared submodules under `references/` or initialize them before restoring:

```powershell
git submodule update --init
dotnet restore Hexalith.Memories.slnx
```

The repository uses `Hexalith.Memories.slnx`. Do not create or rely on a stale `.sln` file.

## Branches and Pull Requests

Use short topic branches:

```text
feat/<short-name>
fix/<short-name>
docs/<short-name>
chore/<short-name>
```

Pull requests should describe the user-visible change, list affected packages when package behavior
or public API changes, and include the validation commands you ran. Reviews must pass before merge.

## Story File Scope

Every implementation story that is used for development should include a `## File Scope` section.
Use this shape for new stories:

```markdown
## File Scope

Allowed files for this story:

- `path/or/glob` - short reason

Read/verify only:

- `path/to/context.md`

Forbidden by default:

- `src/**/*.cs`
```

The writable contract is the direct bullet list under `Allowed files for this story:`. Existing
artifacts may also use `Expected files to add or edit:` or `Allowed to modify:`. The validator
extracts only backtick-wrapped paths or globs from that list. `Read/verify only:` and
`Forbidden by default:` are reviewer guidance and diagnostic context; they do not grant write access.
An unbackticked direct bullet in the writable list produces a warning on stderr with the artifact
path and line number; it remains excluded from scope. Indented explanations, fenced examples and
bullets outside the writable list do not produce this warning.

Labels may also appear as nested ATX headings at levels three through six, for example
`### Allowed files for this story` or `### Read/verify only:`. The colon is optional for heading
labels. Every nested heading ends the previous list; only an explicit allowed label starts another
writable list. Indented code examples cannot open writable lists. A sibling `##` heading (including
a repeated `## File Scope`) or parent `#` heading ends the File Scope section. This gate supports
ATX headings marked with `#`; Setext underlined headings do not define scope boundaries. Use the
ATX form for all scope sections. Plain rationale prose between bullets retains the existing list.

Commit-message files, story artifacts and changed-files inputs must use UTF-8; an optional UTF-8
BOM is accepted. Invalid encoding produces an actionable validation error without a traceback.
Local input and artifact paths in diagnostics are relative POSIX-style paths. On Windows, paths
on another drive use an `<external>/` prefix with the drive or UNC anchor omitted. These display
rules do not change filesystem lookup or authorization.

Manually supplied changed-file inputs are normalized to repository-relative POSIX-style paths.
Blank lines are ignored. A nonblank entry that normalizes to an empty path fails validation.
The local hooks use Git's NUL-delimited path list so spaces, Unicode, and newlines are preserved.
The hooks treat renames as a deletion and an addition and check both paths.

The story scope check discovers the artifact owner key in the same order locally and in CI:

1. explicit CLI argument, such as `--story-key 12-3-story-file-scope-enforcement`
2. a commit trailer named `Story:` or `Story-Key:`
3. a branch name containing a full story key, such as `feature/12-3-story-file-scope-enforcement`

An owner key can be a numeric sprint story key or the exact filename stem of a standalone
`spec-*` artifact. A standalone spec is eligible only when its artifact exists under
`_bmad-output/implementation-artifacts/` and carries the same parseable `## File Scope` contract as
a story. Keep the full spec key aligned across sources, for example:

```text
branch: fix/spec-resolve-story-gate-commit-path
Story-Key: spec-resolve-story-gate-commit-path
```

An extended key selects the exact artifact. `spec-example-extra` selects `spec-example-extra.md`.
The scope check reports a no-op when the arguments, commit message, and branch name supply no owner.
This rule also covers ownerless dependency automation. Use the controls in the cross-tenant evidence
and story-readiness sections for changes those checks govern.

If two non-empty sources disagree, the check fails closed and reports each `source=key` pair so you
know which input to fix. Keep the branch name and commit trailer aligned when both are present.

The validator also fails closed if any single source contains more than one story key — for
example, a `--story-key "<key-a> and <key-b>"` value, a single `Story:` or `Story-Key:` trailer
that lists two keys, or a branch name with two distinct keys separated by a non-`-`/`_` character
such as `/`. The diagnostic enumerates every detected key so the contributor does not have to
guess which one was preferred.

If `git interpret-trailers` is unavailable (Git missing or not on `PATH`), the validator surfaces
a clean validation error that names the missing tool and points at the install/`PATH` fix; it does
not emit a Python `FileNotFoundError` traceback.

Enable the repository-managed hooks with `git config core.hooksPath .githooks`. Use Node.js 22.12
or newer, run `npm ci` for local commitlint, and make Python 3.11 or newer available as `python3`
or `python`.
The `pre-commit` hook checks the current index using the branch name. The `commit-msg` hook reads
the index again so files staged during pre-commit are checked with the proposed message. It shares
that snapshot with the scope, tenant-isolation evidence, and review-readiness checks.

The hosted `story-file-scope` job supplies Git's C-quoted path list. The validators decode it
without normalizing the filenames, preserving the same exact paths as the NUL-delimited lists
used by the local hooks.

Run the focused story-scope fixtures with `python3 -m unittest discover -s tests/tooling/story_scope -p '*_test.py'`.

Use `Scope-Override:` only for narrow, audited exceptions:

```text
Scope-Override: docs/dev/story-scope.md - companion operator note discovered during implementation
```

Valid overrides name an exact repository-relative path or a narrow glob plus a short rationale.
Invalid examples include `*`, `.`, `src`, `src/**`, and prose-only values such as `repo-wide cleanup`.
An exact override authorizes only that path; it does not authorize siblings, children, suffixes, or
partial-string matches. Overrides also do not bypass forbidden-default areas such as submodule
contents, release scripts, `package-lock.json`, or runtime/source paths without a separate human,
product, or architecture decision.

Forbidden-default paths can still appear in a story's `Allowed files for this story:` block when the
story author has made a deliberate decision to touch them. Listing the path in the allow-list IS the
"separate human/product/architecture decision" that authorizes the change; reviewers should treat any
allow-list entry that intersects the forbidden-default list as a load-bearing scope decision and call
it out explicitly in story review.

The forbidden-default list (one source of truth, in `tools/check-story-file-scope.py`) currently
covers: `src/**/*.cs`, `tests/**/*.cs`, `tools/publish-nuget.ps1`, `tools/pack-release.ps1`,
`tools/test-release.ps1` (retired by Story 30.6; it stays forbidden so the old runner cannot be
recreated silently), `package-lock.json`, and the submodule trees under `references/`
(`references/Hexalith.AI.Tools/**`, `references/Hexalith.Builds/**`,
`references/Hexalith.Commons/**`, `references/Hexalith.EventStore/**`,
`references/Hexalith.FrontComposer/**`, `references/Hexalith.PolymorphicSerializations/**`,
and `references/Hexalith.Tenants/**`). Submodule pointer changes (a tree entry like the bare
`references/Hexalith.EventStore` path with no children) are also detected and treated as
forbidden-default — the matcher uses recursive `**` semantics so a `<submodule>/**` glob matches
both the bare submodule path and any path beneath it.

To run the check directly:

```powershell
python tools/check-story-file-scope.py --story-key 12-3-story-file-scope-enforcement --changed-file CONTRIBUTING.md
python tools/check-story-file-scope.py --branch-name feature/12-3-story-file-scope-enforcement --changed-files-file changed-files.txt --commit-message-file commit-message.txt
```

This guardrail has narrow non-goals: it does not change runtime behavior, release tooling, package
metadata, or submodule contents. Do not initialize nested submodules recursively for story-scope work.

## Cross-Tenant Negative Evidence

The repository rule *"Tenant isolation requires attached negative evidence"*
(`_bmad-output/project-context.md`, `### Testing Rules`) is enforced by
`tools/check-tenant-isolation-evidence.py`. When a changed file matches a
tenant-isolation surface glob listed in `tools/tenant-isolation-surfaces.txt`
(tenant/case routing, auth claims and authorization filters, tenant status,
index/key/graph selection, actor IDs, MCP authorization/execution, attribution),
the resolving story/spec must carry a `## Cross-Tenant Negative Evidence`
section. A change that touches no surface is a silent no-op.

The section must contain exactly one of these dispositions (`**Label:**` lines,
optionally bulleted):

```markdown
## Cross-Tenant Negative Evidence

**Surfaces:** <named affected surfaces>
**Tests:** `Xxx.CrossTenantDenialTests` (one or more backticked test names)
**Command:** `dotnet test ... --filter "..."`
**Result:** N passed; cross-tenant denial precedes dependencies.
```

If the proof cannot run, record an accepted blocker instead — `**Accepted
blocker:**`, `**Owner:**`, `**Consequence:**`, `**Reopen trigger:**` (all
required). If a matched file provably changes no live isolation path, state
`**Not triggered:** <reason>`. Cite Story 20.2 (denial-before-dependency) and
Story 24.3 (verifier/tenant-marker) when applicable, or the newer canonical
replacement.

Story resolution and precedence match the File Scope check (`--story-key` >
`Story:`/`Story-Key:` trailer > branch name). The gate runs in the `commit-msg`
hook (not `pre-commit`, which cannot see the trailers) and as a step of the
`story-file-scope` CI job. As a last resort, a change with no story/spec may
carry a `Tenant-Isolation-Evidence: not-applicable - <reason>` commit trailer;
the non-empty reason is logged.

To run the check directly:

```powershell
python tools/check-tenant-isolation-evidence.py --story-key <your-story-key> --changed-file src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs
python tools/check-tenant-isolation-evidence.py --branch-name feature/<your-story-key> --changed-files-file changed-files.txt --commit-message-file commit-message.txt
```

## Sprint Status History Conventions

`_bmad-output/implementation-artifacts/sprint-status.yaml` records current story
states as scalar values under `development_status`. Record the reason for a
story transition in `transition_rationales` under the same story key, with the
date (`YYYY-MM-DD`), `from` and `to` statuses, a short `rationale`, and an
`evidence` reference to a durable artifact or commit. Keep earlier entries in
the story's list. Existing files without transition records still load.

The sprint planning script's `status` JSON exposes `transition_rationales` by
story key. Its `validate` command reports malformed records. Both ordinary
regeneration and `generate --fresh` retain the recorded history, including
entries for stories that have since left the active plan.
Regeneration warns about malformed history and preserves it for explicit repair.

- Reference detailed evidence in the story artifact, deferred-work entry, run
  log, or review or retrospective document from the `evidence` field. Keep
  narratives and validation transcripts in the linked artifact.
- Preserve historical status lines. Add records of earlier transitions when
  the prior state, new state, date, and reason have a documented source.

## Story Review Readiness

Enforced by `.githooks/commit-msg` and by the `story-file-scope` CI job, using
`tools/check-story-review-readiness.py`. The gate resolves a story from
`--story-key`, a `Story:`/`Story-Key:` trailer, or the branch name. If no story
resolves the check is a documented no-op, so `correct-course` commits are
unaffected.

Five checks run against the resolved artifact:

| Check | Fails when |
| :---- | :--------- |
| C1 | a governed active artifact has no non-empty `### File List`, or that list differs from the in-scope changed set (exact paths in both directions; no wildcard matching) |
| C2 | a governed review/done artifact lacks its ledger or status-required creation/development/review rows; canonical phases violate lifecycle dependencies; a Date, Change, Test count or File List reconciliation cell is a placeholder; or the newest row lacks `matched N/N` or a complete labelled blocked-evidence record |
| C3 | the artifact declares no status or uses a value outside the applicable v7 plan or legacy sprint status vocabulary |
| C4 | a v7 plan does not join exactly one live ticket, or a legacy story disagrees with its `development_status` row (legacy standalone specs do not require a row) |
| C6 | a row in any table with a `Review status`/`Review state` column has an unknown or pending state, lacks a required completion date, or records a blocked disposition without accountability metadata at `review` or `done` |

The v7 plan owns status. For migrated stories use the recorded v6 key; for a
new story without one use `spec-<slug>`. C1 applies to `in-progress` and the
review lane, including v7 `built`. A legacy `in-review` spec still agrees with
`review` in the legacy sprint tracker.
The line-oriented changed-file and File List interfaces represent a rename by
listing both its old and new paths separately. Hook, CI and checker Git collectors
use `--no-renames` so rename detection cannot hide the source path, with
`core.quotepath=false` so Unicode paths remain literal UTF-8. This is a
path inventory; the human phase ledger can still describe one rename operation.

C6 accepts completed states `complete`, `completed`, `reviewed`, `verified`,
`passed`, and `applied` (case-insensitive, with optional explanatory suffixes).
Each needs a real ISO calendar date (`YYYY-MM-DD`) in the `Completion date`
column or the review-status text; dates elsewhere in the row do not qualify.
Unknown states, typos and pending states fail closed. Completed states with
explicit pending/blocked clauses also fail. Templates and scheduled dates do
not establish completion, and duplicate review-status columns are ambiguous.

Blocked dispositions start with `blocked`, `waived`, `deferred`, `accepted`,
`not applicable`, or `n/a` and require non-placeholder `owner:`, `consequence:`,
and `reopen trigger:` values, once each, in the row's cells. An `Owner` or
`Accountable owner` column can supply the owner. A named column owner must
agree with an explicit owner label; duplicate owner columns are ambiguous.
For example:

```text
blocked; owner: Developer; consequence: proof remains open; reopen trigger: runner restored
```

At `review`, that accountable record may remain undated. At `done`, it must
also carry a date in the completion-date column or review-status text. A dated
blocked record documents a disposition, not successful execution of its proof.
C6 remains inactive below review; newly exposed historical violations must be
reported honestly rather than treated as completed evidence.

Story 27.3 also requires its current C0 handoff row to be independently reviewed
and complete at `review` and `done`. Its `C0 Independent Review Receipt` table
records the reviewer's successful clean, Release build, discovery of eight unique
methods, and canonical execution of all eight. Discovery and execution must use
the same Release assembly. The checker validates the recorded receipt in the
selected story snapshot. The reviewer owns the execution and acceptance.

C2 requires `create-story` first and development before QA or review. Repeated
phases, including development after review and later `correct-course` rows,
remain valid; `done` requires a final `code-review` row after that work. Date,
Change and blocker fields must not contain explicit template markers such as
`<name>` or `...`. An affirmative reconciliation starts with `matched N/N` or
`Cumulative matched N/N`; matched text inside a command is not a result.
A blocked reconciliation uses semicolon-separated labels with one
non-placeholder value each, for example:

```text
command: python3 tools/discover.py; blocker: runner unavailable; owner: Developer; consequence: count agreement remains open; reopen trigger: runner restored
```

Use Markdown code spans around commands containing semicolons followed by
metadata-like labels; those labels then remain part of the command. A bare
`blocked` or `not run` is insufficient. Recording a blocker does not
prove count agreement or that the command ran. Ungoverned prose remains a
no-op; missing-ledger enforcement starts at review/done.

Exclusions must be machine-readable. Free prose in the File List records intent
for a human reader but does not exempt a path:

```markdown
### File List Exclusions

- `path/to/file` — owner: Another Story; concurrent work, not credited here
```

Every bullet needs a backticked path, a named owner, and a reason. Whitespace
alone is not an owner. Excluded paths are removed from the changed set before
comparison and must not also be credited in the File List.

When the changed set comes from Git's hosted C-quoted or local NUL-delimited paths, use a
top-level `* Git path:` bullet to represent exact filenames containing literal backslashes or
newlines. Both sections accept this form alongside conventional bullets.

```markdown
### File List

* Git path: `"docs/with\\backslash.md"`

### File List Exclusions

* Git path: `"docs/with\nnewline.md"` — owner: Another Story; concurrent work
```

Put a canonical JSON string, including its double quotes, in the code span.
Use `\\` for a literal backslash and `\n` for a newline. Generate the canonical
spelling with ``json.dumps(path, ensure_ascii=True).replace("`", r"\u0060")``.
Use the exact repository-relative Git path. Empty components, `.`, and `..`
are invalid. Comparison preserves every decoded character, including whitespace.

Run it yourself before moving a story to review:

```bash
python3 tools/check-story-review-readiness.py --story-key <your-story-key> --derive-cumulative
python3 tools/check-story-review-readiness.py --branch-name feature/<your-story-key> --changed-files-file changed-files.txt --commit-message-file commit-message.txt
```

Use `--derive-cumulative` locally: the staged set is one commit's files, not the
story's cumulative diff, so without it C1 misreads a multi-commit story. CI
passes the pull-request range directly and deliberately omits the flag.

Genuine exceptions use a commit trailer with a non-empty reason:

```
Story-Review-Readiness-Bypass: platform outage blocks discovery, tracked as DW-123
```

**Two limits, so a green run is not over-read.** The gate skips C1 on `main`,
where `baseline_commit..HEAD` returns unrelated work — that check first bites in
CI against the PR range. And a green exit proves none of: count arithmetic,
that recorded tests were executed, or that a cited command was truly run. Those
remain the code-review ledger auditor's job.

There is deliberately no `File List` / `File Scope` agreement check. `File
Scope` is a forward-looking allow-list and `File List` a backward-looking
record, so "allowed but unchanged" is normal, and a `Scope-Override:` trailer
can legitimately place a changed path outside the declared scope. That relation
is already enforced at commit time by `tools/check-story-file-scope.py`.

## Epic 14 Story Close-out Rules

Epic 14 stories exist to take ownership of deferred review findings. The
following bookkeeping rules apply to every Epic 14 story before it is moved to
review.

- List every targeted deferred ID in the story's Dev Agent Record completion
  notes and mark each one `resolved`, `accepted`, or `carried-forward` using the
  schema documented at the top of
  `_bmad-output/implementation-artifacts/deferred-work.md`.
- Discussing an item is not closure. Closure requires code, test, documentation,
  or explicit acceptance evidence captured in the entry's `Evidence:` or
  `Rationale:` field.
- An entry intentionally left open after the story completes must carry a fresh
  `Re-open trigger:` value that names the future condition under which it should
  be revisited. Do not silently delete or hide such entries.
- Root-declared submodule pointer changes under `references/` are forbidden by
  default. An Epic 14 story must not initialize, update, or bump nested
  submodule pointers as part of its scope.

## Conventional Commits

Release versions are computed from commit messages on `main`.

| Commit type | Release effect |
| --- | --- |
| `fix: correct search timeout handling` | Patch release |
| `feat: add handler mismatch endpoint` | Minor release |
| `feat!: change search result shape` | Major release |
| `feat: change API` with `BREAKING CHANGE:` footer | Major release |
| `docs:`, `test:`, `chore:` | No package release by default |

Commit messages use the shared Builds commit policy. After adoption, run
`python3 references/Hexalith.Builds/check.py` before every push. Preparation
pushes require the separately approved exact-input verification procedure;
the removed root npm manifest is not a commit-validation entrypoint.

## Tests

Published contract-document guards must assert authoritative structure, not whole-document vocabulary.
For Markdown tables, bind guarantees to normalized complete rows or exact adjacent cells and add row-count
or uniqueness checks where omission, duplication, or phantom rows could otherwise pass. Bind narrative-only
claims to their exact owning ATX section; a bare whole-document `ShouldContain` requires an explicit reason.

Every published contract-document guard must also reject raw leaked tool-call markup through the shared
`ContractDocumentGuard` helper. The shared scanner covers opening, closing, attributed, incomplete, and
mixed-case `content`, `invoke`, `parameter`, and `tool_call` tags while allowing ordinary Markdown, HTML,
code spans, and fenced examples.

Run the fast local confidence path before opening a PR. This path does not require Docker or DAPR
sidecars:

```powershell
dotnet restore Hexalith.Memories.slnx
dotnet build Hexalith.Memories.slnx --configuration Release --no-restore
./tools/test.ps1 -Filter "Category!=Integration" -Configuration Release -NoBuild -Coverage -ResultsDirectory "TestResults/test-unit-contract"
python tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json
```

The checked-in coverage contract enforces at least 76.5% unioned line coverage across the required
first-party production assemblies and requires executable evidence for the Server, CLI, and MCP
composition roots plus a nonempty Cobertura report from every inventoried test project. The wrappers
clean the requested repository-local results directory before collection so old attachments cannot
mask a regression.

The Docker-free lane maps `Category!=Integration` to
`Category!=Integration&Category!=Benchmark` and runs the shared inventory in
`tools/test-projects.unit-contract.txt`:

```text
Contracts.Tests
Server.Tests
DerivedStores.Tests
AccessTelemetry.Tests
Cli.Tests
Mcp.Tests
EventStore.Tests
Web.Tests
DomainService.Tests
```

`Hexalith.Memories.TestHelpers` builds through the solution but is not a direct test target.
`Hexalith.Memories.Benchmarks` is intentionally excluded from PR CI. Exact `Category=Benchmark`
selects its one-project inventory but clears the effective trait filter so all 17 tests run, including
the four untraited seeder tests. The wrappers require the resulting TRX to report exactly 17 executed
tests and zero skipped tests, even when the test process returns the known thesis failure. The lane requires Docker and preserves the blocking 80% hybrid-win
and identical-NDCG@10 reproducibility assertions.

### Sandbox test runner workaround

Use the standard `tools/test.*` commands above for normal local development and CI parity. In locked-down
sandbox or WSL environments, `dotnet test` can abort before running tests because VSTest opens a local
TCP listener and receives `SocketException (13): Permission denied`. When that happens, build the
target test project and run the xUnit v3 assembly directly with `DiffEngine_Disabled=true`:

```powershell
dotnet build tests/Hexalith.Memories.Web.Tests/Hexalith.Memories.Web.Tests.csproj --configuration Debug
DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Web.Tests/bin/Debug/net11.0/Hexalith.Memories.Web.Tests.dll -class Hexalith.Memories.Web.Tests.Components.Validation.Epic17ConformanceTests
```

`DiffEngine_Disabled=true` prevents snapshot/diff tooling from launching an external diff tool in the
sandbox. Prefer the narrowest useful xUnit v3 filter (`-class`, `-method`, or `-namespace`) and record
the command, test count, and the VSTest socket limitation in the story or review artifact. Do not use
this workaround as evidence for Docker, DAPR sidecar, Aspire, browser, or other infrastructure lanes;
when those lanes cannot run in the sandbox, record the limitation and run them later in an environment
that provides the required infrastructure.

Use the `Category!=Integration` selector for the Docker-free unit and contract lane. The integration
and benchmark lanes require a running Docker engine. If Docker is unavailable, select the Docker-free
lane explicitly. The integration runner treats an unavailable engine as a failed prerequisite.

Run the fast Docker-backed integration gate after starting Docker:

```powershell
./tools/test.ps1 -Filter "Category=Integration&Category!=IntegrationSlow&Category!=Performance" -Configuration Release -ResultsDirectory "TestResults/integration-fast"
python tools/verify-integration-fast-coverage.py --results-directory TestResults/integration-fast
```

The verifier exits with `0` when all required surfaces passed, `1` when usable TRX evidence lacks
required surfaces, `2` for invalid input, and `3` when there are no usable passed results.

To exercise Dapr token enforcement with the in-process Aspire integration fixture, set
`DAPR_API_TOKEN_MODE=enabled` and leave `DAPR_API_TOKEN` and `APP_API_TOKEN` unset. The fixture generates
its own token pair and passes it only to its Dapr apps, sidecars, and test clients. In Bash, for example:

```bash
env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled \
  dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Debug/net11.0/Hexalith.Memories.IntegrationTests.dll \
  -method 'Hexalith.Memories.IntegrationTests.Tenants.TenantContextEnforcementIntegrationTests.Dapr*'
```

Standalone AppHost launches still accept the legacy `DAPR_API_TOKEN` and `APP_API_TOKEN` inputs when
token mode is enabled. Aspire's child launches do not inherit those inputs as defaults.

The scheduled `.github/workflows/nightly.yml` workflow remains the Tier 3 slow integration bridge:

```powershell
./tools/test.ps1 -Filter "Category=IntegrationSlow" -Configuration Release -ResultsDirectory "TestResults/integration-slow"
```

`Category=IntegrationSlow` must stay out of PR CI unless the team explicitly accepts the added runtime.

## Pull Request CI

`.github/workflows/ci.yml` publishes these stable check names:

| Check | Purpose |
| --- | --- |
| `story-file-scope` | Validate changed files against the originating story's `File Scope`, and require attached cross-tenant negative evidence when a tenant-isolation surface changed. |
| `build` | Always-run aggregate requiring both shared Release verification and local Debug/source verification to succeed. |
| `shared-ci / build-and-test` | Pinned shared Release restore/build with warnings as errors and the explicit Contracts MTP shard. |
| `source-debug` | Debug/source restore/build and at least three passing, unskipped source-selected catalog tests. |
| `test-unit-contract` | Run nine Docker-free unit/contract projects with Coverlet, enforce the 76.5% line gate, and pack/validate the approved NuGet topology before merge. |
| `integration-fast` | Run Docker-backed `Category=Integration&Category!=IntegrationSlow&Category!=Performance` tests and verify required surface evidence. |

Build and test lanes initialize root-declared submodules under `references/` and use the SDK from `global.json`.
`shared-ci` calls `Hexalith/Hexalith.Builds/.github/workflows/domain-ci.yml` at
`28c6d245bcb1584efbb6e8e1cbbcb12b7feeb250`, with a matching `builds-execution-sha` and
`build-timeout-minutes` set to `60`. The shared shard uses `microsoft-testing-platform` and selects
only `Contracts.Tests`, with empty integration and Aspire selections. Shared consumer validation
and coverage stay disabled. Contracts runs in both lanes until collector/report equivalence is
proved.

`build` runs with `always()` after `shared-ci` and `source-debug`; failure, cancellation, skipping or
an unknown result from either dependency fails the stable check. Shared tests retain their TRX in
`blocking-test-results` for seven days. The source lane retains `TestResults/source-catalog.xml` as
`source-catalog-verification`, including after test failure. The four local restore owners remain
`source-debug`, `test-unit-contract`, `web-e2e-specimen` and `integration-fast`, each preserving the
NU1901–NU1904 audit exceptions for its existing dependency graph; the delegated Release restore
uses the repository audit policy without a new suppression.

Scope/isolation/slice/readiness, web E2E, fast integration, deployment and SQL contract checks remain
blocking local lanes. Explicit PR-title commitlint and scheduled slow integration/benchmarks retain
their existing owners. The `test-unit-contract` job runs the `coverage_gate` fixtures to verify the
required report inventory and coverage validation. See the
[release runbook](docs/dev/release-runbook.md#shared-ci-adoption-and-rollback) for lane rollback.

The `test-unit-contract` check uploads TRX plus per-project Cobertura reports as the 14-day
`test-unit-contract-results` artifact. The scheduled/manual benchmark job uploads its TRX and exact
quality JSON separately as `nightly-benchmark-trx` and `nightly-benchmark-quality-result`. Other test
lanes write TRX files under `TestResults/<lane>` and upload those folders as workflow artifacts. The test scripts fail if a
selected project executes zero tests **when `--results-directory` (or `-ResultsDirectory`) is passed**;
local invocations without the flag skip TRX emission and therefore skip the zero-test guard. Pass the
flag locally to enable the same guard CI uses. The Bash wrapper and PowerShell on Linux and macOS
require `python3` on `PATH` when collecting those reports.

The same required job runs the `release_packages` and `publish_nuget` fixtures, then exercises the
real inventory-driven package path without publishing:

```powershell
./tools/pack-release.ps1 -Version 0.0.264 -OutputDirectory artifacts/packages/ci -PackageOnly
```

Package-only mode builds and packs exactly the ten projects in `tools/release-packages.json`, runs
`validate-release-packages.ps1` against the generated `.nupkg` directory and version, and stops before
container/deployment preparation. It does not invoke semantic-release, publish packages, or require a
publishing credential.

DW-718 prepares a separate package-reference check for the shared Release lane. Reproduce the
shared step on Linux in a disposable standalone checkout created with `run-with-temp`.
Prepare the Release solution with the pinned SDK and the direct Builds checkout approved
for the existing-feed runner. Run from the module root, with `./nupkgs` absent:

```bash
python3 scripts/pack-release-packages.py ./nupkgs 0.0.0-ci-test
python3 scripts/validate-nuget-packages.py ./nupkgs
python3 scripts/validate-consumer-package-references.py ./nupkgs
```

The check packs the sentinel version into private build artifacts so the preceding Release
build remains available to the shared test step. It validates all ten release archives. Builds
signs only private copies and restores
nine isolated library consumers with audits and signature checks enabled. The CLI remains
a `DotnetTool` and is validated as an archive. Network access to nuget.org and the Builds
runner's timestamp authority is necessary. A local pass does not enable the caller.
CiCd owns delivery of the paired Builds pin and shared step.

Linux and macOS contributors should use `./tools/test.sh` (the script CI runs) for full parity with the
PR lanes; `./tools/test.ps1` is the Windows-first variant and is used in `CONTRIBUTING.md` examples for
brevity.

Required branch protection for `main` is documented in `docs/dev/branch-protection.md`. Maintainers
must preserve the required checks `story-file-scope`, `build`, `test-unit-contract`, and
`integration-fast` after the workflow has run at least once and GitHub exposes the check names.

Package publication, semantic-release, and caller-owned NuGet Trusted Publishing remain release
automation scope. PR CI packs and validates local artifacts only; it never publishes them.

## Code Review

### Forbidden Default Tolerances

When reviewing infrastructure, scripts, workflow YAML, release automation, or aggregate verification
changes, treat tolerant defaults as suspect by default. Block them unless the PR includes an explicit
idempotency proof, a clear recovery path, or an operator-visible warning, failure, or alert.
Otherwise, request fail-fast behavior.

Until Story 12.5 codifies the canonical mechanism, "operator-visible" means a non-zero CI exit, a
structured log line tagged for operator scan, or an auto-opened issue on failure. This rule is
reviewer judgment today, not automated enforcement.

Scan for these warning patterns. Patterns marked Bash apply to `bash` shell scripts; equivalent
PowerShell suppression idioms appear in the `catch` bullet:

- **Process-substitution or pipeline exit-code swallowing** (Bash), such as `mapfile -t X < <(cmd)`,
  where the consumer command can succeed after the producer command failed. Note: `set -o pipefail`
  and `set -e` do NOT propagate the substituted command's exit status — capture status explicitly,
  e.g. via a temp file or by reading `$?` after the consumer.
- **`actions/upload-artifact` with `if-no-files-found: ignore`**, which can make missing build,
  pack, or test output look successful. Prefer `error`; use `warn` only when absence is explicitly
  non-blocking and documented.
- **`dotnet nuget push --skip-duplicate`** used without an idempotency precondition and
  operator-visible signal. Acceptable for 409-conflict rerun recovery; not a substitute for
  partial-publish detection. Story 12.5 (currently backlog) owns the executable partial-publish
  alert — until it ships, this bullet is reviewer guidance only with no automated enforcement.
- **Per-row or per-iteration zero-count checks** that allow aggregate verifiers to pass when every
  selected row, project, or package verified nothing — and zero-input cases where the inventory
  selected zero rows, projects, or packages should fail loudly rather than report success on an
  empty set.
- **Silent error suppression**: empty `catch { }` blocks in C#; empty `catch { }`,
  `-ErrorAction SilentlyContinue` / `Ignore`, or `$ErrorActionPreference = 'SilentlyContinue'` in
  PowerShell, that swallow exceptions without a written recovery path or alternate signal.
- **`|| true` and equivalent Bash idioms** (`set +e` blocks, `cmd 2>/dev/null`,
  `cmd && true || true`) that discard non-zero exit codes without making the tolerated failure
  visible.
- **Default-empty or sentinel-fallback inventories** (Bash), such as `PROJECTS=()`,
  `PROJECTS=("")`, or `${PATTERN:-*}`, that turn "no inventory" into "match everything" or
  "verify nothing."

Reviewer question: does this code intentionally tolerate a missing artifact, duplicate package,
zero-count result, swallowed exception, missing inventory, or failed command? If yes, the PR must
show why that tolerance is safe and how an operator or reviewer will notice when the tolerated path
happens. Record the rationale in the PR description under a `Tolerance Justification:` section,
with a link to the operator alert mechanism or recovery path.

Canonical source: `_bmad-output/implementation-artifacts/epic-11-retro-2026-04-30.md` (refreshed
Epic 11 carry-forward finding "Tolerant defaults repeatedly hid failure"). The original record is
`_bmad-output/implementation-artifacts/epic-11-retro-2026-04-26.md` Pattern 3. The auto-memory
name `feedback_tolerance_idioms.md` is referenced by planning artifacts but is not present as a
repository file at the time of this commit.

## Release Packages

The approved NuGet package inventory is checked in at `tools/release-packages.json`.

| Package | Publish approved | Notes |
| --- | --- | --- |
| `Hexalith.Memories.Aspire` | Yes | Aspire hosting extensions |
| `Hexalith.Memories.Contracts` | Yes | Shared API contracts |
| `Hexalith.Memories.Client.Rest` | Yes | Typed REST client |
| `Hexalith.Memories.Redis` | Yes | Compatibility-only Redis and FalkorDB surface |
| `Hexalith.Memories.Cli` | Yes | Global .NET tool |
| `Hexalith.Memories.Mcp` | Yes | MCP server package |
| `Hexalith.Memories.ServiceDefaults` | Yes | Shared health, resilience, discovery, and telemetry defaults |
| `Hexalith.Memories.EventStore` | Yes | EventStore integration package |
| `Hexalith.Memories.Telemetry` | Yes | Shared telemetry constants |
| `Hexalith.Memories.EventStoreExtensions` | Yes | EventStore catalog integration |
| `Hexalith.Memories.Server` | No | Runtime service |
| `Hexalith.Memories.AppHost` | No | Aspire host |
| `Hexalith.Memories.Web` | No | Web application host |

Do not add a project to the release package set by changing only `<IsPackable>true</IsPackable>`.
Update `tools/release-packages.json`, package metadata, README packaging, and validation evidence in
the same change.

The inventory currently contains ten approved packages. Every approved package must declare package
ID, description, authors, company, license, project URL,
repository URL, tags, and `PackageReadmeFile`. Package dependency versions stay in
`Directory.Packages.props`; do not add dependency versions to individual project files.

## Release Process

Releases are intentionally dispatched from the current `main` tip through `.github/workflows/release.yml` after successful exact-source push CI. Ordinary pushes never publish. The production job requires a reviewer-protected environment and uses pinned Builds preparation with ten declared packages. The operator checklist and approval readback are in `docs/dev/release-runbook.md`.

The workflow verifies source and destinations, then runs semantic-release. Application tests run in push CI and are not repeated by the release job. semantic-release creates the `v${version}` tag, creates the GitHub Release, packs
every approved package with the same version, and publishes packages to nuget.org. Release jobs do
not commit back to `main`; `main` remains protected and all repository changes still go through pull
requests.

Required release variables:

| Name | Purpose |
| --- | --- |
| `HEXALITH_RELEASE_PUBLISH_ENABLED` | Exact lowercase `true` authorizes publication after dispatch and approval |
| `NUGET_USER` | Individual account that created the NuGet Trusted Publishing policy |
| `HEXALITH_ZOT_REGISTRY` | Optional registry host override; defaults to `registry.hexalith.com` |

Required release secrets:

| Name | Purpose |
| --- | --- |
| `HEXALITH_ZOT_USERNAME`, `HEXALITH_ZOT_API_KEY` | Registry credentials for the five image repositories |

GitHub provides `GITHUB_TOKEN` automatically. Do not store NuGet API keys in `NuGet.config`, `.npmrc`,
workflow literals, logs, or local documentation.

CI/CD automation is owned by Hexalith.CiCd. For local product package checks, run:

```powershell
./tools/validate-release-packages.ps1
./tools/test.ps1 -Filter 'Category!=Integration'
./tools/pack-release.ps1 -Version 0.0.1-ci -OutputDirectory artifacts/packages/test -PackageOnly
python3 -m unittest discover -s tests/tooling/release_dispatch -p '*_test.py'
python3 -m unittest discover -s tests/tooling/release_preflight -p '*_test.py'
```

After authenticated adoption, the central nightly process owns publication.
Root semantic-release dry-run commands are retired. The root npm installation supplies local commitlint.

Do not run a real `dotnet nuget push` locally. Publishing is CI-only.

### Separated integration project ownership

The fast and nightly integration projects are separate complete executables.
`tools/test-projects.integration-fast.txt` selects `Hexalith.Memories.IntegrationTests`;
`tools/test-projects.integration-slow.txt` selects `Hexalith.Memories.Integration.NightlyTests`.
Exact `Category=Integration` selects both. `Category=IntegrationSlow` and
`Category=Performance` select the nightly project; the fast compound selector
selects the fast project. Run a project without a trait selector when qualifying
all its cases, including untagged product tests. On adoption, the shared pipeline will run whole
projects and place the nightly project and all benchmark cases in the nightly hook.
Registration and hosted qualification still require released shared support.
DerivedStores has sole ownership of its test source and a ninth required unit
coverage report; the 76.5% threshold and production source scope are unchanged.
