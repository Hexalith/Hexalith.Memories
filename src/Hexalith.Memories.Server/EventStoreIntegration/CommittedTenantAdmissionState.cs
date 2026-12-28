// <copyright file="CommittedTenantAdmissionState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>Authority-relevant state folded from one committed tenant stream.</summary>
/// <param name="Status">The committed lifecycle status.</param>
/// <param name="GrantedAppIds">Effective ordinal grant membership.</param>
/// <param name="ProvisioningAttemptId">The committed owner of the provisioning attempt.</param>
/// <param name="InitiatingPrincipal">The principal recorded for provisioning.</param>
/// <param name="ProjectionPair">The pair committed for this tenant, when available.</param>
/// <param name="ObservedAtUtc">The earliest UTC instant anchoring observation freshness (never later than read start).</param>
/// <param name="LastCommittedChangeAtUtc">The latest committed EventStore event timestamp observed in the stream.</param>
/// <param name="RevocationMaxAgeSeconds">The authoritative AD-5 revocation freshness bound in seconds (60).</param>
/// <param name="ObservedTimestamp">Optional monotonic <see cref="TimeProvider.GetTimestamp"/> captured at read start.</param>
/// <param name="ObservedMonotonicWindow">Optional monotonic budget from read start until <see cref="FreshUntilUtc"/> (tighter than 60s for pre-aged streams).</param>
internal sealed record CommittedTenantAdmissionState(
    TenantStatus Status,
    IReadOnlyList<string> GrantedAppIds,
    string? ProvisioningAttemptId,
    string? InitiatingPrincipal,
    TenantProjectionPair? ProjectionPair = null,
    DateTimeOffset ObservedAtUtc = default,
    DateTimeOffset LastCommittedChangeAtUtc = default,
    int RevocationMaxAgeSeconds = OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds,
    long? ObservedTimestamp = null,
    TimeSpan? ObservedMonotonicWindow = null)
{
    /// <summary>Gets the UTC instant at which this committed tenant observation expires under the 60-second bound.</summary>
    internal DateTimeOffset FreshUntilUtc
        => AdmissionAuthorityFreshness.TryComputeFreshUntil(
            ObservedAtUtc,
            DateTimeOffset.MaxValue,
            RevocationMaxAgeSeconds,
            out DateTimeOffset freshUntilUtc)
            ? freshUntilUtc
            : default;
}
