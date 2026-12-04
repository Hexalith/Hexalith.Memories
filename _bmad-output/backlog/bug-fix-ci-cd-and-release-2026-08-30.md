---
type: "bug"
title: "Restore green CI and publish a patch release"
sources: ["_bmad-output/initiative-memories/archive-v6/standalone-records/spec-fix-ci-cd-and-release-2026-08-30.md"]
---

# Restore green CI and publish a patch release

## Description

**Problem:** CI run `33304096613` fails before unit execution because PowerShell expands Coverlet filter wildcards into repository directory names. Release run `33304096576` then fails because the newly added `tests/Directory.Packages.props` is mistaken for the repository root by `InstrumentationInventoryTests`; this blocks semantic-release and leaves `main` without a release for the repair.

**Approach:** Preserve native test-runner arguments through an exact process argument list, identify the repository with its solution marker, prove all local gates, then merge the validated fix and let the existing semantic-release workflow publish and verify the patch release.

## Requirements

**Commands:**
- `python3 -m unittest discover -s tests/tooling/coverage_gate -p '*_test.py'` -- expected: 35 tests pass.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1 -p:NuGetAudit=false` plus direct execution of `InstrumentationInventoryTests` -- expected: clean build and 3/3 pass.
- `pwsh -NoLogo -NoProfile -File ./tools/test-release.ps1 -Configuration Release` -- expected: every non-Docker release project passes.
- GitHub PR/main checks and semantic-release/nightly evidence -- expected: all conclusions `success` and one consistent patch release.

**Actual results:**
- Coverage-runner fixtures: 35/35 passed after CRLF normalization, including exact child exit-code and stdout/stderr forwarding.
- Focused telemetry inventory: 3/3 passed from the Release output directory, including decoy-document and missing-marker/document cases; focused project build completed with zero warnings and errors.
- `Hexalith.Memories.slnx` Release build: succeeded with zero warnings and errors.
- Non-Docker release suite after review patches: 4,857 tests completed: 4,856 passed and the explicitly conditional `SubmoduleGuardTests` case skipped because its submodule precondition was not met; the CLI workflow-contract project passed 498/498. An earlier broad run exposed a parallel static-options race in `AddMemoriesServerServices_WithHostEmbeddingProvidersConfig_SeedsCurrentOptionsAndOllama`; the method passed in isolation and both subsequent complete suites passed. That unrelated flake is recorded in the deferred-work ledger.
- Current-main Nightly run `33327358809`: benchmark passed, but the fast lane failed two OpenBao/access-telemetry readiness cases and the slow lane failed five ingestion/restart/performance cases. This is outside the approved runner/root-resolution repair and blocks the Nightly acceptance criterion pending scope direction.
