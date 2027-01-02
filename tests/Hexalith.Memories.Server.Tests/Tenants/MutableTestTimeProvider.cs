// <copyright file="MutableTestTimeProvider.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Tenants;

/// <summary>Delegating <see cref="TimeProvider"/> allowing sequential tests sharing a host to swap clocks cleanly.</summary>
internal sealed class MutableTestTimeProvider : TimeProvider
{
    private TimeProvider _current = TimeProvider.System;

    /// <summary>Replaces the active underlying <see cref="TimeProvider"/>.</summary>
    /// <param name="provider">The provider to delegate to.</param>
    public void Set(TimeProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        Volatile.Write(ref _current, provider);
    }

    /// <summary>Restores delegation to <see cref="TimeProvider.System"/>.</summary>
    public void Reset() => Volatile.Write(ref _current, TimeProvider.System);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => Volatile.Read(ref _current).GetUtcNow();

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => Volatile.Read(ref _current).LocalTimeZone;

    /// <inheritdoc/>
    public override long GetTimestamp() => Volatile.Read(ref _current).GetTimestamp();

    /// <inheritdoc/>
    public override long TimestampFrequency => Volatile.Read(ref _current).TimestampFrequency;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        => Volatile.Read(ref _current).CreateTimer(callback, state, dueTime, period);
}
