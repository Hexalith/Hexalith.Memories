---
type: "bug"
title: "Redis ingest endpoint race and cancellation hardening"
sources: ["_bmad-output/initiative-memories/archive-v6/standalone-records/spec-redis-ingest-race-and-cancellation.md"]
---

# Redis ingest endpoint race and cancellation hardening

## Description

**Problem:** DW-722 leaves the REST duplicate-in-flight branch unprotected, so it could return the losing candidate or schedule twice. DW-723 exposes cancellation parameters that do not stop Redis waits, and the REST endpoint does not pass request cancellation into the reservation call.

**Approach:** Add deterministic endpoint coverage for winner forwarding and no scheduling, propagate request cancellation to the reservation, and make every reservation Redis await cancellable. If cancellation wins a race with `SET NX`, observe the still-running command and atomically remove only a late reservation still owned by that candidate.

## Requirements

**Commands:**
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1` -- expected: zero errors and warnings.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Ingestion.IngestDedupReservationTests -class Hexalith.Memories.Server.Tests.Endpoints.IngestionEndpointE2ETests -class Hexalith.Memories.Server.Tests.Authentication.ServerEndpointAuthorizationTests -parallel none -noLogo` -- expected: all focused cancellation, endpoint, and tenant-denial tests pass with none skipped.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Release -m:1` -- expected: zero errors and warnings.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.IntegrationTests/bin/Release/net10.0/Hexalith.Memories.IntegrationTests.dll -class Hexalith.Memories.IntegrationTests.Ingestion.IngestDedupReservationIntegrationTests -parallel none -noLogo` -- expected: existing Docker-backed race and release-scope proofs pass with none skipped.
- `dotnet build Hexalith.Memories.slnx --configuration Release -m:1` -- expected: full solution build succeeds.
