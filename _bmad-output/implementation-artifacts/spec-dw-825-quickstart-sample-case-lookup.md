---
title: 'Find the existing quickstart sample case beyond the default page'
type: 'bugfix'
created: '2026-11-30'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Quickstart checks the default case-list page for its sample case. When newer cases fill the page, rerunning quickstart can create another sample case.

**Approach:** Let quickstart request the exact sample case name within its tenant. Apply the exact filter before the REST list limit and preserve the existing unfiltered list contract and deterministic selection among matches. Verify reuse with more cases than the default page can return.

</frozen-after-approval>

## Implementation Notes

- The existing tenant cases route accepts an optional ordinal exact-name filter. It applies the filter after checking stored tenant ownership and before sorting, limiting, and graph enrichment. Quickstart selects the newest matching case with case ID as its ordinal tie-breaker.
- The client uses query-form encoding to preserve trailing spaces, Unicode, and literal plus signs. With an earlier server that ignores `name`, the client filters the default page. Finding cases beyond that page requires the updated server.
- In a disposable standalone checkout, `dotnet build tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj -c Release --disable-build-servers -m:1` passed with zero warnings or errors. The xUnit v3 assembly passed all 52 tests selected by `QuickstartSampleFlowTests`, `QuickstartCommandTests`, `MemoriesClientTests`, and `MemoriesClientMockabilityContractTests`.
- `dotnet build tests/Hexalith.Memories.IntegrationTests/Hexalith.Memories.IntegrationTests.csproj -c Release --disable-build-servers -m:1` passed with zero warnings or errors. The xUnit v3 method `CaseEndpointIntegrationTests.ListCasesAsync_WhenFilteringByExactName_FindsAnOlderCaseWithinTheTenant` passed against the live Aspire topology. It checks the unfiltered 100-case default, exact Unicode and whitespace matching, tenant isolation, and the ordinal tie-break with `limit=1`.

## Review Triage Log

- Medium, existing mixed-version limitation. Older servers ignore the filter. The client checks exact names in the returned page and off-page reuse requires the updated server.
- Low, patched. The live REST regression now checks the newest matching timestamp and the ordinal ID tie-break before applying the limit.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/spec-dw-825-quickstart-sample-case-lookup.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Cli/Quickstart/QuickstartSampleFlow.cs`
- `src/Hexalith.Memories.Client.Rest/MemoriesClient.cs`
- `src/Hexalith.Memories.Server/Cases/CaseService.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `tests/Hexalith.Memories.Cli.Tests/Cli/QuickstartCommandTests.cs`
- `tests/Hexalith.Memories.Cli.Tests/Cli/QuickstartSampleFlowTests.cs`
- `tests/Hexalith.Memories.Cli.Tests/ClientRest/MemoriesClientTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Cases/CaseEndpointIntegrationTests.cs`

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant-scoped case listing and exact-name lookup in `CasesEndpoints.cs` and `CaseService.cs`.
**Tests:** `CaseEndpointIntegrationTests.ListCasesAsync_WhenFilteringByExactName_FindsAnOlderCaseWithinTheTenant`.
**Command:** `dotnet tests/Hexalith.Memories.IntegrationTests/bin/Release/net11.0/Hexalith.Memories.IntegrationTests.dll -method Hexalith.Memories.IntegrationTests.Cases.CaseEndpointIntegrationTests.ListCasesAsync_WhenFilteringByExactName_FindsAnOlderCaseWithinTheTenant`.
**Result:** One test passed with zero failures and zero skips. The filtered tenant response excluded a same-name case stored in another tenant and selected the expected match from its own tenant.
