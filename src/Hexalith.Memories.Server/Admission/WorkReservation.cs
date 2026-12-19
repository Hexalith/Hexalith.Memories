// <copyright file="WorkReservation.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

using System.Runtime.Serialization;
using System.Text.Json.Serialization;

/// <summary>Tenant-partitioned work reference with an opaque fence to the deployment quota.</summary>
/// <param name="WorkId">Stable unit identity at the tenant owner.</param>
/// <param name="Fence">Unrelated deployment reservation token.</param>
/// <param name="Kind">Server-assigned class.</param>
/// <param name="WorkflowId">Observed workflow instance or null for request-bound work.</param>
/// <param name="QueuedAt">Time the pending handoff was first persisted.</param>
/// <param name="Running">Whether this unit holds capacity to perform work.</param>
/// <param name="Releasing">Whether a proven terminal release is in progress.</param>
/// <param name="StartedAt">When the tenant observed running capacity, if acquired.</param>
/// <param name="InteractiveDeadline">Latest instant an unconfirmed deployment offer may acquire new capacity.</param>
[DataContract(Name = "wr")]
public sealed record WorkReservation(
    [property: DataMember(Name = "id"), JsonPropertyName("id")] string WorkId,
    [property: DataMember(Name = "f"), JsonPropertyName("f")] string Fence,
    [property: DataMember(Name = "k"), JsonPropertyName("k")] WorkKind Kind,
    [property: DataMember(Name = "wf"), JsonPropertyName("wf"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? WorkflowId,
    [property: DataMember(Name = "q"), JsonPropertyName("q")] DateTimeOffset QueuedAt,
    [property: DataMember(Name = "rn"), JsonPropertyName("rn"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Running = false,
    [property: DataMember(Name = "rl"), JsonPropertyName("rl"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Releasing = false,
    [property: DataMember(Name = "s"), JsonPropertyName("s"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? StartedAt = null,
    [property: DataMember(Name = "d"), JsonPropertyName("d"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? InteractiveDeadline = null)
{
    /// <summary>Gets whether only the producer that opened this pending admission can have observed its fence.</summary>
    [DataMember(Name = "exclusive"), JsonPropertyName("exclusive"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExclusivePending { get; init; }

    /// <summary>Gets whether the ingestion has only a durable deployment intent, with no producer grant yet.</summary>
    [DataMember(Name = "intent"), JsonPropertyName("intent"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DeploymentPending { get; init; }

    /// <summary>Gets the producer's one-use claim on a pending handoff, independent of the shared deployment fence.</summary>
    [DataMember(Name = "claim"), JsonPropertyName("claim"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PendingClaim { get; init; }

    /// <summary>Gets concurrent claims retained only in the tenant actor's durable snapshot.</summary>
    [DataMember(Name = "claims"), JsonPropertyName("claims"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? AdditionalClaims { get; init; }
}
