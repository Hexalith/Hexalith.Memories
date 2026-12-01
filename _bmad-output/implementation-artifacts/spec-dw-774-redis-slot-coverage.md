---
title: 'Report incomplete Redis slot coverage for DW-774'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Require tenant isolation cursor scans of a clustered Redis database to account for every expected primary shard. Use a fresh, supported, read-only slot-topology operation confined to the infrastructure boundary and keep the normal Redis connection policy intact.

Given a healthy Redis cluster, when tenant isolation scans keys, then every current primary is covered. Given a disconnected seed or completed failover that still has all slots reachable, then the scan can cover the current owners. Given unassigned slots, an unreachable expected primary, or an uncertain topology, then the verdict reports incomplete or unavailable coverage. Preserve standalone scanning and cancellation, and verify results on an isolated Redis cluster.

</frozen-after-approval>

## Implementation Notes


- ServiceDefaults reads fresh `CLUSTER NODES` responses through the supported typed
  `IServer.ClusterNodesAsync` API. Compilation uses the existing ServiceDefaults
  StackExchange.Redis 2.6.122 reference, and the Server runtime uses 3.4.35.
- The private connection uses the trusted Redis configuration and supplements its configured
  endpoints with live discovered peers. It has a five-second deadline and keeps Redis server ACL
  authorization in force. A canceled connect is observed and any late connection is disposed.
- Every slot must have a unique reachable primary. All advertised healthy primaries must report an
  agreed complete ownership map and healthy-primary membership with no migration markers. This includes
  a healthy zero-slot primary omitted by SDK discovery. The reader adds its advertised address to an
  expanded private connection when needed. The verifier scans slot owners that map to connected product
  endpoints. Unmapped owners, denied topology access and invalid diagnostic configuration yield
  incomplete or unavailable coverage.
- Each scan checks its map at cursor admission. Later Redis changes can overlap cursor iteration.
  Standalone checks use their original cursor selection. The existing public constructor remains
  available, and a clustered connection without the topology reader reports incomplete coverage.
- Remediation runtime checklist is inapplicable because the change reads topology and verifies
  isolation without mutating tenant or workflow state.
- Verified with a `run-with-temp` five-node Redis 7.4.12 loopback cluster and the
  in-repository reader compiled against Server's StackExchange.Redis 3.4.35. Redis binaries came
  from local image `redis@sha256:2e3eb11462c4e3759e6972678dd051d150ff54b1e60714b3c33b701260172a90`.
  Healthy topology with a zero-slot primary omitted from the supplied product endpoints returned
  three owners. An importing marker on either a slot owner or the omitted zero-slot primary,
  denied topology read on the zero-slot primary, failed owner, unassigned slot, denied
  `CLUSTER NODES` and invalid options each yielded incomplete coverage. A promoted replica
  replaced the missing owner while the original configured seed remained in the options.
  The ordinary client continued to reject the explicitly admin-gated command.
- A `run-with-temp` Release Server.Tests build with private `--artifacts-path` passed with zero
  warnings and errors. The resulting assembly passed all 112 cases under
  `-class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests`.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant isolation verifier and tenant-scoped Redis cursor scans.
**Tests:** `TenantIsolationVerifierTests.VerifyAsync_ClusterCoverageCannotBeConfirmed_RefusesBothCursorScanVerdicts`, `TenantIsolationVerifierTests.VerifyAsync_ForeignActiveMarker_ReturnsPossibleContaminationWithNamedKey`.
**Command:** `dotnet "$TMPDIR/dw774/bin/Hexalith.Memories.Server.Tests/release/Hexalith.Memories.Server.Tests.dll" -class Hexalith.Memories.Server.Tests.Tenants.TenantIsolationVerifierTests`.
**Result:** 112 passed, zero failed or skipped. The verifier rejects foreign markers and refuses both scan verdicts when topology is unavailable, an expected owner is disconnected, or an advertised owner cannot be mapped to the Redis connection. Incomplete cluster coverage starts no key scan.

## Review Triage Log

- Patched discovery to inspect healthy advertised zero-slot primaries and reran the healthy and importing cases.
- The recorded checks establish scan-admission topology. A Redis cursor can still overlap later topology changes.
- Direct construction without the topology reader fails closed for clusters. The Server registration supplies the reader and the existing constructor continues to support standalone scans.
- The verifier regressions use substituted topologies. The retained local cluster replay exercises the actual reader and the pinned client.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-774-redis-slot-coverage.md`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Tenants/RedisScanCoverageException.cs`
- `src/Hexalith.Memories.Server/Tenants/TenantIsolationVerifier.cs`
- `src/Hexalith.Memories.ServiceDefaults/RedisClusterTopologyReader.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIsolationVerifierTests.cs`
