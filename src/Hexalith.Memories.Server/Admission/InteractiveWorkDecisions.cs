// <copyright file="InteractiveWorkDecisions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>Tenant confirmations in the order of the submitted releases and reserve offers.</summary>
/// <param name="Released">Whether the exact fence for each completed search was settled.</param>
/// <param name="Reserved">The exact tenant reservation or a refusal for each new offer.</param>
[DataContract]
public sealed record InteractiveWorkDecisions(
    [property: DataMember] bool[] Released,
    [property: DataMember] WorkReservation?[] Reserved);
