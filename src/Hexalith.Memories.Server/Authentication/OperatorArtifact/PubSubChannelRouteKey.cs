// <copyright file="PubSubChannelRouteKey.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents an exact authenticated pub/sub delivery channel identity tuple
/// <c>(SubscribingComponent, Topic, AuthenticatedPublisher)</c> compared ordinally.
/// </summary>
/// <param name="SubscribingComponent">The subscribing Dapr pub/sub component name.</param>
/// <param name="Topic">The subscribed topic name.</param>
/// <param name="AuthenticatedPublisher">The publisher app ID authenticated by Dapr.</param>
public sealed record PubSubChannelRouteKey(
    string SubscribingComponent,
    string Topic,
    string AuthenticatedPublisher)
{
    /// <summary>Determines exact ordinal equality against another <see cref="PubSubChannelRouteKey"/>.</summary>
    /// <param name="other">The other channel key to compare.</param>
    /// <returns><see langword="true"/> when all three tuple elements match ordinally; otherwise <see langword="false"/>.</returns>
    public bool Equals(PubSubChannelRouteKey? other)
        => other is not null
            && string.Equals(SubscribingComponent, other.SubscribingComponent, StringComparison.Ordinal)
            && string.Equals(Topic, other.Topic, StringComparison.Ordinal)
            && string.Equals(AuthenticatedPublisher, other.AuthenticatedPublisher, StringComparison.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(SubscribingComponent, StringComparer.Ordinal);
        hash.Add(Topic, StringComparer.Ordinal);
        hash.Add(AuthenticatedPublisher, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    /// <summary>Formats the route tuple as a redacted, deterministic, delimiter-escaped key string.</summary>
    /// <returns>The formatted <c>{SubscribingComponent}/{Topic}/{AuthenticatedPublisher}</c> string with embedded <c>%</c> and <c>/</c> percent-escaped.</returns>
    public string ToDisplayKey()
        => $"{EscapeSegment(SubscribingComponent)}/{EscapeSegment(Topic)}/{EscapeSegment(AuthenticatedPublisher)}";

    private static string EscapeSegment(string? segment)
        => string.IsNullOrEmpty(segment)
            ? string.Empty
            : segment
                .Replace("%", "%25", StringComparison.Ordinal)
                .Replace("/", "%2F", StringComparison.Ordinal);
}
