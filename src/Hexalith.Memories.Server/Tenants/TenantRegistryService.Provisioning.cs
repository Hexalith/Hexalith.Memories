// <copyright file="TenantRegistryService.Provisioning.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tenants;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Serialization;

public sealed partial class TenantRegistryService
{
    /// <summary>Indicates that a provisioning activity still owns a durable mutation slot.</summary>
    internal const string ProvisioningMutationBusy = "PROVISIONING_MUTATION_BUSY";

    /// <summary>Acquires the only backend mutation slot for the exact current provisioning attempt.</summary>
    internal async Task<string> AcquireProvisioningMutationAsync(
        string tenantId, string instanceId, bool isCompensation, CancellationToken ct)
    {
        string stateKey = GetTenantStateKey(tenantId);
        string token = Guid.NewGuid().ToString("N");
        for (int attempt = 0; attempt < MaxStatusUpdateRetries; attempt++)
        {
            (TenantRegistryEntry? entry, string etag) = await GetStoredEntryAndETagAsync(
                stateKey, ct, ConsistencyMode.Strong).ConfigureAwait(false);
            if (!OwnsProvisioningAttempt(entry, tenantId, instanceId) || entry.ProvisioningTerminalSeal is not null
                || (!isCompensation && entry.ProvisioningCompensationStarted == true))
            {
                throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
            }

            // Close create admission before reporting a busy slot to the compensation activity.
            if (isCompensation && entry.ProvisioningCompensationStarted != true && entry.ProvisioningMutationToken is not null
                && !await TryWriteProvisioningRowAsync(
                    stateKey, entry with { ProvisioningCompensationStarted = true }, etag, ct).ConfigureAwait(false))
            {
                continue;
            }

            RequireResolvedProvisioningMutation(entry);
            TenantRegistryEntry admittedEntry = entry with
            {
                ProvisioningMutationToken = token,
                ProvisioningCompensationStarted = isCompensation ? true : entry.ProvisioningCompensationStarted,
            };
            if (await TryWriteProvisioningRowAsync(stateKey, admittedEntry, etag, ct).ConfigureAwait(false))
            {
                return token;
            }
        }

        throw new TenantProvisioningProjectionException("Provisioning mutation admission could not be confirmed.");
    }

    /// <summary>Releases the exact admitted invocation after its outcome is definitive.</summary>
    internal async Task ReleaseProvisioningMutationAsync(string tenantId, string instanceId, string token, CancellationToken ct)
    {
        string stateKey = GetTenantStateKey(tenantId);
        for (int attempt = 0; attempt < MaxStatusUpdateRetries; attempt++)
        {
            (TenantRegistryEntry? entry, string etag) = await GetStoredEntryAndETagAsync(
                stateKey, ct, ConsistencyMode.Strong).ConfigureAwait(false);
            if (!OwnsProvisioningAttempt(entry, tenantId, instanceId) || entry.ProvisioningMutationToken != token)
            {
                break;
            }

            if (await TryWriteProvisioningRowAsync(
                stateKey, entry with { ProvisioningMutationToken = null }, etag, ct).ConfigureAwait(false))
            {
                return;
            }
        }

        throw new TenantProvisioningProjectionException("Provisioning mutation release could not be confirmed.");
    }

    /// <summary>Reads or reconciles the exact mutation blocking compensation or a recorded terminal transition.</summary>
    internal async Task<string?> ReconcileProvisioningMutationAsync(
        string tenantId, string instanceId, string initiatingPrincipal, TenantStatus? status, string? resolvedToken, CancellationToken ct)
    {
        string stateKey = GetTenantStateKey(tenantId);
        for (int attempt = 0; attempt < MaxStatusUpdateRetries; attempt++)
        {
            (TenantRegistryEntry? entry, string etag) = await GetStoredEntryAndETagAsync(
                stateKey, ct, ConsistencyMode.Strong).ConfigureAwait(false);
            if (!OwnsProvisioningAttempt(entry, tenantId, instanceId))
            {
                // Reconciliation can replay after the terminal projection or after handoff.
                return null;
            }

            if (status is { } terminalStatus)
            {
                RequireProvisioningStatusOwner(entry, tenantId, terminalStatus, instanceId, initiatingPrincipal);
            }
            else if (entry.ProvisioningCompensationStarted != true || string.IsNullOrWhiteSpace(initiatingPrincipal)
                || entry.InitiatingPrincipal != initiatingPrincipal)
            {
                throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
            }

            if (entry.ProvisioningTerminalSeal != status)
            {
                return null;
            }

            if (resolvedToken is null)
            {
                return entry.ProvisioningMutationToken;
            }

            if (entry.ProvisioningMutationToken != resolvedToken)
            {
                // This covers repeated authorizations and an intervening definitive release.
                return null;
            }

            if (await TryWriteProvisioningRowAsync(
                stateKey, entry with { ProvisioningMutationToken = null }, etag, ct).ConfigureAwait(false))
            {
                return null;
            }
        }

        throw new TenantProvisioningProjectionException("Provisioning mutation reconciliation could not be confirmed.");
    }

    /// <summary>Checks the persisted tenant and both workflow bindings for in-flight provisioning.</summary>
    internal static bool OwnsProvisioningAttempt(
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] TenantRegistryEntry? entry, string tenantId, string instanceId)
        => entry is not null
        && !string.IsNullOrWhiteSpace(instanceId)
        && entry.Tenant.Id == tenantId
        && entry.Tenant.Status == TenantStatus.Provisioning
        && entry.WorkflowInstanceId == instanceId
        && entry.ProvisioningAttemptId == instanceId;

    private static void RequireResolvedProvisioningMutation(TenantRegistryEntry entry)
    {
        if (entry.ProvisioningMutationToken is not null)
        {
            throw new TenantProvisioningProjectionException(ProvisioningMutationBusy);
        }
    }

    private Task<bool> TryWriteProvisioningRowAsync(string stateKey, TenantRegistryEntry entry, string etag, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(etag))
        {
            throw new TenantProvisioningProjectionException("The provisioning registry row has no ETag.");
        }

        return _daprClient.TrySaveStateAsync(
            StoreName, stateKey, PersistenceModelMapper.ToStored(entry), etag,
            new StateOptions { Concurrency = ConcurrencyMode.FirstWrite }, cancellationToken: ct);
    }
}
