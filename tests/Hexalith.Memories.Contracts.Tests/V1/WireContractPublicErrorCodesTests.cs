// <copyright file="WireContractPublicErrorCodesTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.Tests.V1;

using Shouldly;

/// <summary>Exercises the public error catalogue directly on isolated producer source.</summary>
public sealed class WireContractPublicErrorCodesTests
{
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
                    string code = isCase ? "CASE_NOT_FOUND" : "TENANT_NOT_FOUND";
                    MUTATION
                    return new ErrorResponse(code, "Not found.", "Check the scope.");
                }

                private static void Mutate(ref string code) => code = "UNREGISTERED_PROBE";
            }
            """;
        Discover("ExportEndpoints.cs", producer.Replace("MUTATION", string.Empty, StringComparison.Ordinal)).Keys
            .ShouldBe(["CASE_NOT_FOUND", "TENANT_NOT_FOUND"]);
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

    private static IReadOnlyDictionary<string, string> Discover(string fileName, string producer)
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
