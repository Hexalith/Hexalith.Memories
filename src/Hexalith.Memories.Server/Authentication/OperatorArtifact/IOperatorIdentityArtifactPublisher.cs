// <copyright file="IOperatorIdentityArtifactPublisher.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Security.Claims;

/// <summary>
/// Authenticated single-operator-writer publication service for monotonically advancing the
/// versioned AD-5 operator identity artifact with cache invalidation and redacted audit logging.
/// </summary>
public interface IOperatorIdentityArtifactPublisher
{
    /// <summary>
    /// Authorizes <paramref name="caller"/> against the single operator writer resolved from the
    /// AD-15 secret scope, validates <paramref name="request"/>, atomically commits the next
    /// monotonic revision, invalidates the local reader cache, and emits a redacted audit log.
    /// </summary>
    /// <param name="caller">The authenticated caller principal attempting publication.</param>
    /// <param name="request">The publication request with expected revision and candidate artifact.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The publication result carrying revision metadata on success or a sanitized diagnostic on failure.</returns>
    Task<OperatorArtifactPublishResult> PublishAsync(
        ClaimsPrincipal caller,
        OperatorArtifactPublishRequest request,
        CancellationToken cancellationToken = default);
}
