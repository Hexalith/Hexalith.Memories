// <copyright file="AdmissionAuthorityFreshnessTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using System.Threading.RateLimiting;

using Dapr.Client;
using Dapr.Common.Serialization;
using Dapr.Workflow;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

using static Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests;

/// <summary>
/// Story 34.43 verification suite proving that revoked tenant grants, removed allowlist entries,
/// and withdrawn operator authority stop admitting calls within 60 seconds measured from the
/// committed or published change time (not cache insertion), across cached decisions and
/// established sessions, and that unprovable freshness fails closed with sanitized diagnostics.
/// </summary>
[Collection(DaprTokenEnvironmentCollection.Name)]
[Trait("Category", "Unit")]
public sealed class AdmissionAuthorityFreshnessTests
{
    private const string ChannelToken = "freshness-receiver-channel-token-0001";
    private const string TenantA = "tenant-a";
    private const string TenantB = "tenant-b";
    private const string WorkerA = "worker-a";
    private const string WorkerB = "worker-b";
    private const string PublisherApp = "eventstore";
    private const string OperatorSubject = "ops-freshness";
    private const string CaseAlphaName = "case-alpha-restricted";
    private const string CaseBetaName = "case-beta-foreign";
    private const string SecretSentinel = "OPENBAO_RAW_TOKEN_SENTINEL_3443";
    private const string StreamSecretSentinel = "EVENTSTORE_PRIVATE_URI_SENTINEL_3443";
    private const string ClockSecretSentinel = "CLOCK_INTERNAL_SECRET_SENTINEL_3443";
    private static readonly string _fingerprint = new('B', 64);

    [Fact]
    public async Task AllowlistRemoval_MeasuredFromPublishedChangeTime_NotCacheInsertion_DeniesEstablishedHttpSessionWithin60Seconds()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        DateTimeOffset publishedChangeTime = t0.AddSeconds(5);

        OperatorIdentityArtifact rev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads:
            [
                new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, []),
                new OperatorWorkloadEntry(WorkerB, "system:worker-b", false, []),
            ]);
        OperatorIdentityArtifact rev2RemovingWorkerA = CreateArtifact(
            revision: 2,
            publishedAtUtc: publishedChangeTime,
            expiresAtUtc: t0.AddHours(1),
            workloads:
            [
                new OperatorWorkloadEntry(WorkerB, "system:worker-b", false, []),
            ]);

        int secretFetches = 0;
        using var root = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(root, clock);
        ConfigureLocalDaprMetadata(root.DaprClient, WorkerA);
        root.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secretFetches++;
                if (secretFetches == 1)
                {
                    // Fetch starts at t=0s and finishes/inserts into cache at t=20s; Rev 2 was published at t=5s.
                    clock.Advance(TimeSpan.FromSeconds(20));
                    return Task.FromResult(SecretMap(rev1));
                }

                return Task.FromResult(SecretMap(rev2RemovingWorkerA));
            });

        IAuthoritativeEventStreamReader streamReader = CreateDynamicStreamReader(
            () => clock.GetUtcNow(),
            tenantId => tenantId == TenantA
                ? StreamForTenant(TenantA, clock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4)))
                : StreamForTenant(TenantB, clock.GetUtcNow(), RegistrationFor(TenantB, [WorkerB], t0.AddMinutes(-5)), StatusFor(TenantB, TenantStatus.Active, t0.AddMinutes(-4))));
        IServer redisServer = ConfigureTenantCases(root, TenantA, CaseAlphaName, TenantB, CaseBetaName);

        using WebApplicationFactory<Program> host = CreateTrustedHost(root, clock, streamReader);
        using HttpClient establishedSession = CreateTrustedInvocationClient(host, WorkerA, WorkerA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // Request 1 starts at t=0s, caches rev1 at t=20s -> admitted within bound.
        using (HttpResponseMessage admitted = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            admitted.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await admitted.Content.ReadAsStringAsync(ct);
            body.ShouldContain(CaseAlphaName);
            body.ShouldNotContain(CaseBetaName);
        }

        // At t=59s (54s after publishedChangeTime, 39s after cache insertion): still within 60s bound.
        clock.Advance(TimeSpan.FromSeconds(39));
        using (HttpResponseMessage stillValid = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            stillValid.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        secretFetches.ShouldBe(1);

        // At t=60s (55s after publishedChangeTime, only 40s after cache insertion — proving NOT measured from cache insertion!):
        // cache MUST expire, reload rev2, and refuse WorkerA over the SAME established HTTP session.
        clock.Advance(TimeSpan.FromSeconds(1));
        redisServer.ClearReceivedCalls();
        root.RedisDatabase.ClearReceivedCalls();
        using (HttpResponseMessage deniedAt60 = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(deniedAt60, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        secretFetches.ShouldBe(2);
        redisServer.ReceivedCalls().ShouldBeEmpty();
        root.RedisDatabase.ReceivedCalls().ShouldBeEmpty();

        // At t=66s (61s after publishedChangeTime, still < 80s cache-insertion + 60s): remains denied.
        clock.Advance(TimeSpan.FromSeconds(6));
        using (HttpResponseMessage deniedAfter60 = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(deniedAfter60, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        redisServer.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task CommittedGrantRemoval_MeasuredFromCommittedChangeTime_StopsAdmittingEstablishedHttpSessionWithin60Seconds()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        DateTimeOffset committedRemovalTime = t0.AddSeconds(5);

        OperatorIdentityArtifact artifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads:
            [
                new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, []),
                new OperatorWorkloadEntry(WorkerB, "system:worker-b", false, []),
            ]);

        using var root = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(root, clock);
        ConfigureLocalDaprMetadata(root.DaprClient, WorkerA);
        root.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(artifact)));

        // (a) Simulate an upstream cached stream snapshot captured at t=0s (before grant removal committed at t=5s)
        //     and inserted into an upstream cache at t=20s; even if the upstream source returns that stale snapshot,
        //     CommittedTenantAdmissionReader bounds freshness from ObservedAt (t=0s), not cache insertion (t=20s).
        AuthoritativeEventStream stalePreRevocationSnapshot = StreamAt(
            t0,
            RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)),
            StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4)));
        AuthoritativeEventStream postRevocationCommittedStream = StreamAt(
            committedRemovalTime,
            RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)),
            StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4)),
            GrantRemovalEvent(TenantA, [WorkerA], WorkerA));

        bool serveStaleUpstreamSnapshot = false;
        bool grantRemoved = false;
        bool simulateSlowRead = false;
        IAuthoritativeEventStreamReader streamReader = Substitute.For<IAuthoritativeEventStreamReader>();
        streamReader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                AggregateIdentity id = call.Arg<AggregateIdentity>();
                if (id.TenantId != TenantA)
                {
                    return Task.FromResult(new AuthoritativeStreamReadResult(null, "missing"));
                }

                if (simulateSlowRead)
                {
                    clock.Advance(TimeSpan.FromSeconds(60));
                    return Task.FromResult(new AuthoritativeStreamReadResult(
                        stalePreRevocationSnapshot with { ObservedAt = clock.GetUtcNow() },
                        null));
                }

                if (serveStaleUpstreamSnapshot)
                {
                    return Task.FromResult(new AuthoritativeStreamReadResult(stalePreRevocationSnapshot, null));
                }

                AuthoritativeEventStream current = grantRemoved
                    ? postRevocationCommittedStream with { ObservedAt = clock.GetUtcNow() }
                    : stalePreRevocationSnapshot with { ObservedAt = clock.GetUtcNow() };
                return Task.FromResult(new AuthoritativeStreamReadResult(current, null));
            });

        IServer redisServer = ConfigureTenantCases(root, TenantA, CaseAlphaName, TenantB, CaseBetaName);
        using WebApplicationFactory<Program> host = CreateTrustedHost(root, clock, streamReader);
        using HttpClient establishedSession = CreateTrustedInvocationClient(host, WorkerA, WorkerA);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // Baseline: admitted at t=0s before grant removal commits.
        using (HttpResponseMessage admitted = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            admitted.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await admitted.Content.ReadAsStringAsync(ct)).ShouldContain(CaseAlphaName);
        }

        // At t=5s, grant amendment removing WorkerA commits. Live read stops admitting immediately on the same session.
        clock.Advance(TimeSpan.FromSeconds(5));
        grantRemoved = true;
        redisServer.ClearReceivedCalls();
        using (HttpResponseMessage liveDenied = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(liveDenied, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        redisServer.ReceivedCalls().ShouldBeEmpty();

        // Even if an upstream cache keeps serving the t=0s pre-revocation snapshot (inserted at t=20s),
        // at t=60s (55s after committedRemovalTime, only 40s after t=20s insertion) and t=66s (61s after commit),
        // admission MUST refuse the stale snapshot.
        serveStaleUpstreamSnapshot = true;
        clock.Advance(TimeSpan.FromSeconds(55)); // t = t0 + 60s (55s after commit)
        using (HttpResponseMessage staleDeniedAt60 = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(staleDeniedAt60, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        clock.Advance(TimeSpan.FromSeconds(6)); // t = t0 + 66s (61s after commit)
        using (HttpResponseMessage staleDeniedAt66 = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(staleDeniedAt66, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        redisServer.ReceivedCalls().ShouldBeEmpty();

        // Slow read starting at t=66s that advances 60s before returning pre-revocation grant must also fail closed.
        serveStaleUpstreamSnapshot = false;
        simulateSlowRead = true;
        using (HttpResponseMessage slowDenied = await establishedSession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(slowDenied, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        redisServer.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task OperatorAuthorityRemoval_MeasuredFromPublishedChangeTime_NotCacheInsertion_DeniesEstablishedBearerSessionWithin60Seconds()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        DateTimeOffset publishedChangeTime = t0.AddSeconds(4);

        OperatorHumanPrincipalEntry activeOperator = new(
            ServerTestBearerToken.Issuer,
            OperatorSubject,
            $"system:{OperatorSubject}",
            true,
            [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.GrantAmendment]);
        OperatorIdentityArtifact rev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators: [activeOperator]);
        OperatorIdentityArtifact rev2RevokingOperator = CreateArtifact(
            revision: 2,
            publishedAtUtc: publishedChangeTime,
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators: []);

        int secretFetches = 0;
        using var root = new TelemetryWebAppFactory();
        IDaprWorkflowClient workflows = Substitute.For<IDaprWorkflowClient>();
        IMemoriesCommandStore commands = Substitute.For<IMemoriesCommandStore>();
        root.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secretFetches++;
                if (secretFetches == 1)
                {
                    // Fetch starts at t=0s and inserts into cache at t=18s; revocation published at t=4s.
                    clock.Advance(TimeSpan.FromSeconds(18));
                    return Task.FromResult(SecretMap(rev1));
                }

                return Task.FromResult(SecretMap(rev2RevokingOperator));
            });

        string instanceId = $"provision-{TenantA}-{Guid.NewGuid():N}";
        TenantProvisioningWorkflowInput seededInput = new(
            TenantA,
            "Tenant A",
            384,
            new ProvisioningInitiationEvidence($"system:{OperatorSubject}", 1, OperatorLifecycleOperation.TenantProvisioning, TenantA)
            {
                Identity = new(ServerTestBearerToken.Issuer, OperatorSubject),
            })
        {
            WorkflowInstanceId = instanceId,
            GrantAppIds = [],
        };
        workflows.ScheduleNewWorkflowAsync(
                nameof(TenantProvisioningWorkflow),
                Arg.Any<string>(),
                Arg.Any<TenantProvisioningWorkflowInput>(),
                (DateTimeOffset?)null,
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.ArgAt<string>(1)));
        workflows.GetWorkflowStateAsync(instanceId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(CreateWorkflowState(instanceId, nameof(TenantProvisioningWorkflow), WorkflowRuntimeStatus.Running, seededInput));

        using WebApplicationFactory<Program> host = root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(workflows);
            services.RemoveAll<IMemoriesCommandStore>();
            services.AddSingleton(commands);
        }));

        // Single established operator bearer session (JWT valid for 1 hour) reused across all requests.
        using HttpClient operatorSession = host.CreateClient();
        operatorSession.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(OperatorSubject, []));
        CancellationToken ct = TestContext.Current.CancellationToken;

        // Request 1 at t=0s..18s succeeds while rev1 is within bound.
        using (HttpResponseMessage admittedProvision = await operatorSession.PostAsJsonAsync(
            MemoriesRoutes.Tenants,
            new TenantProvisioningInput(TenantA, "Tenant A"),
            MemoriesJsonContext.Options,
            ct))
        {
            admittedProvision.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }

        // At t=59s (55s after publishedChangeTime): provisioning status over same established bearer session still succeeds.
        clock.Advance(TimeSpan.FromSeconds(41));
        using (HttpResponseMessage admittedStatus = await operatorSession.GetAsync(
            MemoriesRoutes.TenantProvisionStatusLocation(TenantA, instanceId), ct))
        {
            admittedStatus.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        secretFetches.ShouldBe(1);

        // At t=60s (56s after publishedChangeTime, only 42s after t=18s cache insertion — proving NOT measured from cache insertion!):
        // rev2 is loaded and ALL THREE operator endpoints deny the SAME established bearer session with 403.
        clock.Advance(TimeSpan.FromSeconds(1));
        workflows.ClearReceivedCalls();
        commands.ClearReceivedCalls();

        using (HttpResponseMessage deniedPost = await operatorSession.PostAsJsonAsync(
            MemoriesRoutes.Tenants,
            new TenantProvisioningInput(TenantA, "Tenant A"),
            MemoriesJsonContext.Options,
            ct))
        {
            deniedPost.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await deniedPost.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_FORBIDDEN");
        }

        using (HttpResponseMessage deniedStatus = await operatorSession.GetAsync(
            MemoriesRoutes.TenantProvisionStatusLocation(TenantA, instanceId), ct))
        {
            deniedStatus.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await deniedStatus.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_FORBIDDEN");
        }

        using (HttpResponseMessage deniedPatch = await operatorSession.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantA}/grant",
            new TenantGrantAmendmentInput("amend-after-revoke", 0, [WorkerA], []),
            MemoriesJsonContext.Options,
            ct))
        {
            deniedPatch.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await deniedPatch.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_FORBIDDEN");
        }

        // At t=65s (61s after publishedChangeTime, still < 78s cache-insertion + 60s): remains denied.
        clock.Advance(TimeSpan.FromSeconds(5));
        using (HttpResponseMessage deniedAfter60 = await operatorSession.PostAsJsonAsync(
            MemoriesRoutes.Tenants,
            new TenantProvisioningInput(TenantA, "Tenant A"),
            MemoriesJsonContext.Options,
            ct))
        {
            deniedAfter60.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        secretFetches.ShouldBe(2);
        workflows.ReceivedCalls().ShouldBeEmpty();
        commands.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task MidFlightExpiry_BetweenArtifactLookupAndStreamReadOrHandlerDispatch_FailsClosed()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // (a) TrustedInternalAdmission: artifact expires while the committed tenant stream read is in-flight.
        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));
        IOperatorIdentityArtifactLookup lookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        lookup.ResolveWorkloadAsync(WorkerA, Arg.Any<CancellationToken>()).Returns(
            OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(
                new WorkloadIdentityResolution(
                    WorkerA, "system:worker-a", false, new HashSet<OperatorLifecycleOperation>(),
                    1, t0.AddMinutes(-1), t0.AddHours(1), 60, t0)));

        clock.Advance(TimeSpan.FromSeconds(50)); // 10s left on artifact FreshUntilUtc (t0 + 60s)
        IAuthoritativeEventStreamReader slowStream = Substitute.For<IAuthoritativeEventStreamReader>();
        slowStream.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                clock.Advance(TimeSpan.FromSeconds(10)); // now == t0 + 60s == artifact FreshUntilUtc!
                DateTimeOffset now = clock.GetUtcNow();
                return Task.FromResult(new AuthoritativeStreamReadResult(
                    StreamAt(now, RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))),
                    null));
            });

        var gate = new TrustedInternalAdmission(
            lookup,
            new CommittedTenantAdmissionReader(() => slowStream, clock),
            clock,
            loggerFactory.CreateLogger<TrustedInternalAdmission>());

        (await gate.AuthorizeAsync(WorkerA, TenantA, null, null, ct)).ShouldBeNull();
        AuditLogCapture denialLog = logProvider.Captures.Where(c => c.EventId == 34431).ShouldHaveSingleItem();
        denialLog.Message.ShouldNotContain(TenantA);
        denialLog.Message.ShouldNotContain(WorkerA);
        denialLog.Message.ShouldNotContain(SecretSentinel);

        // (b) TrustedInternalAdmissionMiddleware: principal expires between middleware admission and downstream GetPrincipal/filter check.
        var middlewareClock = new FakeTimeProvider(t0);
        middlewareClock.Advance(TimeSpan.FromSeconds(59)); // 1s left on FreshUntilUtc
        IAuthoritativeEventStreamReader fastStream = CreateDynamicStreamReader(
            () => middlewareClock.GetUtcNow(),
            _ => StreamAt(middlewareClock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        var middlewareGate = new TrustedInternalAdmission(
            lookup,
            new CommittedTenantAdmissionReader(() => fastStream, middlewareClock),
            middlewareClock);
        DefaultHttpContext httpContext = CreateDirectMiddlewareContext(TenantA, WorkerA);
        TrustedInternalPrincipal? beforeExpiry = null;
        TrustedInternalPrincipal? afterExpiry = null;
        bool filterAuthorizedAfterExpiry = true;
        var middleware = new TrustedInternalAdmissionMiddleware(ctx =>
        {
            beforeExpiry = TrustedInternalAdmissionMiddleware.GetPrincipal(ctx);
            middlewareClock.Advance(TimeSpan.FromSeconds(1)); // crosses t0 + 60s!
            afterExpiry = TrustedInternalAdmissionMiddleware.GetPrincipal(ctx);
            filterAuthorizedAfterExpiry = TenantAuthorizationEndpointFilter.TryAuthorizeTenant(
                ctx, TenantA, "cases-list", NullLogger.Instance, out _);
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(
            httpContext,
            CreateTransport(CreateLocalDapr(WorkerA)),
            middlewareGate,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            middlewareClock);

        beforeExpiry.ShouldNotBeNull();
        afterExpiry.ShouldBeNull();
        filterAuthorizedAfterExpiry.ShouldBeFalse();

        // (c) POST /api/v1/tenants and GET /provision-status: authority expires during registry or workflow read -> 503 with zero side effects.
        var opClock = new FakeTimeProvider(t0);
        OperatorHumanPrincipalEntry opEntry = new(
            ServerTestBearerToken.Issuer, OperatorSubject, $"system:{OperatorSubject}", true,
            [OperatorLifecycleOperation.TenantProvisioning]);
        OperatorIdentityArtifact opArtifact = CreateArtifact(
            revision: 1, publishedAtUtc: t0.AddMinutes(-1), expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators: [opEntry]);
        ValidatedOperatorIdentityArtifact validatedOp = OperatorIdentityArtifactValidator.Validate(opArtifact, t0).Value.ShouldNotBeNull();
        HumanOperatorResolution opResolution = validatedOp.HumanOperatorsByIdentity[new(ServerTestBearerToken.Issuer, OperatorSubject)] with
        {
            WorkloadsByAppId = validatedOp.WorkloadsByAppId,
        };
        IOperatorIdentityArtifactLookup opLookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        opLookup.AuthorizeHumanLifecycleOperationAsync(
                Arg.Any<ClaimsPrincipal>(), OperatorLifecycleOperation.TenantProvisioning, Arg.Any<CancellationToken>())
            .Returns(OperatorArtifactLookupResult<HumanOperatorResolution>.Success(opResolution));

        using var opRoot = new TelemetryWebAppFactory();
        opRoot.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantA}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                opClock.Advance(TimeSpan.FromSeconds(60));
                return Task.FromResult<StoredTenantRegistryEntry?>(null);
            });
        IDaprWorkflowClient opWorkflows = Substitute.For<IDaprWorkflowClient>();
        string statusInstance = $"provision-{TenantA}-{Guid.NewGuid():N}";
        opWorkflows.GetWorkflowStateAsync(statusInstance, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                opClock.Advance(TimeSpan.FromSeconds(60));
                return Task.FromResult(CreateWorkflowState(
                    statusInstance,
                    nameof(TenantProvisioningWorkflow),
                    WorkflowRuntimeStatus.Running,
                    new TenantProvisioningWorkflowInput(
                        TenantA, "Tenant A", 384,
                        new ProvisioningInitiationEvidence($"system:{OperatorSubject}", 1, OperatorLifecycleOperation.TenantProvisioning, TenantA)
                        {
                            Identity = new(ServerTestBearerToken.Issuer, OperatorSubject),
                        })
                    {
                        WorkflowInstanceId = statusInstance,
                    }));
            });

        using WebApplicationFactory<Program> opHost = opRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(opClock);
            services.RemoveAll<IOperatorIdentityArtifactLookup>();
            services.AddSingleton(opLookup);
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(opWorkflows);
        }));
        using HttpClient opClient = opHost.CreateClient();
        opClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));

        using (HttpResponseMessage expiredPost = await opClient.PostAsJsonAsync(
            MemoriesRoutes.Tenants, new TenantProvisioningInput(TenantA, "Tenant A"), MemoriesJsonContext.Options, ct))
        {
            expiredPost.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await expiredPost.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(TenantA);
        }

        opWorkflows.ReceivedCalls().ShouldBeEmpty();

        // Reset clock to t0+55s for status read expiry check.
        var statusClock = new FakeTimeProvider(t0.AddSeconds(55));
        using WebApplicationFactory<Program> statusHost = opRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(statusClock);
            services.RemoveAll<IOperatorIdentityArtifactLookup>();
            services.AddSingleton(opLookup);
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(opWorkflows);
        }));
        opWorkflows.GetWorkflowStateAsync(statusInstance, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                statusClock.Advance(TimeSpan.FromSeconds(5));
                return Task.FromResult(CreateWorkflowState(
                    statusInstance,
                    nameof(TenantProvisioningWorkflow),
                    WorkflowRuntimeStatus.Running,
                    new TenantProvisioningWorkflowInput(
                        TenantA, "Tenant A", 384,
                        new ProvisioningInitiationEvidence($"system:{OperatorSubject}", 1, OperatorLifecycleOperation.TenantProvisioning, TenantA)
                        {
                            Identity = new(ServerTestBearerToken.Issuer, OperatorSubject),
                        })
                    {
                        WorkflowInstanceId = statusInstance,
                    }));
            });
        using HttpClient statusClient = statusHost.CreateClient();
        statusClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));

        using (HttpResponseMessage expiredStatus = await statusClient.GetAsync(
            MemoriesRoutes.TenantProvisionStatusLocation(TenantA, statusInstance), ct))
        {
            expiredStatus.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await expiredStatus.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain("Running");
        }

        // (d) PATCH /api/v1/tenants/{tenantId}/grant: authority expires mid-flight during registry read -> 503 OPERATOR_AUTHORITY_UNAVAILABLE, zero workflows.
        var patchMidFlightClock = new FakeTimeProvider(t0.AddSeconds(55));
        OperatorHumanPrincipalEntry grantOpEntry = new(
            ServerTestBearerToken.Issuer, OperatorSubject, $"system:{OperatorSubject}", true,
            [OperatorLifecycleOperation.GrantAmendment]);
        OperatorIdentityArtifact grantOpArtifact = CreateArtifact(
            revision: 1, publishedAtUtc: t0.AddMinutes(-1), expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators: [grantOpEntry]);
        ValidatedOperatorIdentityArtifact validatedGrantOp = OperatorIdentityArtifactValidator.Validate(grantOpArtifact, t0).Value.ShouldNotBeNull();
        HumanOperatorResolution grantOpResolution = validatedGrantOp.HumanOperatorsByIdentity[new(ServerTestBearerToken.Issuer, OperatorSubject)] with
        {
            WorkloadsByAppId = validatedGrantOp.WorkloadsByAppId,
        };
        IOperatorIdentityArtifactLookup grantMidFlightLookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        grantMidFlightLookup.AuthorizeHumanLifecycleOperationAsync(
                Arg.Any<ClaimsPrincipal>(), OperatorLifecycleOperation.GrantAmendment, Arg.Any<CancellationToken>())
            .Returns(OperatorArtifactLookupResult<HumanOperatorResolution>.Success(grantOpResolution));
        using var patchRoot = new TelemetryWebAppFactory();
        patchRoot.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantA}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                patchMidFlightClock.Advance(TimeSpan.FromSeconds(5));
                return Task.FromResult<StoredTenantRegistryEntry?>(
                    new StoredTenantRegistryEntry(new StoredTenantInfo(TenantA, "Tenant A", TenantStatus.Active, t0.AddMinutes(-5)), null)
                    {
                        GrantAppIds = [],
                        MaterializedGrantAppIds = [],
                    });
            });
        IDaprWorkflowClient patchWorkflows = Substitute.For<IDaprWorkflowClient>();
        using WebApplicationFactory<Program> patchHost = patchRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(patchMidFlightClock);
            services.RemoveAll<IOperatorIdentityArtifactLookup>();
            services.AddSingleton(grantMidFlightLookup);
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(patchWorkflows);
        }));
        using HttpClient patchClient = patchHost.CreateClient();
        patchClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));
        using (HttpResponseMessage expiredPatch = await patchClient.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantA}/grant",
            new TenantGrantAmendmentInput("amend-midflight-expire", 0, [WorkerA], []),
            MemoriesJsonContext.Options,
            ct))
        {
            expiredPatch.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await expiredPatch.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(TenantA);
        }

        patchWorkflows.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task PubSubDeliveryAdmission_ExpiresCachedRouteAndMidFlightAuthorityWithin60SecondsFromPublish()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        DateTimeOffset publishedRemovalTime = t0.AddSeconds(5);
        CancellationToken ct = TestContext.Current.CancellationToken;

        OperatorIdentityArtifact rev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(PublisherApp, "system:eventstore", false, [])],
            channelRoutes: [new PubSubChannelRouteEntry("pubsub", "memories-events", PublisherApp, TenantA)]);
        OperatorIdentityArtifact rev2RemovingPublisher = CreateArtifact(
            revision: 2,
            publishedAtUtc: publishedRemovalTime,
            expiresAtUtc: t0.AddHours(1),
            workloads: [],
            channelRoutes: []);

        int secretFetches = 0;
        using var root = new EventStoreWebAppFactory();
        root.EnrollChannel();
        root.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secretFetches++;
                if (secretFetches == 1)
                {
                    clock.Advance(TimeSpan.FromSeconds(20)); // inserted at t=20s; rev2 published at t=5s
                    return Task.FromResult(SecretMap(rev1));
                }

                return Task.FromResult(SecretMap(rev2RemovingPublisher));
            });

        IAuthoritativeEventStreamReader streamReader = CreateDynamicStreamReader(
            () => clock.GetUtcNow(),
            _ => StreamAt(clock.GetUtcNow(), RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        root.Router.ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(Hexalith.Memories.EventStore.TenantEventRouteResolution.AutoCreateDisabled(TenantA));

        using WebApplicationFactory<Program> host = root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(streamReader);
        }));

        using HttpClient client = host.CreateClient();
        string envelope = $$"""
            {"id":"evt-1","specversion":"1.0","source":"app-source","type":"MyApp.Claims.ClaimSubmittedV2","data":{"tenantId":"{{TenantA}}" } }
            """;

        // At t=0..20s: admitted -> reaches Router.
        using (HttpResponseMessage first = await PostCloudEventAsync(client, envelope, ct))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await root.Router.Received(1).ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>());

        // At t=60s (55s after publishedRemovalTime, only 40s after cache insertion): rev2 loaded, delivery DROPPED, Router not called!
        clock.Advance(TimeSpan.FromSeconds(40));
        root.Router.ClearReceivedCalls();
        using (HttpResponseMessage revoked = await PostCloudEventAsync(client, envelope, ct))
        {
            revoked.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await revoked.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("DROP");
            body.ShouldNotContain(TenantA);
        }

        root.Router.ReceivedCalls().ShouldBeEmpty();
        secretFetches.ShouldBe(2);

        // (b) Mid-flight expiry inside workloads.AuthorizeAsync (slow EventStore stream read exceeding remaining route window) -> RETRY, zero Router calls.
        var midFlightClock = new FakeTimeProvider(t0);
        OperatorIdentityArtifact midFlightArtifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(PublisherApp, "system:eventstore", false, [])],
            channelRoutes: [new PubSubChannelRouteEntry("pubsub", "memories-events", PublisherApp, TenantA)]);
        using var midFlightRoot = new EventStoreWebAppFactory();
        midFlightRoot.EnrollChannel();
        midFlightRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(midFlightArtifact)));
        IAuthoritativeEventStreamReader slowPubSubStream = Substitute.For<IAuthoritativeEventStreamReader>();
        slowPubSubStream.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                midFlightClock.Advance(TimeSpan.FromSeconds(60));
                DateTimeOffset now = midFlightClock.GetUtcNow();
                return Task.FromResult(new AuthoritativeStreamReadResult(
                    StreamAt(now, RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))),
                    null));
            });

        using WebApplicationFactory<Program> midFlightHost = midFlightRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(midFlightClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(slowPubSubStream);
        }));
        using HttpClient midFlightClient = midFlightHost.CreateClient();
        using (HttpResponseMessage midFlightResponse = await PostCloudEventAsync(midFlightClient, envelope, ct))
        {
            midFlightResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await midFlightResponse.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
            body.ShouldNotContain(TenantA);
        }

        midFlightRoot.Router.ReceivedCalls().ShouldBeEmpty();
        midFlightRoot.Scheduler.ReceivedCalls().ShouldBeEmpty();
        midFlightRoot.EventStoreLogs.EventStoreCaptures.ShouldContain(e => e.EventId == 9129 && e.Message.Contains("workload-admission-refused", StringComparison.Ordinal) || (e.EventId == 9129 && e.Message.Contains("channel-proof-unavailable", StringComparison.Ordinal)));

        // (c) Post-admission expiry inside EventIngestionService.ProcessAsync (clock expires during Router.ResolveAsync before dedup/workflow dispatch) -> RETRY, zero Scheduler calls!
        var dispatchClock = new FakeTimeProvider(t0);
        bool expireInRouter = false;
        using var dispatchRoot = new EventStoreWebAppFactory();
        dispatchRoot.EnrollChannel();
        dispatchRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(midFlightArtifact)));
        IAuthoritativeEventStreamReader dispatchStreams = CreateDynamicStreamReader(
            () => dispatchClock.GetUtcNow(),
            _ => StreamAt(dispatchClock.GetUtcNow(), RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        dispatchRoot.Router.ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (expireInRouter)
                {
                    dispatchClock.Advance(TimeSpan.FromSeconds(10)); // crosses t0 + 60s during routing!
                }

                return Task.FromResult(Hexalith.Memories.EventStore.TenantEventRouteResolution.Accepted(
                    new Hexalith.Memories.EventStore.TenantEventRoute(TenantA, "01J0000000000000000000001A", "Claims")));
            });

        using WebApplicationFactory<Program> dispatchHost = dispatchRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(dispatchClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(dispatchStreams);
        }));
        using HttpClient dispatchClient = dispatchHost.CreateClient();
        // Warm cache at t0, advance to t0+55s (5s left), then Router advances +10s past FreshUntilUtc!
        (await PostCloudEventAsync(dispatchClient, envelope, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        dispatchRoot.PreflightDedup.ClearReceivedCalls();
        dispatchRoot.Scheduler.ClearReceivedCalls();
        dispatchClock.Advance(TimeSpan.FromSeconds(55));
        expireInRouter = true;
        using (HttpResponseMessage postAdmissionExpired = await PostCloudEventAsync(dispatchClient, envelope, ct))
        {
            postAdmissionExpired.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await postAdmissionExpired.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
            body.ShouldNotContain(TenantA);
        }

        dispatchRoot.PreflightDedup.ReceivedCalls().ShouldBeEmpty();
        dispatchRoot.Scheduler.ReceivedCalls().ShouldBeEmpty();
        dispatchRoot.EventStoreLogs.EventStoreCaptures.ShouldContain(e => e.EventId == 9129 && e.Message.Contains("channel-proof-unavailable", StringComparison.Ordinal));

        // (d) Post-admission expiry during PreflightDedup.TryReserveAsync releases the reservation and returns RETRY with zero Scheduler calls.
        var dedupClock = new FakeTimeProvider(t0);
        bool expireInDedup = false;
        using var dedupRoot = new EventStoreWebAppFactory();
        dedupRoot.EnrollChannel();
        dedupRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(midFlightArtifact)));
        IAuthoritativeEventStreamReader dedupStreams = CreateDynamicStreamReader(
            () => dedupClock.GetUtcNow(),
            _ => StreamAt(dedupClock.GetUtcNow(), RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        dedupRoot.Router.ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(Hexalith.Memories.EventStore.TenantEventRouteResolution.Accepted(
                new Hexalith.Memories.EventStore.TenantEventRoute(TenantA, "01J0000000000000000000001A", "Claims")));
        dedupRoot.PreflightDedup.TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (expireInDedup)
                {
                    dedupClock.Advance(TimeSpan.FromSeconds(10)); // expires right during reservation!
                }

                return Task.FromResult(Hexalith.Memories.EventStore.PreflightReservationResult.Reserved);
            });

        using WebApplicationFactory<Program> dedupHost = dedupRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(dedupClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(dedupStreams);
        }));
        using HttpClient dedupClient = dedupHost.CreateClient();
        (await PostCloudEventAsync(dedupClient, envelope, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        dedupRoot.PreflightDedup.ClearReceivedCalls();
        dedupRoot.Scheduler.ClearReceivedCalls();
        dedupClock.Advance(TimeSpan.FromSeconds(55));
        expireInDedup = true;
        using (HttpResponseMessage dedupExpired = await PostCloudEventAsync(dedupClient, envelope, ct))
        {
            dedupExpired.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await dedupExpired.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
            body.ShouldNotContain(TenantA);
        }

        await dedupRoot.PreflightDedup.Received(1).ReleaseAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        dedupRoot.Scheduler.ReceivedCalls().ShouldBeEmpty();

        // (e) F29: Post-admission expiry on PreflightReservationResult.Duplicate returns RETRY (never Duplicate),
        //     and post-admission expiry on curated SearchIndexEntryChanged returns RETRY with zero index writes.
        var dupClock = new FakeTimeProvider(t0);
        bool expireInDup = false;
        using var dupRoot = new EventStoreWebAppFactory();
        dupRoot.EnrollChannel();
        dupRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(midFlightArtifact)));
        IAuthoritativeEventStreamReader dupStreams = CreateDynamicStreamReader(
            () => dupClock.GetUtcNow(),
            _ => StreamAt(dupClock.GetUtcNow(), RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        dupRoot.Router.ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(Hexalith.Memories.EventStore.TenantEventRouteResolution.Accepted(
                new Hexalith.Memories.EventStore.TenantEventRoute(TenantA, "01J0000000000000000000001A", "Claims")));
        dupRoot.PreflightDedup.TryReserveAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (expireInDup)
                {
                    dupClock.Advance(TimeSpan.FromSeconds(10));
                }

                return Task.FromResult(Hexalith.Memories.EventStore.PreflightReservationResult.Duplicate);
            });
        Hexalith.Memories.EventStore.ISearchIndexMaintenance curatedIndex = Substitute.For<Hexalith.Memories.EventStore.ISearchIndexMaintenance>();
        using WebApplicationFactory<Program> dupHost = dupRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(dupClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(dupStreams);
            services.RemoveAll<Hexalith.Memories.EventStore.ISearchIndexMaintenance>();
            services.AddSingleton(curatedIndex);
        }));
        using HttpClient dupClient = dupHost.CreateClient();
        (await PostCloudEventAsync(dupClient, envelope, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        dupClock.Advance(TimeSpan.FromSeconds(55));
        expireInDup = true;
        using (HttpResponseMessage dupExpired = await PostCloudEventAsync(dupClient, envelope, ct))
        {
            dupExpired.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument doc = JsonDocument.Parse(await dupExpired.Content.ReadAsStringAsync(ct));
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
        }

        // Curated SearchIndexEntryChanged expiring during routing -> RETRY with zero search-index mutations.
        var curatedClock = new FakeTimeProvider(t0);
        bool expireCurated = false;
        using var curatedRoot = new EventStoreWebAppFactory();
        curatedRoot.EnrollChannel();
        curatedRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(midFlightArtifact)));
        IAuthoritativeEventStreamReader curatedStreams = CreateDynamicStreamReader(
            () => curatedClock.GetUtcNow(),
            _ => StreamAt(curatedClock.GetUtcNow(), RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        curatedRoot.Router.ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (expireCurated)
                {
                    curatedClock.Advance(TimeSpan.FromSeconds(10));
                }

                return Task.FromResult(Hexalith.Memories.EventStore.TenantEventRouteResolution.Accepted(
                    new Hexalith.Memories.EventStore.TenantEventRoute(TenantA, "01J0000000000000000000001A", "Claims")));
            });
        using WebApplicationFactory<Program> curatedHost = curatedRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(curatedClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(curatedStreams);
            services.RemoveAll<Hexalith.Memories.EventStore.ISearchIndexMaintenance>();
            services.AddSingleton(curatedIndex);
        }));
        using HttpClient curatedClient = curatedHost.CreateClient();
        string curatedEnvelope = $$"""
            {"id":"evt-curated-1","specversion":"1.0","source":"app-source","type":"SearchIndexEntryChanged","data":{"tenantId":"{{TenantA}}","aggregateId":"agg-1","text":"hello" } }
            """;
        (await PostCloudEventAsync(curatedClient, curatedEnvelope, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        curatedIndex.ClearReceivedCalls();
        curatedClock.Advance(TimeSpan.FromSeconds(55));
        expireCurated = true;
        using (HttpResponseMessage curatedExpired = await PostCloudEventAsync(curatedClient, curatedEnvelope, ct))
        {
            curatedExpired.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument doc = JsonDocument.Parse(await curatedExpired.Content.ReadAsStringAsync(ct));
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
        }

        curatedIndex.ReceivedCalls().ShouldBeEmpty();

        // (f) F27: Early freshness-deadline timer firing (before wall/monotonic timestamps cross expiry) still maps to RETRY, never HTTP 500.
        TimerCallback? capturedTimerCallback = null;
        object? capturedTimerState = null;
        TimeProvider earlyTimerClock = Substitute.For<TimeProvider>();
        earlyTimerClock.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        earlyTimerClock.GetUtcNow().Returns(t0);
        earlyTimerClock.GetTimestamp().Returns(1_000_000);
        earlyTimerClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(call =>
            {
                capturedTimerCallback = call.ArgAt<TimerCallback>(0);
                capturedTimerState = call.ArgAt<object?>(1);
                return Substitute.For<ITimer>();
            });
        using var earlyRoot = new EventStoreWebAppFactory();
        earlyRoot.EnrollChannel();
        earlyRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(midFlightArtifact)));
        IAuthoritativeEventStreamReader earlyStreams = CreateDynamicStreamReader(
            () => earlyTimerClock.GetUtcNow(),
            _ => StreamAt(earlyTimerClock.GetUtcNow(), RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        earlyRoot.Router.ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                // Fire the freshness deadline timer early without advancing wall or monotonic clocks!
                capturedTimerCallback?.Invoke(capturedTimerState);
                call.ArgAt<CancellationToken>(2).ThrowIfCancellationRequested();
                return Task.FromResult(Hexalith.Memories.EventStore.TenantEventRouteResolution.Accepted(
                    new Hexalith.Memories.EventStore.TenantEventRoute(TenantA, "01J0000000000000000000001A", "Claims")));
            });
        using WebApplicationFactory<Program> earlyHost = earlyRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(earlyTimerClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(earlyStreams);
        }));
        using HttpClient earlyClient = earlyHost.CreateClient();
        using (HttpResponseMessage earlyResponse = await PostCloudEventAsync(earlyClient, envelope, ct))
        {
            earlyResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument doc = JsonDocument.Parse(await earlyResponse.Content.ReadAsStringAsync(ct));
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
        }

        earlyRoot.Scheduler.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task UnreachableSource_AfterFreshnessWindowExpires_FailsClosedWithSanitizedDiagnosticsAcrossAllAdmissionSurfaces()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        CancellationToken ct = TestContext.Current.CancellationToken;

        OperatorIdentityArtifact rev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators:
            [
                new OperatorHumanPrincipalEntry(
                    ServerTestBearerToken.Issuer,
                    OperatorSubject,
                    $"system:{OperatorSubject}",
                    true,
                    [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.GrantAmendment]),
            ]);

        int secretFetches = 0;
        using var root = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(root, clock);
        ConfigureLocalDaprMetadata(root.DaprClient, WorkerA);
        root.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secretFetches++;
                if (secretFetches == 1)
                {
                    return Task.FromResult(SecretMap(rev1));
                }

                return Task.FromException<Dictionary<string, string>>(
                    new InvalidOperationException($"Secret store unreachable using token {SecretSentinel}"));
            });

        bool failStream = false;
        IAuthoritativeEventStreamReader streamReader = Substitute.For<IAuthoritativeEventStreamReader>();
        streamReader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(_ => failStream
                ? Task.FromException<AuthoritativeStreamReadResult>(new HttpRequestException($"Gateway unreachable at {StreamSecretSentinel}"))
                : Task.FromResult(new AuthoritativeStreamReadResult(
                    StreamAt(clock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))),
                    null)));

        IServer redisServer = ConfigureTenantCases(root, TenantA, CaseAlphaName, TenantB, CaseBetaName);
        IDaprWorkflowClient workflows = Substitute.For<IDaprWorkflowClient>();
        using WebApplicationFactory<Program> host = CreateTrustedHost(root, clock, streamReader, services =>
        {
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(workflows);
        });

        using HttpClient workloadClient = CreateTrustedInvocationClient(host, WorkerA, WorkerA);
        using HttpClient operatorClient = host.CreateClient();
        operatorClient.DefaultRequestHeaders.Add(DaprApplicationTokenMiddleware.DaprApiTokenHeader, ChannelToken);
        operatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));

        // Warm cache at t=0s.
        (await workloadClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // (a) EventStore stream unreachable while artifact is still cached -> fails closed with sanitized 403.
        failStream = true;
        redisServer.ClearReceivedCalls();
        using (HttpResponseMessage streamOutage = await workloadClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(streamOutage, TenantA, WorkerA, CaseAlphaName, StreamSecretSentinel, ct);
        }

        redisServer.ReceivedCalls().ShouldBeEmpty();
        failStream = false;

        // (b) Secret store unreachable after 60s expiry -> both workload and human operator fail closed without leaking SecretSentinel.
        clock.Advance(TimeSpan.FromSeconds(60));
        using (HttpResponseMessage workloadOutage = await workloadClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(workloadOutage, TenantA, WorkerA, CaseAlphaName, SecretSentinel, ct);
        }

        using (HttpResponseMessage operatorPostOutage = await operatorClient.PostAsJsonAsync(
            MemoriesRoutes.Tenants, new TenantProvisioningInput(TenantA, "Tenant A"), MemoriesJsonContext.Options, ct))
        {
            operatorPostOutage.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await operatorPostOutage.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(SecretSentinel);
            body.ShouldNotContain(TenantA);
        }

        using (HttpResponseMessage operatorPatchOutage = await operatorClient.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantA}/grant",
            new TenantGrantAmendmentInput("amend-outage", 0, [WorkerA], []),
            MemoriesJsonContext.Options,
            ct))
        {
            operatorPatchOutage.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await operatorPatchOutage.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(SecretSentinel);
            body.ShouldNotContain(TenantA);
        }

        // Also verify unreachable secret store after 60s expiry returns RETRY on hosted POST /events/ingest without leaking SecretSentinel.
        var psOutageClock = new FakeTimeProvider(t0);
        int psOutageFetches = 0;
        OperatorIdentityArtifact psRev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(PublisherApp, "system:eventstore", false, [])],
            channelRoutes: [new PubSubChannelRouteEntry("pubsub", "memories-events", PublisherApp, TenantA)]);
        using var psOutageRoot = new EventStoreWebAppFactory();
        psOutageRoot.EnrollChannel();
        psOutageRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => ++psOutageFetches == 1
                ? Task.FromResult(SecretMap(psRev1))
                : Task.FromException<Dictionary<string, string>>(new InvalidOperationException($"Secret store unreachable using token {SecretSentinel}")));
        IAuthoritativeEventStreamReader psOutageStreams = CreateDynamicStreamReader(
            () => psOutageClock.GetUtcNow(),
            _ => StreamAt(psOutageClock.GetUtcNow(), RegistrationFor(TenantA, [PublisherApp], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        psOutageRoot.Router.ResolveAsync(TenantA, Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(Hexalith.Memories.EventStore.TenantEventRouteResolution.AutoCreateDisabled(TenantA));
        using WebApplicationFactory<Program> psOutageHost = psOutageRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(psOutageClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(psOutageStreams);
        }));
        using HttpClient psOutageClient = psOutageHost.CreateClient();
        string psOutageEnvelope = $$"""
            {"id":"evt-outage-1","specversion":"1.0","source":"app-source","type":"MyApp.Claims.ClaimSubmittedV2","data":{"tenantId":"{{TenantA}}" } }
            """;
        (await PostCloudEventAsync(psOutageClient, psOutageEnvelope, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        psOutageClock.Advance(TimeSpan.FromSeconds(60));
        psOutageRoot.Router.ClearReceivedCalls();
        using (HttpResponseMessage psOutageResp = await PostCloudEventAsync(psOutageClient, psOutageEnvelope, ct))
        {
            psOutageResp.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await psOutageResp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
            body.ShouldNotContain(SecretSentinel);
            body.ShouldNotContain(TenantA);
        }

        psOutageRoot.Router.ReceivedCalls().ShouldBeEmpty();

        redisServer.ReceivedCalls().ShouldBeEmpty();
        workflows.ReceivedCalls().ShouldBeEmpty();
        foreach (AuditLogCapture entry in root.AuditLogs.Captures)
        {
            entry.Message.ShouldNotContain(SecretSentinel);
            entry.Message.ShouldNotContain(StreamSecretSentinel);
        }
    }

    [Theory]
    [InlineData("missing-published-at")]
    [InlineData("missing-loaded-at")]
    [InlineData("wrong-revocation-bound")]
    [InlineData("missing-event-timestamp")]
    [InlineData("missing-stream-observed-at")]
    public async Task UnknownChangeTimeOrInvalidBound_FailsClosedWithSanitizedDiagnostics(string failure)
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        CancellationToken ct = TestContext.Current.CancellationToken;

        WorkloadIdentityResolution workload = new(
            WorkerA,
            "system:worker-a",
            false,
            new HashSet<OperatorLifecycleOperation>(),
            1,
            failure == "missing-published-at" ? default : t0.AddMinutes(-1),
            t0.AddHours(1),
            failure == "wrong-revocation-bound" ? 120 : 60,
            failure == "missing-loaded-at" ? default : t0);
        IOperatorIdentityArtifactLookup lookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        lookup.ResolveWorkloadAsync(WorkerA, Arg.Any<CancellationToken>())
            .Returns(OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(workload));

        AuthoritativeEventStream stream = StreamAt(
            t0,
            RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)),
            StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4)));
        if (failure == "missing-event-timestamp")
        {
            stream = stream with { Events = [stream.Events[0], stream.Events[1] with { Timestamp = default }] };
        }
        else if (failure == "missing-stream-observed-at")
        {
            stream = stream with { ObservedAt = default };
        }

        IAuthoritativeEventStreamReader streamReader = Substitute.For<IAuthoritativeEventStreamReader>();
        streamReader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, null));

        var gate = new TrustedInternalAdmission(lookup, new CommittedTenantAdmissionReader(() => streamReader, clock), clock);
        DefaultHttpContext context = CreateDirectMiddlewareContext(TenantA, WorkerA);
        var middleware = new TrustedInternalAdmissionMiddleware(_ => throw new InvalidOperationException("Handler must not dispatch."));

        await middleware.InvokeAsync(
            context,
            CreateTransport(CreateLocalDapr(WorkerA)),
            gate,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            clock);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        string body = await reader.ReadToEndAsync(ct);
        body.ShouldContain("TENANT_FORBIDDEN");
        body.ShouldNotContain(TenantA);
        body.ShouldNotContain(WorkerA);
        TrustedInternalAdmissionMiddleware.GetPrincipal(context).ShouldBeNull();
    }

    [Theory]
    [InlineData("default-clock")]
    [InlineData("max-clock")]
    [InlineData("throwing-clock")]
    public async Task MissingOrFaultedClockEvidence_FailsClosedAcrossReaderLookupAdmissionPubSubAndOperatorEndpoints(string clockMode)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset validNow = RoundToSeconds(DateTimeOffset.UtcNow);
        TimeProvider faultyClock = CreateFaultyClock(clockMode);

        // 1. DaprOperatorIdentityArtifactReader + OperatorIdentityArtifactLookupService fail closed without throwing or leaking secrets.
        OperatorIdentityArtifact validArtifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: validNow.AddMinutes(-1),
            expiresAtUtc: validNow.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators:
            [
                new OperatorHumanPrincipalEntry(
                    ServerTestBearerToken.Issuer, OperatorSubject, $"system:{OperatorSubject}", true,
                    [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.GrantAmendment]),
            ],
            channelRoutes: [new PubSubChannelRouteEntry("pubsub", "memories-events", WorkerA, TenantA)]);
        DaprClient dapr = Substitute.For<DaprClient>();
        dapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(validArtifact)));

        // 0. Direct DaprOperatorIdentityArtifactReader.GetCurrentAsync (cold and warm) fails closed without throwing.
        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));
        using var reader = new DaprOperatorIdentityArtifactReader(
            dapr,
            Options.Create(new OperatorIdentityArtifactOptions()),
            faultyClock,
            loggerFactory.CreateLogger<DaprOperatorIdentityArtifactReader>());
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> directReaderResult = await reader.GetCurrentAsync(ct);
        directReaderResult.Succeeded.ShouldBeFalse();
        directReaderResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);
        directReaderResult.SanitizedMessage.ShouldNotBeNull();
        directReaderResult.SanitizedMessage.ShouldNotContain(ClockSecretSentinel);

        var lookup = new OperatorIdentityArtifactLookupService(
            reader,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            loggerFactory.CreateLogger<OperatorIdentityArtifactLookupService>(),
            faultyClock);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> workloadLookup = await lookup.ResolveWorkloadAsync(WorkerA, ct);
        workloadLookup.Succeeded.ShouldBeFalse();
        workloadLookup.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);
        workloadLookup.SanitizedMessage.ShouldNotBeNull();
        workloadLookup.SanitizedMessage.ShouldNotContain(ClockSecretSentinel);

        // 2. CommittedTenantAdmissionReader + TrustedInternalAdmission + hosted POST /events/ingest fail closed.
        IAuthoritativeEventStreamReader streamReader = Substitute.For<IAuthoritativeEventStreamReader>();
        streamReader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(
                StreamAt(validNow, RegistrationFor(TenantA, [WorkerA], validNow.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, validNow.AddMinutes(-4))),
                null));

        var tenantReader = new CommittedTenantAdmissionReader(() => streamReader, faultyClock);
        (await tenantReader.ReadAsync(TenantA, ct)).ShouldBeNull();

        var gate = new TrustedInternalAdmission(lookup, tenantReader, faultyClock, loggerFactory.CreateLogger<TrustedInternalAdmission>());
        (await gate.AuthorizeAsync(WorkerA, TenantA, null, null, ct)).ShouldBeNull();

        using var pubSubRoot = new EventStoreWebAppFactory();
        pubSubRoot.EnrollChannel();
        pubSubRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(validArtifact)));
        using WebApplicationFactory<Program> pubSubHost = pubSubRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(faultyClock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(streamReader);
        }));
        using HttpClient pubSubClient = pubSubHost.CreateClient();
        string pubSubEnvelope = $$"""
            {"id":"evt-clock-fault","specversion":"1.0","source":"app-source","type":"MyApp.Claims.ClaimSubmittedV2","data":{"tenantId":"{{TenantA}}" } }
            """;
        using (HttpResponseMessage pubSubResponse = await PostCloudEventAsync(pubSubClient, pubSubEnvelope, ct))
        {
            pubSubResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await pubSubResponse.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
            body.ShouldNotContain(ClockSecretSentinel);
            body.ShouldNotContain(TenantA);
        }

        pubSubRoot.Router.ReceivedCalls().ShouldBeEmpty();
        pubSubRoot.EventStoreLogs.EventStoreCaptures.ShouldContain(e => e.EventId == 9129 && e.Message.Contains("channel-proof-unavailable", StringComparison.Ordinal));

        // 3. Hosted operator endpoints fail closed with sanitized 503 and zero workflow/command side effects.
        using var opRoot = new TelemetryWebAppFactory();
        opRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(validArtifact)));
        IDaprWorkflowClient workflows = Substitute.For<IDaprWorkflowClient>();
        using WebApplicationFactory<Program> host = opRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(faultyClock);
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(workflows);
        }));
        using HttpClient opClient = host.CreateClient();
        opClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));

        using (HttpResponseMessage postResponse = await opClient.PostAsJsonAsync(
            MemoriesRoutes.Tenants, new TenantProvisioningInput(TenantA, "Tenant A"), MemoriesJsonContext.Options, ct))
        {
            postResponse.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await postResponse.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(ClockSecretSentinel);
            body.ShouldNotContain(TenantA);
        }

        using (HttpResponseMessage patchResponse = await opClient.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantA}/grant",
            new TenantGrantAmendmentInput("amend-faulty-clock", 0, [WorkerA], []),
            MemoriesJsonContext.Options,
            ct))
        {
            patchResponse.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await patchResponse.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(ClockSecretSentinel);
            body.ShouldNotContain(TenantA);
        }

        workflows.ReceivedCalls().ShouldBeEmpty();
        foreach (AuditLogCapture entry in logProvider.Captures)
        {
            entry.Message.ShouldNotContain(ClockSecretSentinel);
            entry.Exception.ShouldBeNull();
        }
    }

    [Fact]
    public async Task CrossTenantDenial_OnRevokedOrUnprovableAuthority_NeverTouchesForeignOrRevokedTenantData()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        CancellationToken ct = TestContext.Current.CancellationToken;

        OperatorIdentityArtifact rev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads:
            [
                new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, []),
                new OperatorWorkloadEntry(WorkerB, "system:worker-b", false, []),
            ]);
        OperatorIdentityArtifact rev2RemovingWorkerA = CreateArtifact(
            revision: 2,
            publishedAtUtc: t0.AddSeconds(2),
            expiresAtUtc: t0.AddHours(1),
            workloads:
            [
                new OperatorWorkloadEntry(WorkerB, "system:worker-b", false, []),
            ]);

        int secretFetches = 0;
        using var root = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(root, clock);
        ConfigureLocalDaprMetadata(root.DaprClient, WorkerA);
        root.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secretFetches++;
                return Task.FromResult(SecretMap(secretFetches == 1 ? rev1 : rev2RemovingWorkerA));
            });

        IAuthoritativeEventStreamReader streamReader = CreateDynamicStreamReader(
            () => clock.GetUtcNow(),
            tenantId => tenantId switch
            {
                TenantA => StreamForTenant(TenantA, clock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))),
                TenantB => StreamForTenant(TenantB, clock.GetUtcNow(), RegistrationFor(TenantB, [WorkerB], t0.AddMinutes(-5)), StatusFor(TenantB, TenantStatus.Active, t0.AddMinutes(-4))),
                _ => null,
            });
        IServer redisServer = ConfigureTenantCases(root, TenantA, CaseAlphaName, TenantB, CaseBetaName);
        using WebApplicationFactory<Program> host = CreateTrustedHost(root, clock, streamReader);

        using HttpClient workerASession = CreateTrustedInvocationClient(host, WorkerA, WorkerA);
        using HttpClient workerBSession = CreateTrustedInvocationClient(host, WorkerB, WorkerA);

        // Before expiry: WorkerA sees TenantA only; foreign TenantB is refused before Redis.
        using (HttpResponseMessage ownTenant = await workerASession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            ownTenant.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await ownTenant.Content.ReadAsStringAsync(ct);
            body.ShouldContain(CaseAlphaName);
            body.ShouldNotContain(CaseBetaName);
        }

        redisServer.ClearReceivedCalls();
        using (HttpResponseMessage crossTenant = await workerASession.GetAsync(MemoriesRoutes.CasesPath(TenantB), ct))
        {
            await AssertSanitizedForbiddenAsync(crossTenant, TenantB, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        redisServer.ReceivedCalls().ShouldBeEmpty();

        // After 60s expiry: WorkerA is denied on BOTH TenantA and TenantB before Redis, while unaffected WorkerB still accesses TenantB.
        clock.Advance(TimeSpan.FromSeconds(60));
        redisServer.ClearReceivedCalls();
        using (HttpResponseMessage revokedOwn = await workerASession.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(revokedOwn, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        using (HttpResponseMessage revokedForeign = await workerASession.GetAsync(MemoriesRoutes.CasesPath(TenantB), ct))
        {
            await AssertSanitizedForbiddenAsync(revokedForeign, TenantB, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        redisServer.ReceivedCalls().ShouldBeEmpty();

        using (HttpResponseMessage controlTenant = await workerBSession.GetAsync(MemoriesRoutes.CasesPath(TenantB), ct))
        {
            controlTenant.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await controlTenant.Content.ReadAsStringAsync(ct);
            body.ShouldContain(CaseBetaName);
            body.ShouldNotContain(CaseAlphaName);
        }
    }

    [Fact]
    public async Task ExpiredWorkloadWithDelegatedBearer_AndPostMiddlewareExpiry_DenyWithoutBearerFallbackOrCaseAccess()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        var clock = new FakeTimeProvider(t0);
        CancellationToken ct = TestContext.Current.CancellationToken;

        // (a) Direct pipeline check: workload admitted with a valid delegated bearer token for TenantA;
        //     freshness expires before authorization policy & TenantAuthorizationEndpointFilter run -> MUST NOT fall back to bearer!
        IOperatorIdentityArtifactLookup lookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        lookup.ResolveWorkloadAsync(WorkerA, Arg.Any<CancellationToken>()).Returns(
            OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(
                new WorkloadIdentityResolution(
                    WorkerA, "system:worker-a", false, new HashSet<OperatorLifecycleOperation>(),
                    1, t0.AddMinutes(-1), t0.AddHours(1), 60, t0)));
        IAuthoritativeEventStreamReader streamReader = CreateDynamicStreamReader(
            () => clock.GetUtcNow(),
            _ => StreamForTenant(TenantA, clock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));

        clock.Advance(TimeSpan.FromSeconds(59)); // 1s left on FreshUntilUtc
        DefaultHttpContext ctx = CreateDirectMiddlewareContext(TenantA, WorkerA);
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ServerTenantClaimsTransformation.TenantClaimType, TenantA),
                new Claim("sub", "delegated-user"),
            ],
            "Bearer"));
        ctx.Request.Headers.Authorization = "Bearer independently-validated";

        var gate = new TrustedInternalAdmission(lookup, new CommittedTenantAdmissionReader(() => streamReader, clock), clock);
        bool filterAdmittedAfterExpiry = true;
        var middleware = new TrustedInternalAdmissionMiddleware(inner =>
        {
            TrustedInternalAdmissionMiddleware.GetPrincipal(inner).ShouldNotBeNull();
            clock.Advance(TimeSpan.FromSeconds(1)); // expires at t0 + 60s
            filterAdmittedAfterExpiry = TenantAuthorizationEndpointFilter.TryAuthorizeTenant(
                inner, TenantA, "cases-list", NullLogger.Instance, out _);
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(
            ctx,
            CreateTransport(CreateLocalDapr(WorkerA)),
            gate,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            clock);

        filterAdmittedAfterExpiry.ShouldBeFalse();

        // (b) Hosted production pipeline check 1 (expired workload in UseAuthorization):
        //     Insert expiryHandler AHEAD of PassThroughAuthorizationHandler so UseAuthorization() itself
        //     evaluates Memories.TrustedInternal.CaseList on an expired workload! Both delegated-bearer
        //     and bearerless expired workloads MUST return sanitized 403 TENANT_FORBIDDEN without reaching
        //     TenantAuthorizationMiddleware or returning 401/empty 403.
        OperatorIdentityArtifact artifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-10),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])]);

        var authzClock = new FakeTimeProvider(t0);
        bool expireInAuthz = false;
        using var authzRoot = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(authzRoot, authzClock);
        ConfigureLocalDaprMetadata(authzRoot.DaprClient, WorkerA);
        authzRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(artifact)));
        IAuthoritativeEventStreamReader authzStreams = CreateDynamicStreamReader(
            () => authzClock.GetUtcNow(),
            _ => StreamForTenant(TenantA, authzClock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        IServer authzRedis = ConfigureTenantCases(authzRoot, TenantA, CaseAlphaName, TenantB, CaseBetaName);

        using WebApplicationFactory<Program> authzHost = CreateTrustedHost(authzRoot, authzClock, authzStreams, services =>
        {
            IAuthorizationHandler expiryHandler = Substitute.For<IAuthorizationHandler>();
            expiryHandler.HandleAsync(Arg.Any<AuthorizationHandlerContext>()).Returns(_ =>
            {
                if (expireInAuthz)
                {
                    authzClock.Advance(TimeSpan.FromSeconds(60));
                }

                return Task.CompletedTask;
            });
            services.Insert(0, ServiceDescriptor.Singleton(expiryHandler));
        });

        using HttpClient authzClient = CreateTrustedInvocationClient(authzHost, WorkerA, WorkerA);
        authzClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create("delegated-user", [TenantA]));
        (await authzClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        expireInAuthz = true;
        authzRedis.ClearReceivedCalls();
        using (HttpResponseMessage expiredDelegatedInAuthz = await authzClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(expiredDelegatedInAuthz, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        // Bearerless trusted-internal workload expiring before UseAuthorization() MUST also return sanitized 403 TENANT_FORBIDDEN (never 401 echoing Request.Path!).
        using HttpClient bearerlessAuthzClient = CreateTrustedInvocationClient(authzHost, WorkerA, WorkerA);
        using (HttpResponseMessage expiredBearerlessInAuthz = await bearerlessAuthzClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(expiredBearerlessInAuthz, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        authzRedis.ReceivedCalls().ShouldBeEmpty();

        // (d) Hosted production pipeline check 3 (expiry during CaseService.ListCasesAsync):
        //     Advance clock past FreshUntilUtc while Redis HashGetAllAsync executes -> CasesEndpoints MUST
        //     recheck workload freshness after ListCasesAsync and return sanitized 403 TENANT_FORBIDDEN instead of 200 OK!
        var readClock = new FakeTimeProvider(t0);
        using var readRoot = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(readRoot, readClock);
        ConfigureLocalDaprMetadata(readRoot.DaprClient, WorkerA);
        readRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(artifact)));
        IAuthoritativeEventStreamReader readStreams = CreateDynamicStreamReader(
            () => readClock.GetUtcNow(),
            _ => StreamForTenant(TenantA, readClock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        ConfigureTenantCases(readRoot, TenantA, CaseAlphaName, TenantB, CaseBetaName);
        readRoot.RedisDatabase.HashGetAllAsync(new RedisKey($"{TenantA}:case:01J0000000000000000000001A"), Arg.Any<CommandFlags>())
            .Returns(_ =>
            {
                readClock.Advance(TimeSpan.FromSeconds(60));
                return Task.FromResult(CaseHash(TenantA, "01J0000000000000000000001A", CaseAlphaName));
            });

        using WebApplicationFactory<Program> readHost = CreateTrustedHost(readRoot, readClock, readStreams);
        using HttpClient readClient = CreateTrustedInvocationClient(readHost, WorkerA, WorkerA);
        using (HttpResponseMessage expiredDuringCaseRead = await readClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(expiredDuringCaseRead, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        // (c) Hosted production pipeline check 2 (post-rate-limiter queuing expiry):
        //     Advance clock past FreshUntilUtc inside UseRateLimiter() (after TenantAuthorizationMiddleware passed,
        //     immediately before real production CasesEndpoints) -> MUST return 403 TENANT_FORBIDDEN with zero Redis calls!
        var queueClock = new FakeTimeProvider(t0);
        bool expireInRateLimiter = false;
        using var queueRoot = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(queueRoot, queueClock);
        ConfigureLocalDaprMetadata(queueRoot.DaprClient, WorkerA);
        queueRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(artifact)));
        IAuthoritativeEventStreamReader queueStreams = CreateDynamicStreamReader(
            () => queueClock.GetUtcNow(),
            _ => StreamForTenant(TenantA, queueClock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        IServer queueRedis = ConfigureTenantCases(queueRoot, TenantA, CaseAlphaName, TenantB, CaseBetaName);

        using WebApplicationFactory<Program> queueHost = CreateTrustedHost(queueRoot, queueClock, queueStreams, services =>
        {
            services.PostConfigure<RateLimiterOptions>(options =>
            {
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                {
                    if (expireInRateLimiter)
                    {
                        queueClock.Advance(TimeSpan.FromSeconds(60));
                    }

                    return RateLimitPartition.GetNoLimiter("test");
                });
            });
        });

        using HttpClient queueClient = CreateTrustedInvocationClient(queueHost, WorkerA, WorkerA);
        queueClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create("delegated-user", [TenantA]));
        (await queueClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        expireInRateLimiter = true;
        queueRedis.ClearReceivedCalls();
        using (HttpResponseMessage expiredInLimiter = await queueClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(expiredInLimiter, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        queueRedis.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task BackwardWallClockStepWithinCachedWindow_ForcesReloadAndStopsSupersededAuthorityWithin60RealSeconds()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        DateTimeOffset wallNow = t0;
        long monotonicTicks = 1_000_000;
        const long ticksPerSecond = TimeSpan.TicksPerSecond;

        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.TimestampFrequency.Returns(ticksPerSecond);
        clock.GetUtcNow().Returns(_ => wallNow);
        clock.GetTimestamp().Returns(_ => monotonicTicks);
        clock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());

        OperatorIdentityArtifact rev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])]);
        OperatorIdentityArtifact rev2RevokingWorkerA = CreateArtifact(
            revision: 2,
            publishedAtUtc: t0.AddSeconds(5),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerB, "system:worker-b", false, [])]);

        int fetches = 0;
        DaprClient dapr = Substitute.For<DaprClient>();
        dapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(++fetches == 1 ? rev1 : rev2RevokingWorkerA)));

        using var reader = new DaprOperatorIdentityArtifactReader(
            dapr,
            Options.Create(new OperatorIdentityArtifactOptions()),
            clock,
            NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        var lookup = new OperatorIdentityArtifactLookupService(
            reader,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            NullLogger<OperatorIdentityArtifactLookupService>.Instance,
            clock);

        CancellationToken ct = TestContext.Current.CancellationToken;

        // t=0s: loads rev 1.
        (await lookup.ResolveWorkloadAsync(WorkerA, ct)).Succeeded.ShouldBeTrue();
        fetches.ShouldBe(1);

        // t=10s: cache hit succeeds and records last observed wall clock at t0+10s.
        wallNow = t0.AddSeconds(10);
        monotonicTicks += 10 * ticksPerSecond;
        (await lookup.ResolveWorkloadAsync(WorkerA, ct)).Succeeded.ShouldBeTrue();
        fetches.ShouldBe(1);

        // (a) Pure monotonic expiry WITHOUT wall-clock regression below _cachedLastObservedUtc:
        // NTP steps wall clock backward 30s at t=55s; by real time t=75s, wallNow = t0+45s
        // (> _cachedLastObservedUtc t0+10s AND < FreshUntilUtc t0+60s), yet monotonic elapsed is 75s >= 60s!
        wallNow = t0.AddSeconds(45);
        monotonicTicks += 65 * ticksPerSecond; // total 75s real elapsed
        OperatorArtifactLookupResult<WorkloadIdentityResolution> afterMonotonicExpiry = await lookup.ResolveWorkloadAsync(WorkerA, ct);
        afterMonotonicExpiry.Succeeded.ShouldBeFalse();
        afterMonotonicExpiry.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        fetches.ShouldBe(2);

        // (b) Sub-60s _cachedLastObservedUtc wall-clock regression forces reload even when monotonic elapsed < 60s.
        OperatorIdentityArtifact rev3 = CreateArtifact(
            revision: 3,
            publishedAtUtc: t0.AddSeconds(5),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])]);
        int regressionFetches = 0;
        DateTimeOffset regWall = t0;
        long regTicks = 1_000_000;
        TimeProvider regClock = Substitute.For<TimeProvider>();
        regClock.TimestampFrequency.Returns(ticksPerSecond);
        regClock.GetUtcNow().Returns(_ => regWall);
        regClock.GetTimestamp().Returns(_ => regTicks);
        regClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        DaprClient regDapr = Substitute.For<DaprClient>();
        regDapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(++regressionFetches == 1 ? rev1 : rev2RevokingWorkerA)));
        using var regReader = new DaprOperatorIdentityArtifactReader(
            regDapr, Options.Create(new OperatorIdentityArtifactOptions()), regClock, NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        (await regReader.GetCurrentAsync(ct)).Value!.Revision.ShouldBe(1);
        regWall = t0.AddSeconds(50);
        regTicks += 50 * ticksPerSecond;
        (await regReader.GetCurrentAsync(ct)).Value!.Revision.ShouldBe(1);
        regWall = t0.AddSeconds(45); // regresses below t0+50s while monotonic is only 55s (< 60s)!
        regTicks += 5 * ticksPerSecond;
        (await regReader.GetCurrentAsync(ct)).Value!.Revision.ShouldBe(2);
        regressionFetches.ShouldBe(2);

        // (c) Monotonic slow-fetch rejection when wall clock steps back during fetch (fetchCompletedUtc - fetchStartedUtc < 60s, monotonic >= 60s).
        DateTimeOffset slowWall = t0;
        long slowTicks = 1_000_000;
        TimeProvider slowClock = Substitute.For<TimeProvider>();
        slowClock.TimestampFrequency.Returns(ticksPerSecond);
        slowClock.GetUtcNow().Returns(_ => slowWall);
        slowClock.GetTimestamp().Returns(_ => slowTicks);
        slowClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        DaprClient slowDapr = Substitute.For<DaprClient>();
        slowDapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                slowWall = t0.AddSeconds(30); // wall elapsed only 30s
                slowTicks += 60 * ticksPerSecond; // real monotonic elapsed 60s!
                return Task.FromResult(SecretMap(rev3));
            });
        using var slowReader = new DaprOperatorIdentityArtifactReader(
            slowDapr, Options.Create(new OperatorIdentityArtifactOptions()), slowClock, NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> slowFetchResult = await slowReader.GetCurrentAsync(ct);
        slowFetchResult.Succeeded.ShouldBeFalse();
        slowFetchResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);
    }

    [Fact]
    public async Task EndToEndMonotonicExpiry_ConcurrentCacheReads_AndFaultedClockHelpers_FailClosedCorrectly()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        const long ticksPerSecond = TimeSpan.TicksPerSecond;
        CancellationToken ct = TestContext.Current.CancellationToken;

        // (a) F1 regression check: concurrent GetCurrentAsync calls with non-decreasing clock must NOT
        //     race on _cachedLastObservedUtc and spuriously evict a fresh cached artifact.
        OperatorIdentityArtifact rev1 = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])]);

        int concurrentFetches = 0;
        long wallAdvanceCalls = 0;
        TimeProvider fastAdvancingClock = Substitute.For<TimeProvider>();
        fastAdvancingClock.TimestampFrequency.Returns(ticksPerSecond);
        fastAdvancingClock.GetUtcNow().Returns(_ =>
        {
            long step = Interlocked.Increment(ref wallAdvanceCalls);
            // Yield deliberately on odd calls to widen the unlocked clock-sampling race window before _cacheGate.
            if ((step & 1) == 1)
            {
                Thread.SpinWait(5_000);
            }

            return t0.AddMilliseconds(step);
        });
        fastAdvancingClock.GetTimestamp().Returns(_ => 1_000_000 + (Volatile.Read(ref wallAdvanceCalls) * (ticksPerSecond / 1000)));
        fastAdvancingClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        DaprClient concurrentDapr = Substitute.For<DaprClient>();
        concurrentDapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                int fetch = Interlocked.Increment(ref concurrentFetches);
                if (fetch == 1)
                {
                    return Task.FromResult(SecretMap(rev1));
                }

                return Task.FromException<Dictionary<string, string>>(new InvalidOperationException("Spurious reload must not occur on fresh cache."));
            });
        using var concurrentReader = new DaprOperatorIdentityArtifactReader(
            concurrentDapr, Options.Create(new OperatorIdentityArtifactOptions()), fastAdvancingClock, NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        (await concurrentReader.GetCurrentAsync(ct)).Succeeded.ShouldBeTrue();

        Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>>[] concurrentReads =
            Enumerable.Range(0, 32).Select(_ => Task.Run(() => concurrentReader.GetCurrentAsync(ct), ct)).ToArray();
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>[] concurrentResults = await Task.WhenAll(concurrentReads);
        concurrentResults.ShouldAllBe(r => r.Succeeded);
        concurrentFetches.ShouldBe(1);

        // (b) F6 & F8: Direct DaprOperatorIdentityArtifactReader fail-closed on TimestampFrequency <= 0 and throwing CreateTimer.
        DaprClient freshSecretDapr = Substitute.For<DaprClient>();
        freshSecretDapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(rev1)));

        TimeProvider zeroFreqClock = Substitute.For<TimeProvider>();
        zeroFreqClock.TimestampFrequency.Returns(0);
        zeroFreqClock.GetUtcNow().Returns(t0);
        zeroFreqClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        using var zeroFreqReader = new DaprOperatorIdentityArtifactReader(
            freshSecretDapr, Options.Create(new OperatorIdentityArtifactOptions()), zeroFreqClock, NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> zeroFreqResult = await zeroFreqReader.GetCurrentAsync(ct);
        zeroFreqResult.Succeeded.ShouldBeFalse();
        zeroFreqResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);

        TimeProvider badTimerClock = Substitute.For<TimeProvider>();
        badTimerClock.TimestampFrequency.Returns(ticksPerSecond);
        badTimerClock.GetUtcNow().Returns(t0);
        badTimerClock.GetTimestamp().Returns(1_000_000);
        badTimerClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => throw new NotSupportedException($"Timer fault: {ClockSecretSentinel}"));
        using var badTimerReader = new DaprOperatorIdentityArtifactReader(
            freshSecretDapr, Options.Create(new OperatorIdentityArtifactOptions()), badTimerClock, NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> badTimerResult = await badTimerReader.GetCurrentAsync(ct);
        badTimerResult.Succeeded.ShouldBeFalse();
        badTimerResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);
        badTimerResult.SanitizedMessage!.ShouldNotContain(ClockSecretSentinel);

        // (c) F7: Near-MaxValue clock does not throw ArgumentOutOfRangeException on + MaxEventClockSkew.
        DateTimeOffset nearMax = DateTimeOffset.MaxValue.AddMilliseconds(-500);
        var nearMaxClock = new FakeTimeProvider(nearMax);
        var nearMaxState = new CommittedTenantAdmissionState(
            TenantStatus.Active, [WorkerA], null, null, null, nearMax.AddSeconds(-10), nearMax.AddSeconds(-5), 60);
        AdmissionAuthorityFreshness.IsFresh(nearMaxState, nearMaxClock, out _, out _).ShouldBeFalse();

        // (d) F3: End-to-end monotonic expiry across idle backward wall-clock step + rate-limiter queue wait in hosted CasesEndpoints.
        DateTimeOffset e2eWall = t0;
        long e2eTicks = 1_000_000;
        TimeProvider e2eClock = Substitute.For<TimeProvider>();
        e2eClock.TimestampFrequency.Returns(ticksPerSecond);
        e2eClock.GetUtcNow().Returns(_ => e2eWall);
        e2eClock.GetTimestamp().Returns(_ => e2eTicks);
        e2eClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());

        bool delayInLimiter = false;
        using var e2eRoot = new EventStoreWebAppFactory();
        ConfigureTrustedInternalHost(e2eRoot, e2eClock);
        ConfigureLocalDaprMetadata(e2eRoot.DaprClient, WorkerA);
        e2eRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(rev1)));
        IAuthoritativeEventStreamReader e2eStreams = CreateDynamicStreamReader(
            () => e2eClock.GetUtcNow(),
            _ => StreamForTenant(TenantA, e2eClock.GetUtcNow(), RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))));
        IServer e2eRedis = ConfigureTenantCases(e2eRoot, TenantA, CaseAlphaName, TenantB, CaseBetaName);

        using WebApplicationFactory<Program> e2eHost = CreateTrustedHost(e2eRoot, e2eClock, e2eStreams, services =>
        {
            services.PostConfigure<RateLimiterOptions>(options =>
            {
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                {
                    if (delayInLimiter)
                    {
                        // 10 more real seconds pass while queued: total 65s real elapsed, wall reads only t0+50s (< t0+60s)!
                        e2eWall = e2eWall.AddSeconds(10);
                        e2eTicks += 10 * ticksPerSecond;
                    }

                    return RateLimitPartition.GetNoLimiter("test");
                });
            });
        });

        using HttpClient e2eClient = CreateTrustedInvocationClient(e2eHost, WorkerA, WorkerA);
        // Load rev1 at real t=0s, wall t0.
        (await e2eClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        // While idle, NTP steps wall back 15s; at real t=55s (5 real seconds left), wall reads t0+40s.
        e2eWall = t0.AddSeconds(40);
        e2eTicks += 55 * ticksPerSecond;
        delayInLimiter = true;
        e2eRedis.ClearReceivedCalls();
        using (HttpResponseMessage expiredAfterBackwardStep = await e2eClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            await AssertSanitizedForbiddenAsync(expiredAfterBackwardStep, TenantA, WorkerA, CaseAlphaName, CaseBetaName, ct);
        }

        e2eRedis.ReceivedCalls().ShouldBeEmpty();

        // (e) F28: Short-lived artifact (ExpiresAtUtc = t0 + 20s < t0 + 60s) enforces its tighter 20s monotonic ceiling across a backward wall-clock step.
        DateTimeOffset shortWall = t0;
        long shortTicks = 1_000_000;
        TimeProvider shortClock = Substitute.For<TimeProvider>();
        shortClock.TimestampFrequency.Returns(ticksPerSecond);
        shortClock.GetUtcNow().Returns(_ => shortWall);
        shortClock.GetTimestamp().Returns(_ => shortTicks);
        shortClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        OperatorIdentityArtifact shortArtifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddSeconds(20),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])]);
        int shortFetches = 0;
        DaprClient shortDapr = Substitute.For<DaprClient>();
        shortDapr.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => ++shortFetches == 1
                ? Task.FromResult(SecretMap(shortArtifact))
                : Task.FromException<Dictionary<string, string>>(new InvalidOperationException("expired-reload")));
        using var shortReader = new DaprOperatorIdentityArtifactReader(
            shortDapr, Options.Create(new OperatorIdentityArtifactOptions()), shortClock, NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> shortInitial = await shortReader.GetCurrentAsync(ct);
        shortInitial.Succeeded.ShouldBeTrue();
        // 25 real seconds pass while NTP steps wall back 10s (wall = t0 + 15s < ExpiresAtUtc t0 + 20s): MUST fail monotonic 20s window!
        shortWall = t0.AddSeconds(15);
        shortTicks += 25 * ticksPerSecond;
        AdmissionAuthorityFreshness.IsFresh(shortInitial.Value, shortClock, out _, out _).ShouldBeFalse();
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> shortReload = await shortReader.GetCurrentAsync(ct);
        shortReload.Succeeded.ShouldBeFalse();
        shortReload.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);
        shortFetches.ShouldBe(2);
    }

    [Fact]
    public async Task PubSubAndGrantReviewGaps_RetryOnInvalidArtifact_PostWorkflowRevocation403_AndLookupGuards()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        const long ticksPerSecond = TimeSpan.TicksPerSecond;
        CancellationToken ct = TestContext.Current.CancellationToken;

        // (a) F12: InvalidArtifact (missing PublishedAtUtc / unknown change time) on POST /events/ingest returns RETRY (not DROP!).
        var invalidClock = new FakeTimeProvider(t0);
        using var invalidRoot = new EventStoreWebAppFactory();
        invalidRoot.EnrollChannel();
        IOperatorIdentityArtifactLookup invalidLookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        invalidLookup.ResolvePubSubCandidateRouteAsync("pubsub", "memories-events", PublisherApp, Arg.Any<CancellationToken>())
            .Returns(OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(
                OperatorArtifactDiagnosticCode.InvalidArtifact, "Operator identity artifact timestamps are missing or invalid."));
        using WebApplicationFactory<Program> invalidHost = invalidRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(invalidClock);
            services.RemoveAll<IOperatorIdentityArtifactLookup>();
            services.AddSingleton(invalidLookup);
        }));
        using HttpClient invalidClient = invalidHost.CreateClient();
        string envelope = $$"""
            {"id":"evt-invalid-1","specversion":"1.0","source":"app-source","type":"MyApp.Claims.ClaimSubmittedV2","data":{"tenantId":"{{TenantA}}" } }
            """;
        using (HttpResponseMessage invalidPubSub = await PostCloudEventAsync(invalidClient, envelope, ct))
        {
            invalidPubSub.StatusCode.ShouldBe(HttpStatusCode.OK);
            string body = await invalidPubSub.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("status").GetString().ShouldBe("RETRY");
            body.ShouldNotContain(TenantA);
        }

        invalidRoot.Router.ReceivedCalls().ShouldBeEmpty();

        // (a2) Hosted unknown change time (missing PublishedAtUtc) & invalid revocationMaxAgeSeconds on POST /api/v1/tenants and PATCH /grant -> 503 OPERATOR_AUTHORITY_UNAVAILABLE.
        using var unknownOpRoot = new TelemetryWebAppFactory();
        unknownOpRoot.DaprClient.GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(SecretMap(CreateArtifact(
                revision: 1,
                publishedAtUtc: default,
                expiresAtUtc: t0.AddHours(1),
                workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
                humanOperators:
                [
                    new OperatorHumanPrincipalEntry(
                        ServerTestBearerToken.Issuer, OperatorSubject, $"system:{OperatorSubject}", true,
                        [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.GrantAmendment]),
                ]))));
        IDaprWorkflowClient unknownOpWorkflows = Substitute.For<IDaprWorkflowClient>();
        using WebApplicationFactory<Program> unknownOpHost = unknownOpRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(t0));
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(unknownOpWorkflows);
        }));
        using HttpClient unknownOpClient = unknownOpHost.CreateClient();
        unknownOpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));
        using (HttpResponseMessage unknownPost = await unknownOpClient.PostAsJsonAsync(
            MemoriesRoutes.Tenants, new TenantProvisioningInput(TenantA, "Tenant A"), MemoriesJsonContext.Options, ct))
        {
            unknownPost.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await unknownPost.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(TenantA);
        }

        using (HttpResponseMessage unknownPatch = await unknownOpClient.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantA}/grant",
            new TenantGrantAmendmentInput("amend-unknown-time", 0, [WorkerA], []),
            MemoriesJsonContext.Options,
            ct))
        {
            unknownPatch.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await unknownPatch.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
            body.ShouldNotContain(TenantA);
        }

        unknownOpWorkflows.ReceivedCalls().ShouldBeEmpty();

        // (b) F9 & F16: OperatorIdentityArtifactLookupService with VALID clock fails closed on stale non-Dapr snapshot AND on mid-read backward clock step.
        OperatorIdentityArtifact validArtifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-10),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])]);
        ValidatedOperatorIdentityArtifact staleSnapshot =
            OperatorIdentityArtifactValidator.Validate(validArtifact, t0.AddMinutes(-5)).Value.ShouldNotBeNull();
        IOperatorIdentityArtifactReader staleReader = Substitute.For<IOperatorIdentityArtifactReader>();
        staleReader.GetCurrentAsync(Arg.Any<CancellationToken>())
            .Returns(OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Success(staleSnapshot));
        var validClockLookup = new OperatorIdentityArtifactLookupService(
            staleReader, Options.Create(new MemoriesServerAuthenticationOptions()), NullLogger<OperatorIdentityArtifactLookupService>.Instance, new FakeTimeProvider(t0));
        OperatorArtifactLookupResult<WorkloadIdentityResolution> staleResult = await validClockLookup.ResolveWorkloadAsync(WorkerA, ct);
        staleResult.Succeeded.ShouldBeFalse();
        staleResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);

        DateTimeOffset lookupWall = t0.AddSeconds(20);
        TimeProvider regressingLookupClock = Substitute.For<TimeProvider>();
        regressingLookupClock.TimestampFrequency.Returns(ticksPerSecond);
        regressingLookupClock.GetUtcNow().Returns(_ => lookupWall);
        regressingLookupClock.GetTimestamp().Returns(1_000_000);
        ValidatedOperatorIdentityArtifact freshSnapshot =
            OperatorIdentityArtifactValidator.Validate(validArtifact, t0).Value.ShouldNotBeNull();
        IOperatorIdentityArtifactReader regressingReader = Substitute.For<IOperatorIdentityArtifactReader>();
        regressingReader.GetCurrentAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                lookupWall = t0.AddSeconds(10); // regresses below pre-read t0+20s while still >= LoadedAtUtc t0!
                return Task.FromResult(OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Success(freshSnapshot));
            });
        var regressingLookup = new OperatorIdentityArtifactLookupService(
            regressingReader, Options.Create(new MemoriesServerAuthenticationOptions()), NullLogger<OperatorIdentityArtifactLookupService>.Instance, regressingLookupClock);
        OperatorArtifactLookupResult<WorkloadIdentityResolution> regressedLookupResult = await regressingLookup.ResolveWorkloadAsync(WorkerA, ct);
        regressedLookupResult.Succeeded.ShouldBeFalse();
        regressedLookupResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);

        // (c) F16: Combined FreshUntilUtc selects min(workload.FreshUntilUtc, tenant.FreshUntilUtc) when tenant.ObservedAtUtc < workload.LoadedAtUtc.
        var combinedClock = new FakeTimeProvider(t0.AddSeconds(30));
        IOperatorIdentityArtifactLookup newerArtifactLookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        newerArtifactLookup.ResolveWorkloadAsync(WorkerA, Arg.Any<CancellationToken>()).Returns(
            OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(
                new WorkloadIdentityResolution(
                    WorkerA, "system:worker-a", false, new HashSet<OperatorLifecycleOperation>(),
                    1, t0.AddMinutes(-1), t0.AddHours(1), 60, t0.AddSeconds(30))));
        IAuthoritativeEventStreamReader olderStreamReader = Substitute.For<IAuthoritativeEventStreamReader>();
        olderStreamReader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(
                StreamForTenant(TenantA, t0, RegistrationFor(TenantA, [WorkerA], t0.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, t0.AddMinutes(-4))),
                null));
        var combinedGate = new TrustedInternalAdmission(
            newerArtifactLookup, new CommittedTenantAdmissionReader(() => olderStreamReader, combinedClock), combinedClock);
        TrustedInternalPrincipal? combinedPrincipal = await combinedGate.AuthorizeAsync(WorkerA, TenantA, null, null, ct);
        combinedPrincipal.ShouldNotBeNull();
        combinedPrincipal.FreshUntilUtc.ShouldBe(t0.AddSeconds(60));
        combinedClock.Advance(TimeSpan.FromSeconds(29)); // t0+59s -> still fresh
        AdmissionAuthorityFreshness.IsFresh(combinedPrincipal, combinedClock).ShouldBeTrue();
        combinedClock.Advance(TimeSpan.FromSeconds(1)); // t0+60s -> expired even though artifact FreshUntilUtc is t0+90s!
        AdmissionAuthorityFreshness.IsFresh(combinedPrincipal, combinedClock).ShouldBeFalse();

        // (d) F11: PATCH /api/v1/tenants/{tenantId}/grant post-workflow explicit operator revocation returns 403 OPERATOR_FORBIDDEN (not 503!).
        var grantClock = new FakeTimeProvider(t0);
        OperatorHumanPrincipalEntry opEntry = new(
            ServerTestBearerToken.Issuer, OperatorSubject, $"system:{OperatorSubject}", true,
            [OperatorLifecycleOperation.GrantAmendment]);
        OperatorIdentityArtifact grantArtifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators: [opEntry]);
        ValidatedOperatorIdentityArtifact validatedGrantArtifact = OperatorIdentityArtifactValidator.Validate(grantArtifact, t0).Value.ShouldNotBeNull();
        HumanOperatorResolution opRes = validatedGrantArtifact.HumanOperatorsByIdentity[new(ServerTestBearerToken.Issuer, OperatorSubject)] with
        {
            WorkloadsByAppId = validatedGrantArtifact.WorkloadsByAppId,
        };
        int authCalls = 0;
        IOperatorIdentityArtifactLookup grantLookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        grantLookup.AuthorizeHumanLifecycleOperationAsync(
                Arg.Any<ClaimsPrincipal>(), OperatorLifecycleOperation.GrantAmendment, Arg.Any<CancellationToken>())
            .Returns(_ => ++authCalls == 1
                ? OperatorArtifactLookupResult<HumanOperatorResolution>.Success(opRes)
                : OperatorArtifactLookupResult<HumanOperatorResolution>.Failure(
                    OperatorArtifactDiagnosticCode.UnknownIdentity, "Operator revoked."));

        using var grantRoot = new TelemetryWebAppFactory();
        var activeEntry = new StoredTenantRegistryEntry(
            new StoredTenantInfo(TenantA, "Tenant A", TenantStatus.Active, t0.AddMinutes(-5)),
            null,
            InitiatingPrincipal: $"system:{OperatorSubject}")
        {
            GrantAppIds = [],
            MaterializedGrantAppIds = [],
            ProvisioningAttemptId = "attempt-1",
        };
        grantRoot.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantA}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<StoredTenantRegistryEntry?>(activeEntry));

        string? capturedInstanceId = null;
        TenantGrantWorkflowInput? capturedInput = null;
        IDaprWorkflowClient grantWorkflows = Substitute.For<IDaprWorkflowClient>();
        grantWorkflows.ScheduleNewWorkflowAsync(
                nameof(TenantGrantAmendmentWorkflow), Arg.Any<string>(), Arg.Do<TenantGrantWorkflowInput>(v => capturedInput = v), (DateTimeOffset?)null, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedInstanceId = call.ArgAt<string>(1);
                return Task.FromResult(capturedInstanceId!);
            });
        grantWorkflows.WaitForWorkflowCompletionAsync(Arg.Any<string>(), true, Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(CreateWorkflowState(
                call.ArgAt<string>(0),
                nameof(TenantGrantAmendmentWorkflow),
                WorkflowRuntimeStatus.Completed,
                capturedInput)));

        using WebApplicationFactory<Program> grantHost = grantRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(grantClock);
            services.RemoveAll<IOperatorIdentityArtifactLookup>();
            services.AddSingleton(grantLookup);
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(grantWorkflows);
        }));
        using HttpClient grantClient = grantHost.CreateClient();
        grantClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));
        using (HttpResponseMessage revokedAfterWorkflow = await grantClient.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantA}/grant",
            new TenantGrantAmendmentInput("amend-post-revoke", 0, [WorkerA], []),
            MemoriesJsonContext.Options,
            ct))
        {
            revokedAfterWorkflow.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            string body = await revokedAfterWorkflow.Content.ReadAsStringAsync(ct);
            body.ShouldContain("OPERATOR_FORBIDDEN");
            body.ShouldNotContain(TenantA);
        }

        // (e) F16: Mid-request backward clock regression on POST /api/v1/tenants and PATCH /grant fails closed with 503 OPERATOR_AUTHORITY_UNAVAILABLE.
        DateTimeOffset regOpWall = t0.AddSeconds(50);
        long regOpTicks = 50 * ticksPerSecond;
        TimeProvider regOpClock = Substitute.For<TimeProvider>();
        regOpClock.TimestampFrequency.Returns(ticksPerSecond);
        regOpClock.GetUtcNow().Returns(_ => regOpWall);
        regOpClock.GetTimestamp().Returns(_ => regOpTicks);
        regOpClock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());

        OperatorHumanPrincipalEntry bothOps = new(
            ServerTestBearerToken.Issuer, OperatorSubject, $"system:{OperatorSubject}", true,
            [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.GrantAmendment]);
        OperatorIdentityArtifact bothArtifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-1),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])],
            humanOperators: [bothOps]);
        ValidatedOperatorIdentityArtifact bothValidated = OperatorIdentityArtifactValidator.Validate(bothArtifact, t0).Value.ShouldNotBeNull();
        HumanOperatorResolution bothRes = bothValidated.HumanOperatorsByIdentity[new(ServerTestBearerToken.Issuer, OperatorSubject)] with
        {
            WorkloadsByAppId = bothValidated.WorkloadsByAppId,
        };
        IOperatorIdentityArtifactLookup regOpLookup = Substitute.For<IOperatorIdentityArtifactLookup>();
        regOpLookup.AuthorizeHumanLifecycleOperationAsync(
                Arg.Any<ClaimsPrincipal>(), Arg.Any<OperatorLifecycleOperation>(), Arg.Any<CancellationToken>())
            .Returns(OperatorArtifactLookupResult<HumanOperatorResolution>.Success(bothRes));

        using var regOpRoot = new TelemetryWebAppFactory();
        regOpRoot.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", $"tenant-registry-{TenantA}", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                regOpWall = t0.AddSeconds(30); // regresses below watermark t0+50s while still inside [t0, t0+60s)!
                return Task.FromResult<StoredTenantRegistryEntry?>(activeEntry);
            });
        IDaprWorkflowClient regOpWorkflows = Substitute.For<IDaprWorkflowClient>();
        using WebApplicationFactory<Program> regOpHost = regOpRoot.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(regOpClock);
            services.RemoveAll<IOperatorIdentityArtifactLookup>();
            services.AddSingleton(regOpLookup);
            services.RemoveAll<IDaprWorkflowClient>();
            services.AddSingleton(regOpWorkflows);
        }));
        using HttpClient regOpClient = regOpHost.CreateClient();
        regOpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create(OperatorSubject, []));

        using (HttpResponseMessage regressedPost = await regOpClient.PostAsJsonAsync(
            MemoriesRoutes.Tenants, new TenantProvisioningInput(TenantA, "Tenant A"), MemoriesJsonContext.Options, ct))
        {
            regressedPost.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await regressedPost.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
        }

        regOpWall = t0.AddSeconds(50);
        using (HttpResponseMessage regressedPatch = await regOpClient.PatchAsJsonAsync(
            $"/api/v1/tenants/{TenantA}/grant",
            new TenantGrantAmendmentInput("amend-midflight-regress", 0, [WorkerA], []),
            MemoriesJsonContext.Options,
            ct))
        {
            regressedPatch.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await regressedPatch.Content.ReadAsStringAsync(ct)).ShouldContain("OPERATOR_AUTHORITY_UNAVAILABLE");
        }

        regOpWorkflows.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task LookupService_WithMissingClockOnNonDaprReader_FailsClosedWithSanitizedDiagnostic()
    {
        DateTimeOffset t0 = RoundToSeconds(DateTimeOffset.UtcNow);
        OperatorIdentityArtifact artifact = CreateArtifact(
            revision: 1,
            publishedAtUtc: t0.AddMinutes(-10),
            expiresAtUtc: t0.AddHours(1),
            workloads: [new OperatorWorkloadEntry(WorkerA, "system:worker-a", false, [])]);
        ValidatedOperatorIdentityArtifact staleSnapshot =
            OperatorIdentityArtifactValidator.Validate(artifact, t0.AddMinutes(-5)).Value.ShouldNotBeNull();

        IOperatorIdentityArtifactReader customReader = Substitute.For<IOperatorIdentityArtifactReader>();
        customReader.GetCurrentAsync(Arg.Any<CancellationToken>())
            .Returns(OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Success(staleSnapshot));

        var lookup = new OperatorIdentityArtifactLookupService(
            customReader,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            NullLogger<OperatorIdentityArtifactLookupService>.Instance,
            timeProvider: null);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> result =
            await lookup.ResolveWorkloadAsync(WorkerA, TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);
    }

    private static DateTimeOffset RoundToSeconds(DateTimeOffset value)
        => new(value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second, TimeSpan.Zero);

    private static OperatorIdentityArtifact CreateArtifact(
        long revision,
        DateTimeOffset publishedAtUtc,
        DateTimeOffset expiresAtUtc,
        IReadOnlyList<OperatorWorkloadEntry> workloads,
        IReadOnlyList<OperatorHumanPrincipalEntry>? humanOperators = null,
        IReadOnlyList<PubSubChannelRouteEntry>? channelRoutes = null)
        => OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: revision,
            publishedAtUtc: publishedAtUtc,
            expiresAtUtc: expiresAtUtc,
            workloads: workloads,
            humanOperators: humanOperators ?? [],
            channelRoutes: channelRoutes ?? []);

    private static Dictionary<string, string> SecretMap(OperatorIdentityArtifact artifact)
        => new(StringComparer.Ordinal)
        {
            [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(artifact),
        };

    private static TenantRegisteredEvent RegistrationFor(string tenantId, IReadOnlyList<string> apps, DateTimeOffset at)
        => new(tenantId, $"Tenant {tenantId}", at)
        {
            GrantAppIds = apps,
            InitiatingIdentityFingerprint = _fingerprint,
            InitiatingPrincipal = $"system:{OperatorSubject}",
            OperatorArtifactRevision = 1,
            ProvisioningAttemptId = $"provision-{tenantId}-0001",
        };

    private static TenantLifecycleStatusUpdatedEvent StatusFor(string tenantId, TenantStatus status, DateTimeOffset at)
        => new(tenantId, status, at) { AllowProvisioningRetry = false };

    private static TenantGrantAmendedEvent GrantRemovalEvent(string tenantId, IReadOnlyList<string> previous, string removedApp)
    {
        var command = new AmendTenantGrantCommand(
            tenantId,
            new TenantGrantAmendmentInput("revoke-app-1", 0, [], [removedApp]),
            previous,
            $"system:{OperatorSubject}",
            _fingerprint,
            1);
        return new TenantGrantAmendedEvent(command, 1, command.ResultingAppIds());
    }

    private static IAuthoritativeEventStreamReader CreateDynamicStreamReader(
        Func<DateTimeOffset> getNow,
        Func<string, AuthoritativeEventStream?> streamFactory)
    {
        IAuthoritativeEventStreamReader reader = Substitute.For<IAuthoritativeEventStreamReader>();
        reader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                AggregateIdentity id = call.Arg<AggregateIdentity>();
                AuthoritativeEventStream? stream = streamFactory(id.TenantId);
                return Task.FromResult(new AuthoritativeStreamReadResult(stream, stream is null ? "missing" : null));
            });
        return reader;
    }

    private static void ConfigureTrustedInternalHost(EventStoreWebAppFactory root, TimeProvider clock)
    {
        root.ConfigurationOverrides["TrustedInternalAdmission:Enabled"] = "true";
        root.ConfigurationOverrides["TrustedInternalAdmission:WorkerAppId"] = WorkerA;
        root.ConfigurationOverrides["TrustedInternalAdmission:Namespace"] = "default";
        root.ConfigurationOverrides["TrustedInternalAdmission:ReceiverChannelToken"] = ChannelToken;
        root.ConfigurationOverrides[DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable] = ChannelToken;
        root.ConfigurationOverrides[DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey] = ChannelToken;
        root.ConfigurationOverrides["DAPR_API_TOKEN"] = "distinct-local-sidecar-token";
        _ = clock;
    }

    private static void ConfigureLocalDaprMetadata(DaprClient dapr, string worker)
        => dapr.GetMetadataAsync(Arg.Any<CancellationToken>()).Returns(
            new DaprMetadata(worker, [], new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["daprRuntimeVersion"] = "1.19.3",
            }, []));

    private static IServer ConfigureTenantCases(
        EventStoreWebAppFactory root,
        string tenantA,
        string caseAName,
        string tenantB,
        string caseBName)
    {
        EndPoint endpoint = new IPEndPoint(IPAddress.Loopback, 6379);
        IServer server = Substitute.For<IServer>();
        root.RedisDatabase.Multiplexer.Returns(root.RedisMultiplexer);
        root.RedisMultiplexer.GetEndPoints(Arg.Any<bool>()).Returns([endpoint]);
        root.RedisMultiplexer.GetServer(endpoint, Arg.Any<object>()).Returns(server);

        string keyA = $"{tenantA}:case:01J0000000000000000000001A";
        string keyB = $"{tenantB}:case:01J0000000000000000000002B";
        server.Keys(Arg.Any<int>(), Arg.Is<RedisValue>(v => v == $"{tenantA}:case:*"), Arg.Any<int>(), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CommandFlags>())
            .Returns([new RedisKey(keyA)]);
        server.Keys(Arg.Any<int>(), Arg.Is<RedisValue>(v => v == $"{tenantB}:case:*"), Arg.Any<int>(), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CommandFlags>())
            .Returns([new RedisKey(keyB)]);
        root.RedisDatabase.HashGetAllAsync(new RedisKey(keyA), Arg.Any<CommandFlags>())
            .Returns(CaseHash(tenantA, "01J0000000000000000000001A", caseAName));
        root.RedisDatabase.HashGetAllAsync(new RedisKey(keyB), Arg.Any<CommandFlags>())
            .Returns(CaseHash(tenantB, "01J0000000000000000000002B", caseBName));
        return server;
    }

    private static HashEntry[] CaseHash(string tenantId, string caseId, string name)
        =>
        [
            new("id", caseId),
            new("tenantId", tenantId),
            new("name", name),
            new("createdAt", DateTimeOffset.UtcNow.ToString("O")),
            new("updatedAt", DateTimeOffset.UtcNow.ToString("O")),
        ];

    private static WebApplicationFactory<Program> CreateTrustedHost(
        EventStoreWebAppFactory root,
        TimeProvider clock,
        IAuthoritativeEventStreamReader streamReader,
        Action<IServiceCollection>? extra = null)
        => root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(clock);
            services.RemoveAll<IAuthoritativeEventStreamReader>();
            services.AddSingleton(streamReader);

            IStartupFilter loopback = Substitute.For<IStartupFilter>();
            loopback.Configure(Arg.Any<Action<IApplicationBuilder>>()).Returns(call =>
            {
                Action<IApplicationBuilder> next = call.Arg<Action<IApplicationBuilder>>();
                return app =>
                {
                    app.Use((context, middlewareNext) =>
                    {
                        context.Connection.RemoteIpAddress ??= IPAddress.Loopback;
                        return middlewareNext();
                    });
                    next(app);
                };
            });
            services.AddSingleton(loopback);
            extra?.Invoke(services);
        }));

    private static HttpClient CreateTrustedInvocationClient(
        WebApplicationFactory<Program> host,
        string callerAppId,
        string calleeAppId)
    {
        HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Remove(DaprApplicationTokenMiddleware.DaprApiTokenHeader);
        client.DefaultRequestHeaders.Add(DaprApplicationTokenMiddleware.DaprApiTokenHeader, ChannelToken);
        client.DefaultRequestHeaders.Add("dapr-caller-app-id", callerAppId);
        client.DefaultRequestHeaders.Add("dapr-caller-namespace", "default");
        client.DefaultRequestHeaders.Add("dapr-callee-app-id", calleeAppId);
        return client;
    }

    private static async Task AssertSanitizedForbiddenAsync(
        HttpResponseMessage response,
        string tenantId,
        string appId,
        string restrictedCase,
        string sensitiveSentinel,
        CancellationToken cancellationToken)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        body.ShouldContain("TENANT_FORBIDDEN");
        body.ShouldNotContain(tenantId);
        body.ShouldNotContain(appId);
        body.ShouldNotContain(restrictedCase);
        body.ShouldNotContain(sensitiveSentinel);
    }

    private static Task<HttpResponseMessage> PostCloudEventAsync(HttpClient client, string envelope, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/events/ingest")
        {
            Content = new StringContent(envelope, Encoding.UTF8, "application/cloudevents+json"),
        };
        return client.SendAsync(request, ct);
    }

    private static DefaultHttpContext CreateDirectMiddlewareContext(string tenantId, string worker)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Method = HttpMethods.Get;
        context.Request.RouteValues["tenantId"] = tenantId;
        context.Request.Headers["dapr-caller-app-id"] = worker;
        context.Request.Headers["dapr-caller-namespace"] = "default";
        context.Request.Headers["dapr-callee-app-id"] = worker;
        context.Request.Headers["dapr-api-token"] = ChannelToken;
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(TrustedInternalAdmissionMiddleware.CaseList), "case list"));
        return context;
    }

    private static DaprClient CreateLocalDapr(string worker)
    {
        DaprClient dapr = Substitute.For<DaprClient>();
        ConfigureLocalDaprMetadata(dapr, worker);
        return dapr;
    }

    private static TrustedInternalTransport CreateTransport(DaprClient dapr)
        => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["TrustedInternalAdmission:Enabled"] = "true",
            ["TrustedInternalAdmission:WorkerAppId"] = WorkerA,
            ["TrustedInternalAdmission:Namespace"] = "default",
            ["TrustedInternalAdmission:ReceiverChannelToken"] = ChannelToken,
            ["APP_API_TOKEN"] = ChannelToken,
            ["DAPR_API_TOKEN"] = "distinct-local-sidecar-token",
        }).Build(), dapr);

    private static TimeProvider CreateFaultyClock(string clockMode)
    {
        TimeProvider provider = Substitute.For<TimeProvider>();
        provider.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        switch (clockMode)
        {
            case "default-clock":
                provider.GetUtcNow().Returns(default(DateTimeOffset));
                break;
            case "max-clock":
                provider.GetUtcNow().Returns(DateTimeOffset.MaxValue);
                break;
            case "throwing-clock":
                provider.GetUtcNow().Returns(_ => throw new InvalidOperationException($"Clock failed: {ClockSecretSentinel}"));
                break;
        }

        return provider;
    }

    private static AuthoritativeEventStream StreamForTenant(string tenantId, DateTimeOffset at, params object[] payloads)
    {
        StreamReadEvent[] events = [.. payloads.Select((payload, index) => new StreamReadEvent(
            index + 1,
            payload.GetType().FullName!,
            JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web),
            "json",
            1,
            $"id-{tenantId}-{index}",
            null,
            null,
            at,
            null))];
        return new(new(tenantId, MemoriesDomain.Tenants, tenantId), events.Length, at, events, "observation")
        {
            NativeProof = new(
                1,
                tenantId,
                MemoriesDomain.Tenants,
                tenantId,
                "incarnation",
                events.Length,
                events[^1].MessageId,
                "digest",
                1,
                false),
        };
    }

    private static WorkflowState CreateWorkflowState(
        string instanceId,
        string workflowName,
        WorkflowRuntimeStatus status,
        object? input = null)
    {
        JsonDaprSerializer serializer = new();
        Type metadataType = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", throwOnError: true)!;
        DateTime now = DateTime.UtcNow;
        object metadata = Activator.CreateInstance(metadataType, instanceId, workflowName, status, now, now, serializer)!;
        if (input is not null)
        {
            metadataType.GetProperty("SerializedInput")!.SetValue(metadata, serializer.Serialize(input));
        }

        return (WorkflowState)Activator.CreateInstance(
            typeof(WorkflowState),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            args: [metadata],
            culture: null)!;
    }
}
