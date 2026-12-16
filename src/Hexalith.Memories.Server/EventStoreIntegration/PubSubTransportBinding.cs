// <copyright file="PubSubTransportBinding.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Text.Json;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>The startup snapshot of the channel preflight output.</summary>
internal sealed class PubSubTransportBinding
{
    /// <summary>Gets the path setting for the operator-provided read-only preflight output.</summary>
    internal const string PathConfigurationKey = "EventStoreIntegration:TransportBindingPath";

    /// <summary>Gets the channel tuple supplied by preflight.</summary>
    internal PubSubChannelRouteKey? Channel { get; private init; }

    /// <summary>Gets the exact ASP.NET endpoint validated at startup.</summary>
    internal Endpoint? Callback { get; set; }

    /// <summary>Loads the preflight output once, rejecting unexpected or duplicate fields.</summary>
    internal static PubSubTransportBinding Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return new();
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(path));
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (JsonProperty property in document.RootElement.EnumerateObject())
                {
                    if (property.Value.ValueKind != JsonValueKind.String
                        || property.Value.GetString() is not { Length: > 0 and <= 253 } value
                        || !value.All(static character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_')
                        || !fields.TryAdd(property.Name, value))
                    {
                        throw new InvalidOperationException("PUBSUB_BINDING_INVALID");
                    }
                }

                if (fields.Count == 3 && fields.TryGetValue("component", out string? component)
                    && fields.TryGetValue("topic", out string? topic)
                    && fields.TryGetValue("publisher", out string? publisher))
                {
                    return new() { Channel = new(component, topic, publisher) };
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            throw new InvalidOperationException("PUBSUB_BINDING_UNREADABLE");
        }

        throw new InvalidOperationException("PUBSUB_BINDING_INVALID");
    }
}
