// <copyright file="ServerEndpointAuthorizationFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using Hexalith.Memories.Server.Tests.EventStoreIntegration;

/// <summary>Shares one booted <see cref="EventStoreWebAppFactory"/> across read-only authorization contract tests.</summary>
public sealed class ServerEndpointAuthorizationFixture : IDisposable
{
    internal EventStoreWebAppFactory Factory { get; } = new();

    /// <inheritdoc/>
    public void Dispose() => Factory.Dispose();
}
