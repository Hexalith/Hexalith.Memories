// <copyright file="TenantGrantAmendedEvent.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Events;

using Hexalith.Memories.EventStore.Domain.Commands;

/// <summary>The committed decision also serves as its exact lifecycle receipt.</summary>
/// <param name="Amendment">The authorized delta, prior membership and revision.</param>
/// <param name="Revision">The new grant revision.</param>
/// <param name="AppIds">The complete resulting membership.</param>
public sealed record TenantGrantAmendedEvent(
    AmendTenantGrantCommand Amendment,
    long Revision,
    IReadOnlyList<string> AppIds) : IMemoriesEventPayload
{
    /// <summary>Verifies the full decision and independently recomputes its result.</summary>
    public bool Confirms(AmendTenantGrantCommand command)
        // The current authority may have advanced while this committed event awaited projection.
        => command.IsValid() && Amendment is { OperatorArtifactRevision: > 0 }
            && Amendment.OperatorArtifactRevision <= command.OperatorArtifactRevision
            && command.Matches(Amendment with { OperatorArtifactRevision = command.OperatorArtifactRevision })
            && Revision == command.Change.ExpectedRevision + 1
            && TenantProvisioningGrant.Matches(command.ResultingAppIds(), AppIds);
}
