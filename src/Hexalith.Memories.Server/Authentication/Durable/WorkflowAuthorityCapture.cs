// <copyright file="WorkflowAuthorityCapture.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using System.Security.Claims;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Workflows.Contracts;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Captures only an authenticated start, overwriting any request-supplied workflow proof.</summary>
internal sealed class WorkflowAuthorityCapture(
    IHttpContextAccessor accessor, IDataProtectionProvider protection, TrustedInternalTransport transport,
    TrustedInternalAdmission workloads)
{
    /// <summary>Prepares a dispatch, including a separate, deterministic annotation child binding.</summary>
    internal async Task<object> CaptureAsync(string name, string? instanceId, object? input, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw WorkflowBinding.Denied();
        }

        if (input is TenantGrantWorkflowInput grant && name == nameof(TenantGrantAmendmentWorkflow)
            && grant.IsAdmitted(protection, instanceId))
        {
            return grant;
        }

        (string tenant, _) = WorkflowBinding.Identify(name, input);
        WorkflowBinding binding = await ResolveAsync(tenant, input!, instanceId, token).ConfigureAwait(false);
        string proof = binding.Seal(protection, name, instanceId);
        return input switch
        {
            IngestionInput x => x with { WorkflowAuthority = proof },
            DerivedStoreCorrectionWorkflowInput x => x with { WorkflowAuthority = proof },
            ProjectCaseCreatedInput x => x with { WorkflowAuthority = proof },
            AnnotationProjectionInput x => x with
            {
                WorkflowAuthority = proof,
                ChildAuthority = binding.Seal(protection, nameof(IngestionWorkflow), x.AnnotationMemoryUnitId),
            },
            MemoryUnitDeletionProjectionInput x => x with { WorkflowAuthority = proof },
            CaseDeletionProjectionInput x => x with { WorkflowAuthority = proof },
            NaturalLanguageEmbeddingRetryInput x => x with { WorkflowAuthority = proof },
            ConsistencyVerificationInput x => x with { WorkflowAuthority = proof },
            ConsistencyRepairInput x => x with { WorkflowAuthority = proof },
            RestoreWorkflowInput x => x with { WorkflowAuthority = proof },
            TenantProvisioningWorkflowInput x => x with { WorkflowAuthority = proof },
            TenantDeletionInput x => x with { WorkflowAuthority = proof },
            _ => throw WorkflowBinding.Denied(),
        };
    }

    private async Task<WorkflowBinding> ResolveAsync(string tenant, object input, string instanceId, CancellationToken token)
    {
        HttpContext? http = accessor.HttpContext;
        if (input is TenantProvisioningWorkflowInput or TenantDeletionInput)
        {
            if (!OperatorPrincipalClaimHelper.TryExtractOperatorPrincipal(http?.User, null, out var identity, out _, out _)
                || identity is null)
            {
                throw WorkflowBinding.Denied();
            }

            return input switch
            {
                TenantProvisioningWorkflowInput { InitiationEvidence: { } e } when e.Identity == identity && e.IsBoundTo(tenant)
                    => new(tenant, e.InitiatingPrincipal, Operator: identity, Revision: e.OperatorArtifactRevision),
                TenantDeletionInput { InitiationEvidence: { } e } when e.BoundTenantId == tenant
                    && e.IdentityFingerprint == ProvisioningInitiationEvidence.FingerprintIdentity(identity)
                    => new(tenant, e.InitiatingPrincipal, Operator: identity, Revision: e.OperatorArtifactRevision),
                _ => throw WorkflowBinding.Denied(),
            };
        }

        if (input is NaturalLanguageEmbeddingRetryInput retry)
        {
            if (http is not null) throw WorkflowBinding.Denied();
            WorkflowBinding captured = WorkflowBinding.Open(protection, nameof(NaturalLanguageEmbeddingRetryWorkflow), instanceId, retry);
            return await RequireLocalWorkerAsync(tenant, token).ConfigureAwait(false) == captured
                ? captured : throw WorkflowBinding.Denied();
        }

        if (http is null)
        {
            // The legacy annotation activity receives a child proof from its admitted parent.
            if (input is IngestionInput child && ActivityAuthority.IsExecuting)
            {
                return WorkflowBinding.Open(protection, nameof(IngestionWorkflow), instanceId, child);
            }

#if MEMORIES_CANDIDATE
            if (input is ProjectCaseCreatedInput)
            {
                return await RequireLocalWorkerAsync(tenant, token).ConfigureAwait(false);
            }
#endif

            throw WorkflowBinding.Denied();
        }

        if (PubSubDeliveryAdmission.GetWorkflowBinding(http) is { } publisher)
        {
            return publisher.TenantId == tenant ? publisher : throw WorkflowBinding.Denied();
        }

        if (http.Items[AuthorizedTenantAccessor.HttpContextItemKey] as string != tenant
            || !http.User.HasClaim(ServerTenantClaimsTransformation.TenantClaimType, tenant)
            || TrustedInternalAdmissionMiddleware.HasWorkloadAdmissionContext(http))
        {
            throw WorkflowBinding.Denied();
        }

        return Subject(http.User) is { } subject ? new(tenant, subject) : throw WorkflowBinding.Denied();
    }

    /// <summary>Requires local Dapr identity, its allowlist entry and a live tenant grant.</summary>
    internal async Task<WorkflowBinding> RequireLocalWorkerAsync(string tenant, CancellationToken token)
        => await transport.AuthenticateLocalWorkerAsync(token).ConfigureAwait(false) is { } worker
            && await workloads.AuthorizeAsync(worker, tenant, null, null, token).ConfigureAwait(false) is { } admitted
                ? new(tenant, admitted.CanonicalPrincipal, worker) : throw WorkflowBinding.Denied();

    /// <summary>Refuses ambiguous or missing subjects before a route can commit scheduling prerequisites.</summary>
    internal static ValueTask<object?> RequireSubjectAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        => Subject(context.HttpContext.User) is not null
            ? next(context)
            : ValueTask.FromResult<object?>(Endpoints.ErrorResults.TenantForbiddenResult());

    private static string? Subject(ClaimsPrincipal user)
    {
        string[] subjects = [.. user.Identities
            .Where(i => i.IsAuthenticated)
            .SelectMany(i => i.Claims)
            .Where(c => c.Type is "sub" or ClaimTypes.NameIdentifier)
            .Select(c => c.Value).Distinct(StringComparer.Ordinal)];
        return subjects is [var subject] && !string.IsNullOrWhiteSpace(subject)
            ? subject : null;
    }
}
