// <copyright file="VerifyTenantProvisioningGrantActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Tenants;

/// <summary>Reads and verifies the grant for the current provisioning attempt.</summary>
/// <param name="registry">The durable tenant registry.</param>
/// <param name="trustedAdmission">The admission gate for a qualified local worker.</param>
internal sealed class VerifyTenantProvisioningGrantActivity(
    TenantRegistryService registry,
    TrustedInternalProvisioningAdmission? trustedAdmission = null)
    : WorkflowActivity<TenantProvisioningGrantInput, bool>
{
    /// <inheritdoc />
    public override async Task<bool> RunAsync(WorkflowActivityContext context, TenantProvisioningGrantInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if ((trustedAdmission?.IsEnrolled == true || input.VerificationProof is not null)
            && (trustedAdmission is null
                || !await trustedAdmission.IsDispatchAuthorizedAsync(input, context.InstanceId).ConfigureAwait(false)))
        {
            throw new InvalidOperationException("OPERATOR_FORBIDDEN");
        }

        input.RequireWorkflowOwner(context);
        await registry.VerifyProvisioningGrantAsync(
            input.TenantId, context.InstanceId, input.InitiatingPrincipal, ActivityAuthority.Token).ConfigureAwait(false);
        return true;
    }
}
