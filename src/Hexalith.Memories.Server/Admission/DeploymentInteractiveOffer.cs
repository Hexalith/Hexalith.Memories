// <copyright file="DeploymentInteractiveOffer.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>An opaque request-bound capacity offer or its revocation at the deployment owner.</summary>
/// <param name="Fence">The opaque deployment fence, independent of the tenant-local work identity.</param>
/// <param name="Deadline">The last instant at which this offer may acquire new capacity.</param>
[DataContract]
public sealed record DeploymentInteractiveOffer(
    [property: DataMember] string Fence,
    [property: DataMember] DateTimeOffset Deadline);
