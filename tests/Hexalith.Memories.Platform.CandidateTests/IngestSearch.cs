namespace Hexalith.Memories.Platform.CandidateTests;

/// <summary>Exercises the prepared owner through its private invocation binding.</summary>
public sealed class IngestSearch
{
    /// <summary>Accepts one write and waits for that exact projection.</summary>
    [Fact]
    public async Task FindsAcceptedItem()
    {
        using CandidateSession session = CandidateSession.Open(authenticated: true);
        _ = await CandidateOperations.FindAsync(session.Http, session.Tenant, session.CaseName, TestContext.Current.CancellationToken);
    }

    /// <summary>Proves the application challenges an anonymous caller behind the authenticated sidecar.</summary>
    [Fact]
    public async Task RejectsAnonymousSearch()
    {
        using CandidateSession session = CandidateSession.Open(authenticated: false);
        await CandidateOperations.RejectAnonymousAsync(session.Http, session.Tenant, TestContext.Current.CancellationToken);
    }
}
