---
title: 'Preserve embedding migration state during abort and rollback for DW-402'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Preserve the recoverable migration phase through operator abort and rollback. Restore the previous active aliases and tenant embedding configuration before removing staging. When cleanup encounters a replacement lease, corrupt marker destination, or late failure, retain enough authoritative state for a safe retry and preserve other tenants’ state.

</frozen-after-approval>

## Implementation Notes

The remediation runtime checklist applies to owner-checked cleanup and migration marker preservation. The existing operator entry, Redis marker store, and tenant configuration actor govern the behavior. Verify persisted aliases, configuration, staging, markers, and leases with adversarial coverage in the existing migration test lanes.

- Resume preserves the retained cutover phase and admits only the latest target generation for recovery. Recovery records its command and attempt in both hashes. A fresh migration or historical resume cannot replace an unfinished cutover. Repeating a completed command observes its existing result without changing a later configuration edit.
- Cutover records the actual previous physical Redis index pair. Recovery validates both names and dimensions against the retained tenant configuration. A legacy record with multiple possible previous generations refuses automated restoration.
- The Redis lease and both marker snapshots guard alias updates, staging index creation and deletion, staging hash writes, cleanup batches, and final lease release. A partially completed cleanup remains recoverable through the recorded command. Semantic persistence checks the observed marker's presence, phase and generation in the write script.
- The migration-only actor operation verifies tenant, target, generation, lease and recovery attempt before saving. Dapr serializes this operation with ordinary tenant configuration operations. Recovery retries for the retained generation converge on the same recorded configuration. Staging cleanup starts after its saved acknowledgement and both restored aliases are verified. Ordinary writes refuse during the pending recovery phase.
- An operator reruns the same command for the same target after a late failure. The default CLI creates a new owner ID, so a failed predecessor's unexpired lease can delay the retry. Recovery does not guess legacy alias provenance or allow an opposite command to replay an already closed generation.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-scoped Redis migration marker hashes and leases, prior and staged vector indexes, staged keys, and semantic publication authority.

**Tests:** `EmbeddingVectorMigrationRedisIntegrationTests.OperatorAbort_LateFailureRetainsRecoveryAndStagingUntilSafeRetry` and `EmbeddingVectorMigrationRedisIntegrationTests.SemanticPublication_RefusesStaleMarkerAbsenceOrGeneration`.

**Command:** `dotnet exec "$ArtifactsPath/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class '*EmbeddingVectorMigrationRedisIntegrationTests'`

**Result:** All 24 Redis cases passed. The late-failure fixture compares the control tenant's two marker hashes, lease expiry, staging canary and both alias dimensions before and after each refusal and retry. The write-authority controls verify a stale snapshot cannot persist vector bytes, with a matching-generation write as a positive control.


## Verification

Both Debug source-reference builds passed with zero warnings and errors. The isolated Redis Stack suite passed 24 cases, the real Dapr actor suite passed four, and the focused Server suite passed 146. No selected tests failed or skipped. The Redis failure controls include a scan failure after both `FT.DROPINDEX` operations, a rejected actor save, replacement ownership and non-hash values in either marker destination. The live actor verifies exact config restoration, previous-generation aliases, refusal of stale clients and ambiguous legacy provenance, and preservation of later config edits on a repeat or opposite command.

The focused checks ran under `run-with-temp`. The repository markers and directories used by Aspire were linked under `$TMPDIR` and `$TMPDIR/isolated`. The checks used `ArtifactsPath=$TMPDIR/isolated/artifacts`, `UseHexalithProjectReferences=true`, `MinVerVersionOverride=1.0.0`, and `DiffEngine_Disabled=true`.

```bash
dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -c Debug --artifacts-path "$ArtifactsPath" -m:1 -v:q
dotnet exec "$ArtifactsPath/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class '*EmbeddingVectorMigrationRedisIntegrationTests'
dotnet exec "$ArtifactsPath/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -class '*EmbeddingMigrationActorRecoveryIntegrationTests'
dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug --artifacts-path "$ArtifactsPath" -m:1 -v:q
dotnet exec "$ArtifactsPath/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" \
  -class '*.RedisEmbeddingMigrationStoreTests' -class '*.EmbeddingVectorMigrationServiceTests' \
  -class '*.TenantConfigurationActorTests' -class '*.EmbeddingMigrationMarkerReaderTests' \
  -class '*.IndexSemanticActivityTests' -class '*.IndexSemanticChunksActivityTests' \
  -class '*.IndexNaturalLanguageSemanticActivityTests' -class '*.RestoreReindexUnitActivityTests'
git diff --check
```

## Review Triage Log

- High, patched. Pre-cutover rollback preserves the prior aliases. The real actor test keeps the previous staging generation active.
- Medium, patched. Recovery validates the retained configuration before moving either alias.
- Medium, patched. Recovery verifies physical index identity and dimensions. Ambiguous legacy provenance refuses restoration.
- High, patched. Recovery refuses a newer active generation. Fresh starts and historical resumes also preserve an unfinished cutover.
- High, patched. A verified terminal command is idempotent. The opposite command refuses and preserves later actor edits.
- High, patched. The recovery marker retains the command, and retry requires that command to finish its cleanup.
- False for the supported owner protocol. The actor renews the lease before its save. A recoverer waits for the serialized tenant actor turn and retries the same retained configuration. The durable recovery phase prevents a different migration from taking over during the turn.
- High, patched. Semantic publication compares marker presence, phase, and generation atomically with the write.
- Low, patched. The runbook explains the fresh CLI owner and the wait for the prior lease. The live fixture verifies refusal with a replacement lease and preservation of an unfinished cutover after the lease is absent.
- Medium, patched. The live Redis fixture interrupts cleanup after both index drops and verifies staging keys, marker, and lease through a safe retry.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-402-migration-cleanup-recovery.md`
- `docs/operations/embedding-providers.md`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexNaturalLanguageSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Indexing/IndexSemanticChunksActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Restore/RestoreReindexUnitActivity.cs`
- `src/Hexalith.Memories.Server/Actors/IEmbeddingMigrationConfigurationActor.cs`
- `src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs`
- `src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.cs`
- `src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationConfigurationChange.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationLease.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationWriteAuthority.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationWriteBlockedException.cs`
- `src/Hexalith.Memories.Server/Migration/EmbeddingVectorMigrationService.cs`
- `src/Hexalith.Memories.Server/Migration/IEmbeddingMigrationStore.cs`
- `src/Hexalith.Memories.Server/Migration/MigrationMarkerStatus.cs`
- `src/Hexalith.Memories.Server/Migration/OwnedEmbeddingMigrationMarker.cs`
- `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.Recovery.cs`
- `src/Hexalith.Memories.Server/Migration/RedisEmbeddingMigrationStore.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Migration/EmbeddingMigrationActorRecoveryIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Migration/EmbeddingVectorMigrationRedisIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Infrastructure/AtomicPublicationWriteFixture.cs`
- `tests/Hexalith.Memories.Server.Tests/Migration/RedisEmbeddingMigrationStoreTests.cs`
