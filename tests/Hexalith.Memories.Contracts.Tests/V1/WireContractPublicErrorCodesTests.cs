// <copyright file="WireContractPublicErrorCodesTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using Shouldly;

/// <summary>Exercises the public error catalogue directly on isolated producer source.</summary>
public sealed class WireContractPublicErrorCodesTests
{
    private const string _searchProducer = """
        internal static class SearchEndpoints
        {
            internal static object Search()
            {
                bool innerSearchStarted = false;
                try { Run(scopedInnerSearch: () => { innerSearchStarted = true; }); }
                catch (InvalidOperationException) { return SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(innerSearchStarted); }
                throw new InvalidOperationException();
            }
            private static void Run(Action scopedInnerSearch) => scopedInnerSearch();
        }
        internal static class SearchEndpointDegradationResponses
        {
            internal static object BuildGraphScopedAxisFailureResponse(bool innerSearchStarted)
                => innerSearchStarted ? BuildBackendUnavailableResponse() : BuildGraphUnavailableResponse();
            private static object BuildBackendUnavailableResponse() => ErrorResults.BackendUnavailableResult();
            private static object BuildGraphUnavailableResponse() => Results.Json(new ErrorResponse("GRAPH_UNAVAILABLE", "Failure.", "Retry."));
        }
        internal static class ErrorResults
        {
            internal static object BackendUnavailableResult(string code = "BACKEND_UNAVAILABLE") => Results.Json(BackendUnavailable(code));
            private static ErrorResponse BackendUnavailable(string code) => new(code, "Failure.", "Retry.");
        }
        internal static class Results
        {
            internal static object Json(object data) => data;
        }
        """;

    /// <summary>Discovers a public 409 envelope constructed by an anonymous-payload factory.</summary>
    [Fact]
    public void DiscoversAnonymousConflictEnvelopeAndDetectsCodeChanges()
    {
        const string producer = """
            internal static class TenantLifecycleEndpoints
            {
                internal static object Update() => Results.Conflict(CreateEmbeddingConfigConflictResponse());
                internal static object CreateEmbeddingConfigConflictResponse()
                {
                    return new { error = "EMBEDDING_CONFIG_BREAKING_CHANGE", message = "Reindex required." };
                }
            }

            internal static class Results
            {
                internal static object Conflict(object envelope) => envelope;
            }
            """;
        const string code = "EMBEDDING_CONFIG_BREAKING_CHANGE";
        const string probe = "UNREGISTERED_PROBE";
        Discover("TenantLifecycleEndpoints.cs", producer).ShouldBe(new Dictionary<string, string>(StringComparer.Ordinal) { [code] = code });
        Discover("TenantLifecycleEndpoints.cs", producer.Replace(code, probe, StringComparison.Ordinal))
            .ShouldBe(new Dictionary<string, string>(StringComparer.Ordinal) { [probe] = probe });
    }

    /// <summary>Fails closed when an initializer does not account for all reachable writes to the code.</summary>
    [Theory]
    [InlineData("""code = "UNREGISTERED_PROBE";""")]
    [InlineData("""(code, _) = ("UNREGISTERED_PROBE", true);""")]
    [InlineData("Mutate(ref code);")]
    public void RejectsLocalCodeAssignmentOrReferenceAfterInitialization(string mutation)
    {
        const string producer = """
            internal static class ExportEndpoints
            {
                internal static ErrorResponse Export(bool isCase)
                {
                    string code = "CASE_NOT_FOUND";
                    MUTATION
                    return new ErrorResponse(code, "Not found.", "Check the scope.");
                }

                private static void Mutate(ref string code) => code = "UNREGISTERED_PROBE";
            }
            """;
        Discover("ExportEndpoints.cs", producer.Replace("MUTATION", string.Empty, StringComparison.Ordinal)).Keys
            .ShouldBe(["CASE_NOT_FOUND"]);
        InvalidOperationException error = Should.Throw<InvalidOperationException>(
            () => Discover("ExportEndpoints.cs", producer.Replace("MUTATION", mutation, StringComparison.Ordinal)));
        error.Message.ShouldContain("cannot determine the finite wire code set for 'code'");
        error.Message.ShouldContain("ExportEndpoints.cs");
    }

    /// <summary>Detects exchanging two existing code tokens between the source-refresh exception reasons.</summary>
    [Fact]
    public void DetectsSwappingSourceRefreshMappingsWithoutChangingTokenSet()
    {
        const string producer = """
            internal static class IngestionEndpoints
            {
                internal static ErrorResponse Refresh()
                {
                    try { throw new InvalidOperationException(); }
                    catch (InvalidOperationException ex) when (ex.Message is "source-refresh-revision-stale" or "source-refresh-identity-mismatch")
                    {
                        string code = ex.Message == "source-refresh-revision-stale" ? "STALE_CODE" : "MISMATCH_CODE";
                        return new ErrorResponse(code, "No longer admissible.", "Keep the current revision.");
                    }
                }
            }
            """;
        IReadOnlyDictionary<string, string> expected = Discover("IngestionEndpoints.cs", producer);
        IReadOnlyDictionary<string, string> swapped = Discover("IngestionEndpoints.cs", producer.Replace(
            "? \"STALE_CODE\" : \"MISMATCH_CODE\"", "? \"MISMATCH_CODE\" : \"STALE_CODE\"", StringComparison.Ordinal));
        expected.Keys.ShouldBe(swapped.Keys);
        expected["STALE_CODE"].ShouldBe("source-refresh-revision-stale");
        expected["MISMATCH_CODE"].ShouldBe("source-refresh-identity-mismatch");
        swapped["STALE_CODE"].ShouldBe(expected["MISMATCH_CODE"]);
        swapped["MISMATCH_CODE"].ShouldBe(expected["STALE_CODE"]);
    }

    /// <summary>Protects missing-case and missing-tenant meanings without reserving private exception text.</summary>
    [Fact]
    public void CaseExportBindingsFollowTheActualDiscriminator()
    {
        const string producer = """
            internal static class ExportEndpoints
            {
                internal static ErrorResponse Export(string tenantId, string caseId)
                {
                    try { TenantExportService.CaptureSnapshotAsync(tenantId, caseId); }
                    catch (KeyNotFoundException ex)
                    {
                        string code = ex.Message.Contains("Case '", StringComparison.Ordinal) ? "CASE_NOT_FOUND" : "TENANT_NOT_FOUND";
                        return new ErrorResponse(code, "Not found.", "Check the scope.");
                    }
                    throw new InvalidOperationException();
                }
            }
            internal static class TenantExportService
            {
                internal static void CaptureSnapshotAsync(string tenantId, string caseId)
                {
                    if (tenantId.Length == 0) { throw new KeyNotFoundException($"Tenant '{tenantId}' missing."); }
                    if (caseId.Length == 0) { throw new KeyNotFoundException($"Case '{caseId}' under '{tenantId}' missing."); }
                }
            }
            """;
        const string file = "ExportEndpoints.cs";
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> original = DiscoverGroups(file, producer);
        original[PublicV1ErrorCodes.ExportBindings]["CASE_NOT_FOUND"].ShouldBe("case-not-found");
        original[PublicV1ErrorCodes.ExportBindings]["TENANT_NOT_FOUND"].ShouldBe("tenant-not-found");
        AssertOnlyBindingSwap(original, DiscoverGroups(file, producer.Replace("Contains(\"Case", "Contains(\"Tenant", StringComparison.Ordinal)),
            PublicV1ErrorCodes.ExportBindings, "CASE_NOT_FOUND", "TENANT_NOT_FOUND");

        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> rephrased = DiscoverGroups(file, producer.Replace("Case '", "Missing case '", StringComparison.Ordinal));
        WireContractRegisterGuard.Compare(Observed(original), Observed(rephrased)).ShouldBeEmpty();
    }

    /// <summary>Protects deletion and provisioning status meanings against the actual route arguments and code branches.</summary>
    [Fact]
    public void TenantWorkflowBindingsRejectCodeSwapAndCoordinatedRegisterRedefinition()
    {
        const string producer = """
            internal static class TenantLifecycleEndpoints
            {
                internal static void Map(App app)
                {
                    app.MapGet(MemoriesRoutes.TenantProvisionStatus, () => ReadStatus(isDeletion: false));
                    app.MapGet(MemoriesRoutes.TenantDeletionStatus, () => ReadStatus(isDeletion: true));
                }
                private static ErrorResponse ReadStatus(bool isDeletion)
                {
                    string code = isDeletion ? "DELETION_STATUS_NOT_FOUND" : "PROVISIONING_STATUS_NOT_FOUND";
                    return new ErrorResponse(code, "Not found.", "Check the scope.");
                }
            }
            internal sealed class App
            {
                internal void MapGet(string route, Func<ErrorResponse> handler) { }
            }
            """;
        const string file = "TenantLifecycleEndpoints.cs";
        const string deletion = "DELETION_STATUS_NOT_FOUND";
        const string provisioning = "PROVISIONING_STATUS_NOT_FOUND";
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> original = DiscoverGroups(file, producer);
        original[PublicV1ErrorCodes.LifecycleBindings][deletion].ShouldBe("deletion-workflow-not-found");
        original[PublicV1ErrorCodes.LifecycleBindings][provisioning].ShouldBe("provisioning-workflow-not-found");
        AssertOnlyBindingSwap(original, DiscoverGroups(file, producer.Replace(
            $"? \"{deletion}\" : \"{provisioning}\"", $"? \"{provisioning}\" : \"{deletion}\"", StringComparison.Ordinal)),
            PublicV1ErrorCodes.LifecycleBindings, deletion, provisioning);
        AssertOnlyBindingSwap(original, DiscoverGroups(file, producer.Replace("isDeletion: false", "isDeletion: true", StringComparison.Ordinal)
            .Replace("TenantDeletionStatus, () => ReadStatus(isDeletion: true)", "TenantDeletionStatus, () => ReadStatus(isDeletion: false)", StringComparison.Ordinal)),
            PublicV1ErrorCodes.LifecycleBindings, deletion, provisioning);
    }

    /// <summary>Observes the public backend result through its helpers and default code, not the telemetry label.</summary>
    [Fact]
    public void SearchBindingsFollowTheActuallyReturnedCode()
    {
        const string file = "SearchEndpointDegradationResponses.cs";
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> original = DiscoverGroups(file, _searchProducer);
        original[PublicV1ErrorCodes.SearchBindings]["BACKEND_UNAVAILABLE"].ShouldBe("inner-search-backend");
        original[PublicV1ErrorCodes.SearchBindings]["GRAPH_UNAVAILABLE"].ShouldBe("graph-scope-backend");
        AssertOnlyBindingSwap(original, DiscoverGroups(file, _searchProducer.Replace("=> innerSearchStarted ?", "=> !innerSearchStarted ?", StringComparison.Ordinal)),
            PublicV1ErrorCodes.SearchBindings, "BACKEND_UNAVAILABLE", "GRAPH_UNAVAILABLE");
    }

    /// <summary>Refuses a caller that changes the public backend reason while the response helper stays unchanged.</summary>
    [Fact]
    public void SearchBindingRejectsAnInvertedEndpointArgument()
    {
        string mutated = _searchProducer.Replace("BuildGraphScopedAxisFailureResponse(innerSearchStarted)",
            "BuildGraphScopedAxisFailureResponse(!innerSearchStarted)", StringComparison.Ordinal);
        Should.Throw<InvalidOperationException>(() => DiscoverGroups("SearchEndpointDegradationResponses.cs", mutated)).Message
            .ShouldStartWith($"{PublicV1ErrorCodes.SearchBindings}: unaccounted public code decision '!innerSearchStarted'");
    }

    /// <summary>Refuses to infer a fixed argument value for a mutable code or backend selector parameter.</summary>
    [Theory]
    [InlineData("=> new(code, \"Failure.\", \"Retry.\");", "{ code = \"REASSIGNED\"; return new(code, \"Failure.\", \"Retry.\"); }", "code")]
    [InlineData("=> innerSearchStarted ? BuildBackendUnavailableResponse() : BuildGraphUnavailableResponse();",
        "{ innerSearchStarted = !innerSearchStarted; return innerSearchStarted ? BuildBackendUnavailableResponse() : BuildGraphUnavailableResponse(); }", "innerSearchStarted")]
    public void RejectsParameterOverwriteBeforeUse(string original, string replacement, string parameter)
    {
        string mutated = _searchProducer.Replace(original, replacement, StringComparison.Ordinal);
        Should.Throw<InvalidOperationException>(() => DiscoverGroups("SearchEndpointDegradationResponses.cs", mutated)).Message
            .ShouldContain($"cannot determine the finite wire code set for '{parameter}'");
    }

    /// <summary>A new decision between distinct public codes needs semantic bindings, not just vocabulary entries.</summary>
    [Theory]
    [InlineData("condition ? \"ALPHA\" : \"BETA\"")]
    [InlineData("""condition switch { true => "ALPHA", _ => "BETA" }""")]
    public void RejectsUnaccountedDecisionsBetweenDistinctPublicCodes(string selection)
    {
        string producer = $$"""
            internal static class UnmappedEndpoints
            {
                internal static ErrorResponse Read(bool condition) => new({{selection}}, "Error.", "Retry.");
            }
            """;
        Should.Throw<InvalidOperationException>(() => Discover("UnmappedEndpoints.cs", producer)).Message
            .ShouldStartWith("Public V1 error codes: unaccounted public code decision");
    }

    private static void AssertOnlyBindingSwap(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> original,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> swapped,
        string group,
        string first,
        string second)
    {
        original[PublicV1ErrorCodes.Catalogue].ShouldBe(swapped[PublicV1ErrorCodes.Catalogue]);
        WireContractRegister prior = Observed(original);
        WireContractRegister modified = Observed(swapped);
        string[] differences = new[] { first, second }.Order(StringComparer.Ordinal).Select(token =>
            $"{group}.{token}: expected value identity '{original[group][token]}', observed '{swapped[group][token]}'.").ToArray();
        original[group][first].ShouldBe(swapped[group][second]);
        original[group][second].ShouldBe(swapped[group][first]);
        WireContractRegisterGuard.Compare(prior, modified).ShouldBe(differences);
        WireContractRegisterGuard.Compare(modified, modified).ShouldBeEmpty();
        WireContractRegisterGuard.Compare(modified, modified, prior).ShouldBe(differences.Select(difference => $"Historical {difference}").ToArray());
    }

    private static WireContractRegister Observed(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> groups)
        => new(1, WireContractSnapshot.ExplicitNullPolicy, new(StringComparer.Ordinal), groups.ToDictionary(
            group => group.Key,
            group => group.Value.ToDictionary(entry => entry.Key, entry => new WireContractValue(entry.Value, "string", "1.1"), StringComparer.Ordinal),
            StringComparer.Ordinal));

    private static IReadOnlyDictionary<string, string> Discover(string fileName, string producer)
        => DiscoverGroups(fileName, producer)[PublicV1ErrorCodes.Catalogue];

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> DiscoverGroups(string fileName, string producer)
    {
        DirectoryInfo temp = Directory.CreateTempSubdirectory("public-error-code-fixture-");
        try
        {
            string server = Path.Combine(temp.FullName, "src", "Hexalith.Memories.Server", "Endpoints");
            _ = Directory.CreateDirectory(server);
            File.WriteAllText(Path.Combine(server, fileName), producer);
            return PublicV1ErrorCodes.Discover(temp.FullName);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}
