// <copyright file="IPubSubDeliveryAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>Authorizes the tenant of the current authenticated delivery before any tenant effects.</summary>
public interface IPubSubDeliveryAdmission
{
    /// <summary>Resolves the channel and checks declarations and workload admission.</summary>
    /// <param name="declaredTenantId">The optional, validated envelope tenant declaration.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The admitted tenant or a sanitized delivery disposition.</returns>
    Task<PubSubDeliveryAdmissionResult> AdmitAsync(string? declaredTenantId, CancellationToken cancellationToken);
}
