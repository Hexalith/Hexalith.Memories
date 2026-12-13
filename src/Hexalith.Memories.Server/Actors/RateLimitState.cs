// <copyright file="RateLimitState.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using System.Runtime.Serialization;
using System.Text.Json.Serialization;

/// <summary>State for the per-tenant embedding rate limiter.</summary>
/// <param name="Remaining">The number of requests remaining in the current window.</param>
/// <param name="WindowStart">The start time of the current rate limit window.</param>
/// <param name="CeilingPerMinute">The maximum requests allowed per minute.</param>
[DataContract]
public sealed record RateLimitState(
    [property: DataMember(Name = "Remaining"), JsonPropertyName("remaining")] int Remaining,
    [property: DataMember(Name = "WindowStart"), JsonPropertyName("windowStart")] DateTime WindowStart,
    [property: DataMember(Name = "CeilingPerMinute"), JsonPropertyName("ceilingPerMinute")] int CeilingPerMinute)
{
    /// <summary>Gets the persisted provider deadline, independent of the ordinary quota window.</summary>
    [DataMember(Name = "ProviderNotBeforeUtc", EmitDefaultValue = false)]
    [JsonPropertyName("providerNotBeforeUtc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ProviderNotBeforeUtc { get; init; }
}
