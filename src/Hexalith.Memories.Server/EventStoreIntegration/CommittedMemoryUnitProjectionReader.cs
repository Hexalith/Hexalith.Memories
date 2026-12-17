// <copyright file="CommittedMemoryUnitProjectionReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Actors;

/// <summary>Resolves an exact accepted event in a verified native MemoryUnit stream.</summary>
/// <param name="source">The authorized native MemoryUnit reader.</param>
/// <param name="actorProxyFactory">Resolves the tenant configuration actor.</param>
internal sealed class CommittedMemoryUnitProjectionReader(
    IAuthoritativeEventStreamReader source, IActorProxyFactory actorProxyFactory) : IAcceptedProjectionRevisionReader
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
    };

    /// <inheritdoc/>
    public async Task<ProjectionRevision?> ReadAsync(
        AcceptMemoryUnitIngestionCommand command, string operationId, CancellationToken cancellationToken)
    {
        var identity = new AggregateIdentity(command.TenantId, MemoriesDomain.MemoryUnits, command.MemoryUnitId);
        AuthoritativeStreamReadResult result = await source.ReadAsync(identity, cancellationToken).ConfigureAwait(false);
        if (!result.IsAuthoritative
            || result.Stream is not { NativeProof: { Erased: false, RetainedFloor: 1 } proof } stream
            || stream.Identity != identity || proof.TenantId != identity.TenantId || proof.Domain != identity.Domain
            || proof.AggregateId != identity.AggregateId || stream.Head != proof.HeadSequence
            || stream.Head <= 0 || stream.Head != stream.Events.Count)
        {
            return null;
        }

        long? sequence = FindAcceptedSequence(stream, command, operationId, cancellationToken);
        if (sequence is null)
        {
            return null;
        }

        ITenantConfigurationActor actor = actorProxyFactory.CreateActorProxy<ITenantConfigurationActor>(
            new ActorId(command.TenantId), nameof(TenantConfigurationActor));
        TenantProjectionPair? pair = await actor.GetProjectionPairAsync(cancellationToken).ConfigureAwait(false);
        return pair is { SchemaGeneration: > 0, EmbeddingConfigurationEpoch: > 0 }
            ? new(sequence.Value, pair.SchemaGeneration, pair.EmbeddingConfigurationEpoch)
            : null;
    }

    private static long? FindAcceptedSequence(
        AuthoritativeEventStream stream, AcceptMemoryUnitIngestionCommand command, string operationId, CancellationToken cancellationToken)
    {
        var expected = (MemoryUnitIngestionAcceptedEvent)MemoryUnitAggregate.Handle(command, state: null).Events[0];
        long? sequence = null;
        for (int index = 0; index < stream.Events.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StreamReadEvent item = stream.Events[index];
            if (item.SequenceNumber != index + 1L)
            {
                return null;
            }

            if (item.EventTypeName != typeof(MemoryUnitIngestionAcceptedEvent).FullName
                && item.EventTypeName != nameof(MemoryUnitIngestionAcceptedEvent))
            {
                continue;
            }

            if (sequence is not null || item.CorrelationId != operationId
                || item.SerializationFormat != "json" || item.PayloadVersion is not (null or 1))
            {
                return null;
            }

            try
            {
                if (JsonSerializer.Deserialize<MemoryUnitIngestionAcceptedEvent>(item.Payload, _json) != expected)
                {
                    return null;
                }
            }
            catch (JsonException)
            {
                return null;
            }

            sequence = item.SequenceNumber;
        }

        return sequence;
    }
}
