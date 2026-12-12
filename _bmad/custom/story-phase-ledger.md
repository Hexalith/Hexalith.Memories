# Story Phase Ledger Policy

This policy is the canonical, update-safe handoff contract for story-scoped
test counts and changed-file ownership. Workflows must use the exact phase names
`create-story`, `correct-course`, `dev-story`, `qa-gap-closure`, and
`code-review`.

`correct-course` was admitted to the canonical set on 2026-07-28 by the
Administrator, during Story 31.1's second-pass code review. An approved sprint
change proposal that lands between creation and development changes the story's
File List and can change its counts; before this amendment those effects had no
row of their own, so a `correct-course` phase either went unrecorded or was
folded into a later row that did not perform the work. Story 31.1 is the worked
example: suppressing its row would have left the `epics.md` and ratification
proposal paths joining the cumulative set with no row accounting for them. Like
`qa-gap-closure`, the row is required only when that phase actually ran.

## Canonical Change Log

Every governed story must contain this table before it enters `ready-for-dev`:

```markdown
## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
```

Append one row after each phase that performs governed work. Rows are
chronological and append-only. A repeated phase appends another row with that
same canonical phase name; it never overwrites an earlier row. The
`qa-gap-closure` row is optional only when no story-bound QA gap-closure work
occurred. All other completed phases require their row.

## Test-Count Evidence

Each `Test count` cell must record, for every affected discovery unit:

- the runner-derived phase delta, including `+0` when discovery count is
  unchanged, and tests removed when applicable;
- the cumulative story delta from the `create-story` baseline;
- before and after discovery totals when available;
- the named unit reported by the runner, such as test methods or test cases;
- the exact evidence command.

Arithmetic is valid only between comparable discoveries: the named unit,
runner, discovery scope, filters, and relevant configuration must match. If any
of those change, record an explicit mapping before subtraction. Treat a newly
added or deleted discovery scope as a named `0 -> N` or `N -> 0` transition;
map a renamed scope explicitly instead of silently treating its totals as the
same lane. Never combine methods, cases, projects, or assemblies into an
unlabeled total, and never infer a count from prose, checkboxes, or file totals.

Capture the observed total immediately before and after each governed phase.
The phase delta is the in-scope change between those snapshots; the cumulative
story delta is the sum of in-scope phase deltas from the create baseline. When
comparable out-of-scope work changes the same discovery lane between phases,
name its owner/evidence and record the external delta separately so that
`create baseline + cumulative story delta + external delta = observed total`.
Do not absorb external work into the story delta or leave unexplained drift.
When behavior is strengthened without changing discovery count, record `phase
delta +0` and describe the strengthened behavior in `Change`; do not claim an
added test.

When discovery cannot run, do not invent a count. Record the exact command,
blocker, owner, consequence, and reopen trigger. Blocked evidence remains an
open gate when the missing result is needed to prove count agreement.

## Phase Ownership

For a governed story created before this policy, the first participating
workflow must append a `create-story` adoption baseline before other edits. Its
`Change` cell must identify policy adoption, its owner, the current comparable
discovery totals and command (or complete blocked-evidence record), and the
reconciled cumulative File List. Earlier deltas are not reconstructed or
invented; the adoption point becomes the story baseline.

- `create-story` creates the canonical table and baseline row. Record actual
  phase delta `+0`, planned tests or range when quantified, baseline discovery
  totals when run, or a precise reason discovery was not run.
- `dev-story` reads the create baseline, obtains post-development discovery,
  records actual phase and cumulative deltas, and repairs stale permitted count
  references before handing off to review.
- `qa-gap-closure` starts from the latest chronological ledger row and the
  create baseline, records the QA delta, recomputes cumulative deltas and
  totals, and repairs all permitted stale count references. If no governing
  story exists and the work is not represented as story gap-closure, the test
  summary must state
  `story phase ledger: N/A — standalone QA`. Work represented as story
  gap-closure must resolve its governing story before any edits.
- `code-review` independently checks the ordered rows, same-unit arithmetic,
  live discovery evidence, reviewed diff, and stale permitted story-record
  references. After selected review patches, but before status synchronization,
  append the final row with the review-patch delta, including `+0` when no test
  count changed.

Workflows may repair count prose only in the Change Log, File List, Dev Agent
Record, dedicated QA test summary, and dedicated code-review record/findings
sections authorized by their base workflow. Story intent, acceptance criteria,
task definitions, and other human-owned or frozen sections remain read-only.

## Cumulative File List Reconciliation

At every phase, compare the cumulative story-scoped changed-file set with the
story File List. Include every added, modified, deleted, renamed implementation,
test, documentation, summary, and tracked workflow artifact in scope. Do not
absorb unrelated dirty-worktree changes. A policy-approved excluded session or
generated artifact must be named with its explicit reason.

Record `matched N/N` in the phase row together with the declared comparison
baseline, the name-status/diff command or artifact, and any named exclusions
with owner and reason. The compared name-status set is authoritative: a rename
is one entry that identifies both old and new paths, while a path restored
exactly to its baseline leaves the cumulative set. The cumulative File List and
the in-scope changed-file set must contain identical entries before handoff; a
partial or phase-local-only File List is not reconciled.

### Declared Exclusions

A named exclusion is only honoured in machine-readable form. Free prose in the
File List or a ledger cell records intent for a human reader; it does not exempt
a path from the executable gate.

```markdown
### File List Exclusions

- `path/to/file` — owner: <name>; <reason>
```

Every bullet needs a backticked path, a named owner, and a reason. An exclusion
missing any of the three is a violation, not an exclusion.

## Evidence-Table Status Reconciliation

A governed story that declares an evidence, checkpoint, or gate table — any
table carrying a `Review status` or `Review state` column — owns that table's
truthfulness at every status transition. Before `review`, each row must hold
a completed state with its completion date, an explicit blocked state naming
owner, consequence, and reopen trigger, or a dated `transferred` state. Keep
each published checkpoint label in its evidence section even when the work moves.
For a scope transfer, cite the approving decision and the destination alongside the owner,
consequence, and reopen trigger. For example:

| Checkpoint | Review state | Completion date | Disposition |
| ---------- | ------------ | --------------- | ----------- |
| C1 | transferred | 2026-07-30 | Decision: approved change proposal dated 2026-07-30; Destination: Story 27.5; Owner: deployment adapter owner; Consequence: C1 evidence is pending; Reopen trigger: destination scope changes |

Before `done`, no row may remain `pending` or dateless. For an audit of a
committed story change, pass `--commit-sha <commit>` from its checkout so the
checker can compare its checkpoints with the parent commit.

A row left at `pending` under a story that reads `review` or `done` is a false
record, not a formatting lapse: it asserts that the story's own declared proof
was never produced. Repair the row, or restate the story status.

## Local Review Readiness Audit

This audit is a local BMad workflow responsibility. It does not depend on a
commit hook, a CI job, or the retired readiness script. Before publishing
`in-review` (`review` in a legacy story), evaluate that state prospectively.
Recheck it on a direct review resume. After patches and the final `code-review`
row, recheck C1 against the final diff and audit the prospective `done` state.
Keep the actual artifact and tracker unchanged until their transition is due.

| Check | Required evidence |
| :---- | :---------------- |
| C1 — File List | Reconcile the exact non-empty cumulative story diff against the File List in both directions. Use the original ledger baseline, include both rename endpoints and untracked in-scope paths, and apply only documented, owned exclusions. Do this on any branch, including `main`. Count a rename once for reconciliation but check both literal paths. |
| C2 — Ledger | `create-story` comes first, development precedes QA or review, and `done` requires a final `code-review` after all in-scope work. Audit every performed phase and its cells for non-placeholder reconciliation, comparable discovery commands, same-unit arithmetic, and actual execution or a complete blocker. Recording a blocker does not establish missing count agreement. |
| C3 — Status | Confirm the actual status uses the applicable plan or story vocabulary and the requested transition is valid. Label every unpublished status as prospective. |
| C4 — Artifact ownership | Resolve the exact v7 ticket and plan with the ticket finder, or identify the canonical legacy story and its exact active sprint row. The v7 plan owns status and must join exactly one live ticket. Where an active legacy row is required, validate the current row and the transition with its owning phase. An explicitly governed standalone spec has no inferred ticket or sprint join. Archived trackers are not a second board. |
| C6 — Checkpoints | Inspect every table with a `Review status` or `Review state` column and compare published checkpoint labels against the actual artifact's history. Require a known, unambiguous state, a real completion date for completed or transferred evidence, and owner, consequence, and reopen trigger for blocked evidence. At `done` blocked dispositions must also be dated. Pending, contradictory, dropped, or unresolved required evidence fails the audit. |

For C1, record the comparison revision and exact commands. For a live worktree,
collect `git diff --name-status --no-renames -z "$baseline" --` and
`git ls-files --others --exclude-standard -z`. For a committed snapshot,
use the exact baseline and reviewed commit instead of the worktree and do not
include untracked files. When a rename is declared, verify the pairing with a
separate rename-aware name-status diff while retaining both literal paths in
C1. For filenames containing a
backslash or newline, a top-level `* Git path:` File List or exclusion bullet
can carry the exact path as a JSON string inside the code span. A path excluded
from comparison cannot also be credited in the File List. An empty set, unknown
baseline, or ambiguous file ownership cannot yield a passing audit.

Use the actual artifact path and ticket or story key in the audit record. Log
its actual and evaluated status, commands and observed results, and a disposition
for each check. Reuse existing ledger and evidence records rather than silently
reconstructing absent evidence. A reviewer's independent discovery and execution
checks cannot be replaced by a previously recorded pass. Honor story-specific
receipts, including Story 27.3's C0 receipt for its eight independently discovered
and executed tests from the same Release assembly, when that story is reviewed.
A passing ledger audit does not replace acceptance tests or runtime evidence.

There is deliberately no `File List` / `File Scope` set-agreement check. `File
Scope` is a forward-looking allow-list and `File List` a backward-looking
record, so allowed but unchanged paths are normal.

## Fail-Closed Status Gates

- Do not set `ready-for-dev` or mutate sprint status unless the canonical table
  and reconciled `create-story` row exist.
- Do not set `review` unless the required create and development rows, discovery
  evidence or precise blocker record, same-unit arithmetic, cumulative File
  List, and evidence-table row states all reconcile and the Local Review
  Readiness Audit passes for the exact artifact. An unresolved artifact, a
  missing check, or a no-op is not evidence.
- Do not set `done` unless every performed phase has an ordered row, the final
  review row reflects post-patch evidence, live counts agree, every in-scope
  changed path is reconciled, and no evidence-table row remains `pending`.

For chunked review, the current invocation must carry explicit evidence that
all in-scope chunks are complete before it appends the final review row or sets
`done`. An intermediate chunk may emit findings, but it cannot finalize the
ledger or synchronize completion status.

Route an unambiguous count, row, stale-reference, or File List repair to
`patch`. Route ambiguous story scope or exclusion ownership to
`decision_needed`. Missing rows, stale totals, unresolved evidence required for
agreement, mixed-unit arithmetic, or unaccounted files halt status advancement.
