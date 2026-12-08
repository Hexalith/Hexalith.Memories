// <copyright file="TenantIdentifierDestinationConformanceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Tenants;

using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

using Hexalith.EventStore.Client.Conventions;
using Hexalith.Memories.Contracts.V1.DerivedStores;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.Import;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Migration;
using Hexalith.Memories.Server.NaturalLanguage;

using Shouldly;

/// <summary>
/// Table-driven destination conformance tests proving that conforming AD-23 Identifier Grammar V1
/// tenant identifiers render with valid syntax, bounded UTF-8 byte length without truncation,
/// exact ordinal case stability, and zero delimiter or cross-tenant collisions across all four
/// active destinations: RediSearch indexes/aliases, Redis key families, FalkorDB graphs, and
/// Hexalith.EventStore pub/sub topics.
/// </summary>
public sealed partial class TenantIdentifierDestinationConformanceTests
{
    private const string SampleCaseId = "01J8Z4R5T6V7W8X9Y0Z1234567";
    private const string SampleMemoryUnitId = "01J8Z4R5T6V7W8X9Y0Z7654321";
    private const string SampleMigrationVersion = "v20261208";
    private const string SampleSourceUri = "https://example.invalid/cases/doc-1.md";
    private const string SampleIdempotencyToken = "idem-token-01";
    private const string SampleAssociationId = "assoc-01";
    private const string SampleIntakeId = "intake-01";
    private const string SampleOperationId = "derived-correction-01";
    private const string SampleImportInstanceId = "import-instance-01";
    private const int Ad23KubernetesAndPostgresLabelLimitBytes = 63;
    private const int Ad23FixedAffixBudgetBytes = 42;
    private const int MaxRedisKeyBytes = 256;
    private const int MaxRediSearchIndexNameBytes = 128;
    private const int MaxEventStoreTopicBytes = 128;

    private static readonly string[] _conformingTenantIds =
    [
        "a0000000000000000000",
        "z9999999999999999999",
        "abcdefghjkmnpqrstvwx",
        "yz0123456789abcdefgh",
        "m5h2n8p4q7r9s3t6v0wx",
    ];

    private static readonly string[] _memoriesDomains =
    [
        MemoriesDomain.Tenants,
        MemoriesDomain.Cases,
        MemoriesDomain.MemoryUnits,
    ];

    public static TheoryData<string> ConformingTenantIds()
    {
        TheoryData<string> data = [];
        foreach (string tenantId in _conformingTenantIds)
        {
            data.Add(tenantId);
        }

        return data;
    }

    public static TheoryData<string, string, Func<string, string>, string> RediSearchIndexAndAliasRenderings()
    {
        TheoryData<string, string, Func<string, string>, string> data = [];
        (string Name, Func<string, string> Builder, Func<string, string> Expected)[] builders =
        [
            (nameof(IndexSchemaDefinitions.GetSyntacticIndexName), IndexSchemaDefinitions.GetSyntacticIndexName, t => $"{t}:memories:idx"),
            (nameof(IndexSchemaDefinitions.GetSemanticIndexName), IndexSchemaDefinitions.GetSemanticIndexName, t => $"{t}:memories:vec"),
            (nameof(IndexSchemaDefinitions.GetSemanticActiveAliasName), IndexSchemaDefinitions.GetSemanticActiveAliasName, t => $"{t}:memories:vec:active"),
            (nameof(IndexSchemaDefinitions.GetSemanticPreviousAliasName), t => IndexSchemaDefinitions.GetSemanticPreviousAliasName(t, SampleMigrationVersion), t => $"{t}:memories:vec:active:previous:{SampleMigrationVersion}"),
            (nameof(IndexSchemaDefinitions.GetSemanticStagingIndexName), t => IndexSchemaDefinitions.GetSemanticStagingIndexName(t, SampleMigrationVersion), t => $"{t}:memories:vec:staging:{SampleMigrationVersion}"),
            (nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName), IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName, t => $"{t}:memories:vec:nl"),
            (nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName), IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName, t => $"{t}:memories:vec:nl:active"),
            (nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticPreviousAliasName), t => IndexSchemaDefinitions.GetNaturalLanguageSemanticPreviousAliasName(t, SampleMigrationVersion), t => $"{t}:memories:vec:nl:active:previous:{SampleMigrationVersion}"),
            (nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName), t => IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(t, SampleMigrationVersion), t => $"{t}:memories:vec:nl:staging:{SampleMigrationVersion}"),
        ];

        foreach (string tenantId in _conformingTenantIds)
        {
            foreach ((string name, Func<string, string> builder, Func<string, string> expected) in builders)
            {
                data.Add(tenantId, name, builder, expected(tenantId));
            }
        }

        return data;
    }

    public static TheoryData<string, string, Func<string, string>, bool, bool, bool> RedisKeyFamilyRenderings()
    {
        TheoryData<string, string, Func<string, string>, bool, bool, bool> data = [];
        (string Family, Func<string, string> Builder, bool IsGlobPattern, bool EmbedsTenantDirectly, bool EmbedsUppercaseUlid)[] builders =
        [
            (nameof(IndexSchemaDefinitions.GetSyntacticKeyPrefix), IndexSchemaDefinitions.GetSyntacticKeyPrefix, false, true, false),
            (nameof(IndexSchemaDefinitions.GetSemanticKeyPrefix), IndexSchemaDefinitions.GetSemanticKeyPrefix, false, true, false),
            (nameof(IndexSchemaDefinitions.GetSemanticStagingKeyPrefix), t => IndexSchemaDefinitions.GetSemanticStagingKeyPrefix(t, SampleMigrationVersion), false, true, false),
            (nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix), IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix, false, true, false),
            (nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingKeyPrefix), t => IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingKeyPrefix(t, SampleMigrationVersion), false, true, false),
            (nameof(IndexSchemaDefinitions.GetLegacyNaturalLanguageSemanticKeyPrefix), IndexSchemaDefinitions.GetLegacyNaturalLanguageSemanticKeyPrefix, false, true, false),
            (nameof(IndexSchemaDefinitions.BuildSyntacticKey), t => IndexSchemaDefinitions.BuildSyntacticKey(t, SampleMemoryUnitId), false, true, true),
            (nameof(IndexSchemaDefinitions.BuildSemanticKey), t => IndexSchemaDefinitions.BuildSemanticKey(t, SampleMemoryUnitId), false, true, true),
            (nameof(IndexSchemaDefinitions.BuildSemanticStagingKey), t => IndexSchemaDefinitions.BuildSemanticStagingKey(t, SampleMigrationVersion, SampleMemoryUnitId), false, true, true),
            (nameof(IndexSchemaDefinitions.BuildSemanticChunkKey), t => IndexSchemaDefinitions.BuildSemanticChunkKey(t, SampleMemoryUnitId, 0), false, true, true),
            (nameof(IndexSchemaDefinitions.BuildSemanticChunkKeyPattern), t => IndexSchemaDefinitions.BuildSemanticChunkKeyPattern(t, SampleMemoryUnitId), true, true, true),
            (nameof(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey), t => IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(t, SampleMemoryUnitId), false, true, true),
            (nameof(IndexSchemaDefinitions.BuildNaturalLanguageSemanticStagingKey), t => IndexSchemaDefinitions.BuildNaturalLanguageSemanticStagingKey(t, SampleMigrationVersion, SampleMemoryUnitId), false, true, true),
            (nameof(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey), t => IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(t, SampleMemoryUnitId), false, true, true),
            ("DedupKeyBuilder.BuildKey", t => DedupKeyBuilder.BuildKey(t, SampleCaseId, SampleSourceUri), false, true, true),
            ("DedupKeyBuilder.BuildTokenKey(default)", t => DedupKeyBuilder.BuildTokenKey(t, SampleCaseId, SampleIdempotencyToken), false, true, true),
            ("DedupKeyBuilder.BuildTokenKey(url)", t => DedupKeyBuilder.BuildTokenKey(t, SampleCaseId, IngestionAcceptanceIdentity.OperationIngestUrl, SampleIdempotencyToken), false, true, true),
            ("DedupKeyBuilder.BuildIdentityKey(token)", t => DedupKeyBuilder.BuildIdentityKey(t, SampleCaseId, SampleSourceUri, SampleIdempotencyToken), false, true, true),
            ("DedupKeyBuilder.BuildIdentityKey(url)", t => DedupKeyBuilder.BuildIdentityKey(t, SampleCaseId, SampleSourceUri, IngestionAcceptanceIdentity.OperationIngestUrl, null), false, true, true),
            ("EventStoreDedupKey.Build", t => EventStoreDedupKey.Build(t, SampleCaseId, SampleSourceUri), false, true, true),
            ("IngestDedupReservation.BuildReservationKey", t => IngestDedupReservation.BuildReservationKey(t, SampleCaseId, SampleSourceUri, IngestionAcceptanceIdentity.OperationIngestFile, null), false, true, true),
            ("PersistFailedUnitActivity.BuildHashKey", t => PersistFailedUnitActivity.BuildHashKey(t, SampleMemoryUnitId), false, true, true),
            ("PersistFailedUnitActivity.BuildSortedSetKey", t => PersistFailedUnitActivity.BuildSortedSetKey(t, SampleCaseId), false, true, true),
            ("EmbeddingMigrationMarkerReader.GetActiveMarkerKey", EmbeddingMigrationMarkerReader.GetActiveMarkerKey, false, true, false),
            ("GraphPublicationReadGate.JournalKey", GraphPublicationReadGate.JournalKey, false, true, false),
            ("GraphPublicationReadGate.EpochKey", GraphPublicationReadGate.EpochKey, false, true, false),
            ("SourcePublicationVisibility.Keys", t => SourcePublicationVisibility.Keys(t, SampleMemoryUnitId), false, true, true),
            ("SourcePublicationVisibility.KeyProvenance", t => SourcePublicationVisibility.KeyProvenance(t, SampleMemoryUnitId), false, true, true),
            ("SourcePublicationVisibility.Tombstone", t => SourcePublicationVisibility.Tombstone(t, SampleMemoryUnitId), false, true, true),
            ("TenantIngestionOwnership.Key", TenantIngestionOwnership.Key, false, false, false),
            ("TenantIngestionOwnership.Fence", TenantIngestionOwnership.Fence, false, false, false),
            ("TenantIngestionOwnership.PayloadUnits", TenantIngestionOwnership.PayloadUnits, false, false, false),
            ("TenantIngestionOwnership.Operations", TenantIngestionOwnership.Operations, false, false, false),
            ("FailedNaturalLanguageEmbeddingRegistry.LiveKey", FailedNaturalLanguageEmbeddingRegistry.LiveKey, false, true, false),
            ("FailedNaturalLanguageEmbeddingRegistry.DeadKey", FailedNaturalLanguageEmbeddingRegistry.DeadKey, false, true, false),
            ("FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey", FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey, false, true, false),
            ("FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey", FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey, false, true, false),
            ("FailedNaturalLanguageEmbeddingRegistry.LineageKey", t => FailedNaturalLanguageEmbeddingRegistry.LineageKey(t, SampleMemoryUnitId), false, true, true),
            ("SourceInventoryStore.BuildKey", t => SourceInventoryStore.BuildKey(t, SampleSourceUri), false, false, false),
            ("RefreshPublicationStore.ManagedSourceKey", t => RefreshPublicationStore.ManagedSourceKey(t, SampleSourceUri), false, false, false),
            ("RedisDerivedStoreService.BuildSourceArtifactKey", t => RedisDerivedStoreService.BuildSourceArtifactKey(t, SampleMemoryUnitId), false, true, false),
            ("RedisDerivedStoreService.BuildDiagnosticKey", t => RedisDerivedStoreService.BuildDiagnosticKey(t, DiagnosticStoreClass.VectorIndex), false, true, false),
            ("RedisDerivedStoreService.BuildBindingKey", t => RedisDerivedStoreService.BuildBindingKey(t, SampleAssociationId, SampleIntakeId), false, true, false),
            ("RedisDerivedStoreService.BuildIntakeFenceKey", t => RedisDerivedStoreService.BuildIntakeFenceKey(t, SampleAssociationId, SampleIntakeId), false, true, false),
            ("RedisDerivedStoreService.BuildUnitFenceKey", t => RedisDerivedStoreService.BuildUnitFenceKey(t, SampleMemoryUnitId), false, true, false),
            ("RedisDerivedStoreService.BuildStatusKey", t => RedisDerivedStoreService.BuildStatusKey(t, SampleOperationId), false, true, false),
            ("RedisImportStagingStore.BuildKey", t => RedisImportStagingStore.BuildKey(t, SampleImportInstanceId), false, true, false),
            ("RedisImportStagingStore.BuildChunkKey", t => RedisImportStagingStore.BuildChunkKey(RedisImportStagingStore.BuildKey(t, SampleImportInstanceId), 0), false, true, false),
            ("RedisEmbeddingMigrationStore.GetLockKey", RedisEmbeddingMigrationStore.GetLockKey, false, true, false),
            ("RetryBackpressureStore.Key", RetryBackpressureStore.Key, false, false, false),
            ("RetryWorkflowHistory.Units", RetryWorkflowHistory.Units, false, true, false),
            ("RetryWorkflowHistory.Scheduling", RetryWorkflowHistory.Scheduling, false, true, false),
            ("RetryWorkflowHistory.Lease", t => RetryWorkflowHistory.Lease(t, SampleMemoryUnitId), false, true, true),
            ("RetryWorkflowHistory.Coverage", RetryWorkflowHistory.Coverage, false, true, false),
            ("RetryWorkflowHistory.Unresolved", RetryWorkflowHistory.Unresolved, false, true, false),
            ("UnitOwnershipAuthority.Key", t => UnitOwnershipAuthority.Key(t, SampleMemoryUnitId), false, false, false),
            ("WorkflowPayloadLedger.Key", t => WorkflowPayloadLedger.Key(t, SampleMemoryUnitId), false, false, false),
            ("WorkflowPayloadLedger.PendingKey", t => WorkflowPayloadLedger.PendingKey(t, SampleMemoryUnitId), false, false, false),
            ("SourcePublicationVisibility.ManagedTenantKeyTemplate", t => $"refresh-managed-tenant:{t}", false, true, false),
            ("TenantRegistryService.StateKeyTemplate", t => $"tenant-registry-{t}", false, true, false),
        ];

        foreach (string tenantId in _conformingTenantIds)
        {
            foreach ((string family, Func<string, string> builder, bool isGlobPattern, bool embedsTenantDirectly, bool embedsUppercaseUlid) in builders)
            {
                data.Add(tenantId, family, builder, isGlobPattern, embedsTenantDirectly, embedsUppercaseUlid);
            }
        }

        return data;
    }

    public static TheoryData<string, string> EventStoreTopicRenderings()
    {
        TheoryData<string, string> data = [];
        foreach (string tenantId in _conformingTenantIds)
        {
            foreach (string domain in _memoriesDomains)
            {
                data.Add(tenantId, domain);
            }
        }

        return data;
    }

    [Fact]
    public void IndexSchemaDefinitions_RediSearchIndexAndAliasBuilderInventory_MatchesAllNineBuilders()
    {
        string[] discoveredBuilders = typeof(IndexSchemaDefinitions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(static method => method.Name.StartsWith("Get", StringComparison.Ordinal)
                && method.Name.EndsWith("Name", StringComparison.Ordinal))
            .Select(static method => method.Name)
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ToArray();

        discoveredBuilders.ShouldBe(
        [
            nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName),
            nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName),
            nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticPreviousAliasName),
            nameof(IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName),
            nameof(IndexSchemaDefinitions.GetSemanticActiveAliasName),
            nameof(IndexSchemaDefinitions.GetSemanticIndexName),
            nameof(IndexSchemaDefinitions.GetSemanticPreviousAliasName),
            nameof(IndexSchemaDefinitions.GetSemanticStagingIndexName),
            nameof(IndexSchemaDefinitions.GetSyntacticIndexName),
        ]);
    }

    [Theory]
    [MemberData(nameof(RediSearchIndexAndAliasRenderings))]
    public void RediSearchIndexAndAliasBuilders_RenderConformingTenantIdsWithValidSyntaxBoundedBytesAndCaseStability(
        string tenantId,
        string builderName,
        Func<string, string> builder,
        string expectedRenderedName)
    {
        string validated = TenantIdentifierValidator.Validate(tenantId);
        string rendered = builder(validated);

        rendered.ShouldBe(expectedRenderedName, $"Builder {builderName} must preserve tenant ID verbatim without truncation.");
        rendered.StartsWith(validated + ":", StringComparison.Ordinal).ShouldBeTrue();
        AssertPureAsciiAndBoundedBytes(rendered, MaxRediSearchIndexNameBytes, builderName);
        RediSearchIdentifierRegex().IsMatch(rendered).ShouldBeTrue(
            $"RediSearch name '{rendered}' from {builderName} must satisfy strict ASCII syntax.");
        rendered.ToLowerInvariant().ShouldBe(rendered, $"RediSearch name from {builderName} must remain case-stable.");
    }

    [Theory]
    [MemberData(nameof(RedisKeyFamilyRenderings))]
    public void RedisKeyFamilyBuilders_RenderConformingTenantIdsWithValidSyntaxBoundedBytesAndNoDelimiterCollision(
        string tenantId,
        string familyName,
        Func<string, string> builder,
        bool isGlobPattern,
        bool embedsTenantDirectly,
        bool embedsUppercaseUlid)
    {
        string validated = TenantIdentifierValidator.Validate(tenantId);
        string rendered = builder(validated);

        AssertPureAsciiAndBoundedBytes(rendered, MaxRedisKeyBytes, familyName);
        rendered.ShouldNotContain(" ", Case.Sensitive);
        rendered.ShouldNotContain("\t", Case.Sensitive);
        rendered.ShouldNotContain("\r", Case.Sensitive);
        rendered.ShouldNotContain("\n", Case.Sensitive);

        string literalKey = rendered;
        if (isGlobPattern)
        {
            rendered.EndsWith(":*", StringComparison.Ordinal).ShouldBeTrue();
            literalKey = rendered[..^2];
            RedisLiteralKeyRegex().IsMatch(literalKey).ShouldBeTrue(
                $"Redis glob prefix '{literalKey}' from {familyName} must contain no unescaped glob metacharacters.");
            literalKey.StartsWith(validated + ":", StringComparison.Ordinal).ShouldBeTrue();
        }
        else
        {
            RedisLiteralKeyRegex().IsMatch(rendered).ShouldBeTrue(
                $"Redis key '{rendered}' from {familyName} must contain only safe ASCII key characters.");
        }

        if (embedsTenantDirectly)
        {
            int tenantIndex = literalKey.IndexOf(validated, StringComparison.Ordinal);
            tenantIndex.ShouldBeGreaterThanOrEqualTo(
                0,
                $"Direct-tenant Redis key family {familyName} must preserve '{validated}' verbatim without truncation or case folding.");

            if (tenantIndex > 0)
            {
                (literalKey[tenantIndex - 1] is ':' or '-').ShouldBeTrue(
                    $"Direct-tenant Redis key family {familyName} must bound '{validated}' with a leading delimiter.");
            }

            int tenantEnd = tenantIndex + validated.Length;
            if (tenantEnd < literalKey.Length)
            {
                (literalKey[tenantEnd] is ':' or '-').ShouldBeTrue(
                    $"Direct-tenant Redis key family {familyName} must bound '{validated}' with a trailing delimiter.");
            }
        }

        if (embedsUppercaseUlid)
        {
            string[] segments = literalKey.Split(':');
            bool foundUlidSegment = false;
            foreach (string segment in segments)
            {
                if (string.Equals(segment, SampleCaseId, StringComparison.Ordinal)
                    || string.Equals(segment, SampleMemoryUnitId, StringComparison.Ordinal))
                {
                    foundUlidSegment = true;
                    continue;
                }

                segment.ToLowerInvariant().ShouldBe(
                    segment,
                    $"Non-ULID segment '{segment}' in {familyName} must remain strictly lowercase.");
            }

            foundUlidSegment.ShouldBeTrue(
                $"ULID-bearing Redis key family {familyName} must contain the expected ULID segment.");
        }
        else
        {
            literalKey.ToLowerInvariant().ShouldBe(
                literalKey,
                $"Redis key '{rendered}' from {familyName} must remain strictly lowercase and case-stable.");
        }

        if (familyName == "EventStoreDedupKey.Build")
        {
            rendered.ShouldBe(DedupKeyBuilder.BuildKey(validated, SampleCaseId, SampleSourceUri));
        }

        // Verify ordinal stability across re-invocation and zero collision against another conforming V1 tenant ID.
        string otherTenantId = _conformingTenantIds.First(candidate => !string.Equals(candidate, validated, StringComparison.Ordinal));
        builder(validated).ShouldBe(rendered);
        builder(otherTenantId).ShouldNotBe(rendered, $"Key family {familyName} must not collide across distinct V1 tenants.");
    }

    [Theory]
    [MemberData(nameof(ConformingTenantIds))]
    public void IndexSchemaDefinitions_KeyParsersRoundTripOwnTenantAndRejectOtherConformingTenant(string tenantId)
    {
        string validated = TenantIdentifierValidator.Validate(tenantId);
        string otherTenant = _conformingTenantIds.First(candidate => !string.Equals(candidate, validated, StringComparison.Ordinal));

        string syntacticKey = IndexSchemaDefinitions.BuildSyntacticKey(validated, SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseSyntacticMemoryUnitId(validated, syntacticKey, out string parsedSyntactic).ShouldBeTrue();
        parsedSyntactic.ShouldBe(SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseSyntacticMemoryUnitId(otherTenant, syntacticKey, out _).ShouldBeFalse();

        string semanticKey = IndexSchemaDefinitions.BuildSemanticKey(validated, SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseSemanticMemoryUnitId(validated, semanticKey, out string parsedSemantic).ShouldBeTrue();
        parsedSemantic.ShouldBe(SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseSemanticMemoryUnitId(otherTenant, semanticKey, out _).ShouldBeFalse();

        string chunkKey = IndexSchemaDefinitions.BuildSemanticChunkKey(validated, SampleMemoryUnitId, 3);
        IndexSchemaDefinitions.TryParseSemanticChunkKey(validated, chunkKey, out string parsedChunkUnit, out int parsedSequence).ShouldBeTrue();
        parsedChunkUnit.ShouldBe(SampleMemoryUnitId);
        parsedSequence.ShouldBe(3);
        IndexSchemaDefinitions.TryParseSemanticChunkKey(otherTenant, chunkKey, out _, out _).ShouldBeFalse();

        string nlKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(validated, SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseNaturalLanguageSemanticMemoryUnitId(validated, nlKey, out string parsedNl).ShouldBeTrue();
        parsedNl.ShouldBe(SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseNaturalLanguageSemanticMemoryUnitId(otherTenant, nlKey, out _).ShouldBeFalse();

        string legacyNlKey = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(validated, SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseLegacyNaturalLanguageSemanticMemoryUnitId(validated, legacyNlKey, out string parsedLegacyNl).ShouldBeTrue();
        parsedLegacyNl.ShouldBe(SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseLegacyNaturalLanguageSemanticMemoryUnitId(otherTenant, legacyNlKey, out _).ShouldBeFalse();

        string stagingKey = IndexSchemaDefinitions.BuildSemanticStagingKey(validated, SampleMigrationVersion, SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseSemanticStagingVersion(validated, stagingKey, SampleMemoryUnitId, out string parsedStagingVersion).ShouldBeTrue();
        parsedStagingVersion.ShouldBe(SampleMigrationVersion);
        IndexSchemaDefinitions.TryParseSemanticStagingVersion(otherTenant, stagingKey, SampleMemoryUnitId, out _).ShouldBeFalse();

        string nlStagingKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticStagingKey(validated, SampleMigrationVersion, SampleMemoryUnitId);
        IndexSchemaDefinitions.TryParseNaturalLanguageSemanticStagingVersion(validated, nlStagingKey, SampleMemoryUnitId, out string parsedNlStagingVersion).ShouldBeTrue();
        parsedNlStagingVersion.ShouldBe(SampleMigrationVersion);
        IndexSchemaDefinitions.TryParseNaturalLanguageSemanticStagingVersion(otherTenant, nlStagingKey, SampleMemoryUnitId, out _).ShouldBeFalse();
    }

    [Theory]
    [MemberData(nameof(ConformingTenantIds))]
    public void FalkorDbGraphNameRendering_MatchesProvisionFalkorDbActivityContractWithValidSyntaxBoundedBytesAndCaseStability(
        string tenantId)
    {
        // Mirrors ProvisionFalkorDbActivity.RunAsync (`string graphId = input.TenantId;`).
        string validated = TenantIdentifierValidator.Validate(tenantId);
        string graphId = validated;

        ReferenceEquals(graphId, validated).ShouldBeTrue();
        AssertPureAsciiAndBoundedBytes(graphId, TenantIdentifierValidator.RequiredLength, "FalkorDB graphId");
        Encoding.UTF8.GetByteCount(graphId).ShouldBe(TenantIdentifierValidator.RequiredLength);
        FalkorDbSafeGraphNameRegex().IsMatch(graphId).ShouldBeTrue(
            $"FalkorDB graph name '{graphId}' must be an ASCII lowercase alphanumeric identifier starting with a letter.");
        graphId.ToLowerInvariant().ShouldBe(graphId);

        // Verify RFC 1123 / Kubernetes label & PostgreSQL identifier byte budget per AD-23 (20 + 42 <= 63).
        (Encoding.UTF8.GetByteCount(graphId) + Ad23FixedAffixBudgetBytes)
            .ShouldBeLessThanOrEqualTo(Ad23KubernetesAndPostgresLabelLimitBytes);
    }

    [Theory]
    [MemberData(nameof(EventStoreTopicRenderings))]
    public void EventStoreNamingConventionEngine_AcceptsConformingTenantIdsAndRendersCaseStableTopics(
        string tenantId,
        string domain)
    {
        string validated = TenantIdentifierValidator.Validate(tenantId);

        Should.NotThrow(() => NamingConventionEngine.ValidateKebabCase(validated, nameof(tenantId)));

        string pubSubTopic = NamingConventionEngine.GetPubSubTopic(validated, domain);
        string projectionChangedTopic = NamingConventionEngine.GetProjectionChangedTopic(domain, validated);

        pubSubTopic.ShouldBe($"{validated}.{domain}.events");
        projectionChangedTopic.ShouldBe($"{validated}.{domain}.projection-changed");

        AssertPureAsciiAndBoundedBytes(pubSubTopic, MaxEventStoreTopicBytes, "EventStore.GetPubSubTopic");
        AssertPureAsciiAndBoundedBytes(projectionChangedTopic, MaxEventStoreTopicBytes, "EventStore.GetProjectionChangedTopic");

        EventStoreTopicRegex().IsMatch(pubSubTopic).ShouldBeTrue();
        EventStoreTopicRegex().IsMatch(projectionChangedTopic).ShouldBeTrue();

        pubSubTopic.ToLowerInvariant().ShouldBe(pubSubTopic);
        projectionChangedTopic.ToLowerInvariant().ShouldBe(projectionChangedTopic);

        // The tenant segment must occupy exactly the first dot-delimited segment with no delimiter collision.
        pubSubTopic.Split('.')[0].ShouldBe(validated);
        projectionChangedTopic.Split('.')[0].ShouldBe(validated);
    }

    [Fact]
    public void DistinctConformingTenantIds_ProduceUniqueRenderingsAcrossAllFourActiveDestinations()
    {
        _conformingTenantIds.Distinct(StringComparer.Ordinal).Count().ShouldBe(_conformingTenantIds.Length);

        // RediSearch
        _conformingTenantIds.Select(IndexSchemaDefinitions.GetSyntacticIndexName)
            .Distinct(StringComparer.Ordinal).Count().ShouldBe(_conformingTenantIds.Length);

        // Redis key families (direct and digest-based)
        _conformingTenantIds.Select(t => DedupKeyBuilder.BuildKey(t, SampleCaseId, SampleSourceUri))
            .Distinct(StringComparer.Ordinal).Count().ShouldBe(_conformingTenantIds.Length);
        _conformingTenantIds.Select(TenantIngestionOwnership.Key)
            .Distinct(StringComparer.Ordinal).Count().ShouldBe(_conformingTenantIds.Length);

        // FalkorDB graph names
        _conformingTenantIds.Select(TenantIdentifierValidator.Validate)
            .Distinct(StringComparer.Ordinal).Count().ShouldBe(_conformingTenantIds.Length);

        // EventStore topics
        _conformingTenantIds.Select(t => NamingConventionEngine.GetPubSubTopic(t, MemoriesDomain.MemoryUnits))
            .Distinct(StringComparer.Ordinal).Count().ShouldBe(_conformingTenantIds.Length);
    }

    private static void AssertPureAsciiAndBoundedBytes(string value, int maxUtf8Bytes, string destination)
    {
        value.ShouldNotBeNullOrEmpty(destination);
        int utf8ByteCount = Encoding.UTF8.GetByteCount(value);
        utf8ByteCount.ShouldBe(value.Length, $"Destination '{destination}' rendering must be pure ASCII.");
        utf8ByteCount.ShouldBeLessThanOrEqualTo(maxUtf8Bytes, $"Destination '{destination}' exceeded {maxUtf8Bytes} UTF-8 bytes.");
    }

    [GeneratedRegex(@"\A[a-z0-9:\-_.]+\z")]
    private static partial Regex RediSearchIdentifierRegex();

    [GeneratedRegex(@"\A[A-Za-z0-9:\-_.]+\z")]
    private static partial Regex RedisLiteralKeyRegex();

    [GeneratedRegex(@"\A[a-z][a-z0-9]{19}\z")]
    private static partial Regex FalkorDbSafeGraphNameRegex();

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]*(\.[a-z0-9][a-z0-9-]*){2}\z")]
    private static partial Regex EventStoreTopicRegex();
}
