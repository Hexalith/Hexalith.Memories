---
type: "epic"
title: "Trust Scoped Hybrid Answers"
parent: "initiative-memories"
covers: ["R14", "R15", "R16", "R17", "R18", "R19", "R20", "R21", "R22", "R24", "R25", "R32", "R33", "R34", "R46", "R47", "R48", "R49", "R50", "R51", "R52", "R63", "R66"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Trust Scoped Hybrid Answers

## Description

The independently demonstrable slices below implement the approved user outcome. Current code claims were checked against the 2026-10-05 worktree before authoring. A successful unit test or story status supplies no G1 credit without the frozen corpus, named independent human labels, and rerunnable gate record.

## Outcome

The independently demonstrable slices below implement the approved user outcome. Current code claims were checked against the 2026-10-05 worktree before authoring. A successful unit test or story status supplies no G1 credit without the frozen corpus, named independent human labels, and rerunnable gate record.

## Requirements

- R1 (parent R14): Developer can search memory units by syntactic matching within a tenant
- R2 (parent R15): Developer can search memory units by semantic similarity within a tenant
- R3 (parent R16): Developer can search memory units by graph traversal within a tenant
- R4 (parent R17): Developer can search memory units by hybrid fusion combining all available axes; when no graph start node is supplied, the graph axis is auto-seeded from the top syntactic and semantic candidates (Measurable Outcomes › Graph seeding). For tenant-wide search, seeds and traversal are partitioned by each result's authoritative case and never cross case boundaries. Hybrid never silently degrades to two axes on a populated graph. **Status:** partial (auto-seeding and tenant-wide case merge not implemented)
- R5 (parent R18): Developer can control which axes are included in a search query
- R6 (parent R19): Developers can inspect the score semantics of a native single-axis result or the unweighted normalized rank contributions and composite weights of a hybrid result (NFR24).
- R7 (parent R20): Developer can filter search results by case
- R8 (parent R21): Developer can filter search results by metadata field values
- R9 (parent R22): Developer can paginate search results
- R10 (parent R24): System returns the origin identifier (file path, URL, or event ID) and origin type for each search result
- R11 (parent R25): Developer can run automated benchmark comparisons of hybrid vs the BM25+semantic control (with single-axis diagnostics) and get per-topic NDCG@10 output in the thesis-gate protocol's terms. **Status:** partial (two-axis control not implemented)
- R12 (parent R32): System enforces strict single-case ownership per memory unit — reassignment requires deletion and re-ingestion
- R13 (parent R33): System maintains case-scoped graph edges and paths between memory units within a case; cross-case edges and traversal remain forbidden through Phase 1.5
- R14 (parent R34): Developer can search across all cases within a tenant, returning independently ranked results with mandatory case attribution while every graph contribution remains case-local
- R15 (parent R46): System can index CausationId and CorrelationId carried by ingested content metadata as typed, directional graph edges
- R16 (parent R47): Developer can traverse the graph from a starting node with configurable depth, including causal chains where causal edges exist
- R17 (parent R48): Developer can filter graph traversal by edge type
- R18 (parent R49): When an intermediate node in a causal chain is not indexed, the traversal result includes a gap marker with the missing node identifier
- R19 (parent R50): System supports edge types: `caused_by`, `correlated_with`, `references`, `contains`, `annotates` — each with default confidence
- R20 (parent R51): Developer can promote AI-inferred edge confidence when verifying a relationship
- R21 (parent R52): System maintains chronological ordering and timestamps on causal chain nodes
- R22 (parent R63): A hybrid result exposes relevance confidence in 0.0–1.0 and unweighted normalized per-axis rank contributions. Native single-axis results identify their own score measure (FR19/NFR24).
- R23 (parent R66): When selected search axes degrade, the system returns a safe partial result if at least one selected axis can respond and fails only when none can. The Evidence Packet distinguishes unavailable, excluded, and available-with-no-hits axes and reports freshness impact plus recovery guidance; empty results distinguish true absence, empty/wrong scope, incomplete or delayed ingestion, filters, stale evidence, authorization refusal, and backend degradation. Unauthorized responses contain no restricted evidence, and no surface promotes an incomplete ingestion revision

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

The independently demonstrable slices below implement the approved user outcome. Current code claims were checked against the 2026-10-05 worktree before authoring. A successful unit test or story status supplies no G1 credit without the frozen corpus, named independent human labels, and rerunnable gate record.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 33)

## Original scope and routing notes

**Status:** approved epic; the stories below are backlog planning units and are not sprint-selected or gate-qualified. **Owner:** Administrator with implementation/test reviewers assigned per slice.

The independently demonstrable slices below implement the approved user outcome. Current code claims were checked against the 2026-10-05 worktree before authoring. A successful unit test or story status supplies no G1 credit without the frozen corpus, named independent human labels, and rerunnable gate record.
