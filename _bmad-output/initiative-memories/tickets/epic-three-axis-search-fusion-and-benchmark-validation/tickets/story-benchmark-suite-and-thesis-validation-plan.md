---
type: "feature"
ticket: 8
title: "Benchmark Suite & Thesis Validation"
status: "done"
v6_key: "2-8-benchmark-suite-and-thesis-validation"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/2-8-benchmark-suite-and-thesis-validation.md"]
---

# Benchmark Suite & Thesis Validation

# Story 2.8: Benchmark Suite and Thesis Validation

Status: done

## Historical Alias

This artifact reconciles the sprint-status key `2-8-benchmark-suite-and-thesis-validation` with the completed historical implementation artifact:

- `_bmad-output/initiative-memories/archive-v6/build-records/2-7-benchmark-suite-and-thesis-validation.md`

The 2026-05-17 readiness backlog correction inserted Evidence Packet contract mapping as Story 2.7 and renumbered Benchmark Suite and Thesis Validation to Story 2.8. The original implementation artifact remains at the historical `2-7` path for traceability.

## Story

As a developer,
I want to run automated benchmark comparisons of hybrid vs single-axis search results,
So that I can validate the three-axis thesis with reproducible, scored evidence.

## Acceptance Criteria

1. A deterministic synthetic benchmark dataset exists with known relationships and controlled vocabulary.
2. Benchmark queries compare hybrid search against syntactic, semantic, and graph-only axes.
3. NDCG@10 scores are reproducible for repeated runs against the same dataset.
4. Output reports hybrid and single-axis scores, win rate, and whether the hybrid threshold is met.
5. The benchmark suite runs in CI and emits machine-readable results.

## Completion Evidence

- Historical artifact: `_bmad-output/initiative-memories/archive-v6/build-records/2-7-benchmark-suite-and-thesis-validation.md`
- Planning correction: `_bmad-output/initiative-memories/sprint-change-proposal-2026-05-17-readiness-backlog-structure.md`
- Readiness validation: `_bmad-output/initiative-memories/implementation-readiness-report-2026-05-19.md` records Story 2.8 as covered.
- Current sprint status marks this Story 2.8 key `done`.

## Change Log

- 2026-05-20: Added reconciliation artifact so status-artifact consistency recognizes the completed Story 2.8 alias.

## Original planning acceptance criteria

**Given** a synthetic benchmark dataset with known relationships and controlled vocabulary (D11)
**When** the dataset is loaded
**Then** it contains sufficient memory units with defined ground truth results for each benchmark query
**And** relationships (causal edges, correlations, references) are pre-defined for graph axis testing

**Given** 5-10 benchmark queries that require all three axes
**When** each query is executed in hybrid mode and in each single-axis mode
**Then** results are scored by NDCG@10 (Normalized Discounted Cumulative Gain at rank 10) against ground truth

**Given** the benchmark suite is run twice against the same dataset
**When** NDCG@10 scores are computed
**Then** identical scores are produced (NFR26: reproducible)

**Given** benchmark results for hybrid vs single-axis
**When** the comparison is evaluated
**Then** the output clearly shows: hybrid NDCG@10 score, each single-axis NDCG@10 score, and whether hybrid outperforms on each query (FR25)
**And** the 80% threshold (hybrid outperforms single-axis on 80%+ of benchmarks) is evaluated and reported

**Given** the benchmark suite
**When** it runs in CI
**Then** it completes within a reasonable time and produces a machine-readable results file
**And** results include per-query breakdown suitable for analysis

---
