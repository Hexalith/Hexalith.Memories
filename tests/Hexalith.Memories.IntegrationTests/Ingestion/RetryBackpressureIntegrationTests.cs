// <copyright file="RetryBackpressureIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

using Dapr.Client;
using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Common.Serialization;
using Dapr.Workflow;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.Durable;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Identifiers;
using Microsoft.AspNetCore.DataProtection;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Workflows.Contracts;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using Shouldly;
using StackExchange.Redis;

/// <summary>Exercises the shared retry store using independent workers and production Redis scripts.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class RetryBackpressureIntegrationTests(RedisStackFixture redis)
{
    private static readonly EmbeddingRetryPressure Busy = new(9, 10, false, true);
    private static readonly EmbeddingRetryPressure Healthy = new(8, 10, false, true);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LocalCaptureRefusalReleasesOnlyTheUnsubmittedAttempt(bool guarded)
    {
        string tenant = NewTenant();
        var db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        var record = await EnqueueAsync(registry, tenant, "unit");
        var inner = Substitute.For<IDaprWorkflowClient>();
        var grant = new GrantedWorker();
        var dapr = Substitute.For<DaprClient>();
        var transport = new TrustedInternalTransport(new ConfigurationBuilder().Build(), dapr);
        var capture = new WorkflowAuthorityCapture(new HttpContextAccessor(), grant.Keys, transport,
            new(Substitute.For<Hexalith.Memories.Server.Authentication.OperatorArtifact.IOperatorIdentityArtifactLookup>(),
                new(() => throw new InvalidOperationException(), TimeProvider.System), TimeProvider.System));
        var client = new AuthorizedWorkflowClient(inner, capture);
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = guarded };
        var factory = Substitute.For<IActorProxyFactory>();
        var limiter = BusyActor(Healthy);
        factory.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(limiter);
        var monitor = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        monitor.CurrentValue.Returns(options);
        using var worker = new NaturalLanguageEmbeddingRetryHostedService(ScopedDiscovery(registry, tenant), client, monitor,
            NullLogger<NaturalLanguageEmbeddingRetryHostedService>.Instance, grant, redis.Connection, factory);

        await worker.TickAsync(options, Token);

        inner.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(IDaprWorkflowClient.ScheduleNewWorkflowAsync));
        (await db.SetContainsAsync(RetryWorkflowHistory.Units(tenant), "unit")).ShouldBeTrue();
        (await db.KeyExistsAsync(RetryWorkflowHistory.Lease(tenant, "unit"))).ShouldBeFalse();
        (await db.HashLengthAsync(RetryWorkflowHistory.Scheduling(tenant))).ShouldBe(0);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, "unit")).ShouldBe(record);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AmbiguousDispatchKeepsTheAttemptFenced(bool guarded)
    {
        string tenant = NewTenant();
        var db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        var record = await EnqueueAsync(registry, tenant, "unit");
        var client = Substitute.For<IDaprWorkflowClient>();
        client.ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<NaturalLanguageEmbeddingRetryInput>(),
                null, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new TimeoutException()));
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = guarded };
        using var worker = CreateWorker(registry, options, client, _ => BusyActor(Healthy), tenant);

        await worker.TickAsync(options, Token);

        client.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IDaprWorkflowClient.ScheduleNewWorkflowAsync)).ShouldBe(1);
        (await db.KeyExistsAsync(RetryWorkflowHistory.Lease(tenant, "unit"))).ShouldBeTrue();
        (await db.HashLengthAsync(RetryWorkflowHistory.Scheduling(tenant))).ShouldBe(1);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, "unit")).ShouldBe(record);
    }

    [Fact]
    public async Task TwoWorkersShareTenSkipsAndOneOverrideWhileHealthyTenantSchedulesIndependently()
    {
        string busy = NewTenant();
        string healthy = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var firstRegistry = CreateRegistry();
        var secondRegistry = CreateRegistry();
        await EnqueueAsync(firstRegistry, busy, "unit-1", timestamp: 1);
        await EnqueueAsync(firstRegistry, busy, "unit-2", timestamp: 2);
        await EnqueueAsync(firstRegistry, healthy, "unit-1", timestamp: 1);

        var scheduled = new ConcurrentQueue<NaturalLanguageEmbeddingRetryInput>();
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = true, BatchSize = 5 };
        var monitor = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        monitor.CurrentValue.Returns(options);
        var logs = Substitute.For<ILogger<NaturalLanguageEmbeddingRetryHostedService>>();
        logs.IsEnabled(LogLevel.Debug).Returns(true);
        var factory = Substitute.For<IActorProxyFactory>();
        var busyActor = Substitute.For<IEmbeddingRateLimiterActor>();
        busyActor.GetRetryPressureAsync().Returns(Busy);
        var healthyActor = Substitute.For<IEmbeddingRateLimiterActor>();
        healthyActor.GetRetryPressureAsync().Returns(Healthy);
        factory.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Is<ActorId>(id => id.GetId() == busy), Arg.Any<string>()).Returns(busyActor);
        factory.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Is<ActorId>(id => id.GetId() == healthy), Arg.Any<string>()).Returns(healthyActor);
        var client = CreateRecordingClient(scheduled);
        var first = new NaturalLanguageEmbeddingRetryHostedService(ScopedDiscovery(firstRegistry, busy, healthy), client, monitor, logs, new GrantedWorker(), redis.Connection, factory);
        var second = new NaturalLanguageEmbeddingRetryHostedService(ScopedDiscovery(secondRegistry, busy, healthy), client, monitor, logs, new GrantedWorker(), redis.Connection, factory);

        for (int i = 1; i <= 10; i++)
        {
            if (i > 1)
            {
                await MakeDueAsync(db, busy);
            }

            await Task.WhenAll(first.TickAsync(options, Token), second.TickAsync(options, Token));
            ((int)await db.HashGetAsync(RetryBackpressureStore.Key(busy), "skips")).ShouldBe(i);
            scheduled.ShouldHaveSingleItem().TenantId.ShouldBe(healthy);
        }

        await MakeDueAsync(db, busy);
        await Task.WhenAll(first.TickAsync(options, Token), second.TickAsync(options, Token));
        var item = scheduled.Where(input => input.TenantId == busy).ShouldHaveSingleItem();
        item.MemoryUnitId.ShouldBe("unit-1");
        item.RawJsonPayload.ShouldBeEmpty();
        ((int)await db.HashGetAsync(RetryBackpressureStore.Key(busy), "skips")).ShouldBe(0);
        (await db.HashGetAsync(RetryBackpressureStore.Key(busy), "grant")).IsNull.ShouldBeTrue();
        (await db.HashLengthAsync(RetryWorkflowHistory.Scheduling(busy))).ShouldBe(0);
        (await firstRegistry.GetBacklogCountAsync(busy, Token)).ShouldBe(2);
        (await firstRegistry.GetBacklogCountAsync(healthy, Token)).ShouldBe(1);
        logs.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILogger.Log)
            && call.GetArguments()[0] is LogLevel.Debug
            && call.GetArguments()[1] is EventId { Id: 9174 }).ShouldBe(1);
    }

    [Fact]
    public async Task EmptyStaleCancelledOrErasedGrantsCannotAuthorizeDispatch()
    {
        string tenant = NewTenant();
        string control = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        var store = new RetryBackpressureStore(db);
        FailedNaturalLanguageEmbeddingRecord entry = await EnqueueAsync(registry, tenant, "same-unit");
        FailedNaturalLanguageEmbeddingRecord controlEntry = await EnqueueAsync(registry, control, entry.MemoryUnitId);
        string key = RetryBackpressureStore.Key(tenant);
        await db.HashSetAsync(key, "skips", RetryBackpressureStore.MaximumSkips);

        // Cooldown, even in an exhausted live window, neither takes a grant nor spends its override.
        (await store.TryAcquireAsync(tenant, Busy with { ProviderCooldownActive = true }, Interval, 5, Lifetime, Token)).ShouldBeNull();
        ((int)await db.HashGetAsync(key, "skips")).ShouldBe(10);
        await MakeDueAsync(db, tenant);

        RetryBackpressureGrant stale = (await store.TryAcquireAsync(tenant, Busy, Interval, 5, Lifetime, Token)).ShouldNotBeNull();
        (await store.AcknowledgeAsync(tenant, stale, [], Token)).ShouldBeFalse();
        (await store.AcknowledgeAsync(control, stale, [controlEntry], Token)).ShouldBeFalse();
        (await store.AcknowledgeAsync(tenant, stale, [controlEntry], Token)).ShouldBeFalse();
        ((int)await db.HashGetAsync(key, "skips")).ShouldBe(10);

        await db.HashSetAsync(key, "expires", 0);
        (await store.AcknowledgeAsync(tenant, stale, [entry], Token)).ShouldBeFalse();
        await MakeDueAsync(db, tenant);
        RetryBackpressureGrant current = (await store.TryAcquireAsync(tenant, Busy, Interval, 5, Lifetime, Token)).ShouldNotBeNull();
        (await store.AcknowledgeAsync(tenant, stale, [entry], Token)).ShouldBeFalse();
        await store.ReleaseAsync(stale);
        (await db.HashGetAsync(key, "grant")).ToString().ShouldBe(current.Token);
        (await store.AcknowledgeAsync(tenant, current, [entry], Token)).ShouldBeTrue();
        (await store.AcknowledgeAsync(tenant, current, [entry], Token)).ShouldBeFalse();
        ((int)await db.HashGetAsync(key, "skips")).ShouldBe(10);

        string authority = (await RetryWorkflowHistory.BeginAsync(db, tenant, entry.MemoryUnitId, Token)).ShouldNotBeNull();
        (await store.TryAuthorizeDispatchAsync(stale, entry, authority, Token)).ShouldBeFalse();
        (await store.TryAuthorizeDispatchAsync(current, controlEntry, authority, Token)).ShouldBeFalse();
        (await store.TryAuthorizeDispatchAsync(current, entry, "wrong-lease", Token)).ShouldBeFalse();
        await store.ReleaseAsync(current);
        (await store.TryAuthorizeDispatchAsync(current, entry, authority, Token)).ShouldBeFalse();
        ((int)await db.HashGetAsync(key, "skips")).ShouldBe(10);
        await RetryWorkflowHistory.AcknowledgeAsync(db, tenant, entry.MemoryUnitId, authority, Token);

        await MakeDueAsync(db, tenant);
        RetryBackpressureGrant erased = (await store.TryAcquireAsync(tenant, Healthy, Interval, 5, Lifetime, Token)).ShouldNotBeNull();
        (await store.AcknowledgeAsync(tenant, erased, [entry], Token)).ShouldBeTrue();
        authority = (await RetryWorkflowHistory.BeginAsync(db, tenant, entry.MemoryUnitId, Token)).ShouldNotBeNull();
        InvalidOperationException unresolved = await Should.ThrowAsync<InvalidOperationException>(
            () => RetryWorkflowHistory.PurgeTenantAsync(db, null, tenant, false, Token));
        unresolved.Message.ShouldBe("nl-retry-scheduling-unresolved");
        (await store.TryAuthorizeDispatchAsync(erased, entry, authority, Token)).ShouldBeFalse();
        (await store.AcknowledgeAsync(tenant, erased, [entry], Token)).ShouldBeFalse();
        (await store.TryAcquireAsync(tenant, Healthy, Interval, 5, Lifetime, Token)).ShouldBeNull();
        await RetryWorkflowHistory.AcknowledgeAsync(db, tenant, entry.MemoryUnitId, authority, Token);
        await TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, null, Token);
        (await db.KeyExistsAsync(key)).ShouldBeFalse();
        (await db.KeyExistsAsync(TenantIngestionOwnership.Fence(tenant))).ShouldBeTrue();
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, control, controlEntry.MemoryUnitId)).ShouldBe(controlEntry);
        (await db.KeyExistsAsync(RetryBackpressureStore.Key(control))).ShouldBeFalse();
    }

    [Fact]
    public async Task WorkerLosingGrantBeforeTerminalHistoryPurgeCannotMutateOrSchedule()
    {
        string tenant = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        var store = new RetryBackpressureStore(db);
        var entry = await EnqueueAsync(registry, tenant, "unit");
        string instanceId = NaturalLanguageEmbeddingRetryHostedService.GetRetryWorkflowInstanceId(tenant, entry.MemoryUnitId);
        var actor = Substitute.For<IEmbeddingRateLimiterActor>();
        actor.GetRetryPressureAsync().Returns(Healthy);
        var factory = Substitute.For<IActorProxyFactory>();
        factory.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(actor);
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = true };
        var monitor = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        monitor.CurrentValue.Returns(options);
        var client = Substitute.For<IDaprWorkflowClient>();
        RetryBackpressureGrant? replacement = null;
        client.GetWorkflowStateAsync(instanceId, true, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            (await db.KeyExistsAsync(RetryWorkflowHistory.Lease(tenant, entry.MemoryUnitId))).ShouldBeTrue();
            await db.HashSetAsync(RetryBackpressureStore.Key(tenant), "expires", 0);
            await MakeDueAsync(db, tenant);
            replacement = await store.TryAcquireAsync(tenant, Healthy, Interval, 5, Lifetime, Token);
            return TerminalPrior(instanceId, entry);
        });
        var worker = new NaturalLanguageEmbeddingRetryHostedService(ScopedDiscovery(registry, tenant), client, monitor,
            NullLogger<NaturalLanguageEmbeddingRetryHostedService>.Instance, new GrantedWorker(), redis.Connection, factory);

        await worker.TickAsync(options, Token);

        replacement.ShouldNotBeNull();
        _ = client.DidNotReceive().ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<NaturalLanguageEmbeddingRetryInput>(), null, Arg.Any<CancellationToken>());
        _ = client.DidNotReceive().PurgeInstanceAsync(instanceId, Arg.Any<CancellationToken>());
        _ = client.Received(1).GetWorkflowStateAsync(instanceId, true, Arg.Any<CancellationToken>());
        (await db.HashGetAsync(RetryBackpressureStore.Key(tenant), "grant")).ToString().ShouldBe(replacement.Token);
        (await db.KeyExistsAsync(RetryWorkflowHistory.Lease(tenant, entry.MemoryUnitId))).ShouldBeFalse();
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, entry.MemoryUnitId)).ShouldBe(entry);
    }

    [Fact]
    public async Task OverrideLooksPastInvalidAndOccupiedHeadsAndCommitsOnlyOnce()
    {
        string tenant = NewTenant();
        string control = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        var wrong = await EnqueueAsync(registry, tenant, "wrong", 1);
        var occupied = await EnqueueAsync(registry, tenant, "occupied", 2);
        var eligible = await EnqueueAsync(registry, tenant, "eligible", 3);
        await EnqueueAsync(registry, tenant, "later", 4);
        await EnqueueAsync(registry, control, "wrong", 1);
        string foreign = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(wrong with { TenantId = control });
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), wrong.MemoryUnitId, foreign);
        string authority = (await RetryWorkflowHistory.BeginAsync(db, tenant, occupied.MemoryUnitId, Token)).ShouldNotBeNull();
        await db.HashSetAsync(RetryBackpressureStore.Key(tenant), "skips", RetryBackpressureStore.MaximumSkips);
        var scheduled = new ConcurrentQueue<NaturalLanguageEmbeddingRetryInput>();
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = true, BatchSize = 2 };
        var worker = CreateWorker(registry, options, CreateRecordingClient(scheduled), _ => BusyActor(), tenant);

        await worker.TickAsync(options, Token);
        scheduled.ShouldBeEmpty();
        (await db.HashGetAsync(RetryBackpressureStore.Key(tenant), "skips")).ToString().ShouldBe("10");
        await MakeDueAsync(db, tenant);
        options.BatchSize = 4;
        await worker.TickAsync(options, Token);

        scheduled.ShouldHaveSingleItem().MemoryUnitId.ShouldBe(eligible.MemoryUnitId);
        (await db.HashGetAsync(RetryBackpressureStore.Key(tenant), "skips")).ToString().ShouldBe("0");
        (await db.StringGetAsync(RetryWorkflowHistory.Lease(tenant, occupied.MemoryUnitId))).ToString().ShouldBe(authority);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), wrong.MemoryUnitId)).ToString().ShouldBe(foreign);
        await RetryWorkflowHistory.AcknowledgeAsync(db, tenant, occupied.MemoryUnitId, authority, Token);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FreshPressurePreventsCommitAndHealthyTenantProgressesDuringStalledRecheck(bool startAsOverride)
    {
        string blocked = NewTenant();
        string healthy = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        await EnqueueAsync(registry, blocked, "unit");
        await EnqueueAsync(registry, healthy, "unit");
        int debt = startAsOverride ? RetryBackpressureStore.MaximumSkips : 5;
        await db.HashSetAsync(RetryBackpressureStore.Key(blocked), "skips", debt);
        var checking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishCheck = new TaskCompletionSource<EmbeddingRetryPressure>(TaskCreationOptions.RunContinuationsAsynchronously);
        var healthyScheduled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockedActor = Substitute.For<IEmbeddingRateLimiterActor>();
        blockedActor.GetRetryPressureAsync().Returns(Task.FromResult(startAsOverride ? Busy : Healthy), finishCheck.Task);
        int calls = 0;
        blockedActor.When(actor => actor.GetRetryPressureAsync()).Do(_ =>
        {
            if (Interlocked.Increment(ref calls) == 2) checking.TrySetResult();
        });
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = true };
        var client = Substitute.For<IDaprWorkflowClient>();
        client.ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<NaturalLanguageEmbeddingRetryInput>(), null, Arg.Any<CancellationToken>()).Returns(async call =>
        {
            call.Arg<NaturalLanguageEmbeddingRetryInput>().TenantId.ShouldBe(healthy);
            await checking.Task.WaitAsync(Token);
            healthyScheduled.TrySetResult();
            return call.ArgAt<string>(1);
        });
        var worker = CreateWorker(registry, options, client, tenant => tenant == blocked ? blockedActor : BusyActor(Healthy), blocked, healthy);
        Task tick = worker.TickAsync(options, Token);
        try
        {
            await checking.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
            await healthyScheduled.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
            tick.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            finishCheck.TrySetResult(startAsOverride ? Busy with { ProviderCooldownActive = true } : Busy);
            await tick;
        }

        _ = client.Received(1).ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<NaturalLanguageEmbeddingRetryInput>(), null, Arg.Any<CancellationToken>());
        (await db.HashGetAsync(RetryBackpressureStore.Key(blocked), "skips")).ToString().ShouldBe(debt.ToString(System.Globalization.CultureInfo.InvariantCulture));
        (await db.HashLengthAsync(RetryWorkflowHistory.Scheduling(blocked))).ShouldBe(0);
    }

    [Fact]
    public async Task HealthyTenantSchedulesWhileAnotherAwaitsWorkflowCompletion()
    {
        string stalled = NewTenant();
        string healthy = NewTenant();
        var registry = CreateRegistry();
        await EnqueueAsync(registry, stalled, "unit");
        await EnqueueAsync(registry, healthy, "unit");
        string stalledInstance = NaturalLanguageEmbeddingRetryHostedService.GetRetryWorkflowInstanceId(stalled, "unit");
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<WorkflowState>(TaskCreationOptions.RunContinuationsAsynchronously);
        var healthyScheduled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = Substitute.For<IDaprWorkflowClient>();
        client.WaitForWorkflowCompletionAsync(stalledInstance, true, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            waiting.TrySetResult();
            return finish.Task;
        });
        client.ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<NaturalLanguageEmbeddingRetryInput>(), null, Arg.Any<CancellationToken>()).Returns(async call =>
        {
            if (call.Arg<NaturalLanguageEmbeddingRetryInput>().TenantId == healthy)
            {
                await waiting.Task.WaitAsync(Token);
                healthyScheduled.TrySetResult();
            }

            return call.ArgAt<string>(1);
        });
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = true };
        var worker = CreateWorker(registry, options, client, _ => BusyActor(Healthy), stalled, healthy);
        Task tick = worker.TickAsync(options, Token);
        try
        {
            await healthyScheduled.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
            tick.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            finish.TrySetResult(null!);
            await tick;
        }
    }

    [Fact]
    public async Task WorkerCanRetryAtBaselineAfterBacklogRecoversBeforeFiveTimesDeadline()
    {
        string tenant = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        await EnqueueAsync(registry, tenant, "valid", 0);
        string queue = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        await db.SortedSetAddAsync(queue, Enumerable.Range(1, 1000).Select(i => new SortedSetEntry($"tail-{i}", i)).ToArray());
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = true, RetryIntervalSeconds = 2, BatchSize = 1 };
        var scheduled = new ConcurrentQueue<NaturalLanguageEmbeddingRetryInput>();
        var worker = CreateWorker(registry, options, CreateRecordingClient(scheduled), _ => BusyActor(Healthy), tenant);
        string key = RetryBackpressureStore.Key(tenant);
        await worker.TickAsync(options, Token);
        long start = (long)await db.HashGetAsync(key, "lastStart");
        long highWaterDeadline = (long)await db.HashGetAsync(key, "nextDue");
        highWaterDeadline.ShouldBe(start + 10_000);
        scheduled.Count.ShouldBe(1);
        await db.SortedSetRemoveAsync(queue, "tail-1000");

        await worker.TickAsync(options, Token);
        scheduled.Count.ShouldBe(1);
        while (await ReadStoreTimeAsync(db) < start + 2_000)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), Token);
        }

        await worker.TickAsync(options, Token);
        scheduled.Count.ShouldBe(2);
        long recovered = (long)await db.HashGetAsync(key, "lastStart");
        recovered.ShouldBeLessThan(highWaterDeadline);
        ((long)await db.HashGetAsync(key, "nextDue")).ShouldBe(recovered + 2_000);
    }

    [Fact]
    public async Task StoredDueTimeUsesFiveTimesIntervalAboveThresholdAndBaselineAfterRecovery()
    {
        string tenant = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var store = new RetryBackpressureStore(db);
        string queue = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        await db.SortedSetAddAsync(queue, Enumerable.Range(1, 1000).Select(i => new SortedSetEntry($"unit-{i}", i)).ToArray());

        await VerifyIntervalAsync(1);
        await db.SortedSetAddAsync(queue, "overflow", 1001);
        await MakeDueAsync(db, tenant);
        await VerifyIntervalAsync(5);
        (await store.TryAcquireAsync(tenant, Healthy, Interval, 5, Lifetime, Token)).ShouldBeNull();
        await db.SortedSetRemoveAsync(queue, "overflow");
        await MakeDueAsync(db, tenant);
        await VerifyIntervalAsync(1);

        async Task VerifyIntervalAsync(int multiplier)
        {
            long before = await ReadStoreTimeAsync(db);
            RetryBackpressureGrant grant = (await store.TryAcquireAsync(tenant, Healthy, Interval, 5, Lifetime, Token)).ShouldNotBeNull();
            long after = await ReadStoreTimeAsync(db);
            long due = (long)await db.HashGetAsync(RetryBackpressureStore.Key(tenant), "nextDue");
            long delay = (long)Interval.TotalMilliseconds * multiplier;
            due.ShouldBeInRange(before + delay, after + delay);
            await store.ReleaseAsync(grant);
        }
    }

    [Fact]
    public async Task EnabledWorkerFailsClosedForUnavailableActorOrStoreWhileHealthyTenantSchedules()
    {
        string unavailable = NewTenant();
        string corrupt = NewTenant();
        string healthy = NewTenant();
        IDatabase db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        await EnqueueAsync(registry, unavailable, "unit");
        await EnqueueAsync(registry, corrupt, "unit");
        await EnqueueAsync(registry, healthy, "unit");
        await db.StringSetAsync(RetryBackpressureStore.Key(corrupt), "unexpected schema");
        var factory = Substitute.For<IActorProxyFactory>();
        var availableActor = Substitute.For<IEmbeddingRateLimiterActor>();
        availableActor.GetRetryPressureAsync().Returns(Healthy);
        var unavailableActor = Substitute.For<IEmbeddingRateLimiterActor>();
        unavailableActor.GetRetryPressureAsync().Returns(Task.FromException<EmbeddingRetryPressure>(new InvalidOperationException("actor unavailable")));
        factory.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Any<ActorId>(), Arg.Any<string>())
            .Returns(call => call.Arg<ActorId>().GetId() == unavailable ? unavailableActor : availableActor);

        var active = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = true };
        var monitor = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        monitor.CurrentValue.Returns(active);
        var scheduled = new ConcurrentQueue<NaturalLanguageEmbeddingRetryInput>();
        var worker = new NaturalLanguageEmbeddingRetryHostedService(ScopedDiscovery(registry, unavailable, corrupt, healthy), CreateRecordingClient(scheduled), monitor,
            NullLogger<NaturalLanguageEmbeddingRetryHostedService>.Instance, new GrantedWorker(), redis.Connection, factory);
        await worker.TickAsync(active, Token);
        scheduled.ShouldHaveSingleItem().TenantId.ShouldBe(healthy);
        (await db.KeyExistsAsync(RetryBackpressureStore.Key(unavailable))).ShouldBeFalse();
        (await db.StringGetAsync(RetryBackpressureStore.Key(corrupt))).ToString().ShouldBe("unexpected schema");
        (await registry.GetBacklogCountAsync(unavailable, Token)).ShouldBe(1);
        (await registry.GetBacklogCountAsync(corrupt, Token)).ShouldBe(1);
    }

    /// <summary>Drive both hosted selectors through real atomic refusals and two exhausted attempts.</summary>
    [Theory]
    [InlineData(true, "closed")]
    [InlineData(false, "closed")]
    [InlineData(true, "capacity")]
    [InlineData(false, "capacity")]
    [InlineData(true, "structure")]
    [InlineData(false, "structure")]
    public async Task PersistentPublicationFailureConsumesTheConfiguredBudget(bool guarded, string mode)
    {
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19], control = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        const string source = "https://example.test/closed";
        var db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        var record = new FailedNaturalLanguageEmbeddingRecord(tenant, unit, "retained", "Event", null, caseId, "provider", "model", 3, 1, 0)
        { Revision = new(7, 1, 1) };
        await registry.EnqueueAsync(record, Token);
        var peer = await EnqueueAsync(registry, control, unit);
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
            [new("tenantId", tenant), new("caseId", caseId), new("id", unit), new("projectionSourceVersion", "7"),
                new("sourceUri", source), new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        string publication = SourcePublicationVisibility.Keys(tenant, unit);
        if (mode == "closed")
        {
            var inventory = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "closed"));
            await inventory.FenceAsync(tenant, source, true, Token);
        }
        else if (mode == "capacity")
        {
            await db.StringSetAsync(SourcePublicationVisibility.KeyProvenance(tenant, unit), "owned");
            await db.SetAddAsync(publication, Enumerable.Range(0, 4096).Select(i => (RedisValue)$"existing-{i}").ToArray());
        }
        else
        {
            await db.StringSetAsync(publication, "wrong-type");
        }

        var index = new IndexNaturalLanguageSemanticActivity(redis.Connection, NullLogger<IndexNaturalLanguageSemanticActivity>.Instance,
            Substitute.For<ITenantIndexReadinessVerifier>());
        var scheduled = new ConcurrentQueue<NaturalLanguageEmbeddingRetryInput>();
        var client = CreateRecordingClient(scheduled);
        string id = NaturalLanguageEmbeddingRetryHostedService.GetRetryWorkflowInstanceId(tenant, unit);
        int failures = 0;
        client.WaitForWorkflowCompletionAsync(id, true, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            var read = await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentPayloadAsync(db, tenant, unit);
            read.Record.ShouldBe(record with { Attempts = failures });
            var error = await Should.ThrowAsync<InvalidOperationException>(() => index.RunRetryAsync(new NaturalLanguageIndexInput
            {
                TenantId = tenant, CaseId = caseId, MemoryUnitId = unit, Revision = record.Revision,
                EmbeddingVector = [1, 2, 3], EmbeddingProvider = "provider", EmbeddingModel = "model", EmbeddingDimensions = 3,
                NaturalLanguageDescription = "retry", ConfidenceSource = ConfidenceSource.Constant,
            }, read.Payload!));
            error.Message.ShouldBe("source-publication-write-fenced-or-full");
            failures++;
            return TerminalPrior(id, read.Record!, failed: true);
        });
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = guarded, MaxRetryAttempts = 2 };
        var worker = CreateWorker(registry, options, client, _ => BusyActor(Healthy), tenant);
        await worker.TickAsync(options, Token);
        failures.ShouldBe(1);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBe(record with { Attempts = 1 });
        if (guarded) { await MakeDueAsync(db, tenant); }
        await worker.TickAsync(options, Token);
        failures.ShouldBe(2);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), unit)).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record with { Attempts = 2 }));
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant), unit)).ShouldBe(1d);
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), unit)).ShouldBeNull();
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit))).ShouldBeFalse();
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, control, unit)).ShouldBe(peer);
    }

    /// <summary>A retired publication leaves the row intact and a later valid attempt can replace the refused execution.</summary>
    [Theory]
    [InlineData(true, "retry-payload-retired")]
    [InlineData(false, "retry-payload-retired")]
    [InlineData(true, "memory-unit-deleted-during-retry")]
    [InlineData(false, "memory-unit-deleted-during-retry")]
    public async Task RejectedPublicationRetainsRetryUntilFreshDispatch(bool guarded, string reason)
    {
        string tenant = NewTenant();
        var db = redis.Connection.GetDatabase();
        var registry = CreateRegistry();
        var record = new FailedNaturalLanguageEmbeddingRecord(tenant, "unit", "{}", "Event", null, "case", "provider", "model", 3, 1, 0)
        { Revision = new(7, 1, 1) };
        await registry.EnqueueAsync(record, Token);
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "unit"),
            [new("tenantId", tenant), new("caseId", "case"), new("id", "unit"), new("projectionSourceVersion", "7"),
                new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        var scheduled = new ConcurrentQueue<NaturalLanguageEmbeddingRetryInput>();
        var client = CreateRecordingClient(scheduled);
        string id = NaturalLanguageEmbeddingRetryHostedService.GetRetryWorkflowInstanceId(tenant, "unit");
        var rejected = TerminalPrior(id, record, new(false, reason));
        var failed = TerminalPrior(id, record, new(false, "llm-still-unavailable"));
        client.GetWorkflowStateAsync(id, true, Arg.Any<CancellationToken>()).Returns((WorkflowState)null!, rejected, rejected, null!);
        client.WaitForWorkflowCompletionAsync(id, true, Arg.Any<CancellationToken>()).Returns(rejected, failed);
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = guarded, MaxRetryAttempts = 1 };
        var worker = CreateWorker(registry, options, client, _ => BusyActor(Healthy), tenant);
        await worker.TickAsync(options, Token);
        scheduled.Count.ShouldBe(1);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, "unit")).ShouldBe(record);
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "unit")).ShouldBe(1d);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "unit")).HasValue.ShouldBeFalse();

        if (guarded) { await MakeDueAsync(db, tenant); }
        await worker.TickAsync(options, Token);
        scheduled.Count.ShouldBe(2);
        _ = client.Received(1).PurgeInstanceAsync(id, Arg.Any<CancellationToken>());
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "unit")).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record with { Attempts = 1 }));
    }

    private static string NewTenant() => $"retry-pressure-{Guid.NewGuid():N}";

    private static IFailedNaturalLanguageEmbeddingRegistry ScopedDiscovery(FailedNaturalLanguageEmbeddingRegistry registry, params string[] tenants)
    {
        var scope = Substitute.For<IFailedNaturalLanguageEmbeddingRegistry>();
        scope.ListTenantsWithBacklogAsync(Arg.Any<CancellationToken>()).Returns(call => ListScopedAsync(call.Arg<CancellationToken>()));
        scope.GetBacklogCountAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => registry.GetBacklogCountAsync(call.Arg<string>(), call.Arg<CancellationToken>()));
        scope.SelectGuardedBatchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => registry.SelectGuardedBatchAsync(call.Arg<string>(), call.Arg<int>(), call.Arg<CancellationToken>()));
        scope.DequeueBatchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => registry.DequeueBatchAsync(call.Arg<string>(), call.Arg<int>(), call.Arg<CancellationToken>()));
        scope.IncrementAttemptsAsync(Arg.Any<FailedNaturalLanguageEmbeddingRecord>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => registry.IncrementAttemptsAsync(call.Arg<FailedNaturalLanguageEmbeddingRecord>(), call.Arg<int>(), call.Arg<CancellationToken>()));
        return scope;

        async IAsyncEnumerable<string> ListScopedAsync([EnumeratorCancellation] CancellationToken token)
        {
            await foreach (string tenant in registry.ListTenantsWithBacklogAsync(token))
            {
                if (tenants.Contains(tenant, StringComparer.Ordinal))
                {
                    yield return tenant;
                }
            }
        }
    }

    private static WorkflowState TerminalPrior(string id, FailedNaturalLanguageEmbeddingRecord entry, NaturalLanguageEmbeddingRetryResult? result = null, bool failed = false)
    {
        var serializer = new JsonDaprSerializer();
        Type type = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", throwOnError: true)!;
        DateTime created = DateTime.UtcNow;
        object metadata = Activator.CreateInstance(type, id, "NaturalLanguageEmbeddingRetryWorkflow", failed ? WorkflowRuntimeStatus.Failed : WorkflowRuntimeStatus.Completed,
            created, created, serializer)!;
        var input = new NaturalLanguageEmbeddingRetryInput(entry.TenantId, entry.MemoryUnitId, string.Empty, entry.EventType,
            entry.AggregateType, entry.CaseId, entry.EmbeddingProvider, entry.EmbeddingModel, entry.EmbeddingDimensions)
        {
            PayloadVersion = !failed && result is null ? "earlier-version" : FailedNaturalLanguageEmbeddingRegistry.PayloadVersion(entry),
        };
        type.GetProperty("SerializedInput")!.SetValue(metadata, serializer.Serialize(input));
        if (result is not null) { type.GetProperty("SerializedOutput")!.SetValue(metadata, serializer.Serialize(result)); }
        return (WorkflowState)Activator.CreateInstance(typeof(WorkflowState), BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null, args: [metadata], culture: null)!;
    }

    private static IEmbeddingRateLimiterActor BusyActor(EmbeddingRetryPressure? pressure = null)
    {
        var actor = Substitute.For<IEmbeddingRateLimiterActor>();
        actor.GetRetryPressureAsync().Returns(pressure ?? Busy);
        return actor;
    }

    private NaturalLanguageEmbeddingRetryHostedService CreateWorker(FailedNaturalLanguageEmbeddingRegistry registry,
        NaturalLanguageDescriptionOptions options, IDaprWorkflowClient client, Func<string, IEmbeddingRateLimiterActor> actors, params string[] tenants)
    {
        var factory = Substitute.For<IActorProxyFactory>();
        factory.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Any<ActorId>(), Arg.Any<string>())
            .Returns(call => actors(call.Arg<ActorId>().GetId()));
        var monitor = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        monitor.CurrentValue.Returns(options);
        return new(ScopedDiscovery(registry, tenants), client, monitor, NullLogger<NaturalLanguageEmbeddingRetryHostedService>.Instance, new GrantedWorker(),
            redis.Connection, factory);
    }

    private static Task MakeDueAsync(IDatabase db, string tenant) => db.HashSetAsync(RetryBackpressureStore.Key(tenant), "nextDue", 0);

    private static async Task<long> ReadStoreTimeAsync(IDatabase db)
        => (long)await db.ScriptEvaluateAsync("local t=redis.call('TIME'); return tonumber(t[1])*1000+math.floor(tonumber(t[2])/1000)");

    private static IDaprWorkflowClient CreateRecordingClient(ConcurrentQueue<NaturalLanguageEmbeddingRetryInput> scheduled)
    {
        var client = Substitute.For<IDaprWorkflowClient>();
        client.ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<NaturalLanguageEmbeddingRetryInput>(), null, Arg.Any<CancellationToken>()).Returns(call =>
        {
            scheduled.Enqueue(call.Arg<NaturalLanguageEmbeddingRetryInput>());
            return call.ArgAt<string>(1);
        });
        return client;
    }

    private FailedNaturalLanguageEmbeddingRegistry CreateRegistry()
        => new(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance, authority: new GrantedWorker());

    private async Task<FailedNaturalLanguageEmbeddingRecord> EnqueueAsync(
        FailedNaturalLanguageEmbeddingRegistry registry, string tenant, string unit, long timestamp = 1)
    {
        await redis.Connection.GetDatabase().HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
            [new("tenantId", tenant), new("caseId", "case"), new("id", unit), new("memoryUnitId", unit)]);
        var record = new FailedNaturalLanguageEmbeddingRecord(tenant, unit, "{}", "Event", null, "case", "provider", "model", 3, timestamp, 0);
        await registry.EnqueueAsync(record, Token);
        return record;
    }
}
