---
title: 'Record sprint story transition rationale'
type: 'feature'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Implement DW-222 using the maintainer decision recorded on September 6. Record story transition rationale in machine-readable sprint-status data, and let the sprint tooling query and validate it. Preserve compatibility with existing status files and the scalar `development_status` mapping. Verify that a documented Story 1.4 transition survives sprint-status regeneration and remains queryable.

</frozen-after-approval>

## Implementation Notes

- The ledger format treats items without a `severity:` field as unspecified. The batch checked explicit severity first and used numeric ID to break ties. DW-222 was the first eligible numbered item. Its parent subject is sprint tracking.
- The current sprint-status tooling already round-trips YAML and exposes status and validation commands. The historical source for Story 1.4's transition to review is commit `e0542e4cb883fe039476d4f4ea05467558211dc3`.
- Sprint-tracking siblings DW-33 and DW-408 concern historical transitions. No current reader uses `last_updated` as a per-story timestamp or relies on a committed `in-progress` history row. DW-223 already records completion for the story/sprint dual-write check.
- `transition_rationales` is an optional story-keyed map. The status command exposes recognized records. Validation reports malformed records. Normal and fresh regeneration retain the map, including records for retired stories. The registry records Story 1.4's move to review.
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 uv run --no-cache .agents/skills/bmad-sprint-planning/scripts/tests/test_sprint_plan.py` passed 52 tests. The matching `.agent` and `.claude` scripts each passed the same 52 tests. The dedicated implementation agent ran the 15 story-readiness tests and verified the canonical Story 1.4 record in disposable normal and fresh regenerations.

## Review Triage Log

- Patched the attended and automated Build sync guidance to record reasons from its evidence. The deterministic generator preserves supplied reasons.
- Patched the sprint planning guidance to surface rationale and evidence when requested.
- Patched regeneration to report malformed records while preserving the original data for explicit repair.
- Patched validation to require the canonical story-key shape and retain valid historical keys.
- Evidence references can name a commit, story artifact, or other durable source. The field validator checks the shape. The archived transition was independently checked against Git and the story artifact.
- The baseline registry validator rejected its pre-existing offset timestamp. The timestamp compatibility correction belongs in a separate commit.
- Patched ordinary regeneration to retain comments on surviving story keys.
- This is a standalone deferred item, so the canonical story phase ledger does not apply. Recorded the focused commands and results above.
