// <copyright file="OperatorIdentityArtifactValidator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Hexalith.Memories.Contracts.V1.Identifiers;

/// <summary>
/// Fail-closed validator for AD-5 operator identity artifacts. Enforces schema version 1,
/// <c>revocationMaxAgeSeconds = 60</c>, time validity, closed lifecycle operations, zero wildcards,
/// zero ambiguous/duplicate mappings, and compiles exact <see cref="StringComparer.Ordinal"/> indexes.
/// </summary>
public static class OperatorIdentityArtifactValidator
{
    /// <summary>Maximum allowed length for general identifiers (app IDs, principals, topics, subjects).</summary>
    public const int MaxIdentifierLength = 256;

    /// <summary>Maximum allowed length for OIDC issuer URLs and claim values.</summary>
    public const int MaxIssuerLength = 512;

    /// <summary>Maximum allowed length for review change identifiers.</summary>
    public const int MaxChangeIdLength = 128;

    /// <summary>Maximum allowed length for review summary descriptions.</summary>
    public const int MaxSummaryLength = 1024;

    /// <summary>Maximum allowed workload entries per artifact.</summary>
    public const int MaxWorkloads = 1024;

    /// <summary>Maximum allowed human operator entries per artifact.</summary>
    public const int MaxHumanOperators = 1024;

    /// <summary>Maximum allowed pub/sub channel route entries per artifact.</summary>
    public const int MaxChannelRoutes = 4096;

    /// <summary>Parses raw serialized JSON and validates the resulting operator identity artifact against <paramref name="nowUtc"/>.</summary>
    /// <param name="rawJson">The raw JSON payload read from the AD-15 secret store.</param>
    /// <param name="nowUtc">The current UTC timestamp from <see cref="TimeProvider"/>.</param>
    /// <returns>A fail-closed lookup result containing the compiled <see cref="ValidatedOperatorIdentityArtifact"/> on success.</returns>
    public static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> ParseAndValidate(
        string? rawJson,
        DateTimeOffset nowUtc)
        => ParseAndValidate(rawJson, nowUtc, nowUtc);

    /// <summary>Validates an <see cref="OperatorIdentityArtifact"/> model against AD-5 invariants and <paramref name="nowUtc"/>.</summary>
    /// <param name="artifact">The artifact to validate.</param>
    /// <param name="nowUtc">The current UTC timestamp from <see cref="TimeProvider"/>.</param>
    /// <returns>A fail-closed lookup result containing the compiled <see cref="ValidatedOperatorIdentityArtifact"/> on success.</returns>
    public static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> Validate(
        OperatorIdentityArtifact? artifact,
        DateTimeOffset nowUtc)
        => ValidateCore(artifact, nowUtc, nowUtc, loadedTimestamp: null, allowExpired: false, allowFuturePublished: false);

    /// <summary>Parses raw serialized JSON and validates the artifact against <paramref name="nowUtc"/> while stamping <paramref name="loadedAtUtc"/> for freshness tracking.</summary>
    /// <param name="rawJson">The raw JSON payload read from the AD-15 secret store.</param>
    /// <param name="nowUtc">The current UTC timestamp at validation time.</param>
    /// <param name="loadedAtUtc">The UTC timestamp when the secret-store fetch started.</param>
    /// <param name="loadedTimestamp">Optional monotonic <see cref="TimeProvider.GetTimestamp"/> captured when fetch started.</param>
    /// <returns>A fail-closed lookup result containing the compiled <see cref="ValidatedOperatorIdentityArtifact"/> on success.</returns>
    internal static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> ParseAndValidate(
        string? rawJson,
        DateTimeOffset nowUtc,
        DateTimeOffset loadedAtUtc,
        long? loadedTimestamp = null)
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

        return ValidateCore(parsed, nowUtc, loadedAtUtc, loadedTimestamp, allowExpired: false, allowFuturePublished: false);
    }

    /// <summary>
    /// Validates a previously persisted <see cref="OperatorIdentityArtifact"/> structurally while
    /// permitting an already-expired or clock-skewed future-published prior revision so an operator
    /// writer can publish a recovery revision.
    /// </summary>
    /// <param name="artifact">The persisted prior artifact to validate.</param>
    /// <param name="nowUtc">The current UTC timestamp from <see cref="TimeProvider"/>.</param>
    /// <returns>A fail-closed lookup result containing the compiled <see cref="ValidatedOperatorIdentityArtifact"/> on success.</returns>
    internal static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> ValidatePersistedPrevious(
        OperatorIdentityArtifact? artifact,
        DateTimeOffset nowUtc)
        => ValidateCore(artifact, nowUtc, nowUtc, loadedTimestamp: null, allowExpired: true, allowFuturePublished: true);

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> ValidateCore(
        OperatorIdentityArtifact? artifact,
        DateTimeOffset nowUtc,
        DateTimeOffset loadedAtUtc,
        long? loadedTimestamp,
        bool allowExpired,
        bool allowFuturePublished)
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

        if (!allowFuturePublished && artifact.PublishedAtUtc > nowUtc)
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

        if (!IsValidReviewRecord(artifact.Review, nowUtc, artifact.PublishedAtUtc, enforceTemporalBounds: !allowFuturePublished))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.MissingReviewRecord,
                "Operator identity artifact requires a complete, temporally valid review and approval record.");
        }

        if (artifact.Workloads is null || artifact.HumanOperators is null || artifact.ChannelRoutes is null)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.ArtifactMalformed,
                "Operator identity artifact collections must not be null.");
        }

        if (artifact.Workloads.Count > MaxWorkloads
            || artifact.HumanOperators.Count > MaxHumanOperators
            || artifact.ChannelRoutes.Count > MaxChannelRoutes)
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                "Operator identity artifact exceeds bounded entry count limits.");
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
                    artifact.RevocationMaxAgeSeconds,
                    loadedAtUtc)
                {
                    LoadedTimestamp = loadedTimestamp,
                });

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
                    artifact.RevocationMaxAgeSeconds,
                    loadedAtUtc)
                {
                    LoadedTimestamp = loadedTimestamp,
                });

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
                ?? ValidateCandidateTenantId(entry.CandidateTenantId);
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
                    artifact.RevocationMaxAgeSeconds,
                    loadedAtUtc)
                {
                    LoadedTimestamp = loadedTimestamp,
                });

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
            loadedAtUtc,
            workloads.ToFrozenDictionary(StringComparer.Ordinal),
            humanOperators.ToFrozenDictionary(),
            routes.ToFrozenDictionary(),
            loadedTimestamp);

        return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Success(validated);
    }

    /// <summary>Validates whether a review record has all required non-empty fields.</summary>
    /// <param name="review">The review record to inspect.</param>
    /// <returns><see langword="true"/> when complete and free of forbidden characters; otherwise <see langword="false"/>.</returns>
    internal static bool IsValidReviewRecord(OperatorArtifactReviewRecord? review)
        => review is not null
            && review.ApprovedAtUtc != default
            && IsValidStrictIdentifier(review.ChangeId, MaxChangeIdLength)
            && IsValidStrictIdentifier(review.ApprovedBy, MaxIdentifierLength)
            && IsValidSummaryText(review.Summary, MaxSummaryLength);

    /// <summary>Validates a review record including temporal bounds against <paramref name="nowUtc"/> and <paramref name="publishedAtUtc"/>.</summary>
    /// <param name="review">The review record to inspect.</param>
    /// <param name="nowUtc">The current UTC timestamp.</param>
    /// <param name="publishedAtUtc">The artifact publication UTC timestamp.</param>
    /// <param name="enforceTemporalBounds">Whether to enforce <c>ApprovedAtUtc &lt;= nowUtc</c> and <c>ApprovedAtUtc &lt;= publishedAtUtc</c>.</param>
    /// <returns><see langword="true"/> when valid; otherwise <see langword="false"/>.</returns>
    internal static bool IsValidReviewRecord(
        OperatorArtifactReviewRecord? review,
        DateTimeOffset nowUtc,
        DateTimeOffset publishedAtUtc,
        bool enforceTemporalBounds)
        => IsValidReviewRecord(review)
            && (!enforceTemporalBounds || (review!.ApprovedAtUtc <= nowUtc && review.ApprovedAtUtc <= publishedAtUtc));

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

    /// <summary>
    /// Validates a strict identifier string: non-empty, trimmed, within <paramref name="maxLength"/>,
    /// containing zero whitespace, control, Unicode format/BiDi, line/paragraph separator, or unpaired surrogate characters.
    /// </summary>
    /// <param name="value">The string to validate.</param>
    /// <param name="maxLength">The maximum permitted UTF-16 character length.</param>
    /// <returns><see langword="true"/> when valid; otherwise <see langword="false"/>.</returns>
    internal static bool IsValidStrictIdentifier(string? value, int maxLength)
        => IsValidTextCore(value, maxLength, allowInternalAsciiSpaces: false);

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? ValidateTokenPair(
        string? issuer,
        string? subject,
        string fieldLabel)
        => ValidateIdentifier(issuer, $"{fieldLabel} issuer", MaxIssuerLength)
            ?? ValidateIdentifier(subject, $"{fieldLabel} subject", MaxIdentifierLength);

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

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? ValidateCandidateTenantId(string? candidateTenantId)
    {
        if (ContainsWildcard(candidateTenantId))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.WildcardNotAllowed,
                "Wildcard values are not permitted in candidate tenant ID.");
        }

        if (!IsValidStrictIdentifier(candidateTenantId, MaxIdentifierLength)
            || !TenantAuthorizationEndpointFilter.IsWellFormedTenantId(candidateTenantId))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                "Operator identity artifact contains an invalid candidate tenant ID.");
        }

        string tenantId = candidateTenantId!;
        foreach (string reservedName in TenantIdentifierValidator.ReservedPlatformNames)
        {
            if (string.Equals(tenantId, reservedName, StringComparison.Ordinal))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.InvalidArtifact,
                    "Candidate tenant ID must not match a reserved platform name.");
            }
        }

        foreach (string reservedPrefix in TenantIdentifierValidator.ReservedPlatformPrefixes)
        {
            if (tenantId.StartsWith(reservedPrefix, StringComparison.Ordinal))
            {
                return Fail(
                    OperatorArtifactDiagnosticCode.InvalidArtifact,
                    "Candidate tenant ID must not start with a reserved platform prefix.");
            }
        }

        return null;
    }

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>? ValidateIdentifier(
        string? value,
        string fieldLabel,
        int maxLength = MaxIdentifierLength)
    {
        if (ContainsWildcard(value))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.WildcardNotAllowed,
                $"Wildcard values are not permitted in {fieldLabel}.");
        }

        if (!IsValidStrictIdentifier(value, maxLength))
        {
            return Fail(
                OperatorArtifactDiagnosticCode.InvalidArtifact,
                $"Operator identity artifact contains an empty, oversized, untrimmed, or invalid {fieldLabel}.");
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

    private static bool IsValidSummaryText(string? value, int maxLength)
        => IsValidTextCore(value, maxLength, allowInternalAsciiSpaces: true);

    private static bool IsValidTextCore(string? value, int maxLength, bool allowInternalAsciiSpaces)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            return false;
        }

        if (value.Length != value.Trim().Length)
        {
            return false;
        }

        ReadOnlySpan<char> remaining = value.AsSpan();
        while (!remaining.IsEmpty)
        {
            OperationStatus status = Rune.DecodeFromUtf16(remaining, out Rune rune, out int charsConsumed);
            if (status != OperationStatus.Done)
            {
                return false;
            }

            if (rune.Value is 0x2028 or 0x2029)
            {
                return false;
            }

            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control
                or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator
                or UnicodeCategory.Surrogate)
            {
                return false;
            }

            if (Rune.IsWhiteSpace(rune))
            {
                if (!allowInternalAsciiSpaces || rune.Value != ' ')
                {
                    return false;
                }
            }

            remaining = remaining[charsConsumed..];
        }

        return true;
    }

    private static OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> Fail(
        OperatorArtifactDiagnosticCode code,
        string sanitizedMessage)
        => OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(code, sanitizedMessage);
}
