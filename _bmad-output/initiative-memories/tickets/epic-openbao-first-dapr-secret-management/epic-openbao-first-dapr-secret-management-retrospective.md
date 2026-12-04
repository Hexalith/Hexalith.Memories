---
type: "retrospective"
epic: "epic-openbao-first-dapr-secret-management"
title: "OpenBao-First Dapr Secret Management retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-29-retro-2026-11-02.md"]
---

# OpenBao-First Dapr Secret Management retrospective

## epic-29-retro-2026-11-02

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-29-retro-2026-11-02.md`

# Epic 29 Retrospective: OpenBao-First Dapr Secret Management

## Epic summary

**Epic:** 29, OpenBao-First Dapr Secret Management. It is in the Operational Readiness track (`epics.md:653`, `:885-890`, `:5541-5600`).
**Mode:** sprint mode, interactive. `sprint_status.py detect-epic --epic 29` returned `story_count: 2`, `pending_stories: []`, and `retro_status: optional`.
**Stories:** both `done`. No unfinished stories were accepted over.

| Story | Artifact | Baseline | Commits (creation → dev → review) | Released in |
| :--- | :--- | :--- | :--- | :--- |
| 29.1 OpenBao-Backed AppHost Secret Topology | `29-1-openbao-backed-apphost-secret-topology.md` (create-story/dev-story artifact with a phase ledger) | `4d2e4e2f` | `82c92c52` (2026-07-19, creation) → `6779f7cb` (dev) → `1a557ca3` (code review). `e6164c8b` amended the story file and bumped three gitlinks. | v2.13.0, v2.13.1, v2.13.2 |
| 29.2 Provider-Neutral Aspire Composition and Secret Verification | `spec-29-2-provider-neutral-aspire-composition-and-secret-verification.md` (quick-dev `spec-` artifact) | `bcfd8401` | `09a98f1d` (2026-08-31, dev, set status `review`). Review patches and the `done` transition landed in the mixed sync commit `2b51fcf0`. | v2.23.0 |

**Diff ranges.** The epic is not contiguous: the stories are six weeks apart, and Epics 24, 27 and 28 landed between them. So the ranges are per story, not one epic-wide range:

- 29.1 is `4d2e4e2f..1a557ca3`. It has 5 commits and 32 files, +3,680/−510 (non-merge, `git_evidence.py`). It excludes `3d289149` (Epic 17 Web test), the four `references/*` gitlinks, and the Epic 17 Web test path. The story itself names Jérôme Piquot as owner of those and excludes them.
- 29.2 is `bcfd8401..09a98f1d`. It has 1 commit and 18 files, +636/−59. It also includes the 29.2-owned paths of `2b51fcf0`: `docs/operations/openbao.md`, `OpenBaoTopologyIntegrationTests.cs`, `HexalithMemoriesAspireSecretStoreTests.cs`, `DaprComponentTemplateTests.cs`, the spec, and `sprint-status.yaml`. The rest of `2b51fcf0` is Epic 28 and Story 24.9 work.
- No merges in either range: `merge_count` 0 and `merges_measured` 0. `git_evidence.py` attributed no 29.1 commit to a story, because no 29.1 subject names one (F15).

**Evidence inventory**

| Evidence | Available? | Notes |
| :--- | :--- | :--- |
| Epic spec and ACs | yes | `epics.md:5541-5600`, plus track rules at `:774-786` and `epic-29-context.md` |
| Story artifacts | yes | 29.1 (349 lines, with a Change Log ledger and 19 review patches) and 29.2 (162 lines, with 9 review findings) |
| Per-story commits | yes | Table above |
| Sprint status | yes | `epic-29: in-progress` even though both stories are `done` (F11) |
| Previous retro | yes | `epic-28-retro-2026-11-02.md`, written today. It is uncommitted in the working tree, along with its sprint-status edit. |
| Session logs | **no** | Claude logs for this project start on 2026-10-06 and Codex logs in 2026-10. Neither story's sessions (2026-07-19, 2026-08-31) survive. The process-lesson analysis is therefore narrowed to 29.1's own Debug Log and Completion Notes; 29.2 has none. |
| CI evidence | partial | `ci.yml` on `main` is green, run `41499404361` @ `d9d61d8a`. Nightly run `41426434090` failed with 4 non-OpenBao slow-lane failures (see Behavior verification). |
| Release evidence | yes | Tags `v2.13.0`–`v2.13.2` and `v2.23.0`. nuget.org lists `Hexalith.Memories.Aspire` 2.23.0. |

**How the analysis was produced.** Two read-only sub-agents did the work:

- One ran `bmad-review` (adversarial, edge-case and verification-gap lenses) over both story diffs, weighted toward the 29.1/29.2 boundary.
- The other derived the aggregate views: size growth, duplication map, architecture delta and pattern divergence.

I re-checked every finding routed below against the primary source before routing it. Anything that did not hold up was dropped.

## Findings

Severity is high, medium or low. Each finding has two dispositions: what to do about this instance, and what would prevent the next one.

### Spec-to-implementation reconciliation

| ID | Sev | Finding | Source | This instance | Prevention |
| :--- | :--- | :--- | :--- | :--- | :--- |
| F1 | High | **29.2's composition surface is never executed by any test.** All the live OpenBao proof (allowed and denied reads, disclosure, restart) runs through the root `Program.cs`, which calls neither extension (spec Design Notes, `spec-29-2…md:102`). The 29.2 surface has only two null-guard tests and source-text occurrence counts (`HexalithMemoriesAspireSecretStoreTests.cs:104`, `:133`), which its own review flagged as aggregate counting. `2b51fcf0` deleted the integration guard, but the spec still ticks that task and cites `OpenBaoTopologyIntegrationTests.cs:208`. The replacement comment at `OpenBaoTopologyIntegrationTests.cs:187-195` names a test, `HexalithMemoriesServerExtensions_...`, that does not exist. The reason given for not executing the model (unreachable cross-repo `AddProject`) no longer holds since `57c65134` (2026-10-18, deterministic source mapping). | files cited | Defer → A1, A9 | Lesson L1: AC evidence must exercise the surface the story changed, not a sibling path that proves the same component shape. |
| F2 | Medium | **The reusable path loses 29.1's per-key allow-lists.** The server sidecar built by `AddHexalithMemoriesSearchIndexServer` gets no Dapr `Config` (`HexalithMemoriesServerExtensions.cs:127-135`). `AddHexalithMemoriesAccessTelemetry` applies one optional `daprConfigurationPath` to both lifecycle and clock (`HexalithMemoriesAccessTelemetryExtensions.cs:39`, `:70`, `:85`). The README sample hands one `access-telemetry-secrets` store to the server, lifecycle and clock (`src/Hexalith.Memories.Aspire/README.md:44-56`). Such a consumer's server and lifecycle sidecars can read `access-telemetry-clock-key`; on the root path that read is denied (403, live matrix). The shape predates 29.2 (`bcfd8401` already shared `daprConfigurationPath`), but 29.2 rewrote this surface and did not carry over the three-config split 29.1 had just built. This conflicts with the epic decision that consumers "do not get broader access" (`epic-29-context.md`). It is mitigated today: no consumer calls `AddHexalithMemoriesAccessTelemetry` (Tenants calls only `AddHexalithMemoriesSearchIndexServer`, `references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs:195`). | files cited | Defer → A2 | L2: when a story generalizes a surface a sibling story just hardened, copy the sibling's boundary checks across. |
| F3 | Medium | **The store-name contract is neither enforced nor forwarded.** Product code needs exactly `access-telemetry-secrets` (`AccessTelemetryOptionsValidator.cs:101`, `Clock/Program.cs:21`), and the server defaults to `secretstore` (`EmbeddingSecretStore.cs:29`). The extensions accept a store of any name and set neither `Memories__SecretStoreName` nor `Clock__SecretStoreName`. The only real consumer passes `memories-secretstore` (`references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs:190-193`) with no override, so embedding-key lookups would target a store that isn't loaded. The mismatch predates Epic 29: the pre-29.2 extension hard-coded `memories-secretstore` (`git show bcfd8401:…ServerExtensions.cs:88`). I have not traced it end to end. | files cited | Defer → A2 | L2 |
| F4 | Medium | **A breaking public-API change shipped as a minor release.** `09a98f1d` (`feat(29-2):`, no `!` or `BREAKING CHANGE:` footer) changed both extension signatures in the packable `Hexalith.Memories.Aspire` package (`IsPackable=true`), and semantic-release published **2.23.0** (from v2.22.1; listed on nuget.org). The 29.2 review accepted the missing footer once Tenants was fixed (`spec-29-2…md:86`). Tenants then had to change its call site three times: `7453ba5b` (2026-08-31, new signature), `b5e9907c` (2026-09-05, reverted because "Published … 2.22.1 still expects secretStoreComponentPath … UseNuGetDeps Standalone builds fail CS1503"), and `5b595d1d` (2026-09-05, pinned 2.25.0). This repeats open Epic 25 and Epic 26 breaking-change items. | commits and tags cited | Accept this instance (the published version can't be rewritten); record it in release notes → A8 | L3: packable public-API changes need an automated breaking-change signal (API baseline or commit-msg check), not reviewer memory. |
| F5 | Medium | **The epic goal holds only for Memories' own AppHost.** The epic says Aspire-hosted services resolve secrets "exclusively" through OpenBao (`epics.md:5543`). The only downstream consumer of the new API still composes `secretstores.local.file` (`references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs:190-193`). This was a deliberate, recorded 29.2 review decision (`spec-29-2…md:86`; DW-711 `done`). DW-711's resolution cites `Program.cs:124-129`, which is now `:189-202`. | files cited | Accept (the scope boundary is Memories-owned topology and the composition surface) and record it in the epic text → A9 | Nothing further: the boundary was explicit. |
| F6 | Medium | **The shipped allow-list is never exercised live.** The fixture always overrides `MEMORIES_DAPR_CONFIG_PATH` with its own hand-written configuration (`AspireIngestionPipelineFixture.cs:1810-1843`; `Program.cs:944`). So the live 403 evidence for the server's clock-key denial proves the fixture's config, not `deploy/dapr/config.yaml`. The structural test checks only that the marker key is present, so adding `access-telemetry-clock-key` to the shipped allow-list would pass every test. | files cited | Defer → A4 | L1 |
| F7 | Medium | **Local developers have no documented way to supply runtime secrets.** `Parameters:openbao-runtime-seeds` defaults to `{}` (`Program.cs:28`) and appears in no doc or README (`rg` over `docs/` and `README.md` finds nothing). Before 29.1, developers used repo-root `secrets.json`. 29.2 rewrote `embedding-providers.md:178-182` to send readers to `openbao.md`, but `openbao.md` has no local-AppHost section. | files cited | Fix now → A3 | Nothing further. |
| F11 | Low | **Sprint status still shows the epic as open.** `epic-29` is `in-progress` (`sprint-status.yaml:507`), although both stories have been `done` since 2026-08-31 (`2b51fcf0`). | file cited | Fix → A9 (no script flag sets epic status) | Nothing further. |

### Diff-scope review (bmad-review lenses, re-checked at HEAD `d9d61d8a`)

| ID | Sev | Finding | Source | This instance | Prevention |
| :--- | :--- | :--- | :--- | :--- | :--- |
| F8 | Medium-low | **The retry loop re-runs a bootstrap that cannot be repeated.** `InitializeOpenBaoWithRetryAsync` retries the whole bootstrap on `HttpRequestException` or a 5-second `TaskCanceledException` (`Program.cs:1331-1363`). If that happens after `POST /v1/sys/init` has succeeded, the next attempt sees `initialized=true` and throws "already initialized outside its AppHost readiness gate" (`OpenBaoInitializer.cs:62-66`). That stops the AppHost with a misleading cause, which is relevant on the slow CI runners seen in F13. | files cited | Defer → A5 | Nothing further. |
| F9 | Low | **The dev OpenBao pin has drifted from production, and there is no single source of truth.** `OpenBaoDevelopmentProfile.cs:17-18` pins 2.6.0 and says "used by production". CI, tools and the evidence validators have pinned 2.6.4 since `1624f028` (2026-10-04) (`ci.yml:20`, `validate-production-deployment-evidence.ps1:149`). `docs/operations/openbao.md:24` (2.6.4) contradicts `:56` (2.6.0). The KV prefix literal appears in 5 places (`Program.cs:793`, `OpenBaoInitializer.cs:22`, both templates, `AspireIngestionPipelineFixture.cs:851`). | files cited | Defer → A6 | Nothing further. |
| F10 | Low | **The three surfaces disagree on who may load the runtime `secretstore`.** The templates and Kubernetes base include `eventstore` (`deploy/dapr/components/secretstore.yaml:36`, `deploy/kubernetes/base/dapr/secretstore.yaml:32`); the root AppHost scopes it to `memories` only (`Program.cs:799`). 29.2 made the templates byte-identical to the Kubernetes base, so the `eventstore` scope (carried over from `secretstores.kubernetes`) now gives EventStore the runtime-prefix token. A test pins `- eventstore`. | files cited | Decision for the Epic 31 owner → A7 | Nothing further. |
| F12 | Low | **The template scope tests match substrings only.** `ShouldContain("- memories")` is also satisfied by `- memories-access-telemetry`, and nothing asserts `memories-mcp` is absent (`DaprComponentTemplateTests.cs`, scope assertions). | file cited | Defer → A4 | Nothing further. |
| F16 | Low | **29.2's review-patch tests were red on every checkout for five days.** At `2b51fcf0` (the commit that set 29.2 `done`), `ReadRepoFile` compared LF needles against CRLF text (`.gitattributes:2` sets `* text=auto eol=crlf`). The fix landed silently in `396f8381` (2026-09-05, "fix(ci): restore Story 28.1 EventStore identity…"). So 29.2 was marked `done` with its own new tests failing on a CRLF checkout. | commits cited | Already fixed | L4: run a story's own new tests on a fresh checkout before `done`. |
| F17 | Low | **Hardening residuals in the AppHost OpenBao code** (still present at HEAD): <br>(a) Only the leaf temp directory is set to 0700; the parent `$TMP/hexalith-memories-dapr` uses default permissions and the leaf name `{appId}-{pid}` is predictable (`OpenBaoProtectedFileSystem.cs:21-31`, `Program.cs:559-563`). <br>(b) Recovery after an OpenBao restart restarts only `*-dapr-cli` resources and silently skips missing ones (`Program.cs:1365-1392`). <br>(c) The 144-hour session guard uses a monotonic delay, so a host suspended for more than a day outlives the 168-hour wall-clock token lifetime (`OpenBaoSessionLifetimeGuard.cs:42`). <br>(d) The disclosure scan skips properties marked `IsSensitive`, which is where the seeds live (`AspireIngestionPipelineFixture.cs:952`). <br>(e) An app id such as `true` is emitted unquoted in YAML `scopes` (`Program.cs:799`, `:826`). <br>(f) Empty seed values are accepted (`OpenBaoSeedInputs.cs:81`). <br>(g) Dev access-telemetry keys are regenerated each process while their labels (`development-key-1`) and the Redis volume persist (`AccessTelemetryDevelopmentSecrets.cs:14,21`). Not traced end to end. | files cited | Defer → A11 (register as DW entries) | Nothing further. |

**Checked and clean** (bmad-review plus my own checks):

- **Product code is provider-neutral:** no OpenBao SDK, HTTP client or vault endpoint in any product project, and access goes through `DaprClient.GetSecretAsync` only. `rg -i "openbao|vault|8200|X-Vault-Token" src` (excluding the AppHost) returned 9 doc-comment hits and one false positive (`EventId = 8200`).
- **No `secretstores.local.file` left in `src/` or `deploy/`.**
- **Root AppHost scopes:** `secretstore` → memories; `access-telemetry-secrets` → memories, lifecycle and clock; MCP gets neither.
- **Per-key allow-lists** match between local and Kubernetes for Server and clock.
- **Ordering:** sidecars wait for OpenBao, their store and the generation gate. Generation-lease exclusivity and stale-install rejection hold.
- **Tokens:** orphan, non-renewable, no default policy, read-only prefix policies; the bootstrap token is revoked and the revocation verified.
- **Production guard:** `EnsureAllowed` permits only Development run mode, and the container is excluded from the manifest.
- **Generated YAML** contains token paths only.
- **Self-hosted caveat:** `secretKeyRef` is caveated (`openbao.md:405-408`), so DW-712 holds.
- **Not re-checked individually:** 15 of 29.1's 19 own review patches (#100, #101, #109 and #113 were re-checked).

### Aggregate views

| ID | View | Observation | Source | This instance | Prevention |
| :--- | :--- | :--- | :--- | :--- | :--- |
| F13 | Escaped defects | **29.1 closed on single-environment local live evidence; CI then needed five stabilization fixes.** 29.1 recorded an NFR7 cold start of 3.245 s and live 6/6 (story:308-311). Two days later, integration-fast run `29798593273` had an OpenBaoTopology timeout (`sprint-status.yaml:670`). Then: <br>- `1d9e9c89` (2026-08-01): "fixture startup never proves the permitted Access Telemetry Clock and Lifecycle Dapr secret components are responsive before their first exact authorization-matrix reads"; NFR7 had "9–10 second passes and 132–192 second failures on ubuntu-latest"; NFR7 moved to the slow/performance lane. <br>- `0095c31e` (2026-08-04): Clock/Lifecycle proxy hangs fanned out to 168 failures. <br>- `6ef83aa6` (2026-08-11): 144 of 147 failures cascaded from one clock-sidecar timeout. <br>- `a9fcb0c5` (2026-08-12): the in-place OpenBao restart rotated the sidecar port while actor proxies stayed stale; 29.1's own review patch had added this restart test without covering actors. <br>- `3ffda8cb` (2026-08-15): a second AppHost collided on fixed sidecar ports. | commits and spec files cited | Already fixed. Integration-fast now requires the `openbao-*` surfaces (`tools/integration-fast-required-surfaces.txt`). | L5: a story that adds live topology evidence closes only when that evidence passes in its CI lane, not only locally. |
| F14 | God-class growth | **Two files keep growing epic after epic.** <br>- `Program.cs`: 1,260 lines at the baseline → 1,532 after 29.1 (+431/−159) → 1,566 at HEAD. 32 static local functions and about 10 responsibilities. 29.1 rightly forbade an unrelated refactor (story:151), so nobody owns the split. <br>- `AspireIngestionPipelineFixture.cs`: 1,620 → 2,243 (29.1) → 3,052 at HEAD (78 methods, about 12 clusters). OpenBao mentions went 0 → 74. The +613 lines between the two stories came mostly from the F13 stabilization (`1d9e9c89` alone +372/−35). The single shared fixture is also why one timeout cascaded into 144–168 failures. <br>- One-type-per-file: `Program.cs:1540`/`:1561` (pre-existing; 29.1 added 4 record parameters) and the 6 types in the fixture. | line counts per `git show <rev>:<path>` | Defer → A11 (register; connects to Epic 27 item 71) | Nothing further. |
| F18 | Duplication map | **The same logic is implemented several times:** <br>- SHA-256 fingerprint ×3: `OpenBaoInitializer.cs:412`, `AspireIngestionPipelineFixture.cs:1247`, `OpenBaoSafetyContractTests.cs:100`. <br>- OpenBao token regex in three different forms: `fixture:118` `(hvs\|hvb)`, `tools/access_telemetry_c1_interchange.py:351` (adds `hvr`), `tools/verify-production-deployment.ps1:253` (adds `hvr\|s\|b\|r` with `{16,}`). The fixture form misses `hvr.` tokens. <br>- Repo-root resolution: 29.1 added a private helper (`AppHostComponentFileOrderingTests.cs:188`) next to the existing `RepositoryRootLocator`, and 29.1's `AppHostOpenBaoConfigurationTests.cs:115` silently falls back while 29.2's helper throws. <br>- Seed-JSON parsing ×2: `AccessTelemetryDevelopmentSecrets.cs:19-44` and `fixture:1090-1111`. <br>- The sidecar×key matrix is encoded twice: `fixture:582-594` and `OpenBaoTopologyIntegrationTests.cs:62-130`. | files cited | Defer → A11 | Nothing further. |
| F19 | Architecture delta | **Clean.** No package or `Directory.Packages.props` change in either range. 29.1 added only `InternalsVisibleTo` to the AppHost csproj; 29.2 added only a Server.Tests → Aspire `ProjectReference`. The Aspire package's dependencies are unchanged. | csproj diffs | Accept | Nothing further. |
| F15 | Pattern divergence | **The two stories followed different governance:** <br>- **Commit types.** `82c92c52` changed only the story file, sprint status and gitlinks but was typed `feat:`, so it cut release v2.13.0. The real implementation `6779f7cb` was typed `fix:` (patch v2.13.1). None of the 29.1 subjects names the story, and none of the four commits has a `Story-Key:`. 29.2's review patches went into `2b51fcf0` "build: sync local changes via /pushall" mixed with Epic 28 and Story 24.9 work. <br>- **Artifacts.** 29.1 carries the full phase ledger (baseline SHAs, runner-derived test deltas, File List reconciliation). The 29.2 spec has no Change Log ledger, File List, test deltas or Dev Agent Record, and its Historical Context Classification and Slice Proof sections were added only after review flagged them. <br>- **Gitlinks.** `82c92c52` and `e6164c8b` moved four `references/*` gitlinks inside 29.1 story commits. <br>- **Test placement.** 12 pure unit tests of AppHost internals are in `IntegrationTests/Fixtures` under `Category=Integration`, so they run only in the Docker lane. 9 of the epic's tests assert on `.cs` source text. | commits and files cited | Accept these instances | L6 (feeds the existing Epic 17, 25, 26 and 27 governance items; see Previous-retro follow-through). |

## Behavior verification

Run 2026-11-02 against HEAD `d9d61d8a`, on WSL2 with Docker and Dapr CLI runtime 1.18.7.

| What | Command | Observed |
| :--- | :--- | :--- |
| Release builds | `dotnet build tests/Hexalith.Memories.{Server,Integration}Tests/….csproj --configuration Release --no-restore -m:1 -v:m -p:NuGetAudit=false` | both 0 warnings, 0 errors |
| Structural (Server.Tests) | `dotnet exec …Server.Tests.dll -class …AppHostOpenBaoConfigurationTests -class …HexalithMemoriesAspireSecretStoreTests -class …OpenBaoPlatformDocumentationTests -class …ProductionDeploymentArtifactsTests -class …DaprComponentTemplateTests` | 42/42 passed |
| Deterministic contracts | `dotnet exec …IntegrationTests.dll -class …OpenBaoGenerationGateTests -class …OpenBaoInitializerTests -class …OpenBaoSafetyContractTests -class …AspireIngestionPipelineFixtureTests` | 78/78 passed |
| **Live topology** (real `openbao:2.6.0` container, root AppHost, Dapr sidecars) | `dotnet exec …IntegrationTests.dll -class …OpenBaoTopologyIntegrationTests -class …AppHostComponentFileOrderingTests` | **8/8 passed in 44.6 s.** Covered: canary reads, the provider boundary, the exact sidecar matrix, in-place and full restart, disclosure, NFR7 cold start under 60 s, and start ordering. The run created the named volumes `hexalith-memories-{redis,falkor}-data`; I removed them afterwards. |
| CI blocking lane | `ci.yml` run `41499404361` @ `d9d61d8a` | success. Integration-fast requires the `openbao-topology`, `openbao-authorization-matrix`, `openbao-sensitive-disclosure`, `openbao-restart-actor-recovery` and `apphost-start-ordering` surfaces. Caveat: the gate asserts presence, not per-test outcome. |
| CI nightly slow lane | `nightly.yml` run `41426434090`, job `125214060793` | failed: 4 of 36. The failures are `EventIngestionPipelineIntegrationTests.PostEventsIngest…`, two `PipelinePersistenceIntegrationTests.RestartTopology…` tests, and `PipelinePersistencePerformanceTests…`. None is an Epic 29 test. MTP does not list passing tests, so the slow-lane passes of `FullTopologyRestart…` and `OpenBaoColdStart…` are inferred from "32 succeeded", not listed. The nightly has failed on every run since at least 2026-10-26. |

**Not exercised:** the `Hexalith.Memories.Aspire` extensions composed against a live secret store (F1); no such harness exists. Also not exercised: the Tenants AppHost consumer, and the standalone self-hosted templates outside Kubernetes.

## Previous-retro follow-through

The previous retrospective is Epic 28's (`epic-28-retro-2026-11-02.md`, written today at 19:51 and still uncommitted). Epic 29's work (2026-07-19 and 2026-08-31) predates both it and the Epic 27 retro (2026-11-01), so none of their items could have landed inside Epic 29, and no commit has landed since the Epic 28 retro (HEAD `d9d61d8a` is 19:18).

Following the rubric, I list every `action_items` entry from an earlier epic that is not `done`: 31 of 79. **No status transition is proposed**, because no item has landing evidence. Where Epic 29 shows a recurrence, I note it as new evidence for keeping the item open.

| # | Selector (`id`, or `epic` + exact `action`) | Status | Landed? Evidence | Proposed |
| ---: | :--- | :--- | :--- | :--- |
| 1 | epic 0: "Strengthen story creation and review checks so historical broad slices are not reused as templates" | `in-progress` | Mixed. 29.1 classified 13 sources, including 4 anti-templates (story:213-229). 29.2 shipped without its classification until review flagged it (`spec-29-2…md:87`). | none |
| 2 | epic 0: "Keep cross-tenant negative validation evidence attached to future scope-sensitive changes" | `in-progress` | Practice followed. 29.1 Task 5 required provider-boundary negative evidence and explicitly disclaimed per-tenant Vault isolation (story:86, :143). | none |
| 3 | epic 17: "Track test counts in the Change Log at each phase (create-story, dev-story, QA gap-closure, review) to stop dev/QA/review count drift and File List omissions" | `in-progress` | Mixed. 29.1 kept runner-derived counts for every phase (story:347-349); 29.2 kept none (F15). | none |
| 4 | epic 18: "Reconcile architecture.md stale anchors against live code: MemoryUnitId is opaque/GUID-derived (not ULID); tests are xunit.v3 3.2.2 (not 2.9.3); routes are minimal-API app.MapX (not Controllers/*Controller.cs); Server Dapr app-id default is memories (not memories-server)" | `open` | No evidence found in Epic 29's scope. | none |
| 5 | epic 21: "Reconcile the consistency inspect opaque-ID contract across docs and API messaging" | `open` | No evidence found in Epic 29's scope. | none |
| 6 | epic 24: "Convert Story 24.5 concurrency and rollout residuals into explicit backlog decisions for case activity summaries, NL retry atomicity, in-flight registry bounds, and rollout marker behavior" | `open` | No evidence found in Epic 29's scope. | none |
| 7 | epic 24: "Validate the committed Memories Grafana dashboard in a live or documented-equivalent Prometheus/Grafana path" | `open` | No evidence found in Epic 29's scope. | none |
| 8 | epic 25: "Add a pre-story verify-epic-AC-against-code step to story creation so planning counts and claims are reconciled before implementation (60 literals, no Client.Rest, double authorization were all false against code)" | `in-progress` | Practice followed in both stories: 29.1 revalidated its draft against code and tests (story:293), and 29.2's Code Map re-verified its anchors. Not a gate. | none |
| 9 | epic 25: "Add a submodule-pointer scope guard on the commit/CI lane so a story excluding submodule edits cannot advance root submodule pointers (25.3 8e92fe7; 25.4 94eb4c8/376096d)" | `open` | **Not landed, and Epic 29 shows it recurring.** `82c92c52` and `e6164c8b` moved the `references/Hexalith.{Builds,EventStore,FrontComposer,Tenants}` gitlinks inside 29.1 story commits (F15). | none (add Epic 29 as evidence) |
| 10 | epic 25: "Carry a BREAKING CHANGE footer onto the Epic 25 release PR for the 25.3 TraverseAsync reorder and the 25.4 api/v1 plus CLR renames before semantic-release runs" | `open` | **Not landed, and Epic 29 shows it recurring:** `09a98f1d` shipped as minor `v2.23.0` (F4). | none |
| 11 | epic 26: "Establish an executable operational-review entry gate that requires realistic execution evidence, exact end-state assertions, fail-closed behavior, complete artifact inventory, and zero unapproved skips before review" | `open` | **Not landed, and Epic 29 shows it recurring:** 29.2 went to review with no execution of its surface (F1), and 29.1 closed on local-only live evidence (F13). | none |
| 12 | epic 26: "Repair Epic 26 traceability so the epic context includes Stories 26.6 and 26.7 and canonical story, frontmatter, sprint-status, and action-ledger records agree" | `open` | No evidence found in Epic 29's scope. | none |
| 13 | epic 26: "Complete the carried repository-governance controls: enforce or formally accept root line-ending policy and reject or explicitly annotate undeclared root-submodule pointer changes" | `open` | **Not landed, and Epic 29 shows it recurring:** CRLF/LF needles kept 29.2's tests red until `396f8381` (F16), and gitlink drift appears in 29.1 commits (item 9). | none |
| 14 | epic 26: "Preserve the Epic 25 breaking-change obligation by recording the api/v1, CLR rename, and TraverseAsync changes with the required breaking-change signal before semantic release" | `open` | **Not landed, and Epic 29 shows it recurring** (F4). | none |
| 15 | epic 26: "Reassess the eight accepted integration skips, representative large-restore boundary proof, and deployment-hardening residuals so each retains an owner, disposition, and executable reopen trigger" | `open` | No new evidence. Epic 29 added no skips; the live classes ran 8/8 with 0 skipped. | none |
| 16 | epic 27: "Review the A41 accepted-debt disposition (DW-17) and the parked Production access-telemetry qualification entry (DW-730) by 2027-05-01, or earlier if a Production deployment path enables lifecycle writes" | `open` | No evidence found. The Epic 27 retro was written 2026-11-01, after Epic 29's work. | none |
| 17 | `epic-27-retro-item-65-correct-the-dw-17-accepted-debt-record-a` | `open` | No evidence found (written after Epic 29). | none |
| 18 | `epic-27-retro-item-66-add-a-dated-2026-11-01-correction-to-adr` | `open` | No evidence found (written after Epic 29). | none |
| 19 | `epic-27-retro-item-67-append-a-pre-enablement-defect-register` | `open` | No evidence found. Note: its "per-app OpenBao tokens" element concerns the deployed platform, not Epic 29's AppHost tokens. | none |
| 20 | `epic-27-retro-item-68-move-the-parked-access-telemetry-tooling` | `open` | No evidence found (written after Epic 29). | none |
| 21 | `epic-27-retro-item-69-reject-story-number-only-commit-subjects` | `open` | No evidence found. Epic 29 shows the opposite failure: 29.1 subjects carry no story reference at all, and the types are wrong (F15). | none |
| 22 | `epic-27-retro-item-70-amend-lesson-l15-to-date-the-reference-f` | `open` | No evidence found (written after Epic 29). | none |
| 23 | `epic-27-retro-item-71-triage-the-two-out-of-epic-program-cs-ob` | `open` | No evidence found. Epic 29 adds `Program.cs` growth evidence for the triage (F14). | none |
| 24 | `epic-28-retro-item-72-make-the-story-28-1-eventstore-apphost-r` | `open` | No evidence found (written today, nothing landed since). | none |
| 25 | `epic-28-retro-item-73-fix-integrationstubclosureguardtests-so` | `open` | No evidence found (written today). | none |
| 26 | `epic-28-retro-item-74-reconcile-epic-28-records-with-the-as-bu` | `open` | No evidence found (written today). | none |
| 27 | `epic-28-retro-item-75-decide-the-eventstore-identity-policy-ex` | `open` | No evidence found (written today). | none |
| 28 | `epic-28-retro-item-76-route-dw-713-create-the-follow-up-story` | `open` | No evidence found (written today). | none |
| 29 | `epic-28-retro-item-77-retire-the-superseded-eventstore-proof-f` | `open` | No evidence found (written today). | none |
| 30 | `epic-28-retro-item-78-add-fixtures-for-the-spec-artifact-fallb` | `open` | No evidence found (written today). | none |
| 31 | `epic-28-retro-item-79-record-the-epic-28-process-lessons-super` | `open` | No evidence found. Epic 29 repeats one of its lessons: 29.2's review patches also rode in the `2b51fcf0` sync commit. | none |

## Action items

All are **proposed**; none was applied by this retrospective. Remediation goes to the normal dev loop, and spec reconciliations wait for a human to apply them.

| ID | Action | Owner | Kind | Findings |
| :--- | :--- | :--- | :--- | :--- |
| A1 | Add an executable Aspire model test for `Hexalith.Memories.Aspire` that composes both extensions with vault-typed secret-store components and asserts per-resource references, `WaitFor` and sidecar `Config`. This replaces the source-text occurrence counts. `57c65134` removed the reason given for infeasibility. | Murat, Amelia | Remediation | F1 |
| A2 | Carry 29.1's per-sidecar boundary into the reusable extensions: <br>- give the server sidecar a Dapr configuration; <br>- split the lifecycle and clock configurations; <br>- forward or validate the secret-store names (`Memories__SecretStoreName`, `Clock__SecretStoreName`); <br>- fix the README sample so no sidecar can read the clock signing key. | Amelia (Winston decides) | Remediation | F2, F3 |
| A3 | Document local secret supply for the root AppHost: the `openbao-runtime-seeds` and `openbao-access-telemetry-seeds` parameter format, user-secrets usage, and what to do with an orphaned repo-root `secrets.json`. Add a local-AppHost section to `docs/operations/openbao.md`. | Paige | Remediation (docs) | F7 |
| A4 | Exercise the shipped `deploy/dapr/config.yaml` allow-list in the live matrix, or pin its exact key set structurally. Make the template scope tests exact, including the absence of `memories-mcp`. | Murat | Remediation | F6, F12 |
| A5 | Make the OpenBao bootstrap retry safe: retry only failures before init; treat a failure after `/v1/sys/init` as a generation teardown with an accurate error. | Amelia | Remediation | F8 |
| A6 | Give the OpenBao image pin and the KV prefixes one source of truth across the AppHost, CI, tools and docs. Resolve the 2.6.0/2.6.4 split and the `openbao.md:24` vs `:56` contradiction **without** changing PG-ONPREM-2 production-profile inputs. | Winston | Remediation | F9 |
| A7 | Decide whether EventStore belongs in the runtime `secretstore` scope (the templates and Kubernetes base say yes; the root AppHost says no), and route the decision to Epic 31, which owns the deployed platform. | Winston, Jérôme Piquot | Decision | F10 |
| A8 | Add an automated breaking-change signal for packable public APIs, such as a public-API baseline or API-compat check on `Hexalith.Memories.Aspire` and the other packable libraries. Record `v2.23.0` as an unsignalled source-breaking change in the release notes or CHANGELOG. This lands the open Epic 25 and 26 breaking-change items rather than adding a parallel one. | Jérôme Piquot, Amelia | Remediation and process | F4 |
| A9 | Reconcile Epic 29's records: <br>- move `epic-29` to `done` (no script flag exists); <br>- correct spec-29-2's ticked `OpenBaoTopologyIntegrationTests` task and its `:208` citation, and the stale test name in the comment at `OpenBaoTopologyIntegrationTests.cs:187`; <br>- state in `epics.md` Epic 29 that "exclusively OpenBao" binds Memories-owned topology, and that the Tenants consumer composing `secretstores.local.file` is an accepted deviation; <br>- refresh DW-711's resolution anchor. | Paige, John | Spec reconciliation | F1, F5, F11 |
| A10 | Record the Epic 29 process lessons (L1–L6 below) and wire L5 into the review gate: a story adding live-topology evidence closes on a passing CI-lane run, not a local run. Quick-dev `spec-` stories carry the same ledger (File List, runner-derived test deltas) as create-story artifacts. Review patches land in a story-scoped commit, not a `/pushall` sync. | John, Murat | Process | F13, F15, F16 |
| A11 | Register the remaining residuals as DW entries, each with an owner and a reopen trigger: <br>- the seven F17 hardening items; <br>- the F18 duplicates (fingerprint ×3; token regex ×3, including the missing `hvr.` form; repo-root helpers; seed parsing; the matrix encoded twice); <br>- the F14 split candidates (`Program.cs`, `AspireIngestionPipelineFixture.cs`), linked to Epic 27 item 71. | Amelia | Deferral registration | F14, F17, F18 |

### Process lessons

- **L1:** Acceptance evidence must exercise the surface the story changed. A sibling path proving the same component shape (29.1's root AppHost proving 29.2's extensions) is supporting evidence, not closure (F1, F6).
- **L2:** When a story generalizes a surface a sibling story just hardened, port the sibling's boundary checks (key allow-lists, store names, init gates) and test them on the new path (F2, F3).
- **L3:** Public-API changes to a packable library need an automated breaking-change signal. Reviewer acceptance of a missing footer cost a downstream consumer three call-site flips in five days (F4).
- **L4:** Run the story's own new tests on a fresh CRLF checkout before setting `done` (F16).
- **L5:** Live-topology evidence measured once on a developer workstation (NFR7 3.2 s) is not lane evidence. CI measured 132–192 s and needed five stabilization fixes (F13).
- **L6:** Commit type and scope drive the release. A story-file-only commit typed `feat:` cut v2.13.0, while the feature itself shipped as `fix:` (F15).

## Acceptance verdict

**Machine verdict: accepted-with-open-items** (criteria **declared**, from `epics.md:5541-5600`, judged under the Operational Readiness track rules at `:774-786`). No stories are unfinished.

| Criterion | Met? | Evidence |
| :--- | :--- | :--- |
| 29.1 AC1: pinned, health-checked OpenBao in a safe dev profile; both stores `hashicorp.vault`; separate policies and prefixes | Met | Live 8/8; structural 5/5; `EnsureAllowed` and manifest exclusion checked clean. Open item: the pin has drifted since (F9). |
| 29.1 AC2: sidecars wait for initialization and get only their required component; no payloads in local-file or Kubernetes stores | Met (root path) | `AppHostComponentFileOrderingTests` passed live, and the scopes were checked clean. |
| 29.1 AC3: bootstrap through Aspire secret parameters or protected files; no disclosure in source, config, logs or the model | Met, with caveats | Disclosure test passed live. Open items: F17(a) parent-directory permissions and F17(d) the scan's `IsSensitive` gap. |
| 29.1 AC4: reads, cross-prefix denial, health, restart recovery and NFR7 proven without disclosure | Met | Live 8/8 in 44.6 s today. The CI integration-fast required surfaces are green at `d9d61d8a`. NFR7 runs in the nightly slow lane and was not among its failures. When the story closed this was local-only evidence (F13). |
| 29.2 AC1: extensions don't hard-code `local.file`; Server, lifecycle and clock sidecars reference their stores | Met, structurally | Verified in the code (`ServerExtensions.cs:138,145,158`) and by the source-text tests. Open items: no per-key boundary (F2), no name contract (F3), never executed (F1). |
| 29.2 AC2: `GetSecretAsync` only; no OpenBao SDK, HTTP client or credentials in product code | Met | Checked clean (`rg`, Architecture delta F19). |
| 29.2 AC3: templates and docs OpenBao-first; Kubernetes exceptions documented; tests prove both components resolve from OpenBao without disclosure | Met as written | The templates are vault-typed and exceptions are documented in `openbao.md`. Both components are proven live, but only through the root AppHost. Open items: F1, F6, F7. |
| Epic goal: Aspire-hosted services use OpenBao exclusively | Met for Memories-owned topology | The Tenants consumer composes `local.file`, an accepted, recorded deviation (F5). |
| Track rule: maintainer decisions plus concrete evidence | Met | Named CI surfaces, DW-711 and DW-712 records, and release tags. |

**Why open items rather than rejected:** every declared criterion is met by executable evidence on the shipped root topology. The open findings concern the reusable `Hexalith.Memories.Aspire` path, which no consumer currently exercises with access telemetry, plus hardening and verification gaps. Each one is routed to a named action item. No finding blocks a declared criterion.

**Human decision:** none yet. The verdict above is the machine verdict and stands until a human overrides it (see Open questions).

## Open questions

1. **Does "consumer services … do not get broader access" (`epic-29-context.md`) bind the reusable `AddHexalithMemoriesAccessTelemetry` path?** If yes, F2 blocks a declared constraint and the verdict for 29.2 becomes **rejected** until A2 lands. I treated it as an open item because no consumer composes that path and the shipped root topology enforces the boundary live.
2. **F10: should EventStore load the runtime `secretstore`?** The answer changes the Kubernetes base, an Epic 31 and PG-ONPREM-2 profile input. Changing it here would drift the approved profile.
3. **F3: does Tenants' embedded Memories server actually need embedding secrets?** If it does, the name mismatch is a live defect in that AppHost, not a latent one.
4. **Should a v2.23.0 compatibility note be published retroactively (A8)?** Or is the Tenants fix plus the 2.25.0 pin enough history?

