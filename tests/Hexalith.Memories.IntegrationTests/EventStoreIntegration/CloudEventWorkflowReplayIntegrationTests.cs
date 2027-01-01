// <copyright file="CloudEventWorkflowReplayIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.EventStoreIntegration;

using System.Text.Json;

using Dapr.Workflow;
using Dapr.Workflow.Client;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.AspNetCore.DataProtection;

using Shouldly;

using StackExchange.Redis;

/// <summary>Exercises standalone CloudEvent scheduling and durable ID issuance against the live workflow runtime.</summary>
/// <param name="worker">The enrolled worker and its tenant grants.</param>
[Collection(nameof(GrantedWorkerCollection))]
[Trait("Category", "Integration")]
public sealed class CloudEventWorkflowReplayIntegrationTests(GrantedWorkerFixture worker)
{
    private static readonly TimeSpan WorkflowTimeout = TimeSpan.FromMinutes(3);

    /// <summary>Compares the ID recorded before extraction with the final indexed output after durable replay.</summary>
    [Fact]
    public async Task DirectCloudEventWorkflowRetainsTheIssuedUnitAcrossHistoryReplay()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(WorkflowTimeout);
        CancellationToken token = deadline.Token;
        string tenant = $"tenant-replay-{Guid.NewGuid():N}";
        AspireIngestionPipelineFixture fixture = worker.Pipeline;
        var driver = new IngestionIntegrationTestDriver(fixture);
        string caseId = await driver.CreateTenantAndCaseAsync(tenant, cancellationToken: token);
        await driver.WaitForCaseProjectionAsync(tenant, caseId, token);

        string eventId = $"replay-event-{Guid.NewGuid():N}";
        using var json = JsonDocument.Parse(EventIngestionPipelineIntegrationTests.BuildCloudEvent(fixture.EventStoreMappedSourcePrefix, eventId, "replay-case", "replay-check"));
        CloudEventEnvelope envelope = CloudEventEnvelopeParser.Parse(json.RootElement);
        IngestionInput input = CloudEventToIngestionInputMapper.Map(envelope, new(tenant, caseId, "Claims")) with { SourceInventoryTracked = true };
        string instanceId = EventStoreDedupKey.Build(tenant, caseId, eventId);
        // The standalone scheduler calls Dapr directly, outside the Server's HTTP capture decorator.
        var binding = new WorkflowBinding(tenant, AspireIngestionPipelineFixture.WorkerPrincipal, fixture.TrustedReceiverAppId);
        input = input with
        {
            WorkflowAuthority = binding.Seal(fixture.WorkflowKeys, DaprEventIngestionWorkflowScheduler.DefaultWorkflowName, instanceId),
        };
        var inventory = new SourceInventoryStore(fixture.RedisConnection,
            new QueryCursorCodec(new EphemeralDataProtectionProvider(), "canonical-replay"));
        await inventory.AdmitAsync(instanceId, input, token);
        await inventory.SetSchedulingAsync(tenant, input.SourceUri, instanceId, "Scheduling", token);

        await using DaprWorkflowClient workflows = fixture.CreateWorkflowClient();
        var scheduler = new DaprEventIngestionWorkflowScheduler(workflows);
        (await scheduler.ScheduleAsync(instanceId, input, token)).ShouldBe(instanceId);
        await inventory.SetSchedulingAsync(tenant, input.SourceUri, instanceId, "Scheduled", token);
        WorkflowState completed = await workflows.WaitForWorkflowCompletionAsync(instanceId, getInputsAndOutputs: true, token);
        completed.RuntimeStatus.ShouldBe(WorkflowRuntimeStatus.Completed, completed.FailureDetails?.ErrorMessage);
        IngestionResult output = completed.ReadOutputAs<IngestionResult>().ShouldNotBeNull();
        output.Status.ShouldBe(MemoryUnitStatus.Indexed);
        CaseAndMemoryUnitIdentifierValidator.IsValid(output.MemoryUnitId).ShouldBeTrue();

        var history = await workflows.GetInstanceHistoryAsync(instanceId, token);
        history.Count(item => item.EventType == WorkflowHistoryEventType.OrchestratorStarted).ShouldBeGreaterThan(1);
        SourceInventoryPage persisted = await inventory.ReadAsync(tenant, input.SourceUri, null, 10, token);
        SourceInventoryEntry producer = persisted.Entries.ShouldHaveSingleItem();
        producer.CandidateMemoryUnitId.ShouldBe(output.MemoryUnitId);
        producer.MemoryUnitId.ShouldBe(output.MemoryUnitId);
        IDatabase redis = fixture.RedisConnection.GetDatabase();
        (await redis.StringGetAsync(DedupKeyBuilder.BuildKey(tenant, caseId, input.SourceUri))).ToString().ShouldBe(output.MemoryUnitId);
        (await redis.KeyExistsAsync($"{tenant}:mu:{output.MemoryUnitId}")).ShouldBeTrue();
    }
}
