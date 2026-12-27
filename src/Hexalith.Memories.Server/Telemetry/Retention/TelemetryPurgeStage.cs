// <copyright file="TelemetryPurgeStage.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

/// <summary>Ordered durable facts in the population's retention-purge stream.</summary>
internal enum TelemetryPurgeStage
{
    /// <summary>Ordinary access ended and Operations accepted the TTL obligation.</summary>
    Accepted = 1,

    /// <summary>The complete fenced scope was verified empty.</summary>
    VerifiedEmpty,

    /// <summary>The partition, locator and reader access were removed and verified.</summary>
    Purged,
}
