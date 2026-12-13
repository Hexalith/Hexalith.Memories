# Story 34.44 · Operator authority for tenant provisioning

Commit `556d89c81809878f610944c2802714836639e3a3` · [Story 34.44 plan](../tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-to-start-tenant-provisioning-plan.md#intent)

**Review complete · 7 of 7 accepted**

## Block 1 · Intent

- [x] Accepted · Unchanged during review

> As an operator,
> I want tenant provisioning to start only under an authenticated operator principal bound to one tenant,
> So that no ordinary caller or service can create a tenant or its grants.

From [ticket 34.44](../tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/tickets.toml#L187). The [plan’s last scenario](../tickets/epic-keep-tenant-memory-durable-and-isolated/tickets/story-require-operator-authority-to-start-tenant-provisioning-plan.md#L70) follows the same owner through an interrupted backend write.

## Block 2 · Broad strokes

- [x] Accepted · Unchanged during review

1. [Provisioning POST](../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L149) checks the operator before parsing the body and binds one tenant to a new workflow.
2. [Tenant aggregate](../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L19) decides which attempt owns the tenant.
3. [Tenant registry](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L102) checks the committed receipt before writing the Dapr row and index together.
4. [Mutation admission](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs#L19) reserves a single backend write for that tenant.
5. [Provisioning workflow](../../../src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs#L260) resumes the pending step after an interruption.

## Block 3 · Who owns the tenant after a lost reply?

- [x] Accepted · Unchanged during review

A `202` gives the caller a workflow ID. EventStore decides who owns registration, and the Dapr registry records that decision only after checking the receipt. If EventStore committed attempt A but the reply vanished, A can recover its receipt without emitting a second registration event.

- [Workflow input](../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L212) binds the authorized operator, identity, revision and tenant. [Initialization](../../../src/Hexalith.Memories.Server/Activities/Tenants/InitializeTenantRegistryActivity.cs#L38) checks the independent tenant binding and actual Dapr instance.
- [Domain adapter](../../../src/Hexalith.Memories.DomainService/MemoriesTenantAggregateAdapter.cs#L45) matches the operator to both the envelope user and the actor verified by the gateway.
- [First registration and replay](../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L34) return the committed owner. The [gateway client](../../../src/Hexalith.Memories.Server/EventStoreIntegration/EventStoreMemoriesCommandStore.cs#L92) distinguishes a missing result from an explicit refusal.
- [Receipt check](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L114) precedes the [Dapr transaction](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L154). Repairing a missing index entry preserves any in-flight mutation and pending terminal status.
- [Interrupted registration example](../../../tests/Hexalith.Memories.Server.Tests/Tenants/TenantRegistryServiceTests.cs#L125) follows A and a competing caller across that gap.

## Block 4 · Which retry can replace a failed attempt?

- [x] Accepted · Unchanged during review

Suppose A fails and two requests, B and C, both name A as their predecessor. Once EventStore accepts B, C has an obsolete predecessor, even if its registry read still showed A. A late status update or backend activity from A can no longer act for B.

- [Retry request](../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L216) checks the currently authorized human against the original principal and issuer/subject fingerprint. It carries forward A’s registration revision and captures A’s attempt ID.
- [Registry checks](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L829) require a retryable failure, an exact predecessor and no pending write or terminal status. [EventStore](../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L63) resolves races after that read.
- [Terminal ownership](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L856) uses the retained provisioning attempt ID even after the active workflow field clears. [Deletion failures](../../../src/Hexalith.Memories.EventStore/Domain/Aggregates/MemoriesTenantAggregate.cs#L205) do not grant a provisioning retry.
- [Competing retries](../../../tests/Hexalith.Memories.EventStore.Tests/Domain/AggregateCommandHandlerTests.cs#L194) and [late backend deliveries](../../../tests/Hexalith.Memories.Server.Tests/Activities/Tenants/ProvisioningActivityOwnershipTests.cs#L34) illustrate both checks.

## Block 5 · What if a Redis or FalkorDB write is already running?

- [x] Accepted · Unchanged during review

Checking the owner before a write leaves time for another worker to take over while the write is still running. Each create or cleanup activity therefore reserves a unique token on the tenant’s Dapr row before touching the backend. A timeout leaves the token in place and blocks handoff for that tenant.

- [Admission](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs#L26) reads the current owner with strong consistency. The [conditional write](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs#L149) succeeds only if the row’s version still matches.
- [Activity wrapper](../../../src/Hexalith.Memories.Server/Activities/Tenants/ProvisioningActivityOwnership.cs#L28) releases the exact token on success or a definitive failure. [Read-only verification](../../../src/Hexalith.Memories.Server/Activities/Tenants/VerifyTenantActivity.cs#L49) checks ownership separately.
- [Compensation](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs#L34) blocks delayed creates. [Recording terminal intent](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.cs#L279) closes admission to new writes and preserves the outstanding token. The terminal command waits until the token clears.
- [Paused write example](../../../tests/Hexalith.Memories.Server.Tests/Activities/Tenants/TenantProvisioningMutationTests.cs#L37) follows a duplicate, a successor and an independent tenant while the first write is paused.

## Block 6 · How does the original workflow recover?

- [x] Accepted · Unchanged during review

If the only uncertainty is whether a registry update finished, the workflow retries that update. If a backend command might still take effect, an authorized Dapr manager must first establish that the worker and queued commands have stopped and reconcile the tenant’s actual resources. The original workflow then resumes the blocked cleanup or terminal update.

- [Projection wait](../../../src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs#L286) accepts `RetryTenantProvisioningProjection` with the exact phase and round after dependencies recover. [Activation](../../../src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs#L231) is outside the cleanup path so a lost status write leaves verified resources intact.
- [Backend reconciliation](../../../src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs#L325) waits for `ReconcileTenantProvisioningMutation` on the same instance with the exact phase, round and token. [The runbook](../../../docs/operations/tenant-onboarding-offboarding.md#L217) describes how to verify quiescence and inspect partial effects. Leave the slot held if the outcome is still uncertain.
- [Signal comparison](../../../src/Hexalith.Memories.Server/Workflows/TenantProvisioningWorkflow.cs#L343) discards stale markers. [The activity](../../../src/Hexalith.Memories.Server/Activities/Tenants/ReconcileTenantProvisioningMutationActivity.cs#L18) checks the real workflow instance and [the registry](../../../src/Hexalith.Memories.Server/Tenants/TenantRegistryService.Provisioning.cs#L89) checks the owner, pending phase and token before clearing it.
- [Uncertain graph example](../../../tests/Hexalith.Memories.Server.Tests/Workflows/TenantProvisioningWorkflowTests.cs#L373) resumes pending index cleanup. [Dapr dispatch example](../../../tests/Hexalith.Memories.IntegrationTests/Tenants/TenantProvisioningIntegrationTests.cs#L151) starts with a seeded token and reads the persisted row before and after the event.

## Block 7 · Periphery

- [x] Accepted · Unchanged during review

- [Startup refusal](../../../src/Hexalith.Memories.Server/EventStoreIntegration/RoutedTenantProvisioningStartupService.cs#L20) warns once per distinct routed tenant without scheduling work.
- [Operator status access](../../../src/Hexalith.Memories.Server/Endpoints/TenantLifecycleEndpoints.cs#L663) limits a currently authorized operator to the exact run they initiated.
- [Wire contract](../../../src/Hexalith.Memories.Contracts/V1/WireContractRegister.json#L223) defines the operator status response.
- [Stored registry fields](../../../src/Hexalith.Memories.Server/Serialization/StoredTenantRegistryEntry.cs#L18) omit absent values for older records.
- [Workflow registration](../../../src/Hexalith.Memories.Server/Hosting/MemoriesWorkflowRegistration.cs#L109) registers the reconciliation activity.
- [Rollout procedure](../../../docs/operations/route-surface.md#L115) requires draining legacy workflows before deployment.
