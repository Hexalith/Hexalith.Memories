# Hexalith.Memories

Hexalith Memory Module with syntactic and semantic search.

## Quick start

This walkthrough uses the [retained compatibility CLI](#legacy-compatibility-surfaces) against the local AppHost. The Phase 1 target is a clean machine to the first successful search in under 30 minutes with enrolled Memories operations in Hexalith.McpCli. The first cold measurement is outstanding. [Walkthrough log](docs/dev/quickstart-walkthrough-log.md)

### 1. Prerequisites (~30s to verify)

- [Docker Desktop](https://docs.docker.com/desktop/) (WSL2 on Windows; resource allocation on macOS)
- [.NET SDK 11.0.100](https://dotnet.microsoft.com/download/dotnet/11.0) and the [ASP.NET Core 11 runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (including .NET 11) for the net11.0 applications and tests
- `git` with submodules support

If any of these fail, see [docs/dev/quickstart.md](docs/dev/quickstart.md) for OS-specific setup notes.

### 2. Clone and initialize submodules (~2 min cold)

```bash
git clone <repo-url> Hexalith.Memories
cd Hexalith.Memories
git submodule update --init
```

The root-declared submodules are checked out under `references/`: `references/Hexalith.Commons`, `references/Hexalith.EventStore`, `references/Hexalith.AI.Tools`, `references/Hexalith.Tenants`, `references/Hexalith.FrontComposer`, `references/Hexalith.Builds`, and `references/Hexalith.PolymorphicSerializations`.
The non-recursive `git submodule update --init` above initializes all of them; `references/Hexalith.FrontComposer` is required to build the `Hexalith.Memories.Web` component library. Initialize only these root-declared submodules; do not use `--recursive`.

### 3. Build the solution (~5 min first time, ~30s incremental)

```bash
dotnet build Hexalith.Memories.slnx
```

### 4. Boot this repository's test stack in a dedicated terminal (~1 min first time, ~20s subsequent)

```bash
dotnet run --project src/Hexalith.Memories.AppHost
```

On first AppHost run, a session-scoped OpenBao container starts and the AppHost generates OpenBao-backed `secretstores.hashicorp.vault` Dapr components automatically; there is no local `secrets.json` file. Wait for the Aspire dashboard to show the `memories` resource as Running.

`src/Hexalith.Memories.AppHost` serves only this repository's own tests, including this walkthrough. A run of it is never evidence that Memories runs in the Platform composition. To run or debug Memories as a module, use the Platform workspace (see [Run and debug from the Platform workspace](#run-and-debug-from-the-platform-workspace)).

### 5. Install the retained compatibility CLI (~1 min first time, ~10s subsequent)

These commands install the [legacy `Hexalith.Memories.Cli` tool](#legacy-compatibility-surfaces) for the local walkthrough.

```bash
dotnet pack src/Hexalith.Memories.Cli -c Release -o ./artifacts
dotnet tool install -g --add-source ./artifacts Hexalith.Memories.Cli
```

### 6. Run the guided quickstart against the running stack

In a second terminal, set `HEXALITH_MEMORIES_ENDPOINT` to the Memories Server URL shown in Aspire. Use a development bearer from the issuer configured for that Server and set it privately in `HEXALITH_MEMORIES_API_TOKEN`. Set `QUICKSTART_TENANT` to the sample tenant authorized by that bearer. [CLI configuration](docs/dev/cli-config.md) · [Local issuer configuration](docs/operations/deployment-configuration.md)

```bash
memories quickstart --tenant "${QUICKSTART_TENANT:?set the authorized sample tenant}" --skip-prereq-check
```

The free-port check is for a stopped stack. Here the stack already owns its ports. The wizard still probes server health, provisions the sample tenant, ingests a document and checks that the current sample is searchable.

**If a step fails**, consult [docs/dev/quickstart.md](docs/dev/quickstart.md) for the per-step failure decision tree.

## Local development stack

Running this repository's own AppHost boots the topology its tests use:

- Redis Stack on port `6379`
- FalkorDB on port `6380`
- Memories Server on port `5000`
- Dapr sidecar HTTP on port `3500`
- Dapr sidecar gRPC on port `50001`
- Aspire Dashboard opened by the AppHost

The deployment-oriented Dapr component manifests live under `deploy/dapr/components/`, including `secretstore.yaml` and `access-telemetry-secrets.yaml`, both `secretstores.hashicorp.vault` backed by OpenBao. The AppHost also attaches equivalent Dapr component resources for local development, generated using its own session-scoped OpenBao container, so the sidecar can load the state store and secret store automatically.

## Run and debug from the Platform workspace

Memories runs and debugs as a module from the [Hexalith.Platform](https://github.com/Hexalith/Hexalith.Platform) workspace, where this repository is the direct submodule `references/Hexalith.Memories`. Prerequisites:

- The Platform-pinned `hexalith-module` tool, restored with `dotnet tool restore` in the Platform root.
- Aspire CLI `17.0.0` exactly; the tool refuses any other version with `HXR015`.
- A running Docker engine.
- `HEXALITH_DAPR_HOME` set to an absolute, isolated Dapr home: Dapr CLI `1.18.0` at `tools/dapr` and runtime `1.18.2` at `.dapr/bin/{daprd,placement,scheduler}`. The Platform README shows how to prepare one from the official release assets.
- The Platform workspace's direct `references/Hexalith.Builds`, `references/Hexalith.EventStore`, `references/Hexalith.Tenants` and `references/Hexalith.Memories` checkouts, initialized without `--recursive`, with each `HEAD` matching its staged Platform gitlink. The tool reads all three declaration owners even though Memories does not run Tenants. After a local commit here, run `git add references/Hexalith.Memories` in the Platform root before starting a run.
- The local Aspire orchestration and dashboard packages at `17.0.0`: run `dotnet restore apphost.cs` from Platform once before the first `debug` run. Tool restore alone does not install these SDK packages. If NuGet uses a custom `globalPackagesFolder`, set `NUGET_PACKAGES` to that absolute folder for both restore and `debug`; otherwise the tool checks `~/.nuget/packages` and reports `HXR016` when packages are missing.

From the Platform root:

```bash
export HEXALITH_DAPR_HOME="$HOME/.hexalith/dapr/1.18.2"
dotnet tool run hexalith-module -- debug --manifest references/Hexalith.Memories/module/hexalith.module-manifest.v2.json
dotnet tool run hexalith-module -- down --manifest references/Hexalith.Memories/module/hexalith.module-manifest.v2.json
```

Pass the owner manifest under `references/`, never the Platform's copy in `src/Hexalith.Platform.Composition/Declarations/`. `debug` builds this checkout and the Platform workspace's `references/Hexalith.EventStore` in Debug and starts the declared selection, Memories and EventStore with no Tenants: the `memories`, `memories-access-telemetry-clock`, `memories-access-telemetry` and `eventstore` servers with their Dapr sidecars, plus Redis Stack (`memories-vectors`) and FalkorDB (`memories-graph`). It waits for each server's `/ready` endpoint and reports one `dotnet run` launcher process id per server. Each application is its launcher's child process:

```bash
ps --ppid <launcher-pid> -o pid,args
```

Attach to the child running the server's `bin/Debug/net11.0/<Assembly>` executable, for example with VS Code ("Attach to a .NET process"). Breakpoints in this checkout's sources bind. Stay attached until you finish, then stop only that run with `down`.

`debug` does not print the run id: it is the file name of the run state `<runId>.json` under `${XDG_DATA_HOME:-$HOME/.local/share}/hexalith-builds/g4-runs/` on Linux. Inspect the state files and select the one whose `projectProcessIds` contains the launcher id reported by this `debug` invocation. Confirm its `manifestHash` matches `sha256sum references/Hexalith.Memories/module/hexalith.module-manifest.v2.json` (ignoring hexadecimal letter case), then use its `runId`. File modification time alone cannot identify your run. When an earlier run used the same manifest, `down --manifest` refuses with `HXR024`; add `--run-id <runId>`. An explicit `--run-id` is not cross-checked against the manifest, so verify both fields before stopping it.

## Useful endpoints

- `http://localhost:5000/health`
- `http://localhost:5000/alive`
- `http://localhost:5000/ready`

## Retained compatibility CLI (preview)

The `memories` tool and its installation commands below describe a [retained legacy surface](#legacy-compatibility-surfaces).

Story 7.2 expands the `memories` .NET global tool with `--format human|json|table`, multi-axis search (`memories search query`, including syntactic, semantic, natural-language, graph, and hybrid modes), memory-unit inspection (`memories search inspect`), and the `--explain` score breakdown. Story 7.3 adds actionable error messages: every failure renders `Error: <CODE>` + message + recovery suggestion in human/table modes, or a `{ schemaVersion, command, error: { code, message, suggestion } }` envelope on stdout in JSON mode; domain errors exit `1` and plumbing exits `2`. Story 7.4 wires the `memories quickstart` guided wizard that verifies prerequisites, probes server health, provisions a sample tenant, ingests a sample document, and runs a validation search. See the walkthrough log for timing evidence. Story 7.5 wires search + access telemetry: distributed traces (NFR28), custom Aspire Dashboard metrics (NFR29), and per-tenant audit events (FR67). See [docs/dev/telemetry.md](docs/dev/telemetry.md).

```bash
dotnet pack src/Hexalith.Memories.Cli -c Release -o ./artifacts
dotnet tool install -g --add-source ./artifacts Hexalith.Memories.Cli
memories --version
memories --format json tenant list
```

For existing scripts that use this compatibility tool, `--format json` provides a versioned, stable envelope. See the following guides.

- [CLI configuration](docs/dev/cli-config.md) — endpoint resolution, environment variables, PATH troubleshooting.
- [CLI output formats](docs/dev/cli-output-formats.md) — envelope schema, per-command examples, versioning policy.
- [Quickstart wizard](docs/dev/quickstart.md) — per-step walkthrough, failure decision tree, OS-specific notes, dry-run mode, JSON envelope reference.

## Legacy compatibility surfaces

These are versioned compatibility binaries. They are not retired and stay outside every Hexalith.Platform composition.

- `Hexalith.Memories.Cli` (.NET tool `memories`): removal gate "Memories gates, including forwarded per-user identity in the HTTP release" ([technical-tools inventory 1.0.4](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/technical-tools-migration-inventory-v1.0.4.md) PS06; [Memories inventory 1.1.0](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md)). Forwarded per-user identity is necessary but not sufficient for retirement. Technical inventory SHA-256: `94985d72232864ab8f40ba212cd0fc73dbd0c5497856073cfd19c2972b89e8b8`. Memories inventory SHA-256: `fc3baee0f766f95db32df5fd226825b144927c2ad1bc60f867341d32b517bca1`.
- `Hexalith.Memories.Mcp` (container `memories-mcp`): removal gate "Memories gates, including forwarded per-user identity in the HTTP release" ([technical-tools inventory 1.0.4](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/technical-tools-migration-inventory-v1.0.4.md) PS07; [Memories inventory 1.1.0](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md)). Forwarded per-user identity is necessary but not sufficient for retirement. Technical inventory SHA-256: `94985d72232864ab8f40ba212cd0fc73dbd0c5497856073cfd19c2972b89e8b8`. Memories inventory SHA-256: `fc3baee0f766f95db32df5fd226825b144927c2ad1bc60f867341d32b517bca1`.
- `tools/MigrateEmbeddingVectors` (operator CLI): removal gate "Retained owner-held vector-migration exemption under merged AI.Tools plan 1.2.0; T01–T04 four-mode inventory recorded; independent safety gates remain" ([technical-tools inventory 1.0.4](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/technical-tools-migration-inventory-v1.0.4.md) PS14; [Memories inventory 1.1.0](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md)). Forwarded per-user identity does not make this owner-held tool agent-safe. Retained owner-held local exemption under merged AI.Tools plan 1.2.0; --dry-run, --live, --rollback and --abort are recorded in T01–T04 and still require independent tenant/credential/custody, consent, no-write dry-run, denial, rollback/abort and audit evidence. Never counted as retired. Technical inventory SHA-256: `94985d72232864ab8f40ba212cd0fc73dbd0c5497856073cfd19c2972b89e8b8`. [Memories inventory 1.1.0](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/memories-migration-inventory-v1.1.0.md) T01–T04 records --dry-run, --live, --rollback and --abort; no mode is retired. Memories inventory SHA-256: `fc3baee0f766f95db32df5fd226825b144927c2ad1bc60f867341d32b517bca1`.

## Integration Guides

- [EventStore pub/sub subscription](docs/dev/eventstore-integration.md) — zero-code DAPR pub/sub subscription for event-sourced ingestion (Story 9.1).

## Operations

- [Rate limiting — per-tenant ceilings, 429 handling, extraction gate](docs/operations/rate-limiting.md)
- [Failure recovery — failed-unit registry, re-ingestion, retry policy overrides](docs/operations/failure-recovery.md)
- [Pipeline persistence — Redis durability, restart validation, warm restart and throughput benchmark](docs/operations/pipeline-persistence.md)

## Shared McpCli access (reconciliation candidate)

The proprietary CLI/MCP phases, ingress topology and installation commands below describe retained compatibility. There is no promised generic migration or diagnostics surface. No Memories operation is enrolled in the current shipped McpCli cohort. Forwarded per-user HTTP authority is necessary but insufficient for retirement; tenant/user/administrative authorization, semantics, release and rollback evidence remain. PS14 stays owner-held local tooling in all four modes, never counted retired.

For the verified 2.0.1 examples, install `dotnet tool install --global Hexalith.McpCli --version 2.0.1`.
Run `hexalith modules`, `hexalith operations tenants` or
`hexalith operations parties`, and `hexalith describe tenants.list-tenants`
for offline discovery of the installed cohort. Start the MCP server with
`hexalith mcp --transport stdio`; it offers five generic tools, never a tool or
CLI subcommand per operation. Configure a McpCli profile with the documented
`hexalith config --help` flow before authorized `query` or `send` submission.
Do not copy the Admin `profiles.json`. Offline Catalog discovery proves neither
Gateway authorization, live availability nor retirement. A missing operation
fails safely; confidential human actions hand off to the owning UI, never to
an alternative module endpoint. No Gateway call is needed for this setup check.

## License

Hexalith.Memories is committed to the MIT license. We will not change to a restrictive license.

See the [MIT license text](LICENSE).
