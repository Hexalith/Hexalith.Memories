// <copyright file="IngestReservationOutcome.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using Hexalith.Memories.Server.Activities.Ingestion;

/// <summary>Outcome of a REST-ingress preflight dedup reservation attempt (Story 18.4).</summary>
internal enum IngestReservationOutcome
{
    /// <summary>The caller atomically reserved the dedup identity and owns the scheduled workflow.</summary>
    Reserved,

    /// <summary>A concurrent (or recent) same-identity ingest already reserved the key; the existing
    /// workflow instance id is returned so the loser observes the winner's memory unit.</summary>
    DuplicateInFlight,

    /// <summary>Redis is unavailable; the caller should proceed (fail-open, ADR 9.1-B) — the workflow-level
    /// permanent dedup key and <see cref="CheckIdempotencyActivity"/> remain authoritative.</summary>
    FailOpen,
}
