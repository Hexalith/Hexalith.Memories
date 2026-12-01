// <copyright file="OwnedEmbeddingMigrationMarker.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

using StackExchange.Redis;

/// <summary>Retains the marker values that must remain unchanged during one owned migration operation.</summary>
/// <param name="TargetKey">The marker for the selected target.</param>
/// <param name="ActiveKey">The tenant's currently active marker.</param>
/// <param name="LockKey">The tenant's current lease.</param>
/// <param name="Target">The selected marker values.</param>
/// <param name="Active">The active marker values.</param>
internal sealed record OwnedEmbeddingMigrationMarker(
    RedisKey TargetKey,
    RedisKey ActiveKey,
    RedisKey LockKey,
    IReadOnlyDictionary<string, string> Target,
    IReadOnlyDictionary<string, string> Active);
