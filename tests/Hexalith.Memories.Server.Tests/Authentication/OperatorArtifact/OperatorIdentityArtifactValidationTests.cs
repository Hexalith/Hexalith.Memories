// <copyright file="OperatorIdentityArtifactValidationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;

using System.Collections.Immutable;
using System.Text.Json;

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
        allOperations.Min().ShouldBe(OperatorLifecycleOperation.TenantProvisioning);
        ((int)OperatorLifecycleOperation.TenantProvisioning).ShouldBe(1);
        ((int)OperatorLifecycleOperation.RetentionAccounting).ShouldBe(11);
        Enum.IsDefined(default(OperatorLifecycleOperation)).ShouldBeFalse();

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
        result.Value.LoadedAtUtc.ShouldBe(BaselineUtc);
        result.Value.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));
        result.Value.TryGetWorkload("memories-lifecycle-worker", out WorkloadIdentityResolution? lifecycle).ShouldBeTrue();
        lifecycle.ShouldNotBeNull();
        lifecycle.CanonicalPrincipal.ShouldBe("system:memories-lifecycle");
        lifecycle.OperatorScoped.ShouldBeTrue();
        lifecycle.LoadedAtUtc.ShouldBe(BaselineUtc);
        lifecycle.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));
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
        human.LoadedAtUtc.ShouldBe(BaselineUtc);
        human.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));
        human.AllowsLifecycleOperation(OperatorLifecycleOperation.RetentionAccounting).ShouldBeTrue();
        human.AllowsLifecycleOperation(OperatorLifecycleOperation.TenantErasure).ShouldBeFalse();

        result.Value.TryGetChannelRoute(
            new PubSubChannelRouteKey("pubsub-events", "memories.events.t1", "eventstore-app"),
            out PubSubCandidateRouteResolution? route).ShouldBeTrue();
        route.ShouldNotBeNull();
        route.CandidateTenantId.ShouldBe("tenant-01");
        route.RevocationMaxAgeSeconds.ShouldBe(60);
        route.LoadedAtUtc.ShouldBe(BaselineUtc);
        route.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(60));

        // Null lookup keys fail closed without throwing.
        result.Value.TryGetWorkload(null, out _).ShouldBeFalse();
        result.Value.TryGetHumanOperator(null, out _).ShouldBeFalse();
        result.Value.TryGetChannelRoute(null, out _).ShouldBeFalse();

        // When ExpiresAtUtc is sooner than LoadedAtUtc + 60s, FreshUntilUtc clamps to ExpiresAtUtc.
        OperatorIdentityArtifact shortExpiry = CreateValidArtifact(
            publishedAtUtc: BaselineUtc.AddSeconds(-10),
            expiresAtUtc: BaselineUtc.AddSeconds(25));
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> shortValidated =
            OperatorIdentityArtifactValidator.Validate(shortExpiry, BaselineUtc);
        shortValidated.Succeeded.ShouldBeTrue();
        shortValidated.Value!.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(25));
        shortValidated.Value.TryGetWorkload("memories-lifecycle-worker", out WorkloadIdentityResolution? shortWorkload).ShouldBeTrue();
        shortWorkload!.FreshUntilUtc.ShouldBe(BaselineUtc.AddSeconds(25));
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
        Should.Throw<ArgumentNullException>(() => validator.Validate(null, null!));

        OperatorIdentityArtifactOptions[] invalidOptions =
        [
            new() { SecretStoreName = " " },
            new() { SecretStoreName = " operator-secrets " },
            new() { SecretStoreName = "operator secrets" },
            new() { SecretStoreName = "operator*" },
            new() { SecretStoreName = "operator/secrets" },
            new() { SecretStoreName = "operator\\secrets" },
            new() { SecretStoreName = "operator..secrets" },
            new() { SecretStoreName = "operator\nsecrets" },
            new() { SecretStoreName = "operator\0secrets" },
            new() { SecretStoreName = "operator\u202Esecrets" },
            new() { SecretStoreName = new string('a', ValidateOperatorIdentityArtifactOptions.MaxSecretIdentifierLength + 1) },
            new() { ArtifactSecretKey = " " },
            new() { ArtifactSecretKey = " artifact " },
            new() { ArtifactSecretKey = "artifact key" },
            new() { ArtifactSecretKey = "artifact*" },
            new() { ArtifactSecretKey = "path/artifact" },
            new() { ArtifactSecretKey = "path\\artifact" },
            new() { ArtifactSecretKey = "..artifact" },
            new() { ArtifactSecretKey = "artifact\r\nkey" },
            new() { WriterIdentitySecretKey = " " },
            new() { WriterIdentitySecretKey = " writer " },
            new() { WriterIdentitySecretKey = "writer*" },
            new() { WriterIdentitySecretKey = "writer/key" },
            new() { WriterIdentitySecretKey = "writer\\key" },
            new() { WriterIdentitySecretKey = "writer..key" },
            new() { WriterIdentitySecretKey = "writer\u200Bkey" },
            new() { ArtifactSecretKey = "same-key", WriterIdentitySecretKey = "same-key" },
            new() { ArtifactSecretKey = "Same-Key", WriterIdentitySecretKey = "same-key" },
        ];

        foreach (OperatorIdentityArtifactOptions candidate in invalidOptions)
        {
            validator.Validate(null, candidate).Failed.ShouldBeTrue();
            Should.Throw<OptionsValidationException>(() => ValidateOperatorIdentityArtifactOptions.ValidateOrThrow(candidate));
        }
    }

    [Fact]
    public void ParseAndValidate_RejectsStrictJsonViolationsOversizedPayloadsAndInvalidWriterConfigs()
    {
        string validJson = OperatorIdentityArtifactJson.Serialize(CreateValidArtifact());

        // Comments, trailing commas, omitted required property, explicit null property, null array element, oversized payload.
        string commentJson = "/* comment */" + validJson;
        string trailingCommaJson = validJson.Replace("]}", ",]}", StringComparison.Ordinal);
        string omittedRequiredJson = validJson.Replace("\"schemaVersion\":1,", string.Empty, StringComparison.Ordinal);
        string nullCollectionJson = validJson.Replace("\"workloads\":[", "\"workloads\":null,\"_unused\":[", StringComparison.Ordinal);
        string explicitNullReviewJson = validJson.Replace("\"review\":{", "\"review\":null,\"ignored\":{", StringComparison.Ordinal);
        string nullWorkloadElementJson = validJson.Replace("\"workloads\":[", "\"workloads\":[null,", StringComparison.Ordinal);
        string oversizedJson = validJson + new string(' ', OperatorIdentityArtifactJson.MaxArtifactJsonLength + 1);

        foreach (string malformed in new[]
        {
            commentJson,
            trailingCommaJson,
            omittedRequiredJson,
            nullCollectionJson,
            explicitNullReviewJson,
            nullWorkloadElementJson,
            oversizedJson,
        })
        {
            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
                OperatorIdentityArtifactValidator.ParseAndValidate(malformed, BaselineUtc);
            result.Succeeded.ShouldBeFalse();
            result.DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        }

        // Serializing an undefined enum (including default 0) fails closed.
        OperatorIdentityArtifact undefinedOpArtifact = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry("worker-1", "system:worker-1", true, [(OperatorLifecycleOperation)999]),
            ]);
        Should.Throw<JsonException>(() => OperatorIdentityArtifactJson.Serialize(undefinedOpArtifact));

        OperatorIdentityArtifact defaultOpArtifact = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry("worker-1", "system:worker-1", true, [default]),
            ]);
        Should.Throw<JsonException>(() => OperatorIdentityArtifactJson.Serialize(defaultOpArtifact));

        // Strict writer config deserialization and validation.
        string validWriterJson = OperatorIdentityArtifactJson.SerializeWriterConfig(
            new OperatorArtifactWriterConfig("https://idp.hexalith.example", "platform-writer-1"));
        OperatorIdentityArtifactJson.TryDeserializeWriterConfig(validWriterJson, out OperatorArtifactWriterConfig? parsedWriter)
            .ShouldBeTrue();
        OperatorIdentityArtifactValidator.IsValidWriterConfig(parsedWriter).ShouldBeTrue();

        string oversizedWriterJson = validWriterJson + new string(' ', OperatorIdentityArtifactJson.MaxWriterConfigJsonLength + 1);
        foreach (string badWriterJson in new[]
        {
            string.Empty,
            "   ",
            "null",
            "{}",
            "/* comment */" + validWriterJson,
            validWriterJson[..^1] + ",\"extra\":\"x\"}",
            validWriterJson.Replace("\"issuer\":", "\"Issuer\":", StringComparison.Ordinal),
            oversizedWriterJson,
        })
        {
            OperatorIdentityArtifactJson.TryDeserializeWriterConfig(badWriterJson, out _).ShouldBeFalse();
        }

        OperatorIdentityArtifactValidator.IsValidWriterConfig(null).ShouldBeFalse();
        OperatorIdentityArtifactValidator.IsValidWriterConfig(new OperatorArtifactWriterConfig("https://idp.*", "writer-1")).ShouldBeFalse();
        OperatorIdentityArtifactValidator.IsValidWriterConfig(new OperatorArtifactWriterConfig(" https://idp.example ", "writer-1")).ShouldBeFalse();
        OperatorIdentityArtifactValidator.IsValidWriterConfig(new OperatorArtifactWriterConfig("https://idp.example", "writer\u202E1")).ShouldBeFalse();
    }

    [Fact]
    public void Validate_RejectsStructuralInvariantsInvisibleUnicodeReservedTenantsAndTemporalReviewViolations()
    {
        OperatorIdentityArtifactValidator.Validate(null, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);

        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact(revision: 0), BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact(revision: -3), BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);

        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact() with { PublishedAtUtc = default }, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact() with { ExpiresAtUtc = default }, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(publishedAtUtc: BaselineUtc.AddMinutes(-1), expiresAtUtc: BaselineUtc.AddMinutes(-1)),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);

        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact() with { PublishedBy = null! }, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(publishedBy: new OperatorPrincipalIdentity("https://idp.*", "writer-1")),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.WildcardNotAllowed);

        // Review record temporal bounds & character sanitization (spaces allowed in Summary, rejected in ChangeId/ApprovedBy).
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(review: new OperatorArtifactReviewRecord("CHG 1", "reviewer-1", BaselineUtc.AddMinutes(-5), "Valid summary")),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(review: new OperatorArtifactReviewRecord("CHG-1", "reviewer 1", BaselineUtc.AddMinutes(-5), "Valid summary")),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(review: new OperatorArtifactReviewRecord("CHG-1", "reviewer-1", BaselineUtc.AddMinutes(-5), "Bad\nsummary")),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(review: new OperatorArtifactReviewRecord("CHG-1", "reviewer-1", BaselineUtc.AddMinutes(-5), "Bad\u202Esummary")),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(
                    publishedAtUtc: BaselineUtc.AddMinutes(-5),
                    review: new OperatorArtifactReviewRecord("CHG-1", "reviewer-1", BaselineUtc.AddMinutes(-1), "Approved after publish")),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(
                    publishedAtUtc: BaselineUtc,
                    review: new OperatorArtifactReviewRecord("CHG-1", "reviewer-1", BaselineUtc.AddSeconds(1), "Approved in future")),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.MissingReviewRecord);

        // Null collections, null elements, undefined lifecycle ops, duplicate human op, duplicate human canonical principal.
        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact() with { Workloads = null! }, BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact(workloads: [null!]), BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact(humanOperators: [null!]), BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact(channelRoutes: [null!]), BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(workloads: [new OperatorWorkloadEntry("worker-1", "system:worker-1", true, null!)]),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(workloads: [new OperatorWorkloadEntry("worker-1", "system:worker-1", true, [default])]),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.ArtifactMalformed);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(humanOperators:
                [
                    new OperatorHumanPrincipalEntry("https://idp.example", "ops-1", "system:ops-1", true,
                        [OperatorLifecycleOperation.TenantVerification, OperatorLifecycleOperation.TenantVerification]),
                ]),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.AmbiguousMapping);
        OperatorIdentityArtifactValidator.Validate(
                CreateValidArtifact(humanOperators:
                [
                    new OperatorHumanPrincipalEntry("https://idp.example", "ops-1", "system:shared-op", true, []),
                    new OperatorHumanPrincipalEntry("https://idp.example", "ops-2", "system:shared-op", true, []),
                ]),
                BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.AmbiguousMapping);

        // Control chars, BiDi/Format chars, U+2028/U+2029, unpaired surrogates, untrimmed & internal whitespace in identifiers.
        foreach (string badId in new[]
        {
            " worker-1",
            "worker-1 ",
            "worker 1",
            "worker\t1",
            "worker\r1",
            "worker\n1",
            "worker\01",
            "worker\u202E1",
            "worker\u200B1",
            "worker\uFEFF1",
            "worker\u20281",
            "worker\u20291",
            "worker\uD8001",
            new string('w', OperatorIdentityArtifactValidator.MaxIdentifierLength + 1),
        })
        {
            OperatorIdentityArtifactValidator.Validate(
                    CreateValidArtifact(workloads: [new OperatorWorkloadEntry(badId, "system:worker-1", false, [])]),
                    BaselineUtc)
                .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        }

        // Collection size cap enforcement.
        List<OperatorWorkloadEntry> oversizedWorkloads = Enumerable.Range(0, OperatorIdentityArtifactValidator.MaxWorkloads + 1)
            .Select(i => new OperatorWorkloadEntry($"worker-{i}", $"system:worker-{i}", false, []))
            .ToList();
        OperatorIdentityArtifactValidator.Validate(CreateValidArtifact(workloads: oversizedWorkloads), BaselineUtc)
            .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);

        // CandidateTenantId syntax and reserved platform name/prefix checks (F11 Option B).
        foreach (string badTenantId in new[]
        {
            "tenant/slash",
            "tenant.dot",
            "tenant:colon",
            new string('t', 129),
            "memories-platform",
            "memories-tenants",
            "memories-cases",
            "memories-memory-units",
            "memories-custom",
            "system-internal",
            "operator-admin",
            "dapr-system",
            "kube-system",
        })
        {
            OperatorIdentityArtifactValidator.Validate(
                    CreateValidArtifact(channelRoutes: [new PubSubChannelRouteEntry("pubsub", "topic-1", "pub-1", badTenantId)]),
                    BaselineUtc)
                .DiagnosticCode.ShouldBe(OperatorArtifactDiagnosticCode.InvalidArtifact);
        }
    }

    [Fact]
    public void Validate_AllowsSameSubjectAcrossDistinctIssuersAndDistinctSubscribingComponents()
    {
        OperatorIdentityArtifact artifact = CreateValidArtifact(
            humanOperators:
            [
                new OperatorHumanPrincipalEntry("https://idp-a.hexalith.example", "ops-alice", "system:ops-alice-a", true, [OperatorLifecycleOperation.TenantProvisioning]),
                new OperatorHumanPrincipalEntry("https://idp-b.hexalith.example", "ops-alice", "system:ops-alice-b", true, [OperatorLifecycleOperation.TenantVerification]),
            ],
            channelRoutes:
            [
                new PubSubChannelRouteEntry("pubsub-a", "memories.events", "eventstore-app", "tenant-a"),
                new PubSubChannelRouteEntry("pubsub-b", "memories.events", "eventstore-app", "tenant-b"),
            ]);

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> validated =
            OperatorIdentityArtifactValidator.Validate(artifact, BaselineUtc);

        validated.Succeeded.ShouldBeTrue();
        validated.Value.ShouldNotBeNull();
        validated.Value.TryGetHumanOperator(
            new OperatorPrincipalIdentity("https://idp-a.hexalith.example", "ops-alice"),
            out HumanOperatorResolution? humanA).ShouldBeTrue();
        validated.Value.TryGetHumanOperator(
            new OperatorPrincipalIdentity("https://idp-b.hexalith.example", "ops-alice"),
            out HumanOperatorResolution? humanB).ShouldBeTrue();
        humanA!.CanonicalPrincipal.ShouldBe("system:ops-alice-a");
        humanB!.CanonicalPrincipal.ShouldBe("system:ops-alice-b");

        validated.Value.TryGetChannelRoute(
            new PubSubChannelRouteKey("pubsub-a", "memories.events", "eventstore-app"),
            out PubSubCandidateRouteResolution? routeA).ShouldBeTrue();
        validated.Value.TryGetChannelRoute(
            new PubSubChannelRouteKey("pubsub-b", "memories.events", "eventstore-app"),
            out PubSubCandidateRouteResolution? routeB).ShouldBeTrue();
        routeA!.CandidateTenantId.ShouldBe("tenant-a");
        routeB!.CandidateTenantId.ShouldBe("tenant-b");
    }

    [Fact]
    public void DiagnosticResultFactoriesDisplayKeysAndChangeSummary_EnforceDefinedCodesEscapingAndImmutability()
    {
        // F14: Result factories reject None and undefined diagnostic codes.
        Should.Throw<ArgumentException>(() => OperatorArtifactLookupResult<string>.Failure(OperatorArtifactDiagnosticCode.None, "msg"));
        Should.Throw<ArgumentException>(() => OperatorArtifactLookupResult<string>.Failure((OperatorArtifactDiagnosticCode)999, "msg"));
        Should.Throw<ArgumentException>(() => OperatorArtifactStoreWriteResult.Failure(OperatorArtifactDiagnosticCode.None, "msg"));
        Should.Throw<ArgumentException>(() => OperatorArtifactStoreWriteResult.Failure((OperatorArtifactDiagnosticCode)999, "msg"));
        Should.Throw<ArgumentException>(() => OperatorArtifactPublishResult.Failure(OperatorArtifactDiagnosticCode.None, "msg"));
        Should.Throw<ArgumentException>(() => OperatorArtifactPublishResult.Failure((OperatorArtifactDiagnosticCode)999, "msg"));

        // F13: Delimiter escaping in ToDisplayKey prevents key collisions.
        var idWithDelimiter = new OperatorPrincipalIdentity("https://idp.example/a|b%1", "sub|c");
        idWithDelimiter.ToDisplayKey().ShouldBe("https://idp.example/a%7Cb%251|sub%7Cc");
        var idOtherSplit = new OperatorPrincipalIdentity("https://idp.example/a", "b%1|sub|c");
        idWithDelimiter.ToDisplayKey().ShouldNotBe(idOtherSplit.ToDisplayKey());

        var routeWithSlash = new PubSubChannelRouteKey("pubsub/a%1", "topic/b", "pub/c");
        routeWithSlash.ToDisplayKey().ShouldBe("pubsub%2Fa%251/topic%2Fb/pub%2Fc");
        var routeOtherSplit = new PubSubChannelRouteKey("pubsub", "a%1/topic", "b/pub/c");
        routeWithSlash.ToDisplayKey().ShouldNotBe(routeOtherSplit.ToDisplayKey());

        // F13 / C2-F17: ChangeSummary returns ImmutableArray, handles null next collections, reordered ops, principal/scope-only edits, and ordinal sort.
        OperatorIdentityArtifact previous = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry("w-reordered", "system:w-reordered", true,
                    [OperatorLifecycleOperation.TenantProvisioning, OperatorLifecycleOperation.TenantVerification]),
                new OperatorWorkloadEntry("w-principal", "system:w-old", false, []),
                new OperatorWorkloadEntry("w-scope", "system:w-scope", false, []),
            ],
            humanOperators: [],
            channelRoutes: []);
        OperatorIdentityArtifact next = CreateValidArtifact(
            workloads:
            [
                new OperatorWorkloadEntry("w-z-added", "system:w-z", false, []),
                new OperatorWorkloadEntry("w-a-added", "system:w-a", false, []),
                new OperatorWorkloadEntry("w-reordered", "system:w-reordered", true,
                    [OperatorLifecycleOperation.TenantVerification, OperatorLifecycleOperation.TenantProvisioning]),
                new OperatorWorkloadEntry("w-principal", "system:w-new", false, []),
                new OperatorWorkloadEntry("w-scope", "system:w-scope", true, []),
            ],
            humanOperators: [],
            channelRoutes: []);

        OperatorArtifactChangeSummary summary = OperatorArtifactChangeSummary.Compute(previous, next);
        summary.AddedWorkloads.ShouldBeOfType<ImmutableArray<string>>();
        summary.RemovedWorkloads.ShouldBeOfType<ImmutableArray<string>>();
        summary.ModifiedWorkloads.ShouldBeOfType<ImmutableArray<string>>();
        summary.AddedWorkloads.ShouldBe(["w-a-added", "w-z-added"]);
        summary.ModifiedWorkloads.ShouldBe(["w-principal", "w-scope"]);
        summary.ModifiedWorkloads.ShouldNotContain("w-reordered");

        OperatorIdentityArtifact nullNextCollections = CreateValidArtifact() with
        {
            Workloads = null!,
            HumanOperators = null!,
            ChannelRoutes = null!,
        };
        OperatorArtifactChangeSummary nullNextSummary = OperatorArtifactChangeSummary.Compute(previous, nullNextCollections);
        nullNextSummary.RemovedWorkloads.ShouldBe(["w-principal", "w-reordered", "w-scope"]);
        nullNextSummary.AddedWorkloads.ShouldBeEmpty();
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
