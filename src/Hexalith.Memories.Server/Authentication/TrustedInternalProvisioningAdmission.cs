// <copyright file="TrustedInternalProvisioningAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Server.Activities.Tenants;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Binds read-only provisioning verification to its authenticated start and local dispatch.</summary>
internal sealed class TrustedInternalProvisioningAdmission(
    TrustedInternalTransport transport,
    IDataProtectionProvider protection,
    TrustedInternalAdmission admission)
{
    /// <summary>Gets whether the local worker is explicitly enrolled for trusted verification.</summary>
    internal bool IsEnrolled => transport.IsEnrolled;

    /// <summary>Seals the tenant and workflow owner after the human operator has been authorized.</summary>
    internal async Task<string?> SealStartAsync(
        string tenantId, string instanceId, string initiatingPrincipal, CancellationToken cancellationToken)
    {
        string? worker = await transport.AuthenticateLocalWorkerAsync(cancellationToken).ConfigureAwait(false);
        return worker is null
            ? null
            : new TrustedInternalProvisioningBinding(worker, tenantId, instanceId, initiatingPrincipal).Seal(protection);
    }

    /// <summary>Uses the shared gate with an exception only when the runtime and sealed start agree.</summary>
    internal async Task<bool> IsDispatchAuthorizedAsync(TenantProvisioningGrantInput input, string runtimeInstanceId)
    {
        string? worker = await transport.AuthenticateLocalWorkerAsync(CancellationToken.None).ConfigureAwait(false);
        if (worker is null)
        {
            return false;
        }

        var binding = new TrustedInternalProvisioningBinding(worker, input.TenantId, runtimeInstanceId, input.InitiatingPrincipal);
        bool exceptionProven = input.WorkflowInstanceId == runtimeInstanceId
            && TenantProvisioningGrantInput.IsBoundToInstance(input.TenantId, runtimeInstanceId)
            && binding.IsSealed(input.VerificationProof, protection);
        TrustedInternalPrincipal? identity = await admission.AuthorizeAsync(
            worker, input.TenantId, null, exceptionProven ? binding : null,
            CancellationToken.None).ConfigureAwait(false);
        return identity is not null;
    }
}
