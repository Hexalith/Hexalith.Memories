// <copyright file="IPubSubAdmissionFreshness.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

/// <summary>
/// Propagates the combined 60-second admission freshness proof from pub/sub delivery admission
/// through <see cref="EventIngestionService"/> routing, case creation, search-index maintenance,
/// preflight deduplication, and workflow scheduling.
/// </summary>
internal interface IPubSubAdmissionFreshness
{
    /// <summary>
    /// Verifies that combined route and workload admission freshness still holds and opens a
    /// deadline-bounded cancellation scope for downstream dispatch work.
    /// </summary>
    /// <param name="cancellationToken">The caller request cancellation token.</param>
    /// <param name="lease">A disposable handle owning the linked deadline timers on success.</param>
    /// <param name="dispatchToken">The linked cancellation token bounded by remaining freshness.</param>
    /// <returns><see langword="true"/> when authority is provably fresh; otherwise <see langword="false"/>.</returns>
    bool TryBeginDispatch(
        CancellationToken cancellationToken,
        out IDisposable? lease,
        out CancellationToken dispatchToken);

    /// <summary>
    /// Rechecks that combined route and workload admission authority has neither expired nor regressed.
    /// </summary>
    /// <returns><see langword="true"/> when authority remains provably fresh; otherwise <see langword="false"/>.</returns>
    bool IsStillFresh();
}
