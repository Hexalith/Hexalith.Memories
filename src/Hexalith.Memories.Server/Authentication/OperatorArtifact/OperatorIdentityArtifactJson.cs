// <copyright file="OperatorIdentityArtifactJson.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Strict JSON serializer and deserializer for the AD-5 operator identity artifact and its
/// AD-15 single-operator-writer configuration.
/// </summary>
public static class OperatorIdentityArtifactJson
{
    /// <summary>Maximum allowed serialized operator artifact JSON payload length in characters (512 KiB UTF-16 bound).</summary>
    public const int MaxArtifactJsonLength = 524_288;

    /// <summary>Maximum allowed serialized operator writer configuration JSON payload length in characters.</summary>
    public const int MaxWriterConfigJsonLength = 4_096;

    /// <summary>Gets the strict <see cref="JsonSerializerOptions"/> enforcing camelCase, closed string enums, no unmapped fields, and no duplicate properties.</summary>
    public static JsonSerializerOptions SerializerOptions { get; } = CreateStrictOptions();

    /// <summary>Serializes a validated <see cref="OperatorIdentityArtifact"/> using strict AD-5 JSON settings.</summary>
    /// <param name="artifact">The artifact to serialize.</param>
    /// <returns>The serialized JSON string.</returns>
    public static string Serialize(OperatorIdentityArtifact artifact)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        return JsonSerializer.Serialize(artifact, SerializerOptions);
    }

    /// <summary>Serializes an <see cref="OperatorArtifactWriterConfig"/> using strict AD-5 JSON settings.</summary>
    /// <param name="writerConfig">The writer configuration to serialize.</param>
    /// <returns>The serialized JSON string.</returns>
    public static string SerializeWriterConfig(OperatorArtifactWriterConfig writerConfig)
    {
        ArgumentNullException.ThrowIfNull(writerConfig);
        return JsonSerializer.Serialize(writerConfig, SerializerOptions);
    }

    /// <summary>
    /// Attempts to deserialize an <see cref="OperatorIdentityArtifact"/> with fail-closed strict JSON rules.
    /// Never leaks raw JSON or exception messages into diagnostics.
    /// </summary>
    /// <param name="rawJson">The raw serialized artifact JSON.</param>
    /// <param name="artifact">The deserialized artifact on success; otherwise <see langword="null"/>.</param>
    /// <param name="diagnosticCode">The diagnostic code on failure; <see cref="OperatorArtifactDiagnosticCode.None"/> on success.</param>
    /// <param name="sanitizedMessage">A sanitized message on failure; <see langword="null"/> on success.</param>
    /// <returns><see langword="true"/> when deserialization succeeded; otherwise <see langword="false"/>.</returns>
    public static bool TryDeserialize(
        string? rawJson,
        out OperatorIdentityArtifact? artifact,
        out OperatorArtifactDiagnosticCode diagnosticCode,
        out string? sanitizedMessage)
    {
        artifact = null;
        if (string.IsNullOrWhiteSpace(rawJson) || rawJson.Length > MaxArtifactJsonLength)
        {
            diagnosticCode = OperatorArtifactDiagnosticCode.ArtifactMalformed;
            sanitizedMessage = "Operator identity artifact payload is empty, oversized, or malformed.";
            return false;
        }

        try
        {
            OperatorIdentityArtifact? parsed = JsonSerializer.Deserialize<OperatorIdentityArtifact>(rawJson, SerializerOptions);
            if (parsed is null)
            {
                diagnosticCode = OperatorArtifactDiagnosticCode.ArtifactMalformed;
                sanitizedMessage = "Operator identity artifact JSON deserialized to null.";
                return false;
            }

            artifact = parsed;
            diagnosticCode = OperatorArtifactDiagnosticCode.None;
            sanitizedMessage = null;
            return true;
        }
        catch (JsonException)
        {
            diagnosticCode = OperatorArtifactDiagnosticCode.ArtifactMalformed;
            sanitizedMessage = "Operator identity artifact JSON failed strict schema deserialization.";
            return false;
        }
        catch (NotSupportedException)
        {
            diagnosticCode = OperatorArtifactDiagnosticCode.ArtifactMalformed;
            sanitizedMessage = "Operator identity artifact JSON failed strict schema deserialization.";
            return false;
        }
    }

    /// <summary>
    /// Attempts to deserialize the AD-15 single operator writer configuration using strict JSON rules.
    /// </summary>
    /// <param name="rawJson">The raw serialized writer identity JSON.</param>
    /// <param name="writerConfig">The deserialized configuration on success; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when deserialization succeeded; otherwise <see langword="false"/>.</returns>
    public static bool TryDeserializeWriterConfig(string? rawJson, out OperatorArtifactWriterConfig? writerConfig)
    {
        writerConfig = null;
        if (string.IsNullOrWhiteSpace(rawJson) || rawJson.Length > MaxWriterConfigJsonLength)
        {
            return false;
        }

        try
        {
            OperatorArtifactWriterConfig? parsed = JsonSerializer.Deserialize<OperatorArtifactWriterConfig>(rawJson, SerializerOptions);
            if (parsed is null)
            {
                return false;
            }

            writerConfig = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private static JsonSerializerOptions CreateStrictOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false,
            AllowDuplicateProperties = false,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            MaxDepth = 32,
            WriteIndented = false,
        };
        options.Converters.Add(new OperatorLifecycleOperationJsonConverter());
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
