// <copyright file="MemoriesClientTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Cli.Tests.ClientRest;

using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.Memories.Client.Rest;
using Hexalith.Memories.Contracts.V1;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Shouldly;

using CaseRecord = Hexalith.Memories.Contracts.V1.Case;

public class MemoriesClientTests
{
    private static readonly Uri Endpoint = new("http://127.0.0.1:5000/");

    [Fact]
    public async Task ListCasesByNameAsync_EncodesExactNameAndFiltersLegacyResponse()
    {
        const string name = "Sample & café + preview ";
        var match = new CaseRecord("sample", "tenant-1", name, null, CaseStatus.Active, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, 0);
        CaseRecord[] payload =
        [
            match with { Id = "different-case", Name = name.ToUpperInvariant() },
            match,
            match with { Id = "trimmed-name", Name = name.TrimEnd() },
        ];
        var handler = new TestDelegatingHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, MemoriesJsonContext.Options), Encoding.UTF8, "application/json"),
        }));
        using var httpClient = new HttpClient(handler) { BaseAddress = Endpoint };
        var client = new MemoriesClient(httpClient, Options.Create(new MemoriesClientOptions { Endpoint = Endpoint }), NullLogger<MemoriesClient>.Instance);

        CancellationToken ct = TestContext.Current.CancellationToken;
        IReadOnlyList<CaseRecord> filtered = await client.ListCasesByNameAsync("tenant-1", name, ct);
        IReadOnlyList<CaseRecord> unfiltered = await client.ListCasesAsync("tenant-1", ct);

        filtered.Select(item => item.Id).ShouldBe([match.Id]);
        unfiltered.Select(item => item.Id).ShouldBe(payload.Select(item => item.Id));
        handler.Requests[0].RequestUri!.PathAndQuery.ShouldBe("/api/v1/tenants/tenant-1/cases?name=Sample+%26+caf%C3%A9+%2B+preview+");
        handler.Requests[1].RequestUri!.PathAndQuery.ShouldBe("/api/v1/tenants/tenant-1/cases");
    }

    [Fact]
    public async Task ListTenantsAsync_SuccessStatus_ReturnsDeserializedTenantSummaries()
    {
        // Arrange
        TenantSummary tenant = CreateSummary("tenant-1", "Tenant One");
        string json = JsonSerializer.Serialize(new[] { tenant }, MemoriesJsonContext.Options);
        MemoriesClient client = CreateClient(HttpStatusCode.OK, json);

        // Act
        IReadOnlyList<TenantSummary> result = await client.ListTenantsAsync(CancellationToken.None);

        // Assert
        result.Count.ShouldBe(1);
        result[0].Id.ShouldBe("tenant-1");
        result[0].DisplayName.ShouldBe("Tenant One");
    }

    [Fact]
    public async Task ListTenantsAsync_PaginatedResponse_FollowsHasMoreCursor()
    {
        // Arrange
        TenantSummary first = CreateSummary("tenant-1", "Tenant One");
        TenantSummary second = CreateSummary("tenant-2", "Tenant Two");
        var handler = new TestDelegatingHandler((request, _) =>
        {
            int offset = request.RequestUri?.Query.Contains("offset=1", StringComparison.Ordinal) == true ? 1 : 0;
            TenantSummary[] payload = offset == 0 ? [first] : [second];
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(payload, MemoriesJsonContext.Options),
                    Encoding.UTF8,
                    "application/json"),
            };
            response.Headers.Add("X-Hexalith-Offset", offset.ToString(System.Globalization.CultureInfo.InvariantCulture));
            response.Headers.Add("X-Hexalith-Limit", "1");
            response.Headers.Add("X-Hexalith-Has-More", offset == 0 ? "true" : "false");
            return Task.FromResult(response);
        });
        var httpClient = new HttpClient(handler) { BaseAddress = Endpoint };
        IOptions<MemoriesClientOptions> options = Options.Create(new MemoriesClientOptions { Endpoint = Endpoint });
        var client = new MemoriesClient(httpClient, options, NullLogger<MemoriesClient>.Instance);

        // Act
        IReadOnlyList<TenantSummary> result = await client.ListTenantsAsync(CancellationToken.None);

        // Assert
        result.Select(static tenant => tenant.Id).ShouldBe(new[] { "tenant-1", "tenant-2" });
        handler.Requests.Count.ShouldBe(2);
        handler.Requests[0].RequestUri!.Query.ShouldContain("offset=0");
        handler.Requests[1].RequestUri!.Query.ShouldContain("offset=1");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ListTenantsAsync_AuthFailures_ThrowMemoriesRemoteExceptionWithStatus(HttpStatusCode status)
    {
        // Arrange
        string body = JsonSerializer.Serialize(new ErrorResponse("AUTH_FAIL", "denied", "check creds"), MemoriesJsonContext.Options);
        MemoriesClient client = CreateClient(status, body);

        // Act
        MemoriesRemoteException exception = await Should.ThrowAsync<MemoriesRemoteException>(
            () => client.ListTenantsAsync(CancellationToken.None));

        // Assert
        exception.StatusCode.ShouldBe(status);
        exception.Error.Code.ShouldBe("AUTH_FAIL");
    }

    [Fact]
    public async Task ListTenantsAsync_500WithErrorResponseBody_ParsesErrorResponse()
    {
        // Arrange
        string body = JsonSerializer.Serialize(new ErrorResponse("SERVER_DOWN", "internal", "retry later"), MemoriesJsonContext.Options);
        MemoriesClient client = CreateClient(HttpStatusCode.InternalServerError, body);

        // Act
        MemoriesRemoteException exception = await Should.ThrowAsync<MemoriesRemoteException>(
            () => client.ListTenantsAsync(CancellationToken.None));

        // Assert
        exception.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        exception.Error.Code.ShouldBe("SERVER_DOWN");
        exception.Error.Suggestion.ShouldBe("retry later");
    }

    [Fact]
    public async Task ListTenantsAsync_MalformedJsonOn2xx_ThrowsMemoriesRemoteException()
    {
        // Arrange - server returns 200 with malformed payload (not masked as success).
        MemoriesClient client = CreateClient(HttpStatusCode.OK, "not valid json");

        // Act & Assert
        MemoriesRemoteException exception = await Should.ThrowAsync<MemoriesRemoteException>(
            () => client.ListTenantsAsync(CancellationToken.None));
        exception.Error.Code.ShouldBe("INVALID_RESPONSE");
    }

    [Fact]
    public async Task ProbeHealthAsync_Ok_ReturnsTrue()
    {
        MemoriesClient client = CreateClient(HttpStatusCode.OK, string.Empty);
        bool result = await client.ProbeHealthAsync(CancellationToken.None);
        result.ShouldBeTrue();
    }

    [Fact]
    public async Task ProbeHealthAsync_Accepted_ReturnsTrue()
    {
        MemoriesClient client = CreateClient(HttpStatusCode.Accepted, string.Empty);
        bool result = await client.ProbeHealthAsync(CancellationToken.None);
        result.ShouldBeTrue();
    }

    [Fact]
    public async Task ProbeHealthAsync_ServiceUnavailable_ReturnsFalse()
    {
        MemoriesClient client = CreateClient(HttpStatusCode.ServiceUnavailable, string.Empty);
        bool result = await client.ProbeHealthAsync(CancellationToken.None);
        result.ShouldBeFalse();
    }

    // Story 18.4 (AC1) — IngestAsync graduated out of HXL001. These tests call it WITHOUT any
    // `#pragma warning disable HXL001`; their mere compilation under TreatWarningsAsErrors proves the
    // experimental marker is gone.
    [Fact]
    public async Task IngestAsync_AtContentLimit_SendsRequest()
    {
        (MemoriesClient client, Func<string?> capturedBody) = CreateCapturingClient("{\"instanceId\":\"workflow\"}");

        string result = await client.IngestAsync("tenant", "case", "urn:source",
            new byte[IngestionInput.MaxContentBytes], "text/plain", "producer", null,
            TestContext.Current.CancellationToken);

        result.ShouldBe("workflow");
        capturedBody().ShouldNotBeNull();
    }

    [Fact]
    public async Task IngestAndRefresh_AboveContentLimit_RejectBeforeSendingRequest()
    {
        (MemoriesClient client, Func<string?> capturedBody) = CreateCapturingClient("{\"instanceId\":\"workflow\"}");
        byte[] content = new byte[IngestionInput.MaxContentBytes + 1];
        CancellationToken token = TestContext.Current.CancellationToken;

        (await Should.ThrowAsync<ArgumentOutOfRangeException>(() => client.IngestAsync(
            "tenant", "case", "urn:source", content, "text/plain", "producer", null, token))).ParamName.ShouldBe("content");
        (await Should.ThrowAsync<ArgumentOutOfRangeException>(() => client.IngestAsync(
            "tenant", "case", "urn:source", content, "text/plain", "producer", null, "retry", token))).ParamName.ShouldBe("content");
        (await Should.ThrowAsync<ArgumentOutOfRangeException>(() => client.RefreshAsync(
            "tenant", "case", "urn:source", content, "text/plain", "producer", null, "retry", "predecessor", 1, token))).ParamName.ShouldBe("content");
        capturedBody().ShouldBeNull();
    }

    [Fact]
    public async Task IngestAsync_StableOverload_CompilesWithoutHxl001AndOmitsToken()
    {
        (MemoriesClient client, Func<string?> capturedBody) = CreateCapturingClient("{\"instanceId\":\"wf-1\"}");

        string instanceId = await client.IngestAsync(
            "tenant-1",
            "case-1",
            "file:///doc.pdf",
            Encoding.UTF8.GetBytes("hello"),
            "text/plain",
            "user@example.com",
            metadata: null,
            CancellationToken.None);

        instanceId.ShouldBe("wf-1");
        string? body = capturedBody();
        body.ShouldNotBeNull();
        body.ShouldContain("\"idempotencyToken\":null");
    }

    [Fact]
    public async Task IngestAsync_TokenOverload_SendsIdempotencyTokenInRequestBody()
    {
        (MemoriesClient client, Func<string?> capturedBody) = CreateCapturingClient("{\"instanceId\":\"wf-2\"}");

        string instanceId = await client.IngestAsync(
            "tenant-1",
            "case-1",
            "file:///doc.pdf",
            Encoding.UTF8.GetBytes("hello"),
            "text/plain",
            "user@example.com",
            metadata: null,
            idempotencyToken: "idem-xyz",
            CancellationToken.None);

        instanceId.ShouldBe("wf-2");
        string? body = capturedBody();
        body.ShouldNotBeNull();
        body.ShouldContain("\"idempotencyToken\":\"idem-xyz\"");
    }

    [Fact]
    public async Task IngestAsync_TokenOverload_BlankToken_NormalizesToNullOnWire()
    {
        // A blank/whitespace token must not become a dedup identity — the client normalizes it to null so
        // dedup falls back to the sourceUri natural key (matching DedupKeyBuilder.BuildIdentityKey).
        (MemoriesClient client, Func<string?> capturedBody) = CreateCapturingClient("{\"instanceId\":\"wf-3\"}");

        string instanceId = await client.IngestAsync(
            "tenant-1",
            "case-1",
            "file:///doc.pdf",
            Encoding.UTF8.GetBytes("hello"),
            "text/plain",
            "user@example.com",
            metadata: null,
            idempotencyToken: "   ",
            CancellationToken.None);

        instanceId.ShouldBe("wf-3");
        string? body = capturedBody();
        body.ShouldNotBeNull();
        body.ShouldContain("\"idempotencyToken\":null");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitRefreshCarriesPublicationBindingsWhileOrdinaryIngestRetainsDefaults(bool refresh)
    {
        (MemoriesClient client, Func<string?> capturedBody) = CreateCapturingClient("{\"instanceId\":\"workflow\"}", refresh ? SourceRefreshProtocol.Version : null);
        byte[] content = Encoding.UTF8.GetBytes("changed revision");
        string result = refresh
            ? await client.RefreshAsync("tenant", "case", "urn:source", content, "text/plain", "producer", null,
                "stable-retry", "predecessor", 42, TestContext.Current.CancellationToken, "fenced-version")
            : await client.IngestAsync("tenant", "case", "urn:source", content, "text/plain", "producer", null,
                "stable-retry", TestContext.Current.CancellationToken);
        result.ShouldBe("workflow");
        using JsonDocument document = JsonDocument.Parse(capturedBody().ShouldNotBeNull());
        JsonElement body = document.RootElement;
        body.GetProperty("refreshExistingSource").GetBoolean().ShouldBe(refresh);
        body.GetProperty("sourceRevisionNumber").GetInt64().ShouldBe(refresh ? 42 : 0);
        body.GetProperty("expectedMemoryUnitId").GetString().ShouldBe(refresh ? "predecessor" : null);
        body.GetProperty("reopenSourceVersion").GetString().ShouldBe(refresh ? "fenced-version" : null);
        body.GetProperty("idempotencyToken").GetString().ShouldBe("stable-retry");
        body.GetProperty("contentBytes").GetBytesFromBase64().ShouldBe(content);
        body.GetProperty("sourceInventoryTracked").GetBoolean().ShouldBeFalse();
        body.GetProperty("refreshIdentityDigest").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unsupported-refresh")]
    [InlineData("source-refresh-v1, source-refresh-v1")]
    public async Task OlderProducerIgnoringRefreshFieldsCannotReturnQualifiedRefreshSuccess(string? acknowledgement)
    {
        (MemoriesClient client, _) = CreateCapturingClient("{\"instanceId\":\"old-canonical-workflow\"}", acknowledgement);
        MemoriesRemoteException failure = await Should.ThrowAsync<MemoriesRemoteException>(() => client.RefreshAsync("tenant", "case", "urn:source",
            Encoding.UTF8.GetBytes("changed"), "text/plain", "producer", null, "retry", "old-canonical", 2, TestContext.Current.CancellationToken));
        failure.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        failure.Error.Code.ShouldBe("INVALID_RESPONSE");
        failure.Error.Message.ShouldContain("did not acknowledge");
    }

    [Fact]
    public async Task IngestAndRefreshAsync_ParseIngestionAcceptedResponseAndSurfaceEventStoreErrorCodes()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string acceptedJson = JsonSerializer.Serialize(
            new IngestionAcceptedResponse("mu-accepted-1", "mu-accepted-1", "ing-0123456789abcdef0123456789abcdef"),
            MemoriesJsonContext.Options);
        (MemoriesClient okClient, _) = CreateCapturingClient(acceptedJson, SourceRefreshProtocol.Version);

        string ingestId = await okClient.IngestAsync(
            "tenant-1",
            "case-1",
            "file:///doc.txt",
            Encoding.UTF8.GetBytes("hello"),
            "text/plain",
            "user-1",
            metadata: null,
            idempotencyToken: "tok-1",
            ct);
        ingestId.ShouldBe("mu-accepted-1");

        string refreshId = await okClient.RefreshAsync(
            "tenant-1",
            "case-1",
            "file:///doc.txt",
            Encoding.UTF8.GetBytes("hello-v2"),
            "text/plain",
            "user-1",
            metadata: null,
            idempotencyToken: "tok-refresh",
            expectedMemoryUnitId: "mu-prev",
            sourceRevisionNumber: 2,
            ct);
        refreshId.ShouldBe("mu-accepted-1");

        (HttpStatusCode Status, string Code)[] errorCases =
        [
            (HttpStatusCode.Conflict, "INGESTION_IDEMPOTENCY_CONFLICT"),
            (HttpStatusCode.UnprocessableEntity, "INGESTION_COMMAND_REJECTED"),
            (HttpStatusCode.ServiceUnavailable, "INGESTION_ACCEPTANCE_UNCERTAIN"),
            (HttpStatusCode.ServiceUnavailable, "INGESTION_SCHEDULING_PENDING_RECOVERY"),
        ];

        foreach ((HttpStatusCode status, string code) in errorCases)
        {
            var handler = new TestDelegatingHandler((_, _) =>
            {
                HttpResponseMessage response = new(status)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(new ErrorResponse(code, $"Error {code}", "Retry or reconcile."), MemoriesJsonContext.Options),
                        Encoding.UTF8,
                        "application/json"),
                };
                if (status == HttpStatusCode.ServiceUnavailable)
                {
                    response.Headers.TryAddWithoutValidation("Retry-After", "5");
                }

                return Task.FromResult(response);
            });
            using var httpClient = new HttpClient(handler) { BaseAddress = Endpoint };
            var errorClient = new MemoriesClient(
                httpClient,
                Options.Create(new MemoriesClientOptions { Endpoint = Endpoint }),
                NullLogger<MemoriesClient>.Instance);

            MemoriesRemoteException ingestFailure = await Should.ThrowAsync<MemoriesRemoteException>(() =>
                errorClient.IngestAsync(
                    "tenant-1",
                    "case-1",
                    "file:///doc.txt",
                    Encoding.UTF8.GetBytes("hello"),
                    "text/plain",
                    "user-1",
                    metadata: null,
                    idempotencyToken: "tok-err",
                    ct));
            ingestFailure.StatusCode.ShouldBe(status);
            ingestFailure.Error.Code.ShouldBe(code);

            MemoriesRemoteException refreshFailure = await Should.ThrowAsync<MemoriesRemoteException>(() =>
                errorClient.RefreshAsync(
                    "tenant-1",
                    "case-1",
                    "file:///doc.txt",
                    Encoding.UTF8.GetBytes("hello"),
                    "text/plain",
                    "user-1",
                    metadata: null,
                    idempotencyToken: "tok-err",
                    expectedMemoryUnitId: "mu-prev",
                    sourceRevisionNumber: 2,
                    ct));
            refreshFailure.StatusCode.ShouldBe(status);
            refreshFailure.Error.Code.ShouldBe(code);
        }
    }

    private static (MemoriesClient Client, Func<string?> CapturedBody) CreateCapturingClient(string responseBody, string? refreshAcknowledgement = null)
    {
        string? captured = null;
        var handler = new TestDelegatingHandler(async (request, ct) =>
        {
            captured = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            var response = new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
            };
            if (refreshAcknowledgement is not null) { response.Headers.Add(SourceRefreshProtocol.AcknowledgementHeader, refreshAcknowledgement); }
            return response;
        });
        var httpClient = new HttpClient(handler) { BaseAddress = Endpoint };
        IOptions<MemoriesClientOptions> options = Options.Create(new MemoriesClientOptions { Endpoint = Endpoint });
        var client = new MemoriesClient(httpClient, options, NullLogger<MemoriesClient>.Instance);
        return (client, () => captured);
    }

    private static MemoriesClient CreateClient(HttpStatusCode status, string body)
    {
        var handler = new TestDelegatingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            }));
        var httpClient = new HttpClient(handler) { BaseAddress = Endpoint };
        IOptions<MemoriesClientOptions> options = Options.Create(new MemoriesClientOptions { Endpoint = Endpoint });
        return new MemoriesClient(httpClient, options, NullLogger<MemoriesClient>.Instance);
    }

    private static TenantSummary CreateSummary(string id, string displayName)
        => new()
        {
            Id = id,
            DisplayName = displayName,
            Status = TenantStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow,
            IndexSizes = new TenantIndexSizes(null, null, null),
            IndexStatus = new TenantIndexStatus(IndexHealth.Unknown, IndexHealth.Unknown, IndexHealth.Unknown),
            ReindexRequired = false,
        };
}
