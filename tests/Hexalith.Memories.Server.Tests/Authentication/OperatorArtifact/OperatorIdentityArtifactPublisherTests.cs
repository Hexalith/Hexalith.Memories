// <copyright file="OperatorIdentityArtifactPublisherTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;

using System.Security.Claims;

using Dapr.Client;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

/// <summary>
/// Unit, observability, and negative single-writer authorization tests for
/// <see cref="OperatorIdentityArtifactPublisher"/>.
/// </summary>
public sealed class OperatorIdentityArtifactPublisherTests
{
    private static readonly DateTimeOffset BaselineUtc = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly OperatorPrincipalIdentity AuthorizedWriter = new("https://idp.hexalith.example", "platform-writer-1");

    [Fact]
    public async Task PublishAsync_AuthorizedSingleWriter_AdvancesRevisionInvalidatesCacheAndEmitsRedactedAuditLog()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-5),
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter,
            workloads:
            [
                new OperatorWorkloadEntry("worker-keep", "system:worker-keep", false, []),
                new OperatorWorkloadEntry("worker-modify", "system:worker-modify", true, [OperatorLifecycleOperation.TenantProvisioning]),
                new OperatorWorkloadEntry("worker-remove", "system:worker-remove", false, []),
            ],
            humanOperators:
            [
                new OperatorHumanPrincipalEntry("https://idp.hexalith.example", "ops-modify", "system:ops-modify", true, [OperatorLifecycleOperation.TenantVerification]),
                new OperatorHumanPrincipalEntry("https://idp.hexalith.example", "ops-remove", "system:ops-remove", true, [OperatorLifecycleOperation.LifecycleRepair]),
            ],
            channelRoutes:
            [
                new PubSubChannelRouteEntry("pubsub", "topic-modify", "eventstore", "tenant-old"),
                new PubSubChannelRouteEntry("pubsub", "topic-remove", "eventstore", "tenant-gone"),
            ]);

        OperatorIdentityArtifact rev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(2),
            publishedBy: AuthorizedWriter,
            review: new OperatorArtifactReviewRecord("CHG-3482", "security-lead-2", BaselineUtc, "Rotate worker and route mappings"),
            workloads:
            [
                new OperatorWorkloadEntry("worker-keep", "system:worker-keep", false, []),
                new OperatorWorkloadEntry(
                    "worker-modify",
                    "system:worker-modify",
                    true,
                    [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.GrantAmendment]),
                new OperatorWorkloadEntry("worker-added", "system:worker-added", false, []),
            ],
            humanOperators:
            [
                new OperatorHumanPrincipalEntry(
                    "https://idp.hexalith.example",
                    "ops-modify",
                    "system:ops-modify",
                    true,
                    [OperatorLifecycleOperation.TenantVerification, OperatorLifecycleOperation.RetentionAccounting]),
                new OperatorHumanPrincipalEntry("https://idp.hexalith.example", "ops-added", "system:ops-added", true, [OperatorLifecycleOperation.TenantProvisioning]),
            ],
            channelRoutes:
            [
                new PubSubChannelRouteEntry("pubsub", "topic-modify", "eventstore", "tenant-new"),
                new PubSubChannelRouteEntry("pubsub", "topic-added", "eventstore", "tenant-fresh"),
            ]);

        string storedArtifactJson = OperatorIdentityArtifactJson.Serialize(rev1);
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new Dictionary<string, string>
            {
                [OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey] =
                    OperatorIdentityArtifactJson.SerializeWriterConfig(new OperatorArtifactWriterConfig(AuthorizedWriter.Issuer, AuthorizedWriter.Subject)),
            }));
        daprClient
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new Dictionary<string, string>
            {
                [OperatorIdentityArtifactOptions.DefaultArtifactSecretKey] = storedArtifactJson,
            }));

        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        store.IsReadOnly.Returns(false);
        store.ReadCurrentAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(OperatorArtifactStoreReadResult.Found(1, storedArtifactJson, "etag-rev-1")));
        store.TryWriteAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                1,
                2,
                Arg.Any<string>(),
                "etag-rev-1",
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                storedArtifactJson = callInfo.ArgAt<string>(4);
                return Task.FromResult(OperatorArtifactStoreWriteResult.Success());
            });

        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));
        using var reader = new DaprOperatorIdentityArtifactReader(
            daprClient,
            Options.Create(new OperatorIdentityArtifactOptions()),
            timeProvider,
            loggerFactory.CreateLogger<DaprOperatorIdentityArtifactReader>());
        var lookup = new OperatorIdentityArtifactLookupService(
            reader,
            Options.Create(new MemoriesServerAuthenticationOptions()),
            NullLogger<OperatorIdentityArtifactLookupService>.Instance);
        var publisher = new OperatorIdentityArtifactPublisher(
            daprClient,
            store,
            reader,
            Options.Create(new OperatorIdentityArtifactOptions()),
            Options.Create(new MemoriesServerAuthenticationOptions()),
            timeProvider,
            loggerFactory.CreateLogger<OperatorIdentityArtifactPublisher>());

        // Warm reader cache on revision 1.
        OperatorArtifactLookupResult<WorkloadIdentityResolution> beforePublish = await lookup.ResolveWorkloadAsync("worker-remove");
        beforePublish.Succeeded.ShouldBeTrue();
        beforePublish.Value!.ArtifactRevision.ShouldBe(1);

        // Publish revision 2 as the single authorized writer.
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);
        OperatorArtifactPublishResult result = await publisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(1, rev2));

        result.Succeeded.ShouldBeTrue();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.None);
        result.PreviousRevision.ShouldBe(1);
        result.NewRevision.ShouldBe(2);
        result.PublishedBy.ShouldBe(AuthorizedWriter);
        result.Review.ShouldBe(rev2.Review);
        result.Changes.ShouldNotBeNull();
        result.Changes.AddedWorkloads.ShouldBe(["worker-added"]);
        result.Changes.RemovedWorkloads.ShouldBe(["worker-remove"]);
        result.Changes.ModifiedWorkloads.ShouldBe(["worker-modify"]);
        result.Changes.AddedHumanOperators.ShouldBe(["https://idp.hexalith.example|ops-added"]);
        result.Changes.RemovedHumanOperators.ShouldBe(["https://idp.hexalith.example|ops-remove"]);
        result.Changes.ModifiedHumanOperators.ShouldBe(["https://idp.hexalith.example|ops-modify"]);
        result.Changes.AddedChannelRoutes.ShouldBe(["pubsub/topic-added/eventstore"]);
        result.Changes.RemovedChannelRoutes.ShouldBe(["pubsub/topic-remove/eventstore"]);
        result.Changes.ModifiedChannelRoutes.ShouldBe(["pubsub/topic-modify/eventstore"]);

        // Reader cache was invalidated immediately without waiting 60s.
        OperatorArtifactLookupResult<WorkloadIdentityResolution> removedLookup = await lookup.ResolveWorkloadAsync("worker-remove");
        removedLookup.Succeeded.ShouldBeFalse();
        removedLookup.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnknownIdentity);

        OperatorArtifactLookupResult<WorkloadIdentityResolution> addedLookup = await lookup.ResolveWorkloadAsync("worker-added");
        addedLookup.Succeeded.ShouldBeTrue();
        addedLookup.Value!.ArtifactRevision.ShouldBe(2);

        // Verify structured redacted audit log metadata (F27 + C2-F17).
        AuditLogCapture auditLog = logProvider.Captures
            .Where(c => c.EventId == 34804)
            .ShouldHaveSingleItem();
        auditLog.Level.ShouldBe(LogLevel.Information);
        auditLog.Exception.ShouldBeNull();
        auditLog.Message.ShouldContain("previousRevision=1");
        auditLog.Message.ShouldContain("newRevision=2");
        auditLog.Message.ShouldContain($"publishedAtUtc={rev2.PublishedAtUtc:O}");
        auditLog.Message.ShouldContain($"expiresAtUtc={rev2.ExpiresAtUtc:O}");
        auditLog.Message.ShouldContain(AuthorizedWriter.Issuer);
        auditLog.Message.ShouldContain(AuthorizedWriter.Subject);
        auditLog.Message.ShouldContain("CHG-3482");
        auditLog.Message.ShouldContain("security-lead-2");
        auditLog.Message.ShouldContain($"approvedAtUtc={rev2.Review.ApprovedAtUtc:O}");
        auditLog.Message.ShouldContain("Rotate worker and route mappings");
        auditLog.Message.ShouldContain("worker-added");
        auditLog.Message.ShouldContain("worker-remove");
        auditLog.Message.ShouldContain("worker-modify");
        auditLog.Message.ShouldContain("https://idp.hexalith.example|ops-added");
        auditLog.Message.ShouldContain("https://idp.hexalith.example|ops-remove");
        auditLog.Message.ShouldContain("https://idp.hexalith.example|ops-modify");
        auditLog.Message.ShouldContain("pubsub/topic-added/eventstore");
        auditLog.Message.ShouldContain("pubsub/topic-remove/eventstore");
        auditLog.Message.ShouldContain("pubsub/topic-modify/eventstore");
        auditLog.Message.ShouldNotContain("schemaVersion");
        auditLog.Message.ShouldNotContain("revocationMaxAgeSeconds");
        auditLog.Message.ShouldNotContain("tenant-new");
        auditLog.Message.ShouldNotContain("tenant-old");
        auditLog.Message.ShouldNotContain("system:worker-added");
        auditLog.Message.ShouldNotContain("GrantAmendment");
    }

    [Fact]
    public async Task PublishAsync_RejectsUnauthenticatedAndUnprivilegedAndInjectedCallersWithZeroStoreCalls()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientWithWriter(AuthorizedWriter);
        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));
        var publisher = new OperatorIdentityArtifactPublisher(
            daprClient,
            store,
            reader,
            Options.Create(new OperatorIdentityArtifactOptions()),
            Options.Create(new MemoriesServerAuthenticationOptions()),
            timeProvider,
            loggerFactory.CreateLogger<OperatorIdentityArtifactPublisher>());
        OperatorIdentityArtifact candidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        var unauthenticated = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", AuthorizedWriter.Issuer), new Claim("sub", AuthorizedWriter.Subject)]));
        OperatorArtifactPublishResult unauthResult = await publisher.PublishAsync(
            unauthenticated,
            new OperatorArtifactPublishRequest(0, candidate));
        unauthResult.Succeeded.ShouldBeFalse();
        unauthResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal);

        // Authenticated non-writer principal (even with spoofed privilege claims and matching allowlisted human operator).
        ClaimsPrincipal nonWriterWithInjectedClaims = CreateAuthenticatedPrincipal(
            AuthorizedWriter.Issuer,
            "ops-alice",
            extraClaims:
            [
                new Claim("role", "operator-writer"),
                new Claim("operator_writer", "true"),
                new Claim("operator_scoped", "true"),
            ]);
        OperatorArtifactPublishResult forbiddenResult = await publisher.PublishAsync(
            nonWriterWithInjectedClaims,
            new OperatorArtifactPublishRequest(0, candidate));
        forbiddenResult.Succeeded.ShouldBeFalse();
        forbiddenResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.OperatorWriterForbidden);

        // F15 / C2-F7: Matching writer Subject under a different issuer or different issuer casing must be refused.
        ClaimsPrincipal wrongIssuerSameSubject = CreateAuthenticatedPrincipal("https://evil.idp.example", AuthorizedWriter.Subject);
        (await publisher.PublishAsync(wrongIssuerSameSubject, new OperatorArtifactPublishRequest(0, candidate)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.OperatorWriterForbidden);
        ClaimsPrincipal wrongCaseIssuerSameSubject = CreateAuthenticatedPrincipal("https://IDP.HEXALITH.EXAMPLE", AuthorizedWriter.Subject);
        (await publisher.PublishAsync(wrongCaseIssuerSameSubject, new OperatorArtifactPublishRequest(0, candidate)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.OperatorWriterForbidden);

        // C2-F16: Verify EventId 34803 PublishRefused warning logs and (unavailable) identity marker.
        List<AuditLogCapture> refusalLogs = logProvider.Captures.Where(c => c.EventId == 34803).ToList();
        refusalLogs.Count.ShouldBe(4);
        refusalLogs.ShouldAllBe(c => c.Level == LogLevel.Warning && c.Exception == null);
        refusalLogs[0].Message.ShouldContain("UnauthenticatedPrincipal");
        refusalLogs[0].Message.ShouldContain("callerIssuer=(unavailable)");
        refusalLogs[0].Message.ShouldContain("callerSubject=(unavailable)");
        refusalLogs[1].Message.ShouldContain("OperatorWriterForbidden");

        // Zero store calls for all refused attempts.
        store.ReceivedCalls().ShouldBeEmpty();
        reader.DidNotReceive().InvalidateCache();
    }

    [Theory]
    [InlineData("memories:tenant", "tenant-acme")]
    [InlineData("http://schemas.microsoft.com/identity/claims/tenantid", "tenant-acme")]
    [InlineData("tenant_id", "tenant-acme")]
    [InlineData("tenants", "[\"tenant-acme\"]")]
    [InlineData("tid", "tenant-acme")]
    [InlineData("tenant", "tenant-acme")]
    [InlineData("TENANT_ID", "tenant-acme")]
    [InlineData("custom_tenant_claim", "tenant-acme")]
    public async Task PublishAsync_RejectsTenantScopedPrincipalEvenMatchingWriterIdentityWithZeroStoreCalls(
        string tenantClaimType,
        string tenantClaimValue)
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientWithWriter(AuthorizedWriter);
        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifactPublisher publisher = CreatePublisher(
            daprClient,
            store,
            reader,
            timeProvider,
            configuredTenantClaimName: "custom_tenant_claim");
        OperatorIdentityArtifact candidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        ClaimsPrincipal tenantBearingWriter = CreateAuthenticatedPrincipal(
            AuthorizedWriter.Issuer,
            AuthorizedWriter.Subject,
            extraClaims: [new Claim(tenantClaimType, tenantClaimValue)]);

        OperatorArtifactPublishResult result = await publisher.PublishAsync(
            tenantBearingWriter,
            new OperatorArtifactPublishRequest(0, candidate));

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.TenantClaimForbiddenForOperator);
        store.ReceivedCalls().ShouldBeEmpty();
        reader.DidNotReceive().InvalidateCache();
    }

    [Fact]
    public async Task PublishAsync_RejectsWriterMismatchMissingReviewNonMonotonicRevisionAndReadOnlyStore()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientWithWriter(AuthorizedWriter);
        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifactPublisher publisher = CreatePublisher(daprClient, store, reader, timeProvider);
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);

        await Should.ThrowAsync<ArgumentNullException>(() => publisher.PublishAsync(writerPrincipal, null!));

        // F12: Publisher constructor validates options.
        Should.Throw<OptionsValidationException>(() => new OperatorIdentityArtifactPublisher(
            daprClient,
            store,
            reader,
            Options.Create(new OperatorIdentityArtifactOptions { ArtifactSecretKey = "Same", WriterIdentitySecretKey = "same" }),
            Options.Create(new MemoriesServerAuthenticationOptions()),
            timeProvider,
            NullLogger<OperatorIdentityArtifactPublisher>.Instance));

        OperatorIdentityArtifact validBase = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(-1, validBase)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.NonMonotonicRevision);
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(long.MaxValue, validBase)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.NonMonotonicRevision);
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, null!)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);

        OperatorIdentityArtifact nullPublisher = validBase with { PublishedBy = null! };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, nullPublisher)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WriterMismatch);

        OperatorIdentityArtifact wrongPublisherSubject = validBase with
        {
            PublishedBy = new OperatorPrincipalIdentity(AuthorizedWriter.Issuer, "someone-else"),
        };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, wrongPublisherSubject)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WriterMismatch);

        // F15 / C2-F7: PublishedBy with same subject under different issuer fails WriterMismatch.
        OperatorIdentityArtifact wrongPublisherIssuer = validBase with
        {
            PublishedBy = new OperatorPrincipalIdentity("https://other.idp.example", AuthorizedWriter.Subject),
        };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, wrongPublisherIssuer)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WriterMismatch);

        OperatorIdentityArtifact missingReview = validBase with { Review = null! };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, missingReview)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);

        // F6: Review.ApprovedAtUtc > PublishedAtUtc or > nowUtc fails closed.
        OperatorIdentityArtifact futureReview = validBase with
        {
            Review = new OperatorArtifactReviewRecord("CHG-FUTURE", "reviewer-1", BaselineUtc.AddSeconds(1), "Future approval"),
        };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, futureReview)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);

        // F21 / C2-F18: Expired, invalid-revocation-bound, and wildcard candidate artifacts fail closed with zero store calls.
        OperatorIdentityArtifact expiredCandidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-5),
            expiresAtUtc: BaselineUtc,
            publishedBy: AuthorizedWriter);
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, expiredCandidate)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactExpired);

        OperatorIdentityArtifact badRevocationCandidate = validBase with { RevocationMaxAgeSeconds = 120 };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, badRevocationCandidate)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidRevocationBound);

        OperatorIdentityArtifact wildcardCandidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter,
            workloads: [new OperatorWorkloadEntry("worker-*", "system:worker", false, [])]);
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, wildcardCandidate)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);

        OperatorIdentityArtifact skippedRevision = validBase with { Revision = 3 };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(1, skippedRevision)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.NonMonotonicRevision);
        OperatorIdentityArtifact nonAdvancingRevision = validBase with { Revision = 1 };
        (await publisher.PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(1, nonAdvancingRevision)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.NonMonotonicRevision);

        store.ReceivedCalls().ShouldBeEmpty();

        // Default read-only runtime store must fail closed even for the authorized writer.
        var readOnlyStore = new ReadOnlyOperatorArtifactPublicationStore();
        OperatorIdentityArtifactPublisher readOnlyPublisher = CreatePublisher(daprClient, readOnlyStore, reader, timeProvider);
        OperatorIdentityArtifact validCandidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);
        OperatorArtifactPublishResult readOnlyResult = await readOnlyPublisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(0, validCandidate));
        readOnlyResult.Succeeded.ShouldBeFalse();
        readOnlyResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.PublicationStoreReadOnly);
        reader.DidNotReceive().InvalidateCache();
    }

    [Fact]
    public async Task PublishAsync_FailsClosedOnRevisionConflictAndSecretStoreFailureWithoutLeakingSecrets()
    {
        const string writerSecretSentinel = "WRITER_SECRET_SENTINEL_55102";
        const string storeSecretSentinel = "STORE_SECRET_SENTINEL_77209";
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);
        OperatorIdentityArtifact candidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        using var logProvider = new CapturingAuditLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddProvider(logProvider));

        // 1. Writer secret unavailable with secret sentinel in exception message.
        DaprClient failingDapr = Substitute.For<DaprClient>();
        failingDapr
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<Dictionary<string, string>>(
                new InvalidOperationException($"Secret read error token={writerSecretSentinel}")));
        IOperatorArtifactPublicationStore unusedStore = Substitute.For<IOperatorArtifactPublicationStore>();
        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        var failingWriterPublisher = new OperatorIdentityArtifactPublisher(
            failingDapr,
            unusedStore,
            reader,
            Options.Create(new OperatorIdentityArtifactOptions()),
            Options.Create(new MemoriesServerAuthenticationOptions()),
            timeProvider,
            loggerFactory.CreateLogger<OperatorIdentityArtifactPublisher>());

        OperatorArtifactPublishResult unavailableResult = await failingWriterPublisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(1, candidate));
        unavailableResult.Succeeded.ShouldBeFalse();
        unavailableResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.OperatorWriterUnavailable);
        unavailableResult.SanitizedMessage.ShouldNotBeNull();
        unavailableResult.SanitizedMessage.ShouldNotContain(writerSecretSentinel);
        unusedStore.ReceivedCalls().ShouldBeEmpty();

        // 2. Concurrent write conflict must not invalidate reader cache.
        DaprClient validDapr = CreateDaprClientWithWriter(AuthorizedWriter);
        IOperatorArtifactPublicationStore conflictingStore = Substitute.For<IOperatorArtifactPublicationStore>();
        conflictingStore.IsReadOnly.Returns(false);
        conflictingStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(
                1,
                OperatorIdentityArtifactJson.Serialize(OperatorIdentityArtifactValidationTests.CreateValidArtifact(revision: 1, publishedBy: AuthorizedWriter)),
                "etag-1")));
        conflictingStore.TryWriteAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                1,
                2,
                Arg.Any<string>(),
                "etag-1",
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreWriteResult.Failure(
                OperatorArtifactDiagnosticCode.RevisionConflict,
                "Concurrent revision conflict detected.")));
        var conflictPublisher = new OperatorIdentityArtifactPublisher(
            validDapr,
            conflictingStore,
            reader,
            Options.Create(new OperatorIdentityArtifactOptions()),
            Options.Create(new MemoriesServerAuthenticationOptions()),
            timeProvider,
            loggerFactory.CreateLogger<OperatorIdentityArtifactPublisher>());

        OperatorArtifactPublishResult conflictResult = await conflictPublisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(1, candidate));
        conflictResult.Succeeded.ShouldBeFalse();
        conflictResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.RevisionConflict);
        reader.DidNotReceive().InvalidateCache();

        // 3. Publication store throwing an exception containing a secret sentinel stays fully redacted.
        IOperatorArtifactPublicationStore throwingStore = Substitute.For<IOperatorArtifactPublicationStore>();
        throwingStore.IsReadOnly.Returns(false);
        throwingStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<OperatorArtifactStoreReadResult>(
                new InvalidOperationException($"Backend credential failure: {storeSecretSentinel}")));
        var throwingPublisher = new OperatorIdentityArtifactPublisher(
            validDapr,
            throwingStore,
            reader,
            Options.Create(new OperatorIdentityArtifactOptions()),
            Options.Create(new MemoriesServerAuthenticationOptions()),
            timeProvider,
            loggerFactory.CreateLogger<OperatorIdentityArtifactPublisher>());

        OperatorArtifactPublishResult storeErrorResult = await throwingPublisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(1, candidate));
        storeErrorResult.Succeeded.ShouldBeFalse();
        storeErrorResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.PublicationStoreFailed);
        storeErrorResult.SanitizedMessage.ShouldNotBeNull();
        storeErrorResult.SanitizedMessage.ShouldNotContain(storeSecretSentinel);
        reader.DidNotReceive().InvalidateCache();

        // 4. F7 / C2-F20: TryWriteAsync throwing an exception with a secret sentinel stays redacted AND invalidates cache.
        const string writeSecretSentinel = "WRITE_STORE_SECRET_91827";
        IOperatorArtifactPublicationStore writeThrowingStore = Substitute.For<IOperatorArtifactPublicationStore>();
        writeThrowingStore.IsReadOnly.Returns(false);
        writeThrowingStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(
                1,
                OperatorIdentityArtifactJson.Serialize(OperatorIdentityArtifactValidationTests.CreateValidArtifact(revision: 1, publishedBy: AuthorizedWriter)),
                "etag-1")));
        writeThrowingStore.TryWriteAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                1,
                2,
                Arg.Any<string>(),
                "etag-1",
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<OperatorArtifactStoreWriteResult>(
                new InvalidOperationException($"Write backend token={writeSecretSentinel}")));
        IOperatorIdentityArtifactReader writeThrowReader = Substitute.For<IOperatorIdentityArtifactReader>();
        var writeThrowingPublisher = new OperatorIdentityArtifactPublisher(
            validDapr,
            writeThrowingStore,
            writeThrowReader,
            Options.Create(new OperatorIdentityArtifactOptions()),
            Options.Create(new MemoriesServerAuthenticationOptions()),
            timeProvider,
            loggerFactory.CreateLogger<OperatorIdentityArtifactPublisher>());

        OperatorArtifactPublishResult writeErrorResult = await writeThrowingPublisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(1, candidate));
        writeErrorResult.Succeeded.ShouldBeFalse();
        writeErrorResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.PublicationStoreFailed);
        writeErrorResult.SanitizedMessage.ShouldNotBeNull();
        writeErrorResult.SanitizedMessage.ShouldNotContain(writeSecretSentinel);
        writeThrowReader.Received(1).InvalidateCache();

        // C2-F16: Assert captures are non-empty, include EventId 34803 warnings, and never leak secret sentinels.
        logProvider.Captures.ShouldNotBeEmpty();
        logProvider.Captures.Where(c => c.EventId == 34803).Count().ShouldBe(4);
        foreach (AuditLogCapture capture in logProvider.Captures)
        {
            capture.Message.ShouldNotContain(writerSecretSentinel);
            capture.Message.ShouldNotContain(storeSecretSentinel);
            capture.Message.ShouldNotContain(writeSecretSentinel);
            capture.Exception.ShouldBeNull();
        }
    }

    [Fact]
    public async Task PublishAsync_InitialRevisionFromEmptyStore_CommitsAndReflectsRotatedWriterSecretImmediately()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        var rotatedWriter = new OperatorPrincipalIdentity("https://idp.hexalith.example", "platform-writer-2");
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey] =
                        OperatorIdentityArtifactJson.SerializeWriterConfig(new OperatorArtifactWriterConfig(AuthorizedWriter.Issuer, AuthorizedWriter.Subject)),
                }),
                Task.FromResult(new Dictionary<string, string>
                {
                    [OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey] =
                        OperatorIdentityArtifactJson.SerializeWriterConfig(new OperatorArtifactWriterConfig(rotatedWriter.Issuer, rotatedWriter.Subject)),
                }));

        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        store.IsReadOnly.Returns(false);
        store.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.NotFound()));
        store.TryWriteAsync(
                Arg.Is(OperatorIdentityArtifactOptions.DefaultSecretStoreName),
                Arg.Is(OperatorIdentityArtifactOptions.DefaultArtifactSecretKey),
                Arg.Is(0L),
                Arg.Is(1L),
                Arg.Any<string>(),
                Arg.Is<string?>(static token => token == null),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreWriteResult.Success()));

        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifactPublisher publisher = CreatePublisher(daprClient, store, reader, timeProvider);
        ClaimsPrincipal initialWriterPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);

        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        OperatorArtifactPublishResult firstPublish = await publisher.PublishAsync(
            initialWriterPrincipal,
            new OperatorArtifactPublishRequest(0, rev1));
        firstPublish.Succeeded.ShouldBeTrue();
        firstPublish.PreviousRevision.ShouldBe(0);
        firstPublish.NewRevision.ShouldBe(1);
        firstPublish.Changes.ShouldNotBeNull();
        firstPublish.Changes.AddedWorkloads.ShouldBe(["memories-gateway", "memories-lifecycle-worker"]);
        reader.Received(1).InvalidateCache();

        // Next publish attempt re-reads writer identity from Dapr; superseded writer is immediately refused.
        store.ClearReceivedCalls();
        OperatorIdentityArtifact rev2 = rev1 with { Revision = 2 };
        OperatorArtifactPublishResult supersededAttempt = await publisher.PublishAsync(
            initialWriterPrincipal,
            new OperatorArtifactPublishRequest(1, rev2));
        supersededAttempt.Succeeded.ShouldBeFalse();
        supersededAttempt.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.OperatorWriterForbidden);
        store.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task PublishAsync_RejectsCorruptedStructurallyInvalidOrHeaderMismatchedPersistedArtifactBeforeWrite()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientWithWriter(AuthorizedWriter);
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);
        OperatorIdentityArtifact candidateRev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        OperatorIdentityArtifact duplicateWorkloadArtifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-10),
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter,
            workloads:
            [
                new OperatorWorkloadEntry("dup-worker", "system:dup-1", false, []),
                new OperatorWorkloadEntry("dup-worker", "system:dup-2", false, []),
            ]);

        OperatorIdentityArtifact mismatchedHeaderArtifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 5,
            publishedAtUtc: BaselineUtc.AddMinutes(-10),
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        string[] invalidPersistedPayloads =
        [
            "{not-valid-json",
            OperatorIdentityArtifactJson.Serialize(duplicateWorkloadArtifact),
            OperatorIdentityArtifactJson.Serialize(mismatchedHeaderArtifact),
        ];

        foreach (string persistedJson in invalidPersistedPayloads)
        {
            IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
            store.IsReadOnly.Returns(false);
            store.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(1, persistedJson, "etag-1")));
            IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
            OperatorIdentityArtifactPublisher publisher = CreatePublisher(daprClient, store, reader, timeProvider);

            OperatorArtifactPublishResult result = await publisher.PublishAsync(
                writerPrincipal,
                new OperatorArtifactPublishRequest(1, candidateRev2));

            result.Succeeded.ShouldBeFalse();
            result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
            await store.DidNotReceive().TryWriteAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<long>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>());
            reader.DidNotReceive().InvalidateCache();
        }
    }

    [Fact]
    public async Task PublishAsync_AllowsRecoveryPublicationOverExpiredPriorRevision()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientWithWriter(AuthorizedWriter);
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);

        OperatorIdentityArtifact expiredRev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddHours(-2),
            expiresAtUtc: BaselineUtc.AddMinutes(-5),
            publishedBy: AuthorizedWriter,
            workloads:
            [
                new OperatorWorkloadEntry("worker-old", "system:worker-old", false, []),
            ]);
        OperatorIdentityArtifact recoveryRev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(2),
            publishedBy: AuthorizedWriter,
            workloads:
            [
                new OperatorWorkloadEntry("worker-old", "system:worker-old", false, []),
                new OperatorWorkloadEntry("worker-recovered", "system:worker-recovered", false, []),
            ]);

        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        store.IsReadOnly.Returns(false);
        store.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(
                1,
                OperatorIdentityArtifactJson.Serialize(expiredRev1),
                "etag-expired-1")));
        store.TryWriteAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultArtifactSecretKey,
                1,
                2,
                Arg.Any<string>(),
                "etag-expired-1",
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreWriteResult.Success()));

        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifactPublisher publisher = CreatePublisher(daprClient, store, reader, timeProvider);

        OperatorArtifactPublishResult result = await publisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(1, recoveryRev2));

        result.Succeeded.ShouldBeTrue();
        result.PreviousRevision.ShouldBe(1);
        result.NewRevision.ShouldBe(2);
        result.Changes.ShouldNotBeNull();
        result.Changes.AddedWorkloads.ShouldBe(["worker-recovered"]);
        result.Changes.RemovedWorkloads.ShouldBeEmpty();
        result.Changes.ModifiedWorkloads.ShouldBeEmpty();
        reader.Received(1).InvalidateCache();
    }

    [Fact]
    public async Task PublishAsync_ClassifiesAlreadyCommittedNextRevisionAsRevisionConflictBeforeWrite()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientWithWriter(AuthorizedWriter);
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);

        OperatorIdentityArtifact alreadyCommittedRev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc.AddMinutes(-1),
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);
        OperatorIdentityArtifact staleCallerCandidateRev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(2),
            publishedBy: AuthorizedWriter);

        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        store.IsReadOnly.Returns(false);
        store.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(
                2,
                OperatorIdentityArtifactJson.Serialize(alreadyCommittedRev2),
                "etag-rev-2")));

        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifactPublisher publisher = CreatePublisher(daprClient, store, reader, timeProvider);

        OperatorArtifactPublishResult result = await publisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(1, staleCallerCandidateRev2));

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.RevisionConflict);
        await store.DidNotReceive().TryWriteAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<long>(),
            Arg.Any<long>(),
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        reader.DidNotReceive().InvalidateCache();
    }

    [Fact]
    public async Task PublishAsync_IgnoresCallerListMutationsDuringStoreRead_PreventingToctouBypass()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        DaprClient daprClient = CreateDaprClientWithWriter(AuthorizedWriter);
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);

        var callerOps = new List<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantProvisioning };
        var callerWorkloads = new List<OperatorWorkloadEntry>
        {
            new("worker-safe", "system:worker-safe", true, callerOps),
        };
        var callerHumanOps = new List<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantVerification };
        var callerHumans = new List<OperatorHumanPrincipalEntry>
        {
            new("https://idp.hexalith.example", "ops-safe", "system:ops-safe", true, callerHumanOps),
        };
        var callerRoutes = new List<PubSubChannelRouteEntry>
        {
            new("pubsub-events", "memories.events.safe", "eventstore-app", "tenant-safe"),
        };
        OperatorIdentityArtifact candidateRev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter,
            workloads: callerWorkloads,
            humanOperators: callerHumans,
            channelRoutes: callerRoutes);

        string? persistedJson = null;
        IOperatorArtifactPublicationStore store = Substitute.For<IOperatorArtifactPublicationStore>();
        store.IsReadOnly.Returns(false);
        store.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                // Mutate all caller-owned lists mid-publish (between Validate and Serialize/Compute).
                callerOps.Add(OperatorLifecycleOperation.TenantErasure);
                callerWorkloads.Add(new OperatorWorkloadEntry("rogue-*", "system:rogue", true, [OperatorLifecycleOperation.TenantErasure]));
                callerWorkloads.Add(new OperatorWorkloadEntry("worker-safe", "system:worker-dup", false, []));
                callerHumanOps.Add(OperatorLifecycleOperation.TenantDeletion);
                callerHumans.Add(new OperatorHumanPrincipalEntry("https://idp.hexalith.example", "ops-rogue", "system:ops-rogue", true, []));
                callerRoutes.Add(new PubSubChannelRouteEntry("pubsub-events", "*", "rogue", "tenant-rogue"));
                return Task.FromResult(OperatorArtifactStoreReadResult.NotFound());
            });
        store.TryWriteAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                0,
                1,
                Arg.Do<string>(json => persistedJson = json),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreWriteResult.Success()));

        IOperatorIdentityArtifactReader reader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifactPublisher publisher = CreatePublisher(daprClient, store, reader, timeProvider);

        OperatorArtifactPublishResult result = await publisher.PublishAsync(
            writerPrincipal,
            new OperatorArtifactPublishRequest(0, candidateRev1));

        result.Succeeded.ShouldBeTrue();
        result.Changes.ShouldNotBeNull();
        result.Changes.AddedWorkloads.ShouldBe(["worker-safe"]);
        result.Changes.AddedHumanOperators.ShouldBe(["https://idp.hexalith.example|ops-safe"]);
        result.Changes.AddedChannelRoutes.ShouldBe(["pubsub-events/memories.events.safe/eventstore-app"]);
        persistedJson.ShouldNotBeNullOrWhiteSpace();
        persistedJson.ShouldNotContain("rogue-*");
        persistedJson.ShouldNotContain("ops-rogue");
        persistedJson.ShouldNotContain("tenant-rogue");
        persistedJson.ShouldNotContain("TenantErasure");
        persistedJson.ShouldNotContain("TenantDeletion");

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> reparsed =
            OperatorIdentityArtifactValidator.ParseAndValidate(persistedJson, BaselineUtc);
        reparsed.Succeeded.ShouldBeTrue();
        reparsed.Value.ShouldNotBeNull();
        reparsed.Value.WorkloadsByAppId.Count.ShouldBe(1);
        reparsed.Value.HumanOperatorsByIdentity.Count.ShouldBe(1);
        reparsed.Value.RoutesByChannel.Count.ShouldBe(1);
        reparsed.Value.TryGetWorkload("worker-safe", out WorkloadIdentityResolution? safeWorkload).ShouldBeTrue();
        safeWorkload!.AllowedLifecycleOperations.ShouldBe([OperatorLifecycleOperation.TenantProvisioning]);
        reparsed.Value.TryGetHumanOperator(new OperatorPrincipalIdentity("https://idp.hexalith.example", "ops-safe"), out HumanOperatorResolution? safeHuman).ShouldBeTrue();
        safeHuman!.AllowedLifecycleOperations.ShouldBe([OperatorLifecycleOperation.TenantVerification]);
    }

    [Fact]
    public async Task PublishAsync_EnforcesWriterConfigErrorsClockSkewRecoveryTemporalOrderingTimeoutsAndNullStoreGuards()
    {
        var timeProvider = new FakeTimeProvider(BaselineUtc);
        ClaimsPrincipal writerPrincipal = CreateAuthenticatedPrincipal(AuthorizedWriter.Issuer, AuthorizedWriter.Subject);
        OperatorIdentityArtifact candidateRev2 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);

        // 1. F22 / C2-F19: Missing key, malformed JSON, unmapped JSON, and wildcard writer config fail closed as OperatorWriterUnavailable.
        Dictionary<string, string>?[] invalidWriterSecrets =
        [
            null,
            [],
            new Dictionary<string, string> { [OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey] = "{not-json" },
            new Dictionary<string, string>
            {
                [OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey] =
                    "{\"issuer\":\"https://idp.hexalith.example\",\"subject\":\"platform-writer-1\",\"extra\":\"x\"}",
            },
            new Dictionary<string, string>
            {
                [OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey] =
                    OperatorIdentityArtifactJson.SerializeWriterConfig(new OperatorArtifactWriterConfig("https://idp.*", "platform-writer-1")),
            },
        ];
        foreach (Dictionary<string, string>? writerSecret in invalidWriterSecrets)
        {
            DaprClient badWriterDapr = Substitute.For<DaprClient>();
            badWriterDapr
                .GetSecretAsync(
                    OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                    OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey,
                    Arg.Any<IReadOnlyDictionary<string, string>>(),
                    Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromResult(writerSecret!));
            IOperatorArtifactPublicationStore unusedStore = Substitute.For<IOperatorArtifactPublicationStore>();
            IOperatorIdentityArtifactReader unusedReader = Substitute.For<IOperatorIdentityArtifactReader>();
            OperatorIdentityArtifactPublisher badWriterPublisher = CreatePublisher(badWriterDapr, unusedStore, unusedReader, timeProvider);
            OperatorArtifactPublishResult result = await badWriterPublisher.PublishAsync(
                writerPrincipal,
                new OperatorArtifactPublishRequest(1, candidateRev2));
            result.Succeeded.ShouldBeFalse();
            result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.OperatorWriterUnavailable);
            unusedStore.ReceivedCalls().ShouldBeEmpty();
        }

        // 2. F6: Recovery publication succeeds over a clock-skewed future-published persisted prior revision.
        DaprClient validDapr = CreateDaprClientWithWriter(AuthorizedWriter);
        OperatorIdentityArtifact futureSkewedPrior = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(10),
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);
        IOperatorArtifactPublicationStore skewStore = Substitute.For<IOperatorArtifactPublicationStore>();
        skewStore.IsReadOnly.Returns(false);
        skewStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(
                1,
                OperatorIdentityArtifactJson.Serialize(futureSkewedPrior),
                "etag-skew")));
        skewStore.TryWriteAsync(Arg.Any<string>(), Arg.Any<string>(), 1, 2, Arg.Any<string>(), "etag-skew", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreWriteResult.Success()));
        IOperatorIdentityArtifactReader skewReader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorArtifactPublishResult skewResult = await CreatePublisher(validDapr, skewStore, skewReader, timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(1, candidateRev2));
        skewResult.Succeeded.ShouldBeTrue();
        skewReader.Received(1).InvalidateCache();

        // 3. F6: Candidate PublishedAtUtc < non-future-skewed prior PublishedAtUtc is refused before write.
        OperatorIdentityArtifact normalPrior = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc.AddMinutes(-2),
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);
        OperatorIdentityArtifact olderCandidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 2,
            publishedAtUtc: BaselineUtc.AddMinutes(-5),
            expiresAtUtc: BaselineUtc.AddHours(1),
            publishedBy: AuthorizedWriter);
        IOperatorArtifactPublicationStore orderStore = Substitute.For<IOperatorArtifactPublicationStore>();
        orderStore.IsReadOnly.Returns(false);
        orderStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(1, OperatorIdentityArtifactJson.Serialize(normalPrior), "etag-1")));
        OperatorArtifactPublishResult olderResult = await CreatePublisher(validDapr, orderStore, Substitute.For<IOperatorIdentityArtifactReader>(), timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(1, olderCandidate));
        olderResult.Succeeded.ShouldBeFalse();
        olderResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        await orderStore.DidNotReceive().TryWriteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());

        // 4. F6: Candidate expiring during ReadCurrentAsync is rejected before TryWriteAsync.
        var expiringTime = new FakeTimeProvider(BaselineUtc);
        OperatorIdentityArtifact shortCandidate = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision: 1,
            publishedAtUtc: BaselineUtc,
            expiresAtUtc: BaselineUtc.AddSeconds(10),
            publishedBy: AuthorizedWriter);
        IOperatorArtifactPublicationStore slowReadStore = Substitute.For<IOperatorArtifactPublicationStore>();
        slowReadStore.IsReadOnly.Returns(false);
        slowReadStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                expiringTime.Advance(TimeSpan.FromSeconds(10));
                return Task.FromResult(OperatorArtifactStoreReadResult.NotFound());
            });
        OperatorArtifactPublishResult expiredBeforeWrite = await CreatePublisher(validDapr, slowReadStore, Substitute.For<IOperatorIdentityArtifactReader>(), expiringTime)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, shortCandidate));
        expiredBeforeWrite.Succeeded.ShouldBeFalse();
        expiredBeforeWrite.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactExpired);
        await slowReadStore.DidNotReceive().TryWriteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());

        // 5. F7 / C2-F21: Null store read/write results, NotFound with ExpectedCurrentRevision > 0, and Exists with blank JSON.
        IOperatorArtifactPublicationStore nullReadStore = Substitute.For<IOperatorArtifactPublicationStore>();
        nullReadStore.IsReadOnly.Returns(false);
        nullReadStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OperatorArtifactStoreReadResult>(null!));
        (await CreatePublisher(validDapr, nullReadStore, Substitute.For<IOperatorIdentityArtifactReader>(), timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(1, candidateRev2)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.PublicationStoreFailed);

        IOperatorArtifactPublicationStore notFoundStore = Substitute.For<IOperatorArtifactPublicationStore>();
        notFoundStore.IsReadOnly.Returns(false);
        notFoundStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.NotFound()));
        (await CreatePublisher(validDapr, notFoundStore, Substitute.For<IOperatorIdentityArtifactReader>(), timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(1, candidateRev2)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.RevisionConflict);

        Should.Throw<ArgumentException>(() => OperatorArtifactStoreReadResult.Found(1, "   ", "etag-blank"));
        IOperatorArtifactPublicationStore blankExistingStore = Substitute.For<IOperatorArtifactPublicationStore>();
        blankExistingStore.IsReadOnly.Returns(false);
        blankExistingStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.Found(1, "null", "etag-null")));
        (await CreatePublisher(validDapr, blankExistingStore, Substitute.For<IOperatorIdentityArtifactReader>(), timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(1, candidateRev2)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);

        IOperatorArtifactPublicationStore nullWriteStore = Substitute.For<IOperatorArtifactPublicationStore>();
        nullWriteStore.IsReadOnly.Returns(false);
        nullWriteStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.NotFound()));
        nullWriteStore.TryWriteAsync(Arg.Any<string>(), Arg.Any<string>(), 0, 1, Arg.Any<string>(), Arg.Is<string?>(static t => t == null), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OperatorArtifactStoreWriteResult>(null!));
        IOperatorIdentityArtifactReader nullWriteReader = Substitute.For<IOperatorIdentityArtifactReader>();
        OperatorIdentityArtifact rev1 = OperatorIdentityArtifactValidationTests.CreateValidArtifact(revision: 1, publishedAtUtc: BaselineUtc, expiresAtUtc: BaselineUtc.AddHours(1), publishedBy: AuthorizedWriter);
        (await CreatePublisher(validDapr, nullWriteStore, nullWriteReader, timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, rev1)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.PublicationStoreFailed);
        nullWriteReader.Received(1).InvalidateCache();

        // 6. F3 / F7 / C2-F14: Internal TaskCanceledException fails closed; caller cancellation propagates (and invalidates cache on TryWriteAsync).
        DaprClient timeoutWriterDapr = Substitute.For<DaprClient>();
        timeoutWriterDapr
            .GetSecretAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<Dictionary<string, string>>(new TaskCanceledException("Dapr timeout")));
        (await CreatePublisher(timeoutWriterDapr, Substitute.For<IOperatorArtifactPublicationStore>(), Substitute.For<IOperatorIdentityArtifactReader>(), timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, rev1)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.OperatorWriterUnavailable);

        using var canceledCts = new CancellationTokenSource();
        canceledCts.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() =>
            CreatePublisher(timeoutWriterDapr, Substitute.For<IOperatorArtifactPublicationStore>(), Substitute.For<IOperatorIdentityArtifactReader>(), timeProvider)
                .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, rev1), canceledCts.Token));

        IOperatorArtifactPublicationStore timeoutReadStore = Substitute.For<IOperatorArtifactPublicationStore>();
        timeoutReadStore.IsReadOnly.Returns(false);
        timeoutReadStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<OperatorArtifactStoreReadResult>(new TaskCanceledException("Store read timeout")));
        (await CreatePublisher(validDapr, timeoutReadStore, Substitute.For<IOperatorIdentityArtifactReader>(), timeProvider)
            .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, rev1)))
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.PublicationStoreFailed);

        using var midWriteCts = new CancellationTokenSource();
        IOperatorArtifactPublicationStore cancelWriteStore = Substitute.For<IOperatorArtifactPublicationStore>();
        cancelWriteStore.IsReadOnly.Returns(false);
        cancelWriteStore.ReadCurrentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperatorArtifactStoreReadResult.NotFound()));
        cancelWriteStore.TryWriteAsync(Arg.Any<string>(), Arg.Any<string>(), 0, 1, Arg.Any<string>(), Arg.Is<string?>(static t => t == null), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                midWriteCts.Cancel();
                return Task.FromException<OperatorArtifactStoreWriteResult>(new OperationCanceledException(midWriteCts.Token));
            });
        IOperatorIdentityArtifactReader cancelWriteReader = Substitute.For<IOperatorIdentityArtifactReader>();
        await Should.ThrowAsync<OperationCanceledException>(() =>
            CreatePublisher(validDapr, cancelWriteStore, cancelWriteReader, timeProvider)
                .PublishAsync(writerPrincipal, new OperatorArtifactPublishRequest(0, rev1), midWriteCts.Token));
        cancelWriteReader.Received(1).InvalidateCache();
    }

    private static DaprClient CreateDaprClientWithWriter(OperatorPrincipalIdentity writer)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        string writerJson = OperatorIdentityArtifactJson.SerializeWriterConfig(
            new OperatorArtifactWriterConfig(writer.Issuer, writer.Subject));
        daprClient
            .GetSecretAsync(
                OperatorIdentityArtifactOptions.DefaultSecretStoreName,
                OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey,
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new Dictionary<string, string>
            {
                [OperatorIdentityArtifactOptions.DefaultWriterIdentitySecretKey] = writerJson,
            }));
        return daprClient;
    }

    private static OperatorIdentityArtifactPublisher CreatePublisher(
        DaprClient daprClient,
        IOperatorArtifactPublicationStore store,
        IOperatorIdentityArtifactReader reader,
        TimeProvider timeProvider,
        string configuredTenantClaimName = "tenant_id")
        => new(
            daprClient,
            store,
            reader,
            Options.Create(new OperatorIdentityArtifactOptions()),
            Options.Create(new MemoriesServerAuthenticationOptions
            {
                TenantClaimName = configuredTenantClaimName,
            }),
            timeProvider,
            NullLogger<OperatorIdentityArtifactPublisher>.Instance);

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
}
