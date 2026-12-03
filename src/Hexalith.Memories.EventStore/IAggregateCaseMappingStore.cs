// <copyright file="IAggregateCaseMappingStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>Shared storage contract for the tenant+aggregateType → caseId routing map. A Redis-backed
/// implementation lets multiple server instances and post-restart processes converge on the same case ids
/// instead of relying on process-local memory.</summary>
public interface IAggregateCaseMappingStore
{
    Task<string?> GetCaseIdAsync(string tenantId, string aggregateType, CancellationToken cancellationToken);

    Task<long> GetAggregateCountAsync(string tenantId, CancellationToken cancellationToken);

    Task<bool> TryAcquireCreationLockAsync(string tenantId, string aggregateType, TimeSpan leaseTtl, CancellationToken cancellationToken);

    /// <summary>
    /// Signals the end of a case-creation attempt. A store that cannot prove current lease ownership
    /// at deletion time leaves the lease in place until its original TTL expires.
    /// </summary>
    /// <param name="tenantId">The routed tenant.</param>
    /// <param name="aggregateType">The routed aggregate type.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The completion of the release notification.</returns>
    Task ReleaseCreationLockAsync(string tenantId, string aggregateType, CancellationToken cancellationToken);

    Task<bool> TryStoreCaseIdAsync(string tenantId, string aggregateType, string caseId, CancellationToken cancellationToken);

    Task<long> DeleteCaseMappingsAsync(string tenantId, string caseId, CancellationToken cancellationToken);

    /// <summary>Deletes every aggregate→case mapping, index entry, and creation-lock key for a tenant
    /// (tenant-deletion purge; review D3 / ADR-IDA-001 cutover).</summary>
    Task DeleteAllTenantDataAsync(string tenantId, CancellationToken cancellationToken);
}
