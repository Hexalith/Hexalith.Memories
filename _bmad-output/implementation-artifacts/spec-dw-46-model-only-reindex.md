---
title: 'Restore same-provider model-only reindex coverage for DW-46'
type: 'chore'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Restore regression coverage for an embedding configuration change that alters only the model. Exercise the actor's existing decision for a validated replacement: report only `model` when force is absent and require reindex when force is present. Use hypothetical model names at the decision boundary without adding support for another provider model or changing production validation, persistence, or first-write behavior.

</frozen-after-approval>

## Implementation Notes

- `TenantConfigurationActor.SetEmbeddingConfigAsync` still validates both configurations, handles the first write separately, and persists the mapped replacement. The extracted `ResolveReplacement` is the production policy for existing configuration only. It rejects a breaking change without force and retains the sticky reindex flag.
- `TenantConfigurationActorTests` passes the production policy two configurations differing only in `Model`. The unforced test requires the affected fields to be exactly `model`. The forced test requires exactly the proposed configuration with the actor-owned reindex flag set. The hypothetical model is never registered and does not go through the first-write fallback. Existing state-manager tests still cover refusal and flagged persistence for a real provider switch.
- Verification ran under `run-with-temp`. `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 -v:minimal --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true` passed with zero warnings and errors. `DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.TenantConfigurationActorTests" -class "*.EmbeddingProviderDefaultsTests"` passed 247 tests with zero failures and skips.
- Review superseded the policy-only candidate above with direct actor tests. The production actor constructor still wires the registered model validator and the migration path calls that validator directly. A fixture-local validator admits one alternate Google model with the same dimensions, then uses production validation for all other fields. It affects neither the production model catalog nor other tests.
- The tests exercise model-only changes in both directions through the actor's entry point. They verify the unforced refusal names only `model` and makes no state write, while force persists the actual replacement with the reindex flag set. The production constructor still rejects the alternate model even with force. A casing-only change under either force setting preserves the existing flag.
- After review, the same Debug source-reference build and the same two xUnit class filters ran in a `run-with-temp` checkout of `3d032e4ad959344261c1dd77e69f59c01ba4e882` with only the reviewed actor and test files overlaid. The build again reported zero warnings and errors. All 252 tests passed with no failures or skips. File-scope and tenant-isolation evidence checks both passed for `spec-dw-46-model-only-reindex` on the four owned paths.
- Remediation runtime checklist: not applicable — no workflow or activity dispatch, cleanup, deduplication, deletion, or migration behavior changes.

## Cross-Tenant Negative Evidence

**Not triggered:** The actor-file glob matches, but the change only injects the ordinary configuration validation policy for isolated tests. The production policy, actor identity, tenant scope, authorization, read and write keys, and migration authority are unchanged.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-46-model-only-reindex.md`
- `src/Hexalith.Memories.Server/Actors/TenantConfigurationActor.cs`
- `tests/Hexalith.Memories.Server.Tests/Actors/TenantConfigurationActorTests.cs`

## Review Triage Log

- Medium, patched. The first candidate covered the decision helper only. The final tests exercise the actor with a fixture-local alternate model, asserting no unforced write and a forced persisted reindex flag.
- Medium, patched. A normal production-constructor test now proves force does not bypass unsupported-model validation.
- Medium, patched. The nonbreaking casing-only test checks both force settings so acknowledgement alone cannot cause a reindex.
