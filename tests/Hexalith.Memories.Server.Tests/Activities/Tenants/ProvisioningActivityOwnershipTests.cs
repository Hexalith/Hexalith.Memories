// <copyright file="ProvisioningActivityOwnershipTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Activities.Tenants;

using Dapr.Client;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public sealed class ProvisioningActivityOwnershipTests
{
    [Theory]
    [InlineData(typeof(ProvisionRediSearchActivity))]
    [InlineData(typeof(ProvisionRedisVectorActivity))]
    [InlineData(typeof(ProvisionFalkorDbActivity))]
    [InlineData(typeof(VerifyTenantActivity))]
    [InlineData(typeof(DeleteRediSearchIndexActivity))]
    [InlineData(typeof(DeleteRedisVectorIndexActivity))]
    [InlineData(typeof(DeleteFalkorDbGraphActivity))]
    public async Task SupersededDelivery_DeniesBeforeBackendEvenWithCachedOwner(Type activityType)
    {
        string tenantId = ProvisioningActivityTestSetup.TenantId;
        string stateKey = $"tenant-registry-{tenantId}";
        TenantRegistryEntry previous = ProvisioningActivityTestSetup.CreateEntry(ProvisioningActivityTestSetup.InstanceId);
        TenantRegistryEntry current = ProvisioningActivityTestSetup.CreateEntry("provision-test-tenant-retry");
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", stateKey)
            .Returns((StoredTenantRegistryEntry)previous);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", stateKey, ConsistencyMode.Strong)
            .Returns((StoredTenantRegistryEntry)current);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", stateKey, ConsistencyMode.Strong)
            .Returns(((StoredTenantRegistryEntry)current, "etag"));
        var registry = new TenantRegistryService(daprClient, NullLogger<TenantRegistryService>.Instance);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        IConnectionMultiplexer falkorDb = Substitute.For<IConnectionMultiplexer>();

        using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(registry)
            .AddKeyedSingleton("redis", redis)
            .AddKeyedSingleton("falkordb", falkorDb)
            .BuildServiceProvider();
        var activity = (WorkflowActivity<TenantProvisioningInput, bool>)ActivatorUtilities.CreateInstance(services, activityType);
        WorkflowActivityContext context = ProvisioningActivityTestSetup.CreateContext();
        var input = new TenantProvisioningInput(tenantId, "Test tenant");

        (await registry.GetTenantForStatusGuardAsync(tenantId, CancellationToken.None)).ShouldBe(previous.Tenant);
        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
            () => activity.RunAsync(context, input));

        error.Message.ShouldBe("PROVISIONING_IDENTITY_MISMATCH");
        if (activityType == typeof(VerifyTenantActivity))
        {
            await daprClient.Received(1).GetStateAsync<StoredTenantRegistryEntry?>("statestore", stateKey, ConsistencyMode.Strong);
        }
        else
        {
            await daprClient.Received(1).GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", stateKey, ConsistencyMode.Strong);
        }
        redis.ReceivedCalls().ShouldBeEmpty();
        falkorDb.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("other-tenant", TenantStatus.Provisioning, ProvisioningActivityTestSetup.InstanceId, ProvisioningActivityTestSetup.InstanceId)]
    [InlineData(ProvisioningActivityTestSetup.TenantId, TenantStatus.Active, ProvisioningActivityTestSetup.InstanceId, ProvisioningActivityTestSetup.InstanceId)]
    [InlineData(ProvisioningActivityTestSetup.TenantId, TenantStatus.Deleting, ProvisioningActivityTestSetup.InstanceId, ProvisioningActivityTestSetup.InstanceId)]
    [InlineData(ProvisioningActivityTestSetup.TenantId, TenantStatus.Provisioning, "different-owner", ProvisioningActivityTestSetup.InstanceId)]
    [InlineData(ProvisioningActivityTestSetup.TenantId, TenantStatus.Provisioning, ProvisioningActivityTestSetup.InstanceId, "different-attempt")]
    [InlineData(ProvisioningActivityTestSetup.TenantId, TenantStatus.Provisioning, ProvisioningActivityTestSetup.InstanceId, null)]
    [InlineData(null, TenantStatus.Provisioning, null, null)]
    public async Task Compensation_RequiresExactCurrentProvisioningEntry(
        string? storedTenantId,
        TenantStatus storedStatus,
        string? storedWorkflowId,
        string? storedAttemptId)
    {
        string tenantId = ProvisioningActivityTestSetup.TenantId;
        StoredTenantRegistryEntry? stored = storedTenantId is null
            ? null
            : (StoredTenantRegistryEntry)new TenantRegistryEntry(
                new TenantInfo(storedTenantId, "Test tenant", storedStatus, DateTimeOffset.UtcNow),
                storedWorkflowId)
            {
                ProvisioningAttemptId = storedAttemptId,
            };
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{tenantId}", ConsistencyMode.Strong)
            .Returns((stored, "etag"));
        var registry = new TenantRegistryService(daprClient, NullLogger<TenantRegistryService>.Instance);
        IConnectionMultiplexer falkorDb = Substitute.For<IConnectionMultiplexer>();
        var activity = new DeleteFalkorDbGraphActivity(falkorDb, registry, NullLogger<DeleteFalkorDbGraphActivity>.Instance);

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
            () => activity.RunAsync(ProvisioningActivityTestSetup.CreateContext(), new TenantProvisioningInput(tenantId, "Test tenant")));

        error.Message.ShouldBe("PROVISIONING_IDENTITY_MISMATCH");
        falkorDb.ReceivedCalls().ShouldBeEmpty();
    }
}
