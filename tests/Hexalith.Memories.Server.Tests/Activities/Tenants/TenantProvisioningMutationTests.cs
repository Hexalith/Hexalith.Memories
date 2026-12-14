// <copyright file="TenantProvisioningMutationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Activities.Tenants;

using Dapr;
using Dapr.Client;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tests.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Tenants;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public sealed class TenantProvisioningMutationTests
{
    private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();

    private const string TenantId = "test-tenant";
    private const string AttemptId = "provision-test-tenant-original";
    private const string OtherTenant = "control-tenant";
    private const string OtherAttempt = "provision-control-tenant-original";
    private const string Principal = "system:tenant-operator";
    private static readonly string Fingerprint = new('A', 64);
    private const long Revision = 42;

    [Fact]
    public async Task PausedActivityFencesDuplicateTerminalAndSuccessorWhileOtherTenantProceeds()
    {
        InMemoryMemoriesCommandStore authoritative = new();
        IMemoriesCommandStore observed = ObserveStatusCommands(authoritative);
        DaprClient dapr = Substitute.For<DaprClient>();
        Func<StoredTenantRegistryEntry> tenantRow = InstallRow(dapr, await RegisterAsync(authoritative, TenantId, AttemptId));
        Func<StoredTenantRegistryEntry> otherRow = InstallRow(dapr, await RegisterAsync(authoritative, OtherTenant, OtherAttempt));
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, observed);

        // Pause inside the NL retry coverage command, before the syntactic index is created.
        TaskCompletionSource<RedisResult> coverage = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var (activity, db) = CreateActivity(registry, coverage.Task);
        var (otherActivity, _) = CreateActivity(registry, Task.FromResult(RedisResult.Create(1L)));
        TenantProvisioningInput input = new(TenantId, "Tenant");
        WorkflowActivityContext context = CreateContext(AttemptId);
        Task<bool> running = activity.RunAsync(context, input);
        try
        {
            running.IsCompleted.ShouldBeFalse();
            tenantRow().ProvisioningMutationToken.ShouldNotBeNullOrEmpty();
            (await Should.ThrowAsync<TenantProvisioningProjectionException>(() => activity.RunAsync(context, input)))
                .Message.ShouldBe(TenantRegistryService.ProvisioningMutationBusy);
            _ = db.Received(1).ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>());
            db.ReceivedCalls().ShouldNotContain(call => call.GetMethodInfo().Name == nameof(IDatabase.Execute));

            (await Should.ThrowAsync<TenantProvisioningProjectionException>(() => UpdateStatusAsync(registry, TenantStatus.Failed)))
                .Message.ShouldBe(TenantRegistryService.ProvisioningMutationBusy);
            tenantRow().ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);
            tenantRow().ProvisioningMutationToken.ShouldNotBeNull();
            await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input));
            await Should.ThrowAsync<InvalidOperationException>(() => registry.RegisterOrGetTenantEntryAsync(
                TenantId, "Tenant", "successor", Principal, Fingerprint, Revision, AttemptId, CancellationToken.None));
            await Should.ThrowAsync<InvalidOperationException>(() => registry.RemoveTenantAsync(TenantId, CancellationToken.None));
            observed.ReceivedCalls().ShouldBeEmpty();

            (await otherActivity.RunAsync(CreateContext(OtherAttempt), new TenantProvisioningInput(OtherTenant, "Control")))
                .ShouldBeTrue();
            otherRow().ProvisioningMutationToken.ShouldBeNull();
            tenantRow().ProvisioningMutationToken.ShouldNotBeNull();
        }
        finally
        {
            coverage.TrySetResult(RedisResult.Create(1L));
            await running;
        }

        tenantRow().ProvisioningMutationToken.ShouldBeNull();
        tenantRow().ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);
        await UpdateStatusAsync(registry, TenantStatus.Failed);
        tenantRow().Tenant.Status.ShouldBe(TenantStatus.Failed);
        tenantRow().ProvisioningTerminalSeal.ShouldBeNull();
        otherRow().Tenant.Status.ShouldBe(TenantStatus.Provisioning);
        _ = observed.Received(1).CommitTenantLifecycleAsync(TenantId,
            Arg.Is<UpdateTenantLifecycleStatusCommand>(command => command.ProvisioningAttemptId == AttemptId && command.Status == TenantStatus.Failed),
            Principal, CancellationToken.None);

        dapr.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index")
            .Returns((new List<string>([TenantId, OtherTenant]), "index-etag"));
        TenantRegistryEntry successor = await registry.RegisterOrGetTenantEntryAsync(
            TenantId, "Tenant", "successor", Principal, Fingerprint, Revision, AttemptId, CancellationToken.None);
        successor.ProvisioningAttemptId.ShouldBe("successor");
        tenantRow().WorkflowInstanceId.ShouldBe("successor");
        tenantRow().ProvisioningMutationToken.ShouldBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input));
        _ = db.Received(1).ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompensationFencesDelayedCreateUntilAnotherAttemptOwnsTheTenant(bool startsWithBusySlot)
    {
        InMemoryMemoriesCommandStore authoritative = new();
        DaprClient dapr = Substitute.For<DaprClient>();
        Func<StoredTenantRegistryEntry> row = InstallRow(dapr, await RegisterAsync(authoritative, TenantId, AttemptId));
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, authoritative);
        TenantProvisioningInput input = new(TenantId, "Tenant");
        WorkflowActivityContext context = CreateContext(AttemptId);
        var (provision, db) = CreateActivity(registry, Task.FromResult(RedisResult.Create(1L)));
        bool indexExists = false;
        RedisResult CreateIndex()
        {
            indexExists = true;
            return RedisResult.Create((RedisValue)"OK");
        }

        RedisResult DropIndex()
        {
            row().ProvisioningCompensationStarted.ShouldBe(true);
            row().ProvisioningMutationToken.ShouldNotBeNull();
            indexExists = false;
            return RedisResult.Create((RedisValue)"OK");
        }

        db.Execute("FT.CREATE", Arg.Any<object[]>()).Returns(_ => CreateIndex());
        db.Execute("FT.CREATE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>()).Returns(_ => CreateIndex());
        db.Execute("FT.DROPINDEX", Arg.Any<object[]>()).Returns(_ => DropIndex());
        db.Execute("FT.DROPINDEX", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>()).Returns(_ => DropIndex());
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase().Returns(db);
        var compensate = new DeleteRediSearchIndexActivity(redis, registry, NullLogger<DeleteRediSearchIndexActivity>.Instance);

        (await provision.RunAsync(context, input)).ShouldBeTrue();
        indexExists.ShouldBeTrue();
        if (startsWithBusySlot)
        {
            string pendingToken = await registry.AcquireProvisioningMutationAsync(
                TenantId, AttemptId, isCompensation: false, CancellationToken.None);
            (await Should.ThrowAsync<TenantProvisioningProjectionException>(() => compensate.RunAsync(context, input)))
                .Message.ShouldBe(TenantRegistryService.ProvisioningMutationBusy);
            row().ProvisioningCompensationStarted.ShouldBe(true);
            row().ProvisioningMutationToken.ShouldBe(pendingToken);
            row().ProvisioningTerminalSeal.ShouldBeNull();
            indexExists.ShouldBeTrue();

            var recovery = new ReconcileTenantProvisioningMutationActivity(registry);
            ReconcileTenantProvisioningMutationInput request = new(TenantId, AttemptId, Principal, TerminalStatus: null);
            (await recovery.RunAsync(context, request)).ShouldBe(pendingToken);
            await recovery.RunAsync(context, request with { MutationToken = "superseded-token" });
            row().ProvisioningMutationToken.ShouldBe(pendingToken);
            await recovery.RunAsync(context, request with { MutationToken = pendingToken });

            row().ProvisioningMutationToken.ShouldBeNull();
            await Should.ThrowAsync<InvalidOperationException>(() => provision.RunAsync(context, input));
        }

        (await compensate.RunAsync(context, input)).ShouldBeTrue();
        indexExists.ShouldBeFalse();
        row().ProvisioningCompensationStarted.ShouldBe(true);
        row().ProvisioningMutationToken.ShouldBeNull();
        row().ProvisioningTerminalSeal.ShouldBeNull();

        db.ClearReceivedCalls();
        await Should.ThrowAsync<InvalidOperationException>(() => provision.RunAsync(context, input));
        db.ReceivedCalls().ShouldBeEmpty();
        indexExists.ShouldBeFalse();

        await UpdateStatusAsync(registry, TenantStatus.Failed);
        row().ProvisioningCompensationStarted.ShouldBeNull();
        const string Successor = "provision-test-tenant-successor";
        dapr.GetStateAndETagAsync<List<string>?>("statestore", "tenant-registry-index")
            .Returns((new List<string>([TenantId]), "index-etag"));
        await registry.RegisterOrGetTenantEntryAsync(TenantId, "Tenant", Successor, Principal, Fingerprint, Revision, AttemptId, CancellationToken.None);
        (await provision.RunAsync(CreateContext(Successor), input)).ShouldBeTrue();
        indexExists.ShouldBeTrue();
    }

    [Fact]
    public async Task UncertainDeliveryPinsSlotUntilExactReconciliationAndSealedProjectionCanReplay()
    {
        InMemoryMemoriesCommandStore authoritative = new();
        IMemoriesCommandStore observed = ObserveStatusCommands(authoritative);
        DaprClient dapr = Substitute.For<DaprClient>();
        bool blockTerminalProjection = true;
        Func<StoredTenantRegistryEntry> row = InstallRow(dapr, await RegisterAsync(authoritative, TenantId, AttemptId),
            allowWrite: entry => entry.Tenant.Status != TenantStatus.Failed || !blockTerminalProjection);
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, observed);
        WorkflowActivityContext context = CreateContext(AttemptId);
        TenantProvisioningInput input = new(TenantId, "Tenant");
        var (activity, db) = CreateActivity(registry, Task.FromException<RedisResult>(new TimeoutException("No Redis reply")));
        await Should.ThrowAsync<TimeoutException>(() => activity.RunAsync(context, input));
        string token = row().ProvisioningMutationToken.ShouldNotBeNull();
        await Should.ThrowAsync<TenantProvisioningProjectionException>(() => activity.RunAsync(context, input));
        _ = db.Received(1).ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>());

        var recovery = new ReconcileTenantProvisioningMutationActivity(registry);
        ReconcileTenantProvisioningMutationInput request = new(TenantId, AttemptId, Principal, TenantStatus.Failed);
        (await recovery.RunAsync(context, request)).ShouldBeNull();
        await recovery.RunAsync(context, request with { MutationToken = token });
        row().ProvisioningMutationToken.ShouldBe(token);
        row().ProvisioningTerminalSeal.ShouldBeNull();

        await Should.ThrowAsync<TenantProvisioningProjectionException>(() => UpdateStatusAsync(registry, TenantStatus.Failed));
        observed.ReceivedCalls().ShouldBeEmpty();
        row().ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);
        (await recovery.RunAsync(context, request)).ShouldBe(token);
        await Should.ThrowAsync<InvalidOperationException>(() => recovery.RunAsync(CreateContext(OtherAttempt), request with { MutationToken = token }));
        await Should.ThrowAsync<InvalidOperationException>(() => recovery.RunAsync(context,
            request with { TerminalStatus = TenantStatus.Active, MutationToken = token }));
        await recovery.RunAsync(context, request with { MutationToken = "superseded-token" });
        row().ProvisioningMutationToken.ShouldBe(token);
        row().ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);

        await recovery.RunAsync(context, request with { MutationToken = token });
        await recovery.RunAsync(context, request with { MutationToken = token });
        row().ProvisioningMutationToken.ShouldBeNull();
        row().ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);

        await Should.ThrowAsync<TenantProvisioningProjectionException>(() => UpdateStatusAsync(registry, TenantStatus.Failed));
        row().Tenant.Status.ShouldBe(TenantStatus.Provisioning);
        row().ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);
        await Should.ThrowAsync<InvalidOperationException>(() => UpdateStatusAsync(registry, TenantStatus.Active));
        await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input));
        _ = db.Received(1).ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>());

        blockTerminalProjection = false;
        await UpdateStatusAsync(registry, TenantStatus.Failed);
        row().Tenant.Status.ShouldBe(TenantStatus.Failed);
        row().ProvisioningTerminalSeal.ShouldBeNull();
        await recovery.RunAsync(context, request with { MutationToken = token });
    }

    [Fact]
    public async Task StaleReleaseAndReconciliationCannotClearAnotherDeliveryInTheSameAttempt()
    {
        InMemoryMemoriesCommandStore authoritative = new();
        DaprClient dapr = Substitute.For<DaprClient>();
        Func<StoredTenantRegistryEntry> row = InstallRow(dapr, await RegisterAsync(authoritative, TenantId, AttemptId));
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, authoritative);
        string resolved = await registry.AcquireProvisioningMutationAsync(TenantId, AttemptId, isCompensation: false, CancellationToken.None);
        await registry.ReleaseProvisioningMutationAsync(TenantId, AttemptId, resolved, CancellationToken.None);
        string current = await registry.AcquireProvisioningMutationAsync(TenantId, AttemptId, isCompensation: true, CancellationToken.None);
        current.ShouldNotBe(resolved);
        await Should.ThrowAsync<TenantProvisioningProjectionException>(() => UpdateStatusAsync(registry, TenantStatus.Failed));

        await Should.ThrowAsync<TenantProvisioningProjectionException>(() => registry.ReleaseProvisioningMutationAsync(
            TenantId, AttemptId, resolved, CancellationToken.None));
        var recovery = new ReconcileTenantProvisioningMutationActivity(registry);
        var request = new ReconcileTenantProvisioningMutationInput(TenantId, AttemptId, Principal, TenantStatus.Failed, resolved);
        await recovery.RunAsync(CreateContext(AttemptId), request);
        await recovery.RunAsync(CreateContext(AttemptId), request with { TerminalStatus = null, MutationToken = current });

        row().ProvisioningMutationToken.ShouldBe(current);
        row().ProvisioningTerminalSeal.ShouldBe(TenantStatus.Failed);
    }

    [Fact]
    public async Task LostGrantAcknowledgmentsReconcileAndDoNotTouchAnotherTenant()
    {
        var authoritative = new InMemoryMemoriesCommandStore();
        DaprClient dapr = Substitute.For<DaprClient>();
        int lostAcknowledgments = 0;
        Func<StoredTenantRegistryEntry> tenantRow = InstallRow(
            dapr, await RegisterAsync(authoritative, TenantId, AttemptId, ["app-a"]), afterWrite: _ =>
            {
                if (++lostAcknowledgments <= 2)
                {
                    throw new DaprException("Acknowledgment lost");
                }
            });
        Func<StoredTenantRegistryEntry> otherRow = InstallRow(
            dapr, await RegisterAsync(authoritative, OtherTenant, OtherAttempt, ["control-app"]));
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, authoritative);
        var materialize = new MaterializeTenantProvisioningGrantActivity(registry);
        var verify = new VerifyTenantProvisioningGrantActivity(registry);
        var remove = new RemoveTenantProvisioningGrantActivity(registry);
        var input = new TenantProvisioningGrantInput(TenantId, AttemptId, Principal);
        var otherInput = new TenantProvisioningGrantInput(OtherTenant, OtherAttempt, Principal);
        WorkflowActivityContext context = CreateContext(AttemptId);
        WorkflowActivityContext otherContext = CreateContext(OtherAttempt);

        await Should.ThrowAsync<TenantProvisioningProjectionException>(() => UpdateStatusAsync(registry, TenantStatus.Active));
        tenantRow().ProvisioningTerminalSeal.ShouldBeNull();
        await materialize.RunAsync(otherContext, otherInput);
        await verify.RunAsync(otherContext, otherInput);

        dapr.ClearReceivedCalls();
        await Should.ThrowAsync<InvalidOperationException>(() => materialize.RunAsync(context, otherInput));
        await Should.ThrowAsync<InvalidOperationException>(() => verify.RunAsync(context, otherInput));
        await Should.ThrowAsync<InvalidOperationException>(() => remove.RunAsync(context, otherInput));
        dapr.ReceivedCalls().ShouldBeEmpty();

        foreach (string foreignTenant in new[] { OtherTenant, "test" })
        {
            // "test" also matches the beginning of "provision-test-tenant-original".
            var foreignInput = input with { TenantId = foreignTenant };
            await Should.ThrowAsync<InvalidOperationException>(() => materialize.RunAsync(context, foreignInput));
            await Should.ThrowAsync<InvalidOperationException>(() => verify.RunAsync(context, foreignInput));
            await Should.ThrowAsync<InvalidOperationException>(() => remove.RunAsync(context, foreignInput));
        }

        dapr.ReceivedCalls().ShouldBeEmpty();

        await Should.ThrowAsync<DaprException>(() => materialize.RunAsync(context, input));
        tenantRow().MaterializedGrantAppIds.ShouldBe(["app-a"]);
        await materialize.RunAsync(context, input);
        await verify.RunAsync(context, input);
        (await registry.HasProvisioningGrantMembershipAsync(TenantId, "app-a", CancellationToken.None)).ShouldBeTrue();
        (await registry.HasProvisioningGrantMembershipAsync(TenantId, "App-a", CancellationToken.None)).ShouldBeFalse();
        (await registry.HasProvisioningGrantMembershipAsync(OtherTenant, "app-a", CancellationToken.None)).ShouldBeFalse();

        await Should.ThrowAsync<DaprException>(() => remove.RunAsync(context, input));
        await remove.RunAsync(context, input);
        await Should.ThrowAsync<InvalidOperationException>(() => materialize.RunAsync(context, input));
        await Should.ThrowAsync<TenantProvisioningProjectionException>(() => UpdateStatusAsync(registry, TenantStatus.Active));
        await UpdateStatusAsync(registry, TenantStatus.Failed);

        tenantRow().GrantAppIds.ShouldBe(["app-a"]);
        tenantRow().MaterializedGrantAppIds.ShouldBeNull();
        tenantRow().Tenant.Status.ShouldBe(TenantStatus.Failed);
        otherRow().MaterializedGrantAppIds.ShouldBe(["control-app"]);
        otherRow().Tenant.Status.ShouldBe(TenantStatus.Provisioning);
        (await registry.HasProvisioningGrantMembershipAsync(TenantId, "app-a", CancellationToken.None)).ShouldBeFalse();
        (await registry.HasProvisioningGrantMembershipAsync(OtherTenant, "control-app", CancellationToken.None)).ShouldBeTrue();

        const string replacement = "provision-test-tenant-replacement";
        await registry.RegisterOrGetTenantEntryAsync(
            TenantId, "Tenant", replacement, Principal, Fingerprint, Revision, AttemptId, CancellationToken.None, ["app-a"]);
        await materialize.RunAsync(CreateContext(replacement), input with { WorkflowInstanceId = replacement });

        await Should.ThrowAsync<InvalidOperationException>(() => materialize.RunAsync(context, input));
        await Should.ThrowAsync<InvalidOperationException>(() => verify.RunAsync(context, input));
        await Should.ThrowAsync<InvalidOperationException>(() => remove.RunAsync(context, input));
        tenantRow().ProvisioningAttemptId.ShouldBe(replacement);
        tenantRow().MaterializedGrantAppIds.ShouldBe(["app-a"]);
        otherRow().MaterializedGrantAppIds.ShouldBe(["control-app"]);
    }

    [Fact]
    public async Task GrantMaterializationRacingWithCompensationCannotRecreateTheGrant()
    {
        var authoritative = new InMemoryMemoriesCommandStore();
        DaprClient dapr = Substitute.For<DaprClient>();
        TaskCompletionSource reachedWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resumeWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<StoredTenantRegistryEntry> row = InstallRow(
            dapr, await RegisterAsync(authoritative, TenantId, AttemptId, ["app-a"]), beforeWrite: candidate =>
            {
                if (candidate.MaterializedGrantAppIds is null)
                {
                    return Task.CompletedTask;
                }

                reachedWrite.SetResult();
                return resumeWrite.Task;
            });
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, authoritative);
        var input = new TenantProvisioningGrantInput(TenantId, AttemptId, Principal);
        var context = CreateContext(AttemptId);
        Task<bool> running = new MaterializeTenantProvisioningGrantActivity(registry).RunAsync(context, input);
        try
        {
            await reachedWrite.Task.WaitAsync(TestContext.Current.CancellationToken);
            await new RemoveTenantProvisioningGrantActivity(registry).RunAsync(context, input);
            row().ProvisioningCompensationStarted.ShouldBe(true);
        }
        finally
        {
            resumeWrite.SetResult();
        }

        await Should.ThrowAsync<InvalidOperationException>(() => running);
        await UpdateStatusAsync(registry, TenantStatus.Failed);
        row().MaterializedGrantAppIds.ShouldBeNull();
        row().GrantAppIds.ShouldBe(["app-a"]);
    }

    private static Task UpdateStatusAsync(TenantRegistryService registry, TenantStatus status)
        => registry.UpdateTenantStatusAsync(TenantId, status, CancellationToken.None, AttemptId, Principal);

    private static IMemoriesCommandStore ObserveStatusCommands(InMemoryMemoriesCommandStore authoritative)
    {
        IMemoriesCommandStore observed = Substitute.For<IMemoriesCommandStore>();
        observed.CommitTenantLifecycleAsync(Arg.Any<string>(), Arg.Any<RegisterTenantCommand>(),
                Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => authoritative.CommitTenantLifecycleAsync(call.ArgAt<string>(0),
                call.Arg<RegisterTenantCommand>(), call.ArgAt<string>(2), call.Arg<CancellationToken>()));
        observed.CommitTenantLifecycleAsync(Arg.Any<string>(), Arg.Any<UpdateTenantLifecycleStatusCommand>(),
                Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => authoritative.CommitTenantLifecycleAsync(call.ArgAt<string>(0),
                call.Arg<UpdateTenantLifecycleStatusCommand>(), call.ArgAt<string>(2), call.Arg<CancellationToken>()));
        return observed;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AmendmentRecoversLostProjectionResponseWithoutRebasingOrRestoringProvisioning(bool writeApplied)
    {
        var store = new InMemoryMemoriesCommandStore();
        DaprClient dapr = Substitute.For<DaprClient>();
        TenantRegistryEntry initial = await ActivateAsync(store);
        int writes = 0;
        Func<StoredTenantRegistryEntry> row = InstallRow(dapr, initial,
            allowWrite: _ => writeApplied || ++writes > 1,
            afterWrite: _ =>
            {
                if (writeApplied && ++writes == 1)
                {
                    throw new TimeoutException();
                }
            });
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, store);
        TenantGrantWorkflowInput input = Amendment().Protect(_protection);
        var reader = Substitute.For<IOperatorIdentityArtifactReader>();
        reader.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(Authority(Revision));
        var activity = new AmendTenantGrantActivity(registry, reader, _protection);
        if (writeApplied)
        {
            await Should.ThrowAsync<TimeoutException>(() => activity.RunAsync(CreateContext(input.InstanceId()), input));
        }
        else
        {
            (await activity.RunAsync(CreateContext(input.InstanceId()), input)).ShouldBe(TenantGrantOutcome.Unconfirmed);
        }

        reader.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(Authority(Revision + 1));
        TenantGrantWorkflowInput retry = (input with
        {
            Command = input.Command with { OperatorArtifactRevision = Revision + 1 },
            AttemptId = "retry",
        }).Protect(_protection);
        (await activity.RunAsync(CreateContext(retry.InstanceId()), retry)).ShouldBe(TenantGrantOutcome.Verified);
        (await activity.RunAsync(CreateContext(input.InstanceId()), input)).ShouldBe(TenantGrantOutcome.Verified);
        writes.ShouldBe(writeApplied ? 1 : 2);
        row().LatestGrantAmendment.ShouldNotBeNull().Revision.ShouldBe(1);
        row().LatestGrantAmendment!.Amendment.OperatorArtifactRevision.ShouldBe(Revision);
        row().GrantAppIds.ShouldBe(["app-a"]);
        row().MaterializedGrantAppIds.ShouldBe(["app-b"]);
        (await registry.HasProvisioningGrantMembershipAsync(TenantId, "app-a", CancellationToken.None)).ShouldBeFalse();
        (await registry.HasProvisioningGrantMembershipAsync(TenantId, "app-b", CancellationToken.None)).ShouldBeTrue();

        await Should.ThrowAsync<TenantProvisioningProjectionException>(() =>
            registry.UpdateTenantStatusAsync(TenantId, TenantStatus.Active, CancellationToken.None, AttemptId, Principal));
        await Should.ThrowAsync<InvalidOperationException>(() =>
            registry.MaterializeProvisioningGrantAsync(TenantId, AttemptId, Principal, CancellationToken.None));
        row().MaterializedGrantAppIds.ShouldBe(["app-b"]);
    }

    [Fact]
    public async Task SubstitutedTenantOrOperationRefusedBeforeEitherTenantRead()
    {
        TenantGrantWorkflowInput input = Amendment().Protect(_protection);
        DaprClient dapr = Substitute.For<DaprClient>();
        var store = Substitute.For<IMemoriesCommandStore>();
        var reader = Substitute.For<IOperatorIdentityArtifactReader>();
        var activity = new AmendTenantGrantActivity(new(dapr, NullLogger<TenantRegistryService>.Instance, store), reader, _protection);
        WorkflowContext workflow = Substitute.For<WorkflowContext>();
        workflow.InstanceId.Returns(input.InstanceId());
        TenantGrantWorkflowInput[] substitutions =
        [
            input with { Command = input.Command with { TenantId = OtherTenant } },
            input with { Command = input.Command with { InitiatingPrincipal = "system:someone-else" } },
            input with { Operation = OperatorLifecycleOperation.TenantProvisioning },
            input with { Identity = new("https://issuer.example", "other") },
        ];
        foreach (var substituted in substitutions)
        {
            (await new TenantGrantAmendmentWorkflow().RunAsync(workflow, substituted)).ShouldBe(TenantGrantOutcome.Unconfirmed);
            (await activity.RunAsync(CreateContext(input.InstanceId()), substituted)).ShouldBe(TenantGrantOutcome.Unconfirmed);
        }

        // The attacker can choose a fresh workflow ID matching the forged payload, but cannot mint a proof.
        var forged = input with { Command = input.Command with { TenantId = OtherTenant } };
        forged.IsBoundTo(forged.InstanceId()).ShouldBeTrue();
        (await activity.RunAsync(CreateContext(forged.InstanceId()), forged)).ShouldBe(TenantGrantOutcome.Unconfirmed);
        (await activity.RunAsync(CreateContext(input.InstanceId()), input with { AdmissionProof = null }))
            .ShouldBe(TenantGrantOutcome.Unconfirmed);
        reader.ReceivedCalls().ShouldBeEmpty();
        dapr.ReceivedCalls().ShouldBeEmpty();
        store.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("revoked")]
    [InlineData("removed-workload")]
    [InlineData("revoked-after-commit")]
    [InlineData("receipt")]
    [InlineData("deletion")]
    public async Task AmendmentRejectsMissingAuthorityMismatchedReceiptAndConcurrentDeletion(string scenario)
    {
        var backing = new InMemoryMemoriesCommandStore();
        var store = Substitute.For<IMemoriesCommandStore>();
        TenantRegistryEntry initial = await ActivateAsync(backing);
        DaprClient dapr = Substitute.For<DaprClient>();
        Func<StoredTenantRegistryEntry> row = InstallRow(dapr, initial);
        var registry = new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance, store);
        TenantGrantWorkflowInput input = Amendment().Protect(_protection);
        var reader = Substitute.For<IOperatorIdentityArtifactReader>();
        bool committed = false;
        reader.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(_ => Authority(Revision,
            revoked: scenario == "revoked" || (scenario == "revoked-after-commit" && committed),
            removeWorkload: scenario == "removed-workload"));
        store.CommitGrantAmendmentAsync(input.Command, Arg.Any<CancellationToken>()).Returns(async Task<TenantGrantAmendedEvent?> (_) =>
        {
            TenantGrantAmendedEvent result = (await backing.CommitGrantAmendmentAsync(input.Command, CancellationToken.None))
                .ShouldNotBeNull();
            committed = true;
            if (scenario == "deletion")
            {
                // A concurrent deletion takes the ETag before this activity can project its receipt.
                StoredTenantRegistryEntry current = row();
                (await dapr.TrySaveStateAsync("statestore", $"tenant-registry-{TenantId}",
                    current with { Tenant = current.Tenant with { Status = TenantStatus.Deleting } }, "0",
                    new StateOptions { Concurrency = ConcurrencyMode.FirstWrite })).ShouldBeTrue();
            }

            return scenario == "receipt" ? result with { AppIds = ["foreign"] } : result;
        });
        var activity = new AmendTenantGrantActivity(registry, reader, _protection);
        (await activity.RunAsync(CreateContext(input.InstanceId()), input)).ShouldBe(TenantGrantOutcome.Unconfirmed);
        committed.ShouldBe(scenario is not ("revoked" or "removed-workload"));
        row().Tenant.Status.ShouldBe(scenario == "deletion" ? TenantStatus.Deleting : TenantStatus.Active);
        row().LatestGrantAmendment.ShouldBeNull();
        row().MaterializedGrantAppIds.ShouldBe(["app-a"]);
    }

    private static TenantGrantWorkflowInput Amendment()
    {
        OperatorPrincipalIdentity identity = new("https://issuer.example", "grant");
        return new(new(TenantId, new("change", 0, ["app-b"], ["app-a"]), ["app-a"], "system:grant",
            ProvisioningInitiationEvidence.FingerprintIdentity(identity), Revision),
            identity, OperatorLifecycleOperation.GrantAmendment, "first");
    }

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> Authority(
        long revision, bool revoked = false, bool removeWorkload = false)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        OperatorIdentityArtifact artifact = OperatorIdentityArtifactValidationTests.CreateValidArtifact(
            revision, now.AddMinutes(-1), now.AddHours(1),
            workloads: removeWorkload ? [new("app-b", "system:b", false, [])]
                : [new("app-a", "system:a", false, []), new("app-b", "system:b", false, [])],
            humanOperators: [new("https://issuer.example", "grant", "system:grant", true,
                [revoked ? OperatorLifecycleOperation.TenantProvisioning : OperatorLifecycleOperation.GrantAmendment])],
            channelRoutes: []);
        return OperatorIdentityArtifactValidator.ParseAndValidate(OperatorIdentityArtifactJson.Serialize(artifact), now);
    }

    private static async Task<TenantRegistryEntry> ActivateAsync(InMemoryMemoriesCommandStore store)
    {
        TenantRegistryEntry initial = await RegisterAsync(store, TenantId, AttemptId, ["app-a"]);
        var activate = new UpdateTenantLifecycleStatusCommand(TenantId, TenantStatus.Active, initial.LastUpdated)
        {
            InitiatingPrincipal = Principal,
            InitiatingIdentityFingerprint = Fingerprint,
            OperatorArtifactRevision = Revision,
            ProvisioningAttemptId = AttemptId,
            GrantAppIds = initial.GrantAppIds,
        };
        (await store.CommitTenantLifecycleAsync(TenantId, activate, Principal, CancellationToken.None)).ShouldNotBeNull();
        return initial with
        {
            Tenant = initial.Tenant with { Status = TenantStatus.Active },
            WorkflowInstanceId = null,
            MaterializedGrantAppIds = initial.GrantAppIds,
        };
    }

    private static async Task<TenantRegistryEntry> RegisterAsync(
        InMemoryMemoriesCommandStore authoritative, string tenantId, string attemptId, IReadOnlyList<string>? grantAppIds = null)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var registration = new RegisterTenantCommand(tenantId, "Tenant", now)
        {
            InitiatingPrincipal = Principal,
            InitiatingIdentityFingerprint = Fingerprint,
            OperatorArtifactRevision = Revision,
            ProvisioningAttemptId = attemptId,
            GrantAppIds = grantAppIds,
        };
        (await authoritative.CommitTenantLifecycleAsync(tenantId, registration, Principal, CancellationToken.None)).ShouldNotBeNull();
        return new TenantRegistryEntry(new TenantInfo(tenantId, "Tenant", TenantStatus.Provisioning, now), attemptId, now, Principal, Revision)
        {
            InitiatingIdentityFingerprint = Fingerprint,
            ProvisioningAttemptId = attemptId,
            GrantAppIds = grantAppIds,
            AllowProvisioningRetry = false,
        };
    }

    private static Func<StoredTenantRegistryEntry> InstallRow(
        DaprClient dapr, TenantRegistryEntry initial, Func<StoredTenantRegistryEntry, bool>? allowWrite = null,
        Func<StoredTenantRegistryEntry, Task>? beforeWrite = null, Action<StoredTenantRegistryEntry>? afterWrite = null)
    {
        string key = $"tenant-registry-{initial.Tenant.Id}";
        StoredTenantRegistryEntry row = initial;
        int revision = 0;
        dapr.GetStateAsync<StoredTenantRegistryEntry?>("statestore", key, ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>()).Returns(_ => row);
        dapr.GetStateAndETagAsync<StoredTenantRegistryEntry?>("statestore", key, Arg.Any<ConsistencyMode?>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (row, revision.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        dapr.TrySaveStateAsync("statestore", key, Arg.Any<StoredTenantRegistryEntry>(), Arg.Any<string>(),
                Arg.Is<StateOptions>(options => options.Concurrency == ConcurrencyMode.FirstWrite), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                StoredTenantRegistryEntry updated = call.Arg<StoredTenantRegistryEntry>();
                if (beforeWrite is not null)
                {
                    await beforeWrite(updated);
                }

                if (call.ArgAt<string>(3) != revision.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    || allowWrite?.Invoke(updated) == false)
                {
                    return false;
                }

                row = updated;
                revision++;
                afterWrite?.Invoke(updated);
                return true;
            });
        dapr.ExecuteStateTransactionAsync("statestore", Arg.Is<IReadOnlyList<StateTransactionRequest>>(
                requests => requests[0].Key == key), null!, CancellationToken.None)
            .Returns(call =>
            {
                StateTransactionRequest write = call.Arg<IReadOnlyList<StateTransactionRequest>>()[0];
                write.OperationType.ShouldBe(StateOperationType.Upsert);
                write.Options!.Concurrency.ShouldBe(ConcurrencyMode.FirstWrite);
                write.ETag.ShouldBe(revision.ToString(System.Globalization.CultureInfo.InvariantCulture));
                row = System.Text.Json.JsonSerializer.Deserialize<StoredTenantRegistryEntry>(write.Value,
                    MemoriesPersistenceJsonContext.Options).ShouldNotBeNull();
                revision++;
                return Task.CompletedTask;
            });
        return () => row;
    }

    private static WorkflowActivityContext CreateContext(string instanceId)
    {
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(instanceId);
        return context;
    }

    private static (ProvisionRediSearchActivity Activity, IDatabase Database) CreateActivity(
        TenantRegistryService registry, Task<RedisResult> freshCoverage)
    {
        IDatabase db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>()).Returns(freshCoverage);
        db.Execute("FT.CREATE", Arg.Any<object[]>()).Returns(RedisResult.Create((RedisValue)"OK"));
        db.Execute("FT.CREATE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>()).Returns(RedisResult.Create((RedisValue)"OK"));
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase().Returns(db);
        return (new ProvisionRediSearchActivity(redis, registry, NullLogger<ProvisionRediSearchActivity>.Instance), db);
    }
}
