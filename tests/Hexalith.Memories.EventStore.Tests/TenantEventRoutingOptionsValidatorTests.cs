// <copyright file="TenantEventRoutingOptionsValidatorTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Tests;

using System.Text;

using Hexalith.Memories.EventStore;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Shouldly;

public sealed class TenantEventRoutingOptionsValidatorTests
{
    [Fact]
    public void ReadConfiguration_UsesExactTenantOverridesAndKeepsDefaultWithinRetention()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ObservationWindowHoursByTenant:first"] = "1",
            ["ObservationWindowHoursByTenant:second"] = "24",
        }).Build();
        TenantEventRoutingOptions options = new();
        configuration.Bind(options);

        new TenantEventRoutingOptionsValidator().Validate(name: null, options).Succeeded.ShouldBeTrue();
        options.GetObservationWindow("first").ShouldBe(TimeSpan.FromHours(1));
        options.GetObservationWindow("second").ShouldBe(TimeSpan.FromHours(24));
        options.GetObservationWindow("FIRST").ShouldBe(TimeSpan.FromHours(24));
        options.GetObservationWindow("unconfigured").ShouldBe(TimeSpan.FromHours(24));
        (options.GetObservationWindow("second") * 2).ShouldBe(DaprObservedEventTypeStore.KeyTtl);
    }

    [Theory]
    [InlineData(" ", "18")]
    [InlineData("acme", "-1")]
    [InlineData("acme", "0")]
    [InlineData("acme", "25")]
    [InlineData("acme", "2147483647")]
    [InlineData("acme", "1.5")]
    [InlineData("acme", "unparseable")]
    [InlineData("acme", "4\u0000")]
    [InlineData("acme", "４")]
    public void Validate_RejectsInvalidTenantOrWindowEvenWhenTopicIsDisabled(string tenantId, string hours)
    {
        TenantEventRoutingOptions options = new() { ObservationWindowHoursByTenant = { { tenantId, hours } } };

        ValidateOptionsResult result = new TenantEventRoutingOptionsValidator().Validate(name: null, options);
        result.Failed.ShouldBeTrue();
        result.FailureMessage!.ShouldContain(nameof(TenantEventRoutingOptions.ObservationWindowHoursByTenant));
    }

    [Fact]
    public void Validate_RejectsMalformedConfigurationRatherThanDroppingTenantOverride()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ObservationWindowHoursByTenant:acme"] = "1.5",
        }).Build();
        TenantEventRoutingOptions options = new();
        configuration.Bind(options);

        new TenantEventRoutingOptionsValidator().Validate(name: null, options).Failed.ShouldBeTrue();
    }

    [Theory]
    [InlineData("4")]
    [InlineData("\"4\"")]
    [InlineData("{\"acme\":{\"hours\":4}}")]
    [InlineData("{\"acme\":[4,8]}")]
    [InlineData("{\"acme\":[]}")]
    [InlineData("{\"acme\":{}}")]
    [InlineData("{\"acme\":null}")]
    [InlineData("[{\"hours\":4}]")]
    public void Registration_RejectsNonScalarTenantConfiguration(string jsonValue)
    {
        using ServiceProvider provider = CreateProvider(ReadObservationWindowConfiguration(jsonValue));
        IOptionsMonitor<TenantEventRoutingOptions> monitor = provider.GetRequiredService<IOptionsMonitor<TenantEventRoutingOptions>>();

        OptionsValidationException failure = Should.Throw<OptionsValidationException>(() => _ = monitor.CurrentValue);
        failure.Message.ShouldContain(nameof(TenantEventRoutingOptions.ObservationWindowHoursByTenant));
    }

    [Theory]
    [InlineData("{\"0\":4,\"1\":8}")]
    [InlineData("[4,8]")]
    public void Registration_AcceptsEquivalentFlattenedNumericTenantKeys(string jsonValue)
    {
        using ServiceProvider provider = CreateProvider(ReadObservationWindowConfiguration(jsonValue));
        TenantEventRoutingOptions options = provider.GetRequiredService<IOptionsMonitor<TenantEventRoutingOptions>>().CurrentValue;

        options.GetObservationWindow("0").ShouldBe(TimeSpan.FromHours(4));
        options.GetObservationWindow("1").ShouldBe(TimeSpan.FromHours(8));
        options.GetObservationWindow("ordinary").ShouldBe(TimeSpan.FromHours(24));
    }

    [Fact]
    public void Registration_RevalidatesRawConfigurationAfterReload()
    {
        const string key = "EventStoreIntegration:Routing:ObservationWindowHoursByTenant:acme";
        IConfigurationRoot configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [key] = "4",
        }).Build();
        using ServiceProvider provider = CreateProvider(configuration);
        IOptionsMonitor<TenantEventRoutingOptions> monitor = provider.GetRequiredService<IOptionsMonitor<TenantEventRoutingOptions>>();
        monitor.CurrentValue.GetObservationWindow("acme").ShouldBe(TimeSpan.FromHours(4));

        configuration[key + ":hours"] = "5";

        AggregateException failure = Should.Throw<AggregateException>(configuration.Reload);
        failure.Flatten().InnerExceptions.ShouldContain(exception => exception is OptionsValidationException);
        Should.Throw<OptionsValidationException>(() => _ = monitor.CurrentValue).Message
            .ShouldContain(nameof(TenantEventRoutingOptions.ObservationWindowHoursByTenant));
    }

    [Fact]
    public void Validate_AllowsDisabledIntegration()
    {
        TenantEventRoutingOptionsValidator validator = new();
        TenantEventRoutingOptions options = new()
        {
            Topic = string.Empty,
            PubSubName = "not-used-when-disabled",
        };

        validator.Validate(name: null, options).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Validate_RejectsPubSubNameDrift_WhenTopicConfigured()
    {
        TenantEventRoutingOptionsValidator validator = new();
        TenantEventRoutingOptions options = new()
        {
            Topic = "memories-events",
            PubSubName = "other-pubsub",
        };

        validator.Validate(name: null, options).Failed.ShouldBeTrue();
    }

    private static IConfigurationRoot ReadObservationWindowConfiguration(string jsonValue)
    {
        using MemoryStream json = new(Encoding.UTF8.GetBytes($$"""
            { "EventStoreIntegration": { "Routing": { "ObservationWindowHoursByTenant": {{jsonValue}} } } }
            """));
        return new ConfigurationBuilder().AddJsonStream(json).Build();
    }

    private static ServiceProvider CreateProvider(IConfiguration configuration)
    {
        ServiceCollection services = new();
        services.AddMemoriesEventStoreIntegration(configuration);
        return services.BuildServiceProvider();
    }
}
