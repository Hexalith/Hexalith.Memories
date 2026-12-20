namespace Hexalith.Memories.Contracts.Tests.V1;

using System.Text;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;

using Shouldly;

public class IngestionInputSerializationTests
{
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(-1, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, -1, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, -1)]
    public void InvalidComponentsNeverSelectTheInitialPair(long sequence, int schema, int epoch)
    {
        ProjectionRevision revision = new(sequence, schema, epoch);
        revision.IsValid.ShouldBeFalse();
        revision.IsInitialPair.ShouldBeFalse();
    }

    [Fact]
    public void ProjectionRevisionRoundTripsExactlyAndCanBeAbsentFromHistory()
    {
        ProjectionRevision revision = new(9_007_199_254_740_993L, 2, 3);
        IngestionInput input = CreateFullInput() with { Revision = revision, AdmissionFence = "execution" };
        string json = JsonSerializer.Serialize(input, MemoriesJsonContext.Options);
        JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options)!.Revision.ShouldBe(revision);
        json.ShouldContain("\"sourceVersion\":9007199254740993");
        string legacyJson = JsonSerializer.Serialize(CreateFullInput(), MemoriesJsonContext.Options);
        JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options)!.AdmissionFence.ShouldBe("execution");
        var historical = System.Text.Json.Nodes.JsonNode.Parse(legacyJson)!.AsObject();
        historical.Remove("admissionFence").ShouldBeTrue();
        JsonSerializer.Deserialize<IngestionInput>(historical.ToJsonString(), MemoriesJsonContext.Options)!.AdmissionFence.ShouldBeNull();
        legacyJson.ShouldNotContain("\"revision\"");
        JsonSerializer.Deserialize<IngestionInput>(legacyJson, MemoriesJsonContext.Options)!.Revision.ShouldBeNull();
    }

    [Fact]
    public void RetryInventoryIntentPreservesThePublishedConstructorAndDeconstructShape()
    {
        typeof(SourceInventoryEntry).GetConstructors().ShouldHaveSingleItem().GetParameters().Length.ShouldBe(13);
        typeof(SourceInventoryEntry).GetMethod("Deconstruct")!.GetParameters().Length.ShouldBe(13);
        var entry = new SourceInventoryEntry("case", "workflow") { FailedRetryMemoryUnitId = "stable-output" };
        string json = JsonSerializer.Serialize(entry, MemoriesJsonContext.Options);
        JsonSerializer.Deserialize<SourceInventoryEntry>(json, MemoriesJsonContext.Options)!.FailedRetryMemoryUnitId.ShouldBe("stable-output");
        var legacy = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        legacy.Remove("failedRetryMemoryUnitId");
        JsonSerializer.Deserialize<SourceInventoryEntry>(legacy.ToJsonString(), MemoriesJsonContext.Options)!.FailedRetryMemoryUnitId.ShouldBeNull();
    }

    [Fact]
    public void RoundTrip_FailedRetryContextIsOptionalAndRetainsExactLineage()
    {
        IngestionInput input = CreateFullInput() with { FailedRetry = new("prior-workflow", "stable-memory") };
        string json = JsonSerializer.Serialize(input, MemoriesJsonContext.Options);
        JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options)!.FailedRetry.ShouldBe(input.FailedRetry);
        string legacy = JsonSerializer.Serialize(CreateFullInput(), MemoriesJsonContext.Options);
        var document = System.Text.Json.Nodes.JsonNode.Parse(legacy)!.AsObject();
        document.Remove("failedRetry");
        JsonSerializer.Deserialize<IngestionInput>(document.ToJsonString(), MemoriesJsonContext.Options)!.FailedRetry.ShouldBeNull();
    }

    [Fact]
    public void RoundTrip_AllFieldsPopulated_ShouldProduceIdenticalJson()
    {
        IngestionInput original = CreateFullInput();

        string json1 = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json1, MemoriesJsonContext.Options);
        string json2 = JsonSerializer.Serialize(deserialized, MemoriesJsonContext.Options);

        json2.ShouldBe(json1);
    }

    [Fact]
    public void RoundTrip_NullableCausationIdNull_ShouldSerializeCorrectly()
    {
        IngestionInput original = CreateFullInput() with { CausationId = null };

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.CausationId.ShouldBeNull();
    }

    [Fact]
    public void RoundTrip_NullableCorrelationIdNull_ShouldSerializeCorrectly()
    {
        IngestionInput original = CreateFullInput() with { CorrelationId = null };

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.CorrelationId.ShouldBeNull();
    }

    [Fact]
    public void RoundTrip_ByteArray_ShouldPreserveValues()
    {
        byte[] content = Encoding.UTF8.GetBytes("Hello, world!");
        IngestionInput original = CreateFullInput() with { ContentBytes = content };

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.ContentBytes.ShouldBe(content);
    }

    [Fact]
    public void RoundTrip_MetadataDictionary_ShouldPreserve()
    {
        IngestionInput original = CreateFullInput();
        original.Metadata["author"] = new MetadataField("John", MetadataOrigin.Human, 1.0f);

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.Metadata.Comparer.ShouldBe(StringComparer.Ordinal);
        deserialized.Metadata.ShouldContainKey("author");
        deserialized.Metadata["author"].Value.ShouldBe("John");
        deserialized.Metadata.ContainsKey("AUTHOR").ShouldBeFalse();
    }

    [Fact]
    public void SourceType_ShouldSerializeAsCamelCaseString()
    {
        IngestionInput original = CreateFullInput() with { SourceType = SourceType.Event };

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);

        json.ShouldContain("\"sourceType\":");
        json.ShouldNotContain("\"sourceType\":2");
    }

    // Story 18.4 — optional explicit idempotency token (AC1/AC2).
    [Fact]
    public void IdempotencyToken_WhenPopulated_ShouldSerializeAsCamelCaseAndRoundTrip()
    {
        IngestionInput original = CreateFullInput() with { IdempotencyToken = "idem-token-abc" };

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options);

        json.ShouldContain("\"idempotencyToken\":\"idem-token-abc\"");
        deserialized.ShouldNotBeNull();
        deserialized.IdempotencyToken.ShouldBe("idem-token-abc");
    }

    [Fact]
    public void IdempotencyToken_WhenNull_ShouldRoundTripAsNull()
    {
        IngestionInput original = CreateFullInput();

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.IdempotencyToken.ShouldBeNull();
    }

    [Fact]
    public void TraceContext_WhenPopulated_ShouldSerializeW3CNamesAndRoundTrip()
    {
        IngestionInput original = CreateFullInput() with
        {
            TraceContext = new WorkflowTraceContext
            {
                TraceParent = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
                TraceState = "vendor=story24",
            },
        };

        string json = JsonSerializer.Serialize(original, MemoriesJsonContext.Options);
        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options);

        json.ShouldContain("\"traceContext\":");
        json.ShouldContain("\"traceparent\":\"00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01\"");
        json.ShouldContain("\"tracestate\":\"vendor=story24\"");
        deserialized.ShouldNotBeNull();
        deserialized.TraceContext.ShouldNotBeNull();
        deserialized.TraceContext.TraceParent.ShouldBe("00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01");
        deserialized.TraceContext.TraceState.ShouldBe("vendor=story24");
    }

    [Fact]
    public void Deserialize_PayloadWithoutTraceContext_ShouldSucceedWithNullTraceContext()
    {
        // Back-compat: a pre-24.1 durable workflow payload that never carried trace context must still deserialize.
        const string legacyJson = """
            {
              "tenantId": "tenant-001",
              "caseId": "case-001",
              "sourceUri": "file:///document.pdf",
              "contentType": "application/pdf",
              "sourceType": "file",
              "ingestedBy": "user@example.com"
            }
            """;

        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(legacyJson, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.TraceContext.ShouldBeNull();
        deserialized.SourceUri.ShouldBe("file:///document.pdf");
    }

    [Fact]
    public void Deserialize_PayloadWithoutIdempotencyToken_ShouldSucceedWithNullToken()
    {
        // Back-compat: a pre-18.4 payload that never carried the field must still deserialize.
        const string legacyJson = """
            {
              "tenantId": "tenant-001",
              "caseId": "case-001",
              "sourceUri": "file:///document.pdf",
              "contentType": "application/pdf",
              "sourceType": "file",
              "ingestedBy": "user@example.com"
            }
            """;

        IngestionInput? deserialized = JsonSerializer.Deserialize<IngestionInput>(legacyJson, MemoriesJsonContext.Options);

        deserialized.ShouldNotBeNull();
        deserialized.IdempotencyToken.ShouldBeNull();
        deserialized.SourceUri.ShouldBe("file:///document.pdf");
    }

    private static IngestionInput CreateFullInput() => new()
    {
        TenantId = "tenant-001",
        CaseId = "case-001",
        SourceUri = "file:///document.pdf",
        ContentBytes = Encoding.UTF8.GetBytes("Sample content"),
        ContentType = "application/pdf",
        SourceType = SourceType.File,
        IngestedBy = "user@example.com",
        CausationId = "mu-cause-001",
        CorrelationId = "mu-corr-001",
    };
}
