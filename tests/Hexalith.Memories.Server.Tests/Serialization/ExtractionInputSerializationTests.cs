namespace Hexalith.Memories.Server.Tests.Serialization;

using System.Text.Json;

using Dapr.Common.Serialization;

using Hexalith.Memories.Contracts.V1;

using Shouldly;

public class ExtractionInputSerializationTests
{
    [Fact]
    public void RoundTrip_AllFields_ShouldProduceIdenticalJson()
    {
        ExtractionInput original = CreateTestInput();
        string json1 = JsonSerializer.Serialize(original, MemoriesPersistenceJsonContext.Options);
        ExtractionInput? deserialized = JsonSerializer.Deserialize<ExtractionInput>(json1, MemoriesPersistenceJsonContext.Options);
        string json2 = JsonSerializer.Serialize(deserialized, MemoriesPersistenceJsonContext.Options);

        json2.ShouldBe(json1);
    }

    [Fact]
    public void ByteArray_ShouldSerializeAsBase64()
    {
        // Non-trivial binary content (not just ASCII)
        byte[] binaryContent = [0x00, 0xFF, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        ExtractionInput input = new(
            "file:///binary.bin",
            binaryContent,
            "application/octet-stream",
            SourceType.File);

        string json = JsonSerializer.Serialize(input, MemoriesPersistenceJsonContext.Options);

        // byte[] serializes as Base64
        string expectedBase64 = Convert.ToBase64String(binaryContent);
        json.ShouldContain(expectedBase64);

        ExtractionInput? deserialized = JsonSerializer.Deserialize<ExtractionInput>(json, MemoriesPersistenceJsonContext.Options);
        deserialized.ShouldNotBeNull();
        deserialized.ContentBytes.ShouldBe(binaryContent);
    }

    [Fact]
    public void SourceType_ShouldSerializeAsString()
    {
        ExtractionInput input = CreateTestInput();

        string json = JsonSerializer.Serialize(input, MemoriesPersistenceJsonContext.Options);

        json.ShouldContain("\"sourceType\":\"file\"");
    }

    [Fact]
    public void RoundTrip_WithTenantId_PreservesTenantIdField()
    {
        ExtractionInput input = new(
            "file:///doc.pdf",
            [0x01, 0x02],
            "application/pdf",
            SourceType.File,
            "tenant-42");

        string json = JsonSerializer.Serialize(input, MemoriesPersistenceJsonContext.Options);
        json.ShouldContain("\"tenantId\":\"tenant-42\"");

        ExtractionInput? deserialized = JsonSerializer.Deserialize<ExtractionInput>(json, MemoriesPersistenceJsonContext.Options);
        deserialized.ShouldNotBeNull();
        deserialized.TenantId.ShouldBe("tenant-42");
    }

    [Fact]
    public void Deserialize_LegacyPayloadWithoutTenantId_DefaultsToEmptyString()
    {
        // Story 6.2 Breaking Changes: legacy history predating the TenantId field must still deserialize.
        string legacyJson = "{\"sourceUri\":\"file:///old.txt\",\"contentBytes\":\"AQI=\",\"contentType\":\"text/plain\",\"sourceType\":\"file\"}";

        ExtractionInput? deserialized = JsonSerializer.Deserialize<ExtractionInput>(legacyJson, MemoriesPersistenceJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.TenantId.ShouldBe(string.Empty);
    }

    [Fact]
    public void Deserialize_LegacyPayload_PreservesBase64AndMemberOrder()
    {
        const string legacyJson = """
            {"sourceUri":"file:///old.txt","contentBytes":"AP+AAQ==","contentType":"text/plain","sourceType":"file"}
            """;
        const string expectedJson = """
            {"sourceUri":"file:///old.txt","contentBytes":"AP+AAQ==","contentType":"text/plain","sourceType":"file","tenantId":"","memoryUnitId":"","payloadReference":null,"traceContext":null}
            """;
        var typeInfo = MemoriesPersistenceJsonSourceGenerationContext.Default.ExtractionInput;
        ExtractionInput? input = JsonSerializer.Deserialize(legacyJson, typeInfo);

        input.ShouldNotBeNull();
        input.ContentBytes.ShouldBe([0, 255, 128, 1]);
        JsonSerializer.Serialize(input, typeInfo).ShouldBe(expectedJson);

        var dapr = new JsonDaprSerializer();
        ExtractionInput? daprInput = dapr.Deserialize<ExtractionInput>(legacyJson);
        daprInput.ShouldNotBeNull();
        daprInput.ContentBytes.ShouldBe([0, 255, 128, 1]);
        dapr.Serialize(daprInput).ShouldBe(expectedJson);
    }

    [Theory]
    [InlineData("")]
    [InlineData(""","contentBytes":null""")]
    public void Deserialize_NullOrMissingContent_PreservesNull(string member)
    {
        string json = $$"""
            {"sourceUri":"file:///old.txt","contentType":"text/plain","sourceType":"file"{{member}}}
            """;
        var typeInfo = MemoriesPersistenceJsonSourceGenerationContext.Default.ExtractionInput;
        ExtractionInput? input = JsonSerializer.Deserialize(json, typeInfo);

        input.ShouldNotBeNull();
        input.ContentBytes.ShouldBeNull();
        using JsonDocument output = JsonDocument.Parse(JsonSerializer.Serialize(input, typeInfo));
        output.RootElement.GetProperty("contentBytes").ValueKind.ShouldBe(JsonValueKind.Null);

        var dapr = new JsonDaprSerializer();
        ExtractionInput? daprInput = dapr.Deserialize<ExtractionInput>(json);
        daprInput.ShouldNotBeNull();
        daprInput.ContentBytes.ShouldBeNull();
        dapr.Serialize(daprInput).ShouldBe(output.RootElement.GetRawText());
    }

    [Fact]
    public void ContentBytes_DefendsConstructorGetterAndDeconstruction()
    {
        byte[] supplied = [0, 255, 128, 1];
        ExtractionInput input = ExtractionInputFactory.Create(contentBytes: supplied);
        ExtractionInput copy = input with { };
        int originalHash = input.GetHashCode();
        var (_, deconstructed, _, _, _, _, _, _) = input;

        supplied[0] = 42;
        input.ContentBytes[1] = 42;
        deconstructed[2] = 42;

        input.ContentBytes.ShouldBe([0, 255, 128, 1]);
        copy.ShouldBe(input);
        input.GetHashCode().ShouldBe(originalHash);
    }

    [Fact]
    public void ContentBytes_DefendsWithAssignment()
    {
        ExtractionInput original = ExtractionInputFactory.Create(contentBytes: [1, 2]);
        byte[] supplied = [3, 4];

        ExtractionInput updated = original with { ContentBytes = supplied };
        supplied[0] = 42;
        updated.ContentBytes[1] = 42;

        updated.ContentBytes.ShouldBe([3, 4]);
        original.ContentBytes.ShouldBe([1, 2]);
    }

    [Fact]
    public void ContentBytes_EqualityUsesOwnedSnapshotIdentity()
    {
        byte[] supplied = [1, 2];
        ExtractionInput input = new("file:///same.txt", supplied, "text/plain", SourceType.File);
        ExtractionInput independent = new("file:///same.txt", supplied, "text/plain", SourceType.File);

        (input with { }).ShouldBe(input);
        independent.ShouldNotBe(input);
        (input with { ContentBytes = supplied }).ShouldNotBe(input);
    }

    [Fact]
    public void ContentBytes_EmptyContentReusesEmptyArray()
    {
        ExtractionInput input = ExtractionInputFactory.Create(contentBytes: new byte[0]);

        input.ContentBytes.ShouldBeSameAs(Array.Empty<byte>());
        (input with { ContentBytes = [] }).ContentBytes.ShouldBeSameAs(Array.Empty<byte>());
    }

    private static ExtractionInput CreateTestInput()
    {
        return new ExtractionInput(
            "file:///documents/test.pdf",
            [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34],
            "application/pdf",
            SourceType.File);
    }
}
