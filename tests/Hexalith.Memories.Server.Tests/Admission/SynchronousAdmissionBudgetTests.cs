// <copyright file="SynchronousAdmissionBudgetTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Admission;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Memories.Server.Admission;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

public sealed class SynchronousAdmissionBudgetTests
{
    [Fact]
    public async Task AdmissionSharesOneBudgetAcrossRemainingActorCallsAndSettlesOwnFenceOnTimeout()
    {
        FakeTimeProvider clock = new();
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        ITenantWorkQuotaActor owner = Substitute.For<ITenantWorkQuotaActor>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), nameof(TenantWorkQuotaActor), Arg.Any<ActorProxyOptions?>())
            .Returns(owner);
        TaskCompletionSource<WorkReservation?> reserving = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> starting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource settled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        owner.ReserveAsync(Arg.Any<string>(), WorkKind.Recovery, Arg.Is<string?>(id => id == null)).Returns(reserving.Task);
        owner.TryStartAsync("owned-id", "owned-fence").Returns(_ =>
        {
            started.SetResult();
            return starting.Task;
        });
        owner.ReleaseAsync("owned-id", "owned-fence").Returns(_ =>
        {
            settled.SetResult();
            return true;
        });

        CancellationToken token = TestContext.Current.CancellationToken;
        WorkAdmission admission = new(proxies, clock);
        Task<WorkAdmissionLease?> request = admission.TryAcquireAsync("tenant-one", WorkKind.Recovery, token);
        clock.Advance(TimeSpan.FromMilliseconds(600));
        reserving.SetResult(new("owned-id", "owned-fence", WorkKind.Recovery, null, clock.GetUtcNow()));
        await started.Task.WaitAsync(token);

        clock.Advance(TimeSpan.FromMilliseconds(250));
        await Should.ThrowAsync<TimeoutException>(() => request);
        await settled.Task.WaitAsync(token);
        _ = starting.TrySetResult(true);
        await owner.Received(1).ReleaseAsync("owned-id", "owned-fence");
    }
}
