---
type: "retrospective"
epic: "epic-access-telemetry-lifecycle-hardening"
title: "Access Telemetry Lifecycle Hardening retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-27-retro-2026-11-01.md"]
---

# Access Telemetry Lifecycle Hardening retrospective

## epic-27-retro-2026-11-01

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-27-retro-2026-11-01.md`

# Epic 27 Retrospective — Access Telemetry Lifecycle Hardening

## Epic summary

- **Epic:** 27, Access Telemetry Lifecycle Hardening (Operational Readiness track, `mvpReadiness: excluded`).
- **Stories (6, all `done`):** 27.1, 27.2, 27.3, 27.21, 27.22, 27.4. `detect-epic --epic 27` returned
  `story_count: 6`, `pending_stories: []` and retro key `optional`. No unfinished story was retro'd over.
- **Diff range:** `119c0a49^..76c737bf`. The start is 27.1's `baseline_commit` 119c0a49 (2026-07-16); the end is HEAD
  on 2026-11-01. The range holds 617 commits and 33 merges (31 measured). It interleaves Epics 28–30 and other specs,
  so whole-range churn is not Epic 27 churn (see the scoping rule below).
- **Story 27.4's completion criteria** are the owner-approved 2026-11-01 scope reset
  (`_bmad-output/initiative-memories/sprint-change-proposal-2026-11-01.md`, D1–D4). That proposal already contains a
  5-Whys for Story 27.4. This retro reuses it rather than redoing it, and examines the epic-level pattern it does not cover.

### Timeline

| Story | First → last story-file commit | Story-file commits | Artifact size |
| :--- | :--- | ---: | ---: |
| 27.1 decision | 2026-07-16 → 2026-07-17 | 7 | 628 lines |
| 27.2 implementation | 2026-07-17 → 2026-07-18 (CR42–CR46 follow-up closed 2026-08-01) | 5 | 548 lines |
| 27.3 Production adapter | 2026-07-20 → 2026-09-04 | 32 | 1,690 lines |
| 27.21 C1.15 producer | 2026-08-03 → 2026-10-04 | 6 (+6 specs) | 324 lines |
| 27.22 C1.16 producer | 2026-10-04 → 2026-10-06 | 4 (+3 specs) | 490 lines |
| 27.4 close-out | 2026-09-05 → 2026-11-01 | Spec 14: 69 | Spec 14: 1,993 lines; report: 3,195 lines |

Production lifecycle writes have been disabled since `93af830c` (2026-07-18, Story 27.2), which first set
`ACCESS_TELEMETRY_ENABLED=false` in `deploy/`.

### Evidence inventory

| Evidence | Source | State |
| :--- | :--- | :--- |
| Epic spec and binding ACs | `_bmad-output/initiative-memories/archive-v6/epics.md`, from `## Epic 27` to `## Epic 28` | Present. ACs are declared per story; most of the text is dated historical correction. |
| Story files | `27-1-…md`, `27-2-…md`, `27-3-…md`, `27-21-…md`, `27-22-…md` | Present |
| Story 27.4 artifact | No story file exists under the sprint key. Commit `8f96d4b3` (2026-10-21) deleted the 540-line story file and specs 2–13, leaving Spec 14 as the sole artifact. | Spec 14 and the report are present |
| 27.4 evidence report | `tests/27-4-retention-verification-evidence.md` | Present |
| Scope-reset proposal | `sprint-change-proposal-2026-11-01.md` | Present; reused |
| Epic context | `epic-27-context.md` | Present |
| Sprint status | `sprint-status.yaml` :164–174, :469–493, :792 | Present |
| Previous retro | `epic-26-retro-2026-07-16.md` | Present |
| Deferred work | `deferred-work.md` (DW-17, DW-578, DW-730 and others) | Present |
| CI timing | GitHub Actions run 41319333342 (step timings of `test-unit-contract`) | Present |
| Rendered Production manifests | `kubectl kustomize deploy/kubernetes/overlays/production` (1,916 lines) | Rendered by this retro |
| Session logs | None available to this run | **Missing.** Process lessons come from commits, proposals and specs, not from session transcripts. |

### Scoping rule for churn

I ran `git_evidence.py` over the full range with story ids in both the `27.x` and `27-x` forms. Subject attribution is
weak: `27.4` 79 commits, `27.3` 9, `27.21` 4, `27.22` 2, `27.2` 1, `27.1` 0. Many Epic 27 commits do not name a story,
so I scoped Epic 27 churn by path pattern instead
(`access.?telemetry|27-[1234]|27-2[12]|a41|retention|c1.1[56]|pg-?onprem|sole-owner`). That gives 370 paths,
+121,091 / −17,287 lines across non-merge commits.

| Area | Paths | Added | Deleted | Net |
| :--- | ---: | ---: | ---: | ---: |
| `tests/tooling/access_telemetry*` | 47 | 29,973 | 752 | 29,221 |
| `_bmad-output/implementation-artifacts` | 77 | 27,276 | 10,634 | 16,642 |
| `tools/` | 34 | 27,031 | 1,825 | 25,206 |
| `tests/` (.NET) | 38 | 12,770 | 983 | 11,787 |
| `src/` | 138 | 12,699 | 1,145 | 11,554 |
| `docs/` | 9 | 6,157 | 1,852 | 4,305 |
| `_bmad-output/planning-artifacts` | 11 | 3,958 | 5 | 3,953 |
| `deploy/` | 14 | 1,087 | 87 | 1,000 |

### Analysis scope

| Analysis | Scope actually checked |
| :--- | :--- |
| Aggregate views | Inline, by script and grep: size and churn, CI step timing, release triggers, gitlink moves, tool callers, rendered manifests. |
| Spec reconciliation | One delegated reader agent covering the binding ACs of 27.1, 27.2, 27.3 (AC6–AC8 only), 27.21 and 27.22 against HEAD. Story 27.4 is covered by the scope-reset proposal. The agent built and ran nothing. |
| Diff review (`bmad-review`) | Adversarial, edge-case and verification-gap lenses, run in parallel on the 6,635-line diff narrowed to code that loads in every Production Server pod: `Server/Telemetry/AccessTelemetryLifecycle`, `AccessTelemetry.Contracts`, `Program.cs`, `ServiceDefaults` and the Production overlay. **Not reviewed:** the separate lifecycle and clock services (`src/Hexalith.Memories.AccessTelemetry`, `.Clock`; `replicas: 0` in Production), all `tools/` code, and test code. The adversarial lens noted that the composition root and base manifests sat outside the diff; I closed that gap by reading `MemoriesServerServiceCollectionExtensions.cs:535-603` and rendering the overlay. |
| Behavior check | See *Behavior verification*. |

## Findings

Lens findings are unverified reports until checked against the primary source. **Verified** means I re-read the cited
source in this run. **Plausible** means only the lens or agent read it; such findings are routed only to the deferred
pre-enablement register (F-C1), never to a fix-now item.

### A. Aggregate views

**A1 — Effort went to qualifying a capability that Production keeps switched off.** *Verified.* Stories 27.1 and 27.2
delivered and tested the portable lifecycle between 2026-07-16 and 2026-07-18. From 2026-07-18 (`93af830c`) Production
lifecycle writes were disabled, and they never had a consumer. Every later story (27.3, 27.21, 27.22, 27.4;
2026-07-20 → 2026-11-01) qualified that disabled store.

- The qualification tooling now totals 24,198 lines in 34 `tools/` files plus 28,074 lines in 47
  `tests/tooling/access_telemetry*` files, about 52,300 lines. The access-telemetry product code is 11,141 lines
  (`src/Hexalith.Memories.AccessTelemetry*` plus `Server/Telemetry/AccessTelemetryLifecycle`), so the ratio is about
  4.7 to 1.
- `git grep` finds no caller outside `tools/` and `tests/` for `verify_access_telemetry_lifecycle`,
  `access_telemetry_producer_common` or `verify-access-telemetry-c1`. The only exception is
  `access_telemetry_functional_retention`, which `ci.yml` calls.
- The god-module candidate is `tools/verify_access_telemetry_lifecycle.py` (5,662 lines, 127 functions). No
  product-code file exceeds 772 lines (`AccessTelemetryLifecycleActor.cs`).
- Governance mass: 12 sprint-change proposals are about Epic 27 (33 mention it, about 13,900 lines), and 42 numbered
  spec files were created in the range (29 remain).
- **Instance:** accept. The work is historical; its retirement is item 7. **Prevention:** lesson L15 dates the
  reference failure to 2026-10-25 → 2026-11-01, but its own trigger ("remaining work qualifies a capability that is
  disabled in Production") was already true on 2026-07-20. Item 9 amends it.

**A2 — The parked tooling takes 72% of the critical CI job.** *Verified.* In run 41319333342, the access-telemetry
fixture steps of `test-unit-contract` took 1,508 s of the job's 2,102 s:

| Step | Time |
| :--- | ---: |
| C1 producer | 897 s |
| Interchange and HTTPS review | 339 s |
| Lifecycle C1 | 136 s |
| Functional-retention safety | 130 s |
| Owner discovery and descriptor reader | 6 s |

They run on every push for work parked behind DW-730's trigger. DW-730 lists "move to nightly or retire" only as an
unscheduled follow-up. **Instance:** fix now (item 7). **Prevention:** parking a campaign should also park its CI
lanes; add that to L15 (item 9).

**A3 — Opaque `fix:` commits published releases with no product change.** *Verified.*

- 51 non-merge commits in the range are titled `fix: story 27.4` or `fix: 27.4`, plus one each of `fix: story 27.4*`,
  `fix: stoty 27.4` and `fix: submodules and 27.4`.
- `.releaserc.json` uses the default commit analyzer, so each `fix:` triggers a release. Of the 30 releases from
  `v2.29.1` to `v3.0.14`, 12 were triggered by such commits alone: v2.29.1, .3, .4, .5, .6, .8, .10, .11, .12, .13 and
  .15, and v3.0.5.
- 11 of those 12 contain no `src/` or `deploy/` change. For example, `c082f815` → `v2.29.4` and `06662fa7` → `v3.0.5`
  touched only spec or report markdown. Each release carries 10 assets (`gh release view v2.29.4`).
- This violates the repository baseline: CLAUDE.md requires a type that "accurately describes the work" and forbids
  machine-shaped subjects.

**Instance:** accept; published versions cannot be withdrawn. **Prevention:** item 8.

**A4 — Duplicated producer logic.** *Verified, low.* Kubectl-driven collection is implemented three times:
`verify-access-telemetry-c1.ps1` (19 `kubectl` uses), `access_telemetry_producer_common.py` (26) and
`verify_access_telemetry_lifecycle.py` (22). There are also several separate SHA-256 helpers. **Instance:** accept and
fold into the retirement decision (item 7).

### B. Spec-to-implementation reconciliation and Production-live code

**B1 — A configuration key silently disables the Dapr app-token check in Production.** *Verified; all 3 lenses flagged
it.*

- Commit `32fc400e` (2026-09-08, "Isolate Dapr application-token checks from process environment") was a
  test-isolation fix landed with access-telemetry integration test support.
- It made `DaprApplicationTokenMiddleware.ResolveExpectedAppApiToken` (`:107-115`) honor
  `Hexalith:Dapr:ApplicationTokenOverride` in **every** environment. A present but empty value makes the expected token
  blank, and the middleware then calls `next()` without checking (`:47-52`).
- `DaprTokenStartupValidator.cs:24-25` still checks only the `APP_API_TOKEN` environment variable. So a single
  `Hexalith__Dapr__ApplicationTokenOverride=` passes the Production fail-closed startup guard and turns off the check on
  every non-probe route.
- The middleware also walks the whole configuration tree (`AsEnumerable()`, `:79-92`) on every request.
- No test covers Production with the override (`DaprTokenStartupValidatorTests.cs:25,35,45`).

**Instance:** fix now (item 1). **Prevention:** a test-only seam added to shared security middleware needs an
environment guard and a Production negative test in the same change.

**B2 — The A41 accepted-debt record understates what Production telemetry carries.** *Verified.*

- The scope reset made JSON-console/OTLP the only Production access-telemetry route. DW-17's risk statement and the
  runbook (`docs/operations/access-telemetry-lifecycle.md`, "Production access-telemetry retention") describe it as
  carrying "the tenant, user and operation fields of `AccessTelemetryEvent`".
- In fact the search event's typed state carries the raw `query` and `subject` (`SearchEndpoints.cs:129,135`). The ADR
  records this (`adr-27.1-001…md:52-54`), and so does open DW-578 (decision 2026-09-01 "Sanitize before fan-out"), but
  neither DW-17, DW-730 nor the runbook mentions DW-578.
- The built-in JSON console renders `@AuditEvent` through record `ToString()`, so the values are not recoverable there
  (ADR `:49-50`). A destructuring provider an operator adds after following the runbook's routing recipe would serialize
  them.

So this is a disclosure inaccuracy, not a confirmed leak. **Instance:** fix now (item 4). **Prevention:** an
accepted-debt record must list the open DW entries in its own scope.

**B3 — The "disabled" Production overlay still deploys lifecycle infrastructure.** *Verified by rendering the
overlay; adversarial and edge-case lenses.*

- The render includes the `access-telemetry-postgresql` StatefulSet at `replicas: 1`, requesting 4 CPU and 8Gi, with a
  400Gi `data` PVC and a PodDisruptionBudget with `minAvailable: 1`.
- The `access-telemetry-secrets` (`secretstores.hashicorp.vault`) and `access-telemetry-config`
  (`configuration.redis`) Dapr components are scoped to the Server app-id `memories`, with no `ignoreErrors`. The Server
  sidecar's startup therefore depends on the disabled feature's bootstrap secret and KV entries.
- DW-17 compensating control 2 says only "lifecycle `replicas: 0`". That is true for the two Deployments, not for the
  StatefulSet.
- Every release attaches this render as `artifacts/deployment/hexalith-memories-production.yaml` (`.releaserc.json`).

**Instance:** fix now (item 2).

**B4 — One OpenBao token is shared across the Server, lifecycle and clock sidecars.** *Verified for the manifests;
the OpenBao policy scope is plausible only.*

- `access-telemetry-secrets` uses one `vaultToken` from `openbao-access-telemetry-bootstrap` and one KV prefix
  (`hexalith/memories/access-telemetry`), scoped to all three apps.
- The rendered Role `memories-dapr-secret-reader` (bound to SA `memories`) can `get` that secret.
- The clock reads `access-telemetry-clock-key` through the same component; its `allowedSecrets` filters only
  sidecar-mediated reads.
- This is wider than the writer authority in the ADR table (`adr…:157`; reconciliation boundary item 4).

**Instance:** remove the Server's `get` on the secret now with item 2. Per-app tokens go to the DW-730 pre-enablement
register (item 6).

**B5 — ADR 27.1 was never reconciled with the scope reset.** *Verified.*

- `docs/dev/adr-27.1-001-access-telemetry-lifecycle.md` has no 2026-11-01 note (`git log` last touched it on
  2026-10-16), and its top banner still says to "Follow Spec 14".
- Its options table rejects the deployment-owned OpenTelemetry backend ("Rejected: routing is not a repository-owned
  lifecycle") and says raw values sent to an external route expand the privacy boundary "unless sanitization precedes
  export".
- The 2026-11-01 reset adopted exactly that option (operator log/OTLP retention ≤ 7 days) as compensating control 1,
  without the sanitization precondition.

**Instance:** spec reconciliation, proposed (item 5).

**B6 — Disabling the lifecycle also halts purge, contrary to the ADR's rollback design.** *Verified.*

- The ADR rollback row says to "Disable the provider while the Dapr lifecycle service and actor continue expiring
  retained records".
- `AccessTelemetryLifecycleActor.PurgeAsync` (`:307-325`) returns early when `IsPurgeEnabled` (`:371-379`) reads
  `AccessTelemetryLifecycle:Enabled` as false.
- The lifecycle Deployment binds that key to the same ConfigMap value as the Server
  (`access-telemetry-deployments.yaml:69-73`), so the documented rollback switch stops expiry. That is the
  unbounded-retention failure A41 exists to prevent.
- The change arrived in `450445a6` (2026-10-11, "build: sync local changes via /pushall"), with no story or spec.
  `ExistingReminder_Disabled_PreservesDueRecordUntilReenabled` asserts the new behavior.

No retained Production records exist today. **Instance:** defer as a blocking pre-enablement defect (item 6), and
record the contradiction in the ADR (item 5).

**B7 — No test checks that the disabled path is inert.** *Verified by grep; verification-gap lens.*

- `MemoriesServerServiceCollectionExtensions.cs:565-570` is the only guard that keeps the lifecycle provider, queue,
  Dapr clients and three hosted services out of a disabled Production pod.
- No test builds the Production composition with lifecycle disabled, or with `Enabled=true` and the profile hash
  `unproven`. `AccessTelemetryLifecycleRegistrationTests` covers only `Enabled=true` in `Qualification`.
- The always-registered `access-telemetry-lifecycle` health check (`:559-563`, tag `lifecycle`) has no C# test of its
  tags or its disabled mapping. Today the disabled state maps to `NoData`, reported as Healthy with the text "no data in
  the bounded window", which reads the same as enabled-but-idle.

DW-17's compensating controls rely on this path. **Instance:** fix now (item 3).

**B8 — Production disable markers cite a closed story.** *Verified.*
`deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml:2,9,20,31` say
`disabled-pending-story-27-3` and "Story 27.3 pending", but 27.3 is `done` and the real gate is DW-730. **Instance:**
fix now with item 2.

**B9 — Planning text has drifted from the as-built state.** *Verified by the agent, low.*

- `epics.md` (Story 27.22 block) still says 27.22 is `backlog` and that "no live execution occurred".
- Story 27.3 AC6 still describes vault-Component substitution that commit `8a5fa3c6` replaced; DW-721 is open for that.
- The `access-telemetry-store.yaml:1` comment still names PG-ONPREM-1, while the tests assert PG2.

**Instance:** spec reconciliation, proposed (item 5).

**B10 — A Story 27.2 task is ticked without being implemented.** *Verified.*

- `27-2-…md:47` ticks "[x] Give this provider an isolated Information-level filter for `AccessTelemetryCategory`", and
  `:83` ticks tests for the "provider filter". The ADR requires the filter too (`adr…:372`).
- `src/` has no `AddFilter` for the lifecycle provider, only `[ProviderAlias("AccessTelemetryLifecycle")]`.
  `appsettings*.json` has no `Logging:AccessTelemetryLifecycle` entry, and no test references the alias.
- As a result, the lifecycle copy and the console audit stream share one category rule. Lowering console verbosity
  would silently drop lifecycle records. This only has an effect when the lifecycle is enabled.

**Instance:** defer to the DW-730 register (item 6). **Prevention:** a ticked task box and a story's "review passed"
proved nothing here. Lesson in item 9.

**B11 — The options binder can crash a disabled pod.** *Verified, low.* `AddAccessTelemetryLifecycle` binds the whole
section with `Get<AccessTelemetryOptions>()` (`:537-539`) before checking `Enabled`. An unconvertible value, such as
`ACCESS_TELEMETRY_ENABLED=0` or a malformed `AccessTelemetryLifecycle__*` TimeSpan, throws at startup even though the
feature is off. **Instance:** fix now with item 3 (read `Enabled` first).

**Story-by-story AC status (delegated reconciliation, re-read where cited above):**

| Story | Binding ACs | Status |
| :--- | :--- | :--- |
| 27.1 | 3 | All met (ADR sections and `AccessTelemetryRetentionDecisionTests`). |
| 27.2 | 4 | AC2 met, with the caveat that Production rules key on the literal environment name `Production`. AC1 partially met (B6, B10). AC3 partially met: CR42–CR46 were closed 2026-08-01 by executed tests, but all are in-process with fake time and none goes through Dapr. AC4 met in-process. |
| 27.3 | AC6–AC8 | Met on their 2026-07-29 / 2026-09-01 evidence. AC6's binding text is stale (DW-721). AC7 and AC8 predate later adapter changes (`9df04713`, `d83611c2`, `f6b60d5a`); CI still runs those lanes. |
| 27.21 | 1 | Met on the historical PG1 capture (packet SHA-256 recorded). |
| 27.22 | 3 | AC2 met offline (`gate_c1_16_test.py`). AC1 not verifiable from the repo: the evidence is under `/home/administrator/evidence/`. AC3 partially met: the in-repo linkage tool refuses with `session-attribution-ambiguous`, and the accepted linkage came from a `/tmp` observer script. |
| 27.4 | Reset checkpoints | Met: functional run `0673d503…` (TRX 1/1), runbook, A41 disposition. B2 and B3 show the disposition's risk and control text is inaccurate. |

### C. Enabled-path defects (pre-enablement register)

**C1 — Defects that only matter once lifecycle writes are enabled.** *Plausible (lens or agent reports, not each
re-verified).* They need a home that the DW-730 reopen trigger will surface:

- `AccessTelemetryLifecycleStatus.RecordActivity` / `Publish` read-modify-write can overwrite a terminal Unhealthy state
  with Healthy (`:33-69`; adversarial and edge-case lenses).
- A heartbeat terminal decision clears neither the sanitizer nor delivery (`AccessTelemetryHeartbeatWorker.cs:51-62`).
- One transient absent `retentionSeconds` read after the first validation becomes a permanent terminal state
  (`AccessTelemetryLifecycleBootstrapService.cs:44-79`).
- In the delivery worker, `RemoveWhere` / `PeekBatch` run outside the guarded try, so a fault can stop the host under
  `StopHost` (`AccessTelemetryDeliveryWorker.cs:58-84`; three lenses).
- The logger's catch-all is never exercised by a test (`AccessTelemetryLifecycleLogger.cs:141`).
- Future clock skew marks the whole processor Unhealthy and poisons later batches (`AccessTelemetryLifecycleProcessor`
  `:102-110`; reconciliation item 2).
- The first failing record rejects the rest of the batch (actor `:164-168`).
- `ClockRefreshInterval` and `ClockEvidenceLifetime` are validated but unused, so every batch makes its own attest call.
- The retention configuration store uses the Server's own `redis-secret`, so the writer can rewrite its own retention.
- The validator keys Production rules on the literal name `Production`.
- A non-base64 `AttestationVerificationKey` passes validation.
- The Dapr `HttpClient` timeout (100 s default) exceeds the 30 s writer lease.
- Qualification accounting, gate and runner code is registered on the Production path
  (`MemoriesServerServiceCollectionExtensions.cs:544-548`).
- Records left after the 5 s shutdown flush are dropped without being counted.
- Health states, the `expired` state and the purge-cohort checkpoint diverge from the ADR (reconciliation items 6, 7
  and 9). The physical-reclamation evidence endpoint sits inside the app API (item 10).
- B6, B10 and the B4 per-app tokens also belong in this register.

**Instance:** defer (item 6).

### D. Deferred-work ledger orbiting the parked campaign

**D1 — Open entries that predate the reset are not linked to DW-730.** *Verified.* These open entries are
pre-enablement or campaign-specific but are not linked from DW-730:

- DW-578 (privacy fan-out), DW-587 (actor split-brain), DW-593 (clock egress), DW-596 (pre-enablement hardening),
  DW-599 (test double in the product assembly), DW-645, DW-687 and DW-721.
- Seven `27.21-C1.15-*` entries.

The reset's own pre-mortem worried about residuals "for later stories to orbit". **Instance:** fix now as a ledger
batch (item 6).

### E. Out-of-epic observations (routed, not Epic 27 findings)

- `Program.cs:22-27`: the Development route-catalog bootstrap compiles into every Production build, because
  `HEXALITH_DEVELOPMENT_CATALOG_SOURCE` is always defined at EventStore ≥ 3.129.0. It is guarded only by configuration.
  Introduced by `7efa9f97` (2026-10-31). *Plausible.*
- `Program.cs:69-72`: `Dapr:DeclarativeSubscriptions=true` with no shipped Subscription manifests leaves
  `/dapr/subscribe` unmapped. From `5e4b078a` (2026-10-15). *Plausible.*

**Instance:** route to the owning work (item 10).

## Behavior verification

- **Not exercised end to end by this retro.** The sandbox blocks socket binding (`dotnet test` fails with
  SocketException 13), so the Server cannot be started here. I did not touch the reachable live cluster
  (`jpiquot@local`), because applying the Production overlay is an unauthorized mutation of a live environment.
- **Deployment shape was exercised:** `kubectl kustomize deploy/kubernetes/overlays/production` rendered 1,916 lines.
  Observed: the lifecycle Deployments are at `replicas: 0`, and the B3 and B4 facts above hold.
- **Recorded runtime evidence relied on:** Story 27.4 functional run `0673d50339f4e1058c26e3a9b2d680a2` (2026-10-25;
  real Dapr 1.18.1 and PostgreSQL 18.6; Development; one writer; 3600 s; logical expiry only), as quoted in
  `sprint-change-proposal-2026-11-01.md` §1 and §6.
- **CI for the reset commit `76c737bf`:** run 41327788865 was still `in_progress` when this retro was written. Most
  jobs had passed, and `integration-fast` and `test-unit-contract` were still running.

## Previous-retro follow-through

This covers the Epic 26 retro (`epic-26-retro-2026-07-16.md`). Every outstanding Epic 26 entry in `sprint-status.yaml`
is a legacy item without an `id`, so each selector is `epic: 26` plus the exact `action` text. Epic 26 item 1 (the
benchmark closure blocker) is not in the outstanding list.

| Selector (`epic: 26`, exact action) | Landed? | Evidence | Status it argues for |
| :--- | :--- | :--- | :--- |
| "Establish an executable operational-review entry gate that requires realistic execution evidence, exact end-state assertions, fail-closed behavior, complete artifact inventory, and zero unapproved skips before review" | **No** | `tools/check-story-review-readiness.py` checks File List, ledger and status agreement (`sprint-status.yaml:766`), not executed realistic evidence. DW-632 (open) says the readiness gate still lacks an executed C0 receipt. Story 27.3, an operational story, hit exactly this failure: C0 was reopened on 2026-08-01 after the review-readiness blockers proposal. B10 is a further miss. | none (stays `open`) |
| "Repair Epic 26 traceability so the epic context includes Stories 26.6 and 26.7 and canonical story, frontmatter, sprint-status, and action-ledger records agree" | **No evidence found** | `grep "26\.6\|26\.7" epic-26-context.md` finds nothing | none |
| "Complete the carried repository-governance controls: enforce or formally accept root line-ending policy and reject or explicitly annotate undeclared root-submodule pointer changes" | **Half** | The line-ending half landed in `c72a1ae2` (2026-07-16, "build: establish repository line-ending policy"; `.gitattributes`). The submodule half did not: there is no guard in `tools/` or `.githooks/`, and 20 Epic 27 commits moved root gitlinks, often unrelated ones. Examples: `5d0cbefe` "update status to ready-for-dev…" moved McpCli and Tenants; `017a3723` "fix: story 27.4" moved six submodules. | `in-progress` (proposal) |
| "Preserve the Epic 25 breaking-change obligation by recording the api/v1, CLR rename, and TraverseAsync changes with the required breaking-change signal before semantic release" | **Partial** | `v2.0.0` (2026-07-11) shipped from `30dab926`, whose `BREAKING CHANGE:` footer names only `TraverseAsync`. No evidence found for the `/api/v1` and CLR-rename signals. The majors have since moved on to `v3.0.0` (2026-10-27). | none (human decision: moot or still owed; Open question 5) |
| "Reassess the eight accepted integration skips, representative large-restore boundary proof, and deployment-hardening residuals so each retains an owner, disposition, and executable reopen trigger" | **No evidence found** | No artifact names the eight skips' re-assessment | none |

The Epic 25 item "Add a submodule-pointer scope guard on the commit/CI lane…" (`epic: 25`) is also still `open`, with
the same evidence as row 3.

**Transitions written:** none. The only proposal is `in-progress` for the Epic 26 governance-controls item. It is
written only if the user confirms it.

## Action items

All items are proposed. Code and document fixes run through the normal dev loop; nothing below was applied by this
retrospective. Items 4 and 5 are spec and debt-record reconciliations awaiting human application.

| # | Action | Owner | Kind | Source |
| ---: | :--- | :--- | :--- | :--- |
| 1 | Honor `Hexalith:Dapr:ApplicationTokenOverride` only outside Production: ignore it, or fail startup in Production when present. Resolve it once at construction instead of an `AsEnumerable()` walk per request. Add a `DaprTokenStartupValidator` Production-with-override negative test. | Amelia | Fix now (security) | B1 |
| 2 | Make the Production overlay inert for the disabled lifecycle. Scale or exclude the `access-telemetry-postgresql` StatefulSet, PDB and PVC. Remove `memories` from the `access-telemetry-secrets` and `access-telemetry-config` scopes, and remove the Server Role's `get` on `openbao-access-telemetry-bootstrap`. Re-key the `disabled-pending-story-27-3` markers to DW-730. Add rendered-manifest assertions. | Amelia, Winston | Fix now (deployment) | B3, B4, B8 |
| 3 | Add a composition test for two Production cases: lifecycle disabled, and `Enabled=true` with profile hash `unproven`. Assert that no lifecycle provider, queue, Dapr client or hosted service is registered. Pin the health-check tags to `["lifecycle"]` and give the disabled state its own Healthy message. Read `Enabled` before binding the full options section. | Murat | Fix now (test) | B7, B11 |
| 4 | Correct the DW-17 accepted-debt record and the runbook's "Production access-telemetry retention" section. The route's typed state carries the raw search `query` and `subject`; built-in console/OTLP stringify it, but destructuring providers do not. Link DW-578. Correct control 2: only the lifecycle Deployments run at 0 replicas until item 2 lands. | Jérôme Piquot | Debt-record reconciliation (proposed) | B2, B3 |
| 5 | Add a dated 2026-11-01 correction to ADR 27.1. Retire the Spec 14 banner. Record that the rejected OTel-backend option is now the Production control under DW-17, with its sanitization precondition (DW-578). Record the rollback/purge contradiction (B6). Refresh the `epics.md` Story 27.22 status lines, the Story 27.3 AC6 text (DW-721) and the `access-telemetry-store.yaml` profile comment. | Winston, Paige | Spec reconciliation (proposed) | B5, B6, B9 |
| 6 | Append a pre-enablement defect register to DW-730 that blocks its reopen. It holds B6 (purge halts on disable, `450445a6`), B10 (missing provider filter), the B4 per-app tokens and every C1 item. Link or close-as-parked DW-578, 587, 593, 596, 599, 645, 687, 721 and the seven `27.21-C1.15-*` entries into DW-730. | Jérôme Piquot, Winston | Defer and ledger hygiene | B4, B6, B10, C1, D1 |
| 7 | Move the parked access-telemetry tooling lanes out of PR CI: nightly, or path-filtered to `tools/*access_telemetry*` and `tests/tooling/access_telemetry*`. Today they take 1,508 s of `test-unit-contract`'s 2,102 s. Keep the `ACCESS_TELEMETRY_ENABLED=false` and `replicas: 0` pins in PR CI. Decide retire vs keep for the roughly 52,300 lines of tooling. | Murat, Amelia | Fix now (CI cost) | A1, A2, A4 |
| 8 | Reject non-descriptive story-number-only subjects (for example `fix: story 27.4`) in the pinned commitlint configuration. Require docs/spec/report-only changes to use a non-releasing type (`docs:` or `chore:`). | Amelia, John | Prevention (release hygiene) | A3 |
| 9 | Amend lesson L15. The reference failure started 2026-07-18/20, not 2026-10-25. At story creation, ask whether a Production consumer exists, and treat a story for a capability disabled in Production as qualification work, not delivery. Parking a campaign also parks its CI lanes. Add a lesson that ticked task boxes and binding AC text are claims until re-derived (B10, B9). | John, Amelia | Process lesson | A1, A2, B9, B10 |
| 10 | Triage the two out-of-epic `Program.cs` observations (Development catalog bootstrap compiled into Production; declarative subscriptions with no manifests) with their owning work. | Amelia | Route | E |

## Acceptance verdict

**Machine verdict: `accepted-with-open-items`** (criteria: **declared**).

- **Completeness:** all 6 stories are `done`, and `pending_stories` is empty.
- **Criteria:**
  - Stories 27.1, 27.21 and 27.4 (reset checkpoints) meet their declared ACs on the evidence above.
  - Stories 27.2, 27.3 and 27.22 meet their ACs with recorded partial points: in-process-only proof, stale binding
    text, and evidence that lives outside the repository. None of these contradicts the owner-approved scope.
  - The epic goal's Production clause ("configure and verify a bounded lifecycle … through one explicitly owned
    write-only sink/store") is not delivered in Production. The owner accepted that explicitly as debt (DW-17, review
    2027-05-01, trigger-bound DW-730), so it is an accepted deviation, not a silent gap.
- **Open items:**
  - Items 1–4 are fix-now and change Production-facing facts: an app-token bypass (B1), an inaccurate debt record (B2,
    B3) and a non-inert disabled overlay (B3).
  - None invalidates a story's delivered behavior, so they are tracked open items rather than a rejection. B1 came from
    a test-isolation commit in the epic window, not a story AC.
- **Human override:** none recorded. The verdict is the machine verdict until the owner says otherwise.

## Open questions

1. Is `Hexalith:Dapr:ApplicationTokenOverride` set in any real deployment or Platform composition? A yes turns B1 from
   a latent bypass into a live one.
2. Does any operator log pipeline use a destructuring provider (for example Serilog) for `AccessTelemetryCategory`? A
   yes turns B2 from a disclosure inaccuracy into a live raw-query exposure, and makes DW-578 urgent.
3. Has the Production overlay been applied to any cluster? If so, the 4-CPU / 8Gi / 400Gi PostgreSQL and its PDB are
   running now (B3).
4. Retire or keep the roughly 52,300 lines of parked qualification tooling (item 7)? DW-730 says re-plan "from
   scratch" on reopen and calls the prior preparation "anti-template". That argues for retirement over keeping it in CI.
5. Is the Epic 25/26 breaking-change obligation moot after `v2.0.0` and `v3.0.0`, or are the `/api/v1` and CLR-rename
   signals still owed?
6. Session logs were unavailable, so I could not tell why `450445a6` ("sync local changes via /pushall") changed purge
   semantics with no story behind it.

