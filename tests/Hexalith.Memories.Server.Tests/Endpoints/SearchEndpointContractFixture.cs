// <copyright file="SearchEndpointContractFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using Hexalith.Memories.Server.Tests.Infrastructure;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;

/// <summary>Shares one booted <see cref="TelemetryWebAppFactory"/> across <see cref="SearchEndpointContractTests"/>.</summary>
public sealed class SearchEndpointContractFixture : IDisposable
{
    /// <summary>Gets the shared telemetry web application factory.</summary>
    internal TelemetryWebAppFactory Factory { get; } = new();

    /// <summary>Resets all per-test substitute configurations, received calls, and captured logs.</summary>
    internal void Reset()
    {
        Factory.Reset();
        TestHostCacheReset.Reset(Factory.Services);
    }

    /// <inheritdoc/>
    public void Dispose() => Factory.Dispose();
}
