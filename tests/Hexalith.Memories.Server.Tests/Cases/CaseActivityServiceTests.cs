namespace Hexalith.Memories.Server.Tests.Cases;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

using StackExchange.Redis;

public class CaseActivityServiceTests
{
    [Fact]
    public async Task RecordEventAsync_ShouldPassScopedKeysAndFieldsToRedis()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        bool result = await service.RecordEventAsync(
            "tenant-1", "case-001",
            CaseActivityEventType.MemoryUnitIngested,
            "user-123", "Unit indexed", "mu-abc");

        // Assert
        result.ShouldBeTrue();
        var call = db.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        var keys = (RedisKey[])call.GetArguments()[1]!;
        keys.ShouldBe(["tenant-1:case:case-001:activity", "tenant-1:case:case-001:activity:summary", "tenant-1:case:case-001:failed-units-closed", TenantIngestionOwnership.Fence("tenant-1")]);
        var arguments = (RedisValue[])call.GetArguments()[2]!;
        arguments[0].ShouldBe((RedisValue)CaseActivityOptions.DefaultStreamMaxLength);
        arguments[5..].ShouldBe(["type", "memoryUnitIngested", "actor", "user-123", "description", "Unit indexed", "memoryUnitId", "mu-abc"]);
    }

    [Fact]
    public async Task RecordEventAsync_WhenIngestionFailed_ShouldRequestCountIncrement()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        bool result = await service.RecordEventAsync(
            "tenant-1", "case-001",
            CaseActivityEventType.IngestionFailed,
            "system", "Failed", "mu-abc");

        // Assert
        result.ShouldBeTrue();
        var call = db.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        var arguments = (RedisValue[])call.GetArguments()[2]!;
        arguments[1..5].ShouldBe(["1", "failedCount", "failedCountReconciled", "lastActivityUnixMilliseconds"]);
    }

    [Fact]
    public async Task RecordEventAsync_WhenMemoryUnitIdIsNull_ShouldNotIncludeField()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        await service.RecordEventAsync(
            "tenant-1", "case-001",
            CaseActivityEventType.CaseCreated,
            "system", "Case created", null);

        // Assert
        var call = db.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        var arguments = (RedisValue[])call.GetArguments()[2]!;
        arguments[5..].ShouldBe(["type", "caseCreated", "actor", "system", "description", "Case created"]);
    }

    [Fact]
    public async Task RecordEventAsync_OnException_ShouldReturnFalseAndNotThrow()
    {
        // Arrange
        IDatabase db = Substitute.For<IDatabase>();
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);

        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, CommandFlags.None, "Connection refused"));

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        bool result = await service.RecordEventAsync(
            "tenant-1", "case-001",
            CaseActivityEventType.CaseCreated,
            "system", "Case created", null);

        // Assert
        result.ShouldBeFalse();
    }

    [Fact]
    public async Task GetRecentActivityAsync_ShouldReturnParsedEvents()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        StreamEntry[] fakeEntries =
        [
            CreateStreamEntry("1712345678901-0", "memoryUnitIngested", "user-1", "Ingested", "mu-1"),
            CreateStreamEntry("1712345678900-0", "caseCreated", "system", "Created", null),
        ];
        db.StreamRangeAsync(
            Arg.Any<RedisKey>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<int?>(),
            Arg.Is<Order>(o => o == Order.Descending),
            Arg.Any<CommandFlags>())
            .Returns(_ => fakeEntries);

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        List<CaseActivityEvent> events = await service.GetRecentActivityAsync("tenant-1", "case-001");

        // Assert
        events.Count.ShouldBe(2);
        events[0].Id.ShouldBe("1712345678901-0");
        events[0].EventType.ShouldBe(CaseActivityEventType.MemoryUnitIngested);
        events[0].Actor.ShouldBe("user-1");
        events[0].MemoryUnitId.ShouldBe("mu-1");
        events[0].Timestamp.ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(1712345678901));
        events[1].EventType.ShouldBe(CaseActivityEventType.CaseCreated);
        events[1].MemoryUnitId.ShouldBeNull();
    }

    [Fact]
    public async Task GetRecentActivityAsync_WhenStreamDoesNotExist_ShouldReturnEmptyList()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.StreamRangeAsync(
            Arg.Any<RedisKey>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<int?>(),
            Arg.Any<Order>(),
            Arg.Any<CommandFlags>())
            .Returns(_ => Array.Empty<StreamEntry>());

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        List<CaseActivityEvent> events = await service.GetRecentActivityAsync("tenant-1", "case-001");

        // Assert
        events.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetRecentActivityAsync_OnException_ShouldReturnEmptyListAndNotThrow()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.StreamRangeAsync(
            Arg.Any<RedisKey>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<int?>(),
            Arg.Any<Order>(),
            Arg.Any<CommandFlags>())
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "Connection refused"));

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        List<CaseActivityEvent> events = await service.GetRecentActivityAsync("tenant-1", "case-001");

        // Assert
        events.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(int.MaxValue, 500)]
    [InlineData(50, 50)]
    public async Task GetRecentActivityAsync_ShouldClampMaxEvents(int input, int expected)
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.StreamRangeAsync(
            Arg.Any<RedisKey>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<int?>(),
            Arg.Any<Order>(),
            Arg.Any<CommandFlags>())
            .Returns(_ => Array.Empty<StreamEntry>());

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        await service.GetRecentActivityAsync("tenant-1", "case-001", input);

        // Assert
        await db.Received(1).StreamRangeAsync(
            Arg.Any<RedisKey>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            Arg.Is<int?>(c => c == expected),
            Arg.Any<Order>(),
            Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task GetFailedCountAsync_ShouldReadSummaryWithoutScanningStream()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync("tenant-1:case:case-001:activity:summary", Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns([(RedisValue)"2", (RedisValue)"1"]);

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        int count = await service.GetFailedCountAsync("tenant-1", "case-001");

        // Assert
        count.ShouldBe(2);
        await db.DidNotReceiveWithAnyArgs().StreamRangeAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task GetFailedCountAsync_WhenStreamDoesNotExist_ShouldReturnZero()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync("tenant-1:case:case-001:activity:summary", "failedCount", Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        db.StreamRangeAsync(
            "tenant-1:case:case-001:activity",
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<int?>(),
            Arg.Any<Order>(),
            Arg.Any<CommandFlags>())
            .Returns([]);

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        int count = await service.GetFailedCountAsync("tenant-1", "case-001");

        // Assert
        count.ShouldBe(0);
    }

    [Fact]
    public async Task GetFailedCountAsync_WhenSummaryMissing_BackfillsFromStream()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync("tenant-1:case:case-001:activity:summary", "failedCount", Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        db.StreamRangeAsync(
            "tenant-1:case:case-001:activity",
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            null,
            Order.Ascending,
            Arg.Any<CommandFlags>())
            .Returns(
            [
                CreateStreamEntry("1712345678900-0", "ingestionFailed", "system", "Failed", "mu-1"),
                CreateStreamEntry("1712345678901-0", "memoryUnitIngested", "system", "Ingested", "mu-2"),
                CreateStreamEntry("1712345678902-0", "ingestionFailed", "system", "Failed", "mu-3"),
            ]);

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        int count = await service.GetFailedCountAsync("tenant-1", "case-001");

        // Assert
        count.ShouldBe(2);
        await db.CreateTransaction().Received(1).HashSetAsync(
            "tenant-1:case:case-001:activity:summary",
            Arg.Is<HashEntry[]>(fields => fields.Contains(new HashEntry("failedCount", 2))
                && fields.Contains(new HashEntry("failedCountReconciled", "1"))),
            Arg.Any<CommandFlags>());
        await db.CreateTransaction().Received(1).HashSetAsync(
            "tenant-1:case:case-001:activity:summary",
            "lastActivityUnixMilliseconds",
            "1712345678902",
            Arg.Any<When>(),
            Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task GetFailedCountAsync_OnException_ShouldReturnZeroAndNotThrow()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .ThrowsAsync(new RedisTimeoutException(StackExchange.Redis.CommandFlags.None, "Timed out", CommandStatus.Unknown));

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        int count = await service.GetFailedCountAsync("tenant-1", "case-001");

        // Assert
        count.ShouldBe(0);
    }

    [Fact]
    public async Task GetLastActivityTimestampAsync_ShouldReturnTimestampOfMostRecentEvent()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync(
            "tenant-1:case:case-001:activity:summary",
            "lastActivityUnixMilliseconds",
            Arg.Any<CommandFlags>())
            .Returns(new RedisValue("1712345678901"));

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        DateTimeOffset? timestamp = await service.GetLastActivityTimestampAsync("tenant-1", "case-001");

        // Assert
        timestamp.ShouldNotBeNull();
        timestamp.Value.ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(1712345678901));
        await db.DidNotReceiveWithAnyArgs().StreamRangeAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task GetLastActivityTimestampAsync_WhenStreamEmpty_ShouldReturnNull()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync(
            "tenant-1:case:case-001:activity:summary",
            "lastActivityUnixMilliseconds",
            Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        db.StreamRangeAsync(
            "tenant-1:case:case-001:activity",
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            Arg.Any<int?>(),
            Arg.Any<Order>(),
            Arg.Any<CommandFlags>())
            .Returns([]);

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        DateTimeOffset? timestamp = await service.GetLastActivityTimestampAsync("tenant-1", "case-001");

        // Assert
        timestamp.ShouldBeNull();
    }

    [Fact]
    public async Task GetLastActivityTimestampAsync_WhenSummaryMissing_BackfillsFromStream()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync(
            "tenant-1:case:case-001:activity:summary",
            "lastActivityUnixMilliseconds",
            Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        db.StreamRangeAsync(
            "tenant-1:case:case-001:activity",
            Arg.Any<RedisValue?>(),
            Arg.Any<RedisValue?>(),
            null,
            Order.Ascending,
            Arg.Any<CommandFlags>())
            .Returns(
            [
                CreateStreamEntry("1712345678900-0", "caseCreated", "system", "Created", null),
                CreateStreamEntry("1712345678905-0", "memoryUnitIngested", "system", "Ingested", "mu-1"),
            ]);

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        DateTimeOffset? timestamp = await service.GetLastActivityTimestampAsync("tenant-1", "case-001");

        // Assert
        timestamp.ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(1712345678905));
        await db.CreateTransaction().Received(1).HashSetAsync(
            "tenant-1:case:case-001:activity:summary",
            Arg.Is<HashEntry[]>(fields => fields.Contains(new HashEntry("failedCount", 0))
                && fields.Contains(new HashEntry("failedCountReconciled", "1"))),
            Arg.Any<CommandFlags>());
        await db.CreateTransaction().Received(1).HashSetAsync(
            "tenant-1:case:case-001:activity:summary",
            "lastActivityUnixMilliseconds",
            "1712345678905",
            Arg.Any<When>(),
            Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task GetLastActivityTimestampAsync_OnException_ShouldReturnNullAndNotThrow()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "Connection refused"));

        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);

        // Act
        DateTimeOffset? timestamp = await service.GetLastActivityTimestampAsync("tenant-1", "case-001");

        // Assert
        timestamp.ShouldBeNull();
    }

    [Theory]
    [InlineData(CaseActivityEventType.MemoryUnitIngested, "Memory unit mu-1 indexed from {0}", "Memory unit mu-1 indexed")]
    [InlineData(CaseActivityEventType.IngestionFailed, "Ingestion failed for {0} at stage fetching", "Memory unit mu-1 failed")]
    public async Task LegacyUrlDescriptionsAreSafeOnReadAndRedelivery(CaseActivityEventType type, string format, string expected)
    {
        string legacy = string.Format(format, "https://example.test/synthetic-path?sig=synthetic-query");
        (IConnectionMultiplexer redis, IDatabase db) = CreateMockRedis();
        db.StreamRangeAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue?>(), Arg.Any<RedisValue?>(),
                Arg.Any<int?>(), Order.Descending, Arg.Any<CommandFlags>())
            .Returns([CreateStreamEntry("1712345678901-0", type.ToString(), "actor", legacy, "mu-1")]);
        CaseActivityService service = new(redis, NullLogger<CaseActivityService>.Instance);
        (await service.GetRecentActivityAsync("tenant-a", "case-a")).Single().Description.ShouldBe(expected);

        (await service.RecordEventAsync("tenant-a", "case-a", type, "actor", legacy, "mu-1")).ShouldBeTrue();
        var append = db.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        var arguments = (RedisValue[])append.GetArguments()[2]!;
        arguments[9..11].ShouldBe(["description", expected]);
    }

    private static StreamEntry CreateStreamEntry(string id, string type, string actor, string description, string? memoryUnitId)
    {
        List<NameValueEntry> values =
        [
            new NameValueEntry("type", type),
            new NameValueEntry("actor", actor),
            new NameValueEntry("description", description),
        ];

        if (memoryUnitId is not null)
        {
            values.Add(new NameValueEntry("memoryUnitId", memoryUnitId));
        }

        return new StreamEntry(id, [.. values]);
    }

    private static (IConnectionMultiplexer, IDatabase) CreateMockRedis()
    {
        IDatabase db = Substitute.For<IDatabase>();
        var transaction = Substitute.For<ITransaction>();
        transaction.ExecuteAsync(Arg.Any<CommandFlags>()).Returns(true);
        db.CreateTransaction(Arg.Any<object>()).Returns(transaction);
        db.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns([RedisValue.Null, RedisValue.Null]);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        return (redis, db);
    }
}
