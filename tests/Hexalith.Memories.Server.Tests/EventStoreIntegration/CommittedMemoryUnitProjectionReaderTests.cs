// <copyright file="CommittedMemoryUnitProjectionReaderTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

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

    /// <summary>A non-aggregate endpoint cannot authorize ordinary unit erasure.</summary>
    [Fact]
    public async Task GraphReferenceRequiresIndependentProofAndNeverSubstitutesForAStream()
    {
        var reader = new CommittedMemoryUnitProjectionReader(_source, _actorFactory);
        CommittedMemoryUnitProjectionReader.IsGraphReference(_command.TenantId, "batch:2026").ShouldBeTrue();
        CommittedMemoryUnitProjectionReader.IsGraphReference(_command.TenantId, "batch-2026").ShouldBeFalse();
        (await reader.AllowsErasureAsync(_command.TenantId, _command.CaseId, "batch:2026", TestContext.Current.CancellationToken))
            .ShouldBeFalse();
        _source.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task PendingReadbackProtectsCommittedOwnerUntilLegitimateResume()
    {
        var token = TestContext.Current.CancellationToken;
        Setup(null, null);
        var reader = new CommittedMemoryUnitProjectionReader(_source, _actorFactory);
        (await reader.ReadAsync(_command, Operation, "original", token)).Revision.ShouldBeNull();
        (await reader.AllowsErasureAsync(_command.TenantId, "foreign", _command.MemoryUnitId, token)).ShouldBeFalse();
        Setup(Stream(Event(_accepted, 1, Operation) with { UserId = "original" },
            Event(new MemoryUnitIngestionConflictRejectionEvent(_command.TenantId, "foreign", _command.MemoryUnitId,
                "ingestion-identity-conflict"), 2, "later")), new TenantProjectionPair(1, 1));
        (await reader.AllowsErasureAsync(_command.TenantId, "foreign", _command.MemoryUnitId, token)).ShouldBeFalse();
        (await reader.AllowsErasureAsync(_command.TenantId, _command.CaseId, _command.MemoryUnitId, token)).ShouldBeTrue();
        (await reader.ReadAsync(_command, Operation, "original", token)).Revision.ShouldBe(new ProjectionRevision(1, 1, 1));
    }

    [Theory]
    [InlineData(503, null, false)]
    [InlineData(404, null, false)]
    [InlineData(403, "missing-stream", false)]
    [InlineData(404, "missing-stream", true)]
    public async Task OnlyBoundMissingStreamEvidenceAllowsPureReferences(int status, string? reason, bool allowed)
    {
        Setup(null, null);
        var token = TestContext.Current.CancellationToken;
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var reader = new CommittedMemoryUnitProjectionReader(_source, _actorFactory, gateway);
        var request = new StreamReadRequest(_identity.TenantId, _identity.Domain, _identity.AggregateId, ToSequence: 0, PageSize: 1);
        gateway.ReadWorkloadStreamAsync(request, token).Returns(Task.FromException<StreamReadPage>(
            new EventStoreGatewayException(status, "test", reasonCode: reason)));
        (await reader.AllowsErasureAsync(_command.TenantId, "foreign", _command.MemoryUnitId, token)).ShouldBe(allowed);
        await gateway.Received(1).ReadWorkloadStreamAsync(request, token);
    }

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
    [InlineData("proof-tenant")]
    [InlineData("proof-domain")]
    [InlineData("proof-aggregate")]
    [InlineData("proof-head")]
    [InlineData("proof-floor")]
    [InlineData("proof-erased")]
    [InlineData("head-message")]
    [InlineData("unknown")]
    [InlineData("foreign-rejection")]
    [InlineData("principal")]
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
            "proof-tenant" => stream with { NativeProof = stream.NativeProof! with { TenantId = "other" } },
            "proof-domain" => stream with { NativeProof = stream.NativeProof! with { Domain = "other" } },
            "proof-aggregate" => stream with { NativeProof = stream.NativeProof! with { AggregateId = "other" } },
            "proof-head" => stream with { NativeProof = stream.NativeProof! with { HeadSequence = 2 } },
            "proof-floor" => stream with { NativeProof = stream.NativeProof! with { RetainedFloor = 2 } },
            "proof-erased" => stream with { NativeProof = stream.NativeProof! with { Erased = true } },
            "head-message" => stream with { NativeProof = stream.NativeProof! with { HeadMessageId = "foreign" } },
            "unknown" => Stream(accepted, Event(_accepted, 2, "later") with { EventTypeName = "Other" }),
            "principal" => Stream(accepted with { UserId = "other" }),
            "foreign-rejection" => Stream(accepted, Event(new MemoryUnitIngestionConflictRejectionEvent(
                "foreign", _command.CaseId, _command.MemoryUnitId, "later"), 2, "later")),
            "gap" => Stream(accepted with { SequenceNumber = 2 }),
            "operation" => Stream(accepted with { CorrelationId = "other" }),
            "case" => Stream(Event(_accepted with { CaseId = "case-2" }, 1, Operation)),
            "payload" => Stream(Event(_accepted with { PayloadByteLength = 123 }, 1, Operation)),
            "json" => Stream(accepted with { Payload = [0] }),
            _ => Stream(accepted, accepted with { SequenceNumber = 2 }),
        };
        Setup(input, new TenantProjectionPair(3, 5));

        var proof = await new CommittedMemoryUnitProjectionReader(_source, _actorFactory)
            .ReadAsync(_command, Operation, "owner", TestContext.Current.CancellationToken);
        proof.Revision.ShouldBeNull();
        proof.Refused.ShouldBe(invalid is "operation" or "case" or "payload" or "principal");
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
            .ReadAsync(_command, Operation, actorId, TestContext.Current.CancellationToken);

        (await ReadAsync("original-principal")).ShouldBe(deleted || caseDeleted ? null : new ProjectionRevision(1, 3, 5));
        bool eligible = actorId == "original-principal" && !deleted && !caseDeleted;
        refused.ShouldBe(!eligible);
        revision.ShouldBe(eligible ? new ProjectionRevision(1, 3, 5) : null);
    }

    [Theory]
    [InlineData("format")]
    [InlineData("version")]
    [InlineData("position")]
    [InlineData("payload")]
    [InlineData("tenant")]
    [InlineData("case")]
    public async Task InvalidCaseCreationPreventsBothProofPaths(string fault)
    {
        Setup(Stream(Event(_accepted, 1, Operation) with { UserId = "owner" }), new TenantProjectionPair(3, 5));
        var identity = new AggregateIdentity(_command.TenantId, MemoriesDomain.Cases, _command.CaseId);
        var creation = new CaseCreatedEvent(_command.TenantId, _command.CaseId, "A case", null, _now);
        StreamReadEvent first = Event(creation, 1, "create");
        StreamReadEvent[] events = fault switch
        {
            "format" => [first with { SerializationFormat = "binary" }],
            "version" => [first with { PayloadVersion = 2 }],
            "position" => [first with { EventTypeName = "Other" }, first with { SequenceNumber = 2 }],
            "payload" => [first with { Payload = [0] }],
            "tenant" => [Event(creation with { TenantId = "foreign" }, 1, "create")],
            _ => [Event(creation with { CaseId = "foreign" }, 1, "create")],
        };
        _source.ReadAsync(identity, Arg.Any<CancellationToken>()).Returns(new AuthoritativeStreamReadResult(Stream(identity, events), null));
        (await ReadAsync()).ShouldBeNull();
        var result = await new CommittedMemoryUnitProjectionReader(_source, _actorFactory)
            .ReadAsync(_command, Operation, "owner", TestContext.Current.CancellationToken);
        result.Revision.ShouldBeNull();
        result.Refused.ShouldBeTrue();
        await _actor.DidNotReceive().GetProjectionPairAsync(Arg.Any<CancellationToken>());
    }

    private static StreamReadEvent Event(object payload, long sequence, string operation)
        => new(sequence, payload.GetType().FullName!, JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web),
            "json", 1, $"event-{sequence}", operation, null, _now, "owner");

    private static AuthoritativeEventStream Stream(params StreamReadEvent[] events) => Stream(_identity, events);

    private static AuthoritativeEventStream Stream(AggregateIdentity identity, StreamReadEvent[] events)
        => new(identity, events.Length, _now, events, "observation")
        {
            NativeProof = new(1, identity.TenantId, identity.Domain, identity.AggregateId, "incarnation",
                events.Length, events[^1].MessageId, "digest", 1, false),
        };

    private void Setup(AuthoritativeEventStream? stream, TenantProjectionPair? pair)
    {
        var caseIdentity = new AggregateIdentity(_command.TenantId, MemoriesDomain.Cases, _command.CaseId);
        StreamReadEvent created = Event(new CaseCreatedEvent(_command.TenantId, _command.CaseId, "A case", null, _now), 1, "create");
        _source.ReadAsync(caseIdentity, Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(Stream(caseIdentity, [created]), null));
        _source.ReadAsync(_identity, Arg.Any<CancellationToken>())
            .Returns(new AuthoritativeStreamReadResult(stream, stream is null ? "unavailable" : null));
        _actorFactory.CreateActorProxy<ITenantConfigurationActor>(
            Arg.Is<ActorId>(id => id.GetId() == _command.TenantId), nameof(TenantConfigurationActor)).Returns(_actor);
        _actor.GetProjectionPairAsync(Arg.Any<CancellationToken>()).Returns(pair);
    }

    private async Task<ProjectionRevision?> ReadAsync(string actor = "owner")
        => (await new CommittedMemoryUnitProjectionReader(_source, _actorFactory)
            .ReadAsync(_command, Operation, actor, TestContext.Current.CancellationToken)).Revision;
}
