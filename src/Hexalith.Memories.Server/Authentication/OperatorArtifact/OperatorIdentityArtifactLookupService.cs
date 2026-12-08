// <copyright file="OperatorIdentityArtifactLookupService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Security.Claims;

using Microsoft.Extensions.Options;

/// <summary>
/// Default fail-closed implementation of <see cref="IOperatorIdentityArtifactLookup"/> backed by
/// <see cref="IOperatorIdentityArtifactReader"/>.
/// </summary>
public sealed class OperatorIdentityArtifactLookupService : IOperatorIdentityArtifactLookup
{
    private readonly IOperatorIdentityArtifactReader _reader;
    private readonly IOptions<MemoriesServerAuthenticationOptions> _authOptions;

    /// <summary>Initializes a new instance of the <see cref="OperatorIdentityArtifactLookupService"/> class.</summary>
    /// <param name="reader">The freshness-enforced AD-5 operator artifact reader.</param>
    /// <param name="authOptions">Server authentication options supplying the configured tenant claim name.</param>
    public OperatorIdentityArtifactLookupService(
        IOperatorIdentityArtifactReader reader,
        IOptions<MemoriesServerAuthenticationOptions> authOptions)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(authOptions);

        _reader = reader;
        _authOptions = authOptions;
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<WorkloadIdentityResolution>> ResolveWorkloadAsync(
        string authenticatedAppId,
        CancellationToken cancellationToken = default)
    {
        if (OperatorIdentityArtifactValidator.ContainsWildcard(authenticatedAppId))
        {
            return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                OperatorArtifactDiagnosticCode.WildcardNotAllowed,
                "Wildcard workload app IDs are not permitted.");
        }

        if (string.IsNullOrWhiteSpace(authenticatedAppId))
        {
            return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                OperatorArtifactDiagnosticCode.UnknownIdentity,
                "Authenticated workload app ID is missing.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> artifactResult =
            await _reader.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (!artifactResult.Succeeded)
        {
            return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                artifactResult.DiagnosticCode,
                artifactResult.SanitizedMessage ?? "Operator identity artifact is unavailable.");
        }

        if (!artifactResult.Value!.TryGetWorkload(authenticatedAppId, out WorkloadIdentityResolution? resolution))
        {
            return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                OperatorArtifactDiagnosticCode.UnknownIdentity,
                "Authenticated workload app ID is not present in the operator identity artifact allowlist.");
        }

        return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Success(resolution!);
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<WorkloadIdentityResolution>> AuthorizeWorkloadLifecycleOperationAsync(
        string authenticatedAppId,
        OperatorLifecycleOperation operation,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(operation))
        {
            return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed,
                "Requested lifecycle operation is not in the closed AD-5 operation set.");
        }

        OperatorArtifactLookupResult<WorkloadIdentityResolution> workloadResult =
            await ResolveWorkloadAsync(authenticatedAppId, cancellationToken).ConfigureAwait(false);
        if (!workloadResult.Succeeded)
        {
            return workloadResult;
        }

        if (!workloadResult.Value!.AllowsLifecycleOperation(operation))
        {
            return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed,
                "Authenticated workload is not authorized for the requested lifecycle operation.");
        }

        return workloadResult;
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<HumanOperatorResolution>> ResolveHumanOperatorAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!OperatorPrincipalClaimHelper.TryExtractOperatorPrincipal(
                principal,
                _authOptions.Value.TenantClaimName,
                out OperatorPrincipalIdentity? identity,
                out OperatorArtifactDiagnosticCode claimError,
                out string? claimMessage))
        {
            return OperatorArtifactLookupResult<HumanOperatorResolution>.Failure(
                claimError,
                claimMessage ?? "Principal failed operator identity validation.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> artifactResult =
            await _reader.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (!artifactResult.Succeeded)
        {
            return OperatorArtifactLookupResult<HumanOperatorResolution>.Failure(
                artifactResult.DiagnosticCode,
                artifactResult.SanitizedMessage ?? "Operator identity artifact is unavailable.");
        }

        if (!artifactResult.Value!.TryGetHumanOperator(identity!, out HumanOperatorResolution? resolution))
        {
            return OperatorArtifactLookupResult<HumanOperatorResolution>.Failure(
                OperatorArtifactDiagnosticCode.UnknownIdentity,
                "Authenticated principal is not listed as an operator in the operator identity artifact.");
        }

        return OperatorArtifactLookupResult<HumanOperatorResolution>.Success(resolution!);
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<HumanOperatorResolution>> AuthorizeHumanLifecycleOperationAsync(
        ClaimsPrincipal principal,
        OperatorLifecycleOperation operation,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(operation))
        {
            return OperatorArtifactLookupResult<HumanOperatorResolution>.Failure(
                OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed,
                "Requested lifecycle operation is not in the closed AD-5 operation set.");
        }

        OperatorArtifactLookupResult<HumanOperatorResolution> operatorResult =
            await ResolveHumanOperatorAsync(principal, cancellationToken).ConfigureAwait(false);
        if (!operatorResult.Succeeded)
        {
            return operatorResult;
        }

        if (!operatorResult.Value!.AllowsLifecycleOperation(operation))
        {
            return OperatorArtifactLookupResult<HumanOperatorResolution>.Failure(
                OperatorArtifactDiagnosticCode.LifecycleOperationNotAllowed,
                "Authenticated human operator is not authorized for the requested lifecycle operation.");
        }

        return operatorResult;
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<PubSubCandidateRouteResolution>> ResolvePubSubCandidateRouteAsync(
        string subscribingComponent,
        string topic,
        string authenticatedPublisher,
        CancellationToken cancellationToken = default)
    {
        if (OperatorIdentityArtifactValidator.ContainsWildcard(subscribingComponent)
            || OperatorIdentityArtifactValidator.ContainsWildcard(topic)
            || OperatorIdentityArtifactValidator.ContainsWildcard(authenticatedPublisher))
        {
            return OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(
                OperatorArtifactDiagnosticCode.WildcardNotAllowed,
                "Wildcard pub/sub channel route components are not permitted.");
        }

        if (string.IsNullOrWhiteSpace(subscribingComponent)
            || string.IsNullOrWhiteSpace(topic)
            || string.IsNullOrWhiteSpace(authenticatedPublisher))
        {
            return OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(
                OperatorArtifactDiagnosticCode.UnknownChannelRoute,
                "Authenticated pub/sub delivery channel identity is incomplete.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> artifactResult =
            await _reader.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (!artifactResult.Succeeded)
        {
            return OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(
                artifactResult.DiagnosticCode,
                artifactResult.SanitizedMessage ?? "Operator identity artifact is unavailable.");
        }

        var key = new PubSubChannelRouteKey(subscribingComponent, topic, authenticatedPublisher);
        if (!artifactResult.Value!.TryGetChannelRoute(key, out PubSubCandidateRouteResolution? resolution))
        {
            return OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(
                OperatorArtifactDiagnosticCode.UnknownChannelRoute,
                "Authenticated pub/sub delivery channel tuple has no candidate tenant route in the operator identity artifact.");
        }

        return OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Success(resolution!);
    }
}
