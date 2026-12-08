// <copyright file="OperatorArtifactDiagnosticCode.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Closed set of sanitized diagnostic codes returned by AD-5 operator artifact validation,
/// lookup, and publication operations. Diagnostic values never expose secret contents.
/// </summary>
public enum OperatorArtifactDiagnosticCode
{
    /// <summary>Operation succeeded with no error.</summary>
    None = 0,

    /// <summary>The AD-15 operator secret store failed or returned no artifact payload.</summary>
    ArtifactUnavailable = 1,

    /// <summary>The serialized operator artifact JSON is malformed, contains unmapped fields, or uses invalid encodings.</summary>
    ArtifactMalformed = 2,

    /// <summary>The operator artifact declares an unsupported schema version.</summary>
    UnsupportedSchemaVersion = 3,

    /// <summary>The operator artifact does not enforce the required 60-second revocation bound.</summary>
    InvalidRevocationBound = 4,

    /// <summary>The operator artifact has reached or passed its expiration timestamp.</summary>
    ArtifactExpired = 5,

    /// <summary>The operator artifact carries a future publication timestamp or observed clock regression.</summary>
    ArtifactNotYetValid = 6,

    /// <summary>The cached operator artifact exceeded the 60-second freshness window and reload failed closed.</summary>
    ArtifactStale = 7,

    /// <summary>An identity, canonical principal, lifecycle field, or channel route contained a forbidden wildcard.</summary>
    WildcardNotAllowed = 8,

    /// <summary>The operator artifact contains duplicate or ambiguous identity, principal, operation, or route mappings.</summary>
    AmbiguousMapping = 9,

    /// <summary>The operator artifact violated a schema invariant (such as non-operator-scoped lifecycle privileges).</summary>
    InvalidArtifact = 10,

    /// <summary>The authenticated workload app ID or human operator identity is not listed in the operator artifact.</summary>
    UnknownIdentity = 11,

    /// <summary>The authenticated pub/sub delivery channel tuple is not listed in the operator artifact.</summary>
    UnknownChannelRoute = 12,

    /// <summary>The resolved identity is not operator-scoped or is not granted the requested lifecycle operation.</summary>
    LifecycleOperationNotAllowed = 13,

    /// <summary>The caller principal is null, unauthenticated, or lacks valid normalized OIDC issuer and subject claims.</summary>
    UnauthenticatedPrincipal = 14,

    /// <summary>An operator principal carries one or more tenant claims, violating AD-5 by construction.</summary>
    TenantClaimForbiddenForOperator = 15,

    /// <summary>The AD-15 single operator writer configuration could not be loaded or validated from the secret store.</summary>
    OperatorWriterUnavailable = 16,

    /// <summary>The authenticated caller is not the single authorized operator writer from the AD-15 secret scope.</summary>
    OperatorWriterForbidden = 17,

    /// <summary>The submitted revision does not strictly advance the expected current revision by one.</summary>
    NonMonotonicRevision = 18,

    /// <summary>The persisted revision or concurrency token changed before publication could commit atomically.</summary>
    RevisionConflict = 19,

    /// <summary>The artifact's declared publisher identity does not match the authenticated operator writer caller.</summary>
    WriterMismatch = 20,

    /// <summary>The operator artifact lacks a complete review and approval record.</summary>
    MissingReviewRecord = 21,

    /// <summary>The runtime publication store is read-only and refuses artifact writes.</summary>
    PublicationStoreReadOnly = 22,

    /// <summary>The underlying provider-neutral publication store failed while reading or writing the artifact.</summary>
    PublicationStoreFailed = 23,
}
