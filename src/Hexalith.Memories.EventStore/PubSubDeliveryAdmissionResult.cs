// <copyright file="PubSubDeliveryAdmissionResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>The tenant admitted from the authenticated channel, or a failure safe for delivery diagnostics.</summary>
/// <param name="TenantId">The admitted tenant, or null on refusal.</param>
/// <param name="Retry">Whether the delivery can be retried after refusal.</param>
/// <param name="ReasonCode">A sanitized code for a refusal.</param>
public sealed record PubSubDeliveryAdmissionResult(string? TenantId, bool Retry, string? ReasonCode)
{
    /// <summary>Gets an optional internal freshness guard carried from admission through event intake dispatch.</summary>
    internal IPubSubAdmissionFreshness? Freshness { get; init; }
}
