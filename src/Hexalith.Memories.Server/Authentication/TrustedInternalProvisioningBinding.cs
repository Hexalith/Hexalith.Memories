// <copyright file="TrustedInternalProvisioningBinding.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Server-sealed scope for the enrolled provisioning grant verification activity.</summary>
/// <param name="AppId">The authenticated local worker.</param>
/// <param name="TenantId">The one tenant in the authenticated start.</param>
/// <param name="InstanceId">The owning workflow instance.</param>
/// <param name="InitiatingPrincipal">The human operator recorded at registration.</param>
internal sealed record TrustedInternalProvisioningBinding(
    string AppId, string TenantId, string InstanceId, string InitiatingPrincipal)
{
    private const string Purpose = "Hexalith.Memories.TrustedInternal.VerifyTenantProvisioningGrant.v1";

    /// <summary>Protects the exact operation, tenant, worker and instance at Server initiation.</summary>
    internal string Seal(IDataProtectionProvider provider)
        => provider.CreateProtector(Purpose).Protect(Payload());

    /// <summary>Checks the seal against the authenticated local worker and runtime-owned instance.</summary>
    internal bool IsSealed(string? seal, IDataProtectionProvider provider)
    {
        if (string.IsNullOrEmpty(seal))
        {
            return false;
        }

        try
        {
            return provider.CreateProtector(Purpose).Unprotect(seal) == Payload();
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private string Payload() => JsonSerializer.Serialize(new
    {
        Operation = OperatorLifecycleOperation.TenantVerification,
        Activity = nameof(VerifyTenantProvisioningGrantActivity),
        Binding = this,
    });
}
