namespace Hexalith.Memories.Server.Tests.Actors;

using System.Reflection;

using Dapr.Actors;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.EventStoreIntegration;

using static Hexalith.Memories.Server.Tests.EventStoreIntegration.CommittedTenantAdmissionReaderTests;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public class CorpusStatisticsActorTests
{
    private const string TenantId = Tenant;

    [Fact]
    public async Task GetDocumentCountAsync_WithExistingState_ShouldReturnCachedValue()
    {
        // Arrange
        (CorpusStatisticsActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        CorpusStatistics stats = new(100, 5242.88, DateTimeOffset.UtcNow);
        SetupExistingState(stateManager, stats);

        // Act
        int docCount = await actor.GetDocumentCountAsync();

        // Assert
        docCount.ShouldBe(100);
        await stateManager.DidNotReceiveWithAnyArgs().SetStateAsync(default!, default(CorpusStatistics)!);
    }

    [Fact]
    public async Task GetAverageDocumentLengthAsync_WithExistingState_ShouldReturnCachedValue()
    {
        // Arrange
        (CorpusStatisticsActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        CorpusStatistics stats = new(100, 5242.88, DateTimeOffset.UtcNow);
        SetupExistingState(stateManager, stats);

        // Act
        double avgDocLen = await actor.GetAverageDocumentLengthAsync();

        // Assert
        avgDocLen.ShouldBe(5242.88);
        await stateManager.DidNotReceiveWithAnyArgs().SetStateAsync(default!, default(CorpusStatistics)!);
    }

    [Fact]
    public async Task GetStatisticsAsync_WithExistingState_ShouldReturnFullSnapshot()
    {
        // Arrange
        DateTimeOffset refreshedAt = DateTimeOffset.UtcNow;
        (CorpusStatisticsActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        CorpusStatistics stats = new(250, 4096.0, refreshedAt);
        SetupExistingState(stateManager, stats);

        // Act
        CorpusStatistics result = await actor.GetStatisticsAsync();

        // Assert
        result.DocumentCount.ShouldBe(250);
        result.AverageDocumentLength.ShouldBe(4096.0);
        result.LastRefreshedAt.ShouldBe(refreshedAt);
        await stateManager.DidNotReceiveWithAnyArgs().SetStateAsync(default!, default(CorpusStatistics)!);
    }

    [Fact]
    public async Task GetStatisticsAsync_WithMissingState_ShouldReturnDefaultWithoutPersisting()
    {
        // Arrange
        (CorpusStatisticsActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        stateManager.TryGetStateAsync<CorpusStatistics>("corpusStats", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<CorpusStatistics>(false, default!));

        // Act
        CorpusStatistics result = await actor.GetStatisticsAsync();

        // Assert
        result.DocumentCount.ShouldBe(0);
        result.AverageDocumentLength.ShouldBe(0.0);
        await stateManager.DidNotReceiveWithAnyArgs().SetStateAsync(default!, default(CorpusStatistics)!);
    }

    [Fact]
    public async Task RefreshStatsCallbackAsync_WhenValuesUnchanged_ShouldNotPersist()
    {
        // Arrange
        (CorpusStatisticsActor actor, IActorStateManager stateManager, IDatabase db) = CreateActorWithMockStateAndRedis();
        CorpusStatistics stats = new(100, 5242.88, DateTimeOffset.UtcNow);
        SetupExistingState(stateManager, stats);
        db.ExecuteAsync("FT.INFO", Arg.Any<object[]>()).Returns(CreateFtInfoRaw("100", "0.5"));

        // Act
        await actor.RefreshStatsCallbackAsync([]);

        // Assert
        await stateManager.DidNotReceiveWithAnyArgs().SetStateAsync(default!, default(CorpusStatistics)!);
    }

    [Fact]
    public async Task RefreshStatsCallbackAsync_WithMissingState_ShouldPersistOnce()
    {
        // Arrange
        (CorpusStatisticsActor actor, IActorStateManager stateManager, IDatabase db) = CreateActorWithMockStateAndRedis();
        stateManager.TryGetStateAsync<CorpusStatistics>("corpusStats", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<CorpusStatistics>(false, default!));
        db.ExecuteAsync("FT.INFO", Arg.Any<object[]>()).Returns(CreateFtInfoRaw("100", "0.5"));

        // Act
        await actor.RefreshStatsCallbackAsync([]);

        // Assert
        await stateManager.Received(1).SetStateAsync(
            "corpusStats",
            Arg.Is<CorpusStatistics>(s => s!.DocumentCount == 100 && Math.Abs(s.AverageDocumentLength - 5242.88) < 0.01),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ParseFtInfoResult_ValidResult_ShouldExtractDocCountAndAvgLength()
    {
        // FT.INFO returns flat key-value pairs: [key1, val1, key2, val2, ...]
        // num_docs=100, doc_table_size_mb=0.5
        // avgDocLen = (0.5 * 1024 * 1024) / 100 = 5242.88
        DateTimeOffset refreshedAt = DateTimeOffset.UtcNow;
        RedisResult raw = RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("index_name")),
            RedisResult.Create(new RedisValue(IndexSchemaDefinitions.GetSyntacticIndexName(TenantId))),
            RedisResult.Create(new RedisValue("num_docs")),
            RedisResult.Create(new RedisValue("100")),
            RedisResult.Create(new RedisValue("doc_table_size_mb")),
            RedisResult.Create(new RedisValue("0.5")),
        ]);

        CorpusStatistics stats = CorpusStatisticsActor.ParseFtInfoResult(raw, refreshedAt);

        stats.DocumentCount.ShouldBe(100);
        stats.AverageDocumentLength.ShouldBe(5242.88, tolerance: 0.01);
        stats.LastRefreshedAt.ShouldBe(refreshedAt);
    }

    [Fact]
    public void ParseFtInfoResult_EmptyResult_ShouldReturnZeroStats()
    {
        DateTimeOffset refreshedAt = DateTimeOffset.UtcNow;
        RedisResult raw = RedisResult.Create(Array.Empty<RedisResult>());

        CorpusStatistics stats = CorpusStatisticsActor.ParseFtInfoResult(raw, refreshedAt);

        stats.DocumentCount.ShouldBe(0);
        stats.AverageDocumentLength.ShouldBe(0.0);
    }

    [Fact]
    public void ParseFtInfoResult_NullResult_ShouldReturnZeroStats()
    {
        DateTimeOffset refreshedAt = DateTimeOffset.UtcNow;

        CorpusStatistics stats = CorpusStatisticsActor.ParseFtInfoResult(null!, refreshedAt);

        stats.DocumentCount.ShouldBe(0);
        stats.AverageDocumentLength.ShouldBe(0.0);
    }

    [Fact]
    public void ParseFtInfoResult_WithNestedArrays_ShouldSkipGracefully()
    {
        // Some FT.INFO fields (index_definition, attributes) contain nested arrays.
        // Parser should skip non-BulkString keys and value types gracefully.
        DateTimeOffset refreshedAt = DateTimeOffset.UtcNow;
        RedisResult raw = RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("index_name")),
            RedisResult.Create(new RedisValue(IndexSchemaDefinitions.GetSyntacticIndexName(TenantId))),
            RedisResult.Create(new RedisValue("index_definition")),
            RedisResult.Create(Array.Empty<RedisResult>()), // nested array value — should be skipped
            RedisResult.Create(new RedisValue("num_docs")),
            RedisResult.Create(new RedisValue("42")),
            RedisResult.Create(new RedisValue("attributes")),
            RedisResult.Create(Array.Empty<RedisResult>()), // another nested array
            RedisResult.Create(new RedisValue("doc_table_size_mb")),
            RedisResult.Create(new RedisValue("1.0")),
        ]);

        CorpusStatistics stats = CorpusStatisticsActor.ParseFtInfoResult(raw, refreshedAt);

        stats.DocumentCount.ShouldBe(42);
        // avgDocLen = (1.0 * 1024 * 1024) / 42 = 24966.095...
        stats.AverageDocumentLength.ShouldBe(24966.095, tolerance: 1.0);
    }

    [Fact]
    public void ParseFtInfoResult_NaNDocTableSize_ShouldReturnZeroAverageLength()
    {
        DateTimeOffset refreshedAt = DateTimeOffset.UtcNow;
        RedisResult raw = RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("num_docs")),
            RedisResult.Create(new RedisValue("42")),
            RedisResult.Create(new RedisValue("doc_table_size_mb")),
            RedisResult.Create(new RedisValue("NaN")),
        ]);

        CorpusStatistics stats = CorpusStatisticsActor.ParseFtInfoResult(raw, refreshedAt);

        stats.DocumentCount.ShouldBe(42);
        stats.AverageDocumentLength.ShouldBe(0.0);
    }

    [Fact]
    public void ParseFtInfoResult_DocumentCountAboveIntMax_ShouldReturnZeroStats()
    {
        DateTimeOffset refreshedAt = DateTimeOffset.UtcNow;
        RedisResult raw = RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("num_docs")),
            RedisResult.Create(new RedisValue("2147483648")),
            RedisResult.Create(new RedisValue("doc_table_size_mb")),
            RedisResult.Create(new RedisValue("1.0")),
        ]);

        CorpusStatistics stats = CorpusStatisticsActor.ParseFtInfoResult(raw, refreshedAt);

        stats.DocumentCount.ShouldBe(0);
        stats.AverageDocumentLength.ShouldBe(0.0);
    }

    private static (CorpusStatisticsActor Actor, IActorStateManager StateManager) CreateActorWithMockState()
    {
        (CorpusStatisticsActor actor, IActorStateManager stateManager, _) = CreateActorWithMockStateAndRedis();
        return (actor, stateManager);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("stale")]
    public async Task DeniedTickStopsTimerDespiteCachedStatistics(string reason)
    {
        var timers = Substitute.For<ActorTimerManager>();
        var source = Substitute.For<IAuthoritativeEventStreamReader>();
        var (actor, state, db) = CreateActorWithMockStateAndRedis(source, timers);
        SetupExistingState(state, new(100, 5242.88, DateTimeOffset.UtcNow));
        db.ExecuteAsync("FT.INFO", Arg.Any<object[]>()).Returns(CreateFtInfoRaw("100", "0.5"));
        var active = StreamAt(DateTimeOffset.UtcNow, Registration([]), Status(TenantStatus.Active));
        AuthoritativeEventStream? denied = reason switch
        {
            "inactive" => StreamAt(DateTimeOffset.UtcNow, Registration([])),
            "foreign" => active with { Identity = new("tenant-b", active.Identity.Domain, "tenant-b") },
            "stale" => StreamAt(DateTimeOffset.UtcNow.AddMinutes(-2), Registration([]), Status(TenantStatus.Active)),
            _ => null,
        };
        source.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>()).Returns(
            new AuthoritativeStreamReadResult(active, null), new AuthoritativeStreamReadResult(denied, denied is null ? "missing" : null),
            new AuthoritativeStreamReadResult(active, null));
        await actor.RefreshStatsCallbackAsync([]);
        await db.Received(1).ExecuteAsync("FT.INFO", IndexSchemaDefinitions.GetSyntacticIndexName(Tenant));
        db.ClearReceivedCalls();
        state.ClearReceivedCalls();

        await actor.RefreshStatsCallbackAsync([]);
        await timers.Received(1).UnregisterTimerAsync(Arg.Any<ActorTimerToken>());
        await actor.RefreshStatsCallbackAsync([]);
        db.ReceivedCalls().ShouldBeEmpty();
        state.ReceivedCalls().ShouldBeEmpty();
        await source.Received(2).ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>());
    }

    private static (CorpusStatisticsActor Actor, IActorStateManager StateManager, IDatabase Database) CreateActorWithMockStateAndRedis(
        IAuthoritativeEventStreamReader? source = null, ActorTimerManager? timers = null)
    {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        IDatabase db = Substitute.For<IDatabase>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);

        ActorHost host = ActorHost.CreateForTest<CorpusStatisticsActor>(
            new ActorTestOptions { ActorId = new ActorId(TenantId), TimerManager = timers ?? Substitute.For<ActorTimerManager>() });

        if (source is null)
        {
            source = Substitute.For<IAuthoritativeEventStreamReader>();
            source.ReadAsync(Arg.Any<AggregateIdentity>(), Arg.Any<CancellationToken>()).Returns(
                new AuthoritativeStreamReadResult(StreamAt(DateTimeOffset.UtcNow, Registration([]), Status(TenantStatus.Active)), null));
        }

        CorpusStatisticsActor actor = new(host, redis, NullLogger<CorpusStatisticsActor>.Instance,
            new CommittedTenantAdmissionReader(() => source, TimeProvider.System), TimeProvider.System);

        PropertyInfo? prop = typeof(Actor).GetProperty("StateManager", BindingFlags.Public | BindingFlags.Instance);
        prop?.SetValue(actor, stateManager);

        return (actor, stateManager, db);
    }

    private static RedisResult CreateFtInfoRaw(string documentCount, string documentTableSizeMb)
        => RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("num_docs")),
            RedisResult.Create(new RedisValue(documentCount)),
            RedisResult.Create(new RedisValue("doc_table_size_mb")),
            RedisResult.Create(new RedisValue(documentTableSizeMb)),
        ]);

    private static void SetupExistingState(IActorStateManager stateManager, CorpusStatistics stats)
    {
        stateManager.TryGetStateAsync<CorpusStatistics>("corpusStats", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<CorpusStatistics>(true, stats));
    }
}
