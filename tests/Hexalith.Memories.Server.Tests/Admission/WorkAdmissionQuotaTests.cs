// <copyright file="WorkAdmissionQuotaTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Admission;

using System.Reflection;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;
using Dapr.Common.Serialization;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

public sealed class WorkAdmissionQuotaTests
{
    [Fact]
    public async Task DefaultPendingOwnersRejectTheFirstExcessUnitWithoutDiscardingTheQueue()
    {
        const int tenantCap = 1_000;
        const int deploymentCap = 10_000;
        IOptions<WorkAdmissionOptions> limits = Options.Create(new WorkAdmissionOptions());
        limits.Value.TenantPending.ShouldBe(tenantCap);
        limits.Value.DeploymentPending.ShouldBe(deploymentCap);

        FakeTimeProvider clock = new();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        DeploymentWorkQuotaActor deployment = new(ActorHost.CreateForTest<DeploymentWorkQuotaActor>(), limits, clock);
        TenantWorkQuotaActor tenant = new(ActorHost.CreateForTest<TenantWorkQuotaActor>(), proxies, limits, clock);
        DateTimeOffset now = clock.GetUtcNow();
        Dictionary<string, WorkReservation> tenantQueue = Enumerable.Range(0, tenantCap).ToDictionary(
            i => $"work-{i}",
            i => new WorkReservation($"work-{i}", $"fence-{i}", WorkKind.Ingestion, $"workflow-{i}", now),
            StringComparer.Ordinal);
        Dictionary<string, DeploymentReservation> deploymentQueue = Enumerable.Range(0, deploymentCap).ToDictionary(
            i => $"fence-{i}",
            i => new DeploymentReservation($"partition-{i / tenantCap}", false, EnqueuedAt: now),
            StringComparer.Ordinal);
        SubstituteActorState(tenant, tenantQueue);
        IActorStateManager deploymentState = SubstituteActorState(deployment, deploymentQueue);

        (await tenant.ReserveAsync("extra", WorkKind.Ingestion, "extra-workflow")).ShouldBeNull();
        (await tenant.GetOutstandingAsync()).ShouldBe(tenantQueue.Values, ignoreOrder: true);
        (await deployment.ReserveAsync("new-partition", "extra-fence", false, true)).ShouldBeFalse();
        await deploymentState.DidNotReceive().SetStateAsync(
            Arg.Any<string>(), Arg.Any<Dictionary<string, DeploymentReservation>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TenantPendingCapKeepsTheOriginalFenceForRetriesAndRejectsForeignCleanup()
    {
        (TenantWorkQuotaActor first, _, DeploymentWorkQuotaActor deployment) = CreateOwners();
        WorkReservation initial = (await first.ReserveAsync("unit", WorkKind.Ingestion, "workflow")).ShouldNotBeNull();
        (await first.ReserveAsync("unit", WorkKind.Ingestion, "workflow")).ShouldBe(initial);
        (await first.ReserveAsync("second", WorkKind.Batch, "second")).ShouldBeNull();
        (await first.ReleaseAsync(initial.WorkId, "not-its-fence")).ShouldBeFalse();
        (await deployment.ReleaseAsync("other-tenant", initial.Fence)).ShouldBeFalse();
        (await first.GetOutstandingAsync()).ShouldBe([initial]);

        (await first.ReleaseAsync(initial.WorkId, initial.Fence)).ShouldBeTrue();
        WorkReservation next = (await first.ReserveAsync("unit", WorkKind.Ingestion, "workflow")).ShouldNotBeNull();
        next.Fence.ShouldNotBe(initial.Fence);
        (await first.ReleaseAsync(initial.WorkId, initial.Fence)).ShouldBeFalse();
        (await first.GetOutstandingAsync()).ShouldBe([next]);
    }

    [Fact]
    public async Task AnEarlierRunningResponseCannotStartAfterItsFenceWasReplaced()
    {
        (TenantWorkQuotaActor owner, _, _) = CreateOwners();
        WorkReservation initial = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "workflow")).ShouldNotBeNull();
        WorkReservation running = (await owner.StartOwnedAsync(initial.WorkId, initial.Fence)).ShouldNotBeNull();
        running.Running.ShouldBeTrue();
        running.StartedAt.ShouldNotBeNull();

        (await owner.ReleaseAsync(initial.WorkId, initial.Fence)).ShouldBeTrue();
        WorkReservation replacement = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "workflow")).ShouldNotBeNull();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(new ActorId(WorkAdmission.Partition("tenant")), nameof(TenantWorkQuotaActor),
            Arg.Any<ActorProxyOptions?>()).Returns(owner);
        StartAdmittedWorkActivity start = new(new WorkAdmission(proxies));
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns("workflow");

        var lost = await Should.ThrowAsync<InvalidOperationException>(
            () => start.RunAsync(context, new("tenant", running.WorkId, WorkKind.Ingestion, running)));
        lost.Message.ShouldBe("work-admission-ownership-lost");
        (await owner.FindAsync(replacement.WorkId)).ShouldBe(replacement);

        WorkReservation started = (await start.RunAsync(context,
            new("tenant", replacement.WorkId, WorkKind.Ingestion, replacement))).ShouldNotBeNull();
        started.ShouldBe(await owner.FindAsync(replacement.WorkId));
        started.Running.ShouldBeTrue();
        started.StartedAt.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(WorkKind.Batch)]
    [InlineData(WorkKind.Repair)]
    [InlineData(WorkKind.Recovery)]
    [InlineData(WorkKind.Migration)]
    public async Task BackgroundCapPlusOneRefusesWithoutDisplacingAcceptedWork(WorkKind kind)
    {
        (TenantWorkQuotaActor first, TenantWorkQuotaActor second, _) = CreateOwners();
        WorkReservation accepted = (await first.ReserveAsync("waiting", kind, kind == WorkKind.Migration ? null : "wf")).ShouldNotBeNull();
        (await first.ReserveAsync("extra", kind, kind == WorkKind.Migration ? null : "extra-wf")).ShouldBeNull();
        (await first.GetOutstandingAsync()).ShouldBe([accepted]);
        WorkReservation neighbor = (await second.ReserveAsync("neighbor", WorkKind.Interactive, null)).ShouldNotBeNull();
        (await second.TryStartAsync(neighbor.WorkId, neighbor.Fence)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeploymentAndTenantCeilingsAreSeparateAndProtectInteractiveHeadroom()
    {
        (TenantWorkQuotaActor first, TenantWorkQuotaActor second, DeploymentWorkQuotaActor deployment) = CreateOwners();
        WorkReservation one = (await first.ReserveAsync("one", WorkKind.Batch, "wf1")).ShouldNotBeNull();
        WorkReservation two = (await second.ReserveAsync("two", WorkKind.Repair, "wf2")).ShouldNotBeNull();
        (await deployment.ReserveAsync("partition-three", "three", false, false)).ShouldBeFalse();
        (await first.TryStartAsync(one.WorkId, one.Fence)).ShouldBeTrue();
        (await second.TryStartAsync(two.WorkId, two.Fence)).ShouldBeTrue();

        WorkReservation queued = (await second.ReserveAsync("restore", WorkKind.Recovery, "wf3")).ShouldNotBeNull();
        (await second.TryStartAsync(queued.WorkId, queued.Fence)).ShouldBeFalse();
        WorkReservation live = (await second.ReserveAsync("query", WorkKind.Interactive, null)).ShouldNotBeNull();
        (await second.TryStartAsync(live.WorkId, live.Fence)).ShouldBeTrue();

        (await second.ReleaseAsync(live.WorkId, live.Fence)).ShouldBeTrue();
        (await second.ReleaseAsync(two.WorkId, two.Fence)).ShouldBeTrue();
        (await second.TryStartAsync(queued.WorkId, queued.Fence)).ShouldBeTrue();
    }

    [Fact]
    public async Task SingleIngestUsesPriorityHeadroomAndStillCountsAgainstDurablePending()
    {
        (TenantWorkQuotaActor first, _, _) = CreateOwners();
        WorkReservation batch = (await first.ReserveAsync("batch", WorkKind.Batch, "batch-workflow")).ShouldNotBeNull();
        (await first.TryStartAsync(batch.WorkId, batch.Fence)).ShouldBeTrue();

        WorkReservation ingest = (await first.ReserveAsync("ingest", WorkKind.Ingestion, "ingest-workflow")).ShouldNotBeNull();
        (await first.ReserveAsync("extra", WorkKind.Ingestion, "extra-workflow")).ShouldBeNull();
        (await first.TryStartAsync(ingest.WorkId, ingest.Fence)).ShouldBeTrue();

        WorkReservation query = (await first.ReserveAsync("query", WorkKind.Interactive, null)).ShouldNotBeNull();
        (await first.TryStartAsync(query.WorkId, query.Fence)).ShouldBeTrue();
    }

    [Fact]
    public void LeastRecentlyServedTenantWinsWithoutHeadOfLineBlocking()
    {
        Dictionary<string, DeploymentReservation> entries = new(StringComparer.Ordinal)
        {
            ["a-running"] = new("tenant-a", false, Ready: true, Running: true),
            ["a-ready"] = new("tenant-a", false, Ready: true),
            ["b-ready"] = new("tenant-b", false, Ready: true),
            ["c-not-ready"] = new("tenant-c", false),
        };
        Dictionary<string, long> turns = new(StringComparer.Ordinal) { ["tenant-a"] = 2, ["tenant-b"] = 1 };
        DeploymentWorkQuotaActor.SelectEligible(entries, turns, Limits()).ShouldBe("b-ready");
        entries["c-live"] = new("tenant-c", true, Ready: true);
        DeploymentWorkQuotaActor.SelectEligible(entries, turns, Limits()).ShouldBe("c-live");
    }

    [Fact]
    public async Task AmbiguousDeploymentConfirmationRetainsTheSameIdentityAndFence()
    {
        WorkAdmissionOptions limits = Limits();
        ITenantWorkQuotaActor first;
        IDeploymentWorkQuotaActor global = Substitute.For<IDeploymentWorkQuotaActor>();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(global);
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor actor = new(host, proxies, Options.Create(limits), new FakeTimeProvider());
        SubstituteActorState<WorkReservation>(actor);
        first = actor;

        global.ReserveAsync("partition", Arg.Any<string>(), false, true).Returns(
            _ => Task.FromException<bool>(new TimeoutException()),
            _ => Task.FromResult(true));
        await Should.ThrowAsync<TimeoutException>(() => first.ReserveAsync("unit", WorkKind.Ingestion, "wf"));
        WorkReservation pending = (await first.GetOutstandingAsync()).ShouldHaveSingleItem();
        WorkReservation recovered = (await first.ReserveAsync("unit", WorkKind.Ingestion, "wf")).ShouldNotBeNull();
        recovered.ShouldBe(pending);
        await global.Received(2).ReserveAsync("partition", pending.Fence, false, true);
    }

    [Fact]
    public async Task InterruptedGlobalReleaseStaysFencedUntilTenantOwnerReconcilesIt()
    {
        IDeploymentWorkQuotaActor global = Substitute.For<IDeploymentWorkQuotaActor>();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(global);
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor actor = new(host, proxies, Options.Create(Limits()), new FakeTimeProvider());
        SubstituteActorState<WorkReservation>(actor);
        global.ReserveAsync("partition", Arg.Any<string>(), false, false).Returns(true);
        WorkReservation old = (await actor.ReserveAsync("unit", WorkKind.Repair, "repair-wf")).ShouldNotBeNull();
        global.ReleaseAsync("partition", old.Fence).Returns(
            _ => Task.FromException<bool>(new TimeoutException()),
            _ => Task.FromResult(true));

        await Should.ThrowAsync<TimeoutException>(() => actor.ReleaseAsync(old.WorkId, old.Fence));
        (await actor.FindAsync(old.WorkId)).ShouldNotBeNull().Releasing.ShouldBeTrue();
        (await actor.ReleaseAsync(old.WorkId, "foreigner")).ShouldBeFalse();
        WorkReservation next = (await actor.ReserveAsync("backfill", WorkKind.Recovery, "restore-wf")).ShouldNotBeNull();
        next.Fence.ShouldNotBe(old.Fence);
        (await actor.FindAsync(old.WorkId)).ShouldBeNull();
        (await actor.ReleaseAsync(next.WorkId, old.Fence)).ShouldBeFalse();
        await global.Received(2).ReleaseAsync("partition", old.Fence);
    }

    [Fact]
    public async Task BatchedReleasesRejectForeignStaleAndNonInteractiveFencesAndPreserveDeploymentFairness()
    {
        (TenantWorkQuotaActor first, TenantWorkQuotaActor second, DeploymentWorkQuotaActor deployment) = CreateOwners();
        WorkReservation old = (await first.ReserveAsync("one", WorkKind.Interactive, null)).ShouldNotBeNull();
        (await first.ReleaseAsync(old.WorkId, old.Fence)).ShouldBeTrue();
        WorkReservation one = (await first.ReserveAsync("one", WorkKind.Interactive, null)).ShouldNotBeNull();
        WorkReservation two = (await first.ReserveAsync("two", WorkKind.Interactive, null)).ShouldNotBeNull();
        WorkReservation foreign = (await second.ReserveAsync("one", WorkKind.Interactive, null)).ShouldNotBeNull();
        (await second.ReserveAsync("elsewhere", WorkKind.Interactive, null)).ShouldNotBeNull();
        WorkReservation a = (await first.ReserveAsync("background", WorkKind.Batch, "batch")).ShouldNotBeNull();
        WorkReservation b = (await second.ReserveAsync("repair", WorkKind.Repair, "repair-wf")).ShouldNotBeNull();
        (await first.TryStartAsync(a.WorkId, a.Fence)).ShouldBeFalse();
        (await second.TryStartAsync(b.WorkId, b.Fence)).ShouldBeFalse();

        (await first.ReleaseInteractiveAsync([
            new(old.WorkId, old.Fence), new(one.WorkId, foreign.Fence), new(a.WorkId, a.Fence),
            new(one.WorkId, one.Fence), new(two.WorkId, two.Fence), new(one.WorkId, one.Fence),
        ])).ShouldBe([false, false, false, true, true, true]);

        (await second.FindAsync(foreign.WorkId)).ShouldBe(foreign);
        (await first.GetOutstandingAsync()).ShouldBe([a]);
        // Both prior deployment releases granted a waiting fence before any new offer.
        (await deployment.TryAcquireInteractiveAsync("third-partition", "new-query")).ShouldBeFalse();
        (await first.TryStartAsync(a.WorkId, a.Fence)).ShouldBeTrue();
        (await second.TryStartAsync(b.WorkId, b.Fence)).ShouldBeTrue();
    }

    [Fact]
    public async Task ExchangePromotesReadyWorkBeforeRefillingAndCannotReplayTheReleasedFence()
    {
        (TenantWorkQuotaActor owner, TenantWorkQuotaActor other, DeploymentWorkQuotaActor deployment) = CreateOwners();
        DateTimeOffset deadline = DateTimeOffset.MaxValue;
        InteractiveWorkReserve[] offers = Enumerable.Range(0, 3).Select(i => new InteractiveWorkReserve($"work-{i}", $"f-{i}", deadline)).ToArray();
        (await owner.ReserveInteractiveAsync(offers)).ShouldAllBe(work => work != null && work.Running);
        WorkReservation foreign = (await other.ReserveAsync("foreign", WorkKind.Interactive, null)).ShouldNotBeNull();
        WorkReservation pending = (await other.ReserveAsync("repair", WorkKind.Repair, "repair-workflow")).ShouldNotBeNull();
        (await other.TryStartAsync(pending.WorkId, pending.Fence)).ShouldBeFalse();
        InteractiveWorkReserve next = new("next", "new-fence", deadline);
        InteractiveWorkDecisions exchange = await owner.ExchangeInteractiveAsync([
            new(offers[0].WorkId, offers[0].Fence),
            new(foreign.WorkId, foreign.Fence),
        ], [next, offers[0]]);
        exchange.Released.ShouldBe([true, false]);
        exchange.Reserved.ShouldBe([null, null]);
        (await other.TryStartAsync(pending.WorkId, pending.Fence)).ShouldBeTrue();
        (await other.FindAsync(foreign.WorkId)).ShouldBe(foreign);
        (await owner.FindAsync(offers[0].WorkId)).ShouldBeNull();

        (await other.ReleaseAsync(pending.WorkId, pending.Fence)).ShouldBeTrue();
        var replay = await deployment.AcquireInteractiveBatchAsync("partition-one", [new(offers[0].Fence, deadline)]);
        replay[offers[0].Fence].ShouldBeFalse();
        (await owner.ReserveInteractiveAsync([next]))[0].ShouldNotBeNull().Running.ShouldBeTrue();
    }

    [Fact]
    public async Task LostExchangeReplyKeepsBothIntentsAndRecoverySettlesOnlyExactFences()
    {
        FakeTimeProvider clock = new();
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        TenantWorkQuotaActor owner = new(host, proxies, Options.Create(Limits()), clock);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(1);
        WorkReservation old = new("completed", "owned", WorkKind.Interactive, null, clock.GetUtcNow(), Running: true, InteractiveDeadline: deadline);
        WorkReservation untouched = old with { WorkId = "other", Fence = "other-fence" };
        IActorStateManager persisted = SubstituteActorState(owner, new Dictionary<string, WorkReservation> { [old.WorkId] = old, [untouched.WorkId] = untouched });
        InteractiveWorkReserve next = new("new", "new-fence", deadline);
        InteractiveWorkRelease release = new(old.WorkId, old.Fence);
        deployment.ExchangeInteractiveAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>(), Arg.Any<DeploymentInteractiveOffer[]>())
            .Returns(Task.FromException<DeploymentInteractiveDecisions>(new TimeoutException()));
        ConfirmInteractiveReleases(deployment);
        await Should.ThrowAsync<TimeoutException>(() => owner.ExchangeInteractiveAsync([release], [next]));
        await persisted.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());

        TenantWorkQuotaActor restarted = new(host, proxies, Options.Create(Limits()), clock);
        typeof(Actor).GetProperty(nameof(Actor.StateManager))!.SetValue(restarted, persisted);
        (await restarted.FindAsync(old.WorkId)).ShouldNotBeNull().Releasing.ShouldBeTrue();
        WorkReservation intent = (await restarted.FindAsync(next.WorkId)).ShouldNotBeNull();
        intent.Fence.ShouldBe(next.Fence);
        intent.Running.ShouldBeFalse();
        (await restarted.AbandonInteractiveAsync(next.WorkId, untouched.Fence)).ShouldBeFalse();
        (await restarted.AbandonInteractiveAsync(next.WorkId, next.Fence)).ShouldBeTrue();
        (await restarted.ReleaseInteractiveAsync([release])).ShouldBe([true]);
        (await restarted.GetOutstandingAsync()).ShouldBe([untouched]);
    }

    [Fact]
    public async Task InterruptedBatchKeepsAllDurableIntentsAndReplayFinishesOnlyTheConfirmedFences()
    {
        IDeploymentWorkQuotaActor global = Substitute.For<IDeploymentWorkQuotaActor>();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(global);
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor actor = new(host, proxies, Options.Create(Limits()), new FakeTimeProvider());
        DateTimeOffset now = DateTimeOffset.UtcNow;
        WorkReservation first = new("one", "f1", WorkKind.Interactive, null, now, Running: true);
        WorkReservation second = new("two", "f2", WorkKind.Interactive, null, now, Running: true);
        WorkReservation contested = new("three", "foreign", WorkKind.Interactive, null, now, Running: true);
        WorkReservation untouched = new("other", "other-fence", WorkKind.Interactive, null, now, Running: true);
        WorkReservation[] originals = [first, second, contested, untouched];
        IActorStateManager state = SubstituteActorState(actor, originals.ToDictionary(work => work.WorkId, StringComparer.Ordinal));
        InteractiveWorkRelease[] batch = [new("one", "f1"), new("two", "f2"), new("three", "foreign")];
        global.ReleaseInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>()).Returns(
            _ => Task.FromException<Dictionary<string, bool>>(new TimeoutException()),
            _ => Task.FromResult(new Dictionary<string, bool>(StringComparer.Ordinal) { ["f1"] = true, ["f2"] = true, ["foreign"] = false }));

        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => actor.ReleaseInteractiveAsync(
            Enumerable.Repeat(batch[0], InteractiveWorkRelease.MaxBatchSize + 1).ToArray()));
        await state.DidNotReceive().SaveStateAsync(Arg.Any<CancellationToken>());
        await Should.ThrowAsync<TimeoutException>(() => actor.ReleaseInteractiveAsync(batch));
        await state.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            _ = state.SaveStateAsync(Arg.Any<CancellationToken>());
            _ = global.ReleaseInteractiveBatchAsync("partition", Arg.Is<DeploymentInteractiveOffer[]>(offers => offers.Select(offer => offer.Fence).SequenceEqual(new[] { "f1", "f2", "foreign" })));
        });
        WorkReservation[] durable = await actor.GetOutstandingAsync();
        durable.Where(work => work.WorkId != untouched.WorkId).ShouldAllBe(work => work.Releasing);
        durable.Single(work => work.WorkId == untouched.WorkId).ShouldBe(untouched);

        TenantWorkQuotaActor reactivated = new(host, proxies, Options.Create(Limits()), new FakeTimeProvider());
        IActorStateManager recovered = SubstituteActorState(reactivated, durable.ToDictionary(work => work.WorkId, StringComparer.Ordinal));
        (await reactivated.ReleaseInteractiveAsync(batch)).ShouldBe([true, true, false]);
        await recovered.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
        (await reactivated.GetOutstandingAsync()).ShouldBe([contested with { Releasing = true }, untouched], ignoreOrder: true);
        await global.Received(2).ReleaseInteractiveBatchAsync("partition", Arg.Is<DeploymentInteractiveOffer[]>(offers =>
            offers.Select(offer => offer.Fence).SequenceEqual(new[] { "f1", "f2", "foreign" })));
    }

    [Fact]
    public async Task InteractiveReserveSharesTenantWritesWhilePreservingExactDuplicateCapAndIndividualDeploymentDecisions()
    {
        FakeTimeProvider clock = new();
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor actor = new(host, proxies, Options.Create(Limits()), clock);
        IActorStateManager state = SubstituteActorState<WorkReservation>(actor);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(1);
        InteractiveWorkReserve first = new("first", "f1", deadline);
        InteractiveWorkReserve refused = new("refused", "f2", deadline);
        InteractiveWorkReserve partial = new("lost", "f3", deadline);
        // A missing decision is ambiguous even when other fences have explicit results.
        deployment.AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>())
            .Returns(new Dictionary<string, bool>(StringComparer.Ordinal) { [first.Fence] = true, [refused.Fence] = false });
        ConfirmInteractiveReleases(deployment);

        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => actor.ReserveInteractiveAsync(
            Enumerable.Repeat(first, InteractiveWorkReserve.MaxBatchSize + 1).ToArray()));
        WorkReservation?[] results = await actor.ReserveInteractiveAsync([first, first, first with { Fence = "other" },
            first with { WorkId = "alias" }, refused, partial, new("excess", "f4", deadline)]);
        WorkReservation granted = results[0].ShouldNotBeNull();
        granted.Running.ShouldBeTrue();
        WorkReservation unknown = results[5].ShouldNotBeNull();
        unknown.Releasing.ShouldBeTrue();
        results.ShouldBe([granted, granted, null, null, null, unknown, null]);
        (await actor.GetOutstandingAsync()).ShouldBe([granted, unknown], ignoreOrder: true);
        await state.Received(2).SaveStateAsync(Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            _ = state.SaveStateAsync(Arg.Any<CancellationToken>());
            _ = deployment.AcquireInteractiveBatchAsync("partition", Arg.Is<DeploymentInteractiveOffer[]>(offers =>
                offers.Select(offer => offer.Fence).SequenceEqual(new[] { "f1", "f2", "f3" }) && offers.All(offer => offer.Deadline == deadline)));
            _ = state.SaveStateAsync(Arg.Any<CancellationToken>());
        });
        await deployment.Received(1).AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>());

        // Losing the reserve reply and replaying after expiry must reveal the same
        // live grant for exact cleanup. A genuinely new, expired offer gets no slot.
        clock.Advance(TimeSpan.FromSeconds(2));
        (await actor.ReserveInteractiveAsync([first, first with { Fence = "foreign" }, new("expired", "never", deadline)]))
            .ShouldBe([granted, null, null]);
        await deployment.Received(1).AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>());
        (await actor.AbandonInteractiveAsync(first.WorkId, "foreign")).ShouldBeFalse();
        (await actor.FindAsync(first.WorkId)).ShouldBe(granted);
        // The next reserve turn reconciled the unknown fence after its offer expired.
        (await actor.FindAsync(partial.WorkId)).ShouldBeNull();
        (await actor.GetOutstandingAsync()).ShouldBe([granted]);
        await deployment.DidNotReceive().ReleaseInteractiveBatchAsync("partition", Arg.Is<DeploymentInteractiveOffer[]>(offers => offers.Any(offer => offer.Fence == first.Fence)));
    }

    [Fact]
    public async Task DeploymentBatchEnforcesBothRunningCapsAndKeepsPerFenceDeadlinesOnReplay()
    {
        FakeTimeProvider clock = new();
        DeploymentWorkQuotaActor actor = new(ActorHost.CreateForTest<DeploymentWorkQuotaActor>(), Options.Create(Limits()), clock);
        IActorStateManager state = SubstituteActorState<DeploymentReservation>(actor);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(1);
        DeploymentInteractiveOffer[] offers = new[] { "first", "second", "third", "tenant-excess" }
            .Select(fence => new DeploymentInteractiveOffer(fence, deadline)).ToArray();
        var decisions = await actor.AcquireInteractiveBatchAsync("one", [new("expired", clock.GetUtcNow()), .. offers]);
        decisions.Where(pair => pair.Value).Select(pair => pair.Key).ShouldBe(["first", "second", "third"]);
        decisions["expired"].ShouldBeFalse();
        decisions["tenant-excess"].ShouldBeFalse();
        await state.Received(1).SetStateAsync("capacity", Arg.Any<Dictionary<string, DeploymentReservation>>(), Arg.Any<CancellationToken>());
        (await actor.AcquireInteractiveBatchAsync("two", [offers[0], new("fourth", deadline), new("global-excess", deadline)]))
            .ShouldBe(new Dictionary<string, bool> { ["first"] = false, ["fourth"] = true, ["global-excess"] = false });
        clock.Advance(TimeSpan.FromSeconds(1));
        (await actor.AcquireInteractiveBatchAsync("one", offers))[offers[0].Fence].ShouldBeTrue();
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => actor.AcquireInteractiveBatchAsync("one",
            Enumerable.Repeat(offers[0], InteractiveWorkReserve.MaxBatchSize + 1).ToArray()));
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => actor.ReleaseInteractiveBatchAsync("one",
            Enumerable.Repeat(offers[0], InteractiveWorkRelease.MaxBatchSize + 1).ToArray()));
    }

    [Fact]
    public async Task ReactivatedDeploymentRejectsLateAcquiresAfterReleaseAndAbandonEvenIfReleaseArrivedFirst()
    {
        FakeTimeProvider clock = new();
        ActorHost host = ActorHost.CreateForTest<DeploymentWorkQuotaActor>();
        DeploymentWorkQuotaActor actor = new(host, Options.Create(Limits()), clock);
        IActorStateManager persisted = SubstituteActorState<DeploymentReservation>(actor);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(1);
        DeploymentInteractiveOffer granted = new("original", deadline);
        DeploymentInteractiveOffer overtaken = new("delayed", deadline);
        (await actor.AcquireInteractiveBatchAsync("one", [granted]))[granted.Fence].ShouldBeTrue();
        (await actor.ReleaseInteractiveBatchAsync("other", [granted]))[granted.Fence].ShouldBeFalse();
        (await actor.ReleaseInteractiveBatchAsync("one", [granted, overtaken, granted])).Values.ShouldAllBe(confirmed => confirmed);
        DeploymentWorkQuotaActor restarted = new(host, Options.Create(Limits()), clock);
        typeof(Actor).GetProperty(nameof(Actor.StateManager))!.SetValue(restarted, persisted);
        (await restarted.AcquireInteractiveBatchAsync("one", [granted, overtaken])).Values.ShouldAllBe(confirmed => !confirmed);
        (await restarted.GetPartitionsAsync()).ShouldBeEmpty();

        // Abandoning an absent fence must never revoke another partition's ownership.
        (await restarted.AcquireInteractiveBatchAsync("other", [overtaken]))[overtaken.Fence].ShouldBeTrue();
        (await restarted.ReleaseInteractiveBatchAsync("one", [overtaken]))[overtaken.Fence].ShouldBeFalse();
        (await restarted.ReleaseInteractiveBatchAsync("other", [overtaken]))[overtaken.Fence].ShouldBeTrue();
        clock.Advance(TimeSpan.FromSeconds(1));
        (await restarted.AcquireInteractiveBatchAsync("one", [granted, overtaken])).Values.ShouldAllBe(confirmed => !confirmed);
        (await restarted.GetPartitionsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task LegacyPendingTenantIntentReceivesADeadlineBeforeItsFirstBatchedDeploymentOffer()
    {
        FakeTimeProvider clock = new();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor actor = new(host, proxies, Options.Create(Limits()), clock);
        WorkReservation legacy = new("work", "fence", WorkKind.Interactive, null, clock.GetUtcNow());
        IActorStateManager state = SubstituteActorState(actor, new Dictionary<string, WorkReservation> { [legacy.WorkId] = legacy });
        deployment.AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>())
            .Returns(Task.FromException<Dictionary<string, bool>>(new TimeoutException()));
        ConfirmInteractiveReleases(deployment);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(1);
        WorkReservation uncertain = (await actor.ReserveInteractiveAsync([new(legacy.WorkId, legacy.Fence, deadline)]))[0].ShouldNotBeNull();
        uncertain.Releasing.ShouldBeTrue();
        uncertain.InteractiveDeadline.ShouldBe(deadline);
        Received.InOrder(() =>
        {
            _ = state.SaveStateAsync(Arg.Any<CancellationToken>());
            _ = deployment.AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>());
            _ = state.SaveStateAsync(Arg.Any<CancellationToken>());
        });
        (await actor.AbandonInteractiveAsync(legacy.WorkId, legacy.Fence)).ShouldBeTrue();
        await deployment.Received(1).ReleaseInteractiveBatchAsync("partition", Arg.Is<DeploymentInteractiveOffer[]>(offers =>
            offers.Single() == new DeploymentInteractiveOffer(legacy.Fence, deadline)));
    }

    [Fact]
    public async Task SameWorkAndFenceFromAnotherTenantCannotAcquireOrAbandonTheFirstTenantsSlot()
    {
        (TenantWorkQuotaActor first, TenantWorkQuotaActor second, _) = CreateOwners();
        InteractiveWorkReserve request = new("request", "fence", DateTimeOffset.MaxValue);
        WorkReservation grant = (await first.ReserveInteractiveAsync([request]))[0].ShouldNotBeNull();
        (await second.ReserveInteractiveAsync([request]))[0].ShouldBeNull();
        (await second.AbandonInteractiveAsync(request.WorkId, request.Fence)).ShouldBeFalse();
        (await first.GetOutstandingAsync()).ShouldBe([grant]);
        (await second.GetOutstandingAsync()).ShouldBeEmpty();
        (await first.AbandonInteractiveAsync(request.WorkId, request.Fence)).ShouldBeTrue();
    }

    [Fact]
    public async Task AmbiguousTransportCleanupCanOvertakeTheReserveAndStillSettleItsLateCommit()
    {
        FakeTimeProvider clock = new();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor actor = new(host, proxies, Options.Create(Limits()), clock);
        SubstituteActorState<WorkReservation>(actor);
        deployment.AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>()).Returns(call =>
            call.Arg<DeploymentInteractiveOffer[]>().ToDictionary(offer => offer.Fence, _ => true, StringComparer.Ordinal));
        ConfirmInteractiveReleases(deployment);

        ITenantWorkQuotaActor transport = Substitute.For<ITenantWorkQuotaActor>();
        InteractiveWorkReserve request = new("request", "owned", clock.GetUtcNow().AddMilliseconds(850));
        transport.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>()).Returns(Task.FromException<WorkReservation?[]>(new HttpRequestException()));
        TaskCompletionSource settled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.AbandonInteractiveAsync(request.WorkId, request.Fence).Returns(async _ =>
        {
            bool removed = await actor.AbandonInteractiveAsync(request.WorkId, request.Fence);
            if (removed)
            {
                settled.TrySetResult();
            }

            return removed;
        });
        InteractiveWorkBatcher batcher = new(clock);
        CancellationToken token = TestContext.Current.CancellationToken;
        await Should.ThrowAsync<HttpRequestException>(() => batcher.ReserveAsync("partition", transport, request, token));
        await transport.Received(1).AbandonInteractiveAsync(request.WorkId, request.Fence);
        (await actor.ReserveInteractiveAsync([request]))[0].ShouldNotBeNull().Running.ShouldBeTrue();

        clock.Advance(TimeSpan.FromMilliseconds(850));
        await settled.Task.WaitAsync(token);
        (await actor.GetOutstandingAsync()).ShouldBeEmpty();
        (await actor.ReserveInteractiveAsync([request]))[0].ShouldBeNull();
        await deployment.Received(1).AcquireInteractiveBatchAsync("partition",
            Arg.Is<DeploymentInteractiveOffer[]>(offers => offers.Length == 1 && offers[0].Fence == request.Fence));
        await deployment.Received(1).ReleaseInteractiveBatchAsync("partition", Arg.Is<DeploymentInteractiveOffer[]>(offers => offers.Single().Fence == request.Fence));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task LostTenantSaveBeforeOrAfterCommitCanAbandonOnlyTheOriginallyOfferedInteractiveFence(int failAt, bool committed)
    {
        FakeTimeProvider clock = new();
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor actor = new(host, proxies, Options.Create(Limits()), clock);
        WorkReservation other = new("other", "other-fence", WorkKind.Recovery, "wf", clock.GetUtcNow());
        Dictionary<string, WorkReservation> saved = new(StringComparer.Ordinal) { [other.WorkId] = other };
        IActorStateManager state = SubstituteActorState(actor, saved);
        Dictionary<string, WorkReservation> staged = saved;
        state.SetStateAsync("units", Arg.Any<Dictionary<string, WorkReservation>>(), Arg.Any<CancellationToken>())
            .Returns(call => { staged = call.Arg<Dictionary<string, WorkReservation>>(); return Task.CompletedTask; });
        int commits = 0;
        state.SaveStateAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            commits++;
            if (commits != failAt || committed)
            {
                saved = new(staged, StringComparer.Ordinal);
            }

            return commits == failAt ? Task.FromException(new TimeoutException()) : Task.CompletedTask;
        });
        deployment.AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>()).Returns(call =>
            call.Arg<DeploymentInteractiveOffer[]>().ToDictionary(offer => offer.Fence, _ => true, StringComparer.Ordinal));
        ConfirmInteractiveReleases(deployment);
        InteractiveWorkReserve first = new("one", "f1", clock.GetUtcNow().AddSeconds(1));
        InteractiveWorkReserve second = new("two", "f2", first.Deadline);
        await Should.ThrowAsync<TimeoutException>(() => actor.ReserveInteractiveAsync([first, second]));
        await deployment.Received(failAt == 1 ? 0 : 1).AcquireInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>());

        TenantWorkQuotaActor recovered = new(host, proxies, Options.Create(Limits()), clock);
        SubstituteActorState(recovered, saved);
        (await recovered.AbandonInteractiveAsync(first.WorkId, second.Fence)).ShouldBeFalse();
        (await recovered.AbandonInteractiveAsync(other.WorkId, other.Fence)).ShouldBeFalse();
        bool intentExists = failAt == 2 || committed;
        (await recovered.AbandonInteractiveAsync(first.WorkId, first.Fence)).ShouldBe(intentExists);
        (await recovered.AbandonInteractiveAsync(second.WorkId, second.Fence)).ShouldBe(intentExists);
        (await recovered.GetOutstandingAsync()).ShouldBe([other]);
        await deployment.DidNotReceive().ReleaseInteractiveBatchAsync("partition", Arg.Is<DeploymentInteractiveOffer[]>(offers => offers.Any(offer => offer.Fence == other.Fence)));
    }

    [Fact]
    public void ReferenceTraceSeparatesSaturatedWaitFromContinuousEligibilityAndIncludesTenantAcknowledgement()
    {
        FakeTimeProvider clock = new();
        WorkAdmissionReferenceTrace trace = new(clock);
        WorkAdmissionOptions limits = Limits();
        Dictionary<string, DeploymentReservation> entries = new(StringComparer.Ordinal);
        trace.Begin(entries);
        trace.Classify("waiting", WorkKind.Batch);
        entries.Add("waiting", new("one", Interactive: false));
        trace.Observe(entries, limits);
        clock.Advance(TimeSpan.FromSeconds(2));
        trace.Classify("running", WorkKind.Repair);
        entries.Add("running", new("one", Interactive: false, Running: true));
        trace.Observe(entries, limits);
        trace.Started("running");
        clock.Advance(TimeSpan.FromSeconds(12));
        _ = entries.Remove("running");
        trace.Observe(entries, limits);
        clock.Advance(TimeSpan.FromSeconds(1));
        entries["waiting"] = entries["waiting"] with { Running = true };
        trace.Observe(entries, limits);
        clock.Advance(TimeSpan.FromMilliseconds(500));
        trace.Started("waiting");

        WorkAdmissionReferenceMeasurement batch = trace.Finish().Single(static row => row.Kind == WorkKind.Batch);
        batch.Accepted.ShouldBe(1);
        batch.Granted.ShouldBe(1);
        batch.Started.ShouldBe(1);
        batch.EligibilityIntervals.ShouldBe(2);
        batch.MaxEligiblePendingMs.ShouldBe(2_000);
        batch.MaxEligibleToTenantStartMs.ShouldBe(1_500);
        batch.MaxQueueToTenantStartMs.ShouldBe(15_500);
    }

    [Fact]
    public void ReferenceTraceIncludesEligibleWorkAndUnconfirmedGrantsAtTheCutoff()
    {
        FakeTimeProvider clock = new();
        WorkAdmissionReferenceTrace trace = new(clock);
        WorkAdmissionOptions limits = Limits();
        Dictionary<string, DeploymentReservation> entries = new(StringComparer.Ordinal);
        trace.Begin(entries);
        trace.Classify("queued", WorkKind.Batch);
        trace.Classify("granted", WorkKind.Ingestion);
        entries.Add("queued", new("one", Interactive: false));
        entries.Add("granted", new("one", Interactive: false, PriorityIngestion: true, Running: true));
        trace.Observe(entries, limits);
        clock.Advance(TimeSpan.FromSeconds(6));

        WorkAdmissionReferenceMeasurement[] evidence = trace.Finish();
        WorkAdmissionReferenceMeasurement batch = evidence.Single(static row => row.Kind == WorkKind.Batch);
        batch.PendingAtEnd.ShouldBe(1);
        batch.MaxEligiblePendingMs.ShouldBe(6_000);
        WorkAdmissionReferenceMeasurement ingest = evidence.Single(static row => row.Kind == WorkKind.Ingestion);
        ingest.Started.ShouldBe(0);
        ingest.GrantedNotStartedAtEnd.ShouldBe(1);
        ingest.MaxEligibleToTenantStartMs.ShouldBe(6_000);
    }

    [Fact]
    public async Task WriteThroughActorCacheInvalidatesOnFailedSaveAndResetsOnDeactivation()
    {
        FakeTimeProvider clock = new();
        IOptions<WorkAdmissionOptions> limits = Options.Create(Limits());
        ActorHost globalHost = ActorHost.CreateForTest<DeploymentWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("deployment") });
        DeploymentWorkQuotaActor deployment = new(globalHost, limits, clock);
        IActorStateManager deploymentState = SubstituteActorState<DeploymentReservation>(deployment);

        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        ActorHost tenantHost = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition-one") });
        TenantWorkQuotaActor tenant = new(tenantHost, proxies, limits, clock);
        Dictionary<string, WorkReservation> savedTenant = new(StringComparer.Ordinal);
        Dictionary<string, WorkReservation> stagedTenant = savedTenant;
        IActorStateManager tenantState = SubstituteActorState(tenant, savedTenant);
        tenantState.GetOrAddStateAsync("units", Arg.Any<Dictionary<string, WorkReservation>>(), Arg.Any<CancellationToken>())
            .Returns(_ => savedTenant);
        tenantState.SetStateAsync("units", Arg.Any<Dictionary<string, WorkReservation>>(), Arg.Any<CancellationToken>())
            .Returns(call => { stagedTenant = call.Arg<Dictionary<string, WorkReservation>>(); return Task.CompletedTask; });
        bool failNextSave = false;
        tenantState.SaveStateAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            if (failNextSave)
            {
                failNextSave = false;
                return Task.FromException(new TimeoutException());
            }

            savedTenant = new(stagedTenant, StringComparer.Ordinal);
            return Task.CompletedTask;
        });

        WorkReservation accepted = (await tenant.ReserveAsync("unit-1", WorkKind.Ingestion, "wf-1")).ShouldNotBeNull();
        (await tenant.FindAsync("unit-1")).ShouldBe(accepted);
        (await tenant.GetOutstandingAsync()).ShouldBe([accepted]);
        await tenantState.Received(1).GetOrAddStateAsync("units", Arg.Any<Dictionary<string, WorkReservation>>(), Arg.Any<CancellationToken>());

        // Simulate a failed tenant state commit during StartOwnedAsync: uncommitted Running=true must be discarded from cache.
        failNextSave = true;
        await Should.ThrowAsync<TimeoutException>(() => tenant.StartOwnedAsync(accepted.WorkId, accepted.Fence));
        WorkReservation reloaded = (await tenant.FindAsync("unit-1")).ShouldNotBeNull();
        reloaded.Running.ShouldBeFalse();
        await tenantState.Received(2).GetOrAddStateAsync("units", Arg.Any<Dictionary<string, WorkReservation>>(), Arg.Any<CancellationToken>());

        // Deactivation resets both actors' write-through caches so reactivation reloads durable state.
        MethodInfo onDeactivate = typeof(Actor).GetMethod("OnDeactivateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)onDeactivate.Invoke(tenant, null)!;
        await (Task)onDeactivate.Invoke(deployment, null)!;
        (await tenant.FindAsync("unit-1")).ShouldBe(accepted);
        (await deployment.GetPartitionsAsync()).ShouldBe(["partition-one"]);
        await tenantState.Received(3).GetOrAddStateAsync("units", Arg.Any<Dictionary<string, WorkReservation>>(), Arg.Any<CancellationToken>());
        await deploymentState.Received(2).GetOrAddStateAsync("capacity", Arg.Any<Dictionary<string, DeploymentReservation>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RepeatedTryStartOnAlreadyReadyBlockedFenceSkipsRedundantDeploymentStateCommit()
    {
        FakeTimeProvider clock = new();
        IOptions<WorkAdmissionOptions> limits = Options.Create(Limits());
        ActorHost globalHost = ActorHost.CreateForTest<DeploymentWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("deployment") });
        DeploymentWorkQuotaActor deployment = new(globalHost, limits, clock);
        IActorStateManager state = SubstituteActorState<DeploymentReservation>(deployment);

        (await deployment.ReserveAsync("p1", "f-running-1", interactive: false, priorityIngestion: false)).ShouldBeTrue();
        (await deployment.TryStartAsync("p1", "f-running-1")).ShouldBeTrue();
        (await deployment.ReserveAsync("p2", "f-running-2", interactive: false, priorityIngestion: false)).ShouldBeTrue();
        (await deployment.TryStartAsync("p2", "f-running-2")).ShouldBeTrue();
        (await deployment.ReserveAsync("p1", "f-blocked", interactive: false, priorityIngestion: false)).ShouldBeTrue();
        state.ClearReceivedCalls();

        // First TryStartAsync marks Ready=true and persists once.
        (await deployment.TryStartAsync("p1", "f-blocked")).ShouldBeFalse();
        await state.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());

        // Subsequent polls while still blocked do not rewrite identical state.
        (await deployment.TryStartAsync("p1", "f-blocked")).ShouldBeFalse();
        (await deployment.TryStartAsync("p1", "f-blocked")).ShouldBeFalse();
        await state.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());

        // Releasing a running background slot promotes the already-Ready fence.
        (await deployment.ReleaseAsync("p1", "f-running-1")).ShouldBeTrue();
        (await deployment.TryStartAsync("p1", "f-blocked")).ShouldBeTrue();
    }

    [Fact]
    public async Task BatchAdmissionActivityReservesStartsAndRejectsMismatchedOwnershipPerUnit()
    {
        (TenantWorkQuotaActor owner, _, _) = CreateOwners();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(
            Arg.Is<ActorId>(id => id.GetId() == WorkAdmission.Partition("tenant")),
            nameof(TenantWorkQuotaActor),
            Arg.Any<ActorProxyOptions?>()).Returns(owner);
        StartAdmittedWorkBatchActivity activity = new(new WorkAdmission(proxies));
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns("repair-wf");

        WorkReservation?[] firstPass = await activity.RunAsync(context,
        [
            new("tenant", "repair-wf:repair:0:u1", WorkKind.Repair),
            new("tenant", "repair-wf:repair:0:u2", WorkKind.Repair),
            new("tenant", "repair-wf:repair:0:u3", WorkKind.Repair),
        ]);
        firstPass.Length.ShouldBe(3);
        WorkReservation started = firstPass[0].ShouldNotBeNull();
        started.Running.ShouldBeTrue();
        WorkReservation queued = firstPass[1].ShouldNotBeNull();
        queued.Running.ShouldBeFalse();
        firstPass[2].ShouldBeNull();

        await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context,
        [
            new("tenant", "repair-wf:repair:0:u1", WorkKind.Repair, started with { WorkflowId = "other-wf" }),
        ]));
    }

    [Fact]
    public async Task ReconcilerSkipsPayloadReadsWhileRunningAndVerifiesOwnershipBeforeReleasingTerminalWorkflows()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
        string partition = WorkAdmission.Partition("tenant-a");
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Is<ActorId>(id => id.GetId() == DeploymentWorkQuotaActor.Owner), nameof(DeploymentWorkQuotaActor), Arg.Any<ActorProxyOptions?>())
            .Returns(deployment);
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Is<ActorId>(id => id.GetId() == partition), nameof(TenantWorkQuotaActor), Arg.Any<ActorProxyOptions?>())
            .Returns(owner);

        DateTimeOffset queuedAt = clock.GetUtcNow().AddSeconds(-30);
        WorkReservation runningWork = new("wf-running", "f-running", WorkKind.Ingestion, "wf-running", queuedAt, Running: true);
        WorkReservation completedOwned = new("wf-owned", "f-owned", WorkKind.Ingestion, "wf-owned", queuedAt, Running: true);
        WorkReservation completedForeign = new("wf-foreign", "f-foreign", WorkKind.Ingestion, "wf-foreign", queuedAt, Running: true);
        deployment.GetReconcilablePartitionsAsync().Returns([partition]);
        owner.GetOutstandingAsync().Returns([runningWork, completedOwned, completedForeign]);
        owner.ReleaseDurableBatchAsync(Arg.Any<InteractiveWorkRelease[]>()).Returns([true]);

        IDaprWorkflowClient workflows = Substitute.For<IDaprWorkflowClient>();
        workflows.GetWorkflowStateAsync("wf-running", false, Arg.Any<CancellationToken>())
            .Returns(CreateIngestionWorkflowState("wf-running", "tenant-a", WorkflowRuntimeStatus.Running, includePayload: false));
        workflows.GetWorkflowStateAsync("wf-owned", false, Arg.Any<CancellationToken>())
            .Returns(CreateIngestionWorkflowState("wf-owned", "tenant-a", WorkflowRuntimeStatus.Completed, includePayload: false));
        workflows.GetWorkflowStateAsync("wf-owned", true, Arg.Any<CancellationToken>())
            .Returns(CreateIngestionWorkflowState("wf-owned", "tenant-a", WorkflowRuntimeStatus.Completed, includePayload: true));
        workflows.GetWorkflowStateAsync("wf-foreign", false, Arg.Any<CancellationToken>())
            .Returns(CreateIngestionWorkflowState("wf-foreign", "tenant-b", WorkflowRuntimeStatus.Completed, includePayload: false));
        workflows.GetWorkflowStateAsync("wf-foreign", true, Arg.Any<CancellationToken>())
            .Returns(CreateIngestionWorkflowState("wf-foreign", "tenant-b", WorkflowRuntimeStatus.Completed, includePayload: true));

        using WorkAdmissionReconciler reconciler = new(new WorkAdmission(proxies, clock), workflows, clock, NullLogger<WorkAdmissionReconciler>.Instance);
        CancellationToken token = TestContext.Current.CancellationToken;
        await reconciler.ReconcilePartitionAsync(partition, token);

        await workflows.DidNotReceive().GetWorkflowStateAsync("wf-running", true, Arg.Any<CancellationToken>());
        await owner.Received(1).ReleaseDurableBatchAsync(
            Arg.Is<InteractiveWorkRelease[]>(items => items.Length == 1 && items[0] == new InteractiveWorkRelease("wf-owned", "f-owned")));
        await owner.DidNotReceive().ReleaseAsync("wf-running", Arg.Any<string>());
        await owner.DidNotReceive().ReleaseAsync("wf-foreign", Arg.Any<string>());
    }

    [Fact]
    public async Task ReconcilablePartitionsSkipFreshInteractiveTrafficAndIncludeDurableOrStaleInteractiveWork()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
        ActorHost host = ActorHost.CreateForTest<DeploymentWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("deployment") });
        DeploymentWorkQuotaActor deployment = new(host, Options.Create(Limits()), clock);
        _ = SubstituteActorState<DeploymentReservation>(deployment);

        _ = await deployment.AcquireInteractiveBatchAsync("fresh-interactive", [new("f-live", clock.GetUtcNow().AddSeconds(1))]);
        (await deployment.ReserveAsync("durable-partition", "f-durable", interactive: false, priorityIngestion: true)).ShouldBeTrue();
        (await deployment.GetReconcilablePartitionsAsync()).ShouldBe(["durable-partition"]);

        clock.Advance(TimeSpan.FromSeconds(5));
        (await deployment.GetReconcilablePartitionsAsync()).ShouldBe(["fresh-interactive", "durable-partition"], ignoreOrder: true);
    }

    [Fact]
    public async Task CompleteAdmittedWorkBatchActivityChunksLargeReleasesAndSkipsEmptyTurns()
    {
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(
                Arg.Is<ActorId>(id => id.GetId() == WorkAdmission.Partition("tenant-batch")),
                nameof(TenantWorkQuotaActor),
                Arg.Any<ActorProxyOptions?>())
            .Returns(owner);
        owner.ReleaseDurableBatchAsync(Arg.Any<InteractiveWorkRelease[]>())
            .Returns(call => Array.ConvertAll(call.Arg<InteractiveWorkRelease[]>(), item => item.Fence != "f-rejected"));

        CompleteAdmittedWorkBatchActivity activity = new(new WorkAdmission(proxies));
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        (await activity.RunAsync(context, new("tenant-batch", []))).ShouldBeEmpty();
        await owner.DidNotReceive().ReleaseDurableBatchAsync(Arg.Any<InteractiveWorkRelease[]>());

        InteractiveWorkRelease[] releases = [.. Enumerable.Range(0, 35).Select(i =>
            new InteractiveWorkRelease($"w-{i}", i == 33 ? "f-rejected" : $"f-{i}"))];
        bool[] outcomes = await activity.RunAsync(context, new("tenant-batch", releases));
        outcomes.Length.ShouldBe(35);
        outcomes[33].ShouldBeFalse();
        outcomes.Count(static ok => ok).ShouldBe(34);
        await owner.Received(2).ReleaseDurableBatchAsync(Arg.Any<InteractiveWorkRelease[]>());
    }

    [Fact]
    public void CompactReservationRecordsRoundTripThroughJsonWithDefaultAndPopulatedFields()
    {
        DateTimeOffset now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        WorkReservation minimalWork = new("w1", "f1", WorkKind.Interactive, null, now);
        string minimalWorkJson = System.Text.Json.JsonSerializer.Serialize(minimalWork);
        minimalWorkJson.ShouldNotContain("\"wf\"");
        minimalWorkJson.ShouldNotContain("\"rn\"");
        System.Text.Json.JsonSerializer.Deserialize<WorkReservation>(minimalWorkJson).ShouldBe(minimalWork);

        WorkReservation populatedWork = new("w2", "f2", WorkKind.Repair, "wf-2", now, Running: true, Releasing: true, StartedAt: now.AddSeconds(1), InteractiveDeadline: now.AddSeconds(2));
        System.Text.Json.JsonSerializer.Deserialize<WorkReservation>(System.Text.Json.JsonSerializer.Serialize(populatedWork)).ShouldBe(populatedWork);

        DeploymentReservation minimalDeploy = new("p1", Interactive: false);
        string minimalDeployJson = System.Text.Json.JsonSerializer.Serialize(minimalDeploy);
        minimalDeployJson.ShouldNotContain("\"i\"");
        minimalDeployJson.ShouldNotContain("\"rn\"");
        System.Text.Json.JsonSerializer.Deserialize<DeploymentReservation>(minimalDeployJson).ShouldBe(minimalDeploy);

        DeploymentReservation populatedDeploy = new("p2", Interactive: true, PriorityIngestion: true, Ready: true, Running: true, EnqueuedAt: now);
        System.Text.Json.JsonSerializer.Deserialize<DeploymentReservation>(System.Text.Json.JsonSerializer.Serialize(populatedDeploy)).ShouldBe(populatedDeploy);
    }

    private static WorkflowState CreateIngestionWorkflowState(string instanceId, string tenantId, WorkflowRuntimeStatus status, bool includePayload)
    {
        JsonDaprSerializer serializer = new(MemoriesJsonContext.Options);
        Type metadataType = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", throwOnError: true)!;
        DateTime created = new(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        object metadata = Activator.CreateInstance(metadataType, instanceId, nameof(IngestionWorkflow), status, created, created, serializer)!;
        if (includePayload)
        {
            IngestionInput input = new()
            {
                TenantId = tenantId,
                CaseId = "case-1",
                SourceUri = "file:///doc.txt",
                ContentType = "text/plain",
                SourceType = SourceType.File,
                IngestedBy = "operator",
            };
            metadataType.GetProperty("SerializedInput")!.SetValue(metadata, serializer.Serialize(input));
        }

        return (WorkflowState)Activator.CreateInstance(
            typeof(WorkflowState),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            args: [metadata],
            culture: null)!;
    }

    private static void ConfirmInteractiveReleases(IDeploymentWorkQuotaActor deployment)
        => deployment.ReleaseInteractiveBatchAsync("partition", Arg.Any<DeploymentInteractiveOffer[]>()).Returns(call =>
            call.Arg<DeploymentInteractiveOffer[]>().ToDictionary(offer => offer.Fence, _ => true, StringComparer.Ordinal));

    private static WorkAdmissionOptions Limits() => new()
    {
        TenantPending = 1,
        DeploymentPending = 2,
        TenantRunning = 3,
        DeploymentRunning = 4,
        TenantInteractiveHeadroom = 1,
        DeploymentInteractiveHeadroom = 1,
        TenantIngestionHeadroom = 1,
        DeploymentIngestionHeadroom = 1,
    };

    private static (TenantWorkQuotaActor First, TenantWorkQuotaActor Second, DeploymentWorkQuotaActor Global) CreateOwners()
    {
        IOptions<WorkAdmissionOptions> limits = Options.Create(Limits());
        ActorHost globalHost = ActorHost.CreateForTest<DeploymentWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("deployment") });
        DeploymentWorkQuotaActor global = new(globalHost, limits, new FakeTimeProvider());
        SubstituteActorState<DeploymentReservation>(global);
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(global);
        TenantWorkQuotaActor Create(string partition)
        {
            ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId(partition) });
            TenantWorkQuotaActor tenant = new(host, proxies, limits, new FakeTimeProvider());
            SubstituteActorState<WorkReservation>(tenant);
            return tenant;
        }

        return (Create("partition-one"), Create("partition-two"), global);
    }

    private static IActorStateManager SubstituteActorState<T>(Actor actor, Dictionary<string, T>? seed = null)
    {
        IActorStateManager state = Substitute.For<IActorStateManager>();
        Dictionary<string, T> persisted = seed ?? new(StringComparer.Ordinal);
        Dictionary<string, long> turns = new(StringComparer.Ordinal);
        Dictionary<string, DateTimeOffset> released = new(StringComparer.Ordinal);
        state.GetOrAddStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, DateTimeOffset>>(), Arg.Any<CancellationToken>())
            .Returns(_ => released);
        state.SetStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, DateTimeOffset>>(), Arg.Any<CancellationToken>())
            .Returns(info => { released = info.Arg<Dictionary<string, DateTimeOffset>>(); return Task.CompletedTask; });
        long turn = 0;
        state.GetOrAddStateAsync(Arg.Any<string>(), Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(_ => turn);
        state.SetStateAsync(Arg.Any<string>(), Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(info => { turn = info.Arg<long>(); return Task.CompletedTask; });
        state.GetOrAddStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, T>>(), Arg.Any<CancellationToken>())
            .Returns(_ => persisted);
        state.SetStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, T>>(), Arg.Any<CancellationToken>())
            .Returns(info => { persisted = info.Arg<Dictionary<string, T>>(); return Task.CompletedTask; });
        state.GetOrAddStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, long>>(), Arg.Any<CancellationToken>())
            .Returns(_ => turns);
        state.SetStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, long>>(), Arg.Any<CancellationToken>())
            .Returns(info => { turns = info.Arg<Dictionary<string, long>>(); return Task.CompletedTask; });
        typeof(Actor).GetProperty(nameof(Actor.StateManager))!.SetValue(actor, state);
        return state;
    }
}
