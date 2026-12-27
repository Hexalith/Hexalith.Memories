// <copyright file="ProviderBoundaryAllowlistEntry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

/// <summary>
/// Tracks a single legacy Server source file temporarily permitted to reference a Redis or FalkorDB SDK
/// until its owning extraction story removes it from <see cref="ProviderBoundaryAllowlist"/>.
/// </summary>
/// <param name="RelativePath">Path relative to <c>src/Hexalith.Memories.Server</c> using forward slashes.</param>
/// <param name="OwnerStory">Tracked story identifier responsible for extracting this file's provider access.</param>
/// <param name="Reason">Short rationale explaining the legacy provider dependency.</param>
internal sealed record ProviderBoundaryAllowlistEntry(
    string RelativePath,
    string OwnerStory,
    string Reason);
