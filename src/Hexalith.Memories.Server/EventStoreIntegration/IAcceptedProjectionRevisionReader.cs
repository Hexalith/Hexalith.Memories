// <copyright file="IAcceptedProjectionRevisionReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Commands;

/// <summary>Captures a projection revision after EventStore confirms an exact ingestion intent.</summary>
internal interface IAcceptedProjectionRevisionReader
{
    /// <summary>Checks committed scope independently of Redis issuance, including before scheduling.</summary>
    Task<bool> AllowsErasureAsync(string tenant, string caseId, string unit, CancellationToken token);

    /// <summary>Returns the committed revision and active pair when both can be verified.</summary>
    /// <param name="command">The exact accepted ingestion command.</param>
    /// <param name="operationId">The confirmed command correlation.</param>
    /// <param name="cancellationToken">Cancels proof capture.</param>
    /// <returns>The verified revision, or null if either authority is missing.</returns>
    Task<ProjectionRevision?> ReadAsync(AcceptMemoryUnitIngestionCommand command, string operationId, CancellationToken cancellationToken);

    /// <summary>Verifies the original principal and the current eligibility of the committed ingestion.</summary>
    /// <param name="command">The reconstructed ingestion command.</param>
    /// <param name="operationId">The original command correlation.</param>
    /// <param name="actorId">The currently authenticated principal's EventStore actor identifier.</param>
    /// <param name="cancellationToken">Cancels proof capture.</param>
    /// <returns>The verified revision, or whether the committed stream definitively refuses the request.</returns>
    Task<(ProjectionRevision? Revision, bool Refused)> ReadForResumeAsync(
        AcceptMemoryUnitIngestionCommand command, string operationId, string actorId, CancellationToken cancellationToken);
}
