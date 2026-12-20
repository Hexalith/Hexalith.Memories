// <copyright file="IIngestionWorkflowScheduler.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Admission;

/// <summary>Internal seam for scheduling ingestion workflows with a caller-specified workflow instance id.</summary>
internal interface IIngestionWorkflowScheduler
{
    /// <summary>Proves an exact successful retry and returns the inventory version to compare at settlement.</summary>
    Task<string?> ProveCompletedRetryAsync(FailedUnitRecord record, string attempt, CancellationToken token)
        => Task.FromResult<string?>(null);

    /// <summary>Proves the prior failed attempt before claiming its record or releasing its source pointer.</summary>
    Task ValidateFailedRetryAsync(FailedUnitRecord record, IngestionInput input, CancellationToken cancellationToken)
        => throw new FailedRetryEligibilityException("failed-retry-scheduler-proof-unavailable");

    /// <summary>Schedules only a claimed failed record after independently proving its previous workflow/source/candidate.</summary>
    Task<string> ScheduleFailedRetryAsync(FailedUnitRecord record, IngestionInput input, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("failed-retry-scheduler-proof-unavailable");

    /// <summary>Schedules a confirmed acceptance with the committed event revision and verified destination.</summary>
    Task<(string InstanceId, bool Dispatched)> ScheduleAcceptedAsync(string instanceId, IngestionInput input, ProjectionRevision revision,
        CancellationToken cancellationToken, string? capturedOwnershipGeneration)
        => throw new InvalidOperationException("accepted-projection-scheduler-unavailable");

    /// <summary>Uses the caller's existing quota reservation, reporting a new start separately from convergence.</summary>
    Task<(string InstanceId, bool Dispatched)> ScheduleAcceptedAdmittedAsync(string instanceId, IngestionInput input, ProjectionRevision revision,
        WorkReservation work, CancellationToken cancellationToken, string? capturedOwnershipGeneration)
        => throw new InvalidOperationException("accepted-projection-scheduler-unavailable");

    /// <summary>Schedules an ingestion with optional server-issued generation evidence for the given instance ID.</summary>
    Task<string> ScheduleAsync(
        string instanceId,
        IngestionInput input,
        CancellationToken cancellationToken = default,
        string? ownershipGeneration = null);
}
