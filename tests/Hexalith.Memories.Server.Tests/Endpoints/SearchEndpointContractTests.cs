// <copyright file="SearchEndpointContractTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Endpoints;

using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Search;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Regression tests for the deferred Story 7.5 search/traverse contract gaps.
/// These exercise the real minimal-API delegates through <see cref="TelemetryWebAppFactory"/>
/// while stubbing only the actor and backend seams needed for each failure path.
/// </summary>
[Collection(TelemetryTestCollection.Name)]
public sealed class SearchEndpointContractTests : IClassFixture<SearchEndpointContractFixture>
{
    private const string StoreName = "statestore";

    private readonly TelemetryWebAppFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SearchEndpointContractTests"/> class.</summary>
    /// <param name="fixture">Shared telemetry web application host fixture.</param>
    public SearchEndpointContractTests(SearchEndpointContractFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        fixture.Reset();
        _factory = fixture.Factory;
    }

    [Theory]
    [InlineData("/api/v1/search?tenantId=acme-search&query=publication&axis=graph&startNodeId=unit", "search")]
    [InlineData("/api/v1/tenants/acme-search/traverse?startNodeId=unit", "traverse")]
    public async Task GraphPublicationOverlapReturnsRetryableConflictWithErrorTelemetry(string route, string operation)
    {
        StubTenantActive("acme-search");
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns((RedisValue)"1");
        _factory.RedisDatabase.ScriptEvaluateAsync(Arg.Is<string>(script => script.Contains("local current=redis.call('GET'", StringComparison.Ordinal)),
            Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>()).Returns(RedisResult.Create((RedisValue)0));
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(route, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadErrorResponseAsync(response)).Code.ShouldBe("SOURCE_PUBLICATION_CHANGED");
        AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures.Select(capture => capture.AuditEvent)
            .OfType<AccessTelemetryEvent>().Single(item => item.OperationType == operation);
        audit.Outcome.ShouldBe("error"); audit.ErrorCode.ShouldBe("SOURCE_PUBLICATION_CHANGED"); audit.ResultCount.ShouldBeNull();
    }

    [Fact]
    public async Task PublicationMismatchReturnsErrorTelemetryWithoutRecordingASuccessfulResultCount()
    {
        StubTenantActive("acme-search");
        StubFusionWeights(new FusionWeights());
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns((RedisValue)"1");
        _factory.RedisDatabase.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns([(RedisValue)"1", (RedisValue)"current-unit"]);
        using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<HybridSearchService>();
            services.AddSingleton(CreateHybridSearchServiceWithSyntacticResults(MakeSyntacticResult("retired-unit")));
        }));
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=publication&axis=hybrid&axes=syntactic");
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadErrorResponseAsync(response)).Code.ShouldBe("SOURCE_PUBLICATION_CHANGED");
        AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures.Select(capture => capture.AuditEvent)
            .OfType<AccessTelemetryEvent>().Single(item => item.OperationType == "search");
        audit.Outcome.ShouldBe("error"); audit.ErrorCode.ShouldBe("SOURCE_PUBLICATION_CHANGED"); audit.ResultCount.ShouldBeNull();
    }

    [Theory]
    [InlineData("2147483647")]
    [InlineData("-1")]
    [InlineData("url,event")]
    public async Task SearchRejectsInvalidSourceTypeBeforeRetrieval(string sourceType)
    {
        StubTenantActive("acme-search");
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=acme-search&query=foo&axis=syntactic&sourceType={sourceType}&caseId=missing-case",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadErrorResponseAsync(response)).Code.ShouldBe("INVALID_SOURCE_TYPE");
        await _factory.RedisDatabase.DidNotReceive().HashGetAllAsync("acme-search:case:missing-case", Arg.Any<CommandFlags>());
        await _factory.RedisDatabase.DidNotReceive().ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
    }

    [Theory]
    [InlineData("syntactic", '\0', 1)]
    [InlineData("syntactic&startNodeId=mu-1", '\u001f', 1)]
    [InlineData("semantic", '\u007f', 1)]
    [InlineData("semantic&startNodeId=mu-1", '\u007f', 1)]
    [InlineData("nl", '\u0081', 1)]
    [InlineData("graph&startNodeId=mu-1", 'a', 8193)]
    [InlineData("hybrid&axes=syntactic,graph&graphStartNodeId=mu-1", 'é', 4097)]
    public async Task SearchRejectsInvalidMetadataQueryBeforeCaseLookupAndRetrieval(string axis, char character, int repeats)
    {
        StubTenantActive("acme-search");
        const string privateFilterValue = "private-metadata,";
        string submittedFilter = repeats == 1 ? privateFilterValue + character : new string(character, repeats);
        string metadataQuery = Uri.EscapeDataString(submittedFilter);
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=acme-search&query=foo&axis={axis}&caseId=missing-case&metadataQuery={metadataQuery}",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("INVALID_INPUT");
        error.Message.ShouldContain("metadataQuery");
        error.Message.ShouldNotContain(submittedFilter);
        error.Suggestion.ShouldNotContain(submittedFilter);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(privateFilterValue);
        await _factory.RedisDatabase.DidNotReceive().HashGetAllAsync("acme-search:case:missing-case", Arg.Any<CommandFlags>());
        await _factory.RedisDatabase.DidNotReceive().ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
        await _factory.FalkorDbDatabase.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object[]>());
        await _factory.FalkorDbDatabase.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
        _factory.ActorProxyFactory.DidNotReceiveWithAnyArgs().CreateActorProxy<ITenantConfigurationActor>(default!, default!);

        AccessTelemetryEvent audit = _factory.AuditLogs.AccessTelemetryCaptures.Select(capture => capture.AuditEvent)
            .OfType<AccessTelemetryEvent>().Single(item => item.OperationType == "search");
        audit.Outcome.ShouldBe("error");
        audit.ErrorCode.ShouldBe("INVALID_INPUT");
        audit.ResultCount.ShouldBeNull();
        JsonSerializer.Serialize(audit, MemoriesJsonContext.Options).ShouldNotContain(privateFilterValue);
    }

    [Theory]
    [InlineData("")]
    [InlineData("&sourceType=not-a-source-type")]
    public async Task SearchRejectsInvalidMetadataQueryWithoutCaseScopeBeforeRetrieval(string sourceTypeQuery)
    {
        StubTenantActive("acme-search");
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=acme-search&query=foo&metadataQuery=text%00{sourceTypeQuery}",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("INVALID_INPUT");
        error.Message.ShouldContain("metadataQuery");
        await _factory.RedisDatabase.DidNotReceive().ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
    }

    [Theory]
    [InlineData("tenant-outside-claims", HttpStatusCode.Forbidden, "TENANT_FORBIDDEN")]
    [InlineData("acme-search", HttpStatusCode.NotFound, "TENANT_NOT_FOUND")]
    public async Task SearchPreservesTenantRejectionWhenMetadataQueryIsInvalid(string tenantId, HttpStatusCode expectedStatus, string expectedCode)
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId={tenantId}&query=foo&metadataQuery=%00",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus);
        (await ReadErrorResponseAsync(response)).Code.ShouldBe(expectedCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HybridSearchPassesValidMetadataQueryToBackendWithoutChangingIt(bool atByteLimit)
    {
        StubTenantActive("acme-search");
        StubFusionWeights(new FusionWeights());
        string metadataQuery = atByteLimit ? new string('é', 4096) : " \tŻółć, 日本語 (v2)?* = café\n";
        SearchQuery? observedQuery = null;
        using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<HybridSearchService>();
            services.AddSingleton(new HybridSearchService(
                searchQuery =>
                {
                    observedQuery = searchQuery;
                    return Task.FromResult(new SearchResult
                    {
                        Results = [],
                        TotalCount = 0,
                        HasIndexedMemoryUnits = true,
                        Query = searchQuery.Query,
                    });
                },
                (_, _, _) => throw new InvalidOperationException("Semantic axis should not run."),
                (_, _, _, _) => throw new InvalidOperationException("Graph axis should not run."),
                NullLogger<HybridSearchService>.Instance));
        }));
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=acme-search&query=foo&axis=hybrid&axes=syntactic&metadataQuery={Uri.EscapeDataString(metadataQuery)}",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        observedQuery.ShouldNotBeNull();
        observedQuery.MetadataQuery.ShouldBe(metadataQuery);
    }

    [Fact]
    public async Task DefaultSyntacticSearchAppliesValidMetadataQuery()
    {
        StubTenantActive("acme-search");
        _factory.RedisDatabase.ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create([
                RedisResult.Create([RedisResult.Create(0)]),
                RedisResult.Create([RedisResult.Create([RedisResult.Create((RedisValue)"Warning")])]),
            ]));
        const string metadataQuery = "métadonnées: [v2]";
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=acme-search&query=foo&metadataQuery={Uri.EscapeDataString(metadataQuery)}",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string expectedFilter = $"@metadataText:({RediSearchQueryEscaper.EscapeText(metadataQuery)})";
        await _factory.RedisDatabase.Received().ExecuteAsync(
            "FT.PROFILE",
            Arg.Is<ICollection<object>>(args => args.Any(arg => arg.ToString()!.Contains(expectedFilter, StringComparison.Ordinal))),
            Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task GraphSearchAppliesValidMetadataQueryToTraversedCandidates()
    {
        StubTenantActive("acme-search");
        StubTraversedNodes("mu-1", "mu-2");
        IBatch batch = Substitute.For<IBatch>();
        _factory.RedisDatabase.CreateBatch(Arg.Any<object>()).Returns(batch);
        batch.HashGetAsync(IndexSchemaDefinitions.BuildSyntacticKey("acme-search", "mu-1"), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns([(RedisValue)"first", "file:///first.txt", "file", RedisValue.Null, "edition=k, title: café [v2]"]);
        batch.HashGetAsync(IndexSchemaDefinitions.BuildSyntacticKey("acme-search", "mu-2"), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns([(RedisValue)"second", "file:///second.txt", "file", RedisValue.Null, "edition=k, unrelated metadata"]);
        const string metadataQuery = "café [v2]";
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=acme-search&axis=graph&startNodeId=mu-1&metadataQuery={Uri.EscapeDataString(metadataQuery)}",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        SearchResult? result = await response.Content.ReadFromJsonAsync<SearchResult>(MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        result.ShouldNotBeNull();
        result.Results.ShouldHaveSingleItem().MemoryUnitId.ShouldBe("mu-1");
    }

    [Theory]
    [InlineData("FiLe")]
    [InlineData("0")]
    public async Task SyntacticSearchReportsClampedPageWindowEvenWhenEmpty(string sourceType)
    {
        StubTenantActive("acme-search");
        _factory.RedisDatabase.ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create([
                RedisResult.Create([RedisResult.Create(0)]),
                RedisResult.Create([RedisResult.Create([RedisResult.Create((RedisValue)"Warning")])]),
            ]));
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId=acme-search&query=foo&axis=syntactic&sourceType={sourceType}&maxResults=1000&offset=-4",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        SearchResult? result = await response.Content.ReadFromJsonAsync<SearchResult>(MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        result.ShouldNotBeNull();
        result.Results.ShouldBeEmpty();
        result.Offset.ShouldBe(0);
        result.MaxResults.ShouldBe(100);
        await _factory.RedisDatabase.Received().ExecuteAsync(
            "FT.PROFILE",
            Arg.Is<ICollection<object>>(args => args.Any(arg => arg.ToString()!.Contains("@sourceType:{file}", StringComparison.Ordinal))),
            Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task HybridSearch_WithSeparatorOnlyAxes_ReturnsInvalidAxis()
    {
        StubTenantActive("acme-search");

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=foo&axis=hybrid&axes=,,,");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("INVALID_AXIS");
        error.Message.ShouldContain("at least one search axis");
        _factory.ActorProxyFactory.DidNotReceiveWithAnyArgs().CreateActorProxy<ITenantConfigurationActor>(default!, default!);
    }

    [Theory]
    [InlineData("syntactic", false, "BACKEND_UNAVAILABLE")]
    [InlineData("syntactic", true, "BACKEND_UNAVAILABLE")]
    [InlineData("syntactic&startNodeId=mu-1", false, "BACKEND_UNAVAILABLE")]
    [InlineData("syntactic&startNodeId=mu-1", true, "BACKEND_UNAVAILABLE")]
    [InlineData("hybrid&axes=syntactic", false, "ALL_BACKENDS_UNAVAILABLE")]
    [InlineData("hybrid&axes=syntactic", true, "ALL_BACKENDS_UNAVAILABLE")]
    public async Task SyntacticSearch_IncompleteExecution_ReturnsRetryableBackendUnavailable(string axis, bool timeout, string expectedCode)
    {
        StubTenantActive("acme-search");
        StubFusionWeights(new FusionWeights());
        _factory.RedisDatabase.ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(timeout
                ? RedisResult.Create([RedisResult.Create([RedisResult.Create(0)]), RedisResult.Create([
                    RedisResult.Create([RedisResult.Create((RedisValue)"Warning"), RedisResult.Create((RedisValue)"Timeout limit was reached")])])])
                : RedisResult.Create([RedisResult.Create((RedisValue)"missing-completion-profile")]));
        StubTraversedNodes("mu-1");
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync($"/api/v1/search?tenantId=acme-search&query=qualification&axis={axis}");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadErrorResponseAsync(response)).Code.ShouldBe(expectedCode);
        GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
        await _factory.RedisDatabase.Received().ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task SemanticSearch_WhenEmbeddingConfigActorUnavailable_ReturnsBackendUnavailable()
    {
        StubTenantActive("acme-search");
        StubSemanticConfigFailure(new Dapr.DaprException("down"));

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=foo&axis=semantic");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("BACKEND_UNAVAILABLE");
        GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
    }

    [Fact]
    public async Task GraphScopedSemanticSearch_WhenEmbeddingConfigActorUnavailable_ReturnsBackendUnavailable()
    {
        StubTenantActive("acme-search");
        StubSemanticConfigFailure(new Dapr.DaprException("down"));

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=foo&axis=semantic&startNodeId=mu-1");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("BACKEND_UNAVAILABLE");
        GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
    }

    [Fact]
    public async Task HybridSemanticOnly_WhenEmbeddingConfigActorUnavailable_ReturnsBackendUnavailable()
    {
        StubTenantActive("acme-search");
        StubSemanticConfigFailure(new Dapr.DaprException("down"));

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=foo&axis=hybrid&axes=semantic");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("BACKEND_UNAVAILABLE");
        GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
    }

    [Fact]
    public async Task NaturalLanguageSearch_WhenEmbeddingConfigActorUnavailable_ReturnsBackendUnavailable()
    {
        StubTenantActive("acme-search");
        StubSemanticConfigFailure(new Dapr.DaprException("down"));

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=foo&axis=nl");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("BACKEND_UNAVAILABLE");
        GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
    }

    [Fact]
    public async Task GraphSearch_WhenCandidateWindowExceeded_ReturnsPaginationLimitExceeded()
    {
        StubTenantActive("acme-search");

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&axis=graph&startNodeId=mu-1&offset=901&maxResults=100");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("PAGINATION_LIMIT_EXCEEDED");
        error.Suggestion.ShouldContain("Reduce offset or maxResults");
    }

    [Fact]
    public async Task HybridSearch_WhenCandidateWindowExceeded_ReturnsPaginationLimitExceeded()
    {
        StubTenantActive("acme-search");

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=foo&axis=hybrid&axes=syntactic&offset=901&maxResults=100");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("PAGINATION_LIMIT_EXCEEDED");
        error.Suggestion.ShouldContain("Reduce offset or maxResults");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("timeout")]
    [InlineData("connection")]
    public async Task HybridSearch_WithFusedCaseAttribution_ReturnsGroupsWhenCaseNamesAreUnavailable(string? redisFailure)
    {
        StubTenantActive("acme-search");
        if (redisFailure is null)
        {
            StubCaseNames(("case-alpha", "Alpha Case"), ("case-beta", "Beta Case"));
        }
        else
        {
            Exception failure = redisFailure == "timeout"
                ? new RedisTimeoutException(CommandFlags.None, "Case-name query timed out.", CommandStatus.Unknown)
                : new RedisConnectionException(ConnectionFailureType.SocketFailure, CommandFlags.None, "Case-name query disconnected.");
            IBatch batch = Substitute.For<IBatch>();
            _factory.RedisDatabase.CreateBatch(Arg.Any<object>()).Returns(batch);
            batch.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
                .Returns(Task.FromException<RedisValue>(failure));
        }

        using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<HybridSearchService>();
                services.AddSingleton(CreateHybridSearchServiceWithSyntacticResults(
                    new ScoredResult
                    {
                        MemoryUnitId = "mu-alpha",
                        Score = 42.0,
                        ContentSnippet = "Alpha scoped content",
                        SourceUri = "file:///alpha.txt",
                        SourceType = SourceType.File,
                        Axis = "syntactic",
                        CaseId = "case-alpha",
                        AnnotationsCount = 2,
                    },
                    new ScoredResult
                    {
                        MemoryUnitId = "mu-beta",
                        Score = 21.0,
                        ContentSnippet = "Beta scoped content",
                        SourceUri = "file:///beta.txt",
                        SourceType = SourceType.File,
                        Axis = "syntactic",
                        CaseId = "case-beta",
                        AnnotationsCount = 3,
                    }));
            });
        });
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=acme-search&query=calibration&axis=hybrid&axes=syntactic");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        HybridSearchResult? result = await response.Content.ReadFromJsonAsync<HybridSearchResult>(MemoriesJsonContext.Options);
        result.ShouldNotBeNull();
        result.AxesUsed.ShouldBe(["syntactic"]);
        result.Results.Count.ShouldBe(2);

        FusedScoredResult alpha = result.Results.Single(r => r.MemoryUnitId == "mu-alpha");
        alpha.CaseId.ShouldBe("case-alpha");
        alpha.CaseName.ShouldBe(redisFailure is null ? "Alpha Case" : null);
        alpha.AnnotationsCount.ShouldBe(2);
        alpha.SyntacticScore.ShouldNotBeNull();

        FusedScoredResult beta = result.Results.Single(r => r.MemoryUnitId == "mu-beta");
        beta.CaseId.ShouldBe("case-beta");
        beta.CaseName.ShouldBe(redisFailure is null ? "Beta Case" : null);
        beta.AnnotationsCount.ShouldBe(3);
        beta.SyntacticScore.ShouldNotBeNull();

        result.CaseGroups.ShouldNotBeNull();
        CaseGroupSummary alphaGroup = result.CaseGroups.Single(g => g.CaseId == "case-alpha");
        alphaGroup.CaseName.ShouldBe(redisFailure is null ? "Alpha Case" : "case-alpha");
        alphaGroup.ResultCount.ShouldBe(1);
        CaseGroupSummary betaGroup = result.CaseGroups.Single(g => g.CaseId == "case-beta");
        betaGroup.CaseName.ShouldBe(redisFailure is null ? "Beta Case" : "case-beta");
        betaGroup.ResultCount.ShouldBe(1);

        using HttpResponseMessage secondPage = await client.GetAsync(
            "/api/v1/search?tenantId=acme-search&query=calibration&axis=hybrid&axes=syntactic&offset=1&maxResults=1",
            TestContext.Current.CancellationToken);

        secondPage.StatusCode.ShouldBe(HttpStatusCode.OK);
        HybridSearchResult? paged = await secondPage.Content.ReadFromJsonAsync<HybridSearchResult>(MemoriesJsonContext.Options, TestContext.Current.CancellationToken);
        paged.ShouldNotBeNull();
        paged.Offset.ShouldBe(1);
        paged.MaxResults.ShouldBe(1);
        paged.TotalCount.ShouldBe(2);
        paged.Results.Single().MemoryUnitId.ShouldBe("mu-beta");
    }

    [Fact]
    public async Task HybridSearch_Explain_WhenNoQueryWeights_ShouldUseTenantFusionWeights()
    {
        StubTenantActive("acme-search");
        var tenantWeights = new FusionWeights
        {
            SyntacticWeight = 0.7,
            SemanticWeight = 0.2,
            NlWeight = 0.05,
            GraphWeight = 0.05,
        };
        StubFusionWeights(tenantWeights);

        using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<HybridSearchService>();
                services.AddSingleton(CreateHybridSearchServiceWithSyntacticResults(MakeSyntacticResult("mu-weight")));
            });
        });
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=acme-search&query=weights&axis=hybrid&axes=syntactic&explain=true");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        HybridSearchResult? result = await response.Content.ReadFromJsonAsync<HybridSearchResult>(MemoriesJsonContext.Options);
        result.ShouldNotBeNull();
        result.Explanation.ShouldNotBeNull();
        result.Explanation.WeightsUsed.ShouldBe(tenantWeights);
    }

    [Fact]
    public async Task HybridSearch_Explain_WhenQueryWeightsProvided_ShouldOverrideTenantFusionWeights()
    {
        StubTenantActive("acme-search");
        StubFusionWeights(new FusionWeights
        {
            SyntacticWeight = 0.7,
            SemanticWeight = 0.2,
            NlWeight = 0.05,
            GraphWeight = 0.05,
        });

        using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<HybridSearchService>();
                services.AddSingleton(CreateHybridSearchServiceWithSyntacticResults(MakeSyntacticResult("mu-query-weight")));
            });
        });
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=acme-search&query=weights&axis=hybrid&axes=syntactic&explain=true&syntacticWeight=1&semanticWeight=0&nlWeight=0&graphWeight=0");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        HybridSearchResult? result = await response.Content.ReadFromJsonAsync<HybridSearchResult>(MemoriesJsonContext.Options);
        result.ShouldNotBeNull();
        result.Explanation.ShouldNotBeNull();
        result.Explanation.WeightsUsed.ShouldBe(new FusionWeights
        {
            SyntacticWeight = 1.0,
            SemanticWeight = 0.0,
            NlWeight = 0.0,
            GraphWeight = 0.0,
        });
    }

    [Fact]
    public async Task HybridSearch_Explain_WhenQueryWeightsPartial_ShouldUseLiveDefaultsForOmissions()
    {
        StubTenantActive("acme-search");
        StubFusionWeights(new FusionWeights
        {
            SyntacticWeight = 0.7,
            SemanticWeight = 0.2,
            NlWeight = 0.05,
            GraphWeight = 0.05,
        });

        using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<HybridSearchService>();
                services.AddSingleton(CreateHybridSearchServiceWithSyntacticResults(MakeSyntacticResult("mu-partial-weight")));
            });
        });
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=acme-search&query=weights&axis=hybrid&axes=syntactic&explain=true&syntacticWeight=0.6");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        HybridSearchResult? result = await response.Content.ReadFromJsonAsync<HybridSearchResult>(MemoriesJsonContext.Options);
        result.ShouldNotBeNull();
        result.Explanation.ShouldNotBeNull();
        result.Explanation.WeightsUsed.ShouldBe(new FusionWeights
        {
            SyntacticWeight = 0.6,
            SemanticWeight = 0.35,
            GraphWeight = 0.35,
            NlWeight = 0.2,
        });
    }

    [Fact]
    public async Task HybridSearch_WhenTenantFusionWeightsCacheWarm_DoesNotReadActorAgain()
    {
        StubTenantActive("acme-search");
        ITenantConfigurationActor actor = Substitute.For<ITenantConfigurationActor>();
        actor.GetFusionWeightsAsync().Returns(new FusionWeights
        {
            SyntacticWeight = 0.7,
            SemanticWeight = 0.2,
            NlWeight = 0.05,
            GraphWeight = 0.05,
        });
        _factory.ActorProxyFactory
            .CreateActorProxy<ITenantConfigurationActor>(Arg.Any<ActorId>(), Arg.Any<string>())
            .Returns(actor);

        using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<HybridSearchService>();
                services.AddSingleton(CreateHybridSearchServiceWithSyntacticResults(MakeSyntacticResult("mu-warm-cache")));
            });
        });
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage first = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=weights&axis=hybrid&axes=syntactic");
        using HttpResponseMessage second = await client.GetAsync("/api/v1/search?tenantId=acme-search&query=weights&axis=hybrid&axes=syntactic");

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        await actor.Received(1).GetFusionWeightsAsync();
    }

    [Fact]
    public async Task TenantList_WithPaging_ReturnsTenantSummaryArrayAndPagingHeaders()
    {
        TenantRegistryEntry tenantA = new(
            new TenantInfo("tenant-a", "Tenant A", TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);
        TenantRegistryEntry tenantB = new(
            new TenantInfo("tenant-b", "Tenant B", TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);
        _factory.DaprClient
            .GetStateAsync<List<string>?>(
                StoreName,
                "tenant-registry-index",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(["tenant-a", "tenant-b"]);
        _factory.DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                "tenant-registry-tenant-b",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(tenantB);
        _factory.DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                "tenant-registry-tenant-a",
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(tenantA);
        _factory.RedisMultiplexer.GetEndPoints(Arg.Any<bool>()).Returns([]);
        ITenantConfigurationActor actor = Substitute.For<ITenantConfigurationActor>();
        actor.GetEmbeddingConfigAsync(Arg.Any<CancellationToken>()).Returns(EmbeddingProviderDefaults.Google());
        _factory.ActorProxyFactory
            .CreateActorProxy<ITenantConfigurationActor>(Arg.Any<ActorId>(), Arg.Any<string>())
            .Returns(actor);
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/api/v1/tenants?offset=1&limit=1");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        GetSingleHeaderValue(response, "X-Hexalith-Total-Count").ShouldBe("2");
        GetSingleHeaderValue(response, "X-Hexalith-Offset").ShouldBe("1");
        GetSingleHeaderValue(response, "X-Hexalith-Limit").ShouldBe("1");
        GetSingleHeaderValue(response, "X-Hexalith-Has-More").ShouldBe("false");
        TenantSummary[]? summaries = await response.Content.ReadFromJsonAsync<TenantSummary[]>(MemoriesJsonContext.Options);
        summaries.ShouldNotBeNull();
        summaries.Length.ShouldBe(1);
        summaries[0].Id.ShouldBe("tenant-b");
        await _factory.DaprClient.DidNotReceive().GetStateAsync<StoredTenantRegistryEntry?>(
            StoreName,
            "tenant-registry-tenant-a",
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HybridSearch_WhenQueryWeightsAreAllZero_ReturnsInvalidFusionWeights()
    {
        StubTenantActive("acme-search");

        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=acme-search&query=weights&axis=hybrid&axes=syntactic&syntacticWeight=0&semanticWeight=0&nlWeight=0&graphWeight=0");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("INVALID_FUSION_WEIGHTS");
        error.Suggestion.ShouldContain("non-negative fusion weights");
        _factory.ActorProxyFactory.DidNotReceiveWithAnyArgs().CreateActorProxy<ITenantConfigurationActor>(default!, default!);
    }

    [Fact]
    public async Task Traverse_WhenGraphQueryTimesOut_ReturnsGraphTimeout()
    {
        StubTenantActive("acme-search");

        _factory.FalkorDbDatabase.ExecuteAsync(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns<RedisResult>(_ => throw new TimeoutException("graph query timed out"));
        _factory.FalkorDbDatabase.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns<RedisResult>(_ => throw new TimeoutException("graph query timed out"));

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/tenants/acme-search/traverse?startNodeId=mu-1");

        response.StatusCode.ShouldBe(HttpStatusCode.GatewayTimeout);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("GRAPH_TIMEOUT");
        response.Headers.Contains("Retry-After").ShouldBeFalse();
    }

    [Fact]
    public async Task Traverse_WhenGraphBackendIsUnavailable_ReturnsStructuredServiceUnavailable()
    {
        StubTenantActive("acme-search");
        var unavailable = new RedisConnectionException(ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "FalkorDB unavailable");
        _factory.FalkorDbDatabase.ExecuteAsync(Arg.Any<string>(), Arg.Any<object[]>())
            .Returns<RedisResult>(_ => throw unavailable);
        _factory.FalkorDbDatabase.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns<RedisResult>(_ => throw unavailable);

        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            "/api/v1/tenants/acme-search/traverse?startNodeId=mu-1");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        ErrorResponse error = await ReadErrorResponseAsync(response);
        error.Code.ShouldBe("GRAPH_UNAVAILABLE");
        GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
    }

    [Theory]
    [InlineData("acme-search", HttpStatusCode.OK)]
    [InlineData("other-tenant", HttpStatusCode.NotFound)]
    public async Task CaseScopedSyntacticSearch_VerifiesCaseOwnershipWithoutRequiringGraph(
        string storedTenant,
        HttpStatusCode expectedStatus)
    {
        StubTenantActive("acme-search");
        _factory.RedisDatabase.HashGetAllAsync("acme-search:case:case-1", Arg.Any<CommandFlags>())
            .Returns([new HashEntry("id", "case-1"), new HashEntry("tenantId", storedTenant)]);
        _factory.RedisDatabase.ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create([
                RedisResult.Create([RedisResult.Create(0)]),
                RedisResult.Create([RedisResult.Create([RedisResult.Create((RedisValue)"Warning")])]),
            ]));
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(
            "/api/v1/search?tenantId=acme-search&caseId=case-1&query=canary&axis=syntactic",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus);
        await _factory.FalkorDbDatabase.DidNotReceive()
            .ExecuteAsync(Arg.Any<string>(), Arg.Any<object[]>());
        await _factory.FalkorDbDatabase.DidNotReceive()
            .ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
    }

    [Theory]
    [InlineData(false, HttpStatusCode.ServiceUnavailable, "DAPR_UNAVAILABLE")]
    [InlineData(true, HttpStatusCode.Forbidden, "TENANT_FORBIDDEN")]
    public async Task HybridSearch_TenantStateOutageFailsClosedBeforeRetrieval(
        bool otherTenant,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        string tenant = otherTenant ? "tenant-outside-claims" : "acme-search";
        _factory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
            StoreName, $"tenant-registry-{tenant}", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StoredTenantRegistryEntry?>(new Dapr.DaprException("private state-store diagnostic")));
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/search?tenantId={tenant}&axis=hybrid&axes=syntactic,graph&caseId=case-1&query=canary",
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus);
        (await ReadErrorResponseAsync(response)).Code.ShouldBe(expectedCode);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("private state-store");
        await _factory.DaprClient.Received(otherTenant ? 0 : 1).GetStateAsync<StoredTenantRegistryEntry?>(
            StoreName, $"tenant-registry-{tenant}", cancellationToken: Arg.Any<CancellationToken>());
        await _factory.RedisDatabase.DidNotReceive().HashGetAllAsync($"{tenant}:case:case-1", Arg.Any<CommandFlags>());
        await _factory.RedisDatabase.DidNotReceive().ExecuteAsync("FT.PROFILE", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
        if (!otherTenant)
        {
            GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
        }
    }

    [Fact]
    public async Task HybridSearch_StalledTenantStateReadReturnsBoundedUnavailable()
    {
        using TelemetryWebAppFactory isolatedFactory = new();
        TaskCompletionSource<StoredTenantRegistryEntry?> unfinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        isolatedFactory.DaprClient.GetStateAsync<StoredTenantRegistryEntry?>(
            StoreName, "tenant-registry-acme-search", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(unfinished.Task);
        using HttpClient client = isolatedFactory.CreateClient();
        using CancellationTokenSource testTimeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        testTimeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            using HttpResponseMessage response = await client.GetAsync(
                "/api/v1/search?tenantId=acme-search&axis=hybrid&axes=syntactic&query=canary",
                testTimeout.Token);
            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            GetSingleHeaderValue(response, "Retry-After").ShouldBe("5");
            (await ReadErrorResponseAsync(response)).Code.ShouldBe("DAPR_UNAVAILABLE");
            unfinished.Task.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            unfinished.TrySetResult(null);
        }
    }

    private void StubTenantActive(string tenantId)
    {
        TenantRegistryEntry entry = new(
            new TenantInfo(tenantId, tenantId, TenantStatus.Active, DateTimeOffset.UtcNow),
            WorkflowInstanceId: null);

        _factory.DaprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(
                StoreName,
                Arg.Is<string>(key => key!.Contains(tenantId, StringComparison.Ordinal)),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(entry);
    }

    private void StubTraversedNodes(params string[] nodeIds)
    {
        RedisResult[] nodes = nodeIds.Select((nodeId, distance) => RedisResult.Create([
            RedisResult.Create([RedisResult.Create(2), RedisResult.Create((RedisValue)nodeId)]),
            RedisResult.Create([RedisResult.Create(3), RedisResult.Create(distance)]),
        ])).ToArray();
        _factory.FalkorDbDatabase.ExecuteAsync(Arg.Any<string>(), Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create([
                RedisResult.Create([
                    RedisResult.Create([RedisResult.Create(1), RedisResult.Create((RedisValue)"nodeId")]),
                    RedisResult.Create([RedisResult.Create(1), RedisResult.Create((RedisValue)"hopDistance")]),
                ]),
                RedisResult.Create(nodes),
                RedisResult.Create(Array.Empty<RedisResult>()),
            ]));
    }

    private void StubSemanticConfigFailure(Exception exception)
    {
        ITenantConfigurationActor actor = Substitute.For<ITenantConfigurationActor>();
        actor.GetEmbeddingConfigAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<TenantEmbeddingConfig>(exception));
        _factory.ActorProxyFactory
            .CreateActorProxy<ITenantConfigurationActor>(Arg.Any<ActorId>(), Arg.Any<string>())
            .Returns(actor);
    }

    private void StubFusionWeights(FusionWeights weights)
    {
        ITenantConfigurationActor actor = Substitute.For<ITenantConfigurationActor>();
        actor.GetFusionWeightsAsync().Returns(weights);
        _factory.ActorProxyFactory
            .CreateActorProxy<ITenantConfigurationActor>(Arg.Any<ActorId>(), Arg.Any<string>())
            .Returns(actor);
    }

    private void StubCaseNames(params (string CaseId, string CaseName)[] cases)
    {
        IBatch batch = Substitute.For<IBatch>();
        _factory.RedisDatabase.CreateBatch(Arg.Any<object>()).Returns(batch);

        foreach ((string caseId, string caseName) in cases)
        {
            batch.HashGetAsync(
                    Arg.Is<RedisKey>(key => key == $"acme-search:case:{caseId}"),
                    Arg.Is<RedisValue>(field => field == "name"),
                    Arg.Any<CommandFlags>())
                .Returns(Task.FromResult((RedisValue)caseName));
        }
    }

    private static HybridSearchService CreateHybridSearchServiceWithSyntacticResults(params ScoredResult[] results)
    {
        Func<SearchQuery, Task<SearchResult>> syntactic = _ => Task.FromResult(new SearchResult
        {
            Results = results,
            TotalCount = results.Length,
            HasIndexedMemoryUnits = true,
            Query = "calibration",
        });

        Func<SearchQuery, TenantEmbeddingConfig, CancellationToken, Task<SearchResult>> semantic =
            (_, _, _) => Task.FromException<SearchResult>(new InvalidOperationException("Semantic axis should not run."));
        Func<SearchQuery, string, int, CancellationToken, Task<SearchResult>> graph =
            (_, _, _, _) => Task.FromException<SearchResult>(new InvalidOperationException("Graph axis should not run."));

        return new HybridSearchService(syntactic, semantic, graph, NullLogger<HybridSearchService>.Instance);
    }

    private static ScoredResult MakeSyntacticResult(string memoryUnitId) => new()
    {
        MemoryUnitId = memoryUnitId,
        Score = 1.0,
        ContentSnippet = "Weighted content",
        SourceUri = "file:///weighted.txt",
        SourceType = SourceType.File,
        Axis = "syntactic",
    };

    private static async Task<ErrorResponse> ReadErrorResponseAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync();
        ErrorResponse? error = JsonSerializer.Deserialize<ErrorResponse>(body, MemoriesJsonContext.Options);
        error.ShouldNotBeNull();
        return error;
    }

    private static string GetSingleHeaderValue(HttpResponseMessage response, string headerName)
    {
        response.Headers.TryGetValues(headerName, out IEnumerable<string>? values).ShouldBeTrue();
        values.ShouldNotBeNull();
        return values.Single();
    }
}
