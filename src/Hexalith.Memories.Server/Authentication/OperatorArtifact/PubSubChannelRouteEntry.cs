// <copyright file="PubSubChannelRouteEntry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Maps an exact authenticated pub/sub delivery channel tuple to a single candidate tenant identifier.
/// Selecting a candidate tenant never grants tenant authority on its own (AD-5).
/// </summary>
/// <param name="SubscribingComponent">The subscribing Dapr pub/sub component name.</param>
/// <param name="Topic">The subscribed topic name.</param>
/// <param name="AuthenticatedPublisher">The Dapr-authenticated publisher app identifier.</param>
/// <param name="CandidateTenantId">The single candidate tenant identifier selected for that channel.</param>
public sealed record PubSubChannelRouteEntry(
    string SubscribingComponent,
    string Topic,
    string AuthenticatedPublisher,
    string CandidateTenantId)
{
    /// <summary>Creates the exact ordinal <see cref="PubSubChannelRouteKey"/> for this route entry.</summary>
    /// <returns>The channel route key.</returns>
    public PubSubChannelRouteKey ToKey() => new(SubscribingComponent, Topic, AuthenticatedPublisher);
}
