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

        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));
        using var reader = new DaprOperatorIdentityArtifactReader(
            dapr,
            Options.Create(new OperatorIdentityArtifactOptions()),
            faultyClock,
            loggerFactory.CreateLogger<DaprOperatorIdentityArtifactReader>());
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

        // 2. CommittedTenantAdmissionReader + TrustedInternalAdmission fail closed.
        IAuthoritativeEventStreamReader streamReader = Substitute.For<IAuthoritativeEventStreamReader>();
        streamReader.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(
                StreamAt(validNow, RegistrationFor(TenantA, [WorkerA], validNow.AddMinutes(-5)), StatusFor(TenantA, TenantStatus.Active, validNow.AddMinutes(-4))),
                null));

        var tenantReader = new CommittedTenantAdmissionReader(() => streamReader, faultyClock);
        (await tenantReader.ReadAsync(TenantA, ct)).ShouldBeNull();

        var gate = new TrustedInternalAdmission(lookup, tenantReader, faultyClock, loggerFactory.CreateLogger<TrustedInternalAdmission>());
        (await gate.AuthorizeAsync(WorkerA, TenantA, null, null, ct)).ShouldBeNull();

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

        // (b) Hosted production pipeline check 1 (delegated bearer fallback):
        //     Advance clock past FreshUntilUtc right when UseAuthorization() runs -> real production
        //     Memories.TrustedInternal.CaseList policy + TenantAuthorizationMiddleware MUST deny with 403
        //     instead of falling back to the valid delegated bearer token!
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
            services.AddSingleton(expiryHandler);
        });

        using HttpClient authzClient = CreateTrustedInvocationClient(authzHost, WorkerA, WorkerA);
        authzClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ServerTestBearerToken.Create("delegated-user", [TenantA]));
        (await authzClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        expireInAuthz = true;
        authzRedis.ClearReceivedCalls();
        using (HttpResponseMessage expiredInAuthz = await authzClient.GetAsync(MemoriesRoutes.CasesPath(TenantA), ct))
        {
            expiredInAuthz.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await expiredInAuthz.Content.ReadAsStringAsync(ct)).ShouldNotContain(CaseAlphaName);
        }

        authzRedis.ReceivedCalls().ShouldBeEmpty();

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

        // t=50s: cache hit succeeds and records last observed wall clock at t0+50s.
        wallNow = t0.AddSeconds(50);
        monotonicTicks += 50 * ticksPerSecond;
        (await lookup.ResolveWorkloadAsync(WorkerA, ct)).Succeeded.ShouldBeTrue();
        fetches.ShouldBe(1);

        // NTP steps wall clock backward 30s at t=55s; by real time t=75s (70s after rev2 publish!),
        // wall clock reads only t0+45s (< FreshUntilUtc t0+60s AND > LoadedAtUtc t0!),
        // yet monotonic elapsed is 75s >= 60s and wall clock regressed below last observed t0+50s!
        wallNow = t0.AddSeconds(45);
        monotonicTicks += 25 * ticksPerSecond; // total 75s real elapsed
        OperatorArtifactLookupResult<WorkloadIdentityResolution> afterStep = await lookup.ResolveWorkloadAsync(WorkerA, ct);
        afterStep.Succeeded.ShouldBeFalse();
        afterStep.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        fetches.ShouldBe(2);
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
