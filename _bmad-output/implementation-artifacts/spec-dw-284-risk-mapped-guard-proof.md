---
title: 'Verify the Story 9.2 integration guards for DW-284'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Close the outstanding Story 9.2 risk-mapped integration coverage in DW-284. Measure at least 50 successful event ingestions through the disposable Dapr conversation fixture, verifying both indexed embeddings and the published p50 under four seconds and p95 under seven seconds thresholds. Exercise a stub merge against an existing complete node in FalkorDB. Extend the historical replay harness with a pre-9.2 file workflow whose pending embedding task is delivered to the Story 9.2 worker, verifies the historical JSON shape and default payload kind, and completes with its original history intact. Reuse the live Conversation API smoke evidence already recorded in DW-275.

</frozen-after-approval>

## Implementation Notes

- Historical context classification: Story 9.2 is a historical reference for Risks 2, 11, 12, and 17. DW-275 and DW-279 provide verified current narrow patterns for the live conversation and replay fixtures.
- Scope proof: all edits attach missing guard evidence to DW-284. This standalone test item has no sprint row.
- The nightly Dapr test currently proves a single dual-embedding round trip. The FalkorDB suite exercises creating, enriching, and repeating a stub but does not apply the stub merge to a complete node. The DW-279 exact-history replay tests start only event workflows. These facts were verified in `EventIngestionPipelineIntegrationTests.Nightly.cs`, `BuildMergeStubNodeIntegrationTests.cs`, and `tests/tooling/workflow-replay-9-2`.
- Remediation runtime checklist: test-only workflow and database verification. Runtime workflow dispatch, cleanup, and rollback behavior are outside the change.

- The Risk 11 evidence is the archived DW-275 live Dapr case, which publishes an event through Dapr and verifies a nonempty AI-tagged description in the NL vector hash with the fixture's Conversation echo component.
- Source-reference Debug builds of `Hexalith.Memories.IntegrationTests.csproj` and `Hexalith.Memories.Integration.NightlyTests.csproj` passed with zero warnings and errors. The scratch fast assembly invocation with `-class Hexalith.Memories.IntegrationTests.Graph.BuildMergeStubNodeIntegrationTests` passed all five cases, including preservation of content, content hash, case, and non-stub state without adding a stub timestamp.
- `run-with-temp python3 tests/tooling/workflow-replay-9-2/verify.py` passed all four live cases. The new hold occurred at operation 6. The prior task input carried exactly `tenantId` and `contentText`. The Story 9.2 worker received that task, decoded the default `Payload` kind, and completed it once, preserving the original protobuf history prefix. The replay produced `NotApplicable` for NL and completed the same instance. The old event incompatibility control still refused operation 9 and recovered when the old worker returned.

- The detached source-reference Nightly build at `782660b4ffbeda110551ac7e8847928be948e4e0` with the test overlay passed with zero warnings and errors. The test assembly passed both `-method '*PublishViaDaprPubSub_MeetsDualEmbeddingFreshnessPercentiles'` and `-method '*PublishViaDaprPubSub_IndexesRawAndNaturalLanguageEmbeddingsWithinSevenSeconds'` (2 passed). That first run included syntactic search polling and final workflow verification in the timing. The reviewed run below measures vector visibility.

- The reviewed test finds the candidate in the event's source inventory and observes both embedding hashes and key-filtered KNN hits on both active Redis vector aliases. It takes the timing sample at the first successful paired lookups, with a 20 ms pause between unsuccessful polls. The syntactic API, graph, and workflow checks follow. This measures Redis vector visibility with the local Conversation echo component and fake embeddings. Hosted provider latency, public semantic search freshness, and concurrent publishing capacity need separate measurements.
- The reviewed detached builds of both integration projects passed with zero warnings and errors. The same two exact Nightly methods passed. The 50-sample vector-visibility run measured p50 294.3 ms, p95 392.2 ms, and max 728.8 ms. All 50 samples were under one second. All five focused FalkorDB tests passed again after the assertion-scope wording change.

## Review Triage Log

- Medium, patched. The measured interval now ends when both active Redis vector aliases return the exact new keys. The syntactic API, workflow, and graph checks run afterward.
- Medium, patched. The vector probe polls independently of the syntactic search helper. The documentation records the 20 ms pause between misses and the local fixture envelope.
- Medium, patched. The reviewed run records the 50-sample distribution and passing runtime results.
- Low, patched. The archived Conversation proof identifies the nonempty AI-tagged description it checks. The graph test identifies the fields and non-stub state it checks.
