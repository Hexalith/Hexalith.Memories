// <copyright file="DeploymentDurableOffer.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>Carries one opaque durable fence and its priority/readiness across the deployment actor boundary.</summary>
/// <param name="Fence">Opaque deployment reservation token.</param>
/// <param name="PriorityIngestion">Whether single-ingest headroom applies.</param>
/// <param name="TryStart">Whether the tenant owner has local capacity to start this fence immediately.</param>
[DataContract]
public sealed record DeploymentDurableOffer(
    [property: DataMember] string Fence,
    [property: DataMember] bool PriorityIngestion,
    [property: DataMember] bool TryStart);
