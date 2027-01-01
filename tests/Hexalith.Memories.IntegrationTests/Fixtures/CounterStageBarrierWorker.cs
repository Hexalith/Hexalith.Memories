// <copyright file="CounterStageBarrierWorker.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;

using Dapr.Actors.Client;
using Dapr.Client;
using Dapr.Workflow;
using Dapr.Workflow.Worker;

using Grpc.Core;
using Grpc.Net.ClientFactory;

using Hexalith.Memories.AppHost;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Shouldly;

/// <summary>Runs production ingestion on an isolated Dapr worker while using the Aspire case actor and its projections.</summary>
internal sealed class CounterStageBarrierWorker : IAsyncDisposable
{
    /// <summary>Maximum duration of scheduling, sampling, and ordinary completion.</summary>
    internal const int ObservationSeconds = 180;

    /// <summary>Separate deadline for draining after a failed observation.</summary>
    internal const int CleanupSeconds = 30;

    private readonly DaprStateSidecarFixture _sidecar;
    private readonly string _queuedId;
    private readonly HashSet<string> _embeddingIds;
    private readonly ConcurrentDictionary<string, byte> _embeddingArrivals = new(StringComparer.Ordinal);
    private readonly TaskCompletionSource _queuedEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _embeddingsEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private WebApplication? _host;
    private CounterStageBarrierWorker(
        DaprStateSidecarFixture sidecar,
        string queuedId,
        IEnumerable<string> embeddingIds)
    {
        _sidecar = sidecar;
        _queuedId = queuedId;
        _embeddingIds = new HashSet<string>(embeddingIds, StringComparer.Ordinal);
    }

    /// <summary>Authenticates a fixture bearer for each independent scheduling request.</summary>
    internal async Task<string> ScheduleAsync(string id, IngestionInput input, CancellationToken token)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        var accessor = Services.GetRequiredService<IHttpContextAccessor>();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider, RequestAborted = token };
        context.Request.Headers.Authorization = "Bearer " + AspireIngestionPipelineFixture.MintServerBearer(input.TenantId);
        accessor.HttpContext = context;
        try
        {
            context.User = (await context.AuthenticateAsync()).Principal.ShouldNotBeNull();
            context.User.HasClaim(ServerTenantClaimsTransformation.TenantClaimType, input.TenantId).ShouldBeTrue();
            context.Items[AuthorizedTenantAccessor.HttpContextItemKey] = input.TenantId;
            return await scope.ServiceProvider.GetRequiredService<IIngestionWorkflowScheduler>().ScheduleAsync(id, input, token);
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    /// <summary>Gets the client connected to this worker's isolated Dapr application.</summary>
    internal DaprWorkflowClient Workflows => Services.GetRequiredService<DaprWorkflowClient>();

    /// <summary>Gets the production reader that prunes terminal in-flight entries.</summary>
    internal IIngestionWorkflowStateReader WorkflowStates => Services.GetRequiredService<IIngestionWorkflowStateReader>();

    /// <summary>Gets the signal that the queued activity was entered.</summary>
    internal Task QueuedEntered => _queuedEntered.Task;

    /// <summary>Gets the signal that all three embedding activities were entered.</summary>
    internal Task EmbeddingsEntered => _embeddingsEntered.Task;

    private IServiceProvider Services => _host?.Services
        ?? throw new InvalidOperationException("The stage barrier worker is not running.");

    /// <summary>Starts a worker with fixture-only activity barriers and the production registration set.</summary>
    internal static async Task<CounterStageBarrierWorker> StartAsync(
        AspireIngestionPipelineFixture fixture,
        string tenant,
        string queuedId,
        IReadOnlyCollection<string> embeddingIds,
        CancellationToken cancellationToken)
    {
        EndPoint endpoint = fixture.RedisConnection.GetEndPoints().Single();
        int redisPort = endpoint switch
        {
            IPEndPoint ip => ip.Port,
            DnsEndPoint dns => dns.Port,
            _ => throw new InvalidOperationException("The Aspire Redis endpoint has no TCP port."),
        };
        var worker = new CounterStageBarrierWorker(
            DaprStateSidecarFixture.CreateWorkflow($"127.0.0.1:{redisPort}", authenticate: true),
            queuedId,
            embeddingIds);
        try
        {
            await worker._sidecar.InitializeAsync();
            await worker.StartHostAsync(fixture, cancellationToken);
            await worker.MirrorActiveTenantAsync(fixture, tenant, cancellationToken);
            return worker;
        }
        catch
        {
            await worker.DisposeAsync();
            throw;
        }
    }

    /// <summary>Releases both fixture activity barriers.</summary>
    internal void Release() => _released.TrySetResult();

    /// <summary>Drains submitted workflows for this fixture's authority before the owned worker is stopped.</summary>
    internal async Task DrainOwnedWorkflowsAsync(
        string tenantId,
        string caseId,
        IEnumerable<string> instanceIds,
        CancellationToken cancellationToken)
    {
        using var graceful = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        graceful.CancelAfter(TimeSpan.FromSeconds(15));
        await Task.WhenAll(instanceIds.Select(DrainAsync));

        async Task DrainAsync(string id)
        {
            WorkflowState state = await Workflows.GetWorkflowStateAsync(id, true, cancellationToken);
            if (state.Exists)
            {
                if (state.ReadInputAs<IngestionInput>() is not { } input
                    || !string.Equals(input.TenantId, tenantId, StringComparison.Ordinal)
                    || !string.Equals(input.CaseId, caseId, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Cleanup could not verify ownership of workflow '{id}'.");
                }

                if (!DaprIngestionWorkflowStateReader.IsTerminalStatus(state.RuntimeStatus))
                {
                    try
                    {
                        await Workflows.WaitForWorkflowCompletionAsync(id, false, graceful.Token);
                    }
                    catch (Exception exception) when (graceful.IsCancellationRequested
                        && !cancellationToken.IsCancellationRequested
                        && exception is OperationCanceledException or RpcException { StatusCode: StatusCode.Cancelled })
                    {
                        WorkflowState current = await Workflows.GetWorkflowStateAsync(id, false, cancellationToken);
                        if (current.Exists && !DaprIngestionWorkflowStateReader.IsTerminalStatus(current.RuntimeStatus))
                        {
                            await Workflows.TerminateWorkflowAsync(id, null, cancellationToken);
                            await Workflows.WaitForWorkflowCompletionAsync(id, false, cancellationToken);
                        }
                    }
                }
            }

            _ = await WorkflowStates.GetWorkflowStateAsync(id, false, cancellationToken);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Release();
        try
        {
            if (_host is not null)
            {
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                try
                {
                    await _host.StopAsync(cleanup.Token);
                }
                finally
                {
                    await _host.DisposeAsync();
                }
            }
        }
        finally
        {
            try
            {
                await _sidecar.StopObservedAsync();
            }
            finally
            {
                await _sidecar.DisposeAsync();
            }
        }
    }

    // The isolated worker has its own in-memory command store. Replay only this test's
    // completed provisioning attempt so production replay and activity checks see it.
    private async Task MirrorActiveTenantAsync(AspireIngestionPipelineFixture fixture, string tenant, CancellationToken token)
    {
        var entry = (await fixture.GetTenantRegistryEntryAsync(tenant, token)).ShouldNotBeNull();
        (entry.Tenant.Id, entry.Tenant.Status).ShouldBe((tenant, TenantStatus.Active));
        string principal = entry.InitiatingPrincipal.ShouldNotBeNull();
        var store = Services.GetRequiredService<InMemoryMemoriesCommandStore>();
        var registration = new RegisterTenantCommand(tenant, entry.Tenant.DisplayName, entry.Tenant.CreatedAt)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = entry.InitiatingIdentityFingerprint,
            OperatorArtifactRevision = entry.OperatorArtifactRevision,
            ProvisioningAttemptId = entry.ProvisioningAttemptId,
            GrantAppIds = entry.GrantAppIds,
        };
        var activation = new UpdateTenantLifecycleStatusCommand(tenant, TenantStatus.Active, entry.LastUpdated)
        {
            InitiatingPrincipal = principal,
            InitiatingIdentityFingerprint = entry.InitiatingIdentityFingerprint,
            OperatorArtifactRevision = entry.OperatorArtifactRevision,
            ProvisioningAttemptId = entry.ProvisioningAttemptId,
            GrantAppIds = entry.GrantAppIds,
        };
        (await store.CommitTenantLifecycleAsync(tenant, registration, principal, token)).ShouldNotBeNull();
        (await store.CommitTenantLifecycleAsync(tenant, activation, principal, token)).ShouldNotBeNull();
    }

    private async Task StartHostAsync(AspireIngestionPipelineFixture fixture, CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(MemoriesServerServiceCollectionExtensions).Assembly.GetName().Name!,
            ContentRootPath = Path.Combine(RepositoryRootLocator.Resolve(), "src", "Hexalith.Memories.Server"),
            EnvironmentName = Environments.Development,
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DAPR_GRPC_ENDPOINT"] = _sidecar.DaprGrpcEndpoint,
            ["DAPR_API_TOKEN"] = _sidecar.ApiToken,
            ["ConnectionStrings:redis"] = fixture.RedisConnection.Configuration,
            ["ConnectionStrings:falkordb"] = fixture.FalkorDbConnection.Configuration,
            ["Ingestion:UrlFetcher:AllowPrivateHosts"] = "true",
            ["Ingestion:UrlFetcher:TimeoutSeconds"] = (ObservationSeconds + CleanupSeconds).ToString(CultureInfo.InvariantCulture),
            ["Memories:Testing:UseFakeEmbedding"] = "true",
            ["Memories:Testing:UseInMemoryCommandStore"] = "true",
        });
        builder.AddMemoriesServerServices();
        builder.Services.AddHttpClient(UrlContentFetcher.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan);
        builder.Services.Replace(ServiceDescriptor.Singleton<DaprClient>(_sidecar.DaprClient));
        builder.Services.Replace(ServiceDescriptor.Singleton<IActorProxyFactory>(new ActorProxyFactory(new ActorProxyOptions
        {
            HttpEndpoint = fixture.DaprSidecarHttpEndpoint.ToString(),
            DaprApiToken = fixture.DaprApiToken ?? string.Empty,
            JsonSerializerOptions = MemoriesJsonContext.Options,
            RequestTimeout = TimeSpan.FromSeconds(20),
        })));

        var serverOptions = (WorkflowRuntimeOptions)builder.Services.Single(
            descriptor => descriptor.ServiceType == typeof(WorkflowRuntimeOptions)).ImplementationInstance!;
        builder.Services.RemoveAll<IHostedService>();
        builder.Services.RemoveAll<IWorkflowsFactory>();
        builder.Services.RemoveAll<WorkflowRuntimeOptions>();
        builder.Services.AddDaprWorkflow(options =>
        {
            options.MaxConcurrentActivities = 16;
            options.RegisterActivity<string, bool>(nameof(PauseSourceInventoryProducerActivity), async (context, id) =>
            {
                if (string.Equals(id, _queuedId, StringComparison.Ordinal))
                {
                    _queuedEntered.TrySetResult();
                    await _released.Task.WaitAsync(context.CancellationToken);
                }

                await using AsyncServiceScope scope = Services.CreateAsyncScope();
                var activity = new AuthorizedActivity<PauseSourceInventoryProducerActivity>(scope.ServiceProvider);
                return (bool)(await activity.RunAsync(context, id))!;
            });
            options.RegisterActivity<EmbeddingInput, ChunkEmbeddingBatchResult>(nameof(GenerateChunkEmbeddingsActivity), async (context, input) =>
            {
                if (_embeddingIds.Contains(context.InstanceId))
                {
                    if (_embeddingArrivals.TryAdd(context.InstanceId, 0) && _embeddingArrivals.Count == _embeddingIds.Count)
                    {
                        _embeddingsEntered.TrySetResult();
                    }

                    await _released.Task.WaitAsync(context.CancellationToken);
                }

                await using AsyncServiceScope scope = Services.CreateAsyncScope();
                var activity = new AuthorizedActivity<GenerateChunkEmbeddingsActivity>(scope.ServiceProvider);
                return (ChunkEmbeddingBatchResult)(await activity.RunAsync(context, input))!;
            });
            serverOptions.ApplyRegistrations(new CounterStageWorkflowRegistrations(options));
        });
        builder.Services.ConfigureAll<GrpcClientFactoryOptions>(options => options.Address = new Uri(_sidecar.DaprGrpcEndpoint));

        _host = builder.Build();
        await _host.StartAsync(token);
    }
}
