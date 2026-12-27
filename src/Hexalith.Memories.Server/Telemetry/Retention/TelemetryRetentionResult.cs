// <copyright file="TelemetryRetentionResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

/// <summary>Bounded outcome for a single retention attempt.</summary>
internal enum TelemetryRetentionResult
{
    /// <summary>Authority, target or proof unavailable. No completion claim.</summary>
    Blocked,

    /// <summary>The target has not yet verified a fully empty inventory.</summary>
    Pending,

    /// <summary>Confirmed durable purge receipt for the exact handoff.</summary>
    Purged,
}
