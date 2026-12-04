---
type: "epic"
title: "OpenBao Secrets Platform and Runtime Secret-Store Migration"
parent: "initiative-memories"
status: "done"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# OpenBao Secrets Platform and Runtime Secret-Store Migration

## Description

The deployed OpenBao `hexalith-keys` platform and the runtime Dapr `secretstore` migration from Kubernetes Secrets to `hashicorp.vault` are owned, hardened, documented, and security-reviewed as an independently deployable operations platform.

## Outcome

The deployed OpenBao `hexalith-keys` platform and the runtime Dapr `secretstore` migration from Kubernetes Secrets to `hashicorp.vault` are owned, hardened, documented, and security-reviewed as an independently deployable operations platform.

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

The deployed OpenBao `hexalith-keys` platform and the runtime Dapr `secretstore` migration from Kubernetes Secrets to `hashicorp.vault` are owned, hardened, documented, and security-reviewed as an independently deployable operations platform.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 31)

## Original scope and routing notes

The deployed OpenBao `hexalith-keys` platform and the runtime Dapr `secretstore` migration from Kubernetes Secrets to `hashicorp.vault` are owned, hardened, documented, and security-reviewed as an independently deployable operations platform.

**Lifecycle label:** Operational Readiness / Secret Management Platform.

**Driven by:** Sprint Change Proposal 2026-07-26, executing DW 27.3-CR6 (split approved by the Administrator on 2026-07-21 during Story 27.3 code review).

**Scope boundary:** Epic 29 owns the Aspire/AppHost-local OpenBao topology and provider-neutral composition. Epic 31 owns the deployed-cluster platform and the runtime secret-store migration. Neither epic's stories may be closed on the other's evidence.

**Scope origin:** The platform is already deployed and operational — the 2026-07-20 live probe resolved the access-telemetry store through it. This epic formalizes ownership, hardening, and documentation of a running platform; it does not stand one up.

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-openbao-secrets-platform-and-runtime-secret-store-migration/epic-openbao-secrets-platform-and-runtime-secret-store-migration-retrospective.md`
