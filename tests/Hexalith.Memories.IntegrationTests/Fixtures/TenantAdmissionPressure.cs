// <copyright file="TenantAdmissionPressure.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using Hexalith.Memories.Server.Admission;

using Shouldly;

/// <summary>Holds disposable, reference-only Dapr reservations to control a provider timing experiment.</summary>
internal sealed class TenantAdmissionPressure(ITenantWorkQuotaActor owner) : IAsyncDisposable
{
    private readonly List<WorkReservation> _owned = [];

    /// <summary>Saturates default background running headroom with a known provider workflow already running.</summary>
    internal async Task SaturateWhileRunningAsync(string providerWorkflow, CancellationToken token)
    {
        (await owner.FindAsync(providerWorkflow).WaitAsync(token)).ShouldNotBeNull().Running.ShouldBeTrue();
        WorkAdmissionOptions limits = new();
        for (int i = 0; i < limits.TenantRunning - limits.TenantInteractiveHeadroom - limits.TenantIngestionHeadroom; i++)
        {
            WorkReservation work = await ReserveAsync($"provider-pressure-{i}", token);
            (await owner.TryStartAsync(work.WorkId, work.Fence).WaitAsync(token)).ShouldBeTrue();
        }

        WorkReservation queued = await ReserveAsync("provider-pressure-excess-running", token);
        (await owner.TryStartAsync(queued.WorkId, queued.Fence).WaitAsync(token)).ShouldBeFalse();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (WorkReservation work in _owned)
        {
            await owner.ReleaseAsync(work.WorkId, work.Fence);
        }
    }

    private async Task<WorkReservation> ReserveAsync(string id, CancellationToken token)
    {
        WorkReservation work = (await owner.ReserveAsync(id, WorkKind.Batch, null).WaitAsync(token)).ShouldNotBeNull();
        _owned.Add(work);
        return work;
    }
}
