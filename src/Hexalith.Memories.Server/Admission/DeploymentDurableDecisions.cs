// <copyright file="DeploymentDurableDecisions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>Per-fence reservation and running-capacity outcomes from a batched durable deployment turn.</summary>
/// <param name="Reserved">Whether each offered fence holds a durable pending or running reservation.</param>
/// <param name="Running">Whether each offered fence currently holds running capacity.</param>
[DataContract]
public sealed record DeploymentDurableDecisions(
    [property: DataMember] Dictionary<string, bool> Reserved,
    [property: DataMember] Dictionary<string, bool> Running);
