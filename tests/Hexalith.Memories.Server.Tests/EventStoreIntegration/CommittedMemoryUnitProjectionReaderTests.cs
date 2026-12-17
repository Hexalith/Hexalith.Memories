// <copyright file="CommittedMemoryUnitProjectionReaderTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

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
using Hexalith.Memories.Server.EventStoreIntegration;

using NSubstitute;
using Shouldly;

/// <summary>Verifies exact proof capture from the admitted tenant's native MemoryUnit stream.</summary>
public sealed class CommittedMemoryUnitProjectionReaderTests
{
    private const string Operation = "operation-file";
    private static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;
    private static readonly AcceptMemoryUnitIngestionCommand _command = new(
        "tenant-1", "case-1", "unit-1", "ingest-file", "request-token", "file:///source.txt", SourceType.File, "text/plain",
        "owner@example.test", new string('a', 64), 100, null, null);
    private static readonly AggregateIdentity _identity = new(_command.TenantId, MemoriesDomain.MemoryUnits, _command.MemoryUnitId);
    private static readonly MemoryUnitIngestionAcceptedEvent _accepted =
        (MemoryUnitIngestionAcceptedEvent)MemoryUnitAggregate.Handle(_command, state: null).Events[0];
    private readonly IAuthoritativeEventStreamReader _source = Substitute.For<IAuthoritativeEventStreamReader>();
    private readonly IActorProxyFactory _actorFactory = Substitute.For<IActorProxyFactory>();
    private readonly ITenantConfigurationActor _actor = Substitute.For<ITenantConfigurationActor>();

    [Fact]
    public async Task CapturesMatchingAcceptanceSequenceRatherThanLaterStreamHead()
    {
        Setup(Stream(
            Event(_accepted, 1, Operation),
            Event(new MemoryUnitIngestionConflictRejectionEvent(_command.TenantId, _command.CaseId, _command.MemoryUnitId, "later-revision"), 2, "later")),
            new TenantProjectionPair(3, 5));

        ProjectionRevision? revision = await ReadAsync();

        revision.ShouldBe(new ProjectionRevision(1, 3, 5));
        await _source.Received(1).ReadAsync(_identity, Arg.Any<CancellationToken>());
        await _actor.Received(1).GetProjectionPairAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("tenant")]
    [InlineData("proof")]
    [InlineData("gap")]
    [InlineData("operation")]
    [InlineData("case")]
    [InlineData("payload")]
    [InlineData("json")]
    [InlineData("duplicate")]
    public async Task MissingMismatchedOrAmbiguousAcceptanceNeverResolvesAPair(string invalid)
    {
        StreamReadEvent accepted = Event(_accepted, 1, Operation);
        AuthoritativeEventStream stream = Stream(accepted);
        AuthoritativeEventStream? input = invalid switch
        {
            "unavailable" => null,
            "tenant" => stream with { Identity = new("tenant-2", MemoriesDomain.MemoryUnits, _command.MemoryUnitId) },
            "proof" => stream with { NativeProof = null },
            "gap" => Stream(accepted with { SequenceNumber = 2 }),
            "operation" => Stream(accepted with { CorrelationId = "other" }),
            "case" => Stream(Event(_accepted with { CaseId = "case-2" }, 1, Operation)),
            "payload" => Stream(Event(_accepted with { PayloadByteLength = 123 }, 1, Operation)),
            "json" => Stream(accepted with { Payload = [0] }),
            _ => Stream(accepted, accepted with { SequenceNumber = 2 }),
        };
        Setup(input, new TenantProjectionPair(3, 5));

        (await ReadAsync()).ShouldBeNull();

        _actorFactory.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public async Task ValidEventDoesNotDefaultAnUnavailablePair(int schema, int epoch)
    {
        Setup(Stream(Event(_accepted, 1, Operation)), schema == 0 && epoch == 0 ? null : new TenantProjectionPair(schema, epoch));

        (await ReadAsync()).ShouldBeNull();

        await _actor.Received(1).GetProjectionPairAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("original-principal", false, false)]
    [InlineData("other-principal", false, false)]
    [InlineData("original-principal", true, false)]
    [InlineData("original-principal", false, true)]
    public async Task ResumeMatchesTheCommittedPrincipalAndRefusesDeletedUnitsAndCases(string actorId, bool deleted, bool caseDeleted)
    {
        StreamReadEvent accepted = Event(_accepted, 1, Operation) with { UserId = "original-principal" };
        StreamReadEvent later = deleted
            ? Event(new MemoryUnitDeletionRequestedEvent(_command.TenantId, _command.CaseId, _command.MemoryUnitId, [], _now), 2, "delete")
            : Event(new MemoryUnitIngestionConflictRejectionEvent(_command.TenantId, _command.CaseId, _command.MemoryUnitId, "later"), 2, "later");
        Setup(Stream(accepted, later), new TenantProjectionPair(3, 5));
        var caseIdentity = new AggregateIdentity(_command.TenantId, MemoriesDomain.Cases, _command.CaseId);
        StreamReadEvent created = Event(new CaseCreatedEvent(_command.TenantId, _command.CaseId, "A case", null, _now), 1, "create");
        StreamReadEvent[] caseEvents = caseDeleted
            ? [created, Event(new CaseDeletionRequestedEvent(_command.TenantId, _command.CaseId, [], _now), 2, "delete")]
            : [created];
        _source.ReadAsync(caseIdentity, Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(Stream(caseIdentity, caseEvents), null));

        (ProjectionRevision? revision, bool refused) = await new CommittedMemoryUnitProjectionReader(_source, _actorFactory)
            .ReadForResumeAsync(_command, Operation, actorId, TestContext.Current.CancellationToken);

        bool eligible = actorId == "original-principal" && !deleted && !caseDeleted;
        refused.ShouldBe(!eligible);
        revision.ShouldBe(eligible ? new ProjectionRevision(1, 3, 5) : null);
    }

    private static StreamReadEvent Event(object payload, long sequence, string operation)
        => new(sequence, payload.GetType().FullName!, JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web),
            "json", 1, $"event-{sequence}", operation, null, _now, null);

    private static AuthoritativeEventStream Stream(params StreamReadEvent[] events) => Stream(_identity, events);

    private static AuthoritativeEventStream Stream(AggregateIdentity identity, StreamReadEvent[] events)
        => new(identity, events.Length, _now, events, "observation")
        {
            NativeProof = new(1, identity.TenantId, identity.Domain, identity.AggregateId, "incarnation",
                events.Length, events[^1].MessageId, "digest", 1, false),
        };

    private void Setup(AuthoritativeEventStream? stream, TenantProjectionPair? pair)
    {
        _source.ReadAsync(_identity, Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, stream is null ? "unavailable" : null));
        _actorFactory.CreateActorProxy<ITenantConfigurationActor>(
            Arg.Is<ActorId>(id => id.GetId() == _command.TenantId), nameof(TenantConfigurationActor)).Returns(_actor);
        _actor.GetProjectionPairAsync(Arg.Any<CancellationToken>()).Returns(pair);
    }

    private Task<ProjectionRevision?> ReadAsync()
        => new CommittedMemoryUnitProjectionReader(_source, _actorFactory)
            .ReadAsync(_command, Operation, TestContext.Current.CancellationToken);
}
