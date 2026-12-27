// <copyright file="RediSearchErrorClassifier.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Adapters.Redis;

using System.Globalization;

using Hexalith.Memories.Server.Search;

using StackExchange.Redis;

/// <summary>Classifies bounded RediSearch and Redis server error messages without exposing raw query text.</summary>
internal static class RediSearchErrorClassifier
{
    /// <summary>Reads a lower positive count from an explicit RediSearch result limit refusal.</summary>
    /// <param name="exception">The backend refusal.</param>
    /// <param name="requestedCount">The candidate count that was refused.</param>
    /// <param name="limit">The reported limit when it is strictly smaller than the request.</param>
    /// <returns>Whether the limit can be used to request a smaller prefix.</returns>
    internal static bool TryGetLowerResultLimit(RedisServerException exception, int requestedCount, out int limit)
    {
        const string Prefix = "LIMIT exceeds maximum of ";
        limit = 0;
        string message = exception.Message;
        return message.StartsWith(Prefix, StringComparison.Ordinal)
            && int.TryParse(message.AsSpan(Prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out limit)
            && limit > 0 && limit < requestedCount;
    }

    /// <summary>Returns <see langword="true"/> when the exception reports a missing RediSearch index.</summary>
    /// <param name="exception">The Redis server exception to classify.</param>
    /// <returns><see langword="true"/> for missing-index errors; otherwise <see langword="false"/>.</returns>
    internal static bool IsMissingIndexError(RedisServerException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception.Message.Contains("no such index", StringComparison.OrdinalIgnoreCase)
            || exception.Message.Contains("Unknown Index name", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns <see langword="true"/> when the exception reports a RediSearch query syntax failure.</summary>
    /// <param name="exception">The Redis server exception to classify.</param>
    /// <returns><see langword="true"/> for syntax/parse errors; otherwise <see langword="false"/>.</returns>
    internal static bool IsQuerySyntaxError(RedisServerException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        string message = exception.Message;
        return message.Contains("syntax error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("could not parse query", StringComparison.OrdinalIgnoreCase)
            || message.Contains("invalid query", StringComparison.OrdinalIgnoreCase)
            || message.Contains("parse error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unexpected token", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns <see langword="true"/> when the exception reports a vector dimension mismatch.</summary>
    /// <param name="exception">The Redis server exception to classify.</param>
    /// <returns><see langword="true"/> for vector dimension mismatch errors; otherwise <see langword="false"/>.</returns>
    internal static bool IsVectorDimensionMismatchError(RedisServerException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        string message = exception.Message;
        return message.Contains("blob size", StringComparison.OrdinalIgnoreCase)
            || message.Contains("vector size", StringComparison.OrdinalIgnoreCase)
            || (message.Contains("vector", StringComparison.OrdinalIgnoreCase)
                && message.Contains("dimension", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Returns <see langword="true"/> when the Redis server error message indicates a transient, recoverable
    /// condition (warming up, memory pressure, or temporary busy). Messages matching missing-index errors are
    /// explicitly not transient.
    /// </summary>
    /// <param name="exception">The Redis server exception to classify.</param>
    /// <returns><see langword="true"/> for transient LOADING/BUSY/OOM states; <see langword="false"/> otherwise.</returns>
    internal static bool IsTransientRedisError(RedisServerException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return GetTransientRedisReason(exception) is not null;
    }

    /// <summary>Describes a backend failure reason, normalizing transient Redis server errors to <c>LOADING</c>, <c>BUSY</c>, or <c>OOM</c>.</summary>
    /// <param name="exception">The failure exception.</param>
    /// <returns>The normalized failure reason token.</returns>
    internal static string DescribeFailureReason(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is RedisServerException redisException
            && GetTransientRedisReason(redisException) is { } transientReason)
        {
            return transientReason;
        }

        return SearchEndpointDegradationLog.DescribeFailureReason(exception);
    }

    private static string? GetTransientRedisReason(RedisServerException exception)
    {
        string message = exception.Message;
        if (IsMissingIndexError(exception))
        {
            return null;
        }

        if (message.Contains("LOADING", StringComparison.OrdinalIgnoreCase))
        {
            return "LOADING";
        }

        if (message.Contains("BUSY", StringComparison.OrdinalIgnoreCase))
        {
            return "BUSY";
        }

        return message.Contains("OOM", StringComparison.OrdinalIgnoreCase)
            ? "OOM"
            : null;
    }
}
