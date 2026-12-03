// <copyright file="EmbeddingOidcUnauthorizedCircuit.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;

/// <summary>Per-server cooldown for repeated Ollama gateway authentication rejection.</summary>
/// <param name="timeProvider">The monotonic clock for measuring elapsed cooldown time.</param>
internal sealed class EmbeddingOidcUnauthorizedCircuit(TimeProvider timeProvider)
{
    /// <summary>The maximum number of scopes retained in memory.</summary>
    internal const int MaximumScopes = 4096;

    /// <summary>The minimum time between recovery probes after an authentication rejection.</summary>
    internal static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan IdleRetention = TimeSpan.FromMinutes(10);

    private readonly object _gate = new();
    private readonly Dictionary<string, (long Generation, int Active, long? OpenedAt, bool Probing)> _scopes = new(StringComparer.Ordinal);
    private long _nextGeneration;

    /// <summary>Admits a closed-circuit request or the sole recovery probe for an elapsed cooldown.</summary>
    /// <param name="tenantId">The requesting tenant.</param>
    /// <param name="config">The gateway and credential configuration, without credential values.</param>
    /// <returns>The scoped admission, or <c>null</c> for an untracked scope when the circuit is full.</returns>
    internal (string Scope, long Generation, bool IsProbe)? Begin(string tenantId, TenantEmbeddingConfig config)
    {
        string scope = Fingerprint(tenantId, config);
        lock (_gate)
        {
            if (!_scopes.TryGetValue(scope, out var state))
            {
                if (_scopes.Count == MaximumScopes)
                {
                    RemoveIdleFailure();
                    if (_scopes.Count == MaximumScopes)
                    {
                        return null;
                    }
                }

                state.Generation = ++_nextGeneration;
            }

            if (state.OpenedAt is long openedAt)
            {
                if (state.Probing || timeProvider.GetElapsedTime(openedAt) < Cooldown)
                {
                    throw new EmbeddingApiException(
                        (int)HttpStatusCode.Unauthorized,
                        "Ollama OIDC authentication is temporarily paused following authentication rejection.",
                        tenantId);
                }

                state.Probing = true;
            }

            state.Active++;
            _scopes[scope] = state;
            return (scope, state.Generation, state.Probing);
        }
    }

    /// <summary>Records an OIDC rejection or settles the owned recovery probe once per admitted request.</summary>
    /// <param name="scope">The opaque circuit scope returned by <see cref="Begin"/>.</param>
    /// <param name="generation">The scope generation returned by <see cref="Begin"/>.</param>
    /// <param name="isProbe">Whether this attempt owns the recovery probe.</param>
    /// <param name="authenticationRejected">Whether the token endpoint returned 401 or both gateway attempts returned 401.</param>
    /// <param name="parsed">Whether the gateway result parsed successfully.</param>
    internal void Finish(string scope, long generation, bool isProbe, bool authenticationRejected, bool parsed)
    {
        lock (_gate)
        {
            var state = _scopes[scope];
            state.Active--;
            if (state.Generation == generation)
            {
                if (isProbe)
                {
                    state.Probing = false;
                }

                if (authenticationRejected)
                {
                    state.OpenedAt = timeProvider.GetTimestamp();
                    state.Generation = ++_nextGeneration;
                }
                else if (isProbe && parsed)
                {
                    state.OpenedAt = null;
                    state.Generation = ++_nextGeneration;
                }
            }

            // Invalidated attempts still release their slot, but neither a stale success nor
            // a stale rejection can change the recovered or later open state.
            if (state.Active == 0 && !state.OpenedAt.HasValue)
            {
                _ = _scopes.Remove(scope);
            }
            else
            {
                _scopes[scope] = state;
            }
        }
    }

    private void RemoveIdleFailure()
    {
        foreach (var pair in _scopes)
        {
            // Never evict a scope with an admitted attempt or truncate a live cooldown.
            if (pair.Value.Active == 0
                && pair.Value.OpenedAt is long openedAt
                && timeProvider.GetElapsedTime(openedAt) >= IdleRetention)
            {
                _ = _scopes.Remove(pair.Key);
                return;
            }
        }
    }

    private static string Fingerprint(string tenantId, TenantEmbeddingConfig config)
    {
        // Include only routing and credential-reference configuration, not the fetched secret,
        // bearer token, text, or response. A digest also avoids storing URL fields in plain text.
        string?[] fields =
        [
            tenantId,
            OllamaEmbeddingProvider.BuildEndpointUri(config).AbsoluteUri,
            config.ApiSecretKeyName,
            new Uri(config.OidcTokenEndpoint!, UriKind.Absolute).GetComponents(
                UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped),
            config.OidcClientId?.Trim(),
            config.OidcScope?.Trim() ?? string.Empty,
        ];
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fields)));
    }
}
