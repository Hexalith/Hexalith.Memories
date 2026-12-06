// <copyright file="WireContractReadDriftEnumConverter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Preserves the fixture's emitted strings while breaking recognition of one existing string.</summary>
internal sealed class WireContractReadDriftEnumConverter(bool reject) : JsonConverter<WireContractFixtureState>
{
    /// <inheritdoc/>
    public override WireContractFixtureState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetString() switch
        {
            "ready" when !reject => WireContractFixtureState.Future,
            "future" => WireContractFixtureState.Future,
            _ => throw new JsonException("Unsupported fixture token."),
        };

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, WireContractFixtureState value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            WireContractFixtureState.Ready => "ready",
            WireContractFixtureState.Future => "future",
            _ => throw new JsonException("Unsupported fixture value."),
        });
}
