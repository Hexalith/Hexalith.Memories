---
title: 'Expand live graph isolation proof for DW-655'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Extend the tenant-collision proof beyond the depth-one explicit File query. Exercise a deeper path, a second edge kind and origin, and a non-File source in the same Docker-backed authenticated graph fixture.

Given two tenants with colliding node and relationship identities, when each authenticated tenant traverses the deeper mixed path, then exact tenant-local data and relationship metadata are returned and forbidden routes disclose no foreign marker. Keep the existing baseline graph proof and ensure the new path would detect a foreign payload or misrouted graph.

</frozen-after-approval>

## Implementation Notes

- The existing depth-one proof and its published citation remain in place. The same Aspire fixture now seeds a separate two-hop path for each tenant. Both paths use the same memory-unit IDs and the same FalkorDB relationship IDs for explicit `CausedBy` and inferred `References`, ending at a URL-sourced memory unit.
- The new test compares exact content snippets, source URIs, source types, hop distances, and incident edge metadata in each authenticated direction. Swapping the entire traversal or just the deeper node for the other tenant's payload must fail the equality checks.
- The source-reference Debug build ran under `run-with-temp` with `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj --configuration Debug --artifacts-path "$TMPDIR/workspace/dotnet" --disable-build-servers -m:1 /nr:false -p:UseHexalithProjectReferences=true`. The workspace linked the repository's solution, deployment files, and source directories, so the AppHost's repository locator could resolve its project and configuration paths. The build finished with zero warnings and errors.

## Cross-Tenant Negative Evidence

**Surfaces:** Authenticated graph traversal, tenant graph selection, and node and relationship payload projection.

**Tests:** `TenantIsolationIntegrationTests.VerifyTenant_MixedGraphPaths_TwoHopPayloadsStayTenantLocal` and `TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes`.

**Command:** `ArtifactsPath="$TMPDIR/workspace/dotnet" UseHexalithProjectReferences=true DiffEngine_Disabled=true dotnet exec "$TMPDIR/workspace/dotnet/bin/Hexalith.Memories.IntegrationTests/debug/Hexalith.Memories.IntegrationTests.dll" -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_MixedGraphPaths_TwoHopPayloadsStayTenantLocal -method Hexalith.Memories.IntegrationTests.Tenants.TenantIsolationIntegrationTests.VerifyTenant_IdenticalGraphStructures_ZeroCrossTenantNodes`

**Result:** Both tests passed on the Docker-backed Aspire fixture. The expanded proof observed `403 TENANT_FORBIDDEN` in both foreign route directions, absent foreign markers, and fixture tenant cleanup. Both negative control swaps failed the expected payload assertions.

