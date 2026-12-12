// <copyright file="InteractiveReleaseBatcherTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Admission;

using System.Collections.Concurrent;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Memories.Server.Admission;

using NSubstitute;

using Shouldly;

public sealed class InteractiveReleaseBatcherTests
{
    [Fact]
    public async Task DisposalFlushesFirstImmediatelyAndCoalescesOnlyWaitingRequestsForTheSamePartition()
    {
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        ConcurrentDictionary<string, string> firstFences = new(StringComparer.Ordinal);
        ConcurrentDictionary<string, string> otherFences = new(StringComparer.Ordinal);
        ITenantWorkQuotaActor first = InstallOwner(proxies, "first", firstFences);
        ITenantWorkQuotaActor other = InstallOwner(proxies, "other", otherFences);
        TaskCompletionSource<bool[]> firstReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool[]> secondReply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource secondStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<InteractiveWorkRelease[]> batches = new();
        first.ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>()).Returns(call =>
        {
            InteractiveWorkRelease[] releases = call.Arg<InteractiveWorkRelease[]>();
            batches.Enqueue(releases);
            if (batches.Count == 1)
            {
                return firstReply.Task;
            }

            if (batches.Count == 2)
            {
                secondStarted.SetResult();
                return secondReply.Task;
            }

            return Task.FromResult(Array.ConvertAll(releases, static _ => true));
        });
        other.ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>()).Returns([true]);
        WorkAdmission admission = new(proxies);
        CancellationToken token = TestContext.Current.CancellationToken;
        async Task<WorkAdmissionLease> AcquireAsync(string tenant)
            => (await admission.TryAcquireAsync(tenant, WorkKind.Interactive, token)).ShouldNotBeNull();

        WorkAdmissionLease firstLease = await AcquireAsync("first");
        List<WorkAdmissionLease> waitingLeases = [];
        for (int i = 0; i < InteractiveWorkRelease.MaxBatchSize + 2; i++)
        {
            waitingLeases.Add(await AcquireAsync("first"));
        }

        Task initial = firstLease.DisposeAsync().AsTask();
        batches.ShouldHaveSingleItem().ShouldHaveSingleItem();
        firstLease.DisposeAsync().AsTask().ShouldBeSameAs(initial);
        Task[] waiting = waitingLeases.Select(lease => lease.DisposeAsync().AsTask()).ToArray();

        await (await AcquireAsync("other")).DisposeAsync();
        await other.Received(1).ReleaseInteractiveAsync(Arg.Is<InteractiveWorkRelease[]>(items =>
            items.Length == 1 && items[0].Fence == otherFences[items[0].WorkId]));
        batches.Count.ShouldBe(1);
        initial.IsCompleted.ShouldBeFalse();
        waiting.ShouldAllBe(task => !task.IsCompleted);

        firstReply.SetResult([true]);
        await initial.WaitAsync(token);
        await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
        batches.Select(batch => batch.Length).ShouldBe([1, InteractiveWorkRelease.MaxBatchSize]);
        waiting.ShouldAllBe(task => !task.IsCompleted);
        bool[] results = Enumerable.Repeat(true, InteractiveWorkRelease.MaxBatchSize).ToArray();
        results[1] = false;
        secondReply.SetResult(results);
        await Should.ThrowAsync<InvalidOperationException>(() => waiting[1].WaitAsync(token));
        await Task.WhenAll(waiting.Where((_, index) => index != 1)).WaitAsync(token);

        batches.Select(batch => batch.Length).ShouldBe([1, InteractiveWorkRelease.MaxBatchSize, 2]);
        var sent = batches.SelectMany(batch => batch).ToArray();
        sent.Select(item => item.WorkId).Distinct().Count().ShouldBe(waiting.Length + 1);
        sent.ShouldAllBe(item => item.Fence == firstFences[item.WorkId]);
    }

    [Fact]
    public async Task AnInvalidReplyOrActorExceptionFailsTheAwaitingDisposalAndLaterWorkStillDrains()
    {
        InteractiveWorkBatcher batcher = new(TimeProvider.System);
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        owner.ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>()).Returns(
            _ => Task.FromException<bool[]>(new TimeoutException()),
            _ => Task.FromResult(Array.Empty<bool>()));

        await Should.ThrowAsync<TimeoutException>(() => batcher.ReleaseAsync("first", owner, new("one", "f1")));
        await Should.ThrowAsync<InvalidOperationException>(() => batcher.ReleaseAsync("first", owner, new("two", "f2")));
        // An idle partition must drop the previous queue and its actor proxy.
        ITenantWorkQuotaActor nextOwner = Substitute.For<ITenantWorkQuotaActor>();
        nextOwner.ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>()).Returns([true]);
        await batcher.ReleaseAsync("first", nextOwner, new("three", "f3"));
        await nextOwner.Received(1).ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>());
    }

    private static ITenantWorkQuotaActor InstallOwner(IActorProxyFactory proxies, string tenant, ConcurrentDictionary<string, string> fences)
    {
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(
            new ActorId(WorkAdmission.Partition(tenant)), nameof(TenantWorkQuotaActor), Arg.Any<ActorProxyOptions?>()).Returns(owner);
        owner.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>()).Returns(call =>
            Array.ConvertAll<InteractiveWorkReserve, WorkReservation?>(call.Arg<InteractiveWorkReserve[]>(), work =>
            {
                fences[work.WorkId] = work.Fence;
                return new(work.WorkId, work.Fence, WorkKind.Interactive, null, DateTimeOffset.UtcNow, Running: true);
            }));
        return owner;
    }
}
