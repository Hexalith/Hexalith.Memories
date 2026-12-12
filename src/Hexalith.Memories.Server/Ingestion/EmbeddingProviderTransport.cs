// <copyright file="EmbeddingProviderTransport.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Net;
using System.Net.Http.Headers;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;

/// <summary>Shared HTTP transport, auth-retry, rate-limit, and redaction pipeline used by every embedding provider
/// strategy. Providers build requests and parse responses; this type owns the send/read wrapping, the single 401/403
/// credential-refresh retry, 429 rate-limit mapping, Retry-After parsing, and error-body redaction so none of that is
/// duplicated per provider (Story 23.9, AC4).</summary>
internal sealed class EmbeddingProviderTransport
{
    private const string HttpClientName = "EmbeddingClient";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly EmbeddingOidcUnauthorizedCircuit _oidcUnauthorizedCircuit;
    private readonly TimeProvider _clock;
    private readonly IActorProxyFactory? _actorProxyFactory;

    /// <summary>Initializes a new instance of the <see cref="EmbeddingProviderTransport"/> class.</summary>
    /// <param name="httpClientFactory">The HTTP client factory for creating the named embedding HTTP client.</param>
    /// <param name="timeProvider">The clock for measuring the OIDC authentication cooldown.</param>
    /// <param name="actorProxyFactory">The configured Dapr provider cooldown owner.</param>
    public EmbeddingProviderTransport(IHttpClientFactory httpClientFactory, TimeProvider? timeProvider = null, IActorProxyFactory? actorProxyFactory = null)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        _httpClientFactory = httpClientFactory;
        _clock = timeProvider ?? TimeProvider.System;
        _oidcUnauthorizedCircuit = new(_clock);
        _actorProxyFactory = actorProxyFactory;
    }

    /// <summary>Executes a single or batch embedding exchange for the supplied provider: authenticate, send, retry once on
    /// 401/403 with refreshed credentials, map 429 to <see cref="EmbeddingRateLimitException"/>, redact error bodies, and
    /// parse the successful response into ordered vectors.</summary>
    /// <param name="provider">The provider strategy.</param>
    /// <param name="texts">The ordered input texts.</param>
    /// <param name="tenantId">The tenant identifier for error context.</param>
    /// <param name="config">The tenant embedding configuration.</param>
    /// <param name="batch">Whether the provider batch request/response shape is used.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The ordered embedding vectors.</returns>
    public async Task<IReadOnlyList<float[]>> ExecuteAsync(
        IEmbeddingProvider provider,
        IReadOnlyList<string> texts,
        string tenantId,
        TenantEmbeddingConfig config,
        bool batch,
        CancellationToken ct)
    {
        IEmbeddingRateLimiterActor? cooldown = _actorProxyFactory?.CreateActorProxy<IEmbeddingRateLimiterActor>(
            new ActorId(tenantId), nameof(EmbeddingRateLimiterActor));
        (string Scope, long Generation, bool IsProbe)? attempt = null;
        if (provider is OllamaEmbeddingProvider
            && string.Equals(config.AuthMode, EmbeddingProviderDefaults.OidcClientCredentialsAuthMode, StringComparison.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            attempt = _oidcUnauthorizedCircuit.Begin(tenantId, config);
        }

        bool authenticationRejected = false;
        bool parsed = false;
        HttpResponseMessage? response = null;
        try
        {
            List<string?> sensitiveValues = [];
            EmbeddingProviderCredentials credentials = await provider
                .AuthenticateAsync(tenantId, config, ct)
                .ConfigureAwait(false);
            sensitiveValues.AddRange(credentials.SensitiveValues);

            HttpClient httpClient = _httpClientFactory.CreateClient(HttpClientName);
            await EnsureProviderAvailableAsync(cooldown, tenantId, ct).ConfigureAwait(false);
            response = await SendAsync(httpClient, provider, texts, config, credentials, batch, tenantId, ct).ConfigureAwait(false);
            HttpStatusCode initialStatus = response.StatusCode;
            if (initialStatus is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                response.Dispose();
                credentials = await provider.RefreshCredentialsAsync(tenantId, config, ct).ConfigureAwait(false);
                sensitiveValues.AddRange(credentials.SensitiveValues);
                await EnsureProviderAvailableAsync(cooldown, tenantId, ct).ConfigureAwait(false);
                response = await SendAsync(httpClient, provider, texts, config, credentials, batch, tenantId, ct).ConfigureAwait(false);
            }

            authenticationRejected = initialStatus == HttpStatusCode.Unauthorized && response.StatusCode == HttpStatusCode.Unauthorized;

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                DateTimeOffset deadline = GetRetryDeadline(response.Headers.RetryAfter, _clock.GetUtcNow());
                if (cooldown is not null)
                {
                    // Once the provider responds, record its deadline even if the initiating HTTP request is cancelled.
                    deadline = await cooldown.ReportProviderRateLimitedAsync(deadline).ConfigureAwait(false);
                }

                throw new EmbeddingRateLimitException(tenantId, deadline)
                {
                    RetryAfterSeconds = ParseRetryAfterSeconds(response.Headers.RetryAfter),
                    CooldownObservedByActor = cooldown is not null,
                };
            }

            string responseBody = await ReadResponseBodyAsync(response, provider.DisplayName, tenantId, ct).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                throw new EmbeddingApiException(
                    (int)response.StatusCode,
                    EmbeddingResponseSanitizer.Redact(responseBody, sensitiveValues, texts),
                    tenantId);
            }

            IReadOnlyList<float[]> result = provider.ParseResponse(responseBody, texts.Count, config.Dimensions, tenantId, batch);
            parsed = true;
            return result;
        }
        catch (EmbeddingApiException exception) when (attempt is not null
            && exception.InnerException is OidcTokenAcquisitionException { StatusCode: HttpStatusCode.Unauthorized })
        {
            // A typed IdP rejection identifies invalid credentials without a second token call.
            // Preserve the original wrapped exception for the request that observed it.
            authenticationRejected = true;
            throw;
        }
        finally
        {
            try
            {
                response?.Dispose();
            }
            finally
            {
                if (attempt is { } admission)
                {
                    _oidcUnauthorizedCircuit.Finish(admission.Scope, admission.Generation, admission.IsProbe, authenticationRejected, parsed);
                }
            }
        }
    }

    private async Task EnsureProviderAvailableAsync(IEmbeddingRateLimiterActor? cooldown, string tenantId, CancellationToken token)
    {
        if (cooldown is not null)
        {
            RateLimitState? state = await cooldown.GetStateAsync().WaitAsync(token).ConfigureAwait(false);
            if (state?.ProviderNotBeforeUtc is { } deadline && deadline > _clock.GetUtcNow())
            {
                throw new EmbeddingRateLimitException(tenantId, deadline) { CooldownObservedByActor = true };
            }
        }
    }

    /// <summary>Parses the <c>Retry-After</c> header per RFC 9110 §10.2.3 — either a delta-seconds value or an HTTP-date.
    /// Returns <c>0</c> when the header is absent, malformed, or points at a past date, so the caller can fall back to its
    /// own default. Positive results are clamped to <c>[1, 3600]</c>.</summary>
    /// <param name="header">The parsed Retry-After header value, or <c>null</c>.</param>
    /// <returns>The retry delay in seconds.</returns>
    internal static int ParseRetryAfterSeconds(RetryConditionHeaderValue? header)
    {
        if (header is null)
        {
            return 0;
        }

        if (header.Delta.HasValue)
        {
            double seconds = header.Delta.Value.TotalSeconds;
            return seconds > 0
                ? (int)Math.Clamp(seconds, 1, 3600)
                : 0;
        }

        if (header.Date.HasValue)
        {
            double seconds = (header.Date.Value - DateTimeOffset.UtcNow).TotalSeconds;
            return seconds > 0 ? (int)Math.Clamp(seconds, 1, 3600) : 0;
        }

        return 0;
    }

    /// <summary>Resolves the provider deadline without truncating HTTP-date or delta-seconds values.</summary>
    internal static DateTimeOffset GetRetryDeadline(RetryConditionHeaderValue? header, DateTimeOffset receivedAt)
    {
        if (header?.Date is { } date)
        {
            return date.ToUniversalTime();
        }

        TimeSpan delay = header?.Delta ?? TimeSpan.FromSeconds(EmbeddingRateLimitRetryAfter.DefaultSeconds);
        return delay >= DateTimeOffset.MaxValue - receivedAt ? DateTimeOffset.MaxValue : receivedAt + delay;
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient httpClient,
        IEmbeddingProvider provider,
        IReadOnlyList<string> texts,
        TenantEmbeddingConfig config,
        EmbeddingProviderCredentials credentials,
        bool batch,
        string tenantId,
        CancellationToken ct)
    {
        // Provider request construction (including provider-specific argument validation) happens outside the transport
        // try/catch so its exceptions are not misreported as network failures.
        using HttpRequestMessage request = provider.BuildRequest(texts, config, credentials, batch);

        try
        {
            return await httpClient.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Caller cancellation must surface as OperationCanceledException, not a wrapped transport failure
            // (Story 14.3 Task 5 Implementation Guardrails).
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new EmbeddingApiException(
                $"{provider.DisplayName} embedding provider transport error while sending request.",
                tenantId,
                ex);
        }
        catch (TaskCanceledException ex)
        {
            // Not caused by caller cancellation (handled above) — therefore HttpClient.Timeout.
            throw new EmbeddingApiException(
                $"{provider.DisplayName} embedding provider request timed out.",
                tenantId,
                ex);
        }
        catch (IOException ex)
        {
            throw new EmbeddingApiException(
                $"{provider.DisplayName} embedding provider IO error while sending request.",
                tenantId,
                ex);
        }
    }

    private static async Task<string> ReadResponseBodyAsync(
        HttpResponseMessage response,
        string providerDisplayName,
        string tenantId,
        CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new EmbeddingApiException(
                $"{providerDisplayName} embedding provider transport error while reading response.",
                tenantId,
                ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new EmbeddingApiException(
                $"{providerDisplayName} embedding provider response read timed out.",
                tenantId,
                ex);
        }
        catch (IOException ex)
        {
            throw new EmbeddingApiException(
                $"{providerDisplayName} embedding provider IO error while reading response.",
                tenantId,
                ex);
        }
    }
}
