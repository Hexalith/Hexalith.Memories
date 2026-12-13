// <copyright file="TenantProvisioningDomainResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.DomainService;

using System.Text.Json;

using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.Memories.EventStore.Domain.Results;

/// <summary>Carries an authoritative provisioning receipt or explicit refusal through EventStore's committed-result transport.</summary>
internal sealed record TenantProvisioningDomainResult(IReadOnlyList<IEventPayload> Events, TenantProvisioningReceipt? Receipt)
    : DomainResult(Events)
{
    /// <inheritdoc />
    public override string ResultPayload => Receipt is null ? "false" : JsonSerializer.Serialize(Receipt, JsonSerializerOptions.Web);
}
