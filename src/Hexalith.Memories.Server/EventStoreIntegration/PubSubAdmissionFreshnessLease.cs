// <copyright file="PubSubAdmissionFreshnessLease.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

/// <summary>Owns the freshness-deadline and linked <see cref="CancellationTokenSource"/> pair for one pub/sub dispatch.</summary>
/// <param name="deadline">The timer-backed freshness deadline token source.</param>
/// <param name="linked">The linked cancellation token source combining caller cancellation and deadline expiry.</param>
internal sealed class PubSubAdmissionFreshnessLease(
    CancellationTokenSource deadline,
    CancellationTokenSource linked) : IDisposable
{
    /// <summary>Gets the linked cancellation token bounded by both caller cancellation and remaining freshness.</summary>
    internal CancellationToken Token => linked.Token;

    /// <inheritdoc />
    public void Dispose()
    {
        linked.Dispose();
        deadline.Dispose();
    }
}
