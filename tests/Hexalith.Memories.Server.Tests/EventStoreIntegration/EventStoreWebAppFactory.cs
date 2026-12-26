// <copyright file="EventStoreWebAppFactory.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

using Dapr.Client;

using Hexalith.Memories.Server.Tests.Admission;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Tests.Infrastructure;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NSubstitute;

using StackExchange.Redis;

/// <summary>Story 9.1 Tier-2 <see cref="WebApplicationFactory{TEntryPoint}"/> that boots the Memories Server
/// with the EventStore subscription pipeline wired in but with every external adapter replaced by an
/// NSubstitute fake. Exercises the controller + middleware order + outcome-to-HTTP mapping end-to-end
/// through ASP.NET Core without requiring a running Redis / FalkorDB / DAPR sidecar.</summary>
internal sealed class EventStoreWebAppFactory : WebApplicationFactory<Program>
{
    internal const string ReceiverToken = "fixture-receiver-application-token";

    private string? _transportBindingPath;

    internal IPubSubDeliveryAdmission? DeliveryAdmission { get; set; }

    internal static EventStoreWebAppFactory ForDelivery()
    {
        var factory = new EventStoreWebAppFactory();
        factory.EnrollChannel();
        var admission = Substitute.For<IPubSubDeliveryAdmission>();
        admission.AdmitAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new PubSubDeliveryAdmissionResult("acme", false, null));
        factory.DeliveryAdmission = admission;
        return factory;
    }

    internal void EnrollChannel(string topic = "memories-events", string component = "pubsub")
    {
        _transportBindingPath = Path.GetTempFileName();
        File.WriteAllText(_transportBindingPath, System.Text.Json.JsonSerializer.Serialize(new
        {
            component,
            topic,
            publisher = "eventstore",
        }));
        ConfigurationOverrides[PubSubTransportBinding.PathConfigurationKey] = _transportBindingPath;
        ConfigurationOverrides["EventStoreIntegration:Routing:Topic"] = topic;
        ConfigurationOverrides[DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey] = ReceiverToken;
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        if (_transportBindingPath is not null)
        {
            client.DefaultRequestHeaders.Add(DaprApplicationTokenMiddleware.DaprApiTokenHeader, ReceiverToken);
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _transportBindingPath is not null)
        {
            File.Delete(_transportBindingPath);
        }
    }

    public ITenantEventRouter Router { get; } = Substitute.For<ITenantEventRouter>();

    public IEventIngestionWorkflowScheduler Scheduler { get; } = Substitute.For<IEventIngestionWorkflowScheduler>();

    public ITenantStatusAccessor TenantStatus { get; } = Substitute.For<ITenantStatusAccessor>();

    public ICaseCreationService CaseCreator { get; } = Substitute.For<ICaseCreationService>();

    public IEventIngestionTelemetry Telemetry { get; } = Substitute.For<IEventIngestionTelemetry>();

    public IPreflightDedupStore PreflightDedup { get; } = Substitute.For<IPreflightDedupStore>();

    public IIngestionWorkflowStateReader IngestionWorkflowStateReader { get; } = Substitute.For<IIngestionWorkflowStateReader>();

    internal IMemoriesCommandStore MemoriesCommandStore { get; set; } = new InMemoryMemoriesCommandStore();

    internal IAcceptedProjectionRevisionReader ProjectionRevisionReader { get; } = Substitute.For<IAcceptedProjectionRevisionReader>();

    internal ICaseProjectionWorkflowScheduler CaseProjectionWorkflowScheduler { get; set; } = new InMemoryCaseProjectionWorkflowScheduler();

    internal IFailedUnitsRegistry? FailedUnitsRegistryOverride { get; set; }

    internal IWorkflowPayloadStore? WorkflowPayloadStoreOverride { get; set; }

    internal IIngestionWorkflowScheduler? IngestionWorkflowSchedulerOverride { get; set; }

    public IConnectionMultiplexer RedisMultiplexer { get; } = Substitute.For<IConnectionMultiplexer>();

    public IConnectionMultiplexer FalkorDbMultiplexer { get; } = Substitute.For<IConnectionMultiplexer>();

    public IDatabase RedisDatabase { get; } = Substitute.For<IDatabase>();

    public IDatabase FalkorDbDatabase { get; } = Substitute.For<IDatabase>();

    public DaprClient DaprClient { get; } = Substitute.For<DaprClient>();

    public Dapr.Actors.Client.IActorProxyFactory ActorProxyFactory { get; } = Substitute.For<Dapr.Actors.Client.IActorProxyFactory>();

    public CapturingAuditLoggerProvider AuditLogs { get; } = new();

    public CapturingEventStoreLogProvider EventStoreLogs { get; } = new();

    internal Dictionary<string, string?> ConfigurationOverrides { get; } = new(StringComparer.OrdinalIgnoreCase);

    public EventStoreWebAppFactory()
    {
        RedisMultiplexer.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(RedisDatabase);
        FalkorDbMultiplexer.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(FalkorDbDatabase);
        ProjectionRevisionReader.ReadAsync(Arg.Any<AcceptMemoryUnitIngestionCommand>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((new ProjectionRevision(1, ProjectionRevision.InitialSchemaGeneration, ProjectionRevision.InitialEmbeddingConfigurationEpoch), false));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // Sentinel connection strings so the production keyed-multiplexer factory does not throw before
        // the ConfigureTestServices override replaces the registrations.
        builder.UseSetting("ConnectionStrings:redis", "localhost:0,abortConnect=false,connectTimeout=1");
        builder.UseSetting("ConnectionStrings:falkordb", "localhost:0,abortConnect=false,connectTimeout=1");
        builder.ConfigureAppConfiguration((context, configuration) =>
        {
            Dictionary<string, string?> settings = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Authentication:JwtBearer:Issuer"] = "hexalith-memories-test",
                ["Authentication:JwtBearer:Audience"] = "hexalith-memories-server",
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
                ["Authentication:JwtBearer:SigningKey"] = "hexalith-memories-test-signing-key-32b",
                ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
            };

            if (context.HostingEnvironment.IsDevelopment())
            {
                settings[DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey] = string.Empty;
            }

            _ = configuration.AddInMemoryCollection(settings);
            if (ConfigurationOverrides.Count > 0)
            {
                _ = configuration.AddInMemoryCollection(ConfigurationOverrides);
            }
        });

        builder.ConfigureTestServices(services =>
        {
            services.AddKeyedSingleton<IConnectionMultiplexer>("redis", (_, _) => RedisMultiplexer);
            services.AddKeyedSingleton<IConnectionMultiplexer>("falkordb", (_, _) => FalkorDbMultiplexer);

            services.RemoveAll<Dapr.Actors.Client.IActorProxyFactory>();
            WorkAdmissionActorSubstitute.Install(ActorProxyFactory);
            services.AddSingleton(ActorProxyFactory);

            services.RemoveAll<DaprClient>();
            services.AddSingleton(DaprClient);

            // Replace EventStore adapters with NSubstitute fakes so tests can drive each outcome branch.
            services.RemoveAll<ITenantEventRouter>();
            services.RemoveAll<IEventIngestionWorkflowScheduler>();
            services.RemoveAll<ITenantStatusAccessor>();
            services.RemoveAll<ICaseCreationService>();
            services.RemoveAll<IEventIngestionTelemetry>();
            services.RemoveAll<IPreflightDedupStore>();
            services.RemoveAll<IIngestionWorkflowStateReader>();
            services.RemoveAll<IMemoriesCommandStore>();
            services.RemoveAll<ICaseProjectionWorkflowScheduler>();
            services.AddSingleton(Router);
            if (DeliveryAdmission is not null)
            {
                services.RemoveAll<IPubSubDeliveryAdmission>();
                services.AddSingleton(DeliveryAdmission);
            }

            services.AddSingleton(Scheduler);
            services.AddSingleton(TenantStatus);
            services.AddSingleton(CaseCreator);
            services.AddSingleton(Telemetry);
            services.AddSingleton(PreflightDedup);
            services.AddSingleton(IngestionWorkflowStateReader);
            services.AddSingleton(MemoriesCommandStore);
            services.RemoveAll<IAcceptedProjectionRevisionReader>();
            services.AddSingleton(ProjectionRevisionReader);
            services.AddSingleton(CaseProjectionWorkflowScheduler);

            if (FailedUnitsRegistryOverride is not null)
            {
                services.RemoveAll<IFailedUnitsRegistry>();
                services.AddSingleton(FailedUnitsRegistryOverride);
            }

            if (WorkflowPayloadStoreOverride is not null)
            {
                services.RemoveAll<IWorkflowPayloadStore>();
                services.AddSingleton(WorkflowPayloadStoreOverride);
            }

            if (IngestionWorkflowSchedulerOverride is not null)
            {
                services.RemoveAll<IIngestionWorkflowScheduler>();
                services.AddSingleton(IngestionWorkflowSchedulerOverride);
            }

            // Endpoint tests drive adapters directly; infrastructure services would resolve DAPR/backends at startup.
            services.RemoveInfrastructureHostedServices();

            services.AddSingleton<ILoggerProvider>(AuditLogs);
            services.AddSingleton<ILoggerProvider>(EventStoreLogs);
        });
    }
}
