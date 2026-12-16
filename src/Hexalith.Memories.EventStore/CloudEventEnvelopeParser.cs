// <copyright file="CloudEventEnvelopeParser.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

using System.Text.Json;

/// <summary>Parses a raw CloudEvents 1.0 JSON envelope into a <see cref="CloudEventEnvelope"/>.
/// Validates required fields (<c>id</c>, <c>source</c>, <c>type</c>, <c>data</c>) and throws
/// <see cref="InvalidOperationException"/> with the canonical <c>cloudevent.&lt;field&gt; missing</c> message
/// so the controller can translate the failure to a typed 400 response (AC #6, #8).</summary>
internal static class CloudEventEnvelopeParser
{
    /// <summary>Parses <paramref name="root"/> as a CloudEvents JSON envelope.</summary>
    /// <param name="root">The root JSON element containing the CloudEvents envelope.</param>
    /// <returns>A <see cref="CloudEventEnvelope"/> populated from <paramref name="root"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a required field is missing or the envelope is not a JSON object.</exception>
    internal static CloudEventEnvelope Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("cloudevent.envelope missing");
        }

        string id = RequiredString(root, "id");
        string source = RequiredString(root, "source");
        string type = RequiredString(root, "type");

        if (!root.TryGetProperty("data", out JsonElement data) || data.ValueKind == JsonValueKind.Null)
        {
            throw new InvalidOperationException("cloudevent.data missing");
        }

        string? subject = OptionalString(root, "subject");
        string? time = OptionalString(root, "time");
        string? dataContentType = OptionalString(root, "datacontenttype");

        return new CloudEventEnvelope(id, source, type, subject, time, dataContentType, data);
    }

    /// <summary>Reads all supported tenant declarations and requires them to agree ordinally.</summary>
    internal static bool TryReadTenantDeclaration(JsonElement root, out string? tenantId)
    {
        tenantId = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return true;
        }

        if (!TryGetUniqueProperty(root, "tenantid", out JsonElement outer)
            || !TryMergeTenantDeclaration(outer, ref tenantId)
            || !TryGetUniqueProperty(root, "data", out JsonElement data))
        {
            return false;
        }

        if (root.TryGetProperty("type", out JsonElement type) && type.ValueKind == JsonValueKind.String
            && CuratedSearchIndexEventTypes.IsCuratedType(type.GetString()))
        {
            return data.ValueKind == JsonValueKind.Object
                && TryGetUniqueProperty(data, "tenantId", out JsonElement curated)
                && curated.ValueKind != JsonValueKind.Undefined
                && TryMergeTenantDeclaration(curated, ref tenantId);
        }

        // Native EventStore publications carry a payload beside either structured metadata
        // or the flattened metadata in current EventStore Server publications.
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("payload", out _))
        {
            return true;
        }

        if (!TryGetUniqueProperty(data, "metadata", out JsonElement metadata))
        {
            return false;
        }

        if (metadata.ValueKind != JsonValueKind.Undefined
            && (metadata.ValueKind != JsonValueKind.Object
                || !TryGetUniqueProperty(metadata, "tenantId", out JsonElement native)
                || !TryMergeTenantDeclaration(native, ref tenantId)))
        {
            return false;
        }

        return !data.TryGetProperty("eventTypeName", out _)
            || (TryGetUniqueProperty(data, "tenantId", out JsonElement flattened)
                && TryMergeTenantDeclaration(flattened, ref tenantId));
    }

    /// <summary>Checks the syntax of a declared tenant identifier without normalizing its value.</summary>
    internal static bool IsWellFormedTenantDeclaration(string? value)
        => value is { Length: > 0 and <= 128 }
            && value.All(static character => char.IsAsciiLetterOrDigit(character) || character == '-');

    private static bool TryMergeTenantDeclaration(JsonElement value, ref string? tenantId)
    {
        if (value.ValueKind == JsonValueKind.Undefined)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.String
            || value.GetString() is not { } declaration
            || !IsWellFormedTenantDeclaration(declaration)
            || (tenantId is not null && !string.Equals(tenantId, declaration, StringComparison.Ordinal)))
        {
            return false;
        }

        tenantId = declaration;
        return true;
    }

    private static bool TryGetUniqueProperty(JsonElement element, string name, out JsonElement value)
    {
        value = default;
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!string.Equals(name, property.Name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (value.ValueKind != JsonValueKind.Undefined || !property.NameEquals(name))
            {
                return false;
            }

            value = property.Value;
        }

        return true;
    }

    private static string RequiredString(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out JsonElement element) || element.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException($"cloudevent.{property} missing");
        }

        string? value = element.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"cloudevent.{property} missing");
        }

        return value;
    }

    private static string? OptionalString(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out JsonElement element) || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? value = element.GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
