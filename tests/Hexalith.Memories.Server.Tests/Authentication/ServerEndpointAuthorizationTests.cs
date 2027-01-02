// <copyright file="ServerEndpointAuthorizationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.ServiceDefaults.Health;
using Hexalith.Memories.Telemetry;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

/// <summary>Endpoint-level guards for the Memories Server fallback authorization policy.</summary>
[Trait("Category", "Unit")]
public sealed class ServerEndpointAuthorizationTests : IClassFixture<ServerEndpointAuthorizationFixture>
{
    private readonly EventStoreWebAppFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="ServerEndpointAuthorizationTests"/> class.</summary>
    /// <param name="fixture">The shared test web host fixture.</param>
    public ServerEndpointAuthorizationTests(ServerEndpointAuthorizationFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.DaprClient.ClearReceivedCalls();
        _factory.ActorProxyFactory.ClearReceivedCalls();
        _factory.RedisDatabase.ClearReceivedCalls();
        _factory.FalkorDbDatabase.ClearReceivedCalls();
        _factory.PreflightDedup.ClearReceivedCalls();
    }

    [Fact]
    public async Task AnonymousSyntacticSearchReturnsOnlyTheApplicationChallenge()
    {
        using HttpClient client = CreateClient();
        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=abcd0123456789abcdef&axis=syntactic&query=candidate",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        response.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer realm=\"hexalith-memories-server\"");
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        System.Text.Json.JsonElement body = document.RootElement;
        body.EnumerateObject().Count().ShouldBe(5);
        body.GetProperty("type").GetString().ShouldBe("https://hexalith.dev/problems/authentication-required");
        body.GetProperty("title").GetString().ShouldBe("Unauthorized");
        body.GetProperty("status").GetInt32().ShouldBe(401);
        body.GetProperty("instance").GetString().ShouldBe("/api/v1/search");
        body.GetProperty("detail").GetString().ShouldBe("Bearer authentication is required to access the Memories Server API.");
    }

    [Fact]
    public async Task ApiEndpoint_WithoutBearer_ReturnsBearerChallenge()
    {
        using HttpClient client = CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/api/v1/handlers", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        response.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer realm=\"hexalith-memories-server\"");
    }

    [Fact]
    public async Task ApiEndpoint_WithValidBearer_ReturnsRepresentativeApiResponse()
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ServerTestBearerToken.Create());

        using HttpResponseMessage response = await client.GetAsync("/api/v1/handlers", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Memories-API-Experimental", out IEnumerable<string>? values).ShouldBeTrue();
        values.ShouldContain("HXL002");
    }

    [Fact]
    public async Task TenantPathEndpoint_WithMatchingTenant_ReachesEndpointBusinessLogic()
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/tenants/tenant-a",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("TENANT_NOT_FOUND");
        error.Code.ShouldNotBe("TENANT_FORBIDDEN");
    }

    [Theory]
    [InlineData("/api/v1/tenants/tenant-b/handlers/mismatches")]
    [InlineData("/api/v1/tenants/tenant-b/telemetry/summary")]
    [InlineData("/api/v1/tenants/tenant-b/cases/case-1/members")]
    [InlineData("/api/v1/tenants/tenant-b/cases/case-1/memory-units/memory-1")]
    [InlineData("/api/v1/tenants/tenant-b/traverse?startNodeId=memory-1")]

    // Denial must precede request validation as well as tenant state: a 400 for a missing or blank
    // startNodeId would leak that the request reached the handler for a tenant the caller cannot access.
    [InlineData("/api/v1/tenants/tenant-b/traverse")]
    [InlineData("/api/v1/tenants/tenant-b/traverse?startNodeId=")]
    [InlineData("/api/v1/tenants/tenant-b/traverse?startNodeId=memory-1&depth=bogus")]
    [InlineData("/api/v1/tenants/tenant-b/traverse?startNodeId=memory-1&depth=-1")]
    [InlineData("/api/v1/tenants/tenant-b/traverse?startNodeId=memory-1&depth=11")]
    public async Task TenantPathEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeTenantState(string path)
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));

        using HttpResponseMessage response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("TENANT_FORBIDDEN");
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        _factory.ActorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task TenantVerifyPost_WithMismatchedTenant_ReturnsOperatorForbiddenBeforeDependencies()
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));
        using var content = new ByteArrayContent([]);

        using HttpResponseMessage response = await client.PostAsync(
            "/api/v1/tenants/tenant-b/verify",
            content,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("OPERATOR_FORBIDDEN");
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        _factory.ActorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task TenantPathEndpoint_WithMalformedTenant_ReturnsTenantForbiddenBeforeTenantState()
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/tenants/bad~tenant/handlers/mismatches",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("TENANT_FORBIDDEN");
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        _factory.ActorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("syntactic")]
    [InlineData("semantic")]
    [InlineData("nl")]
    [InlineData("graph")]
    [InlineData("hybrid")]
    public async Task SearchEndpoint_WithMismatchedTenant_ReturnsTenantForbiddenBeforeSearchDependencies(string axis)
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));
        string startNode = axis == "graph" ? "&startNodeId=memory-1" : string.Empty;

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=tenant-b&query=fraud&axis={axis}{startNode}",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("TENANT_FORBIDDEN");
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        _factory.ActorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchEndpoint_WithMalformedTenant_ReturnsTenantForbiddenBeforeSearchDependencies()
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=bad~tenant&query=fraud&axis=syntactic",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("TENANT_FORBIDDEN");
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        _factory.ActorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/ingest", "document")]
    [InlineData("/api/v1/ingest/url", "url")]
    [InlineData("/api/v1/ingest/directory", "directory")]
    public async Task TenantScopedIngestSchedulingEndpoint_WithMismatchedBodyTenant_ReturnsTenantForbiddenBeforeSchedulingDependencies(
        string path,
        string requestKind)
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));

        using HttpContent content = CreateMismatchedTenantSchedulingContent(requestKind);
        using HttpResponseMessage response = await client.PostAsync(
            path,
            content,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("TENANT_FORBIDDEN");
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        _factory.PreflightDedup.ReceivedCalls().ShouldBeEmpty();
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/ingest", "document")]
    [InlineData("/api/v1/ingest/url", "url")]
    [InlineData("/api/v1/ingest/directory", "directory")]
    public async Task TenantScopedIngestSchedulingEndpoint_WithMalformedBodyTenant_ReturnsTenantForbiddenBeforeSchedulingDependencies(
        string path,
        string requestKind)
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(tenants: ["tenant-a"]));

        using HttpContent content = CreateSchedulingContent(requestKind, "bad~tenant");
        using HttpResponseMessage response = await client.PostAsync(
            path,
            content,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("TENANT_FORBIDDEN");
        _factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        _factory.PreflightDedup.ReceivedCalls().ShouldBeEmpty();
        _factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        _factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Proves unauthenticated and wrong-tenant callers on V1 file, refresh, and URL ingestion fail before EventStore acceptance, content access, reservation, or scheduling.</summary>
    [Theory]
    [InlineData(MemoriesRoutes.Ingest, false, false)]
    [InlineData(MemoriesRoutes.Ingest, false, true)]
    [InlineData(MemoriesRoutes.IngestUrl, true, false)]
    public async Task V1IngestEndpoints_UnauthenticatedAndCrossTenantPrincipals_RefuseBeforeEventStoreContentReservationOrScheduling(
        string path,
        bool isUrl,
        bool isRefresh)
    {
        var commandStore = new Hexalith.Memories.Server.Tests.Endpoints.RecordingCommandStore();
        var scheduler = Substitute.For<Hexalith.Memories.Server.Ingestion.IIngestionWorkflowScheduler>();
        var payloadStore = Substitute.For<Hexalith.Memories.Server.Ingestion.IWorkflowPayloadStore>();
        using EventStoreWebAppFactory factory = new()
        {
            MemoriesCommandStore = commandStore,
            IngestionWorkflowSchedulerOverride = scheduler,
            WorkflowPayloadStoreOverride = payloadStore,
        };
        factory.ConfigurationOverrides["EventStoreIntegration:Routing:PreflightDedupEnabled"] = "true";

        // Seed active tenant-b state so auth refusal is proven independent of missing-tenant guards.
        factory.DaprClient
            .GetStateAsync<Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-tenant-b",
                Arg.Any<Dapr.Client.ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns((Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry)new Hexalith.Memories.Server.Tenants.TenantRegistryEntry(
                new TenantInfo("tenant-b", "tenant-b", TenantStatus.Active, DateTimeOffset.UtcNow),
                WorkflowInstanceId: null));

        string jsonBody = isUrl
            ? JsonSerializer.Serialize(new UrlIngestionRequest
            {
                TenantId = "tenant-b",
                CaseId = "case-1",
                Url = "https://example.com/secret-doc",
                IngestedBy = "attacker",
                IdempotencyToken = "active-tenant-b-token",
            }, MemoriesJsonContext.Options)
            : JsonSerializer.Serialize(new IngestionInput
            {
                TenantId = "tenant-b",
                CaseId = "case-1",
                SourceUri = "file:///secret.txt",
                ContentBytes = Encoding.UTF8.GetBytes("secret bytes"),
                ContentType = "text/plain",
                SourceType = SourceType.File,
                IngestedBy = "attacker",
                IdempotencyToken = "active-tenant-b-token",
                RefreshExistingSource = isRefresh,
                SourceRevisionNumber = isRefresh ? 2 : 0,
                ExpectedMemoryUnitId = isRefresh ? "mu-prev" : null,
            }, MemoriesJsonContext.Options);

        // 1. Unauthenticated caller -> 401 Unauthorized with zero side effects and zero X-Memories-* headers.
        using (HttpClient anonymousClient = factory.CreateClient())
        using (StringContent anonContent = new(jsonBody, Encoding.UTF8, "application/json"))
        using (HttpResponseMessage anonResponse = await anonymousClient.PostAsync(path, anonContent, TestContext.Current.CancellationToken))
        {
            anonResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            anonResponse.Headers.Contains(Hexalith.Memories.Server.Ingestion.V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).ShouldBeFalse();
            anonResponse.Headers.Contains(Hexalith.Memories.Server.Ingestion.V1IngestionAcceptanceCoordinator.OperationIdHeader).ShouldBeFalse();
        }

        // 2. Authenticated tenant-a principal targeting tenant-b -> 403 TENANT_FORBIDDEN with zero side effects or disclosure.
        using (HttpClient crossTenantClient = factory.CreateClient())
        {
            crossTenantClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                ServerTestBearerToken.Create(subject: "user-tenant-a", tenants: ["tenant-a"]));
            using StringContent crossContent = new(jsonBody, Encoding.UTF8, "application/json");
            using HttpResponseMessage crossResponse = await crossTenantClient.PostAsync(path, crossContent, TestContext.Current.CancellationToken);

            crossResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            ErrorResponse error = await ReadErrorResponseAsync(crossResponse);
            error.Code.ShouldBe("TENANT_FORBIDDEN");
            crossResponse.Headers.Contains(Hexalith.Memories.Server.Ingestion.V1IngestionAcceptanceCoordinator.MemoryUnitIdHeader).ShouldBeFalse();
            crossResponse.Headers.Contains(Hexalith.Memories.Server.Ingestion.V1IngestionAcceptanceCoordinator.OperationIdHeader).ShouldBeFalse();
        }

        commandStore.CallCount.ShouldBe(0);
        scheduler.ReceivedCalls().ShouldBeEmpty();
        payloadStore.ReceivedCalls().ShouldBeEmpty();
        factory.DaprClient.ReceivedCalls().ShouldBeEmpty();
        factory.RedisDatabase.ReceivedCalls().ShouldBeEmpty();
        factory.FalkorDbDatabase.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Proves non-Active tenant status and mismatched PayloadReference.TenantId fail before EventStore acceptance.</summary>
    [Fact]
    public async Task V1IngestEndpoints_NonActiveTenantAndForeignPayloadReference_RefuseWithZeroEventStoreCalls()
    {
        var commandStore = new Hexalith.Memories.Server.Tests.Endpoints.RecordingCommandStore();
        var scheduler = Substitute.For<Hexalith.Memories.Server.Ingestion.IIngestionWorkflowScheduler>();
        using EventStoreWebAppFactory factory = new()
        {
            MemoriesCommandStore = commandStore,
            IngestionWorkflowSchedulerOverride = scheduler,
        };
        factory.DaprClient
            .GetStateAsync<Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry?>(
                "statestore",
                "tenant-registry-a0123456789abcdefghj",
                Arg.Any<Dapr.Client.ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns((Hexalith.Memories.Server.Serialization.StoredTenantRegistryEntry)new Hexalith.Memories.Server.Tenants.TenantRegistryEntry(
                new TenantInfo("a0123456789abcdefghj", "a0123456789abcdefghj", TenantStatus.Deleting, DateTimeOffset.UtcNow),
                WorkflowInstanceId: null));

        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            ServerTestBearerToken.Create(subject: "user-a", tenants: ["a0123456789abcdefghj"]));

        // 1. Non-Active tenant (Deleting) refuses both file and URL ingestion with zero EventStore calls.
        IngestionInput deletingFile = new()
        {
            TenantId = "a0123456789abcdefghj",
            CaseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            SourceUri = "file:///deleting.txt",
            ContentBytes = Encoding.UTF8.GetBytes("bytes"),
            ContentType = "text/plain",
            SourceType = SourceType.File,
            IngestedBy = "user-a",
            IdempotencyToken = "del-tok",
        };
        using (HttpResponseMessage resp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, deletingFile, MemoriesJsonContext.Options, TestContext.Current.CancellationToken))
        {
            resp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ReadErrorResponseAsync(resp)).Code.ShouldBe("TENANT_DELETING");
        }

        UrlIngestionRequest deletingUrl = new()
        {
            TenantId = "a0123456789abcdefghj",
            CaseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            Url = "https://example.com/deleting",
            IngestedBy = "user-a",
            IdempotencyToken = "del-url-tok",
        };
        using (HttpResponseMessage resp = await client.PostAsJsonAsync(MemoriesRoutes.IngestUrl, deletingUrl, MemoriesJsonContext.Options, TestContext.Current.CancellationToken))
        {
            resp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ReadErrorResponseAsync(resp)).Code.ShouldBe("TENANT_DELETING");
        }

        // 2. Mismatched PayloadReference.TenantId refuses 400 INVALID_INPUT with zero EventStore calls.
        IngestionInput foreignRef = deletingFile with
        {
            ContentBytes = null,
            PayloadReference = new("mu-foreign:sourcebytes:ref", new string('a', 64), 5, WorkflowPayloadKind.SourceBytes, "tenant-b", "mu-foreign"),
        };
        using (HttpResponseMessage resp = await client.PostAsJsonAsync(MemoriesRoutes.Ingest, foreignRef, MemoriesJsonContext.Options, TestContext.Current.CancellationToken))
        {
            resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ReadErrorResponseAsync(resp)).Code.ShouldBe("INVALID_INPUT");
        }

        commandStore.CallCount.ShouldBe(0);
        scheduler.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ApiEndpoint_WithInvalidBearer_ReturnsInvalidTokenChallenge()
    {
        using HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");

        using HttpResponseMessage response = await client.GetAsync("/api/v1/handlers", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        response.Headers.WwwAuthenticate.ToString()
            .ShouldBe("Bearer realm=\"hexalith-memories-server\", error=\"invalid_token\", error_description=\"The token is invalid\"");
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/alive")]
    [InlineData("/ready")]
    [InlineData("/dapr/subscribe")]
    public async Task InfrastructureEndpoint_WithoutBearer_DoesNotReturnUnauthorized(string path)
    {
        using HttpClient client = CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EventIngest_WithoutBearer_DoesNotReturnUnauthorized()
    {
        using HttpClient client = CreateClient();
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await client.PostAsync("/events/ingest", content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(MemoriesRoutes.CaseMembers, "GET")]
    [InlineData(MemoriesRoutes.CaseMember, "PUT")]
    [InlineData(MemoriesRoutes.CaseMember, "DELETE")]
    [InlineData(MemoriesRoutes.TenantVerify, "POST")]
    [InlineData(MemoriesRoutes.TenantTelemetrySummary, "GET")]
    [InlineData(MemoriesRoutes.Handlers, "GET")]
    [InlineData(MemoriesRoutes.TenantHandlerMismatches, "GET")]
    public void DecomposedRoutes_AreRegisteredOnceAndRequireAuthorization(string route, string method)
    {
        RouteEndpoint endpoint = GetRouteEndpoints().Single(candidate =>
            string.Equals(candidate.RoutePattern.RawText, route, StringComparison.Ordinal)
            && candidate.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains(method) == true);

        endpoint.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull();
    }

    [Fact]
    public void ApiRoutes_OnlyDaprHealthCarriesAnonymousMetadata()
    {
        List<RouteEndpoint> apiRoutes = GetRouteEndpoints()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase) == true)
            .ToList();

        apiRoutes.Count.ShouldBeGreaterThan(0);
        apiRoutes
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ShouldBe([HealthEndpointPaths.DaprApiHealth]);
    }

    [Fact]
    public void AnonymousRoutes_AreLimitedToNamedInfrastructureAndDaprActorRuntime()
    {
        string[] namedAnonymousRoutes =
        [
            "/health",
            "/alive",
            "/ready",
            HealthEndpointPaths.DaprApiHealth,
            "dapr/subscribe",
            "events/ingest",
        ];
        List<string> anonymousRoutes = GetRouteEndpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText ?? string.Empty)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

        anonymousRoutes.ShouldContain("/health");
        anonymousRoutes.ShouldContain("/alive");
        anonymousRoutes.ShouldContain("/ready");
        anonymousRoutes.ShouldContain(HealthEndpointPaths.DaprApiHealth);
        anonymousRoutes.ShouldContain("dapr/subscribe");
        anonymousRoutes.ShouldContain("events/ingest");
        anonymousRoutes.Where(IsDaprActorRuntimeRoute).ShouldNotBeEmpty();

        anonymousRoutes
            .Where(route => !namedAnonymousRoutes.Contains(route, StringComparer.OrdinalIgnoreCase))
            .Where(route => !IsDaprActorRuntimeRoute(route))
            .ShouldBeEmpty();
    }

    private HttpClient CreateClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
    });

    private List<RouteEndpoint> GetRouteEndpoints()
    {
        EndpointDataSource dataSource = _factory.Services.GetRequiredService<EndpointDataSource>();
        return dataSource.Endpoints
            .OfType<RouteEndpoint>()
            .ToList();
    }

    private static bool IsDaprActorRuntimeRoute(string route) =>
        route.StartsWith("actors/", StringComparison.OrdinalIgnoreCase)
        || route.StartsWith("/actors/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(route, "dapr/config", StringComparison.OrdinalIgnoreCase)
        || string.Equals(route, "/healthz", StringComparison.OrdinalIgnoreCase)
        || route.Contains("{actorType}", StringComparison.OrdinalIgnoreCase);

    private static async Task<ErrorResponse> ReadErrorResponseAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        ErrorResponse? error = JsonSerializer.Deserialize<ErrorResponse>(body, MemoriesJsonContext.Options);
        error.ShouldNotBeNull();
        return error;
    }

    private static HttpContent CreateMismatchedTenantSchedulingContent(string requestKind)
        => CreateSchedulingContent(requestKind, "tenant-b");

    private static HttpContent CreateSchedulingContent(string requestKind, string tenantId)
        => requestKind switch
        {
            "document" => JsonContent.Create(
                new IngestionInput
                {
                    TenantId = tenantId,
                    CaseId = "case-1",
                    SourceUri = "test://source",
                    ContentType = "text/plain",
                    SourceType = SourceType.Event,
                    IngestedBy = "spoofed-user",
                },
                options: MemoriesJsonContext.Options),
            "url" => JsonContent.Create(
                new UrlIngestionRequest
                {
                    TenantId = tenantId,
                    CaseId = "case-1",
                    Url = "https://example.com/evidence.txt",
                    IngestedBy = "spoofed-user",
                },
                options: MemoriesJsonContext.Options),
            "directory" => JsonContent.Create(
                new DirectoryIngestionRequest
                {
                    TenantId = tenantId,
                    CaseId = "case-1",
                    DirectoryPath = "/tmp/hexalith-memories-fixture",
                    IngestedBy = "spoofed-user",
                },
                options: MemoriesJsonContext.Options),
            _ => throw new ArgumentOutOfRangeException(nameof(requestKind), requestKind, "Unknown scheduling request kind."),
        };
}
