// <copyright file="ConsistencyEndpointFixture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.Server.Tests.Infrastructure;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using NSubstitute;
using NSubstitute.ClearExtensions;

using StackExchange.Redis;

/// <summary>Shares one booted consistency endpoint test host across <see cref="ConsistencyEndpointTests"/>.</summary>
public sealed class ConsistencyEndpointFixture : WebApplicationFactory<Program>
{
    private const string StoreName = "statestore";

    /// <summary>Gets the fake <see cref="Dapr.Client.DaprClient"/> registered in the host.</summary>
    public DaprClient DaprClient { get; } = Substitute.For<DaprClient>();

    /// <summary>Gets the fake <see cref="IConsistencyInspectionService"/> registered in the host.</summary>
    public IConsistencyInspectionService InspectionService { get; } = Substitute.For<IConsistencyInspectionService>();

    /// <summary>Gets the fake <see cref="IConsistencyWorkflowService"/> registered in the host.</summary>
    public IConsistencyWorkflowService WorkflowService { get; } = Substitute.For<IConsistencyWorkflowService>();

    /// <summary>Gets the capturing audit logger provider registered in the host.</summary>
    internal CapturingAuditLoggerProvider AuditLogs { get; } = new();

    /// <summary>Clears per-test substitute configurations, received calls, and captured logs.</summary>
    public void Reset()
    {
        AuditLogs.Clear();
        DaprClient.ClearSubstitute();
        InspectionService.ClearSubstitute();
        WorkflowService.ClearSubstitute();
        TestHostCacheReset.Reset(Services);
    }

    /// <summary>Stubs an active tenant registry entry in the fake state store.</summary>
    /// <param name="tenantId">The tenant identifier to mark active.</param>
    public void StubTenantActive(string tenantId)
    {
        TenantRegistryEntry entry = new(
            new TenantInfo(tenantId, tenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);

        DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                Arg.Is<string>(k => k!.Contains(tenantId, StringComparison.Ordinal)),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(entry);
    }

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((context, configuration) =>
        {
            if (context.HostingEnvironment.IsDevelopment())
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey] = string.Empty,
                });
            }
        });

        builder.UseSetting("ConnectionStrings:redis", "localhost:0,abortConnect=false,connectTimeout=1");
        builder.UseSetting("ConnectionStrings:falkordb", "localhost:0,abortConnect=false,connectTimeout=1");

        builder.ConfigureTestServices(services =>
        {
            services.AddKeyedSingleton<IConnectionMultiplexer>(
                "redis",
                (_, _) => Substitute.For<IConnectionMultiplexer>());
            services.AddKeyedSingleton<IConnectionMultiplexer>(
                "falkordb",
                (_, _) => Substitute.For<IConnectionMultiplexer>());

            services.RemoveAll<DaprClient>();
            services.AddSingleton<DaprClient>(DaprClient);

            services.RemoveAll<IConsistencyInspectionService>();
            services.AddSingleton<IConsistencyInspectionService>(InspectionService);

            services.RemoveAll<IConsistencyWorkflowService>();
            services.AddSingleton<IConsistencyWorkflowService>(WorkflowService);

            // Endpoint tests drive services directly; infrastructure services would resolve DAPR/backends at startup.
            services.RemoveInfrastructureHostedServices();

            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(AuditLogs);
        });
    }

    /// <inheritdoc/>
    protected override void ConfigureClient(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants:
            [
                "acme-consistency",
                "unknown-tenant",
            ]));
    }
}
