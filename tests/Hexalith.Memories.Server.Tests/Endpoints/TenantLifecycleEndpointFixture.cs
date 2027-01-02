// <copyright file="TenantLifecycleEndpointFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using Dapr.Workflow;

using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Infrastructure;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;
using NSubstitute.ClearExtensions;

/// <summary>Shares one booted tenant lifecycle test host across <see cref="TenantLifecycleEndpointTests"/>.</summary>
public sealed class TenantLifecycleEndpointFixture : IDisposable
{
    private readonly EventStoreWebAppFactory _factory = new();

    /// <summary>Initializes a new instance of the <see cref="TenantLifecycleEndpointFixture"/> class.</summary>
    public TenantLifecycleEndpointFixture()
    {
        Host = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton(WorkflowClient)));
    }

    /// <summary>Gets the underlying web application factory holding shared test doubles.</summary>
    internal EventStoreWebAppFactory Factory => _factory;

    /// <summary>Gets the fake <see cref="IDaprWorkflowClient"/> registered in the host.</summary>
    internal IDaprWorkflowClient WorkflowClient { get; } = Substitute.For<IDaprWorkflowClient>();

    /// <summary>Gets the shared test host with the workflow client seam installed.</summary>
    internal WebApplicationFactory<Program> Host { get; }

    /// <summary>Clears per-test substitute configurations, received calls, logs, and cached operator artifacts.</summary>
    internal void Reset()
    {
        _factory.AuditLogs.Clear();
        _factory.DaprClient.ClearSubstitute();
        WorkflowClient.ClearSubstitute();
        TestHostCacheReset.Reset(Host.Services);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Host.Dispose();
        _factory.Dispose();
    }
}
