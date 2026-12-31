namespace Hexalith.Memories.Server.Tests.Activities.Tenants;

using Dapr.Client;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

public class GetTenantRegistryActivityTests
{
    [Theory]
    [InlineData("matching")]
    [InlineData("missing")]
    [InlineData("principal")]
    [InlineData("identity")]
    [InlineData("tenant")]
    [InlineData("workflow")]
    [InlineData("status-active")]
    [InlineData("null-evidence")]
    [InlineData("bound-tenant")]
    [InlineData("revision")]
    [InlineData("bound-attempt-owner")]
    public async Task RunAsync_RequiresTheClaimedOperatorAndTenant(string scenario)
    {
        const string tenant = "test-tenant";
        const string owner = "delete-test-tenant-1";
        TenantDeletionEvidence original = new(tenant, "system:deleter", new string('A', 64), 1);
        var input = new TenantDeletionInput(tenant)
        {
            InitiationEvidence = original,
            WorkflowInstanceId = owner,
        };
        var info = new TenantInfo(tenant, "Test Tenant", TenantStatus.Deleting, DateTimeOffset.UtcNow);
        var entry = new TenantRegistryEntry(info, owner) { DeletionEvidence = original };
        TenantRegistryEntry? stored = scenario switch
        {
            "missing" => null,
            "principal" => entry with { DeletionEvidence = original with { InitiatingPrincipal = "system:other" } },
            "identity" => entry with { DeletionEvidence = original with { IdentityFingerprint = new string('B', 64) } },
            "tenant" => entry with { Tenant = info with { Id = "other" } },
            "workflow" => entry with { WorkflowInstanceId = "delete-test-tenant-2" },
            "status-active" => entry with { Tenant = info with { Status = TenantStatus.Active } },
            "null-evidence" => entry with { DeletionEvidence = null },
            "bound-tenant" => entry with { DeletionEvidence = original with { BoundTenantId = "other" } },
            "revision" => entry with { DeletionEvidence = original with { OperatorArtifactRevision = 2 } },
            "bound-attempt-owner" => entry with
            {
                ProvisioningAttemptId = "provision-test-tenant-1",
                DeletionWorkflowInstanceId = "delete-test-tenant-other",
            },
            _ => entry,
        };
        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<StoredTenantRegistryEntry?>(
                "statestore", "tenant-registry-test-tenant", ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(stored is null ? null : PersistenceModelMapper.ToStored(stored));
        TenantRegistryService registry = new(daprClient, Substitute.For<ILogger<TenantRegistryService>>());
        GetTenantRegistryActivity activity = new(registry);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(owner);

        if (scenario == "matching")
        {
            (await activity.RunAsync(context, input)).ShouldBe(info);
        }
        else
        {
            (await activity.RunAsync(context, input)).ShouldBeNull();
            await Should.ThrowAsync<InvalidOperationException>(() =>
                GetTenantRegistryActivity.RequireClaimAsync(registry, owner, input, CancellationToken.None));
        }
    }

    [Theory]
    [InlineData("missing-evidence")]
    [InlineData("invalid-fingerprint")]
    [InlineData("invalid-revision")]
    [InlineData("bound-tenant-mismatch")]
    [InlineData("workflow-mismatch")]
    [InlineData("blank-instance")]
    [InlineData("prefix-collision")]
    public async Task RunAsync_InvalidInput_ThrowsBeforeRegistryRead(string scenario)
    {
        const string tenant = "test-tenant";
        const string owner = "delete-test-tenant-1";
        TenantDeletionEvidence valid = new(tenant, "system:deleter", new string('A', 64), 1);
        string instanceId = scenario switch
        {
            "blank-instance" => "",
            "prefix-collision" => "delete-test-tenant-extra-1",
            _ => owner,
        };
        TenantDeletionInput input = scenario switch
        {
            "missing-evidence" => new(tenant) { WorkflowInstanceId = instanceId },
            "invalid-fingerprint" => new(tenant) { InitiationEvidence = valid with { IdentityFingerprint = "short" }, WorkflowInstanceId = instanceId },
            "invalid-revision" => new(tenant) { InitiationEvidence = valid with { OperatorArtifactRevision = 0 }, WorkflowInstanceId = instanceId },
            "bound-tenant-mismatch" => new(tenant) { InitiationEvidence = valid with { BoundTenantId = "other" }, WorkflowInstanceId = instanceId },
            "workflow-mismatch" => new(tenant) { InitiationEvidence = valid, WorkflowInstanceId = "delete-test-tenant-2" },
            _ => new(tenant) { InitiationEvidence = valid, WorkflowInstanceId = instanceId },
        };
        DaprClient daprClient = Substitute.For<DaprClient>();
        TenantRegistryService registry = new(daprClient, Substitute.For<ILogger<TenantRegistryService>>());
        GetTenantRegistryActivity activity = new(registry);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();
        context.InstanceId.Returns(instanceId);

        await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input));
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }
}
