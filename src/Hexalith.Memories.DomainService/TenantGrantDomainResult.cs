// <copyright file="TenantGrantDomainResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.DomainService;

using System.Text.Json;

using Hexalith.EventStore.Contracts.Results;
using Hexalith.Memories.EventStore.Domain.Results;

/// <summary>Returns the exact committed amendment or an explicit refusal through the SDK.</summary>
/// <param name="Decision">The tenant aggregate decision.</param>
internal sealed record TenantGrantDomainResult(MemoriesDomainResult Decision) : DomainResult(Decision.Events)
{
    /// <inheritdoc/>
    public override string ResultPayload => Decision.GrantReceipt is null
        ? "false"
        : JsonSerializer.Serialize(TenantGrantReceipt.From(Decision.GrantReceipt), JsonSerializerOptions.Web);
}
