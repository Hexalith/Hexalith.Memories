// <copyright file="IngestionEndpoints.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Endpoints;

using System.Globalization;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication;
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
internal static class IngestionEndpoints
{
    /// <summary>Maps this resource area's endpoints.</summary>
    /// <param name="app">The endpoint route builder.</param>
    /// <returns>The endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapIngestionEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        foreach (string route in new[] { MemoriesRoutes.Ingest, MemoriesRoutes.ResumeIngest })
        {
            app.MapPost(route, IngestFileAsync)
                .WithMetadata(new RequestSizeLimitAttribute(2 * 1024 * 1024))
                .AddEndpointFilter<TenantAuthorizationEndpointFilter>()
                .AddEndpointFilter<InboundRateLimitEndpointFilter>();
        }

        async Task<IResult> IngestFileAsync(
            V1IngestionAcceptanceCoordinator acceptanceCoordinator,
            TenantStatusGuard tenantGuard,
            CaseService cases,
            SourceInventoryStore sourceInventory,
            RefreshPublicationStore refreshPublication,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            IngestionInput? input)
        {
            long scheduledDocumentCount = httpContext.Request.RouteValues.ContainsKey("operationId") ? 0 : 1;
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.IngestRequest,
                AccessTelemetryLog.OperationIngest,
                successEventId: 7502,
                errorEventId: 7512,
                input?.TenantId,
                input?.CaseId,
                CreateIngestAuditQueryParams(input?.SourceType, input?.ContentType,
                    input is null ? null : IngestionPayloadClaimCheck.GetDeclaredPayloadLength(input)),
                recordMetricOnDispose: s =>
                {
                    if (s.Outcome == AccessTelemetryLog.OutcomeError)
                    {
                        TelemetryMetricsRecorder.RecordIngestFailure(s.TenantIdTag, s.ErrorCode ?? "UNKNOWN_ERROR");
                    }
                    else
                    {
                        TelemetryMetricsRecorder.RecordIngestSuccess(s.TenantIdTag, scheduledDocumentCount);
                    }
                });
            System.Diagnostics.Activity? activity = scope.Activity;
            activity?.SetTag(MemoriesActivitySource.TagSourceType, input?.SourceType.ToString().ToLowerInvariant());

            try
            {
                if (input is null)
                {
                    ErrorResponse bodyError = ErrorResults.InvalidInput(
                        "Request body is required.",
                        "Provide a JSON ingestion request body.");
                    scope.MarkValidationError(bodyError.Code);
                    return Results.BadRequest(bodyError);
                }

                ErrorResponse? validationError = ValidateIngestionRequest(input);
                if (validationError is not null)
                {
                    scope.MarkValidationError(validationError.Code);
                    return Results.BadRequest(validationError);
                }

                if (ValidateIngestionScope(httpContext, input.TenantId, input.CaseId, scope) is { } forbidden)
                {
                    return forbidden;
                }

                ErrorResponse? tenantStatusError = await tenantGuard.ValidateTenantActiveAsync(input.TenantId, CancellationToken.None);
                if (tenantStatusError is not null)
                {
                    scope.MarkTenantRejected(tenantStatusError.Code);
                    return TenantStatusGuard.ToHttpResult(tenantStatusError);
                }

                if (input.RefreshExistingSource)
                {
                    // Strictly read-only pre-EventStore validation; mutating PrepareAsync runs inside the scheduler after EventStore confirms.
                    await refreshPublication
                        .ValidateBeforeAcceptanceAsync(input, httpContext.RequestAborted)
                        .ConfigureAwait(false);
                }
                else
                {
                    // Reject fenced admission before committing in EventStore or consulting preflight dedup.
                    await sourceInventory.EnsureAdmissionOpenAsync(input.TenantId, input.SourceUri, httpContext.RequestAborted).ConfigureAwait(false);
                }

                string operationScope = IngestionAcceptanceIdentity.ResolveOperationScope(input);
                return await DispatchAsync(acceptanceCoordinator, cases, httpContext, input, operationScope,
                    (instanceId, operationId) =>
                    {
                        if (input.RefreshExistingSource)
                        {
                            httpContext.Response.Headers[SourceRefreshProtocol.AcknowledgementHeader] = SourceRefreshProtocol.Version;
                        }

                        return Results.Accepted(
                            MemoriesRoutes.IngestStatusLocation(instanceId),
                            new IngestionAcceptedResponse(instanceId, instanceId, operationId));
                    },
                    scope.MarkValidationError, onScheduled: null, onDispatched: () => TelemetryMetricsRecorder.RecordIngestSuccess(scope.TenantIdTag), httpContext.RequestAborted)
                    .ConfigureAwait(false);
            }
            catch (InvalidOperationException ex) when (ex.Message == "source-inventory-admission-closed")
            {
                scope.MarkValidationError("SOURCE_ADMISSION_CLOSED");
                return Results.Conflict(new ErrorResponse("SOURCE_ADMISSION_CLOSED", "This source is fenced against new producers.", "Permanent erasure fences cannot be reopened."));
            }
            catch (InvalidOperationException ex) when (ex.Message is "source-refresh-revision-stale" or "source-refresh-identity-mismatch")
            {
                string code = ex.Message == "source-refresh-revision-stale" ? "SOURCE_REVISION_STALE" : "SOURCE_REVISION_IDENTITY_MISMATCH";
                scope.MarkValidationError(code);
                return Results.Conflict(new ErrorResponse(code, "The source revision or retry identity is no longer admissible.", "Retain the current canonical revision and reconcile the producer's logical version."));
            }
            catch (InvalidOperationException ex) when (ex.Message == "source-inventory-reopen-rejected")
            {
                scope.MarkValidationError("SOURCE_REOPEN_CONFLICT");
                return Results.Conflict(new ErrorResponse("SOURCE_REOPEN_CONFLICT", "The observed transient source fence cannot be reopened.",
                    "Reconcile the latest fenced source inventory; a permanent fence cannot be reopened."));
            }
            catch (InvalidOperationException ex) when (ex.Message == "source-refresh-predecessor-mismatch")
            {
                scope.MarkValidationError("SOURCE_REVISION_CONFLICT");
                return Results.Conflict(new ErrorResponse("SOURCE_REVISION_CONFLICT", "The canonical source predecessor changed before admission.",
                    "Read the current canonical source identity and retry the same logical revision with that predecessor."));
            }
            catch (Exception ex) when (IsTransientResumeFailure(httpContext, ex, out string memoryUnitId, out string operationId))
            {
                return V1IngestionAcceptanceCoordinator.CreateSchedulingPendingRecoveryResult(
                    httpContext, memoryUnitId, operationId, scope.MarkValidationError, confirmed: false);
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        }

        app.MapGet(MemoriesRoutes.IngestStatus, async (
            IIngestionWorkflowStateReader workflowStateReader,
            HttpContext httpContext,
            ILogger<TenantAuthorizationEndpointFilter> authorizationLogger,
            string instanceId,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(instanceId))
            {
                return Results.NotFound(new ErrorResponse(
                    "INGESTION_STATUS_NOT_FOUND",
                    "Ingestion workflow status was not found.",
                    "Use the instanceId returned by the ingestion scheduling endpoint."));
            }

            string? claimedTenant = httpContext.Request.Query["tenantId"].FirstOrDefault();
            if (claimedTenant is not null && !TenantAuthorizationEndpointFilter.TryAuthorizeTenant(
                httpContext, claimedTenant, MemoriesRoutes.IngestStatus, authorizationLogger, out IResult? beforeLookup))
            {
                return beforeLookup!;
            }

            WorkflowState? state;
            try
            {
                state = await workflowStateReader.GetWorkflowStateAsync(
                    instanceId,
                    includeInputsAndOutputs: true,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                state = null;
            }

            if (state is null || !state.Exists)
            {
                if (claimedTenant is not null && httpContext.RequestServices.GetService<WorkAdmission>() is { } admission)
                {
                    WorkReservation? pending;
                    try
                    {
                        pending = await admission.FindAsync(claimedTenant, instanceId, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (WorkAdmissionHttp.IsUnavailable(ex))
                    {
                        return WorkAdmissionHttp.Unavailable(httpContext);
                    }

                    if (pending?.WorkflowId == instanceId && pending.Kind is WorkKind.Ingestion or WorkKind.Batch)
                    {
                        ErrorResults.SetRetryAfter(httpContext, 1);
                        return Results.Json(new ErrorResponse(
                            "INGESTION_HANDOFF_UNCONFIRMED",
                            "The admission owner retained this operation, but its workflow status is not yet confirmed.",
                            "Use the matching resume route with the original acceptance IDs and request, or retry the original submission with its idempotency token if one was supplied."),
                            statusCode: StatusCodes.Status503ServiceUnavailable);
                    }
                }

                return Results.NotFound(new ErrorResponse(
                    "INGESTION_STATUS_NOT_FOUND",
                    "Ingestion workflow status was not found or has expired.",
                    "Use the instanceId returned by the ingestion scheduling endpoint."));
            }

            if (!IngestionWorkflowStatusMapper.TryReadStoredTenantId(state, out string? storedTenantId))
            {
                _ = TenantAuthorizationEndpointFilter.TryAuthorizeTenant(
                    httpContext,
                    null,
                    MemoriesRoutes.IngestStatus,
                    authorizationLogger,
                    out IResult? unreadableTenantResult);
                return unreadableTenantResult!;
            }

            if (!TenantAuthorizationEndpointFilter.TryAuthorizeTenant(
                    httpContext,
                    storedTenantId,
                    MemoriesRoutes.IngestStatus,
                    authorizationLogger,
                    out IResult? authorizationResult))
            {
                return authorizationResult!;
            }

            if (!IngestionWorkflowStatusMapper.TryMap(instanceId, state, out IngestionWorkflowStatus? status))
            {
                return Results.Json(
                    new ErrorResponse(
                        "INGESTION_STATUS_UNREADABLE",
                        "Ingestion workflow status could not be projected safely.",
                        "Retry later or resubmit the ingestion request if the status remains unavailable."),
                    statusCode: StatusCodes.Status404NotFound);
            }

            return Results.Ok(status);
        });

        foreach (string route in new[] { MemoriesRoutes.IngestUrl, MemoriesRoutes.ResumeIngestUrl })
        {
            app.MapPost(route, IngestUrlAsync)
                .AddEndpointFilter<TenantAuthorizationEndpointFilter>()
                .AddEndpointFilter<InboundRateLimitEndpointFilter>();
        }

        async Task<IResult> IngestUrlAsync(
            V1IngestionAcceptanceCoordinator acceptanceCoordinator,
            TenantStatusGuard tenantGuard,
            CaseService cases,
            SourceInventoryStore sourceInventory,
            Microsoft.Extensions.Options.IOptions<UrlFetcherOptions> urlFetcherOptions,
            ILoggerFactory loggerFactory,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            UrlIngestionRequest? request,
            CancellationToken cancellationToken)
        {
            long scheduledDocumentCount = httpContext.Request.RouteValues.ContainsKey("operationId") ? 0 : 1;
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.IngestRequest,
                AccessTelemetryLog.OperationIngest,
                successEventId: 7502,
                errorEventId: 7512,
                request?.TenantId,
                request?.CaseId,
                CreateIngestAuditQueryParams(SourceType.Url, contentType: null, bytes: 0),
                recordMetricOnDispose: s =>
                {
                    if (s.Outcome == AccessTelemetryLog.OutcomeError)
                    {
                        TelemetryMetricsRecorder.RecordIngestFailure(s.TenantIdTag, s.ErrorCode ?? "UNKNOWN_ERROR");
                    }
                    else
                    {
                        TelemetryMetricsRecorder.RecordIngestSuccess(s.TenantIdTag, scheduledDocumentCount);
                    }
                });
            System.Diagnostics.Activity? activity = scope.Activity;
            activity?.SetTag(MemoriesActivitySource.TagSourceType, SourceType.Url.ToString().ToLowerInvariant());

            ILogger urlLogger = loggerFactory.CreateLogger("Hexalith.Memories.Server.Ingestion.Url");

            try
            {
                ErrorResponse? validationError = ValidateUrlIngestionRequest(request, urlFetcherOptions, out Uri? url);
                if (request is null || validationError is not null || url is null)
                {
                    scope.MarkValidationError(validationError!.Code);
                    IngestionEndpointLog.LogUrlIngestionRejected(
                        urlLogger,
                        request?.TenantId ?? "(missing)",
                        request?.CaseId ?? "(missing)",
                        validationError.Code);
                    return Results.BadRequest(validationError);
                }

                if (ValidateIngestionScope(httpContext, request.TenantId, request.CaseId, scope) is { } forbidden)
                {
                    return forbidden;
                }

                ErrorResponse? tenantStatusError = await tenantGuard.ValidateTenantActiveAsync(request.TenantId, cancellationToken);
                if (tenantStatusError is not null)
                {
                    scope.MarkTenantRejected(tenantStatusError.Code);
                    IngestionEndpointLog.LogUrlIngestionRejected(
                        urlLogger,
                        request.TenantId,
                        request.CaseId,
                        tenantStatusError.Code);
                    return TenantStatusGuard.ToHttpResult(tenantStatusError);
                }

                // Reject fenced admission before committing in EventStore or consulting preflight dedup.
                await sourceInventory.EnsureAdmissionOpenAsync(request.TenantId, request.Url, cancellationToken).ConfigureAwait(false);

                IngestionInput input = new()
                {
                    TenantId = request.TenantId,
                    CaseId = request.CaseId,
                    SourceUri = request.Url,
                    ContentBytes = null,
                    ContentType = "application/octet-stream",
                    SourceType = SourceType.Url,
                    IngestedBy = request.IngestedBy,
                    Metadata = request.Metadata,
                    CausationId = request.CausationId,
                    CorrelationId = request.CorrelationId,
                    IdempotencyToken = request.IdempotencyToken,
                };

                return await DispatchAsync(
                        acceptanceCoordinator, cases, httpContext, input, IngestionAcceptanceIdentity.OperationIngestUrl,
                        createAcceptedResult: (instanceId, operationId) => Results.Accepted(
                            MemoriesRoutes.IngestStatusLocation(instanceId),
                            new UrlIngestionResponse(instanceId, request.Url, instanceId)
                            {
                                OperationId = operationId,
                            }),
                        onErrorCode: code =>
                        {
                            scope.MarkValidationError(code);
                            IngestionEndpointLog.LogUrlIngestionRejected(urlLogger, request.TenantId, request.CaseId, code);
                        },
                        onScheduled: instanceId => IngestionEndpointLog.LogUrlIngestionScheduled(
                            urlLogger,
                            request.TenantId,
                            request.CaseId,
                            instanceId),
                        onDispatched: () => TelemetryMetricsRecorder.RecordIngestSuccess(scope.TenantIdTag),
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (InvalidOperationException ex) when (ex.Message == "source-inventory-admission-closed")
            {
                scope.MarkValidationError("SOURCE_ADMISSION_CLOSED");
                IngestionEndpointLog.LogUrlIngestionRejected(urlLogger, request?.TenantId ?? "(missing)", request?.CaseId ?? "(missing)", "SOURCE_ADMISSION_CLOSED");
                return Results.Conflict(new ErrorResponse("SOURCE_ADMISSION_CLOSED", "This source is fenced against new producers.", "Permanent erasure fences cannot be reopened."));
            }
            catch (Exception ex) when (IsTransientResumeFailure(httpContext, ex, out string memoryUnitId, out string operationId))
            {
                return V1IngestionAcceptanceCoordinator.CreateSchedulingPendingRecoveryResult(
                    httpContext, memoryUnitId, operationId, scope.MarkValidationError, confirmed: false);
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        }

        app.MapPost(MemoriesRoutes.IngestDirectory, async (
            DirectoryIngestionService directoryService,
            TenantStatusGuard tenantGuard,
            ILoggerFactory loggerFactory,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            DirectoryIngestionRequest? request,
            CancellationToken cancellationToken) =>
        {
            long scheduledDocumentCount = 0;
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.IngestRequest,
                AccessTelemetryLog.OperationIngest,
                successEventId: 7502,
                errorEventId: 7512,
                request?.TenantId,
                request?.CaseId,
                CreateIngestAuditQueryParams(SourceType.File, contentType: null, bytes: 0),
                recordMetricOnDispose: s =>
                {
                    if (s.Outcome == AccessTelemetryLog.OutcomeError)
                    {
                        TelemetryMetricsRecorder.RecordIngestFailure(s.TenantIdTag, s.ErrorCode ?? "UNKNOWN_ERROR");
                    }
                    else
                    {
                        TelemetryMetricsRecorder.RecordIngestSuccess(s.TenantIdTag, scheduledDocumentCount);
                    }
                });
            System.Diagnostics.Activity? activity = scope.Activity;
            activity?.SetTag(MemoriesActivitySource.TagSourceType, SourceType.File.ToString().ToLowerInvariant());

            ILogger dirLogger = loggerFactory.CreateLogger("Hexalith.Memories.Server.Ingestion.Directory");

            try
            {
                ErrorResponse? shapeError = ValidateDirectoryIngestionRequest(request);
                if (request is null || shapeError is not null)
                {
                    scope.MarkValidationError(shapeError!.Code);
                    IngestionEndpointLog.LogDirectoryBatchRejected(
                        dirLogger,
                        request?.TenantId ?? "(missing)",
                        request?.CaseId ?? "(missing)",
                        null,
                        shapeError!.Code,
                        request?.DirectoryPath ?? string.Empty);
                    return Results.BadRequest(shapeError);
                }

                ErrorResponse? tenantStatusError = await tenantGuard.ValidateTenantActiveAsync(request.TenantId, cancellationToken);
                if (tenantStatusError is not null)
                {
                    scope.MarkTenantRejected(tenantStatusError.Code);
                    IngestionEndpointLog.LogDirectoryBatchRejected(
                        dirLogger,
                        request.TenantId,
                        request.CaseId,
                        null,
                        tenantStatusError.Code,
                        request.DirectoryPath);
                    return TenantStatusGuard.ToHttpResult(tenantStatusError);
                }

                DirectoryIngestionResult result = await directoryService.IngestAsync(request, cancellationToken);
                if (result.ErrorCode is not null)
                {
                    scope.MarkValidationError(result.ErrorCode);
                    IngestionEndpointLog.LogDirectoryBatchRejected(
                        dirLogger,
                        request.TenantId,
                        request.CaseId,
                        result.BatchId,
                        result.ErrorCode,
                        request.DirectoryPath);

                    if (result.BatchId is { } retainedBatch)
                    {
                        httpContext.Response.Headers.Location = MemoriesRoutes.IngestBatchStatusLocation(retainedBatch);
                    }

                    return result.ErrorCode switch
                    {
                        WorkAdmissionHttp.BusyCode => WorkAdmissionHttp.Busy(httpContext),
                        "DIRECTORY_INGESTION_DISABLED" => Results.Json(
                            new ErrorResponse(
                                "DIRECTORY_INGESTION_DISABLED",
                                "Directory ingestion is not enabled on this server.",
                                "Configure Ingestion:AllowedDirectoryRoots to enable."),
                            statusCode: StatusCodes.Status403Forbidden),
                        "BATCH_TOO_LARGE" => Results.Json(
                            new ErrorResponse(
                                "BATCH_TOO_LARGE",
                                "Batch exceeds the maximum supported number of files.",
                                $"Ingest smaller sub-directories, or call POST {MemoriesRoutes.Ingest} per file."),
                            statusCode: StatusCodes.Status400BadRequest),
                        "BATCH_TRACKING_UNAVAILABLE" => Results.Json(
                            new ErrorResponse(
                                "BATCH_TRACKING_UNAVAILABLE",
                                "Directory batch tracking is temporarily unavailable.",
                                "Retry when the DAPR state store is healthy; no successful batch response was returned."),
                            statusCode: StatusCodes.Status503ServiceUnavailable),
                        "DAPR_UNAVAILABLE" => Results.Json(
                            ErrorResults.DaprUnavailable(),
                            statusCode: StatusCodes.Status503ServiceUnavailable),
                        "BATCH_SCHEDULING_FAILED" => Results.Json(
                            new ErrorResponse(
                                "BATCH_SCHEDULING_FAILED",
                                "Directory batch scheduling failed before the batch could be safely accepted.",
                                "Inspect server logs and retry the request."),
                            statusCode: StatusCodes.Status500InternalServerError),
                        _ => Results.Json(
                            new ErrorResponse(
                                "INVALID_DIRECTORY_PATH",
                                "Directory path is not allowed.",
                                "Provide an absolute path under a configured Ingestion:AllowedDirectoryRoots entry."),
                            statusCode: StatusCodes.Status400BadRequest),
                    };
                }

                DirectoryIngestionOutcome outcome = result.Outcome!;
                scheduledDocumentCount = outcome.Enqueued;
                IngestionEndpointLog.LogDirectoryBatchScheduled(
                    dirLogger,
                    request.TenantId,
                    request.CaseId,
                    outcome.BatchId,
                    outcome.Discovered,
                    outcome.Enqueued,
                    outcome.Skipped.Count);

                return Results.Accepted(
                    MemoriesRoutes.IngestBatchStatusLocation(outcome.BatchId),
                    outcome);
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        }).AddEndpointFilter<TenantAuthorizationEndpointFilter>()
            .AddEndpointFilter<InboundRateLimitEndpointFilter>();

        app.MapGet(MemoriesRoutes.IngestBatchStatus, async (
            DaprClient daprClient,
            IIngestionWorkflowStateReader workflowStateReader,
            HttpContext httpContext,
            ILogger<TenantAuthorizationEndpointFilter> authorizationLogger,
            string batchId,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(batchId))
            {
                return Results.NotFound();
            }

            DirectoryBatchState? state;
            try
            {
                state = await daprClient.GetStateAsync<DirectoryBatchState>(
                    DirectoryIngestionService.StateStoreName,
                    DirectoryIngestionService.BatchStateKeyPrefix + batchId,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                state = null;
            }

            if (state is null)
            {
                return Results.NotFound(new ErrorResponse(
                    "BATCH_NOT_FOUND",
                    $"Batch '{batchId}' was not found or has expired.",
                    $"Verify the batchId returned by POST {MemoriesRoutes.IngestDirectory}."));
            }

            if (!TenantAuthorizationEndpointFilter.TryAuthorizeTenant(
                httpContext,
                state.TenantId,
                MemoriesRoutes.IngestBatchStatus,
                authorizationLogger,
                out IResult? authorizationResult))
            {
                return authorizationResult!;
            }

            using SemaphoreSlim gate = new(50);
            Task<BatchInstanceStatus>[] statusTasks = state.Files.Select(async file =>
            {
                await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    WorkflowState? wfState = await workflowStateReader
                        .GetWorkflowStateAsync(file.InstanceId, includeInputsAndOutputs: true, cancellationToken)
                        .ConfigureAwait(false);
                    return DirectoryBatchStatusMapper.MapInstance(file, wfState);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    return DirectoryBatchStatusMapper.MapInstance(file, null);
                }
                finally
                {
                    gate.Release();
                }
            }).ToArray();

            BatchInstanceStatus[] instances = await Task.WhenAll(statusTasks);
            BatchStatusCounts counts = DirectoryBatchStatusMapper.BuildCounts(instances);

            BatchStatusResponse response = new(
                state.BatchId,
                state.TenantId,
                state.CaseId,
                Discovered: state.Discovered,
                Enqueued: state.Files.Length,
                Skipped: state.Skipped.Length,
                Counts: counts,
                Instances: instances);

            return Results.Ok(response);
        });

        return app;
    }

    private static ErrorResponse? ValidateUrlIngestionRequest(UrlIngestionRequest? request, IOptions<UrlFetcherOptions> options, out Uri? url)
    {
        url = null;
        if (request is null)
        {
            return new ErrorResponse("INVALID_INPUT", "Request body is required.", "Provide a JSON body with tenantId, caseId, url, and ingestedBy.");
        }

        ErrorResponse? tenantError = ValidateTenantId(request.TenantId);
        if (tenantError is not null)
        {
            return tenantError;
        }

        if (string.IsNullOrWhiteSpace(request.CaseId))
        {
            return new ErrorResponse("INVALID_INPUT", "CaseId is required.", "Provide a non-empty caseId.");
        }

        if (string.IsNullOrWhiteSpace(request.IngestedBy))
        {
            return new ErrorResponse("INVALID_INPUT", "IngestedBy is required.", "Provide the identity of the ingesting principal.");
        }

        if (string.IsNullOrWhiteSpace(request.Url)
            || !Uri.TryCreate(request.Url, UriKind.Absolute, out Uri? parsed)
            || (parsed.Scheme is not "http" and not "https"))
        {
            return new ErrorResponse(
                "INVALID_URL",
                "URL scheme or host is not allowed.",
                "Use an http(s) URL with a publicly routable host.");
        }

        if (!UrlHostValidator.IsAllowedHost(parsed, options.Value))
        {
            return new ErrorResponse(
                "INVALID_URL",
                "URL scheme or host is not allowed.",
                "Use an http(s) URL with a publicly routable host. Set Ingestion:UrlFetcher:AllowPrivateHosts=true in configuration to allow private hosts (development only).");
        }

        try
        {
            IngestionIdentityGuard.Scope(request.TenantId, request.Url);
            IngestionIdentityGuard.Handle(request.CaseId);
        }
        catch (ArgumentException ex)
        {
            return new ErrorResponse(
                "INVALID_INPUT",
                ex.Message,
                "Provide tenantId, caseId, and url values within supported bounds and without control characters.");
        }

        string? tokenError = IngestionAcceptanceIdentity.ValidateIdempotencyToken(request.IdempotencyToken);
        if (tokenError is not null)
        {
            return new ErrorResponse(
                "INVALID_INPUT",
                tokenError,
                "Provide an idempotency token of at most 200 characters without control characters.");
        }

        foreach ((string key, MetadataField field) in request.Metadata)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return new ErrorResponse("INVALID_INPUT", "Metadata keys must not be empty.", "Remove empty metadata keys.");
            }

            if (float.IsNaN(field.Confidence) || float.IsInfinity(field.Confidence) || field.Confidence < 0f || field.Confidence > 1f)
            {
                return new ErrorResponse(
                    "INVALID_INPUT",
                    $"Metadata field '{key}' confidence must be between 0.0 and 1.0.",
                    "Adjust metadata confidence to a value between 0 and 1.");
            }
        }

        url = parsed;
        return null;
    }

    private static ErrorResponse? ValidateDirectoryIngestionRequest(DirectoryIngestionRequest? request)
    {
        if (request is null)
        {
            return new ErrorResponse("INVALID_INPUT", "Request body is required.", "Provide a JSON body with tenantId, caseId, directoryPath, and ingestedBy.");
        }

        ErrorResponse? tenantError = ValidateTenantId(request.TenantId);
        if (tenantError is not null)
        {
            return tenantError;
        }

        if (string.IsNullOrWhiteSpace(request.CaseId))
        {
            return new ErrorResponse("INVALID_INPUT", "CaseId is required.", "Provide a non-empty caseId.");
        }

        if (string.IsNullOrWhiteSpace(request.IngestedBy))
        {
            return new ErrorResponse("INVALID_INPUT", "IngestedBy is required.", "Provide the identity of the ingesting principal.");
        }

        if (string.IsNullOrWhiteSpace(request.DirectoryPath))
        {
            return new ErrorResponse("INVALID_INPUT", "DirectoryPath is required.", "Provide an absolute directory path under a configured root.");
        }

        foreach ((string key, MetadataField field) in request.Metadata)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return new ErrorResponse("INVALID_INPUT", "Metadata keys must not be empty.", "Remove empty metadata keys.");
            }

            if (float.IsNaN(field.Confidence) || float.IsInfinity(field.Confidence) || field.Confidence < 0f || field.Confidence > 1f)
            {
                return new ErrorResponse(
                    "INVALID_INPUT",
                    $"Metadata field '{key}' confidence must be between 0.0 and 1.0.",
                    "Adjust metadata confidence to a value between 0 and 1.");
            }
        }

        return null;
    }

    private static bool IsTransientResumeFailure(
        HttpContext context, Exception exception, out string memoryUnitId, out string operationId)
    {
        memoryUnitId = context.Request.RouteValues["memoryUnitId"] as string ?? string.Empty;
        operationId = context.Request.RouteValues["operationId"] as string ?? string.Empty;
        return ValidLocators(memoryUnitId, operationId)
            && (exception is RedisConnectionException or RedisTimeoutException || WorkAdmissionHttp.IsUnavailable(exception));
    }

    private static bool ValidLocators(string? unitId, string operationId)
        => CaseAndMemoryUnitIdentifierValidator.IsValid(unitId)
            && operationId.Length is > 0 and <= 200
            && operationId.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    private static IResult? ValidateIngestionScope(HttpContext context, string tenantId, string caseId, EndpointTelemetryScope scope)
    {
        if (context.Request.RouteValues["operationId"] is string operationId
            && !ValidLocators(context.Request.RouteValues["memoryUnitId"] as string, operationId))
        {
            scope.MarkValidationError("INVALID_INPUT");
            return Results.BadRequest(ErrorResults.InvalidInput("Invalid ingestion resume locator.", "Use the original acceptance IDs."));
        }

        if (!Equals(context.Items[AuthorizedTenantAccessor.HttpContextItemKey], tenantId)
            || IngestionAcceptanceIdentity.ResolveResumeActorId(context.User) is null)
        {
            scope.MarkTenantRejected("TENANT_FORBIDDEN");
            return ErrorResults.TenantForbiddenResult();
        }

        if (!TenantIdentifierValidator.IsValid(tenantId) || !CaseAndMemoryUnitIdentifierValidator.IsValid(caseId))
        {
            scope.MarkValidationError("INVALID_INPUT");
            return Results.BadRequest(ErrorResults.InvalidInput("Invalid tenant or case identifier.",
                "Use the issued 20-character tenant ID and the canonical uppercase case ULID."));
        }

        return null;
    }

    private static async Task<IResult> DispatchAsync(
        V1IngestionAcceptanceCoordinator coordinator,
        CaseService cases,
        HttpContext context,
        IngestionInput input,
        string operationScope,
        Func<string, string, IResult> createAcceptedResult,
        Action<string> onErrorCode,
        Action<string>? onScheduled,
        Action onDispatched,
        CancellationToken cancellationToken)
    {
        if (context.Request.RouteValues["operationId"] is not string operationId)
        {
            return await coordinator.ExecuteAsync(context, input, operationScope, createAcceptedResult, onErrorCode, onScheduled, cancellationToken)
                .ConfigureAwait(false);
        }

        if (context.Request.RouteValues["memoryUnitId"] is not string memoryUnitId
            || !ValidLocators(memoryUnitId, operationId))
        {
            onErrorCode("INVALID_INPUT");
            return Results.BadRequest(ErrorResults.InvalidInput("Invalid ingestion resume locator.", "Use the original acceptance IDs."));
        }

        Case? target = await cases.ReadCaseRecordAsync(input.TenantId, input.CaseId, requireActiveOwner: true).ConfigureAwait(false);
        if (target is not { Status: CaseStatus.Active } || target.Id != input.CaseId || target.TenantId != input.TenantId)
        {
            return V1IngestionAcceptanceCoordinator.RefuseResume(onErrorCode);
        }

        return await coordinator.ResumeAsync(context, input, operationScope, memoryUnitId, operationId,
            createAcceptedResult, onErrorCode, onScheduled, onDispatched, cancellationToken).ConfigureAwait(false);
    }

    private static ErrorResponse? ValidateIngestionRequest(IngestionInput input)
    {
        if (input.Revision is not null)
        {
            return ErrorResults.InvalidInput("Projection revisions are server-owned.", "Remove the revision property.");
        }

        if (input.FailedRetry is not null)
        {
            return new ErrorResponse(
                "INVALID_INPUT",
                "FailedRetry is scheduler-owned and cannot be supplied by callers.",
                "Remove failedRetry or use the failed-unit re-ingest endpoint.");
        }

        string? tokenError = IngestionAcceptanceIdentity.ValidateIdempotencyToken(input.IdempotencyToken);
        if (tokenError is not null)
        {
            return new ErrorResponse(
                "INVALID_INPUT",
                tokenError,
                "Provide an idempotency token of at most 200 characters without control characters.");
        }

        try
        {
            IngestionInputValidator.Validate(input, requireInlineRefreshContent: true);
            return null;
        }
        catch (ArgumentException ex)
        {
            return new ErrorResponse(
                "INVALID_INPUT",
                ex.Message,
                "Ensure the ingestion request is valid before scheduling ingestion.");
        }
    }
}
