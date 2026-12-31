// <copyright file="GenerateEmbeddingActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Ingestion;

using Hexalith.Memories.Server.Activities;

using System.Collections.Concurrent;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Migration;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Telemetry;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using StackExchange.Redis;

/// <summary>DAPR Workflow activity that generates embeddings via configurable provider API with per-tenant rate limiting.</summary>
public sealed class GenerateEmbeddingActivity : WorkflowTraceLinkedActivity<EmbeddingInput, EmbeddingResult>
{
    private static readonly ConcurrentDictionary<string, DateTimeOffset> RetryTrackingKeys = new(StringComparer.Ordinal);
    private static readonly TimeSpan RetryTrackingTtl = TimeSpan.FromHours(1);

    private const int JitterMaxExclusiveMilliseconds = 500;

    private readonly IActorProxyFactory _actorProxyFactory;
    private readonly EmbeddingClient _embeddingClient;
    private readonly IJitterSource _jitterSource;
    private readonly ILogger<GenerateEmbeddingActivity> _logger;
    private readonly IConnectionMultiplexer _redis;
    private readonly ITenantEmbeddingConfigProvider _tenantEmbeddingConfigProvider;
    private readonly IOptionsMonitor<NaturalLanguageDescriptionOptions>? _naturalLanguageOptions;

    /// <summary>Initializes a new instance of the <see cref="GenerateEmbeddingActivity"/> class.</summary>
    /// <param name="embeddingClient">The embedding client for provider API calls.</param>
    /// <param name="actorProxyFactory">The factory for creating DAPR actor proxies.</param>
    /// <param name="jitterSource">Jitter source providing the pre-call retry delay (Story 6.2).</param>
    /// <param name="logger">Logger for structured rate-limit events (6201-6203).</param>
    /// <param name="redis">The keyed Redis connection that stores the tenant-scoped migration marker. It is required so the migration write guard always runs.</param>
    /// <param name="tenantEmbeddingConfigProvider">The cached tenant embedding configuration provider.</param>
    public GenerateEmbeddingActivity(
        EmbeddingClient embeddingClient,
        IActorProxyFactory actorProxyFactory,
        IJitterSource jitterSource,
        ILogger<GenerateEmbeddingActivity> logger,
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ITenantEmbeddingConfigProvider? tenantEmbeddingConfigProvider = null)
        : this(embeddingClient, actorProxyFactory, jitterSource, logger, redis, tenantEmbeddingConfigProvider, null)
    {
    }

    /// <summary>Initializes an embedding activity that can classify permits when retry admission is enabled.</summary>
    /// <param name="embeddingClient">The embedding client.</param>
    /// <param name="actorProxyFactory">The factory for tenant rate-limit proxies.</param>
    /// <param name="jitterSource">The source of provider retry jitter.</param>
    /// <param name="logger">The rate-limit logger.</param>
    /// <param name="redis">The Redis connection for migration write guards.</param>
    /// <param name="tenantEmbeddingConfigProvider">The cached tenant embedding configuration.</param>
    /// <param name="naturalLanguageOptions">The options that enable classified retry admission.</param>
    public GenerateEmbeddingActivity(
        EmbeddingClient embeddingClient,
        IActorProxyFactory actorProxyFactory,
        IJitterSource jitterSource,
        ILogger<GenerateEmbeddingActivity> logger,
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ITenantEmbeddingConfigProvider? tenantEmbeddingConfigProvider,
        IOptionsMonitor<NaturalLanguageDescriptionOptions>? naturalLanguageOptions)
    {
        ArgumentNullException.ThrowIfNull(embeddingClient);
        ArgumentNullException.ThrowIfNull(actorProxyFactory);
        ArgumentNullException.ThrowIfNull(jitterSource);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(redis);
        _embeddingClient = embeddingClient;
        _actorProxyFactory = actorProxyFactory;
        _jitterSource = jitterSource;
        _logger = logger;
        _redis = redis;
        _naturalLanguageOptions = naturalLanguageOptions;
        _tenantEmbeddingConfigProvider = tenantEmbeddingConfigProvider
            ?? new TenantEmbeddingConfigProvider(
                actorProxyFactory,
                Options.Create(new TenantEmbeddingConfigCacheOptions()),
                TimeProvider.System);
    }

    /// <inheritdoc/>
    protected override Task<EmbeddingResult> RunActivityAsync(WorkflowActivityContext context, EmbeddingInput input)
        => GenerateAsync(context, input, isRetry: false);

    /// <summary>Runs a queued retry without serializing its origin or losing linked trace instrumentation.</summary>
    internal Task<EmbeddingResult> RunRetryAsync(WorkflowActivityContext context, EmbeddingInput input)
        => RunLinkedAsync(input, () => GenerateAsync(context, input, isRetry: true));

    private async Task<EmbeddingResult> GenerateAsync(
        WorkflowActivityContext context,
        EmbeddingInput input,
        bool isRetry)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.ContentText);

        TenantEmbeddingConfig config = await _tenantEmbeddingConfigProvider
            .GetAsync(input.TenantId, ActivityAuthority.Token)
            .ConfigureAwait(false);

        EmbeddingMigrationMarker? marker = await EmbeddingMigrationMarkerReader
            .ReadActiveMarkerAsync(_redis, input.TenantId, ActivityAuthority.Token)
            .ConfigureAwait(false);
        EmbeddingMigrationMarkerReader.EnsureWriteMatchesMarker(
            marker,
            config.Provider,
            config.Model,
            config.Dimensions);

        await _embeddingClient
            .PrimeApiKeyAsync(input.TenantId, config, ActivityAuthority.Token)
            .ConfigureAwait(false);

        IEmbeddingRateLimiterActor rateLimiter = _actorProxyFactory
            .CreateActorProxy<IEmbeddingRateLimiterActor>(
                new ActorId(input.TenantId),
                nameof(EmbeddingRateLimiterActor));

        // Retry jitter must occur before taking a provider permit; a permit acquired before a wait
        // does not allow starting a call during a newly recorded cooldown.
        if (ShouldApplyRetryJitter(context))
        {
            int jitterMs = _jitterSource.NextMilliseconds(JitterMaxExclusiveMilliseconds);
            if (jitterMs > 0)
            {
                await Task.Delay(jitterMs, ActivityAuthority.Token).ConfigureAwait(false);
            }
        }

        ActivityAuthority.Checkpoint();
        bool allowed = await ConsumePermitAsync(rateLimiter, config.RateLimitPerMinute, isRetry).ConfigureAwait(false);
        if (!allowed)
        {
            RateLimitingLog.LogRateLimitExceededLocally(_logger, input.TenantId);
            RateLimitState? state = await rateLimiter.GetStateAsync().ConfigureAwait(false);
            if (state?.ProviderNotBeforeUtc is { } notBefore && notBefore > TimeProvider.System.GetUtcNow())
            {
                throw new EmbeddingRateLimitException(input.TenantId, notBefore);
            }

            throw new EmbeddingRateLimitException(input.TenantId);
        }

        // Story 9.2 Task 3.3 / Risk #6: partition embedding API volume by content kind so operators can
        // see the raw-payload / NL-description 2:1 split under dual-embedding.
        string contentKindTag = input.ContentKind == EmbeddingContentKind.NaturalLanguageDescription
            ? "naturalLanguageDescription"
            : "payload";
        MemoriesMeter.EmbeddingApiCalls.Add(
            1,
            new KeyValuePair<string, object?>("tenant_id", input.TenantId),
            new KeyValuePair<string, object?>("content_kind", contentKindTag));

        try
        {
            float[] vector = await _embeddingClient
                .GenerateAsync(input.ContentText, input.TenantId, config, ActivityAuthority.Token)
                .ConfigureAwait(false);

            ClearRetryTracking(context);

            return new EmbeddingResult(vector, EmbeddingProviderIdentifier.Format(config.Provider, config.Model), config.Dimensions)
            {
                Model = config.Model,
            };
        }
        catch (EmbeddingRateLimitException ex)
        {
            if (ex.CooldownObservedByActor)
            {
                if (ex.RetryAfterSeconds is { } observedSeconds)
                {
                    RateLimitingLog.LogProviderRateLimitReceived(_logger, input.TenantId, EmbeddingRateLimitRetryAfter.NormalizeSeconds(observedSeconds));
                }

                throw;
            }

            if (ex.NotBeforeUtc is { } providerDeadline)
            {
                RateLimitingLog.LogProviderRateLimitReceived(_logger, input.TenantId, EmbeddingRateLimitRetryAfter.NormalizeSeconds(ex.RetryAfterSeconds));
                ActivityAuthority.Checkpoint();
                DateTimeOffset effective = await rateLimiter.ReportProviderRateLimitedAsync(providerDeadline).ConfigureAwait(false);
                throw new EmbeddingRateLimitException(input.TenantId, effective);
            }

            int retryAfter = EmbeddingRateLimitRetryAfter.NormalizeSeconds(ex.RetryAfterSeconds);
            RateLimitingLog.LogProviderRateLimitReceived(_logger, input.TenantId, retryAfter);
            ActivityAuthority.Checkpoint();
            await rateLimiter.ReportRateLimitedAsync(retryAfter).ConfigureAwait(false);
            throw new EmbeddingRateLimitException(input.TenantId, retryAfter);
        }
    }

    private Task<bool> ConsumePermitAsync(IEmbeddingRateLimiterActor rateLimiter, int ceiling, bool isRetry)
    {
        if (_naturalLanguageOptions?.CurrentValue.RetryBackpressureEnabled != true)
        {
            return rateLimiter.TryConsumeWithCeilingAsync(ceiling);
        }

        return isRetry
            ? rateLimiter.TryConsumeRetryWithCeilingAsync(ceiling)
            : rateLimiter.TryConsumeLiveWithCeilingAsync(ceiling);
    }

    private static void ClearRetryTracking(WorkflowActivityContext context)
    {
        string? trackingKey = GetRetryTrackingKey(context);
        if (!string.IsNullOrWhiteSpace(trackingKey))
        {
            RetryTrackingKeys.TryRemove(trackingKey, out _);
        }
    }

    private static string? GetRetryTrackingKey(WorkflowActivityContext context)
        => !string.IsNullOrWhiteSpace(context.InstanceId)
            ? context.InstanceId
            : !string.IsNullOrWhiteSpace(context.TaskExecutionKey)
                ? context.TaskExecutionKey
                : null;

    private static bool ShouldApplyRetryJitter(WorkflowActivityContext context)
    {
        CleanupExpiredRetryTrackingEntries();

        string? trackingKey = GetRetryTrackingKey(context);
        if (string.IsNullOrWhiteSpace(trackingKey))
        {
            return false;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        bool isRetryAttempt = !RetryTrackingKeys.TryAdd(trackingKey, now);
        RetryTrackingKeys[trackingKey] = now;
        return isRetryAttempt;
    }

    private static void CleanupExpiredRetryTrackingEntries()
    {
        DateTimeOffset cutoff = DateTimeOffset.UtcNow - RetryTrackingTtl;
        foreach ((string trackingKey, DateTimeOffset seenAt) in RetryTrackingKeys)
        {
            if (seenAt < cutoff)
            {
                RetryTrackingKeys.TryRemove(trackingKey, out _);
            }
        }
    }
}
