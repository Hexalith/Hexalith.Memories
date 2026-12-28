namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Text.Json;

using Hexalith.Memories.Contracts.V1;

using Shouldly;

public class TenantDeletionInputSerializationTests
{
    [Fact]
    public void RoundTrip_ShouldProduceIdenticalJson()
    {
        var original = new TenantDeletionInput("tenant-1");
        string json1 = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        TenantDeletionInput? deserialized = JsonSerializer.Deserialize<TenantDeletionInput>(json1, MemoriesJsonContext.Options);
        string json2 = JsonSerializer.Serialize(deserialized, MemoriesJsonContext.Options);

        json2.ShouldBe(json1);
    }

    [Fact]
    public void BoundInput_PreservesTheOperatorAndTenantWhileHistoricalInputHasNoAuthority()
    {
        TenantDeletionInput input = new("tenant-1")
        {
            InitiationEvidence = new("tenant-1", "system:deleter", new string('A', 64), 5),
            WorkflowInstanceId = "delete-tenant-1-attempt",
        };
        string json = JsonSerializer.Serialize(input, MemoriesJsonContext.Options);
        JsonSerializer.Deserialize<TenantDeletionInput>(json, MemoriesJsonContext.Options).ShouldBe(input);
        var historical = JsonSerializer.Deserialize<TenantDeletionInput>(
            """{"tenantId":"tenant-1"}""", MemoriesJsonContext.Options);
        historical.ShouldNotBeNull().InitiationEvidence.ShouldBeNull();
        historical.WorkflowInstanceId.ShouldBeNull();
    }

    [Fact]
    public void PropertyNames_ShouldBeCamelCase()
    {
        var original = new TenantDeletionInput("tenant-1");
        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);

        json.ShouldContain("\"tenantId\":");
    }

    [Fact]
    public void Deserialized_ShouldMatchOriginalValues()
    {
        var original = new TenantDeletionInput("acme-corp");
        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        TenantDeletionInput? deserialized = JsonSerializer.Deserialize<TenantDeletionInput>(json, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.TenantId.ShouldBe("acme-corp");
    }
}
