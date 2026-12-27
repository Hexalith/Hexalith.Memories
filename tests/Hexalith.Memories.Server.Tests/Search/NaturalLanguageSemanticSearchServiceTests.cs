namespace Hexalith.Memories.Server.Tests.Search;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Adapters.Redis;
using Hexalith.Memories.Server.Search;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public class NaturalLanguageSemanticSearchServiceTests
{
    [Fact]
    public async Task ScopedSearch_ScanStillRunning_ReportsRebuildWithoutSearching()
    {
        IDatabase db = Substitute.For<IDatabase>();
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        db.ExecuteAsync("FT.INFO", Arg.Any<object[]>()).Returns(RedisResult.Create(
            [RedisResult.Create((RedisValue)"indexing"), RedisResult.Create((RedisValue)1)]));

        SearchBackendUnavailableException error = await Should.ThrowAsync<SearchBackendUnavailableException>(
            () => new RedisNaturalLanguageSemanticSearchAdapter(redis)
                .SearchAsync(new("tenant-a", "case-a", new byte[4], 1, false), TestContext.Current.CancellationToken));

        error.Reason.ShouldBe("INDEX_REBUILD_IN_PROGRESS");
        await db.Received(21).ExecuteAsync("FT.INFO", Arg.Any<object[]>());
        await db.DidNotReceive().ExecuteAsync("FT.SEARCH", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
    }

    [Fact]
    public void HasRequiredEnrichmentFields_AllRequiredFieldsPresent_ShouldReturnTrue()
    {
        RedisValue[] fields = ["content", "file:///source.md", "file"];

        RedisSyntacticEnrichmentAdapter.HasRequiredEnrichmentFields(fields).ShouldBeTrue();
        SyntacticEnrichmentRecord.HasRequiredEnrichmentFields(
            new SyntacticEnrichmentRecord("content", "file:///source.md", "file", null, null)).ShouldBeTrue();
    }

    [Fact]
    public void HasRequiredEnrichmentFields_MissingSyntacticHashFields_ShouldReturnFalse()
    {
        RedisValue[] fields = [RedisValue.Null, "file:///source.md", "file"];

        RedisSyntacticEnrichmentAdapter.HasRequiredEnrichmentFields(fields).ShouldBeFalse();
        SyntacticEnrichmentRecord.HasRequiredEnrichmentFields(
            new SyntacticEnrichmentRecord(null, "file:///source.md", "file", null, null)).ShouldBeFalse();
    }

    [Fact]
    public void TryBuildScoredResult_ValidBackingHash_ShouldAdaptNaturalLanguageHit()
    {
        var hit = new NaturalLanguageSemanticSearchHit(
            "mu-001",
            0.87,
            "LLM-authored incident description",
            0.91f,
            "logprobs");

        bool mapped = NaturalLanguageSemanticSearchService.TryBuildScoredResult(
            hit,
            "Stored source content that should become the snippet.",
            "file:///source.md",
            "file",
            "case-123",
            out ScoredResult? result);

        mapped.ShouldBeTrue();
        result.ShouldNotBeNull();
        result.MemoryUnitId.ShouldBe("mu-001");
        result.Score.ShouldBe(0.87);
        result.Axis.ShouldBe("nl");
        result.SourceUri.ShouldBe("file:///source.md");
        result.SourceType.ShouldBe(SourceType.File);
        result.CaseId.ShouldBe("case-123");
        result.ContentSnippet.ShouldBe("Stored source content that should become the snippet.");
    }

    [Fact]
    public void TryBuildScoredResult_InvalidSourceType_ShouldDropHit()
    {
        var hit = new NaturalLanguageSemanticSearchHit(
            "mu-002",
            0.5,
            "Description",
            null,
            "unknown");

        bool mapped = NaturalLanguageSemanticSearchService.TryBuildScoredResult(
            hit,
            "content",
            "file:///source.md",
            "not-a-source-type",
            null,
            out ScoredResult? result);

        mapped.ShouldBeFalse();
        result.ShouldBeNull();
    }
}
