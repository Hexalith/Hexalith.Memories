namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Net.Http.Headers;
using System.Net.Http.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Platform.CandidateTests;

using Shouldly;

/// <summary>Checks the native assertions independently of the Platform handoff.</summary>
[Collection("AspireIngestionPipeline")]
[Trait("Category", "Integration")]
public sealed class CandidateOperationsTests(AspireIngestionPipelineFixture fixture)
{
    [Fact]
    public async Task IsolatedTenantsIngestAndSearchConcurrently()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string first = await fixture.ProvisionActiveTenantAsync();
        string second = await fixture.ProvisionActiveTenantAsync();
        string name = "candidate-" + Guid.NewGuid().ToString("N")[..16];
        IngestionIntegrationTestDriver driver = new(fixture);
        string firstCase = await driver.CreateCaseAsync(first, name, token);
        string secondCase = await driver.CreateCaseAsync(second, name, token);
        await driver.WaitForCaseProjectionAsync(first, firstCase, token);
        await driver.WaitForCaseProjectionAsync(second, secondCase, token);
        using HttpClient left = Client(first);
        using HttpClient right = Client(second);
        using HttpClient anonymous = Client(null);
        await CandidateOperations.RejectAnonymousAsync(anonymous, first, token);
        string[] markers = await Task.WhenAll(
            CandidateOperations.FindAsync(left, first, name, token),
            CandidateOperations.FindAsync(right, second, name, token));
        markers[0].ShouldNotBe(markers[1]);
        await AssertAbsentAsync(left, first, markers[1], token);
        await AssertAbsentAsync(right, second, markers[0], token);
    }

    private static async Task AssertAbsentAsync(HttpClient client, string tenant, string marker, CancellationToken token)
    {
        SearchResult result = (await client.GetFromJsonAsync<SearchResult>(
            $"search?tenantId={tenant}&axis=syntactic&query={marker}", token)).ShouldNotBeNull();
        result.Degraded.ShouldBeFalse();
        result.HasIndexedMemoryUnits.ShouldBeTrue();
        result.Results.ShouldBeEmpty();
    }

    private HttpClient Client(string? tenant)
    {
        var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
        {
            BaseAddress = new Uri(fixture.MemoriesClient.BaseAddress!, "/api/v1/"),
            Timeout = TimeSpan.FromSeconds(10),
        };
        if (fixture.MemoriesClient.DefaultRequestHeaders.TryGetValues("dapr-api-token", out IEnumerable<string>? application))
        {
            client.DefaultRequestHeaders.Add("dapr-api-token", application);
        }

        if (tenant is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AspireIngestionPipelineFixture.MintServerBearer(tenant));
        }

        return client;
    }
}
