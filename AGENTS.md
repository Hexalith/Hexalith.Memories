# AI Assistant Instructions

This is a location-independent baseline. Its normalized text is intentionally
shared by Codex, Claude, Cursor, and GitHub Copilot entry points in the
superproject and its root-declared submodules. It contains shared safeguards
only; repository documentation and configuration remain authoritative for
repository-specific rules.

## Required Hexalith LLM Baseline

Before working in a Hexalith repository, locate, read, and follow
`hexalith-llm-instructions.md`.

- If the current repository contains that file at its root, read that copy.
- Otherwise, use `git rev-parse --show-superproject-working-tree` to locate an
  enclosing superproject. When it returns no path, use the current repository
  root as the workspace. Then read
  `<workspace>/references/Hexalith.AI.Tools/hexalith-llm-instructions.md`.
- Before using that workspace copy, confirm its root `.gitmodules` declares
  `references/Hexalith.AI.Tools` as a root submodule.
- Do not initialize or update a nested submodule to locate this file. If no
  permitted location exists, stop and report the missing baseline as a blocker.

## Working in a Repository

- Work from the repository that owns the change.
- Before changing code, configuration, data, or documentation, inspect the
  relevant tracked repository guidance and configuration, including build files,
  `.editorconfig`, `.gitattributes`, tests, and architecture documentation.
- Preserve user changes. Do not revert, overwrite, clean, stage, commit, push,
  branch, or update dependencies unless the task explicitly requires it.
- Validate changes with the narrowest relevant checks and report any blocker
  with the exact command and result.

## Agent Skills

- A repository-local agent skill is a `SKILL.md` manifest and its supporting
  files.
- Never discover, load, or execute an agent skill located in a repository's
  `references/` directory. This restriction does not prevent reading ordinary
  source files or documentation in that directory when the task requires it.
- If a requested skill is available only from `references/`, explain that it is
  unavailable and use an allowed alternative.

## Git and Submodules

- Before Git work, inspect the current repository's branch, working tree,
  remotes, and recent history.
- Write every commit message, including drafts from Claude, Codex, Cursor, or Copilot, as a Conventional
  Commit: `<type>[optional scope][!]: <description>`. Use one of `build`, `chore`,
  `ci`, `docs`, `feat`, `fix`, `perf`, `refactor`, `revert`, `style`, or `test`.
  Pick a type that accurately describes the work; `chore` is valid for general
  maintenance.
- Never propose a machine-shaped or bare-verb subject. Git's default
  `Update subproject reference ...`, and a plain `Update ...`, `Add ...`,
  `Fix ...`, or `Bump ...`, fail validation. Write, for example,
  `build(deps): Bump the Hexalith.Memories submodule to 27bebfa`.
- Validate commit messages with commitlint before and after committing. Never
  bypass commit validation.
- In an umbrella workspace, initialize or update only dependencies declared by
  the top-level workspace `.gitmodules` file.
- Never initialize or update a submodule's nested submodules unless the user
  explicitly requests that nested work. Never use recursive or remote submodule
  updates by default.
- If nested submodules were initialized accidentally, deinitialize them before
  continuing.

## Shared Entry Points

- Keep `AGENTS.md`, `CLAUDE.md`, and `.github/copilot-instructions.md`
  synchronized as normalized text when intentionally updating this shared
  baseline.
- Keep repository-specific instructions inside the managed `bmad:context`
  block (or repository documentation/configuration), not in the shared baseline
  sections above.

<!-- bmad:context -->
<!-- Verified 2026-12-04 against 1893fbcc. Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## Hexalith.Memories

Multi-tenant document/event ingestion and hybrid (syntactic, vector, natural-language, graph) search module for Hexalith. Built on .NET 11 / C# 14, Dapr, .NET Aspire, Redis Stack, FalkorDB, Hexalith.EventStore, and FrontComposer / Fluent UI Blazor V5. Authoritative architecture lives in `_bmad-output/planning-artifacts/architecture/architecture-memories-2026-09-09/ARCHITECTURE-SPINE.md`, UX in `_bmad-output/planning-artifacts/ux-designs/ux-memories-2026-09-12/DESIGN.md`, developer/ops docs in `docs/dev/` and `docs/operations/`, and contributor gates in `CONTRIBUTING.md`.

## Policy

- Keep implementations simple and pragmatic; reuse existing Hexalith modules (`Hexalith.Commons`, `Hexalith.EventStore`, `Hexalith.FrontComposer`, `Hexalith.Tenants`, `Hexalith.PolymorphicSerializations`, `Hexalith.McpCli`) instead of re-implementing shared capabilities here.
- Route portable state, pub/sub, workflows, actors, and secrets through Dapr (`DaprClient.GetSecretAsync`, never vendor/OpenBao SDKs); restrict direct `NRedisStack`/`NFalkorDB`/`StackExchange.Redis` access to existing RediSearch/Vector/Graph adapters and `RedisPreflightDedupStore` (AD-8 / ADR-IDA-001).
- Enforce physical tenant isolation across indexes, graphs, actors, auth, and telemetry — filters alone are insufficient; any change touching a path in `tools/tenant-isolation-surfaces.txt` requires cross-tenant negative evidence per `CONTRIBUTING.md`.
- Never enable `AccessTelemetryLifecycle:Enabled=true` or scale a lifecycle Deployment above 0 on any Production path without reopening `DW-17` and `DW-730`, and never describe `20.5-A41-ACCESS-TELEMETRY-RETENTION` as closed or qualified (`docs/operations/access-telemetry-lifecycle.md`).
- Treat `src/Hexalith.Memories.Cli/` and `src/Hexalith.Memories.Mcp/` as frozen compatibility surfaces under `Hexalith.McpCli` ownership (safety/continuity fixes only; no new proprietary CLI/MCP tools); `tools/MigrateEmbeddingVectors/` is a named local-operator exemption only.
- Never modify root `project-context.md` (read-only fail-closed bridge) or generated `.agents/skills/**` / `.claude/skills/**` files; put team BMAD overrides in `_bmad/custom/`.
- Never add package `Version` attributes in `.csproj` files or edit `tools/release-packages.json` (10 NuGet packages) / `tools/release-containers.json` (5 images) without updating matching release validation tests; check `Directory.Packages.props` and `references/Hexalith.Builds/Props/Directory.Packages.props` for current package pins.

## Where things are

- Editing HTTP routes or `/api/v1/*` endpoints (`src/Hexalith.Memories.Server/`): keep `docs/operations/route-surface.md` synchronized and never add a `/process` route on `Server` (`src/Hexalith.Memories.DomainService/` owns `/process`).
- Editing ingestion workflows or activities (`src/Hexalith.Memories.Server/Workflows/`, `Activities/`): read `docs/dev/ingestion-workflow-determinism.md` first — `IngestionWorkflow` start sites, replay-safety, and claim-check ordering are guarded.
- Editing secrets, OpenBao, or deployment overlays (`deploy/`): read `docs/operations/openbao.md` and `docs/dev/cli-config.md`.
- Editing Blazor UI (`src/Hexalith.Memories.Web/`): use FrontComposer + Fluent UI V5 and Fluent 2 tokens only; `tests/Hexalith.Memories.Web.Tests/Components/Validation/Epic17ConformanceTests.cs` enforces the file allowlist and bans legacy v4/FAST tokens and raw controls.
- Running or debugging the full module topology: `src/Hexalith.Memories.AppHost/` is a local test fixture only; full module debugging runs from `Hexalith.Platform` via `hexalith-module`.
- External references for Dapr and .NET / Aspire / Blazor APIs: `https://docs.dapr.io/` and `https://learn.microsoft.com/`.

## Running and verifying

- Require .NET SDK `11.0.100` (`global.json`, `rollForward=latestFeature`) and `Microsoft.AspNetCore.App 11.0.x` (`Directory.Build.props` enforces `net11.0` and `TreatWarningsAsErrors=true`).
- Never run solution-level `dotnet test Hexalith.Memories.slnx` or raw `dotnet test --filter` — `global.json` enables `Microsoft.Testing.Platform`, so VSTest `--filter` executes zero tests; use `./tools/test.sh` (or `./tools/test.ps1` on Windows):
  `bash ./tools/test.sh --filter "Category!=Integration" --configuration Release --no-build --coverage --results-directory TestResults/test-unit-contract`
- Run focused single-class or single-method tests (and bypass sandbox `SocketException`) by building the test project and invoking the xUnit v3 assembly directly with single-dash flags:
  `dotnet build <TestProj> --configuration Debug && DiffEngine_Disabled=true dotnet exec <TestProj>/bin/Debug/net11.0/<TestProj>.dll -class <FullClassName>`
- For Dapr token-enforcement integration tests, unset `DAPR_API_TOKEN` and `APP_API_TOKEN` and set `DAPR_API_TOKEN_MODE=enabled`.
- Local builds default to NuGet references; use `-p:UseHexalithProjectReferences=true` with `--configuration Debug` only (Release and Pack reject project references).
- Run Python tooling tests with `python3 -m unittest discover -s tests/tooling/<suite> -p '*_test.py'`, except `access_telemetry_owner_discovery`, `access_telemetry_functional_retention`, `runtime_secret_store`, `access_telemetry_c1_interchange`, and `access_telemetry_lifecycle`, which use `-p 'test_*.py'`.

## Conventions that differ from defaults

- Parameterize all FalkorDB/Cypher queries via `IGraphQueryBuilder`; never concatenate tenant or user input into query strings.
- Keep `Dictionary<string, MetadataField>` comparers explicitly `StringComparer.Ordinal`, centralize Redis/FalkorDB index key literals in `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs`, and route server errors/telemetry through `ErrorResults` and `EndpointTelemetryFilter.For`.
- Keep Dapr workflow orchestration replay-safe (`context.CurrentUtcDateTime`, `context.CreateReplaySafeLogger<T>()`, side effects in activities), persist actor state before returning observable results, and make pub/sub handlers idempotent for duplicate/out-of-order delivery.
- Put any test touching shared `MemoriesMeter`/`MemoriesActivitySource`/`MeterListener` state into a non-parallel xUnit `[Collection]` (`DisableParallelization = true`).
- Write assertions with Shouldly (`ShouldBe`, `Should.ThrowAsync`) and mocks with NSubstitute rather than raw `Assert.*`; omit `using Xunit;` under `tests/` (`tests/Directory.Build.props` injects it globally).

## Known pitfalls

- Adding even an "additive" enum wire token to `Hexalith.Memories.Contracts.V1` can break released consumers (`89426fb4` reverted `InformationalNote`); verify wire backwards compatibility before extending V1 enums.
- Never use `fix:`/`feat:` for docs-, spec-, tooling-, or submodule-only commits, and never use bare subjects like `story 31.1`, `submodules`, or `sweep` (`commitlint.config.mjs` rejects them and `fix:`/`feat:` affect release versions).
- Never move `references/Hexalith.Builds` off its approved pin casually or run bulk submodule rewinds; `Directory.Build.props` checks required root submodules and Release builds depend on the pinned Builds catalog.
- Keep `.sh`, `.py`, `.yml`, `.yaml`, `.gitattributes`, and `.githooks/*` on LF line endings (`.gitattributes` materializes CRLF for other text files), and normalize line endings in doc/parser tests so CRLF checkouts do not break them.
- Do not trust inherited epic acceptance claims or cited line numbers without re-deriving against live source, and keep Dapr activity registrations and ownership checks in place when adding/modifying workflows or cleanup paths (`_bmad/custom/`).

<!-- /bmad:context -->
<!-- hexalith-cicd:begin -->
CI/CD is owned by Hexalith.CiCd.

Hexalith.CiCd owns `.github/workflows/**`, `.github/hexalith-ci.json`,
`.github/dependabot.yml`, the `references/Hexalith.Builds` gitlink and its
`.gitmodules` section, the delivered CI/CD instruction blocks in `AGENTS.md`,
`CLAUDE.md` and `.github/copilot-instructions.md`, and the required
`permissions.deny` entries in `.claude/settings.json`. Do not edit those owned
files or portions from a module. Propose policy changes in Hexalith.CiCd.
Preserve instructions, settings and submodule sections outside those portions.

At the repository root, the guard forbids release configuration
(`.releaserc*`, `release.config.*`) and commitlint configuration
(`commitlint.config.*`, `.commitlintrc*`). In the root `package.json` it forbids the
top-level `release` and `commitlint` keys and dependency entries for
`semantic-release`, `@semantic-release/*` and `@commitlint/*` under
`dependencies`, `devDependencies`, `optionalDependencies` and
`peerDependencies`. It also forbids commitlint lines in `.husky/commit-msg`
and files matching `**/Directory.Build.rsp` or `**/bmad-testarch-ci/**`
throughout the repository.

When CI fails, fix the product code, tests or dependencies. If the pipeline is
defective, report the failure and run link to Hexalith.CiCd without working
around it. Before every push, run `python3 references/Hexalith.Builds/check.py`
from the module root and require success. Do not disable or suppress dependency
audits, skip or filter out test projects, weaken checks, or add CI skip markers
(including `[skip ci]` variants) or `skip-checks` commit trailers. Do not write
tests that assert workflow YAML text.

Keep product gates: compilation, tests, security and dependency scans, commit
format and package publishing. Module-specific product checks belong in custom
actions enabled through Hexalith.CiCd. Checks of CI itself, agent tooling, story
evidence or workflow YAML do not belong in module CI. Releases follow the
centrally scheduled nightly process.

Start each product branch from current `main`: fetch `origin main` immediately
before creating the branch from `origin/main`. Do not reuse an older base that
predates delivered CI/CD changes. Use the restricted module credential. Report
permission refusals without switching credentials or broadening access.
GitHub permits PR Update branch with the restricted module credential even
when it imports changed workflows. Do not use it to import owned CI/CD changes.
Fetch current `main`, create a new product branch, and reapply only product
changes instead.

Launch Claude Code from the module root. The project-local `Edit` deny rules
protect the whole-owned workflow/config files and Builds subtree while keeping
reads available. File rules cannot target JSON keys or instruction marker
ranges: these instructions and the shared guard protect the owned portions of
settings, instruction files and `.gitmodules`. Never install these denies in
machine-wide settings or work around them through another tool.
<!-- hexalith-cicd:end -->
