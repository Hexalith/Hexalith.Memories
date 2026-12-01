---
title: 'Refuse corrupt fresh start and heartbeat marker writes for DW-402'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

The fresh start and heartbeat writer can change the tenant lease and update
one migration marker when Redis refuses the other marker. Keep both marker
destinations and the lease consistent.

Given either marker destination holds a non-hash value, when a fresh migration
starts or its owner sends a heartbeat, then Redis preserves both destinations
and the existing lease. Given a valid owner, target, and generation, when
either operation succeeds, then both hashes and the lease reflect that
operation. Refused operations preserve unrelated tenant state.

</frozen-after-approval>

## Implementation Notes

- Fresh start watches the owner lock and checks that both marker destinations
  are hashes or missing keys. Its transaction sets the lease and writes both
  marker hashes.
- Heartbeat validates each persisted target tuple using the existing provider,
  model, and integer dimensions rules. It watches the original Redis field
  values, both marker owners and generations, and the tenant lock. A lease
  renewal and both marker updates then commit together. The transaction
  helper observes all command tasks and checks the lease operation's result.
- The remediation runtime checklist applies to owner-checked writes and
  migration marker preservation. Live Redis Stack tests cover refusals at
  either destination, successful initialization and renewal, a stale
  generation in either marker, a wrong supplied or stored dimension, and
  unrelated tenant preservation.
- The Redis Stack fixture passed 17 tests, including ten new cases. The Server
  migration store and service classes passed 53 tests. Both source-reference
  builds completed with zero warnings and errors. Neither runner skipped a
  test.

```bash
run-with-temp bash -c '
  set -e
  dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --artifacts-path "$TMPDIR/dotnet" -m:1 -p:UseHexalithProjectReferences=true
  dotnet "$TMPDIR/dotnet/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class Hexalith.Memories.IntegrationTests.Migration.EmbeddingVectorMigrationRedisIntegrationTests
  dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug --artifacts-path "$TMPDIR/dotnet" -m:1 -p:UseHexalithProjectReferences=true
  dotnet "$TMPDIR/dotnet/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.RedisEmbeddingMigrationStoreTests" -class "*.EmbeddingVectorMigrationServiceTests"
'
```

## Cross-Tenant Negative Evidence

**Surfaces** Tenant-scoped Redis migration marker hashes and leases.

**Test** `HeartbeatWithCorruptDestination_PreservesBothKeysLeaseAndOtherTenant`.

**Command and result** The Redis Stack command above passed both corruption
variants. The checks refused a foreign tenant request and preserved both
of that tenant's marker hashes, its owner, and its exact lease expiration.
For the selected tenant, the surviving hash, corrupt value, and lease
remained intact.

## Review Triage Log

- Medium, deferred. Operator abort can stamp the cutover phase as resumed before it checks whether to roll back. Alias and marker writes, actor configuration, staging cleanup, and lease release also need a verified ordering under late failure. Review restored the baseline abort and rollback implementations. The follow-up in the deferred register owns those runtime paths.
- Medium, patched. Heartbeat checks the full persisted target in both hashes and guards those exact fields through the Redis transaction. A request using the same provider and model with wrong dimensions now refuses.
- Medium, patched. The live test independently changes one marker generation or target at a time with a matching lease and unchanged opposing marker. Each refusal preserves the exact lease expiry and both retained values.
