// <copyright file="CommittedMemoryUnitProjectionReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Client.Gateway;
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
    IAuthoritativeEventStreamReader source, IActorProxyFactory actorProxyFactory,
    IEventStoreGatewayClient? gateway = null) : IAcceptedProjectionRevisionReader
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
    };

    /// <inheritdoc/>
    public async Task<ProjectionRevision?> ReadAsync(
        AcceptMemoryUnitIngestionCommand command, string operationId, CancellationToken cancellationToken)
        => (await ReadCoreAsync(command, operationId, actorId: null, cancellationToken).ConfigureAwait(false)).Revision;

    /// <inheritdoc/>
    public Task<(ProjectionRevision? Revision, bool Refused)> ReadForResumeAsync(
        AcceptMemoryUnitIngestionCommand command, string operationId, string actorId, CancellationToken cancellationToken)
        => ReadCoreAsync(command, operationId, actorId, cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> AllowsErasureAsync(string tenant, string caseId, string unit, CancellationToken token)
    {
        var identity = new AggregateIdentity(tenant, MemoriesDomain.MemoryUnits, unit);
        AuthoritativeEventStream? stream = await ReadVerifiedStreamAsync(identity, token, allowEmpty: true).ConfigureAwait(false);
        if (stream is null)
        {
            // A never-created stream has no native anchor. Only the exact bound
            // metadata request's missing-stream response proves absence. No event
            // returned on the compatibility route may establish ownership.
            if (gateway is null) { return false; }
            try
            {
                await gateway.ReadWorkloadStreamAsync(
                    new StreamReadRequest(tenant, identity.Domain, unit, ToSequence: 0, PageSize: 1), token).ConfigureAwait(false);
                return false;
            }
            catch (EventStoreGatewayException error)
            {
                token.ThrowIfCancellationRequested();
                return error.StatusCode == 404 && error.ReasonCode == StreamReplayReasonCodes.MissingStream
                    && (error.TenantId is null || error.TenantId == tenant);
            }
        }

        bool created = false;
        bool deleted = false;
        try
        {
            foreach (StreamReadEvent item in stream.Events)
            {
                token.ThrowIfCancellationRequested();
                if (IsEvent<MemoryUnitIngestionConflictRejectionEvent>(item)) { continue; }
                if (item.SerializationFormat != "json" || item.PayloadVersion is not (null or 1) || deleted) { return false; }
                if (IsEvent<MemoryUnitDeletionRequestedEvent>(item))
                {
                    var deletion = JsonSerializer.Deserialize<MemoryUnitDeletionRequestedEvent>(item.Payload, _json);
                    if (deletion?.TenantId != tenant || deletion.MemoryUnitId != unit || deletion.CaseId != caseId) { return false; }
                    deleted = true;
                    continue;
                }

                if (created) { return false; }
                if (IsEvent<MemoryUnitIngestionAcceptedEvent>(item))
                {
                    var accepted = JsonSerializer.Deserialize<MemoryUnitIngestionAcceptedEvent>(item.Payload, _json);
                    if (accepted?.TenantId != tenant || accepted.MemoryUnitId != unit || accepted.CaseId != caseId) { return false; }
                }
                else if (IsEvent<AnnotationRequestedEvent>(item))
                {
                    var annotation = JsonSerializer.Deserialize<AnnotationRequestedEvent>(item.Payload, _json);
                    if (annotation?.TenantId != tenant || annotation.AnnotationMemoryUnitId != unit || annotation.CaseId != caseId) { return false; }
                }
                else { return false; }
                created = true;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return stream.Head == 0 || created || deleted;
    }

    private async Task<(ProjectionRevision? Revision, bool Refused)> ReadCoreAsync(
        AcceptMemoryUnitIngestionCommand command, string operationId, string? actorId, CancellationToken cancellationToken)
    {
        var identity = new AggregateIdentity(command.TenantId, MemoriesDomain.MemoryUnits, command.MemoryUnitId);
        AuthoritativeEventStream? stream = await ReadVerifiedStreamAsync(identity, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return (null, false);
        }

        (long? sequence, bool refused) = FindAcceptedSequence(stream, command, operationId, actorId, cancellationToken);
        if (sequence is null)
        {
            return (null, refused);
        }

        bool? liveCase = await ReadCaseEligibilityAsync(command, cancellationToken).ConfigureAwait(false);
        if (liveCase != true)
        {
            return (null, liveCase == false);
        }

        ITenantConfigurationActor actor = actorProxyFactory.CreateActorProxy<ITenantConfigurationActor>(
            new ActorId(command.TenantId), nameof(TenantConfigurationActor));
        TenantProjectionPair? pair = await actor.GetProjectionPairAsync(cancellationToken).ConfigureAwait(false);
        return pair is { SchemaGeneration: > 0, EmbeddingConfigurationEpoch: > 0 }
            ? (new(sequence.Value, pair.SchemaGeneration, pair.EmbeddingConfigurationEpoch), false)
            : (null, false);
    }

    private async Task<bool?> ReadCaseEligibilityAsync(AcceptMemoryUnitIngestionCommand command, CancellationToken cancellationToken)
    {
        var identity = new AggregateIdentity(command.TenantId, MemoriesDomain.Cases, command.CaseId);
        AuthoritativeEventStream? stream = await ReadVerifiedStreamAsync(identity, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return null;
        }

        StreamReadEvent first = stream.Events[0];
        if (!IsEvent<CaseCreatedEvent>(first) || first.SerializationFormat != "json" || first.PayloadVersion is not (null or 1)
            || stream.Events.Skip(1).Any(item => IsEvent<CaseCreatedEvent>(item) || IsEvent<CaseDeletionRequestedEvent>(item)))
        {
            return false;
        }

        try
        {
            CaseCreatedEvent? created = JsonSerializer.Deserialize<CaseCreatedEvent>(first.Payload, _json);
            return created?.TenantId == identity.TenantId && created.CaseId == identity.AggregateId;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<AuthoritativeEventStream?> ReadVerifiedStreamAsync(AggregateIdentity identity, CancellationToken cancellationToken, bool allowEmpty = false)
    {
        AuthoritativeStreamReadResult result = await source.ReadAsync(identity, cancellationToken).ConfigureAwait(false);
        if (!result.IsAuthoritative
            || result.Stream is not { NativeProof: { Erased: false, RetainedFloor: 1 } proof } stream
            || stream.Identity != identity || proof.TenantId != identity.TenantId || proof.Domain != identity.Domain
            || proof.AggregateId != identity.AggregateId || stream.Head != proof.HeadSequence
            || (!allowEmpty && stream.Head == 0) || stream.Head != stream.Events.Count)
        {
            return null;
        }

        for (int index = 0; index < stream.Events.Count; index++)
        {
            if (stream.Events[index].SequenceNumber != index + 1L)
            {
                return null;
            }
        }

        return stream;
    }

    private static bool IsEvent<TEvent>(StreamReadEvent item)
        => item.EventTypeName == typeof(TEvent).FullName || item.EventTypeName == typeof(TEvent).Name;

    private static (long? Sequence, bool Refused) FindAcceptedSequence(
        AuthoritativeEventStream stream, AcceptMemoryUnitIngestionCommand command, string operationId, string? actorId, CancellationToken cancellationToken)
    {
        var expected = (MemoryUnitIngestionAcceptedEvent)MemoryUnitAggregate.Handle(command, state: null).Events[0];
        StreamReadEvent? accepted = null;
        bool deleted = false;
        for (int index = 0; index < stream.Events.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StreamReadEvent item = stream.Events[index];
            deleted |= IsEvent<MemoryUnitDeletionRequestedEvent>(item);

            if (!IsEvent<MemoryUnitIngestionAcceptedEvent>(item))
            {
                continue;
            }

            if (accepted is not null || item.SerializationFormat != "json" || item.PayloadVersion is not (null or 1))
            {
                return (null, false);
            }

            accepted = item;
        }

        if (accepted is null)
        {
            return (null, false);
        }

        try
        {
            MemoryUnitIngestionAcceptedEvent? actual = JsonSerializer.Deserialize<MemoryUnitIngestionAcceptedEvent>(accepted.Payload, _json);
            if (actual is null)
            {
                return (null, false);
            }

            if (accepted.CorrelationId != operationId || actual != expected
                || deleted || (actorId is not null && accepted.UserId != actorId))
            {
                return (null, true);
            }
        }
        catch (JsonException)
        {
            return (null, false);
        }

        return (accepted.SequenceNumber, false);
    }
}
