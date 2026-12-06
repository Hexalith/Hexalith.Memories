// <copyright file="CommandAcceptanceOutcome.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

/// <summary>Represents the classified outcome of an EventStore command acceptance attempt.</summary>
public enum CommandAcceptanceOutcome
{
    /// <summary>EventStore durably confirmed command acceptance.</summary>
    Accepted = 0,

    /// <summary>EventStore deterministically rejected the command (domain rejection or idempotency conflict).</summary>
    Rejected = 1,

    /// <summary>Acceptance could not be confirmed due to timeout, transient outage, in-flight processing, or unknown idempotency outcome.</summary>
    Uncertain = 2,
}
