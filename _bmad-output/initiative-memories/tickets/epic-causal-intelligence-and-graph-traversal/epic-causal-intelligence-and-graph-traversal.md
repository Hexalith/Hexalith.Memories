---
type: "epic"
title: "Causal Intelligence & Graph Traversal"
parent: "initiative-memories"
status: "done"
covers: ["R47", "R48", "R49", "R50", "R51", "R52"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Causal Intelligence & Graph Traversal

## Description

Developer can traverse causal chains from any starting node with configurable depth, filter by edge type, see gap markers for missing intermediate nodes, promote AI-inferred edge confidence, and view chronologically ordered causal chain nodes — the "why did this happen?" query interface over the graph edges created during ingestion (Epic 1).

## Outcome

Developer can traverse causal chains from any starting node with configurable depth, filter by edge type, see gap markers for missing intermediate nodes, promote AI-inferred edge confidence, and view chronologically ordered causal chain nodes — the "why did this happen?" query interface over the graph edges created during ingestion (Epic 1).

## Requirements

- R1 (parent R47): Developer can traverse the graph from a starting node with configurable depth, including causal chains where causal edges exist
- R2 (parent R48): Developer can filter graph traversal by edge type
- R3 (parent R49): When an intermediate node in a causal chain is not indexed, the traversal result includes a gap marker with the missing node identifier
- R4 (parent R50): System supports edge types: `caused_by`, `correlated_with`, `references`, `contains`, `annotates` — each with default confidence
- R5 (parent R51): Developer can promote AI-inferred edge confidence when verifying a relationship
- R6 (parent R52): System maintains chronological ordering and timestamps on causal chain nodes

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Developer can traverse causal chains from any starting node with configurable depth, filter by edge type, see gap markers for missing intermediate nodes, promote AI-inferred edge confidence, and view chronologically ordered causal chain nodes — the "why did this happen?" query interface over the graph edges created during ingestion (Epic 1).

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 4)

## Original scope and routing notes

Developer can traverse causal chains from any starting node with configurable depth, filter by edge type, see gap markers for missing intermediate nodes, promote AI-inferred edge confidence, and view chronologically ordered causal chain nodes — the "why did this happen?" query interface over the graph edges created during ingestion (Epic 1).

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-causal-intelligence-and-graph-traversal/epic-causal-intelligence-and-graph-traversal-retrospective.md`
