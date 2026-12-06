// <copyright file="AggregateCommandHandlerTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests.Domain;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.EventStore.Domain.States;

using Shouldly;

public sealed class AggregateCommandHandlerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 7, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateCase_WhenStateIsEmpty_EmitsCaseCreatedEvent()
    {
        MemoriesDomainResult result = CaseAggregate.Handle(
            new CreateCaseCommand("tenant-1", "case-1", "Case 1", "Description", FixedNow),
            state: null);

        result.IsSuccess.ShouldBeTrue();
        CaseCreatedEvent @event = result.Events.ShouldHaveSingleItem().ShouldBeOfType<CaseCreatedEvent>();
        @event.TenantId.ShouldBe("tenant-1");
        @event.CaseId.ShouldBe("case-1");
        @event.Name.ShouldBe("Case 1");
    }

    [Fact]
    public void CreateCase_WhenStateAlreadyExists_IsNoOp()
    {
        CaseAggregateState state = new();
        state.Apply(new CaseCreatedEvent("tenant-1", "case-1", "Case 1", null, FixedNow));

        MemoriesDomainResult result = CaseAggregate.Handle(
            new CreateCaseCommand("tenant-1", "case-1", "Case 1", null, FixedNow),
            state);

        result.IsNoOp.ShouldBeTrue();
        result.Events.ShouldBeEmpty();
    }

    [Fact]
    public void CreateCase_WhenRequiredInputIsMissing_RejectsCommand()
    {
        Should.Throw<ArgumentException>(() =>
            CaseAggregate.Handle(new CreateCaseCommand("tenant-1", "case-1", string.Empty, null, FixedNow), null));
    }

    [Fact]
    public void RequestAnnotation_WhenStateIsEmpty_EmitsAnnotationRequestedEvent()
    {
        MemoriesDomainResult result = MemoryUnitAggregate.Handle(
            new RequestAnnotationCommand(
                "tenant-1",
                "case-1",
                "annotation-1",
                "target-1",
                "annotation://target-1/annotation-1",
                "Looks relevant",
                "note",
                "user-1",
                FixedNow),
            state: null);

        result.IsSuccess.ShouldBeTrue();
        AnnotationRequestedEvent @event = result.Events.ShouldHaveSingleItem().ShouldBeOfType<AnnotationRequestedEvent>();
        @event.AnnotationMemoryUnitId.ShouldBe("annotation-1");
        @event.TargetMemoryUnitId.ShouldBe("target-1");
        @event.CaseId.ShouldBe("case-1");
    }

    [Fact]
    public void RequestAnnotation_WhenDuplicateAnnotationStateExists_IsNoOp()
    {
        MemoryUnitAggregateState state = new();
        state.Apply(new AnnotationRequestedEvent(
            "tenant-1",
            "case-1",
            "annotation-1",
            "target-1",
            "annotation://target-1/annotation-1",
            "Looks relevant",
            "note",
            "user-1",
            FixedNow));

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(
            new RequestAnnotationCommand(
                "tenant-1",
                "case-1",
                "annotation-1",
                "target-1",
                "annotation://target-1/annotation-1",
                "Looks relevant",
                "note",
                "user-1",
                FixedNow),
            state);

        result.IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public void DeleteMemoryUnit_WhenStateIsNotDeleted_EmitsDeletionRequestedEvent()
    {
        MemoriesDomainResult result = MemoryUnitAggregate.Handle(
            new DeleteMemoryUnitCommand("tenant-1", "case-1", "mu-1", ["annotation-1"], FixedNow),
            state: null);

        MemoryUnitDeletionRequestedEvent @event =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitDeletionRequestedEvent>();
        @event.TenantId.ShouldBe("tenant-1");
        @event.CaseId.ShouldBe("case-1");
        @event.MemoryUnitId.ShouldBe("mu-1");
        @event.AnnotationMemoryUnitIds.ShouldBe(["annotation-1"]);
    }

    [Fact]
    public void DeleteCase_WhenAlreadyDeletionRequested_IsNoOp()
    {
        CaseAggregateState state = new();
        state.Apply(new CaseCreatedEvent("tenant-1", "case-1", "Case 1", null, FixedNow));
        state.Apply(new CaseDeletionRequestedEvent("tenant-1", "case-1", ["mu-1"], FixedNow));

        MemoriesDomainResult result = CaseAggregate.Handle(
            new DeleteCaseCommand("tenant-1", "case-1", ["mu-1"], FixedNow),
            state);

        result.IsNoOp.ShouldBeTrue();
    }

    [Fact]
    public void TenantLifecycleStatus_WhenStatusIsChanged_EmitsStatusEvent()
    {
        MemoriesTenantAggregateState state = new();
        state.Apply(new TenantRegisteredEvent("tenant-1", "Tenant 1", FixedNow));

        MemoriesDomainResult result = MemoriesTenantAggregate.Handle(
            new UpdateTenantLifecycleStatusCommand("tenant-1", TenantStatus.Active, FixedNow),
            state);

        TenantLifecycleStatusUpdatedEvent @event =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<TenantLifecycleStatusUpdatedEvent>();
        @event.Status.ShouldBe(TenantStatus.Active);
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenStateIsEmpty_EmitsAcceptedEvent()
    {
        AcceptMemoryUnitIngestionCommand command = CreateAcceptCommand();

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(command, state: null);

        result.IsSuccess.ShouldBeTrue();
        result.IsRejection.ShouldBeFalse();
        MemoryUnitIngestionAcceptedEvent @event =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>();
        @event.TenantId.ShouldBe("tenant-1");
        @event.CaseId.ShouldBe("case-1");
        @event.MemoryUnitId.ShouldBe("mu-1");
        @event.OperationScope.ShouldBe("ingest-file");
        @event.IdempotencyToken.ShouldBe("tok-1");
        @event.PayloadSha256.ShouldBe(new string('a', 64));
        @event.PayloadByteLength.ShouldBe(42);
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenExactRepeat_IsNoOp()
    {
        AcceptMemoryUnitIngestionCommand command = CreateAcceptCommand();
        MemoriesDomainResult first = MemoryUnitAggregate.Handle(command, state: null);
        MemoryUnitAggregateState state = new();
        state.Apply(first.Events.Single().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>());

        MemoriesDomainResult replay = MemoryUnitAggregate.Handle(command, state);

        replay.IsNoOp.ShouldBeTrue();
        replay.IsRejection.ShouldBeFalse();
        replay.Events.ShouldBeEmpty();
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenConflictingPayloadReusesIdentity_EmitsRejectionEvent()
    {
        AcceptMemoryUnitIngestionCommand firstCommand = CreateAcceptCommand();
        MemoriesDomainResult first = MemoryUnitAggregate.Handle(firstCommand, state: null);
        MemoryUnitAggregateState state = new();
        state.Apply(first.Events.Single().ShouldBeOfType<MemoryUnitIngestionAcceptedEvent>());

        AcceptMemoryUnitIngestionCommand conflicting = firstCommand with { PayloadSha256 = new string('b', 64) };
        MemoriesDomainResult result = MemoryUnitAggregate.Handle(conflicting, state);

        result.IsRejection.ShouldBeTrue();
        result.IsSuccess.ShouldBeFalse();
        MemoryUnitIngestionConflictRejectionEvent rejection =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
        rejection.Reason.ShouldBe("ingestion-identity-conflict");
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenUnitDeleted_EmitsRejectionEvent()
    {
        MemoryUnitAggregateState state = new();
        state.Apply(new MemoryUnitDeletionRequestedEvent("tenant-1", "case-1", "mu-1", [], FixedNow));

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(CreateAcceptCommand(), state);

        result.IsRejection.ShouldBeTrue();
        MemoryUnitIngestionConflictRejectionEvent rejection =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
        rejection.Reason.ShouldBe("memory-unit-deleted");
    }

    [Fact]
    public void AcceptMemoryUnitIngestion_WhenUnitAlreadyAnnotated_EmitsRejectionEvent()
    {
        MemoryUnitAggregateState state = new();
        state.Apply(new AnnotationRequestedEvent(
            "tenant-1", "case-1", "mu-1", "target-1", "annotation://target-1/mu-1", "note", "note", "user-1", FixedNow));

        MemoriesDomainResult result = MemoryUnitAggregate.Handle(CreateAcceptCommand(), state);

        result.IsRejection.ShouldBeTrue();
        MemoryUnitIngestionConflictRejectionEvent rejection =
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<MemoryUnitIngestionConflictRejectionEvent>();
        rejection.Reason.ShouldBe("memory-unit-already-annotated");
    }

    private static AcceptMemoryUnitIngestionCommand CreateAcceptCommand() => new(
        "tenant-1",
        "case-1",
        "mu-1",
        "ingest-file",
        "tok-1",
        "file:///doc.txt",
        SourceType.File,
        "text/plain",
        "user-1",
        new string('a', 64),
        42,
        "cause-1",
        "corr-1");
}
