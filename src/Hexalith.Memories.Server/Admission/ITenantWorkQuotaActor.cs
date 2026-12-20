// <copyright file="ITenantWorkQuotaActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using Dapr.Actors;

/// <summary>Serializes each tenant's work identities and owned capacity changes.</summary>
public interface ITenantWorkQuotaActor : IActor
{
    /// <summary>Claims the start of an accepted ingestion until its scheduling deadline.</summary>
    Task<bool> TryClaimIngestionScheduleAsync(string workflowId, string owner);

    /// <summary>Releases only this caller's accepted scheduling lease.</summary>
    Task<bool> ReleaseIngestionScheduleAsync(string workflowId, string owner);

    /// <summary>Issues a one-use producer identity without reserving any capacity.</summary>
    Task<string> PrepareProducerClaimAsync(string workId);

    /// <summary>Reserves ingestion capacity for a previously issued producer identity.</summary>
    Task<WorkReservation?> ReserveProducerAsync(string workId, string claim);

    /// <summary>Reserves an ingestion slot from inside its executing workflow without issuing a producer claim.</summary>
    Task<WorkReservation?> ReserveExecutingIngestionAsync(string workId);

    /// <summary>Repairs or reserves pending capacity for the same identity.</summary>
    Task<WorkReservation?> ReserveAsync(string workId, WorkKind kind, string? workflowId);

    /// <summary>Reserves interactive offers in input order, returning the exact owned state or a refusal for each.</summary>
    Task<WorkReservation?[]> ReserveInteractiveAsync(InteractiveWorkReserve[] requests);

    /// <summary>Settles completed searches and admits waiting offers for the same tenant in one turn.</summary>
    Task<InteractiveWorkDecisions> ExchangeInteractiveAsync(InteractiveWorkRelease[] releases, InteractiveWorkReserve[] offers);

    /// <summary>Settles a cancelled or unconfirmed interactive offer, including its pending intent.</summary>
    Task<bool> AbandonInteractiveAsync(string workId, string fence);

    /// <summary>Offers a tenant work item for running capacity.</summary>
    Task<bool> TryStartAsync(string workId, string fence);

    /// <summary>Offers an exact reference, returning its current state or null if its ownership no longer holds.</summary>
    Task<WorkReservation?> StartOwnedAsync(string workId, string fence);

    /// <summary>Reserves and offers a bounded workflow batch for this tenant partition in one turn.</summary>
    Task<WorkReservation?[]> StartWorkflowBatchAsync(string workflowId, string[] workIds, WorkKind[] kinds, WorkReservation?[] existing);

    /// <summary>Protects capacity after a confirmed or ambiguous dispatch with the same deployment fence.</summary>
    Task<bool> ConfirmIngestionDispatchAsync(string workId, string fence);

    /// <summary>Surrenders one producer claim. Returns true only when this releases the last pending claim.</summary>
    Task<bool> ReleaseUndispatchedAsync(string workId, string fence);

    /// <summary>Settles a lost deployment reply only while the exact intent remains unissued.</summary>
    Task<bool> ReleaseUnissuedAsync(string workId, string fence);

    /// <summary>Releases a terminal work item only if the caller presents its current fence.</summary>
    Task<bool> ReleaseAsync(string workId, string fence);

    /// <summary>Releases a bounded batch of terminal durable work items presenting their current fences.</summary>
    Task<bool[]> ReleaseDurableBatchAsync(InteractiveWorkRelease[] releases);

    /// <summary>Settles completed interactive requests and reports confirmation in input order.</summary>
    Task<bool[]> ReleaseInteractiveAsync(InteractiveWorkRelease[] releases);

    /// <summary>Reads one exact work reference from the authorized tenant partition.</summary>
    Task<WorkReservation?> FindAsync(string workId);

    /// <summary>Lists outstanding work for fenced terminal reconciliation from authenticated infrastructure.</summary>
    Task<WorkReservation[]> GetOutstandingAsync();
}
