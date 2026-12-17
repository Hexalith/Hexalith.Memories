// <copyright file="TenantProjectionPair.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using System.Runtime.Serialization;

/// <summary>The schema and embedding configuration pair admitted for a tenant's projection work.</summary>
/// <param name="SchemaGeneration">The committed schema generation.</param>
/// <param name="EmbeddingConfigurationEpoch">The committed embedding configuration epoch.</param>
[DataContract]
public sealed record TenantProjectionPair(
    [property: DataMember] int SchemaGeneration,
    [property: DataMember] int EmbeddingConfigurationEpoch);
