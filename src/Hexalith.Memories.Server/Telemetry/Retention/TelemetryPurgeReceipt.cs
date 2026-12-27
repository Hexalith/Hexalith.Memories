// <copyright file="TelemetryPurgeReceipt.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

using System.Security.Cryptography;
using System.Text;

/// <summary>Content-free platform evidence. A transition never advances the erased-tenant register.</summary>
/// <param name="Handoff">Immutable deletion generation and retention obligation.</param>
/// <param name="Stage">Durable progress for this handoff.</param>
/// <param name="EmptyVerifiedAtUtc">Trusted full-scope verification time, preserved through completion.</param>
/// <param name="VersionProof">Handoff-specific check of the verified ETag, never the address or raw ETag.</param>
internal sealed record TelemetryPurgeReceipt(
    TelemetryHandoff Handoff, TelemetryPurgeStage Stage, DateTimeOffset? EmptyVerifiedAtUtc, string? VersionProof = null)
{
    /// <summary>Maximum allowed local-to-trusted-clock future skew, matching the access-telemetry clock contract.</summary>
    internal static readonly TimeSpan AcceptedFutureSkew = TimeSpan.FromSeconds(1);

    /// <summary>Binds the store version to this fixed-width random handoff without retaining provider metadata.</summary>
    internal static string BindVersion(TelemetryHandoff handoff, string etag)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(handoff.HandoffId + etag)));

    /// <summary>Checks the stage and original expiry floor on both initial dispatch and recovery.</summary>
    internal bool IsConsistent(DateTimeOffset now)
    {
        DateTimeOffset maxAcceptedTime = now <= DateTimeOffset.MaxValue - AcceptedFutureSkew
            ? now + AcceptedFutureSkew
            : DateTimeOffset.MaxValue;
        return Stage switch
        {
            TelemetryPurgeStage.Accepted => EmptyVerifiedAtUtc is null && VersionProof is null,
            TelemetryPurgeStage.VerifiedEmpty or TelemetryPurgeStage.Purged =>
                VersionProof is { Length: 64 } && VersionProof.All(char.IsAsciiHexDigitUpper)
                    && EmptyVerifiedAtUtc is { } time && time.Offset == TimeSpan.Zero
                    && time > DateTimeOffset.MinValue && time <= maxAcceptedTime
                    && (Handoff.LastExpiryUtc is null || time >= Handoff.LastExpiryUtc),
            _ => false,
        };
    }
}
