// <copyright file="OperatorIdentityArtifactValidationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;

using System.Collections.Immutable;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Microsoft.Extensions.Options;

using Shouldly;

/// <summary>
/// Unit and negative validation tests for the AD-5 operator identity artifact schema,
/// strict JSON deserialization, ordinal index compilation, and startup options validation.
/// </summary>
public sealed class OperatorIdentityArtifactValidationTests
{
    private static readonly DateTimeOffset BaselineUtc = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ParseAndValidate_AcceptsConformingSchemaV1ArtifactWithAllElevenOperations()
    {
        OperatorLifecycleOperation[] allOperations = Enum.GetValues<OperatorLifecycleOperation>();
        allOperations.Length.ShouldBe(11);

        OperatorIdentityArtifact artifact = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry(
                    "memories-lifecycle-worker",
                    "system:memories-lifecycle",
                    true,
                    allOperations),
                new OperatorWorkloadEntry(
                    "memories-gateway",
                    "system:memories-gateway",
                    false,
                    []),
            ],
            humanOperators:
            [
                new OperatorHumanPrincipalEntry(
                    "https://idp.hexalith.example",
                    "ops-alice",
                    "system:operator-alice",
                    true,
                    [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.RetentionAccounting]),
            ],
            channelRoutes:
            [
                new PubSubChannelRouteEntry("pubsub-events", "memories.events.t1", "eventstore-app", "tenant-01"),
            ]);

        string json = OperatorIdentityArtifactJson.Serialize(artifact);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.ParseAndValidate(json, BaselineUtc);

        result.Succeeded.ShouldBeTrue();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.None);
        result.Value.ShouldNotBeNull();
        result.Value.SchemaVersion.ShouldBe(1);
        result.Value.Revision.ShouldBe(1);
        result.Value.RevocationMaxAgeSeconds.ShouldBe(60);
        result.Value.TryGetWorkload("memories-lifecycle-worker", out WorkloadIdentityResolution? lifecycle).ShouldBeTrue();
        lifecycle.ShouldNotBeNull();
        lifecycle.CanonicalPrincipal.ShouldBe("system:memories-lifecycle");
        lifecycle.OperatorScoped.ShouldBeTrue();
        lifecycle.AllowedLifecycleOperations.Count.ShouldBe(11);
        foreach (OperatorLifecycleOperation operation in allOperations)
        {
            lifecycle.AllowsLifecycleOperation(operation).ShouldBeTrue();
        }

        result.Value.TryGetWorkload("memories-gateway", out WorkloadIdentityResolution? gateway).ShouldBeTrue();
        gateway.ShouldNotBeNull();
        gateway.OperatorScoped.ShouldBeFalse();
        gateway.AllowedLifecycleOperations.ShouldBeEmpty();
        gateway.AllowsLifecycleOperation(OperatorLifecycleOperation.TenantProvisioning).ShouldBeFalse();

        result.Value.TryGetHumanOperator(
            new OperatorPrincipalIdentity("https://idp.hexalith.example", "ops-alice"),
            out HumanOperatorResolution? human).ShouldBeTrue();
        human.ShouldNotBeNull();
        human.CanonicalPrincipal.ShouldBe("system:operator-alice");
        human.AllowsLifecycleOperation(OperatorLifecycleOperation.RetentionAccounting).ShouldBeTrue();
        human.AllowsLifecycleOperation(OperatorLifecycleOperation.TenantErasure).ShouldBeFalse();

        result.Value.TryGetChannelRoute(
            new PubSubChannelRouteKey("pubsub-events", "memories.events.t1", "eventstore-app"),
            out PubSubCandidateRouteResolution? route).ShouldBeTrue();
        route.ShouldNotBeNull();
        route.CandidateTenantId.ShouldBe("tenant-01");
        route.RevocationMaxAgeSeconds.ShouldBe(60);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-json")]
    [InlineData("null")]
    [InlineData("{}")]
    public void ParseAndValidate_RejectsMalformedOrEmptyJson(string rawJson)
    {
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.ParseAndValidate(rawJson, BaselineUtc);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        result.SanitizedMessage.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void ParseAndValidate_RejectsUnmappedJsonPropertyWithoutLeakingPayload()
    {
        const string secretSentinel = "UNMAPPED_SECRET_SENTINEL_83921";
        string validJson = OperatorIdentityArtifactJson.Serialize(CreateValidArtifact());
        string tamperedJson = validJson[..^1] + $",\"injectedPrivilege\":\"{secretSentinel}\"}}";

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.ParseAndValidate(tamperedJson, BaselineUtc);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        result.SanitizedMessage.ShouldNotBeNull();
        result.SanitizedMessage.ShouldNotContain(secretSentinel);
        result.SanitizedMessage.ShouldNotContain("injectedPrivilege");
    }

    [Fact]
    public void ParseAndValidate_RejectsNumericLifecycleOperationEnum()
    {
        string json = OperatorIdentityArtifactJson.Serialize(CreateValidArtifact())
            .Replace("\"TenantProvisioning\"", "0", StringComparison.Ordinal);

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.ParseAndValidate(json, BaselineUtc);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
    }

    [Theory]
    [InlineData("TenantVerification, TenantDeletion")]
    [InlineData("TenantProvisioning,TenantErasure")]
    [InlineData("tenantProvisioning")]
    [InlineData("TENANTPROVISIONING")]
    [InlineData(" TenantProvisioning")]
    [InlineData("TenantProvisioning ")]
    public void ParseAndValidate_RejectsSpoofedCasedOrPaddedLifecycleOperationStrings(string spoofedOperation)
    {
        string json = OperatorIdentityArtifactJson.Serialize(CreateValidArtifact())
            .Replace("\"TenantProvisioning\"", $"\"{spoofedOperation}\"", StringComparison.Ordinal);

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.ParseAndValidate(json, BaselineUtc);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
    }

    [Fact]
    public void ParseAndValidate_RejectsWrongPropertyCasingAndDuplicateProperties()
    {
        string validJson = OperatorIdentityArtifactJson.Serialize(CreateValidArtifact());
        string wrongCasingJson = validJson.Replace("\"schemaVersion\":1", "\"SchemaVersion\":1", StringComparison.Ordinal);
        string duplicatePropJson = validJson.Replace("\"revision\":1", "\"revision\":1,\"revision\":2", StringComparison.Ordinal);

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> wrongCasingResult =
            OperatorIdentityArtifactValidator.ParseAndValidate(wrongCasingJson, BaselineUtc);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> duplicatePropResult =
            OperatorIdentityArtifactValidator.ParseAndValidate(duplicatePropJson, BaselineUtc);

        wrongCasingResult.Succeeded.ShouldBeFalse();
        wrongCasingResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        duplicatePropResult.Succeeded.ShouldBeFalse();
        duplicatePropResult.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-1)]
    public void Validate_RejectsUnsupportedSchemaVersion(int schemaVersion)
    {
        OperatorIdentityArtifact artifact = CreateValidArtifact() with { SchemaVersion = schemaVersion };

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.Validate(artifact, BaselineUtc);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.UnsupportedSchemaVersion);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(59)]
    [InlineData(61)]
    [InlineData(300)]
    public void Validate_RejectsInvalidRevocationMaxAgeSeconds(int revocationMaxAgeSeconds)
    {
        OperatorIdentityArtifact artifact = CreateValidArtifact() with { RevocationMaxAgeSeconds = revocationMaxAgeSeconds };

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.Validate(artifact, BaselineUtc);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidRevocationBound);
    }

    [Fact]
    public void Validate_RejectsExpiredAndFuturePublishedArtifacts()
    {
        OperatorIdentityArtifact expiredAtBoundary = CreateValidArtifact() with { ExpiresAtUtc = BaselineUtc };
        OperatorIdentityArtifact expiredPast = CreateValidArtifact() with { ExpiresAtUtc = BaselineUtc.AddSeconds(-1) };
        OperatorIdentityArtifact futurePublished = CreateValidArtifact() with
        {
            PublishedAtUtc = BaselineUtc.AddSeconds(1),
            ExpiresAtUtc = BaselineUtc.AddHours(1),
        };

        OperatorIdentityArtifactValidator.Validate(expiredAtBoundary, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactExpired);
        OperatorIdentityArtifactValidator.Validate(expiredPast, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactExpired);
        OperatorIdentityArtifactValidator.Validate(futurePublished, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactNotYetValid);
    }

    [Fact]
    public void Validate_RejectsMissingOrIncompleteReviewRecord()
    {
        OperatorIdentityArtifact nullReview = CreateValidArtifact() with { Review = null! };
        OperatorIdentityArtifact blankApprover = CreateValidArtifact() with
        {
            Review = new OperatorArtifactReviewRecord("CHG-1", "   ", BaselineUtc, "Summary"),
        };
        OperatorIdentityArtifact defaultTimestamp = CreateValidArtifact() with
        {
            Review = new OperatorArtifactReviewRecord("CHG-1", "reviewer-1", default, "Summary"),
        };

        OperatorIdentityArtifactValidator.Validate(nullReview, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
        OperatorIdentityArtifactValidator.Validate(blankApprover, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
        OperatorIdentityArtifactValidator.Validate(defaultTimestamp, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
    }

    [Fact]
    public void Validate_RejectsNonOperatorScopedWorkloadWithLifecycleOperations()
    {
        OperatorIdentityArtifact artifact = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry(
                    "memories-gateway",
                    "system:memories-gateway",
                    false,
                    [OperatorLifecycleOperation.TenantDeletion]),
            ]);

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            OperatorIdentityArtifactValidator.Validate(artifact, BaselineUtc);

        result.Succeeded.ShouldBeFalse();
        result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
    }

    [Fact]
    public void Validate_RejectsNonOperatorScopedHumanEntryAndInvalidSystemPrefix()
    {
        OperatorIdentityArtifact nonOperatorHuman = CreateValidArtifact(
            humanOperators:
            [
                new OperatorHumanPrincipalEntry("https://idp.hexalith.example", "ops-1", "system:op-1", false, []),
            ]);
        OperatorIdentityArtifact missingPrefix = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry("worker-1", "worker-1", false, []),
            ]);
        OperatorIdentityArtifact barePrefix = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry("worker-1", "system:", false, []),
            ]);

        OperatorIdentityArtifactValidator.Validate(nonOperatorHuman, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        OperatorIdentityArtifactValidator.Validate(missingPrefix, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        OperatorIdentityArtifactValidator.Validate(barePrefix, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
    }

    [Fact]
    public void Validate_RejectsWildcardsAcrossIdentitiesPrincipalsAndRoutes()
    {
        OperatorIdentityArtifact[] wildcardCases =
        [
            CreateValidArtifact(workloads: [new OperatorWorkloadEntry("worker-*", "system:worker", false, [])]),
            CreateValidArtifact(workloads: [new OperatorWorkloadEntry("worker-1", "system:*", false, [])]),
            CreateValidArtifact(humanOperators: [new OperatorHumanPrincipalEntry("https://idp.*", "ops-1", "system:op-1", true, [])]),
            CreateValidArtifact(humanOperators: [new OperatorHumanPrincipalEntry("https://idp.example", "*", "system:op-1", true, [])]),
            CreateValidArtifact(channelRoutes: [new PubSubChannelRouteEntry("*", "topic-1", "pub-1", "tenant-1")]),
            CreateValidArtifact(channelRoutes: [new PubSubChannelRouteEntry("pubsub", "topic-*", "pub-1", "tenant-1")]),
            CreateValidArtifact(channelRoutes: [new PubSubChannelRouteEntry("pubsub", "topic-1", "*", "tenant-1")]),
            CreateValidArtifact(channelRoutes: [new PubSubChannelRouteEntry("pubsub", "topic-1", "pub-1", "tenant-*")]),
        ];

        foreach (OperatorIdentityArtifact invalidArtifact in wildcardCases)
        {
            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
                OperatorIdentityArtifactValidator.Validate(invalidArtifact, BaselineUtc);

            result.Succeeded.ShouldBeFalse();
            result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);
        }
    }

    [Fact]
    public void Validate_RejectsDuplicateOrAmbiguousMappings()
    {
        OperatorIdentityArtifact[] duplicateCases =
        [
            CreateValidArtifact(
                workloads:
                [
                    new OperatorWorkloadEntry("worker-1", "system:worker-1", false, []),
                    new OperatorWorkloadEntry("worker-1", "system:worker-2", false, []),
                ]),
            CreateValidArtifact(
                workloads:
                [
                    new OperatorWorkloadEntry("worker-1", "system:shared", false, []),
                    new OperatorWorkloadEntry("worker-2", "system:shared", false, []),
                ]),
            CreateValidArtifact(
                workloads: [new OperatorWorkloadEntry("worker-1", "system:shared", false, [])],
                humanOperators: [new OperatorHumanPrincipalEntry("https://idp.example", "ops-1", "system:shared", true, [])]),
            CreateValidArtifact(
                humanOperators:
                [
                    new OperatorHumanPrincipalEntry("https://idp.example", "ops-1", "system:op-1", true, []),
                    new OperatorHumanPrincipalEntry("https://idp.example", "ops-1", "system:op-2", true, []),
                ]),
            CreateValidArtifact(
                channelRoutes:
                [
                    new PubSubChannelRouteEntry("pubsub", "events", "eventstore", "tenant-a"),
                    new PubSubChannelRouteEntry("pubsub", "events", "eventstore", "tenant-b"),
                ]),
            CreateValidArtifact(
                workloads:
                [
                    new OperatorWorkloadEntry(
                        "worker-1",
                        "system:worker-1",
                        true,
                        [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.TenantProvisioning]),
                ]),
        ];

        foreach (OperatorIdentityArtifact duplicateArtifact in duplicateCases)
        {
            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
                OperatorIdentityArtifactValidator.Validate(duplicateArtifact, BaselineUtc);

            result.Succeeded.ShouldBeFalse();
            result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.AmbiguousMapping);
        }
    }

    [Fact]
    public void ValidateOptions_AcceptsDefaultsAndRejectsInvalidSecretStoreOrKeys()
    {
        var validator = new ValidateOperatorIdentityArtifactOptions();

        validator.Validate(null, new OperatorIdentityArtifactOptions()).Succeeded.ShouldBeTrue();
        validator.Validate(null, new OperatorIdentityArtifactOptions { SecretStoreName = " " }).Failed.ShouldBeTrue();
        validator.Validate(null, new OperatorIdentityArtifactOptions { ArtifactSecretKey = "artifact*" }).Failed.ShouldBeTrue();
        validator.Validate(null, new OperatorIdentityArtifactOptions { WriterIdentitySecretKey = " writer " }).Failed.ShouldBeTrue();
        validator.Validate(
            null,
            new OperatorIdentityArtifactOptions
            {
                ArtifactSecretKey = "same-key",
                WriterIdentitySecretKey = "same-key",
            }).Failed.ShouldBeTrue();
    }

    [Fact]
    public void ValidateAndParseAndValidate_DefensivelyCopyCollectionsIntoImmutableSnapshot()
    {
        var workloadOps = new List<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantProvisioning };
        var humanOps = new List<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeactivation };
        var workloads = new List<OperatorWorkloadEntry>
        {
            new("memories-lifecycle-worker", "system:memories-lifecycle", true, workloadOps),
        };
        var humans = new List<OperatorHumanPrincipalEntry>
        {
            new("https://idp.hexalith.example", "ops-alice", "system:operator-alice", true, humanOps),
        };
        var routes = new List<PubSubChannelRouteEntry>
        {
            new("pubsub-events", "memories.events.acme", "eventstore-app", "tenant-acme"),
        };

        OperatorIdentityArtifact artifact = CreateValidArtifact(
            workloads: workloads,
            humanOperators: humans,
            channelRoutes: routes);

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> validated =
            OperatorIdentityArtifactValidator.Validate(artifact, BaselineUtc);
        validated.Succeeded.ShouldBeTrue();
        validated.Value.ShouldNotBeNull();

        // Mutate every caller-owned list after validation.
        workloadOps.Add(OperatorLifecycleOperation.TenantErasure);
        humanOps.Add(OperatorLifecycleOperation.TenantDeletion);
        workloads.Add(new OperatorWorkloadEntry("rogue-*", "system:rogue", true, [OperatorLifecycleOperation.TenantErasure]));
        humans.Add(new OperatorHumanPrincipalEntry("https://idp.hexalith.example", "ops-rogue", "system:ops-rogue", true, []));
        routes.Add(new PubSubChannelRouteEntry("pubsub-events", "*", "rogue", "tenant-other"));

        validated.Value.Source.Workloads.ShouldBeOfType<ImmutableArray<OperatorWorkloadEntry>>();
        validated.Value.Source.HumanOperators.ShouldBeOfType<ImmutableArray<OperatorHumanPrincipalEntry>>();
        validated.Value.Source.ChannelRoutes.ShouldBeOfType<ImmutableArray<PubSubChannelRouteEntry>>();
        validated.Value.Source.Workloads.Count.ShouldBe(1);
        validated.Value.Source.Workloads[0].AllowedLifecycleOperations.ShouldBeOfType<ImmutableArray<OperatorLifecycleOperation>>();
        validated.Value.Source.Workloads[0].AllowedLifecycleOperations.ShouldBe([OperatorLifecycleOperation.TenantProvisioning]);
        validated.Value.Source.HumanOperators.Count.ShouldBe(1);
        validated.Value.Source.HumanOperators[0].AllowedLifecycleOperations.ShouldBeOfType<ImmutableArray<OperatorLifecycleOperation>>();
        validated.Value.Source.HumanOperators[0].AllowedLifecycleOperations.ShouldBe([OperatorLifecycleOperation.TenantDeactivation]);
        validated.Value.Source.ChannelRoutes.Count.ShouldBe(1);

        // Deserialized snapshots also materialize immutable arrays rather than mutable List<T>.
        string json = OperatorIdentityArtifactJson.Serialize(validated.Value.Source);
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> parsed =
            OperatorIdentityArtifactValidator.ParseAndValidate(json, BaselineUtc);
        parsed.Succeeded.ShouldBeTrue();
        parsed.Value.ShouldNotBeNull();
        parsed.Value.Source.Workloads.ShouldBeOfType<ImmutableArray<OperatorWorkloadEntry>>();
        parsed.Value.Source.Workloads[0].AllowedLifecycleOperations.ShouldBeOfType<ImmutableArray<OperatorLifecycleOperation>>();
        parsed.Value.Source.HumanOperators.ShouldBeOfType<ImmutableArray<OperatorHumanPrincipalEntry>>();
        parsed.Value.Source.HumanOperators[0].AllowedLifecycleOperations.ShouldBeOfType<ImmutableArray<OperatorLifecycleOperation>>();
        parsed.Value.Source.ChannelRoutes.ShouldBeOfType<ImmutableArray<PubSubChannelRouteEntry>>();
    }

    internal static OperatorIdentityArtifact CreateValidArtifact(
        long revision = 1,
        DateTimeOffset? publishedAtUtc = null,
        DateTimeOffset? expiresAtUtc = null,
        OperatorPrincipalIdentity? publishedBy = null,
        OperatorArtifactReviewRecord? review = null,
        IReadOnlyList<OperatorWorkloadEntry>? workloads = null,
        IReadOnlyList<OperatorHumanPrincipalEntry>? humanOperators = null,
        IReadOnlyList<PubSubChannelRouteEntry>? channelRoutes = null)
    {
        DateTimeOffset published = publishedAtUtc ?? BaselineUtc.AddMinutes(-5);
        DateTimeOffset expires = expiresAtUtc ?? BaselineUtc.AddHours(1);
        return new OperatorIdentityArtifact(
            SchemaVersion: OperatorIdentityArtifact.SupportedSchemaVersion,
            Revision: revision,
            RevocationMaxAgeSeconds: OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds,
            PublishedAtUtc: published,
            ExpiresAtUtc: expires,
            PublishedBy: publishedBy ?? new OperatorPrincipalIdentity("https://idp.hexalith.example", "writer-1"),
            Review: review ?? new OperatorArtifactReviewRecord("CHG-3480", "sec-reviewer-1", published, "Initial AD-5 operator artifact"),
            Workloads: workloads ??
            [
                new OperatorWorkloadEntry(
                    "memories-lifecycle-worker",
                    "system:memories-lifecycle",
                    true,
                    [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.TenantVerification]),
                new OperatorWorkloadEntry(
                    "memories-gateway",
                    "system:memories-gateway",
                    false,
                    []),
            ],
            HumanOperators: humanOperators ??
            [
                new OperatorHumanPrincipalEntry(
                    "https://idp.hexalith.example",
                    "ops-alice",
                    "system:operator-alice",
                    true,
                    [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.TenantDeactivation]),
            ],
            ChannelRoutes: channelRoutes ??
            [
                new PubSubChannelRouteEntry("pubsub-events", "memories.events.acme", "eventstore-app", "tenant-acme"),
            ]);
    }
}
