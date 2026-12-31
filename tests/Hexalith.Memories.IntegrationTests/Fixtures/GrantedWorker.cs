// <copyright file="GrantedWorker.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Supplies a bounded worker grant to adapter tests that do not host the Dapr identity channel.</summary>
internal sealed class GrantedWorker(Func<string, bool>? permits = null) : IBackgroundTenantAuthority
{
    /// <summary>Gets the test key ring for inspecting scheduled evidence.</summary>
    internal IDataProtectionProvider Keys { get; } = new EphemeralDataProtectionProvider();

    /// <inheritdoc/>
    public Task<BackgroundTenantLease?> AcquireAsync(string tenantId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return Task.FromResult(permits?.Invoke(tenantId) == false ? null : new BackgroundTenantLease(
            "fixture-worker", new(tenantId, "system:worker", null, now.AddMinutes(1), now, now),
            TimeProvider.System, Keys, new CancellationTokenSource(TimeSpan.FromMinutes(1)), cancellationToken));
    }
}
