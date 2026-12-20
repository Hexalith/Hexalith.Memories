// <copyright file="WorkAdmissionInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>References a unit owned by an already authorized workflow.</summary>
/// <param name="TenantId">The initiating workflow's trusted tenant.</param>
/// <param name="WorkId">The unit execution's stable identity.</param>
/// <param name="Kind">Its admission class.</param>
/// <param name="Existing">The previously confirmed reservation for a durable capacity poll.</param>
internal sealed record WorkAdmissionInput(string TenantId, string WorkId, WorkKind Kind, WorkReservation? Existing = null)
{
    /// <summary>Gets the scheduler-issued fence from the durable workflow input, when present.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? AdmissionFence { get; init; }
}
