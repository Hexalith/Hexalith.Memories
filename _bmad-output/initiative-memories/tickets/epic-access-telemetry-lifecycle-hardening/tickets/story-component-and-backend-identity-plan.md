---
type: "chore"
ticket: 22
title: "Component and Backend Identity"
status: "done"
baseline_revision: "8b9d87aba37a268e7490f63fb26ef7251c7b3de6"
v6_key: "27-22-component-and-backend-identity"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-2.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-3.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity.md"]
---

# Component and Backend Identity

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Preparation and isolated SQL verification are complete; C1.16 live capture, independent linkage and acceptance remain pending.

**Approach:** Apply the approved three-file capability correction, rerun affected regressions and isolated V3 against its new helper hash, then bind fresh authority and capture read-only live evidence. Require independent review and archive receipts before checkpoint reconciliation.

## Boundaries & Constraints

**Always:** Require exact PG-ONPREM-2, actual PostgreSQL 18.6 / 180006, scoped authority, protected endpoint/trust/configuration and runtime access, exclusive-window evidence, external archive and named reviewer before contact. Preserve historical evidence and neutral packets. Uncertain prerequisites stop execution.

**Never:** Inherit PG1 authority; export secrets/tenant records; enable Production writes; acquire a Lease; change repository collectors outside the approved three-file patch, profile/dependencies or Git; grant other-gate, Production, Story 27.4 or A41 credit.

## Decision

2026-10-06: After being told preparation was required, the user instructed "do it yourself". This authorizes bounded preparation of the configured target: retain its PVC, upgrade only PostgreSQL18.4 to the approved18.6 image, restart the disabled lifecycle workload and temporarily isolate ingress for capture, restoring controls afterward. Root selects the protected target binding, external archive and independent reviewer described in the execution guide. No additional approval is required for these steps.

2026-10-06 subsequent approval: The user answered "I approve" to the concrete three-file patch and finish-verification scope. Apply exactly the reviewed patch SHA-256 `9085be3a099cbb6bea0ff441701ed9ebe9e6c1c44bd95f1e649e334481787d84`; retain historical PG1 capability behavior and require the exact PG2 five-capability runtime set. This explicitly renegotiates only the collector prohibition for the three allowed source/fixture paths. Rerun the affected no-skip suites and real V3 lane; root must independently review new V3 source/receipt hashes before any live call. Then use fresh protected authority, source binding and exclusive window, independently accept live evidence, and finish the full build review. No further approval is needed within these bounds.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| :--- | :--- | :--- | :--- |
| Eligible | Complete approved prerequisites | Immutable identity packet and provisional linkage packet | Independent acceptance required |
| Unavailable | Missing authority, eligibility, protected access or attribution | No contact/capture | Record owner and reopen trigger |
| Denied | Malformed, secret-bearing, drifting or failed observations | Nonzero producer result; no positive partial observations | Retain immutable blocker |
| Unaccepted | Missing review, proof or archive receipt | Story in-progress; checkpoint pending | Never infer acceptance |

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1.ps1` — unchanged C1.16/PG2 identity producer.
- `tools/verify-access-telemetry-c1-linkage.ps1:614` — scope validation; B6 is external. Line 738 emits reviewed SQL.
- `docs/operations/access-telemetry-adapter-production.md:64` — commands, scope and reviewer procedure.
- `/tmp/story-27-22-live-state.json` and `/tmp/story-27-22-kubectl.py` — actual protected binding, archive paths and bounded command receipts. The context guide defines exact preparation, exclusive-window proof and rollback.

## Tasks & Acceptance

- [x] `tools/access-telemetry-c1-component-backend.ps1`, `tests/tooling/access_telemetry_c1/gate_c1_16_test.py`, `tests/tooling/access_telemetry_c1/linkage_test.py` — apply exactly the approved retained patch in the proposal directory; verify baseline bytes before replacing and preserve CRLF/LF conventions.
- [x] Affected C1 fixture modules — run both full identity and linkage modules without skips, retaining exact commands, runner counts/log hashes and comparable whole-suite discovery.
- [x] Isolated V3 — run the full 19-method SQL contract lane; retain actual receipt/source/query/raw-log hashes and cleanup. Send root the handoff and wait for root's independent V3 review and fresh target/source binding before any live operation.

- [x] `deploy/kubernetes/base/access-telemetry-postgresql.yaml` (read only) / live target — execute the guide's bounded upgrade, fresh disabled lifecycle and temporary isolation; preserve storage and restore controls.
- [x] `tools/verify-access-telemetry-c1.ps1` and `tools/verify-access-telemetry-c1-linkage.ps1` (unchanged) — validate prerequisites before calls; run documented C1.16/PG2 commands with approved inputs; retain hashes and immutable packets.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md` — append independent packet/linkage disposition, exact commands and archive receipts; retain pending state if proof fails.
- [x] `_bmad-output/initiative-memories/deferred-work.md` — append only the actual B6/live disposition with owner, consequence and reopen trigger for residuals.
- [x] `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` — synchronize only Story 27.22 after its acceptance and completion gates pass.

**Acceptance Criteria:**
- Given actual immutable captures, when reviewed, then only attributable independently accepted C1.16 evidence can complete its checkpoint; producer fields remain unevaluated.
- Given incomplete proof/retention, when reconciled, then story/checkpoint remain in-progress/pending.

## Dev Notes

### Historical Context Classification

| Influence | Classification | Permitted use |
| :--- | :--- | :--- |
| Completed 27.22 specs | current-narrow-pattern | Unchanged collectors and reviewed V3 evidence only. |
| Story 27.21 | historical-reference-only | Preserve PG1 evidence; inherit no live authority. |
| Broad 27.3/27.4 | anti-template | Provenance only; no bundled qualification scope. |

### Slice Proof

One C1.16 outcome, owned by Deployment Adapter Developer.

### Epic AC Verification

Verified 2026-10-06 against the frontmatter baseline.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| "Only V3's isolated emitted-SQL prerequisite is closed." | Behavioral | Read runbook lines 239–253 and retained V3 receipt; recompute receipt/source hashes. | Passing reviewed receipt and all four source bytes match. | confirmed |
| "Story 27.22 remains in-progress and its C1.16 checkpoint remains pending / not complete." | Existence | Read runbook lines 249–253 and sprint key `27-22-component-and-backend-identity`. | Story, checkpoint and sprint agree. | confirmed |

## Implementation Notes

2026-10-06 approved continuation: The immutable approval addendum in context supersedes only the execution guide's former source-change prohibition, former archive binding, old Component maxConns64 and old PostgreSQL18.4 preflight. Target is already prepared at18.6/180006 and maxConns40. Preserve all earlier failed packets. The current credential clone is removed; root supplies a fresh binding after offline verification. Implementation agent owns the exact three-file patch and sequential test execution, then reports V3 for root review. Parent owns fresh binding and named reviewer coordination; root remains silent on selected-pod calls while the implementation agent operates the live window. External `/tmp/story-27-22-window-2.py`, `/tmp/story_27_22_live_ops.py`, `/tmp/story-27-22-kubectl.py` and retained safe operator sources provide the retry procedure; inspect them before use, allocate new immutable output directories, and bind actual corrected sources. The proposal's v2 retained files are the exact reviewed replacement bytes; private diagnostics are not post-application verification.

2026-10-06: User approved this conditional plan ("I approve"). Scope receipt and `/approved-evidence` are absent locally; operator inputs remain unresolved. No implementation phase ran.

2026-10-06: Subsequent "do it yourself" explicitly resolves operator preparation ownership. Root retained authority and endpoint/trust binding outside Git; preflight observed180004, the approved lifecycle image, disabled writes, clock0 and the retained400Gi PVC. Preparation/capture now proceeds under the amended decision.

2026-10-06 implementation: Read the full spec, phase ledger and execution guide before target operations. Root allocated the named independent reviewer and committed to no selected-pod calls during both exclusive windows. The protected authority bound the actual API endpoint/CA and kubeconfig. The final external operator wrapper checks its hash, exact `0400`, administrator ownership and regular non-symlink status before and after each bounded call; exact wrapper/source snapshots and command receipts are retained outside Git. Repository collectors, profile inputs, dependencies, historical packets and Git remain unchanged.

Bounded preparation upgraded only the running PostgreSQL container from the approved 18.4 image to the approved 18.6 image and mutable PG2 labels/annotations. Actual server identity became `18.6 / 180006 / peer:postgres` on the read-only local socket. The original retained 400-GiB PVC UID `31258a19-5814-48c5-8209-1d92f2e6f8ed`, bound volume and class are unchanged. Safe rollback receipt SHA-256 `8ba64ee850641fbcd84cd8123cf04d792ea8d6de198222b63cf65761998d8447`; preparation receipt SHA-256 `d88b91b07495d0a87b1fe2d100bfc437904cd8356dbd502ecdb451282160fd48`.

Attempt 1 retained the nonzero immutable identity packet `identity/c1.16-component-backend-identity-20261006T122321920Z-8109b478041e4b33abc8a36bb464a6e5.json`, SHA-256 `810761b3c2e4cb5dbf13f442425e2286f129893eb9b5990f08e47edef5c80cae`, with `component-settings-mismatch` and no positive partial observations. Its actual safe Component projection showed only `maxConns: 64` differing from approved `40`. Private actor-metadata selection then refused omitted zero-count fields without exporting the body. The first finally assertion incorrectly expected Kubernetes to retain `ingress: []`; Kubernetes omitted that field. Recovery verified the exact actual deny spec and UID before adding back the original ingress. The original policy was restored without overwriting external edits; post receipt SHA-256 `b18032bef3b19520dce2a812544b720f52679bba40ea5401bbbf064d08bc1de2`.

Root retained `preparation-addendum-1.json`, SHA-256 `fa80857127b5fa946e5fc16fd926cc70720535fcaaeac0f38ee86f00b3dee8e1`, as an interpretation of the existing "do it yourself" target-preparation delegation, without claiming new human approval. While lifecycle was disabled at zero replicas, a UID/resourceVersion/current-entry JSON patch aligned only live `maxConns` from `64` to `40`; every other selected Component setting, scope and secret reference remained identical. Alignment receipt SHA-256 `356d1ca6c124f13d9577235274a5b6086669f3ee630ec6ff7fc7cb030618fc38`. No repository source/profile or secret value changed.

External operator retry plumbing was corrected against pinned Dapr 1.18.1 HTTP/protobuf source: omitted actor arrays and zero counts use `omitempty`; count-only parsing still requires exact app/runtime identity, RUNNING/hostReady and matching alias/runtime counts. Five bounded offline parser checks passed; receipt SHA-256 `d9bcd9525daee8b98609f3c081882e1408c08f338fc7a1d370ccbf0e8cec1a54`. The precise first failed parse cannot be replayed from its deliberately retained response hash alone. Retry policy matching used the selected pod's actual full label map before/after, and rollback normalized omitted empty ingress. Both attempts used fresh disabled lifecycle/Dapr incarnations, one sequential operator stream, uniquely owned credential-free ingress probes, immutable prospective scope receipts and a safety deadline sixty seconds before the earliest cleanup timer. Sampling alone never established continuous absence or accepted attribution.

Attempt 2 retained `attempt-2/identity/c1.16-component-backend-identity-20261006T122914158Z-00c8a7085b8740d1a745381f3b11e385.json`, SHA-256 `d8676e4dcff24b799bfcbe44c09b410c3d0e83175a48e2649ba74f4ebf12783c`, after the unchanged identity command exited `1` with `metadata-component-capabilities-mismatch`. Authenticated Dapr metadata advertised `ETAG`, `TRANSACTIONAL`, `TTL`, `KEYS_LIKE`, and `ACTOR`; the unchanged helper requires exactly the first four. Both canonical collectors share that helper. Linkage/session/challenge/reminder capture was not invoked, and no positive partial observations were emitted. Attempt-2 post receipt SHA-256 `52decca9603f131658f24cab2a19f0b4a72366b4a3f88d3b27f31fbeec7123ea` verifies original policy restoration and owned probe deletion.

The exact two producer commands are retained in `identity-invocation.json` and `attempt-2/identity-invocation.json`: `pwsh -NoLogo -NoProfile ./tools/verify-access-telemetry-c1.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -EvidenceDirectory <archive>/identity` and the same command with `<archive>/attempt-2/identity`. Here `<archive>` is the authority-bound external directory `/home/administrator/evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777`; placeholders are explanatory only, and the immutable invocation records hold actual full paths.

Final actual controls receipt `final-operator-controls.json`, SHA-256 `d4557f761085e502ea8c5e256f53e35a2dc63d11db6c4990ac87379d6cff92c4`, verifies PostgreSQL one Ready replica on the approved 18.6 image, unchanged PVC, lifecycle one Ready literal-disabled replica, clock zero, Production ConfigMap false, original selecting policy UID/spec, aligned Component and zero owned probe pods. The immutable `operator-handoff-inventory.json`, SHA-256 `47ea96ef59c95bdd4a220f9e4261e2846c2bcc13f786eaaf5c2c2be15ecf0e81`, reads back all 203 files in its snapshot, records exact hashes/regular non-symlink `0444` modes and fsync of files/directories. It is persistent local storage outside Git; no off-site or WORM protection is claimed. `operator-blocked-handoff.json`, SHA-256 `316be45a881f44bc72fc6802e3feb64d58925a13e84ef838b4cb0d0afdbee9c1`, binds packets, blocker and final controls. Later independent receipts are separate immutable additions.

Residual owner: Deployment Adapter Developer. Consequence: actual `ACTOR` advertisement cannot pass the unchanged exact capability contract; C1.16 identity/linkage acceptance remains pending / not complete. Reopen trigger: separately authorized source correction, focused positive/negative regression proof, fresh bounded exclusive-window capture and independent review. Parent owns independent disposition and canonical/deferred/status reconciliation. All producer fields remain neutral; Production writes stay disabled, no Lease is acquired, and no other-gate, Story 27.4 or A41 credit is claimed.

2026-10-06 approved source application and offline verification: The implementation agent verified every baseline and retained v2 replacement hash before applying exactly the approved three-file bytes, preserving PowerShell CRLF and Python LF. The helper now requires the exact five PG2 runtime capabilities while historical PG1 collection retains its prior four-capability contract. Historical fixture, canonical identity/linkage producers, all profile/deployment inputs and Git remain unchanged. Source-application receipt SHA-256 `86c4f69084605f16ab932efb9d2aa7e4cdd473bb50eff28d424f63f5f5c92526` is retained in the fresh external archive `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/offline-verification`.

Sequential post-application checks passed with no failures or skips: complete identity module 20/20 test methods (log SHA-256 `203ef9576b50cca14de2dba02cae626c14f59746b84303cfdf1466af103c5e5b`), complete linkage module 26/26 (log SHA-256 `85d9df8f8fa7d58c6e0dfd9915c5b94b28220a7f16572be266d03d8d50fab293`), and full isolated V3 SQL contract lane 19/19 (log SHA-256 `eb49d9dcf0e47a12c78f821f6b4302957af20144917666a29c1acf0301c7cc58`). Exact commands are `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p gate_c1_16_test.py -v`, the same command with `-p linkage_test.py`, and `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -v`. The new V3 primary receipt SHA-256 `859968055fd93a9551fc877b6f4dfd1d01ed6ad17b86e7b5232ffbf3d3fad582` binds corrected helper SHA-256 `bd1ddf38f390e4e0edff2295350ae003296bd420bcb9d8ab336991f8a2babb01`, actual 18.6 / 180006, peer identity, all four unchanged/current source hashes, ten actual emitted-query/raw observations, exact cleanup and removal of its private workspace. The first external handoff finalizer failed on a deliberately removed unit-harness receipt after all suites passed; its retained successor excludes only those removed unit paths and verifies/copies the real full V3 receipt, raw logs, source bytes and nested missing-prerequisite receipt without rerunning passed tests. Verification handoff SHA-256 `b24764535788a24edd73bb897c5e4a3e679c2f8353f3b673ce83ed08c796c193` records this correction honestly. No live operation has run in this continuation; root's independent V3 disposition and fresh source binding remain required before contact.

2026-10-06 offline hold reconciliation: Root independently verified the corrected V3 primary/nested receipts, all nineteen outcomes, four current source hashes, ten actual emitted query/command/raw-log hashes, neutral fields, actual peer/TLS identity and uniquely labelled Docker resource absence. Named independent review accepted only the disposable SQL prerequisite in `independent-v3-disposition.json`, SHA-256 `76a789eaf2a84fd6a0c8e858ec4ef6912d406dae207087b9cd4a59937de91f77`. Fresh `root-reviewed-source-binding.json`, SHA-256 `046f7f733b5122efe70827642cc486eba80157724d2aaeffab15185fd4dc7b77`, binds the corrected source bytes to the protected current authority, API/CA and configuration. The SQL contact hold is resolved. Before live capture, the new external controller addresses mutation uncertainty and restoration conflicts, socket timing inside the owned probe, nonzero linkage refusal, actual after-label/incarnation and policy rechecks, bounded owned-probe absence and safe actual Production-control reference binding. Twenty offline recovery/refusal/real local printer cases passed without target contact; external receipt SHA-256 `959e773264aa654f765f61bca2393a62f391ede52f877de98918e84a177d0910`. Final procedural review remains required before any target call. Live acceptance and Story 27.22 completion are still pending.

2026-10-06 private diagnosis and external transport correction: After confirmed closure, a reviewed single fixed read-only reminder GET classified real HTTP500 as the source-derived fixed category `request-canceled`; no underlying gRPC code or private description was exported. Diagnosis SHA-256 `3f41289afac2b81da3ca7844b3e6c7a3efd03c6139f843dd1d6944ec3b1d5224` binds unchanged Pod incarnation and control readback, without absence/linkage credit. Actual selected-container help establishes BusyBox1.37.0 `nc` and available `timeout` (runtime receipt SHA-256 `5a8d96e455ea8a5fcba22e86156a93442c495806aecff8eb33539cc396290779`). Pinned BusyBox source shows stdin EOF sends SHUT_WR; pinned Go1.26.4 HTTP source shows connection EOF cancels the request context. The synthetic Python fixture is explicitly transport behavior, not a Go/Scheduler simulation.

The external reminder probe preserves its fixed request and in-container credential validation while holding stdin five seconds and bounding the remote client with TERM at seven seconds and KILL one second later. The private wrapper suppresses all stderr for every private result and all stdout on nonzero/decode/supervisor-timeout refusal; only raw hashes, numeric status and fixed categories remain. Eight focused privacy and approved-image transport cases passed, including original early EOF, corrected delayed404 and a nonresponding server stopped in about seven seconds (receipt SHA-256 `e453225a4d2427138c0408e7fcf97480015350b23e68532d52c786ccb1a7506c`). Uniquely labelled local containers were removed and independently checked absent. Independent disposition SHA-256 `1ebac6bf7feb696a1f751231b83b159b6de1ef1a3ceb896ee23b8a737d36daf0` binds exact external sources, fixtures and pinned source context. Repository producers, profile inputs, source binding and V3 remain unchanged.

The corrected single actual reminder GET returned native exit0 and genuine HTTP404 with exact `ERR_ACTOR_REMINDER_NOT_FOUND`, empty private stderr, identical incarnation/protected binding/control readback and no mutation or acceptance. Diagnosis SHA-256 `493cdc413bb1b3091b3d31e9cfc1cdd38036c2e79a0cc27f2a928a59b46abecf`, operation SHA-256 `6fc0b736b2f5ad75d2550eb39824a34b2ff4b56dba65736fee86b71096ce5c1d` and raw-response SHA-256 `74a037f34cf1105b5d995e184cd5301d269a10e4e9bf3be18383f29297cf9e05` retain that observation; older500/blocker records remain historical. Fresh capture must establish its own before/after absence and complete window proof. The unchanged linkage producer uses the same immediate-EOF client for its synthetic absent-state GET. Root directed a narrow external bridge with exact canonical argv/template/private64hex matching, preserved request/native status, submitted/executed public-template hash mapping, hard remote bound, all failure bytes suppressed and a declared safe projection only after real native0/completeHTTP204/actualemptybody. Twenty-seven focused actual-wrapper mock cases pass (receipt SHA-256 `cef49186c1ffef7dc53220d8d7eb202d8987be81490f81797fc64abc59bdcbb3`), including near-miss/wrong-carrier zero execution and collision/error/timeout privacy. Independent bridge review and fresh capture remain pending at this entry. No state result is invented and no passed suite is rerun.

2026-10-06 closed state-capture attempt: The reviewed external state bridge was installed under root release SHA-256 `4a2d772453e6cea97f9a209e6d0cd62ce453c18adabd9ab02a099da415cbfe08`. Fresh window `capture-state-20261006T144023Z-a6a1f4b8` retained neutral identity SHA-256 `4b5be13f558c2b47d91ea64c5eb3c9f845946e17488e7c568022a77133447637`, before actors0 and genuine404/NOT_FOUND, then canonical linkage exit1 with only `session-attribution-ambiguous` and observations=null (packet SHA-256 `b8499bc2f221a6e5579961b00f4207b3aad07243bdaeb3a95b28b697ee3c2476`). The exact unchanged canonical SQL returned two idle runtime-role/database/selected-Pod-IP TLS1.3 connections in actual operation SHA-256 `ff17692ffd0bcedaa70be3eb5e985f4e571c208eefdecf6269c7fb952989d2f6`; no stateGET or transport bridge ran. No after absence or linkage credit is claimed. Post SHA-256 `7020e1f7acd102c3c38d2a8bd153b85d73ed20516ef3d451426cfcf3f403be31` and controls SHA-256 `75f609e07887d27cf0a7afa9feab6a1480e39aa9ac86b0979b668a3685d0a345` prove original policy restored, owned probe actually absent, no restoration errors, Ready disabled lifecycle and unchanged clock/Production reference/PVC/PG/Component. Handoff SHA-256 `fedb8b95fcb2a36751f2e2f59d1cc10692926ccedd051394c68fab63c605b978`, 202-entry/77-ledger attempt inventory SHA-256 `1884a9b518903ce47663de3e431b1de66b7bec37c676eb3956048a7eb6c4ec85` and 644-entry full local archive snapshot SHA-256 `7ab15ddd5e4fa1e90f845db54f837829c378b0abfc27ac475cddd2e53fe61127` retain the complete attempt. Independent blocked disposition SHA-256 `a0f0abf3f4c90f3f0d84b9ca35b0724c2cac66bdcb48af930c5a17f15baad716` confirms denial and restoration without acceptance.

2026-10-06 authorized independent-proof interpretation: Root read the unchanged execution guide's requirement to retain canonical Observe packets and independently establish linkage, together with canonical Main AC3 and the frozen read-only scope. Root authorizes a separate external neutral full-set observer within that existing operator scope; no canonical validator result, input or source is repaired. The original two-session denial remains immutable. Pinned pool analysis SHA-256 `e4b607a13948efbb8aa22cf5c4a6370c37da63e86928bdce03241335bae6d0af` traces a held migration transaction plus migration-version query acquiring a second connection; no natural exact-one window before the approved five-minute idle/timer boundary is demonstrated, and unknown secret DSN settings are not inferred. The separate observer retains every selected-IP client backend from the exact canonical emitted SQL with LIMIT41, validates all1..40 candidates and stable full identities/incarnations/idle TLS rows, and requires exactly one existing PID's query and state-change timestamps to advance during one genuine empty-body204GET, with every other full row unchanged. It preserves exact canonical five-second freshness/incarnation allowance, thirty-second observation interval and one-second cross-host challenge tolerance. New/lost/replaced, wrong-role/database/TLS, active, duplicate, overbound, backward/partial-clock or multiple-moving rows refuse. The external schema, source/hash and submitted/executed bridge provenance are declared prospectively; full common identity is collected again into a separate directory and must equal the original observations. Acceptance remains exclusively root/named-reviewer owned.

Supplemental preparation is outside Git in `capture-pool-20261006T150600Z-3c2f874a`: twelve focused cases passed with actual runner exit0 and no skipped repository methods, including seven real disposable18.6/TLS cases plus derived malformed/clock and zero-contact source cases. Real fixture SHA-256 `e740b7a16679f2404bea1f6c4535488d49583358e3ec8c4fa74d3954c4f062be` and explicit twelve-case/exit/output/source handoff SHA-256 `2be3686149bff256a48c3adacac42947e14b1b01066743ddc827bc1c62ea56a9` retain outcomes, exact raw/query hashes and complete owned-resource/private-workspace cleanup. A mistyped fixture-source preflight hash refused before resource creation; it is retained separately. The original fixture's unused binding variable is disclosed, and the handoff independently verifies actual current four approved source hashes rather than claiming that omitted pre-run check. Twelve independent observer-flow cases bind all callbacks/guards and private bridge mapping (receipt SHA-256 `ea396c24a28b02d6aa091b6f064e422b6f473bf51dd0fe1c9e1bce648957be86`). A verified-byte loader hashes the exact observer before any module code executes; two actual-loader cases prove changed top-level canary refusal and single-read verified execution (receipt SHA-256 `a3e5ca4596360342d2252ec41f89d4d7d3451c72633956437ac9d9fe0b581dd4`). No existing repository suite/V3 receipt is rerun or altered. Root's retained frozen-matrix coverage audit `root-frozen-matrix-test-audit.json`, SHA-256 `d0843a47d2c4f53ea5dc0199daefe7695f93ec8a3d5eb87dc492e8a768f1f2e1`, covers all four frozen scenarios with actual prior fixture/guard outcomes and grants no live credit. Exact final source/procedure review and a fresh actual full-set capture remain required at this entry.

2026-10-06 completed supplemental capture, pending independent acceptance: Root's exact procedure release SHA-256 `c136cd7183fc301cf9dc19901751922714552ffe59e10f9d5bf652e92bf33915` bound controller `a71866b8f8da931775c8189d465434856dbe75d9fe082ae8f44af4f746a4f7ce`, observer `0caf0fa051024059aeb999c09aad2c99c16cbfaaaf421c4872f7f9d971f063cd`, private bridge `b6b16a9ef87c2fc7da3336d3a254f6cb700edefe7eb0d2b5310ceaaf42972c85` and reminder probe `3abe209705ea1f127cbbd7f48c8939e5840411d9a80a68cf0cd2b12fd9802e92`, current authority/V3/source binding and independent procedure disposition SHA-256 `adb86481f6f5e79c3466c3d71922b81073ba058bb03eea1d00334b734733a0cb`. The one sequential fresh window completed actual capture at15:15:10.350674Z before its15:18:19Z safety deadline and restored controls by15:15:44.966001Z. Operator exit0 receipt SHA-256 `01458329fc2bd12810884f83a7a596fd227e353d0023d24c2d162ec9dbc29180` retains exact four review/source-binding arguments and actual log hash.

Both unchanged identity commands exited0 into distinct immutable directories: before packet SHA-256 `0f3f58f9a91fc7935c9846b3e5ecb1251fdf0cc1607b4143c3285c0593fd4d29` and after packet SHA-256 `f9987c0bf3f27ccb21308f93c1a68054d6e2bdfcfa752d1184d13170c8ed820c` have exactly equal complete component, five-capability loaded metadata, lifecycle/backend identity and actual18.6/180006 peer observations. Canonical linkage Observe still exits1 with `session-attribution-ambiguous`, observations=null and neutral fields (packet SHA-256 `bbe11c4a23436c7766d66244cd9376374e4c2b5cd48a4756084246903f4dfe28`); it was not changed, filtered, supplied fabricated input or declared successful. The separate neutral external packet SHA-256 `b8331c3a7c3b620455b8ad8436ce6dd06120d60b784559b5e0b58dbaedae80ba` retains both actual idle runtime-role selected-IP TLS sessions. Exactly existingPID25584 advances queryStart and stateChange within the single real stateGET; the other entire row is unchanged, every PID/endpoint/incarnation identity is stable and exact canonical temporal bounds pass. Actual private GET operation SHA-256 `ef3597459f36dd533e441e234eb2f013c82744d4d1e4c455b80849c94197b531` proves native0/completeHTTP204/actualemptybody, with raw response retained only by SHA-256 `db533ba4f05244e28e950bf258faac421a04f2902feb80ac1067c9be7629f166`. Original submitted public-template command SHA-256 `bb8e2ce8d81bbe3a97c3550e15f26ac8b6f389d6c5715159f8af015fcacc5630` and actual bounded executed-template SHA-256 `25faa93860902299137d725519050c9a41e81760e7b2854d650dba3cf713e75c` transparently declare the external transport change and safe HTTP projection. No private nonce/body/header/stderr is exported.

The same actual window verifies before/after genuine404/NOT_FOUND and actor count0, full fresh after-label and container/incarnation equality, selecting-policy equality, disabled runtime, clock0, dedicated credential-free owned probe denial timing and the timer deadline. Post SHA-256 `82d3a5e421126c77a2b042d156375951a7f3bc3a9a2c62d18adcb26a9ebd1b35` explicitly distinguishes canonical exit1/linkageObservedfalse from supplemental observed-provisional and overall actual capture completion. Final controls SHA-256 `71b3832d9605d39ff0c5907c456ffc411fee964ac89f31c93bd9835817dc656e` prove exact original ingress restored, bounded actual owned-probe absence, no restoration errors, one Ready disabled lifecycle, unchanged actual Server Production Enabled reference/false value, clock0, retained400Gi PVC, approved PG and Component. No acceptance or other-gate/behavior/Production/Lease/A41 credit is assigned by the implementation agent.

Complete handoff `capture-pool-20261006T150600Z-3c2f874a/closed-pool-capture-handoff.json`, SHA-256 `b416b02b12d6925da5621e678a5e2522e7ff4bf0f48eba40bace26453bd535fc`, was sent to the named independent reviewer before further documentation. Its 176-entry attempt inventory SHA-256 `0b355c92cd25d9d9b6efcd6079a75ad244f8d17bc9784fb4e9bb48366ed24576` includes all96 actual base operation ledgers and complete sources, original/after identity, canonical denial, separate external proof, release and controls. Full external archive snapshot SHA-256 `abacb408b9f01ea6e4f1eaf74c39fb2cea5b0d22064b752a2a1da6a57f97d27c` reads back/fsyncs all824 retained files and directories, excludes only its own future receipt/additions and preserves every earlier failed attempt. Local persistence is proven; no off-site/WORM claim is made. Final independent acceptance, full root build review and canonical/deferred/sprint reconciliation remain parent-owned and pending at this entry; the protected clone is retained for that review and no further target calls are planned.

2026-10-06 independent acceptance and development handoff: Named reviewer accepted only the fresh closed C1.16 component/backend identity and independent full-set connection linkage in [independent-c1.16-accepted-disposition.json](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/independent-c1.16-accepted-disposition.json), SHA-256 `ad2d3024dff5cd00cb8518a3e65b16d006acf596046d193373d0ae55ea2cff70`. It verifies all176 fixed entries and96 sequential operation ledgers, equal immutable before/after identity, both stable runtime TLS sessions with sole PID25584 advancing both activity clocks, the real native-exit0 complete204/empty-body request and both submitted/executed transport provenance layers, before/after genuine404 and actor count0, source/authority/incarnation/timing/isolation proof and complete restoration. The original canonical linkage collector still exits1 with session-attribution-ambiguous and neutral/null observations; the accepted separate external packet does not repair its input or declare canonical success. All producer fields remain unevaluated. The full archive snapshot and every earlier blocked attempt stay historical and immutable.

Root independently replayed the actual evidence and reconciled the canonical C1.16 checkpoint, deferred disposition and only Story27.22 sprint row to review. This spec follows that review status; full build review remains root-owned. The actual collector and sprint-sync tasks are checked on their retained execution and accepted-evidence reconciliation. Frozen intent is unchanged. Frozen-matrix test coverage is retained in [root-frozen-matrix-test-audit.json](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/root-frozen-matrix-test-audit.json), SHA-256 `d0843a47d2c4f53ea5dc0199daefe7695f93ec8a3d5eb87dc492e8a768f1f2e1`; the passed20/26/19 suites are not repeated. Target operations are complete; final credential-clone removal remains parent-owned after review.

## Spec Change Log

2026-10-06: User renegotiated only operator preparation and ownership; source/profile bytes, neutral packets and all unrelated qualification boundaries stay preserved. Missing-input questions are resolved by the recorded target/archive/reviewer choices and actual preflight.
## Review Triage Log

2026-10-06: Named independent reviewer retained a blocked disposition, SHA-256 `d25f8a805908df98efd633a0fef0f8dd3a135182667ca7a8449491def5b55454`; identity/linkage/C1.16 acceptance are false. Root updated only canonical/deferred records and adopted their executable scope/ledger. Sprint stays in-progress. Source changes require renegotiating the frozen collector prohibition; the independently reviewed three-file proposal is retained outside Git, SHA-256 `9085be3a099cbb6bea0ff441701ed9ebe9e6c1c44bd95f1e649e334481787d84`. Four private-copy methods, two actual-metadata replay cases and seven independent branch cases pass. Full build review was not entered: actual capture/linkage tasks remain incomplete.

2026-10-06 fresh live execution and external retry: Root released the exact corrected external controller after independent V3/procedure/source review; `root-operator-release.json` SHA-256 `733a51331e7d73b83baf0f985472d0da8265880e84e14787644a87d5f3a577c8` retains the scope. Actual PostgreSQL18.6/180006 and the Server Deployment's selected Production Enabled reference passed preflight. A name-list JSONPath quoting error then stopped the first attempt after scaling only the disabled lifecycle from one replica to zero, before any policy/probe mutation or collector. The failed closure SHA-256 `4daf17554ef0bfbaa1b7a44ffff5496ed8a3b4c1b825ba63fa7f6dc895b2f089` and final controls SHA-256 `f230c220f2e8537cc865713940a4923640181d34b32ad99ed77318375da8868d` remain immutable; no false capture/restoration success was recorded. The external-only repair sends literal escaped backslash-n in both name-list arguments, keeps the original authority/source/V3 binding and allocates a unique retry child. Six targeted checks include real loopback-only kubectl printing and successful/failed UID/current-replica-bound recovery. Root retry release SHA-256 `12ca8cdfbecf6e866ea3b0219210038f9dbc0ba4c990746299caca824a84c602` approved exact controller SHA-256 `5c384347d250a061042957175f5eb3d42144bc136de1a47c67aef37beefd0f70`.

The retry child `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/retry-20261006T133902Z-7d21b92e` retains actual recovery from zero to one Ready disabled lifecycle (receipt SHA-256 `c99c2d52ac26c9aee0f5a4476e99d09e72f82a8386cc74705d4efcd62168b51f`), fresh rollback SHA-256 `004b2c935dd9a09ed9f8eb01d7ccb40e344c6e94df60e919509e731f2c73ade0`, prospective window SHA-256 `f148c0cd09e1e67bdcefbe6a103fc671fcf67a7605e2a434cc95e6693752a854` and the complete neutral identity packet SHA-256 `fe8d5fbfe9d8ff96e3c0e27b031656fc7eeeb920a90acf7c0e16131f3251adc0`. Identity exits0 and observes exact five PG2 capabilities, actual18.6/180006 and the corrected helper; its gate/Production/behavior/linkage fields remain unevaluated. Count-only metadata observed zero active actors, then the strict private reminder-absence parser refused its response; no linkage call followed. The raw response is retained only by hash, so its precise refusal cannot be replayed from the first observation. Post receipt SHA-256 `d7b80caf154b56c7527e8099360b92a5972ae07eb88563af4641241621ccceb1` proves original policy restored, owned probe actually absent, no restoration errors and lifecycle one Ready with Enabled=false; final controls SHA-256 `e359503869b78be3f5ea02ad7809195a720b9332a18a41b528c28ad8722de419` retain clock0/Productionfalse, actual selected Production reference, unchanged PVC/PostgreSQL/Component and protected authority. The immutable 202-entry archive inventory SHA-256 `3dc07a48dd436a633740dc21f3a7f1bd10f92524ee97c5be7c57dc22fd721401` retains both failed attempts, commands, source bytes, identity and all prerequisite/review records. No independent live acceptance or story completion is claimed.

2026-10-06 strict reminder diagnostic: Root and independent reviewer cleared only an external structural diagnostic, preserving exact HTTP404 plus `ERR_ACTOR_REMINDER_NOT_FOUND` as the prerequisite. Fourteen actual-parser privacy/framing cases passed before contact. A new fresh window in `retry-reminder-20261006T134605Z-a9f4e1cc` produced another complete neutral identity packet SHA-256 `c0ae4a1193951b8a729742f146bcf54f37d0ae3fc8b6d92d1359d0b2d87c8e99`; its fields remain unevaluated and its source/backend identity match the corrected approved contract. Actual private operation `operation-7ef4384dee5e44b5a3f91d8336c90fec.json` establishes HTTP500 with allowlisted `ERR_ACTOR_REMINDER_GET`, one Content-Length157 matching actual157 bytes, and no transfer/content encoding. Its raw response remains hash-only (`f52b01f01ca2c220383387cc5c8358c94940b9d8d9ff7b7fc436e522173472e4`); no private message/body was exported. This is an unmet absence prerequisite, not a framing refusal, and no linkage collector ran. Closure SHA-256 `f909290793624fa2dfd622d0c413109066a971af4b620494a64fdb02ff61657a` and final controls SHA-256 `f75d778cdbe07f2b02ad4dfd36e91afdb178165de5e2e68647a9acbe30698bfd` prove exact ingress restoration, actual owned-probe absence, no restoration errors and the original disabled/ready/clock/Production/PVC/PG/Component controls. Three immutable attempt-specific inventories include every base command ledger, including failures and collector subprocesses; their SHA-256 values are `f0b8984cc22d26807c40e49b4f6462997c1eb4b1c174d458eae3c3adb94455da` (first attempt,22 ledgers), `353393cf93d55dd56c1d10b28cd3c831b63a9e35342afb0328a9bbf8befdd1ea` (recovery retry,92) and `70c78523d2838e68afdbf95849538c8213b54093c5b102c034ceb4a27f8c7581` (diagnostic retry,71). Named independent reviewer verified all three and retained interim BLOCKED disposition SHA-256 `272c60e074b420c77838a4d0f58f193808ff58acc4943d7eb097ca59ab577cb4`; identity is observed, linkage/C1.16 acceptance is not granted. Deployment Adapter Developer owns the remaining reminder lookup failure; consequence is pending B6 attribution/linkage and Story27.22 completion. Reopen requires a concretely reviewed safe diagnosis/repair followed by a fresh exact absence/window capture and independent review. Current bounded private investigation remains within existing operator scope and may neither remove reminders nor weaken the contract.


2026-10-06 full build review: blind hunter returned ten claims; edge-case hunter returned `[]`; verification-gap reviewer returned no gaps. Every claim is classified below before grouping. Scope expands only to truthful operator-runbook and epic-summary reconciliation; the exact approved three source/fixture bytes and frozen intent remain unchanged. Required repository phase-ledger corrections apply to both governed records.

| Finding | Verdict | Route | Evidence / disposition |
| :--- | :--- | :--- | :--- |
| BH-1 | medium | patch | The readiness parser returns only its first matching table (tools/check-story-review-readiness.py:493), hiding later chronological ledger rows. Consolidate the canonical and spec ledger tables while preserving every historical row and its order; required repository phase-ledger reconciliation governs both records. |
| BH-2 | low | patch | Three later spec ledger cells use command shorthand rather than literal commands required by the repository phase-ledger policy. Append the exact discovery and comparison commands to those existing cells without changing their historical totals or outcomes; this is the required ledger repair, not a change to frozen intent. |
| BH-3 | medium | patch | The runbook current C1.16 overview and final pending summary are stale after independently accepted capture. Add a dated superseding disposition with exact retained acceptance and unchanged canonical limitation; preserve the dated 2026-10-05 observation and earlier V3 history. |
| BH-4 | medium | patch | Epic context still calls current C1.16 capture pending. Reconcile only Story27.22 summary to scoped accepted capture/current review, preserving all other gates and close-out constraints. |
| BH-5 | medium | patch | The accepted canonical section omits the exact external supplemental controller invocation; its immutable operator-run receipt supplies the four actual arguments and exit0. Add that exact invocation beside the retained producer commands. |
| BH-6 | false | reject | The claimed loss of a usable durable procedure is disproved by the archived safe-sources/operator directory, retry-source-inventory.json and bound release/accepted disposition linked in Implementation Notes. The Code Map names actual transient execution inputs; it does not claim they are the retained archive. |
| BH-7 | low | patch | Historical triage entries end at blocked capture. The required current review rows and final accepted build disposition appended here distinguish that history; no past refusal is relabelled successful. |
| BH-8 | false | reject | The canonical actual invocation list explicitly names the absolute external archive, independently of a checkout, and its accepted links resolve on the operator workstation. Persistent local retention and absence of off-site/WORM protection are already disclosed; off-host distribution/access is not part of this approved capture. |
| BH-9 | low | reject | Additional linkage capability-only regression would improve diagnostic coverage, but no failing behavior is demonstrated: linkage calls the exact shared Get-C1LoadedComponent before Get-LinkageSessions (lines845-846), whose four PG2 denial cases passed in the full identity module. The frozen decision authorizes exact retained three-file bytes, not further test edits; code, full linkage suite and live neutral packets are verified. |
| BH-10 | low | reject | The new negative method accepts a generic neutral blocker and the positive method checks source/backend/neutral fields; more precise assertions are an optional test improvement. The actual shared helper throws capability-specific mismatch/invalid before projection, preserves advertisedCapabilities and passed all approved positive/negative verification. No wrong outcome is demonstrated; further repository test edits would exceed the exact approved patch. |

2026-10-06 current disposition after triage: The [named independent acceptance](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/independent-c1.16-accepted-disposition.json), SHA-256 `ad2d3024dff5cd00cb8518a3e65b16d006acf596046d193373d0ae55ea2cff70`, accepts only the actual closed-window C1.16 identity and separate full-set linkage, with complete restoration. Canonical linkage exit1/session-attribution-ambiguous and all historical blocked dispositions remain preserved. Story27.22 and this spec remain review; repository review repairs reconcile ledgers, operator guidance and current summaries. Root owns final code-review rows, verification and completion status. All target calls remain held.


2026-10-06 final build disposition: All three review layers are complete, all10 claims are classified, all6 selected record repairs are resolved and4 claims are rejected with evidence. Full review SHA-256 `2ccb4a78a125a34fdd71785ccd36dbd96b39c0111b2e5a4da2e9a508aaa05552`; every9 in-scope path is reviewed. The final code-review row precedes done synchronization. Independent C1.16 acceptance, original canonical refusal, neutral fields and historical packets are preserved. The uniquely owned credential clone is actually removed under cleanup SHA-256 `62e05cd6795510647af07f4f5ce4ad00d8e5af53600f2abff15536e6c0d11430`; original linked configuration bytes are unchanged. Canonical story, this spec and only Story27.22 sprint row are done; final guards/readback are retained in [final-completion-verification.json](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/build-review/final-completion-verification.json). No code, dependency, Production, other-gate or Git mutation is added by completion.

## Verification

Verify source/receipt hashes, attribution, identities, clocks, provenance and archive receipts. Drift requires isolated SQL re-execution/review. Run `python3 tools/check-story-slice-scope.py --require-record --story-key 27-22-component-and-backend-identity`, `git diff --check` and file-scope/readiness gates before status advancement.

Development handoff checks: `python3 tools/check-story-slice-scope.py --require-record --story-key 27-22-component-and-backend-identity` exited `0`, final line `story-slice-scope: OK - 1 story file(s) checked: _bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`; `git diff --check` exited `0`. `python3 tools/check-story-review-readiness.py --story-key 27-22-component-and-backend-identity --changed-file _bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-3.md` exited `0`, final line `Story review readiness validation passed.`, but selected the canonical story and skipped absent ledger/File List checks; this is no completion evidence. `python3 tools/check-story-file-scope.py --story-key 27-22-component-and-backend-identity --changed-file _bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-3.md` exited `1`: `Story file has no parseable File Scope section or has an empty allowed scope: _bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`. Owner: parent final reconciliation; consequence: no status advancement; reopen trigger: canonical scope/ledger/File List adoption and repeated gate verification. No gates were bypassed.

2026-10-06 parent final verification: `python3 tools/check-story-slice-scope.py --require-record --story-key 27-22-component-and-backend-identity`, `python3 tools/check-story-file-scope.py --story-key 27-22-component-and-backend-identity --changed-files-file /tmp/story-27-22-live-changed-files.txt`, `python3 tools/check-story-review-readiness.py --story-key 27-22-component-and-backend-identity --changed-files-file /tmp/story-27-22-live-changed-files.txt`, and `git diff --check` all exit `0`. Final lines respectively: `story-slice-scope: OK - 1 story file(s) checked: _bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`, `Story file scope validation passed.`, `Story review readiness validation passed.`, and empty whitespace output. The canonical parser label is now exactly `Allowed files for this story:`. Readiness checks all three changed paths, phase rows and the dated blocked checkpoint; it is no live acceptance or completion. Comparable discovery remains 85 C1 / 19 SQL methods (+0). The protected credential clone and uniquely owned private diagnostic workspace were removed after review; the original kubeconfig was not modified. Future live use requires fresh protected binding/scope. Immutable source/proposal/replay receipts remain retained outside Git.

2026-10-06 accepted-evidence development verification: `python3 tools/check-story-slice-scope.py --require-record --story-key 27-22-component-and-backend-identity`, `python3 tools/check-story-file-scope.py --story-key 27-22-component-and-backend-identity --changed-files-file /tmp/story-27-22-dev-final-changed-files.txt`, `python3 tools/check-story-review-readiness.py --story-key 27-22-component-and-backend-identity --changed-files-file /tmp/story-27-22-dev-final-changed-files.txt`, and `git diff --check` all exit0. Final lines are respectively `story-slice-scope: OK - 1 story file(s) checked: _bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`, `Story file scope validation passed.`, `Story review readiness validation passed.`, and empty whitespace output. Readiness selects the canonical story at review, declares all7 changed paths and reports no unresolved pending checkpoint row. Comparable discovery is86 C1 /19 SQL methods before/after this phase. Exact gate outputs and final file/frozen hashes are retained in the pool child `development-final-handoff-gates.json`, a separate addition after the immutable archive snapshot. These checks establish development readiness; parent full build review owns final story completion.

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-3.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`

- `tools/access-telemetry-c1-component-backend.ps1`
- `tests/tooling/access_telemetry_c1/gate_c1_16_test.py`
- `tests/tooling/access_telemetry_c1/linkage_test.py`

- `docs/operations/access-telemetry-adapter-production.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-3.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `tools/access-telemetry-c1-component-backend.ps1`
- `tests/tooling/access_telemetry_c1/gate_c1_16_test.py`
- `tests/tooling/access_telemetry_c1/linkage_test.py`
- `docs/operations/access-telemetry-adapter-production.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :--- | :--- | :--- | :--- |
| 2026-10-06 | create-story | Root prepares remaining live capture plan; operator inputs unresolved. | C1 85 -> 85; SQL contract 19 -> 19 test methods; phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Discovery only; no implementation tests ran. | matched 1/1 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; only this draft. |
| 2026-10-06 | correct-course | User delegated bounded target preparation, window, archive and reviewer; root recorded actual protected authority and preflight. | C1 85 -> 85; SQL contract 19 -> 19 test methods; phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. | matched 1/1 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; only this spec. Operational guide/receipts are retained outside Git at the approved archive. |
| 2026-10-06 | dev-story | Executed bounded 18.6 preparation and two denied live identity attempts; corrected only authorized live maxConns and external operator plumbing, restored ingress/probes, retained immutable blocked handoff and pending C1.16. | C1 85 -> 85; SQL contract 19 -> 19 test methods; phase delta +0, cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Discovery only; producer exit 1 twice; five external parser checks passed, unchanged focused fixture receipts retained separately. | matched 1/1 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; only this spec at development handoff. All operator receipts/sources are outside Git in the authority-bound archive; parent owns later canonical/deferred records. |
| 2026-10-06 | dev-story | Root independently reconciles denied live packets, restored controls, retained blocked review and unapplied correction proposal; fixes canonical scope/ledger handoff and preserves pending tasks/status. | C1 85 -> 85; SQL contract 19 -> 19 test methods; phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Four private-copy proposal methods and two replay cases pass; proposed extra method is outside Git and not included in current discovery. | matched 3/3 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; the exact File List covers all changed story records; sprint is unchanged. External receipts/proposal are outside Git. |
| 2026-10-06 | correct-course | User explicitly approves reviewed three-file ACTOR capability correction and completion of regressions, fresh V3 review, protected live capture and build review; all other restrictions persist. | C1 85 -> 85; SQL contract 19 -> 19 test methods; phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Observed immediately before/after this scope amendment, prior to code. | matched 3/3 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; three story records only. Approved source paths are allowed but unchanged. |
| 2026-10-06 | dev-story | Applies exactly the approved three-file PG2 ACTOR capability correction after baseline/hash checks; preserves PG1 behavior and historical fixture, passes both complete affected modules and real V3, retains immutable source/query/raw/cleanup handoff, and awaits root review before target contact. | C1 85 -> 86; SQL contract 19 -> 19 test methods; phase delta +1 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Before/after immutable discoveries and 20/20 identity, 26/26 linkage, 19/19 real SQL no-skip logs are retained in the fresh archive offline-verification; exact suite commands and hashes are in Implementation Notes. | matched 6/6 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; exactly three approved source/fixture files and the three existing story records. External archive artifacts and operator scripts are outside Git. |
| 2026-10-06 | dev-story | Executes fresh reviewed target preflight; preserves first quoting failure, repairs only external command/archive/recovery plumbing, captures successful neutral identity in a fresh bounded window, retains strict reminder refusal before linkage and restores policy/probe/disabled controls. Independent linkage/acceptance remain pending. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Comparable discovery only; no passed suite rerun. Six targeted external loopback/recovery checks pass; actual identity exit0 and strict pre-linkage reminder refusal are retained separately. | matched 6/6 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; same three approved source/fixture files and three story records. All live/external evidence remains outside Git. |
| 2026-10-06 | dev-story | Diagnoses the closed reminder failure privately, corrects only external bounded transport/privacy plumbing, observes genuine404 in one read-only lookup and prepares exact transparent state-probe bridge for fresh capture; preserves historical failures and neutral status. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. Comparable whole-suite discovery using the preceding exact command before/after this row reports86/19; eight transport/privacy and twenty-seven bridge cases are external procedural checks, with no repository test additions or passed suite reruns. Exact comparable discovery: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. | matched 6/6 against frontmatter baseline; same three approved source/fixture files and three story records. All diagnosis/runtime/transport/bridge/operation evidence remains outside Git; parent owns independent acceptance and status. Comparison commands: `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`. |
| 2026-10-06 | dev-story | Retains the restored fresh canonical two-session denial and independent blocked disposition; prepares an authorized separate neutral all-session observer without changing or repairing canonical validation, passes focused real-PG/proof/loader checks, and awaits exact release/fresh capture. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. Comparable whole-suite discovery uses the previously retained exact command; new twelve-case real-PG, twelve-case independent flow and two-case loader checks are external procedure evidence, with no repository method additions or existing suite reruns. Exact comparable discovery: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. | matched 6/6 against frontmatter baseline; same three approved source/fixture files and three story records. All external neutral packets, failed preflight, source proposals, actual raw receipts, dispositions and inventories remain outside Git; parent owns independent acceptance and sprint changes. Comparison commands: `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`. |
| 2026-10-06 | dev-story | Completes one reviewed fresh actual all-session supplemental capture; retains canonical two-session denial, two equal neutral identity packets, genuine204 and unique full-set movement, before/after absence/incarnation/policy/timer checks, complete restoration and immutable named-reviewer handoff. Independent acceptance and final root review remain pending. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. Comparable discovery uses the retained exact whole-suite command; no new repository test methods or repeated passed suites. Actual operator exit0 and canonical linkage exit1 are explicitly separate from the neutral external observer result. Exact comparable discovery: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. | matched 6/6 against frontmatter baseline; same three approved source/fixture files and three story records. All824 snapshot files,176 attempt entries/96 ledgers and source/packet/restore proofs remain in the external authority-bound archive; parent owns independent acceptance and sprint status. Comparison commands: `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`. |
| 2026-10-06 | dev-story | Reconciles named independent acceptance of actual C1.16 identity and separate full-set linkage, preserves canonical ambiguous denial and every historical attempt, completes capture/sprint-sync tasks and hands development to root full build review with Story27.22 review status. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Before/after comparable discovery86/19; retained full20/26/19 no-skip suites and root frozen-matrix audit supply executed coverage, with no repeated suites or repository test additions in this phase. | matched 7/7 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; three approved source/fixture files and spec/canonical/deferred/sprint records. Only Story27.22 sprint row changes. External sources, packets, dispositions and archive receipts remain outside Git. |
| 2026-10-06 | code-review | Root completes blind, edge-case and verification-gap layers, classifies all10 claims before grouping, resolves6 documentation/ledger claims in4 patch groups and rejects4 with evidence. All original7 and new2 documentation chunks are reviewed; exact approved source bytes and frozen intent remain unchanged. Full build review disposition SHA-256 `2ccb4a78a125a34fdd71785ccd36dbd96b39c0111b2e5a4da2e9a508aaa05552`. | C1 86 -> 86; SQL contract 19 -> 19 unittest test methods; review phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Comparable before/after discoveries agree; retained identity20/20, linkage26/26 and SQL19/19 no-skip logs remain unchanged, with no repeated passed suites. | matched 9/9 against full frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; all implementation/test/spec/canonical/deferred/sprint/runbook/epic paths declared, no exclusions. All in-scope review chunks complete before this final row and status synchronization. |



2026-10-06 scope renegotiation: Explicit user approval authorizes the exact three-file proposal and subsequent verification/capture/review. Earlier unapplied/blocker records remain historical. Approval receipt SHA-256 `040576a53d8ab1cfac4392f5f2de25df9b15fe4207364e805634df70911a7085`.

## Original planning acceptance criteria

**Given** separately scoped eligible-target authority and exact approved PG2 inputs,
**When** `pwsh ./tools/verify-access-telemetry-c1.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -EvidenceDirectory /approved-evidence/access-telemetry-c1/C1.16` runs,
**Then** a new immutable secret-safe packet records stable selected Component/API/settings/reference
identity, capability advertisements, exact PostgreSQL/Dapr index/platform identity,
and actual PostgreSQL 18.6 / 180006 with local read-only `peer:postgres` identity.

**Given** invalid mode/profile, source drift, missing/malformed/replaced identities,
wrong image/version/peer or secret-shaped output,
**When** the producer runs,
**Then** it rejects without positive partial observations; invalid modes create no
directory or dependency calls, and source drift is refused before target calls.

**Given** successful capture or offline fixtures,
**When** recorded,
**Then** gate/behavior/Production/connection linkage remain `not-evaluated` and
`productionGatePassed: false`; actual independent Dapr-to-backend linkage and review
remain necessary. Historical PG1 capture grants no successor credit. No security
approval, Production activation, Story 27.4 advancement or A41 closure is inferred.

**Registration receipt 2026-10-04 (historical):** The final
[Story 27.22 file](../../../archive-v6/build-records/27-22-component-and-backend-identity.md),
callable producer, focused matrix fixtures and exactly-one-file required scope guard
are present. C1.16 remains `pending` / `not complete`; no live execution occurred.
The remaining twenty-three gates are held and unregistered.

The 2026-10-06 completion record above supersedes this pending status for the
captured window.

## Prior builds

### spec-27-22-component-and-backend-identity-2.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-2.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 27.22 fixtures manufacture JSON without executing SQL. V3 requires real PostgreSQL 18.6 execution before live collection.

**Approach:** Add and execute a separate disposable local integration lane using the existing emitted query and validation. Discharge V3 after verification/review; keep live acceptance pending.

## Boundaries & Constraints

**Always:** Use approved linux/amd64 child `docker.io/library/postgres@sha256:0377e72c5289ed2f98cf61b1a9c2db9eb9d300317fe14244492fbc94343b3d04`; verify actual 18.6 / 180006. Mirror database, runtime role, peer mapping and TLS identity. Bound commands; publish no ports; use disposable credentials and secret-safe receipts; clean up only uniquely named owned resources. Preserve deployment bytes, historical evidence, neutral packet fields and the pending C1.16 checkpoint. The user explicitly renegotiated collector-byte preservation on 2026-10-06 ("Approve the collector fix and finish verification"): permit only the emitted client-address projection correction from `a.client_addr::text` to `host(a.client_addr)` and its verification; preserve all other collector behavior.

**Never:** Contact Kubernetes, read real credentials/tenant records, create tenant data, change profile/dependencies/workloads/Git, or claim live linkage, other-gate, Production, Story 27.4 or A41 credit. Missing prerequisites must fail, never skip/pass.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| :------- | :------------ | :------------------------- | :------------- |
| Valid | One idle TLS runtime session; local peer observer | Real emitted SQL passes existing fields/types, identity, UTC ordering and TLS validation | Retain bounded receipt |
| Invalid | Missing/duplicate session, wrong role/database or TLS | Existing validation refuses real result | Assert specific denial |
| Mutation | Rename emitted alias in temporary source | Contract verification detects broken field | Tracked source unchanged |
| Setup failure | Missing image/runtime/TLS or timeout | Nonzero failure; V3 unresolved | Cleanup owned resources |

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1-linkage.ps1:738` — `Get-LinkageSessions` emits read-only psql arguments and validates output. Capture its actual command through a local adapter; load only necessary function definitions, never the collector's top-level code or handwritten SQL.
- `deploy/kubernetes/base/access-telemetry-postgresql.yaml:18` — peer mapping `postgres` to `memories_admin`, database/runtime role and TLS contracts; read only.

## Tasks & Acceptance

- [x] `tools/verify-access-telemetry-c1-linkage.ps1` — apply the user-authorized one-line client-address projection correction; preserve all validators, transport, packet fields and live boundaries.
- [x] `tests/tooling/access_telemetry_c1_sql_contract/linkage_sql_contract_test.py` — isolated setup, actual emitted-command execution/validation, matrix regressions, alias mutation, bounded evidence and cleanup.
- [x] `docs/operations/access-telemetry-adapter-production.md` — document the integration command and restrictive interpretation.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md` and `deferred-work.md` — append actual reviewed V3 disposition; retain B6 target authority and all live prerequisites.

**Acceptance Criteria:**
- Given reviewed success, when reconciled, then only V3 closes; Story 27.22 stays in-progress with live acceptance pending.

## Dev Notes

### Historical Context Classification

| Influence | Classification | Permitted use |
| :-------- | :------------- | :------------ |
| Completed 27.22 offline spec | current-narrow-pattern | Re-verified collector and explicit V3 gap only. |
| Story 27.21 | historical-reference-only | Preserve evidence; no inherited live authorization. |
| Broad 27.3/27.4 | anti-template | Provenance only; no bundled qualification scope. |

### Slice Proof

Deployment Adapter Developer owns one C1.16 prerequisite.

### Epic AC Verification

Verified 2026-10-06 against the frontmatter baseline.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| "Synthetic kubectl JSON does not execute that SQL." | Behavioral | `tests/tooling/access_telemetry_c1/linkage_test.py:140` | Fixture constructs session JSON. | confirmed |
| "execute the emitted session SQL contract in an isolated PostgreSQL 18.6 environment" | Existence | `rg -n 'isolated PostgreSQL' docs/operations/access-telemetry-adapter-production.md` | V3 is pending. | confirmed |

## Implementation Notes

2026-10-06: The user approved this spec and requested stopping before implementation. The frozen intent is approved; implementation tasks remain pending. Story 27.22 and its live C1.16 checkpoint remain in-progress/pending.

2026-10-06: Implemented the isolated emitted-command lane and operations command. Real PostgreSQL 18.6 / 180006 execution found a blocker in the unchanged collector: `a.client_addr::text` returns `172.18.0.3/32`, while validation expects selected pod IP `172.18.0.3`. The valid TLS case fails `session-identity-or-tls-invalid`; V3 stays open. A temporary-copy `host(a.client_addr)` diagnostic passes existing validation but grants no closure. Owner: Deployment Adapter Developer; consequence: live linkage remains prohibited; reopen only after separately authorized collector correction, complete no-skip successful integration and independent review. Collector/deployment/historical bytes and C1.16 pending state are preserved. Reviewed disposition remains for parent review.

2026-10-06: Applied the explicit user-authorized one-line `host(a.client_addr)` correction. Real integration now passes 10/10 with zero failures/errors/skips; old-projection mutation restores the exact denial. V3 closure remains pending parent independent review; no live checkpoint/status advances.

## Spec Change Log

2026-10-06: User explicitly approved "Approve the collector fix and finish verification" after the concrete real-SQL /32 failure and successful temporary `host(a.client_addr)` diagnostic. Expanded scope only to the one-line collector SQL projection correction and focused regression verification; all live/deployment/profile/Git/neutral-state boundaries remain unchanged.

## Review Triage Log

| Finding | Verdict | Route | Evidence |
| :--- | :--- | :--- | :--- |
| BH1 | medium | patch | tearDown records success before addCleanup errors are entered in unittest results; source tracing and the reviewer lifecycle probe establish false passed receipts. |
| BH2 | medium | patch | tearDown consults only failures/errors, so skipped methods become passed; require skip-aware final outcomes. |
| BH3 | medium | patch | finish accepts any nonempty successful subset with observations; expected full-lane method identities must be reconciled before receipt success. |
| BH4 | medium | patch | Any nonzero Docker inspect currently skips removal as if absent; daemon errors must fail cleanup rather than certify absence. |
| BH5 | medium | patch | Uncaught source read/serialization errors occur before private-directory deletion; missing-source probe demonstrates retained credential workspace. |
| BH6 | medium | patch | bounded raises before run_command appends failure results and the adapter writes raw evidence; preserve bounded failed command evidence before raising. |
| BH7 | medium | patch | The timeout container is not in finish's three-resource inventory; a failed per-test finally leaves it outside class retry. |
| BH8 | medium | patch | Setup copies HBA/bootstrap but hardcodes server identity env/TLS flags; changed authoritative manifest identity can leave local verification testing old settings. Assert exact scoped deployment-setting agreement. |
| EC1 | medium | patch | Same verified early-outcome defect as BH1; cleanup errors occur after tearDown. |
| EC2 | medium | patch | Same verified inspect-result defect as BH4; daemon-unavailable results do not establish resource absence. |
| EC3 | medium | patch | Same verified private-deletion defect as BH5; source read errors bypass deletion and receipt creation. |
| EC4 | medium | patch | start_session performs one os.read and compares exact bytes; a split 1/newline response rejects a valid session. Accumulate only the bounded expected response until deadline. |
| VG1 | medium | patch | Verified Other finding: inherited unittest cleanup probe records one runner error but passing receipt; same defect as BH1. |
| VG2 | medium | patch | Verified Other finding: finish skips three daemon-unavailable inspections and emits passed; same defect as BH4. |

Resolution: all findings were patched and verified. Shared-root groups were
outcome timing (BH1/EC1/VG1), skip accounting (BH2), suite completeness (BH3),
inspection errors (BH4/EC2/VG2), private cleanup (BH5/EC3), failed-command evidence
(BH6), timeout-resource inventory (BH7), manifest identity agreement (BH8), and
response framing (EC4). No findings were rejected, deferred or left unresolved.
Independent verification recheck passed all nine harness methods and found no
remaining blocker; parent final execution passed all 19 methods.

## Verification

`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -v` must pass without skips, including denials. Receipt binds collector/query/test hashes, image/server identity, commands/results and raw-log hashes. Run story slice, whitespace, file-scope and review-readiness checks; preserve live status.

## File Scope

Allowed files for this story:

- `tools/verify-access-telemetry-c1-linkage.ps1`
- `tests/tooling/access_telemetry_c1_sql_contract/linkage_sql_contract_test.py`
- `docs/operations/access-telemetry-adapter-production.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-2.md`

## File List

- `tools/verify-access-telemetry-c1-linkage.ps1`
- `tests/tooling/access_telemetry_c1_sql_contract/linkage_sql_contract_test.py`
- `docs/operations/access-telemetry-adapter-production.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-2.md`

### File List Exclusions

- `references/Hexalith.EventStore` — owner: pre-existing repository dependency maintenance; committed in `9ec9f505f25659d8ee81eac3a5eaa5cd9e6c6031` before this implementation and outside this approved SQL-contract slice.
- `references/Hexalith.Platform` — owner: pre-existing repository dependency maintenance; committed in `9ec9f505f25659d8ee81eac3a5eaa5cd9e6c6031` before this implementation and outside this approved SQL-contract slice.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-06 | create-story | Root plans isolated V3 verification. | C1 85 -> 85 test methods; phase/cumulative delta +0. Absent integration scope: separate baseline 0. Discovery below. | matched 1/1 against frontmatter baseline; `git status --short`; only this new spec. |
| 2026-10-06 | dev-story | Implemented disposable emitted SQL lane, denial/mutation/setup checks and temporary correction proof. Actual valid-contract execution blocked by client_addr::text /32 mismatch; V3 remains open with owner/consequence/reopen trigger. | C1 test methods 85 -> 85, phase/cumulative delta +0; new SQL contract discovery unit 0 -> 10 test methods, phase/cumulative delta +10. Exact commands: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases())"` and same command with `access_telemetry_c1_sql_contract`. SQL scope absent at create baseline; final discovery has zero errors. Execution 9 passed / 1 failed / 0 errors / 0 skips; owner Deployment Adapter Developer, reopen after authorized collector fix and successful reviewed rerun. | matched 5/5 against `f5beeed52874f7feedf3d48d040feaea163cd3cd`; `git diff --name-status f5beeed52874f7feedf3d48d040feaea163cd3cd --` plus `git ls-files --others --exclude-standard`; pre-existing committed `references/Hexalith.EventStore` and `references/Hexalith.Platform` excluded under File List Exclusions (repository dependency maintenance owner). |
| 2026-10-06 | dev-story | Applied explicitly user-approved host(client_addr) SQL projection correction; repurposed temporary correction proof into old-projection denial regression. Integration and focused existing linkage execution pass; V3 disposition remains pending independent review. | C1 test methods 85 -> 85, phase/cumulative delta +0; SQL contract test methods 10 -> 10, phase delta +0 / cumulative delta +10 from absent-scope baseline 0. Focused linkage discovery 26 -> 26 methods (subset of C1 85), phase/cumulative delta +0. Exact discovery commands: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases())"` and same C1 discovery with `pattern='linkage_test.py'`. Integration 10/10 and focused linkage 26/26 passed without skips. | matched 6/6 against `f5beeed52874f7feedf3d48d040feaea163cd3cd`; `git diff --name-status f5beeed52874f7feedf3d48d040feaea163cd3cd --` plus `git ls-files --others --exclude-standard`; pre-existing committed EventStore/Platform submodule changes excluded under named File List Exclusions. |
| 2026-10-06 | code-review | Root audited every review layer and patched all 14 findings; nine harness regressions prove receipt outcome/completeness, cleanup, failed evidence, framing and manifest drift boundaries. Parent verification and independent recheck pass; only V3 closes. | C1 test methods 85 -> 85, phase/cumulative delta +0; SQL-contract scope 10 -> 19 test methods, phase delta +9 / cumulative delta +19 from create baseline 0; linkage subset 26 -> 26 methods, phase delta +0 (included in C1). Exact discovery: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print('C1 test methods:',loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print('Linkage subset methods:',loader.discover('tests/tooling/access_telemetry_c1', pattern='linkage_test.py').countTestCases()); print('SQL contract test methods:',loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Parent execution 19/19; independent harness recheck 9/9; focused linkage 26/26; zero failures/errors/skips. | matched 6/6 against `f5beeed52874f7feedf3d48d040feaea163cd3cd`; `git diff --name-status f5beeed52874f7feedf3d48d040feaea163cd3cd --` plus `git ls-files --others --exclude-standard`; named pre-existing EventStore/Platform exclusions remain unchanged. |

Creation-phase discovery: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases())"` returned 85 with zero discovery errors. No implementation tests ran in the create-story phase.

Development verification: the exact integration command above exited 1 with 10 test methods, 9 passed, 1 failed, zero errors/skips in 23.600 seconds. Raw log `/tmp/story-27-22-sql-contract-final-v2.log` SHA-256 `79efbe42cea6b790b574dbac793a75ed3e7e58f47da79adebc3e50c4d57c7486`; receipt `/tmp/c1-sql-receipt-hmkwj_j_/receipt.json` SHA-256 `f8b61d24ae5e324477f7ecc95d3dd4876e49e366a062731a1fb977980b61b168`, status failed with no cleanup errors and removed private workspace. Diagnostic and unchanged raw result hashes are receipt-bound. No skips/pass substitution is used; V3 cannot close.

Authorized-correction verification: integration exited 0 (10/10 methods, zero failures/errors/skips, 25.468 seconds). Receipt `/tmp/c1-sql-receipt-gylthuxh/receipt.json` SHA-256 `12b08a9a9030c8b6d5ddec3437d44132127ceaea96fe42f3bd4f9c8e2050aaa3`; runner log `/tmp/story-27-22-sql-contract-corrected.log` SHA-256 `5e41e6c86996b89f7c0227dc8281ec7fbdef4e2b2cf4276eb2962a7b53362e1f`. This supersedes the prior execution blocker, retaining V3 closure pending independent review. Focused linkage regression command with `-s tests/tooling/access_telemetry_c1 -p 'linkage_test.py' -v` exited 0: 26/26 test methods, zero failures/errors/skips in 280.057 seconds; `/tmp/story-27-22-linkage-corrected.log` SHA-256 `446f925434011a2bcb5b6023a99d1604ece8d14fd89e743df12e84bef698939f`.

Development checks (all exit 0):

- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-22-component-and-backend-identity` — `story-slice-scope: OK - 1 story file(s) checked: _bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`.
- `python3 tools/check-story-file-scope.py --story-key spec-27-22-component-and-backend-identity-2 --changed-files-file /tmp/story-27-22-sql-contract-changed-files.txt` — `Story file scope validation passed.` The earlier missing parser label was repaired outside frozen intent.
- `python3 tools/check-story-review-readiness.py --story-key spec-27-22-component-and-backend-identity-2 --changed-files-file /tmp/story-27-22-sql-contract-changed-files.txt` — `Story review readiness validation passed.` Explicit changed set contains all six scoped paths, not the two named pre-existing submodule exclusions.
- `git diff --check` — no whitespace errors.
- PowerShell AST parser on `tools/verify-access-telemetry-c1-linkage.ps1` — `collector-parse: OK`.

## Final Review Record

Parent `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -v` exited 0: 19/19 methods, zero failures/errors/skips, 26.289 seconds. Final receipt `/tmp/c1-sql-receipt-3bd_gjy6/receipt.json` SHA-256 `c42eb91b0b356cee4135c8da8b2289e07469a93b289eae8aa87425f226ac52b9`; log `/tmp/story-27-22-parent-final-sql.log` SHA-256 `32482e58654fba8683843c39b4892dd6673c260a38e0233907cdeffb1978a111`. Every current source/query/raw-log hash and all expected outcomes reconcile; uniquely owned containers/network are absent and private credentials removed. The earlier 26/26 focused collector regression result remains current because review patches changed only the test harness. The independent verification reviewer ran `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -k HarnessFailureTests -v`: 9/9 passed and both original receipt defects resolved, with no remaining blocker.

Matrix audit: valid — `test_valid_idle_tls_emitted_contract`; invalid — missing/duplicate, wrong runtime role/database, wrong observer database, non-TLS and TLS service-DNS methods; mutation — `test_emitted_alias_mutation_is_detected_without_source_changes` and old-inet projection regression; setup failure — missing-prerequisite and timeout cleanup methods. All ran and passed in the parent output. Harness failure probes preserve real runner outcomes and failed receipts while their enclosing assertions pass.

V3's reviewed isolated SQL prerequisite is closed in the story, deferred ledger and operations appendix. Story 27.22 and sprint remain in-progress with C1.16 pending. Terminal workflow status synchronization and automatic local commit are not applied: the approved frozen constraints explicitly preserve the live checkpoint and prohibit Git changes. No stage/commit/push/branch/submodule mutation occurred.

Repository status compatibility: the build workflow's temporary `in-review` spelling is rejected by the canonical review-readiness gate, which accepts `review`. The review phase uses `review` before terminal `done`; no sprint status changes or gate bypass were made.

Final status gate: `python3 tools/check-story-review-readiness.py --story-key spec-27-22-component-and-backend-identity-2 --changed-files-file /tmp/story-27-22-sql-contract-changed-files.txt` exited 0 at canonical review status; final line `Story review readiness validation passed.` Cumulative File List was independently reconciled 6/6, with only the two declared pre-existing committed submodule exclusions. `python3 tools/check-story-review-readiness.py --story-key 27-22-component-and-backend-identity` also exited 0 while retaining in-progress and the pending live checkpoint. Slice, file-scope, PowerShell parsing and whitespace checks pass.

### spec-27-22-component-and-backend-identity.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 27.22 has a callable PG-ONPREM-2 C1.16 identity producer and passing offline fixtures, but no method to collect independent Dapr-to-backend connection evidence. The configured target runs PostgreSQL 18.4, so exact-PG2 live capture and review remain pending.

**Approach:** Prepare a separate bounded, read-only C1.16 linkage collector and offline denial fixtures, then document its later operator use. The user chose offline preparation on 2026-10-05 after the configured target failed the exact-PG2 preflight. Live execution and independent disposition remain separate future work.

## Boundaries & Constraints

**Always:** Require any future live observation to bind to exact PG-ONPREM-2 SHA-256 `7f9f69322353cb22ec1254f1d486ee12337c9a9d579dbc80d6d842d32b339efe`, target identity, source and command hashes, stable selected pods, exact approved images, and PostgreSQL 18.6 / 180006. Keep producer packet `gateStatus`, `componentBehavior`, `productionLifecycleWrites`, and `connectionLinkage` as `not-evaluated`, and `productionGatePassed: false`. Keep live target contact and acceptance pending until an eligible target, external archive, and independent reviewer are identified.

**Never:** Read or export connection strings, tokens, Secret values, query text, or tenant records; mutate tenant data; alter the approved profile or historical PG1 C1.15/C1.16 evidence; scale or enable lifecycle workloads; infer C1.17, another C1 gate, Production, Story 27.4, or A41 credit.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Complete offline fixture | Synthetic exact-PG2 pod, Component and PostgreSQL session responses | Separate neutral linkage packet binds the selected Dapr state read to a uniquely attributable backend session without credential disclosure | Does not grant live or gate credit |
| Missing or ambiguous linkage | Session cannot be uniquely tied to selected sidecar/backend, or pool reuse obscures attribution | No positive linkage observation; checkpoint stays pending | Bounded, secret-safe blocker and nonzero collector exit |
| Drift or sensitive output | Wrong identity/version/image/profile, replaced pod, secret-shaped diagnostics, or invalid mode | No positive partial observation or acceptance | Fail closed before archive promotion; preserve prior immutable files |

</frozen-after-approval>

## Code Map

- `tools/verify-access-telemetry-c1.ps1` — literal C1.16/PG2 dispatch, bounded kubectl transport, neutral immutable packet; reuse unchanged unless a verified defect requires a narrow fix.
- `tools/access-telemetry-c1-component-backend.ps1` — selected Component, loaded Dapr metadata, image and read-only PostgreSQL identity capture; its `connectionLinkage: not-evaluated` is deliberate.
- `tests/tooling/access_telemetry_c1/gate_c1_16_test.py` — 19 focused PG2 and historical fixtures; extend only for affected capture behavior.
- `deploy/kubernetes/base/dapr/access-telemetry-store.yaml`, `deploy/kubernetes/base/access-telemetry-postgresql.yaml`, `deploy/kubernetes/base/access-telemetry-deployments.yaml` — exact Component reference, backend Service/StatefulSet and sidecar selectors; do not alter deployment state.
- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`, `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` — registered checkpoint and status; reconcile only after evidence and independent disposition.

## Tasks & Acceptance

**Execution:**
- [x] `tools/verify-access-telemetry-c1-linkage.ps1` — implement bounded secret-safe, read-only attribution using a unique absent synthetic state key and selected PostgreSQL session identity; retain source/command hashes and fail closed on ambiguity, without changing the neutral C1.16 producer result.
- [x] `tests/tooling/access_telemetry_c1/linkage_test.py` — prove complete attribution and denied, stale, duplicate, malformed, timeout, secret, wrong-profile, and changing-pod paths with no target call on invalid inputs.
- [x] `docs/operations/access-telemetry-adapter-production.md` — document exact linkage command, required scope, archive and reviewer handoff, plus restrictive interpretation of all receipts.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md` — record the offline linkage support, exact checks and pending live prerequisites without changing the checkpoint or claiming review/acceptance.

**Acceptance Criteria:**
- Given a complete synthetic exact-PG2 scenario, when the linkage collector runs, then it emits a unique immutable, secret-safe neutral packet with bounded source and command hashes and an independently attributable read/session correlation.
- Given incomplete, mismatched, stale or ambiguous observations, when collection runs, then it exits nonzero without positive linkage or gate credit; invalid profile/mode fails before target calls or directory creation.
- Given offline success, when the story is updated, then C1.16 live capture, external archive, independent review and Production/security gates remain pending.

## Implementation Notes

- Read-only preflight on 2026-10-05 used the configured `jpiquot@local` context. The active kubeconfig points to `https://192.168.1.30:6443`; its `hexalith-memories` PostgreSQL StatefulSet is running `postgres:18.4-trixie` at image digest `3a82e1f56c8f0f5616a11103ac3d47e632c3938698946a7ad26da0df1334744a`, so this target is not eligible for exact-PG2 C1.16 capture. No capture or cluster mutation occurred. The example `/approved-evidence` archive path is absent locally.

## Spec Change Log

- 2026-10-06: The full C1 suite exposed a baseline stale count assertion in `runtime_control_plane_identity_test.py`: it required 24 unregistered gates while the unchanged epic context records 23 after C1.16 registration. Corrected the assertion to the current exact 23-gate restriction; all Production and historical acceptance checks remain intact. The same guard exposed missing historical packet/review references in the baseline context summary; restored only their existing tracked Story 27.21 paths and hashes, without changing historical evidence or acceptance.

## Review Triage Log

| ID | Lens / location | Verdict | Route | Evidence and disposition |
| :-- | :-- | :-- | :-- | :-- |
| B1 | Blind / HTTP probe | high | patch | A response-supplied transport marker can produce observed evidence after failed transport. Require unforgeable transport status and reject every response body, including blank lines and truncation. |
| B2 | Blind / credential validation | high | patch | The conditional treats grep execution errors as a clean token. Fail closed on utility or validation execution failure before the HTTP request. |
| B3 | Blind / metadata request | high | patch | The reused helper follows redirects and proxy settings with its custom token header. Restrict the new collector's metadata invocation; preserve the historical producer and helper bytes. |
| B4 | Blind / PostgreSQL environment | high | patch | libpq hostaddr can select TCP despite an explicit socket host. Clear inherited PGHOSTADDR before the new collector's psql observation. |
| B5 | Blind / archive path | medium | patch | A file occupying the approved directory permits all calls before output failure. Reject this demonstrated invalid archive state before contact. |
| B6 | Blind / kubeconfig context binding | high | defer | Context-name trust already underlies the existing producers. The collector does not authenticate an operator authorization reference or freeze kubeconfig mapping. Platform Operations must bind and protect the actual endpoint/trust mapping in independently retained target authority before any live use; no such use is authorized here. |
| B7 | Blind / attribution label | medium | patch | Neutral fields and pending disposition prevent gate acceptance, but the attribution string describes exclusivity more conclusively than the collector establishes. Label the candidate correlation as awaiting independent exclusive-window verification. |
| B8 | Blind / session incarnation | high | patch | A session preceding the selected Dapr incarnation passes current ordering checks. Reject sessions predating the selected sidecar/backend incarnation outside the documented clock tolerance. |
| B9 | Blind / command hash handoff | medium | patch | The raw command hash commits an omitted random key and cannot be independently recomputed. Use a documented normalized template hash for the private challenge substitutions, retaining the command ledger shape. |
| B10 | Blind / documented utilities | low | patch | Metadata invokes wget, which is absent from the prerequisite list. Document the restricted metadata client's required capabilities and failure behavior. |
| E1 | Edge / HTTP probe | high | patch | Independent offline reproduction accepted a spoofed exit marker followed by truncated newline data with nc exit 1. Same framing defect as B1. |
| E2 | Edge / token validation | high | patch | An executable grep returning 127 still led to observed evidence. Same utility-error defect as B2. |
| E3 | Edge / metadata request | high | patch | Two synthetic localhost endpoints demonstrated token forwarding on HTTP 302. Same new-invocation defect as B3. |
| E4 | Edge / helper loading | high | patch | Hash verification and dot-sourcing perform separate reads, so concurrent replacement can execute unchecked bytes. Verify and execute a single bounded immutable helper-byte snapshot. |
| E5 | Edge / incomplete-observation claim | high | patch | The failed-transport marker bypass contradicts failure closure; this is the same reproduced B1/E1 defect, retained as a separate finding row. |
| V1 | Verification / challenge interval | medium | patch | Pre-verified mutation removed interval checks while all 16 tests passed. Add advancing activity before/after the allowed interval, asserting blocked/null/nonzero results. |
| V2 | Verification / authorization expiry | high | patch | Pre-verified mutation removed the scope deadline while all 16 tests passed, allowing a delayed command to run past authority. Add deadline termination evidence during a running observation. |
| V3 | Verification / emitted SQL contract | medium | defer | Synthetic JSON does not execute the emitted SQL; an alias mutation evades the fixture. The expressly synthetic preparation does not supply a PostgreSQL infrastructure lane. Deployment Adapter Developer must execute the unchanged query contract in an isolated PostgreSQL 18.6 environment before live collection. |

The sixteen `patch` findings were implemented without changing the frozen intent, existing producer/helper or approved deployment inputs. The edge-review follow-up reproduced the original bypasses against the fixes and confirmed E1–E5 addressed. B6 and V3 remain separately owned prerequisites in the deferred-work ledger and runbook; they prohibit live collection until satisfied. Final fixture verification is recorded below.

## Design Notes

The separate collector should bracket one authenticated, read-only Dapr state GET for a generated absent synthetic key with bounded PostgreSQL session observations. Project only selected `pg_stat_activity` identity/timestamp fields and `pg_stat_ssl` status, never SQL/query text or the key. Require an exact selected pod IP, approved role/database, TLS session and a unique session whose activity advances within the challenge interval; any concurrent or unprovable attribution produces a blocker. A neutral collector receipt is candidate evidence for later independent review, not a C1.16 disposition.

## Verification

**Commands:**
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'linkage_test.py' -v` — new positive and denial fixtures pass without skips.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` — all C1 fixtures pass, with no skips.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-22-component-and-backend-identity` — one checked story.
- `git diff --check` — no whitespace errors.

## Implementation Verification

The root reviewed the complete tracked/untracked diff and actual review patches against the approved scope. All four offline preparation tasks are complete. The complete attribution, ambiguous/missing session, and drift/sensitive-output matrix rows ran and passed in the final 26-method linkage suite (274.195 seconds, zero failures/errors/skips); raw log `/tmp/story-27-22-final-linkage-tests.log`. Added regressions execute the real request shell for spoofed transport status, every body byte, missing/failing validators, redirects/proxies, and inherited PostgreSQL environment; helper snapshot, command reconstruction, container/session birth, challenge interval and running-command authorization deadline checks also pass. Live C1.16 capture, external archive and independent disposition remain pending.

The initial review-patched focused run exercised 26 methods in 252.126 seconds and found two missing-grep fixture subcase failures: removing the outer PATH stopped the dotnet-based PowerShell launcher before collector execution. Restricting PATH only inside the request shell corrected the fixture; the four missing/failing-validator phases then passed in 11.852 seconds, and the final complete linkage run passed. The root interrupted its first broad run before linkage because discovery had imported that faulty fixture, then restarted on corrected bytes. Neither run is represented as a successful final broad receipt. Logs: `/tmp/story-27-22-linkage-review-fixes.log`, `/tmp/story-27-22-linkage-validator-final.log`, `/tmp/story-27-22-final-all-c1-tests.log`.

Final verified SHA-256 `fa80a342753a547c12bd824a80154ad348110777d71987022b2f52bd7624fa45` — `tools/verify-access-telemetry-c1-linkage.ps1`.

Final verified SHA-256 `4dd921d0e1a095c8703c52f55e89b763c8687f65485e5c1358c9b36ea09ef987` — `tests/tooling/access_telemetry_c1/linkage_test.py`.

Final root-owned full C1 verification passed all 85 methods in 1075.938 seconds, zero failures/errors/skips, using the exact `*_test.py` command above; raw log `/tmp/story-27-22-final-all-c1-tests-v2.log`. This includes historical and PG2 C1.16 capture, all 26 linkage methods, and the corrected historical-acceptance/Production restriction guard. The one-story slice guard, PowerShell parser and `git diff --check` also passed. Frozen intent, original producers and approved deployment inputs remain unchanged; final source hashes include the EOF formatting correction recorded below.

## Offline Spec Completion

Completion applies to the approved offline preparation only. Story 27.22 and its sprint row stay `in-progress`: the live C1.16 checkpoint and operator tasks remain pending. The generic workflow review-status synchronization does not override that human-owned checkpoint or the repository phase-ledger evidence rule. No independent live review, other-gate or Production credit is claimed.

## File Scope

Allowed to modify:

- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `docs/operations/access-telemetry-adapter-production.md`
- `tests/tooling/access_telemetry_c1/linkage_test.py`
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`
- `tools/verify-access-telemetry-c1-linkage.ps1`

Read/verify only:

- `tools/verify-access-telemetry-c1.ps1`
- `tools/access-telemetry-c1-component-backend.ps1`
- `deploy/**`

## File List

- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `docs/operations/access-telemetry-adapter-production.md`
- `tests/tooling/access_telemetry_c1/linkage_test.py`
- `tests/tooling/access_telemetry_c1/runtime_control_plane_identity_test.py`
- `tools/verify-access-telemetry-c1-linkage.ps1`

## Cross-Tenant Negative Evidence

**Surfaces:** Approved operator context/namespace/workload scope, selected pod IP, runtime role/database, session attribution and secret-safe evidence output.

**Tests:** `test_scope_and_source_mismatches_precede_calls_and_directory_creation`, `test_wrong_ip_role_database_tls_active_and_timestamp_fields_block`, `test_wrong_images_and_component_scope_block_before_challenge`, `test_secret_shaped_stdout_stderr_and_decoded_fields_are_not_retained`.

**Command:** `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'linkage_test.py' -v`.

**Result:** 26 test methods passed in 274.195 seconds, zero failures/errors/skips; `/tmp/story-27-22-final-linkage-tests.log`. Denials have nonzero exits and no positive observations; invalid scope precedes calls/output. This offline evidence grants no tenant-isolation gate or live acceptance credit.

## Change Log

The phase ledger is adopted at final handoff, with the current runner-derived discovery as its baseline. This adoption is late; it does not pretend the baseline was captured before implementation. Earlier count deltas are not reconstructed or invented. The baseline includes the 26 linkage methods already implemented and reviewed; the original 16-method and final 26-method execution receipts above retain the actual earlier observations. Future phase deltas start at this adoption point.

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-10-06 | create-story | Administrator build workflow adopts the current offline spec into the phase ledger; no earlier delta is inferred. | Current adoption baseline 85 C1 test methods; phase delta +0, cumulative delta +0. Discovery: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; print(unittest.TestLoader().discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases())"` returned 85. | matched 9/9 against `109e527ba36ebf27e2e81d9f458718ff22f60a72`; complete tracked/untracked diff `/tmp/story-27-22-final-review.diff`; no exclusions. |
| 2026-10-06 | dev-story | Completed collector, denial fixtures, runbook and pending live handoff before adoption; all code and tests are included in the adopted baseline. | Post-adoption phase delta +0, cumulative delta +0; 85 -> 85 C1 test methods. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed 85 methods in 1075.938 seconds, zero skips. | matched 9/9; same Git baseline and complete tracked/untracked diff; no exclusions. |
| 2026-10-06 | code-review | Three independent review lenses completed; sixteen patch findings addressed, two live-use prerequisites deferred; edge reproductions verified the fixes. All behavioral review patches predate ledger adoption; the final EOF-only correction adds +0 methods and passed the source-hash subset. | Post-adoption phase delta +0, cumulative delta +0; 85 -> 85 C1 test methods. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` passed 85 methods; final discovery and raw receipts are recorded above; linkage lane 26 passed, zero skips. | matched 9/9; root inspected the full diff and actual patches; frozen intent, original producers and approved deployment inputs preserved; no exclusions. |

Final ownership validation: `python3 tools/check-story-review-readiness.py --story-key spec-27-22-component-and-backend-identity --changed-files-file /tmp/story-27-22-staged-files.txt --derive-cumulative` ran at `review` and returned `C1: all 9 changed paths are declared.` and `Story review readiness validation passed.` The file-scope guard passed all nine paths. Commitlint passed the draft. The automatic tenant-evidence path matcher is a no-op for the new collector filename; its explicit attached evidence schema was validated directly and the named denial tests passed. No bypass or scope override was used.

The staged whitespace check exposed one trailing blank line in the formerly untracked collector. Removed only that final CRLF after the full suite passed; no executable content changed. Final source-hash binding is rechecked with the complete-attribution, private-command reconstruction and source/scope denial methods below.

Final source-byte check: `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 PYTHONPATH=tests/tooling/access_telemetry_c1 python3 -m unittest linkage_test.ConnectionLinkageTests.test_complete_attribution_emits_unique_immutable_neutral_packets linkage_test.ConnectionLinkageTests.test_private_challenge_command_hash_is_reconstructable linkage_test.ConnectionLinkageTests.test_scope_and_source_mismatches_precede_calls_and_directory_creation -v` passed all 3 selected methods in 26.343 seconds, zero failures/errors/skips; `/tmp/story-27-22-final-source-hash-tests.log`. These are a subset of the unchanged 85-method discovery, not an additional method count. Final staged whitespace check passes.

### 27-22-component-and-backend-identity.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`. This is earlier evidence, not a second plan.

# Story 27.22: Component and backend identity

One reviewed owner for C1.16. Exact PG2 identity and independent full-set
connection linkage are accepted for the captured 2026-10-06 window. Repository
changes and completion records are complete; other gates remain held.

## Story

As a Deployment Adapter Developer,
I want one independently attributable component/backend identity capture on PG-ONPREM-2,
So that an independent reviewer can assess C1.16 without another gate being inferred.

## Acceptance Criteria

1. **Given** a separately authorized eligible target on exact approved PG2 bytes,
   **when** the literal producer below runs, **then** it emits a new immutable,
   secret-safe packet of stable selected Component/API/settings/reference identity,
   loaded component capability advertisements, exact PostgreSQL/Dapr images, and
   actual PostgreSQL 18.6 / 180006 with read-only `peer:postgres` local identity.
2. **Given** missing, malformed, stale, replaced, wrong-profile, wrong-version,
   wrong-image or secret-bearing observations, **when** capture runs, **then** it
   exits nonzero with no positive partial observations; invalid mode/profile and
   source drift are refused before target calls, and invalid modes create no directory.
3. **Given** a complete capture, **when** its result is recorded, **then**
   `gateStatus`, `componentBehavior`, `productionLifecycleWrites` and
   `connectionLinkage` remain `not-evaluated`, with `productionGatePassed: false`.
   Independent evidence must link Dapr's connection to the observed backend;
   selected secret references and a local peer query alone cannot establish linkage.
4. **Given** historical PG1 capture or a successful fixture, **when** reviewed,
   **then** it grants no PG2, independent acceptance, behavioral, security,
   Production activation, Story 27.4 advancement or A41 credit. PG1 C1.16 remains
   explicit historical opt-in; legacy C1.15/PG1 behavior is retained unchanged.

## Profile and Capture Contract

| Field | Required identity |
| :---- | :---------------- |
| Profile alias / canonical SHA-256 | `PG-ONPREM-2` / `7f9f69322353cb22ec1254f1d486ee12337c9a9d579dbc80d6d842d32b339efe` |
| Context / namespace | `jpiquot@local` / `hexalith-memories`; actual eligible-target authority must be supplied independently |
| PostgreSQL | Exact authenticated 18.6 index or linux/amd64 child in the approved canonical identity; actual 18.6 / 180006 / `peer:postgres` |
| Dapr | Exact authenticated 1.18.1 index or linux/amd64 child; advertised `state.postgresql/v2` component identity |
| Repository inactive defaults at adoption | Offline renders retain Production writes disabled, lifecycle/clock replicas zero, qualification gate disabled and Lease released |

The inactive defaults above are repository observations, not observed live capture
state. Capture requires an independently authorized eligible running lifecycle
workload. This read-only producer grants no scaling/enablement authority and
does not evaluate live Production write state or Dapr-to-backend linkage.

## Tasks

- [x] Adopt exact approved PG2 and preserve historical profile/evidence identities.
- [x] Make literal C1.16/PG2 callable with bounded immutable/redacted provenance;
  preserve historical opt-in and reject invalid mode/profile before calls/output.
- [x] Execute complete, denied, missing, malformed, drift, secret, timeout,
  version/image/peer and immutability fixtures; run the one-file slice guard.
- [x] Prepare a separate bounded, read-only linkage candidate collector and offline
  attribution/denial fixtures; preserve the neutral producer and pending checkpoint.
- [x] Obtain separately scoped target authorization, an external archive,
  protected runtime credential access and a named independent reviewer before contact.
- [x] Capture actual eligible-target evidence and independently prove connection
  linkage without reading/exporting credentials or mutating tenant data.
- [x] Retain independent disposition and durable archive receipts; record pending
  work honestly until the single C1.16 capture outcome is independently accepted.

## Checkpoint

| Checkpoint | Owner | Evidence command or artifact | Review state | Completion state |
| :--------- | :---- | :--------------------------- | :----------- | :--------------- |
| C1.16 | Deployment Adapter Developer | [Independent accepted identity and full-set linkage](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/independent-c1.16-accepted-disposition.json) | accepted 2026-10-06; captured window only; canonical single-session refusal preserved | completed 2026-10-06 |

The external evidence directory is an operator input, not an existing authorized
location. Source/configuration adoption and registration grant no target contact.
The producer is read-only; no Lease acquisition, qualification enablement,
application scaling or tenant data mutation is authorized by this story.

## Dev Notes

### Historical Context Classification

| Influence | Classification | Permitted use |
| :-------- | :------------- | :------------ |
| Approved 2026-08-03 one-gate allocation and 2026-08-01 Annex A | historical-reference-only | C1.16 gate identifier, Deployment Adapter Developer role and component/backend observation only; no bundled story shape. |
| D1-D4 and exact PG2 candidate | historical-reference-only | Approved identity and one registration transaction only. |
| Broad Stories 27.3/27.4 and withdrawn 27.5/27.6 | anti-template | Historical provenance only; no bundled tasks, scope or completion shape. |
| C1.16 capture preparation | current-narrow-pattern | Re-verified bounded Component/backend collection, safe immutable envelope and offline failure fixtures only. |
| Story 27.21 C1.15 command and accepted packet | historical-reference-only | Preserve its literal historical intent and acceptance; no successor profile credit. |

### Slice Proof

One gate, one observation outcome, one accountable role, one callable literal
command and one independent review/completion pair. The twenty-three other held
gates stay unregistered. No predecessor assembler or other gate is discharged.

### Epic AC Verification

Verified 2026-10-04 against `5b43fe2f8a0f04dc021921a077dff1a573c2ce5e`
and the approved adoption worktree before this registration.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| "C1.16 — component/backend identity" | Location | `rg -n -F 'C1.16 — component/backend identity' _bmad-output/initiative-memories/sprint-change-proposal-2026-08-03.md` | Approved one-gate allocation to Deployment Adapter Developer. | confirmed |
| "The remaining twenty-four running-target C1 gates are held without a registered story owner." | Quantitative/existence | `rg -n -F 'The remaining twenty-four running-target C1 gates are held without a registered story owner.' _bmad-output/initiative-memories/archive-v6/epics.md`; exact story-file/sprint registration audit | Creation-time source claim described 24 held definitions. Current registration adds only Story 27.22/C1.16, leaving 23 held; dated correction is appended at the source claim. | corrected |
| "Story 27.21 is currently the only registered successor and is `in-progress`" | Existence/behavior | `rg -n 'Story 27.21 is currently the only registered successor' _bmad-output/initiative-memories/archive-v6/epics.md`; `rg -n '27-21-runtime-and-control-plane-identity|27-22-component-and-backend-identity' _bmad-output/initiative-memories/archive-v6/sprint-status.yaml`; independent C1.15 review receipt linked from `epic-27-context.md` | Creation-time epic claim was stale: sprint state already recorded Story 27.21 done for historical C1.15. Current registration adds only checked Story 27.22/backlog; dated epic correction preserves original commands/intent. | corrected |
| "Registration and producer existence never enable Production lifecycle writes or close A41." | Configuration/behavior | `kubectl kustomize deploy/kubernetes/overlays/production`; `kubectl kustomize deploy/kubernetes/overlays/qualification`; focused neutral successor packet tests in `/tmp/pg2-c1-matrix-tests.log` | Current offline observations: Production disabled; lifecycle/clock replicas zero; qualification gate disabled, Lease released, reporter suspended; neutral capture grants no write or closure credit. | confirmed |

### Tenant and Privacy Evidence

Changed surfaces: literal profile dispatch, C1.16 selected Component/reference and
pod/server projections, exact PostgreSQL/Dapr pins and source/configuration hashes.
No tenant marker, tenant routing, data payload or storage mutation is introduced.
Focused `test_component_missing_duplicate_wrong_type_and_conflicting_identity_block`
covers wrong namespace/app scope and connection references; successor mismatch
fixtures reject old/wrong images, versions and peers without positive partials.
`test_opt_in_and_exact_gate_profile_denials_precede_calls_and_directory_creation`
proves zero dependency calls for invalid invocation. Physical tenant isolation
remains another held gate requiring live independently authenticated denial evidence.

## Verification

- Implementation-stage C1 focused matrix: 6 tests passed, zero failures/errors/skips, raw log
  `/tmp/pg2-c1-matrix-tests.log` (includes historical capture and legacy lowercase C1.15).
- Implementation-stage full C1 suite and scope guard receipts are recorded in the
  [adoption record](../../../c1-security-prerequisites-2026-10-04/adoption.md).
- Final review-patched C1.16 module: 19 passed; lifecycle: 79 passed; CI inventory:
  67 passed, zero failures/errors/skips. The
  [final review receipt](../../../c1-security-prerequisites-2026-10-04/parent-final-review-verification-evidence.json)
  retains exact commands, current source hashes and raw logs. Scope remains one
  backlog owner; no live completion or additional gate acceptance is inferred.

## Outstanding Operator Prerequisites

| Owner | Missing input | Consequence | Reopen trigger |
| :---- | :------------ | :---------- | :------------- |
| Deployment Adapter Developer / Platform Operations | Scoped eligible-target authorization, protected credential access and external archive | No live contact/capture. | Explicit scope and configured target/archive exist. |
| Deployment Adapter Developer / independent reviewer | Actual Dapr-to-backend linkage proof and reviewer assignment | C1.16 remains pending / not complete. | Independently attributable connection evidence and accepted immutable capture. |
| Platform Operations | Approved actual API endpoint/trust fingerprint and protected kubeconfig mapping | Context-name scope alone does not authorize live contact. | Retrievable authority binds and protects the selected target throughout observation. |
| Deployment Adapter Developer | Executed session SQL contract against isolated PostgreSQL 18.6 | Synthetic JSON does not prove the emitted SQL contract; live use remains prohibited. | Same-version execution proves exact fields, role/database, timestamps and TLS shapes without tenant records. |
| Security / qualification owners | Fresh same-hash security/operations dispositions and other gate evidence | Production, Story 27.4 completion and A41 remain blocked. | Their separately owned required gates and approvals pass. |

## Offline linkage preparation — 2026-10-06

Added `tools/verify-access-telemetry-c1-linkage.ps1` and
`tests/tooling/access_telemetry_c1/linkage_test.py` under the approved offline
preparation scope. The separate collector requires exact PG2, a bounded operator
scope receipt, approved source/application image hashes, a selected lifecycle pod,
an external archive binding and a named independent reviewer. It brackets one
authenticated strong GET for a random absent synthetic key with read-only selected
PostgreSQL session/TLS observations, requiring one stable candidate session
whose activity advances within the challenge interval. It rechecks Component,
pod UID/IP, images and container incarnation before emitting positive observations.
The existing C1.16 producer and historical PG1 evidence remain unchanged.

The command, scope schema and archive/reviewer handoff are documented in the
[production appendix](../../../../../docs/operations/access-telemetry-adapter-production.md#separate-c116-connection-linkage-candidate).
Timestamp correlation alone cannot exclude hidden sequential pool reuse. The
operator must supply independently retained evidence of an exclusive read window;
the reviewer must verify that evidence and the immutable identity and linkage
receipts together. Missing or unprovable attribution remains a blocker. The packet
retains `connectionLinkage`, `componentBehavior`, `productionLifecycleWrites` and
`gateStatus` as `not-evaluated`, `productionGatePassed: false`, and independent
disposition `pending`, including after complete offline fixtures.

Changed attribution surfaces are the selected pod IP, runtime role/database, TLS
session identity/timestamps and Dapr absent-key GET. Focused
`test_scope_and_source_mismatches_precede_calls_and_directory_creation`,
`test_wrong_ip_role_database_tls_active_and_timestamp_fields_block`, and
`test_wrong_images_and_component_scope_block_before_challenge` attach negative
evidence for cross-namespace, wrong workload scope, another pod IP, wrong runtime
role and another database. These fixtures grant no physical tenant-isolation gate
credit and introduce no tenant-data writes or record exports.

Verification receipts for this offline preparation:

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'linkage_test.py' -v` — final review-patched run: 26 passed, zero failures/errors/skips in 274.195 seconds; raw log `/tmp/story-27-22-final-linkage-tests.log`.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p '*_test.py' -v` — final full C1 run: 85 passed, zero failures/errors/skips in 1075.938 seconds; raw log `/tmp/story-27-22-final-all-c1-tests-v2.log`.
- `python3 tools/check-story-slice-scope.py --require-record --story-key 27-22-component-and-backend-identity` — one checked story.
- `git diff --check` — passed with no whitespace errors.
- PowerShell parser — passed; final source hashes and the frozen intent were checked, with original producers and approved deployment inputs unchanged.

No live collection ran. The configured target's 2026-10-05 preflight observed
PostgreSQL 18.4, so it remains ineligible for PostgreSQL 18.6 / 180006 exact-PG2
capture. `/approved-evidence` remains an absent example path. An eligible target,
separately scoped contact authority, protected runtime credential access, external
archive, independent exclusive-window evidence, actual endpoint/trust binding,
isolated same-version SQL-contract execution and named reviewer remain required
before live collection. The two additional review prerequisites are recorded in
the [deferred-work ledger](../../../deferred-work.md). The C1.16 checkpoint remains pending / not complete;
C1.17, other C1 gates, security, Production, Story 27.4 and A41 receive no credit.

## Remaining qualification prerequisites — dated 2026-10-04

Exact PG2 repository adoption is implemented; earlier pending exact-byte/adoption
claims in the earlier prerequisite proposal documents are historical. An accepted OCI index does
not observe actual execution platform; that qualification remains held under
C1.17 / the unregistered Story 27.23 draft and earns no credit from C1.16.

Deployment Adapter Developer owns a separately scoped, unregistered future PG2
C1.15 producer/review prerequisite. Current `C1.15/PG-ONPREM-2` remains rejected
before target calls/output-directory creation; Story 27.21 and its accepted PG1
packet remain historical. Reopen requires approved executable producer/source
changes, nonzero positive/negative fixtures, separately authorized same-PG2 live
capture and a retrievable independently reviewed disposition. Generic C0 runtime
observations cannot substitute for that renewal.

Inherited in-Pod restart/container-incarnation and remote metadata-response
buffering limitations remain pending maintenance, owned by Deployment Adapter
Developer. No fixes or changes to historical ledger entries are claimed. The
[current handoff](../../../c1-security-prerequisites-2026-10-04/implementation-handoff.md#remaining-qualification-prerequisites--dated-2026-10-04)
records concrete owner/consequence/reopen evidence for all four prerequisites.
No new story registration, live qualification, Production or A41 credit is granted.

## Isolated V3 SQL execution — 2026-10-06

Implemented the separate disposable local lane in
`tests/tooling/access_telemetry_c1_sql_contract/linkage_sql_contract_test.py` and
its command in the production appendix. It uses only the approved linux/amd64
PostgreSQL child, actual 18.6 / 180006, deployment-derived runtime-role/database
bootstrap and `peer:postgres` mapping, and local service-DNS CA/TLS identity.
No collector/deployment bytes or historical receipts changed; no Kubernetes,
real credentials, tenant records or live workload were contacted.

`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -v`
exited **1**: 10 test methods, 9 passed, 1 failed, zero errors/skips in 23.600
seconds. The valid idle TLS runtime session returned `clientAddr: 172.18.0.3/32`
from emitted `a.client_addr::text`, while the existing validator requires selected
pod IP `172.18.0.3`; denial was `session-identity-or-tls-invalid`. Missing/duplicate
sessions, wrong runtime role/database, wrong observer database, non-TLS, DNS
mismatch, alias mutation, missing prerequisite and timeout cleanup checks ran.
These denials do not independently isolate all identity predicates while the
valid address contract is broken. A separately labelled temporary-copy
`host(a.client_addr)` diagnostic passed the full unchanged validation and returned
`172.18.0.3`; it is correction proof only, with no V3 closure.

Bounded local evidence:

- Receipt `/tmp/c1-sql-receipt-hmkwj_j_/receipt.json`, SHA-256 `f8b61d24ae5e324477f7ecc95d3dd4876e49e366a062731a1fb977980b61b168`; `status: failed`, `cleanupErrors: []`, `privateWorkspaceRemoved: true`.
- Unchanged SQL raw result `/tmp/c1-sql-receipt-hmkwj_j_/psql-6.json`; temporary diagnostic `/tmp/c1-sql-receipt-hmkwj_j_/psql-4.json`; each hash is bound in the receipt.
- Raw runner log `/tmp/story-27-22-sql-contract-final-v2.log`, SHA-256 `79efbe42cea6b790b574dbac793a75ed3e7e58f47da79adebc3e50c4d57c7486`.

The receipt binds source/test/query hashes, image/server identity, emitted and
executed arguments, raw-log hashes, test outcomes and cleanup. All uniquely owned
containers/network and private setup files were removed; local `/tmp` receipts
are not a durable external archive or independent acceptance.

**V3 remains open.** Owner: Deployment Adapter Developer. Consequence: the valid
emitted-query contract cannot pass, so live linkage collection remains prohibited.
Reopen trigger: separately authorized collector correction, a complete no-skip
successful integration run and independent review. B6 actual endpoint/trust and
protected context authority remain open, together with all eligible-target,
credential, exclusive-window, archive and reviewer prerequisites. Story 27.22
remains in-progress, C1.16 pending / not complete, and neutral packet fields,
other gates, Production, Story 27.4 and A41 receive no credit.

### Authorized V3 correction execution — 2026-10-06

The user explicitly approved "Approve the collector fix and finish verification"
after the real failure and temporary diagnostic. Changed only the emitted client
address projection to `host(a.client_addr) AS "clientAddr"`; existing validation,
transport and neutral packet fields remain unchanged. The former temporary
correction diagnostic is now a regression restoring the old projection in a
private source copy and asserting its real `/32` rejection.

The integration command above now exits **0**: 10/10 test methods passed, zero
failures/errors/skips in 25.468 seconds. Receipt
`/tmp/c1-sql-receipt-gylthuxh/receipt.json`, SHA-256
`12b08a9a9030c8b6d5ddec3437d44132127ceaea96fe42f3bd4f9c8e2050aaa3`, binds
actual 18.6 / 180006, local `peer:postgres`, valid idle TLS runtime identity,
source/query/test/command hashes, raw results, all ten test outcomes and clean
owned-resource removal. Valid raw result is `psql-6.json`; old-projection
regression is `psql-4.json`, with both hashes receipt-bound. Runner log
`/tmp/story-27-22-sql-contract-corrected.log`, SHA-256
`5e41e6c86996b89f7c0227dc8281ec7fbdef4e2b2cf4276eb2962a7b53362e1f`.

This supersedes the source-correction blocker above; V3 closure remains pending
parent independent review of the successful execution and focused regressions.
All B6/live prerequisites, Story 27.22 in-progress, pending C1.16 checkpoint and
neutral/no-other-credit interpretation remain unchanged.

Focused existing regression verification:
`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'linkage_test.py' -v`
exited 0, 26/26 test methods passed, zero failures/errors/skips in 280.057 seconds.
Raw log `/tmp/story-27-22-linkage-corrected.log`, SHA-256 `446f925434011a2bcb5b6023a99d1604ece8d14fd89e743df12e84bef698939f`.
The unchanged complete C1 discovery still contains 85 methods; this focused lane
is its 26-method linkage subset. Slice, six-file scope, review-readiness,
PowerShell parser and `git diff --check` checks all passed. These are development
receipts; parent independent review still owns V3 disposition.

## Reviewed isolated V3 disposition — 2026-10-06

**V3 is closed for the isolated SQL-contract prerequisite only.** The three
independent build review layers completed; all 14 findings were recorded and
resolved through nine concrete harness corrections. The verification reviewer
independently rechecked the corrected receipt/cleanup boundaries: 9/9 harness
methods passed, with no remaining blocker. Parent final verification ran
`PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -v`: exit 0, **19/19 test methods**, zero failures/errors/skips in 26.289
seconds (10 real PostgreSQL methods and 9 harness regressions). The unchanged
focused linkage lane also passed 26/26 in 280.057 seconds.

Final receipt `/tmp/c1-sql-receipt-3bd_gjy6/receipt.json`, SHA-256 `c42eb91b0b356cee4135c8da8b2289e07469a93b289eae8aa87425f226ac52b9`, binds all 19 expected
and executed outcomes, current collector/helper/deployment/test hashes, emitted
SQL and command hashes, real raw results, exact approved linux/amd64 child, actual
18.6 / 180006, local `peer:postgres`, runtime role/database, UTC ordering and TLS.
Parent checked every source/query/raw-log hash, neutral packet fields, private
workspace removal and absence of uniquely labelled owned containers/network.
Final runner log `/tmp/story-27-22-parent-final-sql.log`, SHA-256 `32482e58654fba8683843c39b4892dd6673c260a38e0233907cdeffb1978a111`. Focused regression log
`/tmp/story-27-22-linkage-corrected.log`, SHA-256 `446f925434011a2bcb5b6023a99d1604ece8d14fd89e743df12e84bef698939f`. Local receipts
remain local evidence, not an external archive or independent live acceptance.

This dated disposition supersedes only the isolated-SQL row in Outstanding
Operator Prerequisites and the earlier V3 pending/blocker statements. Original
entries and failure receipts remain historical. Owner: Deployment Adapter
Developer; re-execute and review this lane if approved source/query/profile
identity changes. B6 actual endpoint/trust authority and protected configuration,
eligible target, protected runtime credentials, exclusive-window evidence,
external archive and named live reviewer remain open. **Story 27.22 stays
in-progress; C1.16 stays pending / not complete.** No live contact, Dapr linkage,
other-gate, Production, Story 27.4 or A41 credit is granted.

## File Scope

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-3.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`

- `tools/access-telemetry-c1-component-backend.ps1`
- `tests/tooling/access_telemetry_c1/gate_c1_16_test.py`
- `tests/tooling/access_telemetry_c1/linkage_test.py`

- `docs/operations/access-telemetry-adapter-production.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`

## File List

- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-27-22-component-and-backend-identity-3.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`
- `_bmad-output/initiative-memories/deferred-work.md`

- `tools/access-telemetry-c1-component-backend.ps1`
- `tests/tooling/access_telemetry_c1/gate_c1_16_test.py`
- `tests/tooling/access_telemetry_c1/linkage_test.py`
- `docs/operations/access-telemetry-adapter-production.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-27-context.md`

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :--- | :--- | :--- | :--- |
| 2026-10-06 | create-story | Root adopts the canonical phase ledger for this live-capture continuation against current full HEAD; earlier committed implementation deltas are historical and are not reconstructed. | C1 85 -> 85; SQL contract 19 -> 19 test methods; adoption phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Discovery only. | matched 2/2 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; this story and spec3. Operator records/proposals are outside Git, not tracked changed-file exclusions. |
| 2026-10-06 | dev-story | Root reconciles bounded live preparation, two actual denied captures, independent blocked disposition and reviewed unapplied correction proposal; C1.16 and sprint remain in-progress. | C1 85 -> 85; SQL contract 19 -> 19 test methods; phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Four private-copy diagnostic methods and two metadata replay cases pass; these do not change repository discovery or grant live acceptance. | matched 3/3 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; File List covers the exact three changed story records. Operational evidence and proposed source patch remain outside Git. |
| 2026-10-06 | correct-course | User explicitly approves reviewed three-file ACTOR capability correction and completion of regressions, fresh V3 review, protected live capture and build review; all other restrictions persist. | C1 85 -> 85; SQL contract 19 -> 19 test methods; phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Observed immediately before/after this scope amendment, prior to code. | matched 3/3 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; three story records only. Approved source paths are allowed but unchanged. |
| 2026-10-06 | dev-story | Exact approved three-file correction applied; complete identity20/20, linkage26/26 and SQL19/19 methods pass without skips. Root verifies source/query/raw-log hashes and cleanup; live acceptance remains pending. | C1 85 -> 86 test methods, phase/cumulative delta +1; SQL contract 19 -> 19 test methods, phase/cumulative delta +0. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Source-application before85 and current discovery86 are comparable. Full execution commands and immutable logs recorded below. | matched 6/6 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; all three story records and three approved source/fixture paths. |
| 2026-10-06 | dev-story | Root verifies source-bound fresh V3 disposition, truthful neutral identities and actual HTTP500 reminder refusal, preserves failed attempts and restored controls; runtime diagnosis and independent live acceptance remain pending. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Comparable discovery observed before/after this documentation phase; passed 20/26/19 suites were not repeated. | matched 6/6 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; exact three approved source/fixture files and three story records. External evidence remains outside Git. |
| 2026-10-06 | dev-story | Root reconciles the privately observed request cancellation, genuine corrected reminder404 and independently reviewed external bounded state bridge; fresh capture is released, with acceptance pending and historical failures preserved. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Comparable discovery observed before/after these documentation edits. External8/27 cases are procedural checks outside repository discovery; no passed suite reruns. | matched 6/6 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; three approved source/fixture files and three story records. External operational evidence remains outside Git. |
| 2026-10-06 | dev-story | Root preserves independently reviewed canonical two-session refusal and restoration, reviews separate full-set observer/source/procedure and actual real-PG plus declared mocked/loader checks, and releases fresh read-only capture without weakening canonical behavior. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Before/after comparable discovery86/19; external12 real/derived,12 mocked-flow and2 loader cases are procedural evidence, not repository discovery additions. | matched 6/6 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; three approved source/fixture files and three story records. External archive/scripts remain outside Git. |
| 2026-10-06 | dev-story | Root reconciles independently accepted actual C1.16 identity/full-set linkage, all immutable command/archive/closure proof and truthful canonical limitation; completes only its checkpoint and synchronizes Story27.22 to review for full build review. | C1 86 -> 86; SQL contract 19 -> 19 test methods; phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Before/after discovery86/19; passed20/26/19 suites are retained unchanged. Frozen matrix covering tests actually passed in root audit d0843a47d2c4f53ea5dc0199daefe7695f93ec8a3d5eb87dc492e8a768f1f2e1. | matched 7/7 against frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; three approved source/fixture files and spec/canonical/deferred/sprint records. Only Story27.22 sprint row changes; external archive/scripts remain outside Git. |
| 2026-10-06 | code-review | Root completes blind, edge-case and verification-gap layers, classifies all10 claims before grouping, resolves6 documentation/ledger claims in4 patch groups and rejects4 with evidence. All original7 and new2 documentation chunks are reviewed; exact approved source bytes and frozen intent remain unchanged. Full build review disposition SHA-256 `2ccb4a78a125a34fdd71785ccd36dbd96b39c0111b2e5a4da2e9a508aaa05552`. | C1 86 -> 86; SQL contract 19 -> 19 unittest test methods; review phase delta +0 C1 / +0 SQL, cumulative story delta +1 C1 / +0 SQL. `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -c "import unittest; loader=unittest.TestLoader(); print(loader.discover('tests/tooling/access_telemetry_c1', pattern='*_test.py').countTestCases()); print(loader.discover('tests/tooling/access_telemetry_c1_sql_contract', pattern='*_test.py').countTestCases()); assert not loader.errors, loader.errors"`. Comparable before/after discoveries agree; retained identity20/20, linkage26/26 and SQL19/19 no-skip logs remain unchanged, with no repeated passed suites. | matched 9/9 against full frontmatter baseline; `git diff --name-status 8b9d87aba37a268e7490f63fb26ef7251c7b3de6 --` plus `git ls-files --others --exclude-standard`; all implementation/test/spec/canonical/deferred/sprint/runbook/epic paths declared, no exclusions. All in-scope review chunks complete before this final row and status synchronization. |


## Actual live capture and blocked disposition — 2026-10-06

The user's "do it yourself" delegated configured-target preparation, archive and
review ownership. Retrievable operator authority binds the actual API endpoint,
CA fingerprint and protected kubeconfig hash/mode. The target now runs the
approved PostgreSQL 18.6 image with actual `180006` and `peer:postgres`; the
original 400 GiB PVC UID/volume is retained. The narrow preparation addendum
aligned live `maxConns` from 64 to the unchanged approved 40. All other checked
Component settings and secret references are unchanged. Lifecycle is one Ready
replica with Enabled=false; clock is zero and Production writes remain false.
The original ingress policy was restored after both attempts, and all owned probes were removed.

Two actual producer commands exited **1**, without positive partial observations:

- `pwsh -NoLogo -NoProfile ./tools/verify-access-telemetry-c1.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -EvidenceDirectory /home/administrator/evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/identity` — `component-settings-mismatch` before alignment.
- `pwsh -NoLogo -NoProfile ./tools/verify-access-telemetry-c1.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -EvidenceDirectory /home/administrator/evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/attempt-2/identity` — `metadata-component-capabilities-mismatch` after alignment.

Actual authenticated Dapr 1.18.1 metadata advertises ETAG, TRANSACTIONAL, TTL,
KEYS_LIKE and ACTOR. The unchanged helper requires exactly the first four.
Pinned Dapr runtime source independently confirms ACTOR is appended when ETAG
and TRANSACTIONAL are available. No linkage collector or fixed-reminder GET ran;
no actor/reminder absence, session correlation or continuous exclusivity is
accepted from prospective plans. Neutral packet fields remain unchanged.

[Independent blocked disposition](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/independent-blocked-disposition-1.json), SHA-256 `d25f8a805908df98efd633a0fef0f8dd3a135182667ca7a8449491def5b55454`, verifies 203 operator inventory entries, 111 command/result ledgers, both failed packets and final controls. [Operator handoff](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/operator-blocked-handoff.json), SHA-256 `316be45a881f44bc72fc6802e3feb64d58925a13e84ef838b4cb0d0afdbee9c1`, retains the exact commands, inventories and rollback records. The archive is persistent local storage outside Git; read-only modes and fsync are recorded, without off-site or WORM claims. Image source labels are provenance, not authenticated source-build attestation.

[Reviewed three-file correction proposal](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/collector-fix-proposal/v2/scope-amendment.md) remains unapplied because the frozen capture spec prohibits repository collector changes. Its exact [patch](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T120300Z-1d9df8e4e777/collector-fix-proposal/v2/proposed.patch), SHA-256 `9085be3a099cbb6bea0ff441701ed9ebe9e6c1c44bd95f1e649e334481787d84`, passed four private-copy fixture methods, two actual-metadata offline replay cases and seven independent helper branch cases. This is diagnostic evidence only. Owner: Deployment Adapter Developer. Consequence: C1.16 remains pending. Reopen: narrowly expand the approved source/file scope, apply the reviewed correction, run affected regressions, re-execute/review V3 against the new helper hash, bind fresh sources/window and capture independently accepted live evidence.

This dated record supersedes only the fulfilled target-authority, protected-access, eligible-target, archive and reviewer-assignment prerequisites. The already reviewed V3 receipt is retained unchanged at `isolated-v3/receipt.json`; any applied helper drift reopens its re-execution/review requirement. Actual identity/linkage acceptance remains blocked. Story 27.22 and its unchanged sprint row stay in-progress. Full build review has not been entered because live capture/linkage remains incomplete; no other gate, Production, Story 27.4 or A41 credit is granted.

## Approved capability correction continuation — 2026-10-06

The user explicitly approved the retained three-file correction and completion scope. The allowed source paths are now added to File Scope; the collector prohibition is renegotiated only for that reviewed patch. Existing blocked capture and V3 receipts remain historical. Fresh affected-fixture verification, V3 source/receipt review, protected source binding, independently accepted live evidence and full build review are required before completion. No Production, other-gate, A41, dependency or Git mutation is authorized.

## Applied correction and offline verification — 2026-10-06

The exact approved patch is applied: historical PG1 retains the four-capability contract, and PG2 requires ACTOR, ETAG, KEYS_LIKE, TRANSACTIONAL and TTL. Profile/deployment/dependency bytes and neutral fields are unchanged. Complete affected modules and isolated V3 passed sequentially with zero failures/errors/skips:

- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'gate_c1_16_test.py' -v` — exit0, 20/20 methods in 374.703 seconds. Log `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/offline-verification/identity-module.log`, SHA-256 `203ef9576b50cca14de2dba02cae626c14f59746b84303cfdf1466af103c5e5b`.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1 -p 'linkage_test.py' -v` — exit0, 26/26 methods in 249.153 seconds. Log `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/offline-verification/linkage-module.log`, SHA-256 `85d9df8f8fa7d58c6e0dfd9915c5b94b28220a7f16572be266d03d8d50fab293`.
- `PYTHONDONTWRITEBYTECODE=1 PYTHONHASHSEED=0 python3 -m unittest discover -s tests/tooling/access_telemetry_c1_sql_contract -p '*_test.py' -v` — exit0, 19/19 methods in25.056 seconds (10 real PostgreSQL methods, nine harness regressions). Log `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/offline-verification/sql-contract-lane.log`, SHA-256 `eb49d9dcf0e47a12c78f821f6b4302957af20144917666a29c1acf0301c7cc58`.

Retained full V3 receipt `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/offline-verification/v3-retained/receipt.json`, SHA-256 `859968055fd93a9551fc877b6f4dfd1d01ed6ad17b86e7b5232ffbf3d3fad582`, binds the corrected helper hash `bd1ddf38f390e4e0edff2295350ae003296bd420bcb9d8ab336991f8a2babb01`, all19 expected outcomes, ten actual observations, current source/query/raw hashes, actual180006/peer:postgres/local socket and valid idle TLS session. Root independently recomputed these hashes and verified absence of uniquely labelled owned Docker containers/network. The handoff finalizer initially selected a deliberately removed transient harness-unit receipt; it was corrected without rerunning successful suites, and the full primary/nested integration receipt remains retrievable. Independent source-bound V3 disposition is still required before live contact. Fresh local protected binding exists; no target call has occurred in this run, and C1.16 remains pending until actual independently accepted capture.

## Fresh V3 review and live continuation — 2026-10-06

The corrected-source [independent V3 disposition](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/independent-v3-disposition.json), SHA-256 `76a789eaf2a84fd6a0c8e858ec4ef6912d406dae207087b9cd4a59937de91f77`, accepts only the disposable SQL contract prerequisite after all 19 outcomes, retained primary/nested receipts, source/query/raw/command hashes and owned cleanup were verified. Root binds the unchanged approved inputs and corrected helper in [fresh source binding](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/root-reviewed-source-binding.json), SHA-256 `046f7f733b5122efe70827642cc486eba80157724d2aaeffab15185fd4dc7b77`. This supersedes the preceding pending V3 review statement for these exact sources; it grants no live linkage or gate acceptance.

The first freshly bound attempt stopped on external JSONPath newline quoting before isolation, probes or collectors. Its immutable failure/rollback records remain retained. A UID/current-replica-bound recovery restored one Ready disabled lifecycle replica; a reviewed external quoting/archive fix then captured a successful neutral identity packet, but the private reminder check refused its response before linkage. The original policy and owned-probe absence were verified on closure.

The subsequent diagnostic attempt ran `pwsh -NoLogo -NoProfile ./tools/verify-access-telemetry-c1.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -EvidenceDirectory /home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/retry-reminder-20261006T134605Z-a9f4e1cc/identity`, exit 0. Its [neutral identity packet](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/retry-reminder-20261006T134605Z-a9f4e1cc/identity/c1.16-component-backend-identity-20261006T135237255Z-d2978f7d154446f4b035ac1c7678b7ef.json), SHA-256 `c0ae4a1193951b8a729742f146bcf54f37d0ae3fc8b6d92d1359d0b2d87c8e99`, observes the exact five runtime capabilities and PostgreSQL 18.6 / 180006 while all producer acceptance fields remain neutral. The [private refusal ledger](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/operation-7ef4384dee5e44b5a3f91d8336c90fec.json) records actual HTTP 500 / `ERR_ACTOR_REMINDER_GET`, one matching 157-byte content length, no encoding and raw response hash `f52b01f01ca2c220383387cc5c8358c94940b9d8d9ff7b7fc436e522173472e4`; no message/body/header values were retained. This is a real missing runtime prerequisite, not reminder absence. Linkage did not run.

[Closed diagnostic window](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/retry-reminder-20261006T134605Z-a9f4e1cc/exclusive-window-post.json), SHA-256 `f909290793624fa2dfd622d0c413109066a971af4b620494a64fdb02ff61657a`, verifies original policy restoration, owned probe absence and no restoration errors. [Final selected controls](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/retry-reminder-20261006T134605Z-a9f4e1cc/final-operator-controls.json), SHA-256 `f75d778cdbe07f2b02ad4dfd36e91afdb178165de5e2e68647a9acbe30698bfd`, retain lifecycle one Ready and literal-disabled, clock zero, the actual Production disabled reference, approved PostgreSQL and unchanged PVC. The source-derived private failure classifier is preparation only; actual underlying cause and independent attempt disposition are pending. Owner: Deployment Adapter Developer. Consequence: Story 27.22 remains in-progress and C1.16 pending / not complete. Reopen: resolve the Scheduler reminder lookup prerequisite within reviewed authority, then capture genuine before/after absence and independently attributable linkage. No reminders or tenant data were mutated.


## Private diagnosis and bounded transport correction — 2026-10-06

The [independent interim disposition](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/independent-interim-blocked-disposition-1.json), SHA-256 `272c60e074b420c77838a4d0f58f193808ff58acc4943d7eb097ca59ab577cb4`, verified all three fresh attempt inventories and truthful restored controls without accepting linkage. A new bounded private reminder lookup classified its actual HTTP500 as `request-canceled`; the response description remains unexported. That observation diagnoses only the new lookup, without reconstructing earlier hash-only bodies. The actual BusyBox1.37.0 runtime client half-closes TCP when stdin ends, and pinned Go HTTP source cancels the request context on that EOF. The external transport now keeps stdin open five seconds and bounds the in-pod client with TERM at seven seconds and KILL one second later. Eight checks passed, including actual approved-image EOF/hold/deadline behavior and private partial-output suppression; the Python response fixture is transport proof, not a Go/Scheduler simulation. Independent disposition SHA-256 `1ebac6bf7feb696a1f751231b83b159b6de1ef1a3ceb896ee23b8a737d36daf0` records that limit.

The [corrected actual read-only reminder lookup](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/diagnosis-transport-20261006T141822Z-5f217ed7/single-reminder-diagnosis.json), SHA-256 `493cdc413bb1b3091b3d31e9cfc1cdd38036c2e79a0cc27f2a928a59b46abecf`, genuinely returned HTTP404 / `ERR_ACTOR_REMINDER_NOT_FOUND` under the same selected incarnation and protected binding; controls were read back and no mutation occurred. This supersedes the unresolved reminder diagnostic for that observation only. Fresh before/after absence and independently accepted linkage are still required.

The canonical linkage producer uses the same EOF-sensitive pipeline. Its repository bytes remain unchanged. The [independently reviewed external state transport bridge](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-state-20261006T144023Z-a6a1f4b8/independent-state-transport-bridge-disposition.json), SHA-256 `38c1de4f62c599392bc564e5e1c7c0b1ccb7421790464e65f6bb46c7f89907a4`, matches the complete source-bound canonical GET template, preserves its private nonce, strong consistency and internal token handling, and changes only transport timing. All27 checks passed independently, including malformed carriers rejected before execution. Native exit0, genuine complete HTTP204 and an empty body are mandatory; original response headers/body/stderr/nonce remain private. Its safe HTTP projection is explicitly declared, with separate submitted-producer and actual-executed command hashes. Root released exact wrapper `b6b16a9ef87c2fc7da3336d3a254f6cb700edefe7eb0d2b5310ceaaf42972c85` and controller `10fb2d6f99ea237864635ba3734cd120451bad7d07c6e1bce32dd2da446dba9b` in immutable release SHA-256 `4a2d772453e6cea97f9a209e6d0cd62ce453c18adabd9ab02a099da415cbfe08` before a fresh sole-operator window. This grants no gate credit before the actual capture and independent acceptance.


## Canonical live linkage refusal — 2026-10-06

The freshly reviewed window captured identity successfully, then the unchanged canonical Observe linkage command exited1 with `session-attribution-ambiguous`, observations=null and neutral acceptance fields. Its [immutable refused packet](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-state-20261006T144023Z-a6a1f4b8/linkage/c1.16-connection-linkage-candidate-20261006T144732636Z-91a2904543a94215bc4d0918efbd7332.json), SHA-256 `b8499bc2f221a6e5579961b00f4207b3aad07243bdaeb3a95b28b697ee3c2476`, retains the actual source/scope/command provenance. The read-only before snapshot contains two idle TLSv1.3 runtime-role sessions from the selected fresh pod IP; neither is hidden or filtered. The state GET did not run, and no after-reminder or linkage acceptance is claimed. The fresh before reminder404/actor0 checks passed. [Closure](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-state-20261006T144023Z-a6a1f4b8/exclusive-window-post.json), SHA-256 `7020e1f7acd102c3c38d2a8bd153b85d73ed20516ef3d451426cfcf3f403be31`, proves the original policy restored, actual owned-probe absence and no restoration errors; final controls SHA-256 `75f609e07887d27cf0a7afa9feab6a1480e39aa9ac86b0979b668a3685d0a345` preserve disabled/ready lifecycle, clock0, Productionfalse, approved PostgreSQL and unchanged PVC.

Pinned startup source holds a migration transaction while its migration-version query uses the pool again, requiring a second connection. Both return idle, with five-minute idle retirement beyond the permitted fresh capture deadline. Root therefore authorizes preparation of separate read-only full-pool attribution evidence under the existing independent-linkage scope: preserve the canonical refusal, retain every selected-IP session with unchanged SQL, validate stable complete identities and set equality, require exactly one existing PID's query/state timestamps to advance within a single genuine204 GET and all other sessions to remain unchanged. This supplementary observer cannot change repository collectors, feed filtered observations into the canonical validator, label its failed packet successful, terminate sessions or change configuration. Exact source/procedure, meaningful real-PostgreSQL checks and independent review are required before a fresh scoped capture. Story and checkpoint remain pending during preparation.

## Supplemental full-set observer release — 2026-10-06

The [independent closed-attempt disposition](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-state-20261006T144023Z-a6a1f4b8/independent-closed-state-capture-disposition.json), SHA-256 `a0f0abf3f4c90f3f0d84b9ca35b0724c2cac66bdcb48af930c5a17f15baad716`, verifies202 entries/77 operation ledgers, canonical refusal, neutral identity and restored controls. It accepts no linkage from that attempt. Pinned pool analysis SHA-256 `e4b607a13948efbb8aa22cf5c4a6370c37da63e86928bdce03241335bae6d0af` distinguishes the actual two-session result from source-derived startup/idle behavior and does not retrieve secret-derived pool settings.

The separately scoped observer is ready under [independent procedure disposition](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/independent-external-pool-procedure-disposition.json), SHA-256 `adb86481f6f5e79c3466c3d71922b81073ba058bb03eea1d00334b734733a0cb`. Its exact canonical emitted SQL is unchanged, retaining all selected-IP sessions with a41-row overflow sentinel and rejecting counts outside1..40. Full fields/types, runtime role/database/IP, TLS/idle state, incarnation, freshness and ordered timestamps are checked for every row. The complete PID set and identities must stay fixed; exactly one existing PID must advance both activity timestamps in the observation/GET brackets, and every other complete row must remain unchanged. The original five-second freshness, thirty-second snapshot interval and one-second cross-host challenge tolerance are explicit.

`PYTHONDONTWRITEBYTECODE=1 python3 /tmp/story-27-22-check-pool-observer.py` actually exited0: all12 expected cases passed, no skips, with seven real18.6/TLS cases, four derived malformed/single-clock cases and one zero-contact source-drift case. [Fixture handoff](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/real-pg-fixture-handoff.json), SHA-256 `2be3686149bff256a48c3adacac42947e14b1b01066743ddc827bc1c62ea56a9`, binds receipt `e740b7a16679f2404bea1f6c4535488d49583358e3ec8c4fa74d3954c4f062be`, actual tool output, expected/actual manifest and owned-resource/private-workspace removal. The initial fixture omitted its intended pre-run source comparison; only the subsequent verified source comparison is claimed. Independent full-observer checks12/12, receipt `ea396c24a28b02d6aa091b6f064e422b6f473bf51dd0fe1c9e1bce648957be86`, use retained real snapshots and explicitly mocked204 callbacks, not new HTTP execution. Two actual loader checks, receipt `a3e5ca4596360342d2252ec41f89d4d7d3451c72633956437ac9d9fe0b581dd4`, prove hash verification precedes any observer module execution and exact bytes load without a pyc/reread. No previously passed repository module or V3 was rerun.

Root [exact source release](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/root-pool-observer-release.json), SHA-256 `c136cd7183fc301cf9dc19901751922714552ffe59e10f9d5bf652e92bf33915`, binds controller `a71866b8f8da931775c8189d465434856dbe75d9fe082ae8f44af4f746a4f7ce`, observer `0caf0fa051024059aeb999c09aad2c99c16cbfaaaf421c4872f7f9d971f063cd`, existing wrapper/probe, authority, source binding and V3 disposition before a fresh sole-operator capture. This is an interpretation of existing approved independent read-only linkage scope, not new human approval. The prospective plan declares the separate algorithm/schema and submitted/executed transport provenance. The canonical failed packet remains failed; no filtered input is fed to its validator. Complete common identity, backend/lifecycle incarnation, policies, before/after reminder/actor checks and restored-control proof remain required, with neutral provisional fields and independent acceptance pending.


## Independently accepted captured C1.16 — 2026-10-06

The [independent acceptance disposition](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/independent-c1.16-accepted-disposition.json), SHA-256 `ad2d3024dff5cd00cb8518a3e65b16d006acf596046d193373d0ae55ea2cff70`, accepts component/backend identity and independent connection linkage only for this fresh closed window. It verifies176 fixed-inventory files,96 actual sequential ledgers, both28-source/nine-command identity packets,48 safe raw projections, exact source/profile/authority/V3 bindings, full-set SQL/clock/transport evidence and all restoration controls. Root independently replayed the actual pair, source/SQL/raw/command hash layers, complete common identity equality and neutral canonical refusal, and read back176/176 attempt plus824/824 complete-snapshot files in receipt `516468092459e549f8a74cb5a537bac854c904ffa8252023500bd0f22fd13416`. This new disposition supersedes unresolved actual C1.16 attribution only; all earlier failures remain immutable historical failures.

The actual commands retained in their immutable invocation records were:

- `pwsh -NoLogo -NoProfile ./tools/verify-access-telemetry-c1.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -EvidenceDirectory /home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/identity` — exit0; identity SHA-256 `0f3f58f9a91fc7935c9846b3e5ecb1251fdf0cc1607b4143c3285c0593fd4d29`.
- `pwsh -NoLogo -NoProfile ./tools/verify-access-telemetry-c1-linkage.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -Mode Observe -LifecyclePod memories-access-telemetry-cb49f44d-cscb4 -ScopeFile /home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/linkage-scope.json -EvidenceDirectory /home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/linkage` — exit1, `session-attribution-ambiguous`, observations=null; SHA-256 `bbe11c4a23436c7766d66244cd9376374e4c2b5cd48a4756084246903f4dfe28`. This canonical packet stays failed.
- `pwsh -NoLogo -NoProfile ./tools/verify-access-telemetry-c1.ps1 -Gate C1.16 -ProfileId PG-ONPREM-2 -EvidenceDirectory /home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/identity-after` — exit0; identity SHA-256 `f9987c0bf3f27ccb21308f93c1a68054d6e2bdfcfa752d1184d13170c8ed820c`; complete common observations equal the first identity.

- `PYTHONDONTWRITEBYTECODE=1 python3 /tmp/story-27-22-window-pool-observer.py --review-receipt /home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/independent-v3-disposition.json --review-sha256 76a789eaf2a84fd6a0c8e858ec4ef6912d406dae207087b9cd4a59937de91f77 --source-binding /home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/root-reviewed-source-binding.json --source-binding-sha256 046f7f733b5122efe70827642cc486eba80157724d2aaeffab15185fd4dc7b77` — exit0; [operator-run-receipt.json](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/operator-run-receipt.json), SHA-256 `01458329fc2bd12810884f83a7a596fd227e353d0023d24c2d162ec9dbc29180`, retains the four actual review/source-binding options, controller hash and run log.

The source-released external controller invoked the separate observer under the prospective scope. [Supplementary neutral linkage packet](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/supplemental-pool-linkage-candidate.json), SHA-256 `b8331c3a7c3b620455b8ad8436ce6dd06120d60b784559b5e0b58dbaedae80ba`, retains both same-pod runtime-role/database idleTLSv1.3 sessions. Existing PID25584 alone advances query/state clocks during the single genuine native0/complete204/empty-body GET; PID25585's entire row remains unchanged. Snapshot span is5.662066 seconds; independently computed PG/host clock bounds overlap within the explicit one-second tolerance. Submitted/actually executed public command hashes are separate and match the declared bridge. No original nonce, token, response headers/body or stderr is exported; discarded private bytes are hash-only and cannot be independently reparsed.

The fresh before/after reminder404 / ERR_ACTOR_REMINDER_NOT_FOUND and zero actors, complete selected labels/incarnations and exhaustive selecting policies are verified with source/control proof; samples alone establish no continuous absence. Capture finished at15:15:10.350674Z,51.350674 seconds after fresh Dapr start, before the15:18:19Z safety deadline and15:19:19Z earliest cleanup. [Closure](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/exclusive-window-post.json), SHA-256 `82d3a5e421126c77a2b042d156375951a7f3bc3a9a2c62d18adcb26a9ebd1b35`, and [final controls](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/final-operator-controls.json), SHA-256 `71b3832d9605d39ff0c5907c456ffc411fee964ac89f31c93bd9835817dc656e`, verify exact original policy restored, owned probe absent, no errors, lifecycle1Ready literal-disabled, clock0, approved PostgreSQL and unchanged400Gi PVC. The actual Server Deployment reference resolves to the false ConfigMap value; uptake by every existing Server process is not asserted.

[Handoff](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/closed-pool-capture-handoff.json), SHA-256 `b416b02b12d6925da5621e678a5e2522e7ff4bf0f48eba40bace26453bd535fc`, [attempt inventory](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/attempt-evidence-inventory.json), SHA-256 `0b355c92cd25d9d9b6efcd6079a75ad244f8d17bc9784fb4e9bb48366ed24576`, and [archive snapshot](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/full-archive-snapshot-inventory.json), SHA-256 `abacb408b9f01ea6e4f1eaf74c39fb2cea5b0d22064b752a2a1da6a57f97d27c`, retain actual invocation/source/raw/control proofs with0444/fsync/readback. Persistent local storage supplies no off-site/WORM guarantee. Image labels remain provenance without authenticated build-source attestation. All packet gate/linkage/behavior/write fields remain not-evaluated and productionGatePassed=false; independent acceptance is separate. No other C1/security/Production/Story27.4/A41 credit is granted.

The absolute local archive on the operator workstation is `/home/administrator/evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a`. Durable [controller](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/safe-sources/operator/story-27-22-window-pool-observer.py) and [full-set observer](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/capture-pool-20261006T150600Z-3c2f874a/safe-sources/operator/story_27_22_pool_observer.py) copies are under `safe-sources/operator/`, with the launch script, protected wrapper, shared controls and reminder/metadata probes. These source copies and the recorded command document this closed window; future execution requires fresh active authority/source/window bindings and review. The archive is local persistent evidence with no off-site or WORM protection claimed.

The C1.16 checkpoint is completed2026-10-06 and Story27.22 enters review. The canonical tool's exact-one-session limitation remains owned by Deployment Adapter Developer for future captures; permanent multi-session support requires a separately authorized change. The accepted observation uses the retained, separately reviewed full-set procedure. Full build review and final repository gates still govern story completion.


## Final build review — 2026-10-06

All three review layers and all nine changed paths are complete. The [full build disposition](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/build-review/full-build-review-disposition.json), SHA-256 `2ccb4a78a125a34fdd71785ccd36dbd96b39c0111b2e5a4da2e9a508aaa05552`, retains exact reviewed diffs, each finding verdict, resolved documentation/ledger repairs, actual four guard outputs and the independent accepted C1.16 binding. Historical ledger cells and order are preserved; both single canonical tables expose every phase to the actual parser. Root verified same-unit arithmetic86/19, cumulative+1 C1/+0 SQL, File List9/9 and frozen/source hashes. Slice, file-scope and readiness commands using `/tmp/story-27-22-live-changed-files.txt` all exit0; final lines are respectively `story-slice-scope: OK - 1 story file(s) checked: _bmad-output/initiative-memories/archive-v6/build-records/27-22-component-and-backend-identity.md`, `Story file scope validation passed.`, and `Story review readiness validation passed.` `git diff --check` exits0 with empty output. No code/source drift or repeated passed suite is introduced by review. Final completion synchronization and protected clone cleanup follow this accepted review; the canonical single-session limitation remains explicit.

## Completed Story27.22 — 2026-10-06

Story27.22, its final capture spec and only its sprint row are done after independently accepted C1.16 evidence, all three build reviews, all9 reviewed paths and reconciled final code-review rows. The [credential cleanup receipt](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/build-review/protected-clone-cleanup.json), SHA-256 `62e05cd6795510647af07f4f5ce4ad00d8e5af53600f2abff15536e6c0d11430`, proves removal of only the uniquely owned protected clone; original kubeconfig bytes and its existing symlink are preserved. No further target calls occurred. Final repository checks and source/frozen/status readback are retained in [final-completion-verification.json](../../../../../../../../evidence/hexalith-memories/C1.16/20261006T125948Z-dbbe89368caa/build-review/final-completion-verification.json). The unchanged canonical collector still refuses multiple sessions; future permanent support requires separately authorized work. No Production activation, Lease, other gate, Story27.4 or A41 credit is granted.
