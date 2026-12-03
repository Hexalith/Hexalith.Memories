// <copyright file="EmbeddingMigrationWarningCapture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Migration;

using System.Collections.Concurrent;

using Hexalith.Memories.Server.Telemetry;

using Microsoft.Extensions.Logging;

/// <summary>Captures structured migration monitor warnings across telemetry refresh threads.</summary>
internal sealed class EmbeddingMigrationWarningCapture : ILogger<EmbeddingMigrationMarkerMonitor>
{
    /// <summary>Gets the captured warning events.</summary>
    internal ConcurrentQueue<(EventId EventId, IReadOnlyList<KeyValuePair<string, object?>> Fields, string Message, Exception? Exception)> Warnings { get; } = new();

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
        => null;

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
        {
            // The source-generated logger may reuse and clear the state after this callback.
            KeyValuePair<string, object?>[] fields = state is IEnumerable<KeyValuePair<string, object?>> values ? values.ToArray() : [];
            Warnings.Enqueue((eventId, fields, formatter(state, exception), exception));
        }
    }
}
