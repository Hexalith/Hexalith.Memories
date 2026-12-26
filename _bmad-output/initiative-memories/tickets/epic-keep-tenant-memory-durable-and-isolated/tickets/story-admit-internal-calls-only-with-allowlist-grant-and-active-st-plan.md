---
title: 'Admit internal calls only with allowlist, grant, and Active state'
type: feature
ticket: 9
created: '2026-12-15'
status: done
baseline_revision: 'ec5e505b574b55356d3a66bf34e29c38ab5a8ee9'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
context:
  - _bmad/custom/story-scope-guard.md
  - _bmad/custom/story-phase-ledger.md
  - _bmad/custom/epic-ac-verification.md
  - _bmad/custom/remediation-runtime-checklist.md
  - _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md
---

<frozen-after-approval reason="human-owned intent">

## Intent

**Traces** R9 (tenant authority, FR44), R10 (trusted principal derivation, FR65), NFR10, AD-5 and AD-6.

Before a trusted workload accesses tenant data, verify the authenticated app against the operator artifact, its explicit grant for the requested tenant, and that tenant's committed `memories-tenants` status. Use the artifact's canonical `system:*` principal and preserve any validated delegated bearer subject.

## Boundaries & Constraints

**Always** Use ordinal tenant and app ID comparisons. Reject delegated tenant conflicts. A lifecycle exception requires the artifact's operator scope and exact operation, trusted evidence binding the runtime instance to the same single tenant, and the committed state permitted for that operation. Other calls receive all three ordinary checks.

**Never** Use request-supplied identity or exemption flags, status caches, registry projections or platform mirrors as authority. Keep cached authority expiry and durable revalidation in 34.43 and 34.46–47, channel routing in 34.10, query permits in 34.13, provenance writes in 34.27, and erasure-register delivery in 34.51. Resource creation and restore remain subject to the AD-21 register.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected behavior | Failure response |
| --- | --- | --- | --- | --- |
| R9, R10 | Ordinary admission | Authenticated allowlisted app, exact grant, committed Active | Process the requested tenant as the canonical workload, retaining the validated bearer subject | Refuse a conflicting delegated tenant |
| R9 | Independent denials | Authenticated unknown app, absent or revoked grant, a grant only for another tenant, or committed non-Active | Refuse before tenant data access, scheduling or mutation | Sanitized denial |
| R9 | Missing authority | Unavailable, missing or unverifiable stream, including when a cache or mirror says Active | Refuse without fallback or protected side effects | Sanitized denial or unavailable result |
| R9 | Lifecycle exception | Operator app, enumerated operation, matching authenticated instance and permitted committed state | Allow only that tenant and operation | Wrong tenant, unenumerated operation or request-only assertion receives ordinary checks |

</frozen-after-approval>

## Code Map

- Server `Authentication/OperatorArtifact/` supplies `ResolveWorkloadAsync` and `WorkloadIdentityResolution.AllowsLifecycleOperation`. `Program.cs`, `TenantAuthorizationMiddleware.cs` and `TenantAuthorizationEndpointFilter.cs` own HTTP admission. ServiceDefaults' app token authenticates the sidecar channel.
- `Tenants/TenantStatusGuard.cs` reads the cached registry. EventStore's `MemoriesTenantAggregateState.Apply` folds lifecycle and amendments. Read original membership from `TenantRegisteredEvent` and current membership from the latest `TenantGrantAmendedEvent`.
- `Activities/Tenants/VerifyTenantProvisioningGrantActivity.cs` checks the runtime instance before verification. `Workflows/TenantGrantWorkflowInput.cs` demonstrates server-protected start evidence for a human operator.

## Tasks & Acceptance

- [x] Server `EventStoreIntegration/CommittedTenantAdmissionReader.cs` and `Hosting/MemoriesServerServiceCollectionExtensions.cs` — use the SDK's authoritative reader. Verify the exact canonical tenant, domain and aggregate before folding a stable prefix. Require a recognized registration and valid lifecycle/grant history. An explicitly empty amendment supersedes provisioning membership. A legacy registration without a grant has zero membership until amended.
- [x] Server `Authentication/TrustedInternal*.cs`, `Program.cs`, `TenantAuthorizationMiddleware.cs`, `TenantAuthorizationEndpointFilter.cs` and `Endpoints/CasesEndpoints.cs` — wire one shared gate before handlers, starting with the existing case-list GET. Only an explicitly enrolled operation may take the workload path. Preserve the compatibility bearer lane and keep delegated identity separate from the workload identity. Reject missing or ambiguous workload proof on the workload lane.
- [x] Server `Endpoints/TenantLifecycleEndpoints.cs`, `Workflows/TenantProvisioningWorkflow*.cs` and `Activities/Tenants/*TenantProvisioningGrant*.cs` — use the same gate for read-only grant verification during Provisioning. Seal initiation evidence at the authenticated Server start, binding the enrolled worker, exact operation, instance and tenant. At dispatch, validate the seal and authenticated worker identity, compare Dapr's runtime instance and the committed provisioning owner, and only then check materialized grant verification. Preserve human-start handling and replay compatibility. Treat an unproven exception as an ordinary request.
- [x] Local `src/Hexalith.Memories.AppHost/` fixture and `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs` — configure test-only caller and worker identities, a protected app channel, exact ACLs and isolated stream-read credentials. Exercise real mTLS invocation, activity dispatch and the SDK reader on committed tenant streams.
- [x] Server `Authentication/TrustedInternalAdmissionTests.cs`, `EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs` and integration `Tenants/TrustedInternalAdmissionIntegrationTests.cs` — prove every matrix row, including a committed amendment or status change while the registry still shows the previous state. Verify zero restricted output, no downstream call and unchanged persisted state for the denied tenant.
- [x] `docs/operations/route-surface.md` — document the enrolled operation, protected transport requirements and sanitized denial behavior.

## Implementation Notes

- The working tree for this plan is `/home/administrator/projects/hexalith/memories-story-34-9`. Its sibling `memories` holds the local checkouts of root-declared dependencies. For runnable checks, clone the branch locally beneath `$TMPDIR` using `run-with-temp`, attach only pinned copies of root dependencies from that sibling, and overlay this worktree's changed paths. The original workspace carries a local Builds checkout change. Use the committed Builds object from the ledger.
- The ordinary Aspire fixture uses its existing compatibility command store. The opted-in fixture starts the pinned EventStore Gateway from its referenced project and the actual Memories DomainService, with a closed catalog and fresh Redis state.
- The pinned EventStore SDK resolves the same public key slot for the fixture worker's bound commands and stream reads. The fixture uses one ephemeral proof key pair for that worker with separate Gateway operation and domain permissions. This pair is independent of the mTLS CA, Dapr tokens and workload and human JWT keys.

## Plan Change Log

- 2026-12-15, new to draft. Ticket finder joined this plan to Story 34.9. Recorded the fetched base and discovery counts.
- 2026-12-15, draft to ready-for-dev. The maintainer approved the draft and requested implementation in this session. The create-story ledger records the discovery baseline.
- 2026-12-15, ready-for-dev to in-progress. Started the approved implementation after inspecting the pinned Aspire baseline and recording its observed resource state.
- 2026-12-15, built to in-review. Independently reran the committed candidate from the same fetched base and opened a second review pass for the verified findings below.
- 2026-12-15, in-review to built. Reconciled all 28 files after the follow-up patches and verified the final Server and Dapr/EventStore test lanes.
- 2026-12-26, built to done. Owner confirmed PO closeout via `tickets.py mark 34.9 done`. Merged to `main` via [PR #90](https://github.com/Hexalith/Hexalith.Memories/pull/90) (`9507bb50`, 30/30 File List match) and follow-up [PR #91](https://github.com/Hexalith/Hexalith.Memories/pull/91) (`82007678`), shipped in `v4.3.0` (`9a7ce6e7`, green CI run `51731531446` and Release run `51736447224`), with two 4-lens thorough review passes cleared, 217 Server + 10 live Dapr mTLS cases passing, and C1–C6 readiness checks complete.

## Review Triage Log

| Lens | Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- | --- |
| Blind Hunter | Generic integration entry point lacks token mode and a Linux prerequisite | medium | patch | The standard lane includes this fact with no token override. The fixture obtains tokens only from external mode, and its control processes are Linux binaries. |
| Blind Hunter | Canonical workload identity is unavailable to the operation | false | reject | The endpoint policy and tenant middleware read the admitted request-scoped record. It contains the canonical identity and delegated subject through handler dispatch. The case-list GET has no actor-ID write or downstream consumer of a substituted `HttpContext.User`. |
| Blind Hunter | Enrolling a worker mid-flight can reject a historical grant-bearing attempt | medium | patch | The proof is absent on earlier durable payloads. Scope rollout documentation to fresh enrollment or drained prior attempts. Preserving the old lane before activation keeps historic replay and avoids treating an unsealed dispatch as an exception. |
| Blind Hunter | Authority loss invokes existing provisioning compensation | medium | reject, outside retry scope | The activity denies before registry verification. The surrounding human-started workflow already compensates its own previously created resources on verification failure. Changing retry or compensation policy would extend this admission change. |
| Blind Hunter | The app-version probe alone does not establish deployed transport policy | false | reject | Runtime source identity also requires the dedicated receiver channel token. The enrolled fixture owns mTLS, the deny-by-default ACL and the local WorkflowAccessPolicy, with executed remote and direct-hop coverage. The metadata probe does not serve as the policy's source. |
| Blind Hunter | Committed reads default to different Gateway aliases | medium | patch | The command client resolves new and legacy audience and AppId settings. The reader defaults to the SDK's `eventstore` target and omitted the legacy audience. |
| Blind Hunter | Callee-only metadata falls into bearer compatibility | medium | patch | The initial lane selector checked only caller app and namespace. A callee-only request on the enrolled GET needs the same proof checks as other incomplete invocation evidence. |
| Blind Hunter | Denial skips the existing tenant diagnostic log | low | reject | Unknown identities already use the artifact lookup diagnostic. The workload path returns a sanitized `TENANT_FORBIDDEN`, and detailed reason propagation would expand the shared gate and log contract. |
| Blind Hunter | The live Dapr case does not inject a foreign activity context | low | reject | The qualified runtime dispatches the production activity with matching evidence. The focused case calls that activity with a foreign runtime context and verifies zero registry and command activity. Cross-app workflow policy qualification would require a separate workflow dispatch fixture. |
| Blind Hunter | Fixture uses ambient daprd and an ignored helper for its receipt | medium | patch | The existing launcher resolved daprd under the current user's home. Pin the fixture binary and record a reproducible repository-based command. |
| Blind Hunter | Canceled Docker create or copy can outlive fixture teardown | medium | patch | `RunProcessCommandAsync` canceled the wait without waiting for the child to exit. Creation previously preceded ownership by returned ID. |
| Edge Case Hunter | Artifact can expire between lookup and tenant stream completion | medium | reject, Story 34.43 scope | The fresh lookup checks the artifact during this invocation. Applying `FreshUntilUtc` to retained authorization evidence changes expiry and revalidation semantics assigned to Story 34.43. |
| Edge Case Hunter | Nondefault Gateway or legacy audience can deny legitimate admission | medium | patch | Same gateway-routing cause as the Blind Hunter finding. An explicit reader owner can coexist with the shared command defaults. |
| Edge Case Hunter | Callee-only metadata permits bearer fallback | medium | patch | Same incomplete invocation proof case as the Blind Hunter finding. |
| Edge Case Hunter | Admission store is called before the request rate limiter | low | reject | The expensive stream read runs only after transport authentication and allowlist resolution. The qualified topology restricts eligible callers and routes. A new per-workload limiter would introduce separate capacity policy. |
| Edge Case Hunter | A replica without the initiating key cannot unseal verification evidence | medium | patch | Data Protection verification is fail-closed. Document shared persistent keys before qualification across restarts or replicas, with no production key rollout in this story. |
| Edge Case Hunter | Pre-seal provisioning compensates if enrollment changes mid-flight | medium | patch | Same rollout precondition as the Blind Hunter finding. The isolated test topology starts with enrollment and no older attempts. |
| Verification Gap Reviewer | Standard integration command leaves fixture token mode unset | medium | patch | Verified by the fixture's constructor, the documented standard invocation, and the fast project inventory. |
| Verification Gap Reviewer | Exact seal is not tested after committed activation removes the exception | medium | patch | Existing `Active` theory row exercises the ordinary fallback with a grant and no seal. Add the sealed boundary case without an app grant. |
| Verification Gap Reviewer | Committed retry and replacement owner are not exercised through admission | medium | patch | Existing owner-bound cases use the registration attempt. Exercise the committed failure and retry prefix with both owners. |
| Verification Gap Reviewer | Deletion claim and successful scheduling rollback lack ordinary-admission coverage | medium | patch | Existing integration revokes membership while the status stays `Active`. Exercise the same grant during `Deleting` and after the committed rollback. |
| Intent Alignment Auditor | Universal workload rollout versus explicitly enrolled operations | false | reject | The approved task list chooses the exact case-list GET and verification activity. Other operations do not acquire a trusted workload principal from this change. The policy applies wherever this story enrolls it. |
| Intent Alignment Auditor | Live and focused tests exercise different layers of the gate | false | reject | Live tests exercise real enrolled dispatch and data isolation. Focused tests assert the canonical operation context, the exact stream identities, and the foreign runtime boundary. The combined evidence is recorded at each acceptance row. |
| Independent Blind Hunter | Quota enforcement follows the authority read | low | reject | The approved transport restricts the endpoint to qualified workload callers. Per-workload quotas require a separate capacity policy. |
| Independent Blind Hunter | A source timeout can escape the sanitized denial | medium | patch | Map dependency cancellation to denial when the caller's token remains active. Preserve actual request cancellation. |
| Independent Blind Hunter | Leading whitespace in a JSON delegation claim causes a false denial | medium | patch | Trim leading whitespace before selecting the parser and exercise that form in the positive delegation case. |
| Independent Blind Hunter | Disabling enrollment with sealed work outstanding triggers compensation | medium | patch | Document that enabling and disabling both require a fresh topology or a drain. |
| Independent Blind Hunter | Docker container creation lacks a deadline | medium | patch | Bound creation of the uniquely named fixture container and keep its existing cleanup path. |
| Independent Blind Hunter | Dynamic fixture ports have a gap between reservation and binding | low | reject | Readiness fails setup when an owned peer exits during startup. The independent runtime run showed no collision. |
| Independent Blind Hunter | Native fixture process output is discarded | low | reject | Startup checks report the failed peer and exit status. Retaining full control-plane logs requires a separate diagnostic and retention decision. |
| Independent Blind Hunter | Process termination errors could interrupt fixture teardown | low | reject | The fixture owns the children under the same local identity and handles the exit race. No other termination failure occurred in the reviewed runs. |
| Independent Blind Hunter | Provisioning poll hides terminal HTTP failures | low | patch | Report terminal HTTP status and body immediately and continue polling when the status is temporarily unavailable. |
| Independent Blind Hunter | No live cross-app workflow dispatch test | low | reject | The focused production-activity test checks a foreign runtime context before accessing the registry. The live test covers permitted local dispatch and a committed provisioning attempt. |
| Independent Edge Case Hunter | Worker authentication accepted HTTP origins that the native reader rejects | medium | patch | Validate the native reader's HTTP origin shape before the Server seals and schedules provisioning. The hosted regression proves the response and zero scheduling. |
| Independent Edge Case Hunter | The command assertion defaults to a workload ID absent from the reader proof configuration | medium | patch | Supply the existing `memories` default to the reader when the enrolled host omits the setting. The test verifies both the assertion and the resource proof. |
| Independent Edge Case Hunter | Transient loss of admission authority follows workflow compensation | medium | reject, outside retry scope | The verification activity fails closed before registry access. Provisioning already owns compensation after failed verification. Changing its retry policy would alter the approved lifecycle behavior. |
| Independent Edge Case Hunter | Replay compatibility depends on drained enrollment changes | medium | patch | Record the drain condition and preserve the original workflow sequence and optional proof for old inputs. |
| Independent Verification Gap Reviewer | A committed principal mismatch lacked independent coverage | medium | patch | Deny the same sealed worker, tenant and runtime attempt when the committed initiating principal differs. |
| Independent Verification Gap Reviewer | Failed verification proof issuance lacked a scheduling check | medium | patch | Exercise invalid local read origins through the enrolled tenant endpoint and assert sanitized unavailability and zero workflow or command calls. |
| Independent Verification Gap Reviewer | Rejected bearer could be treated as absent delegation without failing tests | medium | patch | Cover rejected credentials in the focused middleware matrix and the live case-list request. |
| Independent Verification Gap Reviewer | Bearer compatibility assertions could pass without continuation dispatch | medium | patch | Count continuation dispatches for the disabled, non-enrolled route and direct bearer paths. |
| Independent Intent Alignment Auditor | Workload authority is qualified for two enrolled operations | false | reject | The approved scope binds the exact case-list GET and read-only provisioning verification. The case-list authorizer consumes the canonical workload context, and its read service consumes the authorized tenant. Provisioning compensation stays with the existing parent workflow. |

## Design Notes

Reuse a single validated artifact lookup for both ordinary and lifecycle admission. Use `AddEventStoreGatewayAuthoritativeEventStreamReader` with independent bound-read credentials for `memories-tenants` and native prefix proof. Require explicit fixture enrollment and stop closed when proof or credentials are unavailable.

For direct invocation, consume receiver-side caller metadata only on the qualified Dapr mTLS, deny-by-default ACL and app-token path. Qualify 1.19.3 or later on the 1.19 line in the isolated fixture, including the direct-hop and caller-supplied metadata negatives. A shared channel token alone carries no app identity. For the local activity, bind the worker to its authenticated local sidecar identity and the runtime-owned activity context. An activity payload cannot authenticate either. Workload enrollment requires both transport and read authority proof. Production policy, pins and credential rollout are outside this approval. [Dapr invocation identity](https://docs.dapr.io/reference/api/service_invocation_api/#headers-in-service-invocation-requests) · [Dapr 1.19.3 release](https://github.com/dapr/dapr/releases/tag/v1.19.3)

Any future rollout requires a fresh topology or drained pre-enrollment provisioning attempts. Hosts that seal or verify a workflow across replicas or restarts need the same persistent Data Protection key ring and application discriminator. Cached authority expiry remains in Story 34.43.

## Verification

Build both projects in a `run-with-temp` copy with the exact tracked Builds catalog. Use the same discovery command before and after each governed phase.

```bash
set -euo pipefail
for p in Hexalith.Memories.Server.Tests Hexalith.Memories.IntegrationTests; do
  dotnet build "tests/$p/$p.csproj" -c Debug --artifacts-path "$TMPDIR/out" -m:1
  DiffEngine_Disabled=true dotnet exec "$TMPDIR/out/bin/$p/debug/$p.dll" -list full -noLogo | rg -c '^    Test method:'
done
```

Invoke the two new Server classes and `ServerEndpointAuthorizationTests`, `OperatorIdentityArtifactLookupTests`, `TenantStatusGuardTests` and `RouteSurfaceContractTests` with native xUnit `-class` filters. Run the new live class and `TenantProvisioningIntegrationTests` on the isolated Aspire topology using `env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled` and `-class` on the integration assembly. Require a real committed-stream read and actual authenticated workload dispatch. Thorough review independently re-runs the negative matrix, source checks and readiness audit.

### Focused Linux runtime check

Use Linux with Docker, the Dapr CLI, and the repository-pinned .NET SDK. Run from the repository root with its root submodule remotes accessible. The fixture extracts `daprd`, placement, and scheduler from the same digest-pinned Dapr 1.19.3 image, starts isolated Sentry, and supplies its own tokens.

```bash
run-with-temp bash -euo pipefail <<'BASH'
source_root=$PWD
scratch="$TMPDIR/memories"
git clone --quiet --shared --no-recurse-submodules "$source_root" "$scratch"
cd "$scratch"
git -c submodule.recurse=false submodule update --init --checkout
while IFS= read -r -d '' path; do
  if [[ -f "$source_root/$path" ]]; then
    (cd "$source_root" && cp --parents -- "$path" "$scratch")
  elif [[ -f "$path" ]]; then
    rm -- "$path"
  fi
done < <(git -C "$source_root" diff --name-only -z HEAD --
         git -C "$source_root" ls-files --others --exclude-standard -z)
export UseHexalithProjectReferences=true
project=Hexalith.Memories.IntegrationTests
dotnet build "tests/$project/$project.csproj" -c Debug -m:1
env -u DAPR_API_TOKEN_MODE -u DAPR_API_TOKEN -u APP_API_TOKEN DiffEngine_Disabled=true \
  dotnet exec "tests/$project/bin/Debug/net11.0/$project.dll" \
  -class "$project.Tenants.TrustedInternalAdmissionIntegrationTests"
BASH
```

### Development execution

- `run-with-temp bash TestResults/story-34.9/verify.sh discover dev-fold-discovery` ran comparable pinned package discovery. It reported 2879 Server test methods and 575 Integration test methods.
- `STORY349_SKIP_GATEWAY_PREBUILD=true UseHexalithProjectReferences=true run-with-temp bash TestResults/story-34.9/verify.sh focused dev-hardened` passed 126 focused Server cases and 10 Integration cases. The token-enabled runner executed the native Dapr mTLS and committed EventStore acceptance case and all nine `TenantProvisioningIntegrationTests`. The actual Gateway project compiled during normal fixture launch.
- `STORY349_ONLY_SERVER=true UseHexalithProjectReferences=true run-with-temp bash TestResults/story-34.9/verify.sh focused dev-final-fold` passed all 128 focused Server cases after aligning historical status replay with the legacy aggregate and requiring complete owner evidence on modern registrations.
- `STORY349_COMPAT_ONLY=true STORY349_ONLY_INTEGRATION=true UseHexalithProjectReferences=true run-with-temp bash TestResults/story-34.9/verify.sh focused dev-compatibility` passed 89 cases across `TenantProvisioningIntegrationTests` and `AspireIngestionPipelineFixtureTests`.
- `MEMORIES_STORY349_LAUNCH=cli run-with-temp python3 TestResults/story-34.9/probe-mtls.py` qualified Dapr 1.19.3 sidecars on an isolated CA. The authenticated request returned 200, Dapr replaced caller-supplied attribution, the direct app hop returned 401, and invocation outside the ACL returned 403.

### Independent review execution

- Four lenses ran and their individual dispositions appear in the Review Triage Log. The assigned patches preserve the human bearer path, deny incomplete workload metadata, maintain Gateway routing defaults, make the Linux fixture self-contained, and verify state changes that terminate or restore admission.
- `run-with-temp bash TestResults/story-34.9/verify.sh discover review-final-discovery` reported 2879 Server test methods and 575 Integration test methods after all patches. This matched the pre-review counts using the same Debug package discovery lane.
- `STORY349_ONLY_SERVER=true UseHexalithProjectReferences=true run-with-temp bash TestResults/story-34.9/verify.sh focused review-final-server` passed 135 Server cases, with zero skipped. It exercised the six focused classes in this verification section.
- `STORY349_ONLY_INTEGRATION=true STORY349_SKIP_GATEWAY_PREBUILD=true UseHexalithProjectReferences=true run-with-temp bash TestResults/story-34.9/verify.sh focused review-final-runtime` passed 10 Integration cases, with zero skipped. The normal Aspire launch built the referenced Gateway. The test read committed native EventStore prefixes, dispatched provisioning in Dapr, and verified the cross-tenant, unavailable-stream and stale-registry denials.
- The focused Linux runtime command also passed the live case with `DAPR_API_TOKEN_MODE`, `DAPR_API_TOKEN`, and `APP_API_TOKEN` unset (`review-default-live` receipt). The fixture supplied its own tokens and the digest-pinned Dapr binary. The final review-patch run passed all 80 `AspireIngestionPipelineFixtureTests`.

### Follow-up thorough review execution

- The independent rerun of committed candidate `69c8d4b1eee65afbe535e3cbffd48da5966f7325` passed 135 Server cases and 10 Integration cases. The four follow-up review lenses and their individual dispositions are recorded above.
- After the review fixes, `run-with-temp bash TestResults/story-34.9/verify.sh discover review-final-discovery` reported 2880 Server and 575 Integration test methods with the same pinned Debug package discovery lane.
- `STORY349_SKIP_GATEWAY_PREBUILD=true UseHexalithProjectReferences=true run-with-temp bash TestResults/story-34.9/verify.sh focused review-final` passed 217 Server cases and 10 Integration cases, all executed without skips. The normal Aspire launch built the referenced Gateway. The Server lane included `TenantProvisioningOperatorAuthorityTests` and verified that an unusable read origin prevents scheduling. The live lane rechecked native committed-state admission, tenant isolation, rejected credentials and tenant-bound provisioning verification.

### Pre-push Release verification

- The first `python3 references/Hexalith.Builds/check.py` run exposed a missing source link in `Hexalith.Memories.Integration.NightlyTests`. Add the shared admission fixture partial to that project and keep the live test's collection definition in its owning project.
- `dotnet build tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj -c Release -m:1 -p:UseHexalithProjectReferences=false` passed in the patched checkout. `DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Integration.NightlyTests/bin/Release/net11.0/Hexalith.Memories.Integration.NightlyTests.dll -list full -noLogo` discovered the same 51 test methods on the original baseline and the patched tree.

## Dev Notes

### Historical Context Classification

| Prior work | Classification | Permitted use |
| --- | --- | --- |
| September reservations | `anti-template` | Historical problem inventory only |
| Former grant and revocation scope | `historical-reference-only` | October 8 split and 34.43 handoff |
| 34.8, 34.33, 34.41, 34.42 | `current-narrow-pattern` | Artifact lookup, wire guard, and committed grant evidence |

### Slice Proof

One externally observable admission decision, including the tenant-bound lifecycle branch. The prerequisite implementations are present on fetched main. The grant-writing plans for 34.41 and 34.42 still report `built`.

### Epic AC Verification

Verified 2026-12-15 at `ec5e505b574b55356d3a66bf34e29c38ab5a8ee9`. The October figures and absence claims in the ticket are dated observations.

| Inherited claim | Class | Evidence command | Observed | Verdict |
| --- | --- | --- | --- | --- |
| “TenantStatusGuard reads GetTenantForStatusGuardAsync and returns null for Active” | Behavior | `rg -n -e GetTenantForStatusGuardAsync -e 'TenantStatus.Active => null' src/Hexalith.Memories.Server/Tenants/TenantStatusGuard.cs` | Cached lookup and Active branch | confirmed |
| “GetTenantForStatusGuardAsync is documented as using the short-lived status-read cache” | Behavior | `sed -n '208,225p;741,761p' src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs` | Cache lookup precedes refresh | confirmed |
| “MemoriesTenantAggregateState defines TenantId and Status” | Existence | `rg -n -e TenantId -e Status -e LatestGrantAmendment src/Hexalith.Memories.EventStore/Domain/States/MemoriesTenantAggregateState.cs` | The state also folds amendments and the original grant fingerprint | confirmed |
| “WorkflowTraceLinkedActivity wraps RunActivityAsync with tracing” and “Some Server activities inherit directly from WorkflowActivity” | Behavior | `rg -n -e RunActivityAsync -e 'Start.*Activity' src/Hexalith.Memories.Server/Activities/WorkflowTraceLinkedActivity.cs`. Count matching lines from `rg ': WorkflowActivity<' src/Hexalith.Memories.Server -g '*.cs'` and `rg ': WorkflowTraceLinkedActivity<' src/Hexalith.Memories.Server -g '*.cs'`. | 52 direct declarations and 24 trace-linked declarations. A shared tracing base is insufficient as a dispatch gate. | confirmed |
| Grant and app-ID availability at the new baseline | Current source | `rg -n -e GrantAppIds -e ResolveWorkloadAsync -e AuthorizeWorkloadLifecycleOperationAsync src -g '*.cs'` | 34.41 and 34.42 supply grants and 34.8 supplies lookup. The workload lookup has no production admission caller. | confirmed |
| AD-5 makes lifecycle the grant writer | Design | `rg -n -e '^### AD-' -e 'sole writer is AD-6' _bmad-output/initiative-memories/architecture-memories-2026-09-09/architecture-memories-2026-09-09.md` | Current AD-5/6 rules specify committed state, grant writer and the tenant-bound exception | confirmed |

### Remediation Runtime Checklist

Category 1 covers the registered verification activity. The live test dispatched the matching sealed workflow instance through the local Dapr runtime, read the exact committed `Provisioning` stream and reached `Active` for two tenants whose materialized grants excluded the worker. The focused Server test invoked the production `VerifyTenantProvisioningGrantActivity` with a foreign runtime context and observed zero registry or command-store calls. Optional evidence preserves the existing activity sequence and input shape for historical durable records. Category 5 uses the reconciled cumulative File List.

## Cross-Tenant Negative Evidence

**Surfaces:** Enrolled case-list HTTP admission, exact committed tenant stream and lifecycle verification before registry access.

**Tests:** `Hexalith.Memories.Server.Tests.Authentication.TrustedInternalAdmissionTests`, `Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests`, `Hexalith.Memories.Server.Tests.Tenants.TenantProvisioningOperatorAuthorityTests`, and `Hexalith.Memories.IntegrationTests.Tenants.TrustedInternalAdmissionIntegrationTests`.

**Command:** `STORY349_SKIP_GATEWAY_PREBUILD=true UseHexalithProjectReferences=true run-with-temp bash TestResults/story-34.9/verify.sh focused review-final`. The runner builds both test assemblies and invokes the xUnit classes through `dotnet exec ... -class ...`.

**Result:** The isolated live test observed a valid mTLS case-list response scoped to tenant A, refused cross-tenant delegation and invocation, rejected unvalidated credentials, and refused a missing stream while the fixture registry said `Active`. It committed grant withdrawal through EventStore, restored the pre-withdrawal materialized grant with a state-store ETag, and observed sanitized denial with both case projections and the other tenant's registry unchanged. In the focused Server tests, denied HTTP calls never dispatched a handler, and foreign runtime evidence could not reach the registry or command store.

The historical isolation-checker scripts referenced in CONTRIBUTING are absent in this main revision.

## File Scope

### Allowed files for this story

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-admit-internal-calls-only-with-allowlist-grant-and-active-st-plan.md`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternal*.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorization*.cs`
- `src/Hexalith.Memories.Server/Program.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/*TenantAdmission*.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/VerifyTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/TenantProvisioningGrantInput.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow*.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.AppHost/Program.cs`
- `src/Hexalith.Memories.AppHost/TrustedInternalAdmissionFixture.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/TrustedInternal*.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TrustedInternalAdmissionIntegrationTests.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture*.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/TrustedInternalAdmissionIntegrationCollection.cs`
- `tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj`
- `docs/operations/route-surface.md`

### File List

- `_bmad-output/initiative-memories/tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-admit-internal-calls-only-with-allowlist-grant-and-active-st-plan.md`
- `docs/operations/route-surface.md`
- `src/Hexalith.Memories.AppHost/Program.cs`
- `src/Hexalith.Memories.AppHost/TrustedInternalAdmissionFixture.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/TenantProvisioningGrantInput.cs`
- `src/Hexalith.Memories.Server/Activities/Tenants/VerifyTenantProvisioningGrantActivity.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationEndpointFilter.cs`
- `src/Hexalith.Memories.Server/Authentication/TenantAuthorizationMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmission.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalAdmissionMiddleware.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalPrincipal.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalProvisioningAdmission.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalProvisioningBinding.cs`
- `src/Hexalith.Memories.Server/Authentication/TrustedInternalTransport.cs`
- `src/Hexalith.Memories.Server/Endpoints/CasesEndpoints.cs`
- `src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionReader.cs`
- `src/Hexalith.Memories.Server/EventStoreIntegration/CommittedTenantAdmissionState.cs`
- `src/Hexalith.Memories.Server/Hosting/MemoriesServerServiceCollectionExtensions.cs`
- `src/Hexalith.Memories.Server/Program.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs`
- `src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflowInput.cs`
- `tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.cs`
- `tests/Hexalith.Memories.IntegrationTests/Fixtures/TrustedInternalAdmissionIntegrationCollection.cs`
- `tests/Hexalith.Memories.IntegrationTests/Tenants/TrustedInternalAdmissionIntegrationTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Authentication/TrustedInternalAdmissionTests.cs`
- `tests/Hexalith.Memories.Server.Tests/EventStoreIntegration/CommittedTenantAdmissionReaderTests.cs`
- `tests/Hexalith.Memories.Server.Tests/Tenants/TenantProvisioningOperatorAuthorityTests.cs`

## Local Review Readiness Audit

2026-12-15 · Story 34.9, v7 ticket 9 · Audited actual `in-progress` against prospective `in-review`, then applied the transition.

| Check | Disposition | Evidence |
| --- | --- | --- |
| C1 | Pass | Matched all 27 tracked and untracked paths against the File List and approved scope using the exact ledger baseline and commands below. |
| C2 | Pass | `create-story` precedes `dev-story`. Baseline and final package Debug discovery agree on the same xUnit method counts and arithmetic. Development verification records the executed Server and runtime lanes. |
| C3 | Pass | `in-progress` to `in-review` is the plan-owned v7 transition. |
| C4 | Pass | `uv run --no-cache _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.9` joined the exact plan to ticket 9 in `epic-keep-tenant-memory-durable-and-isolated`. |
| C6 | Pass | This plan carries no checkpoint table with a `Review status` or `Review state` column. |

2026-12-15 · Final audit of actual `in-review` and prospective `built`.

- C1 passed with exact approved scope and File List agreement, matched 27/27 against the original baseline after review fixes.
- C2 passed with the final `code-review` row, independently repeated package discovery, and the post-patch Server and live runtime receipts above.
- C3 passed for the BMad v7 `built` closeout. All six execution tasks are complete.
- C4 passed with the exact Story 34.9 and ticket 9 plan join from the v7 ticket finder.
- C6 passed with recorded dispositions for every lens finding and no outstanding required checkpoint.

2026-12-15 · Follow-up audit of actual `in-review` and prospective `built` for v7 ticket 9.

- C1 matched 28/28 paths against the original baseline. The follow-up adds the existing provisioning operator test file to the reviewed scope and File List.
- C2 passed with the appended `code-review` row, comparable Debug package discovery and the 217 Server and 10 Integration cases executed in the final tree.
- C3 passed for the plan-owned v7 transition with all six tasks complete.
- C4 passed using `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" find 34.9` and confirmed the exact ticket and plan join.
- C6 passed with no outstanding required checkpoint and a disposition for each of the four independent lenses' findings.

2026-12-15 · Pre-push build repair, ticket 9. C1 matched the cumulative 30/30 paths. C2 records the comparable Release discovery of the newly affected Nightly test assembly below. C3 and C4 retain the built plan joined to v7 ticket 9. C6 has no outstanding required checkpoint.

## Change Log

| Date | Phase | Change | Test count | File List reconciliation |
| --- | --- | --- | --- | --- |
| 2026-12-15 | create-story | Draft plan and reconcile fetched base. | Debug xUnit test methods, Server 2869 and Integration 574. Phase and cumulative delta +0 for each. Ran the discovery commands above in a disposable archive of HEAD with Builds `acefd8f54695ad722e0a339881a90906c9dc173d`. | matched 1/1 against `ec5e505b574b55356d3a66bf34e29c38ab5a8ee9`, using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-15 | dev-story | Implemented the committed-stream admission gate, sealed local verification dispatch, and isolated Aspire fixture. | Debug xUnit test methods using the discovery command above. Server 2869 → 2879, phase +10 and cumulative +10. Integration 574 → 575, phase +1 and cumulative +1. | matched 27/27 against `ec5e505b574b55356d3a66bf34e29c38ab5a8ee9`, using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-15 | code-review | Four-lens review, targeted patches, independent native verification, and final readiness audit. | Debug xUnit test methods from pinned package discovery. Server 2879 → 2879, phase +0 and cumulative +10. Integration 575 → 575, phase +0 and cumulative +1. Executed 135 focused Server and 10 Integration cases with zero skips, plus the default-environment live case. | matched 27/27 against `ec5e505b574b55356d3a66bf34e29c38ab5a8ee9`, using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-15 | code-review | Reran the committed candidate, reviewed it through four lenses, fixed committed-read configuration and denial paths, and repeated native runtime verification. | Debug xUnit test methods from `run-with-temp bash TestResults/story-34.9/verify.sh discover review-final-discovery`. Server 2879 → 2880, phase +1 and cumulative +11. Integration 575 → 575, phase +0 and cumulative +1. Executed 217 focused Server and 10 Integration cases with zero skips. | matched 28/28 against `ec5e505b574b55356d3a66bf34e29c38ab5a8ee9`, using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. |
| 2026-12-15 | code-review | Repair the shared admission fixture link in the Nightly project and keep the live-only collection in the Integration assembly. | Release xUnit Nightly discovery using the exact command under Pre-push Release verification. Original baseline and repaired tree both discovered the same 51 methods, cumulative +0. The immediate pre-repair candidate produced no assembly due to CS0103. Integration still has the same 575 discovered methods, phase +0 and cumulative +1. | matched 30/30 against `ec5e505b574b55356d3a66bf34e29c38ab5a8ee9`, using `git diff --name-status --no-renames -z "$baseline" --` and `git ls-files --others --exclude-standard -z`. |
