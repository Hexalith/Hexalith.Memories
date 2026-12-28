// <copyright file="GetTenantRegistryActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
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
        if (input.InitiationEvidence is not { } evidence || evidence.BoundTenantId != input.TenantId
            || input.WorkflowInstanceId != context.InstanceId || string.IsNullOrWhiteSpace(context.InstanceId)
            || !TenantRegistryService.IsDeletionWorkflowForTenant(input.TenantId, context.InstanceId))
        {
            throw new InvalidOperationException("Deletion authority mismatch.");
        }

        TenantRegistryEntry? entry = await _registry.GetTenantEntryForProvisioningAsync(
            input.TenantId, CancellationToken.None).ConfigureAwait(false);
        if (entry is null || entry.Tenant.Id != input.TenantId || entry.Tenant.Status != TenantStatus.Deleting
            || entry.WorkflowInstanceId != context.InstanceId || entry.DeletionEvidence != evidence
            || (entry.ProvisioningAttemptId is not null && entry.DeletionWorkflowInstanceId != context.InstanceId))
        {
            throw new InvalidOperationException("Deletion authority mismatch.");
        }

        return entry.Tenant;
    }
}
