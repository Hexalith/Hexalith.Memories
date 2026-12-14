// <copyright file="TenantRegistryService.Grant.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tenants;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Workflows;

public sealed partial class TenantRegistryService
{
    /// <summary>Checks that a strong read proves an Active grant, including absent legacy evidence.</summary>
    internal static bool IsActiveGrant(
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] TenantRegistryEntry? entry, string tenantId)
    {
        if (entry?.Tenant.Id != tenantId || entry.Tenant.Status != TenantStatus.Active
            || !TenantProvisioningGrant.IsCanonical(entry.MaterializedGrantAppIds))
        {
            return false;
        }

        return entry.LatestGrantAmendment is { } receipt
            ? receipt.Amendment?.TenantId == tenantId && receipt.Confirms(receipt.Amendment)
                && TenantProvisioningGrant.Matches(receipt.AppIds, entry.MaterializedGrantAppIds)
            : TenantProvisioningGrant.Matches(entry.GrantAppIds, entry.MaterializedGrantAppIds);
    }

    /// <summary>Commits against the captured predecessor, then conditionally projects and verifies the exact result.</summary>
    internal async Task<TenantGrantOutcome> AmendGrantAsync(
        TenantGrantWorkflowInput input, IOperatorIdentityArtifactReader reader, CancellationToken ct)
    {
        AmendTenantGrantCommand command = input.Command;
        string key = GetTenantStateKey(command.TenantId);
        (TenantRegistryEntry? entry, string etag) = await GetStoredEntryAndETagAsync(
            key, ct, ConsistencyMode.Strong).ConfigureAwait(false);
        if (!IsActiveGrant(entry, command.TenantId) || string.IsNullOrEmpty(etag))
        {
            return TenantGrantOutcome.Unconfirmed;
        }

        bool projected = entry.LatestGrantAmendment?.Confirms(command) == true;
        if (!projected && ((entry.LatestGrantAmendment?.Revision ?? 0) != command.Change.ExpectedRevision
            || !TenantProvisioningGrant.Matches(command.PreviousAppIds, entry.MaterializedGrantAppIds)))
        {
            return TenantGrantOutcome.Unconfirmed;
        }

        if (!await input.IsAuthorizedAsync(reader, ct).ConfigureAwait(false))
        {
            return TenantGrantOutcome.Unconfirmed;
        }

        TenantGrantAmendedEvent? receipt = await _commandStore.CommitGrantAmendmentAsync(command, ct).ConfigureAwait(false);
        if (receipt is null)
        {
            return TenantGrantOutcome.Refused;
        }

        if (!receipt.Confirms(command) || !await input.IsAuthorizedAsync(reader, ct).ConfigureAwait(false))
        {
            return TenantGrantOutcome.Unconfirmed;
        }

        if (!projected)
        {
            // Keep the pre-commit ETag. A deletion, another decision or a concurrent retry can win.
            _ = await TryWriteProvisioningRowAsync(key, entry with
            {
                LatestGrantAmendment = receipt,
                MaterializedGrantAppIds = receipt.AppIds,
            }, etag, ct).ConfigureAwait(false);
        }

        TenantRegistryEntry? verified = await GetTenantEntryForProvisioningAsync(command.TenantId, ct).ConfigureAwait(false);
        return IsActiveGrant(verified, command.TenantId) && verified.LatestGrantAmendment?.Confirms(command) == true
            && await input.IsAuthorizedAsync(reader, ct).ConfigureAwait(false)
            ? TenantGrantOutcome.Verified
            : TenantGrantOutcome.Unconfirmed;
    }
}
