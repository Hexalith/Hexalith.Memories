---
title: 'Use registry model names on embedding requests for DW-44'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

DW-44 accepts mixed-case persisted embedding provider/model identifiers so previously saved values stay readable. Current configuration validation matches models case-insensitively, but outgoing requests use the persisted model's spelling. The same supported configuration can therefore pass validation yet send a different provider resource name.

At the embedding dispatch boundary, use the exact registered name for a validated model in single and batch Google and Ollama requests. Preserve persisted settings, indexed attribution, parser behavior, provider selection, credentials, rate limits, and validation rules. Verify the actual outgoing requests for both providers in both modes with case-sensitive synthetic endpoints and assert that the original model spelling is unchanged.

</frozen-after-approval>

## Implementation Notes

Code map: `EmbeddingProviderDefaults` resolves the registered model, `EmbeddingClient` dispatches both generation paths, and `GoogleEmbeddingProvider` and `OllamaEmbeddingProvider` build the real requests. Reuse the current embedding client tests and actor persistence coverage. Older Story 15.2 is historical evidence for compatibility only. The accepted mixed-case path and outbound model usage were checked against HEAD 5ebfb0945b6910ffcc6d32cd0ca795267e8b9f81.

Remediation runtime checklist: not applicable. This changes outbound model spelling only, not workflow orchestration, state cleanup, deduplication, or migration.

The existing validation pass now returns the exact matched registry spelling to the two real generation paths. Shared request dispatch copies the model into a request-only configuration only when its ordinal value differs. Provider selection, dimensions, auth inputs, fake embedding behavior, and original configuration (including casing) are unchanged.

Verification used `run-with-temp` and `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts"`. Both builds succeeded with no warnings or errors. Before the fix, direct xUnit execution with `-method "Hexalith.Memories.Server.Tests.Ingestion.EmbeddingClientBatchTests.Generate_MixedCaseConfiguration_UsesExactRegisteredWireModel"` reported 4 failures, all case-sensitive model refusals from the synthetic endpoint. After the fix, direct xUnit execution with `-class "Hexalith.Memories.Server.Tests.Ingestion.EmbeddingClient*" -class "Hexalith.Memories.Server.Tests.Ingestion.EmbeddingProviderDefaultsTests" -class "Hexalith.Memories.Server.Tests.Actors.TenantConfigurationActorTests"` passed all 395 cases with no skips. The four regression cases exercise the Google single path, Google batch path and every item model, Ollama single model, and Ollama batch model, and check that original configuration casing remains unchanged.

Independent review strengthened two wire assertions. The Google single-request fixture now refuses any conflicting body `model` field. The Ollama batch credential-refresh fixture uses mixed casing, verifies the canonical name in both request bodies and retains the old/new token, identical body, and refresh call assertions. The same Debug/source build completed with zero warnings and errors. The previous three `-class` selectors plus `-class "Hexalith.Memories.Server.Tests.Activities.Ingestion.GenerateEmbeddingActivityConfigTests" -class "Hexalith.Memories.Server.Tests.Activities.Ingestion.GenerateChunkEmbeddingsActivityTests"` passed all 410 cases with zero skips, including existing raw and chunk attribution checks that keep the configured model spelling.

## Review Triage Log

- Low, rejected. Both current registered names are lowercase, so the wire tests cannot distinguish lookup from case folding in isolation. Source inspection confirms the value is taken from the matched registry entry, not computed from input casing. A test-only alternate registry would add an unused production seam.
- Low, patched. The Google single-request fixture now refuses a separate body model, even when the path is correct.
- Low, patched. The Ollama credential refresh test checks model spelling on both sends and checks the refreshed bearer on the second.
- Low, patched. The reviewed focused run included the raw and chunk activity tests that pin persisted attribution casing.
