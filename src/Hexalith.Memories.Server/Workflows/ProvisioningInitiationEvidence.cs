// <copyright file="ProvisioningInitiationEvidence.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

using System.Security.Cryptography;
using System.Text;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>Records the operator authority verified at the start of provisioning.</summary>
/// <param name="InitiatingPrincipal">The canonical operator principal from the authority artifact.</param>
/// <param name="OperatorArtifactRevision">The revision of the verified authority artifact.</param>
/// <param name="Operation">The lifecycle operation the operator was authorized to perform.</param>
/// <param name="BoundTenantId">The single tenant that the operation may affect.</param>
public sealed record ProvisioningInitiationEvidence(
    string InitiatingPrincipal,
    long OperatorArtifactRevision,
    OperatorLifecycleOperation Operation,
    string BoundTenantId)
{
    /// <summary>Gets the exact authenticated issuer and subject that started this workflow.</summary>
    public OperatorPrincipalIdentity? Identity { get; init; }

    /// <summary>Gets the stable fingerprint of the start identity for registry and command evidence.</summary>
    internal string? IdentityFingerprint => Identity is { } identity ? FingerprintIdentity(identity) : null;

    /// <summary>Fingerprints the exact, escaped issuer and subject pair without persisting that pair in the registry.</summary>
    internal static string FingerprintIdentity(OperatorPrincipalIdentity identity)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"hexalith.memories.provisioning-operator.v1:{identity.ToDisplayKey()}")));

    /// <summary>Checks the authority and independent tenant binding.</summary>
    internal bool IsBoundTo(string tenantId)
        => Operation == OperatorLifecycleOperation.TenantProvisioning
            && IsValidOperator(InitiatingPrincipal, OperatorArtifactRevision)
            && !string.IsNullOrWhiteSpace(BoundTenantId)
            && BoundTenantId == tenantId
            && Identity is { } identity
            && !string.IsNullOrWhiteSpace(identity.Issuer)
            && !string.IsNullOrWhiteSpace(identity.Subject);

    /// <summary>Checks that persisted evidence can identify a canonical operator and artifact revision.</summary>
    /// <param name="principal">The recorded operator principal.</param>
    /// <param name="revision">The recorded operator artifact revision.</param>
    /// <returns>Whether the evidence has a canonical principal and a positive revision.</returns>
    internal static bool IsValidOperator(string? principal, long? revision)
    {
        const string prefix = OperatorIdentityArtifact.CanonicalSystemPrincipalPrefix;
        return revision is >= 1
            && principal is not null
            && principal.Length > prefix.Length
            && principal.StartsWith(prefix, StringComparison.Ordinal)
            && OperatorIdentityArtifactValidator.IsValidStrictIdentifier(principal, OperatorIdentityArtifactValidator.MaxIdentifierLength)
            && !OperatorIdentityArtifactValidator.ContainsWildcard(principal);
    }
}
