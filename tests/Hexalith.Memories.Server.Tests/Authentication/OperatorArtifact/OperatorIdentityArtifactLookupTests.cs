// <copyright file="OperatorIdentityArtifactLookupTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;

using System.Security.Claims;

using Dapr.Client;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

/// <summary>
/// Unit, freshness-bound, and negative security tests for <see cref="DaprOperatorIdentityArtifactReader"/>
/// and <see cref="OperatorIdentityArtifactLookupService"/>.
/// </summary>
public sealed class OperatorIdentityArtifactLookupTests
{
    private static readonly DateTimeOffset BaselineUtc = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Lookup_ConformingWorkloadHumanAndPubSubRoute_ReturnsAuthoritativeMappings()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact artifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 7,
            publishedAtUtc: BaselineUtc.AddMinutes(-2),
            expiresAtUtc: BaselineUtc.AddHours(2));
        DaprClient daprClient = CreateDaprClientReturning(artifact);
        using DaprOperatorIdentityArtifactReader reader = CreateReader(daprClient, timeProvider);
        OperatorIdentityArtifactLookupService lookup = CreateLookup(reader);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> workload =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        workload.Succeeded.ShouldBeTrue();
        workload.Value.ShouldNotBeNull();
        workload.Value.CanonicalPrincipal.ShouldBe("system:memories-lifecycle");
        workload.Value.OperatorScoped.ShouldBeTrue();
        workload.Value.ArtifactRevision.ShouldBe(7);
        workload.Value.PublishedAtUtc.ShouldBe(artifact.PublishedAtUtc);
        workload.Value.RevocationMaxAgeSeconds.ShouldBe(60);
        workload.Value.LoadedAtUtc.ShouldBe(BaselineUtc);
        workload.Value.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));

        OperatorArtifactLookupResult<WorkloadIdentityResolution> authorizedOp =
            await lookup.AuthorizeWorkloadLifecycleOperationAsync(
                "memories-lifecycle-worker",
                OperatorLifecycleOperation.TenantProvisioning);
        authorizedOp.Succeeded.ShouldBeTrue();

        OperatorArtifactLookupResult<WorkloadIdentityResolution> deniedOp =
            await lookup.AuthorizeWorkloadLifecycleOperationAsync(
                "memories-lifecycle-worker",
                OperatorLifecycleOperation.TenantErasure);
        deniedOp.Succeeded.ShouldBeFalse();
        deniedOp.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> undefinedWorkloadOp =
            await lookup.AuthorizeWorkloadLifecycleOperationAsync(
                "memories-lifecycle-worker",
                (OperatorLifecycleOperation)999);
        undefinedWorkloadOp.Succeeded.ShouldBeFalse();
        undefinedWorkloadOp.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> defaultWorkloadOp =
            await lookup.AuthorizeWorkloadLifecycleOperationAsync(
                "memories-lifecycle-worker",
                default);
        defaultWorkloadOp.Succeeded.ShouldBeFalse();
        defaultWorkloadOp.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> nonOperatorWorkloadOp =
            await lookup.AuthorizeWorkloadLifecycleOperationAsync(
                "memories-gateway",
                OperatorLifecycleOperation.TenantProvisioning);
        nonOperatorWorkloadOp.Succeeded.ShouldBeFalse();
        nonOperatorWorkloadOp.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed);

        ClaimsPrincipal humanBySub = CreateAuthenticatedPrincipal("https://idp.hexalith.example", "ops-alice");
        OperatorArtifactLookupResult<HumanOperatorResolution> humanResult =
            await lookup.AuthorizeHumanLifecycleOperationAsync(humanBySub, OperatorLifecycleOperation.TenantDeactivation);
        humanResult.Succeeded.ShouldBeTrue();
        humanResult.Value.ShouldNotBeNull();
        humanResult.Value.CanonicalPrincipal.ShouldBe("system:operator-alice");
        humanResult.Value.OperatorScoped.ShouldBeTrue();
        humanResult.Value.ArtifactRevision.ShouldBe(7);
        humanResult.Value.RevocationMaxAgeSeconds.ShouldBe(60);
        humanResult.Value.LoadedAtUtc.ShouldBe(BaselineUtc);
        humanResult.Value.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));

        // F16 / C2-F8: Allowlisted human operator denied an ungranted or undefined lifecycle operation.
        OperatorArtifactLookupResult<HumanOperatorResolution> deniedHumanOp =
            await lookup.AuthorizeHumanLifecycleOperationAsync(humanBySub, OperatorLifecycleOperation.TenantErasure);
        deniedHumanOp.Succeeded.ShouldBeFalse();
        deniedHumanOp.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed);

        OperatorArtifactLookupResult<HumanOperatorResolution> undefinedHumanOp =
            await lookup.AuthorizeHumanLifecycleOperationAsync(humanBySub, (OperatorLifecycleOperation)999);
        undefinedHumanOp.Succeeded.ShouldBeFalse();
        undefinedHumanOp.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed);

        OperatorArtifactLookupResult<HumanOperatorResolution> defaultHumanOp =
            await lookup.AuthorizeHumanLifecycleOperationAsync(humanBySub, default);
        defaultHumanOp.Succeeded.ShouldBeFalse();
        defaultHumanOp.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed);

        ClaimsPrincipal humanByNameId = new(new ClaimsIdentity(
            [
                new Claim("iss", "https://idp.hexalith.example"),
                new Claim(ClaimTypes.NameIdentifier, "ops-alice"),
            ],
            "Bearer"));
        (await lookup.ResolveHumanOperatorAsync(humanByNameId)).Succeeded.ShouldBeTrue();

        OperatorArtifactLookupResult<PubSubCandidateRouteResolution> route =
            await lookup.ResolvePubSubCandidateRouteAsync("pubsub-events", "memories.events.acme", "eventstore-app");
        route.Succeeded.ShouldBeTrue();
        route.Value.ShouldNotBeNull();
        route.Value.CandidateTenantId.ShouldBe("tenant-acme");
        route.Value.ArtifactRevision.ShouldBe(7);
        route.Value.RevocationMaxAgeSeconds.ShouldBe(60);
        route.Value.LoadedAtUtc.ShouldBe(BaselineUtc);
        route.Value.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));
    }

    [Fact]
    public async Task Lookup_EnforcesExactOrdinalMatchingAndRejectsUnknownOrWildcardInputs()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact artifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            humanOperators:
            [
                new OperatorHumanPrincipalEntry("https://idp.hexalith.example", "ops-alice", "system:operator-alice", true, [OperatorLifecycleOperation.TenantProvisioning]),
                new OperatorHumanPrincipalEntry("https://idp-secondary.hexalith.example", "ops-alice", "system:operator-alice-secondary", true, [OperatorLifecycleOperation.TenantVerification]),
            ],
            channelRoutes:
            [
                new PubSubChannelRouteEntry("pubsub-events", "memories.events.acme", "eventstore-app", "tenant-acme"),
                new PubSubChannelRouteEntry("pubsub-events-secondary", "memories.events.acme", "eventstore-app", "tenant-secondary"),
            ]);
        DaprClient daprClient = CreateDaprClientReturning(artifact);
        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));
        using DaprOperatorIdentityArtifactReader reader = CreateReader(daprClient, timeProvider);
        var lookup = new OperatorIdentityArtifactLookupService(
            reader,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            loggerFactory.CreateLogger<OperatorIdentityArtifactLookupService>());

        (await lookup.ResolveWorkloadAsync("Memories-Lifecycle-Worker"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        (await lookup.ResolveWorkloadAsync("unlisted-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        (await lookup.ResolveWorkloadAsync("   "))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        (await lookup.ResolveWorkloadAsync(null!))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        (await lookup.ResolveWorkloadAsync("memories-*"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);

        // F15 / C2-F7: Same subject at distinct issuers resolves to distinct actors; wrong or wrong-case issuer fails closed.
        OperatorArtifactLookupResult<HumanOperatorResolution> issuerA = await lookup.ResolveHumanOperatorAsync(
            CreateAuthenticatedPrincipal("https://idp.hexalith.example", "ops-alice"));
        OperatorArtifactLookupResult<HumanOperatorResolution> issuerB = await lookup.ResolveHumanOperatorAsync(
            CreateAuthenticatedPrincipal("https://idp-secondary.hexalith.example", "ops-alice"));
        issuerA.Succeeded.ShouldBeTrue();
        issuerB.Succeeded.ShouldBeTrue();
        issuerA.Value!.CanonicalPrincipal.ShouldBe("system:operator-alice");
        issuerB.Value!.CanonicalPrincipal.ShouldBe("system:operator-alice-secondary");

        ClaimsPrincipal wrongIssuerHuman = CreateAuthenticatedPrincipal("https://untrusted.idp.example", "ops-alice");
        (await lookup.ResolveHumanOperatorAsync(wrongIssuerHuman))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        ClaimsPrincipal wrongCaseIssuerHuman = CreateAuthenticatedPrincipal("https://IDP.HEXALITH.EXAMPLE", "ops-alice");
        (await lookup.ResolveHumanOperatorAsync(wrongCaseIssuerHuman))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        ClaimsPrincipal wrongCaseHuman = CreateAuthenticatedPrincipal("https://idp.hexalith.example", "Ops-Alice");
        (await lookup.ResolveHumanOperatorAsync(wrongCaseHuman))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);
        ClaimsPrincipal wildcardIssuerHuman = CreateAuthenticatedPrincipal("https://idp.*", "ops-alice");
        (await lookup.ResolveHumanOperatorAsync(wildcardIssuerHuman))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);
        ClaimsPrincipal wildcardSubjectHuman = CreateAuthenticatedPrincipal("https://idp.hexalith.example", "ops-*");
        (await lookup.ResolveHumanOperatorAsync(wildcardSubjectHuman))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);
        ClaimsPrincipal bidiSubjectHuman = CreateAuthenticatedPrincipal("https://idp.hexalith.example", "ops-\u202Ealice");
        (await lookup.ResolveHumanOperatorAsync(bidiSubjectHuman))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        // F17 / C2-F9: SubscribingComponent discrimination, distinct-component coexistence, wildcards, and blank inputs.
        (await lookup.ResolvePubSubCandidateRouteAsync("pubsub-events", "memories.events.acme", "eventstore-app"))
            .Value!.CandidateTenantId.ShouldBe("tenant-acme");
        (await lookup.ResolvePubSubCandidateRouteAsync("pubsub-events-secondary", "memories.events.acme", "eventstore-app"))
            .Value!.CandidateTenantId.ShouldBe("tenant-secondary");
        (await lookup.ResolvePubSubCandidateRouteAsync("PubSub-Events", "memories.events.acme", "eventstore-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownChannelRoute);
        (await lookup.ResolvePubSubCandidateRouteAsync("other-pubsub", "memories.events.acme", "eventstore-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownChannelRoute);
        (await lookup.ResolvePubSubCandidateRouteAsync("pubsub-events", "Memories.Events.Acme", "eventstore-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownChannelRoute);
        (await lookup.ResolvePubSubCandidateRouteAsync("pubsub-events", "memories.events.acme", "other-publisher"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownChannelRoute);
        (await lookup.ResolvePubSubCandidateRouteAsync(" ", "memories.events.acme", "eventstore-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownChannelRoute);
        (await lookup.ResolvePubSubCandidateRouteAsync("*", "memories.events.acme", "eventstore-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);
        (await lookup.ResolvePubSubCandidateRouteAsync("pubsub-events", "*", "eventstore-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);
        (await lookup.ResolvePubSubCandidateRouteAsync("pubsub-events", "memories.events.acme", "eventstore-*"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);

        // F27: Structured warning logs emitted on lookup denials without exposing raw caller strings.
        List<AuditLogCapture> denialLogs = logProvider.Captures.Where(c => c.EventId == 34805).ToList();
        denialLogs.ShouldNotBeEmpty();
        foreach (AuditLogCapture denial in denialLogs)
        {
            denial.Level.ShouldBe(LogLevel.Warning);
            denial.Exception.ShouldBeNull();
            denial.Message.ShouldNotContain("unlisted-app");
            denial.Message.ShouldNotContain("untrusted.idp.example");
        }
    }

    [Fact]
    public async Task Reader_CachesWithin60SecondsAndReloadsAtExact60SecondBoundary()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-1),
            expiresAtUtc: BaselineUtc.AddHours(1));
        OperatorIdentityArtifact rev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            workloads:
            [
                new OperatorWorkloadEntry("memories-gateway", "system:memories-gateway", false, []),
            ]);

        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
                }),
                Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev2),
                }));

        using DaprOperatorIdentityArtifactReader reader = CreateReader(daprClient, timeProvider);
        OperatorIdentityArtifactLookupService lookup = CreateLookup(reader);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> initial =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        initial.Succeeded.ShouldBeTrue();
        initial.Value!.ArtifactRevision.ShouldBe(1);

        timeProvider.Advance(TimeSpan.FromSeconds(59));
        OperatorArtifactLookupResult<WorkloadIdentityResolution> stillCached =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        stillCached.Succeeded.ShouldBeTrue();
        stillCached.Value!.ArtifactRevision.ShouldBe(1);

        await daprClient.Received(1).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());

        // Exactly 60 seconds elapsed: revocation window expired, reload mandatory.
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        OperatorArtifactLookupResult<WorkloadIdentityResolution> revoked =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        revoked.Succeeded.ShouldBeFalse();
        revoked.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> remaining =
            await lookup.ResolveWorkloadAsync("memories-gateway");
        remaining.Succeeded.ShouldBeTrue();
        remaining.Value!.ArtifactRevision.ShouldBe(2);

        await daprClient.Received(2).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reader_FailsClosedAndEvictsCacheWhenReloadFailsPast60SecondsWithoutLeakingSecrets()
    {
        const string secretSentinel = "OPENBAO_RAW_TOKEN_SECRET_99911";
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-1),
            expiresAtUtc: BaselineUtc.AddHours(1));

        DaprClient daprClient = Substitute.For<DaprClient>();
        int callCount = 0;
        daprClient
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    return Task.FromResult(new Dictionary<string, string>
                    {
                        [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
                    });
                }

                return Task.FromException<Dictionary<string, string>>(
                    new InvalidOperationException($"Vault read failed using token {secretSentinel}"));
            });

        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));
        using var reader = new DaprOperatorIdentityArtifactReader(
            daprClient,
            Options.Create(new OperatorIdentityArtifactOptions()),
            timeProvider,
            loggerFactory.CreateLogger<DaprOperatorIdentityArtifactReader>());
        OperatorIdentityArtifactLookupService lookup = CreateLookup(reader);

        (await lookup.ResolveWorkloadAsync("memories-lifecycle-worker")).Succeeded.ShouldBeTrue();

        timeProvider.Advance(TimeSpan.FromSeconds(60));
        OperatorArtifactLookupResult<WorkloadIdentityResolution> staleFailure =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        staleFailure.Succeeded.ShouldBeFalse();
        staleFailure.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);
        staleFailure.SanitizedMessage.ShouldNotBeNull();
        staleFailure.SanitizedMessage.ShouldNotContain(secretSentinel);

        // Subsequent call must remain failed closed (cache evicted; never falls back to rev1).
        OperatorArtifactLookupResult<WorkloadIdentityResolution> afterEviction =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        afterEviction.Succeeded.ShouldBeFalse();
        afterEviction.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactUnavailable);
        afterEviction.SanitizedMessage.ShouldNotBeNull();
        afterEviction.SanitizedMessage.ShouldNotContain(secretSentinel);

        logProvider.Captures.ShouldNotBeEmpty();
        foreach (AuditLogCapture entry in logProvider.Captures)
        {
            entry.Message.ShouldNotContain(secretSentinel);
            entry.Exception.ShouldBeNull();
        }
    }

    [Fact]
    public async Task Reader_FailsClosedWhenArtifactExpiresBefore60SecondsOrClockRegresses()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact shortLived = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddSeconds(30));

        DaprClient daprClient = CreateDaprClientReturning(shortLived);
        using DaprOperatorIdentityArtifactReader reader = CreateReader(daprClient, timeProvider);
        OperatorIdentityArtifactLookupService lookup = CreateLookup(reader);

        (await lookup.ResolveWorkloadAsync("memories-lifecycle-worker")).Succeeded.ShouldBeTrue();

        timeProvider.Advance(TimeSpan.FromSeconds(30));
        OperatorArtifactLookupResult<WorkloadIdentityResolution> expired =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        expired.Succeeded.ShouldBeFalse();
        expired.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactExpired);

        // (a) Clock regression before publishedAtUtc fails closed via ArtifactNotYetValid.
        DateTimeOffset regressedNow = BaselineUtc.AddSeconds(10);
        TimeProvider regressedBeforePublishTime = CreateMutableTimeProvider(() => regressedNow);
        using DaprOperatorIdentityArtifactReader regressedReader = CreateReader(daprClient, regressedBeforePublishTime);
        (await regressedReader.GetCurrentAsync()).Succeeded.ShouldBeTrue();

        regressedNow = BaselineUtc.AddSeconds(-5);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> notYetValid =
            await regressedReader.GetCurrentAsync();
        notYetValid.Succeeded.ShouldBeFalse();
        notYetValid.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactNotYetValid);

        // (b) F20: Cached clock regression (_cachedLoadedAtUtc > nowUtc while nowUtc >= PublishedAtUtc) bypasses cache and reloads.
        DateTimeOffset cachedRegressionNow = BaselineUtc.AddSeconds(20);
        TimeProvider cachedRegressionTime = CreateMutableTimeProvider(() => cachedRegressionNow);
        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1));
        OperatorIdentityArtifact rev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1));
        DaprClient cacheBypassDapr = Substitute.For<DaprClient>();
        cacheBypassDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1) }),
                Task.FromResult(new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev2) }));

        using DaprOperatorIdentityArtifactReader cacheBypassReader = CreateReader(cacheBypassDapr, cachedRegressionTime);
        (await cacheBypassReader.GetCurrentAsync()).Value!.Revision.ShouldBe(1);

        // Regress clock into [PublishedAtUtc, _cachedLoadedAtUtc): must bypass cache and reload rev2.
        cachedRegressionNow = BaselineUtc.AddSeconds(10);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> reloadedAfterRegression =
            await cacheBypassReader.GetCurrentAsync();
        reloadedAfterRegression.Succeeded.ShouldBeTrue();
        reloadedAfterRegression.Value!.Revision.ShouldBe(2);
        reloadedAfterRegression.Value.LoadedAtUtc.ShouldBe(BaselineUtc.AddSeconds(10));
        await cacheBypassDapr.Received(2).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());

        // (c) F20: Isolated mid-fetch clock regression (fetchCompletedUtc < fetchStartedUtc while >= PublishedAtUtc) fails closed.
        DateTimeOffset midFetchNow = BaselineUtc.AddSeconds(20);
        TimeProvider midFetchTime = CreateMutableTimeProvider(() => midFetchNow);
        DaprClient midFetchDapr = Substitute.For<DaprClient>();
        midFetchDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                midFetchNow = BaselineUtc.AddSeconds(15);
                return Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
                });
            });
        using DaprOperatorIdentityArtifactReader midFetchReader = CreateReader(midFetchDapr, midFetchTime);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> midFetchResult = await midFetchReader.GetCurrentAsync();
        midFetchResult.Succeeded.ShouldBeFalse();
        midFetchResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactNotYetValid);
    }

    [Fact]
    public async Task Reader_DelayedFetchExpires60SecondsAfterFetchStartAndSlowFetchFailsClosedWithoutCaching()
    {
        // (a) A fetch starting at t=0 and finishing at t=25s must expire at t=60s (60s after fetch start),
        // not t=85s (60s after fetch completion).
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-1),
            expiresAtUtc: BaselineUtc.AddHours(1));
        OperatorIdentityArtifact rev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1));

        DaprClient delayedDapr = Substitute.For<DaprClient>();
        int delayedCall = 0;
        delayedDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                delayedCall++;
                if (delayedCall == 1)
                {
                    timeProvider.Advance(TimeSpan.FromSeconds(25));
                    return Task.FromResult(new Dictionary<string, string>
                    {
                        [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
                    });
                }

                return Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev2),
                });
            });

        using DaprOperatorIdentityArtifactReader delayedReader = CreateReader(delayedDapr, timeProvider);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> initial = await delayedReader.GetCurrentAsync();
        initial.Succeeded.ShouldBeTrue();
        initial.Value!.Revision.ShouldBe(1);
        initial.Value.LoadedAtUtc.ShouldBe(BaselineUtc);
        initial.Value.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));

        // At t=59s (34s after completion, 59s after fetch start), cache is still valid.
        timeProvider.Advance(TimeSpan.FromSeconds(34));
        (await delayedReader.GetCurrentAsync()).Value!.Revision.ShouldBe(1);
        await delayedDapr.Received(1).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());

        // At t=60s (35s after completion, 60s after fetch start), cache MUST expire and reload revision 2.
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> reloaded = await delayedReader.GetCurrentAsync();
        reloaded.Succeeded.ShouldBeTrue();
        reloaded.Value!.Revision.ShouldBe(2);
        await delayedDapr.Received(2).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());

        // (b) A fetch lasting >= 60s must fail closed with ArtifactStale and never cache the snapshot.
        var slowTimeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient slowDapr = Substitute.For<DaprClient>();
        int slowCall = 0;
        slowDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                slowCall++;
                if (slowCall == 1)
                {
                    slowTimeProvider.Advance(TimeSpan.FromSeconds(60));
                }

                return Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
                });
            });

        using DaprOperatorIdentityArtifactReader slowReader = CreateReader(slowDapr, slowTimeProvider);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> slowResult = await slowReader.GetCurrentAsync();
        slowResult.Succeeded.ShouldBeFalse();
        slowResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);

        // Next call must invoke Dapr again because the slow fetch was not cached.
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> recovered = await slowReader.GetCurrentAsync();
        recovered.Succeeded.ShouldBeTrue();
        await slowDapr.Received(2).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("memories:tenant", "tenant-acme")]
    [InlineData("http://schemas.microsoft.com/identity/claims/tenantid", "tenant-acme")]
    [InlineData("tenant_id", "tenant-acme")]
    [InlineData("TENANT_ID", "tenant-acme")]
    [InlineData("tenants", "[\"tenant-acme\"]")]
    [InlineData("tid", "tenant-acme")]
    [InlineData("tenant", "tenant-acme")]
    [InlineData("custom_tenant_claim", "tenant-acme")]
    public async Task ResolveHumanOperator_RejectsAnyTenantClaimEvenForAllowlistedHumanOperator(
        string tenantClaimType,
        string tenantClaimValue)
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientReturning(OperatorIdentityArtifactValidationTests.CreateValidArtifact());
        using DaprOperatorIdentityArtifactReader reader = CreateReader(daprClient, timeProvider);
        OperatorIdentityArtifactLookupService lookup = CreateLookup(reader, configuredTenantClaimName: "custom_tenant_claim");

        ClaimsPrincipal tenantScopedPrincipal = CreateAuthenticatedPrincipal(
            "https://idp.hexalith.example",
            "ops-alice",
            extraClaims: [new Claim(tenantClaimType, tenantClaimValue)]);

        OperatorArtifactLookupResult<HumanOperatorResolution> result =
            await lookup.ResolveHumanOperatorAsync(tenantScopedPrincipal);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.TenantClaimForbiddenForOperator);
    }

    [Fact]
    public async Task Lookup_RejectsUnauthenticatedPrincipalAndIgnoresInjectedPrivilegeClaimsAndOrdinaryConfig()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientReturning(OperatorIdentityArtifactValidationTests.CreateValidArtifact());

        IConfiguration spoofedConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:OperatorArtifact:SecretStoreName"] = OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                ["Authentication:OperatorArtifact:ArtifactSecretKey"] = OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                ["Authentication:OperatorArtifact:WriterIdentitySecretKey"] = OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey,
                ["Authentication:OperatorArtifact:Workloads:0:AppId"] = "rogue-app",
                ["Authentication:OperatorArtifact:Workloads:0:CanonicalPrincipal"] = "system:rogue",
                ["Authentication:OperatorArtifact:Workloads:0:OperatorScoped"] = "true",
                ["Authentication:OperatorArtifact:RevocationMaxAgeSeconds"] = "86400",
            })
            .Build();

        var boundOptions = new OperatorIdentityArtifactOptions();
        spoofedConfig.GetSection(OperatorIdentityArtifactOptions.SectionName).Bind(boundOptions);

        using var reader = new DaprOperatorIdentityArtifactReader(
            daprClient,
            Options.Create(boundOptions),
            timeProvider,
            NullLogger<DaprOperatorIdentityArtifactReader>.Instance);
        OperatorIdentityArtifactLookupService lookup = CreateLookup(reader);

        (await lookup.ResolveWorkloadAsync("rogue-app"))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);

        // C2-F13: Ordinary-config RevocationMaxAgeSeconds=86400 cannot weaken the 60-second bound.
        OperatorArtifactLookupResult<WorkloadIdentityResolution> boundCheck =
            await lookup.ResolveWorkloadAsync("memories-lifecycle-worker");
        boundCheck.Succeeded.ShouldBeTrue();
        boundCheck.Value!.RevocationMaxAgeSeconds.ShouldBe(60);
        boundCheck.Value.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));
        timeProvider.Advance(TimeSpan.FromSeconds(60));
        (await lookup.ResolveWorkloadAsync("memories-lifecycle-worker")).Succeeded.ShouldBeTrue();
        await daprClient.Received(2).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());

        var unauthenticated = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("iss", "https://idp.hexalith.example"),
                new Claim("sub", "ops-alice"),
            ]));
        (await lookup.ResolveHumanOperatorAsync(unauthenticated))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        ClaimsPrincipal privilegeInjectedPrincipal = CreateAuthenticatedPrincipal(
            "https://idp.hexalith.example",
            "ordinary-user",
            extraClaims:
            [
                new Claim("operator_scoped", "true"),
                new Claim("role", "operator"),
                new Claim("canonical_principal", "system:root"),
                new Claim("lifecycle_operations", "TenantErasure"),
            ]);
        OperatorArtifactLookupResult<HumanOperatorResolution> injectedResult =
            await lookup.AuthorizeHumanLifecycleOperationAsync(
                privilegeInjectedPrincipal,
                OperatorLifecycleOperation.TenantErasure);
        injectedResult.Succeeded.ShouldBeFalse();
        injectedResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);

        ClaimsPrincipal conflictingSubjectPrincipal = new(new ClaimsIdentity(
            [
                new Claim("iss", "https://idp.hexalith.example"),
                new Claim("sub", "ops-alice"),
                new Claim(ClaimTypes.NameIdentifier, "ops-other"),
            ],
            "Bearer"));
        (await lookup.ResolveHumanOperatorAsync(conflictingSubjectPrincipal))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        ClaimsPrincipal conflictingIssuerPrincipal = new(new ClaimsIdentity(
            [
                new Claim("iss", "https://idp.hexalith.example"),
                new Claim("iss", "https://other.idp.example"),
                new Claim("sub", "ops-alice"),
            ],
            "Bearer"));
        (await lookup.ResolveHumanOperatorAsync(conflictingIssuerPrincipal))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);
    }

    [Fact]
    public async Task ResolveHumanOperator_RejectsUnauthenticatedSecondaryIdentitySplicedIdentitiesAndNonOrdinalClaimTypes()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientReturning(OperatorIdentityArtifactValidationTests.CreateValidArtifact());
        using DaprOperatorIdentityArtifactReader reader = CreateReader(daprClient, timeProvider);
        OperatorIdentityArtifactLookupService lookup = CreateLookup(reader);

        // 1. Unauthenticated secondary identity supplying subject (or issuer) must fail closed.
        var unauthSecondarySub = new ClaimsPrincipal(
        [
            new ClaimsIdentity([new Claim("iss", "https://idp.hexalith.example")], "Bearer"),
            new ClaimsIdentity([new Claim("sub", "ops-alice")]),
        ]);
        (await lookup.ResolveHumanOperatorAsync(unauthSecondarySub))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        var unauthSecondaryIss = new ClaimsPrincipal(
        [
            new ClaimsIdentity([new Claim("sub", "ops-alice")], "Bearer"),
            new ClaimsIdentity([new Claim("iss", "https://idp.hexalith.example")]),
        ]);
        (await lookup.ResolveHumanOperatorAsync(unauthSecondaryIss))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        // 2. Two authenticated identities splicing issuer from one and subject from the other must fail closed.
        var splicedAuthenticatedIdentities = new ClaimsPrincipal(
        [
            new ClaimsIdentity([new Claim("iss", "https://idp.hexalith.example")], "Bearer"),
            new ClaimsIdentity([new Claim("sub", "ops-alice")], "Mtls"),
        ]);
        (await lookup.ResolveHumanOperatorAsync(splicedAuthenticatedIdentities))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        // 3. Conflicting subject across two authenticated identities must fail closed.
        var conflictingAcrossAuthenticated = new ClaimsPrincipal(
        [
            new ClaimsIdentity(
                [
                    new Claim("iss", "https://idp.hexalith.example"),
                    new Claim("sub", "ops-alice"),
                ],
                "Bearer"),
            new ClaimsIdentity([new Claim("sub", "ops-other")], "Mtls"),
        ]);
        (await lookup.ResolveHumanOperatorAsync(conflictingAcrossAuthenticated))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        // 4. Non-OIDC uppercase ISS / SUB claim types must not be accepted as OIDC iss / sub.
        var wrongCaseClaimTypes = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("ISS", "https://idp.hexalith.example"),
                new Claim("SUB", "ops-alice"),
            ],
            "Bearer"));
        (await lookup.ResolveHumanOperatorAsync(wrongCaseClaimTypes))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        // 5. ServerTenantClaimsTransformation compatibility: authenticated JWT identity + unauthenticated NameIdentifier copy succeeds,
        //    while an unauthenticated secondary tenant claim still forbids operator authority.
        var transformedOperator = new ClaimsPrincipal(
        [
            new ClaimsIdentity(
                [
                    new Claim("iss", "https://idp.hexalith.example"),
                    new Claim("sub", "ops-alice"),
                ],
                "Bearer"),
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ops-alice")]),
        ]);
        (await lookup.ResolveHumanOperatorAsync(transformedOperator)).Succeeded.ShouldBeTrue();

        transformedOperator.AddIdentity(new ClaimsIdentity([new Claim(ServerTenantClaimsTransformation.TenantClaimType, "tenant-a")]));
        (await lookup.ResolveHumanOperatorAsync(transformedOperator))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.TenantClaimForbiddenForOperator);
    }

    [Fact]
    public async Task Reader_HandlesConcurrencyInFlightInvalidationTimeoutDisposeMissingPayloadsAndCancellation()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-1),
            expiresAtUtc: BaselineUtc.AddHours(1));
        OperatorIdentityArtifact rev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1));

        // 1. Concurrent cold loads coalesce to a single Dapr GetSecretAsync call.
        var coalesceGate = new TaskCompletionSource<Dictionary<string, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        DaprClient coalesceDapr = Substitute.For<DaprClient>();
        coalesceDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => coalesceGate.Task);

        using DaprOperatorIdentityArtifactReader coalesceReader = CreateReader(coalesceDapr, timeProvider);
        Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> firstCall = coalesceReader.GetCurrentAsync();
        Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> secondCall = coalesceReader.GetCurrentAsync();
        coalesceGate.SetResult(new Dictionary<string, string>
        {
            [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
        });
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>[] coalesced = await Task.WhenAll(firstCall, secondCall);
        coalesced[0].Succeeded.ShouldBeTrue();
        coalesced[1].Succeeded.ShouldBeTrue();
        coalesced[0].Value!.Revision.ShouldBe(1);
        coalesced[1].Value!.Revision.ShouldBe(1);
        await coalesceDapr.Received(1).GetSecretAsync(
            OperatorIdentityArtifactOptions.DefaultSecretStoreName,
            OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());

        // 2. F1 / F18 / C2-F10: InvalidateCache() during an in-flight GetSecretAsync discards rev1 and reloads rev2.
        var inFlightGate = new TaskCompletionSource<Dictionary<string, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        int raceCalls = 0;
        DaprClient raceDapr = Substitute.For<DaprClient>();
        raceDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                raceCalls++;
                if (raceCalls == 1)
                {
                    return inFlightGate.Task;
                }

                return Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev2),
                });
            });

        using DaprOperatorIdentityArtifactReader raceReader = CreateReader(raceDapr, timeProvider);
        Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> racingCall = raceReader.GetCurrentAsync();
        raceReader.InvalidateCache();
        inFlightGate.SetResult(new Dictionary<string, string>
        {
            [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
        });
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> raceResult = await racingCall;
        raceResult.Succeeded.ShouldBeTrue();
        raceResult.Value!.Revision.ShouldBe(2);
        raceCalls.ShouldBe(2);

        // 3. F1: Hanging GetSecretAsync is canceled by the 60s TimeProvider fetch cap and fails closed as ArtifactStale.
        var capTimeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient hangingDapr = Substitute.For<DaprClient>();
        hangingDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                CancellationToken ct = callInfo.ArgAt<CancellationToken>(3);
                var tcs = new TaskCompletionSource<Dictionary<string, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
                ct.Register(() => tcs.TrySetCanceled(ct));
                return tcs.Task;
            });
        using DaprOperatorIdentityArtifactReader cappedReader = CreateReader(hangingDapr, capTimeProvider);
        Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> cappedTask = cappedReader.GetCurrentAsync();
        capTimeProvider.Advance(TimeSpan.FromSeconds(60));
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> cappedResult = await cappedTask;
        cappedResult.Succeeded.ShouldBeFalse();
        cappedResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);

        // 4. F1: Dispose() during in-flight GetSecretAsync does not throw ObjectDisposedException on lock release.
        var disposeGate = new TaskCompletionSource<Dictionary<string, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        DaprClient disposeDapr = Substitute.For<DaprClient>();
        disposeDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => disposeGate.Task);
        var disposingReader = CreateReader(disposeDapr, timeProvider);
        Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> inFlightDuringDispose = disposingReader.GetCurrentAsync();
        disposingReader.Dispose();
        disposeGate.SetResult(new Dictionary<string, string>
        {
            [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1),
        });
        await Should.ThrowAsync<ObjectDisposedException>(() => inFlightDuringDispose);
        await Should.ThrowAsync<ObjectDisposedException>(() => disposingReader.GetCurrentAsync());

        // 5. F3 / C2-F14: Caller cancellation propagates OperationCanceledException, while internal TaskCanceledException fails closed.
        using var callerCts = new CancellationTokenSource();
        callerCts.Cancel();
        DaprClient cancelDapr = Substitute.For<DaprClient>();
        cancelDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<Dictionary<string, string>>(new TaskCanceledException("internal timeout")));
        using DaprOperatorIdentityArtifactReader cancelReader = CreateReader(cancelDapr, timeProvider);
        await Should.ThrowAsync<OperationCanceledException>(() => cancelReader.GetCurrentAsync(callerCts.Token));
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> internalTimeoutResult = await cancelReader.GetCurrentAsync();
        internalTimeoutResult.Succeeded.ShouldBeFalse();
        internalTimeoutResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactUnavailable);

        // 6. F19 / C2-F12: Null dict, missing key, empty/whitespace payloads on cold load and post-60s reload, plus malformed post-60s reload.
        Dictionary<string, string>?[] emptyPayloads =
        [
            null,
            [],
            new Dictionary<string, string> { ["other-key"] = OperatorIdentityArtifactJson.Serialize(rev1) },
            new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = string.Empty },
            new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = "   " },
        ];
        foreach (Dictionary<string, string>? payload in emptyPayloads)
        {
            DaprClient coldEmptyDapr = Substitute.For<DaprClient>();
            coldEmptyDapr
                .GetSecretAsync(
                    OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                    OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                    Arg.Any<IReadOnlyDictionary<string, string>>(),
                    Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromResult(payload!));
            using DaprOperatorIdentityArtifactReader coldEmptyReader = CreateReader(coldEmptyDapr, timeProvider);
            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> coldResult = await coldEmptyReader.GetCurrentAsync();
            coldResult.Succeeded.ShouldBeFalse();
            coldResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactUnavailable);
        }

        var staleReloadTime = new FakeTimeProvider(BaselineUtc);
        int reloadStep = 0;
        DaprClient staleReloadDapr = Substitute.For<DaprClient>();
        staleReloadDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                reloadStep++;
                return reloadStep switch
                {
                    1 => Task.FromResult(new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1) }),
                    2 => Task.FromResult(new Dictionary<string, string>()),
                    3 => Task.FromResult(new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = OperatorIdentityArtifactJson.Serialize(rev1) }),
                    _ => Task.FromResult(new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = "{corrupt" }),
                };
            });
        using var reloadLogProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory reloadLoggerFactory = LoggerFactory.Create(b => b.AddProvider(reloadLogProvider));
        using var staleReloadReader = new DaprOperatorIdentityArtifactReader(
            staleReloadDapr,
            Options.Create(new OperatorIdentityArtifactOptions()),
            staleReloadTime,
            reloadLoggerFactory.CreateLogger<DaprOperatorIdentityArtifactReader>());

        (await staleReloadReader.GetCurrentAsync()).Succeeded.ShouldBeTrue();
        staleReloadTime.Advance(TimeSpan.FromSeconds(60));
        (await staleReloadReader.GetCurrentAsync()).DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactStale);

        // Warm again, then post-60s reload returns malformed JSON -> ArtifactMalformed + EventId 34802 + cache evicted.
        (await staleReloadReader.GetCurrentAsync()).Succeeded.ShouldBeTrue();
        staleReloadTime.Advance(TimeSpan.FromSeconds(60));
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> malformedReload = await staleReloadReader.GetCurrentAsync();
        malformedReload.Succeeded.ShouldBeFalse();
        malformedReload.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        reloadLogProvider.Captures.ShouldContain(c => c.EventId == 34802 && c.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task ServiceCollectionRegistration_ResolvesArtifactServicesWithReadOnlyDefaultStore()
    {
        using var factory = new EventStoreWebAppFactory();

        OperatorIdentityArtifactOptions options =
            factory.Services.GetRequiredService<IOptions<OperatorIdentityArtifactOptions>>().Value;
        options.SecretStoreName.ShouldBe(OperatorIdentityArtifactOptions.DefaultSecretStoreName);
        options.ArtifactSecretKey.ShouldBe(OperatorIdentityArtifactOptions.DefaultArtifactSecretKey);
        options.WriterIdentitySecretKey.ShouldBe(OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey);

        factory.Services.GetRequiredService<IOperatorIdentityArtifactReader>()
            .ShouldBeOfType<DaprOperatorIdentityArtifactReader>();
        factory.Services.GetRequiredService<IOperatorIdentityArtifactLookup>()
            .ShouldBeOfType<OperatorIdentityArtifactLookupService>();
        IOperatorArtifactPublicationStore store = factory.Services.GetRequiredService<IOperatorArtifactPublicationStore>();
        store.ShouldBeOfType<ReadOnlyOperatorArtifactPublicationStore>();
        store.IsReadOnly.ShouldBeTrue();
        factory.Services.GetRequiredService<IOperatorIdentityArtifactPublisher>()
            .ShouldBeOfType<OperatorIdentityArtifactPublisher>();

        // C2-F15: Directly exercise ReadOnlyOperatorArtifactPublicationStore methods.
        await Should.ThrowAsync<NotSupportedException>(() =>
            store.ReadCurrentAsync(options.SecretStoreName, options.ArtifactSecretKey));
        OperatorArtifactStoreWriteResult directWrite = await store.TryWriteAsync(
            options.SecretStoreName,
            options.ArtifactSecretKey,
            0,
            1,
            "{}",
            null);
        directWrite.Succeeded.ShouldBeFalse();
        directWrite.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.PublicationStoreReadOnly);

        // F12: Reader constructor rejects invalid options directly.
        Should.Throw<OptionsValidationException>(() => new DaprOperatorIdentityArtifactReader(
            Substitute.For<DaprClient>(),
            Options.Create(new OperatorIdentityArtifactOptions { SecretStoreName = "bad/store" }),
            TimeProvider.System,
            NullLogger<DaprOperatorIdentityArtifactReader>.Instance));

        // C2-F15: Host ValidateOnStart() rejects invalid Authentication:OperatorArtifact configuration.
        using var invalidFactory = new EventStoreWebAppFactory();
        invalidFactory.ConfigurationOverrides[$"{OperatorIdentityArtifactOptions.SectionName}:SecretStoreName"] = "bad/store";
        Should.Throw<OptionsValidationException>(() => _ = invalidFactory.Services);
    }

    private static DaprClient CreateDaprClientReturning(OperatorIdentityArtifact artifact)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        string json = OperatorIdentityArtifactJson.Serialize(artifact);
        daprClient
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new Dictionary<string, string>
            {
                [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = json,
            }));
        return daprClient;
    }

    private static DaprOperatorIdentityArtifactReader CreateReader(
        DaprClient daprClient,
        TimeProvider timeProvider)
        => new(
            daprClient,
            Options.Create(new OperatorIdentityArtifactOptions()),
            timeProvider,
            NullLogger<DaprOperatorIdentityArtifactReader>.Instance);

    private static OperatorIdentityArtifactLookupService CreateLookup(
        IOperatorIdentityArtifactReader reader,
        string configuredTenantClaimName = "tenant_id")
        => new(
            reader,
            Options.Create(new MemoriesServerAuthenticationOptions
            {
                TenantClaimName = configuredTenantClaimName,
            }),
            NullLogger<OperatorIdentityArtifactLookupService>.Instance);

    private static ClaimsPrincipal CreateAuthenticatedPrincipal(
        string issuer,
        string subject,
        IEnumerable<Claim>? extraClaims = null)
    {
        List<Claim> claims =
        [
            new Claim("iss", issuer),
            new Claim("sub", subject),
        ];
        if (extraClaims is not null)
        {
            claims.AddRange(extraClaims);
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
    }

    private static TimeProvider CreateMutableTimeProvider(Func<DateTimeOffset> getUtcNow)
    {
        long monotonicTicks = 1_000_000;
        TimeProvider provider = Substitute.For<TimeProvider>();
        provider.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        provider.GetUtcNow().Returns(_ => getUtcNow());
        provider.GetTimestamp().Returns(_ => Interlocked.Add(ref monotonicTicks, TimeSpan.TicksPerMillisecond));
        provider.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(_ => Substitute.For<ITimer>());
        return provider;
    }
}
