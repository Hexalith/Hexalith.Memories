// <copyright file="TenantLifecycleEndpoints.cs" company="ITANEO">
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
using Grpc.Core;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.RateLimiting;
using Hexalith.Memories.Server.Search;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.ServiceDefaults.Health;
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
internal static partial class TenantLifecycleEndpoints
{
    /// <summary>Maps this resource area's endpoints.</summary>
    /// <param name="app">The endpoint route builder.</param>
    /// <returns>The endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapTenantLifecycleEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet(MemoriesRoutes.TenantEmbeddingConfig, async (
            ITenantEmbeddingConfigProvider embeddingConfigProvider,
            string tenantId,
            CancellationToken cancellationToken) =>
        {
            TenantEmbeddingConfig config = await embeddingConfigProvider.GetAsync(tenantId, cancellationToken);
            return Results.Ok(config);
        }).AddEndpointFilter(TenantIdValidationEndpointFilter.For())
            .AddEndpointFilter(TenantStatusEndpointFilter.ActiveOnly());

        app.MapPut(MemoriesRoutes.TenantEmbeddingConfig,
            async (
                IActorProxyFactory actorProxyFactory,
                ITenantEmbeddingConfigProvider embeddingConfigProvider,
                TenantSummaryCache summaryCache,
                HttpContext httpContext,
                string tenantId,
                TenantEmbeddingConfig config,
                CancellationToken cancellationToken,
                bool forceReindex = false) =>
        {
            try
            {
                EmbeddingProviderDefaults.Validate(config);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new ErrorResponse("INVALID_CONFIG", ex.Message, "Fix the configuration values and retry."));
            }

            ITenantConfigurationActor actor = actorProxyFactory
                .CreateActorProxy<ITenantConfigurationActor>(new ActorId(tenantId), nameof(TenantConfigurationActor));

            try
            {
                await actor.SetEmbeddingConfigAsync(config, forceReindex);
                embeddingConfigProvider.Invalidate(tenantId);
                summaryCache.Invalidate(tenantId);
                TenantEmbeddingConfig updatedConfig = await embeddingConfigProvider.GetAsync(tenantId, cancellationToken);
                return Results.Ok(updatedConfig);
            }
            catch (EmbeddingConfigChangeException ex)
            {
                MarkEndpointTelemetryErrorCode(httpContext, "EMBEDDING_CONFIG_CONFLICT");
                return Results.Conflict(CreateEmbeddingConfigConflictResponse(
                    ex.TenantId,
                    ex.CurrentConfig ?? EmbeddingProviderDefaults.Google(),
                    ex.ProposedConfig ?? config,
                    ex.AffectedFields));
            }
            catch (ActorMethodInvocationException) when (!forceReindex)
            {
                TenantEmbeddingConfig currentConfig = await actor.GetEmbeddingConfigAsync();
                string[] affectedFields = EmbeddingProviderDefaults.GetBreakingChangeFields(currentConfig, config);
                if (affectedFields.Length > 0)
                {
                    MarkEndpointTelemetryErrorCode(httpContext, "EMBEDDING_CONFIG_CONFLICT");
                    return Results.Conflict(CreateEmbeddingConfigConflictResponse(
                        tenantId,
                        currentConfig,
                        config,
                        affectedFields));
                }

                throw;
            }
        }).AddEndpointFilter(EndpointTelemetryFilter.For(TenantConfigTelemetryDescriptor("embedding-config-update")))
            .AddEndpointFilter(TenantIdValidationEndpointFilter.For())
            .AddEndpointFilter(TenantStatusEndpointFilter.ActiveOnly());

        app.MapPost(MemoriesRoutes.Tenants, async (
            IDaprWorkflowClient workflowClient,
            TenantRegistryService registry,
            TrustedInternalProvisioningAdmission trustedVerification,
            IOperatorIdentityArtifactLookup operatorLookup,
            IOptions<MemoriesServerAuthenticationOptions> authenticationOptions,
            TimeProvider clock,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.TenantLifecycle,
                AccessTelemetryLog.OperationTenantLifecycle,
                successEventId: 7506,
                errorEventId: 7516,
                tenantId: null,
                caseId: null,
                CreateAuditQueryParams("tenant-create"));

            try
            {
                const OperatorLifecycleOperation operation = OperatorLifecycleOperation.TenantProvisioning;
                OperatorArtifactLookupResult<HumanOperatorResolution> authority =
                    await operatorLookup.AuthorizeHumanLifecycleOperationAsync(httpContext.User, operation, cancellationToken);
                if (!authority.Succeeded)
                {
                    return RejectOperatorAuthority(scope, authority.DiagnosticCode, httpContext, authenticationOptions.Value);
                }

                HumanOperatorResolution resolution = authority.Value!;
                if (!AdmissionAuthorityFreshness.IsFresh(resolution, clock, out DateTimeOffset freshnessWatermark, out _))
                {
                    return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.ArtifactStale, httpContext, authenticationOptions.Value);
                }

                HttpRequest request = httpContext.Request;
                if (!request.HasJsonContentType())
                {
                    scope.MarkValidationError("INVALID_INPUT");
                    return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
                }

                TenantProvisioningInput? input;
                try
                {
                    input = await request.ReadFromJsonAsync<TenantProvisioningInput>(MemoriesJsonContext.Options, cancellationToken);
                }
                catch (JsonException)
                {
                    scope.MarkValidationError("INVALID_INPUT");
                    return Results.BadRequest(ErrorResults.InvalidInput(
                        "The request body is not valid tenant provisioning JSON.", "Provide tenant provisioning details."));
                }

                if (input is null)
                {
                    scope.MarkValidationError("INVALID_INPUT");
                    return Results.BadRequest(ErrorResults.InvalidInput(
                        "Request body is required.", "Provide tenant provisioning details."));
                }

                if (!IsOperatorResolutionStillFresh(resolution, clock, ref freshnessWatermark))
                {
                    return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.ArtifactStale, httpContext, authenticationOptions.Value);
                }

                ErrorResponse? tenantValidationError = ValidateTenantId(input.TenantId);
                if (tenantValidationError is not null || !MemoriesTenantAggregate.IsCanonicalProvisioningTenant(input.TenantId))
                {
                    scope.MarkValidationError("INVALID_TENANT_ID");
                    return Results.BadRequest(tenantValidationError
                        ?? ErrorResults.InvalidTenantId("TenantId must be a canonical EventStore tenant identifier."));
                }

                scope.TenantIdTag = input.TenantId;
                scope.Activity?.SetTag(MemoriesActivitySource.TagTenantId, input.TenantId);

                if (string.IsNullOrWhiteSpace(input.DisplayName))
                {
                    scope.MarkValidationError("INVALID_INPUT");
                    return Results.BadRequest(new ErrorResponse(
                        "INVALID_INPUT",
                        "DisplayName is required.",
                        "Provide a non-empty display name for the tenant."));
                }

                if (input.VectorDimensions < 1 || input.VectorDimensions > 4096)
                {
                    scope.MarkValidationError("INVALID_DIMENSIONS");
                    return Results.BadRequest(new ErrorResponse(
                        "INVALID_DIMENSIONS",
                        $"Vector dimensions {input.VectorDimensions} must be between 1 and 4096.",
                        "Provide a tenant provisioning vector dimension between 1 and 4096."));
                }

                if (input.GrantAppIds is { } selected && selected.Any(appId =>
                    !TenantProvisioningGrant.IsEnumeratedAppId(appId)
                    || resolution.WorkloadsByAppId?.ContainsKey(appId) != true))
                {
                    scope.MarkValidationError("INVALID_INPUT");
                    return Results.BadRequest(ErrorResults.InvalidInput(
                        "The tenant provisioning grant is invalid.", "Select only enumerated, allowlisted app IDs."));
                }

                IReadOnlyList<string>? grantAppIds = input.GrantAppIds is { } requested
                    ? requested.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()
                    : null;
                string instanceId = $"provision-{input.TenantId}-{Guid.NewGuid():N}";
                try
                {
                    TenantRegistryEntry? existing = await registry.GetTenantEntryForProvisioningAsync(input.TenantId, cancellationToken);
                    if (!IsOperatorResolutionStillFresh(resolution, clock, ref freshnessWatermark))
                    {
                        return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.ArtifactStale, httpContext, authenticationOptions.Value);
                    }
                    bool retry = existing is not null && MemoriesTenantAggregate.IsFailedProvisioning(existing.Tenant.Status);
                    bool ownsRegistration = existing is not null
                        && existing.Tenant.Id == input.TenantId
                        && existing.InitiatingPrincipal == resolution.CanonicalPrincipal
                        && existing.InitiatingIdentityFingerprint == ProvisioningInitiationEvidence.FingerprintIdentity(resolution.Identity);
                    if (retry && (!ownsRegistration
                        || existing!.AllowProvisioningRetry != true
                        || string.IsNullOrWhiteSpace(existing.ProvisioningAttemptId)
                        || existing.OperatorArtifactRevision is not >= 1))
                    {
                        return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.UnknownIdentity, httpContext, authenticationOptions.Value);
                    }

                    // Omitted requests confer zero privileges. A retry of legacy evidence keeps its
                    // original absence, while a new registration records an empty set.
                    if (grantAppIds is null && (!retry || existing!.GrantAppIds is not null))
                    {
                        grantAppIds = [];
                    }

                    if (ownsRegistration && (retry || existing!.GrantAppIds is not null)
                        && !TenantProvisioningGrant.Matches(existing!.GrantAppIds, grantAppIds))
                    {
                        scope.MarkValidationError("INVALID_INPUT");
                        return Results.BadRequest(ErrorResults.InvalidInput(
                            "The tenant provisioning grant conflicts with the original registration.",
                            "Retry with the original grant selection."));
                    }

                    TenantProvisioningWorkflowInput workflowInput = new(
                        input.TenantId,
                        input.DisplayName,
                        input.VectorDimensions,
                        new ProvisioningInitiationEvidence(
                            resolution.CanonicalPrincipal, resolution.ArtifactRevision, operation, input.TenantId)
                        {
                            Identity = resolution.Identity,
                        })
                    {
                        WorkflowInstanceId = instanceId,
                        GrantAppIds = grantAppIds,
                        ExpectedPreviousProvisioningAttemptId = retry ? existing!.ProvisioningAttemptId : null,
                        RegistrationArtifactRevision = retry ? existing!.OperatorArtifactRevision : null,
                    };
                    if (trustedVerification.IsEnrolled && grantAppIds is not null)
                    {
                        string? proof = await trustedVerification.SealStartAsync(
                            input.TenantId, instanceId, resolution.CanonicalPrincipal, cancellationToken);
                        if (proof is null)
                        {
                            scope.MarkValidationError("DAPR_UNAVAILABLE");
                            return ErrorResults.DaprUnavailableResult();
                        }

                        workflowInput = workflowInput with { GrantVerificationProof = proof };
                    }

                    if (!IsOperatorResolutionStillFresh(resolution, clock, ref freshnessWatermark))
                    {
                        return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.ArtifactStale, httpContext, authenticationOptions.Value);
                    }

                    await workflowClient.ScheduleNewWorkflowAsync(
                        nameof(TenantProvisioningWorkflow), instanceId, workflowInput, startTime: null, cancellationToken);
                }
                catch (Dapr.DaprException)
                {
                    scope.MarkValidationError("DAPR_UNAVAILABLE");
                    return ErrorResults.DaprUnavailableResult();
                }

                return Results.Accepted(MemoriesRoutes.TenantProvisionStatusLocation(input.TenantId, instanceId),
                    new { workflowInstanceId = instanceId });
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        });

        app.MapPatch(MemoriesRoutes.TenantGrant, AmendGrantAsync)
            .WithName(TenantAuthorizationMiddleware.GrantAmendmentEndpointName)
            .AddEndpointFilter(EndpointTelemetryFilter.For(new EndpointTelemetryDescriptor(
                AccessTelemetryLog.OperationTenantLifecycle, MemoriesActivitySource.TenantLifecycle, 7506, 7516)
            {
                // A tenant-free caller cannot attribute rejected probes to a tenant.
                TenantIdResolver = static _ => null,
                ConfigureActivity = static (_, invocation, scope) => invocation.HttpContext.Features.Set(scope),
                QueryParamsFactory = static _ => CreateAuditQueryParams("tenant-grant-amendment"),
            }));

        app.MapGet(MemoriesRoutes.TenantProvisionStatus, (
            IDaprWorkflowClient workflowClient,
            TenantStatusGuard tenantGuard,
            IOperatorIdentityArtifactLookup operatorLookup,
            IOptions<MemoriesServerAuthenticationOptions> authenticationOptions,
            TimeProvider clock,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            string tenantId,
            string instanceId,
            CancellationToken cancellationToken) =>
                GetTenantWorkflowStatusAsync(
                    workflowClient, tenantGuard, auditLogger, httpContext, tenantId, instanceId,
                    isDeletion: false, cancellationToken, operatorLookup, authenticationOptions.Value, clock))
            .WithName(TenantAuthorizationMiddleware.ProvisioningStatusEndpointName);

        // Story 5.5 AC1 / FR41: enriched tenant listing — per-tenant counts + index health + activity.
        // Contract change (pre-Gate-2): now returns TenantSummary[] instead of TenantInfo[].
        app.MapGet(MemoriesRoutes.Tenants, async (
            TenantRegistryService registry,
            TenantMetricsService metrics,
            ITenantEmbeddingConfigProvider embeddingConfigProvider,
            TenantSummaryCache summaryCache,
            IOptions<TenantReadCacheOptions> tenantReadCacheOptions,
            ILogger<global::Program> logger,
            HttpContext httpContext,
            [FromQuery] int offset = 0,
            [FromQuery] int? limit = null,
            CancellationToken cancellationToken = default) =>
        {
            TenantListPage page = await registry.ListTenantsPageAsync(offset, limit, cancellationToken);
            httpContext.Response.Headers["X-Hexalith-Total-Count"] = page.TotalCount.ToString(CultureInfo.InvariantCulture);
            httpContext.Response.Headers["X-Hexalith-Offset"] = page.Offset.ToString(CultureInfo.InvariantCulture);
            httpContext.Response.Headers["X-Hexalith-Limit"] = page.Limit.ToString(CultureInfo.InvariantCulture);
            httpContext.Response.Headers["X-Hexalith-Has-More"] = page.HasMore ? "true" : "false";
            TenantSummary[] summaries = await TenantEndpointHandlers.BuildTenantSummariesAsync(
                page.Tenants,
                metrics,
                embeddingConfigProvider,
                summaryCache,
                tenantReadCacheOptions.Value.GetMaxTenantListConcurrency(),
                logger,
                cancellationToken);
            return Results.Ok(summaries);
        });

        app.MapGet(MemoriesRoutes.Tenant, async (TenantRegistryService registry, string tenantId) =>
        {
            ErrorResponse? tenantValidationError = ValidateTenantId(tenantId);
            if (tenantValidationError is not null)
            {
                return Results.BadRequest(tenantValidationError);
            }

            TenantInfo? tenant = await registry.GetTenantAsync(tenantId, CancellationToken.None);
            return tenant is null
                ? Results.NotFound(new ErrorResponse(
                    "TENANT_NOT_FOUND",
                    $"Tenant '{tenantId}' not found.",
                    $"Use GET {MemoriesRoutes.Tenants} to list available tenants."))
                : Results.Ok(tenant);
        });

        // Story 5.5 AC2 / FR45: composed configuration view (embedding + metrics + health).
        app.MapGet(MemoriesRoutes.TenantConfiguration, TenantEndpointHandlers.GetTenantConfigurationAsync);

        // Story 5.5 AC3 / FR42: PATCH display name (rate-limit updates go through PUT /embedding-config).
        app.MapPatch(MemoriesRoutes.Tenant, async (
            TenantRegistryService registry,
            TenantStatusGuard tenantGuard,
            TenantMetricsService metrics,
            ITenantEmbeddingConfigProvider embeddingConfigProvider,
            TenantSummaryCache summaryCache,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            string tenantId,
            TenantUpdateInput? body,
            CancellationToken cancellationToken) =>
        {
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.TenantConfig,
                AccessTelemetryLog.OperationTenantConfig,
                successEventId: 7507,
                errorEventId: 7517,
                tenantId,
                caseId: null,
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["operation"] = "display-name-update",
                    ["fieldCount"] = 1,
                    ["changedFields"] = new[] { "displayName" },
                });

            try
            {
                IResult result = await TenantEndpointHandlers.PatchDisplayNameAsync(
                    registry,
                    tenantGuard,
                    metrics,
                    embeddingConfigProvider,
                    summaryCache,
                    httpContext,
                    tenantId,
                    body,
                    cancellationToken);
                MarkAuditFromHttpResult(scope, result);
                return result;
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        });

        // Story 5.2: Tenant deletion endpoints
        app.MapDelete(MemoriesRoutes.Tenant, async (
            IDaprWorkflowClient workflowClient,
            TenantRegistryService registry,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            string tenantId) =>
        {
            using EndpointTelemetryScope scope = CreateEndpointAuditScope(
                auditLogger,
                httpContext,
                MemoriesActivitySource.DeleteRequest,
                AccessTelemetryLog.OperationDelete,
                successEventId: 7505,
                errorEventId: 7515,
                tenantId,
                caseId: null,
                CreateAuditQueryParams("tenant-delete"));

            try
            {
            ErrorResponse? tenantValidationError = ValidateTenantId(tenantId);
            if (tenantValidationError is not null)
            {
                scope.MarkValidationError(tenantValidationError.Code);
                return Results.BadRequest(tenantValidationError);
            }

            var authority = httpContext.Features.GetRequiredFeature<TenantLifecycleAuthority>();
            TenantRegistryEntry? tenantEntry = await registry.GetTenantEntryAsync(tenantId, CancellationToken.None);
            if (!authority.IsFresh())
            {
                return ErrorResults.LifecycleAuthorityUnavailable();
            }

            if (tenantEntry is null)
            {
                scope.MarkTenantRejected("TENANT_NOT_FOUND");
                return Results.NotFound(new ErrorResponse(
                    "TENANT_NOT_FOUND",
                    $"Tenant '{tenantId}' not found.",
                    $"Use GET {MemoriesRoutes.Tenants} to list available tenants."));
            }

            if (!authority.CanClaim(tenantEntry))
            {
                scope.MarkTenantRejected("OPERATOR_FORBIDDEN");
                return ErrorResults.LifecycleForbidden();
            }

            if (tenantEntry.Tenant.Status == TenantStatus.Provisioning)
            {
                scope.MarkValidationError("TENANT_PROVISIONING");
                return Results.Conflict(new ErrorResponse(
                    "TENANT_PROVISIONING",
                    $"Tenant '{tenantId}' is still provisioning.",
                    "Wait for provisioning to complete."));
            }

            if (tenantEntry.Tenant.Status == TenantStatus.Deleting &&
                !string.IsNullOrWhiteSpace(tenantEntry.WorkflowInstanceId))
            {
                try
                {
                    WorkflowState? existingState = await workflowClient.GetWorkflowStateAsync(tenantEntry.WorkflowInstanceId);
                    if (!authority.IsFresh())
                    {
                        return ErrorResults.LifecycleAuthorityUnavailable();
                    }

                    if (existingState?.Exists == true && !existingState.IsWorkflowCompleted)
                    {
                        return Results.Accepted(
                            MemoriesRoutes.TenantDeletionStatusLocation(tenantId, tenantEntry.WorkflowInstanceId),
                            new
                            {
                                workflowInstanceId = tenantEntry.WorkflowInstanceId,
                                message = "Deletion already in progress.",
                            });
                    }
                }
                catch (Exception ex) when (ex is Dapr.DaprException || IsDaprRpcStatus(ex, StatusCode.Unavailable))
                {
                    scope.MarkValidationError("DAPR_UNAVAILABLE");
                    return ErrorResults.DaprUnavailableResult(
                        suggestion: $"Check service readiness via {HealthEndpointPaths.Ready} and retry.");
                }
            }

            string candidateInstanceId = $"delete-{tenantId}-{Guid.NewGuid():N}";
            TenantRegistryEntry? deletionClaim;
            TenantStatus? projectedFromStatus;
            try
            {
                (deletionClaim, projectedFromStatus) = await registry.ClaimTenantDeletionAsync(
                    tenantId,
                    candidateInstanceId,
                    allowRetryFromDeleting: tenantEntry.Tenant.Status == TenantStatus.Deleting,
                    tenantEntry.WorkflowInstanceId,
                    CancellationToken.None,
                    authority);
            }
            catch (Exception ex) when (ex is TenantProvisioningProjectionException or Dapr.DaprException
                || IsDaprRpcStatus(ex, StatusCode.Unavailable))
            {
                scope.MarkValidationError("DAPR_UNAVAILABLE");
                return ErrorResults.DaprUnavailableResult();
            }

            if (!authority.IsFresh())
            {
                return ErrorResults.LifecycleAuthorityUnavailable();
            }

            if (deletionClaim is null)
            {
                scope.MarkTenantRejected("TENANT_NOT_FOUND");
                return Results.NotFound(new ErrorResponse(
                    "TENANT_NOT_FOUND",
                    $"Tenant '{tenantId}' not found.",
                    $"Use GET {MemoriesRoutes.Tenants} to list available tenants."));
            }

            if (!authority.CanClaim(deletionClaim))
            {
                scope.MarkTenantRejected("OPERATOR_FORBIDDEN");
                return ErrorResults.LifecycleForbidden();
            }

            if (deletionClaim.Tenant.Status == TenantStatus.Provisioning)
            {
                scope.MarkValidationError("TENANT_PROVISIONING");
                return Results.Conflict(new ErrorResponse(
                    "TENANT_PROVISIONING",
                    $"Tenant '{tenantId}' is still provisioning.",
                    "Wait for provisioning to complete."));
            }

            if (deletionClaim.Tenant.Status != TenantStatus.Deleting || string.IsNullOrWhiteSpace(deletionClaim.WorkflowInstanceId))
            {
                scope.MarkValidationError("DAPR_UNAVAILABLE");
                return ErrorResults.DaprUnavailableResult();
            }

            string instanceId = deletionClaim.WorkflowInstanceId;
            if (projectedFromStatus is not { } previousStatus)
            {
                return Results.Accepted(
                    MemoriesRoutes.TenantDeletionStatusLocation(tenantId, instanceId),
                    new
                    {
                        workflowInstanceId = instanceId,
                        message = "Deletion already in progress.",
                    });
            }

            try
            {
                await workflowClient.ScheduleNewWorkflowAsync(
                    nameof(TenantDeletionWorkflow), instanceId, new TenantDeletionInput(tenantId)
                    {
                        InitiationEvidence = deletionClaim.DeletionEvidence,
                        WorkflowInstanceId = instanceId,
                    });
            }
            catch (Exception ex) when (ex is Dapr.DaprException || IsDaprRpcStatus(ex, StatusCode.Unavailable))
            {
                scope.MarkValidationError("DAPR_UNAVAILABLE");
                // Retain EventStore-bound claims for retry. A lost scheduling acknowledgement can follow a durable start.
                if (ex is Dapr.DaprException
                    && previousStatus != TenantStatus.Deleting
                    && deletionClaim.ProvisioningAttemptId is null
                    && deletionClaim.InitiatingPrincipal is null)
                {
                    try
                    {
                        using CancellationTokenSource rollbackTimeout = new(TimeSpan.FromSeconds(5));
                        await registry.UpdateTenantStatusAsync(
                                tenantId, previousStatus, rollbackTimeout.Token, instanceId, isDeletionSchedulingRollback: true)
                            .WaitAsync(rollbackTimeout.Token);
                    }
                    catch (Exception rollbackError)
                    {
                        LogTenantDeletionRollbackFailed(auditLogger, tenantId, rollbackError.GetType().Name);
                    }
                }

                return ErrorResults.DaprUnavailableResult(
                    suggestion: $"Check service readiness via {HealthEndpointPaths.Ready} and retry.");
            }

            return Results.Accepted(MemoriesRoutes.TenantDeletionStatusLocation(tenantId, instanceId),
                new { workflowInstanceId = instanceId });
            }
            catch (Exception ex)
            {
                scope.MarkUnhandledException(ex);
                throw;
            }
        }).WithName(TenantAuthorizationMiddleware.DeletionEndpointName)
            .AddEndpointFilter(RequireOperator(OperatorLifecycleOperation.TenantDeletion));

        app.MapGet(MemoriesRoutes.TenantDeletionStatus, (
            IDaprWorkflowClient workflowClient,
            TenantStatusGuard tenantGuard,
            ILogger<AccessTelemetryCategory> auditLogger,
            HttpContext httpContext,
            string tenantId,
            string instanceId,
            CancellationToken cancellationToken) =>
                GetTenantWorkflowStatusAsync(
                    workflowClient, tenantGuard, auditLogger, httpContext, tenantId, instanceId,
                    isDeletion: true, cancellationToken));

        app.MapTenantDiagnosticsEndpoints();

        return app;
    }

    /// <summary>Requires the exact tenant-free operator grant before route validation, registry access or probes.</summary>
    internal static Func<EndpointFilterInvocationContext, EndpointFilterDelegate, ValueTask<object?>> RequireOperator(
        OperatorLifecycleOperation operation)
        => async (invocation, next) =>
        {
            HttpContext context = invocation.HttpContext;
            var lookup = context.RequestServices.GetRequiredService<IOperatorIdentityArtifactLookup>();
            var clock = context.RequestServices.GetRequiredService<TimeProvider>();
            var authority = await lookup.AuthorizeHumanLifecycleOperationAsync(context.User, operation, context.RequestAborted);
            if (authority.Value is not { } principal)
            {
                return IsForbiddenOperatorDiagnostic(authority.DiagnosticCode)
                    ? ErrorResults.LifecycleForbidden()
                    : ErrorResults.LifecycleAuthorityUnavailable();
            }

            if (!AdmissionAuthorityFreshness.IsFresh(principal, clock, out DateTimeOffset admittedUtc, out _))
            {
                return ErrorResults.LifecycleAuthorityUnavailable();
            }

            if (context.Request.RouteValues["tenantId"] is not string tenantId)
            {
                return ErrorResults.InvalidTenantIdResult();
            }

            context.Features.Set(new TenantLifecycleAuthority(tenantId, principal, clock, admittedUtc));
            return await next(invocation);
        };

    private static async Task<IResult> GetTenantWorkflowStatusAsync(
        IDaprWorkflowClient workflowClient,
        TenantStatusGuard tenantGuard,
        ILogger<AccessTelemetryCategory> auditLogger,
        HttpContext httpContext,
        string tenantId,
        string instanceId,
        bool isDeletion,
        CancellationToken cancellationToken,
        IOperatorIdentityArtifactLookup? operatorLookup = null,
        MemoriesServerAuthenticationOptions? authenticationOptions = null,
        TimeProvider? clock = null)
    {
        bool operatorStatus = operatorLookup is not null && authenticationOptions is not null
            && TenantAuthorizationMiddleware.IsTenantFreeProvisioningStatus(httpContext, authenticationOptions.TenantClaimName);
        using EndpointTelemetryScope scope = CreateEndpointAuditScope(
            auditLogger,
            httpContext,
            MemoriesActivitySource.TenantLifecycle,
            AccessTelemetryLog.OperationTenantLifecycle,
            successEventId: 7506,
            errorEventId: 7516,
            operatorStatus ? null : tenantId,
            caseId: null,
            operatorStatus
                ? CreateAuditQueryParams("tenant-provision-status")
                : CreateWorkflowStatusAuditQueryParams(
                    isDeletion ? "tenant-deletion-status" : "tenant-provision-status", instanceId));

        // The workflow SDK waits for the sidecar to reconnect without imposing a deadline.
        using CancellationTokenSource readTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        readTimeout.CancelAfter(TimeSpan.FromSeconds(5));

        try
        {
            if (operatorStatus)
            {
                return await GetOperatorProvisioningStatusAsync(
                    workflowClient, operatorLookup!, authenticationOptions!, clock, scope, httpContext, tenantId, instanceId, readTimeout.Token);
            }

            ErrorResponse? tenantValidationError = ValidateTenantId(tenantId);
            if (tenantValidationError is not null)
            {
                scope.MarkValidationError(tenantValidationError.Code);
                return Results.BadRequest(tenantValidationError);
            }

            ErrorResponse? tenantExistsError = await tenantGuard.ValidateTenantExistsAsync(tenantId, readTimeout.Token)
                .WaitAsync(readTimeout.Token).ConfigureAwait(false);
            if (tenantExistsError is not null)
            {
                scope.MarkTenantRejected(tenantExistsError.Code);
                return TenantStatusGuard.ToHttpResult(tenantExistsError);
            }

            string workflowPrefix = isDeletion ? "delete" : "provision";
            string tenantPrefix = $"{workflowPrefix}-{tenantId}-";
            if (!instanceId.StartsWith(tenantPrefix, StringComparison.Ordinal)
                || instanceId.LastIndexOf('-') != tenantPrefix.Length - 1
                || instanceId.Length == tenantPrefix.Length)
            {
                string code = isDeletion ? "DELETION_STATUS_NOT_FOUND" : "PROVISIONING_STATUS_NOT_FOUND";
                string workflowName = isDeletion ? "Deletion" : "Provisioning";
                string origin = isDeletion ? $"DELETE {MemoriesRoutes.Tenant}" : $"POST {MemoriesRoutes.Tenants}";
                scope.MarkValidationError(code);
                return Results.NotFound(new ErrorResponse(
                    code,
                    $"{workflowName} workflow '{instanceId}' was not found for tenant '{tenantId}'.",
                    $"Use the workflowInstanceId returned by {origin} for the same tenant."));
            }

            WorkflowState? state = await ReadTenantWorkflowStateAsync(
                workflowClient, instanceId, isDeletion, readTimeout.Token).ConfigureAwait(false);
            scope.QueryParams = new Dictionary<string, object?>(scope.QueryParams, StringComparer.Ordinal)
            {
                ["state"] = state?.RuntimeStatus.ToString(),
            };
            return state is null ? Results.NotFound() : Results.Ok(state);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
            (IsDaprUnavailable(ex)
            || IsDaprRpcStatus(ex, StatusCode.DeadlineExceeded)
            || (readTimeout.IsCancellationRequested && IsDaprReadCanceled(ex))))
        {
            scope.MarkValidationError("DAPR_UNAVAILABLE");
            return ErrorResults.DaprUnavailableResult(
                suggestion: $"Check service readiness via {HealthEndpointPaths.Ready} and retry.");
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested && IsDaprReadCanceled(ex))
        {
            OperationCanceledException canceled = new("The request was canceled.", ex, cancellationToken);
            scope.MarkUnhandledException(canceled);
            throw canceled;
        }
        catch (Exception ex)
        {
            scope.MarkUnhandledException(ex);
            throw;
        }
    }

    private static async Task<IResult> GetOperatorProvisioningStatusAsync(
        IDaprWorkflowClient workflowClient,
        IOperatorIdentityArtifactLookup operatorLookup,
        MemoriesServerAuthenticationOptions authenticationOptions,
        TimeProvider? clock,
        EndpointTelemetryScope scope,
        HttpContext httpContext,
        string tenantId,
        string instanceId,
        CancellationToken cancellationToken)
    {
        OperatorArtifactLookupResult<HumanOperatorResolution> authority =
            await operatorLookup.AuthorizeHumanLifecycleOperationAsync(
                httpContext.User, OperatorLifecycleOperation.TenantProvisioning, cancellationToken);
        if (!authority.Succeeded)
        {
            return RejectOperatorAuthority(scope, authority.DiagnosticCode, httpContext, authenticationOptions);
        }

        HumanOperatorResolution resolution = authority.Value!;
        if (!AdmissionAuthorityFreshness.IsFresh(resolution, clock, out DateTimeOffset freshnessWatermark, out _))
        {
            return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.ArtifactStale, httpContext, authenticationOptions);
        }

        // A route identifies the requested history. Only the authenticated operator and
        // the recorded initiating identity can establish permission to see its status.
        var history = await ReadProvisioningHistoryAsync(
            workflowClient, tenantId, instanceId, cancellationToken).ConfigureAwait(false);
        if (!IsOperatorResolutionStillFresh(resolution, clock, ref freshnessWatermark))
        {
            return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.ArtifactStale, httpContext, authenticationOptions);
        }

        if (history is not { State: var state, Evidence: var evidence }
            || evidence.InitiatingPrincipal != resolution.CanonicalPrincipal
            || evidence.Identity != resolution.Identity)
        {
            return RejectOperatorAuthority(scope, OperatorArtifactDiagnosticCode.UnknownIdentity, httpContext, authenticationOptions);
        }

        TenantStatus? provisioningStatus = null;
        if (state.RuntimeStatus == WorkflowRuntimeStatus.Completed)
        {
            try
            {
                TenantProvisioningResult? result = state.ReadOutputAs<TenantProvisioningResult>();
                if (result?.TenantId == evidence.BoundTenantId
                    && result.Status is TenantStatus.Active or TenantStatus.Failed or TenantStatus.CompensationFailed)
                {
                    provisioningStatus = result.Status;
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
            {
                // Metadata remains available when the typed result cannot be read.
            }
        }

        scope.TenantIdTag = evidence.BoundTenantId;
        scope.Activity?.SetTag(MemoriesActivitySource.TagTenantId, evidence.BoundTenantId);
        return Results.Ok(new TenantProvisioningWorkflowStatus(
            nameof(TenantProvisioningWorkflow),
            state.Exists,
            state.IsWorkflowRunning,
            state.IsWorkflowCompleted,
            state.CreatedAt,
            state.LastUpdatedAt,
            (int)state.RuntimeStatus,
            provisioningStatus));
    }

    private static async Task<(WorkflowState State, ProvisioningInitiationEvidence Evidence)?> ReadProvisioningHistoryAsync(
        IDaprWorkflowClient workflowClient,
        string tenantId,
        string instanceId,
        CancellationToken cancellationToken)
    {
        // Only look up canonical IDs issued by the provisioning endpoint. Malformed keys,
        // missing runs and inconsistent history all yield the same absent record.
        if (ValidateTenantId(tenantId) is not null
            || !TenantProvisioningGrantInput.IsBoundToInstance(tenantId, instanceId)
            || !Guid.TryParseExact(instanceId.AsSpan(instanceId.LastIndexOf('-') + 1), "N", out Guid attemptId))
        {
            return null;
        }

        string workflowId = $"provision-{tenantId}-{attemptId:N}";
        if (!string.Equals(workflowId, instanceId, StringComparison.Ordinal))
        {
            return null;
        }

        WorkflowState? state;
        try
        {
            state = await ReadTenantWorkflowStateAsync(
                workflowClient, workflowId, retryInbox: true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsDaprRpcStatus(ex, StatusCode.NotFound) || IsDaprInboxMetadataVisibilityError(ex))
        {
            return null;
        }

        if (state is not { Exists: true, WorkflowName: nameof(TenantProvisioningWorkflow) })
        {
            return null;
        }

        TenantProvisioningWorkflowInput? input;
        try
        {
            input = state.ReadInputAs<TenantProvisioningWorkflowInput>();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }

        if (input is not { InitiationEvidence: { } evidence }
            || input.TenantId != tenantId
            || input.WorkflowInstanceId != workflowId
            || !evidence.IsBoundTo(input.TenantId))
        {
            return null;
        }

        return (state, evidence);
    }

    private static bool IsOperatorResolutionStillFresh(
        HumanOperatorResolution resolution,
        TimeProvider? clock,
        ref DateTimeOffset freshnessWatermark)
    {
        if (!AdmissionAuthorityFreshness.IsFresh(resolution, clock, out DateTimeOffset nowUtc, out _)
            || nowUtc < freshnessWatermark)
        {
            return false;
        }

        freshnessWatermark = nowUtc;
        return true;
    }

    private static IResult RejectOperatorAuthority(
        EndpointTelemetryScope scope,
        OperatorArtifactDiagnosticCode diagnostic,
        HttpContext httpContext,
        MemoriesServerAuthenticationOptions authenticationOptions)
    {
        if (diagnostic is OperatorArtifactDiagnosticCode.UnknownIdentity
            or OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed
            or OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal
            or OperatorArtifactDiagnosticCode.TenantClaimForbiddenForOperator
            || (diagnostic == OperatorArtifactDiagnosticCode.WildcardNotAllowed
                && !OperatorPrincipalClaimHelper.TryExtractOperatorPrincipal(
                    httpContext.User, authenticationOptions.TenantClaimName, out _, out _, out _)))
        {
            scope.MarkTenantRejected("OPERATOR_FORBIDDEN");
            return ErrorResults.OperatorForbiddenResult();
        }

        scope.MarkTenantRejected("OPERATOR_AUTHORITY_UNAVAILABLE");
        return ErrorResults.OperatorAuthorityUnavailableResult();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tenant deletion rollback for {TenantId} failed with {ExceptionType}")]
    private static partial void LogTenantDeletionRollbackFailed(ILogger logger, string tenantId, string exceptionType);

    private static bool IsDaprUnavailable(Exception exception)
        => exception is Dapr.DaprException { InnerException: null }
            || IsDaprRpcStatus(exception, StatusCode.Unavailable);

    private static bool IsDaprRpcStatus(Exception exception, StatusCode statusCode)
        => exception is RpcException rpc && rpc.StatusCode == statusCode
            || exception is Dapr.DaprException { InnerException: { } inner } && IsDaprRpcStatus(inner, statusCode);

    private static bool IsDaprReadCanceled(Exception exception)
        => exception is OperationCanceledException || IsDaprRpcStatus(exception, StatusCode.Cancelled);

    private static bool IsDaprInboxMetadataVisibilityError(Exception exception)
        => exception is RpcException { StatusCode: StatusCode.Unknown } rpc
            && rpc.Status.Detail.Contains("inbox key", StringComparison.Ordinal)
            && rpc.Status.Detail.Contains("declared in metadata", StringComparison.Ordinal);

    private static async Task<WorkflowState?> ReadTenantWorkflowStateAsync(
        IDaprWorkflowClient workflowClient,
        string instanceId,
        bool retryInbox,
        CancellationToken cancellationToken)
    {
        const int attempts = 8;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await workflowClient.GetWorkflowStateAsync(instanceId, getInputsAndOutputs: true, cancellationToken)
                    .WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (RpcException ex) when (retryInbox && attempt < attempts && IsDaprInboxMetadataVisibilityError(ex))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static EndpointTelemetryDescriptor TenantConfigTelemetryDescriptor(string operation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);

        return new EndpointTelemetryDescriptor(
            AccessTelemetryLog.OperationTenantConfig,
            MemoriesActivitySource.TenantConfig,
            SuccessEventId: 7507,
            ErrorEventId: 7517)
        {
            QueryParamsFactory = context =>
            {
                bool forceReindex = context.HttpContext.Request.Query.TryGetValue("forceReindex", out Microsoft.Extensions.Primitives.StringValues value)
                    && bool.TryParse(value.ToString(), out bool parsed)
                    && parsed;

                return new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["operation"] = operation,
                    ["forceReindex"] = forceReindex,
                    ["fieldCount"] = 7,
                    ["changedFields"] = new[] { "provider", "model", "dimensions", "rateLimitPerMinute", "authMode", "baseUrlConfigured", "oidcConfigured" },
                };
            },
        };
    }

    /// <summary>Builds the versioned HTTP conflict payload for a breaking embedding configuration change.</summary>
    /// <param name="tenantId">The affected tenant identifier.</param>
    /// <param name="currentConfig">The tenant's stored embedding configuration.</param>
    /// <param name="proposedConfig">The requested embedding configuration.</param>
    /// <param name="affectedFields">The fields that require reindexing.</param>
    /// <returns>The response payload.</returns>
    internal static object CreateEmbeddingConfigConflictResponse(
        string tenantId,
        TenantEmbeddingConfig currentConfig,
        TenantEmbeddingConfig proposedConfig,
        string[] affectedFields)
    {
        EmbeddingConfigChangeException exception = new(
            tenantId,
            currentConfig,
            proposedConfig,
            affectedFields);

        return new
        {
            error = "EMBEDDING_CONFIG_BREAKING_CHANGE",
            message = exception.Message,
            currentConfig,
            proposedConfig,
            affectedFields,
        };
    }
}
