// <copyright file="IngestionEndpointE2ETests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Ingestion;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.TestHelpers.Factories;
using Hexalith.Memories.Telemetry;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>Story 23.8 API-level coverage for file ingestion scheduling through the deterministic scheduler seam.</summary>
[Collection(TelemetryTestCollection.Name)]
public sealed class IngestionEndpointE2ETests : IDisposable
{
    private const string StoreName = "statestore";
    private const string TenantId = "tenant-a";
    private const string CaseId = "case-1";

    private readonly EventStoreWebAppFactory _factory = new();
    private readonly IIngestionWorkflowScheduler _scheduler = Substitute.For<IIngestionWorkflowScheduler>();

    public IngestionEndpointE2ETests()
    {
        _factory.IngestionWorkflowSchedulerOverride = _scheduler;
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "false";
    }

    [Theory]
    [InlineData(MemoriesRoutes.Ingest)]
    [InlineData(MemoriesRoutes.IngestUrl)]
    [InlineData(MemoriesRoutes.IngestDirectory)]
    public async Task PostIngest_MissingOrNullBody_ReturnsStructuredBadRequest(string path)
    {
        using HttpClient client = CreateAuthorizedClient();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using StringContent jsonNull = new("null", Encoding.UTF8, "application/json");

        foreach (HttpContent? content in new HttpContent?[] { null, jsonNull })
        {
            using HttpResponseMessage response = await client.PostAsync(path, content, cancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            ErrorResponse? error = await response.Content.ReadFromJsonAsync<ErrorResponse>(
                MemoriesJsonContext.Options, cancellationToken);
            error.ShouldNotBeNull().Code.ShouldBe("INVALID_INPUT");
            error.Message.ShouldBe("Request body is required.");
        }

        var audits = _factory.AuditLogs.Captures.Where(log => log.EventId == 7512).ToArray();
        audits.Length.ShouldBe(2);
        foreach (var capture in audits)
        {
            var audit = capture.AuditEvent.ShouldNotBeNull();
            audit.TenantId.ShouldBe(MemoriesMeter.RejectedTenantTag);
            audit.Outcome.ShouldBe(AccessTelemetryLog.OutcomeError);
            audit.ErrorCode.ShouldBe("INVALID_INPUT");
        }

        _scheduler.ReceivedCalls().ShouldBeEmpty();
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task PostIngest_WithValidFilePayload_SchedulesThroughIngestionWorkflowScheduler()
    {
        StubTenantActive();
        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/story-23-8.txt",
            contentBytes: Encoding.UTF8.GetBytes("workflow config determinism evidence"),
            ingestedBy: "qa@example.com",
            causationId: "cause-23-8",
            correlationId: "corr-23-8");
        _scheduler
            .ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(callInfo => callInfo.ArgAt<string>(0));
        using HttpClient client = CreateAuthorizedClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/ingest",
            request,
            MemoriesJsonContext.Options,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string instanceId = await ReadInstanceIdAsync(response);
        CaseAndMemoryUnitIdentifierValidator.IsValid(instanceId).ShouldBeTrue();
        response.Headers.Location.ShouldNotBeNull();
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/ingest/{instanceId}");

        await _scheduler.Received(1).ScheduleAcceptedAsync(
            instanceId,
            Arg.Is<IngestionInput>(input =>
                input!.TenantId == TenantId &&
                input.CaseId == CaseId &&
                input.SourceType == SourceType.File &&
                input.SourceUri == request.SourceUri &&
                input.IngestedBy == request.IngestedBy &&
                input.CausationId == request.CausationId &&
                input.CorrelationId == request.CorrelationId),
            Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), null);
    }

    [Theory]
    [InlineData(true, 6101)]
    [InlineData(false, 6102)]
    public async Task PostUrlProtectsSourceInEnqueueLogs(bool valid, int eventId)
    {
        StubTenantActive();
        _scheduler.ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call => call.ArgAt<string>(0));
        using HttpClient client = CreateAuthorizedClient();
        UrlIngestionRequest request = new()
        {
            TenantId = TenantId, CaseId = CaseId, Url = SignedUrlLogAssertions.Url,
            IngestedBy = valid ? "integration" : string.Empty,
        };
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/ingest/url", request,
            MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(valid ? HttpStatusCode.Accepted : HttpStatusCode.BadRequest);
        _factory.AuditLogs.Captures.ShouldContain(log => log.EventId == eventId);
        _factory.AuditLogs.Captures.ShouldProtectSource();
    }

    /// <summary>Configured HTTP file and URL entry points return the canonical ID and pass the generation through the scheduler seam.</summary>
    /// <param name="url">Whether to call the URL entry point.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfiguredHttpEntryPointsIssueCanonicalIdentifiers(bool url)
    {
        string generation = Guid.NewGuid().ToString("N");
        _factory.ConfigurationOverrides["Ingestion:OwnershipGeneration"] = generation;
        _factory.ConfigurationOverrides["Ingestion:OwnershipWriterExclusionEvidenceId"] = "owned-http-writers-excluded";
        StubTenantActive();
        _scheduler.ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), generation)
            .Returns(call => call.ArgAt<string>(0));
        using HttpClient client = CreateAuthorizedClient();
        using HttpResponseMessage response = url
            ? await client.PostAsJsonAsync("/api/v1/ingest/url", new UrlIngestionRequest { TenantId = TenantId, CaseId = CaseId,
                Url = "https://example.com/owned-qualification", IngestedBy = "owned-control" }, MemoriesJsonContext.Options, TestContext.Current.CancellationToken)
            : await client.PostAsJsonAsync("/api/v1/ingest", IngestionInputFactory.Create(tenantId: TenantId, caseId: CaseId),
                MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string returnedId = await ReadInstanceIdAsync(response);
        CaseAndMemoryUnitIdentifierValidator.IsValid(returnedId).ShouldBeTrue();
        await _scheduler.Received(1).ScheduleAcceptedAsync(returnedId,
            Arg.Is<IngestionInput>(input => input.TenantId == TenantId && input.CaseId == CaseId && input.SourceType == (url ? SourceType.Url : SourceType.File)),
            Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), generation);
    }

    [Fact]
    public async Task PostIngest_ExplicitRefreshAcknowledgesTheProducerProtocolOnlyAfterScheduling()
    {
        StubTenantActive();
        StubRefreshPrepareRedis(currentUnitId: "prior");
        _scheduler.ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null)).Returns("refresh-workflow");
        IngestionInput request = IngestionInputFactory.Create(tenantId: TenantId, caseId: CaseId) with
        { RefreshExistingSource = true, SourceRevisionNumber = 2, IdempotencyToken = "stable-refresh", ExpectedMemoryUnitId = "prior" };
        using HttpClient client = CreateAuthorizedClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/ingest", request,
            MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        response.Headers.GetValues(SourceRefreshProtocol.AcknowledgementHeader).ShouldBe([SourceRefreshProtocol.Version]);
        await _scheduler.Received(1).ScheduleAcceptedAsync(Arg.Is<string>(id => CaseAndMemoryUnitIdentifierValidator.IsValid(id)), Arg.Is<IngestionInput>(input =>
            input.RefreshExistingSource && input.SourceRevisionNumber == 2 && input.ExpectedMemoryUnitId == "prior"), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null));
        await _factory.RedisDatabase.DidNotReceive().ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>());
        await _factory.FalkorDbDatabase.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());

        // When refresh scheduling fails, X-Memories-Source-Refresh-Ack MUST be withheld.
        _scheduler.ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(Task.FromException<string>(new InvalidOperationException("transient-refresh-schedule-failure")));
        using HttpResponseMessage failedRefresh = await client.PostAsJsonAsync(
            "/api/v1/ingest",
            request with { IdempotencyToken = "stable-refresh-fail" },
            MemoriesJsonContext.Options,
            TestContext.Current.CancellationToken);
        failedRefresh.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        failedRefresh.Headers.Contains(SourceRefreshProtocol.AcknowledgementHeader).ShouldBeFalse();
        (await ReadJsonAsync<ErrorResponse>(failedRefresh)).Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
    }

    [Fact]
    public async Task PostIngest_RefreshWithPayloadReferenceOnly_ReturnsBadRequestWithoutScheduling()
    {
        IngestionInput request = IngestionInputFactory.Create(tenantId: TenantId, caseId: CaseId) with
        {
            ContentBytes = null,
            PayloadReference = new("owned-source", new string('a', 64), 3, WorkflowPayloadKind.SourceBytes, TenantId, "unit"),
            RefreshExistingSource = true, SourceRevisionNumber = 1, IdempotencyToken = "stable-refresh",
        };
        using HttpClient client = CreateAuthorizedClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/ingest", request,
            MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadJsonAsync<ErrorResponse>(response);
        error.Code.ShouldBe("INVALID_INPUT");
        error.Message.ShouldContain("requires inline ContentBytes");
        await _scheduler.DidNotReceive().ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null));
    }

    [Theory]
    [InlineData("source-inventory-reopen-rejected", "SOURCE_REOPEN_CONFLICT")]
    [InlineData("source-inventory-admission-closed", "SOURCE_ADMISSION_CLOSED")]
    [InlineData("source-refresh-identity-mismatch", "SOURCE_REVISION_IDENTITY_MISMATCH")]
    [InlineData("source-refresh-predecessor-mismatch", "SOURCE_REVISION_CONFLICT")]
    public async Task PostIngest_RefreshAcrossNewFence_ReturnsConflict(string failure, string code)
    {
        var commandStore = new RecordingCommandStore();
        _factory.MemoriesCommandStore = commandStore;
        StubTenantActive();
        if (failure == "source-inventory-admission-closed")
        {
            string closedSnapshot = JsonSerializer.Serialize(new
            {
                tenantId = TenantId,
                sourceUri = "file:///evidence/refresh-fence.txt",
                version = "v-closed",
                coverageComplete = true,
                coverageEvidenceId = "ev-closed",
                admissionClosed = true,
                permanent = true,
                entries = Array.Empty<object>(),
            });
            _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
                .Returns((RedisValue)closedSnapshot);
        }
        else if (failure == "source-inventory-reopen-rejected")
        {
            string mismatchSnapshot = JsonSerializer.Serialize(new
            {
                tenantId = TenantId,
                sourceUri = "file:///evidence/refresh-fence.txt",
                version = "v-newer",
                coverageComplete = true,
                coverageEvidenceId = "ev-newer",
                admissionClosed = true,
                permanent = false,
                entries = Array.Empty<object>(),
            });
            _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
                .Returns((RedisValue)mismatchSnapshot);
        }
        else if (failure == "source-refresh-identity-mismatch")
        {
            _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
                .Returns(RedisValue.Null);
            _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
                .Returns(new RedisValue[] { (RedisValue)"mu-prior", RedisValue.Null, (RedisValue)"0", (RedisValue)"different-digest", RedisValue.Null, RedisValue.Null });
            _factory.RedisDatabase.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(false);
        }
        else
        {
            _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
                .Returns(RedisValue.Null);
            _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
                .Returns(new RedisValue[] { (RedisValue)"mu-changed", RedisValue.Null, (RedisValue)"0", RedisValue.Null, RedisValue.Null, RedisValue.Null });
            _factory.RedisDatabase.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(false);
        }

        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/refresh-fence.txt") with
        {
            RefreshExistingSource = true,
            SourceRevisionNumber = 1,
            IdempotencyToken = "stable-refresh",
            ExpectedMemoryUnitId = failure is "source-refresh-identity-mismatch" or "source-refresh-predecessor-mismatch" ? "mu-prior" : null,
            ReopenSourceVersion = failure == "source-inventory-reopen-rejected" ? "stale-fence" : null,
        };
        using HttpClient client = CreateAuthorizedClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/ingest", request,
            MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync<ErrorResponse>(response)).Code.ShouldBe(code);
        commandStore.CallCount.ShouldBe(0);
        await _scheduler.DidNotReceive().ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null));
    }

    [Theory]
    [InlineData("source-inventory-admission-closed", "SOURCE_ADMISSION_CLOSED")]
    [InlineData("source-refresh-revision-stale", "SOURCE_REVISION_STALE")]
    [InlineData("source-refresh-identity-mismatch", "SOURCE_REVISION_IDENTITY_MISMATCH")]
    [InlineData("source-inventory-reopen-rejected", "SOURCE_REOPEN_CONFLICT")]
    [InlineData("source-refresh-predecessor-mismatch", "SOURCE_REVISION_CONFLICT")]
    [InlineData("source-inventory-producer-identity-terminal", "INGESTION_IDEMPOTENCY_CONFLICT")]
    [InlineData("source-inventory-admission-mismatch", "INGESTION_IDEMPOTENCY_CONFLICT")]
    [InlineData("source-inventory-existing-workflow-identity", "INGESTION_IDEMPOTENCY_CONFLICT")]
    public async Task PostIngest_WhenSchedulerThrowsConflictAfterEventStoreAcceptance_ReleasesLeaseAndReturnsConflict(
        string exceptionMessage,
        string expectedErrorCode)
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        StubTenantActive();
        _factory.RedisDatabase.StringSetAsync(
                Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<When>())
            .Returns(true);
        _scheduler.ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(Task.FromException<string>(new InvalidOperationException(exceptionMessage)));

        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/post-es-conflict.txt") with
        {
            IdempotencyToken = "tok-post-es-conflict-" + exceptionMessage,
        };
        using HttpClient client = CreateAuthorizedClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/ingest", request, MemoriesJsonContext.Options, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync<ErrorResponse>(response)).Code.ShouldBe(expectedErrorCode);
        response.Headers.Contains("Retry-After").ShouldBeFalse();
        var set = _factory.RedisDatabase.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IDatabase.StringSetAsync));
        var release = _factory.RedisDatabase.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        ((string)release.GetArguments()[0]!).ShouldContain("DEL");
        ((RedisValue[])release.GetArguments()[2]!).ShouldBe([(RedisValue)set.GetArguments()[1]!]);
    }

    [Fact]
    public async Task PostIngest_DuplicateInFlight_ReturnsWinnerWithoutScheduling()
    {
        const string winnerInstanceId = "wf-winner";
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        StubTenantActive();
        _factory.RedisDatabase.StringSetAsync(
                Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<When>())
            .Returns(false);
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(call => call.Arg<RedisKey>().ToString().StartsWith("source-inventory:", StringComparison.Ordinal)
                ? RedisValue.Null : (RedisValue)winnerInstanceId);
        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/duplicate-in-flight.txt",
            contentBytes: Encoding.UTF8.GetBytes("duplicate in-flight evidence"),
            ingestedBy: "qa@example.com");
        using HttpClient client = CreateAuthorizedClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/ingest",
            request,
            MemoriesJsonContext.Options,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted = await ReadJsonAsync<IngestionAcceptedResponse>(response);
        accepted.InstanceId.ShouldBe(winnerInstanceId);
        accepted.MemoryUnitId.ShouldBe(winnerInstanceId);
        accepted.OperationId.ShouldBe(winnerInstanceId);
        response.Headers.Location.ShouldNotBeNull();
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/ingest/{winnerInstanceId}");
        await _scheduler.DidNotReceive().ScheduleAcceptedAsync(
            Arg.Any<string>(),
            Arg.Any<IngestionInput>(),
            Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null));
    }

    [Fact]
    public async Task PostIngest_WhenSchedulingFails_ReleasesOnlyTheReservedCandidate()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        StubTenantActive();
        _factory.RedisDatabase.StringSetAsync(
                Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<When>())
            .Returns(true);
        _scheduler.ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(Task.FromException<string>(new InvalidOperationException("Scheduling failed.")));
        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/scheduling-failed.txt",
            contentBytes: Encoding.UTF8.GetBytes("reservation release evidence"),
            ingestedBy: "qa@example.com");
        using HttpClient client = CreateAuthorizedClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/ingest", request, MemoriesJsonContext.Options, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        ErrorResponse error = await ReadJsonAsync<ErrorResponse>(response);
        error.Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
        response.Headers.Contains("Retry-After").ShouldBeTrue();
        response.Headers.TryGetValues(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader, out IEnumerable<string>? unitValues).ShouldBeTrue();
        response.Headers.TryGetValues(V1IngestionAcceptanceCoordinator.OperationIdHeader, out IEnumerable<string>? opValues).ShouldBeTrue();
        string acceptedUnitId = unitValues!.Single();
        string acceptedOpId = opValues!.Single();
        acceptedOpId.ShouldNotBeNullOrWhiteSpace();
        var set = _factory.RedisDatabase.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IDatabase.StringSetAsync));
        string storedLease = ((RedisValue)set.GetArguments()[1]!).ToString();
        storedLease.ShouldContain("|pending|");
        storedLease.ShouldContain(acceptedUnitId);
        storedLease.ShouldContain(acceptedOpId);
        var release = _factory.RedisDatabase.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        ((string)release.GetArguments()[0]!).ShouldContain("DEL");
        ((RedisKey[])release.GetArguments()[1]!).ShouldBe([(RedisKey)set.GetArguments()[0]!]);
        ((RedisValue[])release.GetArguments()[2]!).ShouldBe([(RedisValue)set.GetArguments()[1]!]);
        await _scheduler.Received(1).ScheduleAcceptedAsync(
            acceptedUnitId, Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), null);
    }

    [Fact]
    public async Task PostIngest_CanceledWhileReservationPending_StillSchedulesCommittedUnitAfterEventStoreAcceptance()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        StubTenantActive();
        TaskCompletionSource<bool> pendingSet = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource reservationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource scheduleInvoked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.RedisDatabase.StringSetAsync(
                Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<When>())
            .Returns(_ =>
            {
                reservationStarted.TrySetResult();
                return pendingSet.Task;
            });
        _factory.RedisDatabase.ScriptEvaluateAsync(
                Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(_ => Task.FromResult(RedisResult.Create((RedisValue)1L)));
        _scheduler.ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(call =>
            {
                scheduleInvoked.TrySetResult();
                return Task.FromResult(call.ArgAt<string>(0));
            });
        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/canceled-reservation.txt",
            contentBytes: Encoding.UTF8.GetBytes("canceled reservation evidence"),
            ingestedBy: "qa@example.com");
        using HttpClient client = CreateAuthorizedClient();
        using CancellationTokenSource requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);

        Task<HttpResponseMessage> response = client.PostAsJsonAsync(
            "/api/v1/ingest",
            request,
            MemoriesJsonContext.Options,
            requestCancellation.Token);
        await reservationStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        // Client disconnects after EventStore already committed; server finishes reservation + scheduling with CancellationToken.None so the unit is never orphaned.
        try
        {
            requestCancellation.Cancel();
            pendingSet.SetResult(true);
            await scheduleInvoked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            try
            {
                using HttpResponseMessage _ = await response.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Expected when the client's HttpClient observes requestCancellation.
            }
        }
        finally
        {
            pendingSet.TrySetResult(true);
        }

        await _scheduler.Received(1).ScheduleAcceptedAsync(
            Arg.Any<string>(),
            Arg.Any<IngestionInput>(),
            Arg.Any<ProjectionRevision>(), CancellationToken.None, Arg.Is<string?>(generation => generation == null));
    }

    [Fact]
    public async Task PostIngest_WithTraceparentHeader_SchedulingBoundaryCanCaptureSerializedTraceContext()
    {
        const string traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        const string traceState = "vendor=ingest24";
        WorkflowTraceContext? capturedTraceContext = null;
        StubTenantActive();
        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/story-24-1.txt",
            contentBytes: Encoding.UTF8.GetBytes("workflow trace context evidence"),
            ingestedBy: "qa@example.com");
        _scheduler
            .ScheduleAcceptedAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null))
            .Returns(callInfo =>
            {
                capturedTraceContext = new WorkflowTraceContextCapture().Capture();
                return callInfo.ArgAt<string>(0);
            });
        using ActivityListener listener = CreateServerTraceListener();
        using HttpClient client = CreateAuthorizedClient();
        using HttpRequestMessage httpRequest = new(HttpMethod.Post, "/api/v1/ingest")
        {
            Content = JsonContent.Create(request, options: MemoriesJsonContext.Options),
        };
        httpRequest.Headers.Add("traceparent", $"00-{traceId}-0000000000000001-01");
        httpRequest.Headers.TryAddWithoutValidation("tracestate", traceState);

        using HttpResponseMessage response = await client.SendAsync(
            httpRequest,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        capturedTraceContext.ShouldNotBeNull();
        capturedTraceContext.TraceParent.ShouldStartWith($"00-{traceId}-");
        capturedTraceContext.TraceState.ShouldBe(traceState);
        await _scheduler.Received(1).ScheduleAcceptedAsync(
            Arg.Any<string>(),
            Arg.Is<IngestionInput>(input => input!.TraceContext == null),
            Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null));
    }

    [Fact]
    public async Task PostIngest_WithInvalidFilePayload_ReturnsBadRequestWithoutScheduling()
    {
        IngestionInput request = IngestionInputFactory.Create(
            tenantId: TenantId,
            caseId: CaseId,
            sourceUri: "file:///evidence/missing-content.txt",
            contentBytes: [],
            ingestedBy: "qa@example.com");
        using HttpClient client = CreateAuthorizedClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/ingest",
            request,
            MemoriesJsonContext.Options,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadJsonAsync<ErrorResponse>(response);
        error.Code.ShouldBe("INVALID_INPUT");
        await _scheduler.DidNotReceive().ScheduleAcceptedAsync(
            Arg.Any<string>(),
            Arg.Any<IngestionInput>(),
            Arg.Any<ProjectionRevision>(), Arg.Any<CancellationToken>(), Arg.Is<string?>(generation => generation == null));
    }

    public void Dispose() => _factory.Dispose();

    private HttpClient CreateAuthorizedClient()
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: [TenantId]));
        return client;
    }

    private void StubTenantActive()
    {
        TenantRegistryEntry entry = new(
            new TenantInfo(TenantId, TenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);

        _factory.DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                Arg.Is<string>(key => key == $"tenant-registry-{TenantId}"),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(entry);
    }

    private void StubRefreshPrepareRedis(string? currentUnitId)
    {
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns(call =>
            {
                RedisKey[] keys = call.Arg<RedisKey[]>();
                RedisValue[] values = new RedisValue[keys.Length];
                if (keys.Length > 0 && currentUnitId is not null)
                {
                    values[0] = (RedisValue)currentUnitId;
                }

                return values;
            });
        _factory.RedisDatabase.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(false);
        _factory.RedisDatabase.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call => new RedisValue[call.Arg<RedisValue[]>().Length]);
    }

    private static ActivityListener CreateServerTraceListener()
    {
        ActivityListener listener = new()
        {
            ShouldListenTo = source =>
                source.Name == MemoriesActivitySource.SourceName
                || source.Name.Contains("AspNetCore", StringComparison.OrdinalIgnoreCase),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private static async Task<string> ReadInstanceIdAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using JsonDocument document = JsonDocument.Parse(body);
        document.RootElement.TryGetProperty("instanceId", out JsonElement instanceId).ShouldBeTrue();
        return instanceId.GetString()!;
    }

    private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response)
        where T : class
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        T? value = JsonSerializer.Deserialize<T>(body, MemoriesJsonContext.Options);
        value.ShouldNotBeNull();
        return value;
    }
}
