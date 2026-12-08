// <copyright file="OperatorIdentityArtifactPublisher.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using System.Security.Claims;

using Dapr.Client;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Enforces the AD-5 single-operator-writer boundary by resolving the sole authorized writer
/// identity from the AD-15 operator secret store via
/// <see cref="DaprClient.GetSecretAsync(string, string, IReadOnlyDictionary{string, string}, CancellationToken)"/>
/// on every publish attempt, rejecting unauthenticated, unprivileged, or tenant-scoped principals
/// before any store access, validating schema and monotonic revision invariants, atomically
/// persisting through <see cref="IOperatorArtifactPublicationStore"/>, invalidating
/// <see cref="IOperatorIdentityArtifactReader"/>, and emitting redacted structured audit logs.
/// </summary>
public sealed class OperatorIdentityArtifactPublisher : IOperatorIdentityArtifactPublisher
{
    private const string UnavailableIdentityMarker = "(unavailable)";

    private readonly DaprClient _daprClient;
    private readonly IOperatorArtifactPublicationStore _publicationStore;
    private readonly IOperatorIdentityArtifactReader _reader;
    private readonly IOptions<OperatorIdentityArtifactOptions> _options;
    private readonly IOptions<MemoriesServerAuthenticationOptions> _authOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OperatorIdentityArtifactPublisher> _logger;

    /// <summary>Initializes a new instance of the <see cref="OperatorIdentityArtifactPublisher"/> class.</summary>
    /// <param name="daprClient">The Dapr client used to resolve the single authorized operator writer from AD-15 secret scope.</param>
    /// <param name="publicationStore">The provider-neutral publication store port (read-only by default on runtime hosts).</param>
    /// <param name="reader">The operator artifact reader whose cache is invalidated upon committed publication.</param>
    /// <param name="options">Options naming the secret store and secret keys.</param>
    /// <param name="authOptions">Server authentication options supplying the configured tenant claim name.</param>
    /// <param name="timeProvider">The time provider used for artifact timestamp validation.</param>
    /// <param name="logger">The structured audit logger.</param>
    public OperatorIdentityArtifactPublisher(
        DaprClient daprClient,
        IOperatorArtifactPublicationStore publicationStore,
        IOperatorIdentityArtifactReader reader,
        IOptions<OperatorIdentityArtifactOptions> options,
        IOptions<MemoriesServerAuthenticationOptions> authOptions,
        TimeProvider timeProvider,
        ILogger<OperatorIdentityArtifactPublisher> logger)
    {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(publicationStore);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(authOptions);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ValidateOperatorIdentityArtifactOptions.ValidateOrThrow(options.Value);

        _daprClient = daprClient;
        _publicationStore = publicationStore;
        _reader = reader;
        _options = options;
        _authOptions = authOptions;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactPublishResult> PublishAsync(
        ClaimsPrincipal caller,
        OperatorArtifactPublishRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        long requestedRevision = request.Artifact?.Revision ?? -1;

        if (!OperatorPrincipalClaimHelper.TryExtractOperatorPrincipal(
                caller,
                _authOptions.Value.TenantClaimName,
                out OperatorPrincipalIdentity? callerIdentity,
                out OperatorArtifactDiagnosticCode claimError,
                out string? claimMessage))
        {
            return Refuse(
                claimError,
                claimMessage ?? "Caller failed operator authentication requirements.",
                null,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        OperatorIdentityArtifactOptions currentOptions = _options.Value;
        OperatorPrincipalIdentity? authorizedWriter = await TryResolveAuthorizedWriterAsync(
            currentOptions,
            cancellationToken).ConfigureAwait(false);
        if (authorizedWriter is null)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.OperatorWriterUnavailable,
                "Authorized operator writer identity could not be loaded from the operator secret store.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        if (!callerIdentity!.Equals(authorizedWriter))
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.OperatorWriterForbidden,
                "Authenticated principal is not the sole authorized operator writer for the operator identity artifact.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        if (request.ExpectedCurrentRevision < 0 || request.ExpectedCurrentRevision == long.MaxValue)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.NonMonotonicRevision,
                "Expected current revision must be non-negative and strictly less than Int64.MaxValue.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        if (request.Artifact is null)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.ArtifactMalformed,
                "Candidate operator identity artifact is missing.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        if (!OperatorIdentityArtifactValidator.IsValidReviewRecord(
                request.Artifact.Review,
                nowUtc,
                request.Artifact.PublishedAtUtc,
                enforceTemporalBounds: request.Artifact.PublishedAtUtc != default))
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.MissingReviewRecord,
                "Operator identity artifact publication requires a complete, temporally valid review and approval record.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        if (request.Artifact.PublishedBy is null || !callerIdentity.Equals(request.Artifact.PublishedBy))
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.WriterMismatch,
                "Artifact publisher identity must match the authenticated single operator writer.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> validation =
            OperatorIdentityArtifactValidator.Validate(request.Artifact, nowUtc);
        if (!validation.Succeeded)
        {
            return Refuse(
                validation.DiagnosticCode,
                validation.SanitizedMessage ?? "Candidate operator identity artifact failed validation.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                requestedRevision);
        }

        ValidatedOperatorIdentityArtifact validated = validation.Value!;
        if (validated.Revision != request.ExpectedCurrentRevision + 1)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.NonMonotonicRevision,
                "Candidate operator identity artifact revision must advance expectedCurrentRevision by exactly 1.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        if (_publicationStore.IsReadOnly)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.PublicationStoreReadOnly,
                "Operator identity artifact publication is disabled on read-only runtime hosts.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        OperatorArtifactStoreReadResult? currentState;
        try
        {
            currentState = await _publicationStore
                .ReadCurrentAsync(currentOptions.SecretStoreName, currentOptions.ArtifactSecretKey, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.PublicationStoreFailed,
                "Failed to read current operator identity artifact state from the publication store.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        if (currentState is null)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.PublicationStoreFailed,
                "Publication store returned no current operator identity artifact state.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        long persistedRevision = currentState.Exists ? currentState.CurrentRevision : 0;
        if (persistedRevision != request.ExpectedCurrentRevision)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.RevisionConflict,
                "Persisted operator identity artifact revision does not match expectedCurrentRevision.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        OperatorIdentityArtifact? previousArtifact = null;
        if (currentState.Exists)
        {
            if (string.IsNullOrWhiteSpace(currentState.RawArtifactJson)
                || !OperatorIdentityArtifactJson.TryDeserialize(
                    currentState.RawArtifactJson,
                    out OperatorIdentityArtifact? parsedPrevious,
                    out _,
                    out _)
                || parsedPrevious is null)
            {
                return Refuse(
                    OperatorArtifactDiagnosticCode.ArtifactMalformed,
                    "Persisted operator identity artifact failed strict validation or revision-header verification.",
                    callerIdentity,
                    request.ExpectedCurrentRevision,
                    validated.Revision);
            }

            OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> previousValidation =
                OperatorIdentityArtifactValidator.ValidatePersistedPrevious(parsedPrevious, nowUtc);
            if (!previousValidation.Succeeded
                || previousValidation.Value!.Revision != currentState.CurrentRevision)
            {
                return Refuse(
                    OperatorArtifactDiagnosticCode.ArtifactMalformed,
                    "Persisted operator identity artifact failed strict validation or revision-header verification.",
                    callerIdentity,
                    request.ExpectedCurrentRevision,
                    validated.Revision);
            }

            previousArtifact = previousValidation.Value.Source;
            if (previousArtifact.PublishedAtUtc <= nowUtc && validated.PublishedAtUtc < previousArtifact.PublishedAtUtc)
            {
                return Refuse(
                    OperatorArtifactDiagnosticCode.InvalidArtifact,
                    "Candidate operator identity artifact publication timestamp must not precede the persisted revision.",
                    callerIdentity,
                    request.ExpectedCurrentRevision,
                    validated.Revision);
            }
        }

        DateTimeOffset preWriteNowUtc = _timeProvider.GetUtcNow();
        if (validated.ExpiresAtUtc <= preWriteNowUtc)
        {
            return Refuse(
                OperatorArtifactDiagnosticCode.ArtifactExpired,
                "Candidate operator identity artifact expired before publication commit.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        OperatorArtifactChangeSummary changeSummary = OperatorArtifactChangeSummary.Compute(
            previousArtifact,
            validated.Source);
        string serializedJson = OperatorIdentityArtifactJson.Serialize(validated.Source);

        OperatorArtifactStoreWriteResult? writeResult;
        try
        {
            writeResult = await _publicationStore
                .TryWriteAsync(
                    currentOptions.SecretStoreName,
                    currentOptions.ArtifactSecretKey,
                    persistedRevision,
                    validated.Revision,
                    serializedJson,
                    currentState.ConcurrencyToken,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _reader.InvalidateCache();
            throw;
        }
        catch (Exception)
        {
            _reader.InvalidateCache();
            return Refuse(
                OperatorArtifactDiagnosticCode.PublicationStoreFailed,
                "Failed to persist operator identity artifact revision in the publication store.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        if (writeResult is null)
        {
            _reader.InvalidateCache();
            return Refuse(
                OperatorArtifactDiagnosticCode.PublicationStoreFailed,
                "Publication store returned no write outcome for operator identity artifact revision.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        if (!writeResult.Succeeded)
        {
            if (writeResult.DiagnosticCode == OperatorArtifactDiagnosticCode.PublicationStoreFailed)
            {
                _reader.InvalidateCache();
            }

            return Refuse(
                writeResult.DiagnosticCode,
                writeResult.SanitizedMessage ?? "Operator identity artifact publication did not commit.",
                callerIdentity,
                request.ExpectedCurrentRevision,
                validated.Revision);
        }

        _reader.InvalidateCache();

        OperatorArtifactLogMessages.RevisionPublished(
            _logger,
            persistedRevision,
            validated.Revision,
            validated.PublishedAtUtc,
            validated.ExpiresAtUtc,
            callerIdentity.Issuer,
            callerIdentity.Subject,
            validated.Review.ChangeId,
            validated.Review.ApprovedBy,
            validated.Review.ApprovedAtUtc,
            validated.Review.Summary,
            changeSummary.AddedWorkloads,
            changeSummary.RemovedWorkloads,
            changeSummary.ModifiedWorkloads,
            changeSummary.AddedHumanOperators,
            changeSummary.RemovedHumanOperators,
            changeSummary.ModifiedHumanOperators,
            changeSummary.AddedChannelRoutes,
            changeSummary.RemovedChannelRoutes,
            changeSummary.ModifiedChannelRoutes);

        return OperatorArtifactPublishResult.Success(
            persistedRevision,
            validated.Revision,
            callerIdentity,
            validated.Review,
            changeSummary);
    }

    private async Task<OperatorPrincipalIdentity?> TryResolveAuthorizedWriterAsync(
        OperatorIdentityArtifactOptions options,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string>? secret;
        try
        {
            secret = await _daprClient
                .GetSecretAsync(
                    options.SecretStoreName,
                    options.WriterIdentitySecretKey,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            OperatorArtifactLogMessages.ArtifactReadFailed(
                _logger,
                options.SecretStoreName,
                options.WriterIdentitySecretKey,
                OperatorArtifactDiagnosticCode.OperatorWriterUnavailable);
            return null;
        }

        if (secret is null
            || !secret.TryGetValue(options.WriterIdentitySecretKey, out string? rawWriterJson)
            || !OperatorIdentityArtifactJson.TryDeserializeWriterConfig(rawWriterJson, out OperatorArtifactWriterConfig? writerConfig)
            || !OperatorIdentityArtifactValidator.IsValidWriterConfig(writerConfig))
        {
            OperatorArtifactLogMessages.ArtifactValidationFailed(
                _logger,
                options.SecretStoreName,
                options.WriterIdentitySecretKey,
                OperatorArtifactDiagnosticCode.OperatorWriterUnavailable);
            return null;
        }

        return writerConfig!.ToPrincipalIdentity();
    }

    private OperatorArtifactPublishResult Refuse(
        OperatorArtifactDiagnosticCode diagnosticCode,
        string sanitizedMessage,
        OperatorPrincipalIdentity? callerIdentity,
        long expectedCurrentRevision,
        long requestedRevision)
    {
        OperatorArtifactLogMessages.PublishRefused(
            _logger,
            diagnosticCode,
            callerIdentity?.Issuer ?? UnavailableIdentityMarker,
            callerIdentity?.Subject ?? UnavailableIdentityMarker,
            expectedCurrentRevision,
            requestedRevision);
        return OperatorArtifactPublishResult.Failure(diagnosticCode, sanitizedMessage);
    }
}
