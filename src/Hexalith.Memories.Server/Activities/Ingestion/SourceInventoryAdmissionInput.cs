namespace Hexalith.Memories.Server.Activities.Ingestion;

using System.Text.Json.Serialization;

/// <summary>Admission identity captured before a child ingestion workflow is scheduled.</summary>
internal sealed record SourceInventoryAdmissionInput(
    string WorkflowInstanceId,
    IngestionInput Input,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OwnershipGeneration = null);
