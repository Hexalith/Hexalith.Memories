// <copyright file="ProvisioningActivityOwnership.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Tenants;

using StackExchange.Redis;

/// <summary>Checks that a provisioning activity delivery still owns its tenant's active attempt.</summary>
internal static class ProvisioningActivityOwnership
{
    /// <summary>Runs a backend mutation under an exact registry slot and releases only on a definitive outcome.</summary>
    internal static async Task<bool> ExecuteMutationAsync(
        TenantRegistryService registry,
        WorkflowActivityContext context,
        TenantProvisioningInput input,
        Func<Task> mutate,
        bool isCompensation = false)
    {
        ArgumentNullException.ThrowIfNull(input);
        string instanceId = RequireIdentity(context, input.TenantId);
        string token = await registry.AcquireProvisioningMutationAsync(input.TenantId, instanceId, isCompensation, ActivityAuthority.Token)
            .ConfigureAwait(false);
        async Task ReleaseAsync()
        {
            using var settlement = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await registry.ReleaseProvisioningMutationAsync(input.TenantId, instanceId, token, settlement.Token)
                .ConfigureAwait(false);
        }

        try
        {
            ActivityAuthority.Checkpoint();
            await mutate().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is DefinitiveProvisioningFailureException or RedisServerException
            || ActivityAuthority.IsCheckpointFailure(ex))
        {
            // Release only between commands or on a definite backend response.
            await ReleaseAsync().ConfigureAwait(false);
            throw;
        }

        await ReleaseAsync().ConfigureAwait(false);
        return true;
    }

    /// <summary>Reads the durable registry before a provisioning activity accesses a backend.</summary>
    internal static async Task RequireCurrentAttemptAsync(
        TenantRegistryService registry,
        WorkflowActivityContext context,
        string tenantId)
    {
        string instanceId = RequireIdentity(context, tenantId);
        TenantRegistryEntry? entry = await registry.GetTenantEntryForProvisioningAsync(tenantId, ActivityAuthority.Token)
            .ConfigureAwait(false);
        if (!TenantRegistryService.OwnsProvisioningAttempt(entry, tenantId, instanceId))
        {
            throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
        }
    }

    private static string RequireIdentity(WorkflowActivityContext context, string tenantId)
    {
        ArgumentNullException.ThrowIfNull(context);
        string instanceId = context.InstanceId;
        if (string.IsNullOrWhiteSpace(instanceId) || string.IsNullOrWhiteSpace(tenantId))
        {
            throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
        }

        return instanceId;
    }
}
