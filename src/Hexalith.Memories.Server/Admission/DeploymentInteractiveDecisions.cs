// <copyright file="DeploymentInteractiveDecisions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>Independent outcomes keyed by the original deployment fence.</summary>
/// <param name="Released">Release acknowledgements for this tenant partition.</param>
/// <param name="Acquired">Capacity decisions after released slots have served any eligible waiters.</param>
[DataContract]
public sealed record DeploymentInteractiveDecisions(
    [property: DataMember] Dictionary<string, bool> Released,
    [property: DataMember] Dictionary<string, bool> Acquired);
