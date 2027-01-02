// <copyright file="TenantProvisioningOperatorAuthorityFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Tenants;

using Dapr.Workflow;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Infrastructure;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NSubstitute;
using NSubstitute.ClearExtensions;

/// <summary>Shares one booted default test host across <see cref="TenantProvisioningOperatorAuthorityTests"/>.</summary>
public sealed class TenantProvisioningOperatorAuthorityFixture : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="TenantProvisioningOperatorAuthorityFixture"/> class.</summary>
    public TenantProvisioningOperatorAuthorityFixture()
    {
        DefaultHost = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(WorkflowClient);
            services.RemoveAll<IMemoriesCommandStore>();
            services.AddSingleton(CommandStore);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);
        }));
    }

    /// <summary>Gets the shared telemetry web application factory.</summary>
    internal TelemetryWebAppFactory Factory { get; } = new();

    /// <summary>Gets the fake workflow client registered in the default host.</summary>
    internal IDaprWorkflowClient WorkflowClient { get; } = Substitute.For<IDaprWorkflowClient>();

    /// <summary>Gets the fake command store registered in the default host.</summary>
    internal IMemoriesCommandStore CommandStore { get; } = Substitute.For<IMemoriesCommandStore>();

    /// <summary>Gets the swappable time provider registered in the default host.</summary>
    internal MutableTestTimeProvider TimeProvider { get; } = new();

    /// <summary>Gets the shared default host for tests that do not need custom DI overrides.</summary>
    internal WebApplicationFactory<Program> DefaultHost { get; }

    /// <summary>Resets per-test clocks, substitutes, logs, and cached operator artifacts.</summary>
    internal void Reset()
    {
        TimeProvider.Reset();
        Factory.Reset();
        WorkflowClient.ClearSubstitute();
        CommandStore.ClearSubstitute();
        TestHostCacheReset.Reset(DefaultHost.Services);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        DefaultHost.Dispose();
        Factory.Dispose();
    }
}
