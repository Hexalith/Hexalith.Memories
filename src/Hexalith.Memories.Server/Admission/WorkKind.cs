// <copyright file="WorkKind.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>Classifies work at its server-owned admission boundary.</summary>
public enum WorkKind
{
    /// <summary>Request-bound search which must never join a durable query queue.</summary>
    Interactive,

    /// <summary>Single or event-driven ingestion.</summary>
    Ingestion,

    /// <summary>One input in a multi-input ingest.</summary>
    Batch,

    /// <summary>One consistency repair.</summary>
    Repair,

    /// <summary>One restore re-index unit.</summary>
    Recovery,

    /// <summary>One vector migration unit.</summary>
    Migration,
}
