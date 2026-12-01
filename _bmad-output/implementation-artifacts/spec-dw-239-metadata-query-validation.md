---
title: 'Validate the search metadata query for DW-239'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Bound the decoded REST metadata query to 8,192 UTF-8 bytes, using the existing default HTTP request-line budget. Reject NUL and non-whitespace control characters through the existing structured invalid-input response. Preserve free-text matching, ordinary whitespace, punctuation, and Unicode.

Given a valid metadata query, when the client selects any search axis, then the search receives the original input. Given an oversized query or disallowed control character, when the tenant submits it, then REST returns invalid input without dispatching search or case lookup. Preserve the existing authorization and tenant validation order.

</frozen-after-approval>

## Implementation Notes

- `SearchEndpoints` validates the decoded filter once for the shared REST route. The endpoint returns the structured error after authorization and tenant checks. It runs before source-type validation, case lookup, or axis dispatch. The telemetry path counts separators without allocating a split array and skips the count for a rejected filter.
- The route contract documents the 8,192-byte limit and notes that the transport can reject the encoded URL earlier. The bound matches the default Kestrel request-line budget.
- `SearchEndpointContractTests` exercises all axis branches, the exact UTF-8 limit, Unicode and punctuation preservation, authorization and tenant precedence, error audit redaction, and backend bypass for rejected filters.
- Remediation runtime checklist applicability is N/A for REST input validation.
- A disposable Debug source-reference build with `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0` passed with zero warnings and errors. `dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*SearchEndpointContractTests" -class "*RouteSurfaceContractTests"` passed all 61 cases. The scratch root linked the solution marker and source and documentation directories so the route checks could find their input files.
- Review expanded the rejection cases to semantic graph scoping, requests without a case, and overlapping source-type validation. It also checks the private metadata prefix in the serialized error response and audit. New positive cases prove forwarding through the default syntactic query and through pure graph candidate filtering. The same isolated build and focused test commands then passed zero warnings and errors and all 66 cases with no skips.

## Cross-Tenant Negative Evidence

**Surfaces:** Tenant authorization, case ownership, and tenant-scoped retrieval on `GET /api/v1/search`. The Story 20.2 denial-before-dependency boundary applies.
**Tests:** `SearchEndpointContractTests.SearchPreservesTenantRejectionWhenMetadataQueryIsInvalid`, `SearchEndpointContractTests.HybridSearch_TenantStateOutageFailsClosedBeforeRetrieval`, and `SearchEndpointContractTests.CaseScopedSyntacticSearch_VerifiesCaseOwnershipWithoutRequiringGraph`.
**Command:** `dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*SearchEndpointContractTests" -class "*RouteSurfaceContractTests"`.
**Result:** All 66 cases passed. A foreign tenant with malformed metadata received HTTP 403. The hybrid outage test verified that denial for a foreign tenant precedes Dapr tenant lookup, case reads, and Redis search. A case bearing a foreign tenant marker returned HTTP 404 before graph access.


## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-239-metadata-query-validation.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.Server/Endpoints/SearchEndpoints.cs`
- `tests/Hexalith.Memories.Server.Tests/Endpoints/SearchEndpointContractTests.cs`

## Review Triage Log

- Patched invalid filter handling to precede source-type validation after the tenant checks and added a test for the combined invalid inputs.
- Patched response and audit assertions to reject the supplied private prefix.
- Patched forwarding tests to exercise the separately constructed default, graph, and hybrid search requests.
- Patched the rejection matrix to exercise graph-scoped semantic search and a request without a case filter.
