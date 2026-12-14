// <copyright file="IMemoriesCommandStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;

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

    /// <summary>Commits one authenticated grant amendment and returns a verified receipt or null for explicit refusal. Unverified results throw.</summary>
    Task<TenantGrantAmendedEvent?> CommitGrantAmendmentAsync(
        AmendTenantGrantCommand command, CancellationToken cancellationToken)
        => throw new NotSupportedException();

    /// <summary>Commits a bound tenant lifecycle command.</summary>
    /// <returns>The authoritative receipt, or null for a definitive refusal.</returns>
    /// <remarks>An uncertain commit throws so the same workflow can reconcile the authoritative outcome.</remarks>
    Task<TenantProvisioningReceipt?> CommitTenantLifecycleAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
        => Task.FromResult<TenantProvisioningReceipt?>(null);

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
    Task<CommandAcceptanceResult> AcceptIdempotentAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        string messageId,
        string? idempotencyKey,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
        => throw new NotSupportedException(
            $"{GetType().Name} does not implement idempotent EventStore command acceptance.");
}
