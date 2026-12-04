---
type: "story"
title: "DW-18 real Redis ingest reservation race proof"
sources: ["_bmad-output/initiative-memories/archive-v6/standalone-records/spec-dw-18-redis-ingest-race-proof.md"]
---

# DW-18 real Redis ingest reservation race proof

## Description

**Problem:** Story 18.4 proves its atomic ingest reservation only with substitute-controlled sequential outcomes; it does not exercise the production `SET NX` implementation under a real two-thread Redis race. DW-18 therefore remains open before any production concurrency claim.

**Approach:** Add a Docker-backed integration-fast test that releases exactly two worker threads against the production `IngestDedupReservation`, proves one winner and one duplicate loser, and verifies the winning instance identifier and TTL persisted in real Redis. Bind the exact proof method into the existing integration-fast required-surface manifest.

## Requirements

**Commands:**
- `docker version && docker info` -- expected: Docker client and daemon are available.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Release -m:1` -- expected: zero errors and warnings-as-errors remain clean.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Release/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Ingestion.IngestDedupReservationIntegrationTests` -- expected: two passed, zero failed/skipped against a real container, covering the race plus bounded rendezvous-failure/key-scoped cleanup rows.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1 && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Activities.Ingestion.DedupKeyBuilderTests` -- expected: focused tenant/case negative evidence passes.
- `python3 -m unittest discover -s tests/tooling/integration_fast_coverage -p '*_test.py'` -- expected: required-surface parser and passed-outcome enforcement tests pass.
