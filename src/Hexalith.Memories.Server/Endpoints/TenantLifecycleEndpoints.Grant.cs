// <copyright file="TenantLifecycleEndpoints.Grant.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Endpoints;

using System.Globalization;
using System.Text.Json;

using Dapr.Workflow;

using Grpc.Core;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.Telemetry;

using Microsoft.AspNetCore.DataProtection;

using static Hexalith.Memories.Server.Endpoints.EndpointValidationHelpers;

internal static partial class TenantLifecycleEndpoints
{
    private static async Task<IResult> AmendGrantAsync(
        string tenantId, HttpContext context, IOperatorIdentityArtifactLookup lookup,
        TenantRegistryService registry, IDaprWorkflowClient workflows, IDataProtectionProvider protection,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        const OperatorLifecycleOperation operation = OperatorLifecycleOperation.GrantAmendment;
        OperatorArtifactLookupResult<HumanOperatorResolution> authority =
            await lookup.AuthorizeHumanLifecycleOperationAsync(context.User, operation, cancellationToken);
        if (authority.Value is not { } principal)
        {
            return IsForbiddenOperatorDiagnostic(authority.DiagnosticCode)
                ? GrantForbidden()
                : GrantAuthorityExpired();
        }

        if (!AdmissionAuthorityFreshness.IsFresh(principal, clock, out DateTimeOffset freshnessWatermark, out _))
        {
            return GrantAuthorityExpired();
        }

        if (ValidateTenantId(tenantId) is not null || !MemoriesTenantAggregate.IsCanonicalProvisioningTenant(tenantId))
        {
            return ErrorResults.InvalidTenantIdResult();
        }

        if (context.Features.Get<EndpointTelemetryScope>() is { } scope)
        {
            scope.TenantIdTag = tenantId;
            scope.Activity?.SetTag(MemoriesActivitySource.TagTenantId, tenantId);
        }

        if (!context.Request.HasJsonContentType())
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        TenantGrantAmendmentInput? change;
        try
        {
            change = await context.Request.ReadFromJsonAsync<TenantGrantAmendmentInput>(
                MemoriesJsonContext.Options, cancellationToken);
        }
        catch (JsonException)
        {
            return InvalidGrant();
        }

        if (!IsOperatorResolutionStillFresh(principal, clock, ref freshnessWatermark))
        {
            return GrantAuthorityExpired();
        }

        if (change is not { Add: not null, Remove: not null } || principal.WorkloadsByAppId is not { } workloads)
        {
            return InvalidGrant();
        }

        change = change with
        {
            Add = change.Add.Order(StringComparer.Ordinal).ToArray(),
            Remove = change.Remove.Order(StringComparer.Ordinal).ToArray(),
        };
        if (!AmendTenantGrantCommand.IsValidChange(change)
            || !change.Add.All(workloads.ContainsKey) || !change.Remove.All(workloads.ContainsKey))
        {
            return InvalidGrant();
        }

        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(TimeSpan.FromSeconds(30));
        CancellationToken ct = wait.Token;
        try
        {
            if (!IsOperatorResolutionStillFresh(principal, clock, ref freshnessWatermark))
            {
                return GrantAuthorityExpired();
            }

            TenantRegistryEntry? entry = await registry.GetTenantEntryForProvisioningAsync(tenantId, ct);
            if (!IsOperatorResolutionStillFresh(principal, clock, ref freshnessWatermark))
            {
                return GrantAuthorityExpired();
            }

            if (!TenantRegistryService.IsActiveGrant(entry, tenantId))
            {
                return Results.Conflict(ErrorResults.Conflict("TENANT_NOT_ACTIVE",
                    "An active grant base could not be verified.", "Verify the tenant lifecycle state."));
            }

            TenantGrantAmendedEvent? latest = entry.LatestGrantAmendment;
            long revision = latest?.Revision ?? 0;
            AmendTenantGrantCommand? prior = latest?.Amendment.Change.AmendmentId == change.AmendmentId
                ? latest.Amendment : null;
            var command = new AmendTenantGrantCommand(tenantId, change,
                prior is null ? entry.MaterializedGrantAppIds : prior.PreviousAppIds, principal.CanonicalPrincipal,
                ProvisioningInitiationEvidence.FingerprintIdentity(principal.Identity),
                prior?.OperatorArtifactRevision ?? principal.ArtifactRevision);
            if (!command.IsValid() || (prior is null ? revision != change.ExpectedRevision : !command.Matches(prior)))
            {
                return IsOperatorResolutionStillFresh(principal, clock, ref freshnessWatermark)
                    ? GrantConflict(context, revision)
                    : GrantAuthorityExpired();
            }

            TenantGrantWorkflowInput input = new TenantGrantWorkflowInput(
                command, principal.Identity, operation, ByteAether.Ulid.Ulid.New().ToString()).Protect(protection);
            string instanceId = input.InstanceId();
            if (!IsOperatorResolutionStillFresh(principal, clock, ref freshnessWatermark))
            {
                return GrantAuthorityExpired();
            }

            string scheduled = await workflows.ScheduleNewWorkflowAsync(
                nameof(TenantGrantAmendmentWorkflow), instanceId, input, startTime: null, ct).WaitAsync(ct);
            if (scheduled != instanceId)
            {
                return GrantUnconfirmed();
            }

            WorkflowState state = await workflows.WaitForWorkflowCompletionAsync(instanceId, true, ct).WaitAsync(ct);
            if (state is not { Exists: true, WorkflowName: nameof(TenantGrantAmendmentWorkflow),
                RuntimeStatus: WorkflowRuntimeStatus.Completed }
                || state.ReadInputAs<TenantGrantWorkflowInput>()?.IsAdmitted(protection, instanceId) != true)
            {
                return GrantUnconfirmed();
            }

            OperatorArtifactLookupResult<HumanOperatorResolution> currentAuthority =
                await lookup.AuthorizeHumanLifecycleOperationAsync(context.User, operation, ct);
            if (currentAuthority.Value is not { } current)
            {
                return IsForbiddenOperatorDiagnostic(currentAuthority.DiagnosticCode)
                    ? GrantForbidden()
                    : GrantAuthorityExpired();
            }

            if (!IsOperatorResolutionStillFresh(current, clock, ref freshnessWatermark))
            {
                return GrantAuthorityExpired();
            }

            if (current.Identity != principal.Identity || current.CanonicalPrincipal != principal.CanonicalPrincipal
                || current.WorkloadsByAppId is not { } allowed
                || !change.Add.All(allowed.ContainsKey) || !change.Remove.All(allowed.ContainsKey))
            {
                return GrantForbidden();
            }

            TenantRegistryEntry? verified = await registry.GetTenantEntryForProvisioningAsync(tenantId, ct);
            if (!IsOperatorResolutionStillFresh(current, clock, ref freshnessWatermark))
            {
                return GrantAuthorityExpired();
            }

            if (!TenantRegistryService.IsActiveGrant(verified, tenantId))
            {
                return GrantUnconfirmed();
            }

            TenantGrantOutcome outcome = state.ReadOutputAs<TenantGrantOutcome>();
            bool exact = verified.LatestGrantAmendment?.Confirms(command) == true;
            if (!IsOperatorResolutionStillFresh(current, clock, ref freshnessWatermark))
            {
                return GrantAuthorityExpired();
            }

            if (outcome == TenantGrantOutcome.Verified && exact)
            {
                return Results.Ok(new TenantGrantAmendmentResult(verified.LatestGrantAmendment!.Revision));
            }

            long currentRevision = verified.LatestGrantAmendment?.Revision ?? 0;
            return !exact && (outcome == TenantGrantOutcome.Refused || currentRevision > change.ExpectedRevision)
                ? GrantConflict(context, currentRevision) : GrantUnconfirmed();
        }
        catch (Exception ex) when (ex is Dapr.DaprException or RpcException or TimeoutException or JsonException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return GrantUnconfirmed();
        }
    }

    private static bool IsForbiddenOperatorDiagnostic(OperatorArtifactDiagnosticCode diagnostic)
        => diagnostic is OperatorArtifactDiagnosticCode.UnknownIdentity
            or OperatorArtifactDiagnosticCode.UnauthenticatedPrincipal
            or OperatorArtifactDiagnosticCode.TenantClaimForbiddenForOperator
            or OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed
            or OperatorArtifactDiagnosticCode.WildcardNotAllowed;

    private static IResult GrantAuthorityExpired()
        => ErrorResults.BackendUnavailableResult("Operator authority is unavailable.",
            "Retry after operator authority is available.", "OPERATOR_AUTHORITY_UNAVAILABLE");

    private static IResult InvalidGrant()
        => Results.BadRequest(ErrorResults.InvalidInput("Invalid grant amendment.",
            "Supply a revision, amendment ID and disjoint lists of allowlisted app IDs."));

    private static IResult GrantForbidden()
        => Results.Json(ErrorResults.OperatorForbidden() with
        {
            Message = "The caller cannot amend tenant grants.",
            Suggestion = "Use an authorized tenant-free operator.",
        }, statusCode: StatusCodes.Status403Forbidden);

    private static IResult GrantConflict(HttpContext context, long revision)
    {
        context.Response.Headers["X-Grant-Revision"] = revision.ToString(CultureInfo.InvariantCulture);
        return Results.Conflict(ErrorResults.Conflict("TENANT_GRANT_CONFLICT",
            "The amendment conflicts with the current grant.", "Review the grant revision and amendment ID."));
    }

    private static IResult GrantUnconfirmed()
        => ErrorResults.DaprUnavailableResult("The grant amendment could not be confirmed.",
            "Retry the identical amendment with the same operator.");
}
