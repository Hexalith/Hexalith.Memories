// <copyright file="NormalizedCloudEventEnvelope.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

using System.Text.Json;

/// <summary>A structured CloudEvent reconstructed from the HTTP binary representation.</summary>
/// <param name="Id">The publisher's CloudEvent identifier.</param>
/// <param name="Source">The event's source metadata.</param>
/// <param name="Type">The CloudEvent type.</param>
/// <param name="Data">The application payload.</param>
/// <param name="Subject">The optional event subject.</param>
/// <param name="Time">The optional event timestamp.</param>
/// <param name="DataContentType">The optional payload content type.</param>
public sealed record NormalizedCloudEventEnvelope(
    string Id,
    string Source,
    string Type,
    JsonElement Data,
    string? Subject,
    string? Time,
    string? DataContentType);
