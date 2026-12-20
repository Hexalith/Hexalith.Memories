namespace Hexalith.Memories.Server.Ingestion;

/// <summary>Distinguishes publication from provenance retained for unsuccessful refreshes.</summary>
internal enum SourcePublicationOutcome
{
    /// <summary>The producer publishes its own staged documents.</summary>
    Own,

    /// <summary>The producer acknowledges a winner that must already be visible.</summary>
    Duplicate,

    /// <summary>The producer physically compensated its unpublished refresh candidate.</summary>
    CompensatedLoser,

    /// <summary>The refresh token identifies an output that is no longer current.</summary>
    SupersededRefresh,
}
