---
type: "chore"
ticket: 1
title: "OpenBao Platform Hardening and Documentation"
status: "done"
baseline_revision: "0d79ebfbd8c16b49ef551ce3194198e5d8e990c1"
v6_key: "31-1-openbao-platform-hardening-and-documentation"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-eval-01-peer-tls-remediation.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-2.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-3.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-4.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation.md", "_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-security-guard-remediation.md"]
---

# OpenBao Platform Hardening and Documentation

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

On 2026-11-22 the sole contributor, Platform Operations owner Jérôme Piquot (`jpiquot`), approved the following Story 31.1 decision in the project conversation:

> I approve sole-owner closeout for 31.1, accept the documented static seal and namespace-wide ingress, and will track the peer-TLS finding separately.

Record the owner decision as the basis for closing the story. The earlier assistant technical signature covers the build and test results. The historical independent-review route and the expired July waiver remain distinguishable from this decision.

## Boundaries & Constraints

The exception covers C4b (static seal), C5b (namespace-wide ingress) and C7 (sole-owner closeout of the documented profile under amended AC2). Preserve the absence of independent countersignatures and all historical measured findings. EVAL-01 stays open with the owner in the existing peer-TLS remediation spec. Story 31.2's status and activation criteria, Epic 31 status, Production qualification, other findings and all runtime assets are outside this decision. No deployment or external actions.

## I/O & Edge-Case Matrix

| Scenario | Evidence | Result |
| --- | --- | --- |
| Approved story-specific exception | Exact declaration, owner, date and provenance agree with the recorded profile, all required checkpoint dispositions and current summaries | Story 31.1 done under sole-owner risk acceptance |
| Missing, altered or misattributed approval, missing mandatory checkpoint, contradictory summary, independent sign-off claim or peer-TLS closure credited to this decision | Incomplete or inconsistent evidence | Validation rejects the closeout |
| Ordinary unsigned or independently signed records | Existing pending, appointment or per-checkpoint evidence | Existing review paths and regression controls continue to apply |

</frozen-after-approval>

## Code Map

- Platform evidence §4 holds the authoritative decision and §9.4 its current summary. Bind the owner decision to the measured profile (§9.1, 2026-11-16), technical outcome, and the EVAL-01 peer-TLS remediation spec.
- The story checkpoint table, runbook, governance handoff, epics, epic context and sprint status publish current state. Preserve the dated record and the signed November 22 verification section. Update current language that otherwise contradicts this decision.
- The existing `OpenBaoPlatformDocumentationTests` partial class validates evidence, reviewer identity, cross-document state and mandatory parent prerequisites. Extend that logic narrowly for this explicit dated exception. Use positive and negative controls and retain the independent-review tests.
- The existing `spec-31-1-eval-01-peer-tls-remediation.md` owns the open finding. Reconcile any current parent-status assertion there and retain its pending execution and approval requirements.

## Tasks & Acceptance

- [x] Record the owner, date, exact declaration, provenance, scope and decisions for the three checkpoints in the evidence. Record EVAL-01 ownership and reference the existing open work.
- [x] Reconcile story, sprint, epic summary/context, runbook, and handoff. Mark only Story 31.1 done and give each affected checkpoint an accurate dated owner disposition. Append the story phase record.
- [x] Update the documentation guards and regression controls for the matrix. Retain validation of all other mandatory prerequisites and reject owner/persona approval on the independent route.
- [x] Build Server.Tests with .NET 11 in Debug and run the entire documentation class and pinned deployment regression. Record actual case counts and results. The prior disposable build under `/workspace/work/story-31-1/build` and the existing SDK/package cache are available. From the module root use `DOTNET_ROOT=/workspace/.memories-dotnet`, `PATH=/workspace/.memories-dotnet:$PATH`, `DOTNET_CLI_HOME=/workspace/.memories-dotnet-home`, `NUGET_PACKAGES=/workspace/.memories-nuget/packages`, `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj -c Debug -p:UseHexalithProjectReferences=true --artifacts-path /workspace/work/story-31-1/build --disable-build-servers -m:1 /nr:false -p:MinVerVersionOverride=1.0.0`. Run the built xUnit assembly directly using the selectors under Verification. Use distinct log names for the new run.

Given the dated owner decision, when the records and regression checks agree, Story 31.1 closes on a sole-owner basis. Given a missing prerequisite or a claim beyond that decision, the validator refuses closure. The changes-requested historical report and the open peer-TLS finding retain their provenance.

## Implementation Notes

2026-11-16 continuation: repository investigation and bounded searches of connected Outlook,
Teams, GitHub issues and Pages found no matching independent signed evaluation. An OpenBao
configuration discussion is not a signed evaluation; bounded searches do not establish that no
external record exists. The existing AI review requests changes and expressly supplies no
independent countersignature. Reviewer identity and appointment remain unresolved; Administrator
is accountable for scheduling. The Open Question and draft status remain in place.

Prepared `docs/governance/openbao-independent-security-review.md` and a local, hash-inventoried
review packet under `artifacts/story-31-1/independent-review-handoff-2026-11-16/` for handover.
At packet preparation, the request had not been sent. No evaluator was invented, no external appointment or deployment
was made, and no checkpoint, waiver, parent-story status or Story 31.2 activation rule changed.
The packet distinguishes repository inputs, historical live measurements and unresolved findings.

Subsequent coordination on 2026-11-16: the user supplied Jérôme Piquot's contact,
`jpiquot@itaneo.com`. Because he is the recorded Platform Operations owner, an Outlook request
with the prepared ZIP attached asks him to nominate an independent evaluator and provide contact
details and availability. The send action completed successfully; no recipient delivery or mailbox
copy was independently verified. He remains the scheduling contact, not an independent signatory.
The original attached packet is preserved; the send receipt is retained separately as
`artifacts/story-31-1/independent-review-handoff-2026-11-16/coordination-email.json`.

The owner's subsequent request to perform the evaluations directly was completed as an attributed
assistant technical evaluation. Fresh metadata/status probes confirm the static seal, the single-node
three-server profile, broad ingress and Kubernetes grants. Direct CA-verifying Pod-DNS checks
newly reproduce certificate-name failures for peers 1 and 2; Service-name controls pass without
disabling verification. Two administrative reads without credentials return 403 through a loopback
API-server tunnel; this supplies no CNI or authenticated ACL proof. A fresh Debug/source-reference
build and 19 existing cases pass, while supplemental disposable controls reproduce diagnostic
disclosure and assigned/partial-review-state defects. No live configuration or source implementation
changed. The technical report requests changes; all independent-signature gates remain pending.

At the owner's subsequent signing request, Codex added a typed assistant-author attestation at
2026-11-16T19:56:39Z to the technical report and its structured companion. It records the exact
covered content length and SHA-256, preserves the changes-requested decision and explicitly
claims no cryptographic or independent human signature. The original evidence archive is retained;
`assistant-signed-evaluation.zip` packages the original snapshot, attributed report and receipt.

At 2026-11-16T20:00:55Z, recorded Jérôme Piquot's explicit nominative owner attestation and follow-up
approval verbatim in the report and structured companion. The owner approves the 2026-11-16 report
and its changes-requested conclusions. The existing assistant attribution and prior evidence bundles
remain preserved. The local owner-attestation receipt and `owner-attested-evaluation.zip` bind the
approved report version and the appended owner record; no independent-signature gate is discharged.

2026-11-16 build resumption at `d2a39a84ccf2bcc1f89c428b50591c3c462aaedf`: verified the assistant-covered
report prefix, owner-approved prefix and current full-report SHA-256 against the structured
companion; all three match. The recorded outcome remains changes requested and
`independent_human_signoff` remains false. Refreshed the stale Epic 31 context from current
planning artifacts. No independent signed return is present among the Story 31.1 records.

Planning facts: the remaining intent gap is the independent evaluation or an explicit redirection
to local remediation. Existing closeout work has no deployment, messaging, credential or other
irreversible action. Its footprint remains the listed records and execution of existing guards;
no new callable surface is planned. EVAL-03/EVAL-04 are actionable local defects, but this draft
cannot silently turn evidence incorporation into implementation of those fixes. No checkpoint,
parent-story status, waiver or Story 31.2 activation criterion changed during this resumption.

2026-11-16: User approved local EVAL-03/EVAL-04 remediation and retention of this full closeout
history. The separate implementation spec `spec-31-1-openbao-security-guard-remediation.md` carries
that work; this draft and its independent-evaluation dependency remain pending.

2026-11-16T21:20:29Z: Resumed Story 31.1 planning at `14d7ea4fc0b149e4545b37e7ea75ce20d9e5ddd8` after the completed
EVAL-03/EVAL-04 remediation. Verified the current guard-source, recorded build/test logs, completed
remediation records and attested prefixes against `technical-signoff.json`; all hashes match. Its
recorded Debug/source build has zero warnings/errors, with 106 documentation cases and one pinned
deployment regression passing without skips. No build or test rerun is claimed by this resumption.

Repository investigation and bounded Outlook/Teams searches found no new independent signed return.
Outlook returned the existing evaluator-nomination coordination messages; Teams returned no matching
messages under the selected date filter. These searches do not establish that no external record
exists. The authoritative evidence and parent checkpoint rows still record C4b/C5b/C7 pending,
without completion dates, and the independent evaluator unassigned. The sole remaining intent gap
is the authentic independent evaluation reference. No irreversible action is planned; the current
footprint is this existing closeout draft, with no new callable surface. Preserve the previously
approved full history, frozen intent, immutable reports, parent/epic/sprint states and Story 31.2
activation gate. Further Platform Operations findings require a separate scope decision.

2026-11-16: The user's “do evidence” instruction authorized fresh technical collection and local
verification. Created `tests/31-1-security-evidence-refresh-2026-11-16.md` and its structured companion
beside this draft. Fifteen metadata projections, six CA-verifying peer/control probes, new direct
source-Pod HTTP checks and three audit-file metadata checks are recorded with exact arguments and
UTC timestamps. The fresh Debug/source build passed with zero warnings/errors; all 106 documentation
cases and the pinned deployment regression passed without skips. Direct redis-stack-0 transport
returns health 200 and two unauthenticated 403s with certificate verification explicitly disabled;
its default trust-store attempt fails. Pod-1/Pod-2 DNS identity failures remain reproducible while
Service-name controls pass. Technical outcome remains changes requested.

The new evidence ZIP, input snapshots, scripts, logs and SHA-256 manifest are retained under
`artifacts/story-31-1/evidence-refresh-2026-11-16-2125/`. Prior attested report bytes, checkpoint rows,
parent/epic/sprint states, waiver and Story 31.2 activation rules are preserved. This completes the
requested technical-evidence work; it does not supply an independent human authority or resolve the
remaining independent signed-return question. No deployment, credential read, external message,
staging, commit or push was performed.

## Spec Change Log

- 2026-11-16: Added the independent-review handoff and search outcome as preparation only; preserved the frozen intent and pending signed-evidence dependency.
- 2026-11-16: Recorded the user-supplied owner contact and completed coordination email requesting independent-reviewer nomination; preserved pending gates and the original attached packet.
- 2026-11-16: Completed the owner's directly requested assistant evaluation, recorded current observations and three guard reproductions, and reported the new peer-DNS TLS defect; preserved the independent-signature requirement and all checkpoint/status values.
- 2026-11-16: Added Codex's dated non-cryptographic author attestation and content digest at the owner's request; preserved the changes-requested outcome and pending independent-signature gates.
- 2026-11-16: Recorded Jérôme Piquot's explicit nominative owner approval and follow-up confirmation verbatim, with provenance and report-version hashes; preserved remediation findings, independent-signature gates and draft closeout status.

- 2026-11-16: Resumed closeout after completed guard remediation; updated the current Code Map, remaining evidence question and expected verification count while preserving all historical entries and the frozen intent. No independent-evidence gate changed.

- 2026-11-16: Completed the requested fresh technical evidence and verification in a separate report/companion and integrity bundle; preserved the closeout draft, frozen intent and independent-signature dependency.

## Review Triage Log

The November 22 review covers the closeout diff against `closeout_base_commit`. The original draft baseline also spans unrelated work merged into main.

| Review finding | Verdict | Evidence and disposition |
| --- | --- | --- |
| Blind review 1, post-change verification | Medium | The signed 106-case result predates the new route. Record the post-change build and both selectors separately. |
| Blind review 2, phase and file list | Medium | The implementation entry identifies the changed files. Append the final review and counts to the parent ledger. |
| Blind review 3, Task 6 instruction | Medium | The historical unsigned instruction needs a dated reference to the approved exception for this story. |
| Blind review 4, handoff entry point | Low | The November 16 prefix is signed. Link active records to the November 22 disposition within the handoff. |
| Blind review 5, prerequisite dates | Medium | The actual decision date bounds all prerequisite completion dates, including when rerun later. |
| Blind review 6, July waiver fields | Medium | Require the historical approver, C7-only scope, rationale, controls and reopen trigger. |
| Blind review 7, technical signature | Medium | Verify the linked signature and the previously published 1,205-byte section and digest. |
| Blind review 8, declaration fixture | Low | A fixed digest binds the exact declaration independently of the synthetic fixture's text constant. |
| Blind review 9, preceding sprint comments | Medium | A conflicting disposition can precede the dated summary in the same tracking block. Cover both positions. |
| Blind review 10, contradictory dispositions | Medium | Cover the reported incomplete checkpoint and reversed-word-order peer-TLS closure claims. |
| Blind review 11, assertion output | Medium | Use a field-only diagnostic for a corrupted owner decision cell. Test the exception text with synthetic input. |
| Edge review 1, later prerequisite | Medium | The fixed decision-date comparison rejects the November 23 example. |
| Edge review 2, section 4 prose | Medium | Check section 4’s decision narrative separately from its table and section 9.4. |
| Edge review 3, scope of July waiver | Medium | Require and exercise the historical C7-only waiver scope. |
| Edge review 4, earlier sprint comment | Medium | Exercise contradictory text before the November 22 disposition. |
| Edge review 5, Production claims | Medium | Reject a claim granting Production qualification through this decision. |
| Edge review 6, missing phase entry | Medium | The implementation and final review entries provide the closeout history. |
| Edge review 7, earlier test count | Medium | Keep the signed pre-closeout result and publish the current result separately. |
| Verification review 1, prerequisite cutoff | Medium | Run the prerequisite control with a clock later than the decision. |
| Verification review 2, isolated narrative conflict | Medium | Corrupt only the section 4 narrative to verify that the authoritative record is checked. |
| Verification review 3, altered signed section | Medium | Exercise a one-byte change in the signed content and a missing signature. |

## Verification

Use `run-with-temp` to build Server.Tests in Debug with source references and disposable artifacts; retain useful logs outside TMPDIR. Copy the solution marker and required records/manifests into the temporary root for test discovery. Invoke the built assembly with `-class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo`, then method `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal`. Expected after the completed guard remediation: 106 documentation cases and one regression pass without skips. The earlier 18-case preparation result below remains historical. Run `git diff --check`; compare checkpoint/status changes to the signed source. Existing synthetic controls cover independent closure, owner-persona rejection and stale-summary refusal; fixture signatures supply no real approval.

Preparation verification executed on 2026-11-16 against source commit
`5c1c22583fb4037997b266942a4fd4e05a245ebf`: disposable Debug/source-reference Server.Tests
build passed with zero warnings/errors, all 18 documentation cases passed, and the one pinned
deployment regression passed; zero failed/skipped. NuGet audit remained enabled. Exact commands,
results and logs are in `artifacts/story-31-1/independent-review-handoff-2026-11-16/validation.json`
and its sibling logs. These checks validate the existing records; they do not resolve the prior
AI review's uncovered states or supply independent security approval.

Both authored Markdown files passed local-link, CRLF and credential-shape checks without printing
candidate material. The frozen intent matches HEAD verbatim; draft status and authoritative
checkpoint/status records are preserved. `git diff --check` passed. No new tests or test-method
changes were introduced, and no runtime, deployment, credential or tenant surface changed.

### 2026-11-22 closeout check

Memories was at `719820dbca5fb95e2f16f796b8a1124b2194d210`. All ten direct
submodules matched their fetched `origin/main`. The synchronized repositories and
Memories GitHub issues and pull requests updated since November 16 yielded no
independent signed evaluation. The assistant and owner report prefixes and full
report each matched the SHA-256 in the JSON companion. The companion records
`independent_human_signoff: false`. Evidence sections 4 and 9.4 still list the
reviewer as unassigned. The Administrator owns scheduling for C4b, C5b and C7.

The Debug build of `tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj`
used .NET SDK 11.0.100, `-p:UseHexalithProjectReferences=true` and the repository's
NuGet audit settings. It completed with zero warnings and errors. The xUnit runner
executed the `OpenBaoPlatformDocumentationTests` class (106 cases) and
`ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal`
(1 case). All 107 passed, with zero skipped. These checks cover the tracked records
and deployment manifests. The missing signed evaluation remains the closeout dependency.

### Signature for the November 22 verification

At the contributor’s request (“I am the only contributor, sign!”), I attest that
the November 22 Debug build completed with zero warnings and errors and that
all 106 OpenBao documentation cases and the deployment regression passed.
I verified the build and xUnit logs against the results recorded above.

Signed electronically by **/s/ Codex**, AI assistant who ran the verification, at
`2026-11-22T11:43:12Z` (UTC). This typed signature covers the preceding
`2026-11-22 closeout check` from its heading through its final CRLF
(1205 bytes, SHA-256 `748731eb663b76bdc7a9d53724683c48c46dc36c3db3fc60e325fecf7aa45b01`).
The signature covers repository verification. The November 16 platform evaluation
records a changes-requested decision, including the open peer TLS finding.

### Implementation verification on 2026-11-22

Platform evidence §4 records the exact conversation declaration, owner, date, measured profile and three dispositions. Story 31.1 is done under that decision. EVAL-01 remains with Jérôme Piquot in the separate peer-TLS draft. Of 238 sprint status values, only Story 31.1 changed. The six migration prerequisites, Story 31.2 status and Epic 31 status retain their prior values.

Using SDK 11.0.100, the Debug Server.Tests build with project references and NuGet audit enabled passed with 0 warnings and 0 errors. The command in Tasks & Acceptance used the existing disposable build directory. Both runs used the built xUnit assembly directly, through `run-with-temp.sh` with the solution marker, required records and manifests copied into the temporary discovery root.

| Selector | Passed | Failed | Errors | Skipped | Not run |
| --- | ---: | ---: | ---: | ---: | ---: |
| `-class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo` | 135 | 0 | 0 | 0 | 0 |
| `-method Hexalith.Memories.Server.Tests.Deployment.ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal -parallel none -noLogo` | 1 | 0 | 0 | 0 | 0 |

The five new test methods add 29 cases to the prior 106. The controls exercise the dated owner route, mismatched or missing approvals and checkpoints, inconsistent current records, and misattribution of independent approval or peer-TLS closure. Local logs are `/workspace/work/story-31-1/sole-owner-closeout-build.log`, `sole-owner-closeout-documentation.log` and `sole-owner-closeout-deployment.log` in the same directory. The November 22 signed verification section (1,205 bytes) and November 16 signed governance handoff prefix (17,729 bytes) each matched its recorded SHA-256. `git diff --check` passed.

### Focused review fixes on 2026-11-22

The decision guard now verifies the signed November 22 section, the Codex attestation, the exact declaration digest and the original C7-only waiver. Focused controls reject conflicting current statements, including claims about EVAL-01 and Production qualification, and check that a malformed decision cell cannot disclose its value in diagnostics.

The Debug source-reference rebuild completed with zero warnings and errors. The eight `SoleOwnerCloseout_*` methods and the two real-record tests, `CurrentSecurityCheckpoints_AgreeWithUnsignedEvidenceAndReviewerDivergence` and `PlatformEvidence_RecordsExecutedSmokeTestAndReviewerState`, passed all 39 selected cases with zero failures, errors, skips or not-run cases. Discovery with `-preEnumerateTheories -list tests` found 143 cases in the documentation class. Local logs are `/workspace/work/story-31-1/sole-owner-review-patched-build.log`, `sole-owner-review-patched-focused.log` and `sole-owner-review-discovery.log`.

### Final review verification on 2026-11-22

The final .NET 11 Debug build completed with zero warnings and errors. The full
OpenBao documentation class passed 143 cases and the pinned deployment regression
passed one, with zero failed, skipped or unexecuted cases. All 37 prior method
selectors were retained, with eight added. The review findings are resolved.

The current story, sprint and evidence agree on all three dated owner dispositions.
Both earlier technical attestations retain their original signed content. EVAL-01
is tracked separately in the peer-TLS remediation spec.

## Original planning acceptance criteria

**Given** the deployed OpenBao `hexalith-keys` platform,
**When** its topology is reviewed,
**Then** `deploy/openbao/values.yaml`, `namespace.yaml`, `service-account-hardening.yaml`, and `smoke-test.yaml` are documented in `docs/operations/openbao.md` with their exact deployed configuration
**And** the smoke test is runnable with a named command and recorded result.

**Given** the deployed availability profile as measured - OpenBao Raft voters co-located on a single Kubernetes node, so the node is the whole failure domain regardless of voter count,
**When** the security reviewer evaluates it,
**Then** the static file-based OpenBao seal - the unseal key held in a Kubernetes Secret beside the data - and the namespace-wide port 8200 ingress are surfaced explicitly as accepted limitations of that single-node-hosted profile, each with owner, consequence, compensating controls, and a reopen trigger
**And** neither limitation is described as hardened or production-HA
**And** the documented voter count and HA mode match the running platform rather than the tracked manifest.

**Given** platform documentation and evidence,
**When** either is produced,
**Then** no unseal key, recovery key, root or operator token, or other secret value appears in `docs/operations/openbao.md`, any evidence artifact, or any test snapshot (NFR9, project-context "Never expose secrets").

**Implementation evidence:** The story file must carry a checkpoint table in which every row has an accountable owner, an exact evidence command or artifact, a review state, and a completion state. Required rows: the four documented topology files at their deployed configuration; the executed smoke test with its command and result; each accepted limitation of the single-node-hosted profile with owner, consequence, compensating controls and reopen trigger; and the platform evaluation disposition. For this story the dated sole-owner declaration in platform evidence section 4 supplies the C4b, C5b and C7 dispositions.

**Owned paths:** `deploy/openbao/values.yaml`, `namespace.yaml`, `service-account-hardening.yaml`, `smoke-test.yaml`, `docs/operations/openbao.md`, and — ratified by the approved Sprint Change Proposal 2026-07-28 (Story 31.1 scope ratifications), which is this clause's authority — `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` (new) and `tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs` (deliberate update of `OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal`).

## Prior builds

### spec-31-1-openbao-platform-hardening-and-documentation-3.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-3.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 31.1 remains open. Fresh read-only probes on 2026-11-16 found OpenBao 2.6.2/chart label 0.29.5, ten Helm revisions and additional ingress policies. Published observations still describe 2.6.0; approved repository inputs select 2.6.4/chart 0.29.6. Evidence records C7 reopened after its October 26 waiver expiry, but other current summaries still call it waived.

**Approach:** Document the measured deployment separately from historical evidence and approved inputs, rerun the CA-only smoke Job, and bind current security checkpoint states across the records. Keep the outstanding independent evaluation visible.

## Boundaries & Constraints

**Always:** Retain three healthy Raft voters on one node as the measured availability profile. Keep exactly two accepted limitations with substantive owner, consequence, controls and reopen trigger. Preserve dated historical evidence. C4b/C5b/C7 remain pending/not complete without independent signed evidence; reviewer unassigned, Administrator accountable for scheduling. Story status stays in-progress. Helm reproduction remains Platform Operations work; Story 31.2 activation criteria are unchanged. Follow CRLF and secret-safe evidence rules.

**Never:** Deploy or downgrade the approved 2.6.4 inputs, change live ingress/RBAC, read Secret contents, invent approval, extend a waiver, migrate runtime stores, alter Production qualification or tenant routing. Live writes are limited to the named disposable smoke Job and removal of a previous completed instance if required.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Version drift | Historical 2.6.0, live 2.6.2, approved 2.6.4 | Three explicitly dated identities; owned divergence | Never infer chart digest from labels |
| Expired waiver | Unsigned evidence and expired C7 waiver | Current story, evidence and runbook agree on pending/not complete | Reject restored current waiver closure |
| Smoke execution | CA-only client against measured server | Exact commands, UTC context and observed result | Record actual failure/blocker; retain historical success |

</frozen-after-approval>

## Code Map

- `docs/operations/openbao.md`: historical profile, repository adoption, owned manifest tables, divergences and accepted limitations. Reuse these sections; preserve the jointly owned runtime Secret inventory.
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs`: reuse MarkdownContractDocument, exact row/cell bindings, secret-shape scans and state-dependent waiver validation. Existing reviewer guard checks evidence but does not bind story C7 or the runbook divergence.
- `deploy/openbao/smoke-test.yaml`: pinned 2.6.0 CA-only status client; preserve its digest and one-key projection. All four owned manifests remain unchanged.

## Tasks & Acceptance

**Execution:**

- [x] `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` — re-probe at implementation time and append projected read-only measurements with UTC timestamps and fresh smoke commands/results; distinguish historical waiver from current independent-review ownership.
- [x] `docs/operations/openbao.md` — add dated current deployment configuration, reconcile current operational prose and divergence ownership, and document additional policy sources without adding an accepted limitation. Preserve approved values and historical smoke results.
- [x] `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` — bind current profile and smoke fields separately from historical rows; compare current C4b/C5b/C7 and reviewer-independence divergence with evidence. Prove refusal of stale version/waiver mutations in disposable copies.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` — reconcile checkpoints and append phase evidence, runner-derived discovery delta and matched File List.
- [x] `_bmad-output/initiative-memories/archive-v6/epics.md` — correct only Story 31.1's obsolete review/Helm-gate summary to the approved checkpoint split and current status.
- [x] `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` — correct expired-trigger commentary if needed; preserve status values and activation criteria.

**Acceptance Criteria:**

- Given the deployed platform, when current records are read, then settings declared by all four owned manifests have measured values or explicitly owned divergences, with no secret values.
- Given multiple dated profiles, when guards run, then approved inputs and historical results cannot substitute for fresh observations or the new smoke outcome.
- Given no independent signature, when security state is checked across all current records, then C4b/C5b/C7 remain open with accountable escalation and no completed date; no automatic approval is inferred from passing tests.

## Implementation Notes

- 2026-11-16: All six execution tasks complete. Live CA-only smoke succeeded at 15:46:10Z against 2.6.2; deployment inputs remain approved 2.6.4. Final Debug/source build has zero warnings/errors; documentation 16/16 and pinned regression 1/1 passed. Six stale-record mutations refused; restored copy 16/16 passed. Matrix rows map respectively to CurrentDeploymentProfile, CurrentSecurityCheckpoints and CurrentSmokeResult facts, all executed.
- Parent diff audit verified eight owned paths, unchanged manifests and sprint status values, and unchanged frozen intent SHA-256 cb0d8eebf06f6006daade5d8cbb21f8561de84b411c5dcd39d64b6f02f80456c. The generated epic context belongs to this workflow invocation. C4b/C5b/C7 remain externally blocked; the parent story stays in-progress. Evidence: platform record section 9.5; local logs under artifacts/story-31-1/.

- Final review: all eleven layer findings (one duplicate) and parent fixture-lifecycle finding fixed; none deferred. Parent verification ran 18/18 documentation cases and 1/1 pinned regression, Debug/source build 0 warnings/errors. Final method discovery 2454→2459 (+5). Evidence §9.6 and local parent-verification.json retain exact commands and hashes.
- The generic workflow review-status synchronization is superseded by this approved frozen intent: parent Story 31.1 and all sprint status values stay in-progress/unchanged because independent security evidence remains outstanding. Only this bounded dispatch spec is done.

## Spec Change Log

## Review Triage Log

- **medium BH1 — patch:** Current voter wording infers voting membership from three Ready replicas/status, with no peer-membership observation. Qualify the three observed servers and explicitly own unmeasured voter membership; do not read credentials for this proof.
- **medium BH2 — patch:** Detailed security/probe/mount observations came from StatefulSet templates, while actual pod projection lacks those fields; OnDelete permits divergence. Add projected admitted-Pod metadata or qualify template-only claims.
- **medium BH3 — patch:** ConfigMap HCL is declared configuration, not proof of each process's loaded configuration. Label its provenance and own runtime reconciliation without changing approved inputs.
- **medium BH4 — patch:** Smoke-Pod projection captures Secret items but omits automount and mounts. Narrow both current tables/prose to Job-confirmed mount/automount and Pod-confirmed CA projection.
- **medium BH5 — patch:** ReadMatchingDatedTables only requires matching nonblank cells, so matching TODO/disabled TLS can pass. Reuse substantive-cell validation and independently pin measured security values.
- **medium BH6 — patch:** Required divergence/inventory key lists omit newly added owned gaps; deleting them bypasses disposition. Add exact key/owner/trigger requirements for these current records.
- **medium BH7 — patch:** CurrentSmokeResult never reads C3, so restoring historical checkpoint content leaves guards green. Bind C3 evidence reference, current command/outcome and completion date to the current smoke record.
- **medium BH8 — patch:** The new state guard immediately requires Not signed/unassigned/pending, even though the existing record validator has a reachable signed-evaluation branch. Reuse state-dependent validation and require consistent independently signed closure instead of permanently unsigned state.
- **low BH9 — patch:** Evidence expressly leaves Traefik custom routes unprobed; runner grants include those objects but no explicit unmeasured-route disposition exists. Add a direct owned-gap record with a probe/reconciliation trigger.
- **medium BH10 — patch:** New evidence section 9.4 is a current summary but is unread by the new cross-record guard. Bind its current states and ownership to section 4 and story checkpoints.
- **medium EC1 — patch:** Same demonstrated literal Not signed assertion as BH8 prevents a legitimate signed-evaluation transition supported by the pre-existing validator; grouped with BH8 for one state-dependent fix.
- **medium P1 — patch:** The synthetic signed-control builder still searches live pending-only prose and comments, so changing real records to signed makes the control test fail before validation. Separate fixed synthetic fixtures from actual-record inputs and exercise control generation with already signed input. Actual-record validation stays active.
- Resolution: all BH1–BH10, EC1 and P1 patches verified in the final 18-case class; observation gaps carry explicit owners/triggers, C3/current summaries are bound, and state controls pass for both pending and signed fixtures. No finding was deferred.
- Verification-gap layer: no findings. Each reviewer finding above was verified against the changed guards, recorded projection fields and surrounding state-dependent validator before grouping. All fixes are local record qualifications or extensions of existing guards; no new public surface, deployment, waiver or independent authority is introduced.

## Verification

Use `run-with-temp` for builds, mutation copies and scratch outputs; retain useful logs under `artifacts/story-31-1/`. Build Server.Tests in Debug with source references, then invoke its net11.0 assembly directly with `-class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo`. Run the existing `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal` regression and record comparable method discovery. Follow the baseline fallback ladder if source builds are blocked; record exact failures without weakening gates.

Live smoke: `kubectl --context=jpiquot@local apply -f deploy/openbao/smoke-test.yaml`; `kubectl --context=jpiquot@local -n openbao wait --for=condition=complete job/hexalith-keys-smoke-test --timeout=2m`; capture Job logs and admitted CA-only projection before TTL cleanup. Record failures truthfully. End with `git diff --check` and exact owned-path reconciliation.

## File Scope

Allowed to modify:

- `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-31-context.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md`
- `_bmad-output/initiative-memories/archive-v6/epics.md`
- `docs/operations/openbao.md`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-3.md`

## Cross-Tenant Negative Evidence

**Not triggered:** This documentation/evidence/test-guard refresh changes no tenant or case routing, storage/query selectors, authorization, evidence attribution, or persisted data. Production qualification and runtime stores are unchanged.

### spec-31-1-openbao-platform-hardening-and-documentation-2.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-2.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 31.1's parent record is still `in-progress`. Five 2026-09-07 review patches are unchecked: ClusterIP/"no ingress" prose still reads as namespace-wide after evidence §8.8 recorded `deployment-seal-transit` NodePort `8200:30820`; C2 review text still calls helm empty-diff a Story 31.1 `done` gate; 2026-09-06 completion notes deny later edits; evidence §8.2 asserts ClusterIP/PVC state with no probe; the 2026-09-06 ledger row has no `matched N/N`.

**Approach:** Close those five patches on the implementation of record. Keep C4b/C5b `not complete` and C7 waived until 2026-10-26. Do not set the story or sprint-status to `done`.

**Decisions (2026-09-08):**
- Session path is **review-patch close-out**, not another live re-measure. No extra kubectl. Qualify evidence §8.2 ClusterIP/PVC sentences as unprobed against the 2026-09-06 bound list.
- Independent countersignature stays **leave open**. Do not name a reviewer, impersonate `murat-tea-for-jpiquot`, or replace the C7 waiver.
- `deployment-seal-external` `.spec` stays **DW-729**; this slice does not capture it.
- Extra §8.8 objects are **option A**: add three rows to `Deployed platform state not tracked in this repository` with owner Platform Operations (`jpiquot`) and reopen triggers; pin those keys in `NamedDivergencesAndUntrackedState_CarryOwnerAndReopenTriggerPerRow`. Not a third accepted limitation.
- **Keep full spec** — accept the 1,600-token risk; the five patches stay one close-out.

## Boundaries & Constraints

**Always:**
- Availability profile as last measured: three Raft voters, `ha_enabled: true`, one Kubernetes node as the failure domain.
- Exactly two accepted-limitations rows (`Static file-based seal`, `Namespace-wide port 8200 ingress`); never call either hardened, production-HA, highly available, or production-ready.
- Helm empty-diff is Platform Operations work, **not** a Story 31.1 checkpoint. C1/C2/C3/C4a/C5a/C6 stay `complete` unless a file this slice edits proves them stale.
- Story 31.1 does not reach `done` while C4b, C5b, or C7 are undischarged.
- `docs/operations/openbao.md` stays CRLF. Secret values never appear. `kubectl get secret` is names and types only.

**Never:**
- Never edit `deploy/kubernetes/base/dapr/secretstore.yaml`, AppHost/Aspire OpenBao topology, access-telemetry secrets, `PG-ONPREM-1`, the production-deployment verifier, or Story 31.2-owned paths.
- Never weaken Restricted PSA, TLS, the image digest pin, or NetworkPolicy to pass a check.
- Never `helm upgrade`, `helm diff`, or change live NetworkPolicy / auth-delegator bindings.
- Never read Secret `.data`. Never claim a security evaluation occurred. Never add a third accepted limitation.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| ClusterIP language | Doc still says all Services ClusterIP / no ingress | Qualify to the four `hexalith-keys*` Services; NodePort stays named as extra | Guard fails if "every Service" / unqualified "no ingress" returns |
| Helm carve-out | C2 review text or helm row says done-gate | C2 review state matches the 2026-07-28 carve-out; `HelmRowMustRecordTheCarveOut` rejects `done gate` and `does not reach done until` after markdown strip | Do not weaken the positive "not a Story 31.1 checkpoint" pin |
| 2026-09-06 notes | Notes deny later doc/sprint-status edits | Append a dated correction; do not rewrite the 2026-09-06 note or Change Log row | New Change Log row carries discovery and `matched N/N` |
| §8.2 claims | ClusterIP/PVC asserted with no kubectl | Mark unprobed; do not invent kubectl output | Do not synthesize cluster facts |
| Extra objects | §8.8 NodePort / extra NP / token Secret | Three untracked-state rows plus test key pins; §8.8 may still name them | Do not invent a third limitation |

</frozen-after-approval>

## Code Map

- `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` -- implementation of record; C2 review state still says helm is an explicit `done` gate (~L258); five unchecked patches L228–232; 2026-09-06 completion notes L582–584; Change Log 2026-09-06 row L621 with no `matched N/N`
- `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` -- §8.2 L737–739 unprobed ClusterIP/PVC; §8.8 L822–835 extra objects; helm §6.4 already carved out
- `docs/operations/openbao.md` -- values bind cell L134 `all four Services are ClusterIP; no ingress exists`; seal compensating-control cell L304 `all four Services ClusterIP with no ingress`; Health L409 four `hexalith-keys*` ClusterIP (already scoped); untracked table L255–267
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` -- `HelmRowMustRecordTheCarveOut` L885–896; `OperationalSections_StayBoundToTheirRecordedRemediations` L487–508 (pins voters/`endpoints`, not ClusterIP scope); `ShouldBindManifest` ClusterIP L282; values `ShouldNotContain` NodePort L306–307 (manifest only)
- `tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs` -- `OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal` — regression only; do not delete TLS/digest/ClusterIP/Restricted-PSA pins
- `_bmad-output/initiative-memories/deferred-work.md` -- DW-729 (`31.1-CR-NP-SPEC`) stays open; do not reclaim `DW 27.3-CR17`
- Do not change: `deploy/openbao/*.yaml` unless a doc bind forces a comment-only clarification; `MeasuredRaftVoters` / `MeasuredHaMode`

## Tasks & Acceptance

**Execution:**
- [x] `docs/operations/openbao.md` -- qualify ClusterIP/"no ingress" to the four `hexalith-keys*` Services; add untracked-state rows for `deployment-seal-transit`, `deployment-seal-external`, and `deployment-seal-runner-token` with owner Platform Operations (`jpiquot`) and reopen triggers; keep CRLF
- [x] `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` -- bind ClusterIP qualification in `OperationalSections_StayBoundToTheirRecordedRemediations`; pin the three untracked keys in `NamedDivergencesAndUntrackedState_CarryOwnerAndReopenTriggerPerRow`; harden `HelmRowMustRecordTheCarveOut` so `does not reach done until` fails after markdown strip
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` -- restate C2 review state to the measured-gap half (helm is not a 31.1 `done` gate); append a 2026-09-08 completion-note correction; add a Change Log row with `-list methods` discovery and File List `matched N/N`; check off the five patches
- [x] `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` -- mark §8.2 ClusterIP/PVC as unprobed; point §8.8 at the untracked-state rows; keep DW-729 for the uncaptured `.spec`

**Acceptance Criteria:**
- Given `docs/operations/openbao.md`, when Health, the `server.service.type: ClusterIP` bind cell, and the seal compensating-control cell are read, then ClusterIP/"no ingress" is scoped to `hexalith-keys*` and does not deny `deployment-seal-transit`.
- Given C2 and helm rows, when review state and `HelmRowMustRecordTheCarveOut` run, then helm empty-diff is not a Story 31.1 `done` gate, including the phrase `does not reach done until` after markdown strip.
- Given the 2026-09-06 completion notes, when the story file is read, then a later dated note records the doc/health/sprint-status edits those notes omitted, and a new Change Log row has discovery plus `matched N/N`.
- Given evidence §8.2, when it is read, then ClusterIP/PVC are not presented as kubectl-proven.
- Given the untracked-state table, when it is read with the guard, then it names `deployment-seal-transit`, `deployment-seal-external`, and `deployment-seal-runner-token` with owner and reopen trigger, and is not a third accepted limitation.
- Given C4b, C5b, and C7, when this slice finishes, then those states are unchanged and sprint-status is not `done`.

## Implementation Notes

2026-09-08 review-patch close-out. ClusterIP/"no ingress" scoped to `hexalith-keys*`. Three untracked-state rows added. C2 review state restated so helm empty-diff is not a Story 31.1 `done` gate. Evidence §8.2 ClusterIP/PVC marked unprobed. C4b/C5b remain `not complete`; C7 remains waived until 2026-10-26.

## Spec Change Log

- 2026-09-08: Executed the review-patch close-out path. Execution checkboxes marked complete. Story status left `in-progress`.

## Review Triage Log

- **medium** BH2/EC3 — `ClusterIpClaimMustStayScopedToHexalithKeysServices` already requires `hexalith-keys*` in the cell, then only checks that a `no ingress` sentence also contains `hexalith-keys`. Restoring `the four hexalith-keys* Services are ClusterIP; no ingress exists` stays green. Verified at `OpenBaoPlatformDocumentationTests.cs:1008-1025`.
- **medium** BH3 — Health expected results still require the four `hexalith-keys*` Services to remain ClusterIP and never name `deployment-seal-transit` NodePort `8200:30820`, so `kubectl get service` showing a NodePort looks like a health failure. Verified at `docs/operations/openbao.md:410-412`.
- **medium** BH5 — `ShouldContain("matched N/N")` is satisfied by the 2026-09-08 completion-note sentence; deleting Change Log `Matched **5/5** this-phase paths` stays green. Historical 2026-07-28 rows already contain other `Matched **N/N**` spellings. Verified at `OpenBaoPlatformDocumentationTests.cs` story assertions vs story Change Log 2026-09-08.
- **medium** BH15 — §8.8 notes for `deployment-seal-external` still say "that policy's spec is unchanged", which reads as if the extra NetworkPolicy were measured, while `.spec` is DW-729 / uncaptured. Verified at `31-1-openbao-platform-evidence.md:833`.
- **low** BH1 — 2026-09-08 Change Log `matched 5/5` names three planning exclusions while the worktree also has concurrent CI/Dapr/PRD/FrontComposer changes. Ledger readers can mis-attribute that tree to this slice. Direct named-exclusion sentence.
- **false** BH4 — selector/endpoints for `deployment-seal-transit` were never in the 2026-09-06 transcript; frozen intent forbids extra kubectl, so this close-out cannot invent them.
- **false** BH14-epic — `epic-31-context.md` restart-recovery/live-vault sentences came from compile-epic-context at workflow start, not from this spec's File List or tasks. Story 31.2 already owns the migration proof.
- **defer** BH6/EC4/VG1 — sibling WebAppFactory hosts omit `ApplicationTokenOverride`. Concurrent Dapr-token overlay work in this worktree, not Story 31.1. Settled by adding the EventStore/HealthCheck overlay to Telemetry/Consistency/MCP factories.
- **defer** BH7/EC1 — empty `ApplicationTokenOverride` skips token checks including Production. Concurrent middleware change; not this spec.
- **defer** BH8 — `DaprTokenEnvironmentCollection` comment vs double `UseSetting`. Concurrent Dapr test-host work.
- **defer** BH9/EC2 — `init-dapr-runtime.sh` does not wait for placement/scheduler ports. Concurrent CI work.
- **defer** BH10 — addendum release-date contradiction vs later PRD handoff. Concurrent planning review.
- **defer** BH11 — README missing MIT pledge required by `prd.md`. Concurrent PRD close-out.
- **defer** BH12 — G1 protocol has no owning story. Concurrent PRD rewrite.
- **defer** BH13 — Aspire fixture post-reconnect does not call OpenBao sidecar matrix wait. Concurrent integration-test work.

## Design Notes

Keep `ShouldBindManifest(..., "ClusterIP")` — it still binds the chart's Service type. Qualify the **prose** that overclaims every Service in the namespace. Append-only for 2026-09-06 notes and Change Log; do not backfill that row. Extra objects join the untracked-state table, not accepted limitations. `deployment-seal-external` reopen may name DW-729 until `.spec` is captured.

## Verification

**Commands:**
- `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` -- expected: build succeeded
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo` -- expected: all facts pass
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal -parallel none -noLogo` -- expected: pass
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` -- expected: recorded in the new Change Log row

**Manual checks (if no CLI):**
- Confirm `sprint-status.yaml` key `31-1-openbao-platform-hardening-and-documentation` is not `done`.
- Confirm evidence contains no Secret `.data`.

### spec-31-1-eval-01-peer-tls-remediation.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-eval-01-peer-tls-remediation.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The shared deployed certificate covers Pod-0 and the Service, but not
Pod-1/Pod-2. Live retry_join verifies those missing peer identities, producing the
EVAL-01 CA-verifying hostname failures.

**Approach:** Integrate the prepared SAN additions into the real certificate
issuing source under the existing CA. Approve a complete secure install/rollback
plan, reload the certificate without restarting the platform, then record exact
fresh peer and Service verification against the resulting profile.

## Boundaries & Constraints

**Always:** Limit work to EVAL-01. Preserve all attested reports, covered prefixes,
secret-safety rules and peer-specific CA verification. Approval must precede live issuance/install/reload. The owner must
identify the authoritative renewal source and protected install/restore procedure.

**Never:** Read Secret payloads, keys, credentials or audit contents; invent owner
approval or independent sign-off; replace the CA; use the disposable verifier PKI;
weaken hostname verification; upgrade images/chart; reconcile unrelated live HCL
drift; restart Pods or change Raft membership as a certificate-only workaround.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Corrected identity | Existing CA signs all intended names | All peer DNS and Service checks pass | Reject wrong leaf/CA or dropped existing SAN |
| Install/reload failure | Wrong leaf, stale projection or unhealthy control | Stop before next Pod | Restore original leaf/key through owner custody |
| Incomplete authority | Issuing/restore source or approval absent | Prepare local artifacts only | No live mutation |

</frozen-after-approval>

## Open Questions

- What repository/path/revision or Platform Operations procedure authoritatively
  issues and renews `openbao-server-tls`, and what are its exact credential-safe
  install/restore commands and intended public CA fingerprint? Options: identify
  the existing owner procedure (complete and approve the executable plan) / retain
  the proposal locally until the owner supplies it (no live rollout). No private
  key, token or Secret payload is requested.

## Story 31.1 decision on 2026-11-22

EVAL-01 remained open with Platform Operations owner Jérôme Piquot (`jpiquot`) at Story 31.1 closeout. The decision did not approve or execute peer-TLS remediation.

## Code Map

- `deploy/openbao/values.yaml`: Memories-owned inactive candidate; only peer-0
  retry_join, listener and CA paths. Preserve bytes; live HCL peers 1/2 are an
  already documented divergence, not a reason to deploy the broader candidate.
- `docs/operations/openbao.md`: existing ownership and secret-read restrictions;
  out-of-repository Platform Operations TLS input, no tracked producer.
- `deploy/openbao/server-tls-identities.cnf`: proposed public SAN policy preserving
  all ten observed SANs and adding eight Pod-1/2 DNS names; not an installed issuer.
- `docs/operations/openbao-peer-tls-eval-01.md`: proposed rollout/rollback, exact
  guarded child-process HUP and verification commands; incomplete custodian step
  is explicitly blocked. PID 1 is a shell; OpenBao is its `/usr/bin/bao` child.
- `tools/openbao/verify_peer_tls.py`: read-only argument/timestamp/result recorder;
  nine CA-verifying probes, public leaf metadata, image IDs and HCL fingerprints.
- `_bmad-output/implementation-artifacts/tests/31-1-security-evidence-refresh-2026-11-16.{md,json}`:
  starting evidence, preserved unchanged along with prior attested evaluations.
- `tools/production-deployment-openbao.ps1`: unrelated disposable CA/test topology;
  do not reuse it for the deployed Raft platform.

## Tasks & Acceptance

**Execution:**

- [x] `deploy/openbao/server-tls-identities.cnf` — prepare the public SAN change.
- [x] `tools/openbao/verify_peer_tls.py` — prepare and run the read-only preflight recorder.
- [ ] `docs/operations/openbao-peer-tls-eval-01.md` — resolve the owner issuing and
  restore source, bind exact custodian commands and obtain complete-plan approval.
- [ ] Owner issuing source — apply approved durable SAN policy and credential-safe
  leaf replacement, retaining protected rollback custody; then staged reloads.
- [ ] `_bmad-output/implementation-artifacts/tests/31-1-eval-01-peer-tls-addendum-2026-11-16.{md,json}`
  — retain preparation evidence and append authentic post-rollout results and receipts.

**Acceptance Criteria:**

- Given the original certificate, when preflight runs, then peer-1/2 hostname
  mismatches and successful Service controls are retained without sensitive output.
- Given identified custody and approved exact rollout/rollback, when the owner
  deploys the corrected leaf, then each peer verifies its own DNS name against
  the intended unchanged CA, every Service control passes, and image/HCL identity
  remains within the approved profile.
- Given actual approved execution, when evidence is published, then commands,
  timestamps, approval/custodian provenance and measured results are recorded
  separately while original reports and independent-review states retain their bytes.

## Implementation Notes

Preparation is authorized by the request. No live mutation or rollout approval
is inferred. Intent gap: external issuing and restore source. Irreversibles:
certificate issuance/install and process reload. Footprint: public SAN config,
read-only evidence tool, operation plan, this spec and separate evidence addendum;
the actual issuing-source edit cannot be located yet.

2026-11-17 Europe/Paris: user approved the proposed narrow Secret ownership
metadata read. Both Secrets have no ownerReferences and show `kubectl-create`
at `2026-07-19T13:38:40Z`; no signing/restore procedure was discovered. The API
endpoint is already `192.168.1.30:6443`. The existing ClusterIssuer serves the
application PKI, whose public CA identity differs from the server issuer. See
`tests/31-1-eval-01-secret-ownership-2026-11-17.{md,json}` relative to this spec.
This permission grants neither Secret-content access nor a live rollout. The
issuing-source question and complete-plan approval remain open.

## Spec Change Log

## Review Triage Log

## Verification

- `PYTHONDONTWRITEBYTECODE=1 python3 tools/openbao/verify_peer_tls.py --phase preflight --output <new-evidence-path>`
  — original peer failures expected; no sensitive payload retained.
- `run-with-temp bash artifacts/story-31-1/eval-01-peer-tls-2026-11-16/verify-prepared.sh`
  — synthetic certificate parsing/name and negative controls, recorder syntax and
  failure-output safety; synthetic key material stays below wrapper TMPDIR.
- After approved execution, run the full recorder as specified by the operation plan;
  expect nine successful healthy CA-verifying probes and approved public leaf identity.

### spec-31-1-openbao-security-guard-remediation.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-security-guard-remediation.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 31.1's credential detector discloses detected values through assertion diagnostics (EVAL-03). Its security-record validator rejects legitimate reviewer appointment and separately signed checkpoints (EVAL-04).

**Approach:** Make failure diagnostics secret-safe and validate appointment, individual signatures and parent completion separately. Retain the existing unsigned and fully signed formats and add adversarial regression controls.

**Decision:** The user's 2026-11-16 “yes” authorizes these two local guard fixes and preservation of the full closeout history. The prior closeout draft remains pending; this bounded remediation can complete independently of real security sign-off.

## Boundaries & Constraints

**Always:** Preserve detection patterns, digest/identifier exceptions, exact section/row bindings, rejected owner/persona identities, expired waiver and Administrator accountability. A pending checkpoint has no completion date; a completed checkpoint needs its own verified signer, valid date, current-profile/scope and independence evidence. Different independent signers/dates may cover different checkpoints. Parent completion requires all mandatory checkpoints. Synthetic approval never changes real gates. Keep the parent story, epic and sprint in-progress; C4b/C5b/C7 remain pending. Preserve CRLF, public test identities, signed report bytes and recorded measurements.

**Never:** Print candidate values or scanned text through assertion expression capture, collection rendering, inner exceptions or custom messages. Invent sign-off, renew a waiver, deploy, read credentials, send messages, stage/commit/push, alter dependencies, runtime or Story 31.2 activation. This test/documentation-only change needs no running AppHost.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected result | Failure handling |
|----------|---------------|-----------------|------------------|
| Detected material | Synthetic PEM, token, init label, UUID, long hex/base64 | Actual guard refuses it; diagnostic contains safe path/category/count only | Canary and surrounding text absent from full exception rendering |
| Published metadata | Existing labelled digests and UUID metadata | Remain accepted | No detector weakening |
| Appointment | Consistently assigned independent reviewer; no signature | Pending records accepted | Appointment supplies no completion date or closure |
| Partial signature | Only C4b signed; C5b/C7 pending | Separate evidence and summaries agree; parent in-progress | Missing provenance, stale summary, pending date or early parent closure refused |
| Separate authorities | Valid checkpoint signatures with differing signer/date | Each validated independently | Owner/persona, invalid/future dates or missing scope rejected |
| Existing states | Entirely unsigned or entirely signed controls | Remain accepted | Inconsistent records and unsupported closure fail closed |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs`: actual guards and synthetic controls. `PlatformRecords_ContainNoSecretShapedMaterial` currently calls string/collection assertions with scanned content and joins detected values; `ShouldHaveNoMatch` is already boolean-based. Reuse detectors and `MarkdownContractDocument`, extracting a pure guard called by the real-record test so captured synthetic failures exercise the real path. `ValidateCurrentSecurityRecords` currently uses one global `signed` branch, hard-codes unassigned and requires one signer/date for all gates. Keep the legacy whole-review format while adding explicit per-checkpoint evidence for partial reviews. Keep current summaries bound to exact sections and cells.
- Same class may use focused partial files beside it for additional controls; one C# type per file and XML documentation still apply. Existing controls are fixed in-memory fixtures independent of mutable repository state.
- `docs/governance/openbao-independent-security-review.md`: required independent signed return and prior findings; add a dated remediation note without rewriting historical findings or implying sign-off.
- `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md`: append completion/phase evidence and reconcile cumulative File List. Preserve its large historical sections and checkpoint cells.
- `_bmad-output/implementation-artifacts/tests/31-1-assistant-security-evaluation-2026-11-16.{md,json}`: immutable attested findings; do not edit.

## Tasks & Acceptance

**Execution:**

- [x] `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` (and focused partial files if needed) — fix EVAL-03/EVAL-04 and add executable positive/negative controls for every matrix row, including per-gate provenance and actual failure-output secrecy.
- [x] `docs/governance/openbao-independent-security-review.md` — record exact guard remediation scope and validation while retaining pending approval and platform findings.
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` — append actual commands/results, method/case delta, File List and continuing external dependency.
- [x] This spec — record exact verification and completed tasks; retain parent status and the separate closeout draft.

**Acceptance Criteria:**

- Given existing real unsigned records, when corrected guards execute, then they pass with no changed security checkpoint or migration activation state.
- Given each matrix control, when the production guard path executes, then its expected acceptance/refusal is demonstrated by passing tests, without synthetic credential disclosure.
- Given completed local remediation, when findings are reported, then EVAL-03/EVAL-04 have bounded regression evidence and independent sign-off plus other platform findings remain open.

## Implementation Notes

Planning uses actual `global.json`/build configuration: .NET SDK 11.0.100, net11.0, Debug with `UseHexalithProjectReferences=true`; older project-context version prose is historical. No irreversible actions or remaining intent gaps. Preserve the already-refreshed epic context and closeout draft from the preceding turn.

## Spec Change Log

- 2026-11-16: Implemented only the approved EVAL-03/EVAL-04 local guard remediation. Frozen intent and parent status are unchanged. Separate partial files keep the single test type focused; no runtime or external approval state changed.

## Review Triage Log

| Finding | Verdict | Route | Evidence |
| :--- | :--- | :--- | :--- |
| BH-01 | medium | patch | Reviewer parsing removes underscores; the permitted signature grammar and matching independence/provenance retain them, so consistent identities fail. Group IDENTITY. |
| BH-02 | medium | patch | Per-checkpoint C7 scope checks only platform-wide; the authoritative C7 checkpoint also requires both limitations and the AC2 qualifier. Group SCOPE. |
| BH-03 | medium | patch | Substring scope checks accept the reproduced does-not-cover statement because all required terms remain present. Require the affirmative canonical scope clause. Group SCOPE. |
| BH-04 | medium | patch | The newly required provenance source/method accept not-yet-available and verification-pending fragments as substantive; this contradicts completed provenance. Group PROVENANCE. |
| BH-05 | medium | patch | A per-gate independence declaration with a contradictory owner basis passes the current prefix/length checks. Reject explicitly contradictory or unresolved evidence. Group INDEPENDENCE. |
| BH-06 | medium | patch | The pending-date regex permits completion date is followed by an ISO date. The pending state must reject a stated completion date. Group PENDING-DATE. |
| BH-07 | medium | patch | The new prerequisite prefix check accepts complete only after missing evidence is supplied. Preserve complete or complete followed by the existing explanatory dash delimiter. Group PREREQUISITES. |
| BH-08 | medium | patch | Prerequisite review and evidence cells are not consulted by the new parent-completion check, so a pending review can coexist with done. Require verified review and substantive evidence. Group PREREQUISITES. |
| BH-09 | medium | patch | The new per-checkpoint branch skips the reopen-trigger checks, accepting an explicit replacement waiver despite remaining pending peers. Group REOPEN. |
| BH-10 | medium | patch | Sprint matching counts only declarations with the expected value and ignores a duplicate opposite-value declaration. Group TRACKING-UNIQUENESS. |
| BH-11 | medium | patch | Per-gate summary matching recognizes is but ignores the reproduced contradictory remains-pending claim. Bind current checkpoint statements consistently. Group SUMMARIES. |
| EC-01 | medium | patch | Independently reproduced underscore identity corruption at reviewer parsing; same concrete failure as BH-01. Group IDENTITY. |
| EC-02 | medium | patch | Independently reproduced opposite-value duplicate sprint key passing; same concrete failure as BH-10. Group TRACKING-UNIQUENESS. |
| EC-03 | medium | patch | Pending-date detection also permits numeric non-ISO dates after an explicit completion-date label. Group PENDING-DATE. |
| VG-01 | medium | patch | Pre-verified regression gap: new C7 fallback is exercised by no synthetic control, while all current real records stay pending. Extract the existing C7 routine and exercise its separate-signature branch. Group C7-CALLER-COVERAGE. |
| VG-02 | medium | patch | The verification reviewer reproduced the allowed underscore reviewer failing; inspected parser confirms destructive Markdown removal. Group IDENTITY. |

## Verification

Use `run-with-temp` for every disposable job and retain logs in `artifacts/story-31-1/guard-remediation-2026-11-16/`. Build Server.Tests with `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/build" --disable-build-servers -m:1 /nr:false -p:MinVerVersionOverride=1.0.0` (audit enabled). Copy solution marker and required records/manifests under TMPDIR so root discovery reads current files. Invoke the built assembly with `-class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo`; run method `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal`. All cases must pass without skips, and build with zero warnings/errors. Capture comparable before/after focused method discovery where practical. Run `git diff --check`, CRLF and immutable-report hashes, and compare authoritative checkpoint rows/status to baseline. No runtime/tenant routing surface changes; tenant-isolation evidence is not applicable.


### Executed results — 2026-11-16

All four implementation tasks are complete. The parent story remains **in-progress**, C4b/C5b/C7
remain **pending / not complete** without completion dates, and the independent evaluator remains
unassigned. Administrator retains scheduling accountability. The separate closeout draft remains
pending, and independent sign-off plus the other platform findings remain open.

- Exact jobs: `run-with-temp bash artifacts/story-31-1/guard-remediation-2026-11-16/verify.sh before`
  and the same command with `final`. The script records the required Debug/source build command
  above with audit enabled, copies the solution marker and every required record/manifest under
  TMPDIR for root discovery, and invokes the built assembly for the focused class, method discovery
  and pinned deployment regression. Both baseline and final builds passed with **0 warnings/errors**.
- Comparable focused **xUnit methods: 18 → 27 (+9)**, none removed; **executed cases: 18 → 74 (+56)**.
  Final documentation result: **74 total, 0 errors, 0 failed, 0 skipped, 0 not run**. The pinned
  `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal`
  regression passed **1/1** without errors/failures/skips. An intermediate implementation passed
  66 cases; final results include the additional authority/consistency controls. Final source hashes
  were recorded before the final build and verified unchanged afterward.
- Focused sorted method-set SHA-256:
  `5c78500c285a108d669f1e7aa2f3885b3d8869ea366f31c77d62f216c4b67916` →
  `9fdedc364fc7bdbab2a3b21ca190c69b2c82a70aba06406e2f0be037c8765896`.
- Secret controls exercise `ValidateSecretSafeRecord`, which is called by the real published-record
  test: fourteen PEM/token/init/UUID/hex/base64 cases assert full exception rendering excludes the
  candidate and surrounding text and has no inner exception. Published digest/UUID labels remain
  accepted; multi-value failure counts are checked without rendering scanned text or collections.
- Fixed review controls demonstrate unsigned and legacy signed acceptance, independent appointment,
  each separately signed checkpoint and distinct independent signers/dates. Twenty-two per-gate
  corruptions cover missing/mismatched provenance and independence, invalid/stale/future dates,
  missing profile/checkpoint/limitation scope, pending completion dates, stale summaries/consequence/
  limitation text and early parent closure. Seven owner/persona username/email authorities are
  refused in both appointment and whole-review signature controls; all six documentation prerequisites
  are independently required before parent completion. Controls use a fixed synthetic date for
  differing signature dates, while real records use today's UTC date.
- Legacy whole-review signed records now explicitly require `Evaluator provenance` with the verified
  signer, durable signed source and signature-verification method, alongside existing independence
  evidence. Per-checkpoint records use separate evaluation/provenance/independence fields and exact
  per-gate summaries. The guard verifies recorded consistency; authentic external signature
  verification remains the maintainer's obligation before any real gate transition.
- `run-with-temp python3 artifacts/story-31-1/guard-remediation-2026-11-16/verify-integrity.py`
  passed. All authoritative checkpoint rows and parent status match the before snapshot; measured
  evidence, operations runbook, epic/sprint records, refreshed context and separate closeout draft
  preserve their bytes. Both attested files retain their before hashes; all four earlier report
  files also match baseline bytes after Git checkout filters. All six owned C#/Markdown files are
  CRLF with no doubled carriage returns. `git diff --check` passed. The initial integrity harness
  compared LF Git blobs to CRLF worktree bytes and failed; checkout-filtered baseline comparison
  corrected the harness without editing any report. Its first result is retained separately.

Evidence and exact scripts/logs: `artifacts/story-31-1/guard-remediation-2026-11-16/`, including
`before-*`, `final-*`, `settled-source-sha256.json`, `discovery-summary.json`, and `integrity.json`.
The story's completion note, 31-path cumulative File List and appended phase ledger retain the full
history. Six implementation paths are owned by this bounded phase; preceding context/closeout edits
and immutable report history receive no new implementation credit. No runtime or tenant routing
surface changed, so tenant-isolation evidence is not applicable.


### Review corrections and focused validation — 2026-11-16

The earlier **74-case** class execution remains historical evidence, with its logs and source hashes
unchanged. The review phase fixes the demonstrated gaps without changing frozen intent or real
checkpoint/approval state:

- Remove bold/code wrappers without rewriting underscore usernames or emails; fixed appointment,
  legacy signature and individual-signature controls accept both forms.
- Require the affirmative canonical scope clause, including both accepted limitations and the
  amended AC2 qualifier for C7; reject missing C7 scope and explicit negative coverage clauses.
- Refuse explicitly unresolved/unverified provenance and contradictory/unresolved independence,
  while retaining completed references and an explicit “not the platform owner” basis.
- Reject numeric dates after a pending completion label, including `completion date is 2026-11-16`
  and `completion date: 11/16/2026`; preserve historical waiver prose.
- Require canonical unconditional `complete` and `verified` states, allowing their real
  ` — explanation` forms, plus substantive evidence for each parent prerequisite.
- Validate expired-waiver/pending-review and profile-reassessment triggers for per-checkpoint states;
  reject waiver renewal or “no further review needed” claims. Require one exact Story 31.1 sprint
  declaration and reject extra conflicting current checkpoint statements in every checked summary.
- Extract the real C7-state validation into `ValidateSecurityReviewerEvidence`. A fixed C7-only
  record exercises that routine, accepting its separate evaluation and refusing a missing signature.

Exact focused command:
`run-with-temp python3 artifacts/story-31-1/guard-remediation-2026-11-16/review-corrections/verify-review.py`.
It builds Server.Tests in Debug with source references, audit enabled and disposable TMPDIR output,
then executes only review-state methods and the two affected real current-state/C7 facts. Result:
**76 cases across 20 selected methods, 0 errors, 0 failures, 0 skips, 0 not run**; build **0 warnings,
0 errors**, 1m16.97s. Ten added methods supply 32 declared controls. The selected-case count is not
comparable to the earlier whole-class 74-case count; no class-wide or deployment-regression rerun is
claimed here. The parent runs the complete prescribed verification separately.

Exact argument arrays, selected methods, logs and stable source hashes are retained under
`artifacts/story-31-1/guard-remediation-2026-11-16/review-corrections/`. The same six implementation
paths are owned; the cumulative File List remains 31 paths. Real checkpoint cells, parent status,
measurements, report bytes, preceding context/closeout edits and activation criteria remain
unchanged. CRLF and `git diff --check` passed. Independent sign-off and the other platform findings
remain open; C4b/C5b/C7 remain pending without completion dates.


### Parent verification and bounded completion — 2026-11-16

All 16 review findings, independently triaged above and grouped by ten root causes, are fixed.
No review finding was deferred. Parent verification used the settled review-source hashes and
`run-with-temp bash artifacts/story-31-1/guard-remediation-2026-11-16/verify.sh parent-final`:
Debug/source build with audit enabled passed with **0 warnings/errors**; the complete documentation
class passed **106 cases**, and the pinned deployment regression passed **1 case**, with zero errors,
failures, skips or not-run cases. Comparable focused discovery is **18 → 37 methods (+19)**, no
removals; cases are **18 → 106 (+88)**. Final method-set SHA-256: `3b0b17ed79298d6969485337c5c0c4e7b4f46186cbddd91d297732f897e579a2`.

`run-with-temp python3 artifacts/story-31-1/guard-remediation-2026-11-16/verify-parent.py` confirms
all source hashes, attested/historical report bytes, measured inputs, preceding context/closeout
edits, checkpoint rows and parent status remain preserved; all six owned files use CRLF and
`git diff --check` passes. Exact results are in `parent-verification.json` and `parent-final-*` logs
beside that script. Every matrix row and the additional review controls executed successfully.

Only this bounded remediation spec is done. The approved parent-status invariant takes precedence
over the workflow's generic sprint promotion: Story 31.1, its epic and sprint remain in-progress,
and C4b/C5b/C7 remain pending without completion dates. The frozen no-stage/no-commit/no-push
constraint is retained; no local commit or remote operation was performed. Independent evaluation,
the pending closeout draft and other platform findings remain separate obligations.


### Technical sign-off — 2026-11-16T21:16:18Z

**Signed by:** Codex (AI assistant), as implementer and coordinating technical reviewer.
**Decision:** I sign off the completed EVAL-03/EVAL-04 guard remediation and its 16 resolved
implementation-review findings, with none deferred. The recorded 106 documentation cases plus
1 deployment regression passed, with zero build warnings/errors or failed/skipped cases.
The exact verified source hashes were rechecked at signing; the source remains uncommitted.

**Form:** Typed, non-cryptographic assistant attestation. Its covered pre-sign-off prefix is
**20976 bytes**, SHA-256 `bff27d9737569d885419b3a737a2549cbb5a80b0d2c14c1da61c2c8d9598c3b2`,
preserving UTF-8/CRLF bytes. The appended signature is outside that prefix. Attribution, source
and evidence hashes, covered prefixes and resulting document hashes are retained in
`artifacts/story-31-1/guard-remediation-2026-11-16/technical-signoff.json` and the dated sign-off
section of `docs/governance/openbao-independent-security-review.md`.

This attests the bounded local implementation and recorded verification. It supplies no independent
human signature or owner attestation; C4b/C5b/C7, parent status, the separate closeout draft and
other platform findings retain their existing states. No commit or remote action was performed.

### spec-31-1-openbao-platform-hardening-and-documentation.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation.md`. This is earlier evidence, not a second plan.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 31.1 already documented the deployed OpenBao `hexalith-keys` platform and bound it with executable guards, but it is still `in-progress`: C4b/C5b have no independent countersignature, C7 is a waiver expiring 2026-10-26, and `docs/operations/openbao.md` still calls the helm empty-diff a Story 31.1 `done` gate after that outcome was carved out to Platform Operations.

**Approach:** Keep `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` as the implementation of record. Re-run the existing read-only kubectl probes against `jpiquot@local`, then align the helm wording with the 2026-07-28 carve-out. Do not invent a security evaluation, migrate the runtime secret store, or mutate the cluster.

**Decisions (2026-09-06):**
- Session path is **bounded live re-measure**. Repeat the story's existing read-only kubectl probes only (nodes, replicas, HA, NetworkPolicy, automount, secret names/types). If they match the 2026-07-28 table, stamp the re-measure in evidence and do the wording fix. If they drifted, update `docs/operations/openbao.md`, `deploy/openbao/values.yaml`, and `Measured*` constants together. If kubectl fails, record a blocker and fall back to wording-only. No helm apply. No live NetworkPolicy or auth-delegator writes.
- Independent countersignature is **leave open**. C4b/C5b stay `not complete`. C7 stays waived until 2026-10-26. Do not name a reviewer, impersonate `murat-tea-for-jpiquot`, or draft a replacement waiver.

## Boundaries & Constraints

**Always:**
- Availability profile as measured: three Raft voters, `ha_enabled: true`, all on one Kubernetes node (the whole failure domain) — unless this re-measure proves otherwise, in which case the bound trio updates together.
- Exactly two accepted-limitations rows (`Static file-based seal`, `Namespace-wide port 8200 ingress`), each with owner, consequence, compensating controls, and reopen trigger; never call either hardened, production-HA, highly available, or production-ready.
- No secret values in docs, evidence, or snapshots. `kubectl get secret` is names and types only.
- C1/C2/C3/C4a/C5a/C6 stay `complete` unless this re-measure proves them stale. C4b/C5b stay `not complete`. C7 stays waived until an independent evaluation or 2026-10-26.
- Story 31.1 does not reach `done` while C4b, C5b, or C7 are undischarged. Story 31.2 may enter implementation on the 2026-08-01 gate (C1/C2/C3/C4a/C5a/C6).
- `docs/operations/openbao.md` stays CRLF.

**Never:**
- Never edit `deploy/kubernetes/base/dapr/secretstore.yaml`, AppHost/Aspire OpenBao topology, access-telemetry secrets, `PG-ONPREM-1`, or the production-deployment verifier.
- Never weaken Restricted PSA, TLS, the image digest pin, or NetworkPolicy to pass a check.
- Never `helm upgrade`, `helm diff` (helm is absent), or change live NetworkPolicy / auth-delegator bindings.
- Never read Secret `.data` (`openbao-seal`, `openbao-operator-credentials`, `openbao-server-tls`, `hexalith-keys-pki`).
- Never claim a security evaluation occurred, close C4b/C5b/C7, or revert to single-voter Raft.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Re-measure matches | Read-only probes equal the 2026-07-28 table | Evidence records UTC timestamp, context `jpiquot@local`, and "unchanged"; then wording fix only | N/A |
| Re-measure drifted | Replica count, HA, node, NP, or automount differs | Update doc, `values.yaml`, and `Measured*` together; keep two limitation rows | Do not update only one of the three |
| kubectl unreachable | Probe command fails | Record blocker with owner/reopen; fall back to wording-only | Do not synthesize cluster facts |
| Helm done-gate wording | Divergence still says Story 31.1 `done` gate | Row stays keyed `has not been re-applied`, owner Platform Operations, reopen is empty `helm diff`; not a 31.1 checkpoint | Guard fails if the key vanishes |
| C7 waiver in date | Evidence section 4, expiry 2026-10-26 | Waived branch accepted; no evaluation claimed | Do not back-date or delete the waiver |
| Secret-shaped paste | PEM, `hvs.`/`s.`, Unseal Key labels | `PlatformRecords_ContainNoSecretShapedMaterial` fails | Delete the paste; do not weaken the guard |

</frozen-after-approval>

## Code Map

- `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` -- implementation of record; checkpoints C1–C7; probe list in Dev Notes
- `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` -- smoke §§3/3.1, C7 waiver §4, open obligations §6.4 (helm row is Platform Operations reopen, not a 31.1 checkpoint), bounded re-measure §8
- `docs/operations/openbao.md` -- measured profile, named divergences line 279, accepted-limitations table
- `deploy/openbao/{values,namespace,service-account-hardening,smoke-test}.yaml` -- owned manifests; values HA `replicas: 3`, static seal, CA-only smoke Job; cert-manager NP is live-first `PENDING PLATFORM CHANGE`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` -- file-only guards; `MeasuredRaftVoters="3"`; `ShouldBindManifest`; does not observe the cluster
- `tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs` -- `OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal`
- `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-story-31-1-scope-ratifications.md` -- helm reproduce-release carve-out
- `_bmad-output/initiative-memories/sprint-change-proposal-2026-08-01-story-31-1-checkpoint-split-and-epic-31-activation-gate.md` -- C4a/C5a vs C4b/C5b; 31.2 gate

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` -- run the existing read-only kubectl probes against `jpiquot@local`; record UTC timestamp, context, and match-or-drift vs the 2026-07-28 table; names/types only for secrets
- [x] `docs/operations/openbao.md` and `deploy/openbao/values.yaml` and `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` -- if drifted, update the bound trio together; if matched, leave measured literals as they are
- [x] `docs/operations/openbao.md` -- reword the `has not been re-applied` divergence so helm empty-diff is a Platform Operations reopen, not a Story 31.1 `done` gate
- [x] `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` -- same helm reword in §6.4; do not mark that obligation discharged
- [x] `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` -- record this continuation; do not flip C4b, C5b, C7, or sprint-status to `done`

**Acceptance Criteria:**
- Given context `jpiquot@local`, when the existing read-only probes run, then evidence records a 2026-09-06 UTC result that either matches the 2026-07-28 table or updates doc, `values.yaml`, and `Measured*` together.
- Given the 2026-07-28 scope ratifications, when the named-divergences and evidence §6.4 helm rows are read, then they still record an unproven reproduce-release gap owned by Platform Operations and they no longer call it a Story 31.1 `done` gate.
- Given `OpenBaoPlatformDocumentationTests`, when it runs in Release, then every method passes and the accepted-limitations table still has exactly two keyed rows with no empty or placeholder cells.
- Given C4b, C5b, and C7, when this slice finishes, then those completion states are unchanged and no text claims an independent evaluation occurred.
- Given Story 31.2-owned and Epic 29-owned paths, when the diff is reviewed, then none of those files changed.

## Implementation Notes

2026-09-06T21:55:01Z bounded re-measure against `jpiquot@local` matched the 2026-07-28 table for nodes, replicas, HA mode, `hexalith-keys` NetworkPolicy, and automount. Measured literals left in place. Helm `has not been re-applied` rows reworded to a Platform Operations empty-`helm diff` reopen. C4b/C5b remain `not complete`; C7 remains waived until 2026-10-26. Additional namespace objects (`deployment-seal-transit`, `deployment-seal-external`, `deployment-seal-runner-token`) recorded in evidence §8.8 only. Matrix coverage: matching re-measure and helm wording are pinned in `OpenBaoPlatformDocumentationTests`; trio-bind covers the unused drift branch; the kubectl-unreachable branch was not taken (probes succeeded).

Review patch pass: helm-row guards strip markdown and require `not a Story 31.1 checkpoint`; §8 pins the bound-comparison sentence and records that secret inventory is not unchanged; ops-doc health ClusterIP claim is scoped to `hexalith-keys*`; evidence §7.4 dates the old done-gate sentence.

## Spec Change Log

- 2026-09-06: Executed the bounded live re-measure path. Execution checkboxes marked complete. Story status left `in-progress`.


## Review Triage Log

- **medium** BH8/EC1/VG1 — `ShouldNotContain("done gate")` on the ops-doc helm row and on evidence §6.4 column 0 does not match the pre-carve-out markdown `` `done` gate `` / “does not reach `` `done` `` until”, so restoring those cells stays green. Verified at `OpenBaoPlatformDocumentationTests.cs:419-428` and `:600-606`; `TrySplitTableRow` keeps backticks.
- **medium** EC2/VG1-col — evidence helm check is first cell only; owner/reopen can still say done-gate. Same methods.
- **medium** EC3/EC4/VG2 — `ShouldContain("unchanged")` over all of §8 is satisfied by image-digest, Helm-revision, and extra-policy sentences if the bound-comparison line is deleted or flipped to drifted. Verified at `:595-598` against evidence `:785`, `:808`, `:828`.
- **medium** BH7 — §8 stamps **unchanged** while §8.6/§8.8 show a new Secret name `deployment-seal-runner-token` versus the 2026-07-28 inventory. Bound fields match; the stamp overclaims the full probe set. Evidence `:698` vs `:791-809`.
- **medium** BH4-health — `docs/operations/openbao.md:408` still requires “every Service must remain `ClusterIP`” after §8.8 recorded `deployment-seal-transit` NodePort `8200:30820`. The four `hexalith-keys*` ClusterIP rows stay true; the universal sentence does not.
- **low** BH1/VG-other — evidence §7.4 still says the unproven render “remains the explicit `` `done` gate `` set by code review” (`:681`) after §6.4 was reworded in the same file. Historical 2026-07-28 transcript, current-tense leftover.
- **low** BH12 — ops doc deployed-profile still dated only 2026-07-28 with no pointer to evidence §8.
- **low** BH2 — story Review resolutions still record “Unproven reconciliation — Kept in Story 31.1 and made an explicit `done` gate.” Historical table; 2026-09-06 notes already supersede. Everyday operators read `openbao.md` and §6.4, not that table. Reject: fix is rewriting a historical resolution row, more than a live-contract correction.
- **false** BH3 — `epics.md` Story 31.1 Status still mentions helm `done`. Intent named `docs/operations/openbao.md` and evidence §6.4, not the epics Status hunk. Pre-existing planning line this slice did not edit.
- **false** BH4-promote — parking `deployment-seal-*` in §8.8 without a named divergence matches the frozen decision not to invent an owner or a third limitation.
- **low** BH5 — §8.4 paraphrases NetworkPolicy JSON; extra policy has no `.spec`. Reject: evidence completeness, not an everyday operator path; adding JSON is extra surface.
- **low** BH6 — §8.2 asserts ClusterIP/PVC without kubectl. Reject: those commands were outside the bounded probe list this slice ran.
- **low** BH9 — 2026-09-06 Change Log has no method-set SHA / matched N/N. Reject: Verification section specified focused class+method runs; filling the full ledger is extra process, not the live contract.
- **false** BH10 — spec task checkbox vs test-file edit. Reject: finding asks to edit this build’s spec.
- **false** BH11 — spec Never forbids `helm diff`. Reject: finding asks to edit this build’s spec.


## Design Notes

C4a/C5a are documentation; C4b/C5b are countersignature. Development cannot produce an independent evaluator. The re-measure uses the story's existing probe list only — no new tooling, no smoke-test Job re-apply, no helm. Continue from the existing guards; do not add a third accepted limitation without a sprint change.

## Verification

**Commands:**
- `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` -- expected: build succeeded
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo` -- expected: all facts pass
- `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal -parallel none -noLogo` -- expected: pass

**Manual checks (if no CLI):**
- Confirm `sprint-status.yaml` key `31-1-openbao-platform-hardening-and-documentation` is not moved to `done`.
- Confirm evidence records the re-measure timestamp and does not contain Secret `.data`.

### 31-1-openbao-platform-hardening-and-documentation.md

Archived original: `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md`. This is earlier evidence, not a second plan.

# Story 31.1: OpenBao Platform Hardening and Documentation

Status: done

<!-- Note: Validation is optional. Run validate-create-story for quality check before dev-story. -->

## Story

As an operator and security reviewer,
I want the deployed OpenBao platform documented at its exact configuration and its limitations recorded as accepted,
so that the secret-management boundary is reviewable on its own evidence before anything is migrated onto it.

## Acceptance Criteria

1. **Given** the deployed OpenBao `hexalith-keys` platform,
   **When** its topology is reviewed,
   **Then** `deploy/openbao/values.yaml`, `namespace.yaml`, `service-account-hardening.yaml`, and `smoke-test.yaml` are documented in `docs/operations/openbao.md` with their exact deployed configuration
   **And** the smoke test is runnable with a named command and recorded result.

2. **Given** the deployed availability profile as measured - OpenBao Raft voters co-located on a single Kubernetes node, so the node is the whole failure domain regardless of voter count,
   **When** the security reviewer evaluates it,
   **Then** the static file-based OpenBao seal - the unseal key held in a Kubernetes Secret beside the data - and the namespace-wide port 8200 ingress are surfaced explicitly as accepted limitations of that single-node-hosted profile, each with owner, consequence, compensating controls, and a reopen trigger
   **And** neither limitation is described as hardened or production-HA
   **And** the documented voter count and HA mode match the running platform rather than the tracked manifest.

3. **Given** platform documentation and evidence,
   **When** either is produced,
   **Then** no unseal key, recovery key, root or operator token, or other secret value appears in `docs/operations/openbao.md`, any evidence artifact, or any test snapshot (NFR9, project-context "Never expose secrets").

> **AC2 was amended on 2026-07-28** by the approved Sprint Change Proposal 2026-07-28 (Story 31.1
> deployed-profile ratification), because its original premise - "the single-node deployment profile" -
> was contradicted by the running platform's three Raft voters. See
> `### Ratified — AC2 deployed-profile qualifier (2026-07-28)`. Both limitations are unchanged; document
> the availability profile as measured, never as the tracked manifest declares it.

## Tasks / Subtasks

- [x] Task 1 - Re-measure the deployed platform before writing a single line of documentation (AC: 1)
  - [x] Re-run every read-only probe in `### Deployed-State Drift Measured At Creation` against context `jpiquot@local`. The creation-time measurements are dated 2026-07-28 and are a starting point, never the evidence; the platform drifted once already without any tracked file changing.
  - [x] Record, for each of the four owned files, the deployed value of every setting the file declares, and every deployed setting the file does **not** declare (HA, `retry_join`, `service_registration`, discovery RBAC, snapshot CronJob and its PVC/ServiceAccount, the `cert-manager` NetworkPolicy rule, the `hexalith-keys-pki` Secret).
  - [x] Do not print, copy, or store any secret value. `kubectl get secret` is permitted for **names and types only**; never `-o yaml`, never `-o jsonpath` over `.data`. Never read `openbao-seal`, `openbao-operator-credentials`, `openbao-server-tls`, or `hexalith-keys-pki` contents.
  - [x] Capture the current Helm release revision count and the deployed namespace annotations (`hexalith.io/composite-profile-sha256`, `helm-manifest-sha256`, `hardening-manifest-sha256`, `deployment-id`, `profile-id`) so the drift claim below is re-derived, not inherited.

- [x] Task 2 - Reconcile the four owned manifests with the deployed platform, or record the divergence as an owned gap (AC: 1)
  - [x] `deploy/openbao/values.yaml` currently declares `standalone.enabled: true`, `ha.enabled: false`, `service.active.enabled: false`, `service.standby.enabled: false`, and `serviceAccount.serviceDiscovery.enabled: false`. The deployed release contradicts every one of those. Reconcile the file to the deployed configuration - this is the reading of AC1 that leaves the repository honest.
  - [x] If reconciliation is not possible in one pass, record each unreconciled setting in `docs/operations/openbao.md` as a named divergence with an owner and a reopen trigger. Silence is not an option: AC1 says *exact deployed configuration*.
  - [x] Add the deployed-but-untracked artifacts to `deploy/openbao/` or name them explicitly as out-of-repo platform state with an owner. In scope for naming: the Raft snapshot CronJob (`30 0 * * *`), its `openbao-snapshot` ServiceAccount and `openbao-snapshots` 2Gi PVC, the `hexalith-keys-discovery-role`/`-rolebinding`, and the `cert-manager` ingress rule.
  - [x] Correct the `service-account-hardening.yaml` narrative. The file sets `automountServiceAccountToken: false` on the ServiceAccount, but the deployed pod spec sets it to `true` at pod level, which wins. The server therefore **does** receive and use a Kubernetes API token, for `service_registration "kubernetes"` backed by `hexalith-keys-discovery-role`. The doc's current claim that applying the file means "the server does not receive an unused Kubernetes API token" is false as deployed. State what the file actually achieves today.
  - [x] Do not weaken the Restricted Pod Security profile, remove TLS, change the image digest pin, or relax the NetworkPolicy to make a check pass.

- [x] Task 3 - Rewrite `docs/operations/openbao.md` against the measured platform (AC: 1, 2, 3)
  - [x] Give each of the four owned files its own documented section binding its deployed configuration: chart/image identity and digest, replica count and HA mode, storage and audit persistence, TLS posture and expiry, PSA labels and profile annotations, ServiceAccount automount reality, and the smoke-test Job's security context and endpoint.
  - [x] Correct every stale claim. At creation these were measurably false: "single-node integrated Raft"; "This is a production-shaped **single-server** deployment"; "not server or node high availability"; "loss of the single node still requires an off-cluster Raft snapshot and recovery plan" (a snapshot CronJob now exists); and the profile-annotation drift-rejection claim, which the drift below disproves.
  - [x] Add an accepted-limitations table with the exact header `| Limitation | Owner | Consequence | Compensating controls | Reopen trigger |` and exactly two rows keyed `Static file-based seal` and `Namespace-wide port 8200 ingress`. Every cell must be substantive; an empty or "TBD" cell fails the guard in Task 5.
  - [x] Static file-based seal row: the seal stanza is `seal "static"` with `current_key = file:///openbao/userconfig/openbao-seal/current.key`, mounted from Secret `openbao-seal` in the same namespace as the `data-hexalith-keys-*` PVCs. Anyone who can read the namespace's Secrets and volumes holds both the ciphertext and the key. Name the compensating controls that actually exist (Restricted PSA, RBAC scope, ClusterIP-only Service, NetworkPolicy, persistent audit device, 2-of-3 recovery threshold) and a reopen trigger tied to an external KMS/HSM-backed seal.
  - [x] Namespace-wide port 8200 ingress row: the NetworkPolicy admits **every** pod in namespace `hexalith-memories` on 8200, plus every pod in `cert-manager`. At creation that is 7 application-namespace pods, including `redis-stack-0`, `falkordb-0`, `access-telemetry-postgresql-0`, and both `memories-mcp` pods - and per architecture D31 the MCP sidecar is scoped to receive **neither** secret component. Name the reopen trigger as narrowing the selector to the pods that actually consume a Dapr secret component.
  - [x] State the availability profile precisely, per amended AC2: the documented voter count and HA mode must match the **measured** platform, not `values.yaml`. Say both halves plainly - leader election and standby failover exist between the voters, **and** all voters share one Kubernetes node, so the node is the entire failure domain and there is no node-level availability.
  - [x] Neither row, and no surrounding prose about either limitation, may describe it as hardened, production-HA, highly available, or production-ready.
  - [x] Preserve what is still true and still needed: the Dapr secret-boundary table, the rotation and recovery deadlines, the "do not delete the data/audit PVCs" instruction, and the reference links.
  - [x] The doc must remain CRLF-terminated per `.gitattributes` (`* text=auto eol=crlf`). The working-tree copy is currently LF; normalize it with the idempotent two-step `sed -i -e 's/\r$//' -e 's/$/\r/'`, never a bare append-CR.

- [x] Task 4 - Execute the smoke test and record its result as evidence (AC: 1, 3)
  - [x] Run `kubectl apply -f deploy/openbao/smoke-test.yaml` then `kubectl -n openbao wait --for=condition=complete job/hexalith-keys-smoke-test --timeout=2m`, and capture the Job's `bao status -format=json` output.
  - [x] Record the result in `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` with the exact commands, UTC timestamp, cluster context, namespace, and the observed `initialized`, `sealed`, `storage_type`, `ha_enabled`, and `version` fields. `bao status` emits no secret; do not add any command that would.
  - [x] The Job carries `ttlSecondsAfterFinished: 300` and `backoffLimit: 0`. Capture the logs before the TTL reaps it; a re-run needs the prior Job deleted first.
  - [x] If the cluster is unreachable at implementation time, record an accepted blocker with owner, consequence, and reopen trigger instead of a claimed result. Do not synthesize a status payload.

- [x] Task 5 - Bind the documentation to the manifests with an executable guard (AC: 1, 2, 3)
  - [x] Add `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs`, following the structure-aware pattern of `DeploymentConfigurationContractTests`: `MarkdownContractDocument.GetTableHeader`/`GetTableRows` for exact rows and counts, `GetSection` for narrative claims bound to their exact ATX section, and `ContractDocumentGuard.FindLeakedToolCallMarkup` for anti-corruption. Do not satisfy an authoritative claim with whole-document `ShouldContain`.
  - [x] Assert the accepted-limitations table's exact header, exactly two rows, both row keys, and that no cell is empty or a placeholder.
  - [x] Assert that the sections describing either limitation contain none of `hardened`, `production-HA`, `highly available`, or `production-ready` - the executable form of AC2's second clause.
  - [x] Assert amended AC2's third clause: the documented voter count and HA mode are bound to the **measured** platform, not to `values.yaml`. Pin the documented replica count and HA mode as exact literals so a doc that still says one voter, or a manifest reconciled without the doc following, fails the build. This clause exists because the recorded drift crossed nine Helm revisions unnoticed; an assertion that reads only the manifest would have missed all of it.
  - [x] Assert the doc names the exact smoke-test command and carries a recorded result section referencing the evidence artifact.
  - [x] Assert AC3 negatively: no PEM block markers, no `hvs.`/`s.` token prefixes, no `Unseal Key`/`Recovery Key`/`Initial Root Token` labels, and no long base64/hex run that would shape like key material, in either the doc or the evidence artifact.
  - [x] Tie each documented value to its manifest source the way `DeploymentConfigurationContractTests.ShouldAppearInBoth` does, so a manifest edit that is not mirrored in the doc fails the build.
  - [x] **Regression risk:** `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal` currently pins `values.yaml` content including `(values.Split("size: 10Gi").Length - 1).ShouldBe(2)`. Reconciling the manifests in Task 2 will break it. Update it deliberately to the reconciled contract; do not delete assertions to get green, and do not weaken the TLS, digest, ClusterIP, or Restricted-PSA assertions it already holds.

- [x] Task 6 - Record the security reviewer's evaluation (AC: 2, 3)
  - [x] The reviewer of record is **Murat TEA for Jérôme** (`murat-tea-for-jpiquot`), carried as a namespace annotation and in the doc header. Platform Operations owner is **Jérôme Piquot** (`jpiquot`).
  - [x] The evaluation must be recorded as its own checkpoint row with a date and a named evaluator; a recommendation to seek review is not a recorded evaluation.
  - [x] The reviewer must evaluate the platform as measured, not as the manifests describe it. Hand over the Task 1 measurements and the Task 2 reconciliation together.
  - [x] On the independent-review route, if no reviewer signs, record an accepted blocker with owner, consequence, and reopen trigger, and leave the row `pending` / `not complete`. Story 27.3's unassigned AC4 security approver is the precedent. For Story 31.1 the 2026-11-22 sole-owner exception supplies the disposition recorded in [platform evidence §4](../../../evidence/tests/31-1-openbao-platform-evidence.md#4-security-reviewer-evaluation-task-6-checkpoint-c7) and the [dated handoff disposition](../../../../../docs/governance/openbao-independent-security-review.md#story-311-disposition-on-2026-11-22).

- [x] Task 7 - Validate the slice and record the phase truthfully (AC: 1, 2, 3)
  - [x] Build and run the focused lane recorded under `### Testing Baseline and Planned Delta`, then re-run `ProductionDeploymentArtifactsTests` as regression evidence.
  - [x] Run `git diff --check`, reconcile the cumulative File List against `baseline_commit`, and append a `dev-story` Change Log row with runner-derived actual deltas. Do not rewrite the create-story row and do not count planned tests as actual.
  - [x] Fill every checkpoint row's review state and completion state from executed evidence. A row whose evidence did not run stays `pending` / `not complete` with a named blocker.

### Review Findings

Recorded by `bmad-code-review` on 2026-07-28 against baseline `327d1a9d` → `HEAD` `1868c8f9`, over this story's
eleven declared File List paths. Six review layers ran; none failed or returned empty. All executable evidence in
the `dev-story` row was independently re-derived and reproduced exactly (2,199 methods, `Deployment` 57, class
counts 9/9/7/9, sorted method-set SHA-256 `2f99c8cd…c2630b`, lanes 9/9/16 and whole assembly 2,754 cases 0 failed
1 skip, `git diff --check` clean, File List 11 owned + 9 named exclusions = the 20-path range). AC3 was verified
satisfied in fact: no secret-shaped material in any of the four story records.

- [x] [Review][Decision] Checkpoint C7 is `pending` / `not complete` and blocks `done` — the row is declared mandatory, `epics.md` lists the security reviewer's recorded evaluation among the required Implementation-evidence rows, and no named evaluator signed. Obtain `murat-tea-for-jpiquot`'s dated evaluation, or record an explicitly approved waiver naming approver, scope, rationale, risk, compensating controls, and a time-bounded expiry. Do not advance to `done` on the present evidence.
- [x] [Review][Decision] `DW 27.3-CR17` is `open`, names `Owner: Story 31.1 … and Story 31.2`, and its re-open trigger fires "before Story 31.1 or Story 31.2 is set `done`" — while `deferred-work.md` is a named exclusion of this story's File List, so Story 31.1 is barred from re-dispositioning it. Decide which story discharges CR17 and who edits the register. Fail-closed for `done`.
- [x] [Review][Decision] "The reconciled `values.yaml` reproduces the deployed release" is an independently demonstrable outcome that was never proven — `helm` is absent from this environment (`helm: command not found`), the only other source is the `sh.helm.release.v1.hexalith-keys.v9` Secret payload that Task 1 forbids reading, and section 2's "Deployed evidence" column infers every reconciled value from rendered objects. Either carve the manifest-reproduces-release outcome into a Platform-Operations story / register entry and reduce this story to AC1's literal documentation scope, or keep it here and gate `done` on an operator-executed `helm diff`.
- [x] [Review][Decision] The `cert-manager` NetworkPolicy ingress source was adopted into tracked configuration although the same diff documents it as consumer-less (no `Certificate` or `Issuer` in namespace `openbao`, confirmed live), and two tests now pin the literal — so executing the documented reopen trigger ("removing the rule from `deploy/openbao/values.yaml`") requires editing green tests. Decide: keep documenting reality and re-express the assertions so removal is the passing state, or narrow the live policy under Platform Operations approval.
- [x] [Review][Decision] `server.authDelegator.enabled` was reconciled `false` → `true` and pinned by two tests, granting cluster-scoped `system:auth-delegator`; no OpenBao Kubernetes auth method consumes it anywhere in the repo, and the untracked non-Helm `hexalith-keys-tokenreview` ClusterRoleBinding grants the same privilege out of band so flipping the tracked value would not revoke it. Decide whether this becomes a third accepted limitation (AC2 fixes the table at exactly two rows, so a third is a scope change) or a Named divergences row.
- [x] [Review][Decision] `deploy/openbao/smoke-test.yaml` mounts Secret `openbao-server-tls` with no `items:` projection, so the server private key `tls.key` is delivered to the throwaway status pod. Projecting only `ca.crt` is the correct shape, but the story declares this file "exact as deployed and needed no change" and altering it implies re-application to the running platform. Decide whether the projection lands here or as a Platform-Operations change.
- [x] [Review][Decision] The per-story evidence artifact `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` is now a permanent input to the Docker-free CI unit lane, and `AllowedPublishedDigests` bakes this story's own method-set hashes into test source as a closed exact-match set. Archiving, renaming, or pruning the artifact breaks the build, and any later phase writing a new full-length hash or 40-char commit SHA into it fails the AC3 guard with a message that reads as a secret-leak incident. Decide whether the durable contract moves under `docs/` and whether the allow-list becomes context-shaped (`sha256:`-prefixed) rather than literal.
- [x] [Review][Decision] `correct-course` is not one of the four canonical phase names the story phase ledger closes over (`create-story`, `dev-story`, `qa-gap-closure`, `code-review`), though the row itself is chronological, append-only, fully evidenced, and consumed correctly by the next row (File List 5 → 11). Suppressing it would have left the `epics.md` and ratification-proposal paths joining the cumulative set with no row at all. Decide: admit `correct-course` to the canonical set, or require correct-course File-List and count effects to fold into the following `dev-story` row.
- [x] [Review][Patch] Checkpoints C4 and C5 are marked completion state `complete`, contradicting the approved Sprint Change Proposal that governs this story — it states at line 143 "Checkpoint rows C4 and C5 keep their owners, evidence, and `pending` / `not complete` states" and repeats it as Success criterion 5 at line 166; both rows also carry review state `pending` and name the security reviewer as co-accountable owner while no evaluator signed, and the story's own Course Correction Record asserts "all checkpoint rows … are unchanged". Set both to `not complete` with the C7 blocker named, and qualify the "AC2 satisfied as amended" Completion Note to AC2's documentation obligations only [31-1-openbao-platform-hardening-and-documentation.md:103]
- [x] [Review][Patch] `PlatformEvidence_RecordsExecutedSmokeTestAndReviewerState` hard-codes the story's unresolved state and asserts it non-structurally: `evidence.ShouldContain("Accepted blocker")` implements only one branch of the two-branch contract its own XML comment states, so the build turns red precisely when `murat-tea-for-jpiquot` signs; and the `"Reopen trigger"` / `"Consequence"` assertions are whole-document `ShouldContain` satisfied by unrelated section 2 prose at evidence lines 292 and 300, so deleting the C7 table's `Reopen trigger` row still passes. Read the C7 record structurally via `GetTableRows` over its own section and accept either branch [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:283]
- [x] [Review][Patch] The doc-side half of `ShouldAppearInBoth` is satisfied by the row key the test itself supplies — it joins the whole row including `row[0]`, and in 14 of 22 calls the asserted literal is a substring of the lookup key, so the "Deployed value it binds" cell is never asserted and a row with the right key and a wrong description of the deployed value passes. Bind the literal to `row[1]` [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:355]
- [x] [Review][Patch] The AC2 forbidden-vocabulary ban never reaches `## Availability profile` or `## Deployed profile as measured` — the section where an HA overclaim would naturally be written, and the reason the amendment exists. The three configured scopes are also redundant: `GetSection` includes subordinate sections, so both H3 scopes already sit inside the H2 scope and add zero breadth. The prose is clean today; nothing keeps it that way [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:124]
- [x] [Review][Patch] AC3 guard pattern and scope gaps: the base64 class `[A-Za-z0-9+]{40,}` excludes `/` and `=`, so a 44-character base64 key containing one `/` splits into sub-40 runs and is invisible (roughly half of random 32-byte keys); only 2 of 6 OpenBao token prefixes are matched (`hvb.`, `hvr.`, legacy `b.`, `r.` unmatched); and the scan covers 2 of the story's 4 records while AC3's wording is "any evidence artifact" — the unscanned `31-1-create-story-scope-evidence.md` is in the File List and contains three un-allow-listed 64-hex runs, so widening the scope must allow-list them in the same patch [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:330]
- [x] [Review][Patch] The `Static file-based seal` row lists two compensating controls that do not compensate for its own stated consequence: the `shamir` 2-of-3 recovery shares live in Secret `openbao-operator-credentials` in the same namespace the consequence describes, and the doc's own Rotation section says escrow export has not happened; and the NetworkPolicy is the subject of the other accepted limitation, which states it "contributes no defence in depth here". The guard only checks cells are non-placeholder and longer than 12 characters [docs/operations/openbao.md:256]
- [x] [Review][Patch] The single-failure-domain data-loss gap — "An off-cluster copy of those snapshots is still required and is not yet in place", with the `openbao-snapshots` PVC on the same node as the data it protects — is recorded only as `## Availability profile` narrative, with no owner, consequence, or reopen trigger, and appears in neither the accepted-limitations table nor `Named divergences`. Add it as a `Named divergences` row (the limitations table is fixed at exactly two rows by AC2) [docs/operations/openbao.md:90]
- [x] [Review][Patch] The `Named divergences` and `Deployed platform state not tracked in this repository` tables carry every open item this story produced, including the AC1 escape hatch "Reconciled `values.yaml` has not been re-applied", yet no test reads either heading — both tables can be deleted, or any Owner or Reopen trigger cell blanked, with all nine tests green. Mirror `AcceptedLimitations_HaveExactHeaderTwoKeyedRowsAndNoEmptyCell` over both [docs/operations/openbao.md:228]
- [x] [Review][Patch] The deployed readiness probe runs `bao status -tls-skip-verify` (confirmed live on the StatefulSet) and is documented nowhere — `tls-skip-verify` appears in neither `deploy/openbao/**` nor the doc — while the doc's TLS row asserts verified TLS and the guard asserts `smokeTest.ShouldNotContain("tls-skip-verify")`. AC1 requires exact deployed configuration and Task 3 requires each file's section to bind TLS posture [docs/operations/openbao.md:43]
- [x] [Review][Patch] Stale identity values are presented as measured: the doc republishes manifest hashes `f55ff3c2…` (Helm manifest) and `f3fe70b9…` (namespace plus service-account hardening) although this story changed both hashed sources, so neither re-derives from the tracked files any more, and the `Named divergences` row covers only `composite-profile-sha256` and `deployment-id`; separately `Deployment ID …-hexalith-keys-r2` and `Profile ID …-4183b741eac062d9` sit under "Measured value on 2026-07-28" with no cross-reference to the divergence row explaining they describe release r2 while the platform is at Helm revision 9. This contradicts the document's own promise that no claim is carried over from an earlier revision unless listed in `Named divergences` [docs/operations/openbao.md:241]
- [x] [Review][Patch] Task 1's "record the deployed value of every setting the file declares" was not discharged: the transcript carries no probe of the pod or container `securityContext`, `resources`, the readiness and liveness probes, `logLevel`/`logFormat`, `extraLabels`/`annotations`/`configAnnotation`, the secret volumes' `defaultMode`, or the chart digest — yet the chart-digest and pod-security-context rows are rendered as measured; conversely the `Update strategy`, `PVC retention`, and `Token review binding` rows were probed but their commands are absent from the document's own probe list, so a reader cannot repeat them. Every value spot-checked is in fact correct, so this is an evidence gap, not a false statement — but C2 is recorded `verified` on a transcript that does not carry it [_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md:12]
- [x] [Review][Patch] Checkpoint C2 reads "Deployed-state drift **reconciled** or recorded as an owned gap" with review state "verified — transcript and reconciliation recorded" and completion `complete`, but only the second disjunct was proven; the document and evidence both state the reconciled file "has not been proven to reproduce" the platform. Restate the row to the proven half — divergence measured and recorded as an owned gap — or set it `pending` / `not complete` with the `helm diff` blocker named [31-1-openbao-platform-hardening-and-documentation.md:101]
- [x] [Review][Patch] Four of the seven mandatory checkpoint rows are discharged by one shared command: C1 carries the only build-and-run command, C4 and C5 point at the whole class, and C6 says "run by the C1 command" — while `epics.md` requires an exact evidence command or artifact per row and the same clause is applied per-row to Story 27.5 elsewhere in this very diff. The nine discrete methods already map onto the rows; cite each row's own `-method …` selector [31-1-openbao-platform-hardening-and-documentation.md:100]
- [x] [Review][Patch] The `deploy/openbao/smoke-test.yaml` binding row describes the TLS mount as "CA from Secret `openbao-server-tls`, mounted read-only", but the volume has no `items:` projection, so the whole Secret — including `tls.key` — is mounted. Correct the row to describe what is actually mounted [docs/operations/openbao.md:177]
- [x] [Review][Patch] `deploy/openbao/service-account-hardening.yaml` now knowingly depends on the running pods setting `automountServiceAccountToken: true` at pod level, because the server requires that token for `service_registration "kubernetes"` — but nothing asserts or probes the pod-level value, and the doc's Health and access block still instructs applying the file after every Helm upgrade. A chart upgrade that stops emitting the pod-level override silently staleness the `-active` and `-standby` endpoints [deploy/openbao/service-account-hardening.yaml:1]
- [x] [Review][Patch] `MeasuredRaftVoters` and `MeasuredHaMode` are compile-time constants compared against two repository files, so all three inputs drift together and future cluster-only drift passes green — yet the class summary claims "a drift guard that reads only the manifest would have missed all of it". The recorded drift changed no tracked file, so this guard would not have caught it either. Correct the claim and state the live re-measurement obligation explicitly [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:47]
- [x] [Review][Patch] The document's operational checks were only half-updated for three voters: the Health and access block still `exec`s and reads `logs` from `hexalith-keys-0` alone while the expected-status prose requires `3/3` Ready and six `Bound` PVCs, and the measured leader was `hexalith-keys-1`; the smoke test targets the round-robin `hexalith-keys` Service with `backoffLimit: 0` while `initialized` and `sealed` are per-node fields, so which voter answers is unspecified. Make the multi-voter semantics explicit or target `hexalith-keys-active` [docs/operations/openbao.md:322]
- [x] [Review][Patch] The Completion Note says the AC3 negative guard was "proven by four separate mutations", but the evidence table records six mutations whose expected failure is `PlatformRecords_ContainNoSecretShapedMaterial`, and the legacy `s.` token branch has no mutation at all — so neither "four mutations" nor "four fully-proven categories" reads true [31-1-openbao-platform-hardening-and-documentation.md:347]
- [x] [Review][Patch] `AvailabilityProfile_IsBoundToTheMeasuredPlatformNotTheManifest` uses `ShouldContain` against a cell that already repeats the value, so a partially-edited cell such as "`1` today (was `3`)" passes. Anchor with `ShouldStartWith`, or give the measured value its own column [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:150]
- [x] [Review][Patch] `GetTableRows("Accepted limitations")` spans the H2 and both H3 narrative subsections because `GetSection` includes subordinate sections, and `GetTable` throws when a section owns anything other than exactly one table — so adding any table under either subsection fails with "found 2", an error naming the wrong cause. Anchor the lookup to a leaf heading or document the constraint in the section [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:94]
- [x] [Review][Patch] `ProductionDeploymentArtifactsTests.Read` is a bare `File.ReadAllText` with no CRLF normalization, while this change added multi-line `\n` literal assertions to it and the sibling new class normalizes; the pair would fail asymmetrically if `*.yaml` ever materialized CRLF. Currently masked only by `.gitattributes` pinning `*.yaml text eol=lf` [tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs:780]
- [x] [Review][Patch] `server.ha.apiAddr: null` and `server.ha.clusterAddr: null` were added to the reconciled manifest but appear in neither the document's `values.yaml` binding table nor any assertion; the measured platform supplies both through container env `BAO_API_ADDR` and `BAO_CLUSTER_ADDR`, so these are either redundant chart defaults to drop or a binding AC1 requires documenting [deploy/openbao/values.yaml:146]
- [x] [Review][Patch] The File List's stated reason for leaving `sprint-status.yaml` un-normalized is wrong: it claims "rewriting all 745 lines would absorb that concurrent work into this story's diff", but `git ls-files --eol` reports `i/lf w/crlf attr/text eol=lf` — git already stores that file as LF, and the committed diff is 17 insertions and 3 deletions. The decision is harmless; the recorded reason is false, in a story whose deliverable is the accuracy of its own records [31-1-openbao-platform-hardening-and-documentation.md:356]
- [x] [Review][Patch] `epics.md` still reads `**Status:** backlog` for Story 31.1 while `sprint-status.yaml` records `review`, a one-line contradiction between the planning and tracking artifacts [_bmad-output/initiative-memories/archive-v6/epics.md:5296]
- [x] [Review][Patch] The rewrite dropped the `[Dapr OpenBao secret store]` reference link that Task 3 required preserving, and the surviving prose now asserts "there is no separate OpenBao component type" — a claim that cannot be re-derived from a read-only probe, is not listed as a divergence, and is in tension with the removed link's existence. Restore the link and narrow the claim to the component type string [docs/operations/openbao.md:296]
- [x] [Review][Patch] `Historical Context Classification` classifies `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_*` as `current-narrow-pattern` without identifying its originating story or that story's anti-template status — the class originates in Story 26.1 (commit `7217ef89`), whose whole-story shape Stories 27.1, 27.2, 27.3 and 29.1 all classify `anti-template`. The reuse is legitimate; the missing classification row is the defect [31-1-openbao-platform-hardening-and-documentation.md:268]
- [x] [Review][Patch] Two of the story's eleven owned paths — the new documentation guard and the strengthened regression test — are outside the `**Owned paths:**` list `epics.md` declares for Story 31.1, which names only the four manifests and the operations document, leaving the story file as sole authority for them [_bmad-output/initiative-memories/archive-v6/epics.md:5296]
- [x] [Review][Patch] The `correct-course` row supports its `+0` delta with the built-assembly SHA-256, the exact artifact the following `dev-story` row retires as unable to establish count agreement — so that row's only concrete count evidence is superseded by the row after it. The `+0` is retroactively sound: the `dev-story` pre-snapshot sorted method-set hash `bd27c3da…b4d0` is byte-identical to the create baseline. Record the supersession in the `code-review` row; do not rewrite the historical row [31-1-openbao-platform-hardening-and-documentation.md:372]
- [x] [Review][Patch] The `create-story` and `correct-course` rows name seven exclusions and omit the three `references/*` gitlinks that the `dev-story` row later names, so either both earlier rows under-report their exclusion set or the gitlinks drifted mid-story with no row recording the transition; the pre-create dirty worktree no longer exists, so which cannot be re-derived. The `dev-story` reconciliation itself closes exactly. Note the provenance in the `code-review` row without rewriting the earlier rows [31-1-openbao-platform-hardening-and-documentation.md:371]
- [x] [Review][Defer] `DW 27.3-CR4`'s authoritative equation `2,157 create + 6 Story 27.3 + 1 Story 31.1 + 26 external = 2,190` attributes a `+1` to Story 31.1 for a method that already existed at this story's baseline, so the per-story attribution no longer describes `HEAD` at 2,199 [_bmad-output/initiative-memories/deferred-work.md:2296] — deferred, pre-existing: the entry is `resolved` and commit-pinned, and `deferred-work.md` is a named exclusion this story must not edit; flag to the register owner (Story 27.3 / Jérôme Piquot).

#### Review resolutions (2026-07-28)

The Administrator resolved all eight `decision-needed` findings on 2026-07-28; every `patch` finding was
then applied and the guard re-executed.

| Decision | Resolution |
| :------- | :--------- |
| C7 unsigned | Closed by an **approved time-bounded waiver**, approver Administrator (`jpiquot`), scoped to C7 only, expiring **2026-10-26**. Recorded in full in evidence section 4. No evaluation was performed and nothing claims one was. The seal row's overstated compensating controls were corrected **before** the waiver was recorded, so it covers an accurate limitation record |
| `DW 27.3-CR17` | **Story 31.2 discharges it.** Its cause is the runtime `secretstore` migration and the absent `openbao-runtime-bootstrap` Secret, both Story 31.2 scope. Story 31.1 does not repair the register and does not edit `deferred-work.md`, which stays a named exclusion. This resolution is recorded here and in the `code-review` Change Log row rather than by editing the frozen `### Scope Boundary` section, which the story phase ledger keeps read-only |
| Unproven reconciliation | **Kept in Story 31.1 and made an explicit `done` gate.** The `Reconciled values.yaml has not been re-applied` divergence row now states that Story 31.1 does not reach `done` until a Platform Operations `helm diff` or `helm upgrade --dry-run` records an empty diff. `helm` is absent from this environment, so it cannot be discharged here |
| smoke-test TLS mount | **Projection applied.** `deploy/openbao/smoke-test.yaml` now carries `items: [ca.crt]`, so the server private key is no longer delivered to the status pod, and the documented row describes the projection. A re-run under the new manifest is an owned obligation in evidence section 6.4; no cluster change was made by this review |
| `cert-manager` ingress rule | **Repo-side prepared, live change deferred to Platform Operations.** No test pins the source any more; document/manifest *agreement* is asserted instead, so a coordinated removal is now a passing state. `values.yaml` keeps the rule because the live policy still carries it, and the sequence is live-first then file, document and assertions together |
| `authDelegator` | **Surfaced as a Named divergence** with owner, rationale and reopen trigger, naming the untracked `hexalith-keys-tokenreview` duplicate. Promoting it to a third accepted limitation would need its own approved sprint change, because AC2 fixes that table at exactly two rows |
| Evidence artifact as a CI input | **Allow-list made context-shaped.** Long runs are now recognized by their labelling context rather than by an exact literal set, so a legitimately added hash or commit id no longer fails closed with a message that reads as a secret leak. The artifact remains a CI input |
| `correct-course` phase name | **Admit it to the canonical set.** The amendment to `_bmad/custom/story-phase-ledger.md` and its resolver fixture is deliberately **not** included in this story's diff: that policy governs every story and is outside Story 31.1's File List, so it lands as its own change |

### Review Findings — second pass (2026-07-28)

Recorded by `bmad-code-review` on 2026-07-28 against baseline `327d1a9d` → `HEAD` `115d30b5` plus the working
tree, over this story's twelve declared File List paths (3,096-line diff, reviewed whole, not chunked). Six
review layers ran; none failed or returned empty. 46 findings triaged as 8 `decision-needed`, 34 `patch`,
0 `defer`, 4 dismissed.

Independently re-derived and reproduced exactly before any finding was written: discovery **2,200** methods,
`Deployment` **58**, class counts **10/9/7/9**, sorted method-set SHA-256 `eab323be…b656ae`, create baseline
**2,190** + cumulative **+10** = **2,200**; focused lanes **35 cases, 0 failed**; `git diff --check` clean.
Live re-measurement against `jpiquot@local` reproduced every documented measured value (`initialized: true`,
`sealed: false`, `storage_type: raft`, `ha_enabled: true`, `version: 2.6.0`, 3 voters, both `system:auth-delegator`
bindings). `helm` is genuinely absent, so that blocker is real and not manufactured. **AC3 is satisfied in fact:**
all 81 long runs across every story record resolve to published digests, method-set hashes, sprint-status SHAs or
the baseline commit — no PEM marker, token prefix, or init-dump label anywhere.

Four findings below were proven by applied-and-reverted mutation, not by reading.

- [x] [Review][Decision] Checkpoint C7's waiver has no independent approver, and the same pairing was already withdrawn once for exactly this reason — the blocker owner is the security reviewer, the accountable scheduler is Platform Operations (`jpiquot`), and the waiver approver is Administrator (`jpiquot`), who also owns both accepted limitations and the platform being accepted; the reviewer of record `murat-tea-for-jpiquot` is a persona acting for that same human. `27-3-production-adapter-and-deployment-profile.md:706` records that this precise pairing "does not satisfy AC4, which requires an independent security reviewer — it names one human plus a persona acting for that same human", and withdrew it. Story 31.1 cites that record as its precedent for *how to record an unsigned reviewer* but adopts the persona and then closes on a self-approved waiver. AC2's "**When** the security reviewer evaluates it" was never satisfied and `epics.md:5323` lists the recorded evaluation among the required Implementation-evidence rows. Obtain an evaluation from an identity distinct from the approver and the checkpoint owner, or renegotiate the required-row set through an approved sprint change. Fail-closed for `done`.
- [x] [Review][Decision] `DW 27.3-CR17` is still `open`, still names `Owner: Story 31.1 … and Story 31.2`, and its reopen trigger still fires "before Story 31.1 **or** Story 31.2 is set `done`" — verified unchanged at `deferred-work.md:2535-2540`. The "Story 31.2 discharges it" resolution exists only in this story's own resolutions table, while `deferred-work.md` is a named exclusion Story 31.1 may not edit, so the decision has no route into the artifact that enforces it. Story 31.2's own classification table already consumes the reassignment, so two stories now act on a register entry recording neither. Name the owner who edits the register, or reinstate Story 31.1 as co-owner and gate `done` on it. Fail-closed for `done`.
- [x] [Review][Decision] "The reconciled `values.yaml` reproduces the deployed release" is retained in Story 31.1 with no producer in this environment and no checkpoint row — `helm` is absent (confirmed again this pass), the retention decision lives only in the story's own `#### Review resolutions` table, and `story-scope-guard.md:5-7` denies story artifacts scope authority. The `done` gate exists only as a `Named divergences` row and evidence §6.4, neither carrying the owner / evidence-command / review-state / completion-state tuple `epics.md:554` requires ("A single table row covering multiple gates does not satisfy it — one row per gate is required"). Either carve the manifest-reproduces-release outcome into a Platform-Operations story and reduce 31.1 to AC1's documentation scope, or ratify retention in an approved sprint change that also creates checkpoint C8.
- [x] [Review][Decision] Story 27.3's record still asserts two claims this story measured false — `27-3-production-adapter-and-deployment-profile.md:706` describes the same `hexalith-keys` platform as running "**single-node Raft**" with "**no Kubernetes API token**"; this story measured three voters with `ha_enabled: true` and a pod-level `automountServiceAccountToken: true` that *is* mounted and used by `service_registration "kubernetes"`. `_bmad/custom/epic-ac-verification.md` ("Correcting the planning artifact") requires the source artifact to be corrected or carry a dated correction note; `27-3-…` is a named exclusion Story 31.1 may not edit. Name the owner who records the correction.
- [x] [Review][Decision] Nine in-scope changed paths are claimed by neither the owned set nor a named exclusion — the range against `327d1a9d` is now **31** paths against the **22** the latest `dev-story` row reconciles. The nine are the concurrent epic-AC-verification policy rollout: `_bmad/custom/epic-ac-verification.md`, `_bmad/custom/bmad-{code-review,create-story,dev-story}.toml`, `_bmad-output/process-notes/story-creation-lessons.md`, `tests/tooling/bmad_customization/bmad_customization_test.py`, and three `sprint-change-proposal-2026-07-28-*` files. None is Story 31.1's work, but `story-phase-ledger.md:114-116` fails closed while any in-scope path is unclaimed. Confirm the owning session so the `code-review` row can name them as exclusions.
- [x] [Review][Decision] Story 31.2 sits at `ready-for-dev` against its own activation gate — `sprint-status.yaml:501` reads `ready-for-dev` while `epics.md:5333` states "Story 31.2 must not enter implementation until Story 31.1 is `done`" and Story 31.1 is `review` and explicitly barred from `done`. `epics.md:5329` still records Story 31.2 `**Status:** backlog`, the identical planning-vs-tracking contradiction this diff patched for Story 31.1 twenty-five lines away. This story's own create-story evidence records the opposite rule. Decide whether `ready-for-dev` constitutes "entering implementation"; if yes revert to `backlog`, if no synchronize `epics.md` and record the reading.
- [x] [Review][Decision] `epics.md`'s **Owned paths** clause for Story 31.1 was widened by the story itself, outside any approved sprint change — the only governing proposal authorizes exactly two `epics.md` amendments (AC2 §4.1 and Implementation evidence §4.2); the Owned-paths edit adding the two test files is in neither, and its stated justification is self-referential ("required by this story's own 'exact evidence command' clause"). Decide whether the two test paths enter epic-declared scope via an approved sprint change, or the edit is reverted and the story file remains their sole authority.
- [x] [Review][Decision] `correct-course` is still a non-canonical phase name and the enabling amendment never landed — `story-phase-ledger.md:4-5` fixes the set at `create-story`, `dev-story`, `qa-gap-closure`, `code-review`; the policy file is byte-identical to baseline and never mentions `correct-course`. The prior review resolved "admit it to the canonical set" with the amendment landing as its own change; that change does not exist in the worktree. The row itself is sound — chronological, append-only, and its `+0` is proven by the byte-identical pre-`dev-story` method-set hash — and rewriting it is forbidden. Land the amendment, or record that the row stands on an unratified resolution.
- [x] [Review][Patch] **Mutation-proven.** `NamedDivergencesAndUntrackedState_CarryOwnerAndReopenTriggerPerRow` permits the deletion it was added to prevent: the floor is `>= 5` against a table of 7-8 rows, and only the `has not been re-applied` key is pinned. Deleting the `server.authDelegator.enabled: true` row (the unrevoked cluster-scoped grant) and the `Raft snapshots have no off-cluster copy` row (the total-data-loss gap) left the suite at 10 cases, 0 failed. Pin the row keys carrying open platform risk [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:325]
- [x] [Review][Patch] **Mutation-proven.** The C7 waiver's time bound is enforced by prose alone — replacing every `2026-10-26` with `2020-01-01` left the suite at 10 cases, 0 failed, because the waived branch only checks `Waiver expiry` exists and exceeds 12 characters. The evidence artifact promises "On that date checkpoint C7 reopens **automatically**". Parse the date and assert it is still in the future [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:409]
- [x] [Review][Patch] **Mutation-proven.** The AC3 long-run detector is disabled by the word "hashicorp": `PublishedDigestMarkers` matches as case-insensitive substrings, so `hash` fires inside `hashicorp` and `head` inside `headless`/`headers`. A 44-character base64 payload inserted into the paragraph introducing `secretstores.hashicorp.vault` — the one place an OpenBao token would plausibly be pasted — is excused. Separately the guard is currently vacuous on the real records: all 22 long runs across the three scanned files are excused, so a regression in the marker logic would be invisible, and the committed mutation evidence in §5.4 was executed against the pre-review literal allow-list, not this recognizer. Anchor the markers to whole words and add an in-suite positive control [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:102]
- [x] [Review][Patch] **Mutation-proven.** The `ShouldAppearInBoth` circularity fix is only half closed — moving the assertion to `row[1]` did not stop the asserted literal from restating the row key in different words. Rewriting the `hexalith.io/platform-owner: jpiquot` deployed-value cell to "owner is nobody at all, unowned" left the suite green. Affected literals: `"owner"`, `"reviewer"`, `"Job"`, `"ca.crt"`, `"ClusterIP"`, `"Service endpoint"`, `"five minutes"`. Bind measured literals absent from the key [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:283]
- [x] [Review][Patch] Flipping `persistentVolumeClaimRetentionPolicy` from `Retain` to `Delete` destroys the encrypted Raft store and the audit trail on StatefulSet deletion with both test classes green — `whenDeleted`/`whenScaled` have zero test hits, while the document promises retention and instructs "do not delete the data/audit PVCs" [deploy/openbao/values.yaml:143]
- [x] [Review][Patch] 30 of the 33 rows in the flagship `## Deployed profile as measured` table are unpinned, including `ServiceAccount token` — the row carrying this story's headline correction — plus `Seal`, `NetworkPolicy`, `Pod Security`, `Backup` and `PVC retention`. Only `Raft voters`, `HA mode` and `Persistent volumes` are read; `GetTable` needs just 2 cells, so `| Seal |  |` parses and asserts nothing. Apply header + keyed-row + substantive-cell assertions as the limitations table already does [docs/operations/openbao.md:18]
- [x] [Review][Patch] Rows published under the header "Measured value on 2026-07-28" have no probe output anywhere in the transcript — zero occurrences of `securityContext`, `runAsNonRoot`, `seccompProfile`, `readinessProbe`, `livenessProbe`, `tls-skip-verify`, `BAO_LOG_LEVEL` or `logLevel` in the evidence artifact, while the pod-security-context, readiness-probe, resources, log-settings and `defaultMode` rows are rendered as measured. The prior review raised this and the patch added the probe *commands* to the document without adding their *outputs* to the transcript. Checkpoint C2 still reads `verified — transcript recorded` [_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md:12]
- [x] [Review][Patch] TLS can be disabled with every assertion green — the listener is guarded only by `ShouldNotContain("tls_disable = 1")` in both classes, so the valid HCL `tls_disable = true` passes while `tls_min_version = "tls12"` remains present. Assert the positive `tls_disable = 0` and reject the true/1 forms by pattern [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:277]
- [x] [Review][Patch] The AC3 secret scan covers three Markdown records and excludes all four `deploy/openbao/*.yaml` manifests — including `values.yaml`'s `seal "static"` stanza, whose `current_key` field accepts an inline key value in place of the `file://` reference. Replacing it with a literal key fails nothing: no assertion reads `current_key` at all. AC3's wording is "any evidence artifact, or any test snapshot"; the story file and the ratification proposal are also unscanned [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:452]
- [x] [Review][Patch] The AC2 forbidden-vocabulary ban reaches three sections and misses the document preamble plus five H2 sections (`Owned manifests`, `Named divergences`, `Dapr secret boundaries`, `Health and access checks`, `Rotation and recovery`). Writing "This is a production-ready secrets platform." into the preamble — the most prominent position in the file — defeats AC2's clause entirely. Sweep the whole document [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:164]
- [x] [Review][Patch] The C3 half of `PlatformEvidence_RecordsExecutedSmokeTestAndReviewerState` is five whole-document `ShouldContain` calls — the exact pattern the prior review rejected for the C7 half and made structural. All five literals appear in both the superseded §3 run and the current-manifest §3.1 run, so deleting §3.1 entirely leaves the method green while §6.4's reopen trigger has no executable form [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:386]
- [x] [Review][Patch] The document's `### Recorded result` records the superseded 09:43:31Z run, which predates the `items: [ca.crt]` projection the same document describes as current; the run under the tracked manifest (13:24:43Z) exists only in the evidence artifact. AC1 makes the document the deliverable, and the document's own promise at `:9-11` is that no claim is carried over from an earlier revision unless listed in `Named divergences` — this one is not [docs/operations/openbao.md:234]
- [x] [Review][Patch] A tracked manifest states an already-discharged obligation as open — the comment says "the recorded smoke-test result … predates this projection and a re-run under it is an owned follow-up", but the re-run is recorded in evidence §3.1 and checkpoint C3 reads `complete — executed under the current manifest` [deploy/openbao/smoke-test.yaml:67]
- [x] [Review][Patch] The chart digest is published in the measured table with no probe anywhere — no command in the document's own probe list yields it, the string appears nowhere in the transcript, and its only source is the pre-existing header comment at `deploy/openbao/values.yaml:3` from commit `4d2e4e2f`. This contradicts the story's own guardrail that a claim which cannot be re-derived from a read-only probe does not belong in the document [docs/operations/openbao.md:28]
- [x] [Review][Patch] "The chart supplies the readiness probe COMMAND, which this file cannot override" is contradicted eleven lines below by `livenessProbe.path`, which is the chart's httpGet override — the same chart templates it for both probes. A remediable configuration is recorded as an immutable property of the chart, foreclosing the one action that would remove `-tls-skip-verify` [deploy/openbao/values.yaml:91]
- [x] [Review][Patch] The "production deployment renderer" that the document blames for the profile-identity annotations, and makes the reopen trigger for the manifest-hash divergence, does not exist in this repository — `composite-profile`, `helm-manifest-sha256` and `hardening-manifest` appear only in the three Story 31.1 records, and `tools/render-production-deployment.ps1` computes no annotation. The divergence has no executable path to closure [docs/operations/openbao.md:179]
- [x] [Review][Patch] A vacuous negative survived the deliberate strengthening pass: `ShouldNotContain("enabled: true\n  publishNotReadyAddresses")` can never match — the file indents the key four spaces and interposes `type: ClusterIP`. Task 5 required this method be updated deliberately to the reconciled contract; eleven assertions were added around a dead one [tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs:350]
- [x] [Review][Patch] Every prose remediation the prior review landed is unprotected — no assertion reads `## Health and access checks` (the multi-voter loop and the endpoint staleness detection), `## Rotation and recovery`, `## Dapr secret boundaries`, `#### TLS posture of the probes` (the `-tls-skip-verify` disclosure), or either limitation's narrative subsection. Deleting any of them leaves all 10 methods green, in a story whose deliverable is documentation accuracy [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:164]
- [x] [Review][Patch] The pre-31.1 false ServiceAccount claim is banned in one section only — `ShouldNotContain("does not receive an unused Kubernetes API token")` runs against the `service-account-hardening.yaml` H3 section alone, so moving the sentence into the profile table's unpinned `ServiceAccount token` cell undoes Task 2's explicit correction with the suite green [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:294]
- [x] [Review][Patch] The legacy-token pattern `\b[sbr]\.[A-Za-z0-9]{20,}` omits `_` and `-`, inconsistent with the `hv[sbr]\.` pattern one line above which includes them; base64url legacy batch and recovery tokens split below the threshold and evade both this and the long-run scan. The legacy branch also still has no mutation of its own [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:363]
- [x] [Review][Patch] No pattern matches a UUID-shaped credential — AppRole `role_id`/`secret_id` and Dapr API tokens are hyphenated, which breaks every hex and base64 run, so a leaked one passes AC3 entirely. Directly relevant to Story 31.2's `hashicorp.vault` migration, where AppRole is the common auth method [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:348]
- [x] [Review][Patch] The "signed" branch of the C7 assertion requires only that `Evaluation status` contain a date, with no attribution — a cell reading "No evaluation performed as of 2026-07-28" satisfies it and closes C7 as signed. Require a name bound to the date [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:429]
- [x] [Review][Patch] Nothing asserts that `smoke-test.yaml` projects exactly one key — adding a second `- key: tls.key` entry returns the server private key to the throwaway status pod with the suite green, undoing the security correction the prior review made [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:310]
- [x] [Review][Patch] Two latent faults in the guard's own helpers: `ReadParagraph` calls `text.LastIndexOf('\n', start - 2)` which throws `ArgumentOutOfRangeException` when `start == 1` (a record whose first character is a newline), so the AC3 guard would error rather than report; and `ReadRepoFile`'s chained `Replace("\r\n","\n").Replace('\r','\n')` turns a `\r\r\n`-corrupted file into `\n\n`, splitting every table — precisely the corruption mode this repo's CRLF guidance warns about [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:512]
- [x] [Review][Patch] Checkpoint C2 carries a compound completion state covering two gates, against `epics.md:554` ("A single table row covering multiple gates does not satisfy it — one row per gate is required, because a shared review state and completion date cannot record partial completion"). Split the `helm diff` reproduction gate into its own checkpoint row with owner, evidence command, review state and completion state [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:165]
- [x] [Review][Patch] The live re-measurement obligation the guard explicitly delegates to checkpoint C2 lands nowhere — C2 is recorded `complete` with a completion date and carries no reopen trigger, and none of the eight `Named divergences` rows covers voter-count/HA re-measurement. The guard's own XML doc concedes it "does not observe the cluster". Add the divergence row with owner and a reopen trigger tied to any Helm revision change [tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs:65]
- [x] [Review][Patch] Checkpoint C5 claims its row "names the admitted namespaces and the pods they cover as measured", but neither cited method asserts any namespace or pod name — `ShouldBeSubstantiveCell` only checks non-placeholder and length > 12, so blanking every pod name leaves both green [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:168]
- [x] [Review][Patch] Completion note contradicts the checkpoint rows it summarizes — it still asserts "C4 and C5 record their documentation artifact as complete" while both rows read `not complete`, and "C7 stays `pending` / `not complete`" while C7 reads `waived, not evaluated`. The prior review qualified the AC2 note and left this one stale [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:417]
- [x] [Review][Patch] `### Slice Proof` was never amended and still asserts two outcomes the story did not achieve — "reconcile the four owned manifests … to it" (unproven, gated) and "obtain the reviewer's dated evaluation" (waived, never obtained). It is the one section the scope guard requires to describe the actual slice, and the one section left at its create-story text while AC2, the drift table and the checkpoint rows were all dated and restated [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:257]
- [x] [Review][Patch] `Historical Context Classification` classifies the doc-guard mechanism without naming its originating stories — `DeploymentConfigurationContractTests` originates in Story 18.2 (commit `7a92ce4b`) and `MarkdownContractDocument`/`ContractDocumentGuard` in `spec-contract-doc-drift-guard-hardening` (commit `8bb0708a`). This is the identical defect the prior review recorded for Story 26.1 and patched only there [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:334]
- [x] [Review][Patch] Two rows Task 3 required preserving were dropped with no divergence entry — the baseline document's `Evidence root` and `Declared single-component fault: dapr-sidecar-restart` rows are the published source for two of the six production-target values Story 27.3's C1 record cites, and after the rewrite neither string exists anywhere in the repo outside that record [docs/operations/openbao.md:18]
- [x] [Review][Patch] The latest `dev-story` row under-reports the paths that phase edited — it states "the **two** paths this phase edited" and repeats it twice in the completion notes, but the phase also moved `sprint-status.yaml` (`in-progress` → `review`) and `epics.md` (Status line), both owned paths. The `epics.md` File List note's trailing "Unchanged by dev-story" is wrong for the same reason [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:450]
- [x] [Review][Patch] Four stale self-referential counts in a story whose deliverable is the accuracy of its own records: File List says the guard has "9 methods" (it has 10); the evidence artifact says "the two YAML manifests are LF-terminated" (three are now in scope); the `sprint-status.yaml` justification says "the committed diff is 17 insertions and 3 deletions" (`git diff --numstat` now reports 20/6); and the `epics.md` File List note says "only the three Story 31.1 hunks" where four are present (Status, AC2, Implementation evidence, Owned paths) [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:439]
- [x] [Review][Patch] Two measured-table rows are incomplete: the `namespace.yaml` binding omits `kubernetes.io/metadata.name: openbao`, the label the NetworkPolicy actually selects peer namespaces by; and the `Token review binding` row names only `hexalith-keys-server-binding` where the transcript records two ClusterRoleBindings granting `system:auth-delegator`, the duplicate being the untracked `hexalith-keys-tokenreview` [docs/operations/openbao.md:46]
- [x] [Review][Patch] Story 31.1 has no `### Epic AC Verification` section while `_bmad/custom/epic-ac-verification.md` is present, `approved-and-applied`, and fail-closes at `review`; its own governing proposal records that Epic 31 in-flight stories "adopt via a dated adoption row on the first participating workflow" — this review is that workflow. Story 31.1 is the archetypal case: its AC2 premise was contradicted by the cluster and routed through a sprint change. Append the dated adoption row [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:269]

### Review Findings — 2026-09-06 continuation chunk (2026-09-07)

Recorded by `bmad-code-review` on 2026-09-07. Chunk 1 of 5: spec baseline `115e2839` → `9afb9ead` (HEAD `72af4eaf` is Story 27.4 and was excluded). Six files, 510-line diff. Six review layers ran; none failed or returned empty. This invocation must not finalize the cumulative ledger or set Story 31.1 `done`.

Independently re-run: `python3 tools/check-story-review-readiness.py --story-key 31-1-openbao-platform-hardening-and-documentation` exited `1`. Final violations: C4 story `in-progress` vs sprint-status `review`; C2 newest ledger row has neither `matched N/N` nor a blocked-evidence record; C1 empty changed set on the default branch (gate fail-closed, not a File List omission in this chunk). Remediation runtime checklist: not applicable — this chunk touches documentation, evidence, tests, and tracking records, not workflow/runtime dispatch, cleanup, or rollback. Epic AC table: helm reproduce-release remains `unverifiable` (`helm` absent); AC2 premise remains `confirmed` as amended; this diff does not contradict those verdicts.

- [x] [Review][Decision] Sprint-status `review` contradicts the story header, the 2026-09-06 Change Log, and the dispatch spec — resolved 2026-09-08 by the Administrator: **revert the key to `in-progress`**. C4b/C5b may stay `pending`. This chunk must not set `done`.
- [x] [Review][Patch] Revert `31-1-openbao-platform-hardening-and-documentation` from `review` to `in-progress` so sprint-status matches the story header and the 2026-09-06 spec; leave C4b/C5b `pending` [_bmad-output/initiative-memories/archive-v6/sprint-status.yaml:521] — applied 2026-09-08 by review close-out status sync; the other five patches are applied in this 2026-09-08 close-out.
- [x] [Review][Patch] Health ClusterIP scope, remaining “no ingress” sentences, and §8.8 extra objects are unbound together — after recording `deployment-seal-transit` NodePort `8200:30820`, health was narrowed to the four `hexalith-keys*` Services, but `OperationalSections_StayBoundToTheirRecordedRemediations` still only pins voter names and `endpoints`, so restoring “every Service must remain ClusterIP” stays green; the deployed-profile Services row, `server.service.type: ClusterIP` bind cell (“no ingress exists”), and seal compensating-control cell were not qualified the same way; tests do not require the §8.8 NodePort / extra NetworkPolicy / extra token Secret; §8.8 names the NodePort with no selector or endpoints; the three extra objects are absent from `Deployed platform state not tracked in this repository` [docs/operations/openbao.md:409]
- [x] [Review][Patch] 2026-09-06 completion notes deny edits this diff made — they claim `docs/operations/openbao.md`, `values.yaml`, and `Measured*` were not updated, and that `sprint-status.yaml` was not edited, while the same range rewords the helm divergence, scopes the health ClusterIP sentence, adds the §8 pointer, and moves the sprint-status key [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:551]
- [x] [Review][Patch] Evidence §8.2 asserts four `hexalith-keys*` Services remain ClusterIP and the data/audit/`openbao-snapshots` PVCs remain Bound with no kubectl command or output, after the spec limited live probes to nodes, replicas, HA, `hexalith-keys` NetworkPolicy, automount, and secret names/types [_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md:737]
- [x] [Review][Patch] Helm empty-diff is still a live Story 31.1 `done` gate in C2 Review state, and `HelmRowMustRecordTheCarveOut` only bans the substring `done gate`, so restoring “does not reach `done` until” beside “not a Story 31.1 checkpoint” stays green [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:227]
- [x] [Review][Patch] The 2026-09-06 `dev-story` ledger row has no comparable discovery and no `matched N/N` — Test count infers method `+0` from focused case totals (13 and 1) with no `-list methods` before/after or method-set SHA-256; File List reconciliation does not say `matched N/N`, names no baseline or name-status command, and the File List still cites sprint-status `20/6` against `327d1a9d` while live `git diff --numstat` is `62/27` [_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md:590]
- [x] [Review][Defer] `deployment-seal-external` NetworkPolicy `.spec` was not captured, so it is unknown whether it widens port 8200 while `hexalith-keys` still matches [_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md:831] — deferred: maybe-false; settle with `kubectl -n openbao get networkpolicy deployment-seal-external -o jsonpath='{.spec}'`

Rejected:
- `false` — secret-inventory growth is neither AC1 branch: the frozen I/O drift row excludes secrets from the bound trio; evidence §8 bound-comparison already records “secret inventory is not unchanged”.
- `false` — dispatch spec `status: done` means the parent story is done: `route: dispatch` specs complete independently; the story remains the lifecycle of record.
- `false` — spec `Never helm diff` blocks the Platform Operations reopen: that Never is session-scoped (`helm` is absent); the reopen trigger in `openbao.md` still names an empty `helm diff`.
- `false` — omitting the markdown `**Context:**` line loses session context: `jpiquot@local` remains in the §8.1 kubectl transcript.
- `false` — HA was only probed on `hexalith-keys-0`, so a sealed follower can be stamped unchanged: this continuation repeated the existing one-pod HA probe; the operator health loop already checks all three voters.
- `false` — historical Review resolutions / `epics.md` Status still calling helm a `done` gate is this slice’s live contract: those lines are pre-existing; this chunk did not edit `epics.md`; operators read `openbao.md` and evidence §6.4, which were reworded.
- `false` — this chunk must prove later File List groups complete: process constraint on the parent invocation, not a defect in the continuation diff.
- `low` — token Secret has no minting ServiceAccount/controller: extra probe beyond the bounded names/types list.
- `low` — NetworkPolicy transcript is paraphrased rather than JSON: extra surface; the 2026-07-28 match is still stated.
- `low` — evidence §7.4 still says C4/C5 `pending` in current tense: historical 2026-07-28 transcript, not the live checkpoint table.
- `low` — `done`/`gate` split across cells or extra spaces evades `ShouldNotContain("done gate")`: synthetic mutation; the positive carve-out assertion still fails a full-cell restore.
- `low` — `containerStatuses[0]` might be a sidecar: unverified, and if true the harm is a wrong digest stamp already matching the known OpenBao image.
- rejected — missing Historical Context Classification / Slice Proof on the dispatch spec: fix is editing the spec under review.
- rejected — spec I/O matrix dropped an unauthorized-write row: fix is editing the spec under review.

## Implementation Checkpoints

Every row is mandatory. Each carries an accountable owner, an exact evidence command or artifact, a review state, and a completion state. Documentation checkpoints C1/C2/C3/C4a/C5a/C6 satisfy the unchanged Story 31.2 activation criteria. On 2026-11-22, Jérôme Piquot (`jpiquot`) closed Story 31.1 by sole-owner risk acceptance for C4b, C5b and C7. No independent countersignatures were obtained. EVAL-01 remains open with Platform Operations.

| Checkpoint | Accountable owner | Required evidence artifact and command | Review state | Completion state | Completion date |
| :--------- | :---------------- | :------------------------------------- | :----------- | :--------------- | :-------------- |
| C1 - Four owned topology files documented at exact deployed configuration | Memories Maintainer | `docs/operations/openbao.md` sections for `values.yaml`, `namespace.yaml`, `service-account-hardening.yaml`, `smoke-test.yaml`, each bound by `OpenBaoPlatformDocumentationTests` to its manifest source; run `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` then, for this row specifically, `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests.OwnedManifests_EachHaveADocumentedSectionTiedToTheirSource -parallel none -noLogo` | verified — guard executed 2026-07-28 and re-executed after code-review patches. **Strengthened by code review 2026-07-28:** the manifest-to-document tie now asserts each row's *deployed-value* cell; the previous form joined the whole row, so in fourteen of twenty-two calls the literal matched the lookup key and the documented value was never asserted | complete | 2026-07-28 |
| C2 - Deployed-state drift measured and recorded as an owned gap | Memories Maintainer + Hexalith Platform Operations (`jpiquot`) | The Task 1 re-measurement transcript in `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md`, plus the named divergence list with owner and reopen trigger in `docs/operations/openbao.md`. Own command: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests.NamedDivergencesAndUntrackedState_CarryOwnerAndReopenTriggerPerRow -parallel none -noLogo` (added by code review 2026-07-28; before it, both open-item tables could be deleted with the suite green). Serves AC1's *exact deployed configuration* clause | verified — transcript recorded and every divergence carries owner and reopen trigger. **Restated by code review 2026-07-28:** this row previously claimed the drift was *reconciled*, which only the second half of its own disjunction supports. `deploy/openbao/values.yaml` was reconciled to the measurement but never applied and never rendered, so reproduction is unproven. **Restated 2026-09-08:** helm empty-diff is Platform Operations work, not a Story 31.1 `done` gate; this review state records the measured-and-owned gap only | complete — the drift is measured and recorded as an owned gap. **Restated by second-pass code review 2026-07-28:** the manifest-reproduces-release claim was carved out of Story 31.1 by the approved Sprint Change Proposal 2026-07-28 (Story 31.1 scope ratifications) and is Platform Operations work, so this row now carries one claim and one completion state, per `epics.md` line 554 | 2026-07-28 |
| C3 - Smoke test executed with named command and recorded result | Hexalith Platform Operations (`jpiquot`) | `31-1-openbao-platform-evidence.md` sections 3.1 (historical) and 9.3 (current). Exact current commands: `kubectl --context=jpiquot@local apply -f deploy/openbao/smoke-test.yaml`, then `kubectl --context=jpiquot@local -n openbao wait --for=condition=complete job/hexalith-keys-smoke-test --timeout=2m`, capture logs and admitted Job/Pod CA-only projection | verified — current run completed 2026-11-16T15:46:10Z; pinned 2.6.0 client reached measured 2.6.2 server, initialized true / sealed false / Raft / HA true; Job and Pod each project ca.crt only. Historical 2026-07-28 successes retained | complete — executed under the current manifest | 2026-11-16 |
| C4a - Accepted limitation **documented**: static file-based seal | Hexalith Platform Operations (`jpiquot`) | The `Static file-based seal` row of the accepted-limitations table in `docs/operations/openbao.md`, with owner, consequence, compensating controls, and reopen trigger all substantive. Own command: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests.AcceptedLimitations_HaveExactHeaderTwoKeyedRowsAndNoEmptyCell -method Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests.AcceptedLimitations_AreNeverDescribedWithStrengthVocabulary -parallel none -noLogo` | verified — guard executed 2026-07-28, its compensating-controls cell corrected by code review 2026-07-28, and re-executed 2026-08-01 alongside C5a's selector: **Total: 3, Errors: 0, Failed: 0, Skipped: 0** | complete | 2026-08-01 |
| C4b - Static file-based seal limitation | Platform Operations owner Jérôme Piquot (`jpiquot`) | `31-1-openbao-platform-evidence.md` section 4, C4b decision for the section 9.1 measured profile | verified — Jérôme Piquot (`jpiquot`) accepted the documented static file-based seal by sole-owner decision | complete | 2026-11-22 |
| C5a - Accepted limitation **documented**: namespace-wide port 8200 ingress | Hexalith Platform Operations (`jpiquot`) | The `Namespace-wide port 8200 ingress` row of the same table, naming the admitted namespaces and the pods they cover as measured. Own command: the same two `-method` selectors as C4a, **plus** `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests.DeployedProfileTable_PinsEveryMeasuredRowByKey -parallel none -noLogo`, added by second-pass code review 2026-07-28 — the two C4a selectors assert no namespace or pod name, so before it every pod name in this row could be blanked with the suite green | verified — guard executed 2026-07-28 and re-executed 2026-08-01: **Total: 3, Errors: 0, Failed: 0, Skipped: 0** | complete | 2026-08-01 |
| C5b - Namespace-wide port 8200 ingress limitation | Platform Operations owner Jérôme Piquot (`jpiquot`) | `31-1-openbao-platform-evidence.md` section 4, C5b decision for the section 9.1 measured profile | verified — Jérôme Piquot (`jpiquot`) accepted the documented namespace-wide port 8200 ingress by sole-owner decision | complete | 2026-11-22 |
| C6 - No secret value in documentation, evidence, or snapshot | Memories Maintainer + security reviewer (`murat-tea-for-jpiquot`) | The negative assertions over `docs/operations/openbao.md`, `31-1-openbao-platform-evidence.md` **and** `31-1-create-story-scope-evidence.md` (the third record added by code review 2026-07-28, closing the gap against AC3's "any evidence artifact" wording). Own command: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests.PlatformRecords_ContainNoSecretShapedMaterial -method Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests.PlatformRecords_ContainNoLeakedToolCallMarkup -parallel none -noLogo`. Serves AC3 and NFR9 | verified — negative assertions executed over all three records, and independently re-derived outside the test assembly by code review 2026-07-28 | complete | 2026-07-28 |
| C7 - Documented platform profile under amended AC2 | Platform Operations owner Jérôme Piquot (`jpiquot`) | `31-1-openbao-platform-evidence.md` section 4, C7 decision for the section 9.1 measured profile | verified — Jérôme Piquot (`jpiquot`) closed documentation of the measured profile under amended AC2 by sole-owner decision | complete | 2026-11-22 |

**Split recorded 2026-08-01** by approved Sprint Change Proposal 2026-08-01 (Story 31.1 checkpoint split and
Epic 31 activation gate). Checkpoints `C4` and `C5` each carried two gates — a documentation obligation and an
independent security countersignature — under one shared review and completion state, against `epics.md:554`
("A single table row covering multiple gates does not satisfy it — one row per gate is required, because a
shared review state and completion date cannot record partial completion"). This is the same defect this
story's second-pass code review cured for C2 by splitting out the `helm diff` reproduction gate; C4 and C5
were not given the same treatment at the time.

At the time of the August split, the following disposition applied. Splitting closes nothing that was open. The documentation halves were already asserted by an executed guard
before the split and are now recorded as C4a and C5a. The countersignature halves are now C4b and C5b and
remain `pending` / `not complete` with their owners and the 2026-10-26 reopen trigger intact. **Story 31.1
still does not reach `done`**, and no security evaluation is claimed to have occurred.

This supersedes, in part only, success criterion 5 of the approved
`sprint-change-proposal-2026-07-28-story-31-1-deployed-profile-ac2-ratification.md` ("Both accepted
limitations remain in scope with checkpoint rows C4 and C5 `pending` / `not complete`"). Both limitations
remain in scope, unchanged; the countersignature gates remain `pending` / `not complete`, unchanged. Only the
documentation gates move to `complete`, in rows of their own, on evidence that was already executed when that
criterion was written.

## Dev Notes

### Developer Context

The OpenBao `hexalith-keys` platform is **already deployed and running**. This story does not stand it up. It formalizes ownership, corrects the record, and puts the accepted limitations on file so that Story 31.2's runtime `secretstore` migration is evaluated against a known baseline.

Epic 29 already delivered the Aspire/AppHost-local OpenBao topology (Story 29.1, `done`). Nothing in `src/Hexalith.Memories.AppHost/**` is in scope here. Story 31.2 owns `deploy/kubernetes/base/dapr/secretstore.yaml` - which, note, **already** declares `secretstores.hashicorp.vault` as of commit `4d2e4e2f`. Do not touch it, do not claim its migration, and do not close Story 31.2's acceptance criteria from this story's evidence.

### Deployed-State Drift Measured At Creation

Measured 2026-07-28 by read-only probe against context `jpiquot@local`. **Re-derive all of it in Task 1 before writing documentation.** Every row is a fact the tracked artifacts and `docs/operations/openbao.md` currently contradict.

| Subject | Tracked artifact / current doc says | Deployed platform measured 2026-07-28 |
| :------ | :---------------------------------- | :------------------------------------ |
| Replicas | `standalone.enabled: true`, `ha.enabled: false`; doc: "single-node integrated Raft", "single-server deployment" | StatefulSet `.spec.replicas = 3`; pods `hexalith-keys-0/1/2` all `1/1 Running` |
| HA mode | `service.active.enabled: false`, `service.standby.enabled: false`; doc: "not server or node high availability" | `bao status` reports `ha_enabled: true`, `leader_address: https://10.233.102.188:8200`; Services `hexalith-keys-active` and `hexalith-keys-standby` exist |
| Node topology | Not stated; implied by "the target Kubernetes cluster has one node" | **Confirmed: one node.** `node1`, `control-plane,worker`, `v1.34.9`. All three voters and both snapshot Jobs are scheduled on it. Process-level failover is real; node-level availability is not. This is what AC2's amended premise names, and it is why the no-HA claim stands |
| Raft config | `storage "raft"` with `node_id = "hexalith-keys-0"`, no join | Deployed `hexalith-keys-config` has no `node_id` and adds a `retry_join` block against `hexalith-keys-0.hexalith-keys-internal.openbao.svc.cluster.local:8200` |
| Service registration | `serviceAccount.serviceDiscovery.enabled: false`; no registration stanza | Deployed config adds `service_registration "kubernetes" {}`; Role `hexalith-keys-discovery-role` and its RoleBinding exist |
| ServiceAccount token | `service-account-hardening.yaml` sets `automountServiceAccountToken: false`; doc: applied "so the server does not receive an unused Kubernetes API token" | SA is `false` but pod `hexalith-keys-0` sets `automountServiceAccountToken: true`, which wins at pod level. The token **is** mounted and **is** used by service registration |
| NetworkPolicy ingress | Two rules: `hexalith-memories` namespace on 8200, and self-selector on 8200/8201 | Adds a third source: `cert-manager` namespace on 8200 |
| Backup | Doc: "loss of the single node still requires an off-cluster Raft snapshot and recovery plan" | CronJob `openbao-raft-snapshot` at `30 0 * * *` with ServiceAccount `openbao-snapshot`, PVC `openbao-snapshots` (2Gi, Bound), two completed Jobs |
| Persistent volumes | Two 10Gi PVCs (`values.yaml` asserts exactly two `size: 10Gi`) | Six 10Gi PVCs (`data-` and `audit-` for each of three nodes), all `Bound`, plus the 2Gi snapshot PVC |
| Untracked Secret | Not mentioned | Secret `hexalith-keys-pki` exists in namespace `openbao` |
| Helm revisions | Doc pins one deployment ID `…-hexalith-keys-r2` | Nine `sh.helm.release.v1.hexalith-keys.v1…v9` release Secrets |
| Profile annotations | Doc: "Both namespaces carry the profile identity as annotations so an evidence capture can reject drift before running a probe" | Namespace annotations still read composite `4183b741eac062d962a8ff1860a7aa049719a75f47e38e6fdcfb0fe1aeaa5d45` and deployment ID `memories-production-2.11.0-c7c2ca21-hexalith-keys-r2`. The configuration drifted underneath unchanged annotations, so the annotation does **not** reject drift |

**What is still exactly true and must not be softened:**

- Image digest `quay.io/openbao/openbao@sha256:900bb64d0671cd1d82b693c56206f7263b582445f3a3bb6ba6e5213f524a6653`; `bao status` reports version `2.6.0`, `initialized: true`, `sealed: false`, `storage_type: raft`.
- Namespace `openbao` carries the Restricted Pod Security enforce/audit/warn labels and both ownership annotations.
- All Services are `ClusterIP`; TLS is on (`tls_disable = 0`, `tls_min_version = "tls12"`); the persistent JSON audit device is configured.
- **AC2 limitation 1 holds verbatim:** `seal "static"` with `current_key = file:///openbao/userconfig/openbao-seal/current.key`, mounted from Secret `openbao-seal` in the same namespace as the data PVCs.
- **AC2 limitation 2 holds and has widened:** the NetworkPolicy admits every pod in `hexalith-memories` (7 at measurement) and every pod in `cert-manager` on port 8200.

Read-only probes used (safe to repeat; none reads a Secret's contents):

```bash
kubectl get nodes -o wide
kubectl -n openbao get pods -o custom-columns=NAME:.metadata.name,NODE:.spec.nodeName
kubectl -n openbao get pod,service,pvc,networkpolicy
kubectl -n openbao get statefulset hexalith-keys -o jsonpath='{.spec.replicas}'
kubectl -n openbao get cm hexalith-keys-config -o jsonpath='{.data}'
kubectl -n openbao get networkpolicy hexalith-keys -o jsonpath='{.spec}' | jq .
kubectl -n openbao get pod hexalith-keys-0 -o jsonpath='{.spec.automountServiceAccountToken}|{.spec.serviceAccountName}|{.status.containerStatuses[0].imageID}'
kubectl -n openbao get sa hexalith-keys -o jsonpath='{.automountServiceAccountToken}'
kubectl -n openbao get role,rolebinding
kubectl -n openbao get cronjob,job
kubectl -n openbao get secret --no-headers -o custom-columns=NAME:.metadata.name,TYPE:.type
kubectl get ns openbao -o jsonpath='{.metadata.labels}{"\n"}{.metadata.annotations}'
kubectl -n openbao exec hexalith-keys-0 -- env BAO_CACERT=/openbao/userconfig/openbao-server-tls/ca.crt bao status -format=json | jq '{initialized,sealed,storage_type,ha_enabled,leader_address,version}'
```

### Ratified — AC2 deployed-profile qualifier (2026-07-28)

**Resolved.** The Administrator selected Path A on 2026-07-28 and approved the amendment recorded in `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-story-31-1-deployed-profile-ac2-ratification.md`. AC2 above and the matching `epics.md` acceptance criterion and Implementation-evidence clause were amended together.

**What was contradicted and what was not.** The original premise read "Given the single-node deployment profile". The platform runs three Raft voters with `ha_enabled: true`, so that premise was false about the Raft topology. A follow-up measurement found the Kubernetes cluster has exactly **one node** (`node1`, `control-plane,worker`), with all three voters co-located on it - so "single-node" remained true about the hosting and the failure domain. The amendment keeps the phrase where it is accurate and drops it where it is not.

**Consequences for implementation:**

- Both accepted limitations are unchanged in substance. C4 (static file-based seal) and C5 (namespace-wide port 8200 ingress) stay in scope with their owners and evidence.
- The "neither limitation is described as hardened or production-HA" clause stands and now carries more weight: with three voters, a reader could mistake process-level failover for real availability. Say plainly that leader election exists **and** that one node holds the entire quorum.
- The amendment added one clause: the documented voter count and HA mode must match the running platform, not the tracked manifest. This is enforceable in Task 5 - assert the documented replica count and HA mode against the measured values, not against `values.yaml`. It exists because the drift below crossed nine Helm revisions with the profile-hash annotations unchanged.
- Do not revert the platform to single-voter Raft under this story. If that is ever wanted it is a separate live change needing Platform Operations approval on its own merits.

### Course Correction Record

- Approved by Administrator on 2026-07-28 in `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-story-31-1-deployed-profile-ac2-ratification.md`.
- Active effect: amend Story 31.1 AC2's premise and limitation label in both `epics.md` and this story file to name the deployed availability profile as measured; add the voter-count/HA-mode accuracy clause; align the `epics.md` Implementation-evidence clause. Both accepted limitations, all checkpoint rows, every owner, and the required-row set are unchanged.
- Scope classification: Minor; routed to `dev-story` for Story 31.1. No status advances, no story added, removed, renumbered, or split, no `sprint-status.yaml` change, and no change to the running platform.
- Not changed: `docs/operations/openbao.md` and `deploy/openbao/**` (this story's own deliverables), any Story 31.2 scope, the `resolved` `DW 27.3-CR6` record, and every previously approved dated sprint change proposal.

### Scope Boundary

**In scope:** `deploy/openbao/values.yaml`, `namespace.yaml`, `service-account-hardening.yaml`, `smoke-test.yaml`, `docs/operations/openbao.md`, the new documentation guard test, the deliberate update to the existing OpenBao manifest assertions it collides with, and this story's evidence artifact.

**Out of scope — Platform Operations (carved out 2026-07-28):** proving that the reconciled `deploy/openbao/values.yaml` reproduces the deployed Helm release. `helm` is absent from this environment and the alternative source is a release Secret payload Task 1 forbids reading, so no Story 31.1 owner can produce this evidence. Ratified by the approved Sprint Change Proposal 2026-07-28 (Story 31.1 scope ratifications); the reconciliation stays recorded as a named divergence in `docs/operations/openbao.md` with owner `jpiquot` and a `helm diff` reopen trigger. Story 31.1 documents the platform; it does not claim to reproduce it.

**Out of scope — Story 31.2:** `deploy/kubernetes/base/dapr/secretstore.yaml`, the per-Secret justification inventory for remaining Kubernetes Secrets, the structural no-SDK proof, and the runtime secret-resolution negative proof.

**Out of scope — Epic 29:** `src/Hexalith.Memories.AppHost/**`, `src/Hexalith.Memories.Aspire/**`, `deploy/dapr/**`, and the AppHost OpenBao tests. Story 29.1 is `done`; do not reopen it.

**Out of scope — Story 27.3:** the access-telemetry-specific secret components and the `PG-ONPREM-1` secret backing. `DW 27.3-CR17` names Stories 31.1/31.2 as the blocking owner of the missing `openbao-runtime-bootstrap` Secret in the disposable `kind` verification lane; that lane is Story 27.3 checkpoint C2 and is **not** discharged here. Repairing it is neither required nor forbidden by this story - if it is repaired, it is recorded against `DW 27.3-CR17`, not claimed as an AC of this story.

### Slice Proof

**Thin vertical slice:** measure the running platform, reconcile the four owned manifests and the operations document to it, execute the smoke test and record its result, record both accepted limitations with full owner/consequence/controls/reopen-trigger detail, bind all of it with one executable documentation guard, and obtain the reviewer's dated evaluation.

This is the minimum coherent slice because a documentation change with no executable binding drifts again the same week, and a limitation recorded without an owner and a reopen trigger is not an accepted limitation. It stops short of the runtime migration, which is Story 31.2's independently deployable outcome.

**Amended 2026-07-28 by second-pass code review — what the slice actually delivered.** Two of the six activities enumerated above were not achieved, and the slice record must say so rather than leave the create-story text standing:

- **Reconciling the manifests is delivered; proving the reconciliation reproduces the deployed release is not.** `helm` is absent from this environment, so `deploy/openbao/values.yaml` is reconciled *to* the measurement but never rendered against the release. That outcome was carved out of this story by the approved Sprint Change Proposal 2026-07-28 (Story 31.1 scope ratifications) and is Platform Operations work.
- **The reviewer's dated evaluation was never obtained.** Checkpoint C7 is closed by an approved time-bounded waiver expiring 2026-10-26, whose approver is recorded as not independent of the platform owner. No evaluation was performed and none is claimed.

Everything else in the slice — the re-measurement, the documentation rewritten against it, the executed smoke test under the shipped manifest, both accepted limitations with full owner/consequence/controls/reopen-trigger detail, and the executable guard — is delivered and evidenced.

### Security and Documentation Guardrails

- **Never expose secrets** (project-context critical rule, NFR9). No unseal key, recovery share, root or operator token, TLS private key, or CA private material in the doc, the evidence artifact, a test fixture, or a snapshot. `kubectl get secret` for names and types only.
- Architecture **D31** is invariant and unchanged by this story: product services reach secrets only through the Dapr Secrets API. This story adds no code path to OpenBao.
- The runtime and access-telemetry OpenBao prefixes are shared **application** scopes, not tenant partitions. Do not describe them as per-tenant isolation.
- Do not weaken the Restricted Pod Security profile to make the upstream Helm test hook run; the checked-in smoke-test Job exists precisely because the chart's hook does not declare the required security context.
- Documentation accuracy is the deliverable here. A claim that cannot be re-derived from a read-only probe does not belong in the document.

### Epic AC Verification

**Adoption row, appended 2026-07-28 by second-pass code review.** Story 31.1 was created before
`_bmad/custom/epic-ac-verification.md` existed. The approved Sprint Change Proposal 2026-07-28 (Epic AC
verification against code) records that Epic 31 in-flight stories "adopt via a dated adoption row on the
first participating workflow"; this review is that workflow. History is not reconstructed — the rows below
cover the claims this story is built on, re-derived against the current worktree, not the claims as they
stood at creation.

Verified 2026-07-28 against `327d1a9d`…worktree, context `jpiquot@local`.

| Epic claim | Class | Command / evidence | Observed | Verdict |
| :--------- | :---- | :----------------- | :------- | :------ |
| "the deployed availability profile as measured - OpenBao Raft voters co-located on a single Kubernetes node" (AC2 premise) | Quantitative + Behavioral | `kubectl -n openbao get statefulset hexalith-keys -o jsonpath='{.spec.replicas}'`; `kubectl get nodes -o wide`; `kubectl -n openbao exec hexalith-keys-0 -- env BAO_CACERT=… bao status -format=json` | `3` voters; one node `node1` (`control-plane,worker`); `ha_enabled: true` | `confirmed` — as amended. The ORIGINAL premise "the single-node deployment profile" was `corrected` on 2026-07-27/28 and the planning artifact was corrected with it (approved Sprint Change Proposal 2026-07-28, deployed-profile AC2 ratification, amending `epics.md` §4.1). This is the exemplar the policy exists to catch, and it was caught by a correct-course rather than by creation-time verification |
| "`bao status` reports version `2.6.0`, `initialized: true`, `sealed: false`, `storage_type: raft`" | Existence + Quantitative | the `bao status` command above | `{"initialized":true,"sealed":false,"storage_type":"raft","ha_enabled":true,"version":"2.6.0"}` | `confirmed` |
| "`deploy/kubernetes/base/dapr/secretstore.yaml` … **already** declares `secretstores.hashicorp.vault` as of commit `4d2e4e2f`" | Existence + Location | `grep -n "type:" deploy/kubernetes/base/dapr/secretstore.yaml` | line 6: `type: secretstores.hashicorp.vault` | `confirmed` |
| "`4d2e4e2f` is the **only** commit that has ever touched `deploy/openbao/**` or `docs/operations/openbao.md`" | Existence | `git log --oneline 327d1a9d -- deploy/openbao docs/operations/openbao.md` | single commit `4d2e4e2f` at the story baseline | `confirmed` at baseline; superseded by this story's own commits |
| "the untracked non-Helm ClusterRoleBinding `hexalith-keys-tokenreview` duplicates the chart-rendered `hexalith-keys-server-binding`" | Existence | `kubectl get clusterrolebinding \| grep hexalith-keys` | both bindings present, both `ClusterRole/system:auth-delegator`, age 8d | `confirmed` |
| "the reconciled `values.yaml` reproduces the deployed release" | Behavioral | `which helm`; `helm diff` / `helm upgrade --dry-run` | `helm` not found; no read-only path to a chart render exists here | `unverifiable` — blocker: no `helm` client in this environment and the release Secret payload is forbidden by Task 1. Owner: Hexalith Platform Operations (`jpiquot`). Consequence: the manifest describes the platform but is not proven to reproduce it. Reopen trigger: an empty `helm diff` recorded in the evidence artifact. **Carved out of Story 31.1** by the approved Sprint Change Proposal 2026-07-28 (Story 31.1 scope ratifications), so it is not load-bearing for this story's scope |
| "the security reviewer evaluates it" (AC2 `When` clause); `epics.md` required Implementation-evidence row "the security reviewer's recorded evaluation" | Existence | evidence section 4 | no evaluation was performed; C7 closed by an approved time-bounded waiver whose approver is not independent of the platform owner | `confirmed` gap in the implementation, **not** a corrected claim. Per the policy's "Never delete or weaken an acceptance criterion to make it match the code", AC2 stands as written and the gap is recorded rather than the criterion narrowed |

**Planning-artifact corrections applied for every `corrected` row:** the AC2 premise correction is carried
in `epics.md` by the approved 2026-07-28 deployed-profile ratification. Two further claims this story
measured false live in another story's record and were corrected there under an explicit Administrator
authorization: `27-3-production-adapter-and-deployment-profile.md` described this platform as "single-node
Raft" with "no Kubernetes API token", and now carries a dated correction note naming the observed truth and
the story that measured it.

### Remediation Runtime Checklist Applicability

**Not applicable — no workflow/runtime surface touched.** Re-derived from the actual change surfaces: this story changes documentation, four Kubernetes manifests describing an already-running secrets platform, and one test class. It touches no Dapr workflow, child workflow, or activity registration (Category 1, 2); no cleanup, deletion, compensation, or dedup of shared or tenant-scoped state (Category 3); and no migration, blue/green cutover, rollback, abort, or staging key, index, or alias (Category 4) - the runtime `secretstore` migration is Story 31.2. Category 5 File List reconciliation is discharged by the story phase ledger and is not duplicated here.

If Task 2 grows to apply a live change to the running platform under Path B, re-derive applicability before proceeding rather than inheriting this note.

### Tenant Isolation Evidence Applicability

**Not applicable — no tenant surface touched.** This story changes no tenant or case routing, endpoint filter, auth claim, tenant status, index/key/graph selection, actor ID, storage or query selector, MCP authorization or execution, evidence scope display, verifier marker, attribution, or tenant-scoped data movement. The OpenBao prefixes documented here are application scopes, and the allow-listed secret-name selection that is the tenant-safety seam is unchanged. State this explicitly in the completion record rather than leaving it implied; a secrets-boundary story will be asked.

### Expected File Ownership

| Disposition | Path | Story 31.1 expectation |
| :---------- | :--- | :--------------------- |
| Update | `docs/operations/openbao.md` | Rewrite against the measured platform; add the accepted-limitations table and the recorded smoke-test result |
| Update | `deploy/openbao/values.yaml` | Reconcile to the deployed HA configuration, or carry a named divergence list |
| Update | `deploy/openbao/namespace.yaml` | Only if a measured divergence requires it; PSA labels and ownership annotations are already exact |
| Update | `deploy/openbao/service-account-hardening.yaml` | Only if the reconciliation changes it; the narrative correction belongs in the doc |
| Update | `deploy/openbao/smoke-test.yaml` | Only if the executed run shows the manifest no longer matches the platform |
| New | `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` | The structure-aware documentation guard |
| Update | `tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs` | Deliberate update of `OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal` to the reconciled contract |
| New | `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` | Measurement transcript, executed smoke-test result, reviewer evaluation |
| Update | `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md` | This story file |
| Update | `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` | Status transitions only |
| Preserve | `deploy/kubernetes/base/dapr/secretstore.yaml` | Story 31.2 |
| Preserve | `src/Hexalith.Memories.AppHost/**`, `src/Hexalith.Memories.Aspire/**`, `deploy/dapr/**` | Epic 29 |

Treat this table as guidance, not permission to overwrite concurrent work. Re-read every path immediately before editing and reconcile actual paths in the phase ledger.

### Testing Baseline and Planned Delta

Creation used a fresh Release build that completed with 0 warnings and 0 errors:

```text
DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0
```

The runner-derived baseline uses the named unit **xUnit test method**:

```text
DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo
```

| Lane | Creation baseline (methods) | Planned Story 31.1 delta |
| :--- | --------------------------: | -----------------------: |
| `Hexalith.Memories.Server.Tests`, all xUnit methods | 2,190 | +6..10 |
| `Hexalith.Memories.Server.Tests.Deployment` namespace | 48 | +6..10 (all of the above) |
| `OpenBaoPlatformDocumentationTests` | 0 (class does not exist) | new class, +6..10 |
| `ProductionDeploymentArtifactsTests` | 9 | +0 expected; assertions change, method count should not |
| `DeploymentConfigurationContractTests` (pattern source) | 7 | +0; read-only reference |
| `OperationalRunbookSetTests` | 9 | +0; `openbao.md` is in neither its required nor its preserved list |

Sorted method-set SHA-256 at creation: `bd27c3da547f6efacc2fc9ce9abd2360794c77e52e4a5fd7c6a4a5e73a28b4d0`. Built assembly SHA-256: `3d87d277470fc3f419f5946724c33e528c102dea361e16610c7b12161d09c30c`.

Planned ranges are estimates, never evidence. At implementation time rebuild first, capture pre/post runner inventories, state any external same-lane delta separately, and record only observed comparable changes.

`dotnet test` fails in this sandbox with a `SocketException (13)`; use `dotnet exec` against the xUnit v3 assembly with `DiffEngine_Disabled=true`, as every command above does.

### Historical Context Classification

| Source | Classification | Permitted use |
| :----- | :------------- | :------------ |
| Current deployed platform, measured read-only | current-narrow-pattern | The authoritative subject of this story; all documentation derives from re-measurement |
| Current `deploy/openbao/**` and `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_*` | current-narrow-pattern | Manifest identity and the existing assertion style, both re-verified against the deployed platform before reuse |
| Story 26.1 / commit `7217ef89`, origin of `ProductionDeploymentArtifactsTests` | current-narrow-pattern (whole-story shape is `anti-template`) | Added by code review 2026-07-28, which found this row missing. Only the class's assertion mechanism is reused, re-verified by the 9-cases-0-failed regression run in evidence section 5.5 and again after the review patches. Story 26.1's whole-story shape is classified `anti-template` by Stories 27.1, 27.2, 27.3 and 29.1, and none of its task shape, AC breadth, or completion-evidence model is carried here |
| `DeploymentConfigurationContractTests`, originating in Story 18.2 (commit `7a92ce4b`, `test(story-18.2): guard deployment configuration contract`) | current-narrow-pattern | Added by second-pass code review 2026-07-28, which found the originating story unnamed. Only the assertion mechanism is reused; Story 18.2's whole-story shape carries no anti-template marker and none of its task shape or AC breadth is carried here |
| `MarkdownContractDocument` + `ContractDocumentGuard`, originating in `spec-contract-doc-drift-guard-hardening` (commit `8bb0708a`, 2026-07-16) | current-narrow-pattern | Added by second-pass code review 2026-07-28. The helper API only — `GetTableHeader`/`GetTableRows`/`GetSection` and `FindLeakedToolCallMarkup` — re-verified against current source by the executed guard run |
| Story 29.1 whole-story shape | anti-template | Its six-task AppHost slice, live-Aspire evidence model, and 27-path File List must not shape this documentation story |
| Story 29.1 security guardrails (D31 invariance, prefixes are not tenant partitions, never log response bodies) | current-narrow-pattern | Re-verified security constraints that still bind |
| Story 27.3 whole checkpoint shape | anti-template | Its 25-row C1 gate table, Checkpoint Execution Contract, and retention gates must not be copied. Only the four checkpoint column semantics the epic mandates are reused |
| Story 27.3 AC4 unassigned-approver blocker record | historical-reference-only | The honest way to record an unsigned reviewer; see C7 |
| Pre-split Story 31.1 (platform + runtime migration bundled) | anti-template | Superseded by the 2026-07-27 split. Do not reintroduce the `secretstore` migration into this story |
| `DW 27.3-CR6` and `DW 27.3-CR16` | historical-reference-only | Split provenance and the origin of the two named limitations; they do not define this story's shape |
| `DW 27.3-CR17` | historical-reference-only | Names 31.1/31.2 as blocking owner of the `kind` lane's missing bootstrap Secret; explicitly not an AC here |
| Epic 26 / Story 26.5 runbook-set shape | anti-template | `openbao.md` is not a Story 26.5 runbook and must not be forced into its eight-heading template |
| Commit `4d2e4e2f` | historical-reference-only | Provenance of the platform and of `secretstore.yaml`'s existing `hashicorp.vault` type; reusable facts come from re-measurement |

### Git Intelligence

- `4d2e4e2f` (`feat(openbao): Implement OpenBao-first secret management in Hexalith`) is the **only** commit that has ever touched `deploy/openbao/**` or `docs/operations/openbao.md`. Everything measured in the drift table above happened to the live cluster without a corresponding commit - which is the strongest available argument for the executable guard in Task 5.
- Creation baseline is `327d1a9d` (`fix: update subproject references and address deferred work status verification issues`).
- The recent history is Story 27.3 evidence and CI/release work (`8368ce1c`, `b073aa57`, `3c24f8c2`, `13cf0cbb`). None of it touches this story's owned paths; do not absorb it into the File List.
- The worktree is dirty at creation with user-owned Story 27.3 and Epic 30/31 planning work. Those paths are excluded from this story's File List by name in the Change Log.

### Latest Technical Information

- **Pod-level `automountServiceAccountToken` overrides the ServiceAccount default.** This is why `service-account-hardening.yaml` is inert for the running server pods and why the doc's claim about it is false as deployed.
- **OpenBao static seal** keeps the key material in a file the server reads at start. Co-locating that file's Secret with the data PVCs in one namespace means one namespace-read compromise yields both halves. This is the substance of the C4 limitation and it is unchanged by the move to three voters.
- **Kubernetes NetworkPolicy `namespaceSelector` with no `podSelector`** admits every pod in the matched namespace. This is why the C5 limitation is namespace-wide rather than consumer-scoped.
- **`service_registration "kubernetes"`** requires the API token and the discovery Role that the deployed platform now has; it is what keeps the `-active`/`-standby` Service endpoints correct in HA mode.
- **Dapr documents OpenBao through `secretstores.hashicorp.vault`**; there is no separate OpenBao component type. Relevant to the doc's Dapr boundary table, which stays.
- OpenBao `2.6.0` remains the pinned version and the running version; this story changes no pin.

### Project Structure Notes

- Work in the root repository and use `Hexalith.Memories.slnx`; do not create a legacy `.sln`.
- `.editorconfig` and `Directory.Build.props` enforce nullable, analyzers, warnings-as-errors, implicit usings, and one type per file. New C# files require the ITANEO copyright header.
- Test naming is descriptive PascalCase; assertions use Shouldly, never raw `Assert.*`. A global `Xunit` using already exists.
- `.gitattributes` is authoritative: `*.md` materializes CRLF, `*.yaml` stays LF. Normalize Markdown with the idempotent two-step `sed -i -e 's/\r$//' -e 's/$/\r/'`; the bare append-CR form corrupts already-CRLF files.
- Do not initialize or update nested submodules, update dependencies, stage, commit, push, or clean the worktree unless separately requested. The `references/` gitlinks are user-owned.

### References

- [Epic 31 and Story 31.1](../../../archive-v6/epics.md#story-311-openbao-platform-hardening-and-documentation)
- [Sprint Change Proposal 2026-07-27 — Epic 31 split](../../../sprint-change-proposal-2026-07-27-profile-hash-deployment-ac-and-epic-splits.md#44-cr16--epic-31-split-1-story--2)
- [Sprint Change Proposal 2026-07-26 — DW 27.3-CR6 split](../../../sprint-change-proposal-2026-07-26-readiness-coherence-and-27-3-splits.md)
- [Architecture D31 — OpenBao-first DAPR secret provider](../../../architecture-memories/architecture-memories.md#d31--openbao-first-dapr-secret-provider)
- [PRD NFR9](../../../prd-memories/prd-memories.md#non-functional-requirements)
- [Canonical project context](../../../../project-context.md)
- [Deferred work: DW 27.3-CR6, CR16, CR17](../../../deferred-work.md)
- [Story 29.1 — Aspire-local OpenBao topology (done, out of scope)](../../../archive-v6/build-records/29-1-openbao-backed-apphost-secret-topology.md)
- [Current operations document](../../../../../docs/operations/openbao.md)
- [OpenBao Kubernetes deployment](https://openbao.org/docs/platform/k8s/)
- [OpenBao Helm production checklist](https://openbao.org/docs/platform/k8s/helm/run/)
- [OpenBao static seal](https://openbao.org/docs/configuration/seal/static/)
- [OpenBao Raft storage and `retry_join`](https://openbao.org/docs/configuration/storage/raft/)
- [OpenBao Kubernetes service registration](https://openbao.org/docs/configuration/service-registration/kubernetes/)
- [Kubernetes ServiceAccount token automounting](https://kubernetes.io/docs/tasks/configure-pod-container/configure-service-account/)
- [Kubernetes NetworkPolicy selectors](https://kubernetes.io/docs/concepts/services-networking/network-policies/)
- [Dapr HashiCorp Vault secret store](https://docs.dapr.io/reference/components-reference/supported-secret-stores/hashicorp-vault/)

## File Scope

The November 22 sole-owner closeout covers these records and their verification.

Allowed files for this story:

- `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/31-2-runtime-dapr-secret-store-migration.md`
- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-31-context.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-eval-01-peer-tls-remediation.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-4.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md`
- `_bmad-output/initiative-memories/archive-v6/epics.md`
- `docs/governance/openbao-independent-security-review.md`
- `docs/operations/openbao.md`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.SecurityControls.cs`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.SecurityGuards.cs`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.SoleOwner.cs`
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs`

## Dev Agent Record

### Agent Model Used

Claude Opus 5 (`claude-opus-5`)

### Debug Log References

- 2026-07-28: Loaded Epic 31, the 2026-07-27 sprint change proposal, architecture D31, PRD NFR9, canonical project context, the story-scope guard, the story phase ledger, the remediation runtime checklist, story-creation lessons, and the current tracked OpenBao manifests, documentation, and deployment tests.
- 2026-07-28: Measured the deployed `openbao` namespace read-only against context `jpiquot@local` and recorded the drift table above. No Secret contents were read, printed, or stored.
- 2026-07-28: Captured the fresh Release build and runner-derived discovery baseline for `Hexalith.Memories.Server.Tests`.
- 2026-07-28 (dev-story): Re-ran every read-only probe against context `jpiquot@local` before writing any documentation. All creation-time drift rows re-confirmed, and three further divergences found that creation had not: `server.authDelegator.enabled` is `true` on the platform while the file declared `false`; an untracked, non-Helm ClusterRoleBinding `hexalith-keys-tokenreview` duplicates the chart-rendered `hexalith-keys-server-binding`; and no cert-manager `Certificate` or `Issuer` exists in namespace `openbao` to justify the cert-manager NetworkPolicy rule. No Secret contents were read, printed, or stored at any point.
- 2026-07-28 (dev-story): Executed the checked-in smoke test end to end and captured the Job payload 7 seconds after creation, well inside `ttlSecondsAfterFinished: 300`.
- 2026-07-28 (dev-story): Proved the new guard is not vacuous with ten mutations applied to the real files, each reverted and each file confirmed byte-identical afterwards. The run also exposed a false positive in the guard's own long-run heuristic, which reported five of this story's test method names; the rule was tightened to require base64 density (digits with mixed case) and re-proved against a real payload rather than relaxed. Recorded in evidence section 5.4.
- 2026-07-28 (dev-story): The built-assembly SHA-256 was dropped as evidence. Two Release builds of unchanged sources produced different assembly hashes while yielding a byte-identical sorted method set, so the assembly hash cannot support count agreement. The sorted method-set SHA-256 is used instead.
- 2026-07-28 (dev-story, post-review): Resumed the story after code review had applied all 29 `patch` findings and the Administrator had resolved all 8 `decision-needed` findings. Every task and every review-finding checkbox was already `[x]`, so this phase performed no new implementation. It discharged the one outstanding executable obligation, re-verified the whole evidence base against the post-patch tree, and closed the phase.
- 2026-07-28 (dev-story, post-review): Re-executed the smoke test under the CA-only `items: [ca.crt]` manifest that code review introduced. The projection was verified against the Job and Pod objects the API server admitted, not against the file that declares it, and `bao status` still verified the endpoint with `BAO_CACERT` resolving to a mount holding `ca.crt` alone — proving the security correction non-regressive rather than assuming it. Recorded in evidence section 3.1. No Secret contents were read: the `jsonpath` probes read volume declarations, which name keys and never their values.
- 2026-07-28 (dev-story, post-review): Re-derived the code-review row's discovery evidence independently. Total 2,200 methods, `Deployment` 58, class counts 10/9/7/9, and sorted method-set SHA-256 `eab323be…b656ae` all reproduced byte-identically, so the ledger arithmetic recorded by code review is confirmed rather than inherited. Phase delta `+0`: this phase added executed evidence and documentation, not tests.
- 2026-07-28 (dev-story, post-review): `helm` is still absent (`which helm` returns nothing), so the reconciled `values.yaml` remains unproven against the deployed release and the `done` gate code review set stands unmoved. This phase applied no change to the running platform beyond the self-reaping smoke-test Job.
- 2026-09-06 (dev-story): Bounded live re-measure against context `jpiquot@local` at 2026-09-06T21:55:01Z. Nodes, replica count, HA mode, `hexalith-keys` NetworkPolicy, and automount match the 2026-07-28 table (`unchanged`). `leader_address` moved `10.233.102.188` → `10.233.102.187` (process-level failover, not HA-mode drift). No Secret `.data` was read. No `helm` command was run (`helm: command not found`). No live NetworkPolicy or auth-delegator write. Smoke-test Job was not re-applied.
- 2026-09-06 (dev-story): Reworded the `has not been re-applied` named-divergence row and evidence §6.4 so the unproven reproduce-release gap stays open under Platform Operations with an empty `helm diff` reopen, and is no longer called a Story 31.1 `done` gate. The obligation is not discharged. C4b, C5b, and C7 are unchanged. `sprint-status.yaml` stays `in-progress`.
- 2026-09-08 (dev-story): Review-patch close-out. No extra kubectl. Qualified ClusterIP/"no ingress" to the four `hexalith-keys*` Services, added untracked-state rows for the §8.8 extra objects, restated C2 review state so helm empty-diff is not a Story 31.1 `done` gate, marked evidence §8.2 ClusterIP/PVC unprobed, and pointed §8.8 at those untracked rows. C4b, C5b, and C7 are unchanged. Story status is not `done`.


### Completion Notes List

- 2026-07-28: Created Story 31.1 as the documentation-and-accepted-limitations slice for the already-deployed OpenBao platform. Story 31.2's runtime `secretstore` migration is explicitly excluded.
- 2026-07-28: Recorded the measured divergence between the deployed platform and both the tracked manifests and the operations document, and routed AC2's contradicted "single-node" qualifier as an explicit decision rather than resolving it inside the story.
- 2026-07-28: Ultimate context engine analysis completed - comprehensive developer guide created.
- 2026-07-28 (dev-story): **AC1 satisfied.** All four owned files have their own section in `docs/operations/openbao.md` binding their deployed configuration, and the smoke test is runnable with a named command and carries a recorded, executed result.
- 2026-07-28 (dev-story): **AC2's documentation obligations satisfied as amended; AC2's reviewer-evaluation premise was never discharged.** Both limitations are recorded with substantive owner, consequence, compensating controls, and reopen trigger; neither is described as hardened, production-HA, highly available, or production-ready; and the documented voter count (`3`) and HA mode (`ha_enabled: true`) are pinned to the measured platform, with the manifest tied separately so a values.yaml-only drift also fails. **Qualified by code review 2026-07-28:** AC2 reads "**When** the security reviewer evaluates it", and no evaluator ever did — C7 is closed by an approved time-bounded waiver, not by an evaluation, and C4/C5 remain `not complete`. Read this note as covering the documentation half only. Code review also widened the forbidden-vocabulary ban to `## Availability profile` and `## Deployed profile as measured`, which the original scope excluded even though those are the sections a three-voter platform would most plausibly be overclaimed in, and corrected the seal row's compensating-controls cell, which listed two controls that sit inside the blast radius the row itself describes.
- 2026-07-28 (dev-story): **AC3 satisfied.** No secret value appears in the document, the evidence artifacts, or any test fixture; code review 2026-07-28 re-verified this independently by re-implementing every negative pattern outside the test assembly. The negative guard rejects PEM markers, OpenBao token shapes, `bao operator init` dump labels, and any unlabelled long key-shaped run — proven by **six** mutations targeting `PlatformRecords_ContainNoSecretShapedMaterial` out of the ten in evidence section 5.4 (the earlier "four" was a miscount). Code review closed three gaps in that guard: the base64 class excluded `/` and `=`, so roughly half of real base64 key material split into sub-threshold runs and was invisible; only the `hvs.` and legacy `s.` prefixes were matched, leaving `hvb.`, `hvr.`, `b.` and `r.` unmatched, and the legacy branch still has no mutation of its own; and the scan covered two of the story's three published records while AC3's wording is "any evidence artifact".
- 2026-07-28 (dev-story): **Checkpoint C7 is NOT closed.** No named evaluator signed a security evaluation, so C7 stays `pending` / `not complete` and carries an accepted blocker with owner, consequence, and reopen trigger in evidence section 4. **Restated by second-pass code review 2026-07-28:** C4 and C5 are `pending` / `not complete`, as the approved Sprint Change Proposal 2026-07-28 requires; their documentation artifact is asserted by the executed guard, but the row states are not `complete`. C7 is `waived, not evaluated` under an approved time-bounded waiver, not `pending`. Nothing in this story claims a security reviewer endorsed the platform, and the waiver's approver is now recorded as **not independent** of the platform owner (evidence section 4, `Approver independence`).
- 2026-07-28 (dev-story): The reconciled `deploy/openbao/values.yaml` was **not applied**. No `helm upgrade` was run and the running platform was not changed by this story. That gap is a named divergence with a `helm diff` reopen trigger, so the file is honest about describing the platform rather than being proven to reproduce it.
- 2026-07-28 (dev-story): **Remediation runtime checklist — not applicable, re-derived from the actual development diff.** The diff is one Markdown operations document, one Markdown evidence artifact, two Kubernetes manifests describing an already-running secrets platform, one new test class, and strengthened assertions in one existing test class. It touches no Dapr workflow, child workflow, or activity registration (Categories 1 and 2); no cleanup, deletion, compensation, or dedup of shared or tenant-scoped state (Category 3); and no migration, blue/green cutover, rollback, abort, or staging key, index, or alias (Category 4) — the runtime `secretstore` migration remains Story 31.2. Category 5 is discharged by the story phase ledger's File List reconciliation and is not duplicated. No live change was applied to the platform, so the Path B re-derivation trigger recorded at creation did not fire.
- 2026-07-28 (code-review): **Both applicability notes independently re-derived from the reviewed diff, not accepted as authored.** The reviewed change is three Markdown records, two planning artifacts, three Kubernetes manifests describing an already-running secrets platform, and two test classes. Remediation runtime checklist: **not applicable** — no Dapr workflow, child workflow or activity registration (Categories 1 and 2); no cleanup, deletion, compensation or dedup of shared or tenant-scoped state (Category 3); no migration, blue/green cutover, rollback, abort, or staging key, index or alias (Category 4), the runtime `secretstore` migration remaining Story 31.2; Category 5 discharged by the phase ledger at `matched 12/12`. The Path B re-derivation trigger did not fire: no `helm` command was run and the running platform was not changed by the review. No workflow/runtime dispatch, cleanup or rollback defect was found, so no new category was added to the policy. The two security defects the review did find — the smoke-test Job mounting the whole TLS Secret, and the unconsumed cluster-scoped `system:auth-delegator` grant — belong to secret exposure and authorization surface, neither of which is a checklist category. Tenant isolation evidence: **not applicable**, independently confirmed by `python3 tools/check-tenant-isolation-evidence.py --changed-files-file <changed>` reporting `No tenant-isolation surface changed; evidence check is a no-op.` over the full 21-path range.
- 2026-07-28 (dev-story, post-review): **Checkpoint C3's outstanding half is closed; every other open item is unchanged and still open.** The smoke test now has an executed result under the manifest that describes it, so AC1's "runnable with a named command and recorded result" clause is satisfied against the current tree rather than against a superseded one. Nothing else moved: the `helm diff` reproduction gate, the `cert-manager` ingress narrowing, the `system:auth-delegator` grant, the off-cluster snapshot copy, and the C7 waiver expiry all remain open obligations with their owners and reopen triggers intact in evidence section 6.4.
- 2026-07-28 (dev-story, post-review): **Story status advanced to `review`, not `done`.** `done` is barred by gates this phase could not and did not discharge: the reconciled `deploy/openbao/values.yaml` has never been proven to reproduce the deployed release (`helm` is absent from this environment), and checkpoints C4, C5 and C7 stand as the approved Sprint Change Proposal 2026-07-28 and the C7 waiver leave them. This phase deliberately advanced neither.
- 2026-07-28 (dev-story, post-review): **Remediation runtime checklist — still not applicable, re-derived from this phase's own diff rather than inherited.** This phase changed two Markdown records: the story file and its evidence artifact. It touches no Dapr workflow, child workflow, or activity registration (Categories 1 and 2); no cleanup, deletion, compensation, or dedup of shared or tenant-scoped state (Category 3); and no migration, blue/green cutover, rollback, abort, or staging key, index, or alias (Category 4). The smoke-test Job is a read-only status probe that creates no state and is self-reaping. Category 5 is discharged by the phase ledger's File List reconciliation. The Path B trigger recorded at creation — "if Task 2 grows to apply a live change to the running platform" — did not fire: no `helm` command was run and the platform configuration was not changed.
- 2026-07-28 (dev-story, post-review): **Tenant isolation evidence — still not applicable, re-derived from this phase's diff.** Two Markdown records changed. No tenant or case routing, endpoint filter, auth claim, tenant status, index/key/graph selection, actor ID, storage or query selector, MCP authorization or execution, evidence scope display, verifier marker, attribution, or tenant-scoped data movement is touched.
- 2026-07-28 (dev-story): **Tenant isolation evidence — not applicable, re-derived from the diff.** No tenant or case routing, endpoint filter, auth claim, tenant status, index/key/graph selection, actor ID, storage or query selector, MCP authorization or execution, evidence scope display, verifier marker, attribution, or tenant-scoped data movement changed. The OpenBao prefixes documented here are shared application scopes, and the document says so explicitly rather than describing them as per-tenant isolation.
- 2026-09-06 (dev-story): **Bounded re-measure matched; wording-only continuation.** Evidence section 8 records UTC `2026-09-06T21:55:01Z`, context `jpiquot@local`, and `unchanged` against the 2026-07-28 table for the bound probes. `docs/operations/openbao.md`, `deploy/openbao/values.yaml`, and `Measured*` were not updated. The helm empty-diff remains an open Platform Operations obligation and is no longer a Story 31.1 `done` gate.
- 2026-09-06 (dev-story): **C4b, C5b, and C7 are unchanged.** No independent countersignature was obtained. No evaluation is claimed. C7 stays waived until 2026-10-26. Story status is not `done`.
- 2026-09-06 (dev-story): Additional objects `deployment-seal-transit` (NodePort), `deployment-seal-external` (NetworkPolicy), and `deployment-seal-runner-token` (ServiceAccount token Secret, name/type only) were observed in namespace `openbao` and recorded in evidence §8.8. They are outside the bound comparison, so they were not promoted to a named divergence or a third accepted limitation.
- 2026-09-08 (dev-story): **Correction to the 2026-09-06 completion notes.** Those notes said `docs/operations/openbao.md`, `values.yaml`, and `Measured*` were not updated, and that `sprint-status.yaml` was not edited. The 2026-09-06 range did reword the helm divergence, scope the health ClusterIP sentence, add the §8 pointer, and later move then revert the sprint-status key (restored to `in-progress` 2026-09-08). `values.yaml` and `Measured*` were not updated. This close-out further qualifies ClusterIP/"no ingress" to the four `hexalith-keys*` Services, adds untracked-state rows for `deployment-seal-transit`, `deployment-seal-external`, and `deployment-seal-runner-token`, restates C2 review state so helm empty-diff is not a Story 31.1 `done` gate, and records a Change Log row with `-list methods` discovery and File List `matched N/N`. C4b, C5b, and C7 are unchanged. Story status is not `done`.


- **2026-11-16 implementation refresh:** Measured current server 2.6.2/chart label 0.29.5 with ten release metadata revisions, three healthy Raft voters on node1. Kept historical 2.6.0 and approved 2.6.4 identities separate. Current CA-only smoke completed 2026-11-16T15:46:10Z; admitted Job/Pod each project only ca.crt. Additional ingress sources and rendered-config drift are owned divergences, not added accepted limitations. C4b/C5b/C7 are pending / not complete, no completion date; independent reviewer unassigned and Administrator accountable for scheduling. Historical C7 waiver expired 2026-10-26. Story remains in-progress. Evidence section 9.5 records Debug/source net11.0 build success, 16 documentation cases and 1 pinned regression case passed, six refused stale-record mutations and a restored 16/16 run. Comparable discovery is 2454→2457 assembly methods, 101→104 Deployment, 13→16 documentation, 14→14 regression class; exactly three added and none removed.

- **2026-11-16 review correction and closeout:** The current capture establishes three healthy Raft-backed server replicas, not independently measured voting membership. Template declarations, ConfigMap declarations and actual runtime observations are now distinguished with owned proof gaps. This qualifies the earlier implementation-refresh wording about measured voters. All review findings were fixed, including synthetic controls that remain runnable after legitimate signed closure; no real security signature was recorded. Parent verification passed 18 documentation cases and 1 pinned regression case, with 0 build warnings/errors. Final comparable discovery is 2454→2459 methods (+5 this invocation: implementation +3, review +2), 101→106 Deployment, 13→18 documentation and 14→14 regression. Evidence §9.6 records exact commands and final discovery hash. C4b/C5b/C7 remain pending; Story 31.1 remains in-progress.

- **2026-11-16 bounded guard remediation:** EVAL-03 now fails through the actual published-record detector with trusted path/category/count only; synthetic controls check full exception rendering without exposing candidates or surrounding text. EVAL-04 now separates independent appointment, each checkpoint's signature/provenance/date/scope/independence, current summaries and all mandatory parent gates. Legacy wholly unsigned and whole-review signed formats are retained, with explicit verified-source/method provenance required for signed closure. Owner and owner-persona identities, including email forms, remain rejected. Different independent evaluators/dates and partial completion are fixed in-memory controls only. The authoritative C4b/C5b/C7 rows remain pending without completion dates; all checkpoint rows, measurements, attested reports, parent/epic/sprint status and Story 31.2 activation are preserved. Independent sign-off and the other platform findings remain external obligations. Final verification is recorded in the appended phase row and the remediation spec.

- **2026-11-22 sole-owner closeout.** Jérôme Piquot accepted the static seal and namespace-wide ingress and closed documentation of the November 16 measured profile under amended AC2. Evidence section 4 records the original declaration and its provenance. The November 16 evaluation requested changes. Platform Operations retains EVAL-01 and the remaining findings. The November 22 assistant signature covers the earlier build and tests.

### File List

- `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` — **partial ownership.** Story 31.1 owns only the `epic-31` and `31-1-openbao-platform-hardening-and-documentation` status rows. The Epic 27 rows in this file, including `27-5-running-pg-onprem-1-capability-qualification`, are Jérôme Piquot's concurrent 2026-07-28 work and are neither edited nor credited here. The file's working-tree CRLF endings are pre-existing and file-wide; they were not introduced by this story and were deliberately not normalized. **Reason corrected by code review 2026-07-28:** the original note claimed normalizing would rewrite all 745 lines and absorb concurrent work into this story's diff. That is false — `git ls-files --eol` reports `i/lf w/crlf attr/text eol=lf`, so git already stores this file as LF and the committed diff is **20 insertions and 6 deletions** (`git diff --numstat 327d1a9d…`, re-derived by second-pass code review 2026-07-28; the first review's "17 and 3" was accurate when written and has since moved). The decision to leave the worktree copy alone is harmless; only the recorded justification was wrong.
- `_bmad-output/initiative-memories/evidence/tests/31-1-create-story-scope-evidence.md`
- `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md` — **new.** Re-measurement transcript, reconciliation outcome, executed smoke-test result, C7 waiver record, and test evidence. Extended by the post-review `dev-story` phase with section 3.1 (the smoke-test re-run under the CA-only projection, discharging the section 6.4 obligation) and section 7 (post-review re-verification of the build, discovery, focused lanes, and whole-assembly regression). Extended 2026-09-06 with section 8 (bounded live re-measure) and a §6.4 helm reword that does not discharge that obligation. 2026-09-08: §8.2 ClusterIP/PVC marked unprobed; §8.8 points at the untracked-state rows; DW-729 remains the uncaptured `deployment-seal-external` `.spec`.
- `_bmad-output/initiative-memories/archive-v6/epics.md` — **partial ownership.** Story 31.1 owns **four** hunks: its `**Status:**` line, the amended AC2 premise, the amended limitation label, and the amended Implementation-evidence clause — plus, from 2026-07-28, the Owned-paths clause ratified by the Sprint Change Proposal 2026-07-28 (Story 31.1 scope ratifications) and the Story 31.2 status/gate-reading sync recorded by second-pass code review. The first review's "three hunks" undercounted. The remaining diff in this file is Jérôme Piquot's concurrent 2026-07-28 Epic 27 work and is neither edited nor credited here. Unchanged by dev-story.
- `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-story-31-1-deployed-profile-ac2-ratification.md`
- `deploy/openbao/service-account-hardening.yaml` — comment recording the measured pod-level override added; `automountServiceAccountToken: false` unchanged.
- `deploy/openbao/smoke-test.yaml` — **joined the cumulative set at code-review.** `dev-story` measured this file exact as deployed and left it unchanged; code review 2026-07-28 added an `items: [ca.crt]` projection to the `openbao-server-tls` volume, because without it the whole Secret — including the server private key `tls.key` — was mounted into the throwaway status pod. No other field changed.
- `deploy/openbao/values.yaml` — reconciled to the deployed HA release.
- `docs/operations/openbao.md` — rewritten against the measured platform. 2026-09-06: helm `has not been re-applied` divergence reworded so empty `helm diff` is a Platform Operations reopen, not a Story 31.1 `done` gate. 2026-09-08: ClusterIP/"no ingress" qualified to the four `hexalith-keys*` Services; `deployment-seal-transit`, `deployment-seal-external`, and `deployment-seal-runner-token` added to untracked-state with owner and reopen trigger.
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` — **new.** The structure-aware documentation guard, 13 methods. 2026-09-06: existing methods gained assertions that the helm `has not been re-applied` row is not a Story 31.1 `done` gate and that evidence §8 records the matching re-measure; method count unchanged. 2026-09-08: ClusterIP/`hexalith-keys*` pins, three untracked keys, and helm `does not reach done until` after markdown strip added in existing methods; method count unchanged.
- `tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs` — deliberate strengthening of `OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal` to the reconciled contract; no assertion deleted, method count unchanged.
- `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-story-31-1-scope-ratifications.md` — **new, joined at second code review.** Ratifies the `epics.md` Owned-paths widening and carves the manifest-reproduces-release outcome out to Platform Operations.
- `_bmad-output/initiative-memories/deferred-work.md` — **joined at second code review under explicit Administrator authorization.** `DW 27.3-CR17` is reassigned to Story 31.2 and Story 31.1 released as a blocking owner. The first review could record this only inside Story 31.1, leaving the enforcing artifact unchanged. No other entry is touched.
- `_bmad-output/initiative-memories/archive-v6/build-records/27-3-production-adapter-and-deployment-profile.md` — **joined at second code review under explicit Administrator authorization.** A dated correction note at the two claims Story 31.1 measured false ("single-node Raft", "no Kubernetes API token"). Story 27.3's own gates, status and evidence are untouched.
- `_bmad/custom/story-phase-ledger.md` — **joined at second code review.** Admits `correct-course` to the canonical phase set, the amendment the first review resolved but did not land.
- `tests/tooling/bmad_customization/bmad_customization_test.py` — **joined at second code review.** Extends the resolver fixture to assert the amended phase-name set; 16 tests, OK.
- `_bmad-output/initiative-memories/sprint-change-proposal-2026-08-01-story-31-1-checkpoint-split-and-epic-31-activation-gate.md` — **joined at correct-course 2026-08-01.** New. The approved proposal that splits C4/C5 into one-gate-per-row form and rebinds Epic 31's Story 31.2 activation gate. Jointly owned with Story 31.2, which credits it in its own File List.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation.md` — **joined at dev-story 2026-09-06.** Dispatch spec for this continuation. Execution checkboxes completed; story status not advanced.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-2.md` — **joined at dev-story 2026-09-08.** Review-patch close-out dispatch spec. Execution checkboxes completed; story status not advanced.

- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-3.md` — **joined at implementation refresh 2026-11-16.** Dispatch spec; frozen intent preserved. This phase edits six already-owned paths: this story, sprint-status (Epic 31 commentary only), platform evidence, epics (Story 31.1 summary only), OpenBao runbook, and documentation guards. No manifest or runtime Secret inventory changed.

- `_bmad-output/initiative-memories/archive-v6/epic-context/epic-31-context.md` — **refreshed during bmad-build planning 2026-11-16.** Generated context for this invocation; independently counted in the phase reconciliation.

**2026-11-16 phase reconciliation:** Matched **8/8** owned paths against dispatch baseline
`c64e292a46858058f6764095c8e01c2faa0ff3e0`, using `git diff --name-status` for the six tracked
implementation edits plus the generated epic context and `git status --short` for the untracked
dispatch spec. The eighth owned path is
`_bmad-output/initiative-memories/archive-v6/epic-context/epic-31-context.md`, regenerated by this bmad-build invocation
before planning; it was not a pre-existing user edit. Logs/scripts under ignored `artifacts/story-31-1/` are useful local verification results,
not additional tracked deliverables. All four `deploy/openbao/` manifests are byte-unchanged from
baseline; status values and Story 31.2 gate are unchanged. Markdown/C# use CRLF; YAML uses LF.



- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.SecurityGuards.cs` — joined at bounded guard remediation 2026-11-16; the same partial test type owns the pure secret-safe detector and per-checkpoint review validator.
- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.SecurityControls.cs` — joined at bounded guard remediation 2026-11-16; fixed positive/adversarial controls, independent of mutable real approval state.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-security-guard-remediation.md` — joined at bounded guard remediation 2026-11-16; approved local EVAL-03/EVAL-04 intent and verification. Parent closeout remains separate.
- `docs/governance/openbao-independent-security-review.md` — earlier handoff and coordination history retained; this phase appends the dated guard-remediation note, format requirements, validation boundary and continuing external dependency.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-4.md` — reconciled into the cumulative history 2026-11-16; the separate pending closeout draft and its preceding-turn edits are preserved, not executed or changed by this remediation.
- `_bmad-output/initiative-memories/evidence/tests/31-1-ai-security-review-2026-11-16.md` — reconciled into the cumulative history 2026-11-16; prior technical findings, unchanged in this remediation.
- `_bmad-output/initiative-memories/evidence/tests/31-1-ai-security-review-2026-11-16.json` — structured companion to the prior technical findings, unchanged in this remediation.
- `_bmad-output/initiative-memories/evidence/tests/31-1-assistant-security-evaluation-2026-11-16.md` — reconciled into the cumulative history 2026-11-16; immutable assistant report with author/owner attestations, unchanged in this remediation.
- `_bmad-output/initiative-memories/evidence/tests/31-1-assistant-security-evaluation-2026-11-16.json` — immutable structured companion and attestations, unchanged in this remediation.

**2026-11-16 guard-remediation File List reconciliation:** The cumulative list now has **31 paths**
(previous 22 plus 9 reconciled/new paths). Six paths belong to this bounded implementation: the
existing test file, two new focused partial files, the handoff, this story and the remediation spec.
The prior context refresh and pending closeout-draft edits predate this phase and are preserved.
Ignored local logs/scripts are verification artifacts, not tracked deliverables. Archived review
reports are included to retain the complete closeout history and receive no remediation credit.

- `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.SoleOwner.cs` — guard for the dated, story-specific exception.
- `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-eval-01-peer-tls-remediation.md` — dated attribution of the open finding at parent closeout.
- `_bmad-output/initiative-memories/archive-v6/build-records/31-2-runtime-dapr-secret-store-migration.md` — updated reference to the parent decision within the existing activation instructions.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| :--- | :---- | :----- | :--------- | :----------------------- |
| 2026-07-28 | create-story | Created context-ready Story 31.1; moved `epic-31` from `backlog` to `in-progress` and `31-1-openbao-platform-hardening-and-documentation` from `backlog` to `ready-for-dev`; left `31-2-runtime-dapr-secret-store-migration` at `backlog`. Recorded the measured deployed-state drift and the AC2 qualifier decision. No implementation, manifest, documentation, or dependency change occurred. | Actual phase delta **+0**, cumulative **+0**. Fresh Release build passed with 0 warnings / 0 errors: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0`. Runner-derived baseline, named unit **xUnit test method**, exact discovery command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo`: `Hexalith.Memories.Server.Tests` **2,190** methods, of which `Deployment` namespace **48**, `ProductionDeploymentArtifactsTests` **9**, `OperationalRunbookSetTests` **9**, `DeploymentConfigurationContractTests` **7**, and `OpenBaoPlatformDocumentationTests` **0** (class absent). Sorted method-set SHA-256 `bd27c3da547f6efacc2fc9ce9abd2360794c77e52e4a5fd7c6a4a5e73a28b4d0`; built assembly SHA-256 `3d87d277470fc3f419f5946724c33e528c102dea361e16610c7b12161d09c30c`. Planned Story 31.1 delta **+6..10** methods, all in the `Deployment` namespace; planned values are not actual evidence. | Matched **3/3** intended creation paths against declared baseline `327d1a9d7eaef063c656a6af9df4eea84f47ca30` using `git status --porcelain` for added working-tree files and `git diff --name-status 327d1a9d7eaef063c656a6af9df4eea84f47ca30` for modifications, reconciled in `_bmad-output/initiative-memories/evidence/tests/31-1-create-story-scope-evidence.md`. `sprint-status.yaml` changed from pre-create SHA-256 `be1272f1e43cef4ae01829056442678a8b62b0dbef70bc74a4fb8448fccb3e20` to the post-create value recorded in that evidence file. Jérôme Piquot owns the named pre-existing dirty exclusions, none of which is credited to this story: `_bmad-output/initiative-memories/archive-v6/build-records/27-3-production-adapter-and-deployment-profile.md`, `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/archive-v6/epics.md`, `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-c1-blocked-gate-split-and-c3-c4-ratification.md`, `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`, `tests/tooling/access_telemetry_lifecycle/test_adapter_profile.py`, and `tools/verify_access_telemetry_lifecycle.py`. |
| 2026-07-28 | correct-course | Ratified the AC2 deployed-profile qualifier under the approved Sprint Change Proposal 2026-07-28 (Story 31.1 deployed-profile ratification), Administrator-approved same day. Amended AC2's premise and limitation label in both `epics.md` and this story file to name the measured availability profile, added the voter-count/HA-mode accuracy clause, and aligned the `epics.md` Implementation-evidence clause. Recorded the confirming one-node measurement (`node1`, `control-plane,worker`, all three voters co-located) in the drift table, and carried the new clause into Task 3 and Task 5. Both accepted limitations, every checkpoint row and owner, the required-row set, and all statuses are unchanged. No implementation, manifest, documentation, dependency, or deployed-platform change occurred. | Actual phase delta **+0**, cumulative **+0**. Discovery was **not re-run**, and the create-story baseline of **2,190** `Hexalith.Memories.Server.Tests` xUnit **test methods** stands unchanged: this phase edited only Markdown planning and story artifacts, touching no test project, test source, or build input, so the assembly under `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` is byte-identical at SHA-256 `3d87d277470fc3f419f5946724c33e528c102dea361e16610c7b12161d09c30c`. Planned Story 31.1 delta remains **+6..10** methods and is not evidence. | Matched **5/5** cumulative story paths against declared baseline `327d1a9d7eaef063c656a6af9df4eea84f47ca30`, using `git status --porcelain` plus `git diff --name-status 327d1a9d7eaef063c656a6af9df4eea84f47ca30`. Two paths joined the cumulative set this phase: `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-story-31-1-deployed-profile-ac2-ratification.md` (new) and `_bmad-output/initiative-memories/archive-v6/epics.md` (**partial ownership** - Story 31.1 owns only its three hunks at the Story 31.1 acceptance criteria and Implementation-evidence clause; verified with `git diff -U0 _bmad-output/initiative-memories/archive-v6/epics.md`). Jérôme Piquot owns the rest of the `epics.md` diff (concurrent 2026-07-28 Epic 27 work) and the same named dirty exclusions as the create-story row; none is credited to this story. |
| 2026-07-28 | dev-story | Re-measured the deployed platform read-only, reconciled `deploy/openbao/values.yaml` to it, annotated `deploy/openbao/service-account-hardening.yaml` with the measured pod-level override, rewrote `docs/operations/openbao.md` against the measurement, executed the smoke test, added the `OpenBaoPlatformDocumentationTests` guard, and deliberately strengthened `ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal` to the reconciled contract with no assertion deleted. Three divergences beyond the creation drift table were found and recorded: deployed `authDelegator.enabled: true`, the untracked non-Helm ClusterRoleBinding `hexalith-keys-tokenreview`, and a cert-manager NetworkPolicy rule with no cert-manager `Certificate` or `Issuer` in the namespace. Checkpoints C1, C2, C3, and C6 are complete on executed evidence; C4 and C5 record their documentation artifact as complete with the reviewer signature deferred to C7; **C7 stays `pending` / `not complete`** under an accepted blocker because no named evaluator signed. The reconciled manifest was not applied: no `helm upgrade` ran and the running platform was not changed. | Actual phase delta **+9**, cumulative **+9** from the create baseline. Named unit **xUnit test method**; runner, discovery scope, filters, and configuration identical before and after, so the subtraction is between comparable discoveries. Exact command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` after `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` (0 warnings, 0 errors). Observed totals before -> after: `Hexalith.Memories.Server.Tests` **2,190 -> 2,199** (+9); `Deployment` namespace **48 -> 57** (+9); `OpenBaoPlatformDocumentationTests` **0 -> 9**, a named new scope, not a renamed one; `ProductionDeploymentArtifactsTests` **9 -> 9** (+0, assertions strengthened without adding a method); `DeploymentConfigurationContractTests` **7 -> 7** (+0); `OperationalRunbookSetTests` **9 -> 9** (+0). Set difference confirms nine methods added and none removed; every added name is listed in evidence section 5.2. Sorted method-set SHA-256 **bd27c3da547f6efacc2fc9ce9abd2360794c77e52e4a5fd7c6a4a5e73a28b4d0 -> 2f99c8cd0c4a4aceb0296e78eabae46aec947034cdd32b4583437a4640c2630b**; the pre-snapshot hash is byte-identical to the create baseline, so create baseline + cumulative story delta = observed total with **no external same-lane delta** to separate. Execution evidence in the distinct named unit **xUnit test case**, never subtracted from the method counts above: focused lane `OpenBaoPlatformDocumentationTests` **9 cases, 0 failed**; regression `ProductionDeploymentArtifactsTests` **9 cases, 0 failed**; `OperationalRunbookSetTests` plus `DeploymentConfigurationContractTests` **16 cases, 0 failed**; whole assembly **2,754 cases, 0 failed, 1 pre-existing skip**. Ten mutations against the real files each failed the intended assertion and were reverted, proving the guard is not vacuous; one of them exposed a false positive in the guard's long-run heuristic, which was tightened to require base64 density and re-proved against a real payload rather than relaxed. The built-assembly SHA-256 recorded at creation is superseded as evidence: two Release builds of unchanged sources produced different assembly hashes with a byte-identical method set, so it cannot support count agreement and only the method-set hash is used. | Matched **11/11** cumulative story paths against declared baseline `327d1a9d7eaef063c656a6af9df4eea84f47ca30`, using `git status --porcelain` for added working-tree files and `git diff --name-status 327d1a9d7eaef063c656a6af9df4eea84f47ca30` for modifications. `git diff --check` is clean. Six paths joined the cumulative set this phase: `deploy/openbao/values.yaml`, `deploy/openbao/service-account-hardening.yaml`, `docs/operations/openbao.md`, `tests/Hexalith.Memories.Server.Tests/Deployment/ProductionDeploymentArtifactsTests.cs`, and the two new files `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs` and `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md`. No path was renamed and none returned to its baseline content. Two paths carry **partial ownership**: `_bmad-output/initiative-memories/archive-v6/epics.md` (unchanged this phase) and `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, where Story 31.1 owns only the `epic-31` and `31-1-...` status rows and Jérôme Piquot owns the concurrent Epic 27 rows including `27-5-running-pg-onprem-1-capability-qualification`. Named exclusions, all Jérôme Piquot's pre-existing dirty worktree and none credited here: `_bmad-output/initiative-memories/archive-v6/build-records/27-3-production-adapter-and-deployment-profile.md`, `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-c1-blocked-gate-split-and-c3-c4-ratification.md`, `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`, `tests/tooling/access_telemetry_lifecycle/test_adapter_profile.py`, `tools/verify_access_telemetry_lifecycle.py`, and the user-owned gitlinks `references/Hexalith.Builds`, `references/Hexalith.EventStore`, `references/Hexalith.Tenants`. |
| 2026-07-28 | code-review | Adversarial code review over this story's declared File List paths, baseline `327d1a9d` to `HEAD` `1868c8f9`. Six layers ran, none failed; 38 findings triaged as 8 `decision-needed` (all resolved by the Administrator 2026-07-28), 29 `patch` (all applied), 1 `defer`, 2 dismissed. Every executable claim in the `dev-story` row was independently re-derived and reproduced exactly before any patch was written. Governance correction: checkpoints C4 and C5 were marked `complete` against the approved Sprint Change Proposal 2026-07-28, which requires them to stay `pending` / `not complete` (its success criterion 5); both are restored and the "AC2 satisfied" note is qualified to AC2's documentation half, since AC2's reviewer-evaluation premise was never discharged. C2 restated to the half its evidence supports. C7 closed by an approved time-bounded waiver (approver Administrator `jpiquot`, expires 2026-10-26), scoped to that row only; no evaluation was performed. Guard hardening: the manifest-to-document tie now asserts each row's deployed-value cell rather than the lookup key; the AC2 vocabulary ban reaches the availability and measured-profile sections; the AC3 negative guard gained the base64 `/` and `=` characters, the `hvb.`/`hvr.`/`b.`/`r.` token prefixes, and the third evidence artifact; the C7 assertion is read structurally and accepts a signed, open, or waived state instead of hard-requiring the unsigned one; and a new method binds the `Named divergences` and untracked-state tables, which were previously deletable with the suite green. Document corrections: the seal limitation's compensating controls no longer count two controls that sit inside its own blast radius; the deployed `bao status -tls-skip-verify` readiness probe, the securityContext, resources, log settings and secret file mode are documented; the stale release-`r2` manifest hashes and identity annotations are marked non-re-derivable; health checks cover all three voters; the dropped Dapr OpenBao reference link is restored and the component-type claim narrowed. Manifest changes: `deploy/openbao/smoke-test.yaml` now projects only `ca.crt`, so the server private key is no longer mounted into the status pod. No cluster change was made and no `helm` command was run. | Actual phase delta **+1**, cumulative **+10** from the create baseline. Named unit **xUnit test method**; runner, discovery scope, filters and configuration identical before and after, so the subtraction is between comparable discoveries. Exact command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` after `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` (0 warnings, 0 errors). Observed totals before -> after: `Hexalith.Memories.Server.Tests` **2,199 -> 2,200**; `Deployment` namespace **57 -> 58**; `OpenBaoPlatformDocumentationTests` **9 -> 10**, the added method being `NamedDivergencesAndUntrackedState_CarryOwnerAndReopenTriggerPerRow`; `ProductionDeploymentArtifactsTests` **9 -> 9** (+0 — its cert-manager assertion was re-expressed as document/manifest agreement, not added to); `DeploymentConfigurationContractTests` **7 -> 7** (+0); `OperationalRunbookSetTests` **9 -> 9** (+0). Set difference confirms exactly one method added and none removed. Sorted method-set SHA-256 **2f99c8cd0c4a4aceb0296e78eabae46aec947034cdd32b4583437a4640c2630b -> eab323be548a65055fe86d0a421909b238bdaa33975719b6c3fd50ee02b656ae**; the pre-review snapshot is byte-identical to the `dev-story` post-snapshot, so create baseline **2,190** plus cumulative story delta **+10** equals the observed **2,200** with **no external same-lane delta** to separate — the only other changed test source in the range, `CiTestInventoryTests.cs`, belongs to the separate `Hexalith.Memories.Cli.Tests` assembly. Execution evidence in the distinct named unit **xUnit test case**, never subtracted from the method counts above: the two Deployment classes together **19 cases, 0 failed**; whole assembly **2,754 -> 2,755 cases, 0 failed, 1 pre-existing skip**. Two of the review's own patches failed on first run — the context-based digest recognizer rejected a labelled baseline commit id, and a Pod-Security binding asserted a lower-case literal against a cell reading `Restricted profile` — and both were corrected rather than relaxed. Supersession recorded here rather than by rewriting history: the `correct-course` row supports its `+0` with the built-assembly SHA-256 that the `dev-story` row retires as unable to establish count agreement; that `+0` is instead proven by the byte-identical pre-dev-story sorted method-set hash `bd27c3da547f6efacc2fc9ce9abd2360794c77e52e4a5fd7c6a4a5e73a28b4d0`. | Matched **12/12** cumulative story paths against declared baseline `327d1a9d7eaef063c656a6af9df4eea84f47ca30`, using `git diff --name-status 327d1a9d7eaef063c656a6af9df4eea84f47ca30` over the committed range plus the review worktree. One path joined the cumulative set this phase: `deploy/openbao/smoke-test.yaml`, which `dev-story` measured exact as deployed and left unchanged and which code review edited to project only `ca.crt`. No path was renamed and none returned to its baseline content. Twelve owned paths plus the nine named exclusions account for all **21** paths in the range, so no path is claimed by neither. Two paths carry **partial ownership** unchanged: `_bmad-output/initiative-memories/archive-v6/epics.md` (Story 31.1 owns its own Status, Owned-paths and acceptance hunks only) and `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` (the `epic-31` and `31-1-...` rows only). Named exclusions, all Jérôme Piquot's concurrent Epic 27 work and none credited here: `_bmad-output/initiative-memories/archive-v6/build-records/27-3-production-adapter-and-deployment-profile.md`, `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-c1-blocked-gate-split-and-c3-c4-ratification.md`, `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`, `tests/tooling/access_telemetry_lifecycle/test_adapter_profile.py`, `tools/verify_access_telemetry_lifecycle.py`, and the user-owned gitlinks `references/Hexalith.Builds`, `references/Hexalith.EventStore`, `references/Hexalith.Tenants`. Exclusion provenance recorded per review finding: the gitlinks are named only from the `dev-story` row onward, while the `create-story` and `correct-course` rows named seven exclusions without them; the pre-create dirty worktree no longer exists, so whether they were already drifted or drifted mid-story cannot be re-derived, and both earlier rows are deliberately left unrewritten. `git diff --check` clean; `.md` and `.cs` CRLF and the three `deploy/openbao` YAML manifests LF, per `.gitattributes`. |
| 2026-07-28 | dev-story | Post-review continuation. Every task checkbox and all 38 review findings were already `[x]` when this phase began, so it added no implementation. It performed one substantive act: it discharged the only outstanding executable obligation this story owned, re-executing the smoke test under the CA-only `items: [ca.crt]` manifest that code review introduced. The projection was verified against the Job and Pod objects the API server admitted rather than against the file that declares it, and `bao status` still verified the endpoint with `BAO_CACERT` resolving to a mount holding `ca.crt` alone — so removing the server private key `tls.key` from the throwaway status pod is proven non-regressive rather than assumed to be. Checkpoint C3 moves from "complete for the executed run; re-run outstanding" to complete under the current manifest. Every other open item is deliberately unmoved and still open with its owner and reopen trigger: the `helm diff` reproduction gate, the `cert-manager` ingress narrowing, the `system:auth-delegator` grant, the off-cluster snapshot copy, and the C7 waiver expiry. C4, C5 and C7 stand exactly as the approved Sprint Change Proposal 2026-07-28 and the C7 waiver leave them; no evaluation was performed and none is claimed. No `helm` command was run, `helm` remains absent from this environment, and the running platform was not changed — the self-reaping smoke-test Job is the only object this phase created. | Actual phase delta **+0**, cumulative **+10** from the create baseline. Named unit **xUnit test method**; runner, discovery scope, filters and configuration identical before and after, so the subtraction is between comparable discoveries. Exact command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` after `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` (0 warnings, 0 errors, 21.64s). Observed totals before -> after: `Hexalith.Memories.Server.Tests` **2,200 -> 2,200**; `Deployment` namespace **58 -> 58**; `OpenBaoPlatformDocumentationTests` **10 -> 10**; `ProductionDeploymentArtifactsTests` **9 -> 9**; `DeploymentConfigurationContractTests` **7 -> 7**; `OperationalRunbookSetTests` **9 -> 9**. The `+0` is the expected and correct result: this phase added executed evidence and documentation, not tests, and no behaviour was strengthened that would warrant a new assertion. Sorted method-set SHA-256 **eab323be548a65055fe86d0a421909b238bdaa33975719b6c3fd50ee02b656ae -> eab323be548a65055fe86d0a421909b238bdaa33975719b6c3fd50ee02b656ae**, byte-identical in both directions and identical to the value the `code-review` row records as its post-patch hash — so create baseline **2,190** plus cumulative story delta **+10** equals the observed **2,200** with **no external same-lane delta** to separate. The code-review row's discovery evidence was therefore independently re-derived and reproduced exactly, not inherited. Execution evidence in the distinct named unit **xUnit test case**, never subtracted from the method counts above, each lane cited by its own selector per the code-review finding that four checkpoint rows shared one command: `OpenBaoPlatformDocumentationTests` **10 cases, 0 failed**; `ProductionDeploymentArtifactsTests` **9 cases, 0 failed**; `OperationalRunbookSetTests` plus `DeploymentConfigurationContractTests` **16 cases, 0 failed**; whole assembly **2,755 cases, 0 failed, 1 skipped**. The single skip is the pre-existing `SubmoduleGuardTests.CheckSubmodulesTarget_FailsBuildWhenSubmoduleGitMarkerIsMissing`, disabled by default because it mutates the shared worktree; it is not a Story 31.1 test and predates this story's baseline. Recorded in evidence section 7. | Matched **12/12** cumulative story paths against declared baseline `327d1a9d7eaef063c656a6af9df4eea84f47ca30`, using `git diff --name-status 327d1a9d7eaef063c656a6af9df4eea84f47ca30` for tracked paths and `git status --porcelain` for untracked ones. **No path joined the owned set this phase**; the **four** paths this phase edited — `_bmad-output/initiative-memories/archive-v6/build-records/31-1-openbao-platform-hardening-and-documentation.md`, `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md`, `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml` (`in-progress` → `review`) and `_bmad-output/initiative-memories/archive-v6/epics.md` (Status line) — were already owned. **Corrected by second-pass code review 2026-07-28:** this row originally said two, omitting the two status-synchronization edits the phase itself performed. No path was renamed and none returned to its baseline content. `git diff --check` is clean. The range is now **22** paths, one more than the 21 the `code-review` row reconciled: `_bmad-output/initiative-memories/archive-v6/build-records/31-2-runtime-dapr-secret-store-migration.md` joined as an untracked file and is a **named exclusion**, not an owned path — it is Story 31.2's `create-story` output and is credited to that story. So 12 owned plus **10** named exclusions account for all 22 paths and none is claimed by neither. Two paths carry **partial ownership** unchanged: `_bmad-output/initiative-memories/archive-v6/epics.md` (Story 31.1 owns its own Status, Owned-paths and acceptance hunks only) and `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, where Story 31.1 owns only the `epic-31` and `31-1-...` rows — the `31-2-runtime-dapr-secret-store-migration: ready-for-dev` transition in that same file belongs to Story 31.2's `create-story` and the Epic 27 rows and execution-order block belong to Jérôme Piquot, verified with `git diff -U0 327d1a9d… -- _bmad-output/initiative-memories/archive-v6/sprint-status.yaml`. Named exclusions, none credited here: `_bmad-output/initiative-memories/archive-v6/build-records/27-3-production-adapter-and-deployment-profile.md`, `_bmad-output/initiative-memories/archive-v6/build-records/31-2-runtime-dapr-secret-store-migration.md`, `_bmad-output/initiative-memories/deferred-work.md`, `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-c1-blocked-gate-split-and-c3-c4-ratification.md`, `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`, `tests/tooling/access_telemetry_lifecycle/test_adapter_profile.py`, `tools/verify_access_telemetry_lifecycle.py`, and the user-owned gitlinks `references/Hexalith.Builds`, `references/Hexalith.EventStore`, `references/Hexalith.Tenants`. |
| 2026-07-28 | code-review | Second adversarial code review over this story's declared File List paths, baseline `327d1a9d` to `HEAD` `115d30b5` plus the working tree (3,096-line diff, reviewed whole, not chunked). Six layers ran, none failed or returned empty; 47 findings triaged as 8 `decision-needed` (all resolved by the Administrator 2026-07-28, all becoming `patch`), 35 `patch`, 0 `defer`, 4 dismissed. Every executable claim in the preceding `dev-story` row was independently re-derived and reproduced exactly before any finding was written, and AC3 was independently re-verified outside the test assembly: all 81 long runs across every story record resolve to published digests, method-set hashes, sprint-status SHAs or the baseline commit. **Guard hardening — the numbers were honest, the guard protecting them was not.** Seven mutations that passed green before this review now fail, each applied to the real file, run, reverted, and confirmed byte-identical: deleting the `authDelegator` divergence row; deleting the off-cluster-snapshot row; setting every waiver expiry to `2020-01-01`; falsifying the platform-owner deployed-value cell; flipping `whenDeleted: Retain` to `Delete`; writing `tls_disable = true`; and pasting a 44-character base64 payload into the `secretstores.hashicorp.vault` paragraph, which the marker list had excused because `hash` matched inside `hashicorp`. The AC3 markers are now whole-word anchored and carry an in-suite positive control, the AC3 scan covers the four `deploy/openbao` manifests (`values.yaml`'s `current_key` accepts an inline key), the legacy-token class gained `_-`, a UUID-credential pattern was added with a labelled-identifier exemption for `cluster_id`, the AC2 vocabulary ban is document-wide, the C3 assertions read the current-manifest re-run structurally, and `ProductionDeploymentArtifactsTests` lost a dead negative (`enabled: true\n  publishNotReadyAddresses` could never match) and gained Raft-retention, secret-mode and `retry_join` TLS assertions. **Record corrections:** the document now records the smoke-test run produced under the shipped manifest rather than the superseded one; the chart digest is marked not-measured; the absent production-deployment renderer is named as out-of-repo state with no owner; the readiness-probe "cannot override" claim is corrected; two rows Task 3 required preserving are restored; and two divergence rows were added (live re-measurement obligation, reviewer non-independence). **Governance:** C2 restated to one claim and one completion state after the manifest-reproduces-release outcome was carved out to Platform Operations; C5 cites a command that actually asserts its content; the Slice Proof is amended to the slice actually delivered; the missing `Historical Context Classification` origin rows for Story 18.2 (`7a92ce4b`) and `spec-contract-doc-drift-guard-hardening` (`8bb0708a`) are added; and an `Epic AC Verification` adoption section is appended under the newly approved policy. Outside this story's original File List, under explicit Administrator authorization: `DW 27.3-CR17` is reassigned to Story 31.2 in `deferred-work.md` itself, Story 27.3's record carries a dated correction for two claims this story measured false, `story-phase-ledger.md` admits `correct-course` to the canonical phase set with its resolver fixture extended, and `epics.md` syncs Story 31.2's status and ratifies the activation-gate reading. No cluster change was made and no `helm` command was run. | Actual phase delta **+3**, cumulative **+13** from the create baseline. Named unit **xUnit test method**; runner, discovery scope, filters and configuration identical before and after, so the subtraction is between comparable discoveries. Exact command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` after `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` (0 warnings, 0 errors). Observed totals before -> after: `Hexalith.Memories.Server.Tests` **2,200 -> 2,203**; `Deployment` namespace **58 -> 61**; `OpenBaoPlatformDocumentationTests` **10 -> 13**, the three added methods being `DeployedProfileTable_PinsEveryMeasuredRowByKey`, `OperationalSections_StayBoundToTheirRecordedRemediations` and `SecretShapeGuard_ExcusesALabelledDigestAndReportsAnUnlabelledPaste`; `ProductionDeploymentArtifactsTests` **9 -> 9** (+0 — a dead negative was replaced and assertions added, no method); `DeploymentConfigurationContractTests` **7 -> 7**; `OperationalRunbookSetTests` **9 -> 9**. Set difference confirms exactly three methods added and none removed. Sorted method-set SHA-256 **eab323be548a65055fe86d0a421909b238bdaa33975719b6c3fd50ee02b656ae -> aacac6f53f49f2a7450345646e76fc7ffde2e896d716f8785ab08457f347f22a**; the pre-review snapshot is byte-identical to the value the preceding `dev-story` row records, so create baseline **2,190** plus cumulative **+13** equals the observed **2,203** with **no external same-lane delta** to separate — the other changed test sources in the range (`CiTestInventoryTests.cs`, and the Python files under `tests/tooling/`) are not in this assembly's discovery lane. Execution evidence in the distinct named unit **xUnit test case**, never subtracted from the method counts above, each lane by its own selector: `OpenBaoPlatformDocumentationTests` **13 cases, 0 failed**; `ProductionDeploymentArtifactsTests` **9 cases, 0 failed**; `OperationalRunbookSetTests` plus `DeploymentConfigurationContractTests` **16 cases, 0 failed**; whole assembly **2,755 -> 2,758 cases, 0 failed, 1 pre-existing skip** (`SubmoduleGuardTests.CheckSubmodulesTarget_FailsBuildWhenSubmoduleGitMarkerIsMissing`, disabled by default, predates this story). The BMAD resolver fixture `tests/tooling/bmad_customization/bmad_customization_test.py` runs **16 tests, OK** via `python3 -m unittest` after clearing `__pycache__`. Seven mutations proved the hardened guard bites and all seven files reverted byte-identical (`cmp -s`), with the post-revert run at 0 failed. | Matched **17/17** cumulative story paths against declared baseline `327d1a9d7eaef063c656a6af9df4eea84f47ca30`, using `git diff --name-status 327d1a9d…` for tracked paths and `git status --porcelain` for untracked ones. `git diff --check` is clean; `.md` and `.cs` materialize CRLF and the three `deploy/openbao` YAML manifests LF, per `.gitattributes` (`git ls-files --eol`). Five paths joined the owned set this phase, all under explicit Administrator authorization recorded in the review resolutions: `_bmad-output/initiative-memories/sprint-change-proposal-2026-07-28-story-31-1-scope-ratifications.md` (new), `_bmad-output/initiative-memories/deferred-work.md` (the `DW 27.3-CR17` reassignment the first review could only record inside this story), `_bmad-output/initiative-memories/archive-v6/build-records/27-3-production-adapter-and-deployment-profile.md` (dated correction note), `_bmad/custom/story-phase-ledger.md` (admits `correct-course`), and `tests/tooling/bmad_customization/bmad_customization_test.py` (its fixture). No path was renamed and none returned to its baseline content. Two paths carry **partial ownership** unchanged: `_bmad-output/initiative-memories/archive-v6/epics.md` and `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`. The range is now **43** paths. **Named exclusions (16), all owned by the Administrator's concurrent BMAD process-policy session running in this worktree during this review, none credited here:** `_bmad/custom/epic-ac-verification.md`, `_bmad/custom/story-scope-guard.md`, `_bmad/custom/bmad-{code-review,create-story,dev-story,correct-course,create-epics-and-stories,spec,sprint-planning}.toml`, `_bmad-output/process-notes/story-creation-lessons.md`, `tools/check-story-slice-scope.py`, `tests/tooling/story_slice_scope/`, `tests/tooling/bmad_customization/historical_slice_guard_test.py`, `.github/workflows/ci.yml`, and four `sprint-change-proposal-2026-07-28-*` files (epic-ac-code-verification, story-closeout-evidence-gate, story-slice-guard-route-and-binding-coverage, executable-pre-review-story-gate); plus the pre-existing Jérôme Piquot exclusions `_bmad-output/initiative-memories/archive-v6/build-records/31-2-runtime-dapr-secret-store-migration.md`, `sprint-change-proposal-2026-07-28-c1-blocked-gate-split-and-c3-c4-ratification.md`, `tests/Hexalith.Memories.Cli.Tests/Ci/CiTestInventoryTests.cs`, `tests/tooling/access_telemetry_lifecycle/test_adapter_profile.py`, `tools/verify_access_telemetry_lifecycle.py`, and the user-owned gitlinks `references/Hexalith.Builds`, `references/Hexalith.EventStore`, `references/Hexalith.Tenants`. That set is **still growing as the concurrent session writes**, which is why it is named by owner and session rather than frozen as a list; every path in the current 43 is claimed by exactly one side and none by neither. |
| 2026-08-01 | correct-course | Applied the approved Sprint Change Proposal 2026-08-01 (Story 31.1 checkpoint split and Epic 31 activation gate). **One structural change:** checkpoints `C4` and `C5` each carried two gates — a documentation obligation and an independent security countersignature — under one shared review and completion state, against `epics.md:554` ("one row per gate is required, because a shared review state and completion date cannot record partial completion"). They are split into `C4a`/`C4b` and `C5a`/`C5b`, the same cure this story's second-pass code review applied to C2's `helm diff` gate but did not extend to C4/C5. The documentation halves (`C4a`, `C5a`) move to `verified` / `complete` on evidence that was already executed before the split; the countersignature halves (`C4b`, `C5b`) stay `pending` / `not complete` with owner recorded **unassigned** — the `murat-tea-for-jpiquot` persona is non-independent per evidence section 4 — and the 2026-10-26 reopen trigger intact. `C7` is untouched: its waiver is neither extended nor re-scoped, and its title gains only the "(platform-wide)" qualifier to distinguish it from the two new per-limitation rows. **This story remains `in-progress` and does not reach `done`**; no acceptance criterion, accepted limitation, or security gate is closed, weakened, or claimed evaluated. Supersedes, in part only, success criterion 5 of the approved `sprint-change-proposal-2026-07-28-story-31-1-deployed-profile-ac2-ratification.md`, as recorded in the split note under the checkpoint table and in §4.6 of the new proposal. No source file, manifest, Dapr component, cluster object, pipeline, or dependency changed; no `helm` or mutating `kubectl` command was run. | Actual phase delta **+0**, cumulative **+13** from the create baseline — unchanged, because this phase added no test. Named unit **xUnit test method**; runner, discovery scope, filters and configuration identical to the preceding `code-review` row, so the comparison is between comparable discoveries. Exact command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` after `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` (0 warnings, 0 errors, 18.94s). Observed totals before -> after: `Hexalith.Memories.Server.Tests` **2,203 -> 2,203**; `Deployment` namespace **61 -> 61**; `OpenBaoPlatformDocumentationTests` **13 -> 13**; `ProductionDeploymentArtifactsTests` **9 -> 9**; `RuntimeSecretStoreMigrationTests` **0 -> 0** (Story 31.2's class, still absent). Sorted method-set SHA-256 **aacac6f53f49f2a7450345646e76fc7ffde2e896d716f8785ab08457f347f22a -> aacac6f53f49f2a7450345646e76fc7ffde2e896d716f8785ab08457f347f22a**, byte-identical in both directions and identical to the value the preceding `code-review` row records as its post-patch hash — so create baseline **2,190** plus cumulative **+13** equals the observed **2,203** with **no external same-lane delta** to separate, and the code-review row's discovery evidence is independently re-derived and reproduced exactly rather than inherited. Execution evidence in the distinct named unit **xUnit test case**, never subtracted from the method counts above: the `C4a`/`C5a` selectors were re-executed to justify moving those two rows to `complete` — `DiffEngine_Disabled=true dotnet exec … -method OpenBaoPlatformDocumentationTests.AcceptedLimitations_HaveExactHeaderTwoKeyedRowsAndNoEmptyCell -method OpenBaoPlatformDocumentationTests.AcceptedLimitations_AreNeverDescribedWithStrengthVocabulary -method OpenBaoPlatformDocumentationTests.DeployedProfileTable_PinsEveryMeasuredRowByKey -parallel none -noLogo` reported **Total: 3, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0**. No mutation was performed this phase and none is claimed; the guard hardening that proves these three selectors bite was done and recorded by the second code review. | Matched **18/18** cumulative story paths against declared baseline `327d1a9d7eaef063c656a6af9df4eea84f47ca30`, using `git diff --name-status 327d1a9d…` for tracked paths and `git status --porcelain` for untracked ones. **One path joined the owned set this phase:** `_bmad-output/initiative-memories/sprint-change-proposal-2026-08-01-story-31-1-checkpoint-split-and-epic-31-activation-gate.md` (untracked, new), jointly owned with Story 31.2 and credited in both File Lists. The **two** paths this phase edited that were already owned are this story file and `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`, whose `epic-31` comment block and `last_updated` field were updated; **no `development_status` value changed**, so `31-1-…` remains `in-progress` and `31-2-…` remains `ready-for-dev`. `_bmad-output/initiative-memories/archive-v6/epics.md` stays **partially owned** and unchanged by this story's hunks — the two `epics.md` edits in this correction are Story 31.2's activation-gate and Owned-paths hunks and are credited to that story. No path was renamed and none returned to its baseline content. `git diff --check` is clean; `.md` materializes CRLF and `sprint-status.yaml` LF per `.gitattributes`, verified with `grep -c $'\r$'`. **Named exclusions, none credited here:** the Epic 27 / Story 27.3 working-tree set owned by Jérôme Piquot's concurrent session (`27-3-production-adapter-and-deployment-profile.md`, `deferred-work.md`, `architecture.md`, `sprint-change-proposal-2026-07-30.md`, `sprint-change-proposal-2026-07-31.md`, `sprint-change-proposal-2026-08-01.md`, `process-notes/story-creation-lessons.md`, the five `src/Hexalith.Memories.AccessTelemetry/Lifecycle/*` and six `tests/Hexalith.Memories.AccessTelemetry.Tests/Lifecycle/*` sources, `tests/Hexalith.Memories.IntegrationTests/Telemetry/AccessTelemetryLifecycleIntegrationCheckpointTests.cs`, `tests/tooling/production_deployment_evidence/production_deployment_evidence_test.py`, and the three `tools/*production-deployment*.ps1` scripts), plus the user-owned gitlink `references/Hexalith.Builds`. That set was already dirty when this phase began and is untouched by it. |
| 2026-09-06 | dev-story | Bounded live re-measure against `jpiquot@local` at 2026-09-06T21:55:01Z. Nodes, replica count, HA mode, `hexalith-keys` NetworkPolicy, and automount match the 2026-07-28 table (`unchanged`), so `docs/operations/openbao.md` measured literals, `deploy/openbao/values.yaml`, and `Measured*` were left in place. Reworded the `has not been re-applied` named-divergence row and evidence §6.4: the reproduce-release gap stays open, owned by Platform Operations, reopen is an empty `helm diff`, and it is no longer a Story 31.1 `done` gate. The §6.4 helm obligation is not discharged. Recorded additional namespace objects in evidence §8.8 without promoting them. **C4b, C5b, and C7 are unchanged**; no evaluation is claimed. `sprint-status.yaml` key `31-1-openbao-platform-hardening-and-documentation` stays `in-progress`. No `helm` command, no live NetworkPolicy or auth-delegator write, no Secret `.data` read, no smoke-test re-apply. | Actual phase delta **+0**, cumulative **+13** from the create baseline — unchanged, because this phase added no test. Named unit **xUnit test method**. Focused execution in the distinct named unit **xUnit test case**: `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` (0 warnings, 0 errors); `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo` reported **Total: 13, Errors: 0, Failed: 0, Skipped: 0**; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal -parallel none -noLogo` reported **Total: 1, Errors: 0, Failed: 0, Skipped: 0**. Assertions added in existing methods, method count unchanged. | **No path joined the owned set this phase except** `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation.md` (dispatch spec). Edited already-owned paths: this story file, `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md`, `docs/operations/openbao.md`, and `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs`. `sprint-status.yaml` was not edited. `deploy/openbao/values.yaml` was not edited. Story 31.2-owned and Epic 29-owned paths were not edited. |
| 2026-09-08 | dev-story | Review-patch close-out of the five 2026-09-07 patches. Qualified ClusterIP/"no ingress" to the four `hexalith-keys*` Services in Health, the `server.service.type: ClusterIP` bind cell, the seal compensating-control cell, and the deployed-profile Services row; added untracked-state rows for `deployment-seal-transit`, `deployment-seal-external`, and `deployment-seal-runner-token` with owner Platform Operations (`jpiquot`) and reopen triggers; restated C2 review state so helm empty-diff is not a Story 31.1 `done` gate; appended a dated correction to the 2026-09-06 completion notes; marked evidence §8.2 ClusterIP/PVC unprobed and pointed §8.8 at those untracked-state rows. **C4b, C5b, and C7 are unchanged**; no evaluation is claimed. `sprint-status.yaml` key `31-1-openbao-platform-hardening-and-documentation` stays `in-progress`. No `helm` command, no extra kubectl, no live NetworkPolicy or auth-delegator write, no Secret `.data` read. | Actual phase delta **+0**, named unit **xUnit test method**. Exact discovery command `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -list methods -noLogo` after `DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Release --disable-build-servers -m:1 /nr:false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` (0 warnings, 0 errors). Observed totals: `Hexalith.Memories.Server.Tests` **2,330**; `Deployment` namespace **78**; `OpenBaoPlatformDocumentationTests` **13 -> 13** (+0); `ProductionDeploymentArtifactsTests` **10** (this phase did not edit that class). Sorted method-set SHA-256 `70816c753b796316a99416f209dd720a2e18146010c55219877336bd66f7ea7e`. Assembly-wide totals are not subtracted from the 2026-09-06 row: later stories added methods in this lane, so the comparable fact is `OpenBaoPlatformDocumentationTests` unchanged at 13. Execution evidence in the distinct named unit **xUnit test case**: `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -parallel none -noLogo` reported **Total: 13, Errors: 0, Failed: 0, Skipped: 0**; `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Release/net10.0/Hexalith.Memories.Server.Tests.dll -method Hexalith.Memories.Server.Tests.Deployment.ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal -parallel none -noLogo` reported **Total: 1, Errors: 0, Failed: 0, Skipped: 0**. | Matched **5/5** this-phase paths using `git status --porcelain` and `git diff --name-status 9bdaa30fbfa6d002d8753aa7eb63d1fc507937ac`. Edited already-owned paths: this story file, `_bmad-output/initiative-memories/evidence/tests/31-1-openbao-platform-evidence.md`, `docs/operations/openbao.md`, and `tests/Hexalith.Memories.Server.Tests/Deployment/OpenBaoPlatformDocumentationTests.cs`. Dispatch spec `_bmad-output/initiative-memories/archive-v6/build-records/spec-31-1-openbao-platform-hardening-and-documentation-2.md` joined the File List this phase (execution checkboxes completed; story status not advanced). No path was renamed. `sprint-status.yaml` was not edited. `deploy/openbao/values.yaml` was not edited. Story 31.2-owned and Epic 29-owned paths were not edited. Named exclusions, none credited here: `_bmad-output/initiative-memories/.memlog.md`, `_bmad-output/initiative-memories/addendum.md`, and `_bmad-output/initiative-memories/prd-memories/prd-memories.md`. Concurrent Administrator-session CI, Dapr, PRD, and FrontComposer edits in the worktree are also named exclusions and are not credited here. |
| 2026-11-16 | dev-story | Refreshed the measured profile using projected live reads and a successful CA-only smoke Job (completion 15:46:10Z). Separated historical 2.6.0, current measured 2.6.2/chart label 0.29.5/ten release metadata revisions, and approved 2.6.4/chart 0.29.6 inputs. Named additive ingress sources, current probe/configuration drift and namespace identity divergence with Platform Operations owners/triggers; retained exactly two accepted limitations. Reconciled C4b/C5b/C7 to pending / not complete with no completion date, independent reviewer unassigned and Administrator accountable for scheduling; historical waiver expired 2026-10-26. Corrected only Story 31.1's epic summary and expired sprint commentary. Story remains in-progress; Helm reproduction and Story 31.2 activation criteria unchanged. | Actual phase delta **+3 xUnit test methods**, cumulative story-added methods **+16** (previous +13 plus this phase +3). Comparable net11.0 Debug/source runner discovery **2454→2457** assembly, **101→104** Deployment, **13→16** documentation guards, **14→14** regression class; exactly three added, none removed. Discovery hashes and exact commands in evidence §9.5. Build 0 warnings/errors; **16 documentation cases** and **1 pinned regression case** passed. Six disposable stale-version/smoke/waiver mutations refused (exit 1), byte-restored copy passed **16/16**. Prior net10.0 totals are historical, not the current comparator. | Matched **8/8** this-phase owned paths against `c64e292a46858058f6764095c8e01c2faa0ff3e0`: six implementation edits, the workflow-generated epic context, and dispatch spec -3. File List above names them; the context was generated during planning by this invocation, not supplied as a user edit. No runtime inventory, manifest, dependency, status value or activation criterion changed. `git diff --check` clean; CRLF Markdown/C# and LF YAML. |
| 2026-11-16 | code-review | Fixed observation-provenance overclaims, missing owned-gap/security/C3 bindings, and unsigned-only state guards. Fixed synthetic fixtures so legitimate signed real-source records do not break control construction. Three review layers completed; all findings and the parent audit finding fixed, none deferred. No new live Job or deployment. | Review delta **+2 xUnit test methods**, invocation delta **+5**, cumulative story-added **+18**. Final comparable Debug/source net11.0 discovery **2459** assembly / **106** Deployment / **18** documentation / **14** regression; final method-set SHA-256 `e175336aca2454078b69937277419e5fea368888e52fb09929b5bd1a04e7e617`. Parent build 0 warnings/errors; **18 documentation cases + 1 regression case passed**, no skips/failures. Exact commands and evidence in §9.6. | Matched **8/8** owned paths against dispatch baseline `c64e292a46858058f6764095c8e01c2faa0ff3e0`; no additional path joined during review. Four manifests and all development-status values unchanged; CRLF/LF and whitespace checks pass. Dispatch spec completes this bounded refresh while the parent story remains in-progress under its approved independent-review gates. |
| 2026-11-16 | dev-story | Bounded local EVAL-03/EVAL-04 guard remediation from `spec-31-1-openbao-security-guard-remediation.md`. The real published-record detector now throws trusted path/category/count-only diagnostics; full exception controls cover PEM, all token prefixes, init labels, UUID, hex/base64, surrounding text and labelled metadata exceptions. Review validation separates appointment, each completed checkpoint's signer/date/current-profile/scope/independence/verified provenance and parent completion. Fixed controls accept an appointment, each separately signed gate and three different authorities/dates, while refusing invalid provenance, dates, scope, stale summaries, pending completion dates, owner/persona account/email identities and early parent closure. Legacy whole-review signed format remains supported with explicit `Evaluator provenance`. The governance handoff gains an appended dated note; historical findings, signed report bytes and the separate closeout draft are retained. All authoritative checkpoint rows remain byte-equivalent after line-ending normalization; C4b/C5b/C7 remain pending without completion dates, independent reviewer unassigned, Administrator accountable and waiver expired. Story/epic/sprint remain in-progress; independent sign-off and all other platform findings remain open. No runtime, tenant routing or Story 31.2 activation surface changed; tenant-isolation evidence is not applicable. | Named unit **xUnit test method** in the focused documentation class: comparable net11.0 Debug/source discovery **18 → 27 (+9)**, none removed; cumulative story-added guard methods **27**. Distinct executed-case unit **18 → 74 (+56)**; final **74 cases, 0 errors/failures/skips**, plus pinned deployment regression **1 case, 0 errors/failures/skips**. Focused sorted method-set SHA-256 `5c78500c285a108d669f1e7aa2f3885b3d8869ea366f31c77d62f216c4b67916` → `9fdedc364fc7bdbab2a3b21ca190c69b2c82a70aba06406e2f0be037c8765896`. Exact jobs: `run-with-temp bash artifacts/story-31-1/guard-remediation-2026-11-16/verify.sh before` and the same command with `final`. Each runs `dotnet build tests/Hexalith.Memories.Server.Tests/Hexalith.Memories.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/build" --disable-build-servers -m:1 /nr:false -p:MinVerVersionOverride=1.0.0` with audit enabled (both **0 warnings/errors**), copies the current solution marker/records/manifests under TMPDIR, and invokes the built assembly with `-class Hexalith.Memories.Server.Tests.Deployment.OpenBaoPlatformDocumentationTests -list methods -noLogo`, then the same class with `-parallel none -noLogo` and `-method Hexalith.Memories.Server.Tests.Deployment.ProductionDeploymentArtifactsTests.OpenBaoDeploymentProfile_IsPinnedTlsOnlyPersistentAndInternal -parallel none -noLogo`. Final build used settled source hashes and took 1m51.97s. An intermediate implementation passed 66 documentation cases before additional controls were added; it is not the final comparator. | Matched **6/6** bounded implementation paths against remediation baseline `d2a39a84ccf2bcc1f89c428b50591c3c462aaedf`: main test, two focused partial files, governance handoff, this story, remediation spec. Cumulative File List **31 paths** (22 prior plus 9 new/reconciled paths), with earlier reports and closeout history explicitly distinguished from current remediation credit. Pre-existing epic-context and closeout-draft edits preserved as supplied. `git diff --check` clean; all six owned C#/Markdown files CRLF. `run-with-temp python3 artifacts/story-31-1/guard-remediation-2026-11-16/verify-integrity.py` passed: source hashes match the final build inputs; all checkpoint rows and parent status match the pre-change snapshot; measured records, epic/sprint/runbook and both attested-report bytes remain unchanged; all four prior report files match checkout-filtered baseline bytes. The first integrity-harness attempt compared raw LF Git blobs to CRLF worktree bytes and failed; applying repository checkout filters corrected the comparator without changing any report. Retained logs, source hashes, discovery sets and integrity results are under ignored `artifacts/story-31-1/guard-remediation-2026-11-16/`. |
| 2026-11-16 | code-review | Corrected the demonstrated guard gaps from bounded-remediation review: preserve underscore identities when removing review-state Markdown wrappers; bind affirmative signature scope and C7's both-limitations/amended-AC2 scope; reject explicit coverage denials, unresolved provenance and contradictory/unresolved independence; reject numeric completion dates after pending completion labels; require unconditional canonical completion, verified review and substantive evidence for every mandatory parent prerequisite; retain expired-waiver obligations and profile-change reassessment; require one Story 31.1 sprint declaration; reject conflicting current checkpoint statements in every checked summary. Extracted the existing C7-state block into a pure routine shared by the real evidence fact and a C7-only signed/missing-signature control. Fixed synthetic controls retain genuine completed references, explicit non-owner independence, canonical complete/verified explanations and all earlier valid states. All real checkpoints, parent status, expired waiver, measurements, signed reports and Story 31.2 criteria remain unchanged. | **Focused verification only**, as requested: `run-with-temp python3 artifacts/story-31-1/guard-remediation-2026-11-16/review-corrections/verify-review.py`. Debug/source build with audit enabled and disposable TMPDIR artifacts passed **0 warnings/errors**, 1m16.97s. Executed **76 xUnit cases across 20 selected methods**, **0 errors/failures/skips/not-run**, covering `CurrentSecurityRecords_*`, `CurrentSecurityCheckpoints_AgreeWithUnsignedEvidenceAndReviewerDivergence`, `PlatformEvidence_RecordsExecutedSmokeTestAndReviewerState`, and `C7EvidenceGuard_AcceptsSeparateSignatureAndRejectsMissingCheckpointEvaluation`. Ten new methods supply 32 declared controls. These selected-case counts are a different scope from the previous 74-case class run; that executed history remains untouched, and no full-class or deployment-regression rerun is claimed in this review phase. The parent performs full verification separately. `source-sha256.json` confirms settled source bytes remained unchanged during build/execution; `build-command.json`, `test-command.json`, `selected-methods.txt` and logs retain exact details. | Same **6/6** bounded implementation paths; no new path joined the 31-path cumulative File List. Governance handoff, this phase row and remediation spec receive append-only correction evidence. Original 74-case logs and prior narrative remain preserved. Checkpoint rows, parent status and preserved input/report bytes checked against the pre-remediation snapshot; all six owned C#/Markdown files remain CRLF and `git diff --check` is clean. No runtime or tenant-routing surface changed. |
| 2026-11-16 | code-review | Addressed all 16 triaged guard-review findings in ten shared-root groups; none deferred. Preserved underscore reviewer identities; bound affirmative signature scope including C7's both-limitations/amended-AC2 scope; rejected explicitly unresolved or contradictory evidence, numeric pending completion dates, conditional or unverified prerequisites, obsolete reopen triggers, duplicate sprint keys and conflicting current summaries. Extracted the actual C7 evidence routine and covered separately signed C7 plus missing-signature refusal. | Parent full Debug/source verification with audit enabled: **0 warnings/errors**, **106 documentation cases + 1 pinned deployment regression case passed**, zero errors/failures/skips/not-run. Focused discovery **18 → 37 methods (+19)**, none removed; cumulative story-added guard methods **37**. Cases **18 → 106 (+88)**; this review adds **10 methods / 32 cases** over the earlier 27-method/74-case implementation. Final method-set SHA-256 `3b0b17ed79298d6969485337c5c0c4e7b4f46186cbddd91d297732f897e579a2`. Exact commands: `run-with-temp bash artifacts/story-31-1/guard-remediation-2026-11-16/verify.sh parent-final` and `run-with-temp python3 artifacts/story-31-1/guard-remediation-2026-11-16/verify-parent.py`; results in `parent-final-*` and `parent-verification.json`. Earlier 74-case and focused 76-case evidence is retained. | Same **6/6** implementation paths and **31-path** cumulative File List; no new tracked path joined during review. Source hashes match the verified inputs; report bytes, checkpoint rows, measured records and preceding context/closeout edits remain preserved. CRLF and `git diff --check` pass. Only the bounded remediation spec is done; parent/epic/sprint remain in-progress, C4b/C5b/C7 pending without dates. No staging, commit, push, deployment, waiver, runtime or migration-activation change. Independent evaluation and other platform findings remain open. |
| 2026-11-16 | technical sign-off | Codex added its typed, non-cryptographic assistant technical attestation at `2026-11-16T21:16:18Z` for the bounded EVAL-03/EVAL-04 remediation and 16 resolved implementation-review findings. The sign-off binds exact source/evidence hashes and completed-document prefixes; it does not represent an independent reviewer or infer an owner declaration. | No new test or runtime execution claimed; verified source hashes still match the recorded **106 documentation cases + 1 deployment regression**, zero build warnings/errors or failed/skipped/not-run cases. Source and evidence receipt: `artifacts/story-31-1/guard-remediation-2026-11-16/technical-signoff.json`. | No new tracked path; cumulative File List remains 31. The handoff and bounded remediation spec gain append-only attestations. Authoritative checkpoint rows and parent/epic/sprint state remain unchanged; C4b/C5b/C7 stay pending without dates. Independent evaluation and other platform findings remain open. No staging, commit, push, deployment or activation change. |
| 2026-11-22 | dev-story | Recorded the sole contributor’s explicit decision in platform evidence §4. C4b and C5b close by owner acceptance of the two limitations. C7 closes documentation of the §9.1 measured profile under amended AC2. Story 31.1 is done. Independent signatures are absent, the July waiver expired, and EVAL-01 remains with Platform Operations in the peer-TLS remediation spec. | The initial .NET 11 Debug/source build and all 135 documentation cases plus the pinned deployment case passed. After review, the implementation adds 8 xUnit methods (37 cases) to the prior 106. Discovery returned 143 documentation cases. The rebuilt focused run passed 39/39 with zero errors, failures, skips or not-run cases. See the closeout spec verification and `/workspace/work/story-31-1/sole-owner-review-patched-focused.log`. | Matched **14/14** phase paths in the File List: the two story records, sprint, epics, epic context, platform evidence, runbook, handoff, peer-TLS and closeout specs, and four documentation test partials. Only the Story 31.1 sprint value changed. |
| 2026-11-22 | code-review | Verified the owner declaration, the signed technical evidence, the C7-only expired waiver and all nine checkpoint dispositions. Reviewed the story-specific exception and reran the guards for independent, unsigned and sole-owner records. Platform Operations retains EVAL-01. | Final Debug build had zero warnings and errors. All 143 documentation cases and the deployment regression passed, with zero skipped. Discovery rose from 37 to 45 documentation methods (+8 across the closeout, including +3 during review), with every previous selector retained. | Matched 14/14 phase paths against the File List and the reviewed worktree diff. |
