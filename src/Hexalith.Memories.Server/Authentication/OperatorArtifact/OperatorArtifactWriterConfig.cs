// <copyright file="OperatorArtifactWriterConfig.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents the single authorized AD-5 operator artifact writer identity resolved from the
/// AD-15 operator secret scope via <c>DaprClient.GetSecretAsync</c>.
/// </summary>
/// <param name="Issuer">The normalized OIDC token issuer of the sole authorized operator writer.</param>
/// <param name="Subject">The normalized OIDC token subject of the sole authorized operator writer.</param>
public sealed record OperatorArtifactWriterConfig(string Issuer, string Subject)
{
    /// <summary>Converts this configuration to an ordinal <see cref="OperatorPrincipalIdentity"/>.</summary>
    /// <returns>The operator writer principal identity.</returns>
    public OperatorPrincipalIdentity ToPrincipalIdentity() => new(Issuer, Subject);
}
