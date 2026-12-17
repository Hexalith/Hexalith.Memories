---
title: 'Validate tenant identifiers against Identifier Grammar V1'
type: feature
ticket: 6
created: '2026-12-08'
status: done
baseline_revision: '501fe50395af32751f767db67ad22ce98b2dfe34'
route: full
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad/custom/story-scope-guard.md
  - _bmad/custom/story-phase-ledger.md
  - _bmad/custom/epic-ac-verification.md
  - _bmad/custom/remediation-runtime-checklist.md
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R4, R5, R9 (FR38, FR39, FR44 partial; AD-23)

**Problem:** No shared Identifier Grammar V1 tenant-ID validator exists in the codebase; existing guards (`TenantIdGuard` and `TenantIdContractValidator`) duplicate a broad `^[a-zA-Z0-9\-]+$` regex that admits caller-chosen, descriptive, and mixed-case tenant identifiers.

**Approach:** Add one shared, zero-folding Identifier Grammar V1 tenant-ID validator in `Hexalith.Memories.Contracts` backed by golden accept/reject tests and a table-driven destination conformance suite covering every destination tenant IDs reach today.

## Boundaries & Constraints

**Always:**
- Admit strictly `[abcdefghjkmnpqrstvwxyz][0123456789abcdefghjkmnpqrstvwxyz]{19}` (exact 20 ASCII lowercase Crockford characters starting with one of the 22 letters; excludes `i`, `l`, `o`, `u`, digits in position 0, uppercase, hyphens, whitespace, and non-ASCII).
- Reject all four AD-23 reserved platform names (`memories-platform`, `memories-tenants`, `memories-cases`, `memories-memory-units`) and all five reserved prefixes (`memories-`, `system-`, `operator-`, `dapr-`, `kube-`) explicitly using ordinal comparison, without case folding, trimming, truncation, or Unicode normalization.
- Return the exact input string unchanged on valid `Validate(...)` calls; throw `ArgumentNullException` on `null` and `ArgumentException` with non-reflecting messages on invalid inputs.
- Follow one C# type per `.cs` file, file-scoped namespaces, XML docs on public/internal members, and Shouldly assertions without explicit `using Xunit;`.
- Preserve all Story 34.33 V1 wire-contract register guards, `PublicContractSerializationCoverageTests`, `MemoriesJsonContextCompletenessTests`, and `ContractPersistenceSeparationTests`.

**Never:**
- Do not wire this validator into `TenantIdGuard`, `TenantIdContractValidator`, `TenantProvisioningInput`, `POST /api/v1/tenants`, `Client.Rest`, or any live HTTP/workflow/import boundary (owned by Stories 34.50 and 34.52).
- Do not implement AD-23 composite-key codecs (Story 34.7), Case/MemoryUnit ULID validation or issuance (Story 34.36), AD-21 register genesis/lineage (Story 34.51), or server-side tenant ID issuance (Story 34.52).
- Do not fold case, trim whitespace, normalize Unicode, or use a bare `$` regex anchor that permits trailing `\n`.
- Do not add new V1 wire DTOs, V1 wire error codes, or `Hexalith.*` assembly references to `Hexalith.Memories.Contracts`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| :--- | :--- | :--- | :--- | :--- |
| R4, R9 | Valid V1 tenant IDs across full Crockford alphabet | 20-char strings matching `[abcdefghjkmnpqrstvwxyz][0-9abcdefghjkmnpqrstvwxyz]{19}` (e.g., `a0000000000000000000`, `z9999999999999999999`, `abcdefghjkmnpqrstvwx`, `yz0123456789abcdefgh`) | `IsValid` returns `true`; `TryValidate` returns `true` with `None` and `null` error; `Validate` returns the exact original string reference unchanged | No error |
| R4, R9 | Null, empty, or whitespace-only | `null`, `""`, `"   "`, `"\t\n"` | `IsValid` returns `false`; `TryValidate` returns `false` with `NullOrEmpty` | `Validate` throws `ArgumentNullException` for `null` and `ArgumentException` for empty/whitespace |
| R5, R9 | Exact AD-23 reserved platform names | `memories-platform`, `memories-tenants`, `memories-cases`, `memories-memory-units` | Rejected without folding (`ReservedPlatformName`) | `Validate` throws `ArgumentException` |
| R5, R9 | AD-23 reserved platform prefixes | `memories-foo`, `system-1`, `operator-admin`, `dapr-sidecar`, `kube-public`, and 20-char prefix forms (e.g., `memories-0123456789a`) | Rejected without folding (`ReservedPlatformPrefix`) | `Validate` throws `ArgumentException` |
| R4, R9 | Mixed-case and uppercase (including cased reserved names) | `A0123456789abcdefghj`, `a0123456789Abcdefghj`, `MEMORIES-PLATFORM`, `System-0123456789abc` | Rejected without folding (`InvalidLeadingCharacter`, `InvalidCharacter`, or `InvalidLength`) | `Validate` throws `ArgumentException` |
| R4, R9 | Descriptive names, hyphens, underscores, colons, delimiters | `acme-corp`, `tenant_0123456789abc`, `a0123456789:bcdefghj`, `a0123456789-bcdefghj`, `tenant-a` | Rejected without folding (`InvalidLength` or `InvalidCharacter`) | `Validate` throws `ArgumentException` |
| R4, R9 | Wrong length and whitespace/newline padding | 19-char (`a0123456789abcdefgh`), 21-char (`a0123456789abcdefghjk`), leading/trailing space, trailing `\n` or `\r\n` | Rejected without trimming or `$`-anchor bypass (`InvalidLength`) | `Validate` throws `ArgumentException` |
| R4, R9 | Digit leading char and excluded Crockford letters (`i`, `l`, `o`, `u`) | `0abcdefghjkmnpqrstvw`, `i0123456789abcdefghj`, `a0123456789abcdefghi`, `...l`, `...o`, `...u` | Rejected (`InvalidLeadingCharacter` or `InvalidCharacter`) | `Validate` throws `ArgumentException` |
| R4, R9 | Non-ASCII / Unicode lookalikes & combining marks | Cyrillic `а` (`\u0430`), full-width `ａ`, Arabic-Indic digit `٠`, zero-width space `\u200B`, NFD combining accent | Rejected without Unicode normalization (`InvalidLeadingCharacter`, `InvalidCharacter`, or `InvalidLength`) | `Validate` throws `ArgumentException` |
| R4, R5, R9 | Destination conformance across all 4 active destinations | Conforming V1 tenant IDs rendered through `IndexSchemaDefinitions` (9 RediSearch index/alias builders + 13 Redis prefix/key builders), `DedupKeyBuilder`, `EventStoreDedupKey`, `PersistFailedUnitActivity`, `EmbeddingMigrationMarkerReader`, `GraphPublicationReadGate`, `SourcePublicationVisibility`, `TenantIngestionOwnership`, current Redis key families, FalkorDB raw `graphId`, and `NamingConventionEngine` (`ValidateKebabCase`, `GetPubSubTopic`, `GetProjectionChangedTopic`) | Valid syntax, bounded UTF-8 byte length (pure ASCII, zero truncation), exact ordinal case stability, and no delimiter/glob/Cypher collisions | No error |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidationFailure.cs` -- **create**: `public enum TenantIdentifierValidationFailure` (`None`, `NullOrEmpty`, `ReservedPlatformName`, `ReservedPlatformPrefix`, `InvalidLength`, `InvalidLeadingCharacter`, `InvalidCharacter`).
- `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidator.cs` -- **create**: `public static class TenantIdentifierValidator` exposing `RequiredLength`, `Pattern`, `ReservedPlatformNames`, `ReservedPlatformPrefixes`, `IsValid`, `TryValidate`, and `Validate`.
- `tests/Hexalith.Memories.Contracts.Tests/V1/Identifiers/TenantIdentifierValidatorTests.cs` -- **create**: golden accept/reject unit tests covering all grammar boundaries, full Crockford alphabet, excluded letters, reserved names/prefixes, mixed case, descriptive names, wrong length, trailing `\n`/`\r\n`, whitespace, Unicode lookalikes, and `Validate` return/exception semantics.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIdentifierDestinationConformanceTests.cs` -- **create**: table-driven destination conformance tests calling real production builders (`IndexSchemaDefinitions`, `DedupKeyBuilder`, `EventStoreDedupKey`, `PersistFailedUnitActivity`, `EmbeddingMigrationMarkerReader`, `GraphPublicationReadGate`, `SourcePublicationVisibility`, `TenantIngestionOwnership`), current Redis key family templates, FalkorDB raw `graphId` rendering (`ProvisionFalkorDbActivity.cs:42`), and `Hexalith.EventStore.Client.Conventions.NamingConventionEngine` (`ValidateKebabCase`, `GetPubSubTopic`, `GetProjectionChangedTopic`).
- `src/Hexalith.Memories.Contracts/V1/TenantIdContractValidator.cs` -- **do not modify** (legacy validator, replaced in Story 34.50).
- `src/Hexalith.Memories.Server/Activities/Indexing/TenantIdGuard.cs` -- **do not modify** (legacy validator, replaced in Story 34.50).
- `src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs` -- **reuse in tests** (`L118-271`: 9 RediSearch index/alias builders + 6 key-prefix builders + 7 key builders; visible via `InternalsVisibleTo`).
- `src/Hexalith.Memories.Server/Activities/Ingestion/DedupKeyBuilder.cs` -- **reuse in tests** (`L23-92`: `BuildKey`, `BuildTokenKey`, `BuildIdentityKey`).
- `src/Hexalith.Memories.EventStore/EventStoreDedupKey.cs` -- **reuse in tests** (`L16-17`: `Build`).
- `src/Hexalith.Memories.Server/Activities/Ingestion/PersistFailedUnitActivity.cs` -- **reuse in tests** (`L133-138`: `BuildHashKey`, `BuildSortedSetKey`).
- `src/Hexalith.Memories.Server/Migration/EmbeddingMigrationMarkerReader.cs` -- **reuse in tests** (`L254`: `GetActiveMarkerKey`).
- `src/Hexalith.Memories.Server/Ingestion/GraphPublicationReadGate.cs` -- **reuse in tests** (`L10-11`: `JournalKey`, `EpochKey`).
- `src/Hexalith.Memories.Server/Ingestion/SourcePublicationVisibility.cs` -- **reuse in tests** (`L50-52`: `Keys`, `KeyProvenance`, `Tombstone`).
- `src/Hexalith.Memories.Server/Ingestion/TenantIngestionOwnership.cs` -- **reuse in tests** (`L12-15`: `Key`, `Fence`, `PayloadUnits`, `Operations`).
- `src/Hexalith.Memories.Server/Activities/Tenants/ProvisionFalkorDbActivity.cs` -- **reference only** (`L42`: `string graphId = input.TenantId;`).
- `references/Hexalith.EventStore/src/Hexalith.EventStore.Client/Conventions/NamingConventionEngine.cs` -- **reuse in tests** (`L89-95` `GetPubSubTopic`, `L113-117` `GetProjectionChangedTopic`, `L127-143` `ValidateKebabCase`).

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidationFailure.cs` -- Create the public validation failure enum with XML docs for all failure categories -- Keeps each C# type in its own file and outside `Hexalith.Memories.Contracts.V1` wire DTO scanning.
- [x] `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidator.cs` -- Implement the shared Identifier Grammar V1 validator (`RequiredLength`, `Pattern`, `ReservedPlatformNames`, `ReservedPlatformPrefixes`, `IsValid`, `TryValidate`, `Validate`) using exact ordinal reserved checks and ASCII span Crockford validation with zero folding -- Delivers the single shared validator consumable by Contracts, Server, EventStore, Client.Rest, and Story 34.7.
- [x] `tests/Hexalith.Memories.Contracts.Tests/V1/Identifiers/TenantIdentifierValidatorTests.cs` -- Add comprehensive golden accept/reject tests covering every I/O matrix row (valid Crockford corpus, every valid leading/body char, every excluded letter `i`/`l`/`o`/`u`, leading digits, mixed-case, descriptive names, wrong lengths, whitespace/newline edge cases, Unicode lookalikes, all 4 reserved names, all 5 reserved prefixes, exact reference return, and non-reflecting exception semantics) -- Proves AC #1.
- [x] `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIdentifierDestinationConformanceTests.cs` -- Add table-driven destination conformance tests rendering conforming V1 tenant IDs into RediSearch index/alias names (all 9 builders), Redis key families (all accessible production builders + representative active key patterns), FalkorDB graph names, and `NamingConventionEngine` kebab-case topic segments (`ValidateKebabCase`, `GetPubSubTopic`, `GetProjectionChangedTopic`), asserting valid syntax, UTF-8 byte length bounds, ordinal case stability, and delimiter safety -- Proves AC #2.
- [x] Verify Release builds, comparable xUnit v3 Release discovery counts, focused new suites, and existing contract/serialization/register guard suites (`WireContractRegisterTests`, `PublicContractSerializationCoverageTests`, `MemoriesJsonContextCompletenessTests`, `ContractPersistenceSeparationTests`), then update `Implementation Notes`, `File List`, and `Change Log` -- Confirms zero regressions and full ledger compliance.

**Acceptance Criteria:**
- R4, R5, R9: WHEN `TenantIdentifierValidator` checks any candidate tenant ID, the system shall accept if and only if it matches `[abcdefghjkmnpqrstvwxyz][0123456789abcdefghjkmnpqrstvwxyz]{19}` and is neither an AD-23 reserved platform name nor prefixed by an AD-23 reserved platform prefix, rejecting mixed-case, descriptive, wrong-length, padded/newline, excluded-character, non-ASCII, and reserved inputs without folding, trimming, or normalizing them, verified by passing golden tests.
- R4, R5, R9: WHEN a table-driven conformance test renders conforming V1 tenant IDs into Redis keys, all 9 RediSearch index/alias names, FalkorDB graph names, and `Hexalith.EventStore`'s kebab-case topic segments via current production builders, the system shall produce renderings with valid syntax, bounded byte length without truncation, and ordinal case stability.
- R4, R5, R9: WHILE Story 34.6 is delivered ahead of Stories 34.50 and 34.52, the system shall leave `TenantIdGuard`, `TenantIdContractValidator`, V1 wire-contract snapshots, and `MemoriesJsonContext` serialization coverage unchanged and green.

## Implementation Notes

- Added `TenantIdentifierValidationFailure` and `TenantIdentifierValidator` under `Hexalith.Memories.Contracts.V1.Identifiers` (one C# type per file, file-scoped namespaces, CRLF line endings, XML docs, zero new project/package references).
- `TenantIdentifierValidator` validates strictly without case folding, trimming, truncation, or Unicode normalization: checks `string.IsNullOrWhiteSpace`, then exact ordinal `ReservedPlatformNames` (`memories-platform`, `memories-tenants`, `memories-cases`, `memories-memory-units`), then exact ordinal `ReservedPlatformPrefixes` (`memories-`, `system-`, `operator-`, `dapr-`, `kube-`), then exact length `20`, then ASCII Crockford leading letter (`[abcdefghjkmnpqrstvwxyz]`), then ASCII Crockford body characters (`[0123456789abcdefghjkmnpqrstvwxyz]`). `Validate(string)` returns the exact original string reference unchanged on success, throws `ArgumentNullException` on `null`, and throws `ArgumentException` with static non-reflecting messages on invalid inputs.
- Left `TenantIdGuard`, `TenantIdContractValidator`, `TenantProvisioningInput`, V1 wire-contract snapshots, and `MemoriesJsonContext` untouched as required ahead of Stories 34.50 and 34.52.
- Re-verified `remediation runtime checklist: not applicable` against the actual 5-file diff — no Dapr workflow orchestration/registration, shared/tenant state cleanup/dedup, or migration/rollback runtime surface was touched.
- Verification results (2026-12-08, Release):
  - `Hexalith.Memories.Contracts.Tests` Release build: 0 warnings, 0 errors; native xUnit `Test method:` discovery `353 → 368` (`+15`).
  - `Hexalith.Memories.Server.Tests` Release build: 0 warnings, 0 errors; native xUnit `Test method:` discovery `2738 → 2745` (`+7`).
  - `TenantIdentifierValidatorTests`: 81/81 passed (0 failed, 0 skipped).
  - `TenantIdentifierDestinationConformanceTests`: 372/372 passed (0 failed, 0 skipped), covering all 9 `IndexSchemaDefinitions` RediSearch index/alias builders (plus reflection inventory check), all 14 `IndexSchemaDefinitions` prefix/key builders + round-trip cross-tenant negative parse checks, `DedupKeyBuilder`, `EventStoreDedupKey`, `IngestDedupReservation`, `PersistFailedUnitActivity`, `EmbeddingMigrationMarkerReader`, `GraphPublicationReadGate`, `SourcePublicationVisibility`, `TenantIngestionOwnership`, `FailedNaturalLanguageEmbeddingRegistry`, `SourceInventoryStore`, `RefreshPublicationStore`, `RedisDerivedStoreService`, `RedisImportStagingStore` (`BuildKey` and `BuildChunkKey`), `RedisEmbeddingMigrationStore`, `RetryBackpressureStore`, `RetryWorkflowHistory` (`Units`, `Scheduling`, `Lease`, `Coverage`, `Unresolved`), `UnitOwnershipAuthority`, `WorkflowPayloadLedger`, representative active Redis key templates, FalkorDB raw `graphId` rendering (`ProvisionFalkorDbActivity.cs:42`) + AD-23 63-byte budget check, and `NamingConventionEngine` (`ValidateKebabCase`, `GetPubSubTopic`, `GetProjectionChangedTopic`).
  - `WireContractRegisterTests`: 42/42 passed; `PublicContractSerializationCoverageTests`: 151/151 passed; `ContractPersistenceSeparationTests`: 2/2 passed; `MemoriesJsonContextCompletenessTests`: 1/1 passed; full `Hexalith.Memories.Contracts.Tests` assembly: 755/755 passed (0 failed, 0 skipped).
  - `python3 references/Hexalith.Builds/check.py`: exited 1 solely because the 5 story files are uncommitted in the working tree (`module: commit all staged, modified and untracked inputs before checking`); re-run after committing before any push.

## Plan Change Log

- 2026-12-17. `built` to `done`. The tenant validator and all four destinations meet the criteria. C1 matched 5/5 paths with `git diff --name-status --no-renames -z 501fe503 f46ef4d6 --`. C2 reconciled both review rows with the Release commands in [Verification](#verification). Contracts went from 353 to 368 methods and Server from 2,738 to 2,745. The second review passed 81 validator and 372 destination cases. C3 and C4 passed when `tickets.py find 34.6` resolved this built plan alone for the prospective transition. C6 found no checkpoint tables. Applied `tickets.py mark 34.6 done`.

  The closeout rerun at `f46ef4d6` confirmed 368 Contracts methods and 81 passing validator cases. At that historical revision, `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1 -v:q` stopped at NU1903 for `Microsoft.Bcl.Cryptography` 10.0.2. The historical Server count comes from the final review. All five paths were unchanged at `b73c3fe4`, where the same build succeeded with audits enabled and `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class "*.TenantIdentifierDestinationConformanceTests" -noLogo` passed all 372 cases.

## Review Triage Log

### Pass 1 — `quick` lens (2026-12-08)

Verdict counts: `high: 1`, `medium: 1`, `low: 1`, `false: 1`, `maybe-false: 0`.

| Finding | Verdict | Route | Verified evidence and disposition |
| :--- | :--- | :--- | :--- |
| `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIdentifierDestinationConformanceTests.cs:216-256` (`RedisKeyFamilyBuilders_...` omitted verbatim non-truncated tenant preservation and ordinal case-stability assertions on Redis keys) | `high` | `patch` | Verified against diff lines 990–1030: AC #2 and I/O Matrix row 10 require syntax, non-truncation, and ordinal case stability on Redis keys. Re-engaged step-03 implementer; patched with explicit `embedsTenantDirectly` verbatim delimiter-bounded checks and `ToLowerInvariant()` checks on lowercase/digest keys and all non-ULID segments of ULID-bearing keys. Verified 342/342 passing. |
| `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIdentifierDestinationConformanceTests.cs:98-156` (`RedisKeyFamilyRenderings` omitted 12 accessible `internal static` production Redis key builders in `Server`) | `medium` | `patch` | Verified via `rg` across `RedisDerivedStoreService`, `RedisImportStagingStore`, `RedisEmbeddingMigrationStore`, `RetryBackpressureStore`, `UnitOwnershipAuthority`, and `WorkflowPayloadLedger`: all 12 `internal static` builders are callable via `InternalsVisibleTo`. Re-engaged step-03 implementer; added all 12 builders (+60 executed test cases: 282 → 342). Verified 342/342 passing. |
| `story-validate-tenant-identifiers-against-identifier-grammar-v1-plan.md:173` (`Epic AC Verification` marked Claim 6 `corrected` without editing `tickets.toml` or `archive-v6/epics.md`) | `false` | `rejected` | Checked against `step-01-clarify-and-route.md:51` ("Never write to a ticket file") and `step-04-review.md:64` (reject plan-only findings naming no code defect). `archive-v6/epics.md` is an archived v6 snapshot whose Story 34.24 and Story 34.51 entries already record the 2026-10-08 transfer of register genesis and lineage to Story 34.51; zero defect or deviation in product or test code. |
| `story-validate-tenant-identifiers-against-identifier-grammar-v1-plan.md` (plan file used LF instead of CRLF per `.editorconfig` / `.gitattributes`) | `low` | `patch` | Verified via `file` and Git CRLF warning against sibling Epic 34 plans and all 4 `.cs` files (all CRLF). Normalized plan file line endings to CRLF. |

### Pass 2 — `quick` lens (2026-12-08)

Verdict counts: `high: 0`, `medium: 2`, `low: 0`, `false: 0`, `maybe-false: 0`.

| Finding | Verdict | Route | Verified evidence and disposition |
| :--- | :--- | :--- | :--- |
| `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIdentifierDestinationConformanceTests.cs:105-165` (`RedisKeyFamilyRenderings` omitted 6 accessible `internal static` Server Redis key builders: `RetryWorkflowHistory.Units`, `Scheduling`, `Lease`, `Coverage`, `Unresolved`, and `RedisImportStagingStore.BuildChunkKey`) | `medium` | `patch` | Verified via `rg` and file reads (`src/Hexalith.Memories.Server/NaturalLanguage/RetryWorkflowHistory.cs:14-22`, `src/Hexalith.Memories.Server/Import/RedisImportStagingStore.cs:373-374`). Exhaustive `rg` across `Server` and `EventStore` confirmed these were the only 6 remaining omitted static Redis key builders. Patched `RedisKeyFamilyRenderings` with all 6 entries (+30 executed cases: 342 → 372/372 passing). |
| `story-validate-tenant-identifiers-against-identifier-grammar-v1-plan.md:108` (`## Implementation Notes` still reported stale pre-patch `282/282` count and omitted post-Pass-1 Server builder classes) | `medium` | `patch` | Verified at plan line 108 against `_bmad/custom/story-phase-ledger.md:91-99,198-201` (requires repairing stale permitted count references before status advancement). Patched `## Implementation Notes` to reconcile the post-Pass-2 `372/372` count and full covered builder inventory. |

## Design Notes

- **Sub-namespace `Hexalith.Memories.Contracts.V1.Identifiers`:** Mirrors `Hexalith.Memories.Contracts.V1.DerivedStores`, keeps Identifier Grammar V1 versioned alongside V1 contracts, makes the validator available to every `Hexalith.Memories.Contracts` consumer (`Server`, `EventStore`, `Client.Rest`, `Web`, `ServiceDefaults`, `Cli`, `Mcp`) with zero new project references, and avoids triggering `PublicContractSerializationCoverageTests` / `MemoriesJsonContextCompletenessTests` (which scan public concrete types directly in `Hexalith.Memories.Contracts.V1`) or Story 34.33's `WireContractRegisterTests`.
- **Direct ASCII span validation (no `$`-anchor newline pitfall):** In .NET `Regex`, `$` matches before a trailing `\n`. Checking `tenantId.Length == 20` and verifying each character against exact ASCII Crockford tables (`a..z` minus `i, l, o, u` for index 0; `0..9` plus those 22 letters for indices `1..19`) is allocation-free, immune to trailing `\n` and Unicode digit/lookalike matching, and never folds case.
- **Explicit ordinal reserved checks first:** Checking `ReservedPlatformNames` (`memories-platform`, `memories-tenants`, `memories-cases`, `memories-memory-units`) then `ReservedPlatformPrefixes` (`memories-`, `system-`, `operator-`, `dapr-`, `kube-`) using `StringComparison.Ordinal` ensures exact failure classification (`ReservedPlatformName` vs `ReservedPlatformPrefix`), honors AD-23's rule that any future reserved name/prefix added to the lists is enforced even if it conforms to the 20-char Crockford alphabet, and never case-folds inputs (cased variants like `MEMORIES-PLATFORM` still fail strictly under grammar checks).
- **Non-reflecting error messages:** Exception and `errorMessage` text describes the violated rule without echoing untrusted raw caller strings.

## Verification

**Comparable discovery commands (native xUnit v3 Release `Test method:` unit):**
- `dotnet build tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -list full -noLogo | rg -c "^    Test method:"` -- baseline: `353` methods.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo | rg -c "^    Test method:"` -- baseline: `2738` methods.

**Focused & required test commands:**
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.Identifiers.TenantIdentifierValidatorTests -noLogo` -- expected: all golden accept/reject tests pass with 0 failures, 0 skips.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Tenants.TenantIdentifierDestinationConformanceTests -noLogo` -- expected: all table-driven destination conformance tests pass with 0 failures, 0 skips.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.WireContractRegisterTests -noLogo` -- expected: Story 34.33 wire contract register remains green.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.PublicContractSerializationCoverageTests -noLogo` -- expected: public V1 serialization coverage remains green.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -class Hexalith.Memories.Contracts.Tests.V1.ContractPersistenceSeparationTests -noLogo` -- expected: Contracts assembly separation remains green.
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.NaturalLanguage.MemoriesJsonContextCompletenessTests -noLogo` -- expected: JSON source-gen completeness remains green.
- `python3 references/Hexalith.Builds/check.py` -- expected: exits 0 before any push.

**Superseded legacy governance gates (recorded per Story 34.1 / Story 34.8 precedent):**
- **Gate:** `tools/check-story-review-readiness.py`, `tools/check-story-file-scope.py`, `tools/check-story-slice-scope.py`, `tools/check-tenant-isolation-evidence.py`
- **Status:** Policy-superseded (deleted in commits `39d1ad8b` and `3ab602bb`)
- **Owner:** Hexalith.CiCd / Memories Maintainer
- **Replacement:** Manual Story Phase Ledger / `_bmad/custom/*` policy compliance plus `python3 references/Hexalith.Builds/check.py` before push.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| :--- | :--- | :--- |
| 2026-09-12 proposed Epic 34 story reservations | `anti-template` | Problem inventory only; current PRD, final spine, and source govern this independently observable slice. |
| Previously registered Story 34.6 definition ("Issue and validate opaque tenant identifiers") | `historical-reference-only` | Retain the ID and goal. Issuance moves to planned Story 34.52, register genesis to planned Story 34.51, and boundary enforcement to planned Story 34.50; the narrowed criteria were approved on 2026-10-08. |
| `src/Hexalith.Memories.Contracts/V1/DerivedStores/*` | `current-narrow-pattern` | Sub-namespace layout (`Hexalith.Memories.Contracts.V1.*`) and copyright/XML-doc conventions only; whole-story shape is not reused. |

### Slice Proof

One shared Identifier Grammar V1 tenant validator with golden accept/reject tests and table-driven destination conformance tests is the single independently demonstrable outcome. It is a new shared component in `Hexalith.Memories.Contracts` and is intentionally not wired into the existing `TenantIdGuard` or `TenantIdContractValidator` regexes in this story, because enforcing it there would reject every current tenant and test fixture before platform issuance exists. Story 34.7's issued-form codec consumes it; Story 34.51 owns AD-21 register genesis and lineage verification; Story 34.52 owns platform tenant ID issuance at provisioning; Story 34.50 owns boundary enforcement across routes, workflows, imports, and migrations. This story supplies no complete FR38, FR39, or FR44 qualification credit.

### Remediation Runtime Checklist Applicability

`remediation runtime checklist: not applicable — no Dapr workflow orchestration/registration, shared/tenant state cleanup/dedup, or migration/rollback runtime surface is touched.` Re-verify against the actual diff during development and review.

### Epic AC Verification

Verified 2026-12-08 against `main` at `501fe50395af32751f767db67ad22ce98b2dfe34`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| "TenantProvisioningInput currently accepts a TenantId field" | Existence / behavior / location | `rg -n "record TenantProvisioningInput\(string TenantId" src/Hexalith.Memories.Contracts/V1/TenantProvisioningInput.cs` | Line 9 matches verbatim. | `confirmed` |
| "Two duplicate tenant-ID validators use the same broad regex" | Existence / behavior / location | `rg -n 'GeneratedRegex' src/Hexalith.Memories.Contracts/V1/TenantIdContractValidator.cs src/Hexalith.Memories.Server/Activities/Indexing/TenantIdGuard.cs` | `^[a-zA-Z0-9\-]+$` at `TenantIdContractValidator.cs:48` and `TenantIdGuard.cs:41`. | `confirmed` |
| "Caller-chosen tenant IDs are public API and widely used" | Existence / location | `rg -n 'new TenantProvisioningInput\(' src --type cs -g '!*Test*'`; `rg -n 'new\(tenantId, tenantId\)' src/Hexalith.Memories.Server/EventStoreIntegration/RoutedTenantProvisioningStartupService.cs`; `rg -l 'new TenantProvisioningInput\(' tests \| wc -l` | `Client.Rest/MemoriesClient.cs:369` (shifted from historical line 282), startup service at line 99, and 13 test files construct `TenantProvisioningInput`. | `confirmed` |
| Tenant grammar `[abcdefghjkmnpqrstvwxyz][0123456789abcdefghjkmnpqrstvwxyz]{19}`; "Issuance requires AD-21's live register lineage"; reserved names and "the reserved prefixes" | Location / design | `SPINE="_bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md"; grep -n -o -F '[abcdefghjkmnpqrstvwxyz][0123456789abcdefghjkmnpqrstvwxyz]{19}' "$SPINE"; grep -n -o -F "Issuance requires AD-21's live register lineage" "$SPINE"; grep -n -o -F 'or beginning with the reserved prefixes' "$SPINE"` | Grammar and lineage rule at line 312; reserved names (`memories-platform`, `memories-tenants`, `memories-cases`, `memories-memory-units`) and reserved prefixes (`memories-`, `system-`, `operator-`, `dapr-`, `kube-`) at line 307 (shifted from historical lines 248/253). Design intent only. | `confirmed` |
| "No AD-21 register exists in code" | Existence / absence | `rg -l -i -e 'ErasedTenant' -e 'TenantTombstone' -e 'populationId' -e 'GenesisRecord' src --type cs` | No match, exit 1. Pattern-scoped. | `confirmed` |
| "Story 34.24 currently owns register genesis and the lineage check" | Location / dependency | `awk '/^### Story 34\.24:/,/^#### Dev Notes/' _bmad-output/initiative-memories/archive-v6/epics.md \| rg -o -e 'population genesis/revision' -e 'register lineage'`; `awk '/^### Story 34\.51:/,/^#### Dev Notes/' _bmad-output/initiative-memories/archive-v6/epics.md \| head -n 25` | No match in Story 34.24 (exit 1): `archive-v6/epics.md` already transferred register genesis and lineage verification from Story 34.24 to registered Story 34.51 on 2026-10-08 under standing approval. Historical ticket snapshot was pre-transfer; no scope change to Story 34.6. | `corrected` |
| "Tenant IDs reach Redis keys, RediSearch index names, FalkorDB graph names, and EventStore topics today" | Source behavior / location | `rg -n -o 'public static string Get\w*Name' src/Hexalith.Memories.Server/Infrastructure/IndexSchemaDefinitions.cs`; `rg -n 'string graphId = input.TenantId' src/Hexalith.Memories.Server/Activities/Tenants/ProvisionFalkorDbActivity.cs`; `sed -n '89,95p' references/Hexalith.EventStore/src/Hexalith.EventStore.Client/Conventions/NamingConventionEngine.cs` | 9 RediSearch index/alias builders in `IndexSchemaDefinitions.cs` (L118-229); FalkorDB graph named by raw `input.TenantId` at line 42; `NamingConventionEngine.GetPubSubTopic` calls `ValidateKebabCase` and renders `{tenantId}.{domain}.events`. | `confirmed` |

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-validate-tenant-identifiers-against-identifier-grammar-v1-plan.md` -- plan, ledger, and evidence.
- `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidationFailure.cs` -- Identifier Grammar V1 failure reason enum.
- `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidator.cs` -- shared Identifier Grammar V1 tenant validator.
- `tests/Hexalith.Memories.Contracts.Tests/V1/Identifiers/TenantIdentifierValidatorTests.cs` -- golden accept/reject unit tests.
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIdentifierDestinationConformanceTests.cs` -- table-driven destination conformance tests.

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-validate-tenant-identifiers-against-identifier-grammar-v1-plan.md`
- `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidationFailure.cs`
- `src/Hexalith.Memories.Contracts/V1/Identifiers/TenantIdentifierValidator.cs`
- `tests/Hexalith.Memories.Contracts.Tests/V1/Identifiers/TenantIdentifierValidatorTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantIdentifierDestinationConformanceTests.cs`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-12-08 | create-story | Authored v7 implementation plan for Story 34.6 with re-verified Epic AC Verification against `501fe503`, Historical Context Classification, Slice Proof, Remediation Runtime Checklist applicability (`not applicable`), and baseline Release discovery for both test projects. | `Hexalith.Memories.Contracts.Tests` Release: 353 → 353 native xUnit `Test method:` discovery records (phase +0, cumulative +0); `Hexalith.Memories.Server.Tests` Release: 2738 → 2738 native xUnit `Test method:` discovery records (phase +0, cumulative +0). Planned: ~20–30 new test methods across both suites. Exact commands under Verification. | matched 1/1 against `501fe50395af32751f767db67ad22ce98b2dfe34` (`git status --short -uall`: untracked plan file only). |
| 2026-12-08 | dev-story | Implemented `TenantIdentifierValidationFailure` and `TenantIdentifierValidator` under `Hexalith.Memories.Contracts.V1.Identifiers`, added golden accept/reject unit tests in `TenantIdentifierValidatorTests`, and added table-driven destination conformance tests in `TenantIdentifierDestinationConformanceTests`; verified Release builds, all new and guard suites, and full `Contracts.Tests` assembly with 0 warnings and 0 failures. | `Hexalith.Memories.Contracts.Tests` Release (`dotnet build tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -list full -noLogo \| rg -c "^    Test method:"`): 353 → 368 native xUnit `Test method:` discovery records (phase +15, cumulative +15; 81 executed cases in `TenantIdentifierValidatorTests`, 755/755 in full assembly); `Hexalith.Memories.Server.Tests` Release (`dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo \| rg -c "^    Test method:"`): 2738 → 2745 native xUnit `Test method:` discovery records (phase +7, cumulative +7; 282 executed cases in `TenantIdentifierDestinationConformanceTests`). | matched 5/5 against `501fe50395af32751f767db67ad22ce98b2dfe34` (`git status --short -uall`: 5 untracked story files; 0 out-of-scope edits). |
| 2026-12-08 | code-review | Completed Quick-lens review (final in-scope review chunk) and patched all verified actionable findings (1 high, 1 medium, 1 low; 1 false plan-only finding rejected): added explicit verbatim delimiter-bounded tenant preservation and ordinal lowercase case-stability assertions to `RedisKeyFamilyBuilders_RenderConformingTenantIdsWithValidSyntaxBoundedBytesAndNoDelimiterCollision`, added all 12 remaining accessible `internal static` Server Redis key builders (`RedisDerivedStoreService`, `RedisImportStagingStore`, `RedisEmbeddingMigrationStore`, `RetryBackpressureStore`, `UnitOwnershipAuthority`, `WorkflowPayloadLedger`) to `RedisKeyFamilyRenderings` (+60 executed cases: 282 → 342), and normalized plan file line endings to CRLF. Independently re-ran Release builds, comparable Release discovery, all new and guard test suites, corrected Epic AC Verification commands, one-type-per-file check (`2/2`), and remediation-checklist applicability (`not applicable`). | `Hexalith.Memories.Contracts.Tests` Release: 368 → 368 native xUnit `Test method:` discovery records (phase +0, cumulative +15 from 353; `TenantIdentifierValidatorTests` 81/81, `WireContractRegisterTests` 42/42, `PublicContractSerializationCoverageTests` 151/151, `ContractPersistenceSeparationTests` 2/2); `Hexalith.Memories.Server.Tests` Release: 2745 → 2745 native xUnit `Test method:` discovery records (phase +0, cumulative +7 from 2738; strengthened assertions + 12 additional Redis builders raising `TenantIdentifierDestinationConformanceTests` from 282 to 342/342 passing; `MemoriesJsonContextCompletenessTests` 1/1). Exact discovery commands under Verification. | matched 5/5 against `501fe50395af32751f767db67ad22ce98b2dfe34` (`git status --short -uall`: 5 untracked story files, all CRLF; 0 out-of-scope edits). |
| 2026-12-08 | code-review | Completed Pass 2 Quick-lens review on resumed `built` plan (final in-scope review chunk) and patched both verified findings (2 medium): added the 6 remaining accessible `internal static` Server Redis key builders (`RetryWorkflowHistory.Units`, `Scheduling`, `Lease`, `Coverage`, `Unresolved`, and `RedisImportStagingStore.BuildChunkKey`) to `RedisKeyFamilyRenderings` (+30 executed cases: 342 → 372/372) and reconciled stale test count and builder inventory in `## Implementation Notes`. Independently re-ran Release builds, pre- and post-patch comparable Release discovery, all focused/guard test suites, corrected Epic AC Verification claim check (Claim 6: Story 34.24/34.51), and remediation-checklist applicability (`not applicable`). | `Hexalith.Memories.Contracts.Tests` Release (`dotnet build tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Release/net11.0/Hexalith.Memories.Contracts.Tests.dll -list full -noLogo \| rg -c "^    Test method:"`): 368 → 368 native xUnit `Test method:` discovery records (phase +0, cumulative +15 from 353; `TenantIdentifierValidatorTests` 81/81, `WireContractRegisterTests` 42/42, `PublicContractSerializationCoverageTests` 151/151, `ContractPersistenceSeparationTests` 2/2); `Hexalith.Memories.Server.Tests` Release (`dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release -m:1 --nologo -v minimal && DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net11.0/Hexalith.Memories.Server.Tests.dll -list full -noLogo \| rg -c "^    Test method:"`): 2745 → 2745 native xUnit `Test method:` discovery records (phase +0, cumulative +7 from 2738; `TenantIdentifierDestinationConformanceTests` 372/372, `MemoriesJsonContextCompletenessTests` 1/1). | matched 5/5 against `501fe50395af32751f767db67ad22ce98b2dfe34` (`git diff --name-status 501fe50395af32751f767db67ad22ce98b2dfe34 -- <5 story paths>`: 5 in-scope story files, all CRLF; 2 pre-existing unrelated dirty-worktree files untouched and excluded). |
