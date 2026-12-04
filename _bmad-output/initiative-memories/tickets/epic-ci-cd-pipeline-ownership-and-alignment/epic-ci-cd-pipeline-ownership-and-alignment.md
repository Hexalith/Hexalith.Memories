---
type: "epic"
title: "CI/CD Pipeline Ownership and Alignment"
parent: "initiative-memories"
status: "in-progress"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# CI/CD Pipeline Ownership and Alignment

## Description

Release maintainers can publish and recover one complete, identity-bound Memories release set without silent partial success. Reusable Hexalith.Builds workflows own standard CI and release preparation; Memories retains named module-specific verification, caller-owned OIDC Trusted Publishing, publication hooks, deployment assets, and recovery. Compatible EventStore companion-lane and Tenants coverage/consumer-validation patterns guide alignment without weakening existing gates.

## Outcome

Release maintainers can publish and recover one complete, identity-bound Memories release set without silent partial success. Reusable Hexalith.Builds workflows own standard CI and release preparation; Memories retains named module-specific verification, caller-owned OIDC Trusted Publishing, publication hooks, deployment assets, and recovery. Compatible EventStore companion-lane and Tenants coverage/consumer-validation patterns guide alignment without weakening existing gates.

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

Release maintainers can publish and recover one complete, identity-bound Memories release set without silent partial success. Reusable Hexalith.Builds workflows own standard CI and release preparation; Memories retains named module-specific verification, caller-owned OIDC Trusted Publishing, publication hooks, deployment assets, and recovery. Compatible EventStore companion-lane and Tenants coverage/consumer-validation patterns guide alignment without weakening existing gates.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 30)

## Original scope and routing notes

Release maintainers can publish and recover one complete, identity-bound Memories release set without silent partial success. Reusable Hexalith.Builds workflows own standard CI and release preparation; Memories retains named module-specific verification, caller-owned OIDC Trusted Publishing, publication hooks, deployment assets, and recovery. Compatible EventStore companion-lane and Tenants coverage/consumer-validation patterns guide alignment without weakening existing gates.

**Lifecycle label:** Operational Readiness / CI/CD Engineering.

**Bounded reconciliation approved 2026-10-31:** The Administrator selected shared CI first and authorized this adoption of EPIC-6 from the approved 2026-08-03 implementation-readiness remediation. This changes unfinished Epic 30 planning only, preserves the current ten-package/five-image release, and selects pinned `Github/prepare-domain-release` for later guarded release so the ordinary caller-owned production job retains NuGet OIDC Trusted Publishing. It passes no qualification, predecessor, review, activation, or publication gate and settles no unrelated readiness finding.

**Historical origin:** The 2026-07-26 ownership correction removed CI/CD artifacts from Story 27.3's single adapter-qualification slice. The 2026-07-27 DW 27.3-CR16 split separated dispatch, publication, recovery, and cutover after the earlier umbrella reproduced an eight-checkpoint anti-template. Historical proposals, evidence, and citations retain their original identities and must be interpreted through this alias map, never globally rewritten.

| Historical key | Current key | Outcome |
| --- | --- | --- |
| `30-2-shared-ci-core-and-module-specific-verification-lanes` | `30-1-shared-ci-core-and-module-specific-verification-lanes` | Shared CI |
| No predecessor | `30-2-pinned-builds-publication-and-recovery-qualification` | Pinned contract qualification |
| `30-1-guarded-release-dispatch-and-shared-caller-adoption` | `30-3-guarded-release-dispatch-and-shared-caller-adoption` | Guarded dispatch |
| `30-3-four-image-publication-contract` | `30-4-five-image-publication-contract` | Complete image publication |
| `30-4-partial-release-recovery` | `30-5-partial-release-recovery` | Partial recovery |
| `30-5-release-cutover-parity-and-rollback` | `30-6-release-cutover-parity-and-rollback` | Cutover and rollback |
| No predecessor | `30-7-epic-30-retro-blockers` | Retro blockers |
| No predecessor | `30-8-restore-orphaned-integration-tests` | Restore integration test selection (A3/item 93) |

**Current inventory:** `tools/release-packages.json` is authoritative and currently contains ten packages, including `Hexalith.Memories.EventStoreExtensions`. The five images are server, MCP compatibility host, access telemetry, access-telemetry clock, and domain service. Historical nine-package/four-image acceptance is superseded for active Epic 30 only; no member is dropped to reproduce it.

**Scope boundary:** Story 27.3 independently owns production rendering, verification, evidence tooling (`tools/render-production-deployment.ps1`, `tools/verify-production-deployment.ps1`, `tools/validate-production-deployment-evidence.ps1`) and `production-deployment-verification` under AC6/C2. Its four stable archives (`server.tar.gz`, `mcp.tar.gz`, `access-telemetry.tar.gz`, `access-telemetry-clock.tar.gz`) must remain compatible and come from one reviewed source SHA. Preserve the current additional `domain-service.tar.gz` too. Epic 30 owns future registry-publication hardening; its backlog or qualification status never gates that independent lane or supplies its evidence.

**Evidence rule:** Unless explicitly marked verified locally, checkpoint rows below name planned producers or artifacts, not achieved results. Every independently verifiable gate needs its own accountable owner, exact command or artifact, review state, and completion state. Story files refine those producers without merging gates or deriving completion from the umbrella.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-ci-cd-pipeline-ownership-and-alignment/epic-ci-cd-pipeline-ownership-and-alignment-retrospective.md`
