// <copyright file="TenantProvisioningWorkflowTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Workflows;

using System.Text.Json;

using Dapr;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;
public class TenantProvisioningWorkflowTests
{
    private const string OperatorPrincipal = "system:tenant-operator";
    private const long ArtifactRevision = 42;
    private const string TestInstanceId = "provision-tenant-1-123456";
    private const string RetryProjectionEvent = "RetryTenantProvisioningProjection";
    private const string ReconcileMutationEvent = "ReconcileTenantProvisioningMutation";

    [Fact]
    public async Task RunAsync_HappyPath_ShouldPassWorkflowInstanceIdToRegistryActivities()
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        TenantProvisioningWorkflow workflow = new();

        TenantProvisioningResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Active);
        result.ErrorCode.ShouldBeNull();
        _ = context.DidNotReceive().CallActivityAsync<bool>(nameof(ValidateTenantProvisioningGrantActivity), input);
        _ = context.DidNotReceive().CallActivityAsync<bool>(Arg.Any<string>(), Arg.Any<TenantProvisioningGrantInput>(),
            Arg.Any<WorkflowTaskOptions>());

        await context.Received().CallActivityAsync<TenantInfo>(
            nameof(InitializeTenantRegistryActivity),
            Arg.Is<InitializeTenantRegistryInput>(i =>
                i!.TenantId == input.TenantId
                && i.DisplayName == input.DisplayName
                && i.WorkflowInstanceId == TestInstanceId
                && i.InitiatingPrincipal == OperatorPrincipal
                && i.OperatorArtifactRevision == ArtifactRevision
                && i.BoundTenantId == input.TenantId
                && i.InitiatingIdentityFingerprint == input.InitiationEvidence!.IdentityFingerprint),
            Arg.Any<WorkflowTaskOptions>());

        await context.Received().CallActivityAsync<bool>(
            nameof(UpdateTenantStatusActivity),
            Arg.Is<TenantStatusUpdateInput>(i =>
                i!.TenantId == input.TenantId
                && i.Status == TenantStatus.Active
                && i.WorkflowInstanceId == TestInstanceId
                && i.ActorId == OperatorPrincipal),
            Arg.Any<WorkflowTaskOptions>());

        await context.Received(1).CallActivityAsync<bool>(
            nameof(ProvisionRedisVectorActivity),
            new TenantProvisioningInput(input.TenantId, input.DisplayName) { VectorDimensions = input.VectorDimensions },
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_WhenProvisioningFails_ShouldMarkFailedWithWorkflowInstanceId()
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        TenantInfo tenantInfo = new(input.TenantId, input.DisplayName, TenantStatus.Provisioning, DateTimeOffset.UtcNow);
        context.CallActivityAsync<TenantInfo>(
                nameof(InitializeTenantRegistryActivity),
                Arg.Any<InitializeTenantRegistryInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(tenantInfo);
        context.CallActivityAsync<bool>(nameof(ProvisionRediSearchActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(ProvisionRedisVectorActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Throws(CreateTaskFailedException());
        context.CallActivityAsync<bool>(nameof(DeleteRediSearchIndexActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity), Arg.Any<TenantStatusUpdateInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        TenantProvisioningWorkflow workflow = new();

        TenantProvisioningResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Failed);
        await context.Received().CallActivityAsync<bool>(
            nameof(UpdateTenantStatusActivity),
            Arg.Is<TenantStatusUpdateInput>(i =>
                i!.TenantId == input.TenantId
                && i.Status == TenantStatus.Failed
                && i.WorkflowInstanceId == TestInstanceId
                && i.ActorId == OperatorPrincipal),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_WhenVerificationFails_ShouldSerializeCompensatedBackendNames()
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        context.CallActivityAsync<bool>(nameof(VerifyTenantActivity), Arg.Any<TenantProvisioningInput>())
            .Throws(CreateTaskFailedException());
        TenantProvisioningWorkflow workflow = new();

        TenantProvisioningResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Failed);
        JsonSerializer.SerializeToElement(result).GetProperty("compensatedBackends")
            .EnumerateArray().Select(axis => axis.GetString())
            .ShouldBe(["syntactic", "semantic", "graph"]);
    }

    [Theory]
    [InlineData("tenant with spaces")]
    [InlineData("Tenant-1")]
    public async Task RunAsync_InvalidTenantId_ShouldReturnFailedWithErrorCode(string tenantId)
    {
        TenantProvisioningWorkflowInput input = CreateInput(tenantId: tenantId);
        WorkflowContext context = CreateContext();
        TenantProvisioningWorkflow workflow = new();

        TenantProvisioningResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Failed);
        result.ErrorCode.ShouldBe("INVALID_TENANT_ID");
        await context.DidNotReceive().CallActivityAsync<TenantInfo>(
            nameof(InitializeTenantRegistryActivity),
            Arg.Any<InitializeTenantRegistryInput>(),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_MissingDisplayName_ShouldReturnInvalidInputErrorCode()
    {
        TenantProvisioningWorkflowInput input = CreateInput(displayName: string.Empty);
        WorkflowContext context = CreateContext();
        TenantProvisioningWorkflow workflow = new();

        TenantProvisioningResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Failed);
        result.ErrorCode.ShouldBe("INVALID_INPUT");
    }

    [Theory]
    [InlineData(null, 42, OperatorLifecycleOperation.TenantProvisioning, "tenant-1")]
    [InlineData(" ", 42, OperatorLifecycleOperation.TenantProvisioning, "tenant-1")]
    [InlineData("tenant-operator", 42, OperatorLifecycleOperation.TenantProvisioning, "tenant-1")]
    [InlineData("system:", 42, OperatorLifecycleOperation.TenantProvisioning, "tenant-1")]
    [InlineData("system:*", 42, OperatorLifecycleOperation.TenantProvisioning, "tenant-1")]
    [InlineData(OperatorPrincipal, 0, OperatorLifecycleOperation.TenantProvisioning, "tenant-1")]
    [InlineData(OperatorPrincipal, 42, OperatorLifecycleOperation.TenantVerification, "tenant-1")]
    [InlineData(OperatorPrincipal, 42, OperatorLifecycleOperation.TenantProvisioning, "tenant-2")]
    [InlineData(OperatorPrincipal, 42, OperatorLifecycleOperation.TenantProvisioning, "Tenant-1")]
    public async Task RunAsync_InvalidOrMismatchedInitiationEvidence_FailsClosedBeforeRegistryOrBackendCalls(
        string? principal, long revision, OperatorLifecycleOperation operation, string boundTenantId)
    {
        TenantProvisioningWorkflowInput input = CreateInput() with
        {
            InitiationEvidence = new(principal!, revision, operation, boundTenantId)
            {
                Identity = new("issuer", "operator"),
            },
        };
        WorkflowContext context = CreateContext();
        context.ClearReceivedCalls();

        TenantProvisioningResult result = await new TenantProvisioningWorkflow().RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Failed);
        result.ErrorCode.ShouldBe("OPERATOR_FORBIDDEN");
        context.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_LegacyInputWithoutEvidence_FailsClosed()
    {
        const string legacy = """{"tenantId":"tenant-1","displayName":"Tenant One","vectorDimensions":768}""";
        TenantProvisioningWorkflowInput input =
            JsonSerializer.Deserialize<TenantProvisioningWorkflowInput>(legacy, MemoriesJsonContext.Options)!;
        WorkflowContext context = Substitute.For<WorkflowContext>();

        TenantProvisioningResult result = await new TenantProvisioningWorkflow().RunAsync(context, input);

        result.ErrorCode.ShouldBe("OPERATOR_FORBIDDEN");
        context.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_UncertainInitializationWaitsBeforeDispatchAndResumesSameAttempt()
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        var tenantInfo = new TenantInfo(input.TenantId, input.DisplayName, TenantStatus.Provisioning, DateTimeOffset.UtcNow);
        var failure = CreateTaskFailedException(typeof(TenantProvisioningProjectionException), "EventStore outcome unknown.");
        int attempts = 0;
        context.CallActivityAsync<TenantInfo>(nameof(InitializeTenantRegistryActivity), Arg.Any<InitializeTenantRegistryInput>())
            .Returns(_ => ++attempts <= 5 ? Task.FromException<TenantInfo>(failure) : Task.FromResult(tenantInfo));
        TaskCompletionSource<JsonElement> resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        context.WaitForExternalEventAsync<JsonElement>(RetryProjectionEvent, CancellationToken.None)
            .Returns(Task.FromResult(JsonSerializer.SerializeToElement(new { wrong = "shape" })),
                Task.FromResult(JsonSerializer.SerializeToElement("AwaitingProjectionRetry:Active:1")), resume.Task);

        Task<TenantProvisioningResult> running = new TenantProvisioningWorkflow().RunAsync(context, input);

        running.IsCompleted.ShouldBeFalse();
        attempts.ShouldBe(5);
        context.Received(1).SetCustomStatus("AwaitingProjectionRetry:Initialize:1");
        _ = context.Received(3).WaitForExternalEventAsync<JsonElement>(RetryProjectionEvent, CancellationToken.None);
        _ = context.DidNotReceive().CallActivityAsync<bool>(Arg.Any<string>(), Arg.Any<object>(), Arg.Any<WorkflowTaskOptions>());

        resume.SetResult(JsonSerializer.SerializeToElement("AwaitingProjectionRetry:Initialize:1"));

        (await running).Status.ShouldBe(TenantStatus.Active);
        context.Received(1).SetCustomStatus(null);
        _ = context.Received(6).CallActivityAsync<TenantInfo>(nameof(InitializeTenantRegistryActivity),
            new InitializeTenantRegistryInput(input.TenantId, input.DisplayName, TestInstanceId, OperatorPrincipal, ArtifactRevision)
            {
                BoundTenantId = input.TenantId,
                InitiatingIdentityFingerprint = input.InitiationEvidence!.IdentityFingerprint,
            });
        context.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(WorkflowContext.CreateTimer))
            .Select(call => call.GetArguments()[0]).ShouldBe(new object[]
            {
                TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(16),
            });
    }

    [Theory]
    [InlineData("TENANT_ALREADY_EXISTS")]
    [InlineData("PROVISIONING_IDENTITY_MISMATCH")]
    [InlineData("OPERATOR_FORBIDDEN")]
    public async Task RunAsync_DefiniteInitializationRefusalStopsOnFirstFailure(string errorCode)
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        context.CallActivityAsync<TenantInfo>(nameof(InitializeTenantRegistryActivity), Arg.Any<InitializeTenantRegistryInput>())
            .Throws(CreateTaskFailedException(typeof(InvalidOperationException), errorCode));

        TenantProvisioningResult result = await new TenantProvisioningWorkflow().RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Failed);
        result.ErrorCode.ShouldBe(errorCode);
        _ = context.Received(1).CallActivityAsync<TenantInfo>(nameof(InitializeTenantRegistryActivity), Arg.Any<InitializeTenantRegistryInput>());
        _ = context.DidNotReceive().CallActivityAsync<bool>(Arg.Any<string>(), Arg.Any<object>(), Arg.Any<WorkflowTaskOptions>());
        _ = context.DidNotReceive().CreateTimer(Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        context.DidNotReceive().SetCustomStatus(Arg.Any<object>());
    }

    [Theory]
    [InlineData(TenantStatus.Active)]
    [InlineData(TenantStatus.Failed)]
    [InlineData(TenantStatus.CompensationFailed)]
    public async Task RunAsync_TerminalProjectionResumesWithoutRepeatingProvisioningOrCompensation(TenantStatus status)
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        if (status != TenantStatus.Active)
        {
            context.CallActivityAsync<bool>(nameof(VerifyTenantActivity), Arg.Any<TenantProvisioningInput>())
                .Throws(CreateTaskFailedException());
        }

        if (status == TenantStatus.CompensationFailed)
        {
            context.CallActivityAsync<bool>(nameof(DeleteFalkorDbGraphActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
                .Throws(CreateTaskFailedException());
        }

        var failure = CreateTaskFailedException(typeof(DaprException), "Dapr state store unavailable.");
        int attempts = 0;
        context.CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity), Arg.Any<TenantStatusUpdateInput>())
            .Returns(_ => ++attempts <= 6 ? Task.FromException<bool>(failure) : Task.FromResult(true));
        string firstStatus = $"AwaitingProjectionRetry:{status}:1";
        string secondStatus = $"AwaitingProjectionRetry:{status}:2";
        TaskCompletionSource<JsonElement> resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        context.WaitForExternalEventAsync<JsonElement>(RetryProjectionEvent, CancellationToken.None)
            .Returns(Task.FromResult(JsonSerializer.SerializeToElement(firstStatus)),
                Task.FromResult(JsonSerializer.SerializeToElement(firstStatus)), resume.Task);

        Task<TenantProvisioningResult> running = new TenantProvisioningWorkflow().RunAsync(context, input);

        running.IsCompleted.ShouldBeFalse();
        attempts.ShouldBe(6);
        context.Received(1).SetCustomStatus(firstStatus);
        context.Received(1).SetCustomStatus(secondStatus);
        _ = context.Received(3).WaitForExternalEventAsync<JsonElement>(RetryProjectionEvent, CancellationToken.None);

        resume.SetResult(JsonSerializer.SerializeToElement(secondStatus));

        (await running).Status.ShouldBe(status);
        context.Received(2).SetCustomStatus(null);
        _ = context.Received(7).CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity),
            new TenantStatusUpdateInput(input.TenantId, status, TestInstanceId) { ActorId = OperatorPrincipal });
        _ = context.Received(1).CallActivityAsync<TenantInfo>(nameof(InitializeTenantRegistryActivity), Arg.Any<InitializeTenantRegistryInput>());
        string[] expectedResources = status == TenantStatus.Active
            ? [nameof(ProvisionRediSearchActivity), nameof(ProvisionRedisVectorActivity), nameof(ProvisionFalkorDbActivity), nameof(VerifyTenantActivity)]
            : [nameof(ProvisionRediSearchActivity), nameof(ProvisionRedisVectorActivity), nameof(ProvisionFalkorDbActivity), nameof(VerifyTenantActivity),
                nameof(DeleteRediSearchIndexActivity), nameof(DeleteRedisVectorIndexActivity), nameof(DeleteFalkorDbGraphActivity)];
        context.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(WorkflowContext.CallActivityAsync)
            && call.GetArguments()[1] is TenantProvisioningInput)
            .Select(call => (string)call.GetArguments()[0]!).ShouldBe(expectedResources);
    }

    [Fact]
    public async Task RunAsync_MutationRecoveryRejectsStaleSignalsAndRetriesOnlyAuthorizedReconciliation()
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        string firstMarker = "AwaitingMutationReconciliation:Active:1:first-token";
        string nextMarker = "AwaitingMutationReconciliation:Active:2:next-token";
        string retryMarker = "AwaitingProjectionRetry:ReconcileMutation-Active-2:1";
        var busy = CreateTaskFailedException(typeof(TenantProvisioningProjectionException), TenantRegistryService.ProvisioningMutationBusy);
        var daprFailure = CreateTaskFailedException(typeof(DaprException), "Dapr state store unavailable.");
        int projectionAttempts = 0;
        context.CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity), Arg.Any<TenantStatusUpdateInput>())
            .Returns(_ => ++projectionAttempts <= 6 ? Task.FromException<bool>(busy) : Task.FromResult(true));

        const string activity = nameof(ReconcileTenantProvisioningMutationActivity);
        ReconcileTenantProvisioningMutationInput read = new(input.TenantId, TestInstanceId, OperatorPrincipal, TenantStatus.Active);
        context.CallActivityAsync<string?>(activity, read).Returns("first-token", "next-token");
        context.CallActivityAsync<string?>(activity, read with { MutationToken = "first-token" }).Returns(Task.FromResult<string?>(null));
        int reconciliationAttempts = 0;
        context.CallActivityAsync<string?>(activity, read with { MutationToken = "next-token" })
            .Returns(_ => ++reconciliationAttempts <= 3 ? Task.FromException<string?>(daprFailure) : Task.FromResult<string?>(null));
        TaskCompletionSource<JsonElement> authorize = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int signals = 0;
        context.WaitForExternalEventAsync<JsonElement>(ReconcileMutationEvent, CancellationToken.None)
            .Returns(_ => ++signals switch
            {
                1 => Task.FromResult(JsonSerializer.SerializeToElement(new { marker = firstMarker })),
                2 or 3 => Task.FromResult(JsonSerializer.SerializeToElement(firstMarker)),
                4 => Task.FromResult(JsonSerializer.SerializeToElement("AwaitingMutationReconciliation:Failed:2:next-token")),
                _ => authorize.Task,
            });
        context.WaitForExternalEventAsync<JsonElement>(RetryProjectionEvent, CancellationToken.None)
            .Returns(JsonSerializer.SerializeToElement(retryMarker));

        Task<TenantProvisioningResult> running = new TenantProvisioningWorkflow().RunAsync(context, input);
        running.IsCompleted.ShouldBeFalse();
        context.Received(1).SetCustomStatus(firstMarker);
        context.Received(1).SetCustomStatus(nextMarker);
        _ = context.Received(1).CallActivityAsync<string?>(activity, read with { MutationToken = "first-token" });
        _ = context.DidNotReceive().CallActivityAsync<string?>(activity, read with { MutationToken = "next-token" });

        authorize.SetResult(JsonSerializer.SerializeToElement(nextMarker));
        (await running).Status.ShouldBe(TenantStatus.Active);
        context.Received(1).SetCustomStatus(retryMarker);
        _ = context.Received(4).CallActivityAsync<string?>(activity, read with { MutationToken = "next-token" });
        projectionAttempts.ShouldBe(7);
        _ = context.Received(1).CallActivityAsync<bool>(nameof(ProvisionRediSearchActivity),
            Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>());
        _ = context.DidNotReceive().CallActivityAsync<bool>(nameof(DeleteRediSearchIndexActivity),
            Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_UncertainGraphMutationResumesPendingCompensationAndCleansKnownIndexes()
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        context.CallActivityAsync<bool>(nameof(ProvisionFalkorDbActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Throws(CreateTaskFailedException(typeof(TimeoutException), "No graph response."));
        var busy = CreateTaskFailedException(typeof(TenantProvisioningProjectionException), TenantRegistryService.ProvisioningMutationBusy);
        context.CallActivityAsync<bool>(nameof(DeleteRediSearchIndexActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<bool>(busy), Task.FromResult(true));
        context.CallActivityAsync<bool>(nameof(DeleteRedisVectorIndexActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        const string RecoveryActivity = nameof(ReconcileTenantProvisioningMutationActivity);
        ReconcileTenantProvisioningMutationInput recovery = new(input.TenantId, TestInstanceId, OperatorPrincipal, TerminalStatus: null);
        context.CallActivityAsync<string?>(RecoveryActivity, recovery).Returns("graph-token");
        context.CallActivityAsync<string?>(RecoveryActivity, recovery with { MutationToken = "graph-token" }).Returns(Task.FromResult<string?>(null));
        TaskCompletionSource<JsonElement> authorize = new(TaskCreationOptions.RunContinuationsAsynchronously);
        context.WaitForExternalEventAsync<JsonElement>(ReconcileMutationEvent, CancellationToken.None).Returns(authorize.Task);

        Task<TenantProvisioningResult> running = new TenantProvisioningWorkflow().RunAsync(context, input);
        try
        {
            running.IsCompleted.ShouldBeFalse();
            context.Received(1).SetCustomStatus("AwaitingMutationReconciliation:DeleteRediSearchIndexActivity:1:graph-token");
            _ = context.DidNotReceive().CallActivityAsync<bool>(nameof(DeleteRedisVectorIndexActivity),
                Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>());
            _ = context.DidNotReceive().CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity), Arg.Any<TenantStatusUpdateInput>());
        }
        finally
        {
            authorize.SetResult(JsonSerializer.SerializeToElement("AwaitingMutationReconciliation:DeleteRediSearchIndexActivity:1:graph-token"));
        }

        TenantProvisioningResult result = await running;
        result.Status.ShouldBe(TenantStatus.Failed);
        result.CompensatedAxes.ShouldBe(["syntactic", "semantic"]);
        _ = context.Received(1).CallActivityAsync<string?>(RecoveryActivity, recovery with { MutationToken = "graph-token" });
        _ = context.Received(2).CallActivityAsync<bool>(nameof(DeleteRediSearchIndexActivity),
            Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>());
        _ = context.Received(1).CallActivityAsync<bool>(nameof(DeleteRedisVectorIndexActivity),
            Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>());
        _ = context.DidNotReceive().CallActivityAsync<bool>(nameof(DeleteFalkorDbGraphActivity),
            Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>());
        _ = context.Received(1).CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity),
            new TenantStatusUpdateInput(input.TenantId, TenantStatus.Failed, TestInstanceId) { ActorId = OperatorPrincipal });
    }

    [Fact]
    public async Task RunAsync_DefiniteCompensationStatusRefusalFailsWorkflow()
    {
        TenantProvisioningWorkflowInput input = CreateInput();
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        context.CallActivityAsync<bool>(nameof(VerifyTenantActivity), Arg.Any<TenantProvisioningInput>())
            .Throws(CreateTaskFailedException());
        context.CallActivityAsync<bool>(nameof(DeleteFalkorDbGraphActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Throws(CreateTaskFailedException());
        var rejection = CreateTaskFailedException(typeof(InvalidOperationException), "PROVISIONING_IDENTITY_MISMATCH");
        context.CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity), Arg.Any<TenantStatusUpdateInput>()).Throws(rejection);

        (await Should.ThrowAsync<WorkflowTaskFailedException>(() => new TenantProvisioningWorkflow().RunAsync(context, input)))
            .ShouldBeSameAs(rejection);
        _ = context.Received(1).CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity),
            new TenantStatusUpdateInput(input.TenantId, TenantStatus.CompensationFailed, TestInstanceId) { ActorId = OperatorPrincipal });
        context.DidNotReceive().SetCustomStatus(Arg.Any<object>());
    }

    [Fact]
    public async Task RunAsync_RetryPreservesRegistrationRevisionAfterArtifactRotation()
    {
        TenantProvisioningWorkflowInput input = CreateInput() with
        {
            ExpectedPreviousProvisioningAttemptId = "failed-predecessor",
            RegistrationArtifactRevision = ArtifactRevision - 1,
        };
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);

        (await new TenantProvisioningWorkflow().RunAsync(context, input)).Status.ShouldBe(TenantStatus.Active);

        await context.Received(1).CallActivityAsync<TenantInfo>(nameof(InitializeTenantRegistryActivity),
            Arg.Is<InitializeTenantRegistryInput>(payload =>
                payload.OperatorArtifactRevision == ArtifactRevision - 1
                && payload.ExpectedPreviousProvisioningAttemptId == "failed-predecessor"),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunAsync_GrantProjectionFollowsCommittedRegistrationAndPrecedesActivation(bool empty)
    {
        TenantProvisioningWorkflowInput input = CreateInput() with { GrantAppIds = empty ? [] : ["app-a"] };
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        context.CallActivityAsync<bool>(nameof(ValidateTenantProvisioningGrantActivity), input).Returns(true);
        var grantOwner = new TenantProvisioningGrantInput(input.TenantId, TestInstanceId, OperatorPrincipal);
        context.CallActivityAsync<bool>(nameof(MaterializeTenantProvisioningGrantActivity), grantOwner, Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(VerifyTenantProvisioningGrantActivity), grantOwner).Returns(true);

        (await new TenantProvisioningWorkflow().RunAsync(context, input)).Status.ShouldBe(TenantStatus.Active);

        Received.InOrder(() =>
        {
            _ = context.CallActivityAsync<bool>(nameof(ValidateTenantProvisioningGrantActivity), input);
            _ = context.CallActivityAsync<TenantInfo>(nameof(InitializeTenantRegistryActivity),
                Arg.Is<InitializeTenantRegistryInput>(payload => payload.GrantAppIds == input.GrantAppIds));
            _ = context.CallActivityAsync<bool>(nameof(ProvisionRediSearchActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>());
            _ = context.CallActivityAsync<bool>(nameof(MaterializeTenantProvisioningGrantActivity), grantOwner, Arg.Any<WorkflowTaskOptions>());
            _ = context.CallActivityAsync<bool>(nameof(VerifyTenantActivity), Arg.Any<TenantProvisioningInput>());
            _ = context.CallActivityAsync<bool>(nameof(VerifyTenantProvisioningGrantActivity), grantOwner);
            _ = context.CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity),
                Arg.Is<TenantStatusUpdateInput>(payload => payload.Status == TenantStatus.Active));
        });
    }

    [Fact]
    public async Task RunAsync_RejectedGrantAuthorityStopsBeforeRegistration()
    {
        TenantProvisioningWorkflowInput input = CreateInput() with { GrantAppIds = ["private-app"] };
        WorkflowContext context = CreateContext();
        context.CallActivityAsync<bool>(nameof(ValidateTenantProvisioningGrantActivity), input).Returns(false);

        TenantProvisioningResult result = await new TenantProvisioningWorkflow().RunAsync(context, input);

        result.Status.ShouldBe(TenantStatus.Failed);
        result.ErrorCode.ShouldBe("OPERATOR_FORBIDDEN");
        result.Message.ShouldNotContain("private-app");
        context.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(WorkflowContext.CallActivityAsync))
            .ShouldHaveSingleItem().GetArguments()[0].ShouldBe(nameof(ValidateTenantProvisioningGrantActivity));
    }

    [Theory]
    [InlineData(nameof(MaterializeTenantProvisioningGrantActivity))]
    [InlineData(nameof(VerifyTenantProvisioningGrantActivity))]
    public async Task RunAsync_ResumesExactGrantRemovalAfterLostAcknowledgment(string failedActivity)
    {
        TenantProvisioningWorkflowInput input = CreateInput() with { GrantAppIds = ["app-a"] };
        WorkflowContext context = CreateContext();
        SetupHappyPath(context, input);
        context.CallActivityAsync<bool>(nameof(ValidateTenantProvisioningGrantActivity), input).Returns(true);
        var grantOwner = new TenantProvisioningGrantInput(input.TenantId, TestInstanceId, OperatorPrincipal);
        context.CallActivityAsync<bool>(failedActivity, grantOwner, Arg.Any<WorkflowTaskOptions>())
            .Throws(CreateTaskFailedException(typeof(TenantProvisioningProjectionException), "The grant could not be confirmed."));
        int removals = 0;
        var lostResponse = CreateTaskFailedException(typeof(DaprException), "Dapr acknowledgment unavailable.");
        context.CallActivityAsync<bool>(nameof(RemoveTenantProvisioningGrantActivity), grantOwner)
            .Returns(_ => ++removals <= 3 ? Task.FromException<bool>(lostResponse) : Task.FromResult(true));
        const string marker = "AwaitingProjectionRetry:RemoveGrant:1";
        TaskCompletionSource<JsonElement> resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        context.WaitForExternalEventAsync<JsonElement>(RetryProjectionEvent, CancellationToken.None)
            .Returns(Task.FromResult(JsonSerializer.SerializeToElement("AwaitingProjectionRetry:Active:1")), resume.Task);

        Task<TenantProvisioningResult> running = new TenantProvisioningWorkflow().RunAsync(context, input);

        running.IsCompleted.ShouldBeFalse();
        context.Received(1).SetCustomStatus(marker);
        _ = context.DidNotReceive().CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity), Arg.Any<TenantStatusUpdateInput>());
        resume.SetResult(JsonSerializer.SerializeToElement(marker));
        TenantProvisioningResult result = await running;

        result.Status.ShouldBe(TenantStatus.Failed);
        result.Message.ShouldNotContain("app-a");
        removals.ShouldBe(4);
        _ = context.Received(1).CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity),
            new TenantStatusUpdateInput(input.TenantId, TenantStatus.Failed, TestInstanceId) { ActorId = OperatorPrincipal });
        _ = context.DidNotReceive().CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity),
            Arg.Is<TenantStatusUpdateInput>(payload => payload.Status == TenantStatus.Active));
    }

    private static TenantProvisioningWorkflowInput CreateInput(
        string tenantId = "tenant-1", string displayName = "Tenant One")
        => new(tenantId, displayName, 768,
            new ProvisioningInitiationEvidence(OperatorPrincipal, ArtifactRevision,
                OperatorLifecycleOperation.TenantProvisioning, tenantId)
            {
                Identity = new("issuer", "operator"),
            })
        {
            WorkflowInstanceId = TestInstanceId,
        };

    private static WorkflowContext CreateContext()
    {
        WorkflowContext context = Substitute.For<WorkflowContext>();
        context.InstanceId.Returns(TestInstanceId);
        context.CurrentUtcDateTime.Returns(new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc));
        context.CreateReplaySafeLogger<TenantProvisioningWorkflow>()
            .Returns(Substitute.For<ILogger>());
        context.NewGuid().Returns(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        context.CreateTimer(Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        return context;
    }

    private static WorkflowTaskFailedException CreateTaskFailedException(Type? errorType = null, string message = "Activity failed.")
        => new(message, new WorkflowTaskFailureDetails((errorType ?? typeof(InvalidOperationException)).FullName!, message, null));

    private static void SetupHappyPath(WorkflowContext context, TenantProvisioningWorkflowInput input)
    {
        TenantInfo tenantInfo = new(input.TenantId, input.DisplayName, TenantStatus.Provisioning, DateTimeOffset.UtcNow);

        context.CallActivityAsync<TenantInfo>(
                nameof(InitializeTenantRegistryActivity),
                Arg.Any<InitializeTenantRegistryInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(tenantInfo);
        context.CallActivityAsync<bool>(nameof(ProvisionRediSearchActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(ProvisionRedisVectorActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(ProvisionFalkorDbActivity), Arg.Any<TenantProvisioningInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(VerifyTenantActivity), Arg.Any<TenantProvisioningInput>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(UpdateTenantStatusActivity), Arg.Any<TenantStatusUpdateInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
    }
}
