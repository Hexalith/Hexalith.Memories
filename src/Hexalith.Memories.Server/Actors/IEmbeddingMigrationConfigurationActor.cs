// <copyright file="IEmbeddingMigrationConfigurationActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using Dapr.Actors;

using Hexalith.Memories.Server.Migration;

/// <summary>Applies an owner-checked configuration change for the local embedding migration operator.</summary>
public interface IEmbeddingMigrationConfigurationActor : IActor
{
    /// <summary>Applies and persists the configuration authorized by the current tenant migration markers and lease.</summary>
    /// <param name="change">The target and lease identifying the retained operation.</param>
    /// <returns>A task that completes after the configuration is saved.</returns>
    Task ApplyEmbeddingMigrationConfigAsync(EmbeddingMigrationConfigurationChange change);
}
