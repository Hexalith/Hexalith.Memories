// <copyright file="OperatorIdentityArtifactValidator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Collections.Frozen;
using System.Collections.Immutable;

/// <summary>
/// Fail-closed validator for AD-5 operator identity artifacts. Enforces schema version 1,
/// <c>revocationMaxAgeSeconds = 60</c>, time validity, closed lifecycle operations, zero wildcards,
/// zero ambiguous/duplicate mappings, and compiles exact <see cref="StringComparer.Ordinal"/> indexes.
/// </summary>
public static class OperatorIdentityArtifactValidator
{
    /// <summary>Parses raw serialized JSON and validates the resulting operator identity artifact against <paramref name="nowUtc"/>.</summary>
    /// <param name="rawJson">The raw JSON payload read from the AD-15 secret store.</param>
    /// <param name="nowUtc">The current UTC timestamp from <see cref="TimeProvider"/>.</param>
    /// <returns>A fail-closed lookup result containing the compiled <see cref="ValidatedOperatorIdentityArtifact"/> on success.</returns>
    public static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> ParseAndValidate(
        string? rawJson,
        DateTimeOffset nowUtc)
    {
        if (!OperatorIdentityArtifactJson.TryDeserialize(
                rawJson,
                out OperatorIdentityArtifact? parsed,
                out OperatorArtifactDiagnosticCode errorCode,
                out string? message))
        {
            return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(
                errorCode,
                message ?? "Operator identity artifact JSON failed strict deserialization.");
        }

        return Validate(parsed, nowUtc);
    }

    /// <summary>Validates an <see cref="OperatorIdentityArtifact"/> model against AD-5 invariants and <paramref name="nowUtc"/>.</summary>
    /// <param name="artifact">The artifact to validate.</param>
    /// <param name="nowUtc">The current UTC timestamp from <see cref="TimeProvider"/>.</param>
    /// <returns>A fail-closed lookup result containing the compiled <see cref="ValidatedOperatorIdentityArtifact"/> on success.</returns>
    public static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> Validate(
        OperatorIdentityArtifact? artifact,
        DateTimeOffset nowUtc)
        => ValidateCore(artifact, nowUtc, allowExpired: false);

    /// <summary>
    /// Validates a previously persisted <see cref="OperatorIdentityArtifact"/> structurally while
    /// permitting an already-expired prior revision so an operator writer can publish a recovery revision.
    /// </summary>
    /// <param name="artifact">The persisted prior artifact to validate.</param>
    /// <param name="nowUtc">The current UTC timestamp from <see cref="TimeProvider"/>.</param>
    /// <returns>A fail-closed lookup result containing the compiled <see cref="ValidatedOperatorIdentityArtifact"/> on success.</returns>
    internal static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> ValidatePersistedPrevious(
        OperatorIdentityArtifact? artifact,
        DateTimeOffset nowUtc)
        => ValidateCore(artifact, nowUtc, allowExpired: true);

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> ValidateCore(
        OperatorIdentityArtifact? artifact,
        DateTimeOffset nowUtc,
        bool allowExpired)
    {
        if (artifact is null)
        {
            return Fail(OperatorArtifactDiagnosticCode.ArtifactMalformed, "Operator identity artifact is missing.");
        }

        if (artifact.SchemaVersion != OperatorIdentityArtifact.SupportedSchemaVersion)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.UnsupportedSchemaVersion,
                "Operator identity artifact schema version is not supported.");
        }

        if (artifact.RevocationMaxAgeSeconds != OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidRevocationBound,
                "Operator identity artifact must enforce revocationMaxAgeSeconds equal to 60.");
        }

        if (artifact.Revision < 1)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                "Operator identity artifact revision must be a strictly positive integer.");
        }

        if (artifact.PublishedAtUtc == default || artifact.ExpiresAtUtc == default || artifact.ExpiresAtUtc <= artifact.PublishedAtUtc)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                "Operator identity artifact timestamps are missing or invalid.");
        }

        if (artifact.PublishedAtUtc > nowUtc)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.ArtifactNotYetValid,
                "Operator identity artifact publication timestamp is in the future.");
        }

        if (!allowExpired && artifact.ExpiresAtUtc <= nowUtc)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.ArtifactExpired,
                "Operator identity artifact has expired.");
        }

        if (artifact.PublishedBy is null)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                "Operator identity artifact publisher identity is missing.");
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? publisherError = ValidateTokenPair(
            artifact.PublishedBy.Issuer,
            artifact.PublishedBy.Subject,
            "publisher identity");
        if (publisherError is not null)
        {
            return publisherError;
        }

        if (!IsValidReviewRecord(artifact.Review))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.MissingReviewRecord,
                "Operator identity artifact requires a complete review and approval record.");
        }

        if (artifact.Workloads is null || artifact.HumanOperators is null || artifact.ChannelRoutes is null)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.ArtifactMalformed,
                "Operator identity artifact collections must not be null.");
        }

        var canonicalPrincipals = new HashSet<string>(StringComparer.Ordinal);
        var workloads = new Dictionary<string, WorkloadIdentityResolution>(artifact.Workloads.Count, StringComparer.Ordinal);
        ImmutableArray<OperatorWorkloadEntry>.Builder workloadSnapshots =
            ImmutableArray.CreateBuilder<OperatorWorkloadEntry>(artifact.Workloads.Count);
        foreach (OperatorWorkloadEntry? entry in artifact.Workloads)
        {
            if (entry is null)
            {
                return Fail(OperatorArtifactDiagnosticCode.ArtifactMalformed, "Operator identity artifact contains a null workload entry.");
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? appIdError = ValidateIdentifier(entry.AppId, "workload app ID");
            if (appIdError is not null)
            {
                return appIdError;
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? principalError = ValidateCanonicalPrincipal(entry.CanonicalPrincipal);
            if (principalError is not null)
            {
                return principalError;
            }

            if (entry.AllowedLifecycleOperations is null)
            {
                return Fail(OperatorArtifactDiagnosticCode.ArtifactMalformed, "Workload lifecycle operation list must not be null.");
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? opsError = ValidateLifecycleOperations(
                entry.AllowedLifecycleOperations,
                out FrozenSet<OperatorLifecycleOperation>? allowedOps,
                out ImmutableArray<OperatorLifecycleOperation> immutableOps);
            if (opsError is not null)
            {
                return opsError;
            }

            if (!entry.OperatorScoped && immutableOps.Length > 0)
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.InvalidArtifact,
                    "Non-operator-scoped workload entries must not declare lifecycle operations.");
            }

            if (workloads.ContainsKey(entry.AppId))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.AmbiguousMapping,
                    "Operator identity artifact contains a duplicate workload app ID mapping.");
            }

            if (!canonicalPrincipals.Add(entry.CanonicalPrincipal))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.AmbiguousMapping,
                    "Operator identity artifact contains a duplicate canonical system principal mapping.");
            }

            workloads.Add(
                entry.AppId,
                new WorkloadIdentityResolution(
                    entry.AppId,
                    entry.CanonicalPrincipal,
                    entry.OperatorScoped,
                    allowedOps!,
                    artifact.Revision,
                    artifact.PublishedAtUtc,
                    artifact.ExpiresAtUtc,
                    artifact.RevocationMaxAgeSeconds));

            workloadSnapshots.Add(
                new OperatorWorkloadEntry(
                    entry.AppId,
                    entry.CanonicalPrincipal,
                    entry.OperatorScoped,
                    immutableOps));
        }

        var humanOperators = new Dictionary<OperatorPrincipalIdentity, HumanOperatorResolution>(artifact.HumanOperators.Count);
        ImmutableArray<OperatorHumanPrincipalEntry>.Builder humanSnapshots =
            ImmutableArray.CreateBuilder<OperatorHumanPrincipalEntry>(artifact.HumanOperators.Count);
        foreach (OperatorHumanPrincipalEntry? entry in artifact.HumanOperators)
        {
            if (entry is null)
            {
                return Fail(OperatorArtifactDiagnosticCode.ArtifactMalformed, "Operator identity artifact contains a null human operator entry.");
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? identityError = ValidateTokenPair(
                entry.Issuer,
                entry.Subject,
                "human operator identity");
            if (identityError is not null)
            {
                return identityError;
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? principalError = ValidateCanonicalPrincipal(entry.CanonicalPrincipal);
            if (principalError is not null)
            {
                return principalError;
            }

            if (!entry.OperatorScoped)
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.InvalidArtifact,
                    "Human operator entries in the operator identity artifact must be operator-scoped.");
            }

            if (entry.AllowedLifecycleOperations is null)
            {
                return Fail(OperatorArtifactDiagnosticCode.ArtifactMalformed, "Human operator lifecycle operation list must not be null.");
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? opsError = ValidateLifecycleOperations(
                entry.AllowedLifecycleOperations,
                out FrozenSet<OperatorLifecycleOperation>? allowedOps,
                out ImmutableArray<OperatorLifecycleOperation> immutableOps);
            if (opsError is not null)
            {
                return opsError;
            }

            OperatorPrincipalIdentity identity = entry.ToIdentity();
            if (humanOperators.ContainsKey(identity))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.AmbiguousMapping,
                    "Operator identity artifact contains a duplicate human operator identity mapping.");
            }

            if (!canonicalPrincipals.Add(entry.CanonicalPrincipal))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.AmbiguousMapping,
                    "Operator identity artifact contains a duplicate canonical system principal mapping.");
            }

            humanOperators.Add(
                identity,
                new HumanOperatorResolution(
                    identity,
                    entry.CanonicalPrincipal,
                    entry.OperatorScoped,
                    allowedOps!,
                    artifact.Revision,
                    artifact.PublishedAtUtc,
                    artifact.ExpiresAtUtc,
                    artifact.RevocationMaxAgeSeconds));

            humanSnapshots.Add(
                new OperatorHumanPrincipalEntry(
                    entry.Issuer,
                    entry.Subject,
                    entry.CanonicalPrincipal,
                    entry.OperatorScoped,
                    immutableOps));
        }

        var routes = new Dictionary<PubSubChannelRouteKey, PubSubCandidateRouteResolution>(artifact.ChannelRoutes.Count);
        ImmutableArray<PubSubChannelRouteEntry>.Builder routeSnapshots =
            ImmutableArray.CreateBuilder<PubSubChannelRouteEntry>(artifact.ChannelRoutes.Count);
        foreach (PubSubChannelRouteEntry? entry in artifact.ChannelRoutes)
        {
            if (entry is null)
            {
                return Fail(OperatorArtifactDiagnosticCode.ArtifactMalformed, "Operator identity artifact contains a null channel route entry.");
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? routeError =
                ValidateIdentifier(entry.SubscribingComponent, "pub/sub subscribing component")
                ?? ValidateIdentifier(entry.Topic, "pub/sub topic")
                ?? ValidateIdentifier(entry.AuthenticatedPublisher, "pub/sub authenticated publisher")
                ?? ValidateIdentifier(entry.CandidateTenantId, "candidate tenant ID");
            if (routeError is not null)
            {
                return routeError;
            }

            PubSubChannelRouteKey key = entry.ToKey();
            if (routes.ContainsKey(key))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.AmbiguousMapping,
                    "Operator identity artifact contains a duplicate pub/sub channel route mapping.");
            }

            routes.Add(
                key,
                new PubSubCandidateRouteResolution(
                    key,
                    entry.CandidateTenantId,
                    artifact.Revision,
                    artifact.PublishedAtUtc,
                    artifact.ExpiresAtUtc,
                    artifact.RevocationMaxAgeSeconds));

            routeSnapshots.Add(
                new PubSubChannelRouteEntry(
                    entry.SubscribingComponent,
                    entry.Topic,
                    entry.AuthenticatedPublisher,
                    entry.CandidateTenantId));
        }

        var immutableSource = new OperatorIdentityArtifact(
            artifact.SchemaVersion,
            artifact.Revision,
            artifact.RevocationMaxAgeSeconds,
            artifact.PublishedAtUtc,
            artifact.ExpiresAtUtc,
            new OperatorPrincipalIdentity(artifact.PublishedBy.Issuer, artifact.PublishedBy.Subject),
            new OperatorArtifactReviewRecord(
                artifact.Review.ChangeId,
                artifact.Review.ApprovedBy,
                artifact.Review.ApprovedAtUtc,
                artifact.Review.Summary),
            workloadSnapshots.ToImmutable(),
            humanSnapshots.ToImmutable(),
            routeSnapshots.ToImmutable());

        var validated = new ValidatedOperatorIdentityArtifact(
            immutableSource,
            workloads.ToFrozenDictionary(StringComparer.Ordinal),
            humanOperators.ToFrozenDictionary(),
            routes.ToFrozenDictionary());

        return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Success(validated);
    }

    /// <summary>Validates whether a review record has all required non-empty fields.</summary>
    /// <param name="review">The review record to inspect.</param>
    /// <returns><see langword="true"/> when complete and free of control characters; otherwise <see langword="false"/>.</returns>
    internal static bool IsValidReviewRecord(OperatorArtifactReviewRecord? review)
        => review is not null
            && review.ApprovedAtUtc != default
            && IsValidTextField(review.ChangeId)
            && IsValidTextField(review.ApprovedBy)
            && IsValidTextField(review.Summary);

    /// <summary>Validates an operator writer configuration loaded from the AD-15 secret scope.</summary>
    /// <param name="writerConfig">The writer configuration to validate.</param>
    /// <returns><see langword="true"/> when both issuer and subject are valid non-wildcard tokens; otherwise <see langword="false"/>.</returns>
    internal static bool IsValidWriterConfig(OperatorArtifactWriterConfig? writerConfig)
        => writerConfig is not null
            && ValidateTokenPair(writerConfig.Issuer, writerConfig.Subject, "operator writer") is null;

    /// <summary>Checks whether a string contains a forbidden wildcard character.</summary>
    /// <param name="value">The value to inspect.</param>
    /// <returns><see langword="true"/> when the value contains <c>*</c>; otherwise <see langword="false"/>.</returns>
    internal static bool ContainsWildcard(string? value)
        => value is not null && value.Contains('*', StringComparison.Ordinal);

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? ValidateTokenPair(
        string? issuer,
        string? subject,
        string fieldLabel)
        => ValidateIdentifier(issuer, $"{fieldLabel} issuer")
            ?? ValidateIdentifier(subject, $"{fieldLabel} subject");

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? ValidateCanonicalPrincipal(string? principal)
    {
        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? baseError = ValidateIdentifier(principal, "canonical principal");
        if (baseError is not null)
        {
            return baseError;
        }

        if (!principal!.StartsWith(OperatorIdentityArtifact.CanonicalSystemPrincipalPrefix, StringComparison.Ordinal)
            || principal.Length <= OperatorIdentityArtifact.CanonicalSystemPrincipalPrefix.Length)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                "Canonical principal must start with 'system:' and include a non-empty principal identifier.");
        }

        return null;
    }

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? ValidateIdentifier(string? value, string fieldLabel)
    {
        if (ContainsWildcard(value))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.WildcardNotAllowed,
                $"Wildcard values are not permitted in {fieldLabel}.");
        }

        if (!IsValidTextField(value))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                $"Operator identity artifact contains an empty, untrimmed, or invalid {fieldLabel}.");
        }

        return null;
    }

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? ValidateLifecycleOperations(
        IReadOnlyList<OperatorLifecycleOperation> operations,
        out FrozenSet<OperatorLifecycleOperation>? validatedSet,
        out ImmutableArray<OperatorLifecycleOperation> immutableOperations)
    {
        validatedSet = null;
        immutableOperations = [];
        var seen = new HashSet<OperatorLifecycleOperation>();
        ImmutableArray<OperatorLifecycleOperation>.Builder copied =
            ImmutableArray.CreateBuilder<OperatorLifecycleOperation>(operations.Count);
        foreach (OperatorLifecycleOperation operation in operations)
        {
            if (!Enum.IsDefined(operation))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.ArtifactMalformed,
                    "Operator identity artifact contains an undefined lifecycle operation.");
            }

            if (!seen.Add(operation))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.AmbiguousMapping,
                    "Operator identity artifact contains a duplicate lifecycle operation entry.");
            }

            copied.Add(operation);
        }

        validatedSet = seen.ToFrozenSet();
        immutableOperations = copied.ToImmutable();
        return null;
    }

    private static bool IsValidTextField(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (value.Length != value.Trim().Length)
        {
            return false;
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        return true;
    }

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> Fail(
        OperatorArtifactDiagnosticCode code,
        string sanitizedMessage)
        => OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(code, sanitizedMessage);
}
