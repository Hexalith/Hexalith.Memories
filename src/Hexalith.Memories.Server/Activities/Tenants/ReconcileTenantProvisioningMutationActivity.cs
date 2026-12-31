// <copyright file="ReconcileTenantProvisioningMutationActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Server.Tenants;

/// <summary>Inspects or reconciles a provisioning mutation for the exact pending operation.</summary>
/// <param name="registry">The durable tenant registry.</param>
internal sealed class ReconcileTenantProvisioningMutationActivity(TenantRegistryService registry)
    : WorkflowActivity<ReconcileTenantProvisioningMutationInput, string?>
{
    /// <inheritdoc/>
    public override Task<string?> RunAsync(WorkflowActivityContext context, ReconcileTenantProvisioningMutationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.WorkflowInstanceId) || input.WorkflowInstanceId != context.InstanceId)
        {
            throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
        }

        return registry.ReconcileProvisioningMutationAsync(
            input.TenantId, context.InstanceId, input.InitiatingPrincipal, input.TerminalStatus, input.MutationToken, ActivityAuthority.Token);
    }
}
