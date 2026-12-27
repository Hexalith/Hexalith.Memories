// <copyright file="ConsistencyGraphProbeResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

using Hexalith.Memories.Contracts.V1;

/// <summary>Provider-neutral result of probing a tenant's graph for a single memory unit.</summary>
/// <param name="Exists">Whether the memory unit node exists in the tenant graph.</param>
/// <param name="Detail">Optional edge-count detail when <paramref name="Exists"/> is <see langword="true"/>.</param>
public sealed record ConsistencyGraphProbeResult(
    bool Exists,
    ConsistencyGraphDetail? Detail);
