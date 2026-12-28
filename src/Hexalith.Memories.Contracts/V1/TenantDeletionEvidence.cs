// <copyright file="TenantDeletionEvidence.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1;

/// <summary>Identifies the operator and single tenant of a deletion across workflow attempts.</summary>
/// <param name="BoundTenantId">The exact tenant authorized at initiation.</param>
/// <param name="InitiatingPrincipal">The canonical operator principal, independent of provisioning.</param>
/// <param name="IdentityFingerprint">The fingerprint of the authenticated issuer and subject.</param>
/// <param name="OperatorArtifactRevision">The operator artifact revision at the first claim.</param>
public sealed record TenantDeletionEvidence(
    string BoundTenantId,
    string InitiatingPrincipal,
    string IdentityFingerprint,
    long OperatorArtifactRevision);
