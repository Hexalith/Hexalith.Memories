// <copyright file="CleanupActivityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Activities.Indexing;

using Dapr.Workflow;

using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public class CleanupActivityTests
{
    // --- CleanupSyntacticActivity ---

    [Fact]
    public async Task RevisionCompensationRequiresCaseBeforeAnyMutation()
    {
        var redis = Substitute.For<IConnectionMultiplexer>();
        var graph = Substitute.For<IGraphQueryBuilder>();
        var input = new CleanupInput("mu-001", "tenant-1") { CaseId = " ", Revision = new(1, 1, 1) };
        await Should.ThrowAsync<ArgumentException>(() => new CleanupGraphActivity(redis, graph, Substitute.For<ILogger<CleanupGraphActivity>>()).RunAsync(null!, input));
        await Should.ThrowAsync<ArgumentException>(() => new CleanupSemanticActivity(redis, Substitute.For<ILogger<CleanupSemanticActivity>>()).RunAsync(null!, input));
        await Should.ThrowAsync<ArgumentException>(() => new CleanupSyntacticActivity(redis, Substitute.For<ILogger<CleanupSyntacticActivity>>()).RunAsync(null!, input));
        graph.ReceivedCalls().ShouldBeEmpty();
        redis.GetDatabase().ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task CleanupSyntactic_ShouldDeleteRedisHashKey()
    {
        IDatabase db = Substitute.For<IDatabase>();
        StubHashDeletion(db, 1);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        CleanupSyntacticActivity activity = new(redis, Substitute.For<ILogger<CleanupSyntacticActivity>>());

        await activity.RunAsync(
            Substitute.For<WorkflowActivityContext>(),
            new CleanupInput("mu-001", "tenant-1"));

        await AssertGuardedDeletionAsync(db, IndexSchemaDefinitions.BuildSyntacticKey("tenant-1", "mu-001"));
    }

    [Fact]
    public async Task CleanupSyntactic_KeyDoesNotExist_ShouldNotThrow()
    {
        IDatabase db = Substitute.For<IDatabase>();
        StubHashDeletion(db, 0);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        CleanupSyntacticActivity activity = new(redis, Substitute.For<ILogger<CleanupSyntacticActivity>>());

        bool result = await activity.RunAsync(
            Substitute.For<WorkflowActivityContext>(),
            new CleanupInput("mu-001", "tenant-1"));

        result.ShouldBeFalse(); // Key didn't exist — idempotent
    }

    // --- CleanupSemanticActivity ---

    [Fact]
    public async Task CleanupSemantic_ShouldDeleteRedisVectorHashKey()
    {
        IDatabase db = Substitute.For<IDatabase>();
        StubHashDeletion(db, 1);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        CleanupSemanticActivity activity = new(redis, Substitute.For<ILogger<CleanupSemanticActivity>>());

        await activity.RunAsync(
            Substitute.For<WorkflowActivityContext>(),
            new CleanupInput("mu-001", "tenant-1"));

        await AssertGuardedDeletionAsync(db, IndexSchemaDefinitions.BuildSemanticKey("tenant-1", "mu-001"));
    }

    [Fact]
    public async Task CleanupSemantic_DeletesBothHashes_Idempotent()
    {
        // Story 9.2 Task 4.7: compensation must delete BOTH the raw and NL semantic hashes. DEL is a
        // no-op on missing keys so the NL hash absence (SourceType != Event) does not fail compensation.
        IDatabase db = Substitute.For<IDatabase>();
        StubHashDeletion(db, 1);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        CleanupSemanticActivity activity = new(redis, Substitute.For<ILogger<CleanupSemanticActivity>>());

        await activity.RunAsync(
            Substitute.For<WorkflowActivityContext>(),
            new CleanupInput("mu-001", "tenant-1"));

        await AssertGuardedDeletionAsync(db, IndexSchemaDefinitions.BuildSemanticKey("tenant-1", "mu-001"));
        await AssertGuardedDeletionAsync(db, IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey("tenant-1", "mu-001"));
    }

    [Fact]
    public async Task CleanupSemantic_KeyDoesNotExist_ShouldNotThrow()
    {
        IDatabase db = Substitute.For<IDatabase>();
        StubHashDeletion(db, 0);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        CleanupSemanticActivity activity = new(redis, Substitute.For<ILogger<CleanupSemanticActivity>>());

        bool result = await activity.RunAsync(
            Substitute.For<WorkflowActivityContext>(),
            new CleanupInput("mu-001", "tenant-1"));

        result.ShouldBeFalse(); // Idempotent
    }

    // --- CleanupGraphActivity ---

    [Fact]
    public async Task CleanupGraph_ShouldCallBuildDeleteMemoryUnitNode()
    {
        IGraphQueryBuilder builder = Substitute.For<IGraphQueryBuilder>();
        builder.BuildDeleteMemoryUnitNode(Arg.Any<string>())
            .Returns(("MATCH (m:MemoryUnit {id: $id}) DETACH DELETE m", new Dictionary<string, object> { ["id"] = "mu-001" }));
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb();
        CleanupGraphActivity activity = new(falkorDb, builder, Substitute.For<ILogger<CleanupGraphActivity>>());

        await activity.RunAsync(
            Substitute.For<WorkflowActivityContext>(),
            new CleanupInput("mu-001", "tenant-1"));

        builder.Received(1).BuildDeleteMemoryUnitNode("mu-001");
    }

    [Fact]
    public async Task CleanupGraph_NodeDoesNotExist_ShouldNotThrow()
    {
        IGraphQueryBuilder builder = Substitute.For<IGraphQueryBuilder>();
        builder.BuildDeleteMemoryUnitNode(Arg.Any<string>())
            .Returns(("MATCH (m:MemoryUnit {id: $id}) DETACH DELETE m", new Dictionary<string, object> { ["id"] = "mu-001" }));
        (IConnectionMultiplexer falkorDb, _) = CreateMockFalkorDb();
        CleanupGraphActivity activity = new(falkorDb, builder, Substitute.For<ILogger<CleanupGraphActivity>>());

        // MATCH+DELETE on non-existent node is a no-op in FalkorDB — should not throw
        bool result = await activity.RunAsync(
            Substitute.For<WorkflowActivityContext>(),
            new CleanupInput("mu-nonexistent", "tenant-1"));

        result.ShouldBeTrue();
    }

    private static void StubHashDeletion(IDatabase db, int count)
        => db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create((RedisValue)count));

    private static Task<RedisResult> AssertGuardedDeletionAsync(IDatabase db, RedisKey key)
        => db.Received(1).ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("projectionSourceVersion", StringComparison.Ordinal)),
            Arg.Is<RedisKey[]>(keys => keys!.Contains(key)), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>());

    private static (IConnectionMultiplexer, IDatabase) CreateMockFalkorDb()
    {
        IDatabase db = Substitute.For<IDatabase>();
        IConnectionMultiplexer falkorDb = Substitute.For<IConnectionMultiplexer>();
        falkorDb.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);

        RedisResult fakeResult = RedisResult.Create(
        [
            RedisResult.Create(Array.Empty<RedisResult>()),
            RedisResult.Create(Array.Empty<RedisResult>()),
            RedisResult.Create(
            [
                RedisResult.Create(new RedisValue("Nodes deleted: 0")),
                RedisResult.Create(new RedisValue("Relationships deleted: 0")),
                RedisResult.Create(new RedisValue("Cached execution: 0")),
                RedisResult.Create(new RedisValue("Query internal execution time: 0.1 milliseconds")),
            ]),
        ]);

        db.ExecuteAsync(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns(fakeResult);
        db.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(fakeResult);

        return (falkorDb, db);
    }
}
