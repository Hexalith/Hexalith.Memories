// <copyright file="IDeploymentWorkQuotaActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Actors;

/// <summary>Serializes deployment capacity using only opaque reservation and partition tokens.</summary>
public interface IDeploymentWorkQuotaActor : IActor
{
    /// <summary>Reserves one pending unit or refuses it without adding occupancy.</summary>
    Task<bool> ReserveAsync(string partition, string fence, bool interactive, bool priorityIngestion);

    /// <summary>Admits request-bound work directly to running capacity without a durable pending turn.</summary>
    Task<bool> TryAcquireInteractiveAsync(string partition, string fence);

    /// <summary>Decides each waiting interactive fence in offer order and commits the grants together.</summary>
    Task<Dictionary<string, bool>> AcquireInteractiveBatchAsync(string partition, DeploymentInteractiveOffer[] offers);

    /// <summary>Releases owned interactive fences and makes a fair capacity decision for each opening.</summary>
    Task<Dictionary<string, bool>> ReleaseInteractiveBatchAsync(string partition, DeploymentInteractiveOffer[] releases);

    /// <summary>Releases slots, promotes eligible work, and decides new offers in one deployment turn.</summary>
    Task<DeploymentInteractiveDecisions> ExchangeInteractiveAsync(string partition, DeploymentInteractiveOffer[] releases, DeploymentInteractiveOffer[] offers);

    /// <summary>Offers an owned reservation for running capacity.</summary>
    Task<bool> TryStartAsync(string partition, string fence);

    /// <summary>Reserves and offers a bounded batch of durable fences for one partition in one deployment turn.</summary>
    Task<DeploymentDurableDecisions> ReserveAndStartDurableBatchAsync(string partition, DeploymentDurableOffer[] offers);

    /// <summary>Releases only the exact opaque reservation owned by the partition.</summary>
    Task<bool> ReleaseAsync(string partition, string fence);

    /// <summary>Releases a bounded batch of exact durable fences owned by the partition and promotes eligible waiters.</summary>
    Task<Dictionary<string, bool>> ReleaseDurableBatchAsync(string partition, string[] fences);

    /// <summary>Lists only opaque partitions that own outstanding capacity.</summary>
    Task<string[]> GetPartitionsAsync();

    /// <summary>Lists opaque partitions that own durable reservations or stale interactive reservations needing reconciliation.</summary>
    Task<string[]> GetReconcilablePartitionsAsync();

    /// <summary>Begins a transition trace in a disposable reference profile. Disabled in normal hosting.</summary>
    Task BeginReferenceTraceAsync();

    /// <summary>Ends a disposable reference trace and returns only class aggregates.</summary>
    Task<WorkAdmissionReferenceMeasurement[]> FinishReferenceTraceAsync();
}
