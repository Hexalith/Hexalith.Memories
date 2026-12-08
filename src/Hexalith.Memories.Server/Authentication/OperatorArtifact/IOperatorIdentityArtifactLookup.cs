// <copyright file="IOperatorIdentityArtifactLookup.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Security.Claims;

/// <summary>
/// Fail-closed runtime lookup service for AD-5 workload identity mappings, human operator
/// identities, finite lifecycle operation authorization, and exact authenticated pub/sub
/// candidate-tenant routes.
/// </summary>
public interface IOperatorIdentityArtifactLookup
{
    /// <summary>Resolves an authenticated workload app ID to its canonical <c>system:*</c> principal and privileges.</summary>
    /// <param name="authenticatedAppId">The workload app ID authenticated by the transport layer (never caller-supplied request text).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The resolved workload identity on success, or a fail-closed sanitized diagnostic.</returns>
    Task<OperatorArtifactLookupResult<WorkloadIdentityResolution>> ResolveWorkloadAsync(
        string authenticatedAppId,
        CancellationToken cancellationToken = default);

    /// <summary>Verifies that an authenticated workload app ID is operator-scoped and explicitly granted <paramref name="operation"/>.</summary>
    /// <param name="authenticatedAppId">The workload app ID authenticated by the transport layer.</param>
    /// <param name="operation">The closed AD-5/AD-17 lifecycle operation requested.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The resolved workload identity when authorized, or a fail-closed sanitized diagnostic.</returns>
    Task<OperatorArtifactLookupResult<WorkloadIdentityResolution>> AuthorizeWorkloadLifecycleOperationAsync(
        string authenticatedAppId,
        OperatorLifecycleOperation operation,
        CancellationToken cancellationToken = default);

    /// <summary>Resolves an authenticated, tenant-claim-free human operator principal from the validated operator artifact.</summary>
    /// <param name="principal">The authenticated caller principal.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The resolved human operator identity on success, or a fail-closed sanitized diagnostic.</returns>
    Task<OperatorArtifactLookupResult<HumanOperatorResolution>> ResolveHumanOperatorAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    /// <summary>Verifies that an authenticated, tenant-claim-free human operator is explicitly granted <paramref name="operation"/>.</summary>
    /// <param name="principal">The authenticated caller principal.</param>
    /// <param name="operation">The closed AD-5/AD-17 lifecycle operation requested.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The resolved human operator identity when authorized, or a fail-closed sanitized diagnostic.</returns>
    Task<OperatorArtifactLookupResult<HumanOperatorResolution>> AuthorizeHumanLifecycleOperationAsync(
        ClaimsPrincipal principal,
        OperatorLifecycleOperation operation,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves an exact ordinal authenticated pub/sub delivery channel tuple to a single candidate tenant identifier.
    /// Candidate routing never grants tenant authority on its own (AD-5).
    /// </summary>
    /// <param name="subscribingComponent">The subscribing Dapr pub/sub component name.</param>
    /// <param name="topic">The subscribed topic name.</param>
    /// <param name="authenticatedPublisher">The Dapr-authenticated publisher app identifier.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The resolved candidate tenant route on success, or a fail-closed sanitized diagnostic.</returns>
    Task<OperatorArtifactLookupResult<PubSubCandidateRouteResolution>> ResolvePubSubCandidateRouteAsync(
        string subscribingComponent,
        string topic,
        string authenticatedPublisher,
        CancellationToken cancellationToken = default);
}
