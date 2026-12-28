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
            await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(context, input));
        }
    }
}
