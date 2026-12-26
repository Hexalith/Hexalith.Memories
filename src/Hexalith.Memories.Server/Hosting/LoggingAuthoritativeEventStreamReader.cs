// <copyright file="LoggingAuthoritativeEventStreamReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;

/// <summary>Decorates an <see cref="IAuthoritativeEventStreamReader"/> to emit secret-safe warnings when reads fail closed.</summary>
/// <param name="inner">The inner authoritative event stream reader.</param>
/// <param name="logger">The logger receiving diagnostic warnings.</param>
internal sealed partial class LoggingAuthoritativeEventStreamReader(
    IAuthoritativeEventStreamReader inner,
    ILogger<LoggingAuthoritativeEventStreamReader> logger) : IAuthoritativeEventStreamReader
{
    /// <inheritdoc/>
    public async Task<AuthoritativeStreamReadResult> ReadAsync(
        AggregateIdentity identity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        AuthoritativeStreamReadResult result = await inner.ReadAsync(identity, cancellationToken).ConfigureAwait(false);
        if (!result.IsAuthoritative)
        {
            LogAuthoritativeStreamReadFailedClosed(logger, identity.Domain, result.FailureReason ?? "unknown");
        }

        return result;
    }

    [LoggerMessage(
        EventId = 34305,
        Level = LogLevel.Warning,
        Message = "Authoritative EventStore stream read failed closed for domain {Domain} (reason: {Reason}).")]
    private static partial void LogAuthoritativeStreamReadFailedClosed(ILogger logger, string domain, string reason);
}
