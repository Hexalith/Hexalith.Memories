// <copyright file="CasesEndpoints.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Endpoints;

using System.Globalization;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.Durable;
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
internal static class CasesEndpoints
{
    /// <summary>Maps this resource area's endpoints.</summary>
    /// <param name="app">The endpoint route builder.</param>
    /// <returns>The endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapCasesEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapPost(MemoriesRoutes.Cases, async (
            string tenantId,
            CreateCaseInput input,
            CaseService caseService,
            TenantStatusGuard tenantGuard,
            CancellationToken cancellationToken) =>
        {
            var validatedInput = input with { TenantId = tenantId };
            ErrorResponse? error = CaseValidator.ValidateCreateCase(validatedInput);
            if (error is not null)
            {
                return Results.BadRequest(error);
            }

            ErrorResponse? tenantStatusError = await tenantGuard.ValidateTenantActiveAsync(tenantId, cancellationToken);
            if (tenantStatusError is not null)
            {
                return TenantStatusGuard.ToHttpResult(tenantStatusError);
            }

            Case created = await caseService.CreateCaseAsync(validatedInput, cancellationToken);
            return Results.Created(MemoriesRoutes.CaseLocation(tenantId, created.Id), created);
        }).AddEndpointFilter(WorkflowAuthorityCapture.RequireSubjectAsync);

        app.MapGet(MemoriesRoutes.Cases, async (
            string tenantId,
            int? limit,
            string? name,
            HttpContext httpContext,
            CaseService caseService,
            CancellationToken cancellationToken) =>
        {
            bool isWorkloadRequest = TrustedInternalAdmissionMiddleware.HasWorkloadAdmissionContext(httpContext);
            CancellationTokenSource? freshnessDeadline = null;
            CancellationTokenSource? linkedCts = null;
            CancellationToken listCancellationToken = cancellationToken;
            if (isWorkloadRequest)
            {
                if (!TrustedInternalAdmissionMiddleware.TryGetFreshPrincipal(httpContext, out _, out TimeSpan remaining, out TimeProvider? clock)
                    || !AdmissionAuthorityFreshness.TryCreateDeadline(remaining, clock, out freshnessDeadline))
                {
                    return ErrorResults.TenantForbiddenResult();
                }

                linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, freshnessDeadline!.Token);
                listCancellationToken = linkedCts.Token;
            }

            try
            {
                try
                {
                    TenantIdGuard.Validate(tenantId);
                }
                catch (ArgumentException)
                {
                    return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
                }

                int effectiveLimit = Math.Clamp(limit ?? 100, 1, 500);
                List<Case> cases;
                try
                {
                    cases = await caseService.ListCasesAsync(tenantId, effectiveLimit, listCancellationToken, exactName: name);
                }
                catch (OperationCanceledException) when (isWorkloadRequest && !cancellationToken.IsCancellationRequested)
                {
                    return ErrorResults.TenantForbiddenResult();
                }

                if (isWorkloadRequest && TrustedInternalAdmissionMiddleware.GetPrincipal(httpContext) is null)
                {
                    return ErrorResults.TenantForbiddenResult();
                }

                return Results.Ok(cases);
            }
            finally
            {
                linkedCts?.Dispose();
                freshnessDeadline?.Dispose();
            }
        })
            .WithMetadata(TrustedInternalAdmissionMiddleware.CaseList)
            .RequireAuthorization(TrustedInternalAdmissionMiddleware.PolicyName);

        app.MapGet(MemoriesRoutes.Case, async (
            string tenantId,
            string caseId,
            CaseService caseService,
            CancellationToken cancellationToken) =>
        {
            try
            {
                TenantIdGuard.Validate(tenantId);
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
            }

            Case? caseResult = await caseService.GetCaseAsync(tenantId, caseId, cancellationToken);
            return caseResult is null
                ? Results.NotFound(new ErrorResponse("CASE_NOT_FOUND", $"Case '{caseId}' does not exist in tenant '{tenantId}'.", "Run 'memories case list' to see available cases."))
                : Results.Ok(caseResult);
        });

        app.MapGet(MemoriesRoutes.CaseStatus, async (
            string tenantId,
            string caseId,
            CaseService caseService,
            CancellationToken cancellationToken) =>
        {
            try
            {
                TenantIdGuard.Validate(tenantId);
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
            }

            CaseStatusDetail? status = await caseService.GetCaseStatusAsync(tenantId, caseId, cancellationToken);
            return status is null
                ? Results.NotFound(new ErrorResponse("CASE_NOT_FOUND", $"Case '{caseId}' does not exist in tenant '{tenantId}'.", "Run 'memories case list' to see available cases."))
                : Results.Ok(status);
        });

        // Story 6.3 FR11: list failed memory units for a case (most-recent first, paged).
        app.MapGet(MemoriesRoutes.CaseFailedUnits, async (
            string tenantId,
            string caseId,
            int? limit,
            int? offset,
            CaseService caseService,
            FailedUnitsRegistry registry,
            CancellationToken cancellationToken) =>
        {
            try
            {
                TenantIdGuard.Validate(tenantId);
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
            }

            Case? caseResult = await caseService.GetCaseAsync(tenantId, caseId, cancellationToken);
            if (caseResult is null)
            {
                return Results.NotFound(new ErrorResponse("CASE_NOT_FOUND", $"Case '{caseId}' does not exist in tenant '{tenantId}'.", "Run 'memories case list' to see available cases."));
            }

            FailedUnitsPage page = await registry.ListAsync(tenantId, caseId, limit ?? 50, offset ?? 0, cancellationToken);
            return Results.Ok(page);
        });

        // Story 6.3 FR11: detail endpoint for a single memory unit. When the indexed-MU hash is missing AND a
        // failed-unit hash exists, synthesize a Failed MemoryUnit projection (content="" since it was never
        // extracted/persisted). Tenant-mismatch guard inside CaseService.
        app.MapGet(MemoriesRoutes.CaseMemoryUnit, async (
            string tenantId,
            string caseId,
            string memoryUnitId,
            CaseService caseService,
            FailedUnitsRegistry registry,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.CaseAccess,
                AccessTelemetryLog.OperationCaseAccess,
                successEventId: 7504,
                errorEventId: 7514,
                tenantId,
                caseId,
                new Dictionary<string, object?>(System.StringComparer.Ordinal)
            {
                ["memoryUnitId"] = memoryUnitId,
            });
            scope.Activity?.SetTag(MemoriesActivitySource.TagMemoryUnitId, memoryUnitId);

            try
            {
                try
                {
                    TenantIdGuard.Validate(tenantId);
                }
                catch (ArgumentException)
                {
                    scope.MarkTenantRejected("INVALID_TENANT_ID");
                    return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
                }

                MemoryUnit? indexed = await caseService.GetMemoryUnitAsync(tenantId, memoryUnitId, cancellationToken);
                if (indexed is not null)
                {
                    if (!string.Equals(indexed.CaseId, caseId, StringComparison.Ordinal))
                    {
                        scope.MarkValidationError("MEMORY_UNIT_NOT_FOUND");
                        return Results.NotFound(new ErrorResponse("MEMORY_UNIT_NOT_FOUND", $"Memory unit '{memoryUnitId}' does not exist in case '{caseId}'.", "Verify the case id."));
                    }

                    scope.ResultCount = 1;
                    return Results.Ok(indexed);
                }

                FailedUnitSummary? failed = await registry.GetSummaryAsync(tenantId, memoryUnitId, cancellationToken);
                if (failed is null)
                {
                    scope.MarkValidationError("MEMORY_UNIT_NOT_FOUND");
                    return Results.NotFound(new ErrorResponse("MEMORY_UNIT_NOT_FOUND", $"Memory unit '{memoryUnitId}' was not found.", "Verify the memory unit id."));
                }

                if (!string.Equals(failed.CaseId, caseId, StringComparison.Ordinal))
                {
                    scope.MarkValidationError("CASE_MISMATCH");
                    return Results.BadRequest(new ErrorResponse("CASE_MISMATCH", "Memory unit belongs to a different case.", "Use the case id reported by the failed-units list."));
                }

                MemoryUnit synthesized = new()
                {
                    Id = failed.MemoryUnitId,
                    TenantId = tenantId,
                    CaseId = failed.CaseId,
                    SourceUri = failed.SourceUri,
                    SourceType = failed.SourceType,
                    IngestedBy = string.Empty,
                    IngestedAt = failed.FailedAt,
                    LastUpdated = failed.FailedAt,
                    Content = string.Empty,
                    ContentHash = string.Empty,
                    Status = MemoryUnitStatus.Failed,
                    FailureDetails = new FailureDetails(failed.Stage, failed.ErrorCode, failed.RetryCount, failed.ErrorMessage, failed.LastRetryAt),
                };
                scope.ResultCount = 1;
                return Results.Ok(synthesized);
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        });

        // Story 18.5 — exact source-URI-keyed lookup returning the canonical MemoryUnitId. The literal `by-source-uri`
        // segment is a sibling of the `{memoryUnitId}` template above; ASP.NET Core gives literal segments higher
        // precedence, so this route wins for that path (asserted in MemoryUnitLookupEndpointTests). Reads the permanent
        // dedup record by exact key (no search delegation); structured 404 on miss, 503 on backend failure (AC6).
        app.MapGet(MemoriesRoutes.CaseMemoryUnitBySourceUri, MemoryUnitLookupEndpoint.HandleAsync);

        // Story 6.3 FR12: re-ingest a single failed memory unit. Atomic claim via Lua deletes the failed-unit
        // hash, sorted-set entry, AND the dedup key in one round-trip; if the claim fails (already gone),
        // returns 409. The new workflow re-uses the original memory-unit-id via the DAPR workflow `instanceId`
        // parameter — annotations and graph edges survive.
        app.MapPost(MemoriesRoutes.CaseMemoryUnitReIngest, async (
            string tenantId,
            string caseId,
            string memoryUnitId,
            ReIngestionCoordinator coordinator,
            TenantStatusGuard tenantGuard,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            try
            {
                TenantIdGuard.Validate(tenantId);
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
            }

            ErrorResponse? statusErr = await tenantGuard.ValidateTenantActiveAsync(tenantId, cancellationToken);
            if (statusErr is not null)
            {
                return TenantStatusGuard.ToHttpResult(statusErr);
            }

            ReIngestionAttemptResult attempt;
            try
            {
                attempt = await coordinator.TryScheduleAsync(
                    tenantId,
                    caseId,
                    memoryUnitId,
                    cancellationToken);
            }
            catch (WorkAdmissionRefusedException)
            {
                return WorkAdmissionHttp.Busy(httpContext);
            }
            catch (Exception ex) when (WorkAdmissionHttp.IsUnavailable(ex))
            {
                return WorkAdmissionHttp.Unavailable(httpContext);
            }

            return attempt.Outcome switch
            {
                ReIngestionAttemptOutcome.NotFound => Results.NotFound(new ErrorResponse(
                    "MEMORY_UNIT_NOT_FOUND",
                    $"Failed memory unit '{memoryUnitId}' was not found.",
                    "Verify the memory unit id.")),
                ReIngestionAttemptOutcome.CaseMismatch => Results.BadRequest(new ErrorResponse(
                    "CASE_MISMATCH",
                    "Memory unit belongs to a different case.",
                    "Use the case id reported by the failed-units list.")),
                ReIngestionAttemptOutcome.Conflict => Results.Conflict(new ErrorResponse(
                    "RE_INGESTION_IN_PROGRESS",
                    "Another re-ingestion is already in progress for this unit.",
                    "Wait for the current re-ingestion to complete or check status.")),
                ReIngestionAttemptOutcome.UnsupportedSourcePayload => Results.BadRequest(new ErrorResponse(
                    attempt.ErrorCode ?? "NON_URL_REINGESTION_UNAVAILABLE",
                    attempt.Message ?? "Cannot re-ingest this non-URL failed unit because the original source content is unavailable.",
                    attempt.Suggestion ?? "Re-ingest from the original file or event source if available, or ingest the content again.")),
                ReIngestionAttemptOutcome.Scheduled => Results.Accepted(
                    MemoriesRoutes.IngestStatusLocation(attempt.WorkflowInstanceId!),
                    new { newWorkflowInstanceId = attempt.WorkflowInstanceId, memoryUnitId }),
                _ => throw new InvalidOperationException($"Unsupported re-ingestion outcome '{attempt.Outcome}'."),
            };
        }).AddEndpointFilter(WorkflowAuthorityCapture.RequireSubjectAsync);

        // Story 6.3 FR12: bulk re-ingestion. Per-unit failures are isolated — one missing or conflicted unit
        // does not abort the batch. Body: { "all": true, "limit": 50 } OR { "memoryUnitIds": ["a","b"] }.
        app.MapPost(MemoriesRoutes.CaseFailedUnitsReIngest, async (
            string tenantId,
            string caseId,
            ReIngestRequest request,
            CaseService caseService,
            FailedUnitsRegistry registry,
            ReIngestionCoordinator coordinator,
            TenantStatusGuard tenantGuard,
            CancellationToken cancellationToken) =>
        {
            try
            {
                TenantIdGuard.Validate(tenantId);
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
            }

            ErrorResponse? statusErr = await tenantGuard.ValidateTenantActiveAsync(tenantId, cancellationToken);
            if (statusErr is not null)
            {
                return TenantStatusGuard.ToHttpResult(statusErr);
            }

            Case? caseResult = await caseService.GetCaseAsync(tenantId, caseId, cancellationToken);
            if (caseResult is null)
            {
                return Results.NotFound(new ErrorResponse("CASE_NOT_FOUND", $"Case '{caseId}' does not exist in tenant '{tenantId}'.", "Run 'memories case list' to see available cases."));
            }

            int boundedLimit = Math.Clamp(request.Limit, 1, 500);
            List<string> targets;
            if (request.MemoryUnitIds is { Count: > 0 })
            {
                targets = request.MemoryUnitIds.Take(boundedLimit).ToList();
            }
            else if (request.All)
            {
                FailedUnitsPage page = await registry.ListAsync(tenantId, caseId, boundedLimit, 0, cancellationToken);
                targets = page.Units.Select(u => u.MemoryUnitId).ToList();
            }
            else
            {
                return Results.BadRequest(new ErrorResponse("INVALID_REQUEST", "Either 'memoryUnitIds' or 'all=true' must be supplied.", "Provide a list of memory unit ids or set 'all' to true."));
            }

            BulkReIngestionResponse response = await coordinator.TryScheduleManyAsync(
                tenantId,
                caseId,
                targets,
                cancellationToken);

            return Results.Ok(response);
        }).AddEndpointFilter(WorkflowAuthorityCapture.RequireSubjectAsync);

        app.MapGet(MemoriesRoutes.CaseActivity, async (
            string tenantId,
            string caseId,
            int? limit,
            CaseService caseService,
            CaseActivityService activityService,
            CancellationToken cancellationToken) =>
        {
            try
            {
                TenantIdGuard.Validate(tenantId);
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new ErrorResponse("INVALID_TENANT_ID", "TenantId contains invalid characters.", "Only alphanumeric and hyphens allowed."));
            }

            Case? caseResult = await caseService.GetCaseAsync(tenantId, caseId, cancellationToken);
            if (caseResult is null)
            {
                return Results.NotFound(new ErrorResponse("CASE_NOT_FOUND", $"Case '{caseId}' does not exist in tenant '{tenantId}'.", "Run 'memories case list' to see available cases."));
            }

            int effectiveLimit = Math.Clamp(limit ?? 50, 1, 500);
            List<CaseActivityEvent> events = await activityService.GetRecentActivityAsync(tenantId, caseId, effectiveLimit, cancellationToken);
            return Results.Ok(events);
        });

        app.MapCaseMembershipEndpoints();

        app.MapDelete(MemoriesRoutes.CaseMemoryUnit, async (
            string tenantId,
            string caseId,
            string memoryUnitId,
            CaseService caseService,
            TenantStatusGuard tenantGuard,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.DeleteRequest,
                AccessTelemetryLog.OperationDelete,
                successEventId: 7505,
                errorEventId: 7515,
                tenantId,
                caseId,
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["operation"] = "memory-unit-delete",
                    ["memoryUnitIdPrefix"] = PrefixIdentifier(memoryUnitId, 32),
                });

            try
            {
            ErrorResponse? validationError = CaseValidator.ValidateDeleteMemoryUnit(tenantId, caseId, memoryUnitId);
            if (validationError is not null)
            {
                scope.MarkValidationError(validationError.Code);
                return Results.BadRequest(validationError);
            }

            ErrorResponse? tenantStatusError = await tenantGuard.ValidateTenantActiveAsync(tenantId, cancellationToken);
            if (tenantStatusError is not null)
            {
                scope.MarkTenantRejected(tenantStatusError.Code);
                return TenantStatusGuard.ToHttpResult(tenantStatusError);
            }

            Case? targetCase = await caseService.GetCaseAsync(tenantId, caseId, cancellationToken);
            if (targetCase is null)
            {
                scope.MarkValidationError("CASE_NOT_FOUND");
                return Results.NotFound(new ErrorResponse(
                    "CASE_NOT_FOUND",
                    $"Case '{caseId}' not found in tenant '{tenantId}'.",
                    $"Use GET /{MemoriesRoutes.CasesPath(tenantId)} to list available cases."));
            }

            if (targetCase.Status == CaseStatus.Deleting)
            {
                scope.MarkValidationError("CASE_DELETING");
                return Results.Conflict(new ErrorResponse(
                    "CASE_DELETING",
                    $"Case '{caseId}' is being deleted.",
                    "Wait for deletion to complete or retry later."));
            }

            bool deleted = await caseService.DeleteMemoryUnitAsync(tenantId, caseId, memoryUnitId, cancellationToken);
            if (!deleted)
            {
                scope.MarkValidationError("MEMORY_UNIT_NOT_FOUND");
            }

            return deleted
                ? Results.NoContent()
                : Results.NotFound(new ErrorResponse(
                    "MEMORY_UNIT_NOT_FOUND",
                    $"Memory unit '{memoryUnitId}' not found in case '{caseId}'.",
                    $"Use GET {MemoriesRoutes.Search}?tenantId={Uri.EscapeDataString(tenantId)}&caseId={Uri.EscapeDataString(caseId)} to find available memory units."));
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        }).AddEndpointFilter(WorkflowAuthorityCapture.RequireSubjectAsync);

        app.MapDelete(MemoriesRoutes.Case, async (
            string tenantId,
            string caseId,
            CaseService caseService,
            TenantStatusGuard tenantGuard,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.DeleteRequest,
                AccessTelemetryLog.OperationDelete,
                successEventId: 7505,
                errorEventId: 7515,
                tenantId,
                caseId,
                CreateAuditQueryParams("case-delete"));

            try
            {
            ErrorResponse? tenantError = CaseValidator.ValidateTenantId(tenantId);
            if (tenantError is not null)
            {
                scope.MarkValidationError(tenantError.Code);
                return Results.BadRequest(tenantError);
            }

            ErrorResponse? caseError = CaseValidator.ValidateCaseId(caseId);
            if (caseError is not null)
            {
                scope.MarkValidationError(caseError.Code);
                return Results.BadRequest(caseError);
            }

            ErrorResponse? tenantStatusError = await tenantGuard.ValidateTenantActiveAsync(tenantId, cancellationToken);
            if (tenantStatusError is not null)
            {
                scope.MarkTenantRejected(tenantStatusError.Code);
                return TenantStatusGuard.ToHttpResult(tenantStatusError);
            }

            bool? deletion = await caseService.TryDeleteCaseAsync(tenantId, caseId, cancellationToken);
            if (deletion is not bool deleted)
            {
                scope.MarkValidationError("BACKEND_UNAVAILABLE");
                return ErrorResults.BackendUnavailableResult(
                    "Case deletion could not verify the complete inventory.",
                    "Retry deletion after pending writes finish. If this persists, request ownership reconciliation.");
            }
            if (!deleted)
            {
                scope.MarkValidationError("CASE_NOT_FOUND");
            }

            return deleted
                ? Results.NoContent()
                : Results.NotFound(new ErrorResponse(
                    "CASE_NOT_FOUND",
                    $"Case '{caseId}' not found in tenant '{tenantId}'.",
                    $"Use GET /{MemoriesRoutes.CasesPath(tenantId)} to list available cases."));
            }
            catch (Exception ex) when (ex is RedisException or TimeoutException or InvalidOperationException)
            {
                scope.MarkUnhandledException(ex, "BACKEND_UNAVAILABLE");
                return ErrorResults.BackendUnavailableResult(
                    "Case deletion could not be confirmed.",
                    "Retry deletion after pending writes finish. If this persists, request ownership reconciliation.");
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        }).AddEndpointFilter(WorkflowAuthorityCapture.RequireSubjectAsync);

        app.MapPost(MemoriesRoutes.CaseMemoryUnitAnnotations, async (
            string tenantId,
            string caseId,
            string memoryUnitId,
            CreateAnnotationInput input,
            CaseService caseService,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.Annotation,
                AccessTelemetryLog.OperationAnnotation,
                successEventId: 7509,
                errorEventId: 7519,
                tenantId,
                caseId,
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["operation"] = "annotation-create",
                    ["memoryUnitIdPrefix"] = PrefixIdentifier(memoryUnitId, 32),
                });

            try
            {
            var validatedInput = input with { TenantId = tenantId, CaseId = caseId, TargetMemoryUnitId = memoryUnitId };
            ErrorResponse? validationError = CaseValidator.ValidateCreateAnnotation(tenantId, caseId, memoryUnitId, validatedInput);
            if (validationError is not null)
            {
                scope.MarkValidationError(validationError.Code);
                return Results.BadRequest(validationError);
            }

            Case? targetCase = await caseService.GetCaseAsync(tenantId, caseId, cancellationToken);
            if (targetCase is null)
            {
                scope.MarkValidationError("CASE_NOT_FOUND");
                return Results.NotFound(new ErrorResponse(
                    "CASE_NOT_FOUND",
                    $"Case '{caseId}' not found in tenant '{tenantId}'.",
                    $"Use GET /{MemoriesRoutes.CasesPath(tenantId)} to list available cases."));
            }

            if (targetCase.Status == CaseStatus.Deleting)
            {
                scope.MarkValidationError("CASE_DELETING");
                return Results.Conflict(new ErrorResponse(
                    "CASE_DELETING",
                    $"Case '{caseId}' is being deleted.",
                    "Wait for deletion to complete or retry later."));
            }

            try
            {
                var result = await caseService.CreateAnnotationAsync(validatedInput, cancellationToken);
                if (result is null)
                {
                    scope.MarkValidationError("MEMORY_UNIT_NOT_FOUND");
                    return Results.NotFound(new ErrorResponse(
                        "MEMORY_UNIT_NOT_FOUND",
                        $"Memory unit '{memoryUnitId}' not found in case '{caseId}'.",
                        $"Use GET {MemoriesRoutes.Search}?tenantId={Uri.EscapeDataString(tenantId)}&caseId={Uri.EscapeDataString(caseId)} to find available memory units."));
                }

                return Results.Accepted(
                    MemoriesRoutes.IngestStatusLocation(result.Value.WorkflowInstanceId),
                    new { memoryUnit = result.Value.Annotation, instanceId = result.Value.WorkflowInstanceId });
            }
            catch (InvalidOperationException ex) when (ex.Message == "MEMORY_UNIT_NOT_INDEXED")
            {
                scope.MarkValidationError("MEMORY_UNIT_NOT_INDEXED");
                return Results.BadRequest(new ErrorResponse(
                    "MEMORY_UNIT_NOT_INDEXED",
                    $"Memory unit '{memoryUnitId}' is not yet indexed.",
                    "Wait for ingestion to complete before annotating."));
            }
            catch (InvalidOperationException ex) when (ex.Message == "NESTED_ANNOTATION_NOT_ALLOWED")
            {
                scope.MarkValidationError("NESTED_ANNOTATION_NOT_ALLOWED");
                return Results.BadRequest(new ErrorResponse(
                    "NESTED_ANNOTATION_NOT_ALLOWED",
                    "Cannot annotate an annotation. The target memory unit is itself an annotation.",
                    "Annotate the original memory unit instead."));
            }
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        }).AddEndpointFilter(WorkflowAuthorityCapture.RequireSubjectAsync);

        app.MapGet(MemoriesRoutes.CaseMemoryUnitAnnotations, async (
            string tenantId,
            string caseId,
            string memoryUnitId,
            CaseService caseService,
            CancellationToken cancellationToken) =>
        {
            ErrorResponse? validationError = CaseValidator.ValidateDeleteMemoryUnit(tenantId, caseId, memoryUnitId);
            if (validationError is not null)
            {
                return Results.BadRequest(validationError);
            }

            Case? targetCase = await caseService.GetCaseAsync(tenantId, caseId, cancellationToken);
            if (targetCase is null)
            {
                return Results.NotFound(new ErrorResponse(
                    "CASE_NOT_FOUND",
                    $"Case '{caseId}' not found in tenant '{tenantId}'.",
                    $"Use GET /{MemoriesRoutes.CasesPath(tenantId)} to list available cases."));
            }

            MemoryUnit? targetMemoryUnit = await caseService.GetMemoryUnitAsync(tenantId, memoryUnitId, cancellationToken);
            if (targetMemoryUnit is null || !string.Equals(targetMemoryUnit.CaseId, caseId, StringComparison.Ordinal))
            {
                return Results.NotFound(new ErrorResponse(
                    "MEMORY_UNIT_NOT_FOUND",
                    $"Memory unit '{memoryUnitId}' not found in case '{caseId}'.",
                    $"Use GET {MemoriesRoutes.Search}?tenantId={Uri.EscapeDataString(tenantId)}&caseId={Uri.EscapeDataString(caseId)} to find available memory units."));
            }

            List<MemoryUnit> annotations = await caseService.ListAnnotationsAsync(tenantId, memoryUnitId, cancellationToken);
            return Results.Ok(annotations);
        });

        return app;
    }
}
