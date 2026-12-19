// <copyright file="WorkAdmissionActorSubstitute.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Admission;

using System.Collections.Concurrent;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Memories.Server.Admission;

using NSubstitute;

/// <summary>Provides an uncongested actor transport for endpoint tests that stub external resources.</summary>
internal static class WorkAdmissionActorSubstitute
{
    /// <summary>Builds a capacity-refusing tenant quota owner for testing the product dispatch seam.</summary>
    internal static (WorkAdmission Admission, ITenantWorkQuotaActor Owner) Refusing(WorkKind kind)
    {
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        ITenantWorkQuotaActor tenant = Substitute.For<ITenantWorkQuotaActor>();
        tenant.ReserveAsync(Arg.Any<string>(), kind, Arg.Any<string?>()).Returns(Task.FromResult<WorkReservation?>(null));
        tenant.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>())
            .Returns(call => new WorkReservation?[call.Arg<InteractiveWorkReserve[]>().Length]);
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), nameof(TenantWorkQuotaActor), Arg.Any<ActorProxyOptions?>()).Returns(tenant);
        return (new WorkAdmission(proxies), tenant);
    }

    /// <summary>Stubs only admission actor responses while preserving the other actor substitutions.</summary>
    internal static void Install(IActorProxyFactory proxies)
    {
        var tenants = new ConcurrentDictionary<string, ITenantWorkQuotaActor>(StringComparer.Ordinal);
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), nameof(TenantWorkQuotaActor), Arg.Any<ActorProxyOptions?>())
            .Returns(call => tenants.GetOrAdd(call.Arg<ActorId>().GetId(), _ => CreateOwner()));
        IDeploymentWorkQuotaActor deployment = Substitute.For<IDeploymentWorkQuotaActor>();
        deployment.GetPartitionsAsync().Returns(Array.Empty<string>());
        deployment.GetReconcilablePartitionsAsync().Returns(Array.Empty<string>());
        proxies.CreateActorProxy<IDeploymentWorkQuotaActor>(Arg.Any<ActorId>(), nameof(DeploymentWorkQuotaActor), Arg.Any<ActorProxyOptions?>()).Returns(deployment);
    }

    private static ITenantWorkQuotaActor CreateOwner()
    {
        ITenantWorkQuotaActor tenant = Substitute.For<ITenantWorkQuotaActor>();
        tenant.ReserveAsync(Arg.Any<string>(), Arg.Any<WorkKind>(), Arg.Any<string?>())
            .Returns(call => new WorkReservation(call.ArgAt<string>(0), "test-fence", call.ArgAt<WorkKind>(1),
                call.ArgAt<string?>(2), DateTimeOffset.UtcNow) { ExclusivePending = true });
        tenant.PrepareProducerClaimAsync(Arg.Any<string>()).Returns(_ => Guid.NewGuid().ToString("N"));
        tenant.ReserveProducerAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => new WorkReservation(call.ArgAt<string>(0), "test-fence", WorkKind.Ingestion,
                call.ArgAt<string>(0), DateTimeOffset.UtcNow) { ExclusivePending = true, PendingClaim = call.ArgAt<string>(1) });
        var schedulingLeases = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        tenant.TryClaimIngestionScheduleAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => schedulingLeases.GetOrAdd(call.ArgAt<string>(0), call.ArgAt<string>(1)) == call.ArgAt<string>(1));
        tenant.ReleaseIngestionScheduleAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => schedulingLeases.TryRemove(KeyValuePair.Create(call.ArgAt<string>(0), call.ArgAt<string>(1))));
        static WorkReservation? Grant(InteractiveWorkReserve work)
            => new(work.WorkId, work.Fence, WorkKind.Interactive, null, DateTimeOffset.UtcNow, Running: true);

        tenant.ReserveInteractiveAsync(Arg.Any<InteractiveWorkReserve[]>())
            .Returns(call => Array.ConvertAll(call.Arg<InteractiveWorkReserve[]>(), Grant));
        tenant.ExchangeInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>(), Arg.Any<InteractiveWorkReserve[]>())
            .Returns(call => new InteractiveWorkDecisions(Array.ConvertAll(call.Arg<InteractiveWorkRelease[]>(), static _ => true),
                Array.ConvertAll(call.Arg<InteractiveWorkReserve[]>(), Grant)));
        tenant.TryStartAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        tenant.ReleaseAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        tenant.ReleaseInteractiveAsync(Arg.Any<InteractiveWorkRelease[]>())
            .Returns(call => Array.ConvertAll(call.Arg<InteractiveWorkRelease[]>(), static _ => true));
        tenant.ReleaseDurableBatchAsync(Arg.Any<InteractiveWorkRelease[]>())
            .Returns(call => Array.ConvertAll(call.Arg<InteractiveWorkRelease[]>(), static _ => true));
        return tenant;
    }
}
