// <copyright file="InteractiveWorkRelease.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>Identifies one completed interactive request within its trusted tenant partition.</summary>
/// <param name="WorkId">The request's tenant-local work identity.</param>
/// <param name="Fence">The exact deployment reservation token returned at admission.</param>
[DataContract]
public sealed record InteractiveWorkRelease(
    [property: DataMember] string WorkId,
    [property: DataMember] string Fence)
{
    /// <summary>Maximum number of releases in one tenant actor turn.</summary>
    internal const int MaxBatchSize = 32;
}
