// <copyright file="IngestReservationResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

/// <summary>Result of a REST-ingress preflight reservation attempt.</summary>
/// <param name="Outcome">The reservation outcome.</param>
/// <param name="ExistingInstanceId">On <see cref="IngestReservationOutcome.DuplicateInFlight"/>, the winning
/// ingest's workflow instance id; otherwise the caller's own instance id (Reserved) or <see langword="null"/>.</param>
internal readonly record struct IngestReservationResult(IngestReservationOutcome Outcome, string? ExistingInstanceId)
{
    /// <summary>Gets the fresh per-attempt opaque acquisition token when reserved via two-phase preflight.</summary>
    public string? AcquisitionToken { get; init; }

    /// <summary>Gets the accepted EventStore operation identifier associated with the reservation, when present.</summary>
    public string? OperationId { get; init; }

    /// <summary>Gets the exact pending lease value written to Redis, used for atomic CAS promotion or release.</summary>
    public string? PendingLeaseValue { get; init; }

    /// <summary>Gets a value indicating whether an observed <see cref="IngestReservationOutcome.DuplicateInFlight"/> winner has confirmed scheduling.</summary>
    public bool IsScheduled { get; init; }
}
