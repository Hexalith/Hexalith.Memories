// <copyright file="VerifyTenantProvisioningGrantActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;

using Hexalith.Memories.Server.Tenants;

/// <summary>Reads and verifies the grant for the current provisioning attempt.</summary>
/// <param name="registry">The durable tenant registry.</param>
internal sealed class VerifyTenantProvisioningGrantActivity(TenantRegistryService registry)
    : WorkflowActivity<TenantProvisioningGrantInput, bool>
{
    /// <inheritdoc />
    public override async Task<bool> RunAsync(WorkflowActivityContext context, TenantProvisioningGrantInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        input.RequireWorkflowOwner(context);
        await registry.VerifyProvisioningGrantAsync(
            input.TenantId, context.InstanceId, input.InitiatingPrincipal, CancellationToken.None).ConfigureAwait(false);
        return true;
    }
}
