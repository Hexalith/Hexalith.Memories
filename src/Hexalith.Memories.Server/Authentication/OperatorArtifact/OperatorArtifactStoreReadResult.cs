// <copyright file="OperatorArtifactStoreReadResult.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents the current persisted state of the AD-5 operator identity artifact read from an
/// <see cref="IOperatorArtifactPublicationStore"/>.
/// </summary>
public sealed record OperatorArtifactStoreReadResult
{
    private OperatorArtifactStoreReadResult(
        bool exists,
        long currentRevision,
        string? rawArtifactJson,
        string? concurrencyToken)
    {
        Exists = exists;
        CurrentRevision = currentRevision;
        RawArtifactJson = rawArtifactJson;
        ConcurrencyToken = concurrencyToken;
    }

    /// <summary>Gets a value indicating whether an artifact revision is currently persisted.</summary>
    public bool Exists { get; }

    /// <summary>Gets the current persisted revision number, or 0 when <see cref="Exists"/> is <see langword="false"/>.</summary>
    public long CurrentRevision { get; }

    /// <summary>Gets the persisted serialized artifact JSON when <see cref="Exists"/> is <see langword="true"/>.</summary>
    public string? RawArtifactJson { get; }

    /// <summary>Gets an optional opaque optimistic-concurrency token returned by the underlying store.</summary>
    public string? ConcurrencyToken { get; }

    /// <summary>Creates a result indicating that no operator artifact revision has been persisted yet.</summary>
    /// <returns>An empty <see cref="OperatorArtifactStoreReadResult"/>.</returns>
    public static OperatorArtifactStoreReadResult NotFound()
        => new(false, 0, null, null);

    /// <summary>Creates a result representing an existing persisted operator artifact revision.</summary>
    /// <param name="currentRevision">The persisted revision number (must be at least 1).</param>
    /// <param name="rawArtifactJson">The serialized artifact JSON currently persisted.</param>
    /// <param name="concurrencyToken">Optional opaque concurrency token for atomic compare-and-swap writes.</param>
    /// <returns>A populated <see cref="OperatorArtifactStoreReadResult"/>.</returns>
    public static OperatorArtifactStoreReadResult Found(
        long currentRevision,
        string rawArtifactJson,
        string? concurrencyToken = null)
    {
        if (currentRevision < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(currentRevision), "Persisted revision must be strictly positive.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(rawArtifactJson);
        return new OperatorArtifactStoreReadResult(true, currentRevision, rawArtifactJson, concurrencyToken);
    }
}
