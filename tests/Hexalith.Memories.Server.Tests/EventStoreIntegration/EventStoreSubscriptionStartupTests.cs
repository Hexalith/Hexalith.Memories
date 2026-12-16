// <copyright file="EventStoreSubscriptionStartupTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.EventStoreIntegration;

using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Tests.Authentication;
using Hexalith.Memories.TestHelpers.Process;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Shouldly;

/// <summary>Boots the actual Server to exercise Dapr discovery and fail-fast registration checks.</summary>
[Collection(DaprTokenEnvironmentCollection.Name)]
public sealed class EventStoreSubscriptionStartupTests
{
    private const string TopicConfigurationVariable = "EventStoreIntegration__Routing__Topic";
    private const string ComponentConfigurationVariable = "EventStoreIntegration__Routing__PubSubName";
    private const string DeclarativeConfigurationKey = "Dapr:DeclarativeSubscriptions";

    /// <summary>Each supported topic source produces the expected binding, and configuration wins when both are set.</summary>
    /// <param name="configurationTopic">The routing configuration override.</param>
    /// <param name="environmentTopic">The topic from the process environment.</param>
    /// <param name="expectedTopic">The normalized topic exposed by Dapr discovery.</param>
    [Theory]
    [InlineData(" ", "  env-events  ", "env-events")]
    [InlineData("  configured-events  ", null, "configured-events")]
    [InlineData("  configured-events  ", "env-events", "configured-events")]
    public async Task ProgrammaticDiscoveryUsesExactConfiguredBinding(string configurationTopic, string? environmentTopic, string expectedTopic)
    {
        using EnvVarScope topic = EnvVarScope.Set(EventIngestionController.TopicEnvVar, environmentTopic);
        using EnvVarScope configuration = EnvVarScope.Set(TopicConfigurationVariable, configurationTopic);
        using EnvVarScope component = EnvVarScope.Set(ComponentConfigurationVariable, "test-component");
        using var factory = new EventStoreWebAppFactory();
        factory.ConfigurationOverrides[DeclarativeConfigurationKey] = "false";
        factory.EnrollChannel(expectedTopic, "test-component");
        factory.ConfigurationOverrides.Remove("EventStoreIntegration:Routing:Topic");

        using HttpClient client = factory.CreateClient();
        JsonElement[]? subscriptions = await client.GetFromJsonAsync<JsonElement[]>("/dapr/subscribe", TestContext.Current.CancellationToken);

        JsonElement subscription = subscriptions.ShouldNotBeNull().ShouldHaveSingleItem();
        subscription.GetProperty("pubsubName").GetString().ShouldBe("test-component");
        subscription.GetProperty("topic").GetString().ShouldBe(expectedTopic);
        subscription.GetProperty("route").GetString().ShouldBe("events/ingest");
        subscription.TryGetProperty("routes", out _).ShouldBeFalse();
    }

    /// <summary>Unconfigured programmatic discovery still succeeds and returns no subscriptions.</summary>
    [Fact]
    public async Task DisabledIntakeStartsWithEmptyDiscovery()
    {
        using EnvVarScope topic = EnvVarScope.Set(EventIngestionController.TopicEnvVar, null);
        using EnvVarScope configuration = EnvVarScope.Set(TopicConfigurationVariable, " ");
        using EnvVarScope component = EnvVarScope.Set(ComponentConfigurationVariable, "pubsub");
        using var factory = new EventStoreWebAppFactory();
        factory.ConfigurationOverrides[DeclarativeConfigurationKey] = "false";

        using HttpClient client = factory.CreateClient();
        JsonElement[]? subscriptions = await client.GetFromJsonAsync<JsonElement[]>("/dapr/subscribe", TestContext.Current.CancellationToken);

        subscriptions.ShouldNotBeNull().ShouldBeEmpty();
    }

    /// <summary>Declarative mode does not require the programmatic topic metadata or expose discovery.</summary>
    [Fact]
    public async Task DeclarativeIntakeStartsWithoutProgrammaticMetadata()
    {
        using EnvVarScope topic = EnvVarScope.Set(EventIngestionController.TopicEnvVar, null);
        using EnvVarScope configuration = EnvVarScope.Set(TopicConfigurationVariable, "test-events");
        using EnvVarScope component = EnvVarScope.Set(ComponentConfigurationVariable, "pubsub");
        using var factory = new EventStoreWebAppFactory();
        factory.ConfigurationOverrides[DeclarativeConfigurationKey] = "true";
        using var application = WithSubscriptionFault(factory, "missing-topic");
        using HttpClient client = application.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", ServerTestBearerToken.Create());

        using HttpResponseMessage response = await client.GetAsync("/dapr/subscribe", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>Invalid metadata or loss of the intended MVC action rejects startup, before a discovery request.</summary>
    /// <param name="fault">The fault applied to the materialized endpoint.</param>
    /// <param name="error">The diagnostic that explains the fault.</param>
    [Theory]
    [InlineData("duplicate-discovery", "GET /dapr/subscribe")]
    [InlineData("missing-action", "EventIngestionController.OnEvent")]
    [InlineData("missing-topic", "unconditional Dapr topic binding")]
    [InlineData("wrong-topic", "unconditional Dapr topic binding")]
    [InlineData("wrong-component", "unconditional Dapr topic binding")]
    [InlineData("conditional-topic", "unconditional Dapr topic binding")]
    [InlineData("ambiguous-topic", "unconditional Dapr topic binding")]
    [InlineData("competing-topic", "another endpoint also binds the topic")]
    [InlineData("bulk", "single-event delivery")]
    public void InvalidProgrammaticBindingRejectsStartup(string fault, string error)
    {
        using EnvVarScope topic = EnvVarScope.Set(EventIngestionController.TopicEnvVar, null);
        using EnvVarScope configuration = EnvVarScope.Set(TopicConfigurationVariable, "test-events");
        using EnvVarScope component = EnvVarScope.Set(ComponentConfigurationVariable, "pubsub");
        using var factory = new EventStoreWebAppFactory();
        factory.ConfigurationOverrides[DeclarativeConfigurationKey] = "false";
        using var application = WithSubscriptionFault(factory, fault);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => application.CreateClient());

        exception.Message.ShouldContain("Invalid Memories programmatic Dapr subscription");
        exception.Message.ShouldContain("component 'pubsub', topic 'test-events'");
        exception.Message.ShouldContain(error);
    }

    /// <summary>Checks guards for singleton endpoint replacements, including metadata the MVC fault cannot remove.</summary>
    [Theory]
    [InlineData("wrong-sdk", "GET /dapr/subscribe")]
    [InlineData("wrong-action", "EventIngestionController.OnEvent")]
    [InlineData("delivery-literal", "POST /events/ingest")]
    [InlineData("delivery-anonymous", "POST /events/ingest")]
    [InlineData("discovery-anonymous", "GET /dapr/subscribe")]
    [InlineData("delivery-host", "POST /events/ingest")]
    [InlineData("discovery-host", "GET /dapr/subscribe")]
    [InlineData("delivery-method", "POST /events/ingest")]
    public void ReplacedEndpointCannotImpersonateTheRequiredContract(string fault, string error)
    {
        using EnvVarScope topic = EnvVarScope.Set(EventIngestionController.TopicEnvVar, null);
        using EnvVarScope configuration = EnvVarScope.Set(TopicConfigurationVariable, "test-events");
        using EnvVarScope component = EnvVarScope.Set(ComponentConfigurationVariable, "pubsub");
        using var factory = new EventStoreWebAppFactory();
        factory.ConfigurationOverrides[DeclarativeConfigurationKey] = "false";
        RouteEndpoint[] endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        bool discovery = fault == "wrong-sdk" || fault.StartsWith("discovery", StringComparison.Ordinal);
        RouteEndpoint replaced = discovery
            ? endpoints.Single(endpoint => endpoint.Metadata.Contains(EventStoreSubscriptionStartup.DiscoveryEndpointMarker))
            : endpoints.Single(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.AsType() == typeof(EventIngestionController));
        List<object> metadata = [.. replaced.Metadata];
        string path = replaced.RoutePattern.RawText!;
        switch (fault)
        {
            case "wrong-sdk":
                metadata.Remove(EventStoreSubscriptionStartup.DiscoveryEndpointMarker);
                break;
            case "wrong-action":
                metadata.RemoveAll(item => item is ControllerActionDescriptor);
                metadata.Add(new ControllerActionDescriptor
                {
                    ControllerTypeInfo = typeof(EventIngestionController).GetTypeInfo(),
                    MethodInfo = typeof(object).GetMethod(nameof(ToString), Type.EmptyTypes)!,
                });
                break;
            case "delivery-literal":
                path = "EVENTS/ingest";
                break;
            case "delivery-anonymous" or "discovery-anonymous":
                metadata.RemoveAll(item => item is IAllowAnonymous);
                break;
            case "delivery-host" or "discovery-host":
                metadata.Add(new HostAttribute("example.invalid"));
                break;
            case "delivery-method":
                metadata.RemoveAll(item => item is IHttpMethodMetadata);
                metadata.Add(new HttpMethodMetadata([HttpMethods.Post, HttpMethods.Get]));
                break;
        }

        endpoints[Array.IndexOf(endpoints, replaced)] = new RouteEndpoint(
            replaced.RequestDelegate.ShouldNotBeNull(), RoutePatternFactory.Parse(path), replaced.Order, new EndpointMetadataCollection(metadata), replaced.DisplayName);
        Should.Throw<InvalidOperationException>(() => EventStoreSubscriptionStartup.Validate(
            endpoints, "pubsub", "test-events", factory.Services.GetRequiredService<ParameterPolicyFactory>())).Message.ShouldContain(error);
    }

    /// <summary>Rejects earlier routes that can intercept Dapr requests without rejecting unrelated or ordinary fallbacks.</summary>
    [Theory]
    [InlineData("events/{action}", -1, "POST", true)]
    [InlineData("dapr/{action}", -1, "GET", true)]
    [InlineData("{**fallback}", int.MaxValue, "POST", false)]
    [InlineData("unrelated/{**fallback}", -1, "POST", false)]
    [InlineData("events/{id:int}", -1, "POST", false)]
    [InlineData("events/{action}", -1, "GET", false)]
    public void RejectsOnlyEarlierMatchingRoutes(string path, int order, string method, bool rejects)
    {
        using EnvVarScope topic = EnvVarScope.Set(EventIngestionController.TopicEnvVar, null);
        using EnvVarScope configuration = EnvVarScope.Set(TopicConfigurationVariable, "test-events");
        using EnvVarScope component = EnvVarScope.Set(ComponentConfigurationVariable, "pubsub");
        using var factory = new EventStoreWebAppFactory();
        factory.ConfigurationOverrides[DeclarativeConfigurationKey] = "false";
        RouteEndpoint[] endpoints = [.. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>(),
            new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse(path), order, new EndpointMetadataCollection(new HttpMethodMetadata([method])), path)];
        ParameterPolicyFactory policies = factory.Services.GetRequiredService<ParameterPolicyFactory>();
        if (rejects)
        {
            Should.Throw<InvalidOperationException>(() => EventStoreSubscriptionStartup.Validate(endpoints, "pubsub", "test-events", policies))
                .Message.ShouldContain($"route '{path}' can shadow");
        }
        else
        {
            Should.NotThrow(() => EventStoreSubscriptionStartup.Validate(endpoints, "pubsub", "test-events", policies));
        }
    }

    [Theory]
    [InlineData("Dapr:DeclarativeSubscriptions", "true", "PUBSUB_DECLARATIVE_SUBSCRIPTION_DENIED")]
    [InlineData("Hexalith:Dapr:ApplicationTokenOverride", "", "PUBSUB_RECEIVER_TOKEN_REQUIRED")]
    [InlineData("EventStoreIntegration:Routing:Topic", "MEMORIES-EVENTS", "PUBSUB_BINDING_MISMATCH")]
    [InlineData("EventStoreIntegration:TransportBindingPath", "/missing-preflight-file", "PUBSUB_BINDING_UNREADABLE")]
    public void EnrolledChannelRejectsUnsafeStartupConfiguration(string key, string value, string reason)
    {
        using var factory = new EventStoreWebAppFactory();
        factory.EnrollChannel();
        factory.ConfigurationOverrides[key] = value;
        Should.Throw<InvalidOperationException>(() => factory.CreateClient()).Message.ShouldContain(reason);
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> WithSubscriptionFault(EventStoreWebAppFactory factory, string fault)
        => factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<MvcOptions>(options => options.Conventions.Add(new EventStoreSubscriptionFaultConvention(fault)))));
}
