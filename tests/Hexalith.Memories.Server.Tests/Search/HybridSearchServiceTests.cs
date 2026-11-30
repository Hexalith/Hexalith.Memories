namespace Hexalith.Memories.Server.Tests.Search;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Search;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

public class HybridSearchServiceTests
{
    private static readonly FusionWeights DefaultWeights = new();

    private static ScoredResult MakeResult(string id, double score, string axis)
        => new()
        {
            MemoryUnitId = id,
            Score = score,
            ContentSnippet = "snippet",
            SourceUri = "file:///test",
            SourceType = SourceType.File,
            Axis = axis,
        };

    private static SearchResult MakeSearchResult(params ScoredResult[] results)
        => new()
        {
            Results = results,
            TotalCount = results.Length,
            HasIndexedMemoryUnits = true,
            Query = "test query",
        };

    private static SearchResult MakeSearchResult(IReadOnlyList<ScoredResult> results, long totalCount, bool hasIndexedMemoryUnits)
        => new()
        {
            Results = results,
            TotalCount = totalCount,
            HasIndexedMemoryUnits = hasIndexedMemoryUnits,
            Query = "test query",
        };

    private static (HybridSearchService Service, Func<SearchQuery, Task<SearchResult>> Syntactic, Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> Semantic, Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>> Graph) CreateService()
    {
        Func<SearchQuery, Task<SearchResult>> syntactic = Substitute.For<Func<SearchQuery, Task<SearchResult>>>();
        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> semantic = Substitute.For<Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>>>();
        Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>> graph = Substitute.For<Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>>>();

        var service = new HybridSearchService(
            syntactic, semantic, graph,
            NullLogger<HybridSearchService>.Instance);

        return (service, syntactic, semantic, graph);
    }

    private static SearchQuery MakeQuery(string tenantId = "tenant-1", int maxResults = 10, int offset = 0)
        => new() { TenantId = tenantId, Query = "test query", MaxResults = maxResults, Offset = offset };

    private static TenantEmbeddingConfig MakeEmbeddingConfig()
    {
        TenantEmbeddingConfig config = EmbeddingProviderDefaults.Google() with { RateLimitPerMinute = 60, ApiSecretKeyName = "test-key" };
        EmbeddingProviderDefaults.Validate(config);
        return config;
    }

    // 8.3: All three axes enabled -> all three delegate functions called
    [Fact]
    public async Task SearchAsync_AllAxesEnabled_ShouldCallAllDelegates()
    {
        var (service, syntactic, semantic, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic", "graph"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.85, "semantic")));
        graph(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.5, "graph")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), "start-node", 2, DefaultWeights, axes, CancellationToken.None);

        await syntactic.Received(1)(Arg.Any<SearchQuery>());
        await semantic.Received(1)(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
        await graph.Received(1)(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        result.Results.ShouldNotBeEmpty();
    }

    // 8.4: Only syntactic + semantic -> graph NOT called
    [Fact]
    public async Task SearchAsync_TwoAxesEnabled_ShouldNotCallExcludedAxis()
    {
        var (service, syntactic, semantic, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.85, "semantic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        await syntactic.Received(1)(Arg.Any<SearchQuery>());
        await semantic.Received(1)(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
        await graph.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        result.Degraded.ShouldBeFalse();
    }

    [Fact]
    public async Task SearchAsync_WithAdversarialFilters_ShouldPreserveQueryForInnerAxes()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];
        SearchQuery query = MakeQuery() with
        {
            Query = "@content:{secret} | * -",
            CaseId = "case} @sourceType:{event}",
            SourceTypeFilter = "file=>[KNN 100 @embedding $query_vec]",
            MetadataQuery = "metadata) @caseId:{other}",
            CloudEventSubject = "subject} @content:{secret}",
            AttributeFilters = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["role@field"] = "admin|*",
            },
        };

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult([], 0, false));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult([], 0, false));

        _ = await service.SearchAsync(
            query, MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        await syntactic.Received(1)(Arg.Is<SearchQuery>(q =>
            q!.Query == query.Query
            && q.CaseId == query.CaseId
            && q.SourceTypeFilter == query.SourceTypeFilter
            && q.MetadataQuery == query.MetadataQuery
            && q.CloudEventSubject == query.CloudEventSubject
            && q.AttributeFilters == query.AttributeFilters));
        await semantic.Received(1)(Arg.Is<SearchQuery>(q =>
                q!.Query == query.Query
                && q.CaseId == query.CaseId
                && q.SourceTypeFilter == query.SourceTypeFilter
                && q.MetadataQuery == query.MetadataQuery
                && q.CloudEventSubject == query.CloudEventSubject
                && q.AttributeFilters == query.AttributeFilters),
            Arg.Any<TenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    // 8.5: Syntactic throws -> degraded=true, unavailableAxes=["syntactic"]
    [Fact]
    public async Task SearchAsync_SyntacticThrows_ShouldReturnDegraded()
    {
        var (service, syntactic, semantic, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];

        syntactic(Arg.Any<SearchQuery>()).ThrowsAsync(new InvalidOperationException("Redis down"));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.85, "semantic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("syntactic");
        result.Results.Count.ShouldBe(1);
        result.Results[0].MemoryUnitId.ShouldBe("mu-1");
    }

    // 8.6: Semantic enabled but embeddingConfig null -> intentionally excluded, NOT degraded
    [Fact]
    public async Task SearchAsync_SemanticWithNullConfig_ShouldNotBeDegraded()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), embeddingConfig: null, null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeFalse();
        result.UnavailableAxes.ShouldBeEmpty();
        await semantic.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
    }

    // 8.7: Graph enabled but graphStartNodeId null -> intentionally excluded, NOT degraded
    [Fact]
    public async Task SearchAsync_GraphWithNullStartNode_ShouldNotBeDegraded()
    {
        var (service, syntactic, _, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "graph"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), null, graphStartNodeId: null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeFalse();
        result.UnavailableAxes.ShouldBeEmpty();
        await graph.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchAsync_SyntacticRrf_ShouldNotRequireCorpusStatistics()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 10.0, "syntactic")));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.85, "semantic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Results.ShouldNotBeEmpty();
        result.Degraded.ShouldBeFalse();
        result.UnavailableAxes.ShouldBeEmpty();
        result.Results[0].SyntacticScore.ShouldNotBeNull();
        result.Results[0].SyntacticScore!.Value.ShouldBe(1.0);
        result.Results[0].SemanticScore.ShouldNotBeNull();
        result.Results[0].SemanticScore!.Value.ShouldBe(1.0);
        result.Results[0].CompositeScore.ShouldBe(1.0);
    }

    [Fact]
    public async Task SearchAsync_UnindexedAxisShouldNotPenalizeOtherAxes()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult([], 0, false));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.85, "semantic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeFalse();
        result.UnavailableAxes.ShouldBeEmpty();
        result.Results.Count.ShouldBe(1);
        result.Results[0].SyntacticScore.ShouldBeNull();
        result.Results[0].SemanticScore.ShouldNotBeNull();
        result.Results[0].SemanticScore!.Value.ShouldBe(1.0);
        result.Results[0].CompositeScore.ShouldBe(1.0);
    }

    [Fact]
    public async Task SearchAsync_StaleOnlyAxisShouldBeExcludedFromFusion()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult([], 1, true));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("semantic");
        result.Results.Count.ShouldBe(1);
        result.Results[0].MemoryUnitId.ShouldBe("mu-1");
        result.Results[0].SyntacticScore.ShouldNotBeNull();
        result.Results[0].SemanticScore.ShouldBeNull();
        result.Results[0].CompositeScore.ShouldBe(result.Results[0].SyntacticScore!.Value, tolerance: 0.001);
    }

    [Fact]
    public async Task SearchAsync_SparseAxesShouldKeepValidHitsAndReadEachWindowOnce()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];
        const int Window = SearchPaginationOptions.MaxCandidateWindow;
        const int RawHits = Window + 1;

        syntactic(Arg.Any<SearchQuery>())
            .Returns(MakeSearchResult([MakeResult("mu-1", 5.0, "syntactic")], RawHits, true));
        semantic(
                Arg.Is<SearchQuery>(q => q!.Offset == 0 && q.MaxResults == Window),
                Arg.Any<TenantEmbeddingConfig>(),
                Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-2", 0.80, "semantic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(maxResults: 2), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeFalse();
        result.UnavailableAxes.ShouldBeEmpty();
        result.Results.Count.ShouldBe(2);
        result.Results.ShouldContain(r => r.MemoryUnitId == "mu-2");
        await semantic.Received(1)(
            Arg.Is<SearchQuery>(q => q!.Offset == 0 && q.MaxResults == Window),
            Arg.Any<TenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
        await syntactic.Received(1)(Arg.Any<SearchQuery>());
        await semantic.Received(1)(
            Arg.Any<SearchQuery>(),
            Arg.Any<TenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    // 8.9: Pagination — offset=5, maxResults=3 correctly slices fused results
    [Fact]
    public async Task SearchAsync_Pagination_ShouldSliceFusedResults()
    {
        var (service, _, semantic, _) = CreateService();
        HashSet<string> axes = ["semantic"];

        // Return 10 results
        ScoredResult[] results = Enumerable.Range(0, 10)
            .Select(i => MakeResult($"mu-{i:D2}", 0.9 - (i * 0.05), "semantic"))
            .ToArray();
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(results));

        HybridSearchResult hybridResult = await service.SearchAsync(
            MakeQuery(maxResults: 3, offset: 5), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        await semantic.Received(1)(
            Arg.Is<SearchQuery>(q => q!.Offset == 0 && q.MaxResults == SearchPaginationOptions.MaxCandidateWindow),
            Arg.Any<TenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());

        hybridResult.TotalCount.ShouldBe(10);
        hybridResult.Results.Count.ShouldBe(3);
        // Results should be the 6th, 7th, 8th items after sorting (offset=5, take 3)
        hybridResult.Results[0].MemoryUnitId.ShouldBe("mu-05");
        hybridResult.Results[1].MemoryUnitId.ShouldBe("mu-06");
        hybridResult.Results[2].MemoryUnitId.ShouldBe("mu-07");
    }

    [Fact]
    public async Task SearchAsync_PaginationBeyondRank100WithinWindow_ShouldRequestFullCandidateWindow()
    {
        var (service, _, semantic, _) = CreateService();
        HashSet<string> axes = ["semantic"];

        ScoredResult[] results = Enumerable.Range(0, 160)
            .Select(i => MakeResult($"mu-{i:D3}", 1.0 - (i * 0.001), "semantic"))
            .ToArray();
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(results));

        HybridSearchResult hybridResult = await service.SearchAsync(
            MakeQuery(maxResults: 10, offset: 150), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        await semantic.Received(1)(
            Arg.Is<SearchQuery>(q => q!.Offset == 0 && q.MaxResults == SearchPaginationOptions.MaxCandidateWindow),
            Arg.Any<TenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
        hybridResult.TotalCount.ShouldBe(160);
        hybridResult.Results.Count.ShouldBe(10);
        hybridResult.Results[0].MemoryUnitId.ShouldBe("mu-150");
        hybridResult.Results[9].MemoryUnitId.ShouldBe("mu-159");
    }

    [Fact]
    public async Task SearchAsync_WithOverlappingAxes_ShouldKeepRanksAndTotalsAcrossPageSizes()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];
        FusionWeights weights = new() { SyntacticWeight = 0.5, SemanticWeight = 0.5 };
        TenantEmbeddingConfig embeddingConfig = MakeEmbeddingConfig();

        ScoredResult[] syntacticRanked = [MakeResult("mu-a", 10.0, "syntactic"), MakeResult("mu-shared", 8.0, "syntactic")];
        ScoredResult[] semanticRanked = [MakeResult("mu-b", 0.9, "semantic"), MakeResult("mu-shared", 0.8, "semantic")];
        syntactic(Arg.Any<SearchQuery>()).Returns(call =>
            MakeSearchResult(syntacticRanked.Take(call.Arg<SearchQuery>().MaxResults).ToArray(), syntacticRanked.Length, true));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>()).Returns(call =>
            MakeSearchResult(semanticRanked.Take(call.Arg<SearchQuery>().MaxResults).ToArray(), semanticRanked.Length, true));

        HybridSearchResult first = await service.SearchAsync(
            MakeQuery(maxResults: 1), embeddingConfig, null, 2, weights, axes, CancellationToken.None);
        HybridSearchResult next = await service.SearchAsync(
            MakeQuery(maxResults: 2, offset: 1), embeddingConfig, null, 2, weights, axes, CancellationToken.None);

        first.Results.Select(static result => result.MemoryUnitId).ShouldBe(["mu-shared"]);
        next.Results.Select(static result => result.MemoryUnitId).ShouldBe(["mu-a", "mu-b"]);
        first.TotalCount.ShouldBe(3);
        next.TotalCount.ShouldBe(first.TotalCount);
        first.Degraded.ShouldBeFalse();
        next.Degraded.ShouldBeFalse();
    }

    [Fact]
    public async Task SearchAsync_WhenRequestedWindowExceedsLimit_ShouldThrowWithoutExecutingAxes()
    {
        var (service, syntactic, semantic, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic", "graph"];

        await Should.ThrowAsync<SearchPaginationLimitExceededException>(() => service.SearchAsync(
            MakeQuery(maxResults: 100, offset: 901), MakeEmbeddingConfig(), "start-node", 2, DefaultWeights, axes, CancellationToken.None));

        await syntactic.DidNotReceive()(Arg.Any<SearchQuery>());
        await semantic.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
        await graph.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchAsync_PreUnavailableSemanticAxis_ShouldRemainDegraded()
    {
        var (service, syntactic, semantic, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(),
            embeddingConfig: null,
            graphStartNodeId: null,
            2,
            DefaultWeights,
            axes,
            preUnavailableAxes: ["semantic"],
            CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("semantic");
        result.AllEnabledAxesUnavailable.ShouldBe(false);
        await semantic.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchAsync_PreUnavailableOnlyAxis_ShouldNotPromoteTotalFailure()
    {
        var (service, _, semantic, _) = CreateService();
        HashSet<string> axes = ["semantic"];

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(),
            embeddingConfig: null,
            graphStartNodeId: null,
            2,
            DefaultWeights,
            axes,
            preUnavailableAxes: ["semantic"],
            CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("semantic");
        result.AllEnabledAxesUnavailable.ShouldBeNull();
        result.Results.ShouldBeEmpty();
        await semantic.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchAsync_CanceledAxis_ShouldPropagateCancellation()
    {
        var (service, _, semantic, _) = CreateService();
        HashSet<string> axes = ["semantic"];
        using CancellationTokenSource cts = new();
        cts.Cancel();

        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled<SearchResult>(cts.Token));

        await Should.ThrowAsync<OperationCanceledException>(() => service.SearchAsync(
            MakeQuery(),
            MakeEmbeddingConfig(),
            graphStartNodeId: null,
            2,
            DefaultWeights,
            axes,
            cts.Token));
    }

    // ==================================================================================
    // Story 5.6 — AllEnabledAxesUnavailable signal (AC1, AC2, AC3)
    // ==================================================================================

    [Fact]
    public async Task SearchAsync_SemanticFails_OthersSucceed_ShouldReportNotAllUnavailable()
    {
        var (service, syntactic, semantic, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic", "graph"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new StackExchange.Redis.RedisConnectionException(
                StackExchange.Redis.ConnectionFailureType.SocketFailure, StackExchange.Redis.CommandFlags.None, "Semantic down"));
        graph(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.5, "graph")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), "start-node", 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("semantic");
        result.AllEnabledAxesUnavailable.ShouldBe(false);
        result.Results.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_GraphFails_OthersSucceed_ShouldReportNotAllUnavailable()
    {
        var (service, syntactic, semantic, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic", "graph"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-1", 0.85, "semantic")));
        graph(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new StackExchange.Redis.RedisConnectionException(
                StackExchange.Redis.ConnectionFailureType.SocketFailure, StackExchange.Redis.CommandFlags.None, "Graph down"));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), "start-node", 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("graph");
        result.AllEnabledAxesUnavailable.ShouldBe(false);
        result.Results.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_AllAxesFail_ShouldReportAllEnabledAxesUnavailable()
    {
        var (service, syntactic, semantic, graph) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic", "graph"];

        syntactic(Arg.Any<SearchQuery>()).ThrowsAsync(new StackExchange.Redis.RedisConnectionException(
            StackExchange.Redis.ConnectionFailureType.SocketFailure, StackExchange.Redis.CommandFlags.None, "Syntactic down"));
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new StackExchange.Redis.RedisConnectionException(
                StackExchange.Redis.ConnectionFailureType.SocketFailure, StackExchange.Redis.CommandFlags.None, "Semantic down"));
        graph(Arg.Any<SearchQuery>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new StackExchange.Redis.RedisConnectionException(
                StackExchange.Redis.ConnectionFailureType.SocketFailure, StackExchange.Redis.CommandFlags.None, "Graph down"));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), "start-node", 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.AllEnabledAxesUnavailable.ShouldBe(true);
        result.UnavailableAxes.ShouldContain("syntactic");
        result.UnavailableAxes.ShouldContain("semantic");
        result.UnavailableAxes.ShouldContain("graph");
    }

    [Fact]
    public async Task SearchAsync_SkippedAxesNotAttempted_ShouldNotBeCountedAsFailed()
    {
        // AC3.4 edge: enabled axes skipped for missing inputs are NOT attempted → do not count toward total failure.
        var (service, syntactic, _, _) = CreateService();
        HashSet<string> axes = ["syntactic", "semantic", "graph"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(),
            embeddingConfig: null, // semantic skipped
            graphStartNodeId: null, // graph skipped
            2,
            DefaultWeights,
            axes,
            CancellationToken.None);

        result.Degraded.ShouldBeFalse();
        result.AllEnabledAxesUnavailable.ShouldBe(false);
        result.UnavailableAxes.ShouldBeEmpty();
        result.Results.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_AllAxesSkipped_ShouldReportAllEnabledAxesUnavailableNull()
    {
        // AC3.4 edge: if no axis is attempted (all skipped), AllEnabledAxesUnavailable is null.
        var (service, _, _, _) = CreateService();
        HashSet<string> axes = ["semantic", "graph"];

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(),
            embeddingConfig: null, // semantic skipped
            graphStartNodeId: null, // graph skipped
            2,
            DefaultWeights,
            axes,
            CancellationToken.None);

        result.AllEnabledAxesUnavailable.ShouldBeNull();
        result.Degraded.ShouldBeFalse();
        result.UnavailableAxes.ShouldBeEmpty();
        result.Results.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_TransientThenSuccess_SecondCallShouldNotBeDegraded()
    {
        // AC4: auto-recovery — once the mock stops throwing, the next call is a clean success.
        var (service, _, semantic, _) = CreateService();
        HashSet<string> axes = ["semantic"];

        int callCount = 0;
        semantic(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                return callCount == 1
                    ? throw new StackExchange.Redis.RedisConnectionException(
                        StackExchange.Redis.ConnectionFailureType.SocketFailure, StackExchange.Redis.CommandFlags.None, "transient")
                    : Task.FromResult(MakeSearchResult(MakeResult("mu-1", 0.85, "semantic")));
            });

        HybridSearchResult first = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);
        HybridSearchResult second = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        first.Degraded.ShouldBeTrue();
        first.UnavailableAxes.ShouldContain("semantic");
        first.AllEnabledAxesUnavailable.ShouldBe(true);

        second.Degraded.ShouldBeFalse();
        second.UnavailableAxes.ShouldBeEmpty();
        second.AllEnabledAxesUnavailable.ShouldBe(false);
        second.Results.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("LOADING Redis is loading the dataset in memory")]
    [InlineData("BUSY Redis is busy running a script. You can only call SCRIPT KILL or SHUTDOWN NOSAVE.")]
    [InlineData("OOM command not allowed when used memory > 'maxmemory'.")]
    public async Task SearchAsync_TransientRedisServerException_ShouldMarkAxisUnavailable(string redisMessage)
    {
        // Task 5.4: LOADING / BUSY / OOM must be classified as backend-unavailable, not missing-data.
        var (service, syntactic, _, _) = CreateService();
        HashSet<string> axes = ["syntactic"];

        syntactic(Arg.Any<SearchQuery>()).ThrowsAsync(Hexalith.Memories.Server.Tests.RedisExceptionFactory.CreateServerException(redisMessage));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), null, null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("syntactic");
        result.AllEnabledAxesUnavailable.ShouldBe(true);
    }

    [Fact]
    public async Task SearchAsync_NaturalLanguageAxisEnabled_ShouldCallNlDelegate()
    {
        Func<SearchQuery, Task<SearchResult>> syntactic = Substitute.For<Func<SearchQuery, Task<SearchResult>>>();
        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> semantic = Substitute.For<Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>>>();
        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> nl = Substitute.For<Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>>>();
        Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>> graph = Substitute.For<Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>>>();
        var service = new HybridSearchService(
            syntactic,
            semantic,
            nl,
            graph,
            new IdentityResultFuser(),
            NullLogger<HybridSearchService>.Instance);
        HashSet<string> axes = ["nl"];

        nl(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult(MakeResult("mu-nl", 0.92, "nl")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        await nl.Received(1)(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
        await semantic.DidNotReceive()(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
        result.Results.Single().MemoryUnitId.ShouldBe("mu-nl");
        result.Results.Single().NlScore.ShouldBe(1.0);
    }

    [Fact]
    public async Task SearchAsync_NaturalLanguageIndexMissing_ShouldMarkNlUnavailable()
    {
        Func<SearchQuery, Task<SearchResult>> syntactic = Substitute.For<Func<SearchQuery, Task<SearchResult>>>();
        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> semantic = Substitute.For<Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>>>();
        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> nl = Substitute.For<Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>>>();
        Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>> graph = Substitute.For<Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>>>();
        var service = new HybridSearchService(
            syntactic,
            semantic,
            nl,
            graph,
            new IdentityResultFuser(),
            NullLogger<HybridSearchService>.Instance);
        HashSet<string> axes = ["syntactic", "nl"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(MakeResult("mu-1", 5.0, "syntactic")));
        nl(Arg.Any<SearchQuery>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(MakeSearchResult([], 0, hasIndexedMemoryUnits: false));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(), MakeEmbeddingConfig(), null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Degraded.ShouldBeTrue();
        result.UnavailableAxes.ShouldContain("nl");
        result.Results.Single().MemoryUnitId.ShouldBe("mu-1");
    }

    [Fact]
    public async Task SearchAsync_ResultFuser_ShouldReorderBeforePagination()
    {
        Func<SearchQuery, Task<SearchResult>> syntactic = Substitute.For<Func<SearchQuery, Task<SearchResult>>>();
        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> semantic = Substitute.For<Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>>>();
        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> nl = Substitute.For<Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>>>();
        Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>> graph = Substitute.For<Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>>>();
        var resultFuser = new ReversingResultFuser();

        var service = new HybridSearchService(
            syntactic,
            semantic,
            nl,
            graph,
            resultFuser,
            NullLogger<HybridSearchService>.Instance);
        HashSet<string> axes = ["syntactic"];

        syntactic(Arg.Any<SearchQuery>()).Returns(MakeSearchResult(
            MakeResult("mu-first", 10.0, "syntactic"),
            MakeResult("mu-second", 9.0, "syntactic")));

        HybridSearchResult result = await service.SearchAsync(
            MakeQuery(maxResults: 2), null, null, 2, DefaultWeights, axes, CancellationToken.None);

        result.Results[0].MemoryUnitId.ShouldBe("mu-second");
        result.TotalCount.ShouldBe(2);
        resultFuser.CallCount.ShouldBe(1);
    }
}
