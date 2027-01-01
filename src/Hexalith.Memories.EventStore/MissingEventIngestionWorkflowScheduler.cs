// <copyright file="MissingEventIngestionWorkflowScheduler.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore;

using Hexalith.Memories.Contracts.V1;

/// <summary>Placeholder workflow scheduler used until the host supplies an authenticated adapter.</summary>
internal sealed class MissingEventIngestionWorkflowScheduler : IEventIngestionWorkflowScheduler
{
    public Task<string> ScheduleAsync(string instanceId, IngestionInput input, CancellationToken cancellationToken)
        => Task.FromException<string>(new InvalidOperationException(
            "EventStore integration requires an authenticated IEventIngestionWorkflowScheduler. "
            + "Register one by calling AddMemoriesEventStoreIntegration(..., builder => builder.AddWorkflowScheduler<TImplementation>())."));
}
