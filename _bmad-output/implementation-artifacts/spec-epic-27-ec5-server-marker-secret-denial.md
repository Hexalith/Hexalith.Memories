---
title: 'Remove the unused Production Server marker secret grant for Epic 27 EC5'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

The Production least-privilege pass removed the Kubernetes RBAC grant for the lifecycle marker secret from the Server Role. The Server Dapr configuration still explicitly allows the same marker in its inaccessible OpenBao lifecycle store. Remove that grant in the Production render and preserve a deny-by-default scope for the store.

Given the Production overlay, when Kustomize renders the Server role and Dapr configuration, then neither grants access to the marker and the lifecycle component remains unavailable to the Server app ID. The lifecycle sidecar keeps its own OpenBao allowlist. Verify this in the existing deployment-artifact checks.

</frozen-after-approval>

## Implementation Notes

- The originating Epic 27 review is historical evidence. The EC5 entry identifies the Server Role and Dapr secret scope. The completed Epic 31 least-privilege pass removed the Role grant and leaves the Dapr scope as the remaining change.
- The runtime checklist surfaces for workflow dispatch, state cleanup, and migration do not apply to this rendered secret grant.
- The Production JSON6902 patch verifies the store name, default deny, and exact single-marker allowlist before removing the allowlist. The render checks resolve the sidecar configuration through the Server Deployment's `dapr.io/config` annotation. Production keeps explicit deny and removes the allowlist. Qualification keeps explicit deny and allows only the marker. Existing assertions prove the Production Role has no marker grant, the Server app ID cannot load the lifecycle component, and the lifecycle sidecar retains its three permitted secret names.
- With `run-with-temp`, `kubectl kustomize "$TMPDIR/baseline/deploy/kubernetes/$profile"` and `kubectl kustomize "$TMPDIR/candidate/deploy/kubernetes/$profile"` rendered each of `base`, `overlays/qualification`, and `overlays/production`. Base and Qualification rendered byte-identically. Parsing both Production renders showed exactly one change, the removal of the Server allowlist. Separate mutations of the three guarded base fields made `kubectl kustomize "$TMPDIR/candidate/deploy/kubernetes/overlays/production"` exit 1 at each corresponding JSON6902 test.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/fixture/artifacts" -p:UseHexalithProjectReferences=true` passed with zero warnings and errors under `run-with-temp`.
- With the committed overlay in the disposable fixture, `DiffEngine_Disabled=true dotnet exec "$TMPDIR/fixture/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -method '*ProductionDeploymentArtifactsTests.ProductionOverlay_DisabledLifecycleIsInert'` failed at the new assertion because the Server allowlist was present. The same command failed at that assertion when the Production Server annotation was changed to `memories-access-telemetry-config`. Changing the Qualification Server annotation to `memories-access-telemetry-clock-config` and running the same command with `-method '*ProductionDeploymentArtifactsTests.QualificationOverlay_KeepsLifecycleScopesStorageAndRbac'` failed at the marker allowlist assertion. With the updated overlay and original annotations, the same assembly run with `-class '*ProductionDeploymentArtifactsTests'` passed 24 cases with zero failures and skips.
- `git diff --check -- deploy/kubernetes/overlays/production/kustomization.yaml tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs` passed. Verification used local renders.

## Review Triage Log

- Medium. The initial assertion read a named configuration. Both deployment checks now inspect the configuration selected by the Server annotation. Redirecting either annotation failed the corresponding check.
- Medium. A shared-base change could revoke a needed Qualification grant. The Qualification check now requires the existing marker allowlist under default deny, and the rendered Qualification output matched the baseline.
- Low. The initial inert test repeated the marker RBAC assertion. The exact Server Role test covers the marker exclusion.
