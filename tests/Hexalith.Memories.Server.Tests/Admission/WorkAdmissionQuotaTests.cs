// <copyright file="WorkAdmissionQuotaTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Admission;

using System.Reflection;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;
using Dapr.Client;
using Dapr.Common.Serialization;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

public sealed class WorkAdmissionQuotaTests
{
    [Fact]
    public async Task SchedulingSubstituteKeepsActorPartitionsSeparate()
    {
        var proxies = Substitute.For<IActorProxyFactory>();
        WorkAdmissionActorSubstitute.Install(proxies);
        var admission = new WorkAdmission(proxies);
        var first = admission.Tenant(WorkAdmission.Partition("first"));
        var second = admission.Tenant(WorkAdmission.Partition("second"));
        (await first.TryClaimIngestionScheduleAsync("same", "one")).ShouldBeTrue();
        (await second.TryClaimIngestionScheduleAsync("same", "two")).ShouldBeTrue();
        await first.ReleaseIngestionScheduleAsync("same", "one");
        (await second.TryClaimIngestionScheduleAsync("same", "other")).ShouldBeFalse();
    }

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

    /// <summary>A stopped producer leaves only the durable input capable of recovering its pending execution.</summary>
    [Fact]
    public async Task OnlyTheAcceptedExecutionCanRecoverAnInterruptedHandoff()
    {
        var (owner, control, _) = CreateOwners();
        var first = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        var other = (await control.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(new ActorId(WorkAdmission.Partition("first")), nameof(TenantWorkQuotaActor),
            Arg.Any<ActorProxyOptions?>()).Returns(owner);
        var context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns("unit");
        var activity = new StartAdmittedWorkActivity(new WorkAdmission(proxies));
        var input = new WorkAdmissionInput("first", "unit", WorkKind.Ingestion) { AdmissionFence = first.Fence };

        (await activity.RunAsync(context, input with { AdmissionFence = null })).ShouldBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input with { AdmissionFence = other.Fence }));
        (await owner.FindAsync("unit")).ShouldBe(first);
        var started = (await activity.RunAsync(context, input)).ShouldNotBeNull();
        started.Fence.ShouldBe(first.Fence);
        started.Running.ShouldBeTrue();
        started.PendingClaim.ShouldBeNull();
        (await activity.RunAsync(context, input)).ShouldBe(started);
        (await owner.ReleaseUndispatchedAsync("unit", first.PendingClaim!)).ShouldBeFalse();
        (await owner.ReleaseAsync("unit", first.Fence)).ShouldBeTrue();

        var replacement = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input));
        (await owner.FindAsync("unit")).ShouldBe(replacement);
        (await control.FindAsync("unit")).ShouldBe(other);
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeploymentFaultsPreserveTheFenceWithoutGrantingUndeliveredClaims(bool competing)
    {
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        TenantWorkQuotaActor Activate() => new(
            ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") }),
            proxies, Options.Create(Limits()), new FakeTimeProvider());
        TenantWorkQuotaActor actor = Activate();
        IActorStateManager state = SubstituteActorState<WorkReservation>(actor);
        bool fail = false;
        deployment.ReserveAsync("partition", Arg.Any<string>(), false, true)
            .Returns(_ => fail ? Task.FromException<bool>(new TimeoutException()) : Task.FromResult(true));
        deployment.ReleaseAsync("partition", Arg.Any<string>()).Returns(true);
        Task<WorkReservation?> ReserveAsync() => actor.ReserveAsync("unit", WorkKind.Ingestion, "unit");
        WorkReservation? other = competing ? (await ReserveAsync()).ShouldNotBeNull() : null;
        fail = true;
        string? fence = other?.Fence;
        for (int attempt = 0; attempt < 64; attempt++)
        {
            await Should.ThrowAsync<TimeoutException>(ReserveAsync);
            WorkReservation saved = (await actor.GetOutstandingAsync()).ShouldHaveSingleItem();
            fence ??= saved.Fence;
            saved.Fence.ShouldBe(fence);
            saved.PendingClaim.ShouldBe(other?.PendingClaim);
            saved.AdditionalClaims.ShouldBeNull();
            saved.DeploymentPending.ShouldBe(!competing);
        }

        actor = Activate();
        typeof(Actor).GetProperty(nameof(Actor.StateManager))!.SetValue(actor, state);
        fail = false;
        WorkReservation granted = (await ReserveAsync()).ShouldNotBeNull();
        granted.Fence.ShouldBe(fence);
        (await actor.ReleaseUndispatchedAsync("unit", granted.PendingClaim.ShouldNotBeNull())).ShouldBe(!competing);
        if (other is not null)
        {
            (await actor.ReleaseUndispatchedAsync("unit", other.PendingClaim.ShouldNotBeNull())).ShouldBeTrue();
        }

        (await actor.GetOutstandingAsync()).ShouldBeEmpty();
        await deployment.Received(1).ReleaseAsync("partition", granted.Fence);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, true, true)]
    public async Task IdleDeploymentIntentReleasesCapacityOnlyWhileNeverIssued(bool grantDuringInspection, bool priorExecution, bool equalTime = false)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, equalTime ? 10 : 11, 0, 0, TimeSpan.Zero));
        var limits = Options.Create(new WorkAdmissionOptions { DeploymentPending = 1, TenantPending = 1 });
        DeploymentWorkQuotaActor deployment = new(
            ActorHost.CreateForTest<DeploymentWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("deployment") }), limits, clock);
        SubstituteActorState<DeploymentReservation>(deployment);
        var proxy = Substitute.For<IDeploymentWorkQuotaActor>();
        bool loseResponse = true;
        proxy.ReserveAsync(Arg.Any<string>(), Arg.Any<string>(), false, true).Returns(async call =>
        {
            bool granted = await deployment.ReserveAsync(call.ArgAt<string>(0), call.ArgAt<string>(1), false, true);
            if (loseResponse) { throw new TimeoutException(); }
            return granted;
        });
        proxy.ReleaseAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => deployment.ReleaseAsync(call.ArgAt<string>(0), call.ArgAt<string>(1)));
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(proxy);
        TenantWorkQuotaActor Create(string partition)
        {
            var owner = new TenantWorkQuotaActor(
                ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId(partition) }), proxies, limits, clock);
            SubstituteActorState<WorkReservation>(owner);
            return owner;
        }

        var first = Create("first");
        var second = Create("second");
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(first);
        await Should.ThrowAsync<TimeoutException>(() => first.ReserveAsync("idle", WorkKind.Ingestion, "idle"));
        loseResponse = false;
        string fence = (await first.GetOutstandingAsync()).Single().Fence;
        (await second.ReserveAsync("healthy", WorkKind.Ingestion, "healthy")).ShouldBeNull();
        var workflows = Substitute.For<IDaprWorkflowClient>();
        workflows.GetWorkflowStateAsync("idle", false, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (grantDuringInspection)
            {
                (await first.ReserveAsync("idle", WorkKind.Ingestion, "idle")).ShouldNotBeNull().Fence.ShouldBe(fence);
            }
            return priorExecution ? CreateIngestionWorkflowState("idle", "first", WorkflowRuntimeStatus.Completed, false) : null!;
        });
        workflows.GetWorkflowStateAsync("idle", true, Arg.Any<CancellationToken>())
            .Returns(CreateIngestionWorkflowState("idle", "first", WorkflowRuntimeStatus.Completed, true));
        clock.Advance(TimeSpan.FromMinutes(1));
        using var reconciler = new WorkAdmissionReconciler(new WorkAdmission(proxies, clock), workflows, clock, NullLogger<WorkAdmissionReconciler>.Instance,
            new TenantRegistryService(Substitute.For<DaprClient>(), NullLogger<TenantRegistryService>.Instance), new GrantedWorker());
        (await deployment.GetReconcilablePartitionsAsync()).Single().ShouldBe("first");
        await reconciler.ReconcilePartitionAsync("first", TestContext.Current.CancellationToken);
        var healthy = await second.ReserveAsync("healthy", WorkKind.Ingestion, "healthy");
        if (grantDuringInspection)
        {
            healthy.ShouldBeNull();
            (await first.GetOutstandingAsync()).Single().PendingClaim.ShouldNotBeNull();
            (await first.ConfirmIngestionDispatchAsync("idle", fence)).ShouldBeTrue();
            (await first.ReleaseUnissuedAsync("idle", fence)).ShouldBeFalse();
        }
        else
        {
            healthy.ShouldNotBeNull();
            (await first.GetOutstandingAsync()).ShouldBeEmpty();
            await proxy.Received(1).ReleaseAsync("first", fence);
        }
    }

    [Theory]
    [InlineData("running")]
    [InlineData("replaced")]
    [InlineData("issued")]
    [InlineData("ambiguous")]
    public async Task StaleUnissuedSnapshotCannotReleaseAChangedReservation(string change)
    {
        var deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        TenantWorkQuotaActor actor = new(
            ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") }),
            proxies, Options.Create(Limits()), new FakeTimeProvider());
        var observed = new WorkReservation("unit", "original", WorkKind.Ingestion, "unit", DateTimeOffset.UnixEpoch) { DeploymentPending = true };
        var current = change switch
        {
            "running" => observed with { Running = true },
            "replaced" => observed with { Fence = "replacement" },
            "issued" => observed with { DeploymentPending = false, ExclusivePending = true, PendingClaim = "producer" },
            _ => observed with { DeploymentPending = false },
        };
        SubstituteActorState<WorkReservation>(actor, new(StringComparer.Ordinal) { [current.WorkId] = current });
        (await actor.ReleaseUnissuedAsync(observed.WorkId, observed.Fence)).ShouldBeFalse();
        (await actor.GetOutstandingAsync()).Single().ShouldBe(current);
        await deployment.DidNotReceiveWithAnyArgs().ReleaseAsync(default!, default!);
    }

    [Fact]
    public async Task DifferentTokenlessIdsReconcileOnlyNeverIssuedDeploymentIntents()
    {
        var deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        TenantWorkQuotaActor actor = new(
            ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") }),
            proxies, Options.Create(Limits()), new FakeTimeProvider());
        SubstituteActorState<WorkReservation>(actor);
        HashSet<string> deployed = new(StringComparer.Ordinal);
        bool fail = true;
        deployment.ReserveAsync("partition", Arg.Any<string>(), false, true).Returns(call =>
        {
            deployed.Add(call.ArgAt<string>(1));
            return fail ? Task.FromException<bool>(new TimeoutException()) : Task.FromResult(true);
        });
        deployment.ReleaseAsync("partition", Arg.Any<string>()).Returns(call => deployed.Remove(call.ArgAt<string>(1)));

        for (int attempt = 0; attempt < 8; attempt++)
        {
            string id = $"tokenless-{attempt}";
            await Should.ThrowAsync<TimeoutException>(() => actor.ReserveAsync(id, WorkKind.Ingestion, id));
            (await actor.GetOutstandingAsync()).ShouldHaveSingleItem().Fence.ShouldBe(deployed.Single());
        }

        fail = false;
        WorkReservation healthy = (await actor.ReserveAsync("healthy", WorkKind.Ingestion, "healthy")).ShouldNotBeNull();
        (await actor.ReserveAsync("another", WorkKind.Ingestion, "another")).ShouldBeNull();
        deployed.Single().ShouldBe(healthy.Fence);
        (await actor.ReleaseUndispatchedAsync("healthy", healthy.PendingClaim.ShouldNotBeNull())).ShouldBeTrue();
        deployed.ShouldBeEmpty();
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

    /// <summary>Terminal dispatch proof frees a deployment slot without releasing uncertain or replaced work.</summary>
    [Theory]
    [InlineData(WorkflowRuntimeStatus.Canceled, "confirmed", true)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "ambiguous", true)]
    [InlineData(WorkflowRuntimeStatus.Completed, "confirmed", true)]
    [InlineData(WorkflowRuntimeStatus.Failed, "ambiguous", true)]
    [InlineData(WorkflowRuntimeStatus.Suspended, "confirmed", false)]
    [InlineData(WorkflowRuntimeStatus.Running, "confirmed", false)]
    [InlineData(WorkflowRuntimeStatus.Pending, "ambiguous", false)]
    [InlineData(WorkflowRuntimeStatus.Canceled, "live", false)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "changed", false)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "foreign", false)]
    [InlineData(WorkflowRuntimeStatus.Canceled, "workflow", false)]
    [InlineData(WorkflowRuntimeStatus.Canceled, "replaced", false)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "stale", false)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "issued", false)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "interrupted", true)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "wrong-fence", false)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "child", true, true)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "lost-reply", true, true)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "retry", true, true)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "replaced", false, true)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "foreign", false, true)]
    [InlineData(WorkflowRuntimeStatus.Terminated, "changed", false, true)]
    public async Task TerminalDispatchRequiresStableOwnedExecutionAndCurrentFence(WorkflowRuntimeStatus status, string mode, bool released, bool child = false)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 10, 0, mode == "stale" ? 1 : 0, TimeSpan.Zero));
        var limits = Options.Create(new WorkAdmissionOptions
        {
            DeploymentPending = 1, TenantPending = 1, TenantRunning = 3, TenantInteractiveHeadroom = 1, TenantIngestionHeadroom = 1,
        });
        var deployment = new DeploymentWorkQuotaActor(
            ActorHost.CreateForTest<DeploymentWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("deployment") }), limits, clock);
        SubstituteActorState<DeploymentReservation>(deployment);
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        TenantWorkQuotaActor Create(string tenant)
        {
            var owner = new TenantWorkQuotaActor(
                ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId(WorkAdmission.Partition(tenant)) }),
                proxies, limits, clock);
            SubstituteActorState<WorkReservation>(owner);
            return owner;
        }

        var first = Create("first");
        var second = Create("second");
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(first);
        WorkReservation initial;
        if (child)
        {
            for (int i = 0; i < 2; i++)
            {
                string key = $"running-{i}";
                var blocker = (await first.ReserveAsync(key, WorkKind.Ingestion, key)).ShouldNotBeNull();
                (await first.TryStartAsync(key, blocker.Fence)).ShouldBeTrue();
            }

            var context = Substitute.For<WorkflowActivityContext>();
            context.InstanceId.Returns("unit");
            var activity = new StartAdmittedWorkActivity(new WorkAdmission(proxies, clock));
            if (mode is "lost-reply" or "retry")
            {
                var transport = Substitute.For<ITenantWorkQuotaActor>();
                async Task<WorkReservation?> LoseReplyAsync()
                {
                    await first.ReserveExecutingIngestionAsync("unit");
                    throw new TimeoutException();
                }
                transport.ReserveExecutingIngestionAsync("unit").Returns(_ => LoseReplyAsync());
                proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(transport);
                await Should.ThrowAsync<TimeoutException>(() => activity.RunAsync(context, new("first", "unit", WorkKind.Ingestion)));
                proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(first);
                initial = (await first.FindAsync("unit")).ShouldNotBeNull();
                initial.DeploymentPending.ShouldBeFalse();
                if (mode == "retry")
                {
                    (await activity.RunAsync(context, new("first", "unit", WorkKind.Ingestion))).ShouldBe(initial);
                }
            }
            else
            {
                initial = (await activity.RunAsync(context, new("first", "unit", WorkKind.Ingestion))).ShouldNotBeNull();
            }

            initial.Running.ShouldBeFalse();
            initial.PendingClaim.ShouldBeNull();
        }
        else
        {
            initial = (await first.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        }

        if (mode == "issued")
        {
            var context = Substitute.For<WorkflowActivityContext>();
            context.InstanceId.Returns("unit");
            var activity = new StartAdmittedWorkActivity(new WorkAdmission(proxies, clock));
            (await activity.RunAsync(context, new("first", "unit", WorkKind.Ingestion))).ShouldBeNull();
            (await first.FindAsync("unit")).ShouldBe(initial);
        }

        if (!child && mode is not ("issued" or "interrupted"))
        {
            // Confirmed dispatch and a lost Dapr acknowledgement retire the producer claim identically.
            (await first.ConfirmIngestionDispatchAsync(initial.WorkId, initial.Fence)).ShouldBeTrue();
        }

        (await second.ReserveAsync("next", WorkKind.Ingestion, "next")).ShouldBeNull();
        var workflows = Substitute.For<IDaprWorkflowClient>();
        workflows.GetWorkflowStateAsync("unit", false, Arg.Any<CancellationToken>())
            .Returns(CreateIngestionWorkflowState("unit", "first", status, false));
        workflows.GetWorkflowStateAsync("unit", true, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (mode == "replaced")
            {
                (await first.ReleaseAsync("unit", initial.Fence)).ShouldBeTrue();
                (await first.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull().Fence.ShouldNotBe(initial.Fence);
            }

            return CreateIngestionWorkflowState("unit", mode == "foreign" ? "second" : "first",
                mode switch { "live" => WorkflowRuntimeStatus.Running, "changed" => WorkflowRuntimeStatus.Failed, _ => status },
                true, mode == "workflow" ? "OtherWorkflow" : nameof(IngestionWorkflow),
                mode switch { "interrupted" => initial.Fence, "wrong-fence" => "different", _ => null });
        });

        clock.Advance(TimeSpan.FromMinutes(1));
        using var reconciler = new WorkAdmissionReconciler(new WorkAdmission(proxies, clock), workflows, clock, NullLogger<WorkAdmissionReconciler>.Instance,
            new TenantRegistryService(Substitute.For<DaprClient>(), NullLogger<TenantRegistryService>.Instance), new GrantedWorker());
        await reconciler.ReconcilePartitionAsync("first", TestContext.Current.CancellationToken);
        (await first.GetOutstandingAsync()).Length.ShouldBe((child ? 2 : 0) + (released ? 0 : 1));
        ((await second.ReserveAsync("next", WorkKind.Ingestion, "next")) is not null).ShouldBe(released);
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

        using WorkAdmissionReconciler reconciler = new(new WorkAdmission(proxies, clock), workflows, clock, NullLogger<WorkAdmissionReconciler>.Instance,
            new TenantRegistryService(Substitute.For<DaprClient>(), NullLogger<TenantRegistryService>.Instance), new GrantedWorker());
        CancellationToken token = TestContext.Current.CancellationToken;
        await reconciler.ReconcilePartitionAsync("tenant-a", token);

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

    [Fact]
    public async Task InteractiveOffersRespectRunningDurableSlotsAndBatchStartDeduplicatesRepeatedWorkIds()
    {
        FakeTimeProvider clock = new();
        IOptions<WorkAdmissionOptions> limits = Options.Create(Limits());
        ActorHost globalHost = ActorHost.CreateForTest<DeploymentWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("deployment") });
        DeploymentWorkQuotaActor deployment = new(globalHost, limits, clock);
        _ = SubstituteActorState<DeploymentReservation>(deployment);
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
        ActorHost tenantHost = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition-one") });
        TenantWorkQuotaActor tenant = new(tenantHost, proxies, limits, clock);
        IActorStateManager tenantState = SubstituteActorState<WorkReservation>(tenant);

        // Duplicate workId in StartWorkflowBatchAsync must count as a single reservation/running slot.
        WorkReservation?[] batch = await tenant.StartWorkflowBatchAsync(
            "wf-batch",
            ["dup-1", "dup-1", "second-2"],
            [WorkKind.Repair, WorkKind.Repair, WorkKind.Ingestion],
            [null, null, null]);
        batch.Length.ShouldBe(3);
        WorkReservation dupStarted = batch[0].ShouldNotBeNull();
        dupStarted.Running.ShouldBeTrue();
        batch[1].ShouldBe(dupStarted);
        WorkReservation ingestionStarted = batch[2].ShouldNotBeNull();
        ingestionStarted.Running.ShouldBeTrue();

        // Fill the remaining interactive running slot so TenantRunning (3) = 2 durable + 1 interactive.
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(5);
        WorkReservation?[] firstInteractive = await tenant.ReserveInteractiveAsync([new("q-1", "f-q1", deadline)]);
        firstInteractive[0].ShouldNotBeNull().Running.ShouldBeTrue();

        // With 2 durable + 1 interactive already at TenantRunning (3), a 4th interactive offer must not stage/save a doomed intent.
        tenantState.ClearReceivedCalls();
        InteractiveWorkDecisions refused = await tenant.ExchangeInteractiveAsync([], [new("q-overflow", "f-q2", deadline)]);
        refused.Reserved.ShouldBe([null]);
        await tenantState.DidNotReceive().SaveStateAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TokenizedCoordinatorReleasesFreshConflictReservationsWithoutReleasingActiveWorkflowAndSkipsBusyRefusalForScheduledRepeat()
    {
        const string tenantId = "a0123456789abcdefghj";
        (TenantWorkQuotaActor owner, _, _) = CreateOwners();
        using Hexalith.Memories.Server.Tests.EventStoreIntegration.EventStoreWebAppFactory factory = new();
        Hexalith.Memories.Server.EventStoreIntegration.IMemoriesCommandStore commandStore = Substitute.For<Hexalith.Memories.Server.EventStoreIntegration.IMemoriesCommandStore>();
        Hexalith.Memories.Server.Ingestion.IIngestionWorkflowScheduler scheduler = Substitute.For<Hexalith.Memories.Server.Ingestion.IIngestionWorkflowScheduler>();
        factory.MemoriesCommandStore = commandStore;
        factory.IngestionWorkflowSchedulerOverride = scheduler;
        factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";

        Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry activeEntry = new Hexalith.Memories.Server.Tenants.TenantRegistryEntry(
            new TenantInfo(tenantId, tenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);
        factory.DaprClient.GetStateAsync<Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry?>(
                "statestore",
                $"tenant-registry-{tenantId}",
                Arg.Any<Dapr.Client.ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry?>(activeEntry));

        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            Hexalith.Memories.Server.Tests.Authentication.ServerTestBearerToken.Create(tenants: [tenantId]));
        factory.ActorProxyFactory.CreateActorProxy<ITenantWorkQuotaActor>(
                Arg.Is<ActorId>(id => id.GetId() == WorkAdmission.Partition(tenantId)),
                nameof(TenantWorkQuotaActor),
                Arg.Any<ActorProxyOptions?>())
            .Returns(owner);
        scheduler.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(0));

        CancellationToken ct = TestContext.Current.CancellationToken;
        IngestionInput payload = new()
        {
            TenantId = tenantId,
            CaseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            SourceUri = "file:///doc.txt",
            ContentBytes = "hello"u8.ToArray(),
            ContentType = "text/plain",
            SourceType = SourceType.File,
            IngestedBy = "user-1",
            IdempotencyToken = "tok-1",
        };

        // 1. Fresh token rejected with 409 conflict releases the fresh reservation immediately.
        string? observedUnitId = null;
        commandStore.AcceptIdempotentAsync(
                tenantId,
                Arg.Do<Hexalith.Memories.EventStore.Domain.Commands.AcceptMemoryUnitIngestionCommand>(cmd => observedUnitId = cmd.MemoryUnitId),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Hexalith.Memories.Server.EventStoreIntegration.CommandAcceptanceResult.Rejected("op-conflict", isConflict: true));
        using HttpResponseMessage firstConflict = await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(client, "/api/v1/ingest", payload, MemoriesJsonContext.Options, ct);
        firstConflict.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
        string derivedId = observedUnitId.ShouldNotBeNull();
        (await owner.GetOutstandingAsync()).ShouldBeEmpty();

        // 2. Active reservation already in TenantWorkQuotaActor is NOT released when a concurrent conflicting payload gets 409.
        WorkReservation active = (await owner.ReserveAsync(derivedId, WorkKind.Ingestion, derivedId)).ShouldNotBeNull();
        using HttpResponseMessage secondConflict = await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(client, "/api/v1/ingest", payload, MemoriesJsonContext.Options, ct);
        secondConflict.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
        (await owner.FindAsync(derivedId)).ShouldBe(active with { ExclusivePending = false });
        (await owner.ReleaseAsync(active.WorkId, active.Fence)).ShouldBeTrue();

        // 3. Scheduled repeat in preflight dedup succeeds under pending-queue saturation without taking another slot.
        WorkReservation saturating = (await owner.ReserveAsync("other-pending", WorkKind.Ingestion, "other-pending")).ShouldNotBeNull();
        factory.RedisDatabase.StringGetAsync(
                Arg.Is<StackExchange.Redis.RedisKey>(key => key.ToString().StartsWith("ingest-reserve:", StringComparison.Ordinal)),
                Arg.Any<StackExchange.Redis.CommandFlags>())
            .Returns((StackExchange.Redis.RedisValue)derivedId);
        commandStore.AcceptIdempotentAsync(
                tenantId,
                Arg.Any<Hexalith.Memories.EventStore.Domain.Commands.AcceptMemoryUnitIngestionCommand>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Hexalith.Memories.Server.EventStoreIntegration.CommandAcceptanceResult.Accepted("op-1"));
        using HttpResponseMessage repeatAccepted = await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(client, "/api/v1/ingest", payload, MemoriesJsonContext.Options, ct);
        repeatAccepted.StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);
        (await owner.GetOutstandingAsync()).ShouldBe([saturating]);
    }

    [Fact]
    public async Task TraverseSearchAndSingleReIngestEnforceWorkAdmissionAndPreserveValidationPrecedence()
    {
        const string tenantId = "tenant-a";
        using Hexalith.Memories.Server.Tests.EventStoreIntegration.EventStoreWebAppFactory factory = new();
        Hexalith.Memories.Server.Ingestion.IFailedUnitsRegistry failedRegistry = Substitute.For<Hexalith.Memories.Server.Ingestion.IFailedUnitsRegistry>();
        Hexalith.Memories.Server.Ingestion.IIngestionWorkflowScheduler scheduler = Substitute.For<Hexalith.Memories.Server.Ingestion.IIngestionWorkflowScheduler>();
        factory.FailedUnitsRegistryOverride = failedRegistry;
        factory.IngestionWorkflowSchedulerOverride = scheduler;

        Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry activeEntry = new Hexalith.Memories.Server.Tenants.TenantRegistryEntry(
            new TenantInfo(tenantId, tenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);
        factory.DaprClient.GetStateAsync<Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry?>(
                "statestore",
                $"tenant-registry-{tenantId}",
                Arg.Any<Dapr.Client.ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry?>(activeEntry));

        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            Hexalith.Memories.Server.Tests.Authentication.ServerTestBearerToken.Create(tenants: [tenantId]));

        // Configure tenant quota actor to refuse interactive offers.
        ITenantWorkQuotaActor refusingTenant = Substitute.For<ITenantWorkQuotaActor>();
        refusingTenant.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>())
            .Returns(call => new WorkReservation?[call.Arg<InteractiveWorkReserve[]>().Length]);
        refusingTenant.ExchangeInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>(), Arg.Any<InteractiveWorkReserve[]>())
            .Returns(call => new InteractiveWorkDecisions(
                Array.ConvertAll(call.Arg<InteractiveWorkRelease[]>(), static _ => true),
                new WorkReservation?[call.Arg<InteractiveWorkReserve[]>().Length]));
        factory.ActorProxyFactory.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), nameof(TenantWorkQuotaActor), Arg.Any<ActorProxyOptions?>())
            .Returns(refusingTenant);

        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Invalid search parameter returns 400 before acquiring interactive capacity.
        using HttpResponseMessage invalidSearch = await client.GetAsync($"/api/v1/search?tenantId={tenantId}&axis=invalid", ct);
        invalidSearch.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
        await refusingTenant.DidNotReceive().ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>());
        await refusingTenant.DidNotReceive().ExchangeInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>(), Arg.Any<InteractiveWorkReserve[]>());

        // 2. Invalid traverse parameter returns 400 before acquiring interactive capacity.
        using HttpResponseMessage invalidTraverse = await client.GetAsync($"/api/v1/tenants/{tenantId}/traverse", ct);
        invalidTraverse.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
        await refusingTenant.DidNotReceive().ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>());
        await refusingTenant.DidNotReceive().ExchangeInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>(), Arg.Any<InteractiveWorkReserve[]>());

        // 3. Valid traverse request under interactive saturation returns 429 WORK_ADMISSION_BUSY with Retry-After.
        using HttpResponseMessage busyTraverse = await client.GetAsync($"/api/v1/tenants/{tenantId}/traverse?startNodeId=unit-1", ct);
        busyTraverse.StatusCode.ShouldBe(System.Net.HttpStatusCode.TooManyRequests);
        busyTraverse.Headers.RetryAfter.ShouldNotBeNull();
        string traverseBody = await busyTraverse.Content.ReadAsStringAsync(ct);
        traverseBody.ShouldContain(WorkAdmissionHttp.BusyCode);

        // 4. Single-unit re-ingest maps WorkAdmissionRefusedException to 429 WORK_ADMISSION_BUSY after restoring claim.
        Hexalith.Memories.Server.Ingestion.FailedUnitRecord failedUnit = new(
            tenantId,
            "case-1",
            "unit-1",
            "https://example.test/doc.txt",
            SourceType.Url,
            "operator",
            "text/plain",
            "embedding",
            "EMBEDDING_FAILED",
            "failed",
            0,
            null,
            DateTimeOffset.UtcNow);
        failedRegistry.GetAsync(tenantId, "unit-1", Arg.Any<CancellationToken>()).Returns(failedUnit);
        failedRegistry.RemoveAsync(failedUnit, Arg.Any<CancellationToken>()).Returns(true);
        Hexalith.Memories.Server.Ingestion.FailedUnitRecord? claimed = null;
        scheduler.ScheduleFailedRetryAsync(
                Arg.Do<Hexalith.Memories.Server.Ingestion.FailedUnitRecord>(record => claimed = record),
                Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new WorkAdmissionRefusedException()));
        using HttpResponseMessage busyReIngest = await client.PostAsync($"/api/v1/tenants/{tenantId}/cases/case-1/memory-units/unit-1/re-ingest", content: null, ct);
        busyReIngest.StatusCode.ShouldBe(System.Net.HttpStatusCode.TooManyRequests);
        busyReIngest.Headers.RetryAfter.ShouldNotBeNull();
        (await busyReIngest.Content.ReadAsStringAsync(ct)).ShouldContain(WorkAdmissionHttp.BusyCode);
        claimed.ShouldNotBeNull().RetryAttemptId.ShouldNotBeNull().ShouldStartWith("retry-");
        (claimed with { RetryAttemptId = null }).ShouldBe(failedUnit);
        await failedRegistry.Received(1).RestoreAsync(claimed, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LastFailedProofReleasesOnlyItsReservation(bool firstFailsFirst)
    {
        var (owner, _, _) = CreateOwners();
        WorkReservation first = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        WorkReservation second = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        second.Fence.ShouldBe(first.Fence);
        string firstClaim = first.PendingClaim.ShouldNotBeNull();
        string secondClaim = second.PendingClaim.ShouldNotBeNull();
        firstClaim.ShouldNotBe(secondClaim);
        string earlier = firstFailsFirst ? firstClaim : secondClaim;
        string later = firstFailsFirst ? secondClaim : firstClaim;
        (await owner.ReleaseUndispatchedAsync("unit", earlier)).ShouldBeFalse();
        (await owner.ReleaseUndispatchedAsync("unit", earlier)).ShouldBeFalse();
        (await owner.FindAsync("unit")).ShouldNotBeNull().Fence.ShouldBe(first.Fence);
        (await owner.ReleaseUndispatchedAsync("unit", later)).ShouldBeTrue();
        (await owner.GetOutstandingAsync()).ShouldBeEmpty();
        WorkReservation replacement = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        replacement.Fence.ShouldNotBe(first.Fence);
        (await owner.ReleaseUndispatchedAsync("unit", later)).ShouldBeFalse();
        (await owner.FindAsync("unit")).ShouldBe(replacement);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LateIngestionReservationSurrendersOnlyItsOwnClaim(bool cancel)
    {
        var (owner, _, _) = CreateOwners();
        var clock = new FakeTimeProvider();
        using var cancellation = new CancellationTokenSource();
        var proxies = Substitute.For<IActorProxyFactory>();
        var proxy = Substitute.For<ITenantWorkQuotaActor>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(proxy);
        var admission = new WorkAdmission(proxies, clock);
        var response = new TaskCompletionSource<WorkReservation?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var settled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        string claim = await owner.PrepareProducerClaimAsync("unit");
        proxy.PrepareProducerClaimAsync("unit").Returns(claim);
        proxy.ReserveProducerAsync("unit", claim).Returns(response.Task);
        WorkReservation late = (await owner.ReserveProducerAsync("unit", claim)).ShouldNotBeNull();
        WorkReservation? competitor = cancel ? await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit") : null;
        proxy.ReleaseUndispatchedAsync("unit", Arg.Any<string>()).Returns(async call =>
        {
            bool released = await owner.ReleaseUndispatchedAsync("unit", call.ArgAt<string>(1));
            settled.SetResult(released);
            return released;
        });

        Task<WorkReservation?> pending = admission.ReserveAsync("tenant", "unit", WorkKind.Ingestion, "unit", cancellation.Token);
        if (cancel)
        {
            await cancellation.CancelAsync();
            await Should.ThrowAsync<OperationCanceledException>(() => pending);
        }
        else
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            await Should.ThrowAsync<TimeoutException>(() => pending);
        }

        response.SetResult(late);
        (await settled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBe(!cancel);
        await proxy.Received(1).ReleaseUndispatchedAsync("unit", late.PendingClaim!);
        await proxy.DidNotReceiveWithAnyArgs().ReleaseAsync(default!, default!);
        if (cancel)
        {
            (await owner.FindAsync("unit")).ShouldNotBeNull().PendingClaim.ShouldBe(competitor!.PendingClaim);
            (await owner.ReleaseUndispatchedAsync("unit", competitor.PendingClaim!)).ShouldBeTrue();
        }

        (await owner.GetOutstandingAsync()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("lost")]
    [InlineData("competing")]
    [InlineData("dispatched")]
    [InlineData("delayed")]
    public async Task TokenlessLostTenantReplySettlesOnlyItsPreparedClaim(string mode)
    {
        var (owner, other, _) = CreateOwners(deploymentPending: 1);
        var proxies = Substitute.For<IActorProxyFactory>();
        var transport = Substitute.For<ITenantWorkQuotaActor>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(transport);
        string unit = Guid.NewGuid().ToString("N");
        string claim = await owner.PrepareProducerClaimAsync(unit);
        transport.PrepareProducerClaimAsync(unit).Returns(claim);
        var admission = new WorkAdmission(proxies);
        WorkReservation? competing = mode == "competing" ? await owner.ReserveAsync(unit, WorkKind.Ingestion, unit) : null;
        WorkReservation? granted = null;
        transport.ReserveProducerAsync(unit, claim).Returns(async Task<WorkReservation?> (_) =>
        {
            if (mode != "delayed")
            {
                granted = (await owner.ReserveProducerAsync(unit, claim)).ShouldNotBeNull();
                granted.PendingClaim.ShouldBe(claim);
                (await owner.ReserveProducerAsync(unit, claim)).ShouldBe(granted);
                if (mode == "dispatched") { (await owner.ConfirmIngestionDispatchAsync(unit, granted.Fence)).ShouldBeTrue(); }
                (await other.ReserveAsync("other", WorkKind.Ingestion, "other")).ShouldBeNull();
            }
            throw new HttpRequestException("tenant reply lost");
        });
        var settled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.ReleaseUndispatchedAsync(unit, claim).Returns(async _ =>
        {
            bool released = await owner.ReleaseUndispatchedAsync(unit, claim);
            settled.SetResult(released);
            return released;
        });
        await Should.ThrowAsync<HttpRequestException>(() =>
            admission.ReserveAsync("first", unit, WorkKind.Ingestion, unit, TestContext.Current.CancellationToken));
        (await settled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBe(mode == "lost");
        (await owner.ReserveProducerAsync(unit, claim)).ShouldBeNull();
        (await owner.ReleaseUndispatchedAsync(unit, claim)).ShouldBeFalse();
        if (mode is "competing" or "dispatched")
        {
            (await other.ReserveAsync("other", WorkKind.Ingestion, "other")).ShouldBeNull();
            var retained = (await owner.FindAsync(unit)).ShouldNotBeNull();
            retained.PendingClaim.ShouldBe(competing?.PendingClaim);
            (await owner.ReleaseAsync(unit, retained.Fence)).ShouldBeTrue();
        }

        var next = (await other.ReserveAsync("other", WorkKind.Ingestion, "other")).ShouldNotBeNull();
        (await other.ReleaseAsync("other", next.Fence)).ShouldBeTrue();
        var replacement = (await owner.ReserveAsync(unit, WorkKind.Ingestion, unit)).ShouldNotBeNull();
        (await owner.ReleaseUndispatchedAsync(unit, claim)).ShouldBeFalse();
        (await owner.ReserveProducerAsync(unit, claim)).ShouldBeNull();
        (await owner.FindAsync(unit)).ShouldBe(replacement);
    }

    [Fact]
    public async Task ConfirmedDispatchKeepsCapacityWithoutAccumulatingRetryClaims()
    {
        var (owner, _, _) = CreateOwners();
        WorkReservation first = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        WorkReservation second = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        (await owner.ConfirmIngestionDispatchAsync("unit", "foreign")).ShouldBeFalse();
        (await owner.ConfirmIngestionDispatchAsync("unit", second.Fence)).ShouldBeTrue();
        (await owner.ReleaseUndispatchedAsync("unit", first.PendingClaim!)).ShouldBeFalse();
        for (int i = 0; i < 64; i++)
        {
            WorkReservation duplicate = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
            duplicate.Fence.ShouldBe(first.Fence);
            duplicate.PendingClaim.ShouldBeNull();
        }

        (await owner.GetOutstandingAsync()).Single().Fence.ShouldBe(first.Fence);
        (await owner.TryStartAsync("unit", first.Fence)).ShouldBeTrue();
    }

    [Fact]
    public async Task CompetingProofCannotReleaseAnotherDispatch()
    {
        var (owner, _, _) = CreateOwners();
        (await owner.FindAsync("unit")).ShouldBeNull();
        (await owner.FindAsync("unit")).ShouldBeNull();
        WorkReservation first = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        WorkReservation second = (await owner.ReserveAsync("unit", WorkKind.Ingestion, "unit")).ShouldNotBeNull();
        second.Fence.ShouldBe(first.Fence);
        (await owner.ReleaseUndispatchedAsync(first.WorkId, first.Fence)).ShouldBeFalse();
        (await owner.ReleaseUndispatchedAsync(first.WorkId, first.PendingClaim!)).ShouldBeFalse();
        (await owner.TryStartAsync(second.WorkId, second.Fence)).ShouldBeTrue();
        (await owner.ReleaseUndispatchedAsync(first.WorkId, first.PendingClaim!)).ShouldBeFalse();
        (await owner.ReleaseUndispatchedAsync(second.WorkId, second.PendingClaim!)).ShouldBeFalse();
        (await owner.FindAsync("unit")).ShouldNotBeNull().Running.ShouldBeTrue();
    }

    [Fact]
    public async Task SchedulingLeaseIsDurableBoundedAndOwnerChecked()
    {
        var time = new FakeTimeProvider();
        ActorHost host = ActorHost.CreateForTest<TenantWorkQuotaActor>(new ActorTestOptions { ActorId = new ActorId("partition") });
        TenantWorkQuotaActor owner = new(host, Substitute.For<IActorProxyFactory>(), Options.Create(Limits()), time);
        var persisted = new Dictionary<string, IngestionSchedulingLease>(StringComparer.Ordinal);
        IActorStateManager state = SubstituteActorState<IngestionSchedulingLease>(owner);
        state.TryGetStateAsync<Dictionary<string, IngestionSchedulingLease>>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => new Dapr.Actors.Runtime.ConditionalValue<Dictionary<string, IngestionSchedulingLease>>(true, persisted));
        state.SetStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, IngestionSchedulingLease>>(), Arg.Any<CancellationToken>())
            .Returns(call => { persisted = call.Arg<Dictionary<string, IngestionSchedulingLease>>(); return Task.CompletedTask; });
        await Should.ThrowAsync<ArgumentException>(() => owner.TryClaimIngestionScheduleAsync(" ", "a"));
        await Should.ThrowAsync<ArgumentException>(() => owner.ReleaseIngestionScheduleAsync("unit", " "));
        (await owner.TryClaimIngestionScheduleAsync("unit", "a")).ShouldBeTrue();
        (await owner.TryClaimIngestionScheduleAsync("unit", "a")).ShouldBeTrue();
        (await owner.TryClaimIngestionScheduleAsync("unit", "b")).ShouldBeFalse();
        (await owner.TryClaimIngestionScheduleAsync("other", "b")).ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(30));
        (await owner.TryClaimIngestionScheduleAsync("unit", "b")).ShouldBeTrue();
        (await owner.ReleaseIngestionScheduleAsync("unit", "a")).ShouldBeFalse();
        (await owner.ReleaseIngestionScheduleAsync("unit", "b")).ShouldBeTrue();
        persisted.ShouldBeEmpty();
        await state.Received(3).SaveStateAsync(Arg.Any<CancellationToken>());
    }

    private static WorkflowState CreateIngestionWorkflowState(string instanceId, string tenantId, WorkflowRuntimeStatus status, bool includePayload, string workflow = nameof(IngestionWorkflow), string? admissionFence = null)
    {
        JsonDaprSerializer serializer = new(MemoriesJsonContext.Options);
        Type metadataType = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", throwOnError: true)!;
        DateTime created = new(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        object metadata = Activator.CreateInstance(metadataType, instanceId, workflow, status, created, created, serializer)!;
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
                AdmissionFence = admissionFence,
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

    internal static (TenantWorkQuotaActor First, TenantWorkQuotaActor Second, DeploymentWorkQuotaActor Global) CreateOwners(int deploymentPending = 2)
    {
        IOptions<WorkAdmissionOptions> limits = Options.Create(deploymentPending == 2 ? Limits()
            : new WorkAdmissionOptions { DeploymentPending = deploymentPending, TenantPending = 1 });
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
        Dictionary<string, string> prepared = new(StringComparer.Ordinal);
        state.GetOrAddStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(_ => prepared);
        state.SetStateAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(info => { prepared = info.Arg<Dictionary<string, string>>(); return Task.CompletedTask; });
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
