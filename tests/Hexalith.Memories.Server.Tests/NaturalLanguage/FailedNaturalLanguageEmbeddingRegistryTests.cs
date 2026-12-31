// <copyright file="FailedNaturalLanguageEmbeddingRegistryTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.NaturalLanguage;

using System.Net;
using System.Text.Json;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.NaturalLanguage;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public class FailedNaturalLanguageEmbeddingRegistryTests
{
    [Fact]
    public void SerializeRecord_RoundTripsAllFields()
    {
        FailedNaturalLanguageEmbeddingRecord record = new(
            TenantId: "tenant-a",
            MemoryUnitId: "mu-1",
            TruncatedRawJsonPayload: "{\"foo\":\"bar\"}",
            EventType: "TestEventV1",
            AggregateType: "Account",
            CaseId: "case-1",
            EmbeddingProvider: "openai",
            EmbeddingModel: "text-embedding-3-small",
            EmbeddingDimensions: 1536,
            QueuedAtTicks: 1_000_000,
            Attempts: 2);

        string json = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record);
        FailedNaturalLanguageEmbeddingRecord? roundTripped = FailedNaturalLanguageEmbeddingRegistry.TryDeserialize(json);

        roundTripped.ShouldNotBeNull();
        roundTripped!.TenantId.ShouldBe("tenant-a");
        roundTripped.MemoryUnitId.ShouldBe("mu-1");
        roundTripped.TruncatedRawJsonPayload.ShouldBe("{\"foo\":\"bar\"}");
        roundTripped.Attempts.ShouldBe(2);
        roundTripped.QueuedAtTicks.ShouldBe(1_000_000);
    }

    [Fact]
    public void TryDeserialize_Garbage_ReturnsNull()
    {
        FailedNaturalLanguageEmbeddingRegistry.TryDeserialize("not json at all").ShouldBeNull();
    }

    [Fact]
    public void LiveKeyPrefix_IsTenantScoped()
    {
        string key = FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-a");
        key.ShouldBe("nl-embedding-retry:tenant-a");
    }

    [Fact]
    public void DeadKeyPrefix_IsTenantScoped()
    {
        string key = FailedNaturalLanguageEmbeddingRegistry.DeadKey("tenant-a");
        key.ShouldBe("nl-embedding-retry-dead:tenant-a");
    }

    [Fact]
    public void EnqueueDequeueRoundTrip_StoresIdsPlusBoundedPayload_NotFullPayload()
    {
        // Pre-mortem Failure δ regression: record size is bounded by the truncation at enqueue time.
        string fourKb = new string('A', 4096);
        FailedNaturalLanguageEmbeddingRecord record = new(
            TenantId: "tenant-a",
            MemoryUnitId: "mu-1",
            TruncatedRawJsonPayload: fourKb,
            EventType: "E",
            AggregateType: null,
            CaseId: "c",
            EmbeddingProvider: "p",
            EmbeddingModel: "m",
            EmbeddingDimensions: 3,
            QueuedAtTicks: 10,
            Attempts: 0);

        string serialized = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record);
        // 4KB payload + envelope ≤ ~4.5KB — the Task 8.1 fallback shape cap.
        serialized.Length.ShouldBeLessThan(5 * 1024);
    }

    [Fact]
    public void PayloadKeys_AreTenantScoped()
    {
        FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey("tenant-a")
            .ShouldBe("nl-embedding-retry-payload:tenant-a");
        FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey("tenant-a")
            .ShouldBe("nl-embedding-retry-dead-payload:tenant-a");
    }

    [Fact]
    public async Task EnqueueAsync_UsesMemoryUnitMemberAndPayloadHash()
    {
        IDatabase db = CreateDatabase();
        var record = CreateRecord("mu-1", 10);
        await CreateRegistry(db).EnqueueAsync(record, CancellationToken.None);
        await AssertMoveAsync(db, "enqueue", record, 1);
    }

    [Fact]
    public async Task EnqueueAsync_WhenDuplicateMemoryUnit_UsesStableMember()
    {
        IDatabase db = CreateDatabase();
        var record = CreateRecord("mu-1", 10);
        var registry = CreateRegistry(db);
        await registry.EnqueueAsync(record, CancellationToken.None);
        await registry.EnqueueAsync(record with { QueuedAtTicks = 20, Attempts = 2 }, CancellationToken.None);
        await AssertMoveAsync(db, "enqueue", record, 2);
    }

    [Fact]
    public async Task DequeueBatchAsync_SkipsCorruptPayloadsAndCleansLiveMembers()
    {
        IDatabase db = CreateDatabase();
        FailedNaturalLanguageEmbeddingRecord valid = CreateRecord("mu-2", queuedAtTicks: 20);
        db.SortedSetRangeByRankAsync(
            FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-a"),
            0,
            9,
            Order.Ascending,
            Arg.Any<CommandFlags>())
            .Returns([new RedisValue("mu-1"), new RedisValue("mu-2")]);
        db.HashGetAsync(
            FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey("tenant-a"),
            Arg.Is<RedisValue[]>(values => values!.SequenceEqual(new RedisValue[] { "mu-1", "mu-2" })),
            Arg.Any<CommandFlags>())
            .Returns([new RedisValue("not json"), new RedisValue(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(valid))]);
        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(db);

        IReadOnlyList<FailedNaturalLanguageEmbeddingRecord> records = await registry
            .DequeueBatchAsync("tenant-a", 10, CancellationToken.None);

        records.Count.ShouldBe(1);
        records[0].MemoryUnitId.ShouldBe("mu-2");
        await db.Received(1).ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("redis.call('HDEL',KEYS[2]", StringComparison.Ordinal)),
            Arg.Is<RedisKey[]>(keys => keys[0] == FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-a")),
            Arg.Is<RedisValue[]>(values => values[0] == "mu-1" && values[1] == "10" && values[2] == "1" && values[3] == "not json"), Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task DequeueBatchAsync_WithLegacyJsonMember_ReturnsRecord()
    {
        IDatabase db = CreateDatabase();
        FailedNaturalLanguageEmbeddingRecord legacy = CreateRecord("mu-legacy", queuedAtTicks: 10);
        string legacyJson = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(legacy);
        db.SortedSetRangeByRankAsync(
            FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-a"),
            0,
            9,
            Order.Ascending,
            Arg.Any<CommandFlags>())
            .Returns([new RedisValue(legacyJson)]);
        db.HashGetAsync(
            FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey("tenant-a"),
            Arg.Any<RedisValue[]>(),
            Arg.Any<CommandFlags>())
            .Returns([RedisValue.Null]);
        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(db);

        IReadOnlyList<FailedNaturalLanguageEmbeddingRecord> records = await registry
            .DequeueBatchAsync("tenant-a", 10, CancellationToken.None);

        records.Count.ShouldBe(1);
        records[0].MemoryUnitId.ShouldBe("mu-legacy");
        await db.DidNotReceive().SortedSetRemoveAsync(
            Arg.Any<RedisKey>(),
            Arg.Any<RedisValue[]>(),
            Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task CompleteAsync_RemovesStableAndLegacyLiveMembers()
    {
        IDatabase db = CreateDatabase();
        var record = CreateRecord("mu-1", 10);
        await CreateRegistry(db).CompleteAsync(record, CancellationToken.None);
        await AssertMoveAsync(db, "complete", record, 1);
    }

    [Fact]
    public async Task CompleteAsync_WhenPayloadChanged_DoesNotRemoveNewerLiveMember()
    {
        IDatabase db = CreateDatabase();
        FailedNaturalLanguageEmbeddingRecord oldRecord = CreateRecord("mu-1", queuedAtTicks: 10);
        FailedNaturalLanguageEmbeddingRecord newerRecord = oldRecord with { QueuedAtTicks = 20, Attempts = 1 };
        db.HashGetAsync(
            FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey("tenant-a"),
            "mu-1",
            Arg.Any<CommandFlags>())
            .Returns(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(newerRecord));
        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(db);

        await registry.CompleteAsync(oldRecord, CancellationToken.None);

        db.DidNotReceiveWithAnyArgs().CreateTransaction(default);
    }

    [Fact]
    public async Task ExpiryDuringObservationPreventsRequeue()
    {
        using var expiry = new CancellationTokenSource();
        IDatabase db = CreateDatabase();
        var record = CreateRecord("mu-1", 10);
        db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(record.TenantId), record.MemoryUnitId, Arg.Any<CommandFlags>())
            .Returns(_ =>
            {
                expiry.Cancel();
                return Task.FromResult(RedisValue.Null);
            });

        await Should.ThrowAsync<OperationCanceledException>(() => CreateRegistry(db).IncrementAttemptsAsync(record, 5, expiry.Token));
        db.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
    }

    [Fact]
    public async Task IncrementAttemptsAsync_RemovesStableAndLegacyLiveMembers()
    {
        IDatabase db = CreateDatabase();
        var record = CreateRecord("mu-1", 10);
        (await CreateRegistry(db).IncrementAttemptsAsync(record, 5, CancellationToken.None)).ShouldBeFalse();
        await AssertMoveAsync(db, "requeue", record, 1);
    }

    [Fact]
    public async Task IncrementAttemptsAsync_WhenPayloadChanged_DoesNotRemoveNewerLiveMember()
    {
        IDatabase db = CreateDatabase();
        FailedNaturalLanguageEmbeddingRecord oldRecord = CreateRecord("mu-1", queuedAtTicks: 10);
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create(0L));
        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(db);

        bool dead = await registry.IncrementAttemptsAsync(oldRecord, maxAttempts: 5, CancellationToken.None);

        dead.ShouldBeFalse();
        db.DidNotReceiveWithAnyArgs().CreateTransaction(default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ListTenantsWithBacklogAsync_WhenLegacyDiscoveryIsUnavailable_StillUsesTenantBacklogSet(bool primaryConnected)
    {
        IDatabase db = CreateDatabase();
        db.SetMembersAsync(FailedNaturalLanguageEmbeddingRegistry.TenantBacklogKey, Arg.Any<CommandFlags>())
            .Returns([new RedisValue("tenant-a"), new RedisValue("tenant-empty")]);
        db.SortedSetLengthAsync(
            FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-a"),
            Arg.Any<double>(),
            Arg.Any<double>(),
            Arg.Any<Exclude>(),
            Arg.Any<CommandFlags>())
            .Returns(1);
        db.SortedSetLengthAsync(
            FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-empty"),
            Arg.Any<double>(),
            Arg.Any<double>(),
            Arg.Any<Exclude>(),
            Arg.Any<CommandFlags>())
            .Returns(0);
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        EndPoint endpoint = new DnsEndPoint("localhost", 6379);
        IServer server = Substitute.For<IServer>();
        server.IsConnected.Returns(primaryConnected);
        server.KeysAsync(Arg.Any<int>(), Arg.Any<RedisValue>(), Arg.Any<int>(), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CommandFlags>())
            .Returns(_ => throw new RedisServerException("SCAN unavailable"));
        redis.GetEndPoints(Arg.Any<bool>()).Returns([endpoint]);
        redis.GetServer(endpoint, Arg.Any<object?>()).Returns(server);
        FailedNaturalLanguageEmbeddingRegistry registry = new(
            redis,
            Substitute.For<ILogger<FailedNaturalLanguageEmbeddingRegistry>>(),
            Options.Create(new NaturalLanguageDescriptionOptions()), new GrantedWorker());

        List<string> tenants = [];
        await foreach (string tenant in registry.ListTenantsWithBacklogAsync(CancellationToken.None))
        {
            tenants.Add(tenant);
        }

        tenants.ShouldBe(["tenant-a"]);
        await db.Received(1).ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("SREM", StringComparison.Ordinal)),
            Arg.Any<RedisKey[]>(), Arg.Is<RedisValue[]>(values => values[0] == "tenant-empty"), Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task ListTenantsWithBacklogAsync_ScansLegacyKeysOnceAcrossConcurrentPolls()
    {
        IDatabase db = CreateDatabase();
        db.SetMembersAsync(FailedNaturalLanguageEmbeddingRegistry.TenantBacklogKey, Arg.Any<CommandFlags>())
            .Returns([(RedisValue)"tenant-legacy"]);
        db.SortedSetLengthAsync(
            FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-legacy"),
            Arg.Any<double>(),
            Arg.Any<double>(),
            Arg.Any<Exclude>(),
            Arg.Any<CommandFlags>())
            .Returns(1);
        EndPoint endpoint = new DnsEndPoint("localhost", 6379);
        IServer server = Substitute.For<IServer>();
        server.IsConnected.Returns(true);
        server.KeysAsync(
            Arg.Any<int>(),
            FailedNaturalLanguageEmbeddingRegistry.LiveKeyPrefix + "*",
            100,
            Arg.Any<long>(),
            Arg.Any<int>(),
            Arg.Any<CommandFlags>())
            .Returns(AsyncKeys(FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-legacy")));
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        redis.GetEndPoints(Arg.Any<bool>()).Returns([endpoint]);
        redis.GetServer(endpoint, Arg.Any<object?>()).Returns(server);
        bool granted = false;
        FailedNaturalLanguageEmbeddingRegistry registry = new(
            redis,
            Substitute.For<ILogger<FailedNaturalLanguageEmbeddingRegistry>>(),
            Options.Create(new NaturalLanguageDescriptionOptions()), new GrantedWorker(_ => granted));

        (await ReadTenantsAsync()).ShouldBeEmpty();
        granted = true;
        string[][] tenants = await Task.WhenAll(ReadTenantsAsync(), ReadTenantsAsync());

        tenants.ShouldAllBe(result => result.SequenceEqual(new[] { "tenant-legacy" }));
        _ = server.Received(1).KeysAsync(Arg.Any<int>(), FailedNaturalLanguageEmbeddingRegistry.LiveKeyPrefix + "*",
            100, Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CommandFlags>());
        await db.Received(1).ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("SADD", StringComparison.Ordinal)),
            Arg.Any<RedisKey[]>(), Arg.Is<RedisValue[]>(values => values[0] == "tenant-legacy"), Arg.Any<CommandFlags>());

        async Task<string[]> ReadTenantsAsync()
        {
            List<string> result = [];
            await foreach (string tenant in registry.ListTenantsWithBacklogAsync(CancellationToken.None))
            {
                result.Add(tenant);
            }

            return [.. result];
        }
    }

    [Fact]
    public async Task EnqueueAsync_WhenLiveQueueExceedsCap_MovesOverflowToDeadLetter()
    {
        IDatabase db = CreateDatabase();
        ITransaction tx = db.CreateTransaction();
        FailedNaturalLanguageEmbeddingRecord oldRecord = CreateRecord("old-mu", queuedAtTicks: 1);
        db.SortedSetLengthAsync(
            FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-a"),
            Arg.Any<double>(),
            Arg.Any<double>(),
            Arg.Any<Exclude>(),
            Arg.Any<CommandFlags>())
            .Returns(2);
        db.SortedSetRangeByRankAsync(
            FailedNaturalLanguageEmbeddingRegistry.LiveKey("tenant-a"),
            0,
            0,
            Order.Ascending,
            Arg.Any<CommandFlags>())
            .Returns([new RedisValue("old-mu")]);
        db.HashGetAsync(
            FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey("tenant-a"),
            Arg.Is<RedisValue[]>(values => values!.SequenceEqual(new RedisValue[] { "old-mu" })),
            Arg.Any<CommandFlags>())
            .Returns([new RedisValue(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(oldRecord))]);
        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(
            db,
            new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1 });

        await registry.EnqueueAsync(CreateRecord("mu-1", queuedAtTicks: 10), CancellationToken.None);

        await AssertMoveAsync(db, "overflow", oldRecord, 1);
    }

    [Fact]
    public async Task IncrementAttemptsAsync_WhenDeadLetteredAndDeadQueueExceedsCap_TrimsDeadPayloadHash()
    {
        IDatabase db = CreateDatabase();
        ITransaction tx = Substitute.For<ITransaction>();
        tx.ExecuteAsync(Arg.Any<CommandFlags>()).Returns(true);
        db.CreateTransaction(Arg.Any<object?>()).Returns(tx);
        db.SortedSetLengthAsync(
            FailedNaturalLanguageEmbeddingRegistry.DeadKey("tenant-a"),
            Arg.Any<double>(),
            Arg.Any<double>(),
            Arg.Any<Exclude>(),
            Arg.Any<CommandFlags>())
            .Returns(2);
        db.SortedSetRangeByRankAsync(
            FailedNaturalLanguageEmbeddingRegistry.DeadKey("tenant-a"),
            0,
            0,
            Order.Ascending,
            Arg.Any<CommandFlags>())
            .Returns([new RedisValue("old-mu")]);
        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(
            db,
            new NaturalLanguageDescriptionOptions { DeadRetryQueueMaxEntries = 1 });

        bool dead = await registry.IncrementAttemptsAsync(
            CreateRecord("mu-1", queuedAtTicks: 10),
            maxAttempts: 1,
            CancellationToken.None);

        dead.ShouldBeTrue();
        await AssertMoveAsync(db, "dead", CreateRecord("mu-1", 10), 1);
        await db.Received(1).ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("redis.call('HDEL',KEYS[2]", StringComparison.Ordinal)),
            Arg.Is<RedisKey[]>(keys => keys[0] == FailedNaturalLanguageEmbeddingRegistry.DeadKey("tenant-a") && keys[1] == FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey("tenant-a")),
            Arg.Is<RedisValue[]>(values => values[0] == "old-mu" && values[1] == "10"), Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task ExpiryDuringSizeProbePreventsSecondRead()
    {
        using var expiry = new CancellationTokenSource();
        var db = CreateDatabase();
        db.ExecuteAsync("MEMORY", Arg.Any<object[]>()).Returns(_ =>
        {
            expiry.Cancel();
            return Task.FromResult(RedisResult.Create(1L));
        });

        await Should.ThrowAsync<OperationCanceledException>(() => CreateRegistry(db).GetBacklogBytesAsync("tenant-a", expiry.Token));
        await db.Received(1).ExecuteAsync("MEMORY", Arg.Any<object[]>());
    }

    [Fact]
    public async Task GetBacklogBytesAsync_RedisException_ReturnsZero()
    {
        IDatabase db = CreateDatabase();
        db.ExecuteAsync("MEMORY", Arg.Any<object[]>())
            .Returns(Task.FromException<RedisResult>(
                new RedisConnectionException(ConnectionFailureType.SocketFailure, StackExchange.Redis.CommandFlags.None, "redis unavailable")));

        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(db);

        long bytes = await registry.GetBacklogBytesAsync("tenant-a", CancellationToken.None);

        bytes.ShouldBe(0);
    }

    [Fact]
    public async Task GetBacklogBytesAsync_TimeoutException_ReturnsZero()
    {
        IDatabase db = CreateDatabase();
        db.ExecuteAsync("MEMORY", Arg.Any<object[]>())
            .Returns(Task.FromException<RedisResult>(new TimeoutException("timed out")));

        FailedNaturalLanguageEmbeddingRegistry registry = CreateRegistry(db);

        long bytes = await registry.GetBacklogBytesAsync("tenant-a", CancellationToken.None);

        bytes.ShouldBe(0);
    }

    /// <summary>
    /// Verifies dequeue Rejects Misaddressed Modern Payload Without Mutation.
    /// </summary>
    [Theory]
    [InlineData("tenant-a", "other-unit")]
    [InlineData("other-tenant", "selected-unit")]
    public async Task DequeueRejectsMisaddressedModernPayloadWithoutMutation(string payloadTenant, string payloadUnit)
    {
        IDatabase db = CreateDatabase();
        db.SortedSetRangeByRankAsync(Arg.Any<RedisKey>(), 0, 9, Order.Ascending, Arg.Any<CommandFlags>()).Returns(["selected-unit"]);
        db.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns([FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(CreateRecord(payloadUnit, 10) with { TenantId = payloadTenant })]);
        var error = await Should.ThrowAsync<InvalidOperationException>(() => CreateRegistry(db).DequeueBatchAsync("tenant-a", 10, TestContext.Current.CancellationToken));
        error.Message.ShouldBe("nl-retry-payload-scope");
        await db.DidNotReceive().ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("nl-retry-atomic-move-v3", StringComparison.Ordinal)
            || script.Contains("nl-retry-observed-prune-v1", StringComparison.Ordinal)), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>());
    }

    /// <summary>
    /// Verifies alias Lineage Requires All Immutable Admission Fields.
    /// </summary>
    [Fact]
    public void AliasLineageRequiresAllImmutableAdmissionFields()
    {
        var record = CreateRecord("unit", 10);
        FailedNaturalLanguageEmbeddingRegistry.SameLineage(record, record with { Attempts = 9 }).ShouldBeTrue();
        FailedNaturalLanguageEmbeddingRegistry.SameLineage(record, record with { TruncatedRawJsonPayload = "different" }).ShouldBeFalse();
        FailedNaturalLanguageEmbeddingRegistry.SameLineage(record, record with { QueuedAtTicks = 11 }).ShouldBeFalse();
        FailedNaturalLanguageEmbeddingRegistry.SameLineage(record, record with { CaseId = "different" }).ShouldBeFalse();
    }

    private static FailedNaturalLanguageEmbeddingRegistry CreateRegistry(
        IDatabase db,
        NaturalLanguageDescriptionOptions? options = null)
    {
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);

        return new FailedNaturalLanguageEmbeddingRegistry(
            redis,
            Substitute.For<ILogger<FailedNaturalLanguageEmbeddingRegistry>>(),
            Options.Create(options ?? new NaturalLanguageDescriptionOptions()));
    }

    private static IDatabase CreateDatabase()
    {
        IDatabase db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create(1L));
        ITransaction tx = Substitute.For<ITransaction>();
        tx.ExecuteAsync(Arg.Any<CommandFlags>()).Returns(true);
        db.CreateTransaction(Arg.Any<object?>()).Returns(tx);
        db.SortedSetScoreAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>()).Returns(10d);
        db.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>()).Returns(call => new RedisValue[call.Arg<RedisValue[]>().Length]);
        db.SortedSetRangeByRankAsync(
            Arg.Any<RedisKey>(),
            Arg.Any<long>(),
            Arg.Any<long>(),
            Arg.Any<Order>(),
            Arg.Any<CommandFlags>())
            .Returns([]);
        // Existing unit fixtures describe the queue contents; return that state as one selected Redis snapshot.
        db.ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("nl-retry-observed-selection-v1", StringComparison.Ordinal)),
            Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>()).Returns(async call =>
        {
            RedisKey[] keys = call.Arg<RedisKey[]>();
            RedisValue[] args = call.Arg<RedisValue[]>();
            RedisValue[] members = await db.SortedSetRangeByRankAsync(keys[0], 0, (long)args[0] - 1, Order.Ascending);
            RedisValue[] payloads = await db.HashGetAsync(keys[1], members);
            List<RedisResult> snapshot = [];
            for (int i = 0; i < members.Length; i++)
            {
                snapshot.Add(RedisResult.Create(members[i]));
                snapshot.Add(RedisResult.Create((RedisValue)(await db.SortedSetScoreAsync(keys[0], members[i]) ?? 10)));
                snapshot.Add(RedisResult.Create(payloads[i]));
            }
            return RedisResult.Create(snapshot.ToArray());
        });
        return db;
    }

    private static async IAsyncEnumerable<RedisKey> AsyncKeys(params RedisKey[] keys)
    {
        foreach (RedisKey key in keys)
        {
            await Task.Yield();
            yield return key;
        }
    }

    private static FailedNaturalLanguageEmbeddingRecord CreateRecord(string memoryUnitId, long queuedAtTicks)
        => new(
            TenantId: "tenant-a",
            MemoryUnitId: memoryUnitId,
            TruncatedRawJsonPayload: "{\"foo\":\"bar\"}",
            EventType: "TestEventV1",
            AggregateType: "Account",
            CaseId: "case-1",
            EmbeddingProvider: "openai",
            EmbeddingModel: "text-embedding-3-small",
            EmbeddingDimensions: 1536,
            QueuedAtTicks: queuedAtTicks,
            Attempts: 0);

    private static async Task AssertMoveAsync(IDatabase db, string mode, FailedNaturalLanguageEmbeddingRecord record, int count)
    {
        await db.Received(count).ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("nl-retry-atomic-move-v3", StringComparison.Ordinal)
                && script.IndexOf("redis.call('TYPE'", StringComparison.Ordinal) < script.IndexOf("redis.call('HSET'", StringComparison.Ordinal)),
            Arg.Is<RedisKey[]>(keys => keys[0] == FailedNaturalLanguageEmbeddingRegistry.LiveKey(record.TenantId)
                && keys[2] == FailedNaturalLanguageEmbeddingRegistry.DeadKey(record.TenantId)),
            Arg.Is<RedisValue[]>(values => values[0] == record.MemoryUnitId && values[1] == record.TenantId && values[2] == mode), Arg.Any<CommandFlags>());
    }
}
