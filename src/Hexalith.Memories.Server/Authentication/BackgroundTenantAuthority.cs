// <copyright file="BackgroundTenantAuthority.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Authenticates the local Dapr identity before reading the committed tenant grant.</summary>
internal sealed partial class BackgroundTenantAuthority(
    TrustedInternalTransport transport,
    TrustedInternalAdmission admission,
    TimeProvider clock,
    IDataProtectionProvider protection,
    ILogger<BackgroundTenantAuthority> logger) : IBackgroundTenantAuthority
{
    /// <inheritdoc/>
    public async Task<BackgroundTenantLease?> AcquireAsync(string tenantId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (MemoriesTenantAggregate.IsCanonicalProvisioningTenant(tenantId)
                && await transport.AuthenticateLocalWorkerAsync(cancellationToken).ConfigureAwait(false) is { } worker
                && await admission.AuthorizeAsync(worker, tenantId, null, null, cancellationToken).ConfigureAwait(false) is { } principal
                && principal.TenantId == tenantId
                && principal.CanonicalPrincipal.StartsWith(OperatorIdentityArtifact.CanonicalSystemPrincipalPrefix, StringComparison.Ordinal)
                && AdmissionAuthorityFreshness.IsFresh(principal, clock, out _, out var remaining)
                && AdmissionAuthorityFreshness.TryCreateDeadline(remaining, clock, out var deadline))
            {
                return new(worker, principal, clock, protection, deadline, cancellationToken);
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException and not StackOverflowException)
        {
            // Neither discovery hints nor dependency messages are safe to log.
        }

        cancellationToken.ThrowIfCancellationRequested();
        LogRefused(logger);
        return null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Background tenant work refused. Worker identity or current tenant authority could not be verified.")]
    private static partial void LogRefused(ILogger logger);
}
