// <copyright file="EmbeddingMigrationLease.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

using System.Runtime.Serialization;

/// <summary>Identifies the owner-locked blue/green migration run.</summary>
/// <param name="OwnerId">The owner id that must hold the Redis lock for mutable operations.</param>
/// <param name="Version">The deterministic version id used for staging and previous targets.</param>
[DataContract]
public sealed record EmbeddingMigrationLease(
    [property: DataMember(Name = "OwnerId")] string OwnerId,
    [property: DataMember(Name = "Version")] string Version);
