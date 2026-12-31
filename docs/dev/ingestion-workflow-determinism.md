# Ingestion Workflow Determinism

## Durable configuration contract

`IngestionWorkflow` consumes retry and natural-language decisions from the nullable
`IngestionInput.WorkflowConfiguration` field. `IngestionWorkflowConfigurationCapture`
copies the current host `Ingestion:RetryPolicies` values and
`NaturalLanguage:PersistInMetadata` into that durable contract at scheduling time.
Once scheduled, replay must use the serialized values; a host configuration reload or
server restart must not change an existing workflow's decisions.

`IIngestionWorkflowScheduler` is the normal top-level scheduling seam. Its Dapr
implementation applies configuration and trace capture, then runs the payload
claim-check, tracks the in-flight instance, and finally calls
`ScheduleNewWorkflowAsync`. `IngestionPayloadClaimCheck` returns a `with` copy that
sets `ContentBytes = null` and adds `PayloadReference`; the already captured
`WorkflowConfiguration` and all other durable fields are preserved.

Confirmed V1 file and URL acceptance reads the matching committed MemoryUnit event
and resolves the tenant's declared schema generation and embedding epoch before
scheduling. `IngestionInput.Revision` freezes those values for claim-check, fan-out
and compensation. A registered failed retry copies the revision from the proved
prior workflow. Historical inputs without a revision replay the same activity
sequence. Directory, annotation and CloudEvent ingestion keep their existing
compatibility inputs. Repair, restore and compatibility writers can materialize
unfenced documents. A stored revision guards those documents against later
compatibility writes and cleanup.

The initial pair uses the existing Redis addresses for search and maintenance,
with the registered projection key recorded in each revisioned document. Other
pairs use pair-specific keys outside the active search prefixes of the same tenant.
The graph uses separate labels for sibling-pair documents within the tenant's graph.
Explicit unit erasure follows the unit-wide inventory across every pair.

Do not construct a slim `IngestionInput` and call Dapr directly from a new top-level
entry point. Pass the full input to `IIngestionWorkflowScheduler`. The current
directory path performs an earlier claim-check so it can clean up a payload if that
specific schedule is not accepted; the scheduler still captures configuration on the
resulting input and preserves the existing source reference before scheduling.

Failed re-ingestion uses a separate scheduler-owned entry point: it proves the prior failed
workflow and source/candidate identity, then captures optional `FailedRetry` lineage in the
new durable input. The new attempt has an independent workflow id while its business output
id is retained. Ordinary scheduling rejects caller-supplied lineage. Replay reads only this
serialized context; absent context preserves all previous histories and identity decisions.

The failure path evaluates `memories-failed-unit-lineage-v1` before calling
`PersistFailedUnitActivity`. The activity checks the workflow ID against its
Dapr context. A retry supplies the predecessor captured by the scheduler.
A matching successor can replace the prior failure even when its timestamp
is equal or earlier. Redelivery of an older execution leaves the latest
failure and any restored claim intact. Unpatched histories omit these IDs.
Two legacy deliveries retain their UTC tick ordering.

## Tenant authority at dispatch

The Server schedules through `IDaprWorkflowClient`. Its decorator binds the
authenticated principal and tenant to one workflow name and instance ID. The
binding identifies a workload grant by its app ID and tenant. An annotation
start also carries a separate proof for the ingestion child ID. Orchestration
copies that proof unchanged. Configuration, trace context and `IngestedBy`
cannot establish authority.

Register each implementation through `AuthorizedWorkflow<T>` or
`AuthorizedActivity<T>` under its original Dapr name. The worker completes
its bounded preflight before returning the orchestration task to Dapr's replay
loop. It performs the same check on every turn, including the final one.
Activity delivery resolves the running owner's durable input by runtime
instance ID and checks the activity tenant before invoking the implementation.
Keep all external reads outside the deterministic workflow implementation.

Use the activity cancellation token for asynchronous work and
`ActivityAuthority.Checkpoint()` before successive commands without cancellation
support. Renewal starts halfway through the remaining budget. The worker reserves
250 ms before expiry and rejects windows shorter than 500 ms. A failed or late
renewal stops dispatch. A command already sent can still complete. Settle only
the exact ownership record for a known outcome. Leave uncertain writes fenced.

Drain histories without a binding before upgrading. See the
[deployment prerequisites](../operations/deployment-configuration.md#durable-workflow-authority).

## Direct and child workflow entry points

Every path that starts `IngestionWorkflow` has one of these obligations:

- **Top-level scheduling** uses `IIngestionWorkflowScheduler.ScheduleAsync` for ordinary compatibility work. Confirmed V1 file and URL submissions use `ScheduleAcceptedAdmittedAsync` with a reservation or `ScheduleAcceptedAsync` with the verified revision. Explicit resumes reuse `ScheduleAcceptedAsync`. Both scheduler methods return the workflow ID and whether this call dispatched new work. Convergence and preflight hits do not increment the document counter. Only `ScheduleFailedRetryAsync` can assign retry lineage. All paths capture configuration before the final claim-check and Dapr dispatch.
- **Child workflow path:** capture configuration before the parent workflow is
  scheduled, carry it on the parent's durable input, and copy the same value to every
  `IngestionInput` child. `AnnotationProjectionWorkflow` follows this rule. Never read
  host options from the parent orchestrator to build a child.
- **Activity-owned scheduling path:** preserve configuration already supplied by the
  durable parent input. An activity may capture a fallback only when a legacy input
  contains no configuration because activity execution is an I/O boundary, not
  replayed orchestration.

The Server inventory is intentionally closed to these three reviewed starts:

| Start owner | Classification | Required data-flow proof |
|-------------|----------------|--------------------------|
| `DaprIngestionWorkflowScheduler` | Shared top-level scheduler | Capture configuration and trace, then claim-check, then pass the prepared input to Dapr |
| `ScheduleAnnotationIngestionActivity` | Activity-owned exception | Preserve parent configuration (or capture the legacy fallback), claim-check inline bytes, then pass the prepared input to Dapr |
| `AnnotationProjectionWorkflow` | Observed child exception | Copy the parent's captured configuration unchanged and preserve the existing child failure/compensation semantics |

The annotation child is deliberately not claim-checked a second time. Its content is
already part of the durable `AnnotationProjectionInput`; the child construction copies
that durable content and the identical captured configuration. By contrast, the legacy
activity-owned annotation path creates new inline bytes at an activity boundary, so it
must claim-check those bytes before its direct Dapr call.

Server EventStore composition resolves `IEventIngestionWorkflowScheduler` as
`EventIngestionWorkflowSchedulerAdapter`. The adapter derives a stable canonical
ULID from the existing scoped CloudEvent dedup key and uses it as both the
workflow instance and unit ID. The original dedup key remains the preflight
reservation identity. The adapter passes the full input, cancellation token and
optional internal generation evidence to `IIngestionWorkflowScheduler`. The
scheduler owns configuration, trace and claim-check preparation. The standalone
package still passes the raw dedup instance directly to Dapr.

## Identifier issuance and replay

New REST, directory and annotation histories use their pre-issued instance ID as
the business output ID. REST token derivation retains tenant, case and operation
scope and preserves the EventStore operation ID and idempotency key derivation.
Explicit V1 resume reconstructs the original command for native readback and
schedules only the committed unit ID. The accepted-start scheduler holds a
tenant-scoped lease across workflow state inspection and dispatch, then
reconciles retries with the existing instance and source inventory. The lease
owner releases it after a settled handoff. An ambiguous handoff retains it
until the 30-second lease expires. The 15-second dispatch budget leaves time
for a subsequent holder to inspect Dapr state. A failed, canceled, terminated,
suspended or unproved completed workflow cannot acknowledge the schedule.

`TenantConfigurationActor.GetProjectionPairAsync` serializes an uncached
committed tenant read within the actor turn. A slow EventStore read holds up
other operations for that tenant until the read completes or is cancelled.
Story 34.31 must account for this delay when defining pair activation.
The `memories-duplicate-published-winner-v1` patch makes both revisioned duplicate
paths request a read-only check of the current pointer and visible syntax. A
different winner retains its own revision. Unpatched histories omit the optional
flag. The `memories-confirm-publication-before-success-v1` patch is evaluated at
workflow entry for tracked revisioned inputs. New histories confirm ordinary
publication and inventory completion before emitting the indexed case activity.
A refusal or lost acknowledgement releases the indexing counter once. An
ambiguous publication is outside projection rollback because it could already
be visible. Both duplicate branches confirm the winner before releasing source
bytes. On failure the workflow retains the source reference for retry and
persists the failed input. The post-index loser compensates once before this
confirmation. Histories without the patch keep the original activity order,
including cleanup before duplicate confirmation and the earlier case activity.

The initial pair requires a successful publication and inventory update before
`Indexed`. Other pairs fail closed at inventory completion. Story 34.4 owns
the three independent current-revision acknowledgements.

When post-index deduplication selects a different winner, the workflow first
compensates the loser. The inventory output activity receives the winner ID
without the loser’s revision. If the activity refuses that winner on a revisioned
request, the `memories-post-index-duplicate-confirmation-v1` patch fails the
workflow without repeating cleanup. Unpatched histories replay their original
duplicate result.

Tracked unversioned ordinary histories use `memories-confirm-compatibility-publication-v1`
to confirm output before reporting success or releasing retry bytes. A
refused publication fails that workflow. Histories without the patch keep
their previous ordering and duplicate handling. Refresh losers can still
record compensated output after relinquishing their pointer.

The `memories-compatibility-duplicate-winner-v1` patch asks both ordinary
compatibility duplicate paths to verify a visible winner. When a token selected
the winner, the workflow carries that pointer alongside the source pointer.
The activity checks the winner again during the atomic inventory update.
Older inputs omit the new fields. A distinct retained ordinary candidate can
still identify the winner when an older activity is redelivered.

`memories-explicit-publication-v1` records the selected outcome in the
inventory activity input. A producer can publish its own staged documents
only while it holds the source pointer and any token it saved. Both early
and post-index duplicates confirm the visible winner through the same
activity. The final inventory write checks the source, syntax, publication
membership, visibility, tenant, case, unit, revision, terminal fences and
any selected token in one Redis operation. Losing that check leaves the
producer unconfirmed and the retry payload available.

A compensated refresh candidate and a superseded refresh token retain
separate provenance without confirming publication. A successful refresh
publishes the retained candidate before completing its inventory. A lost
acknowledgement can be retried against the same visible revision and token.
An inconsistent token on the current unit fails confirmation without
triggering compensation. New tracked refresh histories also confirm early
duplicates before releasing bytes. Older histories retain their activity
order and omit the outcome field.

The retry coordinator binds a fresh workflow ID to the claimed failure
before admission. Only that scheduler can settle the exact unchanged
attempt as unscheduled before calling Dapr, including cancellation while
waiting for the initial Preparing acknowledgement. After the call starts,
a timeout or lost acknowledgement leaves the attempt in the in-flight registry.
On restart, a missing retry delays startup for the remainder of the five-minute
visibility window. The registry retains the row after that window for later
checks. An active workflow counts toward the drain and a terminal observation
retires the row.

Restoring a failed retry records that attempt in the existing restoration
marker. A subsequent list, lookup or retry can retire the restored public
failure only when the latest completed inventory, predecessor, workflow
input and indexed result all match. Settlement compares the inventory and
entire failure hash again. It leaves delivery, payload erasure evidence
and the current dedup pointer intact.

At the dedup stage, `memories-scoped-dedup-write-v1` carries the exact tenant
and case on source and token writes. Historical calls retain the original
key-only input. The activity checks every possible owner of an ambiguous
key, including cases with colons. Creation and preflight promotion check
the erasure fences in the same Redis operation.

Annotation children use the ID on the parent input. Their optional generation
evidence reaches the admission activity in its internal input and stays outside
the public ingestion contract.

A standalone event using a raw `dedup:` instance needs an independent unit ID.
The `memories-canonical-independent-unit-id-v1` Dapr patch takes the canonical
branch using orchestration UTC time and one deterministic `context.NewGuid()`.
The same recorded history therefore uses the same ID for all activities and its
result. An unpatched history retains its original GUID branch. Workflows using
an explicit historical instance ID keep it verbatim, including older prefixed
IDs. Source claim-checks continue to resolve by the original workflow reference.
A registered failed retry returns the verified original output from its durable
retry lineage before making any independent issuance decision.

Before enabling changed REST token and Server CloudEvent derivation for
ordinary ingress, drain old writers and accepted-but-unscheduled work and
complete the approved pre-release reset. Keep ordinary writers and all REST
token retries paused until the reset is complete and the new derivation is
enabled, including retries of work already scheduled under the old derivation.
The reset preserves erasure tombstones and refuses retired origins.
[Pipeline cutover procedure](../operations/pipeline-persistence.md#unit-issuance-authority-and-one-controlled-writer-cutover)

Changing an entry point includes reviewing every retry, re-ingestion, bulk, directory,
event, annotation, command/projection, and adapter path that can reach it. A path that
preserves `PayloadReference` but drops `WorkflowConfiguration` is incomplete.

## Work admission and provider timers

Before requesting an ingestion slot, a producer obtains a one-use claim ID
from the tenant quota actor. Preparation reserves no capacity. The actor
retains at most 1,024 unused IDs. Redemption and cancellation consume the ID
in the serialized actor turn. If the reservation reply is lost, the caller
can surrender exactly its own claim, including when cancellation arrives
before redemption. Both calls share the original admission deadline.
Confirmed or ambiguous dispatch still protects the deployment fence.
These calls run outside the orchestrator. After claim-check, a top-level
ingestion with a quota reservation carries its opaque `AdmissionFence` into
Dapr history. The start activity and a resume observing the same running
workflow can confirm this exact reservation if the producer stops before
acknowledging dispatch. A replaced fence fails closed. Historical workflows
and direct children have no fence and retain the original activity sequence.

New ingestion histories use the `memories-ingestion-work-admission-v1` patch
before projection side effects. Older histories keep the original activity
sequence. The start activity reads and updates Dapr quota owners using the
workflow's tenant and instance references. A cached activity input cannot prove
that a fence still holds. Each attempt uses the current tenant-owned state and
fails if the reference no longer belongs to the workflow. The workflow waits
for capacity by using its own durable timer, not a blocking activity or a host
configuration read. Consistency repair histories patched with
`memories-consistency-repair-admission-batch-v1` coalesce each repair batch's
waiting reservations through `StartAdmittedWorkBatchActivity`, one shared
durable timer per poll tick, and batched terminal fence releases through
`CompleteAdmittedWorkBatchActivity` while retaining the earlier
`memories-consistency-repair-admission-v1` per-unit sequence for existing
histories. The workflow status reconciler observes the exact tenant-owned terminal
workflow before releasing its fenced reservation.

A provider failure with a recorded absolute UTC deadline takes the absolute
timer path. Earlier activity failures already persisted a relative-seconds
marker and must keep the original relative timer decision on replay. The
workflow parses only the recorded failure details and uses workflow context
time. Before replacing or retiring those branches, verify replay against both
forms.

## Natural-language description failures

For event sources, a model-unavailable failure from
`GenerateNaturalLanguageDescriptionActivity` queues the unit for natural-language
retry through `QueueNaturalLanguageEmbeddingRetryActivity` and completes with NL
status `Queued`. Dapr delivers activity failures as `WorkflowTaskFailedException`,
not as the original exception. The workflow treats the wrapped failure as
model-unavailable only when `FailureDetails.ErrorType` ordinally equals the
`NaturalLanguageDescriptionUnavailableException` full type name, or when
`IsCausedBy<NaturalLanguageDescriptionUnavailableException>()` matches. No other
wrapped error type is caught.

The wrapped branch is gated by the `memories-nl-description-unavailable-wrapped-retry-v1`
patch. The workflow checks the patch only after the error type matches, so the patch
is recorded only on that failure path. New failures take the queue branch. Unpatched
histories that already recorded the legacy outcome keep it on replay: the wrapped
failure propagates to the existing failure and compensation path. The raw
`NaturalLanguageDescriptionUnavailableException` catch is unchanged and is not gated.
This legacy/patched split was verified against Dapr.Workflow 1.19.1 `IsPatched`
semantics (true when the patch is in history or the code is not replaying at the
failure event). Re-verify the split against both history forms before upgrading the
SDK or retiring the patch.

## Orchestrator and activity boundary

Durable orchestrator code can replay from the beginning. Keep its control flow a pure
function of serialized input and workflow history:

- do not inject/read `IOptions`, option snapshots, process-global retry builders, or
  mutable static configuration;
- do not perform network, filesystem, actor, provider, Redis, Dapr state, or other I/O
  directly; call an activity;
- do not use `DateTime.UtcNow`, `DateTimeOffset.UtcNow`, `Guid.NewGuid`, `Random`, or
  thread timing; use deterministic workflow-context time/ID/timer APIs;
- do not move provider-rate feedback, payload/state cleanup, index writes, secret
  resolution, or other side effects out of activities;
- use a replay-safe logger and serialized trace context; do not capture ambient
  `Activity.Current` or start spans from orchestration.

Activities may read current external state and options where the product contract
intends activity-time behavior. Any value that changes orchestration branches, retry
schedules, or durable child input must instead be captured before scheduling.

## Defaults and JSON compatibility

Legacy serialized `IngestionInput` values can omit `workflowConfiguration`. A null
configuration deterministically falls back to new contract defaults:

| Decision | Legacy/default value |
|----------|----------------------|
| Activity max attempts | `5` |
| First retry interval | `2` seconds |
| Backoff coefficient | `1.5` |
| Maximum retry interval | `300` seconds |
| Persist generated natural-language description in metadata | `false` |

Keep `IngestionInput`, `ProjectionRevision`, `IngestionWorkflowConfiguration`,
`IngestionActivityRetryConfiguration`, `WorkflowActivityRetryPolicy`, and
`NaturalLanguageWorkflowOptions` registered in `MemoriesJsonContext`. New durable
nested contract types need source-generation registration and round-trip/legacy JSON
tests. Preserve camel-case wire names and default-initialized collections so missing
legacy properties do not introduce null or comparer drift.

## Required guards and their limits

Build the Server and Contracts test projects when their Debug test executables are
not current, then run:

```bash
DiffEngine_Disabled=true dotnet exec tests/Hexalith.Memories.Server.Tests/bin/Debug/net11.0/Hexalith.Memories.Server.Tests.dll \
  -class Hexalith.Memories.Server.Tests.Architecture.IngestionWorkflowDeterminismGuardTests \
  -class Hexalith.Memories.Server.Tests.Architecture.CaseAndMemoryUnitIdIssuanceTests \
  -class Hexalith.Memories.Server.Tests.Endpoints.V1IngestionEventStoreAcceptanceTests \
  -class Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedMemoryUnitProjectionReaderTests \
  -class Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests \
  -class Hexalith.Memories.Server.Tests.Workflows.IngestionWorkflowDualEmbeddingTests \
  -class Hexalith.Memories.Server.Tests.Admission.WorkAdmissionQuotaTests \
  -class Hexalith.Memories.Server.Tests.Ingestion.DaprIngestionWorkflowSchedulerTests \
  -class Hexalith.Memories.Server.Tests.Ingestion.IngestionPayloadClaimCheckTests \
  -class Hexalith.Memories.Server.Tests.Cases.CaseServiceTests \
  -class Hexalith.Memories.Server.Tests.Workflows.AnnotationProjectionWorkflowTests \
  -class Hexalith.Memories.Server.Tests.Workflows.IngestionWorkflowTests \
  -class Hexalith.Memories.Server.Tests.EventStoreIntegration.EventIngestionWorkflowSchedulerAdapterTests \
  -parallel none -noLogo

dotnet exec tests/Hexalith.Memories.Contracts.Tests/bin/Debug/net11.0/Hexalith.Memories.Contracts.Tests.dll \
  -class Hexalith.Memories.Contracts.Tests.V1.WireContractRegisterTests \
  -class Hexalith.Memories.Contracts.Tests.V1.IngestionInputSerializationTests \
  -parallel none -noLogo
```

The source guards reject the known mutable snapshot types and ambient trace capture,
inventory every supported Server start exactly once, and bind each reviewed exception
to its capture/claim-check data flow. The matcher recognizes a direct
`ScheduleNewWorkflowAsync` or `CallChildWorkflowAsync<T>` invocation when its first
argument is positional or named `workflowName:` and uses an unqualified or qualified
compile-time `nameof(...IngestionWorkflow)` form, or the exact `"IngestionWorkflow"`
literal. Whitespace, multiline variants, and child calls with a balanced one-level
nested generic result type are supported. API identifiers and workflow-name expressions
must end at their real token boundaries. The scanner lexically masks actual comments,
character literals, and non-workflow string text so invocation-shaped prose is not
inventoried and comment markers inside strings cannot hide a following real start;
executable interpolation holes remain visible to the inventory.

This remains a targeted textual guard, not a C# semantic analyzer. It does not resolve
dynamic or indirect workflow names, constants/aliases, reflection, or wrapper methods,
and conditional-compilation blocks are deliberately ignored rather than evaluated.
It also does not recognize every new static, clock, random source, I/O API, or generic
shape deeper than the documented balanced matcher. Code review must apply the boundary
rules above and extend the guard whenever a new path or mutable dependency is
introduced; weakening the matcher or adding a direct/child exception requires explicit
review.

## New entry-point review checklist

- [ ] Uses `IIngestionWorkflowScheduler`, or documents why a direct/child path is
  necessary.
- [ ] Captures configuration outside orchestration and before Dapr scheduling.
- [ ] Preserves configuration, trace context, and source reference through `with`
  copies, payload slimming, parent inputs, and child inputs.
- [ ] Adds source-generated JSON metadata plus current and legacy round-trip coverage
  for any new durable fields/types.
- [ ] Keeps all I/O, provider, actor, state, secret, and cleanup work in activities.
- [ ] Uses workflow-context time, IDs, and timers and replay-safe logging.
- [ ] Extends scheduling/determinism guards if the new shape is not already inspected.
- [ ] Runs the required guard and serialization lanes above.

## Authoritative sources

- [`DaprIngestionWorkflowScheduler`](../../src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs)
- [`IngestionWorkflowConfigurationCapture`](../../src/Hexalith.Memories.Server/Ingestion/IngestionWorkflowConfigurationCapture.cs)
- [`IngestionWorkflow`](../../src/Hexalith.Memories.Server/Workflows/IngestionWorkflow.cs)
- [`MemoriesJsonContext`](../../src/Hexalith.Memories.Contracts/V1/MemoriesJsonContext.cs)
