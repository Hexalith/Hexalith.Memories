// <copyright file="DaprTokenStartupValidatorTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Authentication;

using Hexalith.Memories.ServiceDefaults;
using Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using NSubstitute;

using Shouldly;

/// <summary>
/// Ensures Production and Qualification require both DAPR tokens and reject test-host overrides.
/// Shares a collection with middleware tests that change process token configuration.
/// </summary>
[Collection(DaprTokenEnvironmentCollection.Name)]
public sealed class DaprTokenStartupValidatorTests
{
    private static readonly IConfiguration EmptyConfiguration = new ConfigurationBuilder().Build();

    [Theory]
    [InlineData("Production", null, null, "APP_API_TOKEN and DAPR_API_TOKEN")]
    [InlineData("Qualification", null, "dapr-token", "APP_API_TOKEN")]
    [InlineData("Qualification", " ", "dapr-token", "APP_API_TOKEN")]
    [InlineData("Qualification", "app-token", null, "DAPR_API_TOKEN")]
    [InlineData("Qualification", "app-token", " ", "DAPR_API_TOKEN")]
    public async Task StartAsync_InDeploymentHost_WithMissingTokens_Throws(
        string environment,
        string? appToken,
        string? daprToken,
        string missing)
    {
        using TokenEnvironment _ = new(appToken, daprToken);
        WebApplicationBuilder builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.AddServiceDefaults(configureRedisInstrumentation: false);
        await using WebApplication app = builder.Build();

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));

        exception.Message.ShouldBe($"{environment} DAPR token authentication requires non-empty {missing} values.");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Qualification")]
    public async Task StartAsync_InDeployment_WithBothTokens_DoesNotThrow(string environment)
    {
        using TokenEnvironment _ = new(appToken: "app-token", daprToken: "dapr-token");
        var validator = new DaprTokenStartupValidator(HostEnvironment(environment), EmptyConfiguration);

        await Should.NotThrowAsync(
            () => validator.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartAsync_InDevelopment_WithMissingTokens_DoesNotThrow()
    {
        using TokenEnvironment _ = new(appToken: null, daprToken: null);
        var validator = new DaprTokenStartupValidator(HostEnvironment("Development"), EmptyConfiguration);

        await Should.NotThrowAsync(
            () => validator.StartAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Qualification")]
    public async Task StartAsync_InDeploymentHost_WithBothTokensAndEmptyHostConfigurationOverride_Throws(string environment)
    {
        // Same host shape as Server and MCP: WebApplicationBuilder plus AddServiceDefaults, which
        // registers the validator. WebHost.UseSetting writes host configuration directly, so the
        // empty value stays visible (a generic HostBuilder chains host configuration and hides it).
        using TokenEnvironment _ = new(appToken: "app-token", daprToken: "dapr-token");
        WebApplicationBuilder builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.WebHost.UseSetting(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey, string.Empty);
        builder.AddServiceDefaults(configureRedisInstrumentation: false);
        await using WebApplication app = builder.Build();

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));

        exception.Message.ShouldContain(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey);
        exception.Message.ShouldContain("Hexalith__Dapr__ApplicationTokenOverride");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Qualification")]
    public async Task StartAsync_InDeployment_WithBothTokensAndNonEmptyOverride_ThrowsWithoutEchoingValue(string environment)
    {
        const string OverrideValue = "override-token-value";
        using TokenEnvironment _ = new(appToken: "app-token", daprToken: "dapr-token");
        var validator = new DaprTokenStartupValidator(
            HostEnvironment(environment),
            Configuration(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey, OverrideValue));

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => validator.StartAsync(TestContext.Current.CancellationToken));

        exception.Message.ShouldContain(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey);
        exception.Message.ShouldNotContain(OverrideValue);
    }

    [Theory]
    [InlineData(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey, null)]
    [InlineData(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey + ":Child", "child-value")]
    public async Task StartAsync_InProduction_WithNullOverrideUnderPresentSection_DoesNotThrow(string key, string? value)
    {
        using TokenEnvironment _ = new(appToken: "app-token", daprToken: "dapr-token");
        var validator = new DaprTokenStartupValidator(HostEnvironment("Production"), Configuration(key, value));

        await Should.NotThrowAsync(
            () => validator.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartAsync_InDevelopment_WithEmptyOverride_DoesNotThrow()
    {
        using TokenEnvironment _ = new(appToken: null, daprToken: null);
        var validator = new DaprTokenStartupValidator(
            HostEnvironment("Development"),
            Configuration(DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey, string.Empty));

        await Should.NotThrowAsync(
            () => validator.StartAsync(TestContext.Current.CancellationToken));
    }

    private static IConfiguration Configuration(string key, string? value)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Hexalith:Dapr:Unrelated"] = "present",
                [key] = value,
            })
            .Build();

    private static IHostEnvironment HostEnvironment(string environmentName)
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName = environmentName;
        return environment;
    }

    private sealed class TokenEnvironment : IDisposable
    {
        private readonly string? _originalApp;
        private readonly string? _originalDapr;

        public TokenEnvironment(string? appToken, string? daprToken)
        {
            _originalApp = Environment.GetEnvironmentVariable("APP_API_TOKEN");
            _originalDapr = Environment.GetEnvironmentVariable("DAPR_API_TOKEN");
            Environment.SetEnvironmentVariable("APP_API_TOKEN", appToken);
            Environment.SetEnvironmentVariable("DAPR_API_TOKEN", daprToken);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("APP_API_TOKEN", _originalApp);
            Environment.SetEnvironmentVariable("DAPR_API_TOKEN", _originalDapr);
        }
    }
}
