// <copyright file="EventIngestionWorkflowSchedulerAdapterTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.ServiceDefaults;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Hexalith.Memories.Server.Tests.Ingestion;

using NSubstitute;

using Shouldly;

using System.Collections.Generic;
using System.Linq;

[Collection(EmbeddingProviderDefaultsStateCollection.Name)]
public sealed class EventIngestionWorkflowSchedulerAdapterTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("0123456789abcdef0123456789abcdef")]
    public async Task AddMemoriesServerServices_DelegatesStableScopedIdentityWithOriginalInput(string? generation)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.AddServiceDefaults(configureRedisInstrumentation: false);
        IIngestionWorkflowScheduler inner = Substitute.For<IIngestionWorkflowScheduler>();
        if (generation is not null)
        {
            builder.Configuration["Ingestion:OwnershipGeneration"] = generation;
            builder.Configuration["Ingestion:OwnershipWriterExclusionEvidenceId"] = "test-writer-drain";
        }
        builder.AddMemoriesServerServices();
        builder.Services.RemoveAll<IIngestionWorkflowScheduler>();
        builder.Services.AddSingleton(inner);
        using CancellationTokenSource cancellationSource = new();
        CancellationToken cancellationToken = cancellationSource.Token;
        IngestionInput input = new()
        {
            TenantId = "tenant-event",
            CaseId = "case-event",
            SourceUri = "event://source/42",
            ContentBytes = [1, 2, 3],
            ContentType = "application/json",
            SourceType = SourceType.Event,
            IngestedBy = "eventstore",
        };
        inner.ScheduleAsync(Arg.Any<string>(), input, cancellationToken, generation)
            .Returns(call => call.ArgAt<string>(0));
        using ServiceProvider provider = builder.Services.BuildServiceProvider();

        IEventIngestionWorkflowScheduler resolved =
            provider.GetRequiredService<IEventIngestionWorkflowScheduler>();
        string scopedKey = EventStoreDedupKey.Build(input.TenantId, input.CaseId, input.SourceUri);
        string result = await resolved.ScheduleAsync(scopedKey, input, cancellationToken);
        string retry = await resolved.ScheduleAsync(scopedKey, input, cancellationToken);
        IngestionInput otherCase = input with { CaseId = "other-case" };
        inner.ScheduleAsync(Arg.Any<string>(), otherCase, cancellationToken, generation).Returns(call => call.ArgAt<string>(0));
        string otherCaseId = await resolved.ScheduleAsync(
            EventStoreDedupKey.Build(otherCase.TenantId, otherCase.CaseId, otherCase.SourceUri), otherCase, cancellationToken);

        resolved.ShouldBeOfType<EventIngestionWorkflowSchedulerAdapter>();
        CaseAndMemoryUnitIdentifierValidator.IsValid(result).ShouldBeTrue();
        CaseAndMemoryUnitIdentifierValidator.IsValid(otherCaseId).ShouldBeTrue();
        retry.ShouldBe(result);
        otherCaseId.ShouldNotBe(result);
        await inner.Received(2).ScheduleAsync(
            result,
            Arg.Is<IngestionInput>(candidate => ReferenceEquals(candidate, input)),
            cancellationToken,
            generation);
    }

    [Fact]
    public void AddMemoriesServerServices_RegistersKeyedRedisConnectionsAndDaprStores()
    {
        // review P8 / patch #10: composition asserts concrete Dapr store ImplementationType.
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.AddServiceDefaults(configureRedisInstrumentation: false);
        builder.AddMemoriesServerServices();

        bool redisRegistered = builder.Services.Any(d =>
            d.ServiceType == typeof(StackExchange.Redis.IConnectionMultiplexer)
            && string.Equals(d.ServiceKey as string, "redis", StringComparison.Ordinal));
        bool falkorRegistered = builder.Services.Any(d =>
            d.ServiceType == typeof(StackExchange.Redis.IConnectionMultiplexer)
            && string.Equals(d.ServiceKey as string, "falkordb", StringComparison.Ordinal));
        ServiceDescriptor? mapping = builder.Services.FirstOrDefault(d => d.ServiceType == typeof(IAggregateCaseMappingStore));
        ServiceDescriptor? observed = builder.Services.FirstOrDefault(d => d.ServiceType == typeof(IObservedEventTypeStore));

        redisRegistered.ShouldBeTrue();
        falkorRegistered.ShouldBeTrue();
        mapping.ShouldNotBeNull();
        observed.ShouldNotBeNull();
        mapping!.ImplementationType.ShouldBe(typeof(DaprAggregateCaseMappingStore));
        observed!.ImplementationType.ShouldBe(typeof(DaprObservedEventTypeStore));
    }

    [Fact]
    public void AddMemoriesServerServices_WithHostEmbeddingProvidersConfig_SeedsCurrentOptionsAndOllama()
    {
        // review patch #9: host configuration (not only in-test Configure) must drive the static seam.
        EmbeddingProviderDefaultsOptions previous = EmbeddingProviderDefaults.CurrentOptions;
        try
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EmbeddingProviders:Ollama:BaseUrl"] = "https://ollama.host-config.test",
                ["EmbeddingProviders:Ollama:OidcTokenEndpoint"] = "https://idp.host-config.test/token",
                ["EmbeddingProviders:Ollama:OidcClientId"] = "host-config-client",
                ["EmbeddingProviders:Ollama:OidcScope"] = "host-config-scope",
                ["EmbeddingProviders:Google:ApiBaseUrl"] = "https://generativelanguage.host-config.test/",
            });
            builder.AddServiceDefaults(configureRedisInstrumentation: false);
            builder.AddMemoriesServerServices();

            EmbeddingProviderDefaults.CurrentOptions.Ollama.BaseUrl.ShouldBe("https://ollama.host-config.test");
            EmbeddingProviderDefaults.CurrentOptions.Ollama.OidcClientId.ShouldBe("host-config-client");
            EmbeddingProviderDefaults.CurrentOptions.Ollama.OidcScope.ShouldBe("host-config-scope");
            TenantEmbeddingConfig ollama = EmbeddingProviderDefaults.Ollama();
            ollama.BaseUrl.ShouldBe("https://ollama.host-config.test");
            ollama.OidcClientId.ShouldBe("host-config-client");
            ollama.OidcScope.ShouldBe("host-config-scope");
        }
        finally
        {
            EmbeddingProviderDefaults.Configure(previous);
        }
    }
}
