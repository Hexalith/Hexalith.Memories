// <copyright file="ReadOnlyOperatorArtifactPublicationStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Default read-only <see cref="IOperatorArtifactPublicationStore"/> registered on runtime
/// Memories Server hosts so runtime processes never hold write capability against the AD-15
/// operator secret scope.
/// </summary>
public sealed class ReadOnlyOperatorArtifactPublicationStore : IOperatorArtifactPublicationStore
{
    private const string ReadOnlyMessage =
        "Operator identity artifact publication is disabled on read-only runtime hosts.";

    /// <inheritdoc />
    public bool IsReadOnly => true;

    /// <inheritdoc />
    public Task<OperatorArtifactStoreReadResult> ReadCurrentAsync(
        string secretStoreName,
        string artifactSecretKey,
        CancellationToken cancellationToken = default)
        => Task.FromException<OperatorArtifactStoreReadResult>(new NotSupportedException(ReadOnlyMessage));

    /// <inheritdoc />
    public Task<OperatorArtifactStoreWriteResult> TryWriteAsync(
        string secretStoreName,
        string artifactSecretKey,
        long expectedCurrentRevision,
        long newRevision,
        string serializedArtifactJson,
        string? expectedConcurrencyToken,
        CancellationToken cancellationToken = default)
        => Task.FromResult(
            OperatorArtifactStoreWriteResult.Failure(
                OperatorArtifactDiagnosticCode.PublicationStoreReadOnly,
                ReadOnlyMessage));
}
