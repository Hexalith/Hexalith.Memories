// <copyright file="IOperatorArtifactPublicationStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Provider-neutral publication port for atomically reading and advancing versioned AD-5 operator
/// identity artifacts in the AD-15 operator secret scope.
/// </summary>
/// <remarks>
/// Runtime Memories Server hosts default to <see cref="ReadOnlyOperatorArtifactPublicationStore"/>;
/// only privileged operator publication hosts wire a writable adapter behind this port.
/// </remarks>
public interface IOperatorArtifactPublicationStore
{
    /// <summary>Gets a value indicating whether this store is read-only and refuses all writes.</summary>
    bool IsReadOnly { get; }

    /// <summary>Reads the currently persisted operator artifact revision and concurrency token.</summary>
    /// <param name="secretStoreName">The AD-15 secret store name.</param>
    /// <param name="artifactSecretKey">The secret key holding the operator identity artifact.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The persisted artifact state, or <see cref="OperatorArtifactStoreReadResult.NotFound"/> when absent.</returns>
    Task<OperatorArtifactStoreReadResult> ReadCurrentAsync(
        string secretStoreName,
        string artifactSecretKey,
        CancellationToken cancellationToken = default);

    /// <summary>Atomically writes a new monotonically advanced operator artifact revision using optimistic concurrency.</summary>
    /// <param name="secretStoreName">The AD-15 secret store name.</param>
    /// <param name="artifactSecretKey">The secret key holding the operator identity artifact.</param>
    /// <param name="expectedCurrentRevision">The prior revision expected to be persisted (0 for initial revision 1).</param>
    /// <param name="newRevision">The monotonically advanced revision (<c>expectedCurrentRevision + 1</c>).</param>
    /// <param name="serializedArtifactJson">The strict serialized artifact JSON.</param>
    /// <param name="expectedConcurrencyToken">The concurrency token returned by <see cref="ReadCurrentAsync"/>.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>An atomic write result indicating success or a sanitized conflict/failure diagnostic.</returns>
    Task<OperatorArtifactStoreWriteResult> TryWriteAsync(
        string secretStoreName,
        string artifactSecretKey,
        long expectedCurrentRevision,
        long newRevision,
        string serializedArtifactJson,
        string? expectedConcurrencyToken,
        CancellationToken cancellationToken = default);
}
