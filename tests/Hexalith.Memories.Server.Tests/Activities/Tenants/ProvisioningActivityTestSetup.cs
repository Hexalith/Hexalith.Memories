// <copyright file="ProvisioningActivityTestSetup.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Activities.Tenants;

using Dapr.Client;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

/// <summary>Creates matched or stale workflow contexts and durable registry responses for provisioning tests.</summary>
internal static class ProvisioningActivityTestSetup
{
    /// <summary>Gets the tenant used by the resource activity tests.</summary>
    internal const string TenantId = "test-tenant";

    /// <summary>Gets the activity delivery's workflow instance.</summary>
    internal const string InstanceId = "provision-test-tenant-original";

    /// <summary>Creates a context and registry for a delivery that currently owns its tenant.</summary>
    internal static (TenantRegistryService Registry, WorkflowActivityContext Context) CreateOwnedAttempt()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        string stateKey = $"tenant-registry-{TenantId}";
        StoredTenantRegistryEntry stored = CreateEntry(InstanceId);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", stateKey, ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => stored);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", stateKey, ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (stored, "etag"));
        daprClient.TrySaveStateAsync("statestore", stateKey, Arg.Any<StoredTenantRegistryEntry>(), "etag",
            Arg.Is<StateOptions>(options => options.Concurrency == ConcurrencyMode.FirstWrite), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                stored = call.Arg<StoredTenantRegistryEntry>();
                return true;
            });

        return (new TenantRegistryService(daprClient, NullLogger<TenantRegistryService>.Instance), CreateContext());
    }

    /// <summary>Creates an activity delivery with the original instance identifier.</summary>
    internal static WorkflowActivityContext CreateContext()
    {
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(InstanceId);
        return context;
    }

    /// <summary>Creates the durable entry for a specified workflow instance.</summary>
    internal static TenantRegistryEntry CreateEntry(string instanceId)
        => new(new TenantInfo(TenantId, "Test tenant", TenantStatus.Provisioning, DateTimeOffset.UtcNow), instanceId)
        {
            ProvisioningAttemptId = instanceId,
        };
}
