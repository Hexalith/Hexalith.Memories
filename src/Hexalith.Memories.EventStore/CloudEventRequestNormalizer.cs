// <copyright file="CloudEventRequestNormalizer.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

using System.Buffers;
using System.Text.Json;

using Microsoft.AspNetCore.Http;

/// <summary>Normalizes incoming subscription request bodies so the ingestion service always sees a
/// CloudEvents-shaped envelope. Dapr's middleware can deliver either the full structured envelope or the
/// unwrapped <c>data</c> payload plus <c>ce-*</c> headers; this helper rehydrates the latter into the former.</summary>
internal static class CloudEventRequestNormalizer
{
    internal static JsonElement Normalize(JsonElement requestBody, IHeaderDictionary headers, JsonElement? capturedEnvelope = null)
    {
        ArgumentNullException.ThrowIfNull(headers);

        JsonElement envelope = NormalizeBody(requestBody, headers, capturedEnvelope);
        if (!headers.TryGetValue("ce-tenantid", out var declarations))
        {
            return envelope;
        }

        if (declarations.Count != 1
            || declarations[0] is not { } binaryTenant
            || !CloudEventEnvelopeParser.IsWellFormedTenantDeclaration(binaryTenant)
            || !CloudEventEnvelopeParser.TryReadTenantDeclaration(envelope, out string? structuredTenant)
            || envelope.ValueKind != JsonValueKind.Object
            || (structuredTenant is not null && !string.Equals(structuredTenant, binaryTenant, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("invalid-tenant-declaration");
        }

        if (structuredTenant is not null)
        {
            return envelope;
        }

        var bytes = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            writer.WriteStartObject();
            foreach (JsonProperty property in envelope.EnumerateObject())
            {
                property.WriteTo(writer);
            }

            writer.WriteString("tenantid", binaryTenant);
            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(bytes.WrittenMemory);
        return document.RootElement.Clone();
    }

    private static JsonElement NormalizeBody(
        JsonElement requestBody, IHeaderDictionary headers, JsonElement? capturedEnvelope)
    {
        // The captured structured request remains the outer envelope even if its data
        // payload also has id, source, type and data properties.
        if (capturedEnvelope is { } originalEnvelope)
        {
            return originalEnvelope;
        }

        if (!HasRequiredCloudEventHeaders(headers))
        {
            return requestBody;
        }

        string? subject = GetOptionalHeader(headers, "ce-subject");
        string? time = GetOptionalHeader(headers, "ce-time");
        string? dataContentType = GetOptionalHeader(headers, "ce-datacontenttype");

        NormalizedCloudEventEnvelope envelope = new(
            headers["ce-id"].ToString(),
            headers["ce-source"].ToString(),
            headers["ce-type"].ToString(),
            requestBody.Clone(),
            subject,
            time,
            dataContentType);

        return JsonSerializer.SerializeToElement(
            envelope,
            EventStoreJsonContext.Default.NormalizedCloudEventEnvelope);
    }

    private static bool HasRequiredCloudEventHeaders(IHeaderDictionary headers)
        => headers.ContainsKey("ce-id")
        && headers.ContainsKey("ce-source")
        && headers.ContainsKey("ce-type");

    private static string? GetOptionalHeader(IHeaderDictionary headers, string name)
    {
        string value = headers[name].ToString();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
