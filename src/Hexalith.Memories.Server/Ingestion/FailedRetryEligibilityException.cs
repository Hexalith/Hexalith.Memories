namespace Hexalith.Memories.Server.Ingestion;

/// <summary>An exact failed-attempt proof or admission conflict that can be retried after restoring its claimed failed record.</summary>
/// <param name="reason">The nonsecret eligibility refusal reason.</param>
internal sealed class FailedRetryEligibilityException(string reason) : InvalidOperationException(reason)
{
    /// <summary>A terminal unit fence precludes both dispatch and restoration.</summary>
    internal const string UnitErased = "failed-retry-output-erased";

    /// <summary>A terminal case fence precludes both dispatch and restoration.</summary>
    internal const string CaseErased = "failed-retry-case-erased";
}
