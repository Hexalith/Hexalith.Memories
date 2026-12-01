// <copyright file="EmbeddingMigrationWriteAuthority.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

/// <summary>Retains the migration guard and its exact persisted phase and generation for a semantic write.</summary>
/// <param name="Marker">The active migration guard, when present.</param>
/// <param name="Status">The observed persisted phase, including terminal phases.</param>
/// <param name="Version">The observed persisted migration generation.</param>
/// <param name="Exists">Whether the tenant active-marker row existed.</param>
internal sealed record EmbeddingMigrationWriteAuthority(EmbeddingMigrationMarker? Marker, string? Status, string? Version, bool Exists);
