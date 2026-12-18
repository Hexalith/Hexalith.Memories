// <copyright file="ProjectionRevision.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1;

using System.Text.Json.Serialization;

/// <summary>The committed source revision and its tenant-declared projection destination.</summary>
/// <param name="SourceVersion">The accepted event's committed stream sequence.</param>
/// <param name="SchemaGeneration">The target schema generation.</param>
/// <param name="EmbeddingConfigurationEpoch">The target embedding configuration epoch.</param>
public sealed record ProjectionRevision(long SourceVersion, int SchemaGeneration, int EmbeddingConfigurationEpoch)
{
    /// <summary>The first schema generation declared at tenant registration.</summary>
    public const int InitialSchemaGeneration = 1;

    /// <summary>The first embedding epoch declared at tenant registration.</summary>
    public const int InitialEmbeddingConfigurationEpoch = 1;

    /// <summary>Gets whether the revision refers to the first, currently searchable pair.</summary>
    [JsonIgnore]
    public bool IsInitialPair => IsValid && SchemaGeneration == InitialSchemaGeneration
        && EmbeddingConfigurationEpoch == InitialEmbeddingConfigurationEpoch;

    /// <summary>Gets whether the tuple contains an authoritative sequence and positive destination components.</summary>
    [JsonIgnore]
    public bool IsValid => SourceVersion > 0 && SchemaGeneration > 0 && EmbeddingConfigurationEpoch > 0;
}
