// <copyright file="IBackgroundTenantAuthority.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

/// <summary>Admits a single unit of work for the authenticated local worker.</summary>
public interface IBackgroundTenantAuthority
{
    /// <summary>Returns a fresh, bounded grant for this exact candidate or null on denial.</summary>
    Task<BackgroundTenantLease?> AcquireAsync(string tenantId, CancellationToken cancellationToken);
}
