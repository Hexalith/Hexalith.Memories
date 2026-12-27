// <copyright file="SearchEndpoints.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Endpoints;

using System.Globalization;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;
using Dapr.Workflow;

using Grpc.Core;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Adapters.Redis;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.RateLimiting;
using Hexalith.Memories.Server.Search;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.Telemetry;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using StackExchange.Redis;

using static Hexalith.Memories.Server.Endpoints.EndpointTelemetryHelpers;
using static Hexalith.Memories.Server.Endpoints.EndpointValidationHelpers;

/// <summary>Maps the Memories Server endpoints for this resource area.</summary>
internal static class SearchEndpoints
{
    // Keep the decoded filter bounded independently of a host's request-line settings.
    private const int MaxMetadataQueryBytes = 8192;

    private static readonly TimeSpan ControlPlaneReadTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Maps this resource area's endpoints.</summary>
    /// <param name="app">The endpoint route builder.</param>
    /// <returns>The endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet(MemoriesRoutes.Search, async (
            SyntacticSearchService syntacticService,
            Hexalith.Memories.Server.Ingestion.RefreshPublicationStore publication,
            SemanticSearchService semanticService,
            NaturalLanguageSemanticSearchService naturalLanguageService,
            GraphScopedSearch graphScopedSearch,
            HybridSearchService hybridSearchService,
            ITenantEmbeddingConfigProvider embeddingConfigProvider,
            CaseService caseService,
            TenantStatusGuard tenantGuard,
            IGraphQueryBuilder graphQueryBuilder,
            [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
            ILogger<global::Program> logger,
            ILogger<AccessTelemetryCategory> auditLogger,
            RollingCounterStore rollingCounterStore,
            HttpContext httpContext,
            [FromQuery] string tenantId,
            [FromQuery] string? query,
            [FromQuery] string? caseId,
            [FromQuery] string? sourceType = null,
            [FromQuery] string? metadataQuery = null,
            [FromQuery] string? subject = null,
            [FromQuery] int maxResults = 10,
            [FromQuery] int offset = 0,
            [FromQuery] string axis = "syntactic",
            [FromQuery] string? axes = null,
            [FromQuery] string? startNodeId = null,
            [FromQuery(Name = "graphStartNodeId")] string? graphStartNodeId = null,
            [FromQuery] int depth = 2,
            [FromQuery] bool explain = false,
            [FromQuery] int? tokenBudget = null,
            [FromQuery] double? syntacticWeight = null,
            [FromQuery] double? semanticWeight = null,
            [FromQuery] double? graphWeight = null,
            [FromQuery] double? nlWeight = null,
            CancellationToken cancellationToken = default) =>
        {
            static string? DetermineSearchAxisMetricTag(string requestedAxis, string? graphScopedStartNodeId)
            {
                bool isGraphScoped = !string.IsNullOrWhiteSpace(graphScopedStartNodeId);

                if (string.Equals(requestedAxis, "semantic", StringComparison.OrdinalIgnoreCase))
                {
                    return isGraphScoped ? "graph-scoped-semantic" : "semantic";
                }

                if (string.Equals(requestedAxis, "graph", StringComparison.OrdinalIgnoreCase))
                {
                    return "graph";
                }

                if (string.Equals(requestedAxis, "nl", StringComparison.OrdinalIgnoreCase))
                {
                    return "nl";
                }

                if (string.Equals(requestedAxis, "hybrid", StringComparison.OrdinalIgnoreCase))
                {
                    return "hybrid";
                }

                if (string.Equals(requestedAxis, "syntactic", StringComparison.OrdinalIgnoreCase))
                {
                    return isGraphScoped ? "graph-scoped-syntactic" : "syntactic";
                }

                return null;
            }

            string? searchAxisTag = DetermineSearchAxisMetricTag(axis, startNodeId);
            ErrorResponse? metadataQueryError = ValidateMetadataQuery(metadataQuery);
            IReadOnlyDictionary<string, string>? attributeFilters = ReadAttributeFilters(httpContext.Request.Query);
            Dictionary<string, object?> searchQueryParams = new(System.StringComparer.Ordinal)
            {
                ["query"] = query,
                ["axis"] = axis,
                ["axes"] = axes,
                ["maxResults"] = maxResults,
                ["offset"] = offset,
                ["sourceType"] = sourceType,
                ["subject"] = subject,
                ["metadataFilterCount"] = metadataQueryError is not null || string.IsNullOrWhiteSpace(metadataQuery)
                    ? 0
                    : metadataQuery.AsSpan().Count(',') + 1,
                ["attributeFilterCount"] = attributeFilters?.Count ?? 0,
                ["explain"] = explain,
                ["tokenBudget"] = tokenBudget,
                ["syntacticWeight"] = syntacticWeight,
                ["semanticWeight"] = semanticWeight,
                ["graphWeight"] = graphWeight,
                ["nlWeight"] = nlWeight,
            };
            using EndpointTelemetryScope searchScope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.SearchRequest,
                AccessTelemetryLog.OperationSearch,
                successEventId: 7501,
                errorEventId: 7511,
                tenantId,
                caseId,
                searchQueryParams,
                recordMetricOnDispose: s =>
                {
                    if (!string.IsNullOrWhiteSpace(searchAxisTag))
                    {
                        TelemetryMetricsRecorder.RecordSearch(s.TenantIdTag, searchAxisTag, s.ElapsedMs);
                        if (s.Outcome == AccessTelemetryLog.OutcomeError)
                        {
                            rollingCounterStore.RecordSearchError(s.TenantIdTag, searchAxisTag);
                        }
                    }
                });
            System.Diagnostics.Activity? searchActivity = searchScope.Activity;
            if (!string.IsNullOrWhiteSpace(searchAxisTag))
            {
                searchActivity?.SetTag(MemoriesActivitySource.TagAxis, searchAxisTag);
            }

            void SetResolvedSearchAxis(string resolvedAxis)
            {
                searchAxisTag = resolvedAxis;
                searchQueryParams["axis"] = resolvedAxis;
                searchActivity?.SetTag(MemoriesActivitySource.TagAxis, resolvedAxis);
            }

            void CompleteSearchSuccess(string resolvedAxis, int resultCount)
            {
                SetResolvedSearchAxis(resolvedAxis);
                searchScope.ResultCount = resultCount;
            }

            IResult SearchError(string errorCode, IResult result)
            {
                searchScope.MarkValidationError(errorCode);
                return result;
            }

            IResult SearchTenantRejected(string errorCode, IResult result)
            {
                searchScope.MarkTenantRejected(errorCode);
                return result;
            }

            IResult SearchControlPlaneUnavailable()
            {
                httpContext.Response.Headers.RetryAfter = "5";
                return SearchError("DAPR_UNAVAILABLE", ErrorResults.DaprUnavailableResult(
                    "Search could not verify the tenant or case state.",
                    "Check service readiness and retry the same search."));
            }

            try
            {
                if (string.IsNullOrWhiteSpace(tenantId))
                {
                    return SearchTenantRejected(
                        "INVALID_INPUT",
                        Results.BadRequest(new ErrorResponse(
                            "INVALID_INPUT",
                            "Parameter 'tenantId' is required.",
                            "Provide tenantId as a query parameter.")));
                }

                searchActivity?.SetTag(MemoriesActivitySource.TagTenantId, tenantId);

                ErrorResponse? tenantValidationError = ValidateTenantId(tenantId);
                if (tenantValidationError is not null)
                {
                    return SearchError(tenantValidationError.Code, Results.BadRequest(tenantValidationError));
                }

                using CancellationTokenSource controlPlaneTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                controlPlaneTimeout.CancelAfter(ControlPlaneReadTimeout);
                CancellationToken controlPlaneToken = controlPlaneTimeout.Token;
                ErrorResponse? tenantStatusError;
                try
                {
                    tenantStatusError = await tenantGuard.ValidateTenantActiveAsync(tenantId, controlPlaneToken)
                        .WaitAsync(controlPlaneToken);
                }
                catch (Exception ex) when (
                    IsTenantStateUnavailable(ex)
                    || ex is OperationCanceledException && controlPlaneTimeout.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return SearchControlPlaneUnavailable();
                }

                if (tenantStatusError is not null)
                {
                    return SearchTenantRejected(tenantStatusError.Code, TenantStatusGuard.ToHttpResult(tenantStatusError));
                }

                if (metadataQueryError is not null)
                {
                    return SearchError(metadataQueryError.Code, Results.BadRequest(metadataQueryError));
                }

                int pageSize = SearchPaginationOptions.NormalizePageSize(maxResults);
                int pageOffset = SearchPaginationOptions.NormalizeOffset(offset);
                int? publicationBudget = tokenBudget;

                if (!string.IsNullOrWhiteSpace(sourceType))
                {
                    if (sourceType.Contains(',')
                        || !Enum.TryParse(sourceType, ignoreCase: true, out SourceType parsedSourceType)
                        || !Enum.IsDefined(parsedSourceType))
                    {
                        return SearchError(
                            "INVALID_SOURCE_TYPE",
                            Results.BadRequest(new ErrorResponse(
                                "INVALID_SOURCE_TYPE",
                                $"Source type '{sourceType}' is not recognized.",
                                "Valid values: file, url, event, command, projection, discussion, annotation.")));
                    }

                    sourceType = parsedSourceType.ToString().ToLowerInvariant();
                }

                // Validate axis BEFORE query — axis determines whether query is required
                if (!string.Equals(axis, "syntactic", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(axis, "semantic", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(axis, "nl", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(axis, "graph", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(axis, "hybrid", StringComparison.OrdinalIgnoreCase))
                {
                    return SearchError(
                        "INVALID_AXIS",
                        Results.BadRequest(new ErrorResponse(
                            "INVALID_AXIS",
                            $"Search axis '{axis}' is not supported. Supported axes: syntactic, semantic, nl, graph, hybrid.",
                            "Use axis=syntactic, axis=semantic, axis=nl, axis=graph, or axis=hybrid.")));
                }

                bool isGraphAxis = string.Equals(axis, "graph", StringComparison.OrdinalIgnoreCase);
                bool isHybridAxis = string.Equals(axis, "hybrid", StringComparison.OrdinalIgnoreCase);
                HashSet<string>? prevalidatedHybridAxes = null;
                FusionWeights? prevalidatedQueryWeights = null;
                if (isGraphAxis)
                {
                    if (string.IsNullOrWhiteSpace(startNodeId))
                    {
                        return SearchError(
                            "MISSING_START_NODE",
                            Results.BadRequest(new ErrorResponse(
                                "MISSING_START_NODE",
                                "Graph-scoped search requires a startNodeId parameter.",
                                "Provide startNodeId=<memoryUnitId> to specify the graph traversal starting point.")));
                    }
                }
                else if (isHybridAxis)
                {
                    if (string.IsNullOrWhiteSpace(query))
                    {
                        return SearchError(
                            "INVALID_INPUT",
                            Results.BadRequest(new ErrorResponse(
                                "INVALID_INPUT",
                                "Parameter 'query' is required for hybrid search.",
                                "Provide query as a query parameter.")));
                    }

                    prevalidatedHybridAxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "syntactic", "semantic", "graph" };
                    if (!string.IsNullOrWhiteSpace(axes))
                    {
                        prevalidatedHybridAxes = new HashSet<string>(
                            axes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                            StringComparer.OrdinalIgnoreCase);

                        if (prevalidatedHybridAxes.Count == 0)
                        {
                            return SearchError(
                                "INVALID_AXIS",
                                Results.BadRequest(new ErrorResponse(
                                    "INVALID_AXIS",
                                    "Parameter 'axes' must specify at least one search axis. Valid axes: syntactic, semantic, graph, nl.",
                                    "Use a comma-separated list of valid axis names, e.g., axes=syntactic,semantic,nl.")));
                        }
                    }

                    string? invalidAxis = HybridSearchService.FindInvalidAxis(prevalidatedHybridAxes);
                    if (invalidAxis is not null)
                    {
                        return SearchError(
                            "INVALID_AXIS",
                            Results.BadRequest(new ErrorResponse(
                                "INVALID_AXIS",
                                $"Unknown axis '{invalidAxis}' in axes parameter. Valid axes: syntactic, semantic, graph, nl.",
                                "Use a comma-separated list of valid axis names, e.g., axes=syntactic,semantic,nl.")));
                    }

                    try
                    {
                        prevalidatedQueryWeights = CreateQueryFusionWeights(syntacticWeight, semanticWeight, graphWeight, nlWeight);
                        prevalidatedQueryWeights?.Validate();
                    }
                    catch (ArgumentException ex)
                    {
                        return SearchError(
                            "INVALID_FUSION_WEIGHTS",
                            Results.BadRequest(new ErrorResponse(
                                "INVALID_FUSION_WEIGHTS",
                                ex.Message,
                                "Provide finite, non-negative fusion weights with at least one weight greater than zero.")));
                    }
                }
                else if (string.IsNullOrWhiteSpace(query))
                {
                    return SearchError(
                        "INVALID_INPUT",
                        Results.BadRequest(new ErrorResponse(
                            "INVALID_INPUT",
                            "Parameter 'query' is required for syntactic, semantic, and nl search.",
                            "Provide query as a query parameter.")));
                }

                WorkAdmissionLease? lease = null;
                if (httpContext.RequestServices.GetService<WorkAdmission>() is { } admission)
                {
                    try
                    {
                        lease = await admission.TryAcquireAsync(tenantId, WorkKind.Interactive, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (IsTenantStateUnavailable(ex))
                    {
                        return SearchControlPlaneUnavailable();
                    }

                    if (lease is null)
                    {
                        return SearchError(WorkAdmissionHttp.BusyCode, WorkAdmissionHttp.Busy(httpContext));
                    }
                }

                // Finish the Dapr release before response completion so subsequent requests can use this tenant queue.
                await using var releaseLease = lease;

                // Validate caseId exists before executing search
                if (!string.IsNullOrWhiteSpace(caseId))
                {
                    Case? targetCase;
                    try
                    {
                        targetCase = await caseService.ReadCaseRecordAsync(tenantId, caseId)
                            .WaitAsync(controlPlaneToken);
                    }
                    catch (Exception ex) when (
                        ex is RedisConnectionException or RedisTimeoutException
                        || ex is RedisServerException redis && RediSearchErrorClassifier.IsTransientRedisError(redis)
                        || ex is OperationCanceledException && controlPlaneTimeout.IsCancellationRequested)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        return SearchControlPlaneUnavailable();
                    }

                    if (targetCase is null)
                    {
                        return SearchError(
                            "CASE_NOT_FOUND",
                            Results.NotFound(new ErrorResponse(
                                "CASE_NOT_FOUND",
                                $"Case '{caseId}' not found in tenant '{tenantId}'.",
                                $"Use GET /{MemoriesRoutes.CasesPath(tenantId)} to list available cases.")));
                    }
                }

                // --- axis=graph: pure traversal (query NOT required) ---
                if (isGraphAxis)
                {
                    string validatedStartNodeId = startNodeId!;
                    int clampedDepth = Math.Clamp(depth, 0, 10);
                    var searchQuery = new SearchQuery
                    {
                        TenantId = tenantId,
                        Query = query ?? string.Empty,
                        CaseId = caseId,
                        SourceTypeFilter = sourceType,
                        MetadataQuery = metadataQuery,
                        CloudEventSubject = subject,
                        AttributeFilters = attributeFilters,
                        MaxResults = pageSize,
                        Offset = pageOffset,
                    };

                    SearchResult result;
                    try
                    {
                        result = await graphScopedSearch.SearchAsync(
                            searchQuery, validatedStartNodeId, clampedDepth,
                            innerSearch: null, cancellationToken);
                    }
                    catch (SearchPaginationLimitExceededException ex)
                    {
                        return SearchError(
                            "PAGINATION_LIMIT_EXCEEDED",
                            Results.BadRequest(SearchEndpointErrorResponseFactory.CreatePaginationLimitExceeded(ex)));
                    }
                    catch (RedisConnectionException ex)
                    {
                        return SearchError(
                            "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphUnavailableResponse(httpContext, logger, tenantId, validatedStartNodeId, ex));
                    }
                    catch (RedisTimeoutException ex)
                    {
                        return SearchError(
                            "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphUnavailableResponse(httpContext, logger, tenantId, validatedStartNodeId, ex));
                    }
                    catch (RedisServerException ex) when (RediSearchErrorClassifier.IsTransientRedisError(ex))
                    {
                        return SearchError(
                            "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphUnavailableResponse(
                                httpContext,
                                logger,
                                tenantId,
                                validatedStartNodeId,
                                ex,
                                failureReasonOverride: RediSearchErrorClassifier.DescribeFailureReason(ex)));
                    }
                    catch (SearchBackendUnavailableException ex)
                    {
                        return SearchError(
                            "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphUnavailableResponse(httpContext, logger, tenantId, validatedStartNodeId, ex));
                    }
                    catch (TimeoutException)
                    {
                        return SearchError("GRAPH_TIMEOUT", SearchEndpointDegradationResponses.BuildGraphTimeoutResponse());
                    }

                    result = await FinalizeSingleAxisResultAsync(
                        result,
                        "graph",
                        explain,
                        tokenBudget,
                        pageSize,
                        pageOffset,
                        publicationBudget,
                        tenantId,
                        caseService,
                        graphQueryBuilder,
                        falkorDb,
                        publication,
                        cancellationToken).ConfigureAwait(false);
                    CompleteSearchSuccess("graph", result.Results.Count);
                    return Results.Ok(result with { Offset = pageOffset, MaxResults = pageSize });
                }

                // --- axis=hybrid: multi-axis fusion ---
                if (isHybridAxis)
                {
                    HashSet<string> enabledAxes = prevalidatedHybridAxes!;
                    FusionWeights? queryWeights = prevalidatedQueryWeights;
                    var hybridQuery = new SearchQuery
                    {
                        TenantId = tenantId,
                        Query = query!,
                        CaseId = caseId,
                        SourceTypeFilter = sourceType,
                        MetadataQuery = metadataQuery,
                        CloudEventSubject = subject,
                        AttributeFilters = attributeFilters,
                        Weights = queryWeights,
                        MaxResults = pageSize,
                        Offset = pageOffset,
                    };

                    FusionWeights weights = queryWeights ?? new FusionWeights();
                    TenantEmbeddingConfig? embeddingConfig = null;
                    List<string> preUnavailableAxes = [];
                    string? effectiveGraphStartNodeId = !string.IsNullOrWhiteSpace(graphStartNodeId)
                        ? graphStartNodeId
                        : startNodeId;
                    Exception? semanticConfigFailure = null;
                    bool needsEmbeddingConfig = enabledAxes.Contains("semantic") || enabledAxes.Contains("nl");
                    Task<FusionWeights>? tenantWeightsTask = queryWeights is null
                        ? embeddingConfigProvider.GetFusionWeightsAsync(tenantId, cancellationToken)
                        : null;
                    Task<TenantEmbeddingConfig>? embeddingConfigTask = needsEmbeddingConfig
                        ? embeddingConfigProvider.GetAsync(tenantId, cancellationToken)
                        : null;

                    if (tenantWeightsTask is not null)
                    {
                        try
                        {
                            FusionWeights? tenantWeights = await tenantWeightsTask.ConfigureAwait(false);
                            if (tenantWeights is null)
                            {
                                throw new ArgumentException("Tenant fusion weights are missing.");
                            }

                            tenantWeights.Validate();
                            weights = tenantWeights;
                        }
                        catch (OperationCanceledException)
                        {
                            if (embeddingConfigTask is not null)
                            {
                                _ = embeddingConfigTask.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                            }

                            throw;
                        }
                        catch (Exception ex) when (IsSemanticConfigUnavailable(ex))
                        {
                            logger.LogWarning(
                                ex,
                                "Tenant fusion weights unavailable for tenant {TenantId}. Falling back to default fusion weights.",
                                tenantId);
                            weights = new FusionWeights();
                        }
                        catch (ArgumentException ex)
                        {
                            logger.LogWarning(
                                ex,
                                "Tenant fusion weights invalid for tenant {TenantId}. Falling back to default fusion weights.",
                                tenantId);
                            weights = new FusionWeights();
                        }
                    }

                    if (embeddingConfigTask is not null)
                    {
                        try
                        {
                            embeddingConfig = await embeddingConfigTask.ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex) when (IsSemanticConfigUnavailable(ex))
                        {
                            semanticConfigFailure = ex;
                            if (enabledAxes.Contains("semantic"))
                            {
                                preUnavailableAxes.Add("semantic");
                            }

                            if (enabledAxes.Contains("nl"))
                            {
                                preUnavailableAxes.Add("nl");
                            }
                        }
                    }

                    bool hasHybridFallbackAxis = enabledAxes.Contains("syntactic")
                        || (enabledAxes.Contains("graph") && !string.IsNullOrWhiteSpace(effectiveGraphStartNodeId));

                    if (semanticConfigFailure is not null && !hasHybridFallbackAxis)
                    {
                        string unavailableAxis = enabledAxes.Contains("semantic") ? "semantic" : "nl";
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, unavailableAxis, tenantId, semanticConfigFailure));
                    }

                    int clampedDepth = Math.Clamp(depth, 0, 10);
                    HybridSearchResult hybridResult;
                    try
                    {
                        hybridResult = await hybridSearchService.SearchAsync(
                            hybridQuery,
                            embeddingConfig,
                            effectiveGraphStartNodeId,
                            clampedDepth,
                            weights,
                            enabledAxes,
                            preUnavailableAxes,
                            cancellationToken);
                    }
                    catch (SearchPaginationLimitExceededException ex)
                    {
                        return SearchError(
                            "PAGINATION_LIMIT_EXCEEDED",
                            Results.BadRequest(SearchEndpointErrorResponseFactory.CreatePaginationLimitExceeded(ex)));
                    }

                    if (hybridResult.AllEnabledAxesUnavailable == true)
                    {
                        return SearchError(
                            "ALL_BACKENDS_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildAllBackendsUnavailableResponse(
                                httpContext,
                                logger,
                                tenantId,
                                hybridResult.UnavailableAxes,
                                enabledAxes.ToArray()));
                    }

                    hybridResult = await FinalizeHybridResultAsync(
                        hybridResult,
                        explain,
                        tokenBudget,
                        pageSize,
                        pageOffset,
                        publicationBudget,
                        enabledAxes,
                        embeddingConfig,
                        effectiveGraphStartNodeId,
                        weights,
                        tenantId,
                        caseService,
                        graphQueryBuilder,
                        falkorDb,
                        publication,
                        cancellationToken).ConfigureAwait(false);
                    CompleteSearchSuccess("hybrid", hybridResult.Results.Count);
                    if (hybridResult.Degraded && hybridResult.UnavailableAxes.Count > 0)
                    {
                        searchScope.MarkPartial("HYBRID_DEGRADED");
                    }

                    return Results.Ok(hybridResult with { Offset = pageOffset, MaxResults = pageSize });
                }

                var mainSearchQuery = new SearchQuery
                {
                    TenantId = tenantId,
                    Query = query!,
                    CaseId = caseId,
                    SourceTypeFilter = sourceType,
                    MetadataQuery = metadataQuery,
                    CloudEventSubject = subject,
                    AttributeFilters = attributeFilters,
                    MaxResults = pageSize,
                    Offset = pageOffset,
                };

                if (string.Equals(axis, "nl", StringComparison.OrdinalIgnoreCase))
                {
                    TenantEmbeddingConfig config;
                    try
                    {
                        config = await embeddingConfigProvider.GetAsync(tenantId, cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex) when (IsSemanticConfigUnavailable(ex))
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "nl", tenantId, ex));
                    }

                    SearchResult searchResult;
                    try
                    {
                        searchResult = await naturalLanguageService.SearchAsync(
                            mainSearchQuery, config, cancellationToken);
                    }
                    catch (SearchPaginationLimitExceededException ex)
                    {
                        return SearchError(
                            "PAGINATION_LIMIT_EXCEEDED",
                            Results.BadRequest(SearchEndpointErrorResponseFactory.CreatePaginationLimitExceeded(ex)));
                    }
                    catch (EmbeddingApiException ex)
                    {
                        return SearchError(
                            "EMBEDDING_UNAVAILABLE",
                            Results.Json(SearchEndpointErrorResponseFactory.CreateEmbeddingUnavailable(ex), statusCode: 503));
                    }
                    catch (EmbeddingRateLimitException ex)
                    {
                        return SearchError(
                            "EMBEDDING_UNAVAILABLE",
                            Results.Json(SearchEndpointErrorResponseFactory.CreateEmbeddingUnavailable(ex), statusCode: 503));
                    }
                    catch (SemanticSearchDimensionMismatchException ex)
                    {
                        return SearchError(
                            "DIMENSION_MISMATCH",
                            Results.Json(SearchEndpointErrorResponseFactory.CreateDimensionMismatch(ex), statusCode: 500));
                    }
                    catch (RedisConnectionException ex)
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "nl", tenantId, ex));
                    }
                    catch (RedisTimeoutException ex)
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "nl", tenantId, ex));
                    }
                    catch (RedisServerException ex) when (RediSearchErrorClassifier.IsTransientRedisError(ex))
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(
                                httpContext,
                                logger,
                                "nl",
                                tenantId,
                                ex,
                                failureReasonOverride: RediSearchErrorClassifier.DescribeFailureReason(ex)));
                    }
                    catch (SearchBackendUnavailableException ex)
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "nl", tenantId, ex));
                    }

                    searchResult = await FinalizeSingleAxisResultAsync(
                        searchResult,
                        "nl",
                        explain,
                        tokenBudget,
                        pageSize,
                        pageOffset,
                        publicationBudget,
                        tenantId,
                        caseService,
                        graphQueryBuilder,
                        falkorDb,
                        publication,
                        cancellationToken).ConfigureAwait(false);
                    CompleteSearchSuccess("nl", searchResult.Results.Count);
                    return Results.Ok(searchResult with { Offset = pageOffset, MaxResults = pageSize });
                }

                if (!string.IsNullOrWhiteSpace(startNodeId))
                {
                    int clampedDepth = Math.Clamp(depth, 0, 10);

                    if (string.Equals(axis, "semantic", StringComparison.OrdinalIgnoreCase))
                    {
                        bool innerSearchStarted = false;

                        TenantEmbeddingConfig config;
                        try
                        {
                            config = await embeddingConfigProvider.GetAsync(tenantId, cancellationToken);
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex) when (IsSemanticConfigUnavailable(ex))
                        {
                            return SearchError(
                                "BACKEND_UNAVAILABLE",
                                SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "semantic", tenantId, ex));
                        }

                        SearchResult result;

                        try
                        {
                            result = await graphScopedSearch.SearchAsync(
                                mainSearchQuery, startNodeId, clampedDepth,
                                innerSearch: null,
                                cancellationToken,
                                scopedInnerSearch: (q, graphScopeKeys) =>
                                {
                                    innerSearchStarted = true;
                                    return semanticService.SearchAsync(q, config, graphScopeKeys, cancellationToken);
                                },
                                graphScopeKeyBuilder: IndexSchemaDefinitions.BuildSemanticKey);
                        }
                        catch (SearchPaginationLimitExceededException ex)
                        {
                            return SearchError(
                                "PAGINATION_LIMIT_EXCEEDED",
                                Results.BadRequest(SearchEndpointErrorResponseFactory.CreatePaginationLimitExceeded(ex)));
                        }
                        catch (EmbeddingApiException ex)
                        {
                            return SearchError(
                                "EMBEDDING_UNAVAILABLE",
                                Results.Json(SearchEndpointErrorResponseFactory.CreateEmbeddingUnavailable(ex), statusCode: 503));
                        }
                        catch (EmbeddingRateLimitException ex)
                        {
                            return SearchError(
                                "EMBEDDING_UNAVAILABLE",
                                Results.Json(SearchEndpointErrorResponseFactory.CreateEmbeddingUnavailable(ex), statusCode: 503));
                        }
                        catch (SemanticSearchDimensionMismatchException ex)
                        {
                            return SearchError(
                                "DIMENSION_MISMATCH",
                                Results.Json(SearchEndpointErrorResponseFactory.CreateDimensionMismatch(ex), statusCode: 500));
                        }
                        catch (RedisConnectionException ex)
                        {
                            return SearchError(
                                innerSearchStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                                SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                    httpContext,
                                    logger,
                                    "semantic",
                                    tenantId,
                                    startNodeId,
                                    innerSearchStarted,
                                    ex));
                        }
                        catch (RedisTimeoutException ex)
                        {
                            return SearchError(
                                innerSearchStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                                SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                    httpContext,
                                    logger,
                                    "semantic",
                                    tenantId,
                                    startNodeId,
                                    innerSearchStarted,
                                    ex));
                        }
                        catch (RedisServerException ex) when (RediSearchErrorClassifier.IsTransientRedisError(ex))
                        {
                            return SearchError(
                                innerSearchStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                                SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                    httpContext,
                                    logger,
                                    "semantic",
                                    tenantId,
                                    startNodeId,
                                    innerSearchStarted,
                                    ex,
                                    failureReasonOverride: RediSearchErrorClassifier.DescribeFailureReason(ex)));
                        }
                        catch (SearchBackendUnavailableException ex)
                        {
                            return SearchError(
                                innerSearchStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                                SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                    httpContext,
                                    logger,
                                    "semantic",
                                    tenantId,
                                    startNodeId,
                                    innerSearchStarted,
                                    ex));
                        }
                        catch (TimeoutException)
                        {
                            return SearchError("GRAPH_TIMEOUT", SearchEndpointDegradationResponses.BuildGraphTimeoutResponse());
                        }

                        result = await FinalizeSingleAxisResultAsync(
                            result,
                            "semantic",
                            explain,
                            tokenBudget,
                            pageSize,
                            pageOffset,
                            publicationBudget,
                            tenantId,
                            caseService,
                            graphQueryBuilder,
                            falkorDb,
                            publication,
                            cancellationToken).ConfigureAwait(false);
                        CompleteSearchSuccess("graph-scoped-semantic", result.Results.Count);
                        return Results.Ok(result with { Offset = pageOffset, MaxResults = pageSize });
                    }

                    bool innerSyntacticStarted = false;
                    SearchResult syntacticResult;
                    try
                    {
                        syntacticResult = await graphScopedSearch.SearchAsync(
                            mainSearchQuery, startNodeId, clampedDepth,
                            innerSearch: null,
                            cancellationToken,
                            scopedInnerSearch: (q, graphScopeKeys) =>
                            {
                                innerSyntacticStarted = true;
                                return syntacticService.SearchAsync(q, graphScopeKeys);
                            },
                            graphScopeKeyBuilder: IndexSchemaDefinitions.BuildSyntacticKey);
                    }
                    catch (SearchPaginationLimitExceededException ex)
                    {
                        return SearchError(
                            "PAGINATION_LIMIT_EXCEEDED",
                            Results.BadRequest(SearchEndpointErrorResponseFactory.CreatePaginationLimitExceeded(ex)));
                    }
                    catch (RedisConnectionException ex)
                    {
                        return SearchError(
                            innerSyntacticStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                httpContext,
                                logger,
                                "syntactic",
                                tenantId,
                                startNodeId,
                                innerSyntacticStarted,
                                ex));
                    }
                    catch (RedisTimeoutException ex)
                    {
                        return SearchError(
                            innerSyntacticStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                httpContext,
                                logger,
                                "syntactic",
                                tenantId,
                                startNodeId,
                                innerSyntacticStarted,
                                ex));
                    }
                    catch (RedisServerException ex) when (RediSearchErrorClassifier.IsTransientRedisError(ex))
                    {
                        return SearchError(
                            innerSyntacticStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                httpContext,
                                logger,
                                "syntactic",
                                tenantId,
                                startNodeId,
                                innerSyntacticStarted,
                                ex,
                                failureReasonOverride: RediSearchErrorClassifier.DescribeFailureReason(ex)));
                    }
                    catch (SearchBackendUnavailableException ex)
                    {
                        return SearchError(
                            innerSyntacticStarted ? "BACKEND_UNAVAILABLE" : "GRAPH_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildGraphScopedAxisFailureResponse(
                                httpContext,
                                logger,
                                "syntactic",
                                tenantId,
                                startNodeId,
                                innerSyntacticStarted,
                                ex));
                    }
                    catch (TimeoutException)
                    {
                        return SearchError("GRAPH_TIMEOUT", SearchEndpointDegradationResponses.BuildGraphTimeoutResponse());
                    }

                    syntacticResult = await FinalizeSingleAxisResultAsync(
                        syntacticResult,
                        "syntactic",
                        explain,
                        tokenBudget,
                        pageSize,
                        pageOffset,
                        publicationBudget,
                        tenantId,
                        caseService,
                        graphQueryBuilder,
                        falkorDb,
                        publication,
                        cancellationToken).ConfigureAwait(false);
                    CompleteSearchSuccess("graph-scoped-syntactic", syntacticResult.Results.Count);
                    return Results.Ok(syntacticResult with { Offset = pageOffset, MaxResults = pageSize });
                }

                if (string.Equals(axis, "semantic", StringComparison.OrdinalIgnoreCase))
                {
                    TenantEmbeddingConfig config;
                    try
                    {
                        config = await embeddingConfigProvider.GetAsync(tenantId, cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex) when (IsSemanticConfigUnavailable(ex))
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "semantic", tenantId, ex));
                    }

                    SearchResult searchResult;
                    try
                    {
                        searchResult = await semanticService.SearchAsync(
                            mainSearchQuery, config, cancellationToken);
                    }
                    catch (SearchPaginationLimitExceededException ex)
                    {
                        return SearchError(
                            "PAGINATION_LIMIT_EXCEEDED",
                            Results.BadRequest(SearchEndpointErrorResponseFactory.CreatePaginationLimitExceeded(ex)));
                    }
                    catch (EmbeddingApiException ex)
                    {
                        return SearchError(
                            "EMBEDDING_UNAVAILABLE",
                            Results.Json(SearchEndpointErrorResponseFactory.CreateEmbeddingUnavailable(ex), statusCode: 503));
                    }
                    catch (EmbeddingRateLimitException ex)
                    {
                        return SearchError(
                            "EMBEDDING_UNAVAILABLE",
                            Results.Json(SearchEndpointErrorResponseFactory.CreateEmbeddingUnavailable(ex), statusCode: 503));
                    }
                    catch (SemanticSearchDimensionMismatchException ex)
                    {
                        return SearchError(
                            "DIMENSION_MISMATCH",
                            Results.Json(SearchEndpointErrorResponseFactory.CreateDimensionMismatch(ex), statusCode: 500));
                    }
                    catch (RedisConnectionException ex)
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "semantic", tenantId, ex));
                    }
                    catch (RedisTimeoutException ex)
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "semantic", tenantId, ex));
                    }
                    catch (RedisServerException ex) when (RediSearchErrorClassifier.IsTransientRedisError(ex))
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(
                                httpContext,
                                logger,
                                "semantic",
                                tenantId,
                                ex,
                                failureReasonOverride: RediSearchErrorClassifier.DescribeFailureReason(ex)));
                    }
                    catch (SearchBackendUnavailableException ex)
                    {
                        return SearchError(
                            "BACKEND_UNAVAILABLE",
                            SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "semantic", tenantId, ex));
                    }

                    searchResult = await FinalizeSingleAxisResultAsync(
                        searchResult,
                        "semantic",
                        explain,
                        tokenBudget,
                        pageSize,
                        pageOffset,
                        publicationBudget,
                        tenantId,
                        caseService,
                        graphQueryBuilder,
                        falkorDb,
                        publication,
                        cancellationToken).ConfigureAwait(false);
                    CompleteSearchSuccess("semantic", searchResult.Results.Count);
                    return Results.Ok(searchResult with { Offset = pageOffset, MaxResults = pageSize });
                }

                SearchResult syntacticDefault;
                try
                {
                    syntacticDefault = await syntacticService.SearchAsync(mainSearchQuery);
                }
                catch (RedisConnectionException ex)
                {
                    return SearchError(
                        "BACKEND_UNAVAILABLE",
                        SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "syntactic", tenantId, ex));
                }
                catch (RedisTimeoutException ex)
                {
                    return SearchError(
                        "BACKEND_UNAVAILABLE",
                        SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "syntactic", tenantId, ex));
                }
                catch (RedisServerException ex) when (RediSearchErrorClassifier.IsTransientRedisError(ex))
                {
                    return SearchError(
                        "BACKEND_UNAVAILABLE",
                        SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(
                            httpContext,
                            logger,
                            "syntactic",
                            tenantId,
                            ex,
                            failureReasonOverride: RediSearchErrorClassifier.DescribeFailureReason(ex)));
                }
                catch (SearchBackendUnavailableException ex)
                {
                    return SearchError(
                        "BACKEND_UNAVAILABLE",
                        SearchEndpointDegradationResponses.BuildBackendUnavailableResponse(httpContext, logger, "syntactic", tenantId, ex));
                }

                syntacticDefault = await FinalizeSingleAxisResultAsync(
                    syntacticDefault,
                    "syntactic",
                    explain,
                    tokenBudget,
                    pageSize,
                    pageOffset,
                    publicationBudget,
                    tenantId,
                    caseService,
                    graphQueryBuilder,
                    falkorDb,
                    publication,
                    cancellationToken).ConfigureAwait(false);
                CompleteSearchSuccess("syntactic", syntacticDefault.Results.Count);
                return Results.Ok(syntacticDefault with { Offset = pageOffset, MaxResults = pageSize });
            }
            catch (InvalidOperationException ex) when (ex.Message is "source-refresh-search-window-incomplete" or "source-publication-graph-snapshot-changed")
            {
                return SearchError("SOURCE_PUBLICATION_CHANGED", Results.Json(new ErrorResponse("SOURCE_PUBLICATION_CHANGED",
                    "Source publication changed during this search.",
                    "Retry the same query; no empty-result or count claim was made."), statusCode: 503));
            }
            catch (Exception ex)
            {
                searchScope.MarkUnhandledException(ex);
                throw;
            }
        });

        return app;
    }

    private static bool IsTenantStateUnavailable(Exception exception)
        => exception is Dapr.DaprException or HttpRequestException or TimeoutException
            or RpcException { StatusCode: StatusCode.Unavailable or StatusCode.Internal or StatusCode.DeadlineExceeded };

    private static bool IsSemanticConfigUnavailable(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        return ex is Dapr.DaprException
            or TimeoutException
            or System.Net.Http.HttpRequestException;
    }

    private static IReadOnlySet<string> DetermineHybridExplanationAxes(
        IReadOnlySet<string> requestedAxes,
        IReadOnlyCollection<string> unavailableAxes,
        bool hasSemanticConfiguration,
        bool hasGraphStartNode)
    {
        ArgumentNullException.ThrowIfNull(requestedAxes);
        ArgumentNullException.ThrowIfNull(unavailableAxes);

        HashSet<string> explanationAxes = new(requestedAxes, StringComparer.OrdinalIgnoreCase);

        if (!hasSemanticConfiguration)
        {
            _ = explanationAxes.Remove("semantic");
            _ = explanationAxes.Remove("nl");
        }

        if (!hasGraphStartNode)
        {
            _ = explanationAxes.Remove("graph");
        }

        foreach (string unavailableAxis in unavailableAxes)
        {
            _ = explanationAxes.Remove(unavailableAxis);
        }

        return explanationAxes;
    }

    private static FusionWeights? CreateQueryFusionWeights(
        double? syntacticWeight,
        double? semanticWeight,
        double? graphWeight,
        double? nlWeight)
    {
        if (syntacticWeight is null && semanticWeight is null && graphWeight is null && nlWeight is null)
        {
            return null;
        }

        FusionWeights defaults = new();
        return defaults with
        {
            SyntacticWeight = syntacticWeight ?? defaults.SyntacticWeight,
            SemanticWeight = semanticWeight ?? defaults.SemanticWeight,
            GraphWeight = graphWeight ?? defaults.GraphWeight,
            NlWeight = nlWeight ?? defaults.NlWeight,
        };
    }

    private static ErrorResponse? ValidateMetadataQuery(string? metadataQuery)
    {
        if (metadataQuery is null)
        {
            return null;
        }

        if (metadataQuery.Length > MaxMetadataQueryBytes || Encoding.UTF8.GetByteCount(metadataQuery) > MaxMetadataQueryBytes)
        {
            return new ErrorResponse(
                "INVALID_INPUT",
                "Parameter 'metadataQuery' exceeds 8,192 UTF-8 bytes.",
                "Provide a shorter metadata filter.");
        }

        if (metadataQuery.Any(character => char.IsControl(character) && !char.IsWhiteSpace(character)))
        {
            return new ErrorResponse(
                "INVALID_INPUT",
                "Parameter 'metadataQuery' contains a non-whitespace control character.",
                "Remove NUL and other non-whitespace control characters from the metadata filter.");
        }

        return null;
    }

    private static IReadOnlyDictionary<string, string>? ReadAttributeFilters(IQueryCollection query)
    {
        const string Prefix = "attribute.";

        Dictionary<string, string> filters = new(StringComparer.Ordinal);
        foreach (var pair in query)
        {
            if (!pair.Key.StartsWith(Prefix, StringComparison.Ordinal)
                || pair.Key.Length == Prefix.Length)
            {
                continue;
            }

            string attributeName = pair.Key[Prefix.Length..].Trim();
            string attributeValue = pair.Value.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(attributeName) && !string.IsNullOrWhiteSpace(attributeValue))
            {
                filters[attributeName] = attributeValue;
            }
        }

        return filters.Count == 0 ? null : filters;
    }

    private static async Task<SearchResult> FinalizeSingleAxisResultAsync(
        SearchResult result,
        string axisName,
        bool explain,
        int? tokenBudget,
        int pageSize,
        int pageOffset,
        int? publicationBudget,
        string tenantId,
        CaseService caseService,
        IGraphQueryBuilder graphQueryBuilder,
        IConnectionMultiplexer falkorDb,
        RefreshPublicationStore publication,
        CancellationToken cancellationToken)
    {
        Task<SearchResult> caseTask = SearchResultEnrichment.EnrichResultWithCaseAttributionAsync(result, caseService, tenantId, cancellationToken);
        Task<SearchResult> annotationTask = SearchResultEnrichment.EnrichResultWithAnnotationCountsAsync(result, graphQueryBuilder, falkorDb, tenantId, cancellationToken);
        Task<SearchResult>? filterTask = tokenBudget is null
            ? publication.FilterResultAsync(tenantId, result, pageSize, pageOffset, publicationBudget, cancellationToken)
            : null;
        if (filterTask is not null)
        {
            await Task.WhenAll(caseTask, annotationTask, filterTask).ConfigureAwait(false);
            _ = await filterTask.ConfigureAwait(false);
        }
        else
        {
            await Task.WhenAll(caseTask, annotationTask).ConfigureAwait(false);
        }

        SearchResult caseEnriched = await caseTask.ConfigureAwait(false);
        SearchResult annotationEnriched = await annotationTask.ConfigureAwait(false);

        IReadOnlyList<ScoredResult> mergedResults = ReferenceEquals(annotationEnriched.Results, result.Results)
            ? caseEnriched.Results
            : MergeSingleAxisResults(caseEnriched.Results, annotationEnriched.Results);
        SearchResult merged = explain
            ? caseEnriched with { Results = mergedResults, Explanation = ExplainMetadataBuilder.BuildForSingleAxis(axisName) }
            : caseEnriched with { Results = mergedResults };
        SearchResult applied = SearchResponseMetadataApplier.ApplySearch(merged, axisName, tokenBudget);
        return filterTask is not null
            ? applied
            : await publication.FilterResultAsync(tenantId, applied, pageSize, pageOffset, publicationBudget, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<HybridSearchResult> FinalizeHybridResultAsync(
        HybridSearchResult hybridResult,
        bool explain,
        int? tokenBudget,
        int pageSize,
        int pageOffset,
        int? publicationBudget,
        IReadOnlySet<string> enabledAxes,
        TenantEmbeddingConfig? embeddingConfig,
        string? effectiveGraphStartNodeId,
        FusionWeights weights,
        string tenantId,
        CaseService caseService,
        IGraphQueryBuilder graphQueryBuilder,
        IConnectionMultiplexer falkorDb,
        RefreshPublicationStore publication,
        CancellationToken cancellationToken)
    {
        Task<HybridSearchResult> caseTask = SearchResultEnrichment.EnrichHybridResultWithCaseAttributionAsync(hybridResult, caseService, tenantId, cancellationToken);
        Task<HybridSearchResult> annotationTask = SearchResultEnrichment.EnrichHybridResultWithAnnotationCountsAsync(hybridResult, graphQueryBuilder, falkorDb, tenantId, cancellationToken);
        Task<HybridSearchResult>? filterTask = tokenBudget is null
            ? publication.FilterResultAsync(tenantId, hybridResult, pageSize, pageOffset, publicationBudget, cancellationToken)
            : null;
        if (filterTask is not null)
        {
            await Task.WhenAll(caseTask, annotationTask, filterTask).ConfigureAwait(false);
            _ = await filterTask.ConfigureAwait(false);
        }
        else
        {
            await Task.WhenAll(caseTask, annotationTask).ConfigureAwait(false);
        }

        HybridSearchResult caseEnriched = await caseTask.ConfigureAwait(false);
        HybridSearchResult annotationEnriched = await annotationTask.ConfigureAwait(false);

        IReadOnlyList<FusedScoredResult> mergedResults = ReferenceEquals(annotationEnriched.Results, hybridResult.Results)
            ? caseEnriched.Results
            : MergeHybridResults(caseEnriched.Results, annotationEnriched.Results);
        HybridSearchResult merged = SearchResponseMetadataApplier.ApplyHybrid(
            caseEnriched with { Results = mergedResults },
            tokenBudget,
            enabledAxes,
            embeddingConfig,
            effectiveGraphStartNodeId);

        if (explain)
        {
            IReadOnlySet<string> explanationAxes = DetermineHybridExplanationAxes(
                enabledAxes,
                merged.UnavailableAxes,
                embeddingConfig is not null,
                !string.IsNullOrWhiteSpace(effectiveGraphStartNodeId));
            merged = merged with { Explanation = ExplainMetadataBuilder.BuildForHybrid(explanationAxes, weights) };
        }

        return filterTask is not null
            ? merged
            : await publication.FilterResultAsync(tenantId, merged, pageSize, pageOffset, publicationBudget, cancellationToken).ConfigureAwait(false);
    }

    private static List<ScoredResult> MergeSingleAxisResults(
        IReadOnlyList<ScoredResult> caseResults,
        IReadOnlyList<ScoredResult> annotationResults)
    {
        List<ScoredResult> merged = new(caseResults.Count);
        for (int i = 0; i < caseResults.Count; i++)
        {
            int count = i < annotationResults.Count ? annotationResults[i].AnnotationsCount : 0;
            merged.Add(count > 0 ? caseResults[i] with { AnnotationsCount = count } : caseResults[i]);
        }

        return merged;
    }

    private static List<FusedScoredResult> MergeHybridResults(
        IReadOnlyList<FusedScoredResult> caseResults,
        IReadOnlyList<FusedScoredResult> annotationResults)
    {
        List<FusedScoredResult> merged = new(caseResults.Count);
        for (int i = 0; i < caseResults.Count; i++)
        {
            int count = i < annotationResults.Count ? annotationResults[i].AnnotationsCount : 0;
            merged.Add(count > 0 ? caseResults[i] with { AnnotationsCount = count } : caseResults[i]);
        }

        return merged;
    }

    // Story 7.5 Rev 1.3 (Task 11.1/11.2): partial Program sentinel enables
    // WebApplicationFactory<Program> to reference the top-level-statement program
}
