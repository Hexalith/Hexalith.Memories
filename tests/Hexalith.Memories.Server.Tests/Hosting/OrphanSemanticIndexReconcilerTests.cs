// <copyright file="OrphanSemanticIndexReconcilerTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Hosting;

using System.Threading.Channels;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Migration;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public class OrphanSemanticIndexReconcilerTests
{
    [Fact]
    public async Task SweepWithoutAuthorityCannotSubmitADrop()
    {
        IDatabase db = Substitute.For<IDatabase>();
        db.ExecuteAsync("FT._LIST").Returns(IndexList(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName("tenant-a")));
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), CommandFlags.DemandMaster)
            .Returns(RedisResult.Create((RedisValue)1));
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        using var worker = new OrphanSemanticIndexReconciler(redis, Substitute.For<ILogger<OrphanSemanticIndexReconciler>>(), new GrantedWorker(_ => false));

        await worker.ReconcileAsync(TestContext.Current.CancellationToken);

        await db.DidNotReceiveWithAnyArgs().ScriptEvaluateAsync((string)default!, default, default, default);
    }

    [Fact]
    public async Task Sweep_OnlySubmitsCanonicalNamesForTenantBoundAtomicRechecks()
    {
        const string tenant = "tenant-a";
        string raw = IndexSchemaDefinitions.GetSemanticIndexName(tenant);
        string natural = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant);
        IDatabase db = Substitute.For<IDatabase>();
        db.ExecuteAsync("FT._LIST").Returns(IndexList(
            raw,
            natural,
            IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenant),
            IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenant, "migration-one"),
            "foreign:prefix" + IndexSchemaDefinitions.NaturalLanguageSemanticIndexSuffix,
            "admin" + IndexSchemaDefinitions.NaturalLanguageSemanticIndexSuffix,
            "tenant-b\n" + IndexSchemaDefinitions.NaturalLanguageSemanticIndexSuffix,
            IndexSchemaDefinitions.NaturalLanguageSemanticIndexSuffix));
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), CommandFlags.DemandMaster)
            .Returns(RedisResult.Create((RedisValue)0));
        using OrphanSemanticIndexReconciler reconciler = CreateReconciler(db);

        await reconciler.ReconcileAsync(TestContext.Current.CancellationToken);

        await db.Received(1).ScriptEvaluateAsync(Arg.Any<string>(),
            Arg.Is<RedisKey[]>(keys => keys.SequenceEqual(new RedisKey[]
            {
                EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant),
                RedisEmbeddingMigrationStore.GetLockKey(tenant),
            })),
            Arg.Is<RedisValue[]>(args => args[0] == natural && args[1] == raw
                && args[2] == IndexSchemaDefinitions.GetSemanticActiveAliasName(tenant)
                && args[3] == IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenant)
                && args[4] == IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(tenant)),
            CommandFlags.DemandMaster);
        await db.ReceivedWithAnyArgs(1).ScriptEvaluateAsync((string)default!, default, default, default);
    }

    [Fact]
    public async Task FailedCandidateCheck_DoesNotAbortTheRestOfTheSweep()
    {
        string refused = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName("tenant-a");
        string next = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName("tenant-b");
        IDatabase db = Substitute.For<IDatabase>();
        db.ExecuteAsync("FT._LIST").Returns(IndexList(refused, next));
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), CommandFlags.DemandMaster)
            .Returns(call => call.ArgAt<RedisValue[]>(2)[0] == refused
                ? Task.FromException<RedisResult>(new RedisServerException("FT.INFO refused"))
                : Task.FromResult(RedisResult.Create((RedisValue)1)));
        using OrphanSemanticIndexReconciler reconciler = CreateReconciler(db);

        await reconciler.ReconcileAsync(TestContext.Current.CancellationToken);

        await db.Received(1).ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(),
            Arg.Is<RedisValue[]>(args => args[0] == next), CommandFlags.DemandMaster);
    }

    [Fact]
    public async Task StartupError_RetriesAfterEachIntervalAndStopsOnCancellation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        Channel<bool> scheduled = Channel.CreateUnbounded<bool>();
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())
            .Returns(call =>
            {
                ITimer timer = time.CreateTimer(call.ArgAt<TimerCallback>(0), call.ArgAt<object?>(1),
                    call.ArgAt<TimeSpan>(2), call.ArgAt<TimeSpan>(3));
                _ = scheduled.Writer.TryWrite(true);
                return timer;
            });
        IDatabase db = Substitute.For<IDatabase>();
        db.ExecuteAsync("FT._LIST").Returns(
            _ => Task.FromException<RedisResult>(new TimeoutException("startup temporarily unavailable")),
            _ => Task.FromResult(IndexList()));
        using OrphanSemanticIndexReconciler reconciler = CreateReconciler(db, clock);

        await reconciler.StartAsync(ct);
        try
        {
            await scheduled.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), ct);
            await db.Received(1).ExecuteAsync("FT._LIST");

            time.Advance(OrphanSemanticIndexReconciler.SweepInterval - TimeSpan.FromSeconds(1));
            await db.Received(1).ExecuteAsync("FT._LIST");
            time.Advance(TimeSpan.FromSeconds(1));
            await scheduled.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), ct);
            await db.Received(2).ExecuteAsync("FT._LIST");

            time.Advance(OrphanSemanticIndexReconciler.SweepInterval);
            await scheduled.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), ct);
            await db.Received(3).ExecuteAsync("FT._LIST");
        }
        finally
        {
            await reconciler.StopAsync(ct).WaitAsync(TimeSpan.FromSeconds(5), ct);
        }

        time.Advance(OrphanSemanticIndexReconciler.SweepInterval);
        await db.Received(3).ExecuteAsync("FT._LIST");
    }

    [Fact]
    public async Task CancellationWhileDiscoveryIsPending_PreventsCandidateSubmission()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TaskCompletionSource queryEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<RedisResult> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IDatabase db = Substitute.For<IDatabase>();
        db.ExecuteAsync("FT._LIST").Returns(_ =>
        {
            queryEntered.TrySetResult();
            return pending.Task;
        });
        using OrphanSemanticIndexReconciler reconciler = CreateReconciler(db);

        await reconciler.StartAsync(ct);
        try
        {
            await queryEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            await reconciler.StopAsync(ct).WaitAsync(TimeSpan.FromSeconds(5), ct);
        }
        finally
        {
            _ = pending.TrySetResult(IndexList(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName("tenant-a")));
        }

        await db.DidNotReceiveWithAnyArgs().ScriptEvaluateAsync((string)default!, default, default, default);
    }

    private static OrphanSemanticIndexReconciler CreateReconciler(IDatabase db, TimeProvider? clock = null)
    {
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        return new OrphanSemanticIndexReconciler(redis, Substitute.For<ILogger<OrphanSemanticIndexReconciler>>(),
            new GrantedWorker(), clock ?? TimeProvider.System);
    }

    private static RedisResult IndexList(params string[] indexNames)
        => RedisResult.Create([.. indexNames.Select(name => RedisResult.Create((RedisValue)name))]);
}
