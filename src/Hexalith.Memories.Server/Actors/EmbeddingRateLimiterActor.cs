// <copyright file="EmbeddingRateLimiterActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using Dapr.Actors.Runtime;

using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging;

/// <summary>DAPR Actor that enforces per-tenant embedding rate limits. Thin host delegating to <see cref="RateLimiterLogic"/>.</summary>
internal sealed class EmbeddingRateLimiterActor : Actor, IEmbeddingRateLimiterActor
{
    private const string StateName = "rateState";

    private readonly RateLimiterLogic _logic;
    private readonly ILogger<EmbeddingRateLimiterActor> _logger;
    private EmbeddingLivePermitWindow? _liveWindow;
    private RateLimitState? _cachedPersistedState;
    private bool _stateLoaded;

    /// <summary>Initializes a new instance of the <see cref="EmbeddingRateLimiterActor"/> class.</summary>
    /// <param name="host">The actor host provided by the DAPR runtime.</param>
    /// <param name="logger">The logger.</param>
    public EmbeddingRateLimiterActor(ActorHost host, ILogger<EmbeddingRateLimiterActor> logger)
        : base(host)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logic = new RateLimiterLogic(TimeProvider.System);
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override Task OnDeactivateAsync()
    {
        _stateLoaded = false;
        _cachedPersistedState = null;
        _liveWindow = null;
        return base.OnDeactivateAsync();
    }

    /// <inheritdoc/>
    public async Task<RateLimitState> GetStateAsync()
        => (await ReadSharedStateAsync().ConfigureAwait(false)).State;

    /// <inheritdoc/>
    public async Task ResetAsync()
    {
        (RateLimitState state, _) = await ReadSharedStateAsync().ConfigureAwait(false);
        RateLimitState next = _logic.Reset(state);
        await WriteSharedStateAsync(next).ConfigureAwait(false);
        _liveWindow = new(next, 0, false, true);
    }

    /// <inheritdoc/>
    public async Task SetCeilingAsync(int ceiling)
    {
        (RateLimitState state, bool persisted) = await ReadSharedStateAsync().ConfigureAwait(false);
        RateLimitState next = RateLimiterLogic.SetCeiling(state, ceiling);
        EmbeddingLivePermitWindow live = GetLiveWindow(state, persisted);
        await WriteSharedStateAsync(next).ConfigureAwait(false);
        _liveWindow = live with { Quota = next };
    }

    /// <inheritdoc/>
    public Task<bool> TryConsumeAsync() => TryConsumeAsync(null, isRetry: null);

    /// <inheritdoc/>
    public Task<bool> TryConsumeWithCeilingAsync(int ceiling) => TryConsumeAsync(ceiling, isRetry: null);

    /// <inheritdoc/>
    public Task<bool> TryConsumeLiveWithCeilingAsync(int ceiling) => TryConsumeAsync(ceiling, isRetry: false);

    /// <inheritdoc/>
    public Task<bool> TryConsumeRetryWithCeilingAsync(int ceiling) => TryConsumeAsync(ceiling, isRetry: true);

    /// <inheritdoc/>
    public async Task<EmbeddingRetryPressure> GetRetryPressureAsync()
    {
        (RateLimitState state, bool persisted) = await ReadSharedStateAsync().ConfigureAwait(false);
        EmbeddingLivePermitWindow live = GetLiveWindow(state, persisted);
        return new(live.LivePermits, state.CeilingPerMinute,
            state.ProviderNotBeforeUtc > TimeProvider.System.GetUtcNow() || live.ProviderCooldown,
            live.IsAccountingComplete);
    }

    /// <inheritdoc/>
    public async Task ReportRateLimitedAsync(int retryAfterSeconds)
    {
        (RateLimitState state, bool persisted) = await ReadSharedStateAsync().ConfigureAwait(false);
        EmbeddingLivePermitWindow live = GetLiveWindow(state, persisted);
        RateLimitState next = _logic.ReportRateLimited(state, retryAfterSeconds);
        await WriteSharedStateAsync(next).ConfigureAwait(false);
        _liveWindow = live with { Quota = next, ProviderCooldown = true };
        RateLimitingLog.LogRateLimitActorUpdated(_logger, Id.GetId(), next.Remaining, next.WindowStart);
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset> ReportProviderRateLimitedAsync(DateTimeOffset notBeforeUtc)
    {
        (RateLimitState state, bool persisted) = await ReadSharedStateAsync().ConfigureAwait(false);
        EmbeddingLivePermitWindow live = GetLiveWindow(state, persisted);
        RateLimitState next = _logic.ReportProviderRateLimited(state, notBeforeUtc);
        await WriteSharedStateAsync(next).ConfigureAwait(false);
        _liveWindow = live with
        {
            Quota = next,
            ProviderCooldown = next.ProviderNotBeforeUtc > TimeProvider.System.GetUtcNow() || live.ProviderCooldown,
        };
        RateLimitingLog.LogRateLimitActorUpdated(_logger, Id.GetId(), next.Remaining, next.WindowStart);
        return next.ProviderNotBeforeUtc ?? notBeforeUtc;
    }

    private async Task<bool> TryConsumeAsync(int? ceiling, bool? isRetry)
    {
        (RateLimitState state, bool persisted) = await ReadSharedStateAsync().ConfigureAwait(false);
        (bool allowed, RateLimitState next) = ceiling is int configured ? _logic.TryConsume(state, configured) : _logic.TryConsume(state);
        EmbeddingLivePermitWindow live = next.WindowStart == state.WindowStart
            ? GetLiveWindow(state, persisted)
            : new(next, 0, false, true);
        await WriteSharedStateAsync(next).ConfigureAwait(false);
        _liveWindow = live with
        {
            Quota = next,
            LivePermits = allowed && isRetry == false ? live.LivePermits + 1 : live.LivePermits,
            IsAccountingComplete = live.IsAccountingComplete && !(allowed && isRetry is null),
        };
        return allowed;
    }

    private EmbeddingLivePermitWindow GetLiveWindow(RateLimitState state, bool persisted)
    {
        if (!persisted || RateLimiterLogic.IsElapsed(state, TimeProvider.System.GetUtcNow().UtcDateTime))
        {
            return new(state, 0, false, true);
        }

        // An activation that did not see every classified permit cannot reconstruct demand from the quota.
        return _liveWindow?.Quota == state ? _liveWindow : new(state, 0, false, false);
    }

    private async Task<(RateLimitState State, bool Persisted)> ReadSharedStateAsync()
    {
        if (!_stateLoaded)
        {
            ConditionalValue<RateLimitState> result = await StateManager
                .TryGetStateAsync<RateLimitState>(StateName).ConfigureAwait(false);
            _cachedPersistedState = result.HasValue ? result.Value : null;
            _stateLoaded = true;
        }

        return _cachedPersistedState is { } persisted
            ? (persisted, true)
            : (_logic.CreateDefaultState(), false);
    }

    private async Task WriteSharedStateAsync(RateLimitState next)
    {
        try
        {
            await StateManager.SetStateAsync(StateName, next).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            _cachedPersistedState = next;
            _stateLoaded = true;
        }
        catch
        {
            _stateLoaded = false;
            _cachedPersistedState = null;
            throw;
        }
    }
}
