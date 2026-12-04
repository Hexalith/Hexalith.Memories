---
type: "feature"
ticket: 8
title: "Benchmark Quality Calibration"
status: "done"
v6_key: "26-8-benchmark-quality-calibration"
sources: []
---

# Benchmark Quality Calibration

No separate v6 build record was found. This status comes from the archived tracker or explicitly recorded planning status.

## Original planning acceptance criteria

**Given** the fixed eight-query corpus, ground truth, top-10 NDCG scorer, strict `hybrid > best active single axis` rule, 80% threshold, and Redis/Falkor execution,
**When** production weighted-RRF calibration is applied and the complete Release benchmark runs,
**Then** all 17 tests pass with none skipped,
**And** at least 7 of 8 queries are strict hybrid wins,
**And** the approved calibration target is 8 of 8 wins with no per-query regression.

**Given** two independent complete benchmark runs,
**When** their per-query results are compared,
**Then** NDCG@10 metrics and win outcomes are identical.

**Given** explicit weights, persisted legacy weights, missing or empty axes, ties, attribution, score bounds, and NL default-off behavior,
**When** focused regression tests run,
**Then** all established compatibility and determinism contracts remain green.

**Given** verified green evidence,
**When** Epic 26 records are reconciled,
**Then** historical 6/8 evidence remains intact,
**And** Story 26.8, the benchmark action, the alignment action, and Epic 26 are marked done.
