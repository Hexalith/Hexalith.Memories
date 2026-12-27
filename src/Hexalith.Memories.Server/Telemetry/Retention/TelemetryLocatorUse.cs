// <copyright file="TelemetryLocatorUse.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

/// <summary>Content-free use record written before resolving a retained partition.</summary>
/// <param name="Handoff">The accepted deletion identity and TTL obligation.</param>
/// <param name="Principal">Canonical operator-artifact reader.</param>
/// <param name="ArtifactRevision">Revision authorizing this use.</param>
/// <param name="Stage">Whether this invocation sweeps or resumes retirement.</param>
/// <param name="UsedAtUtc">UTC accounting time.</param>
internal sealed record TelemetryLocatorUse(
    TelemetryHandoff Handoff, string Principal, long ArtifactRevision, TelemetryPurgeStage Stage, DateTimeOffset UsedAtUtc)
{
    /// <summary>Separate short-lived operator use records, each keyed by its own fresh identifier.</summary>
    internal const string Store = "telemetry-retention-uses";
}
