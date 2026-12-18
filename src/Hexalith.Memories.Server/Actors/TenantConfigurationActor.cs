// <copyright file="TenantConfigurationActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using System.Text.Json;

using Dapr.Actors.Runtime;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Migration;
using Hexalith.Memories.Server.Serialization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>DAPR Actor that stores per-tenant embedding provider configuration. Actor ID = tenant ID.</summary>
internal sealed class TenantConfigurationActor : Actor, ITenantConfigurationActor, IEmbeddingMigrationConfigurationActor
{
    private const string StateName = "embeddingConfig";
    private const string FusionWeightsStateName = "fusionWeights";

    private readonly ILogger<TenantConfigurationActor> _logger;
    private readonly IConnectionMultiplexer? _migrationRedis;
    private readonly Action<TenantEmbeddingConfig> _validateEmbeddingConfig;
    private readonly CommittedTenantAdmissionReader? _tenantReader;

    /// <summary>Initializes a new instance of the <see cref="TenantConfigurationActor"/> class.</summary>
    /// <param name="host">The actor host provided by the DAPR runtime.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="migrationRedis">The tenant migration marker connection.</param>
    /// <param name="tenantReader">The verified tenant lifecycle reader.</param>
    public TenantConfigurationActor(
        ActorHost host,
        ILogger<TenantConfigurationActor> logger,
        [FromKeyedServices("redis")] IConnectionMultiplexer? migrationRedis = null,
        CommittedTenantAdmissionReader? tenantReader = null)
        : this(host, logger, migrationRedis, EmbeddingProviderDefaults.Validate, tenantReader)
    {
    }

    /// <summary>Initializes an actor with an explicit validator for ordinary configuration reads and replacements.</summary>
    /// <param name="host">The actor host provided by the DAPR runtime.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="migrationRedis">The tenant migration marker connection.</param>
    /// <param name="validateEmbeddingConfig">The validator for stored and proposed ordinary configurations.</param>
    /// <param name="tenantReader">The verified tenant lifecycle reader.</param>
    internal TenantConfigurationActor(
        ActorHost host,
        ILogger<TenantConfigurationActor> logger,
        IConnectionMultiplexer? migrationRedis,
        Action<TenantEmbeddingConfig> validateEmbeddingConfig,
        CommittedTenantAdmissionReader? tenantReader = null)
        : base(host)
    {
        _logger = logger;
        _migrationRedis = migrationRedis;
        _validateEmbeddingConfig = validateEmbeddingConfig ?? throw new ArgumentNullException(nameof(validateEmbeddingConfig));
        _tenantReader = tenantReader;
    }

    /// <inheritdoc/>
    public async Task<TenantEmbeddingConfig> GetEmbeddingConfigAsync(CancellationToken cancellationToken = default)
    {
        TenantEmbeddingConfig? storedConfig = await TryGetStoredEmbeddingConfigAsync(cancellationToken).ConfigureAwait(false);
        return storedConfig ?? EmbeddingProviderDefaults.Google();
    }

    /// <inheritdoc/>
    public async Task<TenantProjectionPair?> GetProjectionPairAsync(CancellationToken cancellationToken = default)
    {
        if (_tenantReader is null)
        {
            throw new InvalidOperationException("Committed tenant reader is required for projection admission.");
        }

        CommittedTenantAdmissionState? tenant = await _tenantReader.ReadAsync(Id.GetId(), cancellationToken).ConfigureAwait(false);
        return tenant is { Status: TenantStatus.Active } ? tenant.ProjectionPair : null;
    }

    /// <inheritdoc/>
    public async Task<FusionWeights> GetFusionWeightsAsync()
    {
        FusionWeights? storedWeights = await TryGetStoredFusionWeightsAsync().ConfigureAwait(false);
        return storedWeights ?? new FusionWeights();
    }

    /// <inheritdoc/>
    public async Task SetEmbeddingConfigAsync(TenantEmbeddingConfig config, bool forceReindex)
    {
        ArgumentNullException.ThrowIfNull(config);
        _validateEmbeddingConfig(config);
        if (_migrationRedis is not null)
        {
            RedisValue phase = await _migrationRedis.GetDatabase().HashGetAsync(
                EmbeddingMigrationMarkerReader.GetActiveMarkerKey(Id.GetId()), "status", CommandFlags.DemandMaster).ConfigureAwait(false);
            if (phase == MigrationMarkerStatus.Recovering)
            {
                throw new InvalidOperationException("Finish recovering the active embedding migration before changing tenant embedding configuration.");
            }
        }

        TenantEmbeddingConfig? current = await TryGetStoredEmbeddingConfigAsync().ConfigureAwait(false);
        if (current is null)
        {
            TenantEmbeddingConfig initialConfig = config with { ReindexRequired = false };
            await StateManager.SetStateAsync(StateName, PersistenceModelMapper.ToStored(initialConfig)).ConfigureAwait(false);
            return;
        }

        string[] affectedFields = EmbeddingProviderDefaults.GetBreakingChangeFields(current, config);
        if (affectedFields.Length > 0 && !forceReindex)
        {
            throw new EmbeddingConfigChangeException(Id.GetId(), current, config, affectedFields);
        }

        TenantEmbeddingConfig configToStore = config with { ReindexRequired = current.ReindexRequired || affectedFields.Length > 0 };
        await StateManager.SetStateAsync(StateName, PersistenceModelMapper.ToStored(configToStore)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task ApplyEmbeddingMigrationConfigAsync(EmbeddingMigrationConfigurationChange change)
    {
        IDatabase db = (_migrationRedis ?? throw new InvalidOperationException("Embedding migration authority is unavailable.")).GetDatabase();
        TenantEmbeddingConfig config = await RedisEmbeddingMigrationStore.AuthorizeActorConfigurationChangeAsync(
            db, Id.GetId(), change, CancellationToken.None).ConfigureAwait(false);
        EmbeddingProviderDefaults.Validate(config);
        await StateManager.SetStateAsync(StateName, PersistenceModelMapper.ToStored(config)).ConfigureAwait(false);
        await StateManager.SaveStateAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SetFusionWeightsAsync(FusionWeights weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        weights.Validate();
        await StateManager.SetStateAsync(FusionWeightsStateName, PersistenceModelMapper.ToStored(weights)).ConfigureAwait(false);
    }

    private async Task<TenantEmbeddingConfig?> TryGetStoredEmbeddingConfigAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            ConditionalValue<StoredTenantEmbeddingConfig> result = await StateManager
                .TryGetStateAsync<StoredTenantEmbeddingConfig>(StateName, cancellationToken)
                .ConfigureAwait(false);

            if (!result.HasValue)
            {
                return null;
            }

            try
            {
                TenantEmbeddingConfig config = PersistenceModelMapper.ToContract(result.Value);
                _validateEmbeddingConfig(config);
                return config;
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Invalid embedding config state for tenant '{TenantId}'. Returning Google defaults.",
                    Id.GetId());
                return null;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Corrupted embedding config state for tenant '{TenantId}'. Returning Google defaults.",
                Id.GetId());
            return null;
        }
    }

    private async Task<FusionWeights?> TryGetStoredFusionWeightsAsync()
    {
        try
        {
            ConditionalValue<StoredFusionWeights> result = await StateManager
                .TryGetStateAsync<StoredFusionWeights>(FusionWeightsStateName)
                .ConfigureAwait(false);

            if (!result.HasValue)
            {
                return null;
            }

            try
            {
                FusionWeights weights = PersistenceModelMapper.ToContract(result.Value);
                weights.Validate();
                return weights;
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Invalid fusion weights state for tenant '{TenantId}'. Returning default fusion weights.",
                    Id.GetId());
                return null;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Corrupted fusion weights state for tenant '{TenantId}'. Returning default fusion weights.",
                Id.GetId());
            return null;
        }
    }
}
