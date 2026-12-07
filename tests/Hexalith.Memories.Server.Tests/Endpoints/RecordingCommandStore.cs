// <copyright file="RecordingCommandStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using System.Collections.Concurrent;

using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.EventStoreIntegration;

/// <summary>
/// Configurable in-process <see cref="IMemoriesCommandStore"/> test double that records every submission
/// and delegates default idempotent acceptance to <see cref="InMemoryMemoriesCommandStore"/>.
/// </summary>
internal sealed class RecordingCommandStore : IMemoriesCommandStore
{
    private readonly InMemoryMemoriesCommandStore _inner = new();
    private readonly ConcurrentQueue<(string TenantId, object Command, string ActorId, string MessageId, string? IdempotencyKey)> _submissions = new();

    /// <summary>Gets or sets an optional custom handler invoked for <see cref="AcceptIdempotentAsync{TCommand}"/>.</summary>
    internal Func<string, object, string, string, string?, CancellationToken, Task<CommandAcceptanceResult>>? Handler { get; set; }

    /// <summary>Gets the recorded submissions in arrival order.</summary>
    internal IReadOnlyList<(string TenantId, object Command, string ActorId, string MessageId, string? IdempotencyKey)> Submissions
        => _submissions.ToArray();

    /// <summary>Gets the total number of calls received.</summary>
    internal int CallCount => _submissions.Count;

    /// <summary>Gets the count of distinct mutations accepted by the default in-memory store.</summary>
    internal int MutationCount => _inner.MutationCount;

    /// <inheritdoc/>
    public Task<string> AcceptAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        _submissions.Enqueue((tenantId, command, actorId, string.Empty, null));
        return _inner.AcceptAsync(tenantId, command, actorId, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<CommandAcceptanceResult> AcceptIdempotentAsync<TCommand>(
        string tenantId,
        TCommand command,
        string actorId,
        string messageId,
        string? idempotencyKey,
        CancellationToken cancellationToken)
        where TCommand : IMemoriesCommandContract
    {
        _submissions.Enqueue((tenantId, command, actorId, messageId, idempotencyKey));
        Func<string, object, string, string, string?, CancellationToken, Task<CommandAcceptanceResult>>? handler = Handler;
        return handler is not null
            ? handler(tenantId, command, actorId, messageId, idempotencyKey, cancellationToken)
            : _inner.AcceptIdempotentAsync(tenantId, command, actorId, messageId, idempotencyKey, cancellationToken);
    }
}
