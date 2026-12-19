namespace Hexalith.Memories.Server.Activities.Ingestion;

using System.Text.Json.Serialization;
using Hexalith.Memories.Contracts.V1;

/// <summary>Content-free terminal provenance passed to the durable inventory activity.</summary>
internal sealed record SourceInventoryOutputInput(string TenantId, string SourceUri, string WorkflowInstanceId, string CaseId, string MemoryUnitId)
{
    /// <summary>Gets the revision this producer is allowed to make visible.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProjectionRevision? Revision { get; init; }

    /// <summary>Gets whether this duplicate may only acknowledge an already visible winner.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequirePublishedWinner { get; init; }
}
