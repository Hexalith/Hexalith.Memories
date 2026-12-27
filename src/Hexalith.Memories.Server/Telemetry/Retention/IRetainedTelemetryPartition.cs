// <copyright file="IRetainedTelemetryPartition.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

/// <summary>Operations-only access to one fenced partition. Exposes no retained fields.</summary>
internal interface IRetainedTelemetryPartition
{
    /// <summary>Verifies ownership at the target, purges only due records by original expiry under trusted time
    /// and returns a count and observation instant only after verifying the whole fenced scope.</summary>
    Task<(TelemetryHandoff Owner, long Remaining, DateTimeOffset VerifiedAtUtc)?> PurgeAndVerifyEmptyAsync(
        TelemetryLocator locator, DateTimeOffset authorizedUntilUtc, CancellationToken cancellationToken);

    /// <summary>Conditionally retires the verified-empty partition and verifies reader revocation.
    /// Without a locator, require independent positive proof of prior retirement for this exact handoff.</summary>
    Task<bool> RetireAndVerifyAsync(
        TelemetryPurgeReceipt verifiedEmpty, TelemetryLocator? locator,
        DateTimeOffset authorizedUntilUtc, CancellationToken cancellationToken);
}
