// <copyright file="OperatorHumanPrincipalEntry.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Declares an operator-scoped human principal entry identified by exact OIDC <c>(Issuer, Subject)</c>
/// with no tenant claim, mapped to a canonical <c>system:*</c> principal and a finite lifecycle operation set.
/// </summary>
/// <param name="Issuer">The normalized OIDC token issuer.</param>
/// <param name="Subject">The normalized OIDC token subject.</param>
/// <param name="CanonicalPrincipal">The canonical <c>system:*</c> principal name.</param>
/// <param name="OperatorScoped">Whether the human principal is marked operator-scoped; must be <see langword="true"/>.</param>
/// <param name="AllowedLifecycleOperations">The finite lifecycle operations the human operator may invoke.</param>
public sealed record OperatorHumanPrincipalEntry(
    string Issuer,
    string Subject,
    string CanonicalPrincipal,
    bool OperatorScoped,
    IReadOnlyList<OperatorLifecycleOperation> AllowedLifecycleOperations)
{
    /// <summary>Creates the exact ordinal <see cref="OperatorPrincipalIdentity"/> for this entry.</summary>
    /// <returns>The principal identity key.</returns>
    public OperatorPrincipalIdentity ToIdentity() => new(Issuer, Subject);
}
