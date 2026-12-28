// <copyright file="OperatorIdentityArtifactLookupService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Security.Claims;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Default fail-closed implementation of <see cref="IOperatorIdentityArtifactLookup"/> backed by
/// <see cref="IOperatorIdentityArtifactReader"/>.
/// </summary>
public sealed class OperatorIdentityArtifactLookupService : IOperatorIdentityArtifactLookup
{
    private readonly IOperatorIdentityArtifactReader _reader;
    private readonly IOptions<MemoriesServerAuthenticationOptions> _authOptions;
    private readonly ILogger<OperatorIdentityArtifactLookupService> _logger;
    private readonly TimeProvider? _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="OperatorIdentityArtifactLookupService"/> class.</summary>
    /// <param name="reader">The freshness-enforced AD-5 operator artifact reader.</param>
    /// <param name="authOptions">Server authentication options supplying the configured tenant claim name.</param>
    /// <param name="logger">The structured logger for sanitized lookup denial diagnostics.</param>
    /// <param name="timeProvider">
    /// Clock used to verify 60-second freshness on every returned artifact snapshot. Required whenever
    /// <paramref name="reader"/> is not a <see cref="DaprOperatorIdentityArtifactReader"/>; omitting it
    /// without a reader-supplied clock fails closed with <see cref="OperatorArtifactDiagnosticCode.ArtifactStale"/>.
    /// </param>
    public OperatorIdentityArtifactLookupService(
        IOperatorIdentityArtifactReader reader,
        IOptions<MemoriesServerAuthenticationOptions> authOptions,
        ILogger<OperatorIdentityArtifactLookupService> logger,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(authOptions);
        ArgumentNullException.ThrowIfNull(logger);

        _reader = reader;
        _authOptions = authOptions;
        _logger = logger;
        _timeProvider = timeProvider ?? (reader as DaprOperatorIdentityArtifactReader)?.TimeProvider;
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<WorkloadIdentityResolution>> ResolveWorkloadAsync(
        string authenticatedAppId,
        CancellationToken cancellationToken = default)
    {
        if (OperatorIdentityArtifactValidator.ContainsWildcard(authenticatedAppId))
        {
            return Deny<WorkloadIdentityResolution>(
                nameof(ResolveWorkloadAsync),
                OperatorArtifactDiagnosticCode.WildcardNotAllowed,
                "Wildcard workload app IDs are not permitted.");
        }

        if (string.IsNullOrWhiteSpace(authenticatedAppId))
        {
            return Deny<WorkloadIdentityResolution>(
                nameof(ResolveWorkloadAsync),
                OperatorArtifactDiagnosticCode.UnknownIdentity,
                "Authenticated workload app ID is missing.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> artifactResult =
            await GetFreshArtifactAsync(nameof(ResolveWorkloadAsync), cancellationToken).ConfigureAwait(false);
        if (!artifactResult.Succeeded)
        {
            return OperatorArtifactLookupResult<WorkloadIdentityResolution>.Failure(
                artifactResult.DiagnosticCode,
                artifactResult.SanitizedMessage ?? "Operator identity artifact is unavailable.");
        }

        if (!artifactResult.Value!.TryGetWorkload(authenticatedAppId, out WorkloadIdentityResolution? resolution))
        {
            return Deny<WorkloadIdentityResolution>(
                nameof(ResolveWorkloadAsync),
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
            return Deny<WorkloadIdentityResolution>(
                nameof(AuthorizeWorkloadLifecycleOperationAsync),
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
            return Deny<WorkloadIdentityResolution>(
                nameof(AuthorizeWorkloadLifecycleOperationAsync),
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
            return Deny<HumanOperatorResolution>(
                nameof(ResolveHumanOperatorAsync),
                claimError,
                claimMessage ?? "Principal failed operator identity validation.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> artifactResult =
            await GetFreshArtifactAsync(nameof(ResolveHumanOperatorAsync), cancellationToken).ConfigureAwait(false);
        if (!artifactResult.Succeeded)
        {
            return OperatorArtifactLookupResult<HumanOperatorResolution>.Failure(
                artifactResult.DiagnosticCode,
                artifactResult.SanitizedMessage ?? "Operator identity artifact is unavailable.");
        }

        if (!artifactResult.Value!.TryGetHumanOperator(identity!, out HumanOperatorResolution? resolution))
        {
            return Deny<HumanOperatorResolution>(
                nameof(ResolveHumanOperatorAsync),
                OperatorArtifactDiagnosticCode.UnknownIdentity,
                "Authenticated principal is not listed as an operator in the operator identity artifact.");
        }

        return OperatorArtifactLookupResult<HumanOperatorResolution>.Success(
            resolution! with { WorkloadsByAppId = artifactResult.Value.WorkloadsByAppId });
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<HumanOperatorResolution>> AuthorizeHumanLifecycleOperationAsync(
        ClaimsPrincipal principal,
        OperatorLifecycleOperation operation,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(operation))
        {
            return Deny<HumanOperatorResolution>(
                nameof(AuthorizeHumanLifecycleOperationAsync),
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
            return Deny<HumanOperatorResolution>(
                nameof(AuthorizeHumanLifecycleOperationAsync),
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
            return Deny<PubSubCandidateRouteResolution>(
                nameof(ResolvePubSubCandidateRouteAsync),
                OperatorArtifactDiagnosticCode.WildcardNotAllowed,
                "Wildcard pub/sub channel route components are not permitted.");
        }

        if (string.IsNullOrWhiteSpace(subscribingComponent)
            || string.IsNullOrWhiteSpace(topic)
            || string.IsNullOrWhiteSpace(authenticatedPublisher))
        {
            return Deny<PubSubCandidateRouteResolution>(
                nameof(ResolvePubSubCandidateRouteAsync),
                OperatorArtifactDiagnosticCode.UnknownChannelRoute,
                "Authenticated pub/sub delivery channel identity is incomplete.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> artifactResult =
            await GetFreshArtifactAsync(nameof(ResolvePubSubCandidateRouteAsync), cancellationToken).ConfigureAwait(false);
        if (!artifactResult.Succeeded)
        {
            return OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Failure(
                artifactResult.DiagnosticCode,
                artifactResult.SanitizedMessage ?? "Operator identity artifact is unavailable.");
        }

        var key = new PubSubChannelRouteKey(subscribingComponent, topic, authenticatedPublisher);
        if (!artifactResult.Value!.TryGetChannelRoute(key, out PubSubCandidateRouteResolution? resolution))
        {
            return Deny<PubSubCandidateRouteResolution>(
                nameof(ResolvePubSubCandidateRouteAsync),
                OperatorArtifactDiagnosticCode.UnknownChannelRoute,
                "Authenticated pub/sub delivery channel tuple has no candidate tenant route in the operator identity artifact.");
        }

        return OperatorArtifactLookupResult<PubSubCandidateRouteResolution>.Success(resolution!);
    }

    private async Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> GetFreshArtifactAsync(
        string lookupOperation,
        CancellationToken cancellationToken)
    {
        if (!AdmissionAuthorityFreshness.TryGetUtcNow(_timeProvider, out DateTimeOffset checkStartedUtc))
        {
            return Deny<ValidatedOperatorIdentityArtifact>(
                lookupOperation,
                OperatorArtifactDiagnosticCode.ArtifactStale,
                "Operator identity artifact freshness could not be proved because clock evidence is unavailable.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> artifactResult =
            await _reader.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (!artifactResult.Succeeded)
        {
            return Deny<ValidatedOperatorIdentityArtifact>(
                lookupOperation,
                artifactResult.DiagnosticCode,
                artifactResult.SanitizedMessage ?? "Operator identity artifact is unavailable.");
        }

        if (!AdmissionAuthorityFreshness.IsFresh(artifactResult.Value, _timeProvider, out DateTimeOffset afterReadUtc, out _)
            || afterReadUtc < checkStartedUtc)
        {
            return Deny<ValidatedOperatorIdentityArtifact>(
                lookupOperation,
                OperatorArtifactDiagnosticCode.ArtifactStale,
                "Operator identity artifact failed 60-second freshness verification.");
        }

        return artifactResult;
    }

    private OperatorArtifactLookupResult<T> Deny<T>(
        string lookupOperation,
        OperatorArtifactDiagnosticCode diagnosticCode,
        string sanitizedMessage)
    {
        OperatorArtifactLogMessages.LookupDenied(_logger, lookupOperation, diagnosticCode);
        return OperatorArtifactLookupResult<T>.Failure(diagnosticCode, sanitizedMessage);
    }
}
