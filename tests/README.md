# Hexalith.Memories Test Suite

## Setup

1. Use the SDK pinned in `../global.json`.
2. Review `../.env.example`; local overrides live in `../.env`.
3. Start Docker Desktop or another Docker engine before running integration tests.
4. Restore and build the solution before the first full run.
5. Keep git submodules initialized when running the full workspace build.

For local service-backed runs, the default server endpoints exposed by the AppHost are:

- `http://localhost:5000/health`
- `http://localhost:5000/alive`
- `http://localhost:5000/ready`

## Running tests

### Fast local loop

```bash
./tools/test.sh --filter "Category!=Integration"
```

```powershell
./tools/test.ps1 -Filter 'Category!=Integration'
```

### Release preflight tooling

Run the release-preflight regression suite without starting the application:

```bash
PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tests/tooling/release_preflight -p '*_test.py' -q
```

This harness requires Python 3.9 or newer and Git with `--initial-branch` support (2.28+).
PowerShell 7 (`pwsh`) must be on `PATH` to execute the preflight script cases. Those cases report
an explicit prerequisite skip when PowerShell is absent; the harness regressions still run. A skip
is not evidence that preflight execution passed. Fixture repositories explicitly use `main`,
independent of the host Git default. Captured Git and PowerShell diagnostics use UTF-8 and replace
malformed bytes so output remains readable. Owned temporary directories retry transient permission
errors during cleanup at most three times (50 ms and 100 ms delays); persistent permission errors
and other cleanup failures still fail the test run.

To qualify the minimum Python runtime, also run the focused harness cases on Python 3.9:

```bash
PYTHONDONTWRITEBYTECODE=1 python3.9 -m unittest discover -s tests/tooling/release_preflight -p 'preflight_harness_test.py' -q
```

This includes module collection and evaluation of helper annotations under that interpreter.

The separate pinned classifier check uses the exact npm lock, a disposable Git checkout and a local
bare remote. The PowerShell entry point and JavaScript helper are deliberately outside the selected
checkout so the check verifies package resolution as well as release outcomes.

```bash
run-with-temp bash tests/tooling/release_preflight/pinned_classification_test.sh
```

By default the Bash check uses the workflow's Node 26.13.1 on PATH, or obtains its Linux x64 binary
in scratch. Pass `--use-path-node` to use an already installed supported Node on another platform.
Set `npm_config_offline=true` to use populated package caches. No system tooling is installed and no
Git ref outside the disposable fixture is changed.

### Integration coverage

Integration tests split into two lanes by wall-clock cost. Performance-tagged integration smoke tests are opt-in so the PR lane stays deterministic under shared CI resources.

- `Category=Integration&Category!=IntegrationSlow&Category!=Performance` — required PR/push `integration-fast` lane
- `Category=IntegrationSlow` — nightly-only tests that restart the full Aspire topology or exercise long retry loops (individual tests >20 s)
- `Category=Performance` — opt-in latency and throughput smoke tests

The three successful `integration-fast` jobs on November 26–27, 2026 took
8m31s–8m58s for the test step and 11m33s–12m03s for the whole job, including
setup and build. Use about 12 minutes for the hosted job and allow about
20 minutes for a cold or loaded run. An earlier selector run passed in 15m38s,
and a partial run reached 20m29s. Keep time for provisioning and evidence
collection in the job limit.
[Historical timing record](../_bmad-output/implementation-artifacts/spec-gh-30655137033-fix-ci-cd-issues.md)
[Nov 26 job](https://github.com/Hexalith/Hexalith.Memories/actions/runs/45848169332/job/140007175830)
· [Nov 27 job](https://github.com/Hexalith/Hexalith.Memories/actions/runs/45968678905/job/140403595613)
· [Nov 27 job](https://github.com/Hexalith/Hexalith.Memories/actions/runs/45978113724/job/140434882492)

The required `integration-fast` job has a 35-minute timeout. The manually
dispatched nightly fast job has a 30-minute timeout. Both limits include
tool setup, restore, build, tests, and evidence collection. The fast label
identifies the selector that excludes slow and performance cases.

```bash
./tools/test.sh --filter "Category=Integration"                            # all integration tests
./tools/test.sh --filter "Category=Integration&Category!=IntegrationSlow&Category!=Performance"    # PR-fast lane
./tools/test.sh --filter "Category=IntegrationSlow"                        # slow lane only
./tools/test.sh --filter "Category=Performance"                            # performance smoke tests
```

```powershell
./tools/test.ps1 -Filter 'Category=Integration'
./tools/test.ps1 -Filter 'Category=Integration&Category!=IntegrationSlow&Category!=Performance'
./tools/test.ps1 -Filter 'Category=IntegrationSlow'
./tools/test.ps1 -Filter 'Category=Performance'
```

### Benchmark reproducibility

The nightly Bash benchmark lane runs the complete quality-gate project, then
runs the benchmark against newly seeded backends in a second test process.
It fails if either process fails, either result is missing or malformed, or any
result field other than the run timestamp changes.

```bash
bash ./tools/test.sh --filter "Category=Benchmark" --configuration Release --no-build --results-directory TestResults/benchmark
```

### Full suite

```bash
dotnet test
```

```powershell
./tools/test.ps1
```

### Coverage

The required `test-unit-contract` PR/push job collects nine Docker-free projects, including
`Hexalith.Memories.AccessTelemetry.Tests`, and enforces unioned first-party line coverage.
See the [test project inventory](../tools/test-projects.unit-contract.txt) and the
[required report projects](tooling/coverage_gate/line-coverage-gate.json).
Run the same blocking sequence locally from the repository root after a Release build:

```bash
bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract
python3 tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json
```

```powershell
./tools/test.ps1 -Filter 'Category!=Integration' -Configuration Release -NoBuild -Coverage -ResultsDirectory 'TestResults/test-unit-contract'
python tools/validate-coverage.py --results-directory TestResults/test-unit-contract --config tests/tooling/coverage_gate/line-coverage-gate.json
```

`tests/tooling/coverage_gate/line-coverage-gate.json` is the single source for the **76.5%** minimum, production source
scope, required assemblies, nine required project reports, and Server/CLI/MCP composition-root evidence.
Choose a dedicated, new or empty repository-local results directory for the first run. Both wrappers claim it
by writing `.hexalith-memories-test-results` and clear its contents on reruns while keeping that marker.
If an older results directory lacks the marker, choose a new path. Results paths must use real directories
beneath the checkout and outside `.git`. The validator unions
Cobertura lines by normalized repository path and line number, deduplicates collector attachment
copies, and fails on missing, malformed, incomplete, or below-threshold evidence. CI retains the TRX
and per-project Cobertura files together in the `test-unit-contract-results` artifact for 14 days.

Concurrent runs must use disjoint results directories. On Linux, macOS, and NTFS, the wrappers
refuse to prepare an active directory or an overlapping ancestor or descendant. For a checkout
on a WSL-mounted Windows drive, keep Windows interop enabled and make `powershell.exe` available
on `PATH`. Keep the checkout and results on the same NTFS mount so the wrappers can coordinate
directory leases with native Windows.

### Benchmark quality gate

The benchmark project requires Docker because its three end-to-end suite tests use the pinned Redis
Stack and FalkorDB Testcontainers. After a Release build, run the same whole-project selector used by
the scheduled/manual `.github/workflows/nightly.yml` job:

```bash
bash ./tools/test.sh --filter "Category=Benchmark" --configuration Release --no-build --results-directory TestResults/benchmark
```

```powershell
./tools/test.ps1 -Filter 'Category=Benchmark' -Configuration Release -NoBuild -ResultsDirectory 'TestResults/benchmark'
```

Exact `Category=Benchmark` selects `tools/test-projects.benchmark.txt` but passes no trait filter to
the test host, so all 17 tests run: 10 scorer tests, 4 untraited seeder tests, and 3 Testcontainers
suite tests. Both wrappers verify from the generated TRX that exactly 17 tests executed with none skipped,
even when the test host returns the known thesis failure. Other filter expressions retain normal `dotnet test` filter semantics. The benchmark
remains a blocking quality gate: at least 80% of queries must favor hybrid retrieval and identical
input runs must produce identical NDCG@10. Do not hide a failure with a narrower filter or retries.

Local TRX evidence is written under `TestResults/benchmark`; the quality JSON is written to
`tests/Hexalith.Memories.Benchmarks/bin/Release/net11.0/benchmark-results.json`. Nightly uploads them
separately as `nightly-benchmark-trx` and `nightly-benchmark-quality-result`, even when the test step
fails. Keep current outcomes out of this procedural guide: the governed result, production calibration,
per-query scores, reproducibility proof, and synthetic-vector caveat live in
`_bmad-output/implementation-artifacts/epic-26-benchmark-remediation-evidence-2026-07-16.md`.

### Debug / investigation

```bash
./tools/test.sh --filter "Category=Integration"
dotnet test tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug
```

### Headed / browser mode

Not applicable to the current root scaffold. This repository is backend-first at the workspace root, so no Playwright/Cypress harness is added here. If a browser harness is introduced later, prefer `data-testid` selectors and keep UI tests focused on user journeys only.

## Architecture overview

```text
tests/
├── Hexalith.Memories.Contracts.Tests/     # Serialization and contract round-trips
├── Hexalith.Memories.Server.Tests/        # Fast unit/service tests with mocked dependencies
├── Hexalith.Memories.IntegrationTests/    # Real infrastructure via Testcontainers + Aspire helpers
├── Hexalith.Memories.Cli.Tests/           # CLI/client behavior and formatter coverage
└── Hexalith.Memories.TestHelpers/         # Shared factories and reusable test support
```

### Fixtures, factories, and helpers

- `Hexalith.Memories.IntegrationTests/Fixtures/RedisStackFixture.cs` — shared Redis Stack lifecycle
- `Hexalith.Memories.IntegrationTests/Fixtures/FalkorDbFixture.cs` — shared FalkorDB lifecycle
- `Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` — end-to-end Aspire test orchestration
- `Hexalith.Memories.TestHelpers/Factories/IndexInputFactory.cs` — override-based indexing inputs and realistic vectors
- `Hexalith.Memories.TestHelpers/Factories/IngestionInputFactory.cs` — override-based ingestion inputs
- `Hexalith.Memories.TestHelpers/Factories/ExtractionInputFactory.cs` — override-based extraction inputs

## Best practices

- Prefer the lowest useful test level: unit first, integration for backend boundaries, end-to-end only when the user journey truly requires it.
- Keep tests deterministic: no hard waits, no conditional control flow, no hidden assertions.
- Keep tests isolated and self-cleaning so they run safely in parallel.
- Use override-based factories to make intent explicit and prevent data collisions.
- Mark integration scenarios with `[Trait("Category", "Integration")]`.
- Use Shouldly for assertions and NSubstitute for mocking.
- Prefer fixture composition over inheritance.
- Keep UI-selector guidance dormant until a browser harness exists; if one is added later, prefer `data-testid`.

## Product tooling checks during migration

Product checks remain in `tests/tooling`, including publication/recovery,
package content, coverage validation, telemetry authorization and retention.
Run complete applicable suites, for example:

```bash
python3 -m unittest discover -s tests/tooling/coverage_gate -p '*test*.py'
python3 -m unittest discover -s tests/tooling/publish_containers -p '*test*.py'
```

Workflow YAML, agent/story ledgers and shared CI implementation qualification
are owned centrally. The old `ci_alignment` suite and root npm tooling are
removed. Browser dependencies remain in the browser workspace's own manifest
and lockfile.

The local unit/coverage inventory requires nine project reports at **76.5%**.
Shared support for collecting those outputs, npm browser preparation,
Debug/source qualification, runtime composition and prepared rollout OCI inputs
must be released before the dependent hooks are registered. Ordinary publication
continues to use Release/package mode. A retained profile's input/approval drift
is a failed prerequisite, with no authorization or passing gate credit.

## CI integration notes

- Use `tools/test.ps1` on PowerShell/Windows runners.
- Use `tools/test.sh` on bash/Linux runners.
- Coverage collection uses coverlet.MTP (`--coverlet`, Cobertura) via the wrappers. The include/exclude
  filters match `tests/tests.runsettings`.
- Integration targets require Docker availability for Testcontainers.
- Hexalith.CiCd delivers the shared workflows at adoption. The prepared project split
  assigns fast integration to CI and complete slow/performance and benchmark projects to nightly.
  Hosted cadence and the combined runtime remain to be qualified after the shared prerequisites ship.

## Troubleshooting

- **Docker-backed tests fail immediately**: confirm Docker Desktop or your container runtime is running before executing `Category=Integration` targets.
- **Coverage output is missing**: use the coverage command or `tools/test.ps1 -Coverage` / `tools/test.sh --coverage`, which emit `coverage.cobertura.xml` under the results directory.
- **Raw filtered `dotnet test` runs execute zero tests**: `global.json` selects Microsoft.Testing.Platform, which ignores VSTest `--filter`. Use the wrappers (`tools/test.sh` / `tools/test.ps1`) or MTP `--filter-trait` / `--filter-not-trait`.
- **Endpoint-dependent tests fail locally**: review `../.env` and confirm `BASE_URL` / `API_URL` still point at the expected local server endpoint.

## Knowledge base references

- `_bmad/tea/testarch/knowledge/data-factories.md`
- `_bmad/tea/testarch/knowledge/fixture-architecture.md`
- `_bmad/tea/testarch/knowledge/test-quality.md`
- `_bmad/tea/testarch/knowledge/test-levels-framework.md`
- `_bmad/tea/testarch/knowledge/test-priorities-matrix.md`
- `_bmad/tea/testarch/knowledge/risk-governance.md`

### Separated integration project ownership

The fast and nightly integration projects are separate complete executables.
`tools/test-projects.integration-fast.txt` selects `Hexalith.Memories.IntegrationTests`;
`tools/test-projects.integration-slow.txt` selects `Hexalith.Memories.Integration.NightlyTests`.
Exact `Category=Integration` selects both. `Category=IntegrationSlow` and
`Category=Performance` select the nightly project; the fast compound selector
selects the fast project. Run a project without a trait selector when qualifying
all its cases, including untagged product tests. On adoption, the shared pipeline will run whole
projects and place the nightly project and all benchmark cases in the nightly hook.
Registration and hosted qualification still require released shared support.
DerivedStores has sole ownership of its test source and a ninth required unit
coverage report; the 76.5% threshold and production source scope are unchanged.
