#pragma warning disable CS8620 // Nullability mismatch in NSubstitute Returns() with nullable Dapr client methods.

// <copyright file="TenantRegistryServiceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Tenants;

using System.Text.Json;

using Dapr;
using Dapr.Client;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

public class TenantRegistryServiceTests
{
    private const string OperatorPrincipal = "system:tenant-operator";
    private const long OperatorArtifactRevision = 42;
    private static readonly string OperatorIdentityFingerprint = new('A', 64);
    [Fact]
    public async Task RegisterTenantAsync_CreatesEntryWithProvisioningStatus()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        List<string> operationLog = [];
        CapturingCommandStore commandStore = new(operationLog);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)null, string.Empty));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (new List<string>(), string.Empty));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                operationLog.Add("transaction:registry");
                return Task.CompletedTask;
            });

        TenantRegistryService service = CreateService(daprClient, commandStore);

        TenantInfo result = await RegisterAsync(service);

        result.Id.ShouldBe("acme");
        result.DisplayName.ShouldBe("Acme Corp");
        result.Status.ShouldBe(TenantStatus.Provisioning);
        RegisterTenantCommand command = commandStore.AcceptedCommands.ShouldHaveSingleItem().ShouldBeOfType<RegisterTenantCommand>();
        command.TenantId.ShouldBe("acme");
        command.DisplayName.ShouldBe("Acme Corp");
        command.InitiatingPrincipal.ShouldBe(OperatorPrincipal);
        command.OperatorArtifactRevision.ShouldBe(OperatorArtifactRevision);
        commandStore.ActorIds.ShouldHaveSingleItem().ShouldBe(OperatorPrincipal);
        operationLog[0].ShouldBe($"accept:{RegisterTenantCommand.CommandType}");
        operationLog[1].ShouldBe("transaction:registry");

        await daprClient.Received(1).ExecuteStateTransactionAsync(
            "statestore",
            Arg.Is<IReadOnlyList<StateTransactionRequest>>(ops =>
                ops!.Count == 2
                && ops[0].Key == "tenant-registry-acme"
                && ops[0].OperationType == StateOperationType.Upsert
                && ops[0].ETag == string.Empty
                && Deserialize<StoredTenantRegistryEntry>(ops[0]).Tenant.Status == TenantStatus.Provisioning
                && Deserialize<StoredTenantRegistryEntry>(ops[0]).WorkflowInstanceId == "wf-1"
                && Deserialize<StoredTenantRegistryEntry>(ops[0]).ProvisioningAttemptId == "wf-1"
                && ops[0].Options!.Concurrency == ConcurrencyMode.FirstWrite
                && Deserialize<StoredTenantRegistryEntry>(ops[0]).InitiatingPrincipal == OperatorPrincipal
                && Deserialize<StoredTenantRegistryEntry>(ops[0]).InitiatingIdentityFingerprint == OperatorIdentityFingerprint
                && Deserialize<StoredTenantRegistryEntry>(ops[0]).OperatorArtifactRevision == OperatorArtifactRevision
                && ops[1].Key == "tenant-registry-index"
                && ops[1].OperationType == StateOperationType.Upsert
                && ops[1].ETag == string.Empty
                && Deserialize<List<string>>(ops[1]).SequenceEqual(new[] { "acme" })),
            null!,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterTenantAsync_WhenTransactionFails_DoesNotDeleteTenantEntry()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)null, string.Empty));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (new List<string>(), string.Empty));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new DaprException("transaction conflict"));
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (StoredTenantRegistryEntry?)null);
        daprClient.GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => []);

        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<InvalidOperationException>(() => RegisterAsync(service));

        await daprClient.DidNotReceive().DeleteStateAsync(
            "statestore",
            "tenant-registry-acme",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterTenantAsync_WhenProjectionFails_OnlyTheCommittedOwnerCanReplay()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)null, string.Empty));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((List<string>?)null, string.Empty));
        daprClient.ExecuteStateTransactionAsync("statestore", Arg.Any<IReadOnlyList<StateTransactionRequest>>(), null!, Arg.Any<CancellationToken>())
            .Returns(_ => throw new DaprException("unavailable"));
        var commandStore = new InMemoryMemoriesCommandStore();
        TenantRegistryService service = CreateService(daprClient, commandStore);

        await Should.ThrowAsync<InvalidOperationException>(() => RegisterAsync(service));
        daprClient.ClearReceivedCalls();
        InvalidOperationException loser = await Should.ThrowAsync<InvalidOperationException>(() =>
            service.RegisterOrGetTenantEntryAsync("acme", "Wrong operator", "wf-loser", "system:other", OperatorIdentityFingerprint, 43, null, CancellationToken.None));
        loser.Message.ShouldBe("PROVISIONING_IDENTITY_MISMATCH");
        await daprClient.DidNotReceive().ExecuteStateTransactionAsync(
            "statestore", Arg.Any<IReadOnlyList<StateTransactionRequest>>(), null!, Arg.Any<CancellationToken>());

        daprClient.ExecuteStateTransactionAsync("statestore", Arg.Any<IReadOnlyList<StateTransactionRequest>>(), null!, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        TenantInfo result = await RegisterAsync(service);
        result.DisplayName.ShouldBe("Acme Corp");
        result.Status.ShouldBe(TenantStatus.Provisioning);
    }

    [Fact]
    public async Task GetTenantAsync_ReturnsTenantInfo()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry expected = CreateEntry("tenant-1", "Test", TenantStatus.Active);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expected);

        TenantRegistryService service = CreateService(daprClient);

        TenantInfo? result = await service.GetTenantAsync("tenant-1", CancellationToken.None);

        result.ShouldNotBeNull();
        result.Id.ShouldBe("tenant-1");
        result.Status.ShouldBe(TenantStatus.Active);
    }

    [Fact]
    public async Task GetTenantAsync_NotFound_ReturnsNull()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-nonexistent", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (StoredTenantRegistryEntry?)null);

        TenantRegistryService service = CreateService(daprClient);

        TenantInfo? result = await service.GetTenantAsync("nonexistent", CancellationToken.None);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task TenantExistsAsync_ExistingTenant_ReturnsTrue()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry tenant = CreateEntry("existing", "Existing", TenantStatus.Active);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-existing", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(tenant);

        TenantRegistryService service = CreateService(daprClient);

        bool result = await service.TenantExistsAsync("existing", CancellationToken.None);

        result.ShouldBeTrue();
    }

    [Fact]
    public async Task TenantExistsAsync_NonExistent_ReturnsFalse()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-nope", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (StoredTenantRegistryEntry?)null);

        TenantRegistryService service = CreateService(daprClient);

        bool result = await service.TenantExistsAsync("nope", CancellationToken.None);

        result.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateTenantStatusAsync_UpdatesStatusAndClearsWorkflowOwnership()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry existing = CreateEntry(
            "tenant-1",
            "Test",
            TenantStatus.Deleting,
            "workflow-123",
            new DateTimeOffset(2026, 4, 20, 8, 0, 0, TimeSpan.Zero));
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));
        daprClient.TrySaveStateAsync("statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), "etag-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);

        TenantRegistryService service = CreateService(daprClient, commandStore);

        await service.UpdateTenantStatusAsync("tenant-1", TenantStatus.Failed, CancellationToken.None, "workflow-123");

        UpdateTenantLifecycleStatusCommand command = commandStore.AcceptedCommands
            .ShouldHaveSingleItem()
            .ShouldBeOfType<UpdateTenantLifecycleStatusCommand>();
        command.TenantId.ShouldBe("tenant-1");
        command.Status.ShouldBe(TenantStatus.Failed);
        await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Is<StoredTenantRegistryEntry>(t =>
                t!.Tenant.Status == TenantStatus.Failed
                && t.WorkflowInstanceId == null
                && t.LastUpdated > existing.LastUpdated),
            "etag-1",
            cancellationToken: Arg.Any<CancellationToken>());
        await daprClient.DidNotReceive().SaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Any<StoredTenantRegistryEntry>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterTenantAsync_WhenEntryAlreadyExists_RefusesBeforeAppendingDuplicateIndex()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("acme", "Acme Corp", TenantStatus.Active);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-entry"));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((new List<string>(["acme"]), "etag-index"));

        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<InvalidOperationException>(() => RegisterAsync(service));
        await daprClient.DidNotReceive().ExecuteStateTransactionAsync(
            "statestore",
            Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
            null!,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterTenantAsync_WhenEntryAlreadyExistsButIndexMissing_RepairsIndexInTransaction()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry existing = CreateEntry("acme", "Acme Corp", TenantStatus.Provisioning, "wf-1") with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = "wf-1",
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-entry"));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((new List<string>(["other"]), "etag-index"));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        TenantRegistryService service = CreateService(daprClient, commandStore);

        TenantInfo result = await RegisterAsync(service);

        result.ShouldBe(existing.Tenant);
        commandStore.AcceptedCommands.ShouldHaveSingleItem().ShouldBeOfType<RegisterTenantCommand>();
        await daprClient.Received(1).ExecuteStateTransactionAsync(
            "statestore",
            Arg.Is<IReadOnlyList<StateTransactionRequest>>(ops =>
                ops!.Count == 2
                && ops[0].Key == "tenant-registry-acme"
                && ops[0].OperationType == StateOperationType.Upsert
                && ops[0].ETag == "etag-entry"
                && Deserialize<StoredTenantRegistryEntry>(ops[0]).Tenant.Id == "acme"
                && ops[1].Key == "tenant-registry-index"
                && ops[1].OperationType == StateOperationType.Upsert
                && ops[1].ETag == "etag-index"
                && Deserialize<List<string>>(ops[1]).SequenceEqual(new[] { "other", "acme" })),
            null!,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenantStatusAsync_WhenFirstCasConflicts_RetriesWithoutAcceptingCommandAgain()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry first = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "workflow-123");
        TenantRegistryEntry second = first with { LastUpdated = DateTimeOffset.UtcNow.AddSeconds(1) };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((first, "etag-1"), (second, "etag-2"));
        daprClient.TrySaveStateAsync(
                "statestore",
                "tenant-registry-tenant-1",
                Arg.Any<StoredTenantRegistryEntry>(),
                Arg.Any<string>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(false, true);

        TenantRegistryService service = CreateService(daprClient, commandStore);

        await service.UpdateTenantStatusAsync("tenant-1", TenantStatus.Failed, CancellationToken.None, "workflow-123");

        commandStore.AcceptedCommands.ShouldHaveSingleItem();
        await daprClient.Received(2).GetStateAndETagAsync<StoredTenantRegistryEntry?>(
            "statestore",
            "tenant-registry-tenant-1",
            cancellationToken: Arg.Any<CancellationToken>());
        await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Any<StoredTenantRegistryEntry>(),
            "etag-2",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenantStatusAsync_WhenCasBudgetExhausted_ThrowsPreciseError()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "workflow-123");
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));
        daprClient.TrySaveStateAsync("statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(false);

        TenantRegistryService service = CreateService(daprClient);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(() =>
            service.UpdateTenantStatusAsync("tenant-1", TenantStatus.Failed, CancellationToken.None, "workflow-123"));

        ex.Message.ShouldContain("after 3 attempts");
    }

    [Fact]
    public async Task UpdateTenantStatusAsync_WhenTenantMissing_Throws()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-missing", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)null, string.Empty));

        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            service.UpdateTenantStatusAsync("missing", TenantStatus.Active, CancellationToken.None, "workflow-123"));
    }

    [Fact]
    public async Task UpdateTenantStatusAsync_LegacyProvisioningTransitionIsRefused()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Failed, "workflow-old");
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));
        daprClient.TrySaveStateAsync("statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), "etag-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);

        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            service.UpdateTenantStatusAsync("tenant-1", TenantStatus.Provisioning, CancellationToken.None, "workflow-new"));

        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Any<StoredTenantRegistryEntry>(),
            "etag-1",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenantStatusAsync_StaleRollbackAgainstNewerDeletingOwner_IsBlocked()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry deleting = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "delete-newer");
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((deleting, "etag-1"));

        TenantRegistryService service = CreateService(daprClient, commandStore);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(() =>
            service.UpdateTenantStatusAsync("tenant-1", TenantStatus.Active, CancellationToken.None, "delete-older"));

        ex.Message.ShouldContain("cannot be overwritten");
        commandStore.AcceptedCommands.ShouldBeEmpty();
        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Any<StoredTenantRegistryEntry>(),
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    private static TenantLifecycleAuthority DeletionAuthority()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new("tenant-1", new HumanOperatorResolution(
            new("issuer", "operator"), OperatorPrincipal, true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeletion },
            OperatorArtifactRevision, now, now.AddMinutes(5), 60, now), TimeProvider.System, now);
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_ActiveTenant_TransitionsToDeletingAndStoresWorkflowId()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry stored = CreateEntry("tenant-1", "Test", TenantStatus.Active);
        string etag = "etag-1";
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)stored, etag));
        daprClient.TrySaveStateAsync(
                "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), "etag-1",
                Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                stored = call.ArgAt<StoredTenantRegistryEntry>(2);
                etag = "etag-2";
                return true;
            });
        daprClient.TrySaveStateAsync("statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), "etag-2", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                stored = call.ArgAt<StoredTenantRegistryEntry>(2);
                return true;
            });

        TenantRegistryService service = CreateService(daprClient, commandStore);

        TenantRegistryEntry? result = (await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-abc", false, null, CancellationToken.None)).Entry;

        result.ShouldNotBeNull();
        result.Tenant.Status.ShouldBe(TenantStatus.Deleting);
        result.WorkflowInstanceId.ShouldBe("delete-tenant-1-abc");
        result.DeletionEvidence.ShouldBe(authority.DeletionEvidence);
        stored.DeletionEvidence.ShouldBe(authority.DeletionEvidence);
        UpdateTenantLifecycleStatusCommand command = commandStore.AcceptedCommands
            .ShouldHaveSingleItem()
            .ShouldBeOfType<UpdateTenantLifecycleStatusCommand>();
        command.TenantId.ShouldBe("tenant-1");
        command.Status.ShouldBe(TenantStatus.Deleting);
        command.DeletionEvidence.ShouldBe(authority.DeletionEvidence);
        await daprClient.Received(1).TrySaveStateAsync(
            "statestore", "tenant-registry-tenant-1",
            Arg.Is<StoredTenantRegistryEntry>(t => t!.Tenant.Status == TenantStatus.Active && t.DeletionEvidence == authority.DeletionEvidence),
            "etag-1", Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite),
            cancellationToken: Arg.Any<CancellationToken>());
        await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Is<StoredTenantRegistryEntry>(t =>
                t!.Tenant.Status == TenantStatus.Deleting
                && t.WorkflowInstanceId == "delete-tenant-1-abc"
                && t.DeletionEvidence == authority.DeletionEvidence),
            "etag-2",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_InvalidWorkflowInstanceId_ThrowsArgumentException()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<ArgumentException>(() =>
            service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-extra-abc", false, null, CancellationToken.None));
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_LegacyReservation_EmptyEtag_ThrowsBeforeSaving()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Active);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, ""));

        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<TenantProvisioningProjectionException>(() =>
            service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-abc", false, null, CancellationToken.None));
        await daprClient.DidNotReceiveWithAnyArgs().TrySaveStateAsync(
            default!, default!, default(StoredTenantRegistryEntry)!, default!, default, default);
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_LegacyReservation_ExpiredBeforeAccept_ClearsReservation()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset now = clock.GetUtcNow();
        TenantLifecycleAuthority authority = new("tenant-1", new HumanOperatorResolution(
            new("issuer", "operator"), OperatorPrincipal, true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeletion },
            OperatorArtifactRevision, now, now.AddMinutes(5), 60, now), clock, now);
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        StoredTenantRegistryEntry stored = CreateEntry("tenant-1", "Test", TenantStatus.Active);
        string etag = "etag-1";
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)stored, etag));
        daprClient.TrySaveStateAsync(
                "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                stored = call.ArgAt<StoredTenantRegistryEntry>(2);
                if (stored.DeletionEvidence is not null)
                {
                    etag = "etag-2";
                    clock.Advance(TimeSpan.FromSeconds(60));
                }

                return true;
            });

        TenantRegistryService service = CreateService(daprClient, commandStore);
        (TenantRegistryEntry? entry, TenantStatus? projected) =
            await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-abc", false, null, CancellationToken.None);

        projected.ShouldBeNull();
        entry.ShouldNotBeNull().Tenant.Status.ShouldBe(TenantStatus.Active);
        stored.DeletionEvidence.ShouldBeNull();
        stored.LegacyDeletionReservationOwner.ShouldBeNull();
        stored.LegacyDeletionSubmissionOwner.ShouldBeNull();
        commandStore.AcceptedCommands.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClaimTenantDeletionAsync_LegacySharedReservation_ExpiredCreatorCannotClearActiveSubmitterAndForeignOperatorCannotTakeOver(
        bool creatorAlreadyReadBeforeTakeover)
    {
        var clockA = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var clockB = new FakeTimeProvider(clockA.GetUtcNow());
        var clockC = new FakeTimeProvider(clockA.GetUtcNow());
        DateTimeOffset now = clockA.GetUtcNow();
        TenantLifecycleAuthority authorityA = new("tenant-1", new HumanOperatorResolution(
            new("issuer", "operator"), OperatorPrincipal, true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeletion },
            OperatorArtifactRevision, now, now.AddMinutes(5), 60, now), clockA, now);
        TenantLifecycleAuthority authorityB = new("tenant-1", new HumanOperatorResolution(
            new("issuer", "operator"), OperatorPrincipal, true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeletion },
            OperatorArtifactRevision, now, now.AddMinutes(5), 60, now), clockB, now);
        TenantLifecycleAuthority authorityC = new("tenant-1", new HumanOperatorResolution(
            new("issuer", "other-operator"), "system:other-operator", true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeletion },
            OperatorArtifactRevision, now, now.AddMinutes(5), 60, now), clockC, now);

        object gate = new();
        StoredTenantRegistryEntry stored = CreateEntry("tenant-1", "Test", TenantStatus.Active);
        string etag = "etag-1";
        int sequence = 1;
        var aPaused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resumeA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bInAccept = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseB = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        int readCount = 0;

        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                int currentRead = Interlocked.Increment(ref readCount);
                if (currentRead == 2)
                {
                    if (creatorAlreadyReadBeforeTakeover)
                    {
                        (StoredTenantRegistryEntry?, string) snapshot;
                        lock (gate)
                        {
                            snapshot = (stored, etag);
                        }

                        aPaused.TrySetResult();
                        await resumeA.Task.ConfigureAwait(false);
                        return snapshot;
                    }

                    aPaused.TrySetResult();
                    await resumeA.Task.ConfigureAwait(false);
                }

                lock (gate)
                {
                    return ((StoredTenantRegistryEntry?)stored, etag);
                }
            });
        daprClient.TrySaveStateAsync(
                "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                lock (gate)
                {
                    if (call.ArgAt<string>(3) != etag)
                    {
                        return false;
                    }

                    stored = call.ArgAt<StoredTenantRegistryEntry>(2);
                    etag = $"etag-{++sequence}";
                    return true;
                }
            });
        daprClient.TrySaveStateAsync(
                "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                lock (gate)
                {
                    if (call.ArgAt<string>(3) != etag)
                    {
                        return false;
                    }

                    stored = call.ArgAt<StoredTenantRegistryEntry>(2);
                    etag = $"etag-{++sequence}";
                    return true;
                }
            });

        List<(string Actor, UpdateTenantLifecycleStatusCommand Command)> accepted = [];
        IMemoriesCommandStore commandStore = Substitute.For<IMemoriesCommandStore>();
        commandStore.AcceptAsync(
                "tenant-1", Arg.Any<UpdateTenantLifecycleStatusCommand>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                string actor = call.ArgAt<string>(2);
                accepted.Add((actor, call.ArgAt<UpdateTenantLifecycleStatusCommand>(1)));
                if (actor == "delete-tenant-1-b")
                {
                    bInAccept.TrySetResult();
                    return await releaseB.Task.ConfigureAwait(false);
                }

                return "corr-unexpected";
            });

        TenantRegistryService service = CreateService(daprClient, commandStore);

        // A reserves the legacy Active row and pauses before its next freshness check.
        Task<(TenantRegistryEntry? Entry, TenantStatus? ProjectedFromStatus)> claimA =
            service.ClaimTenantDeletionAsync(authorityA, "delete-tenant-1-a", false, null, CancellationToken.None);
        await aPaused.Task.WaitAsync(TimeSpan.FromSeconds(3));
        stored.DeletionEvidence.ShouldBe(authorityA.DeletionEvidence);
        stored.LegacyDeletionReservationOwner.ShouldNotBeNullOrWhiteSpace();
        stored.LegacyDeletionSubmissionOwner.ShouldBe(stored.LegacyDeletionReservationOwner);

        // B (same operator) persists exclusive submission ownership and pauses inside AcceptAsync.
        Task<(TenantRegistryEntry? Entry, TenantStatus? ProjectedFromStatus)> claimB =
            service.ClaimTenantDeletionAsync(authorityB, "delete-tenant-1-b", false, null, CancellationToken.None);
        await bInAccept.Task.WaitAsync(TimeSpan.FromSeconds(3));
        stored.LegacyDeletionReservationOwner.ShouldBeNull();
        stored.LegacyDeletionSubmissionOwner.ShouldNotBeNullOrWhiteSpace();

        // A expires before submitting and resumes: it must NOT clear B's active reservation.
        clockA.Advance(TimeSpan.FromSeconds(60));
        resumeA.SetResult();
        (TenantRegistryEntry? entryA, TenantStatus? projectedA) = await claimA.WaitAsync(TimeSpan.FromSeconds(3));
        projectedA.ShouldBeNull();
        entryA.ShouldNotBeNull();
        stored.DeletionEvidence.ShouldBe(authorityA.DeletionEvidence);

        // C (different operator) tries to claim while B is still paused inside acceptance and is refused.
        (TenantRegistryEntry? entryC, TenantStatus? projectedC) =
            await service.ClaimTenantDeletionAsync(authorityC, "delete-tenant-1-c", false, null, CancellationToken.None);
        projectedC.ShouldBeNull();
        entryC.ShouldNotBeNull().DeletionEvidence.ShouldBe(authorityA.DeletionEvidence);
        stored.DeletionEvidence.ShouldBe(authorityA.DeletionEvidence);
        accepted.ShouldHaveSingleItem().Actor.ShouldBe("delete-tenant-1-b");

        // B completes acceptance and projects Deleting under the original operator.
        releaseB.SetResult("corr-b");
        (TenantRegistryEntry? entryB, TenantStatus? projectedB) = await claimB.WaitAsync(TimeSpan.FromSeconds(3));
        projectedB.ShouldBe(TenantStatus.Active);
        entryB.ShouldNotBeNull().Tenant.Status.ShouldBe(TenantStatus.Deleting);
        entryB.WorkflowInstanceId.ShouldBe("delete-tenant-1-b");
        entryB.DeletionEvidence.ShouldBe(authorityA.DeletionEvidence);
        stored.LegacyDeletionReservationOwner.ShouldBeNull();
        stored.LegacyDeletionSubmissionOwner.ShouldBeNull();
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_LegacyReservationContention_PreservesWinningOperator()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        TenantDeletionEvidence winner = authority.DeletionEvidence with { InitiatingPrincipal = "system:winner" };
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        StoredTenantRegistryEntry stored = CreateEntry("tenant-1", "Test", TenantStatus.Active);
        string etag = "etag-1";
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)stored, etag));
        daprClient.TrySaveStateAsync(
                "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                stored = stored with { DeletionEvidence = winner };
                etag = "etag-winner";
                return false;
            });

        TenantRegistryService service = CreateService(daprClient, commandStore);
        (TenantRegistryEntry? entry, TenantStatus? projected) =
            await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-abc", false, null, CancellationToken.None);

        projected.ShouldBeNull();
        entry.ShouldNotBeNull().DeletionEvidence.ShouldBe(winner);
        commandStore.AcceptedCommands.ShouldBeEmpty();
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_ExpiredDuringAccept_DoesNotProjectDeleting()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset now = clock.GetUtcNow();
        TenantLifecycleAuthority authority = new("tenant-1", new HumanOperatorResolution(
            new("issuer", "operator"), OperatorPrincipal, true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeletion },
            OperatorArtifactRevision, now, now.AddMinutes(5), 60, now), clock, now);
        DaprClient daprClient = Substitute.For<DaprClient>();
        IMemoriesCommandStore commandStore = Substitute.For<IMemoriesCommandStore>();
        commandStore.AcceptAsync(
                "tenant-1", Arg.Any<UpdateTenantLifecycleStatusCommand>(), "delete-tenant-1-abc", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                clock.Advance(TimeSpan.FromSeconds(60));
                return Task.FromResult("corr-1");
            });
        StoredTenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Active) with
        {
            DeletionEvidence = authority.DeletionEvidence,
        };
        string etag = "etag-1";
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)existing, etag));
        daprClient.TrySaveStateAsync(
                "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                Arg.Is<StateOptions>(o => o.Concurrency == ConcurrencyMode.FirstWrite),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                existing = call.ArgAt<StoredTenantRegistryEntry>(2);
                etag = "etag-2";
                return true;
            });

        TenantRegistryService service = CreateService(daprClient, commandStore);
        (TenantRegistryEntry? entry, TenantStatus? projected) =
            await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-abc", false, null, CancellationToken.None);

        projected.ShouldBeNull();
        entry.ShouldNotBeNull().Tenant.Status.ShouldBe(TenantStatus.Active);
        existing.LegacyDeletionSubmissionOwner.ShouldNotBeNullOrWhiteSpace();
        existing.LegacyDeletionReservationOwner.ShouldBeNull();
        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_BoundTenant_LaterArtifactRevision_PreservesOriginalEvidence()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset now = clock.GetUtcNow();
        TenantDeletionEvidence original = new(
            "tenant-1", OperatorPrincipal,
            ProvisioningInitiationEvidence.FingerprintIdentity(new("issuer", "operator")), OperatorArtifactRevision);
        TenantLifecycleAuthority laterAuthority = new("tenant-1", new HumanOperatorResolution(
            new("issuer", "operator"), OperatorPrincipal, true,
            new HashSet<OperatorLifecycleOperation> { OperatorLifecycleOperation.TenantDeletion },
            OperatorArtifactRevision + 1, now, now.AddMinutes(5), 60, now), clock, now);
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        StoredTenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Active) with
        {
            ProvisioningAttemptId = "provision-tenant-1-1",
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = original.IdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            AllowProvisioningRetry = false,
            DeletionEvidence = original,
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));
        daprClient.TrySaveStateAsync("statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), "etag-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);

        TenantRegistryService service = CreateService(daprClient, commandStore);
        (TenantRegistryEntry? entry, TenantStatus? projected) =
            await service.ClaimTenantDeletionAsync(laterAuthority, "delete-tenant-1-new", false, null, CancellationToken.None);

        projected.ShouldBe(TenantStatus.Active);
        entry.ShouldNotBeNull().DeletionEvidence.ShouldBe(original);
        entry.DeletionEvidence!.OperatorArtifactRevision.ShouldBe(OperatorArtifactRevision);
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_BoundTenant_ReceiptMismatch_DoesNotProjectDeleting()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        IMemoriesCommandStore commandStore = Substitute.For<IMemoriesCommandStore>();
        StoredTenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Active) with
        {
            ProvisioningAttemptId = "provision-tenant-1-1",
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = authority.DeletionEvidence.IdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            AllowProvisioningRetry = false,
        };
        commandStore.CommitTenantLifecycleAsync(
                "tenant-1", Arg.Any<UpdateTenantLifecycleStatusCommand>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new TenantProvisioningReceipt(
                "tenant-1", OperatorPrincipal, OperatorArtifactRevision, "provision-tenant-1-1",
                TenantStatus.Deleting, "Test", DateTimeOffset.UtcNow, false)
            {
                InitiatingIdentityFingerprint = authority.DeletionEvidence.IdentityFingerprint,
                DeletionWorkflowInstanceId = "delete-tenant-1-new",
                DeletionEvidence = authority.DeletionEvidence with { InitiatingPrincipal = "system:other" },
            });
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(existing);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));

        TenantRegistryService service = CreateService(daprClient, commandStore);
        (TenantRegistryEntry? entry, TenantStatus? projected) =
            await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-new", false, null, CancellationToken.None);

        projected.ShouldBeNull();
        entry.ShouldNotBeNull().Tenant.Status.ShouldBe(TenantStatus.Active);
        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_DeletingTenantWithoutRetry_ReturnsExistingOwner()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "delete-tenant-1-existing") with { DeletionEvidence = authority.DeletionEvidence };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));

        TenantRegistryService service = CreateService(daprClient);

        TenantRegistryEntry? result = (await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-new", false, "delete-tenant-1-existing", CancellationToken.None)).Entry;

        result.ShouldBe(existing);
        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Any<StoredTenantRegistryEntry>(),
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_ProvisioningTenant_ReturnsExistingEntryWithoutSaving()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Provisioning, "provision-1");
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));

        TenantRegistryService service = CreateService(daprClient);

        TenantRegistryEntry? result = (await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-new", false, existing.WorkflowInstanceId, CancellationToken.None)).Entry;

        result.ShouldBe(existing);
        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Any<StoredTenantRegistryEntry>(),
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_DeletingTenantWithRetry_ReassignsWorkflowId()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "delete-tenant-1-old") with { DeletionEvidence = authority.DeletionEvidence };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));
        daprClient.TrySaveStateAsync("statestore", "tenant-registry-tenant-1", Arg.Any<StoredTenantRegistryEntry>(), "etag-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);

        TenantRegistryService service = CreateService(daprClient);

        TenantRegistryEntry? result = (await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-new", true, "delete-tenant-1-old", CancellationToken.None)).Entry;

        result.ShouldNotBeNull();
        result.Tenant.Status.ShouldBe(TenantStatus.Deleting);
        result.WorkflowInstanceId.ShouldBe("delete-tenant-1-new");
    }

    [Fact]
    public async Task ClaimTenantDeletionAsync_DeletingTenantWithRetry_WhenOwnerChanged_ReturnsCurrentOwner()
    {
        TenantLifecycleAuthority authority = DeletionAuthority();
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "delete-tenant-1-current") with { DeletionEvidence = authority.DeletionEvidence };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-1"));

        TenantRegistryService service = CreateService(daprClient);

        TenantRegistryEntry? result = (await service.ClaimTenantDeletionAsync(authority, "delete-tenant-1-new", true, "delete-tenant-1-old", CancellationToken.None)).Entry;

        result.ShouldBe(existing);
        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            Arg.Any<StoredTenantRegistryEntry>(),
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListTenantsAsync_ReturnsAllRegisteredTenants()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        List<string> index = ["tenant-a", "tenant-b"];
        daprClient.GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(index);

        TenantRegistryEntry tenantA = CreateEntry("tenant-a", "A", TenantStatus.Active);
        TenantRegistryEntry tenantB = CreateEntry("tenant-b", "B", TenantStatus.Provisioning, "workflow-456");
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-a", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(tenantA);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-b", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(tenantB);

        TenantRegistryService service = CreateService(daprClient);

        IReadOnlyList<TenantInfo> results = await service.ListTenantsAsync(CancellationToken.None);

        results.Count.ShouldBe(2);
        results[0].Id.ShouldBe("tenant-a");
        results[1].Id.ShouldBe("tenant-b");
    }

    [Fact]
    public async Task ListTenantsPageAsync_SlicesIndexBeforeFetchingTenantEntries()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(["tenant-a", "tenant-b", "tenant-c", "tenant-d"]);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-b", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(CreateEntry("tenant-b", "B", TenantStatus.Active));
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-c", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(CreateEntry("tenant-c", "C", TenantStatus.Active));
        TenantRegistryService service = CreateService(daprClient);

        TenantListPage page = await service.ListTenantsPageAsync(1, 2, CancellationToken.None);

        page.TotalCount.ShouldBe(4);
        page.Offset.ShouldBe(1);
        page.Limit.ShouldBe(2);
        page.HasMore.ShouldBeTrue();
        page.Tenants.Select(t => t.Id).ShouldBe(["tenant-b", "tenant-c"]);
        await daprClient.DidNotReceive().GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore",
            "tenant-registry-tenant-a",
            cancellationToken: Arg.Any<CancellationToken>());
        await daprClient.DidNotReceive().GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore",
            "tenant-registry-tenant-d",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantForStatusGuardAsync_WhenCacheWarm_ReusesTenantEntryUntilExpiry()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry active = CreateEntry("tenant-1", "Tenant", TenantStatus.Active);
        TenantRegistryEntry deleting = CreateEntry("tenant-1", "Tenant", TenantStatus.Deleting, "delete-1");
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-tenant-1",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(active, deleting);
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 7, 5, 12, 0, 0, TimeSpan.Zero));
        TenantRegistryService service = CreateService(
            daprClient,
            cacheOptions: new TenantReadCacheOptions { TenantStatusTtlSeconds = 5 },
            timeProvider: timeProvider);

        TenantInfo? first = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);
        TenantInfo? second = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);
        timeProvider.Advance(TimeSpan.FromSeconds(6));
        TenantInfo? third = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);

        first.ShouldNotBeNull();
        second.ShouldNotBeNull();
        third.ShouldNotBeNull();
        first.Status.ShouldBe(TenantStatus.Active);
        second.Status.ShouldBe(TenantStatus.Active);
        third.Status.ShouldBe(TenantStatus.Deleting);
        await daprClient.Received(2).GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore",
            "tenant-registry-tenant-1",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenantStatusAsync_InvalidatesCachedStatusAfterLocalWrite()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry active = CreateEntry("tenant-1", "Tenant", TenantStatus.Active);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-tenant-1",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(active);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-tenant-1",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns((active, "etag-1"));
        daprClient.TrySaveStateAsync(
                "statestore",
                "tenant-registry-tenant-1",
                Arg.Any<StoredTenantRegistryEntry>(),
                "etag-1",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);
        TenantRegistryService service = CreateService(
            daprClient,
            commandStore: new CapturingCommandStore(),
            cacheOptions: new TenantReadCacheOptions { TenantStatusTtlSeconds = 30 });

        TenantInfo? before = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);
        await service.UpdateTenantStatusAsync("tenant-1", TenantStatus.Deleting, CancellationToken.None, "delete-1");
        TenantInfo? after = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);

        before.ShouldNotBeNull();
        after.ShouldNotBeNull();
        before.Status.ShouldBe(TenantStatus.Active);
        after.Status.ShouldBe(TenantStatus.Deleting);
        await daprClient.Received(1).GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore",
            "tenant-registry-tenant-1",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetTenantForStatusGuardAsync_MissingTenant_IsCachedOnlyBrieflyThenRefreshed()
    {
        // AC1 / Story 24.2 review P5: a missing tenant is negatively cached only for the short missing TTL,
        // then re-read from the store after it expires.
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry created = CreateEntry("tenant-1", "Tenant", TenantStatus.Active);
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-tenant-1",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns((StoredTenantRegistryEntry?)null, created);
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 7, 5, 12, 0, 0, TimeSpan.Zero));
        TenantRegistryService service = CreateService(
            daprClient,
            cacheOptions: new TenantReadCacheOptions { MissingTenantStatusTtlSeconds = 2 },
            timeProvider: timeProvider);

        TenantInfo? miss = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);
        TenantInfo? cachedMiss = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);
        timeProvider.Advance(TimeSpan.FromSeconds(3));
        TenantInfo? afterExpiry = await service.GetTenantForStatusGuardAsync("tenant-1", CancellationToken.None);

        miss.ShouldBeNull();
        cachedMiss.ShouldBeNull();
        afterExpiry.ShouldNotBeNull();
        afterExpiry.Status.ShouldBe(TenantStatus.Active);

        // The second call is served from the short negative cache; only the initial miss and the
        // post-expiry refresh reach the store.
        await daprClient.Received(2).GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore",
            "tenant-registry-tenant-1",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterTenantAsync_OverwritesCachedMiss_SoJustCreatedTenantIsNotHidden()
    {
        // AC1 / Story 24.2 review P5: after a local registration write, the status guard must see the
        // just-created tenant immediately rather than a previously cached miss.
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-acme",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (StoredTenantRegistryEntry?)null);
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-acme",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)null, string.Empty));
        daprClient.GetStateAndETagAsync<List<string>?>(
                "statestore",
                "tenant-registry-index",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (new List<string>(), string.Empty));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        TenantRegistryService service = CreateService(daprClient, commandStore: new CapturingCommandStore());

        TenantInfo? beforeRegister = await service.GetTenantForStatusGuardAsync("acme", CancellationToken.None);
        await RegisterAsync(service);
        TenantInfo? afterRegister = await service.GetTenantForStatusGuardAsync("acme", CancellationToken.None);

        beforeRegister.ShouldBeNull();
        afterRegister.ShouldNotBeNull();
        afterRegister.Status.ShouldBe(TenantStatus.Provisioning);

        // The post-registration guard read is served from the write-populated cache, not a store re-read
        // that could still see the negatively cached miss: only the initial miss touched the store.
        await daprClient.Received(1).GetStateAsync<StoredTenantRegistryEntry?>(
            "statestore",
            "tenant-registry-acme",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveTenantAsync_DeletesEntryAndUpdatesIndex()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "delete-1");
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-entry"));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (new List<string>(["tenant-1", "tenant-2"]), "etag-index"));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        TenantRegistryService service = CreateService(daprClient);

        await service.RemoveTenantAsync("tenant-1", CancellationToken.None);

        await daprClient.Received(1).ExecuteStateTransactionAsync(
            "statestore",
            Arg.Is<IReadOnlyList<StateTransactionRequest>>(ops =>
                ops!.Count == 2
                && ops[0].Key == "tenant-registry-tenant-1"
                && ops[0].OperationType == StateOperationType.Delete
                && ops[0].ETag == "etag-entry"
                && ops[1].Key == "tenant-registry-index"
                && ops[1].OperationType == StateOperationType.Upsert
                && ops[1].ETag == "etag-index"
                && Deserialize<List<string>>(ops[1]).SequenceEqual(new[] { "tenant-2" })),
            null!,
            Arg.Any<CancellationToken>());
        await daprClient.DidNotReceive().DeleteStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveTenantAsync_WhenEntryMissingButIndexStale_CleansIndexInTransaction()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)null, string.Empty));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (new List<string>(["tenant-1", "tenant-2"]), "etag-index"));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        TenantRegistryService service = CreateService(daprClient);

        await service.RemoveTenantAsync("tenant-1", CancellationToken.None);

        await daprClient.Received(1).ExecuteStateTransactionAsync(
            "statestore",
            Arg.Is<IReadOnlyList<StateTransactionRequest>>(ops =>
                ops!.Count == 1
                && ops[0].Key == "tenant-registry-index"
                && Deserialize<List<string>>(ops[0]).SequenceEqual(new[] { "tenant-2" })),
            null!,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveTenantAsync_WhenTransactionConflictsAndEndStateConsistent_ReturnsSuccess()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "delete-1");
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-entry"));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((new List<string>(["tenant-1"]), "etag-index"));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new DaprException("transaction conflict"));
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (StoredTenantRegistryEntry?)null);
        daprClient.GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => []);

        TenantRegistryService service = CreateService(daprClient);

        await service.RemoveTenantAsync("tenant-1", CancellationToken.None);
    }

    [Fact]
    public async Task RemoveTenantAsync_WhenTransactionConflictsAndEndStateIsInconsistent_ThrowsWithoutDirectDelete()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("tenant-1", "Test", TenantStatus.Deleting, "delete-1");
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "etag-entry"));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((new List<string>(["tenant-1"]), "etag-index"));
        daprClient.ExecuteStateTransactionAsync(
                "statestore",
                Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                null!,
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new DaprException("transaction conflict"));
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-tenant-1", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => existing);
        daprClient.GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => []);

        TenantRegistryService service = CreateService(daprClient);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(() =>
            service.RemoveTenantAsync("tenant-1", CancellationToken.None));

        ex.Message.ShouldContain("Failed to remove tenant 'tenant-1' from registry after 3 attempts");
        await daprClient.Received(3).ExecuteStateTransactionAsync(
            "statestore",
            Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
            null!,
            Arg.Any<CancellationToken>());
        await daprClient.DidNotReceive().DeleteStateAsync(
            "statestore",
            "tenant-registry-tenant-1",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    // Story 5.5 AC3: UpdateTenantDisplayNameAsync — ETag CAS, operational log, not-found path.
    [Fact]
    public async Task UpdateTenantDisplayNameAsync_UpdatesDisplayName_AndEmitsLog()
    {
        TenantRegistryEntry existing = CreateEntry(
            "acme",
            "Old Name",
            TenantStatus.Active,
            lastUpdated: new DateTimeOffset(2026, 4, 20, 8, 0, 0, TimeSpan.Zero));
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-acme",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)existing, "etag-42"));
        daprClient.TrySaveStateAsync(
                "statestore",
                "tenant-registry-acme",
                Arg.Any<StoredTenantRegistryEntry>(),
                "etag-42",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);

        List<(LogLevel Level, EventId EventId, string Message)> logs = [];
        ILogger<TenantRegistryService> logger = new ListLogger<TenantRegistryService>(logs);
        TenantRegistryService service = new(daprClient, logger);

        TenantInfo result = await service.UpdateTenantDisplayNameAsync(
            "acme",
            "operator@127.0.0.1",
            "Acme Inc",
            CancellationToken.None);

        result.DisplayName.ShouldBe("Acme Inc");

        await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            "tenant-registry-acme",
            Arg.Is<StoredTenantRegistryEntry>(e => e!.Tenant.DisplayName == "Acme Inc" && e.LastUpdated > existing.LastUpdated),
            "etag-42",
            cancellationToken: Arg.Any<CancellationToken>());

        logs.ShouldContain(l => l.EventId.Id == 5501 && l.Level == LogLevel.Information && l.Message.Contains("field=displayName") && l.Message.Contains("oldValue=Old Name") && l.Message.Contains("newValue=Acme Inc") && l.Message.Contains("actor=operator@127.0.0.1"));
    }

    [Fact]
    public async Task UpdateTenantDisplayNameAsync_WhenTenantMissing_Throws()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-missing",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)null, string.Empty));

        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            service.UpdateTenantDisplayNameAsync("missing", "actor@1.2.3.4", "New", CancellationToken.None));
    }

    [Fact]
    public async Task UpdateTenantDisplayNameAsync_WhenSameValue_LogsAndReturns_WithoutSave()
    {
        TenantRegistryEntry existing = CreateEntry("acme", "Acme Corp", TenantStatus.Active);
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-acme",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)existing, "etag-x"));

        List<(LogLevel Level, EventId EventId, string Message)> logs = [];
        ILogger<TenantRegistryService> logger = new ListLogger<TenantRegistryService>(logs);
        TenantRegistryService service = new(daprClient, logger);

        TenantInfo result = await service.UpdateTenantDisplayNameAsync(
            "acme",
            "actor@1.2.3.4",
            "Acme Corp",
            CancellationToken.None);

        result.DisplayName.ShouldBe("Acme Corp");

        await daprClient.DidNotReceive().TrySaveStateAsync(
            "statestore",
            "tenant-registry-acme",
            Arg.Any<StoredTenantRegistryEntry>(),
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());

        logs.ShouldContain(l => l.EventId.Id == 5501);
    }

    [Fact]
    public async Task UpdateTenantDisplayNameAsync_RetriesOnConcurrentWrite_UntilBudgetExhausted()
    {
        TenantRegistryEntry existing = CreateEntry("acme", "Old", TenantStatus.Active);
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-acme",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((StoredTenantRegistryEntry?)existing, "etag-1"));
        daprClient.TrySaveStateAsync(
                "statestore",
                "tenant-registry-acme",
                Arg.Any<StoredTenantRegistryEntry>(),
                Arg.Any<string>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(false);

        TenantRegistryService service = CreateService(daprClient);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            service.UpdateTenantDisplayNameAsync("acme", "actor@x", "New", CancellationToken.None));
    }

    [Theory]
    [InlineData(null, 42L)]
    [InlineData("tenant-operator", 42L)]
    [InlineData("system:", 42L)]
    [InlineData(OperatorPrincipal, null)]
    [InlineData(OperatorPrincipal, 0L)]
    public async Task RegisterOrGetTenantEntryAsync_InvalidEvidence_RefusesBeforeDependencies(string? principal, long? revision)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryService registry = CreateService(daprClient, commandStore);

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(() =>
            registry.RegisterOrGetTenantEntryAsync("acme", "Acme Corp", "wf-1", principal!, OperatorIdentityFingerprint, revision.GetValueOrDefault(), null, CancellationToken.None));

        error.Message.ShouldBe("OPERATOR_FORBIDDEN");
        daprClient.ReceivedCalls().ShouldBeEmpty();
        commandStore.AcceptedCommands.ShouldBeEmpty();
    }

    [Fact]
    public async Task RegisterOrGetTenantEntryAsync_ExistingTenantWithMismatchedPrincipalAndMissingIndex_DoesNotMutateDaprOrCaches()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry existing = CreateEntry("acme", "Acme Corp", TenantStatus.Failed) with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = "wf-1",
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "tenant-etag"));
        daprClient.GetStateAndETagAsync<List<string>?>(
                "statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((new List<string>(["another-tenant"]), "index-etag"));
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (StoredTenantRegistryEntry?)null);
        var cacheOptions = Options.Create(new TenantReadCacheOptions());
        var clock = new FakeTimeProvider();
        var summaryCache = new TenantSummaryCache(cacheOptions, clock);
        var registry = new TenantRegistryService(
            daprClient, Substitute.For<ILogger<TenantRegistryService>>(), commandStore, cacheOptions, clock, summaryCache);
        TenantSummary summary = new()
        {
            Id = existing.Tenant.Id,
            DisplayName = existing.Tenant.DisplayName,
            Status = existing.Tenant.Status,
            CreatedAt = existing.Tenant.CreatedAt,
            IndexStatus = new TenantIndexStatus(IndexHealth.Missing, IndexHealth.Missing, IndexHealth.Missing),
            IndexSizes = new TenantIndexSizes(null, null, null),
            MemoryUnitCount = 0,
            ReindexRequired = false,
        };
        _ = await summaryCache.GetOrCreateAsync("acme", () => Task.FromResult(summary));

        (await registry.GetTenantForStatusGuardAsync("acme", CancellationToken.None)).ShouldBeNull();
        daprClient.ClearReceivedCalls();
        await Should.ThrowAsync<InvalidOperationException>(() => registry.RegisterOrGetTenantEntryAsync(
            "acme", "Other Name", "wf-2", "system:other-operator", OperatorIdentityFingerprint, 43, null, CancellationToken.None));

        (await registry.GetTenantForStatusGuardAsync("acme", CancellationToken.None)).ShouldBeNull();
        (await summaryCache.GetOrCreateAsync("acme", () => Task.FromResult(summary with { MemoryUnitCount = 1 })))
            .ShouldBe(summary);
        daprClient.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(DaprClient.GetStateAndETagAsync));
        commandStore.AcceptedCommands.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("system:another-operator")]
    [InlineData("system:Tenant-operator")]
    public async Task UpdateTenantStatusAsync_WithMismatchedOrBlankOperatorActorId_FailsClosedBeforeMutations(string? actorId)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry existing = CreateEntry("acme", "Acme Corp", TenantStatus.Provisioning, "wf-1") with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = "wf-1",
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-acme", actorId is null ? null : ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "tenant-etag"));
        TenantRegistryService registry = CreateService(daprClient, commandStore);

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(() =>
            registry.UpdateTenantStatusAsync("acme", TenantStatus.Active, CancellationToken.None, "wf-1", actorId));

        error.Message.ShouldBe("PROVISIONING_IDENTITY_MISMATCH");
        commandStore.AcceptedCommands.ShouldBeEmpty();
        daprClient.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(DaprClient.GetStateAndETagAsync));
    }

    [Theory]
    [InlineData("bound-token", null, null)]
    [InlineData("bound-token", true, TenantStatus.Failed)]
    [InlineData(null, null, TenantStatus.Failed)]
    public async Task CurrentAttemptIndexRepairPreservesMutationState(string? token, bool? compensationStarted, TenantStatus? seal)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryEntry existing = CreateEntry("acme", "Acme Corp", TenantStatus.Provisioning, "wf-1") with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = "wf-1",
            ProvisioningMutationToken = token,
            ProvisioningCompensationStarted = compensationStarted,
            ProvisioningTerminalSeal = seal,
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme")
            .Returns((existing, "tenant-etag"));
        daprClient.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index")
            .Returns(([], "index-etag"));
        TenantRegistryService registry = CreateService(daprClient, new CapturingCommandStore());

        TenantRegistryEntry result = await registry.RegisterOrGetTenantEntryAsync(
            "acme", "Acme Corp", "wf-1", OperatorPrincipal, OperatorIdentityFingerprint, OperatorArtifactRevision,
            null, CancellationToken.None);

        result.ShouldBe(existing);
        await daprClient.Received(1).ExecuteStateTransactionAsync("statestore", Arg.Is<IReadOnlyList<StateTransactionRequest>>(
            requests => requests[0].ETag == "tenant-etag"
                && requests[0].Options!.Concurrency == ConcurrencyMode.FirstWrite
                && Deserialize<StoredTenantRegistryEntry>(requests[0]) == (StoredTenantRegistryEntry)existing),
            metadata: null!, cancellationToken: CancellationToken.None);
    }

    [Theory]
    [InlineData(TenantStatus.Provisioning, "acme", OperatorPrincipal, true)]
    [InlineData(TenantStatus.Provisioning, "acme", "system:another-operator", false)]
    [InlineData(TenantStatus.Provisioning, "another-tenant", OperatorPrincipal, false)]
    [InlineData(TenantStatus.Failed, "acme", OperatorPrincipal, true)]
    [InlineData(TenantStatus.Failed, "acme", "system:another-operator", false)]
    [InlineData(TenantStatus.CompensationFailed, "acme", OperatorPrincipal, true)]
    [InlineData(TenantStatus.CompensationFailed, "another-tenant", OperatorPrincipal, false)]
    public async Task InitializeTenantRegistryActivity_ImmutabilityAcrossResumeAndFailedRetry_EnforcesPrincipalAndTenantBinding(
        TenantStatus status, string storedTenantId, string principal, bool accepted)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry existing = CreateEntry(storedTenantId, "Acme Corp", status, "wf-1") with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = "wf-1",
            AllowProvisioningRetry = status != TenantStatus.Provisioning,
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((existing, "tenant-etag"));
        daprClient.GetStateAndETagAsync<List<string>?>(
                "statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((new List<string>(["acme"]), "index-etag"));
        daprClient.TrySaveStateAsync(
                "statestore", "tenant-registry-acme", Arg.Any<StoredTenantRegistryEntry>(), "tenant-etag",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);
        var activity = new InitializeTenantRegistryActivity(
            CreateService(daprClient, commandStore), Substitute.For<ILogger<InitializeTenantRegistryActivity>>());
        string currentAttempt = status == TenantStatus.Provisioning ? "wf-1" : "wf-2";
        InitializeTenantRegistryInput input = new("acme", "Acme Corp", currentAttempt, principal, OperatorArtifactRevision)
        {
            BoundTenantId = "acme",
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            ExpectedPreviousProvisioningAttemptId = status == TenantStatus.Provisioning ? null : "wf-1",
        };
        var context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(currentAttempt);

        if (!accepted)
        {
            InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input));
            error.Message.ShouldBe("PROVISIONING_IDENTITY_MISMATCH");
            daprClient.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(DaprClient.GetStateAndETagAsync));
            commandStore.AcceptedCommands.ShouldBeEmpty();
            return;
        }

        TenantInfo initialized = await activity.RunAsync(context, input);
        initialized.Id.ShouldBe("acme");
        initialized.Status.ShouldBe(TenantStatus.Provisioning);
        RegisterTenantCommand command = commandStore.AcceptedCommands.ShouldHaveSingleItem().ShouldBeOfType<RegisterTenantCommand>();
        command.ProvisioningAttemptId.ShouldBe(currentAttempt);
        command.ExpectedPreviousProvisioningAttemptId.ShouldBe(input.ExpectedPreviousProvisioningAttemptId);
        command.OperatorArtifactRevision.ShouldBe(OperatorArtifactRevision);
        commandStore.ActorIds.ShouldHaveSingleItem().ShouldBe(OperatorPrincipal);
    }

    [Theory]
    [InlineData(null, 42L)]
    [InlineData("system:", 42L)]
    [InlineData(OperatorPrincipal, null)]
    [InlineData(OperatorPrincipal, 0L)]
    public async Task InitializeTenantRegistryActivity_InvalidEvidence_RefusesBeforeReadingRegistry(string? principal, long? revision)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var activity = new InitializeTenantRegistryActivity(
            CreateService(daprClient), Substitute.For<ILogger<InitializeTenantRegistryActivity>>());

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(() =>
            activity.RunAsync(null!, new InitializeTenantRegistryInput("acme", "Acme Corp", "wf-1", principal, revision)));

        error.Message.ShouldBe("OPERATOR_FORBIDDEN");
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task RegisterOrGetTenantEntryAsync_RefusesRetryAfterDeletionFailureBeforeSubmittingCommand()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry failed = CreateEntry("acme", "Acme", TenantStatus.Failed) with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = "wf-1",
            AllowProvisioningRetry = false,
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-acme", cancellationToken: Arg.Any<CancellationToken>())
            .Returns((failed, "etag-1"));
        TenantRegistryService registry = CreateService(daprClient, commandStore);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            registry.RegisterOrGetTenantEntryAsync(
                "acme", "Acme", "wf-new", OperatorPrincipal, OperatorIdentityFingerprint, OperatorArtifactRevision, "wf-1", CancellationToken.None));

        commandStore.AcceptedCommands.ShouldBeEmpty();
        daprClient.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(DaprClient.GetStateAndETagAsync));
    }

    [Theory]
    [InlineData(TenantStatus.Active, null)]
    [InlineData(TenantStatus.Active, "system:another-operator")]
    [InlineData(TenantStatus.Provisioning, null)]
    [InlineData(TenantStatus.Provisioning, "system:another-operator")]
    public async Task RegisterOrGetTenantEntryAsync_DuplicateReportsAlreadyExistsRegardlessOfProvisioningOwner(
        TenantStatus status, string? previousOwner)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry existing = CreateEntry("acme", "Acme Corp", status,
            status == TenantStatus.Provisioning ? "wf-current" : null);
        if (previousOwner is not null)
        {
            existing = existing with
            {
                InitiatingPrincipal = previousOwner,
                InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
                OperatorArtifactRevision = OperatorArtifactRevision,
                ProvisioningAttemptId = "wf-current",
                AllowProvisioningRetry = false,
            };
        }

        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme")
            .Returns((existing, "etag-1"));
        TenantRegistryService registry = CreateService(daprClient, commandStore);

        InvalidOperationException rejection = await Should.ThrowAsync<InvalidOperationException>(() => registry.RegisterOrGetTenantEntryAsync(
            "acme", "Acme Corp", "wf-new", OperatorPrincipal, OperatorIdentityFingerprint, OperatorArtifactRevision, null, CancellationToken.None));

        rejection.Message.ShouldBe("TENANT_ALREADY_EXISTS");
        commandStore.AcceptedCommands.ShouldBeEmpty();
        daprClient.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(DaprClient.GetStateAndETagAsync));
    }

    [Theory]
    [InlineData(TenantStatus.Active)]
    [InlineData(TenantStatus.Provisioning)]
    [InlineData(TenantStatus.Failed)]
    [InlineData(TenantStatus.Deleting)]
    public async Task UpdateTenantStatusAsync_OlderAttemptIsRefusedBeforeCommandsOrWrites(TenantStatus status)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        CapturingCommandStore commandStore = new();
        TenantRegistryEntry winner = CreateEntry("acme", "Acme Corp", status, "wf-winner") with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = "wf-winner",
        };
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-acme", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns((winner, "winner-etag"));
        TenantRegistryService registry = CreateService(daprClient, commandStore);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            registry.UpdateTenantStatusAsync("acme", TenantStatus.Failed, CancellationToken.None, "wf-loser", OperatorPrincipal));

        commandStore.AcceptedCommands.ShouldBeEmpty();
        daprClient.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(DaprClient.GetStateAndETagAsync));
    }

    [Theory]
    [InlineData("other-tenant", "wf-1")]
    [InlineData("acme", "other-workflow")]
    public async Task InitializeTenantRegistryActivity_RequiresIndependentBindingsBeforeAnyRead(string tenant, string contextAttempt)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(contextAttempt);
        var activity = new InitializeTenantRegistryActivity(
            CreateService(daprClient), Substitute.For<ILogger<InitializeTenantRegistryActivity>>());

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(
            context, new InitializeTenantRegistryInput("acme", "Acme Corp", "wf-1", OperatorPrincipal, OperatorArtifactRevision)
            {
                BoundTenantId = tenant,
                InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            }));

        error.Message.ShouldBe("OPERATOR_FORBIDDEN");
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateTenantStatusAsync_StaleRegistryDeletionOwnerCannotCommitFailureOrRollback(bool rollback)
    {
        const string tenant = "acme";
        const string originalAttempt = "provision-acme-1";
        const string staleOwner = "delete-acme-1";
        const string currentOwner = "delete-acme-2";
        CancellationToken ct = TestContext.Current.CancellationToken;
        var store = new InMemoryMemoriesCommandStore();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        RegisterTenantCommand register = new(tenant, "Acme", now)
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = originalAttempt,
        };
        (await store.CommitTenantLifecycleAsync(tenant, register, OperatorPrincipal, ct)).ShouldNotBeNull();
        UpdateTenantLifecycleStatusCommand activate = new(tenant, TenantStatus.Active, now)
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = originalAttempt,
        };
        (await store.CommitTenantLifecycleAsync(tenant, activate, OperatorPrincipal, ct)).ShouldNotBeNull();
        UpdateTenantLifecycleStatusCommand firstClaim = activate with
        {
            Status = TenantStatus.Deleting,
            InitiatingPrincipal = null,
            DeletionEvidence = new(tenant, "system:deleter", new string('B', 64), 1),
            ExpectedDeletionSourceStatus = TenantStatus.Active,
            DeletionWorkflowInstanceId = staleOwner,
        };
        (await store.CommitTenantLifecycleAsync(tenant, firstClaim, staleOwner, ct)).ShouldNotBeNull();
        UpdateTenantLifecycleStatusCommand reclaim = firstClaim with
        {
            ExpectedDeletionSourceStatus = TenantStatus.Deleting,
            DeletionWorkflowInstanceId = currentOwner,
            ExpectedDeletionWorkflowInstanceId = staleOwner,
        };
        (await store.CommitTenantLifecycleAsync(tenant, reclaim, currentOwner, ct)).ShouldNotBeNull();
        TenantRegistryEntry staleRow = CreateEntry(tenant, "Acme", TenantStatus.Deleting, staleOwner) with
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = originalAttempt,
            DeletionWorkflowInstanceId = staleOwner,
            DeletionEvidence = firstClaim.DeletionEvidence,
            AllowProvisioningRetry = false,
        };
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: ct)
            .Returns((staleRow, "stale-etag"));
        TenantRegistryService registry = CreateService(daprClient, store);

        await Should.ThrowAsync<InvalidOperationException>(() => registry.UpdateTenantStatusAsync(
            tenant, rollback ? TenantStatus.Active : TenantStatus.Failed, ct, staleOwner, isDeletionSchedulingRollback: rollback));

        daprClient.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(nameof(DaprClient.GetStateAndETagAsync));
        (await store.CommitTenantLifecycleAsync(tenant, reclaim, currentOwner, ct))
            .ShouldNotBeNull().DeletionWorkflowInstanceId.ShouldBe(currentOwner);
    }

    private static async Task<TenantInfo> RegisterAsync(TenantRegistryService service)
        => (await service.RegisterOrGetTenantEntryAsync(
            "acme", "Acme Corp", "wf-1", OperatorPrincipal, OperatorIdentityFingerprint, OperatorArtifactRevision, null, CancellationToken.None)).Tenant;

    private sealed class ListLogger<TCategory>(List<(LogLevel Level, EventId EventId, string Message)> sink) : ILogger<TCategory>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => sink.Add((logLevel, eventId, formatter(state, exception)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegisterOrGetTenantEntryAsync_ProjectsOnlyTheCommittedGrantAfterRegistrationResponseLoss(bool isReplacement)
    {
        const string tenant = "acme";
        const string firstAttempt = "wf-1";
        const string replacementAttempt = "wf-2";
        CancellationToken ct = TestContext.Current.CancellationToken;
        string attempt = isReplacement ? replacementAttempt : firstAttempt;
        string? predecessor = isReplacement ? firstAttempt : null;
        IReadOnlyList<string> grant = ["app-a", "app-b"];
        var store = new InMemoryMemoriesCommandStore();
        var registration = new RegisterTenantCommand(tenant, "Acme", DateTimeOffset.UtcNow)
        {
            InitiatingPrincipal = OperatorPrincipal,
            InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
            OperatorArtifactRevision = OperatorArtifactRevision,
            ProvisioningAttemptId = firstAttempt,
            GrantAppIds = grant,
        };
        (await store.CommitTenantLifecycleAsync(tenant, registration, OperatorPrincipal, ct)).ShouldNotBeNull();
        StoredTenantRegistryEntry? projected = null;
        if (isReplacement)
        {
            var failure = new UpdateTenantLifecycleStatusCommand(tenant, TenantStatus.Failed, DateTimeOffset.UtcNow)
            {
                InitiatingPrincipal = OperatorPrincipal,
                InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
                OperatorArtifactRevision = OperatorArtifactRevision,
                ProvisioningAttemptId = firstAttempt,
                GrantAppIds = grant,
            };
            (await store.CommitTenantLifecycleAsync(tenant, failure, OperatorPrincipal, ct)).ShouldNotBeNull();
            projected = new StoredTenantRegistryEntry(new(tenant, "Acme", TenantStatus.Failed, registration.RegisteredAt),
                null, InitiatingPrincipal: OperatorPrincipal, OperatorArtifactRevision: OperatorArtifactRevision)
            {
                InitiatingIdentityFingerprint = OperatorIdentityFingerprint,
                ProvisioningAttemptId = firstAttempt,
                AllowProvisioningRetry = true,
                GrantAppIds = grant,
            };

            // EventStore committed the replacement but the registry transaction did not run.
            (await store.CommitTenantLifecycleAsync(tenant, registration with
            {
                ProvisioningAttemptId = replacementAttempt,
                ExpectedPreviousProvisioningAttemptId = firstAttempt,
            }, OperatorPrincipal, ct)).ShouldNotBeNull();
        }

        DaprClient dapr = Substitute.For<DaprClient>();
        dapr.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", "tenant-registry-acme", cancellationToken: ct)
            .Returns((projected, isReplacement ? "etag-1" : string.Empty));
        TenantRegistryService registry = CreateService(dapr, store);

        (await Should.ThrowAsync<InvalidOperationException>(() => registry.RegisterOrGetTenantEntryAsync(
                tenant, "Acme", attempt, OperatorPrincipal, OperatorIdentityFingerprint, OperatorArtifactRevision,
                predecessor, ct, ["app-a"]))).Message.ShouldBe("PROVISIONING_IDENTITY_MISMATCH");
        await dapr.DidNotReceive().ExecuteStateTransactionAsync("statestore",
            Arg.Any<IReadOnlyList<StateTransactionRequest>>(), metadata: null!, cancellationToken: ct);

        TenantRegistryEntry recovered = await registry.RegisterOrGetTenantEntryAsync(
            tenant, "Acme", attempt, OperatorPrincipal, OperatorIdentityFingerprint, OperatorArtifactRevision, predecessor, ct, grant);

        recovered.ProvisioningAttemptId.ShouldBe(attempt);
        recovered.GrantAppIds.ShouldBe(grant);
        recovered.MaterializedGrantAppIds.ShouldBeNull();
        await dapr.Received(1).ExecuteStateTransactionAsync("statestore",
            Arg.Is<IReadOnlyList<StateTransactionRequest>>(requests =>
                Deserialize<StoredTenantRegistryEntry>(requests[0]).GrantAppIds!.SequenceEqual(grant, StringComparer.Ordinal)),
            metadata: null!, cancellationToken: ct);
    }

    private static TenantRegistryEntry CreateEntry(
        string tenantId,
        string displayName,
        TenantStatus status,
        string? workflowInstanceId = null,
        DateTimeOffset? lastUpdated = null)
        => new(
            new TenantInfo(tenantId, displayName, status, DateTimeOffset.UtcNow),
            workflowInstanceId,
            lastUpdated ?? DateTimeOffset.UtcNow);

    private static T Deserialize<T>(StateTransactionRequest request)
        => JsonSerializer.Deserialize<T>(request.Value, MemoriesJsonContext.Options)!;

    private sealed class CapturingCommandStore(List<string>? operationLog = null) : IMemoriesCommandStore
    {
        public List<object> AcceptedCommands { get; } = [];

        public List<string> ActorIds { get; } = [];

        public async Task<TenantProvisioningReceipt?> CommitTenantLifecycleAsync<TCommand>(
            string tenantId,
            TCommand command,
            string actorId,
            CancellationToken cancellationToken)
            where TCommand : IMemoriesCommandContract
        {
            _ = await AcceptAsync(tenantId, command, actorId, cancellationToken);
            return command switch
            {
                RegisterTenantCommand register => new(tenantId, register.InitiatingPrincipal!,
                    register.OperatorArtifactRevision!.Value, register.ProvisioningAttemptId!, TenantStatus.Provisioning,
                    register.DisplayName, register.RegisteredAt, false)
                {
                    InitiatingIdentityFingerprint = register.InitiatingIdentityFingerprint,
                },
                UpdateTenantLifecycleStatusCommand update => new(tenantId, OperatorPrincipal,
                    update.OperatorArtifactRevision!.Value, update.ProvisioningAttemptId!, update.Status,
                    "Acme Corp", update.UpdatedAt, update.InitiatingPrincipal is not null
                        && update.Status is TenantStatus.Failed or TenantStatus.CompensationFailed)
                {
                    InitiatingIdentityFingerprint = update.InitiatingIdentityFingerprint,
                    DeletionWorkflowInstanceId = update.DeletionWorkflowInstanceId,
                    DeletionEvidence = update.DeletionEvidence,
                },
                _ => null,
            };
        }

        public Task<string> AcceptAsync<TCommand>(
            string tenantId,
            TCommand command,
            string actorId,
            CancellationToken cancellationToken)
            where TCommand : IMemoriesCommandContract
        {
            operationLog?.Add($"accept:{TCommand.CommandType}");
            AcceptedCommands.Add(command);
            ActorIds.Add(actorId);
            return Task.FromResult($"{TCommand.CommandType}:{command.AggregateId}");
        }
    }

    private static TenantRegistryService CreateService(
        DaprClient daprClient,
        IMemoriesCommandStore? commandStore = null,
        TenantReadCacheOptions? cacheOptions = null,
        TimeProvider? timeProvider = null)
    {
        ILogger<TenantRegistryService> logger = Substitute.For<ILogger<TenantRegistryService>>();
        return new TenantRegistryService(
            daprClient,
            logger,
            commandStore,
            Options.Create(cacheOptions ?? new TenantReadCacheOptions()),
            timeProvider ?? TimeProvider.System);
    }
}
