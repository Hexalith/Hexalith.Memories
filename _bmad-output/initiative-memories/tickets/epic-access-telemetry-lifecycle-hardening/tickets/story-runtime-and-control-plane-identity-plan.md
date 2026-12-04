---
type: "chore"
ticket: 21
title: "Runtime and Control-Plane Identity"
status: "done"
baseline_revision: "905e6628bbb97787528ecbc635ebaf3bcf512366"
v6_key: "27-21-runtime-and-control-plane-identity"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-2.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-3.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-4.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-5.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-6.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md"]
---

# Runtime and Control-Plane Identity

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** DW-718 lacks real C1.15 evidence and independent review. Producer hardening is complete; capture remains awaiting-operator.

**Approach:** Once the approved target is eligible, reuse the read-only producer and obtain independent packet review. Record actual evidence; capture completeness alone supplies no acceptance.

## Boundaries & Constraints

**Always:** Use C1.15 / PG-ONPREM-1 on jpiquot@local / hexalith-memories, lifecycle-only selection, Ready stable containers, authenticated metadata, explicit alpha values, and disabled writes. Preserve the original handoff. Packets retain gateStatus: not-evaluated and productionGatePassed: false.

**Never:** Synthesize evidence, sample Server pods, expose credentials, overwrite packets, or bypass prerequisites. Repository manifest changes, runtime changes beyond the bounded live preparation authorized below, other gates, Production write activation, Story 27.4/A41 changes, dependencies, and Git mutations are outside scope.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Eligible target | Every story-required identity available | Immutable observed packet, then independent review | Capture alone supplies no acceptance |
| Ineligible target | No Ready pod or required runtime option | Preserve handoff; halt before capture | Record observed prerequisite blocker |
| Failed observation | Incomplete, secret-shaped, malformed, or drifting probe | Existing safe blocker and nonzero exit | No gate credit or fallback |
| Review incomplete | No explicit accepted disposition | DW-718 stays open | Never infer a pass |

## Decision

2026-10-04: The user chose to keep DW-718 awaiting an eligible operator-provided target. Resume read-only capture and independent review after readiness is supplied; no separate target-readiness proposal or deployment is authorized.

2026-10-04 superseding authorization: After receiving the concrete operator command sequence, the user instructed "do it yourself". This approves that plan and authorizes bounded live preparation of deployment/memories-access-telemetry on jpiquot@local / hexalith-memories: set Enabled=false, ComponentIsAlpha=false, AllowAlphaComponent=false on container lifecycle, scale from zero to one replica, wait for readiness, capture C1.15, and obtain independent review. Preserve its existing image digest; do not enable Production writes, alter Server/clock workloads or infrastructure, publish images, or mutate Git. If readiness fails, restore zero replicas with Enabled=false. The earlier preparation prohibition is superseded only for these steps.

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1.ps1` — sole producer; narrowly correct pod discovery/recheck output to metadata/status identity projection instead of full Pod spec. Keep the secret predicate, full decoded metadata scanning, all raw identity/readiness/drift checks, time/output bounds, and immutable packets unchanged.
- `deploy/kubernetes/base/access-telemetry-deployments.yaml` and `src/Hexalith.Memories.AccessTelemetry/Program.cs` — read-only contracts; actor registration remains available with lifecycle Enabled=false. Only live deployment/memories-access-telemetry may be prepared.
- Existing image: registry.hexalith.com/memories-access-telemetry@sha256:b3790e08c0091dfb723f6819e4706a6b1ef36a051b8c4afe38f5e362c5bdf8ea. Docker image inspection found the same digest, source repository label, and version 2.15.2-c1.114e8186; this is identity evidence, not image-signing or security acceptance.
- Preflight: current context jpiquot@local; lifecycle desired replicas 0 and live Enabled=true; Server references memories-production-config-4fk2cbg78f / ACCESS_TELEMETRY_ENABLED=false; PostgreSQL and Dapr resources are Ready. Do not log raw credentials, secret data, or complete environments.
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` — existing 27-method fixture; add meaningful coverage that irrelevant pod health-probe placeholder commands are excluded before scanning/hashing, secrets in selected identity fields still block, malformed projection pairs/types fail closed, and recheck uses the same safe projection. Update fake kubectl to honor the real range-framed output: one serialized two-field array per Pod, separated by newlines, including empty/one-field frames when a selected Pod lacks fields. Never flatten or drop frames. Preserve distinct per-pod status associations. Preserve the accepted-evidence governance test. Independently assert exactly one discovery identity hash and one recheck identity hash, computed from distinct safe phase responses.
- `deploy/kubernetes/base/access-telemetry-deployments.yaml` — read-only prerequisite input; zero replicas, alpha pair absent.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md` — original awaiting-operator handoff preserved unchanged as historical evidence; current capture residual is superseded by the accepted independent disposition below.
- `_bmad-output/initiative-memories/deferred-work.md` — DW-718 done after accepted independent real-packet review; DW-719/parser follow-ups resolved; DW-645 separate.

## Tasks & Acceptance

**Execution:**
- [x] `tools/verify-access-telemetry-c1.ps1` — collect metadata/status only at the kubectl output boundary for both initial discovery and recheck; reconstruct the expected PodList safely by reading one metadata/status pair frame per selected Pod, preserving raw types and excluding all spec/probe/environment payloads. A live read-only query validated `-o "jsonpath-as-json={.items[*]['metadata','status']}"` must preserve each Pod as its own array frame via `jsonpath-as-json={range .items[*]}{['metadata','status']}{end}`; a flat field-major union is rejected as a known-bad collection contract. Empty arrays, odd counts, null/scalar entries, missing identities/Ready containers, and changed membership fail closed. Keep projection parsing bounded and preserve secret scans before projection hashing.
- [x] `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` — regression-proof the real placeholder false positive without relaxing any selected-field secret rejection or identity checks, and run all updated fixture methods.
- [x] `deploy/kubernetes/base/access-telemetry-deployments.yaml` (read only) / live deployment/memories-access-telemetry — verify existing digest availability, apply the three authorized environment settings before scaling with current-replicas=0; wait up to 180 seconds for rollout. If it fails, inspect only secret-safe diagnostics and scale back to zero. Leave a successful target at one Ready replica with writes disabled.
- [x] `artifacts/access-telemetry-c1/C1.15` — recheck readiness; capture only when eligible, otherwise halt.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` — append independent reviewer disposition and exact artifact/command evidence.
- [x] `_bmad-output/initiative-memories/deferred-work.md` — close only DW-718 after accepted real evidence.

**Acceptance Criteria:**
- Given an eligible target, when capture succeeds, then its packet contains every story-required identity/hash and keeps the gate unevaluated.
- Given an ineligible target, when readiness is checked, then no capture/pass is claimed and the original handoff remains authoritative.
- Given review without complete acceptance evidence, when records are reconciled, then DW-718 stays open and Story 27.21 stays in-progress.
- Given accepted evidence, when close-out is proposed, then the packet and disposition are reviewable without granting other gates/write authority.

## Implementation Notes

2026-10-04 execution approved by the user after reviewing the exact preparation/capture command sequence. Follow commands sequentially with explicit --context jpiquot@local and -n hexalith-memories. Use kubectl set env deployment/memories-access-telemetry --containers=lifecycle AccessTelemetryLifecycle__Enabled=false AccessTelemetryLifecycle__ComponentIsAlpha=false AccessTelemetryLifecycle__AllowAlphaComponent=false; then kubectl scale deployment/memories-access-telemetry --current-replicas=0 --replicas=1; then bounded rollout checks. Re-read the runtime non-secret settings and Ready lifecycle/daprd status before the exact evidence command. Keep blocker packets immutable if capture fails and keep DW-718 open. Record capture/evidence commands and results in this spec and append a truthful dated story record. Independent review is performed after the implementation returns; until then do not close DW-718 or promote story/gate status. The first live capture discovered a genuine false positive in full Pod spec collection; the narrow discovery/recheck projection correction and its regressions below are necessary to complete the authorized capture. Do not weaken the secret predicate or metadata scan. Use narrow checks, then run the complete updated fixture matrix before independent review.

## Spec Change Log

- 2026-10-04 review iteration2: F1/F2/E1/E2 demonstrate that global JSONPath union omits absent fields and cannot recover their Pod association. Amend discovery/recheck to `jsonpath-as-json={range .items[*]}{['metadata','status']}{end}`, whose real client output is a sequence of array frames, one per selected Pod. Use bounded strict JSON sequence parsing, validate each frame has exactly two object values, and preserve its metadata/status association before any hash or exec. Empty sequence represents no selected Pods; an empty or one-field selected frame is malformed. KEEP all original block codes/secret predicates/decoded-name and full decoded selected-field checks, time/output/depth limits, identity/readiness/drift guards, neutral immutable packet fields, disabled target and historical accepted artifacts. Avoid new runtime/dependency requirements: prefer a small source-local Add-Type C# helper using existing Utf8JsonReader/JsonDocument.ParseValue to parse one value at a time and clone each frame; no external API/package/file is introduced. Strengthen exact per-pod image association and mixed-phase/reordered-recheck assertions (F4/F5/V2), retain exact-once distinct-phase provenance assertions, and apply the direct client-version/debt-metadata/source-retention corrections. Supplement the next independent packet review's extra disabled-setting query provenance. Final corrected source requires a new immutable live packet and accepted disposition again.

- 2026-10-04 review loop 1: B1/B2 demonstrate that kubectl JSONPath unions are field-major for multiple items, contradicting the initial plan's alternating-pair assumption. Amend the parser/fake contract to split the even array into metadata/status halves and associate their matching ordinal indices; reject every malformed object/type/identity/readiness/drift case as before. KEEP metadata/status-only collection, unchanged secret predicate and complete decoded scans before hashing, bounded parse/output/time limits, every existing identity/readiness/drift guard, immutable historical packets/review, disabled live settings and all authority boundaries. KEEP all existing regression/governance coverage from the saved pre-review copies; add V1's distinct-phase exact provenance assertions and B8's direct historical-comment wording correction. The known-bad multi-pod rejection must fail a red test before this fix. Final source changes require a new immutable live packet and independent packet-review disposition; preserve the previously accepted single-pod packet/review as historical and bind the current records to the newest accepted evidence.

- 2026-10-04: The first real capture returned `secret-shaped-output` during lifecycle-pods before exec. Secret-safe equality checks proved the matches occur in three health-probe command arrays containing the unchanged checked-in token placeholders, while annotations do not match. Request only pod metadata/status at kubectl output rather than collecting irrelevant specs. This retains the strict predicate instead of accepting credential-shaped raw output and prevents unwanted probe/environment material entering provenance. KEEP all prior identity/type/drift checks, full decoded metadata protection, existing blocker immutability, disabled Production writes, and unchanged other-gate authority. Source correction is required within the original delegated Story 27.21 implementation goal; this adds no deployment or gate.

## Review Triage Log

| ID / layer | Finding | Verdict | Evidence and route |
| :--- | :--- | :--- | :--- |
| B1 / blind | Real multi-pod JSONPath ordering breaks identity pairing. | medium | A secret-free two-context kubectl union query returned names then context objects, confirming field-major ordering; the parser consumes alternating objects and the reviewer reproduced a two-pod no-exec blocker. Routes to bad_spec with B2: the agent-owned plan supplied the wrong array-layout contract. |
| B2 / blind | Fake kubectl masks the real multi-pod ordering defect. | medium | The fake loops over pods before fields, while actual kubectl unions loop over fields before results. Existing multi-pod tests therefore exercise the wrong input. Same bad_spec root cause as B1; rederive parser and fake together. |
| B3 / blind | New projection path lacks duplicate/undecodable-name cases. | low | The new case matrix omits those cases, but both parsing paths invoke the unchanged bounded decoded-name preflight before conversion; existing parser regressions verify that shared helper. Additional path-specific matrix expansion is rejected as low-value complexity, with no demonstrated bypass. |
| B4 / blind | Selected-field tests omit encoded credential-property names. | low | Canary decoding is exercised on both selected fields/phases and the unchanged decoded-object walker enforces credential-property names; existing Dapr metadata regressions verify that same walker. No bypass was demonstrated. Reject low-value duplicate matrix expansion. |
| B5 / blind | Projection depth-30/31 boundary lacks dedicated cases. | low | The parser explicitly applies MaxDepth=30 before ConvertFrom-Json and catches rejection as a constant blocker. This is a missing boundary regression, not a demonstrated limit failure; reject extra boundary matrix complexity for the unchanged limit/helper contract. |
| B6 / blind | Ignored local artifacts cannot be retrieved from a fresh checkout. | low | This portability limitation is real and explicit: current evidence is local in ignored artifacts, with exact tracked hashes and disposition. It follows the existing capture storage contract, not the new parser. Defer a durable evidence retention/location follow-up; current workspace artifacts remain readable and independently verified. |
| B7 / blind | CI's tracked-reference test passes without local artifacts. | false | The test explicitly checks tracked governance and synthetic neutral producer behavior, not real-artifact integrity. The independent live review read all real files, verified hashes/modes and recovered all provenance, and root repeated those checks. Removing an ignored artifact cannot grant acceptance through this test; fresh-checkout behavior is intentional. |
| B8 / blind | Sprint comments still call old pending hardening current. | low | Historical dated comments retain the word Current beside the new accepted state. A direct wording correction to Historical avoids misleading readers without changing any state. Retain as patch after rederivation. |
| B9 / blind | Spec cites the replaced unavailable-target method as matrix evidence. | low | That named method actually ran in the recorded pre-reconciliation 30/30 lane and is preserved historical evidence; latest verification separately records the replacement. Reject the requested spec-only edit under the review rule. Current final coverage will also be audited after rederivation. |
| B10 / blind | Generic kubectl source labels need concrete follow-up. | low | The hash-bound pre-change source confirms ambiguous purpose/stream labels are pre-existing. Independent review recovered all six exactly; no current capture blocker. Defer a concrete label/stream regression and owner without changing immutable packets. |
| V1 / verification-gap | Tests allow both Pod projection hashes to disappear. | medium | Pre-verified reviewer mutation removed both Add-SourceHash calls and three relevant methods still passed. Add independent exact-once discovery/recheck source/hash assertions using distinct safe phase responses. Retain patch with rederivation. |

Edge-case-hunter returned no findings. All three layers completed before this triage. B1/B2 require one agent-owned plan correction; the frozen user authorization is unchanged. No high finding, intent gap, or external approval is needed.


### Review Loop 1 Final Layers

| ID / layer | Finding | Verdict | Evidence and route |
| :--- | :--- | :--- | :--- |
| F1 / blind | Even union can place metadata in the status half and still succeed. | medium | Reviewer reproduced a four-object projection emitting observed instead of rejecting the malformed status role. Root traced the phase filter skipping the unmatched object. Together with E1/E2, this is bad_spec: a flat union loses per-pod field arity. |
| F2 / blind | Missing selected fields can disappear at collection. | medium | The flat union omits absent fields; an entire row can disappear and two missing statuses shift half boundaries. Preserve each selected row as its own pair frame before parsing. Same bad_spec framing root cause as F1/E1/E2. |
| F3 / blind | Retained casts accept malformed singleton-array identities. | low | Reviewer reproduced initial phase/label and recheck name/UID/label/image arrays being coerced. These comparison casts predate the change; actual Kubernetes typed fields are strings, but fake malformed observations expose the limitation. Defer explicit raw-type validation with a named owner and negative criteria. |
| F4 / blind | New pairing test passes reversed status assignment. | medium | Reviewer mutation reversed the status-half index and the new method still passed because both relevant status values match. Strengthen the test with distinct allowed image-ID strings sharing a digest and exact per-pod image assertions. Retain patch through rederivation. |
| F5 / blind | Mixed Running/Pending pairing is unverified. | medium | V2 independently reproduced a wrong Pending pod observation under reversed association with otherwise passing multi-pod methods. Same verification root cause as F4/V2. Add exact Running name/UID and reordered-recheck coverage. |
| F6 / blind | Pod stderr provenance is no longer hashed. | low | SkipSourceHash intentionally excludes raw stdout/stderr before decoded selected-field validation; required Pod identity/readiness provenance is present and independently matched. Missing warning hashes are a real minor diagnostic limitation, not missing identity evidence. Reject new helper branches/parameters solely to hash normally empty stderr. |
| F7 / blind | Capture client version is unrecorded. | low | JSONPath behavior was directly validated with the installed client, but its version was not written to the story. A direct read-only version observation and story note resolves this without changing packet semantics or claiming a new gate. Retain direct documentation patch. |
| F8 / blind | New deferred follow-ups lack explicit IDs/statuses. | low | The two root-owned entries follow the rendered append shape but lack the ledger's fuller tracking fields. Correct those task-owned entries directly with stable IDs/open statuses, owners and acceptance/reopen criteria; no existing debt disposition changes. |
| F9 / blind | Retention should include bound collector source versions. | low | Historical packets bind intermediate source bytes; those bytes were only preserved in temporary files. Extend the existing retention follow-up and preserve exact hash-bound source snapshots locally before rederivation. This direct correction grants no archive publication/Git authority. |
| F10 / blind | Disabled-setting review observations lack recorded query hashes. | low | The story/spec already record exact preparation and read-only setting commands and the independent review observed the actual false values. Supplement the next independently required final packet review with exact secret-safe read-only query arguments and allowlisted output hashes for these settings; it remains scoped observation, not Production qualification. |
| E1 / edge | Missing statuses shift boundaries and attribute Running state to Pending sibling. | medium | Reviewer reproduced [M1,M2,M3,M4,S1,S2] yielding observed identity for Pending pod2 rather than Running pod1. Same bad_spec framing root cause as F1/F2. |
| E2 / edge claim | Claimed safe per-pod reconstruction fails missing fields. | medium | Verified by E1's concrete wrong-pod capture; positional half-splitting cannot preserve omitted-field arity. Same bad_spec root cause; preserve per-pod frames instead. |
| V2 / verification-gap | Mixed-phase association regression survives main tests. | medium | Pre-verified mutation passed three principal multi-pod methods yet selected Pending identity in a mixed-phase fixture. Add exact Running name/UID with Pending sibling and reordered recheck. Same surviving test patch as F4/F5. |

All three final layers completed before this triage. A runtime slot limit delayed the third launch until one reviewer completed; no findings were classified or acted on before all three reported. No intent gap or frozen authorization change is required. Review iteration2 replaces the lossy global union layout with one bounded JSON pair frame per selected Pod, while keeping all successful capture/governance and secret/type/drift constraints.


### Review Iteration2 Final Layers

| ID / layer | Finding | Verdict | Evidence and route |
| :--- | :--- | :--- | :--- |
| R1 / blind | Null/invalid phase and incomplete Pending identity can be ignored beside Running sibling. | low | Root reproduced all three exit-zero observations on both current and baseline 905e6628 collectors, using the same current fake and synthetic scenarios. These malformed synthetic observations are pre-existing; defer selected-Pod schema validation with explicit phase/identity criteria. |
| R2 / blind | Dapr id/runtimeVersion singleton arrays coerce to valid scalar identities. | low | Root reproduced observed packets with both fields as arrays on current and baseline collectors. The unchanged string casts cause this malformed-response limitation; defer explicit Dapr scalar types and negative regressions. Current real fields were independently observed as strings. |
| R3 / blind | Restart counts can change between discovery/recheck without blocking. | medium | Root increased both containers' restart counts and reproduced observed on current and baseline collectors. Pre-existing recheck compares Ready/UID/label/image but no process-instance marker; defer restart/container-instance drift protection. The accepted real packet's initial/rechecked hashes match and independent live reads report zero restarts, so this synthetic pre-existing limitation does not falsify current acceptance. |
| R4 / blind | Embedded manifest annotations qualify top-level spec exclusion. | low | Root's manifest-bearing metadata annotation with a probe placeholder returns the same secret-shaped-output blocker on current and baseline, correctly before selected-output provenance. The query excludes the top-level Pod spec; arbitrary selected metadata strings remain scanned. Retain a direct Story wording qualification, reject extra collection guards or duplicate secret-test branches; no predicate relaxation. |
| R5 / blind | Sequence-parser depth boundaries lack a dedicated selected-frame regression. | low | carried B5: MaxDepth=30 is explicitly enforced by the selected-frame parser; no demonstrated limit failure. Same missing selected-projection boundary matrix claim remains rejected as low-value test complexity. |
| R6 / blind | Selected-frame tests omit duplicate/undecodable decoded names. | low | carried B3: each selected frame invokes the unchanged recursive decoded-name preflight before conversion, whose helper behavior is covered by the existing parser tests. Same integration-matrix expansion remains rejected; no bypass demonstrated. |
| R7 / blind | Six source labels remain generic kubectl:. | low | carried B10/Follow-up: unchanged interpolation and independently recovered exact mapping remain documented. Existing 27.21-C1.15-SOURCE-LABELS owns the correction/regression; do not append or patch again. |
| R8 / blind | Discarded Pod projection bytes cannot be recomputed after live metadata changes. | low | The current and baseline source hash raw observation text and do not persist that text; packet observations omit transient metadata/status details. Independent review recomputed every hash against matching live bytes, establishing capture-time provenance. Defer future reconstructible secret-safe projection retention; preserve existing packets and state the temporal verification limit. |
| R9 / blind | Story Dev Notes still call the pass in-progress and real evidence unavailable. | low | The cited undated Dev Notes were accurate before this transaction but now conflict with accepted current capture. Direct Story correction must label initial hardening as historical and distinguish checked-in zero-scaled inputs from the authorized live captured target. Retain patch. |
| R10 / blind | Spec does not yet record the post-constant-change focused governance result. | low | Root actually ran the affected method successfully (1/1 in 3.155 seconds); reviewer independently reran it (1/1 in 3.504 seconds). This is no verification failure. Reject a fix whose sole target is this build's spec; normal final execution reporting records completed checks separately. |
| E3 / edge | Singleton-array Running phase is coerced. | low | carried F3: unchanged ordinal phase casts retain the documented pre-existing raw-type limitation. Existing 27.21-C1.15-RAW-IDENTITY-TYPES owner/criteria cover it; no duplicate deferral or patch. |
| P1 / parent | Blank line separates the new iteration2 Change Log row from its table. | low | Parent staged-diff audit found the standalone row after an empty line. Delete that separator and keep the row inside the existing table; direct documentation-only patch. |

All three layers reported before triage. A runtime thread limit delayed the verification-gap launch until the edge reviewer completed; no finding was classified or acted on before all three had reported. Verification-gap returned no findings and independently ran the three framed methods: 3/3 passed in 28.948 seconds. Root verification transcript is `/tmp/c1-15-review3-root-finding-verification.log`; it uses only synthetic targets and exact baseline/current collectors. No new framing, secret-protection, provenance-association or gate-authority defect remains. Survivors route only to direct Story documentation patches and pre-existing deferred work; no intent_gap, bad_spec, source change or recapture is required.

## Design Notes

2026-10-04 resumed DW-718 investigation: read-only checks again found no selected lifecycle pods and desired replicas 0 for both live Deployments. Repository Production inputs still omit the explicit alpha pair; the C1.15 evidence directory is absent. The existing capture-only scope cannot satisfy target readiness, and no remaining producer defect was identified. The user resolved prerequisite ownership by retaining the operator handoff. No live capture or independent packet review is possible yet.

2026-10-03: no documented open producer defect. Live pods are absent; both Deployments have desired replicas 0. Evidence directory and explicit base alpha settings are absent. Prerequisite ownership was resolved on 2026-10-04 by retaining the operator handoff; no irreversible action is authorized. Conditional footprint: packet and two evidence records. Only this draft has been written.

## Verification

2026-10-04 pre-correction baseline: the exact directory-wide fixture command passed 27/27 methods in 243.840 seconds. Collector source was unchanged during that run. Aspire describe found no running standalone Memories AppHost; an unrelated Tenants AppHost is running and must not be stopped or changed. The required Memories startup baseline is being attempted before source edits.

- `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry --request-timeout=15s -o json` — exit 0, items: [].
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k unavailable_production_target -v` — passed 1/1 in 0.012 seconds.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — passed, one story checked.
- `git diff --check` — passed on the unchanged tracked tree.

Conditional capture command:

`pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15`

Live capture was not run; no packet or gate disposition was produced.

2026-10-04 readiness and governance recheck:

- `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry --request-timeout=15s -o 'jsonpath={range .items[*]}{.metadata.name}{"\t"}{.metadata.uid}{"\t"}{.status.phase}{"\t"}{range .status.conditions[?(@.type=="Ready")]}{.status}{end}{"\n"}{end}'` — exit 0, empty output: no selected lifecycle pods.
- `kubectl --context jpiquot@local -n hexalith-memories get deployment memories-access-telemetry memories-access-telemetry-clock --request-timeout=15s -o 'jsonpath={range .items[*]}{.metadata.name}{"\t"}{.spec.replicas}{"\t"}{.status.readyReplicas}{"\n"}{end}'` — exit 0; both desired replica counts are 0, with no ready replicas reported.
- Repository input inspection — both Production patch entries are `replicas: 0`; neither explicit alpha environment name appears in the base Deployments; `artifacts/access-telemetry-c1/C1.15` does not exist.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k unavailable_production_target -v` — passed 1/1 in 0.013 seconds; this fixture supplies no running-target gate credit.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — exit 0, exactly one story checked.
- `git diff --check` — exit 0. The untracked-draft `git diff --no-index --check -- /dev/null _bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-6.md` returned 1 with no diagnostics, the expected new-file difference result.

DW-718 remains open; Story 27.21 remains in-progress and C1.15 remains pending / not complete. The original awaiting-operator handoff is authoritative. Only this existing draft was updated; its prior evidence is preserved and its frozen intent contains only the explicitly chosen handoff decision.

2026-10-04 handoff decision: keep this draft pending an eligible operator-provided target. Planning approval and implementation have not occurred. The user requested a next-step resume prompt; no capture or reviewer disposition was produced.

## 2026-10-04 Authorized Live Execution

The superseding preparation authorization was executed on `jpiquot@local` / `hexalith-memories`. Preparation and readiness succeeded; the unchanged producer then halted on the real pod-list response with `secret-shaped-output`. This is a failed observation, not a complete identity capture or an accepted C1.15 packet. Independent review remains pending after this implementation handoff. DW-718 stays `open`, Story 27.21 stays `in-progress`, and C1.15 stays `pending` / `not complete`.

### Preparation and Readiness Evidence

- `kubectl --context jpiquot@local -n hexalith-memories config current-context` — exit 0; `jpiquot@local`.
- `docker image inspect registry.hexalith.com/memories-access-telemetry@sha256:b3790e08c0091dfb723f6819e4706a6b1ef36a051b8c4afe38f5e362c5bdf8ea --format '{{json .RepoDigests}} {{index .Config.Labels "org.opencontainers.image.source"}} {{index .Config.Labels "org.opencontainers.image.version"}}'` — exit 0; the existing local image includes the approved registry digest, source `https://github.com/Hexalith/Hexalith.Memories`, and version `2.15.2-c1.114e8186`. This supplies identity/availability evidence only.
- `kubectl --context jpiquot@local -n hexalith-memories set env deployment/memories-access-telemetry --containers=lifecycle AccessTelemetryLifecycle__Enabled=false AccessTelemetryLifecycle__ComponentIsAlpha=false AccessTelemetryLifecycle__AllowAlphaComponent=false --request-timeout=15s` — exit 0; environment updated while desired replicas remained 0. A filtered Deployment reread confirmed all three literal `false` values and the unchanged approved image digest before scaling.
- `kubectl --context jpiquot@local -n hexalith-memories scale deployment/memories-access-telemetry --current-replicas=0 --replicas=1 --request-timeout=15s` — exit 0; scaled.
- `kubectl --context jpiquot@local -n hexalith-memories rollout status deployment/memories-access-telemetry --timeout=180s --request-timeout=15s` — exit 0; successfully rolled out within the bound.
- `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry --request-timeout=15s -o 'jsonpath={range .items[*]}{.metadata.name}{"\t"}{.metadata.uid}{"\t"}{.status.phase}{"\t"}{.metadata.deletionTimestamp}{"\t"}{range .status.conditions[?(@.type=="Ready")]}{.status}{end}{"\n"}{range .status.containerStatuses[*]}{.name}{"\t"}{.ready}{"\t"}{.restartCount}{"\t"}{.imageID}{"\n"}{end}{end}'` — exit 0; one stable Running/Ready pod `memories-access-telemetry-cb49f44d-7q5qs`, UID `44a5b318-51bd-4c84-9289-a864343cfd4e`. Both `lifecycle` and `daprd` are Ready with 0 restarts. Lifecycle imageID retains the approved digest; daprd imageID is `ghcr.io/dapr/daprd@sha256:b7f7d296f01f0b4b82bf3c5f087ecf26165ce08caf3e87f94b8c72b9e11873f8`.
- `kubectl --context jpiquot@local -n hexalith-memories exec memories-access-telemetry-cb49f44d-7q5qs -c lifecycle --request-timeout=15s -- /bin/sh -ec 'printf "Enabled=%s\nComponentIsAlpha=%s\nAllowAlphaComponent=%s\n" "${AccessTelemetryLifecycle__Enabled-__MISSING__}" "${AccessTelemetryLifecycle__ComponentIsAlpha-__MISSING__}" "${AccessTelemetryLifecycle__AllowAlphaComponent-__MISSING__}"'` — exit 0; all three running non-secret values are `false`.
- `kubectl --context jpiquot@local -n hexalith-memories get deployment memories-access-telemetry memories-access-telemetry-clock --request-timeout=15s -o 'jsonpath={range .items[*]}{.metadata.name}{"\t"}{.spec.replicas}{"\t"}{.status.readyReplicas}{"\n"}{end}'` — exit 0; lifecycle desired/Ready replicas `1/1`, clock desired replicas `0`. No Server/clock workload or infrastructure was changed.

### Capture and Safe Blocker Evidence

- `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` — exit 1; emitted [the real immutable blocker packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T091704026Z-c37b747735b14e19a30a867e1ac31c3b.json).
- Packet capture time: `2026-10-04T09:17:02.8966635+00:00`; SHA-256 `d2c45271e58086e57f8f551ee04363961fd388f8103a5b158d729d8ba0da6d12`; file mode `0444`, 1,528 bytes. Exactly one packet exists in the evidence directory; it was not overwritten. The artifact is local evidence under the repository's ignored `artifacts/` directory.
- The packet records `producerStatus: blocked`, blocker `secret-shaped-output`, `gateStatus: not-evaluated`, `productionGatePassed: false`, and `productionLifecycleWrites: not-evaluated`. Observations remain empty. Its command ledger ends at `lifecycle-pods`, before any producer exec, metadata, or alpha probe. The producer source hash is `7a1a00a9ddf0dcaf1f1b295b7c3d62b7877443048689cc393cf75b1ed06317b8`.
- A read-only in-memory diagnostic around `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry --request-timeout=15s -o json` emitted only predicate/equality booleans: the pod list and all three lifecycle exec-probe command arrays match the unchanged secret predicate; metadata annotations do not. Each live probe array equals its checked-in `dapr-api-token: ${APP_API_TOKEN}` credential-placeholder template. This isolates a producer false positive on those templates without printing raw pod data, credential values, or complete environments. No raw diagnostic response was saved or added to packet provenance.
- A focused Python packet check passed: exact approved target/profile/selector, blocked/unevaluated states, safe blocker, empty observations, absence of producer exec commands, 64-character SHA-256 ledger entries, producer-source hash equality, sole packet count, mode `0444`, and unchanged packet SHA-256.

The successful prepared target remains at one Ready lifecycle replica with `Enabled=false` and both alpha values `false`, as authorized. Readiness did not fail, so the zero-replica failure rollback was not invoked. Further capture is halted; the blocker packet is preserved for independent review. Producer/fixture/manifest changes and a blocker bypass are outside this spec. The original awaiting-operator handoff remains unchanged; complete real identity evidence and accepted independent review are still missing. No Git mutation, write enablement, other gate, Story 27.4, or A41 status change occurred.

## 2026-10-04 Projection Correction and Successful Recapture

This section supersedes the first-attempt capture halt after the root workflow revised the agent-owned implementation tasks to correct the discovered producer defect. The frozen authorization and the first immutable blocker packet are unchanged. No further runtime preparation was needed.

- `tools/verify-access-telemetry-c1.ps1` now requests `-o "jsonpath-as-json={.items[*]['metadata','status']}"` for discovery and recheck. The bounded parser requires an array of metadata/status object pairs, rejects duplicate/undecodable property names before conversion, preserves raw field types, and reconstructs the existing PodList shape. Empty arrays flow to the existing no-running/membership blockers; odd/null/scalar/array entries fail with `malformed-pod-list-json`. The existing raw secret predicate and full decoded metadata walker are unchanged. Decoded selected pod fields are scanned before projection-only hashes enter provenance. All original name/UID uniqueness, Ready-container, lifecycle label, stability, image, and recheck drift checks remain intact; no full Pod spec/probe/environment material is requested or hashed.
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` now honors the requested kubectl output and adds three methods: real probe-placeholder/environment exclusion with identical observations/ledgers and no full-pod hashes; literal/encoded selected-field secret rejection before provenance in discovery and recheck; and malformed array/pair/type/empty projection blockers in both phases. Existing assertions retain typed identities and fail-closed rechecks. Test delta `+3` (`27 -> 30` methods); no expectations were weakened.
- Required pre-source baseline (performed by the root workflow): `aspire start --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj --non-interactive` exited 0; `aspire describe` observed lifecycle and clock resources Running and some unrelated eventstore/MCP Dapr helpers Finished. This is observed baseline state, not an assertion that every AppHost resource is healthy. Root cleanup completed: `aspire stop --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj --non-interactive` exited 0 for only this newly started Memories AppHost. The Kubernetes capture target is unaffected; the user-owned Tenants AppHost was not stopped.
- Red regression: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k pod_probe_templates -v` failed 1/1 against the old collector in 3.818 seconds, reproducing the real false positive.
- Focused updated lane: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k pod_ -v` passed 9/9 methods in 102.403 seconds, including all three new regressions and retained identity/readiness cases. PowerShell parser and Python AST syntax checks passed. Source whitespace checks passed.
- Before recapture, the same filtered pod readiness and three-value in-container commands recorded above were repeated with exit 0: the same pod/UID is stable Ready, both containers have 0 restarts, the lifecycle image digest is unchanged, and `Enabled`, `ComponentIsAlpha`, and `AllowAlphaComponent` are all `false`.
- `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` — exit 0; emitted [the real observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T093016130Z-c77f2729e2e249228379aac843de4b03.json). Capture time `2026-10-04T09:30:13.3369066+00:00`; SHA-256 `df2fd0177b63d4a7caf69e6ea8c21ace74eabf183545b0e9c8cc82dce81ac5ab`; mode `0444`; 4,429 bytes. The first blocker's hash remains `d2c45271e58086e57f8f551ee04363961fd388f8103a5b158d729d8ba0da6d12`; both files are preserved.
- The observed packet records pod `memories-access-telemetry-cb49f44d-7q5qs`, UID `44a5b318-51bd-4c84-9289-a864343cfd4e`, Dapr runtime `1.18.1`, daprd digest `sha256:b7f7d296f01f0b4b82bf3c5f087ecf26165ce08caf3e87f94b8c72b9e11873f8`, app ID `memories-access-telemetry`, Scheduler addresses `10.233.102.154:50006`, `10.233.102.160:50006`, `10.233.102.180:50006`, actor `AccessTelemetryLifecycleActor`, enabled feature `WorkflowsRemoteActivityReminder`, and both alpha values `false`. `producerStatus` is `observed`, blockers are empty, and all gate/write fields remain unevaluated: `gateStatus: not-evaluated`, `productionGatePassed: false`, `productionLifecycleWrites: not-evaluated`.
- Focused observed-packet verification passed: all required identity families and exact approved target; all six command hashes independently recomputed from the actual target/probe arguments; producer SHA-256 `23e5b55f5b11dbb546eda8d8772a25cfc8ecda52b3cd73968ac3d0369a379648`; independently recomputed allowlisted metadata hash `febff49ddb8d3cdca18abf6894e33a95128316a827ef18566fe266c5d53ef208`; identical initial/recheck pod-identity hashes `8d30b68da597e9d719f64cb47ec8d9dab9fbc84647302caec9551fa612bab1e5`; exactly two mode-0444 artifacts with unchanged SHA-256s.

The full updated directory-wide fixture command is running with output at `/tmp/c1-15-updated-projection-fixtures-20261004.log`; its result is not yet claimed. Independent packet/code review remains pending after implementation handoff. DW-718 remains open and Story 27.21 stays in-progress; capture completeness supplies no acceptance. The live target remains one Ready replica with writes disabled, the original handoff remains unchanged, and no other gate, Server/clock workload, repository manifest, dependency, Git, Story 27.4, or A41 authority changed.

### Final Implementation Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` — exit 0; all 30 methods passed in 306.537 seconds; full output `/tmp/c1-15-updated-projection-fixtures-20261004.log`. Source/tests were unchanged throughout this final run. Comparable discovery `27 -> 30`, phase delta `+3`, cumulative story delta `+24` from the six-method creation baseline.
- Matrix evidence: eligible capture is covered by `test_complete_fixture_emits_all_c1_15_observations_without_passing_gate` plus the successful real packet; ineligible readiness/options by `test_no_running_lifecycle_pod_blocks_without_server_fallback`, `test_running_unready_or_terminating_pod_blocks_before_exec`, `test_partial_or_wrong_identity_observation_blocks_fail_closed`, and the unavailable-target governance test; failed observations by the new malformed-projection/selected-field-secret methods and retained full metadata/drift methods; incomplete review governance by `test_unavailable_production_target_and_operator_residual_remain_explicitly_open`. Every cited method ran and passed in the complete lane; no fixture supplies running-target gate acceptance.
- The changed observation surface is lifecycle Pod discovery/recheck output only. The exact context/namespace/selector and metadata app-ID enforcement are unchanged; focused denial/fail-closed evidence includes the wrong-context, wrong-app/partial-identity, unsupported-profile, no-Server-fallback, and raw/encoded selected-field-secret fixtures in that passing lane. No domain tenant/case routing, actor ID, or storage selector changed.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — exit 0; exactly one story checked.
- `git diff --check` — exit 0 with no whitespace diagnostics.

Independent review/accepted disposition and conditional DW-718 close-out remain for the root workflow after this implementation returns. Until then, the story, checkpoint, and DW-718 status remain unchanged. Both real packet files stay immutable; capture alone grants no gate/write authority.

## 2026-10-04 Historical Initial Independent C1.15 Packet Disposition

The independent reviewer accepted the exact observed real packet for DW-718 capture/review closure and C1.15 runtime/control-plane identity capture completion only. All six command and ten source hashes were independently recomputed; live readiness, identities and explicit disabled settings matched. Every execution task is complete. The implementation is now `in-review`; Story 27.21 and its supported sprint status are `review` pending the required final implementation review layers.

| Field | Recorded value |
| :---- | :------------- |
| Independent reviewer | `/root/review_c1_packet` |
| Packet disposition | `accepted` |
| Accepted scope | DW-718 capture/review closure and C1.15 runtime/control-plane identity capture only |
| Observed packet | [Observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T093016130Z-c77f2729e2e249228379aac843de4b03.json) |
| Observed packet SHA-256 | `df2fd0177b63d4a7caf69e6ea8c21ace74eabf183545b0e9c8cc82dce81ac5ab` |
| Independent review artifact | [Independent packet review](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-packet-review-20261004T094017772000Z-cc92883d00a0416fa4da1e90f3ff5149.json) |
| Independent review SHA-256 | `4a903a708758b2d92355af94c6f21ae1c884a74791e8be1169bd2b8798d23058` |
| C1.15 review state | `accepted` |
| C1.15 completion state | `complete` |
| Production acceptance | `not-evaluated` |
| productionGatePassed | `false` |
| Production write enablement authorized | `false` |
| Other C1 gates discharged | `none` |
| C1.25 security approval | `false` |
| Story 27.4 advanced | `false` |
| A41 closed | `false` |
| Human sign-off | `false` |

The accepted review artifact has mode `0444` and 18,264 bytes. Both original capture artifacts and all dated unavailable-target/blocker/pending-review evidence remain preserved. The original awaiting-operator handoff is unchanged as historical evidence. The review documented the nonblocking pre-existing generic `kubectl:` source labels and recovered each hash without modifying the collector. Neutral packet fields are untouched; no Production/security/write/human approval, other gate, Story 27.4, or A41 authority advances.

Reconciliation affects only the current story/spec/DW-718 disposition and narrowly necessary sprint/cache records. The stale unavailable-target governance fixture is replaced with checks bound to the exact tracked independent disposition, reviewed artifact paths/hashes, accepted/complete C1.15 checkpoint, DW-718 done, retained historical handoff, and disabled Production/other-gate/A41 constraints. It uses a synthetic producer packet for neutral gate fields and does not require ignored local evidence files in CI. The original producer and cluster are unchanged during this reconciliation. Current tracked execution footprint is seven paths, all reconciled in the story File List and Change Log; final focused governance/slice/whitespace results follow below.

### Accepted-Evidence Reconciliation Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` — exit 0; the one affected governance method passed in 2.271 seconds. It binds the exact tracked story/spec disposition tables and C1.15 Slice Proof to the independently reviewed artifact paths/hashes/reviewer and accepted scope; checks DW-718 done, coherent temporary story/sprint/spec review states, preserved historical halt/handoff, disabled Production and unchanged other-gate/A41 constraints; and invokes the synthetic producer to verify neutral packet fields. It reads no ignored local packet/review file, so fresh CI checkouts remain supported. This replaces one stale method without adding a method (phase delta `+0`, inventory remains 30).
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — exit 0; exactly one story checked.
- `git diff --check` — exit 0 with no whitespace diagnostics.
- Current seven-path File List/Change Log reconciliation matches `git status --short`. Sprint's comment and actual `last_updated` scalar are both `2026-10-04`; its already-edited YAML is LF per `.gitattributes`. Story/sprint use supported `review`, while Spec6 uses `in-review`. Final code review may promote them coherently to done; this interim verification claims no completed implementation review.

No producer source, live cluster, immutable artifact, original handoff, other deferred-work status, Story 27.4/A41 authority, dependency, or Git mutation occurred during this reconciliation. The earlier complete 30/30 producer run remains the applicable source verification; only the affected governance lane was rerun.

## Review Loop 1 Reimplementation

Root reverted only the two task-owned source/test files after saving their entire pre-review content to `/tmp/c1-15-review1-preserved-collector.ps1` and `/tmp/c1-15-review1-preserved-fixtures.py`. Reuse those copies for all positive KEEP instructions and the exact accepted-governance work; no user changes were present or discarded. Implement the corrected field-major association and truthful fake format. Do not change the live Deployment or neutral packet semantics. Add meaningful regression evidence with two distinct pod identities and matching runtime metadata, covering both initial capture and recheck; validate kubectl union ordering against secret-free synthetic input. Add exact-once source projection hash assertions from distinct safe phase responses. Apply B8 only to the historical-wording comments in the already-edited sprint file.

Run the focused multi-pod/projection/provenance tests you change, syntax, slice and whitespace checks; the root runs final complete verification. Then rerun the exact live capture command and report the new immutable artifact/hash/source hash. Independent reviewer remains separate: root re-engages the original packet reviewer and reconciles the newest disposition/hashes only after acceptance. Preserve all previous files/artifacts and current narrowly accepted C1.15 authority; final Story27.21 completion still waits for full verification and review. No Git, Production writes, manifest, dependency, Server/clock, infrastructure or other-gate changes.

Before the focused governance check and implementation handoff, return this spec to `in-review` with the existing Story/sprint `review` states. Existing accepted table/hash references stay historical-valid until root receives and records the new independent accepted disposition.

## 2026-10-04 Review Loop 1 Corrected Projection and Recapture

B1/B2 reimplementation pairs metadata at index i with status at index i + podCount, matching the real field-major kubectl union. The fake now emits all metadata followed by all statuses. The collector differs from the preserved implementation only by that association and its explanatory comment: all bounded parsing, duplicate/undecodable-name rejection, raw/decoded secret scans before hashing, raw identity/readiness/drift guards, metadata-only collection and immutable packet semantics remain intact. AST comparison confirmed all 30 preserved test method bodies, including accepted-evidence governance, are identical; the new `test_field_major_multi_pod_projection_preserves_identity_and_phase_provenance` adds one method (`30 -> 31`, phase delta `+1`, cumulative story delta `+25` from six).

The new method exercises two distinct pod names/UIDs with matching runtime metadata, safe distinct metadata/status diagnostics, and reversed recheck order. It independently derives field-major discovery and recheck response bytes and requires exactly one correctly hashed source entry for each phase; the distinct phase hashes prevent reuse of discovery provenance for recheck. Three isolated temporary-source mutations (removing both projection hashes, duplicating discovery, and binding recheck to the discovery response) each failed that assertion. No tracked source was modified by mutation verification. B8 changes only the two dated sprint comments from `Current hardening` to `Historical hardening`.

Verification:

- Red: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k field_major_multi_pod -v` failed 1/1 in 1.727 seconds against the preserved alternating parser after correcting the fake; the same command passed 1/1 in 2.077 seconds after the parser correction.
- A secret-free temporary kubeconfig containing two distinct contexts was queried with `kubectl --kubeconfig <temporary-synthetic-config> config view -o "jsonpath-as-json={.contexts[*]['name','context']}"`; exit 0 and exact independent comparison confirmed names first, then context objects in corresponding order. This used no cluster query or credentials.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k pod_ -k two_pods -k post_capture -v` — exit 0; 12/12 passed in 168.886 seconds; full output `/tmp/c1-15-review1-focused-fixtures-20261004.log`. This includes the new two-pod/provenance regression, all retained two-pod identity drift and initial/recheck identity/readiness cases, malformed projection and selected-field secret rejection at both phases, probe/environment exclusion, wrong-context denial and no-Server-fallback.
- PowerShell parser and Python AST syntax checks passed. Collector/spec CRLF and Python/sprint LF are preserved. `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` exited 0, one story checked. `git diff --check` exited 0.
- Before recapture, the previously recorded filtered readiness/Deployment and three-value in-container commands were repeated with exit 0. The same pod/UID remained Running/Ready with lifecycle/daprd Ready, 0 restarts, unchanged approved lifecycle/daprd image digests, desired/Ready lifecycle replicas 1/1 and clock replicas 0. Deployment and running `Enabled`, `ComponentIsAlpha` and `AllowAlphaComponent` were all literal `false`. No live mutation was necessary.
- `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` — exit 0; emitted [the new immutable real observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T100311363Z-ee01d2344f2b45d6a66b5dce519d0666.json). Capture time `2026-10-04T10:03:08.5257086+00:00`; SHA-256 `c0bcbb984451fbf1d14cd165016d46dead90cb7dc19341897f38dd8ffa8082ed`; producer SHA-256 `030152bd368ccf1fd8d4e577b33cddef8fd8659b2ce7b3a347f9c9638eaac8d7`; mode `0444`; 4,429 bytes.
- Focused packet integrity verification passed the exact approved target/profile/selector, every required identity family, observed status/empty blockers, six command hashes and ten source entries, exact-once discovery/recheck projection sources, producer-source equality and immutable mode. Both live projection hashes remain `8d30b68da597e9d719f64cb47ec8d9dab9fbc84647302caec9551fa612bab1e5` on this unchanged single-pod target. All three previous artifact hashes/modes/sizes are unchanged; the directory now contains four immutable artifacts. Packet fields remain `gateStatus: not-evaluated`, `productionGatePassed: false` and `productionLifecycleWrites: not-evaluated`.
- After returning Spec6 to `in-review` with existing Story/sprint `review` states, `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` passed 1/1 in 2.037 seconds. It continues binding the historical accepted packet/disposition while the new packet's independent review is pending.

Root owns final full 31-method verification, the new independent packet disposition and reconciliation of newest accepted paths/hashes. Existing accepted references remain historical-valid; this new capture supplies no inferred acceptance. Source/tests are stable for that verification/review. Current tracked execution remains seven paths, all already listed in the story; the fourth ignored local immutable packet is supporting evidence. The affected surface is lifecycle Pod discovery/recheck output; context/namespace/selector/app-ID enforcement and fail-closed behavior are preserved, with the focused denial cases named above. No domain tenant/case routing, actor IDs or storage selectors changed. No Git, repository manifest, dependency, Production write, Server/clock/infrastructure, other-gate, Story 27.4 or A41 change occurred during reimplementation/recapture. Root-owned deferred follow-ups and all prior evidence are preserved.

## 2026-10-04 Historical Field-Major Independent C1.15 Packet Disposition

Independent reviewer `/root/review_c1_packet` accepted the final corrected collector's real packet after fresh read-only verification of all six command hashes, ten source hashes, stable live identities/readiness, and disabled settings. This supersedes only the current evidence references; every earlier packet and review remains immutable historical evidence. C1.15 is accepted/complete for runtime/control-plane identity capture and DW-718 is done. Final implementation review is still pending.

| Field | Recorded value |
| :---- | :------------- |
| Independent reviewer | `/root/review_c1_packet` |
| Packet disposition | `accepted` |
| Accepted scope | DW-718 capture/review closure and C1.15 runtime/control-plane identity capture only |
| Observed packet | [Observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T100311363Z-ee01d2344f2b45d6a66b5dce519d0666.json) |
| Observed packet SHA-256 | `c0bcbb984451fbf1d14cd165016d46dead90cb7dc19341897f38dd8ffa8082ed` |
| Independent review artifact | [Independent packet review](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-final-packet-review-20261004T100712521349Z-06c438ae2dad4b7685ff270513adfb78.json) |
| Independent review SHA-256 | `8295a00b86ec721d6ec573fc2bdbc9c5940f1b772dfef621d5c907cb2e80ed8c` |
| C1.15 review state | `accepted` |
| C1.15 completion state | `complete` |
| Production acceptance | `not-evaluated` |
| productionGatePassed | `false` |
| Production write enablement authorized | `false` |
| Other C1 gates discharged | `none` |
| C1.25 security approval | `false` |
| Story 27.4 advanced | `false` |
| A41 closed | `false` |
| Human sign-off | `false` |

The final review is 20,021 bytes, mode `0444`; its packet is 4,429 bytes, mode `0444`, bound to collector SHA-256 `030152bd368ccf1fd8d4e577b33cddef8fd8659b2ce7b3a347f9c9638eaac8d7`. All five immutable artifacts are retained locally under ignored `artifacts/`; Deployment Adapter Developer owns this evidence pending the deferred durable archive/retention follow-up. Repository CI verifies tracked governance and synthetic producer behavior; actual evidence integrity was checked separately by the independent live review. No Production write/other-gate/C1.25/human approval, Story 27.4 advance or A41 closure is granted.

### Final Corrected-Source Verification

`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed all 31 methods in 287.955 seconds, exit 0; retained output `/tmp/c1-15-final-field-major-fixtures-20261004.log`. Collector and fixture source were stable throughout. Comparable inventory is `30 -> 31`, review correction delta `+1`, cumulative story delta `+25` from the six-method creation baseline. Only evidence constants changed afterwards to bind this newest independently accepted packet; its focused governance check follows separately.

Matrix audit: eligible target is covered by the complete fixture and both real observed packets; ineligible target by no-running, readiness/termination, wrong-context and partial/alpha fixtures; malformed/secret/drift observations by selected-field projection/decoded metadata and all post-capture branches. The no-accepted-disposition condition was checked before acceptance by the historical unavailable-target/open-DW fixture in the earlier 30/30 run; immutable neutral packet assertions continue proving that capture grants no acceptance. The current accepted-evidence fixture checks the complementary accepted disposition, exact paths/hashes/reviewer and retained Production/A41/other-gate restrictions. No matrix expectation was changed.

Focused scope/fail-closed evidence on the changed Pod discovery/recheck surface includes `test_wrong_context_blocks_before_pod_query`, `test_no_running_lifecycle_pod_blocks_without_server_fallback`, `test_partial_or_wrong_identity_observation_blocks_fail_closed`, `test_secrets_in_selected_pod_metadata_and_status_still_block_without_provenance`, and `test_field_major_multi_pod_projection_preserves_identity_and_phase_provenance`; all ran in that passing directory-wide command. Context/namespace/selector/app-ID, domain tenant/case routing, actor IDs and storage selectors remain unchanged.

## Review Iteration2 Reimplementation

The pre-iteration2 source/tests are preserved at `/tmp/c1-15-review2-preserved-collector.ps1` and `/tmp/c1-15-review2-preserved-fixtures.py`; restore all positive work from those copies before rederiving only collection framing/parser and affected fixtures. Root reverted only the two task-owned source/test files to HEAD. Existing tracked accepted references remain historical-valid until the newest independently accepted packet is reconciled.

Implement strict bounded sequence parsing without weakening secret/type/duplicate/Unicode protections. A small Add-Type helper can encode bounded input once, repeatedly create Utf8JsonReader on the remaining byte span with MaxDepth=30, call reader.Read and JsonDocument.ParseValue(ref reader), clone the root and advance by BytesConsumed; reject malformed/trailing non-JSON content. This works without new .NET-version-specific multiple-values options. Dispose each document; keep the exact per-frame raw JSON for decoded-name preflight and ConvertFrom-Json -NoEnumerate. Validate exactly two object entries; keep valid Pending siblings isolated and reject omitted/malformed frames before projection hashes or exec. Metadata with no actual Pod identity and a metadata object in a status slot must fail closed; preserve existing name/UID blocker codes for malformed Running identities. No whole Pod specs or environments may enter capture/provenance.

Validate the actual range query using secret-free synthetic two-context inputs, including one omitted field: each row remains a separate two-/one-field array. Fake stdout must match this framing, including zero rows as empty sequence; adapt raw-shape cases to the new framing while preserving their fail-closed outcomes. Add distinct valid per-pod image-ID strings with a common digest and exact image assertions to the multi-pod/provenance test, plus a Running+Pending fixture with reversed recheck order and exact Running name/UID. Both reversed-association mutations must fail. Keep all prior source-hash, wrong-context/no-Server fallback, malformed/secret/drift and accepted-governance coverage.

Run only affected focused tests, syntax/slice/whitespace; root runs the full final matrix. Recheck disabled Ready target and rerun only the exact read-only live producer. Return new artifact/hash/source hash, then set Spec6 in-review with current Story/sprint review before governance verification. No cluster mutation or newest disposition reconciliation by implementation agent. Root owns client-version note, debt metadata, hash-bound historical source snapshots, and independent setting query provenance. All frozen authority boundaries remain unchanged.

## 2026-10-04 Review Iteration2 Framed Projection and Recapture

Discovery and recheck now request `jsonpath-as-json={range .items[*]}{['metadata','status']}{end}`. The source-local Add-Type helper encodes the already bounded response once, reads strict JSON values with Utf8JsonReader at MaxDepth=30, clones each JsonDocument root and disposes its document. The PowerShell parser retains each frame's original JSON for the unchanged decoded-name preflight and ConvertFrom-Json -NoEnumerate. Every selected frame must contain exactly two object values; identityless metadata and metadata in the status slot fail closed before projection provenance or exec. Empty sequence retains the existing no-running/membership blockers; empty, omitted-field, malformed and trailing non-JSON frames are rejected. Existing raw identity/readiness/drift checks, secret predicate, full decoded selected-field scans, output/time/depth bounds and neutral immutable packet semantics remain intact. Valid Pending siblings retain their own association and are never selected as Running by another Pod's status. Malformed Running name/UID blocker codes are preserved.

The fake emits each selected Pod as its own array followed by a newline, including empty/one-field arrays for omitted fields; zero selected Pods emit empty sequence. The renamed and strengthened `test_framed_multi_pod_projection_preserves_identity_and_phase_provenance` uses distinct valid image-ID strings with one common digest, asserts each exact Pod/image association, reverses recheck ordering and independently derives distinct discovery/recheck response hashes with exact-once source entries. New mixed Running/Pending and omitted-field methods cover exact Running name/UID and exec identity, reordered recheck, and incomplete selected frames before provenance. Inventory is `31 -> 33`, phase delta `+2`, cumulative story delta `+27` from six. AST comparison confirms the other 29 prior method bodies, including accepted-evidence governance, are unchanged; only the malformed-frame matrix and renamed pairing method were rederived.

Verification:

- Secret-free synthetic kubeconfig queries with `jsonpath-as-json={range .contexts[*]}{['name','context']}{end}` and `jsonpath-as-json={range .contexts[*].context}{['namespace','cluster']}{end}` exited 0. Independent strict JSON-sequence comparison confirmed two separate pair arrays and, when one field was omitted, a separate one-field array. No cluster, credentials or raw Pod payload was used.
- A temporary preserved collector with only the range query changed still failed both strengthened pairing tests in 4.218 seconds; independent blocker inspection confirmed `malformed-pod-list-json` before exec. The corrected collector passed both in 6.452 seconds. Initial-only, recheck-only and both-phase reversed-association mutations in isolated temporary sources each failed both strengthened methods (two assertion failures, no errors); tracked source remained unchanged.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k framed_ -k pod_identity_projection -k selected_pod -k pod_probe -k initial_pod_identity -k no_running -k wrong_context -k two_pods -k post_capture -v` — exit 0; 11/11 passed in 309.958 seconds. Complete output: `/tmp/c1-15-review2-framed-focused-fixtures-20261004.log`. This includes strict malformed/trailing/empty/omitted-frame rejection, selected-field literal/encoded secrets, probe/environment exclusion, original malformed Running identities, initial/recheck drift, wrong-context denial and no-Server fallback.
- PowerShell parser, Python AST and CRLF/LF checks passed. `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` exited 0 with one story checked; `git diff --check` exited 0.
- Before recapture, the exact filtered readiness/replica and three-value runtime commands recorded above were repeated with exit 0. A filtered lifecycle Deployment image/three-setting query also exited 0. The same approved Pod/UID remained Running/Ready with lifecycle/daprd Ready, zero restarts and unchanged image digests; lifecycle desired/Ready replicas were 1/1 and clock replicas 0. All three Deployment and running settings were literal `false`. No live mutation was necessary.
- `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` — exit 0; emitted [the new immutable framed-source observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T104156676Z-af39ddb5939044f38e438e6e584c3268.json). Capture time `2026-10-04T10:41:52.1259654+00:00`; packet SHA-256 `17d7f350c3193ce6663364b0b4e6ef52d8f319f4ca4c0a25e9886a006ff0ed87`; collector SHA-256 `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab`; mode `0444`; 4,429 bytes.
- Focused packet verification passed the approved target/profile/selector, every required identity family, observed/empty-blocker state, independently recomputed six command hashes, ten source entries, exact-once discovery/recheck projection sources, producer-source equality, immutable mode and neutral gate/write fields. Both unchanged single-Pod projection hashes are `8d30b68da597e9d719f64cb47ec8d9dab9fbc84647302caec9551fa612bab1e5`. Every pre-capture historical packet/review and hash-bound source snapshot retains its recorded hash/mode/size. Source/tests were stable during focused verification and live capture.

Spec6 is now `in-review` with existing Story/sprint `review` states. The previous accepted disposition remains historical-valid while independent acceptance of this newest source-bound packet is pending; no current accepted path/hash table was reconciled by this implementation agent. Root owns the full 33-method matrix, newest independent disposition with extra read-only disabled-setting query provenance, source retention and final record reconciliation. The test execution task's directory-wide verification checkbox remains for that root run. This new capture supplies no inferred acceptance.

The changed surface is lifecycle Pod discovery/recheck framing. Focused denial/fail-closed evidence includes `test_wrong_context_blocks_before_pod_query`, `test_no_running_lifecycle_pod_blocks_without_server_fallback`, `test_secrets_in_selected_pod_metadata_and_status_still_block_without_provenance`, `test_framed_projection_preserves_omitted_fields_as_malformed_selected_pods` and `test_framed_running_and_pending_pods_preserve_running_identity_after_reordering` in the passing command above. Context/namespace/selector/app-ID enforcement is preserved; no domain tenant/case routing, actor ID or storage selector changed. There was no Git mutation, repository manifest/dependency change, Production write activation, Server/clock/infrastructure mutation, other-gate discharge, Story 27.4 advance or A41 closure. All prior evidence, the original handoff and root-owned follow-ups are preserved.

After the Spec6 status transition, `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` passed 1/1 in 2.783 seconds, exit 0. This preserves the historical accepted disposition while the new packet awaits independent review. The final slice-scope command checked one story, exit 0, and `git diff --check` exited 0; tracked execution remains the same seven paths already in the story File List.

## 2026-10-04 Independent C1.15 Packet Disposition

Independent reviewer `/root/review_c1_packet` accepted the newest framed collector packet at `2026-10-04T10:48:39.835901+00:00` after fresh read-only verification. All six command and ten source hashes, exact current/source-snapshot bytes, live identity/readiness, and disabled settings match. C1.15 is accepted/complete only for runtime/control-plane identity capture and DW-718 remains done. Final full-regression and implementation review completion are recorded separately; this disposition grants no Production or other-gate approval. Every earlier packet, review and source snapshot remains immutable historical evidence.

| Field | Recorded value |
| :---- | :------------- |
| Independent reviewer | `/root/review_c1_packet` |
| Packet disposition | `accepted` |
| Accepted scope | DW-718 capture/review closure and C1.15 runtime/control-plane identity capture only |
| Observed packet | [Observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T104156676Z-af39ddb5939044f38e438e6e584c3268.json) |
| Observed packet SHA-256 | `17d7f350c3193ce6663364b0b4e6ef52d8f319f4ca4c0a25e9886a006ff0ed87` |
| Independent review artifact | [Independent packet review](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-framed-packet-review-20261004T104839838701Z-1b6be26b1d604a50bc53eefcc2203278.json) |
| Independent review SHA-256 | `8a70077297e68962f12da991d76c37a58a2faa86697ea0e2212f590941e62c73` |
| C1.15 review state | `accepted` |
| C1.15 completion state | `complete` |
| Production acceptance | `not-evaluated` |
| productionGatePassed | `false` |
| Production write enablement authorized | `false` |
| Other C1 gates discharged | `none` |
| C1.25 security approval | `false` |
| Story 27.4 advanced | `false` |
| A41 closed | `false` |
| Human sign-off | `false` |

The new independent review is 32,097 bytes, mode `0444`; its observed packet is 4,429 bytes, mode `0444`, bound to collector SHA-256 `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab`. It includes exact safe argument arrays and consistently normalized argument/output/command hashes for all five extra readiness/runtime/Deployment/clock/Server ConfigMap queries, resolving F10. Root independently recomputed those hashes and checked the ten preserved historical artifact/source hashes, modes and sizes. All eleven local immutable files are retained under ignored `artifacts/`; external archive retention remains the named open follow-up.

### Final Framed-Source Verification

`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed all 33 methods in 497.470 seconds, exit 0; complete output `/tmp/c1-15-final-framed-fixtures-20261004.log`. Collector SHA-256 `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab` and fixture SHA-256 `bac6cf9f200e2a930907fb02d30dbc97d1514b69c47a83c2701916b805e32618` remained unchanged throughout that run. Comparable inventory is `31 -> 33`, iteration2 delta `+2`, cumulative story delta `+27` from the six-method creation baseline. Afterwards only the four fixture evidence constants changed to bind the newest independently accepted packet/review; the affected governance check follows separately.

Matrix audit: the complete fixture and newest independently reviewed real packet cover eligible capture; no-running, readiness/termination, context and missing-alpha methods cover ineligible targets; all malformed/secret/drift methods ran and passed, including omitted per-Pod frames, exact multi-Pod images, mixed Running/Pending identity and reordered recheck. Neutral packet assertions prove capture alone grants no acceptance; the historical pre-review open-DW fixture ran before independent acceptance, and the current accepted-evidence method verifies its complementary exact disposition, paths/hashes/reviewer and retained Production/other-gate/A41 constraints. No matrix expectation changed. Focused denial evidence on the changed framing surface includes `test_wrong_context_blocks_before_pod_query`, `test_no_running_lifecycle_pod_blocks_without_server_fallback`, `test_secrets_in_selected_pod_metadata_and_status_still_block_without_provenance`, `test_framed_projection_preserves_omitted_fields_as_malformed_selected_pods`, and `test_framed_running_and_pending_pods_preserve_running_identity_after_reordering`; every method ran in the passing full command. Domain tenant/case routing, actor IDs and storage selectors are unchanged.

## 2026-10-04 Final Implementation Completion

All execution tasks and frozen matrix rows are satisfied. The newest source-bound packet and independent disposition are accepted for C1.15 runtime/control-plane identity capture only; DW-718 is done. Full 33-method verification passed in 497.470 seconds; after the four current evidence constants changed, root's affected governance check passed 1/1 in 3.155 seconds and the independent blind reviewer reran it successfully in 3.504 seconds. The final verification-gap reviewer found no gaps and separately passed all three framed methods in 28.948 seconds. Every final finding is classified in the triage log; the implementation agent applied the retained Story wording/table patches and its affected governance check, slice scope, whitespace and CRLF checks passed.

The retained review patches changed only Story documentation; collector SHA-256 remains `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab`, exactly matching the immutable packet, independent review and retained source snapshot. The final status transition uses coherent Spec/Story/sprint `done`; the rendered target-review synchronization leaves an already later `done` story unchanged. The final post-transition affected check is recorded below. The current seven tracked execution paths match the Story File List; all eleven immutable local evidence/source files remain hash/mode bound.

Seven concrete pre-existing follow-ups remain open: external archive retention, generic source labels, Pod raw types, complete selected-Pod schema, Dapr scalar types, container-instance drift and future source-projection retention. Existing unrelated debt, DW-645, the remaining twenty-four C1 gates, C1.25 approval, Story 27.4, A41 and human sign-off are unchanged. Production lifecycle writes remain disabled; the authorized live target remains one Ready replica, with clock zero. The original operator handoff remains unchanged historical evidence. No local commit was created because the frozen authorized scope excludes Git mutations; no staging, push or dependency/manifest/infrastructure change was performed.

Final post-transition validation: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` passed 1/1 in 3.070 seconds, exit 0, with coherent Story/Spec/sprint done states and newest exact accepted references. Slice scope passed (one story), `git diff --check` passed, and final integrity verified all eleven immutable local artifact/source files, unchanged collector bytes, original handoff hash, CRLF/LF conventions and exactly seven unstaged tracked paths. The full 33-method producer result remains applicable: collector and fixture assertion logic remained unchanged after that run; evidence constants and records were separately verified by the affected governance check.

## Original planning acceptance criteria

**Given** ready, running pods selected only by `app.kubernetes.io/name=memories-access-telemetry`,
**When** `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` runs,
**Then** a new immutable packet records the lifecycle app ID, Dapr runtime, daprd `imageID` digest, Scheduler connected addresses, actor types, enabled features, and explicit `ComponentIsAlpha` / `AllowAlphaComponent` values with source and command hashes,
**And** the in-container DAPR API token is never exposed,
**And** any incomplete or secret-shaped observation writes a blocker packet, exits nonzero, and never falls back to Server pods,
**And** every packet keeps `gateStatus: not-evaluated`; producer existence and registration do not pass C1.15, enable Production lifecycle writes, advance Story 27.4, or close A41.

## Prior builds

### spec-27-21-runtime-control-plane-identity-5.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-5.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 27.21's C1.15 producer accepts malformed metadata after PowerShell conversion overwrites duplicate JSON properties or unwraps a singleton root array. The latest independent review deferred both defects, and current fake-target reproductions confirm exit-zero observations, including overwritten encoded secrets.

**Approach:** Validate bounded metadata JSON before conversion: require an object root and reject repeated decoded property names throughout nested objects and arrays. Retain existing secret scans, authentication, depth/output bounds, immutable packets, and allowlisted hashes; use the existing constant malformed-metadata blocker. Add whole-run regressions and record the two parser follow-ups as resolved after verification. This is repository-only producer hardening: the parent story/sprint remain in-progress, C1.15 pending/not complete, and DW-718 capture/review awaiting-operator. Production writes, manifests, other gates, Story 27.4, A41, dependencies, and submodules remain unchanged.

</frozen-after-approval>

## Implementation Notes

- Route facts: no unresolved intent choices; no irreversible operations; footprint is the producer, its existing fake-target test file, this spec, and bounded append-only evidence in the story/deferred ledger. The two defects share the lossy metadata conversion boundary and one user-facing fail-closed goal.
- Investigation: metadata conversion is at `tools/verify-access-telemetry-c1.ps1:499`; reuse the existing decoded secret walk and `RuntimeControlPlaneIdentityTests.run_gate`/`metadataRaw`. `System.Text.Json.JsonDocument` preserves repeated decoded names; a per-object ordinal name set avoids treating identical names in separate objects as duplicates. Dispose the temporary document; persist/hash only the existing allowlisted projection.
- Current target checks: `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry --request-timeout=10s -o json` returned `items: []`; the deployment replica query returned zero for both lifecycle Deployments. Explicit alpha-option names remain absent from the tracked Production deployment input. No capture packet was synthesized or cluster mutation performed.
- Keep the original operator handoff, completed DW-719 spec, and sprint status unchanged. The user-supplied AGENTS baseline does not authorize staging/committing/pushing merely to record this implementation, so leave changes uncommitted.
- Verification lane: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v`; also run the Story 27.21 slice guard and whitespace checks. Review the final diff with an independent blind reviewer.

- Baseline fixture command passed 24/24 methods in 227.968 seconds (`/tmp/c1-parser-baseline.log`). Before the guard, new duplicate tests failed eight subcases with exit-zero observations; the new root tests failed five subcases (three accepted array roots and two generic blockers instead of the malformed-JSON code). Red evidence: `/tmp/c1-parser-red.log` and `/tmp/c1-parser-root-red.log`. Three regression methods bring discovery to 27.
- Implemented a disposable, depth-30 JSON document preflight and recursive per-object decoded-name uniqueness check. Constant `malformed-metadata-json` failures occur before conversion, projection hashing, alpha probing, or target recheck; existing raw/decoded/projection secret scans remain intact.
- Aspire baseline command `aspire start --non-interactive --isolated --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` exited 2 after its 120-second startup timeout, with output stuck at `Determining projects to restore...` and an OpenSSL certificate trust warning. `aspire describe --non-interactive --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` and subsequent `aspire stop` reported no running AppHost. The tooling fixture lane, PowerShell syntax parser, Story 27.21 slice guard, and whitespace checks are independently runnable.

- First full verification discovered 27 methods; 26 passed. The empty-array subcase failed only because the regression helper searched the complete JSON packet for `[]`, which is normal empty-collection syntax. Corrected that assertion to check console/command strings; packet checks still require the constant safe blocker, empty pod observations, secret exclusion, immutable files, and no metadata provenance or raw-response hash. Rerunning both affected regression methods.
- Concurrent user-owned staged additions appeared after the clean-start check: `.gitmodules` and the new `references/Hexalith.McpCli` / `references/Hexalith.Platform` gitlinks. They are excluded from this slice and remain untouched.

- Independent blind review returned four findings. (1) `medium`, patch: malformed Unicode property names decode to null through the JSON-document accessor but to U+FFFD during conversion; two whole-run review probes confirmed secret overwrite. Reject undecodable names and regress high/low surrogate collisions. (2) `low`, patch: empty/whitespace responses bypass the normalized parser failure at mandatory string binding; allow empty strings into the parser and regress both cases. (3) `low`, reject: exact depth-boundary regression coverage is absent; direct runtime comparison confirmed both parsers accept 30 nested objects and reject 31. Existing benign/depth-overflow fixtures also pass; adding a separate regression is beyond a direct correction for this rare case. (4) `low`, reject pending direct evidence: malformed-second-pod coverage would require broadening the single-pod helper; verify the actual two-pod path before finalizing this verdict.
- The affected duplicate/root regression methods passed 2/2 in 30.999 seconds after the assertion correction (`/tmp/c1-parser-focused-verification.log`). After the two review patches, final directory-wide verification is running against the complete 27-method suite. No secret-policy expansion or additional gate mode was introduced.

- Additional whole-run fake-target evidence: a clean first pod followed by malformed Unicode metadata on the second exits nonzero/blocked, keeps final pod observations empty, retains only the first pod's allowlisted projection hash, and never probes alpha settings on the second. Complete valid metadata with 30 object/array nesting levels is observed; increasing nesting to 31 gives the constant malformed blocker. Both checks use synthetic fixtures only and change no acceptance status.

## Review Triage Log

- Blind 1 — `medium`, `patch`: two independent synthetic whole-run observations confirmed undecodable property names bypass uniqueness before conversion collapses them. Reject null decoded names; high/low surrogate collision subcases now reject before projection.
- Blind 2 — `low`, `patch`: empty and whitespace-only responses reached the outer generic blocker through mandatory parameter binding. Allow empty strings into bounded parsing; both now require `malformed-metadata-json`. For empty input, shared empty-stderr hashes and empty packet collections are legitimate, so the helper checks metadata provenance rather than banning empty syntax.
- Blind 3 — `low`, `reject`: permanent exact depth-boundary regression coverage is absent, but direct runtime comparison and whole-run fixtures confirmed depth 30 succeeds and 31 blocks. Existing benign and excessive-depth regression methods pass; a new test is beyond a direct correction for this rare coverage improvement.
- Blind 4 — `low`, `reject`: the new helper covers first-pod corruption only. A complete two-pod probe confirmed malformed second-pod metadata blocks, leaves final observations empty, retains only the clean first-pod projection, and prevents later second-pod alpha probing. Expanding the helper or adding another test exceeds a direct correction; no behavior defect was demonstrated.

## Completion

- Final directory-wide command `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed all 27 methods in 246.606 seconds; output is `/tmp/c1-parser-final-verification.log`. Three new methods (`24 -> 27`) plus review subcases resolve both recorded parser follow-ups. The initial assertion failure and its corrected focused rerun remain documented above.
- Final governance records append the tested producer behavior, exact counts, five-file scope, and the two dated follow-up resolutions. The parent story and sprint remain in-progress; original operator handoff, DW-718/DW-645, other gates, Production manifests/writes, Story 27.4, A41, dependencies, and submodules are unchanged. No review finding remains that requires a new deferred entry.
- This repository fix is done. Generic workflow sprint-review promotion would contradict the human-owned running-target completion contract, and generic committing would conflict with the user-supplied AGENTS safeguard; neither operation was performed.

- Post-documentation checks: the focused unavailable-target/governance method passed 1/1; Story 27.21 slice guard and tracked/new-spec whitespace checks passed. Parent/operator/DW-719/context invariants, DW-17/645/718 open states, and concurrent user staging were verified unchanged. The five current-pass paths exactly match the story File List.
- Additional legacy scope check: `python3 tools/check-story-file-scope.py --story-key 27-21-runtime-and-control-plane-identity --changed-file tools/verify-access-telemetry-c1.ps1 --changed-file tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py --changed-file _bmad-output/initiative-memories/deferred-work.md --changed-file _bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md --changed-file _bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-5.md` exited 1 with `Story file has no parseable File Scope section or has an empty allowed scope`. This legacy story has a File List rather than the newer File Scope schema. No guard was weakened; the required slice guard passes and direct File List reconciliation verified 5/5 paths.

### spec-27-21-runtime-control-plane-identity-4.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-4.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The C1.15 collector scans raw metadata and its allowlisted projection, but misses secrets decoded in discarded fields. A DW-719 reproduction with a Unicode-escaped canary in a nested diagnostic returns exit zero, `producerStatus: observed`, and no blocker.

**Approach:** The proposed repository slice scans the entire decoded object before extracting/hashing observations, using the existing secret predicate and safe blocker. Real capture and gate review remain operator-owned.

## Boundaries & Constraints

**Always:** Preserve literal C1.15 / PG-ONPREM-1 dispatch, context `jpiquot@local`, namespace `hexalith-memories`, lifecycle-only selection, in-container authentication, output/time/depth bounds, ordinal identity preflight/recheck, immutable packets, and allowlisted provenance. Retain raw/projection scans and constant `secret-shaped-output` errors. Packets remain `gateStatus: not-evaluated`, `productionGatePassed: false`; the story stays `in-progress` with C1.15 pending/not complete.

**Never:** Mutate a cluster or Production manifests, expand secret classifications, persist/hash decoded diagnostics, synthesize real artifacts, close DW-718/DW-645 or A41, advance Story 27.4, change dependencies, or stage/commit/push work.

## I/O & Edge-Case Matrix

| Scenario | Input | Expected behavior | Error handling |
|----------|-------|-------------------|----------------|
| Benign extras | Unknown nested objects/arrays, strings, null, numbers, booleans, empty collections | Existing complete observation and projection hashes | No false rejection |
| Encoded secret | Unicode-escaped canary or recognized token in discarded fields/arrays | Reject before projection/alpha probe | Nonzero exit; constant safe blocker |
| Encoded credential key | Escaped recognized property with nonempty credential | Existing secret semantics apply after decoding | No secret in output or provenance |
| Invalid metadata | Malformed, excessive, missing identity, or raw secret | Existing bounded failure behavior | No successful observation |

**Decision (2026-10-03):** The user selected the recommended DW-719 repository fix and authorized implementation; DW-718 capture remains deferred.

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1.ps1:49` — reuse `Assert-SecretSafeOutput`; scan decoded metadata immediately after parsing at line 499, outside the malformed-JSON catch. Preserve projection/hash at line 570; never hash the full object.
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py:163` — reuse `run_gate` and `metadataRaw`; extend secret tests at line 731. Ensure single-backslash JSON Unicode escapes actually decode to the intended values.
- `_bmad-output/initiative-memories/deferred-work.md` — DW-719 starts open and closes only after passing verification; DW-718/DW-645 are separate.
- `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` — append evidence/phase accounting; preserve historical rows and pending Slice Proof.
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md` — regenerated this run; preserve tested ownership wording and safeguards.
- `spec-27-21-runtime-control-plane-identity.md` in the implementation-artifacts directory — authoritative `awaiting-operator` handoff, unchanged. Live checks on 2026-10-03 found no lifecycle pods and both Deployments at zero replicas; real C1.15 artifacts are absent.

## Tasks & Acceptance

**Execution:**
- [x] `tools/verify-access-telemetry-c1.ps1` — check all decoded names/values before extraction; handle benign scalar/null/array metadata and preserve the existing blocker.
- [x] `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` — regress encoded ignored values, nested arrays/objects, escaped credential names, and token shapes; accept harmless extras. Assert safe packets/console/ledgers, no full-object source hash, and no later alpha probe after rejection.
- [x] `_bmad-output/initiative-memories/deferred-work.md` — close only DW-719 after passing verification, retaining origin and dated evidence.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` — append current counts and scoped file accounting without promoting story/gate status.

**Acceptance Criteria:**
- Given encoded secrets beyond the allowlist, when C1.15 runs, then rejection precedes projection and no secret or discarded metadata enters packets, console, or provenance hashes.
- Given complete benign metadata, when capture runs, then original observations, packet immutability, and allowlisted hashes remain valid.
- Given fixture verification alone, when records are reconciled, then only DW-719 closes; DW-718 remains open, C1.15 stays pending/not complete, and the operator handoff/write restrictions remain authoritative.

## Implementation Notes

- Aspire baseline attempt: `aspire start --non-interactive --isolated --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` exited 2 after 120 seconds, stalled at package restore; output also reported an OpenSSL certificate trust warning. `aspire describe --non-interactive --apphost src/Hexalith.Memories.AppHost/Hexalith.Memories.AppHost.csproj` reported no running AppHost. This tooling-only slice is verified through its independent fake-target fixture lane.

- User-owned submodule pointer changes in `references/Hexalith.Builds` and `references/Hexalith.Commons` appeared before implementation; preserve them outside this slice. The existing regenerated Epic 27 context and this spec are workflow-owned.
- 2026-10-03 implementation: `Assert-SecretSafeMetadata` walks decoded object names, strings, and nested arrays; string property pairs preserve the unchanged `Assert-SecretSafeOutput` predicate's nonempty credential rule. It runs immediately after parsing, outside the malformed-JSON catch and before extraction. The full decoded object is never serialized, persisted, or hashed. The two encoded-secret regression methods reproduced 14 exit-zero bypasses before the fix and passed afterward; the complete fixture lane passed 24/24 methods (`20 -> 24`, phase delta `+4`).

- Root diff audit: all four execution tasks and three acceptance criteria are satisfied by the scoped implementation. Matrix coverage ran and passed: benign extras (`test_benign_discarded_metadata_preserves_observations_and_allowlisted_hashes`), encoded discarded names/values (`test_encoded_secrets_in_discarded_names_and_values_block_before_projection`), encoded credential keys (`test_encoded_credential_property_names_block_in_discarded_nested_objects`), and invalid metadata (`test_invalid_metadata_types_and_depth_block_without_later_probes` plus existing malformed/output-bound/raw-secret methods).

- Final verification after the three context patches: directory-wide fixture discovery passed all 24 methods in 225.698 seconds; retained output is `/tmp/dw719-final-verification.yj1jmc.log`. All four matrix covering methods reported `ok`. Story-slice scope and tracked/new-spec whitespace checks passed; original operator handoff and sprint status remain byte-equivalent after Git normalization, user-owned submodule revisions remain unchanged, DW-17/645/718 remain open, and no real C1.15 artifact was synthesized.

- Completion: this approved DW-719 spec is done. Its frozen constraints keep the parent story/sprint in-progress with C1.15 pending and prohibit staging/committing/pushing; these take precedence over the workflow generic review-status sync and local-commit default. All three independent review layers returned, three context omissions were patched, and two demonstrated pre-existing parser defects were deferred.

## Spec Change Log

## Review Triage Log

- Blind 1 — `medium`, `defer`: duplicate diagnostic/credential properties erase earlier encoded secret values during `ConvertFrom-Json`, before the decoded walk. Both cases return exit zero/observed with no blockers on the full canonical baseline `42995692634af9ba35982ec0e1aedec4f5576e71` and the current collector; this is a pre-existing parser defect, not caused by DW-719. Group with Edge 1/2.
- Blind 2 — `medium`, `defer`: a singleton root array containing valid metadata is unwrapped and accepted. The same fake-target case returns exit zero/observed on baseline and current scripts; root-shape validation is a pre-existing independent parser defect.
- Blind 3 — `medium`, `patch`: context regeneration omitted the explicit Story 27.3 review-entry prerequisite, allowing a reader to infer that C0 closure alone is the only restriction. Restore the conditional executed-and-independently-accepted checkpoint-gap prerequisite. Do not describe historical CR42-CR46 as currently open: the authoritative Story 27.3 is now done.
- Blind 4 — `medium`, `patch`: the regenerated health/metrics clause omitted the original raw-content prohibition. The separate content-free record rule does not cover those output surfaces; restore the explicit prohibition.
- Blind 5 — `medium`, `patch`: the Story 27.4 dependency clause dropped ownership of deployment-shaped proof, the operations runbook, and A41 close-out. Restore the assignments so implementers retain the deliverable ownership.
- Blind 6 — `low`, `reject`: the new rejection helper targets single-pod pre-projection cases and cannot directly assert a later-pod rejection. A current whole-run two-pod probe confirmed the secret on pod two blocks, excludes the secret, and retains only the clean first-pod projection hash. Generalizing the helper or adding another regression is a low coverage improvement requiring more than a direct correction; no current production behavior defect was demonstrated.
- Blind 7 — `false`, `reject`: the new spec is present in the full audit snapshot and was supplied as claims only to the edge reviewer. Its omission from the blind diff intentionally follows the review workflow's claims separation; the artifact and documentation links are present.
- Edge 1 — `medium`, `defer`: verified duplicate-key secret overwrite bypass on both baseline and current scripts. Same parser root cause and deferred entry as Blind 1; this finding receives its own row before grouping.
- Edge 2 — `medium`, `defer`: the broader encoded-secret claim is not enforced for an earlier overwritten property, confirmed on both scripts. Same pre-existing duplicate-key parser root cause as Blind 1/Edge 1; recorded once after grouping rather than changing the frozen intent.
- Verification-gap reviewer — no findings. Final grouping: three context patches, two pre-existing parser follow-ups, one low coverage rejection, and one false bundle finding; no intent-gap or bad-spec loopback.

## Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` — 24/24 methods passed in 181.137 seconds; investigation baseline: 20 passed, implementation phase delta `+4`.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — one story passes; investigation result: OK.
- `git diff --check` — tracked whitespace clean; check new spec separately with `git diff --no-index --check -- /dev/null <spec-path>`.

### spec-27-21-runtime-control-plane-identity-3.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-3.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 27.21’s next residual is DW-718 (real C1.15 packet + independent review), but the approved PG-ONPREM-1 lifecycle target is still ineligible: Production lifecycle Deployments remain zero-scaled, the explicit alpha pair is absent, and no Ready `memories-access-telemetry` pods exist.

**Approach:** Halt the DW-718 capture path without cluster or manifest mutation. Record fresh ineligibility evidence, keep DW-718 and C1.15 `pending` / `not complete`, leave Story 27.21 `in-progress` / operator handoff authoritative, and do not synthesize a packet or claim gate passage.

**Decisions:**
- NEXT_SLICE: DW-718 (real C1.15 packet + independent review).
- IF_DW718_ELIGIBILITY: Not eligible — halt; keep DW-718 open; no Kubernetes scale/rollout/patch and no Production manifest or alpha-env injection in this pass.

## Boundaries & Constraints

**Always:** Keep the collector read-only and bound to literal `C1.15` / `PG-ONPREM-1` / context `jpiquot@local` / namespace `hexalith-memories` / lifecycle-only selector. Keep packets secret-safe, immutable, `gateStatus: not-evaluated`, and `productionGatePassed: false`. Preserve `spec-27-21-runtime-control-plane-identity.md` as the operator handoff authority. Leave DW-719, DW-645, Story 27.4, A41, and unrelated dirty paths untouched.

**Ask First:** Any later eligibility change (scale Ready lifecycle pods, inject alpha pair, rollout, or manifest edit) before a future DW-718 capture attempt.

**Never:** Mutate the cluster or Production manifests in this pass, run the live capture against an ineligible target as if it were success, fabricate or copy fixture output into `artifacts/access-telemetry-c1/`, treat fixture success as C1.15 acceptance, expose `DAPR_API_TOKEN`, fall back to Server pods, close A41, advance Story 27.4, or rewrite frozen historical registration/hardening rows.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Confirmed ineligible target | Production patch still has two `replicas: 0` lifecycle Deployments; base lacks alpha pair; namespace has no Ready lifecycle pods; no C1.15 artifact directory | Halt DW-718 capture; record dated ineligibility evidence; story stays `in-progress`; DW-718 stays `open`; operator handoff stays `awaiting-operator` | Do not mutate cluster/manifests or invent a packet |
| Accidental capture attempt | Someone runs the live producer while the target is still ineligible | Producer may emit a secret-safe blocker packet and nonzero exit; that is not gate evidence and must not be treated as DW-718 completion | Leave checkpoint `pending` / `not complete`; do not promote blocker output to reviewed evidence |
| Scope creep | Pressure to also land DW-719 or DW-645 in this pass | Refuse; those remain separately open deferred residuals | Only DW-718 halt evidence is in scope |

</frozen-after-approval>

## Code Map

- `deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml` -- read-only proof both lifecycle Deployments are `replicas: 0`; do not edit.
- `deploy/kubernetes/base/access-telemetry-deployments.yaml` -- read-only proof alpha env pair is absent; do not edit.
- `tools/verify-access-telemetry-c1.ps1` -- sole C1.15 collector; reuse unchanged; do not run as a success path against the ineligible target in this pass.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md` -- authoritative `awaiting-operator` handoff and `operator_actions`; keep status and actions; append only a dated halt note if needed for this pass.
- `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` -- story `in-progress`, C1.15 `pending` / `not complete`; reconcile with a dated halt evidence note without claiming completion.
- `_bmad-output/initiative-memories/deferred-work.md:5334-5339` -- DW-718 remains `open`; append a dated 2026-09-05 reconfirmation that the target is still ineligible and capture was halted by human decision.
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, `_bmad-output/initiative-memories/archive-v6/epics.md`, `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md` -- leave C1.15 pending / Story 27.21 `in-progress` semantics intact unless a one-line dated halt pointer is required for truthfulness; do not advance Story 27.4 or A41.
- `artifacts/access-telemetry-c1/C1.15` -- must remain absent or contain only non-promoted blocker output; never seed from fixtures.

## Tasks & Acceptance

**Execution:**
- [x] `deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml` and `deploy/kubernetes/base/access-telemetry-deployments.yaml` -- re-verify zero replicas and missing alpha pair with the same read-only checks used by Story 27.21 -- prove the target is still ineligible without editing either file.
- [x] Cluster namespace `hexalith-memories` (context `jpiquot@local`) -- confirm no Ready pods for `app.kubernetes.io/name=memories-access-telemetry` -- record the observation; do not scale or patch.
- [x] `_bmad-output/initiative-memories/deferred-work.md` -- append a dated DW-718 note that 2026-09-05 reconfirmed ineligibility and halted capture per human decision -- keep `status: open`.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` and `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md` -- append a short dated halt/evidence note that C1.15 remains pending and operator actions remain outstanding -- do not mark complete or change sprint to done.
- [x] Worktree hygiene -- ensure no new synthesized C1.15 packet under `artifacts/` and no producer/manifest code changes landed for this halt pass -- `git status` stays free of capture-success claims.

**Acceptance Criteria:**
- Given the checked-in Production overlays and live namespace listing, when eligibility is rechecked, then both lifecycle Deployments remain zero-scaled, the alpha pair remains absent, and no Ready lifecycle pod is present.
- Given the human halt decision, when this pass finishes, then DW-718 remains `open`, Story 27.21 remains `in-progress`, C1.15 remains `pending` / `not complete`, and no immutable observed Production packet is promoted as reviewed evidence.
- Given the scoped diff, when it is reviewed, then no cluster mutation, Production manifest edit, DW-719/DW-645 work, Story 27.4 advancement, or A41 closure is included.

## Implementation Notes

Executed 2026-09-05 as a governance halt only. Manifest and live-namespace checks matched the Design Notes preconditions; DW-718, Story 27.21, and the operator handoff received dated ineligibility/halt notes without changing open/`in-progress`/`awaiting-operator` authority. Sprint status, Epic 27 context, epics.md, Story 27.4, A41, DW-719, and DW-645 were left untouched. Producer and Production manifests were not edited.

## Spec Change Log

- 2026-09-05: Halted DW-718 capture after reconfirming PG-ONPREM-1 C1.15 target ineligibility (`replicas: 0` ×2, alpha pair absent, no Ready lifecycle pods, no `artifacts/access-telemetry-c1/C1.15` directory). Appended dated open-status notes to DW-718, Story 27.21, and the operator handoff. No cluster mutation, Production manifest edit, packet synthesis, Story 27.4 advancement, or A41 closure.

## Review Triage Log

- `false` — Spec-3 Approach appears to conflate DW-718 ledger status with C1.15 `pending` / `not complete`. Evidence: Decisions and Tasks keep DW-718 `status: open`; C1.15 checkpoint wording is separate; fixing Approach would edit the frozen block / this build's spec, which triage rejects.
- `false` — DW-718 `source_spec` still cites only Spec-2. Evidence: Spec-2 originated DW-718; the 2026-09-05 reconfirmation is appended in `reason` and does not replace the origin source.
- `false` — Spec-3 `context` omits `deferred-work.md`. Evidence: Code Map and Tasks already bind DW-718; omitting context is not a runtime defect; fixing would edit this build's spec.
- `false` — Spec-3 Verification allegedly ends with `OTHER_DIRTY:`. Evidence: that dump lives only in the review staging diff file `/tmp/spec-27-21-3-review-diff.wDKgRE`, not in Spec-3 Verification on disk.
- `medium` — Story 2026-09-05 halt Verification bullet omitted Spec-3’s `check-story-slice-scope.py` and scoped `git diff --check` outcomes. Evidence: bullet originally recorded only eligibility/kubectl/`test ! -e`; patched to include both required outcomes.
- `false` — Missing dated halt pointer in `sprint-status.yaml` / `epic-27-context.md` / `epics.md`. Evidence: Spec-3 allows leaving them intact when already truthful; Story 27.21 remains `in-progress` and C1.15 pending without requiring a new pointer.
- `low` — kubectl listing does not assert Ready columns. Evidence: empty namespace listing already proves no Ready pods; everyday halt evidence does not need a more complex Ready-column parser. Rejected as low with non-trivial fix.
- `false` — Spec-3 `type: 'feature'` mislabels a governance halt. Evidence: cosmetic frontmatter; fix would edit this build's spec.
- `false` — Missing I/O matrix row for authorized resume/capture. Evidence: Intent is halt-only; resume remains Ask First / future DW-718 work outside this pass.
- `low` — DW-718 reconfirmation appended into one long `reason:` line. Evidence: readable enough for ledger scan; restructuring the ledger schema is more than a direct correction. Rejected as low.
- `false` — Code Map allows absent-or-blocker while Verification requires `test ! -e`. Evidence: this pass verified absence; Code Map’s blocker branch is a non-promoted allowance, not a failed hygiene check for the observed empty path.
- `false` — Ready True pod could make kubectl exit zero while misread as ineligibility. Evidence: observed output was “No resources found”; a Ready pod would appear in the listing and contradict the halt evidence narrative rather than silently pass.
- `false` — Partial alpha (one key present) makes the combined evidence command exit nonzero despite continued ineligibility. Evidence: both alpha keys remain absent today; the historical Story 27.21 evidence command was reused unchanged and correctly confirms the current state.
- `false` — Claim that Approach keeps “DW-718 … pending”. Evidence: same as first row; Decisions/Tasks keep ledger `open`; frozen wording fix rejected as editing this build's spec.
- verification-gap: no findings.

## Design Notes

Human choice on 2026-09-05: pursue DW-718, but halt because the target is not eligible and eligibility mutation is not authorized. Fresh checks already showed `replicas: 0` ×2, alpha absent, no lifecycle pods in `hexalith-memories`, and no `artifacts/access-telemetry-c1/C1.15` directory. This pass is an evidence/governance halt, not a producer change.

Deferred capture command (unchanged; do not treat as success in this pass):

```powershell
pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15
```

## Verification

**Commands:**
- `test "$(rg -c '^  replicas: 0$' deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml)" -eq 2 && ! rg -q -F -e 'AccessTelemetryLifecycle__ComponentIsAlpha' -e 'AccessTelemetryLifecycle__AllowAlphaComponent' deploy/kubernetes/base/access-telemetry-deployments.yaml` -- expected: exit 0 (still ineligible).
- `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry --no-headers` -- expected: no Ready lifecycle pods (empty or non-Ready only).
- `test ! -e artifacts/access-telemetry-c1/C1.15` -- expected: no promoted real packet directory from this halt pass.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` -- expected: story file still OK after any dated halt note.
- `git diff --check` -- expected: no whitespace errors on scoped touched governance paths.

### spec-27-21-runtime-control-plane-identity-2.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-2.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The C1.15 collector accepts two selected pods with the same Kubernetes UID, so a malformed or unstable target can appear to provide independent, consistent runtime identities. Its recheck contract and current handoff records also understate the exercised fail-closed coverage.

**Approach:** Reject duplicate pod UIDs, lock every post-capture identity/readiness drift branch with focused fixture evidence, and reconcile the current Story 27.21 handoff without claiming that the unavailable Production target has been observed or approved.

## Boundaries & Constraints

**Always:** Keep the collector read-only and bound to literal gate `C1.15`, profile `PG-ONPREM-1`, context `jpiquot@local`, namespace `hexalith-memories`, and lifecycle-only selector. Keep packets secret-safe, immutable, `gateStatus: not-evaluated`, and `productionGatePassed: false`. Preserve historical phase records and unrelated dirty worktree changes.

**Ask First:** Any Kubernetes scaling, patching, rollout, manifest change, Production write enablement, new C1 field/gate, or change to the frozen prior Story 27.21 contract.

**Never:** Fall back to Server pods, expose `DAPR_API_TOKEN`, synthesize a real C1.15 observation, treat fixture success or a blocker packet as gate acceptance, close A41, advance Story 27.4, or imply tenant-isolation/profile/approval proof outside C1.15.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Stable multi-pod capture | Ready lifecycle pods have distinct names and UIDs and consistent validated identities | Observed packet contains the allowlisted projection and remains unevaluated | Exit zero proves capture completeness only |
| Duplicate pod identity | Two selected pods share a case-sensitive UID | No observed packet is accepted | Write a secret-safe blocker packet and exit nonzero |
| Post-capture drift | Membership, label, deletion, readiness, lifecycle/daprd readiness, UID, or image changes on recheck | Capture fails closed for every drift family | Write a blocker packet naming the safe failure and exit nonzero |
| Approved target unavailable | Production lifecycle Deployments remain scaled to zero or lack explicit alpha values | Repository hardening completes while C1.15 stays pending | Do not mutate the cluster or claim real evidence |

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1.ps1:350-688` -- lifecycle selection and recheck; require string/nonblank ordinal name and UID identity for every eligible pod before any `kubectl exec`, then reuse the validated identity with ordinal readiness/container checks.
- `tools/verify-access-telemetry-c1.ps1:1-349,689-719` -- preserve bounded secret-scanned execution, create-new/read-only packets, hashing, and the always-unevaluated blocker envelope.
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py:41-211,213-907` -- fake target and whole-run fixtures; cover no-exec malformed/duplicate rejection, exact emitted identities, ordinal and type validation, every recheck shape/identity branch, secret exclusion, and structure-aware unavailable-target governance.
- `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md:7-114` -- reconcile current status/evidence while keeping initial backlog registration and the historical 6/12-test ledger rows intact.
- `_bmad-output/initiative-memories/deferred-work.md:115-120,5025-5030` -- preserve the migrated DW-17 wording, append its dated ownership correction, and retain the scoped open real-packet/reviewer residual.
- `_bmad-output/initiative-memories/archive-v6/epics.md:4944-5068` and `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml:164-472` -- preserve the 2026-08-03 backlog provenance separately from the dated current `in-progress` state without changing any gate disposition.
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md:9-43` -- retain baseline story order, rejected-access emission, three capacity horizons/checked arithmetic, and named predecessor gaps; change only the current 27.21 owner status.
- `deploy/kubernetes/base/access-telemetry-deployments.yaml` and `deploy/kubernetes/overlays/production/` -- read-only topology inputs; bind pending-state evidence to named lifecycle Deployments and the referenced Production patch.

## Tasks & Acceptance

**Execution:**
- [x] `tools/verify-access-telemetry-c1.ps1` -- validate all selected pod names and UIDs for nonblank ordinal uniqueness before the first metadata/alpha probe.
- [x] `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` -- use exact distinct identities for valid capture; prove duplicate UID causes zero exec probes; cover case-differing UIDs and every recheck count, replacement, name, label, deletion, Ready/container-shape, Boolean, UID, and image branch with secret-safe blockers.
- [x] `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` -- bind unavailable-target evidence to the two named Deployments and referenced Production patch, accept either blocking condition, scan Production inputs for alpha injection, and isolate the DW-718 section before checking `status: open`.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` and `_bmad-output/initiative-memories/deferred-work.md` -- reconcile current evidence/ownership and append records without rewriting history or the ledger migration.
- [x] `_bmad-output/initiative-memories/archive-v6/epics.md`, `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, and `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md` -- align initial-registration versus current-status wording while preserving execution order, unrelated safeguards, other gates, Production disablement, Story 27.4, and A41.

**Acceptance Criteria:**
- Given valid distinct-pod fixtures and each malformed or drift variant, when the focused C1.15 lane runs, then valid capture passes and every duplicate/drift case produces a safe nonzero blocker result.
- Given the live approved target has no Ready lifecycle pod or explicit alpha pair, when repository work completes, then story and sprint remain `in-progress`, C1.15 remains pending/not complete, and the exact operator command plus independent-review residual stay open.
- Given the final scoped diff, when governance and slice checks run, then Production writes, Story 27.4, A41, other C1 gates, frozen historical rows, and unrelated dirty changes are unchanged.

## Spec Change Log

- 2026-09-01: Implemented ordinal pod-UID uniqueness, distinct valid multi-pod fixtures, duplicate-UID rejection, complete post-capture drift coverage, and truthful in-progress handoff/ledger/context reconciliation. C1.15 remains pending and unevaluated.
- 2026-09-01 review loop 1: Review found that sequential duplicate detection could probe one pod before failing, several recheck shape branches were not explicit, the pending-state guard was text-fragile, the compiled context lost unrelated safeguards, and the untracked spec escaped `git diff --check`. The execution map now requires a full no-exec identity pre-pass, exhaustive branch-shaped fixtures, named Production topology and isolated-ledger checks, current-authority reconciliation, baseline context preservation, and a separate untracked-file whitespace check. This avoids premature probes, false pending evidence, stale authority, and unrelated context regression. KEEP ordinal identity comparison, bounded secret-safe packets, distinct valid multi-pod capture, pending/not-complete gate semantics, and the user-owned ledger migration.
- 2026-09-01 review loop 2: Review found that PowerShell string coercion admitted malformed numeric pod identities, default comparisons admitted case drift in Ready/container keys, governance assertions could be satisfied by unrelated document text, and current status had been folded into dated backlog provenance. The collector now requires raw string/nonblank identity values and ordinal condition/container names; fixtures cover initial malformed identities and case drift; governance parses authoritative rows/sections and pins the Production/A41/Story 27.4 boundaries; dated historical text is restored with separate current-hardening statements; path accounting and Code Map ranges are current. KEEP the frozen intent, literal C1.15/PG-ONPREM-1 target, read-only/no-cluster behavior, ordinal identity semantics, bounded secret-safe immutable packets, complete existing branch coverage, distinct valid multi-pod capture, `pending` / `not complete` gate state, disabled Production writes, Story 27.4 backlog, open A41/DW-17 and DW-718, historical 6/12-test rows, the user-owned ledger migration, and all unrelated safeguards.

## Design Notes

Kubernetes UID is the stable identity across pod-name reuse. Build validated ordinal name and UID sets for the complete selected collection before invoking metadata; a duplicate must produce zero exec probes. Membership means the eligible Running target set selected by the lifecycle-only selector, not every returned non-Running item. The post-capture pass independently revalidates collection shape, identities, readiness, and image.

The original `spec-27-21-runtime-control-plane-identity.md` with `status: awaiting-operator` remains the authoritative operator handoff for real capture and independent disposition. This follow-up spec governs repository hardening only and cannot synthesize, replace, or approve that operator evidence.

## Verification

**Commands:**
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` -- expected: every C1.15 producer fixture passes, including duplicate-UID and recheck-drift blockers.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` -- expected: exactly one governed story passes scope validation.
- `git diff --check -- tools/verify-access-telemetry-c1.ps1 tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py _bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md _bmad-output/initiative-memories/deferred-work.md _bmad-output/initiative-memories/archive-v6/epics.md _bmad-output/initiative-memories/archive-v6/sprint-status.yaml _bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md` -- expected: no tracked scoped whitespace errors.
- `git diff --no-index --check -- /dev/null _bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-2.md` -- expected: no output and exit 1 because the whitespace-clean untracked file differs from `/dev/null`.

## Suggested Review Order

**Fail-closed identity validation**

- Preflight the complete pod set before any metadata probe can execute.
  [`verify-access-telemetry-c1.ps1:385`](../../../../../tools/verify-access-telemetry-c1.ps1#L385)

- Revalidate ordinal identity, readiness, and image invariants after capture.
  [`verify-access-telemetry-c1.ps1:609`](../../../../../tools/verify-access-telemetry-c1.ps1#L609)

**Regression contract**

- Prove duplicate UIDs block before exec while case-distinct UIDs remain valid.
  [`runtime_control_plane_identity_test.py:420`](../../../../../tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py#L420)

- Reject non-string, blank, and duplicate initial identities without probing containers.
  [`runtime_control_plane_identity_test.py:505`](../../../../../tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py#L505)

- Exercise every post-capture collection, readiness, identity, and image drift branch.
  [`runtime_control_plane_identity_test.py:526`](../../../../../tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py#L526)

- Bind unavailable-target governance to authoritative topology and status sections.
  [`runtime_control_plane_identity_test.py:764`](../../../../../tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py#L764)

**Operator handoff and governance**

- Record passing hardening evidence without claiming Production gate acceptance.
  [`27-21-runtime-and-control-plane-identity.md:81`](../../../archive-v6/build-records/27-21-runtime-and-control-plane-identity.md#L81)

- Keep real packet capture and independent review as an explicit open residual.
  [`deferred-work.md:5025`](../../../deferred-work.md#L5025)

- Separate historical backlog registration from the current in-progress hardening state.
  [`epics.md:4944`](../../../archive-v6/epics.md#L4944)

- Preserve the sprint boundary: C1.15 pending and Story 27.4 backlog.
  [`sprint-status.yaml:460`](../../../archive-v6/sprint-status.yaml#L460)

- Summarize cross-story ownership without moving any Production-write boundary.
  [`epic-27-context.md:41`](../../../archive-v6/epic-context/epic-27-context.md#L41)

### spec-27-21-runtime-control-plane-identity.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** C1.15 has no owner or complete producer: Story 27.3 observes only a Server-sidecar runtime/digest subset, not the lifecycle workload's Scheduler, actor, feature, or alpha identities.

**Approach:** Add the neutral C1 runner/packet scaffold with only literal mode `C1.15`, prove it with a fake-target fixture, author gate-only Story 27.21, and register it as `backlog` only after every check passes.

## Boundaries & Constraints

**Always:** Target running `memories-access-telemetry` pods only; record runtime version, daprd `imageID`, metadata app ID, Scheduler addresses, actor types, enabled features, and explicit `ComponentIsAlpha`/`AllowAlphaComponent`. Use the in-container `DAPR_API_TOKEN` without exposing it. Emit immutable JSON for `C1.15`/`PG-ONPREM-1` with command/source hashes, `producerStatus`, and `gateStatus: not-evaluated`; incomplete observations block with nonzero exit.

**Ask First:** Runtime mutation, product/manifest change, another gate mode, or substituting Dapr features for component alpha opt-in.

**Never:** Fall back to Server pods, leak a token, reuse the broad Story 27.3 packet as proof, synthesize evidence, claim C1.15 passed, enable writes, advance Story 27.4, close A41, or register partially.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Complete observation | Running lifecycle pod with digest, metadata, and alpha settings | Packet contains every identity and stays `not-evaluated` | Exit zero proves capture only |
| Disabled/partial target | No pod, missing field, wrong app ID, malformed JSON, or token-shaped output | Blocker packet names the safe failure | Exit nonzero; no fallback |
| Unsupported gate | Value other than `C1.15` | No producer runs | Parameter validation fails |

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1.ps1` -- dispatcher, packet envelope, and sole C1.15 collector.
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` -- whole-run fake-`kubectl` fixture.
- `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` -- gate-only story and required governance records.
- Epic, sprint, context, and deferred records -- conditional C1.15 ownership reconciliation only.

## Tasks & Acceptance

**Execution:**
- [x] `tools/verify-access-telemetry-c1.ps1` -- implement strict C1.15 dispatch, read-only collection, secret-safe evidence, and fail-closed packet status.
- [x] `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` -- cover complete, blocked, secret-canary, and unsupported-gate runs.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md` -- author only C1.15 with the mandated classifications, Slice Proof, canonical Epic AC Verification, literal command, pending review, and `not complete` state.
- [x] `_bmad-output/initiative-memories/archive-v6/epics.md`, `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`, and `_bmad-output/initiative-memories/deferred-work.md` -- reconcile C1.15 ownership and add only the `backlog` row after fixture and slice guard pass.

**Acceptance Criteria:**
- Given the complete focused fixture, when the literal C1.15 mode runs, then the immutable packet contains every required observation, excludes the token canary, and states that the gate was not evaluated or passed.
- Given any incomplete target observation, when the mode runs, then it writes a blocker packet, exits nonzero, and never samples a different app.
- Given the completed transaction, when both checks pass, then only Story 27.21 is registered as backlog; Story 27.4, Production writes, and A41 stay unchanged.

## Spec Change Log

- 2026-08-03: Implemented and fixture-proved the sole C1.15 producer, created the one-gate story and governance records, passed the pre-registration transaction gate, and registered Story 27.21 as `backlog`. C1.15 remains `pending` / `not complete`; no Production pass is claimed.
- 2026-08-03: Final review hardened the producer's timeout, metadata schema, stable-pod and multi-pod drift handling, allowlisted hash provenance, packet write protection, authenticated fake-target contract, focused edge coverage, and CI adoption. The focused lane now passes 12/12 and the CI inventory guard passes 1/1; the gate state is unchanged.

## Design Notes

Treat Dapr metadata and lifecycle alpha settings as distinct evidence. Missing explicit alpha values block even when `enabledFeatures` exists. Fixture success proves only producer behavior. Real command:

`pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15`

## Dev Notes

### Epic AC Verification

Verified 2026-08-03 against worktree HEAD `3f758f9a`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| "Story 27.21 / C1.15 is unregistered and needs a literal producer" | Existence | `test ! -e tools/verify-access-telemetry-c1.ps1 && ! rg -q '27-21-runtime-and-control-plane-identity' _bmad-output/{planning-artifacts/epics.md,implementation-artifacts/sprint-status.yaml}` | Runner and registration are absent | `confirmed` |
| "The current lifecycle target cannot provide C1.15 running evidence" | Behavioral | `rg -n 'replicas: 0' deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml` | Both lifecycle deployments are zero-scaled | `confirmed` |
| "The old packet is not a complete C1.15 producer" | Behavioral | `rg -n 'sidecar_image_digests|daprd_version|scheduler|actor|enabled_features|alpha' tools/verify_access_telemetry_lifecycle.py tests/tooling/access_telemetry_lifecycle/test_adapter_profile.py` | Existing tests cover runtime/digest mechanics but not the four remaining lifecycle observations or literal C1.15 dispatch | `confirmed` |

## Verification

**Commands:**
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'runtime_control_plane_identity_test.py' -v` -- expected: focused runner fixtures all pass.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` -- expected: exactly one governed story checked, status OK.
- `git diff --check` -- expected: no whitespace errors while unrelated changes remain untouched.

## Suggested Review Order

**Producer boundary**

- Start with the sole-gate dispatcher, bounded process execution, and fail-closed envelope.
  [`verify-access-telemetry-c1.ps1:2`](../../../../../tools/verify-access-telemetry-c1.ps1#L2)

- Trace authenticated metadata projection, strict typing, alpha identity, and multi-pod drift.
  [`verify-access-telemetry-c1.ps1:335`](../../../../../tools/verify-access-telemetry-c1.ps1#L335)

- Confirm observed and blocked packets always leave the Production gate unevaluated.
  [`verify-access-telemetry-c1.ps1:497`](../../../../../tools/verify-access-telemetry-c1.ps1#L497)

**Gate contract and registration**

- Review the frozen one-gate intent before the implementation-shaped records.
  [`spec-27-21-runtime-control-plane-identity.md:13`](../../../archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md#L13)

- Verify classification, slice proof, evidence table, and incomplete checkpoint state.
  [`27-21-runtime-and-control-plane-identity.md:5`](../../../archive-v6/build-records/27-21-runtime-and-control-plane-identity.md#L5)

- Check the Epic 27 copy registers only Story 27.21 and C1.15.
  [`epics.md:4977`](../../../archive-v6/epics.md#L4977)

- Confirm execution order and development status remain backlog-only.
  [`sprint-status.yaml:157`](../../../archive-v6/sprint-status.yaml#L157)

- Confirm compiled context assigns C1.15 while holding the other gates.
  [`epic-27-context.md:14`](../../../archive-v6/epic-context/epic-27-context.md#L14)

- Confirm the historical producer gap remains open pending real reviewed evidence.
  [`deferred-work.md:2545`](../../../deferred-work.md#L2545)

**Verification and adoption**

- Inspect whole-run authentication, hash provenance, immutability, and secret-exclusion assertions.
  [`runtime_control_plane_identity_test.py:176`](../../../../../tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py#L176)

- Inspect multi-pod consistency and every gate-relevant drift branch.
  [`runtime_control_plane_identity_test.py:300`](../../../../../tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py#L300)

- Review the complete running-target observation fixture.
  [`c1_15_complete.json:2`](../../../../../tests/tooling/access_telemetry_c1/fixtures/c1_15_complete.json#L2)

- Confirm CI runs the exact focused producer fixture lane.
  [`ci.yml:254`](../../../../../.github/workflows/ci.yml#L254)

## Review Triage Log

### 2026-08-31 — Review pass
- intent_gap: 0
- bad_spec: 0
- patch: 18 (high 9, medium 7, low 2)
- defer: 0
- reject: 10 (high 0, medium 0, low 10)
- addressed_findings:
  - `[high]` `[patch]` Made the fake target reject every post-context command that lacks the exact Kubernetes context and namespace, and asserted both packet fields.
  - `[high]` `[patch]` Bound the fake metadata contract to the exact in-container token header expansion and added the missing-token blocker case.
  - `[high]` `[patch]` Required the fake alpha probe to reference both lifecycle alpha environment variables exactly once.
  - `[high]` `[patch]` Prevented the actual in-container DAPR token value from crossing the metadata probe boundary even if the endpoint echoes it.
  - `[high]` `[patch]` Rejected quoted authorization and DAPR-token JSON properties before projection.
  - `[high]` `[patch]` Rejected non-array Kubernetes pod-list payloads rather than coercing malformed content into an observation.
  - `[high]` `[patch]` Re-read the selected pods after capture and rejected membership, UID, readiness, label, or sidecar-image drift.
  - `[high]` `[patch]` Preserved case-sensitive actor, feature, and per-pod identity drift instead of collapsing it during normalization.
  - `[high]` `[patch]` Replaced the unobserved `productionLifecycleWrites: disabled` claim with the truthful `not-evaluated` state.
  - `[medium]` `[patch]` Added unsupported-profile parameter-binding coverage before any producer or kubectl command can run.
  - `[medium]` `[patch]` Rejected duplicate running-pod identities.
  - `[medium]` `[patch]` Range-checked Scheduler ports to 1 through 65535.
  - `[medium]` `[patch]` Rejected ambiguous dual Scheduler-address aliases.
  - `[medium]` `[patch]` Added a bounded completion wait for redirected child-process streams.
  - `[medium]` `[patch]` Replaced unbounded stdout/stderr accumulation with a one-megabyte draining capture and added an oversized-output blocker test.
  - `[medium]` `[patch]` Removed a packet if applying its read-only attribute fails.
  - `[low]` `[patch]` Changed CI discovery to the directory-wide `*_test.py` contract so later C1 fixture files cannot be skipped silently.
  - `[low]` `[patch]` Normalized all touched files to the repository line-ending policy.

## Auto Run Result

Summary: Hardened the existing C1.15 runtime/control-plane identity producer and its fake-target contract without evaluating or passing the Production gate. The repository-side work is complete; real running-target capture and independent review remain operator-owned.

Files changed:

- `.github/workflows/ci.yml` — discover every access-telemetry C1 fixture file.
- `tools/verify-access-telemetry-c1.ps1` — bound probe output, harden secret handling and metadata validation, revalidate pod identity, and keep unevaluated states truthful.
- `tests/tooling/access_telemetry_c1/fixtures/c1_15_complete.json` — add the stable pod UID required for revalidation.
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py` — mutation-sensitive target, token, alpha, malformed-input, drift, profile, and output-boundary coverage.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md` — record review triage, verification, and operator handoff.

Review findings breakdown: 18 patches applied, 0 items deferred, and 10 findings rejected as duplicate, unrelated-history noise, or outside the frozen C1.15 observation fields.

Follow-up review recommendation: `true`; patched findings were high 9, medium 7, low 2, for a medium/low score of `3 × 7 + 2 = 23`, and high-severity patches independently require follow-up review.

Verification performed:

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` — focused fixture lane passed after hardening.
- `dotnet test tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~CiWorkflow_RunsEveryToolingFixtureSuiteThatGuardsAShippedTool' --noLogo` — selected zero tests under the repository's Microsoft.Testing.Platform runner and exited 5; this stale filter form is not acceptance evidence.
- `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj --configuration Release --no-restore --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` — succeeded with 0 warnings and 0 errors.
- `dotnet exec tests/Hexalith.Memories.Cli.Tests/bin/Release/net10.0/Hexalith.Memories.Cli.Tests.dll -method Hexalith.Memories.Cli.Tests.Ci.CiTestInventoryTests.CiWorkflow_RunsEveryToolingFixtureSuiteThatGuardsAShippedTool -noLogo` — 1 test passed.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — passed for exactly one story file.
- `git diff --check` — passed after repository-policy line-ending normalization.

Residual risks: C1.15 remains `not-evaluated`; no approved running lifecycle pod or independently reviewed packet was available in this repository session. The packet records the approved context label and namespace but does not add a Kubernetes cluster fingerprint, profile hash, or cryptographic signature because those identities are outside the frozen C1.15 field set and are owned by the surrounding Epic 27 evidence sequence.

## 2026-09-05 DW-718 Halt Note

Fresh read-only eligibility checks reconfirmed the approved PG-ONPREM-1 target is still ineligible: both Production lifecycle Deployments remain `replicas: 0`, the explicit alpha env pair remains absent from the base Deployments, and namespace `hexalith-memories` (context `jpiquot@local`) has no Ready `memories-access-telemetry` pods. DW-718 capture was halted by human decision without cluster or Production-manifest mutation and without synthesizing a C1.15 packet. This handoff remains `awaiting-operator`; `operator_actions` are unchanged; C1.15 remains `pending` / `not complete`.

### 27-21-runtime-and-control-plane-identity.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md`. This is earlier evidence, not a second plan.

# Story 27.21: Runtime and Control-Plane Identity

Status: done

## Story

As a Deployment Adapter Developer,
I want one read-only C1.15 producer for the running access-telemetry lifecycle workload,
so that an independent reviewer can evaluate runtime and control-plane identity without another gate being inferred or discharged.

This was the first successor registration transaction and was initially registered as `backlog`. The implementation is `done` after full verification and final implementation code review. Independent real-packet review has accepted and completed only the C1.15 runtime/control-plane identity capture outcome. Production acceptance and writes are unchanged.

## Acceptance Criteria

1. **Given** one or more ready, running pods selected only by `app.kubernetes.io/name=memories-access-telemetry`, **when** the literal C1.15 producer runs, **then** it emits a new immutable JSON packet for `C1.15` / `PG-ONPREM-1` containing the lifecycle app ID, Dapr runtime version, daprd `imageID` digest, Scheduler connected addresses, actor types, enabled features, and explicit runtime values for `AccessTelemetryLifecycle__ComponentIsAlpha` and `AccessTelemetryLifecycle__AllowAlphaComponent`; the packet includes source and command hashes, reads metadata with the in-container `DAPR_API_TOKEN` without exposing that value, records `producerStatus: observed`, and keeps `gateStatus: not-evaluated` and `productionGatePassed: false`.
2. **Given** no running lifecycle pod, a partial or malformed observation, a wrong lifecycle app ID, an invalid alpha pair, or secret-shaped probe output, **when** the producer runs, **then** it writes a secret-safe blocker packet, exits nonzero, keeps the gate `not-evaluated`, and never queries or falls back to a Server pod.
3. **Given** an unsupported gate value, **when** the runner is invoked, **then** PowerShell parameter validation rejects it before any producer or `kubectl` command runs. Registering this story as `backlog` and proving its producer fixture do not pass C1.15, enable Production lifecycle writes, advance Story 27.4, or close A41.

## Tasks / Subtasks

- [x] Add the neutral C1 runner/packet scaffold with only literal mode `C1.15`.
- [x] Add a focused fake-target fixture for complete, blocked, malformed, secret-shaped, and unsupported-gate paths.
- [x] Record one owner, one command/artifact, one independent reviewer, and one incomplete checkpoint for C1.15.
- [x] Reconcile C1.15 ownership in the Epic 27 context and deferred-work register without claiming a Production pass.
- [x] Register only Story 27.21 as `backlog` after the focused fixture, story-slice guard, and whitespace check pass.

## Exact Evidence Command

```powershell
pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15
```

The command is a read-only observation producer. An exit-zero packet proves capture completeness only. The real packet and independent disposition below now establish C1.15 as accepted/complete for captured runtime/control-plane identity only; they authorize no Production writes or other gate.

## Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Approved Sprint Change Proposal 2026-08-01, Annex A C1.15 row | `historical-reference-only` | Requirement and evidence semantics for the C1.15 observation only; it supplies no current ownership, producer, or pass state. |
| Withdrawn Stories 27.5/27.6 and their bundled successor definitions | `anti-template` | Split provenance only; never reuse their tasks, acceptance-criterion density, checkpoint grouping, or proof shape. |
| Story 27.3 adapter-profile collector and packet mechanics in current source | `current-narrow-pattern` | Reverified use is limited to daprd `imageID`/version capture and secret-safe hash-ledger mechanics; the broad Story 27.3 packet is not C1.15 proof and its Server target is never reused. |

## Slice Proof

This story owns exactly one independently demonstrable gate. The row is also the complete checkpoint table for this story.

| Gate | Single outcome | Accountable owner | Literal evidence command / artifact | Independent reviewer | Review state | Completion state |
| :--- | :------------- | :---------------- | :---------------------------------- | :------------------- | :----------- | :--------------- |
| C1.15 | Runtime and control-plane identity captured from the running `memories-access-telemetry` target | Deployment Adapter Developer | `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15`; [observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T104156676Z-af39ddb5939044f38e438e6e584c3268.json) SHA-256 `17d7f350c3193ce6663364b0b4e6ef52d8f319f4ca4c0a25e9886a006ff0ed87`; [independent disposition](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-framed-packet-review-20261004T104839838701Z-1b6be26b1d604a50bc53eefcc2203278.json) SHA-256 `8a70077297e68962f12da991d76c37a58a2faa86697ea0e2212f590941e62c73` | `/root/review_c1_packet` | accepted | complete |

## Dev Notes

- The approved execution order places identity Stories 27.21-27.24 before the capability/evidence successors. The initial transaction created only Story 27.21 and only C1.15 as `backlog`; the historical initial hardening pass moved that existing owner to `in-progress` without registering another gate.
- Dapr `enabledFeatures` and the lifecycle options `ComponentIsAlpha` / `AllowAlphaComponent` are separate observations. An empty but present feature list is a valid observation; either missing alpha value is blocking.
- The producer executes the authenticated metadata request inside the lifecycle container. The bounded raw response crosses `kubectl exec` only into runner memory, is secret-scanned, and is discarded; only strictly validated allowlisted fields and their projection hash enter the packet. No token value is accepted into a packet, blocker, transcript, source hash, or command ledger.
- The checked-in Production manifest keeps the lifecycle Deployment at zero replicas and omits the explicit alpha pair. The independently accepted real C1.15 capture used the separately authorized live target at `jpiquot@local` / `hexalith-memories`, with one Ready lifecycle replica and writes disabled. The checked-in zero-scaled inputs remain unchanged; the capture supplies no Production pass.

### Epic AC Verification

Verified 2026-08-03 against worktree baseline `3f758f9ab019ca64a793e268470a7e4663cbc1fa` and the bounded Story 27.21 transaction.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| "Story 27.21 maps only C1.15 — runtime/control-plane identity." | Existence/location | `rg -n '^\| 27\.21 \| C1\.15 — runtime/control-plane identity' _bmad-output/initiative-memories/sprint-change-proposal-2026-08-03.md` | The approved mapping contains exactly the Story 27.21 / C1.15 row and names its six identity families. | `confirmed` |
| "The running target is the lifecycle app ID `memories-access-telemetry`." | Location | `rg -n -e 'app.kubernetes.io/name: memories-access-telemetry$' -e 'dapr.io/app-id: memories-access-telemetry$' -e 'name: lifecycle$' deploy/kubernetes/base/access-telemetry-deployments.yaml` | The Deployment label, Dapr app ID, and lifecycle container are present under the named workload. | `confirmed` |
| "The checked-in Production target is not currently able to supply running C1.15 evidence." | Behavioral | `test "$(rg -c '^  replicas: 0$' deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml)" -eq 2 && ! rg -q -F -e 'AccessTelemetryLifecycle__ComponentIsAlpha' -e 'AccessTelemetryLifecycle__AllowAlphaComponent' deploy/kubernetes/base/access-telemetry-deployments.yaml` | Both lifecycle Deployments are zero-scaled by the Production patch and the explicit alpha environment pair is absent from the base workload. | `confirmed` |
| "The runner accepts only literal C1.15 and never marks the Production gate passed." | Behavioral | `rg -n -F -e "ValidateSet('C1.15')" -e "gateStatus = 'not-evaluated'" -e 'productionGatePassed = $false' tools/verify-access-telemetry-c1.ps1` | One literal gate is accepted; every observed or blocked packet stays `not-evaluated` with `productionGatePassed = false`. | `confirmed` |
| "The focused fixture emits every required observation, fails incomplete evidence closed, avoids Server fallback, and excludes the token canary." | Behavioral | `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'runtime_control_plane_identity_test.py' -v` | Twelve test methods pass across complete, disabled, partial, malformed, secret-shaped, authentication, timeout, multi-pod drift, alpha, empty-feature, wrong-context, readiness, and unsupported-gate cases. | `confirmed` |
| "All twenty-five running-target C1 gates are held without a registered story owner." | Quantitative/existence | `rg -n -F -e 'all twenty-five' -e 'All twenty-five' -e 'Story 27.21' -e 'remaining twenty-four' _bmad-output/initiative-memories/archive-v6/epics.md _bmad-output/implementation-artifacts/{sprint-status.yaml,epic-27-context.md}` | This transaction registers Story 27.21 as the sole owner of C1.15; the remaining twenty-four C1 gates stay held and unowned. The planning and compiled-context copies are corrected in the same transaction. | `corrected` |

## Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'runtime_control_plane_identity_test.py' -v` — 12 tests passed.
- `dotnet test tests/Hexalith.Memories.Cli.Tests/Hexalith.Memories.Cli.Tests.csproj -c Release --no-restore --filter 'FullyQualifiedName~CiWorkflow_RunsEveryToolingFixtureSuiteThatGuardsAShippedTool' --noLogo` — 1 test passed; the new tooling lane is wired into CI.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — required before registration and rerun after registration.
- `git diff --check` — required before registration and rerun after registration.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` — current 2026-09-01 review-loop-2 hardening lane passed 20/20 test methods, including malformed-name/UID no-exec rejection, duplicate-identity rejection, ordinal recheck drift, exhaustive recheck branches, and unavailable-target governance fixtures.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — current 2026-09-01 result: `story-slice-scope: OK - 1 story file(s) checked`.
- The spec-scoped tracked `git diff --check` and untracked-spec `git diff --no-index --check -- /dev/null ...` checks passed; the latter returned the expected exit 1 solely because the clean untracked spec differs from `/dev/null`.
- 2026-09-05 DW-718 halt evidence: `test "$(rg -c '^  replicas: 0$' deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml)" -eq 2 && ! rg -q -F -e 'AccessTelemetryLifecycle__ComponentIsAlpha' -e 'AccessTelemetryLifecycle__AllowAlphaComponent' deploy/kubernetes/base/access-telemetry-deployments.yaml` exited 0; `kubectl --context jpiquot@local -n hexalith-memories get pods -l app.kubernetes.io/name=memories-access-telemetry --no-headers` returned no resources; `test ! -e artifacts/access-telemetry-c1/C1.15` exited 0; `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` reported `story-slice-scope: OK - 1 story file(s) checked`; scoped `git diff --check` on the halt-pass governance paths passed with no whitespace errors. Capture halted; C1.15 remains `pending` / `not complete`.
- 2026-10-03 DW-719 verification: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed 24/24 methods in 181.137 seconds. Comparable discovery is `20 -> 24` (phase delta `+4`, cumulative delta `+18` from the 6-method creation baseline). Before the fix, the two new encoded-secret methods reproduced 14 exit-zero bypasses; after the fix, decoded discarded names/values, nested objects/arrays, credential names, all existing token prefixes, and decoded credential text reject with the constant safe blocker before projection/alpha. Benign extras retain identical observations, source/command ledgers, allowlisted hashes, and immutable packets; malformed/type/depth/output-bound checks still fail closed.
- 2026-10-03 governance verification: `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` reported `story-slice-scope: OK - 1 story file(s) checked`; tracked `git diff --check` and the untracked-spec `git diff --no-index --check -- /dev/null _bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-4.md` whitespace check passed (the latter exits 1 for the new clean file). Only DW-719 closes. DW-718/DW-645 remain open; C1.15 stays `pending` / `not complete`, Story 27.21 stays `in-progress`, and the original `awaiting-operator` handoff and Production restrictions remain authoritative.

- 2026-10-03 parser follow-up verification: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed 27/27 methods in 246.606 seconds (`/tmp/c1-parser-final-verification.log`). Comparable discovery is `24 -> 27` (phase delta `+3`, cumulative delta `+21` from the 6-method creation baseline). Regressions cover decoded duplicate names, nested object/array duplicates, overwritten encoded secrets, undecodable Unicode name collisions, non-object array roots, and empty responses; valid separate-object repeated names and escaped names preserve observations and allowlisted hashes. Independent review corrections were applied; direct whole-run probes also confirmed depth-30 acceptance/depth-31 rejection and fail-closed malformed-second-pod handling. The slice guard, PowerShell syntax, and whitespace checks pass. Aspire baseline startup exited 2 at its 120-second restore timeout; no running AppHost was available. The two parser follow-ups resolve; DW-718 and all gate/write/operator restrictions remain unchanged.

## Dev Agent Record

### Completion Notes

- Implemented only the C1.15 observation producer and a neutral packet envelope.
- Hardened the producer with an all-pod ordinal name/UID uniqueness pre-pass before the first exec probe, exact distinct valid identities, and fail-closed recheck coverage for every collection-shape, readiness, identity, and image branch.
- Fixture success establishes producer behavior, not the Production gate result.
- The initial registration remains a historical `backlog` event. Current story and sprint state are `done` after full verification and final code review; the independently reviewed C1.15 identity-capture checkpoint is `accepted` / `complete`. Production lifecycle writes, other gates, Story 27.4, and A41 remain unchanged.
- 2026-09-05: DW-718 capture halted after reconfirming the approved PG-ONPREM-1 target is still ineligible (zero-scaled lifecycle Deployments, missing alpha pair, no Ready lifecycle pods). No packet was synthesized; operator handoff remains `awaiting-operator`.
- 2026-10-03: Closed only DW-719 after scanning all decoded metadata names/string values before extraction with the existing secret predicate. Discarded diagnostics remain memory-only and never enter observations or source hashes. Repository fixtures supply no running-target gate credit; DW-718 capture/review remains operator-owned and all story/gate/write restrictions remain unchanged.

- 2026-10-03: Resolved the two DW-719 review parser follow-ups with bounded object-root/decoded-name preflight before conversion. All 27 fixture methods pass after independent review corrections. The approved target still has no lifecycle pods and both lifecycle Deployments at zero replicas; no real evidence was synthesized and the original operator handoff remains authoritative.

### File List

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-2.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-3.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-4.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-5.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-6.md`
- `.github/workflows/ci.yml`
- `tools/verify-access-telemetry-c1.ps1`
- `tests/tooling/access_telemetry_c1/fixtures/c1_15_complete.json`
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`
- `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/epics.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-08-03 | create-story | Created the one-gate C1.15 story, producer, fixture, and conditional backlog registration; no Production pass or write enablement. | Creation baseline records 6 discovered test methods; phase delta `+0`, cumulative story delta `+0`; exact evidence: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'runtime_control_plane_identity_test.py' -v` (6 passed). | `matched 9/9` story-scoped paths from `git status --short -- _bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md tools/verify-access-telemetry-c1.ps1 tests/tooling/access_telemetry_c1/fixtures/c1_15_complete.json tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py _bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md _bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md _bmad-output/initiative-memories/deferred-work.md _bmad-output/initiative-memories/archive-v6/epics.md _bmad-output/initiative-memories/archive-v6/sprint-status.yaml`; unrelated pre-existing dirty paths and unrelated pre-existing hunks in `epics.md` are user-owned and outside this scoped comparison. |
| 2026-08-03 | code-review | Applied bounded review patches for authenticated-fixture enforcement, timeout handling, strict metadata schema/bounds, stable-pod readiness, complete multi-pod drift detection, allowlisted source-hash provenance, read-only packet creation, exact hash assertions, and CI adoption. C1.15 remains unevaluated. | Review phase delta `+6`, cumulative story delta `+6`; comparable discovery `6 -> 12` test methods under `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'runtime_control_plane_identity_test.py' -v` (12 passed). CI inventory: 1/1 passed under the exact focused `dotnet test` command recorded above. | `matched 10/10` story-scoped paths from `git status --short -- .github/workflows/ci.yml _bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md tools/verify-access-telemetry-c1.ps1 tests/tooling/access_telemetry_c1/fixtures/c1_15_complete.json tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py _bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md _bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md _bmad-output/initiative-memories/deferred-work.md _bmad-output/initiative-memories/archive-v6/epics.md _bmad-output/initiative-memories/archive-v6/sprint-status.yaml`; unrelated pre-existing dirty paths and unrelated pre-existing hunks in `epics.md` remain user-owned and outside this scoped comparison. |
| 2026-09-01 | C1.15 identity hardening | Added the no-exec full identity pre-pass, distinct/case-sensitive UID fixtures, exhaustive post-capture drift blockers, and truthful current-state/unavailable-target governance. C1.15 remains unevaluated. | Hardening phase adds 3 focused test methods (`17 -> 20`) plus branch-shaped subtests; current verification is recorded above after execution. | `matched 8/8` current-pass paths: `tools/verify-access-telemetry-c1.ps1`, `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`, `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md`, `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/archive-v6/epics.md`, `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`, and `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-2.md`; unrelated worktree changes remain untouched. |
| 2026-09-05 | DW-718 halt | Reconfirmed PG-ONPREM-1 C1.15 target ineligibility and halted capture per human decision; no cluster/manifest mutation and no synthesized packet. C1.15 remains `pending` / `not complete`; Story 27.21 remains `in-progress`; DW-718 remains `open`. | No producer/test delta; governance evidence only. | `matched 4/4` halt-pass paths: `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md`, `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity.md`, and `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-3.md`. |
| 2026-10-03 | DW-719 decoded metadata secret rejection | Scan complete decoded metadata before extraction with the unchanged predicate and constant blocker; retain raw/projection checks and allowlisted provenance. Close only DW-719; C1.15 remains `pending` / `not complete`, Story 27.21 remains `in-progress`, and DW-718/DW-645/operator restrictions remain unchanged. | Phase delta `+4`, comparable discovery `20 -> 24`, cumulative story delta `+18` from the 6-method creation baseline; the exact directory-wide fixture command recorded above passed 24/24. | `matched 6/6` current-pass paths from scoped `git status --short`: `tools/verify-access-telemetry-c1.ps1`, `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`, `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md`, `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`, and `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-4.md`; the context/spec were workflow-owned before implementation, and user-owned `references/Hexalith.Builds` / `references/Hexalith.Commons` pointer changes remain outside this slice. |
| 2026-10-03 | Lossless metadata JSON validation | Reject duplicate/undecodable decoded property names and non-object roots before conversion; normalize empty responses to the safe malformed blocker. Resolve the two DW-719 review parser follow-ups only; C1.15 remains pending/not complete and the parent story in-progress. | Phase delta `+3`, comparable discovery `24 -> 27`, cumulative story delta `+21`; final directory-wide fixture command passed 27/27 in 246.606 seconds. Independent review: two corrections applied and two low coverage improvements rejected after direct behavioral checks. | `matched 5/5` current-pass paths: `tools/verify-access-telemetry-c1.ps1`, `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`, `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/archive-v6/build-records/27-21-runtime-and-control-plane-identity.md`, and `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-21-runtime-control-plane-identity-5.md`; concurrent user staging in `.gitmodules` / `references/Hexalith.McpCli` / `references/Hexalith.Platform` remains outside this slice and untouched. |
| 2026-10-04 | C1.15 capture and accepted packet review | Prepared only the authorized disabled lifecycle target, corrected the Pod-spec false positive through metadata/status-only discovery/recheck, captured and independently accepted the exact C1.15 identity packet, and closed only DW-718. Story remains review pending final code review; Production/other-gate/Story 27.4/A41 authority is unchanged. | Phase delta `+3`, discovery `27 -> 30`, cumulative delta `+24`; complete producer lane passed 30/30 in 306.537 seconds. Governance assertion replacement adds `+0` methods; the focused accepted-evidence check is recorded below. | `matched 7/7` current tracked execution paths: producer, fixture, Story 27.21, Spec6, DW-718 ledger, sprint status, and Epic 27 cache. Original handoff preserved as historical; the blocker, observed packet, and independent review are three separate local ignored immutable artifacts. |
| 2026-10-04 | Review loop 1 projection reimplementation | Corrected field-major multi-pod association and fake output, added exact-once distinct-phase provenance assertions, corrected two historical sprint comments and recaptured real disabled-target identity evidence. New independent packet review and full verification are root-owned pending work. | Phase delta `+1`, discovery `30 -> 31`, cumulative delta `+25`; focused lane 12/12 and preserved accepted-governance lane 1/1 passed. | `matched 7/7` existing tracked execution paths; three prior immutable artifacts preserved plus one new ignored immutable packet. |
| 2026-10-04 | Review iteration2 per-Pod framing | Preserved each selected Pod as a bounded metadata/status frame, rejected missing fields without shifting identities, strengthened exact image and mixed-phase association coverage, and captured the disabled Ready target again. Independent final disposition and full matrix are root-owned pending work. | Phase delta `+2`, discovery `31 -> 33`, cumulative delta `+27`; focused lane 11/11 and governance 1/1 passed, and every reversed-association mutation failed both strengthened methods. | `matched 7/7` current tracked execution paths; all earlier immutable packets/reviews and exact hash-bound sources preserved. |
| 2026-10-04 | Final completion | Accepted the newest independently reviewed framed-source packet, completed final code review, corrected current Story wording/table rendering and marked Story/Spec/sprint done. Pre-existing follow-ups are recorded; Production/other-gate/Story 27.4/A41 authority is unchanged. | Complete lane 33/33 in 497.470 seconds; exact current evidence governance 1/1 and independent framed checks 3/3 passed. Phase method delta `+0`, inventory33, cumulative delta `+27`. | `matched 7/7` tracked execution paths; eleven immutable local packets/reviews/source snapshots retained. No Git mutation. |

## 2026-10-04 DW-718 Authorized Capture Attempt

The superseding authorization in `spec-27-21-runtime-control-plane-identity-6.md` prepared only live `deployment/memories-access-telemetry` at `jpiquot@local` / `hexalith-memories`. `kubectl set env` set `AccessTelemetryLifecycle__Enabled=false`, `AccessTelemetryLifecycle__ComponentIsAlpha=false`, and `AccessTelemetryLifecycle__AllowAlphaComponent=false` before `kubectl scale --current-replicas=0 --replicas=1`; the 180-second rollout check exited 0. The approved lifecycle image digest was preserved. Pod `memories-access-telemetry-cb49f44d-7q5qs` / UID `44a5b318-51bd-4c84-9289-a864343cfd4e` is stable Running/Ready with both containers Ready and 0 restarts; a filtered in-container reread confirmed all three non-secret runtime settings are `false`. The clock remains zero-scaled. Exact preparation/readiness commands and results are recorded in the execution spec.

The exact command `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` exited 1 and retained [the real immutable blocker packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T091704026Z-c37b747735b14e19a30a867e1ac31c3b.json) (capture time `2026-10-04T09:17:02.8966635+00:00`, SHA-256 `d2c45271e58086e57f8f551ee04363961fd388f8103a5b158d729d8ba0da6d12`, mode `0444`, 1,528 bytes). The unchanged producer halted with `secret-shaped-output` during `lifecycle-pods`, before any producer exec or authenticated metadata/alpha observation. Its packet has empty observations, `producerStatus: blocked`, `gateStatus: not-evaluated`, `productionGatePassed: false`, and `productionLifecycleWrites: not-evaluated`. The local artifact is ignored by Git and was not overwritten.

Secret-safe in-memory diagnostics emitted only booleans and confirmed that all three live lifecycle exec probes equal the checked-in credential-placeholder templates and match the producer's credential-shaped predicate; metadata annotations do not match. This exposes a real producer false positive on the pod-list probe templates. No raw response, full environment, or credential was logged or saved. A focused packet check passed the target/status/empty-observation/hash-ledger/source-hash/immutability assertions; narrow governance verification follows in the execution spec. No producer, fixture, repository manifest, dependency, Server/clock workload, or infrastructure change was made.

Independent reviewer disposition: pending after implementation handoff; this blocked packet supplies no accepted C1.15 identity evidence. DW-718 remains `open`, Story 27.21 remains `in-progress`, and the checkpoint remains `pending` / `not complete`. The original awaiting-operator handoff, Production write restrictions, other gates, Story 27.4, and A41 are unchanged. The successful prepared lifecycle target remains one Ready replica with writes disabled; capture is halted without bypassing the blocker.

Current execution file reconciliation: `spec-27-21-runtime-control-plane-identity-6.md`, this story record, and the DW-718 note in `deferred-work.md`, plus the local immutable blocker packet. Producer/test delta `+0`; fixture verification is owned by the root workflow.

## 2026-10-04 DW-718 Successful Recapture after Projection Correction

The root workflow expanded the agent-owned execution tasks in `spec-27-21-runtime-control-plane-identity-6.md` only to correct the real Pod-spec false positive. Discovery and recheck now request metadata/status at kubectl's output boundary, excluding the top-level Pod spec/probe/environment payloads. Selected metadata annotations remain fully scanned, and secret-shaped values still block before provenance. A bounded typed-pair parser reconstructs the existing PodList shape and scans decoded selected fields before projection-only hashing; the unchanged secret predicate, complete Dapr metadata scan, all prior identity/readiness/drift checks, and immutable packets remain intact. Three new fixture methods cover top-level Pod spec/probe/environment payload exclusion before collection/hashing, selected-field literal/encoded secret rejection, and malformed pairs/types at both phases. The new placeholder regression first failed against the old collector, then the updated focused `-k pod_` lane passed 9/9 in 102.403 seconds. Full 30-method verification is running; acceptance is not inferred.

After repeating secret-safe readiness and runtime-option checks, the exact command `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` exited 0 and emitted [the real observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T093016130Z-c77f2729e2e249228379aac843de4b03.json) (capture time `2026-10-04T09:30:13.3369066+00:00`; SHA-256 `df2fd0177b63d4a7caf69e6ea8c21ace74eabf183545b0e9c8cc82dce81ac5ab`; mode `0444`; 4,429 bytes). The first immutable blocker remains preserved with its original hash. The observed packet has all required identity families and source/command hashes, `producerStatus: observed`, no blockers, `gateStatus: not-evaluated`, `productionGatePassed: false`, and `productionLifecycleWrites: not-evaluated`. It captures the original live pod/UID, Dapr `1.18.1` and daprd digest, lifecycle app ID, three connected Scheduler addresses, `AccessTelemetryLifecycleActor`, enabled feature `WorkflowsRemoteActivityReminder`, and false alpha pair. A focused check independently recomputed command hashes and the allowlisted metadata hash and verified the producer source hash, matching discovery/recheck identity hashes, gate restrictions, and both immutable packet hashes. Exact identities/commands/hashes and the root's successful pre-source Aspire baseline are recorded in the execution spec.

Independent reviewer disposition is still pending after implementation handoff; DW-718 stays open, Story 27.21 stays in-progress, and C1.15 stays pending/not complete until that disposition is recorded. No Git mutation, repository manifest or dependency change, Production write activation, other gate, Server/clock/infrastructure mutation, Story 27.4 advance, or A41 close-out occurred. The successful live lifecycle target remains one Ready replica with all three authorized options false. The original awaiting-operator handoff is unchanged.

Current execution paths: `tools/verify-access-telemetry-c1.ps1`, `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`, `spec-27-21-runtime-control-plane-identity-6.md`, this story, and the dated DW-718 notes in `deferred-work.md`; two local ignored immutable packets are supporting evidence. Phase test delta `+3` (`27 -> 30` methods); final verification and independent disposition follow separately.

### 2026-10-04 Recapture Implementation Verification

`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` exited 0; all 30 fixture methods passed in 306.537 seconds with output at `/tmp/c1-15-updated-projection-fixtures-20261004.log`. Comparable discovery is `27 -> 30`, phase delta `+3`, cumulative delta `+24` from the six-method creation baseline. This includes the unchanged metadata secret/JSON/authentication/time/output bounds, all initial and recheck typed-identity/readiness/drift branches, unavailable-target governance, and the three new projection regressions. The affected surface is lifecycle Pod observation output; exact context/namespace/selector and app-ID enforcement remain unchanged, with wrong-context, wrong-app/partial-identity, unsupported-profile, no-Server-fallback, and literal/encoded selected-secret fail-closed evidence passing in that lane. No domain tenant/case routing, actor ID, or storage selector changed.

PowerShell/Python syntax checks, the one-story slice guard, and `git diff --check` pass. `git status --short` reconciles exactly the five current execution paths listed above; the two ignored local packets are separate immutable evidence. Root cleanup stopped only its newly started standalone Memories AppHost with exit 0; the Kubernetes target and user-owned Tenants AppHost remain unaffected. Independent real-packet disposition and conditional DW-718 close-out remain pending after implementation handoff; capture completeness and passing repository fixtures supply no acceptance by themselves.

## 2026-10-04 Historical Initial Independent C1.15 Packet Disposition

The independent reviewer accepted the exact real observed packet at `2026-10-04T09:40:17.770713+00:00`, after read-only live verification and independent recomputation of all six command hashes and ten source hashes. This disposition closes DW-718 capture/review and completes only the Story 27.21 C1.15 runtime/control-plane identity capture outcome. Final implementation code review remains pending, so Story 27.21 and sprint status are `review`. All earlier unavailable-target, blocker, and pending-review notes are preserved as dated historical evidence; this disposition supersedes their current capture residual.

| Field | Recorded value |
| :---- | :------------- |
| Independent reviewer | `/root/review_c1_packet` |
| Packet disposition | `accepted` |
| Accepted scope | DW-718 capture/review closure and C1.15 runtime/control-plane identity capture only |
| Observed packet | [Observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T093016130Z-c77f2729e2e249228379aac843de4b03.json) |
| Observed packet SHA-256 | `df2fd0177b63d4a7caf69e6ea8c21ace74eabf183545b0e9c8cc82dce81ac5ab` |
| Independent review artifact | [Independent packet review](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-packet-review-20261004T094017772000Z-cc92883d00a0416fa4da1e90f3ff5149.json) |
| Independent review SHA-256 | `4a903a708758b2d92355af94c6f21ae1c884a74791e8be1169bd2b8798d23058` |
| C1.15 review state | `accepted` |
| C1.15 completion state | `complete` |
| Production acceptance | `not-evaluated` |
| productionGatePassed | `false` |
| Production write enablement authorized | `false` |
| Other C1 gates discharged | `none` |
| C1.25 security approval | `false` |
| Story 27.4 advanced | `false` |
| A41 closed | `false` |
| Human sign-off | `false` |

The review artifact is 18,264 bytes and mode `0444`; the observed packet is 4,429 bytes and mode `0444`; the original blocker remains 1,528 bytes/mode `0444` with SHA-256 `d2c45271e58086e57f8f551ee04363961fd388f8103a5b158d729d8ba0da6d12`. None was overwritten. Producer packet fields remain `gateStatus: not-evaluated`, `productionGatePassed: false`, and `productionLifecycleWrites: not-evaluated`; the separate tracked disposition records scoped identity acceptance. Production writes remain disabled, remaining twenty-four C1 gates remain held/unowned, Story 27.4 has not advanced, and A41 remains open. The original `spec-27-21-runtime-control-plane-identity.md` handoff is preserved unchanged as historical evidence.

The independent reviewer documented a low, nonblocking pre-existing source-label limitation: six stdout/stderr hashes carry generic `kubectl:` labels. The hash-bound collector's deterministic sequence and independent recomputation recovered every source in the immutable review artifact. This acceptance grants no C1.25 security approval, human sign-off, runtime/component support qualification, or broader Production profile acceptance.

Current File List reconciliation: exactly seven tracked execution paths changed — `tools/verify-access-telemetry-c1.ps1`, `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`, this story, `spec-27-21-runtime-control-plane-identity-6.md`, `deferred-work.md`, `sprint-status.yaml`, and `epic-27-context.md`. The three ignored immutable artifacts are local supporting evidence; CI verifies their exact tracked disposition/path/hash references and synthetic neutral producer behavior without requiring ignored files in a fresh checkout.

### Accepted-Evidence Reconciliation Verification

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` — exit 0; the one affected governance method passed in 2.271 seconds. It binds the exact tracked story/spec disposition tables and C1.15 Slice Proof to the independently reviewed artifact paths/hashes/reviewer and accepted scope; checks DW-718 done, coherent temporary story/sprint/spec review states, preserved historical halt/handoff, disabled Production and unchanged other-gate/A41 constraints; and invokes the synthetic producer to verify neutral packet fields. It reads no ignored local packet/review file, so fresh CI checkouts remain supported. This replaces one stale method without adding a method (phase delta `+0`, inventory remains 30).
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` — exit 0; exactly one story checked.
- `git diff --check` — exit 0 with no whitespace diagnostics.
- Current seven-path File List/Change Log reconciliation matches `git status --short`. Sprint's comment and actual `last_updated` scalar are both `2026-10-04`; its already-edited YAML is LF per `.gitattributes`. Story/sprint use supported `review`, while Spec6 uses `in-review`. Final code review may promote them coherently to done; this interim verification claims no completed implementation review.

No producer source, live cluster, immutable artifact, original handoff, other deferred-work status, Story 27.4/A41 authority, dependency, or Git mutation occurred during this reconciliation. The earlier complete 30/30 producer run remains the applicable source verification; only the affected governance lane was rerun.

## 2026-10-04 Review Loop 1 Corrected Projection and Recapture

B1/B2 reimplementation pairs metadata at index i with status at index i + podCount, matching the real field-major kubectl union. The fake now emits all metadata followed by all statuses. The collector differs from the preserved implementation only by that association and its explanatory comment: all bounded parsing, duplicate/undecodable-name rejection, raw/decoded secret scans before hashing, raw identity/readiness/drift guards, metadata-only collection and immutable packet semantics remain intact. AST comparison confirmed all 30 preserved test method bodies, including accepted-evidence governance, are identical; the new `test_field_major_multi_pod_projection_preserves_identity_and_phase_provenance` adds one method (`30 -> 31`, phase delta `+1`, cumulative story delta `+25` from six).

The new method exercises two distinct pod names/UIDs with matching runtime metadata, safe distinct metadata/status diagnostics, and reversed recheck order. It independently derives field-major discovery and recheck response bytes and requires exactly one correctly hashed source entry for each phase; the distinct phase hashes prevent reuse of discovery provenance for recheck. Three isolated temporary-source mutations (removing both projection hashes, duplicating discovery, and binding recheck to the discovery response) each failed that assertion. No tracked source was modified by mutation verification. B8 changes only the two dated sprint comments from `Current hardening` to `Historical hardening`.

Verification:

- Red: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k field_major_multi_pod -v` failed 1/1 in 1.727 seconds against the preserved alternating parser after correcting the fake; the same command passed 1/1 in 2.077 seconds after the parser correction.
- A secret-free temporary kubeconfig containing two distinct contexts was queried with `kubectl --kubeconfig <temporary-synthetic-config> config view -o "jsonpath-as-json={.contexts[*]['name','context']}"`; exit 0 and exact independent comparison confirmed names first, then context objects in corresponding order. This used no cluster query or credentials.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k pod_ -k two_pods -k post_capture -v` — exit 0; 12/12 passed in 168.886 seconds; full output `/tmp/c1-15-review1-focused-fixtures-20261004.log`. This includes the new two-pod/provenance regression, all retained two-pod identity drift and initial/recheck identity/readiness cases, malformed projection and selected-field secret rejection at both phases, top-level Pod spec/probe/environment payload exclusion, wrong-context denial and no-Server-fallback.
- PowerShell parser and Python AST syntax checks passed. Collector/spec CRLF and Python/sprint LF are preserved. `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` exited 0, one story checked. `git diff --check` exited 0.
- Before recapture, the previously recorded filtered readiness/Deployment and three-value in-container commands were repeated with exit 0. The same pod/UID remained Running/Ready with lifecycle/daprd Ready, 0 restarts, unchanged approved lifecycle/daprd image digests, desired/Ready lifecycle replicas 1/1 and clock replicas 0. Deployment and running `Enabled`, `ComponentIsAlpha` and `AllowAlphaComponent` were all literal `false`. No live mutation was necessary.
- `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` — exit 0; emitted [the new immutable real observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T100311363Z-ee01d2344f2b45d6a66b5dce519d0666.json). Capture time `2026-10-04T10:03:08.5257086+00:00`; SHA-256 `c0bcbb984451fbf1d14cd165016d46dead90cb7dc19341897f38dd8ffa8082ed`; producer SHA-256 `030152bd368ccf1fd8d4e577b33cddef8fd8659b2ce7b3a347f9c9638eaac8d7`; mode `0444`; 4,429 bytes.
- Focused packet integrity verification passed the exact approved target/profile/selector, every required identity family, observed status/empty blockers, six command hashes and ten source entries, exact-once discovery/recheck projection sources, producer-source equality and immutable mode. Both live projection hashes remain `8d30b68da597e9d719f64cb47ec8d9dab9fbc84647302caec9551fa612bab1e5` on this unchanged single-pod target. All three previous artifact hashes/modes/sizes are unchanged; the directory now contains four immutable artifacts. Packet fields remain `gateStatus: not-evaluated`, `productionGatePassed: false` and `productionLifecycleWrites: not-evaluated`.
- After returning Spec6 to `in-review` with existing Story/sprint `review` states, `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` passed 1/1 in 2.037 seconds. It continues binding the historical accepted packet/disposition while the new packet's independent review is pending.

Root owns final full 31-method verification, the new independent packet disposition and reconciliation of newest accepted paths/hashes. Existing accepted references remain historical-valid; this new capture supplies no inferred acceptance. Source/tests are stable for that verification/review. Current tracked execution remains seven paths, all already listed in the story; the fourth ignored local immutable packet is supporting evidence. The affected surface is lifecycle Pod discovery/recheck output; context/namespace/selector/app-ID enforcement and fail-closed behavior are preserved, with the focused denial cases named above. No domain tenant/case routing, actor IDs or storage selectors changed. No Git, repository manifest, dependency, Production write, Server/clock/infrastructure, other-gate, Story 27.4 or A41 change occurred during reimplementation/recapture. Root-owned deferred follow-ups and all prior evidence are preserved.

## 2026-10-04 Historical Field-Major Independent C1.15 Packet Disposition

Independent reviewer `/root/review_c1_packet` accepted the final corrected collector's real packet after fresh read-only verification of all six command hashes, ten source hashes, stable live identities/readiness, and disabled settings. This supersedes only the current evidence references; every earlier packet and review remains immutable historical evidence. C1.15 is accepted/complete for runtime/control-plane identity capture and DW-718 is done. Final implementation review is still pending.

| Field | Recorded value |
| :---- | :------------- |
| Independent reviewer | `/root/review_c1_packet` |
| Packet disposition | `accepted` |
| Accepted scope | DW-718 capture/review closure and C1.15 runtime/control-plane identity capture only |
| Observed packet | [Observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T100311363Z-ee01d2344f2b45d6a66b5dce519d0666.json) |
| Observed packet SHA-256 | `c0bcbb984451fbf1d14cd165016d46dead90cb7dc19341897f38dd8ffa8082ed` |
| Independent review artifact | [Independent packet review](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-final-packet-review-20261004T100712521349Z-06c438ae2dad4b7685ff270513adfb78.json) |
| Independent review SHA-256 | `8295a00b86ec721d6ec573fc2bdbc9c5940f1b772dfef621d5c907cb2e80ed8c` |
| C1.15 review state | `accepted` |
| C1.15 completion state | `complete` |
| Production acceptance | `not-evaluated` |
| productionGatePassed | `false` |
| Production write enablement authorized | `false` |
| Other C1 gates discharged | `none` |
| C1.25 security approval | `false` |
| Story 27.4 advanced | `false` |
| A41 closed | `false` |
| Human sign-off | `false` |

The final review is 20,021 bytes, mode `0444`; its packet is 4,429 bytes, mode `0444`, bound to collector SHA-256 `030152bd368ccf1fd8d4e577b33cddef8fd8659b2ce7b3a347f9c9638eaac8d7`. All five immutable artifacts are retained locally under ignored `artifacts/`; Deployment Adapter Developer owns this evidence pending the deferred durable archive/retention follow-up. Repository CI verifies tracked governance and synthetic producer behavior; actual evidence integrity was checked separately by the independent live review. No Production write/other-gate/C1.25/human approval, Story 27.4 advance or A41 closure is granted.

### Final Corrected-Source Verification

`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed all 31 methods in 287.955 seconds, exit 0; retained output `/tmp/c1-15-final-field-major-fixtures-20261004.log`. Collector and fixture source were stable throughout. Comparable inventory is `30 -> 31`, review correction delta `+1`, cumulative story delta `+25` from the six-method creation baseline. Only evidence constants changed afterwards to bind this newest independently accepted packet; its focused governance check follows separately.

Matrix audit: eligible target is covered by the complete fixture and both real observed packets; ineligible target by no-running, readiness/termination, wrong-context and partial/alpha fixtures; malformed/secret/drift observations by selected-field projection/decoded metadata and all post-capture branches. The no-accepted-disposition condition was checked before acceptance by the historical unavailable-target/open-DW fixture in the earlier 30/30 run; immutable neutral packet assertions continue proving that capture grants no acceptance. The current accepted-evidence fixture checks the complementary accepted disposition, exact paths/hashes/reviewer and retained Production/A41/other-gate restrictions. No matrix expectation was changed.

Focused scope/fail-closed evidence on the changed Pod discovery/recheck surface includes `test_wrong_context_blocks_before_pod_query`, `test_no_running_lifecycle_pod_blocks_without_server_fallback`, `test_partial_or_wrong_identity_observation_blocks_fail_closed`, `test_secrets_in_selected_pod_metadata_and_status_still_block_without_provenance`, and `test_field_major_multi_pod_projection_preserves_identity_and_phase_provenance`; all ran in that passing directory-wide command. Context/namespace/selector/app-ID, domain tenant/case routing, actor IDs and storage selectors remain unchanged.

## 2026-10-04 Capture Client and Source Retention

`kubectl version --client -o json` exited 0 and reported client `v1.36.1`, git commit `756939600b9a7180fc2df6550a4585b638875e67`, build date `2026-05-12T09:54:35Z`, Go `go1.26.2`, platform `linux/amd64`, and Kustomize `v5.8.1`. Collection framing was directly checked against this installed client; this observation makes no claim about other client versions or another gate.

Exact hash-bound collector sources for the initial blocker and both historical observed captures are preserved alongside the immutable local packets/reviews, mode `0444`. The open follow-ups `27.21-C1.15-EVIDENCE-RETENTION`, `27.21-C1.15-SOURCE-LABELS`, and `27.21-C1.15-RAW-IDENTITY-TYPES` identify the owner and completion/reopen criteria for archive retention, pre-existing source labels, and raw-type coercions. They do not alter accepted historical packet dispositions or authorize archive publication or Git changes.

## 2026-10-04 Review Iteration2 Framed Projection and Recapture

Discovery and recheck now request `jsonpath-as-json={range .items[*]}{['metadata','status']}{end}`. The source-local Add-Type helper encodes the already bounded response once, reads strict JSON values with Utf8JsonReader at MaxDepth=30, clones each JsonDocument root and disposes its document. The PowerShell parser retains each frame's original JSON for the unchanged decoded-name preflight and ConvertFrom-Json -NoEnumerate. Every selected frame must contain exactly two object values; identityless metadata and metadata in the status slot fail closed before projection provenance or exec. Empty sequence retains the existing no-running/membership blockers; empty, omitted-field, malformed and trailing non-JSON frames are rejected. Existing raw identity/readiness/drift checks, secret predicate, full decoded selected-field scans, output/time/depth bounds and neutral immutable packet semantics remain intact. Valid Pending siblings retain their own association and are never selected as Running by another Pod's status. Malformed Running name/UID blocker codes are preserved.

The fake emits each selected Pod as its own array followed by a newline, including empty/one-field arrays for omitted fields; zero selected Pods emit empty sequence. The renamed and strengthened `test_framed_multi_pod_projection_preserves_identity_and_phase_provenance` uses distinct valid image-ID strings with one common digest, asserts each exact Pod/image association, reverses recheck ordering and independently derives distinct discovery/recheck response hashes with exact-once source entries. New mixed Running/Pending and omitted-field methods cover exact Running name/UID and exec identity, reordered recheck, and incomplete selected frames before provenance. Inventory is `31 -> 33`, phase delta `+2`, cumulative story delta `+27` from six. AST comparison confirms the other 29 prior method bodies, including accepted-evidence governance, are unchanged; only the malformed-frame matrix and renamed pairing method were rederived.

Verification:

- Secret-free synthetic kubeconfig queries with `jsonpath-as-json={range .contexts[*]}{['name','context']}{end}` and `jsonpath-as-json={range .contexts[*].context}{['namespace','cluster']}{end}` exited 0. Independent strict JSON-sequence comparison confirmed two separate pair arrays and, when one field was omitted, a separate one-field array. No cluster, credentials or raw Pod payload was used.
- A temporary preserved collector with only the range query changed still failed both strengthened pairing tests in 4.218 seconds; independent blocker inspection confirmed `malformed-pod-list-json` before exec. The corrected collector passed both in 6.452 seconds. Initial-only, recheck-only and both-phase reversed-association mutations in isolated temporary sources each failed both strengthened methods (two assertion failures, no errors); tracked source remained unchanged.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k framed_ -k pod_identity_projection -k selected_pod -k pod_probe -k initial_pod_identity -k no_running -k wrong_context -k two_pods -k post_capture -v` — exit 0; 11/11 passed in 309.958 seconds. Complete output: `/tmp/c1-15-review2-framed-focused-fixtures-20261004.log`. This includes strict malformed/trailing/empty/omitted-frame rejection, selected-field literal/encoded secrets, top-level Pod spec/probe/environment payload exclusion, original malformed Running identities, initial/recheck drift, wrong-context denial and no-Server fallback.
- PowerShell parser, Python AST and CRLF/LF checks passed. `python3 tools/check-story-slice-scope.py --require-record --story-key 27-21-runtime-and-control-plane-identity` exited 0 with one story checked; `git diff --check` exited 0.
- Before recapture, the exact filtered readiness/replica and three-value runtime commands recorded above were repeated with exit 0. A filtered lifecycle Deployment image/three-setting query also exited 0. The same approved Pod/UID remained Running/Ready with lifecycle/daprd Ready, zero restarts and unchanged image digests; lifecycle desired/Ready replicas were 1/1 and clock replicas 0. All three Deployment and running settings were literal `false`. No live mutation was necessary.
- `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.15 -ProfileId PG-ONPREM-1 -EvidenceDirectory ./artifacts/access-telemetry-c1/C1.15` — exit 0; emitted [the new immutable framed-source observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T104156676Z-af39ddb5939044f38e438e6e584c3268.json). Capture time `2026-10-04T10:41:52.1259654+00:00`; packet SHA-256 `17d7f350c3193ce6663364b0b4e6ef52d8f319f4ca4c0a25e9886a006ff0ed87`; collector SHA-256 `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab`; mode `0444`; 4,429 bytes.
- Focused packet verification passed the approved target/profile/selector, every required identity family, observed/empty-blocker state, independently recomputed six command hashes, ten source entries, exact-once discovery/recheck projection sources, producer-source equality, immutable mode and neutral gate/write fields. Both unchanged single-Pod projection hashes are `8d30b68da597e9d719f64cb47ec8d9dab9fbc84647302caec9551fa612bab1e5`. Every pre-capture historical packet/review and hash-bound source snapshot retains its recorded hash/mode/size. Source/tests were stable during focused verification and live capture.

Spec6 is now `in-review` with existing Story/sprint `review` states. The previous accepted disposition remains historical-valid while independent acceptance of this newest source-bound packet is pending; no current accepted path/hash table was reconciled by this implementation agent. Root owns the full 33-method matrix, newest independent disposition with extra read-only disabled-setting query provenance, source retention and final record reconciliation. The test execution task's directory-wide verification checkbox remains for that root run. This new capture supplies no inferred acceptance.

The changed surface is lifecycle Pod discovery/recheck framing. Focused denial/fail-closed evidence includes `test_wrong_context_blocks_before_pod_query`, `test_no_running_lifecycle_pod_blocks_without_server_fallback`, `test_secrets_in_selected_pod_metadata_and_status_still_block_without_provenance`, `test_framed_projection_preserves_omitted_fields_as_malformed_selected_pods` and `test_framed_running_and_pending_pods_preserve_running_identity_after_reordering` in the passing command above. Context/namespace/selector/app-ID enforcement is preserved; no domain tenant/case routing, actor ID or storage selector changed. There was no Git mutation, repository manifest/dependency change, Production write activation, Server/clock/infrastructure mutation, other-gate discharge, Story 27.4 advance or A41 closure. All prior evidence, the original handoff and root-owned follow-ups are preserved.

After the Spec6 status transition, `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` passed 1/1 in 2.783 seconds, exit 0. This preserves the historical accepted disposition while the new packet awaits independent review. The final slice-scope command checked one story, exit 0, and `git diff --check` exited 0; tracked execution remains the same seven paths already in the story File List.

## 2026-10-04 Independent C1.15 Packet Disposition

Independent reviewer `/root/review_c1_packet` accepted the newest framed collector packet at `2026-10-04T10:48:39.835901+00:00` after fresh read-only verification. All six command and ten source hashes, exact current/source-snapshot bytes, live identity/readiness, and disabled settings match. C1.15 is accepted/complete only for runtime/control-plane identity capture and DW-718 remains done. Final full-regression and implementation review completion are recorded separately; this disposition grants no Production or other-gate approval. Every earlier packet, review and source snapshot remains immutable historical evidence.

| Field | Recorded value |
| :---- | :------------- |
| Independent reviewer | `/root/review_c1_packet` |
| Packet disposition | `accepted` |
| Accepted scope | DW-718 capture/review closure and C1.15 runtime/control-plane identity capture only |
| Observed packet | [Observed packet](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-runtime-control-plane-identity-20261004T104156676Z-af39ddb5939044f38e438e6e584c3268.json) |
| Observed packet SHA-256 | `17d7f350c3193ce6663364b0b4e6ef52d8f319f4ca4c0a25e9886a006ff0ed87` |
| Independent review artifact | [Independent packet review](../../../../../artifacts/access-telemetry-c1/C1.15/c1.15-independent-framed-packet-review-20261004T104839838701Z-1b6be26b1d604a50bc53eefcc2203278.json) |
| Independent review SHA-256 | `8a70077297e68962f12da991d76c37a58a2faa86697ea0e2212f590941e62c73` |
| C1.15 review state | `accepted` |
| C1.15 completion state | `complete` |
| Production acceptance | `not-evaluated` |
| productionGatePassed | `false` |
| Production write enablement authorized | `false` |
| Other C1 gates discharged | `none` |
| C1.25 security approval | `false` |
| Story 27.4 advanced | `false` |
| A41 closed | `false` |
| Human sign-off | `false` |

The new independent review is 32,097 bytes, mode `0444`; its observed packet is 4,429 bytes, mode `0444`, bound to collector SHA-256 `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab`. It includes exact safe argument arrays and consistently normalized argument/output/command hashes for all five extra readiness/runtime/Deployment/clock/Server ConfigMap queries, resolving F10. Root independently recomputed those hashes and checked the ten preserved historical artifact/source hashes, modes and sizes. All eleven local immutable files are retained under ignored `artifacts/`; external archive retention remains the named open follow-up.

### Final Framed-Source Verification

`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed all 33 methods in 497.470 seconds, exit 0; complete output `/tmp/c1-15-final-framed-fixtures-20261004.log`. Collector SHA-256 `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab` and fixture SHA-256 `bac6cf9f200e2a930907fb02d30dbc97d1514b69c47a83c2701916b805e32618` remained unchanged throughout that run. Comparable inventory is `31 -> 33`, iteration2 delta `+2`, cumulative story delta `+27` from the six-method creation baseline. Afterwards only the four fixture evidence constants changed to bind the newest independently accepted packet/review; the affected governance check follows separately.

Matrix audit: the complete fixture and newest independently reviewed real packet cover eligible capture; no-running, readiness/termination, context and missing-alpha methods cover ineligible targets; all malformed/secret/drift methods ran and passed, including omitted per-Pod frames, exact multi-Pod images, mixed Running/Pending identity and reordered recheck. Neutral packet assertions prove capture alone grants no acceptance; the historical pre-review open-DW fixture ran before independent acceptance, and the current accepted-evidence method verifies its complementary exact disposition, paths/hashes/reviewer and retained Production/other-gate/A41 constraints. No matrix expectation changed. Focused denial evidence on the changed framing surface includes `test_wrong_context_blocks_before_pod_query`, `test_no_running_lifecycle_pod_blocks_without_server_fallback`, `test_secrets_in_selected_pod_metadata_and_status_still_block_without_provenance`, `test_framed_projection_preserves_omitted_fields_as_malformed_selected_pods`, and `test_framed_running_and_pending_pods_preserve_running_identity_after_reordering`; every method ran in the passing full command. Domain tenant/case routing, actor IDs and storage selectors are unchanged.

## 2026-10-04 Final Implementation Completion

All execution tasks and frozen matrix rows are satisfied. The newest source-bound packet and independent disposition are accepted for C1.15 runtime/control-plane identity capture only; DW-718 is done. Full 33-method verification passed in 497.470 seconds; after the four current evidence constants changed, root's affected governance check passed 1/1 in 3.155 seconds and the independent blind reviewer reran it successfully in 3.504 seconds. The final verification-gap reviewer found no gaps and separately passed all three framed methods in 28.948 seconds. Every final finding is classified in the triage log; the implementation agent applied the retained Story wording/table patches and its affected governance check, slice scope, whitespace and CRLF checks passed.

The retained review patches changed only Story documentation; collector SHA-256 remains `00e68b0f6b5d9782941b2942eede60af54cac9db8101d19e740e1b89abf138ab`, exactly matching the immutable packet, independent review and retained source snapshot. The final status transition uses coherent Spec/Story/sprint `done`; the rendered target-review synchronization leaves an already later `done` story unchanged. The final post-transition affected check is recorded below. The current seven tracked execution paths match the Story File List; all eleven immutable local evidence/source files remain hash/mode bound.

Seven concrete pre-existing follow-ups remain open: external archive retention, generic source labels, Pod raw types, complete selected-Pod schema, Dapr scalar types, container-instance drift and future source-projection retention. Existing unrelated debt, DW-645, the remaining twenty-four C1 gates, C1.25 approval, Story 27.4, A41 and human sign-off are unchanged. Production lifecycle writes remain disabled; the authorized live target remains one Ready replica, with clock zero. The original operator handoff remains unchanged historical evidence. No local commit was created because the frozen authorized scope excludes Git mutations; no staging, push or dependency/manifest/infrastructure change was performed.

Final post-transition validation: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -k accepted_c1_15 -v` passed 1/1 in 3.070 seconds, exit 0, with coherent Story/Spec/sprint done states and newest exact accepted references. Slice scope passed (one story), `git diff --check` passed, and final integrity verified all eleven immutable local artifact/source files, unchanged collector bytes, original handoff hash, CRLF/LF conventions and exactly seven unstaged tracked paths. The full 33-method producer result remains applicable: collector and fixture assertion logic remained unchanged after that run; evidence constants and records were separately verified by the affected governance check.
