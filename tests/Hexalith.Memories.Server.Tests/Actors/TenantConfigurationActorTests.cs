// <copyright file="TenantConfigurationActorTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Actors;

using System.Reflection;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Tests.EventStoreIntegration;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

public class TenantConfigurationActorTests
{
    [Fact]
    public void ProjectionPairSurvivesActorSerialization()
    {
        var serializer = new System.Runtime.Serialization.DataContractSerializer(typeof(TenantProjectionPair));
        var pair = new TenantProjectionPair(7, 13);
        using var buffer = new MemoryStream();
        serializer.WriteObject(buffer, pair);
        buffer.Position = 0;
        serializer.ReadObject(buffer).ShouldBe(pair);
    }

    private const string TenantId = "test-tenant";
    private const string AlternateGoogleModel = "alternate-google-test-model";

    [Theory]
    [InlineData(TenantStatus.Active, true)]
    [InlineData(TenantStatus.Provisioning, false)]
    [InlineData(TenantStatus.Deleting, false)]
    public async Task GetProjectionPairReadsTheActorsVerifiedActiveTenant(TenantStatus status, bool expected)
    {
        var registration = CommittedTenantAdmissionReaderTests.Registration([]) with
        {
            SchemaGeneration = 3,
            EmbeddingConfigurationEpoch = 5,
        };
        var active = CommittedTenantAdmissionReaderTests.Status(TenantStatus.Active);
        var stream = status switch
        {
            TenantStatus.Provisioning => CommittedTenantAdmissionReaderTests.Stream(registration),
            TenantStatus.Active => CommittedTenantAdmissionReaderTests.Stream(registration, active),
            _ => CommittedTenantAdmissionReaderTests.Stream(registration, active,
                CommittedTenantAdmissionReaderTests.Status(TenantStatus.Deleting) with
                {
                    NewDeletionWorkflowInstanceId = "deletion-1",
                    AllowProvisioningRetry = null,
                }),
        };
        IAuthoritativeEventStreamReader source = Substitute.For<IAuthoritativeEventStreamReader>();
        source.ReadAsync(stream.Identity, Arg.Any<CancellationToken>()).Returns(new AuthoritativeStreamReadResult(stream, null));
        ActorHost host = ActorHost.CreateForTest<TenantConfigurationActor>(
            new ActorTestOptions { ActorId = new ActorId(registration.TenantId) });
        var actor = new TenantConfigurationActor(host, NullLogger<TenantConfigurationActor>.Instance,
            tenantReader: new CommittedTenantAdmissionReader(() => source, new FakeTimeProvider(DateTimeOffset.UnixEpoch)));

        (await actor.GetProjectionPairAsync(TestContext.Current.CancellationToken))
            .ShouldBe(expected ? new TenantProjectionPair(3, 5) : null);

        await source.Received(1).ReadAsync(stream.Identity, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_UnconfiguredTenant_ShouldReturnGoogleDefaults()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupEmptyState(stateManager);

        // Act
        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        // Assert
        config.Provider.ShouldBe("google");
        config.Model.ShouldBe("gemini-embedding-001");
        config.Dimensions.ShouldBe(768);
        config.RateLimitPerMinute.ShouldBe(1500);
        config.ApiSecretKeyName.ShouldBe("google-embedding-api-key");
        config.ReindexRequired.ShouldBeFalse();
        await stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_Cancellation_ReachesStateRead()
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        using var cancellation = new CancellationTokenSource();
        stateManager.TryGetStateAsync<StoredTenantEmbeddingConfig>("embeddingConfig", cancellation.Token)
            .Returns(_ =>
            {
                cancellation.Cancel();
                return Task.FromCanceled<ConditionalValue<StoredTenantEmbeddingConfig>>(cancellation.Token);
            });

        OperationCanceledException exception = await Should.ThrowAsync<OperationCanceledException>(
            () => actor.GetEmbeddingConfigAsync(cancellation.Token));

        exception.CancellationToken.ShouldBe(cancellation.Token);
        await stateManager.Received(1).TryGetStateAsync<StoredTenantEmbeddingConfig>("embeddingConfig", cancellation.Token);
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_NewConfig_ShouldPersistToActorState()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupEmptyState(stateManager);

        TenantEmbeddingConfig newConfig = EmbeddingProviderDefaults.Google();

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.Provider == "google" && c.Model == "gemini-embedding-001"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetFusionWeightsAsync_UnconfiguredTenant_ShouldReturnDefaults()
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        stateManager.TryGetStateAsync<StoredFusionWeights>("fusionWeights", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<StoredFusionWeights>(false, default!));

        FusionWeights weights = await actor.GetFusionWeightsAsync();

        weights.ShouldBe(new FusionWeights());
        await stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<StoredFusionWeights>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetFusionWeightsAsync_ValidWeights_ShouldPersistSeparateStateKey()
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        var weights = new FusionWeights
        {
            SyntacticWeight = 0.2,
            SemanticWeight = 0.3,
            GraphWeight = 0.1,
            NlWeight = 0.4,
        };

        await actor.SetFusionWeightsAsync(weights);

        await stateManager.Received().SetStateAsync(
            "fusionWeights",
            PersistenceModelMapper.ToStored(weights),
            Arg.Any<CancellationToken>());
        await stateManager.DidNotReceive().SetStateAsync(
            "embeddingConfig",
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetFusionWeightsAsync_StoredWeights_ShouldReturnStoredValue()
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        var stored = new StoredFusionWeights(0.1, 0.2, 0.3, 0.4);
        stateManager.TryGetStateAsync<StoredFusionWeights>("fusionWeights", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<StoredFusionWeights>(true, stored));

        FusionWeights weights = await actor.GetFusionWeightsAsync();

        weights.ShouldBe(PersistenceModelMapper.ToContract(stored));
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_FirstCustomDimensions_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupEmptyState(stateManager);

        TenantEmbeddingConfig newConfig = EmbeddingProviderDefaults.Google() with { Dimensions = 1536 };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.Dimensions == 1536 && !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetEmbeddingConfigAsync_ProviderSwitch_WithoutForceReindex_ShouldNotWrite(bool fromOllama)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        TenantEmbeddingConfig current = fromOllama ? CreateOllamaOidcConfig() : EmbeddingProviderDefaults.Google();
        TenantEmbeddingConfig proposed = fromOllama ? EmbeddingProviderDefaults.Google() : CreateOllamaOidcConfig();
        SetupExistingState(stateManager, current);

        EmbeddingConfigChangeException ex = await Should.ThrowAsync<EmbeddingConfigChangeException>(
            () => actor.SetEmbeddingConfigAsync(proposed, forceReindex: false));

        ex.AffectedFields.Order(StringComparer.Ordinal).ShouldBe(["dimensions", "model", "provider"]);
        await stateManager.DidNotReceive().SetStateAsync(
            "embeddingConfig",
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_DimensionsChanged_WithoutForceReindex_ShouldThrow()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, EmbeddingProviderDefaults.Google());

        TenantEmbeddingConfig newConfig = EmbeddingProviderDefaults.Google() with { Dimensions = 3072 };

        // Act & Assert
        EmbeddingConfigChangeException ex = await Should.ThrowAsync<EmbeddingConfigChangeException>(
            () => actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false));
        ex.AffectedFields.ShouldContain("dimensions");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetEmbeddingConfigAsync_ModelOnlyChange_WithoutForceReindex_ReportsOnlyModel(bool fromAlternate)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState(ValidateTwoModelCatalog);
        (TenantEmbeddingConfig current, TenantEmbeddingConfig proposed) = CreateModelOnlyChange(fromAlternate);
        SetupExistingState(stateManager, current);

        EmbeddingConfigChangeException exception = await Should.ThrowAsync<EmbeddingConfigChangeException>(
            () => actor.SetEmbeddingConfigAsync(proposed, forceReindex: false));

        exception.AffectedFields.ShouldBe(["model"]);
        exception.CurrentConfig.ShouldBe(current);
        exception.ProposedConfig.ShouldBe(proposed);
        await stateManager.DidNotReceive().SetStateAsync(
            "embeddingConfig", Arg.Any<StoredTenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetEmbeddingConfigAsync_ModelOnlyChange_WithForceReindex_PersistsReindexFlag(bool fromAlternate)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState(ValidateTwoModelCatalog);
        (TenantEmbeddingConfig current, TenantEmbeddingConfig proposed) = CreateModelOnlyChange(fromAlternate);
        SetupExistingState(stateManager, current);

        await actor.SetEmbeddingConfigAsync(proposed, forceReindex: true);

        await stateManager.Received(1).SetStateAsync(
            "embeddingConfig", PersistenceModelMapper.ToStored(proposed with { ReindexRequired = true }), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_ProductionCatalog_RejectsAlternateModelEvenWithForce()
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        (TenantEmbeddingConfig current, TenantEmbeddingConfig proposed) = CreateModelOnlyChange(fromAlternate: false);
        SetupExistingState(stateManager, current);

        ArgumentException exception = await Should.ThrowAsync<ArgumentException>(
            () => actor.SetEmbeddingConfigAsync(proposed, forceReindex: true));

        exception.ParamName.ShouldBe(nameof(TenantEmbeddingConfig.Model));
        await stateManager.DidNotReceive().SetStateAsync(
            "embeddingConfig", Arg.Any<StoredTenantEmbeddingConfig>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetEmbeddingConfigAsync_ProviderSwitch_WithForceReindex_ShouldSaveAndSetReindexRequired(bool fromOllama)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        TenantEmbeddingConfig current = fromOllama ? CreateOllamaOidcConfig() : EmbeddingProviderDefaults.Google();
        TenantEmbeddingConfig proposed = fromOllama ? EmbeddingProviderDefaults.Google() : CreateOllamaOidcConfig();
        SetupExistingState(stateManager, current);

        await actor.SetEmbeddingConfigAsync(proposed, forceReindex: true);

        await stateManager.Received(1).SetStateAsync(
            "embeddingConfig",
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(config =>
                config!.ReindexRequired &&
                config.Provider == proposed.Provider &&
                config.Model == proposed.Model &&
                config.Dimensions == proposed.Dimensions),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_RateLimitOnlyChange_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, EmbeddingProviderDefaults.Google());

        TenantEmbeddingConfig newConfig = EmbeddingProviderDefaults.Google() with { RateLimitPerMinute = 1000 };

        // Act — should NOT throw
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.RateLimitPerMinute == 1000),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SetEmbeddingConfigAsync_CasingOnlyUpdate_ShouldPreserveSpellingAndReindexFlag(
        bool reindexRequired,
        bool forceReindex)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        TenantEmbeddingConfig current = CreateOllamaOidcConfig() with { ReindexRequired = reindexRequired };
        SetupExistingState(stateManager, current);
        TenantEmbeddingConfig proposed = current with
        {
            Provider = "Ollama",
            Model = "Qwen3-Embedding:4B",
            ReindexRequired = !reindexRequired,
        };

        await actor.SetEmbeddingConfigAsync(proposed, forceReindex);

        object?[] writeArguments = stateManager.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IActorStateManager.SetStateAsync))
            .ShouldHaveSingleItem()
            .GetArguments();
        writeArguments[0].ShouldBe("embeddingConfig");
        StoredTenantEmbeddingConfig stored = writeArguments[1].ShouldBeOfType<StoredTenantEmbeddingConfig>();
        stored.Provider.ShouldBe(proposed.Provider);
        stored.Model.ShouldBe(proposed.Model);
        stored.ReindexRequired.ShouldBe(reindexRequired);

        stateManager.TryGetStateAsync<StoredTenantEmbeddingConfig>("embeddingConfig", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<StoredTenantEmbeddingConfig>(true, stored));
        TenantEmbeddingConfig read = await actor.GetEmbeddingConfigAsync();
        read.ShouldBe(proposed with { ReindexRequired = reindexRequired });
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OllamaBaseUrlChanged_WithoutForceReindex_ShouldThrow()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig() with { BaseUrl = "https://llm.tache.ai/" });

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { BaseUrl = "https://other-llm.tache.ai" };

        // Act & Assert
        EmbeddingConfigChangeException ex = await Should.ThrowAsync<EmbeddingConfigChangeException>(
            () => actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false));
        ex.AffectedFields.ShouldContain("baseUrl");
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OllamaBaseUrlChanged_WithForceReindex_ShouldSaveAndSetReindexRequired()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig() with { BaseUrl = "https://llm.tache.ai" });

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { BaseUrl = "https://other-llm.tache.ai" };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: true);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.BaseUrl == "https://other-llm.tache.ai" && c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    // BaseUrl normalization is split into three isolated cases so that a regression dropping
    // any single rule (whitespace trim, trailing-slash trim, ordinal-ignore-case) is localized.
    [Fact]
    public async Task SetEmbeddingConfigAsync_OllamaBaseUrl_WhitespaceOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig() with { BaseUrl = " https://llm.tache.ai " });

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { BaseUrl = "https://llm.tache.ai" };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.BaseUrl == "https://llm.tache.ai" && !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OllamaBaseUrl_TrailingSlashOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig() with { BaseUrl = "https://llm.tache.ai/" });

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { BaseUrl = "https://llm.tache.ai" };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.BaseUrl == "https://llm.tache.ai" && !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OllamaBaseUrl_CasingOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig() with { BaseUrl = "https://llm.tache.ai" });

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { BaseUrl = "https://LLM.TACHE.AI" };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.BaseUrl == "https://LLM.TACHE.AI" && !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    // Each AC5 non-BaseUrl OIDC field is exercised in isolation so that a regression which
    // started forcing reindex for one specific field is not masked by the others.
    [Fact]
    public async Task SetEmbeddingConfigAsync_AuthModeOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig());

        // OIDC-CLIENT-CREDENTIALS exercises the validation case-insensitivity contract too.
        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { AuthMode = "OIDC-CLIENT-CREDENTIALS" };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.AuthMode == "OIDC-CLIENT-CREDENTIALS" && !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OidcTokenEndpointOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig());

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with
        {
            OidcTokenEndpoint = "https://auth2.tache.ai/realms/tache/protocol/openid-connect/token",
        };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c =>
                c!.OidcTokenEndpoint == "https://auth2.tache.ai/realms/tache/protocol/openid-connect/token" &&
                !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OidcClientIdOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig());

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { OidcClientId = "other-client" };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.OidcClientId == "other-client" && !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_ApiSecretKeyNameOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig());

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with
        {
            ApiSecretKeyName = "memories-embedding-client-secret-2",
        };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c =>
                c!.ApiSecretKeyName == "memories-embedding-client-secret-2" &&
                !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OidcScopeOnlyDelta_ShouldNotRequireForceReindex()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig());

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with { OidcScope = "openid profile" };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.OidcScope == "openid profile" && !c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    // Story 5.5 Task 5.3 — protect AC3's rate-limit update path by asserting that the breaking-
    // fields contract does not include rateLimitPerMinute. If it ever did, PUT /embedding-config
    // rate-limit-only updates would start throwing 409 by accident.
    [Fact]
    public void GetBreakingChangeFields_RateLimitOnlyDelta_ShouldReturnEmptyList()
    {
        TenantEmbeddingConfig current = EmbeddingProviderDefaults.Google();
        TenantEmbeddingConfig proposed = current with { RateLimitPerMinute = current.RateLimitPerMinute + 500 };

        string[] affected = EmbeddingProviderDefaults.GetBreakingChangeFields(current, proposed);

        affected.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_NonBreakingChange_ShouldPreserveExistingReindexFlag()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, EmbeddingProviderDefaults.Google() with { ReindexRequired = true });

        TenantEmbeddingConfig newConfig = EmbeddingProviderDefaults.Google() with
        {
            RateLimitPerMinute = 1000,
            ReindexRequired = false,
        };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => c!.RateLimitPerMinute == 1000 && c.ReindexRequired),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_CorruptedState_ShouldReturnDefault()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        stateManager.TryGetStateAsync<StoredTenantEmbeddingConfig>("embeddingConfig", Arg.Any<CancellationToken>())
            .ThrowsAsync(new JsonException("corrupted state"));

        // Act
        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        // Assert — returns Google default, does NOT throw
        config.Provider.ShouldBe("google");
        config.Model.ShouldBe("gemini-embedding-001");
        await stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_InvalidStoredConfig_ShouldReturnDefault()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        TenantEmbeddingConfig invalidConfig = EmbeddingProviderDefaults.Google() with { ApiSecretKeyName = "invalid/key" };
        SetupExistingState(stateManager, invalidConfig);

        // Act
        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        // Assert
        config.Provider.ShouldBe("google");
        config.ApiSecretKeyName.ShouldBe("google-embedding-api-key");
        await stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_LegacyGoogleState_ShouldDefaultNewFields()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        TenantEmbeddingConfig legacyConfig = DeserializeLegacyGoogleConfig();
        SetupExistingState(stateManager, legacyConfig);

        // Act
        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        // Assert
        config.Provider.ShouldBe("google");
        config.Model.ShouldBe("gemini-embedding-001");
        config.Dimensions.ShouldBe(768);
        config.RateLimitPerMinute.ShouldBe(1500);
        config.ApiSecretKeyName.ShouldBe("google-embedding-api-key");
        config.BaseUrl.ShouldBeNull();
        config.AuthMode.ShouldBe("api-key");
        config.OidcTokenEndpoint.ShouldBeNull();
        config.OidcClientId.ShouldBeNull();
        config.OidcScope.ShouldBeNull();
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_LegacyState_ShouldNotWriteReplacementState()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, DeserializeLegacyGoogleConfig());

        // Act
        _ = await actor.GetEmbeddingConfigAsync();

        // Assert
        await stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData("   ", false)]
    [InlineData("   ", true)]
    [InlineData("\t", false)]
    [InlineData("\t", true)]
    [InlineData("http://localhost:11434", false)]
    [InlineData("http://localhost:11434", true)]
    public async Task GetEmbeddingConfigAsync_LegacyOllamaState_ShouldValidateDefaultedAuthWithoutWriting(
        string? baseUrl,
        bool reindexRequired)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        string baseUrlProperty = baseUrl is null ? string.Empty : $", \"baseUrl\": {JsonSerializer.Serialize(baseUrl)}";
        string json = $$"""
            {
              "provider": "ollama",
              "model": "qwen3-embedding:4b",
              "dimensions": 2560,
              "rateLimitPerMinute": 1234,
              "apiSecretKeyName": "legacy-ollama-key",
              "reindexRequired": {{(reindexRequired ? "true" : "false")}}
              {{baseUrlProperty}}
            }
            """;
        StoredTenantEmbeddingConfig? stored = JsonSerializer.Deserialize<StoredTenantEmbeddingConfig>(
            json, MemoriesPersistenceJsonContext.Options);
        stored.ShouldNotBeNull();
        stored.AuthMode.ShouldBe("api-key");
        stored.OidcTokenEndpoint.ShouldBeNull();
        stored.OidcClientId.ShouldBeNull();
        stored.OidcScope.ShouldBeNull();
        stateManager.TryGetStateAsync<StoredTenantEmbeddingConfig>("embeddingConfig", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<StoredTenantEmbeddingConfig>(true, stored));

        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        TenantEmbeddingConfig expected = !string.IsNullOrWhiteSpace(baseUrl)
            ? new TenantEmbeddingConfig(
                "ollama", "qwen3-embedding:4b", 2560, 1234, "legacy-ollama-key",
                reindexRequired: reindexRequired, baseUrl: baseUrl, authMode: "api-key")
            : EmbeddingProviderDefaults.Google();
        config.ShouldBe(expected);
        stored.ReindexRequired.ShouldBe(reindexRequired);
        ShouldNotMutateState(stateManager);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData("   ", false)]
    [InlineData("   ", true)]
    [InlineData("\t", false)]
    [InlineData("\t", true)]
    public async Task GetEmbeddingConfigAsync_GoogleStateWithBlankBaseUrl_ShouldPreserveStateWithoutWriting(
        string baseUrl,
        bool reindexRequired)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        TenantEmbeddingConfig storedConfig = EmbeddingProviderDefaults.Google() with
        {
            BaseUrl = baseUrl,
            RateLimitPerMinute = 500,
            ReindexRequired = reindexRequired,
        };
        SetupExistingState(stateManager, storedConfig);

        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        config.ShouldBe(storedConfig);
        ShouldNotMutateState(stateManager);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task GetEmbeddingConfigAsync_OllamaStateWithBlankBaseUrl_ShouldReturnDefaultsWithoutWriting(string baseUrl)
    {
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig() with
        {
            BaseUrl = baseUrl,
            ReindexRequired = true,
        });

        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        config.ShouldBe(EmbeddingProviderDefaults.Google());
        ShouldNotMutateState(stateManager);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SetEmbeddingConfigAsync_FirstWrite_ShouldIgnoreClientSuppliedReindexFlag(
        bool clientReindexRequired,
        bool forceReindex)
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupEmptyState(stateManager);

        TenantEmbeddingConfig newConfig = EmbeddingProviderDefaults.Google() with
        {
            Dimensions = 1536,
            RateLimitPerMinute = 900,
            ApiSecretKeyName = "custom-google-key",
            ReindexRequired = clientReindexRequired,
        };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex);

        // Assert
        await stateManager.Received(1).SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            new StoredTenantEmbeddingConfig("google", "gemini-embedding-001", 1536, 900, "custom-google-key"),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SetEmbeddingConfigAsync_FirstOllamaWrite_ShouldIgnoreClientSuppliedReindexFlag(
        bool clientReindexRequired,
        bool forceReindex)
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupEmptyState(stateManager);

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig() with
        {
            RateLimitPerMinute = 1000,
            ApiSecretKeyName = "custom-ollama-key",
            BaseUrl = "https://custom-ollama.example",
            OidcTokenEndpoint = "https://identity.example/token",
            OidcClientId = "custom-client",
            OidcScope = "openid custom-embed",
            ReindexRequired = clientReindexRequired,
        };

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex);

        // Assert
        await stateManager.Received(1).SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<StoredTenantEmbeddingConfig>(),
            Arg.Any<CancellationToken>());
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            new StoredTenantEmbeddingConfig(
                "ollama", "qwen3-embedding:4b", 2560, 1000, "custom-ollama-key",
                ReindexRequired: false,
                BaseUrl: "https://custom-ollama.example",
                AuthMode: "oidc-client-credentials",
                OidcTokenEndpoint: "https://identity.example/token",
                OidcClientId: "custom-client",
                OidcScope: "openid custom-embed"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEmbeddingConfigAsync_OllamaOidcConfig_ShouldPersistAllMetadataFields()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupEmptyState(stateManager);

        TenantEmbeddingConfig newConfig = CreateOllamaOidcConfig();

        // Act
        await actor.SetEmbeddingConfigAsync(newConfig, forceReindex: false);

        // Assert
        await stateManager.Received().SetStateAsync(
            "embeddingConfig",
            Arg.Is<StoredTenantEmbeddingConfig>(c => HasOllamaOidcMetadata(PersistenceModelMapper.ToContract(c!))),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_OllamaOidcState_ShouldReturnAllMetadataFields()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        SetupExistingState(stateManager, CreateOllamaOidcConfig());

        // Act
        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        // Assert
        HasOllamaOidcMetadata(config).ShouldBeTrue();
    }

    [Fact]
    public async Task GetEmbeddingConfigAsync_ExistingConfig_ShouldReturnStoredConfig()
    {
        // Arrange
        (TenantConfigurationActor actor, IActorStateManager stateManager) = CreateActorWithMockState();
        TenantEmbeddingConfig storedConfig = EmbeddingProviderDefaults.Google() with { RateLimitPerMinute = 500 };
        SetupExistingState(stateManager, storedConfig);

        // Act
        TenantEmbeddingConfig config = await actor.GetEmbeddingConfigAsync();

        // Assert
        config.RateLimitPerMinute.ShouldBe(500);
    }

    private static void ShouldNotMutateState(IActorStateManager stateManager)
        => stateManager.ReceivedCalls()
            .Select(call => call.GetMethodInfo().Name)
            .Where(name => name is not nameof(IActorStateManager.TryGetStateAsync)
                and not nameof(IActorStateManager.GetStateAsync)
                and not nameof(IActorStateManager.ContainsStateAsync))
            .ShouldBeEmpty();

    private static (TenantConfigurationActor Actor, IActorStateManager StateManager) CreateActorWithMockState(
        Action<TenantEmbeddingConfig>? validateEmbeddingConfig = null)
    {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();

        ActorHost host = ActorHost.CreateForTest<TenantConfigurationActor>(
            new ActorTestOptions { ActorId = new ActorId(TenantId) });

        TenantConfigurationActor actor = validateEmbeddingConfig is null
            ? new(host, NullLogger<TenantConfigurationActor>.Instance)
            : new(host, NullLogger<TenantConfigurationActor>.Instance, migrationRedis: null, validateEmbeddingConfig);

        PropertyInfo? prop = typeof(Actor).GetProperty("StateManager", BindingFlags.Public | BindingFlags.Instance);
        prop?.SetValue(actor, stateManager);

        return (actor, stateManager);
    }

    private static (TenantEmbeddingConfig Current, TenantEmbeddingConfig Proposed) CreateModelOnlyChange(bool fromAlternate)
    {
        TenantEmbeddingConfig registered = EmbeddingProviderDefaults.Google();
        TenantEmbeddingConfig alternate = registered with { Model = AlternateGoogleModel };
        return fromAlternate ? (alternate, registered) : (registered, alternate);
    }

    private static void ValidateTwoModelCatalog(TenantEmbeddingConfig config)
    {
        // Only this one alternate model substitutes for the registered model at validation time.
        // The actor compares and writes the actual input, and all other validation still runs.
        TenantEmbeddingConfig registered = EmbeddingProviderDefaults.Google();
        bool isAlternate = config.Provider == registered.Provider && config.Model == AlternateGoogleModel
            && config.Dimensions == registered.Dimensions;
        EmbeddingProviderDefaults.Validate(isAlternate ? config with { Model = registered.Model } : config);
    }

    private static void SetupEmptyState(IActorStateManager stateManager)
    {
        stateManager.TryGetStateAsync<StoredTenantEmbeddingConfig>("embeddingConfig", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<StoredTenantEmbeddingConfig>(false, default!));
    }

    private static void SetupExistingState(IActorStateManager stateManager, TenantEmbeddingConfig config)
    {
        stateManager.TryGetStateAsync<StoredTenantEmbeddingConfig>("embeddingConfig", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<StoredTenantEmbeddingConfig>(true, PersistenceModelMapper.ToStored(config)));
    }

    private static TenantEmbeddingConfig CreateOllamaOidcConfig() => EmbeddingProviderDefaults.Ollama() with
    {
        BaseUrl = "https://llm.tache.ai",
        AuthMode = "oidc-client-credentials",
        OidcTokenEndpoint = "https://auth.tache.ai/realms/tache/protocol/openid-connect/token",
        OidcClientId = "memories-embedding",
        OidcScope = "openid",
        ApiSecretKeyName = "memories-embedding-client-secret",
    };

    private static bool HasOllamaOidcMetadata(TenantEmbeddingConfig config) =>
        config.Provider == "ollama" &&
        config.Model == "qwen3-embedding:4b" &&
        config.Dimensions == 2560 &&
        config.RateLimitPerMinute == 6000 &&
        config.BaseUrl == "https://llm.tache.ai" &&
        config.AuthMode == "oidc-client-credentials" &&
        config.OidcTokenEndpoint == "https://auth.tache.ai/realms/tache/protocol/openid-connect/token" &&
        config.OidcClientId == "memories-embedding" &&
        config.OidcScope == "openid" &&
        config.ApiSecretKeyName == "memories-embedding-client-secret";

    private static TenantEmbeddingConfig DeserializeLegacyGoogleConfig()
    {
        const string Json = """
            {
              "provider": "google",
              "model": "gemini-embedding-001",
              "dimensions": 768,
              "rateLimitPerMinute": 1500,
              "apiSecretKeyName": "google-embedding-api-key",
              "reindexRequired": false
            }
            """;

        StoredTenantEmbeddingConfig? stored = JsonSerializer.Deserialize<StoredTenantEmbeddingConfig>(Json, MemoriesPersistenceJsonContext.Options);
        stored.ShouldNotBeNull();
        return PersistenceModelMapper.ToContract(stored);
    }
}
