// <copyright file="IEmbeddingRateLimiterActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using Dapr.Actors;

/// <summary>DAPR Actor interface for per-tenant embedding rate limiting.</summary>
public interface IEmbeddingRateLimiterActor : IActor
{
    /// <summary>Attempts to consume one rate limit token.</summary>
    /// <returns>True if the request is within budget; false if the rate limit is exhausted.</returns>
    Task<bool> TryConsumeAsync();

    /// <summary>Updates the current ceiling and attempts to consume one rate limit token in a single actor operation.</summary>
    /// <param name="ceiling">The current configured ceiling per minute.</param>
    /// <returns>True if the request is within budget; false if the rate limit is exhausted.</returns>
    Task<bool> TryConsumeWithCeilingAsync(int ceiling);

    /// <summary>Consumes from the shared quota and counts the permit as classified live traffic.</summary>
    /// <param name="ceiling">The current configured ceiling per minute.</param>
    /// <returns>Whether a shared permit was available.</returns>
    Task<bool> TryConsumeLiveWithCeilingAsync(int ceiling);

    /// <summary>Consumes from the shared quota without counting a retry-queue permit as live traffic.</summary>
    /// <param name="ceiling">The current configured ceiling per minute.</param>
    /// <returns>Whether a shared permit was available.</returns>
    Task<bool> TryConsumeRetryWithCeilingAsync(int ceiling);

    /// <summary>Reads actual live permit consumption and provider cooldown independently of shared quota exhaustion.</summary>
    /// <returns>The current retry admission pressure.</returns>
    Task<EmbeddingRetryPressure> GetRetryPressureAsync();

    /// <summary>Resets the rate limit window to full budget.</summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task ResetAsync();

    /// <summary>Gets the current rate limit state.</summary>
    /// <returns>The current <see cref="RateLimitState"/>.</returns>
    Task<RateLimitState> GetStateAsync();

    /// <summary>Updates the rate limit ceiling (requests per minute).</summary>
    /// <param name="ceiling">The new ceiling value.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task SetCeilingAsync(int ceiling);

    /// <summary>Reports a provider 429 so the actor pauses consumption until the Retry-After window elapses.</summary>
    /// <param name="retryAfterSeconds">
    /// Seconds until the provider should be retried (from the Retry-After response header, or a default).
    /// Implementations MUST clamp the value to the inclusive range [1, 3600]; values outside the range
    /// indicate caller error and are coerced rather than rejected so a misbehaving provider cannot crash the actor.
    /// </param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task ReportRateLimitedAsync(int retryAfterSeconds);

    /// <summary>Persists an absolute provider deadline and returns the effective maximum.</summary>
    Task<DateTimeOffset> ReportProviderRateLimitedAsync(DateTimeOffset notBeforeUtc);
}
