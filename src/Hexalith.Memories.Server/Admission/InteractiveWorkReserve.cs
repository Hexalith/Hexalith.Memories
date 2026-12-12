// <copyright file="InteractiveWorkReserve.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;

/// <summary>One request-bound interactive offer to its authenticated tenant quota owner.</summary>
/// <param name="WorkId">The caller's fresh tenant-local work identity.</param>
/// <param name="Fence">The exact token for deployment admission and ambiguous handoff cleanup.</param>
/// <param name="Deadline">The individual request deadline, including time spent waiting for dispatch.</param>
[DataContract]
public sealed record InteractiveWorkReserve(
    [property: DataMember] string WorkId,
    [property: DataMember] string Fence,
    [property: DataMember] DateTimeOffset Deadline)
{
    /// <summary>Maximum number of reserve offers in one tenant actor turn.</summary>
    internal const int MaxBatchSize = 32;
}
