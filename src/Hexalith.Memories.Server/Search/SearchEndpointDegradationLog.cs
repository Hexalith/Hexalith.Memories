// <copyright file="SearchEndpointDegradationLog.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Search;

using Microsoft.Extensions.Logging;

/// <summary>
/// Structured warning log events emitted when search endpoints translate backend failures into
/// degraded (per-axis) or total-failure (503) responses. Event IDs are pinned for dashboard wiring:
/// 5601 = single-axis backend unavailable, 5602 = graph backend unavailable,
/// 5603 = hybrid total failure.
/// </summary>
internal static partial class SearchEndpointDegradationLog
{
    /// <summary>Describes a provider-neutral search failure reason suitable for structured warning logs.</summary>
    /// <param name="exception">The failure exception.</param>
    /// <returns>The normalized failure reason or exception type name.</returns>
    internal static string DescribeFailureReason(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is SearchBackendUnavailableException { Reason: { } reason })
        {
            return reason;
        }

        return exception.GetType().Name;
    }

    [LoggerMessage(
        EventId = 5601,
        Level = LogLevel.Warning,
        Message = "Search backend {Axis} unavailable for tenant {TenantId}: {Reason} ({DegradationType})")]
    internal static partial void LogBackendUnavailable(
        ILogger logger,
        string axis,
        string tenantId,
        string reason,
        string degradationType);

    [LoggerMessage(
        EventId = 5602,
        Level = LogLevel.Warning,
        Message = "Graph backend {Axis} unavailable for tenant {TenantId}, startNode={StartNodeId}: {Reason} ({DegradationType})")]
    internal static partial void LogGraphUnavailable(
        ILogger logger,
        string axis,
        string tenantId,
        string? startNodeId,
        string reason,
        string degradationType);

    [LoggerMessage(
        EventId = 5603,
        Level = LogLevel.Warning,
        Message = "Hybrid search total failure for tenant {TenantId}: {Reason}; unavailable ({UnavailableAxes}); enabled={EnabledAxes} ({DegradationType})")]
    internal static partial void LogHybridTotalFailure(
        ILogger logger,
        string tenantId,
        string unavailableAxes,
        string enabledAxes,
        string reason,
        string degradationType);
}
