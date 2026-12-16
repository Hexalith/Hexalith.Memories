// <copyright file="TrustedInternalAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;

/// <summary>Applies the shared workload gate to both HTTP and Dapr activity dispatch.</summary>
internal sealed class TrustedInternalAdmission(
    IOperatorIdentityArtifactLookup artifacts,
    CommittedTenantAdmissionReader tenants)
{
    /// <summary>Checks an authenticated workload against the allowlist and committed tenant evidence.</summary>
    internal async Task<TrustedInternalPrincipal?> AuthorizeAsync(
        string authenticatedAppId,
        string tenantId,
        string? delegatedSubject,
        TrustedInternalProvisioningBinding? provisioning,
        CancellationToken cancellationToken,
        long? requiredArtifactRevision = null)
    {
        OperatorArtifactLookupResult<WorkloadIdentityResolution> resolved =
            await artifacts.ResolveWorkloadAsync(authenticatedAppId, cancellationToken).ConfigureAwait(false);
        if (!resolved.Succeeded || resolved.Value is not { } workload || !string.Equals(workload.AppId, authenticatedAppId, StringComparison.Ordinal)
            || (requiredArtifactRevision is { } revision && workload.ArtifactRevision != revision))
        {
            return null;
        }

        CommittedTenantAdmissionState? tenant = await tenants.ReadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
        {
            return null;
        }

        if (provisioning is not null
            && provisioning.AppId == authenticatedAppId && provisioning.TenantId == tenantId
            && workload.AllowsLifecycleOperation(OperatorLifecycleOperation.TenantVerification)
            && tenant.Status == TenantStatus.Provisioning
            && provisioning.InstanceId == tenant.ProvisioningAttemptId
            && provisioning.InitiatingPrincipal == tenant.InitiatingPrincipal)
        {
            return new(tenantId, workload.CanonicalPrincipal, delegatedSubject);
        }

        return tenant.Status == TenantStatus.Active && tenant.GrantedAppIds.Contains(authenticatedAppId, StringComparer.Ordinal)
            ? new(tenantId, workload.CanonicalPrincipal, delegatedSubject)
            : null;
    }
}
