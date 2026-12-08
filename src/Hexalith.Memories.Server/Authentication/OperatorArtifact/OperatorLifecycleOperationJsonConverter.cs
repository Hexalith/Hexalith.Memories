// <copyright file="OperatorLifecycleOperationJsonConverter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Strict JSON converter for <see cref="OperatorLifecycleOperation"/> that accepts only exact
/// <see cref="StringComparer.Ordinal"/> enum member names as JSON strings, rejecting numeric
/// encodings, case folding, surrounding whitespace, and comma-delimited bitwise-OR combinations.
/// </summary>
internal sealed class OperatorLifecycleOperationJsonConverter : JsonConverter<OperatorLifecycleOperation>
{
    private static readonly FrozenDictionary<string, OperatorLifecycleOperation> NameToValue =
        Enum.GetValues<OperatorLifecycleOperation>()
            .ToFrozenDictionary(static value => value.ToString(), static value => value, StringComparer.Ordinal);

    private static readonly FrozenDictionary<OperatorLifecycleOperation, string> ValueToName =
        Enum.GetValues<OperatorLifecycleOperation>()
            .ToFrozenDictionary(static value => value, static value => value.ToString());

    /// <inheritdoc />
    public override OperatorLifecycleOperation Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("OperatorLifecycleOperation must be a JSON string.");
        }

        string? token = reader.GetString();
        if (token is null || !NameToValue.TryGetValue(token, out OperatorLifecycleOperation parsed))
        {
            throw new JsonException("OperatorLifecycleOperation must match an exact closed enum member name.");
        }

        return parsed;
    }

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        OperatorLifecycleOperation value,
        JsonSerializerOptions options)
    {
        if (!ValueToName.TryGetValue(value, out string? name))
        {
            throw new JsonException("OperatorLifecycleOperation value is not a defined closed enum member.");
        }

        writer.WriteStringValue(name);
    }
}
