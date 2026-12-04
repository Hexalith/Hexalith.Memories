---
type: "epic"
title: "Three-Axis Search, Fusion & Benchmark Validation"
parent: "initiative-memories"
status: "done"
covers: ["R14", "R15", "R16", "R17", "R18", "R19", "R22", "R24", "R25", "R63"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Three-Axis Search, Fusion & Benchmark Validation

## Description

Developer can search memory units across syntactic, semantic, and graph axes independently and as a fused hybrid query, with explainable per-axis score breakdowns and paginated results. Benchmark suite validates the three-axis thesis with automated NDCG@10 scoring against a synthetic dataset with known ground truth. This is the Gate 1 critical path — if hybrid doesn't outperform single-axis on 80%+ of benchmarks, the product direction must be re-evaluated.

## Outcome

Developer can search memory units across syntactic, semantic, and graph axes independently and as a fused hybrid query, with explainable per-axis score breakdowns and paginated results. Benchmark suite validates the three-axis thesis with automated NDCG@10 scoring against a synthetic dataset with known ground truth. This is the Gate 1 critical path — if hybrid doesn't outperform single-axis on 80%+ of benchmarks, the product direction must be re-evaluated.

## Requirements

- R1 (parent R14): Developer can search memory units by syntactic matching within a tenant
- R2 (parent R15): Developer can search memory units by semantic similarity within a tenant
- R3 (parent R16): Developer can search memory units by graph traversal within a tenant
- R4 (parent R17): Developer can search memory units by hybrid fusion combining all available axes; when no graph start node is supplied, the graph axis is auto-seeded from the top syntactic and semantic candidates (Measurable Outcomes › Graph seeding). For tenant-wide search, seeds and traversal are partitioned by each result's authoritative case and never cross case boundaries. Hybrid never silently degrades to two axes on a populated graph. **Status:** partial (auto-seeding and tenant-wide case merge not implemented)
- R5 (parent R18): Developer can control which axes are included in a search query
- R6 (parent R19): Developers can inspect the score semantics of a native single-axis result or the unweighted normalized rank contributions and composite weights of a hybrid result (NFR24).
- R7 (parent R22): Developer can paginate search results
- R8 (parent R24): System returns the origin identifier (file path, URL, or event ID) and origin type for each search result
- R9 (parent R25): Developer can run automated benchmark comparisons of hybrid vs the BM25+semantic control (with single-axis diagnostics) and get per-topic NDCG@10 output in the thesis-gate protocol's terms. **Status:** partial (two-axis control not implemented)
- R10 (parent R63): A hybrid result exposes relevance confidence in 0.0–1.0 and unweighted normalized per-axis rank contributions. Native single-axis results identify their own score measure (FR19/NFR24).

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Developer can search memory units across syntactic, semantic, and graph axes independently and as a fused hybrid query, with explainable per-axis score breakdowns and paginated results. Benchmark suite validates the three-axis thesis with automated NDCG@10 scoring against a synthetic dataset with known ground truth. This is the Gate 1 critical path — if hybrid doesn't outperform single-axis on 80%+ of benchmarks, the product direction must be re-evaluated.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 2)

## Original scope and routing notes

Developer can search memory units across syntactic, semantic, and graph axes independently and as a fused hybrid query, with explainable per-axis score breakdowns and paginated results. Benchmark suite validates the three-axis thesis with automated NDCG@10 scoring against a synthetic dataset with known ground truth. This is the Gate 1 critical path — if hybrid doesn't outperform single-axis on 80%+ of benchmarks, the product direction must be re-evaluated.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-three-axis-search-fusion-and-benchmark-validation/epic-three-axis-search-fusion-and-benchmark-validation-retrospective.md`
