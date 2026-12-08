// <copyright file="IOperatorIdentityArtifactReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Reads and caches the validated AD-5 operator identity artifact from the AD-15 operator secret
/// store while enforcing the 60-second revocation freshness bound and fail-closed reload semantics.
/// </summary>
public interface IOperatorIdentityArtifactReader
{
    /// <summary>Gets the current fresh, validated AD-5 operator identity artifact or fails closed with a sanitized diagnostic.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The validated artifact on success, or a fail-closed diagnostic result.</returns>
    Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> GetCurrentAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Immediately invalidates any locally cached artifact snapshot so the next read fetches fresh state.</summary>
    void InvalidateCache();
}
