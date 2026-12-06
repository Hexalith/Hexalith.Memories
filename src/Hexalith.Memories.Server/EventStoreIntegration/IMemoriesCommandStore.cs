// <copyright file="IMemoriesCommandStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.EventStore.Domain.Commands;

/// <summary>Submits authoritative Memories domain commands to Hexalith.EventStore.</summary>
public interface IMemoriesCommandStore
{
    /// <summary>Accepts a command in EventStore before projection fan-out starts.</summary>
    /// <typeparam name="TCommand">The command contract type.</typeparam>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="command">The domain command payload.</param>
    /// <param name="actorId">The authenticated actor identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The EventStore correlation or operation identifier.</returns>
    Task<string> AcceptAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract;

    /// <summary>
    /// Accepts a command in EventStore with deterministic message identity and optional idempotency key,
    /// returning a typed outcome distinguishing confirmed acceptance, deterministic rejection, and uncertainty.
    /// </summary>
    /// <typeparam name="TCommand">The command contract type.</typeparam>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="command">The domain command payload.</param>
    /// <param name="actorId">The authenticated actor identifier.</param>
    /// <param name="messageId">The deterministic message/operation identifier.</param>
    /// <param name="idempotencyKey">Optional opaque EventStore idempotency key.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The classified acceptance result.</returns>
    async Task<CommandAcceptanceResult> AcceptIdempotentAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        string messageId,
        string? idempotencyKey,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        string acceptedId = await AcceptAsync(tenantId, command, actorId, cancellationToken).ConfigureAwait(false);
        return CommandAcceptanceResult.Accepted(string.IsNullOrWhiteSpace(acceptedId) ? messageId : acceptedId);
    }
}
