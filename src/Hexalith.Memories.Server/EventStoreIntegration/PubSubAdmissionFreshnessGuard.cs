// <copyright file="PubSubAdmissionFreshnessGuard.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Enforces combined route and workload 60-second freshness (wall-clock, sliding watermark, and monotonic elapsed)
/// across <see cref="EventIngestionService"/> dispatch after <see cref="PubSubDeliveryAdmission"/> admits a delivery.
/// </summary>
/// <param name="route">The validated pub/sub candidate route resolution.</param>
/// <param name="admitted">The admitted workload principal.</param>
/// <param name="clock">The clock proving current UTC and monotonic time.</param>
/// <param name="initialWatermarkUtc">The last verified UTC timestamp observed during admission.</param>
internal sealed class PubSubAdmissionFreshnessGuard(
    PubSubCandidateRouteResolution route,
    TrustedInternalPrincipal admitted,
    TimeProvider clock,
    DateTimeOffset initialWatermarkUtc) : IPubSubAdmissionFreshness
{
    private DateTimeOffset _watermarkUtc = initialWatermarkUtc;
    private CancellationToken _activeDeadlineToken;

    /// <inheritdoc />
    public bool TryBeginDispatch(
        CancellationToken cancellationToken,
        out IDisposable? lease,
        out CancellationToken dispatchToken)
    {
        lease = null;
        dispatchToken = default;
        if (!TryVerifyFresh(out TimeSpan remaining))
        {
            return false;
        }

        if (!AdmissionAuthorityFreshness.TryCreateDeadline(remaining, clock, out CancellationTokenSource? deadline))
        {
            return false;
        }

        _activeDeadlineToken = deadline.Token;
        CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var scope = new PubSubAdmissionFreshnessLease(deadline, linked);
        lease = scope;
        dispatchToken = scope.Token;
        return true;
    }

    /// <inheritdoc />
    public bool IsStillFresh()
        => TryVerifyFresh(out _);

    private bool TryVerifyFresh(out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (_activeDeadlineToken.IsCancellationRequested
            || !AdmissionAuthorityFreshness.IsFresh(route, clock, out DateTimeOffset routeUtc, out TimeSpan routeRemaining)
            || routeUtc < _watermarkUtc
            || !AdmissionAuthorityFreshness.IsFresh(admitted, clock, out DateTimeOffset admittedUtc, out TimeSpan admittedRemaining)
            || admittedUtc < routeUtc)
        {
            return false;
        }

        _watermarkUtc = admittedUtc;
        remaining = routeRemaining < admittedRemaining ? routeRemaining : admittedRemaining;
        return remaining > TimeSpan.Zero && remaining <= AdmissionAuthorityFreshness.RequiredMaxAge;
    }
}
