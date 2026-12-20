namespace Hexalith.Memories.Server.Activities.Ingestion;

using System.Text.Json.Serialization;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Ingestion;

/// <summary>Content-free terminal provenance passed to the durable inventory activity.</summary>
internal sealed record SourceInventoryOutputInput(string TenantId, string SourceUri, string WorkflowInstanceId, string CaseId, string MemoryUnitId)
{
    /// <summary>Gets the revision this producer is allowed to make visible.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProjectionRevision? Revision { get; init; }

    /// <summary>Gets the selected publication outcome. Candidate registration and historical inputs omit it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SourcePublicationOutcome? Outcome { get; init; }

    /// <summary>Gets the duplicate flag from histories predating explicit publication outcomes.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequirePublishedWinner { get; init; }

    /// <summary>Gets the additional token pointer saved or matched by this producer.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WinnerTokenKey { get; init; }
}
