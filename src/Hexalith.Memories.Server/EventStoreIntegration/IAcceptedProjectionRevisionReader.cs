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
    /// <summary>Returns the committed revision and active pair when both can be verified.</summary>
    /// <param name="command">The exact accepted ingestion command.</param>
    /// <param name="operationId">The confirmed command correlation.</param>
    /// <param name="cancellationToken">Cancels proof capture.</param>
    /// <returns>The verified revision, or null if either authority is missing.</returns>
    Task<ProjectionRevision?> ReadAsync(AcceptMemoryUnitIngestionCommand command, string operationId, CancellationToken cancellationToken);
}
