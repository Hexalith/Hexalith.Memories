// <copyright file="ActivityAuthority.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;



/// <summary>Propagates the worker deadline through nested activity calls and non-Dapr helpers.</summary>
internal sealed class ActivityAuthority(TimeProvider clock)
{
    private static readonly TimeSpan _minimumWindow = TimeSpan.FromMilliseconds(500);
    private static readonly AsyncLocal<ActivityAuthority?> _current = new();
    private readonly Lock _sync = new();
    private Func<Type, object, Task>? _nested;
    private CancellationToken _token;
    private DateTimeOffset _lastObserved;
    private DateTimeOffset _until;
    private long _start;
    private TimeSpan _budget;

    /// <summary>Gets whether this execution originated in the guarded worker.</summary>
    internal static bool IsExecuting => _current.Value is not null;

    /// <summary>Distinguishes stopped dispatch from an ambiguous cancellation inside a backend.</summary>
    internal static bool IsCheckpointFailure(Exception error) => error is DispatchStoppedException;

    /// <summary>Checks authority immediately before a non-cancellable operation.</summary>
    internal static void Checkpoint() => _ = Token;

    /// <summary>Gets the effective token only while both clocks still prove the window.</summary>
    internal static CancellationToken Token => _current.Value?.CheckWindow() ?? default;

    /// <summary>Revalidates direct, in-process calls from a second activity.</summary>
    internal static async Task RequireNestedAsync(Type activity, object input)
    {
        Checkpoint();
        if (_current.Value?._nested is { } validate)
        {
            await validate(activity, input).ConfigureAwait(false);
            Checkpoint();
        }
    }

    private CancellationToken CheckWindow()
    {
        lock (_sync)
        {
            if (_token.IsCancellationRequested || !AdmissionAuthorityFreshness.TryGetUtcNow(clock, out var now)
                || now < _lastObserved || now >= _until
                || !AdmissionAuthorityFreshness.TryGetMonotonicElapsed(clock, _start, out var elapsed)
                || elapsed < TimeSpan.Zero || elapsed >= _budget)
            {
                throw new DispatchStoppedException(_token);
            }

            _lastObserved = now;
            return _token;
        }
    }

    private void SetWindow(TimeSpan remaining)
    {
        lock (_sync)
        {
            if (!AdmissionAuthorityFreshness.TryGetUtcNow(clock, out var now) || now < _lastObserved
                || !AdmissionAuthorityFreshness.TryGetMonotonicTimestamp(clock, out _start))
            {
                throw WorkflowBinding.Denied();
            }

            _budget = Budget(remaining);
            _lastObserved = now;
            _until = now + _budget;
        }
    }

    /// <summary>Runs work only inside a proved window. A late or failed refresh cannot extend the prior deadline.</summary>
    internal async Task<object?> ExecuteAsync(
        Func<CancellationToken, Task<TimeSpan>> validate,
        Func<CancellationToken, Task<object?>> execute, CancellationToken cancellation,
        Func<CancellationToken, Task<TimeSpan>>? renew = null, Func<Type, object, Task>? nested = null)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        TimeSpan remaining = await validate(lifetime.Token).ConfigureAwait(false);
        // A valid cached proof may be too close to expiry to start work. Request one
        // fresh decision before dispatch, subject to the same minimum window.
        if (remaining > TimeSpan.Zero && remaining < _minimumWindow && renew is not null)
        {
            lifetime.Token.ThrowIfCancellationRequested();
            remaining = await renew(lifetime.Token).ConfigureAwait(false);
        }

        SetWindow(remaining);
        using var deadline = new CancellationTokenSource(_budget, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, deadline.Token);
        _token = linked.Token;
        Task renewals = RenewAsync(renew ?? validate, deadline, linked.Token, remaining);
        _nested = nested;
        _current.Value = this;
        try
        {
            object? result = await execute(Token).ConfigureAwait(false);
            Checkpoint();
            return result;
        }
        finally
        {
            _current.Value = default;
            await lifetime.CancelAsync().ConfigureAwait(false);
            await renewals.ConfigureAwait(false);
        }
    }

    private static TimeSpan Budget(TimeSpan remaining)
        => remaining >= _minimumWindow && remaining <= AdmissionAuthorityFreshness.RequiredMaxAge
            ? remaining - TimeSpan.FromMilliseconds(250) : throw WorkflowBinding.Denied();

    private async Task RenewAsync(Func<CancellationToken, Task<TimeSpan>> validate, CancellationTokenSource deadline,
        CancellationToken token, TimeSpan remaining)
    {
        try
        {
            while (true)
            {
                await Task.Delay(Budget(remaining) / 2, clock, token).ConfigureAwait(false);
                CheckWindow();
                remaining = await validate(token).WaitAsync(token).ConfigureAwait(false);
                CheckWindow();
                SetWindow(remaining);
                deadline.CancelAfter(_budget);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The activity returned, its previous proof expired, or Dapr stopped the worker.
        }
        catch (Exception)
        {
            await deadline.CancelAsync().ConfigureAwait(false);
        }
    }

    private sealed class DispatchStoppedException(CancellationToken token) : OperationCanceledException(token);
}
