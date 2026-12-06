// <copyright file="V1IngestionEventStoreAcceptanceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Dapr.Client;
using Dapr.Workflow;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.TestHelpers.Factories;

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
    private const string TenantA = "tenant-a";
    private const string TenantB = "tenant-b";
    private const string Case1 = "case-1";
    private const string Case2 = "case-2";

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
            .ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(0));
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

        // Post-restart retry (same EventStore state, no preflight cache).
        using HttpResponseMessage restartRetry = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, payload, MemoriesJsonContext.Options, ct);

        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        concurrent.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        restartRetry.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        IngestionAcceptedResponse body1 = (await first.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        IngestionAcceptedResponse body2 = (await concurrent.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        IngestionAcceptedResponse body3 = (await restartRetry.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;

        body1.MemoryUnitId.ShouldNotBeNullOrWhiteSpace();
        body1.OperationId.ShouldStartWith("ing-");
        body1.InstanceId.ShouldBe(body1.MemoryUnitId);
        body2.ShouldBe(body1);
        body3.ShouldBe(body1);
        first.Headers.Location!.ToString().ShouldBe($"/api/v1/ingest/{body1.InstanceId}");

        // Exactly one durable EventStore mutation, actor derived from authenticated principal, zero raw ContentBytes.
        _commandStore.MutationCount.ShouldBe(1);
        var recorded = _commandStore.Submissions[0];
        recorded.ActorId.ShouldBe("auth-subject-1");
        recorded.ActorId.ShouldNotBe("caller-supplied-actor");
        AcceptMemoryUnitIngestionCommand cmd = recorded.Command.ShouldBeOfType<AcceptMemoryUnitIngestionCommand>();
        cmd.PayloadByteLength.ShouldBe(payload.ContentBytes!.LongLength);
        cmd.PayloadSha256.ShouldNotBeNullOrWhiteSpace();
        cmd.OperationScope.ShouldBe(IngestionAcceptanceIdentity.OperationIngestFile);
        JsonSerializer.Serialize(cmd, MemoriesJsonContext.Options).ShouldNotContain("authoritative payload bytes");
    }

    /// <summary>AC 2: URL ingestion supports optional IdempotencyToken, preserves tokenless V1 compatibility, and validates invalid tokens before acceptance.</summary>
    [Fact]
    public async Task UrlIngest_WithOptionalToken_TokenlessCompatibility_AndInvalidTokenValidation()
    {
        StubTenantActive(TenantA);
        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Populated token: deterministic identity across retries.
        UrlIngestionRequest withToken = new()
        {
            TenantId = TenantA,
            CaseId = Case1,
            Url = "https://example.com/article",
            IngestedBy = "user-1",
            IdempotencyToken = "url-idem-1",
        };
        using HttpResponseMessage r1 = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withToken, MemoriesJsonContext.Options, ct);
        using HttpResponseMessage r2 = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withToken, MemoriesJsonContext.Options, ct);
        r1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        r2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        UrlIngestionResponse u1 = (await r1.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        UrlIngestionResponse u2 = (await r2.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        u1.MemoryUnitId.ShouldBe(u1.InstanceId);
        u1.OperationId.ShouldNotBeNullOrWhiteSpace();
        u2.ShouldBe(u1);
        _commandStore.MutationCount.ShouldBe(1);

        // 2. Omitted/null token: preserves V1 compatibility with fresh identities per call.
        UrlIngestionRequest withoutToken = new()
        {
            TenantId = TenantA,
            CaseId = Case1,
            Url = "https://example.com/article",
            IngestedBy = "user-1",
        };
        using HttpResponseMessage t1 = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withoutToken, MemoriesJsonContext.Options, ct);
        using HttpResponseMessage t2 = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, withoutToken, MemoriesJsonContext.Options, ct);
        t1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        t2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        UrlIngestionResponse ut1 = (await t1.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        UrlIngestionResponse ut2 = (await t2.Content.ReadFromJsonAsync<UrlIngestionResponse>(MemoriesJsonContext.Options, ct))!;
        ut1.MemoryUnitId.ShouldNotBe(ut2.MemoryUnitId);
        ut1.OperationId.ShouldNotBe(ut2.OperationId);

        // 3. Invalid tokens (>200 chars or control chars) fail 400 INVALID_INPUT before EventStore acceptance.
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

        _commandStore.CallCount.ShouldBe(callsBeforeInvalid);

        // 4. Whitespace-only IdempotencyToken > 200 chars on POST /api/v1/ingest fails 400 INVALID_INPUT before EventStore.
        IngestionInput whitespaceOverflow = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with
        {
            IdempotencyToken = new string(' ', 201),
        };
        using HttpResponseMessage badFileToken = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, whitespaceOverflow, MemoriesJsonContext.Options, ct);
        badFileToken.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badFileToken.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INVALID_INPUT");
        _commandStore.CallCount.ShouldBe(callsBeforeInvalid);
    }

    /// <summary>AC 3: EventStore domain rejection (422), idempotency conflict (409), and uncertain outcome (503) schedule zero workflows and reconcile on retry.</summary>
    [Fact]
    public async Task EventStoreRejectionVsUncertainty_DistinctResponsesZeroSchedulingAndRetryReconciliation()
    {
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

        // Uncertain acceptance -> 503 + Retry-After + INGESTION_ACCEPTANCE_UNCERTAIN.
        string? observedUncertainMessageId = null;
        _commandStore.Handler = (_, _, _, msgId, _, _) =>
        {
            observedUncertainMessageId = msgId;
            return Task.FromResult(CommandAcceptanceResult.Uncertain(msgId, "gateway-timeout", retryAfterSeconds: 9));
        };
        using (HttpResponseMessage uncertain = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct))
        {
            uncertain.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            uncertain.Headers.RetryAfter.ShouldNotBeNull();
            uncertain.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(9));
            (await uncertain.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_ACCEPTANCE_UNCERTAIN");
        }

        // Zero scheduling across all three failure outcomes.
        await _scheduler.DidNotReceive().ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());

        // Retry after EventStore confirms -> reconciles the exact original operationId and schedules once.
        _commandStore.Handler = null;
        using HttpResponseMessage reconciled = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct);
        reconciled.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted = (await reconciled.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        accepted.OperationId.ShouldBe(observedUncertainMessageId);
        await _scheduler.Received(1).ScheduleAsync(accepted.MemoryUnitId, Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>());
    }

    /// <summary>AC 4: Durable EventStore acceptance followed by transient scheduling failure returns 503 pending recovery without rollback and resumes on retry.</summary>
    [Fact]
    public async Task AcceptedThenSchedulingFails_PreservesEventStoreCommitReleasesLeaseAndResumesOnRetry()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        StubInMemoryPreflightRedis();
        StubTenantActive(TenantA);

        int scheduleAttempt = 0;
        _scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (Interlocked.Increment(ref scheduleAttempt) == 1)
                {
                    return Task.FromException<string>(new InvalidOperationException("transient-dapr-outage"));
                }

                return Task.FromResult(call.ArgAt<string>(0));
            });

        IngestionInput request = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1) with { IdempotencyToken = "ac4-recover" };
        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // First call: EventStore accepts, scheduler throws -> 503 INGESTION_SCHEDULING_PENDING_RECOVERY + headers.
        using HttpResponseMessage failedSchedule = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct);
        failedSchedule.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        failedSchedule.Headers.Contains("Retry-After").ShouldBeTrue();
        string headerUnitId = failedSchedule.Headers.GetValues(V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).Single();
        string headerOpId = failedSchedule.Headers.GetValues(V1IngestionAcceptanceCoordinator.OperationIdHeader).Single();
        (await failedSchedule.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code
            .ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
        _commandStore.MutationCount.ShouldBe(1);

        // Retry with same token: EventStore confirms without a second mutation, scheduling succeeds with original IDs.
        using HttpResponseMessage retry = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, request, MemoriesJsonContext.Options, ct);
        retry.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted = (await retry.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        accepted.MemoryUnitId.ShouldBe(headerUnitId);
        accepted.OperationId.ShouldBe(headerOpId);
        _commandStore.MutationCount.ShouldBe(1);
    }

    /// <summary>Pass 1 &amp; 2 preflight race safety: bounded pending TTL, non-wedging pending fallthrough, OCE lease cleanup, promote-false cleanup, tokenless URL compatibility, and no orphaned tokenless units.</summary>
    [Fact]
    public async Task PreflightRaces_PendingLeaseFallsThroughIdempotently_TokenlessUrlStaysFresh_AndOceReleasesLease()
    {
        _factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";
        ConcurrentDictionary<string, string> redisStore = StubInMemoryPreflightRedis();
        StubTenantActive(TenantA);

        using HttpClient client = CreateAuthorizedClient(TenantA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Same-token race: block attempt 1 inside ScheduleAsync so lease stays "pending" (TTL <= 30s).
        TaskCompletionSource scheduleEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseSchedule = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int raceScheduleCalls = 0;
        _scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                if (Interlocked.Increment(ref raceScheduleCalls) == 1)
                {
                    scheduleEntered.TrySetResult();
                    await releaseSchedule.Task;
                }

                return call.ArgAt<string>(0);
            });

        IngestionInput tokenRequest = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///race/token.txt") with
        {
            IdempotencyToken = "race-tok",
        };
        Task<HttpResponseMessage> attempt1Task = client.PostAsJsonAsync(MemoriesRoutes.Ingest, tokenRequest, MemoriesJsonContext.Options, ct);
        await scheduleEntered.Task.WaitAsync(ct);

        // Verify pending reservation used bounded TTL <= 30s (not 24h).
        var setCalls = _factory.RedisDatabase.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IDatabase.StringSetAsync))
            .ToArray();
        setCalls.ShouldNotBeEmpty();
        ((TimeSpan?)setCalls[0].GetArguments()[2])!.Value.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(30));

        // Attempt 2 arrives while attempt 1 holds a "pending" lease -> falls through to idempotent scheduler (does not wedge in 503!).
        using HttpResponseMessage attempt2 = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, tokenRequest, MemoriesJsonContext.Options, ct);
        attempt2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted2 = (await attempt2.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;

        // Let attempt 1 finish scheduling and promote lease to "scheduled".
        releaseSchedule.SetResult();
        using HttpResponseMessage attempt1 = await attempt1Task;
        attempt1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        IngestionAcceptedResponse accepted1 = (await attempt1.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!;
        accepted2.ShouldBe(accepted1);

        // Attempt 3 arrives after promotion -> short-circuits via scheduled lease without calling scheduler again.
        int callsBeforeAttempt3 = raceScheduleCalls;
        using HttpResponseMessage attempt3 = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, tokenRequest, MemoriesJsonContext.Options, ct);
        attempt3.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await attempt3.Content.ReadFromJsonAsync<IngestionAcceptedResponse>(MemoriesJsonContext.Options, ct))!.ShouldBe(accepted1);
        raceScheduleCalls.ShouldBe(callsBeforeAttempt3);

        // 2. OperationCanceledException from ScheduleAsync (internal timeout) releases owned pending lease and returns 503.
        _scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<string>(new OperationCanceledException("internal-dapr-timeout")));
        IngestionInput oceRequest = IngestionInputFactory.Create(tenantId: TenantA, caseId: Case1, sourceUri: "file:///race/oce.txt") with
        {
            IdempotencyToken = "oce-tok",
        };
        string oceKey = IngestDedupReservation.BuildReservationKey(TenantA, Case1, "file:///race/oce.txt", IngestionAcceptanceIdentity.OperationIngestFile, "oce-tok");
        using HttpResponseMessage oceResp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, oceRequest, MemoriesJsonContext.Options, ct);
        oceResp.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await oceResp.Content.ReadFromJsonAsync<ErrorResponse>(MemoriesJsonContext.Options, ct))!.Code.ShouldBe("INGESTION_SCHEDULING_PENDING_RECOVERY");
        redisStore.ContainsKey(oceKey).ShouldBeFalse();

        // Restore normal scheduler.
        _scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(0));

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
            .Returns(new RedisValue[] { (RedisValue)"mu-prior", RedisValue.Null, (RedisValue)"10", RedisValue.Null });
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
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, input.IdempotencyToken, configCapture);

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

        // 4. Token-keyed workflow that completed as a sourceUri duplicate (MemoryUnitId != instanceId, State == "Completed") also reconciles idempotently.
        IngestionInput dupInput = input with { SourceUri = "file:///real-scheduler-dup.txt", IdempotencyToken = "real-sched-dup-tok" };
        (string dupUnitId, _, _) = IngestionAcceptanceIdentity.Derive(
            TenantA, Case1, IngestionAcceptanceIdentity.OperationIngestFile, dupInput.IdempotencyToken, configCapture);
        _ = await inventory.AdmitWithOwnershipAsync(dupUnitId, dupInput, TestContext.Current.CancellationToken);
        await inventory.CompleteAsync(TenantA, dupInput.SourceUri, dupUnitId, Case1, "mu-older-canonical", TestContext.Current.CancellationToken);
        string dupRetryId = await scheduler.ScheduleAsync(dupUnitId, dupInput, TestContext.Current.CancellationToken);
        dupRetryId.ShouldBe(dupUnitId);

        // 5. SetSchedulingAsync("Scheduling") refuses fenced admission and deleted/completed terminal entries.
        await inventory.FenceAsync(TenantA, input.SourceUri, permanent: true, TestContext.Current.CancellationToken);
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            inventory.SetSchedulingAsync(TenantA, input.SourceUri, unitId, "Scheduling", TestContext.Current.CancellationToken)))
            .Message.ShouldBe("source-inventory-admission-closed");
        (await Should.ThrowAsync<InvalidOperationException>(() =>
            inventory.SetSchedulingAsync(TenantA, dupInput.SourceUri, dupUnitId, "Scheduling", TestContext.Current.CancellationToken)))
            .Message.ShouldBe("source-inventory-scheduling-conflict");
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

        string[] unitIds =
        [
            tenantACase1File.MemoryUnitId,
            tenantBCase1File.MemoryUnitId,
            tenantACase2File.MemoryUnitId,
            lowerCaseFile.MemoryUnitId,
            nfcTokenFile.MemoryUnitId,
            nfdTokenFile.MemoryUnitId,
            tenantACase1Url.MemoryUnitId!,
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
        ];

        unitIds.Distinct(StringComparer.Ordinal).Count().ShouldBe(unitIds.Length);
        operationIds.Distinct(StringComparer.Ordinal).Count().ShouldBe(operationIds.Length);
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
    {
        TenantRegistryEntry entry = new(
            new TenantInfo(tenantId, tenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);

        _factory.DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                Arg.Is<string>(key => key == $"tenant-registry-{tenantId}"),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(entry);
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

    private static void ConfigureInMemoryDatabase(IDatabase db, ConcurrentDictionary<string, string> store)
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
                    if (store.TryGetValue(key, out string? current) && current == values[0].ToString())
                    {
                        _ = store.TryRemove(key, out _);
                        return RedisResult.Create((RedisValue)1L);
                    }

                    return RedisResult.Create((RedisValue)0L);
                }

                // IngestDedupReservation promote-if-owned script
                if (script.Contains("'PX'", StringComparison.Ordinal))
                {
                    if (store.TryGetValue(key, out string? current) && current == values[0].ToString())
                    {
                        store[key] = values[1].ToString();
                        return RedisResult.Create((RedisValue)1L);
                    }

                    return RedisResult.Create((RedisValue)0L);
                }

                // SourceInventoryStore insert / compare-exchange / issued-ownership scripts (wrapped by TenantIngestionOwnership)
                if (script.Contains("redis.call('SET',KEYS[1],ARGV[2])", StringComparison.Ordinal))
                {
                    string expected = values[0].ToString();
                    string replacement = values[1].ToString();
                    if (string.IsNullOrEmpty(expected))
                    {
                        if (!store.ContainsKey(key))
                        {
                            store[key] = replacement;
                            return RedisResult.Create((RedisValue)1L);
                        }

                        return RedisResult.Create((RedisValue)0L);
                    }

                    if (store.TryGetValue(key, out string? current) && current == expected)
                    {
                        store[key] = replacement;
                        return RedisResult.Create((RedisValue)1L);
                    }

                    return RedisResult.Create((RedisValue)0L);
                }

                // SourceInventoryStore retainAlias script
                if (script.Contains("SISMEMBER", StringComparison.Ordinal))
                {
                    return RedisResult.Create((RedisValue)1L);
                }

                return RedisResult.Create((RedisValue)1L);
            });
    }
}
