// <copyright file="TelemetryHandoff.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

using Hexalith.Memories.AccessTelemetry.Contracts;
using Hexalith.Memories.Contracts.V1.Identifiers;

/// <summary>Immutable obligation accepted after ordinary access ended in Deleting.</summary>
/// <param name="PopulationId">Platform population identity.</param>
/// <param name="TenantId">Issued tenant identifier.</param>
/// <param name="DeletingRevision">Committed deletion revision.</param>
/// <param name="Generation">Fenced lifecycle write generation.</param>
/// <param name="HandoffId">Independent random identifier issued once at handoff.</param>
/// <param name="Retention">Governed period at handoff.</param>
/// <param name="LastExpiryUtc">Latest original expiry across the fenced inventory, or null for zero records.</param>
internal sealed record TelemetryHandoff(
    string PopulationId, string TenantId, long DeletingRevision, long Generation,
    string HandoffId, TimeSpan Retention, DateTimeOffset? LastExpiryUtc)
{
    /// <summary>Checks the persisted binding without deriving a new expiry from current settings.</summary>
    internal bool IsValid()
        => CaseAndMemoryUnitIdentifierValidator.IsValid(PopulationId)
            && TenantIdentifierValidator.IsValid(TenantId)
            && DeletingRevision > 0 && Generation > 0
            && CaseAndMemoryUnitIdentifierValidator.IsValid(HandoffId)
            && HandoffId != PopulationId
            && Retention >= AccessTelemetryOptions.MinimumRetention
            && Retention <= AccessTelemetryOptions.MaximumRetention
            && (LastExpiryUtc is null || (LastExpiryUtc > DateTimeOffset.MinValue && LastExpiryUtc.Value.Offset == TimeSpan.Zero));
}
