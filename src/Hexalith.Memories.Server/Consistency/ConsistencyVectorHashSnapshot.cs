// <copyright file="ConsistencyVectorHashSnapshot.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Consistency;

/// <summary>Provider-neutral snapshot of a stored vector hash for consistency inspection.</summary>
/// <param name="Key">The resolved vector storage key (raw or chunk key).</param>
/// <param name="Fields">Case-insensitive field map read from the stored vector hash.</param>
/// <param name="EmbeddingByteLength">Raw byte length of the binary <c>embedding</c> field when present.</param>
public sealed record ConsistencyVectorHashSnapshot(
    string Key,
    IReadOnlyDictionary<string, string> Fields,
    int? EmbeddingByteLength);
