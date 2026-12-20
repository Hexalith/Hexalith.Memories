// <copyright file="V1IngestionEventStoreAcceptanceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Client;
using Dapr.Common.Serialization;
using Dapr.Workflow;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Queries;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Tests.Admission;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Hosting;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.TestHelpers.Factories;
using Hexalith.Memories.Telemetry;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Story 34.1 acceptance and adversarial tests covering EventStore-first V1 file and URL ingestion,
/// ordinal scope isolation, rejection vs uncertainty, scheduling recovery, two-phase preflight races,
/// pre-EventStore admission/refresh fences, and real scheduler + source-inventory reconciliation.
/// </summary>
[Collection(TelemetryTestCollection.Name)]
public sealed class V1IngestionEventStoreAcceptanceTests : IDisposable
{
    private const string StoreName = "statestore";
    private const string TenantA = "a0123456789abcdefghj";
    private const string TenantB = "b0123456789abcdefghj";
    private const string Case1 = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string Case2 = "01ARZ3NDEKTSV4RRFFQ69G5FAW";

    private readonly EventStoreWebAppFactory _factory = new();
    private readonly RecordingCommandStore _commandStore = new();
    private readonly IIngestionWorkflowScheduler _scheduler = Substitute.For<IIngestionWorkflowScheduler>();

    /// <summary>Initializes a new instance of the <see cref="V1IngestionEventStoreAcceptanceTests"/> class.</summary>
    public V1IngestionEventStoreAcceptanceTests()
    {
        _factory.MemoriesCommandStore = _commandStore;
        _factory.IngestionWorkflowSchedulerOverride = _scheduler;
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "false";
        _scheduler
            .ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call => (call.ArgAt<string>(0), true));
    }

    [Fact]
    public async Task LostTokenlessProducerReplyReturnsUnavailableAndFreesTheOnlySlot()
    {
        var token = TestContext.Current.CancellationToken;
        StubTenantActive(TenantA);
        using HttpClient client = CreateAuthorizedClient(TenantA);
        var (owner, second, _) = WorkAdmissionQuotaTests.CreateOwners(deploymentPending: 1);
        var transport = _factory.Services.GetRequiredService<WorkAdmission>().Tenant(WorkAdmission.Partition(TenantA));
        var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.PrepareProducerClaimAsync(Arg.Any<string>()).Returns(call => owner.PrepareProducerClaimAsync(call.Arg<string>()));
        transport.ReserveProducerAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(async Task<WorkReservation?> (call) =>
        {
            var grant = await owner.ReserveProducerAsync(call.ArgAt<string>(0), call.ArgAt<string>(1));
            grant.ShouldNotBeNull().PendingClaim.ShouldBe(call.ArgAt<string>(1));
            (await second.ReserveAsync("other", WorkKind.Ingestion, "other")).ShouldBeNull();
            throw new TimeoutException("Lost actor reply");
        });
        transport.ReleaseUndispatchedAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(async call =>
        {
            bool result = await owner.ReleaseUndispatchedAsync(call.ArgAt<string>(0), call.ArgAt<string>(1));
            released.SetResult(result);
            return result;
        });
        var input = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with { IdempotencyToken = null };
        using var response = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, input, MemoriesJsonContext.Options, token);
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Headers.Contains(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).ShouldBeFalse();
        _commandStore.CallCount.ShouldBe(0);
        _scheduler.ReceivedCalls().ShouldBeEmpty();
        (await released.Task.WaitAsync(TimeSpan.FromSeconds(5), token)).ShouldBeTrue();
        (await owner.GetOutstandingAsync()).ShouldBeEmpty();
        (await second.ReserveAsync("other", WorkKind.Ingestion, "other")).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidScopeOrLocatorRefusesBeforeAcceptanceAndDispatch(bool url)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        _factory.ConfigurationOverrides["Ingestion:UrlFetcher:AllowPrivateHosts"] = "true";
        using HttpClient client = CreateAuthorizedClient(TenantA);
        string endpoint = url ? MemoriesRoutes.IngestUrl : MemoriesRoutes.Ingest;
        JsonElement Body(string tenant, string caseId) => url
            ? JsonSerializer.SerializeToElement(new UrlIngestionRequest
            {
                TenantId = tenant, CaseId = caseId, Url = "https://example.test/source.txt", IngestedBy = "operator",
            }, MemoriesJsonContext.Options)
            : JsonSerializer.SerializeToElement(IngestionInputFactory.Create(tenantId: tenant, caseId: caseId), MemoriesJsonContext.Options);

        using HttpResponseMessage mismatch = await client.PostAsJsonAsync(endpoint + "?tenantId=" + TenantA, Body(TenantB, Case1), token);
        mismatch.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using HttpResponseMessage invalid = await client.PostAsJsonAsync(endpoint, Body(TenantA, "invalid"), token);
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        foreach (string suffix in new[] { "invalid/valid", Case1 + "/invalid!" })
        {
            using HttpResponseMessage refused = await client.PostAsJsonAsync(endpoint + "/resume/" + suffix, Body(TenantA, Case1), token);
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            refused.Headers.Contains(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).ShouldBeFalse();
            refused.Headers.Contains(V1IngestionAcceptanceCoordinator.OperationIdHeader).ShouldBeFalse();
        }

        if (!url)
        {
            using HttpResponseMessage supplied = await client.PostAsJsonAsync(endpoint,
                IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with { Revision = new(7, 1, 1) },
                MemoriesJsonContext.Options, token);
            supplied.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            foreach (string route in new[] { endpoint, MemoriesRoutes.ResumeIngestPath(Case1, "operation") })
            {
                using var forged = await client.PostAsJsonAsync(route,
                    IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with { AdmissionFence = "caller" },
                    MemoriesJsonContext.Options, token);
                forged.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            }
        }

        _commandStore.CallCount.ShouldBe(0);
        _factory.ProjectionRevisionReader.ReceivedCalls().ShouldBeEmpty();
        _scheduler.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("PAYLOAD_REFERENCE_MISMATCH", HttpStatusCode.Conflict)]
    [InlineData("PAYLOAD_LENGTH_MISMATCH", HttpStatusCode.Conflict)]
    [InlineData("PAYLOAD_HASH_MISMATCH", HttpStatusCode.Conflict)]
    [InlineData("PAYLOAD_NOT_FOUND", HttpStatusCode.ServiceUnavailable)]
    public async Task ResumeDistinguishesInvalidReferencesFromUnavailablePayloads(string error, HttpStatusCode status)
    {
        var payloads = Substitute.For<IWorkflowPayloadStore>();
        using var host = new EventStoreWebAppFactory { MemoriesCommandStore = _commandStore, WorkflowPayloadStoreOverride = payloads };
        StubTenantActive(host, TenantA);
        host.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>())
            .Returns([new("id", Case1), new("tenantId", TenantA), new("status", "active")]);
        host.ProjectionRevisionReader.ReadAsync(Arg.Any<AcceptMemoryUnitIngestionCommand>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((new ProjectionRevision(7, 1, 1), false));
        var reference = new WorkflowPayloadReference("prior:sourcebytes:ref", new string('a', 64), 8, WorkflowPayloadKind.SourceBytes, TenantA, "prior");
        payloads.ReadAsync(reference, TenantA, "prior", WorkflowPayloadKind.SourceBytes, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<byte[]>(new WorkflowPayloadException(error, reference.Id)));
        var workflows = Substitute.For<IDaprWorkflowClient>();
        using var server = host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(workflows);
        }));
        using HttpClient client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(subject: "operator-1", tenants: [TenantA]));
        var request = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with
        {
            ContentBytes = null, PayloadReference = reference,
        };
        var token = TestContext.Current.CancellationToken;
        using var response = await client.PostAsJsonAsync(MemoriesRoutes.ResumeIngestPath(Case2, "operation"), request, MemoriesJsonContext.Options, token);
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync(token));
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(token)).ShouldNotBeNull().Code.ShouldBe(
            status == HttpStatusCode.Conflict ? "INGESTION_RESUME_REFUSED" : "INGESTION_SCHEDULING_PENDING_RECOVERY");
        await payloads.Received(1).ReadAsync(reference, TenantA, "prior", WorkflowPayloadKind.SourceBytes, Arg.Any<CancellationToken>());
        workflows.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == "ScheduleNewWorkflowAsync");
        _commandStore.CallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(0, "another-predecessor")]
    [InlineData(2, "10")]
    [InlineData(3, "different-intent")]
    public async Task RefreshChangedDuringResumePreparationIsPermanentlyRefused(int changedField, string value)
    {
        using var host = new EventStoreWebAppFactory { MemoriesCommandStore = _commandStore };
        StubTenantActive(host, TenantA);
        host.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>())
            .Returns([new("id", Case1), new("tenantId", TenantA), new("status", "active")]);
        RedisValue[] changed = new RedisValue[6];
        changed[changedField] = value;
        host.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns(new RedisValue[6], changed);
        host.ProjectionRevisionReader.ReadAsync(Arg.Any<AcceptMemoryUnitIngestionCommand>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((new ProjectionRevision(7, 1, 1), false));
        var workflows = Substitute.For<IDaprWorkflowClient>();
        using var server = host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(workflows);
        }));
        using HttpClient client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(subject: "operator-1", tenants: [TenantA]));
        IngestionInput refresh = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with
        {
            RefreshExistingSource = true, SourceRevisionNumber = 3, IdempotencyToken = "refresh",
        };
        using HttpResponseMessage response = await client.PostAsJsonAsync(MemoriesRoutes.ResumeIngestPath(Case2, "operation"),
            refresh, MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull().Code.ShouldBe("INGESTION_RESUME_REFUSED");
        await host.RedisDatabase.Received(2).StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>());
        workflows.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == "ScheduleNewWorkflowAsync");
        _commandStore.CallCount.ShouldBe(0);
    }

    /// <summary>A contradictory proof can never authorize a new dispatch, even with a valid-looking revision.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefusedProofPreventsSubmissionAndResume(bool includeRevision)
    {
        StubTenantActive(TenantA);
        _factory.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>())
            .Returns(Array.Empty<HashEntry>());
        _factory.ProjectionRevisionReader.ReadAsync(
            Arg.Any<AcceptMemoryUnitIngestionCommand>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((includeRevision ? new ProjectionRevision(1, 1, 1) : null, true));
        using var client = CreateAuthorizedClient(TenantA);
        var token = TestContext.Current.CancellationToken;
        var payload = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1);
        using var submit = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, token);
        submit.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var committed = _commandStore.Submissions.Single();
        var command = committed.Command.ShouldBeOfType<AcceptMemoryUnitIngestionCommand>();
        using var resume = await client.PostAsJsonAsync(MemoriesRoutes.ResumeIngestPath(command.MemoryUnitId, committed.MessageId),
            payload, MemoriesJsonContext.Options, token);
        resume.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await _factory.ProjectionRevisionReader.Received(2).ReadAsync(command, committed.MessageId, committed.ActorId, Arg.Any<CancellationToken>());
        _commandStore.MutationCount.ShouldBe(1);
        _scheduler.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task CommittedIngestionWithMissingRevisionRemainsUnscheduledUntilReadbackRecovers()
    {
        StubTenantActive(TenantA);
        int observedMutations = -1;
        var recoveredRevision = new ProjectionRevision(81, 3, 5);
        _factory.ProjectionRevisionReader.ReadAsync(
            Arg.Any<AcceptMemoryUnitIngestionCommand>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                observedMutations = _commandStore.MutationCount;
                return Task.FromResult<(ProjectionRevision?, bool)>((null, false));
            }, _ => Task.FromResult<(ProjectionRevision?, bool)>((recoveredRevision, false)));
        IngestionInput payload = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with
        {
            IdempotencyToken = "recover-projection-proof",
        };
        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken token = TestContext.Current.CancellationToken;

        using HttpResponseMessage pending = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, token);
        pending.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        observedMutations.ShouldBe(1);
        string pendingUnit = pending.Headers.GetValues(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).Single();
        string pendingOperation = pending.Headers.GetValues(V1IngestionAcceptanceCoordinator.OperationIdHeader).Single();
        _scheduler.ReceivedCalls().ShouldBeEmpty();

        using HttpResponseMessage recovered = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, token);
        recovered.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted = (await recovered.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, token)).ShouldNotBeNull();
        accepted.MemoryUnitId.ShouldBe(pendingUnit);
        accepted.OperationId.ShouldBe(pendingOperation);
        _commandStore.MutationCount.ShouldBe(1);
        await _scheduler.Received(1).ScheduleAcceptedAdmittedAsync(pendingUnit, Arg.Any<IngestionInput>(), recoveredRevision, Arg.Any<WorkReservation>(), CancellationToken.None, null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TokenlessResumeUsesTheCommittedIdsWithoutAnotherAcceptance(bool url)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        const string Subject = "operator-1";
        int observedMutations = -1;
        var recoveredRevision = new ProjectionRevision(81, 3, 5);
        var originalFile = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1);
        var originalUrl = new UrlIngestionRequest
        {
            TenantId = TenantA,
            CaseId = Case1,
            Url = "https://example.test/source.txt",
            IngestedBy = Subject,
        };
        JsonElement original = url
            ? JsonSerializer.SerializeToElement(originalUrl, MemoriesJsonContext.Options)
            : JsonSerializer.SerializeToElement(originalFile, MemoriesJsonContext.Options);
        var redisStore = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        using var host = new EventStoreWebAppFactory { MemoriesCommandStore = _commandStore };
        host.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        host.ConfigurationOverrides["Ingestion:UrlFetcher:AllowPrivateHosts"] = "true";
        StubTenantActive(host, TenantA);
        ConfigureInMemoryDatabase(host.RedisDatabase, redisStore);
        host.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>())
            .Returns([new("id", Case1), new("tenantId", TenantA), new("status", "active")]);
        bool readAvailable = false;
        host.ProjectionRevisionReader.ReadAsync(
            Arg.Any<AcceptMemoryUnitIngestionCommand>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                observedMutations = _commandStore.MutationCount;
                var committed = _commandStore.Submissions.Single();
                bool matches = Equals(call.ArgAt<AcceptMemoryUnitIngestionCommand>(0), committed.Command)
                    && call.ArgAt<string>(1) == committed.MessageId && call.ArgAt<string>(2) == committed.ActorId;
                return readAvailable ? (matches ? recoveredRevision : null, !matches) : (null, false);
            });

        IDaprWorkflowClient workflowClient = Substitute.For<IDaprWorkflowClient>();
        WorkflowState? started = null;
        var dispatchEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDispatch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        workflowClient.GetWorkflowStateAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(started!));
        workflowClient.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), Arg.Any<string>(), Arg.Any<IngestionInput>(),
            Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                dispatchEntered.SetResult();
                await releaseDispatch.Task.WaitAsync(token);
                string unit = call.ArgAt<string>(1);
                started = CreateWorkflowState(unit, nameof(IngestionWorkflow), call.ArgAt<IngestionInput>(2));
                return unit;
            });
        IWorkflowPayloadStore payloadStore = Substitute.For<IWorkflowPayloadStore>();
        payloadStore.SaveAsync(Arg.Any<string>(), Arg.Any<string>(), WorkflowPayloadKind.SourceBytes,
            Arg.Any<ReadOnlyMemory<byte>>(), "source", Arg.Any<CancellationToken>())
            .Returns(call => IngestionPayloadClaimCheck.GetSourceReference(call.ArgAt<string>(1), originalFile)!);
        host.WorkflowPayloadStoreOverride = payloadStore;
        using WebApplicationFactory<Program> server = host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(workflowClient);
        }));
        using HttpClient client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(subject: Subject, tenants: [TenantA]));
        var owner = server.Services.GetRequiredService<Hexalith.Memories.Server.Admission.WorkAdmission>()
            .Tenant(Hexalith.Memories.Server.Admission.WorkAdmission.Partition(TenantA));
        owner.ReleaseUndispatchedAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromException<bool>(new IOException("release unavailable")));
        owner.ConfirmIngestionDispatchAsync(Arg.Any<string>(), "test-fence")
            .Returns(Task.FromException<bool>(new IOException("producer settlement lost")), Task.FromResult(true));
        long documents = 0;
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meter) =>
            {
                if (instrument.Meter.Name == MemoriesMeter.Name && instrument.Name == MemoriesMeter.IngestionDocumentsName)
                {
                    meter.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, count, _, _) => Interlocked.Add(ref documents, count));
        listener.Start();
        using HttpResponseMessage pending = await client.PostAsJsonAsync(url ? MemoriesRoutes.IngestUrl : MemoriesRoutes.Ingest, original, token);
        pending.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        observedMutations.ShouldBe(1);
        string unitId = pending.Headers.GetValues(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).Single();
        string operationId = pending.Headers.GetValues(V1IngestionAcceptanceCoordinator.OperationIdHeader).Single();
        string route = url ? MemoriesRoutes.ResumeIngestUrlPath(unitId, operationId) : MemoriesRoutes.ResumeIngestPath(unitId, operationId);

        async Task AssertPendingAsync(HttpResponseMessage response)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            response.Headers.RetryAfter.ShouldNotBeNull().Delta.ShouldBe(TimeSpan.FromSeconds(5));
            response.Headers.GetValues(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).Single().ShouldBe(unitId);
            response.Headers.GetValues(V1IngestionAcceptanceCoordinator.OperationIdHeader).Single().ShouldBe(operationId);
            var error = (await response.Content.ReadFromJsonAsync<ErrorResponse>(token)).ShouldNotBeNull();
            error.Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
            error.Suggestion.ShouldContain("both IDs and the original request");
        }

        await owner.Received(1).ReleaseUndispatchedAsync(unitId, Arg.Any<string>());
        await AssertPendingAsync(pending);

        using HttpResponseMessage unavailable = await client.PostAsJsonAsync(route, original, token);
        await AssertPendingAsync(unavailable);
        _commandStore.CallCount.ShouldBe(1);
        workflowClient.ReceivedCalls().ShouldBeEmpty();

        readAvailable = true;
        using var otherPrincipal = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(original) };
        otherPrincipal.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(subject: "another-operator", tenants: [TenantA]));
        using HttpResponseMessage principalDenied = await client.SendAsync(otherPrincipal, token);
        principalDenied.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var otherTenant = new HttpRequestMessage(HttpMethod.Post, route + "?tenantId=" + TenantB) { Content = JsonContent.Create(original) };
        otherTenant.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(subject: Subject, tenants: [TenantB]));
        using HttpResponseMessage tenantDenied = await client.SendAsync(otherTenant, token);
        tenantDenied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        JsonElement changed = url
            ? JsonSerializer.SerializeToElement(originalUrl with { Url = "https://example.test/different.txt" }, MemoriesJsonContext.Options)
            : JsonSerializer.SerializeToElement(originalFile with { ContentBytes = "mismatched bytes"u8.ToArray() }, MemoriesJsonContext.Options);
        using HttpResponseMessage different = await client.PostAsJsonAsync(route, changed, token);
        different.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        workflowClient.ReceivedCalls().ShouldBeEmpty();

        foreach (HttpResponseMessage refusal in new[] { principalDenied, different })
        {
            (await refusal.Content.ReadFromJsonAsync<ErrorResponse>(token)).ShouldNotBeNull().Code.ShouldBe("INGESTION_RESUME_REFUSED");
        }

        StubTenantActive(host, TenantB);
        host.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantB}:case:{Case2}", Arg.Any<CommandFlags>())
            .Returns([new("id", Case2), new("tenantId", TenantB), new("status", "active")]);
        JsonElement foreignBody = url
            ? JsonSerializer.SerializeToElement(originalUrl with { TenantId = TenantB, CaseId = Case2 }, MemoriesJsonContext.Options)
            : JsonSerializer.SerializeToElement(originalFile with { TenantId = TenantB, CaseId = Case2 }, MemoriesJsonContext.Options);
        using var replay = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(foreignBody) };
        replay.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(subject: Subject, tenants: [TenantB]));
        host.ProjectionRevisionReader.ClearReceivedCalls();
        host.RedisDatabase.ClearReceivedCalls();
        using HttpResponseMessage replayDenied = await client.SendAsync(replay, token);
        replayDenied.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await host.ProjectionRevisionReader.Received(1).ReadAsync(
            Arg.Is<AcceptMemoryUnitIngestionCommand>(command => command.TenantId == TenantB && command.CaseId == Case2),
            operationId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        host.ProjectionRevisionReader.ReceivedCalls().Count().ShouldBe(1);
        await host.RedisDatabase.DidNotReceive().HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>());
        workflowClient.ReceivedCalls().ShouldBeEmpty();
        _commandStore.CallCount.ShouldBe(1);

        foreach (HashEntry[] incomplete in new HashEntry[][]
        {
            [new("id", Case1), new("status", "active")],
            [new("id", Case1), new("tenantId", TenantA)],
            [new("id", Case1), new("tenantId", TenantA), new("status", "unknown")],
        })
        {
            host.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>()).Returns(incomplete);
            using HttpResponseMessage invalidCase = await client.PostAsJsonAsync(route, original, token);
            invalidCase.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        workflowClient.ReceivedCalls().ShouldBeEmpty();
        host.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>())
            .Returns([new("id", Case1), new("tenantId", TenantA), new("status", "active")]);
        // Hold the first caller after SET NX succeeds but before it can claim the actor lease.
        var reserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseReservation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!url)
        {
            RedisKey key = IngestDedupReservation.BuildReservationKey(TenantA, Case1, originalFile.SourceUri,
                IngestionAcceptanceIdentity.OperationIngestFile, null);
            host.RedisDatabase.StringSetAsync(key, Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), When.NotExists)
                .Returns(async call =>
                {
                    if (!redisStore.TryAdd(key.ToString(), call.Arg<RedisValue>().ToString())) { return false; }
                    reserved.SetResult();
                    await releaseReservation.Task.WaitAsync(token);
                    return true;
                });
        }

        Task<HttpResponseMessage> first = client.PostAsJsonAsync(route, original, token);
        try
        {
            if (!url)
            {
                (await Task.WhenAny(first, reserved.Task).WaitAsync(token)).ShouldBe(reserved.Task);
                using HttpResponseMessage competitor = await client.PostAsJsonAsync(route, original, token).WaitAsync(TimeSpan.FromSeconds(5), token);
                await AssertPendingAsync(competitor);
                workflowClient.ReceivedCalls().ShouldBeEmpty();
                releaseReservation.SetResult();
            }

            Task completed = await Task.WhenAny(first, dispatchEntered.Task).WaitAsync(token);
            completed.ShouldBe(dispatchEntered.Task);
            using HttpResponseMessage concurrent = await client.PostAsJsonAsync(route, original, token);
            await AssertPendingAsync(concurrent);
        }
        finally
        {
            releaseReservation.TrySetResult();
            releaseDispatch.TrySetResult();
        }

        using HttpResponseMessage accepted = await first;
        if (!url)
        {
            using HttpResponseMessage preflightWinner = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, original, token);
            preflightWinner.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            JsonElement body = await preflightWinner.Content.ReadFromJsonAsync<JsonElement>(token);
            body.GetProperty("memoryUnitId").GetString().ShouldBe(unitId);
            body.GetProperty("operationId").GetString().ShouldBe(operationId);
        }

        // The native case stream can prove a live case when the cache was evicted.
        host.RedisDatabase.HashGetAllAsync((RedisKey)$"{TenantA}:case:{Case1}", Arg.Any<CommandFlags>()).Returns(Array.Empty<HashEntry>());
        using HttpResponseMessage repeated = await client.PostAsJsonAsync(route, original, token);
        foreach (HttpResponseMessage response in new[] { accepted, repeated })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(token);
            body.GetProperty("memoryUnitId").GetString().ShouldBe(unitId);
            body.GetProperty("operationId").GetString().ShouldBe(operationId);
        }

        redisStore[SourcePublicationVisibility.Tombstone(TenantA, unitId)] = "deleted";
        using HttpResponseMessage tombstoned = await client.PostAsJsonAsync(route, original, token);
        tombstoned.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        _commandStore.CallCount.ShouldBe(1);
        _commandStore.MutationCount.ShouldBe(1);
        documents.ShouldBe(1);
        await workflowClient.ReceivedWithAnyArgs(1).ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
        await workflowClient.Received(1).ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), unitId,
            Arg.Is<IngestionInput>(input => input.Revision == recoveredRevision && input.AdmissionFence == "test-fence"),
            Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());
        await owner.Received(2).ConfirmIngestionDispatchAsync(unitId, "test-fence");
        workflowClient.ReceivedCalls().Count(call => call.GetMethodInfo().Name == "ScheduleNewWorkflowAsync").ShouldBe(1);
    }

    /// <summary>AC 1: First call, concurrent repeat, and post-restart retry with same token yield one mutation and identical IDs.</summary>
    [Fact]
    public async Task FileIngest_WithIdempotencyToken_FirstConcurrentAndRestartRetryYieldSingleMutationAndIdenticalIdentity()
    {
        StubTenantActive(TenantA);
        IngestionInput payload = IngestionInputFactory.Create(
            tenantId: TenantA,
            caseId: Case1,
            sourceUri: "file:///docs/spec.txt",
            contentBytes: Encoding.UTF8.GetBytes("authoritative payload bytes"),
            ingestedBy: "caller-supplied-actor") with
        {
            IdempotencyToken = "retry-token-1",
        };

        using HttpClient client = CreateAuthorizedClient(TenantA, subject: "auth-subject-1");
        CancellationToken ct = TestContext.Current.CancellationToken;

        // First call + concurrent repeat.
        Task<HttpResponseMessage> firstTask = client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, ct);
        Task<HttpResponseMessage> concurrentTask = client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, ct);
        HttpResponseMessage[] responses = await Task.WhenAll(firstTask, concurrentTask);
        using HttpResponseMessage first = responses[0];
        using HttpResponseMessage concurrent = responses[1];

        // Post-restart retry through a fresh EventStoreWebAppFactory host backed by the SAME EventStore command store.
        IIngestionWorkflowScheduler restartedScheduler = Substitute.For<IIngestionWorkflowScheduler>();
        restartedScheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call => (call.ArgAt<string>(0), true));
        using EventStoreWebAppFactory restartedFactory = new()
        {
            MemoriesCommandStore = _commandStore,
            IngestionWorkflowSchedulerOverride = restartedScheduler,
        };
        restartedFactory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "false";
        StubTenantActive(restartedFactory, TenantA);
        using HttpClient restartedClient = restartedFactory.CreateClient();
        restartedClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(subject: "auth-subject-1", tenants: [TenantA]));
        using HttpResponseMessage restartRetry = await restartedClient.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, ct);

        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        concurrent.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        restartRetry.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        IngestionAcceptedResponse body1 = (await first.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        IngestionAcceptedResponse body2 = (await concurrent.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        IngestionAcceptedResponse body3 = (await restartRetry.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;

        CaseAndMemoryUnitIdentifierValidator.IsValid(body1.MemoryUnitId).ShouldBeTrue();
        body1.OperationId.ShouldStartWith("ing-");
        body1.InstanceId.ShouldBe(body1.MemoryUnitId);
        body2.ShouldBe(body1);
        body3.ShouldBe(body1);
        first.Headers.Location!.ToString().ShouldBe($"/api/v1/ingest/{body1.InstanceId}");
        await _scheduler.Received().ScheduleAcceptedAdmittedAsync(body1.MemoryUnitId, Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), null);
        await restartedScheduler.Received(1).ScheduleAcceptedAdmittedAsync(body1.MemoryUnitId, Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), null);

        // Exactly one durable EventStore mutation, actor derived from authenticated principal, zero raw ContentBytes.
        _commandStore.MutationCount.ShouldBe(1);
        var recorded = _commandStore.Submissions[0];
        recorded.ActorId.ShouldStartWith("v1-sub-");
        recorded.ActorId.ShouldNotBe("caller-supplied-actor");
        AcceptMemoryUnitIngestionCommand cmd = recorded.Command.ShouldBeOfType<AcceptMemoryUnitIngestionCommand>();
        cmd.PayloadByteLength.ShouldBe(payload.ContentBytes!.LongLength);
        cmd.PayloadSha256.ShouldNotBeNullOrWhiteSpace();
        cmd.OperationScope.ShouldBe(IngestionAcceptanceIdentity.OperationIngestFile);
        JsonSerializer.Serialize(cmd, MemoriesJsonContext.Options).ShouldNotContain("authoritative payload bytes");
    }

    /// <summary>AC 2: URL ingestion supports optional IdempotencyToken (including concurrent repeats, AC 3/AC 4 outcomes, and command fields), preserves tokenless V1 compatibility, and validates invalid inputs before acceptance.</summary>
    [Fact]
    public async Task UrlIngest_WithOptionalToken_TokenlessCompatibility_AndInvalidTokenValidation()
    {
        StubTenantActive(TenantA);
        using HttpClient client = CreateAuthorizedClient(TenantA, subject: "url-principal-1");
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Populated token: deterministic identity across concurrent repeats and retry + Location + emitted command fields.
        UrlIngestionRequest withToken = new()
        {
            TenantId = TenantA,
            CaseId = Case1,
            Url = "https://example.com/article",
            IngestedBy = "caller-supplied-url-actor",
            IdempotencyToken = "url-idem-1",
        };
        Task<HttpResponseMessage> urlConcurrent1 = client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withToken, MemoriesJsonContext.Options, ct);
        Task<HttpResponseMessage> urlConcurrent2 = client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withToken, MemoriesJsonContext.Options, ct);
        HttpResponseMessage[] urlResponses = await Task.WhenAll(urlConcurrent1, urlConcurrent2);
        using HttpResponseMessage r1 = urlResponses[0];
        using HttpResponseMessage r2 = urlResponses[1];
        r1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        r2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        UrlIngestionResponse u1 = (await r1.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        UrlIngestionResponse u2 = (await r2.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        CaseAndMemoryUnitIdentifierValidator.IsValid(u1.MemoryUnitId).ShouldBeTrue();
        u1.MemoryUnitId.ShouldBe(u1.InstanceId);
        u1.OperationId.ShouldNotBeNullOrWhiteSpace();
        r1.Headers.Location!.ToString().ShouldBe($"/api/v1/ingest/{u1.InstanceId}");
        u2.ShouldBe(u1);
        _commandStore.MutationCount.ShouldBe(1);
        var urlSub = _commandStore.Submissions[0];
        urlSub.ActorId.ShouldStartWith("v1-sub-");
        AcceptMemoryUnitIngestionCommand urlCmd = urlSub.Command.ShouldBeOfType<AcceptMemoryUnitIngestionCommand>();
        urlCmd.OperationScope.ShouldBe(IngestionAcceptanceIdentity.OperationIngestUrl);
        urlCmd.SourceType.ShouldBe(SourceType.Url);
        urlCmd.PayloadSha256.ShouldBeNull();
        urlCmd.PayloadByteLength.ShouldBe(0);

        // 1b. URL AC 3 rejection/uncertainty + AC 4 scheduling-failure recovery.
        UrlIngestionRequest ac3Url = withToken with { IdempotencyToken = "url-ac3-tok" };
        _commandStore.Handler = (_, _, _, msgId, _, _) => Task.FromResult(CommandAcceptanceResult.Rejected(msgId, isConflict: false, "domain-rejected"));
        using (HttpResponseMessage urlRej = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, ac3Url, MemoriesJsonContext.Options, ct))
        {
            urlRej.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await urlRej.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_COMMAND_REJECTED");
        }

        _commandStore.Handler = (_, _, _, msgId, _, _) => Task.FromResult(CommandAcceptanceResult.Uncertain(msgId, "gateway-timeout", retryAfterSeconds: 4));
        using (HttpResponseMessage urlUnc = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, ac3Url, MemoriesJsonContext.Options, ct))
        {
            urlUnc.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            urlUnc.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(4));
            (await urlUnc.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_ACCEPTANCE_UNCERTAIN");
        }

        _commandStore.Handler = null;
        UrlIngestionRequest ac4Url = withToken with { IdempotencyToken = "url-ac4-tok" };
        int urlSchedAttempt = 0;
        _scheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call => Interlocked.Increment(ref urlSchedAttempt) == 1
                ? Task.FromException<(string, bool)>(new InvalidOperationException("transient-url-schedule-outage"))
                : Task.FromResult((call.ArgAt<string>(0), true)));
        using (HttpResponseMessage urlSchedFail = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, ac4Url, MemoriesJsonContext.Options, ct))
        {
            urlSchedFail.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await urlSchedFail.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
            string failedUrlUnit = urlSchedFail.Headers.GetValues(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).Single();
            string failedUrlOp = urlSchedFail.Headers.GetValues(V1IngestionAcceptanceCoordinator.OperationIdHeader).Single();
            using HttpResponseMessage urlSchedRetry = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, ac4Url, MemoriesJsonContext.Options, ct);
            urlSchedRetry.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            UrlIngestionResponse recoveredUrl = (await urlSchedRetry.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
            recoveredUrl.MemoryUnitId.ShouldBe(failedUrlUnit);
            recoveredUrl.OperationId.ShouldBe(failedUrlOp);
        }

        _scheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call => (call.ArgAt<string>(0), true));

        // 2. Omitted/null AND whitespace-only tokens: preserve V1 compatibility with fresh identities per call.
        UrlIngestionRequest withoutToken = new()
        {
            TenantId = TenantA,
            CaseId = Case1,
            Url = "https://example.com/article",
            IngestedBy = "user-1",
        };
        using HttpResponseMessage t1 = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withoutToken, MemoriesJsonContext.Options, ct);
        using HttpResponseMessage t2 = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withoutToken with { IdempotencyToken = "   " }, MemoriesJsonContext.Options, ct);
        t1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        t2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        UrlIngestionResponse ut1 = (await t1.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        UrlIngestionResponse ut2 = (await t2.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        ut1.MemoryUnitId.ShouldNotBe(ut2.MemoryUnitId);
        ut1.OperationId.ShouldNotBe(ut2.OperationId);

        // 3. Invalid tokens (>200 chars or control chars) AND overlong CaseId/Url bounds fail 400 INVALID_INPUT before EventStore acceptance.
        int callsBeforeInvalid = _commandStore.CallCount;
        foreach (string badToken in new[] { new string('x', 201), "bad\ntoken", "bad\u0000token" })
        {
            using HttpResponseMessage bad = await client.PostAsJsonAsync(
                MemoriesRoutes.IngestUrl,
                withoutToken with { IdempotencyToken = badToken },
                MemoriesJsonContext.Options,
                ct);
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            ErrorResponse error = (await bad.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!;
            error.Code.ShouldBe("INVALID_INPUT");
        }

        using (HttpResponseMessage badCaseId = await client.PostAsJsonAsync(
            MemoriesRoutes.IngestUrl,
            withoutToken with { CaseId = new string('c', 513) },
            MemoriesJsonContext.Options,
            ct))
        {
            badCaseId.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await badCaseId.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INVALID_INPUT");
        }

        using (HttpResponseMessage badUrlLength = await client.PostAsJsonAsync(
            MemoriesRoutes.IngestUrl,
            withoutToken with { Url = "https://example.com/" + new string('u', 4100) },
            MemoriesJsonContext.Options,
            ct))
        {
            badUrlLength.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await badUrlLength.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INVALID_INPUT");
        }

        _commandStore.CallCount.ShouldBe(callsBeforeInvalid);

        // 4. Whitespace-only IdempotencyToken > 200 chars and caller-supplied FailedRetry on POST /api/v1/ingest fail 400 INVALID_INPUT before EventStore.
        IngestionInput whitespaceOverflow = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with
        {
            IdempotencyToken = new string(' ', 201),
        };
        using HttpResponseMessage badFileToken = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, whitespaceOverflow, MemoriesJsonContext.Options, ct);
        badFileToken.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badFileToken.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INVALID_INPUT");

        IngestionInput callerFailedRetry = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with
        {
            FailedRetry = new FailedIngestionRetry("prev-wf", "mu-prev"),
        };
        using HttpResponseMessage badFailedRetry = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, callerFailedRetry, MemoriesJsonContext.Options, ct);
        badFailedRetry.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badFailedRetry.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INVALID_INPUT");

        _commandStore.CallCount.ShouldBe(callsBeforeInvalid);
    }

    /// <summary>AC 3: EventStore domain rejection (422), idempotency conflict (409), uncertain outcome (503), and unrecognized outcome fail closed with zero reservation/scheduling and reconcile the committed mutation on retry.</summary>
    [Fact]
    public async Task EventStoreRejectionVsUncertainty_DistinctResponsesZeroSchedulingAndRetryReconciliation()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        ConcurrentDictionary<string, string> redisStore = StubInMemoryPreflightRedis();
        StubTenantActive(TenantA);
        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;
        IngestionInput request = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with { IdempotencyToken = "ac3-tok" };

        // Domain rejection -> 422 INGESTION_COMMAND_REJECTED.
        _commandStore.Handler = (_, _, _, msgId, _, _) => Task.FromResult(CommandAcceptanceResult.Rejected(msgId, isConflict: false, "domain-rejected"));
        using (HttpResponseMessage rejected = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct))
        {
            rejected.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await rejected.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_COMMAND_REJECTED");
        }

        // Idempotency conflict -> 409 INGESTION_IDEMPOTENCY_CONFLICT.
        _commandStore.Handler = (_, _, _, msgId, _, _) => Task.FromResult(CommandAcceptanceResult.Rejected(msgId, isConflict: true, "idempotency-conflict"));
        using (HttpResponseMessage conflict = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct))
        {
            conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await conflict.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_IDEMPOTENCY_CONFLICT");
        }

        // Unrecognized CommandAcceptanceOutcome fails closed to 503 INGESTION_ACCEPTANCE_UNCERTAIN with zero scheduling.
        _commandStore.Handler = (_, _, _, msgId, _, _) => Task.FromResult(new CommandAcceptanceResult((CommandAcceptanceOutcome)999, msgId));
        using (HttpResponseMessage unknownOutcome = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct))
        {
            unknownOutcome.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await unknownOutcome.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_ACCEPTANCE_UNCERTAIN");
        }

        // Uncertain acceptance AFTER EventStore actually committed the mutation (simulating response timeout after durable write).
        string? observedUncertainMessageId = null;
        _commandStore.Handler = async (tenantId, cmd, actorId, msgId, idemKey, token) =>
        {
            observedUncertainMessageId = msgId;
            // Persist the real mutation into the inner EventStore first, then simulate response loss / timeout.
            _commandStore.Handler = null;
            _ = await _commandStore.AcceptIdempotentAsync(tenantId, (AcceptMemoryUnitIngestionCommand)cmd, actorId, msgId, idemKey, token);
            return CommandAcceptanceResult.Uncertain(msgId, "gateway-timeout", retryAfterSeconds: 9);
        };
        using (HttpResponseMessage uncertain = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct))
        {
            uncertain.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            uncertain.Headers.RetryAfter.ShouldNotBeNull();
            uncertain.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(9));
            (await uncertain.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_ACCEPTANCE_UNCERTAIN");
        }

        // Zero scheduling AND zero preflight reservation/cleanup across all non-accepted outcomes.
        _scheduler.ReceivedCalls().ShouldBeEmpty();
        redisStore.ShouldBeEmpty();
        await _factory.RedisDatabase.DidNotReceive().StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<When>());
        await _factory.RedisDatabase.DidNotReceive().ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>());
        _commandStore.MutationCount.ShouldBe(1);

        // Retry with same token reconciles the ALREADY-COMMITTED mutation without a second mutation and schedules once.
        using HttpResponseMessage reconciled = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct);
        reconciled.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted = (await reconciled.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        accepted.OperationId.ShouldBe(observedUncertainMessageId);
        _commandStore.MutationCount.ShouldBe(1);
        await _scheduler.Received(1).ScheduleAcceptedAdmittedAsync(accepted.MemoryUnitId, Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), null);
    }

    /// <summary>AC 4: Durable EventStore acceptance followed by transient scheduling failure returns 503 pending recovery without rollback, releases its owned preflight lease via Lua DEL, and resumes on retry.</summary>
    [Fact]
    public async Task AcceptedThenSchedulingFails_PreservesEventStoreCommitReleasesLeaseAndResumesOnRetry()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        ConcurrentDictionary<string, string> redisStore = StubInMemoryPreflightRedis();
        StubTenantActive(TenantA);

        int scheduleAttempt = 0;
        _scheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call =>
            {
                if (Interlocked.Increment(ref scheduleAttempt) == 1)
                {
                    return Task.FromException<(string, bool)>(new InvalidOperationException("transient-dapr-outage"));
                }

                return Task.FromResult((call.ArgAt<string>(0), true));
            });

        IngestionInput request = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with { IdempotencyToken = "ac4-recover" };
        string reservationKey = IngestDedupReservation.BuildReservationKey(
            TenantA, Case1, request.SourceUri, IngestionAcceptanceIdentity.OperationIngestFile, request.IdempotencyToken);
        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // First call: EventStore accepts, scheduler throws -> 503 INGESTION_SCHEDULING_PENDING_RECOVERY + headers + owned lease deleted via Lua DEL.
        using HttpResponseMessage failedSchedule = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct);
        failedSchedule.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        failedSchedule.Headers.Contains("Retry-After").ShouldBeTrue();
        string headerUnitId = failedSchedule.Headers.GetValues(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).Single();
        string headerOpId = failedSchedule.Headers.GetValues(V1IngestionAcceptanceCoordinator.OperationIdHeader).Single();
        (await failedSchedule.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code
            .ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
        _commandStore.MutationCount.ShouldBe(1);
        redisStore.ContainsKey(reservationKey).ShouldBeFalse();
        await _factory.RedisDatabase.Received(1).ScriptEvaluateAsync(
            Arg.Is<string>(s => s.Contains("DEL", StringComparison.Ordinal)),
            Arg.Is<RedisKey[]>(keys => keys.Length == 1 && keys[0] == (RedisKey)reservationKey),
            Arg.Any<RedisValue[]>(),
            Arg.Any<CommandFlags>());

        // Retry with same token: EventStore confirms without a second mutation, scheduling succeeds with original IDs and promotes lease.
        using HttpResponseMessage retry = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct);
        retry.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted = (await retry.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        accepted.MemoryUnitId.ShouldBe(headerUnitId);
        accepted.OperationId.ShouldBe(headerOpId);
        _commandStore.MutationCount.ShouldBe(1);
        redisStore.TryGetValue(reservationKey, out string? promotedLease).ShouldBeTrue();
        promotedLease!.ShouldContain("|scheduled|");
    }

    /// <summary>Pass 1 &amp; 2 preflight race safety: bounded pending TTL, non-wedging pending fallthrough, OCE lease cleanup, promote-false/RedisException resilience, tokenless post-EventStore DuplicateInFlight fallthrough, and tokenless URL compatibility.</summary>
    [Fact]
    public async Task PreflightRaces_PendingLeaseFallsThroughIdempotently_TokenlessUrlStaysFresh_AndOceReleasesLease()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupTtl"] = "00:05:00";
        ConcurrentDictionary<string, string> redisStore = StubInMemoryPreflightRedis();
        StubTenantActive(TenantA);

        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Same-token race: block attempt 1 inside ScheduleAsync so lease stays "pending" (TTL capped at <= 30s despite 5m PreflightDedupTtl).
        TaskCompletionSource scheduleEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseSchedule = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int raceScheduleCalls = 0;
        _scheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(async call =>
            {
                if (Interlocked.Increment(ref raceScheduleCalls) == 1)
                {
                    scheduleEntered.TrySetResult();
                    await releaseSchedule.Task;
                }

                return (call.ArgAt<string>(0), true);
            });

        IngestionInput tokenRequest = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///race/token.txt") with
        {
            IdempotencyToken = "race-tok",
        };
        IngestionAcceptedResponse accepted1;
        Task<HttpResponseMessage> attempt1Task = client.PostAsJsonAsync(MemoriesRoutes.Ingest, tokenRequest, MemoriesJsonContext.Options, ct);
        try
        {
            await scheduleEntered.Task.WaitAsync(ct);

            // Verify pending reservation used bounded TTL == 30s (capped from 5m PreflightDedupTtl).
            var setCalls = _factory.RedisDatabase.ReceivedCalls()
                .Where(call => call.GetMethodInfo().Name == nameof(IDatabase.StringSetAsync))
                .ToArray();
            setCalls.ShouldNotBeEmpty();
            ((TimeSpan?)setCalls[0].GetArguments()[2])!.Value.ShouldBe(TimeSpan.FromSeconds(30));

            // Attempt 2 arrives while attempt 1 holds a "pending" lease -> falls through to idempotent scheduler (does not wedge in 503!).
            using HttpResponseMessage attempt2 = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, tokenRequest, MemoriesJsonContext.Options, ct);
            attempt2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            IngestionAcceptedResponse accepted2 = (await attempt2.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;

            // Let attempt 1 finish scheduling and promote lease to "scheduled" with full 300000ms (5m) TTL.
            releaseSchedule.TrySetResult();
            using HttpResponseMessage attempt1 = await attempt1Task;
            attempt1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            accepted1 = (await attempt1.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
            accepted2.ShouldBe(accepted1);
            _commandStore.MutationCount.ShouldBe(1);
        }
        finally
        {
            releaseSchedule.TrySetResult();
        }

        var promoteCall = _factory.RedisDatabase.ReceivedCalls()
            .First(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync)
                && ((string)call.GetArguments()[0]!).Contains("'PX'", StringComparison.Ordinal));
        ((RedisValue[])promoteCall.GetArguments()[2]!)[2].ToString().ShouldBe("300000");

        // Attempt 3 arrives after promotion -> short-circuits via scheduled lease without calling scheduler again.
        int callsBeforeAttempt3 = raceScheduleCalls;
        using HttpResponseMessage attempt3 = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, tokenRequest, MemoriesJsonContext.Options, ct);
        attempt3.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await attempt3.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!.ShouldBe(accepted1);
        raceScheduleCalls.ShouldBe(callsBeforeAttempt3);

        // 2. OperationCanceledException from ScheduleAsync (internal timeout) releases owned pending lease and returns 503.
        _scheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(_ => Task.FromException<(string, bool)>(new OperationCanceledException("internal-dapr-timeout")));
        IngestionInput oceRequest = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///race/oce.txt") with
        {
            IdempotencyToken = "oce-tok",
        };
        string oceKey = IngestDedupReservation.BuildReservationKey(TenantA, Case1, "file:///race/oce.txt", IngestionAcceptanceIdentity.OperationIngestFile, "oce-tok");
        using HttpResponseMessage oceResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, oceRequest, MemoriesJsonContext.Options, ct);
        oceResp.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await oceResp.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
        redisStore.ContainsKey(oceKey).ShouldBeFalse();

        // 2b. PromoteToScheduledAsync returning false (lease evicted/replaced) triggers best-effort owned release AND still returns 202 Accepted.
        string promoteFalseUri = "file:///race/promote-false.txt";
        string promoteFalseKey = IngestDedupReservation.BuildReservationKey(TenantA, Case1, promoteFalseUri, IngestionAcceptanceIdentity.OperationIngestFile, "promote-false-tok");
        _scheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call =>
            {
                // Overwrite key during scheduling so CAS promotion returns 0 (false).
                redisStore[promoteFalseKey] = IngestDedupReservation.FormatLeaseValue("acq-other", "pending", "mu-other", "op-other");
                return Task.FromResult((call.ArgAt<string>(0), true));
            });
        int delCallsBeforePromoteFalse = _factory.RedisDatabase.ReceivedCalls()
            .Count(c => c.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync)
                && ((string)c.GetArguments()[0]!).Contains("DEL", StringComparison.Ordinal));
        IngestionInput promoteFalseReq = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: promoteFalseUri) with
        {
            IdempotencyToken = "promote-false-tok",
        };
        using HttpResponseMessage promoteFalseResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, promoteFalseReq, MemoriesJsonContext.Options, ct);
        promoteFalseResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        _factory.RedisDatabase.ReceivedCalls()
            .Count(c => c.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync)
                && ((string)c.GetArguments()[0]!).Contains("DEL", StringComparison.Ordinal))
            .ShouldBeGreaterThan(delCallsBeforePromoteFalse);

        // 2c. PromoteToScheduledAsync encountering RedisException still returns 202 Accepted (never fails already-scheduled workflow).
        _scheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call => Task.FromResult((call.ArgAt<string>(0), true)));
        _factory.RedisDatabase.ScriptEvaluateAsync(
                Arg.Is<string>(s => s.Contains("'PX'", StringComparison.Ordinal)),
                Arg.Any<RedisKey[]>(),
                Arg.Any<RedisValue[]>(),
                Arg.Any<CommandFlags>())
            .Returns(_ => Task.FromException<RedisResult>(new RedisConnectionException(ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "redis-promote-down")));
        IngestionInput promoteErrReq = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///race/promote-err.txt") with
        {
            IdempotencyToken = "promote-err-tok",
        };
        using HttpResponseMessage promoteErrResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, promoteErrReq, MemoriesJsonContext.Options, ct);
        promoteErrResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Restore in-memory Redis handlers after the forced RedisException sub-case.
        redisStore = StubInMemoryPreflightRedis();

        // 3. Tokenless file request with already-"scheduled" winner short-circuits BEFORE EventStore (zero orphaned mutation).
        string tokenlessUri = "file:///race/tokenless.txt";
        string tokenlessKey = IngestDedupReservation.BuildReservationKey(TenantA, Case1, tokenlessUri, IngestionAcceptanceIdentity.OperationIngestFile, null);
        redisStore[tokenlessKey] = IngestDedupReservation.FormatLeaseValue("acq-winner", "scheduled", "mu-winner-1", "op-winner-1");
        int commandCallsBeforeTokenless = _commandStore.CallCount;

        IngestionInput tokenlessRequest = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: tokenlessUri);
        using HttpResponseMessage tokenlessResponse = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, tokenlessRequest, MemoriesJsonContext.Options, ct);
        tokenlessResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse tokenlessBody = (await tokenlessResponse.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        tokenlessBody.MemoryUnitId.ShouldBe("mu-winner-1");
        tokenlessBody.OperationId.ShouldBe("op-winner-1");
        _commandStore.CallCount.ShouldBe(commandCallsBeforeTokenless);

        // 3b. Concurrent tokenless request whose pre-EventStore check misses, commits in EventStore, and then sees DuplicateInFlight
        // falls through to schedule its own committed memoryUnitId instead of orphaning it!
        string racingTokenlessUri = "file:///race/tokenless-post-es.txt";
        string racingTokenlessKey = IngestDedupReservation.BuildReservationKey(TenantA, Case1, racingTokenlessUri, IngestionAcceptanceIdentity.OperationIngestFile, null);
        _commandStore.Handler = async (t, c, a, m, k, token) =>
        {
            // Simulate a concurrent winner writing a scheduled lease between pre-EventStore check and TryReservePendingAsync.
            redisStore[racingTokenlessKey] = IngestDedupReservation.FormatLeaseValue("acq-racer", "scheduled", "mu-racer", "op-racer");
            _commandStore.Handler = null;
            return await _commandStore.AcceptIdempotentAsync(t, (AcceptMemoryUnitIngestionCommand)c, a, m, k, token);
        };
        IngestionInput racingTokenlessReq = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: racingTokenlessUri);
        using HttpResponseMessage racingTokenlessResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, racingTokenlessReq, MemoriesJsonContext.Options, ct);
        racingTokenlessResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse racingBody = (await racingTokenlessResp.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        racingBody.MemoryUnitId.ShouldNotBe("mu-racer");
        await _scheduler.Received(1).ScheduleAcceptedAdmittedAsync(racingBody.MemoryUnitId, Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), null);

        // 4. Tokenless URL request with PreflightDedupEnabled=true preserves AC 2 V1 compatibility (fresh distinct IDs per call).
        UrlIngestionRequest tokenlessUrl = new()
        {
            TenantId = TenantA,
            CaseId = Case1,
            Url = "https://example.com/tokenless-preflight-on",
            IngestedBy = "user-1",
        };
        using HttpResponseMessage url1Resp = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, tokenlessUrl, MemoriesJsonContext.Options, ct);
        using HttpResponseMessage url2Resp = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, tokenlessUrl, MemoriesJsonContext.Options, ct);
        url1Resp.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        url2Resp.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        UrlIngestionResponse url1 = (await url1Resp.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        UrlIngestionResponse url2 = (await url2Resp.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        url1.MemoryUnitId.ShouldNotBe(url2.MemoryUnitId);
        url1.OperationId.ShouldNotBe(url2.OperationId);
    }

    /// <summary>Pass 1 Finding #5: Fenced URL admission and stale refresh return 409 before any EventStore call.</summary>
    [Fact]
    public async Task PreEventStoreFences_FencedUrlAndStaleRefreshReturnConflictWithZeroEventStoreCalls()
    {
        StubTenantActive(TenantA);
        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Fenced URL returns 409 SOURCE_ADMISSION_CLOSED with zero EventStore calls.
        string closedSnapshot = JsonSerializer.Serialize(new
        {
            tenantId = TenantA,
            sourceUri = "https://example.com/fenced",
            version = "v-fenced",
            coverageComplete = true,
            coverageEvidenceId = "ev-fenced",
            admissionClosed = true,
            permanent = true,
            entries = Array.Empty<object>(),
        });
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns((RedisValue)closedSnapshot);

        UrlIngestionRequest fencedUrl = new()
        {
            TenantId = TenantA,
            CaseId = Case1,
            Url = "https://example.com/fenced",
            IngestedBy = "user-1",
            IdempotencyToken = "fenced-url-tok",
        };
        using HttpResponseMessage urlResp = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, fencedUrl, MemoriesJsonContext.Options, ct);
        urlResp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await urlResp.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("SOURCE_ADMISSION_CLOSED");
        _commandStore.CallCount.ShouldBe(0);

        // 2. Stale refresh returns 409 SOURCE_REVISION_STALE with zero EventStore calls.
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns(new RedisValue[] { (RedisValue)"mu-prior", RedisValue.Null, (RedisValue)"10", RedisValue.Null, RedisValue.Null, RedisValue.Null });
        _factory.RedisDatabase.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(false);

        IngestionInput staleRefresh = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///stale.txt") with
        {
            RefreshExistingSource = true,
            SourceRevisionNumber = 5,
            IdempotencyToken = "stale-refresh-tok",
            ExpectedMemoryUnitId = "mu-prior",
        };
        using HttpResponseMessage refreshResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, staleRefresh, MemoriesJsonContext.Options, ct);
        refreshResp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refreshResp.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("SOURCE_REVISION_STALE");
        _commandStore.CallCount.ShouldBe(0);
        await _factory.RedisDatabase.DidNotReceive().ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>());
        await _factory.FalkorDbDatabase.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
    }

    /// <summary>Pass 1 Finding #2: Real DaprIngestionWorkflowScheduler + SourceInventoryStore handle Unscheduled retries and already-completed post-restart retries.</summary>
    [Fact]
    public async Task RealSchedulerAndSourceInventory_RecoverUnscheduledAndCompletedRetriesWithoutErrorOrDoubleSchedule()
    {
        ConcurrentDictionary<string, string> redisStore = new(StringComparer.Ordinal);
        IDatabase db = CreateInMemoryRedisDatabase(redisStore);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        IQueryCursorCodec cursorCodec = Substitute.For<IQueryCursorCodec>();
        SourceInventoryStore inventory = new(redis, cursorCodec);

        IDaprWorkflowClient workflowClient = Substitute.For<IDaprWorkflowClient>();
        workflowClient.GetWorkflowStateAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<WorkflowState>(null!));
        workflowClient.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(1));

        IWorkflowPayloadStore payloadStore = Substitute.For<IWorkflowPayloadStore>();
        int prepareCalls = 0;
        payloadStore.SaveAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<WorkflowPayloadKind>(),
                Arg.Any<ReadOnlyMemory<byte>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (Interlocked.Increment(ref prepareCalls) == 1)
                {
                    return Task.FromException<WorkflowPayloadReference>(new InvalidOperationException("transient-claim-check-outage"));
                }

                return Task.FromResult(IngestionPayloadClaimCheck.GetSourceReference(
                    call.ArgAt<string>(1),
                    new IngestionInput
                    {
                        TenantId = call.ArgAt<string>(0),
                        CaseId = Case1,
                        SourceUri = "file:///real-scheduler.txt",
                        ContentBytes = call.ArgAt<ReadOnlyMemory<byte>>(3).ToArray(),
                        ContentType = "text/plain",
                        SourceType = SourceType.File,
                        IngestedBy = "user-1",
                    })!);
            });

        IIngestionWorkflowInFlightRegistry inFlight = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        IngestionWorkflowConfigurationCapture configCapture = new(
            Options.Create(new IngestionSettings()),
            Options.Create(new NaturalLanguageDescriptionOptions()));
        DaprIngestionWorkflowScheduler scheduler = new(
            workflowClient,
            payloadStore,
            configCapture,
            new WorkflowTraceContextCapture(),
            inFlight,
            TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance,
            sourceInventory: inventory);

        IngestionInput input = IngestionInputFactory.Create(
            tenantId: TenantA,
            caseId: Case1,
            sourceUri: "file:///real-scheduler.txt",
            contentBytes: Encoding.UTF8.GetBytes("scheduler retry bytes")) with
        {
            IdempotencyToken = "real-sched-tok",
        };
        (string unitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, input.IdempotencyToken);

        // 1. First attempt fails during claim-check -> SourceInventoryStore marks entry "Unscheduled".
        await Should.ThrowAsync<InvalidOperationException>(() => scheduler.ScheduleAsync(unitId, input, TestContext.Current.CancellationToken));

        // 2. Retry on the same unitId transitions ("Unscheduled", "Scheduling") -> "Scheduled" cleanly!
        string scheduledId = await scheduler.ScheduleAsync(unitId, input, TestContext.Current.CancellationToken);
        scheduledId.ShouldBe(unitId);
        await workflowClient.Received(1).ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow), unitId, Arg.Any<IngestionInput>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());

        // 3. Simulate workflow completion in SourceInventoryStore, then post-restart retry (Dapr state purged/null).
        await inventory.CompleteAsync(TenantA, input.SourceUri, unitId, Case1, unitId, TestContext.Current.CancellationToken);
        string completedRetryId = await scheduler.ScheduleAsync(unitId, input, TestContext.Current.CancellationToken);
        completedRetryId.ShouldBe(unitId);

        // Must NOT throw "source-inventory-producer-identity-terminal" and must NOT schedule a second workflow!
        await workflowClient.Received(1).ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow), unitId, Arg.Any<IngestionInput>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());

        // 4. Token-keyed workflow that completed as a sourceUri duplicate (MemoryUnitId != instanceId, State == "Completed") also reconciles idempotently without rescheduling.
        IngestionInput dupInput = input with { SourceUri = "file:///real-scheduler-dup.txt", IdempotencyToken = "real-sched-dup-tok" };
        (string dupUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, dupInput.IdempotencyToken);
        _ = await inventory.AdmitWithOwnershipAsync(dupUnitId, dupInput, TestContext.Current.CancellationToken);
        await inventory.CompleteAsync(TenantA, dupInput.SourceUri, dupUnitId, Case1, "mu-older-canonical", TestContext.Current.CancellationToken);
        string dupRetryId = await scheduler.ScheduleAsync(dupUnitId, dupInput, TestContext.Current.CancellationToken);
        dupRetryId.ShouldBe(dupUnitId);
        await workflowClient.DidNotReceive().ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow), dupUnitId, Arg.Any<IngestionInput>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());

        // 5. Deleted / TerminalVerified entries are rejected by BOTH scheduler.ScheduleAsync and inventory.SetSchedulingAsync.
        IngestionInput deletedInput = input with { SourceUri = "file:///real-scheduler-deleted.txt", IdempotencyToken = "real-sched-del-tok" };
        (string delUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, deletedInput.IdempotencyToken);
        _ = await inventory.AdmitWithOwnershipAsync(delUnitId, deletedInput, TestContext.Current.CancellationToken);
        await inventory.CompleteAsync(TenantA, deletedInput.SourceUri, delUnitId, Case1, delUnitId, TestContext.Current.CancellationToken);
        await inventory.MarkDeletedAsync(TenantA, delUnitId, TestContext.Current.CancellationToken);
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            scheduler.ScheduleAsync(delUnitId, deletedInput, TestContext.Current.CancellationToken)))
            .Message.ShouldBe("source-inventory-producer-identity-terminal");
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            inventory.SetSchedulingAsync(TenantA, deletedInput.SourceUri, delUnitId, "Scheduling", TestContext.Current.CancellationToken)))
            .Message.ShouldBe("source-inventory-scheduling-conflict");

        await inventory.FenceAsync(TenantA, input.SourceUri, permanent: true, TestContext.Current.CancellationToken);
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            inventory.SetSchedulingAsync(TenantA, input.SourceUri, unitId, "Scheduling", TestContext.Current.CancellationToken)))
            .Message.ShouldBe("source-inventory-admission-closed");
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            inventory.SetSchedulingAsync(TenantA, dupInput.SourceUri, dupUnitId, "Scheduling", TestContext.Current.CancellationToken)))
            .Message.ShouldBe("source-inventory-scheduling-conflict");

        // 6. Concurrent same-token race into DaprIngestionWorkflowScheduler: when ScheduleNewWorkflowAsync throws on loser
        // after winner already created the workflow, scheduler converges to unitId without deleting _inFlightRegistry!
        IngestionInput raceSchedInput = input with { SourceUri = "file:///real-scheduler-race.txt", IdempotencyToken = "real-sched-race-tok" };
        (string raceUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, raceSchedInput.IdempotencyToken);
        _ = await inventory.AdmitWithOwnershipAsync(raceUnitId, raceSchedInput, TestContext.Current.CancellationToken);
        await inventory.SetSchedulingAsync(TenantA, raceSchedInput.SourceUri, raceUnitId, "Scheduling", TestContext.Current.CancellationToken);

        WorkflowState existingWinnerState = CreateWorkflowState(
            raceUnitId,
            nameof(IngestionWorkflow),
            raceSchedInput with { SourceInventoryTracked = true });
        int raceGetStateCalls = 0;
        workflowClient.GetWorkflowStateAsync(raceUnitId, true, Arg.Any<CancellationToken>())
            .Returns(_ => Interlocked.Increment(ref raceGetStateCalls) == 1
                ? Task.FromResult<WorkflowState>(null!)
                : Task.FromResult(existingWinnerState));
        workflowClient.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), raceUnitId, Arg.Any<IngestionInput>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<string>(new InvalidOperationException("workflow-already-exists")));
        inFlight.ClearReceivedCalls();

        string convergedId = await scheduler.ScheduleAsync(raceUnitId, raceSchedInput, TestContext.Current.CancellationToken);
        convergedId.ShouldBe(raceUnitId);
        await inFlight.DidNotReceive().RemoveAsync(raceUnitId, Arg.Any<CancellationToken>());
    }

    /// <summary>Proves deleted, terminal-verified, fenced, failed/terminated/suspended, and unverified-completed workflows never converge or re-track in-flight.</summary>
    [Fact]
    public async Task RealSchedulerAndSourceInventory_RefusesConvergenceForDeletedTerminalVerifiedFencedAndFailedWorkflows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        ConcurrentDictionary<string, string> redisStore = new(StringComparer.Ordinal);
        IDatabase db = CreateInMemoryRedisDatabase(redisStore);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        SourceInventoryStore inventory = new(redis, Substitute.For<IQueryCursorCodec>());

        IDaprWorkflowClient workflowClient = Substitute.For<IDaprWorkflowClient>();
        IWorkflowPayloadStore payloadStore = Substitute.For<IWorkflowPayloadStore>();
        IIngestionWorkflowInFlightRegistry inFlight = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        IngestionWorkflowConfigurationCapture configCapture = new(
            Options.Create(new IngestionSettings()),
            Options.Create(new NaturalLanguageDescriptionOptions()));
        DaprIngestionWorkflowScheduler scheduler = new(
            workflowClient,
            payloadStore,
            configCapture,
            new WorkflowTraceContextCapture(),
            inFlight,
            TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance,
            sourceInventory: inventory);

        IngestionInput baseInput = IngestionInputFactory.Create(
            tenantId: TenantA,
            caseId: Case1,
            sourceUri: "file:///converge-guard-base.txt",
            contentBytes: Encoding.UTF8.GetBytes("convergence guard bytes"));

        // 1. Deleted entry: SetSchedulingAsync("Scheduled") throws, and both convergence methods refuse with zero TrackAsync calls.
        IngestionInput deletedInput = baseInput with { SourceUri = "file:///converge-deleted.txt", IdempotencyToken = "conv-del-tok" };
        (string delUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, deletedInput.IdempotencyToken);
        _ = await inventory.AdmitWithOwnershipAsync(delUnitId, deletedInput, ct);
        await inventory.SetSchedulingAsync(TenantA, deletedInput.SourceUri, delUnitId, "Scheduling", ct);
        await inventory.CompleteAsync(TenantA, deletedInput.SourceUri, delUnitId, Case1, delUnitId, ct);
        await inventory.MarkDeletedAsync(TenantA, delUnitId, ct);

        (await Should.ThrowAsync<InvalidOperationException>(() =>
            inventory.SetSchedulingAsync(TenantA, deletedInput.SourceUri, delUnitId, "Scheduled", ct)))
            .Message.ShouldBe("source-inventory-scheduling-conflict");

        workflowClient.GetWorkflowStateAsync(delUnitId, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CreateWorkflowState(delUnitId, nameof(IngestionWorkflow), deletedInput with { SourceInventoryTracked = true }, WorkflowRuntimeStatus.Running)));
        inFlight.ClearReceivedCalls();

        (await scheduler.TryConvergeExistingWorkflowAsync(delUnitId, deletedInput, ct)).ShouldBeFalse();
        (bool delAbsent, bool delConverged) = await scheduler.TryInspectOrConvergeAfterScheduleFailureAsync(delUnitId, deletedInput, ct);
        delAbsent.ShouldBeFalse();
        delConverged.ShouldBeFalse();
        await inFlight.DidNotReceiveWithAnyArgs().TrackAsync(default!, default);

        // 2. TerminalVerified entry: SetSchedulingAsync("Scheduled") throws, and both convergence methods refuse with zero TrackAsync calls.
        IngestionInput terminalInput = baseInput with { SourceUri = "file:///converge-terminal.txt", IdempotencyToken = "conv-term-tok" };
        (string termUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, terminalInput.IdempotencyToken);
        _ = await inventory.AdmitWithOwnershipAsync(termUnitId, terminalInput, ct);
        await inventory.SetSchedulingAsync(TenantA, terminalInput.SourceUri, termUnitId, "Scheduling", ct);
        await inventory.CompleteAsync(TenantA, terminalInput.SourceUri, termUnitId, Case1, termUnitId, ct);
        await inventory.RecordTerminalEvidenceAsync(
            TenantA,
            terminalInput.SourceUri,
            new SourceInventoryEntry(Case1, termUnitId, MemoryUnitId: termUnitId),
            ct);

        (await Should.ThrowAsync<InvalidOperationException>(() =>
            inventory.SetSchedulingAsync(TenantA, terminalInput.SourceUri, termUnitId, "Scheduled", ct)))
            .Message.ShouldBe("source-inventory-scheduling-conflict");

        workflowClient.GetWorkflowStateAsync(termUnitId, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CreateWorkflowState(termUnitId, nameof(IngestionWorkflow), terminalInput with { SourceInventoryTracked = true }, WorkflowRuntimeStatus.Running)));
        inFlight.ClearReceivedCalls();

        (await scheduler.TryConvergeExistingWorkflowAsync(termUnitId, terminalInput, ct)).ShouldBeFalse();
        (bool termAbsent, bool termConverged) = await scheduler.TryInspectOrConvergeAfterScheduleFailureAsync(termUnitId, terminalInput, ct);
        termAbsent.ShouldBeFalse();
        termConverged.ShouldBeFalse();
        await inFlight.DidNotReceiveWithAnyArgs().TrackAsync(default!, default);

        // 3. Fenced (AdmissionClosed) inventory: IsCompletedAdmissionAsync returns false and both convergence methods refuse with zero TrackAsync calls.
        IngestionInput fencedInput = baseInput with { SourceUri = "file:///converge-fenced.txt", IdempotencyToken = "conv-fence-tok" };
        (string fenceUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, fencedInput.IdempotencyToken);
        _ = await inventory.AdmitWithOwnershipAsync(fenceUnitId, fencedInput, ct);
        await inventory.CompleteAsync(TenantA, fencedInput.SourceUri, fenceUnitId, Case1, fenceUnitId, ct);
        await inventory.FenceAsync(TenantA, fencedInput.SourceUri, permanent: true, ct);

        (await inventory.IsCompletedAdmissionAsync(fenceUnitId, fencedInput, ct)).ShouldBeFalse();
        workflowClient.GetWorkflowStateAsync(fenceUnitId, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CreateWorkflowState(fenceUnitId, nameof(IngestionWorkflow), fencedInput with { SourceInventoryTracked = true }, WorkflowRuntimeStatus.Completed)));
        inFlight.ClearReceivedCalls();

        (await scheduler.TryConvergeExistingWorkflowAsync(fenceUnitId, fencedInput, ct)).ShouldBeFalse();
        (bool fenceAbsent, bool fenceConverged) = await scheduler.TryInspectOrConvergeAfterScheduleFailureAsync(fenceUnitId, fencedInput, ct);
        fenceAbsent.ShouldBeFalse();
        fenceConverged.ShouldBeFalse();
        await inFlight.DidNotReceiveWithAnyArgs().TrackAsync(default!, default);

        // 4. Failed / Terminated / Suspended / unverified-Completed runtime statuses on open inventory refuse convergence with zero TrackAsync calls.
        IngestionInput badStatusInput = baseInput with { SourceUri = "file:///converge-bad-status.txt", IdempotencyToken = "conv-status-tok" };
        (string badStatusUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, badStatusInput.IdempotencyToken);
        _ = await inventory.AdmitWithOwnershipAsync(badStatusUnitId, badStatusInput, ct);

        WorkflowRuntimeStatus[] refusedStatuses =
        [
            WorkflowRuntimeStatus.Failed,
            WorkflowRuntimeStatus.Terminated,
            WorkflowRuntimeStatus.Canceled,
            WorkflowRuntimeStatus.Suspended,
            WorkflowRuntimeStatus.Completed,
        ];
        foreach (WorkflowRuntimeStatus refusedStatus in refusedStatuses)
        {
            inFlight.ClearReceivedCalls();

            var tuple = new ProjectionRevision(3, 1, 1);
            workflowClient.GetWorkflowStateAsync(badStatusUnitId, true, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(CreateWorkflowState(badStatusUnitId, nameof(IngestionWorkflow),
                    badStatusInput with { SourceInventoryTracked = true, Revision = tuple }, refusedStatus)));
            (await Should.ThrowAsync<InvalidOperationException>(() =>
                scheduler.ScheduleAcceptedAsync(badStatusUnitId, badStatusInput, tuple, ct, null)))
                .Message.ShouldBe("accepted-ingestion-workflow-not-convergeable");
            workflowClient.GetWorkflowStateAsync(badStatusUnitId, true, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(CreateWorkflowState(badStatusUnitId, nameof(IngestionWorkflow), badStatusInput with { SourceInventoryTracked = true }, refusedStatus)));
            (await scheduler.TryConvergeExistingWorkflowAsync(badStatusUnitId, badStatusInput, ct)).ShouldBeFalse();
            (bool absent, bool converged) = await scheduler.TryInspectOrConvergeAfterScheduleFailureAsync(badStatusUnitId, badStatusInput, ct);
            absent.ShouldBeFalse();
            converged.ShouldBeFalse();
            await inFlight.DidNotReceiveWithAnyArgs().TrackAsync(default!, default);
        }

        // 5. End-to-end HTTP check: failed workflow observed after ScheduleNewWorkflowAsync failure returns non-202 (503).
        StubTenantActive(TenantA);
        IngestionInput httpFailedInput = baseInput with { SourceUri = "file:///converge-http-failed.txt", IdempotencyToken = "conv-http-failed-tok" };
        (string httpFailedUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, httpFailedInput.IdempotencyToken);
        ConcurrentDictionary<string, string> httpRedisStore = new(StringComparer.Ordinal);
        IDatabase httpDb = CreateInMemoryRedisDatabase(httpRedisStore);
        IConnectionMultiplexer httpRedis = Substitute.For<IConnectionMultiplexer>();
        httpRedis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(httpDb);
        SourceInventoryStore httpInventory = new(httpRedis, Substitute.For<IQueryCursorCodec>());
        IDaprWorkflowClient httpWfClient = Substitute.For<IDaprWorkflowClient>();
        int httpGetCalls = 0;
        httpWfClient.GetWorkflowStateAsync(httpFailedUnitId, true, Arg.Any<CancellationToken>())
            .Returns(_ => Interlocked.Increment(ref httpGetCalls) == 1
                ? Task.FromResult<WorkflowState>(null!)
                : Task.FromResult(CreateWorkflowState(httpFailedUnitId, nameof(IngestionWorkflow), httpFailedInput with { SourceInventoryTracked = true, Revision = new ProjectionRevision(1, 1, 1) }, WorkflowRuntimeStatus.Failed)));
        httpWfClient.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), httpFailedUnitId, Arg.Any<IngestionInput>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<string>(new InvalidOperationException("workflow-already-exists")));
        IWorkflowPayloadStore httpPayload = Substitute.For<IWorkflowPayloadStore>();
        httpPayload.SaveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<WorkflowPayloadKind>(), Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(IngestionPayloadClaimCheck.GetSourceReference(call.ArgAt<string>(1), httpFailedInput)!));
        IIngestionWorkflowInFlightRegistry httpInFlight = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        DaprIngestionWorkflowScheduler httpScheduler = new(
            httpWfClient,
            httpPayload,
            configCapture,
            new WorkflowTraceContextCapture(),
            httpInFlight,
            TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance,
            sourceInventory: httpInventory);

        using WebApplicationFactory<Program> failedConvergenceFactory = _factory.WithWebHostBuilder(webBuilder =>
        {
            webBuilder.ConfigureServices(services =>
            {
                ServiceDescriptor? existing = services.SingleOrDefault(d => d.ServiceType == typeof(IIngestionWorkflowScheduler));
                if (existing is not null)
                {
                    services.Remove(existing);
                }

                services.AddSingleton<IIngestionWorkflowScheduler>(httpScheduler);
            });
        });
        using HttpClient httpClient = failedConvergenceFactory.CreateClient();
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(subject: "operator-1", tenants: [TenantA]));

        using HttpResponseMessage failedResp = await httpClient.PostAsJsonAsync(MemoriesRoutes.Ingest, httpFailedInput, MemoriesJsonContext.Options, ct);
        failedResp.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await failedResp.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
    }

    /// <summary>AC 5: Matching IdempotencyToken across authorized tenants, cases, operations, casing, and Unicode forms yields distinct identities.</summary>
    [Fact]
    public async Task CrossScopeAndOrdinalTokenReuse_ProducesDistinctIdentitiesAcrossTenantCaseOperationAndTokenEncoding()
    {
        StubTenantActive(TenantA);
        StubTenantActive(TenantB);
        CancellationToken ct = TestContext.Current.CancellationToken;

        using HttpClient clientA = CreateAuthorizedClient(TenantA);
        using HttpClient clientB = CreateAuthorizedClient(TenantB);

        IngestionAcceptedResponse tenantACase1File = await PostFileAsync(clientA, TenantA, Case1, "Token-Cafe", ct);
        IngestionAcceptedResponse tenantBCase1File = await PostFileAsync(clientB, TenantB, Case1, "Token-Cafe", ct);
        IngestionAcceptedResponse tenantACase2File = await PostFileAsync(clientA, TenantA, Case2, "Token-Cafe", ct);
        IngestionAcceptedResponse lowerCaseFile = await PostFileAsync(clientA, TenantA, Case1, "token-cafe", ct);
        IngestionAcceptedResponse nfcTokenFile = await PostFileAsync(clientA, TenantA, Case1, "caf\u00e9", ct);
        IngestionAcceptedResponse nfdTokenFile = await PostFileAsync(clientA, TenantA, Case1, "cafe\u0301", ct);

        using HttpResponseMessage urlResp = await clientA.PostAsJsonAsync(
            MemoriesRoutes.IngestUrl,
            new UrlIngestionRequest
            {
                TenantId = TenantA,
                CaseId = Case1,
                Url = "https://example.com/same-token",
                IngestedBy = "user-1",
                IdempotencyToken = "Token-Cafe",
            },
            MemoriesJsonContext.Options,
            ct);
        urlResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        UrlIngestionResponse tenantACase1Url = (await urlResp.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;

        // Include RefreshExistingSource = true (OperationIngestRefresh) sharing the exact same token ("Token-Cafe")!
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns(call => new RedisValue[call.Arg<RedisKey[]>().Length]);
        _factory.RedisDatabase.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(false);
        _factory.RedisDatabase.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call => new RedisValue[call.Arg<RedisValue[]>().Length]);
        IngestionInput refreshInput = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///same-token-refresh.txt") with
        {
            IdempotencyToken = "Token-Cafe",
            RefreshExistingSource = true,
            SourceRevisionNumber = 1,
        };
        using HttpResponseMessage refreshResp = await clientA.PostAsJsonAsync(MemoriesRoutes.Ingest, refreshInput, MemoriesJsonContext.Options, ct);
        refreshResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse tenantACase1Refresh = (await refreshResp.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;

        string[] unitIds =
        [
            tenantACase1File.MemoryUnitId,
            tenantBCase1File.MemoryUnitId,
            tenantACase2File.MemoryUnitId,
            lowerCaseFile.MemoryUnitId,
            nfcTokenFile.MemoryUnitId,
            nfdTokenFile.MemoryUnitId,
            tenantACase1Url.MemoryUnitId!,
            tenantACase1Refresh.MemoryUnitId,
        ];
        string[] operationIds =
        [
            tenantACase1File.OperationId,
            tenantBCase1File.OperationId,
            tenantACase2File.OperationId,
            lowerCaseFile.OperationId,
            nfcTokenFile.OperationId,
            nfdTokenFile.OperationId,
            tenantACase1Url.OperationId!,
            tenantACase1Refresh.OperationId,
        ];

        unitIds.Distinct(StringComparer.Ordinal).Count().ShouldBe(unitIds.Length);
        operationIds.Distinct(StringComparer.Ordinal).Count().ShouldBe(operationIds.Length);
    }

    /// <summary>Covers RefreshExistingSource HTTP acceptance/retry (OperationIngestRefresh, single mutation, preflight bypass, refresh intent fields) and PayloadReference digest priority.</summary>
    [Fact]
    public async Task RefreshAndPayloadReference_EmitCompleteIntentFieldsBypassPreflightAndPrioritizePayloadReference()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        StubTenantActive(TenantA);
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns(call =>
            {
                RedisValue[] vals = new RedisValue[call.Arg<RedisKey[]>().Length];
                vals[0] = (RedisValue)"mu-prev";
                return vals;
            });
        _factory.RedisDatabase.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(false);
        _factory.RedisDatabase.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call => new RedisValue[call.Arg<RedisValue[]>().Length]);

        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. RefreshExistingSource = true: OperationIngestRefresh, single EventStore mutation across retries, preflight bypassed, refresh fields + MetadataSha256 captured.
        IngestionInput refresh = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///refresh-intent.txt") with
        {
            IdempotencyToken = "refresh-e2e-tok",
            RefreshExistingSource = true,
            SourceRevisionNumber = 3,
            ExpectedMemoryUnitId = "mu-prev",
            Metadata = new Dictionary<string, MetadataField>(StringComparer.Ordinal)
            {
                ["author"] = new("alice", MetadataOrigin.Human, 1.0f),
            },
        };
        using HttpResponseMessage r1 = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, refresh, MemoriesJsonContext.Options, ct);
        using HttpResponseMessage r2 = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, refresh, MemoriesJsonContext.Options, ct);
        r1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        r2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse b1 = (await r1.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        IngestionAcceptedResponse b2 = (await r2.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        b2.ShouldBe(b1);
        _commandStore.MutationCount.ShouldBe(1);
        await _factory.RedisDatabase.DidNotReceive().StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<When>());
        AcceptMemoryUnitIngestionCommand refreshCmd = _commandStore.Submissions[0].Command.ShouldBeOfType<AcceptMemoryUnitIngestionCommand>();
        refreshCmd.OperationScope.ShouldBe(IngestionAcceptanceIdentity.OperationIngestRefresh);
        refreshCmd.SourceRevisionNumber.ShouldBe(3);
        CaseAndMemoryUnitIdentifierValidator.IsValid(refreshCmd.MemoryUnitId).ShouldBeTrue();
        refreshCmd.ExpectedMemoryUnitId.ShouldBe("mu-prev");
        refreshCmd.MetadataSha256.ShouldBe(IngestionAcceptanceIdentity.ComputeMetadataSha256(refresh.Metadata));

        // 2. PayloadReference-only AND PayloadReference + ContentBytes prioritize PayloadReference digest/byte-length.
        string refSha = new string('d', 64);
        WorkflowPayloadReference payloadRef = new("mu-ref:sourcebytes:ref", refSha, 1234, WorkflowPayloadKind.SourceBytes, TenantA, "mu-ref");
        IngestionInput refOnly = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///ref-only.txt") with
        {
            ContentBytes = null,
            PayloadReference = payloadRef,
            IdempotencyToken = "ref-only-tok",
        };
        IngestionInput refAndBytes = refOnly with
        {
            ContentBytes = Encoding.UTF8.GetBytes("different inline bytes"),
            IdempotencyToken = "ref-priority-tok",
        };
        using HttpResponseMessage refOnlyResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, refOnly, MemoriesJsonContext.Options, ct);
        using HttpResponseMessage refAndBytesResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, refAndBytes, MemoriesJsonContext.Options, ct);
        refOnlyResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        refAndBytesResp.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        AcceptMemoryUnitIngestionCommand refOnlyCmd = _commandStore.Submissions[^2].Command.ShouldBeOfType<AcceptMemoryUnitIngestionCommand>();
        AcceptMemoryUnitIngestionCommand refPriorityCmd = _commandStore.Submissions[^1].Command.ShouldBeOfType<AcceptMemoryUnitIngestionCommand>();
        refOnlyCmd.PayloadSha256.ShouldBe(refSha);
        refOnlyCmd.PayloadByteLength.ShouldBe(1234);
        refPriorityCmd.PayloadSha256.ShouldBe(refSha);
        refPriorityCmd.PayloadByteLength.ShouldBe(1234);
    }

    /// <summary>Connected HTTP -> Coordinator -> real EventStoreMemoriesCommandStore + EventStoreGatewayClient + BoundWorkloadCommandProof.Verify + MemoryUnitAggregate AND HTTP -> real DaprIngestionWorkflowScheduler + SourceInventoryStore.</summary>
    [Fact]
    public async Task ConnectedHttpPipelines_ExerciseRealGatewayProofAndRealSchedulerSourceInventory()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // Pipeline A: HTTP -> V1IngestionAcceptanceCoordinator -> real EventStoreMemoriesCommandStore -> real EventStoreGatewayClient + BoundWorkloadCommandProof + MemoryUnitAggregate.
        using RSA rsa = RSA.Create(2048);
        var gatewayCapture = new MemoriesGatewayCapturingHandler();
        IIngestionWorkflowScheduler pipelineAScheduler = Substitute.For<IIngestionWorkflowScheduler>();
        pipelineAScheduler.ScheduleAcceptedAdmittedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<WorkReservation>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call => (call.ArgAt<string>(0), true));
        using (EventStoreWebAppFactory gatewayBase = new() { IngestionWorkflowSchedulerOverride = pipelineAScheduler })
        {
            gatewayBase.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "false";
            StubTenantActive(gatewayBase, TenantA);
            string pkcs8 = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
            using WebApplicationFactory<Program> gatewayFactory = gatewayBase.WithWebHostBuilder(webBuilder =>
            {
                webBuilder.UseSetting("Authentication:WorkloadIssuer:Workload", "memories");
                webBuilder.UseSetting("EventStore:CommandGateway:BaseAddress", "http://configured.invalid/target/");
                webBuilder.UseSetting("EventStore:CommandGateway:BoundCommand:PrivateKeyPkcs8Base64", pkcs8);
                webBuilder.UseSetting("DAPR_API_TOKEN", "owned-sidecar-token");
                webBuilder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IMemoriesCommandStore>();
                    services.AddSingleton<IMemoriesCommandStore, EventStoreMemoriesCommandStore>();
                    services.AddHttpClient<IEventStoreGatewayClient, EventStoreGatewayClient>()
                        .ConfigurePrimaryHttpMessageHandler(() => gatewayCapture);
                });
            });

            using HttpClient client = gatewayFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                ServerTestBearerToken.Create(subject: "connected-user", tenants: [TenantA]));
            IngestionInput payload = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///connected-gw.txt") with
            {
                IdempotencyToken = "connected-gw-tok",
            };
            using HttpResponseMessage response = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            IngestionAcceptedResponse accepted = (await response.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;

            gatewayCapture.Address.ShouldBe("http://configured.invalid/target/api/v1/commands/bound/workload");
            BoundWorkloadCommandRequest bound = JsonSerializer.Deserialize<BoundWorkloadCommandRequest>(gatewayCapture.Body!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            bound.PrincipalId.ShouldStartWith("v1-sub-");
            bound.Command.MessageId.ShouldBe(accepted.OperationId);
            string pubKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
            BoundWorkloadCommandProof.Verify(bound, gatewayCapture.CommandProof, "memories", pubKey, DateTimeOffset.UtcNow).ShouldBeTrue();
            AcceptMemoryUnitIngestionCommand parsedCmd = bound.Command.Payload.Deserialize<AcceptMemoryUnitIngestionCommand>(JsonSerializerOptions.Web)!;
            MemoryUnitAggregate.Handle(parsedCmd, state: null).IsSuccess.ShouldBeTrue();
        }

        // Pipeline B: HTTP -> V1IngestionAcceptanceCoordinator -> real DaprIngestionWorkflowScheduler + real SourceInventoryStore (using in-memory Redis store).
        ConcurrentDictionary<string, string> invRedis = new(StringComparer.Ordinal);
        IDaprWorkflowClient wfClient = Substitute.For<IDaprWorkflowClient>();
        wfClient.GetWorkflowStateAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<WorkflowState>(null!));
        wfClient.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(1));
        IWorkflowPayloadStore payloadStore = Substitute.For<IWorkflowPayloadStore>();
        payloadStore.SaveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<WorkflowPayloadKind>(), Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(new WorkflowPayloadReference(
                $"{call.ArgAt<string>(1)}:sourcebytes:ref",
                Convert.ToHexStringLower(SHA256.HashData(call.ArgAt<ReadOnlyMemory<byte>>(3).Span)),
                call.ArgAt<ReadOnlyMemory<byte>>(3).Length,
                WorkflowPayloadKind.SourceBytes,
                call.ArgAt<string>(0),
                call.ArgAt<string>(1))));
        using (EventStoreWebAppFactory realSchedBase = new() { WorkflowPayloadStoreOverride = payloadStore })
        {
            realSchedBase.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "false";
            ConfigureInMemoryDatabase(realSchedBase.RedisDatabase, invRedis);
            StubTenantActive(realSchedBase, TenantA);
            using WebApplicationFactory<Program> realSchedFactory = realSchedBase.WithWebHostBuilder(webBuilder =>
                webBuilder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IDaprWorkflowClient>();
                    services.AddSingleton(wfClient);
                }));

            using HttpClient client = realSchedFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                ServerTestBearerToken.Create(subject: "connected-sched-user", tenants: [TenantA]));
            IngestionInput payload = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///connected-sched.txt") with
            {
                IdempotencyToken = "connected-sched-tok",
            };
            using HttpResponseMessage resp1 = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, ct);
            resp1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            IngestionAcceptedResponse b1 = (await resp1.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
            await wfClient.Received(1).ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), b1.MemoryUnitId,
                Arg.Is<IngestionInput>(input => input.Revision == new ProjectionRevision(1, 1, 1)),
                Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());
        }
    }

    /// <summary>Key-aware unit tests for RefreshPublicationStore.ValidateBeforeAcceptanceAsync (including legacy unscoped fallback) and SourceInventoryStore.EnsureCanReopenAsync.</summary>
    [Fact]
    public async Task RefreshValidateBeforeAcceptanceAndEnsureCanReopen_EnforceKeysLegacyFallbackAndFenceInvariants()
    {
        ConcurrentDictionary<string, string> redisStore = new(StringComparer.Ordinal);
        IDatabase db = CreateInMemoryRedisDatabase(redisStore);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        SourceInventoryStore inventory = new(
            redis,
            new QueryCursorCodec(new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider(), "RefreshValidateTests"));
        RefreshPublicationStore refreshStore = new(redis, inventory, falkor);
        CancellationToken ct = TestContext.Current.CancellationToken;

        IngestionInput refreshInput = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///key-aware-refresh.txt") with
        {
            RefreshExistingSource = true,
            SourceRevisionNumber = 2,
            IdempotencyToken = "key-aware-tok",
            ExpectedMemoryUnitId = "mu-v1",
        };
        string sourceKey = DedupKeyBuilder.BuildKey(TenantA, Case1, refreshInput.SourceUri);
        string scopedTokenKey = DedupKeyBuilder.BuildTokenKey(TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestRefresh, refreshInput.IdempotencyToken);
        string legacyTokenKey = DedupKeyBuilder.BuildTokenKey(TenantA, Case1, refreshInput.IdempotencyToken);
        string digest = SourceRefreshProtocol.CreateIdentityDigest(
            refreshInput.SourceUri, refreshInput.ContentType, refreshInput.SourceRevisionNumber, refreshInput.Metadata, refreshInput.ContentBytes!);

        // 1. Pre-upgrade legacy unscoped duplicateCurrent retry succeeds read-only without mutations.
        redisStore[sourceKey] = "mu-v2";
        redisStore["refresh-version:" + sourceKey] = "2";
        redisStore[legacyTokenKey] = "mu-v2";
        redisStore["refresh-token-binding:" + legacyTokenKey] = digest;
        await Should.NotThrowAsync(() => refreshStore.ValidateBeforeAcceptanceAsync(refreshInput, ct));

        // 2. Scoped token key duplicateCurrent retry succeeds read-only; mismatched digest throws source-refresh-identity-mismatch.
        redisStore.Clear();
        redisStore[sourceKey] = "mu-v2";
        redisStore["refresh-version:" + sourceKey] = "2";
        redisStore[scopedTokenKey] = "mu-v2";
        redisStore["refresh-token-binding:" + scopedTokenKey] = digest;
        await Should.NotThrowAsync(() => refreshStore.ValidateBeforeAcceptanceAsync(refreshInput, ct));

        redisStore[sourceKey] = "mu-v1";
        redisStore["refresh-version:" + sourceKey] = "1";
        redisStore["refresh-token-binding:" + scopedTokenKey] = "wrong-digest";
        (await Should.ThrowAsync<InvalidOperationException>(() => refreshStore.ValidateBeforeAcceptanceAsync(refreshInput, ct)))
            .Message.ShouldBe("source-refresh-identity-mismatch");

        // 3. Predecessor mismatch throws source-refresh-predecessor-mismatch.
        redisStore.Clear();
        redisStore[sourceKey] = "mu-other-current";
        redisStore["refresh-version:" + sourceKey] = "1";
        (await Should.ThrowAsync<InvalidOperationException>(() => refreshStore.ValidateBeforeAcceptanceAsync(refreshInput, ct)))
            .Message.ShouldBe("source-refresh-predecessor-mismatch");

        // 4. SourceInventoryStore.EnsureCanReopenAsync: closed reconciled transient fence succeeds, permanent/wrong-version/non-deleted fail.
        redisStore.Clear();
        string reopenUri = "file:///reopen-check.txt";
        await inventory.FenceAsync(TenantA, reopenUri, permanent: false, ct);
        SourceInventoryPage fencedPage = await inventory.ReadAsync(TenantA, reopenUri, null, 10, ct);
        await inventory.ReconcileAsync(TenantA, reopenUri, fencedPage.Version, [], "ev-reopen-1", ct);
        SourceInventoryPage reconciledPage = await inventory.ReadAsync(TenantA, reopenUri, null, 10, ct);

        await Should.NotThrowAsync(() => inventory.EnsureCanReopenAsync(TenantA, reopenUri, reconciledPage.Version, ct));
        (await Should.ThrowAsync<InvalidOperationException>(() => inventory.EnsureCanReopenAsync(TenantA, reopenUri, "wrong-version", ct)))
            .Message.ShouldBe("source-inventory-reopen-rejected");

        await inventory.ReopenAsync(TenantA, reopenUri, reconciledPage.Version, ct);
        await Should.NotThrowAsync(() => inventory.EnsureCanReopenAsync(TenantA, reopenUri, reconciledPage.Version, ct));

        await inventory.FenceAsync(TenantA, reopenUri, permanent: true, ct);
        SourceInventoryPage permPage = await inventory.ReadAsync(TenantA, reopenUri, null, 10, ct);
        (await Should.ThrowAsync<InvalidOperationException>(() => inventory.EnsureCanReopenAsync(TenantA, reopenUri, permPage.Version, ct)))
            .Message.ShouldBe("source-inventory-reopen-rejected");
    }

    /// <summary>Pass 1 Finding #8: InMemoryMemoriesCommandStore is atomic under concurrency and detects payload conflicts.</summary>
    [Fact]
    public async Task InMemoryMemoriesCommandStore_ConcurrentSameKeyCommitsOnceAndRejectsPayloadConflict()
    {
        InMemoryMemoriesCommandStore store = new();
        AcceptMemoryUnitIngestionCommand command = new(
            TenantA, Case1, "mu-atomic", "ingest-file", "tok-atomic",
            "file:///atomic.txt", SourceType.File, "text/plain", "user-1", new string('a', 64), 10, null, null);

        Task<CommandAcceptanceResult>[] concurrent = Enumerable.Range(0, 16)
            .Select(_ => store.AcceptIdempotentAsync(TenantA, command, "actor-1", "ing-atomic", "v1ing-atomic", TestContext.Current.CancellationToken))
            .ToArray();
        CommandAcceptanceResult[] results = await Task.WhenAll(concurrent);

        store.MutationCount.ShouldBe(1);
        results.ShouldAllBe(r => r.Outcome == CommandAcceptanceOutcome.Accepted && r.OperationId == "ing-atomic");

        CommandAcceptanceResult conflict = await store.AcceptIdempotentAsync(
            TenantA,
            command with { PayloadSha256 = new string('f', 64) },
            "actor-1",
            "ing-atomic",
            "v1ing-atomic",
            TestContext.Current.CancellationToken);
        conflict.Outcome.ShouldBe(CommandAcceptanceOutcome.Rejected);
        conflict.IsConflict.ShouldBeTrue();
        store.MutationCount.ShouldBe(1);
    }

    /// <inheritdoc/>
    public void Dispose() => _factory.Dispose();

    private async Task<IngestionAcceptedResponse> PostFileAsync(
        HttpClient client,
        string tenantId,
        string caseId,
        string token,
        CancellationToken ct)
    {
        IngestionInput input = IngestionInputFactory.Create(tenantId: tenantId, caseId: caseId) with { IdempotencyToken = token };
        using HttpResponseMessage response = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, input, MemoriesJsonContext.Options, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return (await response.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
    }

    private HttpClient CreateAuthorizedClient(string tenantId, string subject = "operator-1")
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(subject: subject, tenants: [tenantId]));
        return client;
    }

    private void StubTenantActive(string tenantId)
        => StubTenantActive(_factory, tenantId);

    private static void StubTenantActive(EventStoreWebAppFactory factory, string tenantId)
    {
        TenantRegistryEntry entry = new(
            new TenantInfo(tenantId, tenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);

        factory.DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                Arg.Is<string>(key => key == $"tenant-registry-{tenantId}"),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(entry);
    }

    private static readonly JsonDaprSerializer DaprSerializer = new(MemoriesJsonContext.Options);
    private static readonly Type WorkflowMetadataType = Type.GetType(
        "Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow",
        throwOnError: true)!;

    private static WorkflowState CreateWorkflowState(
        string instanceId,
        string workflowName,
        IngestionInput input,
        WorkflowRuntimeStatus runtimeStatus = WorkflowRuntimeStatus.Running)
    {
        DateTime now = DateTime.UtcNow;
        object metadata = Activator.CreateInstance(
            WorkflowMetadataType,
            instanceId,
            workflowName,
            runtimeStatus,
            now,
            now,
            DaprSerializer)!;
        WorkflowMetadataType.GetProperty("SerializedInput")!.SetValue(metadata, DaprSerializer.Serialize(input));
        return (WorkflowState)Activator.CreateInstance(
            typeof(WorkflowState),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            args: [metadata],
            culture: null)!;
    }

    private ConcurrentDictionary<string, string> StubInMemoryPreflightRedis()
    {
        ConcurrentDictionary<string, string> store = new(StringComparer.Ordinal);
        ConfigureInMemoryDatabase(_factory.RedisDatabase, store);
        return store;
    }

    private static IDatabase CreateInMemoryRedisDatabase(ConcurrentDictionary<string, string> store)
    {
        IDatabase db = Substitute.For<IDatabase>();
        ConfigureInMemoryDatabase(db, store);
        return db;
    }

    /// <summary>Simulates the Redis inventory, producer scope and reservation operations used by ingestion endpoint tests.</summary>
    internal static void ConfigureInMemoryDatabase(IDatabase db, ConcurrentDictionary<string, string> store)
    {
        db.StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<When>())
            .Returns(call =>
            {
                string key = call.Arg<RedisKey>().ToString();
                string value = call.Arg<RedisValue>().ToString();
                if (call.Arg<When>() == When.NotExists)
                {
                    return store.TryAdd(key, value);
                }

                store[key] = value;
                return true;
            });
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(call => store.TryGetValue(call.Arg<RedisKey>().ToString(), out string? val)
                ? (RedisValue)val
                : RedisValue.Null);
        db.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns(call => call.Arg<RedisKey[]>()
                .Select(k => store.TryGetValue(k.ToString(), out string? val) ? (RedisValue)val : RedisValue.Null)
                .ToArray());
        db.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(call => store.ContainsKey(call.Arg<RedisKey>().ToString()));
        db.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call => new RedisValue[call.Arg<RedisValue[]>().Length]);
        db.SetMembersAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(call => store.TryGetValue(call.Arg<RedisKey>().ToString(), out string? members)
                ? members.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(static m => (RedisValue)m).ToArray()
                : []);
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call =>
            {
                string script = call.Arg<string>();
                RedisKey[] keys = call.Arg<RedisKey[]>();
                RedisValue[] values = call.Arg<RedisValue[]>();
                string key = keys[0].ToString();

                // IngestDedupReservation delete-if-owned script
                if (script.Contains("DEL", StringComparison.Ordinal))
                {
                    return store.TryRemove(KeyValuePair.Create(key, values[0].ToString()))
                        ? RedisResult.Create((RedisValue)1L)
                        : RedisResult.Create((RedisValue)0L);
                }

                // IngestDedupReservation promote-if-owned script
                if (script.Contains("'PX'", StringComparison.Ordinal))
                {
                    if (!long.TryParse(values[2].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long ttlMs)
                        || ttlMs < 1000L)
                    {
                        throw new ArgumentOutOfRangeException(nameof(values), "PX TTL argument must be an integer >= 1000ms.");
                    }

                    return store.TryUpdate(key, values[1].ToString(), values[0].ToString())
                        ? RedisResult.Create((RedisValue)1L)
                        : RedisResult.Create((RedisValue)0L);
                }

                // SourceInventoryStore insert / compare-exchange / issued-ownership scripts (wrapped by TenantIngestionOwnership)
                if (script.Contains("redis.call('SET',KEYS[1],ARGV[2])", StringComparison.Ordinal))
                {
                    string expected = values[0].ToString();
                    string replacement = values[1].ToString();
                    // Admission persists the case binding in the same turn as the source snapshot.
                    // A subsequent file schedule must observe the exact retained producer.
                    lock (store)
                    {
                        bool issuing = script.Contains("redis.call('SET',KEYS[8],scope)", StringComparison.Ordinal);
                        string? scope = issuing ? values[values[2].IsNullOrEmpty ? 11 : 10].ToString() : null;
                        if (issuing && store.TryGetValue(keys[7].ToString(), out string? previous) && previous != scope)
                        {
                            throw new RedisServerException("unit-ownership-producer-conflict");
                        }

                        bool saved = string.IsNullOrEmpty(expected)
                            ? store.TryAdd(key, replacement)
                            : store.TryUpdate(key, replacement, expected);
                        if (saved && issuing)
                        {
                            store[keys[7].ToString()] = scope!;
                        }

                        return RedisResult.Create((RedisValue)(saved ? 1L : 0L));
                    }
                }

                // SourceInventoryStore MarkDeletedAsync deletion receipt script
                if (script.Contains("redis.call('SET',KEYS[1],'1')", StringComparison.Ordinal))
                {
                    store[key] = "1";
                    return RedisResult.Create((RedisValue)1L);
                }

                // SourceInventoryStore retainAlias script
                if (script.Contains("SISMEMBER", StringComparison.Ordinal))
                {
                    string member = values[0].ToString();
                    _ = store.AddOrUpdate(
                        key,
                        member,
                        (_, existing) => existing.Split('\n', StringSplitOptions.RemoveEmptyEntries).Contains(member, StringComparer.Ordinal)
                            ? existing
                            : existing + "\n" + member);
                    return RedisResult.Create((RedisValue)1L);
                }

                throw new NotSupportedException($"Unrecognized Lua script in test Redis stub: {script}");
            });
    }
}
