// <copyright file="SearchAdapterSubstitutionContractTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Search;

using System.Runtime.InteropServices;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Adapters.FalkorDb;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Search;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Story 34.37 AC2 contract tests proving that substituting provider-neutral search adapters
/// preserves tenant scope, ranking inputs, and error semantics across syntactic, semantic,
/// natural-language, graph-scoped, and hybrid search without any Redis or FalkorDB client.
/// </summary>
public sealed class SearchAdapterSubstitutionContractTests
{
    private static readonly TenantEmbeddingConfig DefaultEmbeddingConfig = new(
        "google",
        "gemini-embedding-001",
        3,
        60,
        "unused");

    [Fact]
    public async Task SyntacticSearchService_SubstitutedAdapter_PreservesTenantScopeAndRankingInputs()
    {
        SyntacticSearchAdapterRequest? captured = null;
        ISyntacticSearchAdapter adapter = Substitute.For<ISyntacticSearchAdapter>();
        adapter.SearchAsync(Arg.Do<SyntacticSearchAdapterRequest>(req => captured = req), Arg.Any<CancellationToken>())
            .Returns(new SyntacticSearchAdapterResult(
                [
                    CreateScoredResult("mu-2", 9.5, "syntactic", "case-1"),
                    CreateScoredResult("mu-1", 4.2, "syntactic", "case-1"),
                ],
                TotalCount: 2,
                HasIndexedMemoryUnits: true,
                SyntacticSearchBackendStatus.Ok));

        SyntacticSearchService service = new(adapter, NullLogger<SyntacticSearchService>.Instance);
        SearchQuery query = new()
        {
            TenantId = "tenant-alpha",
            Query = "what caused the payment outage?",
            CaseId = "case-1",
            SourceTypeFilter = "file",
            MetadataQuery = "priority",
            CloudEventSubject = "claim-42",
            AttributeFilters = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["tier"] = "Gold",
                ["env"] = "Prod",
            },
            Offset = 5,
            MaxResults = 25,
        };
        string key1 = IndexSchemaDefinitions.BuildSyntacticKey("tenant-alpha", "mu-1");
        string key2 = IndexSchemaDefinitions.BuildSyntacticKey("tenant-alpha", "mu-2");

        SearchResult result = await service.SearchAsync(query, [key1, key1, key2]);

        captured.ShouldNotBeNull();
        captured.Query.ShouldBe(query);
        captured.GraphScopeKeys.ShouldBe([key1, key2]);
        captured.AllowBoundedPrefix.ShouldBeFalse();
        result.TotalCount.ShouldBe(2);
        result.HasIndexedMemoryUnits.ShouldBeTrue();
        result.Query.ShouldBe(query.Query);
        result.Results.Select(static r => (r.MemoryUnitId, r.Score)).ShouldBe([("mu-2", 9.5), ("mu-1", 4.2)]);
    }

    [Fact]
    public async Task SyntacticSearchService_SubstitutedAdapter_RejectsForeignTenantKeysAndInvalidTenantBeforeAdapterCall()
    {
        ISyntacticSearchAdapter adapter = Substitute.For<ISyntacticSearchAdapter>();
        SyntacticSearchService service = new(adapter, NullLogger<SyntacticSearchService>.Instance);

        await Should.ThrowAsync<ArgumentException>(() => service.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", Query = "outage" },
            [IndexSchemaDefinitions.BuildSyntacticKey("tenant-beta", "mu-1")]));

        await Should.ThrowAsync<ArgumentException>(() => service.SearchAsync(
            new SearchQuery { TenantId = "INVALID TENANT!", Query = "outage" }));

        await adapter.DidNotReceive().SearchAsync(Arg.Any<SyntacticSearchAdapterRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(SyntacticSearchBackendStatus.MissingIndex, false)]
    [InlineData(SyntacticSearchBackendStatus.QuerySyntaxError, true)]
    public async Task SyntacticSearchService_SubstitutedAdapter_PreservesBackendStatusErrorSemantics(
        SyntacticSearchBackendStatus status,
        bool expectedHasIndexedMemoryUnits)
    {
        ISyntacticSearchAdapter adapter = Substitute.For<ISyntacticSearchAdapter>();
        adapter.SearchAsync(Arg.Any<SyntacticSearchAdapterRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SyntacticSearchAdapterResult([], 0, expectedHasIndexedMemoryUnits, status, "tenant-a:memories:idx"));

        SyntacticSearchService service = new(adapter, NullLogger<SyntacticSearchService>.Instance);

        SearchResult result = await service.SearchAsync(new SearchQuery { TenantId = "tenant-a", Query = "outage" });

        result.Results.ShouldBeEmpty();
        result.TotalCount.ShouldBe(0);
        result.HasIndexedMemoryUnits.ShouldBe(expectedHasIndexedMemoryUnits);
        result.Query.ShouldBe("outage");
    }

    [Fact]
    public async Task SyntacticSearchService_SubstitutedAdapter_PropagatesUnavailableExceptionWithIdenticalDegradationReason()
    {
        ISyntacticSearchAdapter adapter = Substitute.For<ISyntacticSearchAdapter>();
        adapter.SearchAsync(Arg.Any<SyntacticSearchAdapterRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<SyntacticSearchAdapterResult>(
                new SearchBackendUnavailableException("Alternate backend warming up", "LOADING")));

        SyntacticSearchService service = new(adapter, NullLogger<SyntacticSearchService>.Instance);

        SearchBackendUnavailableException ex = await Should.ThrowAsync<SearchBackendUnavailableException>(
            () => service.SearchAsync(new SearchQuery { TenantId = "tenant-a", Query = "outage" }));

        SearchEndpointDegradationLog.DescribeFailureReason(ex).ShouldBe("LOADING");
        DefaultHttpContext httpContext = new();
        IResult response = SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(
            httpContext,
            NullLogger.Instance,
            "syntactic",
            "tenant-a",
            ex);
        response.ShouldNotBeNull();
        httpContext.Response.Headers["Retry-After"].ToString().ShouldBe("5");
    }

    [Fact]
    public async Task SemanticSearchService_SubstitutedAdapters_PreserveTenantScopeRankingDeduplicationAndPostFiltering()
    {
        float[] queryVector = [1.0f, 0.0f, 0.0f];
        EmbeddingClient embeddingClient = CreateStubEmbeddingClient("tenant-alpha", queryVector);
        SemanticSearchAdapterRequest? captured = null;
        ISemanticSearchAdapter adapter = Substitute.For<ISemanticSearchAdapter>();
        adapter.SearchAsync(Arg.Do<SemanticSearchAdapterRequest>(req => captured = req), Arg.Any<CancellationToken>())
            .Returns(new SemanticSearchAdapterResult(
                [
                    new SemanticSearchHit("mu-filtered-out", 0.05),
                    new SemanticSearchHit("mu-chunked", 0.40),
                    new SemanticSearchHit("mu-chunked", 0.10),
                    new SemanticSearchHit("mu-second", 0.25),
                    new SemanticSearchHit("mu-missing-enrichment", 0.01),
                ],
                HasIndexedMemoryUnits: true,
                SemanticSearchBackendStatus.Ok));

        ISyntacticEnrichmentAdapter enrichment = Substitute.For<ISyntacticEnrichmentAdapter>();
        enrichment.GetEnrichmentRecordsAsync(
                "tenant-alpha",
                Arg.Any<IReadOnlyList<string>>(),
                includeMetadataText: true,
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IReadOnlyList<string> ids = call.Arg<IReadOnlyList<string>>();
                return ids.Select(id => id switch
                {
                    "mu-filtered-out" => new SyntacticEnrichmentRecord("Wrong source type", "file:///wrong.txt", "file", "case-1", "acme"),
                    "mu-chunked" => new SyntacticEnrichmentRecord("Best chunk match", "https://example.test/chunked", "url", "case-1", "customer acme"),
                    "mu-second" => new SyntacticEnrichmentRecord("Second match", "https://example.test/second", "url", "case-1", "customer acme"),
                    _ => (SyntacticEnrichmentRecord?)null,
                }).ToArray();
            });

        SemanticSearchService service = new(adapter, enrichment, embeddingClient, NullLogger<SemanticSearchService>.Instance);

        SearchResult result = await service.SearchAsync(
            new SearchQuery
            {
                TenantId = "tenant-alpha",
                Query = "payment outage",
                CaseId = "case-1",
                CloudEventSubject = "claim-42",
                SourceTypeFilter = "url",
                MetadataQuery = "acme",
                Offset = 0,
                MaxResults = 2,
            },
            DefaultEmbeddingConfig,
            CancellationToken.None);

        captured.ShouldNotBeNull();
        captured.TenantId.ShouldBe("tenant-alpha");
        captured.CaseId.ShouldBe("case-1");
        captured.CloudEventSubject.ShouldBe("claim-42");
        captured.QueryVectorBytes.ShouldBe(MemoryMarshal.AsBytes(queryVector.AsSpan()).ToArray());
        captured.CandidateCount.ShouldBe(SearchPaginationOptions.MaxCandidateWindow);
        captured.AllowLowerResultLimit.ShouldBeFalse();
        result.TotalCount.ShouldBe(2);
        result.HasIndexedMemoryUnits.ShouldBeTrue();
        result.Results.Select(static r => r.MemoryUnitId).ShouldBe(["mu-chunked", "mu-second"]);
        result.Results[0].Score.ShouldBe(0.90, 0.0001);
        result.Results[1].Score.ShouldBe(0.75, 0.0001);
        result.Results.ShouldAllBe(static r => r.Axis == "semantic" && r.SourceType == SourceType.Url);
    }

    [Fact]
    public async Task SemanticSearchService_SubstitutedAdapters_PreserveDimensionMismatchMissingIndexAndTenantIsolationErrors()
    {
        EmbeddingClient embeddingClient = CreateStubEmbeddingClient("tenant-alpha", [1.0f, 0.0f, 0.0f]);
        ISemanticSearchAdapter adapter = Substitute.For<ISemanticSearchAdapter>();
        ISyntacticEnrichmentAdapter enrichment = Substitute.For<ISyntacticEnrichmentAdapter>();
        SemanticSearchService service = new(adapter, enrichment, embeddingClient, NullLogger<SemanticSearchService>.Instance);

        // Cross-tenant graph-scope key is rejected before embedding or adapter execution.
        await Should.ThrowAsync<ArgumentException>(() => service.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", Query = "probe" },
            DefaultEmbeddingConfig,
            [IndexSchemaDefinitions.BuildSemanticKey("tenant-beta", "mu-1")],
            CancellationToken.None));
        await adapter.DidNotReceive().SearchAsync(Arg.Any<SemanticSearchAdapterRequest>(), Arg.Any<CancellationToken>());

        // Backend dimension mismatch translates identically to SemanticSearchDimensionMismatchException.
        InvalidOperationException innerCause = new("vector size mismatch");
        adapter.SearchAsync(Arg.Any<SemanticSearchAdapterRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SemanticSearchAdapterResult([], true, SemanticSearchBackendStatus.VectorDimensionMismatch, "tenant-alpha:memories:vec:active", innerCause));

        SemanticSearchDimensionMismatchException mismatch = await Should.ThrowAsync<SemanticSearchDimensionMismatchException>(
            () => service.SearchAsync(new SearchQuery { TenantId = "tenant-alpha", Query = "probe" }, DefaultEmbeddingConfig, CancellationToken.None));
        mismatch.QueryDimensions.ShouldBe(3);
        mismatch.ConfiguredDimensions.ShouldBe(3);
        mismatch.InnerException.ShouldBeSameAs(innerCause);

        // Missing index translates identically to empty result with HasIndexedMemoryUnits = false.
        adapter.SearchAsync(Arg.Any<SemanticSearchAdapterRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SemanticSearchAdapterResult([], false, SemanticSearchBackendStatus.MissingIndex, "tenant-alpha:memories:vec"));

        SearchResult missing = await service.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", Query = "probe" },
            DefaultEmbeddingConfig,
            CancellationToken.None);
        missing.Results.ShouldBeEmpty();
        missing.HasIndexedMemoryUnits.ShouldBeFalse();
    }

    [Fact]
    public async Task NaturalLanguageSemanticSearchService_SubstitutedAdapters_PreserveRankingAndMissingIndexSemantics()
    {
        float[] queryVector = [0.5f, 0.5f, 0.0f];
        EmbeddingClient embeddingClient = CreateStubEmbeddingClient("tenant-alpha", queryVector);
        INaturalLanguageSemanticSearchAdapter adapter = Substitute.For<INaturalLanguageSemanticSearchAdapter>();
        NaturalLanguageSearchAdapterRequest? captured = null;
        adapter.SearchAsync(Arg.Do<NaturalLanguageSearchAdapterRequest>(request => captured = request), Arg.Any<CancellationToken>())
            .Returns(new NaturalLanguageSearchAdapterResult(
                [
                    new NaturalLanguageSemanticSearchHit("other-case", 0.99, "Other case", 0.9f, "logprobs"),
                    new NaturalLanguageSemanticSearchHit("mu-nl-1", 0.88, "Incident escalated", 0.9f, "logprobs"),
                    new NaturalLanguageSemanticSearchHit("mu-nl-3", 0.78, "Follow-up", 0.9f, "logprobs"),
                    new NaturalLanguageSemanticSearchHit("mu-nl-2", 0.72, "Other event", 0.8f, "logprobs"),
                ],
                HasIndex: true));

        ISyntacticEnrichmentAdapter enrichment = Substitute.For<ISyntacticEnrichmentAdapter>();
        enrichment.GetEnrichmentRecordsAsync("tenant-alpha", Arg.Any<IReadOnlyList<string>>(), false, Arg.Any<CancellationToken>())
            .Returns(
            [
                new SyntacticEnrichmentRecord("Different case", "file:///other.md", "file", "case-2", null),
                new SyntacticEnrichmentRecord("First content", "file:///1.md", "file", "case-1", null),
                new SyntacticEnrichmentRecord("Follow-up", "file:///3.md", "file", "case-1", null),
                new SyntacticEnrichmentRecord("Second content", "file:///2.md", "event", "case-1", null),
            ]);

        NaturalLanguageSemanticSearchService service = new(
            adapter,
            enrichment,
            embeddingClient,
            NullLogger<NaturalLanguageSemanticSearchService>.Instance);

        SearchResult result = await service.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", Query = "incident escalation", CaseId = "case-1", SourceTypeFilter = "file", MaxResults = 5 },
            DefaultEmbeddingConfig,
            CancellationToken.None);

        captured.ShouldNotBeNull();
        captured.TenantId.ShouldBe("tenant-alpha");
        captured.CaseId.ShouldBe("case-1");
        captured.QueryVectorBytes.ShouldBe(MemoryMarshal.AsBytes(queryVector.AsSpan()).ToArray());
        captured.TopK.ShouldBe(100); // Source filtering expands the window up to the NL cap.
        captured.AllowLowerResultLimit.ShouldBeFalse();
        result.TotalCount.ShouldBe(2);
        result.HasIndexedMemoryUnits.ShouldBeTrue();
        result.Results.Select(static hit => (hit.MemoryUnitId, hit.Score)).ShouldBe([("mu-nl-1", 0.88), ("mu-nl-3", 0.78)]);
        result.Results[0].Axis.ShouldBe("nl");

        adapter.SearchAsync(Arg.Any<NaturalLanguageSearchAdapterRequest>(), Arg.Any<CancellationToken>())
            .Returns(new NaturalLanguageSearchAdapterResult([], HasIndex: false, "tenant-alpha:memories:vec:nl"));

        SearchResult missing = await service.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", Query = "incident escalation" },
            DefaultEmbeddingConfig,
            CancellationToken.None);
        missing.Results.ShouldBeEmpty();
        missing.HasIndexedMemoryUnits.ShouldBeFalse();
    }

    [Theory]
    [InlineData("INVALID TENANT!")]
    [InlineData("tenant-a:tenant-b")]
    [InlineData("admin")]
    public async Task NaturalLanguageSemanticSearchService_VectorOverload_RejectsInvalidTenantBeforeAdapterCall(string invalidTenantId)
    {
        INaturalLanguageSemanticSearchAdapter adapter = Substitute.For<INaturalLanguageSemanticSearchAdapter>();
        ISyntacticEnrichmentAdapter enrichment = Substitute.For<ISyntacticEnrichmentAdapter>();
        EmbeddingClient embeddingClient = CreateStubEmbeddingClient("tenant-alpha", [1.0f, 0.0f, 0.0f]);
        NaturalLanguageSemanticSearchService service = new(
            adapter,
            enrichment,
            embeddingClient,
            NullLogger<NaturalLanguageSemanticSearchService>.Instance);

        await Should.ThrowAsync<ArgumentException>(
            () => service.SearchAsync(invalidTenantId, new float[] { 1.0f, 0.0f, 0.0f }, topK: 5, CancellationToken.None));

        await adapter.DidNotReceive().SearchAsync(Arg.Any<NaturalLanguageSearchAdapterRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("INVALID TENANT!")]
    [InlineData("tenant-a:tenant-b")]
    [InlineData("admin")]
    public async Task FalkorDbGraphSearchAdapter_RejectsInvalidTenantBeforeBackendCall(string invalidTenantId)
    {
        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        FalkorDbGraphSearchAdapter adapter = new(falkor, redis, Substitute.For<IGraphQueryBuilder>());

        await Should.ThrowAsync<ArgumentException>(
            () => adapter.ExecuteWithinReadGateAsync(invalidTenantId, _ => Task.FromResult(1), CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(
            () => adapter.TraverseFromNodeAsync(invalidTenantId, "mu-start", depth: 1, caseId: null, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(
            () => adapter.HasIndexedMemoryUnitsAsync(invalidTenantId, CancellationToken.None));

        _ = falkor.DidNotReceive().GetDatabase(Arg.Any<int>(), Arg.Any<object>());
        _ = redis.DidNotReceive().GetDatabase(Arg.Any<int>(), Arg.Any<object>());
    }

    [Fact]
    public async Task GraphScopedSearch_AndHybridSearch_SubstitutedAdapters_PreserveScopingFusionAndDegradation()
    {
        bool readGateEntered = false;
        IGraphSearchAdapter graphAdapter = Substitute.For<IGraphSearchAdapter>();
        graphAdapter.ExecuteWithinReadGateAsync(
                "tenant-alpha",
                Arg.Any<Func<CancellationToken, Task<SearchResult>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                readGateEntered = true;
                return call.Arg<Func<CancellationToken, Task<SearchResult>>>()(call.Arg<CancellationToken>());
            });
        graphAdapter.TraverseFromNodeAsync("tenant-alpha", "mu-start", 2, "case-1", Arg.Any<CancellationToken>())
            .Returns(new GraphTraversalResult(
                [
                    new GraphTraversedNode("mu-hop-2", 2),
                    new GraphTraversedNode("mu-start", 0),
                    new GraphTraversedNode("mu-hop-1", 1),
                ],
                GraphFound: true,
                ElapsedMilliseconds: 4));

        ISyntacticEnrichmentAdapter enrichment = Substitute.For<ISyntacticEnrichmentAdapter>();
        enrichment.GetEnrichmentRecordsAsync("tenant-alpha", Arg.Any<IReadOnlyList<string>>(), false, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IReadOnlyList<string> ids = call.Arg<IReadOnlyList<string>>();
                return ids.Select(id => new SyntacticEnrichmentRecord($"Content for {id}", $"file:///{id}.md", "file", "case-1", null)).ToArray();
            });

        GraphScopedSearch graphSearch = new(graphAdapter, enrichment, NullLogger<GraphScopedSearch>.Instance);

        // Mode 1: pure graph traversal sorts by hop distance and scores identically.
        SearchResult pureGraph = await graphSearch.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", CaseId = "case-1", Query = string.Empty, MaxResults = 10 },
            "mu-start",
            depth: 2);

        readGateEntered.ShouldBeTrue();
        pureGraph.Results.Select(static r => r.MemoryUnitId).ShouldBe(["mu-start", "mu-hop-1", "mu-hop-2"]);
        pureGraph.Results[0].Score.ShouldBe(1.0, 0.0001);
        pureGraph.Results[1].Score.ShouldBe(0.5, 0.0001);

        // Mode 2: graph-scoped inner search feeds tenant-scoped string keys into substituted syntactic search.
        ISyntacticSearchAdapter syntacticAdapter = Substitute.For<ISyntacticSearchAdapter>();
        SyntacticSearchAdapterRequest? scopedRequest = null;
        syntacticAdapter.SearchAsync(Arg.Do<SyntacticSearchAdapterRequest>(req => scopedRequest = req), Arg.Any<CancellationToken>())
            .Returns(new SyntacticSearchAdapterResult(
                [CreateScoredResult("mu-hop-1", 8.0, "syntactic", "case-1")],
                TotalCount: 1,
                HasIndexedMemoryUnits: true,
                SyntacticSearchBackendStatus.Ok));
        SyntacticSearchService syntacticService = new(syntacticAdapter, NullLogger<SyntacticSearchService>.Instance);

        SearchResult scoped = await graphSearch.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", CaseId = "case-1", Query = "outage", MaxResults = 10 },
            "mu-start",
            depth: 2,
            innerSearch: null,
            CancellationToken.None,
            scopedInnerSearch: (q, keys) => syntacticService.SearchAsync(q, keys),
            graphScopeKeyBuilder: IndexSchemaDefinitions.BuildSyntacticKey);

        scopedRequest.ShouldNotBeNull();
        scopedRequest.GraphScopeKeys.ShouldBe(
        [
            IndexSchemaDefinitions.BuildSyntacticKey("tenant-alpha", "mu-hop-2"),
            IndexSchemaDefinitions.BuildSyntacticKey("tenant-alpha", "mu-start"),
            IndexSchemaDefinitions.BuildSyntacticKey("tenant-alpha", "mu-hop-1"),
        ]);
        scoped.Results.ShouldHaveSingleItem().MemoryUnitId.ShouldBe("mu-hop-1");

        // Hybrid search with substituted syntactic + graph + failing semantic adapter degrades cleanly.
        ISemanticSearchAdapter failingSemanticAdapter = Substitute.For<ISemanticSearchAdapter>();
        failingSemanticAdapter.SearchAsync(Arg.Any<SemanticSearchAdapterRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<SemanticSearchAdapterResult>(
                new SearchBackendUnavailableException("Vector index unavailable", "OOM")));
        SemanticSearchService failingSemanticService = new(
            failingSemanticAdapter,
            enrichment,
            CreateStubEmbeddingClient("tenant-alpha", [1.0f, 0.0f, 0.0f]),
            NullLogger<SemanticSearchService>.Instance);
        INaturalLanguageSemanticSearchAdapter unusedNlAdapter = Substitute.For<INaturalLanguageSemanticSearchAdapter>();
        NaturalLanguageSemanticSearchService unusedNlService = new(
            unusedNlAdapter,
            enrichment,
            CreateStubEmbeddingClient("tenant-alpha", [1.0f, 0.0f, 0.0f]),
            NullLogger<NaturalLanguageSemanticSearchService>.Instance);

        HybridSearchService hybrid = new(
            syntacticService.SearchCandidatesAsync,
            failingSemanticService.SearchCandidatesAsync,
            unusedNlService.SearchCandidatesAsync,
            graphSearch.SearchCandidatesAsync,
            new IdentityResultFuser(),
            NullLogger<HybridSearchService>.Instance);

        HybridSearchResult hybridResult = await hybrid.SearchAsync(
            new SearchQuery { TenantId = "tenant-alpha", CaseId = "case-1", Query = "outage", MaxResults = 5 },
            DefaultEmbeddingConfig,
            graphStartNodeId: "mu-start",
            graphDepth: 2,
            new FusionWeights(),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "syntactic", "semantic", "graph" },
            CancellationToken.None);

        hybridResult.Degraded.ShouldBeTrue();
        hybridResult.AllEnabledAxesUnavailable.ShouldBe(false);
        hybridResult.UnavailableAxes.ShouldBe(["semantic"]);
        hybridResult.Results.ShouldContain(static r => r.MemoryUnitId == "mu-hop-1");
    }

    private static EmbeddingClient CreateStubEmbeddingClient(string tenantId, float[] vector)
    {
        EmbeddingClient client = Substitute.For<EmbeddingClient>(
            Substitute.For<IHttpClientFactory>(),
            Substitute.For<DaprClient>(),
            new ConfigurationBuilder().Build(),
            Substitute.For<IHostEnvironment>());
        client.GenerateAsync(Arg.Any<string>(), tenantId, Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(vector));
        return client;
    }

    private static ScoredResult CreateScoredResult(string id, double score, string axis, string? caseId = null) => new()
    {
        MemoryUnitId = id,
        Score = score,
        ContentSnippet = $"Snippet for {id}",
        SourceUri = $"file:///{id}.md",
        SourceType = SourceType.File,
        Axis = axis,
        CaseId = caseId,
    };
}
