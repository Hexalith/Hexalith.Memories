// <copyright file="ConsistencyAdapterSubstitutionContractTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Consistency;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Adapters.FalkorDb;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Story 34.37 AC2 contract tests proving that substituting provider-neutral consistency adapters
/// keeps tenant validation, GUID fallback, projection-fence refusal, and repair semantics identical.
/// </summary>
public sealed class ConsistencyAdapterSubstitutionContractTests
{
    private const string TenantId = "tenant-alpha";
    private const string UnitId = "01HM5Q9WXGK6T8Q4Z5Y6V7W8X9";

    [Fact]
    public async Task ConsistencyInspectionService_SubstitutedAdapters_PreserveTenantGuardAndInspectionDetails()
    {
        IConsistencyDocumentStoreAdapter docs = Substitute.For<IConsistencyDocumentStoreAdapter>();
        IConsistencyGraphStoreAdapter graph = Substitute.For<IConsistencyGraphStoreAdapter>();
        ConsistencyInspectionService service = new(docs, graph, NullLogger<ConsistencyInspectionService>.Instance);

        await Should.ThrowAsync<ArgumentException>(() => service.InspectAsync("INVALID TENANT!", UnitId, CancellationToken.None));
        await docs.DidNotReceive().GetSyntacticHashAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await graph.DidNotReceive().ProbeMemoryUnitAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());

        docs.GetSyntacticHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyHashSnapshot(
                IndexSchemaDefinitions.BuildSyntacticKey(TenantId, UnitId),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["contentHash"] = "hash-1",
                    ["ingestedAt"] = "2026-04-20T10:00:00+00:00",
                    ["sourceUri"] = "file:///doc.md",
                    ["sourceType"] = "file",
                    ["caseId"] = "case-1",
                    ["embeddingProvider"] = "google",
                    ["embeddingModel"] = "gemini-embedding-001",
                }));
        docs.GetSemanticVectorHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyVectorHashSnapshot(
                IndexSchemaDefinitions.BuildSemanticChunkKey(TenantId, UnitId, 0),
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["MEMORYUNITID"] = UnitId,
                },
                EmbeddingByteLength: 768 * sizeof(float)));
        docs.GetNaturalLanguageVectorHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>())
            .Returns((ConsistencyVectorHashSnapshot?)null);
        graph.ProbeMemoryUnitAsync(TenantId, UnitId, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyGraphProbeResult(Exists: true, new ConsistencyGraphDetail(2, 1, 1)));

        ConsistencyInspectionResult result = await service.InspectAsync(TenantId, UnitId, CancellationToken.None);

        result.TenantId.ShouldBe(TenantId);
        result.MemoryUnitId.ShouldBe(UnitId);
        result.SyntacticPresent.ShouldBeTrue();
        result.SemanticPresent.ShouldBeTrue();
        result.GraphPresent.ShouldBeTrue();
        result.Recommendation.ShouldBe(ConsistencyRepairRecommendation.NoOp);
        result.SemanticDetail.ShouldNotBeNull();
        result.SemanticDetail.EmbeddingDimensions.ShouldBe(768);
        result.SemanticDetail.SemanticIndexKey.ShouldBe(IndexSchemaDefinitions.BuildSemanticChunkKey(TenantId, UnitId, 0));
        result.GraphDetail.ShouldBe(new ConsistencyGraphDetail(2, 1, 1));
    }

    [Fact]
    public async Task ConsistencyInspectionService_SubstitutedAdapters_PreserveGuidNFallbackToGuidD()
    {
        const string legacyGuidN = "E8B1D6C27E3F4A219F2D3C4E5A6B7C80";
        const string storedGuidD = "e8b1d6c2-7e3f-4a21-9f2d-3c4e5a6b7c80";

        IConsistencyDocumentStoreAdapter docs = Substitute.For<IConsistencyDocumentStoreAdapter>();
        IConsistencyGraphStoreAdapter graph = Substitute.For<IConsistencyGraphStoreAdapter>();
        docs.GetSyntacticHashAsync(TenantId, legacyGuidN, Arg.Any<CancellationToken>()).Returns((ConsistencyHashSnapshot?)null);
        docs.GetSyntacticHashAsync(TenantId, storedGuidD, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyHashSnapshot(
                IndexSchemaDefinitions.BuildSyntacticKey(TenantId, storedGuidD),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["contentHash"] = "hash-guid",
                    ["ingestedAt"] = "2026-04-20T10:00:00+00:00",
                    ["sourceUri"] = "file:///legacy.md",
                    ["sourceType"] = "file",
                    ["caseId"] = "case-1",
                    ["embeddingProvider"] = "google",
                    ["embeddingModel"] = "gemini-embedding-001",
                }));
        docs.GetSemanticVectorHashAsync(TenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ConsistencyVectorHashSnapshot?)null);
        docs.GetNaturalLanguageVectorHashAsync(TenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ConsistencyVectorHashSnapshot?)null);
        graph.ProbeMemoryUnitAsync(TenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ConsistencyGraphProbeResult(Exists: false, Detail: null));

        ConsistencyInspectionService service = new(docs, graph, NullLogger<ConsistencyInspectionService>.Instance);

        ConsistencyInspectionResult result = await service.InspectAsync(TenantId, legacyGuidN, CancellationToken.None);

        result.MemoryUnitId.ShouldBe(storedGuidD);
        result.SyntacticPresent.ShouldBeTrue();
        await docs.Received(1).GetSyntacticHashAsync(TenantId, legacyGuidN, Arg.Any<CancellationToken>());
        await docs.Received(1).GetSyntacticHashAsync(TenantId, storedGuidD, Arg.Any<CancellationToken>());
        await graph.Received(1).ProbeMemoryUnitAsync(TenantId, legacyGuidN, Arg.Any<CancellationToken>());
        await graph.Received(1).ProbeMemoryUnitAsync(TenantId, storedGuidD, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("INVALID TENANT!")]
    [InlineData("tenant-a:tenant-b")]
    [InlineData("admin")]
    public async Task ConsistencyServicesAndFalkorDbAdapter_RejectInvalidTenantBeforeBackendCall(string invalidTenantId)
    {
        IConsistencyDocumentStoreAdapter docs = Substitute.For<IConsistencyDocumentStoreAdapter>();
        IConsistencyGraphStoreAdapter graph = Substitute.For<IConsistencyGraphStoreAdapter>();
        GraphNodeMerger merger = new(docs, graph, NullLogger<GraphNodeMerger>.Instance);
        SemanticIndexer indexer = new(docs, NullLogger<SemanticIndexer>.Instance);

        await Should.ThrowAsync<ArgumentException>(() => merger.ReMergeFromSyntacticAsync(invalidTenantId, UnitId, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() => indexer.ReIndexFromSyntacticAsync(invalidTenantId, UnitId, CancellationToken.None));
        await docs.DidNotReceive().GetSyntacticHashAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await graph.DidNotReceive().ReMergeMemoryUnitAsync(Arg.Any<string>(), Arg.Any<ConsistencyGraphNodeMergeRequest>(), Arg.Any<CancellationToken>());

        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        FalkorDbConsistencyGraphStoreAdapter falkorAdapter = new(falkor, Substitute.For<IGraphQueryBuilder>(), Substitute.For<IConnectionMultiplexer>());
        ConsistencyGraphNodeMergeRequest request = new(
            UnitId,
            "case-1",
            "body",
            "hash",
            "file:///doc.md",
            SourceType.File,
            "google",
            "gemini-embedding-001",
            0,
            "op@test.com",
            DateTimeOffset.UtcNow,
            "{}");

        await Should.ThrowAsync<ArgumentException>(() => falkorAdapter.ProbeMemoryUnitAsync(invalidTenantId, UnitId, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() => falkorAdapter.ReMergeMemoryUnitAsync(invalidTenantId, request, CancellationToken.None));
        _ = falkor.DidNotReceive().GetDatabase(Arg.Any<int>(), Arg.Any<object>());
    }

    [Fact]
    public async Task GraphNodeMerger_SubstitutedAdapters_PreserveFenceRefusalAndMergePayload()
    {
        IConsistencyDocumentStoreAdapter docs = Substitute.For<IConsistencyDocumentStoreAdapter>();
        IConsistencyGraphStoreAdapter graph = Substitute.For<IConsistencyGraphStoreAdapter>();
        GraphNodeMerger merger = new(docs, graph, NullLogger<GraphNodeMerger>.Instance);

        // Absent syntactic snapshot fails with KeyNotFoundException.
        docs.GetSyntacticHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>()).Returns((ConsistencyHashSnapshot?)null);
        await Should.ThrowAsync<KeyNotFoundException>(() => merger.ReMergeFromSyntacticAsync(TenantId, UnitId, CancellationToken.None));

        // Projection-fenced syntactic snapshot refuses before reaching graph adapter.
        docs.GetSyntacticHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyHashSnapshot(
                IndexSchemaDefinitions.BuildSyntacticKey(TenantId, UnitId),
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [RedisProjectionFence.SourceVersionField.ToUpperInvariant()] = "5",
                }));
        InvalidOperationException fenced = await Should.ThrowAsync<InvalidOperationException>(
            () => merger.ReMergeFromSyntacticAsync(TenantId, UnitId, CancellationToken.None));
        fenced.Message.ShouldBe("repair-graph-projection-write-refused");
        await graph.DidNotReceive().ReMergeMemoryUnitAsync(Arg.Any<string>(), Arg.Any<ConsistencyGraphNodeMergeRequest>(), Arg.Any<CancellationToken>());

        // Valid legacy syntactic snapshot passes expected request and respects graph guard refusal vs acceptance.
        docs.GetSyntacticHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyHashSnapshot(
                IndexSchemaDefinitions.BuildSyntacticKey(TenantId, UnitId),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["content"] = "repair body",
                    ["contentHash"] = "sha256-abc",
                    ["sourceUri"] = "file:///repair.md",
                    ["sourceType"] = "file",
                    ["caseId"] = "case-1",
                    ["embeddingProvider"] = "google",
                    ["embeddingModel"] = "gemini-embedding-001",
                    ["ingestedBy"] = "op@test.com",
                    ["ingestedAt"] = "2026-04-20T10:00:00+00:00",
                    ["metadataJson"] = "{\"k\":\"v\"}",
                }));

        ConsistencyGraphNodeMergeRequest? captured = null;
        graph.ReMergeMemoryUnitAsync(
                TenantId,
                Arg.Do<ConsistencyGraphNodeMergeRequest>(req => captured = req),
                Arg.Any<CancellationToken>())
            .Returns(false, true);

        InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(
            () => merger.ReMergeFromSyntacticAsync(TenantId, UnitId, CancellationToken.None));
        refused.Message.ShouldBe("repair-graph-projection-write-refused");

        await merger.ReMergeFromSyntacticAsync(TenantId, UnitId, CancellationToken.None);
        captured.ShouldNotBeNull();
        captured.MemoryUnitId.ShouldBe(UnitId);
        captured.CaseId.ShouldBe("case-1");
        captured.Content.ShouldBe("repair body");
        captured.SourceType.ShouldBe(SourceType.File);
        captured.EmbeddingDimensions.ShouldBe(0);
    }

    [Fact]
    public async Task SemanticIndexer_SubstitutedAdapter_PreservesAbsentAndDeferredSemantics()
    {
        IConsistencyDocumentStoreAdapter docs = Substitute.For<IConsistencyDocumentStoreAdapter>();
        SemanticIndexer indexer = new(docs, NullLogger<SemanticIndexer>.Instance);

        docs.GetSyntacticHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>()).Returns((ConsistencyHashSnapshot?)null);
        await Should.ThrowAsync<KeyNotFoundException>(() => indexer.ReIndexFromSyntacticAsync(TenantId, UnitId, CancellationToken.None));

        docs.GetSyntacticHashAsync(TenantId, UnitId, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyHashSnapshot(
                IndexSchemaDefinitions.BuildSyntacticKey(TenantId, UnitId),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["content"] = "body" }));
        await Should.ThrowAsync<NotSupportedException>(() => indexer.ReIndexFromSyntacticAsync(TenantId, UnitId, CancellationToken.None));
    }
}
