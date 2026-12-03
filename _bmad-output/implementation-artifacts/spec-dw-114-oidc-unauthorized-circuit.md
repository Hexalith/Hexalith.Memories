---
title: 'Limit repeated Ollama OIDC authentication failures for DW-114'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Stop repeated Ollama gateway HTTP 401 responses from forcing a token refresh on every embedding request. Keep the existing single-refresh attempt, isolate the cooldown by tenant and authentication configuration, and admit one recovery probe at a time. Preserve typed redacted failures, caller cancellation, and the behavior of Google, HTTP 403, HTTP 429 and transient errors.

</frozen-after-approval>

## Implementation Notes

- The breaker opens after two gateway HTTP 401 responses on the same exchange, or a typed HTTP 401 from the token endpoint during acquisition or refresh. The failing request retains its existing exception and sanitized body. Later requests in the cooldown receive a typed 401 with a fixed message before secret retrieval, token acquisition or gateway I/O.
- Each server retains at most 4,096 failing scopes, keyed by an opaque digest of tenant, gateway, token endpoint, client ID, secret reference and scope. No token, fetched secret or response is retained. The monotonic cooldown lasts 30 seconds. Only the admitted half-open probe may close the circuit. A fresh authentication rejection restarts the cooldown. Cancellation and other failures release the probe without extending the cooldown or changing their error behavior. A healthy request admitted before the trip cannot close the circuit.
- At capacity, a new failure may reclaim an entry idle for ten minutes. It cannot displace a cooling scope or a running probe. If all entries remain active, only the previously untracked scope proceeds without this extra cooldown; other tenants are not globally paused.
- Remediation runtime checklist: in-process state only. The scope-keyed half-open owner is the only request that clears its cooldown. No Dapr dispatch, persisted tenant state, migration or rollback surface changes.
- Tenant isolation scope: the in-process Ollama authentication cooldown. `EmbeddingClientTests.OllamaRepeated401_FailsFastAcrossSingleAndBatchButNotAcrossTenantOrCredentials` proves that one tenant/configuration stops reaching the gateway and IdP while a second tenant with identical credential references and the original tenant with a changed client ID still succeed. The in-flight and capacity cases also prove older or foreign calls cannot evict an active probe.
- Verification used a `run-with-temp` tracked checkout of `3d032e4ad959344261c1dd77e69f59c01ba4e882` with the four code and test files overlaid, and only the recorded root submodule revisions. This isolated the change from other deferred items being edited in parallel.
- `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true -v:minimal` succeeded with zero warnings and errors.
- `DiffEngine_Disabled=true dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.EmbeddingClientTests" -class "*.EmbeddingClientBatchTests" -class "*.EmbeddingClientConfigTests" -class "*.EmbeddingClientRetryAfterParsingTests" -class "*.OidcTokenProviderTests"` passed all 203 selected cases, with zero skipped, failed or not run.

## Review Triage Log

- Medium, patched. A request started before a trip can finish with HTTP 401 after another request successfully recovers. Admissions carry the current scope generation, which changes at trip and recovery. Superseded attempts can release their admission but cannot change the active circuit. Healthy scopes are removed when their final request settles. The 4,096 bound applies to cooling and live scopes, not a persistent healthy cache.
- Medium, patched. A malformed successful status could close a half-open gate despite unusable output. Only a parsed result now closes it. A nested finally settles the probe even when response disposal throws. Malformed results, 429, 503 and disposal failure leave the expired cooldown intact for a subsequent single probe.
- Medium, patched. Provider-effective gateway URI and OIDC token-provider URI normalization make equivalent configuration spellings share a gate without conflating different gateways or token endpoints. Coverage pins different gateway hosts, case-sensitive paths and ports, token paths, client IDs, scopes and secret references.
- Post-review verification used the same Debug source build and five xUnit class selectors in a fresh `run-with-temp` checkout at `b514b55f90982f0dc79edbee34a33b84dbe95341`, overlaying the five in-scope code and test files. The build again returned zero warnings and errors. All 210 selected tests passed with no failures, skips, or not-run cases.

## Cross-Tenant Negative Evidence

**Surfaces:** The in-process tenant and credential-configuration scope of the Ollama authorization cooldown.

**Tests:** `EmbeddingClientTests.OllamaRepeated401_FailsFastAcrossSingleAndBatchButNotAcrossTenantOrCredentials`

**Command:** `dotnet exec "$TMPDIR/artifacts/bin/Hexalith.Memories.Server.Tests/debug/Hexalith.Memories.Server.Tests.dll" -class "*.EmbeddingClientTests"`

**Result:** A second tenant with the same credential references continues to reach the gateway while the failed tenant is short-circuited. The focused run containing this test passed all 210 cases.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/implementation-artifacts/spec-dw-114-oidc-unauthorized-circuit.md`
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingClient.cs`
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingOidcUnauthorizedCircuit.cs`
- `src/Hexalith.Memories.Server/Ingestion/EmbeddingProviderTransport.cs`
- `src/Hexalith.Memories.Server/Ingestion/OllamaEmbeddingProvider.cs`
- `tests/Hexalith.Memories.Server.Tests/Ingestion/EmbeddingClientTests.cs`
