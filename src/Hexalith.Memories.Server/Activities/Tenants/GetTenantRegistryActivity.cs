// <copyright file="GetTenantRegistryActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Tenants;

/// <summary>DAPR Workflow activity that retrieves tenant info from the registry.</summary>
public sealed class GetTenantRegistryActivity : WorkflowActivity<TenantDeletionInput, TenantInfo?>
{
    private readonly TenantRegistryService _registry;

    /// <summary>Initializes a new instance of the <see cref="GetTenantRegistryActivity"/> class.</summary>
    /// <param name="registry">The tenant registry service.</param>
    public GetTenantRegistryActivity(TenantRegistryService registry)
    {
        _registry = registry;
    }

    /// <inheritdoc/>
    public override async Task<TenantInfo?> RunAsync(WorkflowActivityContext context, TenantDeletionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.InitiationEvidence is not { } evidence
            || !MemoriesTenantAggregate.IsDeletionEvidenceValid(input.TenantId, evidence)
            || input.WorkflowInstanceId != context.InstanceId || string.IsNullOrWhiteSpace(context.InstanceId)
            || !TenantRegistryService.IsDeletionWorkflowForTenant(input.TenantId, context.InstanceId))
        {
            throw new InvalidOperationException("Deletion authority mismatch.");
        }

        // Return null for deterministic claim loss or mismatch so TenantDeletionWorkflow fails immediately
        // without exhausting transient activity retries. RequireClaimAsync remains throwing for AuthorizedActivity.
        TenantRegistryEntry? entry = await _registry.GetTenantEntryForProvisioningAsync(
            input.TenantId, context.CancellationToken).ConfigureAwait(false);
        return TenantRegistryService.MatchesDeletionClaim(entry, context.InstanceId, input)
            ? entry!.Tenant
            : null;
    }

    /// <summary>Requires the same deletion claim before every destructive activity.</summary>
    internal static async Task<TenantInfo> RequireClaimAsync(
        TenantRegistryService registry, string instanceId, TenantDeletionInput input, CancellationToken token)
    {
        TenantRegistryEntry? entry = await registry.GetTenantEntryForProvisioningAsync(input.TenantId, token).ConfigureAwait(false);
        return TenantRegistryService.RequireDeletionClaim(entry, instanceId, input);
    }
}
