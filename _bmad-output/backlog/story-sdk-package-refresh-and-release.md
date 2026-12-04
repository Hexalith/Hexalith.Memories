---
type: "story"
title: "Refresh the Memories SDK and dependencies and qualify a release"
sources: ["_bmad-output/initiative-memories/archive-v6/standalone-records/spec-sdk-package-refresh-and-release.md"]
---

# Refresh the Memories SDK and dependencies and qualify a release

## Description

**Problem:** Memories has pending review documents, outdated root submodule pointers and an older SDK/package cohort. The latest push CI has a failing browser lane, preventing an exact-source release.

**Approach:** Preserve pending work, synchronize the nine root dependencies, select the latest stable SDK and compatible package cohort, repair evidenced CI failures, validate and push, then dispatch the existing guarded release and verify every manifest package on NuGet.

## Requirements

Use SDK version, serialized solution build, individually invoked test projects, affected Python tooling suites, npm semantic-release verifier, package validator, GitHub Actions exact-head results and NuGet flat-container endpoints. Preserve command output in task-owned temporary logs and summarize decisive results here.

Implementation handoff: the implementation agent owns configuration/code edits and local validation. The parent owns commits, pushes, remote CI observation and release dispatch after implementation and review. Do not perform remote mutations in the implementation handoff. For submodule catalog edits, leave audit refresh pending the parent-owned catalog commit if its revision binding requires a commit first.


Initial implementation validation (2026-11-11; catalog/provenance superseded by the final graph verification below): SDK `11.0.100` is selected; framework/language remain `net10.0`/C#14. Shared Builds changes advance Test SDK18.12.0, OpenTelemetry instrumentation1.21.0 (retaining existing GrpcNetClient/Redis preview channels at1.21.0-beta.1), and all five Tenants packages7.0.7. The revision-bound audit refresh covers three families and preserves155 others, generated from committed declarations at `d0a4663fb416b3f0b0fe2150eaa56654fd1aad9f`. Initial qualification profile/test bound Builds `a9f443f0bd482359731dcd54711e44fbd23d58fe`; historical publisher approvals remain unchanged. A version-free direct `Aspire.Hosting` reference resolves the restore-observed vulnerable transitive13.6.4 to central13.6.5. Owned CI, nightly, qualification and release jobs install .NET10 runtime/targeting packs alongside SDK11; CI/nightly Dapr CLI/runtime pins now1.19.1. Browser expectations are unchanged.

Completed local commands and results (full logs under `/tmp/memories-sdk-refresh/`):

- `dotnet restore Hexalith.Memories.slnx -p:Configuration=Release -p:WarningsNotAsErrors=NU1901%3BNU1902%3BNU1903%3BNU1904 --disable-parallel` and `dotnet build Hexalith.Memories.slnx --configuration Release --no-restore -m:1`: pass, zero warnings/errors after Hosting alignment.
- Source Debug restore/build with `-p:Configuration=Debug -p:UseHexalithProjectReferences=true` and serialized build: pass, zero warnings/errors. After the final EventStore/Tenants/Platform synchronization, `dotnet build tests/Hexalith.Memories.EventStore.Tests/Hexalith.Memories.EventStore.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true --no-restore -m:1` and the built assembly's `-class Hexalith.Memories.EventStore.Tests.MemoriesCatalogTests` invocation pass all3 catalog tests.
- `bash ./tools/test.sh --filter 'Category!=Integration' --configuration Release --no-build --results-directory TestResults/sdk-refresh-unit-contract`: eight individual projects,5415 passed, zero failed, one existing skipped SubmoduleGuard test (5416 total).
- `pwsh -NoProfile -File tools/pack-release.ps1 -Version 0.0.264 -OutputDirectory artifacts/packages/sdk-refresh -PackageOnly`: all10 local packages built and inventory validated; no publication.
- `npm run verify:semantic-release-config`: explicit four-plugin lifecycle and fail-closed cases pass. Browser workspace `npm ci`, `npm run typecheck`, `CI=true npm run test` and `npm run validate:artifacts`: zero npm vulnerabilities,5 Chromium tests pass,9 bounded artifacts validated.
- `python3 -m unittest discover -s tests/tooling/ci_alignment -p '*_test.py'`:12 pass. Strict `builds_publication_qualification` suite:70 pass after root commit `e19d7a704ef10ba01cbaf141776160e6467dff19` recorded the matching Builds gitlink. An earlier precommit attempt correctly rejected HEAD/index gitlink drift; no checks were weakened.
- Builds owner central catalog validator:318 entries pass. Authoritative catalog contracts:68 package identities,4 shared versions and3 canonical families pass. Audit deterministic validator:318 packages/158 families pass. Audit generator fixtures:113 scenarios pass.

At the initial implementation handoff, release fixtures and the audit-validator fixtures were still running. Their completed results are 235 passing release fixtures and 101 passing audit-validator scenarios, recorded below. Parent owns final commits/push, review, exact-source remote CI and protected release dispatch. Existing AppHost baseline startup succeeded but its security resource was unhealthy before edits; the task-owned AppHost was stopped cleanly. No local Docker integration or production deployment claim is made. The pinned shared reusable CI job now provisions missing .NET10 support through its existing package-prepare-script hook; owned jobs install it explicitly.

The browser job now invokes the synchronized, immutable Builds `initialize-apt` helper immediately before Chromium system-dependency installation. The helper restores verified signed Ubuntu mirror availability when the default mirror fails. This prerequisite repair preserves browser checks; the old failed job cause remains unconfirmed because its logs are unavailable.
