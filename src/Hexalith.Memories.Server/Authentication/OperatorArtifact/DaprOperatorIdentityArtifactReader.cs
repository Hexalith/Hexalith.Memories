// <copyright file="DaprOperatorIdentityArtifactReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

using Dapr.Client;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Reads the serialized AD-5 operator identity artifact exclusively via
/// <see cref="DaprClient.GetSecretAsync(string, string, IReadOnlyDictionary{string, string}, CancellationToken)"/>,
/// validates every load strictly, enforces the 60-second <see cref="TimeProvider"/> freshness window,
/// and fails closed with cache eviction on reload or validation errors.
/// </summary>
public sealed class DaprOperatorIdentityArtifactReader : IOperatorIdentityArtifactReader, IDisposable
{
    private const int MaxInvalidationRetries = 3;

    private readonly DaprClient _daprClient;
    private readonly IOptions<OperatorIdentityArtifactOptions> _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DaprOperatorIdentityArtifactReader> _logger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly Lock _cacheGate = new();

    private ValidatedOperatorIdentityArtifact? _cachedArtifact;
    private DateTimeOffset _cachedLoadedAtUtc;
    private long _cacheGeneration;
    private bool _disposed;
    private int _activeLockUsers;

    /// <summary>Initializes a new instance of the <see cref="DaprOperatorIdentityArtifactReader"/> class.</summary>
    /// <param name="daprClient">The Dapr client used to read secrets from the AD-15 operator secret store.</param>
    /// <param name="options">Options naming the secret store and artifact secret key.</param>
    /// <param name="timeProvider">The time provider used to enforce 60-second freshness and expiration checks.</param>
    /// <param name="logger">The structured logger for sanitized failure diagnostics.</param>
    public DaprOperatorIdentityArtifactReader(
        DaprClient daprClient,
        IOptions<OperatorIdentityArtifactOptions> options,
        TimeProvider timeProvider,
        ILogger<DaprOperatorIdentityArtifactReader> logger)
    {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ValidateOperatorIdentityArtifactOptions.ValidateOrThrow(options.Value);

        _daprClient = daprClient;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>> GetCurrentAsync(
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        if (TryGetFreshCached(nowUtc, out ValidatedOperatorIdentityArtifact? fresh))
        {
            return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Success(fresh!);
        }

        lock (_cacheGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _activeLockUsers++;
        }

        bool lockAcquired = false;
        try
        {
            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            lockAcquired = true;

            for (int attempt = 0; attempt < MaxInvalidationRetries; attempt++)
            {
                nowUtc = _timeProvider.GetUtcNow();
                if (TryGetFreshCached(nowUtc, out fresh))
                {
                    return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Success(fresh!);
                }

                bool hadStaleOrExpiredCache;
                long capturedGeneration;
                lock (_cacheGate)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    hadStaleOrExpiredCache = _cachedArtifact is not null;
                    capturedGeneration = _cacheGeneration;
                    _cachedArtifact = null;
                    _cachedLoadedAtUtc = default;
                }

                OperatorIdentityArtifactOptions currentOptions = _options.Value;
                TimeSpan maxFreshnessWindow = TimeSpan.FromSeconds(OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds);
                DateTimeOffset fetchStartedUtc = _timeProvider.GetUtcNow();
                Dictionary<string, string>? secret;
                using var fetchTimeoutCts = new CancellationTokenSource(maxFreshnessWindow, _timeProvider);
                using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, fetchTimeoutCts.Token);
                try
                {
                    secret = await _daprClient
                        .GetSecretAsync(
                            currentOptions.SecretStoreName,
                            currentOptions.ArtifactSecretKey,
                            cancellationToken: linkedCts.Token)
                        .ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    bool timedOutByFreshnessCap = fetchTimeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested;
                    OperatorArtifactDiagnosticCode failureCode = timedOutByFreshnessCap || hadStaleOrExpiredCache
                        ? OperatorArtifactDiagnosticCode.ArtifactStale
                        : OperatorArtifactDiagnosticCode.ArtifactUnavailable;
                    string failureMessage = timedOutByFreshnessCap
                        ? "Operator identity artifact secret-store fetch exceeded the 60-second revocation freshness bound."
                        : hadStaleOrExpiredCache
                            ? "Cached operator identity artifact exceeded freshness bounds and reload from the operator secret store failed."
                            : "Operator identity artifact could not be read from the operator secret store.";
                    OperatorArtifactLogMessages.ArtifactReadFailed(
                        _logger,
                        currentOptions.SecretStoreName,
                        currentOptions.ArtifactSecretKey,
                        failureCode);
                    return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(failureCode, failureMessage);
                }

                if (secret is null
                    || !secret.TryGetValue(currentOptions.ArtifactSecretKey, out string? rawJson)
                    || string.IsNullOrWhiteSpace(rawJson))
                {
                    OperatorArtifactDiagnosticCode failureCode = hadStaleOrExpiredCache
                        ? OperatorArtifactDiagnosticCode.ArtifactStale
                        : OperatorArtifactDiagnosticCode.ArtifactUnavailable;
                    string failureMessage = hadStaleOrExpiredCache
                        ? "Cached operator identity artifact exceeded freshness bounds and reload returned no artifact payload."
                        : "Operator identity artifact secret key was absent or empty in the operator secret store.";
                    OperatorArtifactLogMessages.ArtifactReadFailed(
                        _logger,
                        currentOptions.SecretStoreName,
                        currentOptions.ArtifactSecretKey,
                        failureCode);
                    return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(failureCode, failureMessage);
                }

                DateTimeOffset fetchCompletedUtc = _timeProvider.GetUtcNow();
                if (fetchCompletedUtc < fetchStartedUtc)
                {
                    OperatorArtifactLogMessages.ArtifactValidationFailed(
                        _logger,
                        currentOptions.SecretStoreName,
                        currentOptions.ArtifactSecretKey,
                        OperatorArtifactDiagnosticCode.ArtifactNotYetValid);
                    return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(
                        OperatorArtifactDiagnosticCode.ArtifactNotYetValid,
                        "System clock regressed while loading the operator identity artifact.");
                }

                if (fetchCompletedUtc - fetchStartedUtc >= maxFreshnessWindow)
                {
                    OperatorArtifactLogMessages.ArtifactReadFailed(
                        _logger,
                        currentOptions.SecretStoreName,
                        currentOptions.ArtifactSecretKey,
                        OperatorArtifactDiagnosticCode.ArtifactStale);
                    return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(
                        OperatorArtifactDiagnosticCode.ArtifactStale,
                        "Operator identity artifact secret-store fetch exceeded the 60-second revocation freshness bound.");
                }

                OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> validationResult =
                    OperatorIdentityArtifactValidator.ParseAndValidate(rawJson, fetchCompletedUtc, fetchStartedUtc);
                if (!validationResult.Succeeded)
                {
                    OperatorArtifactLogMessages.ArtifactValidationFailed(
                        _logger,
                        currentOptions.SecretStoreName,
                        currentOptions.ArtifactSecretKey,
                        validationResult.DiagnosticCode);
                    return validationResult;
                }

                bool invalidatedDuringFetch;
                lock (_cacheGate)
                {
                    if (_cacheGeneration == capturedGeneration && !_disposed)
                    {
                        _cachedArtifact = validationResult.Value;
                        _cachedLoadedAtUtc = fetchStartedUtc;
                        invalidatedDuringFetch = false;
                    }
                    else
                    {
                        invalidatedDuringFetch = true;
                    }
                }

                if (!invalidatedDuringFetch)
                {
                    return validationResult;
                }

                cancellationToken.ThrowIfCancellationRequested();
            }

            OperatorIdentityArtifactOptions finalOptions = _options.Value;
            OperatorArtifactLogMessages.ArtifactReadFailed(
                _logger,
                finalOptions.SecretStoreName,
                finalOptions.ArtifactSecretKey,
                OperatorArtifactDiagnosticCode.ArtifactStale);
            return OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact>.Failure(
                OperatorArtifactDiagnosticCode.ArtifactStale,
                "Operator identity artifact was invalidated repeatedly while loading.");
        }
        finally
        {
            if (lockAcquired)
            {
                _refreshLock.Release();
            }

            bool shouldDisposeLock;
            lock (_cacheGate)
            {
                _activeLockUsers--;
                shouldDisposeLock = _disposed && _activeLockUsers == 0;
            }

            if (shouldDisposeLock)
            {
                _refreshLock.Dispose();
            }
        }
    }

    /// <inheritdoc />
    public void InvalidateCache()
    {
        lock (_cacheGate)
        {
            _cacheGeneration++;
            _cachedArtifact = null;
            _cachedLoadedAtUtc = default;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        bool shouldDisposeLock;
        lock (_cacheGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cacheGeneration++;
            _cachedArtifact = null;
            _cachedLoadedAtUtc = default;
            shouldDisposeLock = _activeLockUsers == 0;
        }

        if (shouldDisposeLock)
        {
            _refreshLock.Dispose();
        }
    }

    private bool TryGetFreshCached(DateTimeOffset nowUtc, out ValidatedOperatorIdentityArtifact? artifact)
    {
        lock (_cacheGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            artifact = _cachedArtifact;
            if (artifact is null)
            {
                return false;
            }

            if (_cachedLoadedAtUtc > nowUtc)
            {
                artifact = null;
                return false;
            }

            TimeSpan age = nowUtc - _cachedLoadedAtUtc;
            if (age >= TimeSpan.FromSeconds(artifact.RevocationMaxAgeSeconds))
            {
                artifact = null;
                return false;
            }

            if (artifact.PublishedAtUtc > nowUtc || artifact.ExpiresAtUtc <= nowUtc)
            {
                artifact = null;
                return false;
            }

            return true;
        }
    }
}
