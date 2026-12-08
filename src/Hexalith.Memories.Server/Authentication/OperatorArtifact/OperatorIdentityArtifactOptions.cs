// <copyright file="OperatorIdentityArtifactOptions.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Configuration options naming the AD-15 Dapr secret store and secret keys that hold the AD-5
/// operator identity artifact and its single authorized operator writer identity.
/// </summary>
/// <remarks>
/// Ordinary configuration supplies store and key names only; it never carries workload allowlists,
/// operator principals, lifecycle privileges, channel routes, or revocation bounds.
/// </remarks>
public sealed record OperatorIdentityArtifactOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "Authentication:OperatorArtifact";

    /// <summary>The default AD-15 Dapr secret store name for operator-scoped secrets.</summary>
    public const string DefaultSecretStoreName = "operator-secrets";

    /// <summary>The default Dapr secret key holding the serialized AD-5 operator identity artifact.</summary>
    public const string DefaultArtifactSecretKey = "operator-identity-artifact";

    /// <summary>The default Dapr secret key holding the single authorized operator writer identity.</summary>
    public const string DefaultWriterIdentitySecretKey = "operator-artifact-writer";

    /// <summary>Gets the Dapr secret store name for the AD-15 operator secret scope.</summary>
    public string SecretStoreName { get; init; } = DefaultSecretStoreName;

    /// <summary>Gets the Dapr secret key name holding the versioned AD-5 operator identity artifact JSON.</summary>
    public string ArtifactSecretKey { get; init; } = DefaultArtifactSecretKey;

    /// <summary>Gets the Dapr secret key name holding the single authorized operator writer identity JSON.</summary>
    public string WriterIdentitySecretKey { get; init; } = DefaultWriterIdentitySecretKey;
}
