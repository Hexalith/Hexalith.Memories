// <copyright file="DaprApplicationTokenMiddlewareTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Hexalith.Memories.Server.Tests.EventStoreIntegration;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using NSubstitute;

using Shouldly;

/// <summary>Tests the sidecar-to-application DAPR token boundary.</summary>
[Collection(DaprTokenEnvironmentCollection.Name)]
public sealed class DaprApplicationTokenMiddlewareTests
{
    private static readonly IConfiguration EmptyHostConfiguration = new ConfigurationBuilder().Build();

    [Theory]
    [InlineData("Production", "expected-app-token", "/health")]
    [InlineData("Production", "expected-app-token", "/alive")]
    [InlineData("Production", "expected-app-token", "/ready")]
    [InlineData("Qualification", null, "/health")]
    [InlineData("Qualification", null, "/alive")]
    [InlineData("Qualification", null, "/ready")]
    public async Task PodProbe_WithoutToken_ReachesEndpoint(string environment, string? appToken, string path)
    {
        using EnvironmentScope _ = new(appToken);
        bool reached = false;
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            EmptyHostConfiguration,
            HostEnvironment(environment));
        var context = new DefaultHttpContext();
        context.Request.Path = path;

        await middleware.InvokeAsync(context);

        reached.ShouldBeTrue();
    }

    [Fact]
    public async Task DaprHealthOperation_WithoutToken_IsRejected()
    {
        using EnvironmentScope _ = new("expected-app-token");
        bool reached = false;
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            EmptyHostConfiguration,
            HostEnvironment(Environments.Production));
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/health";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        reached.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
    }

    [Fact]
    public async Task ApiOperation_WithMatchingToken_ReachesEndpoint()
    {
        const string Token = "expected-app-token";
        using EnvironmentScope _ = new(Token);
        bool reached = false;
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            EmptyHostConfiguration,
            HostEnvironment(Environments.Production));
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/search";
        context.Request.Headers[DaprApplicationTokenMiddleware.DaprApiTokenHeader] = Token;

        await middleware.InvokeAsync(context);

        reached.ShouldBeTrue();
    }

    [Fact]
    public async Task HostConfiguration_EmptyAppApiToken_IgnoresProcessEnvironment()
    {
        using EnvironmentScope _ = new("leaked-process-token");
        bool reached = false;
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey] = string.Empty,
            })
            .Build();
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            configuration,
            HostEnvironment(Environments.Development));
        DefaultHttpContext context = new();
        context.Request.Path = "/dapr/subscribe";

        await middleware.InvokeAsync(context);

        reached.ShouldBeTrue();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
    }

    [Fact]
    public async Task DevelopmentEventStoreHost_WithInheritedAppToken_ExposesSubscriptionWithoutTokenHeader()
    {
        using EnvironmentScope _ = new("inherited-eventstore-test-token");
        using var factory = new EventStoreWebAppFactory();
        factory.ConfigurationOverrides["Dapr:DeclarativeSubscriptions"] = "false";
        using HttpClient client = factory.CreateClient();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        using HttpResponseMessage response = await client.GetAsync("/dapr/subscribe", cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement subscriptions = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        subscriptions.EnumerateArray().ShouldContain(subscription =>
            subscription.GetProperty("topic").GetString() == "memories-events"
            && subscription.EnumerateObject().Any(property =>
                string.Equals(property.Name, "pubsubname", StringComparison.OrdinalIgnoreCase)
                && property.Value.GetString() == "pubsub"));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData(null, "untrusted-token")]
    [InlineData("   ", "untrusted-token")]
    public async Task QualificationHost_MissingProcessToken_RejectsProtectedRequest(string? appToken, string? suppliedToken)
    {
        using EnvironmentScope _ = new(appToken);
        bool reached = false;
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            EmptyHostConfiguration,
            HostEnvironment("Qualification"));
        var context = new DefaultHttpContext();
        context.Request.Path = "/dapr/subscribe";
        if (suppliedToken is not null)
        {
            context.Request.Headers[DaprApplicationTokenMiddleware.DaprApiTokenHeader] = suppliedToken;
        }

        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        reached.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Qualification")]
    public async Task DeploymentHost_EmptyOverride_RequestWithoutToken_IsRejected(string environment)
    {
        using EnvironmentScope _ = new("expected-app-token");
        bool reached = false;
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey] = string.Empty,
            })
            .Build();
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            configuration,
            HostEnvironment(environment));
        DefaultHttpContext context = new();
        context.Request.Path = "/dapr/subscribe";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        reached.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
    }

    [Theory]
    [InlineData("Production", "override-token", false)]
    [InlineData("Production", "expected-app-token", true)]
    [InlineData("Qualification", "override-token", false)]
    [InlineData("Qualification", "expected-app-token", true)]
    public async Task DeploymentHost_NonEmptyOverride_DoesNotReplaceProcessToken(
        string environment,
        string suppliedToken,
        bool expectedReached)
    {
        using EnvironmentScope _ = new("expected-app-token");
        bool reached = false;
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            Configuration(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey, "override-token"),
            HostEnvironment(environment));
        DefaultHttpContext context = new();
        context.Request.Path = "/dapr/subscribe";
        context.Request.Headers[DaprApplicationTokenMiddleware.DaprApiTokenHeader] = suppliedToken;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        reached.ShouldBe(expectedReached);
        context.Response.StatusCode.ShouldBe(
            expectedReached ? StatusCodes.Status200OK : StatusCodes.Status401Unauthorized);
    }

    [Theory]
    [InlineData("override-token", true)]
    [InlineData("process-token", false)]
    public async Task HostConfiguration_NonEmptyOverride_ReplacesProcessToken(string suppliedToken, bool expectedReached)
    {
        using EnvironmentScope _ = new("process-token");
        bool reached = false;
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            Configuration(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey, "override-token"),
            HostEnvironment(Environments.Development));
        DefaultHttpContext context = new();
        context.Request.Path = "/dapr/subscribe";
        context.Request.Headers[DaprApplicationTokenMiddleware.DaprApiTokenHeader] = suppliedToken;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        reached.ShouldBe(expectedReached);
        context.Response.StatusCode.ShouldBe(
            expectedReached ? StatusCodes.Status200OK : StatusCodes.Status401Unauthorized);
    }

    [Theory]
    [InlineData(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey, null)]
    [InlineData(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey + ":Child", "child-value")]
    public async Task HostConfiguration_NullOverrideUnderPresentSection_EnforcesProcessToken(string key, string? value)
    {
        using EnvironmentScope _ = new("expected-app-token");
        bool reached = false;
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Hexalith:Dapr:Unrelated"] = "present",
                [key] = value,
            })
            .Build();
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            configuration,
            HostEnvironment(Environments.Development));
        DefaultHttpContext context = new();
        context.Request.Path = "/dapr/subscribe";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        reached.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
    }

    [Fact]
    public async Task HostConfiguration_OverrideAddedAfterConstruction_IsNotHonored()
    {
        using EnvironmentScope _ = new("expected-app-token");
        bool reached = false;
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .AddInMemoryCollection()
            .Build();
        var middleware = new DaprApplicationTokenMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            configuration,
            HostEnvironment(Environments.Development));
        configuration[DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey] = string.Empty;
        DefaultHttpContext context = new();
        context.Request.Path = "/dapr/subscribe";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        reached.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
    }

    private static IConfiguration Configuration(string key, string? value)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [key] = value })
            .Build();

    private static IHostEnvironment HostEnvironment(string environmentName)
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName = environmentName;
        return environment;
    }

    private sealed class EnvironmentScope : IDisposable
    {
        private readonly string? _original;

        public EnvironmentScope(string? value)
        {
            _original = Environment.GetEnvironmentVariable(
                DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable);
            Environment.SetEnvironmentVariable(
                DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable,
                value);
        }

        public void Dispose()
            => Environment.SetEnvironmentVariable(
                DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable,
                _original);
    }
}
