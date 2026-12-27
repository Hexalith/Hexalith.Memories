// <copyright file="ConsistencyHashSnapshot.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

/// <summary>Provider-neutral snapshot of a stored syntactic hash for consistency inspection or repair.</summary>
/// <param name="Key">The storage key that was probed.</param>
/// <param name="Fields">Case-insensitive field map read from the stored document.</param>
public sealed record ConsistencyHashSnapshot(
    string Key,
    IReadOnlyDictionary<string, string> Fields);
