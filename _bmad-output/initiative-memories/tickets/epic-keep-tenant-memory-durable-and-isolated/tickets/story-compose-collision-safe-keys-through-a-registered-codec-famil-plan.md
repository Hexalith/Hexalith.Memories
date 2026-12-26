---
title: Compose collision-safe keys through a registered codec family
type: feature
ticket: 7
created: '2026-12-17'
status: done
baseline_revision: '131a912f01ff16d429da4b3778e38f00063c9c50'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - '{project-root}/_bmad/custom/story-scope-guard.md'
  - '{project-root}/_bmad/custom/story-phase-ledger.md'
  - '{project-root}/_bmad/custom/epic-ac-verification.md'
  - '{project-root}/_bmad/custom/remediation-runtime-checklist.md'
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R9, R19 (FR44 and FR75, key composition only)

Distinct validated CloudEvents must never share an admitted duplicate key. Register the first family for tenant, case, source and ID in that order. Require proof of digest ownership before the builder releases a key.

## Boundaries & Constraints

**Always:** Follow AD-4 and AD-23. Preserve exact canonical bytes. Refuse invalid inputs without folding, truncation or disclosure.

**Never:** Change ingress or replace either dedup builder (34.2), implement preflight (34.15), purge (34.20), migrate other families (34.49), change V1 wire contracts or claim durable suppression.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R9, R19 | Registered identity | Four valid components | Exact `tag u c1 u c2 u c3 u c4` bytes for all three codecs | Reject unknown families |
| R19 | Replay or forced collision | Same tenant and digest | Return the same key for the same tuple | A different canonical value gets no key, even across cases |
| R9 | Tenant isolation | Same digest under another valid tenant | Independent reservation and distinct key | Invalid tenant cannot touch state |
| R9, R19 | Bad grammar, length or destination overflow | Invalid component or oversized complete rendering | No reservation or key | Sanitized reason and recorded remediation |
| R9, R19 | Tag reuse | Changed arity, class order, codec, bytes or destination | Original definition remains intact | Reject registration and require a new tag |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.EventStore/` references Contracts and Dapr and shares internals with Server. Follow `DaprAggregateCaseMappingStore.TryStoreCaseIdAsync` and `EventStoreStateStoreOptions` for coordination. Leave `EventIngestionService.cs:182` unchanged.
- `src/Hexalith.Memories.Contracts/V1/Identifiers/` supplies `TenantIdentifierValidator.IsValid` and `CaseAndMemoryUnitIdentifierValidator.IsValid`.
- `references/Hexalith.EventStore/src/Hexalith.EventStore/Validation/SubmitCommandRequestValidator.cs:22,95-99` limits command IdempotencyKey to 4,096 UTF-8 bytes.

## Tasks & Acceptance

- [x] In `src/Hexalith.Memories.EventStore/Keys/`, implement immutable family definitions and registry, Crockford codecs and the CloudEvent builder. Bind class validators and fixed vectors to positions. Reject malformed or duplicate registrations before use.
- [x] In `Keys/DaprDigestReservation.cs` use a tenant and digest scoped Dapr state key, strong reads, create-only FirstWrite and exact owner comparison. Resolve contention from persisted proof. Document the permanent namespace, writer constraint and refusal remedies in `src/Hexalith.Memories.EventStore/README.md`.
- [x] In `tests/Hexalith.Memories.EventStore.Tests/Keys/` test the matrix with independent byte and key vectors, strict decoding, exact limits, a smaller test destination and `FakeDaprStateStore`. Cover retry, concurrent writers, state failure and non-reflecting errors.
- [x] In `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprStateStoreLiveSidecarTests.cs` force two different sources to one digest through the builder. Keep tenant, case and ID identical. Assert only the winner reaches a recording consumer, verify the stored owner, retry through a fresh builder and prove isolation across tenants.

When a family lacks a matching golden vector for any codec, registration shall fail before first use (R9, R19). When reservation ownership cannot be established, the builder shall withhold the key (R19).

## Implementation Notes

Implemented `cev1` for the four AD-4 positions. Registration checks each codec against fixed input bytes and output. A matching strong read with an ETag proves ownership after any write outcome. The permanent `cdrv1u<tenant>u<digest>` reservation stores the exact ASCII class, NUL and source as a string. The package README records the writer constraint, AD-16 obligation and refusal remedies.

Category 3 evidence includes concurrent absent reads, ambiguous saves, retry after cancellation, owner preservation across cases and the live consumer proof below. Release builds had zero warnings and errors. The isolated Aspire fixture started, exposed its resources to `aspire describe` and stopped. No ingress, deduplication, preflight or purge behavior changed.

## Plan Change Log

- 2026-12-17. Maintainer approved the draft. Advanced through ready-for-dev to in-progress. Preliminary discovery repeated at 197 EventStore and 579 Integration methods. The isolated Aspire fixture launched, aspire describe reported resources starting and EventStore waiting, then the fixture stopped. Use run-with-temp and the pinned catalog as in Verification for all disposable checks.

- 2026-12-17. Prospective in-review audit for the exact File List plan path and ticket 34.7 passed. C1 matched 16/16 by the baseline commands below after seven listed exclusions. C2 confirmed ordered rows and repeated Release discovery of 217 and 580 methods. All 318 EventStore and 15 sidecar cases ran and passed, including full keys, refusals, registration, forced collisions and isolation. C3 actual in-progress permits in-review. C4 `uv run _bmad/method/scripts/tickets.py --project-root . find 34.7` returned this plan and entry 7 alone. C6 found no checkpoint tables or prior history via `git log --format=%H -- "$plan"`.

- 2026-12-26. `built` to `done`. Owner confirmed PO closeout via `tickets.py mark 34.7 done`. Landed on `main` in `392554d9` (16/16 File List match from `131a912f`), shipped in `v4.3.0` (`9a7ce6e7`, green CI run `51731531446` and Release run `51736447224`), with Quick review (2/2 medium findings patched, 0 deferred), 318/318 EventStore + 15/15 live-sidecar tests, and C1–C6 readiness checks passing.

## Review Triage Log

Quick review on 2026-12-17 found two medium issues. High, low, false and maybe-false counts were zero.

- Medium, patch. `DaprDigestReservation.cs` formats `cdrv1` outside the registry. The original registry accepts that tag for a four-part CloudEvent family, conflicting with the two-part state key. Bind the existing reservation format to the registry and test tag protection.
- Medium, patch. `CloudEventKeyBuilder.ForTesting` is internal and available to the Server friend assembly. No current production caller uses it, but a caller could override SHA-256 with that method. Keep the seam private and exercise it from tests only.

Both medium findings were fixed. The registry checks the two-position Dapr family after the command family, and a private constructor accepts overrides through test-side accessors only. One additional low test issue was patched during recheck. The longer state test tag could fail on length alone. A same-length positive control now isolates independent schema, budget and vector failures. No findings were deferred.

## Design Notes

Use `cev1` for EventStore command idempotency. Preserve issued forms. Check canonical ASCII RFC 3986 source (1–2048 bytes, valid escapes, lowercase scheme and host) without rewriting it. Hash ASCII `source`, a zero byte and exact source bytes. Left-pad the big-endian digest by four bits to 52 lowercase Crockford digits. Encode visible ASCII ID (1–256 bytes) with four lowercase hex length digits then MSB-first Crockford with zero right padding. Reject bad lengths and pad bits. Maximum key size is 520 bytes.

Keep the digest override internal to tests. Reserve class and canonical bytes for the tenant across cases, with no expiry or overwrite. A failed or ambiguous save requires a matching owner readback. The reservation is coordination state under AD-8 and an AD-16 purge target.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| --- | --- | --- |
| September umbrella proposals | `anti-template` | Problem inventory only |
| Former broad 34.7 and 34.33 wire guard | `historical-reference-only` | Scope history and wire constraints |
| 34.6 and 34.36 | `current-narrow-pattern` | Reuse the two checked validators |

### Slice Proof

One builder contract and its first family demonstrate all four registered criteria. Runtime checklist category 3 applies to first-writer races and false duplicates. The tests above must preserve the winning value and deny use on collision. No workflow, inventory, migration or cleanup behavior changes.

### Epic AC Verification

Verified 2026-12-17 against local and remote main at `131a912f01ff16d429da4b3778e38f00063c9c50`. These dated corrections supersede the corresponding observations in the [34.7 planning record](../../../archive-v6/epics.md#story-347-compose-collision-safe-keys-through-a-registered-codec-family). Preserve the archived original and live ticket. The four acceptance criteria remain implementation intent. Paths below use `S=src/Hexalith.Memories.Server`, `E=src/Hexalith.Memories.EventStore`, and the architecture file above as `A`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “TenantIdContractValidator currently uses a broad safe-character regex” | Behavior | `sed -n '45,49p' src/Hexalith.Memories.Contracts/V1/TenantIdContractValidator.cs` | Mixed case and hyphens accepted. Use the separate strict validator. | confirmed |
| “Both current dedup builders compose `dedup:{tenantId}:{caseId}:{hex SHA-256}`” | Behavior | `rg -n 'dedup:\|ToHexString' $E/EventStoreDedupKey.cs $S/Activities/Ingestion/DedupKeyBuilder.cs` | Basic forms remain, Server also has scoped variants. EventIngestionService:182 passes only ID after case. | confirmed |
| “Roughly 25 tenant key families are composed with `:` at many sites” | Count | `rg -n '\$"[^"]*\{(tenantId\|TenantId\|input\.TenantId\|tenant\.Id\|route\.TenantId)\}[^"]*[:]' src --type cs -g '!*Test*'` and repeat with `-l` | 80 lines across 34 files, previously 76. This cannot count families. Inventory belongs to 34.49. | corrected |
| “IndexSchemaDefinitions has nine index-name builders” | Count | `rg -c 'public static string Get\w*Name' $S/Infrastructure/IndexSchemaDefinitions.cs` | 9 | confirmed |
| “No AD-23 key-composition codec exists” | Absence | `rg -in crockford src -tcs`, `sed -n '9,34p' $S/Infrastructure/SemanticKeyFamily.cs` | 27 baseline hits for identifiers and telemetry. Semantic classification only. | confirmed |
| “only reserved component delimiter”, “Builders cannot select a codec at runtime under the same tag”, “No component truncates an identifier, digest, or composite key”, “Each family registers a golden vector for every component codec before first key use”, “The reservation is an AD-16 purge target” | Design | `sed -n '302p;316,320p' "$A"` | All five rules remain, including lowercase u. | confirmed |
| 34.36 validates “before Story 34.7 composes a key” | Dependency | `uv run _bmad/method/scripts/tickets.py --project-root . find 34.36`, read mapped validators | Quoted clause gone. Shared case validator exists. 34.33, 34.36 and 34.6 plans are done. | corrected |
| “Story 34.20 does not purge digest-collision reservations” | Scope | `uv run _bmad/method/scripts/tickets.py --project-root . find 34.20` | Explicitly assigned to 34.20. No purge completion claimed. | corrected |
| “CloudEvent `source` and `id` are not length-validated at ingress” | Behavior | `sed -n '25,29p;138,153p' $E/CloudEventEnvelopeParser.cs` | Required nonblank strings, no AD-23 limits. | confirmed |
| “shipped `SourceToTenantMap` values are empty” | Configuration | `rg SourceToTenantMap $S/appsettings*.json`, `sed -n '40,57p' $E/TenantEventRouter.cs` | Both empty. Tenant already admitted before prefix lookup. Emptiness alone cannot guarantee inactivity. | confirmed |

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-compose-collision-safe-keys-through-a-registered-codec-famil-plan.md`
- `src/Hexalith.Memories.EventStore/Keys/*.cs`
- `src/Hexalith.Memories.EventStore/README.md`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/*.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprStateStoreLiveSidecarTests.cs`

## Verification

Run the following Release discovery in a disposable copy using the committed Builds catalog. For execution run `dotnet exec "$a" -noLogo` for EventStore and `dotnet exec "$a" -class "*.DaprStateStoreLiveSidecarTests" -noLogo` for Integration inside the loop. Require zero failures and inspect persisted state.

```bash
run-with-temp bash -eo pipefail -c '
r="$TMPDIR/repo"
mkdir -p "$r/references/Hexalith.Builds"
git -C references/Hexalith.Builds archive "$(git rev-parse HEAD:references/Hexalith.Builds)" | tar -xC "$r/references/Hexalith.Builds"
for x in "$PWD"/references/Hexalith.*; do test -d "$r/references/${x##*/}" || ln -s "$x" "$r/references/"; done
rsync -a --exclude bin --exclude obj *.props *.targets global.json NuGet.config .editorconfig *.slnx src tests deploy tools docs "$r/"
cd "$r"
for p in Hexalith.Memories.EventStore.Tests Hexalith.Memories.IntegrationTests; do
dotnet build tests/$p -c Release -m:1 --artifacts-path "$TMPDIR/out" -v:q
export DiffEngine_Disabled=true
a="$TMPDIR/out/bin/$p/release/$p.dll"
dotnet exec "$a" -list methods -noLogo | grep -c "^$p\."
done
'
```

## Cross-Tenant Negative Evidence

**Surfaces:** EventStore CloudEvent key composition and the Dapr tenant/digest reservation.

**Tests:** `DaprDigestReservationTests.InvalidTenantCannotAccessReservationEvenDirectly`, `DaprDigestReservationTests.PermanentOwnerSpansCasesButNeverTenants`, `DaprStateStoreLiveSidecarTests.CloudEventKeys_OnlyPersistedOwnerReachesConsumerAndOtherTenantIsIndependent`

**Command:** Run the Verification loop with `dotnet exec "$a" -noLogo` for EventStore and `dotnet exec "$a" -class "*.DaprStateStoreLiveSidecarTests" -noLogo` for Integration.

**Result:** All three passed. An invalid tenant made zero state calls. The colliding source reached no consumer for the first tenant, then acquired a distinct key in the second tenant. Strong reads returned each tenant's own persisted owner.

## File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-compose-collision-safe-keys-through-a-registered-codec-famil-plan.md`
- `src/Hexalith.Memories.EventStore/Keys/CloudEventKeyBuilder.cs`
- `src/Hexalith.Memories.EventStore/Keys/CloudEventSource.cs`
- `src/Hexalith.Memories.EventStore/Keys/Crockford.cs`
- `src/Hexalith.Memories.EventStore/Keys/DaprDigestReservation.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyCodec.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyComponent.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyFamily.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyFamilyRegistry.cs`
- `src/Hexalith.Memories.EventStore/Keys/KeyRefusal.cs`
- `src/Hexalith.Memories.EventStore/README.md`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/CloudEventKeyBuilderTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/CrockfordTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/DaprDigestReservationTests.cs`
- `tests/Hexalith.Memories.EventStore.Tests/Keys/KeyFamilyRegistryTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/EventStore/DaprStateStoreLiveSidecarTests.cs`

### File List Exclusions

- `references/Hexalith.AI.Tools` — owner: workspace maintainer, unrelated submodule drift present before implementation.
- `references/Hexalith.Builds` — owner: Hexalith.CiCd, external checkout drift after main advanced during investigation. Verification uses the committed pin without changing the checkout.
- `references/Hexalith.CiCd` — owner: workspace maintainer, unrelated submodule drift present before implementation.
- `references/Hexalith.McpCli` — owner: workspace maintainer, unrelated submodule drift present before implementation.
- `references/Hexalith.Platform` — owner: workspace maintainer, unrelated submodule drift present before implementation.
- `references/Hexalith.PolymorphicSerializations` — owner: workspace maintainer, unrelated submodule drift present before implementation.
- `references/Hexalith.Tenants` — owner: workspace maintainer, unrelated submodule drift present before implementation.

## Change Log

Baseline `baseline=131a912f01ff16d429da4b3778e38f00063c9c50`. Compare with `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. Discovery refers to the exact Verification command.

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-17 | create-story | Rechecked registered scope and selected builder proof. | Verification, Release xUnit methods. EventStore 197 → 197, Integration 579 → 579. Each phase +0, cumulative +0. | Baseline comparison above matched 1/1 after declared Builds exclusion. |
| 2026-12-17 | dev-story | Implemented and tested registered CloudEvent keys and permanent tenant-scoped owner proof. | Verification command above, Release xUnit methods before and after. EventStore 197 → 217 (phase +20, cumulative +20), Integration 579 → 580 (phase +1, cumulative +1). Execution as specified in Verification passed 318/318 EventStore cases and 15/15 live-sidecar cases. | Baseline `131a912f01ff16d429da4b3778e38f00063c9c50` and both Git commands above matched 16/16 after the seven owned File List Exclusions. |
| 2026-12-17 | code-review | Reviewed all paths and patched registration, test-only access and state vector controls. | Verification command above, Release xUnit methods before and after review. EventStore 217 → 217 (phase +0, cumulative +20), Integration 580 → 580 (phase +0, cumulative +1). Execution passed 318/318 and 15/15 cases respectively. | Baseline `131a912f01ff16d429da4b3778e38f00063c9c50` and both Git commands above matched 16/16 after the seven owned File List Exclusions. |

## Final review evidence

On 2026-12-17 the independent Release run against the pinned catalog passed every matrix row, including the category 3 contention, replay and tenant isolation tests. No workflow, index, deletion or rollback path changed. Repeating the Epic AC checks confirmed the three corrections, all five AD-23 rules and the retained ingress gap. The absence claim is baseline-specific (`git grep -in crockford 131a912f01ff16d429da4b3778e38f00063c9c50 -- 'src/*.cs'` returned 27 matches). The new codecs fill that gap.

In a disposable copy only, changed the final return in `CloudEventKeyBuilder.BuildAsync` to `return (key, refusal);` and rebuilt Integration using Verification. `DiffEngine_Disabled=true dotnet exec "$a" -method "*.CloudEventKeys_OnlyPersistedOwnerReachesConsumerAndOtherTenantIsIndependent" -noLogo` exited 1. The recording consumer saw both sources with the identical key. The unmodified builder passed the same test and full live-sidecar class.

### Local review readiness

On 2026-12-17, `uv run _bmad/method/scripts/tickets.py --project-root . find 34.7` resolved the exact plan path in File List to entry 7, actual in-review. C1 passed the final in-review comparison and prospective completion comparison with 16/16 after the seven named exclusions. C2 passed the three ordered phases, repeated discoveries and executions above. C3 passed in-review to built, with done prospective only after built. C4 passed the unique live ticket join. C6 found no checkpoint tables, no earlier plan history under `git log --format=%H -- "$plan"` and no dropped labels. All review work is complete. The attended build publishes built and leaves done to its owner.
