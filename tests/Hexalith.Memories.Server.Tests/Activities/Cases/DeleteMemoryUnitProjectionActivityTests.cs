// <copyright file="DeleteMemoryUnitProjectionActivityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Activities.Cases;

using Dapr.Workflow;

using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Story 21.2 AC1 failure injection at the memory-unit projection boundaries. The activity must
/// keep the syntactic hash until vector, natural-language vector, and graph deletes succeed so a
/// retried/replayed cleanup can converge, and re-running against already-deleted keys must be a
/// no-op rather than an error.
/// </summary>
public class DeleteMemoryUnitProjectionActivityTests
{
    [Fact]
    public async Task RunAsync_HappyPath_ShouldDeleteAnnotationsBeforeTargetAndSyntacticHashLast()
    {
        // Arrange
        (IConnectionMultiplexer redis, IDatabase redisDb) = CreateMockRedis();
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb();
        IGraphQueryBuilder builder = CreateMockBuilder();
        DeleteMemoryUnitProjectionActivity activity = new(redis, falkorDb, builder, workflowClient: Substitute.For<IDaprWorkflowClient>());
        MemoryUnitDeletionProjectionInput input = new("tenant-1", "case-001", "mu-001", ["ann-001"]);

        // Act
        bool result = await activity.RunAsync(Substitute.For<WorkflowActivityContext>(), input);

        // Assert
        result.ShouldBeTrue();
        Received.InOrder(() =>
        {
            builder.BuildCheckUnitErasure("case-001", "ann-001", false);
            builder.BuildCheckUnitErasure("case-001", "mu-001", false);
            builder.BuildCheckUnitErasure("case-001", "ann-001", true);
            builder.BuildEraseUnitProjections("case-001", "ann-001");
            redisDb.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Is<RedisKey[]>(keys => keys.Contains((RedisKey)IndexSchemaDefinitions.BuildSemanticKey("tenant-1", "ann-001"))),
                Arg.Is<RedisValue[]>(args => IsErasure(args, "ann-001", 0)), Arg.Any<CommandFlags>());
            builder.BuildCheckUnitErasure("case-001", "mu-001", true);
            builder.BuildEraseUnitProjections("case-001", "mu-001");
            redisDb.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Is<RedisKey[]>(keys => keys.Contains((RedisKey)IndexSchemaDefinitions.BuildSemanticKey("tenant-1", "mu-001"))),
                Arg.Is<RedisValue[]>(args => IsErasure(args, "mu-001", 0)), Arg.Any<CommandFlags>());
        });
    }

    [Fact]
    public async Task RunAsync_VectorDeleteFails_ShouldKeepSyntacticHashForRetry()
    {
        // Arrange — inject a failure at the semantic vector boundary.
        (IConnectionMultiplexer redis, IDatabase redisDb) = CreateMockRedis();
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb();
        IGraphQueryBuilder builder = CreateMockBuilder();
        DeleteMemoryUnitProjectionActivity activity = new(redis, falkorDb, builder, workflowClient: Substitute.For<IDaprWorkflowClient>());
        MemoryUnitDeletionProjectionInput input = new("tenant-1", "case-001", "mu-001", []);

        redisDb.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(),
                Arg.Is<RedisValue[]>(args => IsErasure(args, "mu-001", -1)), Arg.Any<CommandFlags>())
            .Returns(Task.FromException<RedisResult>(new RedisConnectionException(ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "Vector delete failed")));

        // Act / Assert — the failure surfaces for workflow retry and the syntactic hash survives,
        // so a replayed cleanup still finds the record and converges instead of diverging silently.
        _ = await Should.ThrowAsync<RedisConnectionException>(
            () => activity.RunAsync(Substitute.For<WorkflowActivityContext>(), input));

        await redisDb.DidNotReceive().KeyDeleteAsync(
            Arg.Is<RedisKey>(k => k!.ToString() == IndexSchemaDefinitions.BuildSyntacticKey("tenant-1", "mu-001")),
            Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task RunAsync_RerunAfterKeysAlreadyDeleted_ShouldConvergeIdempotently()
    {
        // Arrange — every key is already gone (KeyDelete returns false), as after a replayed retry.
        (IConnectionMultiplexer redis, IDatabase redisDb) = CreateMockRedis();
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb();
        IGraphQueryBuilder builder = CreateMockBuilder();
        DeleteMemoryUnitProjectionActivity activity = new(redis, falkorDb, builder, workflowClient: Substitute.For<IDaprWorkflowClient>());
        MemoryUnitDeletionProjectionInput input = new("tenant-1", "case-001", "mu-001", ["ann-001"]);

        redisDb.KeyDeleteAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(false);

        // Act
        bool result = await activity.RunAsync(Substitute.For<WorkflowActivityContext>(), input);

        // Assert — re-running the cleanup converges without errors or duplicated side effects.
        result.ShouldBeTrue();
    }

    private static IGraphQueryBuilder CreateMockBuilder()
    {
        IGraphQueryBuilder builder = Substitute.For<IGraphQueryBuilder>();
        builder.BuildCheckUnitErasure(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(call => new GraphQueryBuilder().BuildCheckUnitErasure(call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<bool>(2)));
        builder.BuildEraseUnitProjections(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => new GraphQueryBuilder().BuildEraseUnitProjections(call.ArgAt<string>(0), call.ArgAt<string>(1)));
        return builder;
    }

    private static (IConnectionMultiplexer, IDatabase) CreateMockRedis()
    {
        IDatabase db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>()).Returns(RedisResult.Create(1L));
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(),
            Arg.Is<RedisValue[]>(args => args.Length > 16 && args[16] == "observe"), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create(RedisValue.EmptyString));
        db.ScriptEvaluateAsync(Arg.Is<string>(script => script.EndsWith("return observeRetries(ARGV[1])", StringComparison.Ordinal)),
            Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>()).Returns(RedisResult.Create(Array.Empty<RedisResult>()));
        foreach (string unit in new[] { "mu-001", "ann-001" })
        {
            string authority = UnitOwnershipAuthority.Serialize(new UnitOwnershipRecord(
                "historical-v2", "tenant-1", unit, Guid.NewGuid().ToString("N"),
                UnitOwnershipAuthority.Producer("owned-fixture-workflow", unit, "case-001"),
                "owned-unit-inventory:" + unit, "owned-disposable-fixture-writers-excluded"));
            db.StringGetAsync((RedisKey)SourcePublicationVisibility.KeyProvenance("tenant-1", unit), Arg.Any<CommandFlags>()).Returns((RedisValue)authority);
            db.StringGetAsync((RedisKey)UnitOwnershipAuthority.Key("tenant-1", unit), Arg.Any<CommandFlags>()).Returns((RedisValue)authority);
        }
        db.SetMembersAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(Array.Empty<RedisValue>());
        db.SortedSetScanAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<int>(), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CommandFlags>()).Returns(EmptyQueue());
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        return (redis, db);
    }

    private static (IConnectionMultiplexer, IDatabase) CreateMockFalkorDb()
    {
        IDatabase db = Substitute.For<IDatabase>();
        IConnectionMultiplexer falkorDb = Substitute.For<IConnectionMultiplexer>();
        falkorDb.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);

        RedisResult fakeGraphResult = CreateFalkorDbResult();
        db.ExecuteAsync(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(fakeGraphResult);
        db.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(fakeGraphResult);

        return (falkorDb, db);
    }

    private static async IAsyncEnumerable<SortedSetEntry> EmptyQueue()
    {
        await Task.CompletedTask;
        yield break;
    }

    private static bool IsErasure(RedisValue[]? args, string unit, int witnesses)
        => args is { Length: 33 } && args[18].HasValue && args[18] == args[19] && args[20] == RedisValue.EmptyString && args[1] == unit && args[5] == IndexSchemaDefinitions.BuildSyntacticKey("tenant-1", unit)
            && args[11] == IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey("tenant-1", unit)
            && args[16] == "erase" && args[17] == "case-001"
            && args[24] == PersistFailedUnitActivity.BuildHashKey("tenant-1", unit)
            && args[25] == PersistFailedUnitActivity.BuildSortedSetKey("tenant-1", "case-001")
            && args[28] == SourceInventoryStore.RetryCandidates("tenant-1", "case-001")
            && args[29] == PersistFailedUnitActivity.BuildDeliveryKey("tenant-1", unit)
            // The multi-unit cascade supplies an empty independent registry snapshot.
            // A standalone target checks the registry directly in its atomic command.
            && args[30] == witnesses
            && args[31] == TenantIngestionOwnership.FileCandidates("tenant-1")
            && args[32] == TenantIngestionOwnership.ProjectionPrefix("case-001") + unit;

    private static RedisResult CreateFalkorDbResult() => RedisResult.Create(
    [
        RedisResult.Create([RedisResult.Create([RedisResult.Create((RedisValue)1), RedisResult.Create((RedisValue)"scope")])]),
        RedisResult.Create([RedisResult.Create([RedisResult.Create([RedisResult.Create((RedisValue)2), RedisResult.Create((RedisValue)"unit")])])]),
        RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("Nodes created: 0")),
            RedisResult.Create(new RedisValue("Properties set: 0")),
            RedisResult.Create(new RedisValue("Relationships created: 0")),
            RedisResult.Create(new RedisValue("Cached execution: 0")),
            RedisResult.Create(new RedisValue("Query internal execution time: 0.1 milliseconds")),
        ]),
    ]);
}
