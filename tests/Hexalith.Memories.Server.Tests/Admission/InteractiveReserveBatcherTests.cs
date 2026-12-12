// <copyright file="InteractiveReserveBatcherTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Admission;

using System.Collections.Concurrent;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Memories.Server.Admission;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

public sealed class InteractiveReserveBatcherTests
{
    [Fact]
    public async Task FirstDispatchIsImmediateAndWaitingRequestsFromOneTenantFollowInFifoGroupsOfAtMostFour()
    {
        FakeTimeProvider clock = new();
        InteractiveWorkBatcher batcher = new(clock);
        ITenantWorkQuotaActor first = Substitute.For<ITenantWorkQuotaActor>();
        ITenantWorkQuotaActor other = Substitute.For<ITenantWorkQuotaActor>();
        TaskCompletionSource<WorkReservation?[]> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<InteractiveWorkReserve[]> turns = new();
        first.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>()).Returns(call =>
        {
            InteractiveWorkReserve[] items = call.Arg<InteractiveWorkReserve[]>();
            turns.Enqueue(items);
            return turns.Count == 1 ? gate.Task : Task.FromResult(Array.ConvertAll(items, Grant));
        });
        other.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>())
            .Returns(call => Array.ConvertAll(call.Arg<InteractiveWorkReserve[]>(), Grant));
        CancellationToken token = TestContext.Current.CancellationToken;
        InteractiveWorkReserve Request(string id) => new(id, "f-" + id, clock.GetUtcNow().AddSeconds(1));
        InteractiveWorkReserve initialOffer = Request("initial");
        Task<bool> initial = batcher.ReserveAsync("first", first, initialOffer, token);
        turns.ShouldHaveSingleItem().ShouldHaveSingleItem().WorkId.ShouldBe("initial");
        InteractiveWorkReserve[] waitingOffers = Enumerable.Range(0, 10).Select(i => Request($"waiting-{i}")).ToArray();
        Task<bool>[] waiting = waitingOffers.Select(offer => batcher.ReserveAsync("first", first, offer, token)).ToArray();

        (await batcher.ReserveAsync("other", other, Request("neighbor"), token)).ShouldBeTrue();
        await other.Received(1).ReserveInteractiveAsync(Arg.Is<InteractiveWorkReserve[]>(items =>
            items.Length == 1 && items[0].WorkId == "neighbor"));
        turns.Count.ShouldBe(1);
        gate.SetResult([null]);
        (await initial).ShouldBeFalse();
        (await Task.WhenAll(waiting).WaitAsync(token)).ShouldAllBe(granted => granted);
        turns.Select(items => items.Length).ShouldBe([1, 4, 4, 2]);
        turns.SelectMany(items => items).ShouldBe(waitingOffers.Prepend(initialOffer));
    }

    [Fact]
    public async Task EachCallerKeepsItsOwnDeadlineAndCancellationAndOnlyLateDispatchedGrantsNeedCleanup()
    {
        FakeTimeProvider clock = new();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), nameof(TenantWorkQuotaActor), Arg.Any<ActorProxyOptions?>())
            .Returns(owner);
        WorkAdmission admission = new(proxies, clock);
        CancellationToken token = TestContext.Current.CancellationToken;
        TaskCompletionSource<WorkReservation?[]> firstReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource abandoned = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<InteractiveWorkReserve[]> turns = new();
        owner.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>()).Returns(call =>
        {
            InteractiveWorkReserve[] items = call.Arg<InteractiveWorkReserve[]>();
            turns.Enqueue(items);
            return turns.Count == 1 ? firstReply.Task : Task.FromResult(Array.ConvertAll(items, Grant));
        });
        owner.AbandonInteractiveAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(_ => { abandoned.TrySetResult(); return true; });
        owner.ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>()).Returns([true]);
        Task<WorkAdmissionLease?> first = admission.TryAcquireAsync("tenant", WorkKind.Interactive, token);
        Task<WorkAdmissionLease?> expiredInQueue = admission.TryAcquireAsync("tenant", WorkKind.Interactive, token);
        clock.Advance(TimeSpan.FromMilliseconds(500));
        using CancellationTokenSource disconnect = new();
        Task<WorkAdmissionLease?> cancelled = admission.TryAcquireAsync("tenant", WorkKind.Interactive, disconnect.Token);
        disconnect.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => cancelled);
        Task<WorkAdmissionLease?> survivor = admission.TryAcquireAsync("tenant", WorkKind.Interactive, token);
        clock.Advance(TimeSpan.FromMilliseconds(350));
        await Should.ThrowAsync<TimeoutException>(() => first);
        await Should.ThrowAsync<TimeoutException>(() => expiredInQueue);
        survivor.IsCompleted.ShouldBeFalse();

        InteractiveWorkReserve expired = turns.ShouldHaveSingleItem().ShouldHaveSingleItem();
        firstReply.SetResult([Grant(expired)]);
        await abandoned.Task.WaitAsync(token);
        await (await survivor.WaitAsync(token)).ShouldNotBeNull().DisposeAsync();
        turns.Select(items => items.Length).ShouldBe([1, 1]);
        turns.Last()[0].Deadline.ShouldBe(expired.Deadline.AddMilliseconds(500));
        await owner.Received(1).AbandonInteractiveAsync(expired.WorkId, expired.Fence);
        await owner.Received(1).AbandonInteractiveAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task AmbiguousBatchAndForeignResultsAreSettledUsingOnlyTheOriginallySentFences()
    {
        FakeTimeProvider clock = new();
        InteractiveWorkBatcher batcher = new(clock);
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(1);
        InteractiveWorkReserve first = new("first", "owned-1", deadline);
        InteractiveWorkReserve ambiguous = new("unknown", "owned-2", deadline);
        InteractiveWorkReserve wrongReply = new("mismatch", "owned-3", deadline);
        InteractiveWorkReserve survivor = new("ok", "owned-4", deadline);
        InteractiveWorkReserve displaced = new("displaced", "owned-5", deadline);
        TaskCompletionSource<WorkReservation?[]> firstReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource allCleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int cleanups = 0;
        owner.AbandonInteractiveAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(_ =>
        {
            if (Interlocked.Increment(ref cleanups) == 7)
            {
                allCleanup.TrySetResult();
            }

            return true;
        });
        owner.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>()).Returns(
            _ => firstReply.Task,
            _ => Task.FromResult<WorkReservation?[]>([Grant(ambiguous)! with { Releasing = true },
                Grant(displaced), Grant(survivor), null]),
            _ => Task.FromResult(Array.Empty<WorkReservation?>()));
        CancellationToken token = TestContext.Current.CancellationToken;
        Task<bool> initial = batcher.ReserveAsync("partition", owner, first, token);
        Task<bool> unknown = batcher.ReserveAsync("partition", owner, ambiguous, token);
        Task<bool> mismatched = batcher.ReserveAsync("partition", owner, wrongReply, token);
        Task<bool> granted = batcher.ReserveAsync("partition", owner, survivor, token);
        Task<bool> missing = batcher.ReserveAsync("partition", owner, displaced, token);
        firstReply.SetException(new HttpRequestException());
        await Should.ThrowAsync<HttpRequestException>(() => initial);
        await Should.ThrowAsync<TimeoutException>(() => unknown);
        await Should.ThrowAsync<TimeoutException>(() => mismatched);
        (await granted.WaitAsync(token)).ShouldBeTrue();
        await Should.ThrowAsync<TimeoutException>(() => missing);
        await Should.ThrowAsync<TimeoutException>(() => batcher.ReserveAsync("partition", owner, new("lost", "owned-6", deadline), token));
        await owner.Received(1).AbandonInteractiveAsync(first.WorkId, first.Fence);
        await owner.Received(1).AbandonInteractiveAsync(ambiguous.WorkId, ambiguous.Fence);
        await owner.Received(1).AbandonInteractiveAsync(wrongReply.WorkId, wrongReply.Fence);
        await owner.Received(1).AbandonInteractiveAsync("lost", "owned-6");
        await owner.Received(1).AbandonInteractiveAsync(displaced.WorkId, displaced.Fence);
        await owner.Received(5).AbandonInteractiveAsync(Arg.Any<string>(), Arg.Any<string>());
        clock.Advance(TimeSpan.FromSeconds(1));
        await allCleanup.Task.WaitAsync(token);
        await owner.Received(2).AbandonInteractiveAsync(first.WorkId, first.Fence);
        await owner.Received(2).AbandonInteractiveAsync("lost", "owned-6");
        await owner.DidNotReceive().AbandonInteractiveAsync(wrongReply.WorkId, displaced.Fence);
        await owner.DidNotReceive().AbandonInteractiveAsync(survivor.WorkId, survivor.Fence);
    }

    [Fact]
    public async Task QueuedCompletionsAndLiveOffersShareOneTenantTurnWithIndependentOutcomes()
    {
        FakeTimeProvider clock = new();
        InteractiveWorkBatcher batcher = new(clock);
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        TaskCompletionSource<bool[]> initialReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<InteractiveWorkDecisions> exchangeReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource dispatched = new(TaskCreationOptions.RunContinuationsAsynchronously);
        owner.ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>()).Returns(initialReply.Task);
        owner.ExchangeInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>(), Arg.Any<InteractiveWorkReserve[]>())
            .Returns(_ => { dispatched.TrySetResult(); return exchangeReply.Task; });

        CancellationToken token = TestContext.Current.CancellationToken;
        InteractiveWorkRelease old = new("finished", "owned");
        InteractiveWorkRelease stale = new("finished", "stale");
        InteractiveWorkReserve offer = new("next", "new", clock.GetUtcNow().AddSeconds(1));
        using CancellationTokenSource disconnect = new();
        Task first = batcher.ReleaseAsync("tenant", owner, new("initial", "initial-fence"));
        Task<bool> cancelled = batcher.ReserveAsync("tenant", owner, offer with { WorkId = "cancelled" }, disconnect.Token);
        disconnect.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => cancelled);
        Task<bool> admitted = batcher.ReserveAsync("tenant", owner, offer, token);
        Task confirmed = batcher.ReleaseAsync("tenant", owner, old);
        Task rejected = batcher.ReleaseAsync("tenant", owner, stale);
        initialReply.SetResult([true]);
        await first.WaitAsync(token);
        await dispatched.Task.WaitAsync(token);
        confirmed.IsCompleted.ShouldBeFalse();
        admitted.IsCompleted.ShouldBeFalse();
        await owner.Received(1).ExchangeInteractiveAsync(
            Arg.Is<InteractiveWorkRelease[]>(items => items.SequenceEqual(new[] { old, stale })),
            Arg.Is<InteractiveWorkReserve[]>(items => items.Length == 1 && items[0] == offer));
        exchangeReply.SetResult(new([true, false], [Grant(offer)]));
        await confirmed.WaitAsync(token);
        await Should.ThrowAsync<InvalidOperationException>(() => rejected);
        (await admitted.WaitAsync(token)).ShouldBeTrue();
    }

    [Fact]
    public async Task NextWaitingActorTurnIsInitiatedBeforeCompletedTurnContinuationsRun()
    {
        FakeTimeProvider clock = new();
        InteractiveWorkBatcher batcher = new(clock);
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        TaskCompletionSource<WorkReservation?[]> firstReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<WorkReservation?[]> secondReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool firstCompletedWhenSecondDispatched = true;
        Task<bool>? firstTask = null;
        int calls = 0;
        owner.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>()).Returns(_ =>
        {
            int turn = Interlocked.Increment(ref calls);
            if (turn == 1)
            {
                return firstReply.Task;
            }

            firstCompletedWhenSecondDispatched = firstTask?.IsCompleted ?? true;
            return secondReply.Task;
        });

        CancellationToken token = TestContext.Current.CancellationToken;
        InteractiveWorkReserve first = new("first", "f-1", clock.GetUtcNow().AddSeconds(1));
        InteractiveWorkReserve second = new("second", "f-2", clock.GetUtcNow().AddSeconds(1));
        firstTask = batcher.ReserveAsync("tenant", owner, first, token);
        Task<bool> secondTask = batcher.ReserveAsync("tenant", owner, second, token);

        firstReply.SetResult([Grant(first)]);
        (await firstTask.WaitAsync(token)).ShouldBeTrue();
        firstCompletedWhenSecondDispatched.ShouldBeFalse();
        secondTask.IsCompleted.ShouldBeFalse();

        secondReply.SetResult([Grant(second)]);
        (await secondTask.WaitAsync(token)).ShouldBeTrue();
    }

    private static WorkReservation? Grant(InteractiveWorkReserve work)
        => new(work.WorkId, work.Fence, WorkKind.Interactive, null, work.Deadline, Running: true);
}
