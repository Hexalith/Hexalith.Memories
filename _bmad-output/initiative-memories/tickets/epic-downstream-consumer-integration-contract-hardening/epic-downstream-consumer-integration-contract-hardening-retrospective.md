---
type: "retrospective"
epic: "epic-downstream-consumer-integration-contract-hardening"
title: "Downstream Consumer Integration Contract Hardening retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-18-retro-2026-06-25.md"]
---

# Downstream Consumer Integration Contract Hardening retrospective

## epic-18-retro-2026-06-25

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-18-retro-2026-06-25.md`

# Epic 18 Retrospective: Downstream Consumer Integration Contract Hardening

Project: Hexalith.Memories
Facilitator: Amelia (Senior Software Engineer)
Project Lead: Jerome
Recorded: 2026-06-25
Status: Complete
Mode: Autonomous (YOLO) — facilitated retrospective synthesised from `sprint-status.yaml`, the eight Epic 18 story records (18.1–18.8) and their senior-review / QA-automation follow-ups, the Epic 17 retrospective, the `MEM-1…MEM-7` ledger in `deferred-work.md`, the two chartering sprint change proposals (2026-05-27 Parties consumer integration; 2026-06-24 cross-module Dapr event intake), `epics.md`, `architecture.md`, `prd.md`, and `project-context.md`.
Source evidence: `sprint-status.yaml`; stories 18.1–18.8; `deferred-work.md` (entries `MEM-1`…`MEM-7`, `MEM-2-ASPIRATE`, `MEM-3-OPENAPI`); `epic-17-retro-2026-06-24.md`; the published contract docs (`docs/dev/public-surface-stability.md`, `docs/operations/deployment-configuration.md`, `docs/operations/route-surface.md`, `docs/dev/ingest-contract.md`, `docs/dev/experimental-apis.md`, `docs/dev/memory-unit-id-stability.md`, `docs/dev/client-mockability.md`, `docs/dev/eventstore-integration.md`); Epic 18 definition in `epics.md` (lines 3429–3677); Architecture Decision D9.

---

## Epic Review

Epic 18 hardened the integration contract between Hexalith.Memories and its first external consumer — the `Hexalith.Parties` project — by closing seven cross-repository asks (`MEM-1 … MEM-7`) raised during the Parties `bmad-correct-course` intake on 2026-05-27, plus a cross-module Dapr event-intake contract added by the 2026-06-24 sprint change proposal. It is an Engineering / Operational Readiness Track epic and is explicitly **not** counted toward MVP product readiness. Seven of the eight stories shipped as documentation + drift-guard tests; only Story 18.4 changed the public client contract, and it was the single semantic-release-sensitive `feat` in the epic.

Completed stories (8 of 8, all `done`):

- 18.1 AppHost Project-Resolution Guard and Public-Surface Stability Contract (MEM-1)
- 18.2 Deployment Configuration Contract Publication (MEM-2)
- 18.3 Invocable Route and Operation Surface Publication (MEM-3)
- 18.4 Stable Ingest Contract with Explicit Idempotency Token and Atomic Dedup (MEM-4) — additive `feat`, release-timing sensitive
- 18.5 Source-URI-Keyed Memory-Unit Lookup Endpoint (MEM-5)
- 18.6 MemoryUnitId Stability Contract (MEM-6)
- 18.7 MemoriesClient Mockability Stability Contract (MEM-7)
- 18.8 Cross-Module Dapr Event Intake Contract and Verification (SCP 2026-06-24)

Amelia (Senior Software Engineer): "Epic 18 is complete from a story perspective. All eight stories are `done`, every `MEM-n` ask is ledgered `resolved` in `deferred-work.md` with an `Evidence:` line, and the one release action — landing 18.4's additive `feat` before Parties pins the SDK — is the only thing standing between us and a fully-consumable contract. The honest caveat is that the heaviest concurrency proof (a real two-thread Redis race) and the Dapr-sidecar smoke test run in an Aspire/Testcontainers lane this sandbox can't execute, so those remain deferred rather than green-here."

John (Product Manager): "The product result is that Parties — and every future Hexalith module — now has a documented, race-safe, machine-verifiable contract instead of guesses. They can drop the `HXL001` suppression, pass an idempotency token, resolve a memory unit by source URI instead of hoping it lands in a search's top hits, mock the client against a guaranteed seam, and author a Dapr ACL against real operation paths rather than a `/process` placeholder that never existed."

Winston (System Architect): "The architecture result is that we hardened the consumer boundary without inflating it. We added exactly one new public client method (the source-URI lookup) and one additive ingest overload. We did **not** add an `IMemoriesClient` interface — D9 held. The atomic dedup reservation went in behind a new internal seam (`IngestDedupReservation`) rather than mutating `IPreflightDedupStore`'s public surface. Most of the epic was making the existing surface legible and guaranteed, not growing it."

Murat (Test Architect): "The quality result is that every published contract is tied to code by a content-asserting drift-guard test — not a markdown linter, not prose. The pattern matured story over story, from a compile-time/reflection guard in 18.1 to a source-derived route tie with a count check in 18.3. The guards earned their keep: they failed red on real gaps at the build gate, and QA gap-fill found genuine coverage holes the dev pass had missed."

Paige (Technical Writer): "The documentation result is eight consumer-facing contract docs that now form a cross-linked set under `docs/dev` and `docs/operations`. The shadow over it is that `architecture.md` drifted from the live code in several places this epic kept tripping over — `MemoryUnitId` described as a ULID, a stale xUnit version, a controller-based route model we no longer use. We routed around the drift instead of fixing it; that's the main documentation debt I'm carrying out of here."

## Delivery Summary

- Stories completed: 8 of 8 (100%)
- Retrospective status before this document: `optional`
- Retrospective status after this document: `done`
- Epic row before this document: `in-progress` (all stories `done`) — corrected to `done` at close-out (recurring carry-forward from Epics 16/17)
- Production code touched: only **18.4** (ingest contract, atomic dedup, new `IngestDedupReservation` seam) and **18.5** (source-URI lookup endpoint, client method, CLI command). Stories 18.1, 18.2, 18.3, 18.6, 18.7, 18.8 changed **no production C#** — they are documentation + drift-guard-test stories.
- Release impact: exactly one `feat` (18.4 — additive: new ingest overload + `HXL001` experimental-marker removal, no breaking signature change). Everything else committed as `docs:` / `test:`.
- Consumer asks closed: `MEM-1 … MEM-7` all ledgered `resolved`; two sub-asks spun out as open-ended carry-forwards (`MEM-2-ASPIRATE` aspirate emission, `MEM-3-OPENAPI` OpenAPI generation); `MEM-1` left `carried-forward` for its non-reflectable `PackageId` half.
- Contract docs published/modified: `docs/dev/public-surface-stability.md` (NEW, 18.1), `docs/operations/deployment-configuration.md` (NEW, 18.2), `docs/operations/route-surface.md` (NEW 18.3, +1 route 18.5), `docs/dev/ingest-contract.md` (NEW 18.4, §6 added 18.6), `docs/dev/experimental-apis.md` (MOD 18.4/18.7), `docs/dev/memory-unit-id-stability.md` (NEW, 18.6), `docs/dev/client-mockability.md` (NEW, 18.7), `docs/dev/eventstore-integration.md` (MOD 18.1 §1.2.1, MOD 18.8 cross-module reframing).
- New public surface (additive, JSON-contract-safe): `IngestionInput.IdempotencyToken`; `MemoriesClient.IngestAsync` token overload; `MemoriesClient.LookupMemoryUnitIdBySourceUriAsync`; `MemoryUnitIdLookupResponse`; `GET /api/tenants/{tenantId}/cases/{caseId}/memory-units/by-source-uri`; CLI `memories search lookup`. Route surface grew 45 → 46 endpoints.
- Test outcome: all suites green at close. Full `Hexalith.Memories.Server.Tests` ended at **1945 passed / 0 failed / 1 pre-existing unrelated skip** (from a ~1855 baseline); Contracts, Cli, Mcp, and EventStore suites all green. Every new contract doc carries a live drift guard, several negative-proven by mutate-then-restore.
- Review outcome: every story `Approve`. Findings were overwhelmingly tracking-metadata or doc-prose; **one HIGH** (18.7 — leaked tool-call markup corrupting a published consumer doc) and a handful of MEDIUMs (CRLF violations, a telemetry event-id collision, a misleading deployment default) were auto-fixed before close. **0 unresolved Critical/High at close.**
- Blockers encountered: 0. Production incidents: 0.

## What Went Well

1. **The Epic 18 preflight (re-verify every cited anchor against live code) paid for itself repeatedly.**
   The charter mandated re-verifying each story's cited code anchors before implementing, because three of the seven Parties asks (MEM-1, MEM-4, MEM-7) were partly based on stale assumptions. That mandate caught real divergence: 18.1 proved the reported `AddHexalithEventStore` "redis-parameter drift" was a stale submodule pin, not a live API; 18.4 found two live-code discrepancies — `EventStoreDedupKey.Build` is keyed on `cloudEventId`, not `sourceUri` (despite a misleading parameter name and doc comment), and `RedisPreflightDedupStore.TryReserveAsync` maps an in-flight marker to `FailOpen`, not `Duplicate` — either of which would have shipped a non-functional race fix had the story been implemented literally; 18.7 and 18.8 found **zero** production drift, which was the correct, money-saving outcome (no code change needed).

2. **Doc↔code drift guards, not prose, made every contract enforceable.**
   The repo deliberately has no markdown linter; instead each published contract is tied to code by a content-asserting xUnit test. The technique matured across the epic: 18.1 used a compile-time project-resolution guard plus reflection over anchor types; 18.2 added bidirectional constant ties (`EventIngestionController.TopicEnvVar`/`.PubSubName`) and source↔doc cross-checks; 18.3 derived the guarded route list directly from `Program.cs` `app.MapX(...)` literals and added a 45-route count tie (the strongest guard); 18.6 read `SaveDedupKeyActivity.cs`/`DedupKeyBuilder.cs`/`SourceUriMemoryUnitLookup.cs` to assert `expiry: null`, the dedup key shape, and the lookup's reuse of `DedupKeyBuilder.BuildKey`. These guards failed red on real gaps (18.5's two unmapped error-catalog codes; 18.6's doc↔code ties), proving they were live, not decorative.

3. **Release discipline was exact.**
   Only 18.4 was a `feat`, and it was scrupulously additive — the existing 8-parameter `IngestAsync` signature was preserved byte-for-byte (adding an optional parameter would have been binary-incompatible on a `virtual` method) and a new overload added alongside, with the `HXL001` experimental marker removed non-breakingly. Every other story committed `docs:` / `test:`. This keeps the one semantic-release MINOR cleanly separable so it can be cut before Parties pins the SDK.

4. **Reuse-not-duplicate held as a design rule.**
   18.5 exposed the source-URI lookup over the *existing* permanent dedup record (`dedup:{tenantId}:{caseId}:{SHA256(sourceUri)}`) as the authoritative index rather than introducing a parallel store. 18.8 found the cross-module event-intake implementation already existed (from Epics 9 and Stories 18.2/18.3) and was verify-only on the ops docs, closing just the one missing developer-doc gap. The source-of-truth split stayed clean: deployment literals in `deployment-configuration.md`, routing semantics in `eventstore-integration.md`, ACL surface in `route-surface.md`, each cross-linking rather than copying.

5. **Subtle correctness calls were reasoned, not guessed.**
   18.5 inverted the fail-open posture for reads versus writes on purpose: the ingest path fails *open* on a Redis outage (ADR 9.1-B), but the lookup must **not** — a false `404` on a transient outage could push a consumer to re-ingest into a duplicate, so `RedisException` propagates as a structured `503 LOOKUP_BACKEND_UNAVAILABLE` instead. 18.4 chose "refined Option A" (a `SET … NX` reservation on a distinct `ingest-reserve:{dedupKey}` namespace) over the documented trap of overloading the shared `"reserved"` marker, whose meaning differs between the EventStore preflight and a second concurrent REST workflow.

6. **Review caught real bugs before close — not just nits.**
   18.5's review caught a telemetry-integrity bug: the lookup endpoint used the Delete-access event-id pair (`7505`/`7515`), so every lookup audit event mislabeled a read as a delete in the FR67 audit trail; fixed to the canonical case-access pair (`7504`/`7514`). 18.7's review caught leaked tool-call markup that had corrupted the *published* `client-mockability.md` (a HIGH — a consumer-facing contract shipped with stray XML tags) and added an anti-corruption assertion so the guard can't be blind to it again. 18.4's review caught CRLF violations on two new files.

7. **QA gap-fill found genuine holes the dev pass missed.**
   18.6's `bmad-qa-generate-e2e-tests` pass found the `ResolveMemoryUnitId` file/url path was uncovered (both prior tests were `SourceType.Event` only) and added two facts proving file/url sources reuse the workflow instance id. 18.8's QA pass added three Tier-2 in-process HTTP E2E tests over `/events/ingest` because AC2/AC4/AC5 had been proven only at the unit level.

8. **Cross-repo auditability was built in.**
   Every story carries its `MEM-n` origin and a named Parties-side follow-up, and every ask was flipped from `carried-forward` to `resolved` in `deferred-work.md` with an explicit `Evidence:` line, validated against the Story 14.5 schema by `CiTestInventoryTests`. The linkage between the Memories change and the Parties consumer action stays traceable across both repos.

## Challenges

1. **CRLF/LF line endings caused recurring, ad-hoc friction — the exact debt Epic 17 flagged and did not fix.**
   18.4's review raised a MEDIUM for two new files written LF-only against `.editorconfig`'s `[*] end_of_line = crlf`; 18.5 absorbed accepted normalization churn on pre-existing lines; 18.6 made the *inverse* call and kept its docs LF to match every sibling in `docs/dev`. The root cause is a repo-wide mismatch — `.editorconfig` mandates CRLF globally while `docs/` ships LF and there is no root `.gitattributes`. **No durable fix landed**; each story handled it differently. This is Epic 17 Action Item 6 (add a root `.gitattributes`) still open — and this epic is the evidence it bites.

2. **Tracking-metadata drift recurred — File List omissions and stale test counts.**
   18.1 took three MEDIUM review findings, all tracking metadata (File List missing `PublicSurfaceStabilityTests.cs` and `test-summary.md`; a stale 237/+1 count vs the real 239/+3; understated coverage notes), because the QA-automation phase adds tests after the Dev Agent Record is written. Stories 18.2+ tried to track deltas per phase and improved, but the pattern still surfaced. This is Epic 17 Action Items 4 and 5 carried forward — better, not eliminated.

3. **`architecture.md` drifted from live code in several places.**
   The epic repeatedly tripped over stale architecture wording: `MemoryUnitId` described as a "ULID" (it is the workflow `InstanceId` or a fresh GUID, opaque, not time-ordered); "xUnit 2.9.3" (the repo is on `xunit.v3` 3.2.2); a "Controllers/*Controller.cs" route model (routes are minimal-API `app.MapX(...)` literals); and the Server Dapr app-id projected as `memories-server` (the real default is `memories`). "Code is source of truth" was the recurring resolution, and 18.6 neutralized the ULID claim via its contract doc rather than editing `architecture.md`. The architecture doc is now the single largest documentation debt out of this epic.

4. **Substring-based content guards are fooled by prose.**
   `ShouldContain` assertions match anywhere, including narrative text and cross-links. 18.2 accepted the limitation that an append-style rename (a suffix added) slips past. 18.3 hit it twice — the dev hardened the forward route tie to assert the table-row form `` `<VERB> <path>` `` after a bare-substring draft was satisfied by a prose example, and review then hardened the health-probe tie the same way. 18.7's leaked-markup HIGH existed precisely because a presence-only guard couldn't see corruption. The lesson generalized: anchor doc assertions to the table-row form and add explicit anti-corruption checks.

5. **Generation artifacts leaked into committed docs.**
   Both 18.6's `test-summary` and 18.7's *published* `client-mockability.md` ended with stray `</content>` / `</invoke>` tags from the authoring tool. The 18.6 instance was a low-severity summary file; the 18.7 instance corrupted a consumer-facing contract and was caught only in review (the HIGH). A tail-check / anti-corruption assertion is now the mitigation.

6. **Doc-comments and parameter names lied.**
   18.4 found `EventStoreDedupKey.Build` declared a `sourceUri` parameter with a `sha256(sourceUri)` doc comment, but the only call site passes `envelope.Id` — it is `cloudEventId`-derived. Only the interface XML doc and the call site were authoritative. This is the kind of trap the preflight mandate exists to catch.

7. **The sandbox test workaround was rediscovered story by story.**
   Every Epic 18 story re-stated the same dance: `dotnet test` aborts with `SocketException (13)` on a VSTest TCP listener, so tests run via `DiffEngine_Disabled=true dotnet exec <dll>` with an xUnit v3 filter. It is correct and consistently applied, but it is Epic 17 Action Item 4 (record the workaround in contributing guidance) still open, paid as repeated per-story rediscovery.

8. **Deferred items were parked without backlog homes.**
   `MEM-2-ASPIRATE` (full aspirate manifest emission) and `MEM-3-OPENAPI` (OpenAPI/Swagger generation) are open-ended `carried-forward` ledger entries with **no assigned story id**. The real two-thread Redis race test and the Dapr-sidecar smoke test are deferred to an Aspire/Testcontainers lane that does not run in this sandbox. 18.4 left a known token-anchoring edge (a token whose first use falls back to a pre-existing sourceUri unit relies on a 24h reservation key, not a permanent record) for a future hardening story. None of these has a scheduled landing.

## Previous Retrospective Follow-Through

The Epic 17 retrospective (2026-06-24) recorded seven action items. Epic 17 was a web-UX track and Epic 18 is a backend/contract track, so most items are orthogonal — but four are cross-cutting process/technical items that genuinely touched Epic 18, and two of those demonstrably bit it.

| # | Epic 17 action item | Epic 18 outcome | Status |
|---|---|---|---|
| 1 | Drive Story 2.7 (Evidence Packet Contract Mapping) to `done` | Untouched; 2.7 still `review`. Orthogonal to Epic 18 (no web/evidence-packet work here) | ❌ Not addressed (out of Epic 18 scope) |
| 2 | Schedule a runnable web host + ≥1 manual screen-reader pass | Untouched; no web work in Epic 18 | ❌ Not addressed (out of scope) |
| 3 | Triage the `17.1-CR1…CR18` deferred items and web architectural decisions | Untouched; web residue | ❌ Not addressed (out of scope) |
| 4 | Record the xUnit v3 / `DiffEngine_Disabled=true` sandbox workaround in contributing guidance | Workaround used and re-noted in **every** Epic 18 story's dev notes, and it is in project memory — but **still no central contributing doc**, so each story rediscovered it | ⏳ Recurring — not centralized |
| 5 | Track test counts per phase to stop dev/QA/review drift | Applied from 18.2 onward and improved, but 18.1 still took three MEDIUM tracking findings | ⏳ In progress — improved, not closed |
| 6 | Add a root `.gitattributes` (or accepted-debt entry) to settle LF/CRLF | **Not done — and it bit Epic 18**: CRLF friction recurred in 18.4 (MEDIUM), 18.5 (churn), and 18.6 (inverse decision) | ❌ Not addressed — now with evidence of harm |
| 7 | Keep `sprint-status.yaml` epic rows aligned with story completion | `epic-18` again read `in-progress` with all eight stories `done`; corrected to `done` by this retrospective | ⏳ Recurring — closed here |

Amelia (Senior Software Engineer): "Items 1–3 are web; they were never ours to close this epic, so 'not addressed' isn't a miss — it's scope. But item 6 is a different story. We said in the Epic 17 retro we'd settle line endings, we didn't, and it cost us three separate line-ending decisions in this epic. That's the one piece of follow-through I most want to actually land before the next track."

Murat (Test Architect): "And items 4, 5, 7 are the chronic process residue — the sandbox workaround, the count drift, the epic-row lag. We're trending the right way on 5 and we close 7 here every time, but 4 keeps getting paid as rediscovery. These are cheap to fix and we keep not fixing them."

## Significant Discoveries

1. **Three of seven consumer asks were partly stale — verification before fixing was the whole game.**
   MEM-1 (project symbols don't resolve / redis-param drift), MEM-4 (`IngestAsync` is `Obsolete`), and MEM-7 (need a mockable `IMemoriesClient`) were each partly incorrect against current `main`: the symbols already resolved, `IngestAsync` was `[Experimental]` not `Obsolete`, and the client was already non-sealed with `virtual` members. The residual real gaps were narrow — a guard test, an atomic dedup + token, a documented seam. A team that "just fixed the tickets" would have done unnecessary and possibly wrong work; the preflight mandate is what turned seven asks into precise, minimal closures.

2. **The permanent source-URI dedup record is the load-bearing object behind three stories.**
   18.4's atomic dedup, 18.5's lookup endpoint, and 18.6's stability contract all hinge on the same `dedup:{tenantId}:{caseId}:{SHA256(sourceUri)}` → `MemoryUnitId` record being TTL-less (`expiry: null`). The stability guarantee is explicitly conditional on that record persisting; the lookup reuses it as the authoritative index; the token (18.4) must *augment*, never *replace*, it. This made the 18.5/18.6 "land together" sequencing note in the charter exactly right, and it is the single fact a downstream consumer most needs to understand.

3. **`MemoryUnitId` is opaque and GUID-derived, not a ULID.**
   It is the workflow `InstanceId` or a fresh `context.NewGuid()` (`ResolveMemoryUnitId` in `IngestionWorkflow.cs`) — no time-ordering, no parseable structure, not derived from `sourceUri`. The architecture doc's "string (ULID)" wording is wrong, and 18.6's contract now states the opacity precisely. Consumers must treat the id as an opaque string and resolve it via the 18.5 lookup rather than reconstructing or assuming its shape.

4. **Content-asserting guards beat prose docs, but only if they assert the right shape.**
   The strongest guards in the epic (18.3's source-derived route tie + count check; 18.6's bidirectional doc↔code ties) catch both omission and phantom entries. The weakest (bare `ShouldContain`) are satisfied by narrative text and blind to corruption. The maturation curve within a single epic — from substring to table-row-form to anti-corruption assertion — is itself the reusable lesson for any future contract-doc work.

## Next Epic Preview

**There is no Epic 19.** `epics.md` was searched in full (3677 lines); Epic 18 is the highest-numbered and final epic in the roadmap. The next-epic preparation discussion is therefore not applicable, and there is no downstream epic plan to invalidate.

John (Product Manager): "Epic 18 is the end of the currently-planned roadmap. The next decision is a planning decision — what track comes next — not an execution hand-off. So the useful output here is a clean backlog of carry-forwards and an honest statement of what's releasable, not a preview of work that doesn't exist yet."

Winston (System Architect): "And the most important downstream fact is external to this repo: with 18.4's additive `feat` landed, Parties can finally pin the stabilised SDK and execute its seven follow-ups. The contract side is done; the release-sequencing and the Parties-side adoption are the live thread."

## Change Detection

**Epic update required: N/A — no next epic exists.** No discovery in Epic 18 invalidates a downstream plan, because there is no downstream plan in `epics.md`.

Discoveries that should nonetheless travel with the team into whatever is planned next:

- **`architecture.md` has multiple stale anchors** (`MemoryUnitId` as ULID; xUnit 2.9.3; `Controllers/*Controller.cs`; Server app-id `memories-server`). These mislead any agent that trusts the architecture doc over code. Reconciling them is the top documentation action item below.
- **Two consumer sub-asks have no backlog home:** `MEM-2-ASPIRATE` (aspirate manifest emission) and `MEM-3-OPENAPI` (OpenAPI/Swagger generation). Both are real future work parked as open-ended ledger entries.
- **The heavy concurrency/integration proofs are deferred to an infra lane this sandbox can't run** (real two-thread Redis race for 18.4; Dapr-sidecar pub/sub smoke for 18.8). They should run wherever Docker/Aspire is available before any production claim about concurrent ingest or cross-module delivery.
- **The release sequencing is live and external:** 18.4's `feat` must be cut/released before Parties pins the SDK; the other MEM follow-ups are Parties-side.

## Readiness Assessment

**Testing and quality:** Accepted for retrospective closure. All suites are green (full `Server.Tests` 1945 passed / 0 failed / 1 pre-existing unrelated skip; Contracts, Cli, Mcp, EventStore suites green), every published contract carries a live drift guard, and several guards were negative-proven by mutate-then-restore. ⚠️ The real-Redis two-thread race test (18.4) and the Dapr-sidecar pub/sub smoke (18.8) are deferred to an Aspire/Testcontainers lane that does not run in this sandbox; the deterministic substitute-based winner/loser test and the in-process HTTP E2E tests are the authoritative unit-level proofs in the meantime. Acceptable for a non-MVP operational-readiness epic, but those proofs should run before any production concurrency/cross-module claim.

**Deployment and release state:** Not released. The single release action is cutting **18.4** as an additive `feat` (MINOR) so the experimental marker is gone and the idempotency token is available; this must precede Parties pinning the stabilised SDK. The other seven stories are `docs:`/`test:` with no release impact.

**Stakeholder acceptance:** Jerome (Project Lead) drove all eight stories through the story-automator review flow and approved each. No objections or conflicting stakeholder signal found in the artifacts.

**Technical health:** Strong. The epic added minimal production surface (two stories), kept it additive and JSON-contract-safe, held Architecture Decision D9 (no `IMemoriesClient`), and tied every contract to code with a guard test. Remaining debt is narrow and named: the `architecture.md` staleness, the LF/CRLF repo-wide mismatch, the substring-guard weakness pattern, the stale `HXL001` suppression in `StubMemoriesClient.cs`, and the parked carry-forwards.

**Unresolved blockers:** None blocking closure. Active residuals: (a) `architecture.md` stale anchors; (b) root `.gitattributes` / LF-CRLF settlement (Epic 17 #6, now with evidence of harm); (c) sandbox workaround not centralized (Epic 17 #4); (d) `MEM-2-ASPIRATE` and `MEM-3-OPENAPI` without story ids; (e) deferred real-Redis race + Dapr smoke tests; (f) 18.4 token-anchoring edge; (g) stale `HXL001` `#pragma` in `StubMemoriesClient.cs`.

Murat (Test Architect): "From a quality lens this closes cleanly. The unit and contract evidence is strong and the gaps are explicit with owners. The only thing I won't sign off as 'proven' is real concurrent-ingest behavior under a live Redis — that's substitute-proven, not race-proven, and the doc says so."

Winston (System Architect): "From an architecture lens the consumer boundary is now legible and guaranteed without having grown. D9 held, the dedup record is documented as the load-bearing object, and the one `feat` is cleanly separable for release."

## Action Items

| # | Action | Owner | Category | Success criteria |
|---|---|---|---|---|
| 1 | Add a root `.gitattributes` (or a recorded accepted-debt entry) to settle repo-wide LF/CRLF, eliminating per-story line-ending decisions — carry-forward from Epic 17 #6, now with evidence it caused MEDIUM findings and churn in 18.4/18.5/18.6 | Amelia | Technical | New/edited files show line-level diffs, not whole-file rewrites; no future review raises a CRLF/LF finding |
| 2 | Reconcile `architecture.md` stale anchors against live code: `MemoryUnitId` is opaque/GUID-derived (not ULID); tests are `xunit.v3` 3.2.2 (not 2.9.3); routes are minimal-API `app.MapX(...)` (not `Controllers/*Controller.cs`); Server Dapr app-id default is `memories` (not `memories-server`) | Winston, Paige | Documentation | `architecture.md` matches code on these four points; the Epic 18 contract docs no longer need to route around it |
| 3 | Generalize the drift-guard hardening lessons: prefer table-row-form anchors over bare substrings, and add an anti-corruption assertion (no leaked tool-call markup) to contract-doc guard tests | Amelia, Murat | Process / Technical | A documented guard-test convention exists; no future published doc ships with generation artifacts or passes on a prose-satisfied substring |
| 4 | Give the parked carry-forwards real backlog homes: `MEM-2-ASPIRATE` (aspirate emission), `MEM-3-OPENAPI` (OpenAPI generation), the real-Redis two-thread race test, the Dapr-sidecar smoke, and the 18.4 token-anchoring edge — each scheduled as a story or explicitly accepted with rationale | Amelia | Process | Each item is a story id or an accepted-debt entry in `deferred-work.md` with a re-open trigger |
| 5 | Centralize the sandbox test workaround (`DiffEngine_Disabled=true dotnet exec`, VSTest `SocketException (13)`) in contributing/dev guidance — carry-forward from Epic 17 #4 | Paige, Amelia | Documentation | A contributor runs the suite without rediscovering the workaround; future stories cite the doc instead of re-deriving it |
| 6 | Continue per-phase test-count tracking in the Change Log and keep the File List current through the QA phase — carry-forward from Epic 17 #5; close the residual that produced 18.1's three findings | Amelia, Murat | Process | No future story takes a review finding for stale counts or File-List omissions |
| 7 | Keep `sprint-status.yaml` epic rows aligned with story completion — carry-forward from Epics 16/17 #7 | Amelia | Process | When all stories are `done` and the retro is complete, the epic row reads `done` (closed here for Epic 18) |
| 8 | Remove the now-stale `#pragma warning disable HXL001` for `IngestAsync` in `tests/Hexalith.Memories.Mcp.Tests/StubMemoriesClient.cs` (18.7 L2) | Amelia | Technical | The suppression is gone and the test compiles clean; no other stale `HXL001` suppressions remain post-18.4 |

## Preparation for the Next Work

There is no defined next epic, so preparation is a planning-and-cleanup posture rather than an epic-readiness checklist:

- **Release-sequence 18.4 first.** Cut its additive `feat` (MINOR) and confirm the stabilised SDK is published before Parties pins it; this is the one external-facing obligation from the epic.
- **Close the cheap chronic debt before the next track starts** — Action Items 1 (`.gitattributes`), 5 (centralize the sandbox workaround), and 2 (`architecture.md` reconciliation). These are small and have repeatedly cost time across epics.
- **Schedule the parked carry-forwards** (Action Item 4) so `MEM-2-ASPIRATE`, `MEM-3-OPENAPI`, the deferred concurrency/integration tests, and the token-anchoring edge are not lost.
- **Run the deferred infra-lane proofs** (real-Redis race, Dapr-sidecar smoke) wherever Docker/Aspire is available before any production claim about concurrent ingest or cross-module delivery.

John (Product Manager): "The roadmap as written ends here, and it ends in good shape — every consumer ask resolved, one clean release to cut, and a short, honest list of debt. The next move is a planning conversation about the next track, made from a clean base."

## Team Agreements

- The downstream consumer contract is hardened by **documentation + drift-guard tests tied to code**, not prose; the repo uses content-asserting tests, never a markdown linter.
- Drift-guard assertions anchor to the table-row form (not bare substrings) and include an anti-corruption check; presence-only substring guards are insufficient.
- The preflight mandate stands: re-verify every cited code anchor against live `main` before implementing — a consumer ask can be partly stale, and a doc-comment or parameter name can lie.
- Public client changes stay additive and JSON-contract-safe; Architecture Decision D9 holds (no `IMemoriesClient` until a second implementation arrives, then via the documented escape hatch + a sprint change).
- The permanent source-URI dedup record is the authoritative `sourceUri → MemoryUnitId` index; tokens augment it and never replace it; `MemoryUnitId` is treated as an opaque id, not a ULID.
- Reads and writes get opposite fail-open postures by design: ingest fails open on backend outage; lookup fails closed (structured error, never a false not-found).
- `architecture.md` is reconciled to code when it drifts, rather than routed around story by story.
- Every consumer ask is ledgered with an `Evidence:` line, and `sprint-status.yaml` epic rows are set to `done` when all stories are `done` and the retro is complete.

## Closure

Amelia (Senior Software Engineer): "Epic 18 is reviewed and closed. We turned seven cross-repo asks and one event-intake course-correction into a documented, guarded, race-safe consumer contract — and we were precise about it: minimal production surface, one clean `feat`, and a drift guard behind every doc. The debt we carry out is small and named, and the loudest piece of it — line endings — is a promise from last epic we now have proof we need to keep."

John (Product Manager): "Parties has its contract. Every ask is resolved, the SDK is one release away from pinnable, and the follow-ups are theirs to take."

Winston (System Architect): "The boundary got legible without getting bigger. D9 held, the dedup record is documented as the thing everything hinges on, and nothing here grew the surface we'll have to maintain forever."

Murat (Test Architect): "Strong, guard-backed, negative-proven where it counts. The one honest asterisk is real-Redis concurrency and Dapr-sidecar delivery — substitute-proven and unit-proven here, infra-lane-deferred, and labeled as such."

Paige (Technical Writer): "Eight cross-linked contract docs that tell the next consumer exactly what's guaranteed and what isn't. My one ask out of here is that we finally fix `architecture.md` instead of writing around it again."

Jerome (Project Lead): "Approved. Close it."

