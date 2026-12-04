---
type: "epic"
title: "EventStore Integration & Zero-Code Memory"
parent: "initiative-memories"
status: "done"
covers: ["R59", "R60", "R61", "R62"]
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# EventStore Integration & Zero-Code Memory

## Description

Any event-sourced system publishing to DAPR pub/sub topics gets automatic memory integration — events auto-discovered, dual embeddings generated (raw payload + natural language description), and CausationId/CorrelationId metadata automatically indexed as graph edges without developer mapping code. This is the Phase 1.5 platform innovation — validating the "zero-code" promise.

## Outcome

Any event-sourced system publishing to DAPR pub/sub topics gets automatic memory integration — events auto-discovered, dual embeddings generated (raw payload + natural language description), and CausationId/CorrelationId metadata automatically indexed as graph edges without developer mapping code. This is the Phase 1.5 platform innovation — validating the "zero-code" promise.

## Requirements

- R1 (parent R59): System can auto-discover event types published to DAPR pub/sub topics. **Phase:** 1.5. Happy path is conventions + subscription; schema evolution requires handler registration.
- R2 (parent R60): System can generate dual embeddings for events (raw payload + natural language description). **Phase:** 1.5
- R3 (parent R61): System can automatically index CausationId/CorrelationId metadata as graph edges without developer mapping code on the EventStore happy path. **Phase:** 1.5
- R4 (parent R62): Developer can list registered event handlers and detect handler registration mismatches. **Phase:** 1.5

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Any event-sourced system publishing to DAPR pub/sub topics gets automatic memory integration — events auto-discovered, dual embeddings generated (raw payload + natural language description), and CausationId/CorrelationId metadata automatically indexed as graph edges without developer mapping code. This is the Phase 1.5 platform innovation — validating the "zero-code" promise.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 9)

## Original scope and routing notes

Any event-sourced system publishing to DAPR pub/sub topics gets automatic memory integration — events auto-discovered, dual embeddings generated (raw payload + natural language description), and CausationId/CorrelationId metadata automatically indexed as graph edges without developer mapping code. This is the Phase 1.5 platform innovation — validating the "zero-code" promise.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-eventstore-integration-and-zero-code-memory/epic-eventstore-integration-and-zero-code-memory-retrospective.md`
