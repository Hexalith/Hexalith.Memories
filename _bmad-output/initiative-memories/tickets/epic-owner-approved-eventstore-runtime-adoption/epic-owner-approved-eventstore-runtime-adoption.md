---
type: "epic"
title: "Owner-Approved EventStore Runtime Adoption"
parent: "initiative-memories"
status: "in-progress"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Owner-Approved EventStore Runtime Adoption

## Description

Memories source and package modes converge on the exact EventStore runtime identity authorized by EventStore Story 1.20 while preserving the existing zero-code DAPR ingestion contract.

## Outcome

Memories source and package modes converge on the exact EventStore runtime identity authorized by EventStore Story 1.20 while preserving the existing zero-code DAPR ingestion contract.

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Memories source and package modes converge on the exact EventStore runtime identity authorized by EventStore Story 1.20 while preserving the existing zero-code DAPR ingestion contract.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 28)

## Original scope and routing notes

Memories source and package modes converge on the exact EventStore runtime identity authorized by
EventStore Story 1.20 while preserving the existing zero-code DAPR ingestion contract.

**Lifecycle label:** Operational Readiness / EventStore Dependency Adoption.

**Activation state (2026-08-02):** EventStore Story 1.20 durably records
`final_decision: available`, `authorize_consumer_migration: true`, a 40-hex `tested_runtime_sha`, named
owner approval, and the approved package version and SHA-256 inventory. The external gate is satisfied;
Epic 28 and Story 28.1 remain backlog and Story 28.1 has no implementation file pending explicit
selection. A current tag, repository HEAD, or unapproved package version remains insufficient for
implementation.

**Correction (2026-08-31, approved sprint change proposal
[sprint-change-proposal-2026-08-31-story-28-1-eventstore-identity-toolchain-mismatch.md](../../sprint-change-proposal-2026-08-31-story-28-1-eventstore-identity-toolchain-mismatch.md)):**
Story 1.20's proof packet seals package hashes under .NET SDK `10.0.302`; Memories mandates SDK
`10.0.400` (`global.json`). Rebuilding the approved source SHA under Memories' mandated SDK is not
byte-identical to the sealed hash — a toolchain-generation artifact, not an authorization gap.
Package-identity adoption is satisfied by packaging the approved source SHA under Memories' current
mandated SDK via an isolated local feed, pinned to the rebuild's own hash, rather than the original
SDK-10.0.302 hash. The source-SHA anchor (`fa2d1c9910f8976553adb33dcdb1c9ff2ea75594`) remains the
binding authorization; "latest tag/HEAD/unapproved version" remains insufficient exactly as before.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-owner-approved-eventstore-runtime-adoption/epic-owner-approved-eventstore-runtime-adoption-retrospective.md`
